/*
 * PicoCalc PSRAM (8 MB, SPI mode) through PIO1.
 *   GP20 CS  GP21 SCK  GP2 MOSI (SIO0)  GP3 MISO (SIO1)
 *
 * Transfers are split into 16-byte, 16-byte-aligned pieces: this keeps
 * each chip-select pulse far below the 8 us refresh limit and never
 * crosses a 1 KB page.
 *
 * SPDX-License-Identifier: MIT
 */
#include <string.h>
#include "pico/stdlib.h"
#include "hardware/pio.h"
#include "hardware/clocks.h"
#include "hal.h"
#include "picocalc.h"
#include "psram.pio.h"

#define PIN_CS 20
#define PIN_MOSI 2
#define PIN_MISO 3
#define CHUNK 16

static PIO pio = pio1;
static int sm = -1;
static uint32_t psram_bytes;

static void xfer(const uint8_t *tx, int ntx, uint8_t *rx, int nrx) {
    int out = 0, in = 0;
    int total_tx = ntx + 2;
    uint8_t hdr[2] = {(uint8_t)(ntx * 8), (uint8_t)(nrx * 8)};
    while (out < total_tx || in < nrx) {
        if (out < total_tx && !pio_sm_is_tx_fifo_full(pio, sm)) {
            pio->txf[sm] = (uint32_t)(out < 2 ? hdr[out] : tx[out - 2]) << 24;
            out++;
        }
        if (in < nrx && !pio_sm_is_rx_fifo_empty(pio, sm)) rx[in++] = (uint8_t)pio->rxf[sm];
    }
    /* wait for a write-only transaction to finish clocking out */
    if (nrx == 0) {
        while (!pio_sm_is_tx_fifo_empty(pio, sm)) tight_loop_contents();
        busy_wait_us_32(1);
    }
}

bool psram_init(void) {
    uint offset;
    if (!pio_can_add_program(pio, &psram_spi_program)) return false;
    offset = pio_add_program(pio, &psram_spi_program);
    sm = pio_claim_unused_sm(pio, false);
    if (sm < 0) return false;
    gpio_set_drive_strength(PIN_CS, GPIO_DRIVE_STRENGTH_4MA);
    gpio_set_drive_strength(PIN_CS + 1, GPIO_DRIVE_STRENGTH_4MA);
    gpio_set_drive_strength(PIN_MOSI, GPIO_DRIVE_STRENGTH_4MA);
    /* keep SCK at or below about 62 MHz */
    float div = (float)clock_get_hz(clk_sys) / 125000000.0f;
    if (div < 1.0f) div = 1.0f;
    psram_spi_program_init(pio, (uint)sm, offset, div, PIN_CS, PIN_MOSI, PIN_MISO);
    /* reset enable / reset */
    uint8_t c = 0x66;
    xfer(&c, 1, NULL, 0);
    c = 0x99;
    xfer(&c, 1, NULL, 0);
    busy_wait_us_32(100);
    /* read ID: 9F + 3 address bytes, then MFID, KGD */
    uint8_t cmd[4] = {0x9F, 0, 0, 0}, id[2] = {0, 0};
    xfer(cmd, 4, id, 2);
    psram_bytes = (id[0] == 0x0D && id[1] == 0x5D) ? (8u << 20) : 0;
    /* some parts report other IDs; fall back to a write/read probe */
    if (!psram_bytes) {
        uint8_t w[CHUNK], r[CHUNK];
        for (int i = 0; i < CHUNK; i++) w[i] = (uint8_t)(0xA5 ^ (i * 37));
        psram_bytes = 8u << 20;
        hal_psram_write(0x123450, w, CHUNK);
        hal_psram_read(0x123450, r, CHUNK);
        if (memcmp(w, r, CHUNK) != 0) psram_bytes = 0;
    }
    return psram_bytes != 0;
}

uint32_t hal_psram_size(void) { return psram_bytes; }

void hal_psram_read(uint32_t addr, void *dst, uint32_t n) {
    uint8_t *d = dst;
    while (n) {
        uint32_t k = CHUNK - (addr % CHUNK);
        if (k > n) k = n;
        uint8_t cmd[5] = {0x0B, (uint8_t)(addr >> 16), (uint8_t)(addr >> 8), (uint8_t)addr, 0};
        xfer(cmd, 5, d, (int)k);
        addr += k;
        d += k;
        n -= k;
    }
}

void hal_psram_write(uint32_t addr, const void *src, uint32_t n) {
    const uint8_t *s = src;
    while (n) {
        uint32_t k = CHUNK - (addr % CHUNK);
        if (k > n) k = n;
        uint8_t buf[4 + CHUNK] = {0x02, (uint8_t)(addr >> 16), (uint8_t)(addr >> 8), (uint8_t)addr};
        memcpy(buf + 4, s, k);
        xfer(buf, 4 + (int)k, NULL, 0);
        addr += k;
        s += k;
        n -= k;
    }
}
