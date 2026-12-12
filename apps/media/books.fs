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

\ A file of the book, read through a window of 4 KB: its tags one at a time,
\ so a package or a table of contents of any length takes little memory.
\ The file is first taken out of the ZIP into TEMP-NAME.
4096 CONSTANT /WIN   CREATE WIN /WIN ALLOT   0 VALUE #WIN   0 VALUE WIN-FID   0 VALUE WIN-EOF
CREATE TAG$ 1024 ALLOT   0 VALUE #TAG   CREATE LABEL$ 120 ALLOT
: WIN-OPEN ( -- flag )   \ TEMP-NAME, from its start
  TEMP-NAME COUNT R/O OPEN-FILE IF DROP FALSE EXIT THEN TO WIN-FID  0 TO #WIN  FALSE TO WIN-EOF  TRUE ;
: WIN-CLOSE ( -- )  WIN-FID ?DUP IF CLOSE-FILE DROP 0 TO WIN-FID THEN ;
: WIN-FILL ( -- )   \ the window topped up from the file
  WIN-EOF #WIN /WIN = OR IF EXIT THEN
  WIN #WIN + /WIN #WIN - WIN-FID READ-FILE IF DROP 0 THEN
  DUP 0= IF TRUE TO WIN-EOF THEN  #WIN + TO #WIN ;
: WIN-DROP ( n -- )   \ the first n bytes of the window are done with
  #WIN MIN >R  WIN R@ + WIN #WIN R@ - MOVE  #WIN R> - TO #WIN ;
: WIN-FIND ( c-addr u -- n | -1 )   \ where text is in the window, filling it as need be
  {: a u | n :}
  BEGIN
    WIN-FILL  WIN #WIN a u SEARCH IF DROP WIN - EXIT THEN 2DROP
    WIN-EOF IF -1 EXIT THEN
    #WIN u - 0 MAX DUP 0= IF DROP /WIN 2/ THEN WIN-DROP   \ keep what could be the start of it
  AGAIN ;
: WIN-TAG ( -- name-addr u attrs-addr u true | false )   \ the next tag; its text is in TAG$
  S" <" WIN-FIND DUP 0< IF DROP FALSE EXIT THEN  WIN-DROP
  S" >" WIN-FIND DUP 0< IF DROP FALSE EXIT THEN
  DUP 1- 1023 MIN DUP TO #TAG  WIN 1+ TAG$ ROT MOVE  1+ WIN-DROP
  TAG$ #TAG 2DUP BEGIN DUP WHILE OVER C@ DUP BL 1+ U< SWAP [CHAR] / = OR 0= WHILE 1 /STRING REPEAT THEN
  ( tag u rest u )  2SWAP 2 PICK - 2SWAP TRUE ;
: WIN-TEXT ( end-addr u -- c-addr u )   \ the text up to an end tag, in LABEL$, without tags
  {: a u :}  a u WIN-FIND DUP 0< IF DROP #WIN THEN 1000 MIN   ( n )
  WIN OVER LABEL$ 1+ 118 <OUT HTML>OUT OUT-TRIM OUT-LEN LABEL$ C!  u + WIN-DROP  LABEL$ COUNT ;
: SAME-NAME? ( name-addr u c-addr2 u2 -- flag )  S=I ;

\ The spine: the parts in reading order, as paths, each with a heading from the
\ table of contents. Strings are kept in a pool that grows; each part has its
\ place in the pool for its path, for its heading, and (while the package is
\ read) for the id of the item it reads, found again through a table of 256 lists.
0 VALUE POOL   0 VALUE /POOL   0 VALUE #POOL   0 VALUE #SPINE
0 VALUE SPINE   0 VALUE LABELS   0 VALUE IDREFS   0 VALUE CHAIN   0 VALUE HEADS
: FREE-BOOK-MEMORY ( -- )
  POOL ?DUP IF FREE DROP 0 TO POOL THEN  SPINE ?DUP IF FREE DROP 0 TO SPINE THEN ;
: POOL+ ( c-addr u -- offset | -1 )   \ a string kept (a byte of length, then it)
  255 MIN  #POOL OVER + 1+ /POOL > IF
    POOL /POOL 3 * 2/ 4096 MAX 2 PICK + 1+ DUP >R RESIZE IF R> 2DROP 2DROP -1 EXIT THEN TO POOL R> TO /POOL THEN
  #POOL >R  DUP POOL #POOL + C!  POOL #POOL + 1+ SWAP DUP >R MOVE  #POOL R> + 1+ TO #POOL  R> ;
