\ chess.fs -- chess against the PicoCalc: all the rules (castling, en
\ passant, promotion), a search that looks a few moves ahead, and five
\ levels.
\ Arrows move the cursor; Enter picks a piece up (its moves are marked)
\ and puts it down. U takes back a move, F turns the board round, L sets
\ the level, S swaps sides, H suggests a move, N starts again, Esc stops.
\ A CalcForth game: GAMES, or  INCLUDE apps/games/chess.fs  then  CHESS

REQUIRE apps/lib/game.fs
DECIMAL

\ ---------------------------------------------------------------- the board
\ 10 x 12 squares, with a border that is off the board: a8 is 21, h8 28,
\ a1 91, h1 98. Pieces 1-6 (pawn, knight, bishop, rook, queen, king), plus
\ 8 for black; 16 is off the board.

1 CONSTANT PAWN  2 CONSTANT KNIGHT  3 CONSTANT BISHOP  4 CONSTANT ROOK
5 CONSTANT QUEEN  6 CONSTANT KING   8 CONSTANT BLACK-BIT  16 CONSTANT OFF
CREATE BOARD 120 ALLOT
0 VALUE SIDE        \ 0 white to move, 8 black
0 VALUE CASTLING    \ 1 white short, 2 white long, 4 black short, 8 black long
0 VALUE EP          \ the square a pawn passed over, or 0
0 VALUE HALF        \ moves since a capture or a pawn moved
0 VALUE PLY         \ half-moves from the start
CREATE KSQ 2 CELLS ALLOT   \ where the kings are
: SQ@ ( sq -- piece )  BOARD + C@ ;
: SQ! ( piece sq -- )  BOARD + C! ;
: TYPE-OF ( piece -- 1-6 )  7 AND ;
: COLOR-OF ( piece -- 0|8 )  BLACK-BIT AND ;
: KING@ ( color -- sq )  BLACK-BIT / CELLS KSQ + @ ;
: KING! ( sq color -- )  BLACK-BIT / CELLS KSQ + ! ;
: ENEMY? ( piece -- flag )   \ a piece of the side not to move
  DUP 1 OFF WITHIN SWAP COLOR-OF SIDE <> AND ;
: OWN? ( piece -- flag )  DUP 1 OFF WITHIN SWAP COLOR-OF SIDE = AND ;
: SQ ( file rank -- sq )  8 SWAP - 10 * 21 + + ;   \ file 0-7 is a-h, rank 1-8
: FILE-OF ( sq -- 0-7 )  10 MOD 1- ;
: RANK-OF ( sq -- 1-8 )  10 / 10 SWAP - ;

CREATE START-ROW  ROOK C, KNIGHT C, BISHOP C, QUEEN C, KING C, BISHOP C, KNIGHT C, ROOK C,
: NEW-BOARD ( -- )
  BOARD 120 OFF FILL
  8 0 DO
    I START-ROW + C@ BLACK-BIT OR I 8 SQ SQ!  PAWN BLACK-BIT OR I 7 SQ SQ!
    7 3 DO 0 J I SQ SQ! LOOP
    PAWN I 2 SQ SQ!  I START-ROW + C@ I 1 SQ SQ!
  LOOP
  0 TO SIDE  15 TO CASTLING  0 TO EP  0 TO HALF  0 TO PLY
  4 1 SQ 0 KING!  4 8 SQ BLACK-BIT KING! ;

\ ---------------------------------------------------------------- moves
\ A move: from (bits 0-6), to (7-13), the piece a pawn becomes (14-16) and
\ flags (17-19): 1 takes en passant, 2 castles, 4 a pawn's double step

: FROM ( m -- sq )  127 AND ;
: TO-SQ ( m -- sq )  7 RSHIFT 127 AND ;
: PROMO ( m -- piece )  14 RSHIFT 7 AND ;
: FLAGS ( m -- f )  17 RSHIFT 7 AND ;
: MOVE# ( from to promo flags -- m )  17 LSHIFT SWAP 14 LSHIFT OR SWAP 7 LSHIFT OR OR ;

1024 CONSTANT MAX-MOVES
CREATE MOVES MAX-MOVES CELLS ALLOT   CREATE MSCORE MAX-MOVES CELLS ALLOT
0 VALUE MSP
: ADD ( m -- )  MSP MAX-MOVES < IF MOVES MSP CELLS + !  MSP 1+ TO MSP ELSE DROP THEN ;
: M@ ( i -- m )  CELLS MOVES + @ ;

CREATE KNIGHT-STEPS -21 , -19 , -12 , -8 , 8 , 12 , 19 , 21 ,
CREATE KING-STEPS -11 , -10 , -9 , -1 , 1 , 9 , 10 , 11 ,
CREATE BISHOP-STEPS -11 , -9 , 9 , 11 ,
CREATE ROOK-STEPS -10 , -1 , 1 , 10 ,
: FORWARD ( -- d )  SIDE IF 10 ELSE -10 THEN ;

