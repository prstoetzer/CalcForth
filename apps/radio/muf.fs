\ muf.fs -- HF propagation by MINIMUF: the highest frequency the
\ ionosphere will return on a path, hour by hour, and the bands to use.
\ A CalcForth radio tool: RADIO, or  INCLUDE apps/radio/muf.fs  then  MUF
\ The solar flux, the month's smoothed sunspot number and the planetary K
\ index come from NOAA's Space Weather Prediction Center (U, on a Pico 2 W
\ with Wi-Fi) and are kept in apps/radio/solar.txt; S and N type them in.
\ Keys: Left/Right an hour; T the place to reach (a locator, a latitude and
\ longitude, or a city's name); F where from (My station's grid square, to
\ start with); U fresh solar data; M predict from today's flux or from the
\ month's sunspot number; D another date; F1 help; Esc.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/maidenhead.fs
REQUIRE apps/lib/station.fs
REQUIRE apps/lib/minimuf.fs
REQUIRE apps/lib/web.fs
DECIMAL

\ ---------------------------------------------------------------- what is known

FVALUES SOLAR-FLUX SOLAR-SSN SOLAR-KP FROM-LAT FROM-LON TO-LAT TO-LON
CREATE FLUX-WHEN 24 ALLOT   CREATE SSN-WHEN 12 ALLOT   CREATE KP-WHEN 24 ALLOT
CREATE FROM-NAME 32 ALLOT   CREATE TO-NAME 32 ALLOT
0 VALUE USE-SSN?    \ predict from the month's sunspot number, not today's flux
0 VALUE HAVE-FROM   0 VALUE HAVE-TO
0 VALUE PICK-MONTH  0 VALUE PICK-DAY   \ a date chosen with D (0: today)
CREATE MUFS 25 FLOATS ALLOT   0 VALUE HAVE-MUFS
0 VALUE HOUR
: CLEAR-KNOWN ( -- )
  0E0 TO SOLAR-FLUX  0E0 TO SOLAR-SSN  -1E0 TO SOLAR-KP
  0 FLUX-WHEN C!  0 SSN-WHEN C!  0 KP-WHEN C!  0 FROM-NAME C!  0 TO-NAME C!
  FALSE TO HAVE-FROM  FALSE TO HAVE-TO  FALSE TO USE-SSN? ;

\ ---------------------------------------------------------------- files
\ apps/radio/solar.txt: lines "FLUX 121 2026-12-08T20:00", "SSN 80.9 2026-12",
\ "KP 2.33 2026-12-10T03:00". apps/radio/muf.cfg: "FROM lat lon name",
\ "TO lat lon name", "MODEL SSN" or "MODEL FLUX".

CREATE CFG-LINE 130 ALLOT
: SOLAR-LINE ( c-addr u -- )
  NEXT-TOKEN 2>R  NEXT-TOKEN >FLOAT 0= IF 2DROP 2R> 2DROP EXIT THEN
  NEXT-TOKEN 2SWAP 2DROP
  2R@ S" FLUX" COMPARE 0= IF TO SOLAR-FLUX FLUX-WHEN 24 PLACE-MAX ELSE
  2R@ S" SSN" COMPARE 0= IF TO SOLAR-SSN SSN-WHEN 12 PLACE-MAX ELSE
  2R@ S" KP" COMPARE 0= IF TO SOLAR-KP KP-WHEN 24 PLACE-MAX ELSE FDROP 2DROP THEN THEN THEN
  2R> 2DROP ;
: PLACE-LINE ( c-addr u -- )   \ FROM lat lon name, TO lat lon name, MODEL x
  NEXT-TOKEN 2>R
  2R@ S" MODEL" COMPARE 0= IF NEXT-TOKEN S" SSN" COMPARE 0= TO USE-SSN? 2DROP 2R> 2DROP EXIT THEN
  NEXT-TOKEN >FLOAT 0= IF 2DROP 2R> 2DROP EXIT THEN
  NEXT-TOKEN >FLOAT 0= IF FDROP 2DROP 2R> 2DROP EXIT THEN
  TRIM
  2R@ S" FROM" COMPARE 0= IF FROM-NAME 32 PLACE-MAX TO FROM-LON TO FROM-LAT TRUE TO HAVE-FROM ELSE
  2R@ S" TO" COMPARE 0= IF TO-NAME 32 PLACE-MAX TO TO-LON TO TO-LAT TRUE TO HAVE-TO ELSE
    2DROP FDROP FDROP THEN THEN
  2R> 2DROP ;
