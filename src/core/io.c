/*
 * CalcForth portable character I/O: output fan-out to the LCD console
 * and the serial mirror, the input key queue, and the ANSI escape
 * sequence decoder used for serial terminals.
 *
 * SPDX-License-Identifier: MIT
 */
#include "forth.h"
#include "hal.h"
#include "console.h"

bool serial_echo = true;
bool remote_console = false; /* a telnet client shares the console */
bool io_running = true;

#define KQ_SIZE 256
static int kq[KQ_SIZE];
static volatile unsigned kq_head, kq_tail;

/* ---------------- output ---------------- */
void forth_emit(int c) {
    c &= 0xFF;
    if (con_ready()) con_putc(c);
    if (serial_echo || remote_console) hal_serial_putc(c);
    if (c == '\n' || c == '\r')
        vm.out_col = 0;
    else if (c == 8) {
        if (vm.out_col > 0) vm.out_col--;
    } else if (c >= ' ')
        vm.out_col++;
}

void forth_type(const char *s, cell n) {
    if (n <= 0) return;
    if (con_ready()) con_write(s, (int)n);
    for (cell i = 0; i < n; i++) {
        int c = (unsigned char)s[i];
        if (serial_echo || remote_console) hal_serial_putc(c);
        if (c == '\n' || c == '\r')
            vm.out_col = 0;
        else if (c == 8) {
            if (vm.out_col > 0) vm.out_col--;
        } else if (c >= ' ')
            vm.out_col++;
    }
}

void forth_cr(void) { forth_emit('\n'); }
void forth_puts(const char *s) { forth_type(s, (cell)strlen(s)); }
void forth_space(void) { forth_emit(' '); }
void forth_spaces(cell n) {
    while (n-- > 0) forth_emit(' ');
}
void forth_flush(void) {
    if (con_ready()) con_flush();
    hal_serial_flush();
}

/* ---------------- input queue ---------------- */
static bool waiting_for_key;

/* true while KEY waits at the prompt: a safe moment to redraw the status line */
bool io_idle(void) { return waiting_for_key; }

void io_key_push(int code) {
    int base = code & 0xFF;
    if (base == K_BREAK) {
        vm.break_flag = 1;
        return;
    }
    if (base == 3 && !waiting_for_key) {
        vm.break_flag = 1;
        return;
    }
    unsigned next = (kq_head + 1) % KQ_SIZE;
    if (next == kq_tail) return; /* full: drop */
    kq[kq_head] = code;
    kq_head = next;
}

bool io_key_avail(void) { return kq_head != kq_tail; }

int io_key_get(void) {
    if (kq_head == kq_tail) return -1;
    int c = kq[kq_tail];
    kq_tail = (kq_tail + 1) % KQ_SIZE;
    return c;
}

void io_flush_input(void) { kq_tail = kq_head; }

/* ---------------- ANSI decoder ---------------- */
static int esc_state;
static int esc_par[4], esc_np;
static uint64_t esc_time;
static bool last_cr;
static int utf_need;      /* UTF-8 continuation bytes still to come */
static unsigned utf_code; /* the character they build */

static void esc_finish_csi(int final) {
    int p0 = esc_np > 0 ? esc_par[0] : 0;
    int mods = 0;
    if (esc_np > 1 && esc_par[1] > 1) {
        int m = esc_par[1] - 1;
        if (m & 1) mods |= KMOD_SHIFT;
        if (m & 2) mods |= KMOD_ALT;
        if (m & 4) mods |= KMOD_CTRL;
    }
    int k = 0;
    switch (final) {
    case 'A': k = K_UP; break;
    case 'B': k = K_DOWN; break;
    case 'C': k = K_RIGHT; break;
    case 'D': k = K_LEFT; break;
    case 'H': k = K_HOME; break;
    case 'F': k = K_END; break;
    case 'Z': k = K_TAB; mods |= KMOD_SHIFT; break;
    case '~':
        switch (p0) {
        case 1: case 7: k = K_HOME; break;
        case 2: k = K_INSERT; break;
        case 3: k = K_DELETE; break;
        case 4: case 8: k = K_END; break;
        case 5: k = K_PGUP; break;
        case 6: k = K_PGDN; break;
        case 11: k = K_F1; break;
        case 12: k = K_F2; break;
        case 13: k = K_F3; break;
        case 14: k = K_F4; break;
        case 15: k = K_F5; break;
        case 17: k = K_F6; break;
        case 18: k = K_F7; break;
        case 19: k = K_F8; break;
        case 20: k = K_F9; break;
        case 21: k = K_F10; break;
        case 23: k = K_F11; break;
        case 24: k = K_F12; break;
        }
        break;
    case 'P': k = K_F1; break;
    case 'Q': k = K_F2; break;
    case 'R': k = K_F3; break;
    case 'S': k = K_F4; break;
    }
    if (k) io_key_push(k | mods);
}

