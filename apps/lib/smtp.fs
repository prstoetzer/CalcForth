\ smtp.fs -- sending email through a mail server (SMTP), as a mail program
\ sends it: over TLS on port 465, logging in; on a Pico 2 W.
\ CalcForth apps library.   REQUIRE apps/lib/smtp.fs
\
\   S" smtp.example.com" 465 SMTP-SERVER
\   S" me@example.com" S" my password" SMTP-LOGIN
\   S" me@example.com" SMTP-FROM
\   S" you@example.org" S" Hello" S" A note from my PicoCalc." SMTP-SEND THROW
\
\ FALSE TO SMTP-TLS sends without TLS, to a relay on your own network
\ (port 25 or 587, often with no login: then leave SMTP-LOGIN out). The
\ text's lines may end with LF or CR LF; it goes as UTF-8 plain text (the
\ console's accented letters made UTF-8). SMTP-REFUSED means the server
\ said no, and SMTP-REPLY ( -- c-addr u ) is what it said.

REQUIRE apps/lib/util.fs
DECIMAL

[UNDEFINED] TCP-CONNECT [IF]   \ no Wi-Fi: every connection fails with -322
: TCP-CONNECT ( c-addr u port -- fileid ior )  DROP 2DROP 0 -322 ;
: TLS-CONNECT ( c-addr u port -- fileid ior )  DROP 2DROP 0 -322 ;
: SOCKET-TIMEOUT ( ms fileid -- )  2DROP ;
[THEN]

-1040 CONSTANT SMTP-REFUSED
CREATE SM-HOST 80 ALLOT   0 SM-HOST C!   465 VALUE SM-PORT   TRUE VALUE SMTP-TLS
CREATE SM-USER 80 ALLOT   0 SM-USER C!   CREATE SM-PASS 80 ALLOT   0 SM-PASS C!
CREATE SM-FROM 80 ALLOT   0 SM-FROM C!   CREATE SM-WHAT 200 ALLOT   0 SM-WHAT C!
0 VALUE SM   CREATE SL 520 ALLOT   CREATE SW 1200 ALLOT   0 VALUE #SW
: SMTP-SERVER ( host u port -- )  TO SM-PORT  SM-HOST 80 PLACE-MAX ;
: SMTP-LOGIN ( user u password u -- )  SM-PASS 80 PLACE-MAX  SM-USER 80 PLACE-MAX ;
: SMTP-FROM ( address u -- )  SM-FROM 80 PLACE-MAX ;
: SMTP-REPLY ( -- c-addr u )  SM-WHAT COUNT ;

\ a line built in SW, then said with CR LF
: W0 ( -- )  0 TO #SW ;
: W+ ( c-addr u -- )  1196 #SW - MIN 0 MAX  DUP >R SW #SW + SWAP MOVE  R> #SW + TO #SW ;
: WC+ ( char -- )  #SW 1196 < IF SW #SW + C!  #SW 1+ TO #SW ELSE DROP THEN ;
: W-SAY ( -- ior )  13 WC+ 10 WC+  SW #SW SM WRITE-FILE ;
: SAY ( c-addr u -- ior )  W0 W+ W-SAY ;

: SM-LINE ( -- c-addr u ior )   \ a line from the server, without its CR
  SL 510 SM READ-LINE ?DUP IF NIP NIP SL 0 ROT EXIT THEN
  0= IF DROP SL 0 -323 EXIT THEN
  DUP IF SL OVER + 1- C@ 13 = IF 1- THEN THEN  SL SWAP 0 ;
: SM-REPLY ( -- code ior )   \ a reply: its lines, up to the one with a space after the code
  BEGIN
    SM-LINE ?DUP IF >R 2DROP 0 R> EXIT THEN
    2DUP SM-WHAT 200 PLACE-MAX
    DUP 4 < IF 2DROP TRUE ELSE DROP 3 + C@ [CHAR] - <> THEN
  UNTIL
  SM-WHAT COUNT 3 MIN 0 0 2SWAP >NUMBER 2DROP D>S 0 ;
: WANT ( code -- ior )   \ the next reply, which should have this code
  >R SM-REPLY ?DUP IF NIP R> DROP EXIT THEN  R> <> IF SMTP-REFUSED ELSE 0 THEN ;
: SM-END ( ior -- ior )  SM IF S" QUIT" SAY DROP  SM CLOSE-FILE DROP  0 TO SM THEN ;

\ UTF-8 for the console's Latin-1 letters; a subject with any of them in
\ the form mail programs read (=?UTF-8?B?...?=)
CREATE U8 1100 ALLOT   0 VALUE #U8
: U8+ ( char -- )  #U8 1100 < IF U8 #U8 + C!  #U8 1+ TO #U8 ELSE DROP THEN ;
: >U8 ( c-addr u -- )  0 TO #U8  BOUNDS ?DO I C@ DUP 128 < IF U8+ ELSE
    DUP 6 RSHIFT $C0 OR U8+  63 AND $80 OR U8+ THEN LOOP ;
: PLAIN? ( c-addr u -- flag )  TRUE -ROT BOUNDS ?DO I C@ 127 > IF DROP FALSE LEAVE THEN LOOP ;
CREATE B64 600 ALLOT
: SUBJECT+ ( c-addr u -- )
  2DUP PLAIN? IF W+ EXIT THEN
  >U8  S" =?UTF-8?B?" W+  U8 #U8 400 MIN B64 >BASE64 W+  S" ?=" W+ ;
