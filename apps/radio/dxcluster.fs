\ dxcluster.fs -- a DX cluster: spots of stations on the air, as they come
\ from a cluster by telnet (on a Pico 2 W), with their countries from
\ cty.dat; a list by band, a world map, and the cluster's own talk. Log in
\ with the callsign in My station; the cluster is set there too.
\ A CalcForth radio tool: RADIO, or  INCLUDE apps/radio/dxcluster.fs  then  DXCLUSTER
\ Keys: Tab list, map or the cluster's text; B band; Up/Down and Enter a
\ spot's details; C a command to the cluster (such as SH/DX 20); R connect
\ again; F1 help; Esc.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/station.fs
REQUIRE apps/lib/tcp.fs
REQUIRE apps/lib/cty.fs
REQUIRE apps/lib/worldmap.fs
DECIMAL

: CHAR-AT ( c-addr u char -- n | -1 )   \ where a character first is
  {: ch :} 0 ?DO DUP I + C@ ch = IF DROP I UNLOOP EXIT THEN LOOP DROP -1 ;

\ ---------------------------------------------------------------- spots
\ 96 bytes each: frequency in 100 Hz (32 bits), minutes of the day (16),
\ band (8), flags (8: 1 placed), latitude and longitude in hundredths (16
\ each), the call (counted, 14), the spotter (counted, 12), the country
\ (counted, 18), the comment (counted, 32)
96 CONSTANT /SPOT   100 CONSTANT MAX-SPOTS
CREATE SPOTS MAX-SPOTS /SPOT * ALLOT   0 VALUE #SPOTS
: SPOT ( i -- addr )  /SPOT * SPOTS + ;          \ 0 is the oldest
: S-FREQ ( i -- hhz )  SPOT L@ ;
: S-MINS ( i -- n )  SPOT 4 + W@ ;
: S-BAND ( i -- n )  SPOT 6 + C@ ;
: S-PLACED? ( i -- flag )  SPOT 7 + C@ 1 AND 0<> ;
: SW@ ( addr -- n )  W@ DUP $8000 AND IF $10000 - THEN ;
: S-LAT ( i -- ) ( F: -- lat )  SPOT 8 + SW@ S>F 100E0 F/ ;
: S-LON ( i -- ) ( F: -- lon )  SPOT 10 + SW@ S>F 100E0 F/ ;
: S-CALL ( i -- c-addr u )  SPOT 12 + COUNT ;
: S-BY ( i -- c-addr u )  SPOT 26 + COUNT ;
: S-LAND ( i -- c-addr u )  SPOT 38 + COUNT ;
: S-NOTE ( i -- c-addr u )  SPOT 56 + COUNT ;

\ The bands of the filter: 0 all, then 160 m to 6 m, then VHF and up
: BAND-OF ( hhz -- n )
  10 /  {: k :}   \ kHz
  k 1800 2000 WITHIN IF 1 EXIT THEN  k 3500 4000 WITHIN IF 2 EXIT THEN
  k 5300 5410 WITHIN IF 3 EXIT THEN  k 7000 7300 WITHIN IF 4 EXIT THEN
  k 10100 10150 WITHIN IF 5 EXIT THEN  k 14000 14350 WITHIN IF 6 EXIT THEN
  k 18068 18168 WITHIN IF 7 EXIT THEN  k 21000 21450 WITHIN IF 8 EXIT THEN
  k 24890 24990 WITHIN IF 9 EXIT THEN  k 28000 29700 WITHIN IF 10 EXIT THEN
  k 50000 54000 WITHIN IF 11 EXIT THEN  k 54000 > IF 12 EXIT THEN  0 ;
: BAND$ ( n -- c-addr u )
  CASE 0 OF S" all" ENDOF 1 OF S" 160m" ENDOF 2 OF S" 80m" ENDOF 3 OF S" 60m" ENDOF
    4 OF S" 40m" ENDOF 5 OF S" 30m" ENDOF 6 OF S" 20m" ENDOF 7 OF S" 17m" ENDOF
    8 OF S" 15m" ENDOF 9 OF S" 12m" ENDOF 10 OF S" 10m" ENDOF 11 OF S" 6m" ENDOF
    >R S" VHF+" R> ENDCASE ;
