/*
 * CalcForth PicoCalc words: console control, graphics, sound, power,
 * keyboard state, GPIO, PSRAM, random numbers, status bar.
 *
 * SPDX-License-Identifier: MIT
 */
#include <stdio.h>
#include "forth.h"
#include "hal.h"
#include "hw.h"
#include "clock.h"
#include "console.h"
#include "lcd.h"
#include "gfx.h"
#include "sound.h"

uint16_t gcolor = 0xFFFF;   /* COLOR: the drawing colour (also image.c's) */

/* ---------------- console ---------------- */
static void w_font(void) {
    if (!con_set_font((int)pop())) forth_throw(ERR_RANGE);
    vm.out_col = 0;
}
static void w_font_fetch(void) { push(con_font()); }
static void w_ink(void) { con_ink((int)pop()); }
static void w_paper(void) { con_paper((int)pop()); }
static void w_palette_store(void) {
    cell n = pop();
    con_set_palette((int)n, (uint16_t)pop());
    con_redraw();
}
static void w_palette_fetch(void) { push(con_get_palette((int)pop())); }
static void w_status_on(void) { con_status_enable(true); vm.out_col = 0; }
static void w_status_off(void) { con_status_enable(false); vm.out_col = 0; }
static void w_status_q(void) { push(FLAG(con_status_enabled())); }

/* ---------------- terminal emulation ---------------- */
static void w_terminal_mode(void) {
    cell m = pop();
    if (m < 0 || m > 3) forth_throw(ERR_RANGE);
    con_set_term((int)m);
    vm.out_col = 0;
}
static void w_terminal_mode_fetch(void) { push(con_term_mode()); }

/* TERMINAL-KEY ( key -- c-addr u ): the bytes a key sends to a remote computer */
static void w_terminal_key(void) {
    static char out[16];
    int k = (int)pop(), mode = con_term_mode();
    int base = k & 0xFF, mods = 0, n = 0;
    bool alt = (k & KMOD_ALT) != 0;
    if (k & KMOD_SHIFT) mods |= 1;
    if (alt) mods |= 2;
    if (k & KMOD_CTRL) mods |= 4;
    char fin = 0, tilde = 0;
    switch (base) {
    case K_UP: fin = 'A'; break;
    case K_DOWN: fin = 'B'; break;
    case K_RIGHT: fin = 'C'; break;
    case K_LEFT: fin = 'D'; break;
    case K_HOME: fin = 'H'; break;
    case K_END: fin = 'F'; break;
    case K_INSERT: tilde = 2; break;
    case K_DELETE: tilde = 3; break;
    case K_PGUP: tilde = 5; break;
    case K_PGDN: tilde = 6; break;
    case K_F1: case K_F2: case K_F3: case K_F4: fin = (char)('P' + base - K_F1); break;
    case K_F5: tilde = 15; break;
    case K_F6: tilde = 17; break;
    case K_F7: tilde = 18; break;
    case K_F8: tilde = 19; break;
    case K_F9: tilde = 20; break;
    case K_F10: tilde = 21; break;
    case K_F11: tilde = 23; break;
    case K_F12: tilde = 24; break;
    case K_CAPS: case K_POWER: case K_BREAK: push((cell)out); push(0); return;
    }
    if (mode == 2) { /* VT52: arrows, Home and PF1-PF3 */
        if (fin && fin != 'F' && fin != 'S') n = snprintf(out, sizeof out, "\033%c", fin);
        else if (fin || tilde == 3) n = tilde == 3 ? snprintf(out, sizeof out, "\177") : 0;
    } else if (mode == 3) { /* dumb: no keys for moving about */
        if (tilde == 3) n = snprintf(out, sizeof out, "\177");
    } else if (fin) {
        bool cursor = fin <= 'D' || fin == 'H' || fin == 'F';
        if (mods) n = snprintf(out, sizeof out, "\033[1;%d%c", mods + 1, fin);
        else if (!cursor || con_term_app_cursor()) n = snprintf(out, sizeof out, "\033O%c", fin);
        else n = snprintf(out, sizeof out, "\033[%c", fin);
    } else if (tilde) {
        if (mods) n = snprintf(out, sizeof out, "\033[%d;%d~", tilde, mods + 1);
        else n = snprintf(out, sizeof out, "\033[%d~", tilde);
    }
    if (!fin && !tilde) {
        if (alt) out[n++] = 27;
        if (base == K_ENTER) out[n++] = '\r';
        else if (base == K_BS) out[n++] = mode == 1 || mode == 0 ? 127 : 8;
        else if (base == K_TAB && (k & KMOD_SHIFT) && mode < 2) n += snprintf(out + n, sizeof out - n, "\033[Z");
        else if (base < 0x80) out[n++] = (char)base;
        else if (base >= 0xA0) { /* a Latin-1 letter, as UTF-8 */
            out[n++] = (char)(0xC0 | (base >> 6));
            out[n++] = (char)(0x80 | (base & 0x3F));
        }
    }
    push((cell)out);
    push(n);
}

