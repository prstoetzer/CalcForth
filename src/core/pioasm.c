/*
 * The PIO assembler: pioasm's syntax, a line at a time.
 *
 *   .program name             .side_set n [opt] [pindirs]
 *   .wrap_target  .wrap       .origin n        .pio_version 0|1
 *   .define [public] name n   .word n          .lang_opt (ignored)
 *   .in n [left|right] [auto|manual] [threshold]    .out the same
 *   .set n    .fifo txrx|tx|rx|txput|txget|putget    .clock_div n.n
 *   .mov_status txfifo < n | rxfifo < n | irq [next|prev] set n
 *   [public] label:
 *   jmp [!x|x--|!y|y--|x!=y|pin|!osre ,] target
 *   wait [polarity] gpio|pin [,] n    wait [polarity] irq [prev|next] [,] n [rel]
 *   wait [polarity] jmppin [+ n]
 *   in pins|x|y|null|isr|osr, count
 *   out pins|x|y|null|pindirs|pc|isr|exec, count
 *   push [iffull] [block|noblock]     pull [ifempty] [block|noblock]
 *   mov dest, [!|~|::]source          mov rxfifo[y|n], isr    mov osr, rxfifo[y|n]
 *   irq [prev|next] [set|nowait|wait|clear] n [rel]
 *   set pins|x|y|pindirs, n           nop
 *   ... each with [side n] and [delay]
 *
 * The RP2350's additions (version 1 of the PIO) mark a program version 1,
 * which an RP2040 will not load.  Numbers are decimal, 0x hex or 0b
 * binary; a value can also be a name from .define or a label, or an
 * expression in brackets with + - * / & | ^ << >> and :: (reverse).
 * Comments start with ; or // (and \, for Forth's sake).  Case does not
 * matter, except in names, as in pioasm.  A line holding ;PIO ends the program.  A whole .pio file from
 * the SDK can be pasted in: its "% c-sdk {" to "%}" blocks are passed over,
 * and of several programs, the one named as the PIO: definition is kept,
 * or else the first.
 *
 * SPDX-License-Identifier: MIT
 */
#include <ctype.h>
#include <stdarg.h>
#include <stddef.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include "pioasm.h"

#define NAMELEN 32
#define NSYMS 40
#define NFIXES 32

typedef struct {
    char name[NAMELEN];
    long value;
} sym_t;

typedef struct {
    char name[NAMELEN];
    int at;
} fix_t;

typedef struct {
    pio_prog_t *p;
    sym_t labels[NSYMS], defines[NSYMS];
    int nlabels, ndefines;
    fix_t fixes[NFIXES];
    int nfixes;
    bool wrap_seen;
    int programs;       /* .program lines seen */
    int global_defines; /* the .defines before the first .program */
    bool chosen;        /* the program kept has the definition's name */
    bool skipping;      /* in a program that is not being kept */
    bool in_block;      /* in a "% c-sdk {" block, code for another language */
    int version;        /* the program's .pio_version, or -1 */
    int global_version; /* the one before the first .program, or -1 */
} asm_t;

static asm_t *A; /* the program being assembled */
static char err[120];
static bool used_v1; /* the instruction just assembled needs version 1 */

const char *pioasm_error(void) { return err; }

static int fail(const char *fmt, ...) {
    va_list ap;
    va_start(ap, fmt);
    vsnprintf(err, sizeof err, fmt, ap);
    va_end(ap);
    return -1;
}

/* ---------------------------------------------------------------- reading */
typedef struct {
    const char *s;
    int n, i;
} lex_t;

static bool idch(int c) { return isalnum(c) || c == '_'; }
static void skip(lex_t *L) {
    while (L->i < L->n && isspace((unsigned char)L->s[L->i])) L->i++;
}
static int peekc(lex_t *L) {
    skip(L);
    return L->i < L->n ? (unsigned char)L->s[L->i] : 0;
}
static bool at_end(lex_t *L) { return peekc(L) == 0; }
static bool punct(lex_t *L, char c) {
    if (peekc(L) != c) return false;
    L->i++;
    return true;
}
static void comma(lex_t *L) { punct(L, ','); }

