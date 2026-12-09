/*
 * CalcForth ST7365P driver: command sequences, clipping and the mapping
 * from screen coordinates to frame memory rows under hardware vertical
 * scrolling.
 *
 * The controller has 480 lines of frame memory; the PicoCalc panel shows
 * the first 320 scan lines.  A top fixed area (TFA) of `tfa` lines holds
 * the status bar; the remaining 480-tfa lines form a ring that is
 * scrolled by changing the vertical scroll start address.  Screen line y
 * (y >= tfa) shows frame memory line tfa + ((so + y - tfa) mod vsa).
 *
 * SPDX-License-Identifier: MIT
 */
#include "lcd.h"
#include "hal.h"

#define CMD_SWRESET 0x01
#define CMD_SLPOUT 0x11
#define CMD_INVON 0x21
#define CMD_DISPOFF 0x28
#define CMD_DISPON 0x29
#define CMD_CASET 0x2A
#define CMD_RASET 0x2B
#define CMD_RAMWR 0x2C
#define CMD_RAMRD 0x2E
#define CMD_VSCRDEF 0x33
#define CMD_MADCTL 0x36
#define CMD_VSCSAD 0x37
#define CMD_COLMOD 0x3A
#define CMD_EMS 0xB7

static bool present;
static int tfa;          /* top fixed area */
static int vsa = LCD_FRAME_H;
static int so;           /* scroll offset within the ring */

bool lcd_present(void) { return present; }
int lcd_top_fixed(void) { return tfa; }

static void cmd1(uint8_t c, uint8_t d) { lcd_bus_cmd(c, &d, 1); }

static void set_window(int x0, int y0, int x1, int y1) {
    uint8_t d[4];
    d[0] = (uint8_t)(x0 >> 8);
    d[1] = (uint8_t)x0;
    d[2] = (uint8_t)(x1 >> 8);
    d[3] = (uint8_t)x1;
    lcd_bus_cmd(CMD_CASET, d, 4);
    d[0] = (uint8_t)(y0 >> 8);
    d[1] = (uint8_t)y0;
    d[2] = (uint8_t)(y1 >> 8);
    d[3] = (uint8_t)y1;
    lcd_bus_cmd(CMD_RASET, d, 4);
    lcd_bus_cmd(CMD_RAMWR, 0, 0);
}

static void define_scroll(void) {
    uint8_t d[6];
    vsa = LCD_FRAME_H - tfa;
    d[0] = (uint8_t)(tfa >> 8);
    d[1] = (uint8_t)tfa;
    d[2] = (uint8_t)(vsa >> 8);
    d[3] = (uint8_t)vsa;
    d[4] = 0;
    d[5] = 0;
    lcd_bus_cmd(CMD_VSCRDEF, d, 6);
}

static void set_vsp(void) {
    int v = tfa + so;
    uint8_t d[2] = {(uint8_t)(v >> 8), (uint8_t)v};
    lcd_bus_cmd(CMD_VSCSAD, d, 2);
}

bool lcd_init(void) {
    present = lcd_bus_init();
    if (!present) return false;
    lcd_bus_cmd(CMD_SWRESET, 0, 0);
    hal_delay_us(10000);
    cmd1(CMD_COLMOD, 0x55); /* 16 bits per pixel */
    cmd1(CMD_MADCTL, 0x48); /* MX, BGR */
    lcd_bus_cmd(CMD_INVON, 0, 0);
    cmd1(CMD_EMS, 0xC6);
    tfa = 0;
    so = 0;
    define_scroll();
    set_vsp();
    lcd_bus_cmd(CMD_SLPOUT, 0, 0);
    hal_delay_us(10000);
    lcd_clear_all(0);
    lcd_bus_cmd(CMD_DISPON, 0, 0);
    return true;
}

void lcd_display_on(bool on) {
    if (present) lcd_bus_cmd(on ? CMD_DISPON : CMD_DISPOFF, 0, 0);
}

void lcd_clear_all(uint16_t color) {
    if (!present) return;
    so = 0;
    set_vsp();
    set_window(0, 0, LCD_W - 1, LCD_FRAME_H - 1);
    lcd_bus_fill(color, LCD_W * LCD_FRAME_H);
    lcd_bus_end();
}

