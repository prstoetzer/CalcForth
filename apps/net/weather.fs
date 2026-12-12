\ weather.fs -- the weather now, hour by hour for two days and day by day
\ for a week, from Open-Meteo (open-meteo.com: free, no key needed; the
\ data is under CC BY 4.0).
\   INCLUDE apps/net/weather.fs   then   WEATHER
\ Keys: 1 now, 2 hours, 3 days, L a place, U units, R fetch again, Esc.
\ It needs a Pico 2 W on Wi-Fi to fetch; the last forecast is kept on the
\ SD card (apps/net/weather.json) and shown when there is no Wi-Fi.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/web.fs
REQUIRE apps/lib/json.fs
REQUIRE apps/lib/time.fs
REQUIRE apps/lib/segment.fs
REQUIRE apps/lib/maidenhead.fs
REQUIRE apps/lib/station.fs
DECIMAL

\ ---------------------------------------------------------------- settings

CREATE WX-PLACE 64 ALLOT   0 WX-PLACE C!
FVARIABLE WX-LAT   FVARIABLE WX-LON
0 VALUE WX-HAVE-PLACE   0 VALUE METRIC?
: WX-FILE ( -- c-addr u )  S" apps/net/weather.json" ;
: WX-CFG ( -- c-addr u )  S" apps/net/weather.cfg" ;
\ In the settings file:  lat lon PLACE: the name, to the end of the line
: PLACE: ( F: lat lon -- )
  WX-LON F! WX-LAT F!  TRUE TO WX-HAVE-PLACE  0 PARSE TRIM WX-PLACE 64 PLACE-MAX ;
: SAVE-WX ( -- )
  WX-CFG W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  $CLEAR S" \ Weather settings, written by the weather app" $+ f $WRITE
  WX-HAVE-PLACE IF
    $CLEAR WX-LAT F@ 4 F>$ $+ S" E0 " $+ WX-LON F@ 4 F>$ $+ S" E0 PLACE: " $+ WX-PLACE COUNT $+ f $WRITE
  THEN
  $CLEAR METRIC? IF S" TRUE" ELSE S" FALSE" THEN $+ S"  TO METRIC?" $+ f $WRITE
  f CLOSE-FILE DROP ;

\ ---------------------------------------------------------------- the forecast

8000 CONSTANT /WX   CREATE WX-JSON /WX ALLOT   0 VALUE #WX
48 CONSTANT #HOURS   7 CONSTANT #WDAYS
CREATE H-TEMP #HOURS FLOATS ALLOT   CREATE H-WIND #HOURS FLOATS ALLOT
CREATE H-PROB #HOURS CELLS ALLOT    CREATE H-CODE #HOURS CELLS ALLOT
CREATE H-TIME #HOURS CELLS ALLOT    0 VALUE #H
CREATE D-MAX #WDAYS FLOATS ALLOT    CREATE D-MIN #WDAYS FLOATS ALLOT
CREATE D-RAIN #WDAYS FLOATS ALLOT   CREATE D-WIND #WDAYS FLOATS ALLOT
CREATE D-UV #WDAYS FLOATS ALLOT     CREATE D-CODE #WDAYS CELLS ALLOT
CREATE D-PROB #WDAYS CELLS ALLOT    CREATE D-DATE #WDAYS CELLS ALLOT
CREATE D-RISE #WDAYS CELLS ALLOT    CREATE D-SET #WDAYS CELLS ALLOT   0 VALUE #D
FVALUES C-TEMP C-FEELS C-PRECIP C-PRESS C-WIND C-GUST
0 VALUE C-HUM   0 VALUE C-CODE   0 VALUE C-CLOUD   0 VALUE C-WDIR   0 VALUE C-TIME
0 VALUE WX-OFFSET   0 VALUE WX-OK
-999E0 FCONSTANT NONE
: NONE? ( F: r -- r flag )  FDUP -998E0 F< ;

: J-PATH ( path-addr u -- c-addr u true | false )  WX-JSON #WX 2SWAP JSON-PATH ;
: JF ( path-addr u -- ) ( F: -- r )  J-PATH IF JSON>F 0= IF NONE THEN ELSE NONE THEN ;
: JN ( path-addr u -- n )  J-PATH IF JSON>N 0= IF -1 THEN ELSE -1 THEN ;
: J-SECS ( c-addr u -- secs )   \ "2026-12-10T10:15" to seconds; 0 if it is not that
  JSON-VALUE DUP IF OVER C@ [CHAR] " = IF 1 /STRING THEN THEN ISO>SECS 0= IF 0 THEN ;
