\ spider.fs -- Spider, the patience game with two packs: build runs from
\ king down to ace in one suit in the ten columns; a whole run leaves the
\ table. A card can go on any card one rank higher, but only cards in
\ order in one suit move together. D deals a card onto every column from
\ the stock (none may be empty then).
\ One suit is the easiest, four the hardest: S chooses for the next deal.
\ Arrows choose a column; Space or Enter picks up the cards in order at its
\ foot and puts them down; choosing the same column again moves them to
\ the best place there is. U undoes, N deals again, Esc stops.
\ A CalcForth game: GAMES, or  INCLUDE apps/games/spider.fs  then  SPIDER

REQUIRE apps/lib/cards.fs
DECIMAL

\ Piles: 0-9 the columns, 10 the stock, 11 the kings of the runs taken off
12 CONSTANT #SP-PILES
CREATE SP-PILES #SP-PILES 105 * ALLOT   SP-PILES #SP-PILES 105 USE-PILES
CREATE SP-UNDO 24 116 * ALLOT           SP-UNDO 24 104 USE-UNDO
10 CONSTANT STOCK   11 CONSTANT DONE
2 VALUE SUITS   0 VALUE MOVES   0 VALUE CUR   -1 VALUE HELD   0 VALUE SCORE
: COLUMN? ( n -- flag )  0 10 WITHIN ;

\ ---------------------------------------------------------------- the deal

: SUIT-OF ( set -- suit )   \ the 8 sets of 13: spades, then hearts, then the others
  SUITS CASE 1 OF DROP 0 ENDOF 2 OF 1 AND ENDOF SWAP 3 AND SWAP ENDCASE ;
: DEAL ( -- )
  CLEAR-PILES
  104 0 DO I 13 / SUIT-OF 13 * I 13 MOD + 128 OR STOCK PUSH LOOP
  STOCK SHUFFLE
  54 0 DO STOCK POP I 10 MOD PUSH LOOP
  10 0 DO I TURN-UP LOOP
  0 TO MOVES  500 TO SCORE  FORGET-MOVES  -1 TO HELD  0 TO CUR ;

\ ---------------------------------------------------------------- the rules

: ON? ( lower upper -- flag )  RANK 1+ SWAP RANK = ;     \ one rank lower, any suit
: SAME-ON? ( lower upper -- flag )                        \ ... and the same suit
  2DUP SUIT SWAP SUIT = >R ON? R> AND ;
: RUN ( n -- k )   \ the cards at the foot of a column in order in one suit
  {: n | k :}
  n #CARDS 0= IF 0 EXIT THEN
  n TOP@ DOWN? IF 0 EXIT THEN  1 TO k
  BEGIN n #CARDS k > IF n n #CARDS k - 1- CARD@ DUP DOWN? 0= SWAP n n #CARDS k - CARD@ SAME-ON? AND
    ELSE FALSE THEN
  WHILE k 1+ TO k REPEAT k ;
\ How many of the run at the foot of src can go onto dst (0: none)
: HOW-MANY ( src dst -- k )
  {: src dst :}
  dst #CARDS 0= IF src RUN EXIT THEN
  src RUN 1+ 1 ?DO dst TOP@ src src #CARDS I - CARD@ ON? IF I UNLOOP EXIT THEN LOOP 0 ;
: TAKE-RUNS ( -- )   \ a whole run from king to ace leaves the table
  10 0 DO I RUN 13 = IF
    I I #CARDS 13 - CARD@ DONE PUSH  I #CARDS 13 - I PILE C!  I TURN-UP  SCORE 100 + TO SCORE
  THEN LOOP ;
: MOVE-CARDS ( from to -- flag )
  {: src dst | k :}
  src dst = src COLUMN? 0= OR dst COLUMN? 0= OR IF FALSE EXIT THEN
  src dst HOW-MANY TO k  k 0= IF FALSE EXIT THEN
  SNAPSHOT  src dst src #CARDS k - SHIFT  src TURN-UP
  MOVES 1+ TO MOVES  SCORE 1- TO SCORE  TAKE-RUNS  TRUE ;
\ The best place for the run at the foot of a column: onto the same suit,
\ then onto any suit, then an empty column
: BEST-MOVE ( from -- flag )
  {: from :}
  10 0 DO I from <> I #CARDS AND IF from I HOW-MANY IF
    I TOP@ from TOP@ SUIT SWAP SUIT = IF from I MOVE-CARDS UNLOOP EXIT THEN THEN THEN LOOP
  10 0 DO I from <> I #CARDS AND IF from I HOW-MANY IF from I MOVE-CARDS UNLOOP EXIT THEN THEN LOOP
  from #CARDS from RUN > IF
    10 0 DO I #CARDS 0= IF from I MOVE-CARDS UNLOOP EXIT THEN LOOP THEN
  FALSE ;
: DEAL-ROW ( -- flag )   \ a card from the stock onto each column
  STOCK #CARDS 0= IF FALSE EXIT THEN
  10 0 DO I #CARDS 0= IF FALSE UNLOOP EXIT THEN LOOP
  SNAPSHOT  10 0 DO STOCK POP 127 AND I PUSH LOOP
  MOVES 1+ TO MOVES  TAKE-RUNS  TRUE ;
: WON? ( -- flag )  DONE #CARDS 8 = ;

\ ---------------------------------------------------------------- the table

14 CONSTANT COL-Y
: PILE-X ( n -- x )  32 * 1+ ;
: GAPS ( n -- down up )   \ how far apart a column's cards are, face down and up
  {: n | downs ups :}
  0 TO downs  n #CARDS 0 ?DO n I CARD@ DOWN? IF downs 1+ TO downs THEN LOOP
  n #CARDS downs - 1- 0 MAX TO ups
  296 COL-Y - CH - downs 4 * - ups 1 MAX / 13 MIN 6 MAX  4 SWAP ;
