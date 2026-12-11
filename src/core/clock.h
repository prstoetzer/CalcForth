/* CalcForth local time: fixed offsets and POSIX TZ rules.  SPDX-License-Identifier: MIT */
#ifndef CLOCK_H
#define CLOCK_H
#include <stdint.h>
#include <stdbool.h>
#include <stddef.h>

typedef struct {
    int sec, min, hour; /* 0-59, 0-59, 0-23 */
    int day, mon, year; /* 1-31, 1-12, e.g. 2026 */
    int wday, yday;     /* 0-6 from Sunday, 0-365 */
} clock_tm_t;

int64_t clock_days_from_civil(int y, int m, int d); /* days since 1970-01-01 */
void clock_civil(int64_t t, clock_tm_t *tm);        /* unix seconds -> date and time */
int64_t clock_utc(void);                            /* unix time now, seconds */

int  clock_offset(int64_t utc, const char **abbr);  /* local offset at utc, seconds east of UTC */
void clock_local(clock_tm_t *tm, const char **abbr); /* local time now; abbr NULL if unnamed */
void clock_utc_tm(clock_tm_t *tm);                   /* UTC now */
void clock_set_local(int sec, int min, int hour, int day, int mon, int year);

void clock_set_fixed(int minutes);                  /* TIMEZONE */
int  clock_set_rule(const char *s, size_t n);       /* TZ: 0, or -1 for a rule it can't read */
const char *clock_rule(void);                       /* the TZ text, "" for a fixed offset */
int  clock_minutes(void);                           /* offset in use now, minutes east of UTC */
const char *clock_zone_name(int i);                 /* the i-th zone TZ knows by name, NULL past the end */
#endif
