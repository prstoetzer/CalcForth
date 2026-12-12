\ sftp.fs -- SFTP: the files on another computer, over SSH: fetch them into
\ a folder on the card, send files from the card, and rename, delete and
\ make folders there. A Pico 2 W.
\ The SFTP entry of the Internet menu, or  INCLUDE apps/net/sftp.fs  then  SFTP
\ Keys: Up/Down choose; Enter opens a folder or fetches a file; Backspace
\ or Left goes up; G fetches, P sends a file from the card, R renames, D
\ deletes, N makes a folder, L chooses the card's folder for fetched files;
\ F1 help; Esc ends. The computer's key is checked against
\ apps/net/known_hosts, as the Terminal checks it; the computer, port, user
\ and folder are kept in apps/net/sftp.cfg; the password is asked each time.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/browse.fs
REQUIRE apps/lib/sftp.fs
DECIMAL

\ ---------------------------------------------------------------- the folder
\ An entry: the name (counted, up to 63), its size (a cell), 1 for a folder
64 1 CELLS + 1+ ALIGNED CONSTANT /ENT   300 CONSTANT MAX-ENT
0 VALUE ENTS   0 VALUE #ENTS   0 VALUE CUR
: ENT ( i -- addr )  /ENT * ENTS + ;
: E-NAME ( i -- c-addr u )  ENT COUNT ;
: E-SIZE ( i -- n )  ENT 64 + @ ;
: E-DIR? ( i -- flag )  ENT 64 + CELL+ C@ 0<> ;
CREATE HOST 80 ALLOT   22 VALUE PORT   CREATE USER 40 ALLOT
CREATE RDIR 256 ALLOT   CREATE LDIR 200 ALLOT   CREATE RP$ 300 ALLOT   CREATE LP$ 300 ALLOT
CREATE OLD$ 300 ALLOT   CREATE WHY 82 ALLOT   0 WHY C!
: SAID ( c-addr u -- )  WHY 82 PLACE-MAX ;
: ADD-ENT ( c-addr u size dir? -- )   \ SFTP-LIST's word
  #ENTS MAX-ENT < 0= IF 2DROP 2DROP EXIT THEN
  1 AND #ENTS ENT 64 + CELL+ C!  #ENTS ENT 64 + !  63 MIN #ENTS ENT PLACE  #ENTS 1+ TO #ENTS ;
: NAME< ( a u b v -- flag )
  {: a u b v :}
  u v MIN 0 ?DO a I + C@ >UPPER b I + C@ >UPPER 2DUP <> IF < UNLOOP EXIT THEN 2DROP LOOP  u v < ;
: BEFORE? ( i j -- flag )  {: x y :}  x E-DIR? y E-DIR? <> IF x E-DIR? EXIT THEN  x E-NAME y E-NAME NAME< ;
: SORT ( -- )   \ an insertion sort, with the spare entry after the last
  #ENTS 1 MAX 1 ?DO   \ (none or one: nothing to sort)
    I ENT MAX-ENT ENT /ENT MOVE  I
    BEGIN DUP 0> IF MAX-ENT OVER 1- BEFORE? ELSE FALSE THEN
    WHILE DUP 1- ENT OVER ENT /ENT MOVE 1- REPEAT
    MAX-ENT ENT SWAP ENT /ENT MOVE
  LOOP ;
: FAILED ( ior -- )   \ why, in words, for the line below the list
  ?DUP 0= IF EXIT THEN
  DUP SFTP-ERROR = IF DROP <$ S" Refused: " $+ SFTP-STATUS$ $+ $> SAID EXIT THEN
  <$ S" That did not work: " $+ ERROR$ $+ $> SAID ;
: READ-REMOTE ( -- )  0 TO #ENTS  RDIR COUNT ['] ADD-ENT SFTP-LIST FAILED  SORT ;
: LAST-NAME ( c-addr u -- c-addr' u' )   \ after the last /
  2DUP BEGIN DUP WHILE 2DUP + 1- C@ [CHAR] / <> WHILE 1- REPEAT THEN NIP /STRING ;
