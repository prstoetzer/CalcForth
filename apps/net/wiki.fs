\ wiki.fs -- a Wikipedia reader: find an article by its title, or take one
\ at random, and read it a screen at a time, section by section.
\   INCLUDE apps/net/wiki.fs   then   WIKI
\ Articles come as plain text from Wikipedia's API and go to the SD card
\ (apps/net/wiki.txt) as they arrive, so long ones fit; the last one can be
\ read again without Wi-Fi. The language is set in apps/net/wiki.cfg, as
\ LANGUAGE de  (English if there is no file).
\ Text from Wikipedia is under CC BY-SA 4.0; each article ends with where
\ it came from.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/view.fs
REQUIRE apps/lib/web.fs
REQUIRE apps/lib/json.fs
DECIMAL

CREATE WIKI-LANG 8 ALLOT   S" en" WIKI-LANG PLACE
: LANGUAGE ( "code" -- )  PARSE-NAME WIKI-LANG 8 PLACE-MAX ;
: WIKI-CFG ( -- c-addr u )  S" apps/net/wiki.cfg" ;
: WIKI-TXT ( -- c-addr u )  S" apps/net/wiki.txt" ;
: WIKI-NEW ( -- c-addr u )  S" apps/net/wiki.new" ;   \ an article as it comes
: WIKI-HIST ( -- c-addr u )  S" apps/net/wiki-history.txt" ;
: <WIKI-URL ( -- )  <URL S" https://" URL+ WIKI-LANG COUNT URL+ S" .wikipedia.org" URL+ ;
CREATE WIKI-TITLE 130 ALLOT   0 WIKI-TITLE C!     \ the article's title, in UTF-8
CREATE SHOW$ 130 ALLOT                             \ a title in the fonts' characters
: SHOWN ( c-addr u -- c-addr' u' )  SHOW$ 1+ 128 <OUT UTF8>OUT OUT> ;

\ ---------------------------------------------------------------- an article to a file

\ The text going to the file, a buffer at a time
CREATE WOUT 1024 ALLOT   0 VALUE #WOUT   0 VALUE WFILE
0 VALUE W-LAST1   0 VALUE W-LAST2      \ the last two characters written
: W-FLUSH ( -- )  WOUT #WOUT WFILE WRITE-FILE DROP  0 TO #WOUT ;
: W-C ( char -- )
  #WOUT 1024 = IF W-FLUSH THEN  DUP WOUT #WOUT + C!  #WOUT 1+ TO #WOUT
  W-LAST1 TO W-LAST2  TO W-LAST1 ;
: W-S ( c-addr u -- )  BOUNDS ?DO I C@ W-C LOOP ;
: W-BREAK ( -- )  W-LAST1 10 <> IF 10 W-C THEN ;              \ a new line
: W-PARA ( -- )  W-BREAK W-LAST2 10 <> IF 10 W-C THEN ;       \ and a blank one

\ Lines that start with = are headings (== History ==): written with
\ character 1 before them, the deeper ones indented
CREATE WHEAD 130 ALLOT
0 VALUE W-LINE-START   0 VALUE W-IN-HEAD
: W-HEADING ( -- )
  OUT> 0 {: n :}
  BEGIN DUP IF OVER C@ [CHAR] = = ELSE FALSE THEN WHILE 1 /STRING n 1+ TO n REPEAT
  BEGIN DUP IF 2DUP + 1- C@ DUP [CHAR] = = SWAP BL = OR ELSE FALSE THEN WHILE 1- REPEAT
  TRIM DUP 0= IF 2DROP EXIT THEN
  W-PARA 1 W-C  n 2 - 0 MAX 2* 0 ?DO BL W-C LOOP  W-S  W-BREAK ;
: W-CP ( cp -- )   \ a character of the article
  DUP 10 = IF DROP  W-IN-HEAD IF W-HEADING FALSE TO W-IN-HEAD ELSE W-PARA THEN
    TRUE TO W-LINE-START EXIT THEN
  W-LINE-START IF FALSE TO W-LINE-START
    DUP [CHAR] = = IF TRUE TO W-IN-HEAD  WHEAD 128 <OUT THEN THEN
  W-IN-HEAD IF OUT-CP EXIT THEN
  STAND-IN IF W-S ELSE W-C THEN ;