: J-ITEMS ( path-addr u -- c-addr u )  J-PATH IF JSON-ITEMS ELSE 0 0 THEN ;
: >FLOATS ( path-addr u dest max -- n )
  {: dest lim | n :} J-ITEMS
  BEGIN n lim < IF JSON-NEXT ELSE FALSE THEN WHILE
    JSON>F 0= IF NONE THEN dest n FLOATS + F!  n 1+ TO n REPEAT 2DROP n ;
: >CELLS ( path-addr u dest max -- n )
  {: dest lim | n :} J-ITEMS
  BEGIN n lim < IF JSON-NEXT ELSE FALSE THEN WHILE
    JSON>N 0= IF -1 THEN dest n CELLS + !  n 1+ TO n REPEAT 2DROP n ;
: >TIMES ( path-addr u dest max -- n )
  {: dest lim | n :} J-ITEMS
  BEGIN n lim < IF JSON-NEXT ELSE FALSE THEN WHILE
    J-SECS dest n CELLS + !  n 1+ TO n REPEAT 2DROP n ;
CREATE WX-WHY 54 ALLOT   0 WX-WHY C!
: PARSE-WX ( -- flag )   \ the numbers from the JSON; false if it has none
  0 WX-WHY C!  FALSE TO WX-OK
  S" reason" J-PATH IF PAD 60 <OUT JSON>OUT OUT> WX-WHY 54 PLACE-MAX FALSE EXIT THEN
  S" current.time" J-PATH 0= IF FALSE EXIT THEN J-SECS TO C-TIME
  S" utc_offset_seconds" JN TO WX-OFFSET
  S" current.temperature_2m" JF TO C-TEMP     S" current.apparent_temperature" JF TO C-FEELS
  S" current.precipitation" JF TO C-PRECIP    S" current.pressure_msl" JF TO C-PRESS
  S" current.wind_speed_10m" JF TO C-WIND     S" current.wind_gusts_10m" JF TO C-GUST
  S" current.relative_humidity_2m" JN TO C-HUM S" current.weather_code" JN TO C-CODE
  S" current.cloud_cover" JN TO C-CLOUD       S" current.wind_direction_10m" JN TO C-WDIR
  S" hourly.time" H-TIME #HOURS >TIMES TO #H
  S" hourly.temperature_2m" H-TEMP #HOURS >FLOATS DROP
  S" hourly.wind_speed_10m" H-WIND #HOURS >FLOATS DROP
  S" hourly.precipitation_probability" H-PROB #HOURS >CELLS DROP
  S" hourly.weather_code" H-CODE #HOURS >CELLS DROP
  S" daily.time" D-DATE #WDAYS >TIMES TO #D
  #D 0 ?DO D-DATE I CELLS + DUP @ SECS>DAYS SWAP ! LOOP
  S" daily.weather_code" D-CODE #WDAYS >CELLS DROP
  S" daily.temperature_2m_max" D-MAX #WDAYS >FLOATS DROP
  S" daily.temperature_2m_min" D-MIN #WDAYS >FLOATS DROP
  S" daily.precipitation_sum" D-RAIN #WDAYS >FLOATS DROP
  S" daily.precipitation_probability_max" D-PROB #WDAYS >CELLS DROP
  S" daily.wind_speed_10m_max" D-WIND #WDAYS >FLOATS DROP
  S" daily.uv_index_max" D-UV #WDAYS >FLOATS DROP
  S" daily.sunrise" D-RISE #WDAYS >TIMES DROP
  S" daily.sunset" D-SET #WDAYS >TIMES DROP
  TRUE DUP TO WX-OK ;
: LOAD-CACHE ( -- )
  WX-FILE R/O OPEN-FILE IF DROP EXIT THEN {: f :}
  WX-JSON /WX f READ-FILE IF DROP 0 THEN TO #WX  f CLOSE-FILE DROP  PARSE-WX DROP ;
: SAVE-CACHE ( -- )
  WX-FILE W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  WX-JSON #WX f WRITE-FILE DROP  f CLOSE-FILE DROP ;
: WX-URL ( -- c-addr u )
  <URL S" https://api.open-meteo.com/v1/forecast?latitude=" URL+ WX-LAT F@ 2 URL-F+
  S" &longitude=" URL+ WX-LON F@ 2 URL-F+
  S" &current=temperature_2m,relative_humidity_2m,apparent_temperature,precipitation," URL+
  S" weather_code,cloud_cover,pressure_msl,wind_speed_10m,wind_direction_10m,wind_gusts_10m" URL+
  S" &hourly=temperature_2m,precipitation_probability,weather_code,wind_speed_10m" URL+
  S" &daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_sum," URL+
  S" precipitation_probability_max,wind_speed_10m_max,sunrise,sunset,uv_index_max" URL+
  S" &forecast_hours=48&timezone=auto" URL+  URL> ;