/* TERMINAL-REPLY ( -- c-addr u ): what the remote computer asked the terminal for */
static void w_terminal_reply(void) {
    static uint8_t out[64];
    int n = con_term_reply(out, (int)sizeof out);
    push((cell)out);
    push(n);
}

extern bool io_raw_keys;
static void w_raw_keys(void) { io_raw_keys = pop() != 0; }
static void w_cursor_on(void) { con_cursor_enable(true); }
static void w_cursor_off(void) { con_cursor_enable(false); }
static void w_cursor_tick(void) { con_cursor_keep(); }
static void w_cols(void) { push(hal_console_cols()); }
static void w_rows(void) { push(hal_console_rows()); }
static void w_serial_on(void) { serial_echo = true; }
static void w_serial_off(void) { serial_echo = false; }
static void w_redraw(void) { con_redraw(); }
static void w_display(void) { lcd_display_on(pop() != 0); }

/* ---------------- graphics ---------------- */
static void w_rgb(void) {
    cell b = pop(), g = pop(), r = pop();
    push(RGB565(r & 255, g & 255, b & 255));
}
static void w_color(void) { gcolor = (uint16_t)pop(); }
static void w_color_fetch(void) { push(gcolor); }
static void w_plot(void) {
    cell y = pop(), x = pop();
    con_flush();
    gfx_plot((int)x, (int)y, gcolor);
}
static void w_pixel(void) {
    uint16_t c = (uint16_t)pop();
    cell y = pop(), x = pop();
    con_flush();
    gfx_plot((int)x, (int)y, c);
}
static void w_pixel_fetch(void) {
    cell y = pop(), x = pop();
    uint16_t px = 0;
    con_flush();
    lcd_read_rect((int)x, (int)y, 1, 1, &px);
    push(px);
}
static void w_line(void) {
    cell y1 = pop(), x1 = pop(), y0 = pop(), x0 = pop();
    gfx_line((int)x0, (int)y0, (int)x1, (int)y1, gcolor);
}
static void w_rect(void) {
    cell h = pop(), w = pop(), y = pop(), x = pop();
    gfx_rect((int)x, (int)y, (int)w, (int)h, gcolor);
}
static void w_fill_rect(void) {
    cell h = pop(), w = pop(), y = pop(), x = pop();
    gfx_fill_rect((int)x, (int)y, (int)w, (int)h, gcolor);
}
static void w_circle(void) {
    cell r = pop(), y = pop(), x = pop();
    gfx_circle((int)x, (int)y, (int)r, gcolor);
}
static void w_fill_circle(void) {
    cell r = pop(), y = pop(), x = pop();
    gfx_fill_circle((int)x, (int)y, (int)r, gcolor);
}
static void w_ellipse(void) {
    cell ry = pop(), rx = pop(), y = pop(), x = pop();
    gfx_ellipse((int)x, (int)y, (int)rx, (int)ry, gcolor);
}
static void w_fill_ellipse(void) {
    cell ry = pop(), rx = pop(), y = pop(), x = pop();
    gfx_fill_ellipse((int)x, (int)y, (int)rx, (int)ry, gcolor);
}
static void w_triangle(void) {
    cell y2 = pop(), x2 = pop(), y1 = pop(), x1 = pop(), y0 = pop(), x0 = pop();
    gfx_triangle((int)x0, (int)y0, (int)x1, (int)y1, (int)x2, (int)y2, gcolor);
}
static void w_fill_triangle(void) {
    cell y2 = pop(), x2 = pop(), y1 = pop(), x1 = pop(), y0 = pop(), x0 = pop();
    gfx_fill_triangle((int)x0, (int)y0, (int)x1, (int)y1, (int)x2, (int)y2, gcolor);
}
static void w_blit(void) {
    cell h = pop(), w = pop(), y = pop(), x = pop();
    const uint16_t *p = (const uint16_t *)pop();
    gfx_blit((int)x, (int)y, (int)w, (int)h, p);
}
static void w_fill_screen(void) {
    uint16_t c = (uint16_t)pop();
    gfx_fill_rect(0, 0, LCD_W, LCD_H, c);
}
static void w_gtext(void) {
    cell n = pop();
    const char *s = (const char *)pop();
    cell y = pop(), x = pop();
    con_draw_text_px((int)x, (int)y, s, (int)n, gcolor, 0, true);
}
static void w_gtext_bg(void) {
    uint16_t bg = (uint16_t)pop();
    cell n = pop();
    const char *s = (const char *)pop();
    cell y = pop(), x = pop();
    con_draw_text_px((int)x, (int)y, s, (int)n, gcolor, bg, false);
}
static void w_screen_width(void) { push(LCD_W); }
static void w_screen_height(void) { push(LCD_H); }
static void w_char_size(void) {
    push(con_font_w());
    push(con_font_h());
}

