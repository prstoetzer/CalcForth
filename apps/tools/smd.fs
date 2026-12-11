\ smd.fs -- the codes printed on surface-mount resistors, capacitors and
\ inductors: what a code means, and the codes for a value.
\ A CalcForth tool: TOOLS, or  INCLUDE apps/tools/smd.fs  then  SMD
\
\ Resistors: 3 digits (472 = 47 and 2 zeros), 4 digits (4702), R for the
\ decimal point (4R7, R10) and EIA-96 for 1% parts (01C = 100 x 100).
\ Capacitors, in pF: 3 digits (104 = 100 nF; 8 and 9 multiply by 0.01
\ and 0.1), R, and EIA-198, a letter and a digit (S5 = 4.7 x 10^5).
\ Inductors, in uH: 3 digits (101 = 100 uH), R, and N for nH (47N).

REQUIRE apps/lib/form.fs
DECIMAL

1 CONSTANT S-PART  2 CONSTANT S-CODE  3 CONSTANT S-VAL
6 CONSTANT S-IN  7 CONSTANT S-C3  8 CONSTANT S-C4  9 CONSTANT S-EIA
10 CONSTANT S-E12  11 CONSTANT S-E24  12 CONSTANT S-E96

CREATE CODE$ 12 ALLOT   0 CODE$ C!
CREATE B3 16 ALLOT   CREATE B4 16 ALLOT   CREATE BE 16 ALLOT

: PART-NAME ( i -- c-addr u )
  CASE 0 OF S" resistor" ENDOF 1 OF S" capacitor" ENDOF S" inductor" ROT ENDCASE ;
: PART ( -- 0..2 )  S-PART CHOICE ;
: UNIT-SCALE ( F: -- r )   \ the unit codes count in: ohms, pF, uH
  PART CASE 0 OF 1E0 ENDOF 1 OF 1E-12 ENDOF 1E-6 ROT ENDCASE ;
: TEN^ ( n -- ) ( F: -- r )  S>F FALOG ;

\ ---------------------------------------------------------------- code to value

: DIGIT? ( char -- flag )  [CHAR] 0 - 10 U< ;
: ALL-DIGITS? ( c-addr u -- flag )
  DUP 0= IF NIP EXIT THEN  TRUE -ROT OVER + SWAP ?DO I C@ DIGIT? AND LOOP ;
: NUMBER ( c-addr u -- n )  0 0 2SWAP >NUMBER 2DROP D>S ;

\ EIA-96 multipliers: Z 0.001, Y 0.01, X and S 0.1, A 1, B and H 10, C 100,
\ D 1000, E and F more (R, also used for 0.01, is taken as the point)
: EIA96-POWER ( char -- n true | false )
  >UPPER  S" ZYXSABHCDEF" 0 ?DO 2DUP I + C@ = IF
    2DROP  S" 01223445678" DROP I + C@ [CHAR] 0 - 3 -  TRUE UNLOOP EXIT THEN LOOP
  2DROP FALSE ;
\ EIA-198 letters: the E24 values, then the halves between them
: E24-LETTERS ( -- c-addr u )  S" ABCDEFGHJKLMNPQRSTUVWXYZ" ;
: LOWER-LETTER ( char -- tenths | 0 )   \ a, b ... : 2.5, 3.5 ... (c and g in some tables)
  CASE [CHAR] a OF 25 ENDOF [CHAR] b OF 35 ENDOF [CHAR] c OF 35 ENDOF
       [CHAR] d OF 40 ENDOF [CHAR] e OF 45 ENDOF [CHAR] f OF 50 ENDOF
       [CHAR] m OF 60 ENDOF [CHAR] n OF 70 ENDOF [CHAR] t OF 80 ENDOF
       [CHAR] y OF 90 ENDOF [CHAR] g OF 90 ENDOF 0 SWAP ENDCASE ;
: EIA198-TENTHS ( char -- tenths | 0 )   \ the value a letter stands for, times 10
  E24-LETTERS 0 ?DO 2DUP I + C@ = IF 2DROP I CELLS E24-TABLE + @ 10 / UNLOOP EXIT THEN LOOP
  DROP LOWER-LETTER ;

