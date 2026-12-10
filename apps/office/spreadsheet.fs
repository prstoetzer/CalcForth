\ spreadsheet.fs -- a spreadsheet: 26 columns (A-Z) and 99 rows of numbers,
\ text and formulas, saved as CSV files.
\   INCLUDE apps/office/spreadsheet.fs   then   SPREADSHEET
\ Typing starts a new entry in the chosen cell; Enter changes what is
\ there. A formula starts with =, as  =B2*1.2  or  =SUM(A1:A9)/COUNT(A1:A9)
\ Operators: + - * / ^, comparisons = <> < > <= >= (1 for true, 0 for false)
\ and brackets. Cells: A1, or $A$1 to keep it when copied. Functions: SUM
\ AVERAGE MIN MAX COUNT (of ranges like A1:C5 and of values), ABS SQRT INT
\ ROUND(x,n) MOD(a,b) POWER(a,b) IF(test,a,b) PI() SIN COS TAN ASIN ACOS ATAN
\ (radians) LN LOG EXP.
\ Keys: arrows, PgUp/PgDn, Home (column A), Tab; Del empties a cell;
\ Ctrl+K cuts a cell and Ctrl+P copies it; Ctrl+U puts it (its cell names
\ move to match); Ctrl+D copies it down to a row, Ctrl+R across to a
\ column; Ctrl+G (or F5) goes to a cell; Ctrl+W sets a column's width,
\ Ctrl+F its decimal places; Ctrl+S (or F2) saves, Ctrl+O (or F3) opens,
\ Ctrl+N starts a new sheet, Ctrl+E saves the values only; F1 the keys; Esc.
\ A file is saved as CSV with the formulas in it (other spreadsheets read
\ them as formulas); widths and decimal places are not kept.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/files.fs
DECIMAL

\ ---------------------------------------------------------------- cells

26 CONSTANT #COLS   99 CONSTANT #ROWS   600 CONSTANT #SLOTS
CREATE INDEX #COLS #ROWS * 2* ALLOT          \ for each cell, its slot (0 for an empty cell)
CREATE S-TEXT #SLOTS 1+ CELLS ALLOT          \ what was typed, in the text store
CREATE S-LEN #SLOTS 1+ CELLS ALLOT
CREATE S-VAL #SLOTS 1+ FLOATS ALLOT          \ its value
CREATE S-KIND #SLOTS 1+ ALLOT                \ 0 free, 1 number, 2 text, 3 formula
CREATE S-ERR #SLOTS 1+ ALLOT                 \ what went wrong in a formula (0 nothing)
CREATE S-DONE #SLOTS 1+ ALLOT                \ worked out in this recalculation?
16384 CONSTANT /STORE   0 VALUE STORE   0 VALUE #STORE   \ the text, in memory from the heap
CREATE COL-W #COLS ALLOT   CREATE COL-DEC #COLS ALLOT
0 VALUE SHEET-CHANGED

: CELL# ( col row -- n )  #COLS * + ;                     \ col 0-25, row 0-98
: SLOT@ ( col row -- slot )  CELL# 2* INDEX + W@ ;
: SLOT! ( slot col row -- )  CELL# 2* INDEX + W! ;
: KIND ( slot -- kind )  S-KIND + C@ ;
: TEXT@ ( slot -- c-addr u )  DUP CELLS S-TEXT + @ STORE + SWAP CELLS S-LEN + @ ;
: VAL@ ( slot -- ) ( F: -- r )  FLOATS S-VAL + F@ ;
: VAL! ( slot -- ) ( F: r -- )  FLOATS S-VAL + F! ;
: COMPACT ( -- )   \ the text store, with the text of emptied cells taken out
  0 {: n :}
  #SLOTS 1+ 1 ?DO I KIND IF
      I TEXT@ STORE n + SWAP MOVE  n I CELLS S-TEXT + !  I CELLS S-LEN + @ n + TO n THEN LOOP
  n TO #STORE ;
: STORE+ ( c-addr u -- offset | -1 )   \ keep some text
  DUP #STORE + /STORE > IF COMPACT THEN
  DUP #STORE + /STORE > IF 2DROP -1 EXIT THEN
  #STORE >R STORE R@ + SWAP DUP #STORE + TO #STORE MOVE R> ;
: FREE-SLOT ( -- slot | 0 )
  #SLOTS 1+ 1 ?DO I KIND 0= IF I UNLOOP EXIT THEN LOOP 0 ;
: CLEAR-CELL ( col row -- )
  2DUP SLOT@ ?DUP IF 0 SWAP S-KIND + C! THEN  0 -ROT SLOT! ;
: SET-CELL ( c-addr u kind col row -- flag )   \ false if there is no room
  {: a u k c r | s off :}
  c r CLEAR-CELL
  u 0= IF TRUE EXIT THEN
  FREE-SLOT DUP 0= IF EXIT THEN TO s
  a u STORE+ DUP 0< IF DROP FALSE EXIT THEN TO off
  off s CELLS S-TEXT + !  u s CELLS S-LEN + !  k s S-KIND + C!  0 s S-ERR + C!
  s c r SLOT!
  k 1 = IF a u >FLOAT 0= IF 0E0 THEN s VAL! THEN
  TRUE ;
\ What was typed into a cell: a formula (=...), a number, or text ('text
\ keeps a number as text)
: ENTER-CELL ( c-addr u col row -- flag )
  {: c r :} TRIM
  DUP 0= IF 2DROP c r CLEAR-CELL TRUE EXIT THEN
  OVER C@ [CHAR] = = IF 3 c r SET-CELL EXIT THEN
  OVER C@ [CHAR] ' = IF 1 /STRING 2 c r SET-CELL EXIT THEN
  2DUP >FLOAT IF FDROP 1 ELSE 2 THEN c r SET-CELL ;
: CLEAR-SHEET ( -- )
  INDEX #COLS #ROWS * 2* ERASE  S-KIND #SLOTS 1+ ERASE  0 TO #STORE
  COL-W #COLS 10 FILL  COL-DEC #COLS 255 FILL  FALSE TO SHEET-CHANGED ;

\ ---------------------------------------------------------------- formulas

