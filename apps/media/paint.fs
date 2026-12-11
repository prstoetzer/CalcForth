\ paint.fs -- Paint: draw pictures with the keyboard, and keep them as BMP
\ files.
\ The Media tile of the menu, or  INCLUDE apps/media/paint.fs  then  PAINT
\ The arrow keys move the cross (faster when held); Space uses the tool.
\ Tools: 1 pencil, 2 brush, 3 eraser, 4 line, 5 rectangle, 6 ellipse,
\ 7 fill, 8 spray, 9 text, 0 colour picker. The pencil, brush, eraser and
\ spray draw while their pen is down: Space puts it down, and up again.
\ A line, rectangle or ellipse is drawn from where Space was pressed to
\ where it is pressed again (Esc gives up); F makes rectangles and
\ ellipses filled or not. C chooses the colour, PgUp and PgDn the size of
\ the brush, eraser and spray. U undoes and R redoes (with the PicoCalc's
\ PSRAM: 20 steps). N starts again, O opens a picture (BMP, PNG, GIF or
\ JPEG), S saves a BMP file. F1 help, Esc leaves.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/browse.fs
DECIMAL

[UNDEFINED] READ-RECT [IF] .( Paint needs CalcForth 1.2.5 or later ) CR ABORT [THEN]

320 CONSTANT CW   288 CONSTANT CH                  \ the canvas, at the top of the screen
0 VALUE X   0 VALUE Y                              \ the cross
0 VALUE TOOL   0 VALUE PEN   0 VALUE FILLED   3 VALUE SIZE
BLACK VALUE INK   WHITE VALUE PAPER                \ the drawing colour, and the canvas's
0 VALUE CHANGED   -1 VALUE AX   -1 VALUE AY        \ the first point of a shape, -1 none
CREATE FILE-NAME 120 ALLOT   0 FILE-NAME C!

: TOOL$ ( n -- c-addr u )
  CASE 0 OF S" Pencil" ENDOF 1 OF S" Brush" ENDOF 2 OF S" Eraser" ENDOF 3 OF S" Line" ENDOF
    4 OF S" Rectangle" ENDOF 5 OF S" Ellipse" ENDOF 6 OF S" Fill" ENDOF 7 OF S" Spray" ENDOF
    8 OF S" Text" ENDOF S" Colour picker" ROT ENDCASE ;
: PEN-TOOL? ( -- flag )  TOOL 0 3 WITHIN TOOL 7 = OR ;   \ draws while the pen is down
: SHAPE-TOOL? ( -- flag )  TOOL 3 6 WITHIN ;

\ ---------------------------------------------------------------- undo, in PSRAM
\ The canvas is kept at each step, 184 KB a time, from 4 MB up
CW CH * 2* CONSTANT /SHOT   20 CONSTANT #SHOTS   4194304 CONSTANT SHOTS-AT
0 VALUE SHOT   0 VALUE #UNDO   0 VALUE #REDO
: HAVE-PSRAM? ( -- flag )  PSRAM-SIZE SHOTS-AT /SHOT #SHOTS * + < 0= ;
: SHOT-AT ( n -- paddr )  #SHOTS MOD /SHOT * SHOTS-AT + ;
: KEEP ( -- )   \ the canvas as it is, before a change
  HAVE-PSRAM? 0= IF EXIT THEN
  SHOT 1+ TO SHOT  SHOT SHOT-AT 0 0 CW CH SCREEN>PSRAM
  #UNDO 1+ #SHOTS 1- MIN TO #UNDO  0 TO #REDO ;
: START-HISTORY ( -- )   \ the first state
  HAVE-PSRAM? IF 0 TO SHOT  0 SHOT-AT 0 0 CW CH SCREEN>PSRAM THEN  0 TO #UNDO  0 TO #REDO ;

\ ---------------------------------------------------------------- the cross
CREATE UNDER 22 2* ALLOT   \ the pixels under it: a row of 11, a column of 11
0 VALUE SHOWN
: CROSS-ROWS ( -- )   \ what is under the cross
  UNDER X 5 - Y 11 1 READ-RECT  UNDER 22 + X Y 5 - 1 11 READ-RECT ;
