\ zmodem.fs -- ZMODEM, sending and receiving, over any link xfer.fs uses:
\ CRC-32 (CRC-16 with a receiver that has no CRC-32), streaming without
\ waiting for acknowledgements, carrying a file on from where a broken
\ transfer stopped, and control characters escaped for links that eat them.
\ Terminal programs that know ZMODEM start receiving by themselves when it
\ begins.
\ CalcForth apps library.   REQUIRE apps/lib/zmodem.fs
\
\   CONSOLE-PORT THROW XF-START       \ or a UART's, socket's or link's file id
\   S" a.fs b.fs" ZM-SEND ( ior )    ZM-RECEIVE ( ior )   \ into the current folder
\
\ At the console, over its serial links:   RZ    SZ name ...
\ ZM-ESCAPE (false): escape every control character, for a link such as
\ telnet that eats some. ZM-WINDOW (0): how far, in bytes, a sender may get
\ ahead of the acknowledgements, for a link that can lose bytes when the
\ card is slow (a UART); 0 for no limit. ZM-RESUME (false): a file sent may
\ be carried on at the other end from the length it has there already.

REQUIRE apps/lib/xfer.fs
DECIMAL

42 CONSTANT ZPAD   65 CONSTANT ZBIN   66 CONSTANT ZHEX   67 CONSTANT ZBIN32   \ ZDLE is CAN, 24
0 CONSTANT ZRQINIT   1 CONSTANT ZRINIT   2 CONSTANT ZSINIT   3 CONSTANT ZACK
4 CONSTANT ZFILE     5 CONSTANT ZSKIP    6 CONSTANT ZNAK     7 CONSTANT ZABORT
8 CONSTANT ZFIN      9 CONSTANT ZRPOS   10 CONSTANT ZDATA   11 CONSTANT ZEOF
12 CONSTANT ZFERR   13 CONSTANT ZCRC    14 CONSTANT ZCHALLENGE   16 CONSTANT ZCAN
18 CONSTANT ZCOMMAND
104 CONSTANT ZCRCE   105 CONSTANT ZCRCG   106 CONSTANT ZCRCQ   107 CONSTANT ZCRCW
FALSE VALUE ZM-ESCAPE   0 VALUE ZM-WINDOW   FALSE VALUE ZM-RESUME

\ ---------------------------------------------------------------- headers
CREATE ZH 4 ALLOT                      \ a header's four bytes, ZP0 first
CREATE ZHB 5 ALLOT   CREATE ZE 1 ALLOT
: Z4@ ( -- u )  0 4 0 DO ZH 3 I - + C@ SWAP 8 LSHIFT OR LOOP ;   \ a position: ZP0 is the low byte
: Z4! ( u -- )  4 0 DO DUP 255 AND ZH I + C! 8 RSHIFT LOOP DROP ;
: ZFLAGS ( -- u )  ZH 3 + C@ ;         \ ZF0, the flags byte

\ what goes escaped: ZDLE, DLE, XON and XOFF (and with their top bits set);
\ every control character when either end asked for it
CREATE ZESC 256 ALLOT   FALSE VALUE ZCTL   TRUE VALUE ZC32   VARIABLE ZLAST
: ZESC-SET ( -- )
  ZESC 256 ERASE
  ZM-ESCAPE ZCTL OR IF 32 0 DO TRUE ZESC I + C!  TRUE ZESC I + 128 + C! LOOP
    TRUE ZESC 127 + C!  TRUE ZESC 255 + C! THEN
  24 16 17 19 152 144 145 147  8 0 DO TRUE SWAP ZESC + C! LOOP ;
: ZPUT ( c -- )   \ a byte of a binary header or of data, escaped as needed
  DUP ZESC + C@  OVER 127 AND 13 = ZLAST @ 127 AND 64 = AND OR IF   \ (a CR after @ too)
    CAN XF-PUT
    DUP 127 = IF 108 ELSE DUP 255 = IF 109 ELSE DUP 64 XOR THEN THEN XF-PUT
  ELSE DUP XF-PUT THEN
  ZLAST ! ;
