\ terminal.fs -- Terminal: use another computer from the PicoCalc, over
\ telnet, SSH or a plain TCP connection, showing it as a VT100 (with the
\ xterm additions programs expect), a VT52 or a dumb terminal. It needs a
\ Pico 2 W with Wi-Fi.
\ The Internet menu, or  INCLUDE apps/net/terminal.fs  then  TERMINAL
\
\ The connections are kept in apps/net/terminal.cfg, a line each:
\   name|computer|port|protocol|emulation|letters|user
\ protocol telnet, ssh or raw; emulation vt100, vt52 or dumb; letters 0
\ (small: 64 x 40), 1 (53 x 26) or 2 (large: 40 x 20). SSH keys that have
\ been trusted are kept in apps/net/known_hosts.
\
\ In a session every key goes to the other computer, Esc and Ctrl-C
\ included, except Brk (Shift+Esc), which opens the terminal's own menu.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/tcp.fs
DECIMAL

[UNDEFINED] ," [IF]
: ," ( "text<quote>" -- )  [CHAR] " PARSE DUP C, HERE SWAP DUP ALLOT MOVE ;
[THEN]
: NTH$ ( addr i -- c-addr u )  0 ?DO COUNT + LOOP COUNT ;   \ in a list of counted strings

\ ---------------------------------------------------------------- the connections
16 CONSTANT #MAX
25 CONSTANT /NAME   65 CONSTANT /HOST   33 CONSTANT /USER
/NAME /HOST + /USER + ALIGNED CONSTANT /TEXTS
/TEXTS 4 CELLS + CONSTANT /REC
CREATE RECS #MAX 1+ /REC * ALLOT   0 VALUE #RECS   \ and one more, to edit in
: REC ( i -- rec )  /REC * RECS + ;
: SPARE ( -- rec )  #MAX REC ;
: R-NAME ( rec -- addr ) ;
: R-HOST ( rec -- addr )  /NAME + ;
: R-USER ( rec -- addr )  /NAME + /HOST + ;
: R-PORT ( rec -- addr )  /TEXTS + ;
: R-PROTO ( rec -- addr )  /TEXTS + CELL+ ;
: R-EMU ( rec -- addr )  /TEXTS + 2 CELLS + ;    \ the TERMINAL-MODE: 1 VT100, 2 VT52, 3 dumb
: R-FONT ( rec -- addr )  /TEXTS + 3 CELLS + ;
0 CONSTANT P-TELNET   1 CONSTANT P-SSH   2 CONSTANT P-RAW
: PROTO$ ( n -- c-addr u )  CASE P-SSH OF S" ssh" ENDOF P-RAW OF S" raw" ENDOF S" telnet" ROT ENDCASE ;
: EMU$ ( n -- c-addr u )  CASE 2 OF S" vt52" ENDOF 3 OF S" dumb" ENDOF S" vt100" ROT ENDCASE ;
: BLANK-REC ( rec -- )
  DUP /REC ERASE  23 OVER R-PORT !  P-TELNET OVER R-PROTO !  1 OVER R-EMU !  1 SWAP R-FONT ! ;

\ the file
: CFG$ ( -- c-addr u )  S" apps/net/terminal.cfg" ;
CREATE CFG-LN 200 ALLOT
: SPLIT| ( c-addr u -- rest u2 field u3 )   \ up to the next |
  {: a u | i :}
  BEGIN i u < IF a i + C@ [CHAR] | <> ELSE FALSE THEN WHILE i 1+ TO i REPEAT
  i u < IF a i + 1+  u i - 1- ELSE a u + 0 THEN  a i ;
: >N ( c-addr u -- n )  0 0 2SWAP >NUMBER 2DROP D>S ;
: PROTO# ( c-addr u -- n )
  2DUP S" ssh" COMPARE 0= IF 2DROP P-SSH EXIT THEN  S" raw" COMPARE 0= IF P-RAW ELSE P-TELNET THEN ;
