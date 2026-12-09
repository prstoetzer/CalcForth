/* CalcForth ST7365P LCD driver (portable part).  SPDX-License-Identifier: MIT */
#ifndef CF_LCD_H
#define CF_LCD_H
#include <stdint.h>
#include <stdbool.h>

#define LCD_W 320
#define LCD_H 320
#define LCD_FRAME_H 480

#define RGB565(r, g, b) ((uint16_t)((((r) & 0xF8) << 8) | (((g) & 0xFC) << 3) | ((b) >> 3)))

bool lcd_init(void);
bool lcd_present(void);
void lcd_set_top_fixed(int lines);   /* fixed area at the top (status bar) */
int  lcd_top_fixed(void);
void lcd_scroll_reset(void);         /* scroll offset back to 0 */
void lcd_scroll_up(int lines);       /* hardware scroll of the scrolling area */
void lcd_fill_rect(int x, int y, int w, int h, uint16_t color);
void lcd_blit(int x, int y, int w, int h, const uint16_t *px);
void lcd_pixel(int x, int y, uint16_t color);
bool lcd_read_rect(int x, int y, int w, int h, uint16_t *px);
void lcd_display_on(bool on);
void lcd_clear_all(uint16_t color);  /* whole frame memory, scroll reset */

#endif
