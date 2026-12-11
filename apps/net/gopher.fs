\ gopher.fs -- a gopher client: the menus and text of gopherspace, the
\ Internet's older and plainer web, on a Pico 2 W.
\ A CalcForth Internet program: NET, or  INCLUDE apps/net/gopher.fs  then  GOPHER
\ Keys: Up/Down and Enter follow an item; Backspace or Left goes back;
\ G a gopher address; H home; A adds a bookmark; B the bookmarks; F1 help;
\ Esc. Menus and text are kept in apps/net/gopher.tmp while they are read.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/tcp.fs
REQUIRE apps/lib/view.fs
DECIMAL

\ ---------------------------------------------------------------- where we are
\ A place: its type (a character), host, port and selector
CREATE G-HOST 66 ALLOT   0 VALUE G-PORT   CREATE G-SEL 130 ALLOT   0 VALUE G-TYPE
CREATE G-QUERY 66 ALLOT   0 G-QUERY C!
16 CONSTANT #BACK   CREATE BACKS #BACK 200 * ALLOT   0 VALUE #BACKS
: PUSH-PLACE ( -- )   \ remember where we are, to come back
  #BACKS #BACK = IF BACKS 200 + BACKS #BACK 1- 200 * MOVE  #BACKS 1- TO #BACKS THEN
  #BACKS 200 * BACKS + {: a :}
  G-TYPE a C!  G-PORT a 1+ W!  G-HOST COUNT a 3 + 66 PLACE-MAX  G-SEL COUNT a 70 + 130 PLACE-MAX
  #BACKS 1+ TO #BACKS ;
: POP-PLACE ( -- flag )
  #BACKS 0= IF FALSE EXIT THEN  #BACKS 1- DUP TO #BACKS 200 * BACKS + {: a :}
  a C@ TO G-TYPE  a 1+ W@ TO G-PORT  a 3 + COUNT G-HOST 66 PLACE-MAX  a 70 + COUNT G-SEL 130 PLACE-MAX
  0 G-QUERY C!  TRUE ;
: SET-PLACE ( type host u port sel u -- )
  127 MIN G-SEL 130 PLACE-MAX  TO G-PORT  64 MIN G-HOST 66 PLACE-MAX  TO G-TYPE  0 G-QUERY C! ;
: HOME-PLACE ( -- )  [CHAR] 1 S" gopher.floodgap.com" 70 S" " SET-PLACE ;

\ ---------------------------------------------------------------- fetching
CREATE G-BUF 512 ALLOT   CREATE G-WHY 82 ALLOT   0 G-WHY C!
: MENU-NAME ( -- c-addr u )  S" apps/net/gopher.tmp" ;
: TEXT-NAME ( -- c-addr u )  S" apps/net/gopher.txt" ;
: FETCH-PLACE ( file u -- flag )   \ what is at the place, into a file
  0 G-WHY C!
  S" Fetching..." NOTE-BAR
  G-HOST COUNT G-PORT TCP-OPEN ?DUP IF WEB-ERROR$ G-WHY 82 PLACE-MAX 2DROP FALSE EXIT THEN
  G-SEL COUNT G-QUERY C@ IF <$ $+ 9 $C+ G-QUERY COUNT $+ $> THEN TCP-SEND
  ?DUP IF WEB-ERROR$ G-WHY 82 PLACE-MAX TCP-CLOSE 2DROP FALSE EXIT THEN
  W/O CREATE-FILE IF DROP TCP-CLOSE S" Could not write the file" G-WHY 82 PLACE-MAX FALSE EXIT THEN
  {: f :}
  BEGIN G-BUF 512 SOCK READ-FILE IF DROP 0 THEN ?DUP WHILE G-BUF SWAP f WRITE-FILE DROP REPEAT
  f CLOSE-FILE DROP  TCP-CLOSE  TRUE ;

\ A text ends with a line that is only a full stop: take it off
: END-DOT ( c-addr u -- )
  R/W OPEN-FILE IF DROP EXIT THEN {: f | n t k :}
  f FILE-SIZE DROP D>S TO n  n 5 MIN DUP TO t TO k
  n t - S>D f REPOSITION-FILE DROP  G-BUF t f READ-FILE 2DROP
  BEGIN k IF G-BUF k + 1- C@ DUP 10 = SWAP 13 = OR ELSE FALSE THEN WHILE k 1- TO k REPEAT
  k IF G-BUF k + 1- C@ [CHAR] . = IF
    k 1 = IF n t = ELSE G-BUF k + 2 - C@ 10 = THEN        \ alone on its line?
    IF n t - k + 1- S>D f RESIZE-FILE DROP THEN THEN THEN
  f CLOSE-FILE DROP ;

