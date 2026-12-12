/*
 * The hardware words on the PicoCalc (hw.h): UARTs, I2C, SPI, PWM, pin
 * events, and the rest.
 *
 * The PicoCalc's own parts take most of the Pico's pins.  Free for other
 * things are GP4, GP5 and GP28 on the side header J703 (with GP2, GP3 and
 * GP21 once PSRAM-OFF lets the PSRAM go), and on a Pico or Pico 2 without
 * Wi-Fi the on-board LED's GP25.  The other header, J702, has UART0
 * (GP0 and GP1), which the USB-C port's serial chip shares.
 *
 * UARTs: UART0 on GP0/GP1 (taken from the console while open), UART1 on
 * GP4/GP5 or GP8/GP9 (the keyboard controller's serial link), and UARTs
 * made with PIO on any free pins, two-wire or one-wire.  A one-wire port
 * (the same pin to send and receive, as Icom's CI-V uses) only pulls the
 * line low, and hears what it sends.
 *
 * I2C: I2C0 on GP4/GP5; on other free pins the bus is driven bit by bit.
 * SPI is driven bit by bit, on any free pins.
 *
 * SPDX-License-Identifier: MIT
 */
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "pico/stdlib.h"
#include "pico/unique_id.h"
#include "pico/rand.h"
#include "hardware/uart.h"
#include "hardware/i2c.h"
#include "hardware/pwm.h"
#include "hardware/pio.h"
#include "hardware/irq.h"
#include "hardware/clocks.h"
#include "hardware/watchdog.h"
#include "hardware/sync.h"
#include "hardware/adc.h"
#include "hardware/dma.h"
#include "forth.h"
#include "hal.h"
#include "hw.h"
#include "hw_uart.pio.h"

const char *hw_why;

/* the other parts of the firmware this file talks to */
bool hal_uart0_claim(uint32_t baud);
void hal_uart0_release(void);
uint32_t hal_uart0_baud(uint32_t baud);
void hal_uart0_format(int bits, int parity, int stop);
int hal_uart0_avail(void);
int hal_uart0_getc(void);
bool hal_uart0_room(void);
void hal_uart0_putc(uint8_t c);
bool hal_uart0_sending(void);
void hal_uart0_clear(void);
bool psram_pins_free(void);
int psram_off(void);
void lcd_bus_cmd(uint8_t cmd, const uint8_t *data, int n);
int sb_raw(uint8_t reg, bool has_val, uint8_t val, uint8_t out[2]);
int kbd_bios_type(void);
bool kbd_rtc_get(int64_t *utc);
int kbd_rtc_set(int64_t utc);

/* ---------------------------------------------------------------- pins */
static const char *taken[30]; /* what a hardware word has a pin for now */

const char *hw_pin_user(int pin) {
    switch (pin) {
    case 0: case 1: return "the serial console (UART0)";
    case 2: case 3: case 21: return psram_pins_free() ? NULL : "the PSRAM (PSRAM-OFF frees it)";
    case 20: return "the PSRAM's chip select";
    case 6: case 7: return "the keyboard controller's I2C";
    case 8: case 9: return "the keyboard controller's serial link (UART1)";
    case 10: case 11: case 12: case 13: case 14: case 15: return "the screen";
    case 16: case 17: case 18: case 19: case 22: return "the SD card";
    case 26: case 27: return "the speakers";
#ifdef CYW43_WL_GPIO_LED_PIN
    case 23: case 24: case 25: case 29: return "the Wi-Fi chip";
#endif
    }
    return NULL;
}

/* where a pin can be reached, or what the Pico module does with it */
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
#ifndef CYW43_WL_GPIO_LED_PIN
    case 23: return "Pico power supply: high for low ripple";
    case 24: return "Pico USB power present";
    case 25: return "Pico LED";
    case 29: return "VSYS / 3 on ADC 3";
#endif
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

/* a pin a hardware word may have: free, and not taken by another */
static int free_pin(int pin) {
    if (pin < 0 || pin > 29) return refuse(ERR_RANGE, "GP%d is not a pin%s", pin, "");
    const char *use = hw_pin_user(pin);
    if (use) return refuse(ERR_HW_PINS, "GP%d is used by %s", pin, use);
    if (taken[pin]) return refuse(ERR_HW_BUSY, "GP%d is in use by %s", pin, taken[pin]);
    return 0;
}

/* ---------------------------------------------------------------- UARTs */
enum { U_CLOSED, U_UART0, U_UART1, U_PIO };
#define RING 1024
typedef struct {
    int kind, tx, rx;
    uint32_t baud;
    bool one_wire;
    uint8_t *ring; /* received bytes (UART1 and PIO; UART0 has the console's ring) */
    volatile uint32_t head, tail;
    PIO pio;
    int sm_tx, sm_rx, off_tx, off_rx;
    uint32_t last_busy; /* when a PIO port was last seen sending */
} hu_t;
static hu_t U[HW_UARTS];

static inline void ring_put(hu_t *h, uint8_t c) {
    uint32_t n = (h->head + 1) % RING;
    if (n != h->tail) {
        h->ring[h->head] = c;
        h->head = n;
    }
}

/* UART1 */
static void uart1_irq(void) {
    for (int i = 0; i < HW_UARTS; i++)
        if (U[i].kind == U_UART1) {
            while (uart_is_readable(uart1)) {
                uint32_t dr = uart_get_hw(uart1)->dr;
                if (dr & (UART_UARTDR_FE_BITS | UART_UARTDR_PE_BITS | UART_UARTDR_BE_BITS)) continue;
                ring_put(&U[i], (uint8_t)dr);
            }
            return;
        }
    while (uart_is_readable(uart1)) (void)uart_get_hw(uart1)->dr;
}

/* PIO ports: the programs once in each PIO block that has room */
#if NUM_PIOS > 2
static PIO const pios[] = {pio2, pio0, pio1}; /* pio2 first: the Wi-Fi chip's driver takes a free one */
#else
static PIO const pios[] = {pio0, pio1}; /* pio1 also has the PSRAM's program */
#endif
#define NPIO (sizeof pios / sizeof pios[0])
static int off_tx[NPIO], off_od[NPIO], off_rx[NPIO];
static bool offs_init, pio_irq_on[NPIO];

static void pio_uart_irq(void) {
    for (int i = 0; i < HW_UARTS; i++) {
        hu_t *h = &U[i];
        if (h->kind != U_PIO || h->sm_rx < 0) continue;
        while (!pio_sm_is_rx_fifo_empty(h->pio, (uint)h->sm_rx)) ring_put(h, (uint8_t)(h->pio->rxf[h->sm_rx] >> 24));
    }
}

