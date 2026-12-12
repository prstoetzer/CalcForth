/*
 * Words for the PicoCalc's pins and peripherals beyond the screen,
 * keyboard, sound and files: UARTs as file ids, I2C, SPI, PWM, counting
 * edges and timing pulses, and the rest of hw.h.
 *
 * SPDX-License-Identifier: MIT
 */
#include <stdio.h>
#include <string.h>
#include "forth.h"
#include "hal.h"
#include "hw.h"
#include "clock.h"

static void leave_msg(cell ior, const char *msg) { forth_ior_msg(ior, msg); }

static void fail(int code) {
    if (hw_why) forth_throw_msg(code, hw_why);
    forth_throw(code);
}

void hw_pin_check(long pin) {
    static char msg[80];
    if (pin < 0 || pin > 29) forth_throw_msg(ERR_RANGE, "pins are 0 to 29");
    const char *use = hw_pin_user((int)pin), *t = hw_pin_taken((int)pin);
    if (use) {
        snprintf(msg, sizeof msg, "GP%ld is used by %s", pin, use);
        forth_throw_msg(ERR_HW_PINS, msg);
    }
    if (t) {
        snprintf(msg, sizeof msg, "GP%ld is in use by %s", pin, t);
        forth_throw_msg(ERR_HW_BUSY, msg);
    }
}

static int pin_arg(cell pin) {
    if (pin < 0 || pin > 29) forth_throw_msg(ERR_RANGE, "pins are 0 to 29");
    return (int)pin;
}

/* ---------------------------------------------------------------- UARTs */
/* A UART is a file id, as a network connection is: READ-FILE, READ-LINE,
 * WRITE-FILE, WRITE-LINE and CLOSE-FILE work on it. */
typedef struct {
    int u;               /* the HAL's handle */
    uint32_t timeout_ms; /* how long a read waits for its first byte; 0 = for ever */
} ustream_t;

static ustream_t ustreams[HW_UARTS];

static int u_read(void *h, void *buf, uint32_t n, uint32_t *got) {
    ustream_t *s = (ustream_t *)h;
    uint8_t *p = (uint8_t *)buf;
    *got = 0;
    uint64_t start = hal_us();
    while (hw_uart_avail(s->u) == 0) {
        hal_poll();
        /* leave break_flag set, so a loop that ignores the ior still stops */
        if (vm.break_flag) return ERR_INTERRUPT;
        if (s->timeout_ms && hal_us() - start >= (uint64_t)s->timeout_ms * 1000u) return ERR_HW_TIMEOUT;
        hw_idle();
    }
    uint32_t k = 0;
    int c;
    while (k < n && (c = hw_uart_getc(s->u)) >= 0) p[k++] = (uint8_t)c;
    *got = k;
    return 0;
}

static int u_write(void *h, const void *buf, uint32_t n) {
    ustream_t *s = (ustream_t *)h;
    const uint8_t *p = (const uint8_t *)buf;
    for (uint32_t i = 0; i < n; i++) {
        while (!hw_uart_room(s->u)) {
            hal_poll();
            if (vm.break_flag) return ERR_INTERRUPT;
            hw_idle();
        }
        hw_uart_putc(s->u, p[i]);
    }
    return 0;
}

static int u_flush(void *h) {
    ustream_t *s = (ustream_t *)h;
    while (hw_uart_sending(s->u)) {
        hal_poll();
        if (vm.break_flag) return ERR_INTERRUPT;
        hw_idle();
    }
    return 0;
}

static int u_close(void *h) {
    ustream_t *s = (ustream_t *)h;
    u_flush(h);
    hw_uart_close(s->u);
    s->u = -1;
    return 0;
}

static int u_timeout(void *h, uint32_t ms) {
    ((ustream_t *)h)->timeout_ms = ms;
    return 0;
}
static int u_available(void *h) { return hw_uart_avail(((ustream_t *)h)->u); }

static const stream_ops_t uart_ops = {u_read, u_write, u_flush, u_close, u_timeout, u_available};

