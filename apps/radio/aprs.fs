\ aprs.fs -- APRS through the Internet (APRS-IS), on a Pico 2 W: the
\ stations around you, from their position reports, in a list and on a map;
\ and messages to and from your callsign. It logs in with My station's
\ callsign and APRS-IS passcode (-1 only listens) and asks for what is
\ within the range set there.
\ A CalcForth radio tool: RADIO, or  INCLUDE apps/radio/aprs.fs  then  APRS
\ Keys: Tab list, map or messages; Up/Down and Enter a station; M send a
\ message; R connect again; F1 help; Esc.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/station.fs
REQUIRE apps/lib/tcp.fs
REQUIRE apps/lib/time.fs
REQUIRE apps/lib/worldmap.fs
DECIMAL

: CHAR-AT ( c-addr u char -- n | -1 )   \ where a character first is
  {: ch :} 0 ?DO DUP I + C@ ch = IF DROP I UNLOOP EXIT THEN LOOP DROP -1 ;

\ ---------------------------------------------------------------- stations
\ 64 bytes each: when last heard (secs, 32), latitude and longitude in
\ 1/10000 degree (32 each), the symbol's table and code (2), the call
\ (counted, 10), the comment (counted, 40)
64 CONSTANT /STA   80 CONSTANT MAX-STA
CREATE STATIONS MAX-STA /STA * ALLOT   0 VALUE #STA
: STA ( i -- addr )  /STA * STATIONS + ;
: SL@ ( addr -- n )  L@ DUP $80000000 AND IF $100000000 - THEN ;
: ST-WHEN ( i -- secs )  STA L@ ;
: ST-LAT ( i -- ) ( F: -- lat )  STA 4 + SL@ S>F 1E4 F/ ;
: ST-LON ( i -- ) ( F: -- lon )  STA 8 + SL@ S>F 1E4 F/ ;
: ST-SYM ( i -- table code )  STA 12 + DUP C@ SWAP 1+ C@ ;
: ST-CALL ( i -- c-addr u )  STA 14 + COUNT ;
: ST-NOTE ( i -- c-addr u )  STA 24 + COUNT ;
: FIND-STA ( c-addr u -- i | -1 )
  #STA 0 ?DO 2DUP I ST-CALL COMPARE 0= IF 2DROP I UNLOOP EXIT THEN LOOP 2DROP -1 ;
: OLDEST ( -- i )   \ the station heard longest ago
  0 #STA 0 ?DO I ST-WHEN OVER ST-WHEN < IF DROP I THEN LOOP ;
: STA-FOR ( c-addr u -- addr )   \ the station's entry: found, new, or the oldest one's
  2DUP FIND-STA DUP 0< IF DROP
    #STA MAX-STA < IF #STA DUP 1+ TO #STA ELSE OLDEST THEN
    STA DUP /STA ERASE  >R 9 MIN R@ 14 + 10 PLACE-MAX R>
  ELSE NIP NIP STA THEN ;

\ ---------------------------------------------------------------- messages
8 CONSTANT #MSGS   CREATE MSGS #MSGS 72 * ALLOT   0 VALUE MSG-AT   0 VALUE NEW-MSGS
: MSG ( i -- addr )  MSG-AT + #MSGS MOD 72 * MSGS + ;   \ 0 the oldest: a counted line
: ADD-MSG ( c-addr u -- )  MSG-AT 72 * MSGS + 72 PLACE-MAX  MSG-AT 1+ #MSGS MOD TO MSG-AT ;

\ ---------------------------------------------------------------- positions
FVALUES P-LAT P-LON
0 VALUE P-TABLE   0 VALUE P-CODE
: DIGITS ( c-addr n -- u flag )   \ n digits (spaces count as 0), and whether they were all digits
  0 SWAP 0 ?DO 10 * OVER I + C@ DUP BL = IF DROP [CHAR] 0 THEN
    [CHAR] 0 - DUP 10 U< 0= IF 2DROP DROP 0 FALSE UNLOOP EXIT THEN + LOOP NIP TRUE ;