: EMU# ( c-addr u -- n )
  2DUP S" vt52" COMPARE 0= IF 2DROP 2 EXIT THEN  S" dumb" COMPARE 0= IF 3 ELSE 1 THEN ;
: PARSE-REC ( c-addr u rec -- )
  {: r :}  r BLANK-REC
  SPLIT| TRIM r R-NAME /NAME PLACE-MAX
  SPLIT| TRIM r R-HOST /HOST PLACE-MAX
  SPLIT| TRIM >N r R-PORT !
  SPLIT| TRIM PROTO# r R-PROTO !
  SPLIT| TRIM EMU# r R-EMU !
  SPLIT| TRIM >N 0 MAX 2 MIN r R-FONT !
  SPLIT| TRIM r R-USER /USER PLACE-MAX  2DROP
  r R-PORT @ 1 65536 WITHIN 0= IF r R-PROTO @ P-SSH = IF 22 ELSE 23 THEN r R-PORT ! THEN ;
: LOAD-RECS ( -- )
  0 TO #RECS
  CFG$ R/O OPEN-FILE IF DROP EXIT THEN {: f :}
  BEGIN CFG-LN 198 f READ-LINE 0= AND WHILE
    #RECS #MAX < OVER 0> AND IF
      CFG-LN SWAP #RECS REC PARSE-REC  #RECS REC R-HOST C@ IF #RECS 1+ TO #RECS THEN
    ELSE DROP THEN
  REPEAT DROP  f CLOSE-FILE DROP ;
: REC-LINE ( rec -- c-addr u )
  {: r :}  $CLEAR  r R-NAME COUNT $+ [CHAR] | $C+  r R-HOST COUNT $+ [CHAR] | $C+
  r R-PORT @ N>$ $+ [CHAR] | $C+  r R-PROTO @ PROTO$ $+ [CHAR] | $C+
  r R-EMU @ EMU$ $+ [CHAR] | $C+  r R-FONT @ N>$ $+ [CHAR] | $C+  r R-USER COUNT $+  $@ ;
: SAVE-RECS ( -- )
  CFG$ W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  #RECS 0 ?DO I REC REC-LINE f WRITE-LINE DROP LOOP  f CLOSE-FILE DROP ;

\ ---------------------------------------------------------------- choosing one
0 VALUE CHOSEN
: REC-THING ( i row -- )   \ a line of the list, for LIST-PICK
  {: i row :}
  i #RECS = IF 0 row S"  New connection..." 53 AT-FIELD EXIT THEN
  $CLEAR BL $C+ i REC R-NAME COUNT $+ 21 $PAD
  i REC R-HOST COUNT 22 MIN $+ [CHAR] : $C+ i REC R-PORT @ N>$ $+ 46 $PAD
  i REC R-PROTO @ PROTO$ $+  0 row 53 $AT-FIELD ;
: PICK-REC ( -- i key )
  BLACK FILL-SCREEN  S" Terminal" TITLE-BAR
  S" Enter connects, N new, E edits, D deletes, Esc" KEY-BAR
  1 TO LIST-ROW  23 TO LIST-ROWS  0 TO LIST-TOP
  #RECS 1+  CHOSEN #RECS MIN  ['] REC-THING LIST-PICK ;
: YES? ( c-addr u -- flag )  NOTE-BAR GETKEY DUP [CHAR] Y = SWAP [CHAR] y = OR ;
: TELL-NOTE ( c-addr u -- )  NOTE-BAR GETKEY DROP ;

