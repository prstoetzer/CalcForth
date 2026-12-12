/*
 * CalcForth: the console as a byte stream, for file transfers over the
 * serial links (CONSOLE-PORT), and checksums: CRC-16 (XMODEM, YMODEM,
 * ZMODEM and Kermit's), CRC-32 (ZMODEM, ZIP) and SHA-256 (checking files
 * that came over the air against a release's manifest).
 *
 * SPDX-License-Identifier: MIT
 */
#include <string.h>
#include "forth.h"
#include "hal.h"

/* ---------------------------------------------------------------- CRCs */
static uint16_t crc16_tab[256];
static uint32_t crc32_tab[256];

static void crc_tables(void) {
    if (crc32_tab[1]) return;
    for (uint32_t n = 0; n < 256; n++) {
        uint32_t c = n;
        for (int k = 0; k < 8; k++) c = (c & 1) ? 0xEDB88320u ^ (c >> 1) : c >> 1;
        crc32_tab[n] = c;
        uint32_t d = n << 8;
        for (int k = 0; k < 8; k++) d = (d & 0x8000) ? (d << 1) ^ 0x1021 : d << 1;
        crc16_tab[n] = (uint16_t)d;
    }
}

uint32_t crc32_update(uint32_t crc, const uint8_t *p, size_t n) {
    crc_tables();
    crc = ~crc;
    for (size_t i = 0; i < n; i++) crc = crc32_tab[(crc ^ p[i]) & 0xFF] ^ (crc >> 8);
    return ~crc;
}

/* CRC16 ( u1 c-addr u -- u2 ) CRC-16/XMODEM (polynomial $1021, as XMODEM,
 * YMODEM and ZMODEM use it), carried on from u1: start with 0 */
static void w_crc16(void) {
    cell n = pop();
    const uint8_t *p = (const uint8_t *)pop();
    uint32_t c = (uint32_t)pop() & 0xFFFF;
    crc_tables();
    for (cell i = 0; i < n; i++) c = ((c << 8) ^ crc16_tab[((c >> 8) ^ p[i]) & 0xFF]) & 0xFFFF;
    push((cell)c);
}

/* CRC32 ( u1 c-addr u -- u2 ) CRC-32 (as ZIP, PNG and ZMODEM use it),
 * carried on from u1: start with 0 */
static void w_crc32(void) {
    cell n = pop();
    const uint8_t *p = (const uint8_t *)pop();
    uint32_t c = (uint32_t)pop();
    push((cell)crc32_update(c, p, n > 0 ? (size_t)n : 0));
}

/* ---------------------------------------------------------------- SHA-256 */
static const uint32_t K[64] = {
    0x428a2f98, 0x71374491, 0xb5c0fbcf, 0xe9b5dba5, 0x3956c25b, 0x59f111f1, 0x923f82a4, 0xab1c5ed5,
    0xd807aa98, 0x12835b01, 0x243185be, 0x550c7dc3, 0x72be5d74, 0x80deb1fe, 0x9bdc06a7, 0xc19bf174,
    0xe49b69c1, 0xefbe4786, 0x0fc19dc6, 0x240ca1cc, 0x2de92c6f, 0x4a7484aa, 0x5cb0a9dc, 0x76f988da,
    0x983e5152, 0xa831c66d, 0xb00327c8, 0xbf597fc7, 0xc6e00bf3, 0xd5a79147, 0x06ca6351, 0x14292967,
    0x27b70a85, 0x2e1b2138, 0x4d2c6dfc, 0x53380d13, 0x650a7354, 0x766a0abb, 0x81c2c92e, 0x92722c85,
    0xa2bfe8a1, 0xa81a664b, 0xc24b8b70, 0xc76c51a3, 0xd192e819, 0xd6990624, 0xf40e3585, 0x106aa070,
    0x19a4c116, 0x1e376c08, 0x2748774c, 0x34b0bcb5, 0x391c0cb3, 0x4ed8aa4a, 0x5b9cca4f, 0x682e6ff3,
    0x748f82ee, 0x78a5636f, 0x84c87814, 0x8cc70208, 0x90befffa, 0xa4506ceb, 0xbef9a3f7, 0xc67178f2};

#define ROR(x, n) (((x) >> (n)) | ((x) << (32 - (n))))

static void sha256_block(sha256_t *s, const uint8_t *b) {
    uint32_t w[64], a, bb, c, d, e, f, g, h;
    for (int i = 0; i < 16; i++)
        w[i] = (uint32_t)b[4 * i] << 24 | (uint32_t)b[4 * i + 1] << 16 | (uint32_t)b[4 * i + 2] << 8 | b[4 * i + 3];
    for (int i = 16; i < 64; i++) {
        uint32_t s0 = ROR(w[i - 15], 7) ^ ROR(w[i - 15], 18) ^ (w[i - 15] >> 3);
        uint32_t s1 = ROR(w[i - 2], 17) ^ ROR(w[i - 2], 19) ^ (w[i - 2] >> 10);
        w[i] = w[i - 16] + s0 + w[i - 7] + s1;
    }
    a = s->h[0], bb = s->h[1], c = s->h[2], d = s->h[3], e = s->h[4], f = s->h[5], g = s->h[6], h = s->h[7];
    for (int i = 0; i < 64; i++) {
        uint32_t t1 = h + (ROR(e, 6) ^ ROR(e, 11) ^ ROR(e, 25)) + ((e & f) ^ (~e & g)) + K[i] + w[i];
        uint32_t t2 = (ROR(a, 2) ^ ROR(a, 13) ^ ROR(a, 22)) + ((a & bb) ^ (a & c) ^ (bb & c));
        h = g, g = f, f = e, e = d + t1, d = c, c = bb, bb = a, a = t1 + t2;
    }
    s->h[0] += a, s->h[1] += bb, s->h[2] += c, s->h[3] += d, s->h[4] += e, s->h[5] += f, s->h[6] += g, s->h[7] += h;
}

