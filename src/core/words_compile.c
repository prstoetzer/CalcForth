/*
 * CalcForth compiler words: colon definitions, control structures,
 * string literals, POSTPONE, locals, MARKER, conditional compilation.
 *
 * SPDX-License-Identifier: MIT
 */
#include "forth.h"
#include "hal.h"

static cell xt_compile_comma;
cell boot_fence;            /* end of the built-in dictionary */

/* ---------------- control-flow stack ---------------- */
static void cs_push(cell addr, cell tag) {
    push(addr);
    push(tag);
}

static cell cs_pop(cell tag) {
    if (depth() < 2) forth_throw(ERR_CONTROL);
    cell t = pop();
    if (t != tag) forth_throw(ERR_CONTROL);
    return pop();
}

static cell placeholder(int tok) {
    comma(prim_xt[tok]);
    cell a = here();
    comma(0);
    return a;
}

static void resolve(cell addr) { *(cell *)addr = here(); }

static void w_if(void) { cs_push(placeholder(T_ZBRANCH), CS_ORIG); }
static void w_ahead(void) { cs_push(placeholder(T_BRANCH), CS_ORIG); }
static void w_then(void) { resolve(cs_pop(CS_ORIG)); }
static void w_else(void) {
    cell orig = cs_pop(CS_ORIG);
    cell n = placeholder(T_BRANCH);
    resolve(orig);
    cs_push(n, CS_ORIG);
}
static void w_begin(void) { cs_push(here(), CS_DEST); }
static void w_again(void) {
    cell d = cs_pop(CS_DEST);
    comma(prim_xt[T_BRANCH]);
    comma(d);
}
static void w_until(void) {
    cell d = cs_pop(CS_DEST);
    comma(prim_xt[T_ZBRANCH]);
    comma(d);
}
static void w_while(void) {
    cell d = cs_pop(CS_DEST);
    cs_push(placeholder(T_ZBRANCH), CS_ORIG);
    cs_push(d, CS_DEST);
}
static void w_repeat(void) {
    cell d = cs_pop(CS_DEST);
    comma(prim_xt[T_BRANCH]);
    comma(d);
    resolve(cs_pop(CS_ORIG));
}
static void w_do(void) { cs_push(placeholder(T_DO), CS_DO); }
static void w_qdo(void) { cs_push(placeholder(T_QDO), CS_DO); }
static void end_loop(int tok) {
    cell a = cs_pop(CS_DO);
    comma(prim_xt[tok]);
    comma(a + CELLSZ);
    resolve(a);
}
static void w_loop(void) { end_loop(T_LOOP); }
static void w_ploop(void) { end_loop(T_PLOOP); }

static void w_case(void) { cs_push(0, CS_CASE); }
static void w_of(void) { cs_push(placeholder(T_OF), CS_OF); }
static void w_endof(void) {
    cell of = cs_pop(CS_OF);
    if (depth() < 2 || vm.sp[0] != CS_CASE) forth_throw(ERR_CONTROL);
    comma(prim_xt[T_BRANCH]);
    cell p = here();
    comma(vm.sp[1]);
    vm.sp[1] = p;
    resolve(of);
}
static void w_endcase(void) {
    cell p = cs_pop(CS_CASE);
    comma(prim_xt[T_DROP]);
    while (p) {
        cell next = *(cell *)p;
        *(cell *)p = here();
        p = next;
    }
}

static void w_cs_pick(void) {
    cell u = pop();
    if (u < 0 || depth() < 2 * u + 2) forth_throw(ERR_CONTROL);
    cell a = vm.sp[2 * u + 1], t = vm.sp[2 * u];
    push(a);
    push(t);
}
static void w_cs_roll(void) {
    cell u = pop();
    if (u < 0 || depth() < 2 * u + 2) forth_throw(ERR_CONTROL);
    cell a = vm.sp[2 * u + 1], t = vm.sp[2 * u];
    memmove(vm.sp + 2, vm.sp, (size_t)(2 * u) * sizeof(cell));
    vm.sp[1] = a;
    vm.sp[0] = t;
}

