\ mines.fs -- Mines: 40 mines are hidden in a 16 by 16 field. Open a square
\ and it shows how many mines touch it; open every square without a mine
\ to win, as fast as you can. The first square is always safe.
\ Arrows move, Space or Enter opens (on a number whose mines are all
\ flagged, it opens the squares around), F flags a mine, Esc stops.
\ A CalcForth game: GAMES, or  INCLUDE apps/games/mines.fs  then  MINES

REQUIRE apps/lib/game.fs
DECIMAL

16 CONSTANT SIDE   SIDE SIDE * CONSTANT SQUARES   40 CONSTANT #MINES
18 CONSTANT SQPX   16 CONSTANT MX   28 CONSTANT MY
CREATE MINE SQUARES ALLOT      \ 1 where a mine is
CREATE SEEN SQUARES ALLOT      \ 0 hidden, 1 open, 2 flagged
CREATE TODO SQUARES CELLS ALLOT   0 VALUE #TODO
0 VALUE CX  0 VALUE CY  0 VALUE #OPEN  0 VALUE #FLAGS  0 VALUE STARTED  0 VALUE BOOM
0 VALUE T0   0 VALUE SECS

: AT ( sq -- x y )  SIDE /MOD SQPX * MY + SWAP SQPX * MX + SWAP ;
\ Each square around sq: xt ( sq' -- )
: AROUND ( sq xt -- )
  {: sq xt :}  sq SIDE /MOD {: x y :}
  2 -1 DO 2 -1 DO
    I J OR IF
      x I + y J +  OVER 0 SIDE WITHIN OVER 0 SIDE WITHIN AND IF SIDE * + xt EXECUTE ELSE 2DROP THEN
    THEN
  LOOP LOOP ;
0 VALUE TALLY
: +MINE ( sq -- )  MINE + C@ TALLY + TO TALLY ;
: +FLAG ( sq -- )  SEEN + C@ 2 = 1 AND TALLY + TO TALLY ;
: NEAR ( sq -- n )  0 TO TALLY ['] +MINE AROUND TALLY ;
: FLAGS-NEAR ( sq -- n )  0 TO TALLY ['] +FLAG AROUND TALLY ;

: NUMBER-COLOR ( n -- color )
  CASE 1 OF CYAN ENDOF 2 OF GREEN ENDOF 3 OF RED ENDOF 4 OF MAGENTA ENDOF
       5 OF ORANGE ENDOF 6 OF TEAL ENDOF 7 OF WHITE ENDOF >R LIGHT-GRAY R> ENDCASE ;
CREATE ONE 1 ALLOT
: DRAW-SQ ( sq -- )
  DUP AT {: sq x y :}
  sq SEEN + C@ CASE
    0 OF GRAY COLOR x y SQPX 1- SQPX 1- FILL-RECT  LIGHT-GRAY COLOR x y SQPX 1- 1 FILL-RECT
         x y 1 SQPX 1- FILL-RECT ENDOF
    2 OF GRAY COLOR x y SQPX 1- SQPX 1- FILL-RECT
         RED COLOR x 5 + y 3 + x 13 + y 7 + x 5 + y 11 + FILL-TRIANGLE
         WHITE COLOR x 5 + y 3 + 1 12 FILL-RECT ENDOF
    BLACK COLOR x y SQPX 1- SQPX 1- FILL-RECT
    sq MINE + C@ IF
      sq BOOM = IF RED COLOR x y SQPX 1- SQPX 1- FILL-RECT THEN
      WHITE COLOR x 8 + y 8 + 5 FILL-CIRCLE
    ELSE sq NEAR ?DUP IF DUP NUMBER-COLOR COLOR [CHAR] 0 + ONE C! x 6 + y 3 + ONE 1 GTEXT THEN THEN
  ENDCASE ;
: CURSOR ( color -- )  COLOR CX SQPX * MX + 1- CY SQPX * MY + 1- SQPX 1+ SQPX 1+ RECT ;
: MOVE-CURSOR ( dx dy -- )
  BLACK CURSOR  CY SIDE * CX + DRAW-SQ
  CY + 0 MAX SIDE 1- MIN TO CY  CX + 0 MAX SIDE 1- MIN TO CX  YELLOW CURSOR ;
: STATUS ( -- )
  BLACK COLOR 0 0 320 MY 3 - FILL-RECT
  WHITE COLOR $CLEAR S" Mines " $+ #MINES #FLAGS - N>$ $+ 16 6 $@ GTEXT
  $CLEAR S" Time " $+ SECS N>$ $+ 250 6 $@ GTEXT
  LIGHT-GRAY COLOR $CLEAR S" Best " $+ S" mines" HIGH@ ?DUP IF N>$ $+ S"  s" $+ ELSE S" -" $+ THEN
  120 6 $@ GTEXT ;

: LAY-MINES ( sq -- )   \ the mines, none on or next to the first square opened
  SIDE /MOD {: fx fy :}
  #MINES BEGIN ?DUP WHILE
    SQUARES RND DUP SIDE /MOD fy - ABS 1 > SWAP fx - ABS 1 > OR
    OVER MINE + C@ 0= AND IF 1 SWAP MINE + C! 1- ELSE DROP THEN
  REPEAT ;
: QUEUE ( sq -- )   \ open a square later, if it is hidden
  DUP SEEN + C@ IF DROP EXIT THEN
  1 OVER SEEN + C!  #OPEN 1+ TO #OPEN  DUP DRAW-SQ
  DUP NEAR IF DROP EXIT THEN
  TODO #TODO CELLS + !  #TODO 1+ TO #TODO ;
: OPEN-SQ ( sq -- )   \ open a square and, from a 0, everything round it
  DUP SEEN + C@ IF DROP EXIT THEN
  DUP MINE + C@ IF TO BOOM EXIT THEN
  QUEUE
  BEGIN #TODO WHILE
    #TODO 1- DUP TO #TODO CELLS TODO + @  ['] QUEUE AROUND
  REPEAT ;
: OPEN-AROUND ( sq -- )   \ on a number with its mines flagged, open the rest round it
  DUP NEAR OVER FLAGS-NEAR <> IF DROP EXIT THEN
  ['] OPEN-SQ AROUND ;
: CHOOSE ( -- )
  CY SIDE * CX +
  STARTED 0= IF DUP LAY-MINES TRUE TO STARTED TICKS TO T0 THEN
  DUP SEEN + C@ CASE
    0 OF OPEN-SQ ENDOF
    1 OF OPEN-AROUND ENDOF
    NIP
  ENDCASE YELLOW CURSOR ;
: FLAG ( -- )
  CY SIDE * CX +  DUP SEEN + C@ CASE
    0 OF 2 OVER SEEN + C! #FLAGS 1+ TO #FLAGS ENDOF
    2 OF 0 OVER SEEN + C! #FLAGS 1- TO #FLAGS ENDOF
  ENDCASE DRAW-SQ YELLOW CURSOR STATUS ;
: SHOW-MINES ( -- )
  SQUARES 0 DO I MINE + C@ IF 1 I SEEN + C! I DRAW-SQ THEN LOOP ;

\ One game: the time to clear the field, 0 if lost, -1 if stopped
: ONE-GAME ( -- n )
  MINE SQUARES ERASE  SEEN SQUARES ERASE  0 TO #OPEN 0 TO #FLAGS  FALSE TO STARTED
  -1 TO BOOM  0 TO SECS  SIDE 2/ TO CX SIDE 2/ TO CY  0 TO #TODO
  BLACK FILL-SCREEN  SQUARES 0 DO I DRAW-SQ LOOP  YELLOW CURSOR STATUS
  BEGIN
    INKEY >UPPER CASE
      K-ESC OF -1 EXIT ENDOF
      K-LEFT OF -1 0 MOVE-CURSOR ENDOF   K-RIGHT OF 1 0 MOVE-CURSOR ENDOF
      K-UP OF 0 -1 MOVE-CURSOR ENDOF     K-DOWN OF 0 1 MOVE-CURSOR ENDOF
      BL OF CHOOSE ENDOF  K-ENTER OF CHOOSE ENDOF  [CHAR] F OF FLAG ENDOF
      0 OF 10 MS ENDOF
    ENDCASE
    STARTED IF TICKS T0 - 1000 / DUP SECS <> IF TO SECS STATUS ELSE DROP THEN THEN
    BOOM 0< 0=  #OPEN SQUARES #MINES - = OR
  UNTIL
  BOOM 0< 0= IF SHOW-MINES 0 ELSE SECS 1 MAX THEN ;
: AFTER ( n -- flag )   \ the end of a game; true to play again
  1000 MS  PANEL
  DUP IF
    YELLOW COLOR 10 S" Cleared!" CENTRE
    $CLEAR S" in " $+ DUP N>$ $+ S"  seconds" $+ WHITE COLOR 12 $@ CENTRE
    S" mines" LOW! IF YELLOW COLOR 14 S" A new best time!" CENTRE
    ELSE $CLEAR S" Best " $+ S" mines" HIGH@ N>$ $+ S"  seconds" $+ LIGHT-GRAY COLOR 14 $@ CENTRE THEN
  ELSE DROP RED COLOR 11 S" Boom!" CENTRE THEN
  LIGHT-GRAY COLOR 16 S" Enter: again   Esc: back" CENTRE  BLACK TEXT-BG !
  WAIT-ENTER-ESC ;
: MINES ( -- )
  APP-SCREEN  BEGIN ONE-GAME DUP 0< IF DROP FALSE ELSE AFTER THEN 0= UNTIL  END-APP-SCREEN ;
