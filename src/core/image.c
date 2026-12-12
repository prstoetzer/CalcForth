/*
 * CalcForth's pictures: JPEG, PNG, GIF and BMP files drawn on the screen,
 * scaled to fit a box; the DEFLATE decompressor that PNG needs, which also
 * serves INFLATE (for ZIP files and EPUB books); and words that read the
 * screen back: READ-RECT, FLOOD, SAVE-BMP, SCREEN>PSRAM and PSRAM>SCREEN.
 *
 * Nothing is held as a whole picture: each decoder hands rows (or, for
 * JPEG, blocks of 8 or 16 rows) to a "sink" that scales them into the box
 * as they come.  Rows that come in order from top to bottom are averaged
 * into the screen's pixels (a box filter); the rows of interlaced GIF and
 * PNG files come out of order, and are sampled.  JPEG files are scaled by
 * 1/2, 1/4 or 1/8 as they are decoded, when the picture is that much bigger
 * than the box, and then sampled.
 *
 * JPEG: baseline and extended Huffman coding, 8-bit, grey or YCbCr with any
 * sampling up to 2x2, restart markers; not progressive or arithmetic
 * coding.  PNG: every colour type and depth, transparency, interlaced
 * files (from their last pass, which holds every other row).  GIF: the
 * first picture of the file, transparency, interlacing.  BMP: 1, 4, 8, 16,
 * 24 and 32 bits a pixel, uncompressed or with bit fields.
 *
 * SPDX-License-Identifier: MIT
 */
#include <setjmp.h>
#include <stdlib.h>
#include <string.h>
#include "forth.h"
#include "hal.h"
#include "lcd.h"
#include "gfx.h"
#include "console.h"
#include "image.h"

/* ---------------------------------------------------------------- memory and failing */

#define MAX_BLOCKS 24
static void *blocks[MAX_BLOCKS];
static jmp_buf *fail_to;
static uint32_t polls;

static void fail(int e) { longjmp(*fail_to, e); }

static void release(void *p) {
    if (!p) return;
    if (heap_owns(p))
        heap_free(p);
    else
        free(p);
}

static void *get_mem(size_t n) {   /* the Forth heap if it has room, else the C heap; freed by free_all */
    int i;
    for (i = 0; i < MAX_BLOCKS && blocks[i]; i++) {
    }
    if (i == MAX_BLOCKS) fail(ERR_ALLOCATE);
    void *p = SANITIZE_HEAP ? NULL : heap_alloc(n);
    if (!p) p = malloc(n);
    if (!p) fail(ERR_ALLOCATE);
    memset(p, 0, n);
    blocks[i] = p;
    return p;
}

static void free_all(void) {
    for (int i = 0; i < MAX_BLOCKS; i++) {
        release(blocks[i]);
        blocks[i] = NULL;
    }
}

static void keep_up(void) {   /* the rest of the system goes on (sound, keys); Brk stops the work */
    if (++polls & 31) return;
    hal_poll();
    if (vm.break_flag) {
        vm.break_flag = 0;
        fail(ERR_INTERRUPT);
    }
}

/* ---------------------------------------------------------------- reading */

#define RD_BUF 2048

typedef struct {
    void *fh;               /* a file; or NULL, reading memory */
    uint8_t *buf;
    uint32_t pos, len;
    uint64_t base;          /* where buf[0] is in the file */
} rd_t;

static rd_t rd;

static bool rd_refill(void) {
    if (!rd.fh) return false;
    rd.base += rd.len;
    rd.pos = rd.len = 0;
    uint32_t got = 0;
    if (fs_read(rd.fh, rd.buf, RD_BUF, &got)) fail(ERR_READ_FILE);
    rd.len = got;
    return got > 0;
}

static inline int rd_byte(void) {
    if (rd.pos >= rd.len && !rd_refill()) return -1;
    return rd.buf[rd.pos++];
}

static int rd_must(void) {   /* a byte that has to be there */
    int b = rd_byte();
    if (b < 0) fail(ERR_IMAGE_FORMAT);
    return b;
}

static uint64_t rd_tell(void) { return rd.base + rd.pos; }

static void rd_seek(uint64_t at) {
    if (at >= rd.base && at <= rd.base + rd.len) {
        rd.pos = (uint32_t)(at - rd.base);
        return;
    }
    if (!rd.fh) {
        rd.pos = rd.len;
        return;
    }
    if (fs_seek(rd.fh, at)) fail(ERR_READ_FILE);
    rd.base = at;
    rd.pos = rd.len = 0;
}

static void rd_skip(uint32_t n) { rd_seek(rd_tell() + n); }

static void rd_read(void *dst, uint32_t n) {
    uint8_t *d = dst;
    while (n) {
        if (rd.pos >= rd.len && !rd_refill()) fail(ERR_IMAGE_FORMAT);
        uint32_t k = rd.len - rd.pos;
        if (k > n) k = n;
        memcpy(d, rd.buf + rd.pos, k);
        rd.pos += k;
        d += k;
        n -= k;
    }
}

static void rd_open_file(void *fh) {
    rd.fh = fh;
    rd.buf = get_mem(RD_BUF);
    rd.pos = rd.len = 0;
    rd.base = 0;
}

static void rd_open_mem(const uint8_t *p, uint32_t n) {
    rd.fh = NULL;
    rd.buf = (uint8_t *)p;
    rd.pos = 0;
    rd.len = n;
    rd.base = 0;
}

static uint32_t be16(const uint8_t *p) { return (uint32_t)p[0] << 8 | p[1]; }
static uint32_t be32(const uint8_t *p) { return (uint32_t)p[0] << 24 | (uint32_t)p[1] << 16 | (uint32_t)p[2] << 8 | p[3]; }
static uint32_t le16(const uint8_t *p) { return (uint32_t)p[1] << 8 | p[0]; }
static uint32_t le32(const uint8_t *p) { return (uint32_t)p[3] << 24 | (uint32_t)p[2] << 16 | (uint32_t)p[1] << 8 | p[0]; }

/* ---------------------------------------------------------------- the sink: scaling into the box */

static struct {
    int cx, cy, cw, ch;          /* the part of the picture shown, in the picture's pixels */
    int dx, dy, dw, dh;          /* where it goes on the screen */
    uint16_t *xs, *ys;           /* rows: the first picture column and row of each screen one (dw+1, dh+1) */
    uint16_t *xm, *ym;           /* blocks: the picture column and row each screen one samples */
    uint32_t *acc;               /* rows: r, g, b and a count for each screen column */
    uint16_t *line;              /* dw pixels */
    int cur;                     /* rows in order: the screen row being built */
    bool in_order, got;
    uint8_t bg[3];               /* what transparent pixels become */
    uint16_t *band;              /* blocks: a band of screen rows, and where it is */
    int band_y0, band_rows, band_max;
    int last_by;
} sk;

static int part_x, part_y, part_w, part_h;   /* IMAGE-PART, for the next IMAGE-DRAW */

/* the part of a w x h picture to show, and where in the box (x, y, bw, bh) it goes */
static void sink_place(int w, int h, int x, int y, int bw, int bh, int scale) {
    int cx = part_x / scale, cy = part_y / scale, cw = part_w / scale, ch = part_h / scale;
    if (part_w <= 0 || part_h <= 0) cx = cy = 0, cw = w, ch = h;
    if (cx < 0) cx = 0;
    if (cy < 0) cy = 0;
    if (cx >= w) cx = w - 1;
    if (cy >= h) cy = h - 1;
    if (cw < 1) cw = 1;
    if (ch < 1) ch = 1;
    if (cx + cw > w) cw = w - cx;
    if (cy + ch > h) ch = h - cy;
    sk.cx = cx, sk.cy = cy, sk.cw = cw, sk.ch = ch;
    int dw, dh;   /* as big as fits, the same shape */
    if ((int64_t)cw * bh <= (int64_t)ch * bw) {
        dh = bh;
        dw = (int)((int64_t)cw * bh / ch);
    } else {
        dw = bw;
        dh = (int)((int64_t)ch * bw / cw);
    }
    if (dw < 1) dw = 1;
    if (dh < 1) dh = 1;
    sk.dw = dw, sk.dh = dh;
    sk.dx = x + (bw - dw) / 2, sk.dy = y + (bh - dh) / 2;
}

static void sink_rows(bool in_order) {   /* for decoders that give rows */
    sk.in_order = in_order;
    sk.xs = get_mem((size_t)(sk.dw + 1) * 2);
    sk.ys = get_mem((size_t)(sk.dh + 1) * 2);
    for (int i = 0; i <= sk.dw; i++) sk.xs[i] = (uint16_t)(sk.cx + (int64_t)i * sk.cw / sk.dw);
    for (int j = 0; j <= sk.dh; j++) sk.ys[j] = (uint16_t)(sk.cy + (int64_t)j * sk.ch / sk.dh);
    sk.acc = get_mem((size_t)sk.dw * 16);
    sk.line = get_mem((size_t)sk.dw * 2);
    sk.cur = 0;
    sk.got = false;
}

static int row_end(int j) {   /* the picture rows a screen row takes: ys[j] up to this */
    int e = sk.ys[j + 1];
    return e > sk.ys[j] ? e : sk.ys[j] + 1;
}

static void accumulate(const uint8_t *rgb) {   /* a picture row into the screen columns' sums */
    for (int i = 0; i < sk.dw; i++) {
        int a = sk.xs[i], b = sk.xs[i + 1];
        if (b <= a) b = a + 1;
        uint32_t r = 0, g = 0, bl = 0;
        for (const uint8_t *p = rgb + 3 * a, *e = rgb + 3 * b; p < e; p += 3) r += p[0], g += p[1], bl += p[2];
        uint32_t *ac = sk.acc + 4 * i;
        ac[0] += r, ac[1] += g, ac[2] += bl, ac[3] += (uint32_t)(b - a);
    }
    sk.got = true;
}

static void make_line(void) {   /* the sums as pixels; the sums start again */
    for (int i = 0; i < sk.dw; i++) {
        uint32_t *ac = sk.acc + 4 * i, n = ac[3] ? ac[3] : 1;
        sk.line[i] = RGB565(ac[0] / n, ac[1] / n, ac[2] / n);
        ac[0] = ac[1] = ac[2] = ac[3] = 0;
    }
    sk.got = false;
}

static void put_rows(int j) {   /* the line on screen row j, and the rows after it made from the same picture rows */
    int k = j;
    do {
        lcd_blit(sk.dx, sk.dy + k, sk.dw, 1, sk.line);
        k++;
    } while (k < sk.dh && sk.ys[k] == sk.ys[j] && row_end(k) == row_end(j));
    sk.cur = k;
}