\ ---------------------------------------------------------------- editing one
7 CONSTANT #FIELDS
0 VALUE FLD   0 VALUE EREC
CREATE FIELD-NAMES ," Name" ," Computer" ," Port" ," Protocol" ," Emulation" ," Letters" ," User name"
: FIELD-ROW ( i -- row )  2* 3 + ;
: FIELD$ ( i -- c-addr u )   \ a field's value, as text
  EREC {: i r :}
  i CASE
    0 OF r R-NAME COUNT ENDOF
    1 OF r R-HOST COUNT ENDOF
    2 OF r R-PORT @ N>$ ENDOF
    3 OF r R-PROTO @ CASE P-SSH OF S" SSH (encrypted)" ENDOF P-RAW OF S" raw TCP" ENDOF
           S" telnet" ROT ENDCASE ENDOF
    4 OF r R-EMU @ CASE 2 OF S" VT52" ENDOF 3 OF S" dumb terminal" ENDOF S" VT100 (xterm)" ROT ENDCASE ENDOF
    5 OF r R-FONT @ CASE 0 OF S" small: 64 x 40" ENDOF 2 OF S" large: 40 x 20" ENDOF
           S" standard: 53 x 26" ROT ENDCASE ENDOF
    6 OF r R-USER COUNT ENDOF
  ENDCASE ;
: DRAW-FIELD ( i -- )
  {: i :}  i FLD = HILITE
  $CLEAR BL $C+ FIELD-NAMES i NTH$ $+  0 i FIELD-ROW 14 $AT-FIELD
  14 i FIELD-ROW i FIELD$ 39 AT-FIELD  BLACK TEXT-BG ! ;
: FIELD-HINT ( -- )
  20 21 CLEAR-ROWS  BLACK TEXT-BG ! GRAY COLOR
  FLD CASE
    0 OF S" A name for the list (the computer's, if empty)" ENDOF
    1 OF S" Its name or address, such as 10.0.0.5" ENDOF
    2 OF S" 23 for telnet, 22 for SSH" ENDOF
    3 OF S" SSH keeps it private; telnet and raw do not" ENDOF
    4 OF S" VT100 suits nearly every computer" ENDOF
    5 OF S" Smaller letters show more of the other screen" ENDOF
    6 OF S" For SSH; the password is asked for each time" ENDOF
    S" " ROT
  ENDCASE  1 20 2SWAP AT-TEXT ;
: DRAW-FORM ( -- )
  BLACK FILL-SCREEN  S" Terminal: a connection" TITLE-BAR
  #FIELDS 0 DO I DRAW-FIELD LOOP  FIELD-HINT
  S" Up/Down, Enter types, Left/Right, F2 keeps, Esc" KEY-BAR ;
: MOVE-FIELD ( i -- )  FLD SWAP TO FLD  DRAW-FIELD FLD DRAW-FIELD FIELD-HINT ;
: TEXT-FIELD? ( -- flag )  FLD 3 < FLD 6 = OR ;
: STORE-FIELD ( c-addr u -- )
  TRIM EREC {: r :}
  FLD CASE
    0 OF r R-NAME /NAME PLACE-MAX ENDOF
    1 OF r R-HOST /HOST PLACE-MAX ENDOF
    2 OF >N DUP 1 65536 WITHIN IF r R-PORT ! ELSE DROP THEN ENDOF
    6 OF r R-USER /USER PLACE-MAX ENDOF
    >R 2DROP R>
  ENDCASE ;
: TYPE-FIELD ( -- )   \ type a text field in place
  FLD 1 = IF /HOST 1- TO LINE-MAX THEN
  DARK-GRAY TEXT-BG ! WHITE COLOR
  FLD FIELD$ 14 FLD FIELD-ROW 39 EDIT-LINE IF STORE-FIELD ELSE 2DROP THEN
  0 TO LINE-MAX  BLACK TEXT-BG !  FLD DRAW-FIELD ;
: CHOOSE ( dir -- )   \ Left or Right on a field of choices
  EREC {: d r :}
  FLD CASE
    3 OF r R-PROTO @ d + 3 + 3 MOD  DUP r R-PROTO !
         CASE P-TELNET OF 23 ENDOF P-SSH OF 22 ENDOF r R-PORT @ SWAP ENDCASE r R-PORT ! ENDOF
    4 OF r R-EMU @ 1- d + 3 + 3 MOD 1+ r R-EMU ! ENDOF
    5 OF r R-FONT @ d + 0 MAX 2 MIN r R-FONT ! ENDOF
  ENDCASE  FLD DRAW-FIELD  2 DRAW-FIELD ;