/* ---------------- locals ---------------- */
static int locidx[MAX_LOCALS];
static int pending_start = -1; /* (LOCAL) declarations in progress */

int find_local(const char *name, cell len) {
    for (int i = vm.nlocals - 1; i >= 0; i--)
        if (name_eq(vm.locname[i], vm.loclen[i], name, len)) return locidx[i];
    return -1;
}

static void local_add(const char *s, cell n) {
    if (!vm.state) forth_throw(ERR_COMPILE_ONLY);
    if (vm.nlocals >= MAX_LOCALS) forth_throw_msg(ERR_UNSUPPORTED, "too many locals");
    if (n > NAME_MAX_LEN) forth_throw(ERR_NAME_LONG);
    memcpy(vm.locname[vm.nlocals], s, (size_t)n);
    vm.loclen[vm.nlocals] = (uint8_t)n;
    vm.nlocals++;
}

/* Finish a declaration of the locals start..nlocals-1, of which the
 * first nargs are initialised from the stack. */
static void locals_finish(int start, int nargs, bool reverse) {
    int k = vm.nlocals - start;
    if (k <= 0) return;
    for (int i = 0; i < start; i++) locidx[i] += k;
    for (int j = 0; j < k; j++) {
        int idx = j;
        if (reverse && j < nargs) idx = nargs - 1 - j;
        locidx[start + j] = idx;
    }
    comma(prim_xt[T_LENTER]);
    comma(k);
    comma(nargs);
    vm.locals_active += k;
}

static void locals_exit_code(void) {
    if (vm.locals_active) {
        comma(prim_xt[T_LEXIT]);
        comma(vm.locals_active);
    }
}

static void locals_reset(void) {
    vm.nlocals = 0;
    vm.locals_active = 0;
    pending_start = -1;
}

static void w_brace_colon(void) {
    int start = vm.nlocals, nargs = 0, mode = 0;
    for (;;) {
        char *s;
        cell n = parse_name(&s);
        if (n == 0) {
            if (!refill()) forth_throw(ERR_EOF);
            continue;
        }
        if (name_eq(s, n, ":}", 2)) break;
        if (mode == 0 && name_eq(s, n, "|", 1)) {
            mode = 1;
            continue;
        }
        if (mode < 2 && name_eq(s, n, "--", 2)) {
            mode = 2;
            continue;
        }
        if (mode == 2) continue;
        local_add(s, n);
        if (mode == 0) nargs++;
    }
    locals_finish(start, nargs, false);
}

static void w_locals_bar(void) {
    int start = vm.nlocals;
    for (;;) {
        char *s;
        cell n = parse_name(&s);
        if (n == 0) {
            if (!refill()) forth_throw(ERR_EOF);
            continue;
        }
        if (name_eq(s, n, "|", 1)) break;
        local_add(s, n);
    }
    locals_finish(start, vm.nlocals - start, true);
}

static void w_paren_local(void) {
    cell n = pop();
    const char *s = (const char *)pop();
    if (pending_start < 0) pending_start = vm.nlocals;
    if (n == 0) {
        int start = pending_start;
        pending_start = -1;
        locals_finish(start, vm.nlocals - start, true);
    } else
        local_add(s, n);
}

/* ---------------- definitions ---------------- */
static void w_colon(void) {
    char *s;
    cell n = parse_name(&s);
    if (n == 0) forth_throw(ERR_ZERO_NAME);
    cell nt = header(s, n, T_DOCOL);
    link_header(nt, vm.current);
    *nt_flags_ptr(nt) |= F_HIDDEN;
    vm.def_nt = nt;
    locals_reset();
    vm.state = FTRUE;
    cs_push(nt_to_xt(nt), CS_COLON);
}

static void w_noname(void) {
    cell nt = header("", 0, T_DOCOL);
    vm.def_nt = 0;
    locals_reset();
    vm.state = FTRUE;
    push(nt_to_xt(nt));
    cs_push(nt_to_xt(nt), CS_COLON);
}

