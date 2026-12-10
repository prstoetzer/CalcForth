\ zmachine.fs -- a Z-machine: plays the story files of Infocom's text
\ adventures and of the many games written since in Inform and other
\ languages (versions 3, 4, 5, 7 and 8; .z3, .z5, .z8 ...).
\ Story files go in apps/games/stories/ on the SD card; many are free to
\ download from the Interactive Fiction Archive (ifarchive.org).
\ Type commands and press Enter. Some meta-commands of the games: save,
\ restore, restart, quit, undo is not available.
\ A CalcForth game: GAMES, or  INCLUDE apps/games/zmachine.fs  then  ZMACHINE
\
\ What it leaves out: sound, pictures, colours, fonts other than the one
\ the screen has, timed input, and an upper window taller than the status
\ line is shown as well as it can be.

REQUIRE apps/lib/screen.fs
DECIMAL

\ ---------------------------------------------------------------- the story's memory
\ Dynamic memory is kept in RAM; the rest is read from the file a page at a
\ time, into a cache

0 VALUE STORY   0 VALUE ZVER   0 VALUE DYN   0 VALUE #DYN   0 VALUE STORY-SIZE
-1199 CONSTANT QUIT-CODE    \ thrown when the story ends
1024 CONSTANT /PAGE
0 VALUE PAGES   0 VALUE #PAGES   0 VALUE TAGS
: READ-PAGE ( page slot -- )
  OVER /PAGE * S>D STORY REPOSITION-FILE DROP
  DUP /PAGE * PAGES + /PAGE STORY READ-FILE 2DROP
  CELLS TAGS + ! ;
: ZB@ ( addr -- byte )
  DUP #DYN U< IF DYN + C@ EXIT THEN
  DUP /PAGE / DUP #PAGES MOD
  DUP CELLS TAGS + @ 2 PICK <> IF 2DUP READ-PAGE THEN
  NIP /PAGE * PAGES +  SWAP /PAGE 1- AND + C@ ;
: ZW@ ( addr -- w )  DUP ZB@ 8 LSHIFT SWAP 1+ ZB@ OR ;
: ZB! ( byte addr -- )  DUP #DYN U< IF DYN + C! ELSE 2DROP THEN ;
: ZW! ( w addr -- )  OVER 8 RSHIFT OVER ZB!  1+ ZB! ;
: S16 ( u -- n )  $FFFF AND DUP $8000 AND IF $10000 - THEN ;

\ The header
0 VALUE PC   0 VALUE GLOBALS   0 VALUE OBJECTS   0 VALUE ABBREVS   0 VALUE DICT
0 VALUE ROUTINES-OFFSET   0 VALUE STRINGS-OFFSET   0 VALUE ALPHABET-TABLE
: READ-HEADER ( -- )
  0 ZB@ TO ZVER
  6 ZW@ TO PC  8 ZW@ TO DICT  10 ZW@ TO OBJECTS  12 ZW@ TO GLOBALS  24 ZW@ TO ABBREVS
  40 ZW@ TO ROUTINES-OFFSET  42 ZW@ TO STRINGS-OFFSET
  ZVER 5 < IF 0 ELSE 52 ZW@ THEN TO ALPHABET-TABLE ;
: SET-HEADER ( -- )   \ what this interpreter can do, for the story to see
  ZVER 4 < IF 1 ZB@ $10 INVERT AND $20 OR 1 ZB!         \ a status line; the screen splits
  ELSE 1 ZB@ $1C OR $81 INVERT AND 1 ZB!                 \ bold, italic, fixed; no colour, timing
    26 32 ZB! 53 33 ZB! 53 34 ZW! 26 36 ZW! 1 38 ZB! 1 39 ZB!   \ the screen, in characters
  THEN
  16 ZW@ $FE07 AND 16 ZW!                    \ no pictures, undo, mouse, colours, sound, menus
  6 30 ZB!  [CHAR] C 31 ZB!                              \ the interpreter: number and version
  1 50 ZB! 0 51 ZB! ;                                     \ the standard it follows: 1.0

: UNPACK-R ( packed -- addr )   \ a routine's address
  ZVER CASE 3 OF 2* ENDOF 7 OF 4 * ROUTINES-OFFSET 8 * + ENDOF 8 OF 8 * ENDOF SWAP 4 * SWAP ENDCASE ;
: UNPACK-S ( packed -- addr )   \ a string's
  ZVER CASE 3 OF 2* ENDOF 7 OF 4 * STRINGS-OFFSET 8 * + ENDOF 8 OF 8 * ENDOF SWAP 4 * SWAP ENDCASE ;

\ ---------------------------------------------------------------- the stack and routines

1024 CONSTANT /ZSTACK
CREATE ZSTACK /ZSTACK CELLS ALLOT   0 VALUE ZSP
: ZPUSH ( w -- )  ZSP /ZSTACK = IF -1101 THROW THEN  ZSP CELLS ZSTACK + !  ZSP 1+ TO ZSP ;
: ZPOP ( -- w )  ZSP 0= IF -1102 THROW THEN  ZSP 1- TO ZSP  ZSP CELLS ZSTACK + @ ;
: ZTOP ( -- addr )  ZSP 0= IF -1102 THROW THEN  ZSP 1- CELLS ZSTACK + ;

\ A routine's frame: where it returns to, where its result goes (-1: away),
\ its arguments, where its stack starts, how many locals, the locals
96 CONSTANT MAX-FRAMES   20 CONSTANT /FRAME
CREATE FRAMES MAX-FRAMES /FRAME * CELLS ALLOT   0 VALUE FP#
: FRAME ( n -- addr )  /FRAME * CELLS FRAMES + ;
: THIS-FRAME ( -- addr )  FP# FRAME ;
: LOCAL ( n -- addr )  4 + CELLS THIS-FRAME + ;   \ locals 1-15

\ Variables: 0 the stack, 1-15 the routine's locals, 16-255 globals
: GLOBAL ( var -- addr )  16 - 2* GLOBALS + ;
: READ-VAR ( var -- w )
  DUP 0= IF DROP ZPOP EXIT THEN
  DUP 16 < IF LOCAL @ EXIT THEN  GLOBAL ZW@ ;
: WRITE-VAR ( w var -- )
  SWAP $FFFF AND SWAP
  DUP 0= IF DROP ZPUSH EXIT THEN
  DUP 16 < IF LOCAL ! EXIT THEN  GLOBAL ZW! ;
\ The same for instructions that name a variable: 0 is the top of the stack in place
: VAR@ ( var -- w )  DUP 0= IF DROP ZTOP @ ELSE READ-VAR THEN ;
: VAR! ( w var -- )  DUP 0= IF DROP $FFFF AND ZTOP ! ELSE WRITE-VAR THEN ;

\ ---------------------------------------------------------------- instructions

CREATE OPS 8 CELLS ALLOT   0 VALUE NOPS   0 VALUE OPCODE   0 VALUE FORM
: OP ( i -- w )  CELLS OPS + @ ;
: FETCH ( -- byte )  PC ZB@  PC 1+ TO PC ;
: FETCHW ( -- w )  FETCH 8 LSHIFT FETCH OR ;
: OPERAND ( type -- )   \ 0 a word, 1 a byte, 2 a variable
  DUP 0= IF DROP FETCHW ELSE 1 = IF FETCH ELSE FETCH READ-VAR THEN THEN
  NOPS CELLS OPS + !  NOPS 1+ TO NOPS ;
: TYPES ( byte -- )   \ up to four operands, as a byte of types says
  4 0 DO DUP 6 I 2* - RSHIFT 3 AND DUP 3 = IF DROP LEAVE THEN OPERAND LOOP DROP ;
\ FORM: 0 no operands, 1 one, 2 two, 3 variable, 4 extended
: DECODE ( -- )
  0 TO NOPS  FETCH {: b :}
  b 190 = ZVER 4 > AND IF FETCH TO OPCODE  4 TO FORM  FETCH TYPES EXIT THEN
  b $C0 AND $C0 = IF
    b $1F AND TO OPCODE  b $20 AND IF 3 ELSE 2 THEN TO FORM
    FORM 3 = OPCODE 12 = OPCODE 26 = OR AND IF FETCH FETCH SWAP TYPES TYPES ELSE FETCH TYPES THEN
    EXIT
  THEN
  b $C0 AND $80 = IF
    b $0F AND TO OPCODE
    b 4 RSHIFT 3 AND DUP 3 = IF DROP 0 TO FORM ELSE 1 TO FORM OPERAND THEN EXIT
  THEN
  b $1F AND TO OPCODE  2 TO FORM
  b $40 AND IF 2 ELSE 1 THEN OPERAND
  b $20 AND IF 2 ELSE 1 THEN OPERAND ;

