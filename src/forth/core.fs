\ CalcForth -- the part of the system written in Forth.
\ Compiled from flash every time the system starts.
\ SPDX-License-Identifier: MIT

: CHARS ( n1 -- n2 ) ; IMMEDIATE
: BOUNDS ( addr u -- addr+u addr ) OVER + SWAP ;
: CELL- ( a-addr1 -- a-addr2 ) CELL - ;
: ON ( a-addr -- ) TRUE SWAP ! ;
: OFF ( a-addr -- ) FALSE SWAP ! ;
: 3DUP ( x1 x2 x3 -- x1 x2 x3 x1 x2 x3 ) 2 PICK 2 PICK 2 PICK ;
: 3DROP ( x1 x2 x3 -- ) 2DROP DROP ;
: UNDER+ ( n1 n2 n3 -- n1+n3 n2 ) ROT + SWAP ;
: CLAMP ( n lo hi -- n' ) ROT MIN MAX ;
: SQUARE ( n -- n*n ) DUP * ;
: TIMES ( xt n -- ) 0 ?DO DUP >R EXECUTE R> LOOP DROP ;
: WAIT-KEY ( -- ) KEY DROP ;
: BIN. ( u -- ) BASE @ >R 2 BASE ! U. R> BASE ! ;

3.14159265358979323846E0 FCONSTANT PI
: DEG>RAD ( F: r1 -- r2 ) PI F* 180E0 F/ ;
: RAD>DEG ( F: r1 -- r2 ) 180E0 F* PI F/ ;

\ Measure how long an xt takes to run; prints e.g. "12.345 ms".
: TIME-IT ( i*x xt -- j*x )
  UTIME 2>R EXECUTE UTIME 2R> D-
  <# # # # [CHAR] . HOLD #S #> TYPE ."  ms " ;

\ Wait n seconds.
: SECONDS ( n -- ) 1000 * MS ;

\ Print a string centred on the current console line.
: CENTER ( c-addr u -- ) COLS OVER - 2/ 0 MAX SPACES TYPE ;

\ ---------------------------------------------------------------------
\ Simple help
\ ---------------------------------------------------------------------
: HELP ( -- )
  CR ." CalcForth -- a Forth-2012 system"
  CR ." Words: WORDS  APROPOS name  SEE name  HELP"
  CR ." Files: LS CD PWD CAT EDIT INCLUDE RM MV CP MKDIR DF"
  CR ." Edit:  EDIT name.fs  (F5 = save and run)"
  CR ." Screen: PAGE FONT INK PAPER STATUS-ON/OFF AT-XY"
  CR ." Graphics: COLOR PLOT LINE RECT FILL-RECT CIRCLE"
  CR ."   FILL-CIRCLE ELLIPSE TRIANGLE GTEXT BLIT RGB"
  CR ." Sound: TONE BEEP SOUND QUIET PLAY VOLUME"
  CR ." System: BATTERY BACKLIGHT KBD-BACKLIGHT .FREE"
  CR ."   .TIME SET-TIME POWER-OFF REBOOT BOOTSEL USB-DRIVE"
  [DEFINED] WIFI-SETUP [IF]
  CR ." Network: WIFI-SETUP .WIFI PING CURL WGET"
  CR ."   HTTP-GET TCP-CONNECT TELNET-ON NTP-SYNC"
  [THEN]
  CR ." Keys: Brk (Shift+Esc) or Ctrl-C stops a program"
  CR ."   Up/Down recall lines, Tab completes words"
  CR ." New to Forth? The menu's Tools have a Forth tutor:"
  CR ."   INCLUDE apps/tools/tutor.fs  TUTOR"
  CR ;

: .ABOUT ( -- )
  .VERSION
  ." Forth-2012: Core, Core Ext, Block, Double, Exception," CR
  ." Facility, File, Floating-Point, Locals, Memory," CR
  ." Tools, Search-Order and String word sets." CR
  [DEFINED] WIFI-SETUP [IF]
  ." Network: Wi-Fi, TCP, UDP, DNS, HTTP(S), NTP, telnet." CR
  [THEN] ;

\ Background jobs (EVERY AFTER STOP-JOB STOP-JOBS PAUSE, in C): the list
: JOBS ( -- )  CR 16 0 DO I JOB? ?DUP IF ( ms xt )
    I 2 .R SPACE  SWAP DUP 0< IF ." once  " DROP ELSE ." every " . ." ms  " THEN
    >NAME ?DUP IF NAME>STRING TYPE ELSE ." (no name)" THEN CR THEN LOOP ;

