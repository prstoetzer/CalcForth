/*
 * CalcForth host (Linux) port: terminal I/O, POSIX files and a virtual
 * ST7365P panel so the console and graphics code can be tested and
 * screenshotted without hardware.
 *
 * SPDX-License-Identifier: MIT
 */
#define _GNU_SOURCE
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <time.h>
#include <unistd.h>
#include <fcntl.h>
#include <errno.h>
#include <termios.h>
#include <dirent.h>
#include <sys/stat.h>
#include <sys/statvfs.h>
#include <sys/select.h>
#include "forth.h"
#include "hal.h"
#include "console.h"
#include "lcd.h"

bool host_interactive;
bool host_lcd_echo;          /* mirror the LCD console as text?  no: stdout is the serial */
static struct termios saved_tio;
static bool tio_saved;
static uint64_t t0;
static int64_t time_offset_us; /* SET-TIME and NTP-SYNC move the clock away from the computer's */

uint64_t hal_us(void) {
    struct timespec ts;
    clock_gettime(CLOCK_MONOTONIC, &ts);
    uint64_t now = (uint64_t)ts.tv_sec * 1000000u + (uint64_t)ts.tv_nsec / 1000u;
    if (!t0) t0 = now;
    return now - t0 + 1;
}

void hal_delay_us(uint32_t us) { usleep(us); }
void hal_beep(void) {}

static void restore_tty(void) {
    if (tio_saved) tcsetattr(0, TCSANOW, &saved_tio);
}

void host_tty_raw(void) {
    if (!isatty(0)) return;
    struct termios t;
    tcgetattr(0, &saved_tio);
    tio_saved = true;
    atexit(restore_tty);
    t = saved_tio;
    t.c_lflag &= ~(ICANON | ECHO | ISIG);
    t.c_iflag &= ~(IXON | ICRNL);
    t.c_cc[VMIN] = 0;
    t.c_cc[VTIME] = 0;
    tcsetattr(0, TCSANOW, &t);
}

/* ---- the sample engine: no sound here; the time passes as on the PicoCalc,
 * the mixer running for each stretch of it (its output is thrown away) */
#include "sound.h"
static bool host_sound_on;
static uint64_t host_sound_t;
bool hal_sound_start(uint32_t *rate) {
    *rate = 44100;
    host_sound_on = true;
    host_sound_t = hal_us();
    return true;
}
void hal_sound_stop(void) { host_sound_on = false; }
uint32_t hal_sound_lock(void) { return 0; }
void hal_sound_unlock(uint32_t saved) { (void)saved; }
static void host_sound_tick(void) {
    snd_service();
    if (!host_sound_on) return;
    uint64_t now = hal_us();
    uint64_t frames = (now - host_sound_t) * 44100 / 1000000;
    if (frames > 4410) frames = 4410, host_sound_t = now; /* asleep a while: do not catch up */
    else host_sound_t += frames * 1000000 / 44100;
    static int16_t scratch[2 * 512];
    while (frames > 0) {
        int n = frames > 512 ? 512 : (int)frames;
        snd_render(scratch, n);
        frames -= (uint64_t)n;
    }
}

void hal_poll(void) {
    extern void music_service(void);
    extern void host_poll_hook(void);
    extern void host_hw_poll(void);
    music_service();
    host_sound_tick();
    host_poll_hook();
    host_hw_poll();
#ifdef CALCFORTH_NET
    extern void net_poll(void);
    net_poll();
#endif
    if (host_interactive) {
        unsigned char b[64];
        fd_set fs;
        struct timeval tv = {0, 0};
        FD_ZERO(&fs);
        FD_SET(0, &fs);
        /* no more than the console can keep: the rest waits in the terminal */
        int room = io_serial_room();
        if (room > (int)sizeof b) room = (int)sizeof b;
        if (room > 0 && select(1, &fs, NULL, NULL, &tv) > 0) {
            ssize_t n = read(0, b, (size_t)room);
            for (ssize_t i = 0; i < n; i++) io_serial_rx(b[i]);
        }
    }
    io_tick();
}

void hal_idle(void) {
    if (host_interactive) {
        usleep(1000);
        return;
    }
    /* KEY with piped input: take the next byte, end of input ends the session */
    int ch = getchar();
    if (ch == EOF) hal_bye();
    io_key_push(ch == '\n' ? K_ENTER : ch);
}

void hal_bye(void) {
    hal_serial_flush();
    restore_tty();
    extern void host_at_exit(void);
    host_at_exit();
    exit(0);
}

