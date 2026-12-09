\ term.fs -- a terminal for telnet servers: bulletin boards, MUDs,
\ other computers.   CalcForth example for the Pico 2 W.
\   INCLUDE term.fs
\   S" towel.blinkenlights.nl" 23 TERM      (F10 or Brk ends the session)

DECIMAL
0 VALUE LINK
CREATE RX 512 ALLOT
VARIABLE ECHOING    \ true when the server echoes what we type
VARIABLE STATE      \ telnet protocol state for the bytes coming in
VARIABLE CMD

: SEND-BYTES ( c-addr u -- )  LINK WRITE-FILE THROW ;
: SEND-BYTE ( char -- )  PAD C!  PAD 1 SEND-BYTES ;
: SEND3 ( a b c -- )  PAD 2 + C! PAD 1+ C! PAD C!  PAD 3 SEND-BYTES ;

\ Accept the server's offer to echo (1) and to suppress go-ahead (3);
\ refuse every other option.
: OPTION ( cmd opt -- )
  SWAP CASE
    251 OF DUP 1 = OVER 3 = OR IF DUP 1 = IF ECHOING ON THEN 255 253 ROT SEND3
           ELSE 255 254 ROT SEND3 THEN ENDOF            \ WILL -> DO / DONT
    253 OF 255 252 ROT SEND3 ENDOF                       \ DO   -> WONT
    252 OF DUP 1 = IF ECHOING OFF THEN DROP ENDOF        \ WONT
    NIP
  ENDCASE ;

: INCOMING ( char -- )
  STATE @ CASE
    0 OF DUP 255 = IF DROP 1 STATE ! ELSE EMIT THEN ENDOF
    1 OF DUP 250 = IF DROP 3 STATE !
         ELSE DUP 251 >= IF CMD ! 2 STATE ! ELSE 255 = IF 255 EMIT THEN 0 STATE ! THEN THEN ENDOF
    2 OF CMD @ SWAP OPTION 0 STATE ! ENDOF
    3 OF 255 = IF 4 STATE ! THEN ENDOF                   \ inside a subnegotiation
    4 OF 240 = IF 0 ELSE 3 THEN STATE ! ENDOF
    NIP
  ENDCASE ;

: RECEIVE ( -- flag )  \ false once the server has gone
  LINK SOCKET-AVAILABLE DUP 0< IF DROP FALSE EXIT THEN
  ?DUP IF  RX SWAP 512 MIN LINK READ-FILE THROW
           RX SWAP BOUNDS ?DO I C@ INCOMING LOOP  THEN TRUE ;

\ Keys as a VT100 sends them
: ESC[ ( char -- )  27 SEND-BYTE [CHAR] [ SEND-BYTE SEND-BYTE ;
: KEYSTROKE ( ekey -- flag )  \ false for F10
  255 AND CASE
    K-F10   OF FALSE EXIT ENDOF
    K-UP    OF [CHAR] A ESC[ ENDOF
    K-DOWN  OF [CHAR] B ESC[ ENDOF
    K-RIGHT OF [CHAR] C ESC[ ENDOF
    K-LEFT  OF [CHAR] D ESC[ ENDOF
    K-ENTER OF 13 SEND-BYTE 10 SEND-BYTE ECHOING @ 0= IF CR THEN ENDOF
    DUP 128 < IF DUP SEND-BYTE ECHOING @ 0= IF DUP EMIT THEN THEN
  ENDCASE TRUE ;

: SESSION ( -- )
  BEGIN
    RECEIVE
    EKEY? IF EKEY KEYSTROKE AND THEN
    10 MS
  0= UNTIL ;

: TERM ( c-addr u port -- )
  TCP-CONNECT THROW TO LINK
  0 STATE !  ECHOING OFF
  CR ." Connected -- F10 hangs up" CR
  ['] SESSION CATCH
  LINK CLOSE-FILE DROP  CR ." Connection closed" CR
  THROW ;
