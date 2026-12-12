/*
 * CalcForth - a Forth-2012 system for the ClockworkPi PicoCalc
 * Core definitions shared by the portable Forth kernel.
 *
 * SPDX-License-Identifier: MIT
 */
#ifndef FORTH_H
#define FORTH_H

#include <stdint.h>
#include <stddef.h>
#include <stdbool.h>
#include <setjmp.h>
#include <string.h>

#define CALCFORTH_VERSION "1.3.0"

/* ------------------------------------------------------------------ */
/* Cell types                                                          */
/* ------------------------------------------------------------------ */
typedef intptr_t cell;
typedef uintptr_t ucell;
#if UINTPTR_MAX == 0xFFFFFFFFu
typedef int64_t dcell;
typedef uint64_t udcell;
#define CELL_BITS 32
#else
typedef __int128 dcell;
typedef unsigned __int128 udcell;
#define CELL_BITS 64
#endif
typedef double fcell;

#define CELLSZ ((cell)sizeof(cell))
#define FLOATSZ ((cell)sizeof(fcell))
#define CELL_MIN ((cell)((ucell)1 << (CELL_BITS - 1)))
/* make check-asan: the decoders' buffers come from malloc, not the Forth
 * heap, so the address sanitizer sees each one's ends */
#ifdef CALCFORTH_SANITIZE
#define SANITIZE_HEAP 1
#else
#define SANITIZE_HEAP 0
#endif
#define CELL_MAX ((cell)(((ucell)1 << (CELL_BITS - 1)) - 1))
#define ALIGN_UP(x, a) (((ucell)(x) + ((a)-1)) & ~(ucell)((a)-1))

#define FTRUE ((cell)-1)
#define FFALSE ((cell)0)
#define FLAG(x) ((x) ? FTRUE : FFALSE)

/* ------------------------------------------------------------------ */
/* Configuration (overridable by the port)                             */
/* ------------------------------------------------------------------ */
#ifndef FORTH_DICT_SIZE
#define FORTH_DICT_SIZE (256 * 1024)
#endif
#ifndef FORTH_HEAP_SIZE
#define FORTH_HEAP_SIZE (128 * 1024)
#endif
#ifndef DSTACK_CELLS
#define DSTACK_CELLS 512
#endif
#ifndef RSTACK_CELLS
#define RSTACK_CELLS 512
#endif
#ifndef FSTACK_CELLS
#define FSTACK_CELLS 64
#endif
#ifndef LSTACK_CELLS
#define LSTACK_CELLS 512
#endif
#define STACK_GUARD 64          /* guard cells on each side of a stack */
/* Each return stack cell has a shadow RSHADOW_OFF cells above it, where the
 * inner interpreter keeps a copy of each return address it pushes, so that
 * EXIT can tell a return address from something left there by >R. */
#define RSHADOW_OFF (RSTACK_CELLS + 2 * STACK_GUARD)
#define TIB_SIZE 256
#define PAD_SIZE 256
#define HOLD_SIZE (2 * CELL_BITS + 64)
#define MAX_INPUT_NEST 12
#define MAX_ORDER 16
#define NBUCKETS 32
#define MAX_LOCALS 32
#ifdef CALCFORTH_NET
#define MAX_FILES 16 /* files and network connections share the slots */
#else
#define MAX_FILES 8
#endif
#define LINEBUF_SIZE 256
#define NAME_MAX_LEN 63

/* ------------------------------------------------------------------ */
/* Header flags                                                        */
/* ------------------------------------------------------------------ */
#define F_IMMEDIATE 0x80
#define F_HIDDEN 0x40
#define F_COMPILE_ONLY 0x20

/* Control-flow stack tags (pushed on the data stack while compiling) */
#define CS_ORIG 0x4F524947   /* 'ORIG' */
#define CS_DEST 0x44455354   /* 'DEST' */
#define CS_DO 0x444F444F     /* 'DODO' */
#define CS_COLON 0x434F4C4E  /* 'COLN' */
#define CS_CASE 0x43415345   /* 'CASE' */
#define CS_OF 0x4F465F5F     /* 'OF__' */

