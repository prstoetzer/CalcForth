/*
 * PicoCalc SD card (SPI0) block driver and FatFs disk I/O glue.
 *
 *   GP16 MISO  GP17 CS  GP18 SCK  GP19 MOSI  GP22 card detect (low = card)
 *
 * SPDX-License-Identifier: MIT
 */
#include <string.h>
#include "pico/stdlib.h"
#include "hardware/spi.h"
#include "hardware/gpio.h"
#include "ff.h"
#include "diskio.h"
#include "picocalc.h"

#define SD_SPI spi0
#define SD_MISO 16
#define SD_CS 17
#define SD_SCK 18
#define SD_MOSI 19
#define SD_DET 22

static bool sd_ok;
static bool is_sdhc;
static uint32_t sectors;

static inline void cs_low(void) { gpio_put(SD_CS, 0); }
static inline void cs_high(void) { gpio_put(SD_CS, 1); }

static uint8_t xfer(uint8_t b) {
    uint8_t r;
    spi_write_read_blocking(SD_SPI, &b, &r, 1);
    return r;
}

static void spi_read(uint8_t *dst, size_t n) {
    memset(dst, 0xFF, n);
    spi_write_read_blocking(SD_SPI, dst, dst, n);
}

static bool wait_ready(uint32_t ms) {
    uint64_t end = time_us_64() + (uint64_t)ms * 1000;
    do {
        if (xfer(0xFF) == 0xFF) return true;
    } while (time_us_64() < end);
    return false;
}

static void deselect(void) {
    cs_high();
    xfer(0xFF);
}

static bool select_card(void) {
    cs_low();
    xfer(0xFF);
    if (wait_ready(500)) return true;
    deselect();
    return false;
}

static uint8_t send_cmd(uint8_t cmd, uint32_t arg) {
    if (cmd & 0x80) { /* ACMD */
        cmd &= 0x7F;
        uint8_t r = send_cmd(55, 0);
        if (r > 1) return r;
    }
    if (cmd != 12) {
        deselect();
        if (!select_card()) return 0xFF;
    }
    uint8_t pkt[6] = {(uint8_t)(0x40 | cmd), (uint8_t)(arg >> 24), (uint8_t)(arg >> 16), (uint8_t)(arg >> 8),
                      (uint8_t)arg, 0x01};
    if (cmd == 0) pkt[5] = 0x95;
    if (cmd == 8) pkt[5] = 0x87;
    spi_write_blocking(SD_SPI, pkt, 6);
    if (cmd == 12) xfer(0xFF);
    uint8_t r;
    int n = 10;
    do
        r = xfer(0xFF);
    while ((r & 0x80) && --n);
    return r;
}

bool sd_present(void) { return !gpio_get(SD_DET); }

static bool rx_block(uint8_t *buf, size_t n) {
    uint8_t token;
    uint64_t end = time_us_64() + 200000;
    do
        token = xfer(0xFF);
    while (token == 0xFF && time_us_64() < end);
    if (token != 0xFE) return false;
    spi_read(buf, n);
    xfer(0xFF);
    xfer(0xFF);
    return true;
}

static bool tx_block(const uint8_t *buf, uint8_t token) {
    if (!wait_ready(500)) return false;
    xfer(token);
    if (token == 0xFD) return true;
    spi_write_blocking(SD_SPI, buf, 512);
    xfer(0xFF);
    xfer(0xFF);
    return (xfer(0xFF) & 0x1F) == 0x05;
}

void sd_pins_init(void) {
    gpio_init(SD_CS);
    gpio_set_dir(SD_CS, GPIO_OUT);
    gpio_put(SD_CS, 1);
    gpio_init(SD_DET);
    gpio_set_dir(SD_DET, GPIO_IN);
    gpio_pull_up(SD_DET);
    spi_init(SD_SPI, 400000);
    spi_set_format(SD_SPI, 8, SPI_CPOL_0, SPI_CPHA_0, SPI_MSB_FIRST);
    gpio_set_function(SD_MISO, GPIO_FUNC_SPI);
    gpio_set_function(SD_SCK, GPIO_FUNC_SPI);
    gpio_set_function(SD_MOSI, GPIO_FUNC_SPI);
    gpio_pull_up(SD_MISO);
}