static void sink_row(int y, const uint8_t *rgb) {   /* picture row y, 3 bytes a pixel */
    if (y < sk.cy || y >= sk.cy + sk.ch) return;
    keep_up();
    if (!sk.in_order) {   /* the screen rows that sample this row */
        int lo = 0, hi = sk.dh;
        while (lo < hi) {
            int m = (lo + hi) / 2;
            if (sk.ys[m] < y)
                lo = m + 1;
            else
                hi = m;
        }
        if (lo >= sk.dh || sk.ys[lo] != y) return;
        accumulate(rgb);
        make_line();
        put_rows(lo);
        return;
    }
    while (sk.cur < sk.dh && row_end(sk.cur) <= y) {
        if (!sk.got) {
            sk.cur++;
            continue;
        }
        make_line();
        put_rows(sk.cur);
    }
    if (sk.cur >= sk.dh || y < sk.ys[sk.cur]) return;
    accumulate(rgb);
}

static void sink_finish(void) {
    if (sk.in_order && sk.got && sk.cur < sk.dh) {
        make_line();
        put_rows(sk.cur);
    }
}

/* Blocks (JPEG): each screen pixel takes the picture pixel nearest its centre */
#define BAND_BYTES 16384

static void sink_blocks(void) {
    sk.xm = get_mem((size_t)sk.dw * 2);
    sk.ym = get_mem((size_t)sk.dh * 2);
    for (int i = 0; i < sk.dw; i++) sk.xm[i] = (uint16_t)(sk.cx + ((int64_t)(2 * i + 1) * sk.cw) / (2 * sk.dw));
    for (int j = 0; j < sk.dh; j++) sk.ym[j] = (uint16_t)(sk.cy + ((int64_t)(2 * j + 1) * sk.ch) / (2 * sk.dh));
    sk.band_max = BAND_BYTES / (2 * sk.dw);
    sk.band = sk.band_max > 0 ? get_mem((size_t)sk.band_max * sk.dw * 2) : NULL;
    sk.band_rows = 0;
    sk.line = get_mem((size_t)sk.dw * 2);
}

static int first_at_least(const uint16_t *a, int n, int v) {   /* in a rising list */
    int lo = 0, hi = n;
    while (lo < hi) {
        int m = (lo + hi) / 2;
        if (a[m] < v)
            lo = m + 1;
        else
            hi = m;
    }
    return lo;
}

static void band_flush(void) {
    if (sk.band_rows) lcd_blit(sk.dx, sk.dy + sk.band_y0, sk.dw, sk.band_rows, sk.band);
    sk.band_rows = 0;
}

/* the picture's rows by to by+bh: are any of them sampled? */
static bool rows_wanted(int by, int bh) {
    int j0 = first_at_least(sk.ym, sk.dh, by);
    return j0 < sk.dh && sk.ym[j0] < by + bh;
}

static bool cols_wanted(int bx, int bw) {
    int i0 = first_at_least(sk.xm, sk.dw, bx);
    return i0 < sk.dw && sk.xm[i0] < bx + bw;
}

/* a block of the picture at bx, by: bw x bh pixels, stride wide */
static void sink_block(int bx, int by, int bw, int bh, const uint16_t *px, int stride) {
    int i0 = first_at_least(sk.xm, sk.dw, bx), i1 = first_at_least(sk.xm, sk.dw, bx + bw);
    int j0 = first_at_least(sk.ym, sk.dh, by), j1 = first_at_least(sk.ym, sk.dh, by + bh);
    if (i0 >= i1 || j0 >= j1) return;
    if (sk.band && j1 - j0 <= sk.band_max) {   /* into the band of rows */
        if (sk.band_rows && (j0 != sk.band_y0 || j1 - j0 != sk.band_rows)) band_flush();
        if (!sk.band_rows) {
            sk.band_y0 = j0;
            sk.band_rows = j1 - j0;
        }
        for (int j = j0; j < j1; j++) {
            const uint16_t *src = px + (sk.ym[j] - by) * stride - bx;
            uint16_t *dst = sk.band + (j - j0) * sk.dw;
            for (int i = i0; i < i1; i++) dst[i] = src[sk.xm[i]];
        }
        return;
    }
    for (int j = j0; j < j1; j++) {   /* a row at a time */
        const uint16_t *src = px + (sk.ym[j] - by) * stride - bx;
        for (int i = i0; i < i1; i++) sk.line[i - i0] = src[sk.xm[i]];
        lcd_blit(sk.dx + i0, sk.dy + j, i1 - i0, 1, sk.line);
    }
}

/* ---------------------------------------------------------------- DEFLATE */

typedef struct {
    uint16_t counts[16];
    uint16_t symbols[288];
    uint16_t fast[512];   /* the next 9 bits: symbol << 4 | length; 0 for a longer code */
} htab_t;

typedef struct {
    int (*in)(void);                          /* the next byte, or -1 */
    void (*out)(const uint8_t *p, uint32_t n);
    uint8_t *win;                             /* the last 32 KB */
    uint32_t wpos, flushed;
    uint32_t bits;
    int nbits, past_end;
    htab_t lit, dist, codes;
} inflate_t;

#define WIN_SIZE 32768u
#define WIN_MASK (WIN_SIZE - 1)

static inflate_t *zz;

static void z_need(int n) {
    while (zz->nbits < n) {
        int b = zz->in();
        if (b < 0) {
            if (++zz->past_end > 4) fail(ERR_IMAGE_FORMAT);
            b = 0;
        }
        zz->bits |= (uint32_t)b << zz->nbits;
        zz->nbits += 8;
    }
}

static uint32_t z_bits(int n) {
    if (!n) return 0;
    z_need(n);
    uint32_t v = zz->bits & ((1u << n) - 1);
    zz->bits >>= n;
    zz->nbits -= n;
    return v;
}

static void z_build(htab_t *t, const uint8_t *lens, int n) {
    uint16_t offs[16];
    memset(t->counts, 0, sizeof t->counts);
    for (int i = 0; i < n; i++) t->counts[lens[i]]++;
    t->counts[0] = 0;
    offs[0] = offs[1] = 0;
    for (int l = 1; l < 15; l++) offs[l + 1] = (uint16_t)(offs[l] + t->counts[l]);
    for (int i = 0; i < n; i++)
        if (lens[i]) t->symbols[offs[lens[i]]++] = (uint16_t)i;
    memset(t->fast, 0, sizeof t->fast);
    int code = 0, k = 0;
    for (int l = 1; l <= 9; l++) {
        for (int c = 0; c < t->counts[l]; c++, code++) {
            int sym = t->symbols[k++], rev = 0;
            for (int b = 0; b < l; b++) rev |= ((code >> b) & 1) << (l - 1 - b);
            for (int idx = rev; idx < 512; idx += 1 << l) t->fast[idx] = (uint16_t)(sym << 4 | l);
        }
        code <<= 1;
    }
}

static int z_decode(htab_t *t) {
    z_need(9);
    uint16_t e = t->fast[zz->bits & 511];
    if (e) {
        zz->bits >>= e & 15;
        zz->nbits -= e & 15;
        return e >> 4;
    }
    int sum = 0, cur = 0, len = 0;   /* a longer code, a bit at a time */
    do {
        cur = 2 * cur + (int)z_bits(1);
        if (++len > 15) fail(ERR_IMAGE_FORMAT);
        sum += t->counts[len];
        cur -= t->counts[len];
    } while (cur >= 0);
    return t->symbols[sum + cur];
}

static void z_flush(void) {
    while (zz->flushed != zz->wpos) {
        uint32_t a = zz->flushed & WIN_MASK, n = zz->wpos - zz->flushed;
        if (n > WIN_SIZE - a) n = WIN_SIZE - a;
        zz->out(zz->win + a, n);
        zz->flushed += n;
    }
}

static inline void z_put(uint8_t b) {
    zz->win[zz->wpos & WIN_MASK] = b;
    if (++zz->wpos - zz->flushed >= WIN_SIZE / 2) z_flush();
}

static const uint16_t lbase[29] = {3, 4, 5, 6, 7, 8, 9, 10, 11, 13, 15, 17, 19, 23, 27, 31,
                                   35, 43, 51, 59, 67, 83, 99, 115, 131, 163, 195, 227, 258};
static const uint8_t lextra[29] = {0, 0, 0, 0, 0, 0, 0, 0, 1, 1, 1, 1, 2, 2, 2, 2, 3, 3, 3, 3, 4, 4, 4, 4, 5, 5, 5, 5, 0};
static const uint16_t dbase[30] = {1, 2, 3, 4, 5, 7, 9, 13, 17, 25, 33, 49, 65, 97, 129, 193,
                                   257, 385, 513, 769, 1025, 1537, 2049, 3073, 4097, 6145, 8193, 12289, 16385, 24577};
static const uint8_t dextra[30] = {0, 0, 0, 0, 1, 1, 2, 2, 3, 3, 4, 4, 5, 5, 6, 6,
                                   7, 7, 8, 8, 9, 9, 10, 10, 11, 11, 12, 12, 13, 13};

static void z_dynamic(void) {
    static const uint8_t order[19] = {16, 17, 18, 0, 8, 7, 9, 6, 10, 5, 11, 4, 12, 3, 13, 2, 14, 1, 15};
    uint8_t lens[288 + 32];
    int hlit = (int)z_bits(5) + 257, hdist = (int)z_bits(5) + 1, hclen = (int)z_bits(4) + 4;
    memset(lens, 0, 19);
    for (int i = 0; i < hclen; i++) lens[order[i]] = (uint8_t)z_bits(3);
    z_build(&zz->codes, lens, 19);
    for (int n = 0; n < hlit + hdist;) {
        int sym = z_decode(&zz->codes), rep = 0, val = 0;
        if (sym < 16) {
            lens[n++] = (uint8_t)sym;
            continue;
        }
        if (sym == 16) {
            if (!n) fail(ERR_IMAGE_FORMAT);
            val = lens[n - 1];
            rep = 3 + (int)z_bits(2);
        } else if (sym == 17)
            rep = 3 + (int)z_bits(3);
        else
            rep = 11 + (int)z_bits(7);
        if (n + rep > hlit + hdist) fail(ERR_IMAGE_FORMAT);
        while (rep--) lens[n++] = (uint8_t)val;
    }
    z_build(&zz->lit, lens, hlit);
    z_build(&zz->dist, lens + hlit, hdist);
}

static void z_fixed(void) {
    uint8_t lens[288];
    int i = 0;
    for (; i < 144; i++) lens[i] = 8;
    for (; i < 256; i++) lens[i] = 9;
    for (; i < 280; i++) lens[i] = 7;
    for (; i < 288; i++) lens[i] = 8;
    z_build(&zz->lit, lens, 288);
    for (i = 0; i < 30; i++) lens[i] = 5;
    z_build(&zz->dist, lens, 30);
}

