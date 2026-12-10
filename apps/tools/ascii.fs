\ ascii.fs -- the ASCII table, and the PicoCalc's characters 128 to 255:
\ each code in decimal, hex, octal and binary, its name, how to type or
\ write it, and its UTF-8 bytes.
\ A CalcForth tool: TOOLS, or  INCLUDE apps/tools/ascii.fs  then  ASCII

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/ucd.fs
DECIMAL

: ABBREV$ ( c -- c-addr u )   \ the short name of a control character
  DUP 32 < IF 3 * S" NULSOHSTXETXEOTENQACKBEL BS HT LF VT FF CR SO SIDLEDC1DC2DC3DC4NAKSYNETBCAN EMSUBESC FS GS RS US" DROP + 3 -LEADING EXIT THEN
  DUP 127 = IF DROP S" DEL" EXIT THEN
  DUP 128 160 WITHIN IF 128 - 4 * S" PAD HOP BPH NBH IND NEL SSA ESA HTS HTJ VTS PLD PLU RI  SS2 SS3 DCS PU1 PU2 STS CCH MW  SPA EPA SOS SGCISCI CSI ST  OSC PM  APC " DROP + 4 -TRAILING EXIT THEN
  DROP 0 0 ;
: ESCAPE$ ( c -- c-addr u )   \ how C writes it, if it has a short form
  CASE 0 OF S" \0" ENDOF 7 OF S" \a" ENDOF 8 OF S" \b" ENDOF 9 OF S" \t" ENDOF
       10 OF S" \n" ENDOF 11 OF S" \v" ENDOF 12 OF S" \f" ENDOF 13 OF S" \r" ENDOF
       27 OF S" \e" ENDOF 34 OF S\" \\\"" ENDOF 39 OF S" \'" ENDOF 92 OF S" \\" ENDOF
       >R 0 0 R>
  ENDCASE ;
: ENTITY$ ( c -- c-addr u )   \ an HTML entity with a name
  CASE 34 OF S" &quot;" ENDOF 38 OF S" &amp;" ENDOF 39 OF S" &apos;" ENDOF 60 OF S" &lt;" ENDOF
       62 OF S" &gt;" ENDOF 160 OF S" &nbsp;" ENDOF 169 OF S" &copy;" ENDOF 174 OF S" &reg;" ENDOF
       176 OF S" &deg;" ENDOF 177 OF S" &plusmn;" ENDOF 181 OF S" &micro;" ENDOF 183 OF S" &middot;" ENDOF
       215 OF S" &times;" ENDOF 247 OF S" &divide;" ENDOF
       >R 0 0 R>
  ENDCASE ;

0 VALUE CODE      \ the code chosen
: HALF ( -- base )  CODE 128 AND ;
: CELL-AT ( c -- col row )  127 AND 16 /MOD 6 * 5 + SWAP 2 + ;
CREATE ONE 1 ALLOT
: SHOW-CELL ( c -- )
  DUP CODE = DUP IF CYAN ELSE BLACK THEN TEXT-BG !  {: c sel :}
  c CELL-AT S"     " AT-TEXT
  c 32 < c 127 = OR IF
    sel IF BLACK ELSE LIGHT-GRAY THEN COLOR  c CELL-AT c ABBREV$ AT-TEXT
  ELSE
    sel IF BLACK ELSE WHITE THEN COLOR
    c 32 = IF c CELL-AT S" SP" AT-TEXT ELSE
    c 160 = IF c CELL-AT S" NBSP" AT-TEXT ELSE
    c 173 = IF c CELL-AT S" SHY" AT-TEXT ELSE
      c ONE C!  c CELL-AT SWAP 1+ SWAP ONE 1 AT-TEXT THEN THEN THEN
  THEN  BLACK TEXT-BG ! ;
: SHOW-TABLE ( -- )
  YELLOW COLOR
  8 0 DO I 6 * 6 + 1 HALF 16 / I + 1 HEX$ AT-TEXT LOOP
  16 0 DO 1 I 2 + I 1 HEX$ AT-TEXT LOOP
  LIGHT-GRAY COLOR 0 1 S" hex" AT-TEXT
  128 0 DO HALF I + SHOW-CELL LOOP ;