/* ---------------- sound ---------------- */
static void w_tone(void) {
    cell ms = pop(), f = pop();
    music_tone((int)f, (int)ms);
}
static void w_sound(void) {
    cell f = pop();
    music_stop();
    if (!snd_tone(f > 0 ? (uint32_t)f : 0, f > 0 ? music_volume() : 0)) {
        if (f > 0)
            hal_tone((uint32_t)f, (uint32_t)f, music_volume());
        else
            hal_tone(0, 0, 0);
    }
}
static void w_quiet(void) {   /* the tune, the tone, and the sample engine */
    music_stop();
    snd_stop_all();
}
static void w_beep(void) { music_tone(1000, 80); }
static void w_volume(void) { music_set_volume((int)pop()); }
static void w_volume_fetch(void) { push(music_volume()); }
static void w_play(void) {
    cell n = pop();
    const char *s = (const char *)pop();
    music_play(s, (int)n);
}
static void w_playing(void) { push(FLAG(music_playing())); }

/* ---------------- power and keyboard controller ---------------- */
static void w_battery(void) {
    int b = hal_battery();
    push(b < 0 ? -1 : (b & 0x7F));
}
static void w_charging(void) {
    int b = hal_battery();
    push(FLAG(b > 0 && (b & 0x80)));
}
static void w_backlight(void) { hal_backlight((int)(pop() & 255)); }
static void w_backlight_fetch(void) { push(hal_backlight(-1)); }
static void w_kbd_backlight(void) { hal_kbd_backlight((int)(pop() & 255)); }
static void w_kbd_backlight_fetch(void) { push(hal_kbd_backlight(-1)); }
static void w_power_off(void) {
    forth_flush();
    if (!hal_power_off(1)) forth_throw_msg(ERR_UNSUPPORTED, "keyboard BIOS has no power-off");
}
static void w_bios(void) { push(hal_bios_version()); }
static void w_key_down(void) { push(FLAG(hal_key_down((int)pop()))); }
static void w_inkey(void) {
    if (!forth_key_avail()) {
        push(0);
        return;
    }
    push(io_key_get() & 0xFF);
}

