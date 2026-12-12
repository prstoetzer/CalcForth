\ quakes.fs -- earthquakes, from the US Geological Survey's feeds on a
\ Pico 2 W: a world map with a ring for each (bigger for stronger, the
\ colour for how deep), and a list, newest or strongest first.
\ A CalcForth World program: WORLD, or  INCLUDE apps/world/quakes.fs  then  QUAKES
\ Keys: U fetch again; F the feed (2.5 and over today, 4.5 this week, the
\ significant ones this month, 2.5 this week); Tab map or list; O order;
\ Up/Down and Enter one quake; F1 help; Esc.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/json.fs
REQUIRE apps/lib/jsonfile.fs
REQUIRE apps/lib/web.fs
REQUIRE apps/lib/time.fs
REQUIRE apps/lib/worldmap.fs
REQUIRE apps/lib/station.fs
DECIMAL

\ ---------------------------------------------------------------- quakes
\ 64 bytes each: when (seconds since 1970, 32 bits), magnitude in tenths
\ (16), depth in km (16), latitude and longitude in hundredths (16 each),
\ 1 if a tsunami is possible (8), the place (counted, 48)
64 CONSTANT /Q   400 CONSTANT MAX-Q
0 VALUE QS   0 VALUE #Q   0 VALUE QP
: Q ( i -- addr )  /Q * QS + ;
: SW@ ( addr -- n )  W@ DUP $8000 AND IF $10000 - THEN ;
: Q-WHEN ( i -- secs )  Q L@ ;
: Q-MAG ( i -- tenths )  Q 4 + SW@ ;
: Q-DEPTH ( i -- km )  Q 6 + SW@ ;
: Q-LAT ( i -- ) ( F: -- lat )  Q 8 + SW@ S>F 100E0 F/ ;
: Q-LON ( i -- ) ( F: -- lon )  Q 10 + SW@ S>F 100E0 F/ ;
: Q-TSUNAMI? ( i -- flag )  Q 12 + C@ 0<> ;
: Q-PLACE ( i -- c-addr u )  Q 14 + COUNT ;

: QUAKE ( c-addr u -- flag )   \ a feature of the GeoJSON
  #Q MAX-Q < 0= IF 2DROP FALSE EXIT THEN
  #Q Q DUP TO QP /Q ERASE
  2DUP S" properties" JSON-KEY 0= IF 2DROP TRUE EXIT THEN
  2DUP S" mag" JSON-KEY IF JSON>F IF 10E0 F* FROUND F>S QP 4 + W! THEN THEN
  2DUP S" time" JSON-KEY IF JSON>F IF 1E3 F/ F>S QP L! THEN THEN
  2DUP S" tsunami" JSON-KEY IF JSON>F IF F0= 0= 1 AND QP 12 + C! THEN THEN
  S" place" JSON-KEY IF PAD 80 JSON$ 47 MIN QP 14 + 48 PLACE-MAX THEN
  S" geometry.coordinates" JSON-PATH 0= IF TRUE EXIT THEN
  2DUP 0 JSON-ITEM IF JSON>F IF 100E0 F* F>S QP 10 + W! THEN THEN
  2DUP 1 JSON-ITEM IF JSON>F IF 100E0 F* F>S QP 8 + W! THEN THEN
  2 JSON-ITEM IF JSON>F IF F>S QP 6 + W! THEN THEN
  #Q 1+ TO #Q  TRUE ;

\ ---------------------------------------------------------------- fetching
0 VALUE FEED#   0 VALUE FETCHED   CREATE WHY 82 ALLOT   0 WHY C!
: FEED$ ( -- c-addr u )   \ the feed's file at USGS
  FEED# CASE 0 OF S" 2.5_day" ENDOF 1 OF S" 4.5_week" ENDOF 2 OF S" significant_month" ENDOF
    >R S" 2.5_week" R> ENDCASE ;
: FEED-NAME ( -- c-addr u )
  FEED# CASE 0 OF S" 2.5 and over, the last day" ENDOF 1 OF S" 4.5 and over, the last week" ENDOF
    2 OF S" significant, the last month" ENDOF >R S" 2.5 and over, the last week" R> ENDCASE ;
0 VALUE ORDER   \ 0 newest first, 1 strongest first
: AFTER? ( i j -- flag )   \ should quake i come after quake j?
  ORDER IF Q-MAG SWAP Q-MAG > ELSE Q-WHEN SWAP Q-WHEN U> THEN ;
: SORT ( -- )   \ an insertion sort, with the spare place after the last
  #Q 1 MAX 1 ?DO   \ (none or one: nothing to sort)
    I Q MAX-Q Q /Q MOVE  I
    BEGIN DUP 0> IF DUP 1- MAX-Q AFTER? ELSE FALSE THEN
    WHILE DUP 1- Q OVER Q /Q MOVE 1- REPEAT
    MAX-Q Q SWAP Q /Q MOVE
  LOOP ;