: CROSS-COLOR ( -- color )   \ black on light colours, white on dark
  X Y PIXEL@ DUP 11 RSHIFT 31 AND SWAP 5 RSHIFT 63 AND 2/ + 32 > IF BLACK ELSE WHITE THEN ;
: SHOW-CROSS ( -- )
  SHOWN IF EXIT THEN  CROSS-ROWS  CROSS-COLOR COLOR
  X 5 - Y X 1- Y LINE  X 1+ Y X 5 + Y LINE  X Y 5 - X Y 1- LINE  X Y 1+ X Y 5 + LINE
  TRUE TO SHOWN ;
: CLIPPED-BLIT ( addr x y w h -- )   \ BLIT that leaves off what is outside the canvas
  {: a x y w h :}
  w 1 = IF  h 0 ?DO y I + 0 CH WITHIN IF a I 2* + x y I + 1 1 BLIT THEN LOOP  EXIT THEN
  w 0 ?DO x I + 0 CW WITHIN IF a I 2* + x I + y 1 1 BLIT THEN LOOP ;
: HIDE-CROSS ( -- )
  SHOWN 0= IF EXIT THEN
  UNDER X 5 - Y 11 1 CLIPPED-BLIT  UNDER 22 + X Y 5 - 1 11 CLIPPED-BLIT
  FALSE TO SHOWN ;

\ ---------------------------------------------------------------- the bar at the bottom
: BAR-LINE ( c-addr u row color -- )  COLOR 0 SWAP 2SWAP DARK-GRAY TEXT-BG ! 51 AT-FIELD BLACK TEXT-BG ! ;
: DRAW-BAR ( -- )
  DARK-GRAY COLOR 0 CH 320 320 CH - FILL-RECT
  INK COLOR 296 CH 3 + 20 26 FILL-RECT  LIGHT-GRAY COLOR 296 CH 3 + 20 26 RECT
  DARK-GRAY TEXT-BG !  WHITE COLOR
  0 24 <$ TOOL TOOL$ $+  PEN-TOOL? IF BL $C+ SIZE N>$ $+ THEN
    SHAPE-TOOL? TOOL 3 > AND IF FILLED IF S"  filled" ELSE S"  outline" THEN $+ THEN
    PEN-TOOL? PEN AND IF S" , pen down" $+ THEN
    AX 0< 0= IF S" , from " $+ AX N>$ $+ [CHAR] , $C+ AY N>$ $+ THEN $> 37 AT-FIELD
  LIGHT-GRAY COLOR  37 24 <$ <$ X N>$ $+ [CHAR] , $C+ Y N>$ $+ $> 11 $RIGHT $> 11 AT-FIELD
  0 25 S" 1-0 tool C colour PgUp/Dn size U R S O N F1 Esc" 48 AT-FIELD
  BLACK TEXT-BG ! ;
: BAR-ASK ( c-addr u -- c-addr' u' flag )   \ a question in the bar, the answer typed under it
  DARK-GRAY COLOR 0 CH 320 320 CH - FILL-RECT  24 YELLOW BAR-LINE
  WHITE COLOR DARK-GRAY TEXT-BG !  0 0 0 25 51 EDIT-LINE  BLACK TEXT-BG ! ;
: BAR-SAY ( c-addr u -- )   \ a message, until a key
  DARK-GRAY COLOR 0 CH 320 320 CH - FILL-RECT  24 YELLOW BAR-LINE
  S" Any key" 25 LIGHT-GRAY BAR-LINE  GETKEY DROP ;
: BAR-EDIT ( c-addr u text u -- c-addr' u' flag )   \ the same, starting from some text
  2SWAP  DARK-GRAY COLOR 0 CH 320 320 CH - FILL-RECT  24 YELLOW BAR-LINE
  WHITE COLOR DARK-GRAY TEXT-BG !  118 TO LINE-MAX  0 25 51 EDIT-LINE  0 TO LINE-MAX  BLACK TEXT-BG ! ;
: YES? ( c-addr u -- flag )  BAR-ASK IF DROP C@ >UPPER [CHAR] Y = ELSE 2DROP FALSE THEN ;