static int pio_index(PIO p) {
    for (unsigned i = 0; i < NPIO; i++)
        if (pios[i] == p) return (int)i;
    return -1;
}

/* load a program into block i if it is not there yet; its offset, or -1 */
static int load(unsigned i, const pio_program_t *prog, int *offs) {
    if (offs[i] >= 0) return offs[i];
    if (!pio_can_add_program(pios[i], prog)) return -1;
    offs[i] = (int)pio_add_program(pios[i], prog);
    return offs[i];
}

static float pio_div(uint32_t baud) { return (float)clock_get_hz(clk_sys) / (8.0f * (float)baud); }

static int pio_open(hu_t *h) {
    if (!offs_init) {
        for (unsigned i = 0; i < NPIO; i++) off_tx[i] = off_od[i] = off_rx[i] = -1;
        offs_init = true;
    }
    bool want_tx = h->tx >= 0, want_rx = h->rx >= 0;
    for (unsigned i = 0; i < NPIO; i++) {
        PIO p = pios[i];
        int sm_t = -1, sm_r = -1, ot = -1, orx = -1;
        if (want_tx) {
            ot = h->one_wire ? load(i, &uart_tx_od_program, off_od) : load(i, &uart_tx_program, off_tx);
            if (ot < 0) continue;
            sm_t = pio_claim_unused_sm(p, false);
            if (sm_t < 0) continue;
        }
        if (want_rx) {
            orx = load(i, &uart_rx_program, off_rx);
            if (orx >= 0) sm_r = pio_claim_unused_sm(p, false);
            if (orx < 0 || sm_r < 0) {
                if (sm_t >= 0) pio_sm_unclaim(p, (uint)sm_t);
                continue;
            }
        }
        h->pio = p;
        h->sm_tx = sm_t;
        h->sm_rx = sm_r;
        h->off_tx = ot;
        h->off_rx = orx;
        float div = pio_div(h->baud);
        if (want_tx) {
            uint pin = (uint)h->tx, sm = (uint)sm_t;
            pio_sm_config c = h->one_wire ? uart_tx_od_program_get_default_config((uint)ot)
                                          : uart_tx_program_get_default_config((uint)ot);
            sm_config_set_out_shift(&c, true, false, 32);
            sm_config_set_out_pins(&c, pin, 1);
            sm_config_set_sideset_pins(&c, pin);
            sm_config_set_fifo_join(&c, PIO_FIFO_JOIN_TX);
            sm_config_set_clkdiv(&c, div);
            if (h->one_wire) {
                pio_sm_set_pins_with_mask(p, sm, 0, 1u << pin);    /* the output is always 0 ... */
                pio_sm_set_pindirs_with_mask(p, sm, 0, 1u << pin); /* ... and starts let go */
            } else {
                pio_sm_set_pins_with_mask(p, sm, 1u << pin, 1u << pin); /* idle high */
                pio_sm_set_pindirs_with_mask(p, sm, 1u << pin, 1u << pin);
            }
            pio_gpio_init(p, pin);
            gpio_pull_up(pin);
            pio_sm_init(p, sm, (uint)ot, &c);
            pio_sm_set_enabled(p, sm, true);
        }
        if (want_rx) {
            uint pin = (uint)h->rx, sm = (uint)sm_r;
            pio_sm_config c = uart_rx_program_get_default_config((uint)orx);
            sm_config_set_in_pins(&c, pin);
            sm_config_set_jmp_pin(&c, pin);
            sm_config_set_in_shift(&c, true, false, 32);
            sm_config_set_fifo_join(&c, PIO_FIFO_JOIN_RX);
            sm_config_set_clkdiv(&c, div);
            if (!h->one_wire) {
                pio_sm_set_pindirs_with_mask(p, sm, 0, 1u << pin);
                pio_gpio_init(p, pin);
                gpio_pull_up(pin);
            }
            pio_sm_init(p, sm, (uint)orx, &c);
            pio_sm_set_enabled(p, sm, true);
            int pi = pio_index(p);
            if (!pio_irq_on[pi]) {
                irq_add_shared_handler(pio_get_irq_num(p, 0), pio_uart_irq, PICO_SHARED_IRQ_HANDLER_DEFAULT_ORDER_PRIORITY);
                irq_set_enabled(pio_get_irq_num(p, 0), true);
                pio_irq_on[pi] = true;
            }
            pio_set_irqn_source_enabled(p, 0, pio_get_rx_fifo_not_empty_interrupt_source((uint)sm), true);
        }
        return 0;
    }
    hw_why = "no PIO block has room for another UART";
    return ERR_HW_BUSY;
}

static void pio_close(hu_t *h) {
    if (h->sm_rx >= 0) {
        pio_set_irqn_source_enabled(h->pio, 0, pio_get_rx_fifo_not_empty_interrupt_source((uint)h->sm_rx), false);
        pio_sm_set_enabled(h->pio, (uint)h->sm_rx, false);
        pio_sm_unclaim(h->pio, (uint)h->sm_rx);
    }
    if (h->sm_tx >= 0) {
        pio_sm_set_enabled(h->pio, (uint)h->sm_tx, false);
        pio_sm_unclaim(h->pio, (uint)h->sm_tx);
    }
    if (h->tx >= 0) gpio_init((uint)h->tx);
    if (h->rx >= 0 && h->rx != h->tx) gpio_init((uint)h->rx);
}