/* ------------------------------------------------------------------ */
/* Standard THROW codes                                                */
/* ------------------------------------------------------------------ */
enum {
    ERR_ABORT = -1, ERR_ABORTQ = -2, ERR_STACK_OVER = -3, ERR_STACK_UNDER = -4,
    ERR_RSTACK_OVER = -5, ERR_RSTACK_UNDER = -6, ERR_DO_NEST = -7, ERR_DICT_OVER = -8,
    ERR_BAD_ADDR = -9, ERR_DIV0 = -10, ERR_RANGE = -11, ERR_ARG_TYPE = -12,
    ERR_UNDEFINED = -13, ERR_COMPILE_ONLY = -14, ERR_FORGET = -15, ERR_ZERO_NAME = -16,
    ERR_PNO_OVER = -17, ERR_PARSE_OVER = -18, ERR_NAME_LONG = -19, ERR_RO_WRITE = -20,
    ERR_UNSUPPORTED = -21, ERR_CONTROL = -22, ERR_ALIGN = -23, ERR_BAD_NUM = -24,
    ERR_RSTACK_IMBAL = -25, ERR_NO_LOOP = -26, ERR_RECURSE = -27, ERR_INTERRUPT = -28,
    ERR_COMPILER_NEST = -29, ERR_OBSOLETE = -30, ERR_NOT_CREATED = -31, ERR_BAD_NAME = -32,
    ERR_BLOCK_READ = -33, ERR_BLOCK_WRITE = -34, ERR_BAD_BLOCK = -35, ERR_BAD_FILEPOS = -36,
    ERR_FILE_IO = -37, ERR_NO_FILE = -38, ERR_EOF = -39, ERR_BAD_FBASE = -40,
    ERR_PRECISION = -41, ERR_FDIV0 = -42, ERR_FRANGE = -43, ERR_FSTACK_OVER = -44,
    ERR_FSTACK_UNDER = -45, ERR_FARG = -46, ERR_COMPILE_DELETED = -47, ERR_POSTPONE = -48,
    ERR_ORDER_OVER = -49, ERR_ORDER_UNDER = -50, ERR_COMPILE_CHANGED = -51, ERR_CS_OVER = -52,
    ERR_EXC_OVER = -53, ERR_FUNDERFLOW = -54, ERR_FFAULT = -55, ERR_QUIT = -56,
    ERR_CHAR_IO = -57, ERR_IF_THEN = -58, ERR_ALLOCATE = -59, ERR_FREE = -60,
    ERR_RESIZE = -61, ERR_CLOSE_FILE = -62, ERR_CREATE_FILE = -63, ERR_DELETE_FILE = -64,
    ERR_FILE_POSITION = -65, ERR_FILE_SIZE = -66, ERR_FILE_STATUS = -67, ERR_FLUSH_FILE = -68,
    ERR_OPEN_FILE = -69, ERR_READ_FILE = -70, ERR_READ_LINE = -71, ERR_RENAME_FILE = -72,
    ERR_REPOSITION_FILE = -73, ERR_RESIZE_FILE = -74, ERR_WRITE_FILE = -75, ERR_WRITE_LINE = -76,
    ERR_MALFORMED_XCHAR = -77, ERR_SUBSTITUTE = -78, ERR_REPLACES = -79,
    /* system specific */
    ERR_NO_MEDIA = -300,
    /* networking (Pico 2 W) */
    ERR_NET_DOWN = -310, ERR_NET_HOST = -311, ERR_NET_REFUSED = -312, ERR_NET_RESET = -313,
    ERR_NET_TIMEOUT = -314, ERR_TLS_HANDSHAKE = -315, ERR_TLS_VERIFY = -316, ERR_HTTP = -317,
    ERR_NET_NOMEM = -318, ERR_WIFI_AUTH = -319, ERR_WIFI_NONET = -320, ERR_WIFI_FAIL = -321,
    ERR_NO_WIFI = -322, ERR_NET_CLOSED = -323, ERR_NET_INUSE = -324,
    ERR_SSH_ALGO = -340, ERR_SSH_AUTH = -341, ERR_SSH_HOSTKEY = -342, ERR_SSH_PROTOCOL = -343
};

