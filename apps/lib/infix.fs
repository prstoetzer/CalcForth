\ infix.fs -- formulas written as on paper, made into the RPN of rpn.fs:
\ 2*(3+4)^2, sin(x)/x, -x^2, 4k7 + 2k2, atan2(y, x), 5!.
\ CalcForth apps library.   REQUIRE apps/lib/infix.fs
\
\   S" sin(x)/x" INFIX>RPN THROW TYPE      \ x sin x /
\   S" 2*(3+4)^2" INFIX>RPN THROW RPN-LINE F.   \ 98.
\
\ + and - add and take away, * and / multiply and divide, ^ raises to a
\ power (from the right: 2^3^2 is 2^9), a - in front negates (-x^2 is
\ -(x^2)), ! after a number is its factorial; a name with ( ) after it is
\ an rpn.fs function, its arguments separated by commas; a name alone is a
\ constant or a variable (x, pi, e). Numbers are as rpn.fs reads them (4k7,
\ 100n, 1.5e-3). INFIX-BAD is the ior for a formula that is not one.

DECIMAL

-1060 CONSTANT INFIX-BAD
CREATE RPN-OUT 400 ALLOT   0 VALUE #RPN-OUT
0 VALUE IX   0 VALUE #IX   0 VALUE IP        \ the formula, and where reading has got to
CREATE TOK 64 ALLOT   0 VALUE TOK-KIND       \ the token: 1 number, 2 name, 3 a sign, 0 the end
0 VALUE TOK-AT                               \ where it starts in the formula
: OUT+ ( c-addr u -- )   \ a token of the RPN, with a space before it
  #RPN-OUT IF BL RPN-OUT #RPN-OUT + C!  #RPN-OUT 1+ TO #RPN-OUT THEN
  398 #RPN-OUT - MIN 0 MAX  DUP >R RPN-OUT #RPN-OUT + SWAP MOVE  R> #RPN-OUT + TO #RPN-OUT ;
: BAD ( -- )  INFIX-BAD THROW ;
: CH ( -- char )  IP #IX < IF IX IP + C@ ELSE 0 THEN ;   \ the character here, or 0 at the end
: CH+ ( -- )  IP 1+ TO IP ;
: DIGIT? ( char -- flag )  [CHAR] 0 [CHAR] 9 1+ WITHIN ;
: ALPHA? ( char -- flag )  32 OR [CHAR] a [CHAR] z 1+ WITHIN ;
: TOK+ ( char -- )  TOK C@ 62 < IF TOK COUNT + C!  TOK C@ 1+ TOK C! ELSE DROP THEN ;
: NEXT ( -- )   \ the next token into TOK
  BEGIN CH BL = CH 9 = OR WHILE CH+ REPEAT
  0 TOK C!  IP TO TOK-AT  CH 0= IF 0 TO TOK-KIND EXIT THEN
  CH DIGIT? CH [CHAR] . = OR IF 1 TO TOK-KIND   \ a number: digits, a point, SI letters, an exponent
    BEGIN CH DIGIT? CH [CHAR] . = OR CH ALPHA? OR WHILE
      CH DUP TOK+ CH+  32 OR [CHAR] e = CH [CHAR] - = CH [CHAR] + = OR AND IF CH TOK+ CH+ THEN
    REPEAT EXIT THEN
  CH ALPHA? CH [CHAR] _ = OR IF 2 TO TOK-KIND
    BEGIN CH ALPHA? CH DIGIT? OR CH [CHAR] _ = OR WHILE CH TOK+ CH+ REPEAT EXIT THEN
  3 TO TOK-KIND  CH TOK+ CH+ ;
: SIGN? ( char -- flag )  TOK-KIND 3 = IF TOK 1+ C@ = ELSE DROP FALSE THEN ;
: WANT ( char -- )  SIGN? 0= IF BAD THEN NEXT ;

DEFER EXPR
: PRIMARY ( -- )
  TOK-KIND 1 = IF TOK COUNT OUT+ NEXT EXIT THEN
  TOK-KIND 2 = IF TOK-AT TOK C@ NEXT           \ the name, kept as where it is in the formula
    [CHAR] ( SIGN? IF NEXT                     \ a function: its arguments, then its name
      [CHAR] ) SIGN? 0= IF EXPR BEGIN [CHAR] , SIGN? WHILE NEXT EXPR REPEAT THEN
      [CHAR] ) WANT THEN
    SWAP IX + SWAP OUT+ EXIT THEN
  [CHAR] ( SIGN? IF NEXT EXPR [CHAR] ) WANT EXIT THEN
  BAD ;
: POSTFIX ( -- )  PRIMARY  BEGIN [CHAR] ! SIGN? WHILE NEXT S" !" OUT+ REPEAT ;
: POWER ( -- )   \ a ^ b ^ c is a ^ (b ^ c)
  POSTFIX  [CHAR] ^ SIGN? IF NEXT [CHAR] - SIGN? IF NEXT RECURSE S" neg" OUT+ ELSE RECURSE THEN S" ^" OUT+ THEN ;
: UNARY ( -- )
  [CHAR] - SIGN? IF NEXT RECURSE S" neg" OUT+ EXIT THEN
  [CHAR] + SIGN? IF NEXT RECURSE EXIT THEN
  POWER ;
: TERM ( -- )
  UNARY
  BEGIN [CHAR] * SIGN? [CHAR] / SIGN? OR WHILE
    TOK 1+ C@ >R NEXT UNARY  R> 1 PAD C! PAD 1+ C! PAD COUNT OUT+
  REPEAT ;
: SUM ( -- )
  TERM
  BEGIN [CHAR] + SIGN? [CHAR] - SIGN? OR WHILE
    TOK 1+ C@ >R NEXT TERM  R> 1 PAD C! PAD 1+ C! PAD COUNT OUT+
  REPEAT ;
' SUM IS EXPR
: (INFIX) ( -- )  NEXT EXPR TOK-KIND IF BAD THEN ;
: INFIX>RPN ( c-addr u -- c-addr' u' ior )
  TO #IX TO IX  0 TO IP  0 TO #RPN-OUT
  ['] (INFIX) CATCH  RPN-OUT #RPN-OUT ROT ;