int hw_uart_open(int tx, int rx, uint32_t baud, int *u) {
    hw_why = NULL;
    int slot = -1;
    for (int i = 0; i < HW_UARTS; i++)
        if (U[i].kind == U_CLOSED) {
            slot = i;
            break;
        }
    if (slot < 0) {
        hw_why = "four UARTs are open already";
        return ERR_HW_BUSY;
    }
    hu_t *h = &U[slot];
    memset(h, 0, sizeof *h);
    h->tx = tx;
    h->rx = rx;
    h->baud = baud;
    h->sm_tx = h->sm_rx = -1;
    if (tx == 0 && rx == 1) {
        if (!hal_uart0_claim(baud)) {
            hw_why = "UART0 is open already";
            return ERR_HW_BUSY;
        }
        h->kind = U_UART0;
        taken[0] = taken[1] = "UART0";
    } else if ((tx == 4 && rx == 5) || (tx == 8 && rx == 9)) {
        for (int i = 0; i < HW_UARTS; i++)
            if (U[i].kind == U_UART1) {
                hw_why = "UART1 is open already";
                return ERR_HW_BUSY;
            }
        if (tx == 4) {
            int r = free_pin(4);
            if (!r) r = free_pin(5);
            if (r) return r;
        }
        h->ring = malloc(RING);
        if (!h->ring) return ERR_ALLOCATE;
        uart_init(uart1, baud);
        h->baud = uart_set_baudrate(uart1, baud);
        uart_set_format(uart1, 8, 1, UART_PARITY_NONE);
        uart_set_fifo_enabled(uart1, true);
        gpio_set_function((uint)tx, GPIO_FUNC_UART);
        gpio_set_function((uint)rx, GPIO_FUNC_UART);
        gpio_pull_up((uint)rx);
        h->kind = U_UART1;
        irq_set_exclusive_handler(UART1_IRQ, uart1_irq);
        irq_set_enabled(UART1_IRQ, true);
        uart_set_irq_enables(uart1, true, false);
        taken[tx] = taken[rx] = "UART1";
    } else {
        if (tx < 0 && rx < 0) {
            hw_why = "a UART needs a pin to send or to receive";
            return ERR_HW_PINS;
        }
        int r = tx >= 0 ? free_pin(tx) : 0;
        if (!r && rx >= 0 && rx != tx) r = free_pin(rx);
        if (r) return r;
        h->one_wire = tx == rx;
        h->ring = malloc(RING);
        if (!h->ring) return ERR_ALLOCATE;
        h->kind = U_PIO;
        r = pio_open(h);
        if (r) {
            free(h->ring);
            h->ring = NULL;
            h->kind = U_CLOSED;
            return r;
        }
        const char *what = h->one_wire ? "a one-wire UART (PIO)" : "a UART (PIO)";
        if (tx >= 0) taken[tx] = what;
        if (rx >= 0) taken[rx] = what;
    }
    *u = slot;
    return 0;
}

void hw_uart_close(int u) {
    if (u < 0 || u >= HW_UARTS) return;
    hu_t *h = &U[u];
    switch (h->kind) {
    case U_UART0:
        hal_uart0_release();
        taken[0] = taken[1] = NULL;
        break;
    case U_UART1:
        uart_set_irq_enables(uart1, false, false);
        irq_set_enabled(UART1_IRQ, false);
        uart_deinit(uart1);
        gpio_init((uint)h->tx);
        gpio_init((uint)h->rx);
        taken[h->tx] = taken[h->rx] = NULL;
        break;
    case U_PIO:
        pio_close(h);
        if (h->tx >= 0) taken[h->tx] = NULL;
        if (h->rx >= 0) taken[h->rx] = NULL;
        break;
    default:
        return;
    }
    uint32_t irq = save_and_disable_interrupts();
    h->kind = U_CLOSED;
    uint8_t *r = h->ring;
    h->ring = NULL;
    restore_interrupts(irq);
    free(r);
}

uint32_t hw_uart_baud(int u, uint32_t baud) {
    hu_t *h = &U[u];
    if (!baud) return h->baud;
    switch (h->kind) {
    case U_UART0: h->baud = hal_uart0_baud(baud); break;
    case U_UART1: h->baud = uart_set_baudrate(uart1, baud); break;
    case U_PIO: {
        float div = pio_div(baud);
        if (h->sm_tx >= 0) pio_sm_set_clkdiv(h->pio, (uint)h->sm_tx, div);
        if (h->sm_rx >= 0) pio_sm_set_clkdiv(h->pio, (uint)h->sm_rx, div);
        /* the divider is kept to 1/256 of a cycle */
        uint32_t d256 = (uint32_t)(div * 256.0f + 0.5f);
        h->baud = (uint32_t)(((uint64_t)clock_get_hz(clk_sys) * 256u / 8u + d256 / 2) / d256);
        break;
    }
    }
    return h->baud;
}

int hw_uart_format(int u, int bits, int parity, int stop) {
    hu_t *h = &U[u];
    if (h->kind == U_PIO) {
        if (bits == 8 && parity == 0 && stop == 1) return 0;
        hw_why = "a UART made with PIO is always 8 bits, no parity, 1 stop bit";
        return ERR_UNSUPPORTED;
    }
    if (h->kind == U_UART0)
        hal_uart0_format(bits, parity, stop);
    else
        uart_set_format(uart1, (uint)bits, (uint)stop,
                        parity == 1 ? UART_PARITY_ODD : parity == 2 ? UART_PARITY_EVEN : UART_PARITY_NONE);
    return 0;
}

int hw_uart_avail(int u) {
    hu_t *h = &U[u];
    if (h->kind == U_UART0) return hal_uart0_avail();
    return (int)((h->head + RING - h->tail) % RING);
}

int hw_uart_getc(int u) {
    hu_t *h = &U[u];
    if (h->kind == U_UART0) return hal_uart0_getc();
    if (h->tail == h->head) return -1;
    uint8_t c = h->ring[h->tail];
    h->tail = (h->tail + 1) % RING;
    return c;
}

bool hw_uart_room(int u) {
    hu_t *h = &U[u];
    switch (h->kind) {
    case U_UART0: return hal_uart0_room();
    case U_UART1: return uart_is_writable(uart1);
    case U_PIO: return h->sm_tx >= 0 && !pio_sm_is_tx_fifo_full(h->pio, (uint)h->sm_tx);
    }
    return false;
}

void hw_uart_putc(int u, uint8_t c) {
    hu_t *h = &U[u];
    switch (h->kind) {
    case U_UART0: hal_uart0_putc(c); break;
    case U_UART1: uart_get_hw(uart1)->dr = c; break;
    case U_PIO:
        if (h->sm_tx >= 0) pio_sm_put(h->pio, (uint)h->sm_tx, h->one_wire ? (uint32_t)(uint8_t)~c : c);
        h->last_busy = time_us_32();
        break;
    }
}

bool hw_uart_sending(int u) {
    hu_t *h = &U[u];
    switch (h->kind) {
    case U_UART0: return hal_uart0_sending();
    case U_UART1: return (uart_get_hw(uart1)->fr & UART_UARTFR_BUSY_BITS) != 0;
    case U_PIO:
        if (h->sm_tx < 0) return false;
        if (!pio_sm_is_tx_fifo_empty(h->pio, (uint)h->sm_tx) || pio_sm_get_pc(h->pio, (uint)h->sm_tx) != (uint)h->off_tx) {
            h->last_busy = time_us_32();
            return true;
        }
        /* waiting at PULL: the last stop bit goes on for a bit time */
        return time_us_32() - h->last_busy < 2000000u / h->baud + 1;
    }
    return false;
}

