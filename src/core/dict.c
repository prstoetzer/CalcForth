/*
 * CalcForth dictionary: headers, hashed wordlists, lookup.
 *
 * SPDX-License-Identifier: MIT
 */
#include "forth.h"

/* every word written in C has a slot: about 630 on an RP2040, and Wi-Fi,
 * SSH and Bluetooth bring a Pico 2 W's to over 700 */
#if defined(PICO_RP2040) && PICO_RP2040
cfunc_t cfunc_table[704];
#else
cfunc_t cfunc_table[960];
#endif
int cword_count;
int cword_slots(void) { return (int)(sizeof cfunc_table / sizeof cfunc_table[0]); }

int upcase(int c) { return (c >= 'a' && c <= 'z') ? c - 32 : c; }

bool in_dict(const void *p) {
    return (const uint8_t *)p >= vm.dict && (const uint8_t *)p < vm.dict_end;
}

unsigned name_hash(const char *s, cell len) {
    unsigned h = 2166136261u;
    for (cell i = 0; i < len; i++) {
        h ^= (unsigned)upcase((unsigned char)s[i]);
        h *= 16777619u;
    }
    return (h ^ (h >> 15)) & (NBUCKETS - 1);
}

bool name_eq(const char *a, cell alen, const char *b, cell blen) {
    if (alen != blen) return false;
    for (cell i = 0; i < alen; i++)
        if (upcase((unsigned char)a[i]) != upcase((unsigned char)b[i])) return false;
    return true;
}

cell here(void) { return (cell)vm.here; }

static void need_space(cell n) {
    if (vm.here + n > vm.dict_end || vm.here + n < vm.dict) forth_throw(ERR_DICT_OVER);
}

void comma(cell x) {
    align_here();
    need_space(CELLSZ);
    *(cell *)vm.here = x;
    vm.here += CELLSZ;
}

void ccomma(uint8_t c) {
    need_space(1);
    *vm.here++ = c;
}

void align_here(void) {
    uint8_t *p = (uint8_t *)ALIGN_UP(vm.here, CELLSZ);
    if (p > vm.dict_end) forth_throw(ERR_DICT_OVER);
    while (vm.here < p) *vm.here++ = 0;
}

void allot(cell n) {
    need_space(n);
    vm.here += n;
}

/* Create a header (unlinked).  Returns the nt.  The code field is laid
 * down with the given token. */
cell header(const char *name, cell len, cell token) {
    if (len > NAME_MAX_LEN) forth_throw(ERR_NAME_LONG);
    align_here();
    cell total = (cell)ALIGN_UP(len + 2, CELLSZ);
    need_space(total + 3 * CELLSZ);
    vm.def_start = (cell)vm.here;
    cell pad = total - (len + 2);
    while (pad-- > 0) *vm.here++ = 0;
    memcpy(vm.here, name, (size_t)len);
    vm.here += len;
    *vm.here++ = 0;               /* flags */
    *vm.here++ = (uint8_t)len;    /* length */
    cell nt = (cell)vm.here;
    *(cell *)vm.here = 0;         /* link */
    vm.here += CELLSZ;
    *(cell *)vm.here = token;     /* code field */
    vm.here += CELLSZ;
    vm.latest = nt;
    vm.latest_xt = nt_to_xt(nt);
    return nt;
}

void link_header(cell nt, wordlist_t *wl) {
    unsigned h = name_hash(nt_name(nt), nt_len(nt));
    *(cell *)nt = wl->heads[h];
    wl->heads[h] = nt;
}

cell make_prim(const char *name, int tok, uint8_t flags) {
    cell nt = header(name, (cell)strlen(name), tok);
    *nt_flags_ptr(nt) |= flags;
    link_header(nt, vm.current);
    return nt;
}

cell make_cword(const char *name, cfunc_t fn, uint8_t flags) {
    if (cword_count >= (int)(sizeof cfunc_table / sizeof cfunc_table[0])) forth_throw(ERR_DICT_OVER);
    cfunc_table[cword_count] = fn;
    cell nt = header(name, (cell)strlen(name), T_CFUNC);
    comma(cword_count++);
    *nt_flags_ptr(nt) |= flags;
    link_header(nt, vm.current);
    return nt;
}



void register_cwords(const cword_t *tab) {
    for (; tab->name; tab++) make_cword(tab->name, tab->fn, tab->flags);
}

cell find_in(wordlist_t *wl, const char *name, cell len) {
    cell nt = wl->heads[name_hash(name, len)];
    while (nt) {
        uint8_t fl = nt_flags(nt);
        if (!(fl & F_HIDDEN) && name_eq(nt_name(nt), nt_len(nt), name, len)) return nt;
        nt = nt_link(nt);
    }
    return 0;
}

/* The words that put the search order right are found whatever the search
 * order holds, so that a vocabulary name typed on its own (which replaces
 * FORTH at the top of the order) or 0 SET-ORDER can always be undone. */
