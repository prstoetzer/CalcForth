\ stars.fs -- the night sky: the stars to magnitude 5, the shapes of some
\ constellations, the planets, the Moon and the Sun, as they are from a
\ place at a time, on a round chart of the whole sky (the zenith in the
\ middle, the horizon round the edge, north at the top and east on the
\ left, as if held overhead); and a list of where the planets are.
\ A CalcForth World program: WORLD, or  INCLUDE apps/world/stars.fs  then  STARS
\ Keys: Left/Right an hour; Up/Down a day; N now; P a place; Tab the
\ planets' list; L lines and names; M fainter or brighter stars; F1; Esc.
\ The stars are from the Yale Bright Star Catalogue (Hoffleit and Warren,
\ 1991), made into apps/world/stars.dat by tools/star-data.py.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/time.fs
REQUIRE apps/lib/places.fs
REQUIRE apps/lib/station.fs
DECIMAL

\ ---------------------------------------------------------------- the data
0 VALUE SKY   0 VALUE #SKY-STARS   0 VALUE LINES-AT   0 VALUE NAMES-AT   0 VALUE CONS-AT
: SW@ ( addr -- n )  W@ DUP $8000 AND IF $10000 - THEN ;
: LOAD-SKY ( -- flag )
  S" apps/world/stars.dat" R/O OPEN-FILE IF DROP FALSE EXIT THEN {: f | size :}
  f FILE-SIZE DROP D>S TO size
  size ALLOCATE IF DROP f CLOSE-FILE DROP FALSE EXIT THEN TO SKY
  SKY size f READ-FILE 2DROP  f CLOSE-FILE DROP
  SKY 4 + W@ TO #SKY-STARS  SKY 6 + #SKY-STARS 6 * + TO LINES-AT
  LINES-AT 2 + LINES-AT W@ 4 * + TO NAMES-AT
  NAMES-AT DUP W@ >R 2 + R> 0 ?DO 2 + COUNT + LOOP TO CONS-AT  TRUE ;
: STAR ( i -- addr )  6 * SKY + 6 + ;
: STAR-RA ( i -- ) ( F: -- rad )  STAR W@ S>F 65536E0 F/ TWOPI F* ;
: STAR-DEC ( i -- ) ( F: -- rad )  STAR 2 + SW@ S>F 100E0 F/ DEG2RAD F* ;
: STAR-MAG ( i -- ) ( F: -- v )  STAR 4 + C@ S>F 30E0 F/ 2E0 F- ;
: STAR-COLOR ( i -- color )
  STAR 5 + C@ CASE 0 OF CYAN ENDOF 1 OF WHITE ENDOF 2 OF YELLOW ENDOF >R ORANGE R> ENDCASE ;

\ ---------------------------------------------------------------- the sky from a place
FVALUES P-LAT P-LON LST SLAT CLAT ALT AZ T-JD SD CD SH CH XE YE ZE
0 VALUE SKY-X   0 VALUE SKY-Y   160 VALUE CX   156 VALUE CY   132 VALUE RADIUS   \ room for N above and S below
: SET-SKY ( F: jd -- )   \ the time; the place is P-LAT P-LON
  FDUP TO T-JD  GMST P-LON DEG2RAD F* F+ TO LST
  P-LAT DEG2RAD F* FDUP FSIN TO SLAT FCOS TO CLAT ;
: ALTAZ ( F: ra dec -- )   \ radians, into ALT and AZ (degrees)
  FDUP FSIN TO SD FCOS TO CD  LST FSWAP F- FSINCOS TO CH TO SH
  SLAT SD F* CLAT CD F* CH F* F+ -1E0 FMAX 1E0 FMIN FASIN RAD>DEG TO ALT
  CD SH F* FNEGATE  SD CLAT F* CD CH F* SLAT F* F-  FATAN2 RAD>DEG 360E0 F+ 360E0 FMOD TO AZ ;
