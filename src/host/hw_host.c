/*
 * The hardware words on the host build (hw.h), for trying programs and
 * for the tests.  The pins follow a PicoCalc with a Pico (no Wi-Fi).
 *
 * UARTs: a UART whose TX pin is n talks to the file or terminal named by
 * $CALCFORTH_UARTn (for instance a pty), else it is looped back, so what
 * it sends it receives.  A one-wire UART (TX = RX) always hears itself.
 * I2C: one device answers, at $50: 256 bytes of memory, the first byte of
 * a write setting the address.  SPI is looped back: MISO reads MOSI.
 * PWM is kept, not output; edges are counted as PIN! changes a pin.
 *
 * SPDX-License-Identifier: MIT
 */
#include <errno.h>
#include <math.h>
#include <fcntl.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <termios.h>
#include <unistd.h>
#include "forth.h"
#include "hal.h"
#include "hw.h"

const char *hw_why;
static const char *taken[30];
static bool psram_freed;
bool host_psram_off(void) { return psram_freed; }

const char *hw_pin_user(int pin) {
    switch (pin) {
    case 0: case 1: return "the serial console (UART0)";
    case 2: case 3: case 21: return psram_freed ? NULL : "the PSRAM (PSRAM-OFF frees it)";
    case 20: return "the PSRAM's chip select";
    case 6: case 7: return "the keyboard controller's I2C";
    case 8: case 9: return "the keyboard controller's serial link (UART1)";
    case 10: case 11: case 12: case 13: case 14: case 15: return "the screen";
    case 16: case 17: case 18: case 19: case 22: return "the SD card";
    case 26: case 27: return "the speakers";
    }
    return NULL;
}
const char *hw_pin_note(int pin) {
    switch (pin) {
    case 0: return "J702 pin 3, TX";
    case 1: return "J702 pin 2, RX";
    case 2: return "J703 pin 2";
    case 3: return "J703 pin 3";
    case 4: return "J703 pin 4";
    case 5: return "J703 pin 5";
    case 21: return "J703 pin 6";
    case 28: return "J703 pin 7, ADC 2";
    case 23: return "Pico power supply: high for low ripple";
    case 24: return "Pico USB power present";
    case 25: return "Pico LED";
    case 29: return "VSYS / 3 on ADC 3";
    }
    return NULL;
}
const char *hw_pin_taken(int pin) { return pin >= 0 && pin < 30 ? taken[pin] : NULL; }

static char whybuf[96];
static int refuse(int code, const char *fmt, int pin, const char *what) {
    snprintf(whybuf, sizeof whybuf, fmt, pin, what);
    hw_why = whybuf;
    return code;
}
static int free_pin(int pin) {
    if (pin < 0 || pin > 29) return refuse(ERR_RANGE, "GP%d is not a pin%s", pin, "");
    const char *use = hw_pin_user(pin);
    if (use) return refuse(ERR_HW_PINS, "GP%d is used by %s", pin, use);
    if (taken[pin]) return refuse(ERR_HW_BUSY, "GP%d is in use by %s", pin, taken[pin]);
    return 0;
}

/* ---------------------------------------------------------------- UARTs */
#define RING 4096
typedef struct {
    bool open, one_wire;
    int tx, rx, fd, kind; /* kind: 0 UART0, 1 UART1, 2 PIO */
    uint32_t baud;
    uint8_t ring[RING];
    uint32_t head, tail;
} hu_t;
static hu_t U[HW_UARTS];

static void ring_put(hu_t *h, uint8_t c) {
    uint32_t n = (h->head + 1) % RING;
    if (n != h->tail) {
        h->ring[h->head] = c;
        h->head = n;
    }
}

static void pull_fd(hu_t *h) {
    if (h->fd < 0) return;
    uint8_t b[256];
    ssize_t n = read(h->fd, b, sizeof b);
    for (ssize_t i = 0; i < n; i++) ring_put(h, b[i]);
}

