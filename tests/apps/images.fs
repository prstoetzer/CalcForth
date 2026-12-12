\ images.fs -- checks of the picture words (image.c) on a host build:
\ IMAGE-SIZE and IMAGE-DRAW on made-up pictures in each format
\ (tests/apps/data/squares.*: 32 x 16, red, green, blue and white squares),
\ IMAGE-PART, JPEG-DRAW, INFLATE, READ-RECT, FLOOD, SAVE-BMP and copying
\ the screen to PSRAM and back.
\ From the repository root:   tests/apps/run.sh build/host32/calcforth
\ (SCRATCH names a folder for the files it writes)

REQUIRE apps/lib/require.fs
INCLUDE tests/apps/harness.fs
REQUIRE apps/lib/util.fs
[UNDEFINED] SCRATCH [IF] CREATE SCRATCH 100 ALLOT  S" /tmp" SCRATCH PLACE [THEN]
DECIMAL

: RGB@ ( x y -- r g b )   \ a pixel's colour, as 0-255 parts
  PIXEL@ DUP 11 RSHIFT 31 AND 255 31 */  OVER 5 RSHIFT 63 AND 255 63 */  ROT 31 AND 255 31 */ ;
: NEAR? ( r g b r2 g2 b2 tolerance -- flag )
  {: r g b r2 g2 b2 t :}  r r2 - ABS t <  g g2 - ABS t < AND  b b2 - ABS t < AND ;
: SQUARES? ( x y scale tolerance -- flag )   \ the four squares, drawn at x y, scale pixels a picture pixel
  {: x y s t :}
  x 4 s * + y 8 s * + RGB@ 255 0 0 t NEAR?
  x 12 s * + y 8 s * + RGB@ 0 255 0 t NEAR? AND
  x 20 s * + y 8 s * + RGB@ 0 0 255 t NEAR? AND
  x 28 s * + y 8 s * + RGB@ 255 255 255 t NEAR? AND ;

\ ---------------------------------------------------------------- the formats
: FILE$ ( c-addr u -- c-addr' u' )  <$ S" tests/apps/data/squares." $+ $+ $> ;
: DRAWN? ( c-addr u tolerance -- flag )   \ drawn at its own size at 10 20
  >R  BLACK FILL-SCREEN BLACK COLOR  FILE$ 10 20 32 16 IMAGE-DRAW 0=  10 20 1 R> SQUARES? AND ;
S" png" 12 DRAWN? S" a PNG" CHECK
S" gif" 12 DRAWN? S" a GIF" CHECK
S" bmp" 12 DRAWN? S" a BMP" CHECK
S" jpg" 40 DRAWN? S" a JPEG" CHECK
S" png" FILE$ IMAGE-SIZE 0= ROT 32 = AND SWAP 16 = AND S" IMAGE-SIZE" CHECK
S" tests/apps/data/words.txt" IMAGE-SIZE -331 = NIP NIP S" not a picture: ior -331" CHECK
S" no-such-picture.png" IMAGE-SIZE -38 = NIP NIP S" a file that is not there" CHECK

\ damaged pictures are refused, not drawn by dividing by zero or reading past a row
: REFUSED? ( c-addr u -- flag )  2DUP 0 0 320 320 IMAGE-DRAW -331 =  -ROT IMAGE-SIZE -331 = NIP NIP AND ;
S" tests/apps/data/damaged/bad-depth-0.png" REFUSED? S" a PNG with the bit depth 0" CHECK
S" tests/apps/data/damaged/bad-depth-133.png" REFUSED? S" a PNG with the bit depth 133" CHECK
S" tests/apps/data/damaged/bad-depth-3.png" REFUSED? S" a PNG with the bit depth 3" CHECK
S" tests/apps/data/damaged/no-frame.jpg" 0 0 320 320 IMAGE-DRAW -331 = S" a JPEG scan with no frame before it" CHECK
S" tests/apps/data/damaged/no-tables.jpg" 0 0 320 320 IMAGE-DRAW DUP 0= SWAP -331 = OR S" a JPEG scan naming a component wrongly" CHECK

\ scaled to fit: 32 x 16 in a box 128 x 128 is 128 x 64, in the middle
BLACK FILL-SCREEN  S" png" FILE$ 0 0 128 128 IMAGE-DRAW DROP
0 32 4 12 SQUARES? S" scaled up four times, in the middle of the box" CHECK
0 20 RGB@ 0 0 0 4 NEAR? S" ... and the box above it left alone" CHECK
\ scaled down: in a box 16 x 16 it is 16 x 8, each pixel the average of four
BLACK FILL-SCREEN  S" bmp" FILE$ 100 100 16 16 IMAGE-DRAW DROP
102 108 RGB@ 255 0 0 12 NEAR?  110 108 RGB@ 0 0 255 12 NEAR? AND S" scaled down by two" CHECK
\ IMAGE-PART: the green and blue squares only, 16 x 16, into a box 64 x 64
BLACK FILL-SCREEN  8 0 16 16 IMAGE-PART  S" png" FILE$ 0 0 64 64 IMAGE-DRAW DROP
16 32 RGB@ 0 255 0 12 NEAR?  48 32 RGB@ 0 0 255 12 NEAR? AND S" IMAGE-PART" CHECK
BLACK FILL-SCREEN  S" png" FILE$ 0 0 64 64 IMAGE-DRAW DROP
8 24 RGB@ 255 0 0 12 NEAR? S" ... for one IMAGE-DRAW only" CHECK