: FETCH-WX ( -- )   \ a new forecast, if it can be had
  WX-HAVE-PLACE 0= IF EXIT THEN
  S" Fetching the forecast from Open-Meteo..." NOTE-BAR
  WX-URL WX-JSON /WX FETCH ?DUP IF NIP WEB-ERROR$ WX-WHY 54 PLACE-MAX EXIT THEN
  TO #WX  PARSE-WX IF SAVE-CACHE ELSE LOAD-CACHE THEN ;
: PLACE-NOW ( -- secs )   \ the time now where the forecast is for, as its times are
  CLOCK-SET? IF UNIX-NOW WX-OFFSET + ELSE C-TIME THEN ;
: TODAY# ( -- i )   \ which of the days is today there; -1 if none is
  -1  PLACE-NOW SECS>DAYS  #D 0 ?DO DUP D-DATE I CELLS + @ = IF NIP I SWAP THEN LOOP DROP ;
: STALE? ( -- flag )   \ is the forecast more than half an hour old?
  WX-OK 0= IF TRUE EXIT THEN
  CLOCK-SET? 0= IF TRUE EXIT THEN
  UNIX-NOW WX-OFFSET + C-TIME - 1800 > ;

\ ---------------------------------------------------------------- units and words

: TEMP ( F: c -- t )  METRIC? 0= IF 9E0 F* 5E0 F/ 32E0 F+ THEN ;
: SPEED ( F: kmh -- v )  METRIC? 0= IF 1.609344E0 F/ THEN ;
: RAIN ( F: mm -- r )  METRIC? 0= IF 25.4E0 F/ THEN ;
: $DEG ( F: c -- )   \ 47 and a degree sign
  NONE? IF FDROP S" --" $+ EXIT THEN TEMP 0 F>$ $+ 176 $C+ ;
: $TEMP ( F: c -- )  NONE? IF FDROP S" --" $+ EXIT THEN $DEG METRIC? IF [CHAR] C ELSE [CHAR] F THEN $C+ ;
: $SPEED ( F: kmh -- )
  NONE? IF FDROP S" --" $+ EXIT THEN SPEED 0 F>$ $+ METRIC? IF S"  km/h" ELSE S"  mph" THEN $+ ;
: $RAIN ( F: mm -- )
  NONE? IF FDROP S" --" $+ EXIT THEN RAIN METRIC? IF 1 ELSE 2 THEN F>$ $+ METRIC? IF S"  mm" ELSE S"  in" THEN $+ ;
: $PCT ( n -- )  DUP 0< IF DROP S" --" $+ ELSE N>$ $+ [CHAR] % $C+ THEN ;
: COMPASS$ ( degrees -- c-addr u )   \ N NNE NE ... from where the wind blows
  2* 2* 45 + 90 / 15 AND 3 * S" N  NNENE ENEE  ESESE SSES  SSWSW WSWW  WNWNW NNW" DROP + 3 -TRAILING ;
: WX-TEXT ( code -- c-addr u )   \ what a WMO weather code means
  CASE
    0 OF S" Clear sky" ENDOF            1 OF S" Mainly clear" ENDOF
    2 OF S" Partly cloudy" ENDOF        3 OF S" Overcast" ENDOF
    45 OF S" Fog" ENDOF                 48 OF S" Freezing fog" ENDOF
    51 OF S" Light drizzle" ENDOF       53 OF S" Drizzle" ENDOF
    55 OF S" Heavy drizzle" ENDOF       56 OF S" Freezing drizzle" ENDOF
    57 OF S" Freezing drizzle" ENDOF    61 OF S" Light rain" ENDOF
    63 OF S" Rain" ENDOF                65 OF S" Heavy rain" ENDOF
    66 OF S" Freezing rain" ENDOF       67 OF S" Heavy freezing rain" ENDOF
    71 OF S" Light snow" ENDOF          73 OF S" Snow" ENDOF
    75 OF S" Heavy snow" ENDOF          77 OF S" Snow grains" ENDOF
    80 OF S" Light showers" ENDOF       81 OF S" Showers" ENDOF
    82 OF S" Heavy showers" ENDOF       85 OF S" Snow showers" ENDOF
    86 OF S" Heavy snow showers" ENDOF  95 OF S" Thunderstorm" ENDOF
    96 OF S" Thunderstorm, hail" ENDOF  99 OF S" Thunderstorm, hail" ENDOF
    >R S" --" R>
  ENDCASE ;
\ Is a time (local, in seconds) at night there?
: NIGHT? ( secs -- flag )
  DUP SECS>DAYS #D 0 ?DO DUP D-DATE I CELLS + @ = IF DROP
      DUP D-RISE I CELLS + @ < SWAP D-SET I CELLS + @ < 0= OR UNLOOP EXIT THEN LOOP
  DROP SECS>TIME NIP NIP DUP 7 < SWAP 18 > OR ;

