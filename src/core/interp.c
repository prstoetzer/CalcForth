/*
 * CalcForth outer interpreter: input sources, parsing, number
 * conversion, the text interpreter, EVALUATE, INCLUDE, QUIT and error
 * reporting.
 *
 * SPDX-License-Identifier: MIT
 */
#include <stdio.h>
#include <ctype.h>
#include "forth.h"
#include "hal.h"
#include "console.h"

extern bool io_raw_keys; /* io.c: RAW-KEYS */

static char linebufs[MAX_INPUT_NEST][LINEBUF_SIZE];
extern int find_local(const char *name, cell len);

/* memory "files" used for the embedded Forth source */
typedef struct {
    const char *base;
    size_t len, pos;
} memsrc_t;
static memsrc_t memsrc[MAX_INPUT_NEST];

/* ------------------------------------------------------------------ */
/* Input source stack                                                  */
/* ------------------------------------------------------------------ */
static void store_live(void) {
    input_src_t *s = &vm.isrc[vm.isp];
    s->buf = vm.src;
    s->len = vm.srclen;
    s->in = vm.in;
    s->blk = vm.blk;
}

static void load_live(void) {
    input_src_t *s = &vm.isrc[vm.isp];
    vm.src = s->buf;
    vm.srclen = s->len;
    vm.in = s->in;
    vm.blk = s->blk;
    if (s->type == SRC_BLOCK && vm.blk) vm.src = block_address(vm.blk, true);
}

void push_input(int type) {
    if (vm.isp + 1 >= MAX_INPUT_NEST) forth_throw(ERR_EXC_OVER);
    store_live();
    vm.isp++;
    input_src_t *s = &vm.isrc[vm.isp];
    memset(s, 0, sizeof *s);
    s->type = type;
    s->linebuf = linebufs[vm.isp];
    vm.in = 0;
    vm.blk = 0;
    vm.src = s->linebuf;
    vm.srclen = 0;
}

void pop_input(void) {
    if (vm.isp == 0) return;
    vm.isp--;
    load_live();
}

void unwind_input(int to_isp) {
    if (vm.isp <= to_isp) return;
    while (vm.isp > to_isp) {
        input_src_t *s = &vm.isrc[vm.isp];
        if (s->type == SRC_FILE && s->id) {
            cell fid = s->id;
            s->id = 0;
            hal_file_close_fid(fid);
        }
        vm.isp--;
    }
    load_live();
}

static void source_refresh(void) {
    if (vm.isrc[vm.isp].type == SRC_BLOCK && vm.blk) vm.src = block_address(vm.blk, true);
}

/* ------------------------------------------------------------------ */
/* Parsing                                                             */
/* ------------------------------------------------------------------ */
static inline bool is_ws(int c) { return c <= ' '; }

cell parse_name(char **out) {
    source_refresh();
    cell i = vm.in, n = vm.srclen;
    const char *s = vm.src;
    if (i < 0) i = 0;
    while (i < n && is_ws((unsigned char)s[i])) i++;
    cell start = i;
    while (i < n && !is_ws((unsigned char)s[i])) i++;
    *out = (char *)s + start;
    cell len = i - start;
    if (i < n) i++; /* skip delimiter */
    vm.in = i;
    return len;
}

cell parse_delim(char delim, char **out) {
    source_refresh();
    cell i = vm.in, n = vm.srclen;
    const char *s = vm.src;
    if (i < 0) i = 0;
    if (i > n) i = n;
    cell start = i;
    while (i < n && s[i] != delim) i++;
    *out = (char *)s + start;
    cell len = i - start;
    if (i < n) i++;
    vm.in = i;
    return len;
}

/* ------------------------------------------------------------------ */
/* REFILL                                                              */
/* ------------------------------------------------------------------ */
static bool mem_readline(memsrc_t *m, char *buf, cell max, cell *len) {
    if (m->pos >= m->len) return false;
    cell n = 0;
    while (m->pos < m->len) {
        char c = m->base[m->pos++];
        if (c == '\n') break;
        if (c == '\r') continue;
        if (n < max) buf[n++] = c;
    }
    *len = n;
    return true;
}

