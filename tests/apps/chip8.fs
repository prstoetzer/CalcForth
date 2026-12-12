\ chip8.fs -- checks of the CHIP-8 interpreter (apps/games/chip8.fs): small
\ programs assembled here, run an instruction at a time, and the
\ registers, memory and screen looked at afterwards; both sets of rules.
\ From the repository root:   build/host32/calcforth -q tests/apps/chip8.fs

REQUIRE apps/lib/require.fs
INCLUDE tests/apps/harness.fs
INCLUDE apps/games/chip8.fs
DECIMAL

MACHINE S" memory for the machine" CHECK
VARIABLE AT
: NEW ( -- )  RESET  TRUE TO QUIRKS  $200 AT ! ;
: OP ( u -- )  DUP 8 RSHIFT AT @ M!  AT @ 1+ M!  2 AT +! ;
: STEPS ( n -- )  0 ?DO STEP LOOP ;
: V@ ( n -- b )  V + C@ ;
: PIX ( x y -- flag )  W * + SCR + C@ ;

NEW $6005 OP $6103 OP $8014 OP  3 STEPS  0 V@ 8 = 15 V@ 0= AND S" 8XY4 adds" CHECK
NEW $60FF OP $6102 OP $8014 OP  3 STEPS  0 V@ 1 = 15 V@ 1 = AND S" ... with a carry" CHECK
NEW $6005 OP $6107 OP $8015 OP  3 STEPS  0 V@ 254 = 15 V@ 0= AND S" 8XY5 borrows" CHECK
NEW $6005 OP $6107 OP $8017 OP  3 STEPS  0 V@ 2 = 15 V@ 1 = AND S" 8XY7 takes VX from VY" CHECK
NEW $6103 OP $6281 OP $8126 OP  3 STEPS  1 V@ $40 = 15 V@ 1 = AND S" 8XY6 shifts VY (CHIP-8)" CHECK
NEW FALSE TO QUIRKS $6103 OP $6281 OP $8126 OP  3 STEPS  1 V@ 1 = 15 V@ 1 = AND S" ... VX (SUPER-CHIP)" CHECK
NEW $6181 OP $812E OP  2 STEPS  1 V@ 0= 15 V@ 0= AND S" 8XYE shifts VY in" CHECK
NEW $6F05 OP $600C OP $610A OP $8011 OP  4 STEPS  0 V@ $0E = 15 V@ 0= AND S" 8XY1 ORs and clears VF" CHECK
NEW FALSE TO QUIRKS $6F05 OP $600C OP $610A OP $8012 OP  4 STEPS  0 V@ 8 = 15 V@ 5 = AND S" 8XY2 keeps VF (SUPER-CHIP)" CHECK
NEW $6FFF OP $6F01 OP $8FF4 OP  3 STEPS  15 V@ 0= S" VF is the flag, not the sum" CHECK
NEW $6005 OP $3005 OP $6101 OP $6202 OP  3 STEPS  1 V@ 0= 2 V@ 2 = AND S" 3XNN skips" CHECK
NEW $6005 OP $4005 OP $6101 OP  3 STEPS  1 V@ 1 = S" 4XNN does not" CHECK
NEW $6005 OP $6105 OP $5010 OP $6201 OP $6302 OP  4 STEPS  2 V@ 0= 3 V@ 2 = AND S" 5XY0 and" CHECK
NEW $6005 OP $6106 OP $9010 OP $6201 OP $6302 OP  4 STEPS  2 V@ 0= 3 V@ 2 = AND S" 9XY0 skip" CHECK
NEW $70FF OP $7002 OP  2 STEPS  0 V@ 1 = 15 V@ 0= AND S" 7XNN wraps, VF untouched" CHECK
NEW $2206 OP $6A01 OP $1204 OP $6A42 OP $00EE OP  1 STEPS  PC $206 = SP 1 = AND S" 2NNN calls" CHECK
2 STEPS  PC $202 = SP 0= AND 10 V@ $42 = AND S" 00EE returns" CHECK
NEW $1300 OP  1 STEPS  PC $300 = S" 1NNN jumps" CHECK
NEW $6004 OP $B300 OP  2 STEPS  PC $304 = S" BNNN adds V0" CHECK
NEW FALSE TO QUIRKS $6004 OP $6308 OP $B310 OP  3 STEPS  PC $318 = S" BXNN adds VX (SUPER-CHIP)" CHECK
NEW $A123 OP $6010 OP $F01E OP  3 STEPS  IR $133 = S" ANNN and FX1E" CHECK
NEW $607B OP $A300 OP $F033 OP  3 STEPS  $300 M@ 1 = $301 M@ 2 = AND $302 M@ 3 = AND S" FX33 in decimal" CHECK
NEW $6011 OP $6122 OP $6233 OP $A300 OP $F255 OP  5 STEPS  $302 M@ $33 = IR $303 = AND S" FX55, I moved on" CHECK
NEW FALSE TO QUIRKS $6011 OP $A300 OP $F055 OP  3 STEPS  IR $300 = S" ... I kept (SUPER-CHIP)" CHECK
NEW $A30A OP $F165 OP  $7A $30A M!  $7B $30B M!  2 STEPS  0 V@ $7A = 1 V@ $7B = AND IR $30C = AND S" FX65 loads" CHECK
NEW $6007 OP $F029 OP  2 STEPS  IR 35 = S" FX29: the small 7" CHECK
NEW $6003 OP $F030 OP  2 STEPS  IR 110 = S" FX30: the large 3" CHECK
NEW $6010 OP $F015 OP $F107 OP  3 STEPS  1 V@ 16 = S" FX15 and FX07: the delay timer" CHECK
NEW $6005 OP $6106 OP $6207 OP $F275 OP $6000 OP $6100 OP $6200 OP $F285 OP  8 STEPS
0 V@ 5 = 2 V@ 7 = AND S" FX75 and FX85 keep registers" CHECK
NEW $C00F OP  1 STEPS  0 V@ 16 < S" CXNN masks a random number" CHECK

