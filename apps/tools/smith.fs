\ smith.fs -- a Smith chart: a load impedance, its SWR and reflection, and
\ a matching network built a step at a time (parts in series and across
\ the line, lengths of line), drawn on the chart as it goes.
\ A CalcForth tool: TOOLS, or  INCLUDE apps/tools/smith.fs  then  SMITH

REQUIRE apps/lib/eng.fs
REQUIRE apps/lib/screen.fs
DECIMAL

\ ---------------------------------------------------------------- the network

50E0 FVALUE Z0   14.2E6 FVALUE FREQ   25E0 FVALUE LOAD-R   -30E0 FVALUE LOAD-X
\ Each step: a kind and an amount (henries, farads, degrees or ohms)
1 CONSTANT SER-L   2 CONSTANT SER-C   3 CONSTANT PAR-L   4 CONSTANT PAR-C
5 CONSTANT LINE-ON   6 CONSTANT SER-X   7 CONSTANT PAR-X
10 CONSTANT MAX-STEPS
CREATE KINDS MAX-STEPS ALLOT   CREATE AMOUNTS MAX-STEPS FLOATS ALLOT   0 VALUE #STEPS
: KIND@ ( i -- kind )  KINDS + C@ ;
: AMOUNT@ ( i -- ) ( F: -- r )  FLOATS AMOUNTS + F@ ;
: +STEP ( kind -- ) ( F: r -- )
  #STEPS MAX-STEPS = IF DROP FDROP EXIT THEN
  #STEPS KINDS + C!  #STEPS FLOATS AMOUNTS + F!  #STEPS 1+ TO #STEPS ;

: OMEGA ( F: -- w )  FREQ TWOPI F* ;
: SERIES? ( i -- flag )  KIND@ DUP SER-L = OVER SER-C = OR SWAP SER-X = OR ;
: ACROSS? ( i -- flag )  KIND@ DUP PAR-L = OVER PAR-C = OR SWAP PAR-X = OR ;
\ A part's reactance in ohms (in series) or susceptance in siemens (across)
: SERIES-X ( i -- ) ( F: -- ohms )
  DUP KIND@ SER-L = IF AMOUNT@ OMEGA F* EXIT THEN
  DUP KIND@ SER-C = IF AMOUNT@ OMEGA F* 1/F FNEGATE EXIT THEN  AMOUNT@ ;
: ACROSS-B ( i -- ) ( F: -- siemens )
  DUP KIND@ PAR-C = IF AMOUNT@ OMEGA F* EXIT THEN
  DUP KIND@ PAR-L = IF AMOUNT@ OMEGA F* 1/F FNEGATE EXIT THEN  AMOUNT@ 1/F FNEGATE ;

\ ---------------------------------------------------------------- z and gamma
\ z = r + jx is the impedance over Z0; gamma = (z - 1) / (z + 1)

FVALUES QR QI QD CS SN TT
: Z>GAMMA ( F: r x -- gr gi )
  TO QI TO QR  QR 1E0 F+ FSQUARE QI FSQUARE F+ TO QD
  QR FSQUARE QI FSQUARE F+ 1E0 F- QD F/   QI 2E0 F* QD F/ ;
: INVERT ( F: r x -- g b )   \ 1 / z
  TO QI TO QR  QR FSQUARE QI FSQUARE F+ TO QD  QR QD F/  QI FNEGATE QD F/ ;
: GAMMA>Z ( F: gr gi -- r x )
  TO QI TO QR  1E0 QR F- FSQUARE QI FSQUARE F+ TO QD
  1E0 QR FSQUARE F- QI FSQUARE F- QD F/   QI 2E0 F* QD F/ ;
: ROTATE ( F: gr gi phi -- gr' gi' )   \ times e^(-j phi): along a line, to the source
  FSINCOS TO CS TO SN  TO QI TO QR
  QR CS F* QI SN F* F+   QI CS F* QR SN F* F- ;

\ The fraction t of step i, from z
: APPLY-PART ( i -- ) ( F: r x t -- r' x' )
  TO TT {: ix :}
  ix SERIES? IF ix SERIES-X Z0 F/ TT F* F+ EXIT THEN
  ix ACROSS? IF INVERT ix ACROSS-B Z0 F* TT F* F+ INVERT EXIT THEN
  Z>GAMMA  ix AMOUNT@ TT F* 2E0 F* PI F* 180E0 F/ ROTATE  GAMMA>Z ;

