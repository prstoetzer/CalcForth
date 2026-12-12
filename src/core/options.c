/*
 * OPTION: settings kept across power-off and put into effect at start-up,
 * in the manner of MMBasic's OPTION command.
 *
 *   OPTION CPU-SPEED 200      the processor clock, from the next start
 *   OPTION FONT 2             ... and so on; OPTION LIST shows them all,
 *   OPTION KEYBOARD de        a Bluetooth keyboard's layout (kbdlayout.c)
 *   OPTION RESET              puts them all back to the standard values
 *
 * Programs use OPTION@ OPTION! OPTION$@ OPTION$! and SAVE-OPTIONS.
 * The Pico keeps them in the last sector of its flash (src/pico/options_pico.c),
 * the host build in the file $CALCFORTH_OPTIONS or ~/.calcforth-options.
 *
 * SPDX-License-Identifier: MIT
 */
#include <string.h>
#include <stdio.h>
#include "forth.h"
#include "hal.h"
#include "console.h"
#include "clock.h"
#include "gfx.h"
#include "options.h"
#include "kbdlayout.h"

enum { K_NUM, K_MHZ, K_FLAG, K_COLOUR, K_LEVEL, K_LAYOUT };

typedef struct {
    const char *name, *alias; /* alias: MMBasic's name */
    uint8_t kind;
    int32_t min, max;
    const char *unit;
} opt_def_t;

static const opt_def_t defs[OPT_COUNT] = {
    [OPT_CPU_SPEED] = {"CPU-SPEED", "CPUSPEED", K_NUM, 48, 250, " MHz"},
    [OPT_LCD_SPEED] = {"LCD-SPEED", NULL, K_MHZ, 10000, 80000, " MHz"},
    [OPT_FONT] = {"FONT", NULL, K_NUM, 0, 2, ""},
    [OPT_INK] = {"INK", NULL, K_COLOUR, 0, 15, ""},
    [OPT_PAPER] = {"PAPER", NULL, K_COLOUR, 0, 15, ""},
    [OPT_BACKLIGHT] = {"BACKLIGHT", NULL, K_LEVEL, 16, 255, ""},
    [OPT_KBD_BACKLIGHT] = {"KBD-BACKLIGHT", NULL, K_LEVEL, 0, 255, ""},
    [OPT_SCREEN_OFF] = {"SCREEN-OFF", NULL, K_NUM, 0, 120, " min"},
    [OPT_STATUS_BAR] = {"STATUS-BAR", NULL, K_FLAG, 0, 1, ""},
    [OPT_VOLUME] = {"VOLUME", NULL, K_NUM, 0, 100, ""},
    [OPT_BAUD] = {"BAUD", "BAUDRATE", K_NUM, 300, 921600, ""},
    [OPT_SERIAL] = {"SERIAL", NULL, K_FLAG, 0, 1, ""},
    [OPT_USB] = {"USB", NULL, K_FLAG, 0, 1, ""},
    [OPT_KEYBOARD] = {"KEYBOARD", "KEYBOARDLAYOUT", K_LAYOUT, 0, 9, ""},
};
#define OPT_TZ OPT_COUNT /* the one text option */

static const char *const colour_names[16] = {
    "BLACK", "RED", "GREEN", "YELLOW", "BLUE", "MAGENTA", "CYAN", "LIGHT-GREY",
    "GREY", "BRIGHT-RED", "BRIGHT-GREEN", "BRIGHT-YELLOW", "BRIGHT-BLUE", "BRIGHT-MAGENTA", "BRIGHT-CYAN", "WHITE"};

static opt_store_t store;
static bool loaded;
void io_screen_off(int minutes);
void io_screen_awake(void);

uint32_t opt_sum(const opt_store_t *s) {
    const uint8_t *p = (const uint8_t *)s;
    uint32_t h = 2166136261u;
    for (size_t i = 0; i < offsetof(opt_store_t, sum); i++) h = (h ^ p[i]) * 16777619u;
    return h;
}