static bool sd_init(void) {
    sd_ok = false;
    if (!sd_present()) return false;
    spi_set_baudrate(SD_SPI, 400000);
    cs_high();
    for (int i = 0; i < 10; i++) xfer(0xFF);
    uint8_t r = 0xFF;
    for (int i = 0; i < 10 && r != 1; i++) {
        r = send_cmd(0, 0);
        if (r != 1) sleep_ms(10);
    }
    if (r != 1) {
        deselect();
        return false;
    }
    uint8_t ocr[4];
    bool v2 = false;
    if (send_cmd(8, 0x1AA) == 1) {
        spi_read(ocr, 4);
        if (ocr[2] != 0x01 || ocr[3] != 0xAA) {
            deselect();
            return false;
        }
        v2 = true;
    }
    uint64_t end = time_us_64() + 1000000;
    do {
        r = send_cmd(0x80 | 41, v2 ? 0x40000000 : 0);
    } while (r != 0 && time_us_64() < end);
    if (r != 0) {
        deselect();
        return false;
    }
    is_sdhc = false;
    if (v2 && send_cmd(58, 0) == 0) {
        spi_read(ocr, 4);
        is_sdhc = (ocr[0] & 0x40) != 0;
    }
    if (!is_sdhc) send_cmd(16, 512);
    /* capacity from the CSD */
    uint8_t csd[16];
    sectors = 0;
    if (send_cmd(9, 0) == 0 && rx_block(csd, 16)) {
        if ((csd[0] >> 6) == 1) {
            uint32_t c_size = ((uint32_t)(csd[7] & 0x3F) << 16) | ((uint32_t)csd[8] << 8) | csd[9];
            sectors = (c_size + 1) << 10;
        } else {
            uint32_t n = (csd[5] & 15) + ((csd[10] & 128) >> 7) + ((csd[9] & 3) << 1) + 2;
            uint32_t c_size = ((uint32_t)(csd[8] >> 6)) + ((uint32_t)csd[7] << 2) + ((uint32_t)(csd[6] & 3) << 10) + 1;
            sectors = c_size << (n - 9);
        }
    }
    deselect();
    spi_set_baudrate(SD_SPI, 25000000);
    sd_ok = true;
    return true;
}

/* ---------------- FatFs disk I/O ---------------- */
DSTATUS disk_status(BYTE pdrv) {
    if (pdrv) return STA_NOINIT;
    if (!sd_present()) return STA_NODISK | STA_NOINIT;
    return sd_ok ? 0 : STA_NOINIT;
}

DSTATUS disk_initialize(BYTE pdrv) {
    if (pdrv) return STA_NOINIT;
    if (!sd_init()) return STA_NOINIT | (sd_present() ? 0 : STA_NODISK);
    return 0;
}

DRESULT disk_read(BYTE pdrv, BYTE *buff, LBA_t sector, UINT count) {
    if (pdrv || !count) return RES_PARERR;
    if (!sd_ok) return RES_NOTRDY;
    uint32_t addr = is_sdhc ? (uint32_t)sector : (uint32_t)sector * 512;
    if (count == 1) {
        if (send_cmd(17, addr) == 0 && rx_block(buff, 512)) count = 0;
    } else if (send_cmd(18, addr) == 0) {
        do {
            if (!rx_block(buff, 512)) break;
            buff += 512;
        } while (--count);
        send_cmd(12, 0);
    }
    deselect();
    return count ? RES_ERROR : RES_OK;
}

DRESULT disk_write(BYTE pdrv, const BYTE *buff, LBA_t sector, UINT count) {
    if (pdrv || !count) return RES_PARERR;
    if (!sd_ok) return RES_NOTRDY;
    uint32_t addr = is_sdhc ? (uint32_t)sector : (uint32_t)sector * 512;
    if (count == 1) {
        if (send_cmd(24, addr) == 0 && tx_block(buff, 0xFE)) count = 0;
    } else {
        send_cmd(0x80 | 23, count);
        if (send_cmd(25, addr) == 0) {
            do {
                if (!tx_block(buff, 0xFC)) break;
                buff += 512;
            } while (--count);
            if (!tx_block(NULL, 0xFD)) count = 1;
        }
    }
    deselect();
    return count ? RES_ERROR : RES_OK;
}

DRESULT disk_ioctl(BYTE pdrv, BYTE cmd, void *buff) {
    if (pdrv) return RES_PARERR;
    if (!sd_ok) return RES_NOTRDY;
    switch (cmd) {
    case CTRL_SYNC: {
        bool ok = select_card();
        deselect();
        return ok ? RES_OK : RES_ERROR;
    }
    case GET_SECTOR_COUNT:
        *(LBA_t *)buff = sectors;
        return RES_OK;
    case GET_SECTOR_SIZE:
        *(WORD *)buff = 512;
        return RES_OK;
    case GET_BLOCK_SIZE:
        *(DWORD *)buff = 128;
        return RES_OK;
    }
    return RES_PARERR;
}

DWORD get_fattime(void) {
    int s, m, h, d, mo, y;
    extern void hal_get_time(int *, int *, int *, int *, int *, int *);
    hal_get_time(&s, &m, &h, &d, &mo, &y);
    if (y < 1980) y = 1980;
    return ((DWORD)(y - 1980) << 25) | ((DWORD)mo << 21) | ((DWORD)d << 16) | ((DWORD)h << 11) |
           ((DWORD)m << 5) | ((DWORD)s >> 1);
}
