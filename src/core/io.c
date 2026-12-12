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
#include "hw.h"

bool serial_echo = true;
bool remote_console = false; /* a telnet client shares the console */
bool io_running = true;
bool io_raw_keys = false; /* RAW-KEYS: Ctrl-C is a key, not a break */
bool serial_raw = false;  /* TERMINAL-MODE: bytes go to the serial ports unchanged */
bool port_mode = false;   /* CONSOLE-PORT is open: the serial links carry a program's bytes */

#define KQ_SIZE 256
static int kq[KQ_SIZE];
static volatile unsigned kq_head, kq_tail;

/* Bytes from the serial ports, the USB port and telnet become keys only
 * while the key queue has room; the rest wait here, so text pasted into a
 * PicoCalc that is busy (running a line that draws, waits or loads) is
 * read afterwards instead of being lost.  Sources that can hold back (the
 * USB port, telnet, the host's terminal) send no more than io_serial_room()
 * allows. */
#define SQ_SIZE 1024
static uint8_t sq[SQ_SIZE];
static unsigned sq_head, sq_tail;

/* ---------------- output ---------------- */
void forth_emit(int c) {
    c &= 0xFF;
    if (con_ready()) con_putc(c);
    if ((serial_echo || remote_console) && !port_mode) hal_serial_putc(c);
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
        if ((serial_echo || remote_console) && !port_mode) hal_serial_putc(c);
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

/* SCREEN-OFF: the backlight goes off after some minutes without a key, and
 * the next key (which is otherwise ignored) lights it again */
static uint32_t idle_limit_s; /* 0: never */
static uint64_t last_active;
static int dark_level = -1; /* the light to give back while the screen is dark */
static bool wake;

void io_screen_off(int minutes) {
    idle_limit_s = minutes > 0 ? (uint32_t)minutes * 60u : 0;
    io_screen_awake();
}

void io_screen_awake(void) {
    last_active = hal_us();
    if (dark_level >= 0) wake = true;
}

static void screen_tick(void) {
    if (wake) {
        wake = false;
        if (dark_level >= 0) hal_backlight(dark_level);
        dark_level = -1;
    } else if (idle_limit_s && dark_level < 0 && hal_us() - last_active > (uint64_t)idle_limit_s * 1000000u) {
        int level = hal_backlight(-1);
        if (level > 0) {
            dark_level = level;
            hal_backlight(0);
        } else
            last_active = hal_us(); /* no light to put out: look again later */
    }
}

void io_key_push(int code) {
    int base = code & 0xFF;
    last_active = hal_us();
    if (dark_level >= 0) { /* this key only wakes the screen */
        wake = true;
        return;
    }
    if (base == K_BREAK) {
        vm.break_flag = 1;
        return;
    }
    if (base == 3 && !waiting_for_key && !io_raw_keys) {
        vm.break_flag = 1;
        return;
    }
    unsigned next = (kq_head + 1) % KQ_SIZE;
    if (next == kq_tail) return; /* full: drop */
    kq[kq_head] = code;
    kq_head = next;
}

/* free places in the key queue */
static unsigned kq_free(void) { return (kq_tail + KQ_SIZE - kq_head - 1) % KQ_SIZE; }

bool io_key_avail(void) { return kq_head != kq_tail; }

int io_key_get(void) {
    if (kq_head == kq_tail) return -1;
    int c = kq[kq_tail];
    kq_tail = (kq_tail + 1) % KQ_SIZE;
    return c;
}

void io_flush_input(void) {
    kq_tail = kq_head;
    sq_tail = sq_head;
}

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

/* one byte from a terminal, decoded into keys */
static void serial_decode(int b) {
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

/* Each byte makes at most one key; one place is kept back for the lone
 * Escape that io_tick may add. */
#define SQ_KEEP 2

/* ---------------- the console port: CONSOLE-PORT ---------------- */
/* While it is open, the bytes that come over the console's serial links
 * (the USB-C port, the Pico's USB port, telnet, a Bluetooth terminal) go to
 * the port byte for byte instead of becoming keys, and what the console
 * prints stays on the screen, so the links carry only what a program
 * writes to the port: a file transfer, say.  Brk on the PicoCalc's own
 * keyboard still stops the program. */
#define PQ_SIZE 4096
static uint8_t pq[PQ_SIZE];
static volatile unsigned pq_head, pq_tail;
static uint32_t port_timeout_ms;
static cell port_fid;

static unsigned pq_count(void) { return (pq_head + PQ_SIZE - pq_tail) % PQ_SIZE; }

static int port_read(void *h, void *buf, uint32_t n, uint32_t *got) {
    uint8_t *p = (uint8_t *)buf;
    *got = 0;
    hal_serial_flush();
    uint64_t start = hal_us();
    while (!pq_count()) {
        hal_poll();
        if (vm.break_flag) return ERR_INTERRUPT;
        if (port_timeout_ms && hal_us() - start >= (uint64_t)port_timeout_ms * 1000u) return ERR_HW_TIMEOUT;
        hal_port_wait();
    }
    uint32_t k = 0;
    while (k < n && pq_count()) {
        p[k++] = pq[pq_tail];
        pq_tail = (pq_tail + 1) % PQ_SIZE;
    }
    *got = k;
    return 0;
}
static int port_write(void *h, const void *buf, uint32_t n) {
    hal_serial_raw((const uint8_t *)buf, (int)n);
    return vm.break_flag ? ERR_INTERRUPT : 0;
}
static int port_flush(void *h) {
    hal_serial_flush();
    return 0;
}
static int port_close(void *h) {
    hal_serial_flush();
    port_mode = false;
    hal_port_mode(false);
    pq_head = pq_tail = 0;
    port_fid = 0;
    return 0;
}
static int port_timeout(void *h, uint32_t ms) {
    port_timeout_ms = ms;
    return 0;
}
static int port_available(void *h) {
    hal_poll();
    return (int)pq_count();
}
static const stream_ops_t port_ops = {port_read, port_write, port_flush, port_close, port_timeout, port_available};

/* the file id; bytes already waiting to become keys go to the port first */
int io_port_open(cell *fid) {
    if (port_mode) {
        *fid = port_fid;
        return 0;
    }
    int r = file_open_stream(&port_ops, NULL, fid);
    if (r) return r;
    pq_head = pq_tail = 0;
    while (sq_tail != sq_head) {
        pq[pq_head++] = sq[sq_tail];
        sq_tail = (sq_tail + 1) % SQ_SIZE;
    }
    port_timeout_ms = 0;
    port_fid = *fid;
    forth_flush();
    hal_serial_flush();
    port_mode = true;
    hal_port_mode(true);
    return 0;
}

int io_serial_room(void) {
    if (port_mode) return (int)(PQ_SIZE - 1 - pq_count());
    return (int)((sq_tail + SQ_SIZE - sq_head - 1) % SQ_SIZE);
}

void io_serial_rx(int b) {
    b &= 0xFF;
    if (port_mode) {   /* a byte for CONSOLE-PORT, as it came */
        unsigned next = (pq_head + 1) % PQ_SIZE;
        if (next != pq_tail) {
            pq[pq_head] = (uint8_t)b;
            pq_head = next;
        }
        return;
    }
    if (sq_head == sq_tail && kq_free() >= SQ_KEEP) {
        serial_decode(b);
        return;
    }
    /* waiting behind other input: a Ctrl+C still stops a running program at once */
    if (b == 3 && dark_level < 0 && !waiting_for_key && !io_raw_keys) {
        last_active = hal_us();
        vm.break_flag = 1;
        return;
    }
    unsigned next = (sq_head + 1) % SQ_SIZE;
    if (next == sq_tail) return; /* full: drop */
    sq[sq_head] = (uint8_t)b;
    sq_head = next;
}

/* the waiting bytes, as far as the key queue takes them */
static void serial_pump(void) {
    while (sq_tail != sq_head && kq_free() >= SQ_KEEP) {
        int b = sq[sq_tail];
        sq_tail = (sq_tail + 1) % SQ_SIZE;
        serial_decode(b);
    }
}

void io_tick(void) {
    serial_pump();
    if (idle_limit_s || dark_level >= 0) screen_tick();
    /* while bytes still wait, what follows an Escape is not known yet */
    if (sq_tail != sq_head) return;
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
        cell e = 0;
        if (forth_idle_wanted()) {
            waiting_for_key = false; /* a job running now is a program: Ctrl-C stops it */
            e = forth_idle();
            waiting_for_key = true;
        }
        if (e || vm.break_flag) {
            waiting_for_key = false;
            con_cursor_show(false);
            vm.break_flag = 0;
            forth_throw(e ? e : ERR_INTERRUPT);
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
    sq_head = sq_tail = 0;
    esc_state = 0;
}