\ ---------------------------------------------------------------- pictures

0 VALUE IW  0 VALUE ICX  0 VALUE ICY
: U ( n -- px )  IW 16 */ ;                  \ sixteenths of the picture's width
: AT-U ( dx dy -- x y )  U ICY + SWAP U ICX + SWAP ;
CREATE RAYS  10 , 0 , 7 , 7 , 0 , 10 , -7 , 7 , -10 , 0 , -7 , -7 , 0 , -10 , 7 , -7 ,
: SUN ( dx dy r -- )   \ a sun, its centre at dx dy, r in sixteenths
  {: dx dy r | x y rr a b :}
  dx dy AT-U TO y TO x  r U TO rr
  YELLOW COLOR x y rr FILL-CIRCLE
  rr 3 + TO a  rr 2* 2 + TO b
  8 0 DO RAYS I 2* CELLS + DUP @ SWAP CELL+ @
    2DUP a 10 */ y + SWAP a 10 */ x + SWAP 2SWAP b 10 */ y + SWAP b 10 */ x + SWAP LINE
  LOOP ;
: MOON ( dx dy r -- )
  {: dx dy r | x y rr :}
  dx dy AT-U TO y TO x  r U TO rr
  LIGHT-GRAY COLOR x y rr FILL-CIRCLE  BLACK COLOR x rr 2/ + y rr 3 / - rr 4 5 */ FILL-CIRCLE ;
: CLOUD ( dx dy color -- )   \ a cloud 16 sixteenths wide, its middle at dx dy
  COLOR {: dx dy :}
  dx 5 - dy 1+ AT-U 3 U FILL-CIRCLE
  dx 1- dy 2 - AT-U 5 U FILL-CIRCLE
  dx 4 + dy AT-U 4 U FILL-CIRCLE
  dx 5 - dy AT-U 9 U 4 U FILL-RECT ;
: DROPS ( color long? -- )   \ under a cloud
  SWAP COLOR {: long :}
  3 0 DO I 4 * 4 - DUP 7 AT-U ROT 2 - long IF 11 ELSE 9 THEN AT-U LINE
    I 4 * 3 - DUP 7 AT-U ROT 2 - long IF 11 ELSE 9 THEN AT-U LINE LOOP ;
: FLAKES ( -- )
  WHITE COLOR -4 7 AT-U 1 U 1 MAX FILL-CIRCLE  0 10 AT-U 1 U 1 MAX FILL-CIRCLE
  4 7 AT-U 1 U 1 MAX FILL-CIRCLE  -2 12 AT-U 1 U 1 MAX FILL-CIRCLE  3 12 AT-U 1 U 1 MAX FILL-CIRCLE ;
: BOLT ( -- )
  YELLOW COLOR  1 3 AT-U -3 9 AT-U 0 8 AT-U FILL-TRIANGLE
  -1 7 AT-U 2 7 AT-U -2 13 AT-U FILL-TRIANGLE ;
: FOG ( -- )
  GRAY COLOR 4 0 DO I 1 AND 2* 7 - I 3 * 4 - AT-U 12 U 1 U 1 MAX FILL-RECT LOOP ;
\ The picture for a weather code, w pixels wide, its centre at x y
: WX-ICON ( code night? x y w -- )
  TO IW TO ICY TO ICX  {: night :}
  DUP 2 < IF DROP night IF 0 0 5 MOON ELSE 0 0 4 SUN THEN EXIT THEN
  DUP 2 = IF DROP night IF -3 -4 4 MOON ELSE -3 -4 3 SUN THEN 2 2 LIGHT-GRAY CLOUD EXIT THEN
  DUP 3 = IF DROP 0 1 LIGHT-GRAY CLOUD EXIT THEN
  DUP 50 < IF DROP FOG EXIT THEN
  DUP 60 < IF DROP 0 -2 LIGHT-GRAY CLOUD CYAN FALSE DROPS EXIT THEN
  DUP 70 < IF DROP 0 -2 GRAY CLOUD CYAN TRUE DROPS EXIT THEN
  DUP 80 < IF DROP 0 -2 LIGHT-GRAY CLOUD FLAKES EXIT THEN
  DUP 85 < IF DROP 0 -2 GRAY CLOUD CYAN TRUE DROPS EXIT THEN
  DUP 90 < IF DROP 0 -2 LIGHT-GRAY CLOUD FLAKES EXIT THEN
  DROP 0 -2 DARK-GRAY CLOUD BOLT ;

\ ---------------------------------------------------------------- the screens