\ ---------------------------------------------------------------- JPEG in memory
CREATE JBUF 1024 ALLOT
: LOAD-JPEG ( -- u )
  S" jpg" FILE$ R/O BIN OPEN-FILE THROW >R  JBUF 1024 R@ READ-FILE THROW  R> CLOSE-FILE THROW ;
LOAD-JPEG CONSTANT JLEN
JBUF JLEN JPEG-SIZE 0= ROT 32 = AND SWAP 16 = AND S" JPEG-SIZE" CHECK
BLACK FILL-SCREEN  JBUF JLEN 200 50 JPEG-DRAW 0=  200 50 1 40 SQUARES? AND S" JPEG-DRAW" CHECK
JBUF 100 200 50 JPEG-DRAW 0= 0= S" a JPEG cut short gives an ior" CHECK

\ ---------------------------------------------------------------- INFLATE
CREATE OUT-NAME 120 ALLOT  SCRATCH COUNT OUT-NAME PLACE  S" /words.out" OUT-NAME +PLACE
CREATE WANT 5000 ALLOT   CREATE GOT 5000 ALLOT
: SLURP ( c-addr u buf -- u )  >R R/O BIN OPEN-FILE THROW  DUP R> 5000 ROT READ-FILE THROW  SWAP CLOSE-FILE THROW ;
: INFLATED ( -- ior )
  S" tests/apps/data/words.deflate" R/O BIN OPEN-FILE THROW
  OUT-NAME COUNT W/O BIN CREATE-FILE THROW
  2DUP INFLATE >R  CLOSE-FILE DROP CLOSE-FILE DROP R> ;
INFLATED 0= S" INFLATE" CHECK
: SAME? ( -- flag )  S" tests/apps/data/words.txt" WANT SLURP  OUT-NAME COUNT GOT SLURP
  2DUP = >R  >R WANT SWAP R> GOT SWAP COMPARE 0= R> AND ;
SAME? S" ... gives the text it was made from" CHECK
OUT-NAME COUNT DELETE-FILE DROP

\ ---------------------------------------------------------------- reading the screen
CREATE PIXELS 64 ALLOT
BLACK FILL-SCREEN  RED COLOR 10 10 4 4 FILL-RECT
PIXELS 9 10 4 2 READ-RECT
PIXELS W@ BLACK =  PIXELS 2 + W@ RED = AND  PIXELS 8 + 2 + W@ RED = AND S" READ-RECT" CHECK
\ FLOOD: a ring's inside, not its outside
BLACK FILL-SCREEN  WHITE COLOR 160 160 40 CIRCLE  GREEN COLOR 160 160 FLOOD
160 160 PIXEL@ GREEN =  160 130 PIXEL@ GREEN = AND  10 10 PIXEL@ BLACK = AND S" FLOOD fills inside a ring" CHECK
160 200 PIXEL@ WHITE = S" ... and not over it" CHECK
BLACK FILL-SCREEN  0 0 50 50 FLOOD-BOX  BLUE COLOR 10 10 FLOOD  0 0 320 320 FLOOD-BOX
49 49 PIXEL@ BLUE =  50 50 PIXEL@ BLACK = AND S" FLOOD-BOX keeps it in" CHECK
\ SAVE-BMP, and drawing it again
CREATE BMP-NAME 120 ALLOT  SCRATCH COUNT BMP-NAME PLACE  S" /saved.bmp" BMP-NAME +PLACE
BLACK FILL-SCREEN  S" png" FILE$ 0 0 32 16 IMAGE-DRAW DROP
0 0 32 16 BMP-NAME COUNT SAVE-BMP 0= S" SAVE-BMP" CHECK
BLACK FILL-SCREEN  BMP-NAME COUNT 40 40 32 16 IMAGE-DRAW 0= 40 40 1 12 SQUARES? AND S" ... a BMP that draws again" CHECK
BMP-NAME COUNT DELETE-FILE DROP
\ the screen to PSRAM and back
BLACK FILL-SCREEN  S" png" FILE$ 0 0 32 16 IMAGE-DRAW DROP
1000 0 0 32 16 SCREEN>PSRAM  BLACK FILL-SCREEN  1000 100 120 32 16 PSRAM>SCREEN
100 120 1 12 SQUARES? S" SCREEN>PSRAM and PSRAM>SCREEN" CHECK

\ ---------------------------------------------------------------- summary
CR .( image checks: ) #PASSED @ . .( passed, ) #FAILED @ . .( failed) CR
DEPTH 0= FDEPTH 0= AND 0= [IF] .( FAIL: stacks not empty ) .S F.S CR [THEN]