: DATE+ ( -- )   \ RFC 5322's date, in UTC
  UTC-TIME&DATE {: s m h d mo y | w yy :}
  mo 3 < IF y 1- ELSE y THEN TO yy
  yy  yy 4 / +  yy 100 / -  yy 400 / +
  S\" \x00\x03\x02\x05\x00\x03\x05\x01\x04\x06\x02\x04" DROP mo 1- + C@ +  d +  7 MOD TO w
  S" SunMonTueWedThuFriSat" DROP w 3 * + 3 W+  S" , " W+  d N>$ W+ BL WC+
  S" JanFebMarAprMayJunJulAugSepOctNovDec" DROP mo 1- 3 * + 3 W+ BL WC+  y N>$ W+ BL WC+
  h 2 N>$0 W+ [CHAR] : WC+ m 2 N>$0 W+ [CHAR] : WC+ s 2 N>$0 W+  S"  +0000" W+ ;

\ the text, a line at a time: a line that starts with a dot gets another
\ (SMTP's end is a dot alone), and a line over 500 is broken at a space
0 VALUE #LN
: LINE-END ( c-addr u -- n )   \ the length of the first line, up to an LF
  TUCK 0 ?DO  DUP I + C@ 10 = IF 2DROP I UNLOOP EXIT THEN  LOOP DROP ;
: PIECE ( c-addr u -- n )   \ how much of a long line goes on one line
  500 MIN  DUP 500 < IF NIP EXIT THEN
  BEGIN DUP 0> IF 2DUP + 1- C@ BL <> ELSE FALSE THEN WHILE 1- REPEAT
  NIP DUP 0= IF DROP 500 THEN ;
: BODY ( c-addr u -- ior )
  BEGIN DUP WHILE
    2DUP LINE-END TO #LN
    OVER #LN PIECE DUP #LN < IF TO #LN ELSE DROP THEN
    W0  OVER #LN  DUP IF 2DUP + 1- C@ 13 = IF 1- THEN THEN
    DUP IF OVER C@ [CHAR] . = IF [CHAR] . WC+ THEN THEN  >U8 U8 #U8 W+
    W-SAY ?DUP IF NIP NIP EXIT THEN
    OVER #LN + C@ DUP 10 = SWAP BL = OR  #LN 2 PICK < AND   \ past the LF, or the space broken at
    #LN SWAP IF 1+ THEN  OVER MIN /STRING
  REPEAT 2DROP 0 ;

: AUTH-PLAIN ( -- ior )   \ NUL user NUL password, in base64
  W0 0 WC+ SM-USER COUNT W+ 0 WC+ SM-PASS COUNT W+
  SW #SW B64 >BASE64  W0 S" AUTH PLAIN " W+ W+  W-SAY  SW 1200 ERASE  ?DUP IF EXIT THEN
  235 WANT ;
: SMTP-SEND ( to u subject u text u -- ior )
  {: ta tu sa su ba bu :}
  SM-HOST COUNT SM-PORT SMTP-TLS IF TLS-CONNECT ELSE TCP-CONNECT THEN ?DUP IF NIP EXIT THEN TO SM
  30000 SM SOCKET-TIMEOUT
  220 WANT ?DUP IF SM-END EXIT THEN
  S" EHLO picocalc" SAY ?DUP IF SM-END EXIT THEN  250 WANT ?DUP IF SM-END EXIT THEN
  SM-USER C@ IF AUTH-PLAIN ?DUP IF SM-END EXIT THEN THEN
  W0 S" MAIL FROM:<" W+ SM-FROM COUNT W+ [CHAR] > WC+ W-SAY ?DUP IF SM-END EXIT THEN
  250 WANT ?DUP IF SM-END EXIT THEN
  W0 S" RCPT TO:<" W+ ta tu W+ [CHAR] > WC+ W-SAY ?DUP IF SM-END EXIT THEN
  250 WANT ?DUP IF SM-END EXIT THEN
  S" DATA" SAY ?DUP IF SM-END EXIT THEN  354 WANT ?DUP IF SM-END EXIT THEN
  W0 S" From: " W+ SM-FROM COUNT W+ W-SAY DROP
  W0 S" To: " W+ ta tu W+ W-SAY DROP
  W0 S" Subject: " W+ sa su SUBJECT+ W-SAY DROP
  CLOCK-SET? IF W0 S" Date: " W+ DATE+ W-SAY DROP THEN
  S" MIME-Version: 1.0" SAY DROP  S" Content-Type: text/plain; charset=utf-8" SAY DROP
  S" Content-Transfer-Encoding: 8bit" SAY DROP  S" X-Mailer: CalcForth on a PicoCalc" SAY DROP
  0 0 SAY DROP
  ba bu BODY ?DUP IF SM-END EXIT THEN
  S" ." SAY ?DUP IF SM-END EXIT THEN  250 WANT
  SM-END ;
: SMTP-ERROR$ ( ior -- c-addr u )
  DUP SMTP-REFUSED = IF DROP S" The server said: " SW PLACE  SMTP-REPLY SW +PLACE  SW COUNT EXIT THEN
  ERROR$ ;
