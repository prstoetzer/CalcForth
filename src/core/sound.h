/*
 * CalcForth's sample engine: voices mixed to 16-bit stereo at about
 * 44.1 kHz, a ProTracker MOD player, a small synthesizer for NOTE-ON, and
 * MP3 and WAV files streamed from the SD card.
 *
 * The hardware layer starts the output (snd_start below calls
 * hal_sound_start) and calls snd_render from its interrupt for each buffer;
 * everything else runs in the main loop, through snd_service from hal_poll.
 *
 * SPDX-License-Identifier: MIT
 */
#ifndef SOUND_H
#define SOUND_H
#include <stdbool.h>
#include <stdint.h>

#define SND_VOICES 16        /* 0-7 a MOD's channels while one plays; the rest for notes */
#define SND_TONE_VOICE 15    /* TONE, BEEP and PLAY while the engine runs */
#define SND_INSTRUMENTS 9    /* 0-7 the tuned instruments, 8 the drums */

/* the engine */
void snd_render(int16_t *out, int frames);   /* interleaved L R; from the output's interrupt */
void snd_service(void);                      /* main loop: streams, and stopping when idle */
bool snd_running(void);
uint32_t snd_rate(void);
void snd_stop_all(void);                     /* QUIET: everything off, the output released */
void snd_pause(bool on);                     /* the MOD and the stream */
void snd_levels(int *left, int *right);      /* 0-255, the output's peaks lately */
int snd_voice_level(int v);                  /* 0-255 */

/* notes */
int snd_note_on(int note, int velocity, int instrument);   /* the voice, or -1 */
void snd_note_off(int voice);
void snd_notes_off(void);
bool snd_tone(uint32_t freq, int volume);    /* a square wave through the engine, if it runs */

/* MOD files (in memory, which must stay there while they play) */
int snd_mod_play(const uint8_t *data, uint32_t size);      /* 0 or an ior */
void snd_mod_stop(void);
bool snd_mod_playing(void);
void snd_mod_position(int *order, int *row);
void snd_mod_jump(int order);
void snd_mod_loop(bool on);
void snd_mod_info(int *orders, int *channels);
int snd_mod_samples(void);                                 /* 15 or 31; 0 without a MOD */
uint32_t snd_mod_cell(int order, int row, int channel);    /* a note's 4 bytes, big-endian */
int snd_mod_pattern(int order);                            /* the pattern at a place in the song */

/* MIDI files (format 0 or 1, in memory, which must stay there while they play) */
int snd_midi_play(const uint8_t *data, uint32_t size);     /* 0 or an ior */
void snd_midi_stop(void);
bool snd_midi_playing(void);
void snd_midi_loop(bool on);
void snd_midi_time(uint32_t *ms, uint32_t *total_ms);
void snd_midi_seek(uint32_t ms);
int snd_voice_note(int voice);                             /* the note it holds, or -1 */

/* MP3 and WAV files, streamed from the SD card */
int snd_mp3_play(const char *path);
int snd_wav_play(const char *path);
void snd_stream_stop(void);
bool snd_stream_playing(void);
void snd_stream_time(uint32_t *ms, uint32_t *total_ms);
void snd_stream_seek(uint32_t ms);
void snd_stream_info(int *rate, int *channels, int *kbps);

/* sound fed from the main loop (a video's): 8 or 16-bit PCM, played through the stream */
int snd_pcm_open(int rate, int channels, int bits);   /* 0 or an ior; nothing plays until snd_pcm_go */
uint32_t snd_pcm_space(void);                         /* frames that fit now */
uint32_t snd_pcm_put(const uint8_t *data, uint32_t bytes);   /* the bytes taken */
void snd_pcm_go(uint32_t start_ms);                   /* start, the time counting from start_ms */
void snd_pcm_end(void);                               /* no more to come */

/* for the host's tests: render without real time */
void snd_render_manual(int16_t *out, int frames);

/* the hardware layer's part */
bool hal_sound_start(uint32_t *rate);        /* start calling snd_render; the rate it plays at */
void hal_sound_stop(void);
uint32_t hal_sound_lock(void);               /* keep snd_render from running */
void hal_sound_unlock(uint32_t saved);

#endif
