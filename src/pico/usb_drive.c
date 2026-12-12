/*
 * The USB port: the serial console, and the SD card as a USB drive.
 *
 * Normally the PicoCalc shows the computer what pico_stdio_usb's own
 * descriptors would: a serial port (CDC) and the interface that lets
 * picotool reset it. USB-DRIVE-ON unmounts the card (CalcForth leaves it
 * alone meanwhile, see fs_lend), and the PicoCalc connects again with a
 * USB drive (mass storage) as well, whose sectors are the card's; the
 * serial port comes back with it. USB-DRIVE-OFF, or the computer ejecting
 * the drive, ends that: the PicoCalc connects again as before and mounts
 * the card. Reads and writes go to the card as the computer asks, from
 * TinyUSB's task in pico_stdio_usb's background interrupt.
 *
 * The descriptors follow the SDK's stdio_usb_descriptors.c (MIT licence,
 * Copyright (c) 2020 Raspberry Pi (Trading) Ltd., (c) 2019 Damien P.
 * George), with the drive's interface added after the reset interface.
 *
 * SPDX-License-Identifier: MIT
 */
#include <string.h>
#include "pico/stdlib.h"
#include "pico/stdio_usb.h"
#include "pico/usb_reset.h"
#include "pico/unique_id.h"
#include "tusb.h"
#include "ff.h"
#include "diskio.h"
#include "forth.h"
#include "picocalc.h"

#define USBD_VID 0x2E8A /* Raspberry Pi, as the SDK's serial port */
#if PICO_RP2040
#define USBD_PID 0x000A
#else
#define USBD_PID 0x0009
#endif

#define USBD_STR_0 0x00
#define USBD_STR_MANUF 0x01
#define USBD_STR_PRODUCT 0x02
#define USBD_STR_SERIAL 0x03
#define USBD_STR_CDC 0x04
#define USBD_STR_RPI_RESET 0x05
#define USBD_STR_MSC 0x06

#define USBD_ITF_CDC 0 /* two interfaces */
#if PICO_ENABLE_USB_RESET_VIA_VENDOR_INTERFACE
#define USBD_ITF_RPI_RESET 2
#define USBD_ITF_MSC 3
#else
#define USBD_ITF_MSC 2
#endif

#define USBD_CDC_EP_CMD 0x81
#define USBD_CDC_EP_OUT 0x02
#define USBD_CDC_EP_IN 0x82
#define USBD_MSC_EP_OUT 0x03
#define USBD_MSC_EP_IN 0x83

#if PICO_ENABLE_USB_RESET_VIA_VENDOR_INTERFACE
#define RESET_LEN TUD_RPI_RESET_DESC_LEN
#else
#define RESET_LEN 0
#endif
#define CFG_LEN (TUD_CONFIG_DESC_LEN + TUD_CDC_DESC_LEN + RESET_LEN)
#define CFG_DRIVE_LEN (CFG_LEN + TUD_MSC_DESC_LEN)

static const tusb_desc_device_t desc_device = {
    .bLength = sizeof(tusb_desc_device_t),
    .bDescriptorType = TUSB_DESC_DEVICE,
#if PICO_ENABLE_USB_RESET_VIA_VENDOR_INTERFACE && PICO_USB_RESET_SUPPORT_MS_OS_20_DESCRIPTOR
    .bcdUSB = 0x0210,
#else
    .bcdUSB = 0x0200,
#endif
    .bDeviceClass = TUSB_CLASS_MISC,
    .bDeviceSubClass = MISC_SUBCLASS_COMMON,
    .bDeviceProtocol = MISC_PROTOCOL_IAD,
    .bMaxPacketSize0 = CFG_TUD_ENDPOINT0_SIZE,
    .idVendor = USBD_VID,
    .idProduct = USBD_PID,
    .bcdDevice = 0x0100,
    .iManufacturer = USBD_STR_MANUF,
    .iProduct = USBD_STR_PRODUCT,
    .iSerialNumber = USBD_STR_SERIAL,
    .bNumConfigurations = 1,
};

#if PICO_ENABLE_USB_RESET_VIA_VENDOR_INTERFACE
#define ITFS 3
#else
#define ITFS 2
#endif

static const uint8_t desc_cfg[CFG_LEN] = {
    TUD_CONFIG_DESCRIPTOR(1, ITFS, USBD_STR_0, CFG_LEN, 0, 250),
    TUD_CDC_DESCRIPTOR(USBD_ITF_CDC, USBD_STR_CDC, USBD_CDC_EP_CMD, 8, USBD_CDC_EP_OUT, USBD_CDC_EP_IN, 64),
#if PICO_ENABLE_USB_RESET_VIA_VENDOR_INTERFACE
    TUD_RPI_RESET_DESCRIPTOR(USBD_ITF_RPI_RESET, USBD_STR_RPI_RESET),
#endif
};

static const uint8_t desc_cfg_drive[CFG_DRIVE_LEN] = {
    TUD_CONFIG_DESCRIPTOR(1, ITFS + 1, USBD_STR_0, CFG_DRIVE_LEN, 0, 250),
    TUD_CDC_DESCRIPTOR(USBD_ITF_CDC, USBD_STR_CDC, USBD_CDC_EP_CMD, 8, USBD_CDC_EP_OUT, USBD_CDC_EP_IN, 64),
#if PICO_ENABLE_USB_RESET_VIA_VENDOR_INTERFACE
    TUD_RPI_RESET_DESCRIPTOR(USBD_ITF_RPI_RESET, USBD_STR_RPI_RESET),
#endif
    TUD_MSC_DESCRIPTOR(USBD_ITF_MSC, USBD_STR_MSC, USBD_MSC_EP_OUT, USBD_MSC_EP_IN, 64),
};

