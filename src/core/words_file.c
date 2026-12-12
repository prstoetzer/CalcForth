/*
 * CalcForth File-Access and Block word sets, plus shell-style file
 * utilities (LS CD MKDIR RM CAT ...).
 *
 * SPDX-License-Identifier: MIT
 */
#include <stdio.h>
#include "forth.h"
#include "hal.h"

#define RBUF 256

typedef struct {
    void *h;
    const stream_ops_t *ops; /* NULL for SD-card files */
    bool used;
    bool skip_lf;            /* stream: a CR ended the last line */
    int mode;
    uint8_t rbuf[RBUF];
    uint32_t rpos, rlen;   /* read buffer state */
} fslot_t;

int (*url_open_hook)(const char *url, cell *fid);

static fslot_t slots[MAX_FILES];

/* rotating NUL-terminated copies for C APIs */
char *cstr_tmp(const char *s, cell len) {
    static char bufs[3][260];
    static int i;
    char *b = bufs[i];
    i = (i + 1) % 3;
    if (len > 259) len = 259;
    if (len < 0) len = 0;
    memcpy(b, s, (size_t)len);
    b[len] = 0;
    return b;
}

bool file_valid(cell fid) {
    fslot_t *s = (fslot_t *)fid;
    return s >= slots && s < slots + MAX_FILES && s->used;
}

static fslot_t *slot(cell fid) {
    if (!file_valid(fid)) return NULL;
    return (fslot_t *)fid;
}

/* drop the read buffer, putting the underlying position back */
static int unbuffer(fslot_t *s) {
    if (s->ops) return 0; /* streams read and write independently */
    if (s->rlen > s->rpos) {
        uint64_t pos = fs_tell(s->h) - (s->rlen - s->rpos);
        s->rpos = s->rlen = 0;
        return fs_seek(s->h, pos);
    }
    s->rpos = s->rlen = 0;
    return 0;
}

uint64_t file_tell(cell fid) {
    fslot_t *s = slot(fid);
    if (!s || s->ops) return 0;
    return fs_tell(s->h) - (s->rlen - s->rpos);
}

int file_seek(cell fid, uint64_t pos) {
    fslot_t *s = slot(fid);
    if (!s || s->ops) return ERR_REPOSITION_FILE;
    s->rpos = s->rlen = 0;
    return fs_seek(s->h, pos) ? ERR_REPOSITION_FILE : 0;
}

static int fill(fslot_t *s) {
    uint32_t got = 0;
    s->rpos = 0;
    s->rlen = 0;
    if (s->ops) {
        int r = s->ops->read(s->h, s->rbuf, RBUF, &got);
        if (r) return r;
    } else if (fs_read(s->h, s->rbuf, RBUF, &got))
        return ERR_READ_FILE;
    s->rlen = got;
    return 0;
}

int file_open_stream(const stream_ops_t *ops, void *h, cell *fid) {
    *fid = 0;
    for (int i = 0; i < MAX_FILES; i++) {
        if (!slots[i].used) {
            fslot_t *s = &slots[i];
            s->h = h;
            s->ops = ops;
            s->used = true;
            s->skip_lf = false;
            s->mode = FS_READ | FS_WRITE;
            s->rpos = s->rlen = 0;
            *fid = (cell)s;
            return 0;
        }
    }
    return ERR_OPEN_FILE;
}

void *file_stream(cell fid, const stream_ops_t *ops) {
    fslot_t *s = slot(fid);
    return s && s->ops == ops ? s->h : NULL;
}

/* bytes a stream has read ahead (for READ-LINE) and not handed out yet */
cell file_stream_buffered(cell fid) {
    fslot_t *s = slot(fid);
    return s && s->ops && s->rlen > s->rpos ? (cell)(s->rlen - s->rpos) : 0;
}

void file_stream_discard(cell fid) {
    fslot_t *s = slot(fid);
    if (s && s->ops) {
        s->rpos = s->rlen = 0;
        s->skip_lf = false;
    }
}

static int slot_close(fslot_t *s) {
    int r = s->ops ? s->ops->close(s->h) : (fs_close(s->h) ? ERR_CLOSE_FILE : 0);
    s->used = false;
    s->ops = NULL;
    return r;
}