: EDIT-REC ( rec -- flag )   \ true: keep it
  TO EREC  0 TO FLD  DRAW-FORM
  BEGIN GETKEY
    CASE
      K-UP OF FLD 1- 0 MAX MOVE-FIELD ENDOF
      K-DOWN OF FLD 1+ #FIELDS 1- MIN MOVE-FIELD ENDOF
      K-LEFT OF -1 CHOOSE ENDOF
      K-RIGHT OF 1 CHOOSE ENDOF
      K-ENTER OF TEXT-FIELD? IF TYPE-FIELD ELSE 1 CHOOSE THEN ENDOF
      K-F2 OF
        EREC R-HOST C@ 0= IF S" Give the computer's name or address -- any key" TELL-NOTE DRAW-FORM
        ELSE EREC R-NAME C@ 0= IF EREC R-HOST COUNT EREC R-NAME /NAME PLACE-MAX THEN  TRUE EXIT THEN ENDOF
      K-ESC OF FALSE EXIT ENDOF
    ENDCASE
  AGAIN ;
: EDIT ( i -- )   \ connection i, or a new one if i is #RECS
  {: i :}
  i #RECS = #RECS #MAX = AND IF S" The list is full: delete one first -- any key" TELL-NOTE EXIT THEN
  i #RECS < IF i REC SPARE /REC MOVE ELSE SPARE BLANK-REC THEN
  SPARE EDIT-REC 0= IF EXIT THEN
  i #RECS = IF #RECS 1+ TO #RECS THEN
  SPARE i REC /REC MOVE  SAVE-RECS  i TO CHOSEN ;
: DELETE ( i -- )
  {: i :}  i #RECS < 0= IF EXIT THEN
  $CLEAR S" Delete " $+ i REC R-NAME COUNT $+ S" ? Y or N" $+ $@ YES? 0= IF EXIT THEN
  i 1+ REC  i REC  #RECS i - 1- /REC *  MOVE  #RECS 1- TO #RECS  SAVE-RECS ;

\ ---------------------------------------------------------------- a session
0 VALUE CONN   0 VALUE CREC   0 VALUE ENDED
: PROTO ( -- n )  CREC R-PROTO @ ;
: SEND ( c-addr u -- )  DUP 0= CONN 0= OR IF 2DROP EXIT THEN  CONN WRITE-FILE DROP  CONN FLUSH-FILE DROP ;
CREATE IN-BUF 512 ALLOT   CREATE OUT-BUF 520 ALLOT   0 VALUE #OUT
: OUT-C ( char -- )  #OUT 520 < IF OUT-BUF #OUT + C!  #OUT 1+ TO #OUT ELSE DROP THEN ;

\ telnet (RFC 854): commands start with IAC; options are agreed with
\ WILL, WONT, DO and DONT. We let the other end echo and drop go-aheads,
\ and tell it our terminal's type and window size.
255 CONSTANT T-IAC   251 CONSTANT T-WILL   252 CONSTANT T-WONT
253 CONSTANT T-DO    254 CONSTANT T-DONT   250 CONSTANT T-SB   240 CONSTANT T-SE
1 CONSTANT O-ECHO   3 CONSTANT O-SGA   24 CONSTANT O-TTYPE   31 CONSTANT O-NAWS
CREATE HIS 64 ALLOT   CREATE MINE 64 ALLOT   \ the options each end has agreed to
: OPT@ ( opt table -- flag )  OVER 64 < IF + C@ 0<> ELSE 2DROP FALSE THEN ;
: OPT! ( flag opt table -- )  OVER 64 < IF + C! ELSE 2DROP DROP THEN ;
CREATE CMD3 3 ALLOT
: TELL ( cmd opt -- )  CMD3 2 + C!  CMD3 1+ C!  T-IAC CMD3 C!  CMD3 3 SEND ;
: NAWS ( -- )   \ the window's size, in characters
  $CLEAR T-IAC $C+ T-SB $C+ O-NAWS $C+ 0 $C+ COLS $C+ 0 $C+ ROWS $C+ T-IAC $C+ T-SE $C+ $@ SEND ;
