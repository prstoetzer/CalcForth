\ pictures.fs -- Pictures: JPEG, PNG, GIF and BMP files from the SD card,
\ to look at one by one, closer up, or as a slide show.
\ The Media tile of the menu, or  INCLUDE apps/media/pictures.fs  then  PICTURES
\ It starts in the card's pictures folder (or the top of the card).
\ Keys: Right or PgDn the next picture, Left or PgUp the one before; Enter
\ or + goes closer (2, 4 and 8 times), - back; when closer, the arrows move
\ about and PgUp and PgDn change pictures; 1 shows the picture's own
\ pixels, 0 the whole picture again; S starts and stops a slide show; I
\ shows the name and size; F1 help; Esc goes back to the list.
\ JPEG files may be baseline (most are), not progressive; GIF files show
\ their first picture.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/browse.fs
DECIMAL

[UNDEFINED] IMAGE-DRAW [IF] .( Pictures needs CalcForth 1.2.5 or later ) CR ABORT [THEN]

CREATE NOW-PATH 256 ALLOT
0 VALUE PIC-W   0 VALUE PIC-H   0 VALUE WHY      \ the picture's size; why it could not be shown
1 VALUE ZOOM                                     \ 1 the whole; 2, 4, 8 closer; -1 its own pixels
0 VALUE MID-X   0 VALUE MID-Y                    \ the middle of what is shown
0 VALUE SHOW-INFO   0 VALUE SLIDES   0 VALUE NEXT-SLIDE   5000 CONSTANT SLIDE-MS

: ERROR$ ( ior -- c-addr u )
  CASE
    -331 OF S" Not a picture this can read, or a damaged one." ENDOF
    -332 OF S" A kind of picture this cannot show (progressive?)" ENDOF
    -59 OF S" Too big for the memory left." ENDOF
    -28 OF S" Stopped." ENDOF
    >R <$ S" It could not be shown: error " $+ R@ N>$ $+ $> R>
  ENDCASE ;

\ ---------------------------------------------------------------- what is shown
: PART-SIZE ( -- w h )   \ how much of the picture is shown
  ZOOM 0< IF PIC-W 320 MIN PIC-H 320 MIN EXIT THEN
  PIC-W ZOOM / 1 MAX  PIC-H ZOOM / 1 MAX ;
: PART ( -- x y w h )   \ ... and where it starts, round the middle
  PART-SIZE {: w h :}
  MID-X w 2/ - PIC-W w - MIN 0 MAX  MID-Y h 2/ - PIC-H h - MIN 0 MAX  w h ;
: INFO-BAR ( -- )   \ the place in the folder, the size and the name, over the picture
  BLACK TEXT-BG ! WHITE COLOR
  0 0 <$ FOUND# 1+ N>$ $+ [CHAR] / $C+ #FOUND N>$ $+ S"    " $+ PIC-W N>$ $+ S"  x " $+ PIC-H N>$ $+
    ZOOM 1 > IF S"    closer x" $+ ZOOM N>$ $+ THEN  ZOOM 0< IF S"    its own pixels" $+ THEN
    SLIDES IF S"    slide show" $+ THEN $> 53 AT-FIELD
  LIGHT-GRAY COLOR  0 25 NOW-PATH COUNT BASE-NAME 53 AT-FIELD ;
: OWN-PIXELS ( -- ior )   \ one pixel of the picture to one of the screen, in the middle
  PART-SIZE {: w h :}  NOW-PATH COUNT 320 w - 2/ 320 h - 2/ w h IMAGE-DRAW ;
: SHOW ( -- )   \ the picture, as ZOOM says
  BLACK FILL-SCREEN  BLACK TEXT-BG !
  WHY 0= IF
    ZOOM 1 <> IF PART IMAGE-PART THEN
    BLACK COLOR
    ZOOM 0< IF OWN-PIXELS ELSE NOW-PATH COUNT 0 0 320 320 IMAGE-DRAW THEN TO WHY
  THEN
  WHY IF ORANGE COLOR 0 12 WHY ERROR$ 53 AT-FIELD  0 TO WHY  TRUE TO SHOW-INFO THEN
  SHOW-INFO IF INFO-BAR THEN ;
: LOAD ( i -- )   \ picture i of the folder
  DUP TO FOUND#  FOUND NOW-PATH PLACE
  NOW-PATH COUNT IMAGE-SIZE TO WHY TO PIC-H TO PIC-W
  1 TO ZOOM  PIC-W 2/ TO MID-X  PIC-H 2/ TO MID-Y ;

