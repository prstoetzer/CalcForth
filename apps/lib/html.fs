\ html.fs -- HTML and XHTML (web pages, the chapters of e-books) as text to
\ read with view.fs: paragraphs, headings, lists, line breaks, pictures'
\ descriptions, entities and UTF-8 in the fonts' characters. It reads one
\ file and writes another a piece at a time, so a long page fits.
\ CalcForth apps library.   REQUIRE apps/lib/html.fs
\
\   in-fileid out-fileid HTML>TEXT
\
\ The text is added to the out file where it stands. Paragraphs end with a
\ blank line. With HTML-HEADS true (as it starts), h1 to h3 become headings
\ that view.fs lists: their lines start with character 1. What is in the
\ head, scripts and styles is left out.

REQUIRE apps/lib/text.fs
DECIMAL

TRUE VALUE HTML-HEADS

\ ---------------------------------------------------------------- writing
CREATE H-OUT 512 ALLOT   0 VALUE #H-OUT   0 VALUE H-FID
0 VALUE H-LAST1   0 VALUE H-LAST2   0 VALUE H-SPACE   0 VALUE H-PRE   0 VALUE H-DEPTH
CREATE H-NUM 16 CELLS ALLOT          \ each list's next number; -1 for a list without
: H-FLUSH ( -- )  H-OUT #H-OUT H-FID WRITE-FILE DROP  0 TO #H-OUT ;
: H-C ( char -- )   \ a character as it is
  #H-OUT 512 = IF H-FLUSH THEN  DUP H-OUT #H-OUT + C!  #H-OUT 1+ TO #H-OUT
  H-LAST1 TO H-LAST2  TO H-LAST1 ;
: H-BREAK ( -- )  FALSE TO H-SPACE  H-LAST1 10 <> IF 10 H-C THEN ;   \ a new line
: H-PARA ( -- )  H-BREAK  H-LAST2 10 <> IF 10 H-C THEN ;             \ and a blank one
: H-TEXT ( char -- )   \ a character that shows, after a space if one is waiting
  H-SPACE IF FALSE TO H-SPACE  H-LAST1 BL 1+ U< 0= IF BL H-C THEN THEN  H-C ;
: H-TEXTS ( c-addr u -- )  BOUNDS ?DO I C@ H-TEXT LOOP ;
: H-UTF8 ( c-addr u -- )   \ UTF-8 text, in the fonts' characters
  BEGIN DUP WHILE 2DUP UTF8-NEXT >R STAND-IN IF H-TEXTS ELSE H-TEXT THEN R> /STRING REPEAT 2DROP ;
: H-CP ( cp -- )   \ a character of the text
  H-PRE IF
    DUP 10 = IF DROP 10 H-C EXIT THEN   DUP 13 = IF DROP EXIT THEN
    DUP 9 = IF DROP 4 0 DO BL H-C LOOP EXIT THEN   DUP BL = IF H-C EXIT THEN
  THEN
  DUP BL 1+ U< IF DROP TRUE TO H-SPACE EXIT THEN
  STAND-IN IF H-TEXTS ELSE H-TEXT THEN ;

\ ---------------------------------------------------------------- tags
CREATE H-TNAME 16 ALLOT   CREATE H-SKIP 20 ALLOT   0 H-SKIP C!   0 VALUE H-END?   0 VALUE H-COMMENT
: H-IS ( c-addr u -- flag )  H-TNAME COUNT ISAME? ;
: H-AMONG ( c-addr u -- flag )  H-TNAME COUNT 2SWAP LISTED? ;
: H-SKIP-ELEMENT ( -- )   \ leave out what is inside this element
  S" </" H-SKIP PLACE  H-TNAME COUNT H-SKIP COUNT + SWAP MOVE  H-TNAME C@ H-SKIP C@ + H-SKIP C! ;
: H-LI ( -- )
  H-BREAK  H-DEPTH 1- 0 MAX 2* 0 ?DO BL H-C LOOP
  H-DEPTH IF H-NUM H-DEPTH 1- 15 MIN CELLS + DUP @ DUP 0< IF 2DROP 183 H-C BL H-C EXIT THEN
    DUP 1+ ROT !  N>$ H-TEXTS [CHAR] . H-C BL H-C EXIT THEN
  183 H-C BL H-C ;
: H-LIST ( numbered? -- )
  H-BREAK  IF 1 ELSE -1 THEN  H-NUM H-DEPTH 15 MIN CELLS + !  H-DEPTH 1+ 16 MIN TO H-DEPTH ;
: H-LIST-END ( -- )  H-DEPTH 1- 0 MAX TO H-DEPTH  H-DEPTH IF H-BREAK ELSE H-PARA THEN ;
: H-IMG ( attrs u -- )   \ a picture: its description, if it has one
  S" alt" ATTR IF XML-UNESCAPE TRIM DUP IF [CHAR] [ H-TEXT H-UTF8 [CHAR] ] H-TEXT EXIT THEN 2DROP THEN ;
