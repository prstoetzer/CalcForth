\ screen.fs -- a text screen for apps: font 1's 53 columns and 26 rows,
\ text in fields, a title bar and a key line, typing a line, pages of help.
\ CalcForth apps library.   REQUIRE apps/lib/screen.fs
\
\   APP-SCREEN  S" Hello" TITLE-BAR  WHITE COLOR 2 3 S" Hi" AT-TEXT  GETKEY DROP  END-APP-SCREEN

REQUIRE apps/lib/util.fs
DECIMAL

VARIABLE TEXT-BG   BLACK TEXT-BG !    \ the background of text
: CR>XY ( col row -- x y )  12 * SWAP 6 * SWAP ;
: AT-TEXT ( col row c-addr u -- )  2SWAP CR>XY 2SWAP TEXT-BG @ GTEXT-BG ;
: XY-TEXT ( x y c-addr u -- )  TEXT-BG @ GTEXT-BG ;      \ at a pixel
: CTEXT ( x y c-addr u -- )  {: x y a u :} x u 3 * - y a u XY-TEXT ;   \ centred on x
CREATE FIELD-BUF 54 ALLOT
: AT-FIELD ( col row c-addr u width -- )   \ text padded or cut to a width
  53 MIN >R  FIELD-BUF R@ BLANK  R@ MIN FIELD-BUF SWAP MOVE  FIELD-BUF R> AT-TEXT ;
: $AT-FIELD ( col row width -- )  >R $@ R> AT-FIELD ;   \ the string being built
: CLEAR-ROWS ( first last -- )   \ blank whole rows
  BLACK COLOR  OVER - 1+ 12 * >R  0 SWAP 12 * 320 R> FILL-RECT ;
: HILITE ( flag -- )   \ the colours of a list row: black on cyan when chosen
  IF CYAN TEXT-BG ! BLACK ELSE BLACK TEXT-BG ! WHITE THEN COLOR ;

: TITLE-BAR ( c-addr u -- )   \ row 0
  NAVY COLOR 0 0 320 12 FILL-RECT  NAVY TEXT-BG !  WHITE COLOR
  0 0 2SWAP 53 MIN AT-TEXT  BLACK TEXT-BG ! ;
: BOTTOM-BAR ( c-addr u color -- )   \ the line below row 24
  >R DARK-GRAY COLOR 0 300 320 20 FILL-RECT  R> COLOR
  0 304 2SWAP 53 MIN DARK-GRAY GTEXT-BG ;
: KEY-BAR ( c-addr u -- )   LIGHT-GRAY BOTTOM-BAR ;   \ the keys that work
: NOTE-BAR ( c-addr u -- )  YELLOW BOTTOM-BAR ;       \ a message

: GETKEY ( -- key )   \ wait for a key
  BEGIN INKEY ?DUP 0= WHILE 10 MS REPEAT ;

\ Type a line in place: col row and width give the field. Enter: flag true;
\ Esc: false. Left, Right, Home and End move the cursor; Backspace deletes
\ the character before it, Del the one under it (or the whole line, at its
\ end). The text is in a buffer that the next EDIT-LINE reuses. It can be
\ up to width-1 characters long, or LINE-MAX if that is set (then it
\ scrolls).
CREATE LINE-BUF 256 ALLOT   0 VALUE #LINE   0 VALUE LINE-MAX
0 VALUE LINE-KEY      \ the key that ended EDIT-LINE
0 VALUE LINE-MOVES    \ true: Tab, Up, Down, PgUp, PgDn and F1-F12 end it too, as Enter does
0 VALUE LINE-AT   0 VALUE LINE-SH
: LINE-DEL ( i -- )   \ take out the character at i
  DUP #LINE < 0= IF DROP EXIT THEN
  >R  LINE-BUF R@ + 1+  LINE-BUF R@ +  #LINE R> - 1-  MOVE  #LINE 1- TO #LINE ;
