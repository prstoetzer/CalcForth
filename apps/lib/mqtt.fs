\ mqtt.fs -- MQTT 3.1.1, at QoS 0: publishing to a broker (Mosquitto, Home
\ Assistant's, a public one) and hearing what is published there; on a
\ Pico 2 W.
\ CalcForth apps library.   REQUIRE apps/lib/mqtt.fs
\
\   S" broker.lan" 1883 S" picocalc" MQTT-CONNECT THROW
\   S" home/#" MQTT-SUBSCRIBE THROW
\   S" 21.5" S" picocalc/temp" MQTT-PUBLISH THROW
\   BEGIN MQTT-POLL IF MQTT-TOPIC TYPE SPACE MQTT-MESSAGE TYPE CR THEN KEY? UNTIL
\   MQTT-DISCONNECT
\
\ S" user" S" password" MQTT-USER before connecting logs in; TRUE TO
\ MQTT-TLS connects with TLS (usually port 8883). TRUE TO MQTT-RETAIN makes
\ what is published next a retained message. MQTT-POLL gives true when a
\ message has come (MQTT-TOPIC and MQTT-MESSAGE hold it until the next
\ poll), and keeps the connection alive, so call it often. MQTT-REFUSED:
\ the broker said no, and MQTT-REASON says why (4 a wrong name or password,
\ 5 not allowed); MQTT-UP? is false once the connection has gone.

REQUIRE apps/lib/util.fs
DECIMAL

[UNDEFINED] TCP-CONNECT [IF]   \ no Wi-Fi: every connection fails with -322
: TCP-CONNECT ( c-addr u port -- fileid ior )  DROP 2DROP 0 -322 ;
: TLS-CONNECT ( c-addr u port -- fileid ior )  DROP 2DROP 0 -322 ;
: SOCKET-AVAILABLE ( fileid -- n )  DROP -1 ;
: SOCKET-TIMEOUT ( ms fileid -- )  2DROP ;
[THEN]

-1030 CONSTANT MQTT-REFUSED   -1031 CONSTANT MQTT-BROKEN
0 VALUE MQ   0 VALUE MQTT-REASON   FALSE VALUE MQTT-TLS   FALSE VALUE MQTT-RETAIN
CREATE MQ-USER 66 ALLOT   0 MQ-USER C!   CREATE MQ-PASS 66 ALLOT   0 MQ-PASS C!
CREATE MB 1100 ALLOT   0 VALUE #MB          \ a packet being made
2100 CONSTANT /MI   CREATE MI /MI ALLOT   0 VALUE #MI   \ the packet that came
CREATE MQ-T 256 ALLOT   0 MQ-T C!   0 VALUE MQ-M   0 VALUE #MQ-M
0 VALUE LAST-SENT   0 VALUE MQ-ID
: MQTT-USER ( user u password u -- )  MQ-PASS 66 PLACE-MAX  MQ-USER 66 PLACE-MAX ;
: MQTT-TOPIC ( -- c-addr u )  MQ-T COUNT ;
: MQTT-MESSAGE ( -- c-addr u )  MQ-M #MQ-M ;
: MQTT-UP? ( -- flag )  MQ 0<> ;

\ ---------------------------------------------------------------- packets
: MQ-START ( -- )  5 TO #MB ;   \ room for the fixed header in front
: MQ-C ( char -- )  #MB 1100 < IF MB #MB + C!  #MB 1+ TO #MB ELSE DROP THEN ;
: MQ-16 ( u -- )  DUP 8 RSHIFT MQ-C MQ-C ;
: MQ-STR ( c-addr u -- )  1000 MIN DUP MQ-16  BOUNDS ?DO I C@ MQ-C LOOP ;
: MQ-SEND ( first-byte -- ior )   \ the type, the length, then what MB holds
  {: b | n hl :}  #MB 5 - TO n
  n 128 < IF 1 ELSE n 16384 < IF 2 ELSE 3 THEN THEN TO hl
  b MB 4 hl - + C!
  hl 0 DO  n 127 AND  I hl 1- < IF 128 OR THEN  MB 5 hl - + I + C!  n 7 RSHIFT TO n  LOOP
  MB 4 hl - +  #MB 4 - hl +  MQ WRITE-FILE  TICKS TO LAST-SENT ;
: MQ-GET ( addr n -- ior )   \ exactly n bytes from the broker
  BEGIN DUP 0> WHILE
    2DUP MQ READ-FILE ?DUP IF NIP NIP NIP EXIT THEN
    ?DUP 0= IF 2DROP -323 EXIT THEN  /STRING
  REPEAT 2DROP 0 ;
: MQ-READ ( -- first-byte ior )   \ the next packet into MI
  {: | b n sh :}
  MI 1 MQ-GET ?DUP IF 0 SWAP EXIT THEN  MI C@ TO b
  BEGIN
    MI 1 MQ-GET ?DUP IF 0 SWAP EXIT THEN
    MI C@ DUP 127 AND sh LSHIFT n OR TO n  sh 7 + TO sh
    128 AND 0= sh 28 > OR
  UNTIL
  n /MI > IF 0 MQTT-BROKEN EXIT THEN
  n TO #MI  MI n MQ-GET ?DUP IF 0 SWAP EXIT THEN  b 0 ;
: BE16@ ( addr -- u )  DUP C@ 8 LSHIFT SWAP 1+ C@ OR ;

\ ---------------------------------------------------------------- the words
: MQTT-DISCONNECT ( -- )
  MQ 0= IF EXIT THEN  MQ-START $E0 MQ-SEND DROP  MQ CLOSE-FILE DROP  0 TO MQ ;
: MQTT-CONNECT ( host u port client-id u -- ior )
  {: h hu p ia iu :}
  MQTT-DISCONNECT  0 TO MQTT-REASON
  h hu p MQTT-TLS IF TLS-CONNECT ELSE TCP-CONNECT THEN ?DUP IF NIP EXIT THEN TO MQ
  10000 MQ SOCKET-TIMEOUT
  MQ-START  S" MQTT" MQ-STR  4 MQ-C
  2  MQ-USER C@ IF $80 OR THEN  MQ-PASS C@ IF $40 OR THEN  MQ-C   \ a clean session, and a login
  60 MQ-16  ia iu MQ-STR
  MQ-USER C@ IF MQ-USER COUNT MQ-STR THEN  MQ-PASS C@ IF MQ-PASS COUNT MQ-STR THEN
  $10 MQ-SEND ?DUP IF MQ CLOSE-FILE DROP 0 TO MQ EXIT THEN
  MQ-READ ?DUP IF NIP MQ CLOSE-FILE DROP 0 TO MQ EXIT THEN
  $F0 AND $20 <> #MI 2 < OR IF MQ CLOSE-FILE DROP 0 TO MQ MQTT-BROKEN EXIT THEN
  MI 1+ C@ DUP TO MQTT-REASON IF MQ CLOSE-FILE DROP 0 TO MQ MQTT-REFUSED EXIT THEN
  0 ;
: MQTT-PUBLISH ( message u topic u -- ior )
  MQ 0= IF 2DROP 2DROP -323 EXIT THEN
  MQ-START MQ-STR  BOUNDS ?DO I C@ MQ-C LOOP
  $30 MQTT-RETAIN IF 1 OR THEN MQ-SEND  FALSE TO MQTT-RETAIN ;
: MQTT-SUBSCRIBE ( topic u -- ior )   \ at QoS 0; what the broker keeps comes by MQTT-POLL
  MQ 0= IF 2DROP -323 EXIT THEN
  MQ-START  MQ-ID 1+ $FFFF AND 1 MAX DUP TO MQ-ID MQ-16  MQ-STR  0 MQ-C  $82 MQ-SEND ;
: MQTT-UNSUBSCRIBE ( topic u -- ior )
  MQ 0= IF 2DROP -323 EXIT THEN
  MQ-START  MQ-ID 1+ $FFFF AND 1 MAX DUP TO MQ-ID MQ-16  MQ-STR  $A2 MQ-SEND ;
: MQ-HEARD ( first-byte -- flag )   \ a PUBLISH that came: its topic and message
  {: b | at tn :}
  MI BE16@ #MI 2 - MIN TO tn  MI 2 + tn MQ-T 256 PLACE-MAX  tn 2 + TO at
  b 6 AND IF   \ QoS 1 or 2: an id to answer (the broker should not send them at QoS 0)
    MI at + BE16@  at 2 + TO at
    b 6 AND 2 = IF MQ-START MQ-16 $40 MQ-SEND DROP ELSE DROP THEN THEN
  MI at + TO MQ-M  #MI at - 0 MAX TO #MQ-M  TRUE ;
: MQTT-POLL ( -- flag )   \ true if a message has come
  MQ 0= IF FALSE EXIT THEN
  TICKS LAST-SENT - 30000 > IF MQ-START $C0 MQ-SEND IF MQ CLOSE-FILE DROP 0 TO MQ FALSE EXIT THEN THEN
  MQ SOCKET-AVAILABLE DUP 0< IF DROP MQ CLOSE-FILE DROP 0 TO MQ FALSE EXIT THEN
  0= IF FALSE EXIT THEN
  MQ-READ IF DROP MQ CLOSE-FILE DROP 0 TO MQ FALSE EXIT THEN
  DUP $F0 AND $30 = IF MQ-HEARD EXIT THEN
  DROP FALSE ;   \ SUBACK, PINGRESP and the like
: MQTT-ERROR$ ( ior -- c-addr u )
  DUP MQTT-REFUSED = IF DROP MQTT-REASON CASE
      1 OF S" The broker does not speak MQTT 3.1.1" ENDOF
      2 OF S" The broker refused the client id" ENDOF
      3 OF S" The broker is not taking connections" ENDOF
      4 OF S" The user name or password was wrong" ENDOF
      5 OF S" The broker does not allow this client" ENDOF
      S" The broker refused" ROT ENDCASE EXIT THEN
  DUP MQTT-BROKEN = IF DROP S" The broker's answer made no sense" EXIT THEN
  ERROR$ ;
