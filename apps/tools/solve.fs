\ solve.fs -- an equation solver: all the roots of a polynomial, real and
\ complex; the roots of any f(x) = 0 between two values; and linear
\ equations in up to six unknowns.
\ A CalcForth tool: TOOLS, or  INCLUDE apps/tools/solve.fs  then  SOLVE
\
\ Tab goes from one kind to the next. f(x) is written the way the
\ calculator and the plotter work, with x for x:  x cos x -  is cos x - x.

REQUIRE apps/lib/rpn.fs
REQUIRE apps/lib/screen.fs
DECIMAL

0 VALUE MODE    \ 0 polynomial, 1 f(x) = 0, 2 linear equations
CREATE POLY$ 64 ALLOT   S" 1 0 -2 1" POLY$ PLACE
CREATE FX$ 64 ALLOT     S" x cos x -" FX$ PLACE
CREATE FROM$ 24 ALLOT   S" -10" FROM$ PLACE
CREATE TO$ 24 ALLOT     S" 10" TO$ PLACE
CREATE NEQ$ 4 ALLOT     S" 3" NEQ$ PLACE
CREATE EQS 6 64 * ALLOT
S" 2 1 -1 8" EQS PLACE   S" -3 -1 2 -11" EQS 64 + PLACE   S" -2 1 2 -3" EQS 128 + PLACE
S" 1 0 0 0 0 0 1" EQS 192 + PLACE  S" 0 1 0 0 0 0 1" EQS 256 + PLACE  S" 0 0 1 0 0 0 1" EQS 320 + PLACE

\ ---------------------------------------------------------------- numbers in a line

: SKIP-SEP ( c-addr u -- c-addr' u' )
  BEGIN DUP IF OVER C@ DUP BL = SWAP [CHAR] , = OR ELSE FALSE THEN WHILE 1 /STRING REPEAT ;