\ z at the load, and after each step
CREATE ZR MAX-STEPS 1+ FLOATS ALLOT   CREATE ZX MAX-STEPS 1+ FLOATS ALLOT
: PT@ ( i -- ) ( F: -- r x )  DUP FLOATS ZR + F@ FLOATS ZX + F@ ;
: PT! ( i -- ) ( F: r x -- )  DUP FLOATS ZX + F! FLOATS ZR + F! ;
: WORK-POINTS ( -- )
  LOAD-R Z0 F/ LOAD-X Z0 F/ 0 PT!
  #STEPS 0 ?DO I PT@ 1E0 I APPLY-PART I 1+ PT! LOOP ;

\ ---------------------------------------------------------------- the chart

108 CONSTANT CX   134 CONSTANT CY   104 CONSTANT RAD
: >XY ( F: gr gi -- ) ( -- x y )
  FSWAP RAD S>F F* FROUND F>S CX +  RAD S>F F* FROUND F>S CY SWAP - ;
: Z>XY ( F: r x -- ) ( -- x y )  Z>GAMMA >XY ;
: R-CIRCLE ( F: r -- )   \ constant resistance: centre r / (1 + r), radius 1 / (1 + r)
  FDUP 1E0 F+ FDUP 1/F RAD S>F F* FROUND F>S {: rr :}
  F/ RAD S>F F* FROUND F>S CX + CY rr CIRCLE ;
FVALUES AX
: X-ARC ( F: x -- )   \ constant reactance, from r = 0 out to the right-hand edge
  {: | ox oy :}  TO AX
  41 0 DO
    I S>F 41E0 F/ FDUP 1E0 FSWAP F- F/ AX Z>XY
    I IF 2DUP ox oy LINE THEN TO oy TO ox
  LOOP  ox oy CX RAD + CY LINE ;
: GRID ( -- )
  DARK-GRAY COLOR
  0.2E0 R-CIRCLE 0.5E0 R-CIRCLE 1E0 R-CIRCLE 2E0 R-CIRCLE 5E0 R-CIRCLE
  0.2E0 X-ARC 0.5E0 X-ARC 1E0 X-ARC 2E0 X-ARC 5E0 X-ARC
  -0.2E0 X-ARC -0.5E0 X-ARC -1E0 X-ARC -2E0 X-ARC -5E0 X-ARC
  CX RAD - CY CX RAD + CY LINE
  GRAY COLOR CX CY RAD CIRCLE
  GRAY COLOR BLACK TEXT-BG !
  0.2E0 0E0 Z>XY SWAP 9 - SWAP 12 - S" .2" GTEXT   0.5E0 0E0 Z>XY SWAP 9 - SWAP 12 - S" .5" GTEXT
  1E0 0E0 Z>XY SWAP 3 - SWAP 12 - S" 1" GTEXT      2E0 0E0 Z>XY SWAP 3 - SWAP 12 - S" 2" GTEXT
  5E0 0E0 Z>XY SWAP 3 - SWAP 12 - S" 5" GTEXT
  CX 9 - CY RAD - 13 - S" +j1" GTEXT   CX 9 - CY RAD + 2 + S" -j1" GTEXT ;

: DRAW-STEP ( i -- )   \ the path step i takes
  {: ix | ox oy :}
  17 0 DO
    ix PT@ I S>F 16E0 F/ ix APPLY-PART Z>XY
    I IF 2DUP ox oy LINE THEN TO oy TO ox
  LOOP ;
: GAMMA-NOW ( F: -- gr gi )  #STEPS PT@ Z>GAMMA ;
: |GAMMA| ( F: -- m )  GAMMA-NOW FSQUARE FSWAP FSQUARE F+ FSQRT ;
: DRAW-CHART ( -- )
  GRID
  MAGENTA COLOR CX CY |GAMMA| RAD S>F F* FROUND F>S 1 MAX CIRCLE      \ SWR circle
  GREEN COLOR CX 3 - CY CX 3 + CY LINE  CX CY 3 - CX CY 3 + LINE       \ the match
  YELLOW COLOR #STEPS 0 ?DO I DRAW-STEP LOOP
  #STEPS 0 ?DO WHITE COLOR I 1+ PT@ Z>XY 2 FILL-CIRCLE LOOP
  ORANGE COLOR 0 PT@ Z>XY 3 FILL-CIRCLE
  CYAN COLOR #STEPS PT@ Z>XY 3 FILL-CIRCLE ;