/* the keyword w (lower case) next, whole, in any case */
static bool kw(lex_t *L, const char *w) {
    skip(L);
    int k = (int)strlen(w);
    if (L->i + k > L->n) return false;
    for (int j = 0; j < k; j++)
        if (tolower((unsigned char)L->s[L->i + j]) != w[j]) return false;
    if (idch((unsigned char)w[k - 1]) && L->i + k < L->n && idch((unsigned char)L->s[L->i + k])) return false;
    L->i += k;
    return true;
}

static int ident(lex_t *L, char *out) {
    skip(L);
    int j = L->i;
    if (j >= L->n || !(isalpha((unsigned char)L->s[j]) || L->s[j] == '_')) return 0;
    while (j < L->n && idch((unsigned char)L->s[j])) j++;
    int k = j - L->i;
    if (k >= NAMELEN) k = NAMELEN - 1;
    memcpy(out, L->s + L->i, (size_t)k);
    out[k] = 0;
    L->i = j;
    return k;
}

/* what is left of the line, for a message */
static const char *rest(lex_t *L) {
    static char buf[24];
    skip(L);
    int k = L->n - L->i;
    if (k > (int)sizeof buf - 1) k = (int)sizeof buf - 1;
    memcpy(buf, L->s + L->i, (size_t)k);
    buf[k] = 0;
    return buf;
}

static bool eqi(const char *a, const char *b) {
    for (; *a && *b; a++, b++)
        if (tolower((unsigned char)*a) != tolower((unsigned char)*b)) return false;
    return *a == *b;
}

/* names keep their case, as pioasm's do: HSYNC and hsync are two names */
static sym_t *find(sym_t *t, int n, const char *name) {
    for (int k = 0; k < n; k++)
        if (!strcmp(t[k].name, name)) return &t[k];
    return NULL;
}

static bool lookup(const char *name, long *v) {
    if (!A) return false;
    sym_t *s = find(A->defines, A->ndefines, name);
    if (!s) s = find(A->labels, A->nlabels, name);
    if (s) *v = s->value;
    return s != NULL;
}

static int add_sym(sym_t *t, int *n, const char *name, long v) {
    if (find(A->labels, A->nlabels, name) || find(A->defines, A->ndefines, name))
        return fail("%s is defined twice", name);
    if (*n >= NSYMS) return fail("too many names");
    snprintf(t[*n].name, NAMELEN, "%s", name);
    t[(*n)++].value = v;
    return 0;
}

/* ---------------------------------------------------------------- values */
static int expr(lex_t *L, long *v);

static int primary(lex_t *L, long *v) {
    int c = peekc(L);
    if (c == '(') {
        L->i++;
        if (expr(L, v)) return -1;
        return punct(L, ')') ? 0 : fail("a ) is missing");
    }
    if (c == '-' || c == '~') {
        L->i++;
        if (primary(L, v)) return -1;
        *v = c == '-' ? -*v : ~*v;
        return 0;
    }
    if (c == ':' && L->i + 1 < L->n && L->s[L->i + 1] == ':') { /* ::x reverses x's 32 bits */
        L->i += 2;
        if (primary(L, v)) return -1;
        uint32_t x = (uint32_t)*v, r = 0;
        for (int k = 0; k < 32; k++, x >>= 1) r = r << 1 | (x & 1);
        *v = (long)r;
        return 0;
    }
    if (isdigit(c)) {
        int base = 10, j = L->i;
        if (L->s[j] == '0' && j + 1 < L->n && (L->s[j + 1] == 'x' || L->s[j + 1] == 'X')) base = 16, j += 2;
        else if (L->s[j] == '0' && j + 1 < L->n && (L->s[j + 1] == 'b' || L->s[j + 1] == 'B')) base = 2, j += 2;
        long x = 0;
        int digits = 0;
        while (j < L->n && isxdigit((unsigned char)L->s[j])) {
            int d = isdigit((unsigned char)L->s[j]) ? L->s[j] - '0' : tolower((unsigned char)L->s[j]) - 'a' + 10;
            if (d >= base) break;
            x = x * base + d;
            j++, digits++;
        }
        if (!digits || (j < L->n && idch((unsigned char)L->s[j]))) {
            L->i = j;
            return fail("that is not a number: %s", rest(L));
        }
        L->i = j;
        *v = x;
        return 0;
    }
    char name[NAMELEN];
    if (ident(L, name)) {
        if (eqi(name, "one") || eqi(name, "zero")) { /* pioasm's words for 1 and 0 */
            *v = eqi(name, "one");
            return 0;
        }
        return lookup(name, v) ? 0 : fail("%s is not defined", name);
    }
    return c ? fail("a number is missing before %s", rest(L)) : fail("a number is missing");
}

