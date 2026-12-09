/*
 * CalcForth line editor used by ACCEPT: cursor movement, insert and
 * overwrite, history, word completion.  All screen updates use only
 * printable characters, backspace and spaces so the same stream works on
 * the LCD console and on a serial terminal.
 *
 * Keys: Left/Right, Home/End (Ctrl-A/E), Up/Down history (Ctrl-P/N),
 * Backspace, Delete, Ctrl-U kill to start, Ctrl-K kill to end, Ctrl-W
 * delete word, Esc clear line, Tab complete, Insert toggles overwrite,
 * Ctrl-L redraw screen, Ctrl-C cancel.
 *
 * SPDX-License-Identifier: MIT
 */
#include "forth.h"
#include "hal.h"
#include "console.h"

#define HIST_N 20
#define HIST_LEN 128

static char hist[HIST_N][HIST_LEN];
static int hist_count, hist_head; /* hist_head = next slot */

static void back(cell n) {
    while (n-- > 0) forth_emit(8);
}

/* redraw buf[pos..len) followed by `erase` blanks, return to pos */
static void redraw_tail(const char *buf, cell pos, cell len, cell erase) {
    forth_type(buf + pos, len - pos);
    forth_spaces(erase);
    back(len - pos + erase);
}

static void hist_add(const char *buf, cell len) {
    if (len == 0 || len >= HIST_LEN) return;
    bool blank = true;
    for (cell i = 0; i < len; i++)
        if (buf[i] != ' ') blank = false;
    if (blank) return;
    if (hist_count) {
        const char *last = hist[(hist_head + HIST_N - 1) % HIST_N];
        if ((cell)strlen(last) == len && memcmp(last, buf, (size_t)len) == 0) return;
    }
    memcpy(hist[hist_head], buf, (size_t)len);
    hist[hist_head][len] = 0;
    hist_head = (hist_head + 1) % HIST_N;
    if (hist_count < HIST_N) hist_count++;
}

/* replace the whole line with new text */
static void replace_line(char *buf, cell *len, cell *pos, const char *text, cell n, cell max) {
    if (n > max) n = max;
    back(*pos);
    cell old = *len;
    memcpy(buf, text, (size_t)n);
    *len = n;
    forth_type(buf, n);
    cell erase = old > n ? old - n : 0;
    forth_spaces(erase);
    back(erase);
    *pos = n;
}

/* ---------------- completion ---------------- */
typedef struct {
    const char *pre;
    cell n;
    int want, seen;
    cell found;
} comp_t;

static bool comp_cb(cell nt, void *ctx) {
    comp_t *c = ctx;
    cell len = nt_len(nt);
    if (len < c->n || len == 0) return true;
    if (!name_eq(nt_name(nt), c->n, c->pre, c->n)) return true;
    if (c->seen++ == c->want) {
        c->found = nt;
        return false;
    }
    return true;
}

static cell complete(const char *pre, cell n, int idx) {
    comp_t c = {pre, n, idx, 0, 0};
    for (int i = 0; i < vm.norder && !c.found; i++) {
        /* skip duplicate word lists in the search order */
        bool dup = false;
        for (int j = 0; j < i; j++)
            if (vm.order[j] == vm.order[i]) dup = true;
        if (!dup) traverse_wordlist(vm.order[i], comp_cb, &c);
    }
    return c.found;
}

