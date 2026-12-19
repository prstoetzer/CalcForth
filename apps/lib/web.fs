\ web.fs -- fetching from the web on a Pico 2 W: a page into memory, into
\ a file or a piece at a time; URLs built with their parts encoded; what
\ went wrong, in words.
\ CalcForth apps library.   REQUIRE apps/lib/web.fs
\
\   <URL S" https://example.com/find?q=" URL+  S" fish & chips" URL-ENC+
\   URL> BUF 4000 FETCH  ( u ior )   ior 0 is success: u bytes are in BUF
\
\ Where there is no Wi-Fi (a Pico or Pico 2, or the computer), nothing can
\ be fetched and the ior is -322. For testing on the computer, FAKE-URL
\ makes a URL that has some text in it read a file instead.

REQUIRE apps/lib/util.fs
DECIMAL

[UNDEFINED] HTTP-GET [IF]
\ No network: pretend, from files named by FAKE-URL ( text u file u -- )
CREATE FAKES 640 ALLOT   0 VALUE #FAKES          \ 8 of: a key of 31, a file of 47
: FAKE-URL ( key-addr u file-addr u -- )
  #FAKES 8 < 0= IF 2DROP 2DROP EXIT THEN
  FAKES #FAKES 80 * + DUP >R 32 + 48 PLACE-MAX  R> 32 PLACE-MAX  #FAKES 1+ TO #FAKES ;
0 VALUE FAKE-STATUS
: HTTP-STATUS ( -- n )  FAKE-STATUS ;
: HTTP-GET ( c-addr u -- fileid ior )
  #FAKES 0 ?DO
    2DUP FAKES I 80 * + COUNT SEARCH NIP NIP IF
      2DROP FAKES I 80 * + 32 + COUNT R/O OPEN-FILE
      DUP IF 404 ELSE 200 THEN TO FAKE-STATUS  UNLOOP EXIT THEN
  LOOP 2DROP 0 -322 ;
: HTTP-POST ( body u type u url u -- fileid ior )  2>R 2DROP 2DROP 2R> HTTP-GET ;
: WIFI? ( -- flag )  #FAKES 0<> ;
: WIFI-STATUS ( -- n )  #FAKES IF 3 ELSE 0 THEN ;
: WIFI-WAIT ( ms -- flag )  DROP WIFI? ;
[THEN]

\ ---------------------------------------------------------------- URLs

500 CONSTANT /URL   CREATE URL-BUF /URL ALLOT   0 VALUE #URL
: <URL ( -- )  0 TO #URL ;                  \ start a URL
: URL> ( -- c-addr u )  URL-BUF #URL ;
: URL-C ( char -- )  #URL /URL < IF URL-BUF #URL + C!  #URL 1+ TO #URL ELSE DROP THEN ;
: URL+ ( c-addr u -- )  BOUNDS ?DO I C@ URL-C LOOP ;   \ text as it is
: URL-HEX ( u -- )  DUP 4 RSHIFT S" 0123456789ABCDEF" DROP + C@ URL-C
  15 AND S" 0123456789ABCDEF" DROP + C@ URL-C ;
\ Text in a part of a URL: letters, digits and - _ . ~ as they are, the
\ rest (and each byte of UTF-8) as %XX
: URL-ENC+ ( c-addr u -- )
  BOUNDS ?DO I C@
    DUP [CHAR] A [CHAR] Z 1+ WITHIN OVER [CHAR] a [CHAR] z 1+ WITHIN OR OVER [CHAR] 0 [CHAR] 9 1+ WITHIN OR
    OVER [CHAR] - = OR OVER [CHAR] _ = OR OVER [CHAR] . = OR OVER [CHAR] ~ = OR
    IF URL-C ELSE [CHAR] % URL-C URL-HEX THEN
  LOOP ;
: URL-N+ ( n -- )  N>$ URL+ ;                \ a whole number
: URL-F+ ( places -- ) ( F: r -- )  F>$ URL+ ;   \ a number with so many decimals

\ ---------------------------------------------------------------- errors

