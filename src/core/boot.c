/*
 * CalcForth system initialisation: stacks, dictionary, primitive and
 * C-word registration, and compilation of the embedded Forth source.
 *
 * SPDX-License-Identifier: MIT
 */
#include <stdio.h>
#include "forth.h"
#include "hal.h"

static cell dstack[DSTACK_CELLS + 2 * STACK_GUARD];
static cell rstack[2 * (RSTACK_CELLS + 2 * STACK_GUARD)]; /* second half: shadow */
static fcell fstack[FSTACK_CELLS + 2 * STACK_GUARD];
static cell lstack[LSTACK_CELLS + 2 * STACK_GUARD];
static cell dict_mem[FORTH_DICT_SIZE / sizeof(cell)];
static uint8_t heap_mem[FORTH_HEAP_SIZE] __attribute__((aligned(8)));

extern cell boot_fence;
extern const cword_t editor_words[];
extern const cword_t sound_words[];
extern const cword_t image_words[];
extern const cword_t video_words[];
extern const cword_t option_words[];
extern const cword_t hw_words[];
extern const cword_t pio_words[];
#ifdef CALCFORTH_NET
extern const cword_t net_words[], ssh_words[];
#if CALCFORTH_BT
extern const cword_t bt_words[];
#define NET_WORDS net_words, ssh_words, bt_words,
#else
#define NET_WORDS net_words, ssh_words,
#endif
#else
#define NET_WORDS
#endif
extern const cword_t internal_core_words[], internal_compile_words[], internal_tools_words[],
    internal_facility_words[];
void core_words_init(void);
void compile_words_init(void);
extern const char embedded_core_fs[];
extern const size_t embedded_core_fs_len;
void include_memory(const char *name, const char *text, size_t len);

#define IC (F_COMPILE_ONLY)