bool refill(void) {
    input_src_t *s = &vm.isrc[vm.isp];
    switch (s->type) {
    case SRC_TERM: {
        cell n = forth_accept(vm.tib, TIB_SIZE);
        if (n < 0) return false;
        vm.src = vm.tib;
        vm.srclen = n;
        vm.in = 0;
        return true;
    }
    case SRC_FILE: {
        cell len;
        bool eof;
        s->linepos = file_tell(s->id);
        if (read_line_from(s->id, s->linebuf, LINEBUF_SIZE, &len, &eof) || eof) return false;
        s->line++;
        vm.src = s->linebuf;
        vm.srclen = len;
        vm.in = 0;
        return true;
    }
    case SRC_BLOCK:
        vm.blk++;
        vm.in = 0;
        vm.src = block_address(vm.blk, true);
        vm.srclen = 1024;
        return true;
    default:
        if (s->id == -2) { /* memory file */
            cell len;
            memsrc_t *m = &memsrc[vm.isp];
            s->linepos = m->pos;
            if (!mem_readline(m, s->linebuf, LINEBUF_SIZE, &len)) return false;
            s->line++;
            vm.src = s->linebuf;
            vm.srclen = len;
            vm.in = 0;
            return true;
        }
        return false;
    }
}

/* ------------------------------------------------------------------ */
/* Number conversion                                                   */
/* ------------------------------------------------------------------ */
static int digit_value(int c) {
    if (c >= '0' && c <= '9') return c - '0';
    c = upcase(c);
    if (c >= 'A' && c <= 'Z') return c - 'A' + 10;
    return -1;
}

/* Text-interpreter floating point literal: [sign] digits [. digits] E [sign] digits
 * (also .digits E ...).  Lower case e accepted. */
static bool float_literal(const char *s, cell len, fcell *f) {
    cell i = 0, nd = 0;
    bool has_e = false;
    if (i < len && (s[i] == '+' || s[i] == '-')) i++;
    while (i < len && isdigit((unsigned char)s[i])) i++, nd++;
    if (i < len && s[i] == '.') {
        i++;
        while (i < len && isdigit((unsigned char)s[i])) i++, nd++;
    }
    if (nd == 0) return false;
    if (i < len && (s[i] == 'E' || s[i] == 'e')) {
        has_e = true;
        i++;
        if (i < len && (s[i] == '+' || s[i] == '-')) i++;
        while (i < len && isdigit((unsigned char)s[i])) i++;
    }
    if (!has_e || i != len) return false;
    return to_float(s, len, f);
}

int number_convert(const char *s, cell len, cell *lo, cell *hi, fcell *f) {
    cell base = vm.base;
    const char *p = s;
    cell n = len;
    bool neg = false, prefixed = false;
    if (n <= 0) return 0;
    if (n == 3 && p[0] == '\'' && p[2] == '\'') {
        *lo = (unsigned char)p[1];
        return 1;
    }
    if (*p == '#' || *p == '&') {
        base = 10, p++, n--, prefixed = true;
    } else if (*p == '$') {
        base = 16, p++, n--, prefixed = true;
    } else if (*p == '%') {
        base = 2, p++, n--, prefixed = true;
    }
    if (n > 0 && *p == '-') neg = true, p++, n--;
    if (!prefixed && base <= 16 && n > 2 && p[0] == '0' && (p[1] == 'x' || p[1] == 'X'))
        base = 16, p += 2, n -= 2;
    if (n <= 0) goto try_float;
    if (base < 2 || base > 36) return 0;
    {
        udcell acc = 0;
        bool dbl = false;
        cell digits = 0;
        for (cell i = 0; i < n; i++) {
            int c = (unsigned char)p[i];
            if (c == '.' && i == n - 1 && digits > 0) {
                dbl = true;
                break;
            }
            int d = digit_value(c);
            if (d < 0 || d >= base) goto try_float;
            acc = acc * (udcell)base + (udcell)d;
            digits++;
        }
        if (digits == 0) goto try_float;
        if (neg) acc = (udcell)0 - acc;
        *lo = (cell)(ucell)acc;
        if (dbl) {
            *hi = (cell)(ucell)(acc >> CELL_BITS);
            return 2;
        }
        return 1;
    }
try_float:
    if (vm.base == 10 && float_literal(s, len, f)) return 3;
    return 0;
}

