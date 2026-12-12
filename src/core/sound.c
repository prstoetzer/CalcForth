/*
 * CalcForth's sample engine (see sound.h): the mixer, the voices for
 * notes, the ProTracker MOD player and the MP3 and WAV streams.
 *
 * The mixer works in blocks of up to 32 frames.  A voice is either 8-bit
 * sample data (a MOD's), one cycle of a wave (the instruments, from
 * wavetables.h), or a drum (noise and a falling tone).  Notes have an
 * envelope and, for the piano and the plucked string, a low-pass filter
 * that closes as the note dies away.
 *
 * The MOD player follows ProTracker 2: four to eight channels, 31 samples
 * (or 15, for the oldest Soundtracker files), speed and tempo, and the
 * effects 0-F with the E commands.  It plays from the file in memory.
 *
 * The MIDI player plays Standard MIDI Files (format 0 or 1) from memory on
 * the instruments: each General MIDI program is played by the nearest of
 * the eight, and channel 10 by the drums.  It follows tempo changes,
 * channel volume and expression, the sustain pedal and pitch bend.
 *
 * MP3 is decoded with minimp3 (public domain) on boards with a floating-
 * point unit; WAV files may be 8, 16 or 24-bit, mono or stereo, at any
 * rate.  Both are read in the main loop into a ring of frames that the
 * mixer resamples to the output's rate.
 *
 * SPDX-License-Identifier: MIT
 */
#include <stdlib.h>
#include <string.h>
#include <math.h>
#include "forth.h"
#include "hal.h"
#include "gfx.h"
#include "sound.h"
#include "wavetables.h"

#ifdef CALCFORTH_MP3
#define MINIMP3_IMPLEMENTATION
#define MINIMP3_ONLY_MP3
#include "minimp3.h"
#endif

#define BLOCK 32
#define ERR_SOUND_FORMAT (-330)

static uint32_t rate = 44100;
static volatile bool running, paused;
static bool manual;              /* the host's tests render by hand */
static uint32_t idle_since;      /* ms when nothing was playing */
static volatile int peak_l, peak_r;

/* ---------------------------------------------------------------- voices */

enum { V_OFF, V_SAMPLE, V_WAVE, V_DRUM };
enum { ST_ATTACK, ST_DECAY, ST_RELEASE };

typedef struct {
    volatile uint8_t kind;
    uint8_t note, inst, stage, filtered, owner; /* owner: 0 free/notes, 1 MOD, 2 tone, 3 MIDI */
    uint8_t chan;                               /* a MIDI note's channel */
    /* V_SAMPLE */
    const int8_t *data;
    uint32_t len, loop_start, loop_end;         /* loop_end > loop_start: it loops */
    uint32_t pos, frac, step;                   /* step 16.16 */
    int32_t vol;                                /* 0-64 (MOD), or 0-65536 */
    int32_t pan;                                /* 0 left .. 256 right */
    /* V_WAVE and V_DRUM */
    const int16_t *wave;
    uint32_t phase, phase_step, base_step;
    int32_t env, attack, decay, sustain, release; /* env Q16; rates per block, decay a multiplier Q16 */
    int32_t gain;                               /* velocity and level, Q15 */
    int32_t lp, cutoff;                         /* filter state; cutoff relative to the note */
    uint32_t vib_phase, vib_step, vib_depth;    /* vibrato: depth in 1/65536 of the step */
    uint32_t sweep;                             /* drums: the tone's step falls by this Q16 per block */
    int32_t tone_env, tone_decay, noise_mix;    /* drums */
    uint32_t noise;                             /* noise generator */
    int32_t hp_last;
    uint32_t age;
    uint8_t level;                              /* metering */
} voice_t;

static voice_t voices[SND_VOICES];
static uint32_t age_counter;

/* ---------------------------------------------------------------- the MOD player */

static const uint16_t periods[36] = {
    856, 808, 762, 720, 678, 640, 604, 570, 538, 508, 480, 453,
    428, 404, 381, 360, 339, 320, 302, 285, 269, 254, 240, 226,
    214, 202, 190, 180, 170, 160, 151, 143, 135, 127, 120, 113};
static const uint8_t vib_sine[32] = {0,   24,  49,  74,  97,  120, 141, 161, 180, 197, 212,
                                     224, 235, 244, 250, 253, 255, 253, 250, 244, 235, 224,
                                     212, 197, 180, 161, 141, 120, 97,  74,  49,  24};

typedef struct {
    const int8_t *data;
    uint32_t len, loop_start, loop_len;   /* in bytes */
    int finetune, volume;
} msample_t;

typedef struct {
    int sample, period, target, porta_speed, volume, finetune, note;
    int effect, param, last_porta;
    int vib_pos, vib_speed, vib_depth, vib_wave;
    int trem_pos, trem_speed, trem_depth, trem_wave;
    int loop_row, loop_count, offset_mem, retrig;
    int delay_note, delay_sample, delay_period, cut_tick;
    int vol_out, period_out;              /* this tick's, after vibrato and tremolo */
} mchan_t;

static struct {
    const uint8_t *data;
    uint32_t size;
    int nch, nsamples, song_len, restart, npat;
    const uint8_t *orders, *patterns;
    msample_t smp[32];
    mchan_t ch[8];
    volatile bool playing;
    int speed, tempo, tick, row, order;
    int next_order, next_row;             /* -1: no jump or break this row */
    int pattern_delay, delay_count, shift;   /* shift: how far down a channel is mixed */
    uint32_t tick_frames, tick_left;
    uint8_t visited[16];                  /* the orders played, to know when the song ends */
} mod;

static bool mod_looping;   /* MOD-LOOP: go round again at the end (kept from song to song) */

static int ft_period(int note, int finetune) {   /* the period of a note, finetuned */
    if (note < 0) note = 0;
    if (note > 35) note = 35;
    int p = periods[note];
    if (finetune) p = (int)lrintf((float)p * exp2f(-(float)finetune / 96.0f));
    return p;
}

static int note_of(int period) {   /* the nearest note to a finetune-0 period */
    int best = 0, bd = 1 << 30;
    for (int i = 0; i < 36; i++) {
        int d = abs(period - periods[i]);
        if (d < bd) bd = d, best = i;
    }
    return best;
}

static uint32_t period_step(int period) {   /* how far a sample moves per output frame, 16.16 */
    if (period < 28) period = 28;
    return (uint32_t)(((uint64_t)3546895u << 16) / ((uint64_t)period * rate));
}

static int chan_pan(int c) {   /* the Amiga's left, right, right, left, a little towards the middle */
    static const uint8_t lrrl[4] = {0, 1, 1, 0};
    return lrrl[c & 3] ? 192 : 64;
}

/* ---------------------------------------------------------------- locking */

static uint32_t lock(void) { return running && !manual ? hal_sound_lock() : 0; }
static void unlock(uint32_t s) {
    if (running && !manual) hal_sound_unlock(s);
}

/* ---------------------------------------------------------------- starting and stopping */

static bool start(void) {
    if (running) return true;
    if (manual) {
        running = true;
        return true;
    }
    uint32_t r = 44100;
    if (!hal_sound_start(&r)) return false;
    rate = r;
    running = true;
    return true;
}

uint32_t snd_rate(void) { return rate; }
/* the output changed while the engine ran (Bluetooth headphones came or went) */
void snd_output_rate(uint32_t r) {
    if (r) rate = r;
}
bool snd_running(void) { return running; }

/* ---------------------------------------------------------------- the streams */

#define RING 4096   /* frames, a power of two */

static struct {
    volatile int kind;                    /* 0 none, 1 WAV, 2 MP3, 3 fed by a program (a video's sound) */
    void *fh;
    int16_t *ring;                        /* L R pairs */
    volatile uint32_t wr, rd;             /* frames written, read */
    uint32_t frac, step;                  /* resampling, 16.16 */
    int src_rate, channels, bits, kbps;
    uint64_t data_start, data_len, file_size;
    uint64_t frames_in, frames_out_base;  /* frames read from the file; where time counts from */
    volatile uint64_t frames_out;         /* frames the mixer has used */
    uint32_t total_ms;
    volatile bool eof, done;
#ifdef CALCFORTH_MP3
    mp3dec_t *dec;
    uint8_t *in;
    int in_len;
    int16_t *pcm;
#endif
} st;

#define IN_SIZE 8192

/* the streams' buffers come from the Forth heap (ALLOCATE's), else the C heap */
static void *snd_alloc(size_t n) {
    void *p = SANITIZE_HEAP ? NULL : heap_alloc(n);
    return p ? p : malloc(n);
}
static void snd_free(void *p) {
    if (!p) return;
    if (heap_owns(p))
        heap_free(p);
    else
        free(p);
}

static void stream_free(void) {
    if (st.fh) fs_close(st.fh);
    st.fh = NULL;
    snd_free(st.ring);
    st.ring = NULL;
#ifdef CALCFORTH_MP3
    snd_free(st.dec);
    snd_free(st.in);
    snd_free(st.pcm);
    st.dec = NULL;
    st.in = NULL;
    st.pcm = NULL;
#endif
}

void snd_stream_stop(void) {
    uint32_t s = lock();
    st.kind = 0;
    unlock(s);
    stream_free();
}

static uint32_t ring_count(void) { return st.wr - st.rd; }

