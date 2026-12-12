\ chip8.fs -- a CHIP-8 interpreter, with SUPER-CHIP's larger screen and
\ scrolling: the little games of the 1970s COSMAC VIP, and the many
\ written since for it.
\ The Games menu, or   INCLUDE apps/games/chip8.fs   then   CHIP8
\ Programs (.ch8, or .sc8 for SUPER-CHIP) go in /chip8 on the card. None
\ come with CalcForth but a keypad test (apps/games/chip8/keypad.ch8);
\ many are free to share, in the CHIP-8 Archive for one.
\ The keypad is   1 2 3 4 / Q W E R / A S D F / Z X C V   for
\                 1 2 3 C / 4 5 6 D / 7 8 9 E / A 0 B F.
\ While a program runs: + and - its speed, Tab the rules it expects
\ (CHIP-8 or SUPER-CHIP, see QUIRKS below), P pauses, Esc stops.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/browse.fs
DECIMAL

0 VALUE MEM   0 VALUE SCR   0 VALUE OLD          \ 4 KB of memory; the screen, a byte a pixel, and a copy
CREATE V 16 ALLOT   CREATE RPL 8 ALLOT   CREATE STACK 16 CELLS ALLOT
0 VALUE IR   $200 VALUE PC   0 VALUE SP   0 VALUE DT   0 VALUE ST
64 VALUE W   32 VALUE H   5 VALUE PX   0 VALUE X0   40 VALUE Y0
FALSE VALUE HALTED   FALSE VALUE QUIT?   12 VALUE CYCLES
\ QUIRKS: the COSMAC VIP's CHIP-8 (TRUE) or SUPER-CHIP's rules (FALSE).
\ CHIP-8: 8XY6 and 8XYE shift VY into VX; FX55 and FX65 move I on;
\ 8XY1-3 clear VF; BNNN adds V0. SUPER-CHIP: they shift VX, leave I, keep
\ VF, and BXNN adds VX.
TRUE VALUE QUIRKS
CREATE ROM-NAME 40 ALLOT   0 ROM-NAME C!

\ ---------------------------------------------------------------- memory and the screen

: M@ ( addr -- b )  $FFF AND MEM + C@ ;
: M! ( b addr -- )  $FFF AND MEM + C! ;
: VF! ( b -- )  V 15 + C! ;
: PLOT ( on? x y -- )   \ a pixel on the LCD
  ROT IF WHITE ELSE BLACK THEN COLOR  SWAP PX * X0 + SWAP PX * Y0 + PX PX FILL-RECT ;
: BOX ( -- )  BLACK COLOR 0 40 320 160 FILL-RECT ;
: CLS ( -- )  SCR 128 64 * ERASE  BOX ;
: SET-RES ( hires? -- )
  IF 128 64 2 32 56 ELSE 64 32 5 0 40 THEN TO Y0 TO X0 TO PX TO H TO W  CLS ;
: SHOW-DIFF ( -- )   \ the pixels that differ from OLD
  W H * 0 DO SCR I + C@ OLD I + C@ <> IF SCR I + C@ I W /MOD PLOT THEN LOOP ;
: SCROLL ( dx dy -- )   \ the screen moves; what comes in is dark
  SCR OLD W H * MOVE  SCR W H * ERASE  {: dx dy :}
  H 0 DO W 0 DO
    I dx - J dy -  2DUP 0 H WITHIN SWAP 0 W WITHIN AND IF W * + OLD + C@ SCR J W * I + + C! ELSE 2DROP THEN
  LOOP LOOP  SHOW-DIFF ;
: DRAW ( op -- )   \ DXYN: a sprite from I, 8 wide and N high (or 16 by 16), XORed; VF if a pixel went dark
  {: op | sx sy n wide y bits x a :}
  op 8 RSHIFT 15 AND V + C@ W MOD TO sx  op 4 RSHIFT 15 AND V + C@ H MOD TO sy
  op 15 AND TO n  8 TO wide  n 0= IF 16 TO n 16 TO wide THEN  0 VF!
  n 0 DO
    sy I + TO y
    y H < IF                                          \ pixels past the edge are left out
      wide 8 = IF IR I + M@ 8 LSHIFT ELSE IR I 2* + M@ 8 LSHIFT IR I 2* + 1+ M@ OR THEN TO bits
      wide 0 DO
        bits 15 I - RSHIFT 1 AND IF
          sx I + TO x
          x W < IF
            y W * x + SCR + TO a
            a C@ IF 1 VF! THEN  a C@ 1 XOR a C!  a C@ x y PLOT
          THEN
        THEN
      LOOP
    THEN
  LOOP ;