/* ------------------------------------------------------------------ */
/* Compilation helpers                                                 */
/* ------------------------------------------------------------------ */
void compile_xt(cell xt) { comma(xt); }

void compile_literal(cell x) {
    comma(prim_xt[T_LIT]);
    comma(x);
}

void compile_2literal(cell lo, cell hi) {
    comma(prim_xt[T_2LIT]);
    comma(lo);
    comma(hi);
}

void compile_fliteral(fcell f) {
    comma(prim_xt[T_FLIT]);
    cell n = (FLOATSZ + CELLSZ - 1) / CELLSZ;
    cell tmp[4] = {0, 0, 0, 0};
    memcpy(tmp, &f, sizeof f);
    for (cell i = 0; i < n; i++) comma(tmp[i]);
}


/* ------------------------------------------------------------------ */
/* The text interpreter                                                */
/* ------------------------------------------------------------------ */
void check_stacks(void) {
    if (vm.sp > vm.sp0) {
        vm.sp = vm.sp0;
        forth_throw(ERR_STACK_UNDER);
    }
    if (vm.sp < vm.splim) forth_throw(ERR_STACK_OVER);
    if (vm.rp > vm.rp0) {
        vm.rp = vm.rp0;
        forth_throw(ERR_RSTACK_UNDER);
    }
    if (vm.rp < vm.rplim) forth_throw(ERR_RSTACK_OVER);
    if (vm.fp > vm.fp0) {
        vm.fp = vm.fp0;
        forth_throw(ERR_FSTACK_UNDER);
    }
    if (vm.fp < vm.fplim) forth_throw(ERR_FSTACK_OVER);
}

void interpret_token(char *name, cell len) {
    vm.err_word = name;
    vm.err_wordlen = len;
    if (vm.state && vm.nlocals) {
        int k = find_local(name, len);
        if (k >= 0) {
            comma(prim_xt[T_LFETCH]);
            comma(k);
            return;
        }
    }
    cell nt = find_name(name, len);
    if (nt) {
        cell xt = nt_to_xt(nt);
        uint8_t fl = nt_flags(nt);
        if (vm.state && !(fl & F_IMMEDIATE))
            compile_xt(xt);
        else {
            if (!vm.state && (fl & F_COMPILE_ONLY)) forth_throw(ERR_COMPILE_ONLY);
            forth_execute(xt);
        }
    } else {
        cell lo = 0, hi = 0;
        fcell f = 0;
        switch (number_convert(name, len, &lo, &hi, &f)) {
        case 1:
            if (vm.state)
                compile_literal(lo);
            else
                push(lo);
            break;
        case 2:
            if (vm.state)
                compile_2literal(lo, hi);
            else {
                push(lo);
                push(hi);
            }
            break;
        case 3:
            if (vm.state)
                compile_fliteral(f);
            else
                fpush(f);
            break;
        default:
            forth_throw(ERR_UNDEFINED);
        }
    }
}

void interpret(void) {
    if ((uint8_t *)__builtin_frame_address(0) < vm.cstack_limit) forth_throw(ERR_RSTACK_OVER);
    for (;;) {
        char *name;
        cell len = parse_name(&name);
        if (len == 0) break;
        interpret_token(name, len);
        check_stacks();
    }
}

void evaluate(const char *s, cell len) {
    push_input(SRC_EVAL);
    input_src_t *src = &vm.isrc[vm.isp];
    src->id = -1;
    vm.src = (char *)s;
    vm.srclen = len;
    vm.in = 0;
    interpret();
    pop_input();
}