: ADD-PAWN ( from to flags -- )   \ with the four promotions on the last rank
  {: f t fl :}
  t RANK-OF DUP 1 = SWAP 8 = OR IF
    QUEEN KNIGHT ROOK BISHOP  4 0 DO f t ROT fl MOVE# ADD LOOP
  ELSE f t 0 fl MOVE# ADD THEN ;
: GEN-PAWN ( sq -- )
  {: sq | ahead :}
  sq FORWARD + TO ahead
  ahead SQ@ 0= IF
    sq ahead 0 ADD-PAWN
    sq RANK-OF SIDE IF 7 ELSE 2 THEN = IF
      ahead FORWARD + SQ@ 0= IF sq ahead FORWARD + 0 4 MOVE# ADD THEN THEN
  THEN
  ahead 1- SQ@ ENEMY? IF sq ahead 1- 0 ADD-PAWN THEN
  ahead 1+ SQ@ ENEMY? IF sq ahead 1+ 0 ADD-PAWN THEN
  EP IF ahead 1- EP = IF sq EP 0 1 MOVE# ADD THEN  ahead 1+ EP = IF sq EP 0 1 MOVE# ADD THEN THEN ;
: GEN-STEPS ( sq table n -- )   \ knights and kings
  {: sq t n :}
  n 0 DO sq t I CELLS + @ + DUP SQ@ DUP 0= SWAP ENEMY? OR IF sq SWAP 0 0 MOVE# ADD ELSE DROP THEN LOOP ;
: GEN-SLIDES ( sq table n -- )   \ bishops, rooks and queens
  {: sq t n | d dst :}
  n 0 DO
    t I CELLS + @ TO d  sq d + TO dst
    BEGIN dst SQ@ 0= WHILE sq dst 0 0 MOVE# ADD  dst d + TO dst REPEAT
    dst SQ@ ENEMY? IF sq dst 0 0 MOVE# ADD THEN
  LOOP ;
: ATTACKED? ( sq by -- flag )   \ does side by (0 or 8) attack square sq?
  {: sq by | d s :}
  by IF sq 9 - SQ@ PAWN BLACK-BIT OR = sq 11 - SQ@ PAWN BLACK-BIT OR = OR
  ELSE sq 9 + SQ@ PAWN = sq 11 + SQ@ PAWN = OR THEN IF TRUE EXIT THEN
  8 0 DO sq KNIGHT-STEPS I CELLS + @ + SQ@ KNIGHT by OR = IF TRUE UNLOOP EXIT THEN LOOP
  8 0 DO sq KING-STEPS I CELLS + @ + SQ@ KING by OR = IF TRUE UNLOOP EXIT THEN LOOP
  4 0 DO
    BISHOP-STEPS I CELLS + @ TO d  sq d + TO s
    BEGIN s SQ@ 0= WHILE s d + TO s REPEAT
    s SQ@ DUP BISHOP by OR = SWAP QUEEN by OR = OR IF TRUE UNLOOP EXIT THEN
  LOOP
  4 0 DO
    ROOK-STEPS I CELLS + @ TO d  sq d + TO s
    BEGIN s SQ@ 0= WHILE s d + TO s REPEAT
    s SQ@ DUP ROOK by OR = SWAP QUEEN by OR = OR IF TRUE UNLOOP EXIT THEN
  LOOP FALSE ;
: OTHER ( -- color )  SIDE BLACK-BIT XOR ;
: IN-CHECK? ( -- flag )  SIDE KING@ OTHER ATTACKED? ;
: GEN-CASTLE ( -- )
  SIDE IF 25 4 8 ELSE 95 1 2 THEN {: k short long :}
  k SQ@ KING SIDE OR <> IF EXIT THEN
  k OTHER ATTACKED? IF EXIT THEN
  CASTLING short AND IF
    k 1+ SQ@ 0= k 2 + SQ@ 0= AND IF
      k 1+ OTHER ATTACKED? 0= IF k k 2 + 0 2 MOVE# ADD THEN THEN THEN
  CASTLING long AND IF
    k 1- SQ@ 0= k 2 - SQ@ 0= AND k 3 - SQ@ 0= AND IF
      k 1- OTHER ATTACKED? 0= IF k k 2 - 0 2 MOVE# ADD THEN THEN THEN ;
: GENERATE ( -- )   \ every move of the side to move, legal or not, onto the move stack
  99 21 DO I SQ@ DUP OWN? IF
    TYPE-OF CASE
      PAWN OF I GEN-PAWN ENDOF
      KNIGHT OF I KNIGHT-STEPS 8 GEN-STEPS ENDOF
      BISHOP OF I BISHOP-STEPS 4 GEN-SLIDES ENDOF
      ROOK OF I ROOK-STEPS 4 GEN-SLIDES ENDOF
      QUEEN OF I BISHOP-STEPS 4 GEN-SLIDES  I ROOK-STEPS 4 GEN-SLIDES ENDOF
      KING OF I KING-STEPS 8 GEN-STEPS ENDOF
    ENDCASE
  ELSE DROP THEN LOOP
  GEN-CASTLE ;

\ ---------------------------------------------------------------- making and unmaking moves
\ What each move changed is kept by half-move, so that it can be undone