bool opt_valid(const opt_store_t *s) {
    return s->magic == OPT_MAGIC && s->version == OPT_VERSION && s->size == sizeof(opt_store_t) &&
           s->sum == opt_sum(s) && memchr(s->tz, 0, OPT_TEXT);
}

static void blank(opt_store_t *s) {
    memset(s, 0, sizeof *s);
    s->magic = OPT_MAGIC;
    s->version = OPT_VERSION;
    s->size = sizeof *s;
    for (int i = 0; i < OPT_SLOTS; i++) s->val[i] = OPT_UNSET;
}

static void load(void) {
    if (loaded) return;
    loaded = true;
    if (!hal_options_read(&store, sizeof store) || !opt_valid(&store)) blank(&store);
}

static bool all_standard(const opt_store_t *s) {
    for (int i = 0; i < OPT_SLOTS; i++)
        if (s->val[i] != OPT_UNSET) return false;
    return s->tz[0] == 0;
}

/* write the options if they differ from what is kept; with nothing kept and
 * nothing but standard values to keep, the flash is left alone */
static int save(void) {
    load();
    store.sum = opt_sum(&store);
    opt_store_t old;
    bool have = hal_options_read(&old, sizeof old);
    if (have && !memcmp(&old, &store, sizeof store)) return 0;
    if (!have && all_standard(&store)) return 0;
    return hal_options_write(&store, sizeof store);
}

static int32_t standard(int id) {
    switch (id) {
    case OPT_CPU_SPEED: return hal_cpu_mhz_standard();
    case OPT_LCD_SPEED: return 62500;
    case OPT_FONT: return 1;
    case OPT_INK: return 15;
    case OPT_PAPER: return 0;
    case OPT_BACKLIGHT:
    case OPT_KBD_BACKLIGHT: return -1;
    case OPT_SCREEN_OFF: return 0;
    case OPT_STATUS_BAR: return 1;
    case OPT_VOLUME: return 60;
    case OPT_BAUD: return 115200;
    case OPT_SERIAL:
    case OPT_USB: return 1;
    case OPT_KEYBOARD: return 0;
    }
    return 0;
}

int32_t option_value(int id) {
    load();
    int32_t v = store.val[id];
    return v == OPT_UNSET ? standard(id) : v;
}

static int32_t max_of(int id) { return id == OPT_CPU_SPEED ? hal_cpu_mhz_max() : defs[id].max; }

/* put a value into effect now (CPU-SPEED waits for the next start) */
static void apply(int id, int32_t v) {
    switch (id) {
    case OPT_LCD_SPEED: hal_lcd_khz((uint32_t)v); break;
    case OPT_FONT:
        con_set_font((int)v);
        vm.out_col = 0;
        break;
    case OPT_INK: con_ink((int)v); break;
    case OPT_PAPER: con_paper((int)v); break;
    case OPT_BACKLIGHT:
        if (v >= 0) hal_backlight((int)v);
        break;
    case OPT_KBD_BACKLIGHT:
        if (v >= 0) hal_kbd_backlight((int)v);
        break;
    case OPT_SCREEN_OFF: io_screen_off((int)v); break;
    case OPT_STATUS_BAR:
        con_status_enable(v != 0);
        vm.out_col = 0;
        break;
    case OPT_VOLUME: music_set_volume((int)v); break;
    case OPT_BAUD: hal_serial_baud((uint32_t)v); break;
    case OPT_SERIAL: serial_echo = v != 0; break;
    case OPT_USB: hal_usb_echo(v != 0); break;
    case OPT_KEYBOARD: kbd_layout_set((int)v); break;
    }
}

/* ---------------- start-up ---------------- */
static bool is_set(int id) { return store.val[id] != OPT_UNSET; }