: STORE ( w -- )  FETCH WRITE-VAR ;
: RETURN ( w -- )   \ from the routine running now
  THIS-FRAME {: f :}
  FP# 0= IF QUIT-CODE THROW THEN                     \ the main routine may not return
  f 3 CELLS + @ TO ZSP  f @ TO PC  f CELL+ @
  FP# 1- TO FP#
  DUP 0< IF 2DROP ELSE WRITE-VAR THEN ;
: BRANCH ( flag -- )
  0<> FETCH {: c b | off :}
  b $40 AND IF b $3F AND TO off ELSE
    b $3F AND 8 LSHIFT FETCH OR TO off  off $2000 AND IF off $4000 - TO off THEN THEN
  c b $80 AND 0<> <> IF EXIT THEN
  off 0= IF 0 RETURN EXIT THEN
  off 1 = IF 1 RETURN EXIT THEN
  PC off + 2 - TO PC ;
\ Call the routine OPS[0] with the other operands; its result goes to var
\ (-1: thrown away)
: CALL ( var -- )
  {: v | f n :}
  0 OP 0= IF v 0< 0= IF 0 v WRITE-VAR THEN EXIT THEN
  FP# 1+ MAX-FRAMES = IF -1103 THROW THEN
  FP# 1+ TO FP#  THIS-FRAME TO f
  PC f !  v f CELL+ !  NOPS 1- f 2 CELLS + !  ZSP f 3 CELLS + !
  0 OP UNPACK-R TO PC
  FETCH 15 MIN TO n  n f 4 CELLS + !
  n 0 ?DO ZVER 5 < IF FETCHW ELSE 0 THEN I 1+ LOCAL ! LOOP
  NOPS 1- n MIN 0 ?DO I 1+ OP I 1+ LOCAL ! LOOP ;

\ ---------------------------------------------------------------- the screen
\ A copy of the screen, a character and a style each, drawn row by row when
\ it has changed. The status line (version 3) and the upper window are at
\ the top; the lower window scrolls, with text added on its last row.

26 CONSTANT SROWS   53 CONSTANT SCOLS
CREATE SCREEN SROWS SCOLS * ALLOT   CREATE SSTYLE SROWS SCOLS * ALLOT   CREATE DIRTY SROWS ALLOT
0 VALUE STYLE       \ 1 reverse, 2 bold, 4 italic, 8 fixed
0 VALUE UPPER       \ rows in the upper window
0 VALUE WINDOW      \ 0 the lower one, 1 the upper one
0 VALUE UROW   0 VALUE UCOL   0 VALUE LCOL   0 VALUE SINCE-INPUT
TRUE VALUE SCREEN-ON
: STATUS-ROWS ( -- n )  ZVER 4 < IF 1 ELSE 0 THEN ;
: LOWER-TOP ( -- row )  STATUS-ROWS UPPER + SROWS 2 - MIN ;
: CHAR-AT ( row col -- addr )  SWAP SCOLS * + SCREEN + ;
: STYLE-AT ( row col -- addr )  SWAP SCOLS * + SSTYLE + ;
: TOUCH ( row -- )  TRUE SWAP DIRTY + C! ;
: CLEAR-ROW ( row -- )  DUP 0 CHAR-AT SCOLS BLANK  DUP 0 STYLE-AT SCOLS ERASE  TOUCH ;
: STYLE-COLORS ( style -- fg bg )
  DUP 1 AND IF DROP BLACK LIGHT-GRAY EXIT THEN
  DUP 2 AND IF DROP YELLOW BLACK EXIT THEN
  4 AND IF CYAN BLACK ELSE WHITE BLACK THEN ;
: DRAW-ROW ( row -- )   \ in runs of one style
  {: r | start :}
  0 TO start
  SCOLS 1+ 1 DO
    I SCOLS = IF TRUE ELSE r I STYLE-AT C@ r I 1- STYLE-AT C@ <> THEN
    IF r start STYLE-AT C@ STYLE-COLORS TEXT-BG ! COLOR
      start r  r start CHAR-AT I start - AT-TEXT  I TO start THEN
  LOOP
  FALSE r DIRTY + C!  BLACK TEXT-BG ! ;
: FLUSH ( -- )  SROWS 0 DO I DIRTY + C@ IF I DRAW-ROW THEN LOOP ;
: CLEAR-SCREEN ( -- )  SROWS 0 DO I CLEAR-ROW LOOP  0 TO LCOL ;

: SCROLL ( -- )   \ the lower window up a line
  LOWER-TOP 1+ 0 CHAR-AT  LOWER-TOP 0 CHAR-AT  SROWS 1- LOWER-TOP - SCOLS * MOVE
  LOWER-TOP 1+ 0 STYLE-AT  LOWER-TOP 0 STYLE-AT  SROWS 1- LOWER-TOP - SCOLS * MOVE
  SROWS LOWER-TOP ?DO I TOUCH LOOP
  SROWS 1- CLEAR-ROW ;
: NEW-LINE ( -- )
  SCROLL  0 TO LCOL
  SINCE-INPUT 1+ TO SINCE-INPUT
  SINCE-INPUT SROWS LOWER-TOP - 1- < 0= IF          \ a screenful: wait to go on
    FLUSH  BLACK TEXT-BG ! YELLOW COLOR 0 SROWS 1- S" [MORE]" AT-TEXT
    GETKEY DROP  SROWS 1- TOUCH  0 TO SINCE-INPUT
  THEN ;
CREATE TAIL 128 ALLOT
: WRAP ( -- )   \ the last row is full: its last word goes on to a new row
  {: | k :}
  SCOLS TO k
  BEGIN k 0> IF SROWS 1- k 1- CHAR-AT C@ BL <> ELSE FALSE THEN WHILE k 1- TO k REPEAT
  k 0= k SCOLS = OR IF NEW-LINE EXIT THEN
  SROWS 1- k CHAR-AT TAIL SCOLS k - MOVE  SROWS 1- k STYLE-AT TAIL 64 + SCOLS k - MOVE
  SROWS 1- k CHAR-AT SCOLS k - BLANK
  NEW-LINE
  TAIL SROWS 1- 0 CHAR-AT SCOLS k - MOVE  TAIL 64 + SROWS 1- 0 STYLE-AT SCOLS k - MOVE
  SCOLS k - TO LCOL ;
: PUT-LOWER ( char -- )
  DUP 13 = IF DROP NEW-LINE EXIT THEN
  LCOL SCOLS = IF DUP BL = IF DROP NEW-LINE EXIT THEN WRAP THEN
  SROWS 1- LCOL CHAR-AT C!  STYLE SROWS 1- LCOL STYLE-AT C!  LCOL 1+ TO LCOL  SROWS 1- TOUCH ;
: PUT-UPPER ( char -- )
  DUP 13 = IF DROP UROW 1+ TO UROW 0 TO UCOL EXIT THEN
  UROW UPPER < UCOL SCOLS < AND IF
    STATUS-ROWS UROW + UCOL CHAR-AT C!  STYLE STATUS-ROWS UROW + UCOL STYLE-AT C!
    STATUS-ROWS UROW + TOUCH  UCOL 1+ TO UCOL
  ELSE DROP THEN ;

\ ---------------------------------------------------------------- text
\ ZSCII out to the screen, to a table (output stream 3) or into a string

CREATE MEM-STREAMS 16 CELLS ALLOT   0 VALUE #MEMS   0 VALUE TO-STRING
CREATE LATIN    \ ZSCII 155-223 in Latin-1 (o and O for the ligatures it lacks)
  228 C, 246 C, 252 C, 196 C, 214 C, 220 C, 223 C, 187 C, 171 C, 235 C, 239 C, 255 C, 203 C, 207 C,
  225 C, 233 C, 237 C, 243 C, 250 C, 253 C, 193 C, 201 C, 205 C, 211 C, 218 C, 221 C,
  224 C, 232 C, 236 C, 242 C, 249 C, 192 C, 200 C, 204 C, 210 C, 217 C,
  226 C, 234 C, 238 C, 244 C, 251 C, 194 C, 202 C, 206 C, 212 C, 219 C,
  229 C, 197 C, 248 C, 216 C, 227 C, 241 C, 245 C, 195 C, 209 C, 213 C,
  230 C, 198 C, 231 C, 199 C, 254 C, 240 C, 222 C, 208 C, 163 C, 111 C, 79 C, 161 C, 191 C,
