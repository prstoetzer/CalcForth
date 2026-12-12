/*
 * CalcForth hardware abstraction layer.
 * Implemented by src/pico (PicoCalc) and src/host (Linux test build).
 *
 * SPDX-License-Identifier: MIT
 */
#ifndef HAL_H
#define HAL_H

#include <stdint.h>
#include <stdbool.h>
#include <stddef.h>
#include "forth.h"

/* ---- system ---- */
uint64_t hal_us(void);                 /* microseconds since boot */
void hal_poll(void);                   /* background service (keyboard, serial) */
void hal_idle(void);                   /* called while waiting for input */
void hal_bye(void) __attribute__((noreturn));
void hal_fatal(const char *msg) __attribute__((noreturn));
void hal_reboot(bool to_bootsel);
const char *hal_platform_name(void);
const char *hal_firmware_name(void);   /* this build's file in a release */
void hal_delay_us(uint32_t us);
void hal_beep(void);
bool hal_interactive(void);            /* true if a human is typing */
bool hal_read_line(char *buf, cell max, cell *len); /* non-interactive input */

/* ---- serial (UART / USB CDC on the Pico, stdout on host) ---- */
void hal_serial_putc(int c);
void hal_serial_flush(void);
void hal_serial_raw(const uint8_t *p, int n); /* bytes to the console's links unchanged (CONSOLE-PORT) */
void hal_port_mode(bool on);           /* CONSOLE-PORT opened or closed */
void hal_port_wait(void);              /* a moment's pause while it waits for a byte */
extern bool serial_echo;               /* mirror console output to serial */
extern bool serial_raw;                /* ... byte for byte, without CR LF or UTF-8 (TERMINAL-MODE) */

/* ---- console hooks ---- */
int  hal_console_cols(void);
int  hal_console_rows(void);
void hal_console_error_color(bool on);
void hal_prompt_hook(void);
void hal_error_hook(cell code);

/* ---- LCD bus (ST7365P) ---- */
bool lcd_bus_init(void);
void lcd_bus_cmd(uint8_t cmd, const uint8_t *data, int n);
void lcd_bus_pixels(const uint16_t *px, int n);   /* after RAMWR */
void lcd_bus_fill(uint16_t color, int n);         /* after RAMWR */
void lcd_bus_end(void);                           /* finish a RAMWR */
bool lcd_bus_read(uint8_t cmd, uint8_t *out, int n, int dummy_bits);

/* ---- southbridge (keyboard controller) ---- */
int  hal_battery(void);                /* percent | 0x80 if charging, -1 unknown */
int  hal_backlight(int level);         /* set LCD backlight 0..255 (-1: read only) */
int  hal_kbd_backlight(int level);     /* set keyboard backlight */
bool hal_power_off(int delay_s);
int  hal_bios_version(void);
bool hal_key_down(int code);           /* is the key currently held */

/* ---- settings kept by OPTION (options.c): flash on the Pico, a file on the host ---- */
bool hal_options_read(void *buf, size_t n);         /* false: nothing saved */
int  hal_options_write(const void *buf, size_t n);  /* 0, or a THROW code */
int  hal_cpu_mhz(void);                 /* the processor's speed now; 0 if it cannot be set */
int  hal_cpu_mhz_standard(void);
int  hal_cpu_mhz_max(void);
bool hal_cpu_mhz_possible(int mhz);     /* can the clock make exactly this many MHz? */
int  hal_cpu_mhz_refused(void);         /* a saved speed this start would not use, else 0 */
void hal_lcd_khz(uint32_t khz);         /* the screen's SPI clock */
void hal_serial_baud(uint32_t baud);    /* UART0 */
void hal_usb_echo(bool on);             /* mirror output to the USB serial port */

/* ---- audio ---- */
void hal_tone(uint32_t freq_l, uint32_t freq_r, int volume); /* 0 = silence */

/* ---- GPIO / ADC ---- */
void hal_gpio_mode(int pin, int mode); /* 0 in, 1 out, 2 pullup, 3 pulldown */
void hal_gpio_put(int pin, int v);
int  hal_gpio_get(int pin);
int  hal_adc_read(int channel);
void hal_led(int on);

/* ---- PSRAM ---- */
uint32_t hal_psram_size(void);
void hal_psram_describe(char *buf, size_t n); /* one line for .PSRAM */
void hal_psram_read(uint32_t addr, void *dst, uint32_t n);
void hal_psram_write(uint32_t addr, const void *src, uint32_t n);

/* ---- file system ---- */
#define FS_READ 1
#define FS_WRITE 2
#define FS_CREATE 4
#define FS_TRUNC 8
typedef struct {
    bool exists, is_dir;
    uint64_t size;
    uint32_t mtime;       /* FAT date<<16 | time */
} fs_stat_t;
typedef struct {
    char name[256];
    bool is_dir;
    uint64_t size;
    uint32_t mtime;
} fs_dirent_t;