: TERM-NAME ( -- c-addr u )  CREC R-EMU @ CASE 2 OF S" VT52" ENDOF 3 OF S" DUMB" ENDOF S" XTERM" ROT ENDCASE ;
: TTYPE-IS ( -- )
  $CLEAR T-IAC $C+ T-SB $C+ O-TTYPE $C+ 0 $C+ TERM-NAME $+ T-IAC $C+ T-SE $C+ $@ SEND ;
: ON-WILL ( opt -- )
  DUP O-ECHO = OVER O-SGA = OR IF
    DUP HIS OPT@ 0= IF TRUE OVER HIS OPT!  T-DO SWAP TELL ELSE DROP THEN
  ELSE T-DONT SWAP TELL THEN ;
: ON-WONT ( opt -- )  DUP HIS OPT@ IF FALSE OVER HIS OPT!  T-DONT SWAP TELL ELSE DROP THEN ;
: ON-DO ( opt -- )
  DUP O-SGA = OVER O-TTYPE = OR OVER O-NAWS = OR IF
    DUP MINE OPT@ 0= IF TRUE OVER MINE OPT!  T-WILL OVER TELL THEN
    O-NAWS = IF NAWS THEN
  ELSE T-WONT SWAP TELL THEN ;
: ON-DONT ( opt -- )  DUP MINE OPT@ IF FALSE OVER MINE OPT!  T-WONT SWAP TELL ELSE DROP THEN ;
0 VALUE TST   0 VALUE TCMD   CREATE SBB 32 ALLOT   0 VALUE #SBB
: SB-C ( char -- )  #SBB 32 < IF SBB #SBB + C!  #SBB 1+ TO #SBB ELSE DROP THEN ;
: ON-SB ( -- )  #SBB 2 < IF EXIT THEN  SBB C@ O-TTYPE = SBB 1+ C@ 1 = AND IF TTYPE-IS THEN ;
: TBYTE ( char -- )   \ a byte from a telnet server
  TST 0= IF DUP T-IAC = IF DROP 1 TO TST ELSE OUT-C THEN EXIT THEN
  TST 1 = IF
    DUP T-IAC = IF OUT-C 0 TO TST EXIT THEN
    DUP T-WILL T-DONT 1+ WITHIN IF TO TCMD 2 TO TST EXIT THEN
    T-SB = IF 0 TO #SBB 3 ELSE 0 THEN TO TST EXIT THEN
  TST 2 = IF 0 TO TST
    TCMD CASE T-WILL OF ON-WILL ENDOF T-WONT OF ON-WONT ENDOF
      T-DO OF ON-DO ENDOF T-DONT OF ON-DONT ENDOF NIP ENDCASE EXIT THEN
  TST 3 = IF DUP T-IAC = IF DROP 4 TO TST ELSE SB-C THEN EXIT THEN
  DUP T-SE = IF DROP ON-SB 0 TO TST EXIT THEN   \ after IAC inside SB
  3 TO TST  T-IAC = IF 255 SB-C THEN ;

\ what comes in, and the keys that go out
: PUMP ( -- flag )   \ show what has come; true if anything did
  CONN SOCKET-AVAILABLE DUP 0< IF DROP TRUE TO ENDED FALSE EXIT THEN
  ?DUP 0= IF FALSE EXIT THEN
  512 MIN IN-BUF SWAP CONN READ-FILE  OVER 0= OR IF DROP TRUE TO ENDED FALSE EXIT THEN
  0 TO #OUT
  IN-BUF SWAP BOUNDS ?DO I C@ PROTO P-TELNET = IF TBYTE ELSE OUT-C THEN LOOP
  OUT-BUF #OUT TYPE  TRUE ;
