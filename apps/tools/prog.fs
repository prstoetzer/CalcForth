\ prog.fs -- a programmer's calculator, RPN as on the HP-16C: whole numbers
\ of 1 to 64 bits, unsigned or two's complement, in hex, decimal, octal or
\ binary, with every base, the bits, the character and the IEEE float of X
\ in view.
\ A CalcForth tool: TOOLS, or  INCLUDE apps/tools/prog.fs  then  PROG
\
\ Values are kept as doubles (two cells), so 64-bit words work on the
\ Pico's 32-bit cells.

REQUIRE apps/lib/eng.fs
REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/ucd.fs
DECIMAL

\ ---------------------------------------------------------------- double-cell bits

CELL 8 * CONSTANT CBITS
: DAND ( d1 d2 -- d )  ROT AND >R AND R> ;
: DOR ( d1 d2 -- d )   ROT OR >R OR R> ;
: DXOR ( d1 d2 -- d )  ROT XOR >R XOR R> ;
: DINV ( d -- d' )  INVERT SWAP INVERT SWAP ;
: DLSHIFT ( d n -- d' )
  {: lo hi n :}
  n 0= IF lo hi EXIT THEN  n CBITS 2* < 0= IF 0 0 EXIT THEN
  n CBITS < 0= IF 0 lo n CBITS - LSHIFT EXIT THEN
  lo n LSHIFT  hi n LSHIFT lo CBITS n - RSHIFT OR ;
: DRSHIFT ( d n -- d' )   \ logical
  {: lo hi n :}
  n 0= IF lo hi EXIT THEN  n CBITS 2* < 0= IF 0 0 EXIT THEN
  n CBITS < 0= IF hi n CBITS - RSHIFT 0 EXIT THEN
  lo n RSHIFT hi CBITS n - LSHIFT OR  hi n RSHIFT ;
: DBIT ( n -- d )  1 0 ROT DLSHIFT ;
: DBIT? ( d n -- flag )  DBIT DAND OR 0<> ;

\ ---------------------------------------------------------------- the word

64 VALUE WSIZE      \ bits in a word, 1 to 64
TRUE VALUE SIGNED?  \ two's complement, else unsigned
16 VALUE RADIX      \ the base shown and typed
0 VALUE CARRY       \ set by + and - when the result did not fit
0 0 2VALUE WMASK
: SET-WSIZE ( n -- )  1 64 CLAMP TO WSIZE  WSIZE DBIT -1 -1 D+ TO WMASK ;
64 SET-WSIZE
: MASK ( d -- d' )  WMASK DAND ;
: NEG? ( d -- flag )  SIGNED? IF WSIZE 1- DBIT? ELSE 2DROP FALSE THEN ;
: SEXT ( d -- d' )   \ sign-extended to the whole double, when negative
  2DUP NEG? IF WMASK DINV DOR THEN ;
: DNEG ( d -- d' )  DNEGATE MASK ;
: SEXT-SIGN ( d -- d' )   \ sign-extended from the word's top bit, whatever the mode
  2DUP WSIZE 1- DBIT? IF WMASK DINV DOR THEN ;

\ ---------------------------------------------------------------- the stack

16 CONSTANT MAXD
CREATE STK MAXD 2* CELLS ALLOT   0 VALUE SD   0 0 2VALUE LASTX
: SLOT ( i -- addr )  2* CELLS STK + ;
: PUSH ( d -- )
  SD MAXD = IF STK CELL 2* + STK MAXD 1- 2* CELLS MOVE SD 1- TO SD THEN   \ full: lose the oldest
  MASK SD SLOT 2!  SD 1+ TO SD ;
: POP ( -- d )  SD 0= IF -4 THROW THEN  SD 1- TO SD  SD SLOT 2@ ;
: PEEK ( i -- d )  SD 1- SWAP - SLOT 2@ ;   \ 0 is X
: 2ARGS ( -- dy dx )  SD 2 < IF -4 THROW THEN  POP 2DUP TO LASTX POP 2SWAP ;
: 1ARG ( -- dx )  POP 2DUP TO LASTX ;

\ ---------------------------------------------------------------- arithmetic

: DU>= ( ud1 ud2 -- flag )  DU< 0= ;
\ Unsigned division of two words, by shifting and subtracting
: UDIV ( ud1 ud2 -- urem uquot )
  {: nl nh dl dh | rl rh ql qh c :}
  dl dh OR 0= IF -10 THROW THEN
  WSIZE 0 DO
    rl rh WSIZE 1- DBIT? TO c                     \ the bit about to be shifted out
    rl rh 1 DLSHIFT  nl nh WSIZE 1- I - DBIT? IF 1 0 DOR THEN MASK TO rh TO rl
    c rl rh dl dh DU>= OR IF
      rl rh dl dh D- MASK TO rh TO rl  ql qh WSIZE 1- I - DBIT DOR TO qh TO ql THEN
  LOOP
  rl rh ql qh ;
: DABS-W ( d -- d' )  2DUP NEG? IF DNEG THEN ;
: SDIV ( d1 d2 -- rem quot )   \ signed: the quotient rounded toward 0
  2OVER NEG? >R  2DUP NEG? R@ XOR >R
  DABS-W 2SWAP DABS-W 2SWAP UDIV
  R> IF DNEG THEN  2SWAP R> IF DNEG THEN 2SWAP ;
: WDIV ( d1 d2 -- rem quot )  SIGNED? IF SDIV ELSE UDIV THEN ;
: DMUL ( d1 d2 -- d )   \ the low part of the product
  {: al ah bl bh :}  al bl UM*  al bh * ah bl * + + ;
: ROT-LEFT ( d n -- d' )   \ within the word
  WSIZE MOD DUP 0= IF DROP EXIT THEN
  >R 2DUP R@ DLSHIFT 2SWAP WSIZE R> - DRSHIFT DOR MASK ;
: BITS-SET ( d -- n )
  0 -ROT BEGIN 2DUP OR WHILE 2DUP 1 0 DAND OR IF ROT 1+ -ROT THEN 1 DRSHIFT REPEAT 2DROP ;
: LEADING ( d -- n )   \ zeros above the highest bit set, within the word
  0 WSIZE 1- DO 2DUP I DBIT? IF 2DROP WSIZE 1- I - UNLOOP EXIT THEN -1 +LOOP 2DROP WSIZE ;
: TRAILING ( d -- n )   \ zeros below the lowest bit set
  WSIZE 0 DO 2DUP I DBIT? IF 2DROP I UNLOOP EXIT THEN LOOP 2DROP WSIZE ;
: REVERSE ( d -- d' )   \ the bits back to front, within the word
  0 0 WSIZE 0 DO 2OVER I DBIT? IF WSIZE 1- I - DBIT DOR THEN LOOP 2SWAP 2DROP ;
: SWAP-BYTES ( d -- d' )   \ the whole bytes of the word in the other order
  0 0  WSIZE 8 / 0 DO 2OVER I 8 * DRSHIFT 255 0 DAND  WSIZE 8 / 1- I - 8 * DLSHIFT DOR LOOP
  2SWAP 2DROP ;
: SHIFT-N ( -- d n )  2ARGS DROP 0 WSIZE CLAMP ;   \ y, and a count from x

\ ---------------------------------------------------------------- floats

CREATE FBUF 16 ALLOT
: >FLOAT-BITS ( F: r -- ) ( -- d true | false )   \ the IEEE bits of r, for 32 or 64-bit words
  FBUF 16 ERASE
  WSIZE 32 = IF FBUF SF!  FBUF @ $FFFFFFFF AND 0 TRUE EXIT THEN
  WSIZE 64 = IF FBUF DF!  FBUF @ FBUF CELL+ @ TRUE EXIT THEN
  FDROP FALSE ;
: FLOAT-BITS> ( d -- flag ) ( F: -- r | )   \ the float that a 32 or 64-bit word holds
  FBUF 16 ERASE  SWAP FBUF ! FBUF CELL+ !
  WSIZE 32 = IF FBUF SF@ TRUE EXIT THEN
  WSIZE 64 = IF FBUF DF@ TRUE EXIT THEN  FALSE ;

\ ---------------------------------------------------------------- the words

WORDLIST CONSTANT PROG-WORDS
GET-CURRENT PROG-WORDS SET-CURRENT
: + 2ARGS 2OVER 2OVER D+ MASK 2DUP 2>R 2SWAP 2DROP 2SWAP DU< 0<> TO CARRY 2R> PUSH ;
: - 2ARGS 2OVER 2OVER DU< 0<> TO CARRY D- PUSH ;
: * 2ARGS DMUL PUSH ;
: / 2ARGS WDIV PUSH 2DROP ;
: mod 2ARGS WDIV 2DROP PUSH ;   : % 2ARGS WDIV 2DROP PUSH ;
: neg 1ARG DNEG PUSH ;   : abs 1ARG DABS-W PUSH ;
: and 2ARGS DAND PUSH ;   : & 2ARGS DAND PUSH ;   : or 2ARGS DOR PUSH ;   : | 2ARGS DOR PUSH ;
: xor 2ARGS DXOR PUSH ;   : ^ 2ARGS DXOR PUSH ;   : not 1ARG DINV PUSH ;   : ~ 1ARG DINV PUSH ;
: << SHIFT-N {: lo hi n :}  lo hi WSIZE n - DRSHIFT OR 0<> n 0<> AND TO CARRY  lo hi n DLSHIFT PUSH ;
: >> SHIFT-N DRSHIFT PUSH ;
: asr SHIFT-N {: lo hi n :}   \ the sign bit fills in from the top
  lo hi WSIZE 1- DBIT?  lo hi n DRSHIFT  ROT IF WMASK n DRSHIFT DINV DOR THEN PUSH ;
: rol SHIFT-N ROT-LEFT PUSH ;   : ror SHIFT-N WSIZE SWAP - ROT-LEFT PUSH ;
: sbit SHIFT-N DBIT DOR PUSH ;   : cbit SHIFT-N DBIT DINV DAND PUSH ;   : tbit SHIFT-N DBIT DXOR PUSH ;
: bit? SHIFT-N DBIT? 1 AND 0 PUSH ;
: #b 1ARG BITS-SET 0 PUSH ;   : clz 1ARG LEADING 0 PUSH ;   : ctz 1ARG TRAILING 0 PUSH ;
: brev 1ARG REVERSE PUSH ;   : bswap 1ARG SWAP-BYTES PUSH ;
: mask 1ARG DROP 0 WSIZE CLAMP DBIT -1 -1 D+ PUSH ;                     \ x low bits set
: maskl 1ARG DROP 0 WSIZE CLAMP WSIZE SWAP - DBIT -1 -1 D+ DINV PUSH ;  \ x high bits set
: dup SD 0= IF -4 THROW THEN 0 PEEK PUSH ;   : drop 1ARG 2DROP ;
: swap 2ARGS PUSH PUSH ;   : over 2ARGS 2OVER PUSH PUSH PUSH ;
: rot SD 3 < IF -4 THROW THEN POP POP POP 2SWAP 2>R 2SWAP 2R> PUSH PUSH PUSH ;
: clr 0 TO SD ;   : lastx LASTX PUSH ;
: min 2ARGS 2OVER 2OVER SIGNED? IF SEXT 2SWAP SEXT 2SWAP D< ELSE DU< THEN
      IF 2DROP ELSE 2SWAP 2DROP THEN PUSH ;
: max 2ARGS 2OVER 2OVER SIGNED? IF SEXT 2SWAP SEXT 2SWAP D< ELSE DU< THEN
      IF 2SWAP THEN 2DROP PUSH ;
: hex 16 TO RADIX ;   : dec 10 TO RADIX ;   : oct 8 TO RADIX ;   : bin 2 TO RADIX ;
: w8 8 SET-WSIZE ;   : w16 16 SET-WSIZE ;   : w32 32 SET-WSIZE ;   : w64 64 SET-WSIZE ;
: ws 1ARG DROP SET-WSIZE ;
: signed TRUE TO SIGNED? ;   : unsigned FALSE TO SIGNED? ;
SET-CURRENT

\ Numbers: digits in the base shown, or after a base: 0x or $ hex, 0b or %
\ binary, 0o or & octal, # or 0d decimal; - before them for minus; 'c for
\ a character's code; a number with a point for its IEEE bits
: PREFIX ( c-addr u -- c-addr' u' base )
  DUP 2 > IF OVER 2 S" 0x" COMPARE 0= IF 2 /STRING 16 EXIT THEN
             OVER 2 S" 0b" COMPARE 0= IF 2 /STRING 2 EXIT THEN
             OVER 2 S" 0o" COMPARE 0= IF 2 /STRING 8 EXIT THEN
             OVER 2 S" 0d" COMPARE 0= IF 2 /STRING 10 EXIT THEN THEN
  DUP 1 > IF OVER C@ CASE [CHAR] $ OF 1 /STRING 16 EXIT ENDOF [CHAR] % OF 1 /STRING 2 EXIT ENDOF
                          [CHAR] & OF 1 /STRING 8 EXIT ENDOF [CHAR] # OF 1 /STRING 10 EXIT ENDOF ENDCASE THEN
  RADIX ;
: HAS-POINT? ( c-addr u -- flag )  FALSE -ROT BOUNDS ?DO I C@ [CHAR] . = OR LOOP ;
: >WORD ( c-addr u -- d true | false )
  DUP 0= IF 2DROP FALSE EXIT THEN
  OVER C@ [CHAR] ' = OVER 1 > AND IF 1 /STRING UTF8@ DROP DUP 0< IF DROP FALSE ELSE 0 TRUE THEN EXIT THEN
  2DUP HAS-POINT? IF >FLOAT 0= IF FALSE EXIT THEN >FLOAT-BITS EXIT THEN
  OVER C@ [CHAR] - = DUP >R IF 1 /STRING THEN
  PREFIX  >R  DUP 1 > IF OVER C@ [CHAR] - = IF 1 /STRING R> R> INVERT >R >R THEN THEN  R>
  BASE @ >R BASE !  0 0 2SWAP >NUMBER  R> BASE !
  NIP IF 2DROP R> DROP FALSE EXIT THEN
  R> IF DNEGATE THEN MASK TRUE ;
: PROG-TOKEN ( c-addr u -- )
  2DUP PROG-WORDS SEARCH-WORDLIST IF NIP NIP EXECUTE EXIT THEN
  2DUP >WORD IF 2SWAP 2DROP PUSH EXIT THEN
  2DROP -13 THROW ;
: PROG-LINE ( c-addr u -- )  BEGIN NEXT-TOKEN DUP WHILE PROG-TOKEN REPEAT 2DROP 2DROP ;

\ ---------------------------------------------------------------- numbers as text

: DIGITS-IN ( base -- n )   \ digits for a whole word
  CASE 16 OF WSIZE 3 + 4 / ENDOF 8 OF WSIZE 2 + 3 / ENDOF 2 OF WSIZE ENDOF >R 1 R> ENDCASE ;
: GROUP4 ( c-addr u -- )   \ add digits with a space between each group of four, from the right
  {: a u :}  u 0 ?DO a I + C@ $C+  u I - 1- DUP 4 MOD 0= SWAP 0<> AND IF BL $C+ THEN LOOP ;
: UNUM$ ( ud base digits -- c-addr u )   \ with at least this many digits
  BASE @ >R SWAP BASE !  >R <# R> 0 ?DO # LOOP BEGIN 2DUP OR WHILE # REPEAT #>  R> BASE ! ;
: (NUM) ( d base -- )   \ add a word in a base: grouped in hex, octal and binary; signed in decimal
  DUP 10 = IF DROP 2DUP NEG? IF [CHAR] - $C+ DNEG THEN 10 1 UNUM$ $+ EXIT THEN
  DUP DIGITS-IN UNUM$ GROUP4 ;
: BASE-NAME ( base -- c-addr u )
  CASE 16 OF S" hex" ENDOF 10 OF S" dec" ENDOF 8 OF S" oct" ENDOF 2 OF S" bin" ENDOF >R S" ?" R> ENDCASE ;
: $SCI ( F: r -- )   \ a float with 10 significant digits
  FDUP FDUP F= 0= IF FDROP S" nan" $+ EXIT THEN
  FDUP FDUP F- F0= 0= IF F0< IF S" -inf" ELSE S" inf" THEN $+ EXIT THEN
  FDUP F0= IF FDROP [CHAR] 0 $C+ EXIT THEN
  FDUP F0< IF [CHAR] - $C+ FABS THEN
  FDUP 1E-4 F< FDUP 1E10 F< 0= OR IF
    FDUP FLOG FLOOR F>S DUP >R NEGATE DUP 2/ DUP S>F FALOG F* - S>F FALOG F*
    FDUP 10E0 F< 0= IF 10E0 F/ R> 1+ >R THEN
    $CUR @ >R 9 F>$ $+ R> $TRIM0  [CHAR] E $C+ R> N>$ $+
  ELSE
    FDUP FLOG FLOOR F>S 1+ 0 MAX 10 SWAP - 0 MAX  $CUR @ >R F>$ $+ R> $TRIM0
  THEN ;

\ ---------------------------------------------------------------- the screen

0 VALUE BITPOS     \ the bit chosen in the binary view, for Space to flip
CREATE IN-LINE 54 ALLOT   0 VALUE #IN
CREATE LAST-LINE 54 ALLOT   0 LAST-LINE C!
CREATE MSG 54 ALLOT   0 MSG C!
0 0 2VALUE XV       \ X, while it is drawn
CREATE ONE 1 ALLOT

: PROG-TITLE ( -- )
  $CLEAR S" Programmer's calc" $+ 28 $PAD
  WSIZE N>$ $+ S" -bit " $+ SIGNED? IF S" signed " ELSE S" unsigned " THEN $+ RADIX BASE-NAME $+
  CARRY IF S"  C" $+ THEN  $@ TITLE-BAR ;
: STACK-ROW ( i -- )   \ stack level i, 0 being X, on row 5-i
  DUP 5 SWAP - {: i row :}
  $CLEAR i 1+ N>$ $+ [CHAR] : $C+
  i SD < IF
    i PEEK  RADIX 2 = WSIZE 40 > AND IF <$ 16 (NUM) S" h" $+ $> ELSE <$ RADIX (NUM) $> THEN
    50 $RIGHT
  THEN
  WHITE COLOR 0 row $@ 53 AT-FIELD ;
: BIT-ROW ( top row -- )   \ 32 bits of X, from bit top down
  {: top row :}
  $CLEAR top N>$ 2 $RIGHT BL $C+
  32 0 DO
    top I - WSIZE < IF XV top I - DBIT? IF [CHAR] 1 ELSE [CHAR] 0 THEN ELSE 183 THEN $C+
    I 3 AND 3 = I 31 < AND IF BL $C+ THEN
  LOOP
  BL $C+ top 31 - N>$ $+
  LIGHT-GRAY COLOR 4 row $@ 49 AT-FIELD
  BITPOS top 31 - top 1+ WITHIN IF                    \ the bit Space flips
    top BITPOS - DUP 4 / + 7 +  row
    XV BITPOS DBIT? IF [CHAR] 1 ELSE [CHAR] 0 THEN ONE C!
    CYAN TEXT-BG ! BLACK COLOR ONE 1 AT-TEXT BLACK TEXT-BG !
  THEN ;
: X-DETAILS ( -- )
  7 13 CLEAR-ROWS  SD 0= IF EXIT THEN
  0 PEEK TO XV
  WHITE COLOR
  $CLEAR S" hex  " $+ XV 16 (NUM)  0 7 $@ 53 AT-FIELD
  $CLEAR S" dec  " $+ XV 10 1 UNUM$ $+
  XV SEXT-SIGN 2DUP D0< IF S"    signed " $+ [CHAR] - $C+ DNEGATE MASK 10 1 UNUM$ $+ ELSE 2DROP THEN
  0 8 $@ 53 AT-FIELD
  $CLEAR S" oct  " $+ XV 8 (NUM)  0 9 $@ 53 AT-FIELD
  YELLOW COLOR 0 10 S" bin" AT-TEXT  0 11 S" bin" AT-TEXT
  WSIZE 32 > IF 63 10 BIT-ROW ELSE 10 10 CLEAR-ROWS YELLOW COLOR 0 11 S" bin" AT-TEXT THEN
  31 11 BIT-ROW
  WHITE COLOR
  XV $110000 0 DU< IF                                  \ a character
    $CLEAR S" char " $+ XV DROP GLYPH ?DUP IF $C+ ELSE S" -" $+ THEN BL $C+
    XV DROP CP$ $+ BL $C+ XV DROP NAME$ $+  0 12 $@ 53 AT-FIELD
  THEN
  XV FLOAT-BITS> IF $CLEAR S" float " $+ $SCI  0 13 $@ 53 AT-FIELD THEN ;
: SHOW-STACK ( -- )  5 0 DO I STACK-ROW LOOP  X-DETAILS PROG-TITLE ;
: SHOW-INPUT ( -- )
  WHITE COLOR $CLEAR S" > " $+ IN-LINE #IN $+ [CHAR] _ $C+  0 21 $@ 53 AT-FIELD
  YELLOW COLOR 0 22 MSG COUNT 53 AT-FIELD ;
: PROG-DRAW ( -- )
  BLACK FILL-SCREEN BLACK TEXT-BG !
  GRAY COLOR
  0 15 S" + - * / mod neg abs and or xor not  & | ^ ~ %" AT-TEXT
  0 16 S" << >> asr rol ror  sbit cbit tbit bit?: y by x" AT-TEXT
  0 17 S" #b clz ctz brev bswap mask maskl min max lastx" AT-TEXT
  0 18 S" dup drop swap over rot clr  signed unsigned" AT-TEXT
  0 19 S" hex dec oct bin w8 w16 w32 w64 ws  0x $ 0b % # 'c" AT-TEXT
  SHOW-STACK SHOW-INPUT
  S" Enter, Bksp drop, Tab base, Left Right Spc bit, Esc" KEY-BAR ;

\ ---------------------------------------------------------------- keys

0 VALUE PROG-DONE
: SAY ( c-addr u -- )  MSG 54 PLACE-MAX ;
: RUN ( c-addr u -- )   \ work out a line
  0 MSG C!  FALSE TO CARRY
  ['] PROG-LINE CATCH ?DUP IF
    NIP NIP CASE
      -13 OF S" Not a word or a number" SAY ENDOF
      -4 OF S" Too few numbers" SAY ENDOF
      -10 OF S" Division by zero" SAY ENDOF
      DUP <$ S" Error " $+ N>$ $+ $> SAY
    ENDCASE
  THEN  0 TO #IN  WSIZE 1- BITPOS MIN TO BITPOS ;
: ENTER ( -- )
  #IN IF IN-LINE #IN 2DUP LAST-LINE 54 PLACE-MAX RUN ELSE S" dup" RUN THEN ;
: DIGIT-LAST? ( -- flag )   \ does the line end with part of a number?
  #IN 0= IF FALSE EXIT THEN  IN-LINE #IN + 1- C@ DUP BL <> SWAP [CHAR] - <> AND ;
: OPERATOR ( char -- )   \ + - * / & | ^ ~ %: at once after a number, or on the stack
  #IN IF IN-LINE #IN RUN THEN
  ONE C! ONE 1 RUN ;
: ADD-CHAR ( char -- )  #IN 50 < IF IN-LINE #IN + C! #IN 1+ TO #IN ELSE DROP THEN ;
: KEY-CHAR ( char -- )
  DUP S" +*/|^~" ROT -ROT 0 -ROT BOUNDS ?DO OVER I C@ = OR LOOP NIP
  IF #IN 0= SD 1 > AND OVER [CHAR] ~ = SD 0> AND OR DIGIT-LAST? OR IF OPERATOR EXIT THEN THEN
  DUP [CHAR] - = IF #IN 0= SD 1 > AND DIGIT-LAST? OR IF OPERATOR EXIT THEN THEN
  DUP [CHAR] & = OVER [CHAR] % = OR IF DIGIT-LAST? IF OPERATOR EXIT THEN THEN
  ADD-CHAR ;
: PROG-HELP ( -- )
  S" Programmer's calculator" TEXT-PAGE
  S" RPN: type numbers and words with spaces between," PAGE-LINE
  S" then Enter. + - * / & | ^ ~ work at once after a" PAGE-LINE
  S" number. Enter on an empty line copies X; Bksp drops" PAGE-LINE
  S" it; Up brings back the last line; Tab: next base." PAGE-LINE  S" " PAGE-LINE
  S" Numbers: digits of the base shown, or 0x1F $1F hex," PAGE-LINE
  S" 0b101 %101 binary, 0o17 &17 octal, #42 0d42 dec;" PAGE-LINE
  S" -5 is two's complement; 'A is A's code; 1.5 is the" PAGE-LINE
  S" IEEE float's bits (32 and 64-bit words)." PAGE-LINE  S" " PAGE-LINE
  S" << >> asr rol ror shift y by x bits; sbit cbit tbit" PAGE-LINE
  S" set, clear or flip bit x of y; bit? gives it. #b" PAGE-LINE
  S" counts the 1s; mask and maskl make x low or high" PAGE-LINE
  S" 1s; ws sets the word size to x bits. C in the title:" PAGE-LINE
  S" the last + - or << carried out of the word." PAGE-LINE  S" " PAGE-LINE
  S" Left and Right choose a bit of X; Space flips it." PAGE-LINE
  WAIT-PAGE ;
: FLIP-BIT ( -- )
  SD 0= IF 0 0 PUSH THEN  POP BITPOS DBIT DXOR PUSH ;
: PROG-KEY ( key -- )
  CASE
    K-ENTER OF ENTER ENDOF
    K-ESC OF #IN IF 0 TO #IN ELSE TRUE TO PROG-DONE THEN ENDOF
    K-BS OF #IN IF #IN 1- TO #IN ELSE S" drop" RUN THEN ENDOF
    127 OF #IN IF #IN 1- TO #IN ELSE S" drop" RUN THEN ENDOF
    9 OF RADIX CASE 16 OF 10 ENDOF 10 OF 8 ENDOF 8 OF 2 ENDOF >R 16 R> ENDCASE TO RADIX ENDOF
    K-UP OF #IN 0= IF LAST-LINE COUNT DUP TO #IN IN-LINE SWAP MOVE THEN ENDOF
    K-LEFT OF #IN 0= IF BITPOS 1+ WSIZE 1- MIN TO BITPOS THEN ENDOF
    K-RIGHT OF #IN 0= IF BITPOS 1- 0 MAX TO BITPOS THEN ENDOF
    K-F1 OF PROG-HELP ENDOF
    BL OF #IN IF BL ADD-CHAR ELSE FLIP-BIT THEN ENDOF
    [CHAR] ? OF #IN IF [CHAR] ? ADD-CHAR ELSE PROG-HELP THEN ENDOF
    DUP BL 127 WITHIN IF DUP KEY-CHAR THEN
  ENDCASE ;
: PROG-LOOP ( -- )
  FALSE TO PROG-DONE  PROG-DRAW
  BEGIN
    GETKEY DUP >R PROG-KEY
    R> DUP K-F1 = SWAP [CHAR] ? = #IN 0= AND OR IF PROG-DRAW ELSE SHOW-STACK SHOW-INPUT THEN
    PROG-DONE
  UNTIL ;
: PROG ( -- )  APP-SCREEN ['] PROG-LOOP CATCH END-APP-SCREEN THROW ;