/* a whole DEFLATE stream, from in() to out() */
static void inflate_run(int (*in)(void), void (*out)(const uint8_t *, uint32_t)) {
    zz = get_mem(sizeof *zz);
    zz->win = get_mem(WIN_SIZE);
    zz->in = in;
    zz->out = out;
    int last;
    do {
        last = (int)z_bits(1);
        int type = (int)z_bits(2);
        if (type == 0) {   /* stored */
            zz->bits = 0;  /* to a byte boundary: the bits left are padding */
            zz->nbits = 0;
            uint32_t len = z_bits(16), nlen = z_bits(16);
            if ((len ^ 0xFFFF) != nlen) fail(ERR_IMAGE_FORMAT);
            while (len--) {
                int b = zz->in();
                if (b < 0) fail(ERR_IMAGE_FORMAT);
                z_put((uint8_t)b);
            }
            continue;
        }
        if (type == 1)
            z_fixed();
        else if (type == 2)
            z_dynamic();
        else
            fail(ERR_IMAGE_FORMAT);
        for (;;) {
            int sym = z_decode(&zz->lit);
            if (sym < 256) {
                z_put((uint8_t)sym);
                continue;
            }
            if (sym == 256) break;
            sym -= 257;
            if (sym >= 29) fail(ERR_IMAGE_FORMAT);
            uint32_t len = lbase[sym] + z_bits(lextra[sym]);
            int ds = z_decode(&zz->dist);
            if (ds >= 30) fail(ERR_IMAGE_FORMAT);
            uint32_t dist = dbase[ds] + z_bits(dextra[ds]);
            if (dist > zz->wpos || dist > WIN_SIZE) fail(ERR_IMAGE_FORMAT);
            while (len--) z_put(zz->win[(zz->wpos - dist) & WIN_MASK]);
            keep_up();
        }
    } while (!last);
    z_flush();
}

/* ---------------------------------------------------------------- BMP */

static int pic_w, pic_h;   /* the picture's size, as its header says */

static void bmp_header(uint8_t *h, uint32_t *off, int *bpp, int *comp, bool *topdown, uint32_t *ncol, uint32_t masks[3], int *hsize) {
    rd_read(h, 14);
    if (h[0] != 'B' || h[1] != 'M') fail(ERR_IMAGE_FORMAT);
    *off = le32(h + 10);
    rd_read(h, 4);
    *hsize = (int)le32(h);
    if (*hsize == 12) {   /* OS/2 */
        rd_read(h, 8);
        pic_w = (int)le16(h);
        pic_h = (int)le16(h + 2);
        *bpp = (int)le16(h + 6);
        *comp = 0;
        *ncol = 0;
        *topdown = false;
        return;
    }
    if (*hsize < 40) fail(ERR_IMAGE_FORMAT);
    rd_read(h, 36);
    pic_w = (int32_t)le32(h);
    int32_t hh = (int32_t)le32(h + 4);
    *topdown = hh < 0;
    pic_h = hh < 0 ? -hh : hh;
    *bpp = (int)le16(h + 10);
    *comp = (int)le32(h + 12);
    *ncol = le32(h + 28);
    masks[0] = masks[1] = masks[2] = 0;
    if (*comp == 3 || *comp == 6) {   /* bit fields, after the 40-byte header or in it */
        uint8_t m[12];
        rd_read(m, 12);
        masks[0] = le32(m), masks[1] = le32(m + 4), masks[2] = le32(m + 8);
    }
    if (pic_w <= 0 || pic_h <= 0 || pic_w > 30000 || pic_h > 30000) fail(ERR_IMAGE_FORMAT);
}

static int mask_shift(uint32_t m) {
    int s = 0;
    if (!m) return 0;
    while (!(m & 1)) m >>= 1, s++;
    return s;
}

static uint8_t mask_value(uint32_t px, uint32_t m) {   /* a field, scaled to 0-255 */
    if (!m) return 0;
    int s = mask_shift(m);
    uint32_t v = (px & m) >> s, top = m >> s;
    return (uint8_t)(v * 255 / top);
}

static void bmp_decode(bool draw, int x, int y, int bw, int bh) {
    uint8_t h[40];
    uint32_t off, ncol, masks[3];
    int bpp, comp, hsize;
    bool topdown;
    bmp_header(h, &off, &bpp, &comp, &topdown, &ncol, masks, &hsize);
    if (!draw) return;
    if (comp == 1 || comp == 2) fail(ERR_IMAGE_KIND);   /* RLE */
    if (comp != 0 && comp != 3 && comp != 6) fail(ERR_IMAGE_KIND);
    if (bpp != 1 && bpp != 4 && bpp != 8 && bpp != 16 && bpp != 24 && bpp != 32) fail(ERR_IMAGE_KIND);
    uint8_t *pal = NULL;
    if (bpp <= 8) {   /* the palette, after the header */
        int n = ncol ? (int)ncol : 1 << bpp, esz = hsize == 12 ? 3 : 4;
        if (n > 256) n = 256;
        pal = get_mem(256 * 3);
        rd_seek(14 + (uint64_t)hsize);
        for (int i = 0; i < n; i++) {
            uint8_t e[4];
            rd_read(e, (uint32_t)esz);
            pal[3 * i] = e[2], pal[3 * i + 1] = e[1], pal[3 * i + 2] = e[0];
        }
    }
    if (comp == 0 && bpp == 16) masks[0] = 0x7C00, masks[1] = 0x03E0, masks[2] = 0x001F;
    if (comp == 0 && bpp == 32) masks[0] = 0xFF0000, masks[1] = 0xFF00, masks[2] = 0xFF;
    uint32_t stride = ((uint32_t)pic_w * (uint32_t)bpp + 31) / 32 * 4;
    sink_place(pic_w, pic_h, x, y, bw, bh, 1);
    sink_rows(true);
    uint8_t *raw = get_mem(stride), *rgb = get_mem((size_t)pic_w * 3);
    for (int row = sk.cy; row < sk.cy + sk.ch; row++) {
        int frow = topdown ? row : pic_h - 1 - row;
        rd_seek(off + (uint64_t)frow * stride);
        rd_read(raw, stride);
        for (int i = 0; i < pic_w; i++) {
            uint8_t *o = rgb + 3 * i;
            if (bpp <= 8) {
                int idx = bpp == 8 ? raw[i] : bpp == 4 ? (raw[i >> 1] >> (i & 1 ? 0 : 4)) & 15 : (raw[i >> 3] >> (7 - (i & 7))) & 1;
                memcpy(o, pal + 3 * idx, 3);
            } else if (bpp == 24) {
                o[0] = raw[3 * i + 2], o[1] = raw[3 * i + 1], o[2] = raw[3 * i];
            } else {
                uint32_t px = bpp == 16 ? le16(raw + 2 * i) : le32(raw + 4 * i);
                o[0] = mask_value(px, masks[0]), o[1] = mask_value(px, masks[1]), o[2] = mask_value(px, masks[2]);
            }
        }
        sink_row(row, rgb);
    }
    sink_finish();
}

/* ---------------------------------------------------------------- GIF */

static struct {
    uint16_t *prefix;
    uint8_t *suffix, *stack, *pal, *idx, *rgb;
    int sub_left;           /* bytes left in this data sub-block */
    uint32_t bits;
    int nbits;
    bool ended;
} gf;

static int gif_byte(void) {   /* the next byte of the image data, across its sub-blocks */
    while (gf.sub_left == 0) {
        if (gf.ended) return -1;
        int n = rd_byte();
        if (n <= 0) {
            gf.ended = true;
            return -1;
        }
        gf.sub_left = n;
    }
    gf.sub_left--;
    int b = rd_byte();
    if (b < 0) gf.ended = true;
    return b;
}

static int gif_code(int size) {
    while (gf.nbits < size) {
        int b = gif_byte();
        if (b < 0) return -1;
        gf.bits |= (uint32_t)b << gf.nbits;
        gf.nbits += 8;
    }
    int c = (int)(gf.bits & ((1u << size) - 1));
    gf.bits >>= size;
    gf.nbits -= size;
    return c;
}

static void gif_skip_blocks(void) {
    for (;;) {
        int n = rd_must();
        if (!n) return;
        rd_skip((uint32_t)n);
    }
}

static void gif_decode(bool draw, int x, int y, int bw, int bh) {
    uint8_t h[13];
    rd_read(h, 13);
    if (memcmp(h, "GIF8", 4)) fail(ERR_IMAGE_FORMAT);
    pic_w = (int)le16(h + 6);
    pic_h = (int)le16(h + 8);
    if (pic_w <= 0 || pic_h <= 0) fail(ERR_IMAGE_FORMAT);
    if (!draw) return;
    gf.pal = get_mem(768);
    if (h[10] & 0x80) rd_read(gf.pal, 3u << ((h[10] & 7) + 1));
    int transparent = -1;
    for (;;) {   /* to the first picture */
        int b = rd_must();
        if (b == 0x3B) fail(ERR_IMAGE_FORMAT);   /* the end, and no picture */
        if (b == 0x21) {
            int label = rd_must();
            if (label == 0xF9) {   /* graphic control: transparency */
                uint8_t g[6];
                rd_read(g, 6);
                if (g[1] & 1) transparent = g[4];
                if (g[5]) gif_skip_blocks();
            } else
                gif_skip_blocks();
            continue;
        }
        if (b == 0x2C) break;
        fail(ERR_IMAGE_FORMAT);
    }
    uint8_t d[9];
    rd_read(d, 9);
    int fx = (int)le16(d), fy = (int)le16(d + 2), fw = (int)le16(d + 4), fh = (int)le16(d + 6);
    bool interlaced = d[8] & 0x40;
    if (d[8] & 0x80) rd_read(gf.pal, 3u << ((d[8] & 7) + 1));
    if (fw <= 0 || fh <= 0) fail(ERR_IMAGE_FORMAT);
    sink_place(pic_w, pic_h, x, y, bw, bh, 1);
    sink_rows(!interlaced);
    gf.rgb = get_mem((size_t)pic_w * 3);
    gf.idx = get_mem((size_t)fw);
    for (int i = 0; i < pic_w; i++) memcpy(gf.rgb + 3 * i, sk.bg, 3);
    /* the rows above the frame */
    if (!interlaced)
        for (int r = 0; r < fy && r < pic_h; r++) sink_row(r, gf.rgb);
    else
        for (int r = 0; r < pic_h; r++)
            if (r < fy || r >= fy + fh) sink_row(r, gf.rgb);
    int min_size = rd_must();
    if (min_size < 2 || min_size > 11) fail(ERR_IMAGE_FORMAT);
    gf.prefix = get_mem(4096 * 2);
    gf.suffix = get_mem(4096);
    gf.stack = get_mem(4097);
    gf.sub_left = 0;
    gf.bits = 0;
    gf.nbits = 0;
    gf.ended = false;
    int clear = 1 << min_size, end = clear + 1, size = min_size + 1, next = clear + 2, prev = -1;
    int col = 0, row = 0, pass = 0;
    static const uint8_t pstart[4] = {0, 4, 2, 1}, pstep[4] = {8, 8, 4, 2};
    for (int i = 0; i < clear; i++) gf.suffix[i] = (uint8_t)i;
    uint8_t first = 0;
    while (row < fh) {
        int code = gif_code(size);
        if (code < 0 || code == end) break;
        if (code == clear) {
            size = min_size + 1;
            next = clear + 2;
            prev = -1;
            continue;
        }
        int sp = 0, c = code;
        if (prev < 0) {
            if (code >= clear) fail(ERR_IMAGE_FORMAT);
            gf.stack[sp++] = gf.suffix[code];
            first = gf.suffix[code];
        } else {
            if (code > next || code == next) {   /* the code being made: prev's string and its first */
                if (code > next) fail(ERR_IMAGE_FORMAT);
                gf.stack[sp++] = first;
                c = prev;
            }
            while (c >= clear) {
                if (sp >= 4096) fail(ERR_IMAGE_FORMAT);
                gf.stack[sp++] = gf.suffix[c];
                c = gf.prefix[c];
            }
            gf.stack[sp++] = (uint8_t)c;
            first = (uint8_t)c;
            if (next < 4096) {
                gf.prefix[next] = (uint16_t)prev;
                gf.suffix[next] = first;
                next++;
                if (next == 1 << size && size < 12) size++;
            }
        }
        prev = code;
        while (sp > 0 && row < fh) {   /* the string comes out backwards */
            gf.idx[col++] = gf.stack[--sp];
            if (col == fw) {   /* a row of the frame */
                int ry = interlaced ? pstart[pass] + row * pstep[pass] : row;
                if (interlaced) {
                    row++;
                    while (pass < 4 && pstart[pass] + row * pstep[pass] >= fh) pass++, row = 0;
                    if (pass >= 4) row = fh;
                } else
                    row++;
                int py = fy + ry;
                for (int i = 0; i < fw; i++) {
                    int px = fx + i;
                    if (px >= pic_w) break;
                    int v = gf.idx[i];
                    memcpy(gf.rgb + 3 * px, v == transparent ? sk.bg : gf.pal + 3 * v, 3);
                }
                if (py < pic_h) sink_row(py, gf.rgb);
                col = 0;
            }
        }
    }
    if (!interlaced) {   /* the rows below the frame */
        for (int i = 0; i < pic_w; i++) memcpy(gf.rgb + 3 * i, sk.bg, 3);
        for (int r = fy + fh; r < pic_h; r++) sink_row(r, gf.rgb);
    }
    sink_finish();
}