: POOL@ ( offset -- c-addr u )  DUP 0< IF DROP 0 0 ELSE POOL + COUNT THEN ;
: HASH ( c-addr u -- n )  0 -ROT BOUNDS ?DO 31 * I C@ + $FFFF AND LOOP 255 AND ;
: CHAIN-ALL ( list -- )   \ the table of lists, for the strings of a list (IDREFS or SPINE)
  HEADS 256 CELLS -1 FILL
  #SPINE 0 ?DO DUP I CELLS + @ POOL@ HASH CELLS HEADS +  DUP @ CHAIN I CELLS + !  I SWAP ! LOOP DROP ;
: FIND-IN ( c-addr u list start -- i | -1 )   \ the next part from start whose string in the list is this
  {: a u list i :}
  BEGIN i 0< 0= WHILE list i CELLS + @ POOL@ a u COMPARE 0= IF i EXIT THEN  CHAIN i CELLS + @ TO i REPEAT -1 ;
: FIRST-IN ( c-addr u list -- i | -1 )  >R 2DUP HASH CELLS HEADS + @ R> SWAP FIND-IN ;
: COUNT-PARTS ( -- n )   \ the itemrefs in the package
  0  WIN-OPEN 0= IF EXIT THEN
  BEGIN WIN-TAG WHILE 2DROP S" itemref" SAME-NAME? IF 1+ THEN REPEAT  WIN-CLOSE ;
: SPINE-MEMORY ( n -- flag )   \ for n parts: the parts' paths, headings, ids, lists, and the pool
  1 MAX DUP TO #SPINE  4 * 256 + CELLS ALLOCATE IF DROP FALSE EXIT THEN
  DUP TO SPINE  #SPINE CELLS + DUP TO LABELS  #SPINE CELLS + DUP TO IDREFS
  #SPINE CELLS + DUP TO CHAIN  #SPINE CELLS + TO HEADS
  SPINE #SPINE 3 * CELLS -1 FILL
  4096 ALLOCATE IF DROP FREE-BOOK-MEMORY FALSE EXIT THEN TO POOL  4096 TO /POOL  0 TO #POOL  TRUE ;
: IDS ( -- )   \ each part's item, by its id
  WIN-OPEN 0= IF EXIT THEN  0
  BEGIN WIN-TAG WHILE
    2SWAP S" itemref" SAME-NAME? IF
      ROT DUP #SPINE < IF >R S" idref" ATTR IF POOL+ ELSE -1 THEN IDREFS R@ CELLS + !  R> 1+ ELSE NIP NIP THEN
    ELSE 2DROP THEN
  REPEAT DROP  WIN-CLOSE ;
0 VALUE TOC-HREF   0 VALUE NAV-HREF                   \ in POOL: the NCX, or EPUB 3's nav page
: ITEM ( attrs u -- )   \ an item of the manifest: the parts that read it get its path
  {: a u | toc? nav? first p ia il :}
  a u S" media-type" ATTR IF S" application/x-dtbncx+xml" COMPARE 0= TO toc? THEN
  a u S" properties" ATTR IF S" nav" SEARCH NIP NIP TO nav? THEN
  -1 TO first  a u S" id" ATTR IF TO il TO ia  ia il IDREFS FIRST-IN TO first THEN
  toc? nav? OR first 0< 0= OR 0= IF EXIT THEN          \ a picture, a style sheet: not needed
  a u S" href" ATTR 0= IF EXIT THEN  XML-UNESCAPE IN-BOOK POOL+ TO p
  toc? IF p TO TOC-HREF THEN  nav? IF p TO NAV-HREF THEN
  first BEGIN DUP 0< 0= WHILE
    p OVER CELLS SPINE + !  CHAIN SWAP CELLS + @ >R ia il IDREFS R> FIND-IN
  REPEAT DROP ;
: ITEMS ( -- )
  -1 TO TOC-HREF  -1 TO NAV-HREF
  WIN-OPEN 0= IF EXIT THEN
  BEGIN WIN-TAG WHILE 2SWAP S" item" SAME-NAME? IF ITEM ELSE 2DROP THEN REPEAT  WIN-CLOSE ;