static void w_semicolon(void) {
    cs_pop(CS_COLON);
    locals_exit_code();
    comma(prim_xt[T_EXIT]);
    locals_reset();
    if (vm.def_nt) reveal();
    vm.def_nt = 0;
    vm.state = 0;
}

static void w_exit(void) {
    locals_exit_code();
    comma(prim_xt[T_EXIT]);
}

static void w_does(void) {
    locals_exit_code();
    locals_reset();
    comma(prim_xt[T_DOES]);
}

static void w_recurse(void) { compile_xt(vm.latest_xt); }
static void w_left_bracket(void) { vm.state = 0; }
static void w_right_bracket(void) { vm.state = FTRUE; }
static void w_literal(void) { compile_literal(pop()); }
static void w_2literal(void) {
    cell hi = pop(), lo = pop();
    compile_2literal(lo, hi);
}
static void w_compile_comma(void) {
    cell xt = pop();
    if (!valid_xt(xt)) forth_throw(ERR_BAD_ADDR);
    compile_xt(xt);
}

static void w_postpone(void) {
    char *s;
    cell n = parse_name(&s);
    if (n == 0) forth_throw(ERR_ZERO_NAME);
    cell nt = find_name(s, n);
    if (!nt) {
        vm.err_word = s;
        vm.err_wordlen = n;
        forth_throw(ERR_UNDEFINED);
    }
    cell xt = nt_to_xt(nt);
    if (nt_flags(nt) & F_IMMEDIATE)
        compile_xt(xt);
    else {
        compile_literal(xt);
        compile_xt(xt_compile_comma);
    }
}

static void w_bracket_compile(void) {
    char *s;
    cell n = parse_name(&s);
    cell nt = find_name(s, n);
    if (!nt) {
        vm.err_word = s;
        vm.err_wordlen = n;
        forth_throw(ERR_UNDEFINED);
    }
    compile_xt(nt_to_xt(nt));
}

/* ---------------- string literals ---------------- */
static void compile_string(int tok, const char *s, cell n) {
    if (n < 0) n = 0;
    comma(prim_xt[tok]);
    comma(n);
    for (cell i = 0; i < n; i++) ccomma((uint8_t)s[i]);
    align_here();
}

static void w_sliteral(void) {
    cell n = pop();
    const char *s = (const char *)pop();
    compile_string(T_SLIT, s, n);
}

static char *transient(const char *s, cell n) {
    char *b = vm.sbuf[vm.sbuf_i];
    vm.sbuf_i = (vm.sbuf_i + 1) & 3;
    if (n > 255) n = 255;
    memcpy(b, s, (size_t)n);
    return b;
}

static void w_squote(void) {
    char *s;
    cell n = parse_delim('"', &s);
    if (vm.state)
        compile_string(T_SLIT, s, n);
    else {
        if (n > 255) forth_throw(ERR_PARSE_OVER);
        push((cell)transient(s, n));
        push(n);
    }
}

static int hexval(int c) {
    if (c >= '0' && c <= '9') return c - '0';
    c = upcase(c);
    if (c >= 'A' && c <= 'F') return c - 'A' + 10;
    return -1;
}

/* Parse an escaped string (S\") into buf; returns length. */
static cell parse_escaped(char *buf, cell max) {
    cell n = 0;
    while (vm.in < vm.srclen) {
        int c = (unsigned char)vm.src[vm.in++];
        if (c == '"') break;
        if (c == '\\' && vm.in < vm.srclen) {
            c = (unsigned char)vm.src[vm.in++];
            switch (c) {
            case 'a': c = 7; break;
            case 'b': c = 8; break;
            case 'e': c = 27; break;
            case 'f': c = 12; break;
            case 'l': c = 10; break;
            case 'm':
                if (n < max) buf[n++] = 13;
                c = 10;
                break;
            case 'n': c = 10; break;
            case 'q': c = '"'; break;
            case 'r': c = 13; break;
            case 't': c = 9; break;
            case 'v': c = 11; break;
            case 'z': c = 0; break;
            case 'x': {
                int h1 = vm.in < vm.srclen ? hexval((unsigned char)vm.src[vm.in]) : -1;
                int h2 = vm.in + 1 < vm.srclen ? hexval((unsigned char)vm.src[vm.in + 1]) : -1;
                if (h1 >= 0 && h2 >= 0) {
                    c = h1 * 16 + h2;
                    vm.in += 2;
                }
                break;
            }
            default: break; /* \" \\ and others: the character itself */
            }
        }
        if (n < max) buf[n++] = (char)c;
    }
    return n;
}

