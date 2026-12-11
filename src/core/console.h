/* CalcForth LCD text console.  SPDX-License-Identifier: MIT */
#ifndef CONSOLE_H
#define CONSOLE_H
#include <stdint.h>
#include <stdbool.h>

#define CON_MAX_COLS 64
#define CON_MAX_ROWS 40
#define STATUS_H 8

bool con_ready(void);
void con_init(void);
void con_putc(int c);
void con_write(const char *s, int n);
void con_flush(void);
void con_cursor_show(bool on);
void con_cursor_tick(void);
void con_cursor_enable(bool on);
void con_cursor_keep(void);   /* CURSOR-TICK */
int  con_cols(void);
int  con_rows(void);
void con_get_xy(int *x, int *y);
void con_at_xy(int x, int y);
void con_page(void);
bool con_set_font(int n);
int  con_font(void);
int  con_font_w(void);
int  con_font_h(void);
void con_ink(int idx);
void con_paper(int idx);
int  con_get_ink(void);
int  con_get_paper(void);
void con_set_palette(int idx, uint16_t rgb565);
uint16_t con_get_palette(int idx);
void con_status_enable(bool on);
bool con_status_enabled(void);
void con_status_set(const char *left, const char *right);
void con_redraw(void);
void con_draw_text_px(int x, int y, const char *s, int n, uint16_t fg, uint16_t bg, bool transparent);
uint32_t con_scroll_count(void);
void con_set_cell(int x, int y, int ch, int attr);  /* direct cell write (editor) */
int  con_attr(int fg, int bg);
void con_bell(void);

/* terminal emulation (TERMINAL-MODE): 0 CalcForth, 1 VT100/xterm, 2 VT52, 3 dumb */
void con_set_term(int mode);
int  con_term_mode(void);
bool con_term_app_cursor(void);           /* DECCKM: cursor keys send ESC O */
int  con_term_reply(uint8_t *out, int max); /* bytes owed to the remote computer */

#endif