: NEXT-WORD ( c-addr u -- rest u' word u2 )
  SKIP-SEP 2DUP BEGIN DUP IF OVER C@ DUP BL <> SWAP [CHAR] , <> AND ELSE FALSE THEN
  WHILE 1 /STRING REPEAT  2SWAP 2 PICK - ;
\ The numbers of a line into a table of floats, up to max of them; -1 if
\ one is not a number
: NUMBERS ( c-addr u table max -- n )
  {: t most | n :}
  0 TO n
  BEGIN NEXT-WORD DUP WHILE
    n most = IF 2DROP 2DROP n EXIT THEN
    SI>F 0= IF 2DROP -1 EXIT THEN  t n FLOATS + F!  n 1+ TO n
  REPEAT 2DROP 2DROP n ;

\ ---------------------------------------------------------------- showing numbers

: SCI ( digits -- ) ( F: r -- )
  {: d | e :}
  FDUP F0< IF [CHAR] - $C+ FABS THEN
  FDUP FLOG FLOOR F>S TO e  e NEGATE S>F FALOG F*
  FDUP 9.99999E0 F> IF 10E0 F/ e 1+ TO e THEN
  $CUR @ >R d 1- 0 MAX F>$ $+ R> $TRIM0  [CHAR] e $C+ e N>$ $+ ;
: (G) ( digits -- ) ( F: r -- )   \ digits significant digits, a power of ten if need be
  FDUP FDUP F= 0= IF DROP FDROP S" not a number" $+ EXIT THEN
  FDUP FABS 1E300 F> IF DROP FDROP S" infinite" $+ EXIT THEN
  FDUP F0= IF DROP FDROP [CHAR] 0 $C+ EXIT THEN
  FDUP FABS 1E-4 F<  FDUP FABS 1E10 F< 0= OR IF SCI EXIT THEN
  (PLAIN) ;

\ ---------------------------------------------------------------- complex numbers

FVALUES ZA ZB ZC ZD
: Z* ( F: a b c d -- re im )
  TO ZD TO ZC TO ZB TO ZA  ZA ZC F* ZB ZD F* F-  ZA ZD F* ZB ZC F* F+ ;
: Z/ ( F: a b c d -- re im )
  TO ZD TO ZC TO ZB TO ZA
  ZC FSQUARE ZD FSQUARE F+  FDUP ZA ZC F* ZB ZD F* F+ FSWAP F/
  FSWAP ZB ZC F* ZA ZD F* F- FSWAP F/ ;
: Z- ( F: a b c d -- re im )  TO ZD TO ZC  ZD F- FSWAP ZC F- FSWAP ;
: ZABS ( F: re im -- r )  FSQUARE FSWAP FSQUARE F+ FSQRT ;

\ ---------------------------------------------------------------- polynomials

12 CONSTANT MAX-COEFFS
CREATE COEFFS MAX-COEFFS FLOATS ALLOT   \ as typed, highest power first
CREATE CO MAX-COEFFS FLOATS ALLOT       \ monic: 1, c1 ... cn
CREATE RE MAX-COEFFS FLOATS ALLOT   CREATE IM MAX-COEFFS FLOATS ALLOT
0 VALUE DEG   0 VALUE ZEROS   0 VALUE #COEFFS   0 VALUE POLY-WHY
: CO@ ( i -- ) ( F: -- c )  FLOATS CO + F@ ;
: RE@ ( i -- ) ( F: -- r )  FLOATS RE + F@ ;
: IM@ ( i -- ) ( F: -- r )  FLOATS IM + F@ ;
: RE! ( i -- ) ( F: r -- )  FLOATS RE + F! ;
: IM! ( i -- ) ( F: r -- )  FLOATS IM + F! ;

FVALUES ZR ZI MAXD SCALE
: P(Z) ( F: zr zi -- pr pi )   \ the monic polynomial at z, by Horner's rule
  TO ZI TO ZR  1E0 0E0  DEG 1+ 1 ?DO ZR ZI Z* FSWAP I CO@ F+ FSWAP LOOP ;
: DK-PASS ( -- )   \ one round of Durand and Kerner's method: every root moves
  0E0 TO MAXD
  DEG 0 ?DO
    I RE@ I IM@ P(Z)  1E0 0E0
    DEG 0 ?DO I J <> IF ZR ZI I RE@ I IM@ Z- Z* THEN LOOP
    Z/  FOVER FOVER ZABS MAXD FMAX TO MAXD
    I IM@ FSWAP F- I IM!  I RE@ FSWAP F- I RE!
  LOOP ;
: START-ROOTS ( -- )   \ on a circle that holds them all, not symmetric
  0E0 DEG 1+ 1 ?DO I CO@ FABS FMAX LOOP 1E0 F+          ( F: radius )
  DEG 0 ?DO
    I S>F 2E0 F* PI F* DEG S>F F/ 0.4E0 F+ FSINCOS        ( F: r sin cos )
    FROT FDUP FROT F* I RE!  FDUP FROT F* I IM!
  LOOP FDROP ;
: TIDY-ROOTS ( -- )   \ nearly real roots are real
  DEG 0 ?DO I IM@ FABS 1E-7 I RE@ FABS 1E0 FMAX F* F< IF 0E0 I IM! THEN LOOP ;
: REAL? ( i -- flag )  IM@ F0= ;
: ROOT< ( i j -- flag )   \ real ones first, then by the real part
  {: a b :}
  a REAL? b REAL? <> IF a REAL? EXIT THEN
  a RE@ b RE@ F< IF TRUE EXIT THEN
  a RE@ b RE@ F= IF a IM@ b IM@ F< EXIT THEN FALSE ;
: SWAP-ROOTS ( i j -- )
  {: a b :}  a RE@ b RE@ a RE! b RE!  a IM@ b IM@ a IM! b IM! ;
: SORT-ROOTS ( -- )
  DEG 1 MAX 1 ?DO
    I BEGIN DUP 0> WHILE
      DUP DUP 1- ROOT< 0= IF DROP 0 ELSE DUP DUP 1- SWAP-ROOTS 1- THEN
    REPEAT DROP
  LOOP ;
: SOLVE-POLY ( -- )
  0 TO DEG  0 TO ZEROS  0 TO POLY-WHY
  POLY$ COUNT COEFFS MAX-COEFFS NUMBERS DUP 0< IF DROP 1 TO POLY-WHY EXIT THEN TO #COEFFS
  0 BEGIN DUP #COEFFS < IF DUP FLOATS COEFFS + F@ F0= ELSE FALSE THEN WHILE 1+ REPEAT  \ leading 0s
  #COEFFS OVER - 1- 0 MAX TO DEG  {: first :}
  DEG 0= IF 2 TO POLY-WHY EXIT THEN
  BEGIN DEG 0> IF first DEG + FLOATS COEFFS + F@ F0= ELSE FALSE THEN WHILE   \ roots at 0
    DEG 1- TO DEG  ZEROS 1+ TO ZEROS REPEAT
  DEG 1+ 0 ?DO first I + FLOATS COEFFS + F@ first FLOATS COEFFS + F@ F/ I FLOATS CO + F! LOOP
  DEG IF
    START-ROOTS  0E0 DEG 1+ 1 ?DO I CO@ FABS FMAX LOOP 1E0 F+ TO SCALE
    500 0 DO DK-PASS MAXD SCALE 1E-15 F* F< IF LEAVE THEN LOOP
    TIDY-ROOTS SORT-ROOTS
  THEN ;

\ The polynomial as it reads: x^3 - 2x + 1
: POLY-TEXT ( -- )
  {: | first top pw :}
  TRUE TO first  #COEFFS 1- TO top
  #COEFFS 0 ?DO I FLOATS COEFFS + F@ FDUP F0= IF FDROP ELSE
    FDUP F0< IF first IF S" -" ELSE S"  - " THEN ELSE first IF S" " ELSE S"  + " THEN THEN $+
    FABS top I - TO pw
    FDUP 1E0 F= pw 0> AND IF FDROP ELSE 6 (G) THEN
    pw IF [CHAR] x $C+ pw 1 > IF [CHAR] ^ $C+ pw N>$ $+ THEN THEN
    FALSE TO first THEN
  LOOP  first IF [CHAR] 0 $C+ THEN ;

\ ---------------------------------------------------------------- f(x) = 0

: FDROP-TO ( n -- )  BEGIN FDEPTH OVER > WHILE FDROP REPEAT DROP ;
FVALUES KEPT NAN
0E0 0E0 F/ TO NAN
\ A number, or a sum for the calculator: pi 2 *
: EVAL? ( c-addr u -- flag ) ( F: -- r | )
  TRIM DUP 0= IF 2DROP FALSE EXIT THEN
  2DUP S"  " SEARCH NIP NIP 0= IF 2DUP SI>F IF 2DROP TRUE EXIT THEN THEN
  FDEPTH >R  ['] RPN-LINE CATCH IF 2DROP R> FDROP-TO FALSE EXIT THEN
  FDEPTH R@ > IF TO KEPT R> FDROP-TO KEPT TRUE EXIT THEN  R> DROP FALSE ;

0 VALUE FX-XT   0 VALUE FX-WHY   \ 1: f does not work out, 2: no range
16 CONSTANT MAX-ROOTS
CREATE FROOTS MAX-ROOTS FLOATS ALLOT   0 VALUE #FROOTS   0 VALUE MORE-ROOTS
FVALUES FLO FHI XPP YPP XP YP XC YC BA BB BM GA GB GC GD
: F(X) ( F: x -- y )   \ f at x; not a number if it cannot be worked out
  TO X  FDEPTH >R  FX-XT CATCH IF R> FDROP-TO NAN EXIT THEN
  FDEPTH R@ > IF TO KEPT R> FDROP-TO KEPT ELSE R> FDROP-TO NAN THEN ;
: OK? ( F: r -- ) ( -- flag )  FDUP FDUP F= IF FABS 1E300 F< ELSE FDROP FALSE THEN ;
: ADD-ROOT ( F: x -- )   \ unless it is there already
  #FROOTS 0 ?DO FDUP I FLOATS FROOTS + F@ F- FABS FHI FLO F- 1E-9 F* F< IF FDROP UNLOOP EXIT THEN LOOP
  #FROOTS MAX-ROOTS = IF FDROP TRUE TO MORE-ROOTS EXIT THEN
  #FROOTS FLOATS FROOTS + F!  #FROOTS 1+ TO #FROOTS ;
: BISECT ( F: a b -- x )   \ halve the range where the sign changes
  TO BB TO BA  BA F(X) F0< {: neg :}
  70 0 DO BA BB F+ 2E0 F/ TO BM  BM F(X) F0< neg = IF BM TO BA ELSE BM TO BB THEN LOOP
  BA BB F+ 2E0 F/ ;
: GOLDEN ( F: a b -- x )   \ where |f| is least between a and b
  TO GB TO GA
  70 0 DO
    GB GA F- 0.381966E0 F* GA F+ TO GC   GB GB GA F- 0.381966E0 F* F- TO GD
    GC F(X) FABS GD F(X) FABS F< IF GD TO GB ELSE GC TO GA THEN
  LOOP GA GB F+ 2E0 F/ ;
: CROSSING ( -- )   \ between XP and XC the sign changes: a root, or a pole
  XP XC BISECT FDUP F(X) FABS YP FABS YC FABS FMAX F> IF FDROP ELSE ADD-ROOT THEN ;
: TOUCHING ( -- )   \ |f| is least near XP without a change of sign: a root if it reaches 0
  XPP XC GOLDEN FDUP F(X) FABS YPP FABS YC FABS F+ 1E-9 F* F< IF ADD-ROOT ELSE FDROP THEN ;
400 CONSTANT STEPS
: SCAN ( -- )
  0 TO #FROOTS  FALSE TO MORE-ROOTS
  FLO TO XP  XP F(X) TO YP  YP F0= IF XP ADD-ROOT THEN
  NAN TO YPP  XP TO XPP
  STEPS 1+ 1 DO
    FHI FLO F- I S>F F* STEPS S>F F/ FLO F+ TO XC  XC F(X) TO YC
    YP OK? YC OK? AND IF
      YC F0= IF XC ADD-ROOT ELSE
        YP F0= 0= YP F0< YC F0< <> AND IF CROSSING THEN
        YPP OK? IF YP F0= 0= YPP F0< YP F0< = AND YP F0< YC F0< = AND
          YP FABS YPP FABS F< AND YP FABS YC FABS F< AND IF TOUCHING THEN THEN
      THEN
    THEN
    XP TO XPP  YP TO YPP  XC TO XP  YC TO YP
  LOOP
  #FROOTS 2 < IF EXIT THEN                 \ in order
  #FROOTS 1 DO I BEGIN DUP 0> IF DUP FLOATS FROOTS + F@ DUP 1- FLOATS FROOTS + F@ F< ELSE FALSE THEN
    WHILE DUP FLOATS FROOTS + F@ DUP 1- FLOATS FROOTS + F@ DUP FLOATS FROOTS + F! DUP 1- FLOATS FROOTS + F! 1-
    REPEAT DROP LOOP ;
: SOLVE-FX ( -- )
  0 TO FX-WHY  0 TO #FROOTS  FALSE TO MORE-ROOTS
  RPN-FORGET-LITS  FX$ COUNT ['] RPN-COMPILE CATCH IF 2DROP 1 TO FX-WHY EXIT THEN TO FX-XT
  FROM$ COUNT EVAL? 0= IF 2 TO FX-WHY EXIT THEN  TO FLO
  TO$ COUNT EVAL? 0= IF 2 TO FX-WHY EXIT THEN  TO FHI
  FLO FHI F= IF 2 TO FX-WHY EXIT THEN
  FHI FLO F< IF FLO FHI TO FLO TO FHI THEN
  SCAN ;

\ ---------------------------------------------------------------- linear equations

6 CONSTANT MAX-EQ
CREATE MAT MAX-EQ DUP 1+ * FLOATS ALLOT   CREATE SOL MAX-EQ FLOATS ALLOT
CREATE ROW-IN MAX-EQ 2 + FLOATS ALLOT
0 VALUE NEQ   0 VALUE LIN-WHY   0E0 FVALUE DETV   0E0 FVALUE TINY
: M ( r c -- addr )  SWAP NEQ 1+ * + FLOATS MAT + ;
: HOW-MANY ( -- n )   \ unknowns, 2 to 6
  NEQ$ COUNT EVAL? IF F>S 2 MAX MAX-EQ MIN ELSE 3 THEN ;
: READ-EQS ( -- flag )   \ the table, from the equations typed
  0 TO LIN-WHY  HOW-MANY TO NEQ
  NEQ 0 ?DO
    I 64 * EQS + COUNT ROW-IN MAX-EQ 2 + NUMBERS NEQ 1+ <> IF I 1+ TO LIN-WHY FALSE UNLOOP EXIT THEN
    NEQ 1+ 0 ?DO I FLOATS ROW-IN + F@ J I M F! LOOP
  LOOP TRUE ;
: ROW-SUB ( dst src -- ) ( F: factor -- )   \ row dst less factor times row src
  {: d s :}  NEQ 1+ 0 ?DO FDUP s I M F@ F* d I M F@ FSWAP F- d I M F! LOOP FDROP ;
: SWAP-ROWS ( a b -- )
  {: a b :}  NEQ 1+ 0 ?DO a I M F@ b I M F@ a I M F! b I M F! LOOP ;
: PIVOT-ROW ( k -- r )   \ the row from k down with the largest number in column k
  {: k | best :}  k TO best
  NEQ k ?DO I k M F@ FABS best k M F@ FABS F> IF I TO best THEN LOOP best ;
: ELIMINATE ( -- flag )   \ Gauss and Jordan, with partial pivoting; true: one solution
  1E0 TO DETV
  0E0 NEQ 0 ?DO NEQ 0 ?DO J I M F@ FABS FMAX LOOP LOOP 1E-12 F* TO TINY
  NEQ 0 ?DO
    I PIVOT-ROW DUP I <> IF I SWAP-ROWS DETV FNEGATE TO DETV ELSE DROP THEN
    I I M F@ FDUP FABS TINY F> 0= IF FDROP 0E0 TO DETV FALSE UNLOOP EXIT THEN
    DETV F* TO DETV
    NEQ 0 ?DO I J <> IF I J M F@ J J M F@ F/ I J ROW-SUB THEN LOOP
  LOOP
  NEQ 0 ?DO I NEQ M F@ I I M F@ F/ I FLOATS SOL + F! LOOP TRUE ;
: SOLVE-LIN ( -- )  READ-EQS IF ELIMINATE 0= IF -1 TO LIN-WHY THEN THEN ;

\ ---------------------------------------------------------------- the screen

0 VALUE SEL
CREATE EQ-LABEL 8 ALLOT
: POLY-FIELD ( i -- buf size row c-addr u )  DROP POLY$ 64 3 S" p(x) =" ;
: FX-FIELD ( i -- buf size row c-addr u )
  DUP 0= IF DROP FX$ 64 3 S" f(x) =" EXIT THEN
  1 = IF FROM$ 24 5 S" From" ELSE TO$ 24 6 S" To" THEN ;
: LIN-FIELD ( i -- buf size row c-addr u )
  DUP 0= IF DROP NEQ$ 4 3 S" Unknowns" EXIT THEN
  DUP 1- 64 * EQS + 64 ROT DUP 3 + SWAP
  <$ S" Eq " $+ N>$ $+ $> EQ-LABEL PLACE EQ-LABEL COUNT ;
: FIELD ( i -- buf size row c-addr u )
  MODE CASE 0 OF POLY-FIELD ENDOF 1 OF FX-FIELD ENDOF DROP LIN-FIELD 0 ENDCASE ;
: #FIELDS ( -- n )  MODE CASE 0 OF 1 ENDOF 1 OF 3 ENDOF DROP HOW-MANY 1+ 0 ENDCASE ;

: DRAW-FIELD ( i -- )
  {: ix | buf size row :}
  ix FIELD 2>R TO row TO size TO buf
  BLACK TEXT-BG !  ix SEL = IF YELLOW ELSE LIGHT-GRAY THEN COLOR  0 row 2R> 9 AT-FIELD
  ix SEL = IF DARK-GRAY ELSE BLACK THEN TEXT-BG !  WHITE COLOR
  9 row buf COUNT 44 AT-FIELD  BLACK TEXT-BG ! ;

: LINE-OUT ( row -- )   \ the string being built, on a row
  >R WHITE COLOR BLACK TEXT-BG ! 0 R> 53 $AT-FIELD ;
: ROOT-LINE ( n row -- ) ( F: re im -- )   \ x1 = 1.5  or  x2 = 0.5 + 0.866i
  >R $CLEAR S" x" $+ N>$ $+ S"  = " $+
  FDUP F0= IF FDROP 10 (G) ELSE
    FSWAP 10 (G) FDUP F0< IF S"  - " ELSE S"  + " THEN $+ FABS 10 (G) [CHAR] i $C+ THEN
  R> LINE-OUT ;
: NOTE ( c-addr u row -- )  >R GRAY COLOR BLACK TEXT-BG ! 0 R> 2SWAP 53 AT-FIELD ;

: POLY-RESULTS ( -- )
  POLY-WHY 1 = IF S" Type numbers: the coefficients, highest power first" 5 NOTE EXIT THEN
  CYAN COLOR BLACK TEXT-BG !  $CLEAR POLY-TEXT 0 4 53 $AT-FIELD
  POLY-WHY 2 = IF S" There is no x in that" 6 NOTE EXIT THEN
  {: | row n :}  6 TO row  1 TO n
  ZEROS 0 ?DO n row 0E0 0E0 ROOT-LINE  n 1+ TO n  row 1+ TO row LOOP
  DEG 0 ?DO n row I RE@ I IM@ ROOT-LINE  n 1+ TO n  row 1+ TO row LOOP ;
: FX-RESULTS ( -- )
  FX-WHY 1 = IF S" f(x) does not work out: is a word misspelt?" 8 NOTE EXIT THEN
  FX-WHY 2 = IF S" Type two different numbers for From and To" 8 NOTE EXIT THEN
  #FROOTS 0= IF S" No roots found between From and To" 8 NOTE EXIT THEN
  S" Where f(x) = 0:" 8 NOTE
  #FROOTS 0 ?DO I 1+ I 9 + I FLOATS FROOTS + F@ 0E0 ROOT-LINE LOOP
  MORE-ROOTS IF S" ... and more: make the range narrower" #FROOTS 9 + NOTE THEN ;
: LIN-RESULTS ( -- )
  HOW-MANY 5 + {: row :}
  LIN-WHY 0> IF $CLEAR S" Eq " $+ LIN-WHY N>$ $+ S"  needs " $+ NEQ 1+ N>$ $+
    S"  numbers: the a's, then b" $+ $@ row NOTE EXIT THEN
  LIN-WHY 0< IF S" No single answer: the equations depend on each" row NOTE
    S" other, or contradict each other" row 1+ NOTE EXIT THEN
  NEQ 0 ?DO I 1+ row I + I FLOATS SOL + F@ 0E0 ROOT-LINE LOOP
  $CLEAR S" Determinant " $+ DETV 10 (G) row NEQ + 1+ LINE-OUT ;

: MODE-TITLE ( -- c-addr u )
  MODE CASE 0 OF S" Solve: a polynomial" ENDOF 1 OF S" Solve: f(x) = 0" ENDOF
    S" Solve: linear equations" ROT ENDCASE ;
: MODE-HINT ( -- c-addr u )
  MODE CASE 0 OF S" Its coefficients, the highest power first:" ENDOF
    1 OF S" f in RPN, as for the calculator, and a range:" ENDOF
    S" Each equation as a1 a2 ... an b, for a1 x1 + ... = b" ROT ENDCASE ;
: SOLVE-IT ( -- )  MODE CASE 0 OF SOLVE-POLY ENDOF 1 OF SOLVE-FX ENDOF SOLVE-LIN ENDCASE ;
: DRAW-SOLVE ( -- )
  BLACK FILL-SCREEN BLACK TEXT-BG !  MODE-TITLE TITLE-BAR
  YELLOW COLOR 0 2 MODE-HINT AT-TEXT
  #FIELDS 0 ?DO I DRAW-FIELD LOOP
  MODE CASE 0 OF POLY-RESULTS ENDOF 1 OF FX-RESULTS ENDOF LIN-RESULTS ENDCASE
  S" Up/Down, type or Enter to edit, Tab: next, ?, Esc" KEY-BAR ;

: EDIT-FIELD ( c-addr u -- )   \ edit the chosen field, starting from this text
  {: | buf size row :}
  SEL FIELD 2DROP TO row TO size TO buf
  size 1- TO LINE-MAX  TRUE TO LINE-MOVES
  DARK-GRAY TEXT-BG ! WHITE COLOR  9 row 44 EDIT-LINE
  0 TO LINE-MAX  FALSE TO LINE-MOVES  BLACK TEXT-BG !
  IF buf size PLACE-MAX  SOLVE-IT ELSE 2DROP THEN
  LINE-KEY CASE
    K-UP OF SEL 1- 0 MAX TO SEL ENDOF
    K-DOWN OF SEL 1+ #FIELDS 1- MIN TO SEL ENDOF
    K-TAB OF MODE 1+ 3 MOD TO MODE 0 TO SEL SOLVE-IT ENDOF
  ENDCASE ;

: SOLVE-HELP ( -- )
  S" Solve" TEXT-PAGE
  S" Tab goes from one kind of problem to the next." PAGE-LINE
  S" Up and Down choose a line; type, or Enter to" PAGE-LINE
  S" change it. The answers follow each change." PAGE-LINE  S" " PAGE-LINE
  S" A polynomial: 1 0 -2 is x^2 - 2. All its roots," PAGE-LINE
  S" complex ones too, by Durand and Kerner's method." PAGE-LINE  S" " PAGE-LINE
  S" f(x) = 0: x cos x - is cos x - x. The range is" PAGE-LINE
  S" cut into 400 steps; a change of sign is halved" PAGE-LINE
  S" down to the root (poles are passed over), and a" PAGE-LINE
  S" low point that touches 0 is a root too. Angles" PAGE-LINE
  S" are in radians here: put deg first for degrees." PAGE-LINE  S" " PAGE-LINE
  S" Linear equations: 2 1 -1 8 is 2x1 + x2 - x3 = 8." PAGE-LINE
  S" Gaussian elimination, with the determinant." PAGE-LINE
  WAIT-PAGE ;

CREATE KEY-CHAR 1 ALLOT   0 VALUE SAVED-DEG
: SOLVE ( -- )
  DEGREES? TO SAVED-DEG  FALSE TO DEGREES?           \ radians, as mathematics has them
  0 TO SEL  SOLVE-IT  APP-SCREEN
  BEGIN
    DRAW-SOLVE
    GETKEY CASE
      K-UP OF SEL 1- 0 MAX TO SEL ENDOF
      K-DOWN OF SEL 1+ #FIELDS 1- MIN TO SEL ENDOF
      K-TAB OF MODE 1+ 3 MOD TO MODE 0 TO SEL SOLVE-IT ENDOF
      K-ENTER OF SEL FIELD 2DROP DROP NIP COUNT EDIT-FIELD ENDOF
      K-F1 OF SOLVE-HELP ENDOF
      [CHAR] ? OF SOLVE-HELP ENDOF
      K-ESC OF END-APP-SCREEN SAVED-DEG TO DEGREES? EXIT ENDOF
      DUP BL 127 WITHIN IF DUP KEY-CHAR C! KEY-CHAR 1 EDIT-FIELD THEN
    ENDCASE
  AGAIN ;
