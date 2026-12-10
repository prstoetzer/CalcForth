\ freecell.fs -- FreeCell, the patience game: build each suit up from ace
\ to king on the four piles at the top right. In the eight columns, cards
\ go down in alternating colours; the four cells at the top left hold one
\ card each. Every deal can be won (but one or two).
\ The deals are numbered as in the classic Windows game: deal 1 here is its
\ game #1.
\ Arrows choose a pile; Space or Enter picks up a card (with the cards in
\ order on it) and puts it down; choosing the same pile again sends the
\ card home, or to a free cell. U undoes, N deals another, G asks for a
\ deal's number, Esc stops.
\ A CalcForth game: GAMES, or  INCLUDE apps/games/freecell.fs  then  FREECELL

REQUIRE apps/lib/cards.fs
DECIMAL

\ Piles: 0-3 the free cells, 4-7 home (the suit piles), 8-15 the columns
16 CONSTANT #FC-PILES
CREATE FC-PILES #FC-PILES 53 * ALLOT   FC-PILES #FC-PILES 53 USE-PILES
CREATE FC-UNDO 40 68 * ALLOT           FC-UNDO 40 52 USE-UNDO
0 VALUE DEAL#   0 VALUE MOVES   0 VALUE CUR   -1 VALUE HELD
: CELL? ( n -- flag )  0 4 WITHIN ;
: HOME? ( n -- flag )  4 8 WITHIN ;
: COLUMN? ( n -- flag )  8 16 WITHIN ;

\ ---------------------------------------------------------------- the deal
\ The Microsoft deal: a random-number generator from C, and cards numbered
\ by rank then suit (clubs, diamonds, hearts, spades)

VARIABLE MS-SEED
: MS-RAND ( -- n )  MS-SEED @ 214013 * 2531011 + $7FFFFFFF AND DUP MS-SEED ! 16 RSHIFT ;
: >CARD ( ms -- c )  DUP 4 MOD 3 SWAP - 13 * SWAP 4 / + ;
CREATE DECK 52 ALLOT
: DEAL ( n -- )
  DUP TO DEAL#  MS-SEED !
  52 0 DO 51 I - DECK I + C! LOOP
  52 0 DO
    MS-RAND 52 I - MOD 51 SWAP -                      ( j )
    DECK I + C@ OVER DECK + C@ DECK I + C! SWAP DECK + C!
  LOOP
  CLEAR-PILES  52 0 DO DECK I + C@ >CARD I 8 MOD 8 + PUSH LOOP
  0 TO MOVES  FORGET-MOVES  -1 TO HELD  8 TO CUR ;

\ ---------------------------------------------------------------- the rules

: ON? ( lower upper -- flag )   \ can upper go on lower in a column?
  2DUP RED? SWAP RED? <> >R  RANK 1+ SWAP RANK = R> AND ;
: RUN ( n -- k )   \ how many cards at the top of a column are in order
  {: n | k :}
  n #CARDS 0= IF 0 EXIT THEN  1 TO k
  BEGIN n #CARDS k > IF n n #CARDS k - 1- CARD@  n n #CARDS k - CARD@ ON? ELSE FALSE THEN
  WHILE k 1+ TO k REPEAT k ;
: FITS-HOME? ( c n -- flag )
  DUP #CARDS 0= IF DROP RANK 0= EXIT THEN
  TOP@ 2DUP SUIT SWAP SUIT = >R  RANK 1+ SWAP RANK = R> AND ;
: FITS-COLUMN? ( c n -- flag )  DUP #CARDS 0= IF 2DROP TRUE EXIT THEN  TOP@ SWAP ON? ;
: FREE-CELLS ( -- n )  0 4 0 DO I #CARDS 0= - LOOP ;
: EMPTY-COLUMNS ( not -- n )  0 16 8 DO I #CARDS 0= I 3 PICK <> AND - LOOP NIP ;
: ROOM ( dst -- n )   \ how many cards can move at once onto a column
  FREE-CELLS 1+ SWAP EMPTY-COLUMNS 0 ?DO 2* LOOP ;
\ Cards in order from column src onto column dst: how many, or 0
: HOW-MANY ( src dst -- k )
  {: src dst | k :}
  src RUN dst ROOM MIN TO k
  dst #CARDS 0= IF k EXIT THEN
  k 1+ 1 ?DO src src #CARDS I - CARD@ dst FITS-COLUMN? IF I UNLOOP EXIT THEN LOOP 0 ;
