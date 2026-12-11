\ hardware.fs -- checks of the hardware words (words_hw.c, words_pio.c and
\ the PIO assembler, pioasm.c) on a host build, where hw_host.c stands in
\ for the PicoCalc: a UART hears what it sends, an I2C memory answers at
\ $50, SPI's MISO follows MOSI, and PIO programs assemble but do not run.
\ The PIO programs' instructions are compared with what the Raspberry Pi
\ SDK's pioasm makes of the same text.
\ From the repository root:   tests/apps/run.sh build/host32/calcforth

REQUIRE apps/lib/require.fs
INCLUDE tests/apps/harness.fs
DECIMAL

\ the error a word gives, its arguments dropped (it leaves nothing when it works)
: ERR1 ( x xt -- code )  CATCH DUP IF NIP THEN ;
: ERR2 ( x1 x2 xt -- code )  CATCH DUP IF NIP NIP THEN ;
: ERR3 ( x1 x2 x3 xt -- code )  CATCH DUP IF >R 2DROP DROP R> THEN ;
: ERR4 ( x1 x2 x3 x4 xt -- code )  CATCH DUP IF >R 2DROP 2DROP R> THEN ;
: ERR5 ( x1 x2 x3 x4 x5 xt -- code )  CATCH DUP IF >R 2DROP 2DROP DROP R> THEN ;
: ADC-ERR ( ch -- code )  ['] ADC@ CATCH NIP ;

\ ---------------------------------------------------------------- pins
10 ' PIN-OUTPUT ERR1 -353 = S" PIN-OUTPUT refuses the screen's GP10" CHECK
TRUE 16 ' PIN! ERR2 -353 = S" PIN! refuses the SD card's GP16" CHECK
0 ' PIN-INPUT ERR1 -353 = S" PIN-INPUT refuses the console's GP0" CHECK
21 ' PIN-PULLUP ERR1 -353 = S" PIN-PULLUP refuses the PSRAM's GP21" CHECK
30 ' PIN-OUTPUT ERR1 -11 = S" there is no GP30" CHECK
10 PIN@ DROP TRUE S" PIN@ reads any pin" CHECK
4 PIN-OUTPUT TRUE 4 PIN! 4 PIN@  FALSE 4 PIN! 4 PIN@ 0= AND S" GP4 is free" CHECK
25 ' PIN-OUTPUT ERR1 0= S" GP25, the Pico's LED, is free" CHECK
0 ADC-ERR -353 = S" ADC 0 (GP26) would stop the sound" CHECK
1 ADC-ERR -353 = S" ADC 1 (GP27) would stop the sound" CHECK
2 ADC-ERR 0= S" ADC 2 is GP28, free" CHECK
3 ADC-ERR 0= S" ADC 3 measures VSYS" CHECK
4 ADC-ERR 0= S" ADC 4 is the temperature sensor" CHECK

\ ---------------------------------------------------------------- UARTs
9600 28 28 UART-OPEN THROW VALUE U1
S" CI-V" U1 WRITE-FILE THROW
U1 UART-AVAILABLE 4 = S" a one-wire port hears what it sends" CHECK
PAD 10 U1 READ-FILE THROW PAD SWAP S" CI-V" S" what it heard" CHECK$
65 U1 UART-EMIT U1 UART-KEY 65 = S" UART-EMIT and UART-KEY" CHECK
U1 UART-BAUD@ 9600 = S" UART-BAUD@" CHECK
8 2 1 U1 ' UART-FORMAT ERR4 -21 = S" a PIO port is 8N1 only" CHECK
28 ' PIN-OUTPUT ERR1 -352 = S" PIN-OUTPUT refuses a UART's pin" CHECK
U1 CLOSE-FILE THROW
28 ' PIN-OUTPUT ERR1 0= S" a closed UART lets its pin go" CHECK
9600 10 11 UART-OPEN NIP -353 = S" no UART on the screen's pins" CHECK
9600 4 5 UART-OPEN THROW VALUE U2
9600 4 28 UART-OPEN NIP -352 = S" GP4 is UART1's while it is open" CHECK
U2 CLOSE-FILE THROW
9600 0 1 UART-OPEN THROW VALUE U0
S" abc" U0 WRITE-LINE THROW
PAD 80 U0 READ-LINE THROW DROP PAD SWAP S" abc" S" UART0 taken from the console" CHECK$
U0 CLOSE-FILE THROW
9600 4 28 UART-OPEN THROW VALUE U3
100 U3 UART-TIMEOUT
PAD 10 U3 READ-FILE NIP -351 = S" a read times out" CHECK
U3 ' UART-KEY CATCH NIP -351 = S" UART-KEY times out" CHECK
U3 CLOSE-FILE THROW

\ ---------------------------------------------------------------- I2C
CREATE BUF 8 ALLOT
100 4 5 I2C-OPEN
$50 I2C? S" the memory answers at $50" CHECK
$51 I2C? 0= S" nothing at $51" CHECK
$AB 7 $50 I2C-REG!  7 $50 I2C-REG@ $AB = S" I2C-REG! and I2C-REG@" CHECK
100 4 5 ' I2C-OPEN ERR3 0=  $50 I2C? AND S" I2C-OPEN again takes the place of the bus open" CHECK
$10 BUF C!  $11 BUF 1+ C!  $22 BUF 2 + C!
BUF 3 $50 I2C-WRITE 0= S" I2C-WRITE" CHECK
BUF 1 BUF 4 + 2 $50 I2C-EXCHANGE 0=  BUF 4 + C@ $11 = AND  BUF 5 + C@ $22 = AND S" I2C-EXCHANGE" CHECK
BUF 1 $51 I2C-WRITE -350 = S" no answer is -350" CHECK
I2C-CLOSE
9600 4 5 UART-OPEN THROW VALUE U4
100 4 5 ' I2C-OPEN ERR3 -352 = S" no I2C on a UART's pins" CHECK
U4 CLOSE-FILE THROW

\ ---------------------------------------------------------------- SPI
1000000 0 4 5 28 SPI-OPEN
$5A SPI-BYTE $5A = S" SPI's MISO follows MOSI here" CHECK
$C3 BUF C!  $3C BUF 1+ C!  BUF 2 SPI-XFER  BUF C@ $C3 =  BUF 1+ C@ $3C = AND S" SPI-XFER" CHECK
SPI-CLOSE
1000000 3 4 5 -1 SPI-OPEN
$5A SPI-BYTE $FF = S" without MISO a byte reads as $FF" CHECK
SPI-CLOSE
20000000 0 4 5 28 ' SPI-OPEN ERR5 -11 = S" SPI runs at 10 MHz at most" CHECK

\ ---------------------------------------------------------------- PWM
1000 28 PWM-FREQ  28 PWM@ 32768 = SWAP 1000 = AND S" PWM-FREQ starts at half duty" CHECK
16384 28 PWM-DUTY  28 PWM@ 16384 = SWAP 1000 = AND S" PWM-DUTY" CHECK
1500 5 PWM-US  5 PWM@ 4914 = SWAP 50 = AND S" PWM-US for a servo, at 50 Hz" CHECK
5 28 ' PWM-FREQ ERR2 -11 = S" too slow a frequency" CHECK
1000 26 ' PWM-FREQ ERR2 -353 = S" not on the speakers" CHECK
28 PWM-OFF  5 PWM-OFF

\ ---------------------------------------------------------------- edges and pulses
28 PIN-OUTPUT  FALSE 28 PIN!  3 28 PIN-EDGES
TRUE 28 PIN!  FALSE 28 PIN!  TRUE 28 PIN!  28 PIN-EDGES@ 3 = S" PIN-EDGES counts both edges" CHECK
0 28 PIN-EDGES
TRUE 28 2000 PULSE-IN -1 = S" no pulse is -1" CHECK

\ ---------------------------------------------------------------- the rest
BOARD-ID NIP 16 = S" BOARD-ID is 16 hex digits" CHECK
ENTROPY ENTROPY <> S" ENTROPY" CHECK
500 WATCHDOG  100 MS  WATCHDOG-FEED  0 WATCHDOG  WATCHDOG? 0= S" the watchdog, fed and stopped" CHECK
$0B KBD-REG@ $FF00 AND $0B00 = S" KBD-REG@ answers with the register" CHECK
PSRAM-OFF PSRAM-SIZE 0= S" PSRAM-OFF" CHECK
21 ' PIN-OUTPUT ERR1 0= S" GP21 is free after PSRAM-OFF" CHECK

\ ---------------------------------------------------------------- PIO: as pioasm assembles
: SAME ( prog want n -- flag )   \ the program's instructions are the n cells at want
  ROT PIO-CODE ( want n a u ) ROT OVER <> IF 2DROP DROP FALSE EXIT THEN
  0 ?DO ( want a )
    OVER I CELLS + @  OVER I 2* + W@ <> IF 2DROP FALSE UNLOOP EXIT THEN
  LOOP 2DROP TRUE ;

\ src/pico/hw_uart.pio, as the firmware has it from pioasm
PIO: uart_tx
.side_set 1 opt
; OUT pin 0 and side-set pin 0 are the TX pin.
    pull       side 1 [7]  ; stop bit, or the line idle while nothing is sent
    set x, 7   side 0 [7]  ; start bit
bitloop:
    out pins, 1            ; the bits, least significant first
    jmp x-- bitloop   [6]
;PIO
CREATE UTX $9FA0 , $F727 , $6001 , $0642 ,
uart_tx UTX 4 SAME S" uart_tx" CHECK

PIO: uart_tx_od
.side_set 1 opt pindirs
    pull       side 0 [7]
    set x, 7   side 1 [7]
bitloop:
    out pindirs, 1
    jmp x-- bitloop   [6]
;PIO
CREATE UTXOD $97A0 , $FF27 , $6081 , $0642 ,
uart_tx_od UTXOD 4 SAME S" uart_tx_od" CHECK

PIO: uart_rx
start:
    wait 0 pin 0           // a start bit
    set x, 7    [10]       \ to the middle of the first data bit
bitloop:
    in pins, 1
    jmp x-- bitloop [6]
    jmp pin good_stop
    wait 1 pin 0
    jmp start
good_stop:
    push
;PIO
CREATE URX $2020 , $EA27 , $4001 , $0642 , $00C7 , $20A0 , $0000 , $8020 ,
uart_rx URX 8 SAME S" uart_rx, with a jump forward" CHECK

PIO: alltest
.program alltest
.define PUBLIC N 5
.define two 2
start:
    jmp start
    jmp !x start
    jmp x-- end
    jmp !y, start
    jmp y-- start
    jmp x!=y start
    jmp pin start
    jmp !osre start
    wait 0 gpio 3
    wait 1 pin 2
    wait 1 irq 3 rel
    wait 0 irq 7
    in pins, 1
    in x, 32
    in y, 5
    in null, 8
    in isr, 3
    in osr, 31
    out pins, 1
    out x, 32
    out null, 2
    out pindirs, 4
    out pc, 5
    out isr, 6
    out exec, 16
    set x, N
    set y, (two * 3 + 1)
    set pindirs, 0b101
    nop [31]
    mov y, y [3]
end:
    set x, 0x1f [7]
;PIO
CREATE ALLT $0000 , $0020 , $005E , $0060 , $0080 , $00A0 , $00C0 , $00E0 ,
  $2003 , $20A2 , $20D3 , $2047 , $4001 , $4020 , $4045 , $4068 , $40C3 , $40FF ,
  $6001 , $6020 , $6062 , $6084 , $60A5 , $60C6 , $60F0 , $E025 , $E047 , $E085 ,
  $BF42 , $A342 , $E73F ,
alltest ALLT 31 SAME S" jmp, wait, in, out, set, nop, .define and values" CHECK

PIO: btest
    push
    push iffull
    push noblock
    push iffull block
    pull
    pull ifempty noblock
    mov x, y
    mov pins, !x
    mov y, ~osr
    mov isr, ::null
    mov osr, status
    mov exec, isr
    mov pc, y
    irq 3
    irq set 2
    irq nowait 1 rel
    irq wait 0
    irq clear 7
    set pins, 31
    public lab: jmp lab
;PIO
CREATE BT $8020 , $8060 , $8000 , $8060 , $80A0 , $80C0 , $A022 , $A009 , $A04F ,
  $A0D3 , $A0E5 , $A086 , $A0A2 , $C003 , $C002 , $C011 , $C020 , $C047 , $E01F ,
  $0013 ,
btest BT 20 SAME S" push, pull, mov, irq and a label before an instruction" CHECK

PIO: sidetest
.side_set 2 opt
    nop side 1
.wrap_target
    set pins, 1 side 3 [3]
    nop [1] side 0
    jmp 0 side 2
.wrap
    nop
;PIO
CREATE SIDET $B442 , $FF01 , $B142 , $1800 , $A042 ,
sidetest SIDET 5 SAME S" side-set opt, and side and delay either way round" CHECK

PIO: sidepd
.SIDE_SET 1 PINDIRS
    SET X, 1 SIDE 0
    NOP SIDE 1 [15]
LOOP:
    JMP LOOP SIDE 0
;PIO
CREATE SPD $E021 , $BF42 , $0002 ,
sidepd SPD 3 SAME S" a side-set that is not opt, in capitals" CHECK

\ WS2812 LEDs, as the SDK drives them (pioasm gives 6321 1223 1200 A242)
PIO: ws2812
.pio_version 0 // version 0 is every RP2040 and RP2350
.side_set 1
.define public T1 3
.define public T2 3
.define public T3 4
.lang_opt python out_shiftdir = 1
.wrap_target
bitloop:
    out x, 1       side 0 [T3 - 1]  ; low while the next bit comes
    jmp !x do_zero side 1 [T1 - 1]  ; high, then the bit decides
do_one:
    jmp  bitloop   side 1 [T2 - 1]  ; a long pulse: a one
do_zero:
    nop            side 0 [T2 - 1]  ; a short one: a zero
.wrap
;PIO
CREATE WS $6321 , $1223 , $1200 , $A242 ,
ws2812 WS 4 SAME S" WS2812: .define, expressions, a jump forward, .lang_opt" CHECK

\ A whole .pio file as the SDK has them: two programs and a block of C
PIO: second
;
; Copyright and so on
;
.pio_version 0 // only requires PIO version 0
.define LOOPS 3
.program first
.side_set 1
    set x, LOOPS side 1
% c-sdk {
static inline void first_program_init(PIO pio, uint sm) { /* ; and { } */ }
%}
.program second
public start:
    set y, LOOPS
    jmp y-- start
% c-sdk {
#include "hardware/clocks.h"
%}
.program third
    nop
;PIO
CREATE SEC $E043 , $0080 ,
second SEC 2 SAME S" a .pio file: the program with the definition's name" CHECK
PIO: other
.program first
    set x, 1
.program second
    set x, 2
    set x, 3
;PIO
CREATE OTH $E021 ,
other OTH 1 SAME S" a .pio file: the first program, when no name matches" CHECK

PIO: one nop ;PIO 7
7 = S" the line goes on after ;PIO" CHECK
one PIO-CODE NIP 1 = S" a program on one line" CHECK

\ ---------------------------------------------------------------- PIO: errors
: PIO-ERR ( c-addr u -- code )  ['] EVALUATE ERR2 ;
S" PIO: bad1 foo ;PIO" PIO-ERR -354 = S" an unknown instruction" CHECK
S" PIO: bad2 set x, 32 ;PIO" PIO-ERR -354 = S" a value too large" CHECK
S" PIO: bad3 jmp nowhere ;PIO" PIO-ERR -354 = S" a label that is not there" CHECK
S" PIO: bad4 nop" PIO-ERR -354 = S" no ;PIO" CHECK
S" PIO: bad5 nop [32] ;PIO" PIO-ERR -354 = S" too long a delay" CHECK
S" PIO: bad6 nop side 1 ;PIO" PIO-ERR -354 = S" side without .side_set" CHECK
S" PIO: bad7 in pc, 3 ;PIO" PIO-ERR -354 = S" in cannot read the PC" CHECK
S" PIO: bad8 % c-sdk nop ;PIO" PIO-ERR -354 = S" a % line without a {" CHECK
BL WORD bad1 FIND NIP 0= S" a program with an error defines nothing" CHECK

\ programs of more than one line, from a file: | starts a new line
CREATE PIOFILE 128 ALLOT
[DEFINED] SCRATCH [IF] SCRATCH COUNT PIOFILE PLACE [ELSE] S" /tmp" PIOFILE PLACE [THEN]
S" /bad-pio.fs" PIOFILE +PLACE
: WRITE-LINES {: a u fid | a2 u2 more -- :}
   BEGIN
      a u S" |" SEARCH TO more TO u2 TO a2
      more IF a u u2 - ELSE a u THEN fid WRITE-LINE THROW
      more WHILE
      a2 1+ TO a  u2 1- TO u
   REPEAT ;
: BAD-PIO ( c-addr u -- code )
   PIOFILE COUNT W/O CREATE-FILE THROW DUP >R WRITE-LINES R> CLOSE-FILE THROW
   PIOFILE COUNT ['] INCLUDED CATCH DUP IF NIP NIP THEN ;
S" PIO: e1|.pio_version 0|wait 1 jmppin|;PIO" BAD-PIO -354 = S" .pio_version 0 refuses wait jmppin" CHECK
S" PIO: e2|.pio_version 0|.in 8|nop|;PIO" BAD-PIO -354 = S" .pio_version 0 refuses .in 8" CHECK
S" PIO: e3|.fifo tx|push|;PIO" BAD-PIO -354 = S" push needs an RX FIFO" CHECK
S" PIO: e4|mov rxfifo[0], isr|;PIO" BAD-PIO -354 = S" mov rxfifo[] needs .fifo txput" CHECK
S" PIO: e5|.fifo txget|mov osr, rxfifo[8]|;PIO" BAD-PIO -354 = S" rxfifo entries are 0 to 7" CHECK
S" PIO: e6|.in 32 auto|.fifo txput|nop|;PIO" BAD-PIO -354 = S" autopush does not go with txput" CHECK
S" PIO: e7|irq next 3 rel|;PIO" BAD-PIO -354 = S" irq next with rel" CHECK
S" PIO: e8|wait gpio 40|;PIO" BAD-PIO -354 = S" no GPIO 40 on an RP2350A" CHECK
S" PIO: e9|nop|.fifo rx|;PIO" BAD-PIO -354 = S" .fifo after an instruction" CHECK
S" PIO: e10|.clock_div 0.5|nop|;PIO" BAD-PIO -354 = S" a clock divider below 1" CHECK
S" PIO: ok1|.clock_div 65535.5|nop|;PIO" BAD-PIO 0= S" the largest clock divider" CHECK
ok1 PIO-CODE NIP 1 = S" a program from a file" CHECK
0 ' PIO-SM ERR1 -11 = S" PIO-SM wants a program" CHECK
one ' PIO-SM CATCH NIP -21 = S" PIO programs do not run on the host" CHECK
0 ' PIO-START ERR1 -11 = S" a state machine has to come from PIO-SM" CHECK

CR .( hardware checks: ) #PASSED @ . .( passed, ) #FAILED @ . .( failed) CR