/* read a line; returns ior, sets *len and *eof */
int read_line_from(cell fid, char *buf, cell max, cell *len, bool *eof) {
    fslot_t *s = slot(fid);
    *len = 0;
    *eof = false;
    if (!s) return ERR_READ_LINE;
    cell n = 0;
    bool any = false;
    for (;;) {
        if (s->rpos >= s->rlen) {
            int r = fill(s);
            if (r) return s->ops ? r : ERR_READ_LINE;
            if (s->rlen == 0) {
                if (!any) *eof = true;
                break;
            }
        }
        int c = s->rbuf[s->rpos];
        if (s->skip_lf) {
            s->skip_lf = false;
            if (c == '\n') {
                s->rpos++;
                continue;
            }
        }
        if (c == '\n') {
            s->rpos++;
            any = true;
            break;
        }
        if (n >= max) break; /* line longer than buffer: rest next time */
        s->rpos++;
        any = true;
        if (c == '\r') {
            /* CR LF or lone CR ends the line; a stream may not have sent
             * the LF yet, so drop it when it arrives instead of waiting */
            if (s->ops) {
                if (s->rpos < s->rlen && s->rbuf[s->rpos] == '\n')
                    s->rpos++;
                else if (s->rpos >= s->rlen)
                    s->skip_lf = true;
                break;
            }
            if (s->rpos >= s->rlen && fill(s)) return ERR_READ_LINE;
            if (s->rpos < s->rlen && s->rbuf[s->rpos] == '\n') s->rpos++;
            break;
        }
        buf[n++] = (char)c;
    }
    *len = n;
    return 0;
}

void hal_file_close_fid(cell fid) {
    fslot_t *s = slot(fid);
    if (!s) return;
    slot_close(s);
}

void close_all_files(void) {}

static int open_slot(const char *path, int mode, cell *fid) {
    *fid = 0;
    if (!fs_ready()) return ERR_NO_MEDIA;
    for (int i = 0; i < MAX_FILES; i++) {
        if (!slots[i].used) {
            int r = fs_open(path, mode, &slots[i].h);
            if (r) return r;
            slots[i].used = true;
            slots[i].ops = NULL;
            slots[i].skip_lf = false;
            slots[i].mode = mode;
            slots[i].rpos = slots[i].rlen = 0;
            *fid = (cell)&slots[i];
            return 0;
        }
    }
    return ERR_OPEN_FILE;
}

/* ---------------- standard words ---------------- */
static void w_ro(void) { push(FS_READ); }
static void w_wo(void) { push(FS_WRITE); }
static void w_rw(void) { push(FS_READ | FS_WRITE); }
static void w_bin(void) {}

static void w_open_file(void) {
    int fam = (int)pop();
    cell n = pop();
    const char *p = cstr_tmp((const char *)pop(), n);
    cell fid;
    int r = open_slot(p, fam, &fid);
    push(fid);
    push(r);
}

static void w_create_file(void) {
    int fam = (int)pop();
    cell n = pop();
    const char *p = cstr_tmp((const char *)pop(), n);
    cell fid;
    int r = open_slot(p, fam | FS_CREATE | FS_TRUNC | FS_WRITE, &fid);
    push(fid);
    push(r ? ERR_CREATE_FILE : 0);
}

static void w_close_file(void) {
    cell fid = pop();
    fslot_t *s = slot(fid);
    if (!s) {
        push(ERR_CLOSE_FILE);
        return;
    }
    push(slot_close(s));
}

/* READ-FILE; on a stream it returns whatever has arrived, waiting only
 * when nothing has, and 0 bytes means the other end has closed */
int file_read(cell fid, void *dst, cell n, cell *gotp) {
    fslot_t *s = slot(fid);
    uint8_t *buf = (uint8_t *)dst;
    *gotp = 0;
    if (!s) return ERR_READ_FILE;
    cell got = 0;
    /* drain the line buffer first */
    while (got < n && s->rpos < s->rlen) buf[got++] = s->rbuf[s->rpos++];
    if (s->ops) {
        if (got == 0 && n > 0) {
            uint32_t g = 0;
            int r = s->ops->read(s->h, buf, (uint32_t)n, &g);
            if (r) return r;
            got = g;
            if (s->skip_lf && got > 0) {
                s->skip_lf = false;
                if (buf[0] == '\n') memmove(buf, buf + 1, (size_t)--got);
            }
        }
        *gotp = got;
        return 0;
    }
    if (got < n) {
        uint32_t g = 0;
        if (fs_read(s->h, buf + got, (uint32_t)(n - got), &g)) {
            *gotp = got;
            return ERR_READ_FILE;
        }
        got += g;
    }
    *gotp = got;
    return 0;
}

/* READ-TIMEOUT ( ms fileid -- ) how long reading a stream waits (UARTs,
 * sockets, Bluetooth, SSH, the console port); a file on the card never waits */
static void w_read_timeout(void) {
    fslot_t *s = slot(pop());
    cell ms = pop();
    if (!s) forth_throw(ERR_READ_FILE);
    if (s->ops && s->ops->timeout) s->ops->timeout(s->h, ms < 0 ? 0 : (uint32_t)ms);
}

