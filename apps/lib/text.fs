\ text.fs -- text for the PicoCalc's fonts: UTF-8, the characters the fonts
\ can draw and stand-ins for the rest, HTML and XML made plain, lines broken
\ to fit the screen, and searching that ignores case.
\ CalcForth apps library.   REQUIRE apps/lib/text.fs
\
\   CREATE BUF 500 ALLOT
\   BUF 500 <OUT  S" <p>Fish &amp; chips</p>" HTML>OUT  OUT> TYPE   \ Fish & chips
\   S" one two three" 7 NEXT-LINE TYPE 2DROP                        \ one two
\   S" Hello World" S" world" ISEARCH . .                           \ -1 6
\
\ The words that convert text write it to an output buffer that <OUT sets
\ up; OUT> gives what they wrote. What does not fit is left out.

REQUIRE apps/lib/util.fs
DECIMAL

: T, ( c-addr u -- )  HERE OVER ALLOT SWAP MOVE ;   \ text into the dictionary

\ ---------------------------------------------------------------- output

0 VALUE OUT-BUF   0 VALUE OUT-LEN   0 VALUE OUT-MAX
: <OUT ( c-addr size -- )  TO OUT-MAX TO OUT-BUF  0 TO OUT-LEN ;
: OUT> ( -- c-addr u )  OUT-BUF OUT-LEN ;
: OUT-C ( char -- )
  OUT-LEN OUT-MAX < IF OUT-BUF OUT-LEN + C!  OUT-LEN 1+ TO OUT-LEN ELSE DROP THEN ;
: OUT-S ( c-addr u -- )  BOUNDS ?DO I C@ OUT-C LOOP ;
: OUT-FULL? ( -- flag )  OUT-LEN OUT-MAX < 0= ;
: OUT-LAST ( -- char )  OUT-LEN IF OUT-BUF OUT-LEN + 1- C@ ELSE 10 THEN ;  \ 10 before anything
: OUT-SPACE ( -- )  OUT-LAST DUP BL <> SWAP 10 <> AND IF BL OUT-C THEN ;   \ one space, not two
: OUT-BREAK ( -- )   \ a new line, unless one has just begun
  OUT-LAST BL = IF OUT-LEN 1- TO OUT-LEN THEN  OUT-LAST 10 <> IF 10 OUT-C THEN ;
: OUT-PARA ( -- )    \ a blank line, unless there is one already
  OUT-LEN 0= IF EXIT THEN  OUT-BREAK
  OUT-LEN 2 < IF EXIT THEN  OUT-BUF OUT-LEN + 2 - C@ 10 <> IF 10 OUT-C THEN ;
: OUT-TRIM ( -- )    \ no spaces or line ends at the end
  BEGIN OUT-LEN WHILE OUT-LAST BL 1+ U< WHILE OUT-LEN 1- TO OUT-LEN REPEAT THEN ;

\ ---------------------------------------------------------------- UTF-8

CREATE UTF8-BUF 4 ALLOT
\ The UTF-8 bytes of a code point (in a buffer the next UTF8 reuses)
: UTF8 ( cp -- c-addr u )
  DUP $80 U< IF UTF8-BUF C! UTF8-BUF 1 EXIT THEN
  DUP $800 U< IF DUP 6 RSHIFT $C0 OR UTF8-BUF C!  $3F AND $80 OR UTF8-BUF 1+ C!  UTF8-BUF 2 EXIT THEN
  DUP $10000 U< IF
    DUP 12 RSHIFT $E0 OR UTF8-BUF C!  DUP 6 RSHIFT $3F AND $80 OR UTF8-BUF 1+ C!
    $3F AND $80 OR UTF8-BUF 2 + C!  UTF8-BUF 3 EXIT THEN
  DUP 18 RSHIFT $F0 OR UTF8-BUF C!  DUP 12 RSHIFT $3F AND $80 OR UTF8-BUF 1+ C!
  DUP 6 RSHIFT $3F AND $80 OR UTF8-BUF 2 + C!  $3F AND $80 OR UTF8-BUF 3 + C!  UTF8-BUF 4 ;