\ The formula being read runs from P to PE; its value goes to the float
\ stack, and the first thing that goes wrong to ERR. MUTED reads a part
\ without counting it (the other choice of an IF)
0 VALUE P   0 VALUE PE   0 VALUE ERR   0 VALUE NOT-READY   0 VALUE MUTED
1 CONSTANT E-DIV   2 CONSTANT E-REF   3 CONSTANT E-NAME   4 CONSTANT E-CYCLE
5 CONSTANT E-SYNTAX   6 CONSTANT E-VALUE
: FAIL ( code -- )  MUTED ERR OR IF DROP ELSE TO ERR THEN ;
: PEEK ( -- char | 0 )  P PE < IF P C@ ELSE 0 THEN ;
: SKIP-BL ( -- )  BEGIN PEEK BL = WHILE P 1+ TO P REPEAT ;
: NEXT? ( char -- flag )   \ is the next character this one? If so, past it
  SKIP-BL PEEK >UPPER = DUP IF P 1+ TO P THEN ;
: LETTER? ( char -- flag )  >UPPER [CHAR] A [CHAR] Z 1+ WITHIN ;
: DIGIT-CHAR? ( char -- flag )  [CHAR] 0 [CHAR] 9 1+ WITHIN ;
\ A cell's name at P, as [$]letter[$]digits: its column and row from 0.
\ ABS-C and ABS-R say which parts had a $; REF-OK, whether the row is on
\ the sheet (if not, row 0 is given)
0 VALUE ABS-C   0 VALUE ABS-R   0 VALUE REF-OK
: REF? ( -- col row true | false )
  SKIP-BL P {: start | c r :}
  FALSE TO ABS-C  FALSE TO ABS-R
  PEEK [CHAR] $ = IF P 1+ TO P  TRUE TO ABS-C THEN
  PEEK LETTER? 0= IF start TO P FALSE EXIT THEN
  PEEK >UPPER [CHAR] A - TO c  P 1+ TO P
  PEEK [CHAR] $ = IF P 1+ TO P  TRUE TO ABS-R THEN
  PEEK DIGIT-CHAR? 0= IF start TO P FALSE EXIT THEN
  0 BEGIN PEEK DIGIT-CHAR? WHILE 10 * PEEK [CHAR] 0 - + P 1+ TO P REPEAT 1- TO r
  PEEK LETTER? PEEK [CHAR] ( = OR IF start TO P FALSE EXIT THEN
  r 0 #ROWS WITHIN DUP TO REF-OK 0= IF E-REF FAIL 0 TO r THEN
  c r TRUE ;
: CELL-VAL ( col row -- ) ( F: -- r )   \ 0 for an empty cell or text
  SLOT@ DUP 0= IF DROP 0E0 EXIT THEN
  DUP KIND 3 = IF
    DUP S-DONE + C@ 0= IF DROP MUTED 0= IF TRUE TO NOT-READY THEN 0E0 EXIT THEN
    DUP S-ERR + C@ ?DUP IF FAIL THEN THEN
  DUP KIND 2 = IF DROP 0E0 EXIT THEN  VAL@ ;
DEFER EXPR
\ Ranges and lists of values, for SUM and the like
FVALUES ACC
0 VALUE N-VALS   0 VALUE FN   0 VALUE V-START   0 VALUE V-C   0 VALUE V-R
: TAKE ( F: r -- )   \ one more value for the function
  N-VALS 0= IF TO ACC ELSE
    FN 2 = IF ACC FMIN ELSE FN 3 = IF ACC FMAX ELSE ACC F+ THEN THEN TO ACC THEN
  N-VALS 1+ TO N-VALS ;
: TAKE-CELL ( col row -- )   \ empty cells and text are left out
  2DUP SLOT@ DUP 0= IF DROP 2DROP EXIT THEN KIND 2 = IF 2DROP EXIT THEN  CELL-VAL TAKE ;
: TAKE-RANGE ( c1 r1 c2 r2 -- )
  {: c1 r1 c2 r2 :}
  c2 c1 MAX 1+ c1 c2 MIN ?DO r2 r1 MAX 1+ r1 r2 MIN ?DO J I TAKE-CELL LOOP LOOP ;
: VALUES ( -- )   \ ranges and expressions, with commas between
  BEGIN
    P TO V-START
    REF? IF TO V-R TO V-C
      [CHAR] : NEXT? IF REF? IF V-C V-R 2SWAP TAKE-RANGE ELSE E-SYNTAX FAIL THEN
      ELSE V-START TO P EXPR TAKE THEN
    ELSE EXPR TAKE THEN
    [CHAR] , NEXT? 0=
  UNTIL ;
: OPEN? ( -- flag )  [CHAR] ( NEXT? DUP 0= IF E-SYNTAX FAIL THEN ;
: CLOSE ( -- )   \ a ) -- which can be left out at the end
  [CHAR] ) NEXT? 0= IF PEEK IF E-SYNTAX FAIL THEN THEN ;
: RANGE-FN ( fn -- ) ( F: -- r )   \ 1 SUM, 2 MIN, 3 MAX, 4 AVERAGE, 5 COUNT
  ACC  FN N-VALS 2>R  TO FN  0 TO N-VALS  0E0 TO ACC
  OPEN? IF VALUES CLOSE THEN
  FN 5 = IF N-VALS S>F ELSE N-VALS 0= IF FN 4 = IF E-DIV FAIL THEN 0E0 ELSE
    ACC FN 4 = IF N-VALS S>F F/ THEN THEN THEN
  2R> TO N-VALS TO FN  FSWAP TO ACC ;
: ARGS1 ( F: -- x )  OPEN? IF EXPR CLOSE ELSE 0E0 THEN ;
: ARGS2 ( F: -- a b )
  OPEN? IF EXPR [CHAR] , NEXT? IF EXPR ELSE E-SYNTAX FAIL 0E0 THEN CLOSE ELSE 0E0 0E0 THEN ;
: QUIET-EXPR ( -- )   \ read an expression, but take no notice of it
  MUTED ERR NOT-READY >R 2>R  TRUE TO MUTED  EXPR FDROP  2R> R> TO NOT-READY TO ERR TO MUTED ;
: IF-FN ( F: -- r )   \ IF(test, a, b): only the part chosen counts
  OPEN? 0= IF 0E0 EXIT THEN
  EXPR F0= 0=  [CHAR] , NEXT? 0= IF E-SYNTAX FAIL THEN
  IF EXPR  [CHAR] , NEXT? IF QUIET-EXPR THEN
  ELSE QUIET-EXPR  [CHAR] , NEXT? IF EXPR ELSE 0E0 THEN THEN CLOSE ;
