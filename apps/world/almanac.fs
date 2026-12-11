\ almanac.fs -- the Sun and the Moon for a place and a day: sunrise and
\ sunset, twilight, the length of the day, moonrise and moonset, the Moon's
\ phase and the next new and full moons; and a picture of the day.
\ A CalcForth World program: WORLD, or  INCLUDE apps/world/almanac.fs  then  ALMANAC
\ Keys: Left/Right a day; PgUp/PgDn a month; T today; P another place (a
\ city, a locator, or a latitude and longitude); F1 help; Esc.
\ Times are local: a city's own time zone, or else the PicoCalc's.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/time.fs
REQUIRE apps/lib/places.fs
REQUIRE apps/lib/station.fs
DECIMAL

FVALUES P-LAT P-LON JD0 NOON
0 VALUE DAY#   0 VALUE HAVE-PLACE
145 CONSTANT #STEPS
CREATE SUN-ALT #STEPS FLOATS ALLOT   CREATE MOON-ALT #STEPS FLOATS ALLOT
: SUN@ ( k -- ) ( F: -- alt )  FLOATS SUN-ALT + F@ ;
: MOON@ ( k -- ) ( F: -- alt )  FLOATS MOON-ALT + F@ ;

\ ---------------------------------------------------------------- times
: DEVICE-OFFSET ( -- secs )  LOCAL-NOW UNIX-NOW - ;
: OFFSET-AT ( utc -- secs )   \ local time less UTC, at a moment
  PLACE-TZ C@ IF DUP PLACE-TZ COUNT TZ-LOCAL SWAP - ELSE DROP DEVICE-OFFSET THEN ;
: SECS>JD ( secs -- ) ( F: -- jd )  S>F 86400E0 F/ 2440587.5E0 F+ ;
: JD>SECS ( F: jd -- ) ( -- secs )  2440587.5E0 F- 86400E0 F* FROUND F>S ;
: LOCAL-MIDNIGHT ( days -- utc )   \ the start of a local day, in UTC
  86400 * DUP 43200 + OFFSET-AT - ;
: CLOCK$ ( F: jd -- ) ( -- c-addr u )   \ local time: 07:21
  JD>SECS DUP OFFSET-AT + HH:MM$ ;

\ ---------------------------------------------------------------- the day
: SCAN ( -- )   \ the heights of the Sun and the Moon every ten minutes
  DAY# LOCAL-MIDNIGHT SECS>JD TO JD0
  P-LAT P-LON 0E0 QTH!
  #STEPS 0 DO
    JD0 I S>F 144E0 F/ F+  FDUP SUN-AZEL FNIP I FLOATS SUN-ALT + F!
    MOON-AZEL FNIP I FLOATS MOON-ALT + F!
  LOOP ;
: STEP-JD ( F: k -- jd )  144E0 F/ JD0 F+ ;
FVALUES CA CB CH
\ When the height first crosses h going up (dir 1) or down (-1); -1 if it does not
: CROSSING ( xt dir -- ) ( F: h -- jd | -1 )
  TO CH {: xt dir :}
  #STEPS 1- 0 DO
    I xt EXECUTE CH F- TO CA   I 1+ xt EXECUTE CH F- TO CB
    dir 0> IF CA F0< CB F0< 0= AND ELSE CA F0< 0= CB F0< AND THEN
    IF CA CA CB F- F/ I S>F F+ STEP-JD UNLOOP EXIT THEN
  LOOP -1E0 ;
: HIGHEST ( xt -- ) ( F: -- jd alt )   \ the top of a curve, between samples
  {: xt | k :}
  #STEPS 1- 1 DO I xt EXECUTE k xt EXECUTE F> IF I TO k THEN LOOP
  k 0= k #STEPS 1- = OR IF k S>F STEP-JD k xt EXECUTE EXIT THEN
  k 1- xt EXECUTE k 1+ xt EXECUTE F- F2/                                  \ half of a - c
  k 1- xt EXECUTE k xt EXECUTE F2* F- k 1+ xt EXECUTE F+                   \ a - 2b + c
  FDUP F0= IF FDROP FDROP k S>F STEP-JD k xt EXECUTE EXIT THEN
  F/ FDUP k S>F F+ STEP-JD FSWAP FDROP k xt EXECUTE ;
FVALUES SX SY SZ MX0 MY0 MZ0
: ELONGATION ( F: jd -- deg )   \ the angle between the Sun and the Moon, from the Earth
  FDUP SUN-ECI TO SZ TO SY TO SX  MOON-ECI TO MZ0 TO MY0 TO MX0
  SX MX0 F* SY MY0 F* F+ SZ MZ0 F* F+
  SX FSQUARE SY FSQUARE F+ SZ FSQUARE F+ FSQRT  MX0 FSQUARE MY0 FSQUARE F+ MZ0 FSQUARE F+ FSQRT F*
  F/ -1E0 FMAX 1E0 FMIN FACOS RAD>DEG ;
: LIT% ( F: jd -- percent )   \ how much of the Moon's face is lit
  ELONGATION DEG>RAD FCOS 1E0 FSWAP F- F2/ 100E0 F* ;