\ ---------------------------------------------------------------- the numbers

37 CONSTANT COL   0E0 FVALUE GM
: PANEL ( row -- )   \ the string being built, at the right
  >R WHITE COLOR BLACK TEXT-BG ! COL R> 16 $AT-FIELD ;
: LABEL ( c-addr u -- )  $CLEAR $+ 4 $PAD ;
: (N) ( digits -- ) ( F: r -- )   \ fixed point for ohms: 2 decimals under 1000
  FDUP FABS 1000E0 F< IF DROP 2 F>$ $+ ELSE (ENG) DUP BL = IF DROP ELSE $C+ THEN THEN ;
: STEP$ ( i -- )   \ a step, for the list
  {: ix :}
  ix KIND@ CASE
    SER-L OF S" +L " $+ ix AMOUNT@ 4 ENG$ $+ S" H ser" $+ ENDOF
    SER-C OF S" +C " $+ ix AMOUNT@ 4 ENG$ $+ S" F ser" $+ ENDOF
    PAR-L OF S" +L " $+ ix AMOUNT@ 4 ENG$ $+ S" H par" $+ ENDOF
    PAR-C OF S" +C " $+ ix AMOUNT@ 4 ENG$ $+ S" F par" $+ ENDOF
    LINE-ON OF S" Line " $+ ix AMOUNT@ 1 F>$ $+ DEG$ $+ ENDOF
    SER-X OF S" +j" $+ ix AMOUNT@ 4 ENG$ $+ S"  ser" $+ ENDOF
    PAR-X OF S" +j" $+ ix AMOUNT@ 4 ENG$ $+ S"  par" $+ ENDOF
  ENDCASE ;
: DRAW-NUMBERS ( -- )
  S" f" LABEL FREQ 5 ENG$ $+ S" Hz" $+ 2 PANEL
  S" Z0" LABEL Z0 4 (PLAIN) S"  ohm" $+ 3 PANEL
  #STEPS PT@ Z0 F* FSWAP Z0 F*                           ( F: X R )
  S" R" LABEL 6 (N) 5 PANEL
  S" X" LABEL FDUP F0< 0= IF [CHAR] + $C+ THEN FDUP 6 (N) 6 PANEL
  $CLEAR S"   = " $+
  FDUP F0> IF OMEGA F/ 4 ENG$ $+ S" H" $+ ELSE
    FDUP F0< IF OMEGA F* FNEGATE 1/F 4 ENG$ $+ S" F" $+ ELSE FDROP S" 0" $+ THEN THEN 7 PANEL
  |GAMMA| TO GM
  S" SWR" LABEL GM 0.9999E0 F< IF 1E0 GM F+ 1E0 GM F- F/ 3 (PLAIN) ELSE S" huge" $+ THEN 9 PANEL
  S" RL" LABEL GM 1E-9 F> IF GM FLOG -20E0 F* 3 (PLAIN) S"  dB" $+ ELSE S" huge" $+ THEN 10 PANEL
  S" |G|" LABEL GM 3 (PLAIN) 11 PANEL
  S" Ang" LABEL GAMMA-NOW FSWAP FATAN2 RAD>DEG 1 F>$ $+ DEG$ $+ 12 PANEL
  #STEPS PT@ INVERT Z0 F/ FSWAP Z0 F/                    ( F: B G )
  S" G" LABEL 4 ENG$ $+ S" S" $+ 14 PANEL
  S" B" LABEL FDUP F0< 0= IF [CHAR] + $C+ THEN 4 ENG$ $+ S" S" $+ 15 PANEL
  YELLOW COLOR BLACK TEXT-BG ! COL 17 S" Steps" 16 AT-FIELD
  $CLEAR S" Load " $+ LOAD-R 4 (PLAIN) LOAD-X F0< 0= IF [CHAR] + $C+ ELSE [CHAR] - $C+ THEN
  [CHAR] j $C+ LOAD-X FABS 4 (PLAIN) 18 PANEL
  #STEPS 4 - 0 MAX #STEPS OVER ?DO $CLEAR I STEP$ I OVER - 19 + PANEL LOOP DROP ;