: PLACE-XY ( -- flag )   \ ALT AZ to the chart: SKY-X SKY-Y; false below the horizon
  ALT F0< IF FALSE EXIT THEN
  90E0 ALT F- 90E0 F/ RADIUS S>F F*  AZ DEG2RAD F* FSINCOS     ( F: r sin cos )
  2 FPICK F* F>S CY SWAP - TO SKY-Y  F* F>S CX SWAP - TO SKY-X  TRUE ;
: STAR-XY ( i -- flag )  DUP STAR-RA STAR-DEC ALTAZ PLACE-XY ;
: XYZ>RADEC ( F: x y z -- ra dec )   \ equatorial coordinates to angles (radians)
  TO ZE TO YE TO XE  YE XE FATAN2  ZE XE YE FHYPOT FATAN2 ;

\ ---------------------------------------------------------------- the planets
\ Paul Schlyter's elements: N i w a e M (degrees and AU), then how much
\ each grows a day, for days from 1999 December 31, 0h
CREATE ORBITS
  48.3313E0 F, 7.0047E0 F, 29.1241E0 F, 0.387098E0 F, 0.205635E0 F, 168.6562E0 F,
  3.24587E-5 F, 5.00E-8 F, 1.01444E-5 F, 0E0 F, 5.59E-10 F, 4.0923344368E0 F,
  76.6799E0 F, 3.3946E0 F, 54.8910E0 F, 0.723330E0 F, 0.006773E0 F, 48.0052E0 F,
  2.46590E-5 F, 2.75E-8 F, 1.38374E-5 F, 0E0 F, -1.302E-9 F, 1.6021302244E0 F,
  49.5574E0 F, 1.8497E0 F, 286.5016E0 F, 1.523688E0 F, 0.093405E0 F, 18.6021E0 F,
  2.11081E-5 F, -1.78E-8 F, 2.92961E-5 F, 0E0 F, 2.516E-9 F, 0.5240207766E0 F,
  100.4542E0 F, 1.3030E0 F, 273.8777E0 F, 5.20256E0 F, 0.048498E0 F, 19.8950E0 F,
  2.76854E-5 F, -1.557E-7 F, 1.64505E-5 F, 0E0 F, 4.469E-9 F, 0.0830853001E0 F,
  113.6634E0 F, 2.4886E0 F, 339.3939E0 F, 9.55475E0 F, 0.055546E0 F, 316.9670E0 F,
  2.38980E-5 F, -1.081E-7 F, 2.97661E-5 F, 0E0 F, -9.499E-9 F, 0.0334442282E0 F,
FVALUES DD EE MM EA XV YV RR VV XS YS XG YG ZG NN II WV SE CE
: ELEMENT ( planet k -- ) ( F: -- value )
  SWAP 12 * + FLOATS ORBITS +  DUP F@  6 FLOATS + F@ DD F* F+ ;
: KEPLER ( -- )   \ the eccentric anomaly EA from MM (radians) and EE
  MM EE MM FSIN F* 1E0 EE MM FCOS F* F+ F* F+ TO EA
  5 0 DO EA  EA EE EA FSIN F* F- MM F-  1E0 EE EA FCOS F* F- F/  F- TO EA LOOP ;
: IN-ORBIT ( F: a -- )   \ RR and VV, the distance and true anomaly, from EA
  FDUP EA FCOS EE F- F* TO XV  1E0 EE FSQUARE F- FSQRT EA FSIN F* F* TO YV
  YV XV FATAN2 TO VV  XV FSQUARE YV FSQUARE F+ FSQRT TO RR ;
: SUN-PLACE ( -- )   \ the Sun seen from the Earth: XS YS (AU, ecliptic)
  0.016709E0 -1.151E-9 DD F* F+ TO EE  356.0470E0 0.9856002585E0 DD F* F+ DEG2RAD F* TO MM
  KEPLER 1E0 IN-ORBIT
  VV 282.9404E0 4.70935E-5 DD F* F+ DEG2RAD F* F+ FSINCOS RR F* TO XS RR F* TO YS ;