\ A JSON string, a byte at a time: its characters go to W-CP
0 VALUE JS-STATE   0 VALUE JS-HEX   0 VALUE JS-HI
: JS-CP ( cp -- )   \ joining surrogate pairs
  DUP $D800 $DC00 WITHIN IF TO JS-HI EXIT THEN
  DUP $DC00 $E000 WITHIN IF JS-HI IF $DC00 - JS-HI $D800 - 10 LSHIFT OR $10000 + ELSE DROP $FFFD THEN THEN
  0 TO JS-HI  W-CP ;
: HEX-DIGIT ( char -- n )   \ 0 for one that is not hex
  DUP [CHAR] 0 [CHAR] 9 1+ WITHIN IF [CHAR] 0 - EXIT THEN
  >UPPER DUP [CHAR] A [CHAR] F 1+ WITHIN IF [CHAR] A - 10 + ELSE DROP 0 THEN ;
: JS-BYTE ( byte -- end? )   \ true at the closing quote
  JS-STATE 0= IF
    DUP [CHAR] " = IF DROP TRUE EXIT THEN
    DUP 92 = IF DROP 1 TO JS-STATE FALSE EXIT THEN
    U8-BYTE IF JS-CP THEN FALSE EXIT THEN
  JS-STATE 1 = IF 0 TO JS-STATE
    DUP [CHAR] n = IF DROP 10 JS-CP FALSE EXIT THEN
    DUP [CHAR] t = IF DROP 9 JS-CP FALSE EXIT THEN
    DUP [CHAR] u = IF DROP 2 TO JS-STATE 0 TO JS-HEX FALSE EXIT THEN
    DUP [CHAR] r = OVER [CHAR] b = OR OVER [CHAR] f = OR IF DROP FALSE EXIT THEN
    JS-CP FALSE EXIT THEN
  HEX-DIGIT JS-HEX 4 LSHIFT + TO JS-HEX                   \ \uXXXX
  JS-STATE 1+ DUP TO JS-STATE 6 = IF 0 TO JS-STATE JS-HEX JS-CP THEN FALSE ;

\ Looking for text in what comes: a byte at a time
CREATE PAT 20 ALLOT   0 VALUE PAT-I
: PAT! ( c-addr u -- )  PAT PLACE  0 TO PAT-I ;
: PAT-BYTE ( byte -- found? )
  DUP PAT 1+ PAT-I + C@ = IF DROP PAT-I 1+ DUP TO PAT-I PAT C@ = IF 0 TO PAT-I TRUE ELSE FALSE THEN EXIT THEN
  PAT 1+ C@ = IF 1 ELSE 0 THEN TO PAT-I FALSE ;

\ What comes is read for its parts: 0 looking for the title, 1 the title,
\ 2 looking for the text, 3 the text, 4 the end
0 VALUE PHASE   0 VALUE T-ESC   CREATE WBUF 512 ALLOT
: TITLE-BYTE ( byte -- )   \ the title, as it is (UTF-8)
  T-ESC IF FALSE TO T-ESC ELSE
    DUP 92 = IF DROP TRUE TO T-ESC EXIT THEN
    DUP [CHAR] " = IF DROP 2 TO PHASE  S\" \"extract\":\"" PAT!
      1 W-C WIKI-TITLE COUNT SHOWN W-S 10 W-C 10 W-C  TRUE TO W-LINE-START EXIT THEN
  THEN
  WIKI-TITLE C@ 127 < IF WIKI-TITLE COUNT + C!  WIKI-TITLE C@ 1+ WIKI-TITLE C! ELSE DROP THEN ;
: ARTICLE-BYTE ( byte -- )
  PHASE CASE
    0 OF PAT-BYTE IF 1 TO PHASE 0 WIKI-TITLE C! FALSE TO T-ESC THEN ENDOF
    1 OF TITLE-BYTE ENDOF
    2 OF PAT-BYTE IF 3 TO PHASE 0 TO JS-STATE 0 TO U8-NEED THEN ENDOF
    3 OF JS-BYTE IF 4 TO PHASE THEN ENDOF
    >R DROP R>
  ENDCASE ;
: SOURCE-NOTE ( -- )   \ where the text came from, at its end
  W-PARA S" From Wikipedia, under the CC BY-SA 4.0 licence:" W-S W-BREAK
  S" https://" W-S WIKI-LANG COUNT W-S S" .wikipedia.org/wiki/" W-S
  WIKI-TITLE COUNT SHOWN BOUNDS ?DO I C@ DUP BL = IF DROP [CHAR] _ THEN W-C LOOP  W-BREAK ;
