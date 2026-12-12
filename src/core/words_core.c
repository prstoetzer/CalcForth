/*
 * CalcForth core words implemented in C: number output, character I/O,
 * parsing, data space, defining words, and assorted Core / Core Ext
 * words that are not hot enough to be inline primitives.
 *
 * SPDX-License-Identifier: MIT
 */
#include <stdio.h>
#include <string.h>
#include "forth.h"
#include "hal.h"
#include "console.h"

/* ---------------- pictured numeric output ---------------- */
static void hold_char(int c) {
    if (vm.hld <= vm.hold) forth_throw(ERR_PNO_OVER);
    *--vm.hld = (char)c;
}

static int digit_char(int d) { return d < 10 ? '0' + d : 'A' + d - 10; }

static void w_less_sharp(void) { vm.hld = vm.hold + HOLD_SIZE; }

static void check_base(void) {
    if (vm.base < 2 || vm.base > 36) {
        vm.base = 10;
        forth_throw(ERR_BAD_NUM);
    }
}

static void w_sharp(void) {
    check_base();
    udcell ud = (udcell)dpop();
    hold_char(digit_char((int)(ud % (udcell)vm.base)));
    dpush((dcell)(ud / (udcell)vm.base));
}

static void w_sharp_s(void) {
    check_base();
    udcell ud = (udcell)dpop();
    do {
        hold_char(digit_char((int)(ud % (udcell)vm.base)));
        ud /= (udcell)vm.base;
    } while (ud);
    dpush(0);
}

static void w_sharp_greater(void) {
    dpop();
    push((cell)vm.hld);
    push((vm.hold + HOLD_SIZE) - vm.hld);
}

static void w_hold(void) { hold_char((int)pop()); }

static void w_holds(void) {
    cell n = pop();
    const char *s = (const char *)pop();
    while (n > 0) hold_char(s[--n]);
}

static void w_sign(void) {
    if (pop() < 0) hold_char('-');
}

/* format a double number in the current base */
static int fmt_dnum(dcell d, bool is_unsigned, char *buf, int max) {
    check_base();
    char tmp[2 * CELL_BITS + 2];
    int n = 0;
    bool neg = !is_unsigned && d < 0;
    udcell u = neg ? (udcell)0 - (udcell)d : (udcell)d;
    do {
        tmp[n++] = (char)digit_char((int)(u % (udcell)vm.base));
        u /= (udcell)vm.base;
    } while (u);
    int k = 0;
    if (neg && k < max) buf[k++] = '-';
    while (n > 0 && k < max) buf[k++] = tmp[--n];
    return k;
}

void print_dnum(dcell d, cell width, bool trailing) {
    char buf[2 * CELL_BITS + 4];
    int n = fmt_dnum(d, false, buf, sizeof buf);
    if (width > n) forth_spaces(width - n);
    forth_type(buf, n);
    if (trailing) forth_space();
}

static void print_udnum(udcell d, cell width, bool trailing) {
    char buf[2 * CELL_BITS + 4];
    int n = fmt_dnum((dcell)d, true, buf, sizeof buf);
    if (width > n) forth_spaces(width - n);
    forth_type(buf, n);
    if (trailing) forth_space();
}

void print_number(cell n) { print_dnum(n, 0, true); }
void print_unsigned(ucell n) { print_udnum(n, 0, true); }

static void w_dot(void) { print_number(pop()); }
static void w_udot(void) { print_unsigned((ucell)pop()); }
static void w_dot_r(void) {
    cell w = pop();
    print_dnum(pop(), w, false);
}
static void w_udot_r(void) {
    cell w = pop();
    print_udnum((ucell)pop(), w, false);
}
static void w_ddot(void) { print_dnum(dpop(), 0, true); }
static void w_ddot_r(void) {
    cell w = pop();
    print_dnum(dpop(), w, false);
}
static void w_uddot(void) { print_udnum((udcell)dpop(), 0, true); }
static void w_question(void) { print_number(*(cell *)pop()); }
static void w_hex_dot(void) {
    cell b = vm.base;
    vm.base = 16;
    print_unsigned((ucell)pop());
    vm.base = b;
}
static void w_dec_dot(void) {
    cell b = vm.base;
    vm.base = 10;
    print_number(pop());
    vm.base = b;
}

/* ---------------- character I/O ---------------- */
static void w_emit(void) { forth_emit((int)pop()); }
static void w_type(void) {
    cell n = pop();
    const char *s = (const char *)pop();
    forth_type(s, n);
}
static void w_cr(void) { forth_cr(); }
static void w_space(void) { forth_space(); }
static void w_spaces(void) { forth_spaces(pop()); }
static void w_key(void) { push(forth_key()); }
static void w_key_q(void) { push(FLAG(forth_key_avail())); }
static void w_accept(void) {
    cell max = pop();
    char *buf = (char *)pop();
    cell n = forth_accept(buf, max);
    push(n < 0 ? 0 : n);
}
static void w_question_cr(void) {
    if (vm.out_col) forth_cr();
}
static void w_out(void) { push((cell)&vm.out_col); }

