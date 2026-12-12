/* CalcForth PicoCalc port internals.  SPDX-License-Identifier: MIT */
#ifndef PICOCALC_H
#define PICOCALC_H
#include <stdint.h>
#include <stdbool.h>

/* sdcard.c */
void sd_pins_init(void);
bool sd_present(void);

/* keyboard.c (STM32 "south bridge" on I2C1) */
void kbd_init(void);
void kbd_service(void);
bool kbd_present(void);
bool kbd_wait(uint32_t ms);
void kbd_quiesce(void);  /* before a reset: let a transfer on the wire finish */
void kbd_report(void);   /* .KBD */
bool kbd_any_down(void);
int  sb_read_reg(uint8_t reg);             /* blocking: returns byte 1, or -1 */
void audio_core1_park(bool park);           /* flash writes: the mixer's core waits in RAM */
void fs_lend(bool to_usb);                 /* the card as a USB drive: not mounted here meanwhile */
int  kbd_bios_type(void);                   /* 0 ClockworkPi's BIOS, 0xCA JackCarterSmith's, -1 none */
bool kbd_rtc_get(int64_t *utc);             /* the custom BIOS's clock */
int  kbd_rtc_set(int64_t utc);
int  sb_write_reg(uint8_t reg, uint8_t v); /* blocking */

/* audio.c */
void audio_init(void);

/* psram.c */
bool psram_init(void);

/* uart / usb serial (hal_pico.c) */
void serial_init(void);
void serial_service(void);

/* hal_pico.c: keep the clock and time zone across the next reset */
void pico_save_time(void);

/* fault.c */
void fault_init(void);
#endif