: READ-LINES ( c-addr u xt -- )   \ each line of a file, to xt ( c-addr u -- )
  >R R/O OPEN-FILE IF DROP R> DROP EXIT THEN {: f :}
  BEGIN CFG-LINE 128 f READ-LINE 0= AND WHILE
    CFG-LINE SWAP TRIM DUP IF R@ EXECUTE ELSE 2DROP THEN
  REPEAT DROP  f CLOSE-FILE DROP  R> DROP ;
: W-LINE ( fileid -- )  $@ ROT WRITE-LINE DROP ;
: SAVE-SOLAR ( -- )
  S" apps/radio/solar.txt" W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  $CLEAR S" FLUX " $+ SOLAR-FLUX 1 F>$ $+ BL $C+ FLUX-WHEN COUNT $+  f W-LINE
  $CLEAR S" SSN " $+ SOLAR-SSN 1 F>$ $+ BL $C+ SSN-WHEN COUNT $+  f W-LINE
  $CLEAR S" KP " $+ SOLAR-KP 2 F>$ $+ BL $C+ KP-WHEN COUNT $+  f W-LINE
  f CLOSE-FILE DROP ;
: $PLACE ( F: lat lon -- )  FSWAP 4 F>$ $+ BL $C+ 4 F>$ $+ BL $C+ ;
: SAVE-PLACES ( -- )
  S" apps/radio/muf.cfg" W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  HAVE-FROM IF $CLEAR S" FROM " $+ FROM-LAT FROM-LON $PLACE FROM-NAME COUNT $+ f W-LINE THEN
  HAVE-TO IF $CLEAR S" TO " $+ TO-LAT TO-LON $PLACE TO-NAME COUNT $+ f W-LINE THEN
  $CLEAR S" MODEL " $+ USE-SSN? IF S" SSN" ELSE S" FLUX" THEN $+ f W-LINE
  f CLOSE-FILE DROP ;

\ ---------------------------------------------------------------- NOAA's data

: PAST-COLON ( c-addr u -- c-addr' u' )   \ past a key, its colon, spaces and a quote
  BEGIN DUP IF OVER C@ [CHAR] : <> ELSE FALSE THEN WHILE 1 /STRING REPEAT
  BEGIN DUP IF OVER C@ DUP [CHAR] : = OVER BL = OR SWAP 34 = OR ELSE FALSE THEN WHILE 1 /STRING REPEAT ;
: NUM-CHAR? ( char -- flag )   \ can it be part of a number?
  DUP [CHAR] 0 [CHAR] 9 1+ WITHIN IF DROP TRUE EXIT THEN
  DUP [CHAR] . = OVER [CHAR] - = OR OVER [CHAR] + = OR OVER [CHAR] e = OR SWAP [CHAR] E = OR ;
: NUM-AT ( c-addr u -- flag ) ( F: -- r | )   \ the number at the start of some text
  0 BEGIN 2DUP > IF 2 PICK OVER + C@ NUM-CHAR? ELSE FALSE THEN WHILE 1+ REPEAT
  NIP  DUP 0= IF 2DROP FALSE EXIT THEN  >FLOAT ;
: TEXT-AT ( c-addr u -- c-addr n )   \ a quoted value, up to its closing quote
  OVER SWAP 0 ?DO DUP I + C@ 34 = IF I UNLOOP EXIT THEN LOOP 0 ;
: VALUE-OF ( c-addr u key u -- c-addr' u' flag )   \ the text after "key":
  SEARCH IF PAST-COLON TRUE ELSE FALSE THEN ;
