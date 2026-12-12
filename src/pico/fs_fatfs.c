/*
 * CalcForth file system API on FatFs (SD card), with automatic mounting
 * and card-removal detection.
 *
 * SPDX-License-Identifier: MIT
 */
#include <string.h>
#include <stdio.h>
#include "ff.h"
#include "forth.h"
#include "hal.h"
#include "picocalc.h"

#define NFIL 12
#define NDIR 3

static FATFS fatfs;
static bool mounted;
static bool lent; /* the card is the computer's, as a USB drive: not mounted here meanwhile */
static FIL fils[NFIL];
static bool fil_used[NFIL];
static DIR dirs[NDIR];
static bool dir_used[NDIR];
static char label[16];

static void invalidate_all(void) {
    for (int i = 0; i < NFIL; i++) fil_used[i] = false;
    for (int i = 0; i < NDIR; i++) dir_used[i] = false;
}

int fs_mount(bool m) {
    if (!m) {
        if (mounted) f_mount(NULL, "", 0);
        mounted = false;
        invalidate_all();
        return 0;
    }
    if (mounted) return 0;
    if (lent || !sd_present()) return ERR_NO_MEDIA;
    if (f_mount(&fatfs, "", 1) != FR_OK) return ERR_NO_MEDIA;
    mounted = true;
    label[0] = 0;
    f_getlabel("", label, NULL);
    return 0;
}

bool fs_ready(void) {
    if (mounted && !sd_present()) fs_mount(false);
    if (!mounted) fs_mount(true);
    return mounted;
}

const char *fs_label(void) { return label; }

/* USB-DRIVE: the card goes to the computer (unmounted here, and kept so),
 * or comes back */
void fs_lend(bool to_usb) {
    if (to_usb) {
        fs_mount(false);
        lent = true;
    } else {
        lent = false;
        fs_mount(true);
    }
}

static int map_err(FRESULT r, int dflt) {
    switch (r) {
    case FR_OK: return 0;
    case FR_NO_FILE:
    case FR_NO_PATH: return ERR_NO_FILE;
    case FR_NOT_READY:
    case FR_NO_FILESYSTEM: return ERR_NO_MEDIA;
    default: return dflt;
    }
}

int fs_open(const char *path, int mode, void **h) {
    if (!fs_ready()) return ERR_NO_MEDIA;
    int i;
    for (i = 0; i < NFIL && fil_used[i]; i++) {
    }
    if (i == NFIL) return ERR_OPEN_FILE;
    BYTE m = 0;
    if (mode & FS_READ) m |= FA_READ;
    if (mode & FS_WRITE) m |= FA_WRITE;
    if ((mode & FS_CREATE) && (mode & FS_TRUNC))
        m |= FA_CREATE_ALWAYS;
    else if (mode & FS_CREATE)
        m |= FA_OPEN_ALWAYS;
    else
        m |= FA_OPEN_EXISTING;
    FRESULT r = f_open(&fils[i], path, m);
    if (r != FR_OK) return map_err(r, ERR_OPEN_FILE);
    fil_used[i] = true;
    *h = &fils[i];
    return 0;
}

static bool valid(void *h) {
    FIL *f = h;
    int i = (int)(f - fils);
    return i >= 0 && i < NFIL && fil_used[i];
}

int fs_close(void *h) {
    if (!valid(h)) return ERR_CLOSE_FILE;
    FRESULT r = f_close((FIL *)h);
    fil_used[(FIL *)h - fils] = false;
    return r == FR_OK ? 0 : ERR_CLOSE_FILE;
}

int fs_read(void *h, void *buf, uint32_t n, uint32_t *got) {
    UINT g = 0;
    *got = 0;
    if (!valid(h)) return ERR_READ_FILE;
    FRESULT r = f_read((FIL *)h, buf, n, &g);
    *got = g;
    return r == FR_OK ? 0 : ERR_READ_FILE;
}

int fs_write(void *h, const void *buf, uint32_t n, uint32_t *put) {
    UINT p = 0;
    *put = 0;
    if (!valid(h)) return ERR_WRITE_FILE;
    FRESULT r = f_write((FIL *)h, buf, n, &p);
    *put = p;
    return r == FR_OK ? 0 : ERR_WRITE_FILE;
}

int fs_seek(void *h, uint64_t pos) {
    if (!valid(h)) return ERR_REPOSITION_FILE;
    return f_lseek((FIL *)h, (FSIZE_t)pos) == FR_OK ? 0 : ERR_REPOSITION_FILE;
}

uint64_t fs_tell(void *h) { return valid(h) ? f_tell((FIL *)h) : 0; }
uint64_t fs_size(void *h) { return valid(h) ? f_size((FIL *)h) : 0; }

