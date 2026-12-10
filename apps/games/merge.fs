\ merge.fs -- 2048: the arrow keys slide every tile; two tiles with the
\ same number that meet join into one with their sum. A new 2 or 4 comes
\ after each move. Make a 2048 tile, and keep going for a higher score;
\ the game ends when nothing can move. Esc stops.
\ A CalcForth game: GAMES, or  INCLUDE apps/games/merge.fs  then  MERGE

REQUIRE apps/lib/game.fs
DECIMAL

CREATE BOARD 16 ALLOT          \ 0 empty, else n for a tile of 2^n
CREATE LINE 4 ALLOT   CREATE OUT 4 ALLOT
0 VALUE SCORE  0 VALUE MOVED  0 VALUE WON  0 VALUE W  0 VALUE CANJOIN  0 VALUE TV  0 VALUE TS
64 CONSTANT TILE-PX  8 CONSTANT GAP  12 CONSTANT X0  22 CONSTANT Y0

: TILE-COLOR ( n -- color )
  CASE 1 OF 238 228 218 ENDOF 2 OF 237 224 200 ENDOF 3 OF 242 177 121 ENDOF
       4 OF 245 149 99 ENDOF 5 OF 246 124 95 ENDOF 6 OF 246 94 59 ENDOF
       7 OF 237 207 114 ENDOF 8 OF 237 204 97 ENDOF 9 OF 237 200 80 ENDOF
       10 OF 237 197 63 ENDOF 11 OF 237 194 46 ENDOF
       >R 60 58 50 R> ENDCASE RGB ;
: DRAW-TILE ( i -- )
  DUP 4 /MOD TILE-PX GAP + * Y0 + SWAP TILE-PX GAP + * X0 + SWAP     ( i x y )
  ROT BOARD + C@ {: x y n :}
  n IF n TILE-COLOR ELSE 80 72 64 RGB THEN COLOR  x y TILE-PX TILE-PX FILL-RECT
  n 0= IF EXIT THEN
  n 3 < IF 119 110 101 RGB ELSE WHITE THEN COLOR
  1 n LSHIFT TO TV  TV 10000 < IF 3 ELSE 2 THEN TO TS
  TV  x TILE-PX TV TS BIG-WIDTH - 2/ +  y TILE-PX 5 TS * - 2/ +  TS BIG-NUMBER ;
: DRAW-BOARD ( -- )  16 0 DO I DRAW-TILE LOOP ;
: STATUS ( -- )
  BLACK COLOR 0 0 320 Y0 2 - FILL-RECT
  WHITE COLOR $CLEAR S" Score " $+ SCORE N>$ $+ 12 5 $@ GTEXT
  LIGHT-GRAY COLOR $CLEAR S" Best " $+ S" merge" HIGH@ N>$ $+ 200 5 $@ GTEXT ;

: EMPTIES ( -- n )  0 16 0 DO BOARD I + C@ 0= - LOOP ;
: NEW-TILE ( -- )   \ a 2 (or one time in ten a 4) in an empty place
  EMPTIES ?DUP 0= IF EXIT THEN RND
  16 0 DO BOARD I + C@ 0= IF DUP 0= IF DROP 10 RND IF 1 ELSE 2 THEN BOARD I + C! UNLOOP EXIT THEN 1- THEN LOOP
  DROP ;
\ Place j along line i, for a move: 0 left, 1 right, 2 up, 3 down
: IDX ( dir i j -- index )
  ROT CASE 0 OF SWAP 4 * + ENDOF  1 OF 3 SWAP - SWAP 4 * + ENDOF
           2 OF 4 * + ENDOF  3 OF 3 SWAP - 4 * + ENDOF ENDCASE ;
: SLIDE-LINE ( -- )   \ LINE to OUT: the tiles slid to the start, equal ones joined
  OUT 4 ERASE  0 TO W  FALSE TO CANJOIN
  4 0 DO
    LINE I + C@ ?DUP IF
      CANJOIN IF DUP OUT W 1- + C@ = ELSE FALSE THEN
      IF DROP OUT W 1- + DUP C@ 1+ TUCK SWAP C!  1 SWAP LSHIFT SCORE + TO SCORE  FALSE TO CANJOIN
      ELSE OUT W + C!  W 1+ TO W  TRUE TO CANJOIN THEN
    THEN
  LOOP ;
: SLIDE ( dir -- )   \ MOVED tells whether anything moved
  FALSE TO MOVED
  4 0 DO
    4 0 DO DUP J I IDX BOARD + C@ LINE I + C! LOOP
    SLIDE-LINE
    4 0 DO OUT I + C@ OVER J I IDX BOARD + 2DUP C@ <> IF TRUE TO MOVED THEN C! LOOP
  LOOP DROP ;
: STUCK? ( -- flag )   \ no empty place, and no two equal tiles side by side
  EMPTIES IF FALSE EXIT THEN
  4 0 DO 3 0 DO
    J 4 * I + BOARD + DUP C@ SWAP 1+ C@ = IF FALSE UNLOOP UNLOOP EXIT THEN
    I 4 * J + BOARD + DUP C@ SWAP 4 + C@ = IF FALSE UNLOOP UNLOOP EXIT THEN
  LOOP LOOP TRUE ;
: TOP-TILE ( -- n )  0 16 0 DO BOARD I + C@ MAX LOOP ;

: ONE-GAME ( -- flag )   \ true to play again
  BOARD 16 ERASE  0 TO SCORE  FALSE TO WON
  NEW-TILE NEW-TILE  BLACK FILL-SCREEN STATUS DRAW-BOARD
  BEGIN
    GETKEY CASE
      K-ESC OF FALSE EXIT ENDOF
      K-LEFT OF 0 ENDOF  K-RIGHT OF 1 ENDOF  K-UP OF 2 ENDOF  K-DOWN OF 3 ENDOF
      -1 SWAP
    ENDCASE
    DUP 0< IF DROP ELSE
      SLIDE MOVED IF
        NEW-TILE DRAW-BOARD STATUS
        WON 0= TOP-TILE 11 >= AND IF TRUE TO WON  S" 2048! Keep going" MESSAGE
          BLACK FILL-SCREEN STATUS DRAW-BOARD THEN
      THEN
    THEN
  STUCK? UNTIL
  1000 MS  SCORE S" merge" GAME-OVER ;
: MERGE ( -- )  APP-SCREEN  BEGIN ONE-GAME 0= UNTIL  END-APP-SCREEN ;
