\ eng.fs -- engineering numbers: SI prefixes in and out, decibels,
\ standard resistor and capacitor values (E-series), physical constants.
\ CalcForth apps library.   REQUIRE apps/lib/eng.fs
\
\   S" 4k7" SI>F DROP F.          \ 4700.
\   4.7E-6 4 ENG$ TYPE            \ 4.7u  (with the micro sign on the screen)
\   5.1E3 24 E-NEAREST F.         \ 5100.  the nearest E24 value

REQUIRE apps/lib/util.fs
DECIMAL

\ ---------------------------------------------------------------- constants

299792458E0      FCONSTANT C0      \ the speed of light, m/s
1.25663706212E-6 FCONSTANT MU0     \ the magnetic constant, H/m
8.8541878128E-12 FCONSTANT EPS0    \ the electric constant, F/m
1.380649E-23     FCONSTANT K-BOLTZ \ the Boltzmann constant, J/K

\ Characters of the PicoCalc's fonts 1 and 2 beyond ASCII
176 CONSTANT CH-DEG   177 CONSTANT CH-PM   178 CONSTANT CH-SQ   181 CONSTANT CH-MICRO
215 CONSTANT CH-TIMES 247 CONSTANT CH-DIV
CREATE (DEG) 1 C, CH-DEG C,   CREATE (OHM) 3 C, CHAR o C, CHAR h C, CHAR m C,
: DEG$ ( -- c-addr u )  (DEG) COUNT ;     \ the unit "°"
: OHM$ ( -- c-addr u )  (OHM) COUNT ;     \ the unit "ohm"

\ ---------------------------------------------------------------- SI prefixes

: SI-EXP ( char -- n true | false )   \ a prefix letter's power of ten
  CASE
    [CHAR] f OF -15 TRUE ENDOF  [CHAR] p OF -12 TRUE ENDOF  [CHAR] n OF -9 TRUE ENDOF
    [CHAR] u OF -6 TRUE ENDOF   CH-MICRO OF -6 TRUE ENDOF   [CHAR] m OF -3 TRUE ENDOF
    [CHAR] k OF 3 TRUE ENDOF    [CHAR] K OF 3 TRUE ENDOF    [CHAR] M OF 6 TRUE ENDOF
    [CHAR] G OF 9 TRUE ENDOF    [CHAR] T OF 12 TRUE ENDOF
    [CHAR] R OF 0 TRUE ENDOF    [CHAR] r OF 0 TRUE ENDOF
    FALSE SWAP
  ENDCASE ;
: SI-LETTER ( n -- char )   \ the prefix for a power of ten, a multiple of 3
  CASE -15 OF [CHAR] f ENDOF -12 OF [CHAR] p ENDOF -9 OF [CHAR] n ENDOF -6 OF CH-MICRO ENDOF
       -3 OF [CHAR] m ENDOF 3 OF [CHAR] k ENDOF 6 OF [CHAR] M ENDOF 9 OF [CHAR] G ENDOF
       12 OF [CHAR] T ENDOF  BL SWAP
  ENDCASE ;

CREATE NUMBUF 40 ALLOT
: NUM-END ( c-addr u -- n )   \ how many characters at the start belong to a number
  {: a u | i c :}
  BEGIN i u < WHILE
    a i + C@ TO c
    c [CHAR] 0 - 10 U<  c [CHAR] . = OR  c [CHAR] - = OR  c [CHAR] + = OR 0= IF
      c [CHAR] e = c [CHAR] E = OR 0= IF i EXIT THEN          \ e or E: an exponent,
      i 1+ u < 0= IF i EXIT THEN                              \ if a digit or sign follows
      a i + 1+ C@ TO c
      c [CHAR] 0 - 10 U<  c [CHAR] - = OR  c [CHAR] + = OR 0= IF i EXIT THEN
    THEN
    i 1+ TO i
  REPEAT i ;