\ ---------------------------------------------------------------- typing

: SAY ( c-addr u -- )  NOTE-BAR GETKEY DROP ;
CREATE ZBUF 64 ALLOT   0 VALUE #ZBUF
: Z-PUT ( char -- )  #ZBUF 62 < IF ZBUF #ZBUF + C! #ZBUF 1+ TO #ZBUF ELSE DROP THEN ;
: Z-LAST ( -- char )  #ZBUF IF ZBUF #ZBUF + 1- C@ ELSE BL THEN ;
: SIGN-PUT ( char -- )   \ a sign starts a new number, unless it belongs to an exponent
  Z-LAST >UPPER [CHAR] E <> IF BL Z-PUT THEN Z-PUT ;
\ 25-j30, 25 + j30 and 25,-30 all become 25 -30
: Z-TEXT ( c-addr u -- c-addr' u' )
  0 TO #ZBUF
  OVER + SWAP ?DO
    I C@ CASE
      [CHAR] j OF ENDOF   [CHAR] J OF ENDOF
      [CHAR] , OF BL Z-PUT ENDOF
      BL OF Z-LAST DUP [CHAR] + = SWAP [CHAR] - = OR 0= IF BL Z-PUT THEN ENDOF
      [CHAR] + OF [CHAR] + SIGN-PUT ENDOF
      [CHAR] - OF [CHAR] - SIGN-PUT ENDOF
      DUP Z-PUT
    ENDCASE
  LOOP ZBUF #ZBUF ;
