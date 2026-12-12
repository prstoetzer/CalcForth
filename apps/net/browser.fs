\ browser.fs -- a web browser for text, in the manner of Lynx and ELinks:
\ a page is shown as text, with its headings, lists and numbered links.
\   INCLUDE apps/net/browser.fs   then   BROWSER
\ Keys on a page: Tab and ` choose the next or the last link; Enter follows
\ it (or type its number, then Enter); Backspace goes back; G an address;
\ W searches the web; A adds a bookmark; I shows the address; R loads it
\ again; H or Esc goes back to the start. As in any reading: arrows and
\ PgUp/PgDn move, S lists the headings, F finds words.
\ A picture is a numbered link, [3][its description]: Enter shows it on
\ the whole screen (JPEG, PNG, GIF or BMP), and S there keeps it in
\ /pictures; a link to a picture shows it the same way. It runs no
\ JavaScript, so pages that are made by scripts show little. A page goes
\ to the SD card as it comes (apps/net/page.txt), so long ones fit; up to
\ 500 links are numbered. Bookmarks are in apps/net/bookmarks.txt, a line
\ each: a name, a bar, the address. apps/net/browser.cfg can set where W
\ searches:  SEARCH-WITH https://marginalia-search.com/search?query=

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/text.fs
REQUIRE apps/lib/view.fs
REQUIRE apps/lib/web.fs
DECIMAL

\ ---------------------------------------------------------------- addresses

\ Strings longer than 255: a cell of length, then the text
: LS@ ( addr -- c-addr u )  DUP CELL+ SWAP @ ;
: LS! ( c-addr u addr size -- )  ROT MIN 2DUP SWAP !  SWAP CELL+ SWAP MOVE ;
512 CONSTANT /ADDR
CREATE PAGE-URL /ADDR CELL+ ALLOT    0 PAGE-URL !     \ the page shown
CREATE BASE-URL /ADDR CELL+ ALLOT    0 BASE-URL !     \ what its links are relative to
CREATE NEXT-URL /ADDR CELL+ ALLOT    0 NEXT-URL !     \ where to go next
CREATE PREV-URL /ADDR CELL+ ALLOT    0 PREV-URL !
CREATE POST-BODY /ADDR CELL+ ALLOT   0 POST-BODY !    \ a form to send there
CREATE SEARCH$ /ADDR CELL+ ALLOT
: SEARCH-WITH ( "address" -- )  0 PARSE TRIM SEARCH$ /ADDR LS! ;
CREATE PAGE-TITLE 64 ALLOT   0 PAGE-TITLE C!
: PAGE-TXT ( -- c-addr u )  S" apps/net/page.txt" ;
: PAGE-NEW ( -- c-addr u )  S" apps/net/page.new" ;
: MARKS-FILE ( -- c-addr u )  S" apps/net/bookmarks.txt" ;

: HTTP? ( c-addr u -- flag )   \ can the browser open it?
  2DUP S" http://" PREFIX? >R S" https://" PREFIX? R> OR ;
: SCHEME? ( c-addr u -- flag )   \ does it start with a scheme, as https: or mailto: do?
  0 ?DO DUP I + C@ DUP [CHAR] : = IF 2DROP I 1 > UNLOOP EXIT THEN
    >UPPER DUP [CHAR] A [CHAR] Z 1+ WITHIN SWAP [CHAR] + = OR 0= IF DROP FALSE UNLOOP EXIT THEN
  LOOP DROP FALSE ;
: SITE-LEN ( c-addr u -- n )   \ how long its scheme://host part is; 0 without one
  {: a u :} a u S" ://" SEARCH 0= IF 2DROP 0 EXIT THEN
  DROP a - 3 + {: n :}
  BEGIN n u < IF a n + C@ DUP [CHAR] / <> OVER [CHAR] ? <> AND SWAP [CHAR] # <> AND ELSE FALSE THEN
  WHILE n 1+ TO n REPEAT n ;
: QUERY-AT ( c-addr u -- n )   \ where its ? or # is, or its length
  {: a u | n :}
  BEGIN n u < IF a n + C@ DUP [CHAR] ? <> SWAP [CHAR] # <> AND ELSE FALSE THEN WHILE n 1+ TO n REPEAT n ;
: DIR-LEN ( c-addr u -- n )   \ up to and with the last / of its path
  2DUP SITE-LEN {: a u s | n :}
  a u QUERY-AT TO n
  BEGIN n s > IF a n + 1- C@ [CHAR] / <> ELSE FALSE THEN WHILE n 1- TO n REPEAT n ;
: URL-SAFE+ ( c-addr u -- )   \ an address as it is, but no #part, and spaces as %20
  BOUNDS ?DO I C@ DUP [CHAR] # = IF DROP LEAVE THEN
    DUP BL = IF DROP S" %20" URL+ ELSE DUP BL < IF DROP ELSE URL-C THEN THEN LOOP ;
: URL-CUT ( from n -- )   \ take n bytes out of URL-BUF
  {: f n :} URL-BUF f + n + URL-BUF f + #URL f - n - MOVE  #URL n - TO #URL ;
0 VALUE SITE-END   0 VALUE DOT-P
: DOTS ( -- )   \ take ./ and segment/../ out of the path in URL-BUF
  URL> SITE-LEN TO SITE-END
  BEGIN URL-BUF SITE-END + #URL SITE-END - S" /./" SEARCH WHILE DROP URL-BUF - 2 URL-CUT REPEAT 2DROP
  BEGIN URL-BUF SITE-END + #URL SITE-END - S" /../" SEARCH WHILE
    DROP URL-BUF - TO DOT-P
    DOT-P BEGIN DUP SITE-END > IF DUP 1- URL-BUF + C@ [CHAR] / <> ELSE FALSE THEN WHILE 1- REPEAT
    DUP SITE-END > IF 1- THEN  DOT-P 3 + OVER - URL-CUT
  REPEAT 2DROP ;
\ An address from a page, made whole against BASE-URL, into URL-BUF
: RESOLVE ( href-addr u -- )
  TRIM <URL
  2DUP SCHEME? IF URL-SAFE+ EXIT THEN
  BASE-URL LS@ {: h hu b bu :}
  hu 0= IF b bu URL-SAFE+ EXIT THEN
  h C@ [CHAR] # = IF b bu URL-SAFE+ EXIT THEN
  hu 2 >= IF h C@ [CHAR] / = h 1+ C@ [CHAR] / = AND IF            \ //host/path
    b bu S" :" SEARCH IF DROP b - 1+ b SWAP URL+ ELSE 2DROP S" https:" URL+ THEN
    h hu URL-SAFE+ EXIT THEN THEN
  h C@ [CHAR] / = IF b bu SITE-LEN b SWAP URL+  h hu URL-SAFE+ DOTS EXIT THEN
  h C@ [CHAR] ? = IF b bu QUERY-AT b SWAP URL+  h hu URL-SAFE+ EXIT THEN
  b bu DIR-LEN b OVER URL+  b bu SITE-LEN = IF [CHAR] / URL-C THEN
  h hu URL-SAFE+ DOTS ;

\ ---------------------------------------------------------------- links and forms

500 CONSTANT #LINKS-MAX
CREATE L-OFF #LINKS-MAX CELLS ALLOT    \ where each starts in the page's text
CREATE L-LEN #LINKS-MAX CELLS ALLOT    \ how long it is there
CREATE L-URL #LINKS-MAX CELLS ALLOT    \ its address, or a field's name, in LTEXT
CREATE L-VAL #LINKS-MAX CELLS ALLOT    \ a field's or button's value, in LTEXT
CREATE L-KIND #LINKS-MAX ALLOT         \ 0 a link, 1 a field to type in, 2 a button that sends, 3 a picture
CREATE L-FORM #LINKS-MAX ALLOT         \ the form of a field or button
0 VALUE #LINKS   0 VALUE IN-LINK
24000 CONSTANT /LTEXT   CREATE LTEXT /LTEXT ALLOT   0 VALUE #LTEXT
: LTEXT+ ( c-addr u -- offset | -1 )   \ keep some text
  DUP CELL+ #LTEXT + ALIGNED /LTEXT > IF 2DROP -1 EXIT THEN
  #LTEXT >R  DUP LTEXT R@ + !  LTEXT R@ + CELL+ SWAP MOVE
  LTEXT R@ + @ CELL+ R@ + ALIGNED TO #LTEXT  R> ;
: LTEXT@ ( offset -- c-addr u )  DUP 0< IF DROP 0 0 ELSE LTEXT + LS@ THEN ;
8 CONSTANT #FORMS-MAX
CREATE F-ACTION #FORMS-MAX CELLS ALLOT   CREATE F-POST #FORMS-MAX ALLOT
0 VALUE #FORMS   -1 VALUE CUR-FORM
64 CONSTANT #HID-MAX                    \ hidden fields, sent with their forms
CREATE H-FORM #HID-MAX ALLOT   CREATE H-NAME #HID-MAX CELLS ALLOT   CREATE H-VAL #HID-MAX CELLS ALLOT
0 VALUE #HID

\ ---------------------------------------------------------------- writing the page

CREATE WOUT 1024 ALLOT   0 VALUE #WOUT   0 VALUE WFILE   0 VALUE W-POS
0 VALUE W-LAST1   0 VALUE W-LAST2   0 VALUE W-SPACE
: W-FLUSH ( -- )  WOUT #WOUT WFILE WRITE-FILE DROP  0 TO #WOUT ;
: W-C ( char -- )
  #WOUT 1024 = IF W-FLUSH THEN  DUP WOUT #WOUT + C!  #WOUT 1+ TO #WOUT  W-POS 1+ TO W-POS
  W-LAST1 TO W-LAST2  TO W-LAST1 ;
: W-BREAK ( -- )  FALSE TO W-SPACE  W-LAST1 10 <> IF 10 W-C THEN ;   \ a new line
: W-PARA ( -- )  W-BREAK  W-LAST2 10 <> IF 10 W-C THEN ;             \ and a blank one
: W-TEXT ( char -- )   \ a character that shows, after a space if one is waiting
  W-SPACE IF FALSE TO W-SPACE  W-LAST1 BL 1+ U< 0= IF BL W-C THEN THEN  W-C ;
: W-TEXTS ( c-addr u -- )  BOUNDS ?DO I C@ W-TEXT LOOP ;
: W-UTF8 ( c-addr u -- )   \ UTF-8 text, as the fonts can show it
  BEGIN DUP WHILE 2DUP UTF8-NEXT >R STAND-IN IF W-TEXTS ELSE W-TEXT THEN R> /STRING REPEAT 2DROP ;

0 VALUE PRE   0 VALUE IN-TITLE   0 VALUE DEPTH   0 VALUE END?
CREATE OL-NUM 16 CELLS ALLOT     \ the next number of each list; -1 for one without numbers
CREATE SKIP-TO 16 ALLOT   0 SKIP-TO C!   0 VALUE IN-COMMENT
CREATE TNAME 16 ALLOT
: PAGE-CP ( cp -- )   \ a character of the page's text
  IN-TITLE IF DUP BL 1+ U< IF DROP OUT-SPACE ELSE OUT-CP THEN EXIT THEN
  PRE IF
    DUP 10 = IF DROP 10 W-C EXIT THEN   DUP 13 = IF DROP EXIT THEN
    DUP 9 = IF DROP 4 0 DO BL W-C LOOP EXIT THEN   DUP BL = IF W-C EXIT THEN
  THEN
  DUP BL 1+ U< IF DROP TRUE TO W-SPACE EXIT THEN
  STAND-IN IF W-TEXTS ELSE W-TEXT THEN ;

: LINK-MARK ( -- )  [CHAR] [ W-TEXT  #LINKS N>$ W-TEXTS  [CHAR] ] W-C ;   \ [12]
: END-LINK ( -- )
  IN-LINK 0= IF EXIT THEN  FALSE TO IN-LINK
  W-POS L-OFF #LINKS 1- CELLS + @ - 200 MIN L-LEN #LINKS 1- CELLS + ! ;
: NEW-LINK ( c-addr u kind -- )   \ a link, a field or a button starts here
  END-LINK
  #LINKS #LINKS-MAX < 0= IF DROP 2DROP EXIT THEN
  >R LTEXT+ DUP 0< IF DROP R> DROP EXIT THEN
  L-URL #LINKS CELLS + !  R> L-KIND #LINKS + C!  CUR-FORM L-FORM #LINKS + C!
  -1 L-VAL #LINKS CELLS + !
  W-SPACE IF FALSE TO W-SPACE  W-LAST1 BL 1+ U< 0= IF BL W-C THEN THEN
  W-POS L-OFF #LINKS CELLS + !  0 L-LEN #LINKS CELLS + !
  #LINKS 1+ TO #LINKS  LINK-MARK  TRUE TO IN-LINK ;
: ATTR? ( attrs-addr u name-addr u -- c-addr u )   \ an attribute's value, or nothing
  ATTR IF XML-UNESCAPE ELSE 0 0 THEN ;
: SKIP-UNTIL ( -- )   \ leave out what is inside this element
  S" </" SKIP-TO PLACE  TNAME COUNT SKIP-TO COUNT + SWAP MOVE  TNAME C@ SKIP-TO C@ + SKIP-TO C! ;
: A-TAG ( attrs u -- )
  S" href" ATTR? DUP IF RESOLVE URL> 0 NEW-LINK ELSE 2DROP END-LINK THEN ;
: ALT-TEXT ( attrs u -- )  S" alt" ATTR? TRIM DUP IF [CHAR] [ W-TEXT W-UTF8 [CHAR] ] W-TEXT ELSE 2DROP THEN ;
: LEAD-N ( c-addr u -- n flag )   \ the digits at the start, if there are any (100px)
  DUP >R 0 0 2SWAP >NUMBER NIP R> <> >R D>S R> ;
: TINY? ( attrs u -- flag )   \ a picture said to be smaller than 32 pixels: a spacer or a counter
  2DUP S" width" ATTR? LEAD-N SWAP 32 < AND >R
  S" height" ATTR? LEAD-N SWAP 32 < AND R> OR ;
: IMG-TAG ( attrs u -- )   \ a picture: a link to it, unless it is in a link already
  IN-LINK IF 2DUP S" alt" ATTR? NIP NIP IF ALT-TEXT ELSE 2DROP S" [image]" W-TEXTS THEN EXIT THEN
  2DUP S" src" ATTR? {: a u s su :}
  su 0= s su S" data:" PREFIX? OR IF a u ALT-TEXT EXIT THEN   \ none to fetch: its words stand for it
  a u S" alt" ATTR? NIP 0= a u TINY? AND IF EXIT THEN
  s su RESOLVE URL> 3 NEW-LINK
  a u S" alt" ATTR? NIP IF a u ALT-TEXT ELSE S" [picture]" W-TEXTS THEN  END-LINK ;
: FIELD-BOX ( c-addr u -- )   \ a text field: what is in it, in 12 places
  [CHAR] [ W-TEXT  12 MIN DUP >R W-TEXTS  12 R> - 0 ?DO [CHAR] _ W-C LOOP  [CHAR] ] W-C ;
: INPUT-TAG ( attrs u -- )   \ only fields in a form are numbered
  CUR-FORM 0< IF 2DROP EXIT THEN
  {: a u :}
  a u S" type" ATTR? {: t tu :}
  t tu S" hidden" ISAME? IF
    #HID #HID-MAX < CUR-FORM 0< 0= AND IF
      a u S" name" ATTR? LTEXT+ H-NAME #HID CELLS + !  a u S" value" ATTR? LTEXT+ H-VAL #HID CELLS + !
      CUR-FORM H-FORM #HID + C!  #HID 1+ TO #HID THEN EXIT THEN
  t tu S" |submit|image|button|" LISTED? IF
    a u S" name" ATTR? 2 NEW-LINK
    a u S" value" ATTR? DUP 0= IF 2DROP S" Submit" THEN
    IN-LINK IF 2DUP LTEXT+ L-VAL #LINKS 1- CELLS + ! THEN
    [CHAR] [ W-TEXT W-UTF8 [CHAR] ] W-C  END-LINK EXIT THEN
  t tu S" |checkbox|radio|file|reset|color|range|date|time|" LISTED? IF EXIT THEN
  a u S" name" ATTR? 1 NEW-LINK
  IN-LINK IF a u S" value" ATTR? 2DUP LTEXT+ L-VAL #LINKS 1- CELLS + ! FIELD-BOX END-LINK THEN ;
: BUTTON-TAG ( attrs u -- )   \ only a button that sends a form is numbered
  CUR-FORM 0< IF 2DROP EXIT THEN
  2DUP S" type" ATTR? S" |button|reset|" LISTED? IF 2DROP EXIT THEN
  2DUP S" name" ATTR? 2 NEW-LINK
  IN-LINK IF S" value" ATTR? LTEXT+ L-VAL #LINKS 1- CELLS + ! ELSE 2DROP THEN ;
: FORM-TAG ( attrs u -- )
  #FORMS #FORMS-MAX < 0= IF 2DROP -1 TO CUR-FORM EXIT THEN
  2DUP S" action" ATTR? RESOLVE URL> LTEXT+ F-ACTION #FORMS CELLS + !
  S" method" ATTR? S" post" ISAME? F-POST #FORMS + C!
  #FORMS TO CUR-FORM  #FORMS 1+ TO #FORMS ;
: LI-TAG ( -- )
  W-BREAK  DEPTH 1- 0 MAX 2* 0 ?DO BL W-C LOOP
  DEPTH IF OL-NUM DEPTH 1- 15 MIN CELLS + DUP @ DUP 0< IF 2DROP 183 W-C BL W-C EXIT THEN
    DUP 1+ ROT !  N>$ W-TEXTS [CHAR] . W-C BL W-C EXIT THEN
  183 W-C BL W-C ;
: LIST-OPEN ( numbered? -- )
  W-BREAK  IF 1 ELSE -1 THEN  OL-NUM DEPTH 15 MIN CELLS + !  DEPTH 1+ 16 MIN TO DEPTH ;
: LIST-CLOSE ( -- )  DEPTH 1- 0 MAX TO DEPTH  DEPTH IF W-BREAK ELSE W-PARA THEN ;
: IS ( c-addr u -- flag )  TNAME COUNT ISAME? ;           \ is the tag this one?
: AMONG ( c-addr u -- flag )  TNAME COUNT 2SWAP LISTED? ;  \ one of |p|div|...?
: DO-TAG ( c-addr u -- )   \ the text of a tag, without < and >
  OVER C@ [CHAR] / = DUP TO END? IF 1 /STRING THEN
  2DUP TAG-NAME DUP 15 > IF 2DROP 2DROP EXIT THEN TNAME PLACE  TNAME C@ /STRING
  S" a" IS IF END? IF 2DROP END-LINK ELSE A-TAG THEN EXIT THEN
  S" title" IS IF 2DROP END? IF OUT-TRIM OUT-LEN PAGE-TITLE C! FALSE TO IN-TITLE
    ELSE PAGE-TITLE 1+ 62 <OUT TRUE TO IN-TITLE THEN EXIT THEN
  S" |script|style|svg|template|select|" AMONG IF 2DROP END? 0= IF SKIP-UNTIL THEN EXIT THEN
  S" img" IS IF IMG-TAG EXIT THEN
  S" input" IS IF INPUT-TAG EXIT THEN
  S" textarea" IS IF END? IF 2DROP ELSE S" name" ATTR? 1 NEW-LINK
    IN-LINK IF 0 0 FIELD-BOX END-LINK THEN SKIP-UNTIL THEN EXIT THEN
  S" button" IS IF END? IF 2DROP END-LINK ELSE BUTTON-TAG THEN EXIT THEN
  S" form" IS IF END? IF 2DROP -1 TO CUR-FORM ELSE FORM-TAG THEN EXIT THEN
  S" base" IS IF S" href" ATTR? DUP IF BASE-URL /ADDR LS! ELSE 2DROP THEN EXIT THEN
  2DROP
  S" br" IS IF W-BREAK EXIT THEN
  S" li" IS IF END? 0= IF LI-TAG THEN EXIT THEN
  S" ul" IS IF END? IF LIST-CLOSE ELSE FALSE LIST-OPEN THEN EXIT THEN
  S" ol" IS IF END? IF LIST-CLOSE ELSE TRUE LIST-OPEN THEN EXIT THEN
  S" pre" IS IF END? IF PRE 1- 0 MAX ELSE PRE 1+ THEN TO PRE  W-PARA EXIT THEN
  S" hr" IS IF W-PARA 40 0 DO 128 W-C LOOP W-PARA EXIT THEN
  S" |h1|h2|h3|h4|h5|h6|" AMONG IF W-PARA END? 0= IF 1 W-C THEN EXIT THEN
  S" dd" IS IF W-BREAK END? 0= IF BL W-C BL W-C THEN EXIT THEN
  S" |td|th|" AMONG IF TRUE TO W-SPACE EXIT THEN
  S" |p|blockquote|table|dl|figure|" AMONG IF W-PARA EXIT THEN
  S" |div|section|article|header|footer|nav|main|aside|tr|dt|address|details|summary|" AMONG
  S" |fieldset|caption|noscript|option|figcaption|center|" AMONG OR IF W-BREAK THEN ;

\ ---------------------------------------------------------------- reading the page as it comes

16384 CONSTANT /WIN   CREATE WIN /WIN ALLOT
0 VALUE #WIN   0 VALUE WI   0 VALUE WEOF   0 VALUE WFID
: WFILL ( -- )   \ until the window is full or the page ends
  BEGIN WEOF 0= #WIN /WIN < AND WHILE
    WIN #WIN + /WIN #WIN - WFID READ-FILE IF DROP TRUE TO WEOF ELSE
      DUP 0= IF DROP TRUE TO WEOF ELSE #WIN + TO #WIN THEN THEN
  REPEAT ;
: WSHIFT ( -- )  WIN WI + WIN #WIN WI - MOVE  #WIN WI - TO #WIN  0 TO WI ;
: REST ( -- c-addr u )  WIN WI + #WIN WI - ;
: WAIT? ( -- flag )  WEOF 0= ;   \ more may come
: SKIPPING ( -- flag )   \ inside a script or the like: to its end tag; false to wait for more
  REST SKIP-TO COUNT ISEARCH IF WI + TO WI  0 SKIP-TO C!  TRUE EXIT THEN
  WAIT? IF #WIN SKIP-TO C@ - WI MAX TO WI FALSE EXIT THEN  #WIN TO WI TRUE ;
: COMMENTING ( -- flag )
  REST S" -->" SEARCH IF DROP WIN - 3 + TO WI  FALSE TO IN-COMMENT  TRUE EXIT THEN 2DROP
  WAIT? IF #WIN 2 - WI MAX TO WI FALSE EXIT THEN  #WIN TO WI TRUE ;
: LT ( -- flag )   \ at a <: a tag, a comment, or only a <; false to wait for more
  REST S" <!--" PREFIX? IF WI 4 + TO WI  TRUE TO IN-COMMENT  TRUE EXIT THEN
  REST TAG? 0= IF REST NIP 2 < WAIT? AND IF FALSE EXIT THEN
    [CHAR] < PAGE-CP  WI 1+ TO WI  TRUE EXIT THEN
  REST [CHAR] > INDEX-OF DUP 0< IF DROP
    WAIT? IF WI 0= #WIN /WIN = AND IF #WIN TO WI TRUE EXIT THEN FALSE EXIT THEN  \ too long: left out
    #WIN TO WI TRUE EXIT THEN
  WIN WI + 1+ OVER 1- 0 MAX DO-TAG  WI + 1+ TO WI  TRUE ;
: AMP ( -- flag )   \ at an &: the character it names; false to wait for more
  REST 1 /STRING 12 MIN [CHAR] ; INDEX-OF
  DUP 0< IF DROP  REST NIP 13 < WAIT? AND IF FALSE EXIT THEN
    [CHAR] & PAGE-CP  WI 1+ TO WI  TRUE EXIT THEN
  WIN WI + 1+ OVER ENTITY IF PAGE-CP  WI + 2 + TO WI ELSE DROP [CHAR] & PAGE-CP  WI 1+ TO WI THEN TRUE ;
: PROCESS ( -- )   \ as much of the window as can be read whole
  BEGIN WI #WIN < WHILE
    SKIP-TO C@ IF SKIPPING 0= IF EXIT THEN ELSE
    IN-COMMENT IF COMMENTING 0= IF EXIT THEN ELSE
    WIN WI + C@ DUP [CHAR] < = IF DROP LT 0= IF EXIT THEN ELSE
    [CHAR] & = IF AMP 0= IF EXIT THEN ELSE
    WIN WI + C@  WI 1+ TO WI  U8-BYTE IF PAGE-CP THEN THEN THEN THEN THEN
  REPEAT ;
: PLAIN? ( -- flag )   \ does the page look like plain text, not HTML?
  WIN #WIN 512 MIN  2DUP S\" \xEF\xBB\xBF" PREFIX? IF 3 /STRING THEN
  TRIM DUP 0= IF 2DROP FALSE EXIT THEN DROP C@ [CHAR] < <> ;
0 VALUE LAST-NOTE
: PAGE-NOTE ( -- )   \ how much has come
  $CLEAR S" Reading the page: " $+ W-POS 1024 / N>$ $+ S"  KB of text, " $+ #LINKS N>$ $+
  S"  links" $+ $@ NOTE-BAR ;
: RENDER ( fileid -- )   \ a page from its open file, as text into the file WFILE
  TO WFID  0 TO #WIN  0 TO WI  FALSE TO WEOF  0 TO LAST-NOTE
  0 TO #WOUT  0 TO W-POS  10 TO W-LAST1  10 TO W-LAST2  FALSE TO W-SPACE
  0 TO PRE  FALSE TO IN-TITLE  0 TO DEPTH  0 SKIP-TO C!  FALSE TO IN-COMMENT  FALSE TO IN-LINK
  0 TO U8-NEED
  WFILL  PLAIN? IF 1 TO PRE THEN
  BEGIN
    PROCESS
    WI 0= #WIN /WIN = AND IF #WIN TO WI THEN      \ no way through a full window: left out
    WSHIFT
    WEOF #WIN 0= AND 0=
  WHILE
    W-POS LAST-NOTE - 16384 > IF PAGE-NOTE W-POS TO LAST-NOTE THEN
    WFILL
  REPEAT
  END-LINK  IN-TITLE IF OUT-TRIM OUT-LEN PAGE-TITLE C! FALSE TO IN-TITLE THEN ;
\ ---------------------------------------------------------------- pictures

CREATE PIC-PATH 120 ALLOT   S" apps/net/picture.tmp" PIC-PATH PLACE
: PIC-TMP ( -- c-addr u )  S" apps/net/picture.tmp" ;
: URL-LEAF ( c-addr u -- c-addr' u' )   \ the last part of a URL's path, without ? or #
  2DUP S" ?" SEARCH IF NIP - ELSE 2DROP THEN
  2DUP S" #" SEARCH IF NIP - ELSE 2DROP THEN
  DUP BEGIN DUP WHILE 2 PICK OVER + 1- C@ [CHAR] / = IF /STRING EXIT THEN 1- REPEAT DROP ;
: ENDS? ( c-addr u c-addr2 u2 -- flag )   \ does the first end with the second, ignoring case?
  {: a u b v :}  v u > IF FALSE EXIT THEN  a u + v - v b v ISAME? ;
: PIC-EXT ( c-addr u -- c-addr2 u2 )   \ its picture ending, or nothing
  2DUP S" .jpg" ENDS? IF 2DROP S" .jpg" EXIT THEN  2DUP S" .jpeg" ENDS? IF 2DROP S" .jpg" EXIT THEN
  2DUP S" .png" ENDS? IF 2DROP S" .png" EXIT THEN  2DUP S" .gif" ENDS? IF 2DROP S" .gif" EXIT THEN
  S" .bmp" ENDS? IF S" .bmp" ELSE 0 0 THEN ;
[DEFINED] HTTP-TYPE [IF]
: TYPE-EXT ( -- c-addr u )   \ the ending for the answer's type
  HTTP-TYPE 2DUP S" image/png" ISAME? IF 2DROP S" .png" EXIT THEN
  2DUP S" image/gif" ISAME? IF 2DROP S" .gif" EXIT THEN
  2DUP S" image/bmp" ISAME? IF 2DROP S" .bmp" EXIT THEN
  S" image/" PREFIX? IF S" .jpg" ELSE 0 0 THEN ;
: PICTURE? ( url u -- flag )   \ is the answer a picture? what it says it is, else its address
  HTTP-TYPE NIP IF 2DROP TYPE-EXT NIP 0<> EXIT THEN  URL-LEAF PIC-EXT NIP 0<> ;
[ELSE]
: TYPE-EXT ( -- c-addr u )  0 0 ;
: PICTURE? ( url u -- flag )  URL-LEAF PIC-EXT NIP 0<> ;
[THEN]
CREATE PIC-NAME 64 ALLOT
: SAFE-NAME ( url u -- )   \ a name for /pictures from its address: letters, digits, - _ and .
  URL-LEAF 40 MIN  0 PIC-NAME C!
  BOUNDS ?DO I C@ DUP [CHAR] 0 [CHAR] 9 1+ WITHIN OVER 32 OR [CHAR] a [CHAR] z 1+ WITHIN OR
    OVER [CHAR] - = OR OVER [CHAR] . = OR 0= IF DROP [CHAR] _ THEN
    PIC-NAME COUNT + C!  PIC-NAME C@ 1+ PIC-NAME C!  LOOP
  PIC-NAME C@ 0= IF S" picture" PIC-NAME PLACE THEN
  PIC-NAME COUNT PIC-EXT NIP 0= IF TYPE-EXT DUP 0= IF 2DROP S" .jpg" THEN PIC-NAME +PLACE THEN ;
CREATE PIC-BUF 1024 ALLOT
: SAVE-STREAM ( in -- ior )   \ what comes from in, into the picture file
  PIC-TMP W/O CREATE-FILE IF 2DROP -1 EXIT THEN
  0 {: in out n :}
  BEGIN
    PIC-BUF 1024 in READ-FILE ?DUP IF NIP out CLOSE-FILE DROP EXIT THEN
    ?DUP WHILE
    DUP n + 32768 / n 32768 / <> IF <$ S" Fetching the picture... " $+ DUP n + 1024 / N>$ $+ S"  KB" $+ $> NOTE-BAR THEN
    DUP n + TO n  PIC-BUF SWAP out WRITE-FILE ?DUP IF out CLOSE-FILE DROP EXIT THEN
  REPEAT  out CLOSE-FILE ;
: PIC-WHY ( ior -- c-addr u )
  CASE
    -331 OF S" Not a picture this can read, or a damaged one." ENDOF
    -332 OF S" A kind of picture this cannot show (progressive?)" ENDOF
    -59 OF S" Too big for the memory left." ENDOF
    >R <$ S" It could not be shown: error " $+ R@ N>$ $+ $> R>
  ENDCASE ;
: KEEP-PICTURE ( -- )   \ into /pictures, by its name
  [DEFINED] MAKE-DIR [IF] S" /pictures" MAKE-DIR DROP [THEN]
  <$ S" /pictures/" $+ PIC-NAME COUNT $+ $> 2DUP FILE-STATUS NIP 0= IF
    2DROP S" There is one of that name in /pictures already -- any key" NOTE-BAR GETKEY DROP EXIT THEN
  2DUP PIC-PATH COUNT 2SWAP RENAME-FILE IF 2DROP S" It could not be kept -- any key" NOTE-BAR GETKEY DROP EXIT THEN
  PIC-PATH PLACE  <$ S" Kept as /pictures/" $+ PIC-NAME COUNT $+ S"  -- any key" $+ $> NOTE-BAR GETKEY DROP ;
: PIC-VIEW ( -- )   \ the picture, until a key; S keeps it
  BEGIN
    BLACK FILL-SCREEN BLACK TEXT-BG ! BLACK COLOR
    PIC-PATH COUNT 0 0 320 320 IMAGE-DRAW ?DUP IF ORANGE COLOR 0 12 ROT PIC-WHY 53 AT-FIELD THEN
    PIC-PATH COUNT PIC-TMP COMPARE 0= IF S" S keeps it in /pictures, any other key: back" ELSE S" Any key: back" THEN KEY-BAR
    GETKEY >UPPER [CHAR] S =  PIC-PATH COUNT PIC-TMP COMPARE 0= AND
  WHILE KEEP-PICTURE REPEAT ;
: SHOW-STREAM ( in url u -- )   \ a picture coming from in: fetched, then shown
  SAFE-NAME  S" Fetching the picture..." NOTE-BAR
  DUP SAVE-STREAM SWAP CLOSE-FILE DROP
  ?DUP IF WEB-ERROR$ NOTE-BAR GETKEY DROP EXIT THEN
  PIC-TMP PIC-PATH PLACE  PIC-VIEW ;
: OPEN-PICTURE ( url u -- )
  S" Fetching the picture..." NOTE-BAR
  2DUP WEB-OPEN ?DUP IF NIP NIP NIP WEB-ERROR$ NOTE-BAR GETKEY DROP EXIT THEN
  -ROT SHOW-STREAM ;

: GO ( -- flag )   \ fetch NEXT-URL (sending POST-BODY if there is one), and make it the page
  NEXT-URL LS@ HTTP? 0= IF S" Only http and https addresses -- any key" NOTE-BAR GETKEY DROP FALSE EXIT THEN
  S" Fetching the page..." NOTE-BAR
  POST-BODY @ IF POST-BODY LS@ NEXT-URL LS@ WEB-POST ELSE NEXT-URL LS@ WEB-OPEN THEN
  ?DUP IF NIP WEB-ERROR$ NOTE-BAR GETKEY DROP FALSE EXIT THEN {: in :}
  NEXT-URL LS@ PICTURE? IF in NEXT-URL LS@ SHOW-STREAM FALSE EXIT THEN   \ a picture, not a page
  PAGE-NEW W/O CREATE-FILE IF DROP in CLOSE-FILE DROP
    S" Could not write to the SD card -- any key" NOTE-BAR GETKEY DROP FALSE EXIT THEN TO WFILE
  NEXT-URL LS@ 2DUP PAGE-URL /ADDR LS!  BASE-URL /ADDR LS!
  0 TO #LINKS  0 TO #LTEXT  0 TO #FORMS  -1 TO CUR-FORM  0 TO #HID  0 PAGE-TITLE C!
  in RENDER  in CLOSE-FILE DROP  W-FLUSH  WFILE CLOSE-FILE DROP
  PAGE-TXT DELETE-FILE DROP  PAGE-NEW PAGE-TXT RENAME-FILE DROP
  0 POST-BODY !  TRUE ;

\ ---------------------------------------------------------------- on a page

-1 VALUE SEL   0 VALUE TYPED   0 VALUE ACTION   0 VALUE FIRST?
: SHOW-SEL ( n -- )   \ choose link n: mark it, and bring it into view
  DUP TO SEL  DUP CELLS L-OFF + @ TO VHIT  CELLS L-LEN + @ 1 MAX TO #VHIT
  VHIT VLINE-OF DUP VTOP < OVER VTOP VROWS + < 0= OR IF 3 - VGO ELSE DROP THEN ;
: SEEN? ( n -- flag )  CELLS L-OFF + @ VLINE-OF VTOP DUP VROWS + WITHIN ;
: SCREEN-END ( -- offset )  VTOP VROWS + DUP #VL < IF VSTART ELSE DROP VSIZE THEN ;
: NEXT-LINK ( -- )   \ Tab: the next link
  #LINKS 0= IF EXIT THEN
  SEL 0< IF TRUE ELSE SEL SEEN? 0= THEN IF
    VTOP VSTART  #LINKS 0 DO I CELLS L-OFF + @ OVER < 0= IF DROP I SHOW-SEL UNLOOP EXIT THEN LOOP DROP
    EXIT THEN
  SEL 1+ #LINKS < IF SEL 1+ SHOW-SEL THEN ;
: LAST-LINK ( -- )   \ `: the link before
  #LINKS 0= IF EXIT THEN
  SEL 0< IF TRUE ELSE SEL SEEN? 0= THEN IF
    SCREEN-END -1  #LINKS 0 DO I CELLS L-OFF + @ 2 PICK < IF DROP I THEN LOOP NIP
    DUP 0< IF DROP ELSE SHOW-SEL THEN EXIT THEN
  SEL IF SEL 1- SHOW-SEL THEN ;
