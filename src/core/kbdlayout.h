/*
 * Keyboard layouts for keyboards that send HID usages (Bluetooth): see kbdlayout.c.
 * SPDX-License-Identifier: MIT
 */
#ifndef KBDLAYOUT_H
#define KBDLAYOUT_H
#include <stdbool.h>

int kbd_layouts(void);                      /* how many there are */
const char *kbd_layout_name(int i);         /* "us", "de" ... ("" past the end) */
const char *kbd_layout_title(int i);        /* "US", "German" ... */
int kbd_layout_find(const char *s, int n);  /* a layout by its name (any case), or -1 */
void kbd_layout_set(int i);                 /* the layout in use (OPTION KEYBOARD) */
int kbd_layout(void);
/* The characters a key gives in the layout in use, into out (none, one, or
 * two when a dead key could not join the next one); -1 if the usage is not
 * one of the keys the layouts give characters for (F keys, arrows ...).
 * altgr is the right Alt key; if the layout gives nothing with it, *as_alt
 * is set and the key is read as with Alt. */
int kbd_layout_key(int usage, bool shift, bool altgr, bool caps, int out[2], bool *as_alt);
void kbd_layout_reset(void);                /* forget a dead key waiting */
#endif