static char serial_str[PICO_UNIQUE_BOARD_ID_SIZE_BYTES * 2 + 1];
static const char *const desc_str[] = {
    [USBD_STR_MANUF] = "Raspberry Pi",
    [USBD_STR_PRODUCT] = "Pico",
    [USBD_STR_SERIAL] = serial_str,
    [USBD_STR_CDC] = "Board CDC",
    [USBD_STR_RPI_RESET] = "Reset",
    [USBD_STR_MSC] = "PicoCalc SD card",
};

/* 0 the console only; 1 the drive shown; 2 the computer is using it; 3 ejected */
static volatile int drive;

const uint8_t *tud_descriptor_device_cb(void) { return (const uint8_t *)&desc_device; }

const uint8_t *tud_descriptor_configuration_cb(uint8_t index) {
    (void)index;
    return drive ? desc_cfg_drive : desc_cfg;
}

const uint16_t *tud_descriptor_string_cb(uint8_t index, uint16_t langid) {
    (void)langid;
    static uint16_t s[32];
    if (!serial_str[0]) pico_get_unique_board_id_string(serial_str, sizeof serial_str);
    uint8_t len;
    if (index == 0) {
        s[1] = 0x0409;
        len = 1;
    } else {
        if (index >= sizeof desc_str / sizeof desc_str[0] || !desc_str[index]) return NULL;
        const char *str = desc_str[index];
        for (len = 0; len < 31 && str[len]; len++) s[1 + len] = (uint8_t)str[len];
    }
    s[0] = (uint16_t)((TUSB_DESC_STRING << 8) | (2 * len + 2));
    return s;
}

/* ---------------------------------------------------------------- the drive */

void tud_msc_inquiry_cb(uint8_t lun, uint8_t vendor_id[8], uint8_t product_id[16], uint8_t product_rev[4]) {
    (void)lun;
    memcpy(vendor_id, "PicoCalc", 8);
    memcpy(product_id, "SD card         ", 16);
    memcpy(product_rev, "1.3 ", 4);
}

bool tud_msc_test_unit_ready_cb(uint8_t lun) {
    if (drive == 0 || drive == 3 || (disk_status(0) & STA_NOINIT)) {
        tud_msc_set_sense(lun, SCSI_SENSE_NOT_READY, 0x3A, 0x00); /* medium not present */
        return false;
    }
    if (drive == 1) drive = 2;
    return true;
}

void tud_msc_capacity_cb(uint8_t lun, uint32_t *block_count, uint16_t *block_size) {
    (void)lun;
    LBA_t n = 0;
    if (disk_ioctl(0, GET_SECTOR_COUNT, &n) != RES_OK) n = 0;
    *block_count = (uint32_t)n;
    *block_size = 512;
}

bool tud_msc_start_stop_cb(uint8_t lun, uint8_t power_condition, bool start, bool load_eject) {
    (void)lun;
    (void)power_condition;
    if (load_eject && !start && drive) {
        disk_ioctl(0, CTRL_SYNC, NULL);
        drive = 3;
    }
    return true;
}

bool tud_msc_is_writable_cb(uint8_t lun) {
    (void)lun;
    return true;
}

/* whole sectors; TinyUSB asks for its buffer's worth at a time (a sector on the RP2040, eight on the RP2350), from a sector's start */
int32_t tud_msc_read10_cb(uint8_t lun, uint32_t lba, uint32_t offset, void *buffer, uint32_t bufsize) {
    (void)lun;
    if (drive == 0 || drive == 3 || offset || bufsize % 512) return -1;
    return disk_read(0, buffer, lba, bufsize / 512) == RES_OK ? (int32_t)bufsize : -1;
}

int32_t tud_msc_write10_cb(uint8_t lun, uint32_t lba, uint32_t offset, uint8_t *buffer, uint32_t bufsize) {
    (void)lun;
    if (drive == 0 || drive == 3 || offset || bufsize % 512) return -1;
    return disk_write(0, buffer, lba, bufsize / 512) == RES_OK ? (int32_t)bufsize : -1;
}

int32_t tud_msc_scsi_cb(uint8_t lun, uint8_t const scsi_cmd[16], void *buffer, uint16_t bufsize) {
    (void)buffer;
    (void)bufsize;
    switch (scsi_cmd[0]) {
    case 0x1E: /* PREVENT ALLOW MEDIUM REMOVAL */
        return 0;
    case 0x35: /* SYNCHRONIZE CACHE */
        disk_ioctl(0, CTRL_SYNC, NULL);
        return 0;
    default:
        tud_msc_set_sense(lun, SCSI_SENSE_ILLEGAL_REQUEST, 0x20, 0x00);
        return -1;
    }
}

/* ---------------------------------------------------------------- USB-DRIVE-ON and -OFF */

static void reconnect(int state) {
    tud_disconnect();
    sleep_ms(300); /* long enough for the computer to see it go */
    drive = state;
    tud_connect();
}

int usb_drive_on(void) {
    if (drive) return 0;
    if (!tud_inited() || !tud_connected()) return ERR_UNSUPPORTED; /* no computer on the Pico's USB port */
    fs_lend(true);
    if ((disk_status(0) & STA_NOINIT) && (disk_initialize(0) & STA_NOINIT)) {
        fs_lend(false);
        return ERR_NO_MEDIA;
    }
    reconnect(1);
    return 0;
}

void usb_drive_off(void) {
    if (!drive) return;
    disk_ioctl(0, CTRL_SYNC, NULL);
    reconnect(0);
    fs_lend(false);
}

int usb_drive_state(void) { return drive; }