\ ---------------------------------------------------------------- drawing
: ON-CANVAS ( x y -- x' y' )  0 MAX CH 1- MIN SWAP 0 MAX CW 1- MIN SWAP ;
: DAB ( x y -- )   \ the brush or eraser at a point
  {: x y :}
  TOOL 2 = IF PAPER ELSE INK THEN COLOR
  SIZE 1 = IF x y PLOT EXIT THEN
  x y SIZE 2/ FILL-CIRCLE ;
: SPRAY ( x y -- )   \ dots around a point
  {: x y | r dx dy :}
  INK COLOR  SIZE 4 * 2 + TO r
  SIZE 4 * 6 + 0 DO
    r 2* 1+ RND r - TO dx  r 2* 1+ RND r - TO dy
    dx dx * dy dy * + r r * > 0= IF
      x dx + y dy + 2DUP 0 CH WITHIN SWAP 0 CW WITHIN AND IF PLOT ELSE 2DROP THEN THEN
  LOOP ;
: STROKE ( x0 y0 x1 y1 -- )   \ the pen's path from one place to the next
  {: x0 y0 x1 y1 | n :}
  TOOL 0= IF INK COLOR x0 y0 x1 y1 LINE EXIT THEN
  TOOL 7 = IF x1 y1 SPRAY EXIT THEN
  x1 x0 - ABS y1 y0 - ABS MAX  SIZE 4 / 1 MAX / 1 MAX TO n
  n 1+ 0 DO  x1 x0 - I * n / x0 +  y1 y0 - I * n / y0 +  DAB  LOOP ;
: PEN-AT ( -- )   \ the pen goes down here
  TOOL 0= IF INK COLOR X Y PLOT THEN
  TOOL 1 3 WITHIN IF X Y DAB THEN
  TOOL 7 = IF X Y SPRAY THEN ;
: BOX ( -- x y w h )   \ from the first point to the cross
  AX X MIN AY Y MIN  AX X - ABS 1+ AY Y - ABS 1+ ;
: SHAPE ( -- )   \ the line, rectangle or ellipse, drawn
  INK COLOR
  TOOL 3 = IF AX AY X Y LINE EXIT THEN
  TOOL 4 = IF BOX FILLED IF FILL-RECT ELSE RECT THEN EXIT THEN
  BOX {: x y w h :}  x w 2/ + y h 2/ + w 2/ h 2/ FILLED IF FILL-ELLIPSE ELSE ELLIPSE THEN ;

\ While a shape is being placed, its outline shows: the pixels under it are
\ kept, and put back when the cross moves
CREATE UNDER-SHAPE 1300 2* ALLOT   0 VALUE #UNDER   \ (x, y) pairs and colours, for the line
0 VALUE OUTLINED
: LINE-POINTS ( -- n )  AX X - ABS AY Y - ABS MAX 1+ 1200 MIN ;
: LINE-XY ( i n -- x y )  {: i n :}  n 1 = IF AX AY EXIT THEN  X AX - i * n 1- / AX +  Y AY - i * n 1- / AY + ;
: RUBBER-ON ( -- )   \ show where the shape will go
  OUTLINED IF EXIT THEN  TRUE TO OUTLINED
  TOOL 3 = IF LINE-POINTS DUP TO #UNDER 0 DO
      I #UNDER LINE-XY 2DUP PIXEL@ I 2* UNDER-SHAPE + W!  CROSS-COLOR PIXEL LOOP EXIT THEN
  BOX {: x y w h :}   \ a rectangle around it
  UNDER-SHAPE x y w 1 READ-RECT  UNDER-SHAPE w 2* + x y h + 1- w 1 READ-RECT
  UNDER-SHAPE w 4 * + x y 1 h READ-RECT  UNDER-SHAPE w 4 * h 2* + + x w + 1- y 1 h READ-RECT
  CROSS-COLOR COLOR x y w h RECT ;
: RUBBER-OFF ( -- )
  OUTLINED 0= IF EXIT THEN  FALSE TO OUTLINED
  TOOL 3 = IF #UNDER 0 DO I #UNDER LINE-XY I 2* UNDER-SHAPE + W@ PIXEL LOOP EXIT THEN
  BOX {: x y w h :}
  UNDER-SHAPE x y w 1 BLIT  UNDER-SHAPE w 2* + x y h + 1- w 1 BLIT
  UNDER-SHAPE w 4 * + x y 1 h BLIT  UNDER-SHAPE w 4 * h 2* + + x w + 1- y 1 h BLIT ;