static void w_sbackslash_quote(void) {
    char buf[256];
    cell n = parse_escaped(buf, sizeof buf);
    if (vm.state)
        compile_string(T_SLIT, buf, n);
    else {
        push((cell)transient(buf, n));
        push(n);
    }
}

static void w_dot_quote(void) {
    char *s;
    cell n = parse_delim('"', &s);
    if (vm.state)
        compile_string(T_DOTQ, s, n);
    else
        forth_type(s, n);
}

static void w_cquote(void) {
    char *s;
    cell n = parse_delim('"', &s);
    if (n > 255) forth_throw(ERR_PARSE_OVER);
    if (vm.state) {
        comma(prim_xt[T_CLIT]);
        ccomma((uint8_t)n);
        for (cell i = 0; i < n; i++) ccomma((uint8_t)s[i]);
        align_here();
    } else {
        char *b = vm.sbuf[vm.sbuf_i];
        vm.sbuf_i = (vm.sbuf_i + 1) & 3;
        b[0] = (char)n;
        memcpy(b + 1, s, (size_t)n);
        push((cell)b);
    }
}

static void w_abort_quote(void) {
    char *s;
    cell n = parse_delim('"', &s);
    compile_string(T_ABORTQ, s, n);
}

/* ---------------- MARKER / FORGET ---------------- */
static void marker_run(void) {
    cell *d = (cell *)vm.cur_w + 2;
    cell h = d[0];
    wordlist_t *cur = (wordlist_t *)d[1];
    int no = (int)d[2];
    wordlist_t *ord[MAX_ORDER];
    for (int i = 0; i < no && i < MAX_ORDER; i++) ord[i] = (wordlist_t *)d[3 + i];
    marker_restore(h, cur, no, ord);
}

static void w_marker(void) {
    align_here();
    cell h = here();
    char *s;
    cell n = parse_name(&s);
    if (n == 0) forth_throw(ERR_ZERO_NAME);
    cell idx = -1;
    for (int i = 0; i < cword_count; i++)
        if (cfunc_table[i] == marker_run) idx = i;
    cell nt = header(s, n, T_CFUNC);
    comma(idx);
    comma(h);
    comma((cell)vm.current);
    comma(vm.norder);
    for (int i = 0; i < vm.norder; i++) comma((cell)vm.order[i]);
    link_header(nt, vm.current);
}

static void w_forget(void) {
    char *s;
    cell n = parse_name(&s);
    cell nt = find_name(s, n);
    if (!nt) {
        vm.err_word = s;
        vm.err_wordlen = n;
        forth_throw(ERR_UNDEFINED);
    }
    cell start = nt - (cell)ALIGN_UP(nt_len(nt) + 2, CELLSZ);
    if (start < boot_fence) forth_throw(ERR_FORGET);
    marker_restore(start, vm.current, vm.norder, vm.order);
}

/* ---------------- conditional compilation ---------------- */
static void skip_conditional(bool stop_at_else) {
    int level = 1;
    for (;;) {
        char *s;
        cell n = parse_name(&s);
        if (n == 0) {
            if (!refill()) return;
            continue;
        }
        if (name_eq(s, n, "[IF]", 4))
            level++;
        else if (name_eq(s, n, "[ELSE]", 6)) {
            if (level == 1 && stop_at_else) return;
        } else if (name_eq(s, n, "[THEN]", 6)) {
            if (--level == 0) return;
        }
    }
}

