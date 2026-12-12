\ stats.fs -- statistics: the mean, median, quartiles and standard
\ deviations of a list of numbers, and for pairs x, y the best line or
\ curve through them (linear, quadratic, exponential, power or
\ logarithmic), with a plot.
\ A CalcForth tool: TOOLS, or  INCLUDE apps/tools/stats.fs  then  STATS
\
\ Type a number to add it, or two (12.5, 3 or 12.5 3) to add a pair. The
\ list is kept in apps/tools/stats.csv; I reads one from any CSV file.

REQUIRE apps/lib/eng.fs
REQUIRE apps/lib/screen.fs
DECIMAL

\ ---------------------------------------------------------------- the data

0 VALUE MAXN   0 VALUE XS   0 VALUE YS   0 VALUE HASY   0 VALUE SORTED
0 VALUE #N     0 VALUE #PAIRS
: X@ ( i -- ) ( F: -- x )  FLOATS XS + F@ ;
: Y@ ( i -- ) ( F: -- y )  FLOATS YS + F@ ;
: Y? ( i -- flag )  HASY + C@ 0<> ;
: S@ ( i -- ) ( F: -- x )  FLOATS SORTED + F@ ;

: MAKE-ROOM ( -- ior )   \ room for as many values as the memory allows, up to 500
  500 TO MAXN
  BEGIN
    MAXN FLOATS 3 * MAXN + ALLOCATE 0= IF
      DUP TO XS  MAXN FLOATS + DUP TO YS  MAXN FLOATS + DUP TO SORTED  MAXN FLOATS + TO HASY
      0 EXIT THEN
    DROP MAXN 2/ TO MAXN  MAXN 50 <
  UNTIL -59 ;
: FREE-ROOM ( -- )  XS ?DUP IF FREE DROP 0 TO XS THEN ;

: ADD-POINT ( flag -- ) ( F: x y -- )   \ y is used if flag is true
  #N MAXN = IF DROP FDROP FDROP EXIT THEN
  #N HASY + C!  #N FLOATS YS + F!  #N FLOATS XS + F!  #N 1+ TO #N ;
: DELETE-POINT ( i -- )
  #N 1- SWAP ?DO
    I 1+ X@ I FLOATS XS + F!  I 1+ Y@ I FLOATS YS + F!  I 1+ HASY + C@ I HASY + C!
  LOOP  #N 1- TO #N ;
: SWAP-POINTS ( i j -- )
  {: a b :}
  a X@ b X@ a FLOATS XS + F! b FLOATS XS + F!
  a Y@ b Y@ a FLOATS YS + F! b FLOATS YS + F!
  a HASY + C@ b HASY + C@ a HASY + C! b HASY + C! ;