/* READ-AVAILABLE ( fileid -- n ) bytes that can be read now without
 * waiting; -1 once a stream has ended and all of it has been read */
static void w_read_available(void) {
    fslot_t *s = slot(pop());
    if (!s) forth_throw(ERR_READ_FILE);
    cell buffered = s->rlen > s->rpos ? (cell)(s->rlen - s->rpos) : 0;
    if (!s->ops) {
        uint64_t size = fs_size(s->h), at = fs_tell(s->h);
        push(buffered + (cell)(size > at ? size - at : 0));
        return;
    }
    int a = s->ops->available ? s->ops->available(s->h) : 0;
    push(a < 0 && !buffered ? -1 : buffered + (a > 0 ? a : 0));
}

static void w_read_file(void) {
    cell fid = pop();
    cell n = pop();
    void *buf = (void *)pop();
    cell got;
    int r = file_read(fid, buf, n, &got);
    push(got);
    push(r);
}

static void w_read_line(void) {
    cell fid = pop();
    cell n = pop();
    char *buf = (char *)pop();
    cell len;
    bool eof;
    int r = read_line_from(fid, buf, n, &len, &eof);
    push(len);
    push(FLAG(!eof && !r));
    push(r);
}

static int write_all(fslot_t *s, const void *buf, cell n) {
    if (s->ops) return n > 0 ? s->ops->write(s->h, buf, (uint32_t)n) : 0;
    if (unbuffer(s)) return ERR_WRITE_FILE;
    uint32_t put = 0;
    if (n <= 0) return 0;
    if (fs_write(s->h, buf, (uint32_t)n, &put) || put != (uint32_t)n) return ERR_WRITE_FILE;
    return 0;
}

int file_write(cell fid, const void *buf, cell n) {   /* WRITE-FILE for C code */
    fslot_t *s = slot(fid);
    return s ? write_all(s, buf, n) : ERR_WRITE_FILE;
}

static void w_write_file(void) {
    fslot_t *s = slot(pop());
    cell n = pop();
    const void *buf = (const void *)pop();
    push(s ? write_all(s, buf, n) : ERR_WRITE_FILE);
}

static void w_write_line(void) {
    fslot_t *s = slot(pop());
    cell n = pop();
    const void *buf = (const void *)pop();
    if (!s) {
        push(ERR_WRITE_LINE);
        return;
    }
    int r = write_all(s, buf, n);
    /* network protocols want CR LF line ends */
    if (!r) r = s->ops ? write_all(s, "\r\n", 2) : write_all(s, "\n", 1);
    push(r && !s->ops ? ERR_WRITE_LINE : r);
}

static void w_file_position(void) {
    cell fid = pop();
    if (!file_valid(fid) || ((fslot_t *)fid)->ops) {
        dpush(0);
        push(ERR_FILE_POSITION);
        return;
    }
    dpush((dcell)file_tell(fid));
    push(0);
}

static void w_reposition_file(void) {
    cell fid = pop();
    dcell pos = dpop();
    push(pos < 0 ? ERR_REPOSITION_FILE : file_seek(fid, (uint64_t)pos));
}

static void w_file_size(void) {
    fslot_t *s = slot(pop());
    if (!s || s->ops) {
        dpush(0);
        push(ERR_FILE_SIZE);
        return;
    }
    dpush((dcell)fs_size(s->h));
    push(0);
}

static void w_resize_file(void) {
    fslot_t *s = slot(pop());
    dcell size = dpop();
    if (!s || size < 0 || s->ops) {
        push(ERR_RESIZE_FILE);
        return;
    }
    unbuffer(s);
    uint64_t pos = fs_tell(s->h);
    int r = fs_truncate(s->h, (uint64_t)size);
    if (pos > (uint64_t)size) pos = (uint64_t)size;
    fs_seek(s->h, pos);
    push(r ? ERR_RESIZE_FILE : 0);
}

static void w_flush_file(void) {
    fslot_t *s = slot(pop());
    if (s && s->ops) {
        push(s->ops->flush ? s->ops->flush(s->h) : 0);
        return;
    }
    push(s && !fs_flush(s->h) ? 0 : ERR_FLUSH_FILE);
}

static void w_delete_file(void) {
    cell n = pop();
    const char *p = cstr_tmp((const char *)pop(), n);
    if (!fs_ready()) {
        push(ERR_NO_MEDIA);
        return;
    }
    push(fs_delete(p) ? ERR_DELETE_FILE : 0);
}

