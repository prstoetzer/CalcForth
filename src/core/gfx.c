/*
 * CalcForth graphics primitives drawn directly into the LCD frame
 * memory (no frame buffer in Pico RAM).
 *
 * SPDX-License-Identifier: MIT
 */
#include <stdlib.h>
#include "gfx.h"
#include "lcd.h"
#include "console.h"

static inline int iabs(int v) { return v < 0 ? -v : v; }

static void hspan(int x0, int x1, int y, uint16_t c) {
    if (x1 < x0) {
        int t = x0;
        x0 = x1;
        x1 = t;
    }
    lcd_fill_rect(x0, y, x1 - x0 + 1, 1, c);
}

void gfx_plot(int x, int y, uint16_t c) { lcd_pixel(x, y, c); }

void gfx_line(int x0, int y0, int x1, int y1, uint16_t c) {
    con_flush();
    int dx = iabs(x1 - x0), dy = iabs(y1 - y0);
    if (dy == 0) {
        hspan(x0, x1, y0, c);
        return;
    }
    if (dx == 0) {
        if (y1 < y0) {
            int t = y0;
            y0 = y1;
            y1 = t;
        }
        lcd_fill_rect(x0, y0, 1, y1 - y0 + 1, c);
        return;
    }
    int sx = x0 < x1 ? 1 : -1, sy = y0 < y1 ? 1 : -1;
    if (dx >= dy) {
        /* walk x, emitting horizontal runs */
        int err = dx / 2, run_start = x0, y = y0;
        for (int x = x0;; x += sx) {
            bool last = (x == x1);
            err -= dy;
            if (err < 0 || last) {
                hspan(run_start, x, y, c);
                if (last) break;
                y += sy;
                err += dx;
                run_start = x + sx;
            }
        }
    } else {
        int err = dy / 2, run_start = y0, x = x0;
        for (int y = y0;; y += sy) {
            bool last = (y == y1);
            err -= dx;
            if (err < 0 || last) {
                int a = run_start < y ? run_start : y, b = run_start < y ? y : run_start;
                lcd_fill_rect(x, a, 1, b - a + 1, c);
                if (last) break;
                x += sx;
                err += dy;
                run_start = y + sy;
            }
        }
    }
}

void gfx_rect(int x, int y, int w, int h, uint16_t c) {
    if (w <= 0 || h <= 0) return;
    con_flush();
    lcd_fill_rect(x, y, w, 1, c);
    lcd_fill_rect(x, y + h - 1, w, 1, c);
    lcd_fill_rect(x, y, 1, h, c);
    lcd_fill_rect(x + w - 1, y, 1, h, c);
}

void gfx_fill_rect(int x, int y, int w, int h, uint16_t c) {
    con_flush();
    lcd_fill_rect(x, y, w, h, c);
}

void gfx_circle(int xc, int yc, int r, uint16_t c) {
    if (r < 0) return;
    con_flush();
    int x = r, y = 0, err = 1 - r;
    while (x >= y) {
        lcd_pixel(xc + x, yc + y, c);
        lcd_pixel(xc - x, yc + y, c);
        lcd_pixel(xc + x, yc - y, c);
        lcd_pixel(xc - x, yc - y, c);
        lcd_pixel(xc + y, yc + x, c);
        lcd_pixel(xc - y, yc + x, c);
        lcd_pixel(xc + y, yc - x, c);
        lcd_pixel(xc - y, yc - x, c);
        y++;
        if (err < 0)
            err += 2 * y + 1;
        else {
            x--;
            err += 2 * (y - x) + 1;
        }
    }
}

void gfx_fill_circle(int xc, int yc, int r, uint16_t c) {
    if (r < 0) return;
    con_flush();
    int x = r, y = 0, err = 1 - r;
    while (x >= y) {
        hspan(xc - x, xc + x, yc + y, c);
        if (y) hspan(xc - x, xc + x, yc - y, c);
        if (err >= 0 && x != y) {
            hspan(xc - y, xc + y, yc + x, c);
            hspan(xc - y, xc + y, yc - x, c);
        }
        y++;
        if (err < 0)
            err += 2 * y + 1;
        else {
            x--;
            err += 2 * (y - x) + 1;
        }
    }
}

