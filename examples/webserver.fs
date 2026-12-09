\ webserver.fs -- a small web server on the PicoCalc
\ CalcForth example for the Pico 2 W.   INCLUDE webserver.fs   then  SERVE
\ Open http://<the PicoCalc's address>/ in a browser (.WIFI shows the
\ address).  The page shows the PicoCalc's status, and its form puts a
\ message on the PicoCalc's screen.  Brk stops the server.

DECIMAL
80 VALUE HTTP-PORT
VARIABLE REQUESTS
CREATE LINE 256 ALLOT
CREATE PATH 256 ALLOT

: SEND ( c-addr u fid -- )  WRITE-FILE THROW ;
: SCAN ( c-addr u char -- c-addr' u' )  \ to the first char, or the end
  >R BEGIN DUP WHILE OVER C@ R@ <> WHILE 1 /STRING REPEAT THEN R> DROP ;
: STARTS? ( c-addr u c-addr2 u2 -- flag )
  {: a u b v :}  u v < IF FALSE ELSE a v b v COMPARE 0= THEN ;
: N>S ( n -- c-addr u )  DUP ABS S>D <# #S ROT SIGN #> ;
: 2D ( n -- c-addr u )  0 <# # # #> ;

\ ---- reading the request: "GET /path HTTP/1.1", then headers
: REQUEST ( fid -- flag )  \ leaves the path in PATH
  >R  LINE 256 R@ READ-LINE THROW 0= IF R> 2DROP FALSE EXIT THEN
  LINE SWAP BL SCAN 1 /STRING 2DUP BL SCAN NIP -  PATH PLACE
  BEGIN LINE 256 R@ READ-LINE THROW SWAP 0<> AND WHILE REPEAT
  R> DROP TRUE ;

\ ---- the message form: /say?msg=Hello+there
CREATE MSG 128 ALLOT   VARIABLE #MSG
: MSG+ ( char -- )  #MSG @ 127 < IF MSG #MSG @ + C! 1 #MSG +! ELSE DROP THEN ;
: XDIGIT ( char -- n )  DUP [CHAR] 9 > IF 32 OR [CHAR] a - 10 + ELSE [CHAR] 0 - THEN ;
: URL-DECODE ( c-addr u -- )  \ into MSG
  0 #MSG !
  BEGIN DUP WHILE
    OVER C@ CASE
      [CHAR] + OF BL MSG+ 1 /STRING ENDOF
      [CHAR] % OF DUP 3 < IF 1 /STRING ELSE
                 OVER 1+ C@ XDIGIT 16 *  2 PICK 2 + C@ XDIGIT +  MSG+  3 /STRING THEN ENDOF
      DUP MSG+ >R 1 /STRING R>
    ENDCASE
  REPEAT 2DROP ;
: SAY ( c-addr u -- )  \ the query string
  S" msg=" SEARCH IF 4 /STRING URL-DECODE
    CR ." Web message: " MSG #MSG @ TYPE CR  BEEP
  ELSE 2DROP THEN ;

\ ---- the page
: TIME$ ( -- c-addr u )
  TIME&DATE 2DROP DROP  2D PAD PLACE  S" :" PAD +PLACE
  2D PAD +PLACE  S" :" PAD +PLACE  2D PAD +PLACE  PAD COUNT ;
: PAGE-OUT ( fid -- )
  >R
  S\" HTTP/1.0 200 OK\r\nContent-Type: text/html\r\nConnection: close\r\n\r\n" R@ SEND
  S\" <!DOCTYPE html><html><head><meta name=\"viewport\" content=\"width=device-width\">" R@ SEND
  S" <title>PicoCalc</title></head><body style='font-family:sans-serif'>" R@ SEND
  S" <h1>CalcForth on the PicoCalc</h1><p>Time: " R@ SEND  TIME$ R@ SEND
  S" </p><p>Battery: " R@ SEND  BATTERY N>S R@ SEND  S" %</p><p>Dictionary free: " R@ SEND
  UNUSED N>S R@ SEND  S"  bytes</p><p>Requests served: " R@ SEND  REQUESTS @ N>S R@ SEND
  S" </p><form action='/say'><input name='msg' size='30'> " R@ SEND
  S" <input type='submit' value='Show on the PicoCalc'></form></body></html>" R@ SEND
  R> DROP ;
: NOT-FOUND ( fid -- )
  S\" HTTP/1.0 404 Not Found\r\nContent-Type: text/plain\r\n\r\nnot found\r\n" ROT SEND ;

: RESPOND ( fid -- )
  DUP REQUEST IF
    1 REQUESTS +!
    PATH COUNT S" /say?" STARTS? IF  PATH COUNT 5 /STRING SAY  PAGE-OUT  EXIT THEN
    PATH COUNT S" /" COMPARE 0= IF PAGE-OUT ELSE NOT-FOUND THEN
  ELSE DROP THEN ;

\ a client that stops answering costs at most five seconds
: HANDLE ( fid -- )
  5000 OVER SOCKET-TIMEOUT
  DUP ['] RESPOND CATCH IF DROP THEN  CLOSE-FILE DROP ;

: SERVE ( -- )
  WIFI? 0= IF ." Not connected: try WIFI-SETUP" CR EXIT THEN
  HTTP-PORT TCP-LISTEN THROW
  CR ." Serving http://" IP-ADDRESS .IP ." -- Brk stops" CR
  BEGIN
    DUP TCP-ACCEPT ?DUP IF  NIP SWAP CLOSE-FILE DROP THROW  THEN
    DUP SOCKET-PEER DROP ." request from " .IP CR
    HANDLE
  AGAIN ;
