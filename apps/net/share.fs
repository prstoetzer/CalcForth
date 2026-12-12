\ share.fs -- Share files: the SD card in a web browser on the same Wi-Fi
\ network, to take files off the PicoCalc and to put files on it; the same
\ for programs, such as curl or tools/picocalc.py; and over SFTP, for sftp,
\ scp, FileZilla and WinSCP. A Pico 2 W.
\ The Share files entry of the Internet menu, or
\   INCLUDE apps/net/share.fs   then   SHARE
\
\ The screen shows the address to open and a PIN, which the browser asks
\ for as the password (with any name). Esc stops sharing. The page itself is
\ apps/net/share.html. For programs, with the PIN as the password
\ (curl -u :PIN http://address/files/forth/):
\   GET    /files/path              a file, or a folder's list (JSON)
\   PUT    /files/path              the request's body as that file (folders made)
\   DELETE /files/path              a file, or a folder that is empty
\   POST   /mkdir/path              a folder, and those above it
\   POST   /rename/path?to=/new     a file or folder, renamed or moved
\ S" 4711" SHARE-PIN keeps one PIN instead of a new one each time.
\ SFTP (port 22; SFTP-PORT 0 turns it off) takes any user name and the PIN
\ as the password: sftp picocalc@address. Its host key is made the first
\ time and kept in /forth/ssh_host_key, which neither server hands out;
\ the screen shows its fingerprint, to check against what sftp shows.

REQUIRE apps/lib/util.fs
REQUIRE apps/lib/screen.fs
DECIMAL

[UNDEFINED] TCP-LISTEN [IF]   \ no Wi-Fi here: SHARE only says so
: TCP-LISTEN ( port -- fileid ior )  DROP 0 -322 ;
: TCP-ACCEPT ( fileid -- fileid2 ior )  DROP 0 -322 ;
: TCP-ACCEPT? ( fileid -- flag )  DROP FALSE ;
: SOCKET-TIMEOUT ( ms fileid -- )  2DROP ;
: IP-ADDRESS ( -- ipaddr )  0 ;
: SOCKET-PEER ( fileid -- ipaddr port )  DROP 0 0 ;
[THEN]
[UNDEFINED] WIFI? [IF] : WIFI? ( -- flag )  FALSE ; [THEN]
[UNDEFINED] SFTPD-SESSION [IF]   \ no SFTP server in this firmware
: SFTPD-KEY ( c-addr u -- ior )  2DROP -21 ;   : SFTPD-FINGERPRINT ( -- c-addr u )  S" " ;
: SFTPD-PASSWORD ( c-addr u -- )  2DROP ;   : SFTPD-ROOT ( c-addr u -- )  2DROP ;
: SFTPD-SESSION ( fileid -- ior )  DROP -21 ;   : SFTPD-COUNTS ( -- r w )  0 0 ;
[THEN]

80 VALUE SHARE-PORT   22 VALUE SFTP-PORT
CREATE SHARE-ROOT 100 ALLOT   0 SHARE-ROOT C!   \ the card's top folder: empty for /
CREATE PIN 12 ALLOT   0 PIN C!   CREATE FIXED-PIN 12 ALLOT   0 FIXED-PIN C!
: SHARE-PIN ( c-addr u -- )  FIXED-PIN 12 PLACE-MAX ;

0 VALUE CONN   0 VALUE LISTENER   0 VALUE SFTP-LISTENER   0 VALUE SERVED
CREATE RQ 512 ALLOT   CREATE METHOD 12 ALLOT   CREATE TARGET 400 ALLOT
CREATE P$ 300 ALLOT   CREATE T$ 300 ALLOT   CREATE TO$ 300 ALLOT   CREATE AUTH 200 ALLOT
CREATE XB 1024 ALLOT  CREATE NM 256 ALLOT
0 VALUE BODY-LEN   0 VALUE AUTHORISED   0 VALUE CONTINUE?

\ ---------------------------------------------------------------- the screen
14 CONSTANT #LOG   CREATE LOG #LOG 54 * ALLOT   0 VALUE LOG-AT   0 VALUE LOGGED
: LOG-LINE ( i -- addr )  #LOG MOD 54 * LOG + ;
: DRAW-LOG ( -- )
  BLACK TEXT-BG ! LIGHT-GRAY COLOR
  #LOG 0 DO  0 I 9 +  LOGGED #LOG < IF I ELSE LOG-AT I + THEN LOG-LINE COUNT 53 AT-FIELD  LOOP ;
: LOG+ ( c-addr u -- )   \ a line at the foot of what happened
  LOGGED #LOG < IF LOGGED ELSE LOG-AT THEN LOG-LINE 54 PLACE-MAX
  LOGGED #LOG < IF LOGGED 1+ TO LOGGED ELSE LOG-AT 1+ #LOG MOD TO LOG-AT THEN  DRAW-LOG ;
: IP$+ ( ip -- )  4 0 DO DUP 24 I 8 * - RSHIFT 255 AND N>$ $+ I 3 < IF [CHAR] . $C+ THEN LOOP DROP ;
: ADDRESS$+ ( -- )  S" http://" $+ IP-ADDRESS IP$+  SHARE-PORT 80 <> IF [CHAR] : $C+ SHARE-PORT N>$ $+ THEN ;
: DRAW-SHARE ( -- )
  BLACK FILL-SCREEN  S" Share files" TITLE-BAR
  BLACK TEXT-BG ! WHITE COLOR  $CLEAR S" In a browser on the same network: " $+ ADDRESS$+ [CHAR] / $C+ 0 2 53 $AT-FIELD
  SFTP-LISTENER IF $CLEAR S" Or SFTP: sftp " $+ SFTP-PORT 22 <> IF S" -P " $+ SFTP-PORT N>$ $+ BL $C+ THEN
    S" pico@" $+ IP-ADDRESS IP$+  0 3 53 $AT-FIELD THEN
  YELLOW COLOR  $CLEAR S" The PIN, asked for as the password: " $+ PIN COUNT $+ 0 4 53 $AT-FIELD
  GRAY COLOR  SFTP-LISTENER IF $CLEAR S" SFTP key " $+ SFTPD-FINGERPRINT 20 /STRING $+ 0 5 53 $AT-FIELD THEN
  $CLEAR S" Programs: curl -u :" $+ PIN COUNT $+ BL $C+ ADDRESS$+ S" /files/" $+ 0 6 53 $AT-FIELD
  CYAN COLOR  0 8 S" What happened" AT-TEXT  DRAW-LOG
  S" Esc stops sharing" KEY-BAR ;

\ ---------------------------------------------------------------- the request
: SEND ( c-addr u -- )  CONN WRITE-FILE DROP ;
: CRLF ( -- )  S\" \r\n" SEND ;
: SEND-LINE ( c-addr u -- )  SEND CRLF ;
: >N ( c-addr u -- n )  0 0 2SWAP >NUMBER 2DROP D>S ;
: GET-LINE ( -- c-addr u flag )   \ a line of the request, without CR or spaces at its ends
  RQ 510 CONN READ-LINE IF 2DROP RQ 0 FALSE EXIT THEN  >R RQ SWAP TRIM R> ;
: CHECK-AUTH ( c-addr u -- )   \ Basic, as "name:PIN" in base64
  2DUP S" Basic " PREFIX? 0= IF 2DROP EXIT THEN  6 /STRING TRIM
  DUP 200 > IF 2DROP EXIT THEN
  AUTH BASE64> DUP 0< IF 2DROP EXIT THEN
  2DUP S" :" SEARCH IF 1 /STRING PIN COUNT COMPARE 0= TO AUTHORISED 2DROP ELSE 2DROP 2DROP THEN ;
: HEADER ( c-addr u -- )   \ the headers that matter
  2DUP S" Content-Length:" PREFIX? IF 15 /STRING TRIM >N TO BODY-LEN EXIT THEN
  2DUP S" Authorization:" PREFIX? IF 14 /STRING TRIM CHECK-AUTH EXIT THEN
  2DUP S" Expect:" PREFIX? IF TRUE TO CONTINUE? THEN  2DROP ;
: READ-REQUEST ( -- flag )
  0 TO BODY-LEN  FALSE TO AUTHORISED  FALSE TO CONTINUE?
  GET-LINE 0= IF 2DROP FALSE EXIT THEN
  NEXT-TOKEN METHOD 12 PLACE-MAX  NEXT-TOKEN TARGET 400 PLACE-MAX  2DROP
  BEGIN GET-LINE OVER 0<> AND WHILE HEADER REPEAT 2DROP  TRUE ;

\ %XX in a URL as the byte it stands for, into a counted buffer
0 VALUE DBUF
: HEXVAL ( char -- n )  DUP [CHAR] 9 > IF 32 OR [CHAR] a - 10 + ELSE [CHAR] 0 - THEN ;
: DC+ ( char -- )  DBUF C@ 255 < IF DBUF COUNT + C!  DBUF C@ 1+ DBUF C! ELSE DROP THEN ;
: DECODE ( c-addr u buf -- )
  TO DBUF  0 DBUF C!
  BEGIN DUP WHILE
    OVER C@ [CHAR] % = OVER 2 > AND
    IF OVER 1+ C@ HEXVAL 16 *  2 PICK 2 + C@ HEXVAL + DC+  3 /STRING
    ELSE OVER C@ DC+  1 /STRING THEN
  REPEAT 2DROP ;
: SPLIT-Q ( c-addr u -- path-a path-u query-a query-u )
  2DUP S" ?" SEARCH 0= IF 2DROP 0 0 EXIT THEN  2SWAP 2 PICK - 2SWAP 1 /STRING ;
: SAFE? ( c-addr u -- flag )   \ not out of the card (no .. among the folders, no \), nor the key
  2DUP S" /.." SEARCH NIP NIP >R  2DUP S" \" SEARCH NIP NIP >R  S" ssh_host_key" SEARCH NIP NIP R> R> OR OR 0= ;
: ON-CARD ( c-addr u buf -- )   \ a decoded path, on the card, without a / at its end
  >R  BEGIN DUP 1 > WHILE 2DUP + 1- C@ [CHAR] / = WHILE 1- REPEAT THEN
  SHARE-ROOT COUNT R@ PLACE  DUP 0= IF 2DROP S" /" THEN  R> +PLACE ;
: PARENT ( c-addr u -- c-addr u' )   \ before the last /
  BEGIN DUP WHILE 2DUP + 1- C@ [CHAR] / <> WHILE 1- REPEAT 1- THEN 0 MAX ;
: TO-PARAM ( query-a query-u -- )   \ to= of the query, decoded, as a path on the card
  0 TO$ C!  S" to=" SEARCH 0= IF 2DROP EXIT THEN  3 /STRING
  2DUP S" &" SEARCH IF NIP - ELSE 2DROP THEN
  T$ DECODE  T$ COUNT SAFE? IF T$ COUNT TO$ ON-CARD ELSE 0 TO$ C! THEN ;

\ ---------------------------------------------------------------- answers
: STATUS$ ( code -- c-addr u )
  CASE 200 OF S" 200 OK" ENDOF  201 OF S" 201 Created" ENDOF  400 OF S" 400 Bad Request" ENDOF
    401 OF S" 401 Unauthorized" ENDOF  403 OF S" 403 Forbidden" ENDOF  404 OF S" 404 Not Found" ENDOF
    405 OF S" 405 Method Not Allowed" ENDOF  409 OF S" 409 Conflict" ENDOF
    S" 500 Internal Server Error" ROT
  ENDCASE ;
: HEAD-START ( code -- )  S" HTTP/1.1 " SEND STATUS$ SEND-LINE  S" Connection: close" SEND-LINE ;
: TYPE-HDR ( c-addr u -- )  S" Content-Type: " SEND SEND-LINE ;
: LEN-HDR ( n -- )  S" Content-Length: " SEND N>$ SEND-LINE ;
: REPLY ( code c-addr u -- )   \ a short answer, as text
  ROT HEAD-START  S" text/plain; charset=utf-8" TYPE-HDR  DUP 2 + LEN-HDR CRLF  SEND CRLF ;
: ASK-PIN ( -- )
  401 HEAD-START  S\" WWW-Authenticate: Basic realm=\"PicoCalc\"" SEND-LINE
  S" text/plain" TYPE-HDR  S" The PIN on the PicoCalc's screen is the password" DUP 2 + LEN-HDR CRLF
  SEND CRLF ;
: ENDS? ( c-addr u c-addr2 u2 -- flag )   \ does the first end with the second, in either case?
  {: a u b v :}  v u > IF FALSE EXIT THEN  a u + v - v b v PREFIX? ;
: CTYPE ( c-addr u -- c-addr' u' )   \ a file's kind, from its name
  2DUP S" .html" ENDS? >R 2DUP S" .htm" ENDS? R> OR IF 2DROP S" text/html; charset=utf-8" EXIT THEN
  2DUP S" .png" ENDS? IF 2DROP S" image/png" EXIT THEN
  2DUP S" .jpg" ENDS? >R 2DUP S" .jpeg" ENDS? R> OR IF 2DROP S" image/jpeg" EXIT THEN
  2DUP S" .bmp" ENDS? IF 2DROP S" image/bmp" EXIT THEN
  2DUP S" .gif" ENDS? IF 2DROP S" image/gif" EXIT THEN
  2DUP S" .mp3" ENDS? IF 2DROP S" audio/mpeg" EXIT THEN
  2DUP S" .wav" ENDS? IF 2DROP S" audio/wav" EXIT THEN
  2DUP S" .json" ENDS? IF 2DROP S" application/json" EXIT THEN
  2DUP S" .epub" ENDS? IF 2DROP S" application/epub+zip" EXIT THEN
  2DUP S" .zip" ENDS? IF 2DROP S" application/zip" EXIT THEN
  2DUP S" .pdf" ENDS? IF 2DROP S" application/pdf" EXIT THEN
  2DUP S" .fs" ENDS? >R 2DUP S" .txt" ENDS? >R 2DUP S" .md" ENDS? >R 2DUP S" .csv" ENDS? R> R> R> OR OR OR
  IF 2DROP S" text/plain; charset=utf-8" EXIT THEN
  2DROP S" application/octet-stream" ;

\ a folder's list: [{"name":"lib","dir":true,"size":0,"time":...},...]
CREATE OB 600 ALLOT   0 VALUE #OB
: O+ ( c-addr u -- )  600 #OB - MIN 0 MAX  DUP >R OB #OB + SWAP MOVE  R> #OB + TO #OB ;
: OC+ ( char -- )  #OB 600 < IF OB #OB + C!  #OB 1+ TO #OB ELSE DROP THEN ;
: JSON+ ( c-addr u -- )   \ a name inside a JSON string
  BOUNDS ?DO I C@ DUP [CHAR] " = OVER [CHAR] \ = OR IF [CHAR] \ OC+ THEN
    DUP BL < IF DROP ELSE OC+ THEN LOOP ;
: NEXT-NAME ( dirid -- u flag )  NM 255 ROT DIR-READ IF 2DROP 0 FALSE THEN ;
: LIST-DIR ( dirid -- )
  {: d | first :}  TRUE TO first
  200 HEAD-START  S" application/json" TYPE-HDR CRLF  S" [" SEND
  BEGIN d NEXT-NAME WHILE
    NM OVER S" ssh_host_key" COMPARE 0= IF DROP d DIR-INFO 2DROP 2DROP ELSE
    0 TO #OB  first 0= IF [CHAR] , OC+ THEN  FALSE TO first
    S\" {\"name\":\"" O+  NM SWAP JSON+  S\" \",\"dir\":" O+
    d DIR-INFO IF S" true" ELSE S" false" THEN O+
    S\" ,\"time\":" O+ N>$ O+  S\" ,\"size\":" O+ D>S N>$ O+  [CHAR] } OC+
    OB #OB SEND THEN
  REPEAT DROP
  S" ]" SEND  d DIR-CLOSE DROP ;
: SEND-FILE ( -- )   \ the file in P$, or the folder's list
  P$ COUNT DIR-OPEN 0= IF LIST-DIR S" listed" EXIT THEN DROP
  P$ COUNT R/O BIN OPEN-FILE IF DROP 404 S" not found" REPLY S" not found" EXIT THEN {: f :}
  200 HEAD-START  P$ COUNT CTYPE TYPE-HDR  f FILE-SIZE DROP D>S LEN-HDR CRLF
  METHOD COUNT S" HEAD" COMPARE IF
    BEGIN XB 1024 f READ-FILE IF DROP 0 THEN ?DUP WHILE XB SWAP SEND REPEAT THEN
  f CLOSE-FILE DROP  S" sent" ;
: RECEIVE ( fid -- ior )   \ the request's body, into a file
  {: f | left n :}  BODY-LEN TO left
  BEGIN left 0> WHILE
    XB left 1024 MIN CONN READ-FILE ?DUP IF NIP EXIT THEN
    DUP 0= IF DROP -313 EXIT THEN  TO n          \ the other end stopped
    XB n f WRITE-FILE ?DUP IF EXIT THEN
    left n - TO left
  REPEAT 0 ;
: PUT-FILE ( -- c-addr u )   \ the body, as the file in P$: written beside it, then put in its place
  P$ COUNT PARENT MAKE-DIR DROP
  P$ COUNT T$ PLACE  S" .part" T$ +PLACE
  T$ COUNT W/O BIN CREATE-FILE IF DROP 409 S" cannot write there" REPLY S" refused" EXIT THEN {: f :}
  f RECEIVE  f CLOSE-FILE DROP
  IF T$ COUNT DELETE-FILE DROP  500 S" the file did not all come" REPLY S" broken off" EXIT THEN
  P$ COUNT DELETE-FILE DROP
  T$ COUNT P$ COUNT RENAME-FILE IF 500 S" could not be saved" REPLY S" not saved" EXIT THEN
  201 S" saved" REPLY S" saved" ;
: DELETE-THING ( -- c-addr u )
  P$ COUNT DELETE-FILE IF
    P$ COUNT DELETE-DIR IF 409 S" not deleted: is the folder empty?" REPLY S" refused" EXIT THEN THEN
  200 S" deleted" REPLY S" deleted" ;
: MKDIR-THING ( -- c-addr u )
  P$ COUNT MAKE-DIR IF 409 S" not made" REPLY S" refused" EXIT THEN  201 S" made" REPLY S" folder made" ;
: RENAME-THING ( -- c-addr u )
  TO$ C@ 0= IF 400 S" to=/new/path is needed" REPLY S" refused" EXIT THEN
  TO$ COUNT PARENT MAKE-DIR DROP
  P$ COUNT TO$ COUNT RENAME-FILE IF 409 S" not renamed" REPLY S" refused" EXIT THEN
  200 S" renamed" REPLY S" renamed" ;
: THE-PAGE ( -- c-addr u )   \ the browser's page, from the card
  S" apps/net/share.html" P$ PLACE  S" sent the page" ;

\ ---------------------------------------------------------------- one request
: METHOD? ( c-addr u -- flag )  METHOD COUNT COMPARE 0= ;
: NOTE ( result-a result-u -- )   \ what was asked and what came of it, on the screen
  $CLEAR METHOD COUNT $+ BL $C+  TARGET COUNT 30 MIN $+  S"  -- " $+ $+  $@ LOG+ ;
: ANSWER ( -- c-addr u )   \ what the request asks, done
  AUTHORISED 0= IF ASK-PIN S" no PIN" EXIT THEN
  CONTINUE? IF S\" HTTP/1.1 100 Continue\r\n\r\n" SEND THEN
  TARGET COUNT SPLIT-Q TO-PARAM
  2DUP S" /" COMPARE 0= >R 2DUP S" /index.html" COMPARE 0= R> OR IF 2DROP THE-PAGE 2>R SEND-FILE 2DROP 2R> EXIT THEN
  2DUP S" /files" PREFIX? IF 6 ELSE 2DUP S" /mkdir" PREFIX? IF 6 ELSE 2DUP S" /rename" PREFIX? IF 7
    ELSE 2DROP 404 S" not found" REPLY S" not found" EXIT THEN THEN THEN
  /STRING T$ DECODE  T$ COUNT SAFE? 0= IF 403 S" not on the card" REPLY S" refused" EXIT THEN
  T$ COUNT P$ ON-CARD
  TARGET COUNT S" /mkdir" PREFIX? IF S" POST" METHOD? IF MKDIR-THING ELSE 405 S" POST it" REPLY S" refused" THEN EXIT THEN
  TARGET COUNT S" /rename" PREFIX? IF S" POST" METHOD? IF RENAME-THING ELSE 405 S" POST it" REPLY S" refused" THEN EXIT THEN
  S" GET" METHOD? S" HEAD" METHOD? OR IF SEND-FILE EXIT THEN
  S" PUT" METHOD? IF PUT-FILE EXIT THEN
  S" DELETE" METHOD? IF DELETE-THING EXIT THEN
  405 S" GET, HEAD, PUT or DELETE" REPLY S" refused" ;
: HANDLE ( -- )
  5000 CONN SOCKET-TIMEOUT
  READ-REQUEST 0= IF EXIT THEN
  ANSWER NOTE  SERVED 1+ TO SERVED ;

\ ---------------------------------------------------------------- sharing
: NEW-PIN ( -- )
  FIXED-PIN C@ IF FIXED-PIN COUNT PIN 12 PLACE-MAX EXIT THEN
  ENTROPY 0 1000000 UM/MOD DROP 6 N>$0 PIN 12 PLACE-MAX ;
: SFTP-CLIENT ( -- )   \ one SFTP session, on CONN: the screen waits meanwhile
  {: | r w rr ww :}  SFTPD-COUNTS TO w TO r
  $CLEAR S" SFTP: " $+ CONN SOCKET-PEER DROP IP$+ S"  connected (Brk ends it)" $+ $@ LOG+
  CONN SFTPD-SESSION
  $CLEAR S" SFTP: " $+ ?DUP IF S" ended: " $+ ERROR$ $+ ELSE S" done" $+ THEN
  SFTPD-COUNTS w - TO ww  r - TO rr
  rr ww OR IF S" , " $+ rr N>$ $+ S"  file(s) read, " $+ ww N>$ $+ S"  written" $+ THEN  $@ LOG+ ;
: SERVE ( -- )
  BEGIN
    INKEY K-ESC = IF EXIT THEN
    LISTENER TCP-ACCEPT? IF
      LISTENER TCP-ACCEPT 0= IF
        TO CONN  ['] HANDLE CATCH IF S" a request went wrong" LOG+ THEN
        CONN CLOSE-FILE DROP  0 TO CONN
      ELSE DROP THEN
    ELSE SFTP-LISTENER IF SFTP-LISTENER TCP-ACCEPT? ELSE FALSE THEN IF
      SFTP-LISTENER TCP-ACCEPT 0= IF
        TO CONN  ['] SFTP-CLIENT CATCH IF S" SFTP: it went wrong" LOG+ THEN
        CONN CLOSE-FILE DROP  0 TO CONN
      ELSE DROP THEN
    ELSE 20 MS THEN THEN
  AGAIN ;
CREATE KEY-PATH 120 ALLOT
: START-SFTP ( -- )   \ the host key and the listener, if SFTP is on and the firmware has it
  0 TO SFTP-LISTENER  SFTP-PORT 0= IF EXIT THEN
  SHARE-ROOT COUNT KEY-PATH PLACE  S" /forth" KEY-PATH +PLACE  KEY-PATH COUNT MAKE-DIR DROP
  S" /ssh_host_key" KEY-PATH +PLACE
  KEY-PATH COUNT SFTPD-KEY IF S" SFTP is off: no host key" LOG+ EXIT THEN
  PIN COUNT SFTPD-PASSWORD  SHARE-ROOT COUNT SFTPD-ROOT
  SFTP-PORT TCP-LISTEN IF DROP S" SFTP is off: its port is in use" LOG+ EXIT THEN  TO SFTP-LISTENER ;
: SHARE ( -- )
  APP-SCREEN
  WIFI? 0= IF BLACK FILL-SCREEN S" Share files" TITLE-BAR
    S" No Wi-Fi: WIFI-SETUP at the prompt, or Settings, joins a network" NOTE-BAR
    GETKEY DROP END-APP-SCREEN EXIT THEN
  NEW-PIN  0 TO LOGGED  0 TO LOG-AT  0 TO SERVED
  SHARE-PORT TCP-LISTEN IF DROP BLACK FILL-SCREEN S" Share files" TITLE-BAR
    S" The port is in use: is something else serving?" NOTE-BAR GETKEY DROP END-APP-SCREEN EXIT THEN
  TO LISTENER  START-SFTP  DRAW-SHARE
  SERVE
  LISTENER CLOSE-FILE DROP  0 TO LISTENER
  SFTP-LISTENER IF SFTP-LISTENER CLOSE-FILE DROP 0 TO SFTP-LISTENER THEN
  END-APP-SCREEN ;