\ The first character of some UTF-8 text: its code point and how many bytes
\ it took, or -1 1 for a byte that does not start a good character
: UTF8@ ( c-addr u -- cp n )
  DUP 0= IF 2DROP -1 0 EXIT THEN
  OVER C@ DUP $80 U< IF NIP NIP 1 EXIT THEN
  DUP $E0 AND $C0 = IF $1F AND 2 ELSE DUP $F0 AND $E0 = IF $0F AND 3 ELSE
    DUP $F8 AND $F0 = IF $07 AND 4 ELSE DROP 2DROP -1 1 EXIT THEN THEN THEN
  {: a u cp n :}
  u n < IF -1 1 EXIT THEN
  n 1 ?DO a I + C@ DUP $C0 AND $80 <> IF DROP -1 1 UNLOOP EXIT THEN $3F AND cp 6 LSHIFT OR TO cp LOOP
  cp n ;
\ The same, but a byte that is not good UTF-8 is taken as a Latin-1 character
: UTF8-NEXT ( c-addr u -- cp n )
  DUP 0= IF 2DROP 0 0 EXIT THEN
  2DUP UTF8@ OVER 0< IF 2DROP DROP C@ 1 ELSE 2SWAP 2DROP THEN ;

\ UTF-8 a byte at a time, for text that comes in pieces: a byte that is not
\ good UTF-8 is taken as Latin-1
0 VALUE U8-NEED   0 VALUE U8-CP
: U8-BYTE ( byte -- cp true | false )
  U8-NEED IF
    DUP $C0 AND $80 = IF $3F AND U8-CP 6 LSHIFT OR TO U8-CP
      U8-NEED 1- DUP TO U8-NEED IF FALSE ELSE U8-CP TRUE THEN EXIT THEN
    0 TO U8-NEED THEN
  DUP $80 U< IF TRUE EXIT THEN
  DUP $E0 AND $C0 = IF $1F AND TO U8-CP 1 TO U8-NEED FALSE EXIT THEN
  DUP $F0 AND $E0 = IF $0F AND TO U8-CP 2 TO U8-NEED FALSE EXIT THEN
  DUP $F8 AND $F0 = IF $07 AND TO U8-CP 3 TO U8-NEED FALSE EXIT THEN
  TRUE ;

\ ---------------------------------------------------------------- the fonts

\ Codes 128 to 159 of the fonts draw these characters
CREATE GRAPHICS
  $2500 , $2502 , $250C , $2510 , $2514 , $2518 , $251C , $2524 ,
  $252C , $2534 , $253C , $2588 , $2580 , $2584 , $258C , $2590 ,
  $2591 , $2592 , $2593 , $2190 , $2191 , $2192 , $2193 , $25A0 ,
  $25CF , $2665 , $2666 , $2663 , $2660 , $2713 , $25B2 , $25BC ,
\ The font character that draws a code point, or 0 if the fonts have none
: GLYPH ( cp -- char | 0 )
  DUP $20 $7F WITHIN OVER $A0 $100 WITHIN OR IF EXIT THEN
  32 0 DO DUP GRAPHICS I CELLS + @ = IF DROP 128 I + UNLOOP EXIT THEN LOOP DROP 0 ;
\ The code point a font character shows
: GLYPH>CP ( char -- cp )  DUP 128 160 WITHIN IF 128 - CELLS GRAPHICS + @ THEN ;

