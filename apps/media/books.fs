\ books.fs -- Books: EPUB books and plain text to read a page at a time,
\ with a list of the chapters, words to find, and the place kept.
\ The Media tile of the menu, or  INCLUDE apps/media/books.fs  then  BOOKS
\ It starts in the card's books folder (or the top of the card). The first
\ time an EPUB book is opened, its chapters are made into one text file, in
\ a folder .text beside it, which takes a few seconds; after that it opens
\ at once, at the place it was left.
\ Keys while reading: Space, PgDn or Right the next page; PgUp or Left the
\ one before; Up and Down a line; Home and End; S the chapters, to choose
\ one; [ and ] the chapter before and after; F finds words and N finds
\ them again; Esc goes back to the list.
\ EPUB 2 and 3 books without DRM: the text, its headings, lists and the
\ descriptions of pictures (not the pictures themselves).

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/browse.fs
REQUIRE apps/lib/view.fs
REQUIRE apps/lib/zip.fs
REQUIRE apps/lib/html.fs
DECIMAL

[UNDEFINED] INFLATE [IF] .( Books needs CalcForth 1.2.5 or later ) CR ABORT [THEN]

CREATE BOOK 256 ALLOT   CREATE TEXT-NAME 256 ALLOT   CREATE PLACE-NAME 256 ALLOT
CREATE TEMP-NAME 256 ALLOT   CREATE PART-NAME 256 ALLOT   CREATE CACHE 256 ALLOT
CREATE BOOK-TITLE 80 ALLOT   CREATE BOOK-AUTHOR 80 ALLOT   CREATE OPF-NAME 256 ALLOT
CREATE WHY 60 ALLOT   0 WHY C!