: MOVE-CARDS ( from to -- flag )   \ false if nothing can go
  {: src dst | k :}
  src dst = src #CARDS 0= OR src HOME? OR IF FALSE EXIT THEN
  dst CELL? IF dst #CARDS IF FALSE EXIT THEN 1 TO k THEN
  dst HOME? IF src TOP@ dst FITS-HOME? 0= IF FALSE EXIT THEN 1 TO k THEN
  dst COLUMN? IF
    src COLUMN? IF src dst HOW-MANY TO k
    ELSE src TOP@ dst FITS-COLUMN? IF 1 TO k THEN THEN
    k 0= IF FALSE EXIT THEN
  THEN
  SNAPSHOT  src dst src #CARDS k - SHIFT  MOVES 1+ TO MOVES  TRUE ;
: TO-HOME ( from -- flag )
  8 4 DO DUP I MOVE-CARDS IF DROP TRUE UNLOOP EXIT THEN LOOP DROP FALSE ;
: TO-CELL ( from -- flag )
  DUP COLUMN? 0= IF DROP FALSE EXIT THEN
  4 0 DO I #CARDS 0= IF I MOVE-CARDS UNLOOP EXIT THEN LOOP DROP FALSE ;
\ A card can go home without harm once the cards of the other colour one
\ below it are home (an ace or a 2 always can)
: HOME-RANK ( suit -- n )   \ how many of a suit are home
  8 4 DO I #CARDS IF I TOP@ SUIT OVER = IF DROP I #CARDS UNLOOP EXIT THEN THEN LOOP DROP 0 ;
: SAFE? ( c -- flag )
  DUP RANK 2 < IF DROP TRUE EXIT THEN
  DUP RED? IF 0 HOME-RANK 3 HOME-RANK ELSE 1 HOME-RANK 2 HOME-RANK THEN MIN
  SWAP RANK < 0= ;
: HOME-ONE ( n -- flag )   \ pile n's top card home, if it can safely go
  DUP #CARDS 0= IF DROP FALSE EXIT THEN
  DUP TOP@ SAFE? 0= IF DROP FALSE EXIT THEN
  8 4 DO DUP TOP@ I FITS-HOME? IF DUP I 2 PICK #CARDS 1- SHIFT DROP TRUE UNLOOP EXIT THEN LOOP
  DROP FALSE ;
: AUTO-HOME ( -- )   \ again and again, while any card can
  BEGIN FALSE 16 0 DO I HOME? 0= IF I HOME-ONE OR THEN LOOP 0= UNTIL ;
: WON? ( -- flag )  TRUE 8 4 DO I #CARDS 13 = AND LOOP ;

\ ---------------------------------------------------------------- the table

14 CONSTANT TOP-Y   70 CONSTANT COL-Y
: PILE-X ( n -- x )  7 AND 40 * 1+ ;
: GAP ( n -- dy )  #CARDS 1- 1 MAX  296 COL-Y - CH - SWAP / 16 MIN 6 MAX ;
: CARD-Y ( n i -- y )  OVER COLUMN? 0= IF 2DROP TOP-Y EXIT THEN  SWAP GAP * COL-Y + ;
: TOP-Y@ ( n -- y )  DUP #CARDS 1- 0 MAX CARD-Y ;
: DRAW-PILE ( n -- )
  DUP PILE-X {: n x :}
  n #CARDS 0= IF
    x n COLUMN? IF COL-Y ELSE TOP-Y THEN SPACE-AT
    n HOME? IF DARK-GREEN COLOR x CW 2/ + 3 - TOP-Y CH 2/ + 6 - S" A" GTEXT THEN EXIT
  THEN
  n COLUMN? IF n #CARDS 0 DO n I CARD@ x n I CARD-Y CARD-AT LOOP
  ELSE n TOP@ x TOP-Y CARD-AT THEN ;
: STATUS ( -- )
  WHITE COLOR $CLEAR S" Deal " $+ DEAL# N>$ $+ S"    Moves " $+ MOVES N>$ $+ 2 1 $@ GTEXT
  S" freecell" HIGH@ ?DUP IF LIGHT-GRAY COLOR $CLEAR S" Fewest " $+ N>$ $+ 230 1 $@ GTEXT THEN ;