/* ---------------------------------------------------------------- PNG */

static struct {
    int depth, ctype, interlace, bpp;   /* bpp: bytes a pixel, at least 1 */
    uint8_t *pal, *trns_a;              /* palette, and its alphas */
    int ntrns, key[3];                  /* a colour that is transparent (grey or RGB, -1: none) */
    uint8_t *cur, *prev, *rgb;
    uint32_t rowbytes, at;              /* bytes in this row (and its filter byte), filled so far */
    int y, pass, pass_w, pass_h, pass_row;
    uint32_t chunk_left;
} pn;

static const uint8_t a7x[7] = {0, 4, 0, 2, 0, 1, 0}, a7y[7] = {0, 0, 4, 0, 2, 0, 1};
static const uint8_t a7dx[7] = {8, 8, 4, 4, 2, 2, 1}, a7dy[7] = {8, 8, 8, 4, 4, 2, 2};

static int png_in(void) {   /* the zlib stream, across the IDAT chunks */
    while (pn.chunk_left == 0) {
        uint8_t h[8];
        rd_skip(4);   /* the CRC of the chunk before */
        for (int i = 0; i < 8; i++) {
            int b = rd_byte();
            if (b < 0) return -1;
            h[i] = (uint8_t)b;
        }
        if (memcmp(h + 4, "IDAT", 4)) return -1;
        pn.chunk_left = be32(h);
    }
    pn.chunk_left--;
    return rd_byte();
}

static int paeth(int a, int b, int c) {
    int p = a + b - c, pa = abs(p - a), pb = abs(p - b), pc = abs(p - c);
    return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
}

static int png_sample(const uint8_t *row, int i, int ch) {   /* channel ch of pixel i, as 0-255 */
    int d = pn.depth;
    if (d == 8) return row[i * pn.bpp + ch];
    if (d == 16) return row[i * pn.bpp + 2 * ch];
    int per = 8 / d, v = (row[i / per] >> ((per - 1 - i % per) * d)) & ((1 << d) - 1);
    return pn.ctype == 3 ? v : v * 255 / ((1 << d) - 1);
}

static int png_raw(const uint8_t *row, int i, int ch) {   /* the sample as stored, for the transparent colour */
    int d = pn.depth;
    if (d == 16) return row[i * pn.bpp + 2 * ch] << 8 | row[i * pn.bpp + 2 * ch + 1];
    if (d == 8) return row[i * pn.bpp + ch];
    int per = 8 / d;
    return (row[i / per] >> ((per - 1 - i % per) * d)) & ((1 << d) - 1);
}

static void png_row_done(void) {   /* a whole row: undo its filter, make its colours */
    uint8_t *r = pn.cur + 1, *p = pn.prev + 1;
    uint32_t n = pn.rowbytes - 1;
    int bpp = pn.bpp, f = pn.cur[0];
    for (uint32_t i = 0; i < n; i++) {
        int a = i >= (uint32_t)bpp ? r[i - bpp] : 0, b = p[i], c = i >= (uint32_t)bpp ? p[i - bpp] : 0;
        switch (f) {
        case 0: break;
        case 1: r[i] = (uint8_t)(r[i] + a); break;
        case 2: r[i] = (uint8_t)(r[i] + b); break;
        case 3: r[i] = (uint8_t)(r[i] + ((a + b) >> 1)); break;
        case 4: r[i] = (uint8_t)(r[i] + paeth(a, b, c)); break;
        default: fail(ERR_IMAGE_FORMAT);
        }
    }
    bool use = !pn.interlace || pn.pass == 6;   /* interlaced: the last pass, every other row */
    if (use) {
        int w = pn.pass_w;
        for (int i = 0; i < w; i++) {
            int rr, gg, bb, alpha = 255;
            switch (pn.ctype) {
            case 0:
                rr = gg = bb = png_sample(r, i, 0);
                if (pn.key[0] >= 0 && png_raw(r, i, 0) == pn.key[0]) alpha = 0;
                break;
            case 2:
                rr = png_sample(r, i, 0), gg = png_sample(r, i, 1), bb = png_sample(r, i, 2);
                if (pn.key[0] >= 0 && png_raw(r, i, 0) == pn.key[0] && png_raw(r, i, 1) == pn.key[1] &&
                    png_raw(r, i, 2) == pn.key[2])
                    alpha = 0;
                break;
            case 3: {
                int v = png_sample(r, i, 0);
                rr = pn.pal[3 * v], gg = pn.pal[3 * v + 1], bb = pn.pal[3 * v + 2];
                if (v < pn.ntrns) alpha = pn.trns_a[v];
                break;
            }
            case 4:
                rr = gg = bb = png_sample(r, i, 0);
                alpha = png_sample(r, i, 1);
                break;
            default:
                rr = png_sample(r, i, 0), gg = png_sample(r, i, 1), bb = png_sample(r, i, 2);
                alpha = png_sample(r, i, 3);
                break;
            }
            uint8_t *o = pn.rgb + 3 * i;
            if (alpha == 255)
                o[0] = (uint8_t)rr, o[1] = (uint8_t)gg, o[2] = (uint8_t)bb;
            else {
                o[0] = (uint8_t)((rr * alpha + sk.bg[0] * (255 - alpha)) / 255);
                o[1] = (uint8_t)((gg * alpha + sk.bg[1] * (255 - alpha)) / 255);
                o[2] = (uint8_t)((bb * alpha + sk.bg[2] * (255 - alpha)) / 255);
            }
        }
        if (!pn.interlace)
            sink_row(pn.y, pn.rgb);
        else {   /* row 2k+1 stands for rows 2k and 2k+1 */
            int yy = a7y[6] + pn.pass_row * a7dy[6];
            sink_row(yy - 1, pn.rgb);
            sink_row(yy, pn.rgb);
            if (yy == pic_h - 2) sink_row(pic_h - 1, pn.rgb);
        }
    }
    uint8_t *t = pn.prev;   /* this row is the next one's "above" */
    pn.prev = pn.cur;
    pn.cur = t;
    pn.y++;
    pn.pass_row++;
}

static void png_next_pass(void) {   /* the size of the next pass's rows (or the only pass) */
    for (;;) {
        if (!pn.interlace) {
            pn.pass_w = pic_w, pn.pass_h = pic_h;
        } else {
            int p = pn.pass;
            pn.pass_w = (pic_w - a7x[p] + a7dx[p] - 1) / a7dx[p];
            pn.pass_h = (pic_h - a7y[p] + a7dy[p] - 1) / a7dy[p];
            if (pn.pass_w <= 0 || pn.pass_h <= 0) {   /* an empty pass */
                if (++pn.pass >= 7) return;
                continue;
            }
        }
        pn.rowbytes = 1 + ((uint32_t)pn.pass_w * (uint32_t)pn.depth * (uint32_t)(pn.ctype == 2 ? 3 : pn.ctype == 4 ? 2 : pn.ctype == 6 ? 4 : 1) + 7) / 8;
        memset(pn.prev, 0, pn.rowbytes);
        pn.pass_row = 0;
        pn.at = 0;
        return;
    }
}

static void png_out(const uint8_t *p, uint32_t n) {
    while (n) {
        if (pn.pass >= 7 || (!pn.interlace && pn.y >= pic_h)) return;
        uint32_t k = pn.rowbytes - pn.at;
        if (k > n) k = n;
        memcpy(pn.cur + pn.at, p, k);
        pn.at += k;
        p += k;
        n -= k;
        if (pn.at == pn.rowbytes) {
            png_row_done();
            pn.at = 0;
            if (pn.interlace && pn.pass_row >= pn.pass_h) {
                pn.pass++;
                if (pn.pass < 7) png_next_pass();
            }
        }
    }
}