void io_serial_rx(int b) {
    b &= 0xFF;
    switch (esc_state) {
    case 0:
        /* Terminals send UTF-8: characters U+00A0-U+00FF become the console's
         * Latin-1 characters.  Bytes that cannot be UTF-8 (0xC0, 0xC1, 0xF5-0xFF,
         * stray continuation bytes) and NULs are line noise, such as a floating
         * serial input picks up, and are dropped. */
        if (utf_need) {
            if ((b & 0xC0) == 0x80) {
                utf_code = utf_code << 6 | (unsigned)(b & 0x3F);
                if (--utf_need == 0 && utf_code >= 0xA0 && utf_code <= 0xFF) io_key_push((int)utf_code);
                return;
            }
            utf_need = 0; /* a broken sequence: drop it and take this byte afresh */
        }
        if (b >= 0x80) {
            if (b >= 0xC2 && b <= 0xDF) {
                utf_need = 1;
                utf_code = b & 0x1F;
            } else if (b >= 0xE0 && b <= 0xEF) {
                utf_need = 2;
                utf_code = b & 0x0F;
            } else if (b >= 0xF0 && b <= 0xF4) {
                utf_need = 3;
                utf_code = b & 0x07;
            }
            return;
        }
        if (b == 0) return;
        if (b == 27) {
            esc_state = 1;
            esc_time = hal_us();
            return;
        }
        if (b == '\n') {
            if (last_cr) {
                last_cr = false;
                return;
            }
            io_key_push(K_ENTER);
            return;
        }
        last_cr = (b == '\r');
        if (b == '\r')
            io_key_push(K_ENTER);
        else if (b == 127)
            io_key_push(K_BS);
        else
            io_key_push(b);
        return;
    case 1:
        if (b == '[') {
            esc_state = 2;
            esc_np = 0;
            esc_par[0] = esc_par[1] = 0;
            return;
        }
        if (b == 'O') {
            esc_state = 3;
            return;
        }
        esc_state = 0;
        if (b == 27) {
            io_key_push(K_ESC);
            esc_state = 1;
            esc_time = hal_us();
            return;
        }
        /* ESC followed by a key = Alt+key */
        io_key_push(b | KMOD_ALT);
        return;
    case 2:
        if (b >= '0' && b <= '9') {
            if (esc_np == 0) esc_np = 1;
            esc_par[esc_np - 1] = esc_par[esc_np - 1] * 10 + (b - '0');
            return;
        }
        if (b == ';') {
            if (esc_np == 0) esc_np = 1;
            if (esc_np < 4) esc_par[esc_np++] = 0;
            return;
        }
        if (b >= 0x40 && b <= 0x7E) {
            esc_state = 0;
            esc_finish_csi(b);
            return;
        }
        return; /* ignore intermediates */
    case 3:
        esc_state = 0;
        esc_np = 0;
        esc_finish_csi(b);
        return;
    }
}

void io_tick(void) {
    if (esc_state == 1 && hal_us() - esc_time > 40000) {
        esc_state = 0;
        io_key_push(K_ESC);
    } else if (esc_state > 1 && hal_us() - esc_time > 200000) {
        esc_state = 0;
    }
}

/* ---------------- KEY ---------------- */
int forth_key_raw(void) {
    int c;
    forth_flush();
    waiting_for_key = true;
    con_cursor_show(true);
    while ((c = io_key_get()) < 0) {
        hal_poll();
        con_cursor_tick();
        hal_idle();
        if (vm.break_flag) {
            waiting_for_key = false;
            con_cursor_show(false);
            vm.break_flag = 0;
            forth_throw(ERR_INTERRUPT);
        }
    }
    con_cursor_show(false);
    waiting_for_key = false;
    return c;
}

int forth_key(void) {
    for (;;) {
        int c = forth_key_raw();
        /* KEY delivers characters and special-key codes; modifiers are
         * only reported by EKEY */
        return c & 0xFF;
    }
}

bool forth_key_avail(void) {
    hal_poll();
    return io_key_avail();
}

void io_init(void) {
    kq_head = kq_tail = 0;
    esc_state = 0;
}
