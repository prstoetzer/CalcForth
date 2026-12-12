\ settings.fs -- Settings: the processor's speed, the screen and its light,
\ sound, the serial ports, the time zone and the clock, starting with the
\ menu, Wi-Fi, files and updates (apps/settings/files.fs), and what the
\ PicoCalc has.  Most of them are CalcForth's
\ OPTION settings, kept across power-off (OPTION LIST shows them at the
\ prompt); the others are the clock, autoexec.fs and Wi-Fi's own file.
\ The Settings tile of the menu, or  INCLUDE apps/settings/settings.fs  then  SETTINGS
\
\ Up and Down choose a setting, Left and Right change it, Enter changes it
\ or opens it, D puts back the standard value, Esc leaves (and keeps them).

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/autostart.fs
DECIMAL

[UNDEFINED] ," [IF]
: ," ( "text<quote>" -- )  [CHAR] " PARSE DUP C, HERE SWAP DUP ALLOT MOVE ;
[THEN]
: NTH$ ( addr i -- c-addr u )  0 ?DO COUNT + LOOP COUNT ;   \ in a list of counted strings

\ ---------------------------------------------------------------- the settings
19 CONSTANT #ITEMS
CREATE ITEM-ROWS  2 C, 3 C, 4 C, 5 C, 6 C, 7 C, 8 C, 9 C, 10 C,  12 C, 13 C, 14 C, 15 C,  17 C, 18 C, 19 C,  21 C, 22 C, 23 C,
: ITEM-ROW ( i -- row )  ITEM-ROWS + C@ ;
CREATE LABELS
  ," Processor speed" ," Screen bus" ," Font" ," Text colour" ," Background"
  ," Screen light" ," Keyboard light" ," Screen off after" ," Status line"
  ," Volume" ," Serial port (USB-C)" ," Serial speed" ," USB serial port"
  ," Time zone" ," Date and time" ," Start with the menu"
  ," Wi-Fi" ," Files and updates" ," About this PicoCalc"
CREATE HINTS
  ," Faster runs programs sooner, using more battery"
  ," How fast pictures go to the screen"
  ," The size of the letters at the prompt"
  ," The colour of the text at the prompt"
  ," The colour behind the text at the prompt"
  ," How bright the screen is"
  ," How bright the keys are"
  ," Saves the battery: a key lights the screen again"
  ," The time and the battery's charge at the top"
  ," How loud beeps, tunes, music and games are"
  ," The console, copied to the USB-C port"
  ," Set the computer's terminal to the same"
  ," The console, copied to the Pico's own USB port"
  ," Left and Right go through them; Enter lists them"
  ," Enter sets the clock (Wi-Fi sets it by itself)"
  ," Or at the prompt, as CalcForth starts"
  ," Enter chooses a network; it is kept for next time"
  ," Updates, file sharing and transfers, the USB drive"
  ," Enter shows the firmware, memory, card and battery"
\ the OPTION behind each of the first 13
CREATE OPT-NAMES
  ," CPU-SPEED" ," LCD-SPEED" ," FONT" ," INK" ," PAPER" ," BACKLIGHT" ," KBD-BACKLIGHT"
  ," SCREEN-OFF" ," STATUS-BAR" ," VOLUME" ," SERIAL" ," BAUD" ," USB"
: OPT-NAME ( i -- c-addr u )  OPT-NAMES SWAP NTH$ ;
: OPTION? ( i -- flag )  13 < ;
CREATE COLOUR-NAMES
  ," black" ," red" ," green" ," yellow" ," blue" ," magenta" ," cyan" ," light grey"
  ," grey" ," bright red" ," bright green" ," bright yellow" ," bright blue" ," bright magenta" ," bright cyan" ," white"

\ the values to step through
CREATE SPEEDS  48 , 64 , 100 , 125 , 133 , 150 , 200 , 225 , 250 ,
CREATE BUSES   20000 , 25000 , 31250 , 37500 , 50000 , 62500 , 75000 ,
CREATE LIGHTS  -1 , 16 , 32 , 48 , 64 , 80 , 96 , 112 , 128 , 144 , 160 , 176 , 192 , 208 , 224 , 240 , 255 ,
CREATE KLIGHTS -1 , 0 , 16 , 32 , 48 , 64 , 80 , 96 , 112 , 128 , 144 , 160 , 176 , 192 , 208 , 224 , 240 , 255 ,
CREATE DARKS   0 , 1 , 2 , 5 , 10 , 15 , 30 , 60 ,
CREATE BAUDS   9600 , 19200 , 38400 , 57600 , 115200 , 230400 , 460800 , 921600 ,
: NEAREST ( v table n -- i )   \ the entry that is v, or the first above it, or the last
  {: v t n :}  n 0 ?DO  t I CELLS + @ v < 0= IF I UNLOOP EXIT THEN  LOOP  n 1- ;