int hw_uart_open(int tx, int rx, uint32_t baud, int *u) {
    hw_why = NULL;
    int slot = -1;
    for (int i = 0; i < HW_UARTS; i++)
        if (!U[i].open) {
            slot = i;
            break;
        }
    if (slot < 0) {
        hw_why = "four UARTs are open already";
        return ERR_HW_BUSY;
    }
    int kind;
    if (tx == 0 && rx == 1)
        kind = 0;
    else if ((tx == 4 && rx == 5) || (tx == 8 && rx == 9))
        kind = 1;
    else
        kind = 2;
    for (int i = 0; i < HW_UARTS; i++)
        if (U[i].open && kind < 2 && U[i].kind == kind) {
            hw_why = kind ? "UART1 is open already" : "UART0 is open already";
            return ERR_HW_BUSY;
        }
    if (kind == 2 || tx == 4) {
        if (tx < 0 && rx < 0) {
            hw_why = "a UART needs a pin to send or to receive";
            return ERR_HW_PINS;
        }
        int r = tx >= 0 ? free_pin(tx) : 0;
        if (!r && rx >= 0 && rx != tx) r = free_pin(rx);
        if (r) return r;
    }
    hu_t *h = &U[slot];
    memset(h, 0, sizeof *h);
    h->open = true;
    h->kind = kind;
    h->tx = tx;
    h->rx = rx;
    h->baud = baud;
    h->one_wire = tx == rx;
    h->fd = -1;
    char var[24];
    snprintf(var, sizeof var, "CALCFORTH_UART%d", tx);
    const char *path = getenv(var);
    if (path && *path) {
        h->fd = open(path, O_RDWR | O_NOCTTY | O_NONBLOCK);
        if (h->fd < 0) {
            h->open = false;
            hw_why = "the device named by CALCFORTH_UARTn would not open";
            return ERR_OPEN_FILE;
        }
        struct termios t;
        if (tcgetattr(h->fd, &t) == 0) {
            cfmakeraw(&t);
            tcsetattr(h->fd, TCSANOW, &t);
        }
    }
    const char *what = kind == 0 ? "UART0" : kind == 1 ? "UART1" : h->one_wire ? "a one-wire UART (PIO)" : "a UART (PIO)";
    if (tx >= 0) taken[tx] = what;
    if (rx >= 0) taken[rx] = what;
    *u = slot;
    return 0;
}

void hw_uart_close(int u) {
    hu_t *h = &U[u];
    if (!h->open) return;
    if (h->fd >= 0) close(h->fd);
    if (h->tx >= 0) taken[h->tx] = NULL;
    if (h->rx >= 0) taken[h->rx] = NULL;
    h->open = false;
}

uint32_t hw_uart_baud(int u, uint32_t baud) {
    if (baud) U[u].baud = baud;
    return U[u].baud;
}

int hw_uart_format(int u, int bits, int parity, int stop) {
    if (U[u].kind == 2 && !(bits == 8 && parity == 0 && stop == 1)) {
        hw_why = "a UART made with PIO is always 8 bits, no parity, 1 stop bit";
        return ERR_UNSUPPORTED;
    }
    return 0;
}

int hw_uart_avail(int u) {
    hu_t *h = &U[u];
    pull_fd(h);
    return (int)((h->head + RING - h->tail) % RING);
}

int hw_uart_getc(int u) {
    hu_t *h = &U[u];
    pull_fd(h);
    if (h->tail == h->head) return -1;
    uint8_t c = h->ring[h->tail];
    h->tail = (h->tail + 1) % RING;
    return c;
}

bool hw_uart_room(int u) { return U[u].tx >= 0; }

void hw_uart_putc(int u, uint8_t c) {
    hu_t *h = &U[u];
    if (h->fd >= 0) {
        while (write(h->fd, &c, 1) < 0 && errno == EAGAIN) usleep(100);
        if (h->one_wire) ring_put(h, c); /* the wire carries it back */
    } else if (h->rx >= 0)
        ring_put(h, c); /* looped back */
}