static void ring_put(const int16_t *lr, int frames) {   /* the main loop's side */
    for (int i = 0; i < frames; i++) {
        uint32_t w = st.wr & (RING - 1);
        st.ring[2 * w] = lr[2 * i];
        st.ring[2 * w + 1] = lr[2 * i + 1];
        __atomic_thread_fence(__ATOMIC_SEQ_CST);   /* the frame before the count (the mixer is on the other core) */
        st.wr++;
    }
}

/* the mixer's side: add n frames of the stream, resampled, into acc */
static void stream_mix(int32_t *acc, int n) {
    if (!st.kind || paused) return;
    for (int i = 0; i < n; i++) {
        if (ring_count() < 2) {
            if (st.eof) st.done = true;
            return;
        }
        __atomic_thread_fence(__ATOMIC_SEQ_CST);   /* the count before the frames */
        uint32_t a = st.rd & (RING - 1), b = (st.rd + 1) & (RING - 1);
        int32_t f = (int32_t)(st.frac >> 1);   /* 15 bits */
        int32_t l = st.ring[2 * a] + (((st.ring[2 * b] - st.ring[2 * a]) * f) >> 15);
        int32_t r = st.ring[2 * a + 1] + (((st.ring[2 * b + 1] - st.ring[2 * a + 1]) * f) >> 15);
        acc[2 * i] += l * 2;
        acc[2 * i + 1] += r * 2;
        st.frac += st.step;
        uint32_t adv = st.frac >> 16;
        st.frac &= 0xFFFF;
        st.rd += adv;
        st.frames_out += adv;
    }
}

static uint32_t rd32(const uint8_t *p) { return p[0] | p[1] << 8 | p[2] << 16 | (uint32_t)p[3] << 24; }
static uint32_t rd16(const uint8_t *p) { return p[0] | p[1] << 8; }

static int stream_begin(const char *path, int kind) {
    snd_stream_stop();
    memset(&st, 0, sizeof st);
    if (!fs_ready()) return ERR_NO_MEDIA;
    void *h;
    if (fs_open(path, FS_READ, &h)) return ERR_NO_FILE;
    st.fh = h;
    st.file_size = fs_size(h);
    st.ring = snd_alloc(RING * 4);
    if (!st.ring) {
        stream_free();
        return ERR_ALLOCATE;
    }
    st.kind = 0;
    (void)kind;
    return 0;
}

static void stream_go(int kind) {
    if (!start()) {
        stream_free();
        return;
    }
    st.step = (uint32_t)(((uint64_t)st.src_rate << 16) / rate);
    uint32_t s = lock();
    st.kind = kind;
    unlock(s);
}

/* ---- WAV */

int snd_wav_play(const char *path) {
    int e = stream_begin(path, 1);
    if (e) return e;
    uint8_t h[12], ck[8], fmt[16];
    uint32_t got;
    if (fs_read(st.fh, h, 12, &got) || got < 12 || memcmp(h, "RIFF", 4) || memcmp(h + 8, "WAVE", 4)) goto bad;
    bool have_fmt = false;
    for (;;) {
        if (fs_read(st.fh, ck, 8, &got) || got < 8) goto bad;
        uint32_t n = rd32(ck + 4);
        uint64_t here = fs_tell(st.fh);
        if (!memcmp(ck, "fmt ", 4)) {
            if (n < 16 || fs_read(st.fh, fmt, 16, &got) || got < 16) goto bad;
            int format = (int)rd16(fmt);
            st.channels = (int)rd16(fmt + 2);
            st.src_rate = (int)rd32(fmt + 4);
            st.bits = (int)rd16(fmt + 14);
            if (format == 0xFFFE && n >= 26) format = 1;   /* WAVE_FORMAT_EXTENSIBLE, taken as PCM */
            if (format != 1 || st.channels < 1 || st.channels > 2 || st.src_rate < 4000 ||
                st.src_rate > 96000 || (st.bits != 8 && st.bits != 16 && st.bits != 24))
                goto bad;
            have_fmt = true;
        } else if (!memcmp(ck, "data", 4)) {
            if (!have_fmt) goto bad;
            st.data_start = here;
            st.data_len = n;
            if (st.data_start + st.data_len > st.file_size) st.data_len = st.file_size - st.data_start;
            break;
        }
        if (fs_seek(st.fh, here + n + (n & 1))) goto bad;
    }
    st.kbps = st.src_rate * st.channels * st.bits / 1000;
    uint32_t frame_bytes = (uint32_t)(st.channels * st.bits / 8);
    st.total_ms = (uint32_t)(st.data_len / frame_bytes * 1000 / (uint32_t)st.src_rate);
    stream_go(1);
    return running ? 0 : ERR_UNSUPPORTED;
bad:
    stream_free();
    return ERR_SOUND_FORMAT;
}

static void wav_fill(void) {
    uint32_t frame_bytes = (uint32_t)(st.channels * st.bits / 8);
    uint8_t buf[768];
    int16_t lr[2 * 256];
    while (!st.eof && RING - ring_count() > 260) {
        uint64_t left = st.data_len - st.frames_in * frame_bytes;
        uint32_t want = (uint32_t)(sizeof buf / frame_bytes) * frame_bytes;
        if (want > 256 * frame_bytes) want = 256 * frame_bytes;
        if (want > left) want = (uint32_t)left;
        uint32_t got = 0;
        if (want == 0 || fs_read(st.fh, buf, want, &got) || got < frame_bytes) {
            st.eof = true;
            break;
        }
        int frames = (int)(got / frame_bytes);
        for (int i = 0; i < frames; i++) {
            const uint8_t *p = buf + i * frame_bytes;
            int32_t s[2];
            for (int c = 0; c < st.channels; c++) {
                if (st.bits == 8)
                    s[c] = ((int32_t)p[c] - 128) << 8;
                else if (st.bits == 16)
                    s[c] = (int16_t)rd16(p + 2 * c);
                else
                    s[c] = (int16_t)rd16(p + 3 * c + 1);
            }
            lr[2 * i] = (int16_t)s[0];
            lr[2 * i + 1] = (int16_t)s[st.channels - 1];
        }
        ring_put(lr, frames);
        st.frames_in += (uint64_t)frames;
    }
}

/* ---- sound fed in from the main loop (a video's) */

int snd_pcm_open(int src_rate, int channels, int bits) {
    snd_stream_stop();
    memset(&st, 0, sizeof st);
    if (src_rate < 4000 || src_rate > 96000 || channels < 1 || channels > 2 || (bits != 8 && bits != 16))
        return ERR_SOUND_FORMAT;
    st.ring = snd_alloc(RING * 4);
    if (!st.ring) return ERR_ALLOCATE;
    st.src_rate = src_rate;
    st.channels = channels;
    st.bits = bits;
    st.kbps = src_rate * channels * bits / 1000;
    return 0;
}

uint32_t snd_pcm_space(void) {   /* how many frames would fit now */
    if (!st.ring) return 0;
    uint32_t n = ring_count();
    return n + 4 >= RING ? 0 : RING - 4 - n;
}

uint32_t snd_pcm_put(const uint8_t *p, uint32_t bytes) {   /* the bytes used: whole frames that fit */
    uint32_t fb = (uint32_t)(st.channels * st.bits / 8), frames = bytes / fb, space = snd_pcm_space();
    if (!st.ring || !fb) return 0;
    if (frames > space) frames = space;
    int16_t lr[2 * 64];
    for (uint32_t done = 0; done < frames;) {
        uint32_t n = frames - done > 64 ? 64 : frames - done;
        for (uint32_t i = 0; i < n; i++, p += fb) {
            int32_t l, r;
            if (st.bits == 8)
                l = ((int32_t)p[0] - 128) * 256, r = ((int32_t)p[st.channels - 1] - 128) * 256;
            else
                l = (int16_t)rd16(p), r = (int16_t)rd16(p + 2 * (st.channels - 1));
            lr[2 * i] = (int16_t)l;
            lr[2 * i + 1] = (int16_t)r;
        }
        ring_put(lr, (int)n);
        done += n;
    }
    st.frames_in += frames;
    return frames * fb;
}

void snd_pcm_go(uint32_t start_ms) {   /* start playing what is in the ring; the time counts from start_ms */
    st.frames_out_base = (uint64_t)start_ms * (uint32_t)st.src_rate / 1000;
    if (!st.kind) stream_go(3);
}

void snd_pcm_end(void) { st.eof = true; }   /* nothing more: it ends when the ring is empty */

/* ---- MP3 */

#ifdef CALCFORTH_MP3
static bool stack_room(void) {   /* the decoder keeps 16 KB of scratch on the C stack */
    char here;
    if (!vm.cstack_limit) return true;
    return (uintptr_t)&here > (uintptr_t)vm.cstack_limit + 19 * 1024;
}

static uint64_t id3_size(void) {   /* how long the ID3 tag at the start is */
    uint8_t h[10];
    uint32_t got;
    fs_seek(st.fh, 0);
    if (fs_read(st.fh, h, 10, &got) || got < 10 || memcmp(h, "ID3", 3)) return 0;
    uint64_t n = ((uint32_t)(h[6] & 127) << 21 | (h[7] & 127) << 14 | (h[8] & 127) << 7 | (h[9] & 127)) + 10;
    if (h[5] & 0x10) n += 10;
    return n;
}

static bool mp3_refill(void) {   /* top up the input; false at the end of the file */
    if (st.in_len >= IN_SIZE / 2) return true;
    uint32_t got = 0;
    if (fs_read(st.fh, st.in + st.in_len, (uint32_t)(IN_SIZE - st.in_len), &got) || got == 0) return st.in_len > 0;
    st.in_len += (int)got;
    return true;
}

