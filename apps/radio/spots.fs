\ spots.fs -- POTA and SOTA: who is on the air from parks (Parks on the
\ Air) and summits (Summits on the Air) now, from their spotting sites, on
\ a Pico 2 W: a list by band and a map of the parks.
\ A CalcForth radio tool: RADIO, or  INCLUDE apps/radio/spots.fs  then  SPOTS
\ Keys: U fetch now (and every 3 minutes); P POTA, SOTA or both; B band;
\ Tab list or map; Up/Down and Enter a spot's details; F1 help; Esc.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/station.fs
REQUIRE apps/lib/json.fs
REQUIRE apps/lib/jsonfile.fs
REQUIRE apps/lib/web.fs
REQUIRE apps/lib/worldmap.fs
DECIMAL

\ ---------------------------------------------------------------- spots
\ 128 bytes each: frequency in 100 Hz (32 bits), minutes of the day (16),
\ band (8), 1 for SOTA (8), latitude and longitude in hundredths (16 each,
\ -32768 if not known), mode (counted, 8), call (counted, 14), reference
\ (counted, 16), name (counted, 40), comment (counted, 36)
128 CONSTANT /SPOT   150 CONSTANT MAX-SPOTS
0 VALUE SPOTS   0 VALUE #SPOTS   0 VALUE SP
: SPOT ( i -- addr )  /SPOT * SPOTS + ;
: SW@ ( addr -- n )  W@ DUP $8000 AND IF $10000 - THEN ;
: S-FREQ ( i -- hhz )  SPOT L@ ;
: S-MINS ( i -- n )  SPOT 4 + W@ ;
: S-BAND ( i -- n )  SPOT 6 + C@ ;
: S-SOTA? ( i -- flag )  SPOT 7 + C@ 0<> ;
: S-PLACED? ( i -- flag )  SPOT 8 + SW@ -32768 <> ;
: S-LAT ( i -- ) ( F: -- lat )  SPOT 8 + SW@ S>F 100E0 F/ ;
: S-LON ( i -- ) ( F: -- lon )  SPOT 10 + SW@ S>F 100E0 F/ ;
: S-MODE ( i -- c-addr u )  SPOT 12 + COUNT ;
: S-CALL ( i -- c-addr u )  SPOT 20 + COUNT ;
: S-REF ( i -- c-addr u )  SPOT 34 + COUNT ;
: S-NAME ( i -- c-addr u )  SPOT 50 + COUNT ;
: S-NOTE ( i -- c-addr u )  SPOT 90 + COUNT ;

: BAND-OF ( hhz -- n )   \ 0 for none of these, then 160 m to 6 m, then VHF and up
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

\ ---------------------------------------------------------------- reading the spots
: STR! ( c-addr u addr size -- )   \ a JSON string into a counted field
  >R >R  PAD 80 JSON$ R> R> PLACE-MAX ;
: FIELD! ( obj u key u addr size -- )   \ a field of a spot, if the object has it
  2>R JSON-KEY IF 2R> STR! ELSE 2R> 2DROP THEN ;
: MINS-OF ( c-addr u -- n )   \ the minutes of the day of 2026-12-10T05:01:23
  DUP 16 < IF 2DROP 0 EXIT THEN
  DROP 11 + DUP 2 0 0 2SWAP >NUMBER 2DROP D>S 60 *  SWAP 3 + 2 0 0 2SWAP >NUMBER 2DROP D>S + ;
: NEW-SPOT ( -- flag )
  #SPOTS MAX-SPOTS < 0= IF FALSE EXIT THEN
  #SPOTS SPOT DUP TO SP /SPOT ERASE  -32768 SP 8 + W!  #SPOTS 1+ TO #SPOTS  TRUE ;
