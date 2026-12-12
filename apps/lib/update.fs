\ update.fs -- bring the apps, libraries and books on the card up to the
\ newest CalcForth release on GitHub, over Wi-Fi (a Pico 2 W), or from a
\ release's apps zip already on the card (any PicoCalc). Only the files that
\ changed are replaced, each checked against the release's SHA-256; a
\ download that breaks off carries on where it stopped; the files replaced
\ are kept, so that UNDO-UPDATE can put them back; and a file of yours that
\ the release also changed (SatTrack's frequency list, say) stays as you
\ left it, with the new one beside it as name.new.
\ CalcForth apps library.   REQUIRE apps/lib/update.fs   (CalcForth 1.3)
\
\   UPDATE-CHECK ( -- ior )    what the newest release changed: U-VERSION
\                              (counted), U-NEW# files of U-BYTES bytes, U-KEEP#
\                              of them yours, to go beside as .new
\   UPDATE-INSTALL ( -- ior )  then fetch the release's apps zip and put them in
\   UPDATE-APPS ( -- ior )     both;  .UPDATES ( -- ) checks and says what it found
\   S" /calcforth-apps.zip" UPDATE-FROM-ZIP ( ior )   the same from a zip on the card
\   UNDO-UPDATE ( -- ior )     put back what the last update replaced
\   FIRMWARE-GET ( -- c-addr u ior )   the release's UF2 file for this PicoCalc,
\                              into the UF2 loader's folder (/pico2-apps)
\   url u path u sum u GET-URL ( ior )   any file into a file, resumed if it
\                              breaks off; sum is a SHA-256 in hex, or empty
\   U-ERROR$ ( ior -- c-addr u )   what went wrong, in words
\
\ Settings does all this under "Files and updates". A release says what it
\ holds in calcforth-manifest.txt: each file with its SHA-256 and size
\ (tools/release.py makes it). GitHub's certificates are checked against
\ apps/lib/roots.pem, unless you loaded your own with TLS-CA, or set
\ U-VERIFY false. The update keeps its own files in /forth/update.

REQUIRE apps/lib/util.fs
REQUIRE apps/lib/zip.fs
REQUIRE apps/lib/sha.fs
REQUIRE apps/lib/web.fs
DECIMAL

[UNDEFINED] HTTP-HEADER [IF]   \ no Wi-Fi: only what web.fs's FAKE-URL pretends to fetch
: HTTP-HEADER ( c-addr u -- )  2DROP ;
: HTTP-LENGTH ( -- n )  -1 ;
[THEN]
[UNDEFINED] TLS-CA? [IF]
: TLS-CA? ( -- flag )  TRUE ;
: TLS-CA-FILE ( c-addr u -- ior )  2DROP 0 ;
: TLS-CA-OFF ( -- ) ;
[THEN]

-1010 CONSTANT U-BAD-SUM   \ a file was not what its SHA-256 says: it was thrown away
-1011 CONSTANT U-NO-LIST   \ no manifest: not a release of CalcForth 1.3 or later
-1012 CONSTANT U-PARTLY    \ U-FAILED# files could not be put in
-1013 CONSTANT U-NO-UNDO   \ no update to undo
-1014 CONSTANT U-NO-UF2    \ the release has no UF2 file for this PicoCalc
-1015 CONSTANT U-STOPPED   \ stopped with Esc

CREATE U-SOURCE 200 ALLOT   \ where releases are: the URL their files are under
S" https://github.com/prstoetzer/CalcForth/releases/latest/download/" U-SOURCE PLACE
CREATE U-ROOT 100 ALLOT   0 U-ROOT C!   \ the card's top folder: empty for /
TRUE VALUE U-VERIFY                     \ check the servers' certificates
DEFER U-SHOW ( c-addr u done total -- )  \ how it goes: a file, so much of so much
: U-QUIET ( c-addr u done total -- )  2DROP 2DROP ;   ' U-QUIET IS U-SHOW
DEFER U-STOP? ( -- flag )   \ true stops a download or a check (Esc, say)
' FALSE IS U-STOP?

\ what UPDATE-CHECK found
CREATE U-VERSION 24 ALLOT   0 U-VERSION C!
0 VALUE U-NEW#   0 VALUE U-BYTES   0 VALUE U-KEEP#   0 VALUE U-FAILED#   0 VALUE U-FILES#
CREATE U-ZIP-SUM 66 ALLOT   0 VALUE U-ZIP-SIZE
CREATE U-UF2-SUM 66 ALLOT   0 VALUE U-UF2-SIZE

\ ---------------------------------------------------------------- paths
CREATE UP$ 256 ALLOT   CREATE UQ$ 256 ALLOT   CREATE UB$ 256 ALLOT   CREATE UT$ 256 ALLOT
CREATE UR$ 256 ALLOT   CREATE UM$ 256 ALLOT   CREATE UZ$ 256 ALLOT
CREATE UL$ 300 ALLOT   CREATE UO$ 300 ALLOT   \ a line of a list; of the old manifest
: ON-CARD ( c-addr u buf -- c-addr' u' )   \ a release's path (forth/apps/...) on the card
  >R  U-ROOT COUNT R@ PLACE  S" /" R@ +PLACE  R@ +PLACE  R> COUNT ;
: U-FILE ( c-addr u buf -- c-addr' u' )   \ a file of the update's own
  >R  U-ROOT COUNT R@ PLACE  S" /forth/update/" R@ +PLACE  R@ +PLACE  R> COUNT ;
: NAME-PART ( c-addr u -- c-addr' u' )   \ after the last /
  2DUP BEGIN DUP WHILE 2DUP + 1- C@ [CHAR] / <> WHILE 1- REPEAT THEN NIP /STRING ;
: PARENT ( c-addr u -- c-addr u' )  2DUP NAME-PART NIP - 1- 0 MAX ;   \ before the last /
: U-DIR ( c-addr u -- )  PARENT MAKE-DIR DROP ;   \ the folder a file goes in
: ZIP-PATH ( c-addr u -- c-addr' u' )   \ a release's path, as its apps zip names it
  2DUP S" forth/" PREFIX? IF 6 /STRING THEN ;
: BACKUP-PATH ( c-addr u -- c-addr' u' )   \ where a replaced file is kept
  S" backup/" UB$ U-FILE 2DROP  UB$ +PLACE  UB$ COUNT ;
: U-FOLDER ( -- )  S" backup" UQ$ U-FILE MAKE-DIR DROP ;   \ /forth/update/backup
: TOKEN>N ( c-addr u -- n )  0 0 2SWAP >NUMBER 2DROP D>S ;
: U-READ ( buf fid -- c-addr u flag )   \ the next line of a list
  >R DUP 298 R> READ-LINE IF 2DROP 0 FALSE THEN ;

\ a line written in UW$
CREATE UW$ 300 ALLOT   0 VALUE #UW
: W0 ( -- )  0 TO #UW ;
: W+ ( c-addr u -- )  300 #UW - MIN 0 MAX  DUP >R  UW$ #UW + SWAP MOVE  R> #UW + TO #UW ;
: WC+ ( char -- )  #UW 300 < IF UW$ #UW + C!  #UW 1+ TO #UW ELSE DROP THEN ;
: W> ( -- c-addr u )  UW$ #UW ;

\ ---------------------------------------------------------------- downloads
\ A file there already is taken to be the start of what the URL holds: only
\ the rest is asked for (an HTTP range). With a SHA-256 to check, a file
\ that is not what it should be is thrown away, and fetched again whole if
\ it was a resumed one.
CREATE GU-BUF 1024 ALLOT
: SUM-OK? ( path-a path-u sum-a sum-u -- ior )   \ is the file what its SHA-256 says?
  DUP 0= IF 2DROP 2DROP 0 EXIT THEN
  2>R 2DUP FILE-SHA256 ?DUP IF >R 2DROP 2DROP R> 2R> 2DROP EXIT THEN
  2R> COMPARE IF DELETE-FILE DROP U-BAD-SUM ELSE 2DROP 0 THEN ;
: (GET-URL) ( url-a url-u path-a path-u sum-a sum-u -- ior )
  {: ua uu pa pu sa su | f have h total n :}
  0 TO WEB-STATUS
  NET-READY? 0= IF -322 EXIT THEN
  pa pu U-DIR
  pa pu R/W BIN OPEN-FILE IF
    DROP  pa pu W/O BIN CREATE-FILE ?DUP IF NIP EXIT THEN TO f
  ELSE TO f  f FILE-SIZE DROP D>S TO have THEN
  have IF W0 S" Range: bytes=" W+ have N>$ W+ [CHAR] - WC+ W> HTTP-HEADER THEN
  ua uu HTTP-GET ?DUP IF NIP f CLOSE-FILE DROP  have 0= IF pa pu DELETE-FILE DROP THEN EXIT THEN TO h
  HTTP-STATUS DUP TO WEB-STATUS
  DUP 416 = IF DROP  h CLOSE-FILE DROP f CLOSE-FILE DROP  pa pu sa su SUM-OK? EXIT THEN   \ all here
  DUP 206 = IF DROP  have S>D f REPOSITION-FILE DROP
  ELSE 200 = IF 0 TO have  0 0 f REPOSITION-FILE DROP  0 0 f RESIZE-FILE DROP
  ELSE h CLOSE-FILE DROP f CLOSE-FILE DROP  have 0= IF pa pu DELETE-FILE DROP THEN
    HTTP-ERROR EXIT THEN THEN
  HTTP-LENGTH DUP 0< 0= IF have + THEN TO total     \ -1: it did not say
  BEGIN
    U-STOP? IF h CLOSE-FILE DROP f CLOSE-FILE DROP U-STOPPED EXIT THEN
    GU-BUF 1024 h READ-FILE ?DUP IF NIP h CLOSE-FILE DROP f CLOSE-FILE DROP EXIT THEN
    ?DUP WHILE TO n
    GU-BUF n f WRITE-FILE ?DUP IF h CLOSE-FILE DROP f CLOSE-FILE DROP EXIT THEN
    have n + TO have  pa pu NAME-PART have total U-SHOW
  REPEAT
  h CLOSE-FILE DROP  f CLOSE-FILE DROP
  pa pu sa su SUM-OK? ;
: GET-URL ( url-a url-u path-a path-u sum-a sum-u -- ior )
  {: ua uu pa pu sa su | again :}
  pa pu FILE-EXISTS? TO again
  ua uu pa pu sa su (GET-URL)
  DUP U-BAD-SUM = again AND IF DROP  ua uu pa pu sa su (GET-URL) THEN ;

\ GitHub's servers are checked against the roots in apps/lib/roots.pem while
\ the update fetches, unless some certificates were loaded already
0 VALUE U-CA-SET
: U-TLS ( -- ior )
  FALSE TO U-CA-SET
  U-VERIFY 0= TLS-CA? OR IF 0 EXIT THEN
  S" forth/apps/lib/roots.pem" UQ$ ON-CARD TLS-CA-FILE DUP 0= TO U-CA-SET ;
: U-TLS-DONE ( -- )  U-CA-SET IF TLS-CA-OFF  FALSE TO U-CA-SET THEN ;
: U-URL ( c-addr u -- c-addr' u' )  <URL U-SOURCE COUNT URL+ URL+ URL> ;   \ a file of the release

\ ---------------------------------------------------------------- what changed
CREATE U-KIND 4 ALLOT   CREATE U-SUM 66 ALLOT   0 VALUE U-SIZE   CREATE U-PATH 256 ALLOT
CREATE U-ACT 4 ALLOT
0 VALUE U-FID   0 VALUE U-TODO   0 VALUE U-UNDO   0 VALUE U-COUNT
: U-FIELDS ( c-addr u -- )   \ the rest of a FILE line: kind, SHA-256, size, path
  NEXT-TOKEN U-KIND 4 PLACE-MAX  NEXT-TOKEN U-SUM 66 PLACE-MAX
  NEXT-TOKEN TOKEN>N TO U-SIZE  TRIM U-PATH 256 PLACE-MAX ;
: OLD-SUM ( -- c-addr u )   \ U-PATH's SHA-256 in the manifest of what is installed, or empty
  S" forth/apps/MANIFEST.txt" UQ$ ON-CARD R/O OPEN-FILE IF DROP 0 0 EXIT THEN {: f :}
  BEGIN UO$ f U-READ WHILE
    TRIM NEXT-TOKEN S" FILE" COMPARE 0= IF
      NEXT-TOKEN 2DROP  NEXT-TOKEN UT$ 66 PLACE-MAX  NEXT-TOKEN 2DROP
      TRIM U-PATH COUNT COMPARE 0= IF f CLOSE-FILE DROP  UT$ COUNT EXIT THEN
    ELSE 2DROP THEN
  REPEAT 2DROP  f CLOSE-FILE DROP  0 0 ;
: TODO+ ( char -- )   \ P puts the file in, B puts it beside as name.new
  W0 WC+ BL WC+ U-SUM COUNT W+ BL WC+ U-SIZE N>$ W+ BL WC+ U-PATH COUNT W+
  W> U-TODO WRITE-LINE DROP
  U-NEW# 1+ TO U-NEW#  U-BYTES U-SIZE + TO U-BYTES ;
: NEW-THERE? ( -- flag )   \ is name.new beside it already, as the release has it?
  U-PATH COUNT UR$ PLACE  S" .new" UR$ +PLACE  UR$ COUNT UT$ ON-CARD
  2DUP FILE-EXISTS? 0= IF 2DROP FALSE EXIT THEN
  FILE-SHA256 IF 2DROP FALSE EXIT THEN  U-SUM COUNT COMPARE 0= ;
: U-CONSIDER ( -- )   \ a FILE line's file: in, beside, or as it is?
  U-PATH COUNT UP$ ON-CARD 2DUP FILE-EXISTS? 0= IF 2DROP [CHAR] P TODO+ EXIT THEN
  FILE-SHA256 IF 2DROP [CHAR] P TODO+ EXIT THEN
  U-SUM COUNT COMPARE 0= IF EXIT THEN                       \ the same already
  U-KIND COUNT S" U" COMPARE IF [CHAR] P TODO+ EXIT THEN
  OLD-SUM SHA-HEX 64 COMPARE 0= IF [CHAR] P TODO+ EXIT THEN   \ not changed since it was put in
  NEW-THERE? IF EXIT THEN
  [CHAR] B TODO+  U-KEEP# 1+ TO U-KEEP# ;
: U-ENTRY ( c-addr u -- )   \ a line of a manifest
  TRIM NEXT-TOKEN
  2DUP S" VERSION" COMPARE 0= IF 2DROP TRIM U-VERSION 24 PLACE-MAX EXIT THEN
  2DUP S" ZIP" COMPARE 0= IF 2DROP  NEXT-TOKEN U-ZIP-SUM 66 PLACE-MAX
    NEXT-TOKEN TOKEN>N TO U-ZIP-SIZE  2DROP EXIT THEN
  2DUP S" UF2" COMPARE 0= IF 2DROP  NEXT-TOKEN UT$ 66 PLACE-MAX  NEXT-TOKEN TOKEN>N >R
    TRIM FIRMWARE$ COMPARE IF R> DROP EXIT THEN
    UT$ COUNT U-UF2-SUM 66 PLACE-MAX  R> TO U-UF2-SIZE EXIT THEN
  S" FILE" COMPARE IF 2DROP EXIT THEN
  U-FIELDS  U-FILES# 1+ TO U-FILES#
  U-PATH COUNT NAME-PART U-FILES# U-COUNT U-SHOW  U-CONSIDER ;
: U-PLAN ( c-addr u -- ior )   \ from a manifest: what to put in, into todo.txt
  0 TO U-NEW#  0 TO U-BYTES  0 TO U-KEEP#  0 TO U-FILES#  0 TO U-COUNT
  0 U-VERSION C!  0 U-ZIP-SUM C!  0 TO U-ZIP-SIZE  0 U-UF2-SUM C!  0 TO U-UF2-SIZE
  R/O OPEN-FILE ?DUP IF NIP EXIT THEN TO U-FID
  UL$ U-FID U-READ 0= >R  S" CALCFORTH-MANIFEST" PREFIX? 0= R> OR
  IF U-FID CLOSE-FILE DROP U-NO-LIST EXIT THEN
  BEGIN UL$ U-FID U-READ WHILE  S" FILE " PREFIX? IF U-COUNT 1+ TO U-COUNT THEN  REPEAT 2DROP
  0 0 U-FID REPOSITION-FILE DROP
  S" todo.txt" UQ$ U-FILE W/O CREATE-FILE ?DUP IF NIP U-FID CLOSE-FILE DROP EXIT THEN TO U-TODO
  BEGIN UL$ U-FID U-READ WHILE
    U-STOP? IF 2DROP U-TODO CLOSE-FILE DROP U-FID CLOSE-FILE DROP  0 TO U-NEW#  U-STOPPED EXIT THEN
    U-ENTRY
  REPEAT 2DROP
  U-TODO CLOSE-FILE DROP  U-FID CLOSE-FILE DROP  0 ;

\ ---------------------------------------------------------------- putting them in
0 VALUE U-IDX   0 VALUE U-POS   \ where U-FIND looks next in the zip's directory
: U-FIND ( c-addr u -- flag )   \ a file in the zip, looking on from the last one found
  ZIP-WANT 256 PLACE-MAX
  ZIP-ENTRIES 0 ?DO
    U-IDX ZIP-ENTRIES < 0= IF 0 TO U-IDX  ZIP-DIR TO U-POS THEN
    U-POS ZIP-AT! IF FALSE UNLOOP EXIT THEN
    ZIP-ENTRY IF FALSE UNLOOP EXIT THEN
    U-IDX 1+ TO U-IDX  ZIP-FID FILE-POSITION DROP D>S TO U-POS
    ZIP-NAME COUNT ZIP-SAME? IF TRUE UNLOOP EXIT THEN
  LOOP FALSE ;
: UNDO+ ( char c-addr u -- )   \ R path: back from the backup; D path: delete it
  ROT W0 WC+ BL WC+ W+  W> U-UNDO WRITE-LINE DROP  U-UNDO FLUSH-FILE DROP ;
: U-FAIL ( -- )  U-FAILED# 1+ TO U-FAILED# ;
: U-ACTION ( -- char )  U-ACT 1+ C@ ;
: TODO-FIELDS ( c-addr u -- )   \ a line of todo.txt
  TRIM NEXT-TOKEN U-ACT 4 PLACE-MAX  NEXT-TOKEN U-SUM 66 PLACE-MAX
  NEXT-TOKEN TOKEN>N TO U-SIZE  TRIM U-PATH 256 PLACE-MAX ;
: U-PUT ( -- )   \ the file of a todo line, out of the zip and checked; the old one kept
  U-PATH COUNT ZIP-PATH U-FIND 0= IF U-FAIL EXIT THEN
  U-PATH COUNT UP$ ON-CARD U-DIR
  U-PATH COUNT UR$ PLACE  U-ACTION [CHAR] B = IF S" .new" ELSE S" .tmp" THEN UR$ +PLACE
  UR$ COUNT UT$ ON-CARD ZIP-EXTRACT IF UT$ COUNT DELETE-FILE DROP U-FAIL EXIT THEN
  UT$ COUNT U-SUM COUNT SUM-OK? IF U-FAIL EXIT THEN          \ thrown away
  U-ACTION [CHAR] B = IF [CHAR] D UR$ COUNT UNDO+ EXIT THEN
  UP$ COUNT FILE-EXISTS? IF
    U-PATH COUNT BACKUP-PATH 2DUP U-DIR 2DUP DELETE-FILE DROP
    UP$ COUNT 2SWAP RENAME-FILE IF UT$ COUNT DELETE-FILE DROP U-FAIL EXIT THEN
    [CHAR] R U-PATH COUNT UNDO+
  ELSE [CHAR] D U-PATH COUNT UNDO+ THEN
  UT$ COUNT UP$ COUNT RENAME-FILE IF U-FAIL THEN ;
: U-FORGET ( -- )   \ the last update's backups go: a new update's take their place
  S" undo.txt" UQ$ U-FILE R/O OPEN-FILE IF DROP EXIT THEN TO U-FID
  BEGIN UL$ U-FID U-READ WHILE
    TRIM NEXT-TOKEN S" R" COMPARE 0= IF TRIM BACKUP-PATH DELETE-FILE DROP ELSE 2DROP THEN
  REPEAT 2DROP  U-FID CLOSE-FILE DROP  S" undo.txt" UQ$ U-FILE DELETE-FILE DROP ;
: U-MANIFEST ( -- )   \ the zip's own list goes in last: it says what is installed
  S" P" U-ACT 4 PLACE-MAX  0 U-SUM C!  S" forth/apps/MANIFEST.txt" U-PATH 256 PLACE-MAX  U-PUT ;
: U-APPLY ( c-addr u -- ior )   \ the files in todo.txt, from a release's apps zip
  U-NEW# 0= IF 2DROP 0 EXIT THEN
  ZIP-OPEN ?DUP IF EXIT THEN
  0 TO U-IDX  ZIP-DIR TO U-POS  0 TO U-FAILED#  U-FOLDER  U-FORGET
  S" undo.txt" UQ$ U-FILE W/O CREATE-FILE ?DUP IF NIP ZIP-CLOSE EXIT THEN TO U-UNDO
  S" todo.txt" UQ$ U-FILE R/O OPEN-FILE ?DUP IF NIP U-UNDO CLOSE-FILE DROP ZIP-CLOSE EXIT THEN TO U-FID
  0 BEGIN UL$ U-FID U-READ WHILE
    TODO-FIELDS 1+  U-PATH COUNT NAME-PART 2 PICK U-NEW# U-SHOW  U-PUT
  REPEAT 2DROP DROP
  U-FID CLOSE-FILE DROP  U-MANIFEST
  U-UNDO CLOSE-FILE DROP  ZIP-CLOSE
  S" todo.txt" UQ$ U-FILE DELETE-FILE DROP  0 TO U-NEW#
  U-FAILED# IF U-PARTLY ELSE 0 THEN ;

\ ---------------------------------------------------------------- the words to use
: UPDATE-CHECK ( -- ior )   \ fetch the newest release's manifest and see what changed
  U-FOLDER  U-TLS ?DUP IF EXIT THEN
  S" manifest.txt" UM$ U-FILE 2DUP DELETE-FILE DROP
  S" calcforth-manifest.txt" U-URL 2SWAP 0 0 GET-URL  U-TLS-DONE
  ?DUP IF DUP HTTP-ERROR = WEB-STATUS 404 = AND IF DROP U-NO-LIST THEN EXIT THEN
  UM$ COUNT U-PLAN ;
: ZIP-FILE ( -- c-addr u )   \ where the release's zip goes while it comes, named by its SHA-256
  S" apps-" UZ$ U-FILE 2DROP  U-ZIP-SUM 1+ 8 UZ$ +PLACE  S" .zip" UZ$ +PLACE  UZ$ COUNT ;
: UPDATE-INSTALL ( -- ior )   \ after UPDATE-CHECK: fetch the zip, put in what changed
  U-NEW# 0= IF 0 EXIT THEN
  U-ZIP-SUM C@ 0= IF U-NO-LIST EXIT THEN
  U-TLS ?DUP IF EXIT THEN
  S" calcforth-apps.zip" U-URL ZIP-FILE U-ZIP-SUM COUNT GET-URL  U-TLS-DONE  ?DUP IF EXIT THEN
  ZIP-FILE U-APPLY  DUP 0= IF ZIP-FILE DELETE-FILE DROP THEN ;   \ kept for another try
: UPDATE-APPS ( -- ior )  UPDATE-CHECK ?DUP IF EXIT THEN  UPDATE-INSTALL ;
: UPDATE-FROM-ZIP ( c-addr u -- ior )   \ from a release's apps zip on the card
  UZ$ PLACE  U-FOLDER
  UZ$ COUNT ZIP-OPEN ?DUP IF EXIT THEN
  S" apps/MANIFEST.txt" ZIP-FIND 0= IF ZIP-CLOSE U-NO-LIST EXIT THEN
  S" manifest.txt" UM$ U-FILE ZIP-EXTRACT  ZIP-CLOSE  ?DUP IF EXIT THEN
  UM$ COUNT U-PLAN ?DUP IF EXIT THEN
  UZ$ COUNT U-APPLY ;
: UNDO-UPDATE ( -- ior )   \ put back the files the last update replaced
  S" undo.txt" UQ$ U-FILE R/O OPEN-FILE IF DROP U-NO-UNDO EXIT THEN TO U-FID
  BEGIN UL$ U-FID U-READ WHILE
    TRIM NEXT-TOKEN 2SWAP TRIM 2DUP U-PATH 256 PLACE-MAX  UP$ ON-CARD 2DROP
    S" R" COMPARE 0= IF   \ only if the old one is there to put back
      U-PATH COUNT BACKUP-PATH FILE-EXISTS? IF
        UP$ COUNT DELETE-FILE DROP  U-PATH COUNT BACKUP-PATH UP$ COUNT RENAME-FILE DROP THEN
    ELSE UP$ COUNT DELETE-FILE DROP THEN
    U-PATH COUNT NAME-PART 0 0 U-SHOW
  REPEAT 2DROP  U-FID CLOSE-FILE DROP
  S" undo.txt" UQ$ U-FILE DELETE-FILE DROP  0 ;
: UNDO? ( -- flag )  S" undo.txt" UQ$ U-FILE FILE-EXISTS? ;   \ is there an update to undo?

\ the firmware: a release's UF2 file for this PicoCalc, where the UF2 loader
\ on the card looks (/pico1-apps for a Pico, /pico2-apps for a Pico 2)
: UF2-PATH ( -- c-addr u )
  FIRMWARE$ S" calcforth-pico2" PREFIX? IF S" pico2-apps/" ELSE S" pico1-apps/" THEN UR$ PLACE
  FIRMWARE$ UR$ +PLACE  UR$ COUNT UB$ ON-CARD ;
: FIRMWARE-GET ( -- c-addr u ior )
  U-UF2-SUM C@ 0= IF UF2-PATH U-NO-UF2 EXIT THEN
  U-TLS ?DUP IF UF2-PATH ROT EXIT THEN
  UF2-PATH 2DUP U-DIR  FIRMWARE$ U-URL 2SWAP U-UF2-SUM COUNT GET-URL  U-TLS-DONE
  UF2-PATH ROT ;
: VNUM ( c-addr u -- c-addr' u' n )  0 0 2SWAP >NUMBER 2SWAP D>S >R  DUP IF 1 /STRING THEN  R> ;
: VERSION< ( c-addr1 u1 c-addr2 u2 -- flag )   \ is the first version (1.2.6) older?
  {: a u b v | x y :}
  3 0 DO
    a u VNUM TO x TO u TO a   b v VNUM TO y TO v TO b
    x y <> IF x y < UNLOOP EXIT THEN
  LOOP FALSE ;
: FIRMWARE-OLD? ( -- flag )   \ after UPDATE-CHECK: is the release's firmware newer?
  U-VERSION C@ 0<> VERSION$ U-VERSION COUNT VERSION< AND ;

: U-ERROR$ ( ior -- c-addr u )   \ what went wrong, in words
  CASE
    U-BAD-SUM OF S" A file came damaged (its SHA-256 was wrong): try again" ENDOF
    U-NO-LIST OF S" No list of files: that is not a CalcForth 1.3 (or later) release" ENDOF
    U-PARTLY OF S" Some files could not be put in: is the card full?" ENDOF
    U-NO-UNDO OF S" There is no update to undo" ENDOF
    U-NO-UF2 OF S" The release has no firmware for this PicoCalc" ENDOF
    U-STOPPED OF S" Stopped" ENDOF
    -316 OF S" GitHub's certificate could not be checked: is the clock set?" ENDOF
    DUP WEB-ERROR$ ROT
  ENDCASE ;
: .UPDATES ( -- )   \ check, and say what the newest release changed
  UPDATE-CHECK ?DUP IF U-ERROR$ TYPE CR EXIT THEN
  ." CalcForth " U-VERSION COUNT TYPE ." : "
  U-NEW# 0= IF ." the apps are up to date" ELSE
    U-NEW# . ." files to put in, " U-BYTES 1023 + 1024 / . ." KB"
    U-KEEP# IF ." ; " U-KEEP# . ." of yours kept, the new beside as .new" THEN
    ."  -- UPDATE-INSTALL puts them in" THEN CR
  FIRMWARE-OLD? IF ." The firmware is newer than yours (" VERSION$ TYPE
    ." ): FIRMWARE-GET fetches it" CR THEN ;