\ The point marked by a letter: 4R7, R47, 47N (n: nano, for inductors)
CREATE NUMB 20 ALLOT
: POINT-CODE ( c-addr u char -- flag ) ( F: -- r | )
  {: a u c | n :}
  u 15 > IF FALSE EXIT THEN
  0 TO n  a u 0 ?DO DUP I + C@ >UPPER c = IF 1 n + TO n THEN LOOP DROP
  n 1 <> IF FALSE EXIT THEN
  [CHAR] 0 NUMB C!  a NUMB 1+ u MOVE  [CHAR] 0 NUMB u + 1+ C!     \ 0 4.7 0: >FLOAT takes it
  u 1+ 1 DO NUMB I + C@ >UPPER c = IF [CHAR] . NUMB I + C! THEN
    NUMB I + C@ DUP DIGIT? SWAP [CHAR] . = OR 0= IF FALSE UNLOOP EXIT THEN LOOP
  NUMB u 2 + >FLOAT ;
: IN-SET? ( char c-addr u -- flag )  ROT {: c :} FALSE -ROT OVER + SWAP ?DO I C@ c = OR LOOP ;
: TOLERANCE? ( char -- flag )  >UPPER S" BCDFGJKMZ" IN-SET? ;

\ What the code means, in the part's base unit; the note says how
: DECODE ( c-addr u -- flag ) ( F: -- r | )
  TRIM {: a u :}
  u 0= IF FALSE EXIT THEN
  PART 0= u 3 = AND IF a 2 ALL-DIGITS? IF a 2 + C@ EIA96-POWER IF   \ EIA-96
    a 2 NUMBER 1- DUP 0 96 WITHIN IF 96 E-VALUE S>F TEN^ F*
      S" EIA-96: 01-96 give 100-976, the letter a power" SHEET-NOTE TRUE EXIT THEN
    2DROP FALSE EXIT THEN THEN THEN
  PART 1 = u 2 = AND IF a C@ EIA198-TENTHS  a 1+ C@ DIGIT? AND  ?DUP IF   \ EIA-198
    S>F 10E0 F/  a 1+ C@ [CHAR] 0 - DUP 9 = IF DROP -1 THEN TEN^ F*
    S" EIA-198: the letter a value, the digit a power" SHEET-NOTE TRUE EXIT THEN
    THEN
  PART 2 = IF a u [CHAR] N POINT-CODE IF 1E-3 F*  S" N marks the point, in nH" SHEET-NOTE TRUE EXIT THEN THEN
  a u [CHAR] R POINT-CODE IF S" R marks the decimal point" SHEET-NOTE TRUE EXIT THEN
  PART 0<> u 4 = AND IF a 3 + C@ TOLERANCE? IF a 3 ALL-DIGITS? IF 3 TO u THEN THEN THEN  \ 104K
  a u ALL-DIGITS? 0= IF FALSE EXIT THEN
  u 3 < IF a u NUMBER S>F S" A plain number" SHEET-NOTE TRUE EXIT THEN
  u 4 > IF FALSE EXIT THEN
  a u 1- NUMBER S>F  a u + 1- C@ [CHAR] 0 -
  PART 1 = OVER 7 > AND IF 10 - TEN^ F*  S" 8 and 9 multiply by 0.01 and 0.1" SHEET-NOTE TRUE EXIT THEN
  TEN^ F*
  u 3 = IF S" Two digits, then how many zeros" ELSE S" Three digits, then how many zeros" THEN
  SHEET-NOTE TRUE ;

\ ---------------------------------------------------------------- value to codes

\ v rounded to d significant digits: v = m x 10^(e-d+1), m having d digits
: SIG-M ( d -- m e ) ( F: v -- )
  {: d | e top :}
  FDUP FLOG FLOOR F>S TO e  1 d 0 ?DO 10 * LOOP TO top
  e d - 1+ TEN^ F/ FROUND F>S
  DUP top < 0= IF 10 / e 1+ TO e THEN  e ;
: CODE-VALUE ( m d e -- ) ( F: -- v )  SWAP - 1+ TEN^ S>F F* ;
\ m (d digits, the first worth 10^e) with char c where the point goes
: POINT$ ( m d e c -- )
  {: m d e c | k :}  e 1+ TO k
  m 0 <# #S #>
  k 0> IF OVER k $+ c $C+ k /STRING $+
  ELSE c $C+ k NEGATE 0 ?DO [CHAR] 0 $C+ LOOP $+ THEN ;
