\ json.fs -- reading JSON: values found by key, by place or by a path, as
\ spans of the text (nothing is copied), then made into numbers or text.
\ CalcForth apps library.   REQUIRE apps/lib/json.fs
\
\   S\" {\"a\":{\"b\":[1,2.5,\"x\"]}}" 2CONSTANT J
\   J S" a.b.1" JSON-PATH IF JSON>F F. THEN          \ 2.5
\   J S" a.b" JSON-PATH DROP JSON-ITEMS              \ the values one by one:
\   BEGIN JSON-NEXT WHILE JSON-VALUE TYPE SPACE REPEAT 2DROP   \ 1 2.5 "x"
\
\ A value is given as the text from its first character to the end of the
\ text; JSON-VALUE cuts that to the value itself. JSON>OUT writes a string's
\ text to the output buffer of text.fs, in the fonts' characters (or, with
\ JSON-RAW true, as UTF-8).

REQUIRE apps/lib/text.fs
DECIMAL

: JSON-WS ( c-addr u -- c-addr' u' )   \ past spaces and line ends
  BEGIN DUP WHILE OVER C@ BL 1+ U< WHILE 1 /STRING REPEAT THEN ;
: JSON-SKIP-STRING ( c-addr u -- c-addr' u' )   \ at a ": past the string
  1 /STRING BEGIN DUP WHILE
    OVER C@ 92 = IF 2 OVER MIN /STRING ELSE
    OVER C@ [CHAR] " = IF 1 /STRING EXIT THEN  1 /STRING THEN
  REPEAT ;
: JSON-OPEN? ( char -- flag )  DUP [CHAR] { = SWAP [CHAR] [ = OR ;
: JSON-CLOSE? ( char -- flag )  DUP [CHAR] } = SWAP [CHAR] ] = OR ;
: JSON-SKIP ( c-addr u -- c-addr' u' )   \ past one value
  JSON-WS DUP 0= IF EXIT THEN
  OVER C@ [CHAR] " = IF JSON-SKIP-STRING EXIT THEN
  OVER C@ JSON-OPEN? 0= IF                     \ a number, true, false or null
    BEGIN DUP WHILE OVER C@ DUP [CHAR] , = OVER JSON-CLOSE? OR SWAP BL 1+ U< OR 0= WHILE
      1 /STRING REPEAT THEN EXIT
  THEN
  0 {: d :}
  BEGIN DUP WHILE
    OVER C@ [CHAR] " = IF JSON-SKIP-STRING ELSE
      OVER C@ JSON-OPEN? IF d 1+ TO d THEN
      OVER C@ JSON-CLOSE? IF d 1- TO d THEN
      1 /STRING  d 0= IF EXIT THEN
    THEN
  REPEAT ;