static int mp3_frame(mp3dec_frame_info_t *info) {   /* decode one frame: its samples (0: none) */
    for (int tries = 0; tries < 8; tries++) {
        if (!mp3_refill() && st.in_len == 0) return -1;
        int n = mp3dec_decode_frame(st.dec, st.in, st.in_len, st.pcm, info);
        if (info->frame_bytes > 0) {
            memmove(st.in, st.in + info->frame_bytes, (size_t)(st.in_len - info->frame_bytes));
            st.in_len -= info->frame_bytes;
            if (n > 0) return n;
            continue;   /* skipped something that was not audio */
        }
        /* no frame in what there is: drop it if the buffer is full, else read more */
        if (st.in_len >= IN_SIZE / 2) st.in_len = 0;
        uint32_t got = 0;
        if (fs_read(st.fh, st.in + st.in_len, (uint32_t)(IN_SIZE - st.in_len), &got) || got == 0) return -1;
        st.in_len += (int)got;
    }
    return 0;
}

static uint32_t mp3_xing_frames(const uint8_t *f, int n, const mp3dec_frame_info_t *info) {
    /* the number of frames in a Xing or Info header, in the first frame; 0 if none */
    for (int i = 4; i + 12 <= n && i < 64; i++)
        if (!memcmp(f + i, "Xing", 4) || !memcmp(f + i, "Info", 4)) {
            uint32_t flags = (uint32_t)f[i + 4] << 24 | f[i + 5] << 16 | f[i + 6] << 8 | f[i + 7];
            if (flags & 1) return (uint32_t)f[i + 8] << 24 | f[i + 9] << 16 | f[i + 10] << 8 | f[i + 11];
            return 0;
        }
    (void)info;
    return 0;
}
#endif

int snd_mp3_play(const char *path) {
#ifndef CALCFORTH_MP3
    (void)path;
    return ERR_UNSUPPORTED;
#else
    int e = stream_begin(path, 2);
    if (e) return e;
    st.dec = snd_alloc(sizeof(mp3dec_t));
    st.in = snd_alloc(IN_SIZE);
    st.pcm = snd_alloc(MINIMP3_MAX_SAMPLES_PER_FRAME * sizeof(int16_t));
    if (!st.dec || !st.in || !st.pcm) {
        stream_free();
        return ERR_ALLOCATE;
    }
    if (!stack_room()) {
        stream_free();
        return ERR_ALLOCATE;
    }
    mp3dec_init(st.dec);
    st.data_start = id3_size();
    fs_seek(st.fh, st.data_start);
    st.data_len = st.file_size - st.data_start;
    /* the first frame says the rate and the channels */
    mp3dec_frame_info_t info;
    uint8_t first[64];
    int samples = 0;
    memset(&info, 0, sizeof info);
    for (int tries = 0; tries < 32 && samples == 0; tries++) {
        if (!mp3_refill()) break;
        memcpy(first, st.in, sizeof first);
        samples = mp3_frame(&info);
    }
    if (samples <= 0 || info.hz < 8000) {
        stream_free();
        return ERR_SOUND_FORMAT;
    }
    st.src_rate = info.hz;
    st.channels = info.channels;
    st.kbps = info.bitrate_kbps;
    uint32_t frames = mp3_xing_frames(first, (int)sizeof first, &info);
    if (frames)
        st.total_ms = (uint32_t)((uint64_t)frames * (uint32_t)samples * 1000 / (uint32_t)info.hz);
    else if (info.bitrate_kbps)
        st.total_ms = (uint32_t)(st.data_len * 8 / (uint64_t)info.bitrate_kbps);
    if (!frames) {   /* a frame of music: keep it */
        int16_t lr[2 * 1152];
        for (int i = 0; i < samples; i++) {
            lr[2 * i] = st.pcm[i * info.channels];
            lr[2 * i + 1] = st.pcm[i * info.channels + info.channels - 1];
        }
        ring_put(lr, samples);
        st.frames_in += (uint64_t)samples;
    }
    stream_go(2);
    return running ? 0 : ERR_UNSUPPORTED;
#endif
}

#ifdef CALCFORTH_MP3
static void mp3_fill(void) {
    int frames_done = 0;
    if (!stack_room()) return;
    while (!st.eof && RING - ring_count() > 1160 && frames_done < 3) {
        mp3dec_frame_info_t info;
        int n = mp3_frame(&info);
        if (n < 0) {
            st.eof = true;
            break;
        }
        if (n == 0) continue;
        int16_t lr[2 * 1152];
        int ch = info.channels;
        for (int i = 0; i < n; i++) {
            lr[2 * i] = st.pcm[i * ch];
            lr[2 * i + 1] = st.pcm[i * ch + ch - 1];
        }
        ring_put(lr, n);
        st.frames_in += (uint64_t)n;
        frames_done++;
    }
}
#endif

bool snd_stream_playing(void) { return st.kind && !st.done; }

void snd_stream_time(uint32_t *ms, uint32_t *total) {
    *ms = st.kind && st.src_rate ? (uint32_t)((st.frames_out_base + st.frames_out) * 1000 / (uint32_t)st.src_rate) : 0;
    *total = st.kind ? st.total_ms : 0;
}

void snd_stream_info(int *r, int *channels, int *kbps) {
    *r = st.kind ? st.src_rate : 0;
    *channels = st.kind ? st.channels : 0;
    *kbps = st.kind ? st.kbps : 0;
}

void snd_stream_seek(uint32_t ms) {
    if (!st.kind || st.kind == 3) return;   /* a fed stream is moved by whoever feeds it */
    if (st.total_ms && ms > st.total_ms) ms = st.total_ms;
    uint64_t frame = (uint64_t)ms * (uint32_t)st.src_rate / 1000;
    uint64_t pos;
    if (st.kind == 1) {
        uint32_t fb = (uint32_t)(st.channels * st.bits / 8);
        pos = st.data_start + frame * fb;
        if (pos > st.data_start + st.data_len) pos = st.data_start + st.data_len;
    } else {
        pos = st.total_ms ? st.data_start + st.data_len * ms / st.total_ms : st.data_start;
    }
    uint32_t s = lock();
    st.rd = st.wr = 0;
    st.frac = 0;
    st.frames_out = 0;
    st.frames_out_base = frame;
    st.eof = st.done = false;
    unlock(s);
    st.frames_in = st.kind == 1 ? frame : 0;
    fs_seek(st.fh, pos);
#ifdef CALCFORTH_MP3
    if (st.kind == 2) {
        st.in_len = 0;
        mp3dec_init(st.dec);
    }
#endif
}

/* ---------------------------------------------------------------- notes */

typedef struct {
    uint8_t wave, filtered;
    uint16_t attack_ms, release_ms;
    uint16_t decay_ms;      /* time to fall to 1/e, at middle C; 0: it does not fall */
    uint8_t sustain;        /* 0-255, where a note that does not fall stays */
    uint8_t cutoff;         /* the filter at its brightest, in harmonics */
    uint8_t vib_cents;      /* vibrato depth */
} inst_t;

static const inst_t insts[SND_INSTRUMENTS - 1] = {
    {WAVE_PIANO, 1, 2, 300, 3200, 0, 16, 0},     /* piano */
    {WAVE_EPIANO, 1, 2, 250, 2200, 0, 10, 0},    /* electric piano */
    {WAVE_ORGAN, 0, 8, 60, 0, 255, 0, 0},        /* organ */
    {WAVE_STRINGS, 0, 180, 350, 0, 230, 0, 12},  /* strings */
    {WAVE_FLUTE, 0, 70, 120, 0, 230, 0, 10},     /* flute */
    {WAVE_SQUARE, 0, 2, 40, 0, 200, 0, 0},       /* square */
    {WAVE_PLUCK, 1, 1, 120, 900, 0, 24, 0},      /* plucked string */
    {WAVE_MARIMBA, 0, 1, 100, 450, 0, 0, 0},     /* marimba */
};

static uint32_t note_step(int note) {   /* the phase step of a MIDI note's frequency */
    float hz = 440.0f * exp2f((float)(note - 69) / 12.0f);
    return (uint32_t)(hz * 4294967296.0f / (float)rate);
}

static int32_t per_block(uint32_t ms) {   /* how much an envelope moves in a block to take ms */
    uint32_t blocks = ms * rate / 1000 / BLOCK;
    return blocks ? (int32_t)(65536 / blocks) : 65536;
}

static int32_t decay_factor(float tau_ms) {   /* Q16 multiplier per block for a time constant */
    float b = (float)BLOCK * 1000.0f / (float)rate;
    return (int32_t)(65536.0f * expf(-b / tau_ms));
}

static int pick_voice(void) {
    int first = mod.playing ? mod.nch : 0, best = -1;
    uint32_t oldest = 0xFFFFFFFF;
    for (int v = first; v < SND_TONE_VOICE; v++)
        if (voices[v].kind == V_OFF) return v;
    for (int pass = 0; pass < 2 && best < 0; pass++)   /* the oldest dying note, else the oldest */
        for (int v = first; v < SND_TONE_VOICE; v++)
            if ((pass || voices[v].stage == ST_RELEASE) && voices[v].age < oldest) oldest = voices[v].age, best = v;
    return best;
}

