/*
 * CalcForth LCD text console: a character grid drawn on the ST7365P with
 * hardware scrolling, a top status bar, a blinking block cursor and an
 * ANSI/VT100 escape sequence interpreter.
 *
 * SPDX-License-Identifier: MIT
 */
#include <string.h>
#include <stdio.h>
#include "console.h"
#include "font.h"
#include "lcd.h"
#include "hal.h"

static const font_t *const fonts[3] = {&font_5x8, &font_6x12, &font_8x16};
static const font_t *font = &font_6x12;
static int font_idx = 1;
static int fw = 6, fh = 12, cols = 53, rows = 26, top = STATUS_H;

static uint16_t cells[CON_MAX_ROWS * CON_MAX_COLS]; /* ch | attr << 8 */
static int cx, cy;
static bool wrap_pending;
static int fg = 15, bg = 0, def_fg = 15, def_bg = 0;
static bool bold, reverse;
static uint8_t attr = 15;
static bool ready;

static uint16_t palette[16];
static const uint32_t default_palette[16] = {
    0x000000, 0xC23621, 0x25BC24, 0xADAD27, 0x492EE1, 0xD338D3, 0x33BBC8, 0xCBCCCD,
    0x818383, 0xFC391F, 0x31E722, 0xEAEC23, 0x5833FF, 0xF935F8, 0x14F0F0, 0xFFFFFF};

static int dirty_row = -1, dirty_c0, dirty_c1;

static bool cursor_enabled = true, cursor_drawn, cursor_wanted;
static uint64_t cursor_t;

static int ast, apar[8], anp;
static bool apriv;
static int saved_x, saved_y;
static uint32_t scrolls;

static bool status_on = true;
static char st_left[72], st_right[40];

static uint16_t pixbuf[2560];

bool con_ready(void) { return ready; }
int con_cols(void) { return cols; }
int con_rows(void) { return rows; }
int con_font(void) { return font_idx; }
int con_font_w(void) { return fw; }
int con_font_h(void) { return fh; }
uint32_t con_scroll_count(void) { return scrolls; }
int con_get_ink(void) { return def_fg; }
int con_get_paper(void) { return def_bg; }
bool con_status_enabled(void) { return status_on; }

static void update_attr(void) {
    int f = fg, b = bg;
    if (bold && f < 8) f += 8;
    if (reverse) {
        int t = f;
        f = b;
        b = t;
    }
    attr = (uint8_t)((f & 15) | ((b & 15) << 4));
}

int con_attr(int f, int b) { return (f & 15) | ((b & 15) << 4); }

void con_set_palette(int idx, uint16_t rgb) {
    if (idx >= 0 && idx < 16) palette[idx] = rgb;
}
uint16_t con_get_palette(int idx) { return (idx >= 0 && idx < 16) ? palette[idx] : 0; }

/* ---------------- rendering ---------------- */
static void render_run(int r, int c0, int c1) {
    if (!lcd_present()) return;
    int maxn = (int)(sizeof pixbuf / sizeof pixbuf[0]) / (fw * fh);
    while (c0 < c1) {
        int n = c1 - c0;
        if (n > maxn) n = maxn;
        int W = n * fw;
        for (int i = 0; i < n; i++) {
            uint16_t cl = cells[r * cols + c0 + i];
            const uint8_t *g = font->bits + (cl & 0xFF) * fh;
            uint16_t f = palette[(cl >> 8) & 15], b = palette[(cl >> 12) & 15];
            if (cursor_drawn && r == cy && c0 + i == cx) {
                uint16_t t = f;
                f = b;
                b = t;
            }
            uint16_t *p = pixbuf + i * fw;
            for (int y = 0; y < fh; y++, p += W) {
                uint8_t bits = g[y];
                for (int x = 0; x < fw; x++) p[x] = (bits & (0x80 >> x)) ? f : b;
            }
        }
        lcd_blit(c0 * fw, top + r * fh, W, fh, pixbuf);
        c0 += n;
    }
}

static void flush_dirty(void) {
    if (dirty_row >= 0) {
        render_run(dirty_row, dirty_c0, dirty_c1);
        dirty_row = -1;
    }
}

static void mark(int r, int c) {
    if (dirty_row == r) {
        if (c == dirty_c1) {
            dirty_c1++;
            return;
        }
        if (c >= dirty_c0 && c < dirty_c1) return;
        if (c == dirty_c0 - 1) {
            dirty_c0--;
            return;
        }
    }
    flush_dirty();
    dirty_row = r;
    dirty_c0 = c;
    dirty_c1 = c + 1;
}

void con_flush(void) { flush_dirty(); }

static void cursor_draw(bool on) {
    if (cursor_drawn == on) return;
    flush_dirty();
    cursor_drawn = on;
    if (cx < cols && cy < rows) render_run(cy, cx, cx + 1);
}

static void cursor_erase(void) {
    if (cursor_drawn) cursor_draw(false);
}

void con_cursor_show(bool on) {
    if (!ready) return;
    cursor_wanted = on;
    cursor_t = hal_us();
    flush_dirty();
    cursor_draw(on && cursor_enabled);
}

