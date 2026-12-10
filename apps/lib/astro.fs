\ astro.fs -- dates and times, Earth rotation, the observer, look angles,
\ the Sun and the Moon.
\ CalcForth apps library.   REQUIRE apps/lib/astro.fs
\
\ Times are Julian dates (JD) in UTC, on the float stack: days since noon UT
\ on 1 January 4713 BC, so 2451545.0 is 2000-01-01 12:00 UTC. Angles in
\ the public words are degrees; positions are km in an Earth-centred
\ inertial frame (the TEME frame SGP4 uses, close enough to the true
\ equator and equinox of date for everything here).

REQUIRE apps/lib/util.fs
DECIMAL

\ ---------------------------------------------------------------- dates

: YMD>JDN ( day month year -- jdn )   \ Julian day number (Gregorian calendar)
  {: d m y | a yy mm :}
  14 m - 12 / TO a   y 4800 + a - TO yy   m 12 a * + 3 - TO mm
  d  153 mm * 2 + 5 / +  365 yy * +  yy 4 / +  yy 100 / -  yy 400 / +  32045 - ;

: UTC>JD ( sec min hour day month year -- ) ( F: -- jd )
  YMD>JDN S>F 0.5E0 F-  3600 * SWAP 60 * + +  S>F 86400E0 F/ F+ ;

\ Back to the calendar, rounded to the nearest second
: JD>UTC ( F: jd -- ) ( -- sec min hour day month year )
  0.5E0 F+ 86400E0 F* 0.5E0 F+ FLOOR
  FDUP 86400E0 F/ FLOOR FTUCK 86400E0 F* F-  F>S  60 /MOD 60 /MOD   ( sec min hour )
  F>S {: z | al a b c d e m :}
  z 100 * 186721625 - 3652425 / TO al
  z 1+ al + al 4 / - TO a   a 1524 + TO b
  b 100 * 12210 - 36525 / TO c   c 36525 * 100 / TO d
  b d - 10000 * 306001 / TO e
  b d -  e 306001 * 10000 / -            ( sec min hour day )
  e 14 < IF e 1- ELSE e 13 - THEN TO m
  m  m 2 > IF c 4716 - ELSE c 4715 - THEN ;

: DAY-OF-WEEK ( F: jd -- ) ( -- n )     \ 0 Sunday ... 6 Saturday
  0.5E0 F+ FLOOR F>S 1+ 7 MOD ;

\ ---------------------------------------------------------------- the clock

\ NOW is the time from the PicoCalc's clock, in UTC, with milliseconds from
\ TICKS, plus TIME-OFFSET days (to look ahead or back). Programs can make
\ NOW give any time with  :NONAME ( F: -- jd ) ... ; IS NOW
0E0 FVALUE TIME-OFFSET
VARIABLE LAST-SEC   -1 LAST-SEC !   VARIABLE SEC-TICKS
: CLOCK-JD ( F: -- jd )
  UTC-TIME&DATE  5 PICK DUP LAST-SEC @ <> IF LAST-SEC ! TICKS SEC-TICKS ! ELSE DROP THEN
  UTC>JD  TICKS SEC-TICKS @ - 0 MAX 999 MIN S>F 86400000E0 F/ F+ ;
DEFER NOW ( F: -- jd )
:NONAME CLOCK-JD TIME-OFFSET F+ ; IS NOW

\ Local time: the offset the clock uses now (TZ or TIMEZONE), in days
: LOCAL-OFFSET ( F: -- days )  TIMEZONE@ S>F 1440E0 F/ ;

\ ---------------------------------------------------------------- dates as text

: (DATE$) ( day month year -- )   4 N>$0 $+ [CHAR] - $C+ 2 N>$0 $+ [CHAR] - $C+ 2 N>$0 $+ ;
: (TIME$) ( sec min hour -- )      2 N>$0 $+ [CHAR] : $C+ 2 N>$0 $+ [CHAR] : $C+ 2 N>$0 $+ ;
: JD>$ ( F: jd -- ) ( -- c-addr u )        \ 2026-12-10 06:45:12
  <$ JD>UTC (DATE$) BL $C+ (TIME$) $> ;