24576 CONSTANT /NOAA   0 VALUE NOAA   0 VALUE #NOAA
: NOAA-GET ( url u -- ior )  NOAA /NOAA FETCH SWAP TO #NOAA ;
: THIS-MONTH$ ( -- c-addr u )   \ 2026-12
  <$ UTC-TIME&DATE N>$ $+ [CHAR] - $C+ 2 N>$0 $+ 2DROP 2DROP $> ;
: GET-FLUX ( -- ior )
  S" https://services.swpc.noaa.gov/products/summary/10cm-flux.json" NOAA-GET ?DUP IF EXIT THEN
  NOAA #NOAA S" flux" VALUE-OF IF 2DUP NUM-AT IF TO SOLAR-FLUX THEN THEN 2DROP
  NOAA #NOAA S" time_tag" VALUE-OF IF TEXT-AT 16 MIN FLUX-WHEN 24 PLACE-MAX ELSE 2DROP THEN  0 ;
: GET-SSN ( -- ior )   \ the smoothed sunspot number NOAA predicts for this month
  S" https://services.swpc.noaa.gov/json/solar-cycle/predicted-solar-cycle.json" NOAA-GET ?DUP IF EXIT THEN
  NOAA #NOAA THIS-MONTH$ SEARCH IF THIS-MONTH$ SSN-WHEN 12 PLACE-MAX
  ELSE 2DROP NOAA #NOAA 2DUP S" time-tag" VALUE-OF                   \ else the first month there is
    IF TEXT-AT 7 MIN SSN-WHEN 12 PLACE-MAX ELSE 2DROP THEN THEN
  S" predicted_ssn" VALUE-OF IF 2DUP NUM-AT IF TO SOLAR-SSN THEN THEN 2DROP  0 ;
: GET-KP ( -- ior )   \ the latest planetary K index
  S" https://services.swpc.noaa.gov/products/noaa-planetary-k-index.json" NOAA-GET ?DUP IF EXIT THEN
  NOAA #NOAA  0 0 {: last lu :}
  BEGIN S" time_tag" SEARCH WHILE 2DUP TO lu TO last 1 /STRING REPEAT 2DROP
  last IF
    last lu PAST-COLON TEXT-AT 16 MIN KP-WHEN 24 PLACE-MAX
    last lu S" Kp" VALUE-OF IF 2DUP NUM-AT IF TO SOLAR-KP THEN THEN 2DROP
  THEN 0 ;
: UPDATE-SOLAR ( -- )   \ fresh data from NOAA
  S" Fetching the solar data from NOAA..." NOTE-BAR
  NET-READY? 0= IF -322 ELSE
    /NOAA ALLOCATE IF DROP -318 ELSE TO NOAA
      GET-FLUX ?DUP 0= IF GET-SSN ?DUP 0= IF GET-KP THEN THEN
      NOAA FREE DROP THEN THEN
  ?DUP IF WEB-ERROR$ NOTE-BAR GETKEY DROP ELSE SAVE-SOLAR THEN ;

\ ---------------------------------------------------------------- places

0 VALUE #FOUND   0 VALUE FOUND
CREATE PLACE-LINE$ 130 ALLOT
: FIELD ( c-addr u n -- c-addr' u' )   \ the nth part (from 0) of a line with | between
  0 ?DO  BEGIN DUP IF OVER C@ [CHAR] | <> ELSE FALSE THEN WHILE 1 /STRING REPEAT  DUP IF 1 /STRING THEN  LOOP
  2DUP BEGIN DUP IF OVER C@ [CHAR] | <> ELSE FALSE THEN WHILE 1 /STRING REPEAT NIP - ;
: HAS? ( c-addr u c-addr2 u2 -- flag )   \ is the second in the first, in either case?
  {: a u b v :}
  u v - 1+ 0 MAX 0 ?DO a I + u I - b v PREFIX? IF TRUE UNLOOP EXIT THEN LOOP FALSE ;