void evaluate_cstr(const char *s) { evaluate(s, (cell)strlen(s)); }

/* Interpret an in-memory text as if it were a file. */
void include_memory(const char *name, const char *text, size_t len) {
    push_input(SRC_EVAL);
    input_src_t *src = &vm.isrc[vm.isp];
    src->id = -2;
    src->name = name;
    memsrc[vm.isp].base = text;
    memsrc[vm.isp].len = len;
    memsrc[vm.isp].pos = 0;
    while (refill()) interpret();
    pop_input();
}

void include_file(cell fid, const char *name) {
    push_input(SRC_FILE);
    input_src_t *src = &vm.isrc[vm.isp];
    src->id = fid;
    src->name = name;
    src->line = 0;
    while (refill()) interpret();
    src->id = 0;
    pop_input();
    hal_file_close_fid(fid);
}

/* ------------------------------------------------------------------ */
/* Exceptions                                                          */
/* ------------------------------------------------------------------ */
void forth_throw(cell code) {
    /* a message goes only with the code it was given for (ABORT" keeps its own) */
    if (code != ERR_ABORTQ && vm.abort_code != code) vm.abort_msg = NULL;
    vm.throw_code = code;
    if (vm.catch_top) longjmp(vm.catch_top->jb, 1);
    /* no handler at all: fatal */
    hal_fatal("uncaught exception");
}

void forth_ior_msg(cell ior, const char *msg) {
    vm.abort_msg = msg;
    vm.abort_len = msg ? (cell)strlen(msg) : 0;
    vm.abort_code = ior;
}

void forth_throw_msg(cell code, const char *msg) {
    forth_ior_msg(code, msg);
    forth_throw(code);
}

const char *throw_message(cell code) {
    switch (code) {
    case -1: return "aborted";
    case -3: return "stack overflow";
    case -4: return "stack underflow";
    case -5: return "return stack overflow";
    case -6: return "return stack underflow";
    case -7: return "do-loops nested too deeply";
    case -8: return "dictionary overflow";
    case -9: return "invalid memory address";
    case -10: return "division by zero";
    case -11: return "result out of range";
    case -12: return "argument type mismatch";
    case -13: return "undefined word";
    case -14: return "interpreting a compile-only word";
    case -15: return "invalid FORGET";
    case -16: return "attempt to use zero-length string as a name";
    case -17: return "pictured numeric output string overflow";
    case -18: return "parsed string overflow";
    case -19: return "definition name too long";
    case -20: return "write to a read-only location";
    case -21: return "unsupported operation";
    case -22: return "control structure mismatch";
    case -23: return "address alignment exception";
    case -24: return "invalid numeric argument";
    case -25: return "return stack imbalance";
    case -26: return "loop parameters unavailable";
    case -27: return "invalid recursion";
    case -28: return "user interrupt";
    case -29: return "compiler nesting";
    case -30: return "obsolescent feature";
    case -31: return ">BODY used on non-CREATEd definition";
    case -32: return "invalid name argument";
    case -33: return "block read exception";
    case -34: return "block write exception";
    case -35: return "invalid block number";
    case -36: return "invalid file position";
    case -37: return "file I/O exception";
    case -38: return "non-existent file";
    case -39: return "unexpected end of file";
    case -40: return "invalid BASE for floating point conversion";
    case -41: return "loss of precision";
    case -42: return "floating-point divide by zero";
    case -43: return "floating-point result out of range";
    case -44: return "floating-point stack overflow";
    case -45: return "floating-point stack underflow";
    case -46: return "floating-point invalid argument";
    case -47: return "compilation word list deleted";
    case -48: return "invalid POSTPONE";
    case -49: return "search-order overflow";
    case -50: return "search-order underflow";
    case -51: return "compilation word list changed";
    case -52: return "control-flow stack overflow";
    case -53: return "exception stack overflow";
    case -54: return "floating-point underflow";
    case -55: return "floating-point unidentified fault";
    case -56: return "QUIT";
    case -57: return "exception in sending or receiving a character";
    case -58: return "[IF], [ELSE], or [THEN] exception";
    case -59: return "ALLOCATE";
    case -60: return "FREE";
    case -310: return "network is down";
    case -311: return "host not found";
    case -312: return "connection refused";
    case -313: return "connection reset";
    case -314: return "network timeout";
    case -315: return "TLS handshake failed";
    case -316: return "certificate not trusted";
    case -317: return "HTTP request failed";
    case -318: return "out of network memory";
    case -319: return "Wi-Fi password rejected";
    case -320: return "Wi-Fi network not found";
    case -321: return "Wi-Fi connection failed";
    case -322: return "no Wi-Fi on this board";
    case -323: return "connection closed";
    case -324: return "port already in use";
    case -330: return "not a sound file CalcForth can play";
    case -331: return "not a picture CalcForth can read";
    case -332: return "a kind of picture CalcForth does not show";
    case -340: return "no SSH method both ends know";
    case -341: return "SSH login refused";
    case -342: return "SSH host key does not check out";
    case -343: return "SSH protocol error";
    case -350: return "no answer from the I2C device";
    case -351: return "timed out";
    case -352: return "in use already";
    case -353: return "those pins cannot do that";
    case -354: return "error in a PIO program";
    case -360: return "Bluetooth is off";
    case -361: return "the Bluetooth connection failed";
    case -362: return "the device does not offer that";
    case -363: return "the device refused (GATT error)";
    case -61: return "RESIZE";
    case -62: return "CLOSE-FILE";
    case -63: return "CREATE-FILE";
    case -64: return "DELETE-FILE";
    case -65: return "FILE-POSITION";
    case -66: return "FILE-SIZE";
    case -67: return "FILE-STATUS";
    case -68: return "FLUSH-FILE";
    case -69: return "OPEN-FILE";
    case -70: return "READ-FILE";
    case -71: return "READ-LINE";
    case -72: return "RENAME-FILE";
    case -73: return "REPOSITION-FILE";
    case -74: return "RESIZE-FILE";
    case -75: return "WRITE-FILE";
    case -76: return "WRITE-LINE";
    case -77: return "malformed xchar";
    case -78: return "SUBSTITUTE";
    case -79: return "REPLACES";
    case -300: return "no SD card";
    default: return NULL;
    }
}