void hal_fatal(const char *msg) {
    fprintf(stderr, "fatal: %s\n", msg);
    restore_tty();
    exit(2);
}

void hal_reboot(bool to_bootsel) {
    (void)to_bootsel;
    hal_bye();
}

const char *hal_platform_name(void) { return "Linux host"; }
const char *hal_firmware_name(void) { return "calcforth-host"; }
bool hal_interactive(void) { return host_interactive; }

bool hal_read_line(char *buf, cell max, cell *len) {
    static char line[4096];
    if (!fgets(line, sizeof line, stdin)) return false;
    size_t n = strlen(line);
    while (n && (line[n - 1] == '\n' || line[n - 1] == '\r')) n--;
    if ((cell)n > max) n = (size_t)max;
    memcpy(buf, line, n);
    *len = (cell)n;
    return true;
}

/* ---------------- serial = stdout ---------------- */
static const uint16_t gfx_unicode[32] = {0x2500, 0x2502, 0x250C, 0x2510, 0x2514, 0x2518, 0x251C, 0x2524,
                                         0x252C, 0x2534, 0x253C, 0x2588, 0x2580, 0x2584, 0x258C, 0x2590,
                                         0x2591, 0x2592, 0x2593, 0x2190, 0x2191, 0x2192, 0x2193, 0x25A0,
                                         0x25CF, 0x2665, 0x2666, 0x2663, 0x2660, 0x2713, 0x25B2, 0x25BC};

extern bool serial_echo, remote_console;
#ifdef CALCFORTH_NET
void telnet_console_byte(uint8_t b);
#endif

static void out_byte(int b) {
    if (serial_echo) putchar(b);
#ifdef CALCFORTH_NET
    if (remote_console) telnet_console_byte((uint8_t)b);
#endif
}

void hal_serial_putc(int c) {
    c &= 0xFF;
    if (serial_raw) { /* TERMINAL-MODE: another computer's bytes, as they came */
        out_byte((uint8_t)c);
        return;
    }
    if (c == '\n') {
        if (serial_echo) {
            if (host_interactive) putchar('\r');
            putchar('\n');
        }
#ifdef CALCFORTH_NET
        if (remote_console) {
            telnet_console_byte('\r');
            telnet_console_byte('\n');
        }
#endif
        return;
    }
    if (c < 0x80) {
        out_byte(c);
        return;
    }
    unsigned u = (c < 0xA0) ? gfx_unicode[c - 0x80] : (unsigned)c;
    if (u < 0x800) {
        out_byte(0xC0 | (u >> 6));
        out_byte(0x80 | (u & 0x3F));
    } else {
        out_byte(0xE0 | (u >> 12));
        out_byte(0x80 | ((u >> 6) & 0x3F));
        out_byte(0x80 | (u & 0x3F));
    }
}

void hal_serial_flush(void) { fflush(stdout); }

void hal_serial_raw(const uint8_t *p, int n) {
    fflush(stdout);
    while (n > 0) {
        ssize_t k = write(1, p, (size_t)n);
        if (k <= 0) return;
        p += k, n -= (int)k;
    }
}

/* CONSOLE-PORT: on a terminal, no output processing (LF to CR LF) either */
static struct termios port_saved;
static bool port_saved_ok;
void hal_port_mode(bool on) {
    if (!isatty(1)) return;
    if (on) {
        port_saved_ok = !tcgetattr(1, &port_saved);
        struct termios t = port_saved;
        cfmakeraw(&t);
        t.c_cc[VMIN] = 0;
        t.c_cc[VTIME] = 0;
        if (port_saved_ok) tcsetattr(1, TCSANOW, &t);
    } else if (port_saved_ok) {
        tcsetattr(1, TCSANOW, &port_saved);
    }
}
void hal_port_wait(void) { usleep(200); }

int hal_console_cols(void) { return con_ready() ? con_cols() : 80; }
int hal_console_rows(void) { return con_ready() ? con_rows() : 24; }

void hal_console_error_color(bool on) {
    forth_puts(on ? "\033[91m" : "\033[0m");
}

void hal_prompt_hook(void) {
    extern void sys_status_update(void);
    sys_status_update();
}
void hal_error_hook(cell code) { (void)code; }

/* ---------------- virtual ST7365P ---------------- */
static uint16_t fb[LCD_FRAME_H][LCD_W];
static int xs, xe, ys, ye, wx, wy;
static int v_tfa, v_vsa = LCD_FRAME_H, v_vsp;
static uint8_t last_cmd;
static long lcd_bytes;

