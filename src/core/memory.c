/*
 * CalcForth heap for ALLOCATE / FREE / RESIZE and internal buffers.
 * First-fit allocator with an address-ordered free list and coalescing.
 *
 * SPDX-License-Identifier: MIT
 */
#include "forth.h"

#define MAGIC 0xA110C8EDu
#define ALIGNMENT 8

typedef struct blk {
    size_t size;      /* total size including header */
    uint32_t magic;   /* MAGIC when allocated */
    uint32_t pad;
    struct blk *next; /* free list link (free blocks only) */
} blk_t;

#define HDR ((size_t)16) /* keeps user pointers 8-byte aligned on 32 and 64 bit */
#define MIN_BLOCK (sizeof(blk_t) + ALIGNMENT)

static uint8_t *heap_lo, *heap_hi;
static blk_t *free_list;

void heap_init(void *mem, size_t size) {
    uint8_t *p = (uint8_t *)ALIGN_UP(mem, ALIGNMENT);
    size -= (size_t)(p - (uint8_t *)mem);
    size &= ~(size_t)(ALIGNMENT - 1);
    heap_lo = p;
    heap_hi = p + size;
    free_list = (blk_t *)p;
    free_list->size = size;
    free_list->magic = 0;
    free_list->next = NULL;
}

bool heap_owns(void *p) {
    uint8_t *b = (uint8_t *)p - HDR;
    if (b < heap_lo || b >= heap_hi || ((uintptr_t)p & (ALIGNMENT - 1))) return false;
    return ((blk_t *)b)->magic == MAGIC;
}

void *heap_alloc(size_t n) {
    size_t need = ALIGN_UP(n + HDR, ALIGNMENT);
    if (need < MIN_BLOCK) need = MIN_BLOCK;
    if (n > (size_t)(heap_hi - heap_lo)) return NULL;
    blk_t **pp = &free_list;
    while (*pp) {
        blk_t *b = *pp;
        if (b->size >= need) {
            if (b->size - need >= MIN_BLOCK) {
                blk_t *rest = (blk_t *)((uint8_t *)b + need);
                rest->size = b->size - need;
                rest->magic = 0;
                rest->next = b->next;
                *pp = rest;
                b->size = need;
            } else {
                *pp = b->next;
            }
            b->magic = MAGIC;
            return (uint8_t *)b + HDR;
        }
        pp = &b->next;
    }
    return NULL;
}

void heap_free(void *p) {
    if (!p) return;
    if (!heap_owns(p)) return;
    blk_t *b = (blk_t *)((uint8_t *)p - HDR);
    b->magic = 0;
    blk_t *prev = NULL, *cur = free_list;
    while (cur && cur < b) {
        prev = cur;
        cur = cur->next;
    }
    b->next = cur;
    if (prev)
        prev->next = b;
    else
        free_list = b;
    if (cur && (uint8_t *)b + b->size == (uint8_t *)cur) {
        b->size += cur->size;
        b->next = cur->next;
    }
    if (prev && (uint8_t *)prev + prev->size == (uint8_t *)b) {
        prev->size += b->size;
        prev->next = b->next;
    }
}

void *heap_resize(void *p, size_t n) {
    if (!p) return heap_alloc(n);
    if (!heap_owns(p)) return NULL;
    blk_t *b = (blk_t *)((uint8_t *)p - HDR);
    size_t need = ALIGN_UP(n + HDR, ALIGNMENT);
    if (need < MIN_BLOCK) need = MIN_BLOCK;
    if (need <= b->size) return p;
    /* try to grow into a following free block */
    blk_t **pp = &free_list;
    while (*pp && *pp < b) pp = &(*pp)->next;
    blk_t *nx = *pp;
    if (nx && (uint8_t *)b + b->size == (uint8_t *)nx && b->size + nx->size >= need) {
        size_t total = b->size + nx->size;
        if (total - need >= MIN_BLOCK) {
            blk_t *rest = (blk_t *)((uint8_t *)b + need);
            rest->size = total - need;
            rest->magic = 0;
            rest->next = nx->next;
            *pp = rest;
            b->size = need;
        } else {
            *pp = nx->next;
            b->size = total;
        }
        return p;
    }
    void *q = heap_alloc(n);
    if (!q) return NULL;
    memcpy(q, p, b->size - HDR);
    heap_free(p);
    return q;
}

size_t heap_free_bytes(void) {
    size_t t = 0;
    for (blk_t *b = free_list; b; b = b->next) t += b->size - HDR;
    return t;
}

size_t heap_largest(void) {
    size_t m = 0;
    for (blk_t *b = free_list; b; b = b->next)
        if (b->size - HDR > m) m = b->size - HDR;
    return m;
}

static void w_allocate(void) {
    cell n = pop();
    void *p = n < 0 ? NULL : heap_alloc((size_t)n);
    push((cell)p);
    push(p ? 0 : ERR_ALLOCATE);
}

static void w_free(void) {
    void *p = (void *)pop();
    if (!heap_owns(p)) {
        push(ERR_FREE);
        return;
    }
    heap_free(p);
    push(0);
}

static void w_resize(void) {
    cell n = pop();
    void *p = (void *)pop();
    if (p && !heap_owns(p)) {
        push((cell)p);
        push(ERR_RESIZE);
        return;
    }
    void *q = n < 0 ? NULL : heap_resize(p, (size_t)n);
    if (!q) {
        push((cell)p);
        push(ERR_RESIZE);
    } else {
        push((cell)q);
        push(0);
    }
}

static void w_heap_unused(void) { push((cell)heap_free_bytes()); }

const cword_t memory_words[] = {
    {"ALLOCATE", w_allocate, 0},
    {"FREE", w_free, 0},
    {"RESIZE", w_resize, 0},
    {"HEAP-UNUSED", w_heap_unused, 0},
    {0, 0, 0}};
