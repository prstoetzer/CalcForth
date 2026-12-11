/*
 * PicoCalc PSRAM (8 MB APS6404 type on the main board, SPI mode) through PIO1.
 *   GP20 CS  GP21 SCK  GP2 MOSI (SIO0)  GP3 MISO (SIO1)
 *
 * The clock is a whole fraction of the system clock, about 19-21 MHz, so
 * its edges do not jitter.  How many clocks late the chip's answer
 * reaches the Pico depends on the board and the chip, so reading starts
 * 8 clocks early (during the address byte of Read ID, or the wait byte
 * of Fast Read) and start-up measures the exact delay from the chip's ID,
 * or failing that from a write/read test; reads are then shifted by that
 * many bits.  Every transfer keeps CS low for less than the chip's 8 us
 * refresh limit and never crosses a 1 KB page.
 *
 * SPDX-License-Identifier: MIT
 */
#include <stdio.h>
#include <string.h>
#include "pico/stdlib.h"
#include "hardware/pio.h"
#include "hardware/clocks.h"
#include "hardware/sync.h"
#include "hal.h"
#include "picocalc.h"
#include "psram.pio.h"

#define PIN_CS 20
#define PIN_MOSI 2
#define PIN_MISO 3
#define MAX_CHUNK 8

static PIO pio = pio1;
static int sm = -1;
static uint32_t psram_bytes;
static int shift = 8;       /* bits read before the chip's first data bit */
static int chunk = MAX_CHUNK;
static uint32_t pio_div;
static uint8_t id_raw[4];   /* what Read ID returned, for .PSRAM */
static uint8_t id[2];       /* the ID bytes at the measured delay */
static const char *why = "not probed";
static bool stalled;        /* a transfer timed out: the PIO stopped */

/* A transfer takes about 6 us (much longer in an emulator, whose PIO is
 * slow).  If one runs past this, the state machine has stopped: rather than
 * wait for ever with interrupts off, give up on the PSRAM. */
#define XFER_TIMEOUT_US 100000

static void stall(void) {
    stalled = true;
    pio_sm_set_enabled(pio, (uint)sm, false);
    pio_sm_clear_fifos(pio, (uint)sm);
    pio_sm_restart(pio, (uint)sm);
    pio_sm_set_pins_with_mask(pio, (uint)sm, 1u << PIN_CS, 1u << PIN_CS); /* CS high */
    psram_bytes = 0;
    why = "it stopped answering (a transfer timed out)";
}

/* Write ntx bytes, then read nrx bytes, with CS low throughout.  Interrupts
 * are off so the PIO never waits with CS low. */
static void xfer(const uint8_t *tx, int ntx, uint8_t *rx, int nrx) {
    if (stalled) {
        if (nrx) memset(rx, 0xFF, (size_t)nrx);
        return;
    }
    int out = 0, in = 0;
    int total_tx = ntx + 2;
    uint8_t hdr[2] = {(uint8_t)(ntx * 8), (uint8_t)(nrx * 8)};
    uint32_t t0 = time_us_32();
    uint32_t irq = save_and_disable_interrupts();
    while (out < total_tx || in < nrx) {
        if (out < total_tx && !pio_sm_is_tx_fifo_full(pio, sm)) {
            pio->txf[sm] = (uint32_t)(out < 2 ? hdr[out] : tx[out - 2]) << 24;
            out++;
        }
        if (in < nrx && !pio_sm_is_rx_fifo_empty(pio, sm)) rx[in++] = (uint8_t)pio->rxf[sm];
        if (time_us_32() - t0 > XFER_TIMEOUT_US) {
            stall();
            while (in < nrx) rx[in++] = 0xFF;
            break;
        }
    }
    if (nrx == 0 && !stalled) { /* let a write finish clocking out before CS rises */
        while (!pio_sm_is_tx_fifo_empty(pio, sm))
            if (time_us_32() - t0 > XFER_TIMEOUT_US) {
                stall();
                break;
            }
        busy_wait_us_32(1);
    }
    restore_interrupts(irq);
}

/* n bytes starting sh bits into raw */
static void align(const uint8_t *raw, int sh, uint8_t *out, int n) {
    for (int i = 0; i < n; i++) {
        int b = sh + 8 * i, k = b >> 3, s = b & 7;
        out[i] = s ? (uint8_t)(raw[k] << s | raw[k + 1] >> (8 - s)) : raw[k];
    }
}