: READ-QUAKES ( -- )
  0 TO #Q  S" apps/world/quakes.json" 2 ['] QUAKE JSON-EACH-FILE DROP  SORT ;
: FETCH-QUAKES ( -- )
  0 WHY C!  S" Fetching from the USGS..." NOTE-BAR
  NET-READY? 0= IF -322 WEB-ERROR$ WHY 82 PLACE-MAX READ-QUAKES EXIT THEN
  <URL S" https://earthquake.usgs.gov/earthquakes/feed/v1.0/summary/" URL+ FEED$ URL+ S" .geojson" URL+
  URL> S" apps/world/quakes.json" FETCH-FILE ?DUP IF WEB-ERROR$ WHY 82 PLACE-MAX THEN
  UNIX-NOW TO FETCHED  READ-QUAKES ;

\ ---------------------------------------------------------------- the screens
0 VALUE VIEW   0 VALUE SEL   0 VALUE TOP
0 VALUE HOME?   FVALUES HOME-LAT HOME-LON
: DEPTH-COLOR ( km -- color )
  DUP 70 < IF DROP RED EXIT THEN  DUP 300 < IF DROP ORANGE EXIT THEN  DROP YELLOW ;
: MAG$ ( tenths -- c-addr u )  10 /MOD <$ N>$ $+ [CHAR] . $C+ N>$ $+ $> ;
: Q-ROW ( ix row sel? -- )
  {: ix row sel :}
  $CLEAR ix Q-MAG MAG$ 4 $RIGHT BL $C+ <$ ix Q-WHEN AGO+ $> 8 $RIGHT BL $C+ ix Q-PLACE 38 MIN $+
  sel IF CYAN TEXT-BG ! BLACK ELSE BLACK TEXT-BG ! ix Q-DEPTH DEPTH-COLOR THEN COLOR
  0 row 53 $AT-FIELD  BLACK TEXT-BG ! ;
: LIST-VIEW ( -- )
  1 22 CLEAR-ROWS  GRAY COLOR 0 1 S"  Mag  When     Where" AT-TEXT
  #Q 0= IF GRAY COLOR 0 3 WHY C@ IF WHY COUNT ELSE S" No earthquakes in this feed" THEN AT-TEXT EXIT THEN
  #Q 1- SEL MIN 0 MAX TO SEL
  SEL TOP < IF SEL TO TOP THEN  SEL TOP 21 + < 0= IF SEL 20 - TO TOP THEN
  21 0 DO TOP I + #Q < 0= IF LEAVE THEN  TOP I + 2 I + TOP I + SEL = Q-ROW LOOP ;
: QUAKE-DOT ( i -- )   \ a ring as big as the magnitude, coloured by depth
  DUP Q-DEPTH DEPTH-COLOR COLOR  DUP Q-LAT DUP Q-LON LL>XY ROT Q-MAG 10 / 1 MAX CIRCLE ;
: WORLD-VIEW ( -- )
  1 22 CLEAR-ROWS  0 14 320 160 MAP-AT  DRAW-WORLD
  #Q 0 ?DO #Q 1- I - QUAKE-DOT LOOP
  HOME? IF CYAN COLOR HOME-LAT HOME-LON 2 MAP-DOT THEN
  #Q IF #Q 1- SEL MIN 0 MAX TO SEL
    WHITE COLOR SEL Q-LAT SEL Q-LON LL>XY SEL Q-MAG 10 / 4 + CIRCLE THEN
  7 0 DO I #Q < IF I 15 I + I SEL = Q-ROW THEN LOOP ;
: DRAW ( -- )
  <$ S" Earthquakes: " $+ FEED-NAME $+ $> TITLE-BAR
  VIEW IF LIST-VIEW ELSE WORLD-VIEW THEN
  BLACK TEXT-BG ! GRAY COLOR
  $CLEAR #Q N>$ $+ ORDER IF S"   strongest first" ELSE S"   newest first" THEN $+
  FETCHED IF S"   fetched " $+ FETCHED AGO+ THEN
  WHY C@ IF S"   " $+ WHY COUNT $+ THEN  0 23 53 $AT-FIELD
  S" U update, F feed, Tab view, O order, Enter, Esc" KEY-BAR ;
: DEG+ ( F: degrees -- ) ( plus minus -- )   \ add 12.34 N, or S, to the string
  FDUP F0< IF NIP ELSE DROP THEN >R  FABS 2 F>$ $+ BL $C+ R> $C+ ;
