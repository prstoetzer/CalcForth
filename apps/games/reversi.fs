\ reversi.fs -- Reversi against the PicoCalc: place a disc so that it
\ traps a line of the other side's discs between it and one of yours, and
\ they all turn over. You are black and go first; the dots show where you
\ can play. Whoever has more discs when neither can move wins.
\ Arrows move, Space or Enter places a disc, Esc stops.
\ A CalcForth game: GAMES, or  INCLUDE apps/games/reversi.fs  then  REVERSI

REQUIRE apps/lib/game.fs
DECIMAL

1 CONSTANT YOU   2 CONSTANT CALC
36 CONSTANT SQPX   16 CONSTANT BX0   28 CONSTANT BY0
CREATE BOARDS 64 3 * ALLOT       \ board 0 is the game; 1 and 2 are for looking ahead
: BD ( n -- addr )  64 * BOARDS + ;
0 BD VALUE B                       \ the board being worked on
: AT@ ( sq -- side )  B + C@ ;
: OTHER ( side -- side' )  3 SWAP - ;

\ Squares' values to the PicoCalc: corners are good, the squares next to them bad
CREATE WEIGHTS
  100 , -20 ,  10 ,   5 ,   5 ,  10 , -20 , 100 ,
  -20 , -50 ,  -2 ,  -2 ,  -2 ,  -2 , -50 , -20 ,
   10 ,  -2 ,  -1 ,  -1 ,  -1 ,  -1 ,  -2 ,  10 ,
    5 ,  -2 ,  -1 ,  -1 ,  -1 ,  -1 ,  -2 ,   5 ,
    5 ,  -2 ,  -1 ,  -1 ,  -1 ,  -1 ,  -2 ,   5 ,
   10 ,  -2 ,  -1 ,  -1 ,  -1 ,  -1 ,  -2 ,  10 ,
  -20 , -50 ,  -2 ,  -2 ,  -2 ,  -2 , -50 , -20 ,
  100 , -20 ,  10 ,   5 ,   5 ,  10 , -20 , 100 ,
CREATE DIRS  -1 , -1 ,  0 , -1 ,  1 , -1 ,  -1 , 0 ,  1 , 0 ,  -1 , 1 ,  0 , 1 ,  1 , 1 ,
: DIR ( i -- dx dy )  2* CELLS DIRS + DUP @ SWAP CELL+ @ ;

\ How many discs a move at sq would turn in direction d
: RUN ( sq side d -- n )
  DIR {: sq side dx dy | x y n :}
  sq 8 MOD TO x  sq 8 / TO y
  BEGIN
    x dx + TO x  y dy + TO y
    x 0 8 WITHIN y 0 8 WITHIN AND 0= IF 0 EXIT THEN
    y 8 * x + AT@
    DUP 0= IF DROP 0 EXIT THEN
    side = IF n EXIT THEN
    n 1+ TO n
  AGAIN ;
: FLIPS ( sq side -- n )   \ all the discs a move would turn; 0 if it cannot be played
  {: sq side | t :}  sq AT@ IF 0 EXIT THEN
  8 0 DO sq side I RUN t + TO t LOOP t ;
: LEGAL? ( sq side -- flag )  FLIPS 0> ;
: CAN-MOVE? ( side -- flag )  64 0 DO I OVER LEGAL? IF DROP TRUE UNLOOP EXIT THEN LOOP DROP FALSE ;
: PLAY-MOVE ( sq side -- )   \ place a disc on board B and turn the discs it traps
  {: sq side | dx dy :}
  8 0 DO
    sq side I RUN ?DUP IF
      I DIR TO dy TO dx
      sq 8 MOD sq 8 / ROT 0 DO SWAP dx + SWAP dy + 2DUP 8 * + B + side SWAP C! LOOP 2DROP
    THEN
  LOOP
  side sq B + C! ;
: COUNT-SIDE ( side -- n )  0 64 0 DO OVER I AT@ = - LOOP NIP ;

\ The PicoCalc's choice: the move whose worst outcome after your best reply,
\ by the squares' values, is best for it
: EVAL ( -- n )
  0 64 0 DO I AT@ ?DUP IF CALC = IF I CELLS WEIGHTS + @ + ELSE I CELLS WEIGHTS + @ - THEN THEN LOOP ;
: REPLY ( -- n )   \ board 1 after your best reply
  1 BD TO B  YOU CAN-MOVE? 0= IF EVAL EXIT THEN
  100000
  64 0 DO
    1 BD TO B  I YOU LEGAL? IF
      1 BD 2 BD 64 MOVE  2 BD TO B  I YOU PLAY-MOVE  EVAL MIN
    THEN
  LOOP ;
0 VALUE BEST   0 VALUE BEST-SCORE
: CHOOSE ( -- sq )
  -1 TO BEST  -1000000 TO BEST-SCORE
  64 0 DO
    0 BD TO B  I CALC LEGAL? IF
      0 BD 1 BD 64 MOVE  1 BD TO B  I CALC PLAY-MOVE
      REPLY 4 RND +  DUP BEST-SCORE > IF TO BEST-SCORE I TO BEST ELSE DROP THEN
    THEN
  LOOP  0 BD TO B  BEST ;

\ ---------------------------------------------------------------- the screen

0 VALUE CX  0 VALUE CY  -1 VALUE LAST
: SQ-XY ( sq -- x y )  8 /MOD SQPX * BY0 + SWAP SQPX * BX0 + SWAP ;
: DRAW-SQ ( sq -- )
  0 BD TO B  DUP SQ-XY {: sq x y :}
  DARK-GREEN COLOR x y SQPX SQPX FILL-RECT  BLACK COLOR x y SQPX SQPX RECT
  sq AT@ ?DUP IF
    YOU = IF BLACK ELSE WHITE THEN COLOR  x SQPX 2/ + y SQPX 2/ + 14 FILL-CIRCLE
    GRAY COLOR x SQPX 2/ + y SQPX 2/ + 14 CIRCLE
    sq LAST = IF RED COLOR x SQPX 2/ + y SQPX 2/ + 3 FILL-CIRCLE THEN
  ELSE sq YOU LEGAL? IF LIGHT-GRAY COLOR x SQPX 2/ + y SQPX 2/ + 3 FILL-CIRCLE THEN THEN ;
: DRAW-BOARD ( -- )  0 BD TO B  64 0 DO I DRAW-SQ LOOP ;
: CURSOR ( color -- )  COLOR CX SQPX * BX0 + 1+ CY SQPX * BY0 + 1+ SQPX 2 - SQPX 2 - RECT ;
: STATUS ( c-addr u -- )   \ the counts, and a message
  0 BD TO B
  BLACK COLOR 0 0 320 BY0 2 - FILL-RECT
  WHITE COLOR $CLEAR S" You " $+ YOU COUNT-SIDE N>$ $+ S"    PicoCalc " $+ CALC COUNT-SIDE N>$ $+
  4 4 $@ GTEXT  YELLOW COLOR 4 14 2SWAP GTEXT ;
: MOVE-CURSOR ( dx dy -- )
  BLACK CURSOR  CY 8 * CX + DRAW-SQ
  CY + 0 MAX 7 MIN TO CY  CX + 0 MAX 7 MIN TO CX  YELLOW CURSOR ;

: YOUR-TURN ( -- flag )   \ false if you stop
  S" Your move" STATUS  YELLOW CURSOR
  BEGIN
    GETKEY CASE
      K-ESC OF FALSE EXIT ENDOF
      K-LEFT OF -1 0 MOVE-CURSOR ENDOF  K-RIGHT OF 1 0 MOVE-CURSOR ENDOF
      K-UP OF 0 -1 MOVE-CURSOR ENDOF    K-DOWN OF 0 1 MOVE-CURSOR ENDOF
      BL OF 0 BD TO B CY 8 * CX + DUP YOU LEGAL? IF YOU PLAY-MOVE TRUE EXIT THEN DROP ENDOF
      K-ENTER OF 0 BD TO B CY 8 * CX + DUP YOU LEGAL? IF YOU PLAY-MOVE TRUE EXIT THEN DROP ENDOF
    ENDCASE
  AGAIN ;
: CALC-TURN ( -- )
  S" Thinking..." STATUS  CHOOSE DUP TO LAST  CALC PLAY-MOVE ;

\ One game: your discs if you win, else 0; -1 if stopped
: ONE-GAME ( -- n )
  0 BD 64 ERASE  CALC 27 0 BD + C!  YOU 28 0 BD + C!  YOU 35 0 BD + C!  CALC 36 0 BD + C!
  -1 TO LAST  3 TO CX 3 TO CY
  BLACK FILL-SCREEN DRAW-BOARD
  BEGIN
    0 BD TO B  YOU CAN-MOVE? CALC CAN-MOVE? OR
  WHILE
    0 BD TO B  YOU CAN-MOVE? IF YOUR-TURN 0= IF -1 EXIT THEN DRAW-BOARD
    ELSE S" You cannot move: you pass" STATUS 1500 MS THEN
    0 BD TO B  CALC CAN-MOVE? IF CALC-TURN DRAW-BOARD
    ELSE 0 BD TO B YOU CAN-MOVE? IF S" The PicoCalc passes" STATUS 1500 MS THEN THEN
  REPEAT
  0 BD TO B  YOU COUNT-SIDE CALC COUNT-SIDE
  2DUP > IF DROP S" You win!" ELSE 2DUP = IF 2DROP 0 S" A draw" ELSE 2DROP 0 S" The PicoCalc wins" THEN THEN
  STATUS 2000 MS ;
: REVERSI ( -- )
  APP-SCREEN
  BEGIN ONE-GAME DUP 0< IF DROP FALSE ELSE S" reversi" GAME-OVER THEN 0= UNTIL
  END-APP-SCREEN ;
