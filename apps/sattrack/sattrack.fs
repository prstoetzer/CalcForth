\ sattrack.fs -- SatTrack, an amateur-satellite tracker for the PicoCalc
\ A CalcForth app. From /forth, the folder that holds apps:
\   INCLUDE apps/sattrack/sattrack.fs      then      SATTRACK
\ The guide is apps/sattrack/README.md; apps/lib/README.md describes the
\ library words it is built from.

REQUIRE apps/lib/track.fs
REQUIRE apps/lib/maidenhead.fs
REQUIRE apps/lib/worldmap.fs
UNUSED 120000 > [IF] REQUIRE apps/lib/rig.fs [THEN]   \ tuning a radio: not on a Pico, for want of room
DECIMAL

WORDLIST CONSTANT SATTRACK-WORDS        \ everything but SATTRACK lives here
GET-ORDER SATTRACK-WORDS SWAP 1+ SET-ORDER
GET-CURRENT SATTRACK-WORDS SET-CURRENT

\ ================================================================ files

CREATE PATH 64 ALLOT
: APP-FILE ( c-addr u -- c-addr' u' )   \ a file in the app's folder
  S" apps/sattrack/" PATH PLACE  PATH +PLACE  PATH COUNT ;
: GP-FILE ( -- c-addr u )    S" amsat-gp.json" APP-FILE ;
: TLE-FILE ( -- c-addr u )   S" tle.txt" APP-FILE ;
: CFG-FILE ( -- c-addr u )   S" sattrack.cfg" APP-FILE ;
: FREQ-FILE ( -- c-addr u )  S" freqs.fs" APP-FILE ;
: ?INCLUDE ( c-addr u -- ior )   \ load a file if it is there; an error stops only that file
  2DUP FILE-EXISTS? 0= IF 2DROP 0 EXIT THEN  ['] INCLUDED CATCH DUP IF NIP NIP THEN ;

\ ================================================================ settings

0 VALUE UTC?          \ times in UTC, not local time
0 VALUE QTH?          \ has the location been set?
0 VALUE ALL?          \ every satellite, even when there are favourites
0 VALUE SEL           \ the satellite chosen: its place in the table
-1 VALUE SEL-NORAD    \ ... and its catalogue number, from the settings file
: SELECTED ( norad -- )  TO SEL-NORAD ;
: LOCATION ( F: lat lon metres -- )  QTH!  TRUE TO QTH? ;

64 CONSTANT MAXFAV
CREATE FAVS MAXFAV CELLS ALLOT   0 VALUE #FAVS
: FAV? ( norad -- flag )
  #FAVS 0 ?DO DUP FAVS I CELLS + @ = IF DROP TRUE UNLOOP EXIT THEN LOOP DROP FALSE ;
: FAV+ ( norad -- )
  DUP FAV? #FAVS MAXFAV = OR IF DROP EXIT THEN  FAVS #FAVS CELLS + !  #FAVS 1+ TO #FAVS ;
: FAV- ( norad -- )
  #FAVS 0 ?DO DUP FAVS I CELLS + @ = IF
    FAVS I 1+ CELLS +  FAVS I CELLS +  #FAVS I - 1- CELLS MOVE
    #FAVS 1- TO #FAVS  DROP UNLOOP EXIT
  THEN LOOP DROP ;

\ Frequencies to show with Doppler correction, from freqs.fs:
\   FREQ: 25544 437.800 145.990 FM voice
\ the catalogue number, downlink and uplink in MHz (0 for none), a label
BEGIN-STRUCTURE /FREQ
  FIELD: FQ>NORAD  FFIELD: FQ>DOWN  FFIELD: FQ>UP  20 +FIELD FQ>NAME
END-STRUCTURE
48 CONSTANT MAXFREQ
CREATE FREQS MAXFREQ /FREQ * ALLOT   0 VALUE #FREQS
: FREQ# ( n -- addr )  /FREQ * FREQS + ;
: MHZ ( c-addr u -- ) ( F: -- hz )  >FLOAT 0= IF 0E0 THEN 1E6 F* ;
: FREQ: ( "norad down up label" -- )
  #FREQS MAXFREQ = IF 0 PARSE 2DROP EXIT THEN
  #FREQS FREQ# >R
  0 0 PARSE-NAME >NUMBER 2DROP D>S R@ FQ>NORAD !
  PARSE-NAME MHZ R@ FQ>DOWN F!   PARSE-NAME MHZ R@ FQ>UP F!
  0 PARSE TRIM R> FQ>NAME 20 PLACE-MAX
  #FREQS 1+ TO #FREQS ;

\ ================================================================ the screen
\ Font 1: 53 columns of 6 pixels and 25 rows of 12, row 0 the title;
\ the bottom line (y 300) holds the keys or a message.

VARIABLE BG   BLACK BG !            \ the background of text
: XY ( col row -- x y )  12 * SWAP 6 * SWAP ;
: AT-TEXT ( col row c-addr u -- )  2SWAP XY 2SWAP BG @ GTEXT-BG ;
CREATE FBUF 54 ALLOT
: FIELD ( col row c-addr u width -- )   \ text padded or cut to a width
  >R  FBUF R@ BLANK  R@ MIN FBUF SWAP MOVE  FBUF R> AT-TEXT ;
: $FIELD ( col row width -- )  >R $@ R> FIELD ;      \ the string being built
: CLEAR-ROWS ( first last -- )
  BLACK COLOR  OVER - 1+ 12 * >R  0 SWAP 12 * 320 R> FILL-RECT ;
: HILITE ( flag -- )   \ the colours of a row in a list
  IF CYAN BG ! BLACK ELSE BLACK BG ! WHITE THEN COLOR ;

: $F ( places -- ) ( F: r -- )  F>$ $+ ;
: $N ( n -- )  N>$ $+ ;
176 CONSTANT DEGREE                  \ the degree sign, in font 1
: $DEG ( places -- ) ( F: deg -- )  $F DEGREE $C+ ;
: $NS ( places -- ) ( F: lat -- )  FDUP FABS $F F0< IF [CHAR] S ELSE [CHAR] N THEN $C+ ;
: $EW ( places -- ) ( F: lon -- )  FDUP FABS $F F0< IF [CHAR] W ELSE [CHAR] E THEN $C+ ;
: $LATLON ( F: lat lon -- )  FSWAP 2 $NS BL $C+ 2 $EW ;

\ Times, in UTC or local time
: >SHOWN ( F: jd -- jd' )  UTC? 0= IF LOCAL-OFFSET F+ THEN ;
: $HMS ( F: jd -- )  >SHOWN JD>HMS$ $+ ;
: $HM ( F: jd -- )   >SHOWN JD>HM$ $+ ;
: $MD ( F: jd -- )   >SHOWN JD>MD$ $+ ;
: $DATE ( F: jd -- )  >SHOWN JD>$ DROP 10 $+ ;
: ZONE$ ( -- c-addr u )  UTC? TIMEZONE@ 0= OR IF S" UTC" ELSE S" local" THEN ;
: MINUTES ( F: m -- days )  1440E0 F/ ;

: HEADER ( c-addr u -- )   \ the title line; the clock goes on its right
  NAVY COLOR 0 0 320 12 FILL-RECT  NAVY BG !  WHITE COLOR
  0 0 2SWAP 29 MIN AT-TEXT  BLACK BG ! ;
: CLOCK ( -- )   \ the time shown, and how far it is from now
  NAVY BG !
  CLOCK-SET? IF TIME-OFFSET F0= IF WHITE ELSE YELLOW THEN ELSE RED THEN COLOR
  $CLEAR TIME-OFFSET F0= 0= IF
    TIME-OFFSET 1440E0 F* FROUND>S DUP 0> IF [CHAR] + $C+ THEN $N S" m " $+
  THEN
  NOW $HMS BL $C+ ZONE$ $+
  $@ 53 OVER - 0 2SWAP AT-TEXT  BLACK BG ! ;
: BAR ( c-addr u color -- )   \ the bottom line
  >R DARK-GRAY COLOR 0 300 320 20 FILL-RECT  R> COLOR
  0 304 2SWAP 53 MIN DARK-GRAY GTEXT-BG ;
: FOOTER ( c-addr u -- )   LIGHT-GRAY BAR ;
: MESSAGE ( c-addr u -- )  YELLOW BAR ;
CREATE NOTE$ 54 ALLOT   0 NOTE$ C!
: NOTE ( c-addr u -- )  2DUP MESSAGE NOTE$ 54 PLACE-MAX ;   \ a message that outlasts a redraw

\ ================================================================ satellites

: PICK-SAT ( n -- )  DUP TO SEL USE-SAT ;
: RESELECT ( -- )  SEL USE-SAT ;          \ after working on other satellites
: SAT-OK? ( n -- flag )   \ favourites only, when there are favourites
  #FAVS 0= ALL? OR IF DROP TRUE ELSE SAT-REC SAT>NORAD @ FAV? THEN ;
: STALE? ( n -- flag )   \ elements over 30 days from now: likely decayed or lost
  SAT-REC SAT>EPOCH F@ NOW F- FABS 30E0 F> ;
: LISTED? ( n -- flag )  DUP SAT-OK? SWAP STALE? 0= AND ;   \ in lists of many

0 VALUE SOURCE#     \ where the data came from: 1 the GP file, 2 the TLE file
: LOAD-DATA ( -- n )   \ AMSAT's GP data, or else TLEs
  GP-FILE GP-LOAD IF 1 ELSE TLE-FILE GP-LOAD IF 2 ELSE 0 THEN THEN TO SOURCE#  #SATS ;

: FIRST-SAT ( -- )   \ the satellite last used, else a favourite, the ISS, the first
  #SATS 0= IF EXIT THEN
  SEL-NORAD NORAD>SAT
  DUP 0< IF DROP #FAVS IF FAVS @ NORAD>SAT ELSE -1 THEN THEN
  DUP 0< IF DROP 25544 NORAD>SAT THEN
  0 MAX PICK-SAT ;

\ ================================================================ polar plots

100 VALUE PCX   190 VALUE PCY   86 VALUE PR      \ centre and radius, pixels
: SMALL-POLAR ( -- )  100 TO PCX  190 TO PCY  86 TO PR ;
: BIG-POLAR ( -- )    160 TO PCX  160 TO PCY  124 TO PR ;
: AZEL>XY ( F: az el -- ) ( -- x y )   \ a direction to a point of the plot
  90E0 FSWAP F- 0E0 FMAX 90E0 F/ PR S>F F*          ( F: az r )
  FSWAP DEG2RAD F* FSINCOS                           ( F: r sin cos )
  2 FPICK F* FROUND>S PCY SWAP - >R  F* FROUND>S PCX + R> ;
: POLAR-GRID ( -- )   \ horizon, 30 and 60 degrees, and the compass points
  DARK-GRAY COLOR
  PCX PCY PR CIRCLE  PCX PCY PR 2* 3 / CIRCLE  PCX PCY PR 3 / CIRCLE
  PCX PR - PCY PCX PR + PCY LINE  PCX PCY PR - PCX PCY PR + LINE
  GRAY COLOR
  PCX 2 - PCY PR - 13 - S" N" GTEXT   PCX PR + 3 + PCY 6 - S" E" GTEXT
  PCX 2 - PCY PR + 2 + S" S" GTEXT    PCX PR - 9 - PCY 6 - S" W" GTEXT ;
: POLAR ( -- )   \ clear the plot and draw the grid
  BLACK COLOR PCX PR - 10 -  PCY PR - 14 -  PR 2* 20 +  PR 2* 29 + FILL-RECT
  POLAR-GRID ;

49 CONSTANT #PTS
CREATE PTS #PTS 2* CELLS ALLOT   0 VALUE PTS?
: PASS-POINTS ( F: aos los -- )   \ sample a pass for the plot (uses SAT-AT)
  FOVER F- #PTS 1- S>F F/                            ( F: aos step )
  #PTS 0 DO
    FOVER FOVER I S>F F* F+ SAT-AT  SAT-AZ SAT-EL AZEL>XY  PTS I 2* CELLS + 2!
  LOOP FDROP FDROP  TRUE TO PTS? ;
: DRAW-PTS ( -- )   \ the pass sampled, with a dot at its start
  PTS? 0= IF EXIT THEN
  #PTS 1 DO  PTS I 1- 2* CELLS + 2@  PTS I 2* CELLS + 2@  LINE  LOOP
  PTS 2@ 2 FILL-CIRCLE ;

\ ================================================================ this pass

FVALUES TP-AOS TP-LOS TP-TCA TP-MAX TP-AOSAZ TP-LOSAZ TP-WHEN
0 VALUE TP-VIS  0 VALUE TP-OK  0 VALUE TP-NONE  0 VALUE NEW-PLOT
: NEW-PASS ( -- )   \ the pass in progress, or the next one
  TRUE TO TP-OK  TRUE TO NEW-PLOT  FALSE TO PTS?  TRUE TO TP-NONE  NOW TO TP-WHEN
  MIN-EL  NOW SAT-AT  SAT-EL HORIZON F< 0= IF -90E0 TO MIN-EL THEN   \ one in progress counts
  NOW NEXT-PASS  TO MIN-EL  0= IF EXIT THEN
  FALSE TO TP-NONE
  PASS-AOS TO TP-AOS  PASS-LOS TO TP-LOS  PASS-TCA TO TP-TCA  PASS-MAXEL TO TP-MAX
  PASS-AOS-AZ TO TP-AOSAZ  PASS-LOS-AZ TO TP-LOSAZ  PASS-VISIBLE TO TP-VIS
  TP-AOS TP-LOS PASS-POINTS ;
: ?PASS ( -- )   \ a new one when the last is over, or hourly when there was none
  TP-OK 0= IF NEW-PASS EXIT THEN
  TP-NONE IF NOW TP-WHEN F- 60E0 MINUTES F> ELSE NOW TP-LOS F> THEN IF NEW-PASS THEN ;
: FORGET-PASS ( -- )  FALSE TO TP-OK ;   \ find it again

: $NO-PASS ( -- )   \ why there is no pass to show
  GEOSTATIONARY? IF
    NOW SAT-AT S" Geostationary: " $+
    SAT-EL F0< IF S" never in view here" ELSE S" always in view" THEN $+ EXIT
  THEN
  CAN-RISE? 0= IF S" Never comes above the horizon here" $+ EXIT THEN
  S" No pass" $+  MIN-EL F0> IF S"  over " $+ MIN-EL 0 $DEG THEN
  S"  in the next " $+ PASS-DAYS 0 $F S"  days" $+ ;

\ ================================================================ 1: tracking

: TITLE ( -- )   \ name, catalogue number, and a star for a favourite
  $CLEAR SAT-NAME $+ S"   #" $+ SAT-NORAD $N  SAT-NORAD FAV? IF S"  *" $+ THEN $@ HEADER ;

: TRACK-STATIC ( -- )
  SMALL-POLAR TITLE
  S" 1Trk 2Pass 3Next 4Sky 5Map S:sat G:set ?:help" FOOTER
  TP-OK TP-NONE 0= AND IF TP-AOS TP-LOS PASS-POINTS THEN
  POLAR  TRUE TO NEW-PLOT ;

: .WHERE ( -- )   \ rows 1-3: where it is
  WHITE COLOR
  $CLEAR S" Az " $+ SAT-AZ 1 $DEG BL $C+ SAT-AZ COMPASS $+  0 1 17 $FIELD
  SAT-EL F0< IF GRAY ELSE GREEN THEN COLOR
  $CLEAR S" El " $+ SAT-EL 1 $DEG  17 1 13 $FIELD
  WHITE COLOR
  $CLEAR S" Range " $+ SAT-RANGE 0 $F S"  km" $+  30 1 23 $FIELD
  $CLEAR S" Rate " $+ SAT-RATE 3 $F S"  km/s" $+  0 2 17 $FIELD
  SAT-GEO
  $CLEAR S" Height " $+ SAT-HEIGHT 0 $F S"  km" $+  17 2 16 $FIELD
  $CLEAR S" Orbit " $+ ORBIT# $N  33 2 20 $FIELD
  $CLEAR SAT-LAT SAT-LON $LATLON S"   " $+ SAT-LAT SAT-LON 6 LATLON>GRID $+  0 3 34 $FIELD
  SAT-SUNLIT? IF YELLOW COLOR S" In sunlight" ELSE GRAY COLOR S" In shadow" THEN
  34 3 2SWAP 19 FIELD ;

: .NEXT ( row -- )   \ this pass or the next
  >R WHITE COLOR $CLEAR
  TP-NONE IF $NO-PASS ELSE
    NOW TP-AOS F< IF
      S" Next AOS " $+ TP-AOS $HMS S"  in " $+ TP-AOS NOW F- DURATION$ $+
    ELSE
      GREEN COLOR S" In view: LOS in " $+ TP-LOS NOW F- 0E0 FMAX DURATION$ $+
    THEN
    S" , max " $+ TP-MAX 0 $DEG
  THEN  0 R> 53 $FIELD ;

0 VALUE FQ-PICK   \ which of the satellite's frequencies to show; D steps on
: SAT-FREQ ( -- n | -1 )   \ the satellite's FQ-PICK'th frequency
  FQ-PICK  #FREQS 0 ?DO
    I FREQ# FQ>NORAD @ SAT-NORAD = IF  DUP 0= IF DROP I UNLOOP EXIT THEN  1-  THEN
  LOOP DROP -1 ;
: NEXT-FREQ ( -- )  FQ-PICK 1+ TO FQ-PICK  SAT-FREQ 0< IF 0 TO FQ-PICK THEN ;
: $MHZ ( F: hz -- )  1E6 F/ 4 $F ;
: $KHZ ( F: hz -- )  1E3 F/ FDUP F0> IF [CHAR] + $C+ THEN 2 $F ;
: .DOPPLER ( row -- )   \ the frequency to listen on and to send on, now
  >R CYAN COLOR $CLEAR
  SAT-FREQ DUP 0< IF DROP
    S" Doppler " $+ 145.9E6 DOPPLER $KHZ S"  kHz on 2 m, " $+ 435.9E6 DOPPLER $KHZ S"  on 70 cm" $+
  ELSE FREQ# >R
    R@ FQ>NAME COUNT $+ [CHAR] : $C+
    R@ FQ>DOWN F@ F0= 0= IF S"  RX " $+ R@ FQ>DOWN F@ FDUP DOPPLER F+ $MHZ THEN
    R@ FQ>UP F@ F0= 0= IF S"  TX " $+ R@ FQ>UP F@ UPLINK $MHZ THEN
    R> DROP
  THEN  0 R> 53 $FIELD ;

: .AGE ( -- )   \ row 6: how old the elements are, the location, the lowest pass
  CLOCK-SET? 0= IF RED COLOR 0 6 S" The clock is not set: G, then C, sets it" 53 FIELD EXIT THEN
  NOW SAT-AGE FABS FDUP 14E0 F> IF RED ELSE FDUP 7E0 F> IF YELLOW ELSE GRAY THEN THEN COLOR
  $CLEAR S" Elements " $+ 1 $F S"  days old" $+  0 6 25 $FIELD
  SGP4-PERIOD 225E0 F< 0= SDP4? 0= AND IF
    YELLOW COLOR 25 6 S" Approximate: no deep space" 28 FIELD EXIT
  THEN
  GRAY COLOR $CLEAR S" QTH " $+ 6 QTH>GRID $+ S"   min el " $+ MIN-EL 0 $DEG  25 6 28 $FIELD ;

: SIDE ( row c-addr u -- )  ROT 33 SWAP 2SWAP 20 FIELD ;   \ beside the plot
: $SIDE ( row -- )  $@ SIDE ;
: .SIDE ( -- )   \ the pass beside the plot; the Sun and the Moon below
  WHITE COLOR
  TP-NONE IF 19 8 DO I S" " SIDE LOOP ELSE
    $CLEAR S" AOS " $+ TP-AOS $HMS  8 $SIDE
    $CLEAR BL $C+ TP-AOS $MD S"   az " $+ TP-AOSAZ 0 $DEG  9 $SIDE
    $CLEAR S" Max " $+ TP-TCA $HMS  11 $SIDE
    $CLEAR S"  el " $+ TP-MAX 1 $DEG  12 $SIDE
    $CLEAR S" LOS " $+ TP-LOS $HMS  14 $SIDE
    $CLEAR S"  az " $+ TP-LOSAZ 0 $DEG  15 $SIDE
    $CLEAR S" Length " $+ TP-LOS TP-AOS F- DURATION$ $+  17 $SIDE
    YELLOW COLOR TP-VIS IF S" Visible to the eye" ELSE S" " THEN 18 -ROT SIDE
  THEN
  LIGHT-GRAY COLOR
  $CLEAR S" Sun  el " $+ NOW SUN-AZEL FNIP 0 $DEG  21 $SIDE
  NOW MOON-AZEL $CLEAR S" Moon el " $+ 0 $DEG S"  az " $+ 0 $DEG  22 $SIDE ;

\ ================================================================ the radio
\ apps/sattrack/rig.cfg says which radio, and how it is connected (see the
\ guide); R on the tracking screen starts and stops tuning it, once a
\ second, to the frequency shown, Doppler and all.
[DEFINED] RIG-TUNE [IF]
0 VALUE RIG-HOW   0 VALUE RIG-BAUD   0 VALUE RIG-TX   0 VALUE RIG-RX   CREATE RIG-ADDR 32 ALLOT
: SERIAL-RIG ( baud tx rx -- )  TO RIG-RX TO RIG-TX TO RIG-BAUD  1 TO RIG-HOW ;
: BLE-RIG ( "address" -- )  PARSE-NAME RIG-ADDR 32 PLACE-MAX  2 TO RIG-HOW ;
: RIG-FILE ( -- c-addr u )  S" rig.cfg" APP-FILE ;
: RIG-OPEN ( -- ior )
  RIG-HOW CASE 1 OF RIG-BAUD RIG-TX RIG-RX RIG-UART ENDOF 2 OF RIG-ADDR COUNT RIG-BLE ENDOF -21 SWAP ENDCASE ;
: RIG-SWITCH ( -- )   \ R: tuning the radio on or off
  RIG IF RIG-CLOSE S" The radio is left as it is" NOTE EXIT THEN
  0 TO RIG-HOW  RIG-FILE ?INCLUDE DROP
  RIG-HOW 0= KIND 0= OR IF S" No radio: say which in apps/sattrack/rig.cfg" NOTE EXIT THEN
  S" Connecting to the radio..." NOTE
  RIG-OPEN ?DUP IF <$ S" The radio could not be reached: error " $+ N>$ $+ $> NOTE EXIT THEN
  <$ S" Tuning the " $+ RIG-NAME $+ S"  (R stops)" $+ $> NOTE ;
: TUNE-RIG ( -- )   \ the radio to the frequency shown, now
  RIG 0= IF EXIT THEN
  SAT-FREQ DUP 0< IF DROP EXIT THEN FREQ# >R
  R@ FQ>DOWN F@ F0= 0= IF R@ FQ>DOWN F@ FDUP DOPPLER F+ RIG-DOWN ?DUP IF
    RIG-CLOSE <$ S" The radio stopped answering: error " $+ N>$ $+ $> NOTE R> DROP EXIT THEN THEN
  R@ FQ>UP F@ F0= 0= IF R@ FQ>UP F@ UPLINK RIG-UP ?DUP IF
    RIG-CLOSE <$ S" The radio stopped answering: error " $+ N>$ $+ $> NOTE THEN THEN
  R> DROP ;
: STOP-RIG ( -- )  RIG-CLOSE ;   \ as SatTrack ends
[ELSE]
: RIG-SWITCH ( -- )  S" A Pico has no room to tune a radio as well" NOTE ;
: TUNE-RIG ( -- ) ;
: STOP-RIG ( -- ) ;
[THEN]

0 VALUE MARK-X  0 VALUE MARK-Y  0 VALUE MARKED
: .POLAR ( -- )   \ the pass, and where the satellite is now
  NEW-PLOT IF POLAR FALSE TO NEW-PLOT FALSE TO MARKED THEN
  MARKED IF BLACK COLOR MARK-X MARK-Y 4 FILL-CIRCLE FALSE TO MARKED THEN
  POLAR-GRID CYAN COLOR DRAW-PTS
  SAT-EL F0< 0= IF
    SAT-AZ SAT-EL AZEL>XY 2DUP TO MARK-Y TO MARK-X TRUE TO MARKED
    SAT-SUNLIT? IF YELLOW ELSE WHITE THEN COLOR 3 FILL-CIRCLE
  THEN ;

: TRACK-UPDATE ( -- )
  ?PASS  NOW SAT-AT
  SGP4-ERROR IF RED COLOR 0 1 S" These elements no longer work (decayed?)" 53 FIELD EXIT THEN
  .WHERE 4 .NEXT 5 .DOPPLER TUNE-RIG .AGE .SIDE .POLAR ;

\ ================================================================ 2: passes

22 CONSTANT MAXPASS
7 CONSTANT /PASS                   \ AOS LOS TCA max AOS-az LOS-az visible
CREATE PLIST MAXPASS /PASS * FLOATS ALLOT
0 VALUE #PASSES  0 VALUE PSEL  0 VALUE PASSES-OK  0 VALUE P-DONE
FVALUES P-NEXT
: P@ ( n field -- ) ( F: -- r )  SWAP /PASS * + FLOATS PLIST + F@ ;
: P! ( n field -- ) ( F: r -- )  SWAP /PASS * + FLOATS PLIST + F! ;

: PASSES-RESET ( -- )
  0 TO #PASSES  0 TO PSEL  FALSE TO P-DONE  NOW TO P-NEXT  TRUE TO PASSES-OK ;
: P-STEP ( -- )   \ find one more pass
  P-DONE IF EXIT THEN
  #PASSES MAXPASS = IF TRUE TO P-DONE EXIT THEN
  P-NEXT NEXT-PASS 0= IF TRUE TO P-DONE EXIT THEN
  #PASSES >R
  PASS-AOS R@ 0 P!  PASS-LOS R@ 1 P!  PASS-TCA R@ 2 P!  PASS-MAXEL R@ 3 P!
  PASS-AOS-AZ R@ 4 P!  PASS-LOS-AZ R@ 5 P!  PASS-VISIBLE IF 1E0 ELSE 0E0 THEN R@ 6 P!
  R> 1+ TO #PASSES
  PASS-LOS 1E0 MINUTES F+ TO P-NEXT ;

: .PASS-ROW ( n -- )
  DUP PSEL = DUP HILITE 0= IF DUP 6 P@ F0= 0= IF YELLOW COLOR THEN THEN
  >R $CLEAR
  R@ 0 P@ $MD BL $C+  R@ 0 P@ $HMS BL $C+  R@ 1 P@ $HMS
  R@ 1 P@ R@ 0 P@ F- DURATION$ 9 $RIGHT
  R@ 3 P@ 1 F>$ 6 $RIGHT  R@ 4 P@ 0 F>$ 6 $RIGHT  R@ 5 P@ 0 F>$ 6 $RIGHT
  0 R> 2 + 53 $FIELD  BLACK BG ! ;
: PASSES-STATIC ( -- )
  $CLEAR S" Passes of " $+ SAT-NAME $+ $@ HEADER
  GRAY COLOR 0 1 S" Date  AOS      LOS        Length   Max AzAOS AzLOS" AT-TEXT
  PASSES-OK 0= IF PASSES-RESET THEN
  #PASSES 0 ?DO I .PASS-ROW LOOP
  S" Up/Down, Enter for a plot, Left/Right satellite" FOOTER ;
: PASSES-IDLE ( -- )   \ add a row
  P-DONE IF EXIT THEN
  P-STEP  #PASSES IF #PASSES 1- .PASS-ROW THEN
  P-DONE #PASSES 0= AND IF WHITE COLOR $CLEAR $NO-PASS 0 3 53 $FIELD THEN ;
: PSEL-MOVE ( n -- )
  #PASSES 0= IF DROP EXIT THEN
  PSEL + 0 MAX #PASSES 1- MIN  PSEL SWAP TO PSEL  .PASS-ROW  PSEL .PASS-ROW ;

\ One pass in detail: its plot, and a table for pointing an antenna by hand
: DETAIL-TABLE ( -- )   \ az and el from AOS to LOS, in whole minutes
  GRAY COLOR 33 1 S" Time       Az  El" AT-TEXT  WHITE COLOR
  PSEL 1 P@ PSEL 0 P@ F- 1440E0 F* 22E0 F/ FCEIL 1E0 FMAX MINUTES  PSEL 0 P@   ( F: step t )
  25 2 DO
    FDUP PSEL 1 P@ FMIN FDUP SAT-AT
    $CLEAR $HMS SAT-AZ 0 F>$ 5 $RIGHT SAT-EL 0 F>$ 4 $RIGHT  33 I 20 $FIELD
    FDUP PSEL 1 P@ F< 0= IF LEAVE THEN
    FOVER F+
  LOOP FDROP FDROP ;
: $AZ ( F: az -- )  FDUP 0 $DEG BL $C+ COMPASS $+ ;
: DETAIL-STATIC ( -- )
  SMALL-POLAR
  $CLEAR S" Pass of " $+ SAT-NAME $+ $@ HEADER
  S" Up/Down: other passes   Esc: back to the list" FOOTER
  WHITE COLOR
  $CLEAR PSEL 0 P@ $DATE  0 1 32 $FIELD
  $CLEAR S" AOS    " $+ PSEL 0 P@ $HMS S"   az " $+ PSEL 4 P@ $AZ  0 2 32 $FIELD
  $CLEAR S" Max    " $+ PSEL 2 P@ $HMS S"   el " $+ PSEL 3 P@ 1 $DEG  0 3 32 $FIELD
  $CLEAR S" LOS    " $+ PSEL 1 P@ $HMS S"   az " $+ PSEL 5 P@ $AZ  0 4 32 $FIELD
  $CLEAR S" Length " $+ PSEL 1 P@ PSEL 0 P@ F- DURATION$ $+  0 5 32 $FIELD
  YELLOW COLOR PSEL 6 P@ F0= 0= IF 0 6 S" Visible to the eye" AT-TEXT THEN
  PSEL 0 P@ PSEL 1 P@ PASS-POINTS  POLAR CYAN COLOR DRAW-PTS
  DETAIL-TABLE ;

\ ================================================================ 3: next passes

\ The next pass of every satellite (or of the favourites), found one
\ satellite at a time between keystrokes
128 CONSTANT MAXUP
CREATE UPL MAXUP 4 * FLOATS ALLOT    \ AOS LOS max satellite; AOS 0 for geostationary
0 VALUE #UP  0 VALUE UP-NEXT  0 VALUE UP-SEL  0 VALUE UP-TOP  TRUE VALUE UP-OLD
FVALUES UP-TIME
: UP# ( i -- addr )  4 * FLOATS UPL + ;
: UP-RESET ( -- )  0 TO #UP 0 TO UP-NEXT 0 TO UP-SEL 0 TO UP-TOP  NOW TO UP-TIME FALSE TO UP-OLD ;
: UP-DONE? ( -- flag )  UP-NEXT #SATS < 0= ;
: UP-INSERT ( sat -- )   \ add PASS-AOS PASS-LOS PASS-MAXEL, in order of AOS
  #UP MAXUP = IF DROP EXIT THEN
  #UP BEGIN DUP WHILE DUP 1- UP# F@ PASS-AOS F> WHILE 1- REPEAT THEN    ( sat i )
  DUP UP# DUP 4 FLOATS + #UP 3 PICK - 4 * FLOATS MOVE                    \ make room
  UP# >R  PASS-AOS R@ F!  PASS-LOS R@ FLOAT+ F!  PASS-MAXEL R@ 2 FLOATS + F!
  S>F R> 3 FLOATS + F!  #UP 1+ TO #UP ;
: UP-STEP ( -- )   \ one more satellite
  UP-DONE? IF EXIT THEN
  UP-NEXT DUP LISTED? IF
    DUP USE-SAT
    GEOSTATIONARY? IF
      NOW SAT-AT SAT-EL F0< 0= IF
        0E0 TO PASS-AOS  1E9 TO PASS-LOS  SAT-EL TO PASS-MAXEL  DUP UP-INSERT
      THEN
    ELSE NOW NEXT-PASS IF DUP UP-INSERT THEN THEN
  THEN DROP
  UP-NEXT 1+ TO UP-NEXT  RESELECT ;

: UP-COLOR ( addr -- )   \ green when in view, grey when over, white to come
  DUP F@ NOW F< IF FLOAT+ F@ NOW F< IF GRAY ELSE GREEN THEN ELSE DROP WHITE THEN COLOR ;
: .UP-ROW ( i -- )
  DUP UP-SEL = DUP HILITE  OVER UP# SWAP 0= IF DUP UP-COLOR THEN >R
  UP-TOP - 2 +  $CLEAR                                           ( row )
  R@ F@ F0= IF S" GEO   " ELSE R@ F@ NOW F< IF
    R@ FLOAT+ F@ NOW F< IF S" done  " ELSE S" now   " THEN ELSE R@ F@ $HM S"  " THEN THEN $+
  R@ 3 FLOATS + F@ F>S SAT-REC SAT>NAME COUNT $+  30 $PAD
  R@ 2 FLOATS + F@ 0 F>$ 3 $RIGHT DEGREE $C+
  R@ F@ F0= 0= IF
    R@ FLOAT+ F@ R@ F@ F- DURATION$ 8 $RIGHT  S"   " $+
    R@ F@ NOW F< IF S" LOS " $+ R@ FLOAT+ F@ ELSE R@ F@ THEN NOW F- 0E0 FMAX DURATION$ $+
  THEN
  R> DROP  0 SWAP 53 $FIELD  BLACK BG ! ;
: UP-ROWS ( -- )  #UP UP-TOP - 22 MIN 0 ?DO I UP-TOP + .UP-ROW LOOP ;
: UP-REMOVE ( i -- )
  DUP 1+ UP#  OVER UP#  #UP 3 PICK - 1- 4 * FLOATS MOVE  DROP  #UP 1- TO #UP ;
: UP-ROLL ( -- flag )   \ swap a pass that is over for that satellite's next one
  #UP 0 ?DO
    I UP# FLOAT+ F@ NOW F< IF
      I UP# 3 FLOATS + F@ F>S  I UP-REMOVE
      DUP USE-SAT NOW NEXT-PASS IF DUP UP-INSERT THEN DROP RESELECT
      UP-SEL #UP 1- 0 MAX MIN TO UP-SEL  TRUE UNLOOP EXIT
    THEN
  LOOP FALSE ;
: UP-KEYS ( -- )
  UP-DONE? IF
    $CLEAR S" Up/Down, Enter chooses" $+ #FAVS IF S" , A: " $+ ALL? IF S" favourites" ELSE S" all" THEN $+ THEN
    $@ FOOTER
  ELSE $CLEAR S" Working: " $+ UP-NEXT $N [CHAR] / $C+ #SATS $N S"  satellites" $+ $@ MESSAGE THEN ;
: UP-STATIC ( -- )
  S" Next passes" HEADER
  GRAY COLOR 0 1 S" AOS   Satellite               Max   Length  In" AT-TEXT
  UP-OLD NOW UP-TIME F- 10E0 MINUTES F> OR NOW UP-TIME F< OR IF UP-RESET THEN
  UP-ROWS UP-KEYS ;
: UP-IDLE ( -- )
  UP-DONE? IF EXIT THEN
  #UP UP-STEP #UP <> IF UP-ROWS THEN
  UP-NEXT 8 MOD 0= UP-DONE? OR IF UP-KEYS THEN ;
: UP-MOVE ( n -- )   \ move the selection, scrolling the list
  #UP 0= IF DROP EXIT THEN
  UP-SEL + 0 MAX #UP 1- MIN  UP-SEL SWAP TO UP-SEL           ( old )
  UP-SEL UP-TOP <  UP-SEL UP-TOP 21 + > OR IF
    DROP  UP-SEL 11 - 0 MAX #UP 22 - 0 MAX MIN TO UP-TOP  2 23 CLEAR-ROWS UP-ROWS
  ELSE .UP-ROW UP-SEL .UP-ROW THEN ;

\ ================================================================ 4: sky

: SKY-LABEL ( x y c-addr u -- )   \ beside a dot, on whichever side has room
  10 MIN 2>R  SWAP DUP 250 > IF 5 - R@ 6 * - ELSE 5 + THEN SWAP 5 - 2R> GTEXT ;
: SKY-OBJ ( c-addr u color -- ) ( F: az el -- )   \ a dot and a name, if above the horizon
  FDUP F0< IF FDROP FDROP DROP 2DROP EXIT THEN
  COLOR AZEL>XY 2DUP 3 FILL-CIRCLE 2SWAP SKY-LABEL ;
0 VALUE #IN-VIEW
: $ALL ( -- )  #FAVS IF S" , A: " $+ ALL? IF S" favourites" ELSE S" all" THEN $+ THEN ;
: SKY-STATIC ( -- )  BIG-POLAR S" In the sky now" HEADER ;
: SKY-UPDATE ( -- )
  POLAR  0 TO #IN-VIEW
  S" Sun" YELLOW NOW SUN-AZEL SKY-OBJ   S" Moon" LIGHT-GRAY NOW MOON-AZEL SKY-OBJ
  #SATS 0 ?DO
    I LISTED? IF
      I USE-SAT NOW SAT-AT
      SGP4-ERROR 0= SAT-EL F0< 0= AND IF
        #IN-VIEW 1+ TO #IN-VIEW
        I SAT-REC SAT>NAME COUNT  I SEL = IF YELLOW ELSE GREEN THEN  SAT-AZ SAT-EL SKY-OBJ
      THEN
    THEN
  LOOP RESELECT
  $CLEAR #IN-VIEW $N S"  in view" $+ $ALL $@ FOOTER ;

\ ================================================================ 5: map

: MAP-STATIC ( -- )
  $CLEAR S" Map  " $+ SAT-NAME $+ $@ HEADER
  0 12 320 160 MAP-AT ;
: MAP-DRAW ( -- )   \ the world, every satellite, and the one chosen with its track
  DRAW-WORLD  ORANGE COLOR NOW MAP-NIGHT
  #SATS 0 ?DO
    I LISTED? I SEL <> AND IF
      I USE-SAT NOW SAT-AT SGP4-ERROR 0= IF SAT-GEO LIGHT-GRAY COLOR SAT-LAT SAT-LON 1 MAP-DOT THEN
    THEN
  LOOP RESELECT
  RED COLOR QTH-LAT QTH-LON 3 MAP-DOT  WHITE COLOR QTH-LAT QTH-LON LL>XY 4 CIRCLE
  YELLOW COLOR MAP-PEN-UP  SGP4-PERIOD 60E0 F/ MINUTES NOW        ( F: step t )
  61 0 DO FDUP SAT-AT SAT-GEO SAT-LAT SAT-LON MAP-LINE-TO FOVER F+ LOOP FDROP FDROP
  NOW SAT-AT SAT-GEO
  CYAN COLOR SAT-LAT SAT-LON SAT-HEIGHT FOOTPRINT MAP-CIRCLE
  YELLOW COLOR SAT-LAT SAT-LON 3 MAP-DOT ;
: MAP-INFO ( -- )   \ rows 15-20
  ?PASS NOW SAT-AT SAT-GEO WHITE COLOR
  $CLEAR SAT-NAME $+ S"  over " $+ SAT-LAT SAT-LON $LATLON S"   " $+ SAT-LAT SAT-LON 6 LATLON>GRID $+
  0 15 53 $FIELD
  $CLEAR S" Height " $+ SAT-HEIGHT 0 $F S"  km, seen up to " $+ SAT-HEIGHT FOOTPRINT 0 $F
  S"  km away" $+  0 16 53 $FIELD
  $CLEAR S" Az " $+ SAT-AZ 1 $DEG S"   El " $+ SAT-EL 1 $DEG S"   Range " $+ SAT-RANGE 0 $F
  S"  km" $+  0 17 53 $FIELD
  18 .NEXT
  GRAY COLOR $CLEAR S" Red: you (" $+ 6 QTH>GRID $+ S" )   Yellow: the next orbit" $+  0 20 53 $FIELD
  0 21 S" Cyan: where it can be heard   Orange: day and night" AT-TEXT
  $CLEAR S" Left/Right satellite" $+ $ALL $@ FOOTER ;

\ ================================================================ choosing a satellite

0 VALUE PK-SEL  0 VALUE PK-TOP
CREATE PK-FIND 24 ALLOT              \ what has been typed, a counted string
: PK-ROW ( i -- )
  DUP PK-SEL = DUP HILITE 0= IF DUP STALE? IF GRAY COLOR THEN THEN
  DUP PK-TOP - 2 + SWAP SAT-REC >R                           ( row )
  $CLEAR R@ SAT>NORAD @ FAV? IF [CHAR] * ELSE BL THEN $C+ BL $C+
  R@ SAT>NAME COUNT $+ 27 $PAD  R@ SAT>NORAD @ N>$ 6 $RIGHT
  NOW R@ SAT>EPOCH F@ F- 1 F>$ 10 $RIGHT
  R> DROP  0 SWAP 53 $FIELD  BLACK BG ! ;
: PK-ROWS ( -- )  #SATS PK-TOP - 22 MIN 0 ?DO I PK-TOP + PK-ROW LOOP ;
: PK-SEL! ( n -- )   \ select a satellite in the list, scrolling to it
  0 MAX #SATS 1- 0 MAX MIN  PK-SEL SWAP TO PK-SEL            ( old )
  PK-SEL PK-TOP <  PK-SEL PK-TOP 21 + > OR IF
    DROP  PK-SEL 11 - 0 MAX #SATS 22 - 0 MAX MIN TO PK-TOP  2 23 CLEAR-ROWS PK-ROWS
  ELSE PK-ROW PK-SEL PK-ROW THEN ;
: PK-MATCH ( -- )   \ to the first satellite whose name or number starts with what was typed
  PK-FIND C@ 0= IF EXIT THEN
  #SATS 0 ?DO
    I SAT-REC SAT>NAME COUNT PK-FIND C@ MIN PK-FIND COUNT S=I
    I SAT-REC SAT>NORAD @ N>$ PK-FIND C@ MIN PK-FIND COUNT S= OR
    IF I PK-SEL! UNLOOP EXIT THEN
  LOOP ;
: PK-FOOT ( -- )
  PK-FIND C@ IF $CLEAR S" Find: " $+ PK-FIND COUNT $+ [CHAR] _ $C+ $@ MESSAGE
  ELSE S" Type to find, Up/Down, * favourite, Enter, Esc" FOOTER THEN ;
: PK-STATIC ( -- )
  S" Choose a satellite" HEADER
  GRAY COLOR 0 1 S"   Name                      NORAD Age, days" AT-TEXT
  0 PK-FIND C!  SEL TO PK-SEL  SEL 11 - 0 MAX #SATS 22 - 0 MAX MIN TO PK-TOP
  PK-ROWS PK-FOOT ;

\ ================================================================ typing

: GETKEY ( -- key )  BEGIN INKEY ?DUP 0= WHILE 10 MS REPEAT ;
CREATE INBUF 40 ALLOT   0 VALUE #IN
: PROMPT ( c-addr u -- c-addr' u' )   \ a line typed on row 24; empty after Esc
  23 24 CLEAR-ROWS  YELLOW COLOR 0 23 2SWAP AT-TEXT  0 TO #IN
  BEGIN
    WHITE COLOR 0 24 INBUF #IN AT-TEXT  CYAN COLOR #IN 24 S" _ " AT-TEXT
    GETKEY CASE
      K-ENTER OF 23 24 CLEAR-ROWS INBUF #IN EXIT ENDOF
      K-ESC OF 23 24 CLEAR-ROWS INBUF 0 EXIT ENDOF
      K-BS OF #IN 1- 0 MAX TO #IN ENDOF
      127 OF #IN 1- 0 MAX TO #IN ENDOF
      DUP BL 127 WITHIN #IN 38 < AND IF DUP INBUF #IN + C!  #IN 1+ TO #IN THEN
    ENDCASE
  AGAIN ;

: SEP? ( char -- flag )  DUP BL = SWAP [CHAR] , = OR ;
: NEXT-WORD ( c-addr u -- c-addr' u' w-addr w-u )   \ split at spaces or commas
  BEGIN DUP IF OVER C@ SEP? ELSE FALSE THEN WHILE 1 /STRING REPEAT
  2DUP BEGIN DUP IF OVER C@ SEP? 0= ELSE FALSE THEN WHILE 1 /STRING REPEAT
  2SWAP 2 PICK - ;
: >NUM ( c-addr u -- flag ) ( F: -- r | )  TRIM DUP 0= IF 2DROP FALSE EXIT THEN >FLOAT ;
: NEXT-INT ( c-addr u -- c-addr' u' n flag )   \ the next run of digits
  BEGIN DUP IF OVER C@ DIGIT? IF DROP FALSE ELSE TRUE THEN ELSE FALSE THEN WHILE 1 /STRING REPEAT
  DUP 0= IF 0 FALSE EXIT THEN
  0 0 2SWAP >NUMBER 2SWAP D>S TRUE ;

\ ================================================================ settings file

0 VALUE CFG
: CFG-LINE ( -- )  $@ CFG WRITE-LINE DROP ;
: $FLOAT ( F: r -- )  6 $F S" E0 " $+ ;   \ as Forth source
: SAVE-CFG ( -- )
  CFG-FILE W/O CREATE-FILE IF DROP EXIT THEN TO CFG
  $CLEAR S" \ SatTrack settings, written by SatTrack" $+ CFG-LINE
  QTH? IF $CLEAR QTH-LAT $FLOAT QTH-LON $FLOAT QTH-ALT $FLOAT S" LOCATION" $+ CFG-LINE THEN
  $CLEAR MIN-EL $FLOAT S" TO MIN-EL  " $+ PASS-DAYS $FLOAT S" TO PASS-DAYS" $+ CFG-LINE
  $CLEAR UTC? $N S"  TO UTC?  " $+ ALL? $N S"  TO ALL?" $+ CFG-LINE
  #SATS IF $CLEAR SAT-NORAD $N S"  SELECTED" $+ CFG-LINE THEN
  #FAVS 0 ?DO $CLEAR FAVS I CELLS + @ $N S"  FAV+" $+ CFG-LINE LOOP
  CFG CLOSE-FILE DROP ;
: ?TROUBLE ( ior c-addr u -- )   \ a note when a file would not load
  ROT ?DUP 0= IF 2DROP EXIT THEN  >R $CLEAR $+ S"  has an error (" $+ R> $N S" )" $+ $@ NOTE ;
: LOAD-CFG ( -- )  0 TO #FAVS  CFG-FILE ?INCLUDE S" sattrack.cfg" ?TROUBLE ;
: LOAD-FREQS ( -- )  0 TO #FREQS  FREQ-FILE ?INCLUDE S" freqs.fs" ?TROUBLE ;

\ ================================================================ screens

1 CONSTANT S-TRACK   2 CONSTANT S-PASSES  3 CONSTANT S-DETAIL  4 CONSTANT S-UP
5 CONSTANT S-SKY     6 CONSTANT S-MAP     7 CONSTANT S-PICK    8 CONSTANT S-SETUP
9 CONSTANT S-HELP   10 CONSTANT S-NODATA
1 VALUE SCREEN  1 VALUE BACK-TO  0 VALUE DIRTY  0 VALUE DONE
: SHOW ( screen -- )  TO SCREEN  TRUE TO DIRTY ;
: VISIT ( screen -- )   \ a screen that Esc leaves, back to the one it came from
  SCREEN S-PICK < IF SCREEN TO BACK-TO THEN  SHOW ;
: CHANGED ( -- )   \ after the satellite, the place, the time or a setting changes
  FORGET-PASS  FALSE TO PASSES-OK  TRUE TO UP-OLD  0 TO FQ-PICK  TRUE TO DIRTY
  SCREEN S-DETAIL = IF S-PASSES TO SCREEN THEN
  BACK-TO S-DETAIL = IF S-PASSES TO BACK-TO THEN ;

\ ================================================================ settings screen

CREATE DL-STATUS 54 ALLOT   0 DL-STATUS C!     \ how the last download went
: LABEL ( row c-addr u -- )   \ grey, with the key letter in yellow
  ROT >R 2DUP GRAY COLOR 0 R@ 2SWAP 20 FIELD  DROP 1 YELLOW COLOR 0 R> 2SWAP AT-TEXT ;
: VALUE-AT ( row -- )  WHITE COLOR 20 SWAP 33 $FIELD ;
: SETUP-CLOCK ( -- )
  CLOCK-SET? IF
    $CLEAR CLOCK-JD JD>$ $+ S"  UTC" $+  10 VALUE-AT
  ELSE RED COLOR 20 10 S" not set" 33 FIELD THEN ;
: SETUP-STATIC ( -- )
  S" Settings" HEADER
  2 S" G  Grid square" LABEL
  $CLEAR QTH? IF 6 QTH>GRID $+ ELSE S" not set" $+ THEN  2 VALUE-AT
  3 S" L  Latitude" LABEL  $CLEAR QTH-LAT 5 $NS  3 VALUE-AT
  4 S"    Longitude" LABEL  $CLEAR QTH-LON 5 $EW  4 VALUE-AT
  5 S" H  Height" LABEL  $CLEAR QTH-ALT 0 $F S"  m above sea level" $+  5 VALUE-AT
  6 S" E  Passes peaking" LABEL  $CLEAR S" at " $+ MIN-EL 0 $DEG S"  or more" $+  6 VALUE-AT
  7 S" D  Days ahead" LABEL  $CLEAR PASS-DAYS 0 $F  7 VALUE-AT
  8 S" T  Times shown in" LABEL
  $CLEAR UTC? IF S" UTC" $+ ELSE S" local time, UTC" $+ TIMEZONE@ DUP 0< IF [CHAR] - ELSE [CHAR] + THEN
    $C+ ABS 60 /MOD $N ?DUP IF [CHAR] : $C+ 2 N>$0 $+ THEN THEN  8 VALUE-AT
  10 S" C  Clock" LABEL  SETUP-CLOCK
  12 S" U  Orbital data" LABEL
  $CLEAR #SATS $N S"  satellites" $+
  SOURCE# 1 = IF S"  from amsat-gp.json" $+ THEN  SOURCE# 2 = IF S"  from tle.txt" $+ THEN  12 VALUE-AT
  #SATS IF $CLEAR S" newest elements " $+ CLOCK-JD GP-NEWEST F- 1 $F S"  days old" $+ 13 VALUE-AT THEN
  DL-STATUS C@ IF YELLOW COLOR 20 14 DL-STATUS COUNT 33 FIELD THEN
  GRAY COLOR
  0 16 S" Location: a grid square such as FN31pr, or latitude" AT-TEXT
  0 17 S" and longitude in degrees, south and west negative." AT-TEXT
  0 18 S" Orbital data: apps/sattrack/amsat-gp.json, AMSAT's" AT-TEXT
  0 19 S" GP data, or else tle.txt with two-line elements." AT-TEXT
  [DEFINED] GP-DOWNLOAD [IF]
    0 20 S" U downloads the latest from AMSAT over Wi-Fi." AT-TEXT
  [ELSE]
    0 20 S" To update it, copy AMSAT's daily-bulletin.json there" AT-TEXT
    0 21 S" (see the guide). The Pico 2 W downloads it with U." AT-TEXT
  [THEN]
  QTH? 0= IF YELLOW COLOR 0 22 S" Set your location first: G or L." AT-TEXT THEN
  S" Press a letter to change a setting.  Esc: back" FOOTER ;

: ASK-GRID ( -- )
  S" Grid square (4 or 6 characters, such as FN31pr):" PROMPT TRIM
  DUP 0= IF 2DROP EXIT THEN
  GRID>QTH IF TRUE TO QTH? SAVE-CFG CHANGED ELSE S" That is not a grid square" NOTE THEN ;
: ASK-LATLON ( -- )
  S" Latitude and longitude, degrees (S and W negative):" PROMPT
  NEXT-WORD >NUM 0= IF 2DROP EXIT THEN
  NEXT-WORD >NUM 0= IF 2DROP FDROP EXIT THEN  2DROP          ( F: lat lon )
  FOVER FABS 90E0 F> FDUP FABS 180E0 F> OR IF
    FDROP FDROP S" Latitude -90 to 90, longitude -180 to 180" NOTE EXIT
  THEN
  QTH-ALT LOCATION SAVE-CFG CHANGED ;
: ASK-HEIGHT ( -- )
  S" Height above sea level, metres:" PROMPT >NUM 0= IF EXIT THEN
  QTH-LAT QTH-LON FROT QTH! SAVE-CFG CHANGED ;
: ASK-MINEL ( -- )
  S" List the passes that peak at this elevation or more, 0-80:" PROMPT
  >NUM 0= IF EXIT THEN  0E0 FMAX 80E0 FMIN TO MIN-EL SAVE-CFG CHANGED ;
: ASK-DAYS ( -- )
  S" Days ahead to look for passes, 1-14:" PROMPT
  >NUM 0= IF EXIT THEN  1E0 FMAX 14E0 FMIN FROUND TO PASS-DAYS SAVE-CFG CHANGED ;

CREATE DT 6 CELLS ALLOT   \ year month day hour minute second
: SET-UTC ( F: jd -- )   \ set the clock; twice, so the local offset is the one for that date
  2 0 DO FDUP LOCAL-OFFSET F+ JD>UTC SET-TIME LOOP FDROP ;
: ASK-CLOCK ( -- )
  S" UTC date and time, such as 2026-12-10 18:30:00:" PROMPT
  DUP 0= IF 2DROP EXIT THEN
  DT 6 CELLS ERASE
  6 0 DO                                    \ the seconds may be left out
    NEXT-INT IF DT I CELLS + ! ELSE
      DROP I 5 < IF 2DROP S" Give the year, month, day, hour and minute" NOTE UNLOOP EXIT THEN
    THEN
  LOOP 2DROP
  DT @ 2000 2100 WITHIN  DT CELL+ @ 1 13 WITHIN AND  DT 2 CELLS + @ 1 32 WITHIN AND
  DT 3 CELLS + @ 24 < AND  DT 4 CELLS + @ 60 < AND  DT 5 CELLS + @ 60 < AND 0= IF
    S" That is not a date and time" NOTE EXIT
  THEN
  DT 5 CELLS + @ DT 4 CELLS + @ DT 3 CELLS + @ DT 2 CELLS + @ DT CELL+ @ DT @ UTC>JD
  SET-UTC CHANGED ;

[DEFINED] GP-DOWNLOAD [IF]
: SHOW-BYTES ( bytes -- )  $CLEAR S" Downloading: " $+ $N S"  bytes" $+ $@ MESSAGE ;
: DOWNLOAD ( -- )   \ fetch AMSAT's GP data into amsat-gp.json and load it
  [DEFINED] WIFI? [IF]
    WIFI? 0= IF S" Not on Wi-Fi: leave SatTrack and use WIFI-SETUP" NOTE EXIT THEN
  [THEN]
  SAT-NORAD #SATS IF TO SEL-NORAD ELSE DROP THEN
  S" Connecting to AMSAT..." MESSAGE
  ['] SHOW-BYTES IS GP-PROGRESS
  GP-FILE ['] GP-DOWNLOAD CATCH IF 2DROP 0 THEN
  ['] DROP IS GP-PROGRESS
  ?DUP IF
    1 TO SOURCE#  $CLEAR S" Downloaded " $+ $N S"  satellites" $+
  ELSE
    LOAD-DATA DROP  $CLEAR S" Failed: HTTP " $+ HTTP-STATUS $N S" ; old data kept" $+
  THEN  $@ DL-STATUS 54 PLACE-MAX
  FIRST-SAT CHANGED ;
[ELSE]
: DOWNLOAD ( -- )  S" Downloading needs a Pico 2 W" NOTE ;
[THEN]

: SETUP-KEY ( key -- key | 0 )
  >UPPER CASE
    [CHAR] G OF ASK-GRID TRUE TO DIRTY 0 ENDOF
    [CHAR] L OF ASK-LATLON TRUE TO DIRTY 0 ENDOF
    [CHAR] H OF ASK-HEIGHT TRUE TO DIRTY 0 ENDOF
    [CHAR] E OF ASK-MINEL TRUE TO DIRTY 0 ENDOF
    [CHAR] D OF ASK-DAYS TRUE TO DIRTY 0 ENDOF
    [CHAR] C OF ASK-CLOCK TRUE TO DIRTY 0 ENDOF
    [CHAR] U OF DOWNLOAD TRUE TO DIRTY 0 ENDOF
    K-ESC OF BACK-TO SHOW 0 ENDOF
    DUP
  ENDCASE ;

\ ================================================================ help and no data

: HELP-STATIC ( -- )
  S" SatTrack keys" HEADER  WHITE COLOR
  0 2 S" 1 or F1   Tracking: where the satellite is now" AT-TEXT
  0 3 S" 2 or F2   Its passes; Enter shows one in detail" AT-TEXT
  0 4 S" 3 or F3   The next pass of every satellite" AT-TEXT
  0 5 S" 4 or F4   What is in the sky now" AT-TEXT
  0 6 S" 5 or F5   A map, with the satellite's footprint" AT-TEXT
  0 8 S" Left/Right  The previous or next satellite" AT-TEXT
  0 9 S" S         Choose a satellite (type to find it)" AT-TEXT
  0 10 S" *         Mark or unmark it as a favourite" AT-TEXT
  0 11 S" A         Favourites only, or every satellite" AT-TEXT
  0 12 S" D         The next frequency (tracking screen)" AT-TEXT
  0 13 S" R         Tune the radio to it (rig.cfg)" AT-TEXT
  0 14 S" - and +   10 minutes back or ahead" AT-TEXT
  0 15 S" [ and ]   An hour back or ahead" AT-TEXT
  0 16 S" N         Back to now" AT-TEXT
  0 17 S" T         Times in UTC or local time" AT-TEXT
  0 19 S" G         Settings: location, clock, orbital data" AT-TEXT
  0 20 S" Esc       Back;  Q  quit" AT-TEXT
  GRAY COLOR 0 22 S" Frequencies come from apps/sattrack/freqs.fs." AT-TEXT
  S" Any key: back" FOOTER ;

: NODATA-STATIC ( -- )
  S" SatTrack: no orbital data" HEADER  WHITE COLOR
  0 2 S" SatTrack reads apps/sattrack/amsat-gp.json, the GP" AT-TEXT
  0 3 S" data AMSAT publishes every day, or apps/sattrack/" AT-TEXT
  0 4 S" tle.txt with two-line elements. Neither is there." AT-TEXT
  0 6 S" To get it on a computer, save" AT-TEXT
  CYAN COLOR
  0 7 S" https://newark192.amsat.org/gpdata/current/" AT-TEXT
  0 8 S" daily-bulletin.json" AT-TEXT
  WHITE COLOR
  0 9 S" as amsat-gp.json in apps/sattrack on the SD card." AT-TEXT
  [DEFINED] GP-DOWNLOAD [IF]
    0 11 S" U downloads it now, over Wi-Fi." AT-TEXT  S" U: download  G: settings  Q: quit" FOOTER
  [ELSE]  S" G: settings  Q: quit" FOOTER  [THEN] ;
: NODATA-KEY ( key -- 0 )
  >UPPER CASE
    [CHAR] U OF DOWNLOAD #SATS IF QTH? IF S-TRACK ELSE S-SETUP THEN SHOW THEN ENDOF
    [CHAR] G OF S-SETUP SHOW ENDOF
    [CHAR] Q OF TRUE TO DONE ENDOF
    K-ESC OF TRUE TO DONE ENDOF
  ENDCASE 0 ;

\ ================================================================ keys

: PASSES-KEY ( key -- key | 0 )
  CASE
    K-UP OF -1 PSEL-MOVE 0 ENDOF
    K-DOWN OF 1 PSEL-MOVE 0 ENDOF
    K-ENTER OF #PASSES IF S-DETAIL SHOW THEN 0 ENDOF
    DUP
  ENDCASE ;
: DETAIL-KEY ( key -- key | 0 )
  CASE
    K-ESC OF S-PASSES SHOW 0 ENDOF
    K-ENTER OF S-PASSES SHOW 0 ENDOF
    K-BS OF S-PASSES SHOW 0 ENDOF
    K-UP OF PSEL 1- 0 MAX TO PSEL TRUE TO DIRTY 0 ENDOF
    K-DOWN OF PSEL 1+ #PASSES 1- MIN TO PSEL TRUE TO DIRTY 0 ENDOF
    DUP
  ENDCASE ;
: UP-CHOOSE ( -- )
  #UP 0= IF EXIT THEN  UP-SEL UP# 3 FLOATS + F@ F>S PICK-SAT CHANGED S-TRACK SHOW ;
: UP-KEY ( key -- key | 0 )
  CASE
    K-UP OF -1 UP-MOVE 0 ENDOF
    K-DOWN OF 1 UP-MOVE 0 ENDOF
    K-PRIOR OF -22 UP-MOVE 0 ENDOF
    K-NEXT OF 22 UP-MOVE 0 ENDOF
    K-ENTER OF UP-CHOOSE 0 ENDOF
    DUP
  ENDCASE ;
: TRACK-KEY ( key -- key | 0 )
  DUP >UPPER [CHAR] D = IF DROP NEXT-FREQ NOW SAT-AT 5 .DOPPLER 0 EXIT THEN
  DUP >UPPER [CHAR] R = IF DROP RIG-SWITCH 0 EXIT THEN
  DUP K-ENTER = IF DROP FALSE TO PASSES-OK S-PASSES SHOW 0 THEN ;
: PK-TYPE ( char -- )   \ a character typed in the satellite list
  PK-FIND C@ 20 < IF PK-FIND COUNT + C!  PK-FIND C@ 1+ PK-FIND C!  PK-MATCH ELSE DROP THEN PK-FOOT ;
: PICK-KEY ( key -- 0 )
  CASE
    K-UP OF -1 PK-SEL + PK-SEL! ENDOF
    K-DOWN OF 1 PK-SEL + PK-SEL! ENDOF
    K-PRIOR OF PK-SEL 22 - PK-SEL! ENDOF
    K-NEXT OF PK-SEL 22 + PK-SEL! ENDOF
    K-ENTER OF #SATS IF PK-SEL PICK-SAT CHANGED THEN BACK-TO SHOW ENDOF
    K-ESC OF PK-FIND C@ IF 0 PK-FIND C! PK-FOOT ELSE BACK-TO SHOW THEN ENDOF
    K-BS OF PK-FIND C@ IF PK-FIND C@ 1- PK-FIND C! PK-MATCH THEN PK-FOOT ENDOF
    [CHAR] * OF PK-SEL SAT-REC SAT>NORAD @ DUP FAV? IF FAV- ELSE FAV+ THEN
                SAVE-CFG TRUE TO UP-OLD PK-SEL PK-ROW ENDOF
    DUP BL 127 WITHIN IF DUP PK-TYPE THEN
  ENDCASE 0 ;

: STEP-SAT ( dir -- )   \ the next (1) or previous (-1) satellite, favourites only if any
  #SATS 0= IF DROP EXIT THEN
  SEL #SATS 0 DO
    OVER + #SATS + #SATS MOD  DUP SAT-OK? IF NIP PICK-SAT CHANGED UNLOOP EXIT THEN
  LOOP 2DROP ;
: SHIFT ( F: days -- )  TIME-OFFSET F+ TO TIME-OFFSET CHANGED ;
: GLOBAL-KEY ( key -- )
  >UPPER CASE
    [CHAR] 1 OF S-TRACK SHOW ENDOF       K-F1 OF S-TRACK SHOW ENDOF
    [CHAR] 2 OF FALSE TO PASSES-OK S-PASSES SHOW ENDOF
    K-F2 OF FALSE TO PASSES-OK S-PASSES SHOW ENDOF
    [CHAR] 3 OF S-UP SHOW ENDOF          K-F3 OF S-UP SHOW ENDOF
    [CHAR] 4 OF S-SKY SHOW ENDOF         K-F4 OF S-SKY SHOW ENDOF
    [CHAR] 5 OF S-MAP SHOW ENDOF         K-F5 OF S-MAP SHOW ENDOF
    [CHAR] S OF S-PICK VISIT ENDOF
    [CHAR] G OF S-SETUP VISIT ENDOF
    [CHAR] ? OF S-HELP VISIT ENDOF       [CHAR] H OF S-HELP VISIT ENDOF
    [CHAR] T OF UTC? 0= TO UTC? SAVE-CFG TRUE TO DIRTY ENDOF
    [CHAR] N OF 0E0 TO TIME-OFFSET CHANGED ENDOF
    [CHAR] - OF -10E0 MINUTES SHIFT ENDOF
    [CHAR] + OF 10E0 MINUTES SHIFT ENDOF   [CHAR] = OF 10E0 MINUTES SHIFT ENDOF
    [CHAR] [ OF -60E0 MINUTES SHIFT ENDOF  [CHAR] ] OF 60E0 MINUTES SHIFT ENDOF
    [CHAR] * OF #SATS IF SAT-NORAD DUP FAV? IF FAV- ELSE FAV+ THEN SAVE-CFG TRUE TO UP-OLD
                TRUE TO DIRTY THEN ENDOF
    [CHAR] A OF #FAVS IF ALL? 0= TO ALL? SAVE-CFG TRUE TO UP-OLD TRUE TO DIRTY THEN ENDOF
    K-LEFT OF -1 STEP-SAT ENDOF
    K-RIGHT OF 1 STEP-SAT ENDOF
    [CHAR] Q OF TRUE TO DONE ENDOF
    K-ESC OF SCREEN S-TRACK = IF TRUE TO DONE ELSE S-TRACK SHOW THEN ENDOF
  ENDCASE ;
: SCREEN-KEY ( key -- key | 0 )
  SCREEN CASE
    S-TRACK OF TRACK-KEY ENDOF
    S-PASSES OF PASSES-KEY ENDOF
    S-DETAIL OF DETAIL-KEY ENDOF
    S-UP OF UP-KEY ENDOF
    S-PICK OF PICK-KEY ENDOF
    S-SETUP OF SETUP-KEY ENDOF
    S-HELP OF DROP BACK-TO SHOW 0 ENDOF
    S-NODATA OF NODATA-KEY ENDOF
  ENDCASE ;
: HANDLE ( key -- )  SCREEN-KEY ?DUP IF GLOBAL-KEY THEN ;

\ ================================================================ the main loop

VARIABLE TICK   VARIABLE LAST-SECOND
: STATIC ( -- )   \ draw a screen afresh
  #SATS 0= SCREEN S-SETUP <> AND SCREEN S-HELP <> AND IF S-NODATA TO SCREEN THEN
  #SATS SCREEN S-NODATA = AND IF S-TRACK TO SCREEN THEN
  BLACK FILL-SCREEN  BLACK BG !  0 TICK !
  SCREEN CASE
    S-TRACK OF TRACK-STATIC ENDOF
    S-PASSES OF PASSES-STATIC ENDOF
    S-DETAIL OF DETAIL-STATIC ENDOF
    S-UP OF UP-STATIC ENDOF
    S-SKY OF SKY-STATIC ENDOF
    S-MAP OF MAP-STATIC ENDOF
    S-PICK OF PK-STATIC ENDOF
    S-SETUP OF SETUP-STATIC ENDOF
    S-HELP OF HELP-STATIC ENDOF
    S-NODATA OF NODATA-STATIC ENDOF
  ENDCASE
  NOTE$ C@ IF NOTE$ COUNT MESSAGE 0 NOTE$ C! THEN ;
: REFRESH ( -- )   \ once a second
  SCREEN CASE
    S-TRACK OF TRACK-UPDATE ENDOF
    S-UP OF UP-DONE? IF UP-ROLL IF 2 23 CLEAR-ROWS THEN UP-ROWS THEN ENDOF
    S-SKY OF TICK @ 5 MOD 0= IF SKY-UPDATE THEN ENDOF
    S-MAP OF TICK @ 15 MOD 0= IF MAP-DRAW THEN MAP-INFO ENDOF
    S-SETUP OF SETUP-CLOCK ENDOF
  ENDCASE
  CLOCK  1 TICK +! ;
: BUSY? ( -- flag )   \ work to do between keys?
  SCREEN S-PASSES = P-DONE 0= AND  SCREEN S-UP = UP-DONE? 0= AND OR ;
: IDLE ( -- )
  SCREEN S-PASSES = IF PASSES-IDLE EXIT THEN
  SCREEN S-UP = IF UP-IDLE EXIT THEN ;
: SECOND? ( -- flag )   \ has the clock's second changed?
  CLOCK-JD FFRAC 86400E0 F* F>S DUP LAST-SECOND @ <> IF LAST-SECOND ! TRUE ELSE DROP FALSE THEN ;
: RUN ( -- )
  FALSE TO DONE  TRUE TO DIRTY
  BEGIN
    DIRTY IF FALSE TO DIRTY STATIC REFRESH THEN
    INKEY ?DUP IF HANDLE ELSE
      SECOND? IF REFRESH ELSE BUSY? IF IDLE ELSE 20 MS THEN THEN
    THEN
  DONE UNTIL ;

: START ( -- )
  BLACK FILL-SCREEN  S" SatTrack" HEADER  S" Loading..." MESSAGE
  0E0 TO TIME-OFFSET  LOAD-FREQS  LOAD-CFG
  LOAD-DATA DROP  FIRST-SAT
  QTH? IF S-TRACK ELSE S-SETUP THEN TO SCREEN  S-TRACK TO BACK-TO
  CHANGED  RUN ;

VARIABLE FDEPTH0
SET-CURRENT   \ SATTRACK goes in the word list that was current

: SATTRACK ( -- )   \ the satellite tracker
  GET-ORDER SATTRACK-WORDS SWAP 1+ SET-ORDER
  FDEPTH FDEPTH0 !  STATUS? >R  FONT@ >R  1 FONT STATUS-OFF CURSOR-OFF
  ['] START CATCH
  ['] SAVE-CFG CATCH DROP  ['] STOP-RIG CATCH DROP
  FDEPTH FDEPTH0 @ - 0 MAX 0 ?DO FDROP LOOP
  R> FONT  R> IF STATUS-ON THEN  CURSOR-ON PAGE  PREVIOUS
  DUP -28 = IF DROP 0 THEN THROW ;

PREVIOUS

\ The deep-space part of SGP4 for QO-100 and other high orbits, if there is
\ room for it (always on a Pico 2; not on a Pico, where QO-100 is then
\ worked out with the near-Earth model, a few hundredths of a degree out)
UNUSED 28000 > [IF] REQUIRE apps/lib/sdp4.fs [THEN]
