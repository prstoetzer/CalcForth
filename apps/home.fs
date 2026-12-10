\ home.fs -- the home screen of the menu: a tile for each kind of program.
\ apps/menu.fs loads it each time it is shown, and forgets it while the
\ program chosen runs. HOME sets CHOSEN (the tile, or -1 for Esc) and
\ NEXT-FILE and NEXT-WORD, the program to run.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/launch.fs
DECIMAL

\ The tiles: a program's file (here a menu of programs), a title and what is in it
CREATE HOME-MENU
  ," sattrack/sattrack" ," Satellites"
  ," SatTrack: when amateur satellites pass, where they are in the sky and on a map, and their Doppler-corrected frequencies."
  ," radio/radio" ," Radio"
  ," A logbook, callsign lookups, the band plan, the MUF, space weather, Moonbounce, spots, APRS, Morse code and station tools."
  ," tools/tools" ," Tools"
  ," Calculators, graphs, equations, statistics, units, dates, character tables and electronics, with a Smith chart."
  ," net/net" ," Internet"
  ," Weather, news, stock prices, Wikipedia, a web browser for text and gopher. They need a Pico 2 W on Wi-Fi."
  ," office/office" ," Office"
  ," A text editor, a spreadsheet, a calendar and a to-do list, keeping their files on the SD card."
  ," files/filer" ," Files"
  ," The files on the SD card: go through the folders, see a file as text or bytes, copy, rename and delete."
  ," world/world" ," World"
  ," Clocks for cities around the world, an atlas, sunrise and moonrise, the night sky, and earthquakes."
  ," games/games" ," Games"
  ," Arcade games, puzzles (Sudoku, Mines, 2048), cards (Klondike, FreeCell, Spider), chess, a capitals quiz and text adventures."
  0 C, 0 C, 0 C,
8 CONSTANT #TILES

\ ---------------------------------------------------------------- icons
\ Each is drawn around a centre x y, about 56 pixels across

0 VALUE TILE-BG
: SAT-ICON ( x y -- )   \ the Earth, an orbit and a satellite
  {: x y :}
  LIGHT-GRAY COLOR  x y 27 11 ELLIPSE
  BLUE COLOR  x y 13 FILL-CIRCLE
  GREEN COLOR  x 4 - y 4 - 5 FILL-CIRCLE  x 5 + y 4 + 4 FILL-CIRCLE  x 6 - y 6 + 3 FILL-CIRCLE
  LIGHT-GRAY COLOR  x 7 - y 11 + x 7 + y 11 + LINE                \ the orbit, in front
  WHITE COLOR  x 19 + y 13 - 6 6 FILL-RECT
  CYAN COLOR  x 10 + y 12 - 8 4 FILL-RECT  x 26 + y 12 - 8 4 FILL-RECT
  YELLOW COLOR  x 17 + y 4 - x 13 + y 1 - LINE  x 21 + y 1 - x 17 + y 3 + LINE ;
: CALC-ICON ( x y -- )   \ a calculator
  {: x y :}
  ORANGE COLOR  x 17 - y 25 - 34 50 FILL-RECT
  BLACK COLOR  x 13 - y 21 - 26 12 FILL-RECT
  GREEN COLOR  x 12 - y 21 - S" 3.14" BLACK GTEXT-BG
  4 0 DO 3 0 DO
    J 3 = I 2 = AND IF RED ELSE LIGHT-GRAY THEN COLOR
    x 12 - I 9 * +  y 5 - J 7 * +  7 5 FILL-RECT
  LOOP LOOP ;
: PAD-ICON ( x y -- )   \ a game controller
  {: x y :}
  PURPLE COLOR  x 18 - y 9 - 36 22 FILL-RECT  x 18 - y 2 + 11 FILL-CIRCLE  x 18 + y 2 + 11 FILL-CIRCLE
  WHITE COLOR  x 24 - y 1 + 12 3 FILL-RECT  x 19 - y 4 - 3 12 FILL-RECT
  RED COLOR  x 20 + y 3 - 3 FILL-CIRCLE
  GREEN COLOR  x 15 + y 3 + 3 FILL-CIRCLE
  YELLOW COLOR  x 25 + y 3 + 3 FILL-CIRCLE
  CYAN COLOR  x 20 + y 9 + 3 FILL-CIRCLE ;