void lcd_set_top_fixed(int lines) {
    if (lines < 0) lines = 0;
    if (lines > 64) lines = 64;
    tfa = lines;
    so = 0;
    if (!present) return;
    define_scroll();
    set_vsp();
}

void lcd_scroll_reset(void) {
    so = 0;
    if (present) set_vsp();
}

void lcd_scroll_up(int lines) {
    if (!present) return;
    so = (so + lines) % vsa;
    if (so < 0) so += vsa;
    set_vsp();
}

/* Map a screen row to a frame memory row. */
static inline int map_row(int y) {
    if (y < tfa) return y;
    int r = so + (y - tfa);
    if (r >= vsa) r -= vsa;
    return tfa + r;
}

/* Emit a rectangle in screen coordinates, splitting it where the
 * scrolled area wraps around in frame memory.  If px is NULL the rect
 * is filled with `color`. */
static void emit_rect(int x, int y, int w, int h, const uint16_t *px, int stride, uint16_t color) {
    while (h > 0) {
        int seg;
        int my = map_row(y);
        if (y < tfa) {
            seg = tfa - y;
        } else {
            seg = tfa + vsa - my;     /* lines until the ring wraps */
        }
        if (seg > h) seg = h;
        set_window(x, my, x + w - 1, my + seg - 1);
        if (px) {
            if (stride == w)
                lcd_bus_pixels(px, w * seg);
            else
                for (int r = 0; r < seg; r++) lcd_bus_pixels(px + r * stride, w);
            px += seg * stride;
        } else {
            lcd_bus_fill(color, w * seg);
        }
        lcd_bus_end();
        y += seg;
        h -= seg;
    }
}

void lcd_fill_rect(int x, int y, int w, int h, uint16_t color) {
    if (!present) return;
    if (x < 0) w += x, x = 0;
    if (y < 0) h += y, y = 0;
    if (x + w > LCD_W) w = LCD_W - x;
    if (y + h > LCD_H) h = LCD_H - y;
    if (w <= 0 || h <= 0) return;
    emit_rect(x, y, w, h, 0, w, color);
}

void lcd_blit(int x, int y, int w, int h, const uint16_t *px) {
    if (!present || w <= 0 || h <= 0) return;
    int stride = w;
    if (x < 0) {
        px -= x;
        w += x;
        x = 0;
    }
    if (y < 0) {
        px -= y * stride;
        h += y;
        y = 0;
    }
    if (x + w > LCD_W) w = LCD_W - x;
    if (y + h > LCD_H) h = LCD_H - y;
    if (w <= 0 || h <= 0) return;
    emit_rect(x, y, w, h, px, stride, 0);
}

void lcd_pixel(int x, int y, uint16_t color) {
    if (!present || (unsigned)x >= LCD_W || (unsigned)y >= LCD_H) return;
    set_window(x, map_row(y), x, map_row(y));
    lcd_bus_pixels(&color, 1);
    lcd_bus_end();
}

bool lcd_read_rect(int x, int y, int w, int h, uint16_t *px) {
    if (!present) return false;
    for (int r = 0; r < h; r++) {
        uint8_t d[4];
        int my = map_row(y + r);
        d[0] = (uint8_t)(x >> 8);
        d[1] = (uint8_t)x;
        d[2] = (uint8_t)((x + w - 1) >> 8);
        d[3] = (uint8_t)(x + w - 1);
        lcd_bus_cmd(CMD_CASET, d, 4);
        d[0] = (uint8_t)(my >> 8);
        d[1] = (uint8_t)my;
        d[2] = (uint8_t)(my >> 8);
        d[3] = (uint8_t)my;
        lcd_bus_cmd(CMD_RASET, d, 4);
        static uint8_t raw[LCD_W * 3];
        if (!lcd_bus_read(CMD_RAMRD, raw, w * 3, 8)) return false;
        for (int i = 0; i < w; i++) {
            uint8_t r8 = raw[i * 3], g8 = raw[i * 3 + 1], b8 = raw[i * 3 + 2];
            px[r * w + i] = RGB565(r8, g8, b8);
        }
    }
    return true;
}