: PLANET-RADEC ( n -- ) ( F: jd -- ra dec )   \ 0 Mercury, 1 Venus, 2 Mars, 3 Jupiter, 4 Saturn
  2451543.5E0 F- TO DD  SUN-PLACE
  DUP 4 ELEMENT TO EE  DUP 5 ELEMENT DEG2RAD F* TO MM  KEPLER  DUP 3 ELEMENT IN-ORBIT
  DUP 0 ELEMENT DEG2RAD F* TO NN  DUP 1 ELEMENT DEG2RAD F* TO II  2 ELEMENT DEG2RAD F* VV F+ TO WV
  NN FCOS WV FCOS F* NN FSIN WV FSIN F* II FCOS F* F- RR F* XS F+ TO XG
  NN FSIN WV FCOS F* NN FCOS WV FSIN F* II FCOS F* F+ RR F* YS F+ TO YG
  WV FSIN II FSIN F* RR F* TO ZG
  23.4393E0 3.563E-7 DD F* F- DEG2RAD F* FSINCOS TO CE TO SE
  XG  YG CE F* ZG SE F* F-  YG SE F* ZG CE F* F+  XYZ>RADEC ;
: BODY$ ( n -- c-addr u )   \ 0-4 the planets, 5 the Moon, 6 the Sun
  CASE 0 OF S" Mercury" ENDOF 1 OF S" Venus" ENDOF 2 OF S" Mars" ENDOF 3 OF S" Jupiter" ENDOF
    4 OF S" Saturn" ENDOF 5 OF S" Moon" ENDOF >R S" Sun" R> ENDCASE ;
: BODY-COLOR ( n -- color )
  CASE 0 OF LIGHT-GRAY ENDOF 1 OF WHITE ENDOF 2 OF RED ENDOF 3 OF ORANGE ENDOF
    4 OF YELLOW ENDOF 5 OF WHITE ENDOF >R YELLOW R> ENDCASE ;
: BODY-ALTAZ ( n -- )   \ ALT and AZ of a body, now (T-JD)
  DUP 5 = IF DROP T-JD MOON-ECI XYZ>RADEC ALTAZ EXIT THEN
  DUP 6 = IF DROP T-JD SUN-ECI XYZ>RADEC ALTAZ EXIT THEN
  T-JD PLANET-RADEC ALTAZ ;

\ ---------------------------------------------------------------- the chart
0 VALUE HOURS   0 VALUE LINES?   TRUE VALUE NAMES?   45 VALUE MAG-LIMIT   0 VALUE VIEW
CREATE TIME-NOTE 40 ALLOT
: SKY-JD ( F: -- jd )  NOW HOURS S>F 24E0 F/ F+ ;
: LOCAL$ ( -- c-addr u )   \ the time shown, in the place's time zone (else the PicoCalc's)
  SKY-JD 2440587.5E0 F- 86400E0 F* F>S
  PLACE-TZ C@ IF PLACE-TZ COUNT TZ-LOCAL ELSE LOCAL-NOW UNIX-NOW - + THEN
  <$ DUP SECS>DAYS DAY-MONTH$ $+ BL $C+ HH:MM$ $+ $> ;
: SKY-COLOR ( -- color )   \ the Sun's height
  6 BODY-ALTAZ ALT FDUP F0> IF FDROP BLUE EXIT THEN -6E0 F> IF NAVY ELSE BLACK THEN ;
: DRAW-LINES ( -- )
  DARK-GRAY COLOR
  LINES-AT W@ 0 ?DO LINES-AT 2 + I 4 * + DUP W@ STAR-XY IF SKY-X SKY-Y
      ROT 2 + W@ STAR-XY IF SKY-X SKY-Y LINE ELSE 2DROP THEN ELSE DROP THEN LOOP ;