0 VALUE VIEW#   0 VALUE HOUR#   0 VALUE HOUR-TOP
: WX-TITLE ( c-addr u -- )   \ the place, and which screen
  $CLEAR WX-PLACE C@ IF WX-PLACE COUNT 38 MIN $+ ELSE S" Weather" $+ THEN 40 $PAD 13 $RIGHT $@ TITLE-BAR ;
: WX-KEYS ( -- )  S" 1 now 2 hours 3 days  L place  U units  R update" KEY-BAR ;
: WX-FOOT ( -- )   \ when, and where from
  LIGHT-GRAY COLOR BLACK TEXT-BG !
  $CLEAR WX-OK IF S" Updated " $+                     \ with the day, if it was not today
    C-TIME SECS>DAYS PLACE-NOW SECS>DAYS <> IF C-TIME SECS>DAYS DAY-MONTH$ $+ BL $C+ THEN
    C-TIME HH:MM$ $+ S"  (local time)" $+ THEN 38 $PAD BL $C+
  S" Open-Meteo.com" $+ 0 24 $@ AT-TEXT
  WX-WHY C@ IF YELLOW COLOR 0 23 WX-WHY COUNT 53 AT-FIELD THEN ;
: LABEL ( col row c-addr u -- )  LIGHT-GRAY COLOR AT-TEXT ;
: VALUE$ ( col row -- )  WHITE COLOR $@ AT-TEXT ;   \ the string being built
: HOUR-NOW ( -- i )   \ the hour of the forecast that is now, or the first
  0 #H 0 ?DO H-TIME I CELLS + @ PLACE-NOW <= IF DROP I THEN LOOP ;

: NO-FORECAST ( -- )
  WHITE COLOR 2 4 S" No forecast yet." AT-TEXT
  WX-HAVE-PLACE 0= IF 2 6 S" Press L to choose a place." AT-TEXT
  ELSE 2 6 S" It needs Wi-Fi: R tries again." AT-TEXT THEN ;

: TEMP-BIG ( -- )   \ the temperature now, in big digits
  WHITE COLOR 28 52 7 6 SEG-SIZE
  $CLEAR C-TEMP NONE? IF FDROP S" --" $+ ELSE TEMP 0 F>$ $+ THEN 176 $C+
  METRIC? IF [CHAR] C ELSE [CHAR] F THEN $C+  $@ 100 22 SEG-TEXT DROP ;
: NEXT-HOUR ( h x -- )   \ one hour of the strip, centred on x
  {: h x :}
  LIGHT-GRAY COLOR x 204 H-TIME h CELLS + @ HH:MM$ CTEXT
  H-CODE h CELLS + @  H-TIME h CELLS + @ NIGHT?  x 230 24 WX-ICON
  $CLEAR H-TEMP h FLOATS + F@ $DEG  WHITE COLOR x 252 $@ CTEXT
  $CLEAR H-PROB h CELLS + @ $PCT  CYAN COLOR x 264 $@ CTEXT ;
: NEXT-HOURS ( -- )   \ a strip of the next eight hours
  HOUR-NOW 1+  8 0 DO DUP I + DUP #H < IF I 40 * 20 + NEXT-HOUR ELSE DROP THEN LOOP DROP ;
: NOW-VIEW ( -- )
  S" Now" WX-TITLE  WX-OK 0= IF NO-FORECAST EXIT THEN
  C-CODE C-TIME NIGHT? 46 54 84 WX-ICON
  TEMP-BIG
  WHITE COLOR 17 7 C-CODE WX-TEXT AT-TEXT
  $CLEAR S" Feels like " $+ C-FEELS $TEMP  17 8 $@ LABEL
  TODAY# {: t :}
  t 0< 0= IF $CLEAR S" Today: high " $+ D-MAX t FLOATS + F@ $TEMP S" , low " $+ D-MIN t FLOATS + F@ $TEMP
    S" , rain " $+ D-PROB t CELLS + @ $PCT  YELLOW COLOR 0 10 $@ AT-TEXT THEN
  0 12 S" Wind" LABEL  $CLEAR C-WDIR COMPASS$ $+ BL $C+ C-WIND $SPEED 12 12 VALUE$
  27 12 S" Gusts" LABEL  $CLEAR C-GUST $SPEED 40 12 VALUE$
  0 13 S" Humidity" LABEL  $CLEAR C-HUM $PCT 12 13 VALUE$
  27 13 S" Cloud cover" LABEL  $CLEAR C-CLOUD $PCT 40 13 VALUE$
  0 14 S" Pressure" LABEL  $CLEAR C-PRESS NONE? IF FDROP S" --" $+ ELSE 0 F>$ $+ S"  hPa" $+ THEN 12 14 VALUE$
  27 14 S" Rain now" LABEL  $CLEAR C-PRECIP $RAIN 40 14 VALUE$
  t 0< 0= IF
    0 15 S" Sunrise" LABEL  $CLEAR D-RISE t CELLS + @ HH:MM$ $+ 12 15 VALUE$
    27 15 S" Sunset" LABEL  $CLEAR D-SET t CELLS + @ HH:MM$ $+ 40 15 VALUE$
    0 16 S" UV index" LABEL
    $CLEAR D-UV t FLOATS + F@ NONE? IF FDROP S" --" ELSE 1 F>$ THEN $+ S"  (today's highest)" $+ 12 16 VALUE$
  THEN
  NEXT-HOURS ;

