\ browse.fs -- choose a file by going through the SD card's folders, which
\ shows the folders and only the kinds of file wanted.
\ CalcForth apps library.   REQUIRE apps/lib/browse.fs
\
\   S" Music" S" /music" S" MOD MP3 WAV" BROWSE   ( c-addr u flag )
\
\ BROWSE ( title u folder u kinds u -- c-addr u flag ) starts in a folder
\ (if it is not there, at the top of the card) and gives the path of the
\ file chosen, or false. The kinds are file name extensions, separated by
\ spaces, in either case; none shows every file. Up, Down, PgUp, PgDn, Home
\ and End choose; Enter opens a folder or takes a file; Backspace or Left
\ goes up a folder; Esc, Tab and F1 give false, and BROWSE-KEY says which.
\ Afterwards BROWSE-DIR holds the folder (a counted string), and #FOUND,
\ FOUND ( i -- c-addr u ) and FOUND# give the files shown there, as paths in
\ the order shown, and the one chosen: a program can go on to the next.
\ FOUND's path is overwritten by the next FOUND. Up to 300 names fit, in
\ 14 KB of the heap that BROWSE takes the first time and B-FREE gives back
\ (a menu does that itself when the program ends).
\ It needs the firmware's DIR-OPEN, DIR-READ, DIR-INFO and DIR-CLOSE.

REQUIRE apps/lib/screen.fs
DECIMAL

[UNDEFINED] DIR-OPEN [IF]
: DIR-OPEN ( c-addr u -- dirid ior )  2DROP 0 -21 ;
: DIR-READ ( c-addr u dirid -- u2 flag ior )  DROP 2DROP 0 FALSE 0 ;
: DIR-INFO ( dirid -- ud mtime flag )  DROP 0 0 0 FALSE ;
: DIR-CLOSE ( dirid -- ior )  DROP 0 ;
[THEN]

300 CONSTANT B-MAX   12000 CONSTANT /B-POOL
0 VALUE B-POOL   0 VALUE B-USED     \ the names, one after another, in the heap
\ Each name: its place in the pool and length, 1 for a folder; and its size
0 VALUE B-LIST   0 VALUE #B   0 VALUE #FOLDERS
: B-FREE ( -- )   \ give back the memory for the names
  B-POOL ?DUP IF FREE DROP 0 TO B-POOL THEN  B-LIST ?DUP IF FREE DROP 0 TO B-LIST THEN  0 TO #B ;
[DEFINED] ON-FORGET [IF] ' B-FREE ON-FORGET [THEN]
: B-ALLOT ( -- flag )   \ the memory, if it is not taken already
  B-POOL IF TRUE EXIT THEN
  /B-POOL ALLOCATE IF DROP FALSE EXIT THEN TO B-POOL
  B-MAX 2* CELLS ALLOCATE IF DROP B-FREE FALSE EXIT THEN TO B-LIST  TRUE ;
CREATE BROWSE-DIR 200 ALLOT   0 BROWSE-DIR C!
CREATE B-KINDS 60 ALLOT   CREATE B-TITLE 54 ALLOT   CREATE B-WHY 60 ALLOT   0 B-WHY C!
CREATE B-PATH 256 ALLOT   CREATE B-WAS 64 ALLOT
0 VALUE FOUND#   0 VALUE BROWSE-KEY   0 VALUE B-UP?   0 VALUE B-ROWNOW

: B-ENTRY ( i -- addr )  2* CELLS B-LIST + ;
: B-NAME ( i -- c-addr u )  B-ENTRY @ DUP $FFFF AND B-POOL + SWAP 16 RSHIFT 255 AND ;
: B-DIR? ( i -- flag )  B-ENTRY @ 24 RSHIFT 1 AND 0<> ;
: B-SIZE ( i -- u )  B-ENTRY CELL+ @ ;

\ ---------------------------------------------------------------- names
: LAST-OF ( c-addr u char -- n | -1 )   \ where the last of a character is in a string
  >R BEGIN DUP WHILE 1- 2DUP + C@ R@ = IF NIP R> DROP EXIT THEN REPEAT 2DROP R> DROP -1 ;
: EXTENSION ( c-addr u -- c-addr' u' )   \ the part after the last dot; empty if none
  2DUP [CHAR] . LAST-OF DUP 0< IF DROP + 0 EXIT THEN 1+ /STRING ;
: KIND? ( c-addr u -- flag )   \ one of the kinds wanted?
  B-KINDS C@ 0= IF 2DROP TRUE EXIT THEN
  EXTENSION DUP 0= IF 2DROP FALSE EXIT THEN {: e eu :}
  B-KINDS COUNT BEGIN NEXT-TOKEN DUP WHILE e eu S=I IF 2DROP TRUE EXIT THEN REPEAT 2DROP 2DROP FALSE ;
