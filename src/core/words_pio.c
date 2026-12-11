/*
 * Words for the RP2040's and RP2350's PIO: programs written in pioasm's
 * syntax between PIO: and ;PIO, and state machines to run them on pins
 * of your choosing.
 *
 *   PIO: square
 *   .side_set 1
 *       nop side 1 [7]
 *       nop side 0 [7]
 *   ;PIO
 *   square PIO-SM VALUE SQ       28 SQ PIO-SIDE-PINS
 *   28 1 TRUE SQ PIO-PINDIRS     100000 SQ PIO-CLOCK     SQ PIO-START
 *
 * SPDX-License-Identifier: MIT
 */
#include <stdio.h>
#include <string.h>
#include "forth.h"
#include "hal.h"
#include "hw.h"
#include "pioasm.h"

static void fail(int code) {
    if (hw_why) forth_throw_msg(code, hw_why);
    forth_throw(code);
}
static void check(int code) {
    if (code) fail(code);
}

static int sm_arg(cell h) {
    if (h < 0 || h >= HW_PIO_SMS || !hw_pio_mine((int)h))
        forth_throw_msg(ERR_RANGE, "that is not a state machine from PIO-SM");
    return (int)h;
}

static const pio_prog_t *prog_arg(cell a) {
    const pio_prog_t *p = (const pio_prog_t *)a;
    if (!in_dict(p) || (a & 3) || p->magic != PIO_PROG_MAGIC)
        forth_throw_msg(ERR_RANGE, "that is not a PIO program (PIO: makes them)");
    return p;
}

static void wait_or_break(void) {
    hal_poll();
    if (vm.break_flag) {
        vm.break_flag = 0;
        forth_throw(ERR_INTERRUPT);
    }
    hw_idle();
}

/* PIO: ( "name" "program" ";PIO" -- )  name: ( -- prog ) */
static void w_pio_colon(void) {
    char *s;
    cell n = parse_name(&s);
    if (n == 0) forth_throw(ERR_ZERO_NAME);
    char name[64];
    if (n > (cell)sizeof name - 1) n = sizeof name - 1;
    memcpy(name, s, (size_t)n);
    static pio_prog_t prog;
    if (pioasm_begin(&prog, name, (int)n)) forth_throw_msg(ERR_HW_PIOASM, pioasm_error());
    for (;;) {
        int used;
        int r = pioasm_line(vm.src + vm.in, (int)(vm.srclen - vm.in), &used);
        if (r < 0) {
            pioasm_abort();
            forth_throw_msg(ERR_HW_PIOASM, pioasm_error());
        }
        if (r == 1) {
            vm.in += used;
            break;
        }
        vm.in = vm.srclen;
        /* typed at the console: each line on a line of its own, as a
         * definition's lines are */
        if (vm.isrc[vm.isp].type == SRC_TERM) forth_cr();
        if (!refill()) {
            pioasm_abort();
            forth_throw_msg(ERR_HW_PIOASM, "the PIO program has no ;PIO at its end");
        }
    }
    if (pioasm_end()) forth_throw_msg(ERR_HW_PIOASM, pioasm_error());
    cell nt = header(name, n, T_DOCREATE);
    link_header(nt, vm.current);
    comma(0);
    memcpy((void *)here(), &prog, sizeof prog);
    allot((cell)sizeof prog);
    align_here();
}

static void show(const char *s) {
    forth_puts(s);
    forth_cr();
}

static void w_dot_pio_code(void) { /* ( prog -- ) */
    const pio_prog_t *p = prog_arg(pop());
    char buf[64];
    snprintf(buf, sizeof buf, "%s: %d instruction%s", p->name, p->len, p->len == 1 ? "" : "s");
    forth_puts(buf);
    if (p->origin >= 0) {
        snprintf(buf, sizeof buf, ", at %d", p->origin);
        forth_puts(buf);
    }
    if (p->side_bits) {
        snprintf(buf, sizeof buf, ", side-set %d%s%s", p->side_bits - (p->side_opt ? 1 : 0), p->side_opt ? " opt" : "",
                 p->side_pindirs ? " pindirs" : "");
        forth_puts(buf);
    }
    if (p->version) forth_puts(", RP2350 only");
    forth_cr();
    /* the settings PIO-SM makes, as the program gave them */
    static const char *const fifo[6] = {"txrx", "tx", "rx", "txput", "txget", "putget"};
    for (int k = 0; k < 2; k++) {
        if (!(p->has & (k ? PIO_HAS_OUT : PIO_HAS_IN))) continue;
        snprintf(buf, sizeof buf, " .%s %d %s %s %d", k ? "out" : "in", k ? p->out_count : p->in_count,
                 (k ? p->out_right : p->in_right) ? "right" : "left", (k ? p->out_auto : p->in_auto) ? "auto" : "manual",
                 k ? p->out_threshold : p->in_threshold);
        show(buf);
    }
    if (p->has & PIO_HAS_SET) {
        snprintf(buf, sizeof buf, " .set %d", p->set_count);
        show(buf);
    }
    if (p->fifo) {
        snprintf(buf, sizeof buf, " .fifo %s", fifo[p->fifo % 6]);
        show(buf);
    }
    if (p->has & PIO_HAS_STATUS) {
        if (p->status_type < 2)
            snprintf(buf, sizeof buf, " .mov_status %s < %d", p->status_type ? "rxfifo" : "txfifo", p->status_n);
        else
            snprintf(buf, sizeof buf, " .mov_status irq %sset %d", p->status_n >= 16 ? "next " : p->status_n >= 8 ? "prev " : "",
                     p->status_n & 7);
        show(buf);
    }
    if (p->has & PIO_HAS_CLOCK) {
        snprintf(buf, sizeof buf, " .clock_div %lu.%04lu", (unsigned long)(p->clkdiv >> 8),
                 (unsigned long)((p->clkdiv & 0xFF) * 10000 / 256));
        show(buf);
    }
    for (int k = 0; k < p->len; k++) {
        snprintf(buf, sizeof buf, "%2d: %04X%s%s", k, p->code[k], k == p->wrap_target ? "  .wrap_target" : "",
                 k == p->wrap ? "  .wrap" : "");
        forth_puts(buf);
        forth_cr();
    }
}

