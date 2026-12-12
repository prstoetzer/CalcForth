\ serial.fs -- the "Receive over USB serial" and "Send over USB serial"
\ items of Settings' Files and updates page: files to and from a computer
\ over the console's serial link, with ZMODEM, YMODEM, XMODEM or Kermit.
\ files.fs loads it when one is chosen (F-SERIAL says which) and it forgets
\ itself at the end. (Needs files.fs's JOB, SAY, PROGRESS, DONE and F-DIR$.)

MARKER -SERIAL
REQUIRE apps/lib/zmodem.fs
REQUIRE apps/lib/kermit.fs
DECIMAL

: S-PROTO ( -- c | 0 )   \ which protocol
  S" Z ZMODEM   Y YMODEM   X XMODEM   K Kermit   Esc back" NOTE-BAR  GETKEY >UPPER
  DUP [CHAR] Z = OVER [CHAR] Y = OR OVER [CHAR] X = OR OVER [CHAR] K = OR 0= IF DROP 0 THEN ;
: S-REPORT ( ior -- )
  ?DUP IF $CLEAR S" Stopped: " $+ ERROR$ $+ S"  -- any key" $+ $@ DONE EXIT THEN
  $CLEAR XF-FILES N>$ $+ S"  file(s), " $+ XF-TOTAL N>$ $+ S"  bytes -- any key" $+ $@ DONE ;
: S-JOB ( c-addr u -- )
  JOB  S" Over the console's USB serial port: on the computer, a" SAY
  S" terminal program sends or receives (sz, sb, sx, kermit)." SAY  1 LINE# +!
  ['] PROGRESS IS XF-SHOW  0 TO SHOWN-AT ;
: S-RECEIVE ( -- )
  S-PROTO ?DUP 0= IF EXIT THEN {: p :}
  F-DIR$ MAKE-DIR DROP  F-DIR$ XF-DIR 128 PLACE-MAX
  p [CHAR] X = IF
    S" Its name, in /downloads (XMODEM sends none)" S" received.bin" 100 ASK-EDIT 0= IF 2DROP EXIT THEN
    F-PATH PLACE ELSE 0 F-PATH C! THEN
  S" Receive files" S-JOB  S" Waiting for the computer to send..." SAY
  F-PATH COUNT  p CASE
    [CHAR] Z OF ['] ZM-RECEIVE2 ENDOF  [CHAR] Y OF ['] YM-RECEIVE2 ENDOF
    [CHAR] K OF ['] K-RECEIVE2 ENDOF  ['] XM-RECEIVE SWAP
  ENDCASE VIA-CONSOLE S-REPORT ;
: S-SEND ( -- )
  S" A file to send" CARD-TOP S" " BROWSE 0= IF 2DROP EXIT THEN  F-PATH PLACE
  S-PROTO ?DUP 0= IF EXIT THEN {: p :}
  S" Send a file" S-JOB  $CLEAR S" Sending " $+ F-PATH COUNT $+ SAY$
  F-PATH COUNT  p CASE
    [CHAR] Z OF ['] ZM-SEND ENDOF  [CHAR] Y OF ['] YM-SEND ENDOF
    [CHAR] K OF ['] K-SEND ENDOF  ['] XM-SEND SWAP
  ENDCASE VIA-CONSOLE S-REPORT ;

: S-GO ( -- )  F-SERIAL IF S-SEND ELSE S-RECEIVE THEN ;
S-GO  -SERIAL