: HIDDEN? ( c-addr u -- flag )   \ names starting with a dot, and the card's own folder
  OVER C@ [CHAR] . = IF 2DROP TRUE EXIT THEN  S" System Volume Information" S=I ;
: B+ ( c-addr u -- )  255 B-PATH C@ - MIN 0 MAX B-PATH +PLACE ;
: B-JOIN ( c-addr u -- c-addr' u' )   \ a name in the folder, as a path
  BROWSE-DIR COUNT B-PATH PLACE
  B-PATH C@ IF B-PATH COUNT + 1- C@ [CHAR] / <> IF S" /" B+ THEN THEN
  B+ B-PATH COUNT ;
: BASE-NAME ( c-addr u -- c-addr' u' )   \ a path's last part
  2DUP [CHAR] / LAST-OF 1+ /STRING ;

\ ---------------------------------------------------------------- reading a folder
: NAME< ( a u b v -- flag )   \ in alphabetical order, any case
  {: a u b v :}
  u v MIN 0 ?DO a I + C@ >UPPER b I + C@ >UPPER 2DUP <> IF < UNLOOP EXIT THEN 2DROP LOOP
  u v < ;
: B< ( i j -- flag )   \ folders first, then by name
  {: x y :}  x B-DIR? y B-DIR? <> IF x B-DIR? EXIT THEN  x B-NAME y B-NAME NAME< ;
: B-SWAP ( i j -- )  B-ENTRY SWAP B-ENTRY {: a b :}  a 2@ b 2@ a 2! b 2! ;
: B-SORT ( -- )   \ Shell's sort, with gaps of ... 40, 13, 4 and 1
  {: | gap j :}
  1 TO gap  BEGIN gap 3 * 1+ #B < WHILE gap 3 * 1+ TO gap REPEAT
  BEGIN gap 0> WHILE
    #B gap ?DO
      I TO j
      BEGIN j gap < 0= IF j j gap - B< ELSE FALSE THEN WHILE
        j j gap - B-SWAP  j gap - TO j
      REPEAT
    LOOP
    gap 3 / TO gap
  REPEAT ;
: B-ADD ( u dir? size -- )   \ the name just read into the pool, if it is wanted
  {: u d sz :}
  B-POOL B-USED + u 2DUP HIDDEN? IF 2DROP EXIT THEN
  d 0= IF KIND? 0= IF EXIT THEN ELSE 2DROP THEN
  B-USED u 16 LSHIFT OR  d 1 AND 24 LSHIFT OR  #B B-ENTRY !  sz #B B-ENTRY CELL+ !
  B-USED u + TO B-USED  #B 1+ TO #B  d IF #FOLDERS 1+ TO #FOLDERS THEN ;
: B-READ ( -- ior )   \ the folder in BROWSE-DIR
  0 TO #B  0 TO B-USED  0 TO #FOLDERS  B-ALLOT 0= IF -59 EXIT THEN
  BROWSE-DIR COUNT DIR-OPEN ?DUP IF NIP EXIT THEN {: dir :}
  BEGIN #B B-MAX < B-USED /B-POOL 256 - < AND WHILE
    B-POOL B-USED + 255 dir DIR-READ ?DUP IF NIP NIP dir DIR-CLOSE DROP B-SORT EXIT THEN
    0= IF DROP dir DIR-CLOSE DROP B-SORT 0 EXIT THEN
    dir DIR-INFO 0<> >R DROP D>S R> SWAP B-ADD
  REPEAT
  dir DIR-CLOSE DROP B-SORT 0 ;
: B-UP ( -- )   \ to the folder above, remembering the one left
  BROWSE-DIR COUNT BASE-NAME B-WAS 64 PLACE-MAX
  BROWSE-DIR COUNT 2DUP [CHAR] / LAST-OF
  DUP 0< IF DROP 2DROP 0 BROWSE-DIR C! EXIT THEN    \ music -> this folder
  DUP 0= IF DROP NIP 1 MIN BROWSE-DIR C! EXIT THEN  \ /music -> /
  NIP BROWSE-DIR C! DROP ;                          \ /a/b -> /a
: B-FIND ( c-addr u -- i )   \ the row of a name, or 0
  #B 0 ?DO 2DUP I B-NAME COMPARE 0= IF 2DROP I B-UP? 1 AND + UNLOOP EXIT THEN LOOP 2DROP 0 ;