static void ellipse(int xc, int yc, int rx, int ry, uint16_t c, bool fill) {
    if (rx < 0 || ry < 0) return;
    con_flush();
    long rx2 = (long)rx * rx, ry2 = (long)ry * ry;
    long x = 0, y = ry;
    long px = 0, py = 2 * rx2 * y;
    long p = (long)(ry2 - rx2 * ry + rx2 / 4);
#define EPLOT()                                                    \
    do {                                                           \
        if (fill) {                                                \
            hspan(xc - (int)x, xc + (int)x, yc + (int)y, c);       \
            if (y) hspan(xc - (int)x, xc + (int)x, yc - (int)y, c); \
        } else {                                                   \
            lcd_pixel(xc + (int)x, yc + (int)y, c);                \
            lcd_pixel(xc - (int)x, yc + (int)y, c);                \
            lcd_pixel(xc + (int)x, yc - (int)y, c);                \
            lcd_pixel(xc - (int)x, yc - (int)y, c);                \
        }                                                          \
    } while (0)
    EPLOT();
    while (px < py) {
        x++;
        px += 2 * ry2;
        if (p < 0)
            p += ry2 + px;
        else {
            y--;
            py -= 2 * rx2;
            p += ry2 + px - py;
        }
        EPLOT();
    }
    p = (long)(ry2 * (x * x + x) + rx2 * (y - 1) * (y - 1) - rx2 * ry2);
    while (y > 0) {
        y--;
        py -= 2 * rx2;
        if (p > 0)
            p += rx2 - py;
        else {
            x++;
            px += 2 * ry2;
            p += rx2 - py + px;
        }
        EPLOT();
    }
#undef EPLOT
}

void gfx_ellipse(int xc, int yc, int rx, int ry, uint16_t c) { ellipse(xc, yc, rx, ry, c, false); }
void gfx_fill_ellipse(int xc, int yc, int rx, int ry, uint16_t c) { ellipse(xc, yc, rx, ry, c, true); }

void gfx_triangle(int x0, int y0, int x1, int y1, int x2, int y2, uint16_t c) {
    gfx_line(x0, y0, x1, y1, c);
    gfx_line(x1, y1, x2, y2, c);
    gfx_line(x2, y2, x0, y0, c);
}

void gfx_fill_triangle(int x0, int y0, int x1, int y1, int x2, int y2, uint16_t c) {
    con_flush();
    /* sort by y */
    int t;
#define SWAP(a, b) (t = a, a = b, b = t)
    if (y0 > y1) SWAP(y0, y1), SWAP(x0, x1);
    if (y1 > y2) SWAP(y1, y2), SWAP(x1, x2);
    if (y0 > y1) SWAP(y0, y1), SWAP(x0, x1);
#undef SWAP
    if (y0 == y2) {
        int a = x0, b = x0;
        if (x1 < a) a = x1;
        if (x1 > b) b = x1;
        if (x2 < a) a = x2;
        if (x2 > b) b = x2;
        hspan(a, b, y0, c);
        return;
    }
    for (int y = y0; y <= y2; y++) {
        int xa = x0 + (int)((long)(x2 - x0) * (y - y0) / (y2 - y0));
        int xb;
        if (y < y1)
            xb = x0 + (int)((long)(x1 - x0) * (y - y0) / (y1 - y0));
        else if (y2 == y1)
            xb = x1;
        else
            xb = x1 + (int)((long)(x2 - x1) * (y - y1) / (y2 - y1));
        hspan(xa, xb, y, c);
    }
}

void gfx_blit(int x, int y, int w, int h, const uint16_t *px) {
    con_flush();
    lcd_blit(x, y, w, h, px);
}