static const struct {
    int tok;
    const char *name;
    bool internal;
    uint8_t flags;
} prims[] = {
    {T_HALT, "(halt)", 1, 0},
    {T_EXIT, "(exit)", 1, 0},
    {T_LIT, "(lit)", 1, 0},
    {T_2LIT, "(2lit)", 1, 0},
    {T_FLIT, "(flit)", 1, 0},
    {T_BRANCH, "(branch)", 1, 0},
    {T_ZBRANCH, "(0branch)", 1, 0},
    {T_DO, "(do)", 1, 0},
    {T_QDO, "(?do)", 1, 0},
    {T_LOOP, "(loop)", 1, 0},
    {T_PLOOP, "(+loop)", 1, 0},
    {T_OF, "(of)", 1, 0},
    {T_SLIT, "(s\")", 1, 0},
    {T_CLIT, "(c\")", 1, 0},
    {T_DOTQ, "(.\")", 1, 0},
    {T_ABORTQ, "(abort\")", 1, 0},
    {T_DOES, "(does>)", 1, 0},
    {T_LENTER, "(local-enter)", 1, 0},
    {T_LEXIT, "(local-exit)", 1, 0},
    {T_LFETCH, "(local@)", 1, 0},
    {T_LSTORE, "(local!)", 1, 0},
    {T_LPSTORE, "(local+!)", 1, 0},
    {T_LEAVE, "LEAVE", 0, IC},
    {T_UNLOOP, "UNLOOP", 0, IC},
    {T_I, "I", 0, IC},
    {T_J, "J", 0, IC},
    {T_K, "K", 0, IC},
    {T_EXECUTE, "EXECUTE", 0, 0},
    {T_PERFORM, "PERFORM", 0, 0},
    {T_DUP, "DUP", 0, 0},
    {T_DROP, "DROP", 0, 0},
    {T_SWAP, "SWAP", 0, 0},
    {T_OVER, "OVER", 0, 0},
    {T_ROT, "ROT", 0, 0},
    {T_MROT, "-ROT", 0, 0},
    {T_NIP, "NIP", 0, 0},
    {T_TUCK, "TUCK", 0, 0},
    {T_QDUP, "?DUP", 0, 0},
    {T_2DUP, "2DUP", 0, 0},
    {T_2DROP, "2DROP", 0, 0},
    {T_2SWAP, "2SWAP", 0, 0},
    {T_2OVER, "2OVER", 0, 0},
    {T_PICK, "PICK", 0, 0},
    {T_DEPTH, "DEPTH", 0, 0},
    {T_TOR, ">R", 0, IC},
    {T_RFROM, "R>", 0, IC},
    {T_RFETCH, "R@", 0, IC},
    {T_2TOR, "2>R", 0, IC},
    {T_2RFROM, "2R>", 0, IC},
    {T_2RFETCH, "2R@", 0, IC},
    {T_RDROP, "RDROP", 0, IC},
    {T_SPFETCH, "SP@", 0, 0},
    {T_SPSTORE, "SP!", 0, 0},
    {T_RPFETCH, "RP@", 0, 0},
    {T_RPSTORE, "RP!", 0, 0},
    {T_PLUS, "+", 0, 0},
    {T_MINUS, "-", 0, 0},
    {T_STAR, "*", 0, 0},
    {T_SLASH, "/", 0, 0},
    {T_MOD, "MOD", 0, 0},
    {T_SLASHMOD, "/MOD", 0, 0},
    {T_STARSLASH, "*/", 0, 0},
    {T_STARSLASHMOD, "*/MOD", 0, 0},
    {T_ONEPLUS, "1+", 0, 0},
    {T_ONEMINUS, "1-", 0, 0},
    {T_TWOSTAR, "2*", 0, 0},
    {T_TWOSLASH, "2/", 0, 0},
    {T_NEGATE, "NEGATE", 0, 0},
    {T_ABS, "ABS", 0, 0},
    {T_MIN, "MIN", 0, 0},
    {T_MAX, "MAX", 0, 0},
    {T_AND, "AND", 0, 0},
    {T_OR, "OR", 0, 0},
    {T_XOR, "XOR", 0, 0},
    {T_INVERT, "INVERT", 0, 0},
    {T_LSHIFT, "LSHIFT", 0, 0},
    {T_RSHIFT, "RSHIFT", 0, 0},
    {T_ARSHIFT, "ARSHIFT", 0, 0},
    {T_CELLPLUS, "CELL+", 0, 0},
    {T_CELLS, "CELLS", 0, 0},
    {T_CHARPLUS, "CHAR+", 0, 0},
    {T_EQ, "=", 0, 0},
    {T_NE, "<>", 0, 0},
    {T_LT, "<", 0, 0},
    {T_GT, ">", 0, 0},
    {T_ULT, "U<", 0, 0},
    {T_UGT, "U>", 0, 0},
    {T_LE, "<=", 0, 0},
    {T_GE, ">=", 0, 0},
    {T_ZEQ, "0=", 0, 0},
    {T_ZNE, "0<>", 0, 0},
    {T_ZLT, "0<", 0, 0},
    {T_ZGT, "0>", 0, 0},
    {T_WITHIN, "WITHIN", 0, 0},
    {T_UMSTAR, "UM*", 0, 0},
    {T_MSTAR, "M*", 0, 0},
    {T_UMSLASHMOD, "UM/MOD", 0, 0},
    {T_SMSLASHREM, "SM/REM", 0, 0},
    {T_FMSLASHMOD, "FM/MOD", 0, 0},
    {T_STOD, "S>D", 0, 0},
    {T_DPLUS, "D+", 0, 0},
    {T_DMINUS, "D-", 0, 0},
    {T_DNEGATE, "DNEGATE", 0, 0},
    {T_DABS, "DABS", 0, 0},
    {T_DZEQ, "D0=", 0, 0},
    {T_DZLT, "D0<", 0, 0},
    {T_DEQ, "D=", 0, 0},
    {T_DLT, "D<", 0, 0},
    {T_DULT, "DU<", 0, 0},
    {T_D2STAR, "D2*", 0, 0},
    {T_D2SLASH, "D2/", 0, 0},
    {T_MPLUS, "M+", 0, 0},
    {T_DTOS, "D>S", 0, 0},
    {T_FETCH, "@", 0, 0},
    {T_STORE, "!", 0, 0},
    {T_CFETCH, "C@", 0, 0},
    {T_CSTORE, "C!", 0, 0},
    {T_WFETCH, "W@", 0, 0},
    {T_WSTORE, "W!", 0, 0},
    {T_LFETCH32, "L@", 0, 0},
    {T_LSTORE32, "L!", 0, 0},
    {T_PSTORE, "+!", 0, 0},
    {T_2FETCH, "2@", 0, 0},
    {T_2STORE, "2!", 0, 0},
    {T_ALIGNED, "ALIGNED", 0, 0},
    {T_CMOVE, "CMOVE", 0, 0},
    {T_CMOVEUP, "CMOVE>", 0, 0},
    {T_MOVE, "MOVE", 0, 0},
    {T_FILL, "FILL", 0, 0},
    {T_COUNT, "COUNT", 0, 0},
    {T_TRUE, "TRUE", 0, 0},
    {T_FALSE, "FALSE", 0, 0},
    {T_ZERO, "0", 0, 0},
    {T_ONE, "1", 0, 0},
    {T_TWO, "(two)", 1, 0},
    {T_MONE, "-1", 0, 0},
    {T_BL, "BL", 0, 0},
    {T_CELL, "CELL", 0, 0},
    {T_FPLUS, "F+", 0, 0},
    {T_FMINUS, "F-", 0, 0},
    {T_FSTAR, "F*", 0, 0},
    {T_FSLASH, "F/", 0, 0},
    {T_FNEGATE, "FNEGATE", 0, 0},
    {T_FABS, "FABS", 0, 0},
    {T_FDUP, "FDUP", 0, 0},
    {T_FDROP, "FDROP", 0, 0},
    {T_FSWAP, "FSWAP", 0, 0},
    {T_FOVER, "FOVER", 0, 0},
    {T_FROT, "FROT", 0, 0},
    {T_FFETCH, "F@", 0, 0},
    {T_FSTORE, "F!", 0, 0},
    {T_FZEQ, "F0=", 0, 0},
    {T_FZLT, "F0<", 0, 0},
    {T_FZGT, "F0>", 0, 0},
    {T_FLT, "F<", 0, 0},
    {T_FGT, "F>", 0, 0},
    {T_FEQ, "F=", 0, 0},
    {T_FNE, "F<>", 0, 0},
    {T_STOF, "S>F", 0, 0},
    {T_FTOS, "F>S", 0, 0},
    {T_DTOF, "D>F", 0, 0},
    {T_FTOD, "F>D", 0, 0},
    {T_FMIN, "FMIN", 0, 0},
    {T_FMAX, "FMAX", 0, 0},
    {T_FSQRT, "FSQRT", 0, 0},
    {T_FFLOOR, "FLOOR", 0, 0},
    {T_FROUND, "FROUND", 0, 0},
    {T_FTRUNC, "FTRUNC", 0, 0},
    {T_FDEPTH, "FDEPTH", 0, 0},
    {T_FLOATPLUS, "FLOAT+", 0, 0},
    {T_FLOATS, "FLOATS", 0, 0},
    {T_SFFETCH, "SF@", 0, 0},
    {T_SFSTORE, "SF!", 0, 0},
    {T_FPICK, "FPICK", 0, 0},
};