600 CONSTANT MAX-PLY
CREATE H-MOVE MAX-PLY CELLS ALLOT   CREATE H-HALF MAX-PLY CELLS ALLOT
CREATE H-CAPT MAX-PLY ALLOT   CREATE H-CASTLE MAX-PLY ALLOT   CREATE H-EP MAX-PLY ALLOT
CREATE CASTLE-MASK 120 ALLOT       \ the castling a move from or to a square spoils
CASTLE-MASK 120 15 FILL
13 91 CASTLE-MASK + C!  14 98 CASTLE-MASK + C!  12 95 CASTLE-MASK + C!
7 21 CASTLE-MASK + C!   11 28 CASTLE-MASK + C!   3 25 CASTLE-MASK + C!
: MAKE ( m -- )
  {: m | f t p :}
  m FROM TO f  m TO-SQ TO t  f SQ@ TO p
  m PLY CELLS H-MOVE + !  t SQ@ PLY H-CAPT + C!  CASTLING PLY H-CASTLE + C!
  EP PLY H-EP + C!  HALF PLY CELLS H-HALF + !
  p TYPE-OF PAWN = t SQ@ OR IF 0 TO HALF ELSE HALF 1+ TO HALF THEN
  m FLAGS 1 AND IF 0 t FORWARD - SQ! THEN                  \ en passant: the pawn passed
  m PROMO IF m PROMO SIDE OR ELSE p THEN t SQ!  0 f SQ!
  m FLAGS 2 AND IF                                          \ castling: the rook too
    t f > IF f 3 + SQ@ f 1+ SQ!  0 f 3 + SQ! ELSE f 4 - SQ@ f 1- SQ!  0 f 4 - SQ! THEN
  THEN
  p TYPE-OF KING = IF t SIDE KING! THEN
  CASTLING f CASTLE-MASK + C@ AND t CASTLE-MASK + C@ AND TO CASTLING
  m FLAGS 4 AND IF f FORWARD + ELSE 0 THEN TO EP
  OTHER TO SIDE  PLY 1+ TO PLY ;
: UNMAKE ( -- )   \ take back the last move made
  {: | m f t p :}
  PLY 1- TO PLY  OTHER TO SIDE
  PLY CELLS H-MOVE + @ TO m  m FROM TO f  m TO-SQ TO t
  t SQ@ TO p  m PROMO IF PAWN SIDE OR TO p THEN
  p f SQ!  PLY H-CAPT + C@ t SQ!
  m FLAGS 1 AND IF PAWN OTHER OR t FORWARD - SQ! THEN
  m FLAGS 2 AND IF
    t f > IF f 1+ SQ@ f 3 + SQ!  0 f 1+ SQ! ELSE f 1- SQ@ f 4 - SQ!  0 f 1- SQ! THEN
  THEN
  p TYPE-OF KING = IF f SIDE KING! THEN
  PLY H-CASTLE + C@ TO CASTLING  PLY H-EP + C@ TO EP  PLY CELLS H-HALF + @ TO HALF ;
: LEGAL? ( -- flag )   \ after a move: is the king of the side that moved safe?
  OTHER KING@ SIDE ATTACKED? 0= ;
: LEGAL-MOVES ( -- )   \ the legal moves of the side to move, from the bottom of the move stack
  0 TO MSP  GENERATE
  0 MSP 0 ?DO I M@ DUP MAKE LEGAL? UNMAKE IF OVER CELLS MOVES + ! 1+ ELSE DROP THEN LOOP
  TO MSP ;

\ ---------------------------------------------------------------- what a position is worth
\ Material, and tables of where each piece stands well (from white's side,
\ rank 8 first), after Tomasz Michniewski's simplified evaluation

CREATE PIECE-VALUES 0 , 100 , 320 , 330 , 500 , 900 , 0 ,
: SC@ ( addr -- n )  C@ DUP 127 > IF 256 - THEN ;
: ROW, ( n1 ... n8 -- )  8 0 DO 7 I - PICK C, LOOP 8 0 DO DROP LOOP ;
CREATE PST-PAWN
  0 0 0 0 0 0 0 0 ROW,   50 50 50 50 50 50 50 50 ROW,   10 10 20 30 30 20 10 10 ROW,
  5 5 10 25 25 10 5 5 ROW,   0 0 0 20 20 0 0 0 ROW,   5 -5 -10 0 0 -10 -5 5 ROW,
  5 10 10 -20 -20 10 10 5 ROW,   0 0 0 0 0 0 0 0 ROW,
CREATE PST-KNIGHT
  -50 -40 -30 -30 -30 -30 -40 -50 ROW,  -40 -20 0 0 0 0 -20 -40 ROW,
  -30 0 10 15 15 10 0 -30 ROW,  -30 5 15 20 20 15 5 -30 ROW,  -30 0 15 20 20 15 0 -30 ROW,
  -30 5 10 15 15 10 5 -30 ROW,  -40 -20 0 5 5 0 -20 -40 ROW,  -50 -40 -30 -30 -30 -30 -40 -50 ROW,
