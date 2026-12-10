\ eme.fs -- Moonbounce (EME): where the Moon is for you and for a DX
\ station, the Doppler shift of your echoes and of the DX station's, the
\ path loss and how much worse it is than at perigee, the polarisation
\ offset between the two of you, and when you share the Moon in the next
\ 24 hours.
\ A CalcForth radio tool: RADIO, or  INCLUDE apps/radio/eme.fs  then  EME
\ Keys: D the DX station (a grid square or a callsign); B the band;
\ Left/Right an hour; N now; F1 help; Esc. You are at My station's grid.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/station.fs
REQUIRE apps/lib/cty.fs
DECIMAL

\ ---------------------------------------------------------------- the Moon
FVALUES MX MY MZ MVX MVY MVZ PX PY PZ T-JD
FVALUES HOME-LAT HOME-LON DX-LAT DX-LON PH PLT PDC
FVALUES AZ1 EL1 R1 RATE1 AZ2 EL2 R2 RATE2 Q1 Q2 DEC LIT
0 VALUE HOME?   0 VALUE DX?   4 VALUE BAND#   0 VALUE HOURS
CREATE DX-NAME 34 ALLOT   0 DX-NAME C!

: MOON-STATE ( F: jd -- )   \ the Moon's position (km) and velocity (km/s) at jd
  FDUP TO T-JD
  FDUP 60E0 86400E0 F/ F+ MOON-ECI TO PZ TO PY TO PX
  FDUP 60E0 86400E0 F/ F- MOON-ECI
  FNEGATE PZ F+ 120E0 F/ TO MVZ  FNEGATE PY F+ 120E0 F/ TO MVY  FNEGATE PX F+ 120E0 F/ TO MVX
  MOON-ECI TO MZ TO MY TO MX
  MZ MX FSQUARE MY FSQUARE F+ MZ FSQUARE F+ FSQRT F/ FASIN RAD>DEG TO DEC ;
: LOOK-MOON ( F: lat lon -- )   \ LOOK-AZ, LOOK-EL, LOOK-RANGE, LOOK-RATE from a place
  0E0 QTH!  MX MY MZ MVX MVY MVZ T-JD LOOK ;
: PARALLACTIC ( F: lat lon -- deg )   \ the angle of the Moon's sky from a place
  DEG2RAD F* T-JD GMST F+  MY MX FATAN2 F- TO PH  DEG2RAD F* TO PLT  DEC DEG2RAD F* TO PDC
  PH FSIN  PLT FTAN PDC FCOS F* PDC FSIN PH FCOS F* F-  FATAN2 RAD>DEG ;
: MOON-LIT ( -- )   \ how much of the Moon is lit, from its angle to the Sun
  T-JD SUN-ECI  MZ F* FROT MX F* FROT MY F* F+ F+                      ( F: s.m )
  T-JD SUN-ECI FSQUARE FROT FSQUARE FROT FSQUARE F+ F+ FSQRT
  MX FSQUARE MY FSQUARE F+ MZ FSQUARE F+ FSQRT F* F/  1E0 FSWAP F- F2/ TO LIT ;
: EME-AT ( F: jd -- )   \ work it all out for a moment
  MOON-STATE  MOON-LIT
  HOME-LAT HOME-LON LOOK-MOON  LOOK-AZ TO AZ1 LOOK-EL TO EL1 LOOK-RANGE TO R1 LOOK-RATE TO RATE1
  HOME-LAT HOME-LON PARALLACTIC TO Q1
  DX? IF DX-LAT DX-LON LOOK-MOON  LOOK-AZ TO AZ2 LOOK-EL TO EL2 LOOK-RANGE TO R2 LOOK-RATE TO RATE2
    DX-LAT DX-LON PARALLACTIC TO Q2 THEN
  HOME-LAT HOME-LON 0E0 QTH! ;

\ ---------------------------------------------------------------- the bands and the sums
: BAND-MHZ ( i -- mhz )
  CASE 0 OF 50 ENDOF 1 OF 144 ENDOF 2 OF 222 ENDOF 3 OF 432 ENDOF 4 OF 1296 ENDOF
       5 OF 2304 ENDOF 6 OF 3400 ENDOF 7 OF 5760 ENDOF 8 OF 10368 ENDOF 9 OF 24048 ENDOF
       >R 144 R> ENDCASE ;