/* ---------------- input source ---------------- */
static void w_source(void) {
    if (vm.isrc[vm.isp].type == SRC_BLOCK && vm.blk) vm.src = block_address(vm.blk, true);
    push((cell)vm.src);
    push(vm.srclen);
}
static void w_to_in(void) { push((cell)&vm.in); }
static void w_source_id(void) {
    cell id = vm.isrc[vm.isp].id;
    push(id == -2 ? -1 : id);
}
static void w_refill(void) { push(FLAG(refill())); }
static void w_tib(void) { push((cell)vm.tib); }
static void w_span(void) { push((cell)&vm.span); }
static void w_blk(void) { push((cell)&vm.blk); }

static void w_save_input(void) {
    input_src_t *s = &vm.isrc[vm.isp];
    uint64_t pos = s->linepos;
    push((cell)s->line);
    push((cell)(pos >> 32));
    push((cell)(pos & 0xFFFFFFFFu));
    push(vm.blk);
    push(s->id);
    push(vm.in);
    push(6);
}

static void w_restore_input(void) {
    cell n = pop();
    if (n != 6) {
        while (n-- > 0) pop();
        push(FTRUE);
        return;
    }
    cell in = pop(), id = pop(), blk = pop();
    uint64_t pos = (uint64_t)(ucell)pop();
    pos |= (uint64_t)(ucell)pop() << 32;
    long line = (long)pop();
    input_src_t *s = &vm.isrc[vm.isp];
    if (id != s->id) {
        push(FTRUE);
        return;
    }
    if (s->type == SRC_FILE && pos != s->linepos) {
        cell len;
        bool eof;
        if (file_seek(id, pos) || read_line_from(id, s->linebuf, LINEBUF_SIZE, &len, &eof) || eof) {
            push(FTRUE);
            return;
        }
        s->linepos = pos;
        s->line = line;
        vm.src = s->linebuf;
        vm.srclen = len;
    }
    vm.blk = blk;
    if (s->type == SRC_BLOCK) vm.src = block_address(blk, true);
    vm.in = in;
    push(FFALSE);
}

/* ---------------- parsing ---------------- */
static void w_parse(void) {
    char *s;
    cell n = parse_delim((char)pop(), &s);
    push((cell)s);
    push(n);
}

static void w_parse_name(void) {
    char *s;
    cell n = parse_name(&s);
    push((cell)s);
    push(n);
}

static void w_word(void) {
    char delim = (char)pop();
    if (vm.isrc[vm.isp].type == SRC_BLOCK && vm.blk) vm.src = block_address(vm.blk, true);
    cell i = vm.in, n = vm.srclen;
    const char *s = vm.src;
    if (delim == ' ')
        while (i < n && (unsigned char)s[i] <= ' ') i++;
    else
        while (i < n && s[i] == delim) i++;
    cell start = i;
    if (delim == ' ')
        while (i < n && (unsigned char)s[i] > ' ') i++;
    else
        while (i < n && s[i] != delim) i++;
    cell len = i - start;
    if (len > 255) len = 255;
    if (i < n) i++;
    vm.in = i;
    vm.wordbuf[0] = (char)len;
    memcpy(vm.wordbuf + 1, s + start, (size_t)len);
    vm.wordbuf[len + 1] = ' ';
    push((cell)vm.wordbuf);
}

static void w_char(void) {
    char *s;
    cell n = parse_name(&s);
    if (n == 0) forth_throw(ERR_ZERO_NAME);
    push((unsigned char)s[0]);
}

static void w_bracket_char(void) {
    char *s;
    cell n = parse_name(&s);
    if (n == 0) forth_throw(ERR_ZERO_NAME);
    compile_literal((unsigned char)s[0]);
}

static bool source_is_file(void) {
    input_src_t *s = &vm.isrc[vm.isp];
    return s->type == SRC_FILE || s->id == -2;
}

static void w_paren(void) {
    for (;;) {
        cell i = vm.in;
        while (i < vm.srclen && vm.src[i] != ')') i++;
        if (i < vm.srclen) {
            vm.in = i + 1;
            return;
        }
        vm.in = vm.srclen;
        if (!source_is_file() || !refill()) return;
    }
}

static void w_backslash(void) {
    if (vm.blk && vm.isrc[vm.isp].type == SRC_BLOCK)
        vm.in = (vm.in + 63) & ~(cell)63;
    else
        vm.in = vm.srclen;
}

static void w_dot_paren(void) {
    char *s;
    cell n = parse_delim(')', &s);
    forth_type(s, n);
}

