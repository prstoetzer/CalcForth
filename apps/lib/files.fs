\ files.fs -- files for programs that open and save them: a list of the
\ files used last (kept on the SD card) to choose from, or a name to type;
\ and saving so that the old file is replaced only when the new one is
\ written.
\ CalcForth apps library.   REQUIRE apps/lib/files.fs
\
\   S" apps/office/recent.txt" LOAD-RECENT
\   S" Open a file" S" " PICK-FILE  ( c-addr u flag )
\   S" notes.txt" ['] MY-WRITER SAVE-SAFELY  ( ior )    \ MY-WRITER ( fileid -- )
\
\ The files are chosen from those used before, or named; browse.fs chooses
\ one by going through the card's folders instead.

REQUIRE apps/lib/screen.fs
DECIMAL

10 CONSTANT #RECENT-MAX
CREATE RECENT #RECENT-MAX 80 * ALLOT   0 VALUE #RECENT
CREATE RECENT-FILE 64 ALLOT   0 RECENT-FILE C!
CREATE RTMP 80 ALLOT   CREATE PICKED 80 ALLOT
: RECENT-NAME ( i -- c-addr u )  80 * RECENT + COUNT ;
: LOAD-RECENT ( c-addr u -- )   \ the list kept in a file
  RECENT-FILE 64 PLACE-MAX  0 TO #RECENT
  RECENT-FILE COUNT R/O OPEN-FILE IF DROP EXIT THEN {: f :}
  BEGIN #RECENT #RECENT-MAX < IF RTMP 79 f READ-LINE 0= AND ELSE 0 FALSE THEN WHILE
    RTMP SWAP TRIM DUP IF #RECENT 80 * RECENT + 80 PLACE-MAX  #RECENT 1+ TO #RECENT ELSE 2DROP THEN
  REPEAT DROP  f CLOSE-FILE DROP ;
: SAVE-RECENT ( -- )
  RECENT-FILE COUNT W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  #RECENT 0 ?DO I RECENT-NAME f WRITE-LINE DROP LOOP  f CLOSE-FILE DROP ;
: RECENT+ ( c-addr u -- )   \ a name to the top of the list
  RTMP 80 PLACE-MAX
  #RECENT 0 ?DO I RECENT-NAME RTMP COUNT COMPARE 0= IF
      I 1+ 80 * RECENT + I 80 * RECENT + #RECENT I - 1- 80 * MOVE  #RECENT 1- TO #RECENT LEAVE THEN LOOP
  RECENT DUP 80 + #RECENT #RECENT-MAX 1- MIN 80 * MOVE
  RTMP COUNT RECENT 80 PLACE-MAX  #RECENT 1+ #RECENT-MAX MIN TO #RECENT  SAVE-RECENT ;
: FILE-ROW ( i row -- )
  {: n row :}
  n 0= IF 0 row S" Type a file's name..." 53 AT-FIELD EXIT THEN
  0 row S"   " AT-TEXT  2 row n 1- RECENT-NAME 51 AT-FIELD ;
\ Choose a file: one used before, or a name typed (starting from a default)
: PICK-FILE ( title-addr u default-addr u -- c-addr u flag )
  {: t tu d du :}
  BLACK FILL-SCREEN  t tu TITLE-BAR  S" Up/Down choose, Enter takes it, Esc back" KEY-BAR
  0 TO LIST-TOP  1 TO LIST-H  2 TO LIST-ROW  21 TO LIST-ROWS
  #RECENT 1+ 0 ['] FILE-ROW LIST-PICK
  K-ENTER <> IF DROP PICKED 0 FALSE EXIT THEN
  DUP IF 1- RECENT-NAME PICKED 80 PLACE-MAX  PICKED COUNT TRUE EXIT THEN DROP
  S" The file's name (notes.txt, or docs/notes.txt):" d du 79 ASK-EDIT 0= IF 2DROP PICKED 0 FALSE EXIT THEN
  TRIM DUP 0= IF 2DROP PICKED 0 FALSE EXIT THEN
  PICKED 80 PLACE-MAX  PICKED COUNT TRUE ;

\ Write a file through xt ( fileid -- ), into name~ first; the old file is
\ replaced only when that is written
CREATE TMP-NAME 84 ALLOT
: SAVE-SAFELY ( name-addr u xt -- ior )
  >R  2DUP TMP-NAME 82 PLACE-MAX  [CHAR] ~ TMP-NAME COUNT + C!  TMP-NAME C@ 1+ TMP-NAME C!
  TMP-NAME COUNT W/O CREATE-FILE IF DROP 2DROP R> DROP -63 EXIT THEN
  DUP R> EXECUTE  CLOSE-FILE ?DUP IF NIP NIP EXIT THEN
  2DUP DELETE-FILE DROP  TMP-NAME COUNT 2SWAP RENAME-FILE ;