void hw_uart_clear(int u) {
    hu_t *h = &U[u];
    if (h->kind == U_UART0) {
        hal_uart0_clear();
        return;
    }
    uint32_t irq = save_and_disable_interrupts();
    if (h->kind == U_PIO && h->sm_rx >= 0) pio_sm_clear_fifos(h->pio, (uint)h->sm_rx);
    h->tail = h->head;
    restore_interrupts(irq);
}

const char *hw_uart_kind(int u) {
    switch (U[u].kind) {
    case U_UART0: return "UART0";
    case U_UART1: return "UART1";
    case U_PIO: return U[u].one_wire ? "a one-wire UART (PIO)" : "a UART (PIO)";
    }
    return "closed";
}

/* ---------------------------------------------------------------- I2C */
static int i2c_kind; /* 0 closed, 1 I2C0 on GP4/GP5, 2 driven bit by bit */
static int si_sda, si_scl;
static uint32_t si_half, i2c_khz; /* half a clock period, in processor cycles */

bool hw_i2c_is_open(void) { return i2c_kind != 0; }

static inline void si_low(int pin) { gpio_set_dir((uint)pin, GPIO_OUT); }
static inline void si_let(int pin) { gpio_set_dir((uint)pin, GPIO_IN); }
static inline void si_wait(void) { busy_wait_at_least_cycles(si_half); }

/* let SCL go high, waiting while a device holds it low (clock stretching) */
static bool si_scl_high(void) {
    si_let(si_scl);
    uint32_t t0 = time_us_32();
    while (!gpio_get((uint)si_scl))
        if (time_us_32() - t0 > 25000) return false;
    return true;
}

static bool si_start(void) {
    si_let(si_sda);
    if (!si_scl_high()) return false;
    si_wait();
    si_low(si_sda);
    si_wait();
    si_low(si_scl);
    return true;
}

static void si_stop(void) {
    si_low(si_sda);
    si_wait();
    si_scl_high();
    si_wait();
    si_let(si_sda);
    si_wait();
}

/* a byte out; true if the device acknowledged it */
static int si_write(uint8_t b) {
    for (int i = 7; i >= 0; i--) {
        if (b >> i & 1)
            si_let(si_sda);
        else
            si_low(si_sda);
        si_wait();
        if (!si_scl_high()) return ERR_HW_TIMEOUT;
        si_wait();
        si_low(si_scl);
    }
    si_let(si_sda);
    si_wait();
    if (!si_scl_high()) return ERR_HW_TIMEOUT;
    bool ack = !gpio_get((uint)si_sda);
    si_wait();
    si_low(si_scl);
    return ack ? 0 : ERR_HW_NOANSWER;
}

static int si_read(uint8_t *b, bool last) {
    uint8_t v = 0;
    si_let(si_sda);
    for (int i = 0; i < 8; i++) {
        si_wait();
        if (!si_scl_high()) return ERR_HW_TIMEOUT;
        v = (uint8_t)(v << 1 | gpio_get((uint)si_sda));
        si_wait();
        si_low(si_scl);
    }
    if (!last) si_low(si_sda); /* ACK; NACK after the last byte */
    si_wait();
    if (!si_scl_high()) return ERR_HW_TIMEOUT;
    si_wait();
    si_low(si_scl);
    si_let(si_sda);
    *b = v;
    return 0;
}

int hw_i2c_open(int sda, int scl, uint32_t khz) {
    hw_i2c_close();
    int r = free_pin(sda);
    if (!r) r = free_pin(scl);
    if (!r && sda == scl) r = refuse(ERR_HW_PINS, "GP%d cannot be both SDA and SCL%s", sda, "");
    if (r) return r;
    i2c_khz = khz;
    if (sda == 4 && scl == 5) {
        i2c_init(i2c0, khz * 1000u);
        gpio_set_function(4, GPIO_FUNC_I2C);
        gpio_set_function(5, GPIO_FUNC_I2C);
        gpio_pull_up(4);
        gpio_pull_up(5);
        i2c_kind = 1;
    } else {
        si_sda = sda;
        si_scl = scl;
        si_half = clock_get_hz(clk_sys) / (2000u * khz);
        for (int p = 0; p < 2; p++) {
            uint pin = (uint)(p ? scl : sda);
            gpio_init(pin);
            gpio_put(pin, 0); /* only ever driven low */
            gpio_pull_up(pin);
            gpio_set_dir(pin, GPIO_IN);
        }
        i2c_kind = 2;
    }
    taken[sda] = taken[scl] = "I2C";
    return 0;
}

void hw_i2c_close(void) {
    if (!i2c_kind) return;
    int sda = i2c_kind == 1 ? 4 : si_sda, scl = i2c_kind == 1 ? 5 : si_scl;
    if (i2c_kind == 1) i2c_deinit(i2c0);
    gpio_init((uint)sda);
    gpio_init((uint)scl);
    taken[sda] = taken[scl] = NULL;
    i2c_kind = 0;
}

static uint32_t i2c_timeout(int n) { return 5000u + (uint32_t)n * 20000u / i2c_khz; }

int hw_i2c_write(int addr, const uint8_t *p, int n, bool nostop) {
    if (i2c_kind == 1) {
        int r = i2c_write_timeout_us(i2c0, (uint8_t)addr, p, (size_t)n, nostop, i2c_timeout(n));
        return r == PICO_ERROR_TIMEOUT ? ERR_HW_TIMEOUT : r < 0 ? ERR_HW_NOANSWER : 0;
    }
    if (!si_start()) return ERR_HW_TIMEOUT;
    int r = si_write((uint8_t)(addr << 1));
    for (int i = 0; !r && i < n; i++) r = si_write(p[i]);
    if (r || !nostop) si_stop();
    return r;
}

int hw_i2c_read(int addr, uint8_t *p, int n) {
    if (i2c_kind == 1) {
        int r = i2c_read_timeout_us(i2c0, (uint8_t)addr, p, (size_t)n, false, i2c_timeout(n));
        return r == PICO_ERROR_TIMEOUT ? ERR_HW_TIMEOUT : r < 0 ? ERR_HW_NOANSWER : 0;
    }
    if (!si_start()) return ERR_HW_TIMEOUT;
    int r = si_write((uint8_t)(addr << 1 | 1));
    for (int i = 0; !r && i < n; i++) r = si_read(&p[i], i == n - 1);
    si_stop();
    return r;
}

/* ---------------------------------------------------------------- SPI, bit by bit */
static bool spi_on;
static int sp_sck = -1, sp_mosi = -1, sp_miso = -1, sp_mode;
static uint32_t sp_half;

bool hw_spi_is_open(void) { return spi_on; }