: GLOBE-ICON ( x y -- )   \ the world, with lines of latitude and longitude
  {: x y :}
  BLUE COLOR  x y 24 FILL-CIRCLE
  CYAN COLOR  x y 24 CIRCLE  x y 11 24 ELLIPSE
  x 24 - y x 24 + y LINE  x y 24 - x y 24 + LINE
  x 21 - y 12 - x 21 + y 12 - LINE  x 21 - y 12 + x 21 + y 12 + LINE ;
: DOC-ICON ( x y -- )   \ a page of text
  {: x y :}
  WHITE COLOR  x 17 - y 24 - 34 48 FILL-RECT
  TILE-BG COLOR  x 6 + y 24 -  x 17 + y 24 -  x 17 + y 13 - FILL-TRIANGLE
  LIGHT-GRAY COLOR  x 6 + y 24 -  x 6 + y 13 -  x 17 + y 13 - FILL-TRIANGLE
  GRAY COLOR
  x 12 - y 16 - 14 2 FILL-RECT
  5 0 DO  x 12 - y 8 - I 6 * +  I 4 = IF 14 ELSE 24 THEN 2 FILL-RECT  LOOP ;
: CLOCK-ICON ( x y -- )   \ a clock at ten past ten
  {: x y :}
  WHITE COLOR  x y 24 FILL-CIRCLE
  GRAY COLOR  x y 24 CIRCLE  x y 23 CIRCLE
  x y 21 - x y 17 - LINE  x y 17 + x y 21 + LINE  x 21 - y x 17 - y LINE  x 17 + y x 21 + y LINE
  BLACK COLOR  x y x 10 - y 6 - LINE  x 1- y x 11 - y 6 - LINE
  x y x 13 + y 9 - LINE  x y 1- x 13 + y 10 - LINE
  RED COLOR  x y 2 FILL-CIRCLE ;
: RADIO-ICON ( x y -- )   \ a mast sending out waves
  {: x y | r dx dy :}
  LIGHT-GRAY COLOR
  x y 18 - x 9 - y 24 + LINE  x y 18 - x 9 + y 24 + LINE
  x 3 - y 3 - x 5 + y 9 + LINE  x 3 + y 3 - x 5 - y 9 + LINE
  x 6 - y 12 + x 7 + y 24 + LINE  x 6 + y 12 + x 7 - y 24 + LINE
  RED COLOR  x y 19 - 3 FILL-CIRCLE
  CYAN COLOR
  3 0 DO  I 7 * 9 + TO r
    5 -4 DO  I S>F 10E0 F* DEG2RAD F*  FDUP FCOS r S>F F* F>S TO dx  FSIN r S>F F* F>S TO dy
      x dx + y 19 - dy + 2 2 FILL-RECT  x dx - 1- y 19 - dy + 2 2 FILL-RECT
    LOOP
  LOOP ;
: FOLDER-ICON ( x y -- )   \ a folder with a page in it
  {: x y :}
  ORANGE COLOR  x 26 - y 17 - 20 6 FILL-RECT  x 26 - y 13 - 52 34 FILL-RECT
  WHITE COLOR  x 20 - y 19 - 38 26 FILL-RECT
  GRAY COLOR  4 0 DO x 16 - y 14 - I 5 * + 30 2 FILL-RECT LOOP
  YELLOW COLOR  x 26 - y 3 - 52 24 FILL-RECT
  ORANGE COLOR  x 26 - y 3 - 52 24 RECT ;
: ICON ( x y i -- )
  CASE 0 OF SAT-ICON ENDOF 1 OF RADIO-ICON ENDOF 2 OF CALC-ICON ENDOF
    3 OF GLOBE-ICON ENDOF 4 OF DOC-ICON ENDOF 5 OF FOLDER-ICON ENDOF
    6 OF CLOCK-ICON ENDOF 7 OF PAD-ICON ENDOF
    >R 2DROP R> ENDCASE ;