\ ---------------------------------------------------------------- names
: +NAME ( c-addr u dest -- )  >R 255 R@ C@ - MIN 0 MAX R> +PLACE ;
: FOLDER-OF ( c-addr u -- c-addr u' )   \ up to and with the last /, or nothing
  2DUP [CHAR] / LAST-OF 1+ NIP ;
: NAMES ( -- )   \ the book's text, place and work files, in .text beside it
  BOOK COUNT FOLDER-OF CACHE PLACE  S" .text" CACHE +NAME
  CACHE COUNT TEXT-NAME PLACE  S" /" TEXT-NAME +NAME  BOOK COUNT BASE-NAME TEXT-NAME +NAME
  TEXT-NAME COUNT PLACE-NAME PLACE
  S" .txt" TEXT-NAME +NAME  S" .pos" PLACE-NAME +NAME
  CACHE COUNT TEMP-NAME PLACE  S" /chapter.tmp" TEMP-NAME +NAME
  CACHE COUNT PART-NAME PLACE  S" /chapter.txt" PART-NAME +NAME ;
: MAKE-CACHE ( -- )   \ the .text folder, if it is not there
  CACHE COUNT DIR-OPEN 0= IF DIR-CLOSE DROP EXIT THEN DROP
  <$ S\" MKDIR \"" $+ CACHE COUNT $+ [CHAR] " $C+ $> ['] EVALUATE CATCH IF 2DROP THEN ;
: KIND ( -- n )   \ 1 an EPUB book, 2 plain text
  BOOK COUNT EXTENSION S" EPUB" S=I IF 1 ELSE 2 THEN ;

\ ---------------------------------------------------------------- the place kept
: PLACE@ ( -- offset size )   \ where the reader was, and the book's size then
  PLACE-NAME COUNT R/O OPEN-FILE IF DROP 0 -1 EXIT THEN {: f :}
  PAD 60 f READ-LINE 2DROP  f CLOSE-FILE DROP  PAD SWAP
  NEXT-TOKEN 0. 2SWAP >NUMBER 2DROP D>S >R  NEXT-TOKEN 0. 2SWAP >NUMBER 2DROP D>S >R 2DROP  R> R> SWAP ;
: BOOK-SIZE ( -- n )  BOOK COUNT R/O OPEN-FILE IF DROP -1 EXIT THEN DUP FILE-SIZE DROP D>S SWAP CLOSE-FILE DROP ;
: PLACE! ( offset -- )
  PLACE-NAME COUNT W/O CREATE-FILE IF 2DROP EXIT THEN {: offset f :}
  <$ offset N>$ $+ BL $C+ BOOK-SIZE N>$ $+ $> f WRITE-LINE DROP  f CLOSE-FILE DROP ;

\ ---------------------------------------------------------------- the EPUB's parts
0 VALUE TEXT-FID   0 VALUE WORK   0 VALUE WORK-LEN
: SAY ( c-addr u -- )  WHY 60 PLACE-MAX ;
: PROGRESS ( c-addr u -- )   \ what is being done, while the book is made
  BLACK FILL-SCREEN S" Books" TITLE-BAR  BLACK TEXT-BG ! WHITE COLOR
  0 3 BOOK COUNT BASE-NAME 53 AT-FIELD  YELLOW COLOR 0 5 2SWAP 53 AT-FIELD ;
: STEP ( c-addr u -- )  BLACK TEXT-BG ! YELLOW COLOR 0 5 2SWAP 53 AT-FIELD ;   \ the same, on the screen as it is
: READ-PART ( c-addr u -- flag )   \ a file of the book into memory at WORK (freed by the caller)
  ZIP-FIND 0= IF FALSE EXIT THEN
  ZIP-SIZE 1+ ALLOCATE IF DROP S" Not enough memory for the book's list of parts" SAY FALSE EXIT THEN
  TO WORK  WORK ZIP-SIZE ZIP-READ IF DROP WORK FREE DROP 0 TO WORK FALSE EXIT THEN TO WORK-LEN  TRUE ;
: FREE-WORK ( -- )  WORK IF WORK FREE DROP 0 TO WORK THEN ;
: OPF-PATH ( -- flag )   \ META-INF/container.xml says where the package (.opf) is
  S" META-INF/container.xml" READ-PART 0= IF FALSE EXIT THEN
  WORK WORK-LEN S" rootfile" ELEMENT IF 2DROP EL-ATTRS #EL-ATTRS S" full-path" ATTR IF
      XML-UNESCAPE OPF-NAME 256 PLACE-MAX FREE-WORK TRUE EXIT THEN THEN
  FREE-WORK FALSE ;
\ A path in the book from an address relative to one of its files:
\ a/b/../c is a/c, %20 is a space, and a #part is left off
CREATE PATH$ 256 ALLOT   0 VALUE DD-AT   0 VALUE DD-FROM
: DOT-DOTS ( -- )   \ take out each folder/../ in PATH$
  BEGIN PATH$ COUNT S" /../" SEARCH WHILE
    DROP PATH$ 1+ - TO DD-AT                        \ where /../ starts
    PATH$ 1+ DD-AT [CHAR] / LAST-OF 1+ TO DD-FROM    \ the folder before it
    PATH$ 1+ DD-AT + 4 +  PATH$ 1+ DD-FROM +  PATH$ C@ DD-AT - 4 -  MOVE
    PATH$ C@ DD-AT 4 + DD-FROM - - PATH$ C!
  REPEAT 2DROP ;
: HEX# ( c-addr u -- n true | false )   \ hexadecimal digits
  BASE @ >R HEX 0. 2SWAP >NUMBER R> BASE ! NIP IF 2DROP FALSE ELSE D>S TRUE THEN ;
: UNPERCENT ( -- )   \ %xx as the character it stands for, in PATH$
  PATH$ COUNT {: a u | i o :}
  0 TO i  0 TO o
  BEGIN i u < WHILE
    a i + C@ [CHAR] % = i 2 + u < AND IF
      a i + 1+ 2 HEX# IF a o + C! i 3 + TO i ELSE [CHAR] % a o + C! i 1+ TO i THEN
    ELSE a i + C@ a o + C! i 1+ TO i THEN
    o 1+ TO o
  REPEAT  o PATH$ C! ;
: RELATIVE ( href-addr u base-addr u -- c-addr u )   \ an address from the file named base
  FOLDER-OF PATH$ PLACE
  2DUP [CHAR] # INDEX-OF DUP 0< 0= IF NIP ELSE DROP THEN  PATH$ +NAME
  DOT-DOTS UNPERCENT PATH$ COUNT ;
: IN-BOOK ( href-addr u -- c-addr u )  OPF-NAME COUNT RELATIVE ;   \ from the package
CREATE TOC-NAME 256 ALLOT

\ The spine: the parts in reading order, as paths; each with a heading from the table of contents
\ All in one piece of the heap while the text is made (11 KB), then freed
8000 CONSTANT /POOL   300 CONSTANT #SPINE-MAX   200 CONSTANT #MAN-MAX
0 VALUE POOL   0 VALUE #POOL   0 VALUE SPINE   0 VALUE #SPINE   0 VALUE LABELS
0 VALUE MAN-IDS   0 VALUE MAN-HREFS   0 VALUE #MAN
: BOOK-MEMORY ( -- flag )   \ the pool, the parts and their headings, and the manifest
  /POOL #SPINE-MAX 2* #MAN-MAX 2* + CELLS + ALLOCATE IF DROP FALSE EXIT THEN
  DUP TO POOL  /POOL + DUP TO SPINE  #SPINE-MAX CELLS + DUP TO LABELS
  #SPINE-MAX CELLS + DUP TO MAN-IDS  #MAN-MAX CELLS + TO MAN-HREFS  TRUE ;
: FREE-BOOK-MEMORY ( -- )  POOL ?DUP IF FREE DROP 0 TO POOL THEN ;
: POOL+ ( c-addr u -- offset | -1 )   \ a string kept (a byte of length, then it)
  255 MIN #POOL OVER + 1+ /POOL > IF 2DROP -1 EXIT THEN
  #POOL >R  DUP POOL #POOL + C!  POOL #POOL + 1+ SWAP DUP >R MOVE  #POOL R> + 1+ TO #POOL  R> ;
: POOL@ ( offset -- c-addr u )  DUP 0< IF DROP 0 0 ELSE POOL + COUNT THEN ;
: NEXT-TAG ( c-addr u name-addr n -- rest-addr rest-u attrs-addr attrs-u true | false )
  \ the next <name ...> in the text: what is in it, and the text after it
  {: a u nm n :}
  a u BEGIN
    2DUP [CHAR] < INDEX-OF DUP 0< IF DROP 2DROP FALSE EXIT THEN 1+ /STRING
    2DUP nm n PREFIX? IF
      OVER n + C@ DUP BL 1+ U< OVER [CHAR] / = OR SWAP [CHAR] > = OR IF
        n /STRING 2DUP [CHAR] > INDEX-OF DUP 0< IF DROP 2DROP FALSE EXIT THEN
        >R OVER R@  2SWAP R> 1+ /STRING 2SWAP TRUE EXIT THEN
    THEN
  AGAIN ;
0 VALUE TOC-HREF   0 VALUE NAV-HREF                   \ in POOL: the NCX, or EPUB 3's nav page
: MANIFEST ( -- )   \ each item's id and address
  0 TO #MAN  -1 TO TOC-HREF  -1 TO NAV-HREF
  WORK WORK-LEN BEGIN S" item" NEXT-TAG WHILE      ( rest u attrs u )
    #MAN #MAN-MAX < IF
      2DUP S" id" ATTR IF POOL+ ELSE -1 THEN MAN-IDS #MAN CELLS + !
      2DUP S" href" ATTR IF XML-UNESCAPE POOL+ ELSE -1 THEN DUP MAN-HREFS #MAN CELLS + !
      >R 2DUP S" properties" ATTR IF S" nav" SEARCH NIP NIP IF R@ TO NAV-HREF THEN THEN
      2DUP S" media-type" ATTR IF S" application/x-dtbncx+xml" COMPARE 0= IF R@ TO TOC-HREF THEN THEN
      R> DROP  #MAN 1+ TO #MAN
    THEN 2DROP
  REPEAT ;
: HREF-OF ( id-addr u -- offset | -1 )
  #MAN 0 ?DO 2DUP MAN-IDS I CELLS + @ POOL@ COMPARE 0= IF 2DROP MAN-HREFS I CELLS + @ UNLOOP EXIT THEN LOOP
  2DROP -1 ;
: SPINE+ ( c-addr u -- )   \ a part, by its path
  #SPINE #SPINE-MAX < 0= IF 2DROP EXIT THEN
  POOL+ DUP 0< IF DROP EXIT THEN  SPINE #SPINE CELLS + !  -1 LABELS #SPINE CELLS + !  #SPINE 1+ TO #SPINE ;
: SPINE-LIST ( -- )
  0 TO #SPINE
  WORK WORK-LEN BEGIN S" itemref" NEXT-TAG WHILE
    S" idref" ATTR IF HREF-OF DUP 0< 0= IF POOL@ IN-BOOK SPINE+ ELSE DROP THEN THEN
  REPEAT ;
: META ( name-addr u dest -- )   \ dc:title or dc:creator, as text
  >R 0 R@ C!  WORK WORK-LEN 2SWAP ELEMENT IF R@ 1+ 79 <OUT XML>OUT OUT-TRIM OUT-LEN R@ C! THEN R> DROP ;
: PACKAGE ( -- flag )   \ the package: title, author, the parts and the table of contents
  OPF-NAME COUNT READ-PART 0= IF FALSE EXIT THEN
  S" dc:title" BOOK-TITLE META  S" dc:creator" BOOK-AUTHOR META
  0 TO #POOL  MANIFEST SPINE-LIST
  FREE-WORK  #SPINE 0> ;

\ The table of contents: a heading for each part that starts a chapter
: LABEL! ( label-addr u href-addr u -- )   \ a heading for the part at that address
  TOC-NAME COUNT RELATIVE {: la lu pa pu :}
  #SPINE 0 ?DO
    LABELS I CELLS + @ 0< IF SPINE I CELLS + @ POOL@ pa pu COMPARE 0= IF
      la lu POOL+ LABELS I CELLS + !  UNLOOP EXIT THEN THEN
  LOOP ;
CREATE LABEL$ 120 ALLOT
: NCX ( -- )   \ EPUB 2: navPoints, each a navLabel's text and a content's src
  WORK WORK-LEN BEGIN S" navPoint" NEXT-TAG WHILE
    2DROP  2DUP S" text" ELEMENT IF LABEL$ 1+ 118 <OUT XML>OUT OUT-TRIM OUT-LEN LABEL$ C! ELSE 0 LABEL$ C! THEN
    2DUP S" content" NEXT-TAG IF S" src" ATTR IF XML-UNESCAPE LABEL$ COUNT 2SWAP LABEL! THEN 2DROP THEN
  REPEAT ;
: NAV ( -- )   \ EPUB 3: the links of the nav page
  WORK WORK-LEN BEGIN S" a" NEXT-TAG WHILE                ( rest u attrs u )
    S" href" ATTR IF XML-UNESCAPE 2>R
      2DUP S" </a>" SEARCH IF DROP >R OVER R> OVER - ELSE 2DROP OVER 0 THEN   \ its text, up to </a>
      LABEL$ 1+ 118 <OUT HTML>OUT OUT-TRIM OUT-LEN LABEL$ C!
      LABEL$ COUNT 2R> LABEL! THEN
  REPEAT ;
: CONTENTS ( -- )   \ from the NCX, or else the nav page
  TOC-HREF 0< 0= IF TOC-HREF POOL@ IN-BOOK 2DUP TOC-NAME PLACE READ-PART IF NCX FREE-WORK EXIT THEN THEN
  NAV-HREF 0< 0= IF NAV-HREF POOL@ IN-BOOK 2DUP TOC-NAME PLACE READ-PART IF NAV FREE-WORK THEN THEN ;

\ ---------------------------------------------------------------- making the text
: TEXT-LINE ( c-addr u -- )  TEXT-FID WRITE-LINE DROP ;
: HEADED? ( fid -- flag )   \ does the text start with a heading (character 1)?
  {: f :}
  BEGIN PAD 80 f READ-LINE IF 2DROP FALSE EXIT THEN WHILE
    ?DUP IF PAD C@ 1 = EXIT THEN
  REPEAT DROP FALSE ;
CREATE COPY-BUF 512 ALLOT
: APPEND ( fid -- )   \ the rest of a file, onto the book's text
  {: f :}
  BEGIN COPY-BUF 512 f READ-FILE IF DROP 0 THEN ?DUP WHILE COPY-BUF SWAP TEXT-FID WRITE-FILE DROP REPEAT ;
: PART>TEXT ( i -- flag )   \ a part of the book, added to the text, with its heading
  DUP CELLS SPINE + @ POOL@ ZIP-FIND 0= IF DROP TRUE EXIT THEN
  TEMP-NAME COUNT ZIP-EXTRACT IF DROP FALSE EXIT THEN
  TEMP-NAME COUNT R/O BIN OPEN-FILE IF 2DROP FALSE EXIT THEN
  PART-NAME COUNT W/O CREATE-FILE IF DROP CLOSE-FILE 2DROP FALSE EXIT THEN
  {: i in out :}
  in out HTML>TEXT  in CLOSE-FILE DROP  out CLOSE-FILE DROP
  PART-NAME COUNT R/O OPEN-FILE IF DROP FALSE EXIT THEN TO in
  in HEADED? 0= IF   \ no heading of its own: the table of contents' one
    LABELS i CELLS + @ DUP 0< 0= IF <$ 1 $C+ POOL@ $+ $> TEXT-LINE S" " TEXT-LINE ELSE DROP THEN
  THEN
  0. in REPOSITION-FILE DROP  in APPEND  in CLOSE-FILE DROP  TRUE ;
: MAKE-BOOK ( -- flag )
  BOOK COUNT ZIP-OPEN IF S" Not an EPUB book (not a ZIP file)" SAY FALSE EXIT THEN
  OPF-PATH 0= IF ZIP-CLOSE S" Not an EPUB book: no container.xml" SAY FALSE EXIT THEN
  PACKAGE 0= IF ZIP-CLOSE WHY C@ 0= IF S" The book's list of parts could not be read" SAY THEN FALSE EXIT THEN
  CONTENTS  TRUE TO HTML-HEADS
  MAKE-CACHE
  TEXT-NAME COUNT W/O CREATE-FILE IF DROP ZIP-CLOSE S" Could not write on the card" SAY FALSE EXIT THEN
  TO TEXT-FID
  BOOK-TITLE C@ IF <$ 1 $C+ BOOK-TITLE COUNT $+ $> TEXT-LINE THEN
  BOOK-AUTHOR C@ IF BOOK-AUTHOR COUNT TEXT-LINE THEN  S" " TEXT-LINE
  #SPINE 0 ?DO
    <$ S" Making the book's text: part " $+ I 1+ N>$ $+ S"  of " $+ #SPINE N>$ $+ $> STEP
    I PART>TEXT 0= IF S" A part of the book could not be read" SAY THEN
  LOOP
  TEXT-FID CLOSE-FILE DROP  ZIP-CLOSE  TEMP-NAME COUNT DELETE-FILE DROP  PART-NAME COUNT DELETE-FILE DROP
  TRUE ;

: MAKE-TEXT ( -- flag )   \ the book as one text file, with the title first
  0 BOOK-TITLE C!  0 BOOK-AUTHOR C!  0 WHY C!
  S" Reading the book's list of parts..." PROGRESS
  B-FREE                                                \ the list of files' memory, for now
  BOOK-MEMORY 0= IF S" Not enough memory to read the book" SAY FALSE EXIT THEN
  MAKE-BOOK  FREE-BOOK-MEMORY ;

\ ---------------------------------------------------------------- reading
: READ ( c-addr u -- )   \ text from a file, starting where it was left
  2DUP R/O OPEN-FILE IF DROP 2DROP S" Could not open the text" NOTE-BAR GETKEY DROP EXIT THEN
  TO VFID 2DROP  VFID FILE-SIZE 2DROP TO VSIZE  0 TO VBASE
  BOOK-TITLE C@ IF BOOK-TITLE COUNT ELSE BOOK COUNT BASE-NAME THEN VTITLE 54 PLACE-MAX
  S" Finding the pages..." PROGRESS
  VINDEX  PLACE@ DROP VSIZE 1- MIN 0 MAX VLINE-OF VGO
  VLOOP
  VTOP VSTART PLACE!  VFREE  VFID CLOSE-FILE DROP  0 TO VFID ;
: TITLE-FROM-TEXT ( -- )   \ a book made earlier: its title is its first line
  0 BOOK-TITLE C!  TEXT-NAME COUNT R/O OPEN-FILE IF DROP EXIT THEN {: f :}
  PAD 80 f READ-LINE 2DROP  f CLOSE-FILE DROP
  DUP IF PAD C@ 1 = IF PAD 1+ SWAP 1- 79 MIN BOOK-TITLE PLACE ELSE DROP THEN ELSE DROP THEN ;
: OPEN-BOOK ( c-addr u -- )
  BOOK PLACE  NAMES  0 BOOK-TITLE C!
  KIND 2 = IF MAKE-CACHE BOOK COUNT READ EXIT THEN   \ plain text: read as it is
  PLACE@ NIP BOOK-SIZE <> TEXT-NAME COUNT FILE-EXISTS? 0= OR IF   \ new, or changed: make its text
    MAKE-TEXT 0= IF S" Books" PROGRESS ORANGE COLOR 0 7 WHY COUNT 53 AT-FIELD
      S" Any key: back to the list" KEY-BAR GETKEY DROP EXIT THEN
    0 PLACE!
  ELSE TITLE-FROM-TEXT THEN
  TEXT-NAME COUNT READ ;

: BOOKS ( -- )
  APP-SCREEN  0 TO VIEW-KEYS  0 TO VIEW-BAR
  S" /books"
  BEGIN
    S" Books: choose one to read" 2SWAP S" EPUB TXT" BROWSE
    IF OPEN-BOOK ELSE 2DROP BROWSE-KEY K-ESC = IF END-APP-SCREEN EXIT THEN THEN
    BROWSE-DIR COUNT
  AGAIN ;
