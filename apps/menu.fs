\ menu.fs -- the menu for all the apps and games: a home screen with a
\ tile for each kind of program, then (for most tiles) a menu of programs.
\   INCLUDE apps/menu.fs   then   MENU
\ Arrows (or 1-6) choose a tile, Enter opens it, Esc goes back to Forth.
\ P makes the PicoCalc start with this menu, with a line in autoexec.fs (P
\ again takes the line out; holding a key while it starts skips it).
\ The home screen (apps/home.fs) is loaded each time it is shown and
\ forgotten while a program runs, and each program is forgotten when it
\ ends: a program has nearly all the memory.

REQUIRE apps/lib/require.fs
DECIMAL

\ Shared with apps/lib/screen.fs: while the menu is on, the programs that
\ end leave the screen to it
[UNDEFINED] APP-DEPTH [IF] VARIABLE OLD-FONT  VARIABLE APP-DEPTH  0 APP-DEPTH ! [THEN]
[UNDEFINED] OLD-STATUS [IF] VARIABLE OLD-STATUS  TRUE OLD-STATUS ! [THEN]

VARIABLE CHOSEN               \ what the home screen chose: a tile, or -1 to leave
VARIABLE LAST-TILE   0 LAST-TILE !
VARIABLE LAST-ERROR  0 LAST-ERROR !   \ how the last program ended
VARIABLE HOME-BASE            \ HERE before the home screen was loaded
CREATE NEXT-FILE 64 ALLOT   CREATE NEXT-WORD 32 ALLOT   0 NEXT-FILE C!  0 NEXT-WORD C!

: MENU-SCREEN ( -- )  1 FONT STATUS-OFF CURSOR-OFF  1 APP-DEPTH ! ;
: RUN-NEXT ( -- )   \ load the program chosen, run it, and forget it
  HERE >R  S" MARKER -PROGRAM-" EVALUATE
  NEXT-FILE COUNT ['] INCLUDED CATCH ?DUP IF NIP NIP ['] [ EXECUTE
  ELSE NEXT-WORD COUNT ['] EVALUATE CATCH DUP IF NIP NIP THEN THEN
  DUP -28 = IF DROP 0 THEN LAST-ERROR !
  QUIET  R> FORGETTING  S" -PROGRAM-" EVALUATE ;
: SHOW-HOME ( -- )   \ load the home screen, let it choose, and forget it
  HERE HOME-BASE !
  S" MARKER -HOME-" EVALUATE
  S" apps/home.fs" ['] INCLUDED CATCH ?DUP IF NIP NIP ['] [ EXECUTE
  ELSE S" HOME" ['] EVALUATE CATCH DUP IF NIP NIP THEN THEN
  ?DUP IF LAST-ERROR !  -1 CHOSEN ! THEN
  HOME-BASE @ FORGETTING  S" -HOME-" EVALUATE ;
: MENU ( -- )   \ all the apps and games
  APP-DEPTH @ 0= IF FONT@ OLD-FONT !  STATUS? OLD-STATUS ! THEN
  BEGIN  MENU-SCREEN SHOW-HOME  CHOSEN @ 0< 0=  WHILE  RUN-NEXT  REPEAT
  0 APP-DEPTH !  OLD-FONT @ FONT  OLD-STATUS @ IF STATUS-ON THEN  CURSOR-ON PAGE
  LAST-ERROR @ ?DUP IF ." The menu stopped: error " . CR  0 LAST-ERROR ! THEN ;