: BAND-COLOR ( n -- color )
  CASE 1 OF BROWN ENDOF 2 OF RED ENDOF 3 OF PINK ENDOF 4 OF ORANGE ENDOF 5 OF YELLOW ENDOF
    6 OF GREEN ENDOF 7 OF CYAN ENDOF 8 OF BLUE ENDOF 9 OF PURPLE ENDOF 10 OF MAGENTA ENDOF
    11 OF WHITE ENDOF >R LIGHT-GRAY R> ENDCASE ;

: NEW-SPOT ( -- addr )   \ room for a spot at the end; the oldest goes when it is full
  #SPOTS MAX-SPOTS = IF 1 SPOT 0 SPOT MAX-SPOTS 1- /SPOT * MOVE  #SPOTS 1- TO #SPOTS THEN
  #SPOTS SPOT DUP /SPOT ERASE  #SPOTS 1+ TO #SPOTS ;
: PLACE-SPOT ( addr -- )   \ its country and where that is, from cty.dat
  DUP 12 + COUNT CTY-FIND 0= IF DROP EXIT THEN
  CTY-NAME COUNT 17 MIN 2 PICK 38 + 18 PLACE-MAX
  CTY-LAT 100E0 F* F>S OVER 8 + W!  CTY-LON 100E0 F* F>S OVER 10 + W!
  DUP 7 + C@ 1 OR SWAP 7 + C! ;

\ ---------------------------------------------------------------- reading spots
\ DX de W1ABC:     14025.0  JA1XYZ       CW 599 TU                      1234Z FN42
\ and the SH/DX form:  14025.0  JA1XYZ      10-Dec-2026 1234Z  CW 599 TU     <W1ABC>
: TIME-TOKEN? ( c-addr u -- mins true | false )   \ 1234Z
  DUP 5 = 0= IF 2DROP FALSE EXIT THEN
  OVER 4 + C@ >UPPER [CHAR] Z <> IF 2DROP FALSE EXIT THEN
  DROP 0 4 0 DO OVER I + C@ DIGIT? 0= IF 2DROP FALSE UNLOOP EXIT THEN SWAP 10 * + LOOP NIP
  DUP 100 / 60 * SWAP 100 MOD +  TRUE ;
0 VALUE SP   \ the spot being filled in
: NOTE-AND-TIME ( c-addr u -- )   \ the rest of a line: the comment, and a time in it
  {: a u | t e :}                         \ where the time starts and ends; t is -1 if none
  -1 TO t
  a u BEGIN NEXT-TOKEN DUP WHILE
    2DUP TIME-TOKEN? IF SP 4 + W!  OVER a - TO t  2DUP + a - TO e THEN 2DROP
  REPEAT 2DROP 2DROP
  t 0< IF a u ELSE a t TRIM DUP 0= IF 2DROP a e + u e - THEN THEN     \ before the time, or after it
  TRIM 31 MIN SP 56 + 32 PLACE-MAX ;
: FREQ-TOKEN ( c-addr u -- hhz true | false )   \ 14025.0 (kHz)
  >FLOAT 0= IF FALSE EXIT THEN  FDUP 100E0 F< IF FDROP FALSE EXIT THEN
  10E0 F* FROUND F>S TRUE ;
: DX-DE? ( c-addr u -- flag )   \ a spot as it comes
  2DUP S" DX de " PREFIX? 0= IF 2DROP FALSE EXIT THEN  6 /STRING
  2DUP [CHAR] : CHAR-AT DUP 0< IF DROP 2DROP FALSE EXIT THEN    ( c-addr u n )
  >R OVER R@ 2SWAP R> 1+ /STRING                              ( by u rest u )
  NEXT-TOKEN FREQ-TOKEN 0= IF 2DROP 2DROP FALSE EXIT THEN >R
  NEXT-TOKEN DUP 0= IF 2DROP 2DROP 2DROP R> DROP FALSE EXIT THEN
  NEW-SPOT TO SP  13 MIN SP 12 + 14 PLACE-MAX  R> DUP SP L!  BAND-OF SP 6 + C!
  2SWAP 11 MIN SP 26 + 12 PLACE-MAX
  NOTE-AND-TIME  SP PLACE-SPOT  TRUE ;
