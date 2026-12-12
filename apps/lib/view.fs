\ view.fs -- reading text a screen at a time: text in memory or in a file,
\ broken into lines that fit the screen, with scrolling, headings to jump
\ between and words to find.
\ CalcForth apps library.   REQUIRE apps/lib/view.fs
\
\   S" Some long text ..." S" Title" VIEW-TEXT
\   S" notes.txt" S" Notes" VIEW-FILE
\
\ The text is in the fonts' characters (see text.fs), with line ends (10)
\ between paragraphs. A line that starts with character 1 is a heading: it
\ is drawn in yellow, and S lists the headings to jump to. VIEW-KEYS can hold
\ a word ( key -- flag ) for keys of a program's own; when it gives true the
\ viewing ends, and VIEW-BAR a word ( -- ) that draws the key bar instead.
\ The keys: Up and Down a line; PgUp, PgDn, Left, Right and
\ Space a screen; Home and End; [ and ] the headings before and after; S the
\ headings; F find; N find the next; Esc back.

REQUIRE apps/lib/text.fs
REQUIRE apps/lib/screen.fs
DECIMAL

53 CONSTANT VW   1 CONSTANT VROW   23 CONSTANT VROWS   \ the width, and rows 1 to 23

\ The text: in memory at VBASE, or in the file VFID (and then VBASE is 0)
0 VALUE VBASE   0 VALUE VFID   0 VALUE VSIZE
\ The lines: a byte for each, how far it is to the next line, and a cell
\ for every 64th line, where it starts
0 VALUE VLEN   0 VALUE VMARK   0 VALUE #VL   0 VALUE VCAP   0 VALUE VPOS
0 VALUE VTOP   0 VALUE VHIT   0 VALUE #VHIT      \ the first line shown; text found
0 VALUE VIEW-KEYS   0 VALUE VIEW-BAR   0 VALUE VLAST
CREATE VTITLE 54 ALLOT
0 VALUE VHEADS   0 VALUE #VHEADS-MAX   0 VALUE #VHEADS     \ the heading lines, in memory that grows
CREATE VWIN 1024 ALLOT   CREATE VSCREEN 1300 ALLOT   CREATE VLINE$ 60 ALLOT
CREATE VFIND$ 54 ALLOT   0 VFIND$ C!

: VFREE ( -- )   \ give back the memory of the lines
  VLEN ?DUP IF FREE DROP THEN  VMARK ?DUP IF FREE DROP THEN  VHEADS ?DUP IF FREE DROP THEN
  0 TO VLEN  0 TO VMARK  0 TO #VL  0 TO VCAP  0 TO VHEADS  0 TO #VHEADS-MAX  0 TO #VHEADS ;
: VHEAD+ ( line -- )   \ a heading's line, kept if there is memory for it
  #VHEADS #VHEADS-MAX = IF
    VHEADS IF VHEADS #VHEADS-MAX 2* CELLS RESIZE ELSE 64 CELLS ALLOCATE THEN
    IF DROP DROP EXIT THEN TO VHEADS  #VHEADS-MAX 2* 64 MAX TO #VHEADS-MAX THEN
  VHEADS #VHEADS CELLS + !  #VHEADS 1+ TO #VHEADS ;
[DEFINED] ON-FORGET [IF] ' VFREE ON-FORGET [THEN]
: VGROW ( -- flag )   \ room for more lines; false if there is no memory for it
  VCAP 0= IF
    1024 ALLOCATE IF DROP FALSE EXIT THEN TO VLEN
    16 CELLS ALLOCATE IF DROP VLEN FREE DROP 0 TO VLEN FALSE EXIT THEN TO VMARK
    1024 TO VCAP TRUE EXIT THEN
  VLEN VCAP 2* RESIZE IF DROP FALSE EXIT THEN TO VLEN
  VMARK VCAP 2* 64 / CELLS RESIZE IF DROP FALSE EXIT THEN TO VMARK
  VCAP 2* TO VCAP TRUE ;
0 VALUE VIN-HEAD   \ the lines being broken are part of a heading
: VLINE ( c-addr advance -- flag )   \ a line starts at c-addr; false when there is no room
  #VL VCAP = IF VGROW 0= IF 2DROP FALSE EXIT THEN THEN
  #VL 63 AND 0= IF VPOS VMARK #VL 6 RSHIFT CELLS + ! THEN
  OVER C@ 1 = IF TRUE TO VIN-HEAD
    #VL VHEAD+ THEN
  DUP VIN-HEAD 128 AND OR VLEN #VL + C!
  2DUP + 1- C@ 10 = IF FALSE TO VIN-HEAD THEN  NIP
  VPOS + TO VPOS  #VL 1+ TO #VL  TRUE ;
: VLEN@ ( line -- n )  VLEN + C@ 127 AND ;         \ how far to the next line
: VHEAD? ( line -- flag )  VLEN + C@ 128 AND 0<> ;  \ part of a heading?
: VSTART ( line -- offset )   \ where a line starts
  DUP 6 RSHIFT CELLS VMARK + @  SWAP DUP 63 INVERT AND ?DO I VLEN@ + LOOP ;

