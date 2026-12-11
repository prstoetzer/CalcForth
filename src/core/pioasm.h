/*
 * A PIO assembler that reads the syntax of the Raspberry Pi SDK's pioasm,
 * so the PIO programs in the SDK and the RP2040 and RP2350 datasheets can be
 * typed or pasted into CalcForth as they are.  pioasm.c assembles; the PIO
 * words are in words_pio.c, and hw_pico.c runs the programs.
 *
 * SPDX-License-Identifier: MIT
 */
#ifndef CALCFORTH_PIOASM_H
#define CALCFORTH_PIOASM_H
#include <stdbool.h>
#include <stdint.h>

#define PIO_PROG_MAGIC 0x50494F32u /* "PIO2": a program made by PIO: */
#define PIO_PROG_NAME 24

/* which of the settings below the program gives */
enum { PIO_HAS_IN = 1, PIO_HAS_OUT = 2, PIO_HAS_SET = 4, PIO_HAS_STATUS = 8, PIO_HAS_CLOCK = 16 };
/* .fifo: as PIO-JOIN numbers them */
enum { PIO_FIFO_TXRX, PIO_FIFO_TX, PIO_FIFO_RX, PIO_FIFO_TXPUT, PIO_FIFO_TXGET, PIO_FIFO_PUTGET };

typedef struct {
    uint32_t magic;
    char name[PIO_PROG_NAME];
    uint16_t code[32];
    uint8_t len;
    int8_t origin;               /* where it must be loaded, or -1 for anywhere */
    uint8_t wrap_target, wrap;   /* from the program's start */
    uint8_t side_bits;           /* side-set bits, the enable bit included: 0-5 */
    uint8_t side_opt, side_pindirs;
    uint8_t version;             /* 1: it needs version 1 of the PIO, an RP2350's */
    /* .in, .out, .set, .fifo, .mov_status and .clock_div, for PIO-SM to set */
    uint8_t has;                 /* PIO_HAS_... */
    uint8_t fifo;                /* PIO_FIFO_... */
    uint8_t in_count, in_right, in_auto, in_threshold;
    uint8_t out_count, out_right, out_auto, out_threshold;
    uint8_t set_count;
    uint8_t status_type, status_n; /* 0 TX FIFO below n, 1 RX FIFO below n, 2 IRQ set */
    uint8_t spare[3];
    uint32_t clkdiv;             /* whole << 8 | 256ths */
} pio_prog_t;

/* A program a line at a time: begin, then each line until pioasm_line
 * returns 1 (it saw ;PIO, and *used says where that ended), then end.
 * Every call returns 0, or -1 with the reason in pioasm_error(). */
int pioasm_begin(pio_prog_t *p, const char *name, int namelen);
int pioasm_line(const char *s, int n, int *used);
int pioasm_end(void);
void pioasm_abort(void);
/* one instruction, for PIO-EXEC; side-set as the program p has it.  It
 * returns 1, not 0, when the instruction needs version 1 of the PIO. */
int pioasm_one(const pio_prog_t *p, const char *s, int n, uint16_t *op);
const char *pioasm_error(void);
#endif