static void w_rename_file(void) {
    cell n2 = pop();
    const char *p2 = cstr_tmp((const char *)pop(), n2);
    cell n1 = pop();
    const char *p1 = cstr_tmp((const char *)pop(), n1);
    if (!fs_ready()) {
        push(ERR_NO_MEDIA);
        return;
    }
    push(fs_rename(p1, p2) ? ERR_RENAME_FILE : 0);
}

static void w_file_status(void) {
    cell n = pop();
    const char *p = cstr_tmp((const char *)pop(), n);
    fs_stat_t st;
    if (!fs_ready() || fs_stat(p, &st) || !st.exists) {
        push(0);
        push(ERR_FILE_STATUS);
        return;
    }
    push(st.is_dir ? 0x10 : 0);
    push(0);
}

/* ---------------- including source ---------------- */
typedef struct incname {
    struct incname *next;
    char name[];
} incname_t;
static incname_t *included_list;

static void note_included(const char *name) {
    for (incname_t *i = included_list; i; i = i->next)
        if (name_eq(i->name, (cell)strlen(i->name), name, (cell)strlen(name))) return;
    size_t n = strlen(name);
    incname_t *e = heap_alloc(sizeof(incname_t) + n + 1);
    if (!e) return;
    memcpy(e->name, name, n + 1);
    e->next = included_list;
    included_list = e;
}

static bool was_included(const char *name) {
    for (incname_t *i = included_list; i; i = i->next)
        if (name_eq(i->name, (cell)strlen(i->name), name, (cell)strlen(name))) return true;
    return false;
}

static const char *keep_name(const char *p) {
    /* file names for error messages live as long as the include list */
    for (incname_t *i = included_list; i; i = i->next)
        if (strcmp(i->name, p) == 0) return i->name;
    return "file";
}

static int open_source(const char *p, cell *fid) {
    int r = open_slot(p, FS_READ, fid);
    if (r && !strchr(p, '.')) {
        /* try with a .fs extension */
        char alt[270];
        snprintf(alt, sizeof alt, "%s.fs", p);
        r = open_slot(alt, FS_READ, fid);
    }
    return r;
}

static bool is_url(const char *p) {
    return !strncmp(p, "http://", 7) || !strncmp(p, "https://", 8) || !strncmp(p, "HTTP://", 7) ||
           !strncmp(p, "HTTPS://", 8);
}

void included(const char *s, cell n) {
    char path[260];
    snprintf(path, sizeof path, "%.*s", (int)(n > 255 ? 255 : n), s);
    cell fid;
    if (is_url(path) && url_open_hook) {
        int r = url_open_hook(path, &fid);
        if (r) forth_throw(r);
        note_included(path);
        include_file(fid, keep_name(path));
        return;
    }
    int r = open_source(path, &fid);
    if (r) {
        static char msg[280];
        snprintf(msg, sizeof msg, "%s", path);
        forth_throw_msg(r == ERR_NO_MEDIA ? ERR_NO_MEDIA : ERR_NO_FILE, msg);
    }
    note_included(path);
    include_file(fid, keep_name(path));
}

static void w_include_file(void) {
    cell fid = pop();
    if (!file_valid(fid)) forth_throw(ERR_BAD_ADDR);
    include_file(fid, "file");
}

static void w_included(void) {
    cell n = pop();
    const char *s = (const char *)pop();
    included(s, n);
}

static void w_include(void) {
    char *s;
    cell n = parse_name(&s);
    if (n == 0) forth_throw(ERR_ZERO_NAME);
    char tmp[260];
    snprintf(tmp, sizeof tmp, "%.*s", (int)(n > 255 ? 255 : n), s);
    included(tmp, (cell)strlen(tmp));
}

static void w_required(void) {
    cell n = pop();
    const char *s = cstr_tmp((const char *)pop(), n);
    char tmp[260];
    snprintf(tmp, sizeof tmp, "%s", s);
    if (was_included(tmp)) return;
    included(tmp, (cell)strlen(tmp));
}

static void w_require(void) {
    char *s;
    cell n = parse_name(&s);
    if (n == 0) forth_throw(ERR_ZERO_NAME);
    push((cell)s);
    push(n);
    w_required();
}

/* ---------------- shell utilities ---------------- */
static const char *parse_path(const char *dflt) {
    char *s;
    cell n = parse_name(&s);
    if (n == 0) return dflt;
    if (s[0] == '"') { /* quoted names may contain spaces */
        vm.in -= n;
        if (vm.in > 0 && vm.src[vm.in] == '"') vm.in++;
        n = parse_delim('"', &s);
    }
    return cstr_tmp(s, n);
}