\ Break the text into lines
: VINDEX-TEXT ( -- )
  VBASE VSIZE BEGIN DUP WHILE
    OVER >R VW NEXT-LINE 2DROP  R@ 2 PICK R> - VLINE 0= IF 2DROP EXIT THEN
  REPEAT 2DROP ;
: VINDEX-FILE ( -- )   \ a window of the file at a time
  BEGIN VPOS VSIZE < WHILE
    VPOS 0 VFID REPOSITION-FILE IF EXIT THEN
    VWIN 1024 VFID READ-FILE IF DROP EXIT THEN
    DUP 0= IF DROP EXIT THEN
    DUP VPOS + VSIZE < 0= TO VLAST  VWIN SWAP
    BEGIN DUP VW > VLAST OR OVER 0> AND WHILE
      OVER >R VW NEXT-LINE 2DROP  R@ 2 PICK R> - VLINE 0= IF 2DROP EXIT THEN
    REPEAT 2DROP
  REPEAT ;
: VINDEX ( -- )
  VFREE 0 TO VPOS  0 TO #VHEADS  0 TO VTOP  0 TO #VHIT  FALSE TO VIN-HEAD
  VFID IF VINDEX-FILE ELSE VINDEX-TEXT THEN ;

\ ---------------------------------------------------------------- drawing

