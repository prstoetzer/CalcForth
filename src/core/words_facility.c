/*
 * CalcForth Facility word set: screen control, extended keys,
 * time and date, structures.
 *
 * SPDX-License-Identifier: MIT
 */
#include <stdio.h>
#include <string.h>
#include "forth.h"
#include "hal.h"
#include "console.h"
#include "clock.h"

static void emit_str(const char *s) { forth_type(s, (cell)strlen(s)); }

static void w_page(void) {
    emit_str("\033[2J\033[H");
    vm.out_col = 0;
}

static void w_at_xy(void) {
    cell y = pop(), x = pop();
    char buf[48];
    snprintf(buf, sizeof buf, "\033[%ld;%ldH", (long)y + 1, (long)x + 1);
    emit_str(buf);
    vm.out_col = x;
}

static void w_at_xy_q(void) {
    int x, y;
    con_get_xy(&x, &y);
    push(x);
    push(y);
}

static void w_form(void) {
    push(hal_console_rows());
    push(hal_console_cols());
}

static void w_ekey(void) { push(forth_key_raw()); }
static void w_ekey_q(void) { push(FLAG(forth_key_avail())); }
static void w_emit_q(void) { push(FTRUE); }

static void w_ekey_to_char(void) {
    cell x = pop();
    int base = (int)(x & 0xFF);
    if (base < 0x80 && !(x & KMOD_ALT)) {
        push(base);
        push(FTRUE);
    } else {
        push(x);
        push(FFALSE);
    }
}

static void w_ekey_to_fkey(void) {
    cell x = pop();
    int base = (int)(x & 0xFF);
    push(x);
    push(FLAG(base >= 0x80 || (x & KMOD_ALT)));
}

static void push_tm(const clock_tm_t *tm) {
    push(tm->sec);
    push(tm->min);
    push(tm->hour);
    push(tm->day);
    push(tm->mon);
    push(tm->year);
}

static void w_time_and_date(void) {
    clock_tm_t tm;
    clock_local(&tm, NULL);
    push_tm(&tm);
}

static void w_utc_time_and_date(void) {
    clock_tm_t tm;
    clock_utc_tm(&tm);
    push_tm(&tm);
}

static void w_timezone(void) {
    cell m = pop();
    if (m < -14 * 60 || m > 14 * 60) forth_throw(ERR_RANGE);
    clock_set_fixed((int)m);
}
static void w_timezone_fetch(void) { push(clock_minutes()); }

/* TZ ( c-addr u -- )  a POSIX rule such as EST5EDT,M3.2.0,M11.1.0, or a zone name */
static void w_tz(void) {
    cell u = pop();
    const char *s = (const char *)pop();
    if (u < 0 || clock_set_rule(s, (size_t)u))
        forth_throw_msg(ERR_ARG_TYPE, "unknown time zone (try a rule such as EST5EDT,M3.2.0,M11.1.0)");
}
/* TZ-NAME ( n -- c-addr u ): the n-th place TZ knows by name; 0 0 past the last */
static void w_tz_name(void) {
    const char *z = clock_zone_name((int)pop());
    push((cell)z);
    push(z ? (cell)strlen(z) : 0);
}
static void w_tz_fetch(void) {
    const char *r = clock_rule();
    push((cell)r);
    push((cell)strlen(r));
}

static void w_clock_set_q(void) { push(FLAG(hal_time_valid())); }

static void w_set_time(void) {
    cell y = pop(), mo = pop(), d = pop(), h = pop(), m = pop(), s = pop();
    if (mo < 1 || mo > 12 || d < 1 || d > 31 || h < 0 || h > 23 || m < 0 || m > 59 || s < 0 || s > 59)
        forth_throw(ERR_RANGE);
    clock_set_local((int)s, (int)m, (int)h, (int)d, (int)mo, (int)y);
}

/* ---------------- structures ---------------- */
extern cell create_word(cell token);

static void field_run(void) {
    cell *body = (cell *)vm.cur_w + 2;
    if (vm.sp >= vm.sp0) forth_throw(ERR_STACK_UNDER);
    vm.sp[0] += body[0];
}

static cell field_idx = -1;
static void make_field(cell offset) {
    if (field_idx < 0)
        for (int i = 0; i < cword_count; i++)
            if (cfunc_table[i] == field_run) field_idx = i;
    create_word(T_CFUNC);
    comma(field_idx);
    comma(offset);
}

static void w_begin_structure(void) {
    create_word(T_DOCON);
    cell a = here();
    comma(0);
    push(a);
    push(0);
}

static void w_end_structure(void) {
    cell n = pop();
    *(cell *)pop() = n;
}

static void w_plus_field(void) {
    cell n2 = pop(), n1 = pop();
    make_field(n1);
    push(n1 + n2);
}

