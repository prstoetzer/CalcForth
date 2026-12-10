\ callsign.fs -- Callsigns: where a callsign is from (its DXCC entity,
\ continent and zones, from AD1C's cty.dat), the beam heading and distance
\ to it, and its local time; with a Pico 2 W and a QRZ.com login, the
\ station's name, address, grid square and QSL details.
\ A CalcForth radio tool: RADIO, or  INCLUDE apps/radio/callsign.fs  then  CALLSIGN
\ Keys: C another call; Q QRZ.com; M the map or more lines; U the MUF
\ tool's destination; D download cty.dat; F1 help; Esc.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/station.fs
REQUIRE apps/lib/web.fs
REQUIRE apps/lib/cty.fs
REQUIRE apps/lib/qrz.fs
REQUIRE apps/lib/worldmap.fs
REQUIRE apps/lib/time.fs
DECIMAL

CREATE THE-CALL 34 ALLOT   0 THE-CALL C!
0 VALUE FOUND?   0 VALUE QRZ?   0 VALUE HOME?   0 VALUE THERE?   TRUE VALUE MAP?
FVALUES HOME-LAT HOME-LON THERE-LAT THERE-LON
CREATE CALL-NOTE 82 ALLOT   0 CALL-NOTE C!

\ ---------------------------------------------------------------- looking up

: NOTE! ( c-addr u -- )  CALL-NOTE 82 PLACE-MAX ;
: QRZ-PLACE ( -- flag ) ( F: -- lat lon | )   \ where QRZ.com says the station is
  S" grid" QRZ-FIELD DUP 4 < IF 2DROP FALSE ELSE GRID>LATLON THEN ;
: WHERE ( -- )   \ the place to aim at: QRZ.com's grid square, else the entity's
  FALSE TO THERE?
  QRZ? IF QRZ-PLACE IF TO THERE-LON TO THERE-LAT TRUE TO THERE? EXIT THEN THEN
  FOUND? IF CTY-LAT TO THERE-LAT CTY-LON TO THERE-LON TRUE TO THERE? THEN ;
: LOOK-UP ( c-addr u -- )
  2DUP 32 MIN THE-CALL 34 PLACE-MAX  0 CALL-NOTE C!  FALSE TO QRZ?
  CTY-FIND TO FOUND?
  FOUND? 0= IF CTY-WHY CASE
    1 OF S" No cty.dat yet: D downloads it, or copy it to apps/radio" NOTE! ENDOF
    2 OF S" Not in the country file" NOTE! ENDOF
    3 OF S" At sea or in the air: in no country" NOTE! ENDOF
  ENDCASE THEN
  WHERE ;
: ASK-QRZ ( -- )
  THE-CALL C@ 0= IF EXIT THEN
  S" Asking QRZ.com..." NOTE-BAR
  THE-CALL COUNT QRZ-LOOKUP ?DUP IF QRZ-ERROR$ NOTE! FALSE TO QRZ? ELSE TRUE TO QRZ? FALSE TO MAP? THEN
  WHERE ;

\ ---------------------------------------------------------------- the screen

: KM$ ( F: km -- ) ( -- c-addr u )
  <$ FDUP 0 F>$ $+ S"  km  " $+ 0.621371E0 F* 0 F>$ $+ S"  mi" $+ $> ;
: LABEL ( row c-addr u -- )  LIGHT-GRAY COLOR ROT 1 SWAP 2SWAP AT-TEXT ;
: SAY ( col row c-addr u -- )  WHITE COLOR AT-TEXT ;
: CONT$ ( -- c-addr u )
  CTY-CONT COUNT 2DUP S" NA" COMPARE 0= IF 2DROP S" North America" EXIT THEN
  2DUP S" SA" COMPARE 0= IF 2DROP S" South America" EXIT THEN
  2DUP S" EU" COMPARE 0= IF 2DROP S" Europe" EXIT THEN
  2DUP S" AF" COMPARE 0= IF 2DROP S" Africa" EXIT THEN
  2DUP S" AS" COMPARE 0= IF 2DROP S" Asia" EXIT THEN
  2DUP S" OC" COMPARE 0= IF 2DROP S" Oceania" EXIT THEN
  2DUP S" AN" COMPARE 0= IF 2DROP S" Antarctica" EXIT THEN ;
: LOCAL-TIME$ ( -- c-addr u )   \ the time there now, by the country file's offset
  <$ UNIX-NOW CTY-UTC 3600E0 F* F>S + DUP 86400 MOD 3600 / 2 N>$0 $+ [CHAR] : $C+
  3600 MOD 60 / 2 N>$0 $+ S"  (UTC" $+ CTY-UTC F0< 0= IF [CHAR] + $C+ THEN
  CTY-UTC FDUP FFRAC F0= IF F>S N>$ ELSE 1 F>$ THEN $+ [CHAR] ) $C+ $> ;
