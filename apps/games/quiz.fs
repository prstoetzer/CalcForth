\ quiz.fs -- a quiz on the countries of the world and their capitals, from
\ the atlas (apps/world/atlas.idx and atlas.dat): ten questions, each with
\ four answers to choose from.
\ Up and Down (or 1-4) choose an answer, Enter gives it; Esc stops.
\ A CalcForth game: GAMES, or  INCLUDE apps/games/quiz.fs  then  QUIZ

REQUIRE apps/lib/game.fs
DECIMAL

\ ---------------------------------------------------------------- the atlas
\ atlas.idx: 48 bytes a country -- its name (counted), its capital's place,
\ and where its record starts in atlas.dat (two 16-bit halves)

48 CONSTANT /ENTRY
0 VALUE INDEX   0 VALUE #LANDS   0 VALUE DAT-FILE
: ENTRY ( i -- addr )  /ENTRY * INDEX + ;
: LAND$ ( i -- c-addr u )  ENTRY COUNT ;
: PLACE@ ( i -- ud )  ENTRY 44 + DUP W@ SWAP 2 + W@ 16 LSHIFT + 0 ;
: LOAD-ATLAS ( -- flag )
  S" apps/world/atlas.idx" R/O OPEN-FILE IF DROP FALSE EXIT THEN {: f | size :}
  f FILE-SIZE 2DROP TO size
  size ALLOCATE IF DROP f CLOSE-FILE DROP FALSE EXIT THEN TO INDEX
  INDEX size f READ-FILE 2DROP  f CLOSE-FILE DROP  size /ENTRY / TO #LANDS
  S" apps/world/atlas.dat" R/O OPEN-FILE IF DROP INDEX FREE DROP FALSE EXIT THEN TO DAT-FILE
  TRUE ;
: FREE-ATLAS ( -- )  INDEX FREE DROP  DAT-FILE CLOSE-FILE DROP ;