bool hw_uart_sending(int u) { return false; }

void hw_uart_clear(int u) {
    pull_fd(&U[u]);
    U[u].tail = U[u].head;
}

const char *hw_uart_kind(int u) { return U[u].open ? taken[U[u].tx >= 0 ? U[u].tx : U[u].rx] : "closed"; }

/* ---------------------------------------------------------------- I2C */
static bool i2c_on;
static int i2c_sda, i2c_scl;
static uint8_t mem50[256], ptr50;

bool hw_i2c_is_open(void) { return i2c_on; }

int hw_i2c_open(int sda, int scl, uint32_t khz) {
    hw_i2c_close();
    int r = free_pin(sda);
    if (!r) r = free_pin(scl);
    if (!r && sda == scl) r = refuse(ERR_HW_PINS, "GP%d cannot be both SDA and SCL%s", sda, "");
    if (r) return r;
    i2c_sda = sda;
    i2c_scl = scl;
    taken[sda] = taken[scl] = "I2C";
    i2c_on = true;
    return 0;
}

void hw_i2c_close(void) {
    if (!i2c_on) return;
    taken[i2c_sda] = taken[i2c_scl] = NULL;
    i2c_on = false;
}

int hw_i2c_write(int addr, const uint8_t *p, int n, bool nostop) {
    if (addr != 0x50) return ERR_HW_NOANSWER;
    if (n > 0) ptr50 = p[0];
    for (int i = 1; i < n; i++) mem50[ptr50++] = p[i];
    return 0;
}

int hw_i2c_read(int addr, uint8_t *p, int n) {
    if (addr != 0x50) return ERR_HW_NOANSWER;
    for (int i = 0; i < n; i++) p[i] = mem50[ptr50++];
    return 0;
}

/* ---------------------------------------------------------------- SPI */
static bool spi_on;
static int sp[3] = {-1, -1, -1};
bool hw_spi_is_open(void) { return spi_on; }

int hw_spi_open(int sck, int mosi, int miso, uint32_t hz, int mode) {
    hw_spi_close();
    int r = free_pin(sck);
    if (!r && mosi >= 0) r = free_pin(mosi);
    if (!r && miso >= 0) r = free_pin(miso);
    if (!r && (sck == mosi || sck == miso || (mosi >= 0 && mosi == miso)))
        r = refuse(ERR_HW_PINS, "GP%d is given twice%s", sck == mosi || sck == miso ? sck : mosi, "");
    if (r) return r;
    sp[0] = sck;
    sp[1] = mosi;
    sp[2] = miso;
    for (int i = 0; i < 3; i++)
        if (sp[i] >= 0) taken[sp[i]] = "SPI";
    spi_on = true;
    return 0;
}

void hw_spi_close(void) {
    if (!spi_on) return;
    for (int i = 0; i < 3; i++)
        if (sp[i] >= 0) taken[sp[i]] = NULL;
    spi_on = false;
}

void hw_spi_xfer(const uint8_t *out, uint8_t *in, int n, uint8_t fill) {
    for (int i = 0; i < n; i++) {
        uint8_t o = out ? out[i] : fill;
        if (in) in[i] = sp[2] >= 0 && sp[1] >= 0 ? o : 0xFF; /* MISO wired to MOSI */
    }
}

/* ---------------------------------------------------------------- PWM */
uint32_t hw_pwm_clock(void) { return 125000000u; }

int hw_pwm_set(int pin, uint32_t div16, uint32_t top, uint32_t level) {
    if (taken[pin] && strcmp(taken[pin], "PWM") != 0) return refuse(ERR_HW_BUSY, "GP%d is in use by %s", pin, taken[pin]);
    taken[pin] = "PWM";
    return 0;
}

void hw_pwm_off(int pin) { taken[pin] = NULL; }