: SHOW-DX? ( c-addr u -- flag )   \ a line of SH/DX: frequency, call, date, time, comment, <spotter>
  2DUP S" -" SEARCH NIP NIP >R 2DUP S" <" SEARCH NIP NIP R> AND 0= IF 2DROP FALSE EXIT THEN
  TRIM NEXT-TOKEN FREQ-TOKEN 0= IF 2DROP FALSE EXIT THEN >R
  NEXT-TOKEN DUP 0= IF 2DROP 2DROP R> DROP FALSE EXIT THEN
  NEW-SPOT TO SP  13 MIN SP 12 + 14 PLACE-MAX  R> DUP SP L!  BAND-OF SP 6 + C!
  2DUP [CHAR] < CHAR-AT DUP 0< 0= IF
    >R 2DUP R@ 1+ /STRING 2DUP [CHAR] > CHAR-AT 0 MAX MIN 11 MIN SP 26 + 12 PLACE-MAX R> MIN
  ELSE DROP THEN
  NEXT-TOKEN 2DROP                          \ the date
  NOTE-AND-TIME  SP PLACE-SPOT  TRUE ;

\ The cluster's other lines, kept to read
20 CONSTANT #TALK   CREATE TALK #TALK 54 * ALLOT   0 VALUE TALK-AT
: TALK-LINE ( i -- c-addr )  TALK-AT + #TALK MOD 54 * TALK + ;   \ 0 is the oldest
: ADD-TALK ( c-addr u -- )  TALK-AT 54 * TALK + 54 PLACE-MAX  TALK-AT 1+ #TALK MOD TO TALK-AT ;
: WRAP-TALK ( c-addr u -- )   \ a long line in pieces as wide as the screen, broken at spaces
  BEGIN DUP 53 > WHILE
    OVER 53 BEGIN 2DUP + C@ BL <> OVER AND WHILE 1- REPEAT NIP  DUP 0= IF DROP 53 THEN
    >R OVER R@ ADD-TALK R> /STRING  DUP IF OVER C@ BL = IF 1 /STRING THEN THEN
  REPEAT ADD-TALK ;

\ ---------------------------------------------------------------- the connection
0 VALUE LOGGED?   0 VALUE CHANGED   0 VALUE SINCE
CREATE CMD-SENT 34 ALLOT
: SEND ( c-addr u -- )  TCP-SEND ?DUP IF WEB-ERROR$ ADD-TALK THEN ;
: CONNECT ( -- )
  TCP-CLOSE  FALSE TO LOGGED?  TICKS TO SINCE
  <$ S" Connecting to " $+ CLUSTER-HOST $+ $> ADD-TALK  TRUE TO CHANGED
  CLUSTER-HOST CLUSTER-PORT TCP-OPEN ?DUP IF WEB-ERROR$ ADD-TALK THEN ;
: LOG-IN ( -- )   \ send the callsign, then ask for the last spots
  LOGGED? IF EXIT THEN  TRUE TO LOGGED?
  MY-CALL DUP 0= IF 2DROP S" Set your callsign in My station" ADD-TALK EXIT THEN SEND
  S" SH/DX 20" SEND ;
: PROMPT? ( c-addr u -- flag )   \ does the cluster want the callsign?
  2DUP S" login" SEARCH NIP NIP >R 2DUP S" call" SEARCH NIP NIP R> OR >R
  S" Call" SEARCH NIP NIP R> OR ;
: HEAR ( -- )   \ take in the lines that have come
  BEGIN TCP-LINE? WHILE
    TRUE TO CHANGED
    2DUP DX-DE? IF 2DROP ELSE 2DUP SHOW-DX? IF 2DROP ELSE
      LOGGED? 0= IF 2DUP PROMPT? TCP-PROMPT? OR IF LOG-IN THEN THEN
      DUP IF WRAP-TALK ELSE 2DROP THEN THEN THEN
  REPEAT
  LOGGED? 0= SOCK AND IF TICKS SINCE - 4000 > IF LOG-IN THEN THEN ;

\ ---------------------------------------------------------------- the screens
0 VALUE VIEW   0 VALUE FILTER   0 VALUE SEL   0 VALUE TOP
0 VALUE HOME?   FVALUES HOME-LAT HOME-LON
: SHOWN? ( i -- flag )  FILTER 0= IF DROP TRUE ELSE S-BAND FILTER = THEN ;
: #SHOWN ( -- n )  0 #SPOTS 0 ?DO I SHOWN? IF 1+ THEN LOOP ;
: NTH-SHOWN ( n -- i | -1 )   \ the nth spot shown, newest first
  #SPOTS 0 ?DO #SPOTS 1- I - DUP SHOWN? IF OVER 0= IF NIP UNLOOP EXIT THEN SWAP 1- SWAP THEN DROP LOOP
  DROP -1 ;