\ ---------------------------------------------------------------- colours
CREATE SWATCHES   \ 32: the named colours, then greys and lighter ones
  BLACK , DARK-GRAY , GRAY , LIGHT-GRAY , WHITE , MAROON , RED , ORANGE ,
  BROWN , YELLOW , OLIVE , DARK-GREEN , GREEN , TEAL , CYAN , NAVY ,
  BLUE , PURPLE , MAGENTA , PINK ,
  64 64 64 RGB , 255 128 128 RGB , 255 200 120 RGB , 255 255 160 RGB ,
  160 255 160 RGB , 160 255 255 RGB , 160 200 255 RGB , 200 160 255 RGB ,
  255 160 255 RGB , 120 80 40 RGB , 255 220 180 RGB , 40 120 60 RGB ,
: SWATCH ( i -- color )  CELLS SWATCHES + @ ;
: SWATCH-XY ( i -- x y )  DUP 16 MOD 20 * SWAP 16 / 15 * CH 2 + + ;
: DRAW-SWATCH ( i chosen? -- )
  OVER SWATCH-XY {: i on x y :}
  i SWATCH COLOR x 1+ y 1+ 18 13 FILL-RECT
  on IF YELLOW ELSE DARK-GRAY THEN COLOR x y 20 15 RECT ;
: NUM ( c-addr u -- c-addr' u' n )   \ the next number in a string, 0 if none
  NEXT-TOKEN 0. 2SWAP >NUMBER 2DROP D>S ;
: CUSTOM ( -- color | -1 )   \ a colour from its red, green and blue
  S" Red, green and blue, each 0-255 (as 255 128 0):" BAR-ASK 0= IF 2DROP -1 EXIT THEN
  NUM >R NUM >R NUM >R 2DROP  R> R> R> SWAP ROT  RGB ;
: PICK-COLOR ( -- )   \ choose from the swatches in the bar
  0 32 0 DO I SWATCH INK = IF DROP I THEN LOOP {: cur :}
  DARK-GRAY COLOR 0 CH 320 320 CH - FILL-RECT
  32 0 DO I I cur = DRAW-SWATCH LOOP
  BEGIN
    GETKEY CASE
      K-LEFT OF cur FALSE DRAW-SWATCH  cur 1- 32 + 32 MOD TO cur  cur TRUE DRAW-SWATCH ENDOF
      K-RIGHT OF cur FALSE DRAW-SWATCH  cur 1+ 32 MOD TO cur  cur TRUE DRAW-SWATCH ENDOF
      K-UP OF cur FALSE DRAW-SWATCH  cur 16 + 32 MOD TO cur  cur TRUE DRAW-SWATCH ENDOF
      K-DOWN OF cur FALSE DRAW-SWATCH  cur 16 + 32 MOD TO cur  cur TRUE DRAW-SWATCH ENDOF
      K-ENTER OF cur SWATCH TO INK EXIT ENDOF
      BL OF cur SWATCH TO INK EXIT ENDOF
      [CHAR] r OF CUSTOM DUP 0< IF DROP ELSE TO INK THEN EXIT ENDOF
      [CHAR] R OF CUSTOM DUP 0< IF DROP ELSE TO INK THEN EXIT ENDOF
      K-ESC OF EXIT ENDOF
    ENDCASE
  AGAIN ;

\ ---------------------------------------------------------------- files
: DEFAULT-NAME ( -- )
  FILE-NAME C@ IF EXIT THEN
  S" /pictures" DIR-OPEN 0= IF DIR-CLOSE DROP S" /pictures/drawing.bmp" ELSE DROP S" drawing.bmp" THEN
  FILE-NAME 120 PLACE-MAX ;
: SAVE ( -- )
  DEFAULT-NAME
  S" Save as (a BMP file):" FILE-NAME COUNT BAR-EDIT 0= IF 2DROP EXIT THEN  TRIM DUP 0= IF 2DROP EXIT THEN
  FILE-NAME 120 PLACE-MAX
  0 0 CW CH FILE-NAME COUNT SAVE-BMP IF S" Could not save it" BAR-SAY EXIT THEN
  FALSE TO CHANGED ;
