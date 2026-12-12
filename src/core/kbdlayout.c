/*
 * Keyboard layouts for keyboards that send HID usages: Bluetooth keyboards,
 * through bt.c. OPTION KEYBOARD chooses one: us (the standard), uk, de, fr,
 * es, it, se (Swedish and Finnish), no, dk or dvorak. A key gives its
 * character with Shift, AltGr (the right Alt) and Caps Lock, and the dead
 * keys of the European layouts join the next letter: ´ then e is é, ¨ then
 * u is ü; a dead key before a space or a letter it cannot join gives the
 * accent itself.
 *
 * Characters are the console's: ASCII and Latin-1. Twelve Latin-1 codes are
 * the PicoCalc's own keys (the arrows, Caps, Break, Ins, Home, Del, End,
 * PgUp and PgDn), so those characters are not typed: ´ µ ¶ · Á Ð Ñ Ò Ô Õ Ö
 * and × (´ as a dead key still works, and gives ' alone).
 *
 * The tables are made by tools/gen_layouts.py (kbdlayout_tables.h).
 *
 * SPDX-License-Identifier: MIT
 */
#include <string.h>
#include "kbdlayout.h"

typedef struct {
    const char *name, *title, *normal, *shift, *altgr; /* 54 each: usages 0x04-0x38, then 0x64 */
} kbd_layout_t;
#include "kbdlayout_tables.h"
#define NLAYOUTS (int)(sizeof layouts / sizeof layouts[0])

enum { DEAD_GRAVE = 1, DEAD_ACUTE, DEAD_CIRCUMFLEX, DEAD_DIAERESIS, DEAD_TILDE };
static int current; /* the layout in use */
static int dead;    /* a dead key waiting for the next, or 0 */

int kbd_layouts(void) { return NLAYOUTS; }
const char *kbd_layout_name(int i) { return i >= 0 && i < NLAYOUTS ? layouts[i].name : ""; }
const char *kbd_layout_title(int i) { return i >= 0 && i < NLAYOUTS ? layouts[i].title : ""; }
void kbd_layout_set(int i) {
    if (i >= 0 && i < NLAYOUTS) current = i;
    dead = 0;
}
int kbd_layout(void) { return current; }
void kbd_layout_reset(void) { dead = 0; }

int kbd_layout_find(const char *s, int n) {
    for (int i = 0; i < NLAYOUTS; i++) {
        const char *m = layouts[i].name;
        int k = 0;
        while (k < n && m[k] && (s[k] | 0x20) == m[k]) k++;
        if (k == n && !m[k]) return i;
    }
    return -1;
}

/* a Latin-1 code that is one of the PicoCalc's keys */
static bool taken(int c) {
    return (c >= 0xB4 && c <= 0xB7) || c == 0xC1 || (c >= 0xD0 && c <= 0xD7 && c != 0xD3);
}

/* a dead key and the next character, joined; -1 if they do not join */
static int join(int d, int c) {
    static const char vowels[] = "AEIOUYN";
    /* the capitals with each accent (0: none in Latin-1); the small letters are 0x20 above */
    static const unsigned char caps[5][7] = {
        {0xC0, 0xC8, 0xCC, 0xD2, 0xD9, 0, 0},       /* grave */
        {0xC1, 0xC9, 0xCD, 0xD3, 0xDA, 0xDD, 0},    /* acute */
        {0xC2, 0xCA, 0xCE, 0xD4, 0xDB, 0, 0},       /* circumflex */
        {0xC4, 0xCB, 0xCF, 0xD6, 0xDC, 0, 0},       /* diaeresis */
        {0xC3, 0, 0, 0xD5, 0, 0, 0xD1},             /* tilde */
    };
    if (d == DEAD_DIAERESIS && c == 'y') return 0xFF;
    bool small = c >= 'a' && c <= 'z';
    int up = small ? c - 0x20 : c;
    const char *v = up >= 'A' && up <= 'Z' ? strchr(vowels, up) : NULL;
    if (!v) return -1;
    int r = caps[d - 1][v - vowels];
    if (!r) return -1;
    return small ? r + 0x20 : r;
}

/* the accent of a dead key, on its own */
static int accent(int d) {
    static const unsigned char a[] = {'`', '\'', '^', 0xA8, '~'};
    return a[d - 1];
}

static bool small_letter(int c) { return (c >= 'a' && c <= 'z') || (c >= 0xDF && c <= 0xFF && c != 0xF7); }
static int capital(int c) { return c >= 'a' && c <= 'z' ? c - 0x20 : (c >= 0xE0 && c != 0xF7 ? c - 0x20 : c); }

int kbd_layout_key(int usage, bool shift, bool altgr, bool caps, int out[2], bool *as_alt) {
    int i;
    *as_alt = false;
    if (usage >= 0x04 && usage <= 0x38)
        i = usage - 0x04;
    else if (usage == 0x64)
        i = 53;
    else
        return -1;
    const kbd_layout_t *l = &layouts[current];
    int c = 0;
    if (altgr) {
        c = (unsigned char)l->altgr[i];
        if (!c) *as_alt = true;
    }
    if (!c) {
        int lo = (unsigned char)l->normal[i];
        bool up = shift;
        if (caps && small_letter(lo)) up = !up; /* Caps Lock: letters only */
        c = (unsigned char)(up ? l->shift[i] : l->normal[i]);
        if (up && !c && caps && small_letter(lo)) c = capital(lo);
    }
    if (!c) return 0;
    if (c >= DEAD_GRAVE && c <= DEAD_TILDE) {
        if (dead) { /* two dead keys: the first one's accent, and wait on the second */
            out[0] = accent(dead);
            dead = c;
            return 1;
        }
        dead = c;
        return 0;
    }
    int n = 0;
    if (dead) {
        int j = c == ' ' ? accent(dead) : join(dead, c);
        if (j >= 0 && !taken(j)) {
            out[n++] = j;
            dead = 0;
            return n;
        }
        if (j < 0 || taken(j)) out[n++] = accent(dead);
        dead = 0;
        if (c == ' ') return n;
    }
    if (!taken(c)) out[n++] = c;
    return n;
}
