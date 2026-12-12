/*
 * OPTION: settings kept across power-off, as in MMBasic.  They live in
 * the last 4 KB sector of the Pico's flash (a file on the host build) and
 * are put into effect at start-up.
 *
 * SPDX-License-Identifier: MIT
 */
#ifndef OPTIONS_H
#define OPTIONS_H
#include <stdint.h>
#include <stdbool.h>

#define OPT_MAGIC 0x504F4643u /* "CFOP" */
#define OPT_VERSION 1
#define OPT_SLOTS 32          /* room for later options: a slot keeps its meaning */
#define OPT_TEXT 64
#define OPT_UNSET INT32_MIN   /* never set: the standard value */

/* the block kept in flash; a slot never changes meaning between versions */
typedef struct {
    uint32_t magic;
    uint16_t version, size;
    int32_t val[OPT_SLOTS];
    char tz[OPT_TEXT];
    uint32_t sum;
} opt_store_t;

enum {
    OPT_CPU_SPEED = 0, /* MHz */
    OPT_LCD_SPEED,     /* kHz */
    OPT_FONT,
    OPT_INK,
    OPT_PAPER,
    OPT_BACKLIGHT, /* -1: as the keyboard controller keeps it */
    OPT_KBD_BACKLIGHT,
    OPT_SCREEN_OFF, /* minutes without a key, 0 never */
    OPT_STATUS_BAR,
    OPT_VOLUME,
    OPT_BAUD,
    OPT_SERIAL,
    OPT_USB,
    OPT_KEYBOARD, /* the layout of Bluetooth keyboards (kbdlayout.c) */
    OPT_COUNT
};

uint32_t opt_sum(const opt_store_t *s);
bool opt_valid(const opt_store_t *s);

/* Start-up, in three steps: 0 before the hardware starts (the time zone),
 * 1 once the screen works (its bus speed, font, colours, status bar),
 * 2 once the keyboard controller answers (lights, sound, serial ports). */
void options_boot(int stage);
int32_t option_value(int id);   /* the value in use: saved, or standard */
int option_cpu_failed(void);     /* MHz the last start could not run at, 0 if none */
#endif