: BINARY$ ( c -- c-addr u )  <$ 8 0 DO DUP 7 I - RSHIFT 1 AND [CHAR] 0 + $C+ I 3 = IF BL $C+ THEN LOOP DROP $> ;
: DETAILS ( -- )
  19 23 CLEAR-ROWS  WHITE COLOR
  $CLEAR S" Dec " $+ CODE N>$ $+  S"    Hex " $+ CODE 2 HEX$ $+
  S"    Oct " $+ BASE @ 8 BASE ! CODE N>$ $+ BASE !  S"    Bin " $+ CODE BINARY$ $+  0 19 $@ AT-TEXT
  CODE 128 160 WITHIN IF
    $CLEAR S" PicoCalc: " $+ CODE ONE C! ONE 1 $+ BL $C+ CODE GLYPH>CP DUP CP$ $+ BL $C+ NAME$ $+
    CYAN COLOR 0 20 $@ 53 AT-FIELD
    $CLEAR S" Latin-1: " $+ CODE ABBREV$ $+ S" , " $+ CODE NAME$ $+
  ELSE $CLEAR CODE CP$ $+ BL $C+ CODE NAME$ $+ CODE 32 < CODE 127 = OR IF S"  (" $+ CODE ABBREV$ $+ [CHAR] ) $C+ THEN
  THEN  YELLOW COLOR 0 21 $@ 53 AT-FIELD
  WHITE COLOR $CLEAR
  CODE 32 < IF S" Ctrl-" $+ CODE 64 + $C+ S"    " $+ THEN
  CODE ESCAPE$ ?DUP IF S" C " $+ $+ S"    " $+ ELSE DROP THEN
  S" HTML &#" $+ CODE N>$ $+ [CHAR] ; $C+  CODE ENTITY$ ?DUP IF BL $C+ $+ ELSE DROP THEN
  S"    UTF-8 " $+ CODE 128 160 WITHIN IF CODE GLYPH>CP ELSE CODE THEN UTF8
  0 ?DO DUP I + C@ 2 HEX$ $+ BL $C+ LOOP DROP
  0 22 $@ 53 AT-FIELD ;
: ASCII-SCREEN ( -- )
  BLACK FILL-SCREEN BLACK TEXT-BG !
  HALF IF S" The PicoCalc's characters 128 to 255" ELSE S" ASCII, 0 to 127" THEN TITLE-BAR
  SHOW-TABLE DETAILS
  S" Arrows move, type a key to find it, Tab: other half" KEY-BAR ;
: GO ( c -- )   \ choose another code
  255 AND  DUP 128 AND HALF <> SWAP CODE SWAP TO CODE  ( new-half? old )
  SWAP IF DROP ASCII-SCREEN ELSE SHOW-CELL CODE SHOW-CELL DETAILS THEN ;
: ASCII-HELP ( -- )
  S" ASCII table" TEXT-PAGE
  S" Up and Down move by one, Left and Right by 16." PAGE-LINE
  S" Typing a key finds its code; Tab shows the other" PAGE-LINE
  S" half (128 to 255); Esc leaves." PAGE-LINE  S" " PAGE-LINE
  S" Codes 0 to 31 and 127 are controls: Ctrl with a" PAGE-LINE
  S" letter types them on most terminals (Ctrl-M is CR)." PAGE-LINE  S" " PAGE-LINE
  S" Above 127 the PicoCalc's fonts follow Latin-1, the" PAGE-LINE
  S" first 256 characters of Unicode, except 128 to 159," PAGE-LINE
  S" controls in Latin-1, which the PicoCalc draws as" PAGE-LINE
  S" lines, blocks, arrows and card suits (shown in" PAGE-LINE
  S" cyan with their Unicode names)." PAGE-LINE
  WAIT-PAGE ;
: ASCII ( -- )
  APP-SCREEN  ASCII-SCREEN
  BEGIN
    GETKEY CASE
      K-UP OF CODE 1- GO ENDOF
      K-DOWN OF CODE 1+ GO ENDOF
      K-LEFT OF CODE 16 - GO ENDOF
      K-RIGHT OF CODE 16 + GO ENDOF
      9 OF CODE 128 XOR GO ENDOF
      K-ESC OF END-APP-SCREEN EXIT ENDOF
      K-F1 OF ASCII-HELP ASCII-SCREEN ENDOF
      DUP 32 127 WITHIN IF DUP GO THEN
    ENDCASE
  AGAIN ;