static void png_decode(bool draw, int x, int y, int bw, int bh) {
    uint8_t h[25];
    rd_read(h, 8);
    if (memcmp(h, "\x89PNG\r\n\x1a\n", 8)) fail(ERR_IMAGE_FORMAT);
    rd_read(h, 25);   /* IHDR, and its CRC */
    if (memcmp(h + 4, "IHDR", 4)) fail(ERR_IMAGE_FORMAT);
    pic_w = (int)be32(h + 8);
    pic_h = (int)be32(h + 12);
    pn.depth = h[16];
    pn.ctype = h[17];
    pn.interlace = h[20];
    if (pic_w <= 0 || pic_h <= 0 || pic_w > 30000 || pic_h > 30000) fail(ERR_IMAGE_FORMAT);
    /* only the depths PNG allows for each colour type: any other would divide
     * by zero in png_sample, or read past the end of a row */
    static const uint8_t depths[7] = {1 | 2 | 4 | 8 | 16, 0, 8 | 16, 1 | 2 | 4 | 8, 8 | 16, 0, 8 | 16};
    int bit = pn.depth == 1 ? 1 : pn.depth == 2 ? 2 : pn.depth == 4 ? 4 : pn.depth == 8 ? 8 : pn.depth == 16 ? 16 : 0;
    if (pn.ctype > 6 || !(depths[pn.ctype] & bit) || pn.interlace > 1) fail(ERR_IMAGE_FORMAT);
    if (!draw) return;
    int chans = pn.ctype == 2 ? 3 : pn.ctype == 4 ? 2 : pn.ctype == 6 ? 4 : 1;
    pn.bpp = (chans * pn.depth + 7) / 8;
    if (pn.bpp < 1) pn.bpp = 1;
    pn.pal = get_mem(768);
    pn.trns_a = get_mem(256);
    pn.ntrns = 0;
    pn.key[0] = pn.key[1] = pn.key[2] = -1;
    for (;;) {   /* the chunks before the picture data */
        uint8_t c[8];
        rd_read(c, 8);
        uint32_t len = be32(c);
        if (!memcmp(c + 4, "IDAT", 4)) {
            pn.chunk_left = len;
            break;
        }
        if (!memcmp(c + 4, "IEND", 4)) fail(ERR_IMAGE_FORMAT);
        uint64_t next = rd_tell() + len + 4;
        if (!memcmp(c + 4, "PLTE", 4))
            rd_read(pn.pal, len > 768 ? 768 : len);
        else if (!memcmp(c + 4, "tRNS", 4)) {
            if (pn.ctype == 3) {
                pn.ntrns = len > 256 ? 256 : (int)len;
                rd_read(pn.trns_a, (uint32_t)pn.ntrns);
            } else if (len >= 2) {
                uint8_t k[6] = {0};
                rd_read(k, len > 6 ? 6 : len);
                pn.key[0] = (int)be16(k);
                if (pn.ctype == 2) pn.key[1] = (int)be16(k + 2), pn.key[2] = (int)be16(k + 4);
            }
        }
        rd_seek(next);
    }
    uint32_t most = 1 + ((uint32_t)pic_w * (uint32_t)pn.depth * (uint32_t)chans + 7) / 8;
    pn.cur = get_mem(most);
    pn.prev = get_mem(most);
    pn.rgb = get_mem((size_t)pic_w * 3);
    pn.y = 0;
    pn.pass = 0;
    sink_place(pic_w, pic_h, x, y, bw, bh, 1);
    sink_rows(true);
    png_next_pass();
    int cmf = png_in(), flg = png_in();   /* the zlib header */
    if (cmf < 0 || (cmf & 15) != 8 || ((cmf << 8) | flg) % 31 || (flg & 0x20)) fail(ERR_IMAGE_FORMAT);
    inflate_run(png_in, png_out);
    sink_finish();
}

/* ---------------------------------------------------------------- JPEG */

typedef struct {
    uint8_t vals[256];
    uint16_t fast[512];      /* the next 9 bits: length << 8 | value; 0 for a longer code */
    int32_t maxcode[18], valptr[17], mincode[17];
} jhuff_t;

typedef struct {
    int id, h, v, tq, td, ta, pred;
    uint8_t *plane;          /* this component's samples for one MCU */
    int pw, ph;              /* their size */
} jcomp_t;

static struct {
    uint16_t q[4][64];       /* in zigzag order */
    jhuff_t *dc[4], *ac[4];
    jcomp_t c[3];
    int nc, hmax, vmax, restart, scale;
    uint32_t bits;
    int nbits, marker;
    int w, h, mcu_w, mcu_h, mcus_x, mcus_y;
    uint16_t *out;           /* an MCU's pixels */
    bool progressive;
} jp;

static const uint8_t zigzag[64] = {0,  1,  8,  16, 9,  2,  3,  10, 17, 24, 32, 25, 18, 11, 4,  5,
                                   12, 19, 26, 33, 40, 48, 41, 34, 27, 20, 13, 6,  7,  14, 21, 28,
                                   35, 42, 49, 56, 57, 50, 43, 36, 29, 22, 15, 23, 30, 37, 44, 51,
                                   58, 59, 52, 45, 38, 31, 39, 46, 53, 60, 61, 54, 47, 55, 62, 63};

/* the tables of the JPEG standard's annex K.3, for files that have none (many MJPEG videos):
 * DC and AC, for luminance (0) and chrominance (1); each is 16 counts, then the values */
static const uint8_t std_dc0[28] = {
    0, 1, 5, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 0, 0, 1, 2, 3,
    4, 5, 6, 7, 8, 9, 10, 11};
static const uint8_t std_dc1[28] = {
    0, 3, 1, 1, 1, 1, 1, 1, 1, 1, 1, 0, 0, 0, 0, 0, 0, 1, 2, 3,
    4, 5, 6, 7, 8, 9, 10, 11};
static const uint8_t std_ac0[178] = {
    0, 2, 1, 3, 3, 2, 4, 3, 5, 5, 4, 4, 0, 0, 1, 125, 1, 2, 3, 0,
    4, 17, 5, 18, 33, 49, 65, 6, 19, 81, 97, 7, 34, 113, 20, 50, 129, 145, 161, 8,
    35, 66, 177, 193, 21, 82, 209, 240, 36, 51, 98, 114, 130, 9, 10, 22, 23, 24, 25, 26,
    37, 38, 39, 40, 41, 42, 52, 53, 54, 55, 56, 57, 58, 67, 68, 69, 70, 71, 72, 73,
    74, 83, 84, 85, 86, 87, 88, 89, 90, 99, 100, 101, 102, 103, 104, 105, 106, 115, 116, 117,
    118, 119, 120, 121, 122, 131, 132, 133, 134, 135, 136, 137, 138, 146, 147, 148, 149, 150, 151, 152,
    153, 154, 162, 163, 164, 165, 166, 167, 168, 169, 170, 178, 179, 180, 181, 182, 183, 184, 185, 186,
    194, 195, 196, 197, 198, 199, 200, 201, 202, 210, 211, 212, 213, 214, 215, 216, 217, 218, 225, 226,
    227, 228, 229, 230, 231, 232, 233, 234, 241, 242, 243, 244, 245, 246, 247, 248, 249, 250};
static const uint8_t std_ac1[178] = {
    0, 2, 1, 2, 4, 4, 3, 4, 7, 5, 4, 4, 0, 1, 2, 119, 0, 1, 2, 3,
    17, 4, 5, 33, 49, 6, 18, 65, 81, 7, 97, 113, 19, 34, 50, 129, 8, 20, 66, 145,
    161, 177, 193, 9, 35, 51, 82, 240, 21, 98, 114, 209, 10, 22, 36, 52, 225, 37, 241, 23,
    24, 25, 26, 38, 39, 40, 41, 42, 53, 54, 55, 56, 57, 58, 67, 68, 69, 70, 71, 72,
    73, 74, 83, 84, 85, 86, 87, 88, 89, 90, 99, 100, 101, 102, 103, 104, 105, 106, 115, 116,
    117, 118, 119, 120, 121, 122, 130, 131, 132, 133, 134, 135, 136, 137, 138, 146, 147, 148, 149, 150,
    151, 152, 153, 154, 162, 163, 164, 165, 166, 167, 168, 169, 170, 178, 179, 180, 181, 182, 183, 184,
    185, 186, 194, 195, 196, 197, 198, 199, 200, 201, 202, 210, 211, 212, 213, 214, 215, 216, 217, 218,
    226, 227, 228, 229, 230, 231, 232, 233, 234, 242, 243, 244, 245, 246, 247, 248, 249, 250};

static void j_build(jhuff_t *t, const uint8_t counts[16]) {
    int code = 0, k = 0;
    memset(t->fast, 0, sizeof t->fast);
    for (int l = 1; l <= 16; l++) {
        t->valptr[l] = k;
        t->mincode[l] = code;
        if (code + counts[l - 1] > (1 << l)) fail(ERR_IMAGE_FORMAT);   /* more codes than fit */
        for (int i = 0; i < counts[l - 1]; i++, k++, code++)
            if (l <= 9)
                for (int f = code << (9 - l), e = (code + 1) << (9 - l); f < e; f++) t->fast[f] = (uint16_t)(l << 8 | t->vals[k]);
        t->maxcode[l] = counts[l - 1] ? code - 1 : -1;
        code <<= 1;
    }
    t->maxcode[17] = 0x7FFFFFFF;
}

static int j_fill_byte(void) {   /* the next byte of entropy-coded data; after a marker, zeros */
    if (jp.marker) return 0;
    int b = rd_byte();
    if (b < 0) return 0;
    if (b != 0xFF) return b;
    int c;
    do c = rd_byte();
    while (c == 0xFF);
    if (c == 0) return 0xFF;
    jp.marker = c < 0 ? 0xD9 : c;
    return 0;
}

static inline void j_need(int n) {
    while (jp.nbits < n) {
        jp.bits = jp.bits << 8 | (uint32_t)j_fill_byte();
        jp.nbits += 8;
    }
}

static inline int j_get(int n) {
    j_need(n);
    jp.nbits -= n;
    return (int)((jp.bits >> jp.nbits) & ((1u << n) - 1));
}

static int j_decode(jhuff_t *t) {
    j_need(16);
    int peek = (int)((jp.bits >> (jp.nbits - 9)) & 511);
    uint16_t e = t->fast[peek];
    if (e) {
        jp.nbits -= e >> 8;
        return e & 255;
    }
    for (int l = 10; l <= 16; l++) {
        int code = (int)((jp.bits >> (jp.nbits - l)) & ((1u << l) - 1));
        if (code <= t->maxcode[l]) {
            jp.nbits -= l;
            return t->vals[t->valptr[l] + code - t->mincode[l]];
        }
    }
    fail(ERR_IMAGE_FORMAT);
    return 0;
}

static inline int j_extend(int v, int s) { return v < (1 << (s - 1)) ? v - (1 << s) + 1 : v; }

static inline uint8_t clamp8(int v) { return (uint8_t)(v < 0 ? 0 : v > 255 ? 255 : v); }

/* The inverse DCT: the LLM algorithm with 13-bit constants, as in the IJG's jidctint.c */
#define FIX(x) ((int32_t)((x) * 8192 + 0.5))
#define DESCALE(x, n) (((x) + (1 << ((n) - 1))) >> (n))