cell forth_accept(char *buf, cell max) {
    if (!hal_interactive()) {
        cell len;
        if (!hal_read_line(buf, max, &len)) return -1;
        return len;
    }
    cell len = 0, pos = 0;
    int hi = hist_count; /* browsing position: hist_count = new line */
    static char saved[HIST_LEN];
    cell saved_len = 0;
    bool overwrite = false;
    /* completion state */
    bool comp = false;
    char comp_pre[NAME_MAX_LEN + 1];
    cell comp_n = 0, comp_start = 0;
    int comp_idx = 0;

    for (;;) {
        int k = forth_key_raw();
        int c = k & 0xFF;
        bool ctrl = (k & KMOD_CTRL) != 0;
        if (c != K_TAB && comp) comp = false;
        if (ctrl && c >= 'a' && c <= 'z') c -= 96;
        if (ctrl && c >= 'A' && c <= 'Z') c -= 64;
        switch (c) {
        case K_ENTER:
        case 10:
            forth_type(buf + pos, len - pos);
            hist_add(buf, len);
            return len;
        case 3: /* Ctrl-C */
            forth_type(buf + pos, len - pos);
            forth_puts("^C");
            return 0;
        case K_BS:
            if (pos > 0) {
                memmove(buf + pos - 1, buf + pos, (size_t)(len - pos));
                pos--;
                len--;
                forth_emit(8);
                redraw_tail(buf, pos, len, 1);
            }
            break;
        case K_DELETE:
        case 4: /* Ctrl-D */
            if (pos < len) {
                memmove(buf + pos, buf + pos + 1, (size_t)(len - pos - 1));
                len--;
                redraw_tail(buf, pos, len, 1);
            }
            break;
        case K_LEFT:
        case 2: /* Ctrl-B */
            if (pos > 0) {
                pos--;
                forth_emit(8);
            }
            break;
        case K_RIGHT:
        case 6: /* Ctrl-F */
            if (pos < len) forth_emit(buf[pos++]);
            break;
        case K_HOME:
        case 1:
            back(pos);
            pos = 0;
            break;
        case K_END:
        case 5:
            forth_type(buf + pos, len - pos);
            pos = len;
            break;
        case 21: /* Ctrl-U */
            if (pos > 0) {
                cell n = pos;
                memmove(buf, buf + pos, (size_t)(len - pos));
                back(pos);
                len -= n;
                pos = 0;
                redraw_tail(buf, 0, len, n);
            }
            break;
        case 11: /* Ctrl-K */
            if (pos < len) {
                cell n = len - pos;
                len = pos;
                redraw_tail(buf, pos, len, n);
            }
            break;
        case 23: { /* Ctrl-W */
            cell p = pos;
            while (p > 0 && buf[p - 1] == ' ') p--;
            while (p > 0 && buf[p - 1] != ' ') p--;
            cell n = pos - p;
            if (n > 0) {
                memmove(buf + p, buf + pos, (size_t)(len - pos));
                back(n);
                pos = p;
                len -= n;
                redraw_tail(buf, pos, len, n);
            }
            break;
        }
        case K_ESC:
            replace_line(buf, &len, &pos, "", 0, max);
            break;
        case 12: /* Ctrl-L */
            forth_puts("\033[2J\033[H");
            forth_type(buf, len);
            back(len - pos);
            break;
        case K_INSERT:
            overwrite = !overwrite;
            break;
        case K_UP:
        case 16:
            if (hi > 0) {
                if (hi == hist_count) {
                    saved_len = len < HIST_LEN ? len : HIST_LEN - 1;
                    memcpy(saved, buf, (size_t)saved_len);
                }
                hi--;
                const char *h = hist[(hist_head - hist_count + hi + HIST_N) % HIST_N];
                replace_line(buf, &len, &pos, h, (cell)strlen(h), max);
            }
            break;
        case K_DOWN:
        case 14:
            if (hi < hist_count) {
                hi++;
                if (hi == hist_count)
                    replace_line(buf, &len, &pos, saved, saved_len, max);
                else {
                    const char *h = hist[(hist_head - hist_count + hi + HIST_N) % HIST_N];
                    replace_line(buf, &len, &pos, h, (cell)strlen(h), max);
                }
            }
            break;
        case K_TAB: {
            if (!comp) {
                cell s = pos;
                while (s > 0 && buf[s - 1] != ' ') s--;
                comp_n = pos - s;
                if (comp_n == 0 || comp_n > NAME_MAX_LEN) break;
                memcpy(comp_pre, buf + s, (size_t)comp_n);
                comp_start = s;
                comp_idx = 0;
                comp = true;
            } else
                comp_idx++;
            cell nt = complete(comp_pre, comp_n, comp_idx);
            if (!nt && comp_idx > 0) {
                comp_idx = -1; /* wrap back to the typed prefix */
            }
            const char *text = nt ? nt_name(nt) : comp_pre;
            cell tn = nt ? nt_len(nt) : comp_n;
            bool lower = comp_pre[0] >= 'a' && comp_pre[0] <= 'z';
            /* remove current word, insert candidate */
            cell cur = pos - comp_start;
            if (len - cur + tn > max) break;
            memmove(buf + comp_start + tn, buf + pos, (size_t)(len - pos));
            for (cell i = 0; i < tn; i++) {
                char ch = text[i];
                if (lower && ch >= 'A' && ch <= 'Z') ch += 32;
                buf[comp_start + i] = ch;
            }
            back(cur);
            cell oldlen = len;
            len = len - cur + tn;
            pos = comp_start;
            cell erase = oldlen > len ? oldlen - len : 0;
            forth_type(buf + pos, len - pos);
            forth_spaces(erase);
            back(len - pos + erase);
            forth_type(buf + pos, tn);
            pos += tn;
            break;
        }
        default:
            if (c >= 32 && c != 127 && c < 256 && !(c >= 0x80 && c < 0xA0) && !(k & KMOD_ALT)) {
                if (overwrite && pos < len) {
                    buf[pos++] = (char)c;
                    forth_emit(c);
                } else if (len < max) {
                    memmove(buf + pos + 1, buf + pos, (size_t)(len - pos));
                    buf[pos] = (char)c;
                    len++;
                    forth_emit(c);
                    pos++;
                    if (pos < len) redraw_tail(buf, pos, len, 0);
                } else
                    con_bell();
            }
            break;
        }
    }
}

void lineedit_init(void) {
    hist_count = 0;
    hist_head = 0;
}