\ ---------------------------------------------------------------- the keypad

CREATE PAD-KEYS   \ the key for each of the keypad's 16
  CHAR x C, CHAR 1 C, CHAR 2 C, CHAR 3 C, CHAR q C, CHAR w C, CHAR e C, CHAR a C,
  CHAR s C, CHAR d C, CHAR z C, CHAR c C, CHAR 4 C, CHAR r C, CHAR f C, CHAR v C,
-1 VALUE RECENT   0 VALUE RECENT-AT              \ the last pressed, for keyboards that do not say what is held
: PAD-OF ( key -- n | -1 )
  DUP [CHAR] A [CHAR] Z 1+ WITHIN IF 32 OR THEN
  16 0 DO DUP PAD-KEYS I + C@ = IF DROP I UNLOOP EXIT THEN LOOP DROP -1 ;
: HELD? ( n -- flag )
  DUP RECENT = TICKS RECENT-AT - 150 < AND IF DROP TRUE EXIT THEN
  PAD-KEYS + C@ DUP KEY-DOWN? SWAP 32 - KEY-DOWN? OR ;

\ ---------------------------------------------------------------- the timers and keys between instructions

0 VALUE NEXT-TICK   0 VALUE TICKS#
: TIMERS ( -- )   \ DT and ST count down 60 times a second
  BEGIN TICKS NEXT-TICK - 0< 0= WHILE
    DT 1- 0 MAX TO DT  ST IF ST 1- DUP TO ST 0= IF 0 SOUND THEN THEN
    TICKS# 1+ 3 MOD DUP TO TICKS# IF 17 ELSE 16 THEN NEXT-TICK + TO NEXT-TICK
  REPEAT ;
DEFER OTHER-KEY ( key -- )
: POLL ( -- )
  BEGIN INKEY ?DUP WHILE
    DUP PAD-OF DUP 0< IF DROP OTHER-KEY ELSE TO RECENT DROP TICKS TO RECENT-AT THEN
  REPEAT ;
: WAIT-KEY ( -- n )   \ FX0A: the next keypad key
  BEGIN
    TIMERS  INKEY ?DUP IF DUP PAD-OF DUP 0< 0= IF NIP DUP TO RECENT TICKS TO RECENT-AT EXIT THEN DROP OTHER-KEY THEN
    QUIT? IF 0 EXIT THEN  5 MS
  AGAIN ;

\ ---------------------------------------------------------------- instructions

: OPCODE ( -- op )  PC M@ 8 LSHIFT PC 1+ M@ OR  PC 2 + $FFF AND TO PC ;
: VX ( op -- addr )  8 RSHIFT 15 AND V + ;
: VY ( op -- addr )  4 RSHIFT 15 AND V + ;
: SKIP ( flag -- )  IF PC 2 + $FFF AND TO PC THEN ;
: SET-XF ( result flag op -- )   \ VX is the result, then VF the flag
  >R SWAP R> VX C! VF! ;
: OP-0 ( op -- )
  DUP $00E0 = IF DROP CLS EXIT THEN
  DUP $00EE = IF DROP SP IF SP 1- TO SP  STACK SP CELLS + @ TO PC THEN EXIT THEN
  DUP $FFF0 AND $00C0 = IF 15 AND 0 SWAP SCROLL EXIT THEN
  DUP $00FB = IF DROP 4 0 SCROLL EXIT THEN
  DUP $00FC = IF DROP -4 0 SCROLL EXIT THEN
  DUP $00FD = IF DROP TRUE TO HALTED EXIT THEN
  DUP $00FE = IF DROP FALSE SET-RES EXIT THEN
  DUP $00FF = IF DROP TRUE SET-RES EXIT THEN
  DROP ;                                            \ 0NNN: the VIP's machine code, not run
