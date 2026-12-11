\ psk.fs -- PSKReporter: who has heard you (or another call) lately, from
\ pskreporter.info on a Pico 2 W: by band, in a list by distance, and on a
\ map. PSKReporter asks for no more than one query every five minutes, so
\ the answer is kept in apps/radio/psk.xml and used until it is that old.
\ A CalcForth radio tool: RADIO, or  INCLUDE apps/radio/psk.fs  then  PSK
\ Keys: U fetch again; C another callsign; W the time (15 minutes to a
\ day); Tab bands, list or map; B band; F1 help; Esc.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/station.fs
REQUIRE apps/lib/text.fs
REQUIRE apps/lib/web.fs
REQUIRE apps/lib/time.fs
REQUIRE apps/lib/worldmap.fs
DECIMAL

\ ---------------------------------------------------------------- reports
\ 40 bytes each: frequency in 100 Hz (32 bits), when (seconds since 1970,
\ 32), band (8), SNR (8, signed), distance in km (16), latitude and
\ longitude in hundredths (16 each), the receiver (counted, 14), its
\ locator (counted, 8)
40 CONSTANT /REP   300 CONSTANT MAX-REPS
0 VALUE REPS   0 VALUE #REPS   0 VALUE RP
: REP ( i -- addr )  /REP * REPS + ;
: SW@ ( addr -- n )  W@ DUP $8000 AND IF $10000 - THEN ;
: R-FREQ ( i -- hhz )  REP L@ ;
: R-WHEN ( i -- secs )  REP 4 + L@ ;
: R-BAND ( i -- n )  REP 8 + C@ ;
: R-SNR ( i -- n )  REP 9 + C@ DUP 127 > IF 256 - THEN ;
: R-KM ( i -- n )  REP 10 + W@ ;
: R-LAT ( i -- ) ( F: -- lat )  REP 12 + SW@ S>F 100E0 F/ ;
: R-LON ( i -- ) ( F: -- lon )  REP 14 + SW@ S>F 100E0 F/ ;
: R-CALL ( i -- c-addr u )  REP 16 + COUNT ;
: R-GRID ( i -- c-addr u )  REP 30 + COUNT ;

: BAND-OF ( hhz -- n )   \ 0 none of these, then 160 m to 6 m, then VHF and up
  10 /  {: k :}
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

\ ---------------------------------------------------------------- reading psk.xml
0 VALUE HOME?   FVALUES HOME-LAT HOME-LON GLAT GLON
CREATE TAG-BUF 520 ALLOT   0 VALUE #TAG-BUF   0 VALUE IN-TAG
: ATTR-N ( tag u name u -- n )   \ a whole-number attribute, or 0
  ATTR IF 0 0 2SWAP OVER C@ [CHAR] - = DUP >R IF 1 /STRING THEN >NUMBER 2DROP D>S R> IF NEGATE THEN
  ELSE 0 THEN ;
: ADD-REPORT ( tag u -- )
  #REPS MAX-REPS < 0= IF 2DROP EXIT THEN
  #REPS REP DUP TO RP /REP ERASE
  2DUP S" receiverCallsign" ATTR IF 13 MIN RP 16 + 14 PLACE-MAX ELSE 2DROP 2DROP EXIT THEN
  2DUP S" frequency" ATTR-N 100 / DUP RP L!  BAND-OF RP 8 + C!
  2DUP S" flowStartSeconds" ATTR-N RP 4 + L!
  2DUP S" sNR" ATTR-N 255 AND RP 9 + C!
  S" receiverLocator" ATTR IF 8 MIN 2DUP RP 30 + 8 PLACE-MAX
    GRID>LATLON IF TO GLON TO GLAT  GLAT 100E0 F* F>S RP 12 + W!  GLON 100E0 F* F>S RP 14 + W!
      HOME? IF HOME-LAT HOME-LON GLAT GLON GC-DIST F>S ELSE 0 THEN RP 10 + W!
    ELSE 0 RP 10 + W! THEN
  THEN
  #REPS 1+ TO #REPS ;