: HEX2 ( u -- )  DUP 4 RSHIFT S" 0123456789abcdef" DROP + C@ XF-PUT
  15 AND S" 0123456789abcdef" DROP + C@ XF-PUT ;
: ZHEX-SEND ( type -- )   \ the header in ZH, in hex
  {: t :}  t ZHB C!  ZH ZHB 1+ 4 MOVE
  ZPAD XF-PUT ZPAD XF-PUT CAN XF-PUT ZHEX XF-PUT
  ZHB 5 BOUNDS DO I C@ HEX2 LOOP
  0 ZHB 5 CRC16  DUP 8 RSHIFT HEX2  255 AND HEX2
  13 XF-PUT 138 XF-PUT
  t ZACK <> t ZFIN <> AND IF 17 XF-PUT THEN  XF-FLUSH ;
: ZBIN-SEND ( type -- )   \ the header in ZH, in binary
  ZHB C!  ZH ZHB 1+ 4 MOVE  0 ZLAST !
  ZPAD XF-PUT CAN XF-PUT  ZC32 IF ZBIN32 ELSE ZBIN THEN XF-PUT
  ZHB 5 BOUNDS DO I C@ ZPUT LOOP
  ZC32 IF 0 ZHB 5 CRC32  4 0 DO DUP 255 AND ZPUT 8 RSHIFT LOOP DROP
  ELSE 0 ZHB 5 CRC16  DUP 8 RSHIFT ZPUT 255 AND ZPUT THEN ;
: ZPOS-SEND ( pos type -- )  SWAP Z4! ZHEX-SEND ;

\ the next byte of a binary header or of data, with its escape undone: a
\ byte, or 256 plus the frame end after ZDLE (ZCRCE..ZCRCW), or -1 when
\ nothing came, -2 when the other end cancelled, -3 for a bad escape
: Z-RAW ( ms -- c )   \ a byte, but not the XON and XOFF of flow control
  BEGIN DUP XF-GET DUP 17 = OVER 19 = OR OVER 145 = OR OVER 147 = OR WHILE DROP REPEAT NIP ;
: ZGET ( ms -- n )
  DUP Z-RAW DUP CAN <> IF NIP EXIT THEN DROP
  1 {: ms cans :}
  BEGIN ms Z-RAW DUP CAN = WHILE DROP  cans 1+ TO cans  cans 4 > IF -2 EXIT THEN REPEAT
  DUP 0< IF EXIT THEN
  DUP ZCRCE ZCRCW 1+ WITHIN IF 256 + EXIT THEN
  DUP 108 = IF DROP 127 EXIT THEN   DUP 109 = IF DROP 255 EXIT THEN
  DUP 96 AND 64 = IF 64 XOR EXIT THEN
  DROP -3 ;

: HEXD ( c -- n | -1 )   \ a hex digit's value
  DUP [CHAR] 0 [CHAR] 9 1+ WITHIN IF [CHAR] 0 - EXIT THEN
  32 OR DUP [CHAR] a [CHAR] f 1+ WITHIN IF [CHAR] a - 10 + EXIT THEN  DROP -1 ;
: HEXB ( -- u | -1 )   \ two hex digits
  1000 XF-GET HEXD  1000 XF-GET HEXD  OVER 0< OVER 0< OR IF 2DROP -1 EXIT THEN  SWAP 4 LSHIFT OR ;