CREATE PST-BISHOP
  -20 -10 -10 -10 -10 -10 -10 -20 ROW,  -10 0 0 0 0 0 0 -10 ROW,  -10 0 5 10 10 5 0 -10 ROW,
  -10 5 5 10 10 5 5 -10 ROW,  -10 0 10 10 10 10 0 -10 ROW,  -10 10 10 10 10 10 10 -10 ROW,
  -10 5 0 0 0 0 5 -10 ROW,  -20 -10 -10 -10 -10 -10 -10 -20 ROW,
CREATE PST-ROOK
  0 0 0 0 0 0 0 0 ROW,  5 10 10 10 10 10 10 5 ROW,  -5 0 0 0 0 0 0 -5 ROW,  -5 0 0 0 0 0 0 -5 ROW,
  -5 0 0 0 0 0 0 -5 ROW,  -5 0 0 0 0 0 0 -5 ROW,  -5 0 0 0 0 0 0 -5 ROW,  0 0 0 5 5 0 0 0 ROW,
CREATE PST-QUEEN
  -20 -10 -10 -5 -5 -10 -10 -20 ROW,  -10 0 0 0 0 0 0 -10 ROW,  -10 0 5 5 5 5 0 -10 ROW,
  -5 0 5 5 5 5 0 -5 ROW,  0 0 5 5 5 5 0 -5 ROW,  -10 5 5 5 5 5 0 -10 ROW,
  -10 0 5 0 0 0 0 -10 ROW,  -20 -10 -10 -5 -5 -10 -10 -20 ROW,
CREATE PST-KING
  -30 -40 -40 -50 -50 -40 -40 -30 ROW,  -30 -40 -40 -50 -50 -40 -40 -30 ROW,
  -30 -40 -40 -50 -50 -40 -40 -30 ROW,  -30 -40 -40 -50 -50 -40 -40 -30 ROW,
  -20 -30 -30 -40 -40 -30 -30 -20 ROW,  -10 -20 -20 -20 -20 -20 -20 -10 ROW,
  20 20 0 0 0 0 20 20 ROW,  20 30 10 0 0 10 30 20 ROW,
CREATE PST-KING-END
  -50 -40 -30 -20 -20 -30 -40 -50 ROW,  -30 -20 -10 0 0 -10 -20 -30 ROW,
  -30 -10 20 30 30 20 -10 -30 ROW,  -30 -10 30 40 40 30 -10 -30 ROW,
  -30 -10 30 40 40 30 -10 -30 ROW,  -30 -10 20 30 30 20 -10 -30 ROW,
  -30 -30 0 0 0 0 -30 -30 ROW,  -50 -30 -30 -30 -30 -30 -30 -50 ROW,
CREATE PSTS 0 , PST-PAWN , PST-KNIGHT , PST-BISHOP , PST-ROOK , PST-QUEEN , PST-KING , PST-KING-END ,
0 VALUE ENDGAME
: PST-INDEX ( sq color -- idx )
  SWAP DUP 10 / 2 - SWAP 10 MOD 1-  ROT IF SWAP 7 SWAP - SWAP THEN  SWAP 8 * + ;
: PIECE-SCORE ( piece sq -- n )   \ for white, less for black
  OVER COLOR-OF PST-INDEX
  OVER TYPE-OF DUP KING = ENDGAME AND IF DROP 7 THEN
  CELLS PSTS + @ + SC@
  OVER TYPE-OF CELLS PIECE-VALUES + @ +
  SWAP COLOR-OF IF NEGATE THEN ;
: EVAL ( -- score )   \ from the point of view of the side to move
  0 99 21 DO I SQ@ DUP 1 OFF WITHIN IF I PIECE-SCORE + ELSE DROP THEN LOOP
  SIDE IF NEGATE THEN ;
: ENDGAME? ( -- flag )   \ few pieces but pawns left: the king comes out
  0 99 21 DO I SQ@ DUP 1 OFF WITHIN IF TYPE-OF DUP PAWN <> OVER KING <> AND IF
    CELLS PIECE-VALUES + @ + ELSE DROP THEN ELSE DROP THEN LOOP
  2000 < ;

\ ---------------------------------------------------------------- the search
\ Alpha-beta, deeper each time round while time allows, then only captures
\ until the position is quiet. Captures are tried first: the most valuable
\ piece taken, by the least valuable piece.

30000 CONSTANT MATE
0 VALUE NODES   0 VALUE DEADLINE   0 VALUE ROOT-PLY   0 VALUE BEST   0 VALUE ROOT-BEST
2 VALUE LEVEL
: TIME-UP? ( -- )
  NODES 1+ DUP TO NODES 255 AND 0= IF TICKS DEADLINE - 0> IF -1001 THROW THEN THEN ;
: MOVE-SCORE ( m -- n )   \ the order to try moves in: higher first
  DUP TO-SQ SQ@ TYPE-OF ?DUP IF
    CELLS PIECE-VALUES + @ 10 *  SWAP FROM SQ@ TYPE-OF CELLS PIECE-VALUES + @ - 10000 + EXIT
  THEN
  DUP FLAGS 1 AND IF DROP 10900 EXIT THEN
  PROMO IF 9000 ELSE 0 THEN ;
