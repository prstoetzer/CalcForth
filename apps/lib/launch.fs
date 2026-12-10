\ launch.fs -- a menu of programs. Each is loaded from the SD card when
\ chosen and forgotten when it ends, so that many programs share a Pico's
\ memory.
\ CalcForth apps library.   REQUIRE apps/lib/launch.fs
\
\   CREATE MY-MENU  ," " ," Things" ," "                 \ a heading
\                   ," ohm" ," Ohm's law" ," V, I, R, P"  \ apps/x/ohm.fs, word OHM
\                   0 C, 0 C, 0 C,
\   : MINE ( -- )  MY-MENU S" apps/x/" S" My programs" LAUNCHER ;
\
\ A program's file is the folder and its name with .fs, and its word is
\ the name; a name can have a folder in it too ("tools/ohm": the word is
\ OHM). A program can be a menu itself: menus nest. Load
\ apps/lib/require.fs first, so that the libraries a program loads are
\ loaded again the next time it runs.

REQUIRE apps/lib/screen.fs
DECIMAL

[UNDEFINED] ," [IF]
: ," ( "text<quote>" -- )  [CHAR] " PARSE DUP C, HERE SWAP DUP ALLOT MOVE ;
[THEN]

0 VALUE THE-MENU   0 VALUE PICK#   0 VALUE MENU-TOP
CREATE FOLDER 40 ALLOT   CREATE MENU-NAME 40 ALLOT
21 CONSTANT MENU-ROWS   \ entries shown: rows 2-22

: STR+ ( addr -- next c-addr u )  COUNT 2DUP + -ROT ;
: ENTRY ( i -- file u title u text u )   \ entry i of the menu
  THE-MENU SWAP 0 ?DO STR+ 2DROP STR+ 2DROP STR+ 2DROP LOOP
  STR+ ROT STR+ ROT STR+ ROT DROP ;
: #ENTRIES ( -- n )  0 BEGIN DUP ENTRY 2DROP NIP >R 2DROP R> WHILE 1+ REPEAT ;
: HEADING? ( i -- flag )  ENTRY 2DROP 2DROP NIP 0= ;
\ Use a menu: the menu, the folder its programs are in, its title
: USE-MENU ( menu folder-addr u title-addr u -- )
  MENU-NAME 40 PLACE-MAX  FOLDER 40 PLACE-MAX  TO THE-MENU  0 TO PICK#  0 TO MENU-TOP ;

: DRAW-ENTRY ( i -- )
  DUP MENU-TOP - DUP 0 MENU-ROWS WITHIN 0= IF 2DROP EXIT THEN 2 +
  OVER ENTRY {: i row f fu t tu d du :}
  i HEADING? IF BLACK TEXT-BG ! YELLOW COLOR  0 row t tu 53 AT-FIELD EXIT THEN
  i PICK# = HILITE
  $CLEAR S"   " $+ t tu $+ 21 $PAD d du $+  0 row 53 $AT-FIELD  BLACK TEXT-BG ! ;
: DRAW-MENU ( -- )
  BLACK FILL-SCREEN BLACK TEXT-BG !  MENU-NAME COUNT TITLE-BAR
  #ENTRIES MENU-TOP MENU-ROWS + MIN MENU-TOP ?DO I DRAW-ENTRY LOOP
  $CLEAR UNUSED N>$ $+ S"  bytes free" $+  LIGHT-GRAY COLOR 0 23 $@ AT-TEXT
  S" Up/Down choose, Enter runs it, Esc leaves" KEY-BAR ;
: MOVE-PICK ( dir -- )   \ to the next program up or down, round from one end to the other
  PICK#  BEGIN OVER + #ENTRIES + #ENTRIES MOD DUP HEADING? 0= UNTIL NIP
  PICK# SWAP TO PICK#
  MENU-TOP  PICK# MENU-TOP < IF PICK# 1- 0 MAX TO MENU-TOP THEN   \ show a heading just above
  PICK# MENU-TOP MENU-ROWS + < 0= IF PICK# MENU-ROWS - 1+ TO MENU-TOP THEN
  MENU-TOP <> IF DROP DRAW-MENU EXIT THEN
  DRAW-ENTRY  PICK# DRAW-ENTRY ;