: FIELD-NAME ( n -- c-addr u )  CELLS L-URL + @ LTEXT@ ;
: FIELD-VALUE ( n -- c-addr u )  CELLS L-VAL + @ LTEXT@ ;
: FORM-ENC+ ( c-addr u -- )   \ text as forms send it: spaces as +
  BOUNDS ?DO I C@ BL = IF [CHAR] + URL-C ELSE I 1 URL-ENC+ THEN LOOP ;
: PAIR+ ( name-addr u value-addr u -- )   \ name=value, with & between pairs
  2SWAP DUP 0= IF 2DROP 2DROP EXIT THEN
  FIRST? IF FALSE TO FIRST? ELSE [CHAR] & URL-C THEN  FORM-ENC+ [CHAR] = URL-C FORM-ENC+ ;
: SUBMIT ( n -- )   \ send the form that link n is in
  DUP L-FORM + C@ {: n f :}
  f #FORMS < 0= IF S" That is not in a form I can send -- any key" NOTE-BAR GETKEY DROP EXIT THEN
  TRUE TO FIRST?  <URL
  F-POST f + C@ 0= IF f CELLS F-ACTION + @ LTEXT@ 2DUP QUERY-AT NIP URL+ [CHAR] ? URL-C THEN
  #HID 0 ?DO H-FORM I + C@ f = IF H-NAME I CELLS + @ LTEXT@ H-VAL I CELLS + @ LTEXT@ PAIR+ THEN LOOP
  #LINKS 0 ?DO L-FORM I + C@ f = L-KIND I + C@ 1 = AND IF I FIELD-NAME I FIELD-VALUE PAIR+ THEN LOOP
  n L-KIND + C@ 2 = IF n FIELD-NAME n FIELD-VALUE PAIR+ THEN
  F-POST f + C@ IF URL> POST-BODY /ADDR LS!  f CELLS F-ACTION + @ LTEXT@ NEXT-URL /ADDR LS!
  ELSE URL> NEXT-URL /ADDR LS!  0 POST-BODY ! THEN  1 TO ACTION ;