\ ---------------------------------------------------------------- menus
: CHAR-AT ( c-addr u char -- n | -1 )   \ where a character first is
  {: ch :} 0 ?DO DUP I + C@ ch = IF DROP I UNLOOP EXIT THEN LOOP DROP -1 ;
600 CONSTANT MAX-ITEMS   0 VALUE ITEMS   0 VALUE #ITEMS   0 VALUE MENU-FILE
CREATE ITEM-LN 260 ALLOT
: CLOSE-MENU ( -- )  MENU-FILE ?DUP IF CLOSE-FILE DROP 0 TO MENU-FILE THEN ;
: INDEX-MENU ( -- )   \ where each line of the menu starts
  0 TO #ITEMS  CLOSE-MENU
  MENU-NAME R/O OPEN-FILE IF DROP EXIT THEN TO MENU-FILE
  BEGIN
    #ITEMS MAX-ITEMS < 0= IF EXIT THEN
    MENU-FILE FILE-POSITION DROP D>S
    ITEM-LN 256 MENU-FILE READ-LINE  0<> SWAP 0= OR IF 2DROP EXIT THEN   ( pos u )
    ITEM-LN OVER TRIM S" ." COMPARE 0= IF 2DROP EXIT THEN
    DROP ITEMS #ITEMS CELLS + !  #ITEMS 1+ TO #ITEMS
  AGAIN ;
: ITEM@ ( i -- c-addr u )   \ a line of the menu, without its line end
  CELLS ITEMS + @ S>D MENU-FILE REPOSITION-FILE DROP
  ITEM-LN 256 MENU-FILE READ-LINE 2DROP ITEM-LN SWAP
  DUP IF 2DUP + 1- C@ 13 = IF 1- THEN THEN ;
: FIELD# ( c-addr u n -- c-addr' u' )   \ a field of an item: 0 its text, 1 selector, 2 host, 3 port
  >R 1 OVER MIN /STRING R> 0 ?DO 2DUP 9 CHAR-AT DUP 0< IF DROP + 0 ELSE 1+ /STRING THEN LOOP
  2DUP 9 CHAR-AT DUP 0< IF DROP ELSE NIP THEN ;
: TYPE-TAG ( char -- c-addr u )
  CASE [CHAR] 0 OF S" txt" ENDOF [CHAR] 1 OF S" dir" ENDOF [CHAR] 7 OF S" ask" ENDOF
    [CHAR] h OF S" web" ENDOF [CHAR] i OF S"    " ENDOF [CHAR] 3 OF S" err" ENDOF
    [CHAR] 8 OF S" tel" ENDOF >R S" bin" R> ENDCASE ;
: TYPE-COLOR ( char -- color )
  CASE [CHAR] 0 OF WHITE ENDOF [CHAR] 1 OF CYAN ENDOF [CHAR] 7 OF YELLOW ENDOF
    [CHAR] h OF ORANGE ENDOF [CHAR] i OF LIGHT-GRAY ENDOF >R GRAY R> ENDCASE ;
: ITEM-TEXT ( ix -- c-addr u )  ITEM@ DUP IF 0 FIELD# THEN ;   \ what an item says

\ The menu as lines that fit the screen: a long item takes more than one,
\ broken at spaces. For each line, its item (2 bytes), and where its piece
\ of the item's text starts and how long it is (a byte each); for each
\ item, its first line
49 CONSTANT TEXT-W                        \ the columns after the type's four
1500 CONSTANT MAX-LINES   0 VALUE LINES   0 VALUE #LINES   0 VALUE FIRSTS
: LINE-ITEM ( line -- ix )  4 * LINES + W@ ;
: LINE-PIECE ( line -- start len )  4 * LINES + 2 + DUP C@ SWAP 1+ C@ ;
: +LINE ( ix start len -- )
  #LINES MAX-LINES < 0= IF 2DROP DROP EXIT THEN
  #LINES 4 * LINES + >R  R@ 3 + C!  R@ 2 + C!  R> W!  #LINES 1+ TO #LINES ;
: PIECES ( ix -- )   \ an item's lines
  DUP ITEM-TEXT {: ix a u | p :}
  #LINES ix 2* FIRSTS + W!
  u 0= IF ix 0 0 +LINE EXIT THEN
  BEGIN u p - TEXT-W > WHILE
    TEXT-W BEGIN DUP IF a p + OVER + C@ BL <> ELSE FALSE THEN WHILE 1- REPEAT   \ the last space
    DUP 0= IF DROP TEXT-W THEN
    ix p 2 PICK +LINE  p + TO p
    BEGIN p u < IF a p + C@ BL = ELSE FALSE THEN WHILE p 1+ TO p REPEAT
  REPEAT
  ix p u p - +LINE ;