: CLAMP ( n lo hi -- n' )  ROT MIN MAX ;
: EPICENTRE ( ix -- )   \ a dot coloured by depth, ringed
  DUP Q-DEPTH DEPTH-COLOR COLOR  DUP Q-LAT Q-LON LL>XY 2DUP 3 FILL-CIRCLE  WHITE COLOR 7 CIRCLE ;
: QUAKE-MAP ( ix -- )   \ the land 40 degrees across around a quake, with the borders
  0 108 320 160 MAP-AT
  DUP Q-LON 10E0 F* F>S 200 -  -1800 1400 CLAMP
  OVER Q-LAT 10E0 F* F>S 100 +  -700 900 CLAMP  400 200 MAP-VIEW
  NAVY COLOR MAP-X MAP-Y MAP-W MAP-H FILL-RECT  DARK-GRAY COLOR 10 DRAW-GRID
  GRAY COLOR S" apps/world/borders.dat" DRAW-FILE  GREEN COLOR S" apps/world/coast.dat" DRAW-FILE
  HOME? IF HOME-LAT HOME-LON LL>XY 2DUP ON-MAP? IF CYAN COLOR 2 FILL-CIRCLE ELSE 2DROP THEN THEN
  EPICENTRE  MAP-WHOLE ;
: DETAILS ( -- )
  #Q 0= IF EXIT THEN  SEL {: ix :}
  <$ S" Magnitude " $+ ix Q-MAG MAG$ $+ $> TEXT-PAGE
  ix Q-PLACE PAGE-LINE
  <$ ix Q-WHEN DUP SECS>DAYS DATE$ $+ BL $C+ HH:MM$ $+ S"  UTC, " $+ ix Q-WHEN AGO+ $> PAGE-LINE
  <$ ix Q-LAT [CHAR] N [CHAR] S DEG+ S"   " $+ ix Q-LON [CHAR] E [CHAR] W DEG+
  S" , " $+ ix Q-DEPTH N>$ $+ S"  km deep" $+ $> PAGE-LINE
  HOME? IF <$ HOME-LAT HOME-LON ix Q-LAT ix Q-LON GC-DIST 0 F>$ $+ S"  km from you" $+ $> PAGE-LINE THEN
  ix Q-TSUNAMI? IF ORANGE COLOR S" A tsunami is possible: see tsunami.gov" PAGE-LINE THEN
  ix QUAKE-MAP  WAIT-PAGE ;
: QUAKES-HELP ( -- )
  S" Earthquakes" TEXT-PAGE
  S" Earthquakes from the US Geological Survey's feeds" PAGE-LINE
  S" (earthquake.usgs.gov), fetched on a Pico 2 W; what" PAGE-LINE
  S" came last is kept in apps/world/quakes.json." PAGE-LINE
  S" " PAGE-LINE
  S" On the map, each is a ring as many pixels across as" PAGE-LINE
  S" its magnitude: red when shallow (under 70 km), orange" PAGE-LINE
  S" to 300 km, yellow deeper. The list is the same," PAGE-LINE
  S" newest or strongest first (O)." PAGE-LINE
  S" " PAGE-LINE
  S" F changes the feed: magnitude 2.5 and over today," PAGE-LINE
  S" 4.5 and over this week, the significant ones this" PAGE-LINE
  S" month, or 2.5 and over this week." PAGE-LINE
  WAIT-PAGE ;
: QUAKES-KEY ( key -- flag )   \ true to leave
  CASE
    K-TAB OF VIEW 0= TO VIEW ENDOF
    [CHAR] u OF FETCH-QUAKES ENDOF  [CHAR] U OF FETCH-QUAKES ENDOF
    [CHAR] f OF FEED# 1+ 4 MOD TO FEED# 0 TO SEL FETCH-QUAKES ENDOF
    [CHAR] F OF FEED# 1+ 4 MOD TO FEED# 0 TO SEL FETCH-QUAKES ENDOF
    [CHAR] o OF ORDER 0= TO ORDER SORT 0 TO SEL ENDOF  [CHAR] O OF ORDER 0= TO ORDER SORT 0 TO SEL ENDOF
    K-UP OF SEL 1- 0 MAX TO SEL ENDOF  K-DOWN OF SEL 1+ TO SEL ENDOF
    K-PRIOR OF SEL 20 - 0 MAX TO SEL ENDOF  K-NEXT OF SEL 20 + TO SEL ENDOF
    K-ENTER OF DETAILS ENDOF
    K-F1 OF QUAKES-HELP ENDOF
    K-ESC OF TRUE EXIT ENDOF
  ENDCASE FALSE ;
: QUAKES ( -- )
  MAX-Q 1+ /Q * ALLOCATE IF DROP EXIT THEN TO QS
  APP-SCREEN  STATION-LOAD  MY-QTH DUP TO HOME? IF TO HOME-LON TO HOME-LAT THEN
  0 TO #Q  0 TO VIEW  0 TO SEL  0 TO TOP  0 TO FETCHED
  BLACK FILL-SCREEN  WIFI? IF FETCH-QUAKES ELSE READ-QUAKES THEN
  BEGIN
    DRAW
    GETKEY QUAKES-KEY IF QS FREE DROP FREE-WORLD END-APP-SCREEN EXIT THEN
  AGAIN ;