\ a header: its type, with ZH filled; -1 if none came within ms, -2 if the
\ other end cancelled, -3 for a damaged one
: ZHEADER ( ms -- type )
  {: ms | cans junk :}
  BEGIN   \ up to ZPAD; five CANs in a row cancel
    ms XF-GET DUP 0< IF EXIT THEN
    DUP CAN = IF cans 1+ TO cans  cans 4 > IF DROP -2 EXIT THEN ELSE 0 TO cans THEN
    junk 1+ TO junk  junk 4000 > IF DROP -1 EXIT THEN   \ a long run of nothing useful
    ZPAD =
  UNTIL
  BEGIN 1000 Z-RAW DUP ZPAD = WHILE DROP REPEAT
  CAN <> IF -3 EXIT THEN
  1000 Z-RAW CASE
    ZHEX OF
      5 0 DO HEXB DUP 0< IF DROP -3 UNLOOP EXIT THEN ZHB I + C! LOOP
      HEXB HEXB  OVER 0< OVER 0< OR IF 2DROP -3 EXIT THEN  SWAP 8 LSHIFT OR
      0 ZHB 5 CRC16 <> IF -3 EXIT THEN
      100 XF-GET 13 = IF 100 XF-GET DROP THEN   \ the CR and LF after it
    ENDOF
    ZBIN OF
      7 0 DO 1000 ZGET DUP 0 256 WITHIN 0= IF -3 UNLOOP EXIT THEN BLK I + C! LOOP
      0 BLK 7 CRC16 IF -3 EXIT THEN  BLK ZHB 5 MOVE  FALSE TO ZC32
    ENDOF
    ZBIN32 OF
      9 0 DO 1000 ZGET DUP 0 256 WITHIN 0= IF -3 UNLOOP EXIT THEN BLK I + C! LOOP
      0 BLK 5 CRC32  BLK 5 + 0 4 0 DO OVER 3 I - + C@ SWAP 8 LSHIFT OR LOOP NIP
      <> IF -3 EXIT THEN  BLK ZHB 5 MOVE  TRUE TO ZC32
    ENDOF
    DROP -3 EXIT
  ENDCASE
  ZHB 1+ ZH 4 MOVE  ZHB C@ ;

\ ---------------------------------------------------------------- data subpackets
2048 CONSTANT /ZBUF
CREATE ZBUF /ZBUF ALLOT   0 VALUE ZN
: ZDATA-SEND ( c-addr u end -- )   \ bytes, then ZDLE end and the CRC
  {: a u e :}
  a u BOUNDS ?DO I C@ ZPUT LOOP
  CAN XF-PUT e XF-PUT  e ZE C!  0 ZLAST !
  ZC32 IF 0 a u CRC32 ZE 1 CRC32  4 0 DO DUP 255 AND ZPUT 8 RSHIFT LOOP DROP
  ELSE 0 a u CRC16 ZE 1 CRC16  DUP 8 RSHIFT ZPUT 255 AND ZPUT THEN
  e ZCRCW = IF 17 XF-PUT THEN  e ZCRCG <> IF XF-FLUSH THEN ;
\ a subpacket into ZBUF (ZN bytes): its frame end, or -1 for a damaged one,
\ -2 cancelled, -3 nothing came
: ZDATA-GET ( -- end )
  0 TO ZN
  BEGIN 5000 ZGET
    DUP -1 = IF DROP -3 EXIT THEN   DUP -2 = IF EXIT THEN   DUP 0< IF DROP -1 EXIT THEN
    DUP 255 > IF 256 - {: e :}
      ZC32 IF 4 ELSE 2 THEN 0 DO 1000 ZGET DUP 0 256 WITHIN 0= IF DROP -1 UNLOOP EXIT THEN ZHB I + C! LOOP
      e ZE C!
      ZC32 IF 0 ZBUF ZN CRC32 ZE 1 CRC32  0 4 0 DO ZHB 3 I - + C@ SWAP 8 LSHIFT OR LOOP <>
      ELSE 0 ZBUF ZN CRC16 ZE 1 CRC16 ZHB C@ 8 LSHIFT ZHB 1+ C@ OR <> THEN
      IF -1 ELSE e THEN EXIT
    THEN
    ZN /ZBUF < IF ZBUF ZN + C!  ZN 1+ TO ZN ELSE DROP -1 EXIT THEN
  AGAIN ;
: ZCANCEL ( -- )  XF-CANCEL ;

