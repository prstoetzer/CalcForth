/*
 * CalcForth programming tools and search-order words:
 * .S DUMP SEE WORDS APROPOS, word lists, name tokens.
 *
 * SPDX-License-Identifier: MIT
 */
#include <stdio.h>
#include <math.h>
#include "forth.h"
#include "hal.h"

static int screen_cols(void) {
    int c = hal_console_cols();
    return c < 20 ? 80 : c;
}

/* ---------------- .S and DUMP ---------------- */
static void w_dot_s(void) {
    cell d = depth();
    forth_emit('<');
    print_dnum(d, 0, false);
    forth_puts("> ");
    for (cell i = d - 1; i >= 0; i--) print_number(vm.sp[i]);
}

static void w_dot_fs(void) {
    cell d = vm.fp0 - vm.fp;
    char buf[48];
    forth_emit('<');
    print_dnum(d, 0, false);
    forth_puts("> ");
    for (cell i = d - 1; i >= 0; i--) {
        fmt_float(vm.fp[i], buf, sizeof buf, 2);
        forth_puts(buf);
        forth_space();
    }
}

static void w_dump(void) {
    cell n = pop();
    const uint8_t *p = (const uint8_t *)pop();
    char buf[24];
    int per = screen_cols() >= 58 + (CELL_BITS == 64 ? 8 : 0) ? 8 : 8;
    while (n > 0) {
        int k = n < per ? (int)n : per;
        if (vm.out_col) forth_cr();
        snprintf(buf, sizeof buf, CELL_BITS == 64 ? "%012lX: " : "%08lX: ", (unsigned long)(ucell)p);
        forth_puts(buf);
        for (int i = 0; i < per; i++) {
            if (i < k)
                snprintf(buf, sizeof buf, "%02X ", p[i]);
            else
                snprintf(buf, sizeof buf, "   ");
            forth_puts(buf);
        }
        for (int i = 0; i < k; i++) forth_emit(p[i] >= 32 && p[i] < 127 ? p[i] : '.');
        p += k;
        n -= k;
        if (vm.break_flag) break;
    }
    forth_cr();
}

/* ---------------- name helpers ---------------- */
static void type_name(cell nt) {
    if (!nt) {
        forth_puts("<noname>");
        return;
    }
    forth_type(nt_name(nt), nt_len(nt));
}

static void w_id_dot(void) {
    type_name(pop());
    forth_space();
}

static void w_to_name(void) { push(xt_to_name(pop())); }

static void w_name_to_string(void) {
    cell nt = pop();
    push((cell)nt_name(nt));
    push(nt_len(nt));
}

static void w_name_to_interpret(void) { push(nt_to_xt(pop())); }

static void w_name_to_compile(void) {
    cell nt = pop();
    push(nt_to_xt(nt));
    push(find_xt_name((nt_flags(nt) & F_IMMEDIATE) ? "EXECUTE" : "COMPILE,"));
}

typedef struct {
    cell xt;
} trav_ctx;

static bool trav_cb(cell nt, void *ctx) {
    trav_ctx *c = ctx;
    push(nt);
    forth_execute(c->xt);
    return pop() != 0;
}

static void w_traverse_wordlist(void) {
    wordlist_t *wl = (wordlist_t *)pop();
    trav_ctx c = {pop()};
    traverse_wordlist(wl, trav_cb, &c);
}

/* ---------------- WORDS / APROPOS ---------------- */
typedef struct {
    int count;
    const char *pat;
    cell patlen;
} words_ctx;

static bool contains(const char *s, cell n, const char *p, cell m) {
    if (m == 0) return true;
    for (cell i = 0; i + m <= n; i++)
        if (name_eq(s + i, m, p, m)) return true;
    return false;
}

static bool words_cb(cell nt, void *ctx) {
    words_ctx *c = ctx;
    cell len = nt_len(nt);
    if (len == 0) return true;
    if (c->pat && !contains(nt_name(nt), len, c->pat, c->patlen)) return true;
    if (vm.out_col + len + 1 > screen_cols()) forth_cr();
    forth_type(nt_name(nt), len);
    forth_space();
    c->count++;
    if (vm.break_flag) return false;
    return true;
}