\ ---------------------------------------------------------------- moving
: GO ( n -- )   \ n pictures on (or back)
  #FOUND 0= IF DROP EXIT THEN
  FOUND# + #FOUND + #FOUND MOD LOAD SHOW  TICKS SLIDE-MS + TO NEXT-SLIDE ;
: CLOSER ( -- )  ZOOM 0< IF 1 TO ZOOM THEN  ZOOM 8 < IF ZOOM 2* TO ZOOM SHOW THEN ;
: FURTHER ( -- )  ZOOM 0< IF 1 ELSE ZOOM 2/ 1 MAX THEN TO ZOOM  SHOW ;
: PAN ( dx dy -- )   \ a quarter of the part shown, each way
  ZOOM 1 = IF 2DROP EXIT THEN
  PART-SIZE {: dx dy w h :}
  MID-X dx w * 4 / + w 2/ MAX PIC-W w 2/ - MIN TO MID-X
  MID-Y dy h * 4 / + h 2/ MAX PIC-H h 2/ - MIN TO MID-Y  SHOW ;
: HELP ( -- )
  S" Pictures: keys" TEXT-PAGE
  S" Right, PgDn   the next picture" PAGE-LINE
  S" Left, PgUp    the one before" PAGE-LINE
  S" Enter, +      closer: 2, 4 and 8 times" PAGE-LINE
  S" -             back out" PAGE-LINE
  S" Arrows        when closer, move about the picture" PAGE-LINE
  S" 1             the picture's own pixels, one for one" PAGE-LINE
  S" 0             the whole picture again" PAGE-LINE
  S" S             a slide show: a picture every 5 seconds" PAGE-LINE
  S" I             the name, size and place in the folder" PAGE-LINE
  S" Esc           back to the list" PAGE-LINE
  S" " PAGE-LINE
  S" It shows JPEG (not progressive), PNG, GIF (the first" PAGE-LINE
  S" picture) and BMP files. A big JPEG is shrunk as it" PAGE-LINE
  S" is read, so even photographs show in a second or two." PAGE-LINE
  WAIT-PAGE SHOW ;
: VIEW-KEY ( key -- done? )
  DUP [CHAR] a [CHAR] z 1+ WITHIN IF 32 - THEN
  CASE
    K-RIGHT OF ZOOM 1 = IF 1 GO ELSE 1 0 PAN THEN FALSE ENDOF
    K-LEFT OF ZOOM 1 = IF -1 GO ELSE -1 0 PAN THEN FALSE ENDOF
    K-UP OF 0 -1 PAN FALSE ENDOF
    K-DOWN OF 0 1 PAN FALSE ENDOF
    K-NEXT OF 1 GO FALSE ENDOF
    K-PRIOR OF -1 GO FALSE ENDOF
    BL OF 1 GO FALSE ENDOF
    K-ENTER OF CLOSER FALSE ENDOF
    [CHAR] + OF CLOSER FALSE ENDOF
    [CHAR] = OF CLOSER FALSE ENDOF
    [CHAR] - OF FURTHER FALSE ENDOF
    [CHAR] 1 OF -1 TO ZOOM SHOW FALSE ENDOF
    [CHAR] 0 OF 1 TO ZOOM SHOW FALSE ENDOF
    K-HOME OF 1 TO ZOOM SHOW FALSE ENDOF
    [CHAR] I OF SHOW-INFO 0= TO SHOW-INFO SHOW FALSE ENDOF
    [CHAR] S OF SLIDES 0= TO SLIDES  TICKS SLIDE-MS + TO NEXT-SLIDE  SHOW-INFO IF INFO-BAR THEN FALSE ENDOF
    K-F1 OF HELP FALSE ENDOF
    K-ESC OF TRUE ENDOF
    FALSE SWAP
  ENDCASE ;
: VIEW ( -- )   \ until Esc
  SHOW
  BEGIN
    INKEY ?DUP IF VIEW-KEY IF FALSE TO SLIDES EXIT THEN THEN
    SLIDES IF TICKS NEXT-SLIDE - 0< 0= IF 1 GO  SCREEN-ON THEN THEN
    20 MS
  AGAIN ;

: PICTURES ( -- )
  APP-SCREEN  FALSE TO SLIDES
  S" /pictures"
  BEGIN
    S" Pictures: choose one to look at" 2SWAP S" JPG JPEG PNG GIF BMP" BROWSE
    IF 2DROP FOUND# LOAD VIEW ELSE 2DROP BROWSE-KEY K-ESC = IF END-APP-SCREEN EXIT THEN THEN
    BROWSE-DIR COUNT
  AGAIN ;