/* ------------------------------------------------------------------ */
/* Wordlists                                                           */
/* ------------------------------------------------------------------ */
typedef struct wordlist {
    cell heads[NBUCKETS];     /* newest nt in each hash chain (0 = empty) */
    struct wordlist *link;    /* chain of all wordlists */
    cell nt;                  /* name token of the VOCABULARY word, or 0 */
    const char *cname;        /* name for built-in wordlists */
} wordlist_t;

/* ------------------------------------------------------------------ */
/* Input sources                                                       */
/* ------------------------------------------------------------------ */
enum { SRC_TERM, SRC_EVAL, SRC_FILE, SRC_BLOCK };

typedef struct input_src {
    int type;
    char *buf;          /* current buffer */
    cell len;           /* length of buffer */
    cell in;            /* >IN */
    cell id;            /* SOURCE-ID */
    cell blk;           /* BLK */
    long line;          /* line number (files) */
    uint64_t linepos;   /* file position of current line (files) */
    char *linebuf;      /* owned line buffer (files) */
    const char *name;   /* file name (files) */
} input_src_t;

/* ------------------------------------------------------------------ */
/* Exceptions                                                          */
/* ------------------------------------------------------------------ */
typedef struct catch_frame {
    jmp_buf jb;
    struct catch_frame *prev;
    cell *sp, *rp, *lp;
    fcell *fp;
    int isp;
    cell state;
} catch_frame_t;

/* ------------------------------------------------------------------ */
/* Primitive tokens                                                    */
/* Order matters only within a build.                                  */
/* ------------------------------------------------------------------ */
#define PRIM_LIST(X)                                                     \
    X(DOCOL) X(DOCREATE) X(DOCON) X(DOVALUE) X(DODEFER) X(DO2CON)        \
    X(DO2VALUE) X(DOFCON) X(DOFVALUE) X(CFUNC) X(HALT)                   \
    X(EXIT) X(LIT) X(2LIT) X(FLIT) X(BRANCH) X(ZBRANCH) X(DO) X(QDO)     \
    X(LOOP) X(PLOOP) X(LEAVE) X(UNLOOP) X(I) X(J) X(K) X(OF) X(SLIT)     \
    X(CLIT) X(DOTQ) X(ABORTQ) X(DOES) X(LENTER) X(LEXIT) X(LFETCH)        \
    X(LSTORE) X(LPSTORE) X(EXECUTE) X(PERFORM)                            \
    X(DUP) X(DROP) X(SWAP) X(OVER) X(ROT) X(MROT) X(NIP) X(TUCK) X(QDUP)  \
    X(2DUP) X(2DROP) X(2SWAP) X(2OVER) X(PICK) X(DEPTH) X(TOR) X(RFROM)   \
    X(RFETCH) X(2TOR) X(2RFROM) X(2RFETCH) X(RDROP) X(SPFETCH) X(SPSTORE) \
    X(RPFETCH) X(RPSTORE)                                                 \
    X(PLUS) X(MINUS) X(STAR) X(SLASH) X(MOD) X(SLASHMOD) X(STARSLASH)     \
    X(STARSLASHMOD) X(ONEPLUS) X(ONEMINUS) X(TWOSTAR) X(TWOSLASH)         \
    X(NEGATE) X(ABS) X(MIN) X(MAX) X(AND) X(OR) X(XOR) X(INVERT)          \
    X(LSHIFT) X(RSHIFT) X(ARSHIFT) X(CELLPLUS) X(CELLS) X(CHARPLUS)       \
    X(EQ) X(NE) X(LT) X(GT) X(ULT) X(UGT) X(LE) X(GE) X(ZEQ) X(ZNE)       \
    X(ZLT) X(ZGT) X(WITHIN) X(UMSTAR) X(MSTAR) X(UMSLASHMOD) X(SMSLASHREM) \
    X(FMSLASHMOD) X(STOD) X(DPLUS) X(DMINUS) X(DNEGATE) X(DABS) X(DZEQ)   \
    X(DZLT) X(DEQ) X(DLT) X(DULT) X(D2STAR) X(D2SLASH) X(MPLUS) X(DTOS)   \
    X(FETCH) X(STORE) X(CFETCH) X(CSTORE) X(WFETCH) X(WSTORE) X(LFETCH32) \
    X(LSTORE32) X(PSTORE) X(2FETCH) X(2STORE) X(ALIGNED) X(CMOVE)         \
    X(CMOVEUP) X(MOVE) X(FILL) X(COUNT) X(TRUE) X(FALSE) X(ZERO) X(ONE)   \
    X(TWO) X(MONE) X(BL) X(CELL)                                          \
    X(FPLUS) X(FMINUS) X(FSTAR) X(FSLASH) X(FNEGATE) X(FABS) X(FDUP)      \
    X(FDROP) X(FSWAP) X(FOVER) X(FROT) X(FFETCH) X(FSTORE) X(FZEQ)        \
    X(FZLT) X(FLT) X(FEQ) X(STOF) X(FTOS) X(DTOF) X(FTOD) X(FMIN) X(FMAX) \
    X(FSQRT) X(FFLOOR) X(FROUND) X(FTRUNC) X(FDEPTH) X(FLOATPLUS)         \
    X(FLOATS) X(SFFETCH) X(SFSTORE) X(FPICK) X(FZGT) X(FNE) X(FGT)