: LINE-INS ( char -- )   \ put a character in at the cursor
  LINE-BUF LINE-AT + DUP 1+ #LINE LINE-AT - MOVE  LINE-BUF LINE-AT + C!
  #LINE 1+ TO #LINE  LINE-AT 1+ TO LINE-AT ;
: EDIT-LINE ( c-addr u col row width -- c-addr' u' flag )
  53 MIN {: col row width | most fg :}
  COLOR@ TO fg
  LINE-MAX ?DUP 0= IF width 1- THEN 255 MIN TO most
  most MIN DUP TO #LINE LINE-BUF SWAP MOVE  #LINE TO LINE-AT  0 TO LINE-SH
  BEGIN
    LINE-AT LINE-SH < IF LINE-AT TO LINE-SH THEN
    LINE-AT LINE-SH - width 1- > IF LINE-AT width 1- - TO LINE-SH THEN
    fg COLOR  col row LINE-BUF LINE-SH + #LINE LINE-SH - 0 MAX width AT-FIELD
    TEXT-BG @ COLOR  col LINE-AT LINE-SH - + row CR>XY
    LINE-AT #LINE < IF LINE-BUF LINE-AT + 1 ELSE S"  " THEN fg GTEXT-BG  fg COLOR
    GETKEY DUP TO LINE-KEY
    LINE-MOVES IF DUP K-TAB = OVER K-UP = OR OVER K-DOWN = OR OVER K-PRIOR = OR OVER K-NEXT = OR
      OVER K-F1 K-F12 1+ WITHIN OR IF DROP LINE-BUF #LINE TRUE EXIT THEN THEN
    CASE
      K-ENTER OF LINE-BUF #LINE TRUE EXIT ENDOF
      K-ESC OF LINE-BUF #LINE FALSE EXIT ENDOF
      K-LEFT OF LINE-AT 1- 0 MAX TO LINE-AT ENDOF
      K-RIGHT OF LINE-AT 1+ #LINE MIN TO LINE-AT ENDOF
      K-HOME OF 0 TO LINE-AT ENDOF
      K-END OF #LINE TO LINE-AT ENDOF
      K-BS OF LINE-AT IF LINE-AT 1- TO LINE-AT  LINE-AT LINE-DEL THEN ENDOF
      127 OF LINE-AT IF LINE-AT 1- TO LINE-AT  LINE-AT LINE-DEL THEN ENDOF
      K-DELETE OF LINE-AT #LINE < IF LINE-AT LINE-DEL ELSE 0 TO #LINE 0 TO LINE-AT THEN ENDOF
      DUP BL 127 WITHIN #LINE most < AND IF DUP LINE-INS THEN
    ENDCASE
  AGAIN ;

\ Ask for a line: the question in yellow on row 23, typing on row 24.
\ The caller draws those rows again afterwards.
: ASK-LINE ( c-addr u -- c-addr' u' flag )
  23 24 CLEAR-ROWS  BLACK TEXT-BG ! YELLOW COLOR 0 23 2SWAP 53 AT-FIELD
  DARK-GRAY TEXT-BG ! WHITE COLOR  0 0 0 24 53 EDIT-LINE  BLACK TEXT-BG !  23 24 CLEAR-ROWS ;
: ASK-LONG ( c-addr u max -- c-addr' u' flag )   \ the same, for up to max characters
  TO LINE-MAX ASK-LINE 0 TO LINE-MAX ;
: ASK-EDIT ( c-addr u text-addr u max -- c-addr' u' flag )   \ the same, starting from some text
  TO LINE-MAX 2SWAP  23 24 CLEAR-ROWS  BLACK TEXT-BG ! YELLOW COLOR 0 23 2SWAP 53 AT-FIELD
  DARK-GRAY TEXT-BG ! WHITE COLOR  0 24 53 EDIT-LINE  BLACK TEXT-BG !  23 24 CLEAR-ROWS  0 TO LINE-MAX ;

