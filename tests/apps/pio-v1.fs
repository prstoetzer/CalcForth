\ PIO version 1 (the RP2350's additions) and the directives that set a
\ state machine up, assembled on a host build.  run.sh compares what
\ .PIO-CODE lists with pio-v1.txt.  The Raspberry Pi SDK's pioasm (2.3.1,
\ -o json) gives the same instructions, wrap and settings for each.
PIO: v1a
.pio_version 1
.in 8 left 16
.out 4 right manual 24
.set 3
.fifo txget
.mov_status rxfifo < 2
.clock_div 2.5
    mov osr, rxfifo[y]
    mov osr, rxfifo[3]
    wait 1 jmppin
    wait 0 jmppin + 2
    irq next wait 1
    irq prev clear 2
    irq 3 rel
    wait 1 irq next, 4
    wait 0 irq prev 5
    mov pindirs, ~x
    set pins, ((1 << 2) | 1)
    set x, (::0x40000000)
    nop
;PIO
v1a .PIO-CODE

PIO: v1b
.pio_version rp2350
.fifo txput
.mov_status irq next set 3
    mov rxfifo[y], isr
    mov rxfifo[7], isr
;PIO
v1b .PIO-CODE

\ no .pio_version: this one needs nothing new, so an RP2040 can run it
PIO: v1c
.mov_status txfifo < 5
.in 32 right auto 8
    set x, (2 + 3 * 2)
    set y, (1 + 2 << 2)
    set pindirs, (6 & 3 | 8)
    push iffull noblock
;PIO
v1c .PIO-CODE

\ no .pio_version either, but mov rxfifo[] makes it version 1
PIO: v1d
.mov_status irq prev set 6
.fifo putget
    mov rxfifo[0], isr
    mov osr, rxfifo[1]
;PIO
v1d .PIO-CODE

PIO: v0
.pio_version 0
.fifo rx
    wait 1 irq 2 rel
    irq clear 7 rel
    in pins, 32
;PIO
v0 .PIO-CODE

\ HSYNC and hsync are two names, as in pioasm; ONE and ZERO are 1 and 0
PIO: names
.define HSYNC 1
.side_set 2
public hsync:
    jmp x--, hsync side HSYNC
    set x, ONE side ZERO
;PIO
names .PIO-CODE