: FIELD-PROMPT ( n -- c-addr u )
  $CLEAR S" Type in " $+ FIELD-NAME DUP 0= IF 2DROP S" the field" THEN 24 MIN $+ S" , then Enter:" $+ $@ ;
: FOLLOW ( n -- flag )   \ act on link n; true to leave the page for another
  DUP 0< OVER #LINKS < 0= OR IF DROP FALSE EXIT THEN
  DUP L-KIND + C@ CASE
    0 OF CELLS L-URL + @ LTEXT@ 2DUP HTTP? IF NEXT-URL /ADDR LS!  0 POST-BODY !  1 TO ACTION TRUE
      ELSE 2DROP S" Only http and https links can be followed -- any key" NOTE-BAR GETKEY DROP FALSE THEN
    ENDOF
    1 OF >R R@ FIELD-PROMPT 200 ASK-LONG
      IF LTEXT+ R@ CELLS L-VAL + !  R> SUBMIT TRUE ELSE 2DROP R> DROP FALSE THEN ENDOF
    2 OF SUBMIT TRUE ENDOF
    3 OF CELLS L-URL + @ LTEXT@ 2DUP HTTP? IF OPEN-PICTURE ELSE 2DROP THEN FALSE ENDOF
    >R DROP FALSE R>
  ENDCASE ;
