\ selftest.fs -- CalcForth's self-test.  INCLUDE selftest.fs
\
\ Exercises every word of the system that can be checked without help:
\ the Forth-2012 word sets, the PicoCalc's screen and its terminal modes,
\ graphics and pictures, sound, notes, MOD and MIDI songs and sound files,
\ keyboard controller, pins and PIO, PSRAM, settings, clock, files and
\ blocks, and on the Pico 2 W the network.  It takes a minute or two (longer with Wi-Fi), puts back
\ whatever it changes, and ends with a summary and the lines that failed.
\
\ Before loading it you can set:
\   TRUE CONSTANT ST-ASK     ask whether you saw / heard the screen and sound
\                            checks (without it the test asks once, and goes on
\                            unattended if no key is pressed within 10 seconds)
\   : ST-HOST S" example.com" ;   the web server for the network checks; also
\   ST-HTTP ST-HTTPS (its URLs), ST-PORT ST-TLSPORT (80, 443), ST-PAGE (text
\   its page contains) and ST-SRC (the URL of a Forth file to INCLUDE)
\   TRUE CONSTANT ST-GPIO    also drive GP4, GP5 and GP28, with a serial port
\                            and PWM on GP28 (only with nothing connected to
\                            them!)
\
\ SPDX-License-Identifier: MIT

MARKER -SELFTEST
DECIMAL

[UNDEFINED] ST-HOST    [IF] : ST-HOST  ( -- c-addr u ) S" example.com" ; [THEN]
[UNDEFINED] ST-HTTP    [IF] : ST-HTTP  ( -- c-addr u ) S" http://example.com/" ; [THEN]
[UNDEFINED] ST-HTTPS   [IF] : ST-HTTPS ( -- c-addr u ) S" https://example.com/" ; [THEN]
[UNDEFINED] ST-PORT    [IF] 80 CONSTANT ST-PORT [THEN]
[UNDEFINED] ST-TLSPORT [IF] 443 CONSTANT ST-TLSPORT [THEN]
[UNDEFINED] ST-PAGE    [IF] : ST-PAGE  ( -- c-addr u ) S" Example Domain" ; [THEN]
[UNDEFINED] ST-SRC     [IF] : ST-SRC   ( -- c-addr u )
   S" https://raw.githubusercontent.com/prstoetzer/CalcForth/main/examples/hello-net.fs" ; [THEN]
[UNDEFINED] ST-GPIO [IF] FALSE CONSTANT ST-GPIO [THEN]

\ ---------------------------------------------------------------- framework
VARIABLE #PASS  VARIABLE #FAIL  VARIABLE #SKIP
0 #PASS !  0 #FAIL !  0 #SKIP !
VARIABLE ST-D0  VARIABLE ST-F0  VARIABLE ST-ND  VARIABLE ST-NF
CREATE ST-DS 32 CELLS ALLOT
CREATE ST-FS 16 FLOATS ALLOT
2VARIABLE ST-LINE
CREATE ST-LOG 2048 ALLOT  VARIABLE ST-LOG#  0 ST-LOG# !

: ST-LOG+ ( c-addr u -- )             \ keep failures for the summary
   ST-LOG# @ OVER + 2040 > IF 2DROP EXIT THEN
   TUCK ST-LOG ST-LOG# @ + SWAP MOVE  ST-LOG# +! ;
: ST-LOG-LINE ( c-addr1 u1 c-addr2 u2 -- )  \ "text1: text2" on a line
   2SWAP ST-LOG+ S" : " ST-LOG+ 56 MIN ST-LOG+ S\" \n" ST-LOG+ ;
: ST-FAIL ( c-addr u -- )             \ a check failed: say which, and where
   1 #FAIL +!  ?CR ." FAIL " 2DUP TYPE ." : " SOURCE TYPE CR
   SOURCE ST-LOG-LINE ;
: ST-OK ( -- ) 1 #PASS +! ;
: ST-SKIP ( c-addr u -- ) 1 #SKIP +! ?CR ." skip: " TYPE CR ;
: ST-CHECK ( flag c-addr u -- ) ROT IF 2DROP ST-OK ELSE ST-FAIL THEN ;
: ST-GROUP ( c-addr u -- ) ?CR ." -- " TYPE CR ;