: FIND-CITIES ( c-addr u -- )   \ up to 40 lines of apps/world/cities.dat naming it
  {: a u :}  0 TO #FOUND
  S" apps/world/cities.dat" R/O OPEN-FILE IF DROP EXIT THEN {: f :}
  BEGIN #FOUND 40 < IF CFG-LINE 128 f READ-LINE 0= AND ELSE 0 FALSE THEN WHILE
    CFG-LINE SWAP  2DUP 0 FIELD a u HAS?
    IF #FOUND 100 * FOUND + 100 PLACE-MAX  #FOUND 1+ TO #FOUND ELSE 2DROP THEN
  REPEAT DROP  f CLOSE-FILE DROP ;
: FOUND$ ( i -- c-addr u )  100 * FOUND + COUNT ;
: FOUND-ROW ( i row -- )
  {: i row :}  $CLEAR S"  " $+ i FOUND$ 0 FIELD $+ S" , " $+ i FOUND$ 1 FIELD $+  0 row 53 $AT-FIELD ;
CREATE NAME$ 32 ALLOT
: COMMAS>SPACES ( c-addr u -- )  BOUNDS ?DO I C@ [CHAR] , = IF BL I C! THEN LOOP ;
: NUMBER-TOKEN ( c-addr u -- c-addr' u' flag ) ( F: -- r | )   \ the next word, as a number
  NEXT-TOKEN DUP 0= IF 2DROP FALSE EXIT THEN >FLOAT ;
: TWO-NUMBERS ( c-addr u -- flag ) ( F: -- a b | )   \ two numbers, and nothing else
  2DUP COMMAS>SPACES
  NUMBER-TOKEN 0= IF 2DROP FALSE EXIT THEN
  NUMBER-TOKEN 0= IF 2DROP FDROP FALSE EXIT THEN
  TRIM NIP 0= IF TRUE ELSE FDROP FDROP FALSE THEN ;
\ A place: a Maidenhead locator, a latitude and longitude, or a city's name
: PLACE? ( c-addr u -- flag ) ( F: -- lat lon | )   \ its name in NAME$
  TRIM DUP 0= IF 2DROP FALSE EXIT THEN
  2DUP NAME$ 32 PLACE-MAX
  2DUP GRID>LATLON IF 2DROP TRUE EXIT THEN
  2DUP PLACE-LINE$ 128 PLACE-MAX  PLACE-LINE$ COUNT TWO-NUMBERS IF 2DROP TRUE EXIT THEN
  4000 ALLOCATE IF DROP 2DROP FALSE EXIT THEN TO FOUND
  FIND-CITIES
  #FOUND 0= IF FOUND FREE DROP S" No such locator, place or city -- any key" NOTE-BAR GETKEY DROP FALSE EXIT THEN
  #FOUND 1 = IF 0 ELSE
    BLACK FILL-SCREEN  S" Which one?" TITLE-BAR  S" Up/Down choose, Enter takes it, Esc not" KEY-BAR
    0 TO LIST-TOP  1 TO LIST-H  2 TO LIST-ROW  21 TO LIST-ROWS
    #FOUND 0 ['] FOUND-ROW LIST-PICK  K-ENTER <> IF DROP FOUND FREE DROP FALSE EXIT THEN
  THEN
  FOUND$ 2DUP 0 FIELD NAME$ 32 PLACE-MAX
  2DUP 2 FIELD >FLOAT 0= IF 0E0 THEN  3 FIELD >FLOAT 0= IF 0E0 THEN
  FOUND FREE DROP TRUE ;

\ ---------------------------------------------------------------- working it out

: DATE@ ( -- month day )   \ the day predicted for: today (UTC), or the one chosen
  PICK-MONTH IF PICK-MONTH PICK-DAY EXIT THEN
  CLOCK-SET? IF UTC-TIME&DATE DROP SWAP >R NIP NIP NIP R> ELSE 1 1 THEN ;
