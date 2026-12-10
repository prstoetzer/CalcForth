\ maidenhead.fs -- Maidenhead grid locators, and distance and bearing
\ CalcForth apps library.   REQUIRE apps/lib/maidenhead.fs
\
\   S" FN31pr" GRID>LATLON DROP F. F.     \ the centre of a square: 41.729 -72.708
\   41.7E0 -72.7E0 6 LATLON>GRID TYPE      \ FN31pr
\   S" FN31pr" GRID>QTH DROP               \ use it as the observer's position
\   S" FN31" S" JO01" GRID-DIST DROP F. F. \ km and degrees from the first to the second
\
\ Locators can have 2, 4, 6, 8 or 10 characters (field, square, subsquare,
\ extended square and extended subsquare), in either case.

REQUIRE apps/lib/astro.fs
DECIMAL

WORDLIST CONSTANT GRID-WORDS
GET-ORDER GRID-WORDS SWAP 1+ SET-ORDER
GET-CURRENT GRID-WORDS SET-CURRENT

FVALUES LON LAT WLON WLAT DIST
: LETTER ( char max -- n flag )  >R >UPPER [CHAR] A - DUP 0 R> WITHIN ;   \ A.. in either case
: DIGIT ( char -- n flag )  [CHAR] 0 - DUP 0 10 WITHIN ;

\ One pair of characters: the size of its squares, in degrees of longitude
\ (latitude squares are half as tall), shrinks by 18, 10, 24, 10, 24
CREATE DIVS  18 , 10 , 24 , 10 , 24 ,

SET-CURRENT

: GRID>LATLON ( c-addr u -- flag ) ( F: -- lat lon | )   \ the centre of a square
  DUP 2 < OVER 10 > OR OVER 1 AND OR IF 2DROP FALSE EXIT THEN
  -180E0 TO LON  -90E0 TO LAT  360E0 TO WLON  180E0 TO WLAT
  2/ 0 ?DO                                            ( c-addr )
    DIVS I CELLS + @ DUP S>F WLON FSWAP F/ TO WLON  S>F WLAT FSWAP F/ TO WLAT
    DUP C@  OVER 1+ C@                                ( c-addr c1 c2 )
    I 1 AND IF  DIGIT ROT DIGIT  ELSE  I IF 24 ELSE 18 THEN DUP >R LETTER ROT R> LETTER  THEN
    ( c-addr n2 f2 n1 f1 )
    ROT AND 0= IF 2DROP DROP UNLOOP FALSE EXIT THEN
    S>F WLON F* LON F+ TO LON  S>F WLAT F* LAT F+ TO LAT
    2 +
  LOOP DROP
  LAT WLAT F2/ F+  LON WLON F2/ F+  TRUE ;

: LATLON>GRID ( n -- c-addr u ) ( F: lat lon -- )   \ n characters: 2 4 6 8 or 10
  2 MAX 10 MIN -2 AND >R
  180E0 F+ 0E0 FMAX 359.9999999E0 FMIN TO LON
  90E0 F+ 0E0 FMAX 179.9999999E0 FMIN TO LAT
  360E0 TO WLON  180E0 TO WLAT  <$
  R> 2/ 0 ?DO
    DIVS I CELLS + @ DUP S>F WLON FSWAP F/ TO WLON  S>F WLAT FSWAP F/ TO WLAT
    LON WLON F/ FLOOR FDUP WLON F* LON FSWAP F- TO LON F>S
    LAT WLAT F/ FLOOR FDUP WLAT F* LAT FSWAP F- TO LAT F>S
    I 1 AND IF [CHAR] 0 ELSE I IF [CHAR] a ELSE [CHAR] A THEN THEN
    TUCK + >R + $C+ R> $C+
  LOOP $> ;

: GRID>QTH ( c-addr u -- flag )   \ observer at the centre of a square; height unchanged
  GRID>LATLON IF QTH-ALT QTH! TRUE ELSE FALSE THEN ;

: QTH>GRID ( n -- c-addr u )   QTH-LAT QTH-LON LATLON>GRID ;

\ Great-circle distance (km, on a sphere of radius 6371 km) and the
\ initial bearing (degrees from north) from point 1 to point 2
6371.0E0 FCONSTANT EARTH-R

: GC-DIST ( F: lat1 lon1 lat2 lon2 -- km )
  DEG2RAD F* TO WLON  DEG2RAD F* TO WLAT  DEG2RAD F* TO LON  DEG2RAD F* TO LAT
  WLAT LAT F- F2/ FSIN FSQUARE
  LAT FCOS WLAT FCOS F* WLON LON F- F2/ FSIN FSQUARE F* F+
  FSQRT 1E0 FMIN FASIN F2* EARTH-R F* ;

: GC-BEARING ( F: lat1 lon1 lat2 lon2 -- deg )
  DEG2RAD F* TO WLON  DEG2RAD F* TO WLAT  DEG2RAD F* TO LON  DEG2RAD F* TO LAT
  WLON LON F- FSIN WLAT FCOS F*
  LAT FCOS WLAT FSIN F*  LAT FSIN WLAT FCOS F* WLON LON F- FCOS F* F-
  FATAN2 RAD>DEG WRAP360 ;

: GRID-DIST ( c-addr1 u1 c-addr2 u2 -- flag ) ( F: -- km bearing | )
  2SWAP GRID>LATLON 0= IF 2DROP FALSE EXIT THEN
  GRID>LATLON 0= IF FDROP FDROP FALSE EXIT THEN        ( F: lat1 lon1 lat2 lon2 )
  3 FPICK 3 FPICK 3 FPICK 3 FPICK GC-DIST  TO DIST
  GC-BEARING DIST FSWAP TRUE ;

PREVIOUS

\ The location SatTrack saved, if it has
CREATE QTH-TEXT 130 ALLOT
: SATTRACK-QTH ( -- flag ) ( F: -- lat lon | )
  S" apps/sattrack/sattrack.cfg" R/O OPEN-FILE IF DROP FALSE EXIT THEN >R
  BEGIN QTH-TEXT 128 R@ READ-LINE 0= AND WHILE
    QTH-TEXT SWAP -TRAILING  DUP 8 > IF 2DUP + 8 - 8 S" LOCATION" COMPARE 0= ELSE FALSE THEN
    IF NEXT-TOKEN >FLOAT IF NEXT-TOKEN >FLOAT IF
         2DROP R> CLOSE-FILE DROP TRUE EXIT THEN FDROP THEN THEN
    2DROP
  REPEAT DROP R> CLOSE-FILE DROP FALSE ;
