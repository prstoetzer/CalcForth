\ sftp.fs -- SFTP: files on another computer, over SSH, as OpenSSH's sftp
\ fetches and sends them; on a Pico 2 W (CalcForth 1.3: SSH-SUBSYSTEM).
\ CalcForth apps library.   REQUIRE apps/lib/sftp.fs
\
\   S" 10.0.0.5" 22 SFTP-CONNECT THROW  SFTP-KEY TYPE    \ check the host key!
\   S" my password" S" paul" SFTP-LOGIN THROW
\   S" notes.txt" S" /notes.txt" SFTP-GET THROW          \ remote, then local
\   S" /forth/x.fs" S" x.fs" SFTP-PUT THROW              \ local, then remote
\   S" ." ' SHOW SFTP-LIST THROW      \ SHOW ( c-addr u size dir? -- ) for each
\   SFTP-CLOSE
\
\ Remote paths without a / at the start are in the login's home folder.
\ Also: SFTP-RM SFTP-MKDIR SFTP-RMDIR ( c-addr u -- ior ), SFTP-RENAME
\ ( old u new u -- ior ), SFTP-STAT ( c-addr u -- size dir? ior ) and
\ SFTP-REALPATH ( c-addr u -- c-addr' u' ior ), the full path of one.
\ An ior of SFTP-ERROR means the server refused: SFTP-STATUS has its
\ reason (2 no such file, 3 not allowed, 4 failed) and SFTP-STATUS$ says it.
\ SFTP-SHOW ( c-addr u done total -- ) is told how a fetch or a send goes,
\ and SFTP-STOP? can stop one (Esc, say). The word given to SFTP-LIST runs
\ while the reply is being read, so it must not use the SFTP words itself.

REQUIRE apps/lib/util.fs
DECIMAL

[UNDEFINED] SSH-OPEN [IF]   \ no Wi-Fi here: every connection fails with -322
: SSH-OPEN ( c-addr u port -- fileid ior )  DROP 2DROP 0 -322 ;
: SSH-HOST-KEY ( fileid -- c-addr u )  DROP S" " ;
: SSH-LOGIN ( pass u user u fileid -- ior )  DROP 2DROP 2DROP -322 ;
: SSH-SUBSYSTEM ( c-addr u fileid -- ior )  DROP 2DROP -322 ;
[THEN]

-1020 CONSTANT SFTP-ERROR    \ the server refused: SFTP-STATUS says why
-1021 CONSTANT SFTP-BROKEN   \ an answer that is not SFTP
0 VALUE SFTP-FID   0 VALUE SFTP-STATUS   0 VALUE RID
32 1024 * 1024 + CONSTANT /RB   0 VALUE RB   0 VALUE #RB   0 VALUE RP
CREATE SB 4400 ALLOT   0 VALUE #SB
CREATE FH 260 ALLOT   CREATE RPATH 260 ALLOT
DEFER SFTP-SHOW ( c-addr u done total -- )   :NONAME 2DROP 2DROP ; IS SFTP-SHOW
DEFER SFTP-STOP? ( -- flag )   ' FALSE IS SFTP-STOP?

\ ---------------------------------------------------------------- packets
1 CELLS 8 = [IF] : HI-LO ( hi lo -- u )  SWAP 32 LSHIFT OR ;  : >HI-LO ( u -- hi lo )  DUP 32 RSHIFT SWAP ;
[ELSE] : HI-LO ( hi lo -- u )  NIP ;  : >HI-LO ( u -- hi lo )  0 SWAP ; [THEN]
: B-C ( char -- )  SB #SB + C!  #SB 1+ TO #SB ;
: B-U32 ( u -- )  DUP 24 RSHIFT B-C  DUP 16 RSHIFT B-C  DUP 8 RSHIFT B-C  B-C ;
: B-U64 ( u -- )  >HI-LO SWAP B-U32 B-U32 ;
: B-STR ( c-addr u -- )  4000 MIN DUP B-U32  SB #SB + SWAP DUP >R MOVE  R> #SB + TO #SB ;
: B-START ( type -- )  4 TO #SB  B-C  RID 1+ TO RID  RID B-U32 ;   \ a request
: B-SEND ( -- ior )   \ its length first
  #SB 4 - {: n :}  n 24 RSHIFT SB C!  n 16 RSHIFT SB 1+ C!  n 8 RSHIFT SB 2 + C!  n SB 3 + C!
  SB #SB SFTP-FID WRITE-FILE ;
: GET-BYTES ( addr n -- ior )   \ exactly n bytes from the connection
  BEGIN DUP 0> WHILE
    2DUP SFTP-FID READ-FILE ?DUP IF NIP NIP NIP EXIT THEN
    ?DUP 0= IF 2DROP -323 EXIT THEN  /STRING
  REPEAT 2DROP 0 ;