static ustream_t *ustream_of(cell fid) {
    ustream_t *s = (ustream_t *)file_stream(fid, &uart_ops);
    if (!s) forth_throw_msg(ERR_ARG_TYPE, "not a UART's file id");
    return s;
}

static void w_uart_open(void) { /* ( baud tx rx -- fileid ior ) */
    cell rx = pop(), tx = pop(), baud = pop();
    hw_why = NULL;
    if (baud < 50 || baud > 4000000) {
        push(0);
        push(ERR_RANGE);
        leave_msg(ERR_RANGE, "the speed is 50 to 4000000 baud");
        return;
    }
    int u = -1;
    int r = hw_uart_open((int)tx, (int)rx, (uint32_t)baud, &u);
    if (r) {
        if (hw_why) leave_msg(r, hw_why);
        push(0);
        push(r);
        return;
    }
    ustream_t *s = &ustreams[u];
    s->u = u;
    s->timeout_ms = 0;
    cell fid = 0;
    r = file_open_stream(&uart_ops, s, &fid);
    if (r) hw_uart_close(u);
    push(r ? 0 : fid);
    push(r);
}

static void w_uart_baud(void) { /* ( baud fileid -- ) */
    ustream_t *s = ustream_of(pop());
    cell baud = pop();
    if (baud < 50 || baud > 4000000) forth_throw_msg(ERR_RANGE, "the speed is 50 to 4000000 baud");
    hw_uart_baud(s->u, (uint32_t)baud);
}
static void w_uart_baud_fetch(void) { /* ( fileid -- baud ) */
    ustream_t *s = ustream_of(pop());
    push((cell)hw_uart_baud(s->u, 0));
}
static void w_uart_format(void) { /* ( bits parity stops fileid -- ) */
    ustream_t *s = ustream_of(pop());
    cell stops = pop(), parity = pop(), bits = pop();
    if (bits < 5 || bits > 8 || parity < 0 || parity > 2 || stops < 1 || stops > 2)
        forth_throw_msg(ERR_RANGE, "5 to 8 bits, parity 0 none 1 odd 2 even, 1 or 2 stop bits");
    hw_why = NULL;
    int r = hw_uart_format(s->u, (int)bits, (int)parity, (int)stops);
    if (r) fail(r);
}
static void w_uart_timeout(void) { /* ( ms fileid -- ) */
    ustream_t *s = ustream_of(pop());
    cell ms = pop();
    s->timeout_ms = ms < 0 ? 0 : (uint32_t)ms;
}
static void w_uart_available(void) { /* ( fileid -- u ) */
    cell fid = pop();
    ustream_t *s = ustream_of(fid);
    push(hw_uart_avail(s->u) + file_stream_buffered(fid));
}
static void w_uart_key(void) { /* ( fileid -- char ) */
    cell fid = pop();
    ustream_of(fid);
    uint8_t c;
    cell got = 0;
    int r = file_read(fid, &c, 1, &got);
    if (r) forth_throw(r);
    if (got != 1) forth_throw(ERR_HW_TIMEOUT);
    push(c);
}
static void w_uart_emit(void) { /* ( char fileid -- ) */
    ustream_t *s = ustream_of(pop());
    uint8_t c = (uint8_t)pop();
    int r = u_write(s, &c, 1);
    if (r) forth_throw(r);
}
static void w_uart_clear(void) { /* ( fileid -- ) */
    cell fid = pop();
    ustream_t *s = ustream_of(fid);
    hw_uart_clear(s->u);
    file_stream_discard(fid);
}

/* ---------------------------------------------------------------- I2C */
static void need_i2c(void) {
    if (!hw_i2c_is_open()) forth_throw_msg(ERR_UNSUPPORTED, "open the bus first with I2C-OPEN");
}
static int i2c_addr(cell a) {
    if (a < 0 || a > 127) forth_throw_msg(ERR_RANGE, "I2C addresses are 0 to 127");
    return (int)a;
}