static void aligned_field(cell align, cell size) {
    cell n1 = (cell)ALIGN_UP(pop(), align);
    make_field(n1);
    push(n1 + size);
}
static void w_field(void) { aligned_field(CELLSZ, CELLSZ); }
static void w_cfield(void) { aligned_field(1, 1); }
static void w_wfield(void) { aligned_field(2, 2); }
static void w_ffield(void) { aligned_field(CELLSZ, FLOATSZ); }
static void w_sffield(void) { aligned_field(4, 4); }
static void w_dffield(void) { aligned_field(CELLSZ, 8); }

#define KCONST(name, val) \
    static void name(void) { push(val); }
KCONST(k_left, K_LEFT)
KCONST(k_right, K_RIGHT)
KCONST(k_up, K_UP)
KCONST(k_down, K_DOWN)
KCONST(k_home, K_HOME)
KCONST(k_end, K_END)
KCONST(k_prior, K_PGUP)
KCONST(k_next, K_PGDN)
KCONST(k_insert, K_INSERT)
KCONST(k_delete, K_DELETE)
KCONST(k_f1, K_F1)
KCONST(k_f2, K_F2)
KCONST(k_f3, K_F3)
KCONST(k_f4, K_F4)
KCONST(k_f5, K_F5)
KCONST(k_f6, K_F6)
KCONST(k_f7, K_F7)
KCONST(k_f8, K_F8)
KCONST(k_f9, K_F9)
KCONST(k_f10, K_F10)
KCONST(k_f11, K_F11)
KCONST(k_f12, K_F12)
KCONST(k_esc, K_ESC)
KCONST(k_enter, K_ENTER)
KCONST(k_bs, K_BS)
KCONST(k_tab, K_TAB)
KCONST(k_shift, KMOD_SHIFT)
KCONST(k_ctrl, KMOD_CTRL)
KCONST(k_alt, KMOD_ALT)

const cword_t facility_words[] = {
    {"PAGE", w_page, 0},
    {"CLS", w_page, 0},
    {"AT-XY", w_at_xy, 0},
    {"AT-XY?", w_at_xy_q, 0},
    {"FORM", w_form, 0},
    {"EKEY", w_ekey, 0},
    {"EKEY?", w_ekey_q, 0},
    {"EMIT?", w_emit_q, 0},
    {"EKEY>CHAR", w_ekey_to_char, 0},
    {"EKEY>FKEY", w_ekey_to_fkey, 0},
    {"TIME&DATE", w_time_and_date, 0},
    {"SET-TIME", w_set_time, 0},
    {"TIMEZONE", w_timezone, 0},
    {"TIMEZONE@", w_timezone_fetch, 0},
    {"TZ", w_tz, 0},
    {"TZ@", w_tz_fetch, 0},
    {"TZ-NAME", w_tz_name, 0},
    {"UTC-TIME&DATE", w_utc_time_and_date, 0},
    {"CLOCK-SET?", w_clock_set_q, 0},
    {"BEGIN-STRUCTURE", w_begin_structure, 0},
    {"END-STRUCTURE", w_end_structure, 0},
    {"+FIELD", w_plus_field, 0},
    {"FIELD:", w_field, 0},
    {"CFIELD:", w_cfield, 0},
    {"WFIELD:", w_wfield, 0},
    {"FFIELD:", w_ffield, 0},
    {"SFFIELD:", w_sffield, 0},
    {"DFFIELD:", w_dffield, 0},
    {"K-LEFT", k_left, 0},
    {"K-RIGHT", k_right, 0},
    {"K-UP", k_up, 0},
    {"K-DOWN", k_down, 0},
    {"K-HOME", k_home, 0},
    {"K-END", k_end, 0},
    {"K-PRIOR", k_prior, 0},
    {"K-NEXT", k_next, 0},
    {"K-INSERT", k_insert, 0},
    {"K-DELETE", k_delete, 0},
    {"K-F1", k_f1, 0},
    {"K-F2", k_f2, 0},
    {"K-F3", k_f3, 0},
    {"K-F4", k_f4, 0},
    {"K-F5", k_f5, 0},
    {"K-F6", k_f6, 0},
    {"K-F7", k_f7, 0},
    {"K-F8", k_f8, 0},
    {"K-F9", k_f9, 0},
    {"K-F10", k_f10, 0},
    {"K-F11", k_f11, 0},
    {"K-F12", k_f12, 0},
    {"K-ESC", k_esc, 0},
    {"K-ENTER", k_enter, 0},
    {"K-BS", k_bs, 0},
    {"K-TAB", k_tab, 0},
    {"K-SHIFT-MASK", k_shift, 0},
    {"K-CTRL-MASK", k_ctrl, 0},
    {"K-ALT-MASK", k_alt, 0},
    {0, 0, 0}};

const cword_t internal_facility_words[] = {
    {"(field)", field_run, 0},
    {0, 0, 0}};