static void w_words(void) {
    words_ctx c = {0, NULL, 0};
    if (vm.out_col) forth_cr();
    traverse_wordlist(vm.order[0], words_cb, &c);
    forth_cr();
    print_dnum(c.count, 0, false);
    forth_puts(" words");
    forth_cr();
}

static void w_apropos(void) {
    char *s;
    cell n = parse_name(&s);
    words_ctx c = {0, s, n};
    if (vm.out_col) forth_cr();
    for (wordlist_t *wl = vm.wordlists; wl; wl = wl->link) traverse_wordlist(wl, words_cb, &c);
    forth_cr();
}

/* ---------------- SEE ---------------- */
static void see_token(const char *s, cell n) {
    if (vm.out_col + n + 1 > screen_cols()) {
        forth_cr();
        forth_puts("  ");
    }
    forth_type(s, n);
    forth_space();
}

static void see_str(const char *s) { see_token(s, (cell)strlen(s)); }

static void see_num(cell x) {
    char buf[2 * CELL_BITS + 4];
    cell b = vm.base;
    char *p = buf + sizeof buf;
    bool neg = x < 0 && b == 10;
    ucell u = neg ? (ucell)0 - (ucell)x : (ucell)x;
    if (b < 2 || b > 36) b = 10;
    do {
        int d = (int)(u % (ucell)b);
        *--p = (char)(d < 10 ? '0' + d : 'A' + d - 10);
        u /= (ucell)b;
    } while (u);
    if (neg) *--p = '-';
    if (b == 16) *--p = '$';
    see_token(p, buf + sizeof buf - p);
}

static void see_xt_name(cell xt) {
    cell nt = xt_to_name(xt);
    if (nt)
        see_token(nt_name(nt), nt_len(nt));
    else
        see_str("<noname>");
}

static void see_string(const char *prefix, const char *s, cell n, const char *suffix) {
    char buf[300];
    int k = snprintf(buf, sizeof buf, "%s%.*s%s", prefix, (int)(n > 250 ? 250 : n), s, suffix);
    see_token(buf, k);
}

static void see_body(cell *body, cell *start) {
    cell *ip = body, *maxfwd = body;
    char buf[64];
    while (in_dict(ip) && ip < (cell *)vm.here) {
        cell xt = *ip++;
        if (!valid_xt(xt)) {
            see_str("???");
            break;
        }
        cell tok = *(cell *)xt;
        if (tok == T_EXIT && ip > maxfwd) {
            see_str(";");
            return;
        }
        switch (tok) {
        case T_LIT:
            see_num(*ip++);
            break;
        case T_2LIT:
            see_num(ip[0]);
            see_num(ip[1]);
            see_str("(double)");
            ip += 2;
            break;
        case T_FLIT: {
            fcell f;
            memcpy(&f, ip, sizeof f);
            ip += (FLOATSZ + CELLSZ - 1) / CELLSZ;
            fmt_float(f, buf, sizeof buf, 2);
            see_str(buf);
            break;
        }
        case T_BRANCH:
        case T_ZBRANCH:
        case T_DO:
        case T_QDO:
        case T_LOOP:
        case T_PLOOP:
        case T_OF: {
            cell *t = (cell *)*ip++;
            if (t > maxfwd) maxfwd = t;
            see_xt_name(xt);
            snprintf(buf, sizeof buf, "[%ld]", (long)(t - start));
            see_str(buf);
            break;
        }
        case T_SLIT:
        case T_DOTQ:
        case T_ABORTQ: {
            cell n = *ip++;
            const char *s = (const char *)ip;
            see_string(tok == T_SLIT ? "S\" " : tok == T_DOTQ ? ".\" " : "ABORT\" ", s, n, "\"");
            ip = (cell *)ALIGN_UP((ucell)ip + (ucell)n, CELLSZ);
            break;
        }
        case T_CLIT: {
            const uint8_t *s = (const uint8_t *)ip;
            see_string("C\" ", (const char *)s + 1, s[0], "\"");
            ip = (cell *)ALIGN_UP((ucell)ip + 1 + s[0], CELLSZ);
            break;
        }
        case T_LENTER:
            snprintf(buf, sizeof buf, "{locals:%ld args:%ld}", (long)ip[0], (long)ip[1]);
            see_str(buf);
            ip += 2;
            break;
        case T_LEXIT:
            ip++;
            break;
        case T_LFETCH:
        case T_LSTORE:
        case T_LPSTORE:
            snprintf(buf, sizeof buf, "%s%ld", tok == T_LFETCH ? "L@#" : tok == T_LSTORE ? "L!#" : "L+!#", (long)*ip++);
            see_str(buf);
            break;
        case T_DOES:
            see_str("DOES>");
            maxfwd = ip;
            break;
        default:
            see_xt_name(xt);
        }
        if (vm.break_flag) break;
    }
}