: CARD-Y ( n i -- y )
  {: n ix | down up y :}
  n GAPS TO up TO down  COL-Y TO y
  ix 0 ?DO n I CARD@ DOWN? IF down ELSE up THEN y + TO y LOOP y ;
: TOP-Y@ ( n -- y )  DUP #CARDS 1- 0 MAX CARD-Y ;
: DRAW-PILE ( n -- )
  DUP PILE-X {: n x :}
  n #CARDS 0= IF x COL-Y SPACE-AT EXIT THEN
  n #CARDS 0 DO n I CARD@ x n I CARD-Y CARD-AT LOOP ;
: STATUS ( -- )
  WHITE COLOR
  $CLEAR SUITS N>$ $+ SUITS 1 = IF S"  suit" ELSE S"  suits" THEN $+
  S"   Runs " $+ DONE #CARDS N>$ $+ S" /8  Deals " $+ STOCK #CARDS 10 / N>$ $+
  S"   Score " $+ SCORE N>$ $+  2 1 $@ GTEXT ;
: TABLE ( -- )
  BLACK FILL-SCREEN STATUS  10 0 DO I DRAW-PILE LOOP
  CUR PILE-X CUR TOP-Y@ YELLOW FRAME-AT
  HELD 0< 0= IF
    HELD PILE-X 2 - HELD DUP #CARDS HELD RUN - CARD-Y 2 -
    CW 4 + HELD TOP-Y@ CH + 2 + 2 PICK - CYAN COLOR RECT
  THEN
  S" Arrows, Space: pick/put, D deal, U undo, N new, S, ?" KEY-BAR ;

\ ---------------------------------------------------------------- playing

: CHOOSE ( -- )
  HELD 0< IF CUR RUN IF CUR TO HELD THEN EXIT THEN
  HELD CUR = IF HELD BEST-MOVE DROP ELSE HELD CUR MOVE-CARDS DROP THEN
  -1 TO HELD ;
: WON ( -- flag )   \ true: another deal
  PANEL YELLOW COLOR 10 S" All eight runs!" CENTRE
  WHITE COLOR $CLEAR S" Score " $+ SCORE N>$ $+ S"  in " $+ MOVES N>$ $+ S"  moves" $+ 12 $@ CENTRE
  SCORE S" spider" HIGH! IF YELLOW COLOR 14 S" A new best score!" CENTRE
  ELSE LIGHT-GRAY COLOR $CLEAR S" Best " $+ S" spider" HIGH@ N>$ $+ 14 $@ CENTRE THEN
  LIGHT-GRAY COLOR 16 S" Enter: another deal   Esc: back" CENTRE
  BLACK TEXT-BG !  WAIT-ENTER-ESC ;
: SP-HELP ( -- )
  S" Spider" TEXT-PAGE
  S" Two packs. Build runs from king down to ace in one" PAGE-LINE
  S" suit; a whole run leaves the table. All eight off" PAGE-LINE
  S" wins." PAGE-LINE  S" " PAGE-LINE
  S" A card can go on any card one rank higher (a 7 on" PAGE-LINE
  S" any 8) or into an empty column, but cards move" PAGE-LINE
  S" together only in order in one suit. A turned-down" PAGE-LINE
  S" card turns up when it is uncovered. D deals a card" PAGE-LINE
  S" onto every column; no column may be empty then." PAGE-LINE  S" " PAGE-LINE
  S" Arrows choose a column; Space or Enter picks up the" PAGE-LINE
  S" cards in order at its foot; press it again where" PAGE-LINE
  S" they go, or on the same column for the best place." PAGE-LINE
  S" U undoes, N deals again, S 1, 2 or 4 suits next." PAGE-LINE  S" " PAGE-LINE
  S" Score: 500 to start, 1 off a move, 100 a run." PAGE-LINE
  WAIT-PAGE ;
: NEXT-SUITS ( -- )
  SUITS CASE 1 OF 2 ENDOF 2 OF 4 ENDOF 1 SWAP ENDCASE TO SUITS
  $CLEAR SUITS N>$ $+ S"  suit(s) from the next deal: N deals now" $+ $@ NOTE-BAR  GETKEY DROP ;

: SPIDER ( -- )
  30 TO CW  42 TO CH
  APP-SCREEN  DEAL
  BEGIN
    TABLE
    GETKEY >UPPER CASE
      K-ESC OF END-APP-SCREEN EXIT ENDOF
      K-LEFT OF CUR 9 + 10 MOD TO CUR ENDOF
      K-RIGHT OF CUR 1+ 10 MOD TO CUR ENDOF
      BL OF CHOOSE ENDOF
      K-ENTER OF CHOOSE ENDOF
      [CHAR] D OF -1 TO HELD DEAL-ROW 0= IF
        STOCK #CARDS IF S" Fill every column first" ELSE S" The stock is empty" THEN NOTE-BAR GETKEY DROP
      THEN ENDOF
      [CHAR] U OF UNDO IF MOVES 1+ TO MOVES SCORE 1- TO SCORE THEN -1 TO HELD ENDOF
      [CHAR] N OF DEAL ENDOF
      [CHAR] S OF NEXT-SUITS ENDOF
      [CHAR] ? OF SP-HELP ENDOF
      K-F1 OF SP-HELP ENDOF
    ENDCASE
    WON? IF TABLE 500 MS WON 0= IF END-APP-SCREEN EXIT THEN DEAL THEN
  AGAIN ;
