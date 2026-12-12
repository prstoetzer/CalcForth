/*
 * CalcForth String word set and string utilities.
 *
 * SPDX-License-Identifier: MIT
 */
#include "forth.h"

static void w_compare(void) {
    cell n2 = pop();
    const uint8_t *s2 = (const uint8_t *)pop();
    cell n1 = pop();
    const uint8_t *s1 = (const uint8_t *)pop();
    cell n = n1 < n2 ? n1 : n2;
    for (cell i = 0; i < n; i++) {
        if (s1[i] != s2[i]) {
            push(s1[i] < s2[i] ? -1 : 1);
            return;
        }
    }
    push(n1 == n2 ? 0 : (n1 < n2 ? -1 : 1));
}

static void w_search(void) {
    cell n2 = pop();
    const char *s2 = (const char *)pop();
    cell n1 = pop();
    const char *s1 = (const char *)pop();
    if (n1 < 0) n1 = 0;   /* a negative length is taken as empty, as FILL and TYPE take it */
    if (n2 <= 0) {
        push((cell)s1);
        push(n1);
        push(FTRUE);
        return;
    }
    for (cell i = 0; i + n2 <= n1; i++) {
        if (memcmp(s1 + i, s2, (size_t)n2) == 0) {
            push((cell)(s1 + i));
            push(n1 - i);
            push(FTRUE);
            return;
        }
    }
    push((cell)s1);
    push(n1);
    push(FFALSE);
}

static void w_slash_string(void) {
    cell k = pop();
    cell n = pop();
    cell a = pop();
    push(a + k);
    push(n - k);
}

static void w_minus_trailing(void) {
    cell n = pop();
    const char *s = (const char *)peek();
    while (n > 0 && s[n - 1] == ' ') n--;
    push(n);
}

static void w_minus_leading(void) {
    cell n = pop();
    const char *s = (const char *)pop();
    while (n > 0 && *s == ' ') s++, n--;
    push((cell)s);
    push(n);
}

static void w_blank(void) {
    cell n = pop();
    void *p = (void *)pop();
    if (n > 0) memset(p, ' ', (size_t)n);
}

static void w_upper(void) {
    cell n = pop();
    char *s = (char *)pop();
    for (cell i = 0; i < n; i++) s[i] = (char)upcase((unsigned char)s[i]);
}

static void w_lower(void) {
    cell n = pop();
    char *s = (char *)pop();
    for (cell i = 0; i < n; i++)
        if (s[i] >= 'A' && s[i] <= 'Z') s[i] += 32;
}

static void w_place(void) {
    uint8_t *dst = (uint8_t *)pop();
    cell n = pop();
    const char *s = (const char *)pop();
    if (n < 0) n = 0;
    if (n > 255) n = 255;
    if (n) memmove(dst + 1, s, (size_t)n);
    dst[0] = (uint8_t)n;
}

static void w_plus_place(void) {
    uint8_t *dst = (uint8_t *)pop();
    cell n = pop();
    const char *s = (const char *)pop();
    if (n < 0) n = 0;
    if (dst[0] + n > 255) n = 255 - dst[0];
    if (n) memmove(dst + 1 + dst[0], s, (size_t)n);
    dst[0] = (uint8_t)(dst[0] + n);
}

static void w_s_equal(void) {
    cell n2 = pop();
    const char *s2 = (const char *)pop();
    cell n1 = pop();
    const char *s1 = (const char *)pop();
    push(FLAG(n1 == n2 && (n1 <= 0 || memcmp(s1, s2, (size_t)n1) == 0)));
}

static void w_s_equal_i(void) {
    cell n2 = pop();
    const char *s2 = (const char *)pop();
    cell n1 = pop();
    const char *s1 = (const char *)pop();
    push(FLAG(name_eq(s1, n1, s2, n2)));
}

/* ---------------- substitutions ---------------- */
typedef struct subst {
    struct subst *next;
    cell nlen, tlen;
    char data[];
} subst_t;
static subst_t *substs;