static void drum(voice_t *v, int note) {
    v->kind = V_DRUM;
    v->wave = wave_sine;
    v->noise = 0x12345u + (uint32_t)note * 977u;
    v->hp_last = 0;
    v->tone_env = 0;
    v->noise_mix = 0;
    v->sweep = 65536;
    float tone_hz = 0, tone_ms = 1, noise_ms = 1, sweep_to = 1;
    switch (note) {
    case 35: case 36: tone_hz = 150; tone_ms = 160; sweep_to = 0.33f; noise_ms = 1; break;   /* kick */
    case 37: tone_hz = 800; tone_ms = 15; noise_ms = 10; v->noise_mix = 16000; break;       /* side stick */
    case 38: case 40: tone_hz = 185; tone_ms = 70; noise_ms = 130; v->noise_mix = 40000; break; /* snare */
    case 39: noise_ms = 90; v->noise_mix = 65536; break;                                  /* clap */
    case 42: case 44: noise_ms = 40; v->noise_mix = 65536; v->filtered = 2; break;         /* closed hat */
    case 46: noise_ms = 260; v->noise_mix = 65536; v->filtered = 2; break;                 /* open hat */
    case 49: case 57: case 52: case 55: noise_ms = 900; v->noise_mix = 65536; v->filtered = 2; break; /* cymbals */
    case 51: case 53: case 59: noise_ms = 400; v->noise_mix = 50000; v->filtered = 2; tone_hz = 600; tone_ms = 200; break;
    case 41: case 43: case 45: case 47: case 48: case 50:                                  /* toms */
        tone_hz = 70.0f * exp2f((float)(note - 41) / 7.0f); tone_ms = 220; sweep_to = 0.6f; break;
    default: noise_ms = 100; v->noise_mix = 65536; break;
    }
    v->phase = 0;
    v->phase_step = (uint32_t)(tone_hz * 4294967296.0f / (float)rate);
    v->tone_env = tone_hz > 0 ? 65536 : 0;
    v->tone_decay = decay_factor(tone_ms);
    v->env = 65536;
    v->decay = decay_factor(noise_ms > tone_ms ? noise_ms : tone_ms);
    if (sweep_to < 1) v->sweep = (uint32_t)(65536.0f * powf(sweep_to, (float)BLOCK * 1000.0f / (float)rate / 60.0f));
    v->stage = ST_DECAY;
}

static int note_start(int note, int velocity, int instrument) {   /* with the mixer held off */
    int vi = pick_voice();
    if (vi < 0) return -1;
    voice_t *v = &voices[vi];
    v->kind = V_OFF;
    v->note = (uint8_t)note;
    v->inst = (uint8_t)instrument;
    v->owner = 0;
    v->age = ++age_counter;
    v->level = 0;
    v->lp = 0;
    v->filtered = 0;
    v->pan = 128;
    /* louder for a harder key, and the high notes a little quieter */
    v->gain = (int32_t)(velocity * velocity * 2) * (note > 72 ? 96 - (note - 72) / 2 : 96) / 96;
    if (instrument == SND_INSTRUMENTS - 1) {
        drum(v, note);
        v->gain = velocity * velocity * 2;
    } else {
        const inst_t *in = &insts[instrument];
        v->wave = waves[in->wave];
        v->phase = 0;
        v->base_step = v->phase_step = note_step(note);
        v->env = 0;
        v->stage = ST_ATTACK;
        v->attack = per_block(in->attack_ms);
        v->release = (int32_t)in->release_ms;
        if (in->decay_ms) {   /* lower notes ring longer */
            float tau = in->decay_ms * exp2f((float)(60 - note) / 12.0f * 0.7f);
            v->decay = decay_factor(tau);
            v->sustain = 0;
        } else {
            v->decay = 65536;
            v->sustain = in->sustain * 257;
        }
        v->filtered = in->filtered;
        v->cutoff = in->cutoff;
        v->vib_depth = (uint32_t)(in->vib_cents * 38);   /* cents to 1/65536 of the step */
        v->vib_phase = 0;
        v->vib_step = (uint32_t)(5.5f * 256.0f * BLOCK / (float)rate * 65536.0f);
        v->kind = V_WAVE;
    }
    return vi;
}

int snd_note_on(int note, int velocity, int instrument) {
    if (note < 0 || note > 127 || instrument < 0 || instrument >= SND_INSTRUMENTS) return -1;
    if (velocity < 1) velocity = 1;
    if (velocity > 127) velocity = 127;
    if (!start()) return -1;
    uint32_t s = lock();
    int vi = note_start(note, velocity, instrument);
    unlock(s);
    return vi;
}

static void note_release(voice_t *v) {
    if ((v->kind == V_WAVE || v->kind == V_DRUM) && v->stage != ST_RELEASE) {
        v->stage = ST_RELEASE;
        v->decay = decay_factor(v->kind == V_DRUM ? 60.0f : (float)(v->release > 0 ? v->release : 1) / 3.0f);
    }
}

void snd_note_off(int vi) {
    if (vi < 0 || vi >= SND_VOICES) return;
    uint32_t s = lock();
    if (voices[vi].owner == 0) note_release(&voices[vi]);
    unlock(s);
}

int snd_voice_note(int vi) {   /* the note a voice holds (not one dying away), or -1 */
    if (vi < 0 || vi >= SND_VOICES) return -1;
    voice_t *v = &voices[vi];
    if (v->kind == V_OFF || v->stage == ST_RELEASE || (v->owner != 0 && v->owner != 3)) return -1;
    return v->note;
}

void snd_notes_off(void) {
    for (int v = 0; v < SND_VOICES; v++)
        if (voices[v].owner == 0) snd_note_off(v);
}

bool snd_tone(uint32_t freq, int volume) {   /* TONE and PLAY through the engine */
    if (!running || manual) return false;
    uint32_t s = lock();
    voice_t *v = &voices[SND_TONE_VOICE];
    if (freq == 0 || volume <= 0) {
        if (v->owner == 2) v->kind = V_OFF;
    } else {
        v->kind = V_OFF;
        v->owner = 2;
        v->wave = wave_square;
        v->phase_step = v->base_step = (uint32_t)((float)freq * 4294967296.0f / (float)rate);
        v->env = 65536;
        v->stage = ST_ATTACK;
        v->attack = 65536;
        v->decay = 65536;
        v->sustain = 65536;
        v->gain = 32767;   /* VOLUME sets the level, as for everything else */
        v->filtered = 0;
        v->vib_depth = 0;
        v->pan = 128;
        v->kind = V_WAVE;
    }
    unlock(s);
    return true;
}

/* ---------------------------------------------------------------- mixing */

static void mix_sample(voice_t *v, int32_t *acc, int n) {
    if (v->vol <= 0) return;
    int32_t gl = v->vol * (256 - v->pan), gr = v->vol * v->pan;   /* 64 * 256 at most */
    const int8_t *d = v->data;
    uint32_t pos = v->pos, frac = v->frac, step = v->step;
    uint32_t end = v->loop_end > v->loop_start ? v->loop_end : v->len;
    int32_t peak = 0;
    for (int i = 0; i < n; i++) {
        int32_t s0 = d[pos], s1;
        if (pos + 1 < end)
            s1 = d[pos + 1];
        else
            s1 = v->loop_end > v->loop_start ? d[v->loop_start] : 0;
        int32_t smp = s0 + (((s1 - s0) * (int32_t)(frac >> 1)) >> 15);
        acc[2 * i] += smp * gl >> mod.shift;
        acc[2 * i + 1] += smp * gr >> mod.shift;
        int32_t a = smp < 0 ? -smp : smp;
        if (a > peak) peak = a;
        frac += step & 0xFFFF;
        pos += (step >> 16) + (frac >> 16);
        frac &= 0xFFFF;
        if (pos >= end) {
            if (v->loop_end > v->loop_start) {
                uint32_t ll = v->loop_end - v->loop_start;
                while (pos >= v->loop_end) pos -= ll;
            } else {
                v->kind = V_OFF;
                break;
            }
        }
    }
    v->pos = pos;
    v->frac = frac;
    int lv = peak * v->vol / 32;
    v->level = (uint8_t)(lv > 255 ? 255 : lv);
}

static void envelope(voice_t *v) {   /* once a block */
    switch (v->stage) {
    case ST_ATTACK:
        v->env += v->attack;
        if (v->env >= 65536) {
            v->env = 65536;
            v->stage = ST_DECAY;
        }
        break;
    case ST_DECAY:
        if (v->env > v->sustain) {
            v->env = (int32_t)(((int64_t)v->env * v->decay) >> 16);
            if (v->env < v->sustain) v->env = v->sustain;
        }
        if (v->env < 16 && v->sustain == 0) v->kind = V_OFF;
        break;
    case ST_RELEASE:
        v->env = (int32_t)(((int64_t)v->env * v->decay) >> 16);
        if (v->env < 16) v->kind = V_OFF;
        break;
    }
}

