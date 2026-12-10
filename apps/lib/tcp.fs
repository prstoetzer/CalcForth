\ tcp.fs -- talking to a server a line at a time over TCP, as a DX cluster,
\ APRS-IS and gopher do, on a Pico 2 W. TCP-LINE? gives a line when a whole
\ one has come, without waiting, so a program can watch the keys too.
\ CalcForth apps library.   REQUIRE apps/lib/tcp.fs
\
\   S" ve7cc.net" 23 TCP-OPEN ?DUP IF WEB-ERROR$ TYPE EXIT THEN
\   BEGIN TCP-LINE? IF TYPE CR THEN  KEY? UNTIL  TCP-CLOSE
\
\ Telnet's option bytes are left out, and so are carriage returns. A line
\ that stops without ending (a prompt such as "login: ") is given when
\ nothing more has come for a second and a half; TCP-PROMPT? is then true.
\ On the computer, FAKE-TCP makes a host read a file instead, all at once,
\ and the last line sent is kept in TCP-SENT.

REQUIRE apps/lib/util.fs
REQUIRE apps/lib/web.fs
DECIMAL

[UNDEFINED] TCP-CONNECT [IF]
CREATE TCP-FAKES 640 ALLOT   0 VALUE #TCP-FAKES       \ 8 of: a host of 31, a file of 47
: FAKE-TCP ( host-addr u file-addr u -- )
  #TCP-FAKES 8 < 0= IF 2DROP 2DROP EXIT THEN
  TCP-FAKES #TCP-FAKES 80 * + DUP >R 32 + 48 PLACE-MAX  R> 32 PLACE-MAX  #TCP-FAKES 1+ TO #TCP-FAKES ;
: TCP-CONNECT ( c-addr u port -- fileid ior )
  DROP #TCP-FAKES 0 ?DO
    2DUP TCP-FAKES I 80 * + COUNT COMPARE 0= IF
      2DROP TCP-FAKES I 80 * + 32 + COUNT R/O OPEN-FILE IF DROP 0 -312 ELSE 0 THEN UNLOOP EXIT THEN
  LOOP 2DROP 0 -311 ;
: SOCKET-AVAILABLE ( fileid -- n )   \ what is left of the file, or -1 at its end
  DUP FILE-SIZE DROP D>S  SWAP FILE-POSITION DROP D>S -  DUP 0= IF DROP -1 THEN ;
: SOCKET-TIMEOUT ( ms fileid -- )  2DROP ;
TRUE CONSTANT TCP-FAKE?
[ELSE]
FALSE CONSTANT TCP-FAKE?
[THEN]

0 VALUE SOCK              \ the connection, or 0
1024 CONSTANT /TCP-IN
CREATE TCP-IN /TCP-IN ALLOT   0 VALUE #TCP-IN     \ what has come and is not yet a line
CREATE TCP-LN /TCP-IN ALLOT                       \ the line given
CREATE TCP-RAW 256 ALLOT
CREATE TCP-SENT 130 ALLOT   0 TCP-SENT C!
0 VALUE TCP-STATE   0 VALUE TCP-HEARD   0 VALUE TCP-PROMPT?   0 VALUE TCP-ENDED?

: TCP-OPEN ( host-addr u port -- ior )   \ connect
  TCP-FAKE? 0= IF NET-READY? 0= IF DROP 2DROP -322 EXIT THEN THEN
  TCP-CONNECT ?DUP IF NIP EXIT THEN TO SOCK
  0 TO #TCP-IN  0 TO TCP-STATE  FALSE TO TCP-ENDED?  TICKS TO TCP-HEARD
  TCP-FAKE? 0= IF 20000 SOCK SOCKET-TIMEOUT THEN  0 ;
: TCP-CLOSE ( -- )  SOCK IF SOCK CLOSE-FILE DROP 0 TO SOCK THEN ;
: TCP-OPEN? ( -- flag )  SOCK 0<> TCP-ENDED? 0= AND ;

CREATE CRLF$ 13 C, 10 C,
: TCP-SEND ( c-addr u -- ior )   \ a line, with CR LF after it
  SOCK 0= IF 2DROP -323 EXIT THEN
  TCP-FAKE? IF TCP-SENT 130 PLACE-MAX 0 EXIT THEN
  SOCK WRITE-FILE ?DUP IF EXIT THEN  CRLF$ 2 SOCK WRITE-FILE ;

: TCP-BYTE ( char -- )   \ keep a byte that came, leaving out telnet's commands
  TCP-STATE CASE
    1 OF DUP 251 255 WITHIN IF 2 ELSE 0 THEN TO TCP-STATE DROP EXIT ENDOF
    2 OF 0 TO TCP-STATE DROP EXIT ENDOF
  ENDCASE
  DUP 255 = IF DROP 1 TO TCP-STATE EXIT THEN
  DUP 13 = OVER 0= OR OVER 7 = OR IF DROP EXIT THEN
  #TCP-IN /TCP-IN < IF TCP-IN #TCP-IN + C!  #TCP-IN 1+ TO #TCP-IN ELSE DROP THEN ;
: TCP-FILL ( -- )   \ take in what has come, without waiting
  SOCK 0= TCP-ENDED? OR IF EXIT THEN
  SOCK SOCKET-AVAILABLE DUP 0< IF DROP TRUE TO TCP-ENDED? EXIT THEN
  256 MIN ?DUP 0= IF EXIT THEN
  TCP-RAW SWAP SOCK READ-FILE IF DROP TRUE TO TCP-ENDED? EXIT THEN
  TCP-RAW SWAP BOUNDS ?DO I C@ TCP-BYTE LOOP  TICKS TO TCP-HEARD ;
: GIVE ( n skip -- c-addr u )   \ the first n bytes as the line; skip more after them
  OVER >R  OVER TCP-IN TCP-LN ROT MOVE
  + #TCP-IN MIN  DUP >R TCP-IN +  TCP-IN #TCP-IN R@ - MOVE  #TCP-IN R> - TO #TCP-IN
  TCP-LN R> ;
: TCP-LINE? ( -- c-addr u true | false )   \ a line, if a whole one has come
  FALSE TO TCP-PROMPT?
  #TCP-IN 0 ?DO TCP-IN I + C@ 10 = IF I 1 GIVE TRUE UNLOOP EXIT THEN LOOP
  TCP-FILL
  #TCP-IN 0 ?DO TCP-IN I + C@ 10 = IF I 1 GIVE TRUE UNLOOP EXIT THEN LOOP
  #TCP-IN /TCP-IN = IF #TCP-IN 0 GIVE TRUE EXIT THEN
  #TCP-IN IF TICKS TCP-HEARD - 1500 > TCP-ENDED? OR IF
    TRUE TO TCP-PROMPT?  #TCP-IN 0 GIVE TRUE EXIT THEN THEN
  FALSE ;
: TCP-WAIT-LINE ( ms -- c-addr u true | false )   \ the next line, waiting up to ms
  TICKS + BEGIN
    TCP-LINE? IF ROT DROP TRUE EXIT THEN
    DUP TICKS - 0< TCP-OPEN? 0= OR IF DROP FALSE EXIT THEN  10 MS
  AGAIN ;