/* ---------------------------------------------------------------- pin events */
static uint32_t edges[30];
static uint8_t edge_mode[30];

int hw_edges(int pin, int mode) {
    edge_mode[pin] = (uint8_t)mode;
    edges[pin] = 0;
    return 0;
}
uint32_t hw_edges_count(int pin) { return edges[pin]; }

/* hal_gpio_put calls this as a pin changes */
void host_gpio_changed(int pin, int v) {
    if (pin < 0 || pin >= 30 || !edge_mode[pin]) return;
    if (v && (edge_mode[pin] & 1)) edges[pin]++;
    if (!v && (edge_mode[pin] & 2)) edges[pin]++;
}

int32_t hw_pulse(int pin, bool level, uint32_t timeout_us) {
    uint64_t t0 = hal_us();
    while (hal_us() - t0 < timeout_us) {
        hal_poll();
        usleep(100);
    }
    return -1; /* nothing outside changes a host's pins */
}

/* ---------------------------------------------------------------- the rest */
void hw_board_id(uint8_t id[8]) {
    static const uint8_t fake[8] = {0xE6, 0x61, 0x41, 0x04, 0x03, 0x2A, 0x6B, 0x2C};
    memcpy(id, fake, 8);
}

uint32_t hw_entropy(void) {
    uint32_t v = 0;
    FILE *f = fopen("/dev/urandom", "rb");
    if (f) {
        if (fread(&v, sizeof v, 1, f) != 1) v = (uint32_t)hal_us();
        fclose(f);
    }
    return v;
}

static uint64_t wd_deadline, wd_ms;
int hw_watchdog(uint32_t ms) {
    wd_ms = ms;
    wd_deadline = ms ? hal_us() + (uint64_t)ms * 1000u : 0;
    return 0;
}
void hw_watchdog_feed(void) {
    if (wd_ms) wd_deadline = hal_us() + wd_ms * 1000u;
}
bool hw_watchdog_reset(void) { return false; }

/* hal_poll calls this: a watchdog not fed in time ends the host program,
 * as it restarts a PicoCalc */
void host_hw_poll(void) {
    if (wd_deadline && hal_us() > wd_deadline) {
        forth_cr();
        forth_puts("The watchdog was not fed in time: restarting.");
        forth_cr();
        hal_reboot(false);
    }
}

int hw_psram_off(void) {
    psram_freed = true;
    return 0;
}

void hw_lcd_command(uint8_t cmd, const uint8_t *data, int n) {}

int hw_kbd_reg(int reg, int value) {
    switch (reg) {
    case 0x05: return 0x0500 | hal_backlight(value);
    case 0x0A: return 0x0A00 | hal_kbd_backlight(value);
    case 0x0B: return 0x0B00 | hal_battery();
    }
    return 0;
}

/* ADC-CAPTURE on the computer: the samples of CALCFORTH_ADC_FILE (16-bit,
 * little-endian, one after another across captures, round again at its
 * end), or else a sine wave of 1 kHz, 800 either side of 2048 */
int hw_adc_capture(uint16_t *buf, uint32_t n, int ch, uint32_t rate) {
    (void)ch;
    static FILE *f;
    static double phase;
    const char *e = getenv("CALCFORTH_ADC_FILE");
    if (e && !f) f = fopen(e, "rb");
    for (uint32_t i = 0; i < n; i++) {
        if (f) {
            uint8_t b[2];
            if (fread(b, 1, 2, f) != 2) {
                rewind(f);
                if (fread(b, 1, 2, f) != 2) b[0] = b[1] = 0;
            }
            buf[i] = (uint16_t)((b[0] | b[1] << 8) & 0x0FFF);
        } else {
            buf[i] = (uint16_t)(2048 + 800 * sin(phase));
            phase += 2 * 3.14159265358979 * 1000.0 / rate;
            if (phase > 2 * 3.14159265358979) phase -= 2 * 3.14159265358979;
        }
    }
    /* CALCFORTH_ADC_REALTIME: take as long as the chip would (for pictures
     * and demonstrations; the tests want it fast) */
    if (getenv("CALCFORTH_ADC_REALTIME") && rate) usleep((useconds_t)((uint64_t)n * 1000000u / rate));
    return 0;
}

