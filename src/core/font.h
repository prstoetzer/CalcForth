/* CalcForth bitmap fonts.  SPDX-License-Identifier: MIT */
#ifndef FONT_H
#define FONT_H
#include <stdint.h>

typedef struct {
    uint8_t w, h;           /* cell size in pixels (w <= 8) */
    const uint8_t *bits;    /* 256 glyphs, h bytes each, MSB = left */
} font_t;

extern const font_t font_5x8, font_6x12, font_8x16;

#endif