int hw_spi_open(int sck, int mosi, int miso, uint32_t hz, int mode) {
    hw_spi_close();
    int r = free_pin(sck);
    if (!r && mosi >= 0) r = free_pin(mosi);
    if (!r && miso >= 0) r = free_pin(miso);
    if (!r && (sck == mosi || sck == miso || (mosi >= 0 && mosi == miso)))
        r = refuse(ERR_HW_PINS, "GP%d is given twice%s", sck == mosi || sck == miso ? sck : mosi, "");
    if (r) return r;
    sp_sck = sck;
    sp_mosi = mosi;
    sp_miso = miso;
    sp_mode = mode;
    uint32_t cycles = clock_get_hz(clk_sys) / (2u * hz);
    sp_half = cycles > 12 ? cycles - 12 : 0; /* the loop's own time */
    gpio_init((uint)sck);
    gpio_put((uint)sck, mode >> 1);
    gpio_set_dir((uint)sck, GPIO_OUT);
    if (mosi >= 0) {
        gpio_init((uint)mosi);
        gpio_set_dir((uint)mosi, GPIO_OUT);
    }
    if (miso >= 0) {
        gpio_init((uint)miso);
        gpio_set_dir((uint)miso, GPIO_IN);
    }
    taken[sck] = "SPI";
    if (mosi >= 0) taken[mosi] = "SPI";
    if (miso >= 0) taken[miso] = "SPI";
    spi_on = true;
    return 0;
}

void hw_spi_close(void) {
    if (!spi_on) return;
    int pins[3] = {sp_sck, sp_mosi, sp_miso};
    for (int i = 0; i < 3; i++)
        if (pins[i] >= 0) {
            gpio_init((uint)pins[i]);
            taken[pins[i]] = NULL;
        }
    spi_on = false;
}

void hw_spi_xfer(const uint8_t *out, uint8_t *in, int n, uint8_t fill) {
    bool cpol = sp_mode >> 1, cpha = sp_mode & 1;
    uint sck = (uint)sp_sck;
    for (int i = 0; i < n; i++) {
        uint8_t o = out ? out[i] : fill, v = 0;
        for (int b = 7; b >= 0; b--) {
            bool bit = o >> b & 1;
            if (!cpha) {
                if (sp_mosi >= 0) gpio_put((uint)sp_mosi, bit);
                busy_wait_at_least_cycles(sp_half);
                gpio_put(sck, !cpol); /* leading edge: sample */
                if (sp_miso >= 0) v = (uint8_t)(v << 1 | gpio_get((uint)sp_miso));
                busy_wait_at_least_cycles(sp_half);
                gpio_put(sck, cpol);
            } else {
                gpio_put(sck, !cpol); /* leading edge: shift out */
                if (sp_mosi >= 0) gpio_put((uint)sp_mosi, bit);
                busy_wait_at_least_cycles(sp_half);
                gpio_put(sck, cpol); /* trailing edge: sample */
                if (sp_miso >= 0) v = (uint8_t)(v << 1 | gpio_get((uint)sp_miso));
                busy_wait_at_least_cycles(sp_half);
            }
        }
        if (in) in[i] = sp_miso >= 0 ? v : 0xFF;
    }
}

/* ---------------------------------------------------------------- PWM */
uint32_t hw_pwm_clock(void) { return clock_get_hz(clk_sys); }

int hw_pwm_set(int pin, uint32_t div16, uint32_t top, uint32_t level) {
    uint slice = pwm_gpio_to_slice_num((uint)pin), chan = pwm_gpio_to_channel((uint)pin);
    if (taken[pin] && strcmp(taken[pin], "PWM") != 0) return refuse(ERR_HW_BUSY, "GP%d is in use by %s", pin, taken[pin]);
    pwm_set_clkdiv_int_frac4(slice, (uint8_t)(div16 >> 4), (uint8_t)(div16 & 15));
    pwm_set_wrap(slice, (uint16_t)top);
    uint32_t lv = level > top ? top + 1 : level; /* top + 1: always high */
    pwm_set_chan_level(slice, chan, (uint16_t)(lv > 65535 ? 65535 : lv));
    gpio_set_function((uint)pin, GPIO_FUNC_PWM);
    pwm_set_enabled(slice, true);
    taken[pin] = "PWM";
    return 0;
}

void hw_pwm_off(int pin) {
    uint slice = pwm_gpio_to_slice_num((uint)pin);
    taken[pin] = NULL;
    gpio_init((uint)pin);
    bool other = false;
    for (int p = 0; p < 30; p++)
        if (p != pin && taken[p] && !strcmp(taken[p], "PWM") && pwm_gpio_to_slice_num((uint)p) == slice) other = true;
    if (!other) pwm_set_enabled(slice, false);
}

/* ---------------------------------------------------------------- pin events */
static volatile uint32_t edges[30];
static uint8_t edge_mode[30];

static void edge_irq(uint gpio, uint32_t events) {
    if (gpio >= 30 || !edge_mode[gpio]) return;
    if (events & GPIO_IRQ_EDGE_RISE) edges[gpio]++;
    if (events & GPIO_IRQ_EDGE_FALL) edges[gpio]++;
}

static int event_pin(int pin) {
#ifdef CYW43_WL_GPIO_LED_PIN
    if (pin == 23 || pin == 24 || pin == 25 || pin == 29) return refuse(ERR_HW_PINS, "GP%d is used by %s", pin, hw_pin_user(pin));
#endif
    /* a pin nothing has set up yet reads as an input */
    if (gpio_get_function((uint)pin) == GPIO_FUNC_NULL) gpio_init((uint)pin);
    gpio_set_input_enabled((uint)pin, true);
    return 0;
}

int hw_edges(int pin, int mode) {
    int r = event_pin(pin);
    if (r) return r;
    gpio_set_irq_enabled((uint)pin, GPIO_IRQ_EDGE_RISE | GPIO_IRQ_EDGE_FALL, false);
    edge_mode[pin] = (uint8_t)mode;
    if (!mode) return 0;
    edges[pin] = 0;
    uint32_t ev = (mode & 1 ? GPIO_IRQ_EDGE_RISE : 0) | (mode & 2 ? GPIO_IRQ_EDGE_FALL : 0);
    gpio_set_irq_enabled_with_callback((uint)pin, ev, true, edge_irq);
    return 0;
}

uint32_t hw_edges_count(int pin) { return edges[pin]; }

int32_t hw_pulse(int pin, bool level, uint32_t timeout_us) {
    int r = event_pin(pin);
    if (r) return r;
    uint32_t t0 = time_us_32(), start;
    while (gpio_get((uint)pin) == level) /* the end of a pulse already under way */
        if (time_us_32() - t0 > timeout_us) return -1;
    while (gpio_get((uint)pin) != level)
        if (time_us_32() - t0 > timeout_us) return -1;
    start = time_us_32();
    while (gpio_get((uint)pin) == level)
        if (time_us_32() - t0 > timeout_us) return -1;
    return (int32_t)(time_us_32() - start);
}

