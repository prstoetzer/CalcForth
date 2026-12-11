\ atlas.fs -- a map of the world's countries and territories, with their
\ capitals and a page of facts about each.
\   INCLUDE apps/world/atlas.fs   then   ATLAS
\ The arrows go from one country to the next in that direction; + and -
\ (or Z and X) zoom in and out; Enter shows the country's facts; F finds a
\ country by name and L lists them all; Esc leaves.
\ The facts come from the CIA World Factbook (public domain) as it was last
\ published, early in 2026: most figures are estimates for 2024 or 2025.
\ The borders and coastline are Natural Earth's (public domain). The data
\ files are made by tools/world-data.py.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/time.fs
REQUIRE apps/lib/worldmap.fs
REQUIRE apps/lib/maidenhead.fs
REQUIRE apps/lib/station.fs
DECIMAL

\ ---------------------------------------------------------------- the data
\ atlas.idx: 48 bytes a country, sorted by name -- the name (counted, up to
\ 39 characters), the capital's latitude and longitude in hundredths of a
\ degree, and where its record starts in atlas.dat (two 16-bit halves)

48 CONSTANT /ENTRY
0 VALUE INDEX   0 VALUE #LANDS   0 VALUE DAT-FILE
: ENTRY ( i -- addr )  /ENTRY * INDEX + ;
: SW@ ( addr -- n )  W@ DUP $8000 AND IF $10000 - THEN ;   \ signed 16 bits
: LAND$ ( i -- c-addr u )  ENTRY COUNT ;
: LAT100 ( i -- n )  ENTRY 40 + SW@ ;
: LON100 ( i -- n )  ENTRY 42 + SW@ ;
: PLACE@ ( i -- ud )  ENTRY 44 + DUP W@ SWAP 2 + W@ 16 LSHIFT + 0 ;
: LOAD-ATLAS ( -- flag )
  S" apps/world/atlas.idx" R/O OPEN-FILE IF DROP FALSE EXIT THEN {: f | size :}
  f FILE-SIZE 2DROP TO size
  size ALLOCATE IF DROP f CLOSE-FILE DROP FALSE EXIT THEN TO INDEX
  INDEX size f READ-FILE 2DROP  f CLOSE-FILE DROP  size /ENTRY / TO #LANDS
  S" apps/world/atlas.dat" R/O OPEN-FILE IF DROP INDEX FREE DROP FALSE EXIT THEN TO DAT-FILE
  TRUE ;
: FREE-ATLAS ( -- )  INDEX FREE DROP  DAT-FILE CLOSE-FILE DROP ;

\ A country's record: its name, its capital's time zone, then "label|text"
\ lines up to an empty one
CREATE REC-LINE 260 ALLOT   CREATE REC-TZ 64 ALLOT
: REC-OPEN ( i -- )   \ ready to read country i's facts, after its time zone
  PLACE@ DAT-FILE REPOSITION-FILE DROP
  REC-LINE 256 DAT-FILE READ-LINE 2DROP DROP
  REC-LINE 256 DAT-FILE READ-LINE 2DROP REC-LINE SWAP 63 MIN REC-TZ PLACE ;
