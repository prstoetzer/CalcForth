\ spacewx.fs -- space weather, from NOAA's Space Weather Prediction Center
\ on a Pico 2 W: the solar flux and sunspot number, the planetary K index
\ for the last week, the X-ray flux for the last six hours (flares), the
\ solar wind and NOAA's R, S and G scales. What was fetched last is kept in
\ apps/radio/spacewx.txt, and the flux, sunspot number and K index in
\ apps/radio/solar.txt for the MUF tool.
\ A CalcForth radio tool: RADIO, or  INCLUDE apps/radio/spacewx.fs  then  SPACEWX
\ Keys: U fetch now; F1 help; Esc.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/json.fs
REQUIRE apps/lib/jsonfile.fs
REQUIRE apps/lib/web.fs
REQUIRE apps/lib/time.fs
DECIMAL

\ ---------------------------------------------------------------- what is known
FVALUES SFI SSN KP WIND BZ BT XNOW
64 CONSTANT /KPS   CREATE KPS /KPS FLOATS ALLOT   0 VALUE #KPS
72 CONSTANT /XS    CREATE XS /XS FLOATS ALLOT     0 VALUE #XS     \ log10 of the flux, every 5 minutes
CREATE WHEN$ 24 ALLOT   CREATE SSN-WHEN 12 ALLOT   CREATE KP-WHEN 24 ALLOT
CREATE SCALES 3 ALLOT   \ R, S, G: 0 to 5
: CLEAR-KNOWN ( -- )
  -1E0 FDUP TO SFI FDUP TO SSN FDUP TO KP FDUP TO WIND FDUP TO BZ FDUP TO BT TO XNOW
  0 TO #KPS  0 TO #XS  0 WHEN$ C!  0 SSN-WHEN C!  0 KP-WHEN C!  SCALES 3 0 FILL ;

\ ---------------------------------------------------------------- fetching
8192 CONSTANT /NOAA   0 VALUE NOAA   0 VALUE #NOAA
: NOAA-GET ( url u -- ior )  NOAA /NOAA FETCH SWAP TO #NOAA ;
: NUM-OF ( c-addr u key u -- flag ) ( F: -- r | )   \ a number in the first object with this key
  2SWAP JSON-ITEMS JSON-NEXT 0= IF 2DROP 2DROP FALSE EXIT THEN 2SWAP 2DROP
  2SWAP JSON-KEY IF JSON>F ELSE FALSE THEN ;
: GET-SUMMARY ( -- ior )
  S" https://services.swpc.noaa.gov/products/summary/10cm-flux.json" NOAA-GET ?DUP IF EXIT THEN
  NOAA #NOAA S" flux" NUM-OF IF TO SFI THEN
  S" https://services.swpc.noaa.gov/products/summary/solar-wind-speed.json" NOAA-GET ?DUP IF EXIT THEN
  NOAA #NOAA S" proton_speed" NUM-OF IF TO WIND THEN
  S" https://services.swpc.noaa.gov/products/summary/solar-wind-mag-field.json" NOAA-GET ?DUP IF EXIT THEN
  NOAA #NOAA S" bz_gsm" NUM-OF IF TO BZ THEN  NOAA #NOAA S" bt" NUM-OF IF TO BT THEN  0 ;
: THIS-MONTH$ ( -- c-addr u )   \ 2026-12
  <$ UTC-TIME&DATE N>$ $+ [CHAR] - $C+ 2 N>$0 $+ 2DROP 2DROP $> ;
: GET-SSN ( -- ior )   \ the smoothed sunspot number NOAA predicts for this month
  S" https://services.swpc.noaa.gov/json/solar-cycle/predicted-solar-cycle.json" NOAA-GET ?DUP IF EXIT THEN
  NOAA #NOAA THIS-MONTH$ SEARCH IF
    THIS-MONTH$ SSN-WHEN 12 PLACE-MAX
    2DUP S" predicted_ssn" SEARCH IF 13 /STRING [CHAR] : SKIP-PAST JSON>F IF TO SSN THEN ELSE 2DROP THEN
  THEN 2DROP 0 ;