: R-JOIN ( c-addr u -- c-addr' u' )   \ a name in the remote folder
  RDIR COUNT RP$ PLACE  RDIR COUNT S" /" COMPARE IF S" /" RP$ +PLACE THEN  RP$ +PLACE  RP$ COUNT ;
: L-JOIN ( c-addr u -- c-addr' u' )   \ a name in the card's folder
  LDIR COUNT LP$ PLACE  S" /" LP$ +PLACE  LP$ +PLACE  LP$ COUNT ;
: R-UP ( -- )   \ the remote folder above
  RDIR COUNT BEGIN DUP 1 > WHILE 2DUP + 1- C@ [CHAR] / <> WHILE 1- REPEAT THEN
  DUP 1 > IF 1- THEN NIP DUP 0= IF DROP 1 THEN RDIR C! ;

\ ---------------------------------------------------------------- the jobs
: SHOW-BAR ( c-addr u done total -- )   \ SFTP-SHOW: how a fetch or a send goes
  {: a u d t :}
  $CLEAR a u LAST-NAME 24 MIN $+ BL $C+ d 1023 + 1024 / N>$ $+ S"  of " $+ t 1023 + 1024 / N>$ $+
  S"  KB -- Esc stops" $+ $@ NOTE-BAR ;
: ESC? ( -- flag )  INKEY K-ESC = ;
: FETCH ( -- )   \ the chosen file, into the card's folder
  #ENTS 0= IF EXIT THEN  CUR E-DIR? IF EXIT THEN
  LDIR COUNT MAKE-DIR DROP
  CUR E-NAME R-JOIN  CUR E-NAME L-JOIN  SFTP-GET
  ?DUP IF FAILED ELSE <$ S" Fetched into " $+ LP$ COUNT $+ $> SAID THEN ;
: SEND ( -- )   \ a file from the card, into the remote folder
  S" A file to send" LDIR COUNT S" " BROWSE 0= IF 2DROP EXIT THEN  LP$ PLACE
  LP$ COUNT  LP$ COUNT LAST-NAME R-JOIN  SFTP-PUT
  ?DUP IF FAILED ELSE S" Sent" SAID THEN  READ-REMOTE ;
: YES? ( c-addr u -- flag )  NOTE-BAR GETKEY >UPPER [CHAR] Y = ;
: DELETE ( -- )
  #ENTS 0= IF EXIT THEN
  <$ S" Delete " $+ CUR E-NAME $+ CUR E-DIR? IF S"  (it must be empty)" $+ THEN S" ? Y or N" $+ $> YES?
  0= IF EXIT THEN
  CUR E-NAME R-JOIN  CUR E-DIR? IF SFTP-RMDIR ELSE SFTP-RM THEN FAILED  READ-REMOTE ;
: RENAME ( -- )
  #ENTS 0= IF EXIT THEN
  S" The new name" CUR E-NAME 63 ASK-EDIT 0= IF 2DROP EXIT THEN  LP$ PLACE
  CUR E-NAME R-JOIN OLD$ PLACE  OLD$ COUNT LP$ COUNT R-JOIN SFTP-RENAME FAILED  READ-REMOTE ;
: NEW-FOLDER ( -- )
  S" The new folder's name" 0 0 63 ASK-EDIT 0= IF 2DROP EXIT THEN
  DUP 0= IF 2DROP EXIT THEN  R-JOIN SFTP-MKDIR FAILED  READ-REMOTE ;
: LOCAL-FOLDER ( -- )   \ where fetched files go
  S" Fetched files go into this folder on the card" LDIR COUNT 190 ASK-EDIT 0= IF 2DROP EXIT THEN
  DUP 0= IF 2DROP EXIT THEN  LDIR 200 PLACE-MAX ;
: OPEN ( -- )
  #ENTS 0= IF EXIT THEN
  CUR E-DIR? IF CUR E-NAME R-JOIN RDIR 256 PLACE-MAX  READ-REMOTE 0 TO CUR 0 TO LIST-TOP EXIT THEN
  FETCH ;

