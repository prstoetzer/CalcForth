/*
 * CalcForth's pictures (image.c): JPEG, PNG, GIF and BMP files drawn on the
 * screen, DEFLATE, and reading the screen back.
 *
 * SPDX-License-Identifier: MIT
 */
#ifndef IMAGE_H
#define IMAGE_H
#include <stdbool.h>
#include <stdint.h>
#include "forth.h"

#define ERR_IMAGE_FORMAT (-331)   /* not a picture CalcForth can read, or a damaged one */
#define ERR_IMAGE_KIND (-332)     /* a kind of picture it does not show (progressive JPEG ...) */

extern uint16_t gcolor;           /* COLOR */

/* a picture file: its size, and drawn to fit the box x y bw bh (draw false: only the size) */
int image_file(const char *path, bool draw, int x, int y, int bw, int bh, int *w, int *h);
/* a JPEG in memory drawn at x y, scaled by 1/scale (1, 2, 4 or 8; 0: only its size) */
int jpeg_draw_mem(const uint8_t *data, uint32_t len, int x, int y, int scale, int *w, int *h);
/* DEFLATE data from one file id to another */
int inflate_files(cell in, cell out);
int flood_fill(int x, int y, uint16_t color);
int save_bmp(const char *path, int x, int y, int w, int h);

#endif