static void w_to_number(void) {
    cell n = pop();
    const char *s = (const char *)pop();
    udcell ud = (udcell)dpop();
    check_base();
    while (n > 0) {
        int c = (unsigned char)*s, d;
        if (c >= '0' && c <= '9')
            d = c - '0';
        else if (upcase(c) >= 'A' && upcase(c) <= 'Z')
            d = upcase(c) - 'A' + 10;
        else
            break;
        if (d >= vm.base) break;
        ud = ud * (udcell)vm.base + (udcell)d;
        s++;
        n--;
    }
    dpush((dcell)ud);
    push((cell)s);
    push(n);
}

/* S>NUMBER? ( c-addr u -- d flag )  gforth-style helper */
static void w_s_to_number(void) {
    cell n = pop();
    const char *s = (const char *)pop();
    cell lo = 0, hi = 0;
    fcell f;
    int r = number_convert(s, n, &lo, &hi, &f);
    if (r == 1) hi = lo < 0 ? -1 : 0;
    push(lo);
    push(hi);
    push(FLAG(r == 1 || r == 2));
}

/* ---------------- data space ---------------- */
static void w_here(void) { push(here()); }
static void w_allot(void) { allot(pop()); }
static void w_comma(void) { comma(pop()); }
static void w_c_comma(void) { ccomma((uint8_t)pop()); }
static void w_align(void) { align_here(); }
static void w_unused(void) { push(vm.dict_end - vm.here); }
static void w_pad(void) { push((cell)vm.pad); }
static void w_base(void) { push((cell)&vm.base); }
static void w_decimal(void) { vm.base = 10; }
static void w_hex(void) { vm.base = 16; }
static void w_binary(void) { vm.base = 2; }
static void w_octal(void) { vm.base = 8; }
static void w_state(void) { push((cell)&vm.state); }
static void w_erase(void) {
    cell n = pop();
    void *p = (void *)pop();
    if (n > 0) memset(p, 0, (size_t)n);
}
static void w_roll(void) {
    cell u = pop();
    if (u < 0 || depth() <= u) forth_throw(ERR_STACK_UNDER);
    cell x = vm.sp[u];
    memmove(vm.sp + 1, vm.sp, (size_t)u * sizeof(cell));
    vm.sp[0] = x;
}
static void w_2rot(void) {
    need(6);
    cell a = vm.sp[5], b = vm.sp[4];
    memmove(vm.sp + 2, vm.sp, 4 * sizeof(cell));
    vm.sp[1] = a;
    vm.sp[0] = b;
}
static void w_minus_2rot(void) {
    need(6);
    cell a = vm.sp[1], b = vm.sp[0];
    memmove(vm.sp, vm.sp + 2, 4 * sizeof(cell));
    vm.sp[5] = a;
    vm.sp[4] = b;
}
static void w_2nip(void) {
    need(4);
    vm.sp[3] = vm.sp[1];
    vm.sp[2] = vm.sp[0];
    vm.sp += 2;
}
static void w_2tuck(void) {
    need(4);
    cell a = vm.sp[1], b = vm.sp[0];
    push(0);
    push(0);
    memmove(vm.sp, vm.sp + 2, 4 * sizeof(cell));
    vm.sp[5] = a;
    vm.sp[4] = b;
}

static dcell dget(void) { return dpop(); }
static void w_dmax(void) {
    dcell b = dget(), a = dget();
    dpush(a > b ? a : b);
}
static void w_dmin(void) {
    dcell b = dget(), a = dget();
    dpush(a < b ? a : b);
}

/* M-star-slash ( d1 n1 +n2 -- d2 ) with a triple-cell intermediate */
static void w_m_star_slash(void) {
    cell n2 = pop(), n1 = pop();
    dcell d1 = dpop();
    if (n2 == 0) forth_throw(ERR_DIV0);
    bool neg = (d1 < 0) != (n1 < 0);
    udcell ud = d1 < 0 ? (udcell)0 - (udcell)d1 : (udcell)d1;
    ucell un = n1 < 0 ? (ucell)0 - (ucell)n1 : (ucell)n1;
    ucell div = n2 < 0 ? (ucell)0 - (ucell)n2 : (ucell)n2;
    if (n2 < 0) neg = !neg;
    /* triple product t2:t1:t0 = ud * un */
    udcell lo = (udcell)(ucell)ud * un;
    udcell hi = (udcell)(ucell)(ud >> CELL_BITS) * un + (lo >> CELL_BITS);
    ucell t0 = (ucell)lo, t1 = (ucell)hi, t2 = (ucell)(hi >> CELL_BITS);
    /* divide t2:t1:t0 by div */
    udcell r = 0, q;
    ucell q2, q1, q0;
    r = t2;
    q2 = (ucell)(r / div);
    r %= div;
    q = (r << CELL_BITS) | t1;
    q1 = (ucell)(q / div);
    r = q % div;
    q = (r << CELL_BITS) | t0;
    q0 = (ucell)(q / div);
    r = q % div;
    (void)q2;
    udcell res = ((udcell)q1 << CELL_BITS) | q0;
    /* symmetric division, consistent with / */
    dcell d = neg ? (dcell)((udcell)0 - res) : (dcell)res;
    dpush(d);
}