static void mix_wave(voice_t *v, int32_t *acc, int n) {
    envelope(v);
    if (v->kind == V_OFF) return;
    uint32_t step = v->phase_step;
    if (v->vib_depth) {   /* vibrato */
        v->vib_phase += v->vib_step;
        int32_t sv = wave_sine[v->vib_phase >> 24];   /* +-30000 */
        int64_t d = (int64_t)v->base_step * (int64_t)v->vib_depth * sv / (65536LL * 30000);
        step = (uint32_t)((int64_t)v->base_step + d);
    }
    int32_t g = (int32_t)(((int64_t)v->env * v->gain) >> 16);   /* Q15 */
    int32_t gl = g * (256 - v->pan) >> 8, gr = g * v->pan >> 8;
    int32_t k = 65536;
    if (v->filtered) {   /* the cutoff falls with the envelope: brightest at the start */
        uint32_t harm = 2 + (uint32_t)(((int64_t)v->cutoff * v->env) >> 16);
        uint64_t kk = (uint64_t)step * harm * 6;   /* about 2 pi f / rate, Q32 */
        k = kk >= (1ULL << 32) ? 65536 : (int32_t)(kk >> 16);
        if (k < 600) k = 600;
    }
    const int16_t *w = v->wave;
    uint32_t ph = v->phase;
    int32_t lp = v->lp, peak = 0;
    for (int i = 0; i < n; i++) {
        uint32_t a = ph >> 24;
        int32_t s0 = w[a], s1 = w[(a + 1) & 255];
        int32_t smp = s0 + (((s1 - s0) * (int32_t)((ph >> 9) & 0x7FFF)) >> 15);
        if (k < 65536) {
            lp += (int32_t)(((int64_t)(smp - lp) * k) >> 16);
            smp = lp;
        }
        acc[2 * i] += (smp * (gl >> 4)) >> 10;
        acc[2 * i + 1] += (smp * (gr >> 4)) >> 10;
        int32_t ab = smp < 0 ? -smp : smp;
        if (ab > peak) peak = ab;
        ph += step;
    }
    v->phase = ph;
    v->lp = lp;
    int lv = (int)(((int64_t)peak * g) >> 22);
    v->level = (uint8_t)(lv > 255 ? 255 : lv);
}

static void mix_drum(voice_t *v, int32_t *acc, int n) {
    envelope(v);
    if (v->kind == V_OFF) return;
    v->tone_env = (int32_t)(((int64_t)v->tone_env * v->tone_decay) >> 16);
    v->phase_step = (uint32_t)(((uint64_t)v->phase_step * v->sweep) >> 16);
    int32_t g = (int32_t)(((int64_t)v->env * v->gain) >> 16);
    int32_t tg = (int32_t)(((int64_t)v->tone_env * v->gain) >> 16);
    int32_t nm = v->noise_mix;
    uint32_t ph = v->phase, nz = v->noise;
    int32_t last = v->hp_last, peak = 0;
    for (int i = 0; i < n; i++) {
        nz ^= nz << 13;
        nz ^= nz >> 17;
        nz ^= nz << 5;
        int32_t noise = (int16_t)(nz >> 16);
        if (v->filtered == 2) {   /* a high-pass: the difference of two samples */
            int32_t d = noise - last;
            last = noise;
            noise = d >> 1;
        }
        int32_t smp = (int32_t)(((int64_t)noise * nm >> 16) * g >> 15);
        if (tg) smp += wave_sine[ph >> 24] * tg >> 15;
        ph += v->phase_step;
        acc[2 * i] += smp;
        acc[2 * i + 1] += smp;
        int32_t ab = smp < 0 ? -smp : smp;
        if (ab > peak) peak = ab;
    }
    v->phase = ph;
    v->noise = nz;
    v->hp_last = last;
    v->level = (uint8_t)(peak >> 7 > 255 ? 255 : peak >> 7);
}

/* ---------------------------------------------------------------- the MOD player: ticks */

static void mod_trigger(int c, mchan_t *ch, int offset) {
    voice_t *v = &voices[c];
    msample_t *sm = &mod.smp[ch->sample];
    if (!ch->sample || !sm->len) {
        v->kind = V_OFF;
        return;
    }
    v->kind = V_OFF;
    v->owner = 1;
    v->data = sm->data;
    v->len = sm->len;
    if (sm->loop_len > 2) {
        v->loop_start = sm->loop_start;
        v->loop_end = sm->loop_start + sm->loop_len;
        if (v->loop_end > sm->len) v->loop_end = sm->len;
    } else
        v->loop_start = v->loop_end = 0;
    v->pos = (uint32_t)offset;
    v->frac = 0;
    if (v->pos >= sm->len) return;   /* an offset past the end: silence, as in ProTracker */
    v->kind = V_SAMPLE;
    v->age = ++age_counter;
}

static void mod_vibrato(mchan_t *ch) {
    int pos = ch->vib_pos & 63, d;
    switch (ch->vib_wave & 3) {
    case 1: d = 255 - pos * 8; break;
    case 2: d = pos < 32 ? 255 : -255; break;
    case 3: d = (rand() & 511) - 255; break;
    default: d = pos < 32 ? vib_sine[pos] : -vib_sine[pos - 32]; break;
    }
    ch->period_out = ch->period + d * ch->vib_depth / 128;
    ch->vib_pos = (ch->vib_pos + ch->vib_speed) & 63;
}

static void mod_tremolo(mchan_t *ch) {
    int pos = ch->trem_pos & 63, d;
    switch (ch->trem_wave & 3) {
    case 1: d = 255 - pos * 8; break;
    case 2: d = pos < 32 ? 255 : -255; break;
    case 3: d = (rand() & 511) - 255; break;
    default: d = pos < 32 ? vib_sine[pos] : -vib_sine[pos - 32]; break;
    }
    int vol = ch->volume + d * ch->trem_depth / 64;
    ch->vol_out = vol < 0 ? 0 : vol > 64 ? 64 : vol;
    ch->trem_pos = (ch->trem_pos + ch->trem_speed) & 63;
}

static void vol_slide(mchan_t *ch, int p) {
    if (p >> 4)
        ch->volume += p >> 4;
    else
        ch->volume -= p & 15;
    if (ch->volume > 64) ch->volume = 64;
    if (ch->volume < 0) ch->volume = 0;
}

static void tone_porta(mchan_t *ch) {
    if (!ch->target) return;
    if (ch->period < ch->target) {
        ch->period += ch->porta_speed;
        if (ch->period > ch->target) ch->period = ch->target;
    } else if (ch->period > ch->target) {
        ch->period -= ch->porta_speed;
        if (ch->period < ch->target) ch->period = ch->target;
    }
}

static void clamp_period(mchan_t *ch) {
    if (ch->period < 113) ch->period = 113;
    if (ch->period > 856) ch->period = 856;
}

static void mod_row(void) {   /* tick 0 of a row: the notes, and the effects that act at once */
    int pat = mod.orders[mod.order];
    const uint8_t *row = mod.patterns + ((uint32_t)pat * 64 + (uint32_t)mod.row) * (uint32_t)mod.nch * 4;
    for (int c = 0; c < mod.nch; c++) {
        mchan_t *ch = &mod.ch[c];
        const uint8_t *n = row + c * 4;
        int smp = (n[0] & 0xF0) | (n[2] >> 4);
        int period = ((n[0] & 15) << 8) | n[1];
        int eff = n[2] & 15, p = n[3];
        if (smp > mod.nsamples) smp = 0;
        ch->effect = eff;
        ch->param = p;
        ch->period_out = ch->period;
        ch->cut_tick = -1;
        ch->delay_note = 0;
        if (smp) {
            ch->sample = smp;
            ch->volume = mod.smp[smp].volume;
            ch->finetune = mod.smp[smp].finetune;
        }
        if (eff == 0xE && (p >> 4) == 5) ch->finetune = (p & 15) > 7 ? (p & 15) - 16 : p & 15;
        if (period) {
            int note = note_of(period);
            int fp = ft_period(note, ch->finetune);
            if (eff == 3 || eff == 5) {
                ch->target = fp;
            } else if (eff == 0xE && (p >> 4) == 0xD && (p & 15)) {
                ch->delay_note = p & 15;
                ch->delay_period = fp;
                ch->note = note;
            } else {
                ch->note = note;
                ch->period = ch->period_out = fp;
                ch->target = 0;
                if (!(ch->vib_wave & 4)) ch->vib_pos = 0;
                if (!(ch->trem_wave & 4)) ch->trem_pos = 0;
                int offset = 0;
                if (eff == 9) {
                    if (p) ch->offset_mem = p;
                    offset = ch->offset_mem * 256;
                }
                mod_trigger(c, ch, offset);
            }
        }
        switch (eff) {
        case 3:
            if (p) ch->porta_speed = p;
            break;
        case 4:
            if (p & 15) ch->vib_depth = p & 15;
            if (p >> 4) ch->vib_speed = p >> 4;
            break;
        case 7:
            if (p & 15) ch->trem_depth = p & 15;
            if (p >> 4) ch->trem_speed = p >> 4;
            break;
        case 8:
            voices[c].pan = p;
            break;
        case 0xB:
            mod.next_order = p;
            if (mod.next_row < 0) mod.next_row = 0;
            break;
        case 0xC:
            ch->volume = p > 64 ? 64 : p;
            break;
        case 0xD:
            if (mod.next_order < 0) mod.next_order = mod.order + 1;
            mod.next_row = (p >> 4) * 10 + (p & 15);
            if (mod.next_row > 63) mod.next_row = 0;
            break;
        case 0xE:
            switch (p >> 4) {
            case 1: ch->period -= p & 15; clamp_period(ch); break;
            case 2: ch->period += p & 15; clamp_period(ch); break;
            case 4: ch->vib_wave = p & 15; break;
            case 6:
                if ((p & 15) == 0)
                    ch->loop_row = mod.row;
                else if (ch->loop_count == 0) {
                    ch->loop_count = p & 15;
                    mod.next_row = ch->loop_row;
                    if (mod.next_order < 0) mod.next_order = mod.order;
                } else if (--ch->loop_count) {
                    mod.next_row = ch->loop_row;
                    if (mod.next_order < 0) mod.next_order = mod.order;
                }
                break;
            case 7: ch->trem_wave = p & 15; break;
            case 8: voices[c].pan = (p & 15) * 17; break;
            case 9: ch->retrig = p & 15; break;
            case 0xA: vol_slide(ch, (p & 15) << 4); break;
            case 0xB: vol_slide(ch, p & 15); break;
            case 0xC: ch->cut_tick = p & 15; if (ch->cut_tick == 0) ch->volume = 0; break;
            case 0xE: mod.pattern_delay = p & 15; break;
            }
            break;
        case 0xF:
            if (p == 0)
                ;   /* F00 stops ProTracker; here it does nothing */
            else if (p < 32)
                mod.speed = p;
            else {
                mod.tempo = p;
                mod.tick_frames = rate * 5 / (2 * (uint32_t)p);
            }
            break;
        }
        ch->vol_out = ch->volume;   /* vibrato and tremolo start on the next tick */
        ch->period_out = ch->period;
    }
}