static subst_t *find_subst(const char *name, cell n) {
    for (subst_t *s = substs; s; s = s->next)
        if (name_eq(s->data, s->nlen, name, n)) return s;
    return NULL;
}

static void w_replaces(void) {
    cell nn = pop();
    const char *name = (const char *)pop();
    cell tn = pop();
    const char *text = (const char *)pop();
    if (nn < 0) nn = 0;
    if (tn < 0) tn = 0;
    subst_t **pp = &substs;
    while (*pp) {
        if (name_eq((*pp)->data, (*pp)->nlen, name, nn)) {
            subst_t *old = *pp;
            *pp = old->next;
            heap_free(old);
            break;
        }
        pp = &(*pp)->next;
    }
    subst_t *s = heap_alloc(sizeof(subst_t) + (size_t)nn + (size_t)tn);
    if (!s) forth_throw(ERR_REPLACES);
    s->nlen = nn;
    s->tlen = tn;
    memcpy(s->data, name, (size_t)nn);
    memcpy(s->data + nn, text, (size_t)tn);
    s->next = substs;
    substs = s;
}

static void w_substitute(void) {
    cell max = pop();
    char *dst = (char *)pop();
    cell n = pop();
    const char *src = (const char *)pop();
    char *tmp = heap_alloc((size_t)(max > 0 ? max : 1));
    if (!tmp) forth_throw(ERR_SUBSTITUTE);
    cell out = 0, count = 0;
    bool overflow = false;
#define OUT(c)                     \
    do {                           \
        if (out < max)             \
            tmp[out++] = (c);      \
        else                       \
            overflow = true;       \
    } while (0)
    for (cell i = 0; i < n; i++) {
        char c = src[i];
        if (c != '%') {
            OUT(c);
            continue;
        }
        if (i + 1 < n && src[i + 1] == '%') {
            OUT('%');
            i++;
            continue;
        }
        cell j = i + 1;
        while (j < n && src[j] != '%') j++;
        if (j >= n) { /* no closing %: copy literally */
            OUT('%');
            continue;
        }
        subst_t *s = find_subst(src + i + 1, j - i - 1);
        if (s) {
            for (cell k = 0; k < s->tlen; k++) OUT(s->data[s->nlen + k]);
            count++;
        } else {
            for (cell k = i; k <= j; k++) OUT(src[k]);
        }
        i = j;
    }
#undef OUT
    memcpy(dst, tmp, (size_t)out);
    heap_free(tmp);
    push((cell)dst);
    push(out);
    push(overflow ? ERR_SUBSTITUTE : count);
}

static void w_unescape(void) {
    char *dst = (char *)pop();
    cell n = pop();
    const char *src = (const char *)pop();
    cell k = 0;
    /* count first so overlapping buffers work when dst >= src */
    char *tmp = heap_alloc((size_t)(2 * n + 1));
    if (!tmp) forth_throw(ERR_ALLOCATE);
    for (cell i = 0; i < n; i++) {
        tmp[k++] = src[i];
        if (src[i] == '%') tmp[k++] = '%';
    }
    memmove(dst, tmp, (size_t)k);
    heap_free(tmp);
    push((cell)dst);
    push(k);
}

const cword_t string_words[] = {
    {"COMPARE", w_compare, 0},
    {"SEARCH", w_search, 0},
    {"/STRING", w_slash_string, 0},
    {"-TRAILING", w_minus_trailing, 0},
    {"-LEADING", w_minus_leading, 0},
    {"BLANK", w_blank, 0},
    {"UPPER", w_upper, 0},
    {"LOWER", w_lower, 0},
    {"PLACE", w_place, 0},
    {"+PLACE", w_plus_place, 0},
    {"S=", w_s_equal, 0},
    {"S=I", w_s_equal_i, 0},
    {"REPLACES", w_replaces, 0},
    {"SUBSTITUTE", w_substitute, 0},
    {"UNESCAPE", w_unescape, 0},
    {0, 0, 0}};
