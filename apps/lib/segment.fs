\ segment.fs -- big numbers in seven segments, for clocks and readings.
\ CalcForth apps library.   REQUIRE apps/lib/segment.fs
\
\   YELLOW COLOR  S" 12:05" 10 40 SEG-TEXT DROP     \ at x 10, y 40
\
\ SEG-W SEG-H and SEG-T set the size of a digit and the thickness of its
\ strokes; SEG-GAP the space after each character. The text can have
\ digits, - . : a space, 176 for a degree sign, and the letters
\ A b C d E F H L n o P r t U y.

REQUIRE apps/lib/util.fs
DECIMAL
: T$, ( c-addr u -- )  HERE OVER ALLOT SWAP MOVE ;

24 VALUE SEG-W   44 VALUE SEG-H   6 VALUE SEG-T   6 VALUE SEG-GAP
: SEG-SIZE ( w h t gap -- )  TO SEG-GAP TO SEG-T TO SEG-H TO SEG-W ;
\ The segments of each digit: a (top) 1, b 2, c 4, d (bottom) 8, e 16, f 32, g (middle) 64
CREATE SEGMENTS  63 C, 6 C, 91 C, 79 C, 102 C, 109 C, 125 C, 7 C, 127 C, 111 C,  ALIGN
\ and of the letters that can be shown that way
CREATE SEG-LETTERS  S" AbCdEFHLnoPrtUy" T$,  ALIGN
CREATE SEG-LMASKS  119 C, 124 C, 57 C, 94 C, 121 C, 113 C, 118 C, 56 C, 84 C, 92 C, 115 C, 80 C, 120 C, 62 C, 110 C,  ALIGN
: SEG-DRAW ( mask x y -- )   \ some segments, in the drawing colour
  {: m x y | mid l1 l2 :}
  SEG-H SEG-T - 2/ y + TO mid
  mid y - SEG-T - TO l1   y SEG-H + SEG-T - mid - SEG-T - TO l2
  m 1 AND IF x SEG-T + y SEG-W SEG-T 2* - SEG-T FILL-RECT THEN
  m 2 AND IF x SEG-W + SEG-T - y SEG-T + SEG-T l1 FILL-RECT THEN
  m 4 AND IF x SEG-W + SEG-T - mid SEG-T + SEG-T l2 FILL-RECT THEN
  m 8 AND IF x SEG-T + y SEG-H + SEG-T - SEG-W SEG-T 2* - SEG-T FILL-RECT THEN
  m 16 AND IF x mid SEG-T + SEG-T l2 FILL-RECT THEN
  m 32 AND IF x y SEG-T + SEG-T l1 FILL-RECT THEN
  m 64 AND IF x SEG-T + mid SEG-W SEG-T 2* - SEG-T FILL-RECT THEN ;
: SEG-CHAR ( char x y -- x' )   \ one character; x' is where the next goes
  {: c x y :}
  c [CHAR] 0 - 10 U< IF c [CHAR] 0 - SEGMENTS + C@ x y SEG-DRAW  x SEG-W + SEG-GAP + EXIT THEN
  c [CHAR] - = IF 64 x y SEG-DRAW  x SEG-W + SEG-GAP + EXIT THEN
  15 0 DO SEG-LETTERS I + C@ c = IF SEG-LMASKS I + C@ x y SEG-DRAW  UNLOOP x SEG-W + SEG-GAP + EXIT THEN LOOP
  c [CHAR] . = IF x y SEG-H + SEG-T - SEG-T SEG-T FILL-RECT  x SEG-T + SEG-GAP + EXIT THEN
  c [CHAR] : = IF x y SEG-H 3 / + SEG-T SEG-T FILL-RECT  x y SEG-H 2* 3 / + SEG-T SEG-T FILL-RECT
    x SEG-T + SEG-GAP + EXIT THEN
  c 176 = IF x SEG-T + y SEG-T + SEG-T CIRCLE  x SEG-T 1+ + y SEG-T + SEG-T 1- 0 MAX CIRCLE
    x SEG-T 3 * + SEG-GAP + EXIT THEN
  x SEG-W + SEG-GAP + ;
: SEG-TEXT ( c-addr u x y -- x' )   \ text from x; x' is where it ends
  {: x y :} BOUNDS ?DO I C@ x y SEG-CHAR TO x LOOP x ;
: SEG-WIDTH ( c-addr u -- pixels )   \ how wide SEG-TEXT draws it
  0 -ROT BOUNDS ?DO I C@ DUP [CHAR] . = OVER [CHAR] : = OR IF DROP SEG-T ELSE
    176 = IF SEG-T 3 * ELSE SEG-W THEN THEN + SEG-GAP + LOOP ;
