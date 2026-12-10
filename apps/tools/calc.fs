\ calc.fs -- an RPN scientific calculator, with the stack in view
\ A CalcForth tool: TOOLS, or  INCLUDE apps/tools/calc.fs  then  CALC
\
\ Its stack is CalcForth's float stack. Type numbers (with SI prefixes:
\ 4k7, 100n) and names such as sin, sqrt or par, separated by spaces; Enter
\ works out the line. + - * / and ^ work straight away, as on an HP
\ calculator. Any CalcForth word can be used as well.

REQUIRE apps/lib/rpn.fs
REQUIRE apps/lib/screen.fs
DECIMAL

CREATE CALC-IN 54 ALLOT   0 VALUE #CALC-IN       \ the line being typed
CREATE CALC-LAST 54 ALLOT   0 CALC-LAST C!       \ the last line worked out
CREATE CALC-MSG 54 ALLOT   0 CALC-MSG C!
0 VALUE CALC-DONE
12 CONSTANT CALC-SHOWN                          \ levels shown, X lowest

: $SCI ( F: r -- )   \ add r with 12 significant digits, plain or with an exponent
  FDUP FDUP F= 0= IF FDROP [CHAR] ? $C+ EXIT THEN
  FDUP FDUP F- F0= 0= IF F0< IF S" -inf" ELSE S" inf" THEN $+ EXIT THEN   \ infinite
  FDUP F0= IF FDROP [CHAR] 0 $C+ EXIT THEN
  FDUP FABS 1E-4 F< FDUP FABS 1E10 F< 0= OR IF             \ 1.23456789012E-5
    FDUP F0< IF [CHAR] - $C+ FABS THEN
    FDUP FLOG FLOOR F>S DUP >R NEGATE DUP 2/ DUP S>F FALOG F* - S>F FALOG F*
    FDUP 10E0 F< 0= IF 10E0 F/ R> 1+ >R THEN
    $CUR @ >R 11 F>$ $+ R> $TRIM0  [CHAR] E $C+ R> N>$ $+
  ELSE
    FDUP FABS FLOG FLOOR F>S 1+ 0 MAX 12 SWAP - 0 MAX       \ decimals for 12 digits
    $CUR @ >R F>$ $+ R> $TRIM0
  THEN ;

: CALC-LEVEL ( i -- )   \ level i of the stack (0 is X) on its row
  DUP 20 SWAP - >R                                 ( i ) ( R: row )
  $CLEAR DUP 1+ N>$ 2 $RIGHT [CHAR] : $C+
  DUP FDEPTH < IF
    FPICK FDUP <$ 7 (ENG) DUP BL = IF DROP ELSE $C+ THEN $> 15 $RIGHT
    <$ $SCI $> 26 $RIGHT
  ELSE DROP THEN
  0 R> 53 $AT-FIELD ;
: CALC-STACK ( -- )
  WHITE COLOR BLACK TEXT-BG !  CALC-SHOWN 0 DO I CALC-LEVEL LOOP ;
: CALC-INPUT ( -- )
  WHITE COLOR $CLEAR S" > " $+ CALC-IN #CALC-IN $+ [CHAR] _ $C+ 0 22 53 $AT-FIELD
  YELLOW COLOR 0 23 CALC-MSG COUNT 53 AT-FIELD ;
: CALC-TITLE ( -- )
  $CLEAR S" Calculator" $+ 43 $PAD DEGREES? IF S" degrees" ELSE S" radians" THEN $+ $@ TITLE-BAR ;
: CALC-DRAW ( -- )
  BLACK FILL-SCREEN CALC-TITLE  GRAY COLOR
  0 1 S" + - * / ^ neg abs inv sq sqrt cbrt exp ln log alog" AT-TEXT
  0 2 S" sin cos tan asin acos atan atan2 sinh cosh tanh" AT-TEXT
  0 3 S" pi e c x dup drop swap over rot clr sto rcl ! %" AT-TEXT
  0 4 S" min max floor ceil round int frac mod hyp deg rad" AT-TEXT
  0 5 S" par ser db dbv undb undbv dbm w res xl xc wl r>p p>r" AT-TEXT
  CALC-STACK CALC-INPUT
  S" Enter: work out/dup, Bksp: drop, Up: last line, Esc" KEY-BAR ;