: META ( name-addr u dest -- )   \ dc:title or dc:creator, as text, from the start of the package
  >R 0 R@ C!  WORK WORK-LEN 2SWAP ELEMENT IF R@ 1+ 79 <OUT XML>OUT OUT-TRIM OUT-LEN R@ C! THEN R> DROP ;
: TO-CARD ( c-addr u -- flag )   \ a file of the book, taken out into TEMP-NAME
  ZIP-FIND 0= IF FALSE EXIT THEN  TEMP-NAME COUNT ZIP-EXTRACT 0= ;
: TITLES ( -- )   \ the title and author, from the first 8 KB of the package
  8192 ALLOCATE IF DROP EXIT THEN TO WORK
  TEMP-NAME COUNT R/O OPEN-FILE IF DROP FREE-WORK EXIT THEN {: f :}
  WORK 8192 f READ-FILE IF DROP 0 THEN TO WORK-LEN  f CLOSE-FILE DROP
  S" dc:title" BOOK-TITLE META  S" dc:creator" BOOK-AUTHOR META  FREE-WORK ;
: PACKAGE ( -- flag )   \ the package: title, author, the parts and the table of contents
  OPF-NAME COUNT TO-CARD 0= IF FALSE EXIT THEN
  TITLES
  COUNT-PARTS DUP 0= IF EXIT THEN  SPINE-MEMORY 0= IF S" Not enough memory to read the book" SAY FALSE EXIT THEN
  IDS  IDREFS CHAIN-ALL  ITEMS
  SPINE CHAIN-ALL                                   \ the lists, now for finding parts by their path
  #SPINE 0> ;

\ The table of contents: a heading for each part that starts a chapter
: LABEL! ( label-addr u href-addr u -- )   \ a heading for the part at that address
  TOC-NAME COUNT RELATIVE SPINE FIRST-IN {: la lu i :}
  BEGIN i 0< 0= WHILE
    LABELS i CELLS + @ 0< IF la lu POOL+ LABELS i CELLS + ! EXIT THEN   \ the first heading for a part
    SPINE i CELLS + @ POOL@ CHAIN i CELLS + @ >R SPINE R> FIND-IN TO i
  REPEAT ;
: NCX ( -- )   \ EPUB 2: navPoints, each a navLabel's text, then a content's src
  0 LABEL$ C!
  BEGIN WIN-TAG WHILE
    2SWAP 2DUP S" text" SAME-NAME? IF 2DROP 2DROP S" </text>" WIN-TEXT 2DROP ELSE
      S" content" SAME-NAME? IF S" src" ATTR IF XML-UNESCAPE LABEL$ COUNT 2SWAP LABEL! THEN ELSE 2DROP THEN THEN
  REPEAT ;
: NAV ( -- )   \ EPUB 3: the links of the nav page, each an href and its text
  BEGIN WIN-TAG WHILE
    2SWAP S" a" SAME-NAME? IF S" href" ATTR IF XML-UNESCAPE 2>R S" </a>" WIN-TEXT 2R> LABEL! THEN
    ELSE 2DROP THEN
  REPEAT ;
: CONTENTS ( -- )   \ from the NCX, or else the nav page
  TOC-HREF 0< 0= IF TOC-HREF POOL@ 2DUP TOC-NAME PLACE TO-CARD IF WIN-OPEN IF NCX WIN-CLOSE EXIT THEN THEN THEN
  NAV-HREF 0< 0= IF NAV-HREF POOL@ 2DUP TOC-NAME PLACE TO-CARD IF WIN-OPEN IF NAV WIN-CLOSE THEN THEN THEN ;

\ ---------------------------------------------------------------- making the text
: TEXT-LINE ( c-addr u -- )  TEXT-FID WRITE-LINE DROP ;
: HEADED? ( fid -- flag )   \ does the text start with a heading (character 1)?
  {: f :}
  BEGIN PAD 80 f READ-LINE IF 2DROP FALSE EXIT THEN WHILE
    IF PAD C@ 1 = EXIT THEN                      \ the first line with something on it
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
  MAKE-CACHE                                            \ the package and contents are read from there
  PACKAGE 0= IF ZIP-CLOSE WHY C@ 0= IF S" The book's list of parts could not be read" SAY THEN FALSE EXIT THEN
  CONTENTS  TRUE TO HTML-HEADS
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