bool fs_ready(void);                    /* mount if needed */
int  fs_open(const char *path, int mode, void **h);
int  fs_close(void *h);
int  fs_read(void *h, void *buf, uint32_t n, uint32_t *got);
int  fs_write(void *h, const void *buf, uint32_t n, uint32_t *put);
int  fs_seek(void *h, uint64_t pos);
uint64_t fs_tell(void *h);
uint64_t fs_size(void *h);
int  fs_truncate(void *h, uint64_t size);
int  fs_flush(void *h);
int  fs_delete(const char *path);
int  fs_rename(const char *from, const char *to);
int  fs_stat(const char *path, fs_stat_t *st);
int  fs_mkdir(const char *path);
int  fs_rmdir(const char *path);
int  fs_chdir(const char *path);
int  fs_getcwd(char *buf, int n);
int  fs_free(uint64_t *free_bytes, uint64_t *total_bytes);
void *fs_opendir(const char *path);
bool fs_readdir(void *d, fs_dirent_t *e);
void fs_closedir(void *d);
int  fs_mount(bool mount);
const char *fs_label(void);

/* ---- time of day (local time and time zones are in clock.c) ---- */
int64_t hal_utc_us(void);               /* unix time, microseconds */
void hal_set_utc_us(int64_t us);        /* set the clock */
int  hal_usb_drive(bool on);            /* the SD card as a USB drive, or not: 0 or an ior */
int  hal_usb_drive_state(void);         /* 0 not, 1 shown, 2 the computer has it, 3 ejected */
bool hal_time_valid(void);              /* has the clock been set? */
int  hal_tz_default(int64_t utc);       /* offset before TIMEZONE or TZ, seconds east of UTC */
void hal_tz_changed(void);              /* TIMEZONE or TZ changed: keep it across REBOOT */

/* ---- files (words_file.c) ---- */
void hal_file_close_fid(cell fid);

/* File ids can also stand for byte streams such as network connections,
 * so READ-FILE, READ-LINE, WRITE-FILE, INCLUDE-FILE ... work on them. */
typedef struct stream_ops {
    /* wait for at least one byte; *got = 0 means the stream has ended */
    int (*read)(void *h, void *buf, uint32_t n, uint32_t *got);
    int (*write)(void *h, const void *buf, uint32_t n);
    int (*flush)(void *h);
    int (*close)(void *h);
    /* optional (NULL: not offered): how long read waits for its first byte,
     * 0 for ever; and how many bytes can be read without waiting, -1 once the
     * stream has ended and all has been read */
    int (*timeout)(void *h, uint32_t ms);
    int (*available)(void *h);
} stream_ops_t;
int file_open_stream(const stream_ops_t *ops, void *h, cell *fid);
void *file_stream(cell fid, const stream_ops_t *ops); /* h, or NULL if fid is something else */
cell file_stream_buffered(cell fid);  /* bytes read ahead and not handed out yet */
int file_read(cell fid, void *dst, cell n, cell *got);
void file_stream_discard(cell fid);   /* forget them */
/* INCLUDED hands http:// and https:// names to this when it is set */
extern int (*url_open_hook)(const char *url, cell *fid);

/* ---- provided by the portable I/O layer (io.c) ---- */
void io_init(void);
void io_key_push(int code);            /* decoded key code (+ modifier bits) */
void io_serial_rx(int byte);           /* raw serial byte (ANSI decoded); waits while the key queue is full */
int  io_port_open(cell *fid);          /* CONSOLE-PORT */
extern bool port_mode;
int  io_serial_room(void);             /* bytes io_serial_rx can still take without dropping any */
bool io_key_avail(void);
int  io_key_get(void);                 /* -1 if none */
void io_flush_input(void);
void io_tick(void);                    /* waiting serial bytes, escape-sequence timeouts, SCREEN-OFF */
void io_screen_off(int minutes);       /* backlight off after this many minutes without a key; 0 never */
void io_screen_awake(void);            /* as if a key had been pressed: light the screen again */
extern bool io_running;                /* true while Forth code is executing */

cell forth_accept(char *buf, cell max);   /* lineedit.c */
int  forth_key_raw(void);                   /* key code with modifier bits */
void lineedit_init(void);

/* modifier bits returned by EKEY */
#define KMOD_SHIFT 0x100
#define KMOD_CTRL 0x200
#define KMOD_ALT 0x400

/* PicoCalc key codes (as delivered by KEY / EKEY) */
#define K_F1 0x81
#define K_F2 0x82
#define K_F3 0x83
#define K_F4 0x84
#define K_F5 0x85
#define K_F6 0x86
#define K_F7 0x87
#define K_F8 0x88
#define K_F9 0x89
#define K_F10 0x90
#define K_F11 0x8A
#define K_F12 0x8B
#define K_POWER 0x91
#define K_LEFT 0xB4
#define K_UP 0xB5
#define K_DOWN 0xB6
#define K_RIGHT 0xB7
#define K_CAPS 0xC1
#define K_BREAK 0xD0
#define K_INSERT 0xD1
#define K_HOME 0xD2
#define K_DELETE 0xD4
#define K_END 0xD5
#define K_PGUP 0xD6
#define K_PGDN 0xD7
#define K_ENTER 13
#define K_ESC 27
#define K_BS 8
#define K_TAB 9

#endif
