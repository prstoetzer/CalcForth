\ turtle.fs -- turtle graphics with a fractal tree and a Koch snowflake
\ CalcForth example.   INCLUDE turtle.fs   then try:  TREE-DEMO  SNOW-DEMO

DECIMAL
FVARIABLE TX   FVARIABLE TY   FVARIABLE HEADING   VARIABLE PEN

: HOME ( -- )  160E0 TX F!  170E0 TY F!  -90E0 HEADING F!  PEN ON ;
: GOTO ( x y -- )  S>F TY F!  S>F TX F! ;
: PENUP ( -- )  PEN OFF ;
: PENDOWN ( -- )  PEN ON ;
: RIGHT ( deg -- )  S>F HEADING F@ F+ HEADING F! ;
: LEFT ( deg -- )  NEGATE RIGHT ;

\ Move forward n pixels, drawing a line if the pen is down.
: FORWARD ( n -- )
  S>F  HEADING F@ DEG>RAD FSINCOS        ( F: n sin cos )
  FROT FTUCK F*  TX F@ F+                ( F: sin n x' )
  FROT FROT F*   TY F@ F+                ( F: x' y' )
  PEN @ IF  TX F@ F>S TY F@ F>S  FOVER F>S FDUP F>S  LINE  THEN
  TY F! TX F! ;
: BACK ( n -- )  NEGATE FORWARD ;

\ A binary tree: each branch is 3/4 the length of its parent.
: BRANCH ( len depth -- )
  DUP 0= IF 2DROP EXIT THEN
  DUP 6 > IF BROWN ELSE GREEN THEN COLOR
  OVER FORWARD
  25 LEFT   OVER 3 4 */ OVER 1- RECURSE
  50 RIGHT  OVER 3 4 */ OVER 1- RECURSE
  25 LEFT   DROP PENUP BACK PENDOWN ;

: TREE-DEMO ( -- )
  PAGE CURSOR-OFF HOME  160 310 GOTO  72 10 BRANCH
  KEY DROP CURSOR-ON PAGE ;

\ The Koch curve, then three of them make a snowflake.
: KOCH ( len depth -- )
  DUP 0= IF DROP FORWARD EXIT THEN
  1- SWAP 3 / SWAP
  2DUP RECURSE  60 LEFT  2DUP RECURSE  120 RIGHT
  2DUP RECURSE  60 LEFT  RECURSE ;

: SNOW-DEMO ( -- )
  PAGE CURSOR-OFF HOME  39 96 GOTO  0E0 HEADING F!
  CYAN COLOR  3 0 DO  243 4 KOCH  120 RIGHT  LOOP
  KEY DROP CURSOR-ON PAGE ;

CR .( Turtle loaded: TREE-DEMO  SNOW-DEMO  or drive it yourself:)
CR .(   HOME 100 FORWARD 90 RIGHT 50 FORWARD ...) CR