10 CONSTANT #EME-BANDS
: FREQ ( F: -- hz )  BAND# BAND-MHZ S>F 1E6 F* ;
299792.458E0 FCONSTANT C-KM
: DOPPLER ( F: rate1 rate2 -- hz )  F+ FNEGATE C-KM F/ FREQ F* ;
\ Path loss: (4 pi)^3 r1^2 r2^2 / (lambda^2 sigma), sigma = 6.5% of the
\ Moon's disc (radius 1737.4 km): the radar equation
: PATH-LOSS ( F: r1 r2 -- db )   \ km
  1E3 F* FSQUARE FSWAP 1E3 F* FSQUARE F*  4E0 PI F* FDUP FDUP F* F* F*
  C-KM 1E3 F* FREQ F/ FSQUARE  0.065E0 PI F* 1737.4E3 FSQUARE F* F*  F/ FLOG 10E0 F* ;
356400E0 FCONSTANT PERIGEE

\ ---------------------------------------------------------------- the screen

: TIME-JD ( F: -- jd )  NOW HOURS S>F 24E0 F/ F+ ;
: $DEG ( F: deg -- )  0 F>$ $+ ;
: $SIGNED ( F: r -- )  FDUP F0< 0= IF [CHAR] + $C+ THEN 0 F>$ $+ ;
: LINE ( row c-addr u -- )  LIGHT-GRAY COLOR ROT 1 SWAP 2SWAP AT-TEXT ;
: VALUE-AT ( col row -- )  WHITE COLOR $@ AT-TEXT ;
: WINDOWS ( -- )   \ the next 24 hours from the time shown: Moon up for you, the DX, both
  LIGHT-GRAY COLOR 1 15 S" You" AT-TEXT 1 17 S" DX" AT-TEXT 1 19 S" Both" AT-TEXT
  144 0 DO
    TIME-JD I S>F 144E0 F/ F+ EME-AT
    EL1 F0> IF CYAN COLOR 36 I 2* + 180 2 10 FILL-RECT THEN
    DX? IF EL2 F0> IF ORANGE COLOR 36 I 2* + 204 2 10 FILL-RECT THEN
      EL1 F0> EL2 F0> AND IF GREEN COLOR 36 I 2* + 228 2 10 FILL-RECT THEN THEN
  LOOP
  GRAY COLOR  9 0 DO 36 I 36 * + 176 1 66 FILL-RECT LOOP
  TIME-JD JD>UTC 2DROP DROP NIP NIP {: h0 :}
  LIGHT-GRAY COLOR  4 0 DO 36 I 72 * + 6 - 244 <$ h0 I 6 * + 24 MOD 2 N>$0 $+ S" h" $+ $> XY-TEXT LOOP
  TIME-JD EME-AT ;
: EME-SCREEN ( -- )
  BLACK FILL-SCREEN BLACK TEXT-BG !  S" Moonbounce" TITLE-BAR
  TIME-JD EME-AT
  $CLEAR BAND# BAND-MHZ N>$ $+ S"  MHz   " $+ TIME-JD JD>$ $+ S"  UTC" $+  1 1 VALUE-AT
  HOME? 0= IF ORANGE COLOR 1 3 S" Set your grid square in My station first" AT-TEXT
    S" B band, Left/Right hour, N now, Esc" KEY-BAR EXIT THEN
  GRAY COLOR 16 3 S" You" AT-TEXT  33 3 DX? IF DX-NAME COUNT ELSE S" (D: a DX station)" THEN AT-TEXT
  4 S" Moon az/el" LINE
  $CLEAR AZ1 $DEG [CHAR] / $C+ EL1 $DEG 16 4 VALUE-AT
  DX? IF $CLEAR AZ2 $DEG [CHAR] / $C+ EL2 $DEG 33 4 VALUE-AT THEN
  5 S" Distance" LINE  $CLEAR R1 $DEG S"  km" $+ 16 5 VALUE-AT
  DX? IF $CLEAR R2 $DEG S"  km" $+ 33 5 VALUE-AT THEN
  6 S" Doppler" LINE  $CLEAR RATE1 RATE1 DOPPLER $SIGNED S"  Hz echo" $+ 16 6 VALUE-AT
  DX? IF $CLEAR RATE1 RATE2 DOPPLER $SIGNED S"  Hz DX" $+ 33 6 VALUE-AT THEN
  7 S" Path loss" LINE
  $CLEAR R1 R1 PATH-LOSS 1 F>$ $+ S"  dB, " $+ R1 PERIGEE F/ FLOG 40E0 F* 1 F>$ $+ S"  over perigee" $+
  16 7 VALUE-AT
  DX? IF $CLEAR S" DX path " $+ R1 R2 PATH-LOSS 1 F>$ $+ S"  dB" $+ 16 8 VALUE-AT
    9 S" Polarisation" LINE
    $CLEAR Q1 Q2 F- 90E0 F+ 180E0 FMOD FDUP F0< IF 180E0 F+ THEN 90E0 F- $SIGNED
    S"  deg spatial offset" $+ 16 9 VALUE-AT THEN
  10 S" Moon" LINE
  $CLEAR S" declination " $+ DEC $SIGNED S"  deg, " $+ LIT 100E0 F* 0 F>$ $+ S" % lit" $+ 16 10 VALUE-AT
  12 S" When the Moon is up (green: both)" LINE
  WINDOWS
  S" D DX, B band, Left/Right hour, N now, F1, Esc" KEY-BAR ;