#define PRIM_ENUM(n) T_##n,
enum { PRIM_LIST(PRIM_ENUM) T_NTOKENS };

/* ------------------------------------------------------------------ */
/* C function words                                                    */
/* ------------------------------------------------------------------ */
typedef void (*cfunc_t)(void);
typedef struct {
    const char *name;
    cfunc_t fn;
    uint8_t flags;
} cword_t;

/* ------------------------------------------------------------------ */
/* VM state                                                            */
/* ------------------------------------------------------------------ */
typedef struct vm {
    /* stacks (memory form: sp points at TOS, sp == sp0 when empty) */
    cell *sp, *sp0, *splim;
    cell *rp, *rp0, *rplim;
    fcell *fp, *fp0, *fplim;
    cell *lp, *lp0, *lplim;

    /* dictionary */
    uint8_t *dict, *dict_end, *here;
    cell latest;            /* nt of newest definition */
    cell latest_xt;         /* xt of newest definition (also :noname) */
    wordlist_t *wordlists;  /* chain of all wordlists */
    wordlist_t *current;    /* compilation wordlist */
    wordlist_t *order[MAX_ORDER];
    int norder;
    wordlist_t *forth_wl, *internals_wl;

    /* interpreter */
    cell state;
    cell base;
    cell in;                /* >IN of the current source */
    cell blk;               /* BLK */
    cell scr;               /* SCR */
    char *src;              /* SOURCE address */
    cell srclen;            /* SOURCE length */
    input_src_t isrc[MAX_INPUT_NEST];
    int isp;                /* index of current input source */
    char tib[TIB_SIZE];
    cell span;

    /* compiler */
    cell def_start;         /* HERE before current definition header */
    cell def_nt;            /* nt of definition in progress (hidden) */
    int nlocals;            /* locals in the current definition */
    char locname[MAX_LOCALS][NAME_MAX_LEN + 1];
    uint8_t loclen[MAX_LOCALS];
    int locals_active;

    /* pictured numeric output */
    char hold[HOLD_SIZE];
    char *hld;
    char pad[PAD_SIZE];

    /* transient S" buffers for interpretation */
    char sbuf[4][256];  /* transient buffers for interpreted S" S\" C" */
    int sbuf_i;
    char wordbuf[258];      /* WORD buffer (counted) */

    /* exceptions */
    catch_frame_t *catch_top;
    cell throw_code;
    const char *abort_msg;
    cell abort_len;
    cell abort_code; /* the ior a word returned with abort_msg, so THROW keeps the message */
    const char *err_word;   /* offending word for messages */
    cell err_wordlen;

    /* floating point */
    cell precision;

    /* misc */
    cell *cur_w;            /* word being executed by a C function */
    volatile int break_flag;
    int poll_count;
    int quiet;              /* suppress " ok" */
    cell out_col;           /* approximate output column (for ?CR) */
    uint8_t *cstack_limit;  /* C stack guard */
    cell idle_xt;           /* run while KEY and MS wait (PAUSE, for background jobs), or 0 */
    cell user_area[64];     /* scratch for USER-like variables */
} vm_t;

extern vm_t vm;
extern cell prim_xt[T_NTOKENS];   /* xt of each primitive's dictionary entry */