: INDEX-LINES ( -- )  0 TO #LINES  #ITEMS 0 ?DO I PIECES LOOP ;
: FIRST-LINE ( ix -- line )  2* FIRSTS + W@ ;
: LAST-LINE ( ix -- line )  DUP 1+ #ITEMS < IF 1+ FIRST-LINE 1- ELSE DROP #LINES 1- THEN ;

\ ---------------------------------------------------------------- going places
0 VALUE SEL
: SHOW-MENU ( -- flag )   \ fetch the place as a menu
  MENU-NAME FETCH-PLACE DUP IF INDEX-MENU INDEX-LINES 0 TO SEL THEN ;
: ITEM-PLACE ( c-addr u -- )   \ make an item's place the place
  {: a u :}
  a C@  a u 2 FIELD#  a u 3 FIELD# 0 0 2SWAP >NUMBER 2DROP D>S ?DUP 0= IF 70 THEN  a u 1 FIELD#  SET-PLACE ;
CREATE T-TITLE 62 ALLOT   CREATE T-PATH 62 ALLOT   CREATE T-URL 258 ALLOT
: SAVE-BINARY ( -- )   \ a file: saved under the last part of its selector
  G-SEL COUNT BEGIN 2DUP [CHAR] / CHAR-AT DUP 0< 0= WHILE 1+ /STRING REPEAT DROP
  DUP 0= IF 2DROP S" download" THEN 40 MIN
  <$ S" apps/net/" $+ $+ $> 2DUP T-PATH 62 PLACE-MAX
  <$ S" Save as " $+ $+ S" ? Y saves" $+ $> NOTE-BAR
  GETKEY DUP [CHAR] y = SWAP [CHAR] Y = OR 0= IF EXIT THEN
  T-PATH COUNT FETCH-PLACE IF <$ S" Saved " $+ T-PATH COUNT $+ $> G-WHY 82 PLACE-MAX THEN ;
: FOLLOW ( ix -- )   \ Enter on an item
  ITEM@ DUP 0= IF 2DROP EXIT THEN
  OVER C@ CASE
    [CHAR] i OF 2DROP ENDOF   [CHAR] 3 OF 2DROP ENDOF
    [CHAR] h OF 1 FIELD# 2DUP S" URL:" PREFIX? IF 4 /STRING THEN
      <$ S" A web page: " $+ $+ $> G-WHY 82 PLACE-MAX ENDOF
    [CHAR] 8 OF 2DROP S" Telnet is not followed here" G-WHY 82 PLACE-MAX ENDOF
    [CHAR] 1 OF PUSH-PLACE ITEM-PLACE SHOW-MENU 0= IF POP-PLACE DROP THEN ENDOF
    [CHAR] 7 OF S" Search for:" ASK-LINE IF TRIM 63 MIN T-TITLE 62 PLACE-MAX
        PUSH-PLACE ITEM-PLACE T-TITLE COUNT G-QUERY 66 PLACE-MAX
        SHOW-MENU 0= IF POP-PLACE DROP THEN
      ELSE 2DROP 2DROP THEN ENDOF
    [CHAR] 0 OF 2DUP 0 FIELD# T-TITLE 62 PLACE-MAX
      PUSH-PLACE ITEM-PLACE TEXT-NAME FETCH-PLACE IF TEXT-NAME END-DOT TEXT-NAME T-TITLE COUNT VIEW-FILE THEN
      POP-PLACE DROP ENDOF
    >R PUSH-PLACE ITEM-PLACE SAVE-BINARY POP-PLACE DROP R>
  ENDCASE ;
: BACK ( -- )  POP-PLACE IF SHOW-MENU DROP THEN ;
: GO-URL ( c-addr u -- )   \ gopher://host:port/1selector
  TRIM 2DUP S" gopher://" PREFIX? IF 9 /STRING THEN
  2DUP [CHAR] / CHAR-AT DUP 0< IF DROP 2DUP + 0 2SWAP ELSE >R 2DUP R@ /STRING 1 /STRING 2SWAP DROP R> THEN
  {: ha hu | sa su t p :}   \ the rest: type and selector
  DUP 0= IF 2DROP [CHAR] 1 TO t S" " ELSE OVER C@ TO t 1 /STRING THEN TO su TO sa
  70 TO p  ha hu [CHAR] : CHAR-AT DUP 0< 0= IF
    ha OVER + 1+ hu 2 PICK - 1- 0 0 2SWAP >NUMBER 2DROP D>S TO p TO hu ELSE DROP THEN
  hu 0= IF EXIT THEN
  PUSH-PLACE t ha hu p sa su SET-PLACE
  t [CHAR] 0 = IF TEXT-NAME FETCH-PLACE IF TEXT-NAME END-DOT TEXT-NAME G-SEL COUNT VIEW-FILE THEN
    POP-PLACE DROP EXIT THEN
  SHOW-MENU 0= IF POP-PLACE DROP THEN ;

