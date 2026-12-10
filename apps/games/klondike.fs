\ klondike.fs -- Klondike, the patience game: build each suit up from ace
\ to king on the four piles at the top right. In the seven columns, cards
\ go down in alternating colours; only a king can fill an empty column.
\ Turn cards over from the stock at the top left one at a time, as often
\ as you like.
\ Arrows choose a pile; Space or Enter picks a card up (with the cards on
\ it) and puts it down; choosing the same pile again sends it to the suit
\ piles if it can go there. D draws, A moves all it can to the suit piles,
\ U undoes the last move, N deals again, Esc stops.
\ A CalcForth game: GAMES, or  INCLUDE apps/games/klondike.fs  then  KLONDIKE

REQUIRE apps/lib/game.fs
DECIMAL

\ Piles: 0 the stock, 1 the cards turned over from it, 2-5 the suit piles,
\ 6-12 the columns. Each holds a count and up to 52 cards; a card is
\ 0-51 (rank: n mod 13, ace first; suit: n / 13, spades hearts diamonds
\ clubs), plus 128 while it is face down.
13 CONSTANT #PILES   53 CONSTANT /PILE
CREATE PILES #PILES /PILE * ALLOT
CREATE SAVED #PILES /PILE * ALLOT   0 VALUE SAVED-SCORE   0 VALUE CAN-UNDO
0 VALUE SCORE  0 VALUE MOVES  0 VALUE CUR  -1 VALUE HELD
: PILE ( n -- addr )  /PILE * PILES + ;
: #CARDS ( n -- u )  PILE C@ ;
: CARD@ ( n i -- c )  SWAP PILE 1+ + C@ ;          \ card i of pile n, 0 at the bottom
: TOP@ ( n -- c )  DUP #CARDS 1- CARD@ ;
: PUSH ( c n -- )  PILE DUP C@ 1+ 2DUP SWAP C! + C! ;
: POP ( n -- c )  PILE DUP C@ 1- 2DUP SWAP C! + 1+ C@ ;
: RANK ( c -- 0-12 )  127 AND 13 MOD ;
: SUIT ( c -- 0-3 )  127 AND 13 / ;
: RED? ( c -- flag )  SUIT 1 3 WITHIN ;
: DOWN? ( c -- flag )  128 AND 0<> ;
: TABLEAU? ( n -- flag )  6 13 WITHIN ;
: FOUNDATION? ( n -- flag )  2 6 WITHIN ;

: DEAL ( -- )
  PILES #PILES /PILE * ERASE
  52 0 DO I 0 PUSH LOOP
  52 1 DO I 1+ RND 1+ 0 PILE + DUP C@ 0 PILE 1+ I + C@ ROT C! 0 PILE 1+ I + C! LOOP   \ shuffle
  7 0 DO I 1+ 0 DO 0 POP J 6 + PUSH LOOP LOOP
  7 0 DO I 6 + #CARDS 1- 0 ?DO J 6 + PILE 1+ I + DUP C@ 128 OR SWAP C! LOOP LOOP
  0 TO SCORE 0 TO MOVES  FALSE TO CAN-UNDO  -1 TO HELD  6 TO CUR ;
: SNAPSHOT ( -- )  PILES SAVED #PILES /PILE * MOVE  SCORE TO SAVED-SCORE  TRUE TO CAN-UNDO ;
: UNDO ( -- )
  CAN-UNDO 0= IF EXIT THEN  SAVED PILES #PILES /PILE * MOVE  SAVED-SCORE TO SCORE
  FALSE TO CAN-UNDO  MOVES 1+ TO MOVES ;
: +SCORE ( n -- )  SCORE + 0 MAX TO SCORE ;

\ ---------------------------------------------------------------- the rules

: FITS-SUIT? ( c n -- flag )   \ can card c go onto suit pile n?
  DUP #CARDS 0= IF DROP RANK 0= EXIT THEN
  TOP@ 2DUP SUIT SWAP SUIT = >R  RANK 1+ SWAP RANK = R> AND ;
