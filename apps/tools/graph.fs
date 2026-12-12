\ graph.fs -- graph y = f(x) and explore it: trace, roots, maxima and
\ minima, slopes and areas.
\ A CalcForth tool: TOOLS, or  INCLUDE apps/tools/graph.fs  then  GRAPH
\
\ The formula is written as on paper, with x for x (sin(x)/x, x^2 - 2,
\ 1/(x^2 + 1)), or the way the RPN calculator works:
\   x sin x /        sin(x)/x
\   x sq 2 -         x^2 - 2
\   1 x x * 1 + /    1/(x^2 + 1)

REQUIRE apps/lib/rpn.fs
REQUIRE apps/lib/infix.fs
REQUIRE apps/lib/screen.fs
DECIMAL

CREATE EXPR 54 ALLOT   S" sin(x)/x" EXPR PLACE
0 VALUE PLOT-XT   0 VALUE PLOT-DONE   0 VALUE AUTO-Y   0 VALUE CUR-PX   0 VALUE MARKED
-10E0 FVALUE XMIN   10E0 FVALUE XMAX   -1E0 FVALUE YMIN   1E0 FVALUE YMAX   0E0 FVALUE MARK-X
CREATE PLOT-MSG 54 ALLOT   0 PLOT-MSG C!
0 CONSTANT PX0   26 CONSTANT PY0   320 CONSTANT PW   260 CONSTANT PH     \ the plot area
CREATE YS PW FLOATS ALLOT   CREATE OKS PW CELLS ALLOT        \ the samples
FVALUES LO HI A B FA M FM G1 G2
0 VALUE P0   0 VALUE P1

: FDEPTH! ( n -- )   \ put the float stack back to n items
  BEGIN FDEPTH OVER > WHILE FDROP REPEAT  BEGIN FDEPTH OVER < WHILE 0E0 REPEAT DROP ;