: GET-ARTICLE ( url-addr u -- flag )   \ fetch an article's text into the file
  S" Fetching the article..." NOTE-BAR
  WEB-OPEN ?DUP IF NIP WEB-ERROR$ NOTE-BAR GETKEY DROP FALSE EXIT THEN {: in | got :}
  WIKI-NEW W/O CREATE-FILE IF DROP in CLOSE-FILE DROP
    S" Could not write the article to the SD card" NOTE-BAR GETKEY DROP FALSE EXIT THEN TO WFILE
  0 TO #WOUT  10 TO W-LAST1  10 TO W-LAST2  FALSE TO W-IN-HEAD  TRUE TO W-LINE-START
  0 TO PHASE  S\" \"title\":\"" PAT!  0 TO JS-HI
  BEGIN WBUF 512 in READ-FILE 0= OVER 0<> AND WHILE
    WBUF OVER BOUNDS ?DO I C@ ARTICLE-BYTE LOOP
    got + DUP TO got  DUP 8192 / SWAP 512 - 8192 / <> IF
      $CLEAR S" Reading the article: " $+ got 1024 / N>$ $+ S"  KB" $+ $@ NOTE-BAR THEN
  REPEAT DROP
  in CLOSE-FILE DROP
  PHASE 3 >= IF SOURCE-NOTE THEN  W-FLUSH  WFILE CLOSE-FILE DROP
  PHASE 3 < IF WIKI-NEW DELETE-FILE DROP
    S" There is no article by that name -- any key" NOTE-BAR GETKEY DROP FALSE EXIT THEN
  WIKI-TXT DELETE-FILE DROP  WIKI-NEW WIKI-TXT RENAME-FILE DROP  TRUE ;
: ARTICLE-URL ( title-addr u -- )   \ the address for an article's text, from its title
  <WIKI-URL  S" /w/api.php?action=query&prop=extracts&explaintext=1&exsectionformat=wiki" URL+
  S" &redirects=1&format=json&formatversion=2&titles=" URL+ URL-ENC+ ;
: RANDOM-URL ( -- )
  <WIKI-URL  S" /w/api.php?action=query&generator=random&grnnamespace=0&grnlimit=1" URL+
  S" &prop=extracts&explaintext=1&exsectionformat=wiki&format=json&formatversion=2" URL+ ;

\ ---------------------------------------------------------------- the titles read

15 CONSTANT #HIST-MAX   CREATE HIST #HIST-MAX 128 * ALLOT   0 VALUE #HIST
: HIST-TITLE ( i -- c-addr u )  128 * HIST + COUNT ;
CREATE HLINE 200 ALLOT
: LOAD-HIST ( -- )
  0 TO #HIST
  WIKI-HIST R/O OPEN-FILE IF DROP EXIT THEN {: f :}
  BEGIN #HIST #HIST-MAX < IF HLINE 200 f READ-LINE 0= AND ELSE 0 FALSE THEN WHILE
    HLINE SWAP TRIM DUP IF #HIST 128 * HIST + 128 PLACE-MAX #HIST 1+ TO #HIST ELSE 2DROP THEN
  REPEAT DROP  f CLOSE-FILE DROP ;
: SAVE-HIST ( -- )
  WIKI-HIST W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  #HIST 0 ?DO I HIST-TITLE f WRITE-LINE DROP LOOP  f CLOSE-FILE DROP ;
: HIST+ ( c-addr u -- )   \ a title to the top of the list, once
  HLINE 128 PLACE-MAX HLINE COUNT
  #HIST 0 ?DO 2DUP I HIST-TITLE COMPARE 0= IF
      HIST I 128 * + DUP 128 + SWAP #HIST I - 1- 128 * MOVE  #HIST 1- TO #HIST LEAVE THEN LOOP
  HIST DUP 128 + #HIST #HIST-MAX 1- MIN 128 * MOVE
  HIST 128 PLACE-MAX  #HIST 1+ #HIST-MAX MIN TO #HIST  SAVE-HIST ;

: READ-LAST ( -- )   \ the article in the file
  WIKI-TXT WIKI-TITLE C@ IF WIKI-TITLE COUNT SHOWN ELSE S" Wikipedia" THEN VIEW-FILE ;
: HAVE-LAST? ( -- flag )  WIKI-TXT FILE-EXISTS? ;

\ ---------------------------------------------------------------- finding titles

12 CONSTANT #FOUND-MAX
CREATE FOUND #FOUND-MAX 128 * ALLOT   CREATE FOUND-WHAT #FOUND-MAX 64 * ALLOT   0 VALUE #FOUND
4000 CONSTANT /FIND   CREATE FIND-JSON /FIND ALLOT
: FOUND-ROW ( i row -- )   \ a title, and what it is in grey
  {: f row :}
  f 128 * FOUND + COUNT SHOWN 0 row 2SWAP 53 AT-FIELD
  TEXT-BG @ CYAN = 0= IF LIGHT-GRAY COLOR THEN
  0 row 1+ S"   " AT-TEXT  2 row 1+ f 64 * FOUND-WHAT + COUNT 51 AT-FIELD ;
