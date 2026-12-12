\ mqtt.fs -- apps/lib/mqtt.fs against servers.py's broker, on the host-net
\ build:  calcforth -q mqtt.fs   (run.sh runs it)
S" CalcLab" S" forth2012" WIFI-CONNECT THROW
REQUIRE apps/lib/mqtt.fs
S" test.lan" 1883 S" picocalc-test" MQTT-CONNECT .( connect: ) . CR
S" lab/#" MQTT-SUBSCRIBE .( subscribe: ) . CR
S" hello over MQTT" S" lab/one" MQTT-PUBLISH .( publish: ) . CR
: HEAR ( ms -- )   \ the messages that come in so long
  TICKS + BEGIN DUP TICKS - 0> WHILE
    MQTT-POLL IF ." heard " MQTT-TOPIC TYPE ."  = " MQTT-MESSAGE TYPE CR THEN 10 MS
  REPEAT DROP ;
2000 HEAR
CREATE BIG 600 ALLOT  BIG 600 CHAR x FILL
BIG 600 S" lab/big" MQTT-PUBLISH .( big: ) . CR
: HEAR-SIZE ( ms -- )
  TICKS + BEGIN DUP TICKS - 0> WHILE
    MQTT-POLL IF ." heard " MQTT-TOPIC TYPE ."  of " #MQ-M . CR THEN 10 MS
  REPEAT DROP ;
2000 HEAR-SIZE
S" not heard" S" elsewhere/x" MQTT-PUBLISH DROP  1000 HEAR
TICKS 31000 - TO LAST-SENT  500 HEAR   \ a keep-alive ping is due
.( up: ) MQTT-UP? . CR
MQTT-DISCONNECT .( up after: ) MQTT-UP? . CR
S" n0call" S" wrong" MQTT-USER
S" test.lan" 1883 S" picocalc-bad" MQTT-CONNECT DUP .( bad login: ) . MQTT-REASON . MQTT-ERROR$ TYPE CR
S" n0call" S" made-up pw" MQTT-USER
S" test.lan" 1883 S" picocalc-good" MQTT-CONNECT .( good login: ) . CR
MQTT-DISCONNECT
