/*
 * CalcForth local time.  The HAL keeps the clock in UTC; this file turns
 * it into the local time used by TIME&DATE, SET-TIME, .TIME, the status
 * line and file dates, with either a fixed offset (TIMEZONE) or a POSIX
 * TZ rule (TZ) that changes to and from daylight saving time by itself:
 *
 *     EST5EDT,M3.2.0,M11.1.0        US Eastern
 *     CET-1CEST,M3.5.0,M10.5.0/3    Central Europe
 *     AEST-10AEDT,M10.1.0,M4.1.0/3  Sydney
 *
 * std offset [dst [offset] [,start[/time],end[/time]]]: offsets count
 * hours west of UTC, as in Unix; a change is Mm.w.d (month, week 1-5
 * with 5 the last, weekday 0-6 from Sunday), Jn (day 1-365 not counting
 * 29 February) or n (day 0-365), at 02:00 local time unless /time says
 * otherwise.  A few dozen zone names such as America/New_York are
 * translated to their rules.
 *
 * SPDX-License-Identifier: MIT
 */
#include <string.h>
#include "forth.h"
#include "hal.h"
#include "clock.h"

typedef struct {
    char kind;       /* 'M' month.week.day, 'J' day 1-365 without 29 Feb, 'n' day 0-365 */
    int8_t m, w, d;  /* M: month, week, weekday */
    int16_t n;       /* J and n: the day */
    int32_t at;      /* seconds after local midnight, may be negative or past 24 h */
} change_t;

static int mode;                  /* 0 the HAL's default, 1 a fixed offset, 2 a rule */
static int32_t fixed_off;         /* seconds east of UTC */
static int32_t std_off, dst_off;  /* seconds east of UTC */
static bool has_dst;
static change_t to_dst, to_std;
static char std_name[12], dst_name[12];
static char rule_text[64];

/* ---------------- calendar (after Howard Hinnant's algorithms) ---------------- */

int64_t clock_days_from_civil(int y, int m, int d) {
    y -= m <= 2;
    int64_t era = (y >= 0 ? y : y - 399) / 400;
    int64_t yoe = y - era * 400;
    int64_t doy = (153 * (m + (m > 2 ? -3 : 9)) + 2) / 5 + d - 1;
    int64_t doe = yoe * 365 + yoe / 4 - yoe / 100 + doy;
    return era * 146097 + doe - 719468;
}

static int weekday(int64_t days) { return (int)((days % 7 + 11) % 7); } /* 1970-01-01 was a Thursday */

void clock_civil(int64_t t, clock_tm_t *tm) {
    int64_t days = t / 86400, secs = t % 86400;
    if (secs < 0) {
        secs += 86400;
        days--;
    }
    tm->hour = (int)(secs / 3600);
    tm->min = (int)(secs / 60 % 60);
    tm->sec = (int)(secs % 60);
    tm->wday = weekday(days);
    int64_t z = days + 719468;
    int64_t era = (z >= 0 ? z : z - 146096) / 146097;
    int64_t doe = z - era * 146097;
    int64_t yoe = (doe - doe / 1460 + doe / 36524 - doe / 146096) / 365;
    int64_t doy = doe - (365 * yoe + yoe / 4 - yoe / 100);
    int64_t mp = (5 * doy + 2) / 153;
    tm->day = (int)(doy - (153 * mp + 2) / 5 + 1);
    tm->mon = (int)(mp < 10 ? mp + 3 : mp - 9);
    tm->year = (int)(yoe + era * 400 + (tm->mon <= 2));
    tm->yday = (int)(days - clock_days_from_civil(tm->year, 1, 1));
}

static bool leap(int y) { return (y % 4 == 0 && y % 100 != 0) || y % 400 == 0; }

static int month_days(int y, int m) {
    static const uint8_t md[12] = {31, 28, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31};
    return m == 2 && leap(y) ? 29 : md[m - 1];
}

int64_t clock_utc(void) {
    int64_t us = hal_utc_us();
    return us >= 0 ? us / 1000000 : -((999999 - us) / 1000000);
}

/* ---------------- offsets ---------------- */

