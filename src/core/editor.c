/*
 * CalcForth full-screen text editor (EDIT name).
 *
 * Gap buffer in the Forth heap, Forth syntax colouring, search, line
 * cut/copy/paste, go to line, save, and save-and-run.  The screen is
 * driven with ANSI escape sequences, so it works on the LCD and on a
 * serial terminal at the same time.
 *
 * Keys:  arrows Home End PgUp PgDn   Ctrl+Home/End top/bottom
 *        F2/^S save   F5/^R save+run   Esc/F10/^Q quit   F1 help
 *        ^F find   F3 find next   ^G go to line   ^K cut line
 *        ^C copy line   ^U/^V paste   Ins overwrite   Tab indent
 *
 * SPDX-License-Identifier: MIT
 */
#include <stdio.h>
#include "forth.h"
#include "hal.h"
#include "console.h"

#define MAXCOLS 80

long atol_simple(const char *s);

static char *buf;
static size_t cap, gs, ge;     /* gap [gs, ge) */
static size_t cur;             /* cursor (logical) */
static size_t top;             /* first char of top screen line */
static long top_line;          /* line number of top */
static int hscroll;
static bool modified, overwrite;
static char fname[128];
static char lastname[128];
static int srows, scols, trows; /* screen rows/cols, text rows */
static char msg[160];
static char findstr[64];
static char *clip;
static size_t cliplen, clipcap;
static bool clip_append;
static char (*shadow)[MAXCOLS + 1];
static uint8_t (*shadow_attr)[MAXCOLS + 1];
static bool full_redraw;

/* colours (palette indices) */
enum { C_TEXT = 7, C_COMMENT = 8, C_STRING = 10, C_NUMBER = 13, C_DEFINE = 11, C_CONTROL = 14, C_BAR_FG = 15, C_BAR_BG = 4 };

static inline size_t tlen(void) { return cap - (ge - gs); }
static inline char at(size_t i) { return i < gs ? buf[i] : buf[i + (ge - gs)]; }

static void move_gap(size_t pos) {
    if (pos < gs) {
        size_t n = gs - pos;
        memmove(buf + ge - n, buf + pos, n);
        gs -= n;
        ge -= n;
    } else if (pos > gs) {
        size_t n = pos - gs;
        memmove(buf + gs, buf + ge, n);
        gs += n;
        ge += n;
    }
}

static bool grow(size_t need) {
    if (ge - gs >= need) return true;
    size_t ncap = cap + need + 4096;
    char *nb = heap_resize(buf, ncap);
    if (!nb) return false;
    buf = nb;
    size_t tail = cap - ge;
    memmove(buf + ncap - tail, buf + ge, tail);
    ge = ncap - tail;
    cap = ncap;
    return true;
}

static bool ins_char(char c) {
    if (!grow(1)) {
        snprintf(msg, sizeof msg, "Out of memory");
        return false;
    }
    move_gap(cur);
    buf[gs++] = c;
    cur++;
    modified = true;
    return true;
}

static void del_at(size_t pos, size_t n) {
    if (pos >= tlen()) return;
    if (pos + n > tlen()) n = tlen() - pos;
    move_gap(pos);
    ge += n;
    modified = true;
}

static size_t line_start(size_t p) {
    while (p > 0 && at(p - 1) != '\n') p--;
    return p;
}
static size_t line_end(size_t p) {
    size_t n = tlen();
    while (p < n && at(p) != '\n') p++;
    return p;
}
static size_t next_line(size_t p) {
    size_t e = line_end(p);
    return e < tlen() ? e + 1 : e;
}
static size_t prev_line(size_t p) {
    size_t s = line_start(p);
    return s == 0 ? 0 : line_start(s - 1);
}
static long line_of(size_t p) {
    long n = 0;
    for (size_t i = 0; i < p; i++)
        if (at(i) == '\n') n++;
    return n;
}
static int col_of(size_t p) {
    size_t s = line_start(p);
    return (int)(p - s);
}
static size_t pos_at_col(size_t ls, int col) {
    size_t e = line_end(ls);
    size_t p = ls + (size_t)col;
    return p > e ? e : p;
}