static void register_prims(void) {
    for (size_t i = 0; i < sizeof prims / sizeof prims[0]; i++) {
        vm.current = prims[i].internal ? vm.internals_wl : vm.forth_wl;
        cell nt = make_prim(prims[i].name, prims[i].tok, prims[i].flags);
        prim_xt[prims[i].tok] = nt_to_xt(nt);
    }
    vm.current = vm.forth_wl;
}

const cword_t *const word_tables[] = {core_words, compile_words, tools_words, string_words, float_words,
                                       file_words, memory_words, facility_words, sys_words, editor_words, sound_words, image_words, video_words, option_words, hw_words, pio_words, link_words,
                                       NET_WORDS platform_words,
                                       NULL};

void forth_init(void) {
    memset(&vm, 0, sizeof vm);
    vm.sp0 = dstack + DSTACK_CELLS + STACK_GUARD;
    vm.splim = dstack + STACK_GUARD;
    vm.sp = vm.sp0;
    vm.rp0 = rstack + RSTACK_CELLS + STACK_GUARD;
    vm.rplim = rstack + STACK_GUARD;
    vm.rp = vm.rp0;
    vm.fp0 = fstack + FSTACK_CELLS + STACK_GUARD;
    vm.fplim = fstack + STACK_GUARD;
    vm.fp = vm.fp0;
    vm.lp0 = lstack + LSTACK_CELLS + STACK_GUARD;
    vm.lplim = lstack + STACK_GUARD;
    vm.lp = vm.lp0;
    vm.poll_count = 1;
    heap_init(heap_mem, sizeof heap_mem);
    dict_init((uint8_t *)dict_mem, sizeof dict_mem);
    interp_init();
    block_init();

    register_prims();
    vm.current = vm.internals_wl;
    register_cwords(internal_core_words);
    register_cwords(internal_compile_words);
    register_cwords(internal_tools_words);
    register_cwords(internal_facility_words);
    rshadow_init();
    vm.current = vm.forth_wl;
    for (int i = 0; word_tables[i]; i++) register_cwords(word_tables[i]);
    core_words_init();
    compile_words_init();
    vm.latest_xt = 0;
}

/* Compile the embedded Forth part of the system.  Returns false (and
 * prints the error) if it fails. */
bool forth_load_core(void) {
    catch_frame_t f;
    memset(&f, 0, sizeof f);
    f.prev = vm.catch_top;
    vm.catch_top = &f;
    volatile bool ok = true;
    if (setjmp(f.jb) == 0) {
        include_memory("core.fs", embedded_core_fs, embedded_core_fs_len);
    } else {
        print_error(vm.throw_code);
        unwind_input(0);
        vm.sp = vm.sp0;
        vm.state = 0;
        ok = false;
    }
    vm.catch_top = f.prev;
    boot_fence = here();
    return ok;
}

/* Run a Forth string, catching any exception.  Returns the throw code. */
cell forth_eval_protected(const char *s) {
    catch_frame_t f;
    memset(&f, 0, sizeof f);
    f.prev = vm.catch_top;
    f.sp = vm.sp;
    f.rp = vm.rp;
    f.fp = vm.fp;
    f.lp = vm.lp;
    f.isp = vm.isp;
    vm.catch_top = &f;
    volatile cell code = 0;
    if (setjmp(f.jb) == 0) {
        evaluate_cstr(s);
    } else {
        code = vm.throw_code;
        print_error(code);
        if (vm.state) abort_definition();
        unwind_input(f.isp);
        vm.sp = f.sp;
        vm.rp = f.rp;
        vm.fp = f.fp;
        vm.lp = f.lp;
        vm.state = 0;
    }
    vm.catch_top = f.prev;
    return code;
}
