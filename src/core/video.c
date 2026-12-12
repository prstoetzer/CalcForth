/*
 * CalcForth's videos: AVI files with Motion-JPEG pictures and PCM sound.
 *
 * The file is read through three handles: one finds the video chunks, one
 * the sound chunks, and one reads the index (idx1) when the video is moved
 * on or back.  The sound goes to the sample engine as a stream that this
 * feeds (snd_pcm_...), and its clock is the video's: VIDEO-FRAME shows the
 * frame that is due by the time the sound has played to, passing over the
 * frames that there was no time to draw.  A video without sound keeps time
 * by the microsecond timer.
 *
 * Frames larger than the box they go in are drawn at 1/2, 1/4 or 1/8 of
 * their size, as the JPEG decoder can do cheaply; they are centred in it.
 *
 * SPDX-License-Identifier: MIT
 */
#include <stdlib.h>
#include <string.h>
#include "forth.h"
#include "hal.h"
#include "lcd.h"
#include "console.h"
#include "image.h"
#include "sound.h"

#define FCC(a, b, c, d) ((uint32_t)(a) | (uint32_t)(b) << 8 | (uint32_t)(c) << 16 | (uint32_t)(d) << 24)
#define MAX_FRAME (96 * 1024)

static struct {
    void *fv, *fa, *fi;              /* handles: video chunks, sound chunks, the index */
    bool open, has_sound, has_index, index_absolute, ended, paused, started;
    uint64_t movi, movi_end;         /* where the chunks are: after 'movi', and the end of that list */
    uint64_t idx, idx_end;           /* the index's entries */
    uint32_t us_frame, frames, width, height;
    uint8_t vnum[2], anum[2];        /* the two digits of each stream's chunk names */
    int rate, channels, bits, block; /* the sound */
    uint64_t vpos, apos;             /* the next chunk to look at, for each */
    uint32_t a_left;                 /* bytes of the sound chunk being read that are still to come */
    bool a_done;
    uint32_t next_frame;             /* the number of the next video chunk */
    int32_t shown;                   /* the frame on the screen, -1 none */
    uint8_t *buf;                    /* a frame */
    uint32_t buf_size;
    uint8_t *abuf;                   /* sound on its way */
    int box_x, box_y, box_w, box_h, scale, x, y;
    uint64_t t0_us, paused_us;       /* the clock without sound */
    uint32_t base_ms;                /* the time the sound starts at, after a move */
} vd = {.box_w = LCD_W, .box_h = LCD_H};

static uint32_t le32(const uint8_t *p) { return (uint32_t)p[3] << 24 | (uint32_t)p[2] << 16 | (uint32_t)p[1] << 8 | p[0]; }
static uint32_t le16(const uint8_t *p) { return (uint32_t)p[1] << 8 | p[0]; }

static void *vmalloc(size_t n) {
    void *p = SANITIZE_HEAP ? NULL : heap_alloc(n);
    return p ? p : malloc(n);
}
static void vfree(void *p) {
    if (!p) return;
    if (heap_owns(p))
        heap_free(p);
    else
        free(p);
}

static bool rd_at(void *f, uint64_t at, void *dst, uint32_t n) {
    uint32_t got = 0;
    return !fs_seek(f, at) && !fs_read(f, dst, n, &got) && got == n;
}

void video_close(void) {
    if (vd.has_sound) snd_stream_stop();
    if (vd.fv) fs_close(vd.fv);
    if (vd.fa) fs_close(vd.fa);
    if (vd.fi) fs_close(vd.fi);
    vd.fv = vd.fa = vd.fi = NULL;
    vfree(vd.buf);
    vfree(vd.abuf);
    vd.buf = vd.abuf = NULL;
    vd.buf_size = 0;
    vd.open = false;
}

