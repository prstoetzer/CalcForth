/*
 * ST7365P SPI bus for the PicoCalc LCD (SPI1, DMA for pixel data).
 *
 *   GP10 SCK  GP11 MOSI  GP12 MISO  GP13 CS  GP14 D/C  GP15 RESET
 *
 * SPDX-License-Identifier: MIT
 */
#include "pico/stdlib.h"
#include "hardware/spi.h"
#include "hardware/dma.h"
#include "hardware/gpio.h"
#include "hal.h"

#define LCD_SPI spi1
#define PIN_SCK 10
#define PIN_MOSI 11
#define PIN_MISO 12
#define PIN_CS 13
#define PIN_DC 14
#define PIN_RST 15
/* The ST7365P is specified up to 62.5 MHz.  An RP2040 at 125 MHz reaches
 * exactly that; an RP2350 at 150 MHz gets 37.5 MHz (the next step below
 * 75 MHz).  LCD-MHZ changes it at run time for panels that cope with more. */
#define LCD_BAUD 62500000

static uint lcd_baud = LCD_BAUD;

static int dma_ch = -1;
static dma_channel_config dma_cfg;
static bool in_ramwr;

static inline void wait_idle(void) {
    while (spi_is_busy(LCD_SPI)) tight_loop_contents();
}

uint lcd_bus_set_mhz(uint mhz) {
    if (mhz < 1) mhz = 1;
    if (mhz > 100) mhz = 100;
    if (in_ramwr) lcd_bus_end();
    wait_idle();
    lcd_baud = spi_set_baudrate(LCD_SPI, mhz * 1000000u);
    return lcd_baud;
}

uint lcd_bus_set_khz(uint khz) {
    if (khz < 1000) khz = 1000;
    if (khz > 100000) khz = 100000;
    if (in_ramwr) lcd_bus_end();
    wait_idle();
    lcd_baud = spi_set_baudrate(LCD_SPI, khz * 1000u);
    return lcd_baud;
}

uint lcd_bus_get_hz(void) { return lcd_baud; }

bool lcd_bus_init(void) {
    lcd_baud = spi_init(LCD_SPI, LCD_BAUD);
    spi_set_format(LCD_SPI, 8, SPI_CPOL_0, SPI_CPHA_0, SPI_MSB_FIRST);
    gpio_set_function(PIN_SCK, GPIO_FUNC_SPI);
    gpio_set_function(PIN_MOSI, GPIO_FUNC_SPI);
    gpio_set_function(PIN_MISO, GPIO_FUNC_SPI);
    gpio_init(PIN_CS);
    gpio_set_dir(PIN_CS, GPIO_OUT);
    gpio_put(PIN_CS, 1);
    gpio_init(PIN_DC);
    gpio_set_dir(PIN_DC, GPIO_OUT);
    gpio_put(PIN_DC, 1);
    gpio_init(PIN_RST);
    gpio_set_dir(PIN_RST, GPIO_OUT);
    gpio_put(PIN_RST, 1);
    sleep_ms(5);
    gpio_put(PIN_RST, 0);
    sleep_us(20);
    gpio_put(PIN_RST, 1);
    sleep_ms(120);
    dma_ch = dma_claim_unused_channel(true);
    dma_cfg = dma_channel_get_default_config(dma_ch);
    channel_config_set_transfer_data_size(&dma_cfg, DMA_SIZE_16);
    channel_config_set_dreq(&dma_cfg, spi_get_dreq(LCD_SPI, true));
    channel_config_set_write_increment(&dma_cfg, false);
    return true;
}

void lcd_bus_cmd(uint8_t cmd, const uint8_t *data, int n) {
    if (in_ramwr) lcd_bus_end();
    wait_idle();
    gpio_put(PIN_DC, 0);
    gpio_put(PIN_CS, 0);
    spi_write_blocking(LCD_SPI, &cmd, 1);
    gpio_put(PIN_DC, 1);
    if (n > 0) spi_write_blocking(LCD_SPI, data, (size_t)n);
    gpio_put(PIN_CS, 1);
}

static void begin_pixels(void) {
    if (!in_ramwr) {
        wait_idle();
        spi_set_format(LCD_SPI, 16, SPI_CPOL_0, SPI_CPHA_0, SPI_MSB_FIRST);
        gpio_put(PIN_DC, 1);
        gpio_put(PIN_CS, 0);
        in_ramwr = true;
    }
}

static void dma_run(const void *src, int n, bool inc) {
    channel_config_set_read_increment(&dma_cfg, inc);
    dma_channel_configure(dma_ch, &dma_cfg, &spi_get_hw(LCD_SPI)->dr, src, (uint32_t)n, true);
    dma_channel_wait_for_finish_blocking(dma_ch);
}

void lcd_bus_pixels(const uint16_t *px, int n) {
    if (n <= 0) return;
    begin_pixels();
    if (n < 8)
        spi_write16_blocking(LCD_SPI, px, (size_t)n);
    else
        dma_run(px, n, true);
}

void lcd_bus_fill(uint16_t color, int n) {
    static uint16_t c;
    if (n <= 0) return;
    begin_pixels();
    c = color;
    while (n > 0) {
        int k = n > 65535 ? 65535 : n;
        dma_run(&c, k, false);
        n -= k;
    }
}

void lcd_bus_end(void) {
    if (!in_ramwr) return;
    wait_idle();
    /* drain anything the SPI received while transmitting */
    while (spi_is_readable(LCD_SPI)) (void)spi_get_hw(LCD_SPI)->dr;
    spi_get_hw(LCD_SPI)->icr = SPI_SSPICR_RORIC_BITS;
    gpio_put(PIN_CS, 1);
    spi_set_format(LCD_SPI, 8, SPI_CPOL_0, SPI_CPHA_0, SPI_MSB_FIRST);
    in_ramwr = false;
}

bool lcd_bus_read(uint8_t cmd, uint8_t *out, int n, int dummy_bits) {
    if (in_ramwr) lcd_bus_end();
    wait_idle();
    spi_set_baudrate(LCD_SPI, 6000000);
    gpio_put(PIN_DC, 0);
    gpio_put(PIN_CS, 0);
    spi_write_blocking(LCD_SPI, &cmd, 1);
    gpio_put(PIN_DC, 1);
    uint8_t d;
    for (int i = 0; i < (dummy_bits + 7) / 8; i++) spi_read_blocking(LCD_SPI, 0, &d, 1);
    spi_read_blocking(LCD_SPI, 0, out, (size_t)n);
    gpio_put(PIN_CS, 1);
    spi_set_baudrate(LCD_SPI, lcd_baud);
    return true;
}
