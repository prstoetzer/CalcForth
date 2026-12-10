\ worldmap.fs -- a world map with coastlines, and words to put things on
\ it: dots, footprint circles, the day/night line and the night side.
\ CalcForth apps library.   REQUIRE apps/lib/worldmap.fs
\
\   0 20 320 160 MAP-AT  DRAW-WORLD          \ the whole world, 320 x 160 pixels
\   RED COLOR  41.7E0 -72.7E0 2 MAP-DOT       \ a dot at a latitude and longitude
\   YELLOW COLOR  41.7E0 -72.7E0 2500E0 MAP-CIRCLE   \ everything within 2500 km
\   GRAY COLOR  NOW MAP-NIGHT                  \ where the Sun is setting or rising
\   -100 600 900 450 MAP-VIEW  DRAW-WORLD      \ a part: west, north and size, in 0.1 degrees
\
\ The map is equirectangular (longitude across, latitude up), so a 2:1
\ rectangle keeps the proportions. The coastline comes from
\ apps/lib/world.dat (Natural Earth, public domain), read into the heap
\ (7 KB) the first time it is drawn.

REQUIRE apps/lib/astro.fs
DECIMAL

0 VALUE MAP-X  20 VALUE MAP-Y  320 VALUE MAP-W  160 VALUE MAP-H
: MAP-AT ( x y w h -- )  TO MAP-H TO MAP-W TO MAP-Y TO MAP-X ;
\ The part of the world shown: its west and north edges and how far it
\ reaches across and down, in tenths of a degree. MAP-WHOLE: all of it.
-1800 VALUE MAP-WEST   900 VALUE MAP-NORTH   3600 VALUE MAP-SPAN-X   1800 VALUE MAP-SPAN-Y
: MAP-VIEW ( west north span-x span-y -- )  TO MAP-SPAN-Y TO MAP-SPAN-X TO MAP-NORTH TO MAP-WEST ;
: MAP-WHOLE ( -- )  -1800 900 3600 1800 MAP-VIEW ;

CREATE WORLD-FILE 64 ALLOT   S" apps/lib/world.dat" WORLD-FILE PLACE
0 VALUE COAST    \ the coastline in the heap, once read

: LOAD-WORLD ( -- flag )
  COAST IF TRUE EXIT THEN
  WORLD-FILE COUNT R/O OPEN-FILE IF DROP FALSE EXIT THEN {: fid | size :}
  fid FILE-SIZE 2DROP TO size
  size ALLOCATE IF DROP fid CLOSE-FILE DROP FALSE EXIT THEN TO COAST
  COAST size fid READ-FILE 2DROP  fid CLOSE-FILE DROP  TRUE ;

: FREE-WORLD ( -- )   \ give the coastline's memory back
  COAST ?DUP IF FREE DROP 0 TO COAST THEN ;
[DEFINED] ON-FORGET [IF] ' FREE-WORLD ON-FORGET [THEN]

: LL>XY ( F: lat lon -- ) ( -- x y )   \ a place to a pixel
  10E0 F* MAP-WEST S>F F- MAP-W S>F F* MAP-SPAN-X S>F F/ F>S MAP-X +
  10E0 F* MAP-NORTH S>F FSWAP F- MAP-H S>F F* MAP-SPAN-Y S>F F/ F>S MAP-Y + ;
: XY>LL ( x y -- ) ( F: -- lat lon )   \ a pixel to a place
  MAP-Y - S>F MAP-SPAN-Y S>F F* MAP-H S>F F/ FNEGATE MAP-NORTH S>F F+ 10E0 F/
  MAP-X - S>F MAP-SPAN-X S>F F* MAP-W S>F F/ MAP-WEST S>F F+ 10E0 F/ ;
: ON-MAP? ( x y -- flag )   \ is a pixel inside the map?
  MAP-Y DUP MAP-H + WITHIN  SWAP MAP-X DUP MAP-W + WITHIN AND ;

WORDLIST CONSTANT MAP-WORDS
GET-ORDER MAP-WORDS SWAP 1+ SET-ORDER
GET-CURRENT MAP-WORDS SET-CURRENT