/* the next chunk of a stream ('d' video, 'w' sound) at or after *pos; false at the end */
static bool next_chunk(void *f, uint64_t *pos, const uint8_t num[2], char kind, uint32_t *size) {
    uint8_t h[12];
    while (*pos + 8 <= vd.movi_end) {
        if (!rd_at(f, *pos, h, 8)) return false;
        uint32_t n = le32(h + 4);
        if (!memcmp(h, "LIST", 4)) {   /* a group of chunks ("rec "): look inside */
            *pos += 12;
            continue;
        }
        if (h[0] == num[0] && h[1] == num[1] && h[2] == kind && (kind != 'd' || h[3] == 'c' || h[3] == 'b')) {
            *size = n;
            return true;
        }
        *pos += 8 + ((uint64_t)n + 1) / 2 * 2;
    }
    return false;
}

static uint32_t clock_ms(void) {   /* where the video has got to */
    if (vd.has_sound && snd_stream_playing()) {   /* the sound's clock; the timer's after the sound ends */
        uint32_t ms, total;
        snd_stream_time(&ms, &total);
        vd.base_ms = ms;
        vd.t0_us = vd.paused ? vd.paused_us : hal_us();
        return ms;
    }
    uint64_t now = vd.paused ? vd.paused_us : hal_us();
    return vd.base_ms + (uint32_t)((now - vd.t0_us) / 1000);
}

static void feed_sound(void) {   /* as much sound as the engine has room for */
    if (!vd.has_sound || vd.a_done) return;
    for (int guard = 0; guard < 64; guard++) {
        if (!vd.a_left) {
            uint32_t n;
            if (!next_chunk(vd.fa, &vd.apos, vd.anum, 'w', &n)) {
                vd.a_done = true;
                snd_pcm_end();
                return;
            }
            vd.apos += 8;
            vd.a_left = n;
            if (fs_seek(vd.fa, vd.apos)) {
                vd.a_done = true;
                return;
            }
        }
        uint32_t room = snd_pcm_space() * (uint32_t)vd.block;
        if (room < (uint32_t)vd.block * 64) return;   /* full enough */
        uint32_t want = vd.a_left < room ? vd.a_left : room, got = 0;
        if (want > 1024) want = 1024;
        want -= want % (uint32_t)vd.block;
        if (!want) want = vd.a_left;   /* a ragged end */
        if (fs_read(vd.fa, vd.abuf, want, &got) || !got) {
            vd.a_done = true;
            snd_pcm_end();
            return;
        }
        snd_pcm_put(vd.abuf, got);
        vd.a_left -= got;
        vd.apos += got;
        if (!vd.a_left && (vd.apos & 1)) vd.apos++;   /* chunks start on even bytes */
    }
}

static void place(void) {   /* the scale and the place of the frames in the box */
    int s = 1;
    while (s < 8 && ((int)vd.width / s > vd.box_w || (int)vd.height / s > vd.box_h)) s *= 2;
    vd.scale = s;
    int w = ((int)vd.width + s - 1) / s, h = ((int)vd.height + s - 1) / s;
    vd.x = vd.box_x + (vd.box_w - w) / 2;
    vd.y = vd.box_y + (vd.box_h - h) / 2;
    if (vd.x < 0) vd.x = 0;
    if (vd.y < 0) vd.y = 0;
}