\ ---------------------------------------------------------------- connecting
: CFG$ ( -- c-addr u )  S" apps/net/sftp.cfg" ;
CREATE LN 200 ALLOT
: FIELD ( c-addr u -- rest-a rest-u field-a field-u )   \ up to the next |
  2DUP S" |" SEARCH IF 2SWAP 2 PICK - 2SWAP 1 /STRING 2SWAP ELSE 2DROP 0 0 2SWAP THEN ;
: >N ( c-addr u -- n )  0 0 2SWAP >NUMBER 2DROP D>S ;
: LOAD-CFG ( -- )   \ host|port|user|folder
  S" /downloads" LDIR PLACE  0 HOST C!  0 USER C!  22 TO PORT  S" /" RDIR PLACE
  CFG$ R/O OPEN-FILE IF DROP EXIT THEN {: f :}
  LN 198 f READ-LINE IF 2DROP ELSE IF
      LN SWAP FIELD HOST 80 PLACE-MAX  FIELD >N ?DUP IF TO PORT THEN  FIELD USER 40 PLACE-MAX
      FIELD DUP IF LDIR 200 PLACE-MAX ELSE 2DROP THEN  2DROP
    ELSE DROP THEN THEN
  f CLOSE-FILE DROP ;
: SAVE-CFG ( -- )
  CFG$ W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  HOST COUNT LN PLACE  S" |" LN +PLACE  PORT N>$ LN +PLACE  S" |" LN +PLACE
  USER COUNT LN +PLACE  S" |" LN +PLACE  LDIR COUNT LN +PLACE
  LN COUNT f WRITE-LINE DROP  f CLOSE-FILE DROP ;

\ the computer's key, against apps/net/known_hosts (the Terminal's too)
: KNOWN$ ( -- c-addr u )  S" apps/net/known_hosts" ;
CREATE KEY-LN 200 ALLOT   CREATE HOST-ID 100 ALLOT
: HOST-ID$ ( -- c-addr u )   \ host, or [host]:port
  PORT 22 = IF HOST COUNT EXIT THEN
  S" [" HOST-ID PLACE  HOST COUNT HOST-ID +PLACE  S" ]:" HOST-ID +PLACE  PORT N>$ HOST-ID +PLACE  HOST-ID COUNT ;
: KNOWN-KEY ( -- c-addr u true | false )
  KNOWN$ R/O OPEN-FILE IF DROP FALSE EXIT THEN {: f :}
  BEGIN KEY-LN 198 f READ-LINE 0= AND WHILE
    KEY-LN SWAP  2DUP HOST-ID$ PREFIX? IF
      OVER HOST-ID$ NIP + C@ BL = IF HOST-ID$ NIP 1+ /STRING  f CLOSE-FILE DROP TRUE EXIT THEN THEN 2DROP
  REPEAT DROP  f CLOSE-FILE DROP  FALSE ;
: TRUST-KEY ( c-addr u -- )
  KNOWN$ R/W OPEN-FILE IF DROP KNOWN$ W/O CREATE-FILE IF 2DROP DROP EXIT THEN
  ELSE DUP DUP FILE-SIZE DROP ROT REPOSITION-FILE DROP THEN {: a u f :}
  HOST-ID$ LN PLACE  S"  " LN +PLACE  a u LN +PLACE  LN COUNT f WRITE-LINE DROP  f CLOSE-FILE DROP ;
: SAY ( row c-addr u -- )  {: row a u :}  BLACK TEXT-BG ! WHITE COLOR  0 row a u 53 AT-FIELD ;
: CHECK-KEY ( -- flag )   \ is this the computer we think it is?
  SFTP-KEY {: a u :}
  KNOWN-KEY IF a u COMPARE 0= IF TRUE EXIT THEN
    BLACK FILL-SCREEN  S" SFTP: WARNING" TITLE-BAR
    2 S" The computer's key has CHANGED since last time." SAY
    3 S" Someone may be pretending to be it. Its key now:" SAY  5 a u SAY
    7 S" If you know why it changed, delete its line from" SAY  8 S" apps/net/known_hosts and connect again." SAY
    S" Any key: back" NOTE-BAR GETKEY DROP FALSE EXIT THEN
  BLACK FILL-SCREEN  S" SFTP: a new computer" TITLE-BAR
  2 S" This computer has not been seen before. Its key:" SAY  4 a u SAY
  6 S" If that is the key its owner gives, trust it." SAY
  S" Trust it and connect? Y or N" YES? DUP IF a u TRUST-KEY THEN ;