\ What a menu was doing while one of its programs runs (the program may be
\ a menu too)
4 CELLS 80 + CONSTANT /STATE
CREATE STATES /STATE 4 * ALLOT   VARIABLE #STATES   0 #STATES !
: STATE-AT ( -- addr )  #STATES @ /STATE * STATES + ;
: SAVE-STATE ( -- )
  STATE-AT {: a :}
  THE-MENU a !  PICK# a CELL+ !  MENU-TOP a 2 CELLS + !  APP-DEPTH @ a 3 CELLS + !
  FOLDER a 4 CELLS + 40 MOVE  MENU-NAME a 4 CELLS + 40 + 40 MOVE
  #STATES @ 1+ 3 MIN #STATES ! ;
: RESTORE-STATE ( -- )
  #STATES @ 1- 0 MAX #STATES !  STATE-AT {: a :}
  a @ TO THE-MENU  a CELL+ @ TO PICK#  a 2 CELLS + @ TO MENU-TOP  a 3 CELLS + @ APP-DEPTH !
  a 4 CELLS + FOLDER 40 MOVE  a 4 CELLS + 40 + MENU-NAME 40 MOVE ;

CREATE PROG-FILE 64 ALLOT   CREATE PROG-WORD 32 ALLOT
: AFTER-SLASH ( c-addr u -- c-addr' u' )   \ the part after the last /
  2DUP + >R  BEGIN DUP WHILE 2DUP + 1- C@ [CHAR] / <> WHILE 1- REPEAT THEN  + R> OVER - ;
: PROG-NAMES ( c-addr u -- )   \ a program's file and word, from its name in the menu
  2DUP AFTER-SLASH PROG-WORD 32 PLACE-MAX
  $CLEAR FOLDER COUNT $+ $+ S" .fs" $+ $@ PROG-FILE 64 PLACE-MAX ;
: TROUBLE ( code -- )   \ say what went wrong, and wait
  BLACK FILL-SCREEN BLACK TEXT-BG !  MENU-NAME COUNT TITLE-BAR
  WHITE COLOR  0 2 PROG-FILE COUNT AT-TEXT
  DUP -38 = IF DROP 0 3 S" is not on the SD card" AT-TEXT ELSE
    $CLEAR S" stopped with error " $+ N>$ $+  0 3 $@ AT-TEXT THEN
  S" Any key: back to the menu" KEY-BAR  GETKEY DROP ;
: RUN-ENTRY ( i -- )   \ load entry i's program, run it, and forget it
  TO PICK#  PICK# ENTRY 2DROP 2DROP PROG-NAMES
  SAVE-STATE
  HERE >R  S" MARKER -PROGRAM-" EVALUATE
  PROG-FILE COUNT ['] INCLUDED CATCH ?DUP IF NIP NIP ['] [ EXECUTE
  ELSE PROG-WORD COUNT ['] EVALUATE CATCH DUP IF NIP NIP THEN THEN
  RESTORE-STATE  QUIET
  R> [DEFINED] FORGETTING [IF] FORGETTING [ELSE] DROP [THEN]   \ see require.fs
  S" -PROGRAM-" EVALUATE
  PICK# ENTRY 2DROP 2DROP PROG-NAMES      \ a menu run may have changed these
  ?DUP IF DUP -28 = IF DROP ELSE TROUBLE THEN THEN ;

\ Show a menu until Esc: the menu, the folder its programs are in, its title
: LAUNCHER ( menu folder-addr u title-addr u -- )
  USE-MENU  0 BEGIN DUP HEADING? WHILE 1+ REPEAT TO PICK#
  APP-SCREEN
  BEGIN
    DRAW-MENU
    BEGIN
      GETKEY CASE
        K-UP OF -1 MOVE-PICK FALSE ENDOF
        K-DOWN OF 1 MOVE-PICK FALSE ENDOF
        K-ENTER OF TRUE ENDOF
        K-ESC OF END-APP-SCREEN EXIT ENDOF
        FALSE SWAP
      ENDCASE
    UNTIL
    PICK# RUN-ENTRY
  AGAIN ;