void con_cursor_tick(void) {
    if (!ready || !cursor_wanted || !cursor_enabled) return;
    uint64_t now = hal_us();
    if (now - cursor_t >= 500000) {
        cursor_t = now;
        cursor_draw(!cursor_drawn);
    }
}

/* CURSOR-TICK: the cursor for a program that waits for keys itself, as
 * KEY's own loop does: drawn again at once after output has hidden it */
static bool written; /* output since the last CURSOR-TICK */
void con_cursor_keep(void) {
    if (!ready || !cursor_enabled) return;
    if (!cursor_wanted || written) {
        written = false;
        con_cursor_show(true);
    } else
        con_cursor_tick();
}

void con_cursor_enable(bool on) {
    cursor_enabled = on;
    if (!on) cursor_erase();
}

static void clear_cells(int from, int to, uint8_t a) {
    for (int i = from; i < to; i++) cells[i] = (uint16_t)(' ' | (a << 8));
}

static void draw_rows(int r0, int r1) {
    flush_dirty();
    for (int r = r0; r < r1; r++) render_run(r, 0, cols);
}

static void fill_bottom_remainder(void) {
    int y = top + rows * fh;
    if (y < LCD_H) lcd_fill_rect(0, y, LCD_W, LCD_H - y, palette[(attr >> 4) & 15]);
    int x = cols * fw;
    if (x < LCD_W) lcd_fill_rect(x, top, LCD_W - x, rows * fh, palette[(attr >> 4) & 15]);
}

static void scroll_up(void) {
    flush_dirty();
    memmove(cells, cells + cols, (size_t)(rows - 1) * cols * sizeof cells[0]);
    clear_cells((rows - 1) * cols, rows * cols, attr);
    scrolls++;
    if (lcd_present()) {
        lcd_scroll_up(fh);
        int y = top + (rows - 1) * fh;
        lcd_fill_rect(0, y, LCD_W, LCD_H - y, palette[(attr >> 4) & 15]);
    }
}

static void linefeed(void) {
    if (cy >= rows - 1)
        scroll_up();
    else
        cy++;
}

static void status_draw(void) {
    if (!status_on || !lcd_present()) return;
    const font_t *sf = &font_5x8;
    uint16_t *sbuf = pixbuf; /* 320 x 8 = 2560 pixels */
    uint16_t sfg = RGB565(255, 255, 255), sbg = RGB565(24, 48, 110);
    int ncol = LCD_W / sf->w;
    char line[80];
    memset(line, ' ', sizeof line);
    int ll = (int)strlen(st_left), rl = (int)strlen(st_right);
    if (ll > ncol) ll = ncol;
    memcpy(line, st_left, (size_t)ll);
    if (rl > ncol - ll - 1) rl = ncol - ll - 1;
    if (rl > 0) memcpy(line + ncol - rl, st_right + strlen(st_right) - rl, (size_t)rl);
    for (int i = 0; i < ncol; i++) {
        const uint8_t *g = sf->bits + (uint8_t)line[i] * sf->h;
        for (int y = 0; y < STATUS_H; y++) {
            uint8_t bits = y < sf->h ? g[y] : 0;
            for (int x = 0; x < sf->w; x++) sbuf[y * LCD_W + i * sf->w + x] = (bits & (0x80 >> x)) ? sfg : sbg;
        }
    }
    for (int y = 0; y < STATUS_H; y++)
        for (int x = ncol * sf->w; x < LCD_W; x++) sbuf[y * LCD_W + x] = sbg;
    lcd_blit(0, 0, LCD_W, STATUS_H, sbuf);
}

void con_status_set(const char *left, const char *right) {
    if (strcmp(left, st_left) == 0 && strcmp(right, st_right) == 0) return;
    strncpy(st_left, left, sizeof st_left - 1);
    strncpy(st_right, right, sizeof st_right - 1);
    if (ready) status_draw();
}

void con_page(void) {
    if (!ready) return;
    cursor_erase();
    dirty_row = -1;
    clear_cells(0, rows * cols, attr);
    cx = cy = 0;
    wrap_pending = false;
    if (lcd_present()) {
        lcd_scroll_reset();
        lcd_fill_rect(0, top, LCD_W, LCD_H - top, palette[(attr >> 4) & 15]);
    }
    status_draw();
}

void con_redraw(void) {
    if (!ready) return;
    cursor_erase();
    draw_rows(0, rows);
    fill_bottom_remainder();
    status_draw();
}

static void term_region_reset(void);
static void relayout(void) {
    fw = font->w;
    fh = font->h;
    top = status_on ? STATUS_H : 0;
    cols = LCD_W / fw;
    if (cols > CON_MAX_COLS) cols = CON_MAX_COLS;
    rows = (LCD_H - top) / fh;
    if (rows > CON_MAX_ROWS) rows = CON_MAX_ROWS;
    term_region_reset();
    if (lcd_present()) lcd_set_top_fixed(top);
    con_page();
}