CREATE PASS 65 ALLOT   0 VALUE #PASS
: ASK-PASS ( c-addr u -- flag )   \ the question; true: PASS has the answer (shown as stars)
  23 24 CLEAR-ROWS  BLACK TEXT-BG ! YELLOW COLOR  0 23 2SWAP 53 AT-FIELD  0 TO #PASS
  BEGIN
    DARK-GRAY TEXT-BG ! WHITE COLOR  $CLEAR #PASS 0 ?DO [CHAR] * $C+ LOOP  [CHAR] _ $C+  0 24 53 $AT-FIELD
    GETKEY CASE
      K-ENTER OF BLACK TEXT-BG ! TRUE EXIT ENDOF
      K-ESC OF BLACK TEXT-BG ! FALSE EXIT ENDOF
      K-BS OF #PASS 1- 0 MAX TO #PASS ENDOF
      127 OF #PASS 1- 0 MAX TO #PASS ENDOF
      DUP BL 127 WITHIN #PASS 64 < AND IF DUP PASS #PASS + C!  #PASS 1+ TO #PASS THEN
    ENDCASE
  AGAIN ;
: ASK-WHERE ( -- flag )   \ the computer, its port and the user
  S" The computer: its name or address" HOST COUNT 79 ASK-EDIT 0= IF 2DROP FALSE EXIT THEN
  TRIM HOST 80 PLACE-MAX
  S" Its SSH port" PORT N>$ 5 ASK-EDIT 0= IF 2DROP FALSE EXIT THEN  >N ?DUP IF TO PORT THEN
  S" The user name there" USER COUNT 39 ASK-EDIT 0= IF 2DROP FALSE EXIT THEN  TRIM USER 40 PLACE-MAX
  HOST C@ 0<> USER C@ 0<> AND ;
: NOTE-KEY ( c-addr u -- )  NOTE-BAR GETKEY DROP ;
: CONNECT ( -- flag )
  ASK-WHERE 0= IF FALSE EXIT THEN  SAVE-CFG
  S" Connecting..." NOTE-BAR
  HOST COUNT PORT SFTP-CONNECT ?DUP IF <$ S" Not connected: " $+ ERROR$ $+ $> NOTE-KEY FALSE EXIT THEN
  CHECK-KEY 0= IF SFTP-CLOSE FALSE EXIT THEN
  BLACK FILL-SCREEN  <$ S" SFTP: " $+ HOST COUNT $+ $> TITLE-BAR
  3 0 DO
    $CLEAR S" Password for " $+ USER COUNT $+ $@ ASK-PASS 0= IF SFTP-CLOSE FALSE UNLOOP EXIT THEN
    S" Logging in..." NOTE-BAR
    PASS #PASS USER COUNT SFTP-LOGIN  PASS 65 ERASE  0 TO #PASS
    DUP 0= IF DROP  S" ." SFTP-REALPATH IF 2DROP S" /" THEN RDIR 256 PLACE-MAX  TRUE UNLOOP EXIT THEN
    DUP -341 <> IF <$ S" Not logged in: " $+ ERROR$ $+ $> NOTE-KEY SFTP-CLOSE FALSE UNLOOP EXIT THEN DROP
    S" That password was refused -- any key" NOTE-KEY
  LOOP  SFTP-CLOSE FALSE ;

