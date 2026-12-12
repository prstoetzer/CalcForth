\ xfer.fs -- sending and receiving files over a link: a serial port, a
\ network connection, a Bluetooth link, an SSH session, or the console's own
\ serial links. XMODEM (checksum, CRC and 1K blocks), YMODEM (batches of
\ files with their names and sizes, and YMODEM-G), and plain text sent line
\ by line or captured. ZMODEM is in zmodem.fs and Kermit in kermit.fs, both
\ built on this.
\ CalcForth apps library.   REQUIRE apps/lib/xfer.fs
\
\   CONSOLE-PORT THROW TO XF-LINK      \ or a UART's, socket's or link's file id
\   S" notes.txt" XM-SEND ( ior )      S" in.txt" XM-RECEIVE ( ior )
\   S" a.fs b.fs" YM-SEND ( ior )      YM-RECEIVE ( ior )   \ into the current folder
\   S" notes.txt" AS-SEND ( ior )      S" log.txt" AS-CAPTURE ( ior )
\   XF-LINK CLOSE-FILE DROP
\
\ At the console, over its serial links (the USB-C port, the Pico's USB
\ port, telnet or a Bluetooth terminal), with a terminal program on the
\ computer that sends and receives files:
\   RX name    SX name    RB    SB name ...
\ An ior is 0, or -1 when the other end cancelled or gave up, or the
\ error from the file or the link. Brk stops a transfer (-28); so does Esc
\ on the PicoCalc's keyboard (-1, telling the other end). XF-FILES and
\ XF-TOTAL say how many files and bytes the last transfer moved.

REQUIRE apps/lib/util.fs
DECIMAL

\ ---------------------------------------------------------------- the link
0 VALUE XF-LINK                       \ the file id the bytes go over
1 CONSTANT SOH   2 CONSTANT STX   4 CONSTANT EOT   6 CONSTANT ACK
21 CONSTANT NAK  24 CONSTANT CAN  26 CONSTANT SUB

512 CONSTANT /XF-IN
CREATE XF-IN /XF-IN ALLOT   0 VALUE XF-IN#   0 VALUE XF-IN>
VARIABLE XF-STOP                      \ true once Esc was pressed
: XF-ESC? ( -- flag )   \ Esc on the PicoCalc's keyboard
  XF-STOP @ IF TRUE EXIT THEN
  KEY? IF EKEY K-ESC = IF TRUE XF-STOP ! THEN THEN  XF-STOP @ ;
: XF-INTR ( ior -- ior )  DUP -28 = IF THROW THEN ;   \ Brk stops the transfer at once
: XF-GET ( ms -- c | -1 )   \ the next byte, waiting up to ms for it; -1 if none came
  XF-IN> XF-IN# < IF DROP  XF-IN XF-IN> + C@  XF-IN> 1+ TO XF-IN> EXIT THEN
  1 MAX XF-LINK READ-TIMEOUT
  XF-IN /XF-IN XF-LINK READ-FILE XF-INTR IF DROP -1 EXIT THEN
  DUP 0= IF DROP -1 EXIT THEN
  TO XF-IN#  1 TO XF-IN>  XF-IN C@ ;
: XF-READY? ( -- flag )   \ has a byte come, so that XF-GET need not wait?
  XF-IN> XF-IN# < IF TRUE EXIT THEN  XF-LINK READ-AVAILABLE 0> ;
: XF-DRAIN ( ms -- )   \ forget what comes until the link has been quiet for ms
  0 TO XF-IN#  0 TO XF-IN>  BEGIN DUP XF-GET 0< UNTIL DROP ;

1100 CONSTANT /XF-OUT
CREATE XF-OUT /XF-OUT ALLOT   0 VALUE XF-OUT#
: XF-FLUSH ( -- )
  XF-OUT# IF XF-OUT XF-OUT# XF-LINK WRITE-FILE XF-INTR DROP  0 TO XF-OUT# THEN
  XF-LINK FLUSH-FILE DROP ;