: OP-8 ( op -- )
  {: op | x y :}  op VX C@ TO x  op VY C@ TO y
  op 15 AND CASE
    0 OF y op VX C! ENDOF
    1 OF x y OR op VX C!  QUIRKS IF 0 VF! THEN ENDOF
    2 OF x y AND op VX C!  QUIRKS IF 0 VF! THEN ENDOF
    3 OF x y XOR op VX C!  QUIRKS IF 0 VF! THEN ENDOF
    4 OF x y + DUP 255 AND SWAP 255 > 1 AND op SET-XF ENDOF
    5 OF x y - 255 AND  x y < 0= 1 AND op SET-XF ENDOF
    6 OF QUIRKS IF y ELSE x THEN DUP 1 RSHIFT SWAP 1 AND op SET-XF ENDOF
    7 OF y x - 255 AND  y x < 0= 1 AND op SET-XF ENDOF
    14 OF QUIRKS IF y ELSE x THEN DUP 2* 255 AND SWAP 7 RSHIFT 1 AND op SET-XF ENDOF
  ENDCASE ;
: OP-E ( op -- )
  DUP VX C@ 15 AND HELD? SWAP $FF AND CASE $9E OF SKIP ENDOF $A1 OF 0= SKIP ENDOF NIP ENDCASE ;
: SAVE-REGS ( op -- )   \ FX55: V0 to VX into memory at I
  8 RSHIFT 15 AND 1+ DUP 0 DO V I + C@ IR I + M! LOOP  QUIRKS IF IR + TO IR ELSE DROP THEN ;
: LOAD-REGS ( op -- )   \ FX65
  8 RSHIFT 15 AND 1+ DUP 0 DO IR I + M@ V I + C! LOOP  QUIRKS IF IR + TO IR ELSE DROP THEN ;
: OP-F ( op -- )
  DUP $FF AND CASE
    $07 OF DT SWAP VX C! ENDOF
    $0A OF WAIT-KEY SWAP VX C! ENDOF
    $15 OF VX C@ TO DT ENDOF
    $18 OF VX C@ DUP TO ST IF 440 ELSE 0 THEN SOUND ENDOF
    $1E OF VX C@ IR + $FFFF AND TO IR ENDOF
    $29 OF VX C@ 15 AND 5 * TO IR ENDOF
    $30 OF VX C@ 15 AND 10 * 80 + TO IR ENDOF
    $33 OF VX C@ DUP 100 / IR M!  DUP 10 / 10 MOD IR 1+ M!  10 MOD IR 2 + M! ENDOF
    $55 OF SAVE-REGS ENDOF
    $65 OF LOAD-REGS ENDOF
    $75 OF 8 RSHIFT 7 AND 1+ 0 DO V I + C@ RPL I + C! LOOP ENDOF
    $85 OF 8 RSHIFT 7 AND 1+ 0 DO RPL I + C@ V I + C! LOOP ENDOF
    NIP
  ENDCASE ;
: STEP ( -- )   \ one instruction
  OPCODE DUP 12 RSHIFT CASE
    0 OF OP-0 ENDOF
    1 OF $FFF AND TO PC ENDOF
    2 OF SP 16 < IF PC STACK SP CELLS + !  SP 1+ TO SP THEN $FFF AND TO PC ENDOF
    3 OF DUP VX C@ SWAP $FF AND = SKIP ENDOF
    4 OF DUP VX C@ SWAP $FF AND <> SKIP ENDOF
    5 OF DUP VX C@ SWAP VY C@ = SKIP ENDOF
    6 OF DUP $FF AND SWAP VX C! ENDOF
    7 OF DUP VX DUP C@ ROT $FF AND + 255 AND SWAP C! ENDOF
    8 OF OP-8 ENDOF
    9 OF DUP VX C@ SWAP VY C@ <> SKIP ENDOF
    10 OF $FFF AND TO IR ENDOF
    11 OF QUIRKS IF V C@ ELSE DUP VX C@ THEN SWAP $FFF AND + $FFF AND TO PC ENDOF
    12 OF RANDOM 255 AND OVER $FF AND AND SWAP VX C! ENDOF
    13 OF DRAW ENDOF
    14 OF OP-E ENDOF
    15 OF OP-F ENDOF
  ENDCASE ;

\ ---------------------------------------------------------------- starting a program