\ ---------------------------------------------------------------- the screen
: ENT-ROW ( ix row -- )   \ for LIST-PICK
  {: ix row :}
  $CLEAR ix E-DIR? IF [CHAR] / ELSE BL THEN $C+ ix E-NAME 40 MIN $+ 42 $PAD
  ix E-DIR? IF S" <dir>" 10 $RIGHT ELSE ix E-SIZE N>$ 10 $RIGHT THEN
  TEXT-BG @ BLACK = IF ix E-DIR? IF CYAN ELSE WHITE THEN COLOR THEN
  0 row 53 $AT-FIELD ;
: DRAW ( -- )
  BLACK FILL-SCREEN BLACK TEXT-BG !
  <$ USER COUNT $+ [CHAR] @ $C+ HOST COUNT $+ [CHAR] : $C+ RDIR COUNT $+ $> TITLE-BAR
  GRAY COLOR  $CLEAR #ENTS N>$ $+ S"  there; fetched files go into " $+ LDIR COUNT $+
  WHY C@ IF $CLEAR WHY COUNT $+ 0 WHY C! THEN  0 23 53 $AT-FIELD
  S" Enter, Bksp up, G fetch, P send, R D N, L, F1, Esc" KEY-BAR ;
: SFTP-HELP ( -- )
  S" SFTP" TEXT-PAGE
  S" The files on the other computer; folders first, in" PAGE-LINE
  S" blue. Fetched files go into a folder on the card." PAGE-LINE
  S" " PAGE-LINE
  S" Enter      go into a folder, or fetch a file" PAGE-LINE
  S" Backspace  the folder above (Left too)" PAGE-LINE
  S" G          fetch the file chosen" PAGE-LINE
  S" P          send a file from the card to this folder" PAGE-LINE
  S" R          rename (or move, with a path from /)" PAGE-LINE
  S" D or Del   delete a file, or an empty folder" PAGE-LINE
  S" N          make a new folder" PAGE-LINE
  S" L          the card's folder fetched files go into" PAGE-LINE
  S" Esc        end, closing the connection" PAGE-LINE
  WAIT-PAGE ;
: KEY-DO ( key -- flag )   \ true to leave
  >UPPER CASE
    K-ENTER OF OPEN ENDOF
    K-BS OF R-UP READ-REMOTE 0 TO CUR ENDOF  127 OF R-UP READ-REMOTE 0 TO CUR ENDOF
    K-LEFT OF R-UP READ-REMOTE 0 TO CUR ENDOF
    [CHAR] G OF FETCH ENDOF  [CHAR] P OF SEND ENDOF  [CHAR] R OF RENAME ENDOF
    [CHAR] D OF DELETE ENDOF  K-DELETE OF DELETE ENDOF  [CHAR] N OF NEW-FOLDER ENDOF
    [CHAR] L OF LOCAL-FOLDER SAVE-CFG ENDOF
    K-F1 OF SFTP-HELP ENDOF
    K-ESC OF TRUE EXIT ENDOF
  ENDCASE FALSE ;
: SFTP-END ( -- )  SFTP-CLOSE  ENTS ?DUP IF FREE DROP 0 TO ENTS THEN  B-FREE  END-APP-SCREEN ;
: SFTP ( -- )
  APP-SCREEN  LOAD-CFG  BLACK FILL-SCREEN  S" SFTP" TITLE-BAR
  1 S" Files on another computer, over SSH." SAY
  CONNECT 0= IF END-APP-SCREEN EXIT THEN
  MAX-ENT 1+ /ENT * ALLOCATE IF DROP SFTP-CLOSE END-APP-SCREEN EXIT THEN TO ENTS
  ['] SHOW-BAR IS SFTP-SHOW  ['] ESC? IS SFTP-STOP?
  READ-REMOTE  0 TO CUR  0 TO LIST-TOP
  BEGIN
    DRAW
    1 TO LIST-ROW 22 TO LIST-ROWS
    #ENTS CUR ['] ENT-ROW LIST-PICK SWAP TO CUR
    1 TO LIST-ROW 23 TO LIST-ROWS
    KEY-DO IF SFTP-END EXIT THEN
    CUR #ENTS 1- MIN 0 MAX TO CUR
  AGAIN ;