: S16@ ( addr -- n )  W@ DUP $8000 AND IF $10000 - THEN ;
: PT ( addr -- x y )   \ a point of the coastline (tenths of a degree) to a pixel
  DUP S16@ MAP-WEST - MAP-W MAP-SPAN-X */ MAP-X +
  SWAP 2 + S16@ MAP-NORTH SWAP - MAP-H MAP-SPAN-Y */ MAP-Y + ;
\ Is a line from x0 y0 to x1 y1 all to one side of the map?
: OFF-MAP? ( x0 y0 x1 y1 -- flag )
  {: x0 y0 x1 y1 :}
  x0 MAP-X < x1 MAP-X < AND  x0 MAP-X MAP-W + < 0= x1 MAP-X MAP-W + < 0= AND OR
  y0 MAP-Y < y1 MAP-Y < AND OR  y0 MAP-Y MAP-H + < 0= y1 MAP-Y MAP-H + < 0= AND OR ;
: OUTCODE ( x y -- code )   \ which sides of the map a point is beyond
  0 >R  DUP MAP-Y < IF R> 1 OR >R THEN  MAP-Y MAP-H + 1- > IF R> 2 OR >R THEN
  DUP MAP-X < IF R> 4 OR >R THEN  MAP-X MAP-W + 1- > IF R> 8 OR >R THEN  R> ;
: CLIP-LINE ( x0 y0 x1 y1 -- )   \ the part of a line on the map (Cohen-Sutherland)
  {: x0 y0 x1 y1 | c0 c1 c x y :}
  BEGIN
    x0 y0 OUTCODE TO c0  x1 y1 OUTCODE TO c1
    c0 c1 OR 0= IF x0 y0 x1 y1 LINE EXIT THEN
    c0 c1 AND IF EXIT THEN
    c0 IF c0 ELSE c1 THEN TO c
    c 3 AND IF
      c 1 AND IF MAP-Y ELSE MAP-Y MAP-H + 1- THEN TO y
      x1 x0 - y y0 - * y1 y0 - / x0 + TO x
    ELSE
      c 4 AND IF MAP-X ELSE MAP-X MAP-W + 1- THEN TO x
      y1 y0 - x x0 - * x1 x0 - / y0 + TO y
    THEN
    c c0 = IF x TO x0 y TO y0 ELSE x TO x1 y TO y1 THEN
  AGAIN ;
: MAP-SEG ( x0 y0 x1 y1 -- )  2OVER 2OVER OFF-MAP? IF 2DROP 2DROP ELSE CLIP-LINE THEN ;

FVALUES LAT0 LON0 RHO BRG LAT1 PX PY
0 VALUE LASTX  0 VALUE LASTY  0 VALUE FIRST?

\ Join points with lines, but not across the edge of the map
: LINE-TO ( x y -- )
  OVER LASTX - ABS MAP-W 2/ <  FIRST? 0= AND IF 2DUP LASTX LASTY CLIP-LINE THEN
  TO LASTY TO LASTX  FALSE TO FIRST? ;

: HLINE ( y -- )  MAP-X SWAP 2DUP SWAP MAP-W + 1- SWAP LINE ;
: VLINE ( x -- )  MAP-Y 2DUP MAP-H + 1- LINE ;

SET-CURRENT

: DRAW-LINES ( addr -- )   \ polylines as in world.dat, in the current colour
  {: a | n x y :}
  BEGIN a S16@ DUP TO n WHILE
    a 2 + PT TO y TO x  a 6 + TO a
    n 1 ?DO a PT 2DUP x y MAP-SEG TO y TO x  a 4 + TO a LOOP
  REPEAT ;
: DRAW-COAST ( -- )   \ in the current colour
  LOAD-WORLD IF COAST DRAW-LINES THEN ;
\ Lines from a file in the same form, read into the heap for the moment:
\ a more detailed coastline, or borders
: DRAW-FILE ( c-addr u -- )
  R/O OPEN-FILE IF DROP EXIT THEN {: fid | size a :}
  fid FILE-SIZE 2DROP TO size
  size ALLOCATE IF DROP fid CLOSE-FILE DROP EXIT THEN TO a
  a size fid READ-FILE 2DROP  fid CLOSE-FILE DROP
  a DRAW-LINES  a FREE DROP ;