/* True if a name that was not found is defined in a word list that is not
 * in the search order, such as FORTH after a vocabulary name typed alone. */
static bool in_hidden_wordlist(const char *name, cell len) {
    if (len <= 0 || find_name(name, len)) return false;
    for (wordlist_t *wl = vm.wordlists; wl; wl = wl->link)
        if (find_in(wl, name, len)) return true;
    return false;
}

static void print_location(void) {
    /* innermost file being included */
    for (int i = vm.isp; i > 0; i--) {
        input_src_t *s = &vm.isrc[i];
        if ((s->type == SRC_FILE || s->id == -2) && s->name) {
            char buf[32];
            forth_puts(s->name);
            snprintf(buf, sizeof buf, ":%ld: ", s->line);
            forth_puts(buf);
            return;
        }
    }
}

static void show_source_line(void) {
    /* show the offending line with a marker, when it isn't the line the
     * user just typed */
    if (vm.isp == 0 || !vm.err_word) return;
    const char *src = vm.src;
    cell len = vm.srclen;
    if (!src || vm.err_word < src || vm.err_word > src + len) return;
    cell off = vm.err_word - src;
    cell start = 0, end = len;
    /* trim to a window that fits a small screen */
    cell width = hal_console_cols() - 2;
    if (width < 20) width = 20;
    if (off > width - 10) start = off - (width - 10);
    if (end - start > width) end = start + width;
    forth_cr();
    forth_puts("  ");
    for (cell i = start; i < end; i++) forth_emit(src[i] == '\t' ? ' ' : src[i]);
    forth_cr();
    forth_puts("  ");
    for (cell i = start; i < off; i++) forth_emit(' ');
    cell n = vm.err_wordlen;
    if (n < 1) n = 1;
    if (off + n > end) n = end - off;
    if (n < 1) n = 1;
    for (cell i = 0; i < n; i++) forth_emit('^');
}