static void need_fs(void) {
    if (!fs_ready()) forth_throw(ERR_NO_MEDIA);
}

static void fail_path(cell code, const char *path) {
    static char msg[280];
    snprintf(msg, sizeof msg, "%s", path);
    forth_throw_msg(code, msg);
}

static void print_size(uint64_t sz) {
    char buf[24];
    if (sz < 10000)
        snprintf(buf, sizeof buf, "%5u ", (unsigned)sz);
    else if (sz < 10000 * 1024ull)
        snprintf(buf, sizeof buf, "%4uK ", (unsigned)(sz / 1024));
    else
        snprintf(buf, sizeof buf, "%4uM ", (unsigned)(sz / (1024 * 1024)));
    forth_puts(buf);
}

static void w_ls(void) {
    const char *path = parse_path(".");
    need_fs();
    void *d = fs_opendir(path);
    if (!d) fail_path(ERR_NO_FILE, path);
    fs_dirent_t e;
    int files = 0, dirs = 0;
    if (vm.out_col) forth_cr();
    while (fs_readdir(d, &e)) {
        if (e.name[0] == '.' && (e.name[1] == 0 || (e.name[1] == '.' && e.name[2] == 0))) continue;
        if (e.is_dir) {
            forth_puts("  <DIR> ");
            dirs++;
        } else {
            print_size(e.size);
            forth_puts("  ");
            files++;
        }
        forth_puts(e.name);
        if (e.is_dir) forth_emit('/');
        forth_cr();
        if (vm.break_flag) break;
    }
    fs_closedir(d);
    char buf[48];
    snprintf(buf, sizeof buf, "%d file(s), %d dir(s)", files, dirs);
    forth_puts(buf);
    forth_cr();
}

/* ---------------- directories, for programs ----------------
 * DIR-OPEN ( c-addr u -- dirid ior )   "" is the current directory
 * DIR-READ ( c-addr u1 dirid -- u2 flag ior )   the next name, as READ-LINE
 * DIR-INFO ( dirid -- ud mtime flag )   the entry just read: its size, its
 *          time (FAT: date<<16 | time, 0 if not known), whether a directory
 * DIR-CLOSE ( dirid -- ior )
 */
#define NDIRID 3
static struct {
    void *d;
    fs_dirent_t e;
} dirids[NDIRID];

static int dirid_index(cell id) {
    return (id >= 1 && id <= NDIRID && dirids[id - 1].d) ? (int)id - 1 : -1;
}

static void w_dir_open(void) {
    cell n = pop();
    const char *p = cstr_tmp((const char *)pop(), n);
    if (!fs_ready()) {
        push(0);
        push(ERR_NO_MEDIA);
        return;
    }
    for (int i = 0; i < NDIRID; i++)
        if (!dirids[i].d) {
            void *d = fs_opendir(n ? p : ".");
            if (!d) {
                push(0);
                push(ERR_NO_FILE);
                return;
            }
            dirids[i].d = d;
            memset(&dirids[i].e, 0, sizeof dirids[i].e);
            push(i + 1);
            push(0);
            return;
        }
    push(0);
    push(ERR_OPEN_FILE);
}

static void w_dir_read(void) {
    int i = dirid_index(pop());
    cell u = pop();
    char *a = (char *)pop();
    if (i < 0) {
        push(0);
        push(0);
        push(ERR_READ_FILE);
        return;
    }
    fs_dirent_t *e = &dirids[i].e;
    for (;;) {
        if (!fs_readdir(dirids[i].d, e)) {
            push(0);
            push(0);
            push(0);
            return;
        }
        if (!(e->name[0] == '.' && (e->name[1] == 0 || (e->name[1] == '.' && e->name[2] == 0)))) break;
    }
    cell n = (cell)strlen(e->name);
    if (n > u) n = u;
    memcpy(a, e->name, (size_t)n);
    push(n);
    push(-1);
    push(0);
}

static void w_dir_info(void) {
    int i = dirid_index(pop());
    uint64_t size = i < 0 ? 0 : dirids[i].e.size;
    push((cell)(ucell)size);
    push(sizeof(cell) >= 8 ? 0 : (cell)(ucell)(size >> 32));
    push(i < 0 ? 0 : (cell)dirids[i].e.mtime);
    push(i >= 0 && dirids[i].e.is_dir ? -1 : 0);
}

static void w_dir_close(void) {
    int i = dirid_index(pop());
    if (i < 0) {
        push(ERR_CLOSE_FILE);
        return;
    }
    fs_closedir(dirids[i].d);
    dirids[i].d = NULL;
    push(0);
}

static void w_cd(void) {
    const char *path = parse_path("/");
    need_fs();
    if (fs_chdir(path)) fail_path(ERR_NO_FILE, path);
}