: XF-PUT ( c -- )  XF-OUT XF-OUT# + C!  XF-OUT# 1+ TO XF-OUT#  XF-OUT# /XF-OUT = IF XF-FLUSH THEN ;
: XF-SEND ( c-addr u -- )  BOUNDS ?DO I C@ XF-PUT LOOP ;
: XF-CANCEL ( -- )   \ tell the other end to give up: CANs, then backspaces over them
  8 0 DO CAN XF-PUT LOOP  8 0 DO 8 XF-PUT LOOP  XF-FLUSH ;
: XF-START ( fileid -- )   \ a transfer begins over this link
  TO XF-LINK  0 TO XF-IN#  0 TO XF-IN>  0 TO XF-OUT#  FALSE XF-STOP ! ;

\ ---------------------------------------------------------------- progress
\ XF-SHOW is called as a file goes: its name, the bytes so far and its
\ size (-1 if not known). The library's own shows it on the screen.
DEFER XF-SHOW ( c-addr u done size -- )
CREATE XF-NAME 64 ALLOT
: XF-SCREEN ( c-addr u done size -- )
  {: done size :}  13 EMIT  40 MIN TYPE  ." : " done 0 U.R
  size 0< 0= IF ."  of " size 0 U.R THEN  ."  bytes  " ;
' XF-SCREEN IS XF-SHOW
0 VALUE XF-FILES   0 VALUE XF-BYTES   0 VALUE XF-TOTAL   \ files and bytes moved
: XF-COUNT ( u -- )  DUP XF-BYTES + TO XF-BYTES  XF-TOTAL + TO XF-TOTAL ;

\ ---------------------------------------------------------------- files
: XF-SCAN ( c-addr u char -- c-addr' u' )   \ from the first char, or nothing
  >R BEGIN DUP WHILE OVER C@ R@ <> WHILE 1 /STRING REPEAT THEN R> DROP ;
0 VALUE XF-FID
\ XF-DIR: the folder files received go into (a counted string, with no /
\ at the end); empty for the current folder
CREATE XF-DIR 128 ALLOT   0 XF-DIR C!
CREATE XF-PATH$ 200 ALLOT
: XF-PATH ( c-addr u -- c-addr' u' )   \ a name received, in XF-DIR
  XF-DIR C@ 0= IF EXIT THEN
  XF-DIR COUNT XF-PATH$ PLACE  S" /" XF-PATH$ +PLACE  XF-PATH$ +PLACE  XF-PATH$ COUNT ;
: XF-CLOSE ( -- )  XF-FID IF XF-FID CLOSE-FILE DROP 0 TO XF-FID THEN ;
: XF-OPEN-READ ( c-addr u -- ior )  R/O BIN OPEN-FILE SWAP TO XF-FID ;
: XF-OPEN-WRITE ( c-addr u -- ior )  XF-PATH W/O BIN CREATE-FILE SWAP TO XF-FID ;
\ XF-NEXT takes the next name from a list: names separated by spaces, unless
\ it is set to XF-ONE-NAME, which takes the whole list as one name (a path
\ with spaces in it, say)
DEFER XF-NEXT ( c-addr u -- c-addr2 u2 c-addr3 u3 )   ' NEXT-TOKEN IS XF-NEXT
: XF-ONE-NAME ( c-addr u -- c-addr2 0 c-addr u )  2DUP + 0 2SWAP ;
: XF-SIZE ( -- u )  XF-FID FILE-SIZE DROP D>S ;
: LAST-PART ( c-addr u -- c-addr' u' )   \ after the last / or \ (a name sent with its folders)
  2DUP BEGIN DUP WHILE 2DUP + 1- C@ DUP [CHAR] / = SWAP [CHAR] \ = OR 0= WHILE 1- REPEAT THEN
  NIP /STRING ;
\ a name from the other computer, made safe for the card: no folders, only
\ letters, digits, . - _ + ( ) and spaces, and at most 63 characters
CREATE SAFE$ 64 ALLOT
: SAFE-C? ( char -- flag )
  DUP [CHAR] 0 [CHAR] 9 1+ WITHIN  OVER [CHAR] A [CHAR] Z 1+ WITHIN OR
  OVER [CHAR] a [CHAR] z 1+ WITHIN OR  SWAP S" .-_+() " ROT XF-SCAN NIP 0<> OR ;
