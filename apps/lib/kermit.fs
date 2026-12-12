\ kermit.fs -- the Kermit protocol, sending and receiving, over any link
\ xfer.fs uses: control characters prefixed, so it gets through links that
\ eat them; 8th-bit prefixing for 7-bit links; repeat counts; CRC block
\ checks; and long packets (up to K-MAXLX bytes) for speed. Packets go one
\ at a time (a window of 1).
\ CalcForth apps library.   REQUIRE apps/lib/kermit.fs
\
\   CONSOLE-PORT THROW XF-START       \ or a UART's, socket's or link's file id
\   S" a.fs b.fs" K-SEND ( ior )     K-RECEIVE ( ior )   \ into the current folder
\
\ At the console, over its serial links:   RK    SK name ...
\ (on the computer: kermit -s name, or kermit -r)

REQUIRE apps/lib/xfer.fs
DECIMAL

: TOCHAR ( n -- c )  32 + ;   : UNCHAR ( c -- n )  32 - ;   : CTL ( c -- c' )  64 XOR ;
1 CONSTANT KMARK
2000 VALUE K-MAXLX                     \ the longest packet we take

\ what was agreed: the packet length to send, the end-of-line character
\ the other end wants, the prefixes (0 for none), the block check, long packets
80 VALUE KS-MAXL   13 VALUE KS-EOL   CHAR # VALUE KQCTL   0 VALUE KQBIN   0 VALUE KREPT
1 VALUE KCT   FALSE VALUE KLONG   500 VALUE KS-MAXLX   10 VALUE KS-TIME
0 VALUE KSN                            \ the packet number we are at

\ ---------------------------------------------------------------- block checks
: KSUM ( c-addr u -- s )  0 -ROT BOUNDS ?DO I C@ + LOOP ;
: KCRC ( c-addr u -- crc )   \ CRC-16 as Kermit has it (CCITT, low bit first)
  0 -ROT BOUNDS ?DO
    I C@ >R
    DUP R@ XOR 15 AND 4225 * SWAP 4 RSHIFT XOR
    DUP R> 4 RSHIFT XOR 15 AND 4225 * SWAP 4 RSHIFT XOR
  LOOP ;
CREATE KCK 3 ALLOT
: CHECK1 ( s -- c )  DUP 192 AND 6 RSHIFT + 63 AND TOCHAR ;
: KCHECK ( c-addr u type -- c-addr2 n )   \ the check characters for these bytes
  CASE
    1 OF KSUM CHECK1 KCK C!  KCK 1 ENDOF
    2 OF KSUM 4095 AND DUP 6 RSHIFT 63 AND TOCHAR KCK C!  63 AND TOCHAR KCK 1+ C!  KCK 2 ENDOF
    3 OF KCRC DUP 12 RSHIFT 15 AND TOCHAR KCK C!  DUP 6 RSHIFT 63 AND TOCHAR KCK 1+ C!
         63 AND TOCHAR KCK 2 + C!  KCK 3 ENDOF
    >R 2DROP KCK 0 R>
  ENDCASE ;

\ ---------------------------------------------------------------- packets
2200 CONSTANT /KPKT
CREATE KPKT /KPKT ALLOT                \ a packet as it goes or as it came
0 VALUE KD   0 VALUE KD#   0 VALUE KTYPE   0 VALUE KSEQ   \ what came: its data, type, number
: KPUT-PKT ( type seq c-addr u -- )   \ data already encoded
  {: t seq a u | n hdr :}
  u KCT + 2 + 94 > KLONG AND IF   \ a long packet: LENX1 LENX2 and a header check
    0 TOCHAR KPKT 1+ C!  seq 63 AND TOCHAR KPKT 2 + C!  t KPKT 3 + C!
    u KCT + 95 /MOD TOCHAR KPKT 4 + C!  TOCHAR KPKT 5 + C!
    KPKT 1+ 5 KSUM CHECK1 KPKT 6 + C!  7 TO hdr
  ELSE
    u KCT + 2 + TOCHAR KPKT 1+ C!  seq 63 AND TOCHAR KPKT 2 + C!  t KPKT 3 + C!  4 TO hdr
  THEN
  KMARK KPKT C!  a KPKT hdr + u MOVE
  KPKT 1+ hdr 1- u + KCT KCHECK  KPKT hdr + u + SWAP MOVE
  KPKT hdr u + KCT + XF-SEND  KS-EOL XF-PUT  XF-FLUSH ;
\ the next packet: its type, with KSEQ and its data (KD KD#); -1 if none
\ came within ms, -2 for a damaged one
: KGET-PKT ( ms -- type )
  {: ms | n hdr total :}
  BEGIN ms XF-GET DUP 0< IF EXIT THEN KMARK = UNTIL
  BEGIN 2000 XF-GET DUP KMARK = WHILE DROP REPEAT   \ (a mark again starts it again)
  DUP 0< IF DROP -1 EXIT THEN  KPKT C!
  2000 XF-GET KPKT 1+ C!  2000 XF-GET KPKT 2 + C!
  KPKT C@ UNCHAR DUP 0= IF DROP   \ long: LENX1 LENX2 and the header's check
    3 0 DO 2000 XF-GET KPKT 3 + I + C! LOOP
    KPKT 5 KSUM CHECK1 KPKT 5 + C@ <> IF -2 EXIT THEN
    KPKT 3 + C@ UNCHAR 95 * KPKT 4 + C@ UNCHAR + TO total  6 TO hdr
  ELSE 2 - TO total  3 TO hdr THEN
  total KCT < total /KPKT hdr - > OR IF -2 EXIT THEN
  total 0 ?DO 2000 XF-GET DUP 0< IF DROP -1 UNLOOP EXIT THEN KPKT hdr + I + C! LOOP
  KPKT hdr total + KCT - KCT KCHECK  KPKT hdr + total + KCT - OVER COMPARE IF -2 EXIT THEN
  KPKT 1+ C@ UNCHAR TO KSEQ  KPKT hdr + TO KD  total KCT - TO KD#
  KPKT 2 + C@ DUP TO KTYPE ;

\ ---------------------------------------------------------------- encoding
CREATE KOUT /KPKT ALLOT   0 VALUE KOUT#
: KO-C ( c -- )  KOUT KOUT# + C!  KOUT# 1+ TO KOUT# ;
: KENC-C ( c -- )   \ one byte, prefixed as agreed
  KQBIN IF DUP 128 AND IF KQBIN KO-C THEN 127 AND THEN
  DUP 127 AND DUP 32 < SWAP 127 = OR IF KQCTL KO-C CTL KO-C EXIT THEN
  DUP 127 AND DUP KQCTL =  OVER KQBIN = KQBIN 0<> AND OR  SWAP KREPT = KREPT 0<> AND OR
  IF KQCTL KO-C THEN  KO-C ;
: KENC ( c-addr u -- )   \ a name, say, into KOUT
  0 TO KOUT#  BOUNDS ?DO I C@ KENC-C LOOP ;
: KROOM ( -- n )   \ the data a packet to the other end can hold
  KLONG IF KS-MAXLX /KPKT 10 - MIN ELSE KS-MAXL 2 - THEN KCT - ;

\ what to send next of a file: a buffer of it, refilled as it empties
CREATE KFB 1024 ALLOT   0 VALUE KFB#   0 VALUE KFB>
: KFB-C ( -- c | -1 )
  KFB> KFB# = IF KFB 1024 XF-FID READ-FILE IF DROP 0 THEN TO KFB#  0 TO KFB>
    KFB# 0= IF -1 EXIT THEN THEN
  KFB KFB> + C@  KFB> 1+ TO KFB> ;
: KFB-PEEK ( -- c | -1 )  KFB-C DUP 0< 0= IF KFB> 1- TO KFB> THEN ;
\ a packet's worth of the file into KOUT: false at its end
: KFILL ( -- flag )
  {: | c n :}  0 TO KOUT#
  BEGIN KOUT# 8 + KROOM < WHILE
    KFB-C DUP 0< IF DROP KOUT# 0<> EXIT THEN
    TO c  1 TO n   \ how many of it in a row, if repeat counts were agreed
    KREPT IF BEGIN n 94 < KFB-PEEK c = AND WHILE KFB-C DROP n 1+ TO n REPEAT THEN
    n 3 > IF KREPT KO-C n TOCHAR KO-C c KENC-C ELSE n 0 ?DO c KENC-C LOOP THEN
    n XF-COUNT
  REPEAT TRUE ;

\ ---------------------------------------------------------------- the settings
\ Ours, in a Send-Init packet or its acknowledgement: packets up to 94 (long
\ ones up to K-MAXLX), 10 s to wait, no padding, CR at the end, # before
\ control characters, & before 8-bit bytes if the other end asks, CRC
\ checks, ~ for repeat counts, long packets.
: KPARAMS ( -- c-addr u )
  0 TO KOUT#
  94 TOCHAR KO-C  10 TOCHAR KO-C  0 TOCHAR KO-C  0 CTL KO-C  13 TOCHAR KO-C
  [CHAR] # KO-C  [CHAR] Y KO-C  [CHAR] 3 KO-C  [CHAR] ~ KO-C  2 TOCHAR KO-C
  1 TOCHAR KO-C  K-MAXLX 95 /MOD TOCHAR KO-C TOCHAR KO-C
  KOUT KOUT# ;
\ theirs, from the same: what was agreed
: KF ( i -- c | 0 )   \ field i of the settings that came (0 if it is not there)
  DUP KD# < IF KD + C@ ELSE DROP 0 THEN ;
: KAGREE ( -- )
  {: | i :}
  0 KF ?DUP IF UNCHAR 94 MIN ELSE 80 THEN TO KS-MAXL
  1 KF ?DUP IF UNCHAR 1 MAX ELSE 10 THEN TO KS-TIME
  4 KF ?DUP IF UNCHAR ELSE 13 THEN TO KS-EOL
  5 KF ?DUP 0= IF [CHAR] # THEN TO KQCTL
  6 KF DUP 33 63 WITHIN OVER 96 127 WITHIN OR IF ELSE DROP 0 THEN TO KQBIN   \ they want it prefixed
  7 KF [CHAR] 3 = IF 3 ELSE 7 KF [CHAR] 2 = IF 2 ELSE 1 THEN THEN TO KCT
  8 KF [CHAR] ~ = IF [CHAR] ~ ELSE 0 THEN TO KREPT
  9 TO i   \ the capabilities, then the window and the long length after them
  i KF UNCHAR 2 AND 0<> TO KLONG
  BEGIN i KF UNCHAR 1 AND WHILE i 1+ TO i REPEAT
  i 2 + KF ?DUP IF UNCHAR 95 *  i 3 + KF UNCHAR + ELSE 500 THEN K-MAXLX MIN TO KS-MAXLX ;
\ the block check while settings are exchanged is always type 1
: KRESET ( -- )  1 TO KCT  FALSE TO KLONG  0 TO KQBIN  0 TO KREPT  [CHAR] # TO KQCTL
  80 TO KS-MAXL  13 TO KS-EOL  10 TO KS-TIME ;

\ ---------------------------------------------------------------- sending
\ send a packet until it is acknowledged: true when it is
: KXCHG ( type c-addr u -- flag )
  {: t a u | tries :}
  BEGIN
    t KSN a u KPUT-PKT
    KS-TIME 1000 * KGET-PKT
    DUP [CHAR] Y = KSEQ KSN 63 AND = AND IF DROP TRUE EXIT THEN
    DUP [CHAR] N = KSEQ KSN 1+ 63 AND = AND IF DROP TRUE EXIT THEN   \ a NAK for the next one
    [CHAR] E = IF FALSE EXIT THEN
    XF-ESC? IF FALSE EXIT THEN
    tries 1+ DUP TO tries 10 >
  UNTIL FALSE ;
: KNEXT ( -- )  KSN 1+ 63 AND TO KSN ;
: KERROR ( c-addr u -- )   \ tell the other end why we stop
  KENC  [CHAR] E KSN KOUT KOUT# KPUT-PKT ;
: K-ONE ( c-addr u -- ior )   \ one file: its name, its data, its end
  2DUP LAST-PART XF-NAME 64 PLACE-MAX  XF-OPEN-READ ?DUP IF EXIT THEN
  0 TO XF-BYTES  0 TO KFB#  0 TO KFB>
  XF-NAME COUNT KENC  [CHAR] F KOUT KOUT# KXCHG 0= IF XF-CLOSE -1 EXIT THEN  KNEXT
  BEGIN KFILL WHILE
    [CHAR] D KOUT KOUT# KXCHG 0= IF XF-CLOSE -1 EXIT THEN  KNEXT
    XF-NAME COUNT XF-BYTES XF-SIZE XF-SHOW
  REPEAT
  XF-CLOSE  [CHAR] Z PAD 0 KXCHG 0= IF -1 EXIT THEN  KNEXT
  XF-FILES 1+ TO XF-FILES  0 ;
: K-SEND ( c-addr u -- ior )   \ the names, separated by spaces
  0 TO XF-FILES  0 TO XF-TOTAL  KRESET  0 TO KSN
  [CHAR] S KPARAMS KXCHG 0= IF 2DROP -1 EXIT THEN
  KAGREE  KNEXT
  BEGIN XF-NEXT DUP WHILE K-ONE ?DUP IF NIP NIP EXIT THEN REPEAT 2DROP 2DROP
  [CHAR] B PAD 0 KXCHG 0= IF -1 EXIT THEN  0 ;

\ ---------------------------------------------------------------- receiving
CREATE KDEC 1100 ALLOT   0 VALUE KDEC#
: KFLUSH ( -- ior )  XF-FID IF KDEC KDEC# XF-FID WRITE-FILE ELSE 0 THEN  KDEC# XF-COUNT  0 TO KDEC# ;
: KDEC-C ( c -- ior )  KDEC KDEC# + C!  KDEC# 1+ DUP TO KDEC#  1024 < IF 0 ELSE KFLUSH THEN ;
\ undo the prefixes of the data that came, into the file (or KDEC alone)
: KDECODE ( -- ior )
  {: | p end rep hi c :}  KD TO p  KD KD# + TO end
  BEGIN p end < WHILE
    1 TO rep  0 TO hi
    KREPT IF p C@ KREPT = IF p 1+ C@ UNCHAR TO rep  p 2 + TO p THEN THEN
    KQBIN IF p C@ KQBIN = IF 128 TO hi  p 1+ TO p THEN THEN
    p C@ TO c  p 1+ TO p
    c KQCTL = IF p C@ TO c  p 1+ TO p
      c 127 AND DUP 63 = SWAP 64 96 WITHIN OR IF c CTL TO c THEN THEN
    c hi OR TO c
    rep 0 ?DO c KDEC-C ?DUP IF UNLOOP EXIT THEN LOOP
  REPEAT 0 ;
: KACK ( c-addr u -- )  [CHAR] Y KSEQ 2SWAP KPUT-PKT ;
: KNAK ( -- )  [CHAR] N KSN 0 0 KPUT-PKT ;
: KACK-S ( -- )   \ our settings, in answer to a Send-Init: checked as type 1
  KCT  1 TO KCT  KPARAMS KACK  TO KCT ;
: K-RECEIVE ( -- ior )   \ every file sent, into the current folder
  {: | tries t :}  0 TO XF-FILES  0 TO XF-TOTAL  KRESET  0 TO XF-FID  0 TO KDEC#
  BEGIN   \ the Send-Init
    10000 KGET-PKT [CHAR] S = IF TRUE ELSE
      tries 1+ DUP TO tries 6 > IF -1 EXIT THEN  0 TO KSN KNAK
      XF-ESC? IF -1 EXIT THEN  FALSE THEN
  UNTIL
  KSEQ TO KSN  KAGREE  KACK-S  KNEXT  0 TO tries
  BEGIN
    KS-TIME 1000 * 3 * KGET-PKT TO t
    t 0< IF   \ nothing, or damaged: ask again
      tries 1+ DUP TO tries 10 > IF XF-CLOSE -1 EXIT THEN  KNAK
    ELSE KSEQ KSN 1- 63 AND = IF   \ the last one again: our answer was lost
      t [CHAR] S = IF KACK-S ELSE PAD 0 KACK THEN
    ELSE KSEQ KSN <> IF KNAK
    ELSE 0 TO tries
      t [CHAR] F = IF
        KDECODE DROP   \ the name, into KDEC
        XF-CLOSE  KDEC KDEC# SAFE-NAME 0 TO KDEC#  2DUP XF-NAME 64 PLACE-MAX
        XF-OPEN-WRITE IF S" cannot write that name" KERROR -1 EXIT THEN
        0 TO XF-BYTES  XF-NAME COUNT KACK
      ELSE t [CHAR] D = IF
        KDECODE ?DUP IF S" cannot write the file" KERROR XF-CLOSE EXIT THEN  PAD 0 KACK
        XF-NAME COUNT XF-BYTES -1 XF-SHOW
      ELSE t [CHAR] Z = IF
        KFLUSH DROP  XF-CLOSE  XF-FILES 1+ TO XF-FILES  PAD 0 KACK
      ELSE t [CHAR] B = IF PAD 0 KACK  XF-CLOSE 0 EXIT
      ELSE t [CHAR] E = IF XF-CLOSE -1 EXIT
      ELSE PAD 0 KACK   \ attributes, text and the rest: taken without a word
      THEN THEN THEN THEN THEN
      KNEXT
    THEN THEN THEN
    XF-ESC? IF S" stopped at the PicoCalc" KERROR  XF-CLOSE -1 EXIT THEN
  AGAIN ;

\ ---------------------------------------------------------------- at the console
: K-RECEIVE2 ( c-addr u -- ior )  2DROP K-RECEIVE ;
: RK ( -- )  0 0 ['] K-RECEIVE2 VIA-CONSOLE XF-REPORT ;
: SK ( "name ..." -- )  0 PARSE ['] K-SEND VIA-CONSOLE XF-REPORT ;