/* ---------------- defining words ---------------- */
static cell parse_new_name(char **s) {
    cell n = parse_name(s);
    if (n == 0) forth_throw(ERR_ZERO_NAME);
    return n;
}

cell create_word(cell token) {
    char *s;
    cell n = parse_new_name(&s);
    cell nt = header(s, n, token);
    link_header(nt, vm.current);
    return nt;
}

static void w_create(void) {
    create_word(T_DOCREATE);
    comma(0);
}
static void w_variable(void) {
    create_word(T_DOCREATE);
    comma(0);
    comma(0);
}
static void w_2variable(void) {
    create_word(T_DOCREATE);
    comma(0);
    comma(0);
    comma(0);
}
static void w_constant(void) {
    cell x = pop();
    create_word(T_DOCON);
    comma(x);
}
static void w_value(void) {
    cell x = pop();
    create_word(T_DOVALUE);
    comma(x);
}
static void w_2constant(void) {
    cell hi = pop(), lo = pop();
    create_word(T_DO2CON);
    comma(hi);
    comma(lo);
}
static void w_2value(void) {
    cell hi = pop(), lo = pop();
    create_word(T_DO2VALUE);
    comma(hi);
    comma(lo);
}
static void w_buffer_colon(void) {
    cell n = pop();
    create_word(T_DOCREATE);
    comma(0);
    allot(n);
}

static cell defer_unset_xt;
static void w_defer_unset(void) { forth_throw_msg(ERR_UNSUPPORTED, "deferred word not set"); }
static void w_defer(void) {
    create_word(T_DODEFER);
    comma(defer_unset_xt);
}

static cell xt_of_parsed(void) {
    char *s;
    cell n = parse_name(&s);
    if (n == 0) forth_throw(ERR_ZERO_NAME);
    cell nt = find_name(s, n);
    if (!nt) {
        vm.err_word = s;
        vm.err_wordlen = n;
        forth_throw(ERR_UNDEFINED);
    }
    return nt_to_xt(nt);
}

static void check_defer(cell xt) {
    if (*(cell *)xt != T_DODEFER) forth_throw(ERR_ARG_TYPE);
}

static void w_is(void) {
    cell xt = xt_of_parsed();
    check_defer(xt);
    if (vm.state) {
        compile_literal((cell)(xt_body(xt)));
        compile_xt(prim_xt[T_STORE]);
    } else
        *xt_body(xt) = pop();
}
static void w_action_of(void) {
    cell xt = xt_of_parsed();
    check_defer(xt);
    if (vm.state) {
        compile_literal((cell)(xt_body(xt)));
        compile_xt(prim_xt[T_FETCH]);
    } else
        push(*xt_body(xt));
}
static void w_defer_fetch(void) {
    cell xt = pop();
    check_defer(xt);
    push(*xt_body(xt));
}
static void w_defer_store(void) {
    cell xt = pop();
    check_defer(xt);
    *xt_body(xt) = pop();
}

extern int find_local(const char *name, cell len);

static void do_to(bool plus) {
    char *s;
    cell n = parse_name(&s);
    if (n == 0) forth_throw(ERR_ZERO_NAME);
    if (vm.state && vm.nlocals) {
        int k = find_local(s, n);
        if (k >= 0) {
            comma(prim_xt[plus ? T_LPSTORE : T_LSTORE]);
            comma(k);
            return;
        }
    }
    cell nt = find_name(s, n);
    if (!nt) {
        vm.err_word = s;
        vm.err_wordlen = n;
        forth_throw(ERR_UNDEFINED);
    }
    cell xt = nt_to_xt(nt);
    cell tok = *(cell *)xt;
    cell *body = xt_body(xt);
    int store;
    switch (tok) {
    case T_DOVALUE: store = plus ? T_PSTORE : T_STORE; break;
    case T_DO2VALUE: store = T_2STORE; break;
    case T_DOFVALUE: store = T_FSTORE; break;
    default: forth_throw(ERR_ARG_TYPE);
    }
    if (plus && tok != T_DOVALUE) {
        /* +TO for 2VALUE / FVALUE handled by Forth-level words */
        if (tok == T_DOFVALUE) {
            if (vm.state) {
                compile_literal((cell)body);
                compile_xt(find_xt_name("F+!"));
            } else {
                fcell f, add = fpop();
                memcpy(&f, body, sizeof f);
                f += add;
                memcpy(body, &f, sizeof f);
            }
            return;
        }
        if (vm.state) {
            compile_literal((cell)body);
            compile_xt(find_xt_name("D+!"));
        } else {
            dcell d = dpop();
            dcell old = (dcell)(((udcell)(ucell)body[0] << CELL_BITS) | (ucell)body[1]);
            old += d;
            body[0] = (cell)(old >> CELL_BITS);
            body[1] = (cell)(ucell)old;
        }
        return;
    }
    if (vm.state) {
        compile_literal((cell)body);
        compile_xt(prim_xt[store]);
    } else {
        switch (store) {
        case T_STORE: *body = pop(); break;
        case T_PSTORE: *body += pop(); break;
        case T_2STORE: body[0] = pop(); body[1] = pop(); break;
        case T_FSTORE: {
            fcell f = fpop();
            memcpy(body, &f, sizeof f);
            break;
        }
        }
    }
}
static void w_to(void) { do_to(false); }
static void w_plus_to(void) { do_to(true); }