\ ---------------------------------------------------------------- the screen

: TILE-XY ( i -- x y )  DUP 4 MOD 79 * 4 +  SWAP 4 / 116 * 16 + ;
: TITLE-OF ( i -- c-addr u )  ENTRY 2DROP 2SWAP 2DROP ;
: TILE ( i -- )
  DUP TILE-XY {: i x y :}
  i PICK# = IF NAVY ELSE DARK-GRAY THEN TO TILE-BG
  TILE-BG COLOR  x y 76 110 FILL-RECT
  i PICK# = IF CYAN COLOR  x y 76 110 RECT  x 1+ y 1+ 74 108 RECT THEN
  x 38 + y 46 + i ICON
  TILE-BG TEXT-BG !  i PICK# = IF YELLOW ELSE WHITE THEN COLOR
  x 38 + y 90 + i TITLE-OF CTEXT  BLACK TEXT-BG ! ;
: WRAPPED ( c-addr u row -- )   \ text in lines of up to 53 characters, from a row
  {: row :}
  BEGIN DUP WHILE
    DUP 53 > IF                   \ break at the last space that fits
      OVER 53 BEGIN 2DUP + C@ BL <> OVER AND WHILE 1- REPEAT NIP
      DUP 0= IF DROP 53 THEN
    ELSE DUP THEN                 ( c-addr u n )
    >R  OVER R@ 0 row 2SWAP 53 AT-FIELD  R> /STRING
    BEGIN DUP IF OVER C@ BL = ELSE FALSE THEN WHILE 1 /STRING REPEAT
    row 1+ TO row
  REPEAT 2DROP ;
CREATE AUTO-BUF 258 ALLOT
: CONTAINS? ( c-addr u c-addr2 u2 -- flag )   \ is the second in the first, in either case?
  {: a u b v :}
  u v - 1+ 0 MAX 0 ?DO a I + u I - b v PREFIX? IF TRUE UNLOOP EXIT THEN LOOP FALSE ;
: AUTOSTART? ( -- flag )   \ does autoexec.fs start this menu?
  S" autoexec.fs" R/O OPEN-FILE IF DROP FALSE EXIT THEN {: f :}
  FALSE
  BEGIN AUTO-BUF 256 f READ-LINE 0= AND WHILE
    AUTO-BUF SWAP S" apps/menu.fs" CONTAINS? OR
  REPEAT DROP  f CLOSE-FILE DROP ;
: DRAW-STATUS ( -- )   \ the free memory, and whether the PicoCalc starts with the menu
  $CLEAR UNUSED HERE HOME-BASE @ - + N>$ $+ S"  bytes free" $+  14 $PAD
  S"    Starts with this menu: " $+  AUTOSTART? IF S" yes" ELSE S" no" THEN $+
  BLACK TEXT-BG !  GRAY COLOR  0 24 53 $AT-FIELD ;
: DRAW-ABOUT ( -- )   \ what is in the chosen tile
  21 23 CLEAR-ROWS  BLACK TEXT-BG !  LIGHT-GRAY COLOR  PICK# ENTRY 2SWAP 2DROP 2SWAP 2DROP 21 WRAPPED ;
: TIME$ ( -- c-addr u )   \ the time, and the battery's charge, for the title bar
  $CLEAR
  CLOCK-SET? IF TIME&DATE 2DROP DROP  2 N>$0 $+ [CHAR] : $C+ 2 N>$0 $+ DROP THEN
  BATTERY DUP 0< IF DROP ELSE  $@ NIP IF S"   " $+ THEN  N>$ $+ [CHAR] % $C+ THEN
  $@ ;
: DRAW-TITLE ( -- )
  S" CalcForth" TITLE-BAR  NAVY TEXT-BG ! WHITE COLOR  TIME$ 53 OVER - 0 2SWAP AT-TEXT  BLACK TEXT-BG ! ;
: DRAW-HOME ( -- )
  BLACK FILL-SCREEN BLACK TEXT-BG !  DRAW-TITLE
  #TILES 0 DO I TILE LOOP
  DRAW-ABOUT DRAW-STATUS
  S" Arrows or 1-8 choose, Enter opens, P power-on, Esc" KEY-BAR ;