static void idct(int16_t *in, uint8_t *out, int stride, int scale) {
    int32_t ws[64];
    int32_t *w = ws;
    for (int c = 0; c < 8; c++, in++, w++) {   /* the columns */
        if (!(in[8] | in[16] | in[24] | in[32] | in[40] | in[48] | in[56])) {
            int32_t dc = in[0] * 4;
            for (int r = 0; r < 8; r++) w[8 * r] = dc;
            continue;
        }
        int32_t z2 = in[16], z3 = in[48];
        int32_t z1 = (z2 + z3) * FIX(0.541196100);
        int32_t t2 = z1 + z3 * -FIX(1.847759065), t3 = z1 + z2 * FIX(0.765366865);
        int32_t t0 = (int32_t)(in[0] + in[32]) * 8192, t1 = (int32_t)(in[0] - in[32]) * 8192;
        int32_t t10 = t0 + t3, t13 = t0 - t3, t11 = t1 + t2, t12 = t1 - t2;
        t0 = in[56], t1 = in[40], t2 = in[24], t3 = in[8];
        z1 = t0 + t3;
        z2 = t1 + t2;
        z3 = t0 + t2;
        int32_t z4 = t1 + t3, z5 = (z3 + z4) * FIX(1.175875602);
        t0 *= FIX(0.298631336);
        t1 *= FIX(2.053119869);
        t2 *= FIX(3.072711026);
        t3 *= FIX(1.501321110);
        z1 *= -FIX(0.899976223);
        z2 *= -FIX(2.562915447);
        z3 = z3 * -FIX(1.961570560) + z5;
        z4 = z4 * -FIX(0.390180644) + z5;
        t0 += z1 + z3;
        t1 += z2 + z4;
        t2 += z2 + z3;
        t3 += z1 + z4;
        w[0] = DESCALE(t10 + t3, 11);
        w[56] = DESCALE(t10 - t3, 11);
        w[8] = DESCALE(t11 + t2, 11);
        w[48] = DESCALE(t11 - t2, 11);
        w[16] = DESCALE(t12 + t1, 11);
        w[40] = DESCALE(t12 - t1, 11);
        w[24] = DESCALE(t13 + t0, 11);
        w[32] = DESCALE(t13 - t0, 11);
    }
    uint8_t px[64];
    w = ws;
    for (int r = 0; r < 8; r++, w += 8) {   /* the rows */
        uint8_t *o = px + 8 * r;
        int32_t z2 = w[2], z3 = w[6];
        int32_t z1 = (z2 + z3) * FIX(0.541196100);
        int32_t t2 = z1 + z3 * -FIX(1.847759065), t3 = z1 + z2 * FIX(0.765366865);
        int32_t t0 = (w[0] + w[4]) * 8192, t1 = (w[0] - w[4]) * 8192;
        int32_t t10 = t0 + t3, t13 = t0 - t3, t11 = t1 + t2, t12 = t1 - t2;
        t0 = w[7], t1 = w[5], t2 = w[3], t3 = w[1];
        z1 = t0 + t3;
        z2 = t1 + t2;
        z3 = t0 + t2;
        int32_t z4 = t1 + t3, z5 = (z3 + z4) * FIX(1.175875602);
        t0 *= FIX(0.298631336);
        t1 *= FIX(2.053119869);
        t2 *= FIX(3.072711026);
        t3 *= FIX(1.501321110);
        z1 *= -FIX(0.899976223);
        z2 *= -FIX(2.562915447);
        z3 = z3 * -FIX(1.961570560) + z5;
        z4 = z4 * -FIX(0.390180644) + z5;
        t0 += z1 + z3;
        t1 += z2 + z4;
        t2 += z2 + z3;
        t3 += z1 + z4;
        o[0] = clamp8(DESCALE(t10 + t3, 18) + 128);
        o[7] = clamp8(DESCALE(t10 - t3, 18) + 128);
        o[1] = clamp8(DESCALE(t11 + t2, 18) + 128);
        o[6] = clamp8(DESCALE(t11 - t2, 18) + 128);
        o[2] = clamp8(DESCALE(t12 + t1, 18) + 128);
        o[5] = clamp8(DESCALE(t12 - t1, 18) + 128);
        o[3] = clamp8(DESCALE(t13 + t0, 18) + 128);
        o[4] = clamp8(DESCALE(t13 - t0, 18) + 128);
    }
    int n = 8 / scale;   /* scaled down: the average of each scale x scale square */
    for (int y = 0; y < n; y++)
        for (int x = 0; x < n; x++) {
            int sum = 0;
            for (int yy = 0; yy < scale; yy++)
                for (int xx = 0; xx < scale; xx++) sum += px[(y * scale + yy) * 8 + x * scale + xx];
            out[y * stride + x] = (uint8_t)((sum + scale * scale / 2) / (scale * scale));
        }
}

/* one block of a component: n x n samples (n = 8 / scale) into out; false if it was skipped */
static void j_block(jcomp_t *c, uint8_t *out, int stride, bool want) {
    int16_t coef[64];
    const uint16_t *q = jp.q[c->tq];
    int t = j_decode(jp.dc[c->td]);
    if (t > 11) fail(ERR_IMAGE_FORMAT);
    c->pred += t ? j_extend(j_get(t), t) : 0;
    if (want) memset(coef, 0, sizeof coef);
    int dc = c->pred * q[0];
    bool ac = false;
    for (int k = 1; k < 64;) {
        int rs = j_decode(jp.ac[c->ta]), r = rs >> 4, s = rs & 15;
        if (!s) {
            if (r != 15) break;
            k += 16;
            continue;
        }
        k += r;
        if (k > 63) break;
        int v = j_extend(j_get(s), s);
        if (want) {
            int32_t d = v * q[k];   /* at most 11 bits in a good file */
            coef[zigzag[k]] = (int16_t)(d > 4095 ? 4095 : d < -4096 ? -4096 : d);
            ac = true;
        }
        k++;
    }
    if (!want) return;
    int n = 8 / jp.scale;
    if (!ac || jp.scale == 8) {   /* flat: only the DC */
        uint8_t v = clamp8(((dc + 4) >> 3) + 128);
        for (int y = 0; y < n; y++) memset(out + y * stride, v, (size_t)n);
        return;
    }
    coef[0] = (int16_t)(dc > 4095 ? 4095 : dc < -4096 ? -4096 : dc);
    idct(coef, out, stride, jp.scale);
}

static void j_restart(void) {   /* at a restart marker: the bits and the predictions start again */
    jp.bits = 0;
    jp.nbits = 0;
    if (!jp.marker) {   /* find it */
        int b;
        do {
            b = rd_byte();
            if (b == 0xFF) {
                int c;
                do c = rd_byte();
                while (c == 0xFF);
                if (c >= 0xD0 && c <= 0xD7) break;
                if (c != 0) {
                    jp.marker = c;
                    return;
                }
            }
        } while (b >= 0);
    }
    if (jp.marker >= 0xD0 && jp.marker <= 0xD7) jp.marker = 0;
    for (int i = 0; i < jp.nc; i++) jp.c[i].pred = 0;
}

static void j_load(jhuff_t **slot, const uint8_t *tab) {   /* one of the standard tables */
    int total = 0;
    for (int i = 0; i < 16; i++) total += tab[i];
    *slot = get_mem(sizeof(jhuff_t));
    memcpy((*slot)->vals, tab + 16, (size_t)total);
    j_build(*slot, tab);
}

static void j_standard(int td, int ta) {   /* the tables a scan needs that the file did not give */
    if (!jp.dc[td]) j_load(&jp.dc[td], td ? std_dc1 : std_dc0);
    if (!jp.ac[ta]) j_load(&jp.ac[ta], ta ? std_ac1 : std_ac0);
}

static void j_markers(bool draw) {   /* the headers, up to the scan */
    if (rd_must() != 0xFF || rd_must() != 0xD8) fail(ERR_IMAGE_FORMAT);
    for (;;) {
        int b = rd_must();
        if (b != 0xFF) continue;
        int m;
        do m = rd_must();
        while (m == 0xFF);
        if (m == 0xD8 || (m >= 0xD0 && m <= 0xD7) || m == 0x01) continue;
        if (m == 0xD9) fail(ERR_IMAGE_FORMAT);
        int len = rd_must() << 8;
        len |= rd_must();
        if (len < 2) fail(ERR_IMAGE_FORMAT);
        uint64_t next = rd_tell() + (uint32_t)len - 2;
        if (m == 0xC0 || m == 0xC1 || m == 0xC2) {   /* the frame */
            uint8_t f[6];
            rd_read(f, 6);
            jp.progressive = m == 0xC2;
            if (f[0] != 8) fail(ERR_IMAGE_KIND);
            pic_h = jp.h = (int)be16(f + 1);
            pic_w = jp.w = (int)be16(f + 3);
            jp.nc = f[5];
            if (jp.w <= 0 || jp.h <= 0) fail(ERR_IMAGE_FORMAT);   /* (a height given later, by DNL, is not supported) */
            if (!draw) return;
            if (jp.progressive) fail(ERR_IMAGE_KIND);
            if (jp.nc != 1 && jp.nc != 3) fail(ERR_IMAGE_KIND);
            jp.hmax = jp.vmax = 1;
            for (int i = 0; i < jp.nc; i++) {
                uint8_t c[3];
                rd_read(c, 3);
                jp.c[i].id = c[0];
                jp.c[i].h = c[1] >> 4;
                jp.c[i].v = c[1] & 15;
                jp.c[i].tq = c[2] & 3;
                if (jp.c[i].h < 1 || jp.c[i].h > 2 || jp.c[i].v < 1 || jp.c[i].v > 2) fail(ERR_IMAGE_KIND);
                if (jp.c[i].h > jp.hmax) jp.hmax = jp.c[i].h;
                if (jp.c[i].v > jp.vmax) jp.vmax = jp.c[i].v;
            }
            if (jp.nc == 1) jp.c[0].h = jp.c[0].v = jp.hmax = jp.vmax = 1;
        } else if (m >= 0xC3 && m <= 0xCF && m != 0xC4 && m != 0xC8 && m != 0xCC) {
            fail(ERR_IMAGE_KIND);   /* lossless, hierarchical or arithmetic coding */
        } else if (m == 0xDB && draw) {   /* quantisation tables */
            while (rd_tell() < next) {
                int pq = rd_must(), t = pq & 3;
                for (int i = 0; i < 64; i++) jp.q[t][i] = (uint16_t)(pq >> 4 ? rd_must() << 8 | rd_must() : rd_must());
            }
        } else if (m == 0xC4 && draw) {   /* Huffman tables */
            while (rd_tell() < next) {
                int tc = rd_must(), th = tc & 3;
                uint8_t counts[16];
                rd_read(counts, 16);
                int total = 0;
                for (int i = 0; i < 16; i++) total += counts[i];
                if (total > 256) fail(ERR_IMAGE_FORMAT);
                jhuff_t **slot = tc >> 4 ? &jp.ac[th] : &jp.dc[th];
                if (!*slot) *slot = get_mem(sizeof(jhuff_t));
                rd_read((*slot)->vals, (uint32_t)total);
                j_build(*slot, counts);
            }
        } else if (m == 0xDD && draw) {
            jp.restart = rd_must() << 8;
            jp.restart |= rd_must();
        } else if (m == 0xDA) {   /* the scan */
            if (!draw || !jp.nc) fail(ERR_IMAGE_FORMAT);   /* no frame header before it */
            int ns = rd_must();
            if (ns != jp.nc) fail(ERR_IMAGE_KIND);   /* a component at a time */
            for (int i = 0; i < ns; i++) {
                int id = rd_must(), t = rd_must();
                for (int k = 0; k < jp.nc; k++)
                    if (jp.c[k].id == id) {
                        jp.c[k].td = t >> 4 & 3;
                        jp.c[k].ta = t & 3;
                    }
            }
            /* every component needs its tables, even one the scan's list
               failed to name (a damaged file): the standard ones if missing */
            for (int k = 0; k < jp.nc; k++) j_standard(jp.c[k].td, jp.c[k].ta);
            rd_seek(next);
            return;
        }
        rd_seek(next);
    }
}