static void w_to_body(void) {
    cell xt = pop();
    if (!valid_xt(xt)) forth_throw(ERR_BAD_ADDR);
    cell tok = *(cell *)xt;
    if (tok == T_DOCREATE)
        push(xt + 2 * CELLSZ);
    else
        push(xt + CELLSZ);
}

static void w_tick(void) { push(xt_of_parsed()); }
static void w_bracket_tick(void) { compile_literal(xt_of_parsed()); }

static void w_find(void) {
    uint8_t *cs = (uint8_t *)pop();
    cell nt = find_name((const char *)cs + 1, cs[0]);
    if (!nt) {
        push((cell)cs);
        push(0);
        return;
    }
    push(nt_to_xt(nt));
    push((nt_flags(nt) & F_IMMEDIATE) ? 1 : -1);
}

static void w_immediate(void) {
    if (vm.latest) *nt_flags_ptr(vm.latest) |= F_IMMEDIATE;
}
static void w_compile_only(void) {
    if (vm.latest) *nt_flags_ptr(vm.latest) |= F_COMPILE_ONLY;
}

static void w_evaluate(void) {
    cell n = pop();
    const char *s = (const char *)pop();
    evaluate(s, n);
}

static void w_abort(void) { forth_throw(ERR_ABORT); }
static void w_quit(void) { forth_throw(ERR_QUIT); }
static void w_bye(void) {
    forth_flush();
    hal_bye();
}

static void w_throw(void) {
    cell c = pop();
    if (c) forth_throw(c); /* with the message a word returned this ior with, if any */
}

/* ERROR$ ( n -- c-addr u ): what an error code means, with what the word
 * that returned it said, as THROW would show it */
static void w_error_str(void) {
    static char buf[200];
    cell c = pop();
    const char *m = throw_message(c);
    if (m)
        snprintf(buf, sizeof buf, "%s", m);
    else
        snprintf(buf, sizeof buf, "error %ld", (long)c);
    if (vm.abort_msg && vm.abort_code == c && c) {
        size_t k = strlen(buf);
        snprintf(buf + k, sizeof buf - k, ": %.*s", (int)vm.abort_len, vm.abort_msg);
    }
    push((cell)buf);
    push((cell)strlen(buf));
}

static void w_catch(void) {
    cell xt = pop();
    catch_frame_t f;
    f.sp = vm.sp;
    f.rp = vm.rp;
    f.fp = vm.fp;
    f.lp = vm.lp;
    f.isp = vm.isp;
    f.state = vm.state;
    f.prev = vm.catch_top;
    vm.catch_top = &f;
    if (setjmp(f.jb) == 0) {
        forth_execute(xt);
        vm.catch_top = f.prev;
        push(0);
    } else {
        vm.catch_top = f.prev;
        vm.sp = f.sp;
        vm.rp = f.rp;
        vm.fp = f.fp;
        vm.lp = f.lp;
        unwind_input(f.isp);
        push(vm.throw_code); /* its message stays for ERROR$, or for THROW again */
    }
}