/* pioasm's order, tightest first: & | ^, then * /, then + -, then << >> */
static int bits(lex_t *L, long *v) {
    if (primary(L, v)) return -1;
    for (;;) {
        int c = peekc(L);
        if (c != '&' && c != '|' && c != '^') return 0;
        L->i++;
        long w;
        if (primary(L, &w)) return -1;
        *v = c == '&' ? (*v & w) : c == '|' ? (*v | w) : (*v ^ w);
    }
}

static int term(lex_t *L, long *v) {
    if (bits(L, v)) return -1;
    for (;;) {
        int c = peekc(L);
        if (c != '*' && c != '/') return 0;
        L->i++;
        long w;
        if (bits(L, &w)) return -1;
        if (c == '/' && w == 0) return fail("division by zero");
        *v = c == '*' ? *v * w : *v / w;
    }
}

static int sum(lex_t *L, long *v) {
    if (term(L, v)) return -1;
    for (;;) {
        int c = peekc(L);
        if (c != '+' && c != '-') return 0;
        L->i++;
        long w;
        if (term(L, &w)) return -1;
        *v = c == '+' ? *v + w : *v - w;
    }
}

static int expr(lex_t *L, long *v) {
    if (sum(L, v)) return -1;
    for (;;) {
        int c = peekc(L);
        if ((c != '<' && c != '>') || L->i + 1 >= L->n || L->s[L->i + 1] != c) return 0;
        L->i += 2;
        long w;
        if (sum(L, &w)) return -1;
        if (w < 0 || w > 31) return fail("a shift must be 0 to 31");
        *v = c == '<' ? (long)((unsigned long)*v << w) : *v >> w;
    }
}

static int range(lex_t *L, long *v, long lo, long hi, const char *what) {
    if (expr(L, v)) return -1;
    if (*v < lo || *v > hi) return fail("%s must be %ld to %ld", what, lo, hi);
    return 0;
}

/* ---------------------------------------------------------------- PIO version 1 */
/* The RP2350's PIO (version 1) has more than the RP2040's.  Using it marks
 * the program as version 1, unless .pio_version 0 says it must not. */
static int declared_version(void) {
    return !A ? -1 : A->version >= 0 ? A->version : A->global_version;
}

static int need_v1(const char *what) {
    used_v1 = true;
    if (!A) return 0;
    if (declared_version() == 0) return fail("%s needs .pio_version 1 (an RP2350)", what);
    A->p->version = 1;
    return 0;
}

/* rxfifo[y] or rxfifo[n]: 1 with the index field in *idx, 0 if not there */
static int fifo_ref(lex_t *L, long *idx) {
    if (!kw(L, "rxfifo")) return 0;
    if (!punct(L, '[')) return fail("rxfifo needs [y] or a number in [ ]");
    if (kw(L, "y")) {
        *idx = 0;
    } else {
        if (range(L, idx, 0, 7, "an rxfifo entry")) return -1;
        *idx |= 8;
    }
    return punct(L, ']') ? 1 : fail("a ] is missing");
}

static int fifo_is(int a, int b, const char *what) {
    if (!A || A->p->fifo == a || A->p->fifo == b) return 0;
    return fail("%s", what);
}

/* ---------------------------------------------------------------- instructions */
/* index of the keyword next in the list (each a lower-case word, or NULL
 * for a code that has none), or -1 */
static int choose(lex_t *L, const char *const *words, int n) {
    for (int k = 0; k < n; k++)
        if (words[k] && kw(L, words[k])) return k;
    return -1;
}

static const char *const in_src[8] = {"pins", "x", "y", "null", NULL, NULL, "isr", "osr"};
static const char *const out_dst[8] = {"pins", "x", "y", "null", "pindirs", "pc", "isr", "exec"};
static const char *const mov_dst[8] = {"pins", "x", "y", "pindirs", "exec", "pc", "isr", "osr"};
static const char *const mov_src[8] = {"pins", "x", "y", "null", NULL, "status", "isr", "osr"};
static const char *const set_dst[8] = {"pins", "x", "y", NULL, "pindirs", NULL, NULL, NULL};