: FITS-COLUMN? ( c n -- flag )   \ can card c (and those on it) go onto column n?
  DUP #CARDS 0= IF DROP RANK 12 = EXIT THEN
  TOP@ DUP DOWN? IF 2DROP FALSE EXIT THEN
  2DUP RED? SWAP RED? <> >R  RANK SWAP RANK 1+ = R> AND ;
: FIRST-UP ( n -- i )   \ the first face-up card of a column
  DUP #CARDS 0 ?DO DUP I CARD@ DOWN? 0= IF DROP I UNLOOP EXIT THEN LOOP #CARDS ;
\ Which card of column src can start a run onto pile dst: its place, or -1
: RUN-FOR ( src dst -- i | -1 )
  {: src dst :}
  dst FOUNDATION? IF src #CARDS DUP IF 1- src TOP@ dst FITS-SUIT? 0= IF DROP -1 THEN ELSE 1- THEN EXIT THEN
  src #CARDS src FIRST-UP ?DO src I CARD@ dst FITS-COLUMN? IF I UNLOOP EXIT THEN LOOP -1 ;
: FLIP-TOPS ( -- )   \ turn the top card of each column face up
  13 6 DO I #CARDS IF I TOP@ DUP DOWN? IF 127 AND I POP DROP I PUSH 5 +SCORE ELSE DROP THEN THEN LOOP ;
: SHIFT ( src dst i -- )   \ move the cards from place i of pile src onto pile dst
  {: src dst at :}
  src #CARDS at ?DO src I CARD@ dst PUSH LOOP
  at src PILE C! ;
: POINTS ( from to -- n )   \ the score for a move (as in the usual computer game)
  FOUNDATION? IF FOUNDATION? IF 0 ELSE 10 THEN EXIT THEN
  DUP 1 = IF DROP 5 EXIT THEN  FOUNDATION? IF -15 ELSE 0 THEN ;
: MOVE-CARDS ( from to -- flag )   \ move what can go; false if nothing can
  2DUP = IF 2DROP FALSE EXIT THEN
  OVER #CARDS 0= IF 2DROP FALSE EXIT THEN
  OVER 0= IF 2DROP FALSE EXIT THEN                        \ not from the stock
  DUP 2 < IF 2DROP FALSE EXIT THEN                         \ not onto the stock or the waste
  OVER TABLEAU? IF 2DUP RUN-FOR ELSE
    OVER TOP@ OVER DUP FOUNDATION? IF FITS-SUIT? ELSE FITS-COLUMN? THEN
    IF OVER #CARDS 1- ELSE -1 THEN
  THEN                                                     ( from to i )
  DUP 0< IF DROP 2DROP FALSE EXIT THEN
  SNAPSHOT  >R 2DUP POINTS +SCORE R> SHIFT  FLIP-TOPS  MOVES 1+ TO MOVES  TRUE ;
: TO-SUIT ( from -- flag )   \ send a pile's top card to a suit pile
  6 2 DO DUP I MOVE-CARDS IF DROP TRUE UNLOOP EXIT THEN LOOP DROP FALSE ;
: DRAW ( -- )   \ turn over the next card of the stock, or turn the waste back over
  SNAPSHOT
  0 #CARDS IF 0 POP 1 PUSH ELSE
    1 #CARDS 0= IF FALSE TO CAN-UNDO EXIT THEN
    BEGIN 1 #CARDS WHILE 1 POP 0 PUSH REPEAT  -100 +SCORE
  THEN  MOVES 1+ TO MOVES ;
: AUTO ( -- )   \ everything that can go to the suit piles
  BEGIN FALSE 13 1 DO I 2 6 WITHIN 0= IF I TO-SUIT OR THEN LOOP 0= UNTIL ;
: WON? ( -- flag )  TRUE 6 2 DO I #CARDS 13 = AND LOOP ;

\ ---------------------------------------------------------------- the table

42 CONSTANT CW   56 CONSTANT CH   24 CONSTANT TOP-Y   88 CONSTANT COL-Y
: PILE-X ( n -- x )   \ the left edge of a pile
  DUP TABLEAU? IF 6 - ELSE DUP FOUNDATION? IF 1+ THEN THEN 45 * 3 + ;