/* local wall-clock time of a change in year y, as seconds since 1970 */
static int64_t change_local(const change_t *c, int y) {
    int64_t day;
    if (c->kind == 'M') {
        int64_t first = clock_days_from_civil(y, c->m, 1);
        int d = 1 + (c->d - weekday(first) + 7) % 7 + (c->w - 1) * 7;
        while (d > month_days(y, c->m)) d -= 7;
        day = first + d - 1;
    } else if (c->kind == 'J')
        day = clock_days_from_civil(y, 1, 1) + c->n - 1 + (leap(y) && c->n >= 60);
    else
        day = clock_days_from_civil(y, 1, 1) + c->n;
    return day * 86400 + c->at;
}

int clock_offset(int64_t utc, const char **abbr) {
    if (abbr) *abbr = NULL;
    if (mode == 0) return hal_tz_default(utc);
    if (mode == 1) return fixed_off;
    bool dst = false;
    if (has_dst) {
        clock_tm_t tm;
        clock_civil(utc + std_off, &tm);
        int64_t on = change_local(&to_dst, tm.year) - std_off;  /* the change to summer time, in UTC */
        int64_t off = change_local(&to_std, tm.year) - dst_off; /* and back */
        dst = on < off ? (utc >= on && utc < off) : !(utc >= off && utc < on);
    }
    if (abbr) *abbr = dst ? dst_name : std_name;
    return dst ? dst_off : std_off;
}

void clock_local(clock_tm_t *tm, const char **abbr) {
    int64_t t = clock_utc();
    clock_civil(t + clock_offset(t, abbr), tm);
}

void clock_utc_tm(clock_tm_t *tm) { clock_civil(clock_utc(), tm); }

int clock_minutes(void) { return clock_offset(clock_utc(), NULL) / 60; }

void clock_set_local(int sec, int min, int hour, int day, int mon, int year) {
    int64_t local = clock_days_from_civil(year, mon, day) * 86400 + (int64_t)hour * 3600 + min * 60 + sec;
    /* the offset depends on the moment, so settle it in two steps */
    int64_t utc = local - clock_offset(local, NULL);
    utc = local - clock_offset(utc, NULL);
    hal_set_utc_us(utc * 1000000);
}

void clock_set_fixed(int minutes) {
    mode = 1;
    fixed_off = minutes * 60;
    rule_text[0] = 0;
    hal_tz_changed();
}

const char *clock_rule(void) { return mode == 2 ? rule_text : ""; }

/* ---------------- reading TZ rules ---------------- */

static const char *zp, *ze; /* the text being read */