/* ---------------- file I/O ---------------- */
static bool load_file(const char *name) {
    void *h;
    size_t n = 0;
    cap = 4096;
    if (!fs_ready()) return false;
    fs_stat_t st;
    if (!fs_stat(name, &st) && st.exists && !st.is_dir) n = (size_t)st.size;
    cap = n + 4096;
    buf = heap_alloc(cap);
    if (!buf) return false;
    gs = 0;
    ge = cap;
    if (n && !fs_open(name, FS_READ, &h)) {
        uint32_t got = 0;
        char *tmp = buf + cap - n; /* read into the end, then compact */
        fs_read(h, tmp, (uint32_t)n, &got);
        fs_close(h);
        size_t k = 0;
        for (size_t i = 0; i < got; i++)
            if (tmp[i] != '\r') buf[k++] = tmp[i] == '\t' ? ' ' : tmp[i];
        gs = k;
        ge = cap;
    }
    return true;
}

static bool save_file(void) {
    void *h;
    if (!fs_ready() || fs_open(fname, FS_WRITE | FS_CREATE | FS_TRUNC, &h)) {
        snprintf(msg, sizeof msg, "Cannot write %s", fname);
        return false;
    }
    uint32_t put;
    bool ok = true;
    if (gs && (fs_write(h, buf, (uint32_t)gs, &put) || put != gs)) ok = false;
    if (ok && cap > ge && (fs_write(h, buf + ge, (uint32_t)(cap - ge), &put) || put != cap - ge)) ok = false;
    if (fs_close(h)) ok = false;
    if (ok) {
        modified = false;
        snprintf(msg, sizeof msg, "Saved %lu bytes", (unsigned long)tlen());
    } else
        snprintf(msg, sizeof msg, "Write error!");
    return ok;
}

/* ---------------- screen ---------------- */
static void out(const char *s) { forth_puts(s); }
static void goto_rc(int r, int c) {
    char b[32];
    snprintf(b, sizeof b, "\033[%d;%dH", r + 1, c + 1);
    out(b);
}
static void set_color(int fg, int bg) {
    char b[32];
    snprintf(b, sizeof b, "\033[%d;%dm", fg < 8 ? 30 + fg : 90 + fg - 8, bg < 8 ? 40 + bg : 100 + bg - 8);
    out(b);
}

static bool is_num(const char *s, int n) {
    cell lo, hi;
    fcell f;
    return number_convert(s, n, &lo, &hi, &f) != 0;
}

static bool word_in(const char *s, int n, const char *const *list) {
    for (; *list; list++)
        if (name_eq(s, n, *list, (cell)strlen(*list))) return true;
    return false;
}

static const char *const control_words[] = {"IF", "ELSE", "THEN", "BEGIN", "WHILE", "REPEAT", "UNTIL", "AGAIN",
                                            "DO", "?DO", "LOOP", "+LOOP", "LEAVE", "CASE", "OF", "ENDOF",
                                            "ENDCASE", "EXIT", "RECURSE", "AHEAD", "[IF]", "[ELSE]", "[THEN]",
                                            "DOES>", "{:", ":}", NULL};
static const char *const define_words[] = {":", ";", ":NONAME", "CREATE", "VARIABLE", "CONSTANT", "VALUE",
                                           "DEFER", "2CONSTANT", "2VARIABLE", "FCONSTANT", "FVARIABLE",
                                           "FVALUE", "2VALUE", "BUFFER:", "MARKER", "VOCABULARY", "IMMEDIATE",
                                           "BEGIN-STRUCTURE", "END-STRUCTURE", "FIELD:", NULL};