static void w_pio_code(void) { /* ( prog -- addr u ) the 16-bit instructions */
    const pio_prog_t *p = prog_arg(pop());
    push((cell)p->code);
    push(p->len);
}

static void w_pio_sm(void) { /* ( prog -- sm ) */
    const pio_prog_t *p = prog_arg(pop());
    int sm;
    check(hw_pio_claim(p, &sm));
    push(sm);
}
static void w_pio_free(void) { hw_pio_free(sm_arg(pop())); }

static void pins(int role, bool counted) { /* ( base [count] sm -- ) */
    int sm = sm_arg(pop());
    cell count = counted ? pop() : 1;
    cell base = pop();
    if (base < 0 || base > 29 || count < 0 || count > 32) forth_throw_msg(ERR_RANGE, "pins are 0 to 29");
    check(hw_pio_pins(sm, role, (int)base, (int)count));
}
static void w_pio_out_pins(void) { pins(HW_PIO_OUT, true); }
static void w_pio_set_pins(void) { pins(HW_PIO_SET, true); }
static void w_pio_in_pins(void) { pins(HW_PIO_IN, true); }
static void w_pio_side_pins(void) { pins(HW_PIO_SIDE, false); }
static void w_pio_jmp_pin(void) { pins(HW_PIO_JMP, false); }

static void w_pio_pindirs(void) { /* ( base count flag sm -- ) */
    int sm = sm_arg(pop());
    bool out = pop() != 0;
    cell count = pop(), base = pop();
    if (base < 0 || count < 1 || base + count > 30) forth_throw_msg(ERR_RANGE, "pins are 0 to 29");
    check(hw_pio_pindirs(sm, (int)base, (int)count, out));
}
static void w_pio_pins_store(void) { /* ( x base count sm -- ) */
    int sm = sm_arg(pop());
    cell count = pop(), base = pop();
    ucell x = (ucell)pop();
    if (base < 0 || count < 1 || base + count > 30) forth_throw_msg(ERR_RANGE, "pins are 0 to 29");
    check(hw_pio_levels(sm, (int)base, (int)count, (uint32_t)x));
}

static void w_pio_clock(void) { /* ( hz sm -- ) */
    int sm = sm_arg(pop());
    cell hz = pop();
    if (hz < 1) forth_throw(ERR_RANGE);
    check(hw_pio_clock(sm, (uint32_t)hz));
}
static void shift(bool in) { /* ( right? auto? bits sm -- ) */
    int sm = sm_arg(pop());
    cell bits = pop();
    bool autoshift = pop() != 0, right = pop() != 0;
    if (bits < 1 || bits > 32) forth_throw_msg(ERR_RANGE, "1 to 32 bits");
    hw_pio_shift(sm, in, right, autoshift, (int)bits);
}
static void w_pio_out_shift(void) { shift(false); }
static void w_pio_in_shift(void) { shift(true); }
static void w_pio_join(void) { /* ( n sm -- ) */
    int sm = sm_arg(pop());
    cell how = pop();
    if (how < 0 || how > 5) forth_throw_msg(ERR_RANGE, "0 none, 1 TX, 2 RX, 3 txput, 4 txget, 5 putget");
    check(hw_pio_join(sm, (int)how));
}
static void w_pio_status(void) { /* ( type n sm -- ) */
    int sm = sm_arg(pop());
    cell n = pop(), type = pop();
    if (type < 0 || type > 2) forth_throw_msg(ERR_RANGE, "0 TX FIFO below n, 1 RX FIFO below n, 2 IRQ n set");
    if (n < 0 || n > (type == 2 ? 23 : 31)) forth_throw_msg(ERR_RANGE, type == 2 ? "an IRQ is 0 to 7, +8 prev, +16 next" : "a FIFO level is 0 to 31");
    check(hw_pio_status(sm, (int)type, (int)n));
}
static int entry_arg(void) {
    cell n = pop();
    if (n < 0 || n > 3) forth_throw_msg(ERR_RANGE, "the RX FIFO has entries 0 to 3");
    return (int)n;
}
static void w_pio_rxf_fetch(void) { /* ( n sm -- x ) */
    int sm = sm_arg(pop());
    int n = entry_arg();
    uint32_t x;
    check(hw_pio_rxf(sm, n, false, &x));
#if CELL_BITS > 32
    push((cell)(int32_t)x);
#else
    push((cell)x);
#endif
}
static void w_pio_rxf_store(void) { /* ( x n sm -- ) */
    int sm = sm_arg(pop());
    int n = entry_arg();
    uint32_t x = (uint32_t)pop();
    check(hw_pio_rxf(sm, n, true, &x));
}

