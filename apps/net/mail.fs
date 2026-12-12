\ mail.fs -- Send mail: write an email on the PicoCalc and send it through
\ your mail server (SMTP over TLS, port 465, as mail programs use). A Pico
\ 2 W. The Send mail entry of the Internet menu, or
\   INCLUDE apps/net/mail.fs   then   MAIL
\ It asks whom to, and the subject, then opens the text editor on the
\ draft (apps/net/mail-draft.txt: Esc in the editor, after Ctrl+S, comes
\ back); then it asks for the password and sends. O sets the server, its
\ port, the login and your address, kept in apps/net/mail.cfg (not the
\ password, which is asked for each time).

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/smtp.fs
REQUIRE apps/office/editor.fs
DECIMAL

: MAIL-CFG$ ( -- c-addr u )  S" apps/net/mail.cfg" ;
: DRAFT$ ( -- c-addr u )  S" apps/net/mail-draft.txt" ;
CREATE ML 260 ALLOT   CREATE TO$ 120 ALLOT   0 TO$ C!   CREATE SUBJ 160 ALLOT   0 SUBJ C!
CREATE PASS 80 ALLOT   0 VALUE #PASS
: FIELD ( c-addr u -- rest u field u )   \ up to the next |
  2DUP S" |" SEARCH IF 2SWAP 2 PICK - 2SWAP 1 /STRING 2SWAP ELSE 2DROP 0 0 2SWAP THEN ;
: >N ( c-addr u -- n )  0 0 2SWAP >NUMBER 2DROP D>S ;
: LOAD-MAIL ( -- )   \ server|port|user|from|last to
  MAIL-CFG$ R/O OPEN-FILE IF DROP EXIT THEN {: f :}
  ML 258 f READ-LINE IF 2DROP ELSE IF
      ML SWAP FIELD SM-HOST 80 PLACE-MAX  FIELD >N ?DUP IF TO SM-PORT THEN
      FIELD SM-USER 80 PLACE-MAX  FIELD SM-FROM 80 PLACE-MAX  FIELD TO$ 120 PLACE-MAX  2DROP
    ELSE DROP THEN THEN
  f CLOSE-FILE DROP  SM-PORT 465 = TO SMTP-TLS ;
: SAVE-MAIL ( -- )
  MAIL-CFG$ W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  SM-HOST COUNT ML PLACE S" |" ML +PLACE SM-PORT N>$ ML +PLACE S" |" ML +PLACE
  SM-USER COUNT ML +PLACE S" |" ML +PLACE SM-FROM COUNT ML +PLACE S" |" ML +PLACE TO$ COUNT ML +PLACE
  ML COUNT f WRITE-LINE DROP  f CLOSE-FILE DROP ;
: SETUP ( -- flag )
  S" Your mail server (smtp.example.com)" SM-HOST COUNT 79 ASK-EDIT 0= IF 2DROP FALSE EXIT THEN
  TRIM SM-HOST 80 PLACE-MAX
  S" Its port (465 with TLS; 25 or 587 on your own network)" SM-PORT N>$ 5 ASK-EDIT
  IF >N ?DUP IF TO SM-PORT THEN ELSE 2DROP THEN  SM-PORT 465 = TO SMTP-TLS
  S" The login's user name (or nothing)" SM-USER COUNT 79 ASK-EDIT IF TRIM SM-USER 80 PLACE-MAX ELSE 2DROP THEN
  S" Your address, the mail's From" SM-FROM COUNT 79 ASK-EDIT IF TRIM SM-FROM 80 PLACE-MAX ELSE 2DROP THEN
  SAVE-MAIL TRUE ;