bool con_set_font(int n) {
    if (n < 0 || n > 2) return false;
    cursor_erase();
    font_idx = n;
    font = fonts[n];
    relayout();
    return true;
}

void con_status_enable(bool on) {
    status_on = on;
    cursor_erase();
    relayout();
}

void con_ink(int idx) {
    def_fg = fg = idx & 15;
    update_attr();
}

void con_paper(int idx) {
    def_bg = bg = idx & 15;
    update_attr();
}

void con_get_xy(int *x, int *y) {
    *x = cx;
    *y = cy;
}

void con_at_xy(int x, int y) {
    cursor_erase();
    if (x < 0) x = 0;
    if (y < 0) y = 0;
    if (x >= cols) x = cols - 1;
    if (y >= rows) y = rows - 1;
    cx = x;
    cy = y;
    wrap_pending = false;
}

void con_set_cell(int x, int y, int ch, int a) {
    if (x < 0 || y < 0 || x >= cols || y >= rows) return;
    cells[y * cols + x] = (uint16_t)((ch & 0xFF) | ((a & 0xFF) << 8));
    mark(y, x);
}

void con_bell(void) { hal_beep(); }

/* ---------------- character output ---------------- */
static void put_glyph(int c) {
    if (wrap_pending) {
        wrap_pending = false;
        cx = 0;
        linefeed();
    }
    cells[cy * cols + cx] = (uint16_t)(c | (attr << 8));
    mark(cy, cx);
    if (cx >= cols - 1)
        wrap_pending = true;
    else
        cx++;
}

static void erase_range(int r, int c0, int c1) {
    for (int c = c0; c < c1; c++) cells[r * cols + c] = (uint16_t)(' ' | (attr << 8));
    flush_dirty();
    render_run(r, c0, c1);
}

static int par(int i, int def) { return (i < anp && apar[i] > 0) ? apar[i] : def; }

static int nearest16(int r, int g, int b) {
    int best = 0, bd = 1 << 30;
    for (int i = 0; i < 16; i++) {
        int pr = (int)(default_palette[i] >> 16), pg = (int)((default_palette[i] >> 8) & 255), pb = (int)(default_palette[i] & 255);
        int d = (pr - r) * (pr - r) + (pg - g) * (pg - g) + (pb - b) * (pb - b);
        if (d < bd) bd = d, best = i;
    }
    return best;
}

static int xterm256(int n) {
    if (n < 16) return n;
    if (n >= 232) {
        int v = 8 + (n - 232) * 10;
        return nearest16(v, v, v);
    }
    n -= 16;
    static const int lv[6] = {0, 95, 135, 175, 215, 255};
    return nearest16(lv[n / 36], lv[(n / 6) % 6], lv[n % 6]);
}

static void sgr(void) {
    if (anp == 0) {
        anp = 1;
        apar[0] = 0;
    }
    for (int i = 0; i < anp; i++) {
        int p = apar[i];
        if (p == 0) {
            fg = def_fg;
            bg = def_bg;
            bold = reverse = false;
        } else if (p == 1)
            bold = true;
        else if (p == 22)
            bold = false;
        else if (p == 7)
            reverse = true;
        else if (p == 27)
            reverse = false;
        else if (p >= 30 && p <= 37)
            fg = p - 30;
        else if (p == 39)
            fg = def_fg;
        else if (p >= 40 && p <= 47)
            bg = p - 40;
        else if (p == 49)
            bg = def_bg;
        else if (p >= 90 && p <= 97)
            fg = p - 90 + 8;
        else if (p >= 100 && p <= 107)
            bg = p - 100 + 8;
        else if ((p == 38 || p == 48) && i + 2 < anp && apar[i + 1] == 5) {
            int c = xterm256(apar[i + 2]);
            if (p == 38) fg = c; else bg = c;
            i += 2;
        } else if ((p == 38 || p == 48) && i + 4 < anp && apar[i + 1] == 2) {
            int c = nearest16(apar[i + 2], apar[i + 3], apar[i + 4]);
            if (p == 38) fg = c; else bg = c;
            i += 4;
        }
    }
    update_attr();
}

