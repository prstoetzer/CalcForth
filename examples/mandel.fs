\ mandel.fs -- the Mandelbrot set in 12-bit fixed point
\ CalcForth example.   INCLUDE mandel.fs   then any key returns.
\ Change STEP to 1 for full resolution (slower) or 4 for a quick look.

DECIMAL
2 VALUE STEP           \ pixel block size
48 CONSTANT DEPTH      \ maximum iterations
8 CONSTANT TOP         \ first screen row below the status bar

\ One point: c = cr + i*ci, both scaled by 4096.  Returns the
\ number of iterations before |z| > 2, or DEPTH.
: ITER ( cr ci -- n )
  {: cr ci | zr zi n :}
  BEGIN
    zr DUP * 12 ARSHIFT   zi DUP * 12 ARSHIFT   ( zr^2 zi^2 )
    2DUP + 16384 <  n DEPTH <  AND
  WHILE
    - cr +   zr zi * 11 ARSHIFT ci +  TO zi  TO zr
    n 1+ TO n
  REPEAT 2DROP n ;

\ A smooth palette, worked out once in floating point:
\   r = 9u t^3   g = 15 u^2 t^2   b = 8.5 u^3 t    where u = 1 - t
FVARIABLE PT   FVARIABLE PU
: >BYTE ( F: r -- ) ( -- n )  255E0 F* F>S 0 MAX 255 MIN ;
: SMOOTH ( n -- color )
  S>F DEPTH S>F F/  FDUP PT F!  1E0 FSWAP F- PU F!
  9E0   PU F@ F*  PT F@ FDUP FDUP F* F* F*  >BYTE
  15E0  PU F@ FDUP F* F*  PT F@ FDUP F* F*  >BYTE
  8.5E0 PU F@ FDUP FDUP F* F* F*  PT F@ F*  >BYTE
  RGB ;
CREATE PALETTE  DEPTH CELLS ALLOT
: MAKE-PALETTE ( -- )  DEPTH 0 DO  I SMOOTH  PALETTE I CELLS + !  LOOP ;
MAKE-PALETTE

: SHADE ( n -- color )
  DUP DEPTH = IF DROP BLACK ELSE CELLS PALETTE + @ THEN ;

\ Map screen x,y to the complex plane: x in -2.2..0.8, y in -1.5..1.5
: >CR ( x -- cr ) 12288 320 */ 9011 - ;
: >CI ( y -- ci ) TOP - 12288 312 */ 6144 - ;

: MANDEL ( -- )
  PAGE CURSOR-OFF
  320 TOP DO
    320 0 DO
      I >CR J >CI ITER SHADE COLOR
      I J STEP STEP FILL-RECT
    STEP +LOOP
  STEP +LOOP
  KEY DROP CURSOR-ON PAGE ;

MANDEL