: ST-RESET ( -- )                     \ back to the depths at T{
   BEGIN DEPTH ST-D0 @ > WHILE DROP REPEAT
   BEGIN FDEPTH ST-F0 @ > WHILE FDROP REPEAT ;

\ T{ code -> results }T on one line; a THROW inside counts as a failure
: ST-THREW ( n -- )
   >R ST-RESET  POSTPONE [  1 #FAIL +!
   ?CR ." FAIL threw " R@ . ." : " ST-LINE 2@ TYPE CR
   R> DUP ABS 0 <# #S ROT SIGN S" threw " HOLDS #>  ST-LINE 2@ ST-LOG-LINE ;
: T{ ( "line" -- )
   DEPTH ST-D0 !  FDEPTH ST-F0 !
   SOURCE >IN @ /STRING  2DUP ST-LINE 2!  SOURCE NIP >IN !
   ['] EVALUATE CATCH ?DUP IF >R 2DROP R> ST-THREW THEN ;
: -> ( i*x -- ) ( F: j*r -- )
   DEPTH ST-D0 @ - DUP ST-ND !  0 MAX 32 MIN 0 ?DO ST-DS I CELLS + ! LOOP
   FDEPTH ST-F0 @ - DUP ST-NF ! 0 MAX 16 MIN 0 ?DO ST-FS I FLOATS + F! LOOP ;
: ST-F= ( F: r1 r2 -- ) ( -- flag )   \ equal, or within one part in 10^9
   FOVER FOVER F= IF FDROP FDROP TRUE EXIT THEN  -1E-9 F~ ;
: }T ( i*x -- ) ( F: j*r -- )
   DEPTH ST-D0 @ - ST-ND @ <>  FDEPTH ST-F0 @ - ST-NF @ <> OR
   IF ST-RESET S" wrong number of results" ST-FAIL EXIT THEN
   ST-NF @ 0 ?DO ST-FS I FLOATS + F@ ST-F= 0=
      IF ST-RESET S" wrong float result" ST-FAIL UNLOOP EXIT THEN LOOP
   ST-ND @ 0 ?DO ST-DS I CELLS + @ <>
      IF ST-RESET S" wrong result" ST-FAIL UNLOOP EXIT THEN LOOP
   ST-OK ;

: ST-RUB ( n -- ) DUP 0 ?DO 8 EMIT LOOP DUP SPACES 0 ?DO 8 EMIT LOOP ;
\ how many columns an xt prints; the printing is rubbed out again
: ST-WIDTH ( i*x xt -- j*x n )
   OUT @ >R EXECUTE OUT @ R> -  DUP 0 MAX ST-RUB ;
\ did an xt print something (and not throw)?
: ST-PRINTS ( i*x xt -- j*x flag )
   OUT @ >R  1000 OUT !  CATCH 0=  OUT @ 1000 <> AND
   OUT @ 1000 = IF R> OUT ! ELSE R> DROP THEN ;

\ yes/no questions for the things only a person can check
VARIABLE ST-ASKING
: ST-WAITKEY ( ms -- char | 0 )       \ a key within ms, or 0
   TICKS + BEGIN INKEY ?DUP IF NIP EXIT THEN DUP TICKS - 0< UNTIL DROP 0 ;
: ST-YES? ( c-addr u -- flag )        \ ask; unattended counts as yes
   ST-ASKING @ 0= IF 2DROP TRUE EXIT THEN
   ?CR TYPE ."  (y/n) " 30000 ST-WAITKEY DUP EMIT CR
   DUP [CHAR] n = SWAP [CHAR] N = OR 0= ;

[DEFINED] ST-ASK [IF] ST-ASK ST-ASKING ! [ELSE]
   ?CR ." CalcForth self-test.  Press Y within 10 seconds to be asked"
   CR ." about the sound and screen checks; otherwise it runs unattended." CR
   10000 ST-WAITKEY DUP CHAR y = SWAP CHAR Y = OR ST-ASKING !
[THEN]

[DEFINED] BAUD       CONSTANT ST-PICO?     \ running on a PicoCalc
[DEFINED] WIFI-ON    CONSTANT ST-NET?      \ a build with Wi-Fi
[DEFINED] SCREENSHOT CONSTANT ST-HOST?     \ the host build

\ ---------------------------------------------------------------- stack
S" stack" ST-GROUP
T{ 1 2 DUP -> 1 2 2 }T
T{ 1 2 DROP -> 1 }T
T{ 1 2 SWAP -> 2 1 }T
T{ 1 2 OVER -> 1 2 1 }T
T{ 1 2 3 ROT -> 2 3 1 }T
T{ 1 2 3 -ROT -> 3 1 2 }T
T{ 1 2 NIP -> 2 }T
T{ 1 2 TUCK -> 2 1 2 }T
T{ 1 2 3 2 PICK -> 1 2 3 1 }T
T{ 1 2 3 4 3 ROLL -> 2 3 4 1 }T
T{ 0 ?DUP 5 ?DUP -> 0 5 5 }T
T{ 1 2 2DUP -> 1 2 1 2 }T
T{ 1 2 3 2DROP -> 1 }T
T{ 1 2 3 4 2SWAP -> 3 4 1 2 }T
T{ 1 2 3 4 2OVER -> 1 2 3 4 1 2 }T
T{ 1 2 3 4 5 6 2ROT -> 3 4 5 6 1 2 }T
T{ 1 2 3 4 5 6 -2ROT -> 5 6 1 2 3 4 }T
T{ 1 2 3 4 2NIP -> 3 4 }T
T{ 1 2 3 4 2TUCK -> 3 4 1 2 3 4 }T
T{ 1 2 3 3DUP -> 1 2 3 1 2 3 }T
T{ 1 2 3 4 3DROP -> 1 }T
T{ 7 8 DEPTH -> 7 8 2 }T
T{ 1 2 SP@ 3 4 ROT SP! -> 1 2 }T
: ST-R ( -- 5 5 ) 5 >R R@ R> ;
: ST-2R ( -- 1 2 1 2 ) 1 2 2>R 2R@ 2R> ;
T{ ST-R ST-2R -> 5 5 1 2 1 2 }T
: ST-RDROP ( -- n ) 7 >R 8 >R RDROP R> ;
T{ ST-RDROP -> 7 }T
: ST-NR ( -- ) 1 2 3 3 N>R NR> ;
T{ ST-NR -> 1 2 3 3 }T
: ST-RP ( -- flag ) RP@ 9 >R RP@ <> R> DROP ;
: ST-RP2 ( -- n ) 1 >R RP@ 2 >R 3 >R RP! R> ;
T{ ST-RP ST-RP2 -> TRUE 1 }T
T{ 1 2 3 UNDER+ -> 4 2 }T

\ ---------------------------------------------------------------- arithmetic
S" arithmetic" ST-GROUP
T{ 3 4 + 3 4 - 3 4 * -> 7 -1 12 }T
T{ 7 2 / 7 2 MOD -7 2 / -7 2 MOD -> 3 1 -3 -1 }T
T{ 7 2 /MOD -> 1 3 }T
T{ 10 3 7 */ 10 3 7 */MOD -> 4 2 4 }T
T{ 5 NEGATE -5 ABS 3 9 MIN 3 9 MAX -> -5 5 3 9 }T
T{ 5 1+ 5 1- 5 2* -5 2/ -> 6 4 10 -3 }T
T{ 1 4 LSHIFT 256 4 RSHIFT -16 2 ARSHIFT -> 16 16 -4 }T
T{ 12 10 AND 12 10 OR 12 10 XOR 0 INVERT -> 8 14 6 -1 }T
T{ 0 0= 5 0= -1 0< 5 0> 5 0<> -> TRUE FALSE TRUE TRUE TRUE }T
T{ 2 2 = 2 3 <> 2 3 < 3 2 > -> TRUE TRUE TRUE TRUE }T
T{ 2 2 <= 2 3 >= -1 1 U< -1 1 U> -> TRUE FALSE FALSE TRUE }T
T{ 5 1 10 WITHIN 10 1 10 WITHIN -> TRUE FALSE }T
T{ TRUE FALSE 0 1 -1 BL -> -1 0 0 1 -1 32 }T
T{ 12 0 10 CLAMP -3 0 10 CLAMP 7 SQUARE -> 10 0 49 }T
T{ 1 CELLS CELL 1 CELL+ 9 CELL- -> CELL CELL CELL 1+ 9 CELL - }T
T{ 5 CHARS 5 CHAR+ 1 ALIGNED 0 ALIGNED -> 5 6 CELL 0 }T
T{ 6 7 M* 6 7 UM* -> 42 0 42 0 }T
T{ 42 0 5 UM/MOD -7 S>D 2 SM/REM -7 S>D 2 FM/MOD -> 2 8 -1 -3 1 -4 }T
T{ -5 S>D D>S 1 2 3 4 D+ 5 0 2 0 D- -> -5 4 6 3 0 }T
T{ 5 0 DNEGATE DABS 3 0 D2* 6 0 D2/ -> 5 0 6 0 3 0 }T
T{ 1 0 1 0 D= 1 0 2 0 D< -1 -1 0 0 DU< 0 0 D0= -1 -1 D0< -> TRUE TRUE FALSE TRUE TRUE }T
T{ 1 0 2 0 DMAX 1 0 2 0 DMIN -> 2 0 1 0 }T
T{ 1 0 5 M+ 10 0 3 2 M*/ -> 6 0 15 0 }T
2VARIABLE ST-2V
T{ 3 0 ST-2V 2! 4 0 ST-2V D+! ST-2V 2@ -> 7 0 }T
7 8 2CONSTANT ST-2C
T{ ST-2C -> 7 8 }T
: ST-2L [ 3 4 ] 2LITERAL ;
T{ ST-2L -> 3 4 }T
1 2 2VALUE ST-2VAL
T{ ST-2VAL 5 6 TO ST-2VAL ST-2VAL -> 1 2 5 6 }T

\ ---------------------------------------------------------------- control
S" control flow and definitions" ST-GROUP
: ST-IF ( n -- x ) IF 1 ELSE 2 THEN ;
T{ 5 ST-IF 0 ST-IF -> 1 2 }T
: ST-BU ( n -- n' ) BEGIN 1+ DUP 5 > UNTIL ;
T{ 0 ST-BU -> 6 }T
: ST-WR ( n -- n' ) BEGIN DUP 10 < WHILE 3 + REPEAT ;
T{ 1 ST-WR -> 10 }T
: ST-AG ( -- n ) 0 BEGIN 1+ DUP 4 = IF EXIT THEN AGAIN ;
T{ ST-AG -> 4 }T
: ST-DO ( -- n ) 0 10 0 DO I + LOOP ;
T{ ST-DO -> 45 }T
: ST-+LOOP ( -- n ) 0 10 0 DO I + 3 +LOOP ;
T{ ST-+LOOP -> 18 }T
: ST-?DO ( n -- c ) 0 SWAP 0 ?DO 1+ LOOP ;
T{ 0 ST-?DO 3 ST-?DO -> 0 3 }T
: ST-IJK ( -- n ) 0 2 0 DO 2 0 DO 2 0 DO I J K + + + LOOP LOOP LOOP ;
T{ ST-IJK -> 12 }T
: ST-LEAVE ( -- n ) 0 100 0 DO I 5 = IF LEAVE THEN 1+ LOOP ;
T{ ST-LEAVE -> 5 }T
: ST-UNLOOP ( -- n ) 10 0 DO I 3 = IF I UNLOOP EXIT THEN LOOP 0 ;
T{ ST-UNLOOP -> 3 }T
: ST-FACT ( n -- n! ) DUP 2 < IF DROP 1 EXIT THEN DUP 1- RECURSE * ;
T{ 5 ST-FACT -> 120 }T
: ST-CASE ( n -- x ) CASE 1 OF 10 ENDOF 2 OF 20 ENDOF 99 SWAP ENDCASE ;
T{ 1 ST-CASE 2 ST-CASE 3 ST-CASE -> 10 20 99 }T
: ST-AHEAD ( -- a b ) 1 AHEAD 2 THEN 3 ;
T{ ST-AHEAD -> 1 3 }T
: ST-CSP ( n -- n' ) BEGIN [ 0 CS-PICK ] 1+ DUP 3 > UNTIL DUP 9 > UNTIL ;
T{ 0 ST-CSP -> 10 }T
: ST-WHILE POSTPONE IF 1 CS-ROLL ; IMMEDIATE
: ST-CSR ( n -- n' ) BEGIN DUP 5 < ST-WHILE 1+ REPEAT ;
T{ 2 ST-CSR -> 5 }T
T{ :NONAME 6 7 * ; EXECUTE -> 42 }T
: ST-CON ( n "name" -- ) CREATE , DOES> @ 2* ;
5 ST-CON ST-TEN
T{ ST-TEN ' ST-TEN >BODY @ -> 10 5 }T
VARIABLE ST-V  42 CONSTANT ST-C  3 VALUE ST-VAL
T{ 9 ST-V ! ST-V @ ST-C ST-VAL 4 TO ST-VAL ST-VAL 2 +TO ST-VAL ST-VAL -> 9 42 3 4 6 }T
DEFER ST-DEF
T{ ' 1+ IS ST-DEF 5 ST-DEF ' 2* ' ST-DEF DEFER! 5 ST-DEF -> 6 10 }T
T{ ' ST-DEF DEFER@ ACTION-OF ST-DEF = -> TRUE }T
: ST-IMM 7 ; IMMEDIATE
: ST-USE-IMM [ ST-IMM ] LITERAL ;
T{ ST-USE-IMM -> 7 }T
: ST-PP POSTPONE DUP ; IMMEDIATE
: ST-PP2 ( n -- n n ) ST-PP ;
T{ 4 ST-PP2 -> 4 4 }T
: ST-CC [COMPILE] ST-IMM ;
T{ ST-CC -> 7 }T
: ST-COMMA [ ' 2* COMPILE, ] ;
T{ 3 ST-COMMA -> 6 }T
: ST-SLIT [ S" abc" ] SLITERAL ;
T{ ST-SLIT NIP -> 3 }T
: ST-FLIT [ 2.5E0 ] FLITERAL ;
T{ ST-FLIT -> 2.5E0 }T
T{ STATE @ -> FALSE }T
: ST-STATE STATE @ ; IMMEDIATE
: ST-ST ST-STATE LITERAL ;
T{ ST-ST 0<> -> TRUE }T
: ST-TICK ( -- xt c ) ['] 1+ [CHAR] A ;
T{ ST-TICK ' 1+ ROT = CHAR B -> 65 TRUE 66 }T
CREATE ST-XTS ' 1+ ,
T{ 1 ST-XTS PERFORM 9 ' NOOP EXECUTE -> 2 9 }T
T{ ' 1+ 0 SWAP 4 TIMES -> 4 }T
T{ 7 ' DROP CATCH :NONAME 1 THROW ; CATCH -> 0 1 }T
T{ 3 0 THROW -> 3 }T
T{ :NONAME -1 THROW ; CATCH -> -1 }T
T{ :NONAME ABORT ; CATCH -> -1 }T
T{ :NONAME 1 ABORT" stop" ; CATCH -> -2 }T
T{ :NONAME 0 ABORT" stop" 5 ; CATCH -> 5 0 }T
16 BUFFER: ST-BUF
T{ ST-BUF 16 ERASE ST-BUF 15 + C@ -> 0 }T
: ST-LOC1 {: a b | c -- d :} a b + TO c c 2* ;
T{ 3 4 ST-LOC1 -> 14 }T
: ST-LOC2 ( a b -- b-a ) LOCALS| x y | x y - ;
T{ 3 10 ST-LOC2 -> 7 }T
: ST-LOCZ S" z" (LOCAL) 0 0 (LOCAL) ; IMMEDIATE
: ST-LOC3 ST-LOCZ z 1+ ;
T{ 6 ST-LOC3 -> 7 }T
T{ S" 2 3 *" EVALUATE -> 6 }T
T{ 1 [IF] 1 [ELSE] 2 [THEN] 0 [IF] 3 [ELSE] 4 [THEN] -> 1 4 }T
T{ [DEFINED] DUP [UNDEFINED] DUP [DEFINED] NO-SUCH-WORD -> TRUE FALSE FALSE }T
SYNONYM ST-SYN DUP
T{ 2 ST-SYN -> 2 2 }T
: ST-CO 5 ; COMPILE-ONLY
T{ S" ST-CO" ' EVALUATE CATCH NIP NIP -> -14 }T
: ST-CO2 ST-CO 1+ ;
T{ ST-CO2 -> 6 }T
MARKER ST-MARK  : ST-GONE ;
T{ ST-MARK [DEFINED] ST-GONE -> FALSE }T
: ST-FORGET ;
T{ FORGET ST-FORGET [DEFINED] ST-FORGET -> FALSE }T
T{ S" undefined-word-xyz" ' EVALUATE CATCH NIP NIP -> -13 }T

\ return-stack misuse is caught, not a crash (CalcForth 1.1.1)
: ST-RBAD ( -- ) 1 >R ;
T{ ' ST-RBAD CATCH -> -25 }T

\ ---------------------------------------------------------------- parsing
S" parsing and the input source" ST-GROUP
T{ BL WORD ABC COUNT NIP -> 3 }T
T{ CHAR ) PARSE hello) NIP -> 5 }T
T{ PARSE-NAME   word NIP -> 4 }T
T{ C" DUP" FIND NIP S" DUP" FORTH-WORDLIST SEARCH-WORDLIST NIP -> -1 -1 }T
SOURCE-ID -1 <> S" SOURCE-ID outside EVALUATE" ST-CHECK
T{ S" SOURCE-ID" EVALUATE -> -1 }T
T{ S" REFILL" EVALUATE -> FALSE }T
T{ S" >IN @" EVALUATE -> 5 }T
T{ S" 1 2 + SOURCE NIP" EVALUATE -> 3 16 }T
VARIABLE ST-SI  0 ST-SI !
: ST-SI1 ST-SI @ >IN +! 15 ST-SI ! ;
: ST-SI$ S" SAVE-INPUT ST-SI1 RESTORE-INPUT 12345" ;
T{ ST-SI$ EVALUATE ST-SI @ -> 0 2345 15 }T
T{ TIB 0<> SPAN 0<> -> TRUE TRUE }T
T{ S" 12" 0 0 2SWAP >NUMBER NIP NIP -> 12 0 }T
T{ S" 1234" S>NUMBER? S" 12x" S>NUMBER? NIP NIP -> 1234 0 TRUE FALSE }T
T{ S" $FF" S>NUMBER? S" -7" S>NUMBER? -> 255 0 TRUE -7 -1 TRUE }T
T{ S" /COUNTED-STRING" ENVIRONMENT? -> 255 TRUE }T
T{ S" NO-SUCH-QUERY" ENVIRONMENT? -> FALSE }T

\ ---------------------------------------------------------------- memory
S" memory" ST-GROUP
VARIABLE ST-M
T{ 5 ST-M ! 3 ST-M +! ST-M @ -> 8 }T
T{ 65 PAD C! PAD C@ -> 65 }T
T{ HERE 7 , HERE SWAP - HERE 7 C, HERE SWAP - ALIGN -> CELL 1 }T
T{ HERE 10 ALLOT HERE SWAP - ALIGN ALIGN HERE ALIGNED HERE = -> 10 TRUE }T
T{ UNUSED 0> -> TRUE }T
T{ PAD 4 ERASE PAD 3 + C@ PAD 4 65 FILL PAD 3 + C@ PAD 4 BLANK PAD C@ -> 0 65 32 }T
T{ S" abcd" PAD SWAP CMOVE PAD PAD 1+ 3 CMOVE PAD 4 S" aaaa" COMPARE -> 0 }T
T{ S" abcd" PAD SWAP CMOVE PAD PAD 1+ 3 CMOVE> PAD 4 S" aabc" COMPARE -> 0 }T
T{ S" abcd" PAD SWAP MOVE PAD PAD 1+ 3 MOVE PAD 4 S" aabc" COMPARE -> 0 }T
T{ $1234 PAD W! PAD W@ $89ABCDEF PAD L! PAD L@ -> $1234 $89ABCDEF }T
T{ ST-M ON ST-M @ ST-M OFF ST-M @ -> -1 0 }T
T{ PAD 10 BOUNDS - -> 10 }T
T{ 1 2 ST-2V 2! ST-2V 2@ ST-2V @ -> 1 2 2 }T
VARIABLE ST-A
T{ 100 ALLOCATE SWAP ST-A ! -> 0 }T
T{ ST-A @ 100 65 FILL ST-A @ 200 RESIZE SWAP ST-A ! ST-A @ 99 + C@ -> 0 65 }T
T{ ST-A @ FREE HEAP-UNUSED 0> -> 0 TRUE }T
T{ -1 1 RSHIFT ALLOCATE NIP 0<> -> TRUE }T
T{ ST-M ' ? ST-WIDTH PAD 16 ' DUMP ST-PRINTS ' .FREE ST-PRINTS -> 2 TRUE TRUE }T

\ ---------------------------------------------------------------- strings
S" strings" ST-GROUP
T{ S" abc" NIP S\" a\tb\n" NIP C" xyz" COUNT NIP -> 3 4 3 }T
T{ S" abc" S" abc" COMPARE S" abc" S" abd" COMPARE S" abd" S" abc" COMPARE S" ab" S" abc" COMPARE -> 0 -1 1 -1 }T
T{ S" hello world" S" wor" SEARCH NIP NIP S" hello" S" xyz" SEARCH NIP NIP -> TRUE FALSE }T
T{ S" hello" 2 /STRING S" llo" COMPARE -> 0 }T
T{ S" ab  " -TRAILING NIP S"   ab" -LEADING NIP -> 2 2 }T
T{ S" ab" PAD PLACE S" cd" PAD +PLACE PAD COUNT S" abcd" COMPARE -> 0 }T
T{ S" Hello" PAD SWAP MOVE PAD 5 2DUP UPPER S" HELLO" COMPARE PAD 5 2DUP LOWER S" hello" COMPARE -> 0 0 }T
T{ S" abc" S" abc" S= S" abc" S" ABC" S= S" abc" S" ABC" S=I -> TRUE FALSE TRUE }T
T{ S" 50%" PAD UNESCAPE NIP -> 4 }T
T{ S" Y" S" X" REPLACES S" a %X% b" PAD 80 SUBSTITUTE -ROT S" a Y b" COMPARE -> 1 0 }T
: ST-PIC ( n -- c-addr u ) DUP ABS 0 <# #S ROT SIGN #> ;
T{ -123 ST-PIC S" -123" COMPARE 255 0 <# # # #> S" 55" COMPARE -> 0 0 }T
T{ 0 0 <# CHAR x HOLD S" ab" HOLDS #> S" abx" COMPARE -> 0 }T
T{ BASE @ HEX BASE @ BINARY BASE @ OCTAL BASE @ DECIMAL BASE @ -> 10 16 2 8 10 }T

\ ---------------------------------------------------------------- output
S" output" ST-GROUP
: ST-DQ ." hi" ;
T{ 123 ' . ST-WIDTH 5 ' U. ST-WIDTH 5 4 ' .R ST-WIDTH 5 4 ' U.R ST-WIDTH -> 4 2 4 4 }T
T{ 12. ' D. ST-WIDTH 12. 6 ' D.R ST-WIDTH 123. ' UD. ST-WIDTH -> 3 6 4 }T
T{ 255 ' H. ST-WIDTH 255 ' DEC. ST-WIDTH 5 ' BIN. ST-WIDTH -> 3 4 4 }T
T{ 65 ' EMIT ST-WIDTH 3 ' SPACES ST-WIDTH ' SPACE ST-WIDTH S" abc" ' TYPE ST-WIDTH ' ST-DQ ST-WIDTH -> 1 3 1 3 2 }T
T{ S" ab" ' CENTER ST-WIDTH 1 > -> TRUE }T
T{ OUT @ .( abc) OUT @ SWAP - DUP ST-RUB -> 3 }T
T{ ' CR ST-PRINTS OUT @ ?CR OUT @ 65 EMIT OUT @ ?CR OUT @ -> TRUE 0 0 1 0 }T
T{ 1 2 ' .S ST-WIDTH 0> -> 1 2 TRUE }T

\ ---------------------------------------------------------------- floating point
S" floating point" ST-GROUP
T{ 1.5E0 2.25E0 F+ 5E0 3E0 F- 5E0 3E0 F* 6E0 4E0 F/ -> 3.75E0 2E0 15E0 1.5E0 }T
T{ 2E0 10E0 F** 2E0 FSQRT FSQUARE -2.5E0 FABS -2.5E0 FNEGATE -> 1024E0 2E0 2.5E0 2.5E0 }T
T{ 2.5E0 FLOOR -2.5E0 FLOOR 2.5E0 FROUND 3.5E0 FROUND -2.7E0 FTRUNC -> 2E0 -3E0 2E0 4E0 -2E0 }T
T{ 1E0 2E0 FMAX 1E0 2E0 FMIN 1E0 2E0 FSWAP -> 2E0 1E0 2E0 1E0 }T
T{ 1E0 FDUP 1E0 2E0 FOVER -> 1E0 1E0 1E0 2E0 1E0 }T
T{ 1E0 2E0 3E0 FROT 1E0 2E0 FDROP -> 2E0 3E0 1E0 1E0 }T
T{ 1E0 2E0 FNIP 1E0 2E0 FTUCK -> 2E0 2E0 1E0 2E0 }T
T{ 1E0 2E0 3E0 2 FPICK 3E0 F2* 3E0 F2/ -> 1E0 2E0 3E0 1E0 6E0 1.5E0 }T
T{ 0E0 F0= -1E0 F0< 1E0 F0> 1E0 1E0 F= 1E0 2E0 F<> 1E0 2E0 F< 2E0 1E0 F> -> TRUE TRUE TRUE TRUE TRUE TRUE TRUE }T
T{ 3 S>F 3.7E0 F>S 5. D>F 2.5E0 F>D 3.5E0 FROUND>S 2.4E0 FROUND>S -> 3 2 0 4 2 3E0 5E0 }T
T{ 0E0 FSIN 0E0 FCOS PI 4E0 F/ FTAN 0E0 FSINCOS -> 0E0 1E0 1E0 0E0 1E0 }T
T{ 1E0 FASIN 1E0 FACOS 1E0 FATAN 1E0 1E0 FATAN2 -> PI F2/ 0E0 PI 4E0 F/ PI 4E0 F/ }T
T{ 1E0 FEXP FLN 100E0 FLOG 2E0 FALOG 0E0 FEXPM1 0E0 FLNP1 -> 1E0 2E0 100E0 0E0 0E0 }T
T{ 0E0 FSINH 0E0 FCOSH 0E0 FTANH 0E0 FASINH 1E0 FACOSH 0E0 FATANH -> 0E0 1E0 0E0 0E0 0E0 0E0 }T
T{ 27E0 FCBRT 3E0 4E0 FHYPOT 7E0 3E0 FMOD 2.75E0 FFRAC 4E0 1/F -> 3E0 5E0 1E0 0.75E0 0.25E0 }T
T{ 1E0 1E0 0E0 F~ 1E0 1.1E0 0.2E0 F~ 1E0 2E0 0.5E0 F~ -> TRUE TRUE FALSE }T
T{ 180E0 DEG>RAD PI F/ PI RAD>DEG -> 1E0 180E0 }T
FVARIABLE ST-FV  2.5E0 FCONSTANT ST-FC  1.5E0 FVALUE ST-FVAL
T{ 3E0 ST-FV F! ST-FV F@ ST-FC ST-FVAL 4E0 TO ST-FVAL ST-FVAL -> 3E0 2.5E0 1.5E0 4E0 }T
T{ 1E0 ST-FV F+! ST-FV F@ -> 4E0 }T
T{ 2E0 PAD DF! PAD DF@ 0.5E0 PAD SF! PAD SF@ -> 2E0 0.5E0 }T
T{ 1 FLOATS 0 FLOAT+ 1 DFLOATS 0 DFLOAT+ 1 SFLOATS 0 SFLOAT+ -> 8 8 8 8 4 4 }T
T{ FALIGN DFALIGN SFALIGN HERE FALIGNED HERE = 1 SFALIGNED 4 = -> TRUE TRUE }T
FALIGN CREATE ST-FTAB 1E0 F, 2E0 F,
T{ ST-FTAB FLOAT+ F@ 1 DFALIGNED 1 = -> FALSE 2E0 }T
T{ S" 1.5E2" >FLOAT S" xyz" >FLOAT -> TRUE FALSE 150E0 }T
T{ 1.234E0 PAD 4 REPRESENT PAD 4 S" 1234" COMPARE -> 1 FALSE TRUE 0 }T
T{ PRECISION 8 SET-PRECISION PRECISION SWAP SET-PRECISION -> 8 }T
T{ 1.5E0 ' F. ST-WIDTH 1.5E0 ' FE. ST-WIDTH 0> 1.5E0 ' FS. ST-WIDTH 0> 2.5E0 8 2 ' F.R ST-WIDTH -> 4 TRUE TRUE 8 }T
T{ 1E0 ' F.S ST-PRINTS FDROP -> TRUE }T

\ ---------------------------------------------------------------- structures
S" structures" ST-GROUP
BEGIN-STRUCTURE ST-POINT
   FIELD: P.X  FIELD: P.Y  CFIELD: P.C  WFIELD: P.W
   FFIELD: P.F  SFFIELD: P.SF  DFFIELD: P.DF  3 +FIELD P.Z
END-STRUCTURE
T{ 0 P.X 0 P.Y 0 P.C -> 0 CELL 2 CELLS }T
T{ 0 P.W 0 P.C > 0 P.F 0 P.W > 0 P.SF 0 P.F > 0 P.DF 0 P.SF > ST-POINT 0 P.Z 3 + >= -> TRUE TRUE TRUE TRUE TRUE }T

\ ---------------------------------------------------------------- word lists
S" word lists and the search order" ST-GROUP
CREATE ST-ORD 20 CELLS ALLOT
: ST-SAVE-ORDER ( -- ) GET-ORDER DUP ST-ORD ! 0 ?DO ST-ORD I 1+ CELLS + ! LOOP ;
: ST-RESTORE-ORDER ( -- ) ST-ORD @ 0 ?DO ST-ORD ST-ORD @ I - CELLS + @ LOOP ST-ORD @ SET-ORDER ;
ST-SAVE-ORDER
WORDLIST CONSTANT ST-WL  GET-CURRENT CONSTANT ST-CUR
ST-WL SET-CURRENT : ST-HIDDEN 77 ; ST-CUR SET-CURRENT
T{ S" ST-HIDDEN" ST-WL SEARCH-WORDLIST NIP S" ST-HIDDEN" ST-CUR SEARCH-WORDLIST -> -1 0 }T
T{ GET-ORDER ST-WL SWAP 1+ SET-ORDER ST-HIDDEN PREVIOUS -> 77 }T
: ST-#ORDER ( -- n ) GET-ORDER DUP 0 ?DO NIP LOOP ;
T{ ST-#ORDER ALSO FORTH ST-#ORDER PREVIOUS SWAP - GET-CURRENT ST-CUR = -> 1 TRUE }T
VOCABULARY ST-VOC
ALSO ST-VOC DEFINITIONS : ST-INVOC 55 ; PREVIOUS DEFINITIONS
T{ ALSO ST-VOC ST-INVOC PREVIOUS [DEFINED] ST-INVOC -> 55 FALSE }T
T{ S" ST-INVOC" ' EVALUATE CATCH NIP NIP -> -13 }T
T{ ONLY FORTH ST-#ORDER ST-RESTORE-ORDER ST-#ORDER ST-ORD @ = -> 1 TRUE }T
T{ ALSO INTERNALS PREVIOUS ' ORDER ST-PRINTS -> TRUE }T
VARIABLE ST-CNT
: ST-COUNTW ( nt -- flag ) DROP 1 ST-CNT +! TRUE ;
: ST-NAMEOF ( nt -- flag ) NAME>STRING S" ST-HIDDEN" COMPARE 0= ST-CNT ! FALSE ;
T{ 0 ST-CNT ! ' ST-COUNTW ST-WL TRAVERSE-WORDLIST ST-CNT @ -> 1 }T
T{ ' ST-NAMEOF ST-WL TRAVERSE-WORDLIST ST-CNT @ -> TRUE }T
T{ ' DUP >NAME NAME>INTERPRET ' DUP = ' DUP >NAME NAME>COMPILE NIP ' COMPILE, = -> TRUE TRUE }T
T{ ' DUP >NAME NAME>STRING S" DUP" COMPARE ' DUP >NAME ' ID. ST-WIDTH -> 0 4 }T
T{ S" ALSO ST-VOC WORDS PREVIOUS" ' EVALUATE ST-PRINTS -> TRUE }T

\ ---------------------------------------------------------------- tools
S" tools" ST-GROUP
T{ S" SEE ST-FACT" ' EVALUATE ST-PRINTS S" APROPOS ST-FAC" ' EVALUATE ST-PRINTS -> TRUE TRUE }T
T{ ' .VERSION ST-PRINTS ' .ABOUT ST-PRINTS ' HELP ST-PRINTS -> TRUE TRUE TRUE }T
: ST-TI ['] NOOP TIME-IT ;
T{ ' ST-TI ST-PRINTS -> TRUE }T

\ ---------------------------------------------------------------- console
S" console" ST-GROUP
T{ FORM COLS = SWAP ROWS = -> TRUE TRUE }T
FONT@ CONSTANT ST-FONT
T{ 0 FONT CHAR-SIZE COLS 2 FONT CHAR-SIZE COLS ST-FONT FONT FONT@ -> 5 8 64 8 16 40 ST-FONT }T
T{ 7 3 AT-XY AT-XY? CLS AT-XY? -> 7 3 0 0 }T
T{ 3 PALETTE@ 12345 3 PALETTE! 3 PALETTE@ SWAP 3 PALETTE! -> 12345 }T
T{ 15 INK 0 PAPER CURSOR-OFF CURSOR-ON STATUS-UPDATE REDRAW EMIT? -> TRUE }T
T{ STATUS-OFF 2 FONT ROWS STATUS-ON ROWS ST-FONT FONT > -> TRUE }T
: ST-DRAIN ( -- ) BEGIN KEY? WHILE KEY DROP REPEAT ;
T{ ST-DRAIN KEY? EKEY? INKEY -> FALSE FALSE 0 }T
T{ 65 EKEY>CHAR K-F1 EKEY>CHAR NIP K-F1 EKEY>FKEY 65 EKEY>FKEY NIP -> 65 TRUE FALSE K-F1 TRUE FALSE }T
T{ K-F1 K-F10 K-F11 K-F12 K-ENTER K-ESC K-BS K-TAB -> $81 $90 $8A $8B 13 27 8 9 }T
T{ K-LEFT K-UP K-DOWN K-RIGHT K-HOME K-END K-PRIOR K-NEXT K-INSERT K-DELETE -> $B4 $B5 $B6 $B7 $D2 $D5 $D6 $D7 $D1 $D4 }T
T{ K-F2 K-F3 K-F4 K-F5 K-F6 K-F7 K-F8 K-F9 -> $82 $83 $84 $85 $86 $87 $88 $89 }T
T{ K-SHIFT-MASK K-CTRL-MASK K-ALT-MASK K-F12 KEY-DOWN? -> $100 $200 $400 FALSE }T
T{ SCREEN-WIDTH SCREEN-HEIGHT -> 320 320 }T
T{ FALSE DISPLAY TRUE DISPLAY -> }T
T{ STATUS-OFF STATUS? STATUS-ON STATUS? CURSOR-TICK -> FALSE TRUE }T
T{ 1 TERMINAL-MODE TERMINAL-MODE@ 2 TERMINAL-MODE TERMINAL-MODE@ 0 TERMINAL-MODE TERMINAL-MODE@ -> 1 2 0 }T
T{ 4 ' TERMINAL-MODE CATCH NIP TERMINAL-MODE@ -> -11 0 }T
: ST-KEYSEQ ( mode key -- c-addr u ) SWAP TERMINAL-MODE TERMINAL-KEY 0 TERMINAL-MODE ;
T{ 1 K-UP ST-KEYSEQ S\" \e[A" COMPARE 2 K-UP ST-KEYSEQ S\" \eA" COMPARE 1 65 ST-KEYSEQ S" A" COMPARE -> 0 0 0 }T
: ST-REPLY ( -- c-addr u ) 1 TERMINAL-MODE S\" \e[5n" TYPE TERMINAL-REPLY 0 TERMINAL-MODE ;
T{ ST-REPLY S\" \e[0n" COMPARE TERMINAL-REPLY NIP -> 0 0 }T
T{ TRUE RAW-KEYS FALSE RAW-KEYS -> }T

\ ---------------------------------------------------------------- graphics
S" graphics" ST-GROUP
T{ 255 0 0 RGB 0 255 0 RGB 0 0 255 RGB 255 255 255 RGB 0 0 0 RGB -> $F800 $07E0 $001F $FFFF 0 }T
T{ RED GREEN BLUE WHITE BLACK YELLOW CYAN MAGENTA -> $F800 $07E0 $001F $FFFF 0 $FFE0 $07FF $F81F }T
: ST-ALL0<> ( x1 .. xn n -- flag ) TRUE SWAP 0 ?DO SWAP 0<> AND LOOP ;
T{ GRAY DARK-GRAY LIGHT-GRAY ORANGE BROWN PINK PURPLE NAVY TEAL OLIVE MAROON DARK-GREEN 12 ST-ALL0<> -> TRUE }T
COLOR@ CONSTANT ST-COLOR
\ start each check from a black screen: text typed or pasted in shows there too
: ST-CLEAR ( -- ) BLACK FILL-SCREEN ;
: ST-COUNT {: x y w h c -- n :}      \ pixels of colour c in a box
   0  h 0 ?DO  w 0 ?DO  x I + y J + PIXEL@ c = IF 1+ THEN  LOOP LOOP ;
T{ BLACK FILL-SCREEN 10 10 PIXEL@ 300 300 PIXEL@ -> 0 0 }T
T{ RED COLOR 20 20 PLOT 20 20 PIXEL@ COLOR@ 30 30 GREEN PIXEL 30 30 PIXEL@ -> RED RED GREEN }T
T{ ST-CLEAR BLUE COLOR 0 50 100 50 LINE 50 50 PIXEL@ 50 51 PIXEL@ -> BLUE BLACK }T
T{ ST-CLEAR WHITE COLOR 100 100 20 10 RECT 100 105 PIXEL@ 110 105 PIXEL@ -> WHITE BLACK }T
T{ ST-CLEAR RED COLOR 130 100 20 10 FILL-RECT 140 105 PIXEL@ 150 105 PIXEL@ -> RED BLACK }T
T{ ST-CLEAR GREEN COLOR 200 200 20 CIRCLE 220 200 PIXEL@ 200 200 PIXEL@ 250 200 10 FILL-CIRCLE 250 200 PIXEL@ -> GREEN BLACK GREEN }T
T{ ST-CLEAR BLUE COLOR 60 250 30 10 ELLIPSE 90 250 PIXEL@ 60 250 PIXEL@ 60 280 20 8 FILL-ELLIPSE 60 280 PIXEL@ -> BLUE BLACK BLUE }T
T{ ST-CLEAR WHITE COLOR 150 150 190 150 170 180 TRIANGLE 170 150 PIXEL@ 170 160 PIXEL@ -> WHITE BLACK }T
T{ 150 200 190 200 170 230 FILL-TRIANGLE 170 210 PIXEL@ -> WHITE }T
CREATE ST-IMG 8 ALLOT
$F800 ST-IMG W!  $07E0 ST-IMG 2 + W!  $001F ST-IMG 4 + W!  $FFFF ST-IMG 6 + W!
T{ ST-IMG 10 290 2 2 BLIT 10 290 PIXEL@ 11 290 PIXEL@ 10 291 PIXEL@ 11 291 PIXEL@ -> RED GREEN BLUE WHITE }T
T{ WHITE COLOR 200 290 S" Hi" GTEXT 200 290 16 16 WHITE ST-COUNT 0> -> TRUE }T
T{ 260 290 S" Hi" BLUE GTEXT-BG 260 290 12 16 BLUE ST-COUNT 0> -> TRUE }T
T{ ST-CLEAR RED COLOR 10 10 4 4 FILL-RECT PAD 9 10 4 4 READ-RECT PAD W@ PAD 2 + W@ -> BLACK RED }T
T{ ST-CLEAR WHITE COLOR 100 100 40 40 RECT YELLOW COLOR 120 120 FLOOD 120 120 PIXEL@ 101 101 PIXEL@ 150 150 PIXEL@ 100 120 PIXEL@ -> YELLOW YELLOW BLACK WHITE }T
T{ ST-CLEAR 0 0 50 50 FLOOD-BOX GREEN COLOR 10 10 FLOOD 10 10 PIXEL@ 60 60 PIXEL@ 0 0 320 320 FLOOD-BOX -> GREEN BLACK }T
T{ PAD 16 ERASE PAD 16 JPEG-SIZE PAD 16 10 10 JPEG-DRAW -> 0 0 -331 -331 }T
T{ ST-COLOR COLOR PAGE COLOR@ -> ST-COLOR }T
ST-HOST? [IF]
   T{ LCD-BYTES 0> S" st-shot.png" FILE-EXISTS? -> TRUE FALSE }T
   T{ SCREENSHOT st-shot.png S" st-shot.png" FILE-EXISTS? S" st-shot.png" DELETE-FILE -> TRUE 0 }T
   T{ S" exit 3" SYSTEM -> 3 256 * }T
[THEN]
ST-ASKING @ [IF]
   BLACK FILL-SCREEN RED COLOR 60 60 200 200 FILL-RECT WHITE COLOR 160 160 60 CIRCLE
   S" Do you see a red square with a white circle?" ST-YES? S" the drawing looks right" ST-CHECK PAGE
[THEN]

\ ---------------------------------------------------------------- sound
S" sound" ST-GROUP
VOLUME@ CONSTANT ST-VOL
T{ 30 VOLUME VOLUME@ ST-VOL VOLUME -> 30 }T
T{ TICKS 880 100 TONE TICKS SWAP - 90 600 WITHIN -> TRUE }T
T{ 440 SOUND 50 MS QUIET BEEP -> }T
: ST-PLAYED ( -- flag )                 \ a tune starts, and ends by itself
   S" T240 L16 CDE" PLAY PLAYING?
   TICKS BEGIN PLAYING? 0= OVER TICKS SWAP - 3000 > OR UNTIL DROP
   PLAYING? 0= AND ;
T{ ST-PLAYED -> TRUE }T
T{ SOUND-RATE 44000 44200 WITHIN -> TRUE }T
T{ 60 100 0 NOTE-ON DUP VOICE-NOTE SWAP DUP VOICE-LEVEL 0 256 WITHIN SWAP NOTE-OFF -> 60 TRUE }T
T{ 64 100 2 NOTE-ON 0< 36 120 8 NOTE-ON 0< 60 100 9 NOTE-ON NOTES-OFF -> FALSE FALSE -1 }T
T{ SOUND-LEVEL 0 256 WITHIN SWAP 0 256 WITHIN TRUE SOUND-PAUSE FALSE SOUND-PAUSE -> TRUE TRUE }T
\ a MOD made here: four channels, orders 0 1, one looped sample of 32 bytes
1084 2048 + 32 + CONSTANT ST-MOD#
CREATE ST-MOD ST-MOD# ALLOT
: ST-BE! ( n addr -- ) OVER 8 RSHIFT OVER C! 1+ C! ;
: ST-MAKE-MOD ( -- )
   ST-MOD ST-MOD# ERASE  S" self-test" ST-MOD SWAP MOVE
   16 ST-MOD 42 + ST-BE!  64 ST-MOD 45 + C!  16 ST-MOD 48 + ST-BE!          \ sample 1: 16 words, looped
   31 1 DO 1 ST-MOD 48 + I 30 * + ST-BE! LOOP
   2 ST-MOD 950 + C!  1 ST-MOD 953 + C!  S" M.K." ST-MOD 1080 + SWAP MOVE  \ orders 0 1
   $01 ST-MOD 1084 + C!  $AC ST-MOD 1085 + C!  $10 ST-MOD 1086 + C!          \ C-2, sample 1
   $01 ST-MOD 2108 + C!  $AC ST-MOD 2109 + C!  $10 ST-MOD 2110 + C!
   32 0 DO I 8 AND IF 60 ELSE -60 THEN ST-MOD 3132 + I + C! LOOP ;
ST-MAKE-MOD
T{ ST-MOD ST-MOD# MOD-PLAY MOD-PLAYING? MOD-INFO MOD-SAMPLES -> 0 TRUE 2 4 31 }T
T{ 0 MOD-PATTERN 1 MOD-PATTERN 0 0 0 MOD-CELL 0 1 0 MOD-CELL -> 0 1 $01AC1000 0 }T
T{ 1 MOD-JUMP 30 MS MOD-POSITION DROP -> 1 }T
T{ TRUE MOD-LOOP MOD-STOP MOD-PLAYING? FALSE MOD-LOOP -> FALSE }T
T{ PAD 100 ERASE PAD 100 MOD-PLAY -> -330 }T
\ a MIDI file made here: middle C for a second (two beats at 120 a minute)
CREATE ST-MIDI
   CHAR M C, CHAR T C, CHAR h C, CHAR d C,  0 C, 0 C, 0 C, 6 C,  0 C, 0 C,  0 C, 1 C,  1 C, $E0 C,
   CHAR M C, CHAR T C, CHAR r C, CHAR k C,  0 C, 0 C, 0 C, 13 C,
   0 C, $90 C, 60 C, 100 C,  $87 C, $40 C, $80 C, 60 C, 0 C,  0 C, $FF C, $2F C, 0 C,
HERE ST-MIDI - CONSTANT ST-MIDI#  ALIGN
T{ ST-MIDI ST-MIDI# MIDI-PLAY MIDI-PLAYING? MIDI-TIME NIP -> 0 TRUE 1000 }T
T{ 500 MIDI-SEEK 20 MS MIDI-TIME DROP 480 800 WITHIN -> TRUE }T
T{ TRUE MIDI-LOOP FALSE MIDI-LOOP MIDI-STOP MIDI-PLAYING? -> FALSE }T
T{ PAD 100 ERASE PAD 100 MIDI-PLAY QUIET -> -330 }T
ST-ASKING @ [IF]
   S" Did you hear a tone, a beep and a short tune?" ST-YES? S" the sound works" ST-CHECK
[THEN]

\ ---------------------------------------------------------------- hardware
S" PicoCalc hardware" ST-GROUP
T{ BATTERY -1 101 WITHIN CHARGING? DUP 0= SWAP -1 = OR -> TRUE TRUE }T
T{ 4 ADC@ 0 4096 WITHIN 99 KEY-DOWN? -> TRUE FALSE }T
ST-PICO? [IF]
   T{ KEYBOARD? -> TRUE }T
   : ST-BIOS ( -- ) ?CR BIOS-VERSION DUP 0> IF ." keyboard BIOS " DUP 10 /MOD 0 .R [CHAR] . EMIT . CR
      ELSE DROP ." keyboard BIOS older than 1.6 (it does not report a version)" CR THEN ;
   ST-BIOS
   T{ BIOS-VERSION 0 100 WITHIN -> TRUE }T
   T{ ' .KBD ST-PRINTS -> TRUE }T
   BACKLIGHT@ CONSTANT ST-BL  KBD-BACKLIGHT@ CONSTANT ST-KBL
   T{ 100 BACKLIGHT BACKLIGHT@ 100 - ABS 40 < ST-BL BACKLIGHT BACKLIGHT@ ST-BL - ABS 40 < -> TRUE TRUE }T
   T{ 60 KBD-BACKLIGHT KBD-BACKLIGHT@ 60 - ABS 40 < ST-KBL KBD-BACKLIGHT -> TRUE }T
   T{ CPU-TEMP -200 900 WITHIN -> TRUE }T          \ tenths of a degree
   T{ CPU-MHZ 48 500 WITHIN LCD-KHZ@ 1000 > -> TRUE TRUE }T
   T{ SD? DUP 0= SWAP -1 = OR USB? DUP 0= SWAP -1 = OR -> TRUE TRUE }T
   T{ USB-OFF USB-ON SERIAL-OFF SERIAL-ON 115200 BAUD -> }T
   T{ TRUE ' LED CATCH 100 MS FALSE ' LED CATCH -> 0 0 }T
[ELSE]
   T{ BACKLIGHT@ 0 256 WITHIN KBD-BACKLIGHT@ 0 256 WITHIN BIOS-VERSION 0 100 WITHIN -> TRUE TRUE TRUE }T
   T{ TRUE LED FALSE LED -> }T
[THEN]
ST-GPIO [IF]
   T{ 4 PIN-OUTPUT TRUE 4 PIN! 4 PIN@ FALSE 4 PIN! 4 PIN@ -> TRUE FALSE }T
   T{ 5 PIN-INPUT 5 PIN-PULLUP 2 MS 5 PIN@ 28 PIN-INPUT 28 PIN-PULLUP 2 MS 28 PIN@ -> TRUE TRUE }T
   T{ 4 PIN-INPUT 4 PIN-PULLDOWN -> }T
[ELSE]
   S" PIN-INPUT PIN-OUTPUT PIN-PULLUP PIN-PULLDOWN PIN! PIN@: TRUE CONSTANT ST-GPIO tries GP4, GP5, GP28" ST-SKIP
[THEN]

\ ---------------------------------------------------------------- pins, buses and PIO
S" pins, buses and PIO" ST-GROUP
\ the pins the PicoCalc needs are refused, and left as they are
T{ 10 ' PIN-OUTPUT CATCH NIP 0 ' ADC@ CATCH NIP -> -353 -353 }T
T{ 100 10 11 ' I2C-OPEN CATCH NIP NIP NIP 9600 16 17 UART-OPEN NIP -> -353 -353 }T
T{ -10 ERROR$ S" division by zero" COMPARE 42 ERROR$ S" error 42" COMPARE -> 0 0 }T
T{ BOARD-ID NIP ENTROPY ENTROPY = -> 16 FALSE }T
T{ ' .PINS ST-PRINTS -> TRUE }T
PIO: st-invert
    pull
    mov x, ~osr
    mov isr, x
    push
;PIO
T{ st-invert PIO-CODE NIP -> 4 }T
ST-HOST? [IF]
   S" PIO-SM and the words that run PIO programs: the host build has no PIO" ST-SKIP
[ELSE]
   0 VALUE ST-SM
   T{ st-invert PIO-SM TO ST-SM  ST-SM PIO-START  5 ST-SM PIO-PUT  ST-SM PIO-GET -> -6 }T
   T{ ST-SM PIO-GET? ST-SM PIO-PUT?  ST-SM PIO-STOP  ST-SM PIO-FREE -> 0 TRUE }T
   T{ ' .PIO ST-PRINTS -> TRUE }T
[THEN]
ST-GPIO [IF]
   0 VALUE ST-U
   T{ 9600 28 28 UART-OPEN THROW TO ST-U  1000 ST-U UART-TIMEOUT -> }T
   T{ S" CI-V" ST-U WRITE-FILE THROW ST-U FLUSH-FILE THROW 20 MS ST-U UART-AVAILABLE -> 4 }T
   T{ PAD 10 ST-U READ-FILE THROW PAD SWAP S" CI-V" COMPARE ST-U CLOSE-FILE THROW -> 0 }T
   T{ 1000 28 PWM-FREQ 16384 28 PWM-DUTY TRUE 28 100000 PULSE-IN 200 300 WITHIN 28 PWM-OFF -> TRUE }T
[ELSE]
   S" UART-OPEN on a pin, PWM and PULSE-IN: TRUE CONSTANT ST-GPIO tries GP28" ST-SKIP
[THEN]

\ ---------------------------------------------------------------- settings
S" settings (OPTION)" ST-GROUP
VOLUME@ CONSTANT ST-LIVEVOL  S" VOLUME" OPTION@ CONSTANT ST-OPTVOL
T{ ST-OPTVOL 0 101 WITHIN S" VOLUME" OPTION-DEFAULT S" volume" OPTION@ ST-OPTVOL = -> TRUE 60 TRUE }T
T{ 42 S" VOLUME" OPTION! S" VOLUME" OPTION@ VOLUME@ ST-OPTVOL S" VOLUME" OPTION! ST-LIVEVOL VOLUME -> 42 42 }T
: ST-OPT-ERRORS ( -- n1 n2 )   \ a value out of range; an option that is not there
   101 S" VOLUME" ['] OPTION! CATCH >R 2DROP DROP R>  S" NO-SUCH" ['] OPTION@ CATCH >R 2DROP R> ;
T{ ST-OPT-ERRORS -> -11 -12 }T
T{ S" TZ" OPTION$@ NIP 0 64 WITHIN -> TRUE }T
: ST-TZ-SAME? ( -- flag ) TZ@ S" TZ" OPTION$@ COMPARE 0= ;   \ is the zone in use the option's?
ST-TZ-SAME? [IF]
   T{ S" TZ" OPTION$@ S" TZ" OPTION$! ST-TZ-SAME? -> TRUE }T
[ELSE]
   S" OPTION$!: the time zone in use is not OPTION TZ's, so it is left alone" ST-SKIP
[THEN]
T{ SAVE-OPTIONS S" OPTION VOLUME" ' EVALUATE ST-PRINTS -> TRUE }T   \ unchanged, so nothing is written
T{ 125 CPU-MHZ? 1000 CPU-MHZ? 47 CPU-MHZ? -> TRUE FALSE FALSE }T
T{ SCREEN-ON 0 TZ-NAME NIP 0> 1000 TZ-NAME -> TRUE 0 0 }T

\ ---------------------------------------------------------------- PSRAM
S" PSRAM" ST-GROUP
VARIABLE ST-PA  VARIABLE ST-PB
: ST-PSRAM-BIG ( -- flag )              \ 4 KB out and back, near the middle
   4096 ALLOCATE THROW ST-PA !  4096 ALLOCATE THROW ST-PB !
   4096 0 DO I 31 * I 8 RSHIFT XOR ST-PA @ I + C! LOOP
   ST-PA @ PSRAM-SIZE 2/ 4096 >PSRAM  PSRAM-SIZE 2/ ST-PB @ 4096 PSRAM>
   ST-PA @ 4096 ST-PB @ 4096 COMPARE 0=
   ST-PA @ FREE DROP ST-PB @ FREE DROP ;
PSRAM-SIZE [IF]
   T{ PSRAM-SIZE 1024 / 1024 / -> 8 }T
   T{ $5A5A1234 0 PSRAM! 0 PSRAM@ $5A PSRAM-SIZE 1- PSRAMC! PSRAM-SIZE 1- PSRAMC@ -> $5A5A1234 $5A }T
   T{ S" CalcForth" 1000 SWAP >PSRAM 1000 PAD 9 PSRAM> PAD 9 S" CalcForth" COMPARE -> 0 }T
   T{ ST-PSRAM-BIG PSRAM-SIZE ' PSRAM@ CATCH NIP -> TRUE -9 }T
   T{ ' .PSRAM ST-PRINTS -> TRUE }T
   T{ ST-CLEAR RED COLOR 10 10 8 8 FILL-RECT 2000000 10 10 8 8 SCREEN>PSRAM ST-CLEAR 2000000 50 50 8 8 PSRAM>SCREEN 53 53 PIXEL@ 10 10 PIXEL@ PAGE -> RED BLACK }T
[ELSE]
   T{ 0 ' PSRAM@ CATCH NIP ' .PSRAM ST-PRINTS -> -21 TRUE }T
   S" PSRAM words: no PSRAM was found at start-up (.PSRAM above says why)" ST-SKIP
[THEN]

\ ---------------------------------------------------------------- time
S" time and date" ST-GROUP
T{ TICKS 20 MS TICKS SWAP - 19 200 WITHIN -> TRUE }T
T{ UTIME 2000 US UTIME 2SWAP D- D>S 1999 100000 WITHIN -> TRUE }T
T{ TICKS 1 SECONDS TICKS SWAP - 990 2000 WITHIN -> TRUE }T
: ST>DAYS ( day month year -- days )    \ days since 1970-01-01
   OVER 3 < IF 1- SWAP 9 + ELSE SWAP 3 - THEN
   153 * 2 + 5 / ROT + 1- SWAP
   DUP 365 * OVER 4 / + OVER 100 / - SWAP 400 / + + 719468 - ;
: ST>DATE {: days | z era doe yoe doy mp m -- day month year :}
   days 719468 + TO z  z 146097 / TO era  z era 146097 * - TO doe
   doe doe 1460 / - doe 36524 / + doe 146096 / - 365 / TO yoe
   doe yoe 365 * yoe 4 / + yoe 100 / - - TO doy
   doy 5 * 2 + 153 / TO mp
   mp 10 < IF mp 3 + ELSE mp 9 - THEN TO m
   doy mp 153 * 2 + 5 / - 1+  m  yoe era 400 * + m 3 < IF 1+ THEN ;
: ST>UNIX ( s m h day month year -- secs ) ST>DAYS 86400 * SWAP 3600 * + SWAP 60 * + + ;
: ST>UTC ( secs -- s m h day month year ) 86400 /MOD >R 3600 /MOD >R 60 /MOD R> R> ST>DATE ;
T{ 1 1 1970 ST>DAYS 15 7 2026 ST>DAYS 20649 ST>DATE 59 59 23 31 12 2025 ST>UNIX ST>UTC -> 0 20649 15 7 2026 59 59 23 31 12 2025 }T
: ST-HM ( s m h day month year -- m h day month year ) >R >R >R >R >R DROP R> R> R> R> R> ;
: ST-ZONE-OK ( -- flag )                \ local time = UTC + TIMEZONE@
   TIME&DATE ST>UNIX UTC-TIME&DATE ST>UNIX - 60 / TIMEZONE@ - ABS 1 <= ;
CREATE ST-TZ 64 ALLOT  VARIABLE ST-TZ#  VARIABLE ST-TZM  VARIABLE ST-T0  VARIABLE ST-K0
TZ@ DUP ST-TZ# ! ST-TZ SWAP MOVE  TIMEZONE@ ST-TZM !
UTC-TIME&DATE ST>UNIX ST-T0 !  TICKS ST-K0 !
: ST-RESTORE-ZONE ( -- ) ST-TZ# @ IF ST-TZ ST-TZ# @ TZ ELSE ST-TZM @ TIMEZONE THEN ;
: ST-RESTORE-CLOCK ( -- )
   0 TIMEZONE  TICKS ST-K0 @ - 500 + 1000 / ST-T0 @ + ST>UTC SET-TIME  ST-RESTORE-ZONE ;
T{ S" <+0530>-5:30" TZ TIMEZONE@ ST-ZONE-OK S" UTC0" TZ TIMEZONE@ ST-ZONE-OK -> 330 TRUE 0 TRUE }T
T{ S" America/New_York" TZ ST-ZONE-OK TZ@ S" America/New_York" COMPARE -> TRUE 0 }T
T{ S" XYZ" ' TZ CATCH NIP NIP S" Mars/Base" ' TZ CATCH NIP NIP 2000 ' TIMEZONE CATCH NIP -> -12 -12 -11 }T
T{ -300 TIMEZONE TZ@ NIP TIMEZONE@ ST-ZONE-OK -> 0 -300 TRUE }T
T{ ' .TIME ST-WIDTH 19 > ' .UTC ST-WIDTH -> TRUE 24 }T
ST-HOST? CLOCK-SET? OR [IF]
   T{ 0 TIMEZONE 30 15 12 15 7 2026 SET-TIME UTC-TIME&DATE ST-HM CLOCK-SET? -> 15 12 15 7 2026 TRUE }T
   T{ S" America/New_York" TZ TIME&DATE ST-HM TIMEZONE@ -> 15 8 15 7 2026 -240 }T
   T{ 0 TIMEZONE 0 0 12 15 1 2026 SET-TIME S" EST5EDT,M3.2.0,M11.1.0" TZ TIME&DATE ST-HM TIMEZONE@ -> 0 7 15 1 2026 -300 }T
   T{ ' .TIME ST-WIDTH -> 24 }T
   T{ S" Australia/Sydney" TZ TIMEZONE@ S" Europe/London" TZ TIMEZONE@ -> 660 0 }T
   T{ 0 TIMEZONE 59 59 6 8 3 2026 SET-TIME S" US/Eastern" TZ TIMEZONE@ 2000 MS TIMEZONE@ -> -300 -240 }T
   T{ :NONAME 0 0 25 1 1 2026 SET-TIME ; CATCH -> -11 }T
   ST-RESTORE-CLOCK
   T{ UTC-TIME&DATE ST>UNIX ST-T0 @ - 0 36000 WITHIN -> TRUE }T
[ELSE]
   ST-RESTORE-ZONE
   S" SET-TIME: the clock is not set yet, so it was left alone" ST-SKIP
[THEN]
: ST-TI2 ['] NOOP TIME-IT ;
T{ ' ST-TI2 ST-PRINTS CLOCK-SET? DUP 0= SWAP -1 = OR -> TRUE TRUE }T

\ ---------------------------------------------------------------- random numbers
S" random numbers" ST-GROUP
T{ 5 SEED RANDOM 5 SEED RANDOM = 100 RND 0 100 WITHIN 1 RND -> TRUE TRUE 0 }T
T{ FRANDOM FDUP F0< 0= 1E0 F< AND -> TRUE }T
UTIME DROP SEED

\ ---------------------------------------------------------------- files
: ST-TRY ( c-addr u -- ) ['] EVALUATE CATCH IF 2DROP THEN ;   \ run, ignoring errors
: ST-DEL ( c-addr u -- ) DELETE-FILE DROP ;
VARIABLE ST-FID  0 VALUE ST-INCN  0 VALUE ST-BLKV  0 VALUE ST-BLKB
: ST-FS? ( -- flag )                    \ can files be written here?
   S" st-probe.tmp" W/O CREATE-FILE IF DROP FALSE EXIT THEN
   CLOSE-FILE DROP  S" st-probe.tmp" DELETE-FILE DROP TRUE ;
ST-FS? [IF]
S" files" ST-GROUP
\ tidy up after an earlier run that stopped half way
S" st-tmp/st-a.txt" ST-DEL  S" st-tmp/st-b.txt" ST-DEL  S" st-tmp/st-inc.fs" ST-DEL
S" st-tmp/st.fb" ST-DEL  S" st-tmp/st-mv.fs" ST-DEL  S" RMDIR st-tmp/st-sub" ST-TRY  S" RMDIR st-tmp" ST-TRY
T{ S" MKDIR st-tmp" EVALUATE S" CD st-tmp" EVALUATE ' PWD ST-PRINTS -> TRUE }T
T{ S" st-a.txt" R/W CREATE-FILE SWAP ST-FID ! -> 0 }T
T{ S" line one" ST-FID @ WRITE-LINE S" two" ST-FID @ WRITE-LINE S" xyz" ST-FID @ WRITE-FILE ST-FID @ FLUSH-FILE -> 0 0 0 0 }T
T{ ST-FID @ FILE-POSITION ST-FID @ FILE-SIZE -> 16 0 0 16 0 0 }T
T{ 0 0 ST-FID @ REPOSITION-FILE PAD 80 ST-FID @ READ-LINE ROT PAD SWAP S" line one" COMPARE -> 0 TRUE 0 0 }T
T{ PAD 80 ST-FID @ READ-FILE PAD 80 ST-FID @ READ-LINE -> 7 0 0 FALSE 0 }T
T{ 5 0 ST-FID @ RESIZE-FILE ST-FID @ FILE-SIZE ST-FID @ CLOSE-FILE -> 0 5 0 0 0 }T
T{ S" st-a.txt" R/O OPEN-FILE SWAP CLOSE-FILE S" st-a.txt" FILE-STATUS NIP -> 0 0 0 }T
T{ S" st-a.txt" S" st-b.txt" RENAME-FILE S" st-b.txt" FILE-EXISTS? S" st-a.txt" FILE-EXISTS? -> 0 TRUE FALSE }T
T{ S" st-b.txt" DELETE-FILE S" st-b.txt" FILE-EXISTS? S" no-such-file" R/O OPEN-FILE NIP 0<> -> 0 FALSE TRUE }T
T{ S" st-c.bin" W/O BIN CREATE-FILE SWAP CLOSE-FILE S" st-c.bin" DELETE-FILE -> 0 0 0 }T
T{ S" st-inc.fs" W/O CREATE-FILE SWAP ST-FID ! S" 1 +TO ST-INCN" ST-FID @ WRITE-LINE ST-FID @ CLOSE-FILE -> 0 0 0 }T
T{ S" st-inc.fs" INCLUDED ST-INCN INCLUDE st-inc.fs ST-INCN -> 1 2 }T
T{ S" st-inc.fs" R/O OPEN-FILE THROW INCLUDE-FILE ST-INCN -> 3 }T
T{ REQUIRE st-inc.fs S" st-inc.fs" REQUIRED ST-INCN INCLUDE st-inc ST-INCN -> 3 4 }T
T{ S" CP st-inc.fs st-cp.fs" EVALUATE S" st-cp.fs" FILE-EXISTS? -> TRUE }T
T{ S" MV st-cp.fs st-mv.fs" EVALUATE S" st-mv.fs" FILE-EXISTS? S" st-cp.fs" FILE-EXISTS? -> TRUE FALSE }T
T{ S" RM st-mv.fs" EVALUATE S" st-mv.fs" FILE-EXISTS? -> FALSE }T
T{ S" CAT st-inc.fs" ' EVALUATE ST-PRINTS S" LS" ' EVALUATE ST-PRINTS S" DIR" ' EVALUATE ST-PRINTS ' DF ST-PRINTS -> TRUE TRUE TRUE TRUE }T
T{ S" MKDIR st-sub" EVALUATE S" CD st-sub" EVALUATE S" CD .." EVALUATE S" RMDIR st-sub" EVALUATE -> }T
\ reading a directory: st-tmp holds st-inc.fs (14 bytes) alone now
0 VALUE ST-DID
: ST-DIRS ( -- ndirs nfiles )   \ what the current directory holds
   0 0  S" " DIR-OPEN THROW >R
   BEGIN PAD 80 R@ DIR-READ THROW NIP WHILE
      R@ DIR-INFO NIP NIP NIP IF SWAP 1+ SWAP ELSE 1+ THEN
   REPEAT  R> DIR-CLOSE THROW ;
T{ S" " DIR-OPEN SWAP TO ST-DID -> 0 }T
T{ PAD 80 ST-DID DIR-READ ROT PAD SWAP S" st-inc.fs" COMPARE -> TRUE 0 0 }T
T{ ST-DID DIR-INFO NIP -> 14 0 FALSE }T
T{ PAD 80 ST-DID DIR-READ -> 0 FALSE 0 }T
T{ ST-DID DIR-CLOSE ST-DID DIR-CLOSE 0<> -> 0 TRUE }T
T{ S" MKDIR st-sub" EVALUATE ST-DIRS S" RMDIR st-sub" EVALUATE -> 1 1 }T
T{ S" no-such-dir" DIR-OPEN NIP 0<> -> TRUE }T

S" pictures, sound files and compressed data" ST-GROUP
T{ ST-CLEAR RED COLOR 0 0 8 4 FILL-RECT BLUE COLOR 8 0 8 4 FILL-RECT 0 0 16 4 S" st-pic.bmp" SAVE-BMP -> 0 }T
T{ S" st-pic.bmp" IMAGE-SIZE S" st-inc.fs" IMAGE-SIZE NIP NIP -> 16 4 0 -331 }T
T{ ST-CLEAR S" st-pic.bmp" 100 100 16 4 IMAGE-DRAW 101 101 PIXEL@ 110 101 PIXEL@ -> 0 RED BLUE }T
T{ ST-CLEAR 8 0 8 4 IMAGE-PART S" st-pic.bmp" 100 100 8 4 IMAGE-DRAW 101 101 PIXEL@ -> 0 BLUE }T
T{ ST-CLEAR S" st-pic.bmp" DELETE-FILE -> 0 }T
\ INFLATE: one stored DEFLATE block holding "hello"
CREATE ST-Z  1 C, 5 C, 0 C, $FA C, $FF C, CHAR h C, CHAR e C, CHAR l C, CHAR l C, CHAR o C,  ALIGN
: ST-INFLATE ( -- ior )
   S" st-z.bin" W/O BIN CREATE-FILE THROW >R  ST-Z 10 R@ WRITE-FILE THROW  R> CLOSE-FILE THROW
   S" st-z.bin" R/O BIN OPEN-FILE THROW >R  S" st-y.txt" W/O BIN CREATE-FILE THROW >R
   2R@ INFLATE  R> CLOSE-FILE THROW  R> CLOSE-FILE THROW ;
: ST-READ-Y ( -- c-addr u )
   S" st-y.txt" R/O OPEN-FILE THROW >R  PAD 20 R@ READ-FILE THROW  R> CLOSE-FILE THROW  PAD SWAP ;
T{ ST-INFLATE ST-READ-Y S" hello" COMPARE -> 0 0 }T
T{ S" st-z.bin" DELETE-FILE S" st-y.txt" DELETE-FILE -> 0 0 }T
\ a WAV file written here: half a second of 8-bit sound at 8000 Hz
: ST-W32 ( n fid -- ) SWAP PAD L! PAD 4 ROT WRITE-FILE THROW ;
: ST-W16 ( n fid -- ) SWAP PAD W! PAD 2 ROT WRITE-FILE THROW ;
0 VALUE ST-WF
: ST-WAV ( -- )
   S" st-tone.wav" W/O BIN CREATE-FILE THROW TO ST-WF
   S" RIFF" ST-WF WRITE-FILE THROW  4036 ST-WF ST-W32  S" WAVEfmt " ST-WF WRITE-FILE THROW
   16 ST-WF ST-W32  1 ST-WF ST-W16  1 ST-WF ST-W16  8000 ST-WF ST-W32  8000 ST-WF ST-W32
   1 ST-WF ST-W16  8 ST-WF ST-W16  S" data" ST-WF WRITE-FILE THROW  4000 ST-WF ST-W32
   4000 0 DO I 8 AND IF 160 ELSE 96 THEN PAD C! PAD 1 ST-WF WRITE-FILE THROW LOOP
   ST-WF CLOSE-FILE THROW ;
ST-WAV
T{ S" st-tone.wav" WAV-PLAY STREAM-PLAYING? STREAM-INFO DROP STREAM-TIME NIP -> 0 TRUE 8000 1 500 }T
T{ 250 STREAM-SEEK STREAM-TIME DROP 240 500 WITHIN STREAM-STOP STREAM-PLAYING? -> TRUE FALSE }T
T{ S" st-tone.wav" MP3-PLAY 0<> S" st-inc.fs" WAV-PLAY 0<> S" no-such.wav" WAV-PLAY 0<> QUIET -> TRUE TRUE TRUE }T
T{ S" st-tone.wav" VIDEO-OPEN 0<> VIDEO-SHOWN VIDEO-CLOSE S" st-tone.wav" DELETE-FILE -> TRUE -1 0 }T
S" VIDEO-FRAME VIDEO-INFO VIDEO-SEEK and the rest: need a video file (tests/apps/media.fs checks them)" ST-SKIP

S" blocks" ST-GROUP
T{ S" USE st.fb" EVALUATE 1 BLOCK 1024 BLANK S" BLK @ TO ST-BLKB 7 TO ST-BLKV" 1 BLOCK SWAP MOVE UPDATE FLUSH -> }T
T{ 1 LOAD ST-BLKV ST-BLKB BLK @ -> 7 1 0 }T
T{ 0 TO ST-BLKV 1 1 THRU ST-BLKV -> 7 }T
T{ 2 BUFFER 1024 BLANK UPDATE SAVE-BUFFERS EMPTY-BUFFERS 1 BLOCK C@ -> CHAR B }T
T{ 1 ' LIST ST-PRINTS SCR @ -> TRUE 1 }T
T{ S" USE blocks.fb" EVALUATE S" st.fb" DELETE-FILE S" st-inc.fs" DELETE-FILE -> 0 0 }T
T{ S" CD .." EVALUATE S" RMDIR st-tmp" EVALUATE -> }T
[ELSE]
   S" files and blocks: no SD card to write on" ST-SKIP
[THEN]

\ ---------------------------------------------------------------- keyboard
ST-ASKING @ [IF]
S" keyboard (you will be asked to press keys)" ST-GROUP
: ST-KEYS ( -- )
   ST-DRAIN
   ?CR ." Press the A key: " KEY DUP EMIT CR [CHAR] a OR [CHAR] a = S" KEY" ST-CHECK
   ." Press F1: " EKEY CR $FF AND K-F1 = S" EKEY" ST-CHECK
   ." Type ok and press Enter: " PAD 20 ACCEPT CR PAD SWAP S" ok" S=I S" ACCEPT" ST-CHECK
   ." Press any key: " WAIT-KEY CR TRUE S" WAIT-KEY" ST-CHECK ;
ST-KEYS
[ELSE]
   S" KEY EKEY ACCEPT WAIT-KEY: need someone at the keyboard (TRUE CONSTANT ST-ASK)" ST-SKIP
[THEN]

\ ---------------------------------------------------------------- network
0 VALUE ST-NETN
ST-NET? [IF]
S" network" ST-GROUP
: ST-UP? ( -- flag )                    \ connected, after waiting for a saved network
   WIFI? IF TRUE EXIT THEN  WIFI-STATUS 0> IF 30000 WIFI-WAIT ELSE FALSE THEN ;
ST-UP? [IF]
CREATE ST-RQ 200 ALLOT  VARIABLE ST-SOCK  VARIABLE ST-BODY
: ST-REQ ( -- c-addr u )                \ an HTTP HEAD request for ST-HOST
   S\" HEAD / HTTP/1.0\r\nHost: " ST-RQ PLACE  ST-HOST ST-RQ +PLACE
   S\" \r\nConnection: close\r\n\r\n" ST-RQ +PLACE  ST-RQ COUNT ;
: ST-CMD ( c-addr1 u1 c-addr2 u2 -- )   \ evaluate "word1 text2"
   2SWAP ST-RQ PLACE S"  " ST-RQ +PLACE ST-RQ +PLACE ST-RQ COUNT EVALUATE ;
: ST-GET-HAS ( c-addr u -- flag )       \ fetch a URL; does it contain ST-PAGE?
   HTTP-GET THROW >R  8192 ALLOCATE THROW ST-BODY !
   ST-BODY @ 8192 R@ READ-FILE THROW  R> CLOSE-FILE DROP
   ST-BODY @ SWAP ST-PAGE SEARCH NIP NIP  ST-BODY @ FREE DROP ;
: ST-POST ( -- status )
   S" a=1" S" application/x-www-form-urlencoded" ST-HTTP HTTP-POST
   0= IF CLOSE-FILE DROP ELSE DROP THEN HTTP-STATUS ;
CREATE ST-NTP 48 ALLOT
: ST-UDP ( -- flag )                    \ an NTP query and its answer, by hand
   ST-NTP 48 ERASE $1B ST-NTP C!
   0 UDP-OPEN THROW >R  3000 R@ SOCKET-TIMEOUT
   S" pool.ntp.org" RESOLVE THROW  ST-NTP 48 ROT 123 R@ UDP-SEND THROW
   ST-NTP 48 R@ UDP-RECEIVE THROW NIP 123 = SWAP 48 = AND
   R> CLOSE-FILE DROP ;
CREATE ST-NTPS 64 ALLOT
T{ WIFI-STATUS IP-ADDRESS 0<> RSSI 0< -> 3 TRUE TRUE }T
T{ IP-ADDRESS ' .IP ST-WIDTH 7 > ' .WIFI ST-PRINTS WIFI-ON -> TRUE TRUE }T
T{ ST-HOST RESOLVE NIP S" 10.1.2.3" RESOLVE S" no-such-host.invalid" RESOLVE NIP -> 0 $0A010203 0 -311 }T
T{ S" PING" ST-HOST ' ST-CMD ST-PRINTS -> TRUE }T
T{ ST-HOST ST-PORT TCP-CONNECT SWAP ST-SOCK ! 8000 ST-SOCK @ SOCKET-TIMEOUT ST-REQ ST-SOCK @ WRITE-FILE -> 0 0 }T
T{ PAD 100 ST-SOCK @ READ-LINE ROT DROP PAD 7 S" HTTP/1." COMPARE -> TRUE 0 0 }T
T{ ST-SOCK @ SOCKET-PEER NIP ST-SOCK @ SOCKET-AVAILABLE -2 > ST-SOCK @ CLOSE-FILE -> ST-PORT TRUE 0 }T
T{ ST-HOST ST-TLSPORT TLS-CONNECT SWAP ST-SOCK ! 8000 ST-SOCK @ SOCKET-TIMEOUT ST-REQ ST-SOCK @ WRITE-FILE -> 0 0 }T
T{ PAD 100 ST-SOCK @ READ-LINE ROT DROP PAD 7 S" HTTP/1." COMPARE ST-SOCK @ CLOSE-FILE -> TRUE 0 0 0 }T
T{ ST-HTTP ST-GET-HAS HTTP-STATUS ST-HTTPS ST-GET-HAS HTTP-STATUS -> TRUE 200 TRUE 200 }T
T{ ST-POST 99 600 WITHIN -> TRUE }T
T{ ST-UDP -> TRUE }T
T{ 5577 TCP-LISTEN SWAP ST-SOCK ! ST-SOCK @ TCP-ACCEPT? 200 ST-SOCK @ SOCKET-TIMEOUT -> 0 FALSE }T
T{ ST-SOCK @ TCP-ACCEPT NIP ST-SOCK @ CLOSE-FILE -> -314 0 }T
T{ NTP-SERVER@ DUP ST-NTPS C! ST-NTPS 1+ SWAP MOVE S" pool.ntp.org" NTP-SERVER NTP-SYNC CLOCK-SET? -> 0 TRUE }T
T{ ST-NTPS COUNT NTP-SERVER ' .NTP ST-PRINTS NTP-SERVER@ ST-NTPS COUNT COMPARE -> TRUE 0 }T
T{ S" CURL" ST-SRC ' ST-CMD ST-PRINTS S" INCLUDE" ST-SRC ST-CMD ST-NETN -> TRUE 1 }T
ST-FS? [IF]
   T{ S" WGET" ST-SRC ST-CMD S" hello-net.fs" FILE-EXISTS? S" hello-net.fs" DELETE-FILE -> TRUE 0 }T
[THEN]
T{ TELNET-ON TELNET-OFF S" a-password-much-too-long-for-telnet-123" ' TELNET-PASSWORD CATCH NIP NIP -> -12 }T
T{ ' WIFI-SCAN ST-PRINTS -> TRUE }T
[ELSE]
   S" network: Wi-Fi is not connected (WIFI-SETUP connects and saves a network)" ST-SKIP
[THEN]
[THEN]

\ ---------------------------------------------------------------- summary
: ST-SUMMARY ( -- )
   ST-PICO? IF ST-FONT FONT PAGE THEN
   ?CR ." CalcForth self-test: " #PASS @ 0 .R ."  passed, " #FAIL @ 0 .R ."  failed, "
   #SKIP @ 0 .R ."  skipped" CR
   #FAIL @ IF ." Failed:" CR ST-LOG ST-LOG# @ TYPE THEN
   ." Not run (they restart, stop or switch off the PicoCalc, change the"
   CR ." display clock, close the SD card, need the screen editor, write the"
   CR ." flash, or change the saved network settings): REBOOT BOOTSEL POWER-OFF"
   CR ." BYE QUIT LCD-MHZ MOUNT UNMOUNT EDIT ED EDIT-FILE, OPTION with a value"
   CR ." and OPTION RESET" ST-NET? IF ."  WIFI-SETUP WIFI-CONNECT"
   CR ." WIFI-JOIN WIFI-DISCONNECT WIFI-OFF WIFI-FORGET WIFI-COUNTRY"
   CR ." WIFI-HOSTNAME TLS-CA TLS-CA-OFF; and the SSH words, which need an SSH"
   CR ." server (tests/net checks them)" THEN CR ;
ST-SUMMARY
-SELFTEST