static bool is_alpha(char c) { return (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z'); }
static bool is_digit(char c) { return c >= '0' && c <= '9'; }
static bool lit(char c) { return zp < ze && *zp == c ? (zp++, true) : false; }

static bool number(int *v, int maxdigits) {
    int n = 0, k = 0;
    while (zp < ze && is_digit(*zp) && k < maxdigits) {
        n = n * 10 + (*zp++ - '0');
        k++;
    }
    *v = n;
    return k > 0;
}

static bool zone_name(char *out) {
    int n = 0;
    if (lit('<')) { /* quoted, such as <+0530> */
        while (zp < ze && *zp != '>') {
            char c = *zp++;
            if (!(is_alpha(c) || is_digit(c) || c == '+' || c == '-') || n >= 11) return false;
            out[n++] = c;
        }
        if (!lit('>')) return false;
    } else
        while (zp < ze && is_alpha(*zp)) {
            if (n >= 11) return false;
            out[n++] = *zp++;
        }
    out[n] = 0;
    return n >= 3;
}

/* [+|-]hh[:mm[:ss]] in seconds */
static bool hms(int32_t *out, int maxh) {
    int sign = lit('-') ? -1 : (lit('+'), 1);
    int h, m = 0, s = 0;
    if (!number(&h, 3) || h > maxh) return false;
    if (lit(':')) {
        if (!number(&m, 2) || m > 59) return false;
        if (lit(':') && (!number(&s, 2) || s > 59)) return false;
    }
    *out = sign * (h * 3600 + m * 60 + s);
    return true;
}

static bool change(change_t *c) {
    int a, b, d;
    if (lit('M')) {
        if (!number(&a, 2) || a < 1 || a > 12 || !lit('.') || !number(&b, 1) || b < 1 || b > 5 || !lit('.') ||
            !number(&d, 1) || d > 6)
            return false;
        c->kind = 'M';
        c->m = (int8_t)a;
        c->w = (int8_t)b;
        c->d = (int8_t)d;
    } else if (lit('J')) {
        if (!number(&a, 3) || a < 1 || a > 365) return false;
        c->kind = 'J';
        c->n = (int16_t)a;
    } else {
        if (!number(&a, 3) || a > 365) return false;
        c->kind = 'n';
        c->n = (int16_t)a;
    }
    c->at = 7200;
    return !lit('/') || hms(&c->at, 167);
}

/* zone names people know, and their rules (from the tz database) */
static const char *const zones[][2] = {
    {"America/New_York", "EST5EDT,M3.2.0,M11.1.0"},
    {"US/Eastern", "EST5EDT,M3.2.0,M11.1.0"},
    {"America/Toronto", "EST5EDT,M3.2.0,M11.1.0"},
    {"America/Chicago", "CST6CDT,M3.2.0,M11.1.0"},
    {"US/Central", "CST6CDT,M3.2.0,M11.1.0"},
    {"America/Denver", "MST7MDT,M3.2.0,M11.1.0"},
    {"US/Mountain", "MST7MDT,M3.2.0,M11.1.0"},
    {"America/Phoenix", "MST7"},
    {"US/Arizona", "MST7"},
    {"America/Los_Angeles", "PST8PDT,M3.2.0,M11.1.0"},
    {"US/Pacific", "PST8PDT,M3.2.0,M11.1.0"},
    {"America/Vancouver", "MST7"},
    {"America/Anchorage", "AKST9AKDT,M3.2.0,M11.1.0"},
    {"US/Alaska", "AKST9AKDT,M3.2.0,M11.1.0"},
    {"Pacific/Honolulu", "HST10"},
    {"US/Hawaii", "HST10"},
    {"America/Halifax", "AST4ADT,M3.2.0,M11.1.0"},
    {"America/St_Johns", "NST3:30NDT,M3.2.0,M11.1.0"},
    {"America/Puerto_Rico", "AST4"},
    {"America/Mexico_City", "CST6"},
    {"America/Sao_Paulo", "<-03>3"},
    {"America/Argentina/Buenos_Aires", "<-03>3"},
    {"Europe/London", "GMT0BST,M3.5.0/1,M10.5.0"},
    {"Europe/Dublin", "GMT0IST,M3.5.0/1,M10.5.0"},
    {"Europe/Lisbon", "WET0WEST,M3.5.0/1,M10.5.0"},
    {"Europe/Paris", "CET-1CEST,M3.5.0,M10.5.0/3"},
    {"Europe/Berlin", "CET-1CEST,M3.5.0,M10.5.0/3"},
    {"Europe/Madrid", "CET-1CEST,M3.5.0,M10.5.0/3"},
    {"Europe/Rome", "CET-1CEST,M3.5.0,M10.5.0/3"},
    {"Europe/Amsterdam", "CET-1CEST,M3.5.0,M10.5.0/3"},
    {"Europe/Brussels", "CET-1CEST,M3.5.0,M10.5.0/3"},
    {"Europe/Vienna", "CET-1CEST,M3.5.0,M10.5.0/3"},
    {"Europe/Zurich", "CET-1CEST,M3.5.0,M10.5.0/3"},
    {"Europe/Stockholm", "CET-1CEST,M3.5.0,M10.5.0/3"},
    {"Europe/Oslo", "CET-1CEST,M3.5.0,M10.5.0/3"},
    {"Europe/Copenhagen", "CET-1CEST,M3.5.0,M10.5.0/3"},
    {"Europe/Warsaw", "CET-1CEST,M3.5.0,M10.5.0/3"},
    {"Europe/Prague", "CET-1CEST,M3.5.0,M10.5.0/3"},
    {"Europe/Budapest", "CET-1CEST,M3.5.0,M10.5.0/3"},
    {"Europe/Athens", "EET-2EEST,M3.5.0/3,M10.5.0/4"},
    {"Europe/Helsinki", "EET-2EEST,M3.5.0/3,M10.5.0/4"},
    {"Europe/Kyiv", "EET-2EEST,M3.5.0/3,M10.5.0/4"},
    {"Europe/Bucharest", "EET-2EEST,M3.5.0/3,M10.5.0/4"},
    {"Europe/Moscow", "MSK-3"},
    {"Europe/Istanbul", "<+03>-3"},
    {"Africa/Lagos", "WAT-1"},
    {"Africa/Johannesburg", "SAST-2"},
    {"Africa/Nairobi", "EAT-3"},
    {"Asia/Dubai", "<+04>-4"},
    {"Asia/Kolkata", "IST-5:30"},
    {"Asia/Shanghai", "CST-8"},
    {"Asia/Hong_Kong", "HKT-8"},
    {"Asia/Singapore", "<+08>-8"},
    {"Asia/Tokyo", "JST-9"},
    {"Asia/Seoul", "KST-9"},
    {"Australia/Perth", "AWST-8"},
    {"Australia/Darwin", "ACST-9:30"},
    {"Australia/Adelaide", "ACST-9:30ACDT,M10.1.0,M4.1.0/3"},
    {"Australia/Brisbane", "AEST-10"},
    {"Australia/Sydney", "AEST-10AEDT,M10.1.0,M4.1.0/3"},
    {"Australia/Melbourne", "AEST-10AEDT,M10.1.0,M4.1.0/3"},
    {"Pacific/Auckland", "NZST-12NZDT,M9.5.0,M4.1.0/3"},
    {"UTC", "UTC0"},
    {"Etc/UTC", "UTC0"},
};

const char *clock_zone_name(int i) {
    return i >= 0 && i < (int)(sizeof zones / sizeof zones[0]) ? zones[i][0] : NULL;
}

static bool same_name(const char *s, size_t n, const char *z) {
    size_t k = strlen(z);
    if (k != n) return false;
    for (size_t i = 0; i < n; i++) {
        char a = s[i], b = z[i];
        if (a >= 'a' && a <= 'z') a = (char)(a - 32);
        if (b >= 'a' && b <= 'z') b = (char)(b - 32);
        if (a != b) return false;
    }
    return true;
}

int clock_set_rule(const char *s, size_t n) {
    while (n && (*s == ' ' || *s == '\t')) s++, n--;
    while (n && (s[n - 1] == ' ' || s[n - 1] == '\t')) n--;
    if (n == 0 || n >= sizeof rule_text) return -1;
    const char *rule = s;
    size_t rn = n;
    for (size_t i = 0; i < sizeof zones / sizeof zones[0]; i++)
        if (same_name(s, n, zones[i][0])) {
            rule = zones[i][1];
            rn = strlen(rule);
            break;
        }
    /* read into locals, so a bad rule leaves the clock alone */
    char sn[12], dn[12] = "";
    int32_t so, dof;
    bool hd = false;
    change_t a = {'M', 3, 2, 0, 0, 7200}, b = {'M', 11, 1, 0, 0, 7200}; /* US rules unless given */
    zp = rule;
    ze = rule + rn;
    if (!zone_name(sn) || !hms(&so, 24)) return -1;
    so = -so; /* TZ counts west of UTC */
    dof = so + 3600;
    if (zp < ze && *zp != ',') {
        if (!zone_name(dn)) return -1;
        hd = true;
        if (zp < ze && *zp != ',') {
            if (!hms(&dof, 24)) return -1;
            dof = -dof;
        }
    }
    if (zp < ze && (!hd || !lit(',') || !change(&a) || !lit(',') || !change(&b))) return -1;
    if (zp != ze) return -1;
    mode = 2;
    std_off = so;
    dst_off = dof;
    has_dst = hd;
    to_dst = a;
    to_std = b;
    memcpy(std_name, sn, sizeof sn);
    memcpy(dst_name, dn, sizeof dn);
    memcpy(rule_text, s, n);
    rule_text[n] = 0;
    hal_tz_changed();
    return 0;
}