: MON$ ( 1..12 -- c-addr 3 )  1- 3 * S" JanFebMarAprMayJunJulAugSepOctNovDec" DROP + 3 ;
: SSN-USED ( F: -- ssn )  USE-SSN? IF SOLAR-SSN ELSE SOLAR-FLUX FLUX>SSN THEN ;
: SOLAR? ( -- flag )  USE-SSN? IF SOLAR-SSN F0> ELSE SOLAR-FLUX F0> THEN ;
: WORK-OUT ( -- )
  FALSE TO HAVE-MUFS
  HAVE-FROM HAVE-TO AND SOLAR? AND 0= IF EXIT THEN
  FROM-LAT FROM-LON TO-LAT TO-LON MUF-PATH
  DATE@ {: mo dy :}
  25 0 DO mo S>F dy S>F I 24 MOD S>F SSN-USED MINIMUF  MUFS I FLOATS + F! LOOP
  TRUE TO HAVE-MUFS ;
: MUF@ ( h -- ) ( F: -- mhz )  FLOATS MUFS + F@ ;

\ The bands: their lowest frequencies and names
CREATE BAND-MHZ  1800 , 3500 , 5330 , 7000 , 10100 , 14000 , 18068 , 21000 , 24890 , 28000 , 50000 ,
CREATE BAND-NAMES  S" 160 80  60  40  30  20  17  15  12  10  6   " DUP C, HERE SWAP DUP ALLOT MOVE
11 CONSTANT #BANDS
: BAND-KHZ ( i -- khz )  CELLS BAND-MHZ + @ ;
: BAND$ ( i -- c-addr u )  4 * BAND-NAMES 1+ + 4 -TRAILING ;
: BAND-BELOW ( F: mhz -- ) ( -- i | -1 )   \ the highest band that starts below a frequency
  1000E0 F* F>S  -1 #BANDS 0 DO OVER I BAND-KHZ > IF DROP I THEN LOOP NIP ;

\ ---------------------------------------------------------------- the chart
\ Hours across (UTC, 11 pixels each), MHz up, from y 30 to 200; the bands
\ are named on the right, clear of the lines

28 CONSTANT CX   292 CONSTANT CX1   30 CONSTANT CY0   200 CONSTANT CY1
0 VALUE TOP-MHZ
: HOUR-X ( h -- x )  11 * CX + ;
: MHZ-Y ( F: mhz -- ) ( -- y )  CY1 CY0 - S>F F* TOP-MHZ S>F F/ F>S CY1 SWAP - CY0 MAX ;
: SCALE ( -- )   \ a top that the highest MUF fits under, in tens
  0E0 25 0 DO I MUF@ FMAX LOOP 1.1E0 F*  10E0 F/ FCEIL F>S 10 * 20 MAX 60 MIN TO TOP-MHZ ;
: DASHES ( y -- )   \ a dotted line across the chart
  CX1 CX ?DO I OVER 3 1 FILL-RECT 6 +LOOP DROP ;
: MHZ-LABEL ( n -- )   \ a number of MHz at the left, at its height
  DUP S>F MHZ-Y 6 - SWAP N>$ DUP 4 SWAP - 6 * 3 ROLL 2SWAP XY-TEXT ;
: DRAW-CHART ( -- )
  BLACK COLOR 0 CY0 2 - 320 CY1 CY0 - 16 + FILL-RECT
  BLACK TEXT-BG !
  TOP-MHZ 1+ 0 DO                                     \ the MHz lines, every 5
    DARK-GRAY COLOR  CX I S>F MHZ-Y CX1 CX - 1 FILL-RECT
    GRAY COLOR  I MHZ-LABEL
  5 +LOOP
  25 0 DO DARK-GRAY COLOR I HOUR-X CY0 1 CY1 CY0 - FILL-RECT                \ the hours
    GRAY COLOR I HOUR-X 6 - CY1 4 + I 24 MOD 2 N>$0 XY-TEXT  3 +LOOP
  1000 #BANDS 0 DO I BAND-KHZ 1000 / TOP-MHZ < IF                      \ the bands, upwards,
    TEAL COLOR  I BAND-KHZ S>F 1000E0 F/ MHZ-Y DUP DASHES             \ each name at least
    10 - SWAP 9 - MIN  CYAN COLOR  CX1 4 + OVER I BAND$ GTEXT THEN LOOP DROP  \ 9 above the last
  24 0 DO                                                            \ FOT, then MUF
    GREEN COLOR  I HOUR-X I MUF@ 0.85E0 F* MHZ-Y  I 1+ HOUR-X I 1+ MUF@ 0.85E0 F* MHZ-Y LINE
    YELLOW COLOR I HOUR-X I MUF@ MHZ-Y  I 1+ HOUR-X I 1+ MUF@ MHZ-Y  2OVER 2OVER LINE
      1- ROT 1- ROT ROT LINE
  LOOP
  WHITE COLOR  HOUR HOUR-X CY0 1 CY1 CY0 - FILL-RECT                   \ the hour chosen
  HOUR HOUR-X HOUR MUF@ MHZ-Y 3 FILL-CIRCLE ;

