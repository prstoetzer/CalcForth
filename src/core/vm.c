/*
 * CalcForth inner interpreter.
 *
 * Indirect-threaded code with a token in each code field.  The code field
 * holds a small integer which selects the machine-code routine through a
 * computed-goto table.  Colon definitions hold a list of execution tokens
 * (addresses of code fields).
 *
 * Register conventions inside vm_run():
 *   ip   - next cell of threaded code
 *   w    - code field of the word being executed
 *   tos  - top of data stack (cached)
 *   sp   - points at the second stack item (memory form sp + 1)
 *   rp   - return stack (grows down)
 *   fp   - float stack (memory form, grows down)
 *   lp   - locals stack (grows down)
 *
 * SPDX-License-Identifier: MIT
 */
#include <math.h>
#include "forth.h"

vm_t vm;
cell prim_xt[T_NTOKENS];

#define POLL_INTERVAL 512

static inline bool xt_ok(cell xt) {
    if ((uint8_t *)xt < vm.dict || (uint8_t *)xt >= vm.dict_end || (xt & (CELLSZ - 1))) return false;
    cell tok = *(cell *)xt;
    if (tok < 0 || tok >= T_NTOKENS) return false;
    if (tok == T_CFUNC && (((cell *)xt)[1] < 0 || ((cell *)xt)[1] >= cword_count)) return false;
    return true;
}

bool valid_xt(cell xt) { return xt_ok(xt); }

/* A return address taken off the return stack must lead back into threaded
 * code: either to the cell after the one that vm_run() started with, or to
 * a cell in the dictionary that holds a valid execution token.  Anything
 * else was put there by >R, or the return address was taken away by R> or
 * RDROP, and following it would crash the system.
 *
 * code_index() gives the offset of an address from the start of the
 * dictionary in cells, rotated so that a misaligned address or one outside
 * the dictionary gives a huge number: one compare checks both, which keeps
 * the test cheap on the Cortex-M0+. */
#if CELL_BITS == 64
#define CELL_SHIFT 3
#else
#define CELL_SHIFT 2
#endif
static inline ucell code_index(ucell a, ucell lo) {
    ucell d = a - lo;
    return (d >> CELL_SHIFT) | (d << (CELL_BITS - CELL_SHIFT));
}

static inline bool ret_ok(const cell *p, const cell *home, ucell lo, ucell ncells) {
    if (__builtin_expect(code_index((ucell)p, lo) < ncells, 1)) {
        cell x = *p;
        if (code_index((ucell)x, lo) >= ncells) return false;
        ucell tok = (ucell)*(cell *)x;
        if (tok >= T_NTOKENS) return false;
        return tok != T_CFUNC || (ucell)((cell *)x)[1] < (ucell)cword_count;
    }
    return p == home;
}

static void vm_check_slow(void) {
    if (vm.sp > vm.sp0) {
        vm.sp = vm.sp0;
        forth_throw(ERR_STACK_UNDER);
    }
    if (vm.sp < vm.splim) forth_throw(ERR_STACK_OVER);
    if (vm.rp < vm.rplim) forth_throw(ERR_RSTACK_OVER);
    if (vm.rp > vm.rp0) forth_throw(ERR_RSTACK_UNDER);
    if (vm.poll_count <= 0) {
        vm.poll_count = POLL_INTERVAL;
        hal_poll();
    }
    if (vm.break_flag) {
        vm.break_flag = 0;
        forth_throw(ERR_INTERRUPT);
    }
}

static void bad_xt(void) { forth_throw(ERR_BAD_ADDR); }
static void __attribute__((noreturn)) rstack_imbalance(void) { forth_throw(ERR_RSTACK_IMBAL); }

/* The shadow of a return stack cell that holds no return address points at
 * this one-cell thread, whose word throws -25: so even a value left by >R
 * that happens to equal it leads nowhere dangerous. */
static cell rs_trap_thread[1];

void rshadow_reset(void) {
    cell *shadow = vm.rplim - STACK_GUARD + RSHADOW_OFF;
    for (int i = 0; i < RSTACK_CELLS + 2 * STACK_GUARD; i++) shadow[i] = (cell)rs_trap_thread;
}