: BE@ ( addr -- u )  DUP C@ 24 LSHIFT OVER 1+ C@ 16 LSHIFT OR OVER 2 + C@ 8 LSHIFT OR SWAP 3 + C@ OR ;
: R-C ( -- char )  RP #RB < IF RB RP + C@ ELSE 0 THEN  RP 1+ TO RP ;
: R-U32 ( -- u )  RP 4 + #RB > IF #RB TO RP 0 EXIT THEN  RB RP + BE@  RP 4 + TO RP ;
: R-U64 ( -- u )  R-U32 R-U32 HI-LO ;
: R-STR ( -- c-addr u )  R-U32 #RB RP - MIN 0 MAX  RB RP + SWAP  DUP RP + TO RP ;
: GET-REPLY ( -- type ior )   \ the next answer, into RB; its id must be the request's
  RB 4 GET-BYTES ?DUP IF 0 SWAP EXIT THEN
  RB BE@ DUP 5 < OVER /RB > OR IF DROP 0 SFTP-BROKEN EXIT THEN TO #RB
  RB #RB GET-BYTES ?DUP IF 0 SWAP EXIT THEN
  0 TO RP  R-C  R-U32 RID <> IF DROP 0 SFTP-BROKEN EXIT THEN  0 ;
: ?STATUS ( type ior -- ior )   \ a STATUS answer: 0 if all went well
  ?DUP IF NIP EXIT THEN
  101 <> IF SFTP-BROKEN EXIT THEN
  R-U32 DUP TO SFTP-STATUS IF SFTP-ERROR ELSE 0 THEN ;
: ASK ( -- type ior )  B-SEND ?DUP IF 0 SWAP EXIT THEN  GET-REPLY ;
: ASK-STATUS ( -- ior )  ASK ?STATUS ;
: ASK-HANDLE ( -- ior )   \ an answer with a handle, into FH
  ASK ?DUP IF NIP EXIT THEN
  DUP 102 = IF DROP R-STR FH 260 PLACE-MAX 0 EXIT THEN  0 ?STATUS ;
: CLOSE-HANDLE ( -- ior )  4 B-START FH COUNT B-STR ASK-STATUS ;
: ATTRS ( -- size dir? )   \ the attributes in an answer
  {: | size perm f :}  R-U32 TO f
  f 1 AND IF R-U64 TO size THEN
  f 2 AND IF R-U32 DROP R-U32 DROP THEN
  f 4 AND IF R-U32 TO perm THEN
  f 8 AND IF R-U32 DROP R-U32 DROP THEN
  f $80000000 AND IF R-U32 0 ?DO R-STR 2DROP R-STR 2DROP LOOP THEN
  size  perm $F000 AND $4000 = ;

\ ---------------------------------------------------------------- the words
: SFTP-STATUS$ ( -- c-addr u )
  SFTP-STATUS CASE
    1 OF S" the end of the file" ENDOF  2 OF S" no such file or folder" ENDOF
    3 OF S" not allowed" ENDOF  4 OF S" it failed (is it there already, or not empty?)" ENDOF
    8 OF S" the server cannot do that" ENDOF
    S" refused" ROT
  ENDCASE ;
: SFTP-CLOSE ( -- )
  SFTP-FID IF SFTP-FID CLOSE-FILE DROP 0 TO SFTP-FID THEN
  RB IF RB FREE DROP 0 TO RB THEN ;
: SFTP-CONNECT ( c-addr u port -- ior )   \ then check SFTP-KEY, then SFTP-LOGIN
  SFTP-CLOSE  SSH-OPEN ?DUP IF NIP EXIT THEN TO SFTP-FID
  /RB ALLOCATE IF DROP SFTP-CLOSE -59 EXIT THEN TO RB  0 ;
: SFTP-KEY ( -- c-addr u )  SFTP-FID SSH-HOST-KEY ;   \ "ssh-ed25519 SHA256:..."
: SFTP-LOGIN ( pass u user u -- ior )   \ -341: refused (try again)
  SFTP-FID SSH-LOGIN ?DUP IF EXIT THEN
  S" sftp" SFTP-FID SSH-SUBSYSTEM ?DUP IF EXIT THEN
  4 TO #SB  1 B-C  3 B-U32  B-SEND ?DUP IF EXIT THEN   \ INIT, version 3
  RB 4 GET-BYTES ?DUP IF EXIT THEN
  RB BE@ DUP 5 < OVER /RB > OR IF DROP SFTP-BROKEN EXIT THEN TO #RB
  RB #RB GET-BYTES ?DUP IF EXIT THEN
  RB C@ 2 = IF 0 ELSE SFTP-BROKEN THEN ;