: SCORE-MOVES ( base top -- )  SWAP ?DO I M@ MOVE-SCORE I CELLS MSCORE + ! LOOP ;
: PICK-BEST ( ix top -- )   \ the best of the moves from ix up to top into place ix
  OVER {: ix top best :}
  top ix 1+ ?DO I CELLS MSCORE + @ best CELLS MSCORE + @ > IF I TO best THEN LOOP
  best ix <> IF
    ix M@ best M@ ix CELLS MOVES + ! best CELLS MOVES + !
    ix CELLS MSCORE + @ best CELLS MSCORE + @ ix CELLS MSCORE + ! best CELLS MSCORE + !
  THEN ;
: QUIESCE ( alpha beta -- score )
  {: alpha beta | base stand score :}
  TIME-UP?
  EVAL TO stand
  stand beta < 0= IF beta EXIT THEN
  stand alpha > IF stand TO alpha THEN
  MSP TO base  GENERATE  base MSP SCORE-MOVES
  MSP base ?DO
    I MSP PICK-BEST
    I CELLS MSCORE + @ 9000 < IF LEAVE THEN          \ only captures and promotions
    I M@ MAKE
    LEGAL? IF
      beta NEGATE alpha NEGATE RECURSE NEGATE TO score  UNMAKE
      score beta < 0= IF base TO MSP beta UNLOOP EXIT THEN
      score alpha > IF score TO alpha THEN
    ELSE UNMAKE THEN
  LOOP
  base TO MSP  alpha ;
: SEARCH ( depth alpha beta -- score )
  {: depth alpha beta | base legal score root :}
  depth 0= IF alpha beta QUIESCE EXIT THEN
  TIME-UP?
  PLY ROOT-PLY = TO root
  root 0= HALF 99 > AND IF 0 EXIT THEN
  MSP TO base  GENERATE  base MSP SCORE-MOVES
  root IF MSP base ?DO
    16 RND I CELLS MSCORE + +!                               \ a little variety
    I M@ ROOT-BEST = IF 1000000 I CELLS MSCORE + ! THEN     \ the best so far first
  LOOP THEN
  0 TO legal
  MSP base ?DO
    I MSP PICK-BEST
    I M@ MAKE
    LEGAL? IF
      legal 1+ TO legal  root legal 1 = AND IF I M@ TO BEST THEN
      depth 1- beta NEGATE alpha NEGATE RECURSE NEGATE TO score  UNMAKE
      score beta < 0= IF base TO MSP beta UNLOOP EXIT THEN
      score alpha > IF score TO alpha  root IF I M@ TO BEST THEN THEN
    ELSE UNMAKE THEN
  LOOP
  base TO MSP
  legal 0= IF IN-CHECK? IF MATE NEGATE PLY ROOT-PLY - + ELSE 0 THEN EXIT THEN
  alpha ;

\ The position, kept in case the time runs out in the middle of a search
CREATE SAVED-BOARD 120 ALLOT   CREATE SAVED 8 CELLS ALLOT
: SAVE-POSITION ( -- )
  BOARD SAVED-BOARD 120 MOVE
  SIDE SAVED !  CASTLING SAVED CELL+ !  EP SAVED 2 CELLS + !  HALF SAVED 3 CELLS + !
  PLY SAVED 4 CELLS + !  KSQ @ SAVED 5 CELLS + !  KSQ CELL+ @ SAVED 6 CELLS + ! ;
: RESTORE-POSITION ( -- )
  SAVED-BOARD BOARD 120 MOVE
  SAVED @ TO SIDE  SAVED CELL+ @ TO CASTLING  SAVED 2 CELLS + @ TO EP  SAVED 3 CELLS + @ TO HALF
  SAVED 4 CELLS + @ TO PLY  SAVED 5 CELLS + @ KSQ !  SAVED 6 CELLS + @ KSQ CELL+ !  0 TO MSP ;