void sha256_init(sha256_t *s) {
    static const uint32_t h0[8] = {0x6a09e667, 0xbb67ae85, 0x3c6ef372, 0xa54ff53a,
                                   0x510e527f, 0x9b05688c, 0x1f83d9ab, 0x5be0cd19};
    memcpy(s->h, h0, sizeof h0);
    s->len = 0;
    s->n = 0;
}

void sha256_add(sha256_t *s, const void *data, size_t n) {
    const uint8_t *p = (const uint8_t *)data;
    s->len += n;
    while (n) {
        size_t k = 64 - s->n;
        if (k > n) k = n;
        memcpy(s->buf + s->n, p, k);
        s->n += (uint32_t)k, p += k, n -= k;
        if (s->n == 64) {
            sha256_block(s, s->buf);
            s->n = 0;
        }
    }
}

void sha256_end(sha256_t *s, uint8_t out[32]) {
    uint64_t bits = s->len * 8;
    uint8_t pad = 0x80, zero = 0;
    sha256_add(s, &pad, 1);
    while (s->n != 56) sha256_add(s, &zero, 1);
    uint8_t l[8];
    for (int i = 0; i < 8; i++) l[i] = (uint8_t)(bits >> (56 - 8 * i));
    sha256_add(s, l, 8);
    for (int i = 0; i < 8; i++) {
        out[4 * i] = (uint8_t)(s->h[i] >> 24);
        out[4 * i + 1] = (uint8_t)(s->h[i] >> 16);
        out[4 * i + 2] = (uint8_t)(s->h[i] >> 8);
        out[4 * i + 3] = (uint8_t)s->h[i];
    }
}

static sha256_t word_sha;
static uint8_t word_digest[32];

/* SHA256-INIT ( -- ) SHA256-ADD ( c-addr u -- ) SHA256-END ( -- c-addr 32 ):
 * the SHA-256 of all the bytes added since SHA256-INIT */
static void w_sha256_init(void) { sha256_init(&word_sha); }
static void w_sha256_add(void) {
    cell n = pop();
    const void *p = (const void *)pop();
    if (n > 0) sha256_add(&word_sha, p, (size_t)n);
}
static void w_sha256_end(void) {
    sha256_end(&word_sha, word_digest);
    sha256_init(&word_sha);
    push((cell)word_digest);
    push(32);
}

/* ---------------------------------------------------------------- the console port */
/* CONSOLE-PORT ( -- fileid ior ): the console's serial links as a file id,
 * byte for byte, until CLOSE-FILE (io.c) */
static void w_console_port(void) {
    cell fid = 0;
    int r = io_port_open(&fid);
    push(fid);
    push(r);
}

/* >BASE64 ( c-addr u buf -- buf u2 ): u bytes as base64 (RFC 4648), into
 * buf, which needs room for 4 characters for each 3 bytes or part of 3 */
static const char b64[] = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789+/";
static void w_to_base64(void) {
    char *out = (char *)pop();
    cell n = pop();
    const uint8_t *in = (const uint8_t *)pop();
    cell k = 0;
    for (cell i = 0; i < n; i += 3) {
        uint32_t v = (uint32_t)in[i] << 16;
        if (i + 1 < n) v |= (uint32_t)in[i + 1] << 8;
        if (i + 2 < n) v |= in[i + 2];
        out[k++] = b64[v >> 18 & 63];
        out[k++] = b64[v >> 12 & 63];
        out[k++] = i + 1 < n ? b64[v >> 6 & 63] : '=';
        out[k++] = i + 2 < n ? b64[v & 63] : '=';
    }
    push((cell)out);
    push(k);
}
/* BASE64> ( c-addr u buf -- buf u2 ): the bytes of base64 text, into buf
 * (3 for each 4 characters at most); spaces and line ends are passed over,
 * and u2 is -1 if the text is not base64 */
static void w_from_base64(void) {
    uint8_t *out = (uint8_t *)pop();
    cell n = pop();
    const char *in = (const char *)pop();
    uint32_t v = 0;
    int bits = 0, pad = 0;
    cell k = 0;
    for (cell i = 0; i < n; i++) {
        int c = (unsigned char)in[i], d;
        if (c == ' ' || c == '\t' || c == '\r' || c == '\n') continue;
        if (c == '=') {
            pad++;
            continue;
        }
        const char *p = c ? strchr(b64, c) : NULL;
        if (!p || pad) {
            push((cell)out);
            push(-1);
            return;
        }
        d = (int)(p - b64);
        v = v << 6 | (uint32_t)d;
        bits += 6;
        if (bits >= 8) {
            bits -= 8;
            out[k++] = (uint8_t)(v >> bits);
        }
    }
    push((cell)out);
    push(k);
}

const cword_t link_words[] = {
    {">BASE64", w_to_base64, 0},
    {"BASE64>", w_from_base64, 0},
    {"CRC16", w_crc16, 0},
    {"CRC32", w_crc32, 0},
    {"SHA256-INIT", w_sha256_init, 0},
    {"SHA256-ADD", w_sha256_add, 0},
    {"SHA256-END", w_sha256_end, 0},
    {"CONSOLE-PORT", w_console_port, 0},
    {NULL, NULL, 0},
};
