\ weather.fs -- the current weather from Open-Meteo (free, no account)
\ CalcForth example for the Pico 2 W.   INCLUDE weather.fs   then  WEATHER
\ Set your own position, in decimal degrees, with LOCATION:
\   S" 38.90" S" -77.04" LOCATION   WEATHER

DECIMAL
CREATE LAT 16 ALLOT   CREATE LON 16 ALLOT
: LOCATION ( c-addr1 u1 c-addr2 u2 -- )  LON PLACE  LAT PLACE ;
S" 51.48" S" 0.00" LOCATION              \ Greenwich, until you set yours

CREATE URL 256 ALLOT
: FORECAST-URL ( -- c-addr u )
  S" https://api.open-meteo.com/v1/forecast?latitude=" URL PLACE
  LAT COUNT URL +PLACE  S" &longitude=" URL +PLACE  LON COUNT URL +PLACE
  S" &current=temperature_2m,relative_humidity_2m,wind_speed_10m,weather_code"
  URL +PLACE  URL COUNT ;

\ The whole answer is small enough to keep in memory.
4096 CONSTANT JSON-MAX
CREATE JSON JSON-MAX ALLOT   VARIABLE #JSON
: FETCH ( c-addr u -- )
  HTTP-GET THROW >R  0 #JSON !
  BEGIN  JSON #JSON @ +  JSON-MAX #JSON @ -  R@ READ-FILE THROW  ?DUP
  WHILE  #JSON +!  REPEAT
  R> CLOSE-FILE THROW
  HTTP-STATUS 200 <> IF ." The weather service said: " JSON #JSON @ TYPE CR ABORT THEN ;

\ A tiny JSON reader: find "key": inside the "current" object and
\ read the number after it.
: AFTER ( c-addr u key u2 -- c-addr' u' flag )  \ just past the key
  DUP >R SEARCH IF R> /STRING TRUE ELSE R> DROP FALSE THEN ;
: FIELD-LEN ( c-addr u -- c-addr n )  \ up to the next , or }
  {: a u :}  a  u 0 ?DO
    a I + C@ DUP [CHAR] , = SWAP [CHAR] } = OR IF I UNLOOP EXIT THEN
  LOOP u ;
: CURRENT ( key u -- flag ) ( F: -- r | )
  {: k u :}
  JSON #JSON @ S\" \"current\":{" AFTER 0= IF 2DROP FALSE EXIT THEN
  k u AFTER 0= IF 2DROP FALSE EXIT THEN
  FIELD-LEN >FLOAT ;

\ WMO weather codes, roughly
: SKY ( code -- )
  DUP 0= IF DROP ." Clear sky" EXIT THEN
  DUP 3 <= IF DROP ." Partly cloudy" EXIT THEN
  DUP 48 <= IF DROP ." Fog" EXIT THEN
  DUP 57 <= IF DROP ." Drizzle" EXIT THEN
  DUP 67 <= IF DROP ." Rain" EXIT THEN
  DUP 77 <= IF DROP ." Snow" EXIT THEN
  DUP 82 <= IF DROP ." Rain showers" EXIT THEN
  DUP 86 <= IF DROP ." Snow showers" EXIT THEN
  DROP ." Thunderstorm" ;

: .1 ( F: r -- )  10E0 F* FROUND F>S S>D TUCK DABS <# # [CHAR] . HOLD #S ROT SIGN #> TYPE ;

: WEATHER ( -- )
  WIFI? 0= IF ." Not connected: try WIFI-SETUP" CR EXIT THEN
  FORECAST-URL FETCH
  CR ." Weather at " LAT COUNT TYPE ." , " LON COUNT TYPE CR
  S\" \"temperature_2m\":" CURRENT IF ."   " .1 176 EMIT ." C" THEN
  S\" \"relative_humidity_2m\":" CURRENT IF ."   humidity " F>S . ." %" THEN
  CR
  S\" \"wind_speed_10m\":" CURRENT IF ."   wind " .1 ."  km/h  " THEN
  S\" \"weather_code\":" CURRENT IF F>S SKY THEN CR ;

CR .( Type WEATHER, after setting your LOCATION.) CR
