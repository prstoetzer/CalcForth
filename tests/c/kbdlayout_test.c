/*
 * Checks of the keyboard layouts (src/core/kbdlayout.c), on the computer:
 *   cc -Isrc/core -o build/kbdlayout_test tests/c/kbdlayout_test.c src/core/kbdlayout.c && build/kbdlayout_test
 * (make test does this). HID usages: 0x04 a, 0x1C y, 0x1D z, 0x1F 2, 0x2C Space,
 * 0x2E =, 0x2F [, 0x33 ;, 0x34 ', 0x35 `, 0x64 the ISO key.
 */
#include <stdio.h>
#include <string.h>
#include "kbdlayout.h"

static int passed, failed;

static void check(int ok, const char *what) {
    if (ok)
        passed++;
    else {
        failed++;
        printf("FAIL: %s\n", what);
    }
}

/* the characters from keys typed in a layout, as a string */
static const char *typed(const char *layout, const int *keys, int nkeys) {
    static char buf[32];
    int n = 0;
    kbd_layout_set(kbd_layout_find(layout, (int)strlen(layout)));
    for (int i = 0; i < nkeys; i++) {
        int usage = keys[i] & 0xFF;
        bool shift = keys[i] & 0x100, altgr = keys[i] & 0x200, caps = keys[i] & 0x400, as_alt;
        int out[2];
        int k = kbd_layout_key(usage, shift, altgr, caps, out, &as_alt);
        for (int j = 0; j < k; j++) buf[n++] = (char)out[j];
        if (k < 0) buf[n++] = '?';
    }
    buf[n] = 0;
    return buf;
}
#define S 0x100
#define AG 0x200
#define CAPS 0x400
#define T(layout, want, ...)                                                                   \
    do {                                                                                       \
        static const int k[] = {__VA_ARGS__};                                                 \
        const char *got = typed(layout, k, (int)(sizeof k / sizeof k[0]));                    \
        char what[80];                                                                         \
        snprintf(what, sizeof what, "%s: %s (got %s)", layout, want, got);                   \
        check(!strcmp(got, want), what);                                                       \
    } while (0)

int main(void) {
    check(kbd_layouts() == 10, "ten layouts");
    check(kbd_layout_find("DE", 2) == kbd_layout_find("de", 2) && kbd_layout_find("de", 2) > 0, "names in any case");
    check(kbd_layout_find("xx", 2) < 0, "no such layout");
    T("us", "a@\"", 0x04, S | 0x1F, S | 0x34);
    T("us", "A", CAPS | 0x04);
    T("us", "2", CAPS | 0x1F);
    T("uk", "\"\xa3@#", S | 0x1F, S | 0x20, S | 0x34, 0x32);
    T("uk", "\\|", 0x64, S | 0x64);
    T("de", "zy", 0x1C, 0x1D);
    T("de", "\xfc\xdc\xe4\xdf", 0x2F, S | 0x2F, 0x34, 0x2D);
    T("de", "@{\\", AG | 0x14, AG | 0x24, AG | 0x2D);
    T("de", "<>|", 0x64, S | 0x64, AG | 0x64);
    T("de", "\xe9", 0x2E, 0x08);                    /* dead acute, e: é */
    T("de", "\xea", 0x35, 0x08);                    /* dead circumflex, e: ê */
    T("de", "^", 0x35, 0x2C);                       /* dead circumflex, space: ^ */
    T("de", "^x", 0x35, 0x1B);                      /* dead circumflex, x: both */
    T("de", "\xdc", CAPS | 0x2F);                   /* Caps Lock and ü */
    T("de", "", S | 0x33);                          /* Ö is a PicoCalc key's code */
    T("fr", "aqzw,m", 0x14, 0x04, 0x1A, 0x1D, 0x10, 0x33);
    T("fr", "&\xe9\"1", 0x1E, 0x1F, 0x20, S | 0x1E);
    T("fr", "@#", AG | 0x27, AG | 0x20);
    T("fr", "\xe2\xfb", 0x2F, 0x04 + 16, 0x2F, 0x18); /* dead ^ then a (on the q key), then u */
    T("fr", "\xeb", S | 0x2F, 0x08);                /* dead ¨ then e */
    T("es", "\xf1\xe7\xa1\xbf", 0x33, 0x31, 0x2E, S | 0x2E);
    T("es", "\xe1\xc9", 0x34, 0x04, 0x34, S | 0x08); /* dead acute: á, É */
    T("es", "'", 0x34, 0x2C);                       /* dead acute, space: ' (´ is a key's code) */
    T("es", "\xe0", 0x2F, 0x04);                    /* dead grave: à */
    T("es", "~a", AG | 0x21, 0x04);                 /* ~ on AltGr+4 is not a dead key */
    T("it", "\xe8\xe9\xf2\xe0\xec", 0x2F, S | 0x2F, 0x33, 0x34, 0x2E);
    T("se", "\xe5\xf6\xe4\xc5\xc4", 0x2F, 0x33, 0x34, S | 0x2F, S | 0x34);
    T("se", "\xfc", 0x30, 0x18);                    /* dead diaeresis, u */
    T("se", "\xf1", AG | 0x30, 0x11);               /* dead tilde, n */
    T("se", "@\xa3$", AG | 0x1F, AG | 0x20, AG | 0x21);
    T("no", "\xf8\xe6\xd8\xc6", 0x33, 0x34, S | 0x33, S | 0x34);
    T("dk", "\xe6\xf8", 0x33, 0x34);
    T("dvorak", "aoeuid", 0x04, 0x16, 0x07, 0x09, 0x0A, 0x0B);
    T("dvorak", "',.p", 0x14, 0x1A, 0x08, 0x15);
    T("dvorak", "S", CAPS | 0x33);
    T("de", "?", 0x3A);                             /* F1 is not the layouts' to give */
    T("de", "+*", 0x30, S | 0x30);
    printf("kbdlayout checks: %d passed, %d failed\n", passed, failed);
    return failed != 0;
}