static int j_pick_scale(int w, int h, int bw, int bh) {   /* 1, 2, 4 or 8: the most it can shrink and still fill the box */
    bool part = part_w > 0 && part_h > 0;
    int cw = part ? part_w : w, ch = part ? part_h : h, dw, dh;
    if ((int64_t)cw * bh <= (int64_t)ch * bw)
        dh = bh, dw = (int)((int64_t)cw * bh / ch);
    else
        dw = bw, dh = (int)((int64_t)ch * bw / cw);
    int s = 8;
    while (s > 1 && (cw / s < dw || ch / s < dh)) s /= 2;
    return s;
}

static void jpeg_decode(bool draw, int x, int y, int bw, int bh, int force_scale) {
    memset(&jp, 0, sizeof jp);
    j_markers(draw);
    if (!draw) return;
    jp.scale = force_scale ? force_scale : j_pick_scale(jp.w, jp.h, bw, bh);
    int s = jp.scale, n = 8 / s;
    int sw = (jp.w + s - 1) / s, sh = (jp.h + s - 1) / s;
    if (force_scale) {   /* drawn as it is, clipped to the screen */
        sk.cx = sk.cy = 0;
        sk.cw = sk.dw = sw;
        sk.ch = sk.dh = sh;
        sk.dx = x, sk.dy = y;
        if (sk.dx + sk.dw > LCD_W) sk.dw = sk.cw = LCD_W - sk.dx;
        if (sk.dy + sk.dh > LCD_H) sk.dh = sk.ch = LCD_H - sk.dy;
        if (sk.dw <= 0 || sk.dh <= 0 || sk.dx < 0 || sk.dy < 0) return;
    } else
        sink_place(sw, sh, x, y, bw, bh, s);
    sink_blocks();
    jp.mcu_w = jp.hmax * 8;
    jp.mcu_h = jp.vmax * 8;
    jp.mcus_x = (jp.w + jp.mcu_w - 1) / jp.mcu_w;
    jp.mcus_y = (jp.h + jp.mcu_h - 1) / jp.mcu_h;
    for (int i = 0; i < jp.nc; i++) {
        jp.c[i].pw = jp.c[i].h * n;
        jp.c[i].ph = jp.c[i].v * n;
        jp.c[i].plane = get_mem((size_t)jp.c[i].pw * jp.c[i].ph);
    }
    int ow = jp.mcu_w / s, oh = jp.mcu_h / s;
    jp.out = get_mem((size_t)ow * oh * 2);
    int count = 0;
    for (int my = 0; my < jp.mcus_y; my++) {
        int by = my * oh;
        bool row_wanted = rows_wanted(by, oh);
        for (int mx = 0; mx < jp.mcus_x; mx++) {
            if (jp.restart && count && count % jp.restart == 0) j_restart();
            count++;
            int bx = mx * ow;
            bool want = row_wanted && cols_wanted(bx, ow);
            for (int i = 0; i < jp.nc; i++) {
                jcomp_t *c = &jp.c[i];
                for (int v = 0; v < c->v; v++)
                    for (int h = 0; h < c->h; h++) j_block(c, c->plane + v * n * c->pw + h * n, c->pw, want);
            }
            if (!want) continue;
            for (int yy = 0; yy < oh; yy++) {   /* to colours */
                uint16_t *o = jp.out + yy * ow;
                jcomp_t *c0 = &jp.c[0];
                const uint8_t *yrow = c0->plane + (yy * c0->v / jp.vmax) * c0->pw;
                if (jp.nc == 1) {
                    for (int xx = 0; xx < ow; xx++) {
                        uint8_t g = yrow[xx];
                        o[xx] = RGB565(g, g, g);
                    }
                    continue;
                }
                jcomp_t *c1 = &jp.c[1], *c2 = &jp.c[2];
                const uint8_t *brow = c1->plane + (yy * c1->v / jp.vmax) * c1->pw;
                const uint8_t *rrow = c2->plane + (yy * c2->v / jp.vmax) * c2->pw;
                for (int xx = 0; xx < ow; xx++) {
                    int Y = yrow[xx * c0->h / jp.hmax], cb = brow[xx * c1->h / jp.hmax] - 128, cr = rrow[xx * c2->h / jp.hmax] - 128;
                    int r = Y + ((91881 * cr + 32768) >> 16), g = Y - ((22554 * cb + 46802 * cr + 32768) >> 16),
                        b = Y + ((116130 * cb + 32768) >> 16);
                    o[xx] = RGB565(clamp8(r), clamp8(g), clamp8(b));
                }
            }
            int vw = ow, vh = oh;   /* the part inside the picture */
            if (bx + vw > sw) vw = sw - bx;
            if (by + vh > sh) vh = sh - by;
            sink_block(bx, by, vw, vh, jp.out, ow);
        }
        band_flush();
        keep_up();
        if (jp.marker == 0xD9) break;   /* the end came early */
    }
}

/* ---------------------------------------------------------------- dispatching */

static int kind_of(void) {   /* 1 JPEG, 2 PNG, 3 GIF, 4 BMP */
    uint8_t m[4];
    rd_read(m, 4);
    rd_seek(0);
    if (m[0] == 0xFF && m[1] == 0xD8) return 1;
    if (m[0] == 0x89 && m[1] == 'P' && m[2] == 'N' && m[3] == 'G') return 2;
    if (m[0] == 'G' && m[1] == 'I' && m[2] == 'F') return 3;
    if (m[0] == 'B' && m[1] == 'M') return 4;
    fail(ERR_IMAGE_FORMAT);
    return 0;
}

static void decode(bool draw, int x, int y, int bw, int bh) {
    switch (kind_of()) {
    case 1: jpeg_decode(draw, x, y, bw, bh, 0); break;
    case 2: png_decode(draw, x, y, bw, bh); break;
    case 3: gif_decode(draw, x, y, bw, bh); break;
    case 4: bmp_decode(draw, x, y, bw, bh); break;
    }
}

static void set_background(void) {   /* transparent parts take the drawing colour */
    uint16_t c = gcolor;
    sk.bg[0] = (uint8_t)((c >> 8) & 0xF8);
    sk.bg[1] = (uint8_t)((c >> 3) & 0xFC);
    sk.bg[2] = (uint8_t)((c << 3) & 0xF8);
}

/* x y w h: the box; draw false: only the size */
int image_file(const char *path, bool draw, int x, int y, int bw, int bh, int *w, int *h) {
    jmp_buf jb, *outer = fail_to;
    void *fh = NULL;
    *w = *h = 0;
    if (!fs_ready()) return ERR_NO_MEDIA;
    if (fs_open(path, FS_READ, &fh)) return ERR_NO_FILE;
    fail_to = &jb;
    int e = setjmp(jb);
    if (!e) {
        con_flush();
        set_background();
        rd_open_file(fh);
        pic_w = pic_h = 0;
        decode(draw && bw > 0 && bh > 0, x, y, bw, bh);
    }
    fail_to = outer;
    *w = pic_w;
    *h = pic_h;
    free_all();
    fs_close(fh);
    if (draw) part_x = part_y = part_w = part_h = 0;
    return e;
}

int jpeg_draw_mem(const uint8_t *data, uint32_t len, int x, int y, int scale, int *w, int *h) {
    jmp_buf jb, *outer = fail_to;
    fail_to = &jb;
    int e = setjmp(jb);
    if (!e) {
        con_flush();
        rd_open_mem(data, len);
        pic_w = pic_h = 0;
        jpeg_decode(scale > 0, x, y, 0, 0, scale > 0 ? scale : 1);
    }
    fail_to = outer;
    if (w) *w = pic_w;
    if (h) *h = pic_h;
    free_all();
    return e;
}

/* ---------------------------------------------------------------- INFLATE between files */

static cell in_fid, out_fid;
static uint8_t *in_buf;
static cell in_pos, in_len;
static int out_err;

static int fid_in(void) {
    if (in_pos >= in_len) {
        in_pos = 0;
        if (file_read(in_fid, in_buf, RD_BUF, &in_len) || in_len <= 0) {
            in_len = 0;
            return -1;
        }
    }
    return in_buf[in_pos++];
}

static void fid_out(const uint8_t *p, uint32_t n) {
    if (!out_err) out_err = file_write(out_fid, p, (cell)n);
    if (out_err) fail(out_err);
    keep_up();
}

int inflate_files(cell in, cell out) {
    jmp_buf jb, *outer = fail_to;
    fail_to = &jb;
    int e = setjmp(jb);
    if (!e) {
        in_fid = in;
        out_fid = out;
        out_err = 0;
        in_buf = get_mem(RD_BUF);
        in_pos = in_len = 0;
        inflate_run(fid_in, fid_out);
        /* the bytes read past the end of the stream go back */
        if (in_len - in_pos > 0 || zz->nbits >= 8) {
            uint64_t back = (uint64_t)(in_len - in_pos) + (uint64_t)(zz->nbits / 8);
            uint64_t at = file_tell(in);
            if (file_valid(in) && at >= back) file_seek(in, at - back);
        }
    }
    fail_to = outer;
    free_all();
    return e;
}

/* ---------------------------------------------------------------- reading the screen back */

static int flood_x = 0, flood_y = 0, flood_w = LCD_W, flood_h = LCD_H;