static void w_pwd(void) {
    char buf[260];
    need_fs();
    if (fs_getcwd(buf, sizeof buf)) forth_throw(ERR_FILE_IO);
    forth_puts(buf);
    forth_cr();
}

static void w_mkdir(void) {
    const char *path = parse_path(NULL);
    if (!path) forth_throw(ERR_ZERO_NAME);
    need_fs();
    if (fs_mkdir(path)) fail_path(ERR_FILE_IO, path);
}

static void w_rmdir(void) {
    const char *path = parse_path(NULL);
    if (!path) forth_throw(ERR_ZERO_NAME);
    need_fs();
    if (fs_rmdir(path)) fail_path(ERR_FILE_IO, path);
}

/* MAKE-DIR ( c-addr u -- ior ) and DELETE-DIR ( c-addr u -- ior ): MKDIR
 * and RMDIR for programs. Making a directory that is there already is no
 * error; nor is making one whose parents are missing: they are made too. */
static void w_make_dir(void) {
    cell n = pop();
    const char *s = (const char *)pop();
    if (!fs_ready()) {
        push(ERR_NO_MEDIA);
        return;
    }
    char path[260];
    if (n < 0) n = 0;
    if (n > 259) n = 259;
    memcpy(path, s, (size_t)n);
    path[n] = 0;
    while (n > 1 && path[n - 1] == '/') path[--n] = 0;
    fs_stat_t st;
    for (cell i = 1; i <= n; i++) {
        if (i < n && path[i] != '/') continue;
        char c = path[i];
        path[i] = 0;
        if (fs_stat(path, &st) || !st.exists) {
            if (fs_mkdir(path)) {
                push(ERR_FILE_IO);
                return;
            }
        } else if (!st.is_dir) {
            push(ERR_FILE_IO);
            return;
        }
        path[i] = c;
    }
    push(0);
}
static void w_delete_dir(void) {
    cell n = pop();
    const char *s = (const char *)pop();
    if (!fs_ready()) {
        push(ERR_NO_MEDIA);
        return;
    }
    push(fs_rmdir(cstr_tmp(s, n)) ? ERR_FILE_IO : 0);
}

static void w_rm(void) {
    const char *path = parse_path(NULL);
    if (!path) forth_throw(ERR_ZERO_NAME);
    need_fs();
    if (fs_delete(path)) fail_path(ERR_DELETE_FILE, path);
}

static void w_mv(void) {
    const char *a = parse_path(NULL);
    const char *b = parse_path(NULL);
    if (!a || !b) forth_throw(ERR_ZERO_NAME);
    need_fs();
    if (fs_rename(a, b)) fail_path(ERR_RENAME_FILE, a);
}

static void w_cp(void) {
    const char *a = parse_path(NULL);
    const char *b = parse_path(NULL);
    if (!a || !b) forth_throw(ERR_ZERO_NAME);
    need_fs();
    void *in, *out;
    if (fs_open(a, FS_READ, &in)) fail_path(ERR_NO_FILE, a);
    if (fs_open(b, FS_WRITE | FS_CREATE | FS_TRUNC, &out)) {
        fs_close(in);
        fail_path(ERR_CREATE_FILE, b);
    }
    static uint8_t buf[512];
    uint32_t got, put;
    int err = 0;
    while (!fs_read(in, buf, sizeof buf, &got) && got) {
        if (fs_write(out, buf, got, &put) || put != got) {
            err = 1;
            break;
        }
    }
    fs_close(in);
    fs_close(out);
    if (err) fail_path(ERR_WRITE_FILE, b);
}

static void w_cat(void) {
    const char *path = parse_path(NULL);
    if (!path) forth_throw(ERR_ZERO_NAME);
    need_fs();
    void *h;
    if (fs_open(path, FS_READ, &h)) fail_path(ERR_NO_FILE, path);
    static char buf[256];
    uint32_t got;
    if (vm.out_col) forth_cr();
    while (!fs_read(h, buf, sizeof buf, &got) && got) {
        for (uint32_t i = 0; i < got; i++) {
            if (buf[i] == '\r') continue;
            if (buf[i] == '\n')
                forth_cr();
            else
                forth_emit(buf[i]);
        }
        if (vm.break_flag) break;
    }
    fs_close(h);
    if (vm.out_col) forth_cr();
}

static void w_df(void) {
    uint64_t fr, tot;
    need_fs();
    if (fs_free(&fr, &tot)) forth_throw(ERR_FILE_IO);
    char buf[80];
    const char *lab = fs_label();
    snprintf(buf, sizeof buf, "%s%s%lu MB free of %lu MB", lab ? lab : "", lab && *lab ? ": " : "",
             (unsigned long)(fr >> 20), (unsigned long)(tot >> 20));
    forth_puts(buf);
    forth_cr();
}

