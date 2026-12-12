\ chat.fs -- AI chat: talk with a large language model, on a computer of
\ your own (Ollama, LM Studio, llama.cpp) or a service (OpenAI, Groq,
\ OpenRouter), over Wi-Fi. A Pico 2 W.
\ The AI chat entry of the Internet menu, or  INCLUDE apps/net/chat.fs  then  CHAT
\ Keys: Enter asks a question; C starts a new conversation; O sets the
\ server, the model, the key and what the model is told first; the arrows,
\ PgUp and PgDn go through the conversation; Esc ends.
\ The settings are kept in apps/net/chat.cfg (the key too, as it is typed:
\ the card is the PicoCalc's own, but keep that in mind).

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/view.fs
REQUIRE apps/lib/llm.fs
DECIMAL

: CHAT-CFG$ ( -- c-addr u )  S" apps/net/chat.cfg" ;
16000 CONSTANT /TALK   0 VALUE TALK   0 VALUE #TALK   0 VALUE ACTION
CREATE CL 420 ALLOT
: T+ ( c-addr u -- )   \ onto the conversation; its first half goes when it is full
  DUP #TALK + /TALK > IF
    TALK /TALK 2/ + TALK #TALK /TALK 2/ - 0 MAX MOVE  #TALK /TALK 2/ - 0 MAX TO #TALK THEN
  /TALK #TALK - MIN 0 MAX  DUP >R TALK #TALK + SWAP MOVE  R> #TALK + TO #TALK ;
: TC+ ( char -- )  CL C! CL 1 T+ ;

\ ---------------------------------------------------------------- the settings
: CFG-LINE ( fid -- c-addr u flag )  >R CL 418 R> READ-LINE IF 2DROP CL 0 FALSE EXIT THEN  CL -ROT ;
: LOAD-CHAT ( -- )   \ four lines: the URL, the model, the key, what the model is told first
  CHAT-CFG$ R/O OPEN-FILE IF DROP EXIT THEN {: f :}
  f CFG-LINE IF LLM-URL ELSE 2DROP THEN   f CFG-LINE IF LLM-MODEL ELSE 2DROP THEN
  f CFG-LINE IF LLM-KEY ELSE 2DROP THEN   f CFG-LINE IF LLM-SYSTEM ELSE 2DROP THEN
  f CLOSE-FILE DROP ;
: SAVE-CHAT ( -- )
  CHAT-CFG$ W/O CREATE-FILE IF DROP EXIT THEN {: f :}
  LLM-U COUNT f WRITE-LINE DROP  LLM-M COUNT f WRITE-LINE DROP
  LLM-K COUNT f WRITE-LINE DROP  LLM-S COUNT f WRITE-LINE DROP  f CLOSE-FILE DROP ;
: SETUP ( -- )
  S" The server's chat URL (Ollama: http://computer:11434/api/chat)" LLM-U COUNT 199 ASK-EDIT
  IF TRIM LLM-URL ELSE 2DROP EXIT THEN
  S" The model (llama3.2, gpt-4o-mini, ...)" LLM-M COUNT 79 ASK-EDIT IF TRIM LLM-MODEL ELSE 2DROP THEN
  S" The API key (none for Ollama)" LLM-K COUNT 199 ASK-EDIT IF TRIM LLM-KEY ELSE 2DROP THEN
  S" What the model is told first (or nothing)" LLM-S COUNT 399 ASK-EDIT IF LLM-SYSTEM ELSE 2DROP THEN
  SAVE-CHAT ;

\ ---------------------------------------------------------------- talking
: ASK ( -- )
  S" Your question" 0 0 400 ASK-EDIT 0= IF 2DROP EXIT THEN
  TRIM DUP 0= IF 2DROP EXIT THEN
  2DUP 1 TC+ S" You: " T+ T+ 10 TC+
  S" Asking the model..." NOTE-BAR
  LLM-ASK ?DUP IF >R 2DROP S" (No answer: " T+ R> LLM-ERROR$ T+ S" )" T+
  ELSE T+ THEN  10 TC+ 10 TC+ ;
: CHAT-KEY ( key -- flag )   \ the view's keys of our own
  DUP K-ENTER = IF DROP 1 TO ACTION TRUE EXIT THEN
  >UPPER DUP [CHAR] O = IF DROP 2 TO ACTION TRUE EXIT THEN
  [CHAR] C = IF 3 TO ACTION TRUE EXIT THEN  FALSE ;
: CHAT-BAR ( -- )  S" Enter asks, C new talk, O settings, arrows, Esc" KEY-BAR ;
: INTRO ( -- )
  S" Ask a question with Enter. The model sees the whole conversation, so you can ask about its answers. " T+
  S" O sets the server and the model: Ollama on a computer of yours, or a service's URL ending /chat/completions with its key." T+
  10 TC+ 10 TC+ ;
: SHOW-TALK ( -- )   \ the conversation, at its end
  S" AI chat: " CL PLACE LLM-M COUNT CL +PLACE  CL COUNT VTITLE 54 PLACE-MAX
  TALK #TALK TO VSIZE TO VBASE  0 TO VFID
  VINDEX  VMAX VGO  VLOOP  VFREE ;
: CHAT ( -- )
  APP-SCREEN  LOAD-CHAT
  /TALK ALLOCATE IF DROP END-APP-SCREEN EXIT THEN TO TALK  0 TO #TALK
  ['] CHAT-KEY TO VIEW-KEYS  ['] CHAT-BAR TO VIEW-BAR
  LLM-U C@ 0= IF BLACK FILL-SCREEN S" AI chat" TITLE-BAR SETUP THEN
  INTRO
  BEGIN
    0 TO ACTION  SHOW-TALK
    ACTION CASE
      1 OF ASK ENDOF
      2 OF SETUP ENDOF
      3 OF LLM-FORGET 0 TO #TALK S" (A new conversation.)" T+ 10 TC+ 10 TC+ ENDOF
      0 TO VIEW-KEYS 0 TO VIEW-BAR  TALK FREE DROP 0 TO TALK  LLM-FREE  END-APP-SCREEN  DROP EXIT
    ENDCASE
  AGAIN ;
