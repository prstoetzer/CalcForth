\ snake.fs -- the classic game
\ CalcForth example.   INCLUDE snake.fs   then  SNAKE
\ Arrow keys steer, Esc quits.  Eat the red apples; don't hit the walls
\ or your own tail.

DECIMAL
10 CONSTANT CS                   \ cell size in pixels
32 CONSTANT GW   30 CONSTANT GH  \ playfield size in cells
20 CONSTANT Y0                   \ playfield top, below the score line
GW GH * CONSTANT NCELLS

CREATE RING  NCELLS CELLS ALLOT  \ the body, a ring buffer of cell numbers
CREATE GRID  NCELLS ALLOT        \ 1 where the snake is
VARIABLE HEAD   VARIABLE LEN   VARIABLE DIR   VARIABLE NEXT-DIR
VARIABLE APPLE  VARIABLE SCORE  VARIABLE GROW  VARIABLE DELAY

: XY ( cell -- x y )  GW /MOD  CS * Y0 +  SWAP CS * SWAP ;
: BOX ( cell color -- )  COLOR XY CS 1- CS 1- FILL-RECT ;
: BODY@ ( i -- cell )  NCELLS MOD CELLS RING + @ ;
: BODY! ( cell i -- )  NCELLS MOD CELLS RING + ! ;
: OCCUPY ( cell flag -- )  SWAP GRID + C! ;

: .SCORE ( -- )
  YELLOW COLOR
  4 8 S" SCORE" BLACK GTEXT-BG
  40 8 SCORE @ 0 <# # # # #> BLACK GTEXT-BG ;

: PLACE-APPLE ( -- )
  BEGIN NCELLS RND DUP GRID + C@ WHILE DROP REPEAT
  DUP APPLE !  RED BOX ;

: INIT ( -- )
  GRID NCELLS ERASE
  PAGE CURSOR-OFF
  DARK-GRAY COLOR  0 Y0 2 - 320 1 FILL-RECT
  5 LEN !  0 SCORE !  0 GROW !  0 DIR !  0 NEXT-DIR !  110 DELAY !
  LEN @ 0 DO                      \ start mid-field, heading right
    GH 2/ GW * 10 + I +  DUP I BODY!  DUP 1 OCCUPY  GREEN BOX
  LOOP
  LEN @ 1- HEAD !
  PLACE-APPLE .SCORE ;

\ The neighbour of a cell in direction 0=right 1=down 2=left 3=up,
\ and whether it is still on the playfield.
: STEP-XY ( cell dir -- cell' inside? )
  SWAP GW /MOD ROT                 ( x y dir )
  CASE
    0 OF SWAP 1+ SWAP ENDOF
    1 OF 1+ ENDOF
    2 OF SWAP 1- SWAP ENDOF
    3 OF 1- ENDOF
  ENDCASE
  2DUP 0 GH WITHIN  SWAP 0 GW WITHIN AND >R
  GW * +  R> ;

: KEY>DIR ( key -- dir | -1 )
  CASE
    K-RIGHT OF 0 ENDOF   K-DOWN OF 1 ENDOF
    K-LEFT  OF 2 ENDOF   K-UP   OF 3 ENDOF
    -1 SWAP
  ENDCASE ;

\ Read the keyboard without waiting; false means the player quit.
: STEER ( -- continue? )
  INKEY DUP K-ESC = IF DROP FALSE EXIT THEN
  KEY>DIR DUP 0< IF DROP TRUE EXIT THEN
  DUP DIR @ 2 + 3 AND = IF DROP ELSE NEXT-DIR ! THEN   \ no U-turns
  TRUE ;

\ Move one cell; false if the snake crashed.
: ADVANCE ( -- alive? )
  NEXT-DIR @ DIR !
  HEAD @ BODY@ DIR @ STEP-XY 0= IF DROP FALSE EXIT THEN   ( new )
  GROW @ IF  -1 GROW +!  1 LEN +!
  ELSE  HEAD @ LEN @ - 1+ BODY@  DUP 0 OCCUPY  BLACK BOX  THEN
  DUP GRID + C@ IF DROP FALSE EXIT THEN
  1 HEAD +!  DUP HEAD @ BODY!  DUP 1 OCCUPY  DUP GREEN BOX
  APPLE @ = IF
    3 GROW +!  1 SCORE +!  .SCORE  880 20 TONE
    DELAY @ 4 - 40 MAX DELAY !
    PLACE-APPLE
  THEN TRUE ;

: FLUSH-KEYS ( -- )  BEGIN INKEY 0= UNTIL ;

: GAME-OVER ( -- quit? )
  220 250 TONE
  RED COLOR    133 150 S" GAME OVER" WHITE GTEXT-BG
  WHITE COLOR  67 170 S" Enter: again    Esc: quit" BLACK GTEXT-BG
  FLUSH-KEYS  KEY K-ESC = ;

: ROUND ( -- quit? )
  INIT
  BEGIN
    DELAY @ MS
    STEER 0= IF TRUE EXIT THEN
    ADVANCE 0=
  UNTIL GAME-OVER ;

: SNAKE ( -- )
  BEGIN ROUND UNTIL
  CURSOR-ON PAGE ." Final score: " SCORE @ . CR ;

CR .( Snake loaded.  Type SNAKE to play.) CR