int video_open(const char *path) {
    video_close();
    int bx = vd.box_x, by = vd.box_y, bw = vd.box_w, bh = vd.box_h;   /* VIDEO-BOX stays */
    memset(&vd, 0, sizeof vd);
    vd.box_x = bx, vd.box_y = by, vd.box_w = bw, vd.box_h = bh;
    if (!fs_ready()) return ERR_NO_MEDIA;
    if (fs_open(path, FS_READ, &vd.fv)) return ERR_NO_FILE;
    if (fs_open(path, FS_READ, &vd.fa) || fs_open(path, FS_READ, &vd.fi)) {
        video_close();
        return ERR_OPEN_FILE;
    }
    uint8_t h[64];
    uint64_t size = fs_size(vd.fv);
    if (!rd_at(vd.fv, 0, h, 12) || memcmp(h, "RIFF", 4) || memcmp(h + 8, "AVI ", 4)) goto bad;
    uint64_t pos = 12, end = 8 + (uint64_t)le32(h + 4);
    if (end > size) end = size;
    int stream = -1, vstream = -1, astream = -1;
    uint32_t stype = 0;
    while (pos + 8 <= end) {   /* the chunks, going into the header lists */
        if (!rd_at(vd.fv, pos, h, 12)) goto bad;
        uint32_t n = le32(h + 4);
        if (!memcmp(h, "LIST", 4)) {
            if (!memcmp(h + 8, "movi", 4)) {
                vd.movi = pos + 12;
                vd.movi_end = pos + 8 + n;
                if (vd.movi_end > end) vd.movi_end = end;
                pos += 8 + ((uint64_t)n + 1) / 2 * 2;
                continue;
            }
            if (!memcmp(h + 8, "strl", 4)) stream++;
            pos += 12;   /* hdrl, strl, odml...: inside */
            continue;
        }
        uint32_t take = n < sizeof h ? n : sizeof h;
        if (!memcmp(h, "avih", 4)) {
            if (!rd_at(vd.fv, pos + 8, h, take < 40 ? take : 40) || n < 40) goto bad;
            vd.us_frame = le32(h);
            vd.frames = le32(h + 16);
            vd.width = le32(h + 32);
            vd.height = le32(h + 36);
        } else if (!memcmp(h, "strh", 4)) {
            if (!rd_at(vd.fv, pos + 8, h, take) || n < 28) goto bad;
            stype = le32(h);
            if (stype == FCC('v', 'i', 'd', 's') && vstream < 0) {
                vstream = stream;
                uint32_t scale = le32(h + 20), rate = le32(h + 24), len = le32(h + 32);
                if (rate && scale) vd.us_frame = (uint32_t)((uint64_t)scale * 1000000 / rate);
                if (len) vd.frames = len;
            }
        } else if (!memcmp(h, "strf", 4)) {
            if (!rd_at(vd.fv, pos + 8, h, take)) goto bad;
            if (stype == FCC('v', 'i', 'd', 's') && stream == vstream && n >= 20) {
                uint32_t comp = le32(h + 16);
                if (comp != FCC('M', 'J', 'P', 'G') && comp != FCC('m', 'j', 'p', 'g') && comp != FCC('A', 'V', 'R', 'n') &&
                    comp != FCC('d', 'm', 'b', '1')) {
                    video_close();
                    return ERR_IMAGE_KIND;   /* not Motion JPEG */
                }
                if (!vd.width) vd.width = le32(h + 4), vd.height = le32(h + 8);
            } else if (stype == FCC('a', 'u', 'd', 's') && astream < 0 && n >= 16) {
                int fmt = (int)le16(h);
                if (fmt == 1 || fmt == 0xFFFE) {   /* PCM; other sound is left out */
                    astream = stream;
                    vd.channels = (int)le16(h + 2);
                    vd.rate = (int)le32(h + 4);
                    vd.block = (int)le16(h + 12);
                    vd.bits = (int)le16(h + 14);
                }
            }
        } else if (!memcmp(h, "idx1", 4)) {
            vd.idx = pos + 8;
            vd.idx_end = pos + 8 + n;
            vd.has_index = true;
        }
        pos += 8 + ((uint64_t)n + 1) / 2 * 2;
    }
    if (vstream < 0 || !vd.movi || !vd.width || !vd.height) goto bad;
    if (!vd.us_frame) vd.us_frame = 40000;
    vd.vnum[0] = (uint8_t)('0' + vstream / 10), vd.vnum[1] = (uint8_t)('0' + vstream % 10);
    if (vd.has_index && vd.idx_end > vd.idx + 16) {   /* do the index's offsets count from 'movi', or the file? */
        uint8_t e[16];
        if (rd_at(vd.fi, vd.idx, e, 16)) vd.index_absolute = le32(e + 8) >= vd.movi - 4;
    }
    vd.buf_size = 16384;
    vd.buf = vmalloc(vd.buf_size);
    if (!vd.buf) {
        video_close();
        return ERR_ALLOCATE;
    }
    if (astream >= 0 && vd.block > 0 && snd_pcm_open(vd.rate, vd.channels, vd.bits) == 0) {
        vd.has_sound = true;
        vd.anum[0] = (uint8_t)('0' + astream / 10), vd.anum[1] = (uint8_t)('0' + astream % 10);
        vd.abuf = vmalloc(1024);
        if (!vd.abuf) {
            video_close();
            return ERR_ALLOCATE;
        }
    }
    vd.vpos = vd.apos = vd.movi;
    vd.shown = -1;
    vd.open = true;
    place();
    return 0;
bad:
    video_close();
    return ERR_IMAGE_FORMAT;
}