\ ---------------------------------------------------------------- receiving
0 VALUE ZAT   0 VALUE ZSIZE
: ZRINIT-SEND ( -- )   \ full duplex, overlapped writes, CRC-32; escaping if wanted
  ZM-WINDOW Z4!  1 2 OR 32 OR  ZM-ESCAPE IF 64 OR THEN  ZH 3 + C!  ZRINIT ZHEX-SEND ;
\ a ZFILE's subpacket: the name, then its length (and more) in decimal
: ZFILE-INFO ( -- c-addr u size )
  ZBUF ZN 2DUP 0 XF-SCAN NIP -  ZBUF ZN 0 XF-SCAN 1 /STRING  0 0 2SWAP >NUMBER 2DROP D>S ;
\ open the file for a ZFILE: from its start, or (if the sender allows) after
\ what a broken transfer left of it
: ZOPEN ( c-addr u size resume? -- ior )
  {: size resume? :}  SAFE-NAME 2DUP XF-NAME 64 PLACE-MAX  size TO ZSIZE  0 TO ZAT
  resume? IF 2DUP XF-PATH R/W BIN OPEN-FILE 0= IF
      DUP FILE-SIZE DROP D>S DUP size < IF
        TO ZAT  TO XF-FID  2DROP  ZAT S>D XF-FID REPOSITION-FILE EXIT THEN
      DROP CLOSE-FILE DROP
    ELSE DROP THEN THEN
  XF-OPEN-WRITE ;
\ the data of a file, after a ZDATA header that was where we are: 0 to go
\ back to waiting for a header, or an ior
: ZTAKE ( -- ior )
  BEGIN
    ZDATA-GET DUP 0< IF
      -2 = IF -1 EXIT THEN
      ZAT ZRPOS ZPOS-SEND  0 EXIT THEN   \ damaged: ask for it again from here
    ZBUF ZN XF-FID WRITE-FILE ?DUP IF NIP ZCANCEL EXIT THEN
    ZN DUP ZAT + TO ZAT  XF-COUNT  XF-NAME COUNT ZAT ZSIZE XF-SHOW
    CASE
      ZCRCW OF ZAT ZACK ZPOS-SEND 0 EXIT ENDOF
      ZCRCQ OF ZAT ZACK ZPOS-SEND ENDOF
      ZCRCE OF 0 EXIT ENDOF
    ENDCASE
    XF-ESC? IF ZCANCEL -1 EXIT THEN
  AGAIN ;
: ZM-RECEIVE ( -- ior )   \ every file sent, into the current folder
  {: | tries resume? :}  0 TO XF-FILES  0 TO XF-TOTAL  ZESC-SET  0 TO XF-FID
  ZRINIT-SEND
  BEGIN
    10000 ZHEADER CASE
      ZRQINIT OF ZRINIT-SEND ENDOF
      ZSINIT OF ZDATA-GET DROP  0 ZACK ZPOS-SEND ENDOF
      ZFILE OF
        ZFLAGS 3 = TO resume?
        ZDATA-GET 0< IF ZRINIT-SEND ELSE
          XF-CLOSE  ZFILE-INFO resume? ZOPEN IF ZCANCEL -1 EXIT THEN
          0 TO XF-BYTES  ZAT ZRPOS ZPOS-SEND THEN
      ENDOF
      ZDATA OF
        XF-FID 0= IF ZRINIT-SEND ELSE
        Z4@ ZAT <> IF ZAT ZRPOS ZPOS-SEND ELSE
          ZTAKE ?DUP IF XF-CLOSE EXIT THEN  0 TO tries THEN THEN
      ENDOF
      ZEOF OF
        Z4@ ZAT = XF-FID 0<> AND IF XF-CLOSE  XF-FILES 1+ TO XF-FILES  ZRINIT-SEND THEN
      ENDOF
      ZFIN OF 0 ZFIN ZPOS-SEND  1000 XF-GET DROP 1000 XF-GET DROP  XF-CLOSE 0 EXIT ENDOF
      ZCOMMAND OF 0 ZNAK ZPOS-SEND ENDOF   \ no commands from the other computer
      -2 OF XF-CLOSE -1 EXIT ENDOF
      DUP 0< IF   \ nothing came, or something damaged: say where we are
        tries 1+ DUP TO tries 10 > IF XF-CLOSE ZCANCEL -1 EXIT THEN
        XF-FID IF ZAT ZRPOS ZPOS-SEND ELSE ZRINIT-SEND THEN
      THEN
    ENDCASE
    XF-ESC? IF XF-CLOSE ZCANCEL -1 EXIT THEN
  AGAIN ;