\ ---------------------------------------------------------------- bookmarks
: BM-FILE ( -- c-addr u )  S" apps/net/gopher.bm" ;
CREATE BM-LN 260 ALLOT
: ADD-BOOKMARK ( -- )   \ gopher://host:port/Tselector
  BM-FILE R/W OPEN-FILE IF DROP BM-FILE W/O CREATE-FILE IF DROP EXIT THEN THEN {: f :}
  f FILE-SIZE DROP f REPOSITION-FILE DROP
  <$ S" gopher://" $+ G-HOST COUNT $+ [CHAR] : $C+ G-PORT N>$ $+ [CHAR] / $C+ G-TYPE $C+ G-SEL COUNT $+ $>
  f WRITE-LINE DROP  f CLOSE-FILE DROP  S" Bookmarked" G-WHY 82 PLACE-MAX ;
0 VALUE #BMS
: BM@ ( i -- c-addr u )   \ the ith bookmark
  BM-FILE R/O OPEN-FILE IF 2DROP S" " EXIT THEN {: ix f :}
  ix 0 ?DO BM-LN 256 f READ-LINE 2DROP DROP LOOP  BM-LN 256 f READ-LINE 2DROP
  f CLOSE-FILE DROP BM-LN SWAP ;
: COUNT-BMS ( -- )
  0 TO #BMS  BM-FILE R/O OPEN-FILE IF DROP EXIT THEN {: f :}
  BEGIN BM-LN 256 f READ-LINE 0= AND NIP WHILE #BMS 1+ TO #BMS REPEAT f CLOSE-FILE DROP ;
: BM-ROW ( ix row -- )  SWAP BM@ 9 /STRING ROT >R 0 R> 2SWAP 53 AT-FIELD ;
: BOOKMARKS ( -- )
  COUNT-BMS  BLACK FILL-SCREEN S" Gopher bookmarks" TITLE-BAR
  S" Up/Down, Enter goes, Esc back" KEY-BAR
  #BMS 0= IF GRAY COLOR 0 2 S" No bookmarks yet: A adds one" AT-TEXT GETKEY DROP EXIT THEN
  #BMS 0 ['] BM-ROW LIST-PICK K-ENTER = IF BM@ T-URL 258 PLACE-MAX T-URL COUNT GO-URL ELSE DROP THEN ;

\ ---------------------------------------------------------------- the screen
22 CONSTANT MENU-ROWS   0 VALUE TOP   -1 VALUE SHOWN-TOP   0 VALUE SHOWN-SEL   0 VALUE KEY-NOW
: LINE-ROW ( line row -- )   \ a line of the menu: the type on an item's first line
  {: ln row | ix t :}
  ln LINE-ITEM TO ix
  ix ITEM@ DUP 0= IF 2DROP FALSE HILITE 0 row S" " 53 AT-FIELD EXIT THEN
  OVER C@ TO t  0 FIELD#  ln LINE-PIECE >R /STRING R> MIN
  $CLEAR  ln ix FIRST-LINE = IF t TYPE-TAG ELSE S"    " THEN $+ BL $C+ $+
  ix SEL = DUP HILITE 0= IF t TYPE-COLOR COLOR THEN
  0 row 53 $AT-FIELD  FALSE HILITE ;
: ITEM-LINES ( ix -- )   \ redraw an item's lines that are on the screen
  DUP LAST-LINE 1+ SWAP FIRST-LINE ?DO
    I TOP - DUP 0 MENU-ROWS WITHIN IF I SWAP 1+ LINE-ROW ELSE DROP THEN LOOP ;
: SHOW-SEL ( -- )   \ scroll so that the chosen item is on the screen, all of it if it fits
  #ITEMS 0= IF 0 TO TOP EXIT THEN
  SEL LAST-LINE TOP MENU-ROWS + < 0= IF SEL LAST-LINE MENU-ROWS - 1+ TO TOP THEN
  SEL FIRST-LINE TOP < IF SEL FIRST-LINE TO TOP THEN ;