static void start_clock(uint32_t ms) {   /* playing starts (again) from a time */
    vd.base_ms = ms;
    vd.t0_us = hal_us();
    vd.paused_us = vd.t0_us;
    if (vd.has_sound) {
        feed_sound();
        snd_pcm_go(ms);
        snd_pause(vd.paused);
    }
}

/* show the frame that is due; false when the video has ended */
bool video_frame(void) {
    if (!vd.open) return false;
    if (!vd.started) {   /* the first call: the sound and the clock start */
        vd.started = true;
        start_clock(0);
    }
    feed_sound();
    if (vd.paused) return true;
    uint32_t due = (uint32_t)((uint64_t)clock_ms() * 1000 / vd.us_frame);
    if (!vd.ended && (int32_t)due > vd.shown) {
        uint32_t n = 0;
        for (;;) {   /* to the frame due, passing over those there was no time for */
            if (!next_chunk(vd.fv, &vd.vpos, vd.vnum, 'd', &n)) {
                vd.ended = true;
                break;
            }
            if (vd.next_frame >= due || n == 0) break;
            vd.vpos += 8 + ((uint64_t)n + 1) / 2 * 2;
            vd.next_frame++;
        }
        if (!vd.ended) {
            uint32_t frame = vd.next_frame++;
            if (n > 0) {
                if (n > vd.buf_size && n <= MAX_FRAME) {   /* a bigger buffer */
                    vfree(vd.buf);
                    vd.buf = vmalloc(n);
                    vd.buf_size = vd.buf ? n : 0;
                }
                uint32_t got = 0;
                if (vd.buf && n <= vd.buf_size && !fs_seek(vd.fv, vd.vpos + 8) && !fs_read(vd.fv, vd.buf, n, &got) && got == n) {
                    feed_sound();
                    jpeg_draw_mem(vd.buf, n, vd.x, vd.y, vd.scale, NULL, NULL);
                    io_screen_awake(); /* a film keeps the screen lit (OPTION SCREEN-OFF) */
                }
            }
            vd.shown = (int32_t)frame;
            vd.vpos += 8 + ((uint64_t)n + 1) / 2 * 2;
            feed_sound();
        }
    }
    if (vd.ended) {
        if (!vd.has_sound) return false;
        return snd_stream_playing();
    }
    return true;
}

void video_pause(bool on) {
    if (!vd.open || on == vd.paused) return;
    if (on)
        vd.paused_us = hal_us();
    else
        vd.t0_us += hal_us() - vd.paused_us;
    vd.paused = on;
    if (vd.has_sound) snd_pause(on);
}

/* move to a time, by the index: the video chunk of the frame due then, and
 * the first sound chunk after it, whose time is the sound before it */