: XML-CHAR ( char -- )   \ pick the receptionReport tags out of the file
  IN-TAG IF
    DUP [CHAR] > = IF DROP FALSE TO IN-TAG
      TAG-BUF #TAG-BUF S" receptionReport " PREFIX? IF TAG-BUF #TAG-BUF ADD-REPORT THEN EXIT THEN
    #TAG-BUF 512 < IF TAG-BUF #TAG-BUF + C! #TAG-BUF 1+ TO #TAG-BUF ELSE DROP THEN EXIT
  THEN
  [CHAR] < = IF TRUE TO IN-TAG 0 TO #TAG-BUF THEN ;
CREATE XML-READ 256 ALLOT
: SORT-REPORTS ( -- )   \ farthest first
  #REPS 1 ?DO
    I REP PAD /REP MOVE  I
    BEGIN DUP 0> IF DUP 1- R-KM PAD 10 + W@ < ELSE FALSE THEN WHILE
      DUP 1- REP OVER REP /REP MOVE 1-
    REPEAT
    PAD SWAP REP /REP MOVE
  LOOP ;
: READ-REPORTS ( -- )
  0 TO #REPS  FALSE TO IN-TAG
  S" apps/radio/psk.xml" R/O OPEN-FILE IF DROP EXIT THEN {: f :}
  BEGIN XML-READ 256 f READ-FILE IF DROP 0 THEN ?DUP WHILE
    XML-READ SWAP BOUNDS ?DO I C@ XML-CHAR LOOP
  REPEAT f CLOSE-FILE DROP  SORT-REPORTS ;

\ ---------------------------------------------------------------- asking
CREATE WHO 16 ALLOT   0 WHO C!   1 VALUE SPAN#   0 VALUE FETCHED   CREATE WHY 82 ALLOT
: SPAN ( -- secs )  SPAN# CASE 0 OF 900 ENDOF 1 OF 3600 ENDOF 2 OF 21600 ENDOF >R 86400 R> ENDCASE ;
: SPAN$ ( -- c-addr u )
  SPAN# CASE 0 OF S" 15 minutes" ENDOF 1 OF S" hour" ENDOF 2 OF S" 6 hours" ENDOF >R S" day" R> ENDCASE ;
: SAVE-STATE ( -- )
  S" apps/radio/psk.cfg" W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  $CLEAR FETCHED N>$ $+ BL $C+ SPAN# N>$ $+ BL $C+ WHO COUNT $+ f $WRITE  f CLOSE-FILE DROP ;
CREATE PSK-LN 82 ALLOT
: LOAD-STATE ( -- )
  0 TO FETCHED
  S" apps/radio/psk.cfg" R/O OPEN-FILE IF DROP EXIT THEN {: f :}
  PSK-LN 80 f READ-LINE 2DROP  f CLOSE-FILE DROP
  PSK-LN SWAP NEXT-TOKEN 0 0 2SWAP >NUMBER 2DROP D>S TO FETCHED
  NEXT-TOKEN 0 0 2SWAP >NUMBER 2DROP D>S 0 MAX 3 MIN TO SPAN#
  TRIM 15 MIN WHO 16 PLACE-MAX ;
: ASK ( -- )   \ fetch the reports, if the last were fetched five minutes ago or more
  0 WHY C!
  WHO C@ 0= IF S" Set your callsign in My station, or press C" WHY 82 PLACE-MAX EXIT THEN
  UNIX-NOW FETCHED - 300 < IF
    <$ S" PSKReporter asks for 5 minutes between queries: " $+ 300 UNIX-NOW FETCHED - - N>$ $+
    S" s" $+ $> WHY 82 PLACE-MAX  READ-REPORTS EXIT THEN
  S" Asking PSKReporter..." NOTE-BAR
  <URL S" https://retrieve.pskreporter.info/query?senderCallsign=" URL+ WHO COUNT URL-ENC+
  S" &flowStartSeconds=-" URL+ SPAN URL-N+ S" &rronly=1&appcontact=CalcForth" URL+
  URL> S" apps/radio/psk.xml" FETCH-FILE ?DUP IF WEB-ERROR$ WHY 82 PLACE-MAX EXIT THEN
  UNIX-NOW TO FETCHED  SAVE-STATE  READ-REPORTS ;