: DRAW-GRID ( step -- )   \ lines of latitude and longitude every step degrees
  10 * {: s :}
  1800 s / 1+ 0 ?DO
    MAP-NORTH 900 I s * - - MAP-H MAP-SPAN-Y */ MAP-Y +
    DUP MAP-Y DUP MAP-H + 1+ WITHIN IF MAP-H 1- MAP-Y + MIN HLINE ELSE DROP THEN
  LOOP
  3600 s / 1+ 0 ?DO
    -1800 I s * + MAP-WEST - MAP-W MAP-SPAN-X */ MAP-X +
    DUP MAP-X DUP MAP-W + 1+ WITHIN IF MAP-W 1- MAP-X + MIN VLINE ELSE DROP THEN
  LOOP ;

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

\ The night side at time jd, filled in the current colour (before the
\ grid and coastline are drawn)
: MAP-DARK ( F: jd -- )
  FDUP SUN-ECI 3 FPICK SUBPOINT FDROP TO LON0 TO LAT0 FDROP
  LAT0 DEG2RAD F* FTAN FDUP FABS 1E-6 F< IF FDROP 1E-6 THEN TO LAT0
  MAP-W 0 ?DO
    MAP-X I + 0 XY>LL FSWAP FDROP  LON0 F- DEG2RAD F* FCOS FNEGATE LAT0 F/ FATAN RAD>DEG
    0E0 LL>XY NIP  MAP-Y MAX  MAP-Y MAP-H + MIN          ( y of the line )
    LAT0 F0> IF MAP-X I + SWAP 1 MAP-Y MAP-H + 2 PICK - ELSE MAP-X I + MAP-Y 1 3 ROLL MAP-Y - THEN
    DUP 0> IF FILL-RECT ELSE 2DROP 2DROP THEN
  LOOP ;

\ The line between day and night at time jd
: MAP-NIGHT ( F: jd -- )
  FDUP SUN-ECI 3 FPICK SUBPOINT FDROP TO LON0 TO LAT0 FDROP
  LAT0 DEG2RAD F* FTAN FDUP FABS 1E-6 F< IF FDROP 1E-6 THEN TO LAT0  TRUE TO FIRST?
  73 0 DO
    I 5 * 180 - S>F FDUP LON0 F- DEG2RAD F* FCOS FNEGATE LAT0 F/ FATAN RAD>DEG
    FSWAP LL>XY LINE-TO
  LOOP ;

\ The great circle from one place to another, the short way: the path of
\ a radio signal, in the current colour
FVALUES GA GB GD GX GY GZ
: MAP-GC ( F: lat1 lon1 lat2 lon2 -- )
  DEG2RAD F* TO PY  DEG2RAD F* TO PX  DEG2RAD F* TO LON0  DEG2RAD F* TO LAT0
  LAT0 FSIN PX FSIN F*  LAT0 FCOS PX FCOS F* PY LON0 F- FCOS F* F+  -1E0 FMAX 1E0 FMIN FACOS TO GD
  GD FSIN 1E-6 F< IF EXIT THEN
  TRUE TO FIRST?
  49 0 DO
    I S>F 48E0 F/  FDUP 1E0 FSWAP F- GD F* FSIN GD FSIN F/ TO GA  GD F* FSIN GD FSIN F/ TO GB
    LAT0 FCOS LON0 FCOS F* GA F*  PX FCOS PY FCOS F* GB F* F+ TO GX
    LAT0 FCOS LON0 FSIN F* GA F*  PX FCOS PY FSIN F* GB F* F+ TO GY
    LAT0 FSIN GA F*  PX FSIN GB F* F+ TO GZ
    GZ GX GY FHYPOT FATAN2 RAD>DEG  GY GX FATAN2 RAD>DEG  LL>XY LINE-TO
  LOOP ;

PREVIOUS