\ ---------------------------------------------------------------- the screen

: KP$ ( -- c-addr u )   \ how disturbed the Earth's field is
  <$ S" Kp " $+ SOLAR-KP 1 F>$ $+
  SOLAR-KP 2.5E0 F< IF S"  quiet" ELSE SOLAR-KP 3.5E0 F< IF S"  unsettled" ELSE
  SOLAR-KP 4.5E0 F< IF S"  active" ELSE S"  storm" THEN THEN THEN $+ $> ;
: DRAW-TITLE ( -- )
  $CLEAR S" MUF  " $+
  HAVE-FROM IF FROM-LAT FROM-LON 6 LATLON>GRID $+ ELSE S" ?" $+ THEN  S"  to " $+
  HAVE-TO IF TO-NAME COUNT DUP IF $+ ELSE 2DROP TO-LAT TO-LON 6 LATLON>GRID $+ THEN ELSE S" ?" $+ THEN
  $@ TITLE-BAR ;
: DRAW-PATH ( -- )   \ row 1: how far, which way
  1 1 CLEAR-ROWS  HAVE-FROM HAVE-TO AND 0= IF EXIT THEN
  $CLEAR FROM-LAT FROM-LON TO-LAT TO-LON GC-DIST 0 F>$ $+ S"  km, beam " $+
  FROM-LAT FROM-LON TO-LAT TO-LON GC-BEARING 0 F>$ $+ S"  degrees (long path " $+
  FROM-LAT FROM-LON TO-LAT TO-LON GC-BEARING 180E0 F+ 360E0 FWRAP 0 F>$ $+ [CHAR] ) $C+
  BLACK TEXT-BG ! LIGHT-GRAY COLOR 0 1 53 $AT-FIELD ;
: DRAW-HOUR ( -- )   \ rows 18-19: the hour chosen
  18 19 CLEAR-ROWS  HAVE-MUFS 0= IF EXIT THEN
  $CLEAR HOUR 2 N>$0 $+ S" :00 UTC" $+
  TIMEZONE@ IF S"  (" $+ HOUR 60 * TIMEZONE@ + 1440 + 1440 MOD 60 /MOD 2 N>$0 $+ [CHAR] : $C+ 2 N>$0 $+
    S"  here)" $+ THEN
  S"   MUF " $+ HOUR MUF@ 1 F>$ $+ S"  MHz, best " $+ HOUR MUF@ 0.85E0 F* 1 F>$ $+ S"  MHz" $+
  BLACK TEXT-BG ! WHITE COLOR 0 18 53 $AT-FIELD
  $CLEAR HOUR MUF@ 0.85E0 F* BAND-BELOW DUP 0< IF DROP S" No amateur band is open" $+ ELSE
    S" Best band: " $+ BAND$ $+ S"  m" $+ THEN
  HOUR MUF@ BAND-BELOW DUP 0< IF DROP ELSE S"     Highest open: " $+ BAND$ $+ S"  m" $+ THEN
  YELLOW COLOR 0 19 53 $AT-FIELD ;