: ~? ( F: v code-value -- )   \ a ~ first when the code is only near
  FOVER F- FSWAP F/ FABS 0.001E0 F> IF [CHAR] ~ $C+ THEN ;
: >BUF ( buf -- )  $@ ROT 15 PLACE-MAX ;

\ Digits and a power of ten, or the point for small values (2 or 3 digits)
: DIGITS-CODE ( d c buf -- ) ( F: v -- )
  {: d c buf | m e :}
  <$ FDUP F0= IF FDROP d 0 DO [CHAR] 0 $C+ LOOP S" 0" $+ buf >BUF $> 2DROP EXIT THEN
  FDUP d SIG-M TO e TO m
  FDUP m d e CODE-VALUE ~?  FDROP
  e d 1- < IF m d e c POINT$
  ELSE e d - 1+ DUP 9 > IF DROP 0 $CUR ! S" -" $+ ELSE m 0 <# #S #> $+ [CHAR] 0 + $C+ THEN THEN
  buf >BUF $> 2DROP ;

\ An inductor under 100 nH: 47N, 4N7
: NH-CODE ( F: nh -- )  2 SIG-M {: m e :}  <$ m 2 e [CHAR] N POINT$ B3 >BUF $> 2DROP ;

\ EIA-96, for a value in the E96 series
: EIA96$ ( F: ohms -- )
  {: | m e ix :}
  <$ FDUP 3 SIG-M TO e TO m  -1 TO ix
  96 0 DO I 96 E-VALUE m - ABS 1 < IF I TO ix LEAVE THEN LOOP   \ to the nearest unit
  ix 0< IF FDROP S" not E96" $+ BE >BUF $> 2DROP EXIT THEN
  FDROP  e 2 - DUP -3 6 WITHIN 0= IF DROP S" -" $+ ELSE
    ix 1+ 0 <# # # #> $+  S" ZYXABCDEF" DROP + 3 + C@ $C+ THEN
  BE >BUF $> 2DROP ;
\ EIA-198, in pF
: EIA198$ ( F: pf -- )
  {: | m e l :}
  <$ FDUP 2 SIG-M TO e TO m  FDUP m 2 e CODE-VALUE ~? FDROP
  0 TO l  24 0 DO I CELLS E24-TABLE + @ 10 / m = IF E24-LETTERS DROP I + C@ TO l LEAVE THEN LOOP
  l 0= IF S" abdefmnty" 0 ?DO DUP I + C@ LOWER-LETTER m = IF DUP I + C@ TO l LEAVE THEN LOOP DROP THEN
  l 0= e -1 9 WITHIN 0= OR IF 0 $CUR ! S" -" $+ ELSE l $C+  e DUP 0< IF DROP 9 THEN [CHAR] 0 + $C+ THEN
  BE >BUF $> 2DROP ;

: $C3 ( F: r -- )  FDROP B3 COUNT $+ ;
: $C4 ( F: r -- )  FDROP B4 COUNT $+ ;
: $CE ( F: r -- )  FDROP BE COUNT $+ ;

: UNITS ( -- )   \ the rows' units for the part
  PART CASE 0 OF OHM$ ENDOF 1 OF S" F" ENDOF S" H" ROT ENDCASE {: a u :}
  a u S-VAL UNIT!  a u S-IN UNIT!  a u S-E12 UNIT!  a u S-E24 UNIT!  a u S-E96 UNIT!
  PART 0= IF S" 4-digit code" ELSE S" -" THEN S-C4 LABEL!
  PART CASE 0 OF S" EIA-96 code" ENDOF 1 OF S" EIA-198 code" ENDOF S" -" ROT ENDCASE S-EIA LABEL! ;