static void csi(int c) {
    int n = par(0, 1);
    wrap_pending = (c == 'm' || c == 'h' || c == 'l') ? wrap_pending : false;
    switch (c) {
    case 'A': cy -= n; if (cy < 0) cy = 0; break;
    case 'B': cy += n; if (cy >= rows) cy = rows - 1; break;
    case 'C': cx += n; if (cx >= cols) cx = cols - 1; break;
    case 'D': cx -= n; if (cx < 0) cx = 0; break;
    case 'E': cy += n; if (cy >= rows) cy = rows - 1; cx = 0; break;
    case 'F': cy -= n; if (cy < 0) cy = 0; cx = 0; break;
    case 'G': case '`': cx = n - 1; if (cx >= cols) cx = cols - 1; break;
    case 'd': cy = n - 1; if (cy >= rows) cy = rows - 1; break;
    case 'H': case 'f':
        cy = par(0, 1) - 1;
        cx = par(1, 1) - 1;
        if (cy >= rows) cy = rows - 1;
        if (cx >= cols) cx = cols - 1;
        break;
    case 'J': {
        int m = anp ? apar[0] : 0;
        if (m == 0) {
            erase_range(cy, cx, cols);
            clear_cells((cy + 1) * cols, rows * cols, attr);
            draw_rows(cy + 1, rows);
        } else if (m == 1) {
            clear_cells(0, cy * cols, attr);
            draw_rows(0, cy);
            erase_range(cy, 0, cx + 1);
        } else {
            clear_cells(0, rows * cols, attr);
            draw_rows(0, rows);
            fill_bottom_remainder();
        }
        break;
    }
    case 'K': {
        int m = anp ? apar[0] : 0;
        if (m == 0) erase_range(cy, cx, cols);
        else if (m == 1) erase_range(cy, 0, cx + 1);
        else erase_range(cy, 0, cols);
        break;
    }
    case 'X': {
        int e = cx + n;
        if (e > cols) e = cols;
        erase_range(cy, cx, e);
        break;
    }
    case '@': case 'P': {
        uint16_t *row = cells + cy * cols;
        if (n > cols - cx) n = cols - cx;
        if (c == '@') {
            memmove(row + cx + n, row + cx, (size_t)(cols - cx - n) * sizeof row[0]);
            for (int i = 0; i < n; i++) row[cx + i] = (uint16_t)(' ' | (attr << 8));
        } else {
            memmove(row + cx, row + cx + n, (size_t)(cols - cx - n) * sizeof row[0]);
            for (int i = cols - n; i < cols; i++) row[i] = (uint16_t)(' ' | (attr << 8));
        }
        flush_dirty();
        render_run(cy, cx, cols);
        break;
    }
    case 'L': case 'M': {
        if (n > rows - cy) n = rows - cy;
        uint16_t *base = cells + cy * cols;
        size_t keep = (size_t)(rows - cy - n) * cols;
        if (c == 'L') {
            memmove(base + n * cols, base, keep * sizeof base[0]);
            clear_cells(cy * cols, (cy + n) * cols, attr);
        } else {
            memmove(base, base + n * cols, keep * sizeof base[0]);
            clear_cells((rows - n) * cols, rows * cols, attr);
        }
        draw_rows(cy, rows);
        cx = 0;
        break;
    }
    case 'm': sgr(); break;
    case 's': saved_x = cx; saved_y = cy; break;
    case 'u': cx = saved_x; cy = saved_y; break;
    case 'h': case 'l':
        if (apriv && par(0, 0) == 25) con_cursor_enable(c == 'h');
        break;
    }
}

static void control(int c) {
    switch (c) {
    case 7: con_bell(); break;
    case 8:
        if (wrap_pending)
            wrap_pending = false;
        else if (cx > 0)
            cx--;
        else if (cy > 0) {
            cy--;
            cx = cols - 1;
        }
        break;
    case 9: {
        int nx = (cx / 8 + 1) * 8;
        if (nx >= cols) nx = cols - 1;
        while (cx < nx) put_glyph(' ');
        break;
    }
    case 10: case 11:
        cx = 0;
        wrap_pending = false;
        linefeed();
        break;
    case 12: con_page(); break;
    case 13: cx = 0; wrap_pending = false; break;
    case 27: ast = 1; break;
    }
}

/* ---------------- terminal emulation ----------------
 * TERMINAL-MODE chooses how output is read.  0 is CalcForth's own console
 * (above, where a line feed starts a new line).  The others show what a
 * remote computer sends (apps/net/terminal.fs):
 *   1  a VT100 with the xterm additions programs expect: a scrolling
 *      region, line feeds that only go down, cursor-key and wrap modes,
 *      insert mode, the DEC line-drawing set, replies to the status and
 *      identity requests, and UTF-8 (box drawing and arrows drawn with
 *      the font's graphics characters 128-159)
 *   2  a VT52
 *   3  a dumb terminal: text, CR, LF, backspace, tab and bell
 * Replies the remote computer asked for wait in a queue (TERMINAL-REPLY),
 * and TERMINAL-KEY gives the bytes a key sends in each mode. */
static int term;
static int sc_top, sc_bot; /* the scrolling region: rows, both included */
static bool app_cursor, autowrap = true, insert_mode, origin_mode;
static uint8_t gset[2] = {'B', 'B'}; /* G0 and G1: 'B' ASCII, '0' DEC graphics */
static int gl;                       /* the one in use: SO picks G1, SI G0 */
static int tst, g_which;             /* escape state; which set ESC ( or ESC ) names */
static char ainter;                  /* a CSI's private or intermediate character */
static uint8_t reply_buf[64];
static int reply_len;
static int u_need;
static uint32_t u_cp;
static int saved_gl, saved_attr_fg, saved_attr_bg;

static void term_region_reset(void) {
    sc_top = 0;
    sc_bot = rows - 1;
}

static void reply(const char *s) {
    int n = (int)strlen(s);
    if (reply_len + n <= (int)sizeof reply_buf) {
        memcpy(reply_buf + reply_len, s, (size_t)n);
        reply_len += n;
    }
}