\ DDMM.mmN/DDDMM.mmW$ : 19 characters
: PLAIN-POS ( c-addr u -- flag )
  DUP 19 < IF 2DROP FALSE EXIT THEN  DROP {: a :}
  a 2 DIGITS 0= IF DROP FALSE EXIT THEN  a 2 + 2 DIGITS 0= IF 2DROP FALSE EXIT THEN
  a 5 + 2 DIGITS 0= IF 2DROP DROP FALSE EXIT THEN
  S>F 100E0 F/ S>F F+ 60E0 F/ S>F F+                       \ degrees
  a 7 + C@ >UPPER [CHAR] S = IF FNEGATE THEN TO P-LAT
  a 8 + C@ TO P-TABLE
  a 9 + 3 DIGITS 0= IF DROP FALSE EXIT THEN  a 12 + 2 DIGITS 0= IF 2DROP FALSE EXIT THEN
  a 15 + 2 DIGITS 0= IF 2DROP DROP FALSE EXIT THEN
  S>F 100E0 F/ S>F F+ 60E0 F/ S>F F+
  a 17 + C@ >UPPER [CHAR] W = IF FNEGATE THEN TO P-LON
  a 18 + C@ TO P-CODE  TRUE ;
: BASE91 ( c-addr -- n )  0 SWAP 4 0 DO 91 ROT * OVER I + C@ 33 - + SWAP LOOP DROP ;
\ /YYYYXXXX$csT : 13 characters, base 91
: COMPRESSED-POS ( c-addr u -- flag )
  DUP 10 < IF 2DROP FALSE EXIT THEN  DROP
  DUP C@ TO P-TABLE  DUP 9 + C@ TO P-CODE
  DUP 1+ BASE91 S>F 380926E0 F/ 90E0 FSWAP F- TO P-LAT
  5 + BASE91 S>F 190463E0 F/ -180E0 F+ TO P-LON  TRUE ;
: POSITION ( c-addr u -- flag )   \ either kind
  DUP 0= IF 2DROP FALSE EXIT THEN
  OVER C@ DUP [CHAR] 0 [CHAR] 9 1+ WITHIN SWAP BL = OR IF PLAIN-POS ELSE COMPRESSED-POS THEN ;
\ Mic-E: the latitude is in the destination's six characters
: MIC-DIGIT ( char -- n )
  DUP [CHAR] 0 [CHAR] 9 1+ WITHIN IF [CHAR] 0 - EXIT THEN
  DUP [CHAR] A [CHAR] J 1+ WITHIN IF [CHAR] A - EXIT THEN
  DUP [CHAR] P [CHAR] Y 1+ WITHIN IF [CHAR] P - EXIT THEN  DROP 0 ;
: HIGH? ( char -- flag )  [CHAR] P [CHAR] Z 1+ WITHIN ;   \ N, +100, W
: MIC-E ( dest u info u -- flag )
  DUP 9 < IF 2DROP 2DROP FALSE EXIT THEN  DROP {: d du i :}
  du 6 < IF FALSE EXIT THEN
  d C@ MIC-DIGIT 10 * d 1+ C@ MIC-DIGIT + S>F
  d 2 + C@ MIC-DIGIT 10 * d 3 + C@ MIC-DIGIT + S>F
  d 4 + C@ MIC-DIGIT 10 * d 5 + C@ MIC-DIGIT + S>F 100E0 F/ F+ 60E0 F/ F+
  d 3 + C@ HIGH? 0= IF FNEGATE THEN TO P-LAT
  i 1+ C@ 28 - d 4 + C@ HIGH? IF 100 + THEN
  DUP 180 190 WITHIN IF 80 - THEN  DUP 190 200 WITHIN IF 190 - THEN  S>F
  i 2 + C@ 28 - DUP 60 < 0= IF 60 - THEN S>F  i 3 + C@ 28 - S>F 100E0 F/ F+ 60E0 F/ F+
  d 5 + C@ HIGH? IF FNEGATE THEN TO P-LON
  i 7 + C@ TO P-CODE  i 8 + C@ TO P-TABLE  TRUE ;

\ ---------------------------------------------------------------- packets
0 VALUE HOME?   FVALUES HOME-LAT HOME-LON
CREATE SRC 12 ALLOT
: KEEP-STATION ( note u -- )   \ the position just read, for SRC
  SRC COUNT STA-FOR >R
  UNIX-NOW R@ L!
  P-LAT 1E4 F* F>S R@ 4 + L!  P-LON 1E4 F* F>S R@ 8 + L!
  P-TABLE R@ 12 + C!  P-CODE R@ 13 + C!
  TRIM 39 MIN R> 24 + 40 PLACE-MAX ;