: KP-ITEM ( c-addr u -- )   \ an object of the K index file
  #KPS /KPS < 0= IF KPS FLOAT+ KPS /KPS 1- FLOATS MOVE  #KPS 1- TO #KPS THEN
  2DUP S" Kp" JSON-KEY IF JSON>F IF #KPS FLOATS KPS + F!  #KPS 1+ TO #KPS THEN THEN
  S" time_tag" JSON-KEY IF PAD 24 JSON$ 16 MIN KP-WHEN 24 PLACE-MAX THEN ;
: GET-KP ( -- ior )
  S" https://services.swpc.noaa.gov/products/noaa-planetary-k-index.json" NOAA-GET ?DUP IF EXIT THEN
  0 TO #KPS  NOAA #NOAA JSON-ITEMS BEGIN JSON-NEXT WHILE KP-ITEM REPEAT 2DROP
  #KPS IF #KPS 1- FLOATS KPS + F@ TO KP THEN  0 ;
: SCALE ( c-addr u key u i -- )   \ one of NOAA's scales: "0":{"R":{"Scale":"1"...
  >R JSON-KEY IF S" Scale" JSON-KEY IF PAD 8 JSON$ DROP C@ [CHAR] 0 - 0 MAX 5 MIN R@ SCALES + C! THEN THEN R> DROP ;
: GET-SCALES ( -- ior )
  S" https://services.swpc.noaa.gov/products/noaa-scales.json" NOAA-GET ?DUP IF EXIT THEN
  NOAA #NOAA S" 0" JSON-KEY IF
    2DUP S" R" 0 SCALE  2DUP S" S" 1 SCALE  S" G" 2 SCALE
  THEN 0 ;
0 VALUE XMIN   \ the minute of the newest X-ray reading
: X-ITEM ( c-addr u -- flag )   \ an X-ray reading: keep the long band (0.1-0.8 nm), every 5 minutes
  2DUP S" energy" JSON-KEY 0= IF 2DROP TRUE EXIT THEN
  PAD 16 JSON$ S" 0.1-0.8nm" COMPARE IF 2DROP TRUE EXIT THEN
  2DUP S" time_tag" JSON-KEY 0= IF 2DROP TRUE EXIT THEN
  PAD 24 JSON$ DROP 14 + 2 0 0 2SWAP >NUMBER 2DROP D>S   ( c-addr u minute )
  5 MOD IF 2DROP TRUE EXIT THEN
  S" flux" JSON-KEY 0= IF TRUE EXIT THEN JSON>F 0= IF TRUE EXIT THEN
  1E-9 FMAX FLOG
  #XS /XS < 0= IF XS FLOAT+ XS /XS 1- FLOATS MOVE  #XS 1- TO #XS THEN
  #XS FLOATS XS + F!  #XS 1+ TO #XS  TRUE ;
: GET-XRAYS ( -- ior )
  S" https://services.swpc.noaa.gov/json/goes/primary/xrays-6-hour.json" S" apps/radio/xrays.tmp"
  FETCH-FILE ?DUP IF EXIT THEN
  0 TO #XS  S" apps/radio/xrays.tmp" 1 ['] X-ITEM JSON-EACH-FILE DROP
  S" apps/radio/xrays.tmp" DELETE-FILE DROP
  #XS IF #XS 1- FLOATS XS + F@ FALOG TO XNOW THEN 0 ;

\ ---------------------------------------------------------------- the files
: $NUM ( F: r -- )  FDUP F0< IF FDROP S" -" $+ ELSE 2 F>$ $+ THEN ;
: ISO-NOW$ ( -- c-addr u )   \ 2026-12-10T19:36, UTC
  <$ UNIX-NOW DUP SECS>DAYS CIVIL ROT N>$ $+ [CHAR] - $C+ SWAP 2 N>$0 $+ [CHAR] - $C+ 2 N>$0 $+
  [CHAR] T $C+ HH:MM$ $+ $> ;