: MINS$ ( n -- c-addr u )  60 /MOD <$ 2 N>$0 $+ 2 N>$0 $+ $> ;
: KHZ$ ( hhz -- c-addr u )  10 /MOD <$ N>$ $+ [CHAR] . $C+ N>$ $+ $> ;
: SPOT-ROW ( ix row sel? -- )
  {: ix row sel :}
  $CLEAR ix S-MINS MINS$ $+ BL $C+ ix S-FREQ KHZ$ 8 $RIGHT BL $C+ ix S-CALL $+ 25 $PAD
  ix S-LAND 13 MIN $+ 39 $PAD ix S-NOTE $+
  sel IF CYAN TEXT-BG ! BLACK ELSE BLACK TEXT-BG ! ix S-BAND BAND-COLOR THEN COLOR
  0 row 53 $AT-FIELD  BLACK TEXT-BG ! ;
: LIST-VIEW ( -- )
  1 22 CLEAR-ROWS  BLACK TEXT-BG !  GRAY COLOR 0 1 S" UTC       kHz Call       Country       Comment" AT-TEXT
  #SHOWN DUP 0= IF DROP GRAY COLOR 0 3 SOCK IF S" Waiting for spots..." ELSE S" Not connected: R connects" THEN
    AT-TEXT EXIT THEN
  1- SEL MIN 0 MAX TO SEL
  SEL TOP < IF SEL TO TOP THEN  SEL TOP 21 + < 0= IF SEL 20 - TO TOP THEN
  21 0 DO TOP I + NTH-SHOWN DUP 0< IF DROP LEAVE THEN  2 I + TOP I + SEL = SPOT-ROW LOOP ;
: WORLD-VIEW ( -- )
  1 22 CLEAR-ROWS  0 14 320 160 MAP-AT  DRAW-WORLD
  #SPOTS 0 ?DO I SHOWN? I S-PLACED? AND IF I S-BAND BAND-COLOR COLOR I S-LAT I S-LON 2 MAP-DOT THEN LOOP
  SEL NTH-SHOWN DUP 0< 0= IF
    HOME? OVER S-PLACED? AND IF YELLOW COLOR HOME-LAT HOME-LON DUP S-LAT DUP S-LON MAP-GC THEN
    DUP S-PLACED? IF WHITE COLOR DUP S-LAT DUP S-LON 3 MAP-DOT THEN
  THEN DROP
  HOME? IF CYAN COLOR HOME-LAT HOME-LON 3 MAP-DOT THEN
  #SHOWN 1- SEL MIN 0 MAX TO SEL
  7 0 DO I NTH-SHOWN DUP 0< IF DROP LEAVE THEN 15 I + I SEL = SPOT-ROW LOOP ;
: TALK-VIEW ( -- )
  1 22 CLEAR-ROWS  BLACK TEXT-BG !  LIGHT-GRAY COLOR
  #TALK 0 DO 0 I 1+ I TALK-LINE COUNT AT-TEXT LOOP ;
: STATUS ( -- )
  BLACK TEXT-BG !  GRAY COLOR
  $CLEAR SOCK IF TCP-OPEN? IF CLUSTER-HOST $+ ELSE S" closed" $+ THEN ELSE S" not connected" $+ THEN
  S"   " $+ #SPOTS N>$ $+ S"  spots  band: " $+ FILTER BAND$ $+  0 23 53 $AT-FIELD ;
: DRAW ( -- )
  S" DX cluster" TITLE-BAR
  VIEW CASE 0 OF LIST-VIEW ENDOF 1 OF WORLD-VIEW ENDOF TALK-VIEW ENDCASE
  STATUS  S" Tab view, B band, Enter spot, C command, R, F1, Esc" KEY-BAR ;