/* ------------------------------------------------------------------ */
/* Stack helpers for C words (memory form)                             */
/* ------------------------------------------------------------------ */
void forth_throw(cell code) __attribute__((noreturn));
void forth_throw_msg(cell code, const char *msg) __attribute__((noreturn));
void forth_ior_msg(cell ior, const char *msg); /* an ior's message, for its THROW or ERROR$ */

static inline void push(cell x) {
    if (vm.sp <= vm.splim) forth_throw(ERR_STACK_OVER);
    *--vm.sp = x;
}
static inline cell pop(void) {
    if (vm.sp >= vm.sp0) forth_throw(ERR_STACK_UNDER);
    return *vm.sp++;
}
static inline cell peek(void) {
    if (vm.sp >= vm.sp0) forth_throw(ERR_STACK_UNDER);
    return *vm.sp;
}
static inline void need(int n) {
    if (vm.sp0 - vm.sp < n) forth_throw(ERR_STACK_UNDER);
}
static inline cell depth(void) { return vm.sp0 - vm.sp; }
static inline void dpush(dcell d) {
    push((cell)(ucell)d);
    push((cell)(d >> CELL_BITS));
}
static inline dcell dpop(void) {
    cell hi = pop();
    cell lo = pop();
    return (dcell)(((udcell)(ucell)hi << CELL_BITS) | (ucell)lo);
}
static inline void fpush(fcell f) {
    if (vm.fp <= vm.fplim) forth_throw(ERR_FSTACK_OVER);
    *--vm.fp = f;
}
static inline fcell fpop(void) {
    if (vm.fp >= vm.fp0) forth_throw(ERR_FSTACK_UNDER);
    return *vm.fp++;
}
static inline void rpush(cell x) {
    if (vm.rp <= vm.rplim) forth_throw(ERR_RSTACK_OVER);
    *--vm.rp = x;
}
static inline cell rpop(void) {
    if (vm.rp >= vm.rp0) forth_throw(ERR_RSTACK_UNDER);
    return *vm.rp++;
}

/* ------------------------------------------------------------------ */
/* Header access                                                       */
/*   [pad][name...][flags][len] [link] [code field] [body...]          */
/*                              ^nt    ^xt                             */
/* ------------------------------------------------------------------ */
static inline cell nt_to_xt(cell nt) { return nt + CELLSZ; }
static inline cell xt_to_nt(cell xt) { return xt - CELLSZ; }
static inline uint8_t nt_len(cell nt) { return ((uint8_t *)nt)[-1]; }
static inline uint8_t nt_flags(cell nt) { return ((uint8_t *)nt)[-2]; }
static inline uint8_t *nt_flags_ptr(cell nt) { return &((uint8_t *)nt)[-2]; }
static inline const char *nt_name(cell nt) { return (const char *)nt - 2 - nt_len(nt); }
static inline cell nt_link(cell nt) { return *(cell *)nt; }
static inline cell *xt_body(cell xt) { return (cell *)xt + 1; }

/* ------------------------------------------------------------------ */
/* Kernel API                                                          */
/* ------------------------------------------------------------------ */
/* vm.c */
void vm_run(cell *ip);
void forth_execute(cell xt);
bool forth_idle_wanted(void);   /* are there jobs, or an idle word? */
cell forth_idle(void);   /* KEY and MS waiting: the jobs and the idle word, every 10 ms, never inside themselves; 0 or an error to throw */
bool valid_xt(cell xt);
const void *vm_label(int tok);

/* dict.c */
void dict_init(uint8_t *mem, size_t size);
void comma(cell x);
void ccomma(uint8_t c);
void align_here(void);
void allot(cell n);
cell here(void);
cell header(const char *name, cell len, cell token);
cell make_prim(const char *name, int tok, uint8_t flags);
cell make_cword(const char *name, cfunc_t fn, uint8_t flags);
void register_cwords(const cword_t *tab);
int  cword_slots(void);
extern int cword_count;
cell find_in(wordlist_t *wl, const char *name, cell len);
cell find_name(const char *name, cell len);
cell find_xt_name(const char *name);   /* C string, all wordlists; xt or 0 */
wordlist_t *new_wordlist(const char *cname);
void reveal(void);
void hide_latest(void);
void link_header(cell nt, wordlist_t *wl);
unsigned name_hash(const char *s, cell len);
bool name_eq(const char *a, cell alen, const char *b, cell blen);
cell xt_to_name(cell xt);  /* nt or 0 if none (noname) */
bool in_dict(const void *p);
cell traverse_wordlist(wordlist_t *wl, bool (*fn)(cell nt, void *ctx), void *ctx);
void marker_restore(cell here_addr, wordlist_t *cur, int norder, wordlist_t **order);
void rshadow_init(void);
void rshadow_reset(void);
extern const cword_t *cword_tables[];
extern int cword_count;
extern cfunc_t cfunc_table[];