int con_term_reply(uint8_t *out, int max) {
    int n = reply_len < max ? reply_len : max;
    memcpy(out, reply_buf, (size_t)n);
    memmove(reply_buf, reply_buf + n, (size_t)(reply_len - n));
    reply_len -= n;
    return n;
}

int con_term_mode(void) { return term; }
bool con_term_app_cursor(void) { return app_cursor; }

static void term_reset(void) {
    term_region_reset();
    app_cursor = insert_mode = origin_mode = false;
    autowrap = true;
    gset[0] = gset[1] = 'B';
    gl = 0;
    tst = u_need = 0;
    reply_len = 0;
    fg = def_fg;
    bg = def_bg;
    bold = reverse = false;
    update_attr();
    wrap_pending = false;
}

void con_set_term(int mode) {
    if (mode < 0 || mode > 3) mode = 0;
    term = mode;
    serial_raw = mode != 0;
    ast = 0;
    term_reset();
    con_cursor_enable(true);
}

/* move rows t..b (both included) n rows up (n > 0) or down (n < 0) */
static void scroll_rows(int t, int b, int n) {
    if (n == 0 || t > b) return;
    flush_dirty();
    int h = b - t + 1;
    if (t == 0 && b == rows - 1 && n > 0 && n < h) {
        while (n--) scroll_up(); /* the whole screen: the LCD scrolls itself */
        return;
    }
    if (n >= h || -n >= h) {
        clear_cells(t * cols, (b + 1) * cols, attr);
    } else if (n > 0) {
        memmove(cells + t * cols, cells + (t + n) * cols, (size_t)(h - n) * cols * sizeof cells[0]);
        clear_cells((b - n + 1) * cols, (b + 1) * cols, attr);
    } else {
        n = -n;
        memmove(cells + (t + n) * cols, cells + t * cols, (size_t)(h - n) * cols * sizeof cells[0]);
        clear_cells(t * cols, (t + n) * cols, attr);
    }
    draw_rows(t, b + 1);
}

static void term_lf(void) {
    if (cy == sc_bot)
        scroll_rows(sc_top, sc_bot, 1);
    else if (cy < rows - 1)
        cy++;
}

static void term_ri(void) {
    if (cy == sc_top)
        scroll_rows(sc_top, sc_bot, -1);
    else if (cy > 0)
        cy--;
}

static void term_glyph(int c) {
    if (wrap_pending) {
        wrap_pending = false;
        cx = 0;
        term_lf();
    }
    uint16_t *row = cells + cy * cols;
    if (insert_mode && cx < cols - 1) {
        memmove(row + cx + 1, row + cx, (size_t)(cols - cx - 1) * sizeof row[0]);
        row[cx] = (uint16_t)(c | (attr << 8));
        flush_dirty();
        render_run(cy, cx, cols);
    } else {
        row[cx] = (uint16_t)(c | (attr << 8));
        mark(cy, cx);
    }
    if (cx >= cols - 1) {
        if (autowrap) wrap_pending = true;
    } else
        cx++;
}

/* DEC special graphics, for '_' (0x5F) to '~' (0x7E) */
static const uint8_t dec_graphics[32] = {
    ' ', 154, 145, ' ', ' ', ' ', ' ', 176, 177, ' ', ' ', 133, 131, 130, 132, 138,
    128, 128, 128, 128, 128, 134, 135, 137, 136, 129, '<', '>', 'p', '#', 163, 183};

/* box drawing, U+2500 to U+257F, as the font's graphics characters */
static const uint8_t box_drawing[128] = {
    128,128,129,129,128,128,129,129,128,128,129,129,130,130,130,130,131,131,131,131,132,132,132,132,133,133,133,133,
    134,134,134,134,134,134,134,134,135,135,135,135,135,135,135,135,136,136,136,136,136,136,136,136,137,137,137,137,
    137,137,137,137,138,138,138,138,138,138,138,138,138,138,138,138,138,138,138,138,128,128,129,129,128,129,130,130,
    130,131,131,131,132,132,132,133,133,133,134,134,134,135,135,135,136,136,136,137,137,137,138,138,138,130,131,133,
    132,47,92,88,128,129,128,129,128,129,128,129,128,129,128,129};

static bool wide(uint32_t u) { /* takes two columns in a terminal */
    return (u >= 0x1100 && u <= 0x115F) || (u >= 0x2E80 && u <= 0xA4CF) || (u >= 0xAC00 && u <= 0xD7A3) ||
           (u >= 0xF900 && u <= 0xFAFF) || (u >= 0xFE30 && u <= 0xFE4F) || (u >= 0xFF00 && u <= 0xFF60) ||
           (u >= 0xFFE0 && u <= 0xFFE6) || (u >= 0x1F300 && u <= 0x1F64F) || (u >= 0x1F900 && u <= 0x1F9FF) ||
           (u >= 0x20000 && u <= 0x3FFFD);
}