: SAVE-WX ( -- )
  S" apps/radio/spacewx.txt" W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  $CLEAR S" WHEN " $+ WHEN$ COUNT $+ f $WRITE
  $CLEAR S" NOW " $+ SFI $NUM BL $C+ SSN $NUM BL $C+ KP $NUM BL $C+ WIND $NUM BL $C+
  BZ 2 F>$ $+ BL $C+ BT $NUM BL $C+ XNOW 1E-9 FMAX FLOG 3 F>$ $+ f $WRITE
  $CLEAR S" SCALES " $+ 3 0 DO SCALES I + C@ N>$ $+ BL $C+ LOOP f $WRITE
  #KPS 0 ?DO I 8 MOD 0= IF I IF f $WRITE THEN $CLEAR S" KP" $+ THEN
    BL $C+ I FLOATS KPS + F@ 2 F>$ $+ LOOP  #KPS IF f $WRITE THEN
  #XS 0 ?DO I 8 MOD 0= IF I IF f $WRITE THEN $CLEAR S" X" $+ THEN
    BL $C+ I FLOATS XS + F@ 3 F>$ $+ LOOP  #XS IF f $WRITE THEN
  f CLOSE-FILE DROP
  S" apps/radio/solar.txt" W/O CREATE-FILE IF DROP EXIT THEN TO f   \ for the MUF tool
  SFI F0> IF $CLEAR S" FLUX " $+ SFI 1 F>$ $+ BL $C+ ISO-NOW$ $+ f $WRITE THEN
  SSN F0< 0= IF $CLEAR S" SSN " $+ SSN 1 F>$ $+ BL $C+ SSN-WHEN COUNT $+ f $WRITE THEN
  KP F0< 0= IF $CLEAR S" KP " $+ KP 2 F>$ $+ BL $C+ KP-WHEN COUNT 16 MIN $+ f $WRITE THEN
  f CLOSE-FILE DROP ;
: F-TOKEN ( c-addr u -- c-addr' u' ) ( F: -- r )  NEXT-TOKEN >FLOAT 0= IF -1E0 THEN ;
CREATE WX-LN 200 ALLOT
: WX-LINE ( c-addr u -- )
  NEXT-TOKEN
  2DUP S" WHEN" COMPARE 0= IF 2DROP TRIM WHEN$ 24 PLACE-MAX EXIT THEN
  2DUP S" NOW" COMPARE 0= IF 2DROP F-TOKEN TO SFI F-TOKEN TO SSN F-TOKEN TO KP F-TOKEN TO WIND
    F-TOKEN TO BZ F-TOKEN TO BT F-TOKEN FALOG TO XNOW 2DROP EXIT THEN
  2DUP S" SCALES" COMPARE 0= IF 2DROP 3 0 DO NEXT-TOKEN DROP C@ [CHAR] 0 - SCALES I + C! LOOP 2DROP EXIT THEN
  2DUP S" KP" COMPARE 0= IF 2DROP BEGIN NEXT-TOKEN DUP WHILE >FLOAT IF #KPS /KPS < IF
      #KPS FLOATS KPS + F! #KPS 1+ TO #KPS ELSE FDROP THEN THEN REPEAT 2DROP 2DROP EXIT THEN
  S" X" COMPARE 0= IF BEGIN NEXT-TOKEN DUP WHILE >FLOAT IF #XS /XS < IF
      #XS FLOATS XS + F! #XS 1+ TO #XS ELSE FDROP THEN THEN REPEAT 2DROP THEN 2DROP ;
: LOAD-WX ( -- )
  CLEAR-KNOWN
  S" apps/radio/spacewx.txt" R/O OPEN-FILE IF DROP EXIT THEN {: f :}
  BEGIN WX-LN 198 f READ-LINE 0= AND WHILE WX-LN SWAP WX-LINE REPEAT DROP f CLOSE-FILE DROP ;
