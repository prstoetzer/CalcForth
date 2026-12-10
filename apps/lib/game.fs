\ game.fs -- what the games share: steady frames, big digits, high scores
\ kept on the SD card, and the screen at the end of a game.
\ CalcForth apps library.   REQUIRE apps/lib/game.fs
\
\   FRAME-START BEGIN ... 20 FRAME ... UNTIL     \ a frame every 20 ms
\   1234 10 10 4 BIG-NUMBER                     \ digits 4 pixels a dot
\   SCORE S" snake" GAME-OVER IF ( again ) THEN

REQUIRE apps/lib/screen.fs
DECIMAL

\ ---------------------------------------------------------------- frames

VARIABLE NEXT-FRAME
: FRAME-START ( -- )  TICKS NEXT-FRAME ! ;
: FRAME ( ms -- )   \ wait until ms after the last frame began (at once if behind)
  NEXT-FRAME @ +  DUP TICKS - 0< IF DROP TICKS THEN
  DUP NEXT-FRAME !  BEGIN DUP TICKS - 0> WHILE 1 MS REPEAT DROP ;

\ ---------------------------------------------------------------- big digits

\ Digits 3 dots wide and 5 high, a row of 3 bits at a time from the top
CREATE DIGIT-DOTS
  %111101101101111 , %010110010010111 , %111001111100111 , %111001111001111 ,
  %101101111001001 , %111100111001111 , %111100111101111 , %111001001001001 ,
  %111101111101111 , %111101111001111 ,
: BIG-DIGIT ( digit x y size -- )   \ in the drawing colour
  {: d x y s :}
  d CELLS DIGIT-DOTS + @
  15 0 DO DUP 14 I - RSHIFT 1 AND IF x I 3 MOD s * + y I 3 / s * + s s FILL-RECT THEN LOOP DROP ;
: BIG-WIDTH ( u size -- pixels )   \ how wide BIG-NUMBER draws u
  SWAP 1 SWAP BEGIN 10 / DUP WHILE SWAP 1+ SWAP REPEAT DROP  4 * 1- * ;
: BIG-NUMBER ( u x y size -- )   \ a number in big digits, its left edge at x
  {: u x y s :}
  u 0 <# #S #> 0 ?DO DUP I + C@ [CHAR] 0 - x I 4 * s * + y s BIG-DIGIT LOOP DROP ;

\ ---------------------------------------------------------------- high scores

\ apps/games/high.txt has a line for each game: its name and its best score
CREATE HS-TEXT 1024 ALLOT   0 VALUE #HS
: HS-FILE ( -- c-addr u )  S" apps/games/high.txt" ;
: HS-LOAD ( -- )
  0 TO #HS  HS-FILE R/O OPEN-FILE IF DROP EXIT THEN >R
  HS-TEXT 1024 R@ READ-FILE IF DROP 0 THEN TO #HS  R> CLOSE-FILE DROP ;
: LINE-LEN ( c-addr u -- n )   \ characters before the end of the line
  DUP 0 ?DO OVER I + C@ 10 = IF DROP I LEAVE THEN LOOP NIP ;
\ Where a game's line is in the text, and how long it is
: HS-LINE ( name-addr u -- offset len true | false )
  {: n u | at :}
  BEGIN at #HS < WHILE
    HS-TEXT at + #HS at - LINE-LEN                         ( len )
    HS-TEXT at + OVER u 1+ MIN NEXT-TOKEN 2SWAP 2DROP n u COMPARE 0= IF at SWAP TRUE EXIT THEN
    at + 1+ TO at
  REPEAT FALSE ;
: HIGH@ ( name-addr u -- n )   \ a game's best score, 0 if it has none
  HS-LOAD HS-LINE 0= IF 0 EXIT THEN
  SWAP HS-TEXT + SWAP NEXT-TOKEN 2DROP NEXT-TOKEN 2SWAP 2DROP S>NUMBER? IF D>S ELSE 2DROP 0 THEN ;
: HS-REMOVE ( offset len -- )   \ take a line out of the text
  OVER + 1+ #HS MIN {: off end :}
  HS-TEXT end +  HS-TEXT off +  #HS end - MOVE  #HS end off - - TO #HS ;
: HS-SAVE ( n name-addr u -- )   \ write the game's score, in place of its old line
  HS-LOAD 2DUP HS-LINE IF HS-REMOVE THEN
  #HS IF HS-TEXT #HS + 1- C@ 10 <> #HS 1023 < AND IF 10 HS-TEXT #HS + C! #HS 1+ TO #HS THEN THEN
  HS-FILE W/O CREATE-FILE IF DROP 2DROP DROP EXIT THEN >R
  HS-TEXT #HS R@ WRITE-FILE DROP
  $CLEAR $+ BL $C+ N>$ $+  $@ R@ WRITE-LINE DROP
  R> CLOSE-FILE DROP ;
: HIGH! ( n name-addr u -- flag )   \ keep a score if it is the best; true if it is
  2DUP HIGH@ 3 PICK < IF HS-SAVE TRUE ELSE 2DROP DROP FALSE THEN ;
: LOW! ( n name-addr u -- flag )   \ the same where less is better (a time)
  2DUP HIGH@ ?DUP IF 3 PICK > ELSE TRUE THEN IF HS-SAVE TRUE ELSE 2DROP DROP FALSE THEN ;

\ ---------------------------------------------------------------- the screens

: CENTRE ( row c-addr u -- )   \ text in the middle of a row
  ROT >R DUP 53 MIN 53 SWAP - 2/ R> 2SWAP AT-TEXT ;
: PANEL ( -- )   \ a box in the middle of the screen
  DARK-GRAY COLOR 40 100 240 120 FILL-RECT  WHITE COLOR 40 100 240 120 RECT
  DARK-GRAY TEXT-BG ! ;
: WAIT-ENTER-ESC ( -- flag )   \ true for Enter, false for Esc
  BEGIN GETKEY DUP K-ENTER = IF DROP TRUE EXIT THEN K-ESC = UNTIL FALSE ;
\ The end of a game: the score and the best; true to play again
: GAME-OVER ( score name-addr u -- flag )
  {: n a u :}  PANEL
  YELLOW COLOR 10 S" Game over" CENTRE
  WHITE COLOR $CLEAR S" Score " $+ n N>$ $+ 12 $@ CENTRE
  n a u HIGH! IF YELLOW COLOR 14 S" A new best score!" CENTRE
  ELSE $CLEAR S" Best " $+ a u HIGH@ N>$ $+ LIGHT-GRAY COLOR 14 $@ CENTRE THEN
  LIGHT-GRAY COLOR 16 S" Enter: again   Esc: back" CENTRE
  BLACK TEXT-BG !  WAIT-ENTER-ESC ;
\ A message in the middle of the screen, until a key
: MESSAGE ( c-addr u -- )
  PANEL YELLOW COLOR 12 -ROT CENTRE  LIGHT-GRAY COLOR 15 S" Any key" CENTRE
  BLACK TEXT-BG !  GETKEY DROP ;