\ Letters the fonts lack, as the letters they are made from (made from
\ Unicode's decompositions): Latin Extended-A and -B (U+0100-024F) and
\ Latin Extended Additional (U+1E00-1EFF) one letter each; Greek (U+0386-
\ 03CE) in two characters each, and Cyrillic (U+0400-045F) in four
CREATE LATIN-X
  S" AaAaAaCcCcCcCcDdDdEeEeEeEeEeGgGgGgGgHhHhIiIiIiIiIiIiJjKkkLlLlLlLlLlNnNnNnn" T,
  S" NnOoOoOoOoRrRrRrSsSsSsSsTtTtTtUuUuUuUuUuUuWwYyYZzZzZzsbBBb???CcDDDd????FfG" T,
  S" ???IKkl??NnOOo??Pp?????tTtTUu?VYyZz?????????????DDdLLlNNnAaIiOoUuUuUuUuUu?" T,
  S" AaAa??GgGgKkOoOo??jDDdGgHWNnAa????AaAaEeEeIiIiOoOoRrRrUuUuSsTt??Hh??????Aa" T,
  S" EeOoOoOoOoYy??????ACcLT????BU?EeJj??RrYyAaBbBbBbCcDdDdDdDdDdEeEeEeEeEeFfGg" T,
  S" HhHhHhHhHhIiIiKkKkKkLlLlLlLlMmMmMmNnNnNnNnOoOoOoOoPpPpRrRrRrRrSsSsSsSsSsTt" T,
  S" TtTtTtUuUuUuUuUuVvVvWwWwWwWwWwXxXxYyZzZzZzhtwyas??S?AaAaAaAaAaAaAaAaAaAaAa" T,
  S" AaEeEeEeEeEeEeEeEeIiIiOoOoOoOoOoOoOoOoOoOoOoOoUuUuUuUuUuUuUuYyYyYyYy??????" T,
ALIGN
CREATE GREEK-X
  S" A ? E I I ? O ? Y O i A B G D E Z I ThI K L M N X O P R ? S T Y F ChPsO I " T,
  S" Y a e i i y a b g d e z i thi k l m n x o pir s s t y f chpso i y o y o " T,
ALIGN
CREATE CYRILLIC-X
  S" E   Yo  Dj  G   Ye  Dz  I   Yi  J   Lj  Nj  C   K   I   U   Dz  A   B   " T,
  S" V   G   D   E   Zh  Z   I   Y   K   L   M   N   O   P   R   S   T   U   " T,
  S" F   Kh  Ts  Ch  Sh  Shch    Y   '   E   Yu  Ya  a   b   v   g   d   e   " T,
  S" zh  z   i   y   k   l   m   n   o   p   r   s   t   u   f   kh  ts  ch  " T,
  S" sh  shch    y   '   e   yu  ya  e   yo  dj  g   ye  dz  i   yi  j   lj  " T,
  S" nj  c   k   i   u   dz  " T,
ALIGN

CREATE SUP-BUF 2 ALLOT
\ What to draw for a code point: a font character, or a few characters
\ that stand for it (none for those that are only marks or controls)
: STAND-IN ( cp -- char false | c-addr u true )
  DUP 10 = IF FALSE EXIT THEN
  DUP 9 = IF DROP BL FALSE EXIT THEN
  DUP BL U< OVER $7F = OR IF DROP S" " TRUE EXIT THEN
  DUP GLYPH ?DUP IF NIP FALSE EXIT THEN
  DUP $3BC = IF DROP $B5 FALSE EXIT THEN                              \ mu: the micro sign
  DUP $100 $250 WITHIN IF $100 - LATIN-X + C@ FALSE EXIT THEN
  DUP $1E00 $1F00 WITHIN IF $1E00 - 336 + LATIN-X + C@ FALSE EXIT THEN
  DUP $386 $3CF WITHIN IF $386 - 2* GREEK-X + 2 -TRAILING TRUE EXIT THEN
  DUP $400 $460 WITHIN IF $400 - 4 * CYRILLIC-X + 4 -TRAILING TRUE EXIT THEN
  DUP $300 $370 WITHIN OVER $FE00 $FE10 WITHIN OR IF DROP S" " TRUE EXIT THEN   \ marks
  DUP $2080 $208A WITHIN IF $2080 - [CHAR] 0 + FALSE EXIT THEN        \ subscript digits
  DUP $2070 $207C WITHIN IF                                           \ superscripts: ^2
    $2070 - S" 0i??456789+-" DROP + C@ SUP-BUF 1+ C!  [CHAR] ^ SUP-BUF C!  SUP-BUF 2 TRUE EXIT THEN
  DUP $2000 $200B WITHIN OVER $202F = OR OVER $205F = OR OVER $3000 = OR IF DROP BL FALSE EXIT THEN
  CASE
    $80 OF S" EUR" TRUE ENDOF        $82 OF [CHAR] , FALSE ENDOF      $84 OF S" ,," TRUE ENDOF
    $85 OF S" ..." TRUE ENDOF        $8B OF [CHAR] < FALSE ENDOF      $91 OF [CHAR] ' FALSE ENDOF
    $92 OF [CHAR] ' FALSE ENDOF      $93 OF [CHAR] " FALSE ENDOF      $94 OF [CHAR] " FALSE ENDOF
    $95 OF 183 FALSE ENDOF           $96 OF [CHAR] - FALSE ENDOF      $97 OF S" --" TRUE ENDOF
    $99 OF S" TM" TRUE ENDOF         $9B OF [CHAR] > FALSE ENDOF
    $2010 OF [CHAR] - FALSE ENDOF    $2011 OF [CHAR] - FALSE ENDOF    $2012 OF [CHAR] - FALSE ENDOF
    $2013 OF [CHAR] - FALSE ENDOF    $2212 OF [CHAR] - FALSE ENDOF    $2014 OF S" --" TRUE ENDOF
    $2015 OF S" --" TRUE ENDOF       $2018 OF [CHAR] ' FALSE ENDOF    $2019 OF [CHAR] ' FALSE ENDOF
    $201A OF [CHAR] ' FALSE ENDOF    $201B OF [CHAR] ' FALSE ENDOF    $2032 OF [CHAR] ' FALSE ENDOF
    $201C OF [CHAR] " FALSE ENDOF    $201D OF [CHAR] " FALSE ENDOF    $201E OF [CHAR] " FALSE ENDOF
    $201F OF [CHAR] " FALSE ENDOF    $2033 OF [CHAR] " FALSE ENDOF    $2026 OF S" ..." TRUE ENDOF
    $2022 OF 183 FALSE ENDOF         $2023 OF 183 FALSE ENDOF         $2027 OF 183 FALSE ENDOF
    $2219 OF 183 FALSE ENDOF         $22C5 OF 183 FALSE ENDOF         $2039 OF [CHAR] < FALSE ENDOF
    $203A OF [CHAR] > FALSE ENDOF    $200B OF S" " TRUE ENDOF         $200C OF S" " TRUE ENDOF
    $200D OF S" " TRUE ENDOF         $200E OF S" " TRUE ENDOF         $200F OF S" " TRUE ENDOF
    $2060 OF S" " TRUE ENDOF         $FEFF OF S" " TRUE ENDOF         $20AC OF S" EUR" TRUE ENDOF
    $2122 OF S" TM" TRUE ENDOF       $2116 OF S" No." TRUE ENDOF      $2264 OF S" <=" TRUE ENDOF
    $2265 OF S" >=" TRUE ENDOF       $2260 OF S" /=" TRUE ENDOF       $2248 OF [CHAR] ~ FALSE ENDOF
    $221E OF S" inf" TRUE ENDOF      $2215 OF [CHAR] / FALSE ENDOF    $2217 OF [CHAR] * FALSE ENDOF
    $221A OF S" sqrt" TRUE ENDOF     $21D2 OF S" =>" TRUE ENDOF       $21D0 OF S" <=" TRUE ENDOF
    $2194 OF S" <->" TRUE ENDOF      $27F6 OF S" ->" TRUE ENDOF       $2794 OF S" ->" TRUE ENDOF
    $2605 OF [CHAR] * FALSE ENDOF    $2606 OF [CHAR] * FALSE ENDOF    $25B6 OF [CHAR] > FALSE ENDOF
    $25BA OF [CHAR] > FALSE ENDOF    $25C0 OF [CHAR] < FALSE ENDOF    $25C4 OF [CHAR] < FALSE ENDOF
    $25AA OF 151 FALSE ENDOF         $25FC OF 151 FALSE ENDOF         $25FE OF 151 FALSE ENDOF
    $2714 OF 157 FALSE ENDOF         $2715 OF [CHAR] x FALSE ENDOF    $2717 OF [CHAR] x FALSE ENDOF
    $2718 OF [CHAR] x FALSE ENDOF    $2153 OF S" 1/3" TRUE ENDOF      $2154 OF S" 2/3" TRUE ENDOF
    $215B OF S" 1/8" TRUE ENDOF
    >R [CHAR] ? FALSE R>
  ENDCASE ;
: OUT-CP ( cp -- )  STAND-IN IF OUT-S ELSE OUT-C THEN ;   \ a code point, as the fonts can show it
: UTF8>OUT ( c-addr u -- )   \ UTF-8 text in the fonts' characters
  BEGIN DUP WHILE 2DUP UTF8-NEXT >R OUT-CP R> /STRING REPEAT 2DROP ;

\ ---------------------------------------------------------------- searching

: INDEX-OF ( c-addr u char -- n | -1 )   \ where a character first is
  -ROT 0 ?DO 2DUP I + C@ = IF 2DROP I UNLOOP EXIT THEN LOOP 2DROP -1 ;
\ Where some text first is in other text, with no regard to case
: ISEARCH ( c-addr u c-addr2 u2 -- offset true | false )
  {: a u b v :}
  v 0= IF 0 TRUE EXIT THEN
  b C@ >UPPER {: c0 :}
  u v - 1+ 0 MAX 0 ?DO
    a I + C@ >UPPER c0 = IF a I + v b v PREFIX? IF I UNLOOP TRUE EXIT THEN THEN
  LOOP FALSE ;
: ISAME? ( c-addr u c-addr2 u2 -- flag )   \ the same text, ignoring case?
  2 PICK OVER = IF PREFIX? ELSE 2DROP 2DROP FALSE THEN ;
: SKIP-PAST ( c-addr u char -- c-addr' u' )   \ the text after a character, or nothing
  >R BEGIN DUP WHILE OVER C@ R@ <> WHILE 1 /STRING REPEAT 1 /STRING THEN R> DROP ;
: STR-PAST ( c-addr u c-addr2 u2 -- c-addr' u' )   \ the text after some text (any case), or nothing
  DUP >R 2OVER 2SWAP ISEARCH IF R> + /STRING ELSE R> DROP + 0 THEN ;
\ Which word of a list of words a name is (the case counts)
: NAME# ( c-addr u list-addr list-u -- n true | false )
  2SWAP {: a u | n :}
  BEGIN DUP WHILE NEXT-TOKEN a u COMPARE 0= IF 2DROP n TRUE EXIT THEN n 1+ TO n REPEAT
  2DROP FALSE ;

\ ---------------------------------------------------------------- HTML and XML

\ The names of the entities for U+00A0 to U+00FF, in order, and others
HERE
  S" nbsp iexcl cent pound curren yen brvbar sect uml copy ordf laquo not shy reg macr " T,
  S" deg plusmn sup2 sup3 acute micro para middot cedil sup1 ordm raquo frac14 frac12 " T,
  S" frac34 iquest Agrave Aacute Acirc Atilde Auml Aring AElig Ccedil Egrave Eacute " T,
  S" Ecirc Euml Igrave Iacute Icirc Iuml ETH Ntilde Ograve Oacute Ocirc Otilde Ouml " T,
  S" times Oslash Ugrave Uacute Ucirc Uuml Yacute THORN szlig agrave aacute acirc " T,
  S" atilde auml aring aelig ccedil egrave eacute ecirc euml igrave iacute icirc iuml " T,
  S" eth ntilde ograve oacute ocirc otilde ouml divide oslash ugrave uacute ucirc uuml " T,
  S" yacute thorn yuml" T,
HERE OVER -  ALIGN 2CONSTANT LATIN1-NAMES
HERE
  S" amp lt gt quot apos rsquo lsquo sbquo rdquo ldquo bdquo ndash mdash hellip bull " T,
  S" trade euro larr uarr rarr darr harr hearts minus prime Prime thinsp ensp emsp " T,
  S" zwnj zwj lrm rlm oelig OElig scaron Scaron Yuml fnof circ tilde dagger Dagger " T,
  S" permil lsaquo rsaquo infin ne le ge asymp mu pi Omega alpha beta gamma delta " T,
  S" lambda sigma theta deg" T,
HERE OVER -  ALIGN 2CONSTANT OTHER-NAMES
CREATE OTHER-CPS
  38 , 60 , 62 , 34 , 39 , $2019 , $2018 , $201A , $201D , $201C , $201E , $2013 , $2014 ,
  $2026 , $2022 , $2122 , $20AC , $2190 , $2191 , $2192 , $2193 , $2194 , $2665 , $2212 ,
  $2032 , $2033 , $2009 , $2002 , $2003 , $200C , $200D , $200E , $200F , $153 , $152 ,
  $161 , $160 , $178 , $192 , $2C6 , $2DC , $2020 , $2021 , $2030 , $2039 , $203A ,
  $221E , $2260 , $2264 , $2265 , $2248 , $3BC , $3C0 , $3A9 , $3B1 , $3B2 , $3B3 , $3B4 ,
  $3BB , $3C3 , $3B8 , $B0 ,

\ The character an entity stands for, from its name (without & and ;):
\ amp, eacute and the like, or a number (#8217 or #x2019)
: ENTITY ( c-addr u -- cp true | false )
  DUP 2 < IF 2DROP FALSE EXIT THEN
  OVER C@ [CHAR] # = IF
    1 /STRING  DUP 0= IF 2DROP FALSE EXIT THEN
    OVER C@ >UPPER [CHAR] X = IF 1 /STRING 16 ELSE 10 THEN
    BASE @ >R BASE !  0 0 2SWAP >NUMBER  R> BASE !
    NIP IF 2DROP FALSE ELSE D>S DUP $110000 U< IF TRUE ELSE DROP FALSE THEN THEN EXIT
  THEN
  2DUP LATIN1-NAMES NAME# IF NIP NIP $A0 + TRUE EXIT THEN
  OTHER-NAMES NAME# IF CELLS OTHER-CPS + @ TRUE EXIT THEN  FALSE ;

\ The entities of XML text replaced by their UTF-8 bytes, in place: the
\ text can only get shorter
: XML-UNESCAPE ( c-addr u -- c-addr u' )
  {: a u | i j :}
  BEGIN i u < WHILE
    a i + C@ [CHAR] & = IF
      a i + 1+ u i - 1- 12 MIN [CHAR] ; INDEX-OF  DUP 0> IF
        a i + 1+ OVER ENTITY IF
          UTF8 DUP >R a j + SWAP MOVE  R> j + TO j  i + 2 + TO i
        ELSE DROP a i + C@ a j + C!  j 1+ TO j  i 1+ TO i THEN
      ELSE DROP a i + C@ a j + C!  j 1+ TO j  i 1+ TO i THEN
    ELSE a i + C@ a j + C!  j 1+ TO j  i 1+ TO i THEN
  REPEAT a j ;

CREATE TAG-BUF 16 ALLOT
\ The name at the start of a tag (after its <): up to a space, > or a / after it
: TAG-NAME ( c-addr u -- c-addr n )
  {: a u :} u 0 ?DO a I + C@ DUP BL 1+ U< OVER [CHAR] > = OR SWAP [CHAR] / = I 0<> AND OR
    IF a I UNLOOP EXIT THEN LOOP a u ;
: LISTED? ( name-addr u list-addr u -- flag )   \ is |name| in a list such as |p|div|
  2SWAP DUP 13 > IF 2DROP 2DROP FALSE EXIT THEN
  [CHAR] | TAG-BUF C!  DUP >R TAG-BUF 1+ SWAP MOVE  [CHAR] | TAG-BUF R@ 1+ + C!
  TAG-BUF R> 2 + ISEARCH IF DROP TRUE ELSE FALSE THEN ;
: BREAK-TAG ( name-addr u -- )   \ the new line or blank line a tag makes
  2DUP S" |br|tr|/tr|dt|dd|" LISTED? IF 2DROP OUT-BREAK EXIT THEN
  2DUP S" |li|" LISTED? IF 2DROP OUT-BREAK 183 OUT-C BL OUT-C EXIT THEN
  DUP IF OVER C@ [CHAR] / = IF 1 /STRING THEN THEN
  S" |p|div|blockquote|ul|ol|dl|table|hr|h1|h2|h3|h4|h5|h6|pre|figure|section|article|header|footer|"
  LISTED? IF OUT-PARA THEN ;
: SKIP-ELEMENT ( c-addr u name-addr n -- c-addr' u' )   \ past </name>
  DUP 12 > IF 2DROP EXIT THEN
  S" </" TAG-BUF SWAP MOVE  DUP >R TAG-BUF 2 + SWAP MOVE
  TAG-BUF R> 2 + STR-PAST  [CHAR] > SKIP-PAST ;
: TAG? ( c-addr u -- flag )   \ does a < start a tag (and is not just a less-than sign)?
  DUP 2 < IF 2DROP FALSE EXIT THEN
  DROP 1+ C@ DUP >UPPER [CHAR] A [CHAR] Z 1+ WITHIN SWAP S" /!?" ROT INDEX-OF 0< 0= OR ;
: HTML-TAG ( c-addr u -- c-addr' u' )   \ at a <: what the tag does, and past it
  1 /STRING 2DUP TAG-NAME
  2DUP S" !--" PREFIX? IF 2DROP S" -->" STR-PAST EXIT THEN
  2DUP S" |script|style|" LISTED? IF SKIP-ELEMENT EXIT THEN
  BREAK-TAG [CHAR] > SKIP-PAST ;
: HTML-ENTITY ( c-addr u -- c-addr' u' )   \ at an &: the character it names, and past it
  2DUP 1 /STRING 12 MIN [CHAR] ; INDEX-OF
  DUP 0> IF >R OVER 1+ R@ ENTITY IF OUT-CP R> 2 + /STRING EXIT THEN R> THEN
  DROP [CHAR] & OUT-C 1 /STRING ;
\ HTML as plain text: tags left out (some making new lines), entities
\ replaced, each run of spaces made one, UTF-8 in the fonts' characters
: HTML>OUT ( c-addr u -- )
  BEGIN DUP WHILE
    OVER C@ [CHAR] < = IF 2DUP TAG? IF HTML-TAG ELSE [CHAR] < OUT-C 1 /STRING THEN ELSE
    OVER C@ [CHAR] & = IF HTML-ENTITY ELSE
    OVER C@ BL 1+ U< IF OUT-SPACE 1 /STRING ELSE
    2DUP UTF8-NEXT >R OUT-CP R> /STRING THEN THEN THEN
  REPEAT 2DROP ;

\ The text inside <![CDATA[ ... ]]>, and true if it was there
: CDATA ( c-addr u -- c-addr' u' flag )
  TRIM 2DUP S" <![CDATA[" PREFIX? 0= IF FALSE EXIT THEN
  9 /STRING  2DUP S" ]]>" SEARCH IF NIP - ELSE 2DROP THEN TRUE ;
\ The text of an XML element as plain text. Inside CDATA it is HTML; if
\ not, its entities are replaced first (in place, changing the text) and
\ what that leaves is taken as HTML.
: XML>OUT ( c-addr u -- )  CDATA IF HTML>OUT ELSE XML-UNESCAPE HTML>OUT THEN ;

\ Find an element in XML: what is inside it. The text of its start tag
\ after the name is left in EL-ATTRS #EL-ATTRS, and the end of the element
\ in EL-END. An element that does not end takes the rest of the text.
0 VALUE EL-ATTRS   0 VALUE #EL-ATTRS   0 VALUE EL-END
CREATE EL-NAME 40 ALLOT
: ELEMENT ( c-addr u name-addr n -- inner-addr inner-u true | false )
  {: a u nm n :}
  n 37 > IF FALSE EXIT THEN
  [CHAR] < EL-NAME C!  nm EL-NAME 1+ n MOVE
  a u BEGIN
    EL-NAME n 1+ SEARCH 0= IF 2DROP FALSE EXIT THEN
    n 1+ /STRING
    DUP IF OVER C@ DUP BL 1+ U< OVER [CHAR] > = OR SWAP [CHAR] / = OR ELSE FALSE THEN
  0= WHILE REPEAT
  2DUP [CHAR] > INDEX-OF  DUP 0< IF DROP 2DROP FALSE EXIT THEN
  {: p r k :}
  p TO EL-ATTRS  k TO #EL-ATTRS
  k IF p k + 1- C@ [CHAR] / = IF p k + 1+ DUP TO EL-END 0 TRUE EXIT THEN THEN   \ <name ... />
  [CHAR] < EL-NAME C!  [CHAR] / EL-NAME 1+ C!  nm EL-NAME 2 + n MOVE
  p k + 1+ r k - 1-  2DUP EL-NAME n 2 + SEARCH IF
    2DUP [CHAR] > SKIP-PAST DROP TO EL-END  DROP NIP OVER -
  ELSE 2DROP 2DUP + TO EL-END THEN TRUE ;
\ The value of an attribute in the text of a start tag: href="..." or href='...'
: ATTR ( tag-addr tag-u name-addr n -- value-addr value-u true | false )
  {: t tu nm n :}
  t tu BEGIN nm n SEARCH WHILE
    OVER t > IF OVER 1- C@ BL 1+ U< ELSE FALSE THEN IF
      n /STRING -LEADING  DUP IF OVER C@ [CHAR] = = ELSE FALSE THEN IF
        1 /STRING -LEADING  DUP IF OVER C@ DUP [CHAR] " = SWAP [CHAR] ' = OR ELSE FALSE THEN IF
          OVER C@ >R 1 /STRING 2DUP R> INDEX-OF DUP 0< IF DROP ELSE NIP TRUE EXIT THEN
        THEN
      THEN
    ELSE 1 /STRING THEN
  REPEAT 2DROP FALSE ;

\ ---------------------------------------------------------------- lines

\ The next line of text that fits in width characters, broken after a
\ space if it can be, or at a line end (10); and the text after it
: NEXT-LINE ( c-addr u width -- rest-addr rest-u line-addr line-u )
  {: a u w :}
  u 0 ?DO a I + C@ 10 = IF a I + 1+ u I - 1- a I UNLOOP EXIT THEN  I w = IF LEAVE THEN LOOP
  u w <= IF a u + 0 a u EXIT THEN
  w BEGIN DUP 0> WHILE
    a OVER + C@ BL = IF a OVER + 1+ u 2 PICK - 1- ROT a SWAP EXIT THEN
  1- REPEAT DROP
  a w + u w - a w ;
: #LINES ( c-addr u width -- n )   \ how many lines text takes at a width
  {: w :} 0 -ROT BEGIN DUP WHILE w NEXT-LINE 2DROP ROT 1+ -ROT REPEAT 2DROP ;
