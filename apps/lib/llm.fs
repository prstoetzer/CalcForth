\ llm.fs -- asking a large language model, through Ollama's chat API or
\ the OpenAI-style one that OpenAI, Groq, OpenRouter, LM Studio and
\ llama.cpp's server offer; on a Pico 2 W. The conversation is kept, so
\ each question follows on from the ones before.
\ CalcForth apps library.   REQUIRE apps/lib/llm.fs
\
\   S" http://192.168.1.20:11434/api/chat" LLM-URL     \ Ollama, on a computer
\   S" llama3.2" LLM-MODEL
\   S" Why is the sky blue? In a sentence." LLM-ASK THROW TYPE
\
\ For OpenAI-style servers the URL ends in /chat/completions, and
\ S" sk-..." LLM-KEY gives the key. LLM-SYSTEM sets what the model is told
\ first; LLM-FORGET starts a new conversation. The answer is in the fonts'
\ characters (LLM-RAW true gives UTF-8). LLM-REFUSED means the server
\ said no, and LLM-WHY ( -- c-addr u ) is what it said.

REQUIRE apps/lib/util.fs
REQUIRE apps/lib/json.fs
DECIMAL

[UNDEFINED] HTTP-REQUEST [IF]   \ no Wi-Fi: nothing can be asked
: HTTP-REQUEST ( body u type u url u method u -- fileid ior )  2DROP 2DROP 2DROP 2DROP 0 -322 ;
: HTTP-HEADER ( c-addr u -- )  2DROP ;
: HTTP-STATUS ( -- n )  0 ;
[THEN]

-1050 CONSTANT LLM-REFUSED
CREATE LLM-U 200 ALLOT   0 LLM-U C!   CREATE LLM-M 80 ALLOT   0 LLM-M C!
CREATE LLM-K 200 ALLOT   0 LLM-K C!   CREATE LLM-S 400 ALLOT   0 LLM-S C!
CREATE LLM-W 200 ALLOT   0 LLM-W C!   FALSE VALUE LLM-RAW
: LLM-URL ( c-addr u -- )  LLM-U 200 PLACE-MAX ;
: LLM-MODEL ( c-addr u -- )  LLM-M 80 PLACE-MAX ;
: LLM-KEY ( c-addr u -- )  LLM-K 200 PLACE-MAX ;
: LLM-SYSTEM ( c-addr u -- )  LLM-S 400 PLACE-MAX ;
: LLM-WHY ( -- c-addr u )  LLM-W COUNT ;
: OLLAMA? ( -- flag )  LLM-U COUNT S" /api/chat" SEARCH NIP NIP ;

\ the conversation so far, as JSON messages: {...},{...}
12000 CONSTANT /HIST   0 VALUE HIST   0 VALUE #HIST
16000 CONSTANT /BIG    0 VALUE BIG    0 VALUE #BIG    \ the request, then the answer
2000 CONSTANT /ANS     0 VALUE ANS                    \ the answer, as text
: LLM-FORGET ( -- )  0 TO #HIST ;
0 VALUE GONE   0 VALUE Q-AT   CREATE HDR 260 ALLOT
: LLM-MEMORY ( -- ior )   \ the buffers, from the heap, the first time
  HIST IF 0 EXIT THEN
  /HIST ALLOCATE ?DUP IF NIP EXIT THEN TO HIST
  /BIG ALLOCATE ?DUP IF NIP EXIT THEN TO BIG
  /ANS ALLOCATE ?DUP IF NIP EXIT THEN TO ANS  0 ;
: LLM-FREE ( -- )   \ give them back
  HIST IF HIST FREE DROP BIG FREE DROP ANS FREE DROP 0 TO HIST 0 TO BIG 0 TO ANS THEN  0 TO #HIST ;
: B+ ( c-addr u -- )  /BIG #BIG - MIN 0 MAX  DUP >R BIG #BIG + SWAP MOVE  R> #BIG + TO #BIG ;
: BC+ ( char -- )  #BIG /BIG < IF BIG #BIG + C!  #BIG 1+ TO #BIG ELSE DROP THEN ;
: HEX1 ( n -- char )  15 AND S" 0123456789abcdef" DROP + C@ ;
: JSON-STR+ ( c-addr u -- )   \ text as a JSON string; the console's Latin-1 made UTF-8
  [CHAR] " BC+
  BOUNDS ?DO I C@
    DUP [CHAR] " = OVER [CHAR] \ = OR IF [CHAR] \ BC+ BC+ ELSE
    DUP 10 = IF DROP S" \n" B+ ELSE
    DUP BL < IF S" \u00" B+ DUP 4 RSHIFT HEX1 BC+ HEX1 BC+ ELSE
    DUP 127 > IF DUP 6 RSHIFT $C0 OR BC+ 63 AND $80 OR BC+ ELSE BC+ THEN THEN THEN THEN
  LOOP  [CHAR] " BC+ ;