\ ---------------------------------------------------------------- the screens
0 VALUE VIEW   0 VALUE FILTER   0 VALUE SEL   0 VALUE TOP   0 VALUE ORDER
: SHOWN? ( i -- flag )  FILTER 0= IF DROP TRUE ELSE R-BAND FILTER = THEN ;
: #SHOWN ( -- n )  0 #REPS 0 ?DO I SHOWN? IF 1+ THEN LOOP ;
: NTH-SHOWN ( n -- i | -1 )   \ the nth report shown (they are farthest first)
  #REPS 0 ?DO I SHOWN? IF DUP 0= IF DROP I UNLOOP EXIT THEN 1- THEN LOOP DROP -1 ;
: REP-ROW ( ix row sel? -- )
  {: ix row sel :}
  $CLEAR ix R-CALL $+ 11 $PAD ix R-GRID 6 MIN $+ 18 $PAD ix R-KM N>$ 6 $RIGHT S"  km " $+
  ix R-BAND BAND$ $+ 32 $PAD ix R-SNR N>$ 4 $RIGHT S"  dB  " $+ ix R-WHEN AGE$ $+
  sel IF CYAN TEXT-BG ! BLACK ELSE BLACK TEXT-BG ! ix R-BAND BAND-COLOR THEN COLOR
  0 row 53 $AT-FIELD  BLACK TEXT-BG ! ;
: BAND-STATS ( band -- n km )   \ how many heard you on a band, and the farthest
  0 0 #REPS 0 ?DO I R-BAND 3 PICK = IF SWAP 1+ SWAP I R-KM MAX THEN LOOP ROT DROP ;
0 VALUE ROW#
: BANDS-VIEW ( -- )
  1 22 CLEAR-ROWS  BLACK TEXT-BG !  GRAY COLOR 0 2 S" Band   Heard by  Farthest" AT-TEXT
  4 TO ROW#
  13 1 DO I BAND-STATS OVER IF
      I BAND-COLOR COLOR  0 ROW# I BAND$ AT-TEXT
      WHITE COLOR  OVER N>$ 7 ROW# 2SWAP AT-TEXT
      <$ N>$ $+ S"  km" $+ $> 16 ROW# 2SWAP AT-TEXT
      I BAND-COLOR COLOR  168 ROW# 12 * 2 + ROT 2* 150 MIN 1 MAX 8 FILL-RECT
      ROW# 1+ TO ROW#
    ELSE 2DROP THEN
  LOOP
  ROW# 4 = IF GRAY COLOR 0 4 WHY C@ IF WHY COUNT ELSE S" Nobody has reported hearing this call" THEN AT-TEXT THEN ;
: LIST-VIEW ( -- )
  1 22 CLEAR-ROWS  BLACK TEXT-BG !  GRAY COLOR 0 1 S" Heard by   Locator   Distance   Band  SNR   Ago" AT-TEXT
  #SHOWN DUP 0= IF DROP GRAY COLOR 0 3 WHY C@ IF WHY COUNT ELSE S" No reports" THEN AT-TEXT EXIT THEN
  1- SEL MIN 0 MAX TO SEL
  SEL TOP < IF SEL TO TOP THEN  SEL TOP 21 + < 0= IF SEL 20 - TO TOP THEN
  21 0 DO TOP I + NTH-SHOWN DUP 0< IF DROP LEAVE THEN  2 I + TOP I + SEL = REP-ROW LOOP ;
: WORLD-VIEW ( -- )
  1 22 CLEAR-ROWS  0 14 320 160 MAP-AT  DRAW-WORLD
  #REPS 0 ?DO I SHOWN? I R-GRID NIP AND IF I R-BAND BAND-COLOR COLOR I R-LAT I R-LON 2 MAP-DOT THEN LOOP
  HOME? IF CYAN COLOR HOME-LAT HOME-LON 3 MAP-DOT THEN
  7 0 DO I NTH-SHOWN DUP 0< IF DROP LEAVE THEN 15 I + FALSE REP-ROW LOOP ;