CREATE ACK-LINE 100 ALLOT
: SEND-ACK ( id u -- )   \ acknowledge a message to us, if we may send
  APRS-PASS S" -1" COMPARE 0= IF 2DROP EXIT THEN
  2DUP [CHAR] } CHAR-AT DUP 0< IF DROP ELSE NIP THEN
  <$ MY-CALL $+ S" >APZCFT,TCPIP*::" $+ $@ NIP >R SRC COUNT $+ R> 9 + $PAD S" :ack" $+ $+ $>
  TCP-SEND DROP ;
: MESSAGE ( c-addr u -- )   \ :ADDRESSEE:text{id
  DUP 11 < IF 2DROP EXIT THEN
  OVER 1+ 9 -TRAILING MY-CALL COMPARE IF 2DROP EXIT THEN
  11 /STRING  2DUP S" ack" PREFIX? >R 2DUP S" rej" PREFIX? R> OR IF 2DROP EXIT THEN
  2DUP [CHAR] { CHAR-AT DUP 0< IF DROP ELSE >R 2DUP R@ 1+ /STRING 5 MIN SEND-ACK DROP R> THEN
  <$ UNIX-NOW HH:MM$ $+ BL $C+ SRC COUNT $+ S" : " $+ $+ $> ADD-MSG  NEW-MSGS 1+ TO NEW-MSGS ;
CREATE LOGIN-NOTE 60 ALLOT   0 LOGIN-NOTE C!
: SERVER-LINE ( c-addr u -- )   \ # lines from the server
  2DUP S" logresp" SEARCH NIP NIP IF 2 /STRING 57 MIN LOGIN-NOTE 60 PLACE-MAX ELSE 2DROP THEN ;
: MIN-STRING ( c-addr u n -- c-addr' u' )  OVER MIN /STRING ;
: OBJECT-NAME ( c-addr u -- )  TRIM 9 MIN SRC 12 PLACE-MAX ;
: PACKET ( c-addr u -- )   \ SRC>DEST,PATH:info
  DUP 0= IF 2DROP EXIT THEN
  OVER C@ [CHAR] # = IF SERVER-LINE EXIT THEN
  2DUP [CHAR] > CHAR-AT DUP 1 < IF DROP 2DROP EXIT THEN  {: a u k | h d du :}
  a k 9 MIN SRC 12 PLACE-MAX
  a u [CHAR] : CHAR-AT DUP 0< IF DROP EXIT THEN TO h
  a k + 1+ TO d  a h + d - TO du  d du [CHAR] , CHAR-AT DUP 0< 0= IF TO du ELSE DROP THEN
  a h + 1+ u h - 1-                                         ( info u )
  DUP 0= IF 2DROP EXIT THEN
  OVER C@ CASE
    [CHAR] ! OF 1 /STRING 2DUP POSITION IF OVER C@ [CHAR] 0 < IF 13 ELSE 19 THEN MIN-STRING KEEP-STATION
                ELSE 2DROP THEN ENDOF
    [CHAR] = OF 1 /STRING 2DUP POSITION IF OVER C@ [CHAR] 0 < IF 13 ELSE 19 THEN MIN-STRING KEEP-STATION
                ELSE 2DROP THEN ENDOF
    [CHAR] / OF 8 MIN-STRING 2DUP POSITION IF OVER C@ [CHAR] 0 < IF 13 ELSE 19 THEN MIN-STRING KEEP-STATION
                ELSE 2DROP THEN ENDOF
    [CHAR] @ OF 8 MIN-STRING 2DUP POSITION IF OVER C@ [CHAR] 0 < IF 13 ELSE 19 THEN MIN-STRING KEEP-STATION
                ELSE 2DROP THEN ENDOF
    96 OF 2DUP d du 2SWAP MIC-E IF 9 MIN-STRING KEEP-STATION ELSE 2DROP THEN ENDOF
    39 OF 2DUP d du 2SWAP MIC-E IF 9 MIN-STRING KEEP-STATION ELSE 2DROP THEN ENDOF
    [CHAR] ; OF DUP 18 < IF 2DROP ELSE OVER 1+ 9 OBJECT-NAME 18 /STRING
                2DUP POSITION IF OVER C@ [CHAR] 0 < IF 13 ELSE 19 THEN MIN-STRING KEEP-STATION
                ELSE 2DROP THEN THEN ENDOF
    [CHAR] : OF MESSAGE ENDOF
    >R 2DROP R>
  ENDCASE ;

\ ---------------------------------------------------------------- the connection
0 VALUE CHANGED   0 VALUE MSG-ID   CREATE STATE$ 60 ALLOT   0 STATE$ C!
: SAY ( c-addr u -- )  STATE$ 60 PLACE-MAX  TRUE TO CHANGED ;
: CONNECT ( -- )
  TCP-CLOSE  0 LOGIN-NOTE C!
  CALL-SET? 0= IF S" Set your callsign in My station first" SAY EXIT THEN
  HOME? 0= IF S" Set your grid square in My station first" SAY EXIT THEN
  S" Connecting to rotate.aprs2.net..." SAY
  S" rotate.aprs2.net" 14580 TCP-OPEN ?DUP IF WEB-ERROR$ SAY EXIT THEN
  <$ S" user " $+ MY-CALL $+ S"  pass " $+ APRS-PASS $+ S"  vers CalcForth 1.2 filter r/" $+
  HOME-LAT 2 F>$ $+ [CHAR] / $C+ HOME-LON 2 F>$ $+ [CHAR] / $C+ APRS-RANGE N>$ $+ $> TCP-SEND
  ?DUP IF WEB-ERROR$ SAY ELSE S" Connected" SAY THEN ;
: HEAR ( -- )
  BEGIN TCP-LINE? WHILE PACKET TRUE TO CHANGED REPEAT ;
: SEND-MESSAGE ( -- )
  APRS-PASS S" -1" COMPARE 0= IF S" To send, set your APRS-IS passcode in My station" SAY EXIT THEN
  S" To (callsign):" ASK-LINE 0= IF 2DROP EXIT THEN TRIM 9 MIN DUP 0= IF 2DROP EXIT THEN
  SRC 12 PLACE-MAX  SRC COUNT BOUNDS ?DO I C@ >UPPER I C! LOOP
  S" Message:" 60 ASK-LONG 0= IF 2DROP EXIT THEN TRIM DUP 0= IF 2DROP EXIT THEN
  MSG-ID 1+ 99 MOD TO MSG-ID
  2DUP <$ MY-CALL $+ S" >APZCFT,TCPIP*::" $+ $@ NIP >R SRC COUNT $+ R> 9 + $PAD [CHAR] : $C+
    $+ [CHAR] { $C+ MSG-ID N>$ $+ $> TCP-SEND ?DUP IF WEB-ERROR$ SAY 2DROP EXIT THEN
  <$ UNIX-NOW HH:MM$ $+ S"  to " $+ SRC COUNT $+ S" : " $+ $+ $> ADD-MSG  S" Sent" SAY ;

\ ---------------------------------------------------------------- the screens
0 VALUE VIEW   0 VALUE SEL   0 VALUE TOP
: KM ( i -- n )  HOME-LAT HOME-LON DUP ST-LAT ST-LON GC-DIST F>S ;
: NEAREST ( n -- i )   \ the nth nearest station (0 the nearest)
  {: n | best bk prev pk :}
  -1 TO prev  -1 TO pk
  n 1+ 0 DO
    -1 TO best  1000000 TO bk
    #STA 0 ?DO I KM DUP pk > OVER pk = I prev > AND OR OVER bk < AND IF TO bk I TO best ELSE DROP THEN LOOP
    best 0< IF -1 UNLOOP EXIT THEN  best TO prev  bk TO pk
  LOOP best ;
: STA-ROW ( ix row sel? -- )
  {: ix row sel :}
  $CLEAR ix ST-CALL $+ 10 $PAD ix KM N>$ 5 $RIGHT S"  km " $+
  HOME-LAT HOME-LON ix ST-LAT ix ST-LON GC-BEARING 0 F>$ 3 $RIGHT S"  deg " $+
  ix ST-WHEN AGE$ 4 $RIGHT BL $C+ ix ST-NOTE $+
  sel IF CYAN TEXT-BG ! BLACK ELSE BLACK TEXT-BG ! WHITE THEN COLOR  0 row 53 $AT-FIELD  BLACK TEXT-BG ! ;
: LIST-VIEW ( -- )
  1 22 CLEAR-ROWS  BLACK TEXT-BG !  GRAY COLOR 0 1 S" Call       Distance Heading  Ago  Comment" AT-TEXT
  #STA 0= IF GRAY COLOR 0 3 S" No stations heard yet" AT-TEXT EXIT THEN
  #STA 1- SEL MIN 0 MAX TO SEL
  SEL TOP < IF SEL TO TOP THEN  SEL TOP 20 + < 0= IF SEL 19 - TO TOP THEN
  20 0 DO TOP I + #STA < 0= IF LEAVE THEN  TOP I + NEAREST 2 I + TOP I + SEL = STA-ROW LOOP ;
16 CONSTANT #TAGS   CREATE TAGS #TAGS 3 * CELLS ALLOT   0 VALUE #TAGGED   \ the names on the map
: TAG@ ( i -- x y w )  3 * CELLS TAGS + DUP @ OVER CELL+ @ ROT 2 CELLS + @ ;
: TAG! ( x y w -- )
  #TAGGED #TAGS < 0= IF 2DROP DROP EXIT THEN
  #TAGGED 3 * CELLS TAGS + >R  R@ 2 CELLS + !  R@ CELL+ !  R> !  #TAGGED 1+ TO #TAGGED ;
: OVERLAP? ( x y w i -- flag )   \ would a name at x y, w wide, touch name i?
  TAG@ {: x y w x2 y2 w2 :}
  y y2 - ABS 12 <  x x2 w2 + < AND  x2 x w + < AND ;
: CLEAR? ( x y w -- flag )   \ is there room for a name there?
  #TAGGED 0 ?DO 2 PICK 2 PICK 2 PICK I OVERLAP? IF 2DROP DROP FALSE UNLOOP EXIT THEN LOOP 2DROP DROP TRUE ;
: NAME-AT ( x y c-addr u -- )   \ a name by a dot, on its right or else its left, not over another
  {: x y a u | ny w :}
  u 6 * TO w  y 6 - 14 MAX 162 MIN TO ny
  x 4 + w + 320 <  x 4 + ny w CLEAR? AND IF x 4 + ELSE
    x 4 - w -  DUP 0< 0=  OVER ny w CLEAR? AND 0= IF DROP EXIT THEN THEN
  DUP ny w TAG!  WHITE COLOR ny a u XY-TEXT ;
: STATION-NAME ( ix -- )
  DUP ST-LAT DUP ST-LON LL>XY 2DUP ON-MAP? IF ROT ST-CALL 9 MIN NAME-AT ELSE 2DROP DROP THEN ;
: STATION-DOT ( ix -- )  GREEN COLOR DUP ST-LAT ST-LON 2 MAP-DOT ;
: AREA-VIEW ( -- )   \ the area around you, the range set in My station
  1 22 CLEAR-ROWS  0 TO #TAGGED
  APRS-RANGE S>F 111E0 F/ 2.4E0 F* 10E0 F* F>S 1 MAX {: sy | sx :}
  sy 2* S>F HOME-LAT DEG>RAD FCOS 0.2E0 FMAX F/ F>S TO sx     \ as many km across as up, twice over
  0 14 320 160 MAP-AT
  HOME-LON 10E0 F* F>S sx 2/ -  HOME-LAT 10E0 F* F>S sy 2/ +  sx sy MAP-VIEW
  NAVY COLOR MAP-X MAP-Y MAP-W MAP-H FILL-RECT                     \ the finer coastline
  GRAY COLOR S" apps/world/borders.dat" DRAW-FILE  GREEN COLOR S" apps/world/coast.dat" DRAW-FILE
  DARK-GRAY COLOR HOME-LAT HOME-LON APRS-RANGE S>F MAP-CIRCLE
  #STA 0 ?DO I NEAREST STATION-NAME LOOP   \ the nearest named first
  #STA 0 ?DO I STATION-DOT LOOP
  CYAN COLOR HOME-LAT HOME-LON 3 MAP-DOT
  MAP-WHOLE
  GRAY COLOR 0 15 <$ APRS-RANGE N>$ $+ S"  km around you; " $+ #STA N>$ $+ S"  stations" $+ $> AT-TEXT ;
: MSG-VIEW ( -- )
  1 22 CLEAR-ROWS  BLACK TEXT-BG !  0 TO NEW-MSGS
  GRAY COLOR 0 1 S" Messages to and from you (M sends one)" AT-TEXT
  #MSGS 0 DO I MSG C@ IF WHITE COLOR 0 I 2* 3 + I MSG COUNT 53 MIN AT-TEXT
    I MSG C@ 53 > IF 2 I 2* 4 + I MSG COUNT 53 /STRING 51 MIN AT-TEXT THEN THEN LOOP ;
: DRAW ( -- )
  <$ S" APRS  " $+ MY-CALL $+ NEW-MSGS IF S"   (new message)" $+ THEN $> TITLE-BAR
  VIEW CASE 0 OF LIST-VIEW ENDOF 1 OF AREA-VIEW ENDOF MSG-VIEW ENDCASE
  BLACK TEXT-BG ! GRAY COLOR $CLEAR STATE$ COUNT $+ LOGIN-NOTE C@ IF S"   " $+ LOGIN-NOTE COUNT $+ THEN
  0 23 53 $AT-FIELD
  S" Tab view, Enter station, M message, R, F1, Esc" KEY-BAR ;
: DETAILS ( -- )
  #STA 0= IF EXIT THEN  SEL NEAREST DUP 0< IF DROP EXIT THEN {: ix :}
  ix ST-CALL TEXT-PAGE
  <$ ix ST-LAT 4 F>$ $+ S" , " $+ ix ST-LON 4 F>$ $+ S"   " $+ ix ST-LAT ix ST-LON 6 LATLON>GRID $+ $> PAGE-LINE
  <$ ix KM N>$ $+ S"  km, heading " $+ HOME-LAT HOME-LON ix ST-LAT ix ST-LON GC-BEARING 0 F>$ $+
    S"  deg" $+ $> PAGE-LINE
  <$ S" Heard " $+ ix ST-WHEN AGO+ S" ; symbol " $+ ix ST-SYM SWAP $C+ $C+ $> PAGE-LINE
  ix ST-NOTE PAGE-LINE
  WAIT-PAGE ;
: APRS-HELP ( -- )
  S" APRS" TEXT-PAGE
  S" Stations' positions and messages come from APRS-IS," PAGE-LINE
  S" the Internet side of APRS, for the area within the" PAGE-LINE
  S" range set in My station (r/lat/lon/km filter)." PAGE-LINE
  S" The passcode -1 only listens; with your own passcode" PAGE-LINE
  S" you can send messages (M) and acknowledge the ones" PAGE-LINE
  S" sent to you. Messages go out as from your callsign:" PAGE-LINE
  S" only a licensed amateur may send them." PAGE-LINE
  S" " PAGE-LINE
  S" Tab: the list (nearest first), a map, messages." PAGE-LINE
  S" Enter: a station's place, grid square and comment." PAGE-LINE
  S" R connects again." PAGE-LINE
  WAIT-PAGE ;
: APRS-KEY ( key -- flag )   \ true to leave
  CASE
    K-TAB OF VIEW 1+ 3 MOD TO VIEW ENDOF
    K-UP OF SEL 1- 0 MAX TO SEL ENDOF   K-DOWN OF SEL 1+ TO SEL ENDOF
    K-ENTER OF DETAILS ENDOF
    [CHAR] m OF SEND-MESSAGE ENDOF  [CHAR] M OF SEND-MESSAGE ENDOF
    [CHAR] r OF CONNECT ENDOF  [CHAR] R OF CONNECT ENDOF
    K-F1 OF APRS-HELP ENDOF
    K-ESC OF TRUE EXIT ENDOF
  ENDCASE FALSE ;
: APRS ( -- )
  APP-SCREEN  STATION-LOAD  MY-QTH DUP TO HOME? IF TO HOME-LON TO HOME-LAT THEN
  0 TO #STA  MSGS #MSGS 72 * ERASE  0 TO MSG-AT  0 TO NEW-MSGS  0 TO VIEW  0 TO SEL  0 TO TOP
  BLACK FILL-SCREEN  CONNECT  TRUE TO CHANGED
  BEGIN
    HEAR
    CHANGED IF DRAW FALSE TO CHANGED THEN
    INKEY ?DUP IF TRUE TO CHANGED APRS-KEY IF TCP-CLOSE FREE-WORLD END-APP-SCREEN EXIT THEN THEN
    20 MS
  AGAIN ;
