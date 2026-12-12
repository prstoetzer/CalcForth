\ filer.fs -- Files: the folders and files on the SD card. Go through
\ the folders; see a file as text or as bytes; edit it; copy, rename, move
\ and delete; make folders.
\ The Files tile of the menu, or  INCLUDE apps/files/filer.fs  then  FILER
\ Keys: Up/Down choose; Enter opens a folder or shows a file; Backspace or
\ Left goes up; V text, H bytes, E edit; C copy, R rename or move, D or
\ Del delete, N new folder; S sort; I about the file; F1 help; Esc.
\ It needs the firmware's DIR-OPEN, DIR-READ, DIR-INFO and DIR-CLOSE (1.2.4).

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/view.fs
REQUIRE apps/office/editor.fs
DECIMAL

[UNDEFINED] DIR-OPEN [IF]
: DIR-OPEN ( c-addr u -- dirid ior )  2DROP 0 -21 ;
: DIR-READ ( c-addr u dirid -- u2 flag ior )  DROP 2DROP 0 FALSE 0 ;
: DIR-INFO ( dirid -- ud mtime flag )  DROP 0 0 0 FALSE ;
: DIR-CLOSE ( dirid -- ior )  DROP 0 ;
TRUE CONSTANT OLD-FIRMWARE
[ELSE]
FALSE CONSTANT OLD-FIRMWARE
[THEN]

\ ---------------------------------------------------------------- the folder
\ An entry: the name (counted, up to 63), its size (32 bits), its time
\ (FAT date and time, 32 bits), and 1 for a folder
76 CONSTANT /ENTRY   300 CONSTANT MAX-ENTRIES
0 VALUE ENTRIES   0 VALUE #ENTRIES   0 VALUE SORT-BY
: ENTRY ( i -- addr )  /ENTRY * ENTRIES + ;
: E-NAME ( i -- c-addr u )  ENTRY COUNT ;
: E-SIZE ( i -- n )  ENTRY 64 + L@ ;
: E-TIME ( i -- n )  ENTRY 68 + L@ ;
: FOLDER? ( i -- flag )  ENTRY 72 + C@ 0<> ;
CREATE CWD 200 ALLOT   0 CWD C!   CREATE PATH$ 260 ALLOT   CREATE WHY 82 ALLOT   0 WHY C!

: NEXT-ENTRY ( dirid -- flag )   \ the next name, into the next entry
  >R #ENTRIES ENTRY 1+ 63 R@ DIR-READ
  IF 2DROP R> DROP FALSE EXIT THEN
  0= IF DROP R> DROP FALSE EXIT THEN
  #ENTRIES ENTRY C!
  R> DIR-INFO  0<> 1 AND #ENTRIES ENTRY 72 + C!  #ENTRIES ENTRY 68 + L!
  D>S #ENTRIES ENTRY 64 + L!  #ENTRIES 1+ TO #ENTRIES  TRUE ;
: NAME< ( a u b v -- flag )   \ in alphabetical order, any case
  {: a u b v :}
  u v MIN 0 ?DO a I + C@ >UPPER b I + C@ >UPPER 2DUP <> IF < UNLOOP EXIT THEN 2DROP LOOP
  u v < ;
: BEFORE? ( i j -- flag )   \ folders first, then by the order chosen
  {: x y :}
  x FOLDER? y FOLDER? <> IF x FOLDER? EXIT THEN
  SORT-BY 1 = IF x E-SIZE y E-SIZE <> IF x E-SIZE y E-SIZE > EXIT THEN THEN
  SORT-BY 2 = IF x E-TIME y E-TIME <> IF x E-TIME y E-TIME U> EXIT THEN THEN
  x E-NAME y E-NAME NAME< ;