static bool clip(int *x, int *y, int *w, int *h) {
    if (*x < 0) *w += *x, *x = 0;
    if (*y < 0) *h += *y, *y = 0;
    if (*x + *w > LCD_W) *w = LCD_W - *x;
    if (*y + *h > LCD_H) *h = LCD_H - *y;
    return *w > 0 && *h > 0;
}

/* FLOOD: the area of one colour around x y, inside the flood box, in the drawing colour */
int flood_fill(int x, int y, uint16_t color) {
    jmp_buf jb, *outer = fail_to;
    fail_to = &jb;
    int e = setjmp(jb);
    if (!e) {
        con_flush();
        int bx = flood_x, by = flood_y, bw = flood_w, bh = flood_h;
        if (!clip(&bx, &by, &bw, &bh) || x < bx || y < by || x >= bx + bw || y >= by + bh) goto done;
        uint16_t target = 0, *row = get_mem((size_t)bw * 2);
        lcd_read_rect(x, y, 1, 1, &target);
        if (target == color) goto done;
        int stride = (bw + 7) / 8;
        uint8_t *mask = get_mem((size_t)stride * bh);   /* the pixels of the target colour */
        for (int r = 0; r < bh; r++) {
            if (!lcd_read_rect(bx, by + r, bw, 1, row)) fail(ERR_UNSUPPORTED);
            for (int i = 0; i < bw; i++)
                if (row[i] == target) mask[r * stride + i / 8] |= (uint8_t)(1 << (i & 7));
            keep_up();
        }
#define SET(px, py) (mask[(py) * stride + (px) / 8] & (1 << ((px) & 7)))
#define CLR(px, py) (mask[(py) * stride + (px) / 8] &= (uint8_t) ~(1 << ((px) & 7)))
        enum { STACK = 2048 };
        int16_t *stk = get_mem(STACK * 4);
        int sp = 0;
        stk[sp++] = (int16_t)(x - bx);
        stk[sp++] = (int16_t)(y - by);
        while (sp) {
            int py = stk[--sp], px = stk[--sp];
            if (!SET(px, py)) continue;
            int l = px, r = px;
            while (l > 0 && SET(l - 1, py)) l--;
            while (r < bw - 1 && SET(r + 1, py)) r++;
            for (int i = l; i <= r; i++) CLR(i, py);
            lcd_fill_rect(bx + l, by + py, r - l + 1, 1, color);
            for (int ny = py - 1; ny <= py + 1; ny += 2) {   /* the runs above and below to do next */
                if (ny < 0 || ny >= bh) continue;
                for (int i = l; i <= r; i++) {
                    if (!SET(i, ny)) continue;
                    if (sp < STACK * 2 - 2) {
                        stk[sp++] = (int16_t)i;
                        stk[sp++] = (int16_t)ny;
                    }
                    while (i <= r && SET(i, ny)) i++;
                }
            }
            keep_up();
        }
#undef SET
#undef CLR
    }
done:
    fail_to = outer;
    free_all();
    return e;
}

/* SAVE-BMP: a part of the screen as a 24-bit BMP file */
int save_bmp(const char *path, int x, int y, int w, int h) {
    if (!clip(&x, &y, &w, &h)) return ERR_RANGE;
    if (!fs_ready()) return ERR_NO_MEDIA;
    void *fh;
    if (fs_open(path, FS_WRITE | FS_CREATE | FS_TRUNC, &fh)) return ERR_CREATE_FILE;
    jmp_buf jb, *outer = fail_to;
    fail_to = &jb;
    int e = setjmp(jb);
    if (!e) {
        con_flush();
        uint32_t stride = ((uint32_t)w * 3 + 3) & ~3u, size = 54 + stride * (uint32_t)h;
        uint8_t hd[54] = {'B', 'M'};
        uint32_t v[] = {size, 0, 54, 40, (uint32_t)w, (uint32_t)h};
        for (int i = 0; i < 6; i++)
            for (int k = 0; k < 4; k++) hd[2 + 4 * i + k] = (uint8_t)(v[i] >> (8 * k));
        hd[26] = 1;
        hd[28] = 24;
        for (int k = 0; k < 4; k++) hd[34 + k] = (uint8_t)((stride * (uint32_t)h) >> (8 * k));
        hd[38] = hd[42] = 0x13, hd[39] = hd[43] = 0x0B;   /* 2835 pixels a metre */
        uint32_t put;
        if (fs_write(fh, hd, 54, &put) || put != 54) fail(ERR_WRITE_FILE);
        uint16_t *px = get_mem((size_t)w * 2);
        uint8_t *out = get_mem(stride);
        for (int r = h - 1; r >= 0; r--) {   /* the bottom row first */
            if (!lcd_read_rect(x, y + r, w, 1, px)) fail(ERR_UNSUPPORTED);
            for (int i = 0; i < w; i++) {
                uint16_t c = px[i];
                int R = (c >> 11) & 31, G = (c >> 5) & 63, B = c & 31;
                out[3 * i] = (uint8_t)(B << 3 | B >> 2);
                out[3 * i + 1] = (uint8_t)(G << 2 | G >> 4);
                out[3 * i + 2] = (uint8_t)(R << 3 | R >> 2);
            }
            if (fs_write(fh, out, stride, &put) || put != stride) fail(ERR_WRITE_FILE);
            keep_up();
        }
    }
    fail_to = outer;
    free_all();
    if (fs_close(fh) && !e) e = ERR_WRITE_FILE;
    return e;
}

/* ---------------------------------------------------------------- the words */

static void w_image_size(void) { /* ( c-addr u -- w h ior ) */
    cell n = pop();
    const char *s = (const char *)pop();
    int w, h;
    int e = image_file(cstr_tmp(s, n), false, 0, 0, 0, 0, &w, &h);
    push(w);
    push(h);
    push(e);
}

static void w_image_draw(void) { /* ( c-addr u x y w h -- ior ) */
    cell bh = pop(), bw = pop(), y = pop(), x = pop(), n = pop();
    const char *s = (const char *)pop();
    int w, h;
    push(image_file(cstr_tmp(s, n), true, (int)x, (int)y, (int)bw, (int)bh, &w, &h));
}

static void w_image_part(void) { /* ( x y w h -- ) */
    part_h = (int)pop();
    part_w = (int)pop();
    part_y = (int)pop();
    part_x = (int)pop();
}

static void w_jpeg_draw(void) { /* ( addr u x y -- ior ) */
    cell y = pop(), x = pop(), n = pop();
    const uint8_t *a = (const uint8_t *)pop();
    push(jpeg_draw_mem(a, (uint32_t)n, (int)x, (int)y, 1, NULL, NULL));
}

static void w_jpeg_size(void) { /* ( addr u -- w h ior ) */
    cell n = pop();
    const uint8_t *a = (const uint8_t *)pop();
    int w = 0, h = 0;
    int e = jpeg_draw_mem(a, (uint32_t)n, 0, 0, 0, &w, &h);
    push(w);
    push(h);
    push(e);
}

static void w_inflate(void) { /* ( fid-in fid-out -- ior ) */
    cell out = pop(), in = pop();
    if (!file_valid(in) || !file_valid(out)) {
        push(ERR_FILE_IO);
        return;
    }
    push(inflate_files(in, out));
}

static void w_read_rect(void) { /* ( addr x y w h -- ) */
    int h = (int)pop(), w = (int)pop(), y = (int)pop(), x = (int)pop();
    uint16_t *dst = (uint16_t *)pop();
    con_flush();
    for (int r = 0; r < h; r++) {
        int yy = y + r, x0 = x, ww = w, off = 0;
        if (yy < 0 || yy >= LCD_H) continue;
        if (x0 < 0) off = -x0, ww += x0, x0 = 0;
        if (x0 + ww > LCD_W) ww = LCD_W - x0;
        if (ww <= 0) continue;
        lcd_read_rect(x0, yy, ww, 1, dst + r * w + off);
    }
}

static void w_flood(void) { /* ( x y -- ) */
    int y = (int)pop(), x = (int)pop();
    int e = flood_fill(x, y, gcolor);
    if (e) forth_throw(e);
}

static void w_flood_box(void) { /* ( x y w h -- ) */
    flood_h = (int)pop();
    flood_w = (int)pop();
    flood_y = (int)pop();
    flood_x = (int)pop();
}

static void w_save_bmp(void) { /* ( x y w h c-addr u -- ior ) */
    cell n = pop();
    const char *s = (const char *)pop();
    int h = (int)pop(), w = (int)pop(), y = (int)pop(), x = (int)pop();
    push(save_bmp(cstr_tmp(s, n), x, y, w, h));
}

static void need_psram(uint32_t addr, uint32_t n) {
    uint32_t sz = hal_psram_size();
    if (!sz) forth_throw_msg(ERR_UNSUPPORTED, "no PSRAM");
    if (addr >= sz || n > sz - addr) forth_throw(ERR_BAD_ADDR);
}

static void w_screen_to_psram(void) { /* ( paddr x y w h -- ) */
    int h = (int)pop(), w = (int)pop(), y = (int)pop(), x = (int)pop();
    uint32_t pa = (uint32_t)pop();
    if (!clip(&x, &y, &w, &h)) return;
    need_psram(pa, (uint32_t)w * (uint32_t)h * 2);
    con_flush();
    uint16_t row[LCD_W];
    for (int r = 0; r < h; r++) {
        lcd_read_rect(x, y + r, w, 1, row);
        hal_psram_write(pa + (uint32_t)r * (uint32_t)w * 2, row, (uint32_t)w * 2);
    }
}

static void w_psram_to_screen(void) { /* ( paddr x y w h -- ) */
    int h = (int)pop(), w = (int)pop(), y = (int)pop(), x = (int)pop();
    uint32_t pa = (uint32_t)pop();
    if (!clip(&x, &y, &w, &h)) return;
    need_psram(pa, (uint32_t)w * (uint32_t)h * 2);
    con_flush();
    uint16_t row[LCD_W];
    for (int r = 0; r < h; r++) {
        hal_psram_read(pa + (uint32_t)r * (uint32_t)w * 2, row, (uint32_t)w * 2);
        lcd_blit(x, y + r, w, 1, row);
    }
}

const cword_t image_words[] = {
    {"IMAGE-SIZE", w_image_size, 0},
    {"IMAGE-DRAW", w_image_draw, 0},
    {"IMAGE-PART", w_image_part, 0},
    {"JPEG-DRAW", w_jpeg_draw, 0},
    {"JPEG-SIZE", w_jpeg_size, 0},
    {"INFLATE", w_inflate, 0},
    {"READ-RECT", w_read_rect, 0},
    {"FLOOD", w_flood, 0},
    {"FLOOD-BOX", w_flood_box, 0},
    {"SAVE-BMP", w_save_bmp, 0},
    {"SCREEN>PSRAM", w_screen_to_psram, 0},
    {"PSRAM>SCREEN", w_psram_to_screen, 0},
    {0, 0, 0}};