/* Fast Read: command and address, then the wait byte and the data are all read */
static void read_raw(uint32_t addr, uint8_t *raw, int nraw) {
    uint8_t cmd[4] = {0x0B, (uint8_t)(addr >> 16), (uint8_t)(addr >> 8), (uint8_t)addr};
    xfer(cmd, 4, raw, nraw);
}

uint32_t hal_psram_size(void) { return psram_bytes; }

/* PSRAM-OFF: let GP2, GP3 and GP21 go for other uses (they are on the
 * PicoCalc's side header), keeping the chip deselected with GP20 high. */
static bool released;
static int prog_offset = -1;
bool psram_pins_free(void) { return released; }
int psram_pio_sm(void) { return released ? -1 : sm; } /* on pio1, for .PIO */
int psram_off(void) {
    if (released) return 0;
    if (sm >= 0) {
        pio_sm_set_enabled(pio, (uint)sm, false);
        pio_sm_unclaim(pio, (uint)sm);
        sm = -1;
    }
    if (prog_offset >= 0) {
        pio_remove_program(pio, &psram_spi_program, (uint)prog_offset);
        prog_offset = -1;
    }
    gpio_init(PIN_CS);
    gpio_put(PIN_CS, 1);
    gpio_set_dir(PIN_CS, GPIO_OUT);
    gpio_init(PIN_MOSI);
    gpio_init(PIN_MISO);
    gpio_init(PIN_CS + 1);
    psram_bytes = 0;
    why = "switched off by PSRAM-OFF";
    released = true;
    return 0;
}


static void read_bytes(uint32_t addr, uint8_t *d, uint32_t n) {
    uint8_t raw[MAX_CHUNK + 3];
    while (n) {
        uint32_t k = chunk - (addr % chunk);
        if (k > n) k = n;
        read_raw(addr, raw, (int)k + 2);
        align(raw, shift, d, (int)k);
        addr += k;
        d += k;
        n -= k;
    }
}

static void write_bytes(uint32_t addr, const uint8_t *s, uint32_t n) {
    while (n) {
        uint32_t k = chunk - (addr % chunk);
        if (k > n) k = n;
        uint8_t buf[4 + MAX_CHUNK] = {0x02, (uint8_t)(addr >> 16), (uint8_t)(addr >> 8), (uint8_t)addr};
        memcpy(buf + 4, s, k);
        xfer(buf, 4 + (int)k, NULL, 0);
        addr += k;
        s += k;
        n -= k;
    }
}

void hal_psram_read(uint32_t addr, void *dst, uint32_t n) { read_bytes(addr, dst, n); }
void hal_psram_write(uint32_t addr, const void *src, uint32_t n) { write_bytes(addr, src, n); }

/* ---------------- start-up ---------------- */

static void set_div(uint32_t div) {
    pio_div = div;
    pio_sm_set_clkdiv_int_frac8(pio, (uint)sm, div, 0);
    pio_sm_clkdiv_restart(pio, (uint)sm);
    /* the largest transfer that keeps CS low under 7 us: 48 + 8n clocks for n bytes */
    uint32_t sck_hz = clock_get_hz(clk_sys) / (2 * div);
    chunk = MAX_CHUNK;
    while (chunk > 1 && (uint64_t)(48 + 8 * chunk) * 1000000000ull / sck_hz > 7000) chunk /= 2;
}

/* the delay that turns raw into want, or -1 */
static int find_shift(const uint8_t *raw, const uint8_t *want, int n) {
    for (int s = 0; s <= 15; s++) {
        uint8_t v[MAX_CHUNK];
        align(raw, s, v, n);
        if (!memcmp(v, want, (size_t)n)) return s;
    }
    return -1;
}

static uint32_t mix(uint32_t x) {
    x ^= x >> 16;
    x *= 0x7FEB352Du;
    x ^= x >> 15;
    x *= 0x846CA68Bu;
    return x ^ (x >> 16);
}

/* write and read back varied data in a few places */
static bool data_test(void) {
    static const uint32_t where[] = {0x000000, 0x123450, 0x3FFFE0, 0x5A5A00, 0x7FFFC0};
    uint8_t w[64], r[64];
    for (unsigned j = 0; j < sizeof where / sizeof where[0]; j++) {
        for (int i = 0; i < 64; i++) w[i] = (uint8_t)mix(where[j] + (uint32_t)i * 2654435761u);
        write_bytes(where[j], w, 64);
        for (int pass = 0; pass < 2; pass++) {
            read_bytes(where[j], r, 64);
            if (memcmp(w, r, 64)) return false;
        }
    }
    return true;
}

