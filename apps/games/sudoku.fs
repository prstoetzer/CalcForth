\ sudoku.fs -- Sudoku: fill the grid so that every row, column and 3 x 3
\ box holds 1 to 9 once each. Each puzzle is made here, with one answer
\ only; easy ones give more digits.
\ Arrows move; 1-9 puts a digit in, 0, Del or Space takes it out. P
\ switches to pencil marks (small digits to keep track of what can go
\ where). C shows mistakes, H fills a square, N starts a new puzzle, Esc
\ stops; an unfinished puzzle is kept for next time.
\ A CalcForth game: GAMES, or  INCLUDE apps/games/sudoku.fs  then  SUDOKU

REQUIRE apps/lib/game.fs
DECIMAL

CREATE G 81 ALLOT       \ the grid: 0 for an empty square
CREATE GIVEN 81 ALLOT   \ true for the digits the puzzle starts with
CREATE SOLN 81 ALLOT    \ the answer
CREATE MARKS 81 CELLS ALLOT   \ pencil marks: bits 1-9
0 VALUE LEVEL   0 VALUE CUR   0 VALUE PENCIL   0 VALUE HINTS   0 VALUE CHECKING
0 VALUE STARTED   0 VALUE ELAPSED      \ when the clock was last started, seconds before that
: LEVEL$ ( -- c-addr u )
  LEVEL CASE 0 OF S" Easy" ENDOF 1 OF S" Medium" ENDOF S" Hard" ROT ENDCASE ;

\ ---------------------------------------------------------------- solving
\ Which digits each row, column and box holds, as bits; the search tries
\ the square that can take the fewest digits first

CREATE RM 9 CELLS ALLOT   CREATE CM 9 CELLS ALLOT   CREATE BM 9 CELLS ALLOT
$3FE CONSTANT ALL9
: BOX# ( sq -- b )  DUP 27 / 3 * SWAP 9 MOD 3 / + ;
: BIT ( digit -- mask )  1 SWAP LSHIFT ;
: TOGGLE ( sq digit -- )   \ a digit in or out of the square's row, column and box
  BIT {: sq m :}
  sq 9 / CELLS RM + DUP @ m XOR SWAP !
  sq 9 MOD CELLS CM + DUP @ m XOR SWAP !
  sq BOX# CELLS BM + DUP @ m XOR SWAP ! ;
: TAKEN ( sq -- mask )  DUP 9 / CELLS RM + @  OVER 9 MOD CELLS CM + @ OR  SWAP BOX# CELLS BM + @ OR ;
: SETUP-MASKS ( -- flag )   \ from G; false if a digit is there twice
  RM 9 CELLS ERASE  CM 9 CELLS ERASE  BM 9 CELLS ERASE
  81 0 DO G I + C@ ?DUP IF BIT I TAKEN AND IF FALSE UNLOOP EXIT THEN  I G I + C@ TOGGLE THEN LOOP
  TRUE ;
: BITS ( mask -- n )  0 SWAP BEGIN ?DUP WHILE DUP 1- AND SWAP 1+ SWAP REPEAT ;
: BEST-SQUARE ( -- sq free | -1 0 )   \ the empty square that can take the fewest digits
  -1 0 10 {: best bfree bn :}
  81 0 DO G I + C@ 0= IF
    I TAKEN INVERT ALL9 AND DUP BITS DUP bn < IF TO bn TO bfree I TO best ELSE 2DROP THEN
    bn 2 < IF LEAVE THEN
  THEN LOOP  best bfree ;
