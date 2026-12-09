\ clock.fs -- an analog clock
\ CalcForth example.   INCLUDE clock.fs   then  CLOCK   (any key stops)
\ Set the clock first, e.g.   0 30 14 8 12 2026 SET-TIME
\ ( sec min hour day month year -- ).  The time survives REBOOT but not
\ a power cycle: the PicoCalc has no battery-backed clock.

DECIMAL
160 CONSTANT CX   166 CONSTANT CY   140 CONSTANT RADIUS

\ A point len pixels from the centre, angle in degrees clockwise from 12.
: POLAR ( len deg -- x y )
  S>F 90E0 F- DEG>RAD FSINCOS          ( len   F: sin cos )
  DUP S>F F* F>S CX +                  ( len x  F: sin )
  SWAP S>F F* F>S CY + ;

: NUMBERS ( -- )
  WHITE COLOR
  13 1 DO
    RADIUS 26 - I 30 * POLAR  6 -  SWAP I 9 > IF 6 ELSE 3 THEN - SWAP
    I 0 <# #S #> GTEXT
  LOOP ;

: FACE ( -- )
  PAGE CURSOR-OFF
  DARK-GRAY COLOR  CX CY RADIUS 6 + FILL-CIRCLE
  BLACK COLOR      CX CY RADIUS FILL-CIRCLE
  60 0 DO
    I 5 MOD IF GRAY COLOR RADIUS 5 - ELSE WHITE COLOR RADIUS 12 - THEN
    I 6 * POLAR  RADIUS I 6 * POLAR  LINE
  LOOP NUMBERS ;

\ A hand is a thin triangle: the tip, and two base points beside the centre.
: HAND ( len width deg color -- )
  COLOR {: len w a :}
  len a POLAR  w a 90 + POLAR  w a 90 - POLAR  FILL-TRIANGLE ;

0 VALUE AH   0 VALUE AM   0 VALUE AS        \ hand angles
: HANDS ( hour-color minute-color second-color -- )
  >R >R >R
  70 6 AH R> HAND
  108 4 AM R> HAND
  R> COLOR  CX CY  116 AS POLAR LINE ;

: SET-ANGLES ( sec min hour -- )
  12 MOD 30 * OVER 2/ + TO AH
  6 * OVER 10 / + TO AM
  6 * TO AS ;

: .DIGITAL ( sec min hour -- )
  >R >R  0 <# # # [CHAR] : HOLD 2DROP      \ seconds
  R> 0 # # [CHAR] : HOLD 2DROP             \ minutes
  R> 0 # # #>                              \ hours
  >R >R  YELLOW COLOR 4 12 R> R> BLACK GTEXT-BG ;

: TICK ( -- )
  BLACK BLACK BLACK HANDS               \ rub out the old hands
  NUMBERS
  TIME&DATE 2DROP DROP                  ( sec min hour )
  3DUP .DIGITAL  SET-ANGLES
  LIGHT-GRAY WHITE RED HANDS
  YELLOW COLOR CX CY 4 FILL-CIRCLE ;

: CLOCK ( -- )
  FACE -1
  BEGIN
    TIME&DATE 2DROP 2DROP DROP          ( last sec )
    2DUP <> IF NIP TICK ELSE DROP THEN
    50 MS KEY?
  UNTIL DROP KEY DROP  CURSOR-ON PAGE ;

CR .( Type CLOCK to start it; any key stops it.) CR