: SAFE-NAME ( c-addr u -- c-addr' u' )
  LAST-PART  DUP 0= IF 2DROP S" received.bin" THEN
  63 MIN  DUP SAFE$ C!  SAFE$ 1+ SWAP MOVE
  SAFE$ COUNT BOUNDS ?DO I C@ SAFE-C? 0= IF [CHAR] _ I C! THEN LOOP
  SAFE$ 1+ C@ [CHAR] . = IF [CHAR] _ SAFE$ 1+ C! THEN   \ no hidden names, no ".."
  SAFE$ COUNT ;

\ ---------------------------------------------------------------- XMODEM and YMODEM blocks
CREATE BLK 1030 ALLOT                 \ a block: its data, then its check
CREATE HELD-BLK 1024 ALLOT  0 VALUE HELD   \ XMODEM: the last block, held back
0 VALUE CRC?   FALSE VALUE XM-1K   0 VALUE YM-G   FALSE VALUE YM-STREAM   0 VALUE LEN
: ACK! ( -- )  ACK XF-PUT XF-FLUSH ;
: NAK! ( -- )  200 XF-DRAIN NAK XF-PUT XF-FLUSH ;
: SUM8 ( c-addr u -- u )  0 -ROT BOUNDS ?DO I C@ + LOOP 255 AND ;
: CHECK-SEND ( u -- )   \ the CRC or sum of the u bytes in BLK
  CRC? IF 0 BLK ROT CRC16  DUP 8 RSHIFT XF-PUT 255 AND XF-PUT
  ELSE BLK SWAP SUM8 XF-PUT THEN ;
: BLOCK-SEND ( n len -- )   \ block n, len bytes of BLK
  {: n len :}  len 1024 = IF STX ELSE SOH THEN XF-PUT
  n 255 AND DUP XF-PUT  255 XOR XF-PUT
  BLK len XF-SEND  len CHECK-SEND  XF-FLUSH ;
\ send block n until it is acknowledged: 0, or -1 if refused or cancelled
: BLOCK-OK ( n len -- ior )
  10 0 DO
    XF-ESC? IF XF-CANCEL 2DROP -1 UNLOOP EXIT THEN
    2DUP BLOCK-SEND  YM-G IF 2DROP 0 UNLOOP EXIT THEN
    BEGIN 10000 XF-GET DUP ACK = IF DROP 2DROP 0 UNLOOP EXIT THEN
      DUP CAN = IF DROP 2000 XF-GET CAN = IF 2DROP -1 UNLOOP EXIT THEN 0 THEN
      DUP NAK = SWAP 0< OR UNTIL
  LOOP 2DROP XF-CANCEL -1 ;
\ wait for the receiver to ask for a start: C for CRCs, G for YMODEM-G, NAK
\ for sums; true if it did
: START? ( ms -- flag )
  {: ms :}  0 TO YM-G
  BEGIN ms XF-GET DUP 0< IF DROP FALSE EXIT THEN
    DUP [CHAR] C = IF DROP TRUE TO CRC? TRUE EXIT THEN
    DUP [CHAR] G = IF DROP TRUE TO CRC? TRUE TO YM-G TRUE EXIT THEN
    DUP NAK = IF DROP FALSE TO CRC? TRUE EXIT THEN
    CAN = IF 2000 XF-GET CAN = IF FALSE EXIT THEN THEN
    XF-ESC? IF FALSE EXIT THEN
  AGAIN ;
: EOT-OK ( -- ior )   \ the end of a file: EOT until it is acknowledged
  10 0 DO EOT XF-PUT XF-FLUSH  5000 XF-GET ACK = IF 0 UNLOOP EXIT THEN LOOP -1 ;
