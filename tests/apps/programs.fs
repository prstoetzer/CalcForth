\ programs.fs -- checks of the programs' own working: the tools (SMD
\ codes, the 555, units, dates, statistics, the solver, LC filters, the
\ Smith chart), the games (FreeCell's deals, chess moves, Sudoku, the
\ quiz's capitals) and the Z-machine, running two test stories.
\ From the repository root:   tests/apps/run.sh build/host32/calcforth
\ run.sh makes the stories with tests/apps/zasm.py, and names the folder
\ they are in with ZSTORIES before this file is loaded.
\ Each program is loaded after a MARKER and forgotten after its checks,
\ as the menus do.

REQUIRE apps/lib/require.fs
INCLUDE tests/apps/harness.fs
[UNDEFINED] ZSTORIES [IF] CREATE ZSTORIES 100 ALLOT  S" /tmp/zt" ZSTORIES PLACE [THEN]

\ ---------------------------------------------------------------- SMD codes

MARKER -SMD-
INCLUDE apps/tools/smd.fs
SMD-SHEET
\ A code as the sheet reads it: its value in ohms, farads or henries
: CODE-VALUE ( part c-addr u -- flag ) ( F: -- r | )
  CODE$ PLACE  S-PART CHOICE!  SMD-WORK  S-VAL SET? DUP IF S-VAL VAL THEN ;
: CODE-CHECK ( part c-addr u -- ) ( F: want -- )   \ to a millionth
  2DUP 2>R CODE-VALUE IF FOVER F/ 1E0 1E-6 2R> CHECK-NEAR FDROP
  ELSE FDROP FALSE 2R> CHECK THEN ;
0 S" 472" 4700E0 CODE-CHECK          0 S" 4702" 47000E0 CODE-CHECK
0 S" 4R7" 4.7E0 CODE-CHECK           0 S" R47" 0.47E0 CODE-CHECK
0 S" 01C" 10000E0 CODE-CHECK         0 S" 68X" 49.9E0 CODE-CHECK
0 S" 12Z" 0.13E0 CODE-CHECK          0 S" 47R" 47E0 CODE-CHECK
1 S" 104" 100E-9 CODE-CHECK          1 S" 479" 4.7E-12 CODE-CHECK
1 S" S5" 470E-9 CODE-CHECK           1 S" A8" 100E-6 CODE-CHECK
1 S" f9" 0.5E-12 CODE-CHECK          1 S" 104K" 100E-9 CODE-CHECK
1 S" 47" 47E-12 CODE-CHECK
2 S" 101" 100E-6 CODE-CHECK          2 S" 4R7" 4.7E-6 CODE-CHECK
2 S" 47N" 47E-9 CODE-CHECK           2 S" 4N7" 4.7E-9 CODE-CHECK
0 S" 000" CODE-VALUE S" 000 is no ohms" CHECK  0E0 1E-12 S" 000" CHECK-NEAR
2 S" xyz" CODE-VALUE 0= S" xyz is no code" CHECK
\ A value as the sheet gives its codes
\ (the part chosen first, as with Left and Right: a new part starts the value afresh)
: CODES ( part -- ) ( F: value -- )  S-PART CHOICE!  0 CODE$ C!  SMD-WORK  S-IN TYPE-VALUE  SMD-WORK ;
0 4750E0 CODES  B3 COUNT S" ~482" S" 3-digit code, near" CHECK$
  B4 COUNT S" 4751" S" 4-digit code" CHECK$  BE COUNT S" 66B" S" EIA-96 code" CHECK$
  S-E12 VAL 4700E0 1E-6 S" nearest E12" CHECK-NEAR
0 10E3 CODES  B3 COUNT S" 103" S" 10k: 103" CHECK$  B4 COUNT S" 1002" S" 10k: 1002" CHECK$
  BE COUNT S" 01C" S" 10k: 01C" CHECK$
0 47.5E0 CODES  B4 COUNT S" 47R5" S" 47R5" CHECK$  BE COUNT S" 66X" S" 66X" CHECK$
0 1.234E6 CODES  S-E96 VAL 1.24E6 1E-3 S" nearest E96" CHECK-NEAR
1 100E-9 CODES  B3 COUNT S" 104" S" 100 nF: 104" CHECK$  BE COUNT S" A5" S" 100 nF: A5" CHECK$
1 4.7E-12 CODES  B3 COUNT S" 4R7" S" 4.7 pF: 4R7" CHECK$  BE COUNT S" S0" S" 4.7 pF: S0" CHECK$
1 0.5E-12 CODES  BE COUNT S" f9" S" 0.5 pF: f9" CHECK$
2 4.7E-9 CODES  B3 COUNT S" 4N7" S" 4.7 nH: 4N7" CHECK$
0 S-PART CHOICE! SMD-WORK  1 S-PART CHOICE! SMD-WORK
S-IN VAL 4.7E-9 1E-15 S" a capacitor's value starts at 4.7 nF" CHECK-NEAR
-SMD-

\ ---------------------------------------------------------------- the 555 timer

MARKER -555-
INCLUDE apps/tools/ne555.fs
NE555-SHEET  TIMER-WORK
LN2 14.7E3 F* 10E-9 F* FDUP A-HIGH VAL FSWAP 1E-12 S" 555 high time" CHECK-NEAR
LN2 4.7E3 F* 10E-9 F* F+ 1/F  A-F VAL FSWAP 1E-6 S" 555 frequency" CHECK-NEAR
A-D VAL 14.7E3 19.4E3 F/ 100E0 F* 1E-6 S" 555 duty cycle" CHECK-NEAR
M-T VAL 3E0 FLN 1E-12 S" 555 pulse: ln 3 R C" CHECK-NEAR
1000E0 A-F TYPE-VALUE  60E0 A-D TYPE-VALUE  TIMER-WORK
A-R2 VAL 0.4E-3 LN2 F/ 10E-9 F/ 1E-6 S" 555 R2 from f and duty" CHECK-NEAR
A-R1 VAL 0.2E-3 LN2 F/ 10E-9 F/ 1E-6 S" 555 R1 from f and duty" CHECK-NEAR
40E0 A-D TYPE-VALUE  TIMER-WORK  A-R1 SET? 0= S" under 50% wants the diode" CHECK
1 A-DIODE CHOICE!  TIMER-WORK
A-R1 VAL 0.4E-3 LN2 F/ 10E-9 F/ 1E-6 S" 555 R1 with the diode" CHECK-NEAR
A-R2 VAL 0.6E-3 LN2 F/ 10E-9 F/ 1E-6 S" 555 R2 with the diode" CHECK-NEAR
-555-

\ ---------------------------------------------------------------- units

MARKER -UNITS-
INCLUDE apps/tools/units.fs
: CONVERT ( from to -- ) ( F: v -- v' )  SWAP >BASE BASE> ;
1E0 0 FIRST 8 + 0 FIRST 1+ CONVERT 1.609344E0 1E-9 S" a mile in km" CHECK-NEAR
100E0 4 FIRST 1+ 4 FIRST CONVERT 37.7777777778E0 1E-6 S" 100 F in C" CHECK-NEAR
0E0 4 FIRST 2 + 4 FIRST 1+ CONVERT -459.67E0 1E-9 S" 0 K in F" CHECK-NEAR
30E0 13 FIRST 1+ 13 FIRST CONVERT 7.84049E0 1E-4 S" 30 mpg (US) in l/100 km" CHECK-NEAR
S" 5 9 /" VALUE? S" RPN value" CHECK  5E0 9E0 F/ 1E-12 S" 5 9 /" CHECK-NEAR
S" 4k7" VALUE? S" 4k7" CHECK  4700E0 1E-9 S" 4k7 is 4700" CHECK-NEAR
S" foo" VALUE? 0= S" foo is no value" CHECK
\ A radio frequency: a plain number in MHz unless it is big, a prefix as it says
S" 14.2" RF>F S" RF 14.2" CHECK  14.2E6 1E-3 S" 14.2 is MHz" CHECK-NEAR
S" 7125k" RF>F S" RF 7125k" CHECK  7.125E6 1E-3 S" 7125k" CHECK-NEAR
S" 14200000" RF>F S" RF in Hz" CHECK  14.2E6 1E-3 S" 14200000 is Hz" CHECK-NEAR
-UNITS-

\ ---------------------------------------------------------------- dates

MARKER -DATES-
INCLUDE apps/tools/dates.fs
: DATE-IS ( c-addr u want-addr u -- )   \ a date typed, as DATE$ gives it
  2SWAP DATE? IF F>S DATE$ ELSE S" (no date)" THEN 2SWAP S" date read" CHECK$ ;
S" 2026-12-10" S" Thu 10 Dec 2026" DATE-IS   S" 10 Dec 2026" S" Thu 10 Dec 2026" DATE-IS
S" Dec 10, 2026" S" Thu 10 Dec 2026" DATE-IS
S" 31 Feb 2026" DATE? 0= S" 31 Feb is no date" CHECK
2026 EASTER DATE$ S" Sun 5 Apr 2026" S" Easter 2026" CHECK$
2000 EASTER DATE$ S" Sun 23 Apr 2000" S" Easter 2000" CHECK$
2038 EASTER DATE$ S" Sun 25 Apr 2038" S" Easter 2038" CHECK$
2026 1 31 DAYS 0 1 0 ADD-TO DATE$ S" Sat 28 Feb 2026" S" a month after 31 Jan" CHECK$
2024 2 29 DAYS 1 0 0 ADD-TO DATE$ S" Fri 28 Feb 2025" S" a year after 29 Feb" CHECK$
1990 6 15 DAYS 2026 12 10 DAYS YMD-BETWEEN YMD$ COUNT S" 36 years, 5 months, 25 days"
  S" years, months and days" CHECK$
2026 12 7 DAYS 2026 12 14 DAYS WEEKDAYS 5 = S" weekdays in a week" CHECK
2026 12 13 DAYS 2026 12 10 DAYS WEEKDAYS -2 = S" weekdays backwards" CHECK
2026 12 10 DAYS ISO-WEEK 2026 = SWAP 50 = AND S" ISO week 50" CHECK
2027 1 1 DAYS ISO-WEEK 2026 = SWAP 53 = AND S" ISO week 53 of 2026" CHECK
2024 12 30 DAYS ISO-WEEK 2025 = SWAP 1 = AND S" ISO week 1 of 2025" CHECK
-DATES-

\ ---------------------------------------------------------------- statistics

MARKER -STATS-
INCLUDE apps/tools/stats.fs
MAKE-ROOM 0= S" room for the values" CHECK
: ADDX ( F: x -- )  0E0 FALSE ADD-POINT ;
: ADDXY ( F: x y -- )  TRUE ADD-POINT ;
: ONE-TO-NINE ( -- )  0 TO #N  10 1 DO I S>F ADDX LOOP  WORK-OUT ;
ONE-TO-NINE
MEAN 5E0 1E-12 S" mean" CHECK-NEAR   MEDIAN 5E0 1E-12 S" median" CHECK-NEAR
Q1 2.5E0 1E-12 S" lower quartile" CHECK-NEAR   Q3 7.5E0 1E-12 S" upper quartile" CHECK-NEAR
SDS 7.5E0 FSQRT 1E-12 S" sample SD" CHECK-NEAR   SDP 20E0 3E0 F/ FSQRT 1E-12 S" population SD" CHECK-NEAR
: FIT-ON ( fit -- )  TO FIT WORK-OUT ;
: LINEAR ( -- )  0 TO #N  11 1 DO I S>F FDUP 2E0 F* 1E0 F+ ADDXY LOOP  0 FIT-ON ;
LINEAR  FA 1E0 1E-9 S" linear a" CHECK-NEAR  FB 2E0 1E-9 S" linear b" CHECK-NEAR
  R2 1E0 1E-12 S" linear R squared" CHECK-NEAR
: QUADRATIC ( -- )  0 TO #N  11 1 DO I S>F FDUP FDUP F* 3E0 F- ADDXY LOOP  1 FIT-ON ;
QUADRATIC  FA -3E0 1E-6 S" quadratic a" CHECK-NEAR  FB 0E0 1E-6 S" quadratic b" CHECK-NEAR
  FC 1E0 1E-9 S" quadratic c" CHECK-NEAR
: EXPONENTIAL ( -- )  0 TO #N  11 1 DO I S>F FDUP 0.5E0 F* FEXP 3E0 F* ADDXY LOOP  2 FIT-ON ;
EXPONENTIAL  FA 3E0 1E-9 S" exponential a" CHECK-NEAR  FB 0.5E0 1E-9 S" exponential b" CHECK-NEAR
: POWER ( -- )  0 TO #N  11 1 DO I S>F FDUP 1.5E0 F** 2E0 F* ADDXY LOOP  3 FIT-ON ;
POWER  FA 2E0 1E-9 S" power a" CHECK-NEAR  FB 1.5E0 1E-9 S" power b" CHECK-NEAR
: LOGARITHMIC ( -- )  0 TO #N  11 1 DO I S>F FDUP FLN 2E0 F* 1E0 F+ ADDXY LOOP  4 FIT-ON ;
LOGARITHMIC  FA 1E0 1E-9 S" log a" CHECK-NEAR  FB 2E0 1E-9 S" log b" CHECK-NEAR
  4E0 PREDICT  4E0 FLN 2E0 F* 1E0 F+ 1E-9 S" a value predicted" CHECK-NEAR
S" 12.5, 3" PAIR? 2 = S" a pair read" CHECK  3E0 1E-12 S" pair y" CHECK-NEAR  12.5E0 1E-12 S" pair x" CHECK-NEAR
S" x" PAIR? 0= S" no pair" CHECK
S" a,,b" 3 FIELD# S" b" S" the third field" CHECK$
: SORTED ( -- flag )
  0 TO #N  5E0 1E0 ADDXY 3E0 2E0 ADDXY 4E0 3E0 ADDXY 1E0 4E0 ADDXY  SORT-POINTS
  0 X@ 1E0 F=  1 X@ 3E0 F= AND  3 X@ 5E0 F= AND  3 Y@ 1E0 F= AND
  1 DELETE-POINT  #N 3 = AND  1 X@ 4E0 F= AND ;
SORTED S" sorting and deleting points" CHECK
FREE-ROOM
-STATS-

\ ---------------------------------------------------------------- the solver

MARKER -SOLVE-
INCLUDE apps/tools/solve.fs
FALSE TO DEGREES?
: ROOT-NEAR ( i c-addr u -- ) ( F: re im -- )   \ root i of the polynomial
  2>R  DUP IM@ FSWAP 1E-9 2R@ CHECK-NEAR  RE@ FSWAP 1E-9 2R> CHECK-NEAR ;
S" 1 -15 85 -225 274 -120" POLY$ PLACE SOLVE-POLY
POLY-WHY 0= DEG 5 = AND S" a quintic" CHECK
0 1E0 0E0 S" root 1" ROOT-NEAR  2 3E0 0E0 S" root 3" ROOT-NEAR  4 5E0 0E0 S" root 5" ROOT-NEAR
S" 1 0 0 0 1" POLY$ PLACE SOLVE-POLY
0.5E0 FSQRT FNEGATE FDUP 0 S" x^4+1 root" ROOT-NEAR
0.5E0 FSQRT FDUP 3 S" x^4+1 root" ROOT-NEAR
S" 2 -4 2 0 0" POLY$ PLACE SOLVE-POLY  ZEROS 2 = DEG 2 = AND S" two roots at 0" CHECK
0 1E0 0E0 S" a double root" ROOT-NEAR
: FROOT ( i -- ) ( F: -- r )  FLOATS FROOTS + F@ ;
S" x sq 2 -" FX$ PLACE  S" -10" FROM$ PLACE  S" 10" TO$ PLACE  SOLVE-FX
#FROOTS 2 = S" x^2 = 2 twice" CHECK  1 FROOT 2E0 FSQRT 1E-9 S" the root of 2" CHECK-NEAR
S" x sq" FX$ PLACE SOLVE-FX  #FROOTS 1 = S" a root touching" CHECK  0 FROOT 0E0 1E-6 S" x^2 = 0" CHECK-NEAR
S" x tan" FX$ PLACE  S" 0.5" FROM$ PLACE  S" 5" TO$ PLACE  SOLVE-FX
#FROOTS 1 = S" tan: the poles left out" CHECK  0 FROOT PI 1E-9 S" tan x = 0 at pi" CHECK-NEAR
S" x sin" FX$ PLACE  S" -10" FROM$ PLACE  S" 10" TO$ PLACE  SOLVE-FX
#FROOTS 7 = S" sin x = 0 seven times" CHECK
S" x foo" FX$ PLACE SOLVE-FX  FX-WHY 1 = S" a formula that does not work" CHECK
S" 3" NEQ$ PLACE  S" 2 1 -1 8" EQS PLACE  S" -3 -1 2 -11" EQS 64 + PLACE  S" -2 1 2 -3" EQS 128 + PLACE
SOLVE-LIN  LIN-WHY 0= S" three equations" CHECK
SOL F@ 2E0 1E-9 S" x" CHECK-NEAR  SOL FLOAT+ F@ 3E0 1E-9 S" y" CHECK-NEAR
SOL 2 FLOATS + F@ -1E0 1E-9 S" z" CHECK-NEAR  DETV -1E0 1E-9 S" the determinant" CHECK-NEAR
S" 2" NEQ$ PLACE  S" 1 1 2" EQS PLACE  S" 2 2 4" EQS 64 + PLACE
SOLVE-LIN  LIN-WHY -1 = S" no single answer" CHECK
-SOLVE-

\ ---------------------------------------------------------------- LC filters

MARKER -FILTER-
INCLUDE apps/tools/filter.fs
FILTER-SHEET
0 F-RESP CHOICE!  3E0 F-ORD PRESET  ORDER PROTOTYPE
1 G@ 1E0 1E-9 S" Butterworth g1" CHECK-NEAR  2 G@ 2E0 1E-9 S" Butterworth g2" CHECK-NEAR
1 F-RESP CHOICE!  0.1E0 F-RIP PRESET  5E0 F-ORD PRESET  ORDER PROTOTYPE
1 G@ 1.1468E0 1E-4 S" Chebyshev g1" CHECK-NEAR  2 G@ 1.3712E0 1E-4 S" Chebyshev g2" CHECK-NEAR
3 G@ 1.9750E0 1E-4 S" Chebyshev g3" CHECK-NEAR
4E0 F-ORD PRESET  ORDER PROTOTYPE  5 G@ 1.3554E0 1E-4 S" even order: the load" CHECK-NEAR
5E0 F-ORD PRESET  0 F-KIND CHOICE!  7.3E6 F-F1 PRESET  50E0 F-Z PRESET  FILTER-WORK
1 PART 500.06E-12 0.01E-12 S" C1" CHECK-NEAR FDROP
2 PART FDROP 1.4948E-6 0.0001E-6 S" L2" CHECK-NEAR
7.3E6 LOSS 0.1E0 1E-6 S" ripple at the cutoff" CHECK-NEAR
14.6E6 LOSS 34.848E0 0.01E0 S" loss an octave up" CHECK-NEAR
1 F-KIND CHOICE!  3.65E6 LOSS 34.848E0 0.01E0 S" high-pass an octave down" CHECK-NEAR
2 F-KIND CHOICE!  7.0E6 F-F1 PRESET  7.3E6 F-F2 PRESET  SETUP S" band-pass set up" CHECK
7.0E6 LOSS 0.1E0 1E-6 S" band-pass edge" CHECK-NEAR
-FILTER-

\ ---------------------------------------------------------------- the Smith chart

MARKER -SMITH-
INCLUDE apps/tools/smith.fs
WORK-POINTS 0 PT@ -0.6E0 1E-12 S" the load's x" CHECK-NEAR  0.5E0 1E-12 S" the load's r" CHECK-NEAR
S" 25-j30" TWO-NUMBERS 2 = S" R and X read" CHECK  -30E0 1E-12 S" X" CHECK-NEAR  25E0 1E-12 S" R" CHECK-NEAR
S" 120nH" PART? 1 = S" a coil read" CHECK  120E-9 1E-15 S" 120 nH" CHECK-NEAR
S" -j25" PART? 3 = S" a reactance read" CHECK  -25E0 1E-12 S" -j25" CHECK-NEAR
30E0 14.2E6 TWOPI F* F/ SER-L +STEP  WORK-POINTS
1 PT@ 0E0 1E-9 S" a coil cancels -j30" CHECK-NEAR  0.5E0 1E-9 S" r stays" CHECK-NEAR
90E0 LINE-ON +STEP  WORK-POINTS
2 PT@ 0E0 1E-9 S" a quarter wave: x" CHECK-NEAR  2E0 1E-9 S" a quarter wave turns 0.5 into 2" CHECK-NEAR
0E0 0E0 Z>GAMMA 0E0 1E-12 S" short: gamma im" CHECK-NEAR  -1E0 1E-12 S" short: gamma -1" CHECK-NEAR
0.5E0 0.5E0 Z>GAMMA GAMMA>Z 0.5E0 1E-12 S" round trip x" CHECK-NEAR  0.5E0 1E-12 S" round trip r" CHECK-NEAR
-SMITH-

\ ---------------------------------------------------------------- the star chart

MARKER -STARS-
INCLUDE apps/world/stars.fs
: POINTS$ ( -- c-addr u )   \ the eight points of the compass, as the list names them
  $CLEAR 8 0 DO I 45 * S>F COMPASS$ $+ BL $C+ LOOP $@ ;
POINTS$ S" N NE E SE S SW W NW " S" points of the compass" CHECK$
243E0 COMPASS$ S" SW" S" 243 degrees" CHECK$  350E0 COMPASS$ S" N" S" 350 degrees" CHECK$
-STARS-

\ ---------------------------------------------------------------- the almanac

MARKER -ALMANAC-
INCLUDE apps/world/almanac.fs
\ The Moon's lit part, from 1 December 2026: dark at the new moon, all lit
\ at the full moon, and about half lit halfway between them
FVALUES NEW-JD FULL-JD
2461375.5E0 FALSE TURN TO NEW-JD   NEW-JD TRUE TURN TO FULL-JD
NEW-JD LIT% 1E0 F< S" lit at the new moon" CHECK
FULL-JD LIT% 99E0 F> S" lit at the full moon" CHECK
NEW-JD FULL-JD F+ F2/ LIT% 50E0 8E0 S" lit at the first quarter" CHECK-NEAR
-ALMANAC-

\ ---------------------------------------------------------------- FreeCell

MARKER -FREECELL-
INCLUDE apps/games/freecell.fs
: CARD+ ( c -- )  DUP RANK$ $+  SUIT S" SHDC" DROP + C@ $C+ ;
: ROW$ ( row n -- c-addr u )   \ the first n columns of a row of the deal
  $CLEAR 0 ?DO DUP I 8 + SWAP CARD@ CARD+ I 7 < IF BL $C+ THEN LOOP DROP $@ ;
1 DEAL  0 8 ROW$ S" JD 2D 9H JC 5D 7H 7C 5H" S" deal 1, first row" CHECK$
6 4 ROW$ S" 6S 9C 2H 6H " S" deal 1, last row" CHECK$
617 DEAL  1 8 ROW$ S" 10D 7S QD AC 6D 8H AS KH" S" deal 617, second row" CHECK$
-FREECELL-

\ ---------------------------------------------------------------- chess

MARKER -CHESS-
INCLUDE apps/games/chess.fs
: PERFT ( depth -- n )   \ the positions a depth of moves leads to
  DUP 0= IF DROP 1 EXIT THEN
  MSP GENERATE MSP {: d base top :}
  0 top base ?DO I M@ MAKE LEGAL? IF d 1- RECURSE + THEN UNMAKE LOOP  base TO MSP ;
: PIECE-OF ( char -- piece )
  CASE [CHAR] P OF 1 ENDOF [CHAR] N OF 2 ENDOF [CHAR] B OF 3 ENDOF [CHAR] R OF 4 ENDOF
       [CHAR] Q OF 5 ENDOF [CHAR] K OF 6 ENDOF [CHAR] p OF 9 ENDOF [CHAR] n OF 10 ENDOF
       [CHAR] b OF 11 ENDOF [CHAR] r OF 12 ENDOF [CHAR] q OF 13 ENDOF [CHAR] k OF 14 ENDOF
       0 SWAP ENDCASE ;
: EMPTY-BOARD ( -- )  9 1 DO 8 0 DO 0 I J SQ SQ! LOOP LOOP ;
: CASTLE-BIT ( char -- n )
  CASE [CHAR] K OF 1 ENDOF [CHAR] Q OF 2 ENDOF [CHAR] k OF 4 ENDOF [CHAR] q OF 8 ENDOF 0 SWAP ENDCASE ;
: FEN ( c-addr u -- )   \ a position, as Forsyth-Edwards notation gives it
  {: a u | f r k :}
  NEW-BOARD EMPTY-BOARD  0 TO f  8 TO r  0 TO k
  BEGIN a k + C@ BL <> WHILE
    a k + C@ DUP [CHAR] / = IF DROP r 1- TO r 0 TO f ELSE
      DUP [CHAR] 1 [CHAR] 9 WITHIN IF [CHAR] 0 - f + TO f ELSE
        PIECE-OF DUP f r SQ SQ!
        DUP 7 AND 6 = IF f r SQ SWAP 8 AND KING! ELSE DROP THEN  f 1+ TO f THEN THEN
    k 1+ TO k REPEAT
  a k + 1+ C@ [CHAR] b = IF 8 ELSE 0 THEN TO SIDE  k 3 + TO k
  0 TO CASTLING
  BEGIN a k + C@ BL <> WHILE a k + C@ CASTLE-BIT CASTLING OR TO CASTLING k 1+ TO k REPEAT
  k 1+ TO k  a k + C@ [CHAR] - = IF 0 ELSE a k + C@ [CHAR] a - a k + 1+ C@ [CHAR] 0 - SQ THEN TO EP
  0 TO MSP ;
NEW-BOARD 0 TO MSP
1 PERFT 20 = S" perft 1" CHECK  2 PERFT 400 = S" perft 2" CHECK  3 PERFT 8902 = S" perft 3" CHECK
S" r3k2r/p1ppqpb1/bn2pnp1/3PN3/1p2P3/2N2Q1p/PPPBBPPP/R3K2R w KQkq - " FEN
1 PERFT 48 = S" Kiwipete perft 1" CHECK  2 PERFT 2039 = S" Kiwipete perft 2" CHECK
S" 8/2p5/3p4/KP5r/1R3p1k/8/4P1P1/8 w - - " FEN
3 PERFT 2812 = S" position 3, perft 3" CHECK
S" r3k2r/Pppp1ppp/1b3nbN/nP6/BBP1P3/q4N2/Pp1P2PP/R2Q1RK1 w kq - " FEN
2 PERFT 264 = S" position 4, perft 2" CHECK
S" 6k1/5ppp/8/8/8/8/8/R5K1 w - - " FEN  2 TO LEVEL
THINK DUP FROM 0 1 SQ = SWAP TO-SQ 0 8 SQ = AND S" mate in one: Ra8" CHECK
-CHESS-

\ ---------------------------------------------------------------- Sudoku

MARKER -SUDOKU-
INCLUDE apps/games/sudoku.fs
CREATE PUZZLE 81 ALLOT
: FULL-AND-RIGHT? ( -- flag )   \ is the answer a whole grid, every digit once a row, column and box?
  G PUZZLE 81 MOVE  SOLN G 81 MOVE  GIVENS 81 =  SETUP-MASKS AND  PUZZLE G 81 MOVE ;
: AGREES? ( -- flag )   \ do the puzzle's digits agree with its answer?
  TRUE 81 0 DO G I + C@ ?DUP IF SOLN I + C@ <> IF DROP FALSE THEN THEN LOOP ;
0 TO LEVEL MAKE  GIVENS 38 = S" an easy puzzle has 38 digits" CHECK
2 ANSWERS 1 = S" with one answer" CHECK  FULL-AND-RIGHT? S" and a right answer" CHECK
AGREES? S" that the digits agree with" CHECK
2 TO LEVEL MAKE  GIVENS 25 34 WITHIN S" a hard puzzle has few digits" CHECK
2 ANSWERS 1 = S" and one answer" CHECK  AGREES? S" that agrees" CHECK
: PUZZLE! ( c-addr u -- )   \ 81 squares: a digit, or . for none
  DROP 81 0 DO DUP I + C@ DUP [CHAR] . = IF DROP 0 ELSE [CHAR] 0 - THEN G I + C! LOOP DROP ;
S" 8..........36......7..9.2...5...7.......457.....1...3...1....68..85...1..9....4.." PUZZLE!
: FIRST-ROW$ ( -- c-addr u )  $CLEAR 9 0 DO SOLN I + C@ [CHAR] 0 + $C+ LOOP $@ ;
2 ANSWERS 1 = S" a very hard puzzle solved" CHECK
FIRST-ROW$ S" 812753649" S" its first row" CHECK$
-SUDOKU-

\ ---------------------------------------------------------------- the quiz

MARKER -QUIZ-
INCLUDE apps/games/quiz.fs
LOAD-ATLAS S" the atlas read" CHECK
: CAPITAL-OF ( c-addr u -- c-addr u flag )   \ a country's capital, as the quiz has it
  #LANDS 0 DO 2DUP I LAND$ COMPARE 0= IF 2DROP I CAPITAL? CAP$ COUNT ROT UNLOOP EXIT THEN LOOP
  2DROP S" " FALSE ;
S" France" CAPITAL-OF S" France has a capital" CHECK  S" Paris" S" Paris" CHECK$
S" Moldova" CAPITAL-OF DROP S" Chisinau" S" Chisinau, without the note" CHECK$
S" Burma" CAPITAL-OF NIP NIP 0= S" Burma left out" CHECK
S" Sri Lanka" CAPITAL-OF NIP NIP 0= S" Sri Lanka left out" CHECK
: SENSIBLE? ( -- flag )   \ the right answer is right, and the four differ
  NEW-QUESTION  SUBJECT CAPITAL? 0= IF FALSE EXIT THEN
  RIGHT ANSWER COUNT  KIND IF SUBJECT LAND$ ELSE CAP$ COUNT THEN COMPARE 0=
  #ANSWERS 0 DO #ANSWERS 0 DO
    I J <> IF I ANSWER COUNT J ANSWER COUNT COMPARE 0= IF DROP FALSE THEN THEN
  LOOP LOOP ;
: QUESTIONS ( n -- flag )  TRUE SWAP 0 DO SENSIBLE? AND LOOP ;
20 QUESTIONS S" twenty questions" CHECK
FREE-ATLAS
-QUIZ-

\ ---------------------------------------------------------------- the Z-machine

MARKER -ZMACHINE-
INCLUDE apps/games/zmachine.fs
8000 CONSTANT /HEARD   CREATE HEARD /HEARD ALLOT   0 VALUE #HEARD
: HEAR ( char -- )   \ what the story prints, kept to look through
  DUP 13 = IF DROP 10 THEN  #HEARD /HEARD < IF HEARD #HEARD + C! #HEARD 1+ TO #HEARD ELSE DROP THEN ;
' HEAR IS SCREEN-OUT
CREATE COMMANDS 200 ALLOT   0 VALUE #COMMANDS   0 VALUE CMD-AT
: COMMANDS! ( c-addr u -- )  DUP TO #COMMANDS COMMANDS SWAP MOVE  0 TO CMD-AT ;
: NEXT-COMMAND ( max -- c-addr u )   \ commands one after another, split by |
  DROP COMMANDS CMD-AT + 0
  BEGIN CMD-AT OVER + #COMMANDS < IF 2DUP + C@ [CHAR] | <> ELSE FALSE THEN WHILE 1+ REPEAT
  DUP 1+ CMD-AT + TO CMD-AT ;
' NEXT-COMMAND IS LINE-IN
: STORY-FILE ( c-addr u -- c-addr' u' )  <$ ZSTORIES COUNT $+ [CHAR] / $C+ $+ $> ;
: TEST-SAVE-NAME ( c-addr u -- flag )  2DROP S" ztest.sav" STORY-FILE SAVE-NAME 64 PLACE-MAX TRUE ;
' TEST-SAVE-NAME IS ASK-SAVE-NAME
: RUN-STORY ( c-addr u -- code )   \ how it ended: QUIT-CODE when it ended itself
  0 TO #HEARD  STORY-FILE OPEN-STORY ?DUP IF EXIT THEN
  START-STORY  ['] RUN CATCH  CLOSE-STORY ;
: HEARD? ( c-addr u -- flag )  HEARD #HEARD 2SWAP SEARCH NIP NIP ;
: OKS ( -- n )   \ how many checks said ok
  0 HEARD #HEARD BEGIN S"  ok " SEARCH WHILE ROT 1+ ROT ROT 4 /STRING REPEAT 2DROP ;
S" look|take box|take box|inventory|xyzzy|lamp|quit|" COMMANDS!
S" ztest.z3" RUN-STORY QUIT-CODE = S" version 3: the story ended itself" CHECK
S" FAIL" HEARD? 0= S" version 3: no check failed" CHECK  OKS 16 = S" version 3: 16 checks" CHECK
S" a packed string, -12345, an object: brass lamp" HEARD? S" version 3: text" CHECK
S" You carry: small box" HEARD? S" version 3: take and inventory" CHECK
S" You have it already." HEARD? S" version 3: an attribute set" CHECK
S" I don't know that word." HEARD? S" version 3: a word not in the dictionary" CHECK
S" a word I know, but not a command" HEARD? S" version 3: a word in it" CHECK
S" save|take box|inventory|restore|inventory|quit|" COMMANDS!
S" ztest.z3" RUN-STORY QUIT-CODE = S" version 3: save and restore ran" CHECK
S\" Saved.\n> Taken.\n> You carry: small box \n> Saved.\n> You carry: \n> Goodbye." HEARD?
  S" version 3: restore went back to the save" CHECK
S" look|take box|inventory|quit|" COMMANDS!
S" ztest.z5" RUN-STORY QUIT-CODE = S" version 5: the story ended itself" CHECK
S" FAIL" HEARD? 0= S" version 5: no check failed" CHECK  OKS 22 = S" version 5: 22 checks" CHECK
S" You carry: small box" HEARD? S" version 5: take and inventory" CHECK
S" save|take box|restore|inventory|quit|" COMMANDS!
S" ztest.z5" RUN-STORY QUIT-CODE = S" version 5: save and restore ran" CHECK
S\" Save gave 1\n> Taken.\n> Save gave 2\n> You carry: \n" HEARD? S" version 5: restore gave 2" CHECK
S" nothing.z5" RUN-STORY 0<> S" a story that is not there" CHECK
-ZMACHINE-

\ ---------------------------------------------------------------- gopher

MARKER -GOPHER-
INCLUDE apps/net/gopher.fs
\ A menu (written where the program keeps the menus it fetches): an item too
\ long for a line takes two, broken at a space; one without spaces is cut
MAX-ITEMS CELLS ALLOCATE DROP TO ITEMS  MAX-LINES 4 * ALLOCATE DROP TO LINES
MAX-ITEMS 2* ALLOCATE DROP TO FIRSTS
CREATE TAB-LN 120 ALLOT
: ITEM, ( c-addr u fid -- )   \ a line, with ~ for each tab
  >R TUCK TAB-LN SWAP MOVE
  DUP 0 ?DO TAB-LN I + C@ [CHAR] ~ = IF 9 TAB-LN I + C! THEN LOOP
  TAB-LN SWAP R> WRITE-LINE DROP ;
MENU-NAME W/O CREATE-FILE DROP
S" iShort~x~h~70" 2 PICK ITEM,
S" 1A rather long menu item that will not fit on one line of the screen~/s~h~70" 2 PICK ITEM,
S" i==================================================================~x~h~70" 2 PICK ITEM,
S" ." 2 PICK ITEM,  CLOSE-FILE DROP
INDEX-MENU INDEX-LINES
#ITEMS 3 = S" gopher: three items" CHECK  #LINES 5 = S" gopher: five lines" CHECK
1 FIRST-LINE 1 = S" gopher: the long item starts on line 1" CHECK  1 LAST-LINE 2 = S" ... and ends on 2" CHECK
1 LINE-PIECE 48 = SWAP 0= AND S" gopher: broken at the last space" CHECK
2 LINE-PIECE 18 = SWAP 49 = AND S" gopher: the rest" CHECK
3 LINE-PIECE 49 = SWAP 0= AND S" gopher: no space: cut at the width" CHECK
4 LINE-PIECE 17 = SWAP 49 = AND S" gopher: the rest of it" CHECK
CLOSE-MENU  MENU-NAME DELETE-FILE DROP
\ A text's closing full stop is taken off; a full stop at the end of a sentence is not
: TEXT, ( c-addr u -- )  TEXT-NAME W/O CREATE-FILE DROP >R R@ WRITE-FILE DROP R> CLOSE-FILE DROP ;
: TEXT-SIZE ( -- n )  TEXT-NAME R/O OPEN-FILE DROP DUP FILE-SIZE DROP D>S SWAP CLOSE-FILE DROP ;
S\" Hello\r\n.\r\n" TEXT, TEXT-NAME END-DOT TEXT-SIZE 7 = S" gopher: the full stop line off" CHECK
S\" The end.\r\n" TEXT, TEXT-NAME END-DOT TEXT-SIZE 10 = S" gopher: a sentence's full stop kept" CHECK
S\" .\n" TEXT, TEXT-NAME END-DOT TEXT-SIZE 0= S" gopher: a text of only the full stop" CHECK
TEXT-NAME DELETE-FILE DROP
FIRSTS FREE DROP LINES FREE DROP ITEMS FREE DROP
-GOPHER-

\ ---------------------------------------------------------------- the calculator

MARKER -CALC-
INCLUDE apps/tools/calc.fs
: CALC-CLEAR ( -- )  BEGIN FDEPTH WHILE FDROP REPEAT  0 TO #CALC-IN  0 CALC-MSG C! ;
: TYPE-KEYS ( c-addr u -- )  BOUNDS ?DO I C@ CALC-KEY LOOP ;
: X= ( c-addr u -- ) ( F: want -- )  FDEPTH 1 > IF FOVER ELSE 0E0 THEN FSWAP 1E-9 CHECK-NEAR ;
TRUE TO DEGREES?  FALSE TO ALG?  CALC-CLEAR
S" 3 4" TYPE-KEYS CHAR + CALC-KEY  7E0 S" RPN: 3 4 + is 7" X=
K-TAB CALC-KEY  ALG? S" Tab: algebraic entry" CHECK
S" 2*(3+4)^2" TYPE-KEYS K-ENTER CALC-KEY  98E0 S" 2*(3+4)^2 is 98" X=
FDEPTH 2 = S" one answer more" CHECK
S" *2=" TYPE-KEYS  196E0 S" *2 starts from the answer" X=
S" sin(30)+ans/392" TYPE-KEYS K-ENTER CALC-KEY  1E0 S" sin(30)+ans/392" X=
FDEPTH 4 = S" four answers" CHECK
S" (1+" TYPE-KEYS K-ENTER CALC-KEY  FDEPTH 4 = CALC-MSG COUNT S" Check the formula" COMPARE 0= AND S" a bad formula is not worked out" CHECK
S" 2+nothing" TYPE-KEYS K-ENTER CALC-KEY  FDEPTH 4 = CALC-MSG COUNT S" Unknown word" COMPARE 0= AND S" an unknown name changes nothing" CHECK
K-TAB CALC-KEY  ALG? 0= S" Tab: back to RPN" CHECK
CALC-CLEAR
-CALC-

\ ---------------------------------------------------------------- the grapher

MARKER -GRAPH-
INCLUDE apps/tools/graph.fs
: Y-AT ( c-addr u -- ) ( F: x -- y )   \ the formula at x, or a huge number if it is not one
  EXPR 54 PLACE-MAX COMPILE-EXPR TO X  PLOT-XT IF PLOT-XT EXECUTE ELSE 1E30 THEN ;
FALSE TO DEGREES?
3E0 S" x^2 - 2" Y-AT 7E0 1E-9 S" the grapher: x^2 - 2 as on paper" CHECK-NEAR
3E0 S" x sq 2 -" Y-AT 7E0 1E-9 S" the grapher: x sq 2 - in RPN" CHECK-NEAR
1E0 S" 1/(x^2 + 1)" Y-AT 0.5E0 1E-9 S" the grapher: 1/(x^2 + 1)" CHECK-NEAR
1E0 S" sin(" Y-AT 1E30 1E20 S" the grapher: sin( is no formula" CHECK-NEAR
-GRAPH-

\ ---------------------------------------------------------------- summary

CR .( programs checks: ) #PASSED @ . .( passed, ) #FAILED @ . .( failed) CR
DEPTH 0= FDEPTH 0= AND 0= [IF] .( FAIL: stacks not empty ) .S F.S CR [THEN]