bool lcd_bus_init(void) { return true; }

void lcd_bus_cmd(uint8_t cmd, const uint8_t *d, int n) {
    last_cmd = cmd;
    lcd_bytes += 1 + n;
    switch (cmd) {
    case 0x2A:
        if (n >= 4) {
            xs = d[0] << 8 | d[1];
            xe = d[2] << 8 | d[3];
        }
        break;
    case 0x2B:
        if (n >= 4) {
            ys = d[0] << 8 | d[1];
            ye = d[2] << 8 | d[3];
        }
        break;
    case 0x2C:
        wx = xs;
        wy = ys;
        break;
    case 0x33:
        if (n >= 6) {
            v_tfa = d[0] << 8 | d[1];
            v_vsa = d[2] << 8 | d[3];
            if (v_tfa + v_vsa + (d[4] << 8 | d[5]) != LCD_FRAME_H)
                fprintf(stderr, "vlcd: VSCRDEF sum != 480\n");
        }
        break;
    case 0x37:
        if (n >= 2) v_vsp = d[0] << 8 | d[1];
        if (v_vsp < v_tfa || v_vsp >= v_tfa + v_vsa) fprintf(stderr, "vlcd: VSP %d out of range\n", v_vsp);
        break;
    }
}

static inline void put_px(uint16_t c) {
    if (wy <= ye && wy < LCD_FRAME_H && wx < LCD_W) fb[wy][wx] = c;
    if (++wx > xe) {
        wx = xs;
        wy++;
    }
}

void lcd_bus_pixels(const uint16_t *px, int n) {
    lcd_bytes += 2 * n;
    for (int i = 0; i < n; i++) put_px(px[i]);
}

void lcd_bus_fill(uint16_t c, int n) {
    lcd_bytes += 2 * n;
    for (int i = 0; i < n; i++) put_px(c);
}

void lcd_bus_end(void) {}

bool lcd_bus_read(uint8_t cmd, uint8_t *out, int n, int dummy) {
    (void)cmd;
    (void)dummy;
    /* RAMRD after CASET/RASET: return RGB888 bytes */
    int x = xs, y = ys;
    for (int i = 0; i + 2 < n; i += 3) {
        uint16_t c = fb[y][x];
        out[i] = (uint8_t)((c >> 8) & 0xF8);
        out[i + 1] = (uint8_t)((c >> 3) & 0xFC);
        out[i + 2] = (uint8_t)((c << 3) & 0xF8);
        if (++x > xe) {
            x = xs;
            y++;
        }
    }
    return true;
}

long host_lcd_bytes(void) { return lcd_bytes; }

/* compose the visible 320x320 picture */
static int vis_row(int y) {
    if (y < v_tfa) return y;
    if (y < v_tfa + v_vsa) return v_tfa + ((v_vsp - v_tfa) + (y - v_tfa)) % v_vsa;
    return y;
}

/* minimal PNG writer (stored deflate blocks) */
static uint32_t crc_table[256];
static void crc_init(void) {
    for (uint32_t n = 0; n < 256; n++) {
        uint32_t c = n;
        for (int k = 0; k < 8; k++) c = (c & 1) ? 0xEDB88320u ^ (c >> 1) : c >> 1;
        crc_table[n] = c;
    }
}
static uint32_t crc(uint32_t c, const uint8_t *b, size_t n) {
    c ^= 0xFFFFFFFFu;
    for (size_t i = 0; i < n; i++) c = crc_table[(c ^ b[i]) & 0xFF] ^ (c >> 8);
    return c ^ 0xFFFFFFFFu;
}
static void be32(uint8_t *p, uint32_t v) {
    p[0] = (uint8_t)(v >> 24);
    p[1] = (uint8_t)(v >> 16);
    p[2] = (uint8_t)(v >> 8);
    p[3] = (uint8_t)v;
}
static void chunk(FILE *f, const char *type, const uint8_t *data, uint32_t n) {
    uint8_t h[8];
    be32(h, n);
    memcpy(h + 4, type, 4);
    fwrite(h, 1, 8, f);
    if (n) fwrite(data, 1, n, f);
    uint32_t c = crc(0, (const uint8_t *)type, 4);   /* the CRC covers the type and the data */
    if (n) c = crc(c, data, n);
    be32(h, c);
    fwrite(h, 1, 4, f);
}

