\ station.fs -- your station, for the radio programs to share: the
\ callsign, the grid square, the QRZ.com login, the DX cluster and the
\ APRS-IS login, kept in apps/radio/station.cfg.
\ CalcForth apps library.   REQUIRE apps/lib/station.fs
\
\   STATION-LOAD  MY-CALL TYPE  MY-QTH IF F. F. THEN
\
\ The file has a line for each setting: its name, a space and its value.
\   CALL N8HM
\   GRID FM18lv
\   QRZ-USER N8HM
\   QRZ-PASS secret            (kept as plain text on the SD card)
\   CLUSTER ve7cc.net 23
\   APRS-PASS -1               (-1 only listens)
\   APRS-RANGE 100             (km)
\ Settings not in the file have the values above, except the callsign,
\ the grid square and the QRZ.com login, which are blank.

REQUIRE apps/lib/util.fs
REQUIRE apps/lib/maidenhead.fs
DECIMAL

7 CONSTANT #SETTINGS   64 CONSTANT /SETTING
CREATE SETTINGS #SETTINGS /SETTING * ALLOT
: SETTING ( i -- c-addr )  /SETTING * SETTINGS + ;   \ a counted string
: SETTING$ ( i -- c-addr u )  SETTING COUNT ;
: SETTING! ( c-addr u i -- )  >R TRIM R> SETTING /SETTING PLACE-MAX ;
: SETTING-NAME ( i -- c-addr u )
  CASE 0 OF S" CALL" ENDOF 1 OF S" GRID" ENDOF 2 OF S" QRZ-USER" ENDOF
       3 OF S" QRZ-PASS" ENDOF 4 OF S" CLUSTER" ENDOF 5 OF S" APRS-PASS" ENDOF
       6 OF S" APRS-RANGE" ENDOF >R S" ?" R> ENDCASE ;

: MY-CALL ( -- c-addr u )  0 SETTING$ ;
: MY-GRID ( -- c-addr u )  1 SETTING$ ;
: QRZ-USER ( -- c-addr u )  2 SETTING$ ;
: QRZ-PASS ( -- c-addr u )  3 SETTING$ ;
: APRS-PASS ( -- c-addr u )  5 SETTING$ ;
: BL-AT ( c-addr u -- n | -1 )   \ where the first space is
  0 ?DO DUP I + C@ BL = IF DROP I UNLOOP EXIT THEN LOOP DROP -1 ;
: FIRST-WORD ( c-addr u -- c-addr u' )   \ up to the first space
  2DUP BL-AT DUP 0< IF DROP ELSE NIP THEN ;
: WORD-NUMBER ( c-addr u default -- n )   \ a whole number, or the default
  >R TRIM FIRST-WORD 0 0 2SWAP >NUMBER NIP NIP IF DROP R> ELSE R> DROP THEN ;
: CLUSTER-HOST ( -- c-addr u )  4 SETTING$ TRIM FIRST-WORD ;
: CLUSTER-PORT ( -- n )
  4 SETTING$ TRIM 2DUP BL-AT DUP 0< IF DROP 2DROP 23 EXIT THEN /STRING 23 WORD-NUMBER ;
: APRS-RANGE ( -- km )  6 SETTING$ 100 WORD-NUMBER 1 MAX ;

: STATION-DEFAULTS ( -- )
  #SETTINGS 0 DO 0 I SETTING C! LOOP
  S" ve7cc.net 23" 4 SETTING!  S" -1" 5 SETTING!  S" 100" 6 SETTING! ;
: STATION-FILE ( -- c-addr u )  S" apps/radio/station.cfg" ;
CREATE STATION-LINE 130 ALLOT
: STATION-SETTING ( c-addr u -- )   \ a line of the file
  TRIM 2DUP BL-AT DUP 0< IF DROP 2DROP EXIT THEN   ( c-addr u n )
  >R 2DUP R@ /STRING 2SWAP DROP R>                          ( value u name u )
  #SETTINGS 0 DO 2DUP I SETTING-NAME COMPARE 0= IF 2DROP I SETTING! UNLOOP EXIT THEN LOOP
  2DROP 2DROP ;
: STATION-LOAD ( -- )   \ the settings from the file, or the defaults
  STATION-DEFAULTS
  STATION-FILE R/O OPEN-FILE IF DROP EXIT THEN {: f :}
  BEGIN STATION-LINE 128 f READ-LINE 0= AND WHILE STATION-LINE SWAP STATION-SETTING REPEAT
  DROP f CLOSE-FILE DROP ;
: STATION-SAVE ( -- ior )
  STATION-FILE W/O CREATE-FILE ?DUP IF NIP EXIT THEN {: f :}
  #SETTINGS 0 DO I SETTING C@ IF
    $CLEAR I SETTING-NAME $+ BL $C+ I SETTING$ $+ $@ f WRITE-LINE DROP THEN LOOP
  f CLOSE-FILE ;

\ Where the station is: the grid square, or else SatTrack's location
: MY-QTH ( -- flag ) ( F: -- lat lon | )
  MY-GRID DUP IF GRID>LATLON IF TRUE EXIT THEN ELSE 2DROP THEN
  SATTRACK-QTH ;
: CALL-SET? ( -- flag )  MY-CALL NIP 0<> ;

STATION-DEFAULTS