: WAXING? ( F: jd -- ) ( -- flag )  FDUP 1E0 24E0 F/ F+ ELONGATION FSWAP ELONGATION F> ;
: PHASE$ ( F: age -- ) ( -- c-addr u )
  FDUP 1.84E0 F< IF FDROP S" New moon" EXIT THEN
  FDUP 5.53E0 F< IF FDROP S" Waxing crescent" EXIT THEN
  FDUP 9.22E0 F< IF FDROP S" First quarter" EXIT THEN
  FDUP 12.91E0 F< IF FDROP S" Waxing gibbous" EXIT THEN
  FDUP 16.61E0 F< IF FDROP S" Full moon" EXIT THEN
  FDUP 20.30E0 F< IF FDROP S" Waning gibbous" EXIT THEN
  FDUP 23.99E0 F< IF FDROP S" Last quarter" EXIT THEN
  27.68E0 F< IF S" Waning crescent" ELSE S" New moon" THEN ;
: AGE ( F: jd -- age )   \ days since the new moon
  FDUP WAXING? ELONGATION IF 360E0 F/ ELSE 360E0 FSWAP F- 360E0 F/ THEN 29.530589E0 F* ;
\ The next time from jd that the Moon is full (full? true) or new: searched
\ by the half day, then by the hour
FVALUES TJ
: TURN ( F: jd -- jd' ) ( full? -- )
  {: full? | was :}
  TO TJ  TJ WAXING? TO was
  124 0 DO
    TJ 0.5E0 F+ TO TJ
    TJ WAXING? DUP was <> IF
      DUP 0= full? = IF
        DROP TJ 0.5E0 F- TO TJ
        BEGIN TJ 1E0 24E0 F/ F+ TO TJ  TJ WAXING? was <> UNTIL
        TJ UNLOOP EXIT
      THEN
    THEN TO was
  LOOP TJ ;

\ ---------------------------------------------------------------- the screen
: EVENT$ ( F: jd -- ) ( -- c-addr u )  FDUP F0< IF FDROP S" --:--" ELSE CLOCK$ THEN ;
: AZ$ ( F: jd -- ) ( xt -- c-addr u )   \ the azimuth then of the Sun or the Moon
  >R FDUP F0< IF FDROP R> DROP S" " EXIT THEN R> EXECUTE FDROP <$ S"  az " $+ 0 F>$ $+ $> ;
: LABEL ( row c-addr u -- )  LIGHT-GRAY COLOR ROT 1 SWAP 2SWAP AT-TEXT ;
: SAY ( col row -- )  WHITE COLOR $@ AT-TEXT ;
: RISE-SET ( row c-addr u xt -- )   \ a row of rising and setting times, for the Sun or the Moon
  {: row la lu xt :}
  row la lu LABEL
  $CLEAR xt 1 -0.833E0 CROSSING FDUP EVENT$ $+ FDUP xt ['] SUN@ = IF ['] SUN-AZEL ELSE ['] MOON-AZEL THEN AZ$ $+
  FDROP  18 $PAD S" set " $+
  xt -1 -0.833E0 CROSSING FDUP EVENT$ $+ xt ['] SUN@ = IF ['] SUN-AZEL ELSE ['] MOON-AZEL THEN AZ$ $+
  14 row SAY ;
: TWILIGHT ( row c-addr u -- ) ( F: h -- )   \ when a twilight begins and ends
  2 PICK >R LABEL TO CH
  $CLEAR ['] SUN@ 1 CH CROSSING EVENT$ $+ S"  to " $+ ['] SUN@ -1 CH CROSSING EVENT$ $+ 22 R> SAY ;
: DAY-LENGTH$ ( -- c-addr u )
  ['] SUN@ 1 -0.833E0 CROSSING ['] SUN@ -1 -0.833E0 CROSSING
  FOVER F0< FDUP F0< OR IF FDROP FDROP 72 SUN@ F0> IF S" all day" ELSE S" none" THEN EXIT THEN
  FSWAP F- FDUP F0< IF 1E0 F+ THEN 1440E0 F* FROUND F>S 60 /MOD <$ N>$ $+ S" h " $+ 2 N>$0 $+ S" m" $+ $> ;
: PICTURE ( -- )   \ the day: dark, twilight and daylight; the Sun (yellow) and Moon (white)
  144 0 DO
    I SUN@ FDUP 0E0 F> IF FDROP BLUE ELSE FDUP -6E0 F> IF FDROP NAVY ELSE
      -12E0 F> IF DARK-GRAY ELSE BLACK THEN THEN THEN COLOR
    16 I 2* + 196 2 80 FILL-RECT
  LOOP
  GRAY COLOR 16 236 288 1 FILL-RECT
  9 0 DO 16 I 36 * + 196 1 80 FILL-RECT  LIGHT-GRAY COLOR 10 I 36 * + 278 <$ I 3 * 2 N>$0 $+ $> XY-TEXT GRAY COLOR LOOP
  144 0 DO
    WHITE COLOR 16 I 2* + 236 I MOON@ 0.44E0 F* F>S - 2 2 FILL-RECT
    YELLOW COLOR 16 I 2* + 236 I SUN@ 0.44E0 F* F>S - 2 2 FILL-RECT
  LOOP ;
: ALMANAC-SCREEN ( -- )
  BLACK FILL-SCREEN BLACK TEXT-BG !
  <$ PLACE-NAME COUNT $+ S"   " $+ DAY# DATE$ $+ $> TITLE-BAR
  HAVE-PLACE 0= IF ORANGE COLOR 1 2 S" No place yet: P chooses one" AT-TEXT
    S" P place, F1 help, Esc" KEY-BAR EXIT THEN
  SCAN
  2 S" Sun rise" ['] SUN@ RISE-SET
  3 S" Noon" LABEL  ['] SUN@ HIGHEST $CLEAR FSWAP CLOCK$ $+ S"   height " $+ 1 F>$ $+ 14 3 SAY
  4 S" Day length" LABEL  $CLEAR DAY-LENGTH$ $+ 14 4 SAY
  -6E0 5 S" Civil twilight" TWILIGHT
  -12E0 6 S" Nautical" TWILIGHT
  -18E0 7 S" Astronomical" TWILIGHT
  9 S" Moon rise" ['] MOON@ RISE-SET
  JD0 0.5E0 F+ TO NOON
  10 S" Moon" LABEL
  $CLEAR NOON AGE FDUP PHASE$ $+ S" , " $+ 1 F>$ $+ S"  days old, " $+
  NOON LIT% 0 F>$ $+ S" % lit" $+ 14 10 SAY
  11 S" New moon" LABEL  $CLEAR NOON FALSE TURN JD>SECS DUP OFFSET-AT + SECS>DAYS DATE$ $+ 14 11 SAY
  12 S" Full moon" LABEL  $CLEAR NOON TRUE TURN JD>SECS DUP OFFSET-AT + SECS>DAYS DATE$ $+ 14 12 SAY
  PICTURE
  S" Left/Right day, PgUp/PgDn month, T, P place, Esc" KEY-BAR ;
: MOVE-MONTH ( dir -- )   \ the same day of the month before or after
  DAY# CIVIL {: dir y m d :}
  m dir + DUP 1 < IF 12 + y 1- TO y THEN DUP 12 > IF 12 - y 1+ TO y THEN TO m
  y m d 28 MIN DAYS TO DAY# ;
: ASK-PLACE ( -- )
  S" A city, a locator, or a latitude and longitude:" ASK-LINE
  IF PLACE? IF TO P-LON TO P-LAT TRUE TO HAVE-PLACE THEN ELSE 2DROP THEN ;
: ALMANAC-HELP ( -- )
  S" Almanac" TEXT-PAGE
  S" Sunrise and sunset (the top of the Sun on the" PAGE-LINE
  S" horizon, with refraction), noon, the day's length;" PAGE-LINE
  S" twilight: civil (the Sun 6 degrees down), nautical" PAGE-LINE
  S" (12) and astronomical (18); moonrise and moonset;" PAGE-LINE
  S" the Moon's phase, and the next new and full moons." PAGE-LINE
  S" " PAGE-LINE
  S" The picture is the day from midnight to midnight:" PAGE-LINE
  S" night, twilight and day, with the Sun's height in" PAGE-LINE
  S" yellow and the Moon's in white." PAGE-LINE
  S" " PAGE-LINE
  S" P chooses a place: a city (with its own time zone)," PAGE-LINE
  S" a locator such as FN31, or a latitude and longitude." PAGE-LINE
  S" To start with it is My station's grid square, in" PAGE-LINE
  S" the PicoCalc's time zone. Times are good to a minute" PAGE-LINE
  S" or two." PAGE-LINE
  WAIT-PAGE ;
: ALMANAC ( -- )
  APP-SCREEN  STATION-LOAD  0 PLACE-TZ C!
  MY-QTH DUP TO HAVE-PLACE IF TO P-LON TO P-LAT S" My station" ELSE S" " THEN PLACE-NAME 34 PLACE-MAX
  LOCAL-NOW SECS>DAYS TO DAY#
  BEGIN
    ALMANAC-SCREEN
    GETKEY CASE
      K-LEFT OF DAY# 1- TO DAY# ENDOF  K-RIGHT OF DAY# 1+ TO DAY# ENDOF
      K-PRIOR OF -1 MOVE-MONTH ENDOF   K-NEXT OF 1 MOVE-MONTH ENDOF
      [CHAR] t OF LOCAL-NOW SECS>DAYS TO DAY# ENDOF  [CHAR] T OF LOCAL-NOW SECS>DAYS TO DAY# ENDOF
      [CHAR] p OF ASK-PLACE ENDOF  [CHAR] P OF ASK-PLACE ENDOF
      K-F1 OF ALMANAC-HELP ENDOF
      K-ESC OF END-APP-SCREEN EXIT ENDOF
    ENDCASE
  AGAIN ;