\ The hours: a graph of the temperature, the chance of rain under it, and a list
30 CONSTANT GX   16 CONSTANT GTOP   128 CONSTANT GBOT
FVALUES T-LO T-HI
: T>Y ( F: c -- ) ( -- y )   \ a temperature to a height on the graph
  TEMP T-LO F- GBOT GTOP - S>F F* T-HI T-LO F- F/ F>S GBOT SWAP - ;
: T-RANGE ( -- )   \ the lowest and highest temperature, a little wider
  1E9 TO T-LO  -1E9 TO T-HI
  #H 0 ?DO H-TEMP I FLOATS + F@ NONE? IF FDROP ELSE TEMP FDUP T-LO FMIN TO T-LO T-HI FMAX TO T-HI THEN LOOP
  T-LO FLOOR 1E0 F- TO T-LO  T-HI FCEIL 1E0 F+ TO T-HI ;
: HOUR-X ( i -- x )  6 * GX + 3 + ;
: RAIN-BAR ( height i -- )  HOUR-X 2 - SWAP >R GBOT R@ - 5 R> FILL-RECT ;
: TEMP-SEG ( h -- )   \ the line from hour h-1 to hour h
  {: h | y0 y1 :}
  H-TEMP h 1- FLOATS + F@ NONE? IF FDROP EXIT THEN T>Y TO y0
  H-TEMP h FLOATS + F@ NONE? IF FDROP EXIT THEN T>Y TO y1
  h 1- HOUR-X y0 h HOUR-X y1 LINE  h 1- HOUR-X y0 1+ h HOUR-X y1 1+ LINE ;
: GRAPH ( -- )
  T-RANGE
  #H 0 ?DO                                         \ midnights, and the chance of rain
    H-TIME I CELLS + @ DUP SECS>TIME NIP NIP 0= IF
      DARK-GRAY COLOR I HOUR-X 3 - DUP GTOP SWAP GBOT LINE
      LIGHT-GRAY COLOR I HOUR-X GTOP ROT SECS>DAYS WEEKDAY DAY$ XY-TEXT
    ELSE DROP THEN
    H-PROB I CELLS + @ 0 MAX 40 100 */ ?DUP IF NAVY COLOR I RAIN-BAR THEN
  LOOP
  CYAN COLOR HOUR# HOUR-X DUP GTOP SWAP GBOT LINE
  YELLOW COLOR  #H 1 MAX 1 ?DO I TEMP-SEG LOOP
  LIGHT-GRAY COLOR  BLACK TEXT-BG !
  0 GTOP $CLEAR T-HI 0 F>$ $+ 176 $C+ $@ XY-TEXT
  0 GBOT 10 - $CLEAR T-LO 0 F>$ $+ 176 $C+ $@ XY-TEXT ;
: HOUR-ROW ( i row -- )
  {: h row :}
  h HOUR# = HILITE
  $CLEAR H-TIME h CELLS + @ DUP SECS>DAYS WEEKDAY DAY$ $+ BL $C+ HH:MM$ $+ 2 $SPACES
  H-CODE h CELLS + @ WX-TEXT 18 MIN $+ 29 $PAD
  <$ H-TEMP h FLOATS + F@ $TEMP $> 6 $RIGHT 2 $SPACES
  <$ H-PROB h CELLS + @ $PCT $> 4 $RIGHT 2 $SPACES
  H-WIND h FLOATS + F@ $SPEED  0 row 53 $AT-FIELD  FALSE HILITE ;
: HOURS-VIEW ( -- )
  S" Hours" WX-TITLE  WX-OK 0= IF NO-FORECAST EXIT THEN
  GRAPH
  LIGHT-GRAY COLOR 0 12 S" Day Time   Weather             Temp  Rain  Wind" AT-TEXT
  HOUR# HOUR-TOP < IF HOUR# TO HOUR-TOP THEN
  HOUR# HOUR-TOP 10 + > IF HOUR# 10 - TO HOUR-TOP THEN
  11 0 DO HOUR-TOP I + DUP #H < IF 13 I + HOUR-ROW ELSE DROP THEN LOOP ;