-1 VALUE LAST-PART
: SMD-WORK ( -- )
  UNITS
  PART LAST-PART <> IF   \ another kind of part: a value of its own kind to start from
    PART TO LAST-PART  PART CASE 0 OF 4.7E3 ENDOF 1 OF 4.7E-9 ENDOF 4.7E-6 ENDCASE S-IN PRESET THEN
  S-CODE TEXT$ NIP IF
    S-CODE TEXT$ DECODE IF UNIT-SCALE F* S-VAL RESULT ELSE
      S-VAL NO-RESULT  PART CASE 0 OF S" Not a resistor code" ENDOF 1 OF S" Not a capacitor code" ENDOF
        S" Not an inductor code" ROT ENDCASE SHEET-NOTE THEN
  ELSE S-VAL NO-RESULT THEN
  S-IN SET? 0= S-IN VAL F0< OR IF S-E96 1+ S-C3 DO I NO-RESULT LOOP EXIT THEN
  S-IN VAL UNIT-SCALE F/                            ( F: v in ohms, pF or uH )
  PART 2 = FDUP 0.0995E0 F< AND FDUP F0> AND IF
    FDUP 1E3 F* NH-CODE ELSE FDUP 2 [CHAR] R B3 DIGITS-CODE THEN
  0E0 S-C3 RESULT
  PART 0= IF FDUP 3 [CHAR] R B4 DIGITS-CODE 0E0 S-C4 RESULT ELSE S-C4 NO-RESULT THEN
  PART 2 = FDUP F0= OR IF FDROP S-EIA NO-RESULT ELSE
    PART 0= IF EIA96$ ELSE EIA198$ THEN 0E0 S-EIA RESULT THEN
  S-IN VAL F0> IF
    S-IN VAL 12 E-NEAREST S-E12 RESULT  S-IN VAL 24 E-NEAREST S-E24 RESULT
    S-IN VAL 96 E-NEAREST S-E96 RESULT
  ELSE S-E12 NO-RESULT S-E24 NO-RESULT S-E96 NO-RESULT THEN ;

: SMD-HELP ( -- )
  S" SMD codes" TEXT-PAGE
  S" Resistors, in ohms" PAGE-LINE
  S"   472 = 47 and 2 zeros, 4k7;  4702 = 47k" PAGE-LINE
  S"   4R7 = 4.7;  R10 = 0.1;  000 = a jumper" PAGE-LINE
  S"   EIA-96 (1%): 01C = 100 x 100 = 10k; letters" PAGE-LINE
  S"   Z .001  Y .01  X,S .1  A 1  B,H 10  C 100" PAGE-LINE
  S"   D 1k  E 10k  F 100k  (R is taken as the point)" PAGE-LINE
  S" Capacitors, in pF" PAGE-LINE
  S"   104 = 100000 pF = 100 nF; 479 = 4.7 pF" PAGE-LINE
  S"   (8: x 0.01, 9: x 0.1); a last letter such as K" PAGE-LINE
  S"   is the tolerance.  EIA-198: S5 = 4.7 x 10^5," PAGE-LINE
  S"   letters A-Z the E24 values, a-y the halves." PAGE-LINE
  S" Inductors, in uH" PAGE-LINE
  S"   101 = 100 uH;  4R7 = 4.7 uH;  47N = 47 nH" PAGE-LINE
  S" ~ marks a code that is only near the value." PAGE-LINE
  WAIT-PAGE ;

: SMD-SHEET ( -- )   \ the sheet, with its first values
  S" SMD codes" NEW-SHEET
  S" Code to value" HEAD-ROW
  S" Part" ['] PART-NAME 3 CHOICE-ROW
  S" Code" CODE$ 12 TEXT-ROW
  S" Value" OHM$ 5 SIG OUT-ROW
  GAP-ROW
  S" Value to codes" HEAD-ROW
  S" Value" OHM$ 4 SIG IN-ROW
  S" 3-digit code" 0 0 ['] $C3 OUT-ROW
  S" 4-digit code" 0 0 ['] $C4 OUT-ROW
  S" EIA-96 code" 0 0 ['] $CE OUT-ROW
  S" Nearest E12" OHM$ 3 SIG OUT-ROW
  S" Nearest E24" OHM$ 3 SIG OUT-ROW
  S" Nearest E96" OHM$ 3 SIG OUT-ROW
  S" 472" CODE$ PLACE  -1 TO LAST-PART
  4.7E3 S-IN PRESET ;
: SMD ( -- )
  SMD-SHEET
  ['] SMD-HELP IS SHEET-HELP
  ['] SMD-WORK RUN-SHEET ;