static void w_i2c_open(void) { /* ( khz sda scl -- ) */
    cell scl = pop(), sda = pop(), khz = pop();
    if (khz < 1 || khz > 1000) forth_throw_msg(ERR_RANGE, "the I2C speed is 1 to 1000 kHz");
    hw_why = NULL;
    int r = hw_i2c_open((int)sda, (int)scl, (uint32_t)khz);
    if (r) fail(r);
}
static void w_i2c_close(void) { hw_i2c_close(); }
static void w_i2c_write(void) { /* ( c-addr u addr -- ior ) */
    int a = i2c_addr(pop());
    cell n = pop();
    const uint8_t *p = (const uint8_t *)pop();
    need_i2c();
    push(n > 0 ? hw_i2c_write(a, p, (int)n, false) : 0);
}
static void w_i2c_read(void) { /* ( c-addr u addr -- ior ) */
    int a = i2c_addr(pop());
    cell n = pop();
    uint8_t *p = (uint8_t *)pop();
    need_i2c();
    push(n > 0 ? hw_i2c_read(a, p, (int)n) : 0);
}
static void w_i2c_exchange(void) { /* ( c-addr1 u1 c-addr2 u2 addr -- ior ) */
    int a = i2c_addr(pop());
    cell n2 = pop();
    uint8_t *p2 = (uint8_t *)pop();
    cell n1 = pop();
    const uint8_t *p1 = (const uint8_t *)pop();
    need_i2c();
    int r = 0;
    if (n1 > 0) r = hw_i2c_write(a, p1, (int)n1, n2 > 0);
    if (!r && n2 > 0) r = hw_i2c_read(a, p2, (int)n2);
    push(r);
}
static void w_i2c_reg_fetch(void) { /* ( reg addr -- byte ) */
    int a = i2c_addr(pop());
    uint8_t reg = (uint8_t)pop(), v = 0;
    need_i2c();
    int r = hw_i2c_write(a, &reg, 1, true);
    if (!r) r = hw_i2c_read(a, &v, 1);
    if (r) forth_throw(r);
    push(v);
}
static void w_i2c_reg_store(void) { /* ( byte reg addr -- ) */
    int a = i2c_addr(pop());
    uint8_t b[2];
    b[0] = (uint8_t)pop();
    b[1] = (uint8_t)pop();
    need_i2c();
    int r = hw_i2c_write(a, b, 2, false);
    if (r) forth_throw(r);
}
static bool i2c_probe(int a) {
    uint8_t c;
    return hw_i2c_read(a, &c, 1) == 0;
}
static void w_i2c_q(void) { /* ( addr -- flag ) */
    int a = i2c_addr(pop());
    need_i2c();
    push(FLAG(i2c_probe(a)));
}
static void w_i2c_scan(void) { /* ( -- ) addresses that answer */
    need_i2c();
    char buf[8];
    int found = 0;
    for (int a = 0x08; a < 0x78; a++) {
        if (i2c_probe(a)) {
            snprintf(buf, sizeof buf, "$%02X ", a);
            forth_puts(buf);
            found++;
        }
        if (vm.break_flag) break;
    }
    if (!found) forth_puts("no device answered");
    forth_cr();
}

/* ---------------------------------------------------------------- SPI */
static void need_spi(void) {
    if (!hw_spi_is_open()) forth_throw_msg(ERR_UNSUPPORTED, "open it first with SPI-OPEN");
}
static void w_spi_open(void) { /* ( hz mode sck mosi miso -- ) */
    cell miso = pop(), mosi = pop(), sck = pop(), mode = pop(), hz = pop();
    if (mode < 0 || mode > 3) forth_throw_msg(ERR_RANGE, "SPI modes are 0 to 3");
    if (hz < 1 || hz > 10000000) forth_throw_msg(ERR_RANGE, "the SPI speed is 1 Hz to 10 MHz");
    hw_why = NULL;
    int r = hw_spi_open((int)sck, (int)mosi, (int)miso, (uint32_t)hz, (int)mode);
    if (r) fail(r);
}
static void w_spi_close(void) { hw_spi_close(); }
static void w_spi_xfer(void) { /* ( c-addr u -- ) in place */
    cell n = pop();
    uint8_t *p = (uint8_t *)pop();
    need_spi();
    if (n > 0) hw_spi_xfer(p, p, (int)n, 0xFF);
}
static void w_spi_write(void) { /* ( c-addr u -- ) */
    cell n = pop();
    const uint8_t *p = (const uint8_t *)pop();
    need_spi();
    if (n > 0) hw_spi_xfer(p, NULL, (int)n, 0xFF);
}
static void w_spi_read(void) { /* ( c-addr u -- ) */
    cell n = pop();
    uint8_t *p = (uint8_t *)pop();
    need_spi();
    if (n > 0) hw_spi_xfer(NULL, p, (int)n, 0xFF);
}
static void w_spi_byte(void) { /* ( b -- b' ) */
    uint8_t b = (uint8_t)pop();
    need_spi();
    hw_spi_xfer(&b, &b, 1, 0xFF);
    push(b);
}