: MOVE-TILE ( n -- )   \ to another tile, n along (4 is the next row)
  PICK# DUP ROT + #TILES + #TILES MOD TO PICK#  TILE  PICK# TILE  DRAW-ABOUT ;
VARIABLE TICKS
: HOME-KEY ( -- key )   \ wait for a key, keeping the clock in the title bar right
  0 TICKS !
  BEGIN INKEY ?DUP 0= WHILE
    20 MS  1 TICKS +!  TICKS @ 250 MOD 0= IF DRAW-TITLE THEN
  REPEAT ;

\ ---------------------------------------------------------------- starting with the menu
\ autoexec.fs is rewritten through autoexec.new, keeping its other lines
: SET-AUTOSTART ( flag -- ior )
  {: on | in out n kept :}
  S" autoexec.new" W/O CREATE-FILE IF DROP -1 EXIT THEN TO out
  S" autoexec.fs" R/O OPEN-FILE 0= IF TO in
    BEGIN AUTO-BUF 256 in READ-LINE 0= AND WHILE TO n
      AUTO-BUF n S" apps/menu.fs" CONTAINS? 0= IF AUTO-BUF n out WRITE-LINE DROP  kept 1+ TO kept THEN
    REPEAT DROP  in CLOSE-FILE DROP
  ELSE DROP THEN
  on IF S" INCLUDE apps/menu.fs  MENU" out WRITE-LINE DROP  kept 1+ TO kept THEN
  out CLOSE-FILE DROP
  S" autoexec.fs" DELETE-FILE DROP
  kept IF S" autoexec.new" S" autoexec.fs" RENAME-FILE ELSE S" autoexec.new" DELETE-FILE DROP 0 THEN ;
: TOGGLE-AUTOSTART ( -- )
  AUTOSTART? 0= SET-AUTOSTART IF S" Could not change autoexec.fs -- any key" NOTE-BAR GETKEY DROP THEN
  DRAW-HOME ;

\ ---------------------------------------------------------------- the home screen

: TROUBLE-NOTE ( -- )   \ how the last program ended, if it went wrong
  LAST-ERROR @ ?DUP 0= IF EXIT THEN
  $CLEAR NEXT-FILE COUNT $+
  DUP -38 = IF DROP S"  is not on the SD card" $+ ELSE S"  stopped: error " $+ N>$ $+ THEN
  BLACK TEXT-BG !  ORANGE COLOR  0 24 53 $AT-FIELD  0 LAST-ERROR ! ;
: CHOOSE ( -- )   \ the program for the tile chosen
  PICK# DUP CHOSEN !  LAST-TILE !
  PICK# ENTRY 2DROP 2DROP PROG-NAMES
  PROG-FILE COUNT NEXT-FILE 64 PLACE-MAX  PROG-WORD COUNT NEXT-WORD 32 PLACE-MAX ;
: HOME ( -- )
  HOME-MENU S" apps/" S" CalcForth" USE-MENU  LAST-TILE @ 0 MAX #TILES 1- MIN TO PICK#
  APP-SCREEN  DRAW-HOME  TROUBLE-NOTE
  BEGIN
    HOME-KEY CASE
      K-LEFT OF -1 MOVE-TILE ENDOF
      K-RIGHT OF 1 MOVE-TILE ENDOF
      K-UP OF -4 MOVE-TILE ENDOF
      K-DOWN OF 4 MOVE-TILE ENDOF
      K-TAB OF 1 MOVE-TILE ENDOF
      K-ENTER OF CHOOSE END-APP-SCREEN EXIT ENDOF
      [CHAR] P OF TOGGLE-AUTOSTART ENDOF
      [CHAR] p OF TOGGLE-AUTOSTART ENDOF
      K-ESC OF -1 CHOSEN !  END-APP-SCREEN EXIT ENDOF
      DUP [CHAR] 1 [CHAR] 1 #TILES + WITHIN IF [CHAR] 1 - TO PICK# CHOOSE END-APP-SCREEN EXIT THEN
    ENDCASE
  AGAIN ;