/* a character as the font can draw it: -1 takes no room (a combining accent) */
static int uni_glyph(uint32_t u) {
    if (u < 0x80) return (int)u;
    if (u >= 0xA0 && u <= 0xFF) return (int)u;
    if (u >= 0x2500 && u <= 0x257F) return box_drawing[u - 0x2500];
    if ((u >= 0x300 && u <= 0x36F) || u == 0x200B || u == 0x200C || u == 0x200D || u == 0xFEFF || (u >= 0xFE00 && u <= 0xFE0F))
        return -1;
    switch (u) {
    case 0x2580: case 0x2594: return 140;
    case 0x2584: case 0x2582: case 0x2583: return 141;
    case 0x2588: case 0x2585: case 0x2586: case 0x2587: case 0x2589: case 0x258A: case 0x258B:
    case 0x2599: case 0x259B: case 0x259C: case 0x259F: return 139;
    case 0x258C: case 0x258D: case 0x258E: case 0x258F: return 142;
    case 0x2590: case 0x2595: return 143;
    case 0x2591: return 144;
    case 0x2592: case 0x259A: case 0x259E: return 145;
    case 0x2593: return 146;
    case 0x2596: case 0x2597: return 141;
    case 0x2598: case 0x259D: return 140;
    case 0x2581: return '_';
    case 0x2190: return 147;
    case 0x2191: return 148;
    case 0x2192: return 149;
    case 0x2193: return 150;
    case 0x25A0: case 0x25AA: case 0x25FC: case 0x25FE: return 151;
    case 0x25CF: case 0x2022: case 0x25C9: case 0x2B24: return 152;
    case 0x2665: case 0x2764: return 153;
    case 0x2666: case 0x25C6: return 154;
    case 0x2663: return 155;
    case 0x2660: return 156;
    case 0x2713: case 0x2714: return 157;
    case 0x25B2: case 0x25B4: return 158;
    case 0x25BC: case 0x25BE: return 159;
    case 0x25B6: case 0x25B8: case 0x276F: return '>';
    case 0x25C0: case 0x25C2: case 0x276E: return '<';
    case 0x2018: case 0x2019: case 0x201A: case 0x2032: return '\'';
    case 0x201C: case 0x201D: case 0x201E: case 0x2033: return '"';
    case 0x2010: case 0x2011: case 0x2012: case 0x2013: case 0x2014: case 0x2015: case 0x2212: return '-';
    case 0x2026: return 183;
    case 0x2264: return '<';
    case 0x2265: return '>';
    case 0x2260: return '#';
    case 0x20AC: return 'E';
    case 0x2122: return 'T';
    case 0x2248: return '~';
    case 0x00B7: return 183;
    }
    return '?';
}

static void term_char(uint32_t u) {
    if (u < 0x80 && gset[gl] == '0' && u >= 0x5F && u <= 0x7E) {
        term_glyph(dec_graphics[u - 0x5F]);
        return;
    }
    int g = uni_glyph(u);
    if (g < 0) return;
    term_glyph(g);
    if (g == '?' && wide(u)) term_glyph('?'); /* keep the columns in step */
}

static void term_csi(int c) {
    int n = par(0, 1);
    char in = ainter;
    wrap_pending = (c == 'm' || c == 'h' || c == 'l' || c == 'n' || c == 'c') ? wrap_pending : false;
    if (in == '>' || in == '=') { /* the secondary identity, and others to ignore */
        if (c == 'c' && in == '>') reply("\033[>0;10;0c");
        return;
    }
    if (in == '!' && c == 'p') { /* DECSTR: a soft reset */
        term_reset();
        return;
    }
    if (in == '$' || in == '"' || in == ' ' || in == '\'' || in == '*') return;
    switch (c) {
    case 'A': {
        int lim = cy >= sc_top ? sc_top : 0;
        cy -= n;
        if (cy < lim) cy = lim;
        break;
    }
    case 'B': case 'e': {
        int lim = cy <= sc_bot ? sc_bot : rows - 1;
        cy += n;
        if (cy > lim) cy = lim;
        break;
    }
    case 'H': case 'f': {
        int t = origin_mode ? sc_top : 0, b = origin_mode ? sc_bot : rows - 1;
        cy = t + par(0, 1) - 1;
        cx = par(1, 1) - 1;
        if (cy > b) cy = b;
        if (cx >= cols) cx = cols - 1;
        break;
    }
    case 'd': {
        int t = origin_mode ? sc_top : 0, b = origin_mode ? sc_bot : rows - 1;
        cy = t + n - 1;
        if (cy > b) cy = b;
        break;
    }
    case 'L': case 'M':
        if (cy >= sc_top && cy <= sc_bot) scroll_rows(cy, sc_bot, c == 'L' ? -n : n);
        cx = 0;
        break;
    case 'S': scroll_rows(sc_top, sc_bot, n); break;
    case 'T': if (anp <= 1) scroll_rows(sc_top, sc_bot, -n); break;
    case 'r': {
        int t = par(0, 1) - 1, b = par(1, rows) - 1;
        if (b >= rows) b = rows - 1;
        if (t < b) {
            sc_top = t;
            sc_bot = b;
        }
        cx = 0;
        cy = origin_mode ? sc_top : 0;
        break;
    }
    case 'h': case 'l': {
        bool on = c == 'h';
        for (int i = 0; i < (anp ? anp : 1); i++) {
            int m = anp ? apar[i] : 0;
            if (!apriv) {
                if (m == 4) insert_mode = on;
                continue;
            }
            switch (m) {
            case 1: app_cursor = on; break;
            case 6:
                origin_mode = on;
                cx = 0;
                cy = on ? sc_top : 0;
                break;
            case 7: autowrap = on; break;
            case 25: con_cursor_enable(on); break;
            case 1048:
                if (on) saved_x = cx, saved_y = cy;
                else cx = saved_x, cy = saved_y;
                break;
            case 47: case 1047: case 1049: /* the other screen: here, a cleared one */
                if (m == 1049 && on) saved_x = cx, saved_y = cy;
                clear_cells(0, rows * cols, attr);
                draw_rows(0, rows);
                fill_bottom_remainder();
                if (m == 1049 && !on) cx = saved_x, cy = saved_y;
                break;
            }
        }
        break;
    }
    case 'n':
        if (par(0, 0) == 5) reply("\033[0n");
        else if (par(0, 0) == 6) {
            char b[24];
            snprintf(b, sizeof b, "\033[%d;%dR", cy - (origin_mode ? sc_top : 0) + 1, cx + 1);
            reply(b);
        }
        break;
    case 'c':
        if (par(0, 0) == 0) reply("\033[?1;2c");
        break;
    case 'g': case 'q': case 't': case 'p': case 'i': break;
    default: csi(c);
    }
}