: ASK-ADDRESS ( -- flag )   \ an address to go to; true if one was typed
  S" Address (example.com or https://...):" 400 ASK-LONG 0= IF 2DROP FALSE EXIT THEN
  TRIM DUP 0= IF 2DROP FALSE EXIT THEN
  <URL 2DUP SCHEME? 0= IF S" https://" URL+ THEN URL-SAFE+
  URL> NEXT-URL /ADDR LS!  0 POST-BODY !  1 TO ACTION  TRUE ;
: ASK-SEARCH ( -- flag )
  S" Search the web for:" 200 ASK-LONG 0= IF 2DROP FALSE EXIT THEN
  TRIM DUP 0= IF 2DROP FALSE EXIT THEN
  <URL SEARCH$ LS@ URL+ FORM-ENC+  URL> NEXT-URL /ADDR LS!  0 POST-BODY !  1 TO ACTION  TRUE ;

\ ---------------------------------------------------------------- bookmarks

24 CONSTANT #MARKS-MAX
CREATE MARK-NAMES #MARKS-MAX 48 * ALLOT   CREATE MARK-URLS #MARKS-MAX 256 * ALLOT   0 VALUE #MARKS
CREATE MNAME 48 ALLOT   CREATE MLINE 320 ALLOT
: MARK-NAME ( i -- c-addr u )  48 * MARK-NAMES + COUNT ;
: MARK-URL ( i -- c-addr u )  256 * MARK-URLS + COUNT ;
: MARK+ ( name-addr u url-addr u -- )
  #MARKS #MARKS-MAX < 0= IF 2DROP 2DROP EXIT THEN
  #MARKS 256 * MARK-URLS + 256 PLACE-MAX  #MARKS 48 * MARK-NAMES + 48 PLACE-MAX  #MARKS 1+ TO #MARKS ;
