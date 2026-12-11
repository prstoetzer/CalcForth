/*
 * CalcForth sound: blocking tones and a background Music Macro Language
 * (MML) player serviced from hal_poll().
 *
 * MML: A-G notes (+ # sharp, - flat, length, dots), R/P rests, On octave,
 * > < octave up/down, Ln default length, Tn tempo, Vn volume 0-15,
 * Nn note number, MS/MN/ML staccato/normal/legato.
 *
 * SPDX-License-Identifier: MIT
 */
#include <string.h>
#include "forth.h"
#include "hal.h"
#include "gfx.h"
#include "sound.h"

static char song[1024];
static int song_len, song_pos;
static bool playing;
static uint64_t note_end, sound_end;
static bool sounding;
static int octave = 4, deflen = 4, tempo = 120, vol = 60, style = 7; /* style/8 sounded */
static int volume_pct = 60;

/* frequencies of octave 4, in millihertz: C C# D D# E F F# G G# A A# B */
static const uint32_t base_mhz[12] = {261626, 277183, 293665, 311127, 329628, 349228,
                                      369994, 391995, 415305, 440000, 466164, 493883};

static uint32_t note_freq(int oct, int semi) {
    while (semi < 0) semi += 12, oct--;
    while (semi >= 12) semi -= 12, oct++;
    uint32_t f = base_mhz[semi];
    if (oct > 4)
        f <<= (oct - 4);
    else if (oct < 4)
        f >>= (4 - oct);
    return (f + 500) / 1000;
}

void music_set_volume(int v) {
    if (v < 0) v = 0;
    if (v > 100) v = 100;
    volume_pct = v;
    vol = v;
}
int music_volume(void) { return volume_pct; }

static int read_num(int dflt) {
    int n = 0;
    bool any = false;
    while (song_pos < song_len && song[song_pos] >= '0' && song[song_pos] <= '9') {
        n = n * 10 + (song[song_pos++] - '0');
        any = true;
    }
    return any ? n : dflt;
}

/* duration in ms of a note of length len (4 = quarter) with dots */
static uint32_t duration(int len, int dots) {
    if (len < 1) len = 1;
    uint32_t d = (uint32_t)(240000 / ((uint32_t)tempo * (uint32_t)len));
    uint32_t add = d;
    while (dots-- > 0) {
        add /= 2;
        d += add;
    }
    return d;
}

/* a square wave: through the sample engine while it runs, else straight to the PWM */
static void square(uint32_t freq, int v) {
    if (!snd_tone(freq, v)) hal_tone(freq, freq, v);
}

static void start_note(uint32_t freq, uint32_t ms) {
    uint64_t now = hal_us();
    note_end = now + (uint64_t)ms * 1000;
    if (freq && vol) {
        sound_end = now + (uint64_t)ms * 1000 * (uint32_t)style / 8;
        square(freq, vol);
        sounding = true;
    } else {
        square(0, 0);
        sounding = false;
    }
}

/* parse until a note or rest starts; returns false at end of song */
static bool next_event(void) {
    while (song_pos < song_len) {
        char c = song[song_pos++];
        if (c >= 'a' && c <= 'z') c -= 32;
        switch (c) {
        case 'O': octave = read_num(octave); if (octave > 8) octave = 8; break;
        case '>': if (octave < 8) octave++; break;
        case '<': if (octave > 0) octave--; break;
        case 'L': deflen = read_num(deflen); break;
        case 'T': tempo = read_num(tempo); if (tempo < 20) tempo = 20; if (tempo > 400) tempo = 400; break;
        case 'V': { int v = read_num(8); if (v > 15) v = 15; vol = v * volume_pct / 15; break; }
        case 'M':
            if (song_pos < song_len) {
                char m = song[song_pos++];
                if (m >= 'a') m -= 32;
                style = m == 'S' ? 6 : m == 'L' ? 8 : 7;
            }
            break;
        case 'N': {
            int n = read_num(0);
            int len = deflen;
            if (n == 0)
                start_note(0, duration(len, 0));
            else
                start_note(note_freq(n / 12, n % 12), duration(len, 0));
            return true;
        }
        case 'R': case 'P': {
            int len = read_num(deflen), dots = 0;
            while (song_pos < song_len && song[song_pos] == '.') song_pos++, dots++;
            start_note(0, duration(len, dots));
            return true;
        }
        case 'C': case 'D': case 'E': case 'F': case 'G': case 'A': case 'B': {
            static const int semis[7] = {9, 11, 0, 2, 4, 5, 7}; /* A..G */
            int semi = semis[c - 'A'];
            if (song_pos < song_len && (song[song_pos] == '#' || song[song_pos] == '+')) semi++, song_pos++;
            else if (song_pos < song_len && song[song_pos] == '-') semi--, song_pos++;
            int len = read_num(deflen), dots = 0;
            while (song_pos < song_len && song[song_pos] == '.') song_pos++, dots++;
            start_note(note_freq(octave, semi), duration(len, dots));
            return true;
        }
        default: break; /* spaces and unknown characters are ignored */
        }
    }
    return false;
}

void music_service(void) {
    if (!playing) return;
    uint64_t now = hal_us();
    if (sounding && now >= sound_end) {
        square(0, 0);
        sounding = false;
    }
    if (now >= note_end) {
        if (!next_event()) {
            playing = false;
            square(0, 0);
            sounding = false;
        }
    }
}

bool music_play(const char *mml, int len) {
    if (len > (int)sizeof song) len = (int)sizeof song;
    memcpy(song, mml, (size_t)len);
    song_len = len;
    song_pos = 0;
    octave = 4;
    deflen = 4;
    tempo = 120;
    style = 7;
    vol = volume_pct;
    playing = true;
    note_end = 0;
    music_service();
    return true;
}

void music_stop(void) {
    playing = false;
    sounding = false;
    square(0, 0);
}

bool music_playing(void) { return playing; }

void music_tone(int freq, int ms) {
    music_stop();
    if (freq > 0 && volume_pct > 0) square((uint32_t)freq, volume_pct);
    uint64_t end = hal_us() + (uint64_t)(ms > 0 ? ms : 0) * 1000;
    while (hal_us() < end) {
        hal_poll();
        if (vm.break_flag) break;
        hal_delay_us(200);
    }
    square(0, 0);
}