: SORT ( -- )   \ an insertion sort, with the spare entry after the last
  #ENTRIES 1 MAX 1 ?DO   \ (none or one: nothing to sort)
    I ENTRY MAX-ENTRIES ENTRY /ENTRY MOVE  I
    BEGIN DUP 0> IF MAX-ENTRIES OVER 1- BEFORE? ELSE FALSE THEN
    WHILE DUP 1- ENTRY OVER ENTRY /ENTRY MOVE 1- REPEAT
    MAX-ENTRIES ENTRY SWAP ENTRY /ENTRY MOVE
  LOOP ;
: READ-FOLDER ( -- )
  0 TO #ENTRIES
  CWD COUNT DIR-OPEN ?DUP IF NIP <$ S" Cannot read the folder: error " $+ N>$ $+ $> WHY 82 PLACE-MAX EXIT THEN
  BEGIN #ENTRIES MAX-ENTRIES < IF DUP NEXT-ENTRY ELSE FALSE THEN 0= UNTIL
  DIR-CLOSE DROP  SORT ;

\ ---------------------------------------------------------------- paths
: P+ ( c-addr u -- )  PATH$ COUNT + SWAP 255 PATH$ C@ - MIN 0 MAX DUP >R MOVE  PATH$ C@ R> + PATH$ C! ;
: JOIN ( c-addr u -- c-addr' u' )   \ a name in the folder, as a path
  0 PATH$ C!  CWD C@ IF CWD COUNT P+ S" /" P+ THEN P+  PATH$ COUNT ;
: FULL ( i -- c-addr u )  E-NAME JOIN ;
: INTO ( c-addr u -- )   \ go into a folder
  JOIN 198 MIN CWD 200 PLACE-MAX ;
: LAST-SLASH ( c-addr u -- n | -1 )
  BEGIN DUP WHILE 1- 2DUP + C@ [CHAR] / = IF NIP EXIT THEN REPEAT 2DROP -1 ;
: UP ( -- )   \ the folder above
  CWD COUNT DUP 0= IF 2DROP S" .." CWD 200 PLACE-MAX EXIT THEN
  2DUP S" .." COMPARE 0=  OVER 3 > IF 2 PICK 2 PICK + 3 - 3 S" /.." COMPARE 0= OR THEN
  IF 0 PATH$ C! P+ S" /.." P+ PATH$ COUNT CWD 200 PLACE-MAX EXIT THEN
  2DUP LAST-SLASH DUP 0< IF DROP 2DROP 0 CWD C! EXIT THEN NIP CWD C! DROP ;