: FINITE? ( F: r -- r ) ( -- flag )  FDUP FDUP F= IF FDUP FABS 1E300 F< ELSE FALSE THEN ;
: F(X) ( F: x -- y ) ( -- flag )   \ the formula at x; false if it fails or is not finite
  TO X  FDEPTH >R  PLOT-XT ['] EXECUTE CATCH
  IF DROP R> FDEPTH! 0E0 FALSE EXIT THEN
  FDEPTH R@ 1+ <> IF R> 1+ FDEPTH! FALSE EXIT THEN
  R> DROP FINITE? ;
: PX>X ( px -- ) ( F: -- x )  S>F XMAX XMIN F- F* PW 1- S>F F/ XMIN F+ ;
: Y>PY ( F: y -- ) ( -- py )
  YMAX FSWAP F- YMAX YMIN F- F/ PH 1- S>F F* -1E5 FMAX 1E5 FMIN FROUND F>S PY0 + ;
: X>PX ( F: x -- ) ( -- px )
  XMIN F- XMAX XMIN F- F/ PW 1- S>F F* -1E5 FMAX 1E5 FMIN FROUND F>S PX0 + ;
: Y@ ( p -- ) ( F: -- y )  FLOATS YS + F@ ;
: OK@ ( p -- flag )  DUP 0< OVER PW 1- > OR IF DROP FALSE ELSE CELLS OKS + @ THEN ;

: SAMPLE ( -- )   \ the formula at every column; the y range when it is automatic
  1E300 TO LO  -1E300 TO HI
  PW 0 DO
    I PX>X F(X) DUP I CELLS OKS + !
    IF FDUP I FLOATS YS + F!  FDUP LO FMIN TO LO  HI FMAX TO HI ELSE FDROP THEN
  LOOP
  AUTO-Y 0= IF EXIT THEN
  LO HI F> IF -1E0 TO LO 1E0 TO HI THEN                                    \ nothing to show
  HI LO F-  HI FABS LO FABS FMAX 1E-9 F* 1E-300 FMAX F< IF LO 1E0 F- TO LO  HI 1E0 F+ TO HI THEN
  HI LO F- 0.05E0 F*  FDUP HI F+ TO YMAX  LO FSWAP F- TO YMIN ;

: $NUM ( F: r -- )  6 (ENG) DUP BL = IF DROP ELSE $C+ THEN ;
: $NUM10 ( F: r -- )  10 (ENG) DUP BL = IF DROP ELSE $C+ THEN ;
: AXES ( -- )
  DARK-GRAY COLOR
  XMIN F0< XMAX F0> AND IF 0E0 X>PX DUP PY0 SWAP PY0 PH + 1- LINE THEN
  YMIN F0< YMAX F0> AND IF 0E0 Y>PY >R PX0 R@ PX0 PW + 1- R> LINE THEN
  GRAY COLOR
  $CLEAR YMAX $NUM  2 PY0 $@ GTEXT
  $CLEAR YMIN $NUM  2 PY0 PH + 24 - $@ GTEXT
  $CLEAR XMIN $NUM  2 PY0 PH + 12 - $@ GTEXT
  $CLEAR XMAX $NUM  PW 2 - $@ NIP 6 * -  PY0 PH + 12 - $@ GTEXT ;
: CLAMP-Y ( py -- py' )  PY0 MAX PY0 PH + 1- MIN ;
: CURVE ( -- )
  YELLOW COLOR
  PW 1 DO
    I 1- OK@ I OK@ AND IF
      I 1- Y@ Y>PY TO P0  I Y@ Y>PY TO P1
      P0 P1 - ABS PH <                                    \ not a jump across the plot
      P0 P1 MAX PY0 < 0= AND  P0 P1 MIN PY0 PH + 1- > 0= AND IF
        I 1- PX0 + P0 CLAMP-Y  I PX0 + P1 CLAMP-Y LINE
      THEN
    THEN
  LOOP ;
: CURSOR ( -- )
  CYAN COLOR CUR-PX PX0 + PY0 CUR-PX PX0 + PY0 PH + 1- LINE
  MARKED IF ORANGE COLOR MARK-X X>PX DUP PX0 PW + < OVER PX0 >= AND IF
    DUP PY0 SWAP PY0 PH + 1- LINE ELSE DROP THEN THEN
  CUR-PX OK@ IF WHITE COLOR CUR-PX PX0 + CUR-PX Y@ Y>PY CLAMP-Y 3 FILL-CIRCLE THEN ;
: INFO ( -- )   \ row 24: x and y at the cursor, or a message
  PLOT-MSG C@ IF YELLOW COLOR 0 24 PLOT-MSG COUNT 53 AT-FIELD EXIT THEN
  WHITE COLOR $CLEAR S" x " $+ CUR-PX PX>X $NUM S"    y " $+
  CUR-PX OK@ IF CUR-PX Y@ $NUM ELSE [CHAR] - $C+ THEN  0 24 53 $AT-FIELD ;
: PLOT-TITLE ( -- )
  $CLEAR S" Graph  y = " $+ EXPR COUNT $+ 45 $PAD DEGREES? IF S" degrees" ELSE S" radians" THEN $+
  $@ TITLE-BAR ;
: PLOT-DRAW ( -- )
  BLACK FILL-SCREEN PLOT-TITLE  BLACK TEXT-BG !
  PLOT-XT IF SAMPLE AXES CURVE CURSOR THEN  INFO
  S" E formula, X Y range, Up/Down zoom, R M D S I, ?" KEY-BAR ;
: PLOT-NOTE ( c-addr u -- )  PLOT-MSG 54 PLACE-MAX ;

: COMPILE-EXPR ( -- )
  RPN-FORGET-LITS  0 TO PLOT-XT
  EXPR COUNT INFIX>RPN IF 2DROP EXPR COUNT THEN   \ as on paper, else RPN
  ['] RPN-COMPILE CATCH IF 2DROP S" A word in the formula is unknown" PLOT-NOTE EXIT THEN
  TO PLOT-XT ;

\ Finding things near the cursor
: CUR-X ( F: -- x )  CUR-PX PX>X ;
: GO-TO ( F: x -- )  X>PX PX0 - 0 MAX PW 1- MIN TO CUR-PX ;   \ the cursor to x
: CHANGE? ( p -- flag )   \ does the formula change sign between columns p and p+1?
  DUP OK@ OVER 1+ OK@ AND 0= IF DROP FALSE EXIT THEN
  DUP Y@ 1+ Y@ F* F0> 0= ;
: BISECT ( p -- ) ( F: -- x )
  DUP PX>X TO A  1+ PX>X TO B  A F(X) DROP TO FA
  60 0 DO A B F+ F2/ TO M  M F(X) DROP TO FM  FM FA F* F0> IF M TO A FM TO FA ELSE M TO B THEN LOOP
  A B F+ F2/ ;
: FOUND-ROOT ( F: x -- )  FDUP GO-TO $CLEAR S" Root at x = " $+ $NUM10 $@ PLOT-NOTE ;
: ROOT ( -- )   \ the change of sign nearest the cursor, then bisection
  PW 0 DO
    CUR-PX I + CHANGE? IF CUR-PX I + BISECT FOUND-ROOT UNLOOP EXIT THEN
    CUR-PX I - 1- CHANGE? IF CUR-PX I - 1- BISECT FOUND-ROOT UNLOOP EXIT THEN
  LOOP S" No change of sign on the plot" PLOT-NOTE ;
: BETTER ( p q sign -- flag )   \ is column q higher than p, counting with sign?
  >R DUP OK@ 0= IF 2DROP R> DROP FALSE EXIT THEN
  Y@ R@ S>F F*  Y@ R> S>F F*  F> ;
: CLIMB ( p sign -- p' )   \ walk along the samples while they rise (sign 1) or fall (-1)
  {: s :}
  BEGIN
    DUP DUP 1+ s BETTER IF 1+ ELSE
    DUP DUP 1- s BETTER IF 1- ELSE EXIT THEN THEN
  AGAIN ;
: REFINE ( p sign -- ) ( F: -- x )   \ golden-section search between the columns either side
  {: s :}  DUP 1- 0 MAX PX>X TO A  1+ PW 1- MIN PX>X TO B
  80 0 DO
    B A F- 0.381966E0 F* A F+ TO G1   B B A F- 0.381966E0 F* F- TO G2
    G1 F(X) DROP s S>F F*  G2 F(X) DROP s S>F F*  F< IF G1 TO A ELSE G2 TO B THEN
  LOOP  A B F+ F2/ ;
: EXTREMUM ( -- )   \ the maximum or minimum nearest the cursor
  CUR-PX OK@ 0= IF S" The formula fails here" PLOT-NOTE EXIT THEN
  CUR-PX 1 CLIMB  CUR-PX -1 CLIMB                               ( pmax pmin )
  OVER CUR-PX - ABS OVER CUR-PX - ABS > IF NIP -1 ELSE DROP 1 THEN   ( p sign )
  DUP >R REFINE FDUP GO-TO FDUP F(X) DROP
  $CLEAR R> 0> IF S" Maximum " ELSE S" Minimum " THEN $+ $NUM10 S"  at x = " $+ $NUM10 $@ PLOT-NOTE ;
: SLOPE ( -- )
  CUR-X FDUP FABS 1E0 FMAX 1E-6 F* TO M
  FDUP M F+ F(X) DROP FSWAP M F- F(X) DROP F- M F2* F/
  $CLEAR S" Slope dy/dx = " $+ $NUM10 $@ PLOT-NOTE ;
: AREA ( -- )   \ Simpson's rule from the mark to the cursor
  MARKED 0= IF S" S marks the start; then I" PLOT-NOTE EXIT THEN
  MARK-X TO A  CUR-X TO B  B A F- 400E0 F/ TO M
  A F(X) DROP B F(X) DROP F+
  400 1 DO I S>F M F* A F+ F(X) DROP I 1 AND IF 4E0 ELSE 2E0 THEN F* F+ LOOP
  M F* 3E0 F/
  $CLEAR S" Area from the mark = " $+ $NUM10 $@ PLOT-NOTE ;

: ASK ( c-addr u -- c-addr' u' flag )   \ type a line on row 24
  YELLOW COLOR 0 24 2SWAP 53 AT-FIELD  0 0  DARK-GRAY TEXT-BG ! WHITE COLOR
  0 25 53 EDIT-LINE  BLACK TEXT-BG ! ;
: NEW-RANGE ( F: lo hi -- )  FOVER FOVER F< 0= IF FDROP FDROP EXIT THEN TO XMAX TO XMIN ;
: ZOOM ( F: factor -- )   \ around the cursor
  CUR-X TO M  FDUP XMIN M F- F* M F+  FSWAP XMAX M F- F* M F+  NEW-RANGE  M GO-TO ;
: PLOT-HELP ( -- )
  S" Graph" TEXT-PAGE
  S" Write the formula as on paper, with x for x:" PAGE-LINE
  S" sin(x)/x   x^2 - 2   1/(x^2 + 1)   or in RPN, as" PAGE-LINE
  S" the calculator takes it:  x sin x /   x sq 2 -" PAGE-LINE
  S" E          type a new formula" PAGE-LINE
  S" X          the x range, as two numbers: -5 5" PAGE-LINE
  S" Y          the y range, or nothing for automatic" PAGE-LINE
  S" Left Right move the cursor; , and . one pixel" PAGE-LINE
  S" Up Down    zoom in and out around the cursor" PAGE-LINE
  S" R          the root nearest the cursor" PAGE-LINE
  S" M          the nearest maximum or minimum" PAGE-LINE
  S" D          the slope at the cursor" PAGE-LINE
  S" S, then I  mark a start, then the area to the cursor" PAGE-LINE
  S" A          angles in degrees or radians" PAGE-LINE
  S" Esc        leave" PAGE-LINE
  WAIT-PAGE ;
: PLOT-KEY ( key -- )
  0 PLOT-MSG C!
  >UPPER CASE
    K-ESC OF TRUE TO PLOT-DONE ENDOF
    K-LEFT OF CUR-PX 4 - 0 MAX TO CUR-PX ENDOF
    K-RIGHT OF CUR-PX 4 + PW 1- MIN TO CUR-PX ENDOF
    [CHAR] , OF CUR-PX 1- 0 MAX TO CUR-PX ENDOF
    [CHAR] . OF CUR-PX 1+ PW 1- MIN TO CUR-PX ENDOF
    K-UP OF 0.5E0 ZOOM ENDOF
    K-DOWN OF 2E0 ZOOM ENDOF
    [CHAR] E OF S" y = " ASK IF EXPR 54 PLACE-MAX COMPILE-EXPR ELSE 2DROP THEN ENDOF
    [CHAR] X OF S" x from, to:" ASK IF
        2DUP SI>F IF NEXT-TOKEN 2DROP NEXT-TOKEN SI>F IF 2DROP NEW-RANGE ELSE 2DROP FDROP THEN
        ELSE 2DROP THEN
      ELSE 2DROP THEN ENDOF
    [CHAR] Y OF S" y from, to (nothing: automatic):" ASK IF
        DUP 0= IF 2DROP TRUE TO AUTO-Y ELSE
        2DUP SI>F IF NEXT-TOKEN 2DROP NEXT-TOKEN SI>F IF
          2DROP FOVER FOVER F< IF TO YMAX TO YMIN FALSE TO AUTO-Y ELSE FDROP FDROP THEN
        ELSE 2DROP FDROP THEN ELSE 2DROP THEN THEN
      ELSE 2DROP THEN ENDOF
    [CHAR] R OF ROOT ENDOF
    [CHAR] M OF EXTREMUM ENDOF
    [CHAR] D OF SLOPE ENDOF
    [CHAR] S OF CUR-X TO MARK-X TRUE TO MARKED S" Marked; move, then I" PLOT-NOTE ENDOF
    [CHAR] I OF AREA ENDOF
    [CHAR] A OF DEGREES? 0= TO DEGREES? ENDOF
    [CHAR] ? OF PLOT-HELP ENDOF
  ENDCASE ;
: PLOT-LOOP ( -- )
  FALSE TO PLOT-DONE  FALSE TO DEGREES?  TRUE TO AUTO-Y  PW 2/ TO CUR-PX  FALSE TO MARKED
  COMPILE-EXPR
  BEGIN PLOT-DRAW GETKEY PLOT-KEY PLOT-DONE UNTIL ;
: GRAPH ( -- )   \ the grapher
  APP-SCREEN  DEGREES?  ['] PLOT-LOOP CATCH  SWAP TO DEGREES?  END-APP-SCREEN THROW ;