\ the file's data, block after block from block 1; len is 128 or 1024
: DATA-SEND ( len -- ior )
  {: len | n :}  1 TO n  0 TO XF-BYTES
  BEGIN
    BLK len XF-FID READ-FILE ?DUP IF NIP EXIT THEN
    DUP 0= IF DROP 0 EXIT THEN
    BLK OVER + len 2 PICK - SUB FILL       \ the last block is padded
    n len BLOCK-OK ?DUP IF NIP EXIT THEN
    XF-COUNT  XF-NAME COUNT XF-BYTES XF-SIZE XF-SHOW
    n 1+ TO n
  AGAIN ;

\ receiving a block: its number, or -1 for a bad block, -2 for EOT, -3 for
\ cancelled, -4 for nothing at all
: BLOCK-GET ( ms -- n )
  XF-GET
  DUP SOH = IF DROP 128 ELSE  DUP STX = IF DROP 1024 ELSE
  DUP EOT = IF DROP -2 EXIT THEN
  DUP CAN = IF DROP 2000 XF-GET CAN = IF -3 ELSE -1 THEN EXIT THEN
  0< IF -4 ELSE -1 THEN EXIT  THEN THEN TO LEN
  1000 XF-GET  1000 XF-GET  OVER 255 XOR <> IF DROP -1 EXIT THEN
  LEN CRC? IF 2 ELSE 1 THEN + 0 DO
    1000 XF-GET DUP 0< IF 2DROP -1 UNLOOP EXIT THEN  BLK I + C!
  LOOP
  CRC? IF 0 BLK LEN 2 + CRC16 ELSE BLK LEN SUM8 BLK LEN + C@ - THEN
  IF DROP -1 THEN ;
\ ask for the first block: C for CRCs (G for YMODEM-G), then NAK for sums
: ASK ( -- )  CRC? IF YM-G IF [CHAR] G ELSE [CHAR] C THEN ELSE NAK THEN XF-PUT XF-FLUSH ;
: FIRST-BLOCK ( -- n )   \ CRCs first; a sender that does not start is asked for sums
  TRUE TO CRC?
  10 0 DO
    I 4 = YM-G 0= AND IF FALSE TO CRC? THEN
    ASK  3000 BLOCK-GET
    DUP -4 <> OVER -1 <> AND IF UNLOOP EXIT THEN DROP
    XF-ESC? IF -3 UNLOOP EXIT THEN
  LOOP -4 ;
: HOLD-WRITE ( last? -- ior )   \ write the block held back; the last loses its padding
  HELD 0= IF DROP 0 EXIT THEN
  HELD-BLK HELD ROT IF BEGIN DUP WHILE 2DUP + 1- C@ SUB = WHILE 1- REPEAT THEN THEN
  DUP HELD - XF-COUNT                 \ the padding was counted as it came: not now
  XF-FID WRITE-FILE  0 TO HELD ;
\ the data blocks of a file, the first of them (n) here already: size bytes,
\ or (-1) all of them less the padding at the end
: DATA-GET ( n size -- ior )
  {: n size | want tries eots :}  1 TO want  0 TO XF-BYTES  0 TO HELD
  BEGIN
    n -2 = IF   \ EOT: YMODEM refuses the first, to be sure of it
      size 0< 0= eots 0= AND IF 1 TO eots NAK XF-PUT XF-FLUSH ELSE
        size 0< IF TRUE HOLD-WRITE ?DUP IF EXIT THEN THEN  ACK! 0 EXIT THEN
    ELSE n -3 = IF -1 EXIT
    ELSE n 0< IF
      YM-G IF XF-CANCEL -1 EXIT THEN
      tries 1+ DUP TO tries 10 > IF XF-CANCEL -1 EXIT THEN
      NAK!
    ELSE n want 1- 255 AND = IF ACK!    \ that block again: it was acknowledged already
    ELSE n want 255 AND <> IF XF-CANCEL -1 EXIT THEN   \ we have lost our place
      0 TO tries  want 1+ TO want
      size 0< IF
        FALSE HOLD-WRITE ?DUP IF XF-CANCEL EXIT THEN
        BLK HELD-BLK LEN MOVE  LEN TO HELD  LEN XF-COUNT
      ELSE
        size XF-BYTES - LEN MIN 0 MAX  BLK OVER XF-FID WRITE-FILE ?DUP IF NIP XF-CANCEL EXIT THEN
        XF-COUNT
      THEN
      YM-G 0= IF ACK! THEN
      XF-NAME COUNT XF-BYTES size XF-SHOW
    THEN THEN THEN THEN
    XF-ESC? IF XF-CANCEL -1 EXIT THEN
    10000 BLOCK-GET TO n
  AGAIN ;