: H-TAG ( c-addr u -- )   \ the text of a tag, without its < and >
  OVER C@ [CHAR] / = DUP TO H-END? IF 1 /STRING THEN
  2DUP TAG-NAME DUP 15 > IF 2DROP 2DROP EXIT THEN H-TNAME PLACE  H-TNAME C@ /STRING
  S" |head|script|style|svg|template|" H-AMONG IF 2DROP H-END? 0= IF H-SKIP-ELEMENT THEN EXIT THEN
  S" img" H-IS S" image" H-IS OR IF H-IMG EXIT THEN
  2DROP
  S" br" H-IS IF H-BREAK EXIT THEN
  S" li" H-IS IF H-END? 0= IF H-LI THEN EXIT THEN
  S" ul" H-IS IF H-END? IF H-LIST-END ELSE FALSE H-LIST THEN EXIT THEN
  S" ol" H-IS IF H-END? IF H-LIST-END ELSE TRUE H-LIST THEN EXIT THEN
  S" pre" H-IS IF H-END? IF H-PRE 1- 0 MAX ELSE H-PRE 1+ THEN TO H-PRE  H-PARA EXIT THEN
  S" hr" H-IS IF H-PARA 20 0 DO 128 H-C LOOP H-PARA EXIT THEN
  S" |h1|h2|h3|" H-AMONG IF H-PARA H-END? 0= HTML-HEADS AND IF 1 H-C THEN EXIT THEN
  S" |h4|h5|h6|" H-AMONG IF H-PARA EXIT THEN
  S" |td|th|" H-AMONG IF TRUE TO H-SPACE EXIT THEN
  S" |p|blockquote|table|dl|figure|" H-AMONG IF H-PARA EXIT THEN
  S" |div|section|article|header|footer|nav|main|aside|tr|dt|dd|address|" H-AMONG
  S" |details|summary|caption|figcaption|center|" H-AMONG OR IF H-BREAK THEN ;

\ ---------------------------------------------------------------- reading, a window at a time
4096 CONSTANT /H-WIN   CREATE H-WIN /H-WIN ALLOT
0 VALUE #H-WIN   0 VALUE HI   0 VALUE H-EOF   0 VALUE H-IN
: H-FILL ( -- )   \ until the window is full or the file ends
  BEGIN H-EOF 0= #H-WIN /H-WIN < AND WHILE
    H-WIN #H-WIN + /H-WIN #H-WIN - H-IN READ-FILE IF DROP TRUE TO H-EOF ELSE
      DUP 0= IF DROP TRUE TO H-EOF ELSE #H-WIN + TO #H-WIN THEN THEN
  REPEAT ;
: H-SHIFT ( -- )  H-WIN HI + H-WIN #H-WIN HI - MOVE  #H-WIN HI - TO #H-WIN  0 TO HI ;
: H-REST ( -- c-addr u )  H-WIN HI + #H-WIN HI - ;
: H-MORE? ( -- flag )  H-EOF 0= ;   \ more may come
: H-SKIPPING ( -- flag )   \ inside the head, a script or the like: to its end tag
  H-REST H-SKIP COUNT ISEARCH IF HI + TO HI  0 H-SKIP C!  TRUE EXIT THEN
  H-MORE? IF #H-WIN H-SKIP C@ - HI MAX TO HI FALSE EXIT THEN  #H-WIN TO HI TRUE ;
: H-COMMENTING ( -- flag )
  H-REST S" -->" SEARCH IF DROP H-WIN - 3 + TO HI  FALSE TO H-COMMENT  TRUE EXIT THEN 2DROP
  H-MORE? IF #H-WIN 2 - HI MAX TO HI FALSE EXIT THEN  #H-WIN TO HI TRUE ;
: H-LT ( -- flag )   \ at a <: a tag, a comment, or only a <; false to wait for more
  H-REST S" <!--" PREFIX? IF HI 4 + TO HI  TRUE TO H-COMMENT  TRUE EXIT THEN
  H-REST TAG? 0= IF H-REST NIP 2 < H-MORE? AND IF FALSE EXIT THEN
    [CHAR] < H-CP  HI 1+ TO HI  TRUE EXIT THEN
  H-REST [CHAR] > INDEX-OF DUP 0< IF DROP
    H-MORE? IF HI 0= #H-WIN /H-WIN = AND IF #H-WIN TO HI TRUE EXIT THEN FALSE EXIT THEN  \ too long: left out
    #H-WIN TO HI TRUE EXIT THEN
  H-WIN HI + 1+ OVER 1- 0 MAX H-TAG  HI + 1+ TO HI  TRUE ;
: H-AMP ( -- flag )   \ at an &: the character it names; false to wait for more
  H-REST 1 /STRING 12 MIN [CHAR] ; INDEX-OF
  DUP 0< IF DROP  H-REST NIP 13 < H-MORE? AND IF FALSE EXIT THEN
    [CHAR] & H-CP  HI 1+ TO HI  TRUE EXIT THEN
  H-WIN HI + 1+ OVER ENTITY IF H-CP  HI + 2 + TO HI ELSE DROP [CHAR] & H-CP  HI 1+ TO HI THEN TRUE ;
: H-PROCESS ( -- )   \ as much of the window as can be read whole
  BEGIN HI #H-WIN < WHILE
    H-SKIP C@ IF H-SKIPPING 0= IF EXIT THEN ELSE
    H-COMMENT IF H-COMMENTING 0= IF EXIT THEN ELSE
    H-WIN HI + C@ DUP [CHAR] < = IF DROP H-LT 0= IF EXIT THEN ELSE
    [CHAR] & = IF H-AMP 0= IF EXIT THEN ELSE
    H-WIN HI + C@  HI 1+ TO HI  U8-BYTE IF H-CP THEN THEN THEN THEN THEN
  REPEAT ;
: HTML>TEXT ( in-fileid out-fileid -- )
  TO H-FID TO H-IN  0 TO #H-WIN  0 TO HI  FALSE TO H-EOF
  0 TO #H-OUT  10 TO H-LAST1  10 TO H-LAST2  FALSE TO H-SPACE  0 TO H-PRE  0 TO H-DEPTH
  0 H-SKIP C!  FALSE TO H-COMMENT  0 TO U8-NEED
  BEGIN
    H-FILL  H-PROCESS
    HI 0= #H-WIN /H-WIN = AND IF #H-WIN TO HI THEN    \ no way through a full window: left out
    H-SHIFT
    H-EOF #H-WIN 0= AND 0=
  WHILE REPEAT
  H-PARA H-FLUSH ;