static void w_bracket_if(void) {
    if (!pop()) skip_conditional(true);
}
static void w_bracket_else(void) { skip_conditional(false); }
static void w_bracket_then(void) {}
static void w_bracket_defined(void) {
    char *s;
    cell n = parse_name(&s);
    push(FLAG(find_name(s, n) != 0));
}
static void w_bracket_undefined(void) {
    char *s;
    cell n = parse_name(&s);
    push(FLAG(find_name(s, n) == 0));
}

static void w_synonym(void) {
    char *s1, *s2;
    cell n1 = parse_name(&s1);
    cell n2 = parse_name(&s2);
    if (!n1 || !n2) forth_throw(ERR_ZERO_NAME);
    cell old = find_name(s2, n2);
    if (!old) {
        vm.err_word = s2;
        vm.err_wordlen = n2;
        forth_throw(ERR_UNDEFINED);
    }
    cell nt = header(s1, n1, T_DODEFER);
    comma(nt_to_xt(old));
    *nt_flags_ptr(nt) |= nt_flags(old) & (F_IMMEDIATE | F_COMPILE_ONLY);
    link_header(nt, vm.current);
}

void compile_words_init(void) { xt_compile_comma = find_xt_name("COMPILE,"); }

#define IC (F_IMMEDIATE | F_COMPILE_ONLY)
const cword_t compile_words[] = {
    {"IF", w_if, IC},
    {"ELSE", w_else, IC},
    {"THEN", w_then, IC},
    {"AHEAD", w_ahead, IC},
    {"BEGIN", w_begin, IC},
    {"AGAIN", w_again, IC},
    {"UNTIL", w_until, IC},
    {"WHILE", w_while, IC},
    {"REPEAT", w_repeat, IC},
    {"DO", w_do, IC},
    {"?DO", w_qdo, IC},
    {"LOOP", w_loop, IC},
    {"+LOOP", w_ploop, IC},
    {"CASE", w_case, IC},
    {"OF", w_of, IC},
    {"ENDOF", w_endof, IC},
    {"ENDCASE", w_endcase, IC},
    {"CS-PICK", w_cs_pick, 0},
    {"CS-ROLL", w_cs_roll, 0},
    {"{:", w_brace_colon, IC},
    {"LOCALS|", w_locals_bar, IC},
    {"(LOCAL)", w_paren_local, 0},
    {":", w_colon, 0},
    {":NONAME", w_noname, 0},
    {";", w_semicolon, IC},
    {"EXIT", w_exit, IC},
    {"DOES>", w_does, IC},
    {"RECURSE", w_recurse, IC},
    {"[", w_left_bracket, F_IMMEDIATE},
    {"]", w_right_bracket, 0},
    {"LITERAL", w_literal, IC},
    {"2LITERAL", w_2literal, IC},
    {"SLITERAL", w_sliteral, IC},
    {"COMPILE,", w_compile_comma, 0},
    {"POSTPONE", w_postpone, IC},
    {"[COMPILE]", w_bracket_compile, IC},
    {"S\"", w_squote, F_IMMEDIATE},
    {"S\\\"", w_sbackslash_quote, F_IMMEDIATE},
    {".\"", w_dot_quote, F_IMMEDIATE},
    {"C\"", w_cquote, F_IMMEDIATE},
    {"ABORT\"", w_abort_quote, IC},
    {"MARKER", w_marker, 0},
    {"FORGET", w_forget, 0},
    {"[IF]", w_bracket_if, F_IMMEDIATE},
    {"[ELSE]", w_bracket_else, F_IMMEDIATE},
    {"[THEN]", w_bracket_then, F_IMMEDIATE},
    {"[DEFINED]", w_bracket_defined, F_IMMEDIATE},
    {"[UNDEFINED]", w_bracket_undefined, F_IMMEDIATE},
    {"SYNONYM", w_synonym, 0},
    {0, 0, 0}};

const cword_t internal_compile_words[] = {
    {"(marker)", marker_run, 0},
    {0, 0, 0}};