static void w_see(void) {
    char *s;
    cell n = parse_name(&s);
    cell nt = find_name(s, n);
    if (!nt) {
        vm.err_word = s;
        vm.err_wordlen = n;
        forth_throw(ERR_UNDEFINED);
    }
    cell xt = nt_to_xt(nt);
    cell tok = *(cell *)xt;
    cell *body = xt_body(xt);
    char buf[64];
    if (vm.out_col) forth_cr();
    switch (tok) {
    case T_DOCOL:
        see_str(":");
        type_name(nt);
        forth_space();
        see_body(body, body);
        break;
    case T_DOCREATE:
        see_str("CREATE");
        type_name(nt);
        snprintf(buf, sizeof buf, " ( body %08lX )", (unsigned long)(ucell)(body + 1));
        forth_puts(buf);
        if (body[0]) {
            forth_cr();
            see_str("DOES>");
            see_body((cell *)body[0], (cell *)body[0]);
        }
        break;
    case T_DOCON:
        see_num(body[0]);
        see_str("CONSTANT");
        type_name(nt);
        break;
    case T_DOVALUE:
        see_num(body[0]);
        see_str("VALUE");
        type_name(nt);
        break;
    case T_DO2CON:
    case T_DO2VALUE:
        see_num(body[1]);
        see_num(body[0]);
        see_str(tok == T_DO2CON ? "2CONSTANT" : "2VALUE");
        type_name(nt);
        break;
    case T_DOFCON:
    case T_DOFVALUE: {
        fcell f;
        memcpy(&f, body, sizeof f);
        fmt_float(f, buf, sizeof buf, 2);
        see_str(buf);
        see_str(tok == T_DOFCON ? "FCONSTANT" : "FVALUE");
        type_name(nt);
        break;
    }
    case T_DODEFER:
        see_str("DEFER");
        type_name(nt);
        forth_puts(" IS ");
        see_xt_name(body[0]);
        break;
    case T_CFUNC:
        type_name(nt);
        forth_puts(" is built in (C)");
        break;
    default:
        type_name(nt);
        forth_puts(" is a primitive");
        break;
    }
    if (nt_flags(nt) & F_IMMEDIATE) forth_puts(" IMMEDIATE");
    forth_cr();
}

/* ---------------- search order ---------------- */
static void w_forth_wordlist(void) { push((cell)vm.forth_wl); }
static void w_get_current(void) { push((cell)vm.current); }
static void w_set_current(void) { vm.current = (wordlist_t *)pop(); }
static void w_definitions(void) {
    if (vm.norder > 0) vm.current = vm.order[0];
}
static void w_wordlist(void) { push((cell)new_wordlist(NULL)); }

static void w_get_order(void) {
    for (int i = vm.norder - 1; i >= 0; i--) push((cell)vm.order[i]);
    push(vm.norder);
}

static void w_set_order(void) {
    cell n = pop();
    if (n == -1) {
        vm.order[0] = vm.forth_wl;
        vm.norder = 1;
        return;
    }
    if (n < 0 || n > MAX_ORDER) forth_throw(ERR_ORDER_OVER);
    for (cell i = 0; i < n; i++) vm.order[i] = (wordlist_t *)pop();
    vm.norder = (int)n;
}

static void w_only(void) {
    vm.order[0] = vm.forth_wl;
    vm.norder = 1;
}

static void w_also(void) {
    if (vm.norder >= MAX_ORDER) forth_throw(ERR_ORDER_OVER);
    if (vm.norder == 0) forth_throw(ERR_ORDER_UNDER);
    memmove(vm.order + 1, vm.order, (size_t)vm.norder * sizeof vm.order[0]);
    vm.norder++;
}