CREATE KBUF 40 ALLOT   0 VALUE #K
: K-C ( char -- )  #K 40 < IF KBUF #K + C!  #K 1+ TO #K ELSE DROP THEN ;
: LOCAL-ECHO? ( -- flag )  PROTO P-TELNET = O-ECHO HIS OPT@ 0= AND ;
: ECHO-LOCAL ( c-addr u -- )   \ for a telnet server that does not echo
  BOUNDS ?DO I C@
    DUP 13 = IF DROP 13 EMIT 10 EMIT ELSE
    DUP 127 = OVER 8 = OR IF DROP 8 EMIT BL EMIT 8 EMIT ELSE
    DUP BL 127 WITHIN IF EMIT ELSE DROP THEN THEN THEN
  LOOP ;
: SEND-KEY ( key -- )
  TERMINAL-KEY {: a u :}  0 TO #K
  u 0 ?DO a I + C@
    DUP 13 = IF K-C  PROTO P-TELNET = IF 0 K-C THEN  PROTO P-RAW = IF 10 K-C THEN
    ELSE DUP 255 = PROTO P-TELNET = AND IF DUP K-C THEN K-C THEN
  LOOP
  KBUF #K SEND  LOCAL-ECHO? IF a u ECHO-LOCAL THEN ;
: KEYS ( -- flag )  FALSE BEGIN EKEY? WHILE DROP EKEY SEND-KEY TRUE REPEAT ;
: RUN-SESSION ( -- )   \ until the other end closes; Brk throws -28
  BEGIN
    PUMP  TERMINAL-REPLY SEND  KEYS OR 0= IF 2 MS THEN  CURSOR-TICK
  ENDED UNTIL ;

[DEFINED] SSH-RESIZE [IF]
: RESIZED ( -- )  PROTO P-SSH = IF COLS ROWS CONN SSH-RESIZE ELSE O-NAWS MINE OPT@ IF NAWS THEN THEN ;
[ELSE]
: RESIZED ( -- )  O-NAWS MINE OPT@ IF NAWS THEN ;
[THEN]

\ the terminal's own menu, drawn over the bottom of the screen
: BAR ( c-addr u -- )  DARK-GRAY COLOR 0 300 320 20 FILL-RECT  YELLOW COLOR  2 304 2SWAP DARK-GRAY GTEXT-BG ;
: TERM-MENU ( -- flag )   \ true: disconnect
  S" C carry on, D disconnect, L letters size" BAR  GETKEY  REDRAW
  CASE
    [CHAR] d OF TRUE ENDOF   [CHAR] D OF TRUE ENDOF
    [CHAR] l OF CREC R-FONT @ 1+ 3 MOD DUP CREC R-FONT ! FONT STATUS-OFF RESIZED FALSE ENDOF
    [CHAR] L OF CREC R-FONT @ 1+ 3 MOD DUP CREC R-FONT ! FONT STATUS-OFF RESIZED FALSE ENDOF
    FALSE SWAP
  ENDCASE ;