void options_boot(int stage) {
    load();
    static const uint8_t screen[] = {OPT_LCD_SPEED, OPT_FONT, OPT_INK, OPT_PAPER, OPT_STATUS_BAR};
    static const uint8_t devices[] = {OPT_BACKLIGHT, OPT_KBD_BACKLIGHT, OPT_SCREEN_OFF, OPT_VOLUME,
                                      OPT_BAUD, OPT_SERIAL, OPT_USB, OPT_KEYBOARD};
    if (stage == 0) {
        if (store.tz[0]) clock_set_rule(store.tz, strlen(store.tz));
    } else if (stage == 1) {
        for (size_t i = 0; i < sizeof screen; i++)
            if (is_set(screen[i])) apply(screen[i], store.val[screen[i]]);
        if (is_set(OPT_PAPER)) con_page(); /* the whole screen in the new colour */
    } else {
        for (size_t i = 0; i < sizeof devices; i++)
            if (is_set(devices[i])) apply(devices[i], store.val[devices[i]]);
        int bad = hal_cpu_mhz_refused();
        if (bad) {
            char line[120];
            store.val[OPT_CPU_SPEED] = OPT_UNSET;
            save();
            snprintf(line, sizeof line, "CalcForth did not start at %d MHz, so OPTION CPU-SPEED is back to the standard %d MHz.",
                     bad, (int)standard(OPT_CPU_SPEED));
            if (vm.out_col) forth_cr();
            forth_puts(line);
            forth_cr();
        }
    }
}

/* ---------------- names and values ---------------- */
static bool same(const char *s, cell n, const char *name) {
    if (!name || (cell)strlen(name) != n) return false;
    for (cell i = 0; i < n; i++) {
        char a = s[i], b = name[i];
        if (a >= 'a' && a <= 'z') a = (char)(a - 32);
        if (a == '_') a = '-';
        if (a != b) return false;
    }
    return true;
}

static int find(const char *s, cell n) {
    for (int i = 0; i < OPT_COUNT; i++)
        if (same(s, n, defs[i].name) || same(s, n, defs[i].alias)) return i;
    if (same(s, n, "TZ") || same(s, n, "TIMEZONE")) return OPT_TZ;
    return -1;
}

static int find_or_throw(const char *s, cell n) {
    int id = find(s, n);
    if (id < 0) forth_throw_msg(ERR_ARG_TYPE, "unknown option: OPTION LIST shows them");
    return id;
}

/* an option's value as text, as OPTION LIST shows it */
static void describe(int id, int32_t v, char *buf, size_t n) {
    const opt_def_t *d = &defs[id];
    switch (d->kind) {
    case K_MHZ:
        if (v % 1000)
            snprintf(buf, n, "%d.%d MHz", (int)(v / 1000), (int)(v % 1000 / 100));
        else
            snprintf(buf, n, "%d MHz", (int)(v / 1000));
        break;
    case K_FLAG: snprintf(buf, n, "%s", v ? "ON" : "OFF"); break;
    case K_LAYOUT: snprintf(buf, n, "%s (%s)", kbd_layout_name((int)v), kbd_layout_title((int)v)); break;
    case K_COLOUR: {
        int k = snprintf(buf, n, "%d ", (int)v);
        for (const char *c = colour_names[v & 15]; *c && k + 1 < (int)n; c++) buf[k++] = (char)(*c >= 'A' && *c <= 'Z' ? *c + 32 : *c);
        buf[k] = 0;
        break;
    }
    case K_LEVEL:
        if (v < 0)
            snprintf(buf, n, "as the keyboard has it");
        else
            snprintf(buf, n, "%d", (int)v);
        break;
    default:
        if (id == OPT_SCREEN_OFF && v == 0)
            snprintf(buf, n, "never");
        else
            snprintf(buf, n, "%d%s", (int)v, d->unit);
    }
}

static char range_msg[96];