/* side-set and delay, after the operands */
static int tail(lex_t *L, const pio_prog_t *p, uint16_t *op) {
    long side = 0, delay = 0;
    bool got_side = false, got_delay = false;
    for (int k = 0; k < 2; k++) {
        if (!got_side && (kw(L, "side") || kw(L, "sideset") || kw(L, "side_set"))) {
            if (expr(L, &side)) return -1;
            got_side = true;
        } else if (!got_delay && punct(L, '[')) {
            if (expr(L, &delay)) return -1;
            if (!punct(L, ']')) return fail("a ] is missing");
            got_delay = true;
        }
    }
    if (!at_end(L)) return fail("not understood: %s", rest(L));
    int sb = p->side_bits, db = 5 - sb, vb = sb - (p->side_opt ? 1 : 0);
    unsigned field = 0;
    if (got_side) {
        if (!sb) return fail("side needs .side_set first");
        if (side < 0 || side >= (1L << vb)) return fail("the side-set value must be 0 to %ld", (1L << vb) - 1);
        field = (unsigned)side << db;
        if (p->side_opt) field |= 0x10;
    } else if (sb && !p->side_opt) {
        return fail("each instruction needs side (the side-set is not opt)");
    }
    if (delay < 0 || delay > (1L << db) - 1) return fail("the delay must be 0 to %ld", (1L << db) - 1);
    *op |= (uint16_t)((field | (unsigned)delay) << 8);
    return 0;
}