/* ---------------------------------------------------------------- PWM */
/* Each slice of the PWM block has one frequency and two channels, A for
 * the even pin and B for the odd one; GP16-GP29 use the slices again. */
static struct {
    uint32_t div16, top;
} pslice[8];
static uint32_t pduty[16];   /* each channel's duty, out of 65536 */
static uint32_t pus[16];     /* or its high time in us (PWM-US), 0 if not */
static bool pon[30];

static int slice_of(int pin) { return (pin >> 1) & 7; }
static int chan_of(int pin) { return slice_of(pin) * 2 + (pin & 1); }

/* the divider and top that come nearest hz with the finest steps */
static int pwm_plan(uint32_t hz, uint32_t *div16, uint32_t *top) {
    uint64_t ticks16 = (uint64_t)hw_pwm_clock() * 16u / hz; /* div16 * (top + 1) */
    uint64_t d = (ticks16 + 65535u) / 65536u;
    if (d < 16) d = 16;
    if (d > 4095) return ERR_RANGE;
    uint64_t t = (ticks16 + d / 2) / d;
    if (t < 2) return ERR_RANGE;
    if (t > 65536) t = 65536;
    *div16 = (uint32_t)d;
    *top = (uint32_t)t - 1;
    return 0;
}

static uint32_t chan_level(int ch, int s) {
    uint64_t period = (uint64_t)pslice[s].top + 1;
    if (pus[ch]) { /* high time in us, at clock / divider */
        uint64_t lv = (uint64_t)pus[ch] * hw_pwm_clock() * 16u / ((uint64_t)pslice[s].div16 * 1000000u);
        return (uint32_t)(lv > period ? period : lv);
    }
    return (uint32_t)((period * pduty[ch] + 32768u) >> 16);
}

/* (re)apply a slice to every pin that uses it */
static void pwm_apply(int s) {
    for (int p = 0; p < 30; p++)
        if (pon[p] && slice_of(p) == s) {
            int r = hw_pwm_set(p, pslice[s].div16, pslice[s].top, chan_level(chan_of(p), s));
            if (r) fail(r);
        }
}

static void pwm_check(int pin) {
    const char *use = hw_pin_user(pin);
    if (use) {
        static char msg[80];
        snprintf(msg, sizeof msg, "GP%d is used by %s", pin, use);
        forth_throw_msg(ERR_HW_PINS, msg);
    }
    const char *t = hw_pin_taken(pin);
    if (t && !pon[pin]) {
        static char msg[80];
        snprintf(msg, sizeof msg, "GP%d is in use by %s", pin, t);
        forth_throw_msg(ERR_HW_BUSY, msg);
    }
}

/* start a pin at a frequency if it is not running yet */
static void pwm_start(int pin, uint32_t hz) {
    int s = slice_of(pin);
    bool slice_running = false;
    for (int p = 0; p < 30; p++)
        if (pon[p] && slice_of(p) == s) slice_running = true;
    if (!slice_running && pwm_plan(hz, &pslice[s].div16, &pslice[s].top)) forth_throw(ERR_RANGE);
    pon[pin] = true;
}