CREATE FONT   \ 0-F, 5 rows of 4 pixels; then 0-F large, 10 rows of 8, for SUPER-CHIP
  $F0 C, $90 C, $90 C, $90 C, $F0 C,  $20 C, $60 C, $20 C, $20 C, $70 C,  $F0 C, $10 C, $F0 C, $80 C, $F0 C,
  $F0 C, $10 C, $F0 C, $10 C, $F0 C,  $90 C, $90 C, $F0 C, $10 C, $10 C,  $F0 C, $80 C, $F0 C, $10 C, $F0 C,
  $F0 C, $80 C, $F0 C, $90 C, $F0 C,  $F0 C, $10 C, $20 C, $40 C, $40 C,  $F0 C, $90 C, $F0 C, $90 C, $F0 C,
  $F0 C, $90 C, $F0 C, $10 C, $F0 C,  $F0 C, $90 C, $F0 C, $90 C, $90 C,  $E0 C, $90 C, $E0 C, $90 C, $E0 C,
  $F0 C, $80 C, $80 C, $80 C, $F0 C,  $E0 C, $90 C, $90 C, $90 C, $E0 C,  $F0 C, $80 C, $F0 C, $80 C, $F0 C,
  $F0 C, $80 C, $F0 C, $80 C, $80 C,
  $3C C, $7E C, $E7 C, $C3 C, $C3 C, $C3 C, $C3 C, $E7 C, $7E C, $3C C,
  $18 C, $38 C, $58 C, $18 C, $18 C, $18 C, $18 C, $18 C, $18 C, $3C C,
  $3E C, $7F C, $C3 C, $06 C, $0C C, $18 C, $30 C, $60 C, $FF C, $FF C,
  $3C C, $7E C, $C3 C, $03 C, $0E C, $0E C, $03 C, $C3 C, $7E C, $3C C,
  $06 C, $0E C, $1E C, $36 C, $66 C, $C6 C, $FF C, $FF C, $06 C, $06 C,
  $FF C, $FF C, $C0 C, $C0 C, $FC C, $FE C, $03 C, $C3 C, $7E C, $3C C,
  $3E C, $7C C, $E0 C, $C0 C, $FC C, $FE C, $C3 C, $C3 C, $7E C, $3C C,
  $FF C, $FF C, $03 C, $06 C, $0C C, $18 C, $30 C, $60 C, $60 C, $60 C,
  $3C C, $7E C, $C3 C, $C3 C, $7E C, $7E C, $C3 C, $C3 C, $7E C, $3C C,
  $3C C, $7E C, $C3 C, $C3 C, $7F C, $3F C, $03 C, $03 C, $3E C, $7C C,
  $18 C, $3C C, $66 C, $C3 C, $C3 C, $FF C, $FF C, $C3 C, $C3 C, $C3 C,
  $FC C, $FE C, $C3 C, $C3 C, $FE C, $FE C, $C3 C, $C3 C, $FE C, $FC C,
  $3C C, $7F C, $E3 C, $C0 C, $C0 C, $C0 C, $C0 C, $E3 C, $7F C, $3C C,
  $FC C, $FE C, $C7 C, $C3 C, $C3 C, $C3 C, $C3 C, $C7 C, $FE C, $FC C,
  $FF C, $FF C, $C0 C, $C0 C, $FE C, $FE C, $C0 C, $C0 C, $FF C, $FF C,
  $FF C, $FF C, $C0 C, $C0 C, $FE C, $FE C, $C0 C, $C0 C, $C0 C, $C0 C,
: MACHINE ( -- flag )   \ memory for the machine; true if there is some
  MEM IF TRUE EXIT THEN
  4096 ALLOCATE IF DROP FALSE EXIT THEN TO MEM
  8192 ALLOCATE IF DROP MEM FREE DROP 0 TO MEM FALSE EXIT THEN TO SCR
  8192 ALLOCATE IF DROP MEM FREE DROP SCR FREE DROP 0 TO MEM FALSE EXIT THEN TO OLD  TRUE ;
: NO-MACHINE ( -- )  MEM IF MEM FREE DROP SCR FREE DROP OLD FREE DROP 0 TO MEM THEN ;
: RESET ( -- )
  MEM 4096 ERASE  FONT MEM 240 MOVE  V 16 ERASE  0 TO IR  $200 TO PC  0 TO SP  0 TO DT  0 TO ST
  FALSE TO HALTED  FALSE TO QUIT?  -1 TO RECENT  FALSE SET-RES ;
: SC8? ( c-addr u -- flag )  DUP 4 < IF 2DROP FALSE EXIT THEN  + 4 - 4 S" .sc8" S=I ;
: LOAD-ROM ( c-addr u -- ior )   \ a program into memory at $200
  2DUP BASE-NAME ROM-NAME 40 PLACE-MAX  2DUP SC8? 0= TO QUIRKS
  R/O OPEN-FILE ?DUP IF NIP EXIT THEN {: f :}
  RESET  MEM $200 + 3584 f READ-FILE NIP  f CLOSE-FILE DROP ;