static void w_pio_start(void) { hw_pio_run(sm_arg(pop()), 1); }
static void w_pio_stop(void) { hw_pio_run(sm_arg(pop()), 0); }
static void w_pio_resume(void) { hw_pio_run(sm_arg(pop()), 2); }

static void w_pio_put(void) { /* ( x sm -- ) */
    int sm = sm_arg(pop());
    ucell x = (ucell)pop();
    while (!hw_pio_room(sm)) wait_or_break();
    hw_pio_put(sm, (uint32_t)x);
}
static void w_pio_get(void) { /* ( sm -- x ) */
    int sm = sm_arg(pop());
    while (!hw_pio_waiting(sm)) wait_or_break();
    uint32_t x = hw_pio_get(sm);
#if CELL_BITS > 32
    push((cell)(int32_t)x);
#else
    push((cell)x);
#endif
}
static void w_pio_put_q(void) { push(FLAG(hw_pio_room(sm_arg(pop())))); }
static void w_pio_get_q(void) { push(hw_pio_waiting(sm_arg(pop()))); }

static void w_pio_exec(void) { /* ( c-addr u sm -- ) */
    int sm = sm_arg(pop());
    cell n = pop();
    const char *s = (const char *)pop();
    uint16_t op;
    int r = pioasm_one(hw_pio_prog(sm), s, (int)n, &op);
    if (r < 0) forth_throw_msg(ERR_HW_PIOASM, pioasm_error());
    if (r > hw_pio_version()) forth_throw_msg(ERR_UNSUPPORTED, "that instruction needs an RP2350's PIO (a Pico 2)");
    hw_pio_exec(sm, op);
}
static void w_pio_pc(void) { push(hw_pio_pc(sm_arg(pop()))); }
static void w_pio_irq(void) { push((cell)hw_pio_irq(sm_arg(pop()))); }
static void w_pio_irq_clear(void) { /* ( u sm -- ) */
    int sm = sm_arg(pop());
    hw_pio_irq_clear(sm, (uint32_t)pop());
}

static void w_dot_pio(void) { hw_pio_show(show); }

const cword_t pio_words[] = {
    {"PIO:", w_pio_colon, 0},
    {"PIO-CODE", w_pio_code, 0},
    {".PIO-CODE", w_dot_pio_code, 0},
    {"PIO-SM", w_pio_sm, 0},
    {"PIO-FREE", w_pio_free, 0},
    {"PIO-OUT-PINS", w_pio_out_pins, 0},
    {"PIO-SET-PINS", w_pio_set_pins, 0},
    {"PIO-IN-PINS", w_pio_in_pins, 0},
    {"PIO-SIDE-PINS", w_pio_side_pins, 0},
    {"PIO-JMP-PIN", w_pio_jmp_pin, 0},
    {"PIO-PINDIRS", w_pio_pindirs, 0},
    {"PIO-PINS!", w_pio_pins_store, 0},
    {"PIO-CLOCK", w_pio_clock, 0},
    {"PIO-OUT-SHIFT", w_pio_out_shift, 0},
    {"PIO-IN-SHIFT", w_pio_in_shift, 0},
    {"PIO-JOIN", w_pio_join, 0},
    {"PIO-STATUS", w_pio_status, 0},
    {"PIO-RXF@", w_pio_rxf_fetch, 0},
    {"PIO-RXF!", w_pio_rxf_store, 0},
    {"PIO-START", w_pio_start, 0},
    {"PIO-STOP", w_pio_stop, 0},
    {"PIO-RESUME", w_pio_resume, 0},
    {"PIO-PUT", w_pio_put, 0},
    {"PIO-GET", w_pio_get, 0},
    {"PIO-PUT?", w_pio_put_q, 0},
    {"PIO-GET?", w_pio_get_q, 0},
    {"PIO-EXEC", w_pio_exec, 0},
    {"PIO-PC@", w_pio_pc, 0},
    {"PIO-IRQ@", w_pio_irq, 0},
    {"PIO-IRQ-CLEAR", w_pio_irq_clear, 0},
    {".PIO", w_dot_pio, 0},
    {NULL, NULL, 0}};