\ SSH (src/net/ssh.c): the host key is checked against known_hosts
[DEFINED] SSH-OPEN [IF]
: KNOWN$ ( -- c-addr u )  S" apps/net/known_hosts" ;
CREATE KEY-LN 200 ALLOT
: HOST-ID$ ( -- c-addr u )   \ how known_hosts names the computer: host, or [host]:port
  CREC R-PORT @ 22 = IF CREC R-HOST COUNT EXIT THEN
  <$ [CHAR] [ $C+ CREC R-HOST COUNT $+ S" ]:" $+ CREC R-PORT @ N>$ $+ $> ;
: KNOWN-KEY ( -- c-addr u true | false )   \ the key trusted for this computer
  KNOWN$ R/O OPEN-FILE IF DROP FALSE EXIT THEN {: f :}
  BEGIN KEY-LN 198 f READ-LINE 0= AND WHILE
    KEY-LN SWAP  2DUP HOST-ID$ PREFIX? IF
      OVER HOST-ID$ NIP + C@ BL = IF HOST-ID$ NIP 1+ /STRING  f CLOSE-FILE DROP TRUE EXIT THEN THEN 2DROP
  REPEAT DROP  f CLOSE-FILE DROP  FALSE ;
: TRUST-KEY ( c-addr u -- )   \ add a key to known_hosts
  KNOWN$ R/W OPEN-FILE IF DROP KNOWN$ W/O CREATE-FILE IF 2DROP DROP EXIT THEN
  ELSE DUP DUP FILE-SIZE DROP ROT REPOSITION-FILE DROP THEN {: a u f :}
  <$ HOST-ID$ $+ BL $C+ a u $+ $> f WRITE-LINE DROP  f CLOSE-FILE DROP ;
: SAY ( row c-addr u -- )  {: row a u :}  BLACK TEXT-BG ! WHITE COLOR  0 row a u 53 AT-FIELD ;
: SAY-KEY ( row c-addr u -- )   \ the key's type on one row, its fingerprint on the next
  {: row a u | i :}
  BEGIN i u < IF a i + C@ BL <> ELSE FALSE THEN WHILE i 1+ TO i REPEAT
  row a i SAY  row 1+ a i + 1+ u i - 1- 0 MAX SAY ;
: CHECK-KEY ( -- flag )   \ is this the computer we think it is?
  CONN SSH-HOST-KEY {: a u :}
  KNOWN-KEY IF a u COMPARE 0= IF TRUE EXIT THEN
    BLACK FILL-SCREEN  S" Terminal: WARNING" TITLE-BAR  ORANGE COLOR
    2 S" The computer's key has CHANGED since last time." SAY
    3 S" Someone may be pretending to be it. Its key now:" SAY  5 a u SAY-KEY
    8 S" If you know why it changed, delete its line from" SAY  9 S" apps/net/known_hosts and connect again." SAY
    S" Any key: back" TELL-NOTE FALSE EXIT THEN
  BLACK FILL-SCREEN  S" Terminal: a new computer" TITLE-BAR
  2 S" This computer has not been seen before. Its key:" SAY  4 a u SAY-KEY
  7 S" If that is the key its owner gives, trust it." SAY
  S" Trust it and connect? Y or N" YES? DUP IF a u TRUST-KEY THEN ;
\ typing a password: shown as stars
CREATE PASS 65 ALLOT   0 VALUE #PASS
: ASK-PASS ( c-addr u -- flag )   \ the question; true: PASS has the answer
  23 24 CLEAR-ROWS  BLACK TEXT-BG ! YELLOW COLOR  0 23 2SWAP 53 AT-FIELD  0 TO #PASS
  BEGIN
    DARK-GRAY TEXT-BG ! WHITE COLOR  $CLEAR #PASS 0 ?DO [CHAR] * $C+ LOOP  [CHAR] _ $C+  0 24 53 $AT-FIELD
    GETKEY CASE
      K-ENTER OF BLACK TEXT-BG ! TRUE EXIT ENDOF
      K-ESC OF BLACK TEXT-BG ! FALSE EXIT ENDOF
      K-BS OF #PASS 1- 0 MAX TO #PASS ENDOF
      127 OF #PASS 1- 0 MAX TO #PASS ENDOF
      DUP BL 127 WITHIN #PASS 64 < AND IF DUP PASS #PASS + C!  #PASS 1+ TO #PASS THEN
    ENDCASE
  AGAIN ;
CREATE WHO 33 ALLOT
: SSH-START ( -- ior )
  CREC R-HOST COUNT CREC R-PORT @ SSH-OPEN ?DUP IF NIP EXIT THEN TO CONN
  CHECK-KEY 0= IF CONN CLOSE-FILE DROP 0 TO CONN -1 EXIT THEN
  CREC R-USER COUNT WHO 33 PLACE-MAX
  BLACK FILL-SCREEN  $CLEAR S" Terminal: " $+ CREC R-NAME COUNT $+ $@ TITLE-BAR
  WHO C@ 0= IF
    S" User name" 0 0 32 ASK-EDIT 0= IF 2DROP CONN CLOSE-FILE DROP 0 TO CONN -1 EXIT THEN
    TRIM WHO 33 PLACE-MAX THEN
  3 0 DO
    $CLEAR S" Password for " $+ WHO COUNT $+ $@ ASK-PASS 0= IF CONN CLOSE-FILE DROP 0 TO CONN -1 UNLOOP EXIT THEN
    S" Logging in..." NOTE-BAR
    PASS #PASS WHO COUNT CONN SSH-LOGIN  PASS 65 ERASE  0 TO #PASS
    DUP 0= IF DROP LEAVE THEN
    DUP -341 <> IF CONN CLOSE-FILE DROP 0 TO CONN UNLOOP EXIT THEN DROP
    I 2 = IF CONN CLOSE-FILE DROP 0 TO CONN -341 UNLOOP EXIT THEN
    S" That password was refused -- any key" TELL-NOTE
  LOOP
  CREC R-FONT @ FONT STATUS-OFF
  COLS ROWS TERM-NAME CONN SSH-SHELL ?DUP IF CONN CLOSE-FILE DROP 0 TO CONN EXIT THEN  0 ;
[ELSE]
: SSH-START ( -- ior )  -21 ;
[THEN]

: CONNECT ( -- ior )
  PROTO P-SSH = IF SSH-START EXIT THEN
  TCP-FAKE? 0= IF NET-READY? 0= IF -322 EXIT THEN THEN
  CREC R-HOST COUNT CREC R-PORT @ TCP-CONNECT ?DUP IF NIP EXIT THEN TO CONN  0 ;
: PROBLEM$ ( ior -- c-addr u )
  CASE
    -21 OF S" SSH needs a Pico 2 W" ENDOF
    -340 OF S" No SSH method both ends know" ENDOF
    -341 OF S" The user name or password was refused" ENDOF
    -342 OF S" The computer's key did not check out" ENDOF
    -343 OF S" The SSH conversation went wrong" ENDOF
    DUP WEB-ERROR$ ROT
  ENDCASE ;
: SESSION ( i -- )
  REC TO CREC  FALSE TO ENDED  0 TO TST  HIS 64 ERASE  MINE 64 ERASE
  $CLEAR S" Connecting to " $+ CREC R-HOST COUNT $+ S" ..." $+ $@ NOTE-BAR
  CONNECT ?DUP IF DUP -1 = IF DROP ELSE PROBLEM$ <$ $+ S"  -- any key" $+ $> TELL-NOTE THEN EXIT THEN
  CREC R-FONT @ FONT  STATUS-OFF  CURSOR-ON  CREC R-EMU @ TERMINAL-MODE  TRUE RAW-KEYS
  PROTO P-TELNET = IF T-DO O-SGA TELL  TRUE O-SGA HIS OPT! THEN
  BEGIN
    ['] RUN-SESSION CATCH
    DUP -28 = IF DROP TERM-MENU ELSE DROP TRUE THEN
  UNTIL
  ENDED IF S" The connection has closed -- any key" BAR  GETKEY DROP THEN
  CONN CLOSE-FILE DROP  0 TO CONN
  FALSE RAW-KEYS  0 TERMINAL-MODE  CURSOR-OFF  1 FONT ;

\ ---------------------------------------------------------------- the program
: ACT ( i key -- flag )   \ true: leave
  {: i k :}  i TO CHOSEN
  k K-ESC = IF TRUE EXIT THEN
  k K-ENTER = IF i #RECS = IF i EDIT ELSE i SESSION THEN FALSE EXIT THEN
  k [CHAR] n = k [CHAR] N = OR IF #RECS EDIT FALSE EXIT THEN
  k [CHAR] e = k [CHAR] E = OR IF i EDIT FALSE EXIT THEN
  k K-DELETE = k [CHAR] d = OR k [CHAR] D = OR IF i DELETE FALSE EXIT THEN
  FALSE ;
: TERMINAL ( -- )   \ telnet, SSH and raw TCP to other computers
  LOAD-RECS  0 TO CHOSEN  APP-SCREEN
  BEGIN PICK-REC ACT UNTIL
  END-APP-SCREEN ;
