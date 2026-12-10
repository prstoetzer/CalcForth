\ lander.fs -- Lander: bring the ship down onto the yellow pad, upright
\ and slowly, before the fuel runs out. Up fires the engine (hold it),
\ Left and Right turn the ship, Esc stops. Each landing makes the next one
\ harder.
\ A CalcForth game: GAMES, or  INCLUDE apps/games/lander.fs  then  LANDER

REQUIRE apps/lib/game.fs
DECIMAL

41 CONSTANT POINTS   8 CONSTANT STEP-PX    \ the ground: a height every 8 pixels
CREATE GROUND POINTS CELLS ALLOT
0 VALUE PAD-AT      \ the first ground point of the pad (it is 5 steps wide)
FVALUES SX SY VX VY GRAV FUEL           \ the ship: position, speed (pixels a second)
0 VALUE ANGLE    \ degrees from upright, + to the right
0 VALUE BURST    \ frames of thrust left from a key press (without key-down reports)
0 VALUE LEVEL  0 VALUE SCORE  0 VALUE THRUST  12 VALUE FLAME
0.03E0 FCONSTANT DT                     \ seconds a frame

: GROUND@ ( i -- y )  CELLS GROUND + @ ;
: NEW-GROUND ( -- )   \ hills, and a flat pad 5 steps wide from point PAD-AT
  POINTS 7 - RND 1+ TO PAD-AT
  150 RND 140 +  POINTS 0 DO
    I PAD-AT PAD-AT 6 + WITHIN 0= IF 61 RND 30 - + 120 MAX 305 MIN THEN
    DUP I CELLS GROUND + !
  LOOP DROP ;
: GROUND-AT ( x -- y )   \ the ground's height under x
  0 MAX 319 MIN STEP-PX /MOD  DUP GROUND@ SWAP 1+ GROUND@ OVER -  ROT * STEP-PX / + ;
: DRAW-GROUND ( -- )
  GRAY COLOR  POINTS 1- 0 DO I STEP-PX * I GROUND@ I 1+ STEP-PX * I 1+ GROUND@ LINE LOOP
  YELLOW COLOR PAD-AT STEP-PX * PAD-AT GROUND@ 5 STEP-PX * 3 FILL-RECT ;

\ The ship, turned by ANGLE: points relative to its centre
FVALUES CA SA
: TURNED ( dx dy -- x y )   \ a point of the ship on the screen
  S>F S>F                                  ( F: dy dx )
  FOVER FOVER CA F* FSWAP SA F* F- SX F+ F>S
  SA F* FSWAP CA F* F+ SY F+ F>S ;
: SHIP ( color -- )
  COLOR  ANGLE S>F DEG>RAD FSINCOS TO CA TO SA
  0 -8 TURNED  -6 5 TURNED  6 5 TURNED  TRIANGLE
  -5 5 TURNED -8 9 TURNED LINE   5 5 TURNED 8 9 TURNED LINE
  THRUST IF COLOR@ BLACK = 0= IF ORANGE COLOR THEN  -3 6 TURNED 3 6 TURNED 0 FLAME TURNED TRIANGLE THEN ;