\ ---------------------------------------------------------------- sending
\ a header in answer: its type (a challenge is answered on the way)
: ZREPLY ( ms -- type )
  BEGIN DUP ZHEADER DUP ZCHALLENGE = WHILE DROP  ZACK ZHEX-SEND REPEAT NIP ;
1024 CONSTANT /ZBLOCK   0 VALUE ZWIN
: ZSEEK ( pos -- )  DUP TO ZAT  S>D XF-FID REPOSITION-FILE DROP ;
\ what the receiver said while data went out: 0 nothing, 1 start again from
\ ZAT (it asked with ZRPOS), 2 it skipped the file, -1 it cancelled
: ZHEARD ( -- r )
  XF-READY? 0= IF 0 EXIT THEN
  200 ZHEADER CASE
    ZRPOS OF Z4@ ZSEEK 1 ENDOF
    ZSKIP OF 2 ENDOF
    -2 OF -1 ENDOF
    0 SWAP
  ENDCASE ;
: ZWAIT-ACK ( -- r )   \ after ZCRCW: 0 when it is acknowledged, else as ZHEARD
  BEGIN 10000 ZREPLY
    DUP ZACK = IF DROP 0 EXIT THEN
    DUP ZRPOS = IF DROP Z4@ ZSEEK 1 EXIT THEN
    DUP ZSKIP = IF DROP 2 EXIT THEN
    DUP -1 = OVER -2 = OR IF DROP -1 EXIT THEN
    DROP
  AGAIN ;
\ one run of data from ZAT to the end of the file: 0 at the end, else as ZHEARD
: ZRUN ( -- r )
  {: | since n e :}
  ZAT Z4!  ZDATA ZBIN-SEND
  BEGIN
    ZBUF /ZBLOCK XF-FID READ-FILE IF DROP ZCANCEL -1 EXIT THEN TO n
    n /ZBLOCK < IF ZCRCE ELSE
      ZWIN 0<> since n + ZWIN >= AND IF ZCRCW ELSE ZCRCG THEN THEN TO e
    ZBUF n e ZDATA-SEND
    ZAT n + TO ZAT  n XF-COUNT  since n + TO since  XF-NAME COUNT ZAT ZSIZE XF-SHOW
    n /ZBLOCK < IF XF-FLUSH 0 EXIT THEN
    e ZCRCW = IF ZWAIT-ACK ?DUP IF EXIT THEN 0 TO since THEN
    XF-ESC? IF ZCANCEL -1 EXIT THEN
    ZHEARD ?DUP IF EXIT THEN
  AGAIN ;
\ ZEOF until the receiver answers: 0 it has the file, else as ZHEARD
: ZEND ( -- r )
  10 0 DO
    ZAT ZEOF ZPOS-SEND
    10000 ZREPLY CASE
      ZRINIT OF 0 UNLOOP EXIT ENDOF
      ZSKIP OF 2 UNLOOP EXIT ENDOF
      ZRPOS OF Z4@ ZSEEK 1 UNLOOP EXIT ENDOF
      -2 OF -1 UNLOOP EXIT ENDOF
    ENDCASE
  LOOP -1 ;
: ZSEND-DATA ( -- r )   \ 0 sent, 2 skipped, -1 failed
  BEGIN
    ZRUN DUP 0= IF DROP ZEND THEN
    DUP 1 <> IF EXIT THEN DROP
  AGAIN ;