: DRAW ( -- )
  <$ S" PSKReporter: " $+ WHO COUNT $+ S" , the last " $+ SPAN$ $+ $> TITLE-BAR
  VIEW CASE 0 OF BANDS-VIEW ENDOF 1 OF LIST-VIEW ENDOF WORLD-VIEW ENDCASE
  BLACK TEXT-BG ! GRAY COLOR
  $CLEAR #REPS N>$ $+ S"  reports   band: " $+ FILTER BAND$ $+
  FETCHED IF S"    fetched " $+ FETCHED AGO+ THEN 0 23 53 $AT-FIELD
  WHY C@ VIEW 0<> AND #SHOWN AND IF ORANGE COLOR 0 22 WHY COUNT 53 MIN AT-TEXT THEN
  S" U update, C call, W time, Tab view, B band, Esc" KEY-BAR ;
: PSK-HELP ( -- )
  S" PSKReporter" TEXT-PAGE
  S" Stations running FT8, CW skimmers and other digital" PAGE-LINE
  S" receivers report what they decode to" PAGE-LINE
  S" pskreporter.info." PAGE-LINE
  S" This shows who has reported your callsign (from My" PAGE-LINE
  S" station), or another (C), over the last 15 minutes," PAGE-LINE
  S" hour, 6 hours or day (W): the bands, then a list by" PAGE-LINE
  S" distance and a map (Tab). B shows one band." PAGE-LINE
  S" " PAGE-LINE
  S" PSKReporter asks programs to wait five minutes" PAGE-LINE
  S" between queries, so U fetches again only after that;" PAGE-LINE
  S" what came last is kept in apps/radio/psk.xml." PAGE-LINE
  WAIT-PAGE ;
: PSK-KEY ( key -- flag )   \ true to leave
  CASE
    K-TAB OF VIEW 1+ 3 MOD TO VIEW ENDOF
    [CHAR] b OF FILTER 1+ 13 MOD TO FILTER 0 TO SEL 0 TO TOP ENDOF
    [CHAR] B OF FILTER 1+ 13 MOD TO FILTER 0 TO SEL 0 TO TOP ENDOF
    [CHAR] u OF ASK ENDOF  [CHAR] U OF ASK ENDOF
    [CHAR] w OF SPAN# 1+ 4 MOD TO SPAN# SAVE-STATE ASK ENDOF
    [CHAR] W OF SPAN# 1+ 4 MOD TO SPAN# SAVE-STATE ASK ENDOF
    [CHAR] c OF S" Callsign:" WHO COUNT 14 ASK-EDIT IF TRIM 15 MIN WHO 16 PLACE-MAX
      WHO COUNT BOUNDS ?DO I C@ >UPPER I C! LOOP 0 TO FETCHED SAVE-STATE ASK ELSE 2DROP THEN ENDOF
    [CHAR] C OF S" Callsign:" WHO COUNT 14 ASK-EDIT IF TRIM 15 MIN WHO 16 PLACE-MAX
      WHO COUNT BOUNDS ?DO I C@ >UPPER I C! LOOP 0 TO FETCHED SAVE-STATE ASK ELSE 2DROP THEN ENDOF
    K-UP OF SEL 1- 0 MAX TO SEL ENDOF   K-DOWN OF SEL 1+ TO SEL ENDOF
    K-PRIOR OF SEL 20 - 0 MAX TO SEL ENDOF   K-NEXT OF SEL 20 + TO SEL ENDOF
    K-F1 OF PSK-HELP ENDOF
    K-ESC OF TRUE EXIT ENDOF
  ENDCASE FALSE ;
: PSK ( -- )
  MAX-REPS /REP * ALLOCATE IF DROP EXIT THEN TO REPS
  APP-SCREEN  STATION-LOAD  MY-QTH DUP TO HOME? IF TO HOME-LON TO HOME-LAT THEN
  0 TO #REPS  0 TO VIEW  0 TO FILTER  0 TO SEL  0 TO TOP
  LOAD-STATE  WHO C@ 0= IF MY-CALL 15 MIN WHO 16 PLACE-MAX THEN
  BLACK FILL-SCREEN  ASK
  BEGIN
    DRAW
    GETKEY PSK-KEY IF REPS FREE DROP FREE-WORLD END-APP-SCREEN EXIT THEN
  AGAIN ;