static void w_pwm_freq(void) { /* ( hz pin -- ) */
    int pin = pin_arg(pop());
    cell hz = pop();
    pwm_check(pin);
    if (hz < 1) forth_throw_msg(ERR_RANGE, "the frequency must be above 0");
    int s = slice_of(pin);
    uint32_t d, t;
    if (pwm_plan((uint32_t)hz, &d, &t)) forth_throw_msg(ERR_RANGE, "PWM runs from about 8 Hz to half the processor's clock");
    if (!pon[pin]) {
        pduty[chan_of(pin)] = 32768;
        pus[chan_of(pin)] = 0;
    }
    pslice[s].div16 = d;
    pslice[s].top = t;
    pon[pin] = true;
    pwm_apply(s);
}
static void w_pwm_duty(void) { /* ( u pin -- ) out of 65536 */
    int pin = pin_arg(pop());
    cell u = pop();
    pwm_check(pin);
    if (u < 0 || u > 65536) forth_throw_msg(ERR_RANGE, "the duty is 0 to 65536");
    pwm_start(pin, 1000);
    pduty[chan_of(pin)] = (uint32_t)u;
    pus[chan_of(pin)] = 0;
    pwm_apply(slice_of(pin));
}
static void w_pwm_us(void) { /* ( us pin -- ) high time */
    int pin = pin_arg(pop());
    cell us = pop();
    pwm_check(pin);
    if (us < 0) forth_throw(ERR_RANGE);
    pwm_start(pin, 50);
    pus[chan_of(pin)] = (uint32_t)us;
    if (!us) pduty[chan_of(pin)] = 0;
    pwm_apply(slice_of(pin));
}
static void w_pwm_off(void) { /* ( pin -- ) */
    int pin = pin_arg(pop());
    if (!pon[pin]) return;
    pon[pin] = false;
    hw_pwm_off(pin);
}
static void w_pwm_fetch(void) { /* ( pin -- hz duty ) */
    int pin = pin_arg(pop());
    if (!pon[pin]) {
        push(0);
        push(0);
        return;
    }
    int s = slice_of(pin);
    uint64_t period = (uint64_t)pslice[s].top + 1;
    uint64_t div_period = (uint64_t)pslice[s].div16 * period;
    push((cell)(((uint64_t)hw_pwm_clock() * 16u + div_period / 2) / div_period));
    push((cell)(((uint64_t)chan_level(chan_of(pin), s) * 65536u + period / 2) / period));
}

/* ---------------------------------------------------------------- pin events */
static void w_pin_edges(void) { /* ( mode pin -- ) */
    int pin = pin_arg(pop());
    cell mode = pop();
    if (mode < 0 || mode > 3) forth_throw_msg(ERR_RANGE, "0 stops, 1 rising, 2 falling, 3 both");
    hw_why = NULL;
    int r = hw_edges(pin, (int)mode);
    if (r) fail(r);
}
static void w_pin_edges_fetch(void) { push((cell)hw_edges_count(pin_arg(pop()))); }
static void w_pulse_in(void) { /* ( flag pin us -- us' | -1 ) */
    cell timeout = pop();
    int pin = pin_arg(pop());
    bool level = pop() != 0;
    if (timeout < 1) timeout = 1;
    if (timeout > 60000000) timeout = 60000000;
    hw_why = NULL;
    int32_t r = hw_pulse(pin, level, (uint32_t)timeout);
    if (r < -1) fail(r);
    push(r);
}

/* .PINS: every pin, what the PicoCalc uses it for and what has it now */
static void w_dot_pins(void) {
    char buf[96];
    for (int p = 0; p < 30; p++) {
        const char *use = hw_pin_user(p), *t = hw_pin_taken(p), *note = hw_pin_note(p);
        snprintf(buf, sizeof buf, "GP%-2d %s%s%s%s%s%s", p, use ? use : "free", note ? " [" : "", note ? note : "",
                 note ? "]" : "", t ? ": now " : "", t ? t : "");
        forth_puts(buf);
        forth_cr();
    }
}