\ A number as an engineer writes it: 4.7k 4k7 100n 2.2u 14.074M 47R -12.5 1e-6.
\ A prefix letter right after the digits scales the number (u is micro); with
\ digits after it, it is also the decimal point. Anything after that, such as
\ a unit (14.074MHz, 50 ohm), is ignored.
: SI>F ( c-addr u -- flag ) ( F: -- r | )
  TRIM DUP 0= OVER 38 > OR IF 2DROP FALSE EXIT THEN
  {: a u | n e :}
  a u NUM-END TO n
  n 0= IF                                            \ R47, n33: a leading prefix letter
    a C@ SI-EXP 0= IF FALSE EXIT THEN DROP
    a 1+ u 1- NUM-END 0= IF FALSE EXIT THEN
    [CHAR] 0 NUMBUF C!  a 1- TO a  u 1+ TO u  1 TO n      \ as if it were 0R47
  ELSE a NUMBUF n MOVE THEN
  n u < IF a n + C@ SI-EXP IF                       \ a prefix letter after the digits
    TO e
    a n + 1+ u n - 1- NUM-END ?DUP IF                \ digits after it, as in 4k7
      [CHAR] . NUMBUF n + C!  a n + 1+ NUMBUF n + 1+ 2 PICK MOVE  n + 1+ TO n
    THEN
  THEN THEN
  NUMBUF n >FLOAT 0= IF FALSE EXIT THEN
  e S>F FALOG F* TRUE ;

\ Drop the zeros at the end of a decimal fraction that starts at character
\ start of the string being built
: $TRIM0 ( start -- )
  FALSE  $@ ROT /STRING 0 ?DO DUP I + C@ [CHAR] . = IF NIP TRUE SWAP LEAVE THEN LOOP DROP
  0= IF EXIT THEN
  BEGIN $@ + 1- C@ [CHAR] 0 = WHILE -1 $CUR +! REPEAT
  $@ + 1- C@ [CHAR] . = IF -1 $CUR +! THEN ;