int video_seek(uint32_t ms) {
    if (!vd.open) return ERR_FILE_IO;
    if (!vd.has_index) return ERR_UNSUPPORTED;
    uint32_t want = (uint32_t)((uint64_t)ms * 1000 / vd.us_frame);
    if (want >= vd.frames && vd.frames) want = vd.frames - 1;
    uint64_t base = vd.index_absolute ? 0 : vd.movi - 4;
    uint32_t frame = 0;
    uint64_t vat = 0, aat = 0, abytes = 0, abytes_at = 0;
    bool vfound = false, afound = false;
    uint8_t e[16 * 16];
    if (fs_seek(vd.fi, vd.idx)) return ERR_FILE_IO;
    for (uint64_t p = vd.idx; p + 16 <= vd.idx_end && !(vfound && afound);) {
        uint32_t got = 0, n = sizeof e;
        if (n > vd.idx_end - p) n = (uint32_t)((vd.idx_end - p) / 16 * 16);
        if (fs_read(vd.fi, e, n, &got) || got < 16) break;
        for (uint32_t i = 0; i + 16 <= got && !(vfound && afound); i += 16) {
            const uint8_t *x = e + i;
            uint32_t at = le32(x + 8), size = le32(x + 12);
            if (x[0] == vd.vnum[0] && x[1] == vd.vnum[1] && x[2] == 'd' && !vfound) {
                if (frame == want) {
                    vat = base + at;
                    vfound = true;
                }
                frame++;
            } else if (vd.has_sound && x[0] == vd.anum[0] && x[1] == vd.anum[1] && x[2] == 'w') {
                if (vfound && !afound) {
                    aat = base + at;
                    abytes_at = abytes;
                    afound = true;
                }
                abytes += size;
            }
        }
        p += got;
        hal_poll();
    }
    if (!vfound) return ERR_FILE_POSITION;
    if (vd.has_sound) {   /* the sound starts again from its chunk */
        snd_stream_stop();
        if (snd_pcm_open(vd.rate, vd.channels, vd.bits)) {
            vd.has_sound = false;
        } else {
            vd.a_done = !afound;
            vd.a_left = 0;
            vd.apos = afound ? aat : vd.movi_end;
        }
    }
    uint32_t start = vd.has_sound && afound ? (uint32_t)(abytes_at * 1000 / ((uint64_t)vd.rate * (uint32_t)vd.block)) : want * vd.us_frame / 1000;
    vd.vpos = vat;
    vd.next_frame = want;
    vd.shown = (int32_t)want - 1;
    vd.ended = false;
    start_clock(start);
    return 0;
}

/* ---------------------------------------------------------------- the words */

static void w_video_open(void) { /* ( c-addr u -- ior ) */
    cell n = pop();
    push(video_open(cstr_tmp((const char *)pop(), n)));
}
static void w_video_close(void) { video_close(); }
static void w_video_frame(void) { push(FLAG(video_frame())); }
static void w_video_info(void) { /* ( -- w h fps*100 frames ) */
    push(vd.open ? (cell)vd.width : 0);
    push(vd.open ? (cell)vd.height : 0);
    push(vd.open && vd.us_frame ? (cell)(100000000u / vd.us_frame) : 0);
    push(vd.open ? (cell)vd.frames : 0);
}
static void w_video_sound(void) { /* ( -- rate channels bits ) */
    push(vd.open && vd.has_sound ? vd.rate : 0);
    push(vd.open && vd.has_sound ? vd.channels : 0);
    push(vd.open && vd.has_sound ? vd.bits : 0);
}
static void w_video_time(void) { /* ( -- ms total ) */
    push(vd.open ? (cell)clock_ms() : 0);
    push(vd.open ? (cell)((uint64_t)vd.frames * vd.us_frame / 1000) : 0);
}
static void w_video_seek(void) { /* ( ms -- ior ) */
    cell ms = pop();
    push(video_seek(ms < 0 ? 0 : (uint32_t)ms));
}
static void w_video_pause(void) { video_pause(pop() != 0); }
static void w_video_box(void) { /* ( x y w h -- ) */
    vd.box_h = (int)pop();
    vd.box_w = (int)pop();
    vd.box_y = (int)pop();
    vd.box_x = (int)pop();
    if (vd.open) place();
}
static void w_video_frame_no(void) { push(vd.open ? (cell)vd.shown : -1); }

const cword_t video_words[] = {
    {"VIDEO-OPEN", w_video_open, 0},
    {"VIDEO-CLOSE", w_video_close, 0},
    {"VIDEO-FRAME", w_video_frame, 0},
    {"VIDEO-INFO", w_video_info, 0},
    {"VIDEO-SOUND", w_video_sound, 0},
    {"VIDEO-TIME", w_video_time, 0},
    {"VIDEO-SEEK", w_video_seek, 0},
    {"VIDEO-PAUSE", w_video_pause, 0},
    {"VIDEO-BOX", w_video_box, 0},
    {"VIDEO-SHOWN", w_video_frame_no, 0},
    {0, 0, 0}};