: GAP ( n -- face-down-gap face-up-gap )   \ how far apart a column's cards are
  DUP FIRST-UP DUP 5 *  ROT #CARDS ROT - 1- 1 MAX     ( downs*5 ups-1 )
  312 COL-Y - CH - ROT - SWAP / 14 MIN 4 MAX  5 SWAP ;
: CARD-Y ( n i -- y )   \ where card i of pile n is
  OVER TABLEAU? 0= IF 2DROP TOP-Y EXIT THEN
  OVER FIRST-UP OVER MIN >R  R@ OVER GAP DROP * >R
  SWAP DUP FIRST-UP ROT SWAP - 0 MAX SWAP GAP NIP *  R> + R> DROP COL-Y + ;
CREATE PIP 1 ALLOT
: RANK$ ( c -- c-addr u )  RANK 2* S" A 2 3 4 5 6 7 8 9 10J Q K " DROP + 2 -TRAILING ;
: SUIT-CHAR ( c -- char )  SUIT CASE 0 OF 156 ENDOF 1 OF 153 ENDOF 2 OF 154 ENDOF >R 155 R> ENDCASE ;
: FACE ( c x y -- )   \ a card face up
  {: c x y :}
  WHITE COLOR x y CW CH FILL-RECT  GRAY COLOR x y CW CH RECT
  c RED? IF RED ELSE BLACK THEN COLOR
  x 3 + y 2 + c RANK$ GTEXT  c SUIT-CHAR PIP C!  x c RANK 9 = IF 16 ELSE 10 THEN + y 2 + PIP 1 GTEXT
  x CW 2/ + 3 - y CH 2/ + PIP 1 GTEXT ;
: BACK ( x y -- )
  2DUP NAVY COLOR CW CH FILL-RECT  2DUP WHITE COLOR CW CH RECT
  BLUE COLOR SWAP 3 + SWAP 3 + CW 6 - CH 6 - FILL-RECT ;
: SPACE-AT ( x y -- )   \ an empty place
  DARK-GREEN COLOR CW CH RECT ;
: DRAW-PILE ( n -- )
  DUP PILE-X {: n x :}
  n TABLEAU? IF DARK-GREEN ELSE BLACK THEN DROP
  BLACK COLOR x n TABLEAU? IF COL-Y 320 COL-Y - ELSE TOP-Y CH 1+ THEN CW 1+ SWAP FILL-RECT
  n #CARDS 0= IF x n TABLEAU? IF COL-Y ELSE TOP-Y THEN SPACE-AT EXIT THEN
  n 0= IF x TOP-Y BACK EXIT THEN
  n TABLEAU? IF
    n #CARDS 0 DO n I CARD@ DUP DOWN? IF DROP x n I CARD-Y BACK ELSE x n I CARD-Y FACE THEN LOOP
  ELSE n TOP@ x TOP-Y FACE THEN ;
: OUTLINE ( n color -- )   \ around a pile's top card
  COLOR DUP PILE-X 1- SWAP DUP #CARDS 1- 0 MAX CARD-Y 1- CW 2 + CH 2 + RECT ;
: STATUS ( -- )
  BLACK COLOR 0 0 320 TOP-Y 2 - FILL-RECT
  WHITE COLOR $CLEAR S" Score " $+ SCORE N>$ $+ S"   Moves " $+ MOVES N>$ $+ 4 6 $@ GTEXT
  LIGHT-GRAY COLOR $CLEAR S" Best " $+ S" klondike" HIGH@ N>$ $+ 236 6 $@ GTEXT ;
: TABLE ( -- )
  BLACK FILL-SCREEN STATUS  #PILES 0 DO I DRAW-PILE LOOP
  CUR YELLOW OUTLINE
  HELD 0< 0= IF CYAN COLOR HELD PILE-X 3 - HELD DUP #CARDS 1- 0 MAX CARD-Y 3 - CW 6 + CH 6 + 2DUP 2>R RECT
    2R> 2>R HELD PILE-X 2 - HELD DUP #CARDS 1- 0 MAX CARD-Y 2 - 2R> 2 - SWAP 2 - SWAP RECT THEN
  S" Arrows, Space: pick/put, D draw, A auto, U undo, Esc" KEY-BAR ;