CREATE STEPS 1 , 2 , 4 , 5 , 7 , 8 ,    \ steps through 9 that visit every digit
0 VALUE #SOLS   1 VALUE LIMIT   0 VALUE SHUFFLED
\ Count the answers to G, up to LIMIT; the first goes into SOLN
: SOLVE ( -- )
  BEST-SQUARE  SHUFFLED IF 9 RND 6 RND CELLS STEPS + @ ELSE 0 1 THEN
  {: sq free start step :}
  sq 0< IF #SOLS 0= IF G SOLN 81 MOVE THEN #SOLS 1+ TO #SOLS EXIT THEN
  free 0= IF EXIT THEN
  9 0 DO
    I step * start + 9 MOD 1+  DUP BIT free AND IF
      DUP G sq + C!  sq OVER TOGGLE  RECURSE  sq SWAP TOGGLE  0 G sq + C!
      #SOLS LIMIT < 0= IF UNLOOP EXIT THEN
    ELSE DROP THEN
  LOOP ;
: ANSWERS ( limit -- n )   \ how many answers G has, up to limit
  TO LIMIT 0 TO #SOLS  SETUP-MASKS IF SOLVE THEN #SOLS ;

\ ---------------------------------------------------------------- making a puzzle

CREATE ORDER 81 ALLOT   CREATE FULL 81 ALLOT
: GIVENS ( -- n )  0 81 0 DO G I + C@ 0<> - LOOP ;
: TRY-REMOVE ( sq -- )   \ empty a square, if the puzzle keeps one answer only
  DUP G + C@ SWAP  0 OVER G + C!
  2 ANSWERS 1 = IF 2DROP ELSE G + C! THEN ;
: SECONDS ( -- n )  TICKS STARTED - 1000 / ELAPSED + ;
: MAKE ( -- )   \ a new puzzle at LEVEL
  LEVEL CASE 0 OF 38 ENDOF 1 OF 31 ENDOF 25 SWAP ENDCASE {: target :}
  S" Making a puzzle..." NOTE-BAR
  G 81 ERASE  TRUE TO SHUFFLED  1 ANSWERS DROP  FALSE TO SHUFFLED
  SOLN G 81 MOVE  SOLN FULL 81 MOVE
  81 0 DO I ORDER I + C! LOOP
  81 1 DO ORDER I + ORDER I 1+ RND + 2DUP C@ SWAP C@ ROT C! SWAP C! LOOP
  81 0 DO
    GIVENS target > IF ORDER I + C@ TRY-REMOVE
      CYAN COLOR I 3 * 40 + 296 2 3 FILL-RECT THEN       \ to show it is working
  LOOP
  FULL SOLN 81 MOVE
  81 0 DO G I + C@ 0<> GIVEN I + C! LOOP
  MARKS 81 CELLS ERASE  0 TO HINTS  0 TO ELAPSED  TICKS TO STARTED  40 TO CUR ;

\ ---------------------------------------------------------------- keeping a puzzle

: SAVE-FILE ( -- c-addr u )  S" apps/games/sudoku.sav" ;
CREATE LINE-BUF2 260 ALLOT
: DIGITS$ ( addr given? -- )   \ 81 squares as text: a digit, or . for none
  {: a gv :}  81 0 DO a I + C@ gv IF GIVEN I + C@ AND THEN ?DUP IF [CHAR] 0 + ELSE [CHAR] . THEN $C+ LOOP ;
: HEX3 ( n -- )  BASE @ >R HEX 0 <# # # # #> R> BASE ! $+ ;
: SAVE-GAME ( -- )
  SAVE-FILE W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  $CLEAR LEVEL N>$ $+ BL $C+ SECONDS N>$ $+ BL $C+ HINTS N>$ $+ $@ f WRITE-LINE DROP
  $CLEAR G TRUE DIGITS$ $@ f WRITE-LINE DROP
  $CLEAR G FALSE DIGITS$ $@ f WRITE-LINE DROP
  $CLEAR SOLN FALSE DIGITS$ $@ f WRITE-LINE DROP
  81 0 DO $CLEAR I 27 + I DO I CELLS MARKS + @ HEX3 LOOP $@ f WRITE-LINE DROP 27 +LOOP
  f CLOSE-FILE DROP ;