/* one instruction; *fix gets a label that is not defined yet */
static int instruction(lex_t *L, const pio_prog_t *p, uint16_t *op, char *fix) {
    char m[NAMELEN];
    long v;
    int k;
    fix[0] = 0;
    if (!ident(L, m)) return fail("an instruction is missing: %s", rest(L));
    for (char *c = m; *c; c++) *c = (char)tolower((unsigned char)*c);

    if (!strcmp(m, "nop")) {
        *op = 0xA042; /* mov y, y */
    } else if (!strcmp(m, "jmp")) {
        int cond = 0;
        if (punct(L, '!')) {
            if (kw(L, "x")) cond = 1;
            else if (kw(L, "y")) cond = 3;
            else if (kw(L, "osre")) cond = 7;
            else return fail("jmp knows !x, !y and !osre");
        } else if (kw(L, "x--")) cond = 2;
        else if (kw(L, "y--")) cond = 4;
        else if (kw(L, "x!=y")) cond = 5;
        else if (kw(L, "pin")) cond = 6;
        comma(L);
        /* a label not seen yet is filled in at the end */
        int save = L->i;
        char name[NAMELEN];
        if (A && ident(L, name) && !lookup(name, &v) && (at_end(L) || peekc(L) == '[' || kw(L, "side"))) {
            L->i = save;
            ident(L, name);
            snprintf(fix, NAMELEN, "%s", name);
            v = 0;
        } else {
            L->i = save;
            if (range(L, &v, 0, 31, "a jmp address")) return -1;
        }
        *op = (uint16_t)(cond << 5 | v);
    } else if (!strcmp(m, "wait")) {
        static const char *const srcs[4] = {"gpio", "pin", "irq", "jmppin"};
        long pol = 1;
        int src = choose(L, srcs, 4);
        if (src < 0) {
            if (range(L, &pol, 0, 1, "the polarity")) return -1;
            src = choose(L, srcs, 4);
        }
        if (src < 0) return fail("wait needs gpio, pin, irq or jmppin: %s", rest(L));
        if (src == 2) {
            int where = kw(L, "prev") ? 1 : kw(L, "next") ? 3 : 0; /* 2 is rel */
            comma(L);
            if (range(L, &v, 0, 7, "an irq number")) return -1;
            if (kw(L, "rel")) {
                if (where) return fail("rel does not go with prev or next");
                where = 2;
            }
            if ((where & 1) && need_v1(where == 1 ? "wait irq prev" : "wait irq next")) return -1;
            v |= where << 3;
        } else if (src == 3) {
            v = 0;
            if (punct(L, '+') && range(L, &v, 0, 3, "a jmppin offset")) return -1;
            if (need_v1("wait jmppin")) return -1;
        } else {
            comma(L);
            if (range(L, &v, 0, 31, src ? "a pin" : "a gpio")) return -1;
        }
        *op = (uint16_t)(0x2000 | pol << 7 | src << 5 | v);
    } else if (!strcmp(m, "in") || !strcmp(m, "out")) {
        bool in = m[0] == 'i';
        k = choose(L, in ? in_src : out_dst, 8);
        if (k < 0) return fail("%s cannot use %s", m, rest(L));
        comma(L);
        if (range(L, &v, 1, 32, "a bit count")) return -1;
        *op = (uint16_t)((in ? 0x4000 : 0x6000) | k << 5 | (v & 31));
    } else if (!strcmp(m, "push") || !strcmp(m, "pull")) {
        bool push = m[1] == 'u' && m[2] == 's';
        int iff = 0, block = 1;
        for (;;) {
            if (kw(L, push ? "iffull" : "ifempty")) iff = 1;
            else if (kw(L, "block")) block = 1;
            else if (kw(L, "noblock")) block = 0;
            else break;
            comma(L);
        }
        if (push && fifo_is(PIO_FIFO_TXRX, PIO_FIFO_RX, "push needs an RX FIFO (.fifo txrx or rx)")) return -1;
        *op = (uint16_t)((push ? 0x8000 : 0x8080) | iff << 6 | block << 5);
    } else if (!strcmp(m, "mov")) {
        long idx;
        int f = fifo_ref(L, &idx);
        if (f < 0) return -1;
        if (f) { /* mov rxfifo[], isr: an RP2350's RX FIFO as four registers */
            comma(L);
            if (!kw(L, "isr")) return fail("mov rxfifo[] takes isr: %s", rest(L));
            if (need_v1("mov rxfifo[]") ||
                fifo_is(PIO_FIFO_TXPUT, PIO_FIFO_PUTGET, "mov rxfifo[], isr needs .fifo txput or putget"))
                return -1;
            *op = (uint16_t)(0x8010 | idx);
            return tail(L, p, op);
        }
        int d = choose(L, mov_dst, 8);
        if (d < 0) return fail("mov cannot write to %s", rest(L));
        comma(L);
        if (d == 7) { /* mov osr, rxfifo[] */
            f = fifo_ref(L, &idx);
            if (f < 0) return -1;
            if (f) {
                if (need_v1("mov osr, rxfifo[]") ||
                    fifo_is(PIO_FIFO_TXGET, PIO_FIFO_PUTGET, "mov osr, rxfifo[] needs .fifo txget or putget"))
                    return -1;
                *op = (uint16_t)(0x8090 | idx);
                return tail(L, p, op);
            }
        }
        if (d == 3 && need_v1("mov pindirs")) return -1;
        int how = 0;
        if (punct(L, '!') || punct(L, '~')) how = 1;
        else if (kw(L, "::")) how = 2;
        int s = choose(L, mov_src, 8);
        if (s < 0) return fail("mov cannot read %s", rest(L));
        *op = (uint16_t)(0xA000 | d << 5 | how << 3 | s);
    } else if (!strcmp(m, "irq")) {
        int clr = 0, wt = 0, where = 0; /* where: 1 prev, 2 rel, 3 next */
        for (int j = 0; j < 2; j++) {
            if (!where && kw(L, "prev")) where = 1;
            else if (!where && kw(L, "next")) where = 3;
            else if (kw(L, "wait")) wt = 1;
            else if (kw(L, "clear")) clr = 1;
            else if (!kw(L, "set")) kw(L, "nowait");
        }
        if (range(L, &v, 0, 7, "an irq number")) return -1;
        if (kw(L, "rel")) {
            if (where) return fail("rel does not go with prev or next");
            where = 2;
        }
        if ((where & 1) && need_v1(where == 1 ? "irq prev" : "irq next")) return -1;
        *op = (uint16_t)(0xC000 | clr << 6 | wt << 5 | where << 3 | v);
    } else if (!strcmp(m, "set")) {
        k = choose(L, set_dst, 8);
        if (k < 0) return fail("set cannot write to %s", rest(L));
        comma(L);
        if (range(L, &v, 0, 31, "a set value")) return -1;
        *op = (uint16_t)(0xE000 | k << 5 | v);
    } else {
        return fail("%s is not a PIO instruction", m);
    }
    return tail(L, p, op);
}

static int emit(lex_t *L) {
    pio_prog_t *p = A->p;
    if (p->len >= 32) return fail("a PIO program has 32 instructions at most");
    uint16_t op;
    char fix[NAMELEN];
    if (instruction(L, p, &op, fix)) return -1;
    if (fix[0]) {
        if (A->nfixes >= NFIXES) return fail("too many jumps forward");
        snprintf(A->fixes[A->nfixes].name, NAMELEN, "%s", fix);
        A->fixes[A->nfixes++].at = p->len;
    }
    p->code[p->len++] = op;
    return 0;
}