NEW $A000 OP $6000 OP $6100 OP $D015 OP  4 STEPS
0 0 PIX 3 0 PIX AND 4 0 PIX 0= AND 1 1 PIX 0= AND 0 4 PIX AND 15 V@ 0= AND S" DXYN draws the 0" CHECK
$D015 OP  1 STEPS  0 0 PIX 0= 15 V@ 1 = AND S" ... again: dark, and VF" CHECK
NEW $A000 OP $603E OP $6100 OP $D015 OP  4 STEPS  63 0 PIX 0 0 PIX 0= AND S" a sprite past the edge is cut" CHECK
NEW $A000 OP $6042 OP $6100 OP $D015 OP  4 STEPS  2 0 PIX S" ... but its place wraps" CHECK
NEW $00FF OP  1 STEPS  W 128 = H 64 = AND S" 00FF: SUPER-CHIP's screen" CHECK
$A000 OP $6000 OP $6100 OP $D011 OP  4 STEPS  $00C2 OP 1 STEPS  0 2 PIX 0 0 PIX 0= AND S" 00CN scrolls down" CHECK
$00FB OP 1 STEPS  4 2 PIX 0 2 PIX 0= AND S" 00FB right" CHECK
$00FC OP 1 STEPS  0 2 PIX 4 2 PIX 0= AND S" 00FC left" CHECK
$00E0 OP 1 STEPS  0 2 PIX 0= S" 00E0 clears" CHECK
$00FE OP 1 STEPS  W 64 = S" 00FE: back to 64 by 32" CHECK
NEW $00FD OP  1 STEPS  HALTED S" 00FD ends" CHECK

S" apps/games/chip8/keypad.ch8" LOAD-ROM 0= S" the keypad test loads" CHECK
$200 M@ 0= $201 M@ $E0 = AND QUIRKS AND ROM-NAME COUNT S" keypad.ch8" COMPARE 0= AND S" ... at $200, with CHIP-8's rules" CHECK
S" games/blinky.SC8" SC8? S" x.ch8" SC8? 0= AND S" .sc8 means SUPER-CHIP" CHECK
6 STEPS  10 V@ 30 = 11 V@ 13 = AND IR 0= AND 30 13 PIX AND S" it draws its first digit" CHECK
NO-MACHINE

CR .( chip8 checks: ) #PASSED @ . .( passed, ) #FAILED @ . .( failed) CR
DEPTH 0= FDEPTH 0= AND 0= [IF] .( FAIL: stacks not empty ) .S F.S CR [THEN]