/* ENVIRONMENT? */
static void w_environment_q(void) {
    cell n = pop();
    const char *s = (const char *)pop();
    struct {
        const char *name;
        int kind; /* 1 = single, 2 = double, 3 = float */
        cell v1, v2;
    } env[] = {
        {"/COUNTED-STRING", 1, 255, 0},
        {"/HOLD", 1, HOLD_SIZE, 0},
        {"/PAD", 1, PAD_SIZE, 0},
        {"ADDRESS-UNIT-BITS", 1, 8, 0},
        {"FLOORED", 1, FFALSE, 0},
        {"MAX-CHAR", 1, 255, 0},
        {"MAX-N", 1, CELL_MAX, 0},
        {"MAX-U", 1, -1, 0},
        {"MAX-D", 2, -1, CELL_MAX},
        {"MAX-UD", 2, -1, -1},
        {"RETURN-STACK-CELLS", 1, RSTACK_CELLS, 0},
        {"STACK-CELLS", 1, DSTACK_CELLS, 0},
        {"FLOATING-STACK", 1, FSTACK_CELLS, 0},
        {"#LOCALS", 1, MAX_LOCALS, 0},
        {"WORDLISTS", 1, MAX_ORDER, 0},
        {"MAX-FLOAT", 3, 0, 0},
        {"CORE", 1, FTRUE, 0}, {"CORE-EXT", 1, FTRUE, 0},
        {"BLOCK", 1, FTRUE, 0}, {"BLOCK-EXT", 1, FTRUE, 0},
        {"DOUBLE", 1, FTRUE, 0}, {"DOUBLE-EXT", 1, FTRUE, 0},
        {"EXCEPTION", 1, FTRUE, 0}, {"EXCEPTION-EXT", 1, FTRUE, 0},
        {"FACILITY", 1, FTRUE, 0}, {"FACILITY-EXT", 1, FTRUE, 0},
        {"FILE", 1, FTRUE, 0}, {"FILE-EXT", 1, FTRUE, 0},
        {"FLOATING", 1, FTRUE, 0}, {"FLOATING-EXT", 1, FTRUE, 0},
        {"LOCALS", 1, FTRUE, 0}, {"LOCALS-EXT", 1, FTRUE, 0},
        {"MEMORY-ALLOC", 1, FTRUE, 0}, {"MEMORY-ALLOC-EXT", 1, FTRUE, 0},
        {"TOOLS", 1, FTRUE, 0}, {"TOOLS-EXT", 1, FTRUE, 0},
        {"SEARCH-ORDER", 1, FTRUE, 0}, {"SEARCH-ORDER-EXT", 1, FTRUE, 0},
        {"STRING", 1, FTRUE, 0}, {"STRING-EXT", 1, FTRUE, 0},
    };
    for (size_t i = 0; i < sizeof env / sizeof env[0]; i++) {
        if (name_eq(env[i].name, (cell)strlen(env[i].name), s, n)) {
            if (env[i].kind == 1)
                push(env[i].v1);
            else if (env[i].kind == 2) {
                push(env[i].v1);
                push(env[i].v2);
            } else
                fpush(1.7976931348623157e308);
            push(FTRUE);
            return;
        }
    }
    push(FFALSE);
}

static void w_noop(void) {}

static void w_dplus_store(void) {
    cell *a = (cell *)pop();
    dcell d = dpop();
    dcell old = (dcell)(((udcell)(ucell)a[0] << CELL_BITS) | (ucell)a[1]);
    old += d;
    a[0] = (cell)(old >> CELL_BITS);
    a[1] = (cell)(ucell)old;
}

static void w_ms(void) {
    cell ms = pop();
    forth_flush();
    uint64_t end = hal_us() + (uint64_t)(ms < 0 ? 0 : ms) * 1000;
    while (hal_us() < end) {
        hal_poll();
        if (vm.break_flag) {
            vm.break_flag = 0;
            forth_throw(ERR_INTERRUPT);
        }
        cell e = forth_idle();
        if (e) forth_throw(e);
        if (hal_us() >= end) break;
        uint64_t left = end - hal_us();
        if (left > 2000) hal_delay_us(1000);
        else if (left > 0 && left <= 2000) hal_delay_us((uint32_t)left);
    }
}

static void w_ticks(void) { push((cell)(hal_us() / 1000)); }
static void w_idle_xt_store(void) { vm.idle_xt = pop(); } /* ( xt|0 -- ) */

/* ---------------------------------------------------------------- background jobs
 * A job is a word run every so many milliseconds (or once), at the moments
 * CalcForth waits: KEY and MS call forth_idle every 10 ms, and a program's
 * own loop can call PAUSE. A job runs to its end each time, on the stacks of
 * whatever was waiting; one that fails, or leaves the stacks deeper or
 * shallower, is stopped with a note, and the stacks are put back. A job runs
 * with STATE interpreting, and BASE is put back after it. Brk while a job
 * runs stops the job and, as ever, what was waiting. */
#define NJOBS 16
static struct {
    cell xt;
    int32_t every; /* ms; below 0 for once */
    uint32_t next; /* when it is due, in TICKS */
} jobs[NJOBS];
static bool in_jobs;

static void job_note(int i, const char *why, cell code) {
    char buf[64];
    int n = code ? snprintf(buf, sizeof buf, "\nJob %d stopped: error %ld\n", i, (long)code)
                 : snprintf(buf, sizeof buf, "\nJob %d stopped: %s\n", i, why);
    forth_type(buf, n);
}

/* CATCH, from C: 0, or the error the word threw (the stacks then as they were) */
static cell catch_xt(cell xt) {
    catch_frame_t f;
    f.sp = vm.sp;
    f.rp = vm.rp;
    f.fp = vm.fp;
    f.lp = vm.lp;
    f.isp = vm.isp;
    f.state = vm.state;
    f.prev = vm.catch_top;
    vm.catch_top = &f;
    if (setjmp(f.jb) == 0) {
        forth_execute(xt);
        vm.catch_top = f.prev;
        return 0;
    }
    vm.catch_top = f.prev;
    vm.sp = f.sp;
    vm.rp = f.rp;
    vm.fp = f.fp;
    vm.lp = f.lp;
    unwind_input(f.isp);
    return vm.throw_code;
}

