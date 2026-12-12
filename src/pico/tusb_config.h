/*
 * TinyUSB's settings for CalcForth: the serial console (CDC), as
 * pico_stdio_usb has it, and the SD card as a USB drive (MSC) while
 * USB-DRIVE-ON has it shown to the computer (usb_drive.c).
 * SPDX-License-Identifier: MIT
 */
#ifndef CALCFORTH_TUSB_CONFIG_H
#define CALCFORTH_TUSB_CONFIG_H

#define CFG_TUSB_RHPORT0_MODE (OPT_MODE_DEVICE)
#define CFG_TUD_ENDPOINT0_SIZE 64

#define CFG_TUD_CDC 1
#define CFG_TUD_CDC_RX_BUFSIZE 256
#define CFG_TUD_CDC_TX_BUFSIZE 256
#define CFG_TUD_CDC_EP_BUFSIZE 64

#define CFG_TUD_MSC 1
#if PICO_RP2040
#define CFG_TUD_MSC_EP_BUFSIZE 512  /* a sector a transfer: the RP2040's RAM is short */
#else
#define CFG_TUD_MSC_EP_BUFSIZE 4096 /* eight sectors a transfer */
#endif

#define CFG_TUD_HID 0
#define CFG_TUD_MIDI 0
#define CFG_TUD_VENDOR 0

#endif