: TABLE ( -- )
  BLACK FILL-SCREEN STATUS  16 0 DO I DRAW-PILE LOOP
  CUR PILE-X CUR TOP-Y@ YELLOW FRAME-AT
  HELD 0< 0= IF HELD PILE-X 2 - HELD TOP-Y@ 2 - CW 4 + CH 4 + CYAN COLOR RECT THEN
  S" Arrows, Space: pick/put, U undo, N new, G deal #, ?" KEY-BAR ;

\ ---------------------------------------------------------------- playing

: MOVE-CUR ( dir -- )  CUR 8 / 8 *  CUR 7 AND ROT + 8 + 8 MOD  + TO CUR ;
: OTHER-ROW ( -- )  CUR 8 XOR TO CUR ;
: CHOOSE ( -- )   \ Space or Enter on the pile under the cursor
  HELD 0< IF CUR #CARDS CUR HOME? 0= AND IF CUR TO HELD THEN EXIT THEN
  HELD CUR = IF HELD TO-HOME 0= IF HELD TO-CELL DROP THEN
  ELSE HELD CUR MOVE-CARDS DROP THEN
  -1 TO HELD  AUTO-HOME ;
: ASK-DEAL ( -- )
  S" Deal number, 1 to 32000:" ASK-LINE 0= IF 2DROP EXIT THEN
  0 0 2SWAP TRIM >NUMBER NIP NIP 0= IF DUP 1 32001 WITHIN IF DEAL EXIT THEN THEN DROP ;
: WON ( -- flag )   \ true: another deal
  PANEL YELLOW COLOR 10 S" Solved!" CENTRE
  WHITE COLOR $CLEAR S" Deal " $+ DEAL# N>$ $+ S"  in " $+ MOVES N>$ $+ S"  moves" $+ 12 $@ CENTRE
  MOVES S" freecell" LOW! IF YELLOW COLOR 14 S" The fewest moves yet!" CENTRE
  ELSE LIGHT-GRAY COLOR $CLEAR S" Fewest " $+ S" freecell" HIGH@ N>$ $+ 14 $@ CENTRE THEN
  LIGHT-GRAY COLOR 16 S" Enter: another deal   Esc: back" CENTRE
  BLACK TEXT-BG !  WAIT-ENTER-ESC ;
: FC-HELP ( -- )
  S" FreeCell" TEXT-PAGE
  S" Build each suit, ace to king, on the four piles at" PAGE-LINE
  S" the top right. In the columns, put a card on one a" PAGE-LINE
  S" rank higher of the other colour (a red 9 on a black" PAGE-LINE
  S" 10); any card can fill an empty column. The four" PAGE-LINE
  S" cells at the top left hold a card each." PAGE-LINE  S" " PAGE-LINE
  S" Several cards in order move together if there is" PAGE-LINE
  S" room for them: one more than the free cells, twice" PAGE-LINE
  S" that for each empty column. Cards nothing else can" PAGE-LINE
  S" need go home by themselves." PAGE-LINE  S" " PAGE-LINE
  S" Arrows choose a pile, Up and Down the row. Space or" PAGE-LINE
  S" Enter picks up a card and the cards in order on it;" PAGE-LINE
  S" press it again where they go. On the same pile, the" PAGE-LINE
  S" card goes home, or else to a free cell." PAGE-LINE  S" " PAGE-LINE
  S" U undoes a move, N deals another game, G plays a" PAGE-LINE
  S" deal by its number (as in Windows), Esc stops." PAGE-LINE
  WAIT-PAGE ;

: FREECELL ( -- )
  38 TO CW  50 TO CH
  APP-SCREEN  32000 RND 1+ DEAL
  BEGIN
    TABLE
    GETKEY >UPPER CASE
      K-ESC OF END-APP-SCREEN EXIT ENDOF
      K-LEFT OF -1 MOVE-CUR ENDOF
      K-RIGHT OF 1 MOVE-CUR ENDOF
      K-UP OF OTHER-ROW ENDOF
      K-DOWN OF OTHER-ROW ENDOF
      BL OF CHOOSE ENDOF
      K-ENTER OF CHOOSE ENDOF
      [CHAR] U OF UNDO IF MOVES 1- 0 MAX TO MOVES THEN -1 TO HELD ENDOF
      [CHAR] N OF 32000 RND 1+ DEAL ENDOF
      [CHAR] G OF ASK-DEAL ENDOF
      [CHAR] ? OF FC-HELP ENDOF
      K-F1 OF FC-HELP ENDOF
    ENDCASE
    WON? IF TABLE 500 MS WON 0= IF END-APP-SCREEN EXIT THEN 32000 RND 1+ DEAL THEN
  AGAIN ;