static void w_exists_q(void) {
    cell n = pop();
    const char *p = cstr_tmp((const char *)pop(), n);
    fs_stat_t st;
    push(FLAG(fs_ready() && !fs_stat(p, &st) && st.exists));
}

static void w_mount(void) { push(fs_mount(true) ? FFALSE : FTRUE); }
static void w_unmount(void) {
    block_flush_all();
    for (int i = 0; i < MAX_FILES; i++)
        if (slots[i].used) {
            fs_close(slots[i].h);
            slots[i].used = false;
        }
    fs_mount(false);
}

/* ---------------- blocks ---------------- */
#ifndef NBLKBUF
#define NBLKBUF 2
#endif
typedef struct {
    cell blk;
    bool dirty;
    uint32_t lru;
    char data[1024];
} blkbuf_t;
static blkbuf_t blkbufs[NBLKBUF];
static uint32_t lru_clock;
static int cur_buf = -1;
static void *blkfile;
static char blkname[128] = "blocks.fb";

void block_init(void) {
    for (int i = 0; i < NBLKBUF; i++) blkbufs[i].blk = 0;
}

static void *block_file(void) {
    if (blkfile) return blkfile;
    if (!fs_ready()) forth_throw(ERR_NO_MEDIA);
    if (fs_open(blkname, FS_READ | FS_WRITE, &blkfile) &&
        fs_open(blkname, FS_READ | FS_WRITE | FS_CREATE, &blkfile)) {
        blkfile = NULL;
        forth_throw(ERR_BLOCK_READ);
    }
    return blkfile;
}

static void write_buf(blkbuf_t *b) {
    if (!b->dirty || !b->blk) return;
    void *f = block_file();
    uint64_t pos = (uint64_t)b->blk * 1024;
    uint64_t size = fs_size(f);
    if (size < pos) { /* extend with spaces */
        static char sp[1024];
        memset(sp, ' ', sizeof sp);
        fs_seek(f, size);
        while (size < pos) {
            uint32_t chunk = (uint32_t)(pos - size > 1024 ? 1024 : pos - size), put;
            if (fs_write(f, sp, chunk, &put) || put != chunk) forth_throw(ERR_BLOCK_WRITE);
            size += chunk;
        }
    }
    uint32_t put;
    if (fs_seek(f, pos) || fs_write(f, b->data, 1024, &put) || put != 1024) forth_throw(ERR_BLOCK_WRITE);
    fs_flush(f);
    b->dirty = false;
}

static int get_buffer(cell u, bool read) {
    if (u <= 0) forth_throw(ERR_BAD_BLOCK);
    for (int i = 0; i < NBLKBUF; i++)
        if (blkbufs[i].blk == u) {
            blkbufs[i].lru = ++lru_clock;
            return cur_buf = i;
        }
    int v = 0;
    for (int i = 1; i < NBLKBUF; i++)
        if (blkbufs[i].lru < blkbufs[v].lru) v = i;
    blkbuf_t *b = &blkbufs[v];
    write_buf(b);
    b->blk = u;
    b->dirty = false;
    b->lru = ++lru_clock;
    if (read) {
        void *f = block_file();
        uint64_t pos = (uint64_t)u * 1024;
        uint32_t got = 0;
        memset(b->data, ' ', 1024);
        if (pos < fs_size(f)) {
            if (fs_seek(f, pos) || fs_read(f, b->data, 1024, &got)) {
                b->blk = 0;
                forth_throw(ERR_BLOCK_READ);
            }
            if (got < 1024) memset(b->data + got, ' ', 1024 - got);
        }
    }
    return cur_buf = v;
}

char *block_address(cell u, bool read) { return blkbufs[get_buffer(u, read)].data; }

void block_flush_all(void) {
    for (int i = 0; i < NBLKBUF; i++)
        if (blkbufs[i].dirty && blkfile) write_buf(&blkbufs[i]);
}

static void w_block(void) { push((cell)block_address(pop(), true)); }
static void w_buffer(void) { push((cell)block_address(pop(), false)); }
static void w_update(void) {
    if (cur_buf >= 0) blkbufs[cur_buf].dirty = true;
}
static void w_save_buffers(void) {
    for (int i = 0; i < NBLKBUF; i++) write_buf(&blkbufs[i]);
}
static void w_empty_buffers(void) {
    for (int i = 0; i < NBLKBUF; i++) {
        blkbufs[i].blk = 0;
        blkbufs[i].dirty = false;
    }
    cur_buf = -1;
}
static void w_flush(void) {
    w_save_buffers();
    w_empty_buffers();
}