: ZFILE-CRC ( -- u )   \ the CRC-32 of the whole file, for a receiver that asks
  0 ZSEEK  0 BEGIN ZBUF /ZBUF XF-FID READ-FILE DROP DUP WHILE ZBUF SWAP CRC32 REPEAT DROP  0 ZSEEK ;
: ZFILE-SEND ( left -- )   \ the ZFILE header and its subpacket, for the open file
  >R  0 Z4!  ZM-RESUME IF 3 ELSE 1 THEN ZH 3 + C!  ZFILE ZBIN-SEND
  <$ XF-NAME COUNT $+ 0 $C+ XF-SIZE N>$ $+ S"  0 0 0 " $+ R> N>$ $+ S"  0" $+ 0 $C+ $>
  ZCRCW ZDATA-SEND ;
: ZM-ONE ( c-addr u left -- ior )   \ one file; left: how many files are still to go
  {: a u left | tries :}
  a u LAST-PART XF-NAME 64 PLACE-MAX  a u XF-OPEN-READ ?DUP IF EXIT THEN
  XF-SIZE TO ZSIZE  0 TO XF-BYTES  0 TO ZAT
  left ZFILE-SEND
  BEGIN
    10000 ZREPLY
    DUP ZRPOS = IF DROP Z4@ ZSEEK  ZSEND-DATA  XF-CLOSE
      DUP 0= IF XF-FILES 1+ TO XF-FILES THEN  DUP 2 = IF DROP 0 THEN EXIT THEN
    DUP ZSKIP = IF DROP XF-CLOSE 0 EXIT THEN
    DUP -2 = IF DROP XF-CLOSE -1 EXIT THEN
    DUP ZCRC = IF DROP ZFILE-CRC ZCRC ZPOS-SEND ELSE
      DROP tries 1+ DUP TO tries 10 > IF XF-CLOSE ZCANCEL -1 EXIT THEN
      left ZFILE-SEND THEN
  AGAIN ;
\ "rz" and ZRQINIT, until the receiver answers with ZRINIT: true when it did
: ZSTART ( -- flag )
  S\" rz\r" XF-SEND  0 Z4!  ZRQINIT ZHEX-SEND
  10 0 DO
    10000 ZREPLY CASE
      ZRINIT OF
        ZFLAGS DUP 32 AND 0<> TO ZC32  64 AND 0<> TO ZCTL
        ZH C@ ZH 1+ C@ 8 LSHIFT OR  ZM-WINDOW 2DUP AND IF MIN ELSE OR THEN TO ZWIN
        TRUE UNLOOP EXIT ENDOF
      -2 OF FALSE UNLOOP EXIT ENDOF
    ENDCASE
    0 Z4!  ZRQINIT ZHEX-SEND
  LOOP FALSE ;
: TOKENS ( c-addr u -- n )  0 >R BEGIN XF-NEXT NIP WHILE R> 1+ >R REPEAT 2DROP R> ;
: ZM-SEND ( c-addr u -- ior )   \ the names, separated by spaces
  0 TO XF-FILES  0 TO XF-TOTAL  FALSE TO ZCTL  ZESC-SET
  ZSTART 0= IF 2DROP -1 EXIT THEN  ZESC-SET
  BEGIN XF-NEXT DUP WHILE
    2OVER TOKENS ZM-ONE ?DUP IF NIP NIP EXIT THEN
  REPEAT 2DROP 2DROP
  3 0 DO 0 ZFIN ZPOS-SEND  5000 ZREPLY ZFIN = IF LEAVE THEN LOOP
  S" OO" XF-SEND XF-FLUSH 0 ;

\ ---------------------------------------------------------------- at the console
: ZM-RECEIVE2 ( c-addr u -- ior )  2DROP ZM-RECEIVE ;
: RZ ( -- )  0 0 ['] ZM-RECEIVE2 VIA-CONSOLE XF-REPORT ;
: SZ ( "name ..." -- )  0 PARSE ['] ZM-SEND VIA-CONSOLE XF-REPORT ;