/* ---------------------------------------------------------------- the rest */
static void w_board_id(void) { /* ( -- c-addr u ) */
    static char hex[17];
    uint8_t id[8];
    hw_board_id(id);
    for (int i = 0; i < 8; i++) snprintf(hex + 2 * i, 3, "%02X", id[i]);
    push((cell)hex);
    push(16);
}
static void w_entropy(void) {
    ucell u = hw_entropy();
#if CELL_BITS > 32
    u = u << 32 | hw_entropy();
#endif
    push((cell)u);
}
static void w_watchdog(void) { /* ( ms -- ) */
    cell ms = pop();
    if (ms < 0 || ms > 8000) forth_throw_msg(ERR_RANGE, "the watchdog waits 1 to 8000 ms (0 stops it)");
    int r = hw_watchdog((uint32_t)ms);
    if (r) forth_throw(r);
}
static void w_watchdog_feed(void) { hw_watchdog_feed(); }
static void w_watchdog_q(void) { push(FLAG(hw_watchdog_reset())); }
static void w_psram_off(void) {
    int r = hw_psram_off();
    if (r) forth_throw(r);
}
static void w_lcd_command(void) { /* ( c-addr u cmd -- ) */
    uint8_t cmd = (uint8_t)pop();
    cell n = pop();
    const uint8_t *p = (const uint8_t *)pop();
    if (n < 0 || n > 64) forth_throw_msg(ERR_RANGE, "at most 64 bytes of parameters");
    hw_lcd_command(cmd, p, (int)n);
}
static void w_kbd_reg_fetch(void) { /* ( reg -- n ) */
    cell reg = pop();
    if (reg < 0 || reg > 127) forth_throw(ERR_RANGE);
    push(hw_kbd_reg((int)reg, -1));
}
static void w_kbd_reg_store(void) { /* ( n reg -- ) */
    cell reg = pop(), v = pop();
    if (reg < 0 || reg > 127 || v < 0 || v > 255) forth_throw(ERR_RANGE);
    if (hw_kbd_reg((int)reg, (int)v) < 0) forth_throw_msg(ERR_UNSUPPORTED, "the keyboard controller did not answer");
}

static void w_bios_type(void) { push(hw_bios_type()); } /* ( -- n ) */
static void w_bios_clock(void) { /* ( -- flag ) the system clock from the custom BIOS's */
    int64_t t;
    bool ok = hw_bios_clock(&t);
    if (ok) hal_set_utc_us(t * 1000000);
    push(FLAG(ok));
}
static void w_bios_clock_store(void) { /* ( -- ior ) the custom BIOS's clock from the system clock */
    push(hal_time_valid() ? hw_bios_clock_set(clock_utc()) : -21);
}

static void w_adc_capture(void) { /* ( addr n channel rate -- ior ) */
    cell rate = pop(), ch = pop(), n = pop();
    uintptr_t a = (uintptr_t)pop();
    if (ch < 0 || ch > 4 || n < 1 || rate < 1 || rate > 500000) forth_throw(ERR_RANGE);
    if (a & 1) forth_throw(ERR_ALIGN);
    if (ch < 4) hw_pin_check(26 + (int)ch);
    push(hw_adc_capture((uint16_t *)a, (uint32_t)n, (int)ch, (uint32_t)rate));
}
static void w_usb_drive_on(void) { push(hal_usb_drive(true)); }   /* ( -- ior ) */
static void w_usb_drive_off(void) { hal_usb_drive(false); }       /* ( -- ) */
static void w_usb_drive_q(void) { push(hal_usb_drive_state()); }  /* ( -- n ) */
static void say(const char *s) { forth_type(s, (cell)strlen(s)); }
/* USB-DRIVE ( -- ) the card as a drive on the computer at the Pico's own USB
 * port, until the computer ejects it or a key is pressed here */