: ENTITY-ROWS ( -- )
  YELLOW COLOR  1 2 THE-CALL COUNT AT-TEXT
  FOUND? 0= IF EXIT THEN
  $CLEAR CTY-NAME COUNT $+ S"  (" $+ CTY-PFX COUNT $+ [CHAR] ) $C+  CTY-WAE? IF S"  WAE" $+ THEN
  WHITE COLOR 13 2 40 $AT-FIELD
  3 S" Zones" LABEL  $CLEAR CONT$ $+ S"   CQ " $+ CTY-CQ N>$ $+ S"   ITU " $+ CTY-ITU N>$ $+ 13 3 40 $AT-FIELD
  CLOCK-SET? IF 4 S" Local time" LABEL 13 4 LOCAL-TIME$ SAY THEN ;
: AIM-ROWS ( -- )   \ beam heading and distance
  HOME? THERE? AND 0= IF EXIT THEN
  HOME-LAT HOME-LON THERE-LAT THERE-LON GC-BEARING  HOME-LAT HOME-LON THERE-LAT THERE-LON GC-DIST
  FSWAP
  5 S" Beam" LABEL  $CLEAR FDUP 0 F>$ $+ S"  deg   long path " $+ 180E0 F+ WRAP360 0 F>$ $+ S"  deg" $+
  WHITE COLOR 13 5 40 $AT-FIELD
  6 S" Distance" LABEL  FDUP KM$ 13 6 2SWAP SAY
  $CLEAR S" long path " $+ 40030E0 FSWAP F- KM$ $+ 13 7 40 $AT-FIELD ;