/* colour a line: attr[i] for each char */
static void colorize(const char *s, int n, uint8_t *attr) {
    int i = 0;
    bool name_next = false;
    while (i < n) {
        if (s[i] == ' ') {
            attr[i++] = C_TEXT;
            continue;
        }
        int st = i;
        while (i < n && s[i] != ' ') i++;
        int wl = i - st;
        int color = C_TEXT;
        if (name_next) {
            color = C_DEFINE;
            name_next = false;
        } else if (wl == 1 && s[st] == '\\') {
            for (int k = st; k < n; k++) attr[k] = C_COMMENT;
            return;
        } else if (wl == 1 && s[st] == '(') {
            int k = st;
            while (k < n && s[k] != ')') attr[k++] = C_COMMENT;
            if (k < n) attr[k++] = C_COMMENT;
            i = k;
            continue;
        } else if ((wl == 2 && (s[st] == '.' || upcase(s[st]) == 'S' || upcase(s[st]) == 'C') && s[st + 1] == '"') ||
                   (wl == 3 && upcase(s[st]) == 'S' && s[st + 1] == '\\' && s[st + 2] == '"') ||
                   (wl == 6 && name_eq(s + st, 6, "ABORT\"", 6)) || (wl == 2 && s[st] == '.' && s[st + 1] == '(')) {
            char close = s[st + 1] == '(' ? ')' : '"';
            int k = st;
            while (k < i) attr[k++] = C_STRING;
            while (k < n && s[k] != close) attr[k++] = C_STRING;
            if (k < n) attr[k++] = C_STRING;
            i = k;
            continue;
        } else if (word_in(s + st, wl, define_words)) {
            color = C_DEFINE;
            if (wl == 1 && s[st] == ':') name_next = true;
            if (name_eq(s + st, wl, "CREATE", 6) || name_eq(s + st, wl, "VARIABLE", 8) ||
                name_eq(s + st, wl, "CONSTANT", 8) || name_eq(s + st, wl, "VALUE", 5) ||
                name_eq(s + st, wl, "DEFER", 5))
                name_next = true;
        } else if (word_in(s + st, wl, control_words))
            color = C_CONTROL;
        else if (is_num(s + st, wl))
            color = C_NUMBER;
        for (int k = st; k < i; k++) attr[k] = (uint8_t)color;
    }
}

static void draw_row(int r, const char *text, const uint8_t *attr, int bg) {
    if (!full_redraw && memcmp(shadow[r], text, (size_t)scols) == 0 &&
        memcmp(shadow_attr[r], attr, (size_t)scols) == 0)
        return;
    memcpy(shadow[r], text, (size_t)scols);
    memcpy(shadow_attr[r], attr, (size_t)scols);
    goto_rc(r, 0);
    int last = -1;
    int n = scols;
    if (r == srows - 1) n--; /* avoid scrolling at the bottom-right cell */
    for (int i = 0; i < n; i++) {
        if (attr[i] != last) {
            set_color(attr[i], bg);
            last = attr[i];
        }
        forth_emit(text[i]);
    }
}

static void draw_bar(int r, const char *s) {
    char text[MAXCOLS + 1];
    uint8_t attr[MAXCOLS + 1];
    memset(text, ' ', sizeof text);
    int n = (int)strlen(s);
    if (n > scols) n = scols;
    memcpy(text, s, (size_t)n);
    memset(attr, C_BAR_FG, sizeof attr);
    draw_row(r, text, attr, C_BAR_BG);
}

/* The key reminder on the bottom bar: the longest one that fits the font in
 * use.  The bottom-right cell is never written, so one column is lost. */
static const char *key_hint(void) {
    static const char *const hints[] = {
        "^S save  ^R run  ^F find  ^K cut  ^U paste  Esc quit  F1 help", /* 64 columns */
        "^S save ^R run ^F find ^K cut ^U paste Esc quit F1 help",
        "^S save  ^R run  ^F find  Esc quit  F1 help",                   /* 53 columns */
        "^S save ^R run ^F find Esc quit F1 help",                       /* 40 columns */
    };
    for (size_t i = 0; i < sizeof hints / sizeof hints[0]; i++)
        if ((int)strlen(hints[i]) < scols) return hints[i];
    return hints[sizeof hints / sizeof hints[0] - 1];
}

static void scroll_to_cursor(void) {
    size_t cls = line_start(cur);
    /* vertical */
    if (cur < top || cls < top) {
        while (top > cls) {
            top = prev_line(top);
            top_line--;
        }
    } else {
        size_t p = top;
        int r = 0;
        while (p < cls && r < trows - 1) {
            p = next_line(p);
            r++;
        }
        while (p < cls) {
            p = next_line(p);
            top = next_line(top);
            top_line++;
        }
    }
    /* horizontal */
    int col = col_of(cur);
    if (col < hscroll) hscroll = col;
    if (col >= hscroll + scols - 1) hscroll = col - scols + 2;
    if (hscroll < 0) hscroll = 0;
}