: ZSCII>CHAR ( zscii -- char )
  DUP 155 224 WITHIN IF 155 - LATIN + C@ EXIT THEN
  DUP 13 = IF EXIT THEN
  DUP 9 = OVER 11 = OR IF DROP BL EXIT THEN
  DUP 32 127 WITHIN 0= IF DROP [CHAR] ? THEN ;
: MEM-OUT ( zscii -- )   \ into the table of the newest output stream 3
  #MEMS 1- CELLS MEM-STREAMS + @  DUP ZW@  2DUP 1+ SWAP ZW!  + 2 + ZB! ;
: WINDOW-OUT ( char -- )  WINDOW IF PUT-UPPER ELSE PUT-LOWER THEN ;
DEFER SCREEN-OUT ( char -- )   ' WINDOW-OUT IS SCREEN-OUT    \ (tests send it elsewhere)
: ZCHAR-OUT ( zscii -- )
  #MEMS IF MEM-OUT EXIT THEN
  TO-STRING IF ZSCII>CHAR $C+ EXIT THEN
  SCREEN-ON 0= IF DROP EXIT THEN
  ZSCII>CHAR SCREEN-OUT ;
: ZTYPE ( c-addr u -- )  0 ?DO DUP I + C@ ZCHAR-OUT LOOP DROP ;
CREATE NUM-BUF 8 ALLOT
: PRINT-NUM ( w -- )  S16 DUP ABS 0 <# #S ROT SIGN #> NUM-BUF SWAP DUP >R MOVE NUM-BUF R> ZTYPE ;

\ Z-strings: three 5-bit characters a word, in one of three alphabets
CREATE DEFAULT-ALPHABET
  S" abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ" HERE SWAP DUP ALLOT MOVE
  BL C, 13 C,  S\" 0123456789.,!?_#'\"/\\-:()" HERE SWAP DUP ALLOT MOVE
: ALPHA@ ( alphabet zc -- zscii )   \ zc 6-31
  OVER 2 = OVER 7 = AND IF 2DROP 13 EXIT THEN
  6 - SWAP 26 * +  ALPHABET-TABLE ?DUP IF + ZB@ ELSE DEFAULT-ALPHABET + C@ THEN ;