: SORT-POINTS ( -- )   \ in order of x (Shell's sort, swapping)
  {: | gap jx :}
  #N 2/ TO gap
  BEGIN gap 0> WHILE
    #N gap ?DO
      I TO jx
      BEGIN jx gap < 0= IF jx X@ jx gap - X@ F< ELSE FALSE THEN WHILE
        jx jx gap - SWAP-POINTS  jx gap - TO jx
      REPEAT
    LOOP
    gap 2/ TO gap
  REPEAT ;

\ Fields of a line, between commas, semicolons, tabs or spaces
: SEP? ( char -- flag )  DUP BL = OVER 9 = OR OVER [CHAR] , = OR SWAP [CHAR] ; = OR ;
: SKIP-BL ( c-addr u -- c-addr' u' )  BEGIN DUP IF OVER C@ BL = ELSE FALSE THEN WHILE 1 /STRING REPEAT ;
: NEXT-FIELD ( c-addr u -- rest u' field u2 )
  SKIP-BL  OVER >R                           \ the field starts here
  BEGIN DUP IF OVER C@ SEP? 0= ELSE FALSE THEN WHILE 1 /STRING REPEAT
  OVER R@ - >R                               \ its length
  SKIP-BL  DUP IF OVER C@ SEP? IF 1 /STRING THEN THEN
  R> R> SWAP ;
: FIELD# ( c-addr u n -- field u2 )   \ field n, counting from 1
  {: n :}  n 1 MAX 1 ?DO NEXT-FIELD 2DROP LOOP  NEXT-FIELD 2SWAP 2DROP ;
: NUMBER? ( c-addr u -- flag ) ( F: -- r | )
  TRIM DUP 0= IF 2DROP FALSE EXIT THEN  SI>F ;
: PAIR? ( c-addr u -- n ) ( F: -- x y | x | )   \ 0, 1 or 2 numbers
  2DUP 1 FIELD# NUMBER? 0= IF 2DROP 0 EXIT THEN
  2 FIELD# NUMBER? IF 2 ELSE 1 THEN ;

: DATA-FILE ( -- c-addr u )  S" apps/tools/stats.csv" ;
CREATE LINE-IN 202 ALLOT
: ADD-LINE ( c-addr u xcol ycol -- )   \ the numbers in two columns (ycol 0: none)
  {: a u xc yc :}
  a u xc FIELD# NUMBER? 0= IF EXIT THEN
  yc IF a u yc FIELD# NUMBER? ELSE FALSE THEN
  DUP 0= IF 0E0 THEN ADD-POINT ;
: READ-POINTS ( fid xcol ycol -- )   \ from a file, a line at a time
  {: f xc yc :}
  BEGIN LINE-IN 200 f READ-LINE 0= AND WHILE LINE-IN SWAP xc yc ADD-LINE REPEAT DROP ;
: LOAD-DATA ( -- )
  0 TO #N  DATA-FILE R/O OPEN-FILE IF DROP EXIT THEN
  DUP 1 2 READ-POINTS CLOSE-FILE DROP ;
: SAVE-DATA ( -- )
  DATA-FILE W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  #N 0 ?DO
    <$ I X@ 9 (PLAIN) I Y? IF [CHAR] , $C+ I Y@ 9 (PLAIN) THEN $> f WRITE-LINE DROP
  LOOP f CLOSE-FILE DROP ;

\ ---------------------------------------------------------------- the results

FVALUES MEAN SDS SDP MEDIAN Q1 Q3 MINX MAXX SUMX
FVALUES MX MY SXX SYY SXY FA FB FC R2 RR
0 VALUE FIT   0 VALUE FIT-OK
5 CONSTANT #FITS
: FIT-NAME ( i -- c-addr u )
  CASE 0 OF S" Linear" ENDOF 1 OF S" Quadratic" ENDOF 2 OF S" Exponential" ENDOF
       3 OF S" Power" ENDOF S" Logarithmic" ROT ENDCASE ;
: FIT-FORM ( i -- c-addr u )
  CASE 0 OF S" y = a + bx" ENDOF 1 OF S" y = a + bx + cx^2" ENDOF 2 OF S" y = a e^(bx)" ENDOF
       3 OF S" y = a x^b" ENDOF S" y = a + b ln x" ROT ENDCASE ;

: SORT-X ( -- )   \ a sorted copy of the x values (Shell's sort)
  {: | gap jx :}
  #N 0 ?DO I X@ I FLOATS SORTED + F! LOOP
  #N 2/ TO gap
  BEGIN gap 0> WHILE
    #N gap ?DO
      I S@  I TO jx
      BEGIN jx gap < 0= IF FDUP jx gap - S@ F< ELSE FALSE THEN WHILE
        jx gap - S@ jx FLOATS SORTED + F!  jx gap - TO jx
      REPEAT
      jx FLOATS SORTED + F!
    LOOP
    gap 2/ TO gap
  REPEAT ;
: MEDIAN-OF ( lo hi -- ) ( F: -- m )   \ of the sorted values from lo up to hi
  OVER - DUP 0= IF 2DROP 0E0 EXIT THEN
  2 /MOD ROT + SWAP IF S@ ELSE DUP S@ 1- S@ F+ 2E0 F/ THEN ;

: ONE-VARIABLE ( -- )
  #N 0= IF EXIT THEN
  0E0 #N 0 ?DO I X@ F+ LOOP FDUP TO SUMX #N S>F F/ TO MEAN
  0E0 #N 0 ?DO I X@ MEAN F- FSQUARE F+ LOOP
  FDUP #N S>F F/ FSQRT TO SDP
  #N 1 > IF #N 1- S>F F/ FSQRT ELSE FDROP 0E0 THEN TO SDS
  SORT-X  0 S@ TO MINX  #N 1- S@ TO MAXX
  0 #N MEDIAN-OF TO MEDIAN
  #N 1 = IF MEDIAN TO Q1 MEDIAN TO Q3 EXIT THEN
  0 #N 2/ MEDIAN-OF TO Q1  #N 1+ 2/ #N MEDIAN-OF TO Q3 ;

\ The pairs, changed for the kind of fit: u from x and v from y
: U ( i -- flag ) ( F: -- u | )
  X@ FIT 3 5 WITHIN IF FDUP F0> IF FLN TRUE ELSE FDROP FALSE THEN ELSE TRUE THEN ;
: V ( i -- flag ) ( F: -- v | )
  Y@ FIT 2 4 WITHIN IF FDUP F0> IF FLN TRUE ELSE FDROP FALSE THEN ELSE TRUE THEN ;
: UV ( i -- flag ) ( F: -- u v | )
  DUP Y? 0= IF DROP FALSE EXIT THEN
  DUP U 0= IF DROP FALSE EXIT THEN  V IF TRUE ELSE FDROP FALSE THEN ;

: PREDICT ( F: x -- y )
  FIT CASE
    0 OF FB F* FA F+ ENDOF
    1 OF FDUP FC F* FB F+ F* FA F+ ENDOF
    2 OF FB F* FEXP FA F* ENDOF
    3 OF FDUP F0> IF FLN FB F* FEXP FA F* ELSE FDROP 0E0 0E0 F/ THEN ENDOF
    4 OF FDUP F0> IF FLN FB F* FA F+ ELSE FDROP 0E0 0E0 F/ THEN ENDOF
  ENDCASE ;

: STRAIGHT ( -- )   \ the least-squares line through the (u, v)
  {: | n :}
  0E0 0E0 0 TO n  #N 0 ?DO I UV IF FROT F+ FROT FROT F+ FSWAP n 1+ TO n THEN LOOP
  n 2 < IF FDROP FDROP EXIT THEN
  n S>F F/ TO MY  n S>F F/ TO MX
  0E0 TO SXX 0E0 TO SYY 0E0 TO SXY
  #N 0 ?DO I UV IF MY F- FSWAP MX F- FOVER FOVER F* SXY F+ TO SXY
    FSQUARE SXX F+ TO SXX  FSQUARE SYY F+ TO SYY THEN LOOP
  SXX F0= IF EXIT THEN
  SXY SXX F/ TO FB  MY FB MX F* F- TO FA
  SXX SYY F* FDUP F0> IF FSQRT SXY FSWAP F/ ELSE FDROP 0E0 THEN TO RR
  FIT 2 4 WITHIN IF FA FEXP TO FA THEN
  TRUE TO FIT-OK ;

\ y = a + b t + c t^2 with t = x - mean, solved by Cramer's rule, then
\ written in x
FVALUES S1 S2 S3 S4 T0 T1 T2 DET
FVALUES M1 M2 M3 M4 M5 M6 M7 M8 M9
: DET3 ( F: a b c d e f g h k -- det )   \ a 3 x 3 determinant, row by row
  TO M9 TO M8 TO M7 TO M6 TO M5 TO M4 TO M3 TO M2 TO M1
  M1 M5 M9 F* M6 M8 F* F- F*  M2 M4 M9 F* M6 M7 F* F- F* F-  M3 M4 M8 F* M5 M7 F* F- F* F+ ;
: QUADRATIC ( -- )
  {: | n :}
  0 TO n 0E0 #N 0 ?DO I Y? IF I X@ F+ n 1+ TO n THEN LOOP
  n 3 < IF FDROP EXIT THEN  n S>F F/ TO MX
  0E0 TO S1 0E0 TO S2 0E0 TO S3 0E0 TO S4 0E0 TO T0 0E0 TO T1 0E0 TO T2
  #N 0 ?DO I Y? IF
    I X@ MX F-  I Y@                                   ( F: t y )
    FDUP T0 F+ TO T0  FOVER F* FDUP T1 F+ TO T1  FOVER F* T2 F+ TO T2
    FDUP S1 F+ TO S1  FDUP FSQUARE FDUP S2 F+ TO S2  FOVER F* FDUP S3 F+ TO S3  F* S4 F+ TO S4
  THEN LOOP
  n S>F S1 S2  S1 S2 S3  S2 S3 S4  DET3 TO DET
  DET FABS 1E-30 F< IF EXIT THEN
  T0 S1 S2  T1 S2 S3  T2 S3 S4  DET3 DET F/            \ a
  n S>F T0 S2  S1 T1 S3  S2 T2 S4  DET3 DET F/         \ b
  n S>F S1 T0  S1 S2 T1  S2 S3 T2  DET3 DET F/ TO FC   \ c
  FDUP 2E0 FC F* MX F* F- TO FB                        \ b - 2 c m
  MX F* FNEGATE F+ FC MX FSQUARE F* F+ TO FA           \ a - b m + c m^2
  TRUE TO FIT-OK ;

: GOODNESS ( -- )   \ R squared, from what the curve leaves unexplained
  {: | n :}
  0E0 0 TO n  #N 0 ?DO I Y? IF I Y@ F+ n 1+ TO n THEN LOOP  n S>F F/ TO MY
  0E0 0E0 #N 0 ?DO I Y? IF
    I Y@ MY F- FSQUARE F+  FSWAP I X@ PREDICT I Y@ F- FSQUARE F+ FSWAP THEN LOOP
  FDUP F0> IF F/ 1E0 FSWAP F- ELSE FDROP FDROP 1E0 THEN TO R2 ;

: WORK-OUT ( -- )
  0 TO #PAIRS  #N 0 ?DO I Y? IF #PAIRS 1+ TO #PAIRS THEN LOOP
  ONE-VARIABLE
  FALSE TO FIT-OK  0E0 TO FC  0E0 TO RR
  FIT 1 = IF QUADRATIC ELSE STRAIGHT THEN
  FIT-OK IF GOODNESS THEN ;

\ ---------------------------------------------------------------- the screen

: SCI ( digits -- ) ( F: r -- )
  {: d | e :}
  FDUP F0< IF [CHAR] - $C+ FABS THEN
  FDUP FLOG FLOOR F>S TO e  e NEGATE S>F FALOG F*
  FDUP 9.99999E0 F> IF 10E0 F/ e 1+ TO e THEN
  $CUR @ >R d 1- 0 MAX F>$ $+ R> $TRIM0  [CHAR] e $C+ e N>$ $+ ;
: (G) ( digits -- ) ( F: r -- )   \ digits significant digits, a power of ten if need be
  FDUP FDUP F= 0= IF DROP FDROP S" -" $+ EXIT THEN
  FDUP F0= IF DROP FDROP [CHAR] 0 $C+ EXIT THEN
  FDUP FABS 1E-3 F<  FDUP FABS 1E7 F< 0= OR IF SCI EXIT THEN
  (PLAIN) ;

0 VALUE CUR   0 VALUE TOP   0 VALUE PLOTTING
22 CONSTANT LIST-W   21 CONSTANT LIST-N
: LIST-ROW ( i -- )
  DUP TOP - DUP 0 LIST-N WITHIN 0= IF 2DROP EXIT THEN 2 + {: ix row :}
  ix CUR = HILITE
  $CLEAR ix 1+ N>$ 3 $RIGHT BL $C+  <$ ix X@ 5 (G) $> 9 $RIGHT
  ix Y? IF BL $C+ <$ ix Y@ 5 (G) $> 8 $RIGHT THEN
  0 row LIST-W $AT-FIELD  BLACK TEXT-BG ! ;
: DRAW-LIST ( -- )
  #N 0= IF GRAY COLOR 0 2 S" No numbers yet:" AT-TEXT 0 3 S" type one, or a pair" AT-TEXT EXIT THEN
  #N TOP LIST-N + MIN TOP ?DO I LIST-ROW LOOP ;

: RESULT ( c-addr u row -- )   \ a label, and the number being built, at the right
  >R  LIGHT-GRAY COLOR  23 R@ 2SWAP 12 AT-FIELD  WHITE COLOR  35 R> 18 $AT-FIELD ;
: NUM-ROW ( c-addr u row -- ) ( F: r -- )  >R $CLEAR 7 (G) R> RESULT ;
: DRAW-RESULTS ( -- )
  BLACK TEXT-BG !  23 2 DO 23 I S" " 30 AT-FIELD LOOP
  #N 0= IF EXIT THEN
  $CLEAR #N N>$ $+  S" n" 2 RESULT
  MEAN S" Mean" 3 NUM-ROW      MEDIAN S" Median" 4 NUM-ROW
  SDS S" Std dev" 5 NUM-ROW    SDP S" Pop std dev" 6 NUM-ROW
  MINX S" Min" 7 NUM-ROW       MAXX S" Max" 8 NUM-ROW
  Q1 S" Q1" 9 NUM-ROW          Q3 S" Q3" 10 NUM-ROW
  SUMX S" Sum" 11 NUM-ROW
  #PAIRS 0= IF EXIT THEN
  $CLEAR #PAIRS N>$ $+  S" Pairs" 12 RESULT
  YELLOW COLOR  $CLEAR FIT FIT-NAME $+ S"  fit (F)" $+  23 14 30 $AT-FIELD
  WHITE COLOR   23 15 FIT FIT-FORM 30 AT-FIELD
  FIT-OK 0= IF GRAY COLOR 23 16 S" Not enough pairs for it" 30 AT-FIELD EXIT THEN
  FA S" a" 16 NUM-ROW  FB S" b" 17 NUM-ROW
  FIT 1 = IF FC S" c" 18 NUM-ROW ELSE RR S" r" 18 NUM-ROW THEN
  R2 S" R^2" 19 NUM-ROW ;

: SHOW-CUR ( -- )
  CUR #N 1- MIN 0 MAX TO CUR
  CUR TOP < IF CUR TO TOP THEN  CUR TOP LIST-N + < 0= IF CUR LIST-N - 1+ TO TOP THEN ;
: DRAW-ALL ( -- )
  BLACK FILL-SCREEN BLACK TEXT-BG !  S" Statistics" TITLE-BAR
  SHOW-CUR DRAW-LIST DRAW-RESULTS
  S" Type numbers, Del, F fit, Tab plot, P, I, ?, Esc" KEY-BAR ;

\ ---------------------------------------------------------------- the plot

36 CONSTANT PX   16 CONSTANT PY   278 CONSTANT PW   256 CONSTANT PH
CREATE COUNTS 12 CELLS ALLOT
FVALUES XLO XHI YLO YHI
: >PX ( F: x -- ) ( -- px )  XLO F- XHI XLO F- F/ PW S>F F* F>S PX + ;
: >PY ( F: y -- ) ( -- py )  YLO F- YHI YLO F- F/ PH S>F F* F>S PH PY + SWAP - ;
: WIDEN ( F: lo hi -- lo' hi' )   \ 5% more each way; a range of 0 becomes 2
  FOVER FOVER F= IF FDROP FDROP FDUP 1E0 F- FSWAP 1E0 F+ EXIT THEN
  FOVER FOVER FSWAP F- 0.05E0 F*  FROT FOVER F-  FROT FROT F+ ;
: AXIS-LABELS ( -- )
  LIGHT-GRAY COLOR BLACK TEXT-BG !
  0 PY <$ YHI 4 (G) $> XY-TEXT  0 PY PH + 12 - <$ YLO 4 (G) $> XY-TEXT
  PX PY PH + 2 + <$ XLO 4 (G) $> XY-TEXT
  <$ XHI 4 (G) $> DUP 6 * PX PW + SWAP - PY PH + 2 + 2SWAP XY-TEXT ;
: FRAME ( -- )
  DARK-GRAY COLOR  PX PY PW PH RECT
  XLO F0< XHI F0> AND IF 0E0 >PX PY OVER PY PH + LINE THEN
  YLO F0< YHI F0> AND IF PX 0E0 >PY PX PW + OVER LINE THEN ;

: SCATTER ( -- )
  {: | first ox oy ok :}
  TRUE TO first
  #N 0 ?DO I Y? IF
    first IF I X@ FDUP TO XLO TO XHI I Y@ FDUP TO YLO TO YHI FALSE TO first THEN
    I X@ FDUP XLO FMIN TO XLO XHI FMAX TO XHI
    I Y@ FDUP YLO FMIN TO YLO YHI FMAX TO YHI
  THEN LOOP
  XLO XHI WIDEN TO XHI TO XLO  YLO YHI WIDEN TO YHI TO YLO
  FRAME AXIS-LABELS
  FIT-OK IF                                               \ the curve
    YELLOW COLOR FALSE TO ok
    141 0 DO
      XHI XLO F- I S>F F* 140E0 F/ XLO F+ FDUP >PX  PREDICT
      FDUP FDUP F= IF FDUP YHI F< FDUP YLO F> AND ELSE FALSE THEN
      IF >PY ok IF 2DUP ox oy LINE THEN TO oy TO ox TRUE TO ok
      ELSE FDROP DROP FALSE TO ok THEN
    LOOP
  THEN
  CYAN COLOR
  #N 0 ?DO I Y? IF I X@ >PX I Y@ >PY 2 FILL-CIRCLE THEN LOOP
  WHITE COLOR BLACK TEXT-BG !
  PX 2 + PY 2 + <$ FIT FIT-NAME $+ S" : " $+ FIT FIT-FORM $+ $> XY-TEXT ;

: BAR ( i k -- )   \ bar i of k, from the counts
  {: ix k | x w h :}
  PW ix * k / PX + 1+ TO x   PW k / 2 - 1 MAX TO w
  PY PH +  ix CELLS COUNTS + @ S>F >PY - TO h
  h 0> IF BLUE COLOR x PY PH + h - w h FILL-RECT THEN ;
: HISTOGRAM ( -- )
  {: | k most :}
  #N S>F FSQRT FROUND F>S 5 MAX 12 MIN #N MIN TO k
  MINX MAXX FOVER FOVER F= IF WIDEN THEN TO XHI TO XLO
  COUNTS k CELLS ERASE
  #N 0 ?DO I X@ XLO F- XHI XLO F- F/ k S>F F* F>S 0 MAX k 1- MIN CELLS COUNTS + 1 SWAP +! LOOP
  0 k 0 ?DO I CELLS COUNTS + @ MAX LOOP TO most
  0E0 TO YLO  most S>F 1.05E0 F* TO YHI
  FRAME AXIS-LABELS
  k 0 ?DO I k BAR LOOP
  YELLOW COLOR  MEAN >PX DUP PY SWAP PY PH + LINE
  MAGENTA COLOR MEDIAN >PX DUP PY SWAP PY PH + LINE
  WHITE COLOR BLACK TEXT-BG !
  PX 2 + PY 2 + S" Mean" XY-TEXT  YELLOW COLOR PX 32 + PY 2 + S" |" XY-TEXT
  WHITE COLOR PX 44 + PY 2 + S" Median" XY-TEXT  MAGENTA COLOR PX 86 + PY 2 + S" |" XY-TEXT ;

: PLOT ( -- )
  BEGIN
    BLACK FILL-SCREEN BLACK TEXT-BG !
    #PAIRS IF S" Plot: the pairs and the fit" ELSE S" Plot: how the numbers are spread" THEN TITLE-BAR
    #N 0= IF WHITE COLOR 0 2 S" Nothing to plot yet" AT-TEXT ELSE #PAIRS IF SCATTER ELSE HISTOGRAM THEN THEN
    S" F another fit, any other key: back" KEY-BAR
    GETKEY DUP [CHAR] f = SWAP [CHAR] F = OR
  WHILE FIT 1+ #FITS MOD TO FIT WORK-OUT REPEAT ;

\ ---------------------------------------------------------------- typing

: SAY ( c-addr u -- )  NOTE-BAR GETKEY DROP ;
: YES? ( -- flag )  GETKEY DUP [CHAR] y = SWAP [CHAR] Y = OR ;
CREATE KEY-CHAR 1 ALLOT
: ENTRY ( c-addr u -- n ) ( F: -- x y )   \ how many numbers; a missing y is 0
  PAIR? DUP 1 = IF 0E0 THEN DUP 0= IF 0E0 0E0 THEN ;
: ADD-TYPED ( c-addr u -- )   \ type a number or a pair, starting with this text
  S" A number, or a pair x, y:" 2SWAP 40 ASK-EDIT 0= IF 2DROP EXIT THEN
  ENTRY ?DUP 0= IF FDROP FDROP S" That is not a number" SAY EXIT THEN
  #N MAXN = IF FDROP FDROP DROP S" The list is full" SAY EXIT THEN
  2 = ADD-POINT  #N 1- TO CUR  SAVE-DATA WORK-OUT ;
: EDIT-POINT ( -- )   \ Enter: change the chosen number
  #N 0= IF EXIT THEN
  S" Change it to:" <$ CUR X@ 9 (PLAIN) CUR Y? IF S" , " $+ CUR Y@ 9 (PLAIN) THEN $>
  40 ASK-EDIT 0= IF 2DROP EXIT THEN
  ENTRY ?DUP 0= IF FDROP FDROP EXIT THEN
  2 = CUR HASY + C!  CUR FLOATS YS + F!  CUR FLOATS XS + F!  SAVE-DATA WORK-OUT ;
: DROP-POINT ( -- )
  #N 0= IF EXIT THEN  CUR DELETE-POINT  SAVE-DATA WORK-OUT ;
: CLEAR-ALL ( -- )
  #N 0= IF EXIT THEN
  S" Clear all the numbers? Y clears" NOTE-BAR YES? 0= IF EXIT THEN
  0 TO #N 0 TO CUR 0 TO TOP  SAVE-DATA WORK-OUT ;
: GUESS ( -- )   \ P: y for an x from the fit
  FIT-OK 0= IF S" No fit yet: type some pairs" SAY EXIT THEN
  S" x:" 0 0 30 ASK-EDIT 0= IF 2DROP EXIT THEN
  NUMBER? 0= IF S" That is not a number" SAY EXIT THEN
  $CLEAR S" x = " $+ FDUP 7 (G) S"   gives  y = " $+ PREDICT 7 (G) $@ SAY ;

CREATE PATH$ 64 ALLOT   S" apps/tools/data.csv" PATH$ PLACE
: IMPORT ( -- )   \ I: the numbers in one or two columns of a CSV file
  S" Read numbers from which file?" PATH$ COUNT 60 ASK-EDIT 0= IF 2DROP EXIT THEN
  TRIM PATH$ 64 PLACE-MAX
  S" Columns: x, or x and y (1 2):" S" 1 2" 10 ASK-EDIT 0= IF 2DROP EXIT THEN
  2DUP 1 FIELD# NUMBER? 0= IF 2DROP EXIT THEN F>S 1 MAX >R
  2 FIELD# NUMBER? IF F>S 0 MAX ELSE 0 THEN >R
  PATH$ COUNT R/O OPEN-FILE IF DROP R> R> 2DROP S" That file is not on the SD card" SAY EXIT THEN
  #N IF S" Put its numbers in place of these? Y does" NOTE-BAR YES? 0= IF
    CLOSE-FILE DROP R> R> 2DROP EXIT THEN THEN
  0 TO #N  DUP R> R> SWAP READ-POINTS CLOSE-FILE DROP
  0 TO CUR 0 TO TOP  SAVE-DATA WORK-OUT
  $CLEAR #N N>$ $+ S"  read" $+ #N MAXN = IF S" : the most there is room for" $+ THEN $@ SAY ;

: STATS-HELP ( -- )
  S" Statistics" TEXT-PAGE
  S" 0-9 . -    add a number, or a pair: 12.5, 3" PAGE-LINE
  S" Up, Down   choose one; Enter changes it, Del" PAGE-LINE
  S"            takes it out" PAGE-LINE
  S" F          the kind of fit for the pairs" PAGE-LINE
  S" Tab        plot: the pairs and the fit, or how" PAGE-LINE
  S"            the numbers are spread" PAGE-LINE
  S" P          the y the fit gives for an x" PAGE-LINE
  S" S          sort by x      C  clear them all" PAGE-LINE
  S" I          read a CSV file's columns" PAGE-LINE  S" " PAGE-LINE
  S" Std dev divides by n-1 (a sample), Pop std dev by" PAGE-LINE
  S" n. Q1 and Q3 are the medians of the lower and" PAGE-LINE
  S" upper halves, without the median itself." PAGE-LINE
  S" Exponential and power fits need y > 0, power and" PAGE-LINE
  S" logarithmic x > 0; r is of the straight line they" PAGE-LINE
  S" make with logarithms, R^2 of the curve itself." PAGE-LINE
  WAIT-PAGE ;

: NUMBER-KEY? ( key -- flag )
  DUP [CHAR] 0 - 10 U< OVER [CHAR] . = OR SWAP [CHAR] - = OR ;
: STATS ( -- )
  MAKE-ROOM IF S" Not enough memory" NOTE-BAR GETKEY DROP EXIT THEN
  LOAD-DATA  0 TO CUR 0 TO TOP  WORK-OUT
  APP-SCREEN
  BEGIN
    DRAW-ALL
    GETKEY CASE
      K-UP OF CUR 1- 0 MAX TO CUR ENDOF
      K-DOWN OF CUR 1+ TO CUR ENDOF
      K-PRIOR OF CUR LIST-N - 0 MAX TO CUR ENDOF
      K-NEXT OF CUR LIST-N + TO CUR ENDOF
      K-HOME OF 0 TO CUR ENDOF
      K-END OF #N TO CUR ENDOF
      K-ENTER OF EDIT-POINT ENDOF
      K-DELETE OF DROP-POINT ENDOF
      K-BS OF DROP-POINT ENDOF
      K-TAB OF PLOT ENDOF
      [CHAR] f OF FIT 1+ #FITS MOD TO FIT WORK-OUT ENDOF
      [CHAR] F OF FIT 1+ #FITS MOD TO FIT WORK-OUT ENDOF
      [CHAR] p OF GUESS ENDOF   [CHAR] P OF GUESS ENDOF
      [CHAR] s OF SORT-POINTS SAVE-DATA WORK-OUT ENDOF
      [CHAR] S OF SORT-POINTS SAVE-DATA WORK-OUT ENDOF
      [CHAR] c OF CLEAR-ALL ENDOF  [CHAR] C OF CLEAR-ALL ENDOF
      [CHAR] i OF IMPORT ENDOF     [CHAR] I OF IMPORT ENDOF
      K-F1 OF STATS-HELP ENDOF  [CHAR] ? OF STATS-HELP ENDOF
      K-ESC OF END-APP-SCREEN FREE-ROOM EXIT ENDOF
      DUP NUMBER-KEY? IF DUP KEY-CHAR C! KEY-CHAR 1 ADD-TYPED THEN
    ENDCASE
  AGAIN ;