static void render(void) {
    char text[MAXCOLS + 1];
    uint8_t attr[MAXCOLS + 1];
    static char linebuf[512];
    static uint8_t lineattr[512];
    scroll_to_cursor();
    char bar[MAXCOLS + 160];
    long ln = line_of(cur);
    snprintf(bar, sizeof bar, " %s%s  L%ld:C%d %s", fname, modified ? "*" : "", ln + 1, col_of(cur) + 1,
             overwrite ? "OVR" : "");
    draw_bar(0, bar);
    size_t p = top;
    for (int r = 0; r < trows; r++) {
        memset(text, ' ', sizeof text);
        memset(attr, C_TEXT, sizeof attr);
        if (p < tlen() || (p == tlen() && r == 0)) {
            size_t e = line_end(p);
            int n = (int)(e - p);
            if (n > (int)sizeof linebuf) n = (int)sizeof linebuf;
            for (int i = 0; i < n; i++) linebuf[i] = at(p + (size_t)i);
            colorize(linebuf, n, lineattr);
            for (int c = 0; c < scols; c++) {
                int i = c + hscroll;
                if (i < n) {
                    unsigned char ch = (unsigned char)linebuf[i];
                    text[c] = (ch < 32) ? '?' : (char)ch;
                    attr[c] = lineattr[i];
                }
            }
            if (hscroll > 0 && n > 0) {
                text[0] = '<';
                attr[0] = C_COMMENT;
            }
            if (n - hscroll > scols) {
                text[scols - 1] = '>';
                attr[scols - 1] = C_COMMENT;
            }
            p = e < tlen() ? e + 1 : e + 1;
        } else {
            text[0] = '~';
            attr[0] = C_COMMENT;
        }
        draw_row(1 + r, text, attr, 0);
    }
    if (msg[0])
        draw_bar(srows - 1, msg);
    else
        draw_bar(srows - 1, key_hint());
    full_redraw = false;
    /* place the cursor */
    int crow = 1, ccol = col_of(cur) - hscroll;
    for (size_t q = top; q < line_start(cur); q = next_line(q)) crow++;
    set_color(C_TEXT, 0);
    goto_rc(crow, ccol);
    forth_flush();
}

/* read a line of input on the bottom bar */
static bool prompt(const char *label, char *out, int max) {
    int n = (int)strlen(out);
    for (;;) {
        char b[MAXCOLS + 1];
        snprintf(b, sizeof b, "%s%s", label, out);
        draw_bar(srows - 1, b);
        set_color(C_BAR_FG, C_BAR_BG);
        goto_rc(srows - 1, (int)strlen(b) < scols - 1 ? (int)strlen(b) : scols - 1);
        int k = forth_key_raw() & 0xFF;
        if (k == K_ENTER) return true;
        if (k == K_ESC || k == 3) return false;
        if (k == K_BS) {
            if (n > 0) out[--n] = 0;
        } else if (k >= 32 && k < 127 && n < max - 1) {
            out[n++] = (char)k;
            out[n] = 0;
        }
    }
}

static void find_next(bool from_next) {
    size_t n = strlen(findstr), len = tlen();
    if (!n) return;
    size_t start = cur + (from_next ? 1 : 0);
    for (size_t pass = 0; pass < 2; pass++) {
        for (size_t i = start; i + n <= len; i++) {
            size_t k = 0;
            while (k < n && upcase((unsigned char)at(i + k)) == upcase((unsigned char)findstr[k])) k++;
            if (k == n) {
                cur = i;
                if (pass) snprintf(msg, sizeof msg, "Wrapped to top");
                return;
            }
        }
        start = 0;
    }
    snprintf(msg, sizeof msg, "Not found: %s", findstr);
}

static void clip_line(bool cut) {
    size_t s = line_start(cur), e = next_line(cur);
    size_t n = e - s;
    if (!clip_append) cliplen = 0;
    if (cliplen + n + 1 > clipcap) {
        char *nc = heap_resize(clip, cliplen + n + 256);
        if (!nc) {
            snprintf(msg, sizeof msg, "Out of memory");
            return;
        }
        clip = nc;
        clipcap = cliplen + n + 256;
    }
    for (size_t i = 0; i < n; i++) clip[cliplen + i] = at(s + i);
    cliplen += n;
    if (n && clip[cliplen - 1] != '\n') clip[cliplen++] = '\n';
    if (cut) {
        del_at(s, n);
        cur = s;
        if (top > tlen()) top = line_start(tlen());
    } else
        cur = e < tlen() ? e : cur;
    clip_append = true;
    snprintf(msg, sizeof msg, "%lu line(s) in clipboard", (unsigned long)(cliplen ? 1 : 0));
    size_t lines = 0;
    for (size_t i = 0; i < cliplen; i++)
        if (clip[i] == '\n') lines++;
    snprintf(msg, sizeof msg, "%lu line(s) in clipboard", (unsigned long)lines);
}