: OPEN ( -- )
  CHANGED IF S" Open a picture, losing this one? Y opens:" YES? 0= IF EXIT THEN THEN
  KEEP
  S" Paint: open a picture" S" /pictures" S" BMP PNG GIF JPG JPEG" BROWSE 0= IF 2DROP
    HAVE-PSRAM? IF SHOT SHOT-AT 0 0 CW CH PSRAM>SCREEN THEN EXIT THEN
  2DUP FILE-NAME 120 PLACE-MAX
  PAPER COLOR 0 0 320 320 FILL-RECT  PAPER COLOR  0 0 CW CH IMAGE-DRAW
  ?DUP IF <$ S" It could not be drawn: error " $+ N>$ $+ $> BAR-SAY THEN
  FILE-NAME COUNT S" .bmp" 2SWAP DUP 4 - 0 MAX /STRING S=I 0= IF   \ saving makes a BMP
    FILE-NAME COUNT [CHAR] . LAST-OF DUP 0< IF DROP FILE-NAME C@ THEN FILE-NAME C!
    S" .bmp" FILE-NAME +PLACE THEN
  FALSE TO CHANGED ;
: NEW ( -- )
  CHANGED IF S" Start again, losing this picture? Y does:" YES? 0= IF EXIT THEN THEN
  KEEP  PAPER COLOR 0 0 CW CH FILL-RECT  0 FILE-NAME C!  FALSE TO CHANGED ;

\ ---------------------------------------------------------------- help
: HELP ( -- )
  KEEP  S" Paint: keys" TEXT-PAGE
  S" Arrows     move the cross (faster when held)" PAGE-LINE
  S" Space      use the tool" PAGE-LINE
  S" 1 pencil  2 brush  3 eraser  4 line  5 rectangle" PAGE-LINE
  S" 6 ellipse  7 fill  8 spray  9 text  0 colour picker" PAGE-LINE
  S" " PAGE-LINE
  S" The pencil, brush, eraser and spray draw while their" PAGE-LINE
  S" pen is down: Space puts it down and lifts it. A line," PAGE-LINE
  S" rectangle or ellipse goes from where Space is pressed" PAGE-LINE
  S" to where it is pressed again; Esc gives it up." PAGE-LINE
  S" " PAGE-LINE
  S" F          filled rectangles and ellipses, or not" PAGE-LINE
  S" C          the colour (R there: red, green and blue)" PAGE-LINE
  S" PgUp PgDn  the size of the brush, eraser and spray" PAGE-LINE
  S" U R        undo, redo (with PSRAM)" PAGE-LINE
  S" N O S      new, open a picture, save as a BMP file" PAGE-LINE
  S" Esc        leave" PAGE-LINE
  WAIT-PAGE
  HAVE-PSRAM? IF SHOT SHOT-AT 0 0 CW CH PSRAM>SCREEN ELSE PAPER COLOR 0 0 CW CH FILL-RECT THEN ;

\ ---------------------------------------------------------------- the keys
0 VALUE LAST-KEY   0 VALUE LAST-AT   1 VALUE STEP
0 VALUE OLD-X   0 VALUE OLD-Y
: MOVE-BY ( dx dy key -- )   \ the cross moves, faster while the key repeats
  DUP LAST-KEY = TICKS LAST-AT - 160 < AND IF STEP 2* 16 MIN ELSE 1 THEN TO STEP
  TO LAST-KEY  TICKS TO LAST-AT
  STEP * Y + SWAP STEP * X + SWAP ON-CANVAS   ( x y )
  HIDE-CROSS RUBBER-OFF
  X TO OLD-X  Y TO OLD-Y  TO Y  TO X
  PEN-TOOL? PEN AND IF OLD-X OLD-Y X Y STROKE TRUE TO CHANGED THEN
  AX 0< 0= IF RUBBER-ON THEN
  SHOW-CROSS ;