: CALC-RUN ( c-addr u -- )   \ work out a line
  0 CALC-MSG C!
  ['] RPN-LINE CATCH ?DUP IF
    NIP NIP  DUP -13 = IF DROP S" Unknown word" ELSE
    DUP -45 = OVER -4 = OR IF DROP S" Not enough numbers" ELSE
    DUP -44 = OVER -3 = OR IF DROP S" Too many numbers" ELSE
    DROP S" Error" THEN THEN THEN CALC-MSG 54 PLACE-MAX
  THEN ;
: CALC-ENTER ( -- )   \ the line, or with an empty line, dup
  #CALC-IN IF
    CALC-IN #CALC-IN CALC-LAST 54 PLACE-MAX  CALC-IN #CALC-IN CALC-RUN  0 TO #CALC-IN
  ELSE FDEPTH IF FDUP THEN THEN ;
: CALC-OP? ( char -- flag )   \ an operator to work out at once?
  DUP [CHAR] + = OVER [CHAR] - = OR OVER [CHAR] * = OR OVER [CHAR] / = OR SWAP [CHAR] ^ = OR 0= IF FALSE EXIT THEN
  #CALC-IN IF CALC-IN #CALC-IN + 1- C@ DUP [CHAR] e = SWAP [CHAR] E = OR 0= EXIT THEN
  FDEPTH 2 < 0= ;                              \ - with an empty line starts a number
CREATE CALC-OP 1 ALLOT
: CALC-KEY ( key -- )
  CASE
    K-ENTER OF CALC-ENTER ENDOF
    K-BS OF #CALC-IN IF #CALC-IN 1- TO #CALC-IN ELSE FDEPTH IF FDROP THEN THEN ENDOF
    127 OF #CALC-IN IF #CALC-IN 1- TO #CALC-IN ELSE FDEPTH IF FDROP THEN THEN ENDOF
    K-ESC OF #CALC-IN IF 0 TO #CALC-IN ELSE TRUE TO CALC-DONE THEN ENDOF
    K-UP OF CALC-LAST COUNT DUP TO #CALC-IN CALC-IN SWAP MOVE ENDOF
    K-LEFT OF FDEPTH 1 > IF FSWAP THEN ENDOF
    [CHAR] ? OF #CALC-IN 0= IF S" RPN calculator" TEXT-PAGE
        S" Type numbers and names, with spaces between them." PAGE-LINE
        S" Enter works out the line; on an empty line it" PAGE-LINE
        S" copies X. + - * / ^ work at once after a number." PAGE-LINE
        S" Bksp takes back a letter, or drops X. Left swaps" PAGE-LINE
        S" X and Y. Up brings back the last line." PAGE-LINE  S" " PAGE-LINE
        S" par: in parallel   ser: in series   db, dbv: ratio" PAGE-LINE
        S" to dB   dbm: W to dBm   w: dBm to W   res: L C to" PAGE-LINE
        S" resonance   xl: f L to ohms   xc: f C to ohms" PAGE-LINE
        S" wl: f to wavelength   r>p p>r: x y to r angle" PAGE-LINE
        S" sto rcl: memory   deg rad: angles   x: the" PAGE-LINE
        S" plotter's x   !: factorial   %: y x% of y" PAGE-LINE  S" " PAGE-LINE
        S" Numbers: 4k7 4.7k 100n 2.2u 14.074M 1e-6 47R" PAGE-LINE
        WAIT-PAGE CALC-DRAW
      ELSE [CHAR] ? CALC-IN #CALC-IN + C! #CALC-IN 1+ TO #CALC-IN THEN ENDOF
    DUP CALC-OP? IF
      DUP CALC-OP C!  #CALC-IN IF CALC-ENTER THEN  CALC-OP 1 CALC-RUN
    ELSE
      DUP BL 127 WITHIN #CALC-IN 50 < AND IF DUP CALC-IN #CALC-IN + C!  #CALC-IN 1+ TO #CALC-IN THEN
    THEN
  ENDCASE ;
: CALC-LOOP ( -- )
  FALSE TO CALC-DONE  0 TO #CALC-IN  CALC-DRAW
  BEGIN GETKEY CALC-KEY CALC-TITLE CALC-STACK CALC-INPUT CALC-DONE UNTIL ;
: CALC ( -- )   \ the calculator
  APP-SCREEN ['] CALC-LOOP CATCH END-APP-SCREEN THROW ;