: SET-FREQ ( F: hz -- )  100E0 F/ FROUND F>S DUP SP L!  BAND-OF SP 6 + C! ;
: POTA-SPOT ( c-addr u -- flag )
  NEW-SPOT 0= IF 2DROP FALSE EXIT THEN
  2DUP S" frequency" JSON-KEY IF PAD 20 JSON$ >FLOAT IF 1E3 F* SET-FREQ THEN THEN   \ kHz, as text
  2DUP S" spotTime" JSON-KEY IF PAD 30 JSON$ MINS-OF SP 4 + W! THEN
  2DUP S" mode" SP 12 + 8 FIELD!   2DUP S" activator" SP 20 + 14 FIELD!
  2DUP S" reference" SP 34 + 16 FIELD!  2DUP S" name" SP 50 + 40 FIELD!
  2DUP S" comments" SP 90 + 36 FIELD!
  2DUP S" latitude" JSON-KEY IF JSON>F IF 100E0 F* F>S SP 8 + W! THEN THEN
  S" longitude" JSON-KEY IF JSON>F IF 100E0 F* F>S SP 10 + W! THEN THEN
  SP 8 + SW@ -32768 <> SP 10 + W@ 0= AND IF -32768 SP 8 + W! THEN
  TRUE ;
: SOTA-SPOT ( c-addr u -- flag )
  NEW-SPOT 0= IF 2DROP FALSE EXIT THEN  1 SP 7 + C!
  2DUP S" frequency" JSON-KEY IF PAD 20 JSON$ >FLOAT IF 1E6 F* SET-FREQ THEN THEN   \ MHz, as text
  2DUP S" timeStamp" JSON-KEY IF PAD 30 JSON$ MINS-OF SP 4 + W! THEN
  2DUP S" mode" SP 12 + 8 FIELD!   2DUP S" activatorCallsign" SP 20 + 14 FIELD!
  2DUP S" associationCode" JSON-KEY IF PAD 20 JSON$ SP 34 + 16 PLACE-MAX THEN
  [CHAR] / SP 34 + COUNT + C!  SP 34 + C@ 1+ SP 34 + C!
  2DUP S" summitCode" JSON-KEY IF PAD 20 JSON$ SP 34 + COUNT + SWAP DUP >R MOVE
    SP 34 + C@ R> + 15 MIN SP 34 + C! THEN
  2DUP S" summitDetails" SP 50 + 40 FIELD!
  S" comments" SP 90 + 36 FIELD!
  SP 12 + COUNT BOUNDS ?DO I C@ >UPPER I C! LOOP
  TRUE ;

\ ---------------------------------------------------------------- fetching
0 VALUE PROGRAMS   \ 0 both, 1 POTA, 2 SOTA
0 VALUE LAST-FETCH   CREATE WHY 82 ALLOT   0 WHY C!
: GET ( url u xt -- )   \ fetch spots through a file, adding each with xt
  >R S" apps/radio/spots.tmp" FETCH-FILE ?DUP IF WEB-ERROR$ WHY 82 PLACE-MAX R> DROP EXIT THEN
  S" apps/radio/spots.tmp" 1 R> JSON-EACH-FILE DROP  S" apps/radio/spots.tmp" DELETE-FILE DROP ;
: SORT ( -- )   \ newest first, by the time (an insertion sort: there are few)
  #SPOTS 1 ?DO
    I SPOT PAD /SPOT MOVE  I
    BEGIN DUP 0> IF DUP 1- S-MINS PAD 4 + W@ < ELSE FALSE THEN WHILE
      DUP 1- SPOT OVER SPOT /SPOT MOVE 1-
    REPEAT
    PAD SWAP SPOT /SPOT MOVE
  LOOP ;