: THINK ( -- move )   \ the best move found in the time the level allows
  ENDGAME? TO ENDGAME
  PLY TO ROOT-PLY  0 TO ROOT-BEST  0 TO NODES  0 TO MSP
  TICKS LEVEL 1500 * + TO DEADLINE
  SAVE-POSITION
  LEVEL 1+ 1 DO
    0 TO BEST
    I MATE 1+ NEGATE MATE 1+ ['] SEARCH CATCH
    IF 2DROP DROP RESTORE-POSITION LEAVE THEN
    BEST ?DUP IF TO ROOT-BEST THEN
    ABS MATE 100 - > IF LEAVE THEN                 \ a mate found: no need to look further
  LOOP
  ROOT-BEST ;

\ ---------------------------------------------------------------- the pieces
\ 16 x 16 pictures, drawn twice the size: # the outline, o the inside

CREATE OUTLINES 6 16 * CELLS ALLOT   CREATE FILLS 6 16 * CELLS ALLOT
0 VALUE ART-ROW
: ART ( "row" -- )   \ the next row of the pictures, pawn to king
  PARSE-NAME 16 MIN {: a u | o f :}
  u 0 ?DO a I + C@ CASE
      [CHAR] # OF 32768 I RSHIFT o OR TO o ENDOF
      [CHAR] o OF 32768 I RSHIFT f OR TO f ENDOF
    ENDCASE LOOP
  o ART-ROW CELLS OUTLINES + !  f ART-ROW CELLS FILLS + !  ART-ROW 1+ TO ART-ROW ;
ART ................  ART ................  ART ................  ART ......####......
ART .....#oooo#.....  ART .....#oooo#.....  ART ......#oo#......  ART .....#oooo#.....
ART ......#oo#......  ART ......#oo#......  ART .....#oooo#.....  ART ....#oooooo#....
ART ...#oooooooo#...  ART ...##########...  ART ................  ART ................
ART ................  ART ................  ART .......##.......  ART ......#oo##.....
ART .....#ooooo#....  ART ....#ooooooo#...  ART ...#oo#ooooo#...  ART ..#oooooooooo#..
ART ..#ooo##ooooo#..  ART ...###.#ooooo#..  ART ......#ooooo#...  ART .....#oooooo#...
ART ....#ooooooo#...  ART ...#oooooooo#...  ART ...##########...  ART ................
ART ................  ART .......##.......  ART ......#oo#......  ART .......##.......
ART ......#oo#......  ART .....#oo#o#.....  ART ....#oo#ooo#....  ART ....#o#oooo#....
ART ....#oooooo#....  ART .....#oooo#.....  ART ......#oo#......  ART .....#oooo#.....
ART ....#oooooo#....  ART ...#oooooooo#...  ART ...##########...  ART ................
ART ................  ART ................  ART ..###.####.###..  ART ..#o#.#oo#.#o#..
ART ..#o###oo###o#..  ART ..#oooooooooo#..  ART ...#oooooooo#...  ART ....#oooooo#....
ART ....#oooooo#....  ART ....#oooooo#....  ART ....#oooooo#....  ART ...#oooooooo#...
ART ..#oooooooooo#..  ART ..############..  ART ................  ART ................
ART ................  ART .#....#..#....#.  ART #o#..#o##o#..#o#  ART .#o#.#oooo#.#o#.
ART .#oo#oooooo#oo#.  ART ..#oooooooooo#..  ART ..#oooooooooo#..  ART ...#oooooooo#...
ART ...#oooooooo#...  ART ....#oooooo#....  ART ....#oooooo#....  ART ...#oooooooo#...
ART ..#oooooooooo#..  ART ..############..  ART ................  ART ................
ART .......##.......  ART ......#oo#......  ART .....#oooo#.....  ART ......#oo#......
ART ..####.##.####..  ART .#oooo#oo#oooo#.  ART #oooooooooooooo#  ART #oooooooooooooo#
ART .#oooooooooooo#.  ART ..#oooooooooo#..  ART ...#oooooooo#...  ART ...#oooooooo#...
ART ..#oooooooooo#..  ART ..############..  ART ................  ART ................
: RUNS ( mask x y -- )   \ the 1 bits of a row, two pixels each, as runs
  {: m x y | start :}
  -1 TO start
  17 0 DO
    I 16 < IF 32768 I RSHIFT m AND ELSE 0 THEN
    IF start 0< IF I TO start THEN
    ELSE start 0< 0= IF x start 2* + y I start - 2* 2 FILL-RECT -1 TO start THEN THEN
  LOOP ;
: DRAW-PIECE ( piece x y -- )
  {: p x y | base :}
  p TYPE-OF 1- 16 * TO base
  p COLOR-OF IF 215 215 215 RGB ELSE 0 0 0 RGB THEN COLOR
  16 0 DO base I + CELLS OUTLINES + @ x 1+ y 1+ I 2* + RUNS LOOP
  p COLOR-OF IF 25 25 25 RGB ELSE 255 255 240 RGB THEN COLOR
  16 0 DO base I + CELLS FILLS + @ x 1+ y 1+ I 2* + RUNS LOOP ;

\ ---------------------------------------------------------------- the screen

2 CONSTANT BX   16 CONSTANT BY   34 CONSTANT SQ-SIZE
0 VALUE FLIPPED   0 VALUE CURSOR   0 VALUE PICKED   0 VALUE LAST-MOVE   0 VALUE CHECK-SQ
BLACK-BIT VALUE COMPUTER    \ the side the PicoCalc plays
CREATE TARGETS 120 ALLOT    \ where the piece picked up can go
: SQ-XY ( sq -- x y )   \ the top left of a square on the screen
  DUP FILE-OF SWAP RANK-OF 8 SWAP -
  FLIPPED IF 7 SWAP - SWAP 7 SWAP - SWAP THEN
  SQ-SIZE * BY + SWAP SQ-SIZE * BX + SWAP ;
: DARK? ( sq -- flag )  DUP FILE-OF SWAP RANK-OF + 1 AND ;
: SQUARE-COLOR ( sq -- color )
  DUP PICKED = IF DROP 120 180 80 RGB EXIT THEN
  DUP CHECK-SQ = IF DROP 220 70 50 RGB EXIT THEN
  LAST-MOVE IF DUP LAST-MOVE FROM = OVER LAST-MOVE TO-SQ = OR IF
    DARK? IF 170 162 58 RGB ELSE 205 210 106 RGB THEN EXIT THEN THEN
  DARK? IF 181 136 99 RGB ELSE 240 217 181 RGB THEN ;
: DRAW-SQUARE ( sq -- )
  DUP SQ-XY {: sq x y :}
  sq SQUARE-COLOR COLOR  x y SQ-SIZE SQ-SIZE FILL-RECT
  sq SQ@ ?DUP IF x y DRAW-PIECE THEN
  sq TARGETS + C@ IF 40 120 40 RGB COLOR x 17 + y 17 + 4 FILL-CIRCLE THEN
  sq CURSOR = IF YELLOW COLOR x y SQ-SIZE SQ-SIZE RECT  x 1+ y 1+ SQ-SIZE 2 - SQ-SIZE 2 - RECT THEN ;
: SQ$ ( sq -- )  DUP FILE-OF [CHAR] a + $C+ RANK-OF [CHAR] 0 + $C+ ;
: MOVE$ ( m -- )   \ e2e4, e7e8q
  DUP FROM SQ$ DUP TO-SQ SQ$ PROMO ?DUP IF S" pnbrqk" DROP + 1- C@ $C+ THEN ;
: MOVE-LIST ( -- )   \ the last moves, at the right
  PLY 22 - 0 MAX 1 OR 1 XOR  PLY OVER ?DO               \ from a white move
    I 1 AND IF LIGHT-GRAY COLOR $CLEAR S"   " $+ ELSE WHITE COLOR $CLEAR I 2/ 1+ N>$ $+ [CHAR] . $C+ THEN
    I CELLS H-MOVE + @ MOVE$  277 I 2 PICK - 12 * 16 + $@ GTEXT
  LOOP DROP ;
: TITLE ( -- )
  $CLEAR S" Chess  Level " $+ LEVEL N>$ $+ S"   You play " $+
  COMPUTER IF S" white" ELSE S" black" THEN $+ $@ TITLE-BAR ;
: DRAW-ALL ( -- )
  BLACK FILL-SCREEN BLACK TEXT-BG !  TITLE
  IN-CHECK? IF SIDE KING@ ELSE 0 THEN TO CHECK-SQ
  99 21 DO I SQ@ OFF <> IF I DRAW-SQUARE THEN LOOP
  MOVE-LIST ;

\ ---------------------------------------------------------------- playing

: FEW-PIECES? ( -- flag )   \ no pawn, rook or queen, and one knight or bishop at most
  0 99 21 DO I SQ@ DUP 1 OFF WITHIN IF TYPE-OF CASE
      PAWN OF 10 + ENDOF  ROOK OF 10 + ENDOF  QUEEN OF 10 + ENDOF
      KNIGHT OF 1+ ENDOF  BISHOP OF 1+ ENDOF
    ENDCASE ELSE DROP THEN LOOP
  2 < ;
: GAME-STATE ( -- n )   \ 0 going on, 1 checkmate, 2 stalemate, 3 fifty moves, 4 too few pieces
  LEGAL-MOVES MSP 0= IF IN-CHECK? IF 1 ELSE 2 THEN EXIT THEN
  HALF 99 > IF 3 EXIT THEN
  FEW-PIECES? IF 4 EXIT THEN  0 ;
: PLAY ( m -- )  DUP TO LAST-MOVE MAKE  0 TO PICKED  TARGETS 120 ERASE ;
: PICK-UP ( -- )   \ Enter on one of your pieces: its moves are marked
  CURSOR SQ@ OWN? 0= IF EXIT THEN
  CURSOR TO PICKED  TARGETS 120 ERASE
  LEGAL-MOVES MSP 0 ?DO I M@ FROM PICKED = IF TRUE I M@ TO-SQ TARGETS + C! THEN LOOP ;
: ASK-PROMOTION ( -- piece )
  S" The pawn becomes: Q queen, R rook, B bishop, N knight" NOTE-BAR
  BEGIN GETKEY >UPPER CASE
    [CHAR] Q OF QUEEN EXIT ENDOF  [CHAR] R OF ROOK EXIT ENDOF
    [CHAR] B OF BISHOP EXIT ENDOF  [CHAR] N OF KNIGHT EXIT ENDOF
  ENDCASE AGAIN ;
: FIND-MOVE ( promo -- m | 0 )   \ the legal move from PICKED to CURSOR
  {: p :}
  LEGAL-MOVES
  MSP 0 ?DO I M@ DUP FROM PICKED = OVER TO-SQ CURSOR = AND OVER PROMO p = AND
    IF UNLOOP EXIT THEN DROP LOOP 0 ;
: PUT-DOWN ( -- )   \ Enter with a piece picked up
  CURSOR PICKED = IF 0 TO PICKED TARGETS 120 ERASE EXIT THEN
  CURSOR SQ@ OWN? IF PICK-UP EXIT THEN
  CURSOR TARGETS + C@ 0= IF EXIT THEN
  0 FIND-MOVE ?DUP IF PLAY EXIT THEN                 \ not a pawn reaching the end
  ASK-PROMOTION FIND-MOVE ?DUP IF PLAY THEN ;
: TAKE-BACK ( -- )   \ back to the last time it was your move
  PLY 0= IF EXIT THEN
  UNMAKE  SIDE COMPUTER = PLY 0> AND IF UNMAKE THEN
  PLY IF PLY 1- CELLS H-MOVE + @ ELSE 0 THEN TO LAST-MOVE
  0 TO PICKED  TARGETS 120 ERASE ;
: COMPUTER-MOVE ( -- )  S" Thinking..." NOTE-BAR  THINK ?DUP IF PLAY THEN ;
: HINT ( -- )
  S" Thinking..." NOTE-BAR
  THINK ?DUP IF <$ S" Try " $+ MOVE$ S"  (any key)" $+ $> NOTE-BAR GETKEY DROP THEN ;
: RESULT$ ( n -- )
  CASE
    1 OF SIDE COMPUTER = IF S" Checkmate: you win!" ELSE S" Checkmate: the PicoCalc wins" THEN ENDOF
    2 OF S" Stalemate: a draw" ENDOF
    3 OF S" Fifty moves, no capture: a draw" ENDOF
    S" Too few pieces to mate: a draw" ROT
  ENDCASE  $CLEAR $+ S"   N again, U back" $+ ;
: NEW-GAME ( -- )
  NEW-BOARD  0 TO LAST-MOVE  0 TO PICKED  TARGETS 120 ERASE
  COMPUTER IF 4 2 ELSE 4 7 THEN SQ TO CURSOR ;
: MOVE-CURSOR ( df dr -- )   \ dr: up the screen
  FLIPPED IF NEGATE SWAP NEGATE SWAP THEN
  CURSOR RANK-OF + 1 MAX 8 MIN  SWAP CURSOR FILE-OF + 0 MAX 7 MIN  SWAP SQ TO CURSOR ;
: CHESS-HELP ( -- )
  S" Chess" TEXT-PAGE
  S" Arrows    move the yellow square" PAGE-LINE
  S" Enter     pick up a piece (its moves are marked)," PAGE-LINE
  S"           then put it down; Space does the same" PAGE-LINE
  S" Esc       put it back; with none picked up, stop" PAGE-LINE
  S" U         take back your last move" PAGE-LINE
  S" F         turn the board round" PAGE-LINE
  S" L         the level, 1 to 5: how far ahead the" PAGE-LINE
  S"           PicoCalc looks, and how long it may take" PAGE-LINE
  S" S         swap sides: the PicoCalc plays the side" PAGE-LINE
  S"           to move" PAGE-LINE
  S" H         a hint      N  a new game" PAGE-LINE  S" " PAGE-LINE
  S" Castle by moving the king two squares. A game is" PAGE-LINE
  S" drawn by stalemate, by fifty moves with no capture" PAGE-LINE
  S" or pawn move, or with too few pieces to mate." PAGE-LINE
  WAIT-PAGE ;
: CHESS-KEY ( key -- flag )   \ true to stop
  >UPPER CASE
    K-UP OF 0 1 MOVE-CURSOR ENDOF
    K-DOWN OF 0 -1 MOVE-CURSOR ENDOF
    K-LEFT OF -1 0 MOVE-CURSOR ENDOF
    K-RIGHT OF 1 0 MOVE-CURSOR ENDOF
    K-ENTER OF PICKED IF PUT-DOWN ELSE PICK-UP THEN ENDOF
    BL OF PICKED IF PUT-DOWN ELSE PICK-UP THEN ENDOF
    K-ESC OF PICKED IF 0 TO PICKED TARGETS 120 ERASE ELSE
      S" Stop playing? Y stops" NOTE-BAR GETKEY >UPPER [CHAR] Y = IF TRUE EXIT THEN THEN ENDOF
    [CHAR] U OF TAKE-BACK ENDOF
    [CHAR] F OF FLIPPED 0= TO FLIPPED ENDOF
    [CHAR] L OF LEVEL 5 MOD 1+ TO LEVEL ENDOF
    [CHAR] S OF SIDE TO COMPUTER  0 TO PICKED TARGETS 120 ERASE ENDOF
    [CHAR] H OF HINT ENDOF
    [CHAR] N OF NEW-GAME ENDOF
    [CHAR] ? OF CHESS-HELP ENDOF
    K-F1 OF CHESS-HELP ENDOF
  ENDCASE FALSE ;
: CHESS ( -- )
  APP-SCREEN  NEW-GAME
  BEGIN
    DRAW-ALL
    GAME-STATE ?DUP IF
      RESULT$ $@ NOTE-BAR
      GETKEY >UPPER CASE
        [CHAR] N OF NEW-GAME ENDOF
        [CHAR] U OF TAKE-BACK ENDOF
        K-ESC OF END-APP-SCREEN EXIT ENDOF
      ENDCASE
    ELSE SIDE COMPUTER = IF COMPUTER-MOVE ELSE
      S" Arrows, Enter: move  U back F flip L level S H ?" KEY-BAR
      GETKEY CHESS-KEY IF END-APP-SCREEN EXIT THEN
    THEN THEN
  AGAIN ;
