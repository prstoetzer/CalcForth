\ grid.fs -- two places, as Maidenhead locators or latitude and longitude:
\ the distance and bearings between them, short and long path, and sunrise,
\ sunset and the Sun now at each.
\ A CalcForth radio tool: RADIO, or  INCLUDE apps/radio/grid.fs  then  GRID

REQUIRE apps/lib/form.fs
REQUIRE apps/lib/maidenhead.fs
REQUIRE apps/lib/station.fs
DECIMAL

1 CONSTANT G-FROM  2 CONSTANT G-TO
4 CONSTANT G-POS1  5 CONSTANT G-POS2  6 CONSTANT G-LOC1  7 CONSTANT G-LOC2
9 CONSTANT G-KM    10 CONSTANT G-BRG  11 CONSTANT G-LKM  12 CONSTANT G-LBRG 13 CONSTANT G-BACK
14 CONSTANT G-SUN  15 CONSTANT G-RISE1 16 CONSTANT G-SET1 17 CONSTANT G-NOW1
18 CONSTANT G-RISE2 19 CONSTANT G-SET2 20 CONSTANT G-NOW2

CREATE FROM$ 24 ALLOT   0 FROM$ C!
CREATE TO$ 24 ALLOT     0 TO$ C!
CREATE SUN-HEAD 54 ALLOT
FVALUES LAT1 LON1 LAT2 LON2 EL1 AZ1 EL2 AZ2 OLD-LAT OLD-LON OLD-ALT

\ ---------------------------------------------------------------- places

\ A number with an optional N S E W after it (S and W make it negative)
: (COORD) ( c-addr u -- c-addr' u' flag ) ( F: -- r | )
  TRIM 2DUP NUM-END DUP 0= IF DROP FALSE EXIT THEN
  >R OVER R@ >FLOAT 0= IF R> DROP FALSE EXIT THEN
  R> /STRING
  DUP IF
    OVER C@ >UPPER DUP [CHAR] S = OVER [CHAR] W = OR IF FNEGATE THEN
    DUP [CHAR] N = OVER [CHAR] S = OR OVER [CHAR] E = OR SWAP [CHAR] W = OR IF 1 /STRING THEN
  THEN TRUE ;
\ Latitude and longitude: 41.7,-72.7 or 41.7 -72.7 or 41.7N 72.7W
: LATLON? ( c-addr u -- flag ) ( F: -- lat lon | )
  (COORD) 0= IF 2DROP FALSE EXIT THEN
  TRIM DUP IF OVER C@ [CHAR] , = IF 1 /STRING THEN THEN
  (COORD) 0= IF 2DROP FDROP FALSE EXIT THEN
  TRIM NIP IF FDROP FDROP FALSE EXIT THEN
  FOVER FABS 90E0 F> FDUP FABS 180E0 F> OR IF FDROP FDROP FALSE EXIT THEN  TRUE ;
\ A place: a locator, or latitude and longitude
: PLACE>LATLON ( c-addr u -- flag ) ( F: -- lat lon | )
  TRIM DUP 0= IF 2DROP FALSE EXIT THEN
  OVER C@ DUP [CHAR] 0 - 10 U< OVER [CHAR] - = OR OVER [CHAR] + = OR SWAP [CHAR] . = OR
  IF LATLON? ELSE GRID>LATLON THEN ;

\ ---------------------------------------------------------------- the Sun