static void mod_effects(void) {   /* the ticks after the first */
    int tick = mod.tick % mod.speed;   /* a row held by EEx goes on counting from 0 */
    for (int c = 0; c < mod.nch; c++) {
        mchan_t *ch = &mod.ch[c];
        int p = ch->param;
        ch->vol_out = ch->volume;
        ch->period_out = ch->period;
        switch (ch->effect) {
        case 0:
            if (p) {
                int k = tick % 3, add = k == 1 ? p >> 4 : k == 2 ? p & 15 : 0;
                ch->period_out = ft_period(ch->note + add, ch->finetune);
            }
            break;
        case 1: ch->period -= p; if (ch->period < 113) ch->period = 113; ch->period_out = ch->period; break;
        case 2: ch->period += p; if (ch->period > 856) ch->period = 856; ch->period_out = ch->period; break;
        case 3: tone_porta(ch); ch->period_out = ch->period; break;
        case 4: mod_vibrato(ch); break;
        case 5: tone_porta(ch); ch->period_out = ch->period; vol_slide(ch, p); ch->vol_out = ch->volume; break;
        case 6: mod_vibrato(ch); vol_slide(ch, p); ch->vol_out = ch->volume; break;
        case 7: mod_tremolo(ch); break;
        case 0xA: vol_slide(ch, p); ch->vol_out = ch->volume; break;
        case 0xE:
            switch (p >> 4) {
            case 9:
                if (ch->retrig && tick % ch->retrig == 0) mod_trigger(c, ch, 0);
                break;
            case 0xC:
                if (tick == ch->cut_tick) ch->volume = ch->vol_out = 0;
                break;
            case 0xD:
                if (mod.tick == ch->delay_note) {   /* once, in the row's first ticks */
                    ch->period = ch->period_out = ch->delay_period;
                    if (!(ch->vib_wave & 4)) ch->vib_pos = 0;
                    mod_trigger(c, ch, 0);
                }
                break;
            }
            break;
        }
    }
}

static void mod_end(void) {
    mod.playing = false;
    for (int c = 0; c < mod.nch; c++)
        if (voices[c].owner == 1) voices[c].kind = V_OFF, voices[c].owner = 0;
}

static void mod_advance(void) {   /* to the next row, or where a jump or a break says */
    int order = mod.order, row = mod.row + 1;
    if (mod.next_order >= 0 || mod.next_row >= 0) {
        order = mod.next_order >= 0 ? mod.next_order : order + 1;
        row = mod.next_row >= 0 ? mod.next_row : 0;
        if (mod.next_order >= 0 && mod.next_order == mod.order && mod.next_row >= 0) order = mod.order;
    }
    mod.next_order = mod.next_row = -1;
    if (row >= 64) row = 0, order++;
    if (order >= mod.song_len) order = mod.restart < mod.song_len ? mod.restart : 0;
    if (order != mod.order) {
        if (mod.visited[order >> 3] & (1 << (order & 7))) {   /* back to a part already played */
            if (!mod_looping) {
                mod_end();
                return;
            }
            memset(mod.visited, 0, sizeof mod.visited);
        }
        mod.visited[order >> 3] |= (uint8_t)(1 << (order & 7));
    }
    mod.order = order;
    mod.row = row;
}

static void mod_tick(void) {
    if (mod.tick >= mod.speed * (1 + mod.delay_count)) {   /* the next row */
        mod.tick = 0;
        mod.delay_count = 0;
        mod_advance();
        if (!mod.playing) return;
    }
    if (mod.tick == 0) {
        mod_row();
        if (mod.pattern_delay) mod.delay_count = mod.pattern_delay, mod.pattern_delay = 0;
    } else
        mod_effects();
    for (int c = 0; c < mod.nch; c++) {   /* what the voices play this tick */
        mchan_t *ch = &mod.ch[c];
        voice_t *v = &voices[c];
        v->vol = ch->vol_out;
        int p = ch->period_out ? ch->period_out : ch->period;
        if (p) v->step = period_step(p);
    }
    mod.tick++;
}

int snd_mod_play(const uint8_t *d, uint32_t size) {
    snd_mod_stop();
    if (size < 600) return ERR_SOUND_FORMAT;
    int nch = 0, nsamples = 31;
    if (size >= 1084) {
        const uint8_t *sig = d + 1080;
        if (!memcmp(sig, "M.K.", 4) || !memcmp(sig, "M!K!", 4) || !memcmp(sig, "FLT4", 4) || !memcmp(sig, "4CHN", 4) ||
            !memcmp(sig, "M&K!", 4) || !memcmp(sig, "N.T.", 4))
            nch = 4;
        else if (!memcmp(sig, "6CHN", 4))
            nch = 6;
        else if (!memcmp(sig, "8CHN", 4) || !memcmp(sig, "FLT8", 4) || !memcmp(sig, "OKTA", 4) || !memcmp(sig, "CD81", 4))
            nch = 8;
        else if (sig[1] >= '0' && sig[1] <= '9' && sig[0] >= '0' && sig[0] <= '9' && !memcmp(sig + 2, "CH", 2))
            nch = (sig[0] - '0') * 10 + sig[1] - '0';
        else if (!memcmp(sig, "TDZ", 3) && sig[3] >= '1' && sig[3] <= '8')
            nch = sig[3] - '0';
    }
    if (nch == 0) {   /* no tag: an old Soundtracker file, 15 samples and four channels */
        nch = 4;
        nsamples = 15;
    }
    if (nch < 1 || nch > 8) return ERR_SOUND_FORMAT;
    uint32_t hdr = nsamples == 31 ? 1084 : 600;
    const uint8_t *song = d + 20 + nsamples * 30;
    int song_len = song[0], restart = song[1];
    if (song_len < 1 || song_len > 128) return ERR_SOUND_FORMAT;
    int npat = 0;
    for (int i = 0; i < 128; i++)
        if (song[2 + i] + 1 > npat) npat = song[2 + i] + 1;
    if (npat > 100 && nsamples == 15) return ERR_SOUND_FORMAT;
    uint32_t pat_bytes = (uint32_t)npat * 64 * (uint32_t)nch * 4;
    if (hdr + pat_bytes > size) return ERR_SOUND_FORMAT;
    uint32_t s = lock();
    memset(&mod, 0, sizeof mod);
    mod.data = d;
    mod.size = size;
    mod.nch = nch;
    mod.shift = nch > 4 ? 7 : 6;
    mod.nsamples = nsamples;
    mod.song_len = song_len;
    mod.restart = restart < song_len ? restart : 0;
    mod.orders = song + 2;
    mod.patterns = d + hdr;
    mod.npat = npat;
    uint32_t at = hdr + pat_bytes;
    for (int i = 1; i <= nsamples; i++) {   /* the samples follow the patterns, in order */
        const uint8_t *h = d + 20 + (i - 1) * 30 + 22;
        msample_t *sm = &mod.smp[i];
        uint32_t len = (uint32_t)(h[0] << 8 | h[1]) * 2;
        sm->finetune = (h[2] & 15) > 7 ? (h[2] & 15) - 16 : h[2] & 15;
        sm->volume = h[3] > 64 ? 64 : h[3];
        sm->loop_start = (uint32_t)(h[4] << 8 | h[5]) * 2;
        sm->loop_len = (uint32_t)(h[6] << 8 | h[7]) * 2;
        if (nsamples == 15) sm->loop_start /= 2;   /* Soundtracker gave the loop's start in bytes */
        if (at >= size) len = 0;
        if (at + len > size) len = size - at;
        sm->data = (const int8_t *)(d + at);
        sm->len = len;
        if (sm->loop_start >= len) sm->loop_len = 0;
        if (sm->loop_start + sm->loop_len > len) sm->loop_len = len - sm->loop_start;
        at += len;
    }
    for (int c = 0; c < nch; c++) {
        voices[c].kind = V_OFF;
        voices[c].owner = 1;
        voices[c].pan = chan_pan(c);
    }
    mod.speed = 6;
    mod.tempo = 125;
    mod.tick_frames = rate * 5 / 250;
    mod.tick_left = 0;
    mod.next_order = mod.next_row = -1;
    mod.visited[0] = 1;
    mod.playing = true;
    unlock(s);
    if (!start()) {
        mod.playing = false;
        return ERR_UNSUPPORTED;
    }
    return 0;
}

void snd_mod_stop(void) {
    uint32_t s = lock();
    if (mod.playing) mod_end();
    for (int c = 0; c < 8; c++)
        if (voices[c].owner == 1) voices[c].owner = 0, voices[c].kind = V_OFF;
    unlock(s);
}