: USE-TOOL ( -- )   \ Space
  HIDE-CROSS
  PEN-TOOL? IF PEN 0= IF KEEP PEN-AT TRUE TO CHANGED THEN  PEN 0= TO PEN  EXIT THEN
  SHAPE-TOOL? IF
    AX 0< IF X TO AX  Y TO AY  RUBBER-ON EXIT THEN
    RUBBER-OFF KEEP SHAPE  -1 TO AX -1 TO AY  TRUE TO CHANGED EXIT THEN
  TOOL 6 = IF KEEP 0 0 CW CH FLOOD-BOX INK COLOR X Y FLOOD 0 0 320 320 FLOOD-BOX TRUE TO CHANGED EXIT THEN
  TOOL 8 = IF S" The text to write here:" BAR-ASK IF
      KEEP INK COLOR X Y 2SWAP GTEXT TRUE TO CHANGED ELSE 2DROP THEN EXIT THEN
  TOOL 9 = IF X Y PIXEL@ TO INK THEN ;
: GIVE-UP ( -- )  HIDE-CROSS RUBBER-OFF -1 TO AX -1 TO AY ;
: NEW-TOOL ( n -- )  GIVE-UP FALSE TO PEN TO TOOL ;
: UNDO ( -- )
  HAVE-PSRAM? 0= IF S" Undo needs PSRAM" BAR-SAY EXIT THEN
  #UNDO 0= IF EXIT THEN  GIVE-UP
  SHOT 1- TO SHOT  #UNDO 1- TO #UNDO  #REDO 1+ TO #REDO  SHOT SHOT-AT 0 0 CW CH PSRAM>SCREEN ;
: REDO ( -- )
  HAVE-PSRAM? #REDO AND 0= IF EXIT THEN  GIVE-UP
  SHOT 1+ TO SHOT  #REDO 1- TO #REDO  #UNDO 1+ TO #UNDO  SHOT SHOT-AT 0 0 CW CH PSRAM>SCREEN ;
: PAINT-KEY ( key -- done? )
  DUP [CHAR] 0 [CHAR] 9 1+ WITHIN IF [CHAR] 0 - 9 + 10 MOD NEW-TOOL FALSE EXIT THEN
  DUP [CHAR] a [CHAR] z 1+ WITHIN IF 32 - THEN   \ letters in either case
  CASE
    [CHAR] F OF FILLED 0= TO FILLED FALSE ENDOF
    [CHAR] C OF GIVE-UP PICK-COLOR FALSE ENDOF
    [CHAR] U OF UNDO FALSE ENDOF
    [CHAR] R OF REDO FALSE ENDOF
    [CHAR] N OF GIVE-UP NEW FALSE ENDOF
    [CHAR] O OF GIVE-UP OPEN FALSE ENDOF
    [CHAR] S OF GIVE-UP SAVE FALSE ENDOF
    K-LEFT OF -1 0 K-LEFT MOVE-BY FALSE ENDOF
    K-RIGHT OF 1 0 K-RIGHT MOVE-BY FALSE ENDOF
    K-UP OF 0 -1 K-UP MOVE-BY FALSE ENDOF
    K-DOWN OF 0 1 K-DOWN MOVE-BY FALSE ENDOF
    BL OF USE-TOOL FALSE ENDOF
    K-ENTER OF USE-TOOL FALSE ENDOF
    K-PRIOR OF SIZE 1+ 12 MIN TO SIZE FALSE ENDOF
    K-NEXT OF SIZE 1- 1 MAX TO SIZE FALSE ENDOF
    K-F1 OF GIVE-UP HELP FALSE ENDOF
    K-ESC OF
      AX 0< 0= IF GIVE-UP FALSE ELSE
      PEN IF FALSE TO PEN FALSE ELSE
      CHANGED IF GIVE-UP S" Leave without saving the picture? Y leaves:" YES? ELSE TRUE THEN THEN THEN
    ENDOF
    FALSE SWAP
  ENDCASE ;
: PAINT ( -- )
  APP-SCREEN  CW 2/ TO X  CH 2/ TO Y  0 TO TOOL  FALSE TO PEN  -1 TO AX  -1 TO AY
  FALSE TO CHANGED  FALSE TO SHOWN  FALSE TO OUTLINED  0 FILE-NAME C!
  PAPER COLOR 0 0 CW CH FILL-RECT  START-HISTORY
  BEGIN
    DRAW-BAR SHOW-CROSS
    GETKEY PAINT-KEY
  UNTIL
  HIDE-CROSS END-APP-SCREEN ;