: FETCH-SPOTS ( -- )
  S" Fetching spots..." NOTE-BAR  0 WHY C!
  NET-READY? 0= IF -322 WEB-ERROR$ WHY 82 PLACE-MAX TICKS TO LAST-FETCH EXIT THEN
  0 TO #SPOTS
  PROGRAMS 2 <> IF S" https://api.pota.app/spot/activator" ['] POTA-SPOT GET THEN
  PROGRAMS 1 <> IF S" https://api2.sota.org.uk/api/spots/50/all" ['] SOTA-SPOT GET THEN
  SORT  TICKS TO LAST-FETCH ;

\ ---------------------------------------------------------------- the screens
0 VALUE VIEW   0 VALUE FILTER   0 VALUE SEL   0 VALUE TOP
0 VALUE HOME?   FVALUES HOME-LAT HOME-LON
: SHOWN? ( i -- flag )  FILTER 0= IF DROP TRUE ELSE S-BAND FILTER = THEN ;
: #SHOWN ( -- n )  0 #SPOTS 0 ?DO I SHOWN? IF 1+ THEN LOOP ;
: NTH-SHOWN ( n -- i | -1 )
  #SPOTS 0 ?DO I SHOWN? IF DUP 0= IF DROP I UNLOOP EXIT THEN 1- THEN LOOP DROP -1 ;
: MINS$ ( n -- c-addr u )  60 /MOD <$ 2 N>$0 $+ 2 N>$0 $+ $> ;
: KHZ$ ( hhz -- c-addr u )  10 /MOD <$ N>$ $+ [CHAR] . $C+ N>$ $+ $> ;
: SPOT-ROW ( ix row sel? -- )
  {: ix row sel :}
  $CLEAR ix S-MINS MINS$ $+ BL $C+ ix S-FREQ KHZ$ 8 $RIGHT BL $C+ ix S-MODE 4 MIN $+ 18 $PAD
  ix S-CALL $+ 29 $PAD ix S-REF $+ BL $C+ ix S-NAME $+
  sel IF CYAN TEXT-BG ! BLACK ELSE BLACK TEXT-BG ! ix S-BAND BAND-COLOR THEN COLOR
  0 row 53 $AT-FIELD  BLACK TEXT-BG ! ;
: LIST-VIEW ( -- )
  1 22 CLEAR-ROWS  GRAY COLOR 0 1 S" UTC       kHz Mode Call       Park or summit" AT-TEXT
  #SHOWN DUP 0= IF DROP GRAY COLOR 0 3 WHY C@ IF WHY COUNT ELSE S" No spots" THEN AT-TEXT EXIT THEN
  1- SEL MIN 0 MAX TO SEL
  SEL TOP < IF SEL TO TOP THEN  SEL TOP 21 + < 0= IF SEL 20 - TO TOP THEN
  21 0 DO TOP I + NTH-SHOWN DUP 0< IF DROP LEAVE THEN  2 I + TOP I + SEL = SPOT-ROW LOOP ;
: WORLD-VIEW ( -- )
  1 22 CLEAR-ROWS  0 14 320 160 MAP-AT  DRAW-WORLD
  #SPOTS 0 ?DO I SHOWN? I S-PLACED? AND IF I S-BAND BAND-COLOR COLOR I S-LAT I S-LON 2 MAP-DOT THEN LOOP
  HOME? IF CYAN COLOR HOME-LAT HOME-LON 3 MAP-DOT THEN
  SEL NTH-SHOWN DUP 0< 0= IF DUP S-PLACED? IF WHITE COLOR DUP S-LAT DUP S-LON 3 MAP-DOT THEN THEN DROP
  #SHOWN 1- SEL MIN 0 MAX TO SEL
  7 0 DO I NTH-SHOWN DUP 0< IF DROP LEAVE THEN 15 I + I SEL = SPOT-ROW LOOP
  GRAY COLOR 0 22 S" (SOTA spots have no place to show)" AT-TEXT ;
: STATUS ( -- )
  BLACK TEXT-BG ! GRAY COLOR
  $CLEAR PROGRAMS CASE 0 OF S" POTA and SOTA" ENDOF 1 OF S" POTA" ENDOF >R S" SOTA" R> ENDCASE $+
  S" : " $+ #SPOTS N>$ $+ S"  spots   band: " $+ FILTER BAND$ $+  0 23 53 $AT-FIELD ;
: DRAW ( -- )
  S" POTA and SOTA spots" TITLE-BAR
  VIEW IF WORLD-VIEW ELSE LIST-VIEW THEN
  STATUS  S" U update, P program, B band, Tab map, Enter, Esc" KEY-BAR ;
: DETAILS ( -- )
  SEL NTH-SHOWN DUP 0< IF DROP EXIT THEN {: ix :}
  ix S-CALL TEXT-PAGE
  <$ ix S-SOTA? IF S" SOTA " ELSE S" POTA " THEN $+ ix S-REF $+ $> PAGE-LINE
  ix S-NAME PAGE-LINE  S" " PAGE-LINE
  <$ ix S-FREQ KHZ$ $+ S"  kHz  " $+ ix S-MODE $+ S"   spotted at " $+ ix S-MINS MINS$ $+ S"  UTC" $+ $>
  PAGE-LINE
  ix S-NOTE DUP IF PAGE-LINE ELSE 2DROP THEN
  HOME? ix S-PLACED? AND IF
    <$ S" Beam " $+ HOME-LAT HOME-LON ix S-LAT ix S-LON GC-BEARING 0 F>$ $+ S"  deg, " $+
    HOME-LAT HOME-LON ix S-LAT ix S-LON GC-DIST 0 F>$ $+ S"  km" $+ $> PAGE-LINE THEN
  WAIT-PAGE ;
: SPOTS-HELP ( -- )
  S" POTA and SOTA spots" TEXT-PAGE
  S" Spots of activators in parks (pota.app) and on" PAGE-LINE
  S" summits (sotawatch), newest first, fetched on a" PAGE-LINE
  S" Pico 2 W when it starts, on U and every 3 minutes." PAGE-LINE
  S" " PAGE-LINE
  S" P: POTA, SOTA or both. B: one band. Tab: a map of" PAGE-LINE
  S" the parks (POTA gives where they are; SOTA does" PAGE-LINE
  S" not). Enter: a spot's details, with the heading and" PAGE-LINE
  S" distance from your grid square (My station)." PAGE-LINE
  S" " PAGE-LINE
  S" To log a park or summit to park QSO, type its" PAGE-LINE
  S" reference into the Ref field of the logbook." PAGE-LINE
  WAIT-PAGE ;
: SPOTS-KEY ( key -- flag )   \ true to leave
  CASE
    K-TAB OF VIEW 0= TO VIEW ENDOF
    [CHAR] b OF FILTER 1+ 13 MOD TO FILTER 0 TO SEL 0 TO TOP ENDOF
    [CHAR] B OF FILTER 1+ 13 MOD TO FILTER 0 TO SEL 0 TO TOP ENDOF
    [CHAR] p OF PROGRAMS 1+ 3 MOD TO PROGRAMS FETCH-SPOTS ENDOF
    [CHAR] P OF PROGRAMS 1+ 3 MOD TO PROGRAMS FETCH-SPOTS ENDOF
    [CHAR] u OF FETCH-SPOTS ENDOF  [CHAR] U OF FETCH-SPOTS ENDOF
    K-UP OF SEL 1- 0 MAX TO SEL ENDOF   K-DOWN OF SEL 1+ TO SEL ENDOF
    K-PRIOR OF SEL 20 - 0 MAX TO SEL ENDOF   K-NEXT OF SEL 20 + TO SEL ENDOF
    K-ENTER OF DETAILS ENDOF
    K-F1 OF SPOTS-HELP ENDOF
    K-ESC OF TRUE EXIT ENDOF
  ENDCASE FALSE ;
: SPOTS ( -- )
  MAX-SPOTS /SPOT * ALLOCATE IF DROP EXIT THEN TO SPOTS
  APP-SCREEN  STATION-LOAD  MY-QTH DUP TO HOME? IF TO HOME-LON TO HOME-LAT THEN
  0 TO #SPOTS  0 TO VIEW  0 TO FILTER  0 TO SEL  0 TO TOP
  BLACK FILL-SCREEN  FETCH-SPOTS  DRAW
  BEGIN
    INKEY ?DUP IF SPOTS-KEY IF SPOTS FREE DROP FREE-WORLD END-APP-SCREEN EXIT THEN DRAW THEN
    TICKS LAST-FETCH - 180000 > IF FETCH-SPOTS DRAW THEN
    20 MS
  AGAIN ;