bool host_screenshot(const char *path, int scale) {
    if (scale < 1) scale = 1;
    crc_init();
    int W = LCD_W * scale, H = LCD_H * scale;
    size_t raw_n = (size_t)H * (1 + (size_t)W * 3);
    uint8_t *raw = malloc(raw_n);
    size_t k = 0;
    for (int y = 0; y < H; y++) {
        raw[k++] = 0;
        const uint16_t *row = fb[vis_row(y / scale)];
        for (int x = 0; x < W; x++) {
            uint16_t c = row[x / scale];
            raw[k++] = (uint8_t)(((c >> 11) & 31) * 255 / 31);
            raw[k++] = (uint8_t)(((c >> 5) & 63) * 255 / 63);
            raw[k++] = (uint8_t)((c & 31) * 255 / 31);
        }
    }
    /* zlib stream with stored blocks */
    size_t nblocks = (raw_n + 65534) / 65535;
    size_t z_n = 2 + raw_n + nblocks * 5 + 4;
    uint8_t *z = malloc(z_n);
    size_t zk = 0;
    z[zk++] = 0x78;
    z[zk++] = 0x01;
    uint32_t a = 1, b = 0;
    for (size_t i = 0; i < raw_n; i++) {
        a = (a + raw[i]) % 65521;
        b = (b + a) % 65521;
    }
    for (size_t off = 0; off < raw_n; off += 65535) {
        size_t len = raw_n - off > 65535 ? 65535 : raw_n - off;
        z[zk++] = (off + len >= raw_n) ? 1 : 0;
        z[zk++] = (uint8_t)len;
        z[zk++] = (uint8_t)(len >> 8);
        z[zk++] = (uint8_t)~len;
        z[zk++] = (uint8_t)(~len >> 8);
        memcpy(z + zk, raw + off, len);
        zk += len;
    }
    be32(z + zk, (b << 16) | a);
    zk += 4;
    FILE *f = fopen(path, "wb");
    if (!f) {
        free(raw);
        free(z);
        return false;
    }
    static const uint8_t sig[8] = {0x89, 'P', 'N', 'G', 13, 10, 26, 10};
    fwrite(sig, 1, 8, f);
    uint8_t ihdr[13];
    be32(ihdr, (uint32_t)W);
    be32(ihdr + 4, (uint32_t)H);
    ihdr[8] = 8;
    ihdr[9] = 2;
    ihdr[10] = ihdr[11] = ihdr[12] = 0;
    chunk(f, "IHDR", ihdr, 13);
    chunk(f, "IDAT", z, (uint32_t)zk);
    chunk(f, "IEND", NULL, 0);
    fclose(f);
    free(raw);
    free(z);
    return true;
}

/* ---------------- southbridge, audio, gpio stubs ---------------- */
static int bl = 128, kbl = 0;
int hal_battery(void) { return 87; }
int hal_backlight(int level) {
    if (level >= 0) bl = level;
    return bl;
}
int hal_kbd_backlight(int level) {
    if (level >= 0) kbl = level;
    return kbl;
}
/* ---------------- OPTION's settings: kept in a file ---------------- */
/* $CALCFORTH_OPTIONS names it (the tests use a scratch file), else ~/.calcforth-options */
static const char *options_path(void) {
    static char path[512];
    const char *e = getenv("CALCFORTH_OPTIONS");
    if (e && *e) return e;
    const char *home = getenv("HOME");
    snprintf(path, sizeof path, "%s/.calcforth-options", home && *home ? home : ".");
    return path;
}

bool hal_options_read(void *buf, size_t n) {
    FILE *f = fopen(options_path(), "rb");
    if (!f) return false;
    size_t got = fread(buf, 1, n, f);
    fclose(f);
    return got == n;
}

int hal_options_write(const void *buf, size_t n) {
    FILE *f = fopen(options_path(), "wb");
    if (!f) return ERR_WRITE_FILE;
    bool ok = fwrite(buf, 1, n, f) == n;
    if (fclose(f)) ok = false;
    return ok ? 0 : ERR_WRITE_FILE;
}

/* The host keeps CPU-SPEED but runs at its own speed; it answers as an
 * RP2040 would, so the Settings app can be tried here. */