: ASK-PASS ( c-addr u -- flag )   \ typed as stars
  23 24 CLEAR-ROWS  BLACK TEXT-BG ! YELLOW COLOR  0 23 2SWAP 53 AT-FIELD  0 TO #PASS
  BEGIN
    DARK-GRAY TEXT-BG ! WHITE COLOR  $CLEAR #PASS 0 ?DO [CHAR] * $C+ LOOP [CHAR] _ $C+ 0 24 53 $AT-FIELD
    GETKEY CASE
      K-ENTER OF BLACK TEXT-BG ! TRUE EXIT ENDOF
      K-ESC OF BLACK TEXT-BG ! FALSE EXIT ENDOF
      K-BS OF #PASS 1- 0 MAX TO #PASS ENDOF
      127 OF #PASS 1- 0 MAX TO #PASS ENDOF
      DUP BL 256 WITHIN #PASS 79 < AND IF DUP PASS #PASS + C!  #PASS 1+ TO #PASS THEN
    ENDCASE
  AGAIN ;
: SAY ( row c-addr u -- )  {: row a u :}  BLACK TEXT-BG ! WHITE COLOR  0 row a u 53 AT-FIELD ;
: SEND-DRAFT ( -- )   \ the draft, read whole, and sent
  DRAFT$ R/O OPEN-FILE IF DROP S" There is no draft -- any key" NOTE-BAR GETKEY DROP EXIT THEN {: f :}
  f FILE-SIZE DROP D>S 12000 MIN {: n :}  n ALLOCATE IF DROP f CLOSE-FILE DROP EXIT THEN {: buf :}
  buf n f READ-FILE IF DROP 0 THEN TO n  f CLOSE-FILE DROP
  SM-USER C@ IF
    <$ S" The password for " $+ SM-USER COUNT $+ $> ASK-PASS 0= IF buf FREE DROP EXIT THEN
    SM-USER COUNT PASS #PASS SMTP-LOGIN  PASS 80 ERASE THEN
  S" Sending..." NOTE-BAR
  TO$ COUNT SUBJ COUNT buf n SMTP-SEND  buf FREE DROP  0 0 SMTP-LOGIN
  ?DUP IF SMTP-ERROR$ NOTE-BAR GETKEY DROP EXIT THEN
  S" Sent -- any key" NOTE-BAR GETKEY DROP ;
: COMPOSE ( -- )
  S" To (an address)" TO$ COUNT 119 ASK-EDIT 0= IF 2DROP EXIT THEN TRIM TO$ 120 PLACE-MAX  SAVE-MAIL
  S" Subject" SUBJ COUNT 159 ASK-EDIT 0= IF 2DROP EXIT THEN SUBJ 160 PLACE-MAX
  DRAFT$ EDIT-FILE
  APP-SCREEN BLACK FILL-SCREEN S" Send mail" TITLE-BAR
  2 <$ S" To: " $+ TO$ COUNT $+ $> SAY  3 <$ S" Subject: " $+ SUBJ COUNT $+ $> SAY
  S" Send it now? Y or N" NOTE-BAR GETKEY >UPPER [CHAR] Y = IF SEND-DRAFT THEN
  END-APP-SCREEN ;
: DRAW-MAIL ( -- )
  BLACK FILL-SCREEN S" Send mail" TITLE-BAR
  2 <$ S" Server: " $+ SM-HOST COUNT $+ S"  port " $+ SM-PORT N>$ $+ $> SAY
  3 <$ S" From: " $+ SM-FROM COUNT $+ $> SAY
  5 S" Enter writes a new mail; the draft is kept until sent" SAY
  6 S" over (apps/net/mail-draft.txt)." SAY
  S" Enter write, D send the draft again, O server, Esc" KEY-BAR ;
: MAIL ( -- )
  APP-SCREEN  LOAD-MAIL
  SM-HOST C@ 0= IF BLACK FILL-SCREEN S" Send mail" TITLE-BAR SETUP 0= IF END-APP-SCREEN EXIT THEN THEN
  BEGIN
    DRAW-MAIL
    GETKEY DUP K-ENTER = IF DROP COMPOSE ELSE >UPPER CASE
      [CHAR] D OF SEND-DRAFT ENDOF
      [CHAR] O OF SETUP DROP ENDOF
      K-ESC OF END-APP-SCREEN EXIT ENDOF
    ENDCASE THEN
  AGAIN ;