: DRAW-SOLAR ( -- )   \ rows 21-23: the sun, and what the prediction uses
  21 23 CLEAR-ROWS  BLACK TEXT-BG !
  $CLEAR SOLAR-FLUX F0> IF S" Solar flux " $+ SOLAR-FLUX 0 F>$ $+ S"  (" $+ FLUX-WHEN COUNT 10 MIN $+
    S" ): sunspot number " $+ SOLAR-FLUX FLUX>SSN 0 F>$ $+ ELSE S" No solar flux yet" $+ THEN
  LIGHT-GRAY COLOR 0 21 53 $AT-FIELD
  $CLEAR SOLAR-SSN F0> IF S" Month's SSN " $+ SOLAR-SSN 0 F>$ $+ S"  (" $+ SSN-WHEN COUNT $+
    S" )" $+ ELSE S" No month's sunspot number yet" $+ THEN
  SOLAR-KP F0< 0= IF S"    " $+ KP$ $+ THEN
  0 22 53 $AT-FIELD
  $CLEAR S" Predicting from " $+ USE-SSN? IF S" the month's sunspot number" ELSE S" today's flux" THEN $+
  S"  for " $+ DATE@ SWAP MON$ ROT N>$ $+ BL $C+ $+
  CYAN COLOR 0 23 53 $AT-FIELD ;
: DRAW-HINT ( -- )   \ what is missing, in place of the chart
  BLACK COLOR 0 CY0 2 - 320 CY1 CY0 - 16 + FILL-RECT  BLACK TEXT-BG ! YELLOW COLOR
  HAVE-TO 0= IF 2 4 S" T: the place to reach -- a locator such as JO01," AT-TEXT
    2 5 S"    a latitude and longitude, or a city's name" AT-TEXT THEN
  HAVE-FROM 0= IF 2 7 S" F: where you are" AT-TEXT THEN
  SOLAR? 0= IF 2 9 S" U: solar data from NOAA (a Pico 2 W with Wi-Fi)," AT-TEXT
    2 10 S"    or S the solar flux, N the sunspot number" AT-TEXT THEN ;
: MUF-KEYS ( -- )  S" Left/Right hour  T to  F from  U update  F1 more  Esc" KEY-BAR ;
: DRAW-ALL ( -- )
  BLACK FILL-SCREEN  WORK-OUT  DRAW-TITLE DRAW-PATH
  HAVE-MUFS IF SCALE DRAW-CHART ELSE DRAW-HINT THEN
  DRAW-HOUR DRAW-SOLAR MUF-KEYS ;

\ ---------------------------------------------------------------- keys

: ASK-NUMBER ( c-addr u -- flag ) ( F: -- r | )
  ASK-LINE IF TRIM DUP IF >FLOAT EXIT THEN THEN 2DROP FALSE ;
: SET-TO ( -- )
  S" To where? A locator, lat and lon, or a city's name:" ASK-LINE 0= IF 2DROP EXIT THEN
  PLACE? IF TO TO-LON TO TO-LAT TRUE TO HAVE-TO  NAME$ COUNT TO-NAME 32 PLACE-MAX SAVE-PLACES THEN ;
: SET-FROM ( -- )
  S" From where? Locator or lat lon (Enter: My station):" ASK-LINE 0= IF 2DROP EXIT THEN
  TRIM DUP 0= IF 2DROP STATION-LOAD MY-QTH IF TO FROM-LON TO FROM-LAT TRUE TO HAVE-FROM 0 FROM-NAME C! SAVE-PLACES THEN EXIT THEN
  PLACE? IF TO FROM-LON TO FROM-LAT TRUE TO HAVE-FROM  NAME$ COUNT FROM-NAME 32 PLACE-MAX SAVE-PLACES THEN ;
: SET-FLUX ( -- )
  S" Today's solar flux (10.7 cm), such as 140:" ASK-NUMBER IF
    0E0 FMAX TO SOLAR-FLUX  S" typed" FLUX-WHEN 24 PLACE-MAX  FALSE TO USE-SSN? SAVE-SOLAR SAVE-PLACES THEN ;
: SET-SSN ( -- )
  S" Sunspot number (smoothed, for the month), say 80:" ASK-NUMBER IF
    0E0 FMAX TO SOLAR-SSN  S" typed" SSN-WHEN 12 PLACE-MAX  TRUE TO USE-SSN? SAVE-SOLAR SAVE-PLACES THEN ;