/* ---------------------------------------------------------------- the rest */
void hw_board_id(uint8_t id[8]) {
    pico_unique_board_id_t b;
    pico_get_unique_board_id(&b);
    memcpy(id, b.id, 8);
}

uint32_t hw_entropy(void) { return get_rand_32(); }

#define WD_MAGIC 0x57444F47u
static uint32_t __uninitialized_ram(wd_note);
static int wd_fired = -1;

bool hw_watchdog_reset(void) {
    if (wd_fired < 0) {
        wd_fired = watchdog_enable_caused_reboot() && wd_note == WD_MAGIC;
        wd_note = 0;
    }
    return wd_fired;
}

int hw_watchdog(uint32_t ms) {
    hw_watchdog_reset(); /* note why this start happened before the note changes */
    if (!ms) {
        watchdog_disable();
        wd_note = 0;
        return 0;
    }
    wd_note = WD_MAGIC;
    watchdog_enable(ms, true);
    return 0;
}

void hw_watchdog_feed(void) { watchdog_update(); }

int hw_psram_off(void) { return psram_off(); }

void hw_lcd_command(uint8_t cmd, const uint8_t *data, int n) { lcd_bus_cmd(cmd, data, n); }

int hw_kbd_reg(int reg, int value) {
    uint8_t out[2];
    if (sb_raw((uint8_t)reg, value >= 0, (uint8_t)(value < 0 ? 0 : value), out)) return -1;
    return out[0] << 8 | out[1];
}

/* ADC-CAPTURE: the ADC running free into its FIFO at the rate asked, DMA
 * taking each sample into the buffer; Brk stops it. The ADC is left as
 * ADC@ expects it: FIFO off, no divider. */
int hw_adc_capture(uint16_t *buf, uint32_t n, int ch, uint32_t rate) {
    adc_init();
    if (ch < 4)
        adc_gpio_init(26u + (uint)ch);
    else
        adc_set_temp_sensor_enabled(true);
    adc_select_input((uint)ch);
    adc_fifo_setup(true, true, 1, false, false);
    adc_set_clkdiv(rate >= 500000 ? 0.0f : 48000000.0f / (float)rate - 1.0f); /* 96 clocks a sample at most */
    int dma = dma_claim_unused_channel(false);
    if (dma < 0) {
        adc_fifo_setup(false, false, 0, false, false);
        return ERR_UNSUPPORTED;
    }
    dma_channel_config c = dma_channel_get_default_config((uint)dma);
    channel_config_set_transfer_data_size(&c, DMA_SIZE_16);
    channel_config_set_read_increment(&c, false);
    channel_config_set_write_increment(&c, true);
    channel_config_set_dreq(&c, DREQ_ADC);
    adc_fifo_drain();
    dma_channel_configure((uint)dma, &c, buf, &adc_hw->fifo, n, true);
    adc_run(true);
    int r = 0;
    uint32_t last = time_us_32();
    while (dma_channel_is_busy((uint)dma)) {
        if (time_us_32() - last > 10000) { /* keys and USB go on during a long capture */
            hal_poll();
            last = time_us_32();
        }
        if (vm.break_flag) { /* Brk: the ior says so, and nothing else stops */
            vm.break_flag = 0;
            r = ERR_INTERRUPT;
            break;
        }
    }
    adc_run(false);
    dma_channel_abort((uint)dma);
    dma_channel_unclaim((uint)dma);
    adc_fifo_drain();
    adc_fifo_setup(false, false, 0, false, false);
    adc_set_clkdiv(0.0f);
    return r;
}

int hw_bios_type(void) { return kbd_bios_type(); }
bool hw_bios_clock(int64_t *utc) { return kbd_rtc_get(utc); }
int hw_bios_clock_set(int64_t utc) { return kbd_rtc_set(utc); }

void hw_idle(void) {}

/* ---------------------------------------------------------------- PIO for Forth */
/* Forth's own state machines (PIO-SM and the rest).  A program is loaded
 * once in a block however many state machines there run it, and taken out
 * when the last of them is freed.  The SDK's claims keep them clear of the
 * PSRAM's, the UARTs' and the Wi-Fi chip's state machines and programs. */
int psram_pio_sm(void);

typedef struct {
    pio_prog_t prog; /* a copy, so FORGET can take the definition away */
    pio_sm_config cfg;
    uint offset;
    uint32_t pins; /* the pins this state machine took */
    int fifo;      /* how its FIFOs are joined: PIO_FIFO_... */
} fsm_t;

static fsm_t *FS[HW_PIO_SMS];
static uint8_t pin_block[30]; /* 1 + the block a Forth state machine has a pin in */

static PIO block_of(int h) { return pio_get_instance((uint)(h >> 2)); }
static pio_program_t sdk_prog(const pio_prog_t *p) {
    pio_program_t pp = {.instructions = p->code, .length = p->len, .origin = p->origin};
    return pp;
}
static bool same_prog(const pio_prog_t *a, const pio_prog_t *b) {
    return a->len == b->len && a->origin == b->origin && !memcmp(a->code, b->code, a->len * sizeof a->code[0]);
}

bool hw_pio_mine(int h) { return h >= 0 && h < HW_PIO_SMS && FS[h]; }
const pio_prog_t *hw_pio_prog(int h) { return &FS[h]->prog; }

static bool set_join(pio_sm_config *c, int how) {
    static const uint8_t join[6] = {PIO_FIFO_JOIN_NONE, PIO_FIFO_JOIN_TX, PIO_FIFO_JOIN_RX,
#if PICO_PIO_VERSION > 0
                                    PIO_FIFO_JOIN_TXPUT, PIO_FIFO_JOIN_TXGET, PIO_FIFO_JOIN_PUTGET
#endif
    };
    if (how < 0 || how > (PICO_PIO_VERSION > 0 ? 5 : 2)) return false;
    sm_config_set_fifo_join(c, (enum pio_fifo_join)join[how]);
    return true;
}