\ ---------------------------------------------------------------- XMODEM
\ The receiver cannot know a file's length: the last block's padding (^Z)
\ is taken off, so a file that ends in ^Z loses it. XM-1K: send 1K blocks
\ (XMODEM-1K) to a receiver that asks for CRCs; not every one takes them.
: XM-SEND ( c-addr u -- ior )
  2DUP LAST-PART XF-NAME 64 PLACE-MAX  XF-OPEN-READ ?DUP IF EXIT THEN
  0 TO XF-FILES  0 TO XF-TOTAL
  60000 START? 0= IF XF-CLOSE -1 EXIT THEN
  CRC? XM-1K AND IF 1024 ELSE 128 THEN DATA-SEND
  ?DUP IF XF-CLOSE EXIT THEN  EOT-OK  XF-CLOSE  DUP 0= IF 1 TO XF-FILES THEN ;
: XM-RECEIVE ( c-addr u -- ior )
  2DUP LAST-PART XF-NAME 64 PLACE-MAX  XF-OPEN-WRITE ?DUP IF EXIT THEN
  0 TO XF-FILES  0 TO XF-TOTAL  0 TO YM-G
  FIRST-BLOCK DUP -4 = IF DROP XF-CLOSE -1 EXIT THEN
  -1 DATA-GET  XF-CLOSE  DUP 0= IF 1 TO XF-FILES THEN ;

\ ---------------------------------------------------------------- YMODEM
\ Block 0 names each file and gives its size; an empty block 0 ends the
\ batch. YM-STREAM: ask for YMODEM-G, which needs a link that loses nothing.
: YM-SIZE ( -- u )   \ the decimal number after the name in block 0
  BLK LEN 0 XF-SCAN 1 /STRING  0 0 2SWAP >NUMBER 2DROP D>S ;
: YM-ONE ( c-addr u -- ior )   \ one file of a batch
  2DUP LAST-PART XF-NAME 64 PLACE-MAX  XF-OPEN-READ ?DUP IF EXIT THEN
  60000 START? 0= IF XF-CLOSE -1 EXIT THEN
  BLK 128 ERASE  XF-NAME COUNT BLK SWAP MOVE
  XF-SIZE N>$ BLK XF-NAME C@ + 1+ SWAP MOVE
  0 128 BLOCK-OK ?DUP IF XF-CLOSE EXIT THEN
  60000 START? 0= IF XF-CLOSE -1 EXIT THEN
  1024 DATA-SEND ?DUP IF XF-CLOSE EXIT THEN
  EOT-OK  XF-CLOSE  DUP 0= IF XF-FILES 1+ TO XF-FILES THEN ;
: YM-SEND ( c-addr u -- ior )   \ the names, separated by spaces
  0 TO XF-FILES  0 TO XF-TOTAL
  BEGIN XF-NEXT DUP WHILE YM-ONE ?DUP IF NIP NIP EXIT THEN REPEAT 2DROP 2DROP
  60000 START? 0= IF -1 EXIT THEN
  BLK 128 ERASE  0 128 BLOCK-OK ;
: YM-RECEIVE ( -- ior )   \ every file of a batch, into the current folder
  0 TO XF-FILES  0 TO XF-TOTAL
  BEGIN
    YM-STREAM TO YM-G  FIRST-BLOCK
    DUP -4 = OVER -3 = OR IF DROP -1 EXIT THEN
    DUP 0<> IF DROP XF-CANCEL -1 EXIT THEN DROP
    BLK C@ 0= IF ACK! 0 EXIT THEN          \ the empty block 0: the end
    BLK LEN 2DUP 0 XF-SCAN NIP - SAFE-NAME 2DUP XF-NAME 64 PLACE-MAX
    XF-OPEN-WRITE IF XF-CANCEL -1 EXIT THEN
    YM-SIZE  ACK!  ASK  10000 BLOCK-GET SWAP DATA-GET
    XF-CLOSE  ?DUP IF EXIT THEN
    XF-FILES 1+ TO XF-FILES
  AGAIN ;

