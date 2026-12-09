/* CalcForth graphics.  SPDX-License-Identifier: MIT */
#ifndef GFX_H
#define GFX_H
#include <stdint.h>
#include <stdbool.h>

void gfx_plot(int x, int y, uint16_t c);
void gfx_line(int x0, int y0, int x1, int y1, uint16_t c);
void gfx_rect(int x, int y, int w, int h, uint16_t c);
void gfx_fill_rect(int x, int y, int w, int h, uint16_t c);
void gfx_circle(int xc, int yc, int r, uint16_t c);
void gfx_fill_circle(int xc, int yc, int r, uint16_t c);
void gfx_ellipse(int xc, int yc, int rx, int ry, uint16_t c);
void gfx_fill_ellipse(int xc, int yc, int rx, int ry, uint16_t c);
void gfx_triangle(int x0, int y0, int x1, int y1, int x2, int y2, uint16_t c);
void gfx_fill_triangle(int x0, int y0, int x1, int y1, int x2, int y2, uint16_t c);
void gfx_blit(int x, int y, int w, int h, const uint16_t *px);

/* music.c */
bool music_play(const char *mml, int len);
void music_stop(void);
bool music_playing(void);
void music_service(void);
void music_tone(int freq, int ms);
void music_set_volume(int v);
int  music_volume(void);

#endif