: ROW-TEXT ( row label u text u -- row' )   \ a labelled line, if there is text
  {: row la lu ta tu :}
  tu 0= row 23 > OR IF row EXIT THEN
  row la lu LABEL  13 row ta tu 40 AT-FIELD  row 1+ ;
: QRZ-ROW ( row label u field u -- row' )  QRZ-FIELD ROW-TEXT ;
: NAME$ ( -- c-addr u )
  <$ S" fname" QRZ-FIELD $+ BL $C+ S" name" QRZ-FIELD $+ $> TRIM ;
: TOWN$ ( -- c-addr u )
  <$ S" addr2" QRZ-FIELD $+  S" state" QRZ-FIELD DUP IF S" , " $+ $+ ELSE 2DROP THEN
  S" zip" QRZ-FIELD DUP IF BL $C+ $+ ELSE 2DROP THEN $> ;
: QSL$ ( -- c-addr u )
  <$ S" qslmgr" QRZ-FIELD DUP IF S" via " $+ $+ S"   " $+ ELSE 2DROP THEN
  S" lotw" QRZ-FIELD S" 1" COMPARE 0= IF S" LoTW " $+ THEN
  S" eqsl" QRZ-FIELD S" 1" COMPARE 0= IF S" eQSL " $+ THEN
  S" mqsl" QRZ-FIELD S" 1" COMPARE 0= IF S" by post" $+ THEN $> ;
: QRZ-ROWS ( -- )
  QRZ? 0= IF EXIT THEN
  9 S" Name" NAME$ ROW-TEXT
  S" Address" S" addr1" QRZ-ROW
  S" " TOWN$ ROW-TEXT
  S" Country" S" country" QRZ-ROW
  S" Grid" S" grid" QRZ-ROW
  S" County" S" county" QRZ-ROW
  S" Class" S" class" QRZ-ROW
  S" Expires" S" expdate" QRZ-ROW
  S" QSL" QSL$ ROW-TEXT
  S" Email" S" email" QRZ-ROW
  S" Message" QRZ-TAG IF 2>R S" QRZ.com" 2R> ROW-TEXT THEN DROP ;
: CALL-MAP ( -- )
  50 186 220 110 MAP-AT  DRAW-WORLD
  HOME? THERE? AND IF YELLOW COLOR HOME-LAT HOME-LON THERE-LAT THERE-LON MAP-GC THEN
  HOME? IF CYAN COLOR HOME-LAT HOME-LON 3 MAP-DOT THEN
  THERE? IF RED COLOR THERE-LAT THERE-LON 3 MAP-DOT THEN ;
: CALL-SCREEN ( -- )
  BLACK FILL-SCREEN BLACK TEXT-BG !  S" Callsigns" TITLE-BAR
  THE-CALL C@ IF ENTITY-ROWS AIM-ROWS QRZ-ROWS THEN
  CALL-NOTE C@ IF ORANGE COLOR 1 8 CALL-NOTE COUNT 52 MIN AT-TEXT THEN
  MAP? 0= QRZ? 0= AND THE-CALL C@ AND IF GRAY COLOR 1 10 S" Q asks QRZ.com (Pico 2 W) for more" AT-TEXT THEN
  MAP? IF CALL-MAP THEN
  S" C call, Q QRZ, M map, U use in MUF, D cty.dat, Esc" KEY-BAR ;

\ ---------------------------------------------------------------- keys

: ASK-CALL ( -- )
  S" Callsign:" ASK-LINE IF TRIM DUP IF LOOK-UP ELSE 2DROP THEN ELSE 2DROP THEN ;
: GET-CTY ( -- )   \ download the contest version of cty.dat, through cty.new
  S" Downloading cty.dat from country-files.com..." NOTE-BAR
  S" https://www.country-files.com/cty/cty.dat" S" apps/radio/cty.new" FETCH-FILE
  ?DUP IF WEB-ERROR$ NOTE! EXIT THEN
  S" apps/radio/cty.new" R/O OPEN-FILE IF DROP S" The download went wrong" NOTE! EXIT THEN
  DUP FILE-SIZE 2DROP SWAP CLOSE-FILE DROP  10000 < IF
    S" apps/radio/cty.new" DELETE-FILE DROP  S" What came was not cty.dat" NOTE! EXIT THEN
  S" apps/radio/cty.dat" DELETE-FILE DROP
  S" apps/radio/cty.new" S" apps/radio/cty.dat" RENAME-FILE DROP
  S" cty.dat downloaded" NOTE!  THE-CALL C@ IF THE-CALL COUNT LOOK-UP THEN ;
\ The MUF tool's file, apps/radio/muf.cfg, with a new TO line
CREATE MUF-LINES 512 ALLOT   0 VALUE #MUF   CREATE MUF-LN 130 ALLOT
: KEEP-LINE ( u -- )   \ a line of muf.cfg to keep
  DUP #MUF + 1+ 512 < 0= IF DROP EXIT THEN
  MUF-LN MUF-LINES #MUF + 2 PICK MOVE  #MUF + TO #MUF  10 MUF-LINES #MUF + C!  #MUF 1+ TO #MUF ;
: OLD-MUF ( -- )   \ the lines of muf.cfg other than its TO line
  0 TO #MUF
  S" apps/radio/muf.cfg" R/O OPEN-FILE IF DROP EXIT THEN {: f :}
  BEGIN MUF-LN 128 f READ-LINE 0= AND WHILE
    MUF-LN OVER S" TO " PREFIX? IF DROP ELSE KEEP-LINE THEN
  REPEAT DROP f CLOSE-FILE DROP ;
: USE-IN-MUF ( -- )
  THERE? 0= IF S" No place for this call" NOTE! EXIT THEN
  OLD-MUF
  S" apps/radio/muf.cfg" W/O CREATE-FILE IF DROP S" Could not write muf.cfg" NOTE! EXIT THEN {: f :}
  MUF-LINES #MUF f WRITE-FILE DROP
  $CLEAR S" TO " $+ THERE-LAT 4 F>$ $+ BL $C+ THERE-LON 4 F>$ $+ BL $C+ THE-CALL COUNT $+
  f $WRITE  f CLOSE-FILE DROP
  S" The MUF tool will show the path to this station" NOTE! ;
: CALL-HELP ( -- )
  S" Callsigns" TEXT-PAGE
  S" C (or Enter) looks up a callsign in AD1C's country" PAGE-LINE
  S" file, cty.dat: its DXCC entity, zones, local time" PAGE-LINE
  S" (standard time), the beam heading and distance from" PAGE-LINE
  S" your grid square (My station), and the path on the" PAGE-LINE
  S" map. DL/W1ABC is in Germany; W1ABC/4 in the 4 area." PAGE-LINE
  S" " PAGE-LINE
  S" cty.dat is not part of CalcForth. D downloads the" PAGE-LINE
  S" contest version from www.country-files.com on a" PAGE-LINE
  S" Pico 2 W; or copy cty.dat (either version) into" PAGE-LINE
  S" apps/radio on the SD card. Get a new one now and" PAGE-LINE
  S" then: new prefixes and DXpeditions come and go." PAGE-LINE
  S" " PAGE-LINE
  S" Q asks QRZ.com for the station's record, with your" PAGE-LINE
  S" login from My station. Most fields need a QRZ XML" PAGE-LINE
  S" subscription. The beam heading then uses the grid" PAGE-LINE
  S" square QRZ.com has." PAGE-LINE
  S" " PAGE-LINE
  S" U makes this station the MUF tool's destination." PAGE-LINE
  WAIT-PAGE ;
: CALLSIGN ( -- )
  APP-SCREEN  STATION-LOAD  MY-QTH DUP TO HOME? IF TO HOME-LON TO HOME-LAT THEN
  0 THE-CALL C!  0 CALL-NOTE C!  FALSE TO FOUND?  FALSE TO QRZ?  FALSE TO THERE?  TRUE TO MAP?
  CALL-SCREEN  ASK-CALL
  BEGIN
    CALL-SCREEN
    GETKEY CASE
      [CHAR] c OF ASK-CALL ENDOF  [CHAR] C OF ASK-CALL ENDOF  K-ENTER OF ASK-CALL ENDOF
      [CHAR] q OF ASK-QRZ ENDOF   [CHAR] Q OF ASK-QRZ ENDOF
      [CHAR] u OF USE-IN-MUF ENDOF  [CHAR] U OF USE-IN-MUF ENDOF
      [CHAR] d OF GET-CTY ENDOF   [CHAR] D OF GET-CTY ENDOF
      [CHAR] m OF MAP? 0= TO MAP? ENDOF   [CHAR] M OF MAP? 0= TO MAP? ENDOF
      K-F1 OF CALL-HELP ENDOF  [CHAR] ? OF CALL-HELP ENDOF
      K-ESC OF FREE-WORLD END-APP-SCREEN EXIT ENDOF
    ENDCASE
  AGAIN ;