: MARK- ( i -- )
  DUP 1+ #MARKS < IF
    DUP 1+ 48 * MARK-NAMES + OVER 48 * MARK-NAMES + #MARKS 2 PICK - 1- 48 * MOVE
    DUP 1+ 256 * MARK-URLS + OVER 256 * MARK-URLS + #MARKS 2 PICK - 1- 256 * MOVE
  THEN DROP  #MARKS 1- 0 MAX TO #MARKS ;
: SAVE-MARKS ( -- )
  MARKS-FILE W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  S" \ Bookmarks: a name, a bar (|), and the address" f WRITE-LINE DROP
  #MARKS 0 ?DO I MARK-NAME f WRITE-FILE DROP  S" |" f WRITE-FILE DROP  I MARK-URL f WRITE-LINE DROP LOOP
  f CLOSE-FILE DROP ;
: DEFAULT-MARKS ( -- )
  S" Marginalia Search" S" https://marginalia-search.com/" MARK+
  S" NPR, text only" S" https://text.npr.org/" MARK+
  S" CNN Lite" S" https://lite.cnn.com/" MARK+
  S" Hacker News" S" https://news.ycombinator.com/" MARK+
  S" Wikipedia" S" https://en.m.wikipedia.org/" MARK+
  S" AMSAT" S" https://www.amsat.org/" MARK+
  S" ARRL" S" https://www.arrl.org/" MARK+
  S" Project Gutenberg" S" https://www.gutenberg.org/" MARK+ ;