/* ---------------- GPIO ----------------
 * Setting a pin up or driving it would take it from the screen, the SD card
 * or whatever else has it, so those words refuse pins in use (hw_pin_check
 * says why); reading a pin is always allowed. */
static void pin_mode(int mode) {
    cell pin = pop();
    hw_pin_check(pin);
    hal_gpio_mode((int)pin, mode);
}
static void w_pin_input(void) { pin_mode(0); }
static void w_pin_output(void) { pin_mode(1); }
static void w_pin_pullup(void) { pin_mode(2); }
static void w_pin_pulldown(void) { pin_mode(3); }
static void w_pin_store(void) {
    cell pin = pop();
    cell v = pop();
    hw_pin_check(pin);
    hal_gpio_put((int)pin, v != 0);
}
static void w_pin_fetch(void) { push(FLAG(hal_gpio_get((int)pop()))); }
/* channels 0 and 1 are GP26 and GP27, the speakers: reading them would
 * stop the sound, so they need the pin to be free; 3 (GP29) measures VSYS */
static void w_adc_fetch(void) {
    cell ch = pop();
    if (ch >= 0 && ch <= 2) hw_pin_check(26 + ch);
    push(hal_adc_read((int)ch));
}
static void w_led(void) { hal_led(pop() != 0); }

/* ---------------- PSRAM ---------------- */
static void need_psram(uint32_t addr, uint32_t n) {
    uint32_t sz = hal_psram_size();
    if (!sz) forth_throw_msg(ERR_UNSUPPORTED, "no PSRAM");
    if (addr >= sz || n > sz - addr) forth_throw(ERR_BAD_ADDR);
}
static void w_psram_size(void) { push((cell)hal_psram_size()); }
static void w_dot_psram(void) {
    char b[128];
    hal_psram_describe(b, sizeof b);
    if (vm.out_col) forth_cr();
    forth_puts(b);
    forth_cr();
}
static void w_psram_fetch(void) {
    uint32_t a = (uint32_t)pop();
    cell v = 0;
    need_psram(a, sizeof v);
    hal_psram_read(a, &v, sizeof v);
    push(v);
}
static void w_psram_store(void) {
    uint32_t a = (uint32_t)pop();
    cell v = pop();
    need_psram(a, sizeof v);
    hal_psram_write(a, &v, sizeof v);
}
static void w_psram_cfetch(void) {
    uint32_t a = (uint32_t)pop();
    uint8_t v = 0;
    need_psram(a, 1);
    hal_psram_read(a, &v, 1);
    push(v);
}
static void w_psram_cstore(void) {
    uint32_t a = (uint32_t)pop();
    uint8_t v = (uint8_t)pop();
    need_psram(a, 1);
    hal_psram_write(a, &v, 1);
}
static void w_to_psram(void) { /* ( addr paddr u -- ) */
    uint32_t n = (uint32_t)pop(), pa = (uint32_t)pop();
    const void *src = (const void *)pop();
    need_psram(pa, n);
    hal_psram_write(pa, src, n);
}
static void w_psram_from(void) { /* ( paddr addr u -- ) */
    uint32_t n = (uint32_t)pop();
    void *dst = (void *)pop();
    uint32_t pa = (uint32_t)pop();
    need_psram(pa, n);
    hal_psram_read(pa, dst, n);
}

/* ---------------- random numbers ---------------- */
static uint32_t rng_state = 0x9E3779B9u;
static uint32_t rng_next(void) {
    uint32_t x = rng_state;
    x ^= x << 13;
    x ^= x >> 17;
    x ^= x << 5;
    return rng_state = x ? x : 0x9E3779B9u;
}
static void w_random(void) { push((cell)rng_next()); }
static void w_rnd(void) {
    cell n = pop();
    if (n <= 0) {
        push(0);
        return;
    }
    push((cell)((uint64_t)rng_next() * (uint64_t)n >> 32));
}
static void w_seed(void) { rng_state = (uint32_t)pop() | 1u; }
static void w_frandom(void) { fpush((rng_next() >> 5) * (1.0 / 134217728.0)); }

