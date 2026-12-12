\ mqtt.fs -- MQTT: what is published on a broker (Mosquitto, Home
\ Assistant's), as it comes, and publishing from the keyboard. A Pico 2 W.
\ The MQTT entry of the Internet menu, or  INCLUDE apps/net/mqtt.fs  then  MQTT
\ Keys: P publishes a message, S listens to another topic (# and + match
\ any), O sets the broker, C clears the list, Esc ends. The broker, its
\ port, the client's name, a login and the topic are kept in
\ apps/net/mqtt.cfg (the password too, as it is typed).

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/mqtt.fs
DECIMAL

: MQ-CFG$ ( -- c-addr u )  S" apps/net/mqtt.cfg" ;
CREATE M-HOST 80 ALLOT   1883 VALUE M-PORT   CREATE M-ID 40 ALLOT   CREATE M-TOPIC 120 ALLOT
CREATE M-NAME 66 ALLOT   CREATE M-PW 66 ALLOT   CREATE ML 200 ALLOT
: DEFAULTS ( -- )
  0 M-HOST C!  1883 TO M-PORT  S" picocalc" M-ID PLACE  S" #" M-TOPIC PLACE  0 M-NAME C!  0 M-PW C! ;
: FIELD ( c-addr u -- rest u field u )   \ up to the next |
  2DUP S" |" SEARCH IF 2SWAP 2 PICK - 2SWAP 1 /STRING 2SWAP ELSE 2DROP 0 0 2SWAP THEN ;
: >N ( c-addr u -- n )  0 0 2SWAP >NUMBER 2DROP D>S ;
: LOAD-MQ ( -- )   \ host|port|id|topic|name|password|tls
  DEFAULTS  MQ-CFG$ R/O OPEN-FILE IF DROP EXIT THEN {: f :}
  ML 198 f READ-LINE IF 2DROP ELSE IF
      ML SWAP FIELD M-HOST 80 PLACE-MAX  FIELD >N ?DUP IF TO M-PORT THEN  FIELD M-ID 40 PLACE-MAX
      FIELD M-TOPIC 120 PLACE-MAX  FIELD M-NAME 66 PLACE-MAX  FIELD M-PW 66 PLACE-MAX
      FIELD S" 1" COMPARE 0= TO MQTT-TLS  2DROP
    ELSE DROP THEN THEN
  f CLOSE-FILE DROP ;
: SAVE-MQ ( -- )
  MQ-CFG$ W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  M-HOST COUNT ML PLACE S" |" ML +PLACE M-PORT N>$ ML +PLACE S" |" ML +PLACE M-ID COUNT ML +PLACE
  S" |" ML +PLACE M-TOPIC COUNT ML +PLACE S" |" ML +PLACE M-NAME COUNT ML +PLACE S" |" ML +PLACE
  M-PW COUNT ML +PLACE S" |" ML +PLACE MQTT-TLS IF S" 1" ELSE S" 0" THEN ML +PLACE
  ML COUNT f WRITE-LINE DROP  f CLOSE-FILE DROP ;
: SETUP ( -- flag )
  S" The broker (a name or address)" M-HOST COUNT 79 ASK-EDIT 0= IF 2DROP FALSE EXIT THEN TRIM M-HOST 80 PLACE-MAX
  S" Its port (1883, or 8883 with TLS)" M-PORT N>$ 5 ASK-EDIT IF >N ?DUP IF TO M-PORT THEN ELSE 2DROP THEN
  M-PORT 8883 = TO MQTT-TLS
  S" This PicoCalc's client name" M-ID COUNT 39 ASK-EDIT IF TRIM M-ID 40 PLACE-MAX ELSE 2DROP THEN
  S" A user name (or nothing)" M-NAME COUNT 65 ASK-EDIT IF TRIM M-NAME 66 PLACE-MAX ELSE 2DROP THEN
  S" The password (or nothing)" M-PW COUNT 65 ASK-EDIT IF M-PW 66 PLACE-MAX ELSE 2DROP THEN
  S" The topic to hear (# is every one)" M-TOPIC COUNT 119 ASK-EDIT IF TRIM M-TOPIC 120 PLACE-MAX ELSE 2DROP THEN
  SAVE-MQ TRUE ;

\ ---------------------------------------------------------------- the messages
18 CONSTANT #HEARD   CREATE HEARD #HEARD 54 * ALLOT   0 VALUE H-AT   0 VALUE #H
: HEARD-LINE ( i -- addr )  #HEARD MOD 54 * HEARD + ;
: HEARD+ ( -- )   \ the message that came, as topic = message, the newest at the foot
  <$ MQTT-TOPIC $+ S"  = " $+ MQTT-MESSAGE 100 MIN $+ $>
  #H #HEARD < IF #H ELSE H-AT THEN HEARD-LINE 54 PLACE-MAX
  #H #HEARD < IF #H 1+ TO #H ELSE H-AT 1+ #HEARD MOD TO H-AT THEN ;
: DRAW-HEARD ( -- )
  BLACK TEXT-BG ! WHITE COLOR
  #HEARD 0 DO 0 I 3 + #H #HEARD < IF I ELSE H-AT I + THEN HEARD-LINE COUNT 53 AT-FIELD LOOP ;
: DRAW-MQ ( -- )
  BLACK FILL-SCREEN  <$ S" MQTT: " $+ M-HOST COUNT $+ $> TITLE-BAR
  BLACK TEXT-BG ! CYAN COLOR  0 1 <$ S" Hearing " $+ M-TOPIC COUNT $+ $> 53 AT-FIELD
  DRAW-HEARD  S" P publish, S topic, O broker, C clear, Esc" KEY-BAR ;
: SAY-WHY ( ior -- )  MQTT-ERROR$ NOTE-BAR GETKEY DROP ;
: CONNECT ( -- ior )
  S" Connecting..." NOTE-BAR
  M-NAME C@ IF M-NAME COUNT M-PW COUNT ELSE 0 0 0 0 THEN MQTT-USER
  M-HOST COUNT M-PORT M-ID COUNT MQTT-CONNECT ?DUP IF EXIT THEN
  M-TOPIC COUNT MQTT-SUBSCRIBE ;
: PUBLISH ( -- )
  S" Publish to topic" 0 0 119 ASK-EDIT 0= IF 2DROP EXIT THEN TRIM DUP 0= IF 2DROP EXIT THEN ML PLACE
  S" The message" 0 0 199 ASK-EDIT 0= IF 2DROP EXIT THEN
  ML COUNT MQTT-PUBLISH ?DUP IF SAY-WHY THEN ;
: LISTEN ( -- )
  S" Hear which topic? (# every one)" M-TOPIC COUNT 119 ASK-EDIT 0= IF 2DROP EXIT THEN TRIM
  M-TOPIC COUNT MQTT-UNSUBSCRIBE DROP  M-TOPIC 120 PLACE-MAX  SAVE-MQ
  M-TOPIC COUNT MQTT-SUBSCRIBE ?DUP IF SAY-WHY THEN ;
: MQ-LOOP ( -- )
  DRAW-MQ
  BEGIN
    MQTT-POLL IF HEARD+ DRAW-HEARD THEN
    MQTT-UP? 0= IF S" The broker has gone -- any key" NOTE-BAR GETKEY DROP EXIT THEN
    INKEY ?DUP IF >UPPER CASE
        [CHAR] P OF PUBLISH DRAW-MQ ENDOF
        [CHAR] S OF LISTEN DRAW-MQ ENDOF
        [CHAR] C OF 0 TO #H 0 TO H-AT DRAW-MQ ENDOF
        [CHAR] O OF MQTT-DISCONNECT SETUP DROP CONNECT ?DUP IF SAY-WHY EXIT THEN DRAW-MQ ENDOF
        K-ESC OF EXIT ENDOF
      ENDCASE
    ELSE 20 MS THEN
  AGAIN ;
: MQTT ( -- )
  APP-SCREEN  LOAD-MQ  0 TO #H  0 TO H-AT
  BLACK FILL-SCREEN S" MQTT" TITLE-BAR
  M-HOST C@ 0= IF SETUP 0= IF END-APP-SCREEN EXIT THEN THEN
  CONNECT ?DUP IF SAY-WHY  MQTT-DISCONNECT END-APP-SCREEN EXIT THEN
  MQ-LOOP  MQTT-DISCONNECT  END-APP-SCREEN ;