void rshadow_init(void) {
    rs_trap_thread[0] = nt_to_xt(make_cword("(RSTACK-TRAP)", rstack_imbalance, 0));
    rshadow_reset();
}
static void not_created(void) { forth_throw(ERR_NOT_CREATED); }
static void do_abortq(const char *s, cell len) {
    vm.abort_msg = s;
    vm.abort_len = len;
    vm.abort_code = ERR_ABORTQ;
    forth_throw(ERR_ABORTQ);
}
static void do_typestr(const char *s, cell len) { forth_type(s, len); }

static inline fcell fetchf(const void *p) {
    fcell f;
    memcpy(&f, p, sizeof f);
    return f;
}
static inline void storef(void *p, fcell f) { memcpy(p, &f, sizeof f); }

#define FCELLS ((FLOATSZ + CELLSZ - 1) / CELLSZ)

void vm_run(cell *start_ip) {
    static const void *const disp[T_NTOKENS] = {
#define PRIM_LABEL(n) &&L_##n,
        PRIM_LIST(PRIM_LABEL)
#undef PRIM_LABEL
    };
    register cell *ip = start_ip;
    register cell *w;
    register cell tos;
    register cell *sp;
    cell *rp;
    fcell *fp;
    cell *lp;
    cell *const sp_hi = vm.sp0 + 1;   /* register-form empty stack */
    cell *const sp_lo = vm.splim + 1;
    cell *const rp_lo = vm.rplim;
    cell *const rp_base = vm.rp;           /* EXIT may not pop above this */
    const cell *const home = start_ip + 1; /* where the outermost word returns */
    const ucell code_lo = (ucell)vm.dict;  /* for checking return addresses */
    const ucell code_cells = (ucell)(vm.dict_end - vm.dict) / CELLSZ;
    /* An EXIT that pops the cell above this run's part of the return stack
     * must take the checked path, which refuses it. */
    rp_base[RSHADOW_OFF] = (cell)rs_trap_thread;
    cell t, u;
    fcell f;

#define SAVE()               \
    do {                     \
        vm.sp = sp - 1;      \
        vm.sp[0] = tos;      \
        vm.rp = rp;          \
        vm.fp = fp;          \
        vm.lp = lp;          \
    } while (0)
#define LOAD()               \
    do {                     \
        tos = vm.sp[0];      \
        sp = vm.sp + 1;      \
        rp = vm.rp;          \
        fp = vm.fp;          \
        lp = vm.lp;          \
    } while (0)
#define NEXT goto *disp[*(w = (cell *)*ip++)]
#define DISPATCH_W goto *disp[*w]
#define PUSH(x)          \
    do {                 \
        cell _v = (x);   \
        *--sp = tos;     \
        tos = _v;        \
    } while (0)
#define DROP1 (tos = *sp++)
#define CHECK()                                                                \
    do {                                                                       \
        if (__builtin_expect((sp > sp_hi) | (sp < sp_lo) | (rp < rp_lo) |      \
                                 (--vm.poll_count <= 0) | vm.break_flag,       \
                             0)) {                                             \
            SAVE();                                                            \
            vm_check_slow();                                                   \
            LOAD();                                                            \
        }                                                                      \
    } while (0)
#define CALLC(fn)  \
    do {           \
        SAVE();    \
        fn;        \
        LOAD();    \
    } while (0)
#define FNEED(n)                                                   \
    do {                                                           \
        if (fp + (n) > vm.fp0) CALLC(forth_throw(ERR_FSTACK_UNDER)); \
    } while (0)
#define FROOM(n)                                                  \
    do {                                                          \
        if (fp - (n) < vm.fplim) CALLC(forth_throw(ERR_FSTACK_OVER)); \
    } while (0)

    LOAD();
    NEXT;

    /* ---------------- code field actions ---------------- */
L_DOCOL:
    CHECK();
    *--rp = (cell)ip;
    rp[RSHADOW_OFF] = (cell)ip;
    ip = w + 1;
    NEXT;
L_DOCREATE:
    PUSH((cell)(w + 2));
    if (w[1]) {
        *--rp = (cell)ip;
        rp[RSHADOW_OFF] = (cell)ip;
        ip = (cell *)w[1];
    }
    NEXT;
L_DOCON:
L_DOVALUE:
    PUSH(w[1]);
    NEXT;
L_DODEFER:
    w = (cell *)w[1];
    if (__builtin_expect(!valid_xt((cell)w), 0)) CALLC(bad_xt());
    DISPATCH_W;
L_DO2CON:
L_DO2VALUE:
    PUSH(w[2]);
    PUSH(w[1]);
    NEXT;
L_DOFCON:
L_DOFVALUE:
    FROOM(1);
    *--fp = fetchf(w + 1);
    NEXT;
L_CFUNC:
    vm.cur_w = w;
    CALLC(cfunc_table[w[1]]());
    NEXT;
L_HALT:
    SAVE();
    return;
rstack_bad:
    CALLC(rstack_imbalance());

    /* ---------------- runtime words ---------------- */
L_EXIT:
    /* the usual case: the cell holds the return address that DOCOL put there */
    if (__builtin_expect(*rp != rp[RSHADOW_OFF], 0)) goto exit_checked;
    ip = (cell *)*rp++;
    NEXT;
exit_checked:
    /* changed by R> ... >R, or not a return address at all */
    if (__builtin_expect(rp >= rp_base, 0)) goto rstack_bad;
    ip = (cell *)*rp++;
    if (__builtin_expect(!ret_ok(ip, home, code_lo, code_cells), 0)) goto rstack_bad;
    NEXT;
L_LIT:
    PUSH(*ip++);
    NEXT;
L_2LIT:
    PUSH(ip[0]);
    PUSH(ip[1]);
    ip += 2;
    NEXT;
L_FLIT:
    FROOM(1);
    *--fp = fetchf(ip);
    ip += FCELLS;
    NEXT;
L_BRANCH:
    w = (cell *)*ip;
    if (w <= ip) CHECK();
    ip = w;
    NEXT;
L_ZBRANCH:
    t = tos;
    DROP1;
    if (t == 0) {
        w = (cell *)*ip;
        if (w <= ip) CHECK();
        ip = w;
    } else
        ip++;
    NEXT;
L_DO:
    t = sp[0]; /* limit */
    u = tos;   /* index */
    tos = sp[1];
    sp += 2;
do_enter:
    rp -= 3;
    rp[2] = *ip++;
    rp[1] = (cell)((ucell)t - (ucell)CELL_MIN);
    rp[0] = (cell)((ucell)u - (ucell)t + (ucell)CELL_MIN);
    if (rp < rp_lo) CHECK();
    NEXT;
L_QDO:
    t = sp[0];
    u = tos;
    tos = sp[1];
    sp += 2;
    if (t == u) {
        ip = (cell *)*ip;
        NEXT;
    }
    goto do_enter;
L_LOOP:
    if (__builtin_add_overflow(rp[0], (cell)1, &rp[0])) {
        rp += 3;
        ip++;
    } else {
        ip = (cell *)*ip;
        CHECK();
    }
    NEXT;
L_PLOOP:
    t = tos;
    DROP1;
    if (__builtin_add_overflow(rp[0], t, &rp[0])) {
        rp += 3;
        ip++;
    } else {
        ip = (cell *)*ip;
        CHECK();
    }
    NEXT;
L_LEAVE:
    if (__builtin_expect(rp + 3 > rp_base, 0)) goto rstack_bad;
    ip = (cell *)rp[2];
    rp += 3;
    if (__builtin_expect(!ret_ok(ip, home, code_lo, code_cells), 0)) goto rstack_bad;
    NEXT;
L_UNLOOP:
    rp += 3;
    NEXT;
L_I:
    PUSH(rp[0] + rp[1]);
    NEXT;
L_J:
    PUSH(rp[3] + rp[4]);
    NEXT;
L_K:
    PUSH(rp[6] + rp[7]);
    NEXT;
L_OF:
    if (sp[0] == tos) {
        tos = sp[1];
        sp += 2;
        ip++;
    } else {
        DROP1;
        ip = (cell *)*ip;
    }
    NEXT;
L_SLIT:
    t = *ip++;
    PUSH((cell)ip);
    PUSH(t);
    ip = (cell *)ALIGN_UP((ucell)ip + (ucell)t, CELLSZ);
    NEXT;
L_CLIT:
    PUSH((cell)ip);
    ip = (cell *)ALIGN_UP((ucell)ip + 1 + *(uint8_t *)ip, CELLSZ);
    NEXT;
L_DOTQ:
    t = *ip++;
    CALLC(do_typestr((const char *)ip, t));
    ip = (cell *)ALIGN_UP((ucell)ip + (ucell)t, CELLSZ);
    NEXT;
L_ABORTQ:
    t = *ip++;
    u = tos;
    DROP1;
    if (u) CALLC(do_abortq((const char *)ip, t));
    ip = (cell *)ALIGN_UP((ucell)ip + (ucell)t, CELLSZ);
    NEXT;
L_DOES:
    w = (cell *)vm.latest_xt;
    if (!w || *w != T_DOCREATE) CALLC(not_created());
    w[1] = (cell)ip;
    if (__builtin_expect(*rp != rp[RSHADOW_OFF], 0)) goto exit_checked;
    ip = (cell *)*rp++;
    NEXT;
L_LENTER:
    /* inline: total, nargs */
    t = ip[0];
    u = ip[1];
    ip += 2;
    lp -= t;
    if (lp < vm.lplim) {
        lp += t;
        CALLC(forth_throw(ERR_RSTACK_OVER));
    }
    {
        cell k;
        for (k = u - 1; k >= 0; k--) {
            lp[k] = tos;
            DROP1;
        }
        for (k = u; k < t; k++) lp[k] = 0;
    }
    NEXT;
L_LEXIT:
    lp += *ip++;
    NEXT;
L_LFETCH:
    PUSH(lp[*ip++]);
    NEXT;
L_LSTORE:
    lp[*ip++] = tos;
    DROP1;
    NEXT;
L_LPSTORE:
    lp[*ip++] += tos;
    DROP1;
    NEXT;
L_EXECUTE:
    w = (cell *)tos;
    DROP1;
    if (__builtin_expect(!valid_xt((cell)w), 0)) CALLC(bad_xt());
    DISPATCH_W;
L_PERFORM:
    w = *(cell **)tos;
    DROP1;
    if (__builtin_expect(!valid_xt((cell)w), 0)) CALLC(bad_xt());
    DISPATCH_W;

    /* ---------------- stack ---------------- */
L_DUP:
    *--sp = tos;
    NEXT;
L_DROP:
    DROP1;
    NEXT;
L_SWAP:
    t = sp[0];
    sp[0] = tos;
    tos = t;
    NEXT;
L_OVER:
    *--sp = tos;
    tos = sp[1];
    NEXT;
L_ROT:
    t = sp[1];
    sp[1] = sp[0];
    sp[0] = tos;
    tos = t;
    NEXT;
L_MROT:
    t = sp[1];
    sp[1] = tos;
    tos = sp[0];
    sp[0] = t;
    NEXT;
L_NIP:
    sp++;
    NEXT;
L_TUCK:
    t = sp[0];
    *--sp = t;
    sp[1] = tos;
    NEXT;
L_QDUP:
    if (tos) *--sp = tos;
    NEXT;
L_2DUP:
    t = sp[0];
    sp -= 2;
    sp[1] = tos;
    sp[0] = t;
    NEXT;
L_2DROP:
    tos = sp[1];
    sp += 2;
    NEXT;
L_2SWAP:
    t = sp[0];
    sp[0] = sp[2];
    sp[2] = t;
    t = tos;
    tos = sp[1];
    sp[1] = t;
    NEXT;
L_2OVER:
    sp -= 2;
    sp[1] = tos;
    sp[0] = sp[4];
    tos = sp[3];
    NEXT;
L_PICK:
    if ((ucell)tos >= (ucell)(sp_hi - sp - 1)) CALLC(forth_throw(ERR_STACK_UNDER));
    tos = sp[tos];
    NEXT;
L_DEPTH:
    PUSH(sp_hi - sp);
    NEXT;
L_TOR:
    *--rp = tos;
    DROP1;
    NEXT;
L_RFROM:
    PUSH(*rp++);
    NEXT;
L_RFETCH:
    PUSH(*rp);
    NEXT;
L_2TOR:
    rp -= 2;
    rp[0] = tos;
    rp[1] = sp[0];
    tos = sp[1];
    sp += 2;
    NEXT;
L_2RFROM:
    PUSH(rp[1]);
    PUSH(rp[0]);
    rp += 2;
    NEXT;
L_2RFETCH:
    PUSH(rp[1]);
    PUSH(rp[0]);
    NEXT;
L_RDROP:
    rp++;
    NEXT;
L_SPFETCH:
    *--sp = tos;
    tos = (cell)sp;
    NEXT;
L_SPSTORE:
    sp = (cell *)tos + 1;
    tos = ((cell *)tos)[0];
    NEXT;
L_RPFETCH:
    PUSH((cell)rp);
    NEXT;
L_RPSTORE:
    rp = (cell *)tos;
    DROP1;
    NEXT;

    /* ---------------- arithmetic ---------------- */
L_PLUS:
    tos = (cell)((ucell)tos + (ucell)*sp++);
    NEXT;
L_MINUS:
    tos = (cell)((ucell)*sp++ - (ucell)tos);
    NEXT;
L_STAR:
    tos = (cell)((ucell)tos * (ucell)*sp++);
    NEXT;
L_SLASH:
    if (tos == 0) CALLC(forth_throw(ERR_DIV0));
    if (tos == -1)
        tos = (cell)(0 - (ucell)*sp++);
    else
        tos = *sp++ / tos;
    NEXT;
L_MOD:
    if (tos == 0) CALLC(forth_throw(ERR_DIV0));
    if (tos == -1) {
        tos = 0;
        sp++;
    } else
        tos = *sp++ % tos;
    NEXT;
L_SLASHMOD:
    if (tos == 0) CALLC(forth_throw(ERR_DIV0));
    t = sp[0];
    if (tos == -1) {
        sp[0] = 0;
        tos = (cell)(0 - (ucell)t);
    } else {
        sp[0] = t % tos;
        tos = t / tos;
    }
    NEXT;
L_STARSLASH: {
    dcell p = (dcell)sp[1] * (dcell)sp[0];
    if (tos == 0) CALLC(forth_throw(ERR_DIV0));
    tos = (cell)(p / tos);
    sp += 2;
    NEXT;
}
L_STARSLASHMOD: {
    dcell p = (dcell)sp[1] * (dcell)sp[0];
    if (tos == 0) CALLC(forth_throw(ERR_DIV0));
    sp[1] = (cell)(p % tos);
    tos = (cell)(p / tos);
    sp += 1;
    NEXT;
}
L_ONEPLUS:
    tos = (cell)((ucell)tos + 1);
    NEXT;
L_ONEMINUS:
    tos = (cell)((ucell)tos - 1);
    NEXT;
L_TWOSTAR:
    tos = (cell)((ucell)tos << 1);
    NEXT;
L_TWOSLASH:
    tos >>= 1;
    NEXT;
L_NEGATE:
    tos = (cell)(0 - (ucell)tos);
    NEXT;
L_ABS:
    if (tos < 0) tos = (cell)(0 - (ucell)tos);
    NEXT;
L_MIN:
    t = *sp++;
    if (t < tos) tos = t;
    NEXT;
L_MAX:
    t = *sp++;
    if (t > tos) tos = t;
    NEXT;
L_AND:
    tos &= *sp++;
    NEXT;
L_OR:
    tos |= *sp++;
    NEXT;
L_XOR:
    tos ^= *sp++;
    NEXT;
L_INVERT:
    tos = ~tos;
    NEXT;
L_LSHIFT:
    t = *sp++;
    tos = ((ucell)tos >= CELL_BITS) ? 0 : (cell)((ucell)t << tos);
    NEXT;
L_RSHIFT:
    t = *sp++;
    tos = ((ucell)tos >= CELL_BITS) ? 0 : (cell)((ucell)t >> tos);
    NEXT;
L_ARSHIFT:
    t = *sp++;
    tos = ((ucell)tos >= CELL_BITS) ? (t < 0 ? -1 : 0) : (t >> tos);
    NEXT;
L_CELLPLUS:
    tos += CELLSZ;
    NEXT;
L_CELLS:
    tos = (cell)((ucell)tos * CELLSZ);
    NEXT;
L_CHARPLUS:
    tos++;
    NEXT;
L_EQ:
    tos = FLAG(*sp++ == tos);
    NEXT;
L_NE:
    tos = FLAG(*sp++ != tos);
    NEXT;
L_LT:
    tos = FLAG(*sp++ < tos);
    NEXT;
L_GT:
    tos = FLAG(*sp++ > tos);
    NEXT;
L_ULT:
    tos = FLAG((ucell)*sp++ < (ucell)tos);
    NEXT;
L_UGT:
    tos = FLAG((ucell)*sp++ > (ucell)tos);
    NEXT;
L_LE:
    tos = FLAG(*sp++ <= tos);
    NEXT;
L_GE:
    tos = FLAG(*sp++ >= tos);
    NEXT;
L_ZEQ:
    tos = FLAG(tos == 0);
    NEXT;
L_ZNE:
    tos = FLAG(tos != 0);
    NEXT;
L_ZLT:
    tos = FLAG(tos < 0);
    NEXT;
L_ZGT:
    tos = FLAG(tos > 0);
    NEXT;
L_WITHIN:
    t = sp[0]; /* low */
    tos = FLAG((ucell)sp[1] - (ucell)t < (ucell)tos - (ucell)t);
    sp += 2;
    NEXT;
L_UMSTAR: {
    udcell p = (udcell)(ucell)sp[0] * (udcell)(ucell)tos;
    sp[0] = (cell)(ucell)p;
    tos = (cell)(ucell)(p >> CELL_BITS);
    NEXT;
}
L_MSTAR: {
    dcell p = (dcell)sp[0] * (dcell)tos;
    sp[0] = (cell)(ucell)p;
    tos = (cell)(p >> CELL_BITS);
    NEXT;
}
L_UMSLASHMOD: {
    udcell n = ((udcell)(ucell)sp[0] << CELL_BITS) | (ucell)sp[1];
    ucell d = (ucell)tos;
    if (d == 0) CALLC(forth_throw(ERR_DIV0));
    sp++;
    sp[0] = (cell)(ucell)(n % d);
    tos = (cell)(ucell)(n / d);
    NEXT;
}
L_SMSLASHREM: {
    dcell n = (dcell)(((udcell)(ucell)sp[0] << CELL_BITS) | (ucell)sp[1]);
    dcell d = tos, q, r;
    if (d == 0) CALLC(forth_throw(ERR_DIV0));
    if (d == -1) {
        q = (dcell)(0 - (udcell)n);
        r = 0;
    } else {
        q = n / d;
        r = n % d;
    }
    sp++;
    sp[0] = (cell)r;
    tos = (cell)q;
    NEXT;
}
L_FMSLASHMOD: {
    dcell n = (dcell)(((udcell)(ucell)sp[0] << CELL_BITS) | (ucell)sp[1]);
    dcell d = tos, q, r;
    if (d == 0) CALLC(forth_throw(ERR_DIV0));
    if (d == -1) {
        q = (dcell)(0 - (udcell)n);
        r = 0;
    } else {
        q = n / d;
        r = n % d;
        if (r != 0 && ((r < 0) != (d < 0))) {
            q -= 1;
            r += d;
        }
    }
    sp++;
    sp[0] = (cell)r;
    tos = (cell)q;
    NEXT;
}
L_STOD:
    *--sp = tos;
    tos = tos < 0 ? -1 : 0;
    NEXT;

#define DGET(hi, lo) ((dcell)(((udcell)(ucell)(hi) << CELL_BITS) | (ucell)(lo)))
#define DPUT_TOP(d)                        \
    do {                                   \
        dcell _d = (d);                    \
        sp[0] = (cell)(ucell)_d;           \
        tos = (cell)(_d >> CELL_BITS);     \
    } while (0)
L_DPLUS: {
    dcell a = DGET(sp[1], sp[2]), b = DGET(tos, sp[0]);
    sp += 2;
    DPUT_TOP((dcell)((udcell)a + (udcell)b));
    NEXT;
}
L_DMINUS: {
    dcell a = DGET(sp[1], sp[2]), b = DGET(tos, sp[0]);
    sp += 2;
    DPUT_TOP((dcell)((udcell)a - (udcell)b));
    NEXT;
}
L_DNEGATE:
    DPUT_TOP((dcell)(0 - (udcell)DGET(tos, sp[0])));
    NEXT;
L_DABS: {
    dcell a = DGET(tos, sp[0]);
    if (a < 0) a = (dcell)(0 - (udcell)a);
    DPUT_TOP(a);
    NEXT;
}
L_DZEQ:
    tos = FLAG((tos | sp[0]) == 0);
    sp++;
    NEXT;
L_DZLT:
    tos = FLAG(tos < 0);
    sp++;
    NEXT;
L_DEQ:
    tos = FLAG(tos == sp[1] && sp[0] == sp[2]);
    sp += 3;
    NEXT;
L_DLT:
    tos = FLAG(DGET(sp[1], sp[2]) < DGET(tos, sp[0]));
    sp += 3;
    NEXT;
L_DULT:
    tos = FLAG((udcell)DGET(sp[1], sp[2]) < (udcell)DGET(tos, sp[0]));
    sp += 3;
    NEXT;
L_D2STAR:
    DPUT_TOP((dcell)((udcell)DGET(tos, sp[0]) << 1));
    NEXT;
L_D2SLASH:
    DPUT_TOP(DGET(tos, sp[0]) >> 1);
    NEXT;
L_MPLUS: {
    dcell a = DGET(sp[0], sp[1]);
    a = (dcell)((udcell)a + (udcell)(dcell)tos);
    sp++;
    DPUT_TOP(a);
    NEXT;
}
L_DTOS:
    DROP1;
    NEXT;

    /* ---------------- memory ---------------- */
L_FETCH:
    tos = *(cell *)tos;
    NEXT;
L_STORE:
    *(cell *)tos = sp[0];
    tos = sp[1];
    sp += 2;
    NEXT;
L_CFETCH:
    tos = *(uint8_t *)tos;
    NEXT;
L_CSTORE:
    *(uint8_t *)tos = (uint8_t)sp[0];
    tos = sp[1];
    sp += 2;
    NEXT;
L_WFETCH:
    tos = *(uint16_t *)tos;
    NEXT;
L_WSTORE:
    *(uint16_t *)tos = (uint16_t)sp[0];
    tos = sp[1];
    sp += 2;
    NEXT;
L_LFETCH32:
    tos = (cell) * (uint32_t *)tos;
    NEXT;
L_LSTORE32:
    *(uint32_t *)tos = (uint32_t)sp[0];
    tos = sp[1];
    sp += 2;
    NEXT;
L_PSTORE:
    *(cell *)tos += sp[0];
    tos = sp[1];
    sp += 2;
    NEXT;
L_2FETCH:
    *--sp = ((cell *)tos)[1];
    tos = ((cell *)tos)[0];
    NEXT;
L_2STORE:
    ((cell *)tos)[0] = sp[0];
    ((cell *)tos)[1] = sp[1];
    tos = sp[2];
    sp += 3;
    NEXT;
L_ALIGNED:
    tos = (cell)ALIGN_UP(tos, CELLSZ);
    NEXT;
L_CMOVE: {
    uint8_t *src = (uint8_t *)sp[1], *dst = (uint8_t *)sp[0];
    cell n = tos;
    while (n-- > 0) *dst++ = *src++;
    tos = sp[2];
    sp += 3;
    NEXT;
}
L_CMOVEUP: {
    uint8_t *src = (uint8_t *)sp[1], *dst = (uint8_t *)sp[0];
    cell n = tos;
    while (n-- > 0) dst[n] = src[n];
    tos = sp[2];
    sp += 3;
    NEXT;
}
L_MOVE:
    if (tos > 0) memmove((void *)sp[0], (void *)sp[1], (size_t)tos);
    tos = sp[2];
    sp += 3;
    NEXT;
L_FILL:
    if (sp[0] > 0) memset((void *)sp[1], (int)tos, (size_t)sp[0]);
    tos = sp[2];
    sp += 3;
    NEXT;
L_COUNT:
    *--sp = tos + 1;
    tos = *(uint8_t *)tos;
    NEXT;
L_TRUE:
L_MONE:
    PUSH(-1);
    NEXT;
L_FALSE:
L_ZERO:
    PUSH(0);
    NEXT;
L_ONE:
    PUSH(1);
    NEXT;
L_TWO:
    PUSH(2);
    NEXT;
L_BL:
    PUSH(' ');
    NEXT;
L_CELL:
    PUSH(CELLSZ);
    NEXT;

    /* ---------------- floating point ---------------- */
L_FPLUS:
    FNEED(2);
    fp[1] = fp[1] + fp[0];
    fp++;
    NEXT;
L_FMINUS:
    FNEED(2);
    fp[1] = fp[1] - fp[0];
    fp++;
    NEXT;
L_FSTAR:
    FNEED(2);
    fp[1] = fp[1] * fp[0];
    fp++;
    NEXT;
L_FSLASH:
    FNEED(2);
    fp[1] = fp[1] / fp[0];
    fp++;
    NEXT;
L_FNEGATE:
    FNEED(1);
    fp[0] = -fp[0];
    NEXT;
L_FABS:
    FNEED(1);
    fp[0] = fabs(fp[0]);
    NEXT;
L_FDUP:
    FNEED(1);
    FROOM(1);
    fp--;
    fp[0] = fp[1];
    NEXT;
L_FDROP:
    FNEED(1);
    fp++;
    NEXT;
L_FSWAP:
    FNEED(2);
    f = fp[0];
    fp[0] = fp[1];
    fp[1] = f;
    NEXT;
L_FOVER:
    FNEED(2);
    FROOM(1);
    fp--;
    fp[0] = fp[2];
    NEXT;
L_FROT:
    FNEED(3);
    f = fp[2];
    fp[2] = fp[1];
    fp[1] = fp[0];
    fp[0] = f;
    NEXT;
L_FFETCH:
    FROOM(1);
    *--fp = fetchf((void *)tos);
    DROP1;
    NEXT;
L_FSTORE:
    FNEED(1);
    storef((void *)tos, *fp++);
    DROP1;
    NEXT;
L_SFFETCH: {
    float sf;
    FROOM(1);
    memcpy(&sf, (void *)tos, sizeof sf);
    *--fp = sf;
    DROP1;
    NEXT;
}
L_SFSTORE: {
    float sf;
    FNEED(1);
    sf = (float)*fp++;
    memcpy((void *)tos, &sf, sizeof sf);
    DROP1;
    NEXT;
}
L_FZEQ:
    FNEED(1);
    PUSH(FLAG(*fp++ == 0.0));
    NEXT;
L_FZLT:
    FNEED(1);
    PUSH(FLAG(*fp++ < 0.0));
    NEXT;
L_FZGT:
    FNEED(1);
    PUSH(FLAG(*fp++ > 0.0));
    NEXT;
L_FLT:
    FNEED(2);
    PUSH(FLAG(fp[1] < fp[0]));
    fp += 2;
    NEXT;
L_FGT:
    FNEED(2);
    PUSH(FLAG(fp[1] > fp[0]));
    fp += 2;
    NEXT;
L_FEQ:
    FNEED(2);
    PUSH(FLAG(fp[1] == fp[0]));
    fp += 2;
    NEXT;
L_FNE:
    FNEED(2);
    PUSH(FLAG(fp[1] != fp[0]));
    fp += 2;
    NEXT;
L_STOF:
    FROOM(1);
    *--fp = (fcell)tos;
    DROP1;
    NEXT;
L_FTOS:
    FNEED(1);
    PUSH((cell)*fp++);
    NEXT;
L_DTOF:
    FROOM(1);
    *--fp = (fcell)DGET(tos, sp[0]);
    tos = sp[1];
    sp += 2;
    NEXT;
L_FTOD: {
    dcell d;
    FNEED(1);
    d = (dcell)*fp++;
    sp -= 2;
    sp[1] = tos;
    DPUT_TOP(d);
    NEXT;
}
L_FMIN:
    FNEED(2);
    fp[1] = (fp[0] < fp[1]) ? fp[0] : fp[1];
    fp++;
    NEXT;
L_FMAX:
    FNEED(2);
    fp[1] = (fp[0] > fp[1]) ? fp[0] : fp[1];
    fp++;
    NEXT;
L_FSQRT:
    FNEED(1);
    fp[0] = sqrt(fp[0]);
    NEXT;
L_FFLOOR:
    FNEED(1);
    fp[0] = floor(fp[0]);
    NEXT;
L_FROUND:
    FNEED(1);
    fp[0] = rint(fp[0]);
    NEXT;
L_FTRUNC:
    FNEED(1);
    fp[0] = trunc(fp[0]);
    NEXT;
L_FDEPTH:
    PUSH(vm.fp0 - fp);
    NEXT;
L_FLOATPLUS:
    tos += FLOATSZ;
    NEXT;
L_FLOATS:
    tos = (cell)((ucell)tos * FLOATSZ);
    NEXT;
L_FPICK:
    if ((ucell)tos >= (ucell)(vm.fp0 - fp)) CALLC(forth_throw(ERR_FSTACK_UNDER));
    FROOM(1);
    f = fp[tos];
    *--fp = f;
    DROP1;
    NEXT;
}

void forth_execute(cell xt) {
    cell thread[2];
    if (!valid_xt(xt)) forth_throw(ERR_BAD_ADDR);
    if ((uint8_t *)__builtin_frame_address(0) < vm.cstack_limit) forth_throw(ERR_RSTACK_OVER);
    thread[0] = xt;
    thread[1] = prim_xt[T_HALT];
    vm_run(thread);
}