CREATE REC-LINE 260 ALLOT   CREATE CAP$ 40 ALLOT   CREATE WHERE$ 80 ALLOT
: CUT-AT ( c-addr u char -- c-addr u' )   \ the text before the first char
  {: a u c :}  u 0 ?DO a I + C@ c = IF a I UNLOOP EXIT THEN LOOP  a u ;
: HAS? ( c-addr u c-addr2 u2 -- flag )  SEARCH NIP NIP ;
: CUT-BEFORE ( c-addr u c-addr2 u2 -- c-addr u' )   \ the text before string 2
  2OVER 2SWAP SEARCH IF DROP NIP OVER - ELSE 2DROP THEN ;
\ Leave out a capital that is only the commercial one, or one the atlas
\ says is still recognized by some while the country has moved its own
: DOUBTFUL? ( c-addr u -- flag )
  2DUP S" recognized" HAS? >R  [CHAR] ) CUT-AT S" commercial" HAS? R> OR ;
\ A country's capital, tidied: Pretoria (administrative capital); ... is
\ Pretoria, and Chisinau in Romanian (Kishinev in Russian) is Chisinau.
\ False if it has none, one in doubt, or one too long or the same as its name
: CAPITAL? ( i -- flag )
  {: ix :}
  0 CAP$ C!  0 WHERE$ C!
  ix PLACE@ DAT-FILE REPOSITION-FILE DROP
  REC-LINE 256 DAT-FILE READ-LINE 2DROP DROP     \ the name
  REC-LINE 256 DAT-FILE READ-LINE 2DROP DROP     \ the time zone
  BEGIN REC-LINE 256 DAT-FILE READ-LINE NIP 0= OVER 0<> AND WHILE
    REC-LINE SWAP
    2DUP S" Capital|" PREFIX? IF 8 /STRING 2DUP DOUBTFUL? IF 2DROP 0 0 THEN
      [CHAR] ( CUT-AT [CHAR] ; CUT-AT S"  in " CUT-BEFORE TRIM
      2DUP S" ..." HAS? IF 2DROP 0 0 THEN  CAP$ 40 PLACE-MAX ELSE
    2DUP S" Where|" PREFIX? IF 6 /STRING WHERE$ 80 PLACE-MAX ELSE 2DROP THEN THEN
  REPEAT DROP
  CAP$ C@ 0= CAP$ C@ 28 > OR IF FALSE EXIT THEN
  CAP$ COUNT S" none" HAS? CAP$ COUNT S" no " HAS? OR IF FALSE EXIT THEN
  CAP$ COUNT ix LAND$ COMPARE 0<> ;

\ ---------------------------------------------------------------- questions

4 CONSTANT #ANSWERS   10 CONSTANT #QUESTIONS
CREATE ANSWERS #ANSWERS 40 * ALLOT       \ the four answers, as counted strings
CREATE WHICH #ANSWERS CELLS ALLOT        \ the country behind each
0 VALUE SUBJECT   0 VALUE RIGHT   0 VALUE KIND   0 VALUE CHOSEN   0 VALUE SCORE
0 VALUE Q#
: ANSWER ( i -- addr )  40 * ANSWERS + ;
: TAKEN? ( land -- flag )   \ already one of the answers?
  #ANSWERS 0 DO WHICH I CELLS + @ OVER = IF DROP TRUE UNLOOP EXIT THEN LOOP DROP FALSE ;
CREATE SUBJECT-CAP 40 ALLOT   0 SUBJECT-CAP C!   \ the capital of the country asked about
\ Would the capital just read make two answers alike? (Jamaica and Norfolk
\ Island both have a Kingston)
: CLASHES? ( -- flag )
  CAP$ COUNT SUBJECT-CAP COUNT COMPARE 0= IF TRUE EXIT THEN
  KIND IF FALSE EXIT THEN
  #ANSWERS 0 DO
    WHICH I CELLS + @ 0< 0= IF
      CAP$ COUNT I ANSWER COUNT COMPARE 0= IF TRUE UNLOOP EXIT THEN THEN
  LOOP FALSE ;
: SOME-LAND ( -- i )   \ a country with a capital, not one of the answers so far
  BEGIN #LANDS RND DUP TAKEN? IF DROP FALSE ELSE
    DUP CAPITAL? CLASHES? 0= AND DUP 0= IF NIP THEN THEN UNTIL ;
: ANSWER! ( land i -- )   \ answer i is that country, or its capital
  2DUP CELLS WHICH + !
  ANSWER >R KIND IF LAND$ ELSE DROP CAP$ COUNT THEN R> 40 PLACE-MAX ;
CREATE SUBJECT$ 40 ALLOT   CREATE FACT$ 80 ALLOT
: NEW-QUESTION ( -- )
  #ANSWERS 0 DO -1 WHICH I CELLS + ! LOOP
  2 RND TO KIND  #ANSWERS RND TO RIGHT  -1 TO CHOSEN  0 SUBJECT-CAP C!
  SOME-LAND DUP TO SUBJECT  RIGHT ANSWER!  CAP$ COUNT SUBJECT-CAP 40 PLACE-MAX
  KIND IF CAP$ COUNT ELSE SUBJECT LAND$ THEN SUBJECT$ 40 PLACE-MAX   \ what the question names
  WHERE$ COUNT FACT$ 80 PLACE-MAX
  #ANSWERS 0 DO I RIGHT <> IF SOME-LAND I ANSWER! THEN LOOP ;

\ ---------------------------------------------------------------- the screen

0 VALUE PICK#   \ the answer under the cursor
: OPTION-COLORS ( i -- fg bg )
  CHOSEN 0< IF PICK# = IF BLACK CYAN ELSE WHITE DARK-GRAY THEN EXIT THEN
  DUP RIGHT = IF DROP BLACK GREEN EXIT THEN
  CHOSEN = IF WHITE RED ELSE LIGHT-GRAY DARK-GRAY THEN ;
: DRAW-OPTION ( i -- )
  DUP OPTION-COLORS {: ix fg bg :}
  bg COLOR 16 ix 36 * 112 + 288 28 FILL-RECT
  bg TEXT-BG !  fg COLOR
  4 ix 3 * 10 + $CLEAR ix 1+ N>$ $+ S"   " $+ ix ANSWER COUNT $+ $@ AT-TEXT
  BLACK TEXT-BG ! ;
: SPLIT ( c-addr u width -- c-addr u1 rest-addr u2 )   \ at the last space that fits
  {: a u w | k :}
  u w > 0= IF a u a u + 0 EXIT THEN
  w TO k  BEGIN k 0> IF a k + C@ BL <> ELSE FALSE THEN WHILE k 1- TO k REPEAT
  k 0= IF w TO k THEN
  a k  a k + u k -  OVER C@ BL = IF 1 /STRING THEN ;
: DRAW-QUESTION ( -- )
  BLACK FILL-SCREEN BLACK TEXT-BG !
  $CLEAR S" Capitals quiz   Question " $+ Q# 1+ N>$ $+ S"  of " $+ #QUESTIONS N>$ $+
  S"    Score " $+ SCORE N>$ $+ $@ TITLE-BAR
  YELLOW COLOR 4 KIND IF S" Which country has the capital" ELSE S" What is the capital of" THEN CENTRE
  WHITE COLOR 6 $CLEAR SUBJECT$ COUNT $+ [CHAR] ? $C+ $@ CENTRE
  #ANSWERS 0 DO I DRAW-OPTION LOOP
  CHOSEN 0< IF S" Up/Down or 1-4, Enter answers, Esc stops" KEY-BAR EXIT THEN
  FACT$ C@ IF
    LIGHT-GRAY COLOR  $CLEAR S" Where: " $+ FACT$ COUNT $+ $@ 53 SPLIT 53 MIN 0 23 2SWAP AT-TEXT
    0 22 2SWAP AT-TEXT
  THEN
  CHOSEN RIGHT = IF S" Right! Any key: the next question" ELSE S" Not quite. Any key: the next question" THEN
  KEY-BAR ;

\ ---------------------------------------------------------------- playing

: ASK ( -- )   \ one question; CHOSEN is -2 for Esc
  NEW-QUESTION  0 TO PICK#
  BEGIN
    DRAW-QUESTION
    GETKEY CASE
      K-UP OF PICK# 1- 0 MAX TO PICK# ENDOF
      K-DOWN OF PICK# 1+ #ANSWERS 1- MIN TO PICK# ENDOF
      K-ENTER OF PICK# TO CHOSEN ENDOF
      K-ESC OF -2 TO CHOSEN ENDOF
      DUP [CHAR] 1 [CHAR] 1 #ANSWERS + WITHIN IF DUP [CHAR] 1 - DUP TO PICK# TO CHOSEN THEN
    ENDCASE
  CHOSEN -1 <> UNTIL
  CHOSEN 0< IF EXIT THEN
  CHOSEN RIGHT = IF SCORE 1+ TO SCORE THEN
  DRAW-QUESTION  GETKEY K-ESC = IF -2 TO CHOSEN THEN ;
: ONE-GAME ( -- flag )   \ true to play again
  0 TO SCORE
  #QUESTIONS 0 DO I TO Q# ASK CHOSEN -2 = IF FALSE UNLOOP EXIT THEN LOOP
  SCORE S" quiz" GAME-OVER ;
: QUIZ ( -- )
  APP-SCREEN
  LOAD-ATLAS 0= IF S" The quiz needs the atlas files" MESSAGE END-APP-SCREEN EXIT THEN
  S" Finding questions..." NOTE-BAR
  BEGIN ONE-GAME 0= UNTIL
  FREE-ATLAS END-APP-SCREEN ;