-0.833E0 FCONSTANT SUN-HORIZON   \ refraction and the Sun's radius
FVALUES MIDNIGHT T-LO T-HI RISE SET
0 VALUE WAS-UP  0 VALUE EVER-UP  0 VALUE EVER-DOWN
: SUN-UP ( F: jd -- el' )  SUN-AZEL FNIP SUN-HORIZON F- ;   \ positive with the Sun up
: CROSSING ( F: lo hi -- jd )   \ when the Sun rises or sets, between lo and hi
  TO T-HI FDUP TO T-LO SUN-UP F0< {: low-down :}
  16 0 DO T-LO T-HI F+ F2/ FDUP SUN-UP F0< low-down = IF TO T-LO ELSE TO T-HI THEN LOOP
  T-LO T-HI F+ F2/ ;
\ Sunrise and sunset in minutes after midnight UTC today: -1 none,
\ -2 the Sun is up all day, -3 down all day
: SUN-TIMES ( F: lat lon -- ) ( F: -- rise set )
  0E0 QTH!  -1E0 TO RISE  -1E0 TO SET
  MIDNIGHT SUN-UP F0< 0= DUP TO WAS-UP DUP TO EVER-UP 0= TO EVER-DOWN
  145 1 DO
    MIDNIGHT I S>F 144E0 F/ F+  FDUP SUN-UP F0< 0=
    DUP IF TRUE TO EVER-UP ELSE TRUE TO EVER-DOWN THEN
    DUP WAS-UP <> IF
      FDUP 1E0 144E0 F/ F- FSWAP CROSSING MIDNIGHT F- 1440E0 F*
      DUP IF RISE F0< IF TO RISE ELSE FDROP THEN ELSE SET F0< IF TO SET ELSE FDROP THEN THEN
    ELSE FDROP THEN
    TO WAS-UP
  LOOP
  RISE F0< SET F0< AND IF
    EVER-DOWN 0= IF -2E0 FDUP TO RISE TO SET THEN
    EVER-UP 0= IF -3E0 FDUP TO RISE TO SET THEN
  THEN  RISE SET ;

\ ---------------------------------------------------------------- formats

: (LATLON) ( F: lat lon -- )
  FSWAP FDUP F0< >R FABS <$ 3 F>$ $+ R> IF S"  S" ELSE S"  N" THEN $+ $> 12 $RIGHT
  FDUP F0< >R FABS <$ 3 F>$ $+ R> IF S"  W" ELSE S"  E" THEN $+ $> 12 $RIGHT ;
: $POS1 ( F: r -- )  FDROP LAT1 LON1 (LATLON) ;
: $POS2 ( F: r -- )  FDROP LAT2 LON2 (LATLON) ;
: $LOC1 ( F: r -- )  FDROP LAT1 LON1 6 LATLON>GRID 12 $RIGHT ;
: $LOC2 ( F: r -- )  FDROP LAT2 LON2 6 LATLON>GRID 12 $RIGHT ;
: $KM ( F: metres -- )   \ km and miles
  FDUP 1E3 F/ <$ 5 (PLAIN) $> 12 $RIGHT S"  km" $+
  1609.344E0 F/ <$ 5 (PLAIN) $> 9 $RIGHT S"  mi" $+ ;
: $BEARING ( F: deg -- )  FDUP <$ 1 F>$ $+ CH-DEG $C+ $> 12 $RIGHT  BL $C+ COMPASS $+ ;
: $HHMM ( F: minutes -- )
  FDUP F0< IF F>S CASE -2 OF S" up all day" ENDOF -3 OF S" down all day" ENDOF
                   >R S" none" R> ENDCASE 12 $RIGHT EXIT THEN
  FROUND F>S 1440 MOD 60 /MOD <$ 2 N>$0 $+ [CHAR] : $C+ 2 N>$0 $+ $> 12 $RIGHT ;
: SKY$ ( F: el -- ) ( -- c-addr u )   \ day, grey line (6 degrees either side), twilight, night
  FDUP 6E0 F> IF FDROP S" day" EXIT THEN
  FDUP -6E0 F< 0= IF FDROP S" grey line" EXIT THEN
  -18E0 F< IF S" night" ELSE S" twilight" THEN ;
: (SUN-NOW) ( F: el az -- )
  FOVER <$ 1 F>$ $+ CH-DEG $C+ $> 12 $RIGHT
  <$ S"  az " $+ 0 F>$ $+ CH-DEG $C+ $> $+  S"   " $+ SKY$ $+ ;
: $NOW1 ( F: r -- )  FDROP EL1 AZ1 (SUN-NOW) ;
: $NOW2 ( F: r -- )  FDROP EL2 AZ2 (SUN-NOW) ;

\ ---------------------------------------------------------------- working

: NO-PLACE ( pos loc rise set now -- )  NO-RESULT NO-RESULT NO-RESULT NO-RESULT NO-RESULT ;
: SUN-AT ( rise set -- ) ( F: lat lon -- az el )   \ the Sun's times, and where it is now
  SUN-TIMES RESULT RESULT  NOW SUN-AZEL ;
: GRID-WORK ( -- )
  QTH-LAT TO OLD-LAT  QTH-LON TO OLD-LON  QTH-ALT TO OLD-ALT
  NOW 0.5E0 F- FLOOR 0.5E0 F+ TO MIDNIGHT
  <$ S" The Sun on " $+ MIDNIGHT JD>$ 10 MIN $+ S" , times UTC:" $+ $> SUN-HEAD 54 PLACE-MAX
  SUN-HEAD COUNT G-SUN LABEL!
  FROM$ COUNT PLACE>LATLON IF
    TO LON1 TO LAT1  0E0 G-POS1 RESULT  0E0 G-LOC1 RESULT
    LAT1 LON1 G-RISE1 G-SET1 SUN-AT TO EL1 TO AZ1  0E0 G-NOW1 RESULT
  ELSE G-POS1 G-LOC1 G-RISE1 G-SET1 G-NOW1 NO-PLACE
    FROM$ C@ IF S" That is not a locator or a latitude and longitude" SHEET-NOTE THEN
  THEN
  TO$ COUNT PLACE>LATLON IF
    TO LON2 TO LAT2  0E0 G-POS2 RESULT  0E0 G-LOC2 RESULT
    LAT2 LON2 G-RISE2 G-SET2 SUN-AT TO EL2 TO AZ2  0E0 G-NOW2 RESULT
  ELSE G-POS2 G-LOC2 G-RISE2 G-SET2 G-NOW2 NO-PLACE
    TO$ C@ IF S" That is not a locator or a latitude and longitude" SHEET-NOTE THEN
  THEN
  OLD-LAT OLD-LON OLD-ALT QTH!
  G-POS1 SET? G-POS2 SET? AND IF
    LAT1 LON1 LAT2 LON2 GC-DIST 1E3 F* G-KM RESULT
    LAT1 LON1 LAT2 LON2 GC-BEARING G-BRG RESULT
    EARTH-R TWOPI F* 1E3 F* G-KM VAL F- G-LKM RESULT
    G-BRG VAL 180E0 F+ WRAP360 G-LBRG RESULT
    LAT2 LON2 LAT1 LON1 GC-BEARING G-BACK RESULT
  ELSE G-BACK 1+ G-KM DO I NO-RESULT LOOP
    FROM$ C@ 0= TO$ C@ 0= OR IF S" Type two locators, or latitude,longitude" SHEET-NOTE THEN
  THEN ;

: GRID-HELP ( -- )
  S" Locators, distance and the Sun" TEXT-PAGE
  S" Type each place as a Maidenhead locator (FN31pr," PAGE-LINE
  S" JO01) or a latitude and longitude in degrees:" PAGE-LINE
  S" 41.73,-72.71 or 41.73N 72.71W (south and west are" PAGE-LINE
  S" negative). From starts at My station's grid square." PAGE-LINE  S" " PAGE-LINE
  S" Distances are along the great circle, on a sphere" PAGE-LINE
  S" of radius 6371 km; bearings are from true north." PAGE-LINE
  S" The long path goes the other way round the world." PAGE-LINE
  S" The last bearing is the one from To back to From." PAGE-LINE  S" " PAGE-LINE
  S" Sunrise and sunset are for today's date in UTC, at" PAGE-LINE
  S" sea level, by the PicoCalc's clock. Grey line: the" PAGE-LINE
  S" Sun within 6 degrees of the horizon, good for long" PAGE-LINE
  S" paths on the low bands." PAGE-LINE
  WAIT-PAGE ;

: GRID-SHEET ( -- )   \ set up the sheet
  S" Locators, distance and the Sun" NEW-SHEET
  S" Two places: locators, or lat,lon in degrees:" HEAD-ROW
  S" From" FROM$ 24 TEXT-ROW
  S" To" TO$ 24 TEXT-ROW
  S" Where they are:" HEAD-ROW
  S" From" S" " ['] $POS1 OUT-ROW
  S" To" S" " ['] $POS2 OUT-ROW
  S" From, locator" S" " ['] $LOC1 OUT-ROW
  S" To, locator" S" " ['] $LOC2 OUT-ROW
  S" The path:" HEAD-ROW
  S" Distance, short path" S" " ['] $KM OUT-ROW
  S" Bearing, short path" S" " ['] $BEARING OUT-ROW
  S" Distance, long path" S" " ['] $KM OUT-ROW
  S" Bearing, long path" S" " ['] $BEARING OUT-ROW
  S" Bearing, To to From" S" " ['] $BEARING OUT-ROW
  S" The Sun" HEAD-ROW
  S" Sunrise at From" S" " ['] $HHMM OUT-ROW
  S" Sunset at From" S" " ['] $HHMM OUT-ROW
  S" Sun now at From" S" " ['] $NOW1 OUT-ROW
  S" Sunrise at To" S" " ['] $HHMM OUT-ROW
  S" Sunset at To" S" " ['] $HHMM OUT-ROW
  S" Sun now at To" S" " ['] $NOW2 OUT-ROW
  FROM$ C@ 0= IF
    STATION-LOAD MY-QTH IF 6 LATLON>GRID FROM$ 24 PLACE-MAX  0E0 G-FROM PRESET THEN
  THEN
  ['] GRID-HELP IS SHEET-HELP ;
: GRID ( -- )  GRID-SHEET  ['] GRID-WORK RUN-SHEET ;