: SFTP-REALPATH ( c-addr u -- c-addr' u' ior )   \ "." is the home folder
  0 RPATH C!  16 B-START B-STR  ASK ?DUP IF NIP RPATH 0 ROT EXIT THEN
  DUP 104 = IF DROP R-U32 IF R-STR RPATH 260 PLACE-MAX THEN RPATH COUNT 0 EXIT THEN
  0 ?STATUS RPATH 0 ROT ;
: SFTP-STAT ( c-addr u -- size dir? ior )
  17 B-START B-STR  ASK ?DUP IF NIP 0 0 ROT EXIT THEN
  DUP 105 = IF DROP ATTRS 0 EXIT THEN  0 ?STATUS 0 0 ROT ;
: SFTP-RM ( c-addr u -- ior )  13 B-START B-STR ASK-STATUS ;
: SFTP-MKDIR ( c-addr u -- ior )  14 B-START B-STR 0 B-U32 ASK-STATUS ;
: SFTP-RMDIR ( c-addr u -- ior )  15 B-START B-STR ASK-STATUS ;
: SFTP-RENAME ( old u new u -- ior )  2SWAP 18 B-START B-STR B-STR ASK-STATUS ;

\ a folder: xt ( c-addr u size dir? -- ) for each name in it but . and ..
: DOTS? ( c-addr u -- flag )  2DUP S" ." COMPARE 0= >R S" .." COMPARE 0= R> OR ;
: SFTP-LIST ( c-addr u xt -- ior )
  {: xt :}
  11 B-START B-STR  ASK-HANDLE ?DUP IF EXIT THEN
  BEGIN
    12 B-START FH COUNT B-STR  ASK ?DUP IF NIP CLOSE-HANDLE DROP EXIT THEN
    DUP 104 = WHILE DROP
    R-U32 0 ?DO
      R-STR R-STR 2DROP ATTRS 2SWAP 2DUP DOTS? IF 2DROP 2DROP ELSE 2SWAP xt EXECUTE THEN
    LOOP
  REPEAT
  0 ?STATUS  SFTP-STATUS 1 = IF DROP 0 THEN   \ the end of the folder
  CLOSE-HANDLE DROP ;

\ fetching and sending, 4 KB a request
CREATE XFER-BUF 4096 ALLOT
: SFTP-GET ( remote u local u -- ior )
  {: ra ru la lu | f off total :}
  ra ru SFTP-STAT ?DUP IF NIP NIP EXIT THEN DROP TO total
  la lu W/O BIN CREATE-FILE ?DUP IF NIP EXIT THEN TO f
  3 B-START ra ru B-STR 1 B-U32 0 B-U32  ASK-HANDLE ?DUP IF f CLOSE-FILE DROP EXIT THEN
  BEGIN
    SFTP-STOP? IF CLOSE-HANDLE DROP f CLOSE-FILE DROP -28 EXIT THEN
    5 B-START FH COUNT B-STR off B-U64 4096 B-U32
    ASK ?DUP IF NIP CLOSE-HANDLE DROP f CLOSE-FILE DROP EXIT THEN
    DUP 103 = WHILE DROP
    R-STR DUP off + TO off  f WRITE-FILE ?DUP IF CLOSE-HANDLE DROP f CLOSE-FILE DROP EXIT THEN
    la lu off total SFTP-SHOW
  REPEAT
  0 ?STATUS  SFTP-STATUS 1 = IF DROP 0 THEN
  CLOSE-HANDLE DROP  f CLOSE-FILE OR ;
: SFTP-PUT ( local u remote u -- ior )
  {: la lu ra ru | f off total n :}
  la lu R/O BIN OPEN-FILE ?DUP IF NIP EXIT THEN TO f
  f FILE-SIZE DROP D>S TO total
  3 B-START ra ru B-STR 2 8 OR 16 OR B-U32 0 B-U32  ASK-HANDLE ?DUP IF f CLOSE-FILE DROP EXIT THEN
  BEGIN
    SFTP-STOP? IF CLOSE-HANDLE DROP f CLOSE-FILE DROP -28 EXIT THEN
    XFER-BUF 4000 f READ-FILE ?DUP IF NIP CLOSE-HANDLE DROP f CLOSE-FILE DROP EXIT THEN
    ?DUP WHILE TO n
    6 B-START FH COUNT B-STR off B-U64 XFER-BUF n B-STR
    ASK-STATUS ?DUP IF CLOSE-HANDLE DROP f CLOSE-FILE DROP EXIT THEN
    off n + TO off  ra ru off total SFTP-SHOW
  REPEAT
  f CLOSE-FILE DROP  CLOSE-HANDLE ;