/* ---------------- system ---------------- */
static void w_reboot(void) {
    forth_flush();
    hal_reboot(false);
}
static void w_bootsel(void) {
    forth_flush();
    hal_reboot(true);
}

static void w_dot_version(void) {
    char buf[96];
    snprintf(buf, sizeof buf, "CalcForth %s for %s (%d-bit cells)", CALCFORTH_VERSION, hal_platform_name(), CELL_BITS);
    forth_puts(buf);
    forth_cr();
}

static void w_version_str(void) { /* VERSION$ ( -- c-addr u ) */
    push((cell)CALCFORTH_VERSION);
    push((cell)strlen(CALCFORTH_VERSION));
}
static void w_firmware_str(void) { /* FIRMWARE$ ( -- c-addr u ) */
    const char *s = hal_firmware_name();
    push((cell)s);
    push((cell)strlen(s));
}

static void w_dot_free(void) {
    char buf[96];
    if (vm.out_col) forth_cr();
    snprintf(buf, sizeof buf, "Dictionary: %lu bytes free of %lu", (unsigned long)(vm.dict_end - vm.here),
             (unsigned long)(vm.dict_end - vm.dict));
    forth_puts(buf);
    forth_cr();
    snprintf(buf, sizeof buf, "Heap:       %lu bytes free (largest %lu)", (unsigned long)heap_free_bytes(),
             (unsigned long)heap_largest());
    forth_puts(buf);
    forth_cr();
    snprintf(buf, sizeof buf, "Words in C: %d of %d", cword_count, cword_slots());
    forth_puts(buf);
    forth_cr();
}

static void print_tm(const clock_tm_t *tm, const char *zone) {
    char buf[48];
    snprintf(buf, sizeof buf, "%04d-%02d-%02d %02d:%02d:%02d ", tm->year, tm->mon, tm->day, tm->hour, tm->min,
             tm->sec);
    forth_puts(buf);
    if (zone && *zone) {
        forth_puts(zone);
        forth_space();
    }
}

static void w_dot_time(void) {
    clock_tm_t tm;
    const char *zone;
    clock_local(&tm, &zone);
    print_tm(&tm, zone);
}

static void w_dot_utc(void) {
    clock_tm_t tm;
    clock_utc_tm(&tm);
    print_tm(&tm, "UTC");
}

/* ---------------- status bar ---------------- */
void sys_status_update(void) {
    if (!con_ready() || !con_status_enabled()) return;
    char left[80], right[40];
    int k = 0;
    const char *bn;
    char bb[8];
    switch (vm.base) {
    case 10: bn = "DEC"; break;
    case 16: bn = "HEX"; break;
    case 2: bn = "BIN"; break;
    case 8: bn = "OCT"; break;
    default:
        snprintf(bb, sizeof bb, "B%ld", (long)vm.base);
        bn = bb;
    }
    cell d = depth();
    k += snprintf(left + k, sizeof left - k, "%s %s[%ld]", vm.state ? "COMPILE" : bn, vm.state ? "" : "",
                  (long)d);
    /* top three stack items, newest last */
    cell show = d < 3 ? d : 3;
    if (d > 3) k += snprintf(left + k, sizeof left - k, " ..");
    for (cell i = show - 1; i >= 0 && k < 48; i--) {
        cell v = vm.sp[i];
        if (vm.base == 16)
            k += snprintf(left + k, sizeof left - k, " %lX", (unsigned long)(ucell)v);
        else
            k += snprintf(left + k, sizeof left - k, " %ld", (long)v);
    }
    cell fd = vm.fp0 - vm.fp;
    if (fd > 0 && k < 44) k += snprintf(left + k, sizeof left - k, " F:%g", vm.fp[0]);
    if (k > 50) {
        left[50] = 0;
    }
    int r = 0;
    if (hal_time_valid()) {
        clock_tm_t tm;
        clock_local(&tm, NULL);
        r += snprintf(right + r, sizeof right - r, "%02d:%02d ", tm.hour, tm.min);
    }
#ifdef CALCFORTH_NET
    extern const char *net_status_text(void);
    const char *ns = net_status_text();
    if (ns) r += snprintf(right + r, sizeof right - r, "%s ", ns);
#endif
    int b = hal_battery();
    if (b >= 0) r += snprintf(right + r, sizeof right - r, "%d%%%s", b & 0x7F, (b & 0x80) ? "+" : "");
    right[r] = 0;
    con_status_set(left, right);
}