\ ---------------------------------------------------------------- keys

: SAVE-EME ( -- )
  S" apps/radio/eme.cfg" W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  $CLEAR S" BAND " $+ BAND# N>$ $+ f $WRITE
  DX? IF $CLEAR S" DX " $+ DX-LAT 4 F>$ $+ BL $C+ DX-LON 4 F>$ $+ BL $C+ DX-NAME COUNT $+ f $WRITE THEN
  f CLOSE-FILE DROP ;
CREATE EME-LN 82 ALLOT
: EME-LINE ( c-addr u -- )
  NEXT-TOKEN 2DUP S" BAND" COMPARE 0= IF 2DROP NEXT-TOKEN 0 0 2SWAP >NUMBER 2DROP D>S
    0 MAX #EME-BANDS 1- MIN TO BAND# 2DROP EXIT THEN
  S" DX" COMPARE 0= IF NEXT-TOKEN >FLOAT IF NEXT-TOKEN >FLOAT IF TO DX-LON TO DX-LAT
    TRIM 32 MIN DX-NAME 34 PLACE-MAX TRUE TO DX? EXIT THEN FDROP THEN THEN 2DROP ;
: LOAD-EME ( -- )
  S" apps/radio/eme.cfg" R/O OPEN-FILE IF DROP EXIT THEN {: f :}
  BEGIN EME-LN 80 f READ-LINE 0= AND WHILE EME-LN SWAP EME-LINE REPEAT DROP f CLOSE-FILE DROP ;
: ASK-DX ( -- )
  S" The DX station: a grid square, or a callsign" ASK-LINE 0= IF 2DROP EXIT THEN TRIM
  DUP 0= IF 2DROP EXIT THEN
  2DUP GRID>LATLON IF TO DX-LON TO DX-LAT 32 MIN DX-NAME 34 PLACE-MAX TRUE TO DX? SAVE-EME EXIT THEN
  2DUP CTY-FIND IF CTY-LAT TO DX-LAT CTY-LON TO DX-LON 32 MIN DX-NAME 34 PLACE-MAX TRUE TO DX?
    SAVE-EME EXIT THEN
  2DROP S" Not a grid square, and not a call in cty.dat -- any key" NOTE-BAR GETKEY DROP ;
: EME-HELP ( -- )
  S" Moonbounce" TEXT-PAGE
  S" The Moon's azimuth and elevation, for you (from the" PAGE-LINE
  S" grid square in My station) and for a DX station (D:" PAGE-LINE
  S" a grid square, or a call: then the country's centre)." PAGE-LINE
  S" " PAGE-LINE
  S" Doppler: the shift of your own echoes, and of the DX" PAGE-LINE
  S" station's signal as you hear it, on the band (B)." PAGE-LINE
  S" Path loss: the radar equation, with the Moon taken" PAGE-LINE
  S" to reflect 6.5% of what hits it; and how much it is" PAGE-LINE
  S" over the loss at perigee (40 log of the distances)." PAGE-LINE
  S" Polarisation: the spatial offset between two linear" PAGE-LINE
  S" antennas, from the Moon's parallactic angles (it" PAGE-LINE
  S" leaves out Faraday rotation)." PAGE-LINE
  S" " PAGE-LINE
  S" The bars show when the Moon is up over the next 24" PAGE-LINE
  S" hours. The Moon is good to about 0.3 degrees here." PAGE-LINE
  WAIT-PAGE ;
: EME ( -- )
  APP-SCREEN  STATION-LOAD  FALSE TO DX?  4 TO BAND#  0 TO HOURS
  MY-QTH DUP TO HOME? IF TO HOME-LON TO HOME-LAT THEN
  LOAD-EME
  BEGIN
    EME-SCREEN
    GETKEY CASE
      [CHAR] d OF ASK-DX ENDOF  [CHAR] D OF ASK-DX ENDOF
      [CHAR] b OF BAND# 1+ #EME-BANDS MOD TO BAND# SAVE-EME ENDOF
      [CHAR] B OF BAND# 1+ #EME-BANDS MOD TO BAND# SAVE-EME ENDOF
      K-RIGHT OF HOURS 1+ TO HOURS ENDOF  K-LEFT OF HOURS 1- TO HOURS ENDOF
      [CHAR] n OF 0 TO HOURS ENDOF  [CHAR] N OF 0 TO HOURS ENDOF
      K-F1 OF EME-HELP ENDOF
      K-ESC OF END-APP-SCREEN EXIT ENDOF
    ENDCASE
  AGAIN ;
