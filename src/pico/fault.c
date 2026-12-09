/*
 * HardFault recovery: a bad address (unaligned access, unmapped memory)
 * in Forth code becomes THROW -9 instead of hanging the calculator.
 * Faults inside interrupt handlers still reboot through the watchdog.
 *
 * SPDX-License-Identifier: MIT
 */
#include "pico/stdlib.h"
#include "hardware/watchdog.h"
#include "forth.h"
#include "picocalc.h"

static volatile bool armed, recovering;

static void __attribute__((noinline, used)) fault_recover(void) {
    recovering = false;
    forth_throw(ERR_BAD_ADDR);
}

void __attribute__((used)) hardfault_c(uint32_t *frame) {
    uint32_t xpsr = frame[7];
    bool stack_ok = (uint8_t *)frame > vm.cstack_limit;
    if (armed && !recovering && stack_ok && (xpsr & 0x1FF) == 0 && vm.catch_top) {
        recovering = true;
        frame[6] = (uint32_t)(uintptr_t)fault_recover & ~1u; /* return address */
        frame[7] = 0x01000000u;                              /* Thumb state */
        return;
    }
    kbd_quiesce();
    pico_save_time();
    watchdog_reboot(0, 0, 10);
    for (;;) tight_loop_contents();
}

void __attribute__((naked)) isr_hardfault(void) {
    __asm volatile(
        "movs r0, #4        \n"
        "mov  r1, lr        \n"
        "tst  r0, r1        \n"
        "beq  1f            \n"
        "mrs  r0, psp       \n"
        "b    2f            \n"
        "1:                 \n"
        "mrs  r0, msp       \n"
        "2:                 \n"
        "ldr  r2, =hardfault_c \n"
        "bx   r2            \n"
        ".ltorg             \n");
}

void fault_init(void) { armed = true; }