: B-OPEN ( -- )   \ read the folder, saying why if it cannot be read
  0 B-WHY C!  B-READ ?DUP IF
    <$ S" Cannot read the folder: " $+ DUP -300 = IF DROP S" no SD card" ELSE
      DUP -38 = IF DROP S" it is not there" ELSE DUP -59 = IF DROP S" no memory left" ELSE
      S" error " $+ N>$ THEN THEN THEN $+ $>
    B-WHY 60 PLACE-MAX THEN
  BROWSE-DIR COUNT S" /" COMPARE 0<>  BROWSE-DIR C@ 0<> AND TO B-UP? ;

\ ---------------------------------------------------------------- showing it
: SIZE$ ( u -- c-addr u )   \ a size in bytes, KB or MB
  DUP 1024 < IF <$ N>$ $+ S"  B" $+ $> EXIT THEN
  DUP 1048576 < IF 1024 / <$ N>$ $+ S"  KB" $+ $> EXIT THEN
  10 1048576 */ <$ DUP 10 / N>$ $+ [CHAR] . $C+ 10 MOD N>$ $+ S"  MB" $+ $> ;
: B-ROW ( i row -- )
  {: i row | chosen :}
  TEXT-BG @ CYAN = TO chosen
  B-UP? IF i 0= IF chosen 0= IF YELLOW COLOR THEN  0 row S" .. (the folder above)" 53 AT-FIELD EXIT THEN
    i 1- TO i THEN
  $CLEAR i B-NAME 44 MIN $+  i B-DIR? IF [CHAR] / $C+ THEN  45 $PAD
  i B-DIR? 0= IF i B-SIZE SIZE$ 8 $RIGHT THEN
  chosen 0= IF i B-DIR? IF YELLOW ELSE WHITE THEN COLOR THEN
  0 row 53 $AT-FIELD ;
: B-DRAW ( -- )
  BLACK FILL-SCREEN  B-TITLE COUNT TITLE-BAR
  BLACK TEXT-BG !  GRAY COLOR  0 1 BROWSE-DIR COUNT DUP 0= IF 2DROP S" (this folder)" THEN 53 AT-FIELD
  B-WHY C@ IF ORANGE COLOR 0 2 B-WHY COUNT 53 AT-FIELD THEN
  #B 0= B-WHY C@ 0= AND IF LIGHT-GRAY COLOR
    0 2 S" Nothing here of the kinds this program uses." 53 AT-FIELD THEN
  S" Enter opens, Backspace goes up a folder, Esc back" KEY-BAR ;

: B-FIRST ( -- )  B-UP? #B 0<> AND 1 AND TO B-ROWNOW ;   \ the first name, not ..
: B-ENTER ( -- flag )   \ Enter on the row chosen: true when it is a file
  #B B-UP? 1 AND + 0= IF FALSE EXIT THEN
  B-UP? B-ROWNOW 0= AND IF B-UP B-OPEN B-WAS COUNT B-FIND TO B-ROWNOW FALSE EXIT THEN
  B-ROWNOW B-UP? 1 AND - {: i :}
  i B-DIR? IF i B-NAME B-JOIN 199 MIN BROWSE-DIR 200 PLACE-MAX B-OPEN B-FIRST FALSE EXIT THEN
  i #FOLDERS - TO FOUND#  TRUE ;
: BROWSE ( title u folder u kinds u -- c-addr u flag )
  B-KINDS 60 PLACE-MAX  BROWSE-DIR 200 PLACE-MAX  B-TITLE 54 PLACE-MAX
  B-OPEN  B-WHY C@ IF S" /" BROWSE-DIR PLACE B-OPEN THEN
  B-FIRST
  BEGIN
    B-DRAW
    0 TO LIST-TOP  1 TO LIST-H  3 TO LIST-ROW  21 TO LIST-ROWS
    #B B-UP? 1 AND + B-ROWNOW ['] B-ROW LIST-PICK  DUP TO BROWSE-KEY  SWAP TO B-ROWNOW
    CASE
      K-ENTER OF B-ENTER IF FOUND# #FOLDERS + B-NAME B-JOIN TRUE EXIT THEN ENDOF
      K-BS OF B-UP? IF B-UP B-OPEN B-WAS COUNT B-FIND TO B-ROWNOW THEN ENDOF
      K-LEFT OF B-UP? IF B-UP B-OPEN B-WAS COUNT B-FIND TO B-ROWNOW THEN ENDOF
      K-ESC OF B-PATH 0 FALSE EXIT ENDOF
      K-TAB OF B-PATH 0 FALSE EXIT ENDOF
      K-F1 OF B-PATH 0 FALSE EXIT ENDOF
    ENDCASE
  AGAIN ;

: #FOUND ( -- n )  #B #FOLDERS - ;
: FOUND ( i -- c-addr u )  #FOLDERS + B-NAME B-JOIN ;