static void vt52_esc(int c) {
    tst = 0;
    switch (c) {
    case 'A': if (cy > 0) cy--; break;
    case 'B': if (cy < rows - 1) cy++; break;
    case 'C': if (cx < cols - 1) cx++; break;
    case 'D': if (cx > 0) cx--; break;
    case 'F': gset[0] = '0'; break;
    case 'G': gset[0] = 'B'; break;
    case 'H': cx = cy = 0; break;
    case 'I': term_ri(); break;
    case 'J': anp = 0; csi('J'); break;
    case 'K': anp = 0; csi('K'); break;
    case 'Y': tst = 6; break;
    case 'Z': reply("\033/Z"); break;
    case '<': term = 1; break; /* into ANSI mode */
    }
    wrap_pending = false;
}

static void term_putc(int c) {
    /* strings to skip: OSC (window titles), DCS, APC, PM and SOS, up to BEL or ESC \ */
    if (tst == 5) {
        if (c == 7 || c == 0x9C) tst = 0;
        else if (c == 27) tst = 8;
        return;
    }
    if (tst == 8) {
        tst = c == '\\' ? 0 : 5;
        return;
    }
    if (tst == 6) { /* VT52 ESC Y row col */
        cy = c - 32;
        if (cy < 0) cy = 0;
        if (cy >= rows) cy = rows - 1;
        tst = 7;
        return;
    }
    if (tst == 7) {
        cx = c - 32;
        if (cx < 0) cx = 0;
        if (cx >= cols) cx = cols - 1;
        tst = 0;
        wrap_pending = false;
        return;
    }
    if (c < 32 || c == 127) {
        switch (c) {
        case 7: con_bell(); return;
        case 8:
            if (cx > 0) cx--;
            wrap_pending = false;
            return;
        case 9: {
            int nx = (cx / 8 + 1) * 8;
            cx = nx >= cols ? cols - 1 : nx;
            return;
        }
        case 10: case 11: case 12:
            if (term == 3) cx = 0; /* a dumb terminal takes LF as a new line */
            wrap_pending = false;
            term_lf();
            return;
        case 13:
            cx = 0;
            wrap_pending = false;
            return;
        case 14: gl = 1; return;
        case 15: gl = 0; return;
        case 24: case 26: tst = 0; return;
        case 27:
            if (term != 3) {
                tst = 1;
                u_need = 0;
            }
            return;
        }
        return;
    }
    if (tst == 1) {
        if (term == 2) {
            vt52_esc(c);
            return;
        }
        tst = 0;
        switch (c) {
        case '[':
            tst = 2;
            anp = 0;
            apar[0] = 0;
            apriv = false;
            ainter = 0;
            return;
        case ']': case 'P': case 'X': case '^': case '_': tst = 5; return;
        case '(': case ')': g_which = c == ')'; tst = 3; return;
        case '*': case '+': case '#': case '%': case ' ': g_which = -1; tst = 3; return;
        case '7':
            saved_x = cx, saved_y = cy, saved_gl = gl, saved_attr_fg = fg, saved_attr_bg = bg;
            return;
        case '8':
            cx = saved_x, cy = saved_y, gl = saved_gl, fg = saved_attr_fg, bg = saved_attr_bg;
            update_attr();
            wrap_pending = false;
            return;
        case 'D': term_lf(); return;
        case 'E': cx = 0; wrap_pending = false; term_lf(); return;
        case 'M': term_ri(); return;
        case 'c': term_reset(); con_page(); return;
        case 'Z': reply("\033[?1;2c"); return;
        }
        return; /* = > H \ and the rest: nothing to do */
    }
    if (tst == 3) { /* the set ESC ( or ESC ) names */
        if (g_which >= 0) gset[g_which] = c == '0' ? '0' : 'B';
        tst = 0;
        return;
    }
    if (tst == 2) {
        if (c >= '0' && c <= '9') {
            if (anp == 0) anp = 1;
            if (apar[anp - 1] < 10000) apar[anp - 1] = apar[anp - 1] * 10 + (c - '0');
        } else if (c == ';' || c == ':') {
            if (anp == 0) anp = 1;
            if (anp < 8) apar[anp++] = 0;
        } else if (c == '?')
            apriv = true;
        else if (c >= 0x20 && c <= 0x2F)
            ainter = (char)c;
        else if (c == '>' || c == '=' || c == '<')
            ainter = (char)c;
        else if (c >= 0x40 && c <= 0x7E) {
            tst = 0;
            term_csi(c);
        }
        return;
    }
    /* text: UTF-8, with a lone byte from 0xA0 up read as Latin-1 */
    if (u_need) {
        if ((c & 0xC0) == 0x80) {
            u_cp = (u_cp << 6) | (uint32_t)(c & 0x3F);
            if (--u_need == 0) term_char(u_cp);
            return;
        }
        u_need = 0;
    }
    if (c >= 0xC2 && c <= 0xDF) u_need = 1, u_cp = (uint32_t)(c & 0x1F);
    else if (c >= 0xE0 && c <= 0xEF) u_need = 2, u_cp = (uint32_t)(c & 0x0F);
    else if (c >= 0xF0 && c <= 0xF4) u_need = 3, u_cp = (uint32_t)(c & 0x07);
    else if (c < 0x80 || c >= 0xA0) term_char((uint32_t)c);
}