static const char *const root_names[] = {
    "FORTH", "ONLY", "ALSO", "PREVIOUS", "DEFINITIONS", "ORDER", "WORDS",
    "FORTH-WORDLIST", "GET-ORDER", "SET-ORDER", NULL};

static bool is_root_name(const char *name, cell len) {
    for (int i = 0; root_names[i]; i++)
        if (name_eq(root_names[i], (cell)strlen(root_names[i]), name, len)) return true;
    return false;
}

cell find_name(const char *name, cell len) {
    bool forth_in_order = false;
    for (int i = 0; i < vm.norder; i++) {
        cell nt = find_in(vm.order[i], name, len);
        if (nt) return nt;
        if (vm.order[i] == vm.forth_wl) forth_in_order = true;
    }
    if (!forth_in_order && is_root_name(name, len)) return find_in(vm.forth_wl, name, len);
    return 0;
}

cell find_xt_name(const char *name) {
    cell len = (cell)strlen(name);
    for (wordlist_t *wl = vm.wordlists; wl; wl = wl->link) {
        cell nt = find_in(wl, name, len);
        if (nt) return nt_to_xt(nt);
    }
    return 0;
}

wordlist_t *new_wordlist(const char *cname) {
    align_here();
    wordlist_t *wl = (wordlist_t *)vm.here;
    allot(sizeof(wordlist_t));
    memset(wl, 0, sizeof *wl);
    wl->cname = cname;
    wl->link = vm.wordlists;
    vm.wordlists = wl;
    return wl;
}

void hide_latest(void) {
    if (vm.latest) *nt_flags_ptr(vm.latest) |= F_HIDDEN;
}

void reveal(void) {
    if (vm.latest) *nt_flags_ptr(vm.latest) &= (uint8_t)~F_HIDDEN;
}

/* Name token for an xt, or 0 for nameless (:NONAME) definitions. */
cell xt_to_name(cell xt) {
    if (!in_dict((void *)xt) || (xt & (CELLSZ - 1))) return 0;
    cell nt = xt_to_nt(xt);
    if ((uint8_t *)nt - 2 < vm.dict) return 0;
    if (nt_len(nt) == 0) return 0;
    return nt;
}

/* Visit the words of a wordlist, newest first.  The callback returns
 * false to stop.  Returns the nt that stopped the walk, or 0. */
cell traverse_wordlist(wordlist_t *wl, bool (*fn)(cell nt, void *ctx), void *ctx) {
    cell cur[NBUCKETS];
    memcpy(cur, wl->heads, sizeof cur);
    for (;;) {
        int best = -1;
        for (int i = 0; i < NBUCKETS; i++)
            if (cur[i] && (best < 0 || (ucell)cur[i] > (ucell)cur[best])) best = i;
        if (best < 0) return 0;
        cell nt = cur[best];
        cur[best] = nt_link(nt);
        if (nt_flags(nt) & F_HIDDEN) continue;
        if (!fn(nt, ctx)) return nt;
    }
}

/* Restore the dictionary to the state when HERE was here_addr
 * (used by MARKER and FORGET). */
void marker_restore(cell here_addr, wordlist_t *cur, int norder, wordlist_t **order) {
    rshadow_reset(); /* no shadow may point into the code that goes */
    wordlist_t **pp = &vm.wordlists;
    while (*pp) {
        if ((cell)*pp >= here_addr)
            *pp = (*pp)->link;
        else
            pp = &(*pp)->link;
    }
    for (wordlist_t *wl = vm.wordlists; wl; wl = wl->link)
        for (int i = 0; i < NBUCKETS; i++)
            while (wl->heads[i] && wl->heads[i] >= here_addr) wl->heads[i] = nt_link(wl->heads[i]);
    vm.here = (uint8_t *)here_addr;
    /* find newest remaining word for LATEST */
    cell best = 0;
    for (wordlist_t *wl = vm.wordlists; wl; wl = wl->link)
        for (int i = 0; i < NBUCKETS; i++)
            if ((ucell)wl->heads[i] > (ucell)best) best = wl->heads[i];
    vm.latest = best;
    vm.latest_xt = best ? nt_to_xt(best) : 0;
    if (cur && (cell)cur < here_addr) vm.current = cur;
    if (order) {
        int n = 0;
        for (int i = 0; i < norder; i++)
            if ((cell)order[i] < here_addr || !in_dict(order[i])) vm.order[n++] = order[i];
        vm.norder = n;
    }
    if ((cell)vm.current >= here_addr && in_dict(vm.current)) vm.current = vm.forth_wl;
    if (vm.norder == 0) vm.order[vm.norder++] = vm.forth_wl;
}

void dict_init(uint8_t *mem, size_t size) {
    vm.dict = mem;
    vm.dict_end = mem + size;
    vm.here = mem;
    vm.latest = 0;
    vm.latest_xt = 0;
    vm.wordlists = NULL;
    cword_count = 0;
    vm.forth_wl = new_wordlist("FORTH");
    vm.internals_wl = new_wordlist("INTERNALS");
    vm.current = vm.forth_wl;
    vm.order[0] = vm.forth_wl;
    vm.norder = 1;
}