: MESSAGE+ ( role-addr u content-addr u -- )   \ {"role":"...","content":"..."}
  2SWAP S\" {\"role\":\"" B+ B+ S\" \",\"content\":" B+ JSON-STR+ [CHAR] } BC+ ;
: KEEP ( c-addr u -- )   \ a message, at the end of the conversation; the oldest go to make room
  BEGIN DUP #HIST + 2 + /HIST > #HIST 0> AND WHILE
    HIST #HIST JSON-SKIP JSON-COMMA  NIP #HIST SWAP - TO GONE
    HIST GONE + HIST #HIST GONE - MOVE  #HIST GONE - TO #HIST
  REPEAT
  #HIST TO Q-AT
  DUP #HIST + 2 + /HIST > IF 2DROP EXIT THEN   \ one alone too big to keep
  #HIST IF [CHAR] , HIST #HIST + C!  #HIST 1+ TO #HIST THEN
  DUP >R HIST #HIST + SWAP MOVE  R> #HIST + TO #HIST ;

\ asking
: REQUEST ( c-addr u -- )   \ the JSON sent: the model, the system, the past, the question
  0 TO #BIG
  S\" {\"model\":" B+ LLM-M COUNT JSON-STR+ S\" ,\"stream\":false,\"messages\":[" B+
  LLM-S C@ IF S" system" LLM-S COUNT MESSAGE+ [CHAR] , BC+ THEN
  HIST #HIST B+ #HIST IF [CHAR] , BC+ THEN
  #BIG >R S" user" 2SWAP MESSAGE+  R> ( where the question starts )
  BIG OVER + #BIG ROT - KEEP   \ the question goes into the conversation
  S" ]}" B+ ;
: AUTH ( -- )   \ the key, as a header
  LLM-K C@ 0= IF EXIT THEN
  S" Authorization: Bearer " HDR PLACE  LLM-K COUNT HDR +PLACE  HDR COUNT HTTP-HEADER  HDR 260 ERASE ;
: READ-ALL ( fileid -- ior )   \ the answer, into BIG
  0 TO #BIG {: f :}
  BEGIN BIG #BIG + /BIG #BIG - f READ-FILE ?DUP IF NIP f CLOSE-FILE DROP EXIT THEN
    ?DUP WHILE #BIG + TO #BIG  #BIG /BIG < 0= IF f CLOSE-FILE DROP 0 EXIT THEN
  REPEAT  f CLOSE-FILE DROP 0 ;
: TEXT>ANS ( c-addr u -- c-addr' u' )   \ a JSON string's text, into ANS
  LLM-RAW JSON-RAW >R TO JSON-RAW  ANS /ANS <OUT JSON>OUT OUT>  R> TO JSON-RAW ;
: WHY! ( -- )   \ the server's own words about an error
  BIG #BIG S" error.message" JSON-PATH 0= IF BIG #BIG S" error" JSON-PATH 0= IF
    BIG #BIG 199 MIN LLM-W PLACE EXIT THEN THEN
  OVER C@ [CHAR] " = IF TEXT>ANS ELSE JSON-VALUE THEN LLM-W 200 PLACE-MAX ;
: UNASK ( -- )  Q-AT TO #HIST ;   \ a question that got no answer goes again
: LLM-ASK ( c-addr u -- c-addr' u' ior )   \ the answer to a question
  LLM-MEMORY ?DUP IF >R 2DROP ANS 0 R> EXIT THEN
  0 LLM-W C!  REQUEST  AUTH
  BIG #BIG S" application/json" LLM-U COUNT S" POST" HTTP-REQUEST
  ?DUP IF NIP UNASK ANS 0 ROT EXIT THEN
  READ-ALL ?DUP IF UNASK ANS 0 ROT EXIT THEN
  HTTP-STATUS 200 300 WITHIN 0= IF WHY! UNASK ANS 0 LLM-REFUSED EXIT THEN
  BIG #BIG OLLAMA? IF S" message.content" ELSE S" choices.0.message.content" THEN JSON-PATH
  0= IF S" The answer had no text in it" LLM-W PLACE UNASK ANS 0 LLM-REFUSED EXIT THEN
  JSON-VALUE 2DUP TEXT>ANS 2>R          \ the text, before BIG is used again
  0 TO #BIG  S\" {\"role\":\"assistant\",\"content\":" B+ B+ [CHAR] } BC+  BIG #BIG KEEP
  2R> 0 ;
: LLM-ERROR$ ( ior -- c-addr u )
  DUP LLM-REFUSED = IF DROP LLM-WHY EXIT THEN  ERROR$ ;