/* interp.c */
void interp_init(void);
void interpret(void);
void evaluate(const char *s, cell len);
void evaluate_cstr(const char *s);
void quit_loop(void) __attribute__((noreturn));
cell parse_name(char **out);
cell parse_delim(char delim, char **out);
bool refill(void);
void compile_literal(cell x);
void compile_xt(cell xt);
void compile_2literal(cell lo, cell hi);
void compile_fliteral(fcell f);
int number_convert(const char *s, cell len, cell *lo, cell *hi, fcell *f);
void push_input(int type);
void pop_input(void);
void unwind_input(int to_isp);
void save_input_state(void);
void include_file(cell fid, const char *name);
void included(const char *name, cell len);
void print_error(cell code);
void check_stacks(void);
void abort_definition(void);
extern const char *throw_message(cell code);
void forth_boot(void);

/* words_*.c tables */
extern const cword_t core_words[];
extern const cword_t compile_words[];
extern const cword_t tools_words[];
extern const cword_t string_words[];
extern const cword_t float_words[];
extern const cword_t file_words[];
extern const cword_t block_words[];
extern const cword_t memory_words[];
extern const cword_t facility_words[];
extern const cword_t sys_words[];
extern const cword_t platform_words[];
extern const cword_t link_words[];

/* checksums (words_link.c) */
typedef struct {
    uint32_t h[8];
    uint64_t len;
    uint8_t buf[64];
    uint32_t n;
} sha256_t;
void sha256_init(sha256_t *s);
void sha256_add(sha256_t *s, const void *data, size_t n);
void sha256_end(sha256_t *s, uint8_t out[32]);
uint32_t crc32_update(uint32_t crc, const uint8_t *p, size_t n);

/* output helpers (words_core.c) */
void forth_emit(int c);
void forth_type(const char *s, cell n);
void forth_cr(void);
void forth_puts(const char *s);
void forth_space(void);
void forth_spaces(cell n);
void print_number(cell n);       /* signed, current base, trailing space */
void print_unsigned(ucell n);
void print_dnum(dcell d, cell width, bool trailing);
int  forth_key(void);
bool forth_key_avail(void);
void forth_flush(void);

/* memory.c */
void heap_init(void *mem, size_t size);
void *heap_alloc(size_t n);
void heap_free(void *p);
void *heap_resize(void *p, size_t n);
bool heap_owns(void *p);
size_t heap_free_bytes(void);
size_t heap_largest(void);

/* floats */
void fmt_float(fcell r, char *out, int outlen, int mode);  /* mode 0=F. 1=FE. 2=FS. */
int  represent(fcell r, char *buf, int u, cell *exp, bool *neg, bool *valid);
bool to_float(const char *s, cell len, fcell *out);

/* files.c */
void files_init(void);
void close_all_files(void);
int  read_line_from(cell fid, char *buf, cell max, cell *len, bool *eof);
int  file_read(cell fid, void *buf, cell n, cell *got);
int  file_write(cell fid, const void *buf, cell n);
bool file_valid(cell fid);
uint64_t file_tell(cell fid);
int  file_seek(cell fid, uint64_t pos);
void block_flush_all(void);
char *block_address(cell u, bool read);
void block_init(void);

/* string utilities */
int  upcase(int c);
char *cstr_tmp(const char *s, cell len);  /* NUL-terminated copy (rotating) */

/* platform hooks (provided by port) */
uint64_t hal_us(void);
void hal_poll(void);
void hal_idle(void);
void hal_bye(void) __attribute__((noreturn));
#endif