: DRAW-MENU ( -- )
  SHOW-SEL
  TOP SHOWN-TOP = IF SHOWN-SEL SEL <> IF SHOWN-SEL ITEM-LINES SEL ITEM-LINES THEN
  ELSE MENU-ROWS 0 DO TOP I + #LINES < IF TOP I + I 1+ LINE-ROW ELSE I 1+ DUP CLEAR-ROWS THEN LOOP THEN
  TOP TO SHOWN-TOP  SEL TO SHOWN-SEL ;
: PICK-ITEM ( -- key )   \ move about the menu until another key
  -1 TO SHOWN-TOP
  BEGIN
    DRAW-MENU  GETKEY TO KEY-NOW
    KEY-NOW K-UP = IF SEL 1- 0 MAX TO SEL ELSE
    KEY-NOW K-DOWN = IF SEL 1+ #ITEMS 1- MIN 0 MAX TO SEL ELSE
    KEY-NOW K-PRIOR = IF #LINES IF TOP MENU-ROWS - 0 MAX LINE-ITEM TO SEL THEN ELSE
    KEY-NOW K-NEXT = IF #LINES IF TOP MENU-ROWS + #LINES 1- MIN LINE-ITEM TO SEL THEN ELSE
    KEY-NOW K-HOME = IF 0 TO SEL ELSE
    KEY-NOW K-END = IF #ITEMS 1- 0 MAX TO SEL ELSE
    KEY-NOW EXIT THEN THEN THEN THEN THEN THEN
  AGAIN ;
: DRAW ( -- )
  BLACK FILL-SCREEN
  <$ G-HOST COUNT $+ G-SEL C@ IF [CHAR] / $C+ G-SEL COUNT $+ THEN $> TITLE-BAR
  G-WHY C@ IF ORANGE COLOR BLACK TEXT-BG ! 0 23 G-WHY COUNT 53 MIN AT-TEXT 0 G-WHY C! THEN
  S" Enter follow, Bksp back, G go, A add, B marks, Esc" KEY-BAR ;
: GOPHER-HELP ( -- )
  S" Gopher" TEXT-PAGE
  S" Gopher is the Internet's menus of text, from before" PAGE-LINE
  S" the web, still kept up by enthusiasts. Each line of" PAGE-LINE
  S" a menu is marked: dir another menu, txt a text to" PAGE-LINE
  S" read, ask a search, web a web address, bin a file" PAGE-LINE
  S" to save (Y saves it in apps/net)." PAGE-LINE
  S" " PAGE-LINE
  S" Enter follows a line; Backspace or Left goes back." PAGE-LINE
  S" G goes to an address: gopher://host:port/1selector" PAGE-LINE
  S" (the 1 is the type: 1 a menu, 0 a text). H goes" PAGE-LINE
  S" home (gopher.floodgap.com). A adds a bookmark to" PAGE-LINE
  S" apps/net/gopher.bm, and B lists them." PAGE-LINE
  WAIT-PAGE ;
: GOPHER ( -- )
  MAX-ITEMS CELLS ALLOCATE IF DROP EXIT THEN TO ITEMS
  MAX-LINES 4 * ALLOCATE IF DROP ITEMS FREE DROP EXIT THEN TO LINES
  MAX-ITEMS 2* ALLOCATE IF DROP LINES FREE DROP ITEMS FREE DROP EXIT THEN TO FIRSTS
  0 TO #LINES
  APP-SCREEN  0 TO #BACKS  0 TO #ITEMS  0 TO MENU-FILE
  HOME-PLACE  SHOW-MENU DROP
  BEGIN
    DRAW
    PICK-ITEM
    CASE
      K-ENTER OF SEL FOLLOW ENDOF
      K-BS OF BACK ENDOF  127 OF BACK ENDOF  K-LEFT OF BACK ENDOF
      [CHAR] g OF S" gopher://" ASK-LINE IF GO-URL ELSE 2DROP THEN ENDOF
      [CHAR] G OF S" gopher://" ASK-LINE IF GO-URL ELSE 2DROP THEN ENDOF
      [CHAR] h OF PUSH-PLACE HOME-PLACE SHOW-MENU DROP ENDOF
      [CHAR] H OF PUSH-PLACE HOME-PLACE SHOW-MENU DROP ENDOF
      [CHAR] a OF ADD-BOOKMARK ENDOF  [CHAR] A OF ADD-BOOKMARK ENDOF
      [CHAR] b OF BOOKMARKS ENDOF  [CHAR] B OF BOOKMARKS ENDOF
      K-F1 OF GOPHER-HELP ENDOF
      K-ESC OF CLOSE-MENU FIRSTS FREE DROP LINES FREE DROP ITEMS FREE DROP END-APP-SCREEN EXIT ENDOF
    ENDCASE
  AGAIN ;