: DETAILS ( -- )   \ the spot chosen
  SEL NTH-SHOWN DUP 0< IF DROP EXIT THEN {: ix :}
  ix S-CALL TEXT-PAGE
  <$ ix S-FREQ KHZ$ $+ S"  kHz  " $+ ix S-BAND BAND$ $+ S"   at " $+ ix S-MINS MINS$ $+ S"  UTC" $+ $> PAGE-LINE
  <$ S" Spotted by " $+ ix S-BY $+ $> PAGE-LINE
  ix S-NOTE PAGE-LINE  S" " PAGE-LINE
  ix S-CALL CTY-FIND IF
    CTY-NAME COUNT PAGE-LINE
    <$ CTY-CONT COUNT $+ S"   CQ zone " $+ CTY-CQ N>$ $+ S"   ITU zone " $+ CTY-ITU N>$ $+ $> PAGE-LINE
    HOME? IF
      <$ S" Beam " $+ HOME-LAT HOME-LON CTY-LAT CTY-LON GC-BEARING 0 F>$ $+ S"  deg, " $+
      HOME-LAT HOME-LON CTY-LAT CTY-LON GC-DIST 0 F>$ $+ S"  km" $+ $> PAGE-LINE THEN
  ELSE S" (not in cty.dat)" PAGE-LINE THEN
  WAIT-PAGE ;
: CLUSTER-HELP ( -- )
  S" DX cluster" TEXT-PAGE
  S" Spots come from a DX cluster over the Internet, by" PAGE-LINE
  S" telnet: set its host and port, and your callsign," PAGE-LINE
  S" in My station. It logs in with your callsign and asks" PAGE-LINE
  S" for the last 20 spots (SH/DX 20)." PAGE-LINE
  S" " PAGE-LINE
  S" Tab: the list, a map (your path to the spot chosen" PAGE-LINE
  S" in yellow) or the cluster's own text. B shows one" PAGE-LINE
  S" band. Enter: a spot's country, zones and heading." PAGE-LINE
  S" C sends the cluster a command, such as SH/DX 20," PAGE-LINE
  S" SET/NOANN or a spot: DX 14025 W1ABC thanks." PAGE-LINE
  S" R connects again. The countries come from cty.dat." PAGE-LINE
  S" " PAGE-LINE
  S" The Reverse Beacon Network's skimmers can be had the" PAGE-LINE
  S" same way: telnet.reversebeacon.net 7000 (CW, RTTY)" PAGE-LINE
  S" or 7001 (FT8), set as the cluster in My station." PAGE-LINE
  WAIT-PAGE ;
: CLUSTER-KEY ( key -- flag )   \ true to leave
  CASE
    K-TAB OF VIEW 1+ 3 MOD TO VIEW ENDOF
    [CHAR] b OF FILTER 1+ 13 MOD TO FILTER 0 TO SEL 0 TO TOP ENDOF
    [CHAR] B OF FILTER 1+ 13 MOD TO FILTER 0 TO SEL 0 TO TOP ENDOF
    K-UP OF SEL 1- 0 MAX TO SEL ENDOF   K-DOWN OF SEL 1+ TO SEL ENDOF
    K-PRIOR OF SEL 20 - 0 MAX TO SEL ENDOF   K-NEXT OF SEL 20 + TO SEL ENDOF
    K-ENTER OF DETAILS ENDOF
    [CHAR] c OF S" A command for the cluster:" ASK-LINE IF SEND ELSE 2DROP THEN ENDOF
    [CHAR] C OF S" A command for the cluster:" ASK-LINE IF SEND ELSE 2DROP THEN ENDOF
    [CHAR] r OF CONNECT ENDOF  [CHAR] R OF CONNECT ENDOF
    K-F1 OF CLUSTER-HELP ENDOF
    K-ESC OF TRUE EXIT ENDOF
  ENDCASE FALSE ;
: DXCLUSTER ( -- )
  APP-SCREEN  STATION-LOAD  MY-QTH DUP TO HOME? IF TO HOME-LON TO HOME-LAT THEN
  0 TO #SPOTS  TALK #TALK 54 * ERASE  0 TO TALK-AT
  0 TO VIEW  0 TO FILTER  0 TO SEL  0 TO TOP
  BLACK FILL-SCREEN  CONNECT  TRUE TO CHANGED
  BEGIN
    HEAR
    CHANGED IF DRAW FALSE TO CHANGED THEN
    INKEY ?DUP IF TRUE TO CHANGED CLUSTER-KEY IF TCP-CLOSE FREE-WORLD END-APP-SCREEN EXIT THEN THEN
    20 MS
  AGAIN ;