: FIND-TITLES ( c-addr u -- )   \ titles that start with some text, to choose one
  <WIKI-URL S" /w/rest.php/v1/search/title?limit=12&q=" URL+ URL-ENC+
  S" Looking..." NOTE-BAR
  URL> FIND-JSON /FIND FETCH ?DUP IF NIP WEB-ERROR$ NOTE-BAR GETKEY DROP EXIT THEN
  0 TO #FOUND
  FIND-JSON SWAP S" pages" JSON-PATH IF JSON-ITEMS
    BEGIN #FOUND #FOUND-MAX < IF JSON-NEXT ELSE FALSE THEN WHILE
      2DUP S" title" JSON-KEY IF #FOUND 128 * FOUND + 1+ 127 JSON$ NIP #FOUND 128 * FOUND + C! ELSE 0 #FOUND 128 * FOUND + C! THEN
      S" description" JSON-KEY IF 2DUP JSON-NULL? IF 2DROP 0 ELSE
        #FOUND 64 * FOUND-WHAT + 1+ 63 <OUT JSON>OUT OUT-LEN THEN ELSE 0 THEN
      #FOUND 64 * FOUND-WHAT + C!
      #FOUND 1+ TO #FOUND
    REPEAT 2DROP THEN
  #FOUND 0= IF S" No titles found -- any key" NOTE-BAR GETKEY DROP EXIT THEN
  BLACK FILL-SCREEN S" Which article?" TITLE-BAR  S" Up/Down choose, Enter reads it, Esc back" KEY-BAR
  0 TO LIST-TOP  2 TO LIST-H  1 TO LIST-ROW  22 TO LIST-ROWS
  #FOUND 0 ['] FOUND-ROW LIST-PICK  K-ENTER = IF
    128 * FOUND + COUNT ARTICLE-URL URL> GET-ARTICLE IF WIKI-TITLE COUNT HIST+ READ-LAST THEN
  ELSE DROP THEN ;

\ ---------------------------------------------------------------- the app

: MENU-ROW ( i row -- )
  {: m row :}
  m 0= IF 0 row S" Find an article by its title" 53 AT-FIELD EXIT THEN
  m 1 = IF 0 row S" A random article" 53 AT-FIELD EXIT THEN
  m 2 = IF 0 row S" The last article again" 53 AT-FIELD EXIT THEN
  m 3 - HIST-TITLE SHOWN 2 row 2SWAP 51 AT-FIELD  0 row S"   " AT-TEXT ;
: WIKI-CHOICE ( i -- )
  DUP 0= IF DROP S" Titles that start with:" ASK-LINE
    IF TRIM DUP IF FIND-TITLES ELSE 2DROP THEN ELSE 2DROP THEN EXIT THEN
  DUP 1 = IF DROP RANDOM-URL URL> GET-ARTICLE IF WIKI-TITLE COUNT HIST+ READ-LAST THEN EXIT THEN
  DUP 2 = IF DROP HAVE-LAST? IF READ-LAST ELSE S" No article yet -- any key" NOTE-BAR GETKEY DROP THEN
    EXIT THEN
  3 - HIST-TITLE ARTICLE-URL URL> GET-ARTICLE IF WIKI-TITLE COUNT HIST+ READ-LAST THEN ;
: WIKI ( -- )
  APP-SCREEN  S" en" WIKI-LANG PLACE  WIKI-CFG ?INCLUDE DROP  LOAD-HIST  0 WIKI-TITLE C!
  0 TO LIST-TOP  0
  BEGIN
    BLACK FILL-SCREEN
    $CLEAR S" Wikipedia (" $+ WIKI-LANG COUNT $+ [CHAR] ) $C+ $@ TITLE-BAR
    S" Up/Down choose, Enter, Esc leaves" KEY-BAR
    1 TO LIST-H  2 TO LIST-ROW  21 TO LIST-ROWS
    #HIST 3 + SWAP ['] MENU-ROW LIST-PICK
    CASE
      K-ENTER OF DUP WIKI-CHOICE ENDOF
      K-ESC OF DROP END-APP-SCREEN EXIT ENDOF
    ENDCASE
    #HIST 2 + MIN
  AGAIN ;