: FOLDER-PATH? ( c-addr u -- flag )  DIR-OPEN 0= IF DIR-CLOSE DROP TRUE ELSE DROP FALSE THEN ;
: SHELL ( c-addr u -- ior )  ['] EVALUATE CATCH DUP IF NIP NIP THEN ;   \ a firmware command
: QUOTED ( c-addr u word u -- c-addr' u' )   \ MKDIR "path"
  <$ $+ BL $C+ [CHAR] " $C+ $+ [CHAR] " $C+ $> ;

\ ---------------------------------------------------------------- doing things
0 VALUE CUR   0 VALUE SRC-F   0 VALUE DST-F
: SAY ( c-addr u -- )  WHY 82 PLACE-MAX ;
: FAILED ( ior -- )  ?DUP IF <$ S" That did not work: error " $+ N>$ $+ $> SAY THEN ;
: COPY-FILE ( src u dst u -- ior )
  2SWAP R/O OPEN-FILE ?DUP IF NIP NIP NIP EXIT THEN TO SRC-F
  W/O CREATE-FILE ?DUP IF NIP SRC-F CLOSE-FILE DROP EXIT THEN TO DST-F
  BEGIN PAD 256 SRC-F READ-FILE IF DROP 0 THEN ?DUP WHILE PAD SWAP DST-F WRITE-FILE DROP REPEAT
  SRC-F CLOSE-FILE DROP  DST-F CLOSE-FILE ;
CREATE DEST$ 260 ALLOT
: DESTINATION ( c-addr u -- c-addr' u' )   \ into a folder, keeping the name
  2DUP DEST$ 258 PLACE-MAX  FOLDER-PATH? IF S" /" DEST$ COUNT + SWAP MOVE  DEST$ C@ 1+ DEST$ C!
    CUR E-NAME DEST$ COUNT + SWAP DUP >R MOVE  DEST$ C@ R> + DEST$ C! THEN
  DEST$ COUNT ;
: COPY ( -- )
  CUR FOLDER? IF S" Folders are not copied here, only files" SAY EXIT THEN
  S" Copy to (a name, or a folder):" CUR FULL 200 ASK-EDIT 0= IF 2DROP EXIT THEN TRIM
  DUP 0= IF 2DROP EXIT THEN DESTINATION  CUR FULL 2SWAP COPY-FILE  DUP FAILED 0= IF S" Copied" SAY THEN ;
: RENAME ( -- )
  S" Rename or move to:" CUR FULL 200 ASK-EDIT 0= IF 2DROP EXIT THEN TRIM
  DUP 0= IF 2DROP EXIT THEN DESTINATION  CUR FULL 2SWAP RENAME-FILE  DUP FAILED 0= IF S" Done" SAY THEN ;
: YES? ( -- flag )  GETKEY DUP [CHAR] y = SWAP [CHAR] Y = OR ;
: DELETE ( -- )
  <$ S" Delete " $+ CUR E-NAME $+ CUR FOLDER? IF S"  (an empty folder)" $+ THEN S" ? Y deletes" $+ $>
  NOTE-BAR YES? 0= IF EXIT THEN
  CUR FOLDER? IF CUR FULL S" RMDIR" QUOTED SHELL ELSE CUR FULL DELETE-FILE THEN
  DUP FAILED 0= IF S" Deleted" SAY THEN ;
: NEW-FOLDER ( -- )
  S" A new folder's name:" ASK-LINE 0= IF 2DROP EXIT THEN TRIM DUP 0= IF 2DROP EXIT THEN
  JOIN S" MKDIR" QUOTED SHELL  DUP FAILED 0= IF S" Made" SAY THEN ;

\ ---------------------------------------------------------------- showing files
: HEX2 ( n -- )  DUP 4 RSHIFT 15 AND S" 0123456789ABCDEF" DROP + C@ $C+  15 AND S" 0123456789ABCDEF" DROP + C@ $C+ ;
CREATE ROW-BYTES 8 ALLOT
: HEX-VIEW ( c-addr u -- )   \ a file's bytes, 8 a line
  2DUP R/O OPEN-FILE IF DROP 2DROP EXIT THEN {: na nu f | top size n :}
  f FILE-SIZE DROP D>S TO size
  BEGIN
    BLACK FILL-SCREEN BLACK TEXT-BG !  <$ na nu $+ S"   " $+ size N>$ $+ S"  bytes" $+ $> TITLE-BAR
    22 0 DO
      top I 8 * + DUP size < 0= IF DROP LEAVE THEN
      DUP S>D f REPOSITION-FILE DROP  ROW-BYTES 8 f READ-FILE 2DROP  size OVER - 8 MIN TO n
      $CLEAR DUP 24 RSHIFT HEX2 DUP 16 RSHIFT HEX2 DUP 8 RSHIFT HEX2 HEX2 S"   " $+
      8 0 DO I n < IF ROW-BYTES I + C@ HEX2 BL $C+ ELSE S"    " $+ THEN I 3 = IF BL $C+ THEN LOOP
      BL $C+ n 0 ?DO ROW-BYTES I + C@ DUP BL 127 WITHIN 0= IF DROP [CHAR] . THEN $C+ LOOP
      WHITE COLOR 0 I 1+ 53 $AT-FIELD
    LOOP
    S" Up/Down, PgUp/PgDn, Home/End, Esc back" KEY-BAR
    GETKEY CASE
      K-DOWN OF top 8 + size 1- 0 MAX MIN TO top ENDOF
      K-UP OF top 8 - 0 MAX TO top ENDOF
      K-NEXT OF top 176 + size 1- 0 MAX 8 / 8 * MIN TO top ENDOF
      K-PRIOR OF top 176 - 0 MAX TO top ENDOF
      K-HOME OF 0 TO top ENDOF
      K-END OF size 176 - 0 MAX 8 / 8 * TO top ENDOF
      K-ESC OF f CLOSE-FILE DROP EXIT ENDOF
    ENDCASE
  AGAIN ;
: SIZE$ ( n -- c-addr u )
  <$ DUP 100000 < IF N>$ $+ ELSE DUP 10485760 < IF 1024 / N>$ $+ S"  K" $+
  ELSE 1048576 / N>$ $+ S"  M" $+ THEN THEN $> ;
: TIME$ ( fat -- c-addr u )   \ 26-12-10 14:05
  DUP $FFFF AND SWAP 16 RSHIFT {: t d :}
  <$ d 9 RSHIFT 127 AND 1980 + 100 MOD 2 N>$0 $+ [CHAR] - $C+ d 5 RSHIFT 15 AND 2 N>$0 $+
  [CHAR] - $C+ d 31 AND 2 N>$0 $+ BL $C+ t 11 RSHIFT 31 AND 2 N>$0 $+ [CHAR] : $C+
  t 5 RSHIFT 63 AND 2 N>$0 $+ $> ;
: INFO ( -- )
  CUR E-NAME TEXT-PAGE
  CUR FULL PAGE-LINE
  CUR FOLDER? IF S" A folder" PAGE-LINE ELSE
    <$ CUR E-SIZE N>$ $+ S"  bytes" $+ $> PAGE-LINE THEN
  CUR E-TIME ?DUP IF <$ S" Changed " $+ TIME$ $+ $> PAGE-LINE THEN
  WAIT-PAGE ;
: OPEN ( -- )   \ Enter: into a folder, or show a file as text
  #ENTRIES 0= IF EXIT THEN
  CUR FOLDER? IF CUR E-NAME INTO READ-FOLDER 0 TO CUR 0 TO LIST-TOP EXIT THEN
  CUR FULL CUR E-NAME VIEW-FILE ;

\ ---------------------------------------------------------------- the screen
: ENTRY-ROW ( ix row -- )   \ for LIST-PICK
  {: ix row :}
  $CLEAR ix FOLDER? IF [CHAR] / ELSE BL THEN $C+ ix E-NAME 27 MIN $+ 28 $PAD
  ix FOLDER? IF S" <dir>" 8 $RIGHT ELSE ix E-SIZE SIZE$ 8 $RIGHT THEN BL $C+
  ix E-TIME ?DUP IF TIME$ $+ THEN
  TEXT-BG @ BLACK = IF ix FOLDER? IF CYAN ELSE WHITE THEN COLOR THEN
  0 row 53 $AT-FIELD ;
: DRAW ( -- )
  BLACK FILL-SCREEN BLACK TEXT-BG !
  <$ S" Files: ./" $+ CWD COUNT $+ $> TITLE-BAR
  GRAY COLOR $CLEAR #ENTRIES N>$ $+ S"  items, by " $+
  SORT-BY CASE 0 OF S" name" ENDOF 1 OF S" size" ENDOF >R S" date" R> ENDCASE $+
  WHY C@ IF S"   " $+ WHY COUNT $+ 0 WHY C! THEN  0 23 53 $AT-FIELD
  S" Enter, Bksp up, V H E view, C R D N files, S, Esc" KEY-BAR ;
: FILER-HELP ( -- )
  S" Files" TEXT-PAGE
  S" The folders and files on the SD card, from the" PAGE-LINE
  S" folder CalcForth started in (./). Folders are shown" PAGE-LINE
  S" first, in blue; S sorts by name, size or date." PAGE-LINE
  S" " PAGE-LINE
  S" Enter      go into a folder, or read a file as text" PAGE-LINE
  S" Backspace  the folder above (Left too)" PAGE-LINE
  S" V H E      a file as text, as bytes, or to edit" PAGE-LINE
  S" C          copy a file (to a new name, or a folder)" PAGE-LINE
  S" R          rename, or move into another folder" PAGE-LINE
  S" D or Del   delete a file, or an empty folder" PAGE-LINE
  S" N          make a new folder" PAGE-LINE
  S" I          a file's size and date" PAGE-LINE
  WAIT-PAGE ;
: FILER-KEY ( key -- flag )   \ true to leave
  #ENTRIES 0= IF DUP K-ESC <> OVER K-BS <> AND OVER 127 <> AND OVER [CHAR] n <> AND
    OVER [CHAR] N <> AND OVER K-LEFT <> AND OVER K-F1 <> AND IF DROP FALSE EXIT THEN THEN
  CASE
    K-ENTER OF OPEN ENDOF
    K-BS OF UP READ-FOLDER 0 TO CUR ENDOF  127 OF UP READ-FOLDER 0 TO CUR ENDOF
    K-LEFT OF UP READ-FOLDER 0 TO CUR ENDOF
    [CHAR] v OF CUR FOLDER? 0= IF CUR FULL CUR E-NAME VIEW-FILE THEN ENDOF
    [CHAR] V OF CUR FOLDER? 0= IF CUR FULL CUR E-NAME VIEW-FILE THEN ENDOF
    [CHAR] h OF CUR FOLDER? 0= IF CUR FULL HEX-VIEW THEN ENDOF
    [CHAR] H OF CUR FOLDER? 0= IF CUR FULL HEX-VIEW THEN ENDOF
    [CHAR] e OF CUR FOLDER? 0= IF CUR FULL EDIT-FILE READ-FOLDER THEN ENDOF
    [CHAR] E OF CUR FOLDER? 0= IF CUR FULL EDIT-FILE READ-FOLDER THEN ENDOF
    [CHAR] c OF COPY READ-FOLDER ENDOF  [CHAR] C OF COPY READ-FOLDER ENDOF
    [CHAR] r OF RENAME READ-FOLDER ENDOF  [CHAR] R OF RENAME READ-FOLDER ENDOF
    [CHAR] d OF DELETE READ-FOLDER ENDOF  [CHAR] D OF DELETE READ-FOLDER ENDOF
    K-DELETE OF DELETE READ-FOLDER ENDOF
    [CHAR] n OF NEW-FOLDER READ-FOLDER ENDOF  [CHAR] N OF NEW-FOLDER READ-FOLDER ENDOF
    [CHAR] s OF SORT-BY 1+ 3 MOD TO SORT-BY SORT ENDOF  [CHAR] S OF SORT-BY 1+ 3 MOD TO SORT-BY SORT ENDOF
    [CHAR] i OF INFO ENDOF  [CHAR] I OF INFO ENDOF
    K-F1 OF FILER-HELP ENDOF
    K-ESC OF TRUE EXIT ENDOF
  ENDCASE FALSE ;
: FILER ( -- )
  APP-SCREEN
  OLD-FIRMWARE IF BLACK FILL-SCREEN S" Files" TITLE-BAR WHITE COLOR
    0 2 S" Files needs CalcForth 1.2.4 or later, which can read" AT-TEXT
    0 3 S" the SD card's folders: please update the firmware." AT-TEXT
    S" Any key" KEY-BAR GETKEY DROP END-APP-SCREEN EXIT THEN
  MAX-ENTRIES 1+ /ENTRY * ALLOCATE IF DROP END-APP-SCREEN EXIT THEN TO ENTRIES
  0 CWD C!  0 WHY C!  READ-FOLDER  0 TO CUR  0 TO LIST-TOP
  BEGIN
    DRAW
    1 TO LIST-ROW 22 TO LIST-ROWS
    #ENTRIES CUR ['] ENTRY-ROW LIST-PICK SWAP TO CUR
    1 TO LIST-ROW 23 TO LIST-ROWS
    FILER-KEY IF ENTRIES FREE DROP END-APP-SCREEN EXIT THEN
    CUR #ENTRIES 1- MIN 0 MAX TO CUR
  AGAIN ;