: UPDATE-WX ( -- )
  S" Fetching from NOAA's Space Weather Prediction Center..." NOTE-BAR
  NET-READY? 0= IF -322 WEB-ERROR$ NOTE-BAR GETKEY DROP EXIT THEN
  /NOAA ALLOCATE IF DROP EXIT THEN TO NOAA
  GET-SUMMARY ?DUP 0= IF GET-SSN ?DUP 0= IF GET-KP ?DUP 0= IF GET-SCALES ?DUP 0= IF
    NOAA FREE DROP 0 TO NOAA  GET-XRAYS THEN THEN THEN THEN
  NOAA IF NOAA FREE DROP 0 TO NOAA THEN
  ?DUP IF WEB-ERROR$ NOTE-BAR GETKEY DROP EXIT THEN
  <$ UNIX-NOW DUP SECS>DAYS DAY-MONTH$ $+ BL $C+ HH:MM$ $+ [CHAR] z $C+ $> WHEN$ 24 PLACE-MAX
  SAVE-WX ;

\ ---------------------------------------------------------------- the screen

: X-CLASS$ ( F: flux -- ) ( -- c-addr u )   \ C2.4
  FDUP 1E-9 F< IF FDROP S" -" EXIT THEN
  FDUP FLOG FLOOR F>S -8 MAX -4 MIN {: e :}
  <$ e CASE -8 OF [CHAR] A ENDOF -7 OF [CHAR] B ENDOF -6 OF [CHAR] C ENDOF
    -5 OF [CHAR] M ENDOF >R [CHAR] X R> ENDCASE $C+
  e NEGATE S>F FALOG F* 1 F>$ $+ $> ;
: KP-COLOR ( F: kp -- ) ( -- color )
  FDUP 4E0 F< IF FDROP GREEN EXIT THEN  FDUP 5E0 F< IF FDROP YELLOW EXIT THEN
  7E0 F< IF ORANGE ELSE RED THEN ;
: BIG ( col c-addr u label u -- )   \ a reading with its name under it
  {: col a u la lu :}
  LIGHT-GRAY COLOR col 3 la lu AT-TEXT  WHITE COLOR col 2 a u AT-TEXT ;
: READINGS ( -- )
  0 <$ SFI F0< IF S" -" $+ ELSE SFI 0 F>$ $+ THEN $> S" Flux" BIG
  7 <$ SSN F0< IF S" -" $+ ELSE SSN 0 F>$ $+ THEN $> S" SSN" BIG
  13 <$ KP $NUM $> S" Kp" BIG
  20 <$ XNOW X-CLASS$ $+ $> S" X-rays" BIG
  29 <$ WIND F0< IF S" -" $+ ELSE WIND 0 F>$ $+ THEN $> S" Wind km/s" BIG
  40 <$ BZ BT F0< IF FDROP S" -" $+ ELSE 1 F>$ $+ THEN $> S" Bz nT" BIG
  WHITE COLOR 47 2 <$ S" R" $+ SCALES C@ N>$ $+ $> AT-TEXT
  47 3 <$ S" S" $+ SCALES 1+ C@ N>$ $+ S"  G" $+ SCALES 2 + C@ N>$ $+ $> AT-TEXT ;
: KP-CHART ( -- )   \ the last week, three hours a bar
  LIGHT-GRAY COLOR 0 5 S" Planetary K index, the last week" AT-TEXT
  DARK-GRAY COLOR  10 0 DO 24 135 I 7 * - 280 1 FILL-RECT LOOP
  GRAY COLOR 6 66 S" 9" XY-TEXT 6 94 S" 5" XY-TEXT 6 129 S" 0" XY-TEXT
  #KPS 0 ?DO I FLOATS KPS + F@ FDUP KP-COLOR COLOR
    7E0 F* F>S 1 MAX  24 I #KPS - 56 + 5 * +  SWAP 135 OVER - SWAP 4 SWAP FILL-RECT
  LOOP ;