\ Add r to the string being built with digits significant digits, scaled for
\ an SI prefix; char is the prefix letter, or a space for none
: (ENG) ( digits -- char ) ( F: r -- )
  1 MAX 9 MIN >R
  FDUP FDUP F= 0= IF FDROP R> DROP [CHAR] ? $C+ BL EXIT THEN          \ not a number
  FDUP FABS 1E-18 F< IF FDROP R> DROP [CHAR] 0 $C+ BL EXIT THEN
  FDUP F0< IF [CHAR] - $C+ FABS THEN
  FDUP FDUP F- F0= 0= IF FDROP R> DROP S" inf" $+ BL EXIT THEN        \ infinite
  FDUP 1E16 F> IF FDROP R> DROP S" huge" $+ BL EXIT THEN
  FDUP FLOG 3E0 F/ FLOOR F>S 3 * -15 MAX 12 MIN                    ( e ) ( F: r )
  BEGIN
    FDUP DUP NEGATE S>F FALOG F*                                    ( e ) ( F: r m )
    FDUP 10E0 F< IF 1 ELSE FDUP 100E0 F< IF 2 ELSE 3 THEN THEN  R@ SWAP - 0 MAX
    DUP S>F FALOG FSWAP FOVER F* FROUND FSWAP F/                    ( e dec ) ( F: r m' )
    FDUP 1000E0 F< 0=  2 PICK 12 < AND
  WHILE FDROP DROP 3 + REPEAT
  FNIP $CUR @ >R F>$ $+ R> $TRIM0  SI-LETTER  R> DROP ;

\ r with digits significant digits and an SI prefix: 4.7k 14.074M 100n 0
: ENG$ ( digits -- c-addr u ) ( F: r -- )  <$ (ENG) DUP BL = IF DROP ELSE $C+ THEN $> ;

\ Add r to the string being built with digits significant digits and no
\ prefix: 20.12 0.0591 1235 (very large numbers get a prefix after all)
: (PLAIN) ( digits -- ) ( F: r -- )
  1 MAX 9 MIN {: d :}
  FDUP FDUP F= 0= IF FDROP [CHAR] ? $C+ EXIT THEN
  FDUP FABS 1E15 F< 0= IF d (ENG) DUP BL = IF DROP ELSE $C+ THEN EXIT THEN
  FDUP FABS 1E-30 F< IF FDROP [CHAR] 0 $C+ EXIT THEN
  d 1- FDUP FABS FLOG FLOOR F>S - 0 MAX 12 MIN
  $CUR @ >R F>$ $+ R> $TRIM0 ;
: PLAIN$ ( digits -- c-addr u ) ( F: r -- )  <$ (PLAIN) $> ;


\ A length in metres, typed with a unit or without: 25 or 25m (metres),
\ 25mm 2.5cm 1.2km 384M (SI prefixes), 66ft or 66' (feet), 12in or 12"
\ (inches), 2mi (miles)
: LEN>F ( c-addr u -- flag ) ( F: -- metres | )
  TRIM 2DUP NUM-END DUP 0= IF DROP 2DROP FALSE EXIT THEN
  {: a u n :}
  a n >FLOAT 0= IF FALSE EXIT THEN
  a u n /STRING TRIM  DUP 0= IF 2DROP TRUE EXIT THEN          \ no unit: metres
  OVER C@ DUP [CHAR] ' = SWAP >UPPER [CHAR] F = OR IF 2DROP 0.3048E0 F* TRUE EXIT THEN
  OVER C@ [CHAR] " =  >R 2DUP S" in" PREFIX? R> OR IF 2DROP 0.0254E0 F* TRUE EXIT THEN
  2DUP S" mi" PREFIX? IF 2DROP 1609.344E0 F* TRUE EXIT THEN
  2DUP S" cm" PREFIX? IF 2DROP 0.01E0 F* TRUE EXIT THEN
  2DUP S" mm" PREFIX? IF 2DROP 1E-3 F* TRUE EXIT THEN
  OVER C@ [CHAR] m = IF 2DROP TRUE EXIT THEN                   \ m alone: metres
  2DROP FDROP a u SI>F ;

\ A radio frequency in hertz, typed as a ham would: a plain number is in MHz
\ (14.2), unless it is 100000 or more (14200000, in hertz); a prefix says
\ otherwise (7125k, 2.4G, 14.2M)
: RF>F ( c-addr u -- flag ) ( F: -- hz | )
  TRIM 2DUP NUM-END OVER = IF
    SI>F DUP IF FDUP FABS 1E5 F< IF 1E6 F* THEN THEN EXIT THEN
  SI>F ;

\ ---------------------------------------------------------------- decibels

: >DB ( F: power-ratio -- dB )   FLOG 10E0 F* ;
: DB> ( F: dB -- power-ratio )   10E0 F/ FALOG ;
: >DBV ( F: voltage-ratio -- dB )  FLOG 20E0 F* ;
: DBV> ( F: dB -- voltage-ratio )  20E0 F/ FALOG ;
: W>DBM ( F: watts -- dBm )  1E3 F* >DB ;
: DBM>W ( F: dBm -- watts )  DB> 1E-3 F* ;

\ ---------------------------------------------------------------- E-series

\ The E24 values (E12, E6 and E3 are every 2nd, 4th and 8th of them)
CREATE E24-TABLE  100 , 110 , 120 , 130 , 150 , 160 , 180 , 200 , 220 , 240 , 270 , 300 ,
                  330 , 360 , 390 , 430 , 470 , 510 , 560 , 620 , 680 , 750 , 820 , 910 ,
: E-COUNT? ( n -- flag )   \ a series this file knows: 3 6 12 24 48 96 192
  DUP 3 = OVER 6 = OR OVER 12 = OR OVER 24 = OR OVER 48 = OR OVER 96 = OR SWAP 192 = OR ;
: E-VALUE ( i n -- u )   \ value i of series En, as 100 to 990 (or 100 to 976 ...)
  DUP 25 < IF 24 SWAP / * CELLS E24-TABLE + @ EXIT THEN
  OVER 185 = OVER 192 = AND IF 2DROP 920 EXIT THEN        \ the one exception, in E192
  SWAP S>F S>F F/ FALOG 100E0 F* FROUND F>S ;

\ The value of series n nearest to r (nearest as a ratio), for r > 0
FVALUES EN-SCALE EN-M EN-ERR
: E-NEAREST ( n -- ) ( F: r -- r' )
  {: n :}
  FDUP FLOG FLOOR FALOG TO EN-SCALE  EN-SCALE F/ 100E0 F* TO EN-M      \ 100 <= m < 1000
  1000  EN-M 1000E0 F/ FLN FABS TO EN-ERR                              \ the next decade's 100
  n 0 DO
    EN-M I n E-VALUE S>F F/ FLN FABS
    FDUP EN-ERR F< IF TO EN-ERR DROP I n E-VALUE ELSE FDROP THEN
  LOOP
  S>F EN-SCALE F* 100E0 F/ ;