int fs_truncate(void *h, uint64_t size) {
    if (!valid(h)) return ERR_RESIZE_FILE;
    FIL *f = h;
    FSIZE_t pos = f_tell(f);
    FRESULT r;
    if (size <= f_size(f)) {
        r = f_lseek(f, (FSIZE_t)size);
        if (r == FR_OK) r = f_truncate(f);
    } else {
        /* extend with zeros */
        static const uint8_t zero[64];
        r = f_lseek(f, f_size(f));
        while (r == FR_OK && f_size(f) < size) {
            UINT n = (UINT)(size - f_size(f) > sizeof zero ? sizeof zero : size - f_size(f)), w;
            r = f_write(f, zero, n, &w);
            if (w != n) r = FR_DISK_ERR;
        }
    }
    if (pos > size) pos = (FSIZE_t)size;
    f_lseek(f, pos);
    return r == FR_OK ? 0 : ERR_RESIZE_FILE;
}

int fs_flush(void *h) {
    if (!valid(h)) return ERR_FLUSH_FILE;
    return f_sync((FIL *)h) == FR_OK ? 0 : ERR_FLUSH_FILE;
}

int fs_delete(const char *path) {
    if (!fs_ready()) return ERR_NO_MEDIA;
    return f_unlink(path) == FR_OK ? 0 : ERR_DELETE_FILE;
}

int fs_rename(const char *a, const char *b) {
    if (!fs_ready()) return ERR_NO_MEDIA;
    return f_rename(a, b) == FR_OK ? 0 : ERR_RENAME_FILE;
}

static bool is_root(const char *p) {
    return !strcmp(p, "/") || !strcmp(p, "") || !strcmp(p, "0:") || !strcmp(p, "0:/");
}

int fs_stat(const char *path, fs_stat_t *st) {
    memset(st, 0, sizeof *st);
    if (!fs_ready()) return ERR_NO_MEDIA;
    if (is_root(path) || !strcmp(path, ".")) {
        st->exists = st->is_dir = true;
        return 0;
    }
    FILINFO fi;
    FRESULT r = f_stat(path, &fi);
    if (r == FR_NO_FILE || r == FR_NO_PATH || r == FR_INVALID_NAME) return 0;
    if (r != FR_OK) return ERR_FILE_STATUS;
    st->exists = true;
    st->is_dir = (fi.fattrib & AM_DIR) != 0;
    st->size = fi.fsize;
    st->mtime = ((uint32_t)fi.fdate << 16) | fi.ftime;
    return 0;
}

int fs_mkdir(const char *p) {
    if (!fs_ready()) return ERR_NO_MEDIA;
    return f_mkdir(p) == FR_OK ? 0 : ERR_FILE_IO;
}
int fs_rmdir(const char *p) {
    if (!fs_ready()) return ERR_NO_MEDIA;
    return f_unlink(p) == FR_OK ? 0 : ERR_FILE_IO;
}
int fs_chdir(const char *p) {
    if (!fs_ready()) return ERR_NO_MEDIA;
    return f_chdir(p) == FR_OK ? 0 : ERR_FILE_IO;
}
int fs_getcwd(char *b, int n) {
    if (!fs_ready()) return ERR_NO_MEDIA;
    return f_getcwd(b, (UINT)n) == FR_OK ? 0 : ERR_FILE_IO;
}
int fs_free(uint64_t *fr, uint64_t *tot) {
    FATFS *fs;
    DWORD ncl;
    if (!fs_ready()) return ERR_NO_MEDIA;
    if (f_getfree("", &ncl, &fs) != FR_OK) return ERR_FILE_IO;
    *fr = (uint64_t)ncl * fs->csize * 512;
    *tot = (uint64_t)(fs->n_fatent - 2) * fs->csize * 512;
    return 0;
}

void *fs_opendir(const char *path) {
    if (!fs_ready()) return NULL;
    for (int i = 0; i < NDIR; i++)
        if (!dir_used[i]) {
            if (f_opendir(&dirs[i], path) != FR_OK) return NULL;
            dir_used[i] = true;
            return &dirs[i];
        }
    return NULL;
}

bool fs_readdir(void *d, fs_dirent_t *e) {
    FILINFO fi;
    if (f_readdir((DIR *)d, &fi) != FR_OK || fi.fname[0] == 0) return false;
    snprintf(e->name, sizeof e->name, "%s", fi.fname);
    e->is_dir = (fi.fattrib & AM_DIR) != 0;
    e->size = fi.fsize;
    e->mtime = ((uint32_t)fi.fdate << 16) | fi.ftime;
    return true;
}

void fs_closedir(void *d) {
    int i = (int)((DIR *)d - dirs);
    if (i >= 0 && i < NDIR && dir_used[i]) {
        f_closedir((DIR *)d);
        dir_used[i] = false;
    }
}