static void paste(void) {
    if (!cliplen) return;
    if (!grow(cliplen)) {
        snprintf(msg, sizeof msg, "Out of memory");
        return;
    }
    size_t s = line_start(cur);
    move_gap(s);
    memcpy(buf + gs, clip, cliplen);
    gs += cliplen;
    cur = s + cliplen;
    modified = true;
}

static void help_screen(void) {
    out("\033[0m\033[2J\033[H");
    out("CalcForth editor keys\n\n"
        " Arrows, Home, End, PgUp, PgDn  move\n"
        " Ctrl+Home / Ctrl+End        top / bottom\n"
        " F2 or Ctrl-S                save\n"
        " F5 or Ctrl-R                save and INCLUDE\n"
        " Esc, F10 or Ctrl-Q          quit\n"
        " Ctrl-F  find      F3  find next\n"
        " Ctrl-G  go to line\n"
        " Ctrl-K  cut line  Ctrl-C  copy line\n"
        " Ctrl-U / Ctrl-V  paste lines\n"
        " Ctrl-A / Ctrl-E  start / end of line\n"
        " Ins     overwrite mode\n"
        " Tab     indent to next 4 columns\n\n"
        "Press any key");
    forth_key_raw();
    full_redraw = true;
    out("\033[2J");
}

/* returns 0 quit, 1 run */
static int edit_loop(void) {
    for (;;) {
        render();
        msg[0] = 0;
        int k = forth_key_raw();
        int c = k & 0xFF;
        bool ctrl = (k & KMOD_CTRL) != 0;
        if (ctrl && c >= 'a' && c <= 'z') c -= 96;
        if (c != 11 && c != 3) clip_append = false;
        size_t ls = line_start(cur);
        int col = col_of(cur);
        switch (c) {
        case K_LEFT:
            if (cur > 0) cur--;
            break;
        case K_RIGHT:
            if (cur < tlen()) cur++;
            break;
        case K_UP:
            if (ctrl) {
                cur = 0;
                break;
            }
            if (ls > 0) cur = pos_at_col(prev_line(ls), col);
            break;
        case K_DOWN:
            if (ctrl) {
                cur = tlen();
                break;
            }
            if (line_end(ls) < tlen()) cur = pos_at_col(next_line(ls), col);
            break;
        case K_HOME:
        case 1:
            cur = ctrl && c == K_HOME ? 0 : ls;
            break;
        case K_END:
        case 5:
            cur = ctrl && c == K_END ? tlen() : line_end(cur);
            break;
        case K_PGUP:
            for (int i = 0; i < trows - 1 && ls > 0; i++) ls = prev_line(ls);
            cur = pos_at_col(ls, col);
            break;
        case K_PGDN:
            for (int i = 0; i < trows - 1 && line_end(ls) < tlen(); i++) ls = next_line(ls);
            cur = pos_at_col(ls, col);
            break;
        case K_ENTER: {
            int indent = 0;
            while (ls + (size_t)indent < cur && at(ls + (size_t)indent) == ' ') indent++;
            if (ins_char('\n'))
                for (int i = 0; i < indent; i++) ins_char(' ');
            break;
        }
        case K_BS:
            if (cur > 0) {
                cur--;
                del_at(cur, 1);
            }
            break;
        case K_DELETE:
        case 4:
            del_at(cur, 1);
            break;
        case K_TAB: {
            int n = 4 - (col % 4);
            while (n--) ins_char(' ');
            break;
        }
        case K_INSERT:
            overwrite = !overwrite;
            break;
        case K_F2:
        case 19: /* ^S */
            save_file();
            break;
        case K_F5:
        case 18: /* ^R */
            if (save_file()) return 1;
            break;
        case 6: /* ^F */
            if (prompt("Find: ", findstr, sizeof findstr)) find_next(false);
            break;
        case K_F3:
            if (!findstr[0] && !prompt("Find: ", findstr, sizeof findstr)) break;
            find_next(true);
            break;
        case 7: { /* ^G */
            char lb[12] = "";
            if (prompt("Go to line: ", lb, sizeof lb)) {
                long n = atol_simple(lb);
                size_t p = 0;
                for (long i = 1; i < n && line_end(p) < tlen(); i++) p = next_line(p);
                cur = p;
            }
            break;
        }
        case 11: /* ^K */
            clip_line(true);
            break;
        case 3: /* ^C */
            clip_line(false);
            break;
        case 21: case 22: /* ^U ^V */
            paste();
            break;
        case 12: /* ^L */
            full_redraw = true;
            out("\033[2J");
            break;
        case K_F1:
            help_screen();
            break;
        case K_ESC:
        case K_F10:
        case 17: /* ^Q */
        case 24: /* ^X */
            if (modified) {
                draw_bar(srows - 1, "Save changes? (Y)es (N)o (Esc) cancel");
                goto_rc(srows - 1, 38);
                int a = forth_key_raw() & 0xFF;
                if (a == 'y' || a == 'Y') {
                    if (!save_file()) break;
                    return 0;
                }
                if (a == 'n' || a == 'N') return 0;
                break;
            }
            return 0;
        default:
            if (c >= 32 && c < 256 && c != 127 && !(c >= 0x80 && c < 0xA0) && !(k & KMOD_ALT)) {
                if (overwrite && cur < tlen() && at(cur) != '\n') del_at(cur, 1);
                ins_char((char)c);
            }
            break;
        }
    }
}

