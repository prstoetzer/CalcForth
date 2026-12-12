\ files.fs -- Settings' "Files and updates" page: updating the apps,
\ libraries and books from GitHub or from a zip on the card, undoing an
\ update, fetching the firmware, sharing the card's files over Wi-Fi,
\ fetching a file from the web, receiving files over the USB serial port,
\ and the card as a USB drive. settings.fs loads it when it is chosen, and
\ it forgets itself when it is left, so its libraries take no memory
\ meanwhile. (Needs settings.fs's DRAW-ALL and screen.fs.)

REQUIRE apps/lib/require.fs
MARKER -FILES
REQUIRE apps/lib/update.fs
REQUIRE apps/lib/browse.fs
DECIMAL

[DEFINED] DOWNLOADS$ [IF] : F-DIR$ ( -- c-addr u )  DOWNLOADS$ ;   \ (another folder, for testing)
[ELSE] : F-DIR$ ( -- c-addr u )  S" /downloads" ; [THEN]

8 CONSTANT #F
CREATE F-ROWS  3 C, 4 C, 5 C,  8 C, 9 C, 10 C, 11 C, 12 C,
CREATE F-LABELS
  ," Check for updates" ," Update from a zip on the card" ," Undo the last update"
  ," Share files over Wi-Fi" ," Get a file from the web" ," Receive over USB serial"
  ," Send over USB serial" ," The card as a USB drive"
CREATE F-HINTS
  ," Enter asks GitHub what the newest release changed"
  ," A release's calcforth-apps.zip, copied to the card"
  ," Puts back the files the last update replaced"
  ," The card's files in a browser on the same network"
  ," A URL, into /downloads; it carries on if it breaks off"
  ," From the computer: ZMODEM, YMODEM, XMODEM or Kermit"
  ," To the computer: a file, with ZMODEM, YMODEM or Kermit"
  ," Enter: the computer sees the card while this lasts"
0 VALUE F-CUR   CREATE F-PATH 256 ALLOT   0 VALUE F-SERIAL   \ 0 receive, 1 send
CREATE F-TOP 256 ALLOT
: CARD-TOP ( -- c-addr u )  S" " F-TOP ON-CARD ;   \ where the file browser starts

\ ---------------------------------------------------------------- the page
: WIFI-HERE? ( -- flag )  [DEFINED] IP-ADDRESS [IF] TRUE [ELSE] FALSE [THEN] ;   \ (web.fs pretends HTTP-GET)
: F-VALUE ( i -- c-addr u )   \ what each one is now
  $CLEAR CASE
    0 OF WIFI-HERE? IF S" CalcForth " $+ VERSION$ $+ S"  here" $+ ELSE S" needs a Pico 2 W" $+ THEN ENDOF
    2 OF UNDO? IF S" Enter" ELSE S" nothing to undo" THEN $+ ENDOF
    3 OF WIFI-HERE? IF S" Enter" ELSE S" needs a Pico 2 W" THEN $+ ENDOF
    4 OF WIFI-HERE? IF S" Enter" ELSE S" needs a Pico 2 W" THEN $+ ENDOF
    7 OF [DEFINED] USB-DRIVE [IF] S" Enter" [ELSE] S" needs firmware 1.3" [THEN] $+ ENDOF
    S" Enter" $+
  ENDCASE $@ ;
: F-ITEM ( i -- )
  {: i | row :}  F-ROWS i + C@ TO row
  i F-CUR = HILITE
  $CLEAR BL $C+ F-LABELS i NTH$ $+  0 row 31 $AT-FIELD
  31 row i F-VALUE 22 AT-FIELD  BLACK TEXT-BG ! ;
: F-HINT ( -- )  24 24 CLEAR-ROWS  BLACK TEXT-BG ! GRAY COLOR  1 24 F-HINTS F-CUR NTH$ AT-TEXT ;
: F-DRAW ( -- )
  BLACK FILL-SCREEN  S" Files and updates" TITLE-BAR
  BLACK TEXT-BG ! YELLOW COLOR  0 2 S" Updates" AT-TEXT  0 7 S" Moving files" AT-TEXT
  #F 0 DO I F-ITEM LOOP  F-HINT
  S" Up/Down choose, Enter, Esc back to Settings" KEY-BAR ;
: F-MOVE ( i -- )  F-CUR SWAP TO F-CUR  F-ITEM F-CUR F-ITEM F-HINT ;

\ ---------------------------------------------------------------- a job's page
VARIABLE LINE#
: JOB ( c-addr u -- )  BLACK FILL-SCREEN TITLE-BAR  2 LINE# !  S" Esc stops" KEY-BAR ;
: SAY ( c-addr u -- )   \ a line of the job's page
  BLACK TEXT-BG ! WHITE COLOR  0 LINE# @ 2SWAP 53 AT-FIELD  1 LINE# +! ;
: SAY$ ( -- )  $@ SAY ;
0 VALUE SHOWN-AT
: PROGRESS ( c-addr u done total -- )   \ U-SHOW: a file and a bar, five times a second at most
  {: a u d t :}
  TICKS SHOWN-AT - 200 < d t <> AND IF EXIT THEN  TICKS TO SHOWN-AT
  BLACK TEXT-BG ! LIGHT-GRAY COLOR
  $CLEAR a u 30 MIN $+  BL $C+
  t 20000 > IF d 1023 + 1024 / N>$ $+ t 0> IF S"  of " $+ t 1023 + 1024 / N>$ $+ THEN S"  KB" $+
  ELSE d N>$ $+ t 0> IF S"  of " $+ t N>$ $+ THEN THEN
  0 20 53 $AT-FIELD
  t 0> IF GRAY COLOR  0 21 12 * 2 + 320 8 RECT
    CYAN COLOR  1 21 12 * 3 + d 318 t */ 318 MIN 0 MAX 6 FILL-RECT THEN ;
: ESC? ( -- flag )  INKEY K-ESC = ;
: DONE ( c-addr u -- )  NOTE-BAR GETKEY DROP ;   \ the job's last word
: YES? ( c-addr u -- flag )  NOTE-BAR GETKEY >UPPER [CHAR] Y = ;
: KB$+ ( bytes -- )  1023 + 1024 / N>$ $+ S"  KB" $+ ;

\ ---------------------------------------------------------------- updates
: RESULT ( ior -- )   \ how an update went
  ?DUP IF U-ERROR$ DONE EXIT THEN
  S" Done. The apps load the new files the next time they start." DONE ;
: INSTALL ( -- )   \ after a check: put in what changed, if wanted
  $CLEAR S" Put in the " $+ U-NEW# N>$ $+ S"  files (" $+ U-BYTES KB$+ S" )? Y or N" $+ $@ YES?
  0= IF EXIT THEN
  S" Fetching the apps zip and putting the files in..." SAY  0 TO SHOWN-AT
  UPDATE-INSTALL RESULT ;
: FIRMWARE ( -- )   \ the release's UF2 file, for the UF2 loader
  S" Fetching the firmware..." SAY  0 TO SHOWN-AT
  FIRMWARE-GET ?DUP IF U-ERROR$ DONE 2DROP EXIT THEN
  $CLEAR S" Saved " $+ $+ SAY$
  S" To put it in: restart into the UF2 loader and choose it." SAY
  S" (Or copy it to the Pico in BOOTSEL mode from a computer.)" SAY
  S" Any key" DONE ;
: CHECK ( -- )
  WIFI? 0= IF S" No Wi-Fi: Settings, Wi-Fi joins a network -- any key" DONE EXIT THEN
  S" Updates" JOB  S" Asking GitHub what the newest release changed..." SAY  0 TO SHOWN-AT
  UPDATE-CHECK ?DUP IF U-ERROR$ DONE EXIT THEN
  $CLEAR S" The newest release is CalcForth " $+ U-VERSION COUNT $+ [CHAR] . $C+ SAY$
  U-NEW# 0= IF S" The apps, libraries and books here are up to date." SAY
  ELSE $CLEAR U-NEW# N>$ $+ S"  files are new or changed (" $+ U-BYTES KB$+ S" )." $+ SAY$
    U-KEEP# IF $CLEAR U-KEEP# N>$ $+ S"  you changed stay as they are; the new" $+ SAY$
      S" ones go beside them, with .new added to the name." SAY THEN THEN
  FIRMWARE-OLD? IF $CLEAR S" The firmware is newer than this one (" $+ VERSION$ $+ S" )." $+ SAY$ THEN
  1 LINE# +!
  U-NEW# 0= FIRMWARE-OLD? 0= AND IF S" Nothing to do -- any key" DONE EXIT THEN
  FIRMWARE-OLD? IF U-NEW# IF S" A: the apps   F: the firmware   Esc: not now"
    ELSE S" F: fetch the firmware   Esc: not now" THEN
  ELSE S" A: put the apps in   Esc: not now" THEN NOTE-BAR
  GETKEY >UPPER CASE
    [CHAR] A OF U-NEW# IF INSTALL THEN ENDOF
    [CHAR] F OF FIRMWARE-OLD? IF FIRMWARE THEN ENDOF
  ENDCASE ;
: FROM-ZIP ( -- )
  S" A release's apps zip" CARD-TOP S" ZIP" BROWSE 0= IF 2DROP EXIT THEN
  F-PATH PLACE  S" Updates" JOB
  $CLEAR S" From " $+ F-PATH COUNT $+ SAY$  S" Checking the files on the card..." SAY  0 TO SHOWN-AT
  F-PATH COUNT UPDATE-FROM-ZIP ?DUP IF U-ERROR$ DONE EXIT THEN
  $CLEAR S" CalcForth " $+ U-VERSION COUNT $+ S" : " $+
  U-FAILED# IF U-FAILED# N>$ $+ S"  files could not be put in" $+ ELSE S" the files are in" $+ THEN SAY$
  S" Any key" DONE ;
: UNDO ( -- )
  UNDO? 0= IF S" There is no update to undo -- any key" DONE EXIT THEN
  S" Put back the files the last update replaced? Y or N" YES? 0= IF EXIT THEN
  S" Updates" JOB  S" Putting the old files back..." SAY
  UNDO-UPDATE ?DUP IF U-ERROR$ ELSE S" The old files are back -- any key" THEN DONE ;

\ ---------------------------------------------------------------- moving files
CREATE F-URL 400 ALLOT   0 VALUE #F-URL
: URL-NAME ( c-addr u -- c-addr' u' )   \ the last part of a URL's path, without its query
  2DUP S" ?" SEARCH IF NIP - ELSE 2DROP THEN  NAME-PART ;
: FETCH ( -- )
  WIFI? 0= IF S" No Wi-Fi: Settings, Wi-Fi joins a network -- any key" DONE EXIT THEN
  S" The file's URL (https://...)" F-URL #F-URL 400 ASK-EDIT 0= IF 2DROP EXIT THEN
  400 MIN DUP TO #F-URL  F-URL SWAP MOVE
  S" Its name, in /downloads" F-URL #F-URL URL-NAME 100 ASK-EDIT 0= IF 2DROP EXIT THEN
  DUP 0= IF 2DROP EXIT THEN
  F-DIR$ F-PATH PLACE  S" /" F-PATH +PLACE  F-PATH +PLACE
  S" Get a file" JOB  $CLEAR S" Into " $+ F-PATH COUNT $+ SAY$  0 TO SHOWN-AT
  F-URL #F-URL F-PATH COUNT 0 0 GET-URL
  ?DUP IF U-ERROR$ DONE EXIT THEN
  $CLEAR S" Saved " $+ F-PATH COUNT $+ S"  -- any key" $+ $@ DONE ;
: SHARE-FILES ( -- )
  WIFI-HERE? 0= IF S" Sharing needs a Pico 2 W -- any key" DONE EXIT THEN
  S" apps/net/share.fs" REQUIRED  S" SHARE" EVALUATE ;
: SERIAL ( 0|1 -- )   \ receive or send, with apps/settings/serial.fs
  TO F-SERIAL  S" apps/settings/serial.fs" INCLUDED ;
[DEFINED] USB-DRIVE-ON [IF]
: USB-SAY ( row c-addr u -- )  {: row a u :}  BLACK TEXT-BG ! WHITE COLOR  0 row a u 53 AT-FIELD ;
: USB-JOB ( -- )   \ the card on the computer, until it is ejected there or Esc here
  USB-DRIVE-ON ?DUP IF -21 = IF S" Connect the Pico's own USB port to a computer first -- any key"
    ELSE S" There is no SD card to share -- any key" THEN DONE EXIT THEN
  BLACK FILL-SCREEN S" The card as a USB drive" TITLE-BAR
  2 S" The SD card is a drive on the computer now. Copy" USB-SAY
  3 S" files to it and from it as to any USB stick." USB-SAY
  5 S" Eject it on the computer to end; the card comes" USB-SAY
  6 S" back to CalcForth then. Programs here cannot use" USB-SAY
  7 S" the card meanwhile." USB-SAY
  S" Eject on the computer, or Esc here" KEY-BAR
  BEGIN
    USB-DRIVE? 3 = IF USB-DRIVE-OFF S" Ejected: the card is back -- any key" DONE EXIT THEN
    INKEY K-ESC = IF
      USB-DRIVE? 2 = IF S" The computer may still be writing: Y ends anyway" YES? ELSE TRUE THEN
      IF USB-DRIVE-OFF S" The card is back -- any key" DONE EXIT THEN
      S" Eject on the computer, or Esc here" KEY-BAR THEN
    50 MS
  AGAIN ;
[ELSE]
: USB-JOB ( -- )  S" The card as a USB drive needs CalcForth 1.3's firmware -- any key" DONE ;
[THEN]

\ ---------------------------------------------------------------- the keys
: F-ENTER ( -- )
  ['] PROGRESS IS U-SHOW  ['] ESC? IS U-STOP?
  F-CUR CASE
    0 OF WIFI-HERE? IF CHECK THEN ENDOF
    1 OF FROM-ZIP ENDOF
    2 OF UNDO ENDOF
    3 OF SHARE-FILES ENDOF
    4 OF WIFI-HERE? IF FETCH THEN ENDOF
    5 OF 0 SERIAL ENDOF
    6 OF 1 SERIAL ENDOF
    7 OF USB-JOB ENDOF
  ENDCASE
  ['] U-QUIET IS U-SHOW  ['] FALSE IS U-STOP?  F-DRAW ;
: FILES-PAGE ( -- )
  0 TO F-CUR  F-DRAW
  BEGIN GETKEY
    CASE
      K-UP OF F-CUR 1- #F + #F MOD F-MOVE ENDOF
      K-DOWN OF F-CUR 1+ #F MOD F-MOVE ENDOF
      K-ENTER OF F-ENTER ENDOF
      K-ESC OF EXIT ENDOF
    ENDCASE
  AGAIN ;

FILES-PAGE  -FILES