static void w_load(void) {
    cell u = pop();
    if (u <= 0) forth_throw(ERR_BAD_BLOCK);
    push_input(SRC_BLOCK);
    vm.isrc[vm.isp].id = 0;
    vm.blk = u;
    vm.src = block_address(u, true);
    vm.srclen = 1024;
    vm.in = 0;
    interpret();
    pop_input();
}

static void w_thru(void) {
    cell u2 = pop(), u1 = pop();
    for (cell u = u1; u <= u2; u++) {
        push(u);
        w_load();
    }
}

static void w_list(void) {
    cell u = pop();
    char *d = block_address(u, true);
    vm.scr = u;
    char buf[16];
    if (vm.out_col) forth_cr();
    snprintf(buf, sizeof buf, "Screen %ld", (long)u);
    forth_puts(buf);
    forth_cr();
    for (int l = 0; l < 16; l++) {
        snprintf(buf, sizeof buf, "%2d ", l);
        forth_puts(buf);
        int n = 64;
        while (n > 0 && d[l * 64 + n - 1] == ' ') n--;
        forth_type(d + l * 64, n);
        forth_cr();
    }
}

static void w_scr(void) { push((cell)&vm.scr); }

static void w_use(void) {
    const char *p = parse_path(NULL);
    if (!p) forth_throw(ERR_ZERO_NAME);
    block_flush_all();
    w_empty_buffers();
    if (blkfile) {
        fs_close(blkfile);
        blkfile = NULL;
    }
    snprintf(blkname, sizeof blkname, "%s", p);
}

const cword_t file_words[] = {
    {"R/O", w_ro, 0},
    {"W/O", w_wo, 0},
    {"R/W", w_rw, 0},
    {"BIN", w_bin, 0},
    {"OPEN-FILE", w_open_file, 0},
    {"CREATE-FILE", w_create_file, 0},
    {"CLOSE-FILE", w_close_file, 0},
    {"READ-FILE", w_read_file, 0},
    {"READ-TIMEOUT", w_read_timeout, 0},
    {"READ-AVAILABLE", w_read_available, 0},
    {"READ-LINE", w_read_line, 0},
    {"WRITE-FILE", w_write_file, 0},
    {"WRITE-LINE", w_write_line, 0},
    {"FILE-POSITION", w_file_position, 0},
    {"REPOSITION-FILE", w_reposition_file, 0},
    {"FILE-SIZE", w_file_size, 0},
    {"RESIZE-FILE", w_resize_file, 0},
    {"FLUSH-FILE", w_flush_file, 0},
    {"DELETE-FILE", w_delete_file, 0},
    {"RENAME-FILE", w_rename_file, 0},
    {"FILE-STATUS", w_file_status, 0},
    {"INCLUDE-FILE", w_include_file, 0},
    {"INCLUDED", w_included, 0},
    {"INCLUDE", w_include, 0},
    {"REQUIRED", w_required, 0},
    {"REQUIRE", w_require, 0},
    {"DIR-OPEN", w_dir_open, 0},
    {"DIR-READ", w_dir_read, 0},
    {"DIR-INFO", w_dir_info, 0},
    {"DIR-CLOSE", w_dir_close, 0},
    {"LS", w_ls, 0},
    {"DIR", w_ls, 0},
    {"CD", w_cd, 0},
    {"PWD", w_pwd, 0},
    {"MKDIR", w_mkdir, 0},
    {"MAKE-DIR", w_make_dir, 0},
    {"DELETE-DIR", w_delete_dir, 0},
    {"RMDIR", w_rmdir, 0},
    {"RM", w_rm, 0},
    {"MV", w_mv, 0},
    {"CP", w_cp, 0},
    {"CAT", w_cat, 0},
    {"DF", w_df, 0},
    {"FILE-EXISTS?", w_exists_q, 0},
    {"MOUNT", w_mount, 0},
    {"UNMOUNT", w_unmount, 0},
    {"BLOCK", w_block, 0},
    {"BUFFER", w_buffer, 0},
    {"UPDATE", w_update, 0},
    {"SAVE-BUFFERS", w_save_buffers, 0},
    {"EMPTY-BUFFERS", w_empty_buffers, 0},
    {"FLUSH", w_flush, 0},
    {"LOAD", w_load, 0},
    {"THRU", w_thru, 0},
    {"LIST", w_list, 0},
    {"SCR", w_scr, 0},
    {"USE", w_use, 0},
    {0, 0, 0}};