bool snd_mod_playing(void) { return mod.playing; }
void snd_mod_position(int *order, int *row) {
    *order = mod.order;
    *row = mod.row;
}
void snd_mod_loop(bool on) { mod_looping = on; }
void snd_mod_info(int *orders, int *channels) {
    *orders = mod.data ? mod.song_len : 0;
    *channels = mod.data ? mod.nch : 0;
}
int snd_mod_samples(void) { return mod.data ? mod.nsamples : 0; }
uint32_t snd_mod_cell(int order, int row, int ch) {   /* a pattern's note, 4 bytes big-endian; 0 if none */
    if (!mod.data || order < 0 || order >= mod.song_len || row < 0 || row > 63 || ch < 0 || ch >= mod.nch) return 0;
    int p = mod.orders[order];
    if (p >= mod.npat) return 0;
    const uint8_t *c = mod.patterns + (((uint32_t)p * 64 + (uint32_t)row) * (uint32_t)mod.nch + (uint32_t)ch) * 4;
    return (uint32_t)c[0] << 24 | (uint32_t)c[1] << 16 | (uint32_t)c[2] << 8 | c[3];
}
int snd_mod_pattern(int order) { return mod.data && order >= 0 && order < mod.song_len ? mod.orders[order] : -1; }
void snd_mod_jump(int order) {
    if (!mod.playing || order < 0) return;
    if (order >= mod.song_len) order = mod.song_len - 1;
    uint32_t s = lock();
    mod.order = order;
    mod.row = 0;
    mod.tick = 0;
    mod.next_order = mod.next_row = -1;
    mod.pattern_delay = mod.delay_count = 0;
    memset(mod.visited, 0, sizeof mod.visited);
    mod.visited[order >> 3] |= (uint8_t)(1 << (order & 7));
    for (int c = 0; c < mod.nch; c++) mod.ch[c].loop_count = 0, mod.ch[c].loop_row = 0;
    unlock(s);
}

/* ---------------------------------------------------------------- MIDI files */

#define MIDI_TRACKS 32

typedef struct {
    const uint8_t *start, *p, *end;
    uint32_t tick;              /* when the next event comes, in ticks */
    uint8_t status;             /* running status */
    bool done;
} mtrack_t;

typedef struct {
    int ntracks;
    uint32_t tpq, tps;          /* ticks per quarter note; or per second (SMPTE times) */
    mtrack_t tr[MIDI_TRACKS];
    uint32_t tempo;             /* microseconds per quarter note */
    uint32_t tick_base;         /* the tick and the time of the last change of tempo */
    uint64_t us_base;
    uint64_t us_now, us_total, us_last;
    uint32_t frame_us, us_frac; /* microseconds per output frame, 16.16 */
    uint8_t prog[16], vol[16], expr[16];
    bool sustain[16];
    int32_t bend[16];           /* the step's multiplier, Q16 */
    int8_t voice[16][128];      /* the voice playing each channel's note, or -1 */
    uint32_t held[16][4];       /* notes let go while the pedal was down */
} midi_t;

static midi_t *mid;
static volatile bool midi_playing;
static bool midi_looping;

/* General MIDI's programs, eight at a time, to the instruments */
static const uint8_t gm_inst[16] = {0, 7, 2, 6, 6, 3, 3, 5, 4, 4, 5, 3, 1, 6, 7, 5};

static uint32_t be32(const uint8_t *p) { return (uint32_t)p[0] << 24 | (uint32_t)p[1] << 16 | (uint32_t)p[2] << 8 | p[3]; }

static uint32_t vlq(const uint8_t **pp, const uint8_t *end) {   /* a variable-length number */
    uint32_t v = 0;
    const uint8_t *p = *pp;
    for (int i = 0; i < 4 && p < end; i++) {
        uint8_t b = *p++;
        v = v << 7 | (b & 0x7F);
        if (!(b & 0x80)) break;
    }
    *pp = p;
    return v;
}

static uint64_t tick_us(uint32_t tick) {
    uint64_t d = (uint64_t)(tick - mid->tick_base);
    if (mid->tps) return mid->us_base + d * 1000000u / mid->tps;
    return mid->us_base + d * mid->tempo / mid->tpq;
}

static void track_delta(mtrack_t *t) {   /* the next event's time */
    if (t->p >= t->end) {
        t->done = true;
        return;
    }
    t->tick += vlq(&t->p, t->end);
}

static int midi_inst(int ch) {
    if (ch == 9) return SND_INSTRUMENTS - 1;
    int p = mid->prog[ch];
    return p == 4 || p == 5 ? 1 : gm_inst[p >> 3];
}

static void midi_bend_voice(voice_t *v, int ch) {
    if (v->kind != V_WAVE) return;
    v->base_step = (uint32_t)(((uint64_t)note_step(v->note) * (uint32_t)mid->bend[ch]) >> 16);
    v->phase_step = v->base_step;
}

static void midi_release(int ch, int note) {
    int vi = mid->voice[ch][note];
    if (vi < 0) return;
    mid->voice[ch][note] = -1;
    voice_t *v = &voices[vi];
    if (v->owner == 3 && v->note == note && v->chan == ch) note_release(v);
}

static void midi_release_all(int ch) {   /* ch -1: every channel */
    for (int c = 0; c < 16; c++)
        if (ch < 0 || c == ch) {
            for (int n = 0; n < 128; n++) midi_release(c, n);
            memset(mid->held[c], 0, sizeof mid->held[c]);
        }
}

static void channel_event(int type, int ch, int a, int b, bool sound) {
    switch (type) {
    case 0x90:
        if (b) {
            if (!sound) break;
            midi_release(ch, a);
            mid->held[ch][a >> 5] &= ~(1u << (a & 31));
            int vel = b * mid->vol[ch] * mid->expr[ch] / (127 * 127);
            int vi = note_start(a, vel < 1 ? 1 : vel, midi_inst(ch));
            if (vi >= 0) {
                voices[vi].owner = 3;
                voices[vi].chan = (uint8_t)ch;
                if (mid->bend[ch] != 65536) midi_bend_voice(&voices[vi], ch);
                mid->voice[ch][a] = (int8_t)vi;
            }
            break;
        }
        /* a note on with velocity 0 is a note off */
        /* fall through */
    case 0x80:
        if (!sound || ch == 9) break;   /* drums ring on by themselves */
        if (mid->sustain[ch])
            mid->held[ch][a >> 5] |= 1u << (a & 31);
        else
            midi_release(ch, a);
        break;
    case 0xB0:
        if (a == 7)
            mid->vol[ch] = (uint8_t)b;
        else if (a == 11)
            mid->expr[ch] = (uint8_t)b;
        else if (a == 64) {   /* the sustain pedal */
            bool on = b >= 64;
            if (mid->sustain[ch] && !on && sound)
                for (int n = 0; n < 128; n++)
                    if (mid->held[ch][n >> 5] & (1u << (n & 31))) midi_release(ch, n);
            if (!on) memset(mid->held[ch], 0, sizeof mid->held[ch]);
            mid->sustain[ch] = on;
        } else if (a == 120 || a == 123) {   /* all sound off, all notes off */
            if (sound) midi_release_all(ch);
        } else if (a == 121) {   /* reset the controllers */
            mid->expr[ch] = 127;
            mid->sustain[ch] = false;
            mid->bend[ch] = 65536;
        }
        break;
    case 0xC0: mid->prog[ch] = (uint8_t)a; break;
    case 0xE0: {   /* pitch bend, two semitones either way */
        int v = (b << 7 | a) - 8192;
        mid->bend[ch] = (int32_t)(65536.0f * exp2f((float)v / 49152.0f));
        if (sound)
            for (int i = 0; i < SND_VOICES; i++)
                if (voices[i].owner == 3 && voices[i].chan == ch) midi_bend_voice(&voices[i], ch);
        break;
    }
    }
}

static void midi_event(mtrack_t *t, bool sound) {   /* a track's next event, which is due */
    const uint8_t *p = t->p, *end = t->end;
    if (p >= end) {
        t->done = true;
        return;
    }
    mid->us_last = tick_us(t->tick);
    uint8_t s = *p;
    if (s & 0x80) {
        p++;
        if (s < 0xF0) t->status = s;
    } else
        s = t->status;   /* running status */
    if (!(s & 0x80)) {
        t->done = true;
        return;
    }
    if (s == 0xFF) {   /* a meta event: the tempo, or the end of the track */
        if (p >= end) {
            t->done = true;
            return;
        }
        uint8_t type = *p++;
        uint32_t len = vlq(&p, end);
        if (len > (uint32_t)(end - p)) len = (uint32_t)(end - p);
        if (type == 0x51 && len >= 3) {
            mid->us_base = tick_us(t->tick);
            mid->tick_base = t->tick;
            uint32_t tempo = (uint32_t)p[0] << 16 | p[1] << 8 | p[2];
            if (tempo) mid->tempo = tempo;
        } else if (type == 0x2F) {
            t->p = end;
            t->done = true;
            return;
        }
        p += len;
    } else if (s == 0xF0 || s == 0xF7) {   /* system exclusive: passed over */
        uint32_t len = vlq(&p, end);
        p += len > (uint32_t)(end - p) ? (uint32_t)(end - p) : len;
    } else {
        int hi = s & 0xF0, n = hi == 0xC0 || hi == 0xD0 ? 1 : 2;
        if (p + n > end) {
            t->done = true;
            return;
        }
        int a = p[0] & 127, b = n > 1 ? p[1] & 127 : 0;
        p += n;
        channel_event(hi, s & 15, a, b, sound);
    }
    t->p = p;
    track_delta(t);
}