static void out_of_range(int id) {
    const opt_def_t *d = &defs[id];
    if (d->kind == K_MHZ)
        snprintf(range_msg, sizeof range_msg, "%s is %d to %d MHz", d->name, (int)(d->min / 1000), (int)(d->max / 1000));
    else
        snprintf(range_msg, sizeof range_msg, "%s is %d to %d%s", d->name, (int)d->min, (int)max_of(id), d->unit);
    forth_throw_msg(ERR_RANGE, range_msg);
}

/* check a value, and turn it into what is kept; throws if it cannot be used */
static int32_t check(int id, int32_t v) {
    const opt_def_t *d = &defs[id];
    if (d->kind == K_FLAG) return v != 0;
    if (d->kind == K_LEVEL && v < 0) return -1;
    if (v < d->min || v > max_of(id)) out_of_range(id);
    if (id == OPT_CPU_SPEED && !hal_cpu_mhz_possible((int)v)) {
        int lo = (int)v, hi = (int)v;
        while (lo > d->min && !hal_cpu_mhz_possible(lo)) lo--;
        while (hi < max_of(id) && !hal_cpu_mhz_possible(hi)) hi++;
        snprintf(range_msg, sizeof range_msg, "the clock cannot make %d MHz: %d or %d can", (int)v, lo, hi);
        forth_throw_msg(ERR_RANGE, range_msg);
    }
    if ((id == OPT_INK && v == option_value(OPT_PAPER)) || (id == OPT_PAPER && v == option_value(OPT_INK)))
        forth_throw_msg(ERR_RANGE, "INK and PAPER would be the same colour");
    return v;
}

/* keep a value (OPT_UNSET for the standard one) and put it into effect */
static void set(int id, int32_t v) {
    load();
    if (v != OPT_UNSET) v = check(id, v);
    int32_t now = v == OPT_UNSET ? standard(id) : v;
    store.val[id] = now == standard(id) ? OPT_UNSET : now;
    apply(id, now);
}

static void set_tz(const char *s, cell n) {
    load();
    if (n <= 0) {
        store.tz[0] = 0;
        clock_set_fixed(0);
        return;
    }
    if (n >= OPT_TEXT || clock_set_rule(s, (size_t)n))
        forth_throw_msg(ERR_ARG_TYPE, "unknown time zone (try a rule such as EST5EDT,M3.2.0,M11.1.0)");
    memcpy(store.tz, s, (size_t)n);
    store.tz[n] = 0;
}

/* read a value typed after OPTION name */
static bool word_is(const char *s, cell n, const char *w) { return same(s, n, w); }

static int32_t parse_value(int id, const char *s, cell n) {
    const opt_def_t *d = &defs[id];
    if (word_is(s, n, "DEFAULT") || word_is(s, n, "STANDARD")) return OPT_UNSET;
    if (d->kind == K_FLAG) {
        if (word_is(s, n, "ON") || word_is(s, n, "YES") || word_is(s, n, "TRUE")) return 1;
        if (word_is(s, n, "OFF") || word_is(s, n, "NO") || word_is(s, n, "FALSE")) return 0;
    }
    if (d->kind == K_LAYOUT) {
        int i = kbd_layout_find(s, (int)n);
        if (i >= 0) return i;
    }
    if (d->kind == K_COLOUR) {
        for (int i = 0; i < 16; i++)
            if (word_is(s, n, colour_names[i])) return i;
        if (word_is(s, n, "LIGHT-GRAY")) return 7;
        if (word_is(s, n, "GRAY")) return 8;
    }
    /* a decimal number; MHz may have a fraction (62.5) */
    int64_t v = 0, frac = 0, scale = 1;
    bool neg = false, any = false, point = false;
    cell i = 0;
    if (i < n && (s[i] == '-' || s[i] == '+')) neg = s[i++] == '-';
    for (; i < n; i++) {
        char c = s[i];
        if (c == '.' && d->kind == K_MHZ && !point) {
            point = true;
            continue;
        }
        if (c < '0' || c > '9' || v > 100000000) {
            any = false;
            break;
        }
        any = true;
        if (point) {
            if (scale < 1000) frac = frac * 10 + (c - '0'), scale *= 10;
        } else
            v = v * 10 + (c - '0');
    }
    if (!any) {
        snprintf(range_msg, sizeof range_msg, "OPTION %s takes %s", d->name,
                 d->kind == K_FLAG     ? "ON or OFF"
                 : d->kind == K_COLOUR ? "a colour, 0 to 15 or a name such as WHITE"
                 : d->kind == K_LAYOUT ? "a layout: us uk de fr es it se no dk dvorak"
                                       : "a number, or DEFAULT");
        forth_throw_msg(ERR_ARG_TYPE, range_msg);
    }
    if (d->kind == K_MHZ) {
        if (v < 1000) v = v * 1000 + frac * 1000 / scale; /* MHz, else already kHz */
    } else if (id == OPT_CPU_SPEED && v >= 10000)
        v /= 1000; /* kHz, as MMBasic takes it */
    if (neg) v = -v;
    if (v > INT32_MAX || v < -INT32_MAX) v = INT32_MAX;
    return (int32_t)v;
}

