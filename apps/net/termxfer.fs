\ termxfer.fs -- the Terminal's file transfers, over the connection in use:
\ ZMODEM, YMODEM, XMODEM, Kermit or plain text. terminal.fs loads it when a
\ transfer is wanted (from its menu, or when the other computer starts
\ ZMODEM or Kermit) and it forgets itself at the end, so the libraries take
\ no memory meanwhile. Files received go into /downloads.
\ (needs terminal.fs's CONN, BAR, REDRAW, XFER-WHAT, AUTO$ and #AUTO)

MARKER -TERMXFER
REQUIRE apps/lib/zmodem.fs
REQUIRE apps/lib/kermit.fs
REQUIRE apps/lib/browse.fs
DECIMAL

[DEFINED] DOWNLOADS$ [IF] : X-DIR$ ( -- c-addr u )  DOWNLOADS$ ;   \ (another folder, for testing)
[ELSE] : X-DIR$ ( -- c-addr u )  S" /downloads" ; [THEN]
: X-SHOW ( c-addr u done size -- )   \ how it goes, in the bar
  {: done size :}
  <$ 20 MIN $+ S" : " $+ done N>$ $+ size 0< 0= IF S"  of " $+ size N>$ $+ THEN
  S"  -- Esc stops" $+ $> BAR ;
: X-PROTO ( -- c | 0 )   \ which protocol
  S" Z ZMODEM  Y YMODEM  X XMODEM  K Kermit  T text" BAR  GETKEY >UPPER
  DUP S" ZYXKT" ROT XF-SCAN NIP 0= IF DROP 0 THEN ;
: X-RESULT ( ior -- )
  ?DUP IF <$ S" Transfer stopped: " $+ ERROR$ $+ S"  -- any key" $+ $>
  ELSE <$ XF-FILES N>$ $+ S"  file(s), " $+ XF-TOTAL N>$ $+ S"  bytes -- any key" $+ $> THEN
  BAR GETKEY DROP ;
: X-READY ( -- )   \ the link, and the folder for what comes
  CONN XF-START  0 TO XF-FILES  0 TO XF-TOTAL  ['] X-SHOW IS XF-SHOW
  X-DIR$ XF-DIR PLACE
  X-DIR$ DIR-OPEN 0= IF DIR-CLOSE DROP EXIT THEN DROP   \ there already
  <$ S" MKDIR " $+ X-DIR$ $+ $> ['] EVALUATE CATCH IF 2DROP THEN ;
: X-AUTO ( -- )   \ the bytes that started it, for the protocol to read first
  AUTO$ XF-IN #AUTO MOVE  #AUTO TO XF-IN#  0 TO XF-IN>  0 TO #AUTO ;
: X-SEND ( -- )
  X-PROTO ?DUP 0= IF EXIT THEN {: p :}
  S" Send a file" S" /" S" " BROWSE 0= IF 2DROP EXIT THEN
  X-READY  ['] XF-ONE-NAME IS XF-NEXT
  p CASE
    [CHAR] Z OF ZM-SEND ENDOF   [CHAR] Y OF YM-SEND ENDOF   [CHAR] X OF XM-SEND ENDOF
    [CHAR] K OF K-SEND ENDOF    [CHAR] T OF AS-SEND ENDOF   >R 2DROP 0 R>
  ENDCASE
  ['] NEXT-TOKEN IS XF-NEXT  X-RESULT ;
: X-RECEIVE ( p -- )
  ?DUP 0= IF EXIT THEN {: p :}
  p [CHAR] X = p [CHAR] T = OR IF
    S" Save it as (in /downloads):" S" received.txt" 60 ASK-EDIT 0= IF 2DROP EXIT THEN
  ELSE 0 0 THEN
  X-READY  p [CHAR] Z = p [CHAR] K = OR IF X-AUTO THEN
  p CASE
    [CHAR] Z OF 2DROP ZM-RECEIVE ENDOF   [CHAR] Y OF 2DROP YM-RECEIVE ENDOF
    [CHAR] X OF XM-RECEIVE ENDOF         [CHAR] K OF 2DROP K-RECEIVE ENDOF
    [CHAR] T OF S" Capturing -- Esc stops" BAR AS-CAPTURE ENDOF
    >R 2DROP 0 R>
  ENDCASE
  X-RESULT ;

: X-GO ( -- )
  XFER-WHAT CASE
    [CHAR] S OF X-SEND ENDOF
    [CHAR] R OF X-PROTO X-RECEIVE ENDOF
    [CHAR] Z OF [CHAR] Z X-RECEIVE ENDOF   \ the other computer began ZMODEM
    [CHAR] K OF [CHAR] K X-RECEIVE ENDOF   \ ... or Kermit
  ENDCASE
  0 XF-DIR C!  REDRAW ;
X-GO
-TERMXFER
