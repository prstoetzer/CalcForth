\ form.fs -- worksheets: a screen of values, some typed in and the rest
\ worked out, as in a spreadsheet with one column.
\ CalcForth apps library.   REQUIRE apps/lib/form.fs
\
\ A tool lists its rows, numbered from 0, and runs the sheet with a word
\ that works out the results whenever a value changes:
\
\   0 CONSTANT VOLTS   1 CONSTANT AMPS   2 CONSTANT RES
\   : WORK ( -- )   VOLTS SET? AMPS SET? AND 0= IF RES NO-RESULT EXIT THEN
\     VOLTS VAL AMPS VAL F/ RES RESULT ;
\   : OHM ( -- )
\     S" Ohm's law" NEW-SHEET
\     S" Voltage" S" V" 4 SIG IN-ROW
\     S" Current" S" A" 4 SIG IN-ROW
\     S" Resistance" OHM$ 4 SIG OUT-ROW
\     ['] WORK RUN-SHEET ;
\
\ Values are typed with SI prefixes (4k7, 100n, 14.074M) and shown with them.

REQUIRE apps/lib/eng.fs
REQUIRE apps/lib/screen.fs
DECIMAL

0 CONSTANT ROW-IN       \ a value to type, or to be worked out
1 CONSTANT ROW-OUT      \ a result only
2 CONSTANT ROW-CHOICE   \ one of a list, changed with Left and Right
3 CONSTANT ROW-HEAD     \ a line of text
4 CONSTANT ROW-TEXT     \ text to type, such as a grid square

BEGIN-STRUCTURE /ROW
  FFIELD: ROW>VAL
  FIELD: ROW>KIND   FIELD: ROW>FMT   FIELD: ROW>STAMP  FIELD: ROW>SET
  FIELD: ROW>LABEL  FIELD: ROW>#LABEL  FIELD: ROW>UNIT  FIELD: ROW>#UNIT
  FIELD: ROW>NAMES  FIELD: ROW>#NAMES  FIELD: ROW>PARSE  FIELD: ROW>ASIS
END-STRUCTURE
21 CONSTANT MAX-ROWS
CREATE SHEET-ROWS MAX-ROWS /ROW * ALLOT
0 VALUE #ROWS   0 VALUE SEL-ROW   0 VALUE STAMPS   0 VALUE SHEET-DONE   0 VALUE WORK-XT
CREATE SHEET-TITLE 54 ALLOT   CREATE SHEET-MSG 54 ALLOT
: ROW ( n -- addr )  /ROW * SHEET-ROWS + ;

DEFER SHEET-DRAW ( -- )            \ more drawing below the rows, such as a picture
DEFER SHEET-KEY ( key -- key | 0 ) \ keys a tool handles itself (0: handled)
DEFER SHEET-HELP ( -- )            \ ? and F1

\ ---------------------------------------------------------------- building a sheet

: SIG ( n -- fmt ) ;          \ show n significant digits, with an SI prefix
: DEC ( n -- fmt )  100 + ;   \ show n decimal places, without a prefix
: PLAIN ( n -- fmt )  200 + ; \ show n significant digits, without a prefix
\ A format can also be the xt of a word ( F: r -- ) that adds the value to
\ the string being built, with its unit, in up to 31 characters.

: SHEET-KEYS-HELP ( -- )
  S" Keys" TEXT-PAGE
  S" Up, Down    choose a row" PAGE-LINE
  S" 0-9 . -     type a value; Enter takes it, Esc not" PAGE-LINE
  S" Enter       change the value in the row" PAGE-LINE
  S" Left, Right change a choice" PAGE-LINE
  S" Del, Bksp   clear the value" PAGE-LINE
  S" Esc         leave" PAGE-LINE  S" " PAGE-LINE
  S" Values can have SI prefixes: 4k7 or 4.7k, 100n," PAGE-LINE
  S" 2.2u (micro), 14.074M, 1.5G, 47R. Lengths can be" PAGE-LINE
  S" in m, cm, mm, km, ft (or '), in or mi: 66ft, 20m." PAGE-LINE
  S" A radio frequency without a prefix is in MHz." PAGE-LINE
  S" White values are typed; cyan ones are worked out." PAGE-LINE
  WAIT-PAGE ;

: NEW-SHEET ( c-addr u -- )   \ start a sheet with a title
  SHEET-TITLE 54 PLACE-MAX  0 TO #ROWS  10 TO STAMPS  0 SHEET-MSG C!  0 TO SEL-ROW
  ['] NOOP IS SHEET-DRAW  ['] NOOP IS SHEET-KEY  ['] SHEET-KEYS-HELP IS SHEET-HELP ;
: +ROW ( c-addr u unit-addr unit-u fmt kind -- )
  #ROWS MAX-ROWS = IF 2DROP 2DROP 2DROP EXIT THEN
  #ROWS ROW >R  R@ /ROW ERASE  0E0 R@ ROW>VAL F!
  R@ ROW>KIND !  R@ ROW>FMT !  R@ ROW>#UNIT !  R@ ROW>UNIT !  R@ ROW>#LABEL !  R> ROW>LABEL !
  #ROWS 1+ TO #ROWS ;
: IN-ROW ( c-addr u unit-addr unit-u fmt -- )   ROW-IN +ROW ;    \ typed, or worked out
: OUT-ROW ( c-addr u unit-addr unit-u fmt -- )  ROW-OUT +ROW ;   \ worked out
: HEAD-ROW ( c-addr u -- )  0 0 0 ROW-HEAD +ROW ;
: GAP-ROW ( -- )  0 0 HEAD-ROW ;
\ xt ( i -- c-addr u ) names choice i of count
: CHOICE-ROW ( c-addr u xt count -- )
  2>R 0 0 0 ROW-CHOICE +ROW  2R> #ROWS 1- ROW TUCK ROW>#NAMES ! ROW>NAMES ! ;
\ Text typed into a counted-string buffer of size bytes
: TEXT-ROW ( c-addr u buf size -- )
  2>R 0 0 0 ROW-TEXT +ROW  2R> #ROWS 1- ROW TUCK ROW>#NAMES ! ROW>NAMES ! ;

\ ---------------------------------------------------------------- values

: VAL ( n -- ) ( F: -- r )  ROW ROW>VAL F@ ;
: SET? ( n -- flag )        ROW ROW>SET @ ;
: TYPED? ( n -- flag )      ROW ROW>STAMP @ 0<> ;
: KIND ( n -- kind )        ROW ROW>KIND @ ;
: RESULT ( n -- ) ( F: r -- )   \ give a row a worked-out value
  ROW >R R@ ROW>VAL F!  TRUE R@ ROW>SET !  0 R> ROW>STAMP ! ;
: NO-RESULT ( n -- )  ROW >R FALSE R@ ROW>SET !  0 R> ROW>STAMP ! ;
: TYPE-VALUE ( n -- ) ( F: r -- )   \ as if it had just been typed
  ROW >R R@ ROW>VAL F!  TRUE R@ ROW>SET !  STAMPS 1+ DUP TO STAMPS R> ROW>STAMP ! ;
: PRESET ( n -- ) ( F: r -- )   \ a starting value, older than anything typed
  ROW >R R@ ROW>VAL F!  TRUE R@ ROW>SET !  1 R> ROW>STAMP ! ;
: CHOICE ( n -- i )  VAL F>S ;
: TEXT$ ( n -- c-addr u )  ROW ROW>NAMES @ COUNT ;          \ a text row's text
: UNIT! ( c-addr u n -- )   ROW TUCK ROW>#UNIT ! ROW>UNIT ! ;    \ change a row's unit
: LABEL! ( c-addr u n -- )  ROW TUCK ROW>#LABEL ! ROW>LABEL ! ;  \ ... or its label
: CHOICE! ( i n -- )  SWAP S>F ROW ROW>VAL F! ;
: PARSER! ( xt n -- )  ROW ROW>PARSE ! ;   \ how typed text becomes the row's value:
                                           \ xt ( c-addr u -- flag ) ( F: -- r | )
: AS-SHOWN ( n -- )  TRUE SWAP ROW ROW>ASIS ! ;   \ Enter edits the text shown, which
                                                 \ the row's parser takes back
: SHEET-NOTE ( c-addr u -- )  SHEET-MSG 54 PLACE-MAX ;   \ shown under the rows

\ Lengths: shown in metres and feet (millimetres and inches below a metre),
\ typed in any of them (see LEN>F)
: $LENGTH ( F: metres -- )
  FDUP FABS 1E0 F< IF
    FDUP 1E3 F* <$ 4 (PLAIN) $> 12 $RIGHT  S"  mm " $+  39.3701E0 F* <$ 4 (PLAIN) $> 8 $RIGHT  S"  in" $+
  ELSE
    FDUP <$ 4 (PLAIN) $> 12 $RIGHT  S"  m  " $+  3.28084E0 F* <$ 4 (PLAIN) $> 8 $RIGHT  S"  ft" $+
  THEN ;
: LENGTH-ROW ( c-addr u -- )   \ a length to type, or to be worked out
  0 0 ['] $LENGTH IN-ROW  ['] LEN>F #ROWS 1- PARSER! ;
: LENGTH-OUT ( c-addr u -- )  0 0 ['] $LENGTH OUT-ROW ;
\ A radio frequency: shown in Hz with a prefix, typed in MHz unless a prefix
\ says otherwise (see RF>F)
: RF-ROW ( c-addr u digits -- )  >R S" Hz" R> SIG IN-ROW  ['] RF>F #ROWS 1- PARSER! ;

\ The two rows from first to last that were typed most recently, newest first
: NEWEST-TWO ( first last -- n1 n2 true | false )
  {: first last | a b :}  -1 TO a  -1 TO b
  last 1+ first ?DO
    I TYPED? IF
      a 0< IF I TO a ELSE
        I ROW ROW>STAMP @ a ROW ROW>STAMP @ > IF a TO b  I TO a ELSE
          b 0< IF I TO b ELSE
            I ROW ROW>STAMP @ b ROW ROW>STAMP @ > IF I TO b THEN
          THEN
        THEN
      THEN
    THEN
  LOOP
  b 0< IF FALSE ELSE a b TRUE THEN ;
\ Which of two rows was typed last
: LATER ( n1 n2 -- n true | false )
  2DUP ROW ROW>STAMP @ SWAP ROW ROW>STAMP @          ( n1 n2 s2 s1 )
  2DUP OR 0= IF 2DROP 2DROP FALSE EXIT THEN
  < IF DROP ELSE NIP THEN TRUE ;
\ The row from first to last that was typed most recently
: NEWEST ( first last -- n true | false )
  -1 -ROT 1+ SWAP ?DO
    I TYPED? IF DUP 0< IF DROP I ELSE DUP ROW ROW>STAMP @ I ROW ROW>STAMP @ < IF DROP I THEN THEN THEN
  LOOP DUP 0< IF DROP FALSE ELSE TRUE THEN ;
\ The rows from first to last other than n1 and n2 get no value
: OTHERS-UNSET ( first last n1 n2 -- )
  {: n1 n2 :} 1+ SWAP ?DO I n1 <> I n2 <> AND IF I NO-RESULT THEN LOOP ;
\ Every result, and every value worked out, goes back to unset
: NO-RESULTS ( -- )
  #ROWS 0 ?DO I KIND DUP ROW-OUT = SWAP ROW-IN = I TYPED? 0= AND OR IF I NO-RESULT THEN LOOP ;

\ ---------------------------------------------------------------- drawing

: ROW-Y ( n -- y )  2 + ;
: LABEL$ ( n -- c-addr u )  ROW DUP ROW>LABEL @ SWAP ROW>#LABEL @ ;
: UNIT$ ( n -- c-addr u )   ROW DUP ROW>UNIT @ SWAP ROW>#UNIT @ ;
: PICKABLE? ( n -- flag )  KIND DUP ROW-HEAD <> SWAP ROW-OUT <> AND ;

: $VALUE ( n -- char )   \ add row n's value to the string; its SI prefix, or a space
  DUP SET? 0= IF DROP [CHAR] - $C+ BL EXIT THEN
  DUP ROW ROW>FMT @ SWAP VAL
  DUP 1000 U> IF EXECUTE BL EXIT THEN          \ a format of the tool's own: ( F: r -- )
  DUP 100 < IF (ENG) EXIT THEN
  DUP 200 < IF 100 - F>$ $+ BL EXIT THEN
  200 - (PLAIN) BL ;
: ROW-COLOR ( n -- color )
  DUP KIND DUP ROW-CHOICE = SWAP ROW-TEXT = OR IF DROP WHITE EXIT THEN
  DUP SET? 0= IF DROP GRAY EXIT THEN
  TYPED? IF WHITE ELSE CYAN THEN ;

: DRAW-ROW ( n -- )
  {: n :}
  n KIND ROW-HEAD = IF
    BLACK TEXT-BG ! YELLOW COLOR 0 n ROW-Y n LABEL$ 53 AT-FIELD EXIT
  THEN
  n SEL-ROW = IF CYAN TEXT-BG ! BLACK ELSE BLACK TEXT-BG ! LIGHT-GRAY THEN COLOR
  $CLEAR BL $C+ n LABEL$ $+  0 n ROW-Y 22 $AT-FIELD
  n SEL-ROW <> IF n ROW-COLOR COLOR THEN
  $CLEAR
  n KIND ROW-CHOICE = IF
    S" < " $+  n CHOICE n ROW ROW>NAMES @ EXECUTE $+  S"  >" $+
  ELSE n KIND ROW-TEXT = IF
    n TEXT$ DUP 0= IF 2DROP S" -" THEN $+
  ELSE
    <$ n $VALUE >R $> 12 $RIGHT BL $C+ R> DUP BL = IF DROP ELSE $C+ THEN n UNIT$ $+
  THEN THEN
  22 n ROW-Y 31 $AT-FIELD  BLACK TEXT-BG ! ;
: DRAW-ROWS ( -- )  #ROWS 0 ?DO I DRAW-ROW LOOP ;
: DRAW-NOTE ( -- )
  23 23 CLEAR-ROWS  SHEET-MSG C@ IF YELLOW COLOR 0 23 SHEET-MSG COUNT 53 AT-FIELD THEN ;
: DRAW-SHEET ( -- )
  BLACK FILL-SCREEN BLACK TEXT-BG !  SHEET-TITLE COUNT TITLE-BAR  DRAW-ROWS DRAW-NOTE
  S" Up/Down, type a value, Enter, Del clears, ?, Esc" KEY-BAR  SHEET-DRAW ;

\ ---------------------------------------------------------------- working

: WORK ( -- )  0 SHEET-MSG C!  WORK-XT EXECUTE ;
: REWORK ( -- )  WORK DRAW-ROWS DRAW-NOTE SHEET-DRAW ;

: FIRST-PICK ( -- )  #ROWS 0 ?DO I PICKABLE? IF I TO SEL-ROW UNLOOP EXIT THEN LOOP ;
: MOVE-SEL ( dir -- )
  SEL-ROW
  BEGIN OVER +  DUP 0< OVER #ROWS < 0= OR IF 2DROP EXIT THEN  DUP PICKABLE? UNTIL NIP
  SEL-ROW SWAP TO SEL-ROW  DRAW-ROW  SEL-ROW DRAW-ROW ;
: CHANGE-CHOICE ( dir -- )
  SEL-ROW KIND ROW-CHOICE <> IF DROP EXIT THEN
  SEL-ROW CHOICE + SEL-ROW ROW ROW>#NAMES @ TUCK + SWAP MOD  SEL-ROW CHOICE!  REWORK ;
: EDIT-TEXT ( c-addr u -- )   \ type into a text row
  DARK-GRAY TEXT-BG ! WHITE COLOR
  22 SEL-ROW ROW-Y SEL-ROW ROW ROW>#NAMES @ 1- 31 MIN EDIT-LINE  BLACK TEXT-BG !
  IF TRIM SEL-ROW ROW ROW>NAMES @ SEL-ROW ROW ROW>#NAMES @ PLACE-MAX
     0E0 SEL-ROW TYPE-VALUE REWORK EXIT THEN
  2DROP SEL-ROW DRAW-ROW ;
: EDIT-ROW ( c-addr u -- )   \ type a value into the row, starting with this text
  SEL-ROW KIND ROW-TEXT = IF EDIT-TEXT EXIT THEN
  SEL-ROW KIND ROW-IN <> IF 2DROP EXIT THEN
  DARK-GRAY TEXT-BG ! WHITE COLOR  22 SEL-ROW ROW-Y 31 EDIT-LINE  BLACK TEXT-BG !
  IF SEL-ROW ROW ROW>PARSE @ ?DUP IF EXECUTE ELSE SI>F THEN
     IF SEL-ROW TYPE-VALUE REWORK EXIT THEN  S" That is not a number" SHEET-NOTE
  ELSE 2DROP THEN
  SEL-ROW DRAW-ROW DRAW-NOTE ;
: EDIT-CURRENT ( -- )   \ Enter: start from what is there
  SEL-ROW KIND ROW-TEXT = IF SEL-ROW TEXT$ EDIT-TEXT EXIT THEN
  SEL-ROW SET? 0= IF 0 0 EDIT-ROW EXIT THEN
  SEL-ROW ROW ROW>ASIS @ IF <$ SEL-ROW $VALUE DROP $> TRIM EDIT-ROW EXIT THEN
  SEL-ROW ROW ROW>FMT @ 1000 U> IF SEL-ROW VAL 6 PLAIN$ EDIT-ROW EXIT THEN   \ just the number
  <$ SEL-ROW $VALUE DUP BL = IF DROP ELSE $C+ THEN $> EDIT-ROW ;
: CLEAR-CURRENT ( -- )
  SEL-ROW KIND ROW-TEXT = IF 0 SEL-ROW ROW ROW>NAMES @ C! SEL-ROW NO-RESULT REWORK EXIT THEN
  SEL-ROW KIND ROW-IN = IF SEL-ROW NO-RESULT REWORK THEN ;
: NUMBER-START? ( char -- flag )
  DUP [CHAR] 0 - 10 U< OVER [CHAR] . = OR OVER [CHAR] - = OR SWAP [CHAR] + = OR ;

CREATE KEY-TEXT 1 ALLOT
: SHEET-KEYS ( key -- )
  SHEET-KEY ?DUP 0= IF EXIT THEN
  CASE
    K-UP OF -1 MOVE-SEL ENDOF
    K-DOWN OF 1 MOVE-SEL ENDOF
    K-LEFT OF -1 CHANGE-CHOICE ENDOF
    K-RIGHT OF 1 CHANGE-CHOICE ENDOF
    K-ENTER OF SEL-ROW KIND ROW-CHOICE = IF 1 CHANGE-CHOICE ELSE EDIT-CURRENT THEN ENDOF
    K-BS OF CLEAR-CURRENT ENDOF
    K-DELETE OF CLEAR-CURRENT ENDOF
    K-ESC OF TRUE TO SHEET-DONE ENDOF
    [CHAR] ? OF SHEET-HELP DRAW-SHEET ENDOF
    K-F1 OF SHEET-HELP DRAW-SHEET ENDOF
    SEL-ROW KIND ROW-TEXT = IF DUP BL 127 WITHIN ELSE DUP NUMBER-START? THEN
    IF DUP KEY-TEXT C! KEY-TEXT 1 EDIT-ROW THEN
  ENDCASE ;

: SHEET-LOOP ( -- )
  FIRST-PICK  FALSE TO SHEET-DONE  WORK DRAW-SHEET
  BEGIN GETKEY SHEET-KEYS SHEET-DONE UNTIL ;
: RUN-SHEET ( xt -- )   \ show the sheet; xt works out the results
  TO WORK-XT  APP-SCREEN  ['] SHEET-LOOP CATCH  END-APP-SCREEN  THROW ;