/* ---------------- OPTION LIST ---------------- */
static void list_line(const char *mark, const char *name, const char *value) {
    char line[96];
    snprintf(line, sizeof line, "%s%-15s%s", mark, name, value);
    forth_puts(line);
    forth_cr();
}

static void list(void) {
    char v[48], b[64];
    load();
    if (vm.out_col) forth_cr();
    for (int i = 0; i < OPT_COUNT; i++) {
        describe(i, option_value(i), v, sizeof v);
        int now = i == OPT_CPU_SPEED ? hal_cpu_mhz() : 0;
        if (now && now != option_value(i)) {
            snprintf(b, sizeof b, "%s (now %d)", v, now);
            list_line(is_set(i) ? "*" : " ", defs[i].name, b);
            continue;
        }
        list_line(is_set(i) ? "*" : " ", defs[i].name, v);
    }
    list_line(store.tz[0] ? "*" : " ", "TZ", store.tz[0] ? store.tz : "none: UTC");
    forth_puts("* changed (OPTION name DEFAULT undoes)");
    forth_cr();
}

/* ---------------- restarting for a new speed ---------------- */
static void restart_if_needed(void) {
    int now = hal_cpu_mhz(), want = (int)option_value(OPT_CPU_SPEED);
    if (!now || now == want) return;
    char line[64];
    snprintf(line, sizeof line, "Restarting at %d MHz...", want);
    if (vm.out_col) forth_cr();
    forth_puts(line);
    forth_cr();
    forth_flush();
    hal_delay_us(300000);
    hal_reboot(false);
}

static void save_or_throw(void) {
    int r = save();
    if (r) forth_throw_msg(r, "the options could not be saved");
}

/* ---------------- words ---------------- */
/* OPTION ( "name" "value" -- ) */
static void w_option(void) {
    char *s, *t;
    cell n = parse_name(&s);
    if (n == 0) forth_throw_msg(ERR_ZERO_NAME, "OPTION LIST shows the options");
    if (same(s, n, "LIST")) {
        list();
        return;
    }
    if (same(s, n, "RESET")) {
        load();
        int32_t font = option_value(OPT_FONT), paper = option_value(OPT_PAPER);
        for (int i = 0; i < OPT_COUNT; i++)
            if (is_set(i)) {
                store.val[i] = OPT_UNSET;
                apply(i, standard(i));
            }
        store.tz[0] = 0;
        save_or_throw();
        if (font != option_value(OPT_FONT) || paper != option_value(OPT_PAPER)) con_page();
        forth_puts("Options back to the standard values");
        forth_cr();
        restart_if_needed();
        return;
    }
    int id = find_or_throw(s, n);
    cell m = parse_name(&t);
    char v[64];
    if (id == OPT_TZ) {
        if (m == 0) {
            list_line(" ", "TZ", store.tz[0] ? store.tz : "none: UTC");
            return;
        }
        if (same(t, m, "DEFAULT") || same(t, m, "NONE")) m = 0;
        set_tz(t, m);
        save_or_throw();
        return;
    }
    if (m == 0) { /* OPTION name: show one */
        describe(id, option_value(id), v, sizeof v);
        list_line(is_set(id) ? "*" : " ", defs[id].name, v);
        return;
    }
    int32_t old_paper = option_value(OPT_PAPER);
    set(id, parse_value(id, t, m));
    save_or_throw();
    if (id == OPT_PAPER && option_value(OPT_PAPER) != old_paper) con_page();
    if (id == OPT_CPU_SPEED) {
        if (!hal_cpu_mhz())
            forth_puts("(kept; this computer runs at its own speed)"), forth_cr();
        else
            restart_if_needed();
    }
}