/* the computer has no keyboard controller: CALCFORTH_BIOS_CLOCK, as seconds
 * since 1970, stands in for the custom BIOS's clock in tests */
static int64_t host_bios_clock = -1;
int hw_bios_type(void) { return getenv("CALCFORTH_BIOS_CLOCK") || host_bios_clock >= 0 ? 0xCA : 0; }
bool hw_bios_clock(int64_t *utc) {
    const char *e = getenv("CALCFORTH_BIOS_CLOCK");
    if (host_bios_clock >= 0) *utc = host_bios_clock;
    else if (e) *utc = strtoll(e, NULL, 10);
    else return false;
    return *utc >= 1704067200; /* 2024 on, as the PicoCalc's driver takes it */
}
int hw_bios_clock_set(int64_t utc) {
    if (!hw_bios_type()) return -21;
    host_bios_clock = utc;
    return 0;
}

void hw_idle(void) { usleep(200); }

/* ---------------------------------------------------------------- PIO */
/* PIO: assembles here as on the PicoCalc, but there is no PIO to run it */
int hw_pio_claim(const pio_prog_t *p, int *sm) {
    (void)p;
    (void)sm;
    hw_why = "PIO programs run on the PicoCalc only";
    return ERR_UNSUPPORTED;
}
bool hw_pio_mine(int sm) {
    (void)sm;
    return false;
}
void hw_pio_free(int sm) { (void)sm; }
const pio_prog_t *hw_pio_prog(int sm) {
    (void)sm;
    return NULL;
}
int hw_pio_pins(int sm, int role, int base, int count) { return (void)sm, (void)role, (void)base, (void)count, ERR_UNSUPPORTED; }
int hw_pio_clock(int sm, uint32_t hz) { return (void)sm, (void)hz, ERR_UNSUPPORTED; }
void hw_pio_shift(int sm, bool in, bool right, bool autoshift, int bits) { (void)sm, (void)in, (void)right, (void)autoshift, (void)bits; }
int hw_pio_join(int sm, int how) { return (void)sm, (void)how, ERR_UNSUPPORTED; }
int hw_pio_status(int sm, int type, int n) { return (void)sm, (void)type, (void)n, ERR_UNSUPPORTED; }
int hw_pio_rxf(int sm, int n, bool write, uint32_t *x) { return (void)sm, (void)n, (void)write, (void)x, ERR_UNSUPPORTED; }
int hw_pio_version(void) { return 1; }
void hw_pio_run(int sm, int how) { (void)sm, (void)how; }
bool hw_pio_room(int sm) { return (void)sm, false; }
void hw_pio_put(int sm, uint32_t x) { (void)sm, (void)x; }
int hw_pio_waiting(int sm) { return (void)sm, 0; }
uint32_t hw_pio_get(int sm) { return (void)sm, 0; }
void hw_pio_exec(int sm, uint16_t op) { (void)sm, (void)op; }
int hw_pio_pindirs(int sm, int base, int count, bool out) { return (void)sm, (void)base, (void)count, (void)out, ERR_UNSUPPORTED; }
int hw_pio_levels(int sm, int base, int count, uint32_t value) { return (void)sm, (void)base, (void)count, (void)value, ERR_UNSUPPORTED; }
int hw_pio_pc(int sm) { return (void)sm, 0; }
uint32_t hw_pio_irq(int sm) { return (void)sm, 0; }
void hw_pio_irq_clear(int sm, uint32_t mask) { (void)sm, (void)mask; }
void hw_pio_show(void (*line)(const char *)) { line("PIO programs run on the PicoCalc only"); }