: SKIP-BL ( c-addr u -- c-addr' u' )  BEGIN DUP IF OVER C@ BL = ELSE FALSE THEN WHILE 1 /STRING REPEAT ;
: NEXT-WORD ( c-addr u -- rest u' word u2 )
  SKIP-BL 2DUP BEGIN DUP IF OVER C@ BL <> ELSE FALSE THEN WHILE 1 /STRING REPEAT  2SWAP 2 PICK - ;
: TWO-NUMBERS ( c-addr u -- n ) ( F: -- r x | r | )   \ 0 if they are not numbers
  Z-TEXT NEXT-WORD SI>F 0= IF 2DROP 0 EXIT THEN
  NEXT-WORD DUP 0= IF 2DROP 2DROP 1 EXIT THEN
  SI>F IF 2DROP 2 ELSE 2DROP FDROP 0 THEN ;
: HAS-J? ( c-addr u -- flag )  FALSE -ROT OVER + SWAP ?DO I C@ >UPPER [CHAR] J = OR LOOP ;
: NO-J ( c-addr u -- c-addr' u' )   \ without j, and without a + in front
  0 TO #ZBUF  OVER + SWAP ?DO I C@ DUP >UPPER [CHAR] J = IF DROP ELSE Z-PUT THEN LOOP
  ZBUF #ZBUF TRIM  DUP IF OVER C@ [CHAR] + = IF 1 /STRING THEN THEN ;
\ A part: 1 henries (120nH), 2 farads (56pF), 3 ohms of reactance (j25); 0 none
: PART? ( c-addr u -- n ) ( F: -- amount | )
  TRIM DUP 0= IF 2DROP 0 EXIT THEN
  2DUP HAS-J? IF NO-J SI>F IF 3 ELSE 0 THEN EXIT THEN
  2DUP + 1- C@ >UPPER  DUP [CHAR] H = IF DROP 1- SI>F IF 1 ELSE 0 THEN EXIT THEN
  [CHAR] F = IF 1- SI>F IF 2 ELSE 0 THEN EXIT THEN
  2DROP 0 ;

: ASK-LOAD ( -- )
  S" Load: R and X in ohms, as 25 -30 or 25-j30"
  <$ LOAD-R 6 (PLAIN) BL $C+ LOAD-X 6 (PLAIN) $> 40 ASK-EDIT 0= IF 2DROP EXIT THEN
  TWO-NUMBERS CASE
    0 OF S" Type R, then X" SAY ENDOF
    1 OF 0E0 TO LOAD-X TO LOAD-R ENDOF
    2 OF TO LOAD-X TO LOAD-R ENDOF
  ENDCASE
  LOAD-R F0< IF 0E0 TO LOAD-R THEN ;
: ADD-PART ( across -- )
  {: ac :}
  ac IF S" Part across: 120nH, 56pF or j-25 (ohms)" ELSE S" Part in series: 120nH, 56pF or j25 (ohms)" THEN
  0 0 30 ASK-EDIT 0= IF 2DROP EXIT THEN
  PART? CASE
    0 OF S" End with H or F, or give ohms as j25" SAY ENDOF
    1 OF FDUP F0> IF ac IF PAR-L ELSE SER-L THEN +STEP ELSE FDROP S" It has to be more than 0" SAY THEN ENDOF
    2 OF FDUP F0> IF ac IF PAR-C ELSE SER-C THEN +STEP ELSE FDROP S" It has to be more than 0" SAY THEN ENDOF
    3 OF FDUP F0= IF FDROP ELSE ac IF PAR-X ELSE SER-X THEN +STEP THEN ENDOF
  ENDCASE ;
: ASK-NUMBER ( c-addr u -- flag ) ( F: -- r | )
  0 0 20 ASK-EDIT 0= IF 2DROP FALSE EXIT THEN  TRIM SI>F ;
: ADD-LINE ( -- )
  S" Line length, electrical degrees (90: a quarter wave)" ASK-NUMBER IF
    FDUP F0= IF FDROP ELSE LINE-ON +STEP THEN THEN ;
: ASK-POSITIVE ( c-addr u -- flag ) ( F: -- r | )
  ASK-NUMBER 0= IF FALSE EXIT THEN  FDUP F0> IF TRUE ELSE FDROP FALSE THEN ;

: SMITH-HELP ( -- )
  S" Smith chart" TEXT-PAGE
  S" Z    the load: R and X in ohms (25 -30, 25-j30)" PAGE-LINE
  S" S    a part in series: 120nH, 56pF, or j25 ohms" PAGE-LINE
  S" P    a part across the line (in parallel)" PAGE-LINE
  S" T    a length of line, in electrical degrees" PAGE-LINE
  S" F    the frequency   0  Z0, of the line and chart" PAGE-LINE
  S" U    take the last step back   C  clear the steps" PAGE-LINE  S" " PAGE-LINE
  S" The orange dot is the load, the cyan one where the" PAGE-LINE
  S" steps lead; the aim is the centre, a match. A part" PAGE-LINE
  S" in series moves along a circle of resistance, one" PAGE-LINE
  S" across along a circle of conductance, and a line" PAGE-LINE
  S" round the SWR circle (magenta), clockwise toward" PAGE-LINE
  S" the source. |G| is the size of the reflection, Ang" PAGE-LINE
  S" its angle; G and B make up the admittance." PAGE-LINE
  WAIT-PAGE ;

: DRAW-SMITH ( -- )
  WORK-POINTS
  BLACK FILL-SCREEN BLACK TEXT-BG !  S" Smith chart" TITLE-BAR
  DRAW-CHART DRAW-NUMBERS
  S" Z load S series P across T line F 0=Z0 U undo ?" KEY-BAR ;
: SMITH ( -- )
  APP-SCREEN
  BEGIN
    DRAW-SMITH
    GETKEY >UPPER CASE
      [CHAR] Z OF ASK-LOAD ENDOF
      [CHAR] S OF FALSE ADD-PART ENDOF
      [CHAR] P OF TRUE ADD-PART ENDOF
      [CHAR] T OF ADD-LINE ENDOF
      [CHAR] F OF S" Frequency (14.2M, 435M ...):" ASK-POSITIVE IF TO FREQ THEN ENDOF
      [CHAR] 0 OF S" Z0, of the line and the chart:" ASK-POSITIVE IF TO Z0 THEN ENDOF
      [CHAR] U OF #STEPS 1- 0 MAX TO #STEPS ENDOF
      K-DELETE OF #STEPS 1- 0 MAX TO #STEPS ENDOF
      K-BS OF #STEPS 1- 0 MAX TO #STEPS ENDOF
      [CHAR] C OF 0 TO #STEPS ENDOF
      K-F1 OF SMITH-HELP ENDOF
      [CHAR] ? OF SMITH-HELP ENDOF
      K-ESC OF END-APP-SCREEN EXIT ENDOF
    ENDCASE
  AGAIN ;