: REC-FACT ( -- label u text u true | false )   \ the next fact
  REC-LINE 256 DAT-FILE READ-LINE NIP IF DROP FALSE EXIT THEN
  DUP 0= IF DROP FALSE EXIT THEN
  REC-LINE SWAP  2DUP BEGIN DUP IF OVER C@ [CHAR] | <> ELSE FALSE THEN WHILE 1 /STRING REPEAT
  DUP 0= IF 2DROP 2DROP FALSE EXIT THEN   ( line u rest u' )
  2SWAP DROP  2 PICK OVER -  2SWAP 1 /STRING TRUE ;
: LOCAL$ ( -- c-addr u )   \ the time now in the capital (after REC-OPEN)
  REC-TZ C@ 0= IF S" " EXIT THEN
  UNIX-NOW REC-TZ COUNT TZ-LOCAL  {: t :}
  <$ t SECS>DAYS WEEKDAY DAY$ $+ BL $C+ t HH:MM$ $+ BL $C+
  TZ-ABBR DUP IF OVER C@ DUP [CHAR] + = SWAP [CHAR] - = OR IF 2DROP t UNIX-NOW - UTC-OFFSET$ THEN
  ELSE 2DROP t UNIX-NOW - UTC-OFFSET$ THEN $+ $> ;

\ ---------------------------------------------------------------- the map

0 VALUE CUR   1 VALUE ZOOM
12 CONSTANT MAP-TOP   160 CONSTANT MAP-HIGH
: CAP-XY ( i -- x y )   \ a capital on the screen
  DUP LON100 10 / MAP-WEST - MAP-W MAP-SPAN-X */ MAP-X +
  SWAP LAT100 10 / MAP-NORTH SWAP - MAP-H MAP-SPAN-Y */ MAP-Y + ;
: CLAMP ( n lo hi -- n' )  ROT MIN MAX ;
: CENTRE ( -- )   \ the view, around the chosen country
  3600 ZOOM / 1800 ZOOM /  {: sx sy :}
  CUR LON100 10 / sx 2/ -  -1800 1800 sx - CLAMP
  CUR LAT100 10 / sy 2/ +  -900 sy + 900 CLAMP
  sx sy MAP-VIEW ;
: IN-VIEW? ( i -- flag )   \ is a capital well inside the map?
  CAP-XY  MAP-Y 8 + MAP-Y MAP-H + 8 - WITHIN  SWAP MAP-X 8 + MAP-X MAP-W + 8 - WITHIN AND ;
: MARK ( -- )   \ the chosen capital, ringed and named
  CUR CAP-XY {: x y :}
  RED COLOR x y 2 FILL-CIRCLE  WHITE COLOR x y 5 CIRCLE
  CUR LAND$ 24 MIN {: a u :}
  x 8 + u 6 * + 318 > IF x 8 - u 6 * - ELSE x 8 + THEN 0 MAX
  y 14 - MAP-TOP MAX  MAP-TOP MAP-HIGH + 12 - MIN
  BLACK TEXT-BG ! WHITE COLOR  a u XY-TEXT ;
: DRAW-ATLAS-MAP ( -- )
  0 MAP-TOP 320 MAP-HIGH MAP-AT  CENTRE
  NAVY COLOR MAP-X MAP-Y MAP-W MAP-H FILL-RECT
  DARK-GRAY COLOR  ZOOM 4 < IF 30 ELSE 10 THEN DRAW-GRID
  GRAY COLOR S" apps/world/borders.dat" DRAW-FILE
  GREEN COLOR S" apps/world/coast.dat" DRAW-FILE
  LIGHT-GRAY COLOR  #LANDS 0 DO I CAP-XY 2DUP ON-MAP? IF 1 FILL-CIRCLE ELSE 2DROP THEN LOOP
  MARK
  BLACK COLOR 0 MAP-TOP MAP-HIGH + 320 8 FILL-RECT ;   \ lines that went past the map

\ ---------------------------------------------------------------- the facts

: WRAP ( c-addr u col row width -- row' )   \ text in lines from a row; the next row
  {: col row w :}
  BEGIN DUP WHILE
    DUP w > IF OVER w BEGIN 2DUP + C@ BL <> OVER AND WHILE 1- REPEAT NIP DUP 0= IF DROP w THEN
    ELSE DUP THEN
    row 24 < IF >R OVER R@ col row 2SWAP w AT-FIELD R> ELSE THEN
    /STRING  BEGIN DUP IF OVER C@ BL = ELSE FALSE THEN WHILE 1 /STRING REPEAT
    row 1+ TO row
  REPEAT 2DROP row ;
: SHOW-FACT ( label u text u row -- row' )
  {: row :}  2SWAP  YELLOW COLOR 0 row 2SWAP 16 AT-FIELD  WHITE COLOR 16 row 37 WRAP ;
: INFO ( -- )   \ under the map: the chosen country, and its first facts
  15 23 CLEAR-ROWS  BLACK TEXT-BG !
  CUR REC-OPEN
  YELLOW COLOR 0 15 CUR LAND$ 33 AT-FIELD  CYAN COLOR LOCAL$ 53 OVER - 15 2SWAP AT-TEXT
  16 BEGIN DUP 23 < WHILE REC-FACT WHILE 4 ROLL SHOW-FACT REPEAT THEN DROP ;
: FACTS ( -- )   \ a page of everything about the chosen country
  BLACK FILL-SCREEN  CUR LAND$ TITLE-BAR  BLACK TEXT-BG !
  CUR REC-OPEN
  2 LOCAL$ DUP IF S" Local time" 2SWAP 4 PICK SHOW-FACT NIP ELSE 2DROP THEN
  BEGIN DUP 24 < WHILE REC-FACT WHILE 4 ROLL SHOW-FACT REPEAT THEN DROP
  S" Any key: back to the map" KEY-BAR  GETKEY DROP ;

\ ---------------------------------------------------------------- choosing

\ The next country in a direction: ahead, and not far to the side
: NEIGHBOUR ( dx dy -- i )
  {: dx dy | best score vx vy along :}
  CUR TO best  999999 TO score
  #LANDS 0 DO I CUR <> IF
    I LON100 CUR LON100 - TO vx   I LAT100 CUR LAT100 - TO vy
    vx dx * vy dy * + TO along
    along 0> IF
      vx dy * vy dx * - ABS 3 * along +  DUP score < IF TO score I TO best ELSE DROP THEN
    THEN
  THEN LOOP  best ;
: LAND-ROW ( i row -- )  {: i row :} 0 row S"  " AT-TEXT  1 row i LAND$ 52 AT-FIELD ;
: PICK-LAND ( first -- )   \ from a list of all of them; a letter jumps to it
  BLACK FILL-SCREEN  S" Countries and territories" TITLE-BAR
  S" Up/Down, a letter jumps, Enter takes it, Esc back" KEY-BAR
  1 TO LIST-H  2 TO LIST-ROW  21 TO LIST-ROWS  0 TO LIST-TOP
  BEGIN
    #LANDS SWAP ['] LAND-ROW LIST-PICK
    DUP K-ENTER = IF DROP TO CUR EXIT THEN
    DUP K-ESC = IF 2DROP EXIT THEN
    >UPPER DUP [CHAR] A [CHAR] Z 1+ WITHIN IF
      NIP #LANDS 1- SWAP  #LANDS 0 DO I LAND$ DROP C@ >UPPER OVER = IF NIP I SWAP LEAVE THEN LOOP DROP
    ELSE DROP THEN
  AGAIN ;
: HAS? ( c-addr u c-addr2 u2 -- flag )   \ is the second in the first, in either case?
  {: a u b v :}
  u v - 1+ 0 MAX 0 ?DO a I + u I - b v PREFIX? IF TRUE UNLOOP EXIT THEN LOOP FALSE ;
: FIND-LAND ( -- )   \ the first country with this in its name, then the list from it
  S" Find which country? (part of its name)" ASK-LINE 0= IF 2DROP EXIT THEN
  TRIM DUP 0= IF 2DROP EXIT THEN  {: a u :}
  #LANDS 0 DO I LAND$ a u HAS? IF I PICK-LAND UNLOOP EXIT THEN LOOP
  S" No country has that in its name -- any key" NOTE-BAR GETKEY DROP ;

\ ---------------------------------------------------------------- the atlas

: ATLAS-KEYS ( -- )  S" Arrows move, +/- zoom, Enter facts, F find, L list" KEY-BAR ;
: ATLAS-SCREEN ( -- )
  BLACK FILL-SCREEN  DRAW-ATLAS-MAP
  $CLEAR S" Atlas" $+ ZOOM 1 > IF S"   zoom x" $+ ZOOM N>$ $+ THEN $@ TITLE-BAR
  INFO ATLAS-KEYS ;
: NEAREST ( -- i ) ( F: lat lon -- )   \ the capital nearest a place
  100E0 F* F>S 100E0 F* F>S {: lon lat | best d :}
  0 TO best  2147483647 TO d
  #LANDS 0 DO
    I LON100 lon - ABS 2/  I LAT100 lat - ABS  2DUP < IF SWAP THEN 2/ +   \ roughly how far
    DUP d < IF TO d I TO best ELSE DROP THEN
  LOOP best ;
: GO ( dx dy -- )   \ to the next country that way
  NEIGHBOUR TO CUR  ATLAS-SCREEN ;
: ATLAS ( -- )
  LOAD-ATLAS 0= IF ." The atlas needs apps/world/atlas.idx and atlas.dat" CR EXIT THEN
  APP-SCREEN  1 TO ZOOM
  STATION-LOAD  MY-QTH IF NEAREST ELSE 0 #LANDS 0 DO I LAND$ S" United Kingdom" COMPARE 0= IF DROP I THEN LOOP THEN
  TO CUR
  ATLAS-SCREEN
  BEGIN
    GETKEY CASE
      K-LEFT OF -1 0 GO ENDOF          K-RIGHT OF 1 0 GO ENDOF
      K-UP OF 0 1 GO ENDOF             K-DOWN OF 0 -1 GO ENDOF
      [CHAR] + OF ZOOM 2* 8 MIN TO ZOOM ATLAS-SCREEN ENDOF
      [CHAR] = OF ZOOM 2* 8 MIN TO ZOOM ATLAS-SCREEN ENDOF
      [CHAR] z OF ZOOM 2* 8 MIN TO ZOOM ATLAS-SCREEN ENDOF
      [CHAR] - OF ZOOM 2/ 1 MAX TO ZOOM ATLAS-SCREEN ENDOF
      [CHAR] x OF ZOOM 2/ 1 MAX TO ZOOM ATLAS-SCREEN ENDOF
      K-ENTER OF FACTS ATLAS-SCREEN ENDOF
      [CHAR] f OF FIND-LAND ATLAS-SCREEN ENDOF
      [CHAR] / OF FIND-LAND ATLAS-SCREEN ENDOF
      [CHAR] l OF CUR PICK-LAND ATLAS-SCREEN ENDOF
      K-ESC OF FREE-ATLAS END-APP-SCREEN EXIT ENDOF
    ENDCASE
  AGAIN ;