: JD>HMS$ ( F: jd -- ) ( -- c-addr u )     \ 06:45:12
  <$ JD>UTC DROP 2DROP (TIME$) $> ;
: JD>HM$ ( F: jd -- ) ( -- c-addr u )      \ 06:45
  30E0 86400E0 F/ F+  <$ JD>UTC DROP 2DROP ROT DROP
  2 N>$0 $+ [CHAR] : $C+ 2 N>$0 $+ $> ;
: JD>MD$ ( F: jd -- ) ( -- c-addr u )      \ 12-10
  <$ JD>UTC DROP 2 N>$0 $+ [CHAR] - $C+ 2 N>$0 $+ DROP 2DROP $> ;
: .JD ( F: jd -- )  JD>$ TYPE ;

\ A length of time (days) as text: 1:05:09, or 12:07 under an hour
: DURATION$ ( F: days -- ) ( -- c-addr u )
  86400E0 F* FROUND F>S ABS  60 /MOD 60 /MOD  <$
  ?DUP IF N>$ $+ [CHAR] : $C+ 2 N>$0 $+ ELSE N>$ $+ THEN
  [CHAR] : $C+ 2 N>$0 $+ $> ;

\ ---------------------------------------------------------------- Earth rotation

\ Greenwich mean sidereal time, the IAU 1982 formula SGP4 uses
: GMST ( F: jd -- rad )
  2451545E0 F- 36525E0 F/  FDUP FDUP F* FOVER F*  -6.2E-6 F*     ( t t3' )
  FOVER FDUP F* 0.093104E0 F* F+                                   ( t a )
  FSWAP 3164400184.812866E0 F* F+  67310.54841E0 F+                ( seconds )
  DEG2RAD F* 240E0 F/ TWOPI FWRAP ;

\ ---------------------------------------------------------------- the observer

6378.137E0           FCONSTANT EARTH-A      \ WGS-84 equatorial radius, km
1E0 298.257223563E0 F/ FCONSTANT EARTH-F    \ flattening
7.292115E-5          FCONSTANT EARTH-W      \ rotation, rad/s

0E0 FVALUE QTH-LAT    \ the observer: latitude, degrees north
0E0 FVALUE QTH-LON    \ longitude, degrees east
0E0 FVALUE QTH-ALT    \ height above the ellipsoid, metres

WORDLIST CONSTANT ASTRO-WORDS
GET-ORDER ASTRO-WORDS SWAP 1+ SET-ORDER
GET-CURRENT ASTRO-WORDS SET-CURRENT

FVALUES SINLAT COSLAT QTH-RC QTH-ZC       \ precomputed for the observer
FVALUES THETA SINT COST OX OY OZ RX RY RZ RVX RVY RVZ RNG TOPS TOPE TOPZ TMPJD

SET-CURRENT

: QTH! ( F: lat lon metres -- )   \ set the observer's position
  TO QTH-ALT TO QTH-LON TO QTH-LAT
  QTH-LAT DEG2RAD F* FSINCOS TO COSLAT TO SINLAT
  1E0 EARTH-F 2E0 F- EARTH-F F* SINLAT FSQUARE F* F+ FSQRT 1/F   ( c )
  FDUP EARTH-A F* QTH-ALT 1000E0 F/ F+ COSLAT F* TO QTH-RC        \ (a c + h) cos lat
  1E0 EARTH-F F- FSQUARE F* EARTH-A F* QTH-ALT 1000E0 F/ F+ SINLAT F* TO QTH-ZC ;

0E0 FVALUE LOOK-AZ      \ results of LOOK: azimuth, degrees from north
0E0 FVALUE LOOK-EL      \ elevation, degrees
0E0 FVALUE LOOK-RANGE   \ distance, km
0E0 FVALUE LOOK-RATE    \ range rate, km/s (positive: going away)

\ Look angles from the observer to an object at x y z (km) moving at
\ vx vy vz (km/s, 0 for the Sun or Moon), at time jd
: LOOK ( F: x y z vx vy vz jd -- )
  GMST QTH-LON DEG2RAD F* F+ TO THETA
  TO RVZ TO RVY TO RVX  TO RZ TO RY TO RX
  THETA FSINCOS TO COST TO SINT
  QTH-RC COST F* TO OX   QTH-RC SINT F* TO OY   QTH-ZC TO OZ
  RX OX F- TO RX   RY OY F- TO RY   RZ OZ F- TO RZ
  RVX EARTH-W OY F* F+ TO RVX   RVY EARTH-W OX F* F- TO RVY   \ less the observer's own motion
  RX FSQUARE RY FSQUARE F+ RZ FSQUARE F+ FSQRT TO RNG
  RNG TO LOOK-RANGE
  RX RVX F* RY RVY F* F+ RZ RVZ F* F+ RNG F/ TO LOOK-RATE
  SINLAT COST F* RX F*  SINLAT SINT F* RY F* F+  COSLAT RZ F* F- TO TOPS
  SINT FNEGATE RX F*  COST RY F* F+ TO TOPE
  COSLAT COST F* RX F*  COSLAT SINT F* RY F* F+  SINLAT RZ F* F+ TO TOPZ
  TOPE TOPS FNEGATE FATAN2 RAD>DEG WRAP360 TO LOOK-AZ
  TOPZ RNG F/ FASIN RAD>DEG TO LOOK-EL ;

\ The point under an object at x y z (km) at time jd: geodetic latitude,
\ longitude (east, -180 to 180) and height (km)
: SUBPOINT ( F: x y z jd -- lat lon height )
  GMST TO THETA  TO RZ TO RY TO RX
  RX FSQUARE RY FSQUARE F+ FSQRT TO RNG
  EARTH-F 2E0 EARTH-F F- F* TO TOPE                   \ e squared
  RZ RNG FATAN2 TO TOPZ                               \ geocentric latitude to start
  10 0 DO
    TOPZ TO TOPS
    1E0 TOPE TOPS FSIN FSQUARE F* F- FSQRT 1/F TO OX  \ c = 1/sqrt(1 - e2 sin2 lat)
    RZ EARTH-A OX F* TOPE F* TOPS FSIN F* F+ RNG FATAN2 TO TOPZ
    TOPZ TOPS F- FABS 1E-10 F< IF LEAVE THEN
  LOOP
  1E0 TOPE TOPZ FSIN FSQUARE F* F- FSQRT 1/F TO OX
  TOPZ RAD>DEG
  RY RX FATAN2 THETA F- RAD>DEG WRAP180
  RNG TOPZ FCOS F/ EARTH-A OX F* F- ;

\ ---------------------------------------------------------------- Sun and Moon

149597870.7E0 FCONSTANT AU    \ km

\ The Sun, from the Astronomical Almanac's low-precision formulas (0.01 deg)
: SUN-ECI ( F: jd -- x y z )
  2451545E0 F-  FDUP 0.9856474E0 F* 280.460E0 F+ TO RX           \ mean longitude
  FDUP 0.9856003E0 F* 357.528E0 F+ DEG2RAD F* TO RY               \ mean anomaly
  -4E-7 F* 23.439E0 F+ DEG2RAD F* TO RZ                           \ obliquity
  RX 1.915E0 RY FSIN F* F+ 0.020E0 RY F2* FSIN F* F+ DEG2RAD F* TO THETA   \ ecliptic longitude
  1.00014E0 0.01671E0 RY FCOS F* F- 0.00014E0 RY F2* FCOS F* F- AU F* TO RNG
  THETA FCOS RNG F*
  THETA FSIN RNG F* RZ FCOS F*
  THETA FSIN RNG F* RZ FSIN F* ;

\ The Moon, from the same source (about 0.3 deg before parallax; LOOK then
\ corrects for the observer's position)
: (MOON) ( F: angle rate t -- r )  F* F+ DEG2RAD F* ;
: MOON-ECI ( F: jd -- x y z )
  2451545E0 F- 36525E0 F/ TO TOPS
  218.32E0 481267.881E0 TOPS F* F+
   135.0E0 477198.87E0 TOPS (MOON) FSIN 6.29E0 F* F+
   259.3E0 -413335.36E0 TOPS (MOON) FSIN -1.27E0 F* F+
   235.7E0 890534.22E0 TOPS (MOON) FSIN 0.66E0 F* F+
   269.9E0 954397.74E0 TOPS (MOON) FSIN 0.21E0 F* F+
   357.5E0 35999.05E0 TOPS (MOON) FSIN -0.19E0 F* F+
   186.5E0 966404.03E0 TOPS (MOON) FSIN -0.11E0 F* F+
  DEG2RAD F* TO RX                                                    \ ecliptic longitude
   93.3E0 483202.02E0 TOPS (MOON) FSIN 5.13E0 F*
   228.2E0 960400.89E0 TOPS (MOON) FSIN 0.28E0 F* F+
   318.3E0 6003.15E0 TOPS (MOON) FSIN -0.28E0 F* F+
   217.6E0 -407332.21E0 TOPS (MOON) FSIN -0.17E0 F* F+
  DEG2RAD F* TO RY                                                    \ latitude
  0.9508E0
   135.0E0 477198.87E0 TOPS (MOON) FCOS 0.0518E0 F* F+
   259.3E0 -413335.36E0 TOPS (MOON) FCOS 0.0095E0 F* F+
   235.7E0 890534.22E0 TOPS (MOON) FCOS 0.0078E0 F* F+
   269.9E0 954397.74E0 TOPS (MOON) FCOS 0.0028E0 F* F+
  DEG2RAD F* FSIN 1/F 6378.14E0 F* TO RNG                             \ distance, km
  23.439E0 DEG2RAD F* TO RZ                                           \ obliquity
  RY FCOS RX FCOS F* RNG F*
  RY FCOS RX FSIN F* RZ FCOS F*  RY FSIN RZ FSIN F* F-  RNG F*
  RY FCOS RX FSIN F* RZ FSIN F*  RY FSIN RZ FCOS F* F+  RNG F* ;

: SUN-AZEL ( F: jd -- az el )
  FDUP TO TMPJD SUN-ECI 0E0 0E0 0E0 TMPJD LOOK LOOK-AZ LOOK-EL ;
: MOON-AZEL ( F: jd -- az el )
  FDUP TO TMPJD MOON-ECI 0E0 0E0 0E0 TMPJD LOOK LOOK-AZ LOOK-EL ;

\ Is an object at x y z (km) in the Earth's shadow at time jd?
\ (umbra and penumbra, as in PREDICT)
696000E0 FCONSTANT SUN-RADIUS
: SHADOW? ( F: x y z jd -- ) ( -- flag )
  SUN-ECI TO TOPZ TO TOPE TO TOPS   TO RZ TO RY TO RX
  RX FSQUARE RY FSQUARE F+ RZ FSQUARE F+ FSQRT TO RNG
  6378.135E0 RNG F/ FASIN TO THETA                       \ the Earth's semi-diameter
  TOPS RX F- TO OX  TOPE RY F- TO OY  TOPZ RZ F- TO OZ   \ object to Sun
  OX FSQUARE OY FSQUARE F+ OZ FSQUARE F+ FSQRT TO SINT
  SUN-RADIUS SINT F/ FASIN TO COST                       \ the Sun's semi-diameter
  THETA COST F< IF FALSE EXIT THEN
  OX RX F* OY RY F* F+ OZ RZ F* F+ FNEGATE SINT RNG F* F/   \ cos of the angle between them
  -1E0 FMAX 1E0 FMIN FACOS  THETA COST F- FSWAP F- F0< 0= ;

PREVIOUS

\ ---------------------------------------------------------------- directions

: COMPASS ( F: az -- ) ( -- c-addr u )   \ N NNE NE ... NNW
  WRAP360 22.5E0 F/ 0.5E0 F+ F>S 16 MOD 3 *
  S" N  NNENE ENEE  ESESE SSES  SSWSW WSWW  WNWNW NNW" DROP + 3 -TRAILING ;