/* ---------------------------------------------------------------- programs */
/* A .pio file can hold several programs.  The one with the PIO: definition's
 * name is kept, or else the first, and the others are passed over. */
static bool same_name(const char *a, const char *b) {
    int k = 0;
    for (; k < PIO_PROG_NAME - 1 && (a[k] || b[k]); k++)
        if (tolower((unsigned char)a[k]) != tolower((unsigned char)b[k])) return false;
    return true;
}

static void restart(void) {
    pio_prog_t *p = A->p;
    memset(p->code, 0, sizeof *p - offsetof(pio_prog_t, code)); /* all but the name */
    p->origin = -1;
    A->nlabels = A->nfixes = 0;
    A->ndefines = A->global_defines;
    A->wrap_seen = false;
    A->version = -1;
}

static int program(const char *name) {
    bool mine = same_name(name, A->p->name);
    if (A->programs++ == 0) {
        if (A->p->len) return fail(".program comes before the instructions");
        A->global_defines = A->ndefines;
        A->chosen = mine;
        A->version = -1;
    } else if (!A->chosen && mine) {
        restart();
        A->chosen = true;
        A->skipping = false;
    } else {
        A->skipping = true;
    }
    return 0;
}

/* ---------------------------------------------------------------- directives */
static int directive(lex_t *L) {
    pio_prog_t *p = A->p;
    char d[NAMELEN], name[NAMELEN];
    long v;
    L->i++; /* the . */
    if (!ident(L, d)) return fail("a directive is missing after the .");
    for (char *c = d; *c; c++) *c = (char)tolower((unsigned char)*c);
    if (!strcmp(d, "program")) {
        name[0] = 0;
        ident(L, name);
        if (program(name)) return -1;
    } else if (!strcmp(d, "side_set")) {
        if (p->len) return fail(".side_set comes before the instructions");
        if (expr(L, &v)) return -1;
        bool opt = false, pindirs = false;
        for (int k = 0; k < 2; k++) {
            if (kw(L, "opt") || kw(L, "optional")) opt = true;
            else if (kw(L, "pindirs")) pindirs = true;
        }
        if (v < (opt ? 1 : 0) || v + (opt ? 1 : 0) > 5) return fail(".side_set allows 0 to 5 bits, or 1 to 4 with opt");
        p->side_bits = (uint8_t)(v + (opt ? 1 : 0));
        p->side_opt = opt;
        p->side_pindirs = pindirs;
    } else if (!strcmp(d, "wrap_target")) {
        p->wrap_target = p->len;
    } else if (!strcmp(d, "wrap")) {
        if (!p->len) return fail(".wrap comes after an instruction");
        p->wrap = (uint8_t)(p->len - 1);
        A->wrap_seen = true;
    } else if (!strcmp(d, "origin")) {
        if (p->len) return fail(".origin comes before the instructions");
        if (range(L, &v, 0, 31, ".origin")) return -1;
        p->origin = (int8_t)v;
    } else if (!strcmp(d, "define")) {
        kw(L, "public");
        if (!ident(L, name)) return fail(".define needs a name");
        if (expr(L, &v)) return -1;
        if (add_sym(A->defines, &A->ndefines, name, v)) return -1;
    } else if (!strcmp(d, "word")) {
        if (p->len >= 32) return fail("a PIO program has 32 instructions at most");
        if (range(L, &v, 0, 0xFFFF, ".word")) return -1;
        p->code[p->len++] = (uint16_t)v;
    } else if (!strcmp(d, "lang_opt")) {
        L->i = L->n;
    } else if (!strcmp(d, "pio_version")) {
        if (p->len) return fail(".pio_version comes before the instructions");
        if (kw(L, "rp2040")) v = 0;
        else if (kw(L, "rp2350")) v = 1;
        else if (range(L, &v, 0, 1, ".pio_version")) return -1;
        if (v == 0 && p->version) return fail("the program needs .pio_version 1 for what comes before");
        if (A->programs) A->version = (int)v;
        else A->global_version = (int)v;
    } else if (!strcmp(d, "in") || !strcmp(d, "out")) {
        /* .in count [left|right] [auto|manual] [threshold], and .out the same */
        bool in = d[0] == 'i';
        if (p->len) return fail(".%s comes before the instructions", d);
        if (range(L, &v, in ? 1 : 0, 32, in ? "the .in pin count" : "the .out pin count")) return -1;
        bool right = true, autop = false;
        long th = 32;
        if (kw(L, "left")) right = false;
        else kw(L, "right");
        if (kw(L, "auto")) autop = true;
        else kw(L, "manual");
        if (!at_end(L) && range(L, &th, 1, 32, "the threshold")) return -1;
        if (in) {
            if (v != 32 && need_v1(".in with fewer than 32 pins")) return -1;
            p->has |= PIO_HAS_IN;
            p->in_count = (uint8_t)v, p->in_right = right, p->in_auto = autop, p->in_threshold = (uint8_t)th;
        } else {
            p->has |= PIO_HAS_OUT;
            p->out_count = (uint8_t)v, p->out_right = right, p->out_auto = autop, p->out_threshold = (uint8_t)th;
        }
    } else if (!strcmp(d, "set")) {
        if (p->len) return fail(".set comes before the instructions");
        if (range(L, &v, 0, 5, "the .set pin count")) return -1;
        p->has |= PIO_HAS_SET;
        p->set_count = (uint8_t)v;
    } else if (!strcmp(d, "fifo")) {
        static const char *const kinds[6] = {"txrx", "tx", "rx", "txput", "txget", "putget"};
        if (p->len) return fail(".fifo comes before the instructions");
        int k = choose(L, kinds, 6);
        if (k < 0) return fail(".fifo takes txrx, tx, rx, txput, txget or putget");
        if (k >= PIO_FIFO_TXPUT && need_v1(".fifo txput, txget and putget")) return -1;
        p->fifo = (uint8_t)k;
    } else if (!strcmp(d, "mov_status")) {
        /* .mov_status txfifo < n, rxfifo < n, or irq [next|prev] set n */
        if (p->len) return fail(".mov_status comes before the instructions");
        int type = kw(L, "txfifo") ? 0 : kw(L, "rxfifo") ? 1 : kw(L, "irq") ? 2 : -1;
        if (type < 0) return fail(".mov_status takes txfifo < n, rxfifo < n or irq set n");
        if (type < 2) {
            if (!punct(L, '<')) return fail("a < is missing");
            if (range(L, &v, 0, 31, "the FIFO level")) return -1;
        } else {
            int where = kw(L, "next") ? 2 : kw(L, "prev") ? 1 : 0;
            if (!kw(L, "set")) return fail(".mov_status irq needs set");
            if (range(L, &v, 0, 7, "an irq number")) return -1;
            if (need_v1(".mov_status irq")) return -1;
            v += where * 8;
        }
        p->has |= PIO_HAS_STATUS;
        p->status_type = (uint8_t)type, p->status_n = (uint8_t)v;
    } else if (!strcmp(d, "clock_div")) {
        /* a number with a fraction: 1 to 65535.99 */
        skip(L);
        unsigned long whole = 0, num = 0, den = 1;
        int digits = 0;
        while (L->i < L->n && isdigit((unsigned char)L->s[L->i]) && whole < 100000) {
            whole = whole * 10 + (unsigned long)(L->s[L->i++] - '0');
            digits++;
        }
        if (L->i < L->n && L->s[L->i] == '.') {
            L->i++;
            while (L->i < L->n && isdigit((unsigned char)L->s[L->i])) {
                if (den < 100000000) num = num * 10 + (unsigned long)(L->s[L->i] - '0'), den *= 10;
                L->i++, digits++;
            }
        }
        if (!digits) return fail(".clock_div needs a number");
        if (whole < 1 || whole > 65535) return fail("the clock divider must be 1 to 65535");
        p->has |= PIO_HAS_CLOCK;
        p->clkdiv = (uint32_t)(whole << 8 | (num * 256 / den));
    } else {
        return fail(".%s is not a directive CalcForth knows", d);
    }
    return at_end(L) ? 0 : fail("not understood: %s", rest(L));
}