static void w_status_update(void) { sys_status_update(); }

/* ---------------- colour constants ---------------- */
#define COLOR(fn, r, g, b) \
    static void fn(void) { push(RGB565(r, g, b)); }
COLOR(c_black, 0, 0, 0)
COLOR(c_white, 255, 255, 255)
COLOR(c_red, 255, 0, 0)
COLOR(c_green, 0, 255, 0)
COLOR(c_blue, 0, 0, 255)
COLOR(c_yellow, 255, 255, 0)
COLOR(c_cyan, 0, 255, 255)
COLOR(c_magenta, 255, 0, 255)
COLOR(c_gray, 128, 128, 128)
COLOR(c_dgray, 64, 64, 64)
COLOR(c_lgray, 192, 192, 192)
COLOR(c_orange, 255, 165, 0)
COLOR(c_brown, 150, 75, 0)
COLOR(c_pink, 255, 160, 200)
COLOR(c_purple, 128, 0, 160)
COLOR(c_navy, 0, 0, 128)
COLOR(c_teal, 0, 128, 128)
COLOR(c_olive, 128, 128, 0)
COLOR(c_maroon, 128, 0, 0)
COLOR(c_dgreen, 0, 128, 0)

extern const cword_t editor_words[];
const cword_t sys_words[] = {
    {"FONT", w_font, 0},
    {"FONT@", w_font_fetch, 0},
    {"INK", w_ink, 0},
    {"PAPER", w_paper, 0},
    {"PALETTE!", w_palette_store, 0},
    {"PALETTE@", w_palette_fetch, 0},
    {"STATUS-ON", w_status_on, 0},
    {"STATUS-OFF", w_status_off, 0},
    {"STATUS?", w_status_q, 0},
    {"TERMINAL-MODE", w_terminal_mode, 0},
    {"TERMINAL-MODE@", w_terminal_mode_fetch, 0},
    {"TERMINAL-KEY", w_terminal_key, 0},
    {"TERMINAL-REPLY", w_terminal_reply, 0},
    {"RAW-KEYS", w_raw_keys, 0},
    {"STATUS-UPDATE", w_status_update, 0},
    {"CURSOR-ON", w_cursor_on, 0},
    {"CURSOR-OFF", w_cursor_off, 0},
    {"CURSOR-TICK", w_cursor_tick, 0},
    {"COLS", w_cols, 0},
    {"ROWS", w_rows, 0},
    {"SERIAL-ON", w_serial_on, 0},
    {"SERIAL-OFF", w_serial_off, 0},
    {"REDRAW", w_redraw, 0},
    {"DISPLAY", w_display, 0},
    {"RGB", w_rgb, 0},
    {"COLOR", w_color, 0},
    {"COLOR@", w_color_fetch, 0},
    {"PLOT", w_plot, 0},
    {"PIXEL", w_pixel, 0},
    {"PIXEL@", w_pixel_fetch, 0},
    {"LINE", w_line, 0},
    {"RECT", w_rect, 0},
    {"FILL-RECT", w_fill_rect, 0},
    {"CIRCLE", w_circle, 0},
    {"FILL-CIRCLE", w_fill_circle, 0},
    {"ELLIPSE", w_ellipse, 0},
    {"FILL-ELLIPSE", w_fill_ellipse, 0},
    {"TRIANGLE", w_triangle, 0},
    {"FILL-TRIANGLE", w_fill_triangle, 0},
    {"BLIT", w_blit, 0},
    {"FILL-SCREEN", w_fill_screen, 0},
    {"GTEXT", w_gtext, 0},
    {"GTEXT-BG", w_gtext_bg, 0},
    {"SCREEN-WIDTH", w_screen_width, 0},
    {"SCREEN-HEIGHT", w_screen_height, 0},
    {"CHAR-SIZE", w_char_size, 0},
    {"TONE", w_tone, 0},
    {"SOUND", w_sound, 0},
    {"QUIET", w_quiet, 0},
    {"BEEP", w_beep, 0},
    {"VOLUME", w_volume, 0},
    {"VOLUME@", w_volume_fetch, 0},
    {"PLAY", w_play, 0},
    {"PLAYING?", w_playing, 0},
    {"BATTERY", w_battery, 0},
    {"CHARGING?", w_charging, 0},
    {"BACKLIGHT", w_backlight, 0},
    {"BACKLIGHT@", w_backlight_fetch, 0},
    {"KBD-BACKLIGHT", w_kbd_backlight, 0},
    {"KBD-BACKLIGHT@", w_kbd_backlight_fetch, 0},
    {"POWER-OFF", w_power_off, 0},
    {"BIOS-VERSION", w_bios, 0},
    {"KEY-DOWN?", w_key_down, 0},
    {"INKEY", w_inkey, 0},
    {"PIN-INPUT", w_pin_input, 0},
    {"PIN-OUTPUT", w_pin_output, 0},
    {"PIN-PULLUP", w_pin_pullup, 0},
    {"PIN-PULLDOWN", w_pin_pulldown, 0},
    {"PIN!", w_pin_store, 0},
    {"PIN@", w_pin_fetch, 0},
    {"ADC@", w_adc_fetch, 0},
    {"LED", w_led, 0},
    {"PSRAM-SIZE", w_psram_size, 0},
    {".PSRAM", w_dot_psram, 0},
    {"PSRAM@", w_psram_fetch, 0},
    {"PSRAM!", w_psram_store, 0},
    {"PSRAMC@", w_psram_cfetch, 0},
    {"PSRAMC!", w_psram_cstore, 0},
    {">PSRAM", w_to_psram, 0},
    {"PSRAM>", w_psram_from, 0},
    {"RANDOM", w_random, 0},
    {"RND", w_rnd, 0},
    {"SEED", w_seed, 0},
    {"FRANDOM", w_frandom, 0},
    {"REBOOT", w_reboot, 0},
    {"BOOTSEL", w_bootsel, 0},
    {".VERSION", w_dot_version, 0},
    {"VERSION$", w_version_str, 0},
    {"FIRMWARE$", w_firmware_str, 0},
    {".FREE", w_dot_free, 0},
    {".TIME", w_dot_time, 0},
    {".UTC", w_dot_utc, 0},
    {"BLACK", c_black, 0},
    {"WHITE", c_white, 0},
    {"RED", c_red, 0},
    {"GREEN", c_green, 0},
    {"BLUE", c_blue, 0},
    {"YELLOW", c_yellow, 0},
    {"CYAN", c_cyan, 0},
    {"MAGENTA", c_magenta, 0},
    {"GRAY", c_gray, 0},
    {"DARK-GRAY", c_dgray, 0},
    {"LIGHT-GRAY", c_lgray, 0},
    {"ORANGE", c_orange, 0},
    {"BROWN", c_brown, 0},
    {"PINK", c_pink, 0},
    {"PURPLE", c_purple, 0},
    {"NAVY", c_navy, 0},
    {"TEAL", c_teal, 0},
    {"OLIVE", c_olive, 0},
    {"MAROON", c_maroon, 0},
    {"DARK-GREEN", c_dgreen, 0},
    {0, 0, 0}};

void sys_seed_random(uint32_t s) { rng_state = s | 1u; }