: FORGET-GAME ( -- )  SAVE-FILE W/O CREATE-FILE IF DROP ELSE CLOSE-FILE DROP THEN ;
: READ-DIGITS ( addr f -- flag )   \ 81 squares from a line of the file
  {: a f :}
  LINE-BUF2 256 f READ-LINE NIP IF DROP FALSE EXIT THEN 81 < IF FALSE EXIT THEN
  81 0 DO LINE-BUF2 I + C@ DUP [CHAR] . = IF DROP 0 ELSE [CHAR] 0 - THEN 0 MAX 9 MIN a I + C! LOOP TRUE ;
: HEX-NUMBER ( c-addr u -- n )  BASE @ >R HEX 0 0 2SWAP >NUMBER 2DROP D>S R> BASE ! ;
: READ-MARKS ( first f -- )   \ 27 squares' marks from a line
  {: first f :}
  LINE-BUF2 256 f READ-LINE NIP IF DROP EXIT THEN 81 < IF EXIT THEN
  27 0 DO LINE-BUF2 I 3 * + 3 HEX-NUMBER ALL9 AND  first I + CELLS MARKS + ! LOOP ;
: NUM-TOKEN ( c-addr u -- c-addr' u' n )  NEXT-TOKEN 0 0 2SWAP >NUMBER 2DROP D>S ;
: LOAD-GAME ( -- flag )   \ the puzzle kept last time, if there is one
  SAVE-FILE R/O OPEN-FILE IF DROP FALSE EXIT THEN {: f :}
  LINE-BUF2 256 f READ-LINE NIP IF DROP 0 THEN
  DUP 0= IF DROP f CLOSE-FILE DROP FALSE EXIT THEN
  LINE-BUF2 SWAP NUM-TOKEN 0 MAX 2 MIN TO LEVEL  NUM-TOKEN TO ELAPSED  NUM-TOKEN TO HINTS  2DROP
  GIVEN f READ-DIGITS  G f READ-DIGITS AND  SOLN f READ-DIGITS AND
  0= IF f CLOSE-FILE DROP FALSE EXIT THEN
  MARKS 81 CELLS ERASE  0 f READ-MARKS  27 f READ-MARKS  54 f READ-MARKS
  f CLOSE-FILE DROP
  81 0 DO GIVEN I + C@ 0<> GIVEN I + C!  SOLN I + C@ 0= IF FALSE UNLOOP EXIT THEN LOOP
  TICKS TO STARTED  40 TO CUR  TRUE ;

\ ---------------------------------------------------------------- the board

25 CONSTANT X0   16 CONSTANT Y0   30 CONSTANT SQ
: SQ-XY ( sq -- x y )  DUP 9 MOD SQ * X0 + SWAP 9 / SQ * Y0 + ;
: SQ-COLOR ( sq -- color )   \ the chosen square, and the others with its digit
  DUP CUR = IF DROP 255 236 120 RGB EXIT THEN
  G CUR + C@ ?DUP IF OVER G + C@ = IF DROP 190 215 255 RGB EXIT THEN THEN
  DROP WHITE ;
: DIGIT-COLOR ( sq -- color )
  DUP GIVEN + C@ IF DROP BLACK EXIT THEN
  CHECKING IF DUP G + C@ SWAP SOLN + C@ <> IF RED EXIT THEN ELSE DROP THEN  BLUE ;
: DRAW-SQUARE ( sq -- )   \ (its local is not called sq: that would hide SQ)
  DUP SQ-XY {: ix x y :}
  ix SQ-COLOR COLOR  x 1+ y 1+ SQ 1- SQ 1- FILL-RECT
  G ix + C@ ?DUP IF
    ix DIGIT-COLOR COLOR  x 9 + y 5 + 4 BIG-DIGIT
  ELSE
    GRAY COLOR
    10 1 DO ix CELLS MARKS + @ I BIT AND IF I  I 1- 3 MOD 10 * x + 4 +  I 1- 3 / 10 * y + 3 +  1 BIG-DIGIT THEN LOOP
  THEN ;