CREATE FNAME$ 12 ALLOT
: FROUND-AWAY ( F: r -- r' )   \ to the nearest whole number, halves away from 0
  FDUP F0< IF FNEGATE 0.5E0 F+ FLOOR FNEGATE ELSE 0.5E0 F+ FLOOR THEN ;
: FN? ( c-addr u -- flag )  FNAME$ COUNT COMPARE 0= ;
: POSITIVE ( F: x -- x' )  FDUP F0> 0= IF E-VALUE FAIL FDROP 1E0 THEN ;
: FUNC ( F: -- r )   \ a function, by the name in FNAME$
  S" SUM" FN? IF 1 RANGE-FN EXIT THEN        S" MIN" FN? IF 2 RANGE-FN EXIT THEN
  S" MAX" FN? IF 3 RANGE-FN EXIT THEN        S" COUNT" FN? IF 5 RANGE-FN EXIT THEN
  S" AVERAGE" FN? S" AVG" FN? OR IF 4 RANGE-FN EXIT THEN
  S" ABS" FN? IF ARGS1 FABS EXIT THEN
  S" SQRT" FN? IF ARGS1 FDUP F0< IF E-VALUE FAIL FABS THEN FSQRT EXIT THEN
  S" INT" FN? IF ARGS1 FLOOR EXIT THEN
  S" ROUND" FN? IF ARGS2 F>S 0 MAX 10 MIN S>F 10E0 FSWAP F** FSWAP FOVER F* FROUND-AWAY FSWAP F/ EXIT THEN
  S" MOD" FN? IF ARGS2 FDUP F0= IF E-DIV FAIL FDROP FDROP 0E0 EXIT THEN
    FOVER FOVER F/ FLOOR F* F- EXIT THEN
  S" POWER" FN? IF ARGS2 F** EXIT THEN
  S" IF" FN? IF IF-FN EXIT THEN
  S" PI" FN? IF [CHAR] ( NEXT? IF CLOSE THEN PI EXIT THEN
  S" SIN" FN? IF ARGS1 FSIN EXIT THEN        S" COS" FN? IF ARGS1 FCOS EXIT THEN
  S" TAN" FN? IF ARGS1 FTAN EXIT THEN        S" ATAN" FN? IF ARGS1 FATAN EXIT THEN
  S" ASIN" FN? IF ARGS1 FASIN EXIT THEN      S" ACOS" FN? IF ARGS1 FACOS EXIT THEN
  S" LN" FN? IF ARGS1 POSITIVE FLN EXIT THEN S" LOG" FN? IF ARGS1 POSITIVE FLOG EXIT THEN
  S" EXP" FN? IF ARGS1 FEXP EXIT THEN
  E-NAME FAIL  [CHAR] ( NEXT? IF VALUES CLOSE THEN  0E0 ;
: NUMBER-AT ( F: -- r )   \ digits, a point, an exponent
  P {: start :}
  BEGIN PEEK DIGIT-CHAR? PEEK [CHAR] . = OR WHILE P 1+ TO P REPEAT
  PEEK >UPPER [CHAR] E = P 1+ PE < AND IF
    P 1+ C@ DUP DIGIT-CHAR? OVER [CHAR] - = OR SWAP [CHAR] + = OR IF
      P 2 + TO P  BEGIN PEEK DIGIT-CHAR? WHILE P 1+ TO P REPEAT THEN THEN
  start P OVER - >FLOAT 0= IF E-SYNTAX FAIL 0E0 THEN ;
: NAME-AT ( -- c-addr u )   \ a function's name
  P BEGIN PEEK DUP LETTER? SWAP DIGIT-CHAR? OR WHILE P 1+ TO P REPEAT P OVER - ;
: PRIMARY ( F: -- r )
  SKIP-BL PEEK
  DUP [CHAR] ( = IF DROP P 1+ TO P EXPR CLOSE EXIT THEN
  DUP DIGIT-CHAR? OVER [CHAR] . = OR IF DROP NUMBER-AT EXIT THEN
  DUP [CHAR] # = IF DROP E-REF FAIL P 5 + PE MIN TO P 0E0 EXIT THEN     \ #REF! from a copy
  DUP LETTER? OVER [CHAR] $ = OR IF DROP
    REF? IF CELL-VAL EXIT THEN
    NAME-AT 11 MIN FNAME$ PLACE  FNAME$ COUNT BOUNDS ?DO I C@ >UPPER I C! LOOP  FUNC EXIT THEN
  DROP E-SYNTAX FAIL 0E0 ;
: UNARY ( F: -- r )
  [CHAR] - NEXT? IF RECURSE FNEGATE EXIT THEN
  [CHAR] + NEXT? IF RECURSE EXIT THEN  PRIMARY ;
: POWER ( F: -- r )  UNARY [CHAR] ^ NEXT? IF RECURSE F** THEN ;
: TERM ( F: -- r )
  POWER BEGIN
    [CHAR] * NEXT? IF POWER F* ELSE
    [CHAR] / NEXT? IF POWER FDUP F0= IF E-DIV FAIL FDROP FDROP 0E0 ELSE F/ THEN ELSE EXIT THEN THEN
  AGAIN ;
: SUM-EXPR ( F: -- r )
  TERM BEGIN
    [CHAR] + NEXT? IF TERM F+ ELSE
    [CHAR] - NEXT? IF TERM F- ELSE EXIT THEN THEN
  AGAIN ;
: BOOL ( flag -- ) ( F: -- r )  IF 1E0 ELSE 0E0 THEN ;
: COMPARISON ( F: -- r )   \ gives 1 for true, 0 for false
  SUM-EXPR
  [CHAR] < NEXT? IF [CHAR] = NEXT? IF SUM-EXPR F> 0= ELSE
    [CHAR] > NEXT? IF SUM-EXPR F<> ELSE SUM-EXPR F< THEN THEN BOOL EXIT THEN
  [CHAR] > NEXT? IF [CHAR] = NEXT? IF SUM-EXPR F< 0= ELSE SUM-EXPR F> THEN BOOL EXIT THEN
  [CHAR] = NEXT? IF SUM-EXPR F= BOOL THEN ;
' COMPARISON IS EXPR

: EVAL-SLOT ( slot -- )   \ a formula worked out, unless it needs cells not yet worked out
  {: s :}
  s TEXT@ 1 /STRING  OVER + TO PE TO P  0 TO ERR  FALSE TO NOT-READY  FALSE TO MUTED
  EXPR  SKIP-BL  P PE < IF E-SYNTAX FAIL THEN
  NOT-READY IF FDROP EXIT THEN
  FDUP FDUP F= 0= IF E-VALUE FAIL THEN
  s VAL!  ERR s S-ERR + C!  1 s S-DONE + C! ;
: RECALC ( -- )   \ in passes, until no more can be worked out; what is left goes round in a circle
  #SLOTS 1+ 1 ?DO I KIND 3 = 0= 1 AND I S-DONE + C! LOOP
  BEGIN
    FALSE
    #ROWS 0 DO #COLS 0 DO I J SLOT@ ?DUP IF
      DUP KIND 3 = OVER S-DONE + C@ 0= AND IF DUP EVAL-SLOT S-DONE + C@ IF DROP TRUE THEN ELSE DROP THEN
    THEN LOOP LOOP
  0= UNTIL
  #SLOTS 1+ 1 ?DO I KIND 3 = I S-DONE + C@ 0= AND IF
    E-CYCLE I S-ERR + C!  0E0 I VAL!  1 I S-DONE + C! THEN LOOP ;

\ ---------------------------------------------------------------- numbers as text

CREATE NUM-BUF 40 ALLOT   0 VALUE #NUM   CREATE DIGS 20 ALLOT
: N-C ( char -- )  #NUM 39 < IF NUM-BUF #NUM + C!  #NUM 1+ TO #NUM ELSE DROP THEN ;
: N-S ( c-addr u -- )  BOUNDS ?DO I C@ N-C LOOP ;
: FIXED ( places -- ) ( F: r -- )   \ r with that many decimal places, into NUM-BUF
  0 TO #NUM  >R
  FDUP F0< FABS  R@ 0 ?DO 10E0 F* LOOP  FROUND-AWAY F>D
  2DUP OR 0= IF ROT DROP FALSE -ROT THEN      \ no "-0"
  ROT IF [CHAR] - N-C THEN
  <# R@ 0 ?DO # LOOP  R> IF [CHAR] . HOLD THEN #S #> N-S ;
: SCI ( room -- ) ( F: r -- )   \ as 1.234E12, as many digits as fit in room characters
  {: room | neg m e :}
  FDUP F0< TO neg  FABS  9 TO m
  BEGIN
    FDUP DIGS m 1+ REPRESENT 2DROP 1- TO e
    neg 1 AND 2 + m IF m 1+ + THEN  e N>$ NIP +  room >  m 0> AND
  WHILE m 1- TO m REPEAT
  FDROP
  BEGIN m IF DIGS m + C@ [CHAR] 0 = ELSE FALSE THEN WHILE m 1- TO m REPEAT
  0 TO #NUM  neg IF [CHAR] - N-C THEN
  DIGS C@ N-C  m IF [CHAR] . N-C  DIGS 1+ m N-S THEN
  [CHAR] E N-C  e N>$ N-S ;
: STRIP ( -- )   \ the zeros at the end of the decimals, and a point left at the end
  0 #NUM 0 ?DO NUM-BUF I + C@ [CHAR] . = OR LOOP 0= IF EXIT THEN
  BEGIN #NUM IF NUM-BUF #NUM + 1- C@ [CHAR] 0 = ELSE FALSE THEN WHILE #NUM 1- TO #NUM REPEAT
  #NUM IF NUM-BUF #NUM + 1- C@ [CHAR] . = IF #NUM 1- TO #NUM THEN THEN ;
: AUTO ( room -- ) ( F: r -- )   \ as many decimals as fit, without zeros at the end
  {: room | places :}
  FDUP F0= IF FDROP 0 TO #NUM [CHAR] 0 N-C EXIT THEN
  FDUP FABS FDUP 1E15 F< 0= 1E-4 F< OR IF room SCI EXIT THEN
  FDUP FABS FLOG FLOOR F>S 1+ 1 MAX                   ( digits before the point )
  FDUP F0< 1 AND OVER +  room SWAP - 1- 10 MIN  15 ROT - MIN  0 MAX TO places
  BEGIN FDUP places FIXED  #NUM room > places 0> AND WHILE places 1- TO places REPEAT
  STRIP  #NUM room > IF room SCI ELSE FDROP THEN ;
\ A number in a column width wide with dec decimal places (255: as many as
\ fit), or #### if it does not fit
: GENERAL$ ( width dec -- c-addr u ) ( F: r -- )
  SWAP 1- 1 MAX {: dec room :}
  dec 255 = IF room AUTO ELSE
    FDUP FABS 1E15 F< IF dec FIXED ELSE room SCI THEN THEN
  #NUM room > IF NUM-BUF room [CHAR] # FILL  room TO #NUM THEN
  NUM-BUF #NUM ;
: ERR$ ( code -- c-addr u )   \ an error as shown in a cell
  CASE 1 OF S" #DIV/0!" ENDOF  2 OF S" #REF!" ENDOF  3 OF S" #NAME?" ENDOF
    4 OF S" #CYCLE!" ENDOF  5 OF S" #ERROR!" ENDOF  S" #NUM!" ROT ENDCASE ;
: ERR-TEXT ( code -- c-addr u )   \ ... and in words
  CASE 1 OF S" Division by zero" ENDOF
    2 OF S" A cell name that is not on the sheet" ENDOF
    3 OF S" A function this spreadsheet does not have" ENDOF
    4 OF S" The formula depends on itself" ENDOF
    5 OF S" The formula is not written correctly" ENDOF
    S" No answer (a square root of a negative number?)" ROT ENDCASE ;

\ ---------------------------------------------------------------- copying cells

\ A formula moved by dc columns and dr rows: its cell names move too, except
\ the parts with a $; names that would leave the sheet become #REF!
CREATE MOVED 256 ALLOT   0 VALUE #MOVED
: M-C ( char -- )  #MOVED 255 < IF MOVED #MOVED + C!  #MOVED 1+ TO #MOVED ELSE DROP THEN ;
: M-S ( c-addr u -- )  BOUNDS ?DO I C@ M-C LOOP ;
: NAME-CHAR? ( char -- flag )
  DUP LETTER? OVER DIGIT-CHAR? OR OVER [CHAR] $ = OR SWAP [CHAR] . = OR ;
: OUT-REF ( col row -- )   \ a cell's name into MOVED, keeping the $ parts
  {: c r :}
  c 0 #COLS WITHIN r 0 #ROWS WITHIN AND 0= IF S" #REF!" M-S EXIT THEN
  ABS-C IF [CHAR] $ M-C THEN  [CHAR] A c + M-C
  ABS-R IF [CHAR] $ M-C THEN  r 1+ N>$ M-S ;
: MOVE-REFS ( c-addr u dc dr -- c-addr' u' )
  {: a u dc dr | prev start :}
  0 TO #MOVED  a TO P  a u + TO PE  BL TO prev  TRUE TO MUTED
  BEGIN P PE < WHILE
    P C@ BL <> prev NAME-CHAR? 0= AND IF
      P TO start
      REF? IF
        REF-OK IF SWAP ABS-C 0= IF dc + THEN SWAP ABS-R 0= IF dr + THEN OUT-REF
        ELSE 2DROP start P OVER - M-S THEN
        P 1- C@ TO prev
      ELSE P C@ DUP M-C TO prev  P 1+ TO P THEN
    ELSE P C@ DUP M-C TO prev  P 1+ TO P THEN
  REPEAT
  FALSE TO MUTED  MOVED #MOVED ;
: COPY-CELL ( c1 r1 c2 r2 -- flag )   \ false if there was no room
  {: c1 r1 c2 r2 | s :}
  c1 r1 SLOT@ TO s
  s 0= IF c2 r2 CLEAR-CELL TRUE EXIT THEN
  s KIND 3 = IF s TEXT@ c2 c1 - r2 r1 - MOVE-REFS
  ELSE 0 TO #MOVED  s TEXT@ M-S  MOVED #MOVED THEN
  s KIND c2 r2 SET-CELL ;

\ ---------------------------------------------------------------- the screen
\ Row 0 the title, 1 the chosen cell and what is in it, 2 the columns'
\ letters, 3-23 the cells (with their rows' numbers in the first three
\ characters), 24 the chosen cell's value in full

0 VALUE CUR-C   0 VALUE CUR-R   0 VALUE LEFT   0 VALUE TOP   0 VALUE LAST-COL
21 CONSTANT #SHOWN
CREATE FNAME 80 ALLOT   0 FNAME C!
CREATE ROW-TEXT 54 ALLOT   CREATE ROW-KIND 54 ALLOT   \ a row of cells as it is shown
: WIDTH ( col -- n )  COL-W + C@ ;
: LAST-SHOWN ( -- col )   \ the last column that fits on the screen, from LEFT
  0 LEFT {: x c :}
  BEGIN c #COLS < IF x c WIDTH + 50 > 0= ELSE FALSE THEN WHILE x c WIDTH + TO x  c 1+ TO c REPEAT
  c 1- LEFT MAX ;
: COL-X ( col -- x )  0 SWAP LEFT ?DO I WIDTH + LOOP ;
: SHOW-CURSOR ( -- )   \ scroll so that the chosen cell is on the screen
  CUR-R TOP < IF CUR-R TO TOP THEN
  CUR-R TOP #SHOWN + < 0= IF CUR-R #SHOWN - 1+ TO TOP THEN
  CUR-C LEFT < IF CUR-C TO LEFT THEN
  BEGIN CUR-C LAST-SHOWN > WHILE LEFT 1+ TO LEFT REPEAT
  LAST-SHOWN TO LAST-COL ;
: CELL-NAME ( col row -- c-addr u )  <$ SWAP [CHAR] A + $C+ 1+ N>$ $+ $> ;
: SHOWN$ ( slot col -- c-addr u kind )   \ a cell as it is shown: 1 a number, 2 text, 3 an error
  {: s c :}
  s KIND 2 = IF s TEXT@ 2 EXIT THEN
  s S-ERR + C@ ?DUP IF ERR$ 3 EXIT THEN
  s VAL@ c WIDTH c COL-DEC + C@ GENERAL$ 1 ;
: PUT ( c-addr u x kind -- )   \ into the row being built, cut at its end
  {: a u x k :}
  u 50 x - MIN 0 MAX TO u
  a ROW-TEXT x + u MOVE  ROW-KIND x + u k FILL ;
: SPAN ( col row -- n )   \ room for text: the cell, and the empty cells after it on the screen
  {: c r | n :}
  c WIDTH 1- TO n
  c 1+ BEGIN DUP LAST-COL 1+ < IF DUP r SLOT@ 0= ELSE FALSE THEN WHILE DUP WIDTH n + TO n 1+ REPEAT DROP
  n ;
: BUILD-ROW ( row -- )
  {: r | x s k :}
  ROW-TEXT 50 BLANK  ROW-KIND 50 ERASE  0 TO x
  LAST-COL 1+ LEFT ?DO
    I r SLOT@ TO s
    s IF
      s KIND 2 = IF s TEXT@ I r SPAN MIN x 2 PUT
      ELSE s I SHOWN$ TO k  I WIDTH 1- OVER - x + k PUT THEN
    THEN
    I WIDTH x + TO x
  LOOP ;
: KIND-COLOR ( kind -- color )
  CASE 2 OF LIGHT-GRAY ENDOF 3 OF ORANGE ENDOF WHITE SWAP ENDCASE ;
: DRAW-ROW ( row -- )   \ on the screen
  {: r | y x0 k cx :}
  r TOP - 3 + TO y
  r CUR-R = IF CYAN TEXT-BG ! BLACK ELSE DARK-GRAY TEXT-BG ! LIGHT-GRAY THEN COLOR
  $CLEAR r 1+ N>$ 2 $RIGHT  0 y 3 $AT-FIELD
  r #ROWS < IF r BUILD-ROW ELSE ROW-TEXT 50 BLANK ROW-KIND 50 ERASE THEN
  BLACK TEXT-BG !  0 TO x0
  BEGIN x0 50 < WHILE
    ROW-KIND x0 + C@ TO k
    x0 BEGIN 1+ DUP 50 < IF DUP ROW-KIND + C@ k = ELSE FALSE THEN 0= UNTIL
    k KIND-COLOR COLOR  x0 3 + y ROW-TEXT x0 + 3 PICK x0 - AT-TEXT
    TO x0
  REPEAT
  r CUR-R = CUR-C LEFT LAST-COL 1+ WITHIN AND IF
    CUR-C COL-X TO cx
    CYAN TEXT-BG ! BLACK COLOR  cx 3 + y ROW-TEXT cx + CUR-C WIDTH 1- 50 cx - MIN AT-TEXT
    BLACK TEXT-BG !
  THEN ;
: DRAW-HEADERS ( -- )   \ the columns' letters
  DARK-GRAY TEXT-BG ! LIGHT-GRAY COLOR  0 2 S"    " AT-TEXT
  0 {: x :}
  LAST-COL 1+ LEFT ?DO
    I CUR-C = IF CYAN TEXT-BG ! BLACK ELSE DARK-GRAY TEXT-BG ! LIGHT-GRAY THEN COLOR
    $CLEAR I WIDTH 1- 2/ $SPACES  [CHAR] A I + $C+  x 3 + 2 I WIDTH $AT-FIELD
    I WIDTH x + TO x
  LOOP
  x 50 < IF DARK-GRAY TEXT-BG ! LIGHT-GRAY COLOR  x 3 + 2 S" " 50 x - AT-FIELD THEN
  BLACK TEXT-BG ! ;
: DRAW-INFO ( -- )   \ the chosen cell: what is in it, and its value
  BLACK TEXT-BG !  YELLOW COLOR  0 1 CUR-C CUR-R CELL-NAME 4 AT-FIELD
  WHITE COLOR  4 1 CUR-C CUR-R SLOT@ ?DUP IF TEXT@ ELSE S" " THEN 49 AT-FIELD
  $CLEAR CUR-C CUR-R SLOT@ ?DUP IF
    DUP KIND 3 = IF DUP S-ERR + C@ ?DUP IF NIP ERR-TEXT $+ ELSE S" = " $+ VAL@ 30 255 GENERAL$ $+ THEN
    ELSE DROP THEN THEN
  LIGHT-GRAY COLOR  0 24 53 $AT-FIELD ;
: DRAW-TITLE ( -- )
  $CLEAR S" Spreadsheet  " $+  FNAME C@ IF FNAME COUNT ELSE S" (a new sheet)" THEN $+
  SHEET-CHANGED IF S"  *" $+ THEN  $@ TITLE-BAR ;
: SS-KEYS ( -- )  S" F1 keys  ^S save  ^O open  ^P copy  ^U paste  Esc" KEY-BAR ;
: DRAW-ALL ( -- )
  SHOW-CURSOR  DRAW-TITLE  DRAW-HEADERS
  #SHOWN 0 DO TOP I + DRAW-ROW LOOP
  DRAW-INFO  SS-KEYS ;
: GO-CELL ( col row -- )   \ choose a cell, scrolling if it is off the screen
  CUR-R {: old :}  TO CUR-R TO CUR-C
  TOP LEFT SHOW-CURSOR  LEFT <> SWAP TOP <> OR IF DRAW-ALL EXIT THEN
  old DRAW-ROW  CUR-R old <> IF CUR-R DRAW-ROW THEN  DRAW-HEADERS DRAW-INFO ;
: STEP ( dc dr -- )
  CUR-R + 0 MAX #ROWS 1- MIN  SWAP CUR-C + 0 MAX #COLS 1- MIN  SWAP GO-CELL ;
: LAST-COL-OF ( row -- col | -1 )  -1 SWAP #COLS 0 DO I OVER SLOT@ IF NIP I SWAP THEN LOOP DROP ;
: LAST-ROW ( -- row | -1 )  -1 #ROWS 0 DO I LAST-COL-OF 0< 0= IF DROP I THEN LOOP ;

\ ---------------------------------------------------------------- changing cells

: FULL-NOTE ( -- )  S" The sheet is full -- any key" NOTE-BAR GETKEY DROP ;
: CHANGED! ( -- )  TRUE TO SHEET-CHANGED  RECALC ;
: EDIT-CELL ( c-addr u -- )   \ type into the chosen cell, starting from some text
  S" Enter takes it, Esc leaves the cell as it was" KEY-BAR
  200 TO LINE-MAX  DARK-GRAY TEXT-BG ! WHITE COLOR  4 1 49 EDIT-LINE  BLACK TEXT-BG !  0 TO LINE-MAX
  IF CUR-C CUR-R ENTER-CELL IF CHANGED!  CUR-R 1+ #ROWS 1- MIN TO CUR-R ELSE FULL-NOTE THEN
  ELSE 2DROP THEN
  DRAW-ALL ;
: CLEAR-HERE ( -- )  CUR-C CUR-R SLOT@ IF CUR-C CUR-R CLEAR-CELL CHANGED! DRAW-ALL THEN ;
CREATE CLIP 256 ALLOT   0 VALUE #CLIP   0 VALUE CLIP-KIND   0 VALUE CLIP-C   0 VALUE CLIP-R
: COPY ( -- )   \ the chosen cell, to put somewhere with PASTE
  CUR-C CUR-R SLOT@ ?DUP IF DUP TEXT@ 255 MIN DUP TO #CLIP CLIP SWAP MOVE  KIND TO CLIP-KIND
  ELSE 0 TO CLIP-KIND THEN  CUR-C TO CLIP-C  CUR-R TO CLIP-R
  S" Copied: Ctrl+U puts it in the chosen cell" NOTE-BAR ;
: CUT ( -- )  COPY  CUR-C CUR-R SLOT@ IF CUR-C CUR-R CLEAR-CELL CHANGED! DRAW-ALL THEN
  S" Cut: Ctrl+U puts it in the chosen cell" NOTE-BAR ;
: PASTE ( -- )
  CLIP-KIND 0= IF CUR-C CUR-R CLEAR-CELL ELSE
    CLIP-KIND 3 = IF CLIP #CLIP CUR-C CLIP-C - CUR-R CLIP-R - MOVE-REFS
    ELSE 0 TO #MOVED CLIP #CLIP M-S MOVED #MOVED THEN
    CLIP-KIND CUR-C CUR-R SET-CELL 0= IF FULL-NOTE THEN THEN
  CHANGED! DRAW-ALL ;
: NUMBER? ( c-addr u -- n true | false )
  TRIM DUP 0= IF 2DROP FALSE EXIT THEN  0 0 2SWAP >NUMBER NIP IF 2DROP FALSE EXIT THEN  D>S TRUE ;
: COPY-DOWN ( last -- )
  1+ CUR-R 1+ ?DO CUR-C CUR-R CUR-C I COPY-CELL 0= IF FULL-NOTE LEAVE THEN LOOP ;
: COPY-ACROSS ( last -- )
  1+ CUR-C 1+ ?DO CUR-C CUR-R I CUR-R COPY-CELL 0= IF FULL-NOTE LEAVE THEN LOOP ;
: FILL-DOWN ( -- )
  S" Copy this cell down to which row? (a number)" ASK-LINE
  IF NUMBER? IF 1- #ROWS 1- MIN COPY-DOWN CHANGED! THEN ELSE 2DROP THEN  DRAW-ALL ;
: FILL-ACROSS ( -- )
  S" Copy this cell across to which column? (a letter)" ASK-LINE
  IF TRIM IF C@ >UPPER [CHAR] A - DUP 0 #COLS WITHIN IF COPY-ACROSS CHANGED! ELSE DROP THEN
    ELSE DROP THEN ELSE 2DROP THEN  DRAW-ALL ;
: GO-TO ( -- )
  S" Go to which cell? (such as B12)" ASK-LINE IF
    TRIM OVER + TO PE TO P  TRUE TO MUTED  REF? FALSE TO MUTED
    IF REF-OK IF TO CUR-R TO CUR-C ELSE 2DROP THEN THEN
  ELSE 2DROP THEN  DRAW-ALL ;
: SET-WIDTH ( -- )
  $CLEAR S" Width of column " $+ [CHAR] A CUR-C + $C+ S"  (3 to 40):" $+ $@ ASK-LINE
  IF NUMBER? IF 3 MAX 40 MIN CUR-C COL-W + C! THEN ELSE 2DROP THEN  DRAW-ALL ;
: SET-DECIMALS ( -- )
  $CLEAR S" Decimal places for column " $+ [CHAR] A CUR-C + $C+ S"  (0-10; none: as many as fit):" $+
  $@ ASK-LINE IF 2DUP TRIM NIP 0= IF 2DROP 255 CUR-C COL-DEC + C! ELSE
    NUMBER? IF 0 MAX 10 MIN CUR-C COL-DEC + C! THEN THEN ELSE 2DROP THEN  DRAW-ALL ;

\ ---------------------------------------------------------------- files

\ CSV: a line for each row, the cells between commas, in quotes if they
\ hold a comma or a quote. Formulas are kept; text that would be read
\ back as a number or a formula starts with '
0 VALUE VALUES-ONLY   0 VALUE OUT-FILE
CREATE QQ 34 C, 34 C,
: W ( c-addr u -- )  OUT-FILE WRITE-FILE DROP ;
: HAS-CHAR? ( c-addr u char -- flag )  -ROT BOUNDS ?DO DUP I C@ = IF DROP TRUE UNLOOP EXIT THEN LOOP DROP FALSE ;
: QUOTES? ( c-addr u -- flag )   \ does a cell need quotes: a comma, a quote, a space at an end?
  DUP 0= IF 2DROP FALSE EXIT THEN
  2DUP [CHAR] , HAS-CHAR? >R  2DUP 34 HAS-CHAR? >R
  OVER C@ BL = >R  + 1- C@ BL =  R> OR R> OR R> OR ;
: W-FIELD ( c-addr u -- )   \ a cell, in quotes if it needs them
  2DUP QUOTES? 0= IF W EXIT THEN
  QQ 1 W  BOUNDS ?DO I C@ 34 = IF QQ 2 W ELSE I 1 W THEN LOOP  QQ 1 W ;
: DATA? ( c-addr u -- flag )   \ would this text be read back as a number or a formula?
  OVER C@ DUP [CHAR] = = SWAP [CHAR] ' = OR IF 2DROP TRUE EXIT THEN
  >FLOAT DUP IF FDROP THEN ;
: CELL-FIELD ( col row -- )
  SLOT@ ?DUP 0= IF EXIT THEN {: s :}
  s KIND 3 = VALUES-ONLY AND IF
    s S-ERR + C@ ?DUP IF ERR$ W ELSE s VAL@ 24 255 GENERAL$ W THEN EXIT THEN
  s KIND 2 = VALUES-ONLY 0= AND IF s TEXT@ DATA? IF
      0 TO #MOVED  S" '" M-S  s TEXT@ M-S  MOVED #MOVED W-FIELD EXIT THEN THEN
  s TEXT@ W-FIELD ;
: WRITE-CSV ( fileid -- )
  TO OUT-FILE
  LAST-ROW 1+ 0 ?DO
    I LAST-COL-OF 1+ 0 ?DO  I IF S" ," W THEN  I J CELL-FIELD  LOOP
    S" " OUT-FILE WRITE-LINE DROP
  LOOP ;
CREATE CSV-LINE 2050 ALLOT   CREATE FIELD 256 ALLOT   0 VALUE #FIELD   0 VALUE IN-C
: F-C ( char -- )  #FIELD 255 < IF FIELD #FIELD + C!  #FIELD 1+ TO #FIELD ELSE DROP THEN ;
: NEXT-FIELD ( c-addr u -- c-addr' u' )   \ the first cell of a line into FIELD; the rest
  0 TO #FIELD  FALSE {: quoted :}
  BEGIN DUP WHILE
    OVER C@
    quoted IF
      DUP 34 = IF DROP
        DUP 1 > IF OVER 1+ C@ 34 = ELSE FALSE THEN IF 34 F-C 1 /STRING ELSE FALSE TO quoted THEN
      ELSE F-C THEN
    ELSE
      DUP [CHAR] , = IF DROP 1 /STRING EXIT THEN
      DUP 34 = #FIELD 0= AND IF DROP TRUE TO quoted ELSE F-C THEN
    THEN
    1 /STRING
  REPEAT ;
: READ-CSV ( fileid -- flag )   \ false if it did not all fit
  {: f | r ok :}
  TRUE TO ok
  BEGIN r #ROWS < IF CSV-LINE 2048 f READ-LINE 0= AND ELSE 0 FALSE THEN WHILE
    CSV-LINE SWAP  0 TO IN-C
    BEGIN
      NEXT-FIELD
      IN-C #COLS < IF FIELD #FIELD IN-C r ENTER-CELL 0= IF FALSE TO ok THEN THEN
      IN-C 1+ TO IN-C
    DUP 0= UNTIL 2DROP
    r 1+ TO r
  REPEAT DROP  ok ;
: HOME-SHEET ( -- )  0 TO CUR-C 0 TO CUR-R 0 TO LEFT 0 TO TOP ;
: LOAD-SHEET ( c-addr u -- flag )
  R/O OPEN-FILE IF DROP S" There is no such file -- any key" NOTE-BAR GETKEY DROP FALSE EXIT THEN
  CLEAR-SHEET  DUP READ-CSV SWAP CLOSE-FILE DROP
  0= IF S" Not all of it fitted in the sheet -- any key" NOTE-BAR GETKEY DROP THEN
  RECALC  FALSE TO SHEET-CHANGED  HOME-SHEET  TRUE ;
: SAVE-TO ( c-addr u -- flag )
  2DUP ['] WRITE-CSV SAVE-SAFELY IF 2DROP S" Could not save it -- any key" NOTE-BAR GETKEY DROP FALSE EXIT THEN
  2DUP FNAME 80 PLACE-MAX  RECENT+  FALSE TO SHEET-CHANGED  TRUE ;
: SAVE-AS ( -- flag )
  S" Save as (a name on the SD card, such as budget.csv):" FNAME COUNT 79 ASK-EDIT 0= IF 2DROP FALSE EXIT THEN
  TRIM DUP 0= IF 2DROP FALSE EXIT THEN  SAVE-TO ;
: SAVE ( -- flag )  FNAME C@ IF FNAME COUNT SAVE-TO ELSE SAVE-AS THEN ;
: EXPORT ( -- )   \ the values, without formulas, for another program
  S" Save the values only, as:" S" values.csv" 79 ASK-EDIT IF TRIM DUP IF
      TRUE TO VALUES-ONLY  ['] WRITE-CSV SAVE-SAFELY  FALSE TO VALUES-ONLY
      IF S" Could not save it -- any key" ELSE S" Saved -- any key" THEN NOTE-BAR GETKEY DROP
    ELSE 2DROP THEN ELSE 2DROP THEN ;
: KEEP? ( -- flag )   \ before the sheet goes: saved if wanted; false to stay with it
  SHEET-CHANGED 0= IF TRUE EXIT THEN
  S" Save the changes? Y yes, N no, Esc stay" NOTE-BAR GETKEY >UPPER
  DUP [CHAR] Y = IF DROP SAVE EXIT THEN  [CHAR] N = ;
: OPEN-SHEET ( -- )
  KEEP? IF S" Open a sheet" S" " PICK-FILE IF 2DUP LOAD-SHEET IF FNAME 80 PLACE-MAX  FNAME COUNT RECENT+
      ELSE 2DROP THEN ELSE 2DROP THEN THEN
  BLACK FILL-SCREEN DRAW-ALL ;
: NEW-SHEET ( -- )  KEEP? IF CLEAR-SHEET 0 FNAME C! HOME-SHEET THEN  DRAW-ALL ;

\ ---------------------------------------------------------------- the spreadsheet

: SS-HELP ( -- )
  S" The spreadsheet's keys" TEXT-PAGE
  S" Arrows, Tab, PgUp, PgDn, Home, End   move" PAGE-LINE
  S" Type                 a new entry for the cell" PAGE-LINE
  S" Enter                change what is in it" PAGE-LINE
  S" Del, Backspace       empty it" PAGE-LINE
  S" Ctrl+K, Ctrl+P       cut, copy the cell" PAGE-LINE
  S" Ctrl+U               put it here (cell names move)" PAGE-LINE
  S" Ctrl+D, Ctrl+R       copy it down, across" PAGE-LINE
  S" Ctrl+G or F5         go to a cell" PAGE-LINE
  S" Ctrl+W, Ctrl+F       column width, decimal places" PAGE-LINE
  S" Ctrl+S or F2         save (as CSV)" PAGE-LINE
  S" Ctrl+O or F3         open a sheet" PAGE-LINE
  S" Ctrl+N               a new sheet" PAGE-LINE
  S" Ctrl+E               save the values only" PAGE-LINE
  S" Esc                  leave" PAGE-LINE
  S" " PAGE-LINE
  S" Formulas start with =   =A1*2   =SUM(B1:B9)" PAGE-LINE
  S" =IF(A1>0,1,-1) is 1 when A1 is over 0, else -1" PAGE-LINE
  S" SUM AVERAGE MIN MAX COUNT ABS SQRT INT ROUND MOD" PAGE-LINE
  S" POWER IF PI SIN COS TAN ASIN ACOS ATAN LN LOG EXP" PAGE-LINE
  S" Angles are in radians." PAGE-LINE
  S" $A$1 stays the same when a formula is copied." PAGE-LINE
  S" To keep a number as text, start it with '" PAGE-LINE
  WAIT-PAGE  BLACK FILL-SCREEN DRAW-ALL ;
: SHEET-LOOP ( -- )
  BLACK FILL-SCREEN DRAW-ALL
  BEGIN
    GETKEY CASE
      K-UP OF 0 -1 STEP ENDOF           K-DOWN OF 0 1 STEP ENDOF
      K-LEFT OF -1 0 STEP ENDOF         K-RIGHT OF 1 0 STEP ENDOF
      K-TAB OF 1 0 STEP ENDOF
      K-PRIOR OF 0 #SHOWN NEGATE STEP ENDOF   K-NEXT OF 0 #SHOWN STEP ENDOF
      K-HOME OF CUR-C IF 0 CUR-R ELSE 0 0 THEN GO-CELL ENDOF
      K-END OF CUR-R LAST-COL-OF 0 MAX CUR-R GO-CELL ENDOF
      K-ENTER OF CUR-C CUR-R SLOT@ ?DUP IF TEXT@ ELSE S" " THEN EDIT-CELL ENDOF
      K-BS OF CLEAR-HERE ENDOF          127 OF CLEAR-HERE ENDOF
      K-DELETE OF CLEAR-HERE ENDOF
      11 OF CUT ENDOF                   16 OF COPY ENDOF
      21 OF PASTE ENDOF
      4 OF FILL-DOWN ENDOF              18 OF FILL-ACROSS ENDOF
      7 OF GO-TO ENDOF                  K-F5 OF GO-TO ENDOF
      23 OF SET-WIDTH ENDOF             6 OF SET-DECIMALS ENDOF
      19 OF SAVE DROP DRAW-ALL ENDOF    K-F2 OF SAVE DROP DRAW-ALL ENDOF
      15 OF OPEN-SHEET ENDOF            K-F3 OF OPEN-SHEET ENDOF
      14 OF NEW-SHEET ENDOF             5 OF EXPORT DRAW-ALL ENDOF
      K-F1 OF SS-HELP ENDOF
      K-ESC OF KEEP? IF EXIT THEN DRAW-ALL ENDOF
      DUP BL 127 WITHIN IF DUP PAD C!  PAD 1 EDIT-CELL THEN
    ENDCASE
  AGAIN ;
: SHEET-START ( -- flag )   \ memory for the text, a new sheet
  /STORE ALLOCATE IF DROP FALSE EXIT THEN TO STORE
  S" apps/office/recent-sheet.txt" LOAD-RECENT
  CLEAR-SHEET  0 FNAME C!  HOME-SHEET  0 TO CLIP-KIND  TRUE ;
: SHEET-FILE ( c-addr u -- )   \ work on a sheet in a file
  SHEET-START 0= IF 2DROP ." Not enough memory" CR EXIT THEN
  APP-SCREEN  2DUP LOAD-SHEET IF 2DUP FNAME 80 PLACE-MAX RECENT+ ELSE 2DROP THEN
  SHEET-LOOP  END-APP-SCREEN  STORE FREE DROP ;
: SPREADSHEET ( -- )   \ choose a sheet to open, or Esc for a new one
  SHEET-START 0= IF ." Not enough memory" CR EXIT THEN
  APP-SCREEN
  S" Open a sheet (Esc: a new one)" S" " PICK-FILE IF 2DUP LOAD-SHEET IF FNAME 80 PLACE-MAX  FNAME COUNT RECENT+
    ELSE 2DROP THEN ELSE 2DROP THEN
  SHEET-LOOP  END-APP-SCREEN  STORE FREE DROP ;