: STEPPED ( v table n dir -- v' )   \ the next entry along, one way or the other
  {: v t n d | i :}
  v t n NEAREST TO i
  t i CELLS + @ v <> d 0< AND IF i 1- ELSE i d + THEN  0 MAX n 1- MIN  CELLS t + @ ;

\ FONT and STATUS-BAR change the console, so they wait until Settings ends
VARIABLE NEW-FONT   VARIABLE NEW-STATUS
0 VALUE CUR
[DEFINED] CPU-MHZ [IF] : RUNNING ( -- mhz ) CPU-MHZ ; [ELSE] : RUNNING ( -- 0 ) 0 ; [THEN]

: VAL ( i -- v )
  DUP 2 = IF DROP NEW-FONT @ EXIT THEN
  DUP 8 = IF DROP NEW-STATUS @ EXIT THEN
  OPT-NAME OPTION@ ;
: VAL! ( v i -- )   \ a value Settings offers is one OPTION takes; a refusal changes nothing
  DUP 2 = IF DROP NEW-FONT ! EXIT THEN
  DUP 8 = IF DROP NEW-STATUS ! EXIT THEN
  OPT-NAME ['] OPTION! CATCH IF DROP 2DROP THEN ;
: STANDARD? ( i -- flag )  DUP VAL SWAP OPT-NAME OPTION-DEFAULT = ;

\ ---------------------------------------------------------------- showing them
: ON$+ ( flag -- )  IF S" on" ELSE S" off" THEN $+ ;
: MHZ$+ ( khz -- )   \ 62500 as 62.5 MHz, 31250 as 31.25
  1000 /MOD N>$ $+  ?DUP IF [CHAR] . $C+  DUP 100 MOD IF 10 / 2 N>$0 ELSE 100 / N>$ THEN $+ THEN
  S"  MHz" $+ ;
: DATE$+ ( -- )   \ the local date and time
  TIME&DATE {: s m h d mo y :}
  y N>$ $+ [CHAR] - $C+ mo 2 N>$0 $+ [CHAR] - $C+ d 2 N>$0 $+ BL $C+
  h 2 N>$0 $+ [CHAR] : $C+ m 2 N>$0 $+ ;
[DEFINED] IP-ADDRESS [IF]   \ (web.fs pretends to have WIFI-STATUS where there is no Wi-Fi)
: IP$+ ( ip -- )  4 0 DO DUP 24 I 8 * - RSHIFT 255 AND N>$ $+ I 3 < IF [CHAR] . $C+ THEN LOOP DROP ;
: WIFI$+ ( -- )
  WIFI-STATUS CASE
    3 OF S" connected, " $+ IP-ADDRESS IP$+ ENDOF
    2 OF S" waiting for an address" $+ ENDOF
    1 OF S" joining a network" $+ ENDOF
    0 OF S" not connected" $+ ENDOF
    -2 OF S" the network is not there" $+ ENDOF
    -3 OF S" the password was refused" $+ ENDOF
    S" could not connect" $+
  ENDCASE ;
[ELSE]
: WIFI$+ ( -- )  S" needs a Pico 2 W" $+ ;
[THEN]

: VALUE$ ( i -- c-addr u )   \ the setting as text
  $CLEAR  DUP OPTION? IF DUP VAL ELSE 0 THEN {: i v :}
  i CASE
    0 OF v N>$ $+ S"  MHz" $+
         RUNNING DUP v <> AND IF S" , after a restart" $+ ELSE i STANDARD? IF S"  (standard)" $+ THEN THEN ENDOF
    1 OF v MHZ$+  i STANDARD? IF S"  (standard)" $+ THEN ENDOF
    2 OF v CASE 0 OF S" small: 64 columns" ENDOF 1 OF S" standard: 53 columns" ENDOF
           S" large: 40 columns" ROT ENDCASE $+ ENDOF
    3 OF S"    " $+ COLOUR-NAMES v NTH$ $+ ENDOF
    4 OF S"    " $+ COLOUR-NAMES v NTH$ $+ ENDOF
    5 OF v 0< IF S" as the keyboard keeps it" $+ ELSE S"             " $+ v N>$ $+ THEN ENDOF
    6 OF v 0< IF S" as the keyboard keeps it" $+ ELSE S"             " $+ v N>$ $+ THEN ENDOF
    7 OF v 0= IF S" never" $+ ELSE v N>$ $+ v 1 = IF S"  minute" ELSE S"  minutes" THEN $+ THEN ENDOF
    8 OF v ON$+ ENDOF
    9 OF S"             " $+ v N>$ $+ ENDOF
    10 OF v ON$+ ENDOF
    11 OF v N>$ $+ S"  baud" $+ ENDOF
    12 OF v ON$+ ENDOF
    13 OF S" TZ" OPTION$@ DUP IF $+ ELSE 2DROP S" none: UTC" $+ THEN ENDOF
    14 OF CLOCK-SET? IF DATE$+ ELSE S" not set" $+ THEN ENDOF
    15 OF AUTOSTART? IF S" yes" ELSE S" no" THEN $+ ENDOF
    16 OF WIFI$+ ENDOF
    17 OF S" Enter" $+ ENDOF
    18 OF S" Enter" $+ ENDOF
  ENDCASE  $@ ;

22 CONSTANT VCOL   \ where values start
: BAR ( v most row sel -- )   \ how much, as a bar 64 pixels wide
  {: v most row sel :}
  sel IF BLACK ELSE GRAY THEN COLOR  VCOL 6 * row 12 * 2 + 66 8 RECT
  sel IF NAVY ELSE CYAN THEN COLOR  VCOL 6 * 1+ row 12 * 3 + v 0 MAX 64 most */ 6 FILL-RECT ;
: SWATCH ( index row -- )   \ a colour of the console's
  {: c row :}
  c PALETTE@ COLOR  VCOL 6 * row 12 * 2 + 12 8 FILL-RECT
  GRAY COLOR  VCOL 6 * row 12 * 2 + 12 8 RECT ;
: DRAW-ITEM ( i -- )
  {: i | row sel :}
  i ITEM-ROW TO row  i CUR = TO sel
  sel HILITE
  $CLEAR BL $C+ LABELS i NTH$ $+  0 row VCOL $AT-FIELD
  VCOL row i VALUE$ 53 VCOL - AT-FIELD
  i CASE
    3 OF i VAL row SWATCH ENDOF
    4 OF i VAL row SWATCH ENDOF
    5 OF i VAL DUP 0< 0= IF 255 row sel BAR ELSE DROP THEN ENDOF
    6 OF i VAL DUP 0< 0= IF 255 row sel BAR ELSE DROP THEN ENDOF
    9 OF i VAL 100 row sel BAR ENDOF
  ENDCASE
  BLACK TEXT-BG ! ;
: HEADING ( row c-addr u -- )  {: row a u :}  BLACK TEXT-BG ! YELLOW COLOR  0 row a u AT-TEXT ;
: DRAW-HINT ( -- )
  24 24 CLEAR-ROWS  BLACK TEXT-BG ! GRAY COLOR  1 24 HINTS CUR NTH$ AT-TEXT ;
: DRAW-ALL ( -- )
  BLACK FILL-SCREEN  S" Settings" TITLE-BAR
  1 S" Processor and screen" HEADING  11 S" Sound and serial ports" HEADING
  16 S" Time and start-up" HEADING  20 S" More" HEADING
  #ITEMS 0 DO I DRAW-ITEM LOOP  DRAW-HINT
  S" Arrows choose and change, Enter, D standard, Esc" KEY-BAR ;
: MOVE-TO ( i -- )  CUR SWAP TO CUR  DRAW-ITEM CUR DRAW-ITEM DRAW-HINT ;

\ ---------------------------------------------------------------- changing them
: OTHER-COLOUR ( v dir other -- v' )   \ the next colour along that is not the other one
  {: v d o :}  v d + 15 AND  DUP o = IF d + 15 AND THEN ;
: ZONES ( -- n )  0 BEGIN DUP TZ-NAME NIP WHILE 1+ REPEAT ;
: SAME? ( c-addr u c-addr2 u2 -- flag )  {: a u b v :}  u v = IF a u b v PREFIX? ELSE FALSE THEN ;   \ in either case
: ZONE# ( -- i )   \ the zone in use in the list of names, or -1
  S" TZ" OPTION$@ {: a u :}
  ZONES 0 ?DO I TZ-NAME a u SAME? IF I UNLOOP EXIT THEN LOOP -1 ;
: SET-ZONE ( c-addr u -- flag )  S" TZ" ['] OPTION$! CATCH IF 2DROP 2DROP FALSE ELSE TRUE THEN ;
: CHANGE ( dir -- )   \ Left or Right
  CUR {: d i :}
  i CASE
    0 OF i VAL SPEEDS 9 d STEPPED i VAL! ENDOF
    1 OF i VAL BUSES 7 d STEPPED i VAL! ENDOF
    2 OF i VAL d + 0 MAX 2 MIN i VAL! ENDOF
    3 OF i VAL d 4 VAL OTHER-COLOUR i VAL! ENDOF
    4 OF i VAL d 3 VAL OTHER-COLOUR i VAL! ENDOF
    5 OF i VAL LIGHTS 17 d STEPPED i VAL! ENDOF
    6 OF i VAL KLIGHTS 18 d STEPPED i VAL! ENDOF
    7 OF i VAL DARKS 8 d STEPPED i VAL! ENDOF
    9 OF i VAL d 5 * + 0 MAX 100 MIN i VAL!  BEEP ENDOF
    11 OF i VAL BAUDS 8 d STEPPED i VAL! ENDOF
    13 OF ZONE# d + ZONES + ZONES MOD TZ-NAME SET-ZONE DROP ENDOF
    15 OF AUTOSTART? 0= SET-AUTOSTART IF S" Could not change autoexec.fs -- any key" NOTE-BAR GETKEY DROP DRAW-ALL THEN ENDOF
    i 8 = i 10 = OR i 12 = OR IF i VAL 0= i VAL! THEN
  ENDCASE
  i DRAW-ITEM ;
: STANDARD ( -- )   \ D: the standard value
  CUR OPTION? IF CUR OPT-NAME OPTION-DEFAULT CUR VAL!  CUR DRAW-ITEM THEN
  CUR 13 = IF 0 0 SET-ZONE DROP  CUR DRAW-ITEM THEN ;

\ the time zone from a list of names, or a rule typed
: ZONE-THING ( i row -- )
  {: i row :}  0 row  i ZONES = IF S" A rule of your own (POSIX TZ)..." ELSE i TZ-NAME THEN 53 AT-FIELD ;
: TYPE-RULE ( -- )
  S" A rule such as EST5EDT,M3.2.0,M11.1.0" S" TZ" OPTION$@ 63 ASK-EDIT 0= IF 2DROP EXIT THEN
  SET-ZONE 0= IF S" CalcForth cannot read that rule -- any key" NOTE-BAR GETKEY DROP THEN ;
: PICK-ZONE ( -- )
  BLACK FILL-SCREEN  S" Time zone" TITLE-BAR  S" Up/Down, Enter chooses, Esc back" KEY-BAR
  1 TO LIST-ROW  23 TO LIST-ROWS  0 TO LIST-TOP
  ZONES 1+  ZONE# 0 MAX  ['] ZONE-THING LIST-PICK  {: i k :}
  k K-ENTER = IF i ZONES = IF TYPE-RULE ELSE i TZ-NAME SET-ZONE DROP THEN THEN
  DRAW-ALL ;

\ the clock, typed as 2026-12-11 14:05
CREATE NUMS 6 CELLS ALLOT   VARIABLE #NUMS
: NUM, ( n -- )  #NUMS @ 6 < IF NUMS #NUMS @ CELLS + !  1 #NUMS +! ELSE DROP THEN ;
: GET-NUMBERS ( c-addr u -- )   \ the numbers in a line, into NUMS
  0 #NUMS !  {: a u | n in :}
  u 0 ?DO
    a I + C@ DUP [CHAR] 0 [CHAR] 9 1+ WITHIN
    IF [CHAR] 0 - n 10 * + TO n  TRUE TO in
    ELSE DROP in IF n NUM, THEN  0 TO n  FALSE TO in THEN
  LOOP  in IF n NUM, THEN ;
: NUM ( i -- n )  CELLS NUMS + @ ;
: SET-CLOCK ( -- )
  S" Date and time, as 2026-12-11 14:05 (local time)" $CLEAR DATE$+ $@ 20 ASK-EDIT 0= IF 2DROP DRAW-ALL EXIT THEN
  GET-NUMBERS
  #NUMS @ 5 =  1 NUM 1 13 WITHIN AND  2 NUM 1 32 WITHIN AND  3 NUM 24 < AND  4 NUM 60 < AND
  0 NUM 2000 2100 WITHIN AND
  IF 0 4 NUM 3 NUM 2 NUM 1 NUM 0 NUM SET-TIME
  ELSE S" Not a date and time I can read -- any key" NOTE-BAR GETKEY DROP THEN
  DRAW-ALL ;

\ pages at the prompt's console: Wi-Fi, and what the PicoCalc has
: CONSOLE-PAGE ( xt -- )
  PAGE CURSOR-ON  CATCH DROP  CURSOR-OFF
  CR ." Any key: back to Settings"  GETKEY DROP  DRAW-ALL ;
: ABOUT ( -- )
  .VERSION
  [DEFINED] CPU-MHZ [IF] ." Processor: " CPU-MHZ . ." MHz" CR [THEN]
  .FREE  .PSRAM  ['] DF CATCH IF ." No SD card" CR THEN
  BATTERY DUP 0< IF DROP ELSE ." Battery: " 0 .R ." %" CHARGING? IF ."  and charging" THEN CR THEN
  BIOS-VERSION DUP 0> IF ." Keyboard BIOS " 10 /MOD 0 .R [CHAR] . EMIT . CR ELSE DROP THEN
  [DEFINED] .WIFI [IF] CR .WIFI [THEN] ;
: ENTER ( -- )
  CUR CASE
    13 OF PICK-ZONE ENDOF
    14 OF SET-CLOCK ENDOF
    16 OF [DEFINED] WIFI-SETUP [IF] ['] WIFI-SETUP CONSOLE-PAGE [THEN] ENDOF
    17 OF S" apps/settings/files.fs" INCLUDED  DRAW-ALL ENDOF
    18 OF ['] ABOUT CONSOLE-PAGE ENDOF
    1 CHANGE
  ENDCASE ;

\ ---------------------------------------------------------------- leaving
: RESTART? ( -- flag )   \ a new processor speed: restart now?
  RUNNING DUP 0= IF EXIT THEN  0 VAL = IF FALSE EXIT THEN
  $CLEAR S" Restart now at " $+ 0 VAL N>$ $+ S"  MHz? Y or N" $+ $@ NOTE-BAR
  GETKEY DUP [CHAR] Y = SWAP [CHAR] y = OR ;
: LEAVE-SETTINGS ( -- )
  NEW-FONT @ OLD-FONT !  NEW-STATUS @ OLD-STATUS !   \ what the console gets back
  RESTART? >R
  END-APP-SCREEN
  NEW-FONT @ S" FONT" OPTION!  NEW-STATUS @ S" STATUS-BAR" OPTION!
  ['] SAVE-OPTIONS CATCH IF ." Settings: the options could not be saved" CR THEN
  R> IF REBOOT THEN ;

: SETTINGS ( -- )
  S" FONT" OPTION@ NEW-FONT !  S" STATUS-BAR" OPTION@ NEW-STATUS !  0 TO CUR
  APP-SCREEN DRAW-ALL
  BEGIN GETKEY
    CASE
      K-UP OF CUR 1- #ITEMS + #ITEMS MOD MOVE-TO ENDOF
      K-DOWN OF CUR 1+ #ITEMS MOD MOVE-TO ENDOF
      K-LEFT OF -1 CHANGE ENDOF
      K-RIGHT OF 1 CHANGE ENDOF
      K-ENTER OF ENTER ENDOF
      [CHAR] D OF STANDARD ENDOF
      [CHAR] d OF STANDARD ENDOF
      K-ESC OF LEAVE-SETTINGS EXIT ENDOF
    ENDCASE
  AGAIN ;