: GRID-LINES ( -- )
  10 0 DO
    I 3 MOD IF GRAY ELSE BLACK THEN COLOR
    X0 I SQ * + Y0 OVER Y0 SQ 9 * + LINE
    X0 Y0 I SQ * + X0 SQ 9 * + OVER LINE
    I 3 MOD 0= IF
      X0 I SQ * + 1+ Y0 OVER Y0 SQ 9 * + LINE
      X0 Y0 I SQ * + 1+ X0 SQ 9 * + OVER LINE
    THEN
  LOOP ;
: TIME$ ( secs -- c-addr u )  <$ 60 /MOD N>$ $+ [CHAR] : $C+ 2 N>$0 $+ $> ;
: STATUS ( -- )
  BLACK COLOR 0 0 320 14 FILL-RECT
  WHITE COLOR $CLEAR S" Sudoku  " $+ LEVEL$ $+ S"   Hints " $+ HINTS N>$ $+ 4 1 $@ GTEXT
  SECONDS TIME$ 2DUP NIP 6 * 316 SWAP - 1 2SWAP GTEXT ;
: BOARD ( -- )
  BLACK FILL-SCREEN STATUS
  81 0 DO I DRAW-SQUARE LOOP  GRID-LINES
  PENCIL IF YELLOW COLOR 4 288 S" Pencil marks: digits mark and unmark" GTEXT THEN
  S" 1-9, 0 clears, P pencil, C check, H hint, N new, ?" KEY-BAR ;

\ ---------------------------------------------------------------- playing

: PEERS-UNMARK ( sq digit -- )   \ a digit placed: it is no longer a choice nearby
  BIT INVERT {: sq m :}
  81 0 DO
    I 9 / sq 9 / =  I 9 MOD sq 9 MOD = OR  I BOX# sq BOX# = OR IF
      I CELLS MARKS + DUP @ m AND SWAP ! THEN
  LOOP ;
: PUT ( digit -- )
  GIVEN CUR + C@ IF DROP EXIT THEN
  PENCIL IF G CUR + C@ IF DROP EXIT THEN  BIT CUR CELLS MARKS + DUP @ ROT XOR SWAP ! EXIT THEN
  DUP G CUR + C!  CUR SWAP PEERS-UNMARK ;
: CLEAR-SQUARE ( -- )
  GIVEN CUR + C@ IF EXIT THEN  0 G CUR + C!  0 CUR CELLS MARKS + ! ;
: HINT ( -- )
  GIVEN CUR + C@ IF EXIT THEN  G CUR + C@ SOLN CUR + C@ = IF EXIT THEN
  SOLN CUR + C@ DUP G CUR + C!  CUR SWAP PEERS-UNMARK  HINTS 1+ TO HINTS ;
: SOLVED? ( -- flag )  G SOLN 81 TUCK COMPARE 0= ;
: NAME$ ( -- c-addr u )
  LEVEL CASE 0 OF S" sudoku-easy" ENDOF 1 OF S" sudoku-medium" ENDOF S" sudoku-hard" ROT ENDCASE ;
: WON ( -- flag )   \ true: another puzzle
  SECONDS {: t :}
  PANEL YELLOW COLOR 10 S" Solved!" CENTRE
  WHITE COLOR $CLEAR LEVEL$ $+ S"  in " $+ t TIME$ $+ HINTS IF S" , " $+ HINTS N>$ $+ S"  hints" $+ THEN
  12 $@ CENTRE
  HINTS 0= IF t NAME$ LOW! IF YELLOW COLOR 14 S" Your fastest yet!" CENTRE THEN THEN
  NAME$ HIGH@ ?DUP IF LIGHT-GRAY COLOR $CLEAR S" Fastest " $+ TIME$ $+ 15 $@ CENTRE THEN
  LIGHT-GRAY COLOR 16 S" Enter: another puzzle   Esc: back" CENTRE
  BLACK TEXT-BG !  FORGET-GAME  WAIT-ENTER-ESC ;