static void w_usb_drive(void) {
    int r = hal_usb_drive(true);
    if (r) {
        say(r == -21 ? "Connect the Pico's own USB port to a computer first.\n" : "There is no SD card to share.\n");
        return;
    }
    say("The SD card is a USB drive on the computer: eject it there to end,\n"
        "or press a key here (after the computer has finished writing).\n");
    for (;;) {
        if (hal_usb_drive_state() == 3) {
            hal_usb_drive(false);
            say("Ejected: the card is back.\n");
            return;
        }
        if (forth_key_avail()) {
            forth_key();
            if (hal_usb_drive_state() == 2) {
                say("The computer may still be using it: Y ends anyway ");
                int k = forth_key();
                char e[3] = {(char)(k >= 32 && k < 127 ? k : ' '), '\n', 0};
                say(e);
                if ((k | 32) != 'y') continue;
            }
            hal_usb_drive(false);
            say("The card is back.\n");
            return;
        }
        if (vm.break_flag) { /* Brk: the card back, then stop as ever */
            vm.break_flag = 0;
            hal_usb_drive(false);
            say("The card is back.\n");
            forth_throw(ERR_INTERRUPT);
        }
        forth_flush();
        hal_delay_us(20000);
        hal_poll();
    }
}

const cword_t hw_words[] = {
    {"ADC-CAPTURE", w_adc_capture, 0},
    {"USB-DRIVE-ON", w_usb_drive_on, 0},
    {"USB-DRIVE-OFF", w_usb_drive_off, 0},
    {"USB-DRIVE?", w_usb_drive_q, 0},
    {"USB-DRIVE", w_usb_drive, 0},
    {"BIOS-TYPE", w_bios_type, 0},
    {"BIOS-CLOCK", w_bios_clock, 0},
    {"BIOS-CLOCK!", w_bios_clock_store, 0},
    {"UART-OPEN", w_uart_open, 0},
    {"UART-BAUD", w_uart_baud, 0},
    {"UART-BAUD@", w_uart_baud_fetch, 0},
    {"UART-FORMAT", w_uart_format, 0},
    {"UART-TIMEOUT", w_uart_timeout, 0},
    {"UART-AVAILABLE", w_uart_available, 0},
    {"UART-KEY", w_uart_key, 0},
    {"UART-EMIT", w_uart_emit, 0},
    {"UART-CLEAR", w_uart_clear, 0},
    {"I2C-OPEN", w_i2c_open, 0},
    {"I2C-CLOSE", w_i2c_close, 0},
    {"I2C-WRITE", w_i2c_write, 0},
    {"I2C-READ", w_i2c_read, 0},
    {"I2C-EXCHANGE", w_i2c_exchange, 0},
    {"I2C-REG@", w_i2c_reg_fetch, 0},
    {"I2C-REG!", w_i2c_reg_store, 0},
    {"I2C?", w_i2c_q, 0},
    {"I2C-SCAN", w_i2c_scan, 0},
    {"SPI-OPEN", w_spi_open, 0},
    {"SPI-CLOSE", w_spi_close, 0},
    {"SPI-XFER", w_spi_xfer, 0},
    {"SPI-WRITE", w_spi_write, 0},
    {"SPI-READ", w_spi_read, 0},
    {"SPI-BYTE", w_spi_byte, 0},
    {"PWM-FREQ", w_pwm_freq, 0},
    {"PWM-DUTY", w_pwm_duty, 0},
    {"PWM-US", w_pwm_us, 0},
    {"PWM-OFF", w_pwm_off, 0},
    {"PWM@", w_pwm_fetch, 0},
    {"PIN-EDGES", w_pin_edges, 0},
    {"PIN-EDGES@", w_pin_edges_fetch, 0},
    {"PULSE-IN", w_pulse_in, 0},
    {".PINS", w_dot_pins, 0},
    {"BOARD-ID", w_board_id, 0},
    {"ENTROPY", w_entropy, 0},
    {"WATCHDOG", w_watchdog, 0},
    {"WATCHDOG-FEED", w_watchdog_feed, 0},
    {"WATCHDOG?", w_watchdog_q, 0},
    {"PSRAM-OFF", w_psram_off, 0},
    {"LCD-COMMAND", w_lcd_command, 0},
    {"KBD-REG@", w_kbd_reg_fetch, 0},
    {"KBD-REG!", w_kbd_reg_store, 0},
    {NULL, NULL, 0}};
