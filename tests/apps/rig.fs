\ rig.fs -- the commands of apps/lib/rig.fs, byte for byte: Icom CI-V (one
\ VFO, and a satellite radio's bands), Yaesu's five-byte CAT (FT-817,
\ FT-847), Yaesu's and Kenwood's text commands; a radio that is not there;
\ and a Bluetooth LE adapter's connection, opened and closed.
\ From the repository root:   build/host32/calcforth -q tests/apps/rig.fs

REQUIRE apps/lib/require.fs
INCLUDE tests/apps/harness.fs
INCLUDE apps/lib/rig.fs
DECIMAL

CREATE WANT 40 ALLOT   0 VALUE #WANT
: B, ( b -- )  WANT #WANT + C!  #WANT 1+ TO #WANT ;
: S, ( c-addr u -- )  BOUNDS ?DO I C@ B, LOOP ;
: CMD? ( c-addr u -- )   \ the command built is WANT
  CMD #CMD WANT #WANT COMPARE 0= -ROT CHECK  0 TO #WANT ;

$A2 TO CIV-ADDR
145.8E6 CIV-FREQ  $FE B, $FE B, $A2 B, $E0 B, $05 B, $00 B, $00 B, $80 B, $45 B, $01 B, $FD B,
S" CI-V: 145.800000 MHz" CMD?
10489.55E6 CIV-FREQ  $FE B, $FE B, $A2 B, $E0 B, $05 B, $00 B, $00 B, $55 B, $89 B, $04 B, $FD B,
S" CI-V: 10 GHz (QO-100's downlink): the GHz digit of ten" CMD?
435.123456E6 CIV-FREQ  $FE B, $FE B, $A2 B, $E0 B, $05 B, $56 B, $34 B, $12 B, $35 B, $04 B, $FD B,
S" CI-V: every digit to the hertz" CMD?
TRUE CIV-BAND  $FE B, $FE B, $A2 B, $E0 B, $07 B, $D1 B, $FD B,  S" CI-V: the sub band" CMD?
145.8E6 $01 CAT-FREQ  $14 B, $58 B, $00 B, $00 B, $01 B,  S" FT-817: 14 58 00 00 01" CMD?
435.30012E6 $21 CAT-FREQ  $43 B, $53 B, $00 B, $12 B, $21 B,  S" FT-847: satellite TX, to 10 Hz" CMD?
145.8E6 S" FA" 9 TEXT-FREQ  S" FA145800000;" S,  S" Yaesu text: FA145800000;" CMD?
145.8E6 S" FB" 11 TEXT-FREQ  S" FB00145800000;" S,  S" Kenwood: FB00145800000;" CMD?
ICOM-SAT  145.8E6 RIG-DOWN -21 = S" no port: -21" CHECK
RIG-NAME S" Icom satellite" COMPARE 0= S" the radio's name" CHECK
0 TO KIND  145.8E6 RIG-UP -21 = S" no kind of radio: -21" CHECK

\ a Bluetooth LE adapter, with stand-ins for the Pico 2 W's words: the
\ connection is kept under the port and closed with it, or at once if the
\ device has no serial service
0 VALUE CLOSED   0 VALUE SERIAL-ERR
: BT-LE-OPEN ( c-addr u -- conn ior )  2DROP 3 0 ;
: BT-BLE-SERIAL ( conn -- fileid ior )  DROP 0 SERIAL-ERR ;
: BT-LE-CLOSE ( conn -- )  TO CLOSED ;
INCLUDE apps/lib/rig.fs
S" AA:BB:CC:DD:EE:FF" RIG-BLE 0= RIG-CONN 3 = AND S" BLE: connected, the connection kept" CHECK
RIG-CLOSE CLOSED 3 = RIG-CONN 0= AND S" BLE: RIG-CLOSE closes the connection" CHECK
0 TO CLOSED  -400 TO SERIAL-ERR
S" AA:BB:CC:DD:EE:FF" RIG-BLE -400 = CLOSED 3 = AND RIG 0= AND S" BLE: no serial service, connection closed" CHECK

CR .( rig checks: ) #PASSED @ . .( passed, ) #FAILED @ . .( failed) CR
DEPTH 0= FDEPTH 0= AND 0= [IF] .( FAIL: stacks not empty ) .S F.S CR [THEN]