void print_error(cell code) {
    if (code == ERR_ABORT || code == ERR_QUIT) return;
    hal_console_error_color(true);
    if (vm.out_col) forth_cr();
    print_location();
    if (code == ERR_ABORTQ) {
        forth_type(vm.abort_msg, vm.abort_len);
    } else {
        const char *m = throw_message(code);
        char buf[48];
        if (code == ERR_UNDEFINED || code == ERR_COMPILE_ONLY) {
            forth_type(vm.err_word, vm.err_wordlen);
            forth_puts(" ? ");
            if (code == ERR_UNDEFINED && vm.err_word && in_hidden_wordlist(vm.err_word, vm.err_wordlen))
                m = "not in the search order";
        }
        if (m)
            forth_puts(m);
        else {
            snprintf(buf, sizeof buf, "error %ld", (long)code);
            forth_puts(buf);
        }
        if (vm.abort_msg && code != ERR_ABORTQ) {
            forth_puts(": ");
            forth_type(vm.abort_msg, vm.abort_len);
        }
    }
    show_source_line();
    hal_console_error_color(false);
    forth_cr();
}

/* Discard a partially compiled definition after an error. */
void abort_definition(void) {
    if (vm.def_nt && vm.latest == vm.def_nt && (nt_flags(vm.def_nt) & F_HIDDEN)) {
        unsigned h = name_hash(nt_name(vm.def_nt), nt_len(vm.def_nt));
        for (wordlist_t *wl = vm.wordlists; wl; wl = wl->link)
            if (wl->heads[h] == vm.def_nt) wl->heads[h] = nt_link(vm.def_nt);
        vm.here = (uint8_t *)vm.def_start;
        marker_restore((cell)vm.here, vm.current, vm.norder, vm.order);
    }
    vm.def_nt = 0;
    vm.nlocals = 0;
    vm.locals_active = 0;
}

static void reset_stacks(void) {
    vm.sp = vm.sp0;
    vm.rp = vm.rp0;
    vm.fp = vm.fp0;
    vm.lp = vm.lp0;
}

/* ------------------------------------------------------------------ */
/* QUIT                                                                */
/* ------------------------------------------------------------------ */
void quit_loop(void) {
    static catch_frame_t top;
    for (;;) {
        vm.catch_top = &top;
        top.prev = NULL;
        if (setjmp(top.jb) == 0) {
            vm.rp = vm.rp0;
            vm.lp = vm.lp0;
            unwind_input(0);
            vm.isrc[0].type = SRC_TERM;
            vm.state = 0;
            for (;;) {
                hal_prompt_hook();
                if (!refill()) hal_bye();
                if (!vm.quiet && hal_interactive()) forth_emit(' ');
                interpret();
                if (!vm.quiet) {
                    forth_puts(vm.state ? " compiled" : " ok");
                    forth_cr();
                }
            }
        } else {
            cell code = vm.throw_code;
            forth_flush();
            print_error(code);
            if (vm.state) abort_definition();
            unwind_input(0);
            close_all_files();
            reset_stacks();
            vm.state = 0;
            vm.abort_msg = NULL;
            vm.err_word = NULL;
            vm.break_flag = 0;
            vm.nlocals = 0;
            /* a program stopped while it was another computer's terminal
             * (TERMINAL-MODE, RAW-KEYS) leaves the prompt as it should be */
            if (con_term_mode() != 0) con_set_term(0);
            io_raw_keys = false;
            hal_error_hook(code);
        }
    }
}

void interp_init(void) {
    vm.isp = 0;
    memset(&vm.isrc[0], 0, sizeof vm.isrc[0]);
    vm.isrc[0].type = SRC_TERM;
    vm.src = vm.tib;
    vm.srclen = 0;
    vm.in = 0;
    vm.base = 10;
    vm.state = 0;
    vm.precision = 15;
}