\ ---------------------------------------------------------------- plain text
\ AS-SEND sends a text file a line at a time, each ended with AS-EOL (13,
\ a CR; 10 for a LF, -1 for both), waiting AS-DELAY ms after each for a slow
\ receiver. AS-CAPTURE keeps what comes in a file until Esc, or until
\ nothing has come for AS-QUIET ms.
0 VALUE AS-DELAY   60000 VALUE AS-QUIET   13 VALUE AS-EOL
: EOL-SEND ( -- )  AS-EOL 0< IF 13 XF-PUT 10 XF-PUT ELSE AS-EOL XF-PUT THEN ;
: AS-SEND ( c-addr u -- ior )
  2DUP LAST-PART XF-NAME 64 PLACE-MAX  XF-OPEN-READ ?DUP IF EXIT THEN
  0 TO XF-BYTES  0 TO XF-TOTAL  0 TO XF-FILES
  BEGIN BLK 1000 XF-FID READ-LINE ?DUP IF NIP NIP XF-CLOSE EXIT THEN WHILE
    BLK OVER XF-SEND  EOL-SEND  XF-FLUSH  1+ XF-COUNT
    XF-NAME COUNT XF-BYTES XF-SIZE XF-SHOW
    AS-DELAY ?DUP IF MS THEN
    XF-ESC? IF XF-CLOSE -1 EXIT THEN
  REPEAT DROP XF-CLOSE 1 TO XF-FILES 0 ;
: AS-CAPTURE ( c-addr u -- ior )
  2DUP LAST-PART XF-NAME 64 PLACE-MAX  XF-OPEN-WRITE ?DUP IF EXIT THEN
  0 TO XF-BYTES  0 TO XF-TOTAL  0 TICKS {: n last :}
  BEGIN
    100 XF-GET DUP 0< 0= IF
      BLK n + C!  n 1+ TO n  TICKS TO last
      n 1024 = IF BLK n XF-FID WRITE-FILE ?DUP IF XF-CLOSE EXIT THEN n XF-COUNT 0 TO n THEN
    ELSE DROP THEN
    XF-ESC?  TICKS last - AS-QUIET > OR
  UNTIL
  BLK n XF-FID WRITE-FILE  n XF-COUNT  XF-CLOSE  1 TO XF-FILES ;

\ ---------------------------------------------------------------- at the console
\ The console's serial links carry the transfer while it lasts; what the
\ console prints meanwhile stays on the screen.
: VIA-CONSOLE ( c-addr u xt -- ior )
  CONSOLE-PORT THROW XF-START  0 TO XF-FILES  0 TO XF-TOTAL
  CATCH ?DUP IF NIP NIP THEN
  XF-CLOSE  XF-LINK CLOSE-FILE DROP  0 TO XF-LINK ;
: XF-REPORT ( ior -- )
  CR ?DUP IF ." Transfer stopped: " DUP ERROR$ TYPE ."  (" 0 .R ." )"
  ELSE XF-FILES 0 .R ."  file(s), " XF-TOTAL 0 .R ."  bytes" THEN CR ;
: YM-RECEIVE2 ( c-addr u -- ior )  2DROP YM-RECEIVE ;
: RX ( "name" -- )  PARSE-NAME ['] XM-RECEIVE VIA-CONSOLE XF-REPORT ;
: SX ( "name" -- )  PARSE-NAME ['] XM-SEND VIA-CONSOLE XF-REPORT ;
: RB ( -- )  0 0 ['] YM-RECEIVE2 VIA-CONSOLE XF-REPORT ;
: SB ( "name ..." -- )  0 PARSE ['] YM-SEND VIA-CONSOLE XF-REPORT ;