: SET-DATE ( -- )
  S" The month and day, such as 6 21 (Enter: today):" ASK-LINE 0= IF 2DROP EXIT THEN
  TRIM DUP 0= IF 2DROP 0 TO PICK-MONTH EXIT THEN
  TWO-NUMBERS IF F>S 1 MAX 31 MIN TO PICK-DAY  F>S 1 MAX 12 MIN TO PICK-MONTH THEN ;
: MUF-HELP ( -- )
  S" MUF: the keys" TEXT-PAGE
  S" Left/Right  the hour (UTC)" PAGE-LINE
  S" T           the place to reach: a locator (JO01)," PAGE-LINE
  S"             latitude and longitude, or a city" PAGE-LINE
  S" F           where you are (Enter: My station)" PAGE-LINE
  S" U           solar data from NOAA (Pico 2 W)" PAGE-LINE
  S" S, N        type the solar flux, the sunspot number" PAGE-LINE
  S" M           predict from today's flux, or from the" PAGE-LINE
  S"             month's sunspot number" PAGE-LINE
  S" D           another date (Enter alone: today)" PAGE-LINE
  S" " PAGE-LINE
  S" Yellow: the MUF, the highest frequency the F2 layer" PAGE-LINE
  S" returns. Green: 85% of it, the best to use. MINIMUF" PAGE-LINE
  S" gives monthly medians: on half the days the MUF is" PAGE-LINE
  S" higher. It knows nothing of sporadic E or of the" PAGE-LINE
  S" absorption that closes the low bands by day, and a" PAGE-LINE
  S" magnetic storm (Kp 5 or more) can close a path." PAGE-LINE
  WAIT-PAGE ;
: MUF ( -- )   \ HF propagation, hour by hour
  CLEAR-KNOWN
  S" apps/radio/solar.txt" ['] SOLAR-LINE READ-LINES
  S" apps/radio/muf.cfg" ['] PLACE-LINE READ-LINES
  HAVE-FROM 0= IF STATION-LOAD MY-QTH IF TO FROM-LON TO FROM-LAT TRUE TO HAVE-FROM THEN THEN
  CLOCK-SET? IF UTC-TIME&DATE 2DROP DROP NIP NIP ELSE 12 THEN TO HOUR
  APP-SCREEN
  BEGIN
    DRAW-ALL
    BEGIN
      GETKEY CASE
        K-LEFT OF HOUR 23 + 24 MOD TO HOUR  HAVE-MUFS IF DRAW-CHART DRAW-HOUR THEN FALSE ENDOF
        K-RIGHT OF HOUR 1+ 24 MOD TO HOUR  HAVE-MUFS IF DRAW-CHART DRAW-HOUR THEN FALSE ENDOF
        [CHAR] t OF SET-TO TRUE ENDOF        [CHAR] T OF SET-TO TRUE ENDOF
        [CHAR] f OF SET-FROM TRUE ENDOF      [CHAR] F OF SET-FROM TRUE ENDOF
        [CHAR] u OF UPDATE-SOLAR TRUE ENDOF  [CHAR] U OF UPDATE-SOLAR TRUE ENDOF
        [CHAR] s OF SET-FLUX TRUE ENDOF      [CHAR] S OF SET-FLUX TRUE ENDOF
        [CHAR] n OF SET-SSN TRUE ENDOF       [CHAR] N OF SET-SSN TRUE ENDOF
        [CHAR] m OF USE-SSN? 0= TO USE-SSN? SAVE-PLACES TRUE ENDOF
        [CHAR] M OF USE-SSN? 0= TO USE-SSN? SAVE-PLACES TRUE ENDOF
        [CHAR] d OF SET-DATE TRUE ENDOF      [CHAR] D OF SET-DATE TRUE ENDOF
        K-F1 OF MUF-HELP TRUE ENDOF
        K-ESC OF END-APP-SCREEN EXIT ENDOF
        FALSE SWAP
      ENDCASE
    UNTIL
  AGAIN ;