void con_putc(int c) {
    if (!ready) return;
    c &= 0xFF;
    if (cursor_drawn) cursor_erase();
    written = true;
    if (term) {
        term_putc(c);
        return;
    }
    switch (ast) {
    case 0:
        if (c >= 32 && c != 127)
            put_glyph(c);
        else
            control(c);
        return;
    case 1:
        ast = 0;
        if (c == '[') {
            ast = 2;
            anp = 0;
            apar[0] = 0;
            apriv = false;
        } else if (c == '7') {
            saved_x = cx;
            saved_y = cy;
        } else if (c == '8') {
            cx = saved_x;
            cy = saved_y;
        } else if (c == 'c') {
            fg = def_fg;
            bg = def_bg;
            bold = reverse = false;
            update_attr();
            con_page();
        } else if (c == 'D') {
            linefeed();
        } else if (c == 'E') {
            cx = 0;
            linefeed();
        }
        return;
    case 2:
        if (c >= '0' && c <= '9') {
            if (anp == 0) anp = 1;
            if (apar[anp - 1] < 10000) apar[anp - 1] = apar[anp - 1] * 10 + (c - '0');
            return;
        }
        if (c == ';') {
            if (anp == 0) anp = 1;
            if (anp < 8) apar[anp++] = 0;
            return;
        }
        if (c == '?') {
            apriv = true;
            return;
        }
        if (c >= 0x40 && c <= 0x7E) {
            ast = 0;
            csi(c);
            return;
        }
        if (c == 24 || c == 26 || c == 27) ast = (c == 27);
        return;
    }
}

void con_write(const char *s, int n) {
    for (int i = 0; i < n; i++) con_putc((unsigned char)s[i]);
}

void con_draw_text_px(int x, int y, const char *s, int n, uint16_t f, uint16_t b, bool transparent) {
    con_flush();
    for (int i = 0; i < n; i++, x += fw) {
        const uint8_t *g = font->bits + (uint8_t)s[i] * fh;
        if (!transparent) {
            for (int yy = 0; yy < fh; yy++)
                for (int xx = 0; xx < fw; xx++) pixbuf[yy * fw + xx] = (g[yy] & (0x80 >> xx)) ? f : b;
            lcd_blit(x, y, fw, fh, pixbuf);
        } else {
            for (int yy = 0; yy < fh; yy++) {
                int run = -1;
                for (int xx = 0; xx <= fw; xx++) {
                    bool on = xx < fw && (g[yy] & (0x80 >> xx));
                    if (on && run < 0) run = xx;
                    if (!on && run >= 0) {
                        lcd_fill_rect(x + run, y + yy, xx - run, 1, f);
                        run = -1;
                    }
                }
            }
        }
    }
}

void con_init(void) {
    for (int i = 0; i < 16; i++) {
        uint32_t c = default_palette[i];
        palette[i] = RGB565((c >> 16) & 255, (c >> 8) & 255, c & 255);
    }
    fg = def_fg;
    bg = def_bg;
    update_attr();
    ready = true;
    font = fonts[font_idx];
    relayout();
}