: ZDECODE ( addr -- addr' )   \ print the Z-string at addr; addr' is the word after it
  {: a | w alpha abbr esc hi zc :}
  BEGIN
    a ZW@ TO w  a 2 + TO a
    3 0 DO
      w 10 I 5 * - RSHIFT 31 AND TO zc
      abbr IF
        abbr 1- 32 * zc + 2* ABBREVS + ZW@ 2* RECURSE DROP  0 TO abbr
      ELSE esc 1 = IF zc TO hi  2 TO esc
      ELSE esc 2 = IF hi 5 LSHIFT zc OR ZCHAR-OUT  0 TO esc
      ELSE zc 0= IF 32 ZCHAR-OUT  0 TO alpha
      ELSE zc 4 < IF zc TO abbr  0 TO alpha
      ELSE zc 6 < IF zc 3 - TO alpha
      ELSE
        alpha 2 = zc 6 = AND IF 1 TO esc ELSE alpha zc ALPHA@ ZCHAR-OUT THEN
        0 TO alpha
      THEN THEN THEN THEN THEN THEN
    LOOP
  w $8000 AND UNTIL  a ;

\ ---------------------------------------------------------------- objects
\ Version 3: 255 objects of 9 bytes after 31 default properties; later
\ versions: 65535 of 14 bytes after 63

: OBJ ( n -- addr )  1- ZVER 4 < IF 9 * 62 ELSE 14 * 126 THEN + OBJECTS + ;
: LINK@ ( n field -- m )   \ field 0 parent, 1 sibling, 2 child
  SWAP OBJ ZVER 4 < IF + 4 + ZB@ ELSE SWAP 2* + 6 + ZW@ THEN ;
: LINK! ( m n field -- )
  SWAP OBJ ZVER 4 < IF + 4 + ZB! ELSE SWAP 2* + 6 + ZW! THEN ;
: PARENT@ ( n -- p )  DUP IF 0 LINK@ THEN ;
: SIBLING@ ( n -- s )  DUP IF 1 LINK@ THEN ;
: CHILD@ ( n -- c )  DUP IF 2 LINK@ THEN ;
: PROPS ( n -- addr )  OBJ ZVER 4 < IF 7 ELSE 12 THEN + ZW@ ;
: ATTR ( n a -- addr mask )  SWAP OBJ OVER 8 / +  SWAP 7 AND 128 SWAP RSHIFT ;
: ATTR? ( n a -- flag )  OVER 0= IF 2DROP FALSE EXIT THEN  ATTR SWAP ZB@ AND 0<> ;
: ATTR-SET ( n a -- )  OVER 0= IF 2DROP EXIT THEN  ATTR OVER ZB@ OR SWAP ZB! ;
: ATTR-CLEAR ( n a -- )  OVER 0= IF 2DROP EXIT THEN  ATTR INVERT OVER ZB@ AND SWAP ZB! ;
: REMOVE-OBJ ( n -- )   \ take an object out of the tree
  {: n | p prev guard :}
  n 0= IF EXIT THEN
  n PARENT@ TO p  p 0= IF EXIT THEN
  p CHILD@ n = IF n SIBLING@ p 2 LINK! ELSE
    p CHILD@ TO prev  0 TO guard
    BEGIN prev IF prev SIBLING@ n <> ELSE FALSE THEN guard 1000 < AND WHILE
      prev SIBLING@ TO prev  guard 1+ TO guard REPEAT
    prev IF n SIBLING@ prev 1 LINK! THEN
  THEN
  0 n 0 LINK!  0 n 1 LINK! ;
: INSERT-OBJ ( obj dest -- )   \ obj becomes dest's first child
  {: o d :}
  o 0= d 0= OR IF EXIT THEN
  o REMOVE-OBJ
  d o 0 LINK!  d CHILD@ o 1 LINK!  o d 2 LINK! ;
: PRINT-OBJ ( n -- )  DUP 0= IF DROP EXIT THEN  PROPS 1+ ZDECODE DROP ;

\ Properties, after the object's short name, in descending order
: FIRST-PROP ( n -- addr )  PROPS DUP ZB@ 2* + 1+ ;
: PROP-SIZE ( addr -- number len head )   \ a property's number, data length and header bytes
  DUP ZB@ ZVER 4 < IF NIP DUP 31 AND SWAP 5 RSHIFT 1+ 1 EXIT THEN
  DUP $80 AND IF $3F AND SWAP 1+ ZB@ $3F AND DUP 0= IF DROP 64 THEN 2 EXIT THEN
  NIP DUP $3F AND SWAP $40 AND IF 2 ELSE 1 THEN 1 ;
: FIND-PROP ( n prop -- data len | 0 0 )
  {: o p | a num len head :}
  o 0= IF 0 0 EXIT THEN
  o FIRST-PROP TO a
  BEGIN a PROP-SIZE TO head TO len TO num
    num p = IF a head + len EXIT THEN
    num p < IF 0 0 EXIT THEN                  \ past it, or at the end (0)
    a head + len + TO a
  AGAIN ;
: GET-PROP ( n prop -- w )
  2DUP FIND-PROP ?DUP IF 2SWAP 2DROP 1 = IF ZB@ ELSE ZW@ THEN EXIT THEN
  DROP NIP 1- 2* OBJECTS + ZW@ ;               \ the default
: PROP-LEN ( data -- len )   \ from the address get_prop_addr gives
  ?DUP 0= IF 0 EXIT THEN
  1- ZB@ ZVER 4 < IF 5 RSHIFT 1+ EXIT THEN
  DUP $80 AND IF $3F AND ?DUP 0= IF 64 THEN EXIT THEN
  $40 AND IF 2 ELSE 1 THEN ;
: NEXT-PROP ( n prop -- prop' )
  {: o p | a num len head :}
  o 0= IF 0 EXIT THEN
  o FIRST-PROP TO a
  p IF
    BEGIN a PROP-SIZE TO head TO len TO num
      num 0= IF 0 EXIT THEN
      a head + len + TO a
    num p = UNTIL
  THEN
  a PROP-SIZE 2DROP ;
: PUT-PROP ( n prop w -- )
  >R FIND-PROP ?DUP IF 1 = IF R> SWAP ZB! ELSE R> SWAP ZW! THEN ELSE DROP R> DROP THEN ;

\ ---------------------------------------------------------------- the dictionary
\ Words are looked up as the dictionary keeps them: 6 Z-characters (version
\ 3) or 9, packed into 4 or 6 bytes

CREATE ZCHARS 12 ALLOT   0 VALUE #ZC   CREATE ENCODED 6 ALLOT
: ZLEN ( -- n )  ZVER 4 < IF 6 ELSE 9 THEN ;
: ZC+ ( zc -- )  #ZC 12 < IF ZCHARS #ZC + C!  #ZC 1+ TO #ZC ELSE DROP THEN ;
: ALPHA-FIND ( char alphabet -- zc | 0 )
  {: c al :}  32 al 2 = IF 8 ELSE 6 THEN DO al I ALPHA@ c = IF I UNLOOP EXIT THEN LOOP 0 ;
: ENCODE ( c-addr u -- )   \ a word into ENCODED
  0 TO #ZC
  0 ?DO DUP I + C@
    DUP 0 ALPHA-FIND ?DUP IF NIP ZC+ ELSE
    DUP 2 ALPHA-FIND ?DUP IF NIP 5 ZC+ ZC+ ELSE
    5 ZC+ 6 ZC+ DUP 5 RSHIFT ZC+ 31 AND ZC+ THEN THEN
  LOOP DROP
  BEGIN #ZC ZLEN < WHILE 5 ZC+ REPEAT
  ZLEN 3 / 0 DO
    ZCHARS I 3 * + DUP C@ 10 LSHIFT OVER 1+ C@ 5 LSHIFT OR SWAP 2 + C@ OR
    I ZLEN 3 / 1- = IF $8000 OR THEN
    DUP 8 RSHIFT ENCODED I 2* + C!  ENCODED I 2* + 1+ C!
  LOOP ;
: DICT-CMP ( entry -- n )   \ -1, 0 or 1: ENCODED comes before, is, or comes after the entry
  ZLEN 3 / 2* 0 DO ENCODED I + C@ OVER I + ZB@ - ?DUP IF NIP 0< IF -1 ELSE 1 THEN UNLOOP EXIT THEN LOOP
  DROP 0 ;
: LOOKUP ( dict -- addr | 0 )   \ ENCODED in a dictionary
  {: d | n len cnt base lo hi mid :}
  d ZB@ TO n  d 1+ n + ZB@ TO len  d 2 + n + ZW@ S16 TO cnt  d 4 + n + TO base
  cnt 0< IF                                        \ not sorted: one by one
    cnt NEGATE 0 ?DO base I len * + DUP DICT-CMP 0= IF UNLOOP EXIT THEN DROP LOOP 0 EXIT
  THEN
  0 TO lo  cnt 1- TO hi
  BEGIN lo hi > 0= WHILE
    lo hi + 2/ TO mid
    base mid len * + DICT-CMP DUP 0= IF DROP base mid len * + EXIT THEN
    0< IF mid 1- TO hi ELSE mid 1+ TO lo THEN
  REPEAT 0 ;
: SEPARATOR? ( char dict -- flag )
  DUP ZB@ 0 ?DO 2DUP 1+ I + ZB@ = IF 2DROP TRUE UNLOOP EXIT THEN LOOP 2DROP FALSE ;

\ Splitting typed text into words, into a parse table
CREATE TBUF 256 ALLOT   0 VALUE #TBUF   0 VALUE TBASE
0 VALUE PARSE-BUF   0 VALUE TOK-DICT   0 VALUE TOK-FLAG   0 VALUE #WORDS
: GET-TEXT ( text -- )   \ the characters of a text buffer, into TBUF
  ZVER 5 < IF 1 ELSE 2 THEN TO TBASE
  ZVER 5 < IF 0 BEGIN 2DUP TBASE + + ZB@ OVER 250 < AND WHILE 1+ REPEAT
  ELSE DUP 1+ ZB@ THEN  TO #TBUF
  #TBUF 0 ?DO DUP TBASE + I + ZB@ TBUF I + C! LOOP DROP ;
: ADD-WORD ( start len -- )
  #WORDS PARSE-BUF ZB@ < 0= IF 2DROP EXIT THEN
  2DUP SWAP TBUF + SWAP ENCODE  TOK-DICT LOOKUP
  DUP 0= TOK-FLAG AND IF DROP 2DROP #WORDS 1+ TO #WORDS EXIT THEN
  PARSE-BUF 2 + #WORDS 4 * + {: e :}
  e ZW!  e 2 + ZB!  TBASE + e 3 + ZB!  #WORDS 1+ TO #WORDS ;
: TOKENISE ( text parse dict flag -- )
  TO TOK-FLAG  ?DUP 0= IF DICT THEN TO TOK-DICT  TO PARSE-BUF  GET-TEXT
  0 TO #WORDS  0 {: k | start :}
  BEGIN k #TBUF < WHILE
    TBUF k + C@ BL = IF k 1+ TO k ELSE
    TBUF k + C@ TOK-DICT SEPARATOR? IF k 1 ADD-WORD  k 1+ TO k ELSE
      k TO start
      BEGIN k #TBUF < IF TBUF k + C@ DUP BL <> SWAP TOK-DICT SEPARATOR? 0= AND ELSE FALSE THEN
      WHILE k 1+ TO k REPEAT
      start k start - ADD-WORD
    THEN THEN
  REPEAT
  #WORDS PARSE-BUF 1+ ZB! ;

\ ---------------------------------------------------------------- typing

: LOWER ( char -- char' )  DUP [CHAR] A [CHAR] Z 1+ WITHIN IF 32 + THEN ;
: STOP? ( -- flag )   \ Esc while typing: stop playing?
  S" Stop playing? Y stops; unsaved progress is lost" NOTE-BAR
  GETKEY >UPPER [CHAR] Y =
  SROWS 2 - TOUCH  SROWS 1- TOUCH  FLUSH ;
: TYPE-LINE ( max -- c-addr u )   \ a line typed at the end of the lower window
  {: m | w :}
  SCOLS LCOL - 12 < IF NEW-LINE THEN
  FLUSH  0 TO SINCE-INPUT
  BEGIN
    SCOLS LCOL - TO w  m 1 MAX 250 MIN TO LINE-MAX
    BLACK TEXT-BG ! WHITE COLOR  0 0 LCOL SROWS 1- w EDIT-LINE  0 TO LINE-MAX
    DUP 0= IF DROP 2DROP STOP? IF QUIT-CODE THROW THEN FALSE ELSE DROP TRUE THEN
  UNTIL
  2DUP 0 ?DO DUP I + C@ PUT-LOWER LOOP DROP  NEW-LINE  0 TO SINCE-INPUT ;
DEFER LINE-IN ( max -- c-addr u )   ' TYPE-LINE IS LINE-IN
DEFER KEY-IN ( -- key )   ' GETKEY IS KEY-IN
: ZREAD ( -- )   \ sread and aread: a line into the text buffer, then its words
  {: | text parse m :}
  0 OP TO text  NOPS 1 > IF 1 OP ELSE 0 THEN TO parse
  text ZB@ ZVER 5 < IF 1- THEN 1 MAX TO m
  m LINE-IN  m MIN                                    ( c-addr u )
  ZVER 5 < IF
    DUP 0 ?DO OVER I + C@ LOWER text 1+ I + ZB! LOOP  0 SWAP text 1+ + ZB!  DROP
  ELSE
    DUP text 1+ ZB!  0 ?DO DUP I + C@ LOWER text 2 + I + ZB! LOOP DROP
  THEN
  parse IF text parse 0 0 TOKENISE THEN
  ZVER 4 > IF 13 STORE THEN ;
: KEY>ZSCII ( key -- zscii )
  DUP K-ENTER = IF DROP 13 EXIT THEN
  DUP K-ESC = IF DROP 27 EXIT THEN
  DUP K-BS = OVER 127 = OR OVER K-DELETE = OR IF DROP 8 EXIT THEN
  DUP K-UP = IF DROP 129 EXIT THEN   DUP K-DOWN = IF DROP 130 EXIT THEN
  DUP K-LEFT = IF DROP 131 EXIT THEN   DUP K-RIGHT = IF DROP 132 EXIT THEN
  DUP K-F1 K-F12 1+ WITHIN IF K-F1 - 133 + EXIT THEN
  DUP 127 > IF DROP 0 THEN ;
: READ-CHAR ( -- )  FLUSH  0 TO SINCE-INPUT  KEY-IN KEY>ZSCII STORE ;

\ ---------------------------------------------------------------- the status line (version 3)

: SHOW-STATUS ( -- )
  ZVER 3 <> IF EXIT THEN
  0 CLEAR-ROW  0 0 STYLE-AT SCOLS 1 FILL
  $CLEAR TRUE TO TO-STRING  BL ZCHAR-OUT 16 READ-VAR PRINT-OBJ  FALSE TO TO-STRING
  $@ SCOLS 22 - MIN 0 0 CHAR-AT SWAP MOVE
  <$ 1 ZB@ 2 AND IF
    S" Time: " $+ 17 READ-VAR S16 N>$ $+ [CHAR] : $C+ 18 READ-VAR 2 N>$0 $+
  ELSE
    S" Score: " $+ 17 READ-VAR S16 N>$ $+ S"   Moves: " $+ 18 READ-VAR N>$ $+
  THEN BL $C+ $>
  SCOLS OVER - 0 MAX 0 SWAP CHAR-AT SWAP SCOLS MIN MOVE
  0 TOUCH ;

\ ---------------------------------------------------------------- saving, restoring, restarting
\ A saved game: CFZ1, the cell size, the story's release, serial number and
\ checksum, PC, the stacks' depths, dynamic memory, the stack, the frames

CREATE STORY-NAME 40 ALLOT   CREATE SAVE-NAME 64 ALLOT   CREATE SAVE-HEAD 32 ALLOT
CREATE RHEAD 32 ALLOT
: STORY-ID ( addr -- )   \ 10 bytes that tell stories apart
  2 ZB@ OVER C!  3 ZB@ OVER 1+ C!  6 0 DO 18 I + ZB@ OVER 2 + I + C! LOOP
  28 ZB@ OVER 8 + C!  29 ZB@ SWAP 9 + C! ;
: L! ( u addr -- )  OVER 24 RSHIFT OVER C!  OVER 16 RSHIFT OVER 1+ C!  OVER 8 RSHIFT OVER 2 + C!  3 + C! ;
: L@ ( addr -- u )  DUP C@ 24 LSHIFT OVER 1+ C@ 16 LSHIFT OR OVER 2 + C@ 8 LSHIFT OR SWAP 3 + C@ OR ;
: MAKE-HEAD ( -- )
  S" CFZ1" SAVE-HEAD SWAP MOVE  1 CELLS SAVE-HEAD 4 + C!  SAVE-HEAD 5 + STORY-ID
  PC SAVE-HEAD 16 + L!  ZSP SAVE-HEAD 20 + L!  FP# SAVE-HEAD 24 + L!  #DYN SAVE-HEAD 28 + L! ;
: TYPE-SAVE-NAME ( c-addr u -- flag )   \ the file, from a name typed
  STORY-NAME COUNT 30 ASK-EDIT 0= IF 2DROP FALSE EXIT THEN
  TRIM DUP 0= IF 2DROP FALSE EXIT THEN
  $CLEAR S" apps/games/stories/" $+ $+ S" .sav" $+ $@ SAVE-NAME 64 PLACE-MAX
  SROWS 2 - TOUCH  SROWS 1- TOUCH  TRUE ;
\ The file to save in or restore from, into SAVE-NAME: asked for with the
\ prompt given (tests name one without asking)
DEFER ASK-SAVE-NAME ( c-addr u -- flag )   ' TYPE-SAVE-NAME IS ASK-SAVE-NAME
: WRITE-SAVE ( -- flag )
  SAVE-NAME COUNT W/O CREATE-FILE IF DROP FALSE EXIT THEN {: f :}
  MAKE-HEAD  SAVE-HEAD 32 f WRITE-FILE
  DYN #DYN f WRITE-FILE OR
  ZSTACK ZSP CELLS f WRITE-FILE OR
  FRAMES FP# 1+ /FRAME * CELLS f WRITE-FILE OR
  f CLOSE-FILE OR 0= ;
: READ-SAVE ( -- flag )
  SAVE-NAME COUNT R/O OPEN-FILE IF DROP FALSE EXIT THEN {: f | ok :}
  RHEAD 32 f READ-FILE NIP 0= TO ok
  RHEAD 4 S" CFZ1" COMPARE 0= ok AND TO ok
  RHEAD 4 + C@ 1 CELLS = ok AND TO ok
  SAVE-HEAD 5 + STORY-ID  RHEAD 5 + 10 SAVE-HEAD 5 + 10 COMPARE 0= ok AND TO ok
  RHEAD 28 + L@ #DYN = ok AND TO ok
  RHEAD 20 + L@ /ZSTACK < ok AND  RHEAD 24 + L@ MAX-FRAMES < AND TO ok
  ok IF
    RHEAD 16 + L@ TO PC  RHEAD 20 + L@ TO ZSP  RHEAD 24 + L@ TO FP#
    DYN #DYN f READ-FILE NIP
    ZSTACK ZSP CELLS f READ-FILE NIP OR
    FRAMES FP# 1+ /FRAME * CELLS f READ-FILE NIP OR 0= TO ok
  THEN
  f CLOSE-FILE DROP  ok ;
: SAVED ( flag -- )   \ how a save or restore came out: a branch (version 3) or a result
  ZVER 4 < IF BRANCH ELSE IF 1 ELSE 0 THEN STORE THEN ;
: ZSAVE ( -- )
  FLUSH  S" Save the game as:" ASK-SAVE-NAME 0= IF FALSE SAVED EXIT THEN
  WRITE-SAVE SAVED ;
: ZRESTORE ( -- )
  FLUSH  S" Restore which saved game?" ASK-SAVE-NAME 0= IF FALSE SAVED EXIT THEN
  READ-SAVE 0= IF FALSE SAVED EXIT THEN
  ZVER 4 < IF TRUE BRANCH ELSE 2 STORE THEN ;      \ as the save instruction, which now succeeds
: LOAD-DYNAMIC ( -- )  0 0 STORY REPOSITION-FILE DROP  DYN #DYN STORY READ-FILE 2DROP ;
: ZRESTART ( -- )
  16 ZW@ 3 AND  LOAD-DYNAMIC  16 ZW@ $FFFC AND OR 16 ZW!  SET-HEADER
  6 ZW@ TO PC  0 TO ZSP  0 TO FP#  0 TO UPPER  0 TO WINDOW  0 TO #MEMS  CLEAR-SCREEN ;

\ ---------------------------------------------------------------- the instructions

: OPA ( -- w )  0 OP ;   : OPB ( -- w )  1 OP ;   : OPC ( -- w )  2 OP ;
: SOPA ( -- n )  OPA S16 ;  : SOPB ( -- n )  OPB S16 ;
: ZDIV ( a b -- q )   \ rounding toward 0
  DUP 0= IF -1104 THROW THEN  2DUP XOR 0< >R  ABS SWAP ABS SWAP /  R> IF NEGATE THEN ;
: ZMOD ( a b -- r )   \ with the sign of a
  DUP 0= IF -1104 THROW THEN  OVER >R  ABS SWAP ABS SWAP MOD  R> 0< IF NEGATE THEN ;

\ Two operands
: Z-JE ( -- )  FALSE NOPS 1 ?DO OPA I OP = OR LOOP BRANCH ;
: Z-JL ( -- )  SOPA SOPB < BRANCH ;
: Z-JG ( -- )  SOPA SOPB > BRANCH ;
: Z-DEC-CHK ( -- )  OPA VAR@ S16 1- DUP OPA VAR!  SOPB < BRANCH ;
: Z-INC-CHK ( -- )  OPA VAR@ S16 1+ DUP OPA VAR!  SOPB > BRANCH ;
: Z-JIN ( -- )  OPA PARENT@ OPB = BRANCH ;
: Z-TEST ( -- )  OPA OPB AND OPB = BRANCH ;
: Z-OR ( -- )  OPA OPB OR STORE ;
: Z-AND ( -- )  OPA OPB AND STORE ;
: Z-TEST-ATTR ( -- )  OPA OPB ATTR? BRANCH ;
: Z-SET-ATTR ( -- )  OPA OPB ATTR-SET ;
: Z-CLEAR-ATTR ( -- )  OPA OPB ATTR-CLEAR ;
: Z-STORE ( -- )  OPB OPA VAR! ;
: Z-INSERT-OBJ ( -- )  OPA OPB INSERT-OBJ ;
: Z-LOADW ( -- )  OPA OPB 2* + $FFFF AND ZW@ STORE ;
: Z-LOADB ( -- )  OPA OPB + $FFFF AND ZB@ STORE ;
: Z-GET-PROP ( -- )  OPA OPB GET-PROP STORE ;
: Z-GET-PROP-ADDR ( -- )  OPA OPB FIND-PROP DROP STORE ;
: Z-GET-NEXT-PROP ( -- )  OPA OPB NEXT-PROP STORE ;
: Z-ADD ( -- )  OPA OPB + STORE ;
: Z-SUB ( -- )  OPA OPB - STORE ;
: Z-MUL ( -- )  SOPA SOPB * STORE ;
: Z-DIV ( -- )  SOPA SOPB ZDIV STORE ;
: Z-MOD ( -- )  SOPA SOPB ZMOD STORE ;
: Z-CALL-S ( -- )  FETCH CALL ;
: Z-CALL-N ( -- )  -1 CALL ;
: Z-NOTHING ( -- ) ;
: Z-THROW ( -- )  OPB TO FP#  OPA RETURN ;

\ One operand
: Z-JZ ( -- )  OPA 0= BRANCH ;
: Z-GET-SIBLING ( -- )  OPA SIBLING@ DUP STORE 0<> BRANCH ;
: Z-GET-CHILD ( -- )  OPA CHILD@ DUP STORE 0<> BRANCH ;
: Z-GET-PARENT ( -- )  OPA PARENT@ STORE ;
: Z-GET-PROP-LEN ( -- )  OPA PROP-LEN STORE ;
: Z-INC ( -- )  OPA VAR@ 1+ OPA VAR! ;
: Z-DEC ( -- )  OPA VAR@ 1- OPA VAR! ;
: Z-PRINT-ADDR ( -- )  OPA ZDECODE DROP ;
: Z-REMOVE-OBJ ( -- )  OPA REMOVE-OBJ ;
: Z-PRINT-OBJ ( -- )  OPA PRINT-OBJ ;
: Z-RET ( -- )  OPA RETURN ;
: Z-JUMP ( -- )  PC SOPA + 2 - TO PC ;
: Z-PRINT-PADDR ( -- )  OPA UNPACK-S ZDECODE DROP ;
: Z-LOAD ( -- )  OPA VAR@ STORE ;
: Z-NOT/CALL ( -- )  ZVER 5 < IF OPA INVERT STORE ELSE -1 CALL THEN ;

\ No operands
: Z-RTRUE ( -- )  1 RETURN ;
: Z-RFALSE ( -- )  0 RETURN ;
: Z-PRINT ( -- )  PC ZDECODE TO PC ;
: Z-PRINT-RET ( -- )  Z-PRINT 13 ZCHAR-OUT 1 RETURN ;
: Z-SAVE ( -- )  ZVER 5 < IF ZSAVE ELSE -1105 THROW THEN ;
: Z-RESTORE ( -- )  ZVER 5 < IF ZRESTORE ELSE -1105 THROW THEN ;
: Z-RESTART ( -- )  ZRESTART ;
: Z-RET-POPPED ( -- )  ZPOP RETURN ;
: Z-POP/CATCH ( -- )  ZVER 5 < IF ZPOP DROP ELSE FP# STORE THEN ;
: Z-QUIT ( -- )  QUIT-CODE THROW ;
: Z-NEW-LINE ( -- )  13 ZCHAR-OUT ;
: Z-SHOW-STATUS ( -- )  SHOW-STATUS ;
: Z-VERIFY ( -- )  TRUE BRANCH ;

\ Variable operands
: Z-CALL-VS ( -- )  FETCH CALL ;
: Z-STOREW ( -- )  OPC OPA OPB 2* + $FFFF AND ZW! ;
: Z-STOREB ( -- )  OPC OPA OPB + $FFFF AND ZB! ;
: Z-PUT-PROP ( -- )  OPA OPB OPC PUT-PROP ;
: Z-READ ( -- )  ZVER 4 < IF SHOW-STATUS THEN  ZREAD ;
: Z-PRINT-CHAR ( -- )  OPA ZCHAR-OUT ;
: Z-PRINT-NUM ( -- )  OPA PRINT-NUM ;
: Z-RANDOM ( -- )
  SOPA DUP 0> IF RND 1+ ELSE DROP 0 THEN STORE ;     \ 0 or less: seeding, which is left to the clock
: Z-PUSH ( -- )  OPA ZPUSH ;
: Z-PULL ( -- )  ZPOP OPA VAR! ;
: Z-SPLIT-WINDOW ( -- )
  OPA SROWS 3 - STATUS-ROWS - MIN TO UPPER
  ZVER 3 = IF UPPER 0 ?DO I STATUS-ROWS + CLEAR-ROW LOOP THEN
  SROWS 0 DO I TOUCH LOOP ;
: Z-SET-WINDOW ( -- )  OPA 1 AND TO WINDOW  WINDOW IF 0 TO UROW 0 TO UCOL THEN ;
: Z-ERASE-WINDOW ( -- )
  SOPA CASE
    -1 OF 0 TO UPPER CLEAR-SCREEN ENDOF
    -2 OF CLEAR-SCREEN ENDOF
    0 OF SROWS LOWER-TOP ?DO I CLEAR-ROW LOOP 0 TO LCOL ENDOF
    1 OF LOWER-TOP STATUS-ROWS ?DO I CLEAR-ROW LOOP ENDOF
  ENDCASE ;
: Z-ERASE-LINE ( -- )
  WINDOW IF UROW UPPER < IF STATUS-ROWS UROW + DUP UCOL CHAR-AT SCOLS UCOL - BLANK TOUCH THEN THEN ;
: Z-SET-CURSOR ( -- )  WINDOW IF OPA 1- 0 MAX TO UROW  OPB 1- 0 MAX TO UCOL THEN ;
: Z-GET-CURSOR ( -- )
  WINDOW IF UROW 1+ UCOL 1+ ELSE SROWS LOWER-TOP - LCOL 1+ THEN  OPA 2 + ZW!  OPA ZW! ;
: Z-SET-TEXT-STYLE ( -- )  OPA ?DUP IF STYLE OR ELSE 0 THEN TO STYLE ;
: Z-OUTPUT-STREAM ( -- )
  SOPA CASE
    1 OF TRUE TO SCREEN-ON ENDOF
    -1 OF FALSE TO SCREEN-ON ENDOF
    3 OF #MEMS 16 < IF 0 OPB ZW!  OPB #MEMS CELLS MEM-STREAMS + !  #MEMS 1+ TO #MEMS THEN ENDOF
    -3 OF #MEMS IF #MEMS 1- TO #MEMS THEN ENDOF
  ENDCASE ;
: Z-READ-CHAR ( -- )  ZVER 4 < IF SHOW-STATUS THEN  READ-CHAR ;
: Z-SCAN-TABLE ( -- )   \ x table len [form]: where x is in the table, or 0
  {: | form step addr :}
  NOPS 3 > IF 3 OP ELSE $82 THEN TO form  form $7F AND TO step  OPB TO addr
  OPC 0 ?DO
    form $80 AND IF addr ZW@ ELSE addr ZB@ THEN OPA = IF addr STORE TRUE BRANCH UNLOOP EXIT THEN
    addr step + TO addr
  LOOP 0 STORE FALSE BRANCH ;
: Z-NOT ( -- )  OPA INVERT STORE ;
: Z-TOKENISE ( -- )
  OPA OPB  NOPS 2 > IF OPC ELSE 0 THEN  NOPS 3 > IF 3 OP ELSE 0 THEN  TOKENISE ;
: Z-ENCODE-TEXT ( -- )   \ text length from coded
  OPA OPC + OPB 0 ?DO DUP I + ZB@ TBUF I + C! LOOP DROP
  TBUF OPB ENCODE  6 0 DO ENCODED I + C@ 3 OP I + ZB! LOOP ;
: Z-COPY-TABLE ( -- )   \ first second size
  {: | f t n :}
  OPA TO f  OPB TO t  OPC S16 TO n
  t 0= IF n ABS 0 ?DO 0 f I + ZB! LOOP EXIT THEN
  n 0< t f < OR IF n ABS 0 ?DO f I + ZB@ t I + ZB! LOOP EXIT THEN   \ forwards
  n 0> IF 0 n 1- DO f I + ZB@ t I + ZB! -1 +LOOP THEN ;               \ backwards: they overlap
: Z-PRINT-TABLE ( -- )   \ text width height skip
  {: | a w h sk :}
  OPA TO a  OPB TO w  NOPS 2 > IF OPC ELSE 1 THEN TO h  NOPS 3 > IF 3 OP ELSE 0 THEN TO sk
  h 0 ?DO
    I IF WINDOW IF UROW 1+ TO UROW  UCOL w - 0 MAX TO UCOL ELSE 13 ZCHAR-OUT THEN THEN
    w 0 ?DO a ZB@ ZCHAR-OUT  a 1+ TO a LOOP
    a sk + TO a
  LOOP ;
: Z-CHECK-ARG-COUNT ( -- )  OPA THIS-FRAME 2 CELLS + @ > 0= BRANCH ;

\ Extended
: Z-SAVE-EXT ( -- )  ZSAVE ;
: Z-RESTORE-EXT ( -- )  ZRESTORE ;
: Z-LOG-SHIFT ( -- )  SOPB DUP 0< IF NEGATE OPA SWAP RSHIFT ELSE OPA SWAP LSHIFT THEN STORE ;
: Z-ART-SHIFT ( -- )  SOPB DUP 0< IF NEGATE SOPA SWAP 0 ?DO 2/ LOOP ELSE SOPA SWAP LSHIFT THEN STORE ;
: Z-SET-FONT ( -- )  OPA DUP 1 = SWAP 4 = OR IF 1 ELSE 0 THEN STORE ;
: Z-SAVE-UNDO ( -- )  $FFFF STORE ;      \ undo is not offered
: Z-RESTORE-UNDO ( -- )  0 STORE ;
: Z-PRINT-UNICODE ( -- )  OPA DUP 32 127 WITHIN IF ELSE DROP [CHAR] ? THEN ZCHAR-OUT ;
: Z-CHECK-UNICODE ( -- )  OPA 32 127 WITHIN IF 3 ELSE 0 THEN STORE ;

\ ---------------------------------------------------------------- running

: BAD-OP ( -- )  -1105 THROW ;
CREATE OP0-TABLE 16 CELLS ALLOT   CREATE OP1-TABLE 16 CELLS ALLOT
CREATE OP2-TABLE 32 CELLS ALLOT   CREATE OPV-TABLE 32 CELLS ALLOT   CREATE OPE-TABLE 16 CELLS ALLOT
: FILL-TABLE ( table n -- )  0 ?DO ['] BAD-OP OVER I CELLS + ! LOOP DROP ;
OP0-TABLE 16 FILL-TABLE  OP1-TABLE 16 FILL-TABLE  OP2-TABLE 32 FILL-TABLE
OPV-TABLE 32 FILL-TABLE  OPE-TABLE 16 FILL-TABLE
: OP! ( xt table n -- )  CELLS + ! ;
' Z-JE OP2-TABLE 1 OP!   ' Z-JL OP2-TABLE 2 OP!   ' Z-JG OP2-TABLE 3 OP!
' Z-DEC-CHK OP2-TABLE 4 OP!   ' Z-INC-CHK OP2-TABLE 5 OP!   ' Z-JIN OP2-TABLE 6 OP!
' Z-TEST OP2-TABLE 7 OP!   ' Z-OR OP2-TABLE 8 OP!   ' Z-AND OP2-TABLE 9 OP!
' Z-TEST-ATTR OP2-TABLE 10 OP!   ' Z-SET-ATTR OP2-TABLE 11 OP!   ' Z-CLEAR-ATTR OP2-TABLE 12 OP!
' Z-STORE OP2-TABLE 13 OP!   ' Z-INSERT-OBJ OP2-TABLE 14 OP!   ' Z-LOADW OP2-TABLE 15 OP!
' Z-LOADB OP2-TABLE 16 OP!   ' Z-GET-PROP OP2-TABLE 17 OP!   ' Z-GET-PROP-ADDR OP2-TABLE 18 OP!
' Z-GET-NEXT-PROP OP2-TABLE 19 OP!   ' Z-ADD OP2-TABLE 20 OP!   ' Z-SUB OP2-TABLE 21 OP!
' Z-MUL OP2-TABLE 22 OP!   ' Z-DIV OP2-TABLE 23 OP!   ' Z-MOD OP2-TABLE 24 OP!
' Z-CALL-S OP2-TABLE 25 OP!   ' Z-CALL-N OP2-TABLE 26 OP!   ' Z-NOTHING OP2-TABLE 27 OP!
' Z-THROW OP2-TABLE 28 OP!
' Z-JZ OP1-TABLE 0 OP!   ' Z-GET-SIBLING OP1-TABLE 1 OP!   ' Z-GET-CHILD OP1-TABLE 2 OP!
' Z-GET-PARENT OP1-TABLE 3 OP!   ' Z-GET-PROP-LEN OP1-TABLE 4 OP!   ' Z-INC OP1-TABLE 5 OP!
' Z-DEC OP1-TABLE 6 OP!   ' Z-PRINT-ADDR OP1-TABLE 7 OP!   ' Z-CALL-S OP1-TABLE 8 OP!
' Z-REMOVE-OBJ OP1-TABLE 9 OP!   ' Z-PRINT-OBJ OP1-TABLE 10 OP!   ' Z-RET OP1-TABLE 11 OP!
' Z-JUMP OP1-TABLE 12 OP!   ' Z-PRINT-PADDR OP1-TABLE 13 OP!   ' Z-LOAD OP1-TABLE 14 OP!
' Z-NOT/CALL OP1-TABLE 15 OP!
' Z-RTRUE OP0-TABLE 0 OP!   ' Z-RFALSE OP0-TABLE 1 OP!   ' Z-PRINT OP0-TABLE 2 OP!
' Z-PRINT-RET OP0-TABLE 3 OP!   ' Z-NOTHING OP0-TABLE 4 OP!   ' Z-SAVE OP0-TABLE 5 OP!
' Z-RESTORE OP0-TABLE 6 OP!   ' Z-RESTART OP0-TABLE 7 OP!   ' Z-RET-POPPED OP0-TABLE 8 OP!
' Z-POP/CATCH OP0-TABLE 9 OP!   ' Z-QUIT OP0-TABLE 10 OP!   ' Z-NEW-LINE OP0-TABLE 11 OP!
' Z-SHOW-STATUS OP0-TABLE 12 OP!   ' Z-VERIFY OP0-TABLE 13 OP!   ' Z-VERIFY OP0-TABLE 15 OP!
' Z-CALL-VS OPV-TABLE 0 OP!   ' Z-STOREW OPV-TABLE 1 OP!   ' Z-STOREB OPV-TABLE 2 OP!
' Z-PUT-PROP OPV-TABLE 3 OP!   ' Z-READ OPV-TABLE 4 OP!   ' Z-PRINT-CHAR OPV-TABLE 5 OP!
' Z-PRINT-NUM OPV-TABLE 6 OP!   ' Z-RANDOM OPV-TABLE 7 OP!   ' Z-PUSH OPV-TABLE 8 OP!
' Z-PULL OPV-TABLE 9 OP!   ' Z-SPLIT-WINDOW OPV-TABLE 10 OP!   ' Z-SET-WINDOW OPV-TABLE 11 OP!
' Z-CALL-VS OPV-TABLE 12 OP!   ' Z-ERASE-WINDOW OPV-TABLE 13 OP!   ' Z-ERASE-LINE OPV-TABLE 14 OP!
' Z-SET-CURSOR OPV-TABLE 15 OP!   ' Z-GET-CURSOR OPV-TABLE 16 OP!   ' Z-SET-TEXT-STYLE OPV-TABLE 17 OP!
' Z-NOTHING OPV-TABLE 18 OP!   ' Z-OUTPUT-STREAM OPV-TABLE 19 OP!   ' Z-NOTHING OPV-TABLE 20 OP!
' Z-NOTHING OPV-TABLE 21 OP!   ' Z-READ-CHAR OPV-TABLE 22 OP!   ' Z-SCAN-TABLE OPV-TABLE 23 OP!
' Z-NOT OPV-TABLE 24 OP!   ' Z-CALL-N OPV-TABLE 25 OP!   ' Z-CALL-N OPV-TABLE 26 OP!
' Z-TOKENISE OPV-TABLE 27 OP!   ' Z-ENCODE-TEXT OPV-TABLE 28 OP!   ' Z-COPY-TABLE OPV-TABLE 29 OP!
' Z-PRINT-TABLE OPV-TABLE 30 OP!   ' Z-CHECK-ARG-COUNT OPV-TABLE 31 OP!
' Z-SAVE-EXT OPE-TABLE 0 OP!   ' Z-RESTORE-EXT OPE-TABLE 1 OP!   ' Z-LOG-SHIFT OPE-TABLE 2 OP!
' Z-ART-SHIFT OPE-TABLE 3 OP!   ' Z-SET-FONT OPE-TABLE 4 OP!   ' Z-SAVE-UNDO OPE-TABLE 9 OP!
' Z-RESTORE-UNDO OPE-TABLE 10 OP!   ' Z-PRINT-UNICODE OPE-TABLE 11 OP!   ' Z-CHECK-UNICODE OPE-TABLE 12 OP!
: STEP ( -- )   \ one instruction
  DECODE
  FORM CASE
    0 OF OPCODE CELLS OP0-TABLE + @ EXECUTE ENDOF
    1 OF OPCODE CELLS OP1-TABLE + @ EXECUTE ENDOF
    2 OF OPCODE CELLS OP2-TABLE + @ EXECUTE ENDOF
    3 OF OPCODE CELLS OPV-TABLE + @ EXECUTE ENDOF
    OPCODE 16 < IF OPCODE CELLS OPE-TABLE + @ EXECUTE ELSE BAD-OP THEN
  ENDCASE ;
: RUN ( -- )  BEGIN STEP AGAIN ;

\ ---------------------------------------------------------------- opening a story

CREATE HEAD-BUF 64 ALLOT
: BE@ ( addr -- w )  DUP C@ 8 LSHIFT SWAP 1+ C@ OR ;
: CLOSE-STORY ( -- )
  DYN ?DUP IF FREE DROP 0 TO DYN THEN  PAGES ?DUP IF FREE DROP 0 TO PAGES THEN
  TAGS ?DUP IF FREE DROP 0 TO TAGS THEN  STORY ?DUP IF CLOSE-FILE DROP 0 TO STORY THEN ;
: OPEN-STORY ( c-addr u -- ior )
  0 TO DYN 0 TO PAGES 0 TO TAGS 0 TO STORY
  R/O OPEN-FILE ?DUP IF NIP EXIT THEN TO STORY
  STORY FILE-SIZE DROP D>S TO STORY-SIZE
  HEAD-BUF 64 STORY READ-FILE NIP IF -1107 EXIT THEN
  HEAD-BUF C@ DUP 3 < OVER 6 = OR SWAP 8 > OR IF -1106 EXIT THEN
  HEAD-BUF 14 + BE@ TO #DYN  #DYN 64 < #DYN STORY-SIZE > OR IF -1107 EXIT THEN
  #DYN ALLOCATE IF DROP -1108 EXIT THEN TO DYN
  LOAD-DYNAMIC
  32 TO #PAGES
  BEGIN #PAGES /PAGE * ALLOCATE IF DROP #PAGES 2/ TO #PAGES FALSE ELSE TO PAGES TRUE THEN
    #PAGES 4 < OR UNTIL
  PAGES 0= IF -1108 EXIT THEN
  #PAGES CELLS ALLOCATE IF DROP -1108 EXIT THEN TO TAGS
  TAGS #PAGES CELLS -1 FILL
  READ-HEADER  0 ;
: WHY$ ( code -- c-addr u )
  CASE
    -1101 OF S" The story's stack overflowed" ENDOF
    -1102 OF S" The story took more off its stack than it put on" ENDOF
    -1103 OF S" Routines called each other too deeply" ENDOF
    -1104 OF S" The story divided by zero" ENDOF
    -1105 OF S" An instruction this Z-machine does not know" ENDOF
    -1106 OF S" Versions 3, 4, 5, 7 and 8 can be played" ENDOF
    -1107 OF S" That is not a story file" ENDOF
    -1108 OF S" Not enough memory for that story" ENDOF
    S" The story stopped with an error" ROT
  ENDCASE ;

\ Story files: .z3 .z4 .z5 .z7 .z8 and .dat, in apps/games/stories/
40 CONSTANT MAX-STORIES
CREATE STORY-NAMES MAX-STORIES 32 * ALLOT   0 VALUE #STORIES
CREATE STORY-PATH 80 ALLOT
: STORY-FILE? ( c-addr u -- flag )   \ name.z3 ... name.z8, or name.dat
  DUP 5 < IF 2DROP FALSE EXIT THEN
  + 4 - {: e :}
  e C@ [CHAR] . = IF
    e 1+ C@ >UPPER [CHAR] D =  e 2 + C@ >UPPER [CHAR] A = AND  e 3 + C@ >UPPER [CHAR] T = AND EXIT
  THEN
  e 1+ C@ [CHAR] . =  e 2 + C@ >UPPER [CHAR] Z = AND  e 3 + C@ [CHAR] 3 [CHAR] 9 WITHIN AND ;
[DEFINED] DIR-OPEN [IF]
CREATE DIR-NAME 64 ALLOT
: FIND-STORIES ( -- )
  0 TO #STORIES
  S" apps/games/stories" DIR-OPEN IF DROP EXIT THEN {: d :}
  BEGIN DIR-NAME 64 d DIR-READ 0= AND WHILE
    DIR-NAME SWAP 2DUP STORY-FILE? #STORIES MAX-STORIES < AND
    IF #STORIES 32 * STORY-NAMES + 32 PLACE-MAX  #STORIES 1+ TO #STORIES ELSE 2DROP THEN
  REPEAT DROP
  d DIR-CLOSE DROP ;
[ELSE]
: FIND-STORIES ( -- )  0 TO #STORIES ;
[THEN]
: NAME-ROW ( i row -- )  >R 32 * STORY-NAMES + COUNT 0 R> 2SWAP 53 AT-FIELD ;
: BASE-NAME ( c-addr u -- )   \ the name without its extension, for saved games
  {: a u | k :}
  u TO k  BEGIN k IF a k + 1- C@ [CHAR] . <> ELSE FALSE THEN WHILE k 1- TO k REPEAT
  k 0= IF u ELSE k 1- THEN  a SWAP STORY-NAME 32 PLACE-MAX ;
: CHOOSE-STORY ( -- flag )   \ a story into STORY-PATH and STORY-NAME
  FIND-STORIES
  #STORIES 0= IF
    BLACK FILL-SCREEN BLACK TEXT-BG ! S" Z-machine" TITLE-BAR
    WHITE COLOR 0 2 S" Put story files (.z3, .z5, .z8 ...) in the folder" AT-TEXT
    0 3 S" apps/games/stories on the SD card." AT-TEXT
    S" A story's file name:" S" " 30 ASK-EDIT 0= IF 2DROP FALSE EXIT THEN  TRIM
    DUP 0= IF 2DROP FALSE EXIT THEN
  ELSE
    BLACK FILL-SCREEN BLACK TEXT-BG ! S" Choose a story" TITLE-BAR
    S" Up/Down choose, Enter plays it, Esc leaves" KEY-BAR
    2 TO LIST-ROW  22 TO LIST-ROWS  0 TO LIST-TOP
    #STORIES 0 ['] NAME-ROW LIST-PICK K-ENTER <> IF DROP FALSE EXIT THEN
    32 * STORY-NAMES + COUNT
  THEN
  2DUP BASE-NAME
  $CLEAR S" apps/games/stories/" $+ $+ $@ STORY-PATH 80 PLACE-MAX TRUE ;

: START-STORY ( -- )   \ the machine as the story begins, after OPEN-STORY
  0 TO STYLE  0 TO UPPER  0 TO WINDOW  0 TO #MEMS  TRUE TO SCREEN-ON  0 TO SINCE-INPUT
  FALSE TO TO-STRING
  SET-HEADER  6 ZW@ TO PC  0 TO ZSP  0 TO FP#  0 FRAME /FRAME CELLS ERASE ;
: PLAY-STORY ( -- )
  BLACK FILL-SCREEN BLACK TEXT-BG !
  START-STORY  CLEAR-SCREEN  FLUSH
  ['] RUN CATCH  FLUSH
  DUP QUIT-CODE = IF DROP S" The story has ended. Any key" NOTE-BAR
  ELSE $CLEAR WHY$ $+ S"  (at " $+ PC N>$ $+ S" ). Any key" $+ $@ NOTE-BAR THEN
  GETKEY DROP ;
: ZMACHINE ( -- )
  APP-SCREEN
  CHOOSE-STORY IF
    STORY-PATH COUNT OPEN-STORY ?DUP IF WHY$ NOTE-BAR GETKEY DROP ELSE PLAY-STORY THEN
    CLOSE-STORY
  THEN
  END-APP-SCREEN ;