\ A list to choose from that scrolls: n things, the one chosen at the start,
\ and xt ( i row -- ) that draws thing i from a row, in the colours that
\ HILITE has set, filling the width. Each thing takes LIST-H rows, from row
\ LIST-ROW for LIST-ROWS rows. Up, Down, PgUp, PgDn, Home and End move;
\ any other key ends it, giving the thing chosen and the key.
1 VALUE LIST-H   1 VALUE LIST-ROW   23 VALUE LIST-ROWS   0 VALUE LIST-TOP
: LIST-THING ( i chosen? xt -- )  SWAP HILITE  OVER LIST-TOP - LIST-H * LIST-ROW + SWAP EXECUTE ;
: LIST-PICK ( n first xt -- i key )
  {: n cur xt | v shown old k :}
  LIST-ROWS LIST-H / 1 MAX TO v  -1 TO shown
  n 0= IF LIST-ROW DUP LIST-ROWS + 1- CLEAR-ROWS  0 GETKEY EXIT THEN
  cur 0 MAX n 1- MIN TO cur  cur TO old
  BEGIN
    cur LIST-TOP < IF cur TO LIST-TOP THEN
    cur LIST-TOP - v < 0= IF cur v - 1+ TO LIST-TOP THEN
    LIST-TOP n v - 0 MAX MIN 0 MAX TO LIST-TOP
    LIST-TOP shown <> IF
      v 0 ?DO LIST-TOP I + n < IF LIST-TOP I + DUP cur = xt LIST-THING
        ELSE LIST-ROW I LIST-H * + DUP LIST-H + 1- CLEAR-ROWS THEN LOOP
      LIST-TOP TO shown
    ELSE old cur <> IF old FALSE xt LIST-THING  cur TRUE xt LIST-THING THEN THEN
    FALSE HILITE  cur TO old
    GETKEY TO k
    k K-UP = IF cur 1- 0 MAX TO cur ELSE
    k K-DOWN = IF cur 1+ n 1- MIN TO cur ELSE
    k K-PRIOR = IF cur v - 0 MAX TO cur ELSE
    k K-NEXT = IF cur v + n 1- MIN TO cur ELSE
    k K-HOME = IF 0 TO cur ELSE
    k K-END = IF n 1- TO cur ELSE
    cur k EXIT THEN THEN THEN THEN THEN THEN
  AGAIN ;

\ The screen for an app: font 1, no status line or cursor. Calls nest: only
\ the outermost END-APP-SCREEN puts the console back.
[UNDEFINED] APP-DEPTH [IF] VARIABLE OLD-FONT  VARIABLE APP-DEPTH  0 APP-DEPTH ! [THEN]   \ apps/menu.fs has them
[UNDEFINED] OLD-STATUS [IF] VARIABLE OLD-STATUS  TRUE OLD-STATUS ! [THEN]
: APP-SCREEN ( -- )
  APP-DEPTH @ 0= IF FONT@ OLD-FONT !  STATUS? OLD-STATUS !  1 FONT STATUS-OFF CURSOR-OFF THEN  1 APP-DEPTH +! ;
: END-APP-SCREEN ( -- )
  APP-DEPTH @ 1- 0 MAX DUP APP-DEPTH !
  0= IF OLD-FONT @ FONT  OLD-STATUS @ IF STATUS-ON THEN  CURSOR-ON PAGE THEN ;

\ Pages of text, such as help: TEXT-PAGE, then PAGE-LINE for each line, then WAIT-PAGE
VARIABLE PAGE-ROW
: TEXT-PAGE ( c-addr u -- )  BLACK FILL-SCREEN TITLE-BAR  2 PAGE-ROW !  WHITE COLOR ;
: PAGE-LINE ( c-addr u -- )  PAGE-ROW @ 24 < IF 0 PAGE-ROW @ 2SWAP AT-TEXT THEN  1 PAGE-ROW +! ;
: WAIT-PAGE ( -- )  S" Any key: back" KEY-BAR  GETKEY DROP ;