long atol_simple(const char *s) {
    long n = 0;
    while (*s == ' ') s++;
    while (*s >= '0' && *s <= '9') n = n * 10 + (*s++ - '0');
    return n;
}

void edit_file(const char *name) {
    if (!fs_ready()) forth_throw(ERR_NO_MEDIA);
    snprintf(fname, sizeof fname, "%s", name);
    snprintf(lastname, sizeof lastname, "%s", name);
    buf = NULL;
    srows = hal_console_rows();
    if (srows > 64) srows = 64;
    shadow = heap_alloc((size_t)srows * (MAXCOLS + 1));
    shadow_attr = heap_alloc((size_t)srows * (MAXCOLS + 1));
    if (!shadow || !shadow_attr || !load_file(fname)) {
        heap_free(buf);
        heap_free(shadow);
        heap_free(shadow_attr);
        buf = NULL;
        shadow = NULL;
        shadow_attr = NULL;
        forth_throw_msg(ERR_ALLOCATE, "not enough memory for the editor");
    }
    cur = top = 0;
    top_line = 0;
    hscroll = 0;
    modified = overwrite = false;
    srows = hal_console_rows();
    scols = hal_console_cols();
    if (srows > 64) srows = 64;
    if (scols > MAXCOLS) scols = MAXCOLS;
    trows = srows - 2;
    msg[0] = 0;
    full_redraw = true;
    bool st = con_status_enabled();
    (void)st;
    out("\033[0m\033[2J");
    int r = 0;
    /* make sure the buffer is freed even if a key read throws */
    catch_frame_t f;
    memset(&f, 0, sizeof f);
    f.prev = vm.catch_top;
    f.sp = vm.sp;
    f.rp = vm.rp;
    f.fp = vm.fp;
    f.lp = vm.lp;
    f.isp = vm.isp;
    vm.catch_top = &f;
    if (setjmp(f.jb) == 0) {
        r = edit_loop();
        vm.catch_top = f.prev;
    } else {
        vm.catch_top = f.prev;
        r = -1;
    }
    heap_free(buf);
    heap_free(shadow);
    heap_free(shadow_attr);
    buf = NULL;
    shadow = NULL;
    shadow_attr = NULL;
    out("\033[0m\033[2J\033[H");
    vm.out_col = 0;
    if (r == 1) included(fname, (cell)strlen(fname));
}

static void w_edit(void) {
    char *s;
    cell n = parse_name(&s);
    if (n == 0) {
        if (!lastname[0]) forth_throw(ERR_ZERO_NAME);
        edit_file(lastname);
        return;
    }
    edit_file(cstr_tmp(s, n));
}

static void w_edit_file(void) {
    cell n = pop();
    edit_file(cstr_tmp((const char *)pop(), n));
}

const cword_t editor_words[] = {
    {"EDIT", w_edit, 0},
    {"ED", w_edit, 0},
    {"EDIT-FILE", w_edit_file, 0},
    {0, 0, 0}};