: CHOOSE-LEVEL ( -- )
  S" 1 Easy, 2 Medium, 3 Hard (Esc: no new puzzle)" NOTE-BAR
  BEGIN GETKEY DUP K-ESC = IF DROP EXIT THEN [CHAR] 1 - DUP 0 3 WITHIN 0= WHILE DROP REPEAT
  TO LEVEL  MAKE ;
: SUDOKU-HELP ( -- )
  S" Sudoku" TEXT-PAGE
  S" Fill the grid so that every row, every column and" PAGE-LINE
  S" every 3 x 3 box holds the digits 1 to 9 once each." PAGE-LINE
  S" Each puzzle has one answer, which logic can find." PAGE-LINE  S" " PAGE-LINE
  S" Arrows    move" PAGE-LINE
  S" 1-9       put a digit in" PAGE-LINE
  S" 0, Del    take it out (Space too)" PAGE-LINE
  S" P         pencil marks on or off: the digits then" PAGE-LINE
  S"           mark and unmark small digits, for what" PAGE-LINE
  S"           could go there; a digit put in takes its" PAGE-LINE
  S"           marks off the squares it rules out" PAGE-LINE
  S" C         show mistakes in red (till the next key)" PAGE-LINE
  S" H         fill in the chosen square" PAGE-LINE
  S" N         a new puzzle: easy, medium or hard" PAGE-LINE
  S" Esc       stop; the puzzle is kept for next time" PAGE-LINE
  WAIT-PAGE ;
: MOVE-CUR ( dx dy -- )
  CUR 9 / + 9 + 9 MOD 9 *  SWAP CUR 9 MOD + 9 + 9 MOD +  TO CUR ;
: WAIT-KEY ( -- key )   \ the clock keeps going meanwhile
  SECONDS
  BEGIN INKEY ?DUP 0= WHILE
    SECONDS TUCK <> IF STATUS THEN  20 MS
  REPEAT NIP ;
: SUDOKU ( -- )
  APP-SCREEN
  LOAD-GAME 0= IF 1 TO LEVEL MAKE THEN
  BEGIN
    BOARD  FALSE TO CHECKING
    WAIT-KEY >UPPER CASE
      K-ESC OF SAVE-GAME END-APP-SCREEN EXIT ENDOF
      K-LEFT OF -1 0 MOVE-CUR ENDOF
      K-RIGHT OF 1 0 MOVE-CUR ENDOF
      K-UP OF 0 -1 MOVE-CUR ENDOF
      K-DOWN OF 0 1 MOVE-CUR ENDOF
      [CHAR] 0 OF CLEAR-SQUARE ENDOF
      BL OF CLEAR-SQUARE ENDOF
      K-DELETE OF CLEAR-SQUARE ENDOF
      K-BS OF CLEAR-SQUARE ENDOF
      [CHAR] P OF PENCIL 0= TO PENCIL ENDOF
      [CHAR] C OF TRUE TO CHECKING ENDOF
      [CHAR] H OF HINT ENDOF
      [CHAR] N OF CHOOSE-LEVEL ENDOF
      [CHAR] ? OF SUDOKU-HELP ENDOF
      K-F1 OF SUDOKU-HELP ENDOF
      DUP [CHAR] 1 [CHAR] 9 1+ WITHIN IF DUP [CHAR] 0 - PUT THEN
    ENDCASE
    CHECKING IF BOARD GETKEY DROP FALSE TO CHECKING THEN
    SOLVED? IF BOARD 500 MS WON 0= IF END-APP-SCREEN EXIT THEN CHOOSE-LEVEL THEN
  AGAIN ;
