\ morse.fs -- Morse code: each character's code, and the character a code
\ stands for. CalcForth apps library.   REQUIRE apps/lib/morse.fs
\
\   CHAR K CODE$ TYPE      \ -.-
\   CHAR K CODE@ CODE>CHAR EMIT    \ K
\
\ A code is kept as bits: a 1, then a bit for each element, 1 for a dah
\ (K, -.-, is binary 1101). The characters are 32 to 95 (letters in
\ capitals): letters, digits and the punctuation of the ITU's list.

REQUIRE apps/lib/util.fs
DECIMAL

CREATE MORSE 64 ALLOT   MORSE 64 ERASE
: CODES ( "c.- ..." -- )   \ to the end of the line: each word a character, then its code
  BEGIN PARSE-NAME DUP WHILE
    OVER C@ >UPPER BL - >R  1 /STRING  1 -ROT
    0 ?DO DUP I + C@ [CHAR] - = 1 AND ROT 2* + SWAP LOOP DROP
    R> MORSE + C!
  REPEAT 2DROP ;
CODES A.- B-... C-.-. D-.. E. F..-. G--. H.... I.. J.--- K-.- L.-.. M--
CODES N-. O--- P.--. Q--.- R.-. S... T- U..- V...- W.-- X-..- Y-.-- Z--..
CODES 0----- 1.---- 2..--- 3...-- 4....- 5..... 6-.... 7--... 8---.. 9----.
CODES ..-.-.- ,--..-- ?..--.. '.----. !-.-.-- /-..-. (-.--. )-.--.- &.-...
CODES :---... ;-.-.-. =-...- +.-.-. --....- _..--.- ".-..-. $...-..- @.--.-.

: CODE@ ( char -- bits )   \ 0 for a character with no code
  >UPPER BL - DUP 0 64 WITHIN IF MORSE + C@ ELSE DROP 0 THEN ;
: ELEMENTS ( bits -- n )  0 SWAP BEGIN DUP 1 > WHILE 2/ SWAP 1+ SWAP REPEAT DROP ;
: CODE$ ( char -- c-addr u )   \ the code as dots and dashes
  CODE@ <$ DUP ELEMENTS BEGIN DUP WHILE 1- 2DUP RSHIFT 1 AND IF [CHAR] - ELSE [CHAR] . THEN $C+ REPEAT
  2DROP $> ;
: CODE>CHAR ( bits -- char | 0 )   \ the character with this code
  DUP 2 < IF DROP 0 EXIT THEN
  64 0 DO DUP MORSE I + C@ = IF DROP I BL + UNLOOP EXIT THEN LOOP DROP 0 ;