: MARK-LINE ( c-addr u -- )   \ a line of the file: name|address
  TRIM DUP 0= IF 2DROP EXIT THEN  OVER C@ [CHAR] \ = IF 2DROP EXIT THEN
  2DUP [CHAR] | INDEX-OF DUP 0> IF >R OVER R@ TRIM 2SWAP R> 1+ /STRING TRIM MARK+ ELSE DROP 2DROP THEN ;
: LOAD-MARKS ( -- )
  0 TO #MARKS
  MARKS-FILE R/O OPEN-FILE IF DROP DEFAULT-MARKS SAVE-MARKS EXIT THEN {: f :}
  BEGIN MLINE 320 f READ-LINE 0= AND WHILE MLINE SWAP MARK-LINE REPEAT DROP
  f CLOSE-FILE DROP ;
: ADD-MARK ( -- )   \ the page shown
  PAGE-TITLE C@ IF PAGE-TITLE COUNT ELSE PAGE-URL LS@ THEN PAGE-URL LS@ MARK+ SAVE-MARKS
  S" Bookmarked -- any key" NOTE-BAR GETKEY DROP ;

\ ---------------------------------------------------------------- the browser

: PAGE-KEY ( key -- flag )   \ the browser's keys on a page; true to leave it
  DUP [CHAR] 0 [CHAR] 9 1+ WITHIN IF [CHAR] 0 - TYPED 10 * + 9999 MIN TO TYPED FALSE EXIT THEN
  DUP K-ENTER = IF DROP TYPED IF TYPED 1- 0 TO TYPED ELSE SEL THEN FOLLOW EXIT THEN
  0 TO TYPED
  DUP K-TAB = IF DROP NEXT-LINK FALSE EXIT THEN
  DUP [CHAR] ` = OVER 16 = OR IF DROP LAST-LINK FALSE EXIT THEN
  DUP K-BS = OVER 127 = OR IF DROP 2 TO ACTION TRUE EXIT THEN
  >UPPER CASE
    [CHAR] G OF ASK-ADDRESS ENDOF
    [CHAR] W OF ASK-SEARCH ENDOF
    [CHAR] A OF ADD-MARK FALSE ENDOF
    [CHAR] I OF PAGE-URL LS@ 53 MIN NOTE-BAR GETKEY DROP FALSE ENDOF
    [CHAR] R OF PAGE-URL LS@ NEXT-URL /ADDR LS!  0 POST-BODY !  4 TO ACTION TRUE ENDOF
    [CHAR] H OF 3 TO ACTION TRUE ENDOF
    FALSE SWAP
  ENDCASE ;
: PAGE-BAR ( -- )
  TYPED IF $CLEAR S" Link " $+ TYPED N>$ $+ S" _    Enter follows it" $+ $@ NOTE-BAR EXIT THEN
  S" Tab link  Enter go  Bksp back  G address  W search" KEY-BAR ;
: VIEW-PAGE ( -- )   \ the page, until a key leaves it: ACTION says why
  0 TO ACTION  -1 TO SEL  0 TO TYPED
  ['] PAGE-KEY TO VIEW-KEYS  ['] PAGE-BAR TO VIEW-BAR
  PAGE-TXT  PAGE-TITLE C@ IF PAGE-TITLE COUNT ELSE PAGE-URL LS@ THEN  VIEW-FILE
  0 TO VIEW-KEYS  0 TO VIEW-BAR ;
16 CONSTANT #BACK-MAX   CREATE BACKS #BACK-MAX /ADDR CELL+ * ALLOT   0 VALUE #BACK
: BACK-PUSH ( c-addr u -- )   \ the page left, to come back to
  #BACK #BACK-MAX = IF BACKS DUP /ADDR CELL+ + SWAP #BACK-MAX 1- /ADDR CELL+ * MOVE  #BACK 1- TO #BACK THEN
  BACKS #BACK /ADDR CELL+ * + /ADDR LS!  #BACK 1+ TO #BACK ;
: BACK-POP ( -- c-addr u true | false )
  #BACK 0= IF FALSE EXIT THEN  #BACK 1- DUP TO #BACK /ADDR CELL+ * BACKS + LS@ TRUE ;
: BROWSE ( -- )   \ go to NEXT-URL, and on from there until H or Esc
  0 TO #BACK  GO 0= IF EXIT THEN
  BEGIN
    VIEW-PAGE
    ACTION CASE
      1 OF PAGE-URL LS@ PREV-URL /ADDR LS!  GO IF PREV-URL LS@ BACK-PUSH THEN ENDOF
      2 OF BACK-POP IF NEXT-URL /ADDR LS!  0 POST-BODY !  GO DROP ELSE EXIT THEN ENDOF
      4 OF GO DROP ENDOF
      DROP EXIT
    ENDCASE
  AGAIN ;
: HOME-ROW ( i row -- )
  {: m row :}
  m 0= IF 0 row S" Go to an address" 53 AT-FIELD EXIT THEN
  m 1 = IF 0 row S" Search the web" 53 AT-FIELD EXIT THEN
  $CLEAR S"   " $+ m 2 - MARK-NAME 22 MIN $+ 26 $PAD m 2 - MARK-URL 27 MIN $+ 0 row 53 $AT-FIELD ;
: OPEN-HOME ( i -- )
  DUP 0= IF DROP ASK-ADDRESS IF BROWSE THEN EXIT THEN
  DUP 1 = IF DROP ASK-SEARCH IF BROWSE THEN EXIT THEN
  2 - MARK-URL NEXT-URL /ADDR LS!  0 POST-BODY !  BROWSE ;
: ADD-MARK-ASK ( -- )
  S" The bookmark's name:" ASK-LINE 0= IF 2DROP EXIT THEN TRIM DUP 0= IF 2DROP EXIT THEN
  MNAME 48 PLACE-MAX
  S" Its address:" 255 ASK-LONG 0= IF 2DROP EXIT THEN TRIM DUP 0= IF 2DROP EXIT THEN
  <URL 2DUP SCHEME? 0= IF S" https://" URL+ THEN URL-SAFE+
  MNAME COUNT URL> MARK+ SAVE-MARKS ;
: DROP-MARK ( i -- )   \ i is the place in the list, where bookmarks start at 2
  2 - DUP 0< IF DROP EXIT THEN
  $CLEAR S" Drop " $+ DUP MARK-NAME 30 MIN $+ S" ? Y/N" $+ $@ NOTE-BAR
  GETKEY >UPPER [CHAR] Y = IF MARK- SAVE-MARKS ELSE DROP THEN ;
: BROWSER ( -- )
  APP-SCREEN  S" https://marginalia-search.com/search?query=" SEARCH$ /ADDR LS!
  S" apps/net/browser.cfg" ?INCLUDE DROP  LOAD-MARKS
  0 TO LIST-TOP  0
  BEGIN
    BLACK FILL-SCREEN BLACK TEXT-BG !  S" Web browser" TITLE-BAR
    S" Enter opens it  A adds a bookmark  D drops one  Esc" KEY-BAR
    1 TO LIST-H  2 TO LIST-ROW  21 TO LIST-ROWS
    #MARKS 2 + SWAP ['] HOME-ROW LIST-PICK
    CASE
      K-ENTER OF DUP OPEN-HOME ENDOF
      [CHAR] g OF 0 OPEN-HOME ENDOF   [CHAR] G OF 0 OPEN-HOME ENDOF
      [CHAR] w OF 1 OPEN-HOME ENDOF   [CHAR] W OF 1 OPEN-HOME ENDOF
      [CHAR] a OF ADD-MARK-ASK ENDOF   [CHAR] A OF ADD-MARK-ASK ENDOF
      [CHAR] d OF DUP DROP-MARK ENDOF   [CHAR] D OF DUP DROP-MARK ENDOF
      K-ESC OF DROP END-APP-SCREEN EXIT ENDOF
    ENDCASE
    #MARKS 1+ MIN 0 MAX
  AGAIN ;