: GAUGE ( x c-addr u n -- x' )   \ a reading on the top line
  >R 2 PICK 2 2SWAP GTEXT  R> N>$ 2 PICK 30 + 2 2SWAP GTEXT  60 + ;
: HUD ( -- )
  BLACK COLOR 0 0 320 26 FILL-RECT
  WHITE COLOR  4 S" Fuel" FUEL F>S GAUGE
  VX FABS 15E0 F> IF RED ELSE WHITE THEN COLOR  S" X" VX F>S GAUGE
  VY 30E0 F> IF RED ELSE WHITE THEN COLOR  S" Y" VY F>S GAUGE
  WHITE COLOR  S" Alt" SX F>S GROUND-AT SY F>S - 9 - 0 MAX GAUGE DROP
  LIGHT-GRAY COLOR $CLEAR S" Level " $+ LEVEL N>$ $+ S"   Score " $+ SCORE N>$ $+
  S"   Best " $+ S" lander" HIGH@ N>$ $+  4 14 $@ GTEXT ;

: NEW-FLIGHT ( -- )
  BLACK FILL-SCREEN NEW-GROUND DRAW-GROUND
  160E0 TO SX  40E0 TO SY  20 RND 10 - S>F TO VX  0E0 TO VY  0 TO ANGLE
  1000E0 LEVEL 60 * S>F F- 400E0 FMAX TO FUEL
  20E0 LEVEL S>F 2E0 F* F+ TO GRAV  0 TO BURST
  HUD WHITE SHIP ;
: STEER ( -- flag )   \ false to stop
  K-UP KEY-DOWN? BURST 0> OR FUEL F0> AND TO THRUST
  BURST IF BURST 1- TO BURST THEN
  K-LEFT KEY-DOWN? IF ANGLE 3 - -90 MAX TO ANGLE THEN
  K-RIGHT KEY-DOWN? IF ANGLE 3 + 90 MIN TO ANGLE THEN
  INKEY CASE
    K-ESC OF FALSE EXIT ENDOF
    K-UP OF K-UP KEY-DOWN? 0= IF 8 TO BURST THEN ENDOF
    K-LEFT OF K-LEFT KEY-DOWN? 0= IF ANGLE 15 - -90 MAX TO ANGLE THEN ENDOF
    K-RIGHT OF K-RIGHT KEY-DOWN? 0= IF ANGLE 15 + 90 MIN TO ANGLE THEN ENDOF
  ENDCASE TRUE ;
: FLY ( -- )
  THRUST IF
    ANGLE S>F DEG>RAD FSINCOS 60E0 F* DT F* VY FSWAP F- TO VY  60E0 F* DT F* VX F+ TO VX
    FUEL 2E0 F- 0E0 FMAX TO FUEL
  THEN
  GRAV DT F* VY F+ TO VY
  VX DT F* SX F+ 6E0 FMAX 314E0 FMIN TO SX  VY DT F* SY F+ 30E0 FMAX TO SY ;
: DOWN? ( -- flag )  SX F>S GROUND-AT SY F>S 9 + <= ;   \ has it reached the ground?
: SAFE? ( -- flag )   \ upright and slow, on the pad
  SX F>S STEP-PX / PAD-AT PAD-AT 5 + WITHIN
  SX F>S 6 - STEP-PX / PAD-AT PAD-AT 5 + WITHIN AND
  SX F>S 6 + STEP-PX / PAD-AT PAD-AT 5 + WITHIN AND
  VX FABS 15E0 F< AND  VY 30E0 F< AND  ANGLE ABS 8 < AND ;
: CRASH ( -- )
  20 0 DO I 2 MOD IF RED ELSE ORANGE THEN COLOR SX F>S SY F>S I 2 * 2 + FILL-CIRCLE 30 MS LOOP ;
\ One flight: 1 landed, 0 crashed, -1 stopped
: FLIGHT ( -- n )
  NEW-FLIGHT FRAME-START
  BEGIN
    BLACK SHIP
    STEER 0= IF -1 EXIT THEN
    FLY  4 RND 12 + TO FLAME  DOWN? 0=
  WHILE
    WHITE SHIP HUD  30 FRAME
  REPEAT
  SX F>S GROUND-AT 9 - S>F TO SY  FALSE TO THRUST  WHITE SHIP HUD
  SAFE? IF 1 ELSE CRASH 0 THEN ;
: ONE-GAME ( -- flag )   \ true to play again
  0 TO SCORE  1 TO LEVEL
  BEGIN FLIGHT DUP 1 = WHILE
    DROP  50 LEVEL * FUEL F>S 2/ + SCORE + TO SCORE  HUD
    S" Landed!" MESSAGE  LEVEL 1+ TO LEVEL
  REPEAT
  0< IF FALSE EXIT THEN
  500 MS SCORE S" lander" GAME-OVER ;
: LANDER ( -- )  APP-SCREEN  BEGIN ONE-GAME 0= UNTIL  END-APP-SCREEN ;
