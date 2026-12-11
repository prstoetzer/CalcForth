\ clocks.fs -- clocks for cities around the world, on a map that shows
\ where it is day and where it is night.
\   INCLUDE apps/world/clocks.fs   then   CLOCKS
\ Up and Down choose a city, whose time is shown big; A adds a city from a
\ list of over 500, D takes the chosen one off; Esc leaves. The cities are
\ kept in apps/world/clocks.txt. The first line, Here, is the PicoCalc's
\ own time: set its time zone with TZ (and the clock with SET-TIME, unless
\ a Pico 2 W sets it from the Internet). The grid square in My station (or
\ else SatTrack's location) puts Here on the map.
\ The time zones' rules are those of the tz database (2026f) for the year
\ ahead; a country that changes its rules later will be wrong after that.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/time.fs
REQUIRE apps/lib/segment.fs
REQUIRE apps/lib/worldmap.fs
REQUIRE apps/lib/maidenhead.fs
REQUIRE apps/lib/station.fs
DECIMAL

\ ---------------------------------------------------------------- the cities

16 CONSTANT #CITY-MAX   100 CONSTANT /CITY
CREATE CITIES #CITY-MAX /CITY * ALLOT   0 VALUE #CITIES   \ lines as in cities.dat
: CITY ( i -- c-addr u )  /CITY * CITIES + COUNT ;   \ i from 0
: FIELD ( c-addr u n -- c-addr' u' )   \ the nth part (from 0) of a line with | between
  0 ?DO  BEGIN DUP IF OVER C@ [CHAR] | <> ELSE FALSE THEN WHILE 1 /STRING REPEAT  DUP IF 1 /STRING THEN  LOOP
  2DUP BEGIN DUP IF OVER C@ [CHAR] | <> ELSE FALSE THEN WHILE 1 /STRING REPEAT NIP - ;
: FIELD>F ( c-addr u n -- ) ( F: -- r )  FIELD >FLOAT 0= IF 0E0 THEN ;
: CITY+ ( c-addr u -- )   \ a line to the end of the list
  #CITIES #CITY-MAX < IF #CITIES /CITY * CITIES + /CITY PLACE-MAX  #CITIES 1+ TO #CITIES ELSE 2DROP THEN ;
CREATE CLOCKS-FILE 32 ALLOT   S" apps/world/clocks.txt" CLOCKS-FILE PLACE
CREATE CITIES-FILE 32 ALLOT   S" apps/world/cities.dat" CITIES-FILE PLACE
CREATE LINE-IN 130 ALLOT
: SAVE-CLOCKS ( -- )
  CLOCKS-FILE COUNT W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  #CITIES 0 ?DO I CITY f WRITE-LINE DROP LOOP  f CLOSE-FILE DROP ;
: DEFAULT-CITIES ( -- )
  S" Los Angeles|United States|34.05|-118.24|PST8PDT,M3.2.0,M11.1.0" CITY+
  S" New York|United States|40.71|-74.01|EST5EDT,M3.2.0,M11.1.0" CITY+
  S" London|Britain (UK)|51.51|-0.13|GMT0BST,M3.5.0/1,M10.5.0" CITY+
  S" Paris|France|48.87|2.33|CET-1CEST,M3.5.0,M10.5.0/3" CITY+
  S" Moscow|Russia|55.76|37.62|MSK-3" CITY+
  S" Dubai|United Arab Emirates|25.30|55.30|<+04>-4" CITY+
  S" Kolkata|India|22.53|88.37|IST-5:30" CITY+
  S" Shanghai|China|31.23|121.47|CST-8" CITY+
  S" Tokyo|Japan|35.65|139.74|JST-9" CITY+
  S" Sydney|Australia|-33.87|151.22|AEST-10AEDT,M10.1.0,M4.1.0/3" CITY+
  S" Auckland|New Zealand|-36.87|174.77|NZST-12NZDT,M9.5.0,M4.1.0/3" CITY+ ;
: LOAD-CLOCKS ( -- )
  0 TO #CITIES
  CLOCKS-FILE COUNT R/O OPEN-FILE IF DROP DEFAULT-CITIES EXIT THEN {: f :}
  BEGIN LINE-IN 128 f READ-LINE 0= AND WHILE
    LINE-IN SWAP TRIM DUP IF CITY+ ELSE 2DROP THEN
  REPEAT DROP  f CLOSE-FILE DROP ;

\ ---------------------------------------------------------------- times

0 VALUE NOW-UTC     \ seconds since 1970, UTC, for this second's drawing
0 VALUE HERE?       \ is where we are known?
FVALUES HERE-LAT HERE-LON SUN-LAT SUN-LON
0 VALUE CHOSEN-CITY   \ 0 is Here, 1 the first city
: #ROWS ( -- n )  #CITIES 1+ ;
: LOCAL-OF ( i -- secs )   \ the time now where row i is
  ?DUP 0= IF NOW-UTC TIMEZONE@ 60 * + EXIT THEN
  1- CITY 4 FIELD NOW-UTC -ROT TZ-LOCAL ;
: ABBR-OF ( i -- c-addr u )   \ the time zone's short name (after LOCAL-OF), if it has one
  IF TZ-ABBR DUP IF OVER C@ DUP [CHAR] + = SWAP [CHAR] - = OR IF DROP 0 THEN THEN ELSE S" " THEN ;
: NAME-OF ( i -- c-addr u )  ?DUP IF 1- CITY 0 FIELD ELSE S" Here" THEN ;
: WHERE-OF ( i -- flag ) ( F: -- lat lon | )   \ where row i is, if known
  ?DUP 0= IF HERE? DUP IF HERE-LAT HERE-LON THEN EXIT THEN
  1- CITY 2DUP 2 FIELD>F 3 FIELD>F TRUE ;
: SUN-NOW ( -- )   \ where the Sun is overhead
  CLOCK-JD FDUP SUN-ECI 3 FPICK SUBPOINT FDROP TO SUN-LON TO SUN-LAT FDROP ;
: DAY? ( -- flag ) ( F: lat lon -- )   \ is the Sun up there?
  SUN-LON F- DEG2RAD F* FCOS  FSWAP DEG2RAD F* FDUP FCOS FSWAP FSIN   ( F: cosH cos-lat sin-lat )
  SUN-LAT DEG2RAD F* FDUP FSIN FROT F*  FSWAP FCOS FROT F* FROT F* F+ F0> ;
: HMS$ ( secs -- c-addr u )   \ 14:05:33
  <$ SECS>TIME 2 N>$0 $+ [CHAR] : $C+ 2 N>$0 $+ [CHAR] : $C+ 2 N>$0 $+ $> ;
: AHEAD$ ( secs -- c-addr u )   \ how far ahead of Here: +5, -3:30, 0
  <$ DUP 0< IF [CHAR] - ELSE [CHAR] + THEN $C+
  ABS 30 + 60 / 60 /MOD N>$ $+ ?DUP IF [CHAR] : $C+ 2 N>$0 $+ THEN $> ;

\ ---------------------------------------------------------------- the screen
\ Row 0 the title; the chosen city's time big, then its name and zone on
\ row 4; the map from y 62 to 221; the list on rows 19-24

62 CONSTANT MAP-TOP   19 CONSTANT LIST-ROW1   6 CONSTANT LIST-SHOWN
0 VALUE LIST-FIRST
: SUN-ICON ( x y -- )  YELLOW COLOR 3 FILL-CIRCLE ;
: MOON-ICON ( x y -- )  2DUP LIGHT-GRAY COLOR 3 FILL-CIRCLE  SWAP 2 + SWAP 1- TEXT-BG @ COLOR 3 FILL-CIRCLE ;
: DRAW-TITLE ( -- )
  $CLEAR S" World clock" $+
  CLOCK-SET? 0= IF S"   (the clock is not set)" $+ THEN  $@ TITLE-BAR
  NAVY TEXT-BG ! WHITE COLOR  0 LOCAL-OF SECS>DAYS DATE$  53 OVER - 0 2SWAP AT-TEXT  BLACK TEXT-BG ! ;
: DRAW-BIG ( -- )   \ the chosen city's time, big
  CHOSEN-CITY LOCAL-OF HMS$ {: a u :}
  BLACK COLOR 0 12 320 36 FILL-RECT   \ down to the name, on row 4, and not over it
  26 32 5 6 SEG-SIZE  YELLOW COLOR  a u  320 a u SEG-WIDTH - 2/  14 SEG-TEXT DROP ;
: DRAW-NAME ( -- )   \ the chosen city: where, which day, which zone
  CHOSEN-CITY LOCAL-OF {: t :}
  $CLEAR CHOSEN-CITY NAME-OF $+
  CHOSEN-CITY IF S" , " $+ CHOSEN-CITY 1- CITY 1 FIELD $+ THEN
  S"   " $+ t SECS>DAYS DAY-MONTH$ $+  S"   " $+
  CHOSEN-CITY ABBR-OF ?DUP IF $+ S"  " $+ ELSE DROP THEN
  t NOW-UTC - UTC-OFFSET$ $+
  BLACK TEXT-BG ! WHITE COLOR  0 4 53 $AT-FIELD ;
: CITY-DOT ( i -- )   \ a city on the map: yellow by day, grey by night
  WHERE-OF 0= IF EXIT THEN
  FOVER FOVER DAY? IF YELLOW ELSE LIGHT-GRAY THEN COLOR 2 MAP-DOT ;
: LABEL ( i -- )   \ the chosen city, ringed and named
  DUP WHERE-OF 0= IF DROP EXIT THEN LL>XY {: i x y :}
  WHITE COLOR x y 5 CIRCLE
  i NAME-OF {: a u :}
  x 8 + u 6 * + 318 > IF x 8 - u 6 * - ELSE x 8 + THEN  y 12 - MAP-TOP MAX
  BLACK TEXT-BG ! WHITE COLOR  a u XY-TEXT ;
: DRAW-MAP ( -- )
  0 MAP-TOP 320 160 MAP-AT MAP-WHOLE
  NAVY COLOR MAP-X MAP-Y MAP-W MAP-H FILL-RECT
  0 0 56 RGB COLOR CLOCK-JD MAP-DARK
  DARK-GRAY COLOR 30 DRAW-GRID  DARK-GREEN COLOR DRAW-COAST
  #ROWS 0 DO I CITY-DOT LOOP
  CHOSEN-CITY LABEL ;
: ROW-ICON ( i row -- )   \ the Sun by day or the Moon by night, if we know where
  OVER WHERE-OF 0= IF 2DROP EXIT THEN
  12 * 6 + 311 SWAP {: i x y :}
  i CHOSEN-CITY = IF BLACK COLOR x y 5 FILL-CIRCLE THEN  BLACK TEXT-BG !   \ on a cyan row, a black badge
  DAY? x y ROT IF SUN-ICON ELSE MOON-ICON THEN ;
: LIST-LINE ( i -- )   \ row i of the list, if it is on the screen
  DUP LIST-FIRST - DUP 0 LIST-SHOWN WITHIN 0= IF 2DROP EXIT THEN LIST-ROW1 + {: i row | t :}
  i LOCAL-OF TO t
  i CHOSEN-CITY = HILITE
  $CLEAR S"  " $+ i NAME-OF 20 MIN $+ 22 $PAD
  t SECS>DAYS WEEKDAY DAY$ $+ BL $C+ t HH:MM$ $+ S"   " $+
  i ABBR-OF 7 MIN $+ 39 $PAD
  i IF t 0 LOCAL-OF - AHEAD$ $+ THEN
  0 row 53 $AT-FIELD
  i row ROW-ICON  BLACK TEXT-BG ! ;
: DRAW-LIST ( -- )
  LIST-ROW1 24 CLEAR-ROWS  #ROWS 0 DO I LIST-LINE LOOP ;
: KEYS ( -- )  S" Up/Down choose, A add a city, D take it off, Esc" KEY-BAR ;
: CLOCK-SCREEN ( -- )
  UNIX-NOW TO NOW-UTC  SUN-NOW
  BLACK FILL-SCREEN  DRAW-TITLE DRAW-BIG DRAW-NAME DRAW-MAP DRAW-LIST KEYS ;

\ ---------------------------------------------------------------- adding a city

60 CONSTANT #MATCH-MAX
0 VALUE MATCHES   0 VALUE #MATCHES
: MATCH ( i -- c-addr u )  /CITY * MATCHES + COUNT ;
: HAS? ( c-addr u c-addr2 u2 -- flag )   \ is the second in the first, in either case?
  {: a u b v :}
  u v - 1+ 0 MAX 0 ?DO a I + u I - b v PREFIX? IF TRUE UNLOOP EXIT THEN LOOP FALSE ;
: FIND-CITIES ( c-addr u -- )   \ the lines of cities.dat with this in a city's or a country's name
  {: a u :}  0 TO #MATCHES
  CITIES-FILE COUNT R/O OPEN-FILE IF DROP EXIT THEN {: f :}
  BEGIN #MATCHES #MATCH-MAX < IF LINE-IN 128 f READ-LINE 0= AND ELSE 0 FALSE THEN WHILE
    LINE-IN SWAP
    2DUP 0 FIELD a u HAS? >R  2DUP 1 FIELD a u HAS? R> OR
    IF #MATCHES /CITY * MATCHES + /CITY PLACE-MAX  #MATCHES 1+ TO #MATCHES ELSE 2DROP THEN
  REPEAT DROP  f CLOSE-FILE DROP ;
: MATCH-ROW ( i row -- )
  {: i row :}
  i MATCH {: a u :}
  $CLEAR S"  " $+ a u 0 FIELD $+ S" , " $+ a u 1 FIELD $+ 38 $PAD
  NOW-UTC a u 4 FIELD TZ-LOCAL NOW-UTC - UTC-OFFSET$ $+
  0 row 53 $AT-FIELD ;
: ADD-CITY ( -- )
  #CITIES #CITY-MAX = IF S" There are 16 cities: take one off first -- any key" NOTE-BAR GETKEY DROP EXIT THEN
  S" Add which city? (part of its name or its country's)" ASK-LINE 0= IF 2DROP EXIT THEN
  TRIM DUP 0= IF 2DROP EXIT THEN
  #MATCH-MAX /CITY * ALLOCATE IF DROP 2DROP EXIT THEN TO MATCHES
  FIND-CITIES
  #MATCHES IF
    BLACK FILL-SCREEN  S" Add a city" TITLE-BAR  S" Up/Down choose, Enter adds it, Esc not" KEY-BAR
    0 TO LIST-TOP  1 TO LIST-H  2 TO LIST-ROW  21 TO LIST-ROWS
    #MATCHES 0 ['] MATCH-ROW LIST-PICK
    K-ENTER = IF MATCH CITY+  SAVE-CLOCKS  #ROWS 1- TO CHOSEN-CITY ELSE DROP THEN
  ELSE S" No city has that in its name -- any key" NOTE-BAR GETKEY DROP THEN
  MATCHES FREE DROP ;
: DROP-CITY ( -- )   \ take the chosen city off the list
  CHOSEN-CITY 0= IF EXIT THEN
  CHOSEN-CITY CITIES OVER /CITY * + SWAP 1- /CITY * CITIES + #CITIES CHOSEN-CITY - /CITY * MOVE
  #CITIES 1- TO #CITIES  CHOSEN-CITY #CITIES MIN TO CHOSEN-CITY  SAVE-CLOCKS ;

\ ---------------------------------------------------------------- the clock

: SHOW-CHOSEN ( -- )   \ the list scrolled to the chosen city
  CHOSEN-CITY LIST-FIRST < IF CHOSEN-CITY TO LIST-FIRST THEN
  CHOSEN-CITY LIST-FIRST LIST-SHOWN + < 0= IF CHOSEN-CITY LIST-SHOWN - 1+ TO LIST-FIRST THEN ;
: CHOOSE ( n -- )   \ another city, n rows on
  CHOSEN-CITY + 0 MAX #ROWS 1- MIN TO CHOSEN-CITY  SHOW-CHOSEN
  DRAW-BIG DRAW-NAME DRAW-MAP DRAW-LIST ;
VARIABLE LAST-SECOND   VARIABLE LAST-MINUTE
: TICK ( -- )   \ each second the big time, each minute the list, every ten the map
  UNIX-NOW DUP LAST-SECOND @ = IF DROP EXIT THEN
  DUP LAST-SECOND !  TO NOW-UTC
  DRAW-BIG
  NOW-UTC 60 / DUP LAST-MINUTE @ = IF DROP EXIT THEN  LAST-MINUTE !
  SUN-NOW DRAW-TITLE DRAW-NAME DRAW-LIST
  NOW-UTC 60 / 10 MOD 0= IF DRAW-MAP THEN ;
: CLOCK-KEY ( -- key )
  BEGIN INKEY ?DUP 0= WHILE TICK 20 MS REPEAT ;
: CLOCKS ( -- )
  LOAD-CLOCKS  0 TO CHOSEN-CITY 0 TO LIST-FIRST
  STATION-LOAD  MY-QTH DUP TO HERE? IF TO HERE-LON TO HERE-LAT THEN
  APP-SCREEN
  BEGIN
    CLOCK-SCREEN  UNIX-NOW LAST-SECOND !  UNIX-NOW 60 / LAST-MINUTE !
    BEGIN
      CLOCK-KEY CASE
        K-UP OF -1 CHOOSE FALSE ENDOF
        K-DOWN OF 1 CHOOSE FALSE ENDOF
        K-PRIOR OF LIST-SHOWN NEGATE CHOOSE FALSE ENDOF
        K-NEXT OF LIST-SHOWN CHOOSE FALSE ENDOF
        [CHAR] A OF ADD-CITY TRUE ENDOF      [CHAR] a OF ADD-CITY TRUE ENDOF
        [CHAR] D OF DROP-CITY TRUE ENDOF     [CHAR] d OF DROP-CITY TRUE ENDOF
        K-DELETE OF DROP-CITY TRUE ENDOF
        K-ESC OF END-APP-SCREEN EXIT ENDOF
        FALSE SWAP
      ENDCASE
    UNTIL
    SHOW-CHOSEN
  AGAIN ;
