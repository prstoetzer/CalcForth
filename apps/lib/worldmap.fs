\ worldmap.fs -- a world map with coastlines, and words to put things on
\ it: dots, footprint circles and the day/night line.
\ CalcForth apps library.   REQUIRE apps/lib/worldmap.fs
\
\   0 20 320 160 MAP-AT  DRAW-WORLD          \ the whole world, 320 x 160 pixels
\   RED COLOR  41.7E0 -72.7E0 2 MAP-DOT       \ a dot at a latitude and longitude
\   YELLOW COLOR  41.7E0 -72.7E0 2500E0 MAP-CIRCLE   \ everything within 2500 km
\   GRAY COLOR  NOW MAP-NIGHT                  \ where the Sun is setting or rising
\
\ The map is equirectangular (longitude across, latitude up), so a 2:1
\ rectangle keeps the proportions. The coastline comes from
\ apps/lib/world.dat (Natural Earth, public domain), read into the heap
\ (7 KB) the first time it is drawn.

REQUIRE apps/lib/astro.fs
DECIMAL

0 VALUE MAP-X  20 VALUE MAP-Y  320 VALUE MAP-W  160 VALUE MAP-H
: MAP-AT ( x y w h -- )  TO MAP-H TO MAP-W TO MAP-Y TO MAP-X ;

CREATE WORLD-FILE 64 ALLOT   S" apps/lib/world.dat" WORLD-FILE PLACE
0 VALUE WORLD    \ the coastline in the heap, once read

: LOAD-WORLD ( -- flag )
  WORLD IF TRUE EXIT THEN
  WORLD-FILE COUNT R/O OPEN-FILE IF DROP FALSE EXIT THEN {: fid | size :}
  fid FILE-SIZE 2DROP TO size
  size ALLOCATE IF DROP fid CLOSE-FILE DROP FALSE EXIT THEN TO WORLD
  WORLD size fid READ-FILE 2DROP  fid CLOSE-FILE DROP  TRUE ;

: LL>XY ( F: lat lon -- ) ( -- x y )   \ a place to a pixel
  180E0 F+ MAP-W S>F F* 360E0 F/ F>S MAP-X +
  90E0 FSWAP F- MAP-H S>F F* 180E0 F/ F>S MAP-Y + ;

WORDLIST CONSTANT MAP-WORDS
GET-ORDER MAP-WORDS SWAP 1+ SET-ORDER
GET-CURRENT MAP-WORDS SET-CURRENT

: S16@ ( addr -- n )  W@ DUP $8000 AND IF $10000 - THEN ;
: PT ( addr -- x y )   \ a point of the coastline (tenths of a degree) to a pixel
  DUP S16@ 1800 + MAP-W 3600 */ MAP-X +
  SWAP 2 + S16@ 900 SWAP - MAP-H 1800 */ MAP-Y + ;

FVALUES LAT0 LON0 RHO BRG LAT1 PX PY
0 VALUE LASTX  0 VALUE LASTY  0 VALUE FIRST?

\ Join points with lines, but not across the edge of the map
: LINE-TO ( x y -- )
  OVER LASTX - ABS MAP-W 2/ <  FIRST? 0= AND IF 2DUP LASTX LASTY LINE THEN
  TO LASTY TO LASTX  FALSE TO FIRST? ;

: HLINE ( y -- )  MAP-X SWAP 2DUP SWAP MAP-W + 1- SWAP LINE ;
: VLINE ( x -- )  MAP-Y 2DUP MAP-H + 1- LINE ;

SET-CURRENT

: DRAW-COAST ( -- )   \ in the current colour
  LOAD-WORLD 0= IF EXIT THEN
  WORLD {: a | n x y :}
  BEGIN a S16@ DUP TO n WHILE
    a 2 + PT TO y TO x  a 6 + TO a
    n 1 ?DO a PT 2DUP x y LINE TO y TO x  a 4 + TO a LOOP
  REPEAT ;

: DRAW-GRID ( step -- )   \ lines of latitude and longitude every step degrees
  {: s :}
  180 s / 1+ 0 ?DO  I s * MAP-H 180 */ MAP-Y +  MAP-H 1- MAP-Y + MIN  HLINE  LOOP
  360 s / 1+ 0 ?DO  I s * MAP-W 360 */ MAP-X +  MAP-W 1- MAP-X + MIN  VLINE  LOOP ;

: DRAW-WORLD ( -- )   \ ocean, grid and coastline in the map's rectangle
  NAVY COLOR MAP-X MAP-Y MAP-W MAP-H FILL-RECT
  DARK-GRAY COLOR 30 DRAW-GRID
  DARK-GREEN COLOR DRAW-COAST ;

: MAP-DOT ( F: lat lon -- ) ( r -- )   \ a filled circle, in the current colour
  >R LL>XY R> FILL-CIRCLE ;

\ Lines across the map, for tracks: MAP-PEN-UP, then MAP-LINE-TO for each point
: MAP-PEN-UP ( -- )  TRUE TO FIRST? ;
: MAP-LINE-TO ( F: lat lon -- )  LL>XY LINE-TO ;

\ The small circle of points rho km (along the ground) from lat lon: a
\ satellite's footprint, or a radio range
: MAP-CIRCLE ( F: lat lon km -- )
  6371E0 F/ TO RHO  DEG2RAD F* TO LON0  DEG2RAD F* TO LAT0  TRUE TO FIRST?
  37 0 DO
    I 10 * S>F DEG2RAD F* TO BRG
    LAT0 FSIN RHO FCOS F*  LAT0 FCOS RHO FSIN F* BRG FCOS F* F+ FASIN TO LAT1
    BRG FSIN RHO FSIN F* LAT0 FCOS F*  RHO FCOS LAT0 FSIN LAT1 FSIN F* F- FATAN2 LON0 F+
    LAT1 RAD>DEG FSWAP RAD>DEG WRAP180 LL>XY LINE-TO
  LOOP ;

\ The line between day and night at time jd
: MAP-NIGHT ( F: jd -- )
  FDUP SUN-ECI 3 FPICK SUBPOINT FDROP TO LON0 TO LAT0 FDROP
  LAT0 DEG2RAD F* FTAN FDUP FABS 1E-6 F< IF FDROP 1E-6 THEN TO LAT0  TRUE TO FIRST?
  73 0 DO
    I 5 * 180 - S>F FDUP LON0 F- DEG2RAD F* FCOS FNEGATE LAT0 F/ FATAN RAD>DEG
    FSWAP LL>XY LINE-TO
  LOOP ;

PREVIOUS