/* the settings the program gives with .in, .out, .set, .fifo, .mov_status and .clock_div */
static void program_settings(const pio_prog_t *p, pio_sm_config *c) {
    if (p->has & PIO_HAS_IN) {
#if PICO_PIO_VERSION > 0
        sm_config_set_in_pin_count(c, p->in_count);
#endif
        sm_config_set_in_shift(c, p->in_right, p->in_auto, p->in_threshold);
    }
    if (p->has & PIO_HAS_OUT) {
        sm_config_set_out_pin_count(c, p->out_count);
        sm_config_set_out_shift(c, p->out_right, p->out_auto, p->out_threshold);
    }
    if (p->has & PIO_HAS_SET) sm_config_set_set_pin_count(c, p->set_count);
    if (p->has & PIO_HAS_STATUS) sm_config_set_mov_status(c, (enum pio_mov_status_type)p->status_type, p->status_n);
    if (p->has & PIO_HAS_CLOCK) sm_config_set_clkdiv_int_frac8(c, p->clkdiv >> 8, (uint8_t)(p->clkdiv & 0xFF));
    set_join(c, p->fifo);
}

int hw_pio_version(void) { return PICO_PIO_VERSION; }

int hw_pio_claim(const pio_prog_t *p, int *out) {
    hw_why = NULL;
    if (p->version > PICO_PIO_VERSION) {
        hw_why = "the program needs an RP2350's PIO (a Pico 2)";
        return ERR_UNSUPPORTED;
    }
    fsm_t *f = calloc(1, sizeof *f);
    if (!f) return ERR_ALLOCATE;
    f->prog = *p;
    pio_program_t pp = sdk_prog(&f->prog);
    /* first a block that has the program already, then any with room */
    for (int pass = 0; pass < 2; pass++) {
        for (uint b = 0; b < NUM_PIOS; b++) {
            PIO pio = pio_get_instance(b);
            int loaded = -1;
            for (int k = 0; k < HW_PIO_SMS; k++)
                if (FS[k] && (k >> 2) == (int)b && same_prog(&FS[k]->prog, p)) loaded = (int)FS[k]->offset;
            if (pass == 0 ? loaded < 0 : loaded >= 0 || !pio_can_add_program(pio, &pp)) continue;
            int sm = pio_claim_unused_sm(pio, false);
            if (sm < 0) continue;
            if (loaded < 0) {
                loaded = pio_add_program(pio, &pp);
                if (loaded < 0) {
                    pio_sm_unclaim(pio, (uint)sm);
                    continue;
                }
            }
            f->offset = (uint)loaded;
            pio_sm_config c = pio_get_default_sm_config();
            sm_config_set_wrap(&c, f->offset + p->wrap_target, f->offset + p->wrap);
            if (p->side_bits) sm_config_set_sideset(&c, p->side_bits, p->side_opt, p->side_pindirs);
            program_settings(p, &c);
            f->fifo = p->fifo;
            f->cfg = c;
            pio_sm_init(pio, (uint)sm, f->offset, &c);
            int h = (int)b * 4 + sm;
            FS[h] = f;
            *out = h;
            return 0;
        }
    }
    free(f);
    hw_why = "no PIO block has room for the program and a free state machine (.PIO shows them)";
    return ERR_HW_BUSY;
}

void hw_pio_free(int h) {
    fsm_t *f = FS[h];
    if (!f) return;
    PIO pio = block_of(h);
    pio_sm_set_enabled(pio, (uint)(h & 3), false);
    FS[h] = NULL;
    bool used = false;
    for (int k = 0; k < HW_PIO_SMS; k++)
        if (FS[k] && (k >> 2) == (h >> 2) && FS[k]->offset == f->offset) used = true;
    for (int pin = 0; pin < 30; pin++) {
        if (!(f->pins & (1u << pin))) continue;
        bool other = false;
        for (int k = 0; k < HW_PIO_SMS; k++)
            if (FS[k] && (k >> 2) == (h >> 2) && (FS[k]->pins & (1u << pin))) other = true;
        if (!other) {
            gpio_init((uint)pin);
            taken[pin] = NULL;
            pin_block[pin] = 0;
        }
    }
    if (!used) {
        pio_program_t pp = sdk_prog(&f->prog);
        pio_remove_program(pio, &pp, f->offset);
    }
    pio_sm_unclaim(pio, (uint)(h & 3));
    free(f);
}

int hw_pio_pins(int h, int role, int base, int count) {
    fsm_t *f = FS[h];
    int b = h >> 2;
    hw_why = NULL;
    if (role == HW_PIO_SIDE) {
        count = f->prog.side_bits - (f->prog.side_opt ? 1 : 0);
        if (count <= 0) {
            hw_why = "the program has no .side_set";
            return ERR_HW_PINS;
        }
    } else if (role == HW_PIO_JMP) {
        count = 1;
    } else if (role == HW_PIO_SET && count > 5) {
        hw_why = "set has 5 pins at most";
        return ERR_RANGE;
    } else if (role == HW_PIO_IN && count < 1) {
        count = 1;
    }
    if (base + count > 30) return refuse(ERR_RANGE, "GP%d is past the last pin%s", base + count - 1, "");
    for (int pin = base; pin < base + count; pin++) {
        if (pin_block[pin] == b + 1) continue;
        int e = free_pin(pin);
        if (e) return e;
    }
    for (int pin = base; pin < base + count; pin++) {
        if (pin_block[pin] != b + 1) {
            pio_gpio_init(block_of(h), (uint)pin);
            taken[pin] = "a PIO program";
            pin_block[pin] = (uint8_t)(b + 1);
        }
        f->pins |= 1u << pin;
    }
    switch (role) {
    case HW_PIO_OUT: sm_config_set_out_pins(&f->cfg, (uint)base, (uint)count); break;
    case HW_PIO_SET: sm_config_set_set_pins(&f->cfg, (uint)base, (uint)count); break;
    case HW_PIO_IN:
        sm_config_set_in_pins(&f->cfg, (uint)base);
#if PICO_PIO_VERSION > 0
        sm_config_set_in_pin_count(&f->cfg, (uint)count); /* the pins past these read as 0 */
#endif
        break;
    case HW_PIO_SIDE: sm_config_set_sideset_pins(&f->cfg, (uint)base); break;
    default: sm_config_set_jmp_pin(&f->cfg, (uint)base); break;
    }
    pio_sm_set_config(block_of(h), (uint)(h & 3), &f->cfg);
    return 0;
}

static int own_pins(int h, int base, int count) {
    for (int pin = base; pin < base + count; pin++)
        if (pin_block[pin] != (h >> 2) + 1)
            return refuse(ERR_HW_PINS, "GP%d is not one of the state machine's pins%s (PIO-OUT-PINS and the like give pins)", pin, "");
    return 0;
}

int hw_pio_pindirs(int h, int base, int count, bool out) {
    hw_why = NULL;
    int e = own_pins(h, base, count);
    if (e) return e;
    pio_sm_set_consecutive_pindirs(block_of(h), (uint)(h & 3), (uint)base, (uint)count, out);
    return 0;
}

