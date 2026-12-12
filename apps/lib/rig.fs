\ rig.fs -- tuning a radio from a program: Icom's CI-V, Yaesu's CAT (the
\ FT-817 family's five-byte commands, the FT-847's satellite ones, and the
\ text commands of the FT-991 and later) and Kenwood's, over a serial port
\ (one-wire for CI-V: the same pin to send and hear) or a Bluetooth LE
\ serial adapter (the Nordic UART service, or an HM-10's), such as a BLE
\ CI-V adapter.
\ CalcForth apps library.   REQUIRE apps/lib/rig.fs
\
\   ICOM-SAT  $A2 TO CIV-ADDR  19200 28 28 RIG-UART THROW
\   145.950E6 RIG-DOWN THROW   435.300E6 RIG-UP THROW   RIG-CLOSE
\
\ RIG-DOWN tunes the receiver, RIG-UP the transmitter: for Icom's satellite
\ radios, the main and sub bands (UP-ON-MAIN TRUE swaps them, as the
\ IC-9700 has it in satellite mode); for the FT-847, its satellite RX and
\ TX; for Kenwood and the Yaesu text commands, VFO A and VFO B; the
\ single-VFO kinds tune their one VFO with RIG-DOWN and ignore RIG-UP.
\ Frequencies are in hertz, as floats (up to 9.99 GHz for CI-V).

DECIMAL

0 VALUE RIG                  \ the port, 0 when there is none
0 VALUE RIG-CONN             \ the Bluetooth LE connection under it, 0 when there is none
0 VALUE KIND                 \ 1 Icom, 2 Icom satellite, 3 FT-817 family, 4 FT-847, 5 Yaesu text, 6 Kenwood
$94 VALUE CIV-ADDR           \ the radio's CI-V address
FALSE VALUE UP-ON-MAIN       \ Icom satellite: the uplink on the main band
: ICOM ( -- )  1 TO KIND ;       : ICOM-SAT ( -- )  2 TO KIND ;
: FT817 ( -- )  3 TO KIND ;      : FT847 ( -- )  4 TO KIND ;
: YAESU ( -- )  5 TO KIND ;      : KENWOOD ( -- )  6 TO KIND ;
: RIG-NAME ( -- c-addr u )
  KIND CASE 1 OF S" Icom" ENDOF 2 OF S" Icom satellite" ENDOF 3 OF S" Yaesu FT-817" ENDOF
    4 OF S" Yaesu FT-847" ENDOF 5 OF S" Yaesu" ENDOF 6 OF S" Kenwood" ENDOF S" no radio" ROT ENDCASE ;

\ ---------------------------------------------------------------- the commands
CREATE CMD 40 ALLOT   0 VALUE #CMD
: C+ ( b -- )  #CMD 40 < IF CMD #CMD + C!  #CMD 1+ TO #CMD ELSE DROP THEN ;
: S+ ( c-addr u -- )  BOUNDS ?DO I C@ C+ LOOP ;
CREATE DIGITS 11 ALLOT
: >DIGITS ( F: hz -- )   \ eleven decimal digits of the frequency, in DIGITS
  FROUND F>D <# 11 0 DO # LOOP #> DIGITS SWAP MOVE ;
: DIGIT ( i -- n )  DIGITS + C@ [CHAR] 0 - ;
: PAIR ( i -- b )   \ digits i and i+1 as one BCD byte
  DUP DIGIT 4 LSHIFT SWAP 1+ DIGIT OR ;
: CIV-START ( -- )  0 TO #CMD  $FE C+ $FE C+  CIV-ADDR C+  $E0 C+ ;
: CIV-FREQ ( F: hz -- )   \ set the frequency: command 05, ten digits, the lowest pair first
  >DIGITS  CIV-START  $05 C+  9 PAIR C+ 7 PAIR C+ 5 PAIR C+ 3 PAIR C+ 1 PAIR C+  $FD C+ ;
: CIV-BAND ( sub? -- )   \ choose the main band (07 D0) or the sub band (07 D1)
  CIV-START  $07 C+  IF $D1 ELSE $D0 THEN C+  $FD C+ ;
: CAT-FREQ ( op -- ) ( F: hz -- )   \ Yaesu's five bytes: eight digits of 10 Hz, the highest first
  >DIGITS  0 TO #CMD  2 PAIR C+ 4 PAIR C+ 6 PAIR C+ 8 PAIR C+  C+ ;
: TEXT-FREQ ( c-addr u n -- ) ( F: hz -- )   \ FA or FB, the last n digits, ;
  >DIGITS  0 TO #CMD  >R S+  DIGITS 11 + R@ - R> S+  [CHAR] ; C+ ;

\ ---------------------------------------------------------------- sending
: RIG-SEND ( -- ior )   \ the command in CMD, to the radio
  RIG 0= IF -21 EXIT THEN
  CMD #CMD RIG WRITE-FILE ?DUP IF EXIT THEN  RIG FLUSH-FILE ;
: ICOM-SAT-TUNE ( up? -- ior ) ( F: hz -- )   \ the band, its frequency, then the main band again
  UP-ON-MAIN XOR CIV-BAND RIG-SEND ?DUP IF FDROP EXIT THEN
  CIV-FREQ RIG-SEND ?DUP IF EXIT THEN
  FALSE CIV-BAND RIG-SEND ;
: RIG-TUNE ( up? -- ior ) ( F: hz -- )   \ the receiver's (false) or the transmitter's (true) frequency
  KIND CASE
    1 OF IF FDROP 0 EXIT THEN CIV-FREQ RIG-SEND ENDOF
    2 OF ICOM-SAT-TUNE ENDOF
    3 OF IF FDROP 0 EXIT THEN $01 CAT-FREQ RIG-SEND ENDOF
    4 OF IF $21 ELSE $11 THEN CAT-FREQ RIG-SEND ENDOF
    5 OF IF S" FB" ELSE S" FA" THEN 9 TEXT-FREQ RIG-SEND ENDOF
    6 OF IF S" FB" ELSE S" FA" THEN 11 TEXT-FREQ RIG-SEND ENDOF
    NIP FDROP -21 SWAP
  ENDCASE ;
: RIG-DOWN ( F: hz -- ) ( -- ior )  FALSE RIG-TUNE ;
: RIG-UP ( F: hz -- ) ( -- ior )  TRUE RIG-TUNE ;

\ ---------------------------------------------------------------- the port
: RIG-CLOSE ( -- )   \ the port, and the Bluetooth connection under it
  RIG ?DUP IF CLOSE-FILE DROP 0 TO RIG THEN
  [DEFINED] BT-LE-CLOSE [IF] RIG-CONN ?DUP IF BT-LE-CLOSE 0 TO RIG-CONN THEN [THEN] ;
: RIG-UART ( baud tx rx -- ior )   \ a serial port; tx = rx for a one-wire bus (CI-V)
  RIG-CLOSE  UART-OPEN ?DUP IF NIP EXIT THEN  TO RIG  0 ;
[DEFINED] BT-LE-OPEN [IF]
: RIG-BLE ( c-addr u -- ior )   \ a Bluetooth LE serial adapter, by its address
  RIG-CLOSE  [DEFINED] BT? [IF] BT? 0= IF BT-ON THEN [THEN]
  BT-LE-OPEN ?DUP IF NIP EXIT THEN
  DUP BT-BLE-SERIAL ?DUP IF NIP SWAP BT-LE-CLOSE EXIT THEN
  TO RIG  TO RIG-CONN  0 ;
[ELSE]
: RIG-BLE ( c-addr u -- ior )  2DROP -21 ;
[THEN]