static int midi_next(void) {   /* the track with the next event, or -1 at the end */
    int best = -1;
    uint32_t bt = 0xFFFFFFFF;
    for (int i = 0; i < mid->ntracks; i++)
        if (!mid->tr[i].done && mid->tr[i].tick < bt) bt = mid->tr[i].tick, best = i;
    return best;
}

static void midi_reset(void) {   /* back to the start */
    for (int i = 0; i < mid->ntracks; i++) {
        mtrack_t *t = &mid->tr[i];
        t->p = t->start;
        t->tick = 0;
        t->status = 0;
        t->done = false;
        track_delta(t);
    }
    mid->tempo = 500000;
    mid->tick_base = 0;
    mid->us_base = mid->us_now = mid->us_last = 0;
    mid->us_frac = 0;
    for (int c = 0; c < 16; c++) {
        mid->prog[c] = 0;
        mid->vol[c] = 100;
        mid->expr[c] = 127;
        mid->sustain[c] = false;
        mid->bend[c] = 65536;
    }
    memset(mid->voice, -1, sizeof mid->voice);
    memset(mid->held, 0, sizeof mid->held);
}

static void midi_run_to(uint64_t us) {   /* everything before a time, without sound */
    int i;
    while ((i = midi_next()) >= 0 && tick_us(mid->tr[i].tick) < us) midi_event(&mid->tr[i], false);
    mid->us_now = us;
}

static void midi_frames(int n) {   /* the events due, then n frames of time */
    for (int guard = 0; guard < 1000; guard++) {
        int i = midi_next();
        if (i < 0) {   /* the end */
            if (midi_looping) {
                midi_reset();
                continue;
            }
            midi_playing = false;
            return;
        }
        if (tick_us(mid->tr[i].tick) > mid->us_now) break;
        midi_event(&mid->tr[i], true);
    }
    mid->us_frac += mid->frame_us * (uint32_t)n;
    mid->us_now += mid->us_frac >> 16;
    mid->us_frac &= 0xFFFF;
}

void snd_midi_stop(void) {
    uint32_t s = lock();
    if (mid) {
        midi_playing = false;
        midi_release_all(-1);
        for (int v = 0; v < SND_VOICES; v++)
            if (voices[v].owner == 3) voices[v].owner = 0;
    }
    midi_t *m = mid;
    mid = NULL;
    unlock(s);
    snd_free(m);
}

int snd_midi_play(const uint8_t *d, uint32_t size) {
    snd_midi_stop();
    if (size < 14 || memcmp(d, "MThd", 4)) return ERR_SOUND_FORMAT;
    uint32_t hl = be32(d + 4);
    int format = d[8] << 8 | d[9], div = d[12] << 8 | d[13];
    if (hl < 6 || hl > size - 8 || format > 1) return ERR_SOUND_FORMAT;
    midi_t *m = snd_alloc(sizeof *m);
    if (!m) return ERR_ALLOCATE;
    memset(m, 0, sizeof *m);
    if (div & 0x8000) {   /* SMPTE: frames a second, and ticks a frame */
        int fps = 256 - (div >> 8);
        m->tps = (uint32_t)(fps * (div & 255));
        if (!m->tps) m->tps = 1000;
    } else
        m->tpq = div ? (uint32_t)div : 96;
    uint32_t at = 8 + hl;
    while (at + 8 <= size && m->ntracks < MIDI_TRACKS) {   /* the tracks, passing over other chunks */
        uint32_t len = be32(d + at + 4);
        if (len > size - at - 8) len = size - at - 8;
        if (!memcmp(d + at, "MTrk", 4)) {
            m->tr[m->ntracks].start = d + at + 8;
            m->tr[m->ntracks].end = d + at + 8 + len;
            m->ntracks++;
        }
        at += 8 + len;
    }
    if (!m->ntracks) {
        snd_free(m);
        return ERR_SOUND_FORMAT;
    }
    m->frame_us = (uint32_t)((1000000ull << 16) / rate);
    mid = m;
    midi_reset();
    midi_run_to(UINT64_MAX);   /* to find how long it is */
    m->us_total = m->us_last;
    midi_reset();
    if (!start()) {
        snd_midi_stop();
        return ERR_UNSUPPORTED;
    }
    m->frame_us = (uint32_t)((1000000ull << 16) / rate);
    uint32_t s = lock();
    midi_playing = true;
    unlock(s);
    return 0;
}

bool snd_midi_playing(void) { return midi_playing; }
void snd_midi_loop(bool on) { midi_looping = on; }

void snd_midi_time(uint32_t *ms, uint32_t *total) {
    *ms = mid ? (uint32_t)(mid->us_now / 1000) : 0;
    *total = mid ? (uint32_t)(mid->us_total / 1000) : 0;
}

void snd_midi_seek(uint32_t ms) {
    if (!mid) return;
    uint32_t s = lock();
    midi_release_all(-1);
    midi_reset();
    midi_run_to((uint64_t)ms * 1000);
    if (ms * 1000ull < mid->us_total) midi_playing = true;
    unlock(s);
}

/* ---------------------------------------------------------------- rendering */

void snd_render(int16_t *out, int frames) {
    int vol = music_volume();   /* VOLUME, 0-100: 1024 at 100, rising as the ear hears it */
    int32_t master = vol ? vol * vol * 1024 / 10000 + 1 : 0;
    int pl = 0, pr = 0;
    while (frames > 0) {
        int n = frames < BLOCK ? frames : BLOCK;
        if (mod.playing && !paused) {
            if (mod.tick_left == 0) {
                mod_tick();
                mod.tick_left = mod.tick_frames;
            }
            if ((uint32_t)n > mod.tick_left) n = (int)mod.tick_left;
            mod.tick_left -= (uint32_t)n;
        }
        if (midi_playing && !paused) midi_frames(n);
        int32_t acc[2 * BLOCK];
        memset(acc, 0, (size_t)n * 2 * sizeof acc[0]);
        for (int v = 0; v < SND_VOICES; v++) {
            voice_t *vo = &voices[v];
            switch (vo->kind) {
            case V_SAMPLE:
                if (!paused || vo->owner != 1) mix_sample(vo, acc, n);
                break;
            case V_WAVE:
                if (!paused || vo->owner != 3) mix_wave(vo, acc, n);
                break;
            case V_DRUM:
                if (!paused || vo->owner != 3) mix_drum(vo, acc, n);
                break;
            default: vo->level = 0; break;
            }
        }
        stream_mix(acc, n);
        for (int i = 0; i < 2 * n; i++) {
            int32_t x = (int32_t)(((int64_t)acc[i] * master) >> 11);
            if (x > 32767) x = 32767;
            if (x < -32768) x = -32768;
            out[i] = (int16_t)x;
            int a = x < 0 ? -x : x;
            if (i & 1) {
                if (a > pr) pr = a;
            } else if (a > pl)
                pl = a;
        }
        out += 2 * n;
        frames -= n;
    }
    /* the meters fall slowly */
    int l = pl >> 7, r = pr >> 7;
    peak_l = l > peak_l ? l : peak_l - (peak_l >> 3) - 1 < 0 ? 0 : peak_l - (peak_l >> 3) - 1;
    peak_r = r > peak_r ? r : peak_r - (peak_r >> 3) - 1 < 0 ? 0 : peak_r - (peak_r >> 3) - 1;
}

void snd_render_manual(int16_t *out, int frames) {
    if (!manual && running) hal_sound_stop();   /* no more rendering as time passes */
    manual = true;
    running = true;
    while (frames > 0) {   /* the stream kept full, as the main loop would */
        int n = frames > 512 ? 512 : frames;
        for (int i = 0; i < 8; i++) snd_service();
        snd_render(out, n);
        out += 2 * n;
        frames -= n;
    }
}

void snd_levels(int *l, int *r) {
    *l = peak_l > 255 ? 255 : peak_l;
    *r = peak_r > 255 ? 255 : peak_r;
}

int snd_voice_level(int v) { return v >= 0 && v < SND_VOICES && voices[v].kind != V_OFF ? voices[v].level : 0; }

/* ---------------------------------------------------------------- the main loop's part */

void snd_pause(bool on) { paused = on; }

void snd_stop_all(void) {
    snd_mod_stop();
    snd_midi_stop();
    snd_stream_stop();
    uint32_t s = lock();
    for (int v = 0; v < SND_VOICES; v++) voices[v].kind = V_OFF, voices[v].owner = 0;
    unlock(s);
    if (running && !manual) hal_sound_stop();
    running = false;
    paused = false;
    peak_l = peak_r = 0;
}

void snd_service(void) {
    if (!running) return;
    if (st.kind && st.ring && !st.eof && !paused) {
        if (st.kind == 1) wav_fill();
#ifdef CALCFORTH_MP3
        if (st.kind == 2) mp3_fill();
#endif
    }
    if (st.kind && st.done && !manual) snd_stream_stop();
    if (manual) return;
    /* nothing has played for two seconds: give the speakers back */
    bool busy = mod.playing || midi_playing || st.kind;
    for (int v = 0; v < SND_VOICES && !busy; v++) busy = voices[v].kind != V_OFF;
    uint32_t now = (uint32_t)(hal_us() / 1000);
    if (busy)
        idle_since = now;
    else if (now - idle_since > 2000) {
        hal_sound_stop();
        running = false;
    }
}