: JSON-VALUE ( c-addr u -- c-addr u' )   \ just the value
  JSON-WS 2DUP JSON-SKIP NIP - ;
: JSON-COMMA ( c-addr u -- c-addr' u' )   \ past spaces and a comma
  JSON-WS DUP IF OVER C@ [CHAR] , = IF 1 /STRING THEN THEN ;

\ The value of a key in an object
: JSON-KEY ( c-addr u key-addr n -- c-addr' u' true | false )
  {: k n | m :}
  JSON-WS DUP 0= IF 2DROP FALSE EXIT THEN
  OVER C@ [CHAR] { <> IF 2DROP FALSE EXIT THEN
  1 /STRING
  BEGIN JSON-WS DUP WHILE
    OVER C@ [CHAR] " <> IF 2DROP FALSE EXIT THEN          \ } or something wrong
    DUP n 2 + > IF OVER 1+ n k n COMPARE 0= IF OVER n 1+ + C@ [CHAR] " = ELSE FALSE THEN
    ELSE FALSE THEN TO m
    JSON-SKIP-STRING JSON-WS DUP IF OVER C@ [CHAR] : = IF 1 /STRING THEN THEN
    m IF JSON-WS TRUE EXIT THEN
    JSON-SKIP JSON-COMMA
  REPEAT 2DROP FALSE ;
\ Value n (from 0) of an array
: JSON-ITEM ( c-addr u n -- c-addr' u' true | false )
  {: n :}
  JSON-WS DUP 0= IF 2DROP FALSE EXIT THEN
  OVER C@ [CHAR] [ <> IF 2DROP FALSE EXIT THEN
  1 /STRING
  BEGIN JSON-WS DUP WHILE
    OVER C@ [CHAR] ] = IF 2DROP FALSE EXIT THEN
    n 0= IF TRUE EXIT THEN  n 1- TO n
    JSON-SKIP JSON-COMMA
  REPEAT 2DROP FALSE ;
\ The values of an array (or an object's keys and values) one by one:
\ JSON-ITEMS gives the text inside the [ or {, and JSON-NEXT the next value
\ (cut to itself) and the text after it, until it gives false
: JSON-ITEMS ( c-addr u -- c-addr' u' )
  JSON-WS DUP IF OVER C@ JSON-OPEN? IF 1 /STRING EXIT THEN THEN + 0 ;
: JSON-NEXT ( c-addr u -- c-addr' u' value-addr value-u true | c-addr u false )
  JSON-WS DUP 0= IF FALSE EXIT THEN
  OVER C@ JSON-CLOSE? IF FALSE EXIT THEN
  2DUP JSON-VALUE 2>R  JSON-SKIP JSON-WS
  DUP IF OVER C@ [CHAR] : = IF 1 /STRING THEN THEN JSON-COMMA  2R> TRUE ;
: JSON-COUNT ( c-addr u -- n )   \ how many values an array has
  JSON-ITEMS 0 -ROT BEGIN JSON-NEXT WHILE 2DROP ROT 1+ -ROT REPEAT 2DROP ;
\ A value found by a path of keys and places: "current.temperature_2m",
\ "chart.result.0.meta"
: JSON-PATH ( c-addr u path-addr n -- c-addr' u' true | false )
  {: p pn | sl :}
  BEGIN pn WHILE
    p pn [CHAR] . INDEX-OF DUP 0< IF DROP pn THEN TO sl
    JSON-WS DUP 0= IF 2DROP FALSE EXIT THEN
    OVER C@ [CHAR] [ = IF
      0 0 p sl >NUMBER NIP IF 2DROP 2DROP FALSE EXIT THEN D>S JSON-ITEM
    ELSE p sl JSON-KEY THEN
    0= IF FALSE EXIT THEN
    sl pn < IF p sl + 1+ TO p  pn sl - 1- TO pn ELSE 0 TO pn THEN
  REPEAT TRUE ;

\ ---------------------------------------------------------------- values

: JSON>F ( c-addr u -- true | false ) ( F: -- r | )   \ a number; false for null or text
  JSON-VALUE DUP 0= IF 2DROP FALSE EXIT THEN >FLOAT ;
: JSON>N ( c-addr u -- n true | false )   \ a whole number
  JSON>F IF F>S TRUE ELSE FALSE THEN ;
: JSON-NULL? ( c-addr u -- flag )  JSON-VALUE S" null" COMPARE 0= ;
: JSON-TRUE? ( c-addr u -- flag )  JSON-VALUE S" true" COMPARE 0= ;

0 VALUE JSON-RAW   0 VALUE JSON-HI
: JSON-EMIT ( cp -- )  JSON-RAW IF UTF8 OUT-S ELSE OUT-CP THEN ;
: JSON-CP ( cp -- )   \ a code point from \u, joining a surrogate pair
  DUP $D800 $DC00 WITHIN IF TO JSON-HI EXIT THEN
  DUP $DC00 $E000 WITHIN IF
    JSON-HI IF $DC00 - JSON-HI $D800 - 10 LSHIFT OR $10000 + ELSE DROP $FFFD THEN THEN
  0 TO JSON-HI  JSON-EMIT ;
: HEX4 ( c-addr -- u true | false )   \ four hex digits
  BASE @ >R HEX  0 0 ROT 4 >NUMBER  R> BASE !  NIP IF 2DROP FALSE ELSE D>S TRUE THEN ;
: JSON-ESC ( c-addr u -- c-addr' u' )   \ at a \: the character it stands for, and past it
  DUP 2 < IF + 0 EXIT THEN
  OVER 1+ C@ CASE
    [CHAR] n OF 10 JSON-EMIT 2 /STRING ENDOF
    [CHAR] t OF 9 JSON-EMIT 2 /STRING ENDOF
    [CHAR] u OF DUP 6 < IF + 0 ELSE OVER 2 + HEX4 IF JSON-CP THEN 6 /STRING THEN ENDOF
    [CHAR] r OF 2 /STRING ENDOF   [CHAR] b OF 2 /STRING ENDOF   [CHAR] f OF 2 /STRING ENDOF
    >R OVER 1+ C@ JSON-EMIT 2 /STRING R>            \ \" \\ \/
  ENDCASE ;
\ The text of a string value; another value is written as it is
: JSON>OUT ( c-addr u -- )
  JSON-WS DUP 0= IF 2DROP EXIT THEN
  OVER C@ [CHAR] " <> IF JSON-VALUE OUT-S EXIT THEN
  0 TO JSON-HI  1 /STRING
  BEGIN DUP WHILE
    OVER C@ [CHAR] " = IF 2DROP EXIT THEN
    OVER C@ 92 = IF JSON-ESC ELSE
    JSON-RAW IF OVER C@ OUT-C 1 /STRING ELSE 2DUP UTF8-NEXT >R OUT-CP R> /STRING THEN THEN
  REPEAT 2DROP ;
\ The text of a string value as UTF-8, into a buffer
: JSON$ ( c-addr u dest size -- dest u' )
  OUT-BUF OUT-LEN OUT-MAX 2>R >R  <OUT  TRUE TO JSON-RAW JSON>OUT FALSE TO JSON-RAW
  OUT>  R> 2R> TO OUT-MAX TO OUT-LEN TO OUT-BUF ;
