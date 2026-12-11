/*
 * The sample engine's words (sound.c): notes, MOD files, and MP3 and
 * WAV files from the SD card.
 *
 * SPDX-License-Identifier: MIT
 */
#include "forth.h"
#include "hal.h"
#include "sound.h"

static void w_sound_rate(void) { push((cell)snd_rate()); }
static void w_note_on(void) { /* ( note velocity instrument -- voice ) */
    cell inst = pop(), vel = pop(), note = pop();
    push(snd_note_on((int)note, (int)vel, (int)inst));
}
static void w_note_off(void) { snd_note_off((int)pop()); }
static void w_notes_off(void) { snd_notes_off(); }
static void w_voice_level(void) { push(snd_voice_level((int)pop())); }
static void w_sound_level(void) {
    int l, r;
    snd_levels(&l, &r);
    push(l);
    push(r);
}
static void w_sound_pause(void) { snd_pause(pop() != 0); }

static void w_mod_play(void) { /* ( addr u -- ior ) */
    cell n = pop();
    const uint8_t *a = (const uint8_t *)pop();
    push(snd_mod_play(a, (uint32_t)n));
}
static void w_mod_stop(void) { snd_mod_stop(); }
static void w_mod_playing(void) { push(FLAG(snd_mod_playing())); }
static void w_mod_position(void) {
    int o, r;
    snd_mod_position(&o, &r);
    push(o);
    push(r);
}
static void w_mod_jump(void) { snd_mod_jump((int)pop()); }
static void w_mod_loop(void) { snd_mod_loop(pop() != 0); }
static void w_mod_info(void) {
    int o, c;
    snd_mod_info(&o, &c);
    push(o);
    push(c);
}

static void w_mod_samples(void) { push(snd_mod_samples()); }
static void w_mod_cell(void) { /* ( order row channel -- x ) */
    cell ch = pop(), row = pop(), order = pop();
    push((cell)snd_mod_cell((int)order, (int)row, (int)ch));
}
static void w_mod_pattern(void) { push(snd_mod_pattern((int)pop())); }

static void w_midi_play(void) { /* ( addr u -- ior ) */
    cell n = pop();
    const uint8_t *a = (const uint8_t *)pop();
    push(snd_midi_play(a, (uint32_t)n));
}
static void w_midi_stop(void) { snd_midi_stop(); }
static void w_midi_playing(void) { push(FLAG(snd_midi_playing())); }
static void w_midi_loop(void) { snd_midi_loop(pop() != 0); }
static void w_midi_time(void) {
    uint32_t ms, total;
    snd_midi_time(&ms, &total);
    push((cell)ms);
    push((cell)total);
}
static void w_midi_seek(void) {
    cell ms = pop();
    snd_midi_seek(ms < 0 ? 0 : (uint32_t)ms);
}
static void w_voice_note(void) { push(snd_voice_note((int)pop())); }

static void w_mp3_play(void) { /* ( c-addr u -- ior ) */
    cell n = pop();
    push(snd_mp3_play(cstr_tmp((const char *)pop(), n)));
}
static void w_wav_play(void) {
    cell n = pop();
    push(snd_wav_play(cstr_tmp((const char *)pop(), n)));
}
static void w_stream_stop(void) { snd_stream_stop(); }
static void w_stream_playing(void) { push(FLAG(snd_stream_playing())); }
static void w_stream_time(void) {
    uint32_t ms, total;
    snd_stream_time(&ms, &total);
    push((cell)ms);
    push((cell)total);
}
static void w_stream_seek(void) {
    cell ms = pop();
    snd_stream_seek(ms < 0 ? 0 : (uint32_t)ms);
}
static void w_stream_info(void) {
    int r, c, k;
    snd_stream_info(&r, &c, &k);
    push(r);
    push(c);
    push(k);
}

const cword_t sound_words[] = {
    {"SOUND-RATE", w_sound_rate, 0},
    {"NOTE-ON", w_note_on, 0},
    {"NOTE-OFF", w_note_off, 0},
    {"NOTES-OFF", w_notes_off, 0},
    {"VOICE-LEVEL", w_voice_level, 0},
    {"SOUND-LEVEL", w_sound_level, 0},
    {"SOUND-PAUSE", w_sound_pause, 0},
    {"MOD-PLAY", w_mod_play, 0},
    {"MOD-STOP", w_mod_stop, 0},
    {"MOD-PLAYING?", w_mod_playing, 0},
    {"MOD-POSITION", w_mod_position, 0},
    {"MOD-JUMP", w_mod_jump, 0},
    {"MOD-LOOP", w_mod_loop, 0},
    {"MOD-INFO", w_mod_info, 0},
    {"MOD-SAMPLES", w_mod_samples, 0},
    {"MOD-CELL", w_mod_cell, 0},
    {"MOD-PATTERN", w_mod_pattern, 0},
    {"MIDI-PLAY", w_midi_play, 0},
    {"MIDI-STOP", w_midi_stop, 0},
    {"MIDI-PLAYING?", w_midi_playing, 0},
    {"MIDI-LOOP", w_midi_loop, 0},
    {"MIDI-TIME", w_midi_time, 0},
    {"MIDI-SEEK", w_midi_seek, 0},
    {"VOICE-NOTE", w_voice_note, 0},
    {"MP3-PLAY", w_mp3_play, 0},
    {"WAV-PLAY", w_wav_play, 0},
    {"STREAM-STOP", w_stream_stop, 0},
    {"STREAM-PLAYING?", w_stream_playing, 0},
    {"STREAM-TIME", w_stream_time, 0},
    {"STREAM-SEEK", w_stream_seek, 0},
    {"STREAM-INFO", w_stream_info, 0},
    {0, 0, 0}};