0 VALUE WEB-STATUS     \ the HTTP status of the last fetch
-1000 CONSTANT HTTP-ERROR   \ the ior when the server answered with an error
: WEB-ERROR$ ( ior -- c-addr u )   \ what went wrong, to show
  <$ CASE
    HTTP-ERROR OF S" The server answered " $+ WEB-STATUS N>$ $+
      WEB-STATUS 404 = IF S" : not found" $+ THEN
      WEB-STATUS 429 = IF S" : too many requests, try later" $+ THEN
      WEB-STATUS 403 = IF S" : not allowed" $+ THEN
      WEB-STATUS 500 600 WITHIN IF S" : a fault at its end" $+ THEN ENDOF
    -322 OF S" No Wi-Fi: WIFI-SETUP at the prompt joins a network" $+ ENDOF
    -321 OF S" Wi-Fi could not connect" $+ ENDOF
    -320 OF S" The Wi-Fi network was not found" $+ ENDOF
    -319 OF S" The Wi-Fi password was rejected" $+ ENDOF
    -310 OF S" The network is down" $+ ENDOF
    -311 OF S" The server's name was not found" $+ ENDOF
    -312 OF S" The server refused the connection" $+ ENDOF
    -313 OF S" The connection was cut" $+ ENDOF
    -314 OF S" No answer: the network timed out" $+ ENDOF
    -315 OF S" The secure connection failed" $+ ENDOF
    -316 OF S" The server's certificate is not trusted" $+ ENDOF
    -317 OF S" The request failed" $+ ENDOF
    -318 OF S" Out of network memory" $+ ENDOF
    -323 OF S" The connection closed" $+ ENDOF
    S" Error " $+ DUP N>$ $+
  ENDCASE $> ;

\ ---------------------------------------------------------------- fetching

\ Is the Wi-Fi up? If it is joining, wait for it a while
: NET-READY? ( -- flag )
  WIFI? IF TRUE EXIT THEN
  WIFI-STATUS DUP 1 3 WITHIN SWAP 3 = OR IF 20000 WIFI-WAIT ELSE FALSE THEN ;
\ Open a URL to read what it sends, a piece at a time with READ-FILE; close
\ it with CLOSE-FILE. An answer that is not a success is an HTTP-ERROR.
: WEB-ANSWER ( fileid ior -- fileid ior )   \ an answer that is not a success is an error
  ?DUP IF EXIT THEN
  HTTP-STATUS DUP TO WEB-STATUS 200 300 WITHIN IF 0 EXIT THEN
  CLOSE-FILE DROP 0 HTTP-ERROR ;
: WEB-OPEN ( c-addr u -- fileid ior )
  0 TO WEB-STATUS
  NET-READY? 0= IF 2DROP 0 -322 EXIT THEN
  HTTP-GET WEB-ANSWER ;
\ The same for a form sent with POST: its fields, as name=value&...
: WEB-POST ( body-addr u url-addr u -- fileid ior )
  0 TO WEB-STATUS
  NET-READY? 0= IF 2DROP 2DROP 0 -322 EXIT THEN
  2>R S" application/x-www-form-urlencoded" 2R> HTTP-POST WEB-ANSWER ;
0 VALUE WEB-FULL    \ true if the last FETCH had more than would fit
\ Fetch a URL into memory: how much came, up to size
: FETCH ( c-addr u buf size -- u ior )
  2SWAP WEB-OPEN ?DUP IF NIP NIP NIP 0 SWAP EXIT THEN
  {: buf size fid | n :}
  BEGIN n size < WHILE
    buf n + size n - fid READ-FILE IF DROP fid CLOSE-FILE DROP n -323 EXIT THEN
    DUP 0= IF DROP fid CLOSE-FILE DROP n 0 FALSE TO WEB-FULL EXIT THEN
    n + TO n
  REPEAT
  PAD 1 fid READ-FILE DROP 0<> TO WEB-FULL       \ was there more?
  fid CLOSE-FILE DROP n 0 ;
CREATE WEB-BUF 512 ALLOT
\ Fetch a URL into a file
: FETCH-FILE ( c-addr u name-addr u -- ior )
  2SWAP WEB-OPEN ?DUP IF NIP NIP NIP EXIT THEN
  -ROT W/O CREATE-FILE IF DROP CLOSE-FILE DROP -63 EXIT THEN
  {: in out :}
  BEGIN WEB-BUF 512 in READ-FILE IF DROP in CLOSE-FILE DROP out CLOSE-FILE DROP -323 EXIT THEN
    ?DUP WHILE WEB-BUF SWAP out WRITE-FILE IF in CLOSE-FILE DROP out CLOSE-FILE DROP -75 EXIT THEN
  REPEAT
  in CLOSE-FILE DROP out CLOSE-FILE ;