/* the jobs that are due, each once; a Brk is passed on once the job has stopped */
static cell run_jobs(void) {
    cell brk = 0;
    if (in_jobs) return 0;
    in_jobs = true;
    for (int i = 0; i < NJOBS && !brk; i++) {
        cell xt = jobs[i].xt;
        uint32_t now = (uint32_t)(hal_us() / 1000);
        if (!xt || (int32_t)(now - jobs[i].next) < 0) continue;
        if (jobs[i].every < 0)
            jobs[i].xt = 0;
        else
            jobs[i].next = now + (uint32_t)jobs[i].every;
        cell *sp = vm.sp;
        fcell *fp = vm.fp;
        cell state = vm.state, base = vm.base; /* a job runs interpreting, and leaves BASE as it was */
        vm.state = 0;
        cell e = catch_xt(xt);
        vm.state = state;
        vm.base = base;
        if (e) {
            jobs[i].xt = 0;
            job_note(i, NULL, e);
            if (e == ERR_INTERRUPT) brk = e;
        } else if (vm.sp != sp || vm.fp != fp) {
            jobs[i].xt = 0;
            vm.sp = sp;
            vm.fp = fp;
            job_note(i, "it changed the stack", 0);
        }
    }
    in_jobs = false;
    return brk;
}

static bool any_jobs(void) {
    for (int i = 0; i < NJOBS; i++)
        if (jobs[i].xt) return true;
    return false;
}
bool forth_idle_wanted(void) { return vm.idle_xt || any_jobs(); }

/* KEY and MS, while they wait: the jobs, and IDLE-XT's word, at most every
 * 10 ms and never inside themselves (a job's own MS or KEY just waits) */
cell forth_idle(void) {
    static bool busy;
    static uint64_t next;
    if (busy || (!vm.idle_xt && !any_jobs())) return 0;
    uint64_t now = hal_us();
    if (now < next) return 0;
    next = now + 10000;
    busy = true;
    cell e = run_jobs();
    if (!e && vm.idle_xt) e = catch_xt(vm.idle_xt);
    busy = false;
    return e; /* the caller throws it, once its own state is tidy */
}

static void w_pause(void) { /* PAUSE ( -- ) */
    cell e = run_jobs();
    if (e) forth_throw(e);
}

static void job_add(bool once) { /* ( xt ms -- id ) */
    cell ms = pop(), xt = pop();
    if (!valid_xt(xt)) forth_throw(ERR_BAD_ADDR);
    if (ms < 0) ms = 0;
    if (once && ms < 1) ms = 1;
    if (ms > 0x7FFFFFFF) ms = 0x7FFFFFFF;
    for (int i = 0; i < NJOBS; i++)
        if (!jobs[i].xt) {
            jobs[i].every = once ? -(int32_t)ms : (int32_t)ms;
            jobs[i].next = (uint32_t)(hal_us() / 1000) + (uint32_t)ms;
            jobs[i].xt = xt;
            push(i);
            return;
        }
    push(-1);
}
static void w_every(void) { job_add(false); } /* EVERY ( xt ms -- id ) */
static void w_after(void) { job_add(true); }  /* AFTER ( xt ms -- id ) */
static void w_stop_job(void) {                /* STOP-JOB ( id -- ) */
    cell i = pop();
    if (i >= 0 && i < NJOBS) jobs[i].xt = 0;
}
static void w_stop_jobs(void) { memset(jobs, 0, sizeof jobs); } /* STOP-JOBS ( -- ) */
static void w_job_q(void) { /* JOB? ( id -- ms xt | 0 ) a job, if there is one: ms below 0 for once */
    cell i = pop();
    if (i < 0 || i >= NJOBS || !jobs[i].xt) {
        push(0);
        return;
    }
    push(jobs[i].every);
    push(jobs[i].xt);
}
static void w_utime(void) { dpush((dcell)hal_us()); }
static void w_us(void) {
    cell us = pop();
    uint64_t end = hal_us() + (uint64_t)(us < 0 ? 0 : us);
    while (hal_us() < end) {
    }
}

void core_words_init(void) {
    defer_unset_xt = find_xt_name("(defer-unset)");
}