: VTRIM ( c-addr u -- c-addr u' )   \ without the line end or spaces after it
  DUP IF 2DUP + 1- C@ 10 = IF 1- THEN THEN -TRAILING ;
: VREAD ( offset u dest -- )   \ text of the file
  >R SWAP 0 VFID REPOSITION-FILE DROP  R> SWAP VFID READ-FILE 2DROP ;
: VLINE-TEXT ( line -- c-addr u )   \ the text of a line (from a file, in a buffer)
  DUP VSTART SWAP VLEN@ 58 MIN
  VFID IF 2DUP VLINE$ VREAD NIP VLINE$ SWAP ELSE SWAP VBASE + SWAP THEN VTRIM ;
0 VALUE VSRC   0 VALUE V0   0 VALUE VOFF   0 VALUE VN
: VLOAD ( -- )   \ the text of the lines on the screen: VSRC is where line VTOP is
  VTOP VSTART TO V0
  VFID 0= IF VBASE V0 + TO VSRC EXIT THEN
  0  VTOP VROWS + #VL MIN VTOP ?DO I VLEN@ + LOOP 1300 MIN
  V0 SWAP VSCREEN VREAD  VSCREEN TO VSRC ;
: VSHOW ( c-addr u row start head? -- )   \ a line, starting at an offset in the text
  {: a u row st head | c :}
  BLACK TEXT-BG !  head IF YELLOW ELSE WHITE THEN COLOR
  u IF a C@ 1 = IF a 1+ TO a u 1- TO u st 1+ TO st THEN THEN
  0 row a u VW AT-FIELD
  #VHIT IF VHIT st - TO c
    c 0 u WITHIN IF YELLOW TEXT-BG ! BLACK COLOR  c row a c + #VHIT u c - MIN AT-TEXT  BLACK TEXT-BG ! THEN
  THEN ;
: VSTATUS ( -- )   \ the title, and how far through
  $CLEAR VTITLE COUNT 46 MIN $+ 47 $PAD
  #VL VROWS > IF VTOP 100 * #VL VROWS - 1 MAX / 100 MIN N>$ 4 $RIGHT [CHAR] % $C+ THEN
  $@ TITLE-BAR ;
: VDRAW ( -- )
  VLOAD  V0 TO VOFF
  VROWS 0 ?DO
    VTOP I + #VL < IF
      VTOP I + VLEN@ TO VN
      VSRC VOFF V0 - + VN VTRIM  I VROW + VOFF  VTOP I + VHEAD?  VSHOW  VOFF VN + TO VOFF
    ELSE I VROW + DUP CLEAR-ROWS THEN
  LOOP  VSTATUS ;
: VKEYS ( -- )
  #VHEADS IF S" PgUp/PgDn  S sections  [ ] jump  F find  N next"
  ELSE S" Up/Down PgUp/PgDn Home/End  F find  N next  Esc" THEN KEY-BAR ;

\ ---------------------------------------------------------------- moving

: VMAX ( -- line )  #VL VROWS - 0 MAX ;   \ the furthest the text can go
: VGO ( line -- )  0 MAX VMAX MIN TO VTOP ;
: VHEAD-AFTER ( -- )   \ the next heading below the top
  #VHEADS 0 ?DO VHEADS I CELLS + @ DUP VTOP > IF VGO UNLOOP EXIT THEN DROP LOOP ;
: VHEAD-BEFORE ( -- )
  #VHEADS 0= IF EXIT THEN  0 #VHEADS 1- ?DO VHEADS I CELLS + @ DUP VTOP < IF VGO UNLOOP EXIT THEN DROP -1 +LOOP ;
: VHEAD-ROW ( i row -- )  >R VHEADS SWAP CELLS + @ VLINE-TEXT 1 /STRING 0 R> 2SWAP VW AT-FIELD ;
: VSECTIONS ( -- )   \ choose a heading from a list
  #VHEADS 0= IF EXIT THEN
  S" Sections" TITLE-BAR  S" Up/Down choose, Enter goes there, Esc back" KEY-BAR
  0 TO LIST-TOP  1 TO LIST-H  1 TO LIST-ROW  23 TO LIST-ROWS
  0 #VHEADS 0 ?DO VHEADS I CELLS + @ VTOP <= IF DROP I THEN LOOP
  #VHEADS SWAP ['] VHEAD-ROW LIST-PICK
  K-ENTER = IF CELLS VHEADS + @ VGO ELSE DROP THEN ;

\ Find text from an offset on: where it is
: VFIND-FROM ( offset -- offset' true | false )
  VFIND$ C@ 0= IF DROP FALSE EXIT THEN
  VFID 0= IF DUP VBASE + VSIZE 2 PICK - VFIND$ COUNT ISEARCH IF + TRUE ELSE DROP FALSE THEN EXIT THEN
  BEGIN DUP VSIZE < WHILE
    DUP 1024 VWIN VREAD
    VWIN VSIZE 2 PICK - 1024 MIN VFIND$ COUNT ISEARCH IF + TRUE EXIT THEN
    1024 VFIND$ C@ - 1 MAX +
  REPEAT DROP FALSE ;
: VLINE-OF ( offset -- line )   \ the line the offset is in
  0 #VL 1- {: o lo hi :}
  BEGIN lo hi < WHILE lo hi + 1+ 2/ DUP VSTART o > IF 1- TO hi ELSE TO lo THEN REPEAT lo ;
: VFIND-NEXT ( offset -- )
  VFIND-FROM IF DUP TO VHIT  VFIND$ C@ TO #VHIT
    VLINE-OF DUP VTOP < OVER VTOP VROWS + < 0= OR IF 2 - VGO ELSE DROP THEN
  ELSE 0 TO #VHIT  VDRAW  S" Not found -- any key" NOTE-BAR GETKEY DROP THEN ;
: VFIND ( -- )
  S" Find:" ASK-LINE IF DUP IF VFIND$ 54 PLACE-MAX VTOP VSTART VFIND-NEXT EXIT THEN THEN 2DROP ;
: VAGAIN ( -- )   \ the next one
  #VHIT IF VHIT 1+ ELSE VTOP VSTART THEN VFIND-NEXT ;

\ ---------------------------------------------------------------- viewing

: VLOOP ( -- )
  BEGIN
    VDRAW  VIEW-BAR ?DUP IF EXECUTE ELSE VKEYS THEN
    VPOS VSIZE < VTOP VMAX = AND IF S" The rest of the text did not fit in memory" NOTE-BAR THEN
    GETKEY CASE
      K-UP OF VTOP 1- VGO ENDOF
      K-DOWN OF VTOP 1+ VGO ENDOF
      K-PRIOR OF VTOP VROWS 1- - VGO ENDOF
      K-LEFT OF VTOP VROWS 1- - VGO ENDOF
      K-NEXT OF VTOP VROWS 1- + VGO ENDOF
      K-RIGHT OF VTOP VROWS 1- + VGO ENDOF
      BL OF VTOP VROWS 1- + VGO ENDOF
      K-HOME OF 0 VGO ENDOF
      K-END OF VMAX VGO ENDOF
      [CHAR] ] OF VHEAD-AFTER ENDOF
      [CHAR] [ OF VHEAD-BEFORE ENDOF
      [CHAR] s OF VSECTIONS ENDOF   [CHAR] S OF VSECTIONS ENDOF
      [CHAR] f OF VFIND ENDOF       [CHAR] F OF VFIND ENDOF   [CHAR] / OF VFIND ENDOF
      [CHAR] n OF VAGAIN ENDOF      [CHAR] N OF VAGAIN ENDOF
      K-ESC OF EXIT ENDOF
      VIEW-KEYS IF DUP VIEW-KEYS EXECUTE IF DROP EXIT THEN THEN
    ENDCASE
  AGAIN ;
: VIEW-TEXT ( c-addr u title-addr u -- )   \ read text in memory
  VTITLE 54 PLACE-MAX  TO VSIZE TO VBASE  0 TO VFID
  VINDEX VLOOP VFREE ;
: VIEW-FILE ( name-addr u title-addr u -- )   \ read a text file
  VTITLE 54 PLACE-MAX  R/O OPEN-FILE IF DROP S" Could not open the file" NOTE-BAR GETKEY DROP EXIT THEN
  TO VFID  VFID FILE-SIZE 2DROP TO VSIZE  0 TO VBASE
  VINDEX VLOOP VFREE  VFID CLOSE-FILE DROP  0 TO VFID ;