int hal_cpu_mhz(void) { return 0; }
int hal_cpu_mhz_standard(void) { return 125; }
int hal_cpu_mhz_max(void) { return 250; }
int hal_cpu_mhz_refused(void) { return 0; }
bool hal_cpu_mhz_possible(int mhz) { /* the Pico SDK's check_sys_clock_khz with a 12 MHz crystal */
    if (mhz <= 0) return false;
    for (int fb = 320; fb >= 16; fb--) {
        int vco = 12 * fb;
        if (vco < 750 || vco > 1600) continue;
        for (int p1 = 7; p1 >= 1; p1--)
            for (int p2 = p1; p2 >= 1; p2--)
                if (vco % (p1 * p2) == 0 && vco / (p1 * p2) == mhz) return true;
    }
    return false;
}
void hal_lcd_khz(uint32_t khz) { (void)khz; }
void hal_serial_baud(uint32_t baud) { (void)baud; }
void hal_usb_echo(bool on) { (void)on; }

bool hal_power_off(int d) {
    (void)d;
    return false;
}
int hal_bios_version(void) { return 0; }
bool hal_key_down(int code) {
    (void)code;
    return false;
}
void hal_tone(uint32_t fl, uint32_t fr, int vol) {
    (void)fl;
    (void)fr;
    (void)vol;
}
static int gpio_state[32];
void hal_gpio_mode(int pin, int mode) {
    (void)pin;
    (void)mode;
}
void hal_gpio_put(int pin, int v) {
    extern void host_gpio_changed(int pin, int v);
    v = v != 0;
    if (pin >= 0 && pin < 32 && gpio_state[pin] != v) {
        gpio_state[pin] = v;
        host_gpio_changed(pin, v);
    }
}
int hal_gpio_get(int pin) { return (pin >= 0 && pin < 32) ? gpio_state[pin] : 0; }
int hal_adc_read(int ch) { return ch * 100; }
void hal_led(int on) { (void)on; }

static uint8_t *psram;
/* CALCFORTH_NO_PSRAM=1 in the environment runs the host as a board without PSRAM */
uint32_t hal_psram_size(void) {
    extern bool host_psram_off(void);
    static int none = -1;
    if (none < 0) none = getenv("CALCFORTH_NO_PSRAM") != NULL;
    return none || host_psram_off() ? 0 : 8u << 20;
}
void hal_psram_describe(char *buf, size_t n) {
    if (hal_psram_size())
        snprintf(buf, n, "PSRAM 8 MB (simulated in the computer's memory)");
    else
        snprintf(buf, n, "No PSRAM (CALCFORTH_NO_PSRAM is set)");
}
static void psram_alloc(void) {
    if (!psram) psram = calloc(8u << 20, 1);
}
void hal_psram_read(uint32_t a, void *d, uint32_t n) {
    psram_alloc();
    memcpy(d, psram + a, n);
}
void hal_psram_write(uint32_t a, const void *s, uint32_t n) {
    psram_alloc();
    memcpy(psram + a, s, n);
}

/* ---------------- time ---------------- */
/* The host follows the computer's clock and time zone until SET-TIME,
 * TIMEZONE, TZ or NTP-SYNC say otherwise. */
static int64_t real_us(void) {
    struct timespec ts;
    clock_gettime(CLOCK_REALTIME, &ts);
    return (int64_t)ts.tv_sec * 1000000 + ts.tv_nsec / 1000;
}
int64_t hal_utc_us(void) { return real_us() + time_offset_us; }
void hal_set_utc_us(int64_t us) { time_offset_us = us - real_us(); }
int hal_usb_drive(bool on) { return on ? ERR_UNSUPPORTED : 0; } /* the computer's own disk is not lent out */
int hal_usb_drive_state(void) { return 0; }
bool hal_time_valid(void) { return true; }
int hal_tz_default(int64_t utc) {
    time_t t = (time_t)utc;
    struct tm lt;
    localtime_r(&t, &lt);
    return (int)lt.tm_gmtoff;
}
void hal_tz_changed(void) {}

/* ---------------- POSIX file system ---------------- */
typedef struct {
    int fd;
} hfile_t;

bool fs_ready(void) { return true; }
int fs_mount(bool m) {
    (void)m;
    return 0;
}
const char *fs_label(void) { return "host"; }

int fs_open(const char *path, int mode, void **h) {
    int fl;
    if ((mode & FS_READ) && (mode & FS_WRITE))
        fl = O_RDWR;
    else if (mode & FS_WRITE)
        fl = O_WRONLY;
    else
        fl = O_RDONLY;
    if (mode & FS_CREATE) fl |= O_CREAT;
    if (mode & FS_TRUNC) fl |= O_TRUNC;
    int fd = open(path, fl, 0644);
    if (fd < 0) return errno == ENOENT ? ERR_NO_FILE : ERR_OPEN_FILE;
    struct stat st;
    if (fstat(fd, &st) == 0 && S_ISDIR(st.st_mode)) {
        close(fd);
        return ERR_OPEN_FILE;
    }
    hfile_t *f = malloc(sizeof *f);
    f->fd = fd;
    *h = f;
    return 0;
}