const cword_t core_words[] = {
    {"<#", w_less_sharp, 0},
    {"#", w_sharp, 0},
    {"#S", w_sharp_s, 0},
    {"#>", w_sharp_greater, 0},
    {"HOLD", w_hold, 0},
    {"HOLDS", w_holds, 0},
    {"SIGN", w_sign, 0},
    {".", w_dot, 0},
    {"U.", w_udot, 0},
    {".R", w_dot_r, 0},
    {"U.R", w_udot_r, 0},
    {"D.", w_ddot, 0},
    {"D.R", w_ddot_r, 0},
    {"UD.", w_uddot, 0},
    {"?", w_question, 0},
    {"H.", w_hex_dot, 0},
    {"DEC.", w_dec_dot, 0},
    {"EMIT", w_emit, 0},
    {"TYPE", w_type, 0},
    {"CR", w_cr, 0},
    {"SPACE", w_space, 0},
    {"SPACES", w_spaces, 0},
    {"KEY", w_key, 0},
    {"KEY?", w_key_q, 0},
    {"ACCEPT", w_accept, 0},
    {"?CR", w_question_cr, 0},
    {"OUT", w_out, 0},
    {"SOURCE", w_source, 0},
    {">IN", w_to_in, 0},
    {"SOURCE-ID", w_source_id, 0},
    {"REFILL", w_refill, 0},
    {"TIB", w_tib, 0},
    {"SPAN", w_span, 0},
    {"BLK", w_blk, 0},
    {"SAVE-INPUT", w_save_input, 0},
    {"RESTORE-INPUT", w_restore_input, 0},
    {"PARSE", w_parse, 0},
    {"PARSE-NAME", w_parse_name, 0},
    {"WORD", w_word, 0},
    {"CHAR", w_char, 0},
    {"[CHAR]", w_bracket_char, F_IMMEDIATE | F_COMPILE_ONLY},
    {"(", w_paren, F_IMMEDIATE},
    {"\\", w_backslash, F_IMMEDIATE},
    {".(", w_dot_paren, F_IMMEDIATE},
    {">NUMBER", w_to_number, 0},
    {"S>NUMBER?", w_s_to_number, 0},
    {"HERE", w_here, 0},
    {"ALLOT", w_allot, 0},
    {",", w_comma, 0},
    {"C,", w_c_comma, 0},
    {"ALIGN", w_align, 0},
    {"UNUSED", w_unused, 0},
    {"PAD", w_pad, 0},
    {"BASE", w_base, 0},
    {"DECIMAL", w_decimal, 0},
    {"HEX", w_hex, 0},
    {"BINARY", w_binary, 0},
    {"OCTAL", w_octal, 0},
    {"STATE", w_state, 0},
    {"ERASE", w_erase, 0},
    {"ROLL", w_roll, 0},
    {"2ROT", w_2rot, 0},
    {"-2ROT", w_minus_2rot, 0},
    {"2NIP", w_2nip, 0},
    {"2TUCK", w_2tuck, 0},
    {"DMAX", w_dmax, 0},
    {"DMIN", w_dmin, 0},
    {"M*/", w_m_star_slash, 0},
    {"CREATE", w_create, 0},
    {"VARIABLE", w_variable, 0},
    {"2VARIABLE", w_2variable, 0},
    {"CONSTANT", w_constant, 0},
    {"VALUE", w_value, 0},
    {"2CONSTANT", w_2constant, 0},
    {"2VALUE", w_2value, 0},
    {"BUFFER:", w_buffer_colon, 0},
    {"DEFER", w_defer, 0},
    {"IS", w_is, F_IMMEDIATE},
    {"ACTION-OF", w_action_of, F_IMMEDIATE},
    {"DEFER@", w_defer_fetch, 0},
    {"DEFER!", w_defer_store, 0},
    {"TO", w_to, F_IMMEDIATE},
    {"+TO", w_plus_to, F_IMMEDIATE},
    {">BODY", w_to_body, 0},
    {"'", w_tick, 0},
    {"[']", w_bracket_tick, F_IMMEDIATE | F_COMPILE_ONLY},
    {"FIND", w_find, 0},
    {"IMMEDIATE", w_immediate, 0},
    {"COMPILE-ONLY", w_compile_only, 0},
    {"EVALUATE", w_evaluate, 0},
    {"ABORT", w_abort, 0},
    {"QUIT", w_quit, 0},
    {"BYE", w_bye, 0},
    {"THROW", w_throw, 0},
    {"ERROR$", w_error_str, 0},
    {"CATCH", w_catch, 0},
    {"ENVIRONMENT?", w_environment_q, 0},
    {"NOOP", w_noop, 0},
    {"D+!", w_dplus_store, 0},
    {"MS", w_ms, 0},
    {"IDLE-XT!", w_idle_xt_store, 0},
    {"PAUSE", w_pause, 0},
    {"EVERY", w_every, 0},
    {"AFTER", w_after, 0},
    {"STOP-JOB", w_stop_job, 0},
    {"STOP-JOBS", w_stop_jobs, 0},
    {"JOB?", w_job_q, 0},
    {"TICKS", w_ticks, 0},
    {"UTIME", w_utime, 0},
    {"US", w_us, 0},
    {0, 0, 0}};

const cword_t internal_core_words[] = {
    {"(defer-unset)", w_defer_unset, 0},
    {0, 0, 0}};