static int statement(lex_t *L) {
    if (at_end(L)) return 0;
    if (peekc(L) == '.') return directive(L);
    int save = L->i;
    char name[NAMELEN];
    bool pub = kw(L, "public");
    if (ident(L, name) && peekc(L) == ':' && !(L->i + 1 < L->n && L->s[L->i + 1] == ':')) {
        L->i++;
        if (add_sym(A->labels, &A->nlabels, name, A->p->len)) return -1;
        return at_end(L) ? 0 : emit(L);
    }
    if (pub) return fail("public goes before a label");
    L->i = save;
    return emit(L);
}

/* ---------------------------------------------------------------- the interface */
int pioasm_begin(pio_prog_t *p, const char *name, int namelen) {
    pioasm_abort();
    A = calloc(1, sizeof *A);
    if (!A) return fail("not enough memory to assemble");
    memset(p, 0, sizeof *p);
    p->magic = PIO_PROG_MAGIC;
    p->origin = -1;
    if (namelen > PIO_PROG_NAME - 1) namelen = PIO_PROG_NAME - 1;
    memcpy(p->name, name, (size_t)namelen);
    A->p = p;
    A->version = A->global_version = -1;
    return 0;
}

void pioasm_abort(void) {
    free(A);
    A = NULL;
}

int pioasm_line(const char *s, int n, int *used) {
    if (!A) return fail("no PIO program is being assembled");
    int lim = n, end = -1;
    for (int k = 0; k < n; k++) {
        if (s[k] == ';') {
            if (k + 4 <= n && toupper((unsigned char)s[k + 1]) == 'P' && toupper((unsigned char)s[k + 2]) == 'I' &&
                toupper((unsigned char)s[k + 3]) == 'O' && (k + 4 == n || isspace((unsigned char)s[k + 4])))
                end = k + 4;
            lim = k;
            break;
        }
        if ((s[k] == '/' && k + 1 < n && s[k + 1] == '/') ||
            (s[k] == '\\' && (k + 1 == n || isspace((unsigned char)s[k + 1])))) {
            lim = k;
            break;
        }
    }
    int f = 0;
    while (f < lim && isspace((unsigned char)s[f])) f++;
    if (A->in_block) {
        /* "%}" ends a block of code for another language */
        if (f + 1 < n && s[f] == '%' && s[f + 1] == '}') A->in_block = false;
    } else if (f < lim && s[f] == '%') {
        if (!memchr(s + f, '{', (size_t)(lim - f))) return fail("a %% line opens a block, as in %% c-sdk {");
        A->in_block = true;
    } else if (A->skipping) {
        /* only another .program matters in a program that is not kept */
        lex_t L = {s, lim, f};
        char d[NAMELEN], name[NAMELEN];
        if (peekc(&L) == '.' && (L.i++, ident(&L, d)) && eqi(d, "program")) {
            name[0] = 0;
            ident(&L, name);
            if (program(name)) return -1;
        }
    } else {
        lex_t L = {s, lim, 0};
        if (statement(&L)) return -1;
    }
    *used = end >= 0 ? end : n;
    return end >= 0;
}