int fs_close(void *h) {
    hfile_t *f = h;
    int r = close(f->fd);
    free(f);
    return r ? ERR_CLOSE_FILE : 0;
}

int fs_read(void *h, void *buf, uint32_t n, uint32_t *got) {
    ssize_t r = read(((hfile_t *)h)->fd, buf, n);
    if (r < 0) {
        *got = 0;
        return ERR_READ_FILE;
    }
    *got = (uint32_t)r;
    return 0;
}

int fs_write(void *h, const void *buf, uint32_t n, uint32_t *put) {
    ssize_t r = write(((hfile_t *)h)->fd, buf, n);
    if (r < 0) {
        *put = 0;
        return ERR_WRITE_FILE;
    }
    *put = (uint32_t)r;
    return 0;
}

int fs_seek(void *h, uint64_t pos) { return lseek(((hfile_t *)h)->fd, (off_t)pos, SEEK_SET) < 0 ? ERR_REPOSITION_FILE : 0; }
uint64_t fs_tell(void *h) { return (uint64_t)lseek(((hfile_t *)h)->fd, 0, SEEK_CUR); }
uint64_t fs_size(void *h) {
    struct stat st;
    fstat(((hfile_t *)h)->fd, &st);
    return (uint64_t)st.st_size;
}
int fs_truncate(void *h, uint64_t size) { return ftruncate(((hfile_t *)h)->fd, (off_t)size) ? ERR_RESIZE_FILE : 0; }
int fs_flush(void *h) {
    (void)h;
    return 0;
}
int fs_delete(const char *path) { return unlink(path) ? ERR_DELETE_FILE : 0; }
int fs_rename(const char *a, const char *b) { return rename(a, b) ? ERR_RENAME_FILE : 0; }
int fs_stat(const char *path, fs_stat_t *s) {
    struct stat st;
    memset(s, 0, sizeof *s);
    if (stat(path, &st)) return 0;
    s->exists = true;
    s->is_dir = S_ISDIR(st.st_mode);
    s->size = (uint64_t)st.st_size;
    return 0;
}
int fs_mkdir(const char *p) { return mkdir(p, 0755) ? ERR_FILE_IO : 0; }
int fs_rmdir(const char *p) { return rmdir(p) ? ERR_FILE_IO : 0; }
int fs_chdir(const char *p) { return chdir(p) ? ERR_FILE_IO : 0; }
int fs_getcwd(char *b, int n) { return getcwd(b, (size_t)n) ? 0 : ERR_FILE_IO; }
int fs_free(uint64_t *fr, uint64_t *tot) {
    struct statvfs v;
    if (statvfs(".", &v)) return ERR_FILE_IO;
    *fr = (uint64_t)v.f_bavail * v.f_frsize;
    *tot = (uint64_t)v.f_blocks * v.f_frsize;
    return 0;
}

typedef struct {
    DIR *d;
    char path[256];
} hdir_t;
void *fs_opendir(const char *path) {
    DIR *d = opendir(path);
    if (!d) return NULL;
    hdir_t *h = malloc(sizeof *h);
    h->d = d;
    snprintf(h->path, sizeof h->path, "%s", path);
    return h;
}
bool fs_readdir(void *dh, fs_dirent_t *e) {
    hdir_t *h = dh;
    struct dirent *de = readdir(h->d);
    if (!de) return false;
    snprintf(e->name, sizeof e->name, "%s", de->d_name);
    char full[600];
    snprintf(full, sizeof full, "%s/%s", h->path, de->d_name);
    struct stat st;
    if (stat(full, &st) == 0) {
        e->is_dir = S_ISDIR(st.st_mode);
        e->size = (uint64_t)st.st_size;
        struct tm tm;
        localtime_r(&st.st_mtime, &tm);
        e->mtime = tm.tm_year < 80 ? 0
                 : ((uint32_t)(((tm.tm_year - 80) << 9) | ((tm.tm_mon + 1) << 5) | tm.tm_mday) << 16) |
                   (uint32_t)((tm.tm_hour << 11) | (tm.tm_min << 5) | (tm.tm_sec / 2));
    } else {
        e->is_dir = false;
        e->size = 0;
        e->mtime = 0;
    }
    return true;
}
void fs_closedir(void *dh) {
    hdir_t *h = dh;
    closedir(h->d);
    free(h);
}