\ The days: three lines each
: DAY-BLOCK ( i -- )
  {: d | row :}
  d 3 * 1+ TO row
  D-CODE d CELLS + @ FALSE 17 row 12 * 18 + 24 WX-ICON   \ inside its three rows
  D-DATE d CELLS + @ DUP PLACE-NOW SECS>DAYS = IF DROP S" Today" ELSE DAY-MONTH$ THEN
  YELLOW COLOR 6 row 2SWAP AT-TEXT
  WHITE COLOR 18 row D-CODE d CELLS + @ WX-TEXT AT-TEXT
  $CLEAR S" High " $+ D-MAX d FLOATS + F@ $TEMP S"   Low " $+ D-MIN d FLOATS + F@ $TEMP
  S"   Rain " $+ D-RAIN d FLOATS + F@ $RAIN S" , " $+ D-PROB d CELLS + @ $PCT
  WHITE COLOR 6 row 1+ $@ AT-TEXT
  $CLEAR S" Wind " $+ D-WIND d FLOATS + F@ $SPEED S"   UV " $+
  D-UV d FLOATS + F@ NONE? IF FDROP S" --" ELSE 1 F>$ THEN $+
  S"   Sun " $+ D-RISE d CELLS + @ HH:MM$ $+ [CHAR] - $C+ D-SET d CELLS + @ HH:MM$ $+
  LIGHT-GRAY COLOR 6 row 2 + $@ AT-TEXT ;
: DAYS-VIEW ( -- )
  S" 7 days" WX-TITLE  WX-OK 0= IF NO-FORECAST EXIT THEN
  #D 0 ?DO I DAY-BLOCK LOOP ;

\ ---------------------------------------------------------------- choosing a place

10 CONSTANT #PLACES
CREATE P-NAMES #PLACES 64 * ALLOT   CREATE P-LAT #PLACES FLOATS ALLOT
CREATE P-LON #PLACES FLOATS ALLOT   0 VALUE #P
4000 CONSTANT /GEO   CREATE GEO-JSON /GEO ALLOT
: P-NAME ( i -- c-addr )  64 * P-NAMES + ;
: OUT-KEY ( obj-addr u key-addr u -- )   \ a key's text, if it has one, after a comma
  JSON-KEY IF OUT-LEN IF S" , " OUT-S THEN JSON>OUT ELSE THEN ;
: GEO-PLACE ( obj-addr u -- )   \ one place found
  #P #PLACES < 0= IF 2DROP EXIT THEN
  PAD 63 <OUT
  2DUP S" name" OUT-KEY  2DUP S" admin1" OUT-KEY  2DUP S" country" OUT-KEY
  OUT> #P P-NAME 64 PLACE-MAX
  2DUP S" latitude" JSON-KEY IF JSON>F ELSE FALSE THEN 0= IF 0E0 THEN P-LAT #P FLOATS + F!
  S" longitude" JSON-KEY IF JSON>F ELSE FALSE THEN 0= IF 0E0 THEN P-LON #P FLOATS + F!
  #P 1+ TO #P ;
: PLACE-ROW ( i row -- )  >R P-NAME COUNT 0 R> 2SWAP 53 AT-FIELD ;
: GEOCODE ( c-addr u -- )   \ look up places with a name, and choose one
  0 TO #P
  <URL S" https://geocoding-api.open-meteo.com/v1/search?count=10&language=en&format=json&name=" URL+
  URL-ENC+  S" Looking for the place..." NOTE-BAR
  URL> GEO-JSON /GEO FETCH ?DUP IF NIP WEB-ERROR$ NOTE-BAR GETKEY DROP EXIT THEN
  GEO-JSON SWAP S" results" JSON-PATH IF
    JSON-ITEMS BEGIN JSON-NEXT WHILE GEO-PLACE REPEAT 2DROP THEN
  #P 0= IF S" No place by that name -- any key" NOTE-BAR GETKEY DROP EXIT THEN
  BLACK FILL-SCREEN  S" Which place?" TITLE-BAR  S" Up/Down choose, Enter takes it, Esc back" KEY-BAR
  0 TO LIST-TOP  1 TO LIST-H  2 TO LIST-ROW  20 TO LIST-ROWS
  #P 0 ['] PLACE-ROW LIST-PICK
  K-ENTER = IF
    DUP P-NAME COUNT WX-PLACE 64 PLACE-MAX
    DUP FLOATS P-LAT + F@ WX-LAT F!  FLOATS P-LON + F@ WX-LON F!
    TRUE TO WX-HAVE-PLACE  SAVE-WX  FETCH-WX
  ELSE DROP THEN ;
