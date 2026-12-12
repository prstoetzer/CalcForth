\ books.fs -- Books with a big EPUB: 450 parts, more than the 200 items,
\ 300 parts and 8,000 bytes of names it took before 1.3; and a small EPUB 3
\ book with a nav page. The books are made by tests/apps/make_book.py;
\ BOOK-DIR names their folder.
\ From the repository root (run.sh does this):
\   python3 tests/apps/make_book.py build
\   build/host32/calcforth -q -e "CREATE BOOK-DIR 100 ALLOT S\" build\" BOOK-DIR PLACE" tests/apps/books.fs

REQUIRE apps/lib/require.fs
INCLUDE tests/apps/harness.fs
INCLUDE apps/media/books.fs
DECIMAL
[UNDEFINED] BOOK-DIR [IF] CREATE BOOK-DIR 100 ALLOT  S" build" BOOK-DIR PLACE [THEN]

BOOK-DIR COUNT BOOK PLACE  S" /big.epub" BOOK +PLACE  NAMES
TEXT-NAME COUNT DELETE-FILE DROP
MAKE-TEXT S" the book's text is made" CHECK
#SPINE 450 = S" all 450 parts" CHECK
POOL 0= S" its memory given back" CHECK
BOOK-TITLE COUNT S" A Long Made-up Book" COMPARE 0= S" its title" CHECK
CREATE LINE 200 ALLOT   0 VALUE HEADS   0 VALUE PARTS   0 VALUE LAST-HEAD
: READ-TEXT ( -- )   \ count the headings and the parts' text
  TEXT-NAME COUNT R/O OPEN-FILE THROW {: f :}
  BEGIN LINE 200 f READ-LINE THROW WHILE
    LINE OVER S" This is the text of part" SEARCH NIP NIP IF PARTS 1+ TO PARTS THEN
    DUP IF LINE C@ 1 = IF HEADS 1+ TO HEADS  LINE 1+ OVER 1- PAD PLACE THEN THEN DROP
  REPEAT DROP  f CLOSE-FILE DROP ;
READ-TEXT
PARTS 450 = S" the text of every part" CHECK
HEADS 451 = S" a heading for each, from the table of contents, and the title" CHECK
PAD COUNT S" Chapter 450" COMPARE 0= S" the last heading" CHECK
TEXT-NAME COUNT DELETE-FILE DROP  BOOK-DIR COUNT BOOK PLACE  S" /big.epub" BOOK +PLACE  BOOK COUNT DELETE-FILE DROP

\ EPUB 3, its contents in a nav page
BOOK-DIR COUNT BOOK PLACE  S" /nav.epub" BOOK +PLACE  NAMES  TEXT-NAME COUNT DELETE-FILE DROP
MAKE-TEXT S" an EPUB 3 book is made" CHECK
BOOK-TITLE COUNT S" Three Parts & a Nav" COMPARE 0= #SPINE 3 = AND S" its title and three parts" CHECK
CREATE HEADINGS 200 ALLOT   0 HEADINGS C!
: HEADINGS-OF ( -- )   \ the heading lines, joined with bars
  0 HEADINGS C!  TEXT-NAME COUNT R/O OPEN-FILE THROW {: f :}
  BEGIN LINE 200 f READ-LINE THROW WHILE
    DUP IF LINE C@ 1 = IF LINE 1+ OVER 1- HEADINGS +PLACE S" |" HEADINGS +PLACE THEN THEN DROP
  REPEAT DROP  f CLOSE-FILE DROP ;
HEADINGS-OF  HEADINGS COUNT S" Three Parts & a Nav|The First Part|Its Own Heading|Third|" COMPARE 0=
S" the nav page's headings, and a part's own" CHECK
TEXT-NAME COUNT DELETE-FILE DROP  BOOK COUNT DELETE-FILE DROP

CR .( books checks: ) #PASSED @ . .( passed, ) #FAILED @ . .( failed) CR
DEPTH 0= FDEPTH 0= AND 0= [IF] .( FAIL: stacks not empty ) .S F.S CR [THEN]