: X-CHART ( -- )   \ the last six hours, on a scale of classes A to X
  LIGHT-GRAY COLOR 0 12 S" X-rays (0.1-0.8 nm), the last six hours" AT-TEXT
  5 0 DO DARK-GRAY COLOR 24 160 I 20 * + 288 1 FILL-RECT
    GRAY COLOR 6 154 I 20 * + S" XMCBA" DROP I + 1 XY-TEXT LOOP
  YELLOW COLOR
  #XS 1 > IF #XS 1 DO
    24 I 1- 4 * + 160 -4E0 I 1- FLOATS XS + F@ F- 20E0 F* F>S + 160 MAX 250 MIN
    24 I 4 * + 160 -4E0 I FLOATS XS + F@ F- 20E0 F* F>S + 160 MAX 250 MIN LINE
  LOOP THEN ;
: OUTLOOK$ ( -- c-addr u )   \ a rough guide to the HF bands
  KP 5E0 F< 0= IF S" Geomagnetic storm: HF poor, aurora possible" EXIT THEN
  XNOW 1E-4 F< 0= IF S" X-class flare: daylight HF may black out" EXIT THEN
  SFI F0< IF S" " EXIT THEN
  SFI 150E0 F< 0= KP 3E0 F< AND IF S" High flux, quiet field: good up to 10 m" EXIT THEN
  SFI 100E0 F< 0= IF S" Fair: 20 to 12 m in daylight" EXIT THEN
  S" Low flux: the lower bands are better" ;
: WX-SCREEN ( -- )
  BLACK FILL-SCREEN BLACK TEXT-BG !
  <$ S" Space weather  " $+ WHEN$ COUNT $+ $> TITLE-BAR
  READINGS KP-CHART X-CHART
  CYAN COLOR 0 22 OUTLOOK$ AT-TEXT
  GRAY COLOR 0 23 S" Data: NOAA Space Weather Prediction Center" AT-TEXT
  S" U update, F1 help, Esc" KEY-BAR ;
: WX-HELP ( -- )
  S" Space weather" TEXT-PAGE
  S" Flux: the Sun's radio noise at 10.7 cm (2800 MHz)," PAGE-LINE
  S" in solar flux units: above 150 the high HF bands" PAGE-LINE
  S" open well. SSN: the sunspot number NOAA predicts for" PAGE-LINE
  S" the month (smoothed). Both feed the MUF tool." PAGE-LINE
  S" " PAGE-LINE
  S" Kp: how disturbed the Earth's magnetic field is, 0" PAGE-LINE
  S" to 9; 5 and over is a storm (G1-G5), bad for HF." PAGE-LINE
  S" X-rays: flares are classed A, B, C, M and X, each" PAGE-LINE
  S" ten times the last; M and X can black out HF on the" PAGE-LINE
  S" daylit side of the Earth for minutes or hours." PAGE-LINE
  S" Solar wind: its speed, and Bz, the north-south part" PAGE-LINE
  S" of its magnetic field: southward (-) lets it in." PAGE-LINE
  S" R, S, G: NOAA's scales for radio blackouts, solar" PAGE-LINE
  S" radiation storms and geomagnetic storms (0 to 5)." PAGE-LINE
  S" " PAGE-LINE
  S" The outlook line is only a rough rule of thumb." PAGE-LINE
  WAIT-PAGE ;
: SPACEWX ( -- )
  APP-SCREEN LOAD-WX
  WHEN$ C@ 0= IF UPDATE-WX THEN
  BEGIN
    WX-SCREEN
    GETKEY CASE
      [CHAR] u OF UPDATE-WX ENDOF  [CHAR] U OF UPDATE-WX ENDOF
      K-F1 OF WX-HELP ENDOF
      K-ESC OF END-APP-SCREEN EXIT ENDOF
    ENDCASE
  AGAIN ;