\ ---------------------------------------------------------------- running

: STATUS ( -- )
  BLACK TEXT-BG ! GRAY COLOR
  0 18 <$ ROM-NAME COUNT 24 MIN $+ 26 $PAD QUIRKS IF S" CHIP-8" ELSE S" SUPER-CHIP" THEN $+
    S"   speed " $+ CYCLES N>$ $+ $> 53 AT-FIELD ;
: RUN-KEY ( key -- )   \ the keys that are not the keypad's
  CASE
    K-ESC OF TRUE TO QUIT? ENDOF
    [CHAR] + OF CYCLES 3 + 120 MIN TO CYCLES STATUS ENDOF
    [CHAR] = OF CYCLES 3 + 120 MIN TO CYCLES STATUS ENDOF
    [CHAR] - OF CYCLES 3 - 1 MAX TO CYCLES STATUS ENDOF
    K-TAB OF QUIRKS 0= TO QUIRKS STATUS ENDOF
    [CHAR] p OF S" Paused: any key goes on" NOTE-BAR GETKEY DROP
      S" 1234 QWER ASDF ZXCV  + - speed  Tab rules  P  Esc" KEY-BAR ENDOF
  ENDCASE ;
' RUN-KEY IS OTHER-KEY
0 VALUE NEXT-FRAME
: RUN ( -- )   \ until Esc, or the program ends
  BLACK FILL-SCREEN  ROM-NAME COUNT TITLE-BAR  STATUS  BOX
  S" 1234 QWER ASDF ZXCV  + - speed  Tab rules  P  Esc" KEY-BAR
  TICKS DUP TO NEXT-TICK TO NEXT-FRAME
  BEGIN
    CYCLES 0 DO STEP  HALTED QUIT? OR IF LEAVE THEN LOOP
    POLL TIMERS
    TICKS NEXT-FRAME - 100 > IF TICKS TO NEXT-FRAME THEN     \ too slow to keep up: no catching up later
    BEGIN TICKS NEXT-FRAME - 0< WHILE 1 MS REPEAT  NEXT-FRAME 16 + TO NEXT-FRAME
    HALTED QUIT? OR
  UNTIL
  0 SOUND  HALTED IF S" The program ended -- any key" NOTE-BAR GETKEY DROP THEN ;
: KEYPAD-TEST ( -- c-addr u )  S" apps/games/chip8/keypad.ch8" ;
: CHIP8 ( -- )
  MACHINE 0= IF S" Not enough memory for CHIP-8" TYPE CR EXIT THEN
  APP-SCREEN
  BEGIN
    BLACK FILL-SCREEN BLACK TEXT-BG !  S" CHIP-8" TITLE-BAR  WHITE COLOR
    0 2 S" Programs for the CHIP-8 (.ch8) and SUPER-CHIP (.sc8)" 53 AT-FIELD
    0 3 S" go in /chip8 on the card." 53 AT-FIELD
    0 5 S" The keypad:  1 2 3 4     for  1 2 3 C" 53 AT-FIELD
    0 6 S"              Q W E R          4 5 6 D" 53 AT-FIELD
    0 7 S"              A S D F          7 8 9 E" 53 AT-FIELD
    0 8 S"              Z X C V          A 0 B F" 53 AT-FIELD
    0 10 S" + and - change the speed; Tab the rules, if a game" 53 AT-FIELD
    0 11 S" goes wrong (CHIP-8 or SUPER-CHIP)." 53 AT-FIELD
    S" Enter choose a program  K the keypad test  Esc" KEY-BAR
    GETKEY CASE
      K-ENTER OF S" A CHIP-8 program" S" /chip8" S" CH8 SC8 C8" BROWSE
        IF LOAD-ROM ?DUP IF <$ S" It could not be read: error " $+ N>$ $+ $> NOTE-BAR GETKEY DROP ELSE RUN THEN
        ELSE 2DROP THEN ENDOF
      [CHAR] k OF KEYPAD-TEST LOAD-ROM 0= IF RUN THEN ENDOF
      [CHAR] K OF KEYPAD-TEST LOAD-ROM 0= IF RUN THEN ENDOF
      K-ESC OF NO-MACHINE END-APP-SCREEN EXIT ENDOF
    ENDCASE
  AGAIN ;