: GRID-NAME ( -- )   \ the place is named by its grid square
  WX-LAT F@ WX-LON F@ 6 LATLON>GRID WX-PLACE 64 PLACE-MAX ;
: USE-LATLON ( F: lat lon -- )  WX-LON F! WX-LAT F!  TRUE TO WX-HAVE-PLACE ;
: TWO-NUMBERS ( c-addr u -- flag ) ( F: -- a b | )   \ "38.9 -77.1" or "38.9, -77.1"
  NEXT-TOKEN DUP 0= IF 2DROP 2DROP FALSE EXIT THEN
  2DUP + 1- C@ [CHAR] , = IF 1- THEN  >FLOAT 0= IF 2DROP FALSE EXIT THEN
  NEXT-TOKEN DUP 0= IF 2DROP 2DROP FDROP FALSE EXIT THEN
  >FLOAT 0= IF 2DROP FDROP FALSE EXIT THEN
  TRIM NIP IF FDROP FDROP FALSE ELSE TRUE THEN ;
: CHOOSE-PLACE ( -- )
  S" A place, grid square or lat lon (Enter: My station):" ASK-LINE 0= IF 2DROP EXIT THEN
  TRIM DUP 0= IF 2DROP
    STATION-LOAD MY-QTH IF USE-LATLON GRID-NAME SAVE-WX FETCH-WX
    ELSE S" My station has no grid square -- any key" NOTE-BAR GETKEY DROP THEN EXIT THEN
  2DUP GRID>LATLON IF USE-LATLON 2DROP GRID-NAME SAVE-WX FETCH-WX EXIT THEN
  2DUP TWO-NUMBERS IF
    FOVER FABS 90E0 F> FDUP FABS 180E0 F> OR IF FDROP FDROP 2DROP EXIT THEN
    USE-LATLON 2DROP GRID-NAME SAVE-WX FETCH-WX EXIT THEN
  GEOCODE ;

\ ---------------------------------------------------------------- the app

: WX-DRAW ( -- )
  BLACK FILL-SCREEN BLACK TEXT-BG !
  VIEW# CASE 0 OF NOW-VIEW ENDOF 1 OF HOURS-VIEW ENDOF 2 OF DAYS-VIEW ENDOF ENDCASE
  WX-FOOT WX-KEYS ;
: WX-START ( -- )   \ the settings, the place, and the last forecast
  FALSE TO METRIC?  0 WX-PLACE C!  FALSE TO WX-HAVE-PLACE  0 TO #WX  0 TO #H  0 TO #D
  0 WX-WHY C!  WX-CFG ?INCLUDE DROP
  WX-HAVE-PLACE 0= IF STATION-LOAD MY-QTH IF USE-LATLON GRID-NAME SAVE-WX THEN THEN
  LOAD-CACHE  0 TO VIEW#  HOUR-NOW DUP TO HOUR# TO HOUR-TOP ;
: WEATHER ( -- )
  APP-SCREEN  WX-START  WX-DRAW
  STALE? IF FETCH-WX HOUR-NOW DUP TO HOUR# TO HOUR-TOP THEN
  BEGIN
    WX-DRAW
    GETKEY CASE
      [CHAR] 1 OF 0 TO VIEW# ENDOF   [CHAR] 2 OF 1 TO VIEW# ENDOF   [CHAR] 3 OF 2 TO VIEW# ENDOF
      K-RIGHT OF VIEW# 1+ 3 MOD TO VIEW# ENDOF   K-LEFT OF VIEW# 2 + 3 MOD TO VIEW# ENDOF
      K-UP OF HOUR# 1- 0 MAX TO HOUR# ENDOF
      K-DOWN OF HOUR# 1+ #H 1- MIN 0 MAX TO HOUR# ENDOF
      K-PRIOR OF HOUR# 11 - 0 MAX TO HOUR# ENDOF
      K-NEXT OF HOUR# 11 + #H 1- MIN 0 MAX TO HOUR# ENDOF
      [CHAR] r OF FETCH-WX ENDOF   [CHAR] R OF FETCH-WX ENDOF
      [CHAR] u OF METRIC? 0= TO METRIC? SAVE-WX ENDOF   [CHAR] U OF METRIC? 0= TO METRIC? SAVE-WX ENDOF
      [CHAR] l OF CHOOSE-PLACE HOUR-NOW DUP TO HOUR# TO HOUR-TOP ENDOF
      [CHAR] L OF CHOOSE-PLACE HOUR-NOW DUP TO HOUR# TO HOUR-TOP ENDOF
      K-ESC OF END-APP-SCREEN EXIT ENDOF
    ENDCASE
  AGAIN ;