static char *name_arg(cell *n) {
    *n = pop();
    return (char *)pop();
}

/* OPTION@ ( c-addr u -- n ): the value kept for start-up (flags as TRUE or FALSE) */
static void w_option_fetch(void) {
    cell n;
    char *s = name_arg(&n);
    int id = find_or_throw(s, n);
    if (id == OPT_TZ) forth_throw_msg(ERR_ARG_TYPE, "TZ is text: OPTION$@");
    int32_t v = option_value(id);
    push(defs[id].kind == K_FLAG ? FLAG(v) : v);
}

/* OPTION! ( n c-addr u -- ): keep a value and put it into effect, without saving */
static void w_option_store(void) {
    cell n;
    char *s = name_arg(&n);
    int id = find_or_throw(s, n);
    if (id == OPT_TZ) forth_throw_msg(ERR_ARG_TYPE, "TZ is text: OPTION$!");
    cell v = pop();
    if (v > INT32_MAX || v < INT32_MIN + 1) out_of_range(id);
    set(id, (int32_t)v);
}

/* OPTION$@ ( c-addr u -- c-addr2 u2 ) and OPTION$! ( c-addr2 u2 c-addr u -- ): TZ */
static void w_option_sfetch(void) {
    cell n;
    char *s = name_arg(&n);
    if (find_or_throw(s, n) != OPT_TZ) forth_throw_msg(ERR_ARG_TYPE, "only TZ is text: OPTION@");
    load();
    push((cell)store.tz);
    push((cell)strlen(store.tz));
}
static void w_option_sstore(void) {
    cell n;
    char *s = name_arg(&n);
    if (find_or_throw(s, n) != OPT_TZ) forth_throw_msg(ERR_ARG_TYPE, "only TZ is text: OPTION!");
    cell m = pop();
    const char *t = (const char *)pop();
    set_tz(t, m);
}

/* OPTION-DEFAULT ( c-addr u -- n ): the standard value */
static void w_option_default(void) {
    cell n;
    char *s = name_arg(&n);
    int id = find_or_throw(s, n);
    if (id == OPT_TZ) forth_throw_msg(ERR_ARG_TYPE, "TZ is text");
    int32_t v = standard(id);
    push(defs[id].kind == K_FLAG ? FLAG(v) : v);
}

static void w_save_options(void) { save_or_throw(); }
static void w_screen_on(void) { io_screen_awake(); }
static void w_cpu_mhz_ok(void) {
    cell v = pop();
    push(FLAG(v >= defs[OPT_CPU_SPEED].min && v <= hal_cpu_mhz_max() && hal_cpu_mhz_possible((int)v)));
}

const cword_t option_words[] = {
    {"OPTION", w_option, 0},
    {"OPTION@", w_option_fetch, 0},
    {"OPTION!", w_option_store, 0},
    {"OPTION$@", w_option_sfetch, 0},
    {"OPTION$!", w_option_sstore, 0},
    {"OPTION-DEFAULT", w_option_default, 0},
    {"SAVE-OPTIONS", w_save_options, 0},
    {"SCREEN-ON", w_screen_on, 0},
    {"CPU-MHZ?", w_cpu_mhz_ok, 0},
    {0, 0, 0}};