: DRAW-STARS ( -- )
  #SKY-STARS 0 ?DO
    I STAR 4 + C@ MAG-LIMIT 2 + 30 * 10 / > IF LEAVE THEN      \ they are brightest first
    I STAR-XY IF I STAR-COLOR COLOR
      I STAR-MAG FDUP 0.5E0 F< IF FDROP SKY-X SKY-Y 2 FILL-CIRCLE ELSE
        FDUP 1.5E0 F< IF FDROP SKY-X 1- SKY-Y 1- 3 3 FILL-RECT ELSE
        3E0 F< IF SKY-X SKY-Y 2 2 FILL-RECT ELSE SKY-X SKY-Y 1 1 FILL-RECT THEN THEN THEN
    THEN
  LOOP ;
: TAG ( c-addr u dx dy -- )   \ a name beside SKY-X SKY-Y: on the right, or on the left by the edge
  {: a u dx dy :}
  SKY-X dx + u 6 * + 319 > IF SKY-X dx - u 6 * - ELSE SKY-X dx + THEN  SKY-Y dy +  a u GTEXT ;
: DRAW-NAMES ( -- )
  GRAY COLOR
  NAMES-AT DUP W@ >R 2 + R> 0 ?DO DUP W@ STAR-XY IF DUP 2 + COUNT 4 -6 TAG THEN
    2 + COUNT + LOOP DROP
  DARK-GRAY COLOR
  CONS-AT DUP W@ >R 2 + R> 0 ?DO DUP W@ S>F 65536E0 F/ TWOPI F* DUP 2 + SW@ S>F 100E0 F/ DEG2RAD F*
    ALTAZ PLACE-XY IF SKY-X 9 - SKY-Y 6 - 2 PICK 4 + 3 GTEXT THEN 7 + LOOP DROP ;
: DRAW-BODIES ( -- )
  7 0 DO I BODY-ALTAZ PLACE-XY IF I BODY-COLOR COLOR
    SKY-X SKY-Y I 5 = IF 4 ELSE I 6 = IF 5 ELSE 2 THEN THEN FILL-CIRCLE
    I 6 < IF I BODY$ 5 4 TAG THEN THEN LOOP ;
\ The place on the left and the time on the right
: SKY-TITLE ( -- )  <$ PLACE-NAME COUNT 24 MIN $+  53 LOCAL$ NIP - $PAD  LOCAL$ $+ $> TITLE-BAR ;
: CHART ( -- )
  BLACK FILL-SCREEN BLACK TEXT-BG !
  SKY-TITLE
  SKY-JD SET-SKY
  SKY-COLOR COLOR CX CY RADIUS FILL-CIRCLE  GRAY COLOR CX CY RADIUS CIRCLE
  LIGHT-GRAY COLOR CX 3 - CY RADIUS - 12 - S" N" XY-TEXT  CX 3 - CY RADIUS + 1+ S" S" XY-TEXT
  CX RADIUS - 10 - CY 6 - S" E" XY-TEXT  CX RADIUS + 4 + CY 6 - S" W" XY-TEXT
  LINES? IF DRAW-LINES THEN
  DRAW-STARS
  NAMES? IF DRAW-NAMES THEN
  DRAW-BODIES
  S" Left/Right hour, Up/Down day, N, P, Tab, L, M, Esc" KEY-BAR ;
: COMPASS$ ( F: az -- ) ( -- c-addr u )
  22.5E0 F+ 45E0 F/ F>S 8 MOD 2* S" N NEE SES SWW NW" DROP + 2 -TRAILING ;