int hw_pio_levels(int h, int base, int count, uint32_t value) {
    hw_why = NULL;
    int e = own_pins(h, base, count);
    if (e) return e;
    uint32_t mask = (count >= 32 ? 0xFFFFFFFFu : (1u << count) - 1) << base;
    pio_sm_set_pins_with_mask(block_of(h), (uint)(h & 3), (value << base) & mask, mask);
    return 0;
}

int hw_pio_clock(int h, uint32_t hz) {
    static char msg[64];
    uint32_t sys = clock_get_hz(clk_sys);
    uint64_t d = ((uint64_t)sys << 8) / hz;
    if (d < 256 || d > 0xFFFFFFu) {
        snprintf(msg, sizeof msg, "a state machine runs at %lu to %lu Hz", (unsigned long)(sys / 65535u + 1),
                 (unsigned long)sys);
        hw_why = msg;
        return ERR_RANGE;
    }
    fsm_t *f = FS[h];
    sm_config_set_clkdiv_int_frac8(&f->cfg, (uint32_t)(d >> 8), (uint8_t)(d & 0xFF));
    pio_sm_set_clkdiv_int_frac8(block_of(h), (uint)(h & 3), (uint32_t)(d >> 8), (uint8_t)(d & 0xFF));
    return 0;
}

void hw_pio_shift(int h, bool in, bool right, bool autoshift, int bits) {
    fsm_t *f = FS[h];
    if (in) sm_config_set_in_shift(&f->cfg, right, autoshift, (uint)bits);
    else sm_config_set_out_shift(&f->cfg, right, autoshift, (uint)bits);
    pio_sm_set_config(block_of(h), (uint)(h & 3), &f->cfg);
}

int hw_pio_join(int h, int how) {
    fsm_t *f = FS[h];
    hw_why = NULL;
    if (!set_join(&f->cfg, how)) {
        hw_why = "an RP2040's PIO joins FIFOs 0 none, 1 TX or 2 RX";
        return ERR_UNSUPPORTED;
    }
    f->fifo = how;
    pio_sm_set_config(block_of(h), (uint)(h & 3), &f->cfg);
    return 0;
}

int hw_pio_status(int h, int type, int n) {
    fsm_t *f = FS[h];
    hw_why = NULL;
    if (type == 2 && !PICO_PIO_VERSION) {
        hw_why = "an RP2040's PIO has no IRQ status";
        return ERR_UNSUPPORTED;
    }
    sm_config_set_mov_status(&f->cfg, (enum pio_mov_status_type)type, (uint)n);
    pio_sm_set_config(block_of(h), (uint)(h & 3), &f->cfg);
    return 0;
}

int hw_pio_rxf(int h, int n, bool write, uint32_t *x) {
    hw_why = NULL;
#if PICO_PIO_VERSION > 0
    /* the processor reads entries the program puts (txput), and writes the
     * ones it gets (txget); with putget they are the program's alone */
    if (FS[h]->fifo != (write ? PIO_FIFO_TXGET : PIO_FIFO_TXPUT)) {
        hw_why = write ? "PIO-RXF! needs the FIFOs joined as txget (4)" : "PIO-RXF@ needs the FIFOs joined as txput (3)";
        return ERR_UNSUPPORTED;
    }
    if (write) block_of(h)->rxf_putget[h & 3][n] = *x;
    else *x = block_of(h)->rxf_putget[h & 3][n];
    return 0;
#else
    (void)n, (void)write, (void)x;
    hw_why = "an RP2040's PIO has no FIFO registers";
    return ERR_UNSUPPORTED;
#endif
}

void hw_pio_run(int h, int how) {
    PIO pio = block_of(h);
    uint sm = (uint)(h & 3);
    if (how == 1) pio_sm_init(pio, sm, FS[h]->offset, &FS[h]->cfg);
    pio_sm_set_enabled(pio, sm, how != 0);
}

bool hw_pio_room(int h) { return !pio_sm_is_tx_fifo_full(block_of(h), (uint)(h & 3)); }
void hw_pio_put(int h, uint32_t x) { pio_sm_put(block_of(h), (uint)(h & 3), x); }
int hw_pio_waiting(int h) { return (int)pio_sm_get_rx_fifo_level(block_of(h), (uint)(h & 3)); }
uint32_t hw_pio_get(int h) { return pio_sm_get(block_of(h), (uint)(h & 3)); }

void hw_pio_exec(int h, uint16_t op) {
    if ((op & 0xE000) == 0) op = (uint16_t)((op & ~0x1Fu) | ((op + FS[h]->offset) & 0x1Fu)); /* jmp */
    pio_sm_exec(block_of(h), (uint)(h & 3), op);
}

int hw_pio_pc(int h) { return (int)(pio_sm_get_pc(block_of(h), (uint)(h & 3)) - FS[h]->offset) & 31; }
uint32_t hw_pio_irq(int h) { return block_of(h)->irq & 0xFF; }
void hw_pio_irq_clear(int h, uint32_t mask) { block_of(h)->irq = mask & 0xFF; }

void hw_pio_show(void (*line)(const char *)) {
    static const uint16_t nop = 0xA042;
    pio_program_t one = {.instructions = &nop, .length = 1, .origin = -1};
    char buf[96];
    for (uint b = 0; b < NUM_PIOS; b++) {
        PIO pio = pio_get_instance(b);
        int slots = 0;
        for (uint off = 0; off < 32; off++)
            if (pio_can_add_program_at_offset(pio, &one, off)) slots++;
        snprintf(buf, sizeof buf, "PIO%u: %d of 32 instructions free", b, slots);
        line(buf);
        for (uint sm = 0; sm < 4; sm++) {
            int h = (int)(b * 4 + sm);
            char what[64];
            const char *who = "free";
            if (FS[h]) {
                bool on = pio->ctrl & (1u << (PIO_CTRL_SM_ENABLE_LSB + sm));
                snprintf(what, sizeof what, "%s, %s, PC %d", FS[h]->prog.name, on ? "running" : "stopped", hw_pio_pc(h));
                who = what;
            } else if (pio_sm_is_claimed(pio, sm)) {
                who = b == 1 && psram_pio_sm() == (int)sm ? "the PSRAM" : "CalcForth";
                for (int i = 0; i < HW_UARTS; i++)
                    if (U[i].kind == U_PIO && U[i].pio == pio && (U[i].sm_tx == (int)sm || U[i].sm_rx == (int)sm))
                        who = "a UART (UART-OPEN)";
            }
            snprintf(buf, sizeof buf, "  %2d  %s", h, who);
            line(buf);
        }
    }
}