/* 2, 4 or 8 MB: smaller chips repeat their contents higher up */
static uint32_t find_size(void) {
    uint8_t m[8], r[8];
    memcpy(m, "CFpsram0", 8);
    write_bytes(0, m, 8);
    for (uint32_t sz = 2u << 20; sz < (8u << 20); sz <<= 1) {
        m[7] = (uint8_t)('0' + (sz >> 20));
        write_bytes(sz, m, 8);
        read_bytes(0, r, 8);
        if (!memcmp(r, m, 8)) return sz;
    }
    return 8u << 20;
}

static bool calibrate(uint32_t div) {
    shift = 8;
    set_div(div);
    /* Read ID: 9F and two address bytes; the third address byte is read */
    uint8_t cmd[3] = {0x9F, 0, 0};
    xfer(cmd, 3, id_raw, 4);
    static const uint8_t ap_id[2] = {0x0D, 0x5D}; /* AP Memory, "known good die" */
    int s = find_shift(id_raw, ap_id, 2);
    if (s < 0) { /* another maker: find the delay from data written and read back */
        static const uint8_t pat[4] = {0xA5, 0x3C, 0x0F, 0x96};
        uint8_t raw[4 + 2];
        uint8_t cmd2[4 + 4] = {0x02, 0x00, 0x10, 0x00, 0xA5, 0x3C, 0x0F, 0x96};
        xfer(cmd2, 8, NULL, 0);
        read_raw(0x1000, raw, 6);
        s = find_shift(raw, pat, 4);
        if (s < 0) {
            bool flat = (id_raw[0] == 0x00 || id_raw[0] == 0xFF) && id_raw[1] == id_raw[0] &&
                        id_raw[2] == id_raw[0] && id_raw[3] == id_raw[0];
            why = flat ? "no answer from the chip" : "data written did not read back";
            return false;
        }
    }
    shift = s;
    align(id_raw, s, id, 2);
    if (!data_test()) {
        why = "data test failed";
        return false;
    }
    return true;
}

bool psram_init(void) {
    if (!pio_can_add_program(pio, &psram_spi_program)) {
        why = "no room in PIO1";
        return false;
    }
    uint offset = pio_add_program(pio, &psram_spi_program);
    prog_offset = (int)offset;
    sm = pio_claim_unused_sm(pio, false);
    if (sm < 0) {
        why = "no free PIO1 state machine";
        return false;
    }
    gpio_set_drive_strength(PIN_CS, GPIO_DRIVE_STRENGTH_4MA);
    gpio_set_drive_strength(PIN_CS + 1, GPIO_DRIVE_STRENGTH_4MA);
    gpio_set_drive_strength(PIN_MOSI, GPIO_DRIVE_STRENGTH_4MA);
    /* PIO clock at most 42 MHz: SCK up to 21 MHz */
    uint32_t div = (clock_get_hz(clk_sys) + 41999999u) / 42000000u;
    if (div < 1) div = 1;
    psram_spi_program_init(pio, (uint)sm, offset, div, PIN_CS, PIN_MOSI, PIN_MISO);
    busy_wait_us_32(200); /* CS high for 150 us after power-up */
    uint8_t c = 0x66;     /* reset enable, reset */
    xfer(&c, 1, NULL, 0);
    c = 0x99;
    xfer(&c, 1, NULL, 0);
    busy_wait_us_32(100);
    /* if the answer is marginal at this clock, try a slower one */
    for (int i = 0; i < 2; i++) {
        if (calibrate(i ? div * 3 / 2 : div)) {
            psram_bytes = find_size();
            why = "";
            return true;
        }
    }
    psram_bytes = 0;
    return false;
}

void hal_psram_describe(char *b, size_t n) {
    uint32_t sck = pio_div ? clock_get_hz(clk_sys) / (2 * pio_div) : 0;
    if (psram_bytes)
        snprintf(b, n, "PSRAM %lu MB, ID %02X %02X, SPI %lu.%lu MHz, read delay %+d bits",
                 (unsigned long)(psram_bytes >> 20), id[0], id[1], (unsigned long)(sck / 1000000u),
                 (unsigned long)(sck / 100000u % 10), shift - 8);
    else
        snprintf(b, n, "No PSRAM: %s (Read ID gave %02X %02X %02X %02X)", why, id_raw[0], id_raw[1], id_raw[2],
                 id_raw[3]);
}