: BODY-ROW ( n row -- )
  {: n row :}
  n BODY-ALTAZ
  n BODY-COLOR COLOR 1 row n BODY$ AT-TEXT
  WHITE COLOR $CLEAR ALT 1 F>$ $+ S"  deg up, " $+ AZ FDUP 0 F>$ $+ S"  deg " $+ COMPASS$ $+
  ALT F0< IF S"   (below horizon)" $+ THEN 10 row 43 $AT-FIELD ;
: LIST-VIEW ( -- )
  BLACK FILL-SCREEN BLACK TEXT-BG !
  SKY-TITLE
  SKY-JD SET-SKY
  GRAY COLOR 1 2 S" Height and direction (azimuth from north)" AT-TEXT
  7 0 DO I 6 SWAP - I 2* 4 + BODY-ROW LOOP
  S" Left/Right hour, Up/Down day, N, P, Tab chart, Esc" KEY-BAR ;
: ASK-PLACE ( -- )
  S" A city, a locator, or a latitude and longitude:" ASK-LINE
  IF PLACE? IF TO P-LON TO P-LAT THEN ELSE 2DROP THEN ;
: STARS-HELP ( -- )
  S" The night sky" TEXT-PAGE
  S" The chart is the whole sky, as if held overhead:" PAGE-LINE
  S" the zenith is in the middle, the horizon round the" PAGE-LINE
  S" edge, north at the top and east on the left. The" PAGE-LINE
  S" stars (to magnitude 5; M shows fewer) are coloured" PAGE-LINE
  S" by their temperature; L draws some constellations'" PAGE-LINE
  S" shapes, and names the brightest stars and the" PAGE-LINE
  S" constellations. The planets, the Moon and the Sun" PAGE-LINE
  S" are named; the sky is blue by day." PAGE-LINE
  S" " PAGE-LINE
  S" Left and Right move an hour, Up and Down a day, N" PAGE-LINE
  S" back to now. P chooses a place (to start with, My" PAGE-LINE
  S" station's). Tab lists where the planets are." PAGE-LINE
  S" " PAGE-LINE
  S" Stars: the Yale Bright Star Catalogue. Planets: Paul" PAGE-LINE
  S" Schlyter's method, good to about a tenth of a degree." PAGE-LINE
  WAIT-PAGE ;
: STARS ( -- )
  LOAD-SKY 0= IF S" apps/world/stars.dat is missing" TYPE CR EXIT THEN
  APP-SCREEN  STATION-LOAD  0 PLACE-TZ C!
  MY-QTH IF TO P-LON TO P-LAT S" My station" ELSE 51.48E0 TO P-LAT 0E0 TO P-LON S" Greenwich" THEN
  PLACE-NAME 34 PLACE-MAX  0 TO HOURS  0 TO VIEW
  BEGIN
    VIEW IF LIST-VIEW ELSE CHART THEN
    GETKEY CASE
      K-RIGHT OF HOURS 1+ TO HOURS ENDOF  K-LEFT OF HOURS 1- TO HOURS ENDOF
      K-UP OF HOURS 24 + TO HOURS ENDOF   K-DOWN OF HOURS 24 - TO HOURS ENDOF
      [CHAR] n OF 0 TO HOURS ENDOF  [CHAR] N OF 0 TO HOURS ENDOF
      [CHAR] p OF ASK-PLACE ENDOF  [CHAR] P OF ASK-PLACE ENDOF
      K-TAB OF VIEW 0= TO VIEW ENDOF
      [CHAR] l OF LINES? 0= TO LINES? ENDOF  [CHAR] L OF LINES? 0= TO LINES? ENDOF
      [CHAR] m OF MAG-LIMIT 10 - DUP 20 < IF DROP 50 THEN TO MAG-LIMIT ENDOF
      [CHAR] M OF MAG-LIMIT 10 - DUP 20 < IF DROP 50 THEN TO MAG-LIMIT ENDOF
      K-F1 OF STARS-HELP ENDOF
      K-ESC OF SKY FREE DROP END-APP-SCREEN EXIT ENDOF
    ENDCASE
  AGAIN ;
