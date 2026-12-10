\ setup.fs -- My station: the callsign, grid square and logins the radio
\ programs share, kept in apps/radio/station.cfg (see apps/lib/station.fs).
\ A CalcForth radio tool: RADIO, or  INCLUDE apps/radio/setup.fs  then  SETUP
\ Up and Down choose a setting, Enter changes it, Esc saves and leaves.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/station.fs
REQUIRE apps/lib/cty.fs
DECIMAL

: SETTING-TITLE ( i -- c-addr u )
  CASE 0 OF S" Callsign" ENDOF 1 OF S" Grid square" ENDOF 2 OF S" QRZ.com user" ENDOF
       3 OF S" QRZ.com password" ENDOF 4 OF S" DX cluster" ENDOF 5 OF S" APRS-IS passcode" ENDOF
       6 OF S" APRS range, km" ENDOF >R S" ?" R> ENDCASE ;
: SETTING-HELP ( i -- c-addr u )
  CASE 0 OF S" Your callsign, as the cluster and APRS know you" ENDOF
       1 OF S" Where you are: 4 or 6 characters, such as FM18lv" ENDOF
       2 OF S" For callsign lookups (Pico 2 W)" ENDOF
       3 OF S" Kept as plain text on the SD card" ENDOF
       4 OF S" A cluster's host and port, such as ve7cc.net 23" ENDOF
       5 OF S" -1 only listens; your passcode lets you send" ENDOF
       6 OF S" How far around you APRS stations are shown" ENDOF
       >R S" " R> ENDCASE ;
: SHOWN$ ( i -- c-addr u )   \ a setting as it is shown: the password hidden
  DUP 3 = IF SETTING C@ IF S" (set)" ELSE S" " THEN EXIT THEN  SETTING$ ;
: SETTING-ROW ( ix row -- )
  {: ix row :}
  2 row ix SETTING-TITLE 18 AT-FIELD  20 row ix SHOWN$ 33 AT-FIELD ;
: SETUP-INFO ( -- )
  12 22 CLEAR-ROWS  BLACK TEXT-BG !  LIGHT-GRAY COLOR
  1 13 S" Where you are:" AT-TEXT
  MY-QTH IF $CLEAR FSWAP 3 F>$ $+ S" , " $+ 3 F>$ $+
    MY-GRID NIP 0= IF S"  (SatTrack's)" $+ THEN  16 13 37 $AT-FIELD
  ELSE 16 13 S" not set" AT-TEXT THEN
  1 15 S" Country file:" AT-TEXT
  CTY? IF 16 15 S" apps/radio/cty.dat" AT-TEXT
  ELSE 16 15 S" none -- see Callsigns, or copy cty.dat" AT-TEXT THEN
  1 17 S" Saved in apps/radio/station.cfg when you leave." AT-TEXT ;
: SETUP-SCREEN ( -- )
  BLACK FILL-SCREEN  S" My station" TITLE-BAR
  SETUP-INFO  S" Up/Down choose, Enter change, Esc save and leave" KEY-BAR ;
: CHANGE ( i -- )
  DUP SETTING-HELP NOTE-BAR
  DUP SETTING-TITLE  2 PICK 3 = IF S" " ELSE 2 PICK SETTING$ THEN  62 ASK-EDIT
  IF 2 PICK 3 = OVER 0= AND IF 2DROP DROP ELSE ROT SETTING! THEN   \ a blank password: no change
  ELSE 2DROP DROP THEN ;
: SETUP ( -- )
  APP-SCREEN STATION-LOAD  2 TO LIST-ROW  8 TO LIST-ROWS  1 TO LIST-H  0 TO LIST-TOP
  0 {: cur :}
  BEGIN
    SETUP-SCREEN
    #SETTINGS cur ['] SETTING-ROW LIST-PICK  SWAP TO cur
    CASE
      K-ENTER OF cur CHANGE ENDOF
      K-ESC OF STATION-SAVE IF S" Could not save station.cfg -- any key" NOTE-BAR GETKEY DROP THEN
        1 TO LIST-ROW 23 TO LIST-ROWS  END-APP-SCREEN EXIT ENDOF
    ENDCASE
  AGAIN ;