static void w_previous(void) {
    if (vm.norder <= 0) forth_throw(ERR_ORDER_UNDER);
    memmove(vm.order, vm.order + 1, (size_t)(vm.norder - 1) * sizeof vm.order[0]);
    vm.norder--;
}

static void set_first(wordlist_t *wl) {
    if (vm.norder == 0) vm.norder = 1;
    vm.order[0] = wl;
}
static void w_forth(void) { set_first(vm.forth_wl); }
static void w_internals(void) { set_first(vm.internals_wl); }

static void w_search_wordlist(void) {
    wordlist_t *wl = (wordlist_t *)pop();
    cell n = pop();
    const char *s = (const char *)pop();
    cell nt = find_in(wl, s, n);
    if (!nt) {
        push(0);
        return;
    }
    push(nt_to_xt(nt));
    push((nt_flags(nt) & F_IMMEDIATE) ? 1 : -1);
}

static void vocab_run(void) { set_first((wordlist_t *)((cell *)vm.cur_w)[2]); }

static void w_vocabulary(void) {
    char *s;
    cell n = parse_name(&s);
    if (n == 0) forth_throw(ERR_ZERO_NAME);
    wordlist_t *wl = new_wordlist(NULL);
    cell idx = -1;
    for (int i = 0; i < cword_count; i++)
        if (cfunc_table[i] == vocab_run) idx = i;
    cell nt = header(s, n, T_CFUNC);
    comma(idx);
    comma((cell)wl);
    wl->nt = nt;
    link_header(nt, vm.current);
}

static void print_wl(wordlist_t *wl) {
    if (wl->cname)
        forth_puts(wl->cname);
    else if (wl->nt)
        type_name(wl->nt);
    else {
        char buf[24];
        snprintf(buf, sizeof buf, "%lX", (unsigned long)(ucell)wl);
        forth_puts(buf);
    }
    forth_space();
}

static void w_order(void) {
    if (vm.out_col) forth_cr();
    for (int i = 0; i < vm.norder; i++) print_wl(vm.order[i]);
    forth_puts("  ( compiling into ");
    print_wl(vm.current);
    forth_puts(")");
    forth_cr();
}

static void w_n_to_r(void) {
    cell n = pop();
    if (n < 0 || depth() < n) forth_throw(ERR_STACK_UNDER);
    for (cell i = 0; i < n; i++) rpush(pop());
    rpush(n);
}

static void w_n_r_from(void) {
    cell n = rpop();
    for (cell i = 0; i < n; i++) push(rpop());
    push(n);
}

const cword_t tools_words[] = {
    {".S", w_dot_s, 0},
    {"F.S", w_dot_fs, 0},
    {"DUMP", w_dump, 0},
    {"ID.", w_id_dot, 0},
    {">NAME", w_to_name, 0},
    {"NAME>STRING", w_name_to_string, 0},
    {"NAME>INTERPRET", w_name_to_interpret, 0},
    {"NAME>COMPILE", w_name_to_compile, 0},
    {"TRAVERSE-WORDLIST", w_traverse_wordlist, 0},
    {"WORDS", w_words, 0},
    {"APROPOS", w_apropos, 0},
    {"SEE", w_see, 0},
    {"FORTH-WORDLIST", w_forth_wordlist, 0},
    {"GET-CURRENT", w_get_current, 0},
    {"SET-CURRENT", w_set_current, 0},
    {"DEFINITIONS", w_definitions, 0},
    {"WORDLIST", w_wordlist, 0},
    {"GET-ORDER", w_get_order, 0},
    {"SET-ORDER", w_set_order, 0},
    {"ONLY", w_only, 0},
    {"ALSO", w_also, 0},
    {"PREVIOUS", w_previous, 0},
    {"FORTH", w_forth, 0},
    {"INTERNALS", w_internals, 0},
    {"SEARCH-WORDLIST", w_search_wordlist, 0},
    {"VOCABULARY", w_vocabulary, 0},
    {"ORDER", w_order, 0},
    {"N>R", w_n_to_r, 0},
    {"NR>", w_n_r_from, 0},
    {0, 0, 0}};

const cword_t internal_tools_words[] = {
    {"(vocabulary)", vocab_run, 0},
    {0, 0, 0}};