\ ---------------------------------------------------------------- playing

\ The piles in the order the cursor visits them: the top row, then the columns
: NEXT-PILE ( n dir -- n' )
  OVER TABLEAU? IF + DUP 6 < IF DROP 12 THEN DUP 12 > IF DROP 6 THEN EXIT THEN
  + DUP 0< IF DROP 5 THEN DUP 5 > IF DROP 0 THEN ;
: OTHER-ROW ( n -- n' )
  DUP TABLEAU? IF 6 - DUP 2 = IF DROP 1 ELSE DUP 2 > IF 1- THEN THEN
  ELSE DUP 2 < IF 6 + ELSE 1+ 6 + THEN 12 MIN THEN ;
: CHOOSE ( -- )   \ Space or Enter on the pile under the cursor
  CUR 0= IF DRAW -1 TO HELD EXIT THEN
  HELD 0< IF
    CUR #CARDS IF CUR TO HELD THEN EXIT
  THEN
  HELD CUR = IF HELD TO-SUIT DROP ELSE HELD CUR MOVE-CARDS DROP THEN
  -1 TO HELD ;
: KLONDIKE-HELP ( -- )
  S" Klondike" TEXT-PAGE
  S" Build each suit, ace to king, on the four piles at" PAGE-LINE
  S" the top right. In the columns, put cards on others" PAGE-LINE
  S" one higher of the other colour (a red 9 on a black" PAGE-LINE
  S" 10); a king, or a run that starts with one, can" PAGE-LINE
  S" fill an empty column. Turned-down cards turn up when" PAGE-LINE
  S" they are uncovered." PAGE-LINE  S" " PAGE-LINE
  S" Arrows choose a pile (Up and Down change rows)." PAGE-LINE
  S" Space or Enter picks up its card, and the cards on" PAGE-LINE
  S" it; choose where it goes and press it again. On the" PAGE-LINE
  S" same pile it goes to a suit pile if it can. The" PAGE-LINE
  S" stock (top left) turns over a card; D does too." PAGE-LINE  S" " PAGE-LINE
  S" A sends all it can to the suit piles; U undoes the" PAGE-LINE
  S" last move; N deals a new game; Esc stops." PAGE-LINE  S" " PAGE-LINE
  S" Score: 10 to a suit pile, 5 from the stock to a" PAGE-LINE
  S" column or for turning a card up, -15 back from a" PAGE-LINE
  S" suit pile, -100 for going through the stock again." PAGE-LINE
  WAIT-PAGE ;
\ One game: true to play again
: ONE-GAME ( -- flag )
  DEAL TABLE
  BEGIN
    GETKEY >UPPER CASE
      K-ESC OF FALSE EXIT ENDOF
      K-LEFT OF CUR -1 NEXT-PILE TO CUR ENDOF
      K-RIGHT OF CUR 1 NEXT-PILE TO CUR ENDOF
      K-UP OF CUR OTHER-ROW CUR TABLEAU? IF TO CUR ELSE DROP THEN ENDOF
      K-DOWN OF CUR TABLEAU? 0= IF CUR OTHER-ROW TO CUR THEN ENDOF
      BL OF CHOOSE ENDOF
      K-ENTER OF CHOOSE ENDOF
      [CHAR] D OF DRAW -1 TO HELD ENDOF
      [CHAR] A OF AUTO -1 TO HELD ENDOF
      [CHAR] U OF UNDO -1 TO HELD ENDOF
      [CHAR] N OF DEAL ENDOF
      [CHAR] ? OF KLONDIKE-HELP ENDOF
      K-F1 OF KLONDIKE-HELP ENDOF
    ENDCASE
    TABLE
  WON? UNTIL
  1000 MS  SCORE S" klondike" GAME-OVER ;
: KLONDIKE ( -- )  APP-SCREEN  BEGIN ONE-GAME 0= UNTIL  END-APP-SCREEN ;