int pioasm_end(void) {
    if (!A) return fail("no PIO program is being assembled");
    pio_prog_t *p = A->p;
    int r = 0;
    for (int k = 0; k < A->nfixes && !r; k++) {
        sym_t *s = find(A->labels, A->nlabels, A->fixes[k].name);
        if (!s) r = fail("%s is not a label", A->fixes[k].name);
        else p->code[A->fixes[k].at] |= (uint16_t)s->value;
    }
    if (!r && !p->len) r = fail("the PIO program has no instructions");
    if (!r && !A->wrap_seen) p->wrap = (uint8_t)(p->len - 1);
    if (!r && p->wrap_target > p->wrap) r = fail(".wrap_target comes after .wrap");
    if (!r && p->origin >= 0 && p->origin + p->len > 32) r = fail("the program does not fit at its .origin");
    if (!r && (p->has & PIO_HAS_IN) && p->in_auto && p->fifo >= PIO_FIFO_TXPUT)
        r = fail("autopush (.in auto) does not go with .fifo txput, txget or putget");
    if (!r && declared_version() == 1) p->version = 1;
    pioasm_abort();
    return r;
}

int pioasm_one(const pio_prog_t *p, const char *s, int n, uint16_t *op) {
    asm_t *keep = A;
    A = NULL; /* no names: numbers only */
    char fix[NAMELEN];
    lex_t L = {s, n, 0};
    used_v1 = false;
    int r = instruction(&L, p, op, fix);
    A = keep;
    return r ? r : used_v1;
}
