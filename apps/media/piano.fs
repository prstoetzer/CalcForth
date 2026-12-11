\ piano.fs -- Piano: play the PicoCalc's keyboard as a musical keyboard,
\ on CalcForth's eight instruments or its drums; record what you play,
\ play it back, and keep it as a MIDI file.
\ The Media tile of the menu, or  INCLUDE apps/media/piano.fs  then  PIANO
\ The bottom row of letters (Z S X D C V G B H N J M , L . ; /) plays
\ from C to the E an octave and a third above, with the black notes on the
\ row above (S D G H J, L ;); the top row (Q 2 W 3 E R 5 T 6 Y 7 U I 9 O 0
\ P) plays the same an octave higher. Notes sound while their keys are
\ held. Left and Right choose the instrument, Up and Down the octave, PgUp
\ and PgDn how hard the keys are struck; Space holds the notes on, like a
\ piano's sustain pedal, until it is pressed again. Enter starts and stops
\ recording, Tab plays the recording back, F2 saves it as a MIDI file and
\ F3 opens one; F4 starts a metronome, F5 and F6 make it slower or faster.
\ F1 help, Esc leaves.

REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/browse.fs
DECIMAL

\ ---------------------------------------------------------------- the keys
\ 34 keys: 17 on the bottom row (semitones 0-16 from the C), 17 on the top
\ row (semitones 12-28)
: KEYMAP ( -- c-addr u )  S" zsxdcvgbhnjm,l.;/q2w3er5t6y7ui9o0p" ;
34 CONSTANT #KEYS
: KEY-CHAR ( k -- char )  KEYMAP DROP + C@ ;
: SEMITONE ( k -- s )  DUP 17 < IF EXIT THEN 5 - ;
: KEY# ( char -- k | -1 )   \ which of the 34, either case
  DUP [CHAR] A [CHAR] Z 1+ WITHIN IF 32 + THEN
  #KEYS 0 DO DUP I KEY-CHAR = IF DROP I UNLOOP EXIT THEN LOOP DROP -1 ;

0 VALUE INST   3 VALUE OCTAVE   100 VALUE LOUD   0 VALUE SUSTAIN
: BASE ( -- note )  INST 8 = IF 36 ELSE OCTAVE 1+ 12 * THEN ;   \ the drums sit at C2
: INST$ ( i -- c-addr u )
  CASE 0 OF S" Piano" ENDOF 1 OF S" Electric piano" ENDOF 2 OF S" Organ" ENDOF
    3 OF S" Strings" ENDOF 4 OF S" Flute" ENDOF 5 OF S" Square wave" ENDOF
    6 OF S" Plucked string" ENDOF 7 OF S" Marimba" ENDOF S" Drums" ROT ENDCASE ;
CREATE GM-PROGRAMS 0 C, 4 C, 16 C, 48 C, 73 C, 80 C, 24 C, 12 C,   \ General MIDI's numbers for them

\ What each key is doing: its voice (-1 when silent), note, instrument and
\ when it last came from the keyboard
CREATE K-VOICE #KEYS CELLS ALLOT   CREATE K-NOTE #KEYS CELLS ALLOT
CREATE K-INST #KEYS CELLS ALLOT    CREATE K-TIME #KEYS CELLS ALLOT
: K@ ( k table -- x )  SWAP CELLS + @ ;
: K! ( x k table -- )  SWAP CELLS + ! ;
0 VALUE DOWN-WORKS   \ the keyboard says when keys are let go (the host's does not)
\ Notes the pedal holds after their keys were let go: voice, note, instrument
16 CONSTANT #HELD   CREATE HELD #HELD 3 * CELLS ALLOT   0 VALUE #HOLDING

\ ---------------------------------------------------------------- recording, as a MIDI file
8192 CONSTANT /REC   CREATE REC-BUF /REC ALLOT   0 VALUE REC-LEN
0 VALUE RECORDING   0 VALUE REC-LAST   0 VALUE REC-START   0 VALUE REC-MS   0 VALUE #REC-NOTES
: REC-C, ( c -- )  REC-LEN /REC < IF REC-BUF REC-LEN + C!  REC-LEN 1+ TO REC-LEN ELSE DROP THEN ;
: REC-S, ( c-addr u -- )  0 ?DO DUP I + C@ REC-C, LOOP DROP ;
: REC-VLQ, ( u -- )   \ a MIDI variable-length number
  $0FFFFFFF MIN {: u :}
  u 21 RSHIFT IF u 21 RSHIFT 127 AND 128 OR REC-C, THEN
  u 14 RSHIFT IF u 14 RSHIFT 127 AND 128 OR REC-C, THEN
  u 7 RSHIFT IF u 7 RSHIFT 127 AND 128 OR REC-C, THEN
  u 127 AND REC-C, ;
: BE4! ( u addr -- )  >R  DUP 24 RSHIFT R@ C!  DUP 16 RSHIFT R@ 1+ C!  DUP 8 RSHIFT R@ 2 + C!  R> 3 + C! ;
: REC-END ( -- )   \ the end of the track, and its length
  RECORDING 0= IF EXIT THEN  FALSE TO RECORDING
  TICKS REC-LAST - 0 MAX REC-VLQ,  $FF REC-C, $2F REC-C, 0 REC-C,
  REC-LEN 22 - REC-BUF 18 + BE4!  TICKS REC-START - TO REC-MS ;
: CHANNEL ( inst -- ch )  8 = IF 9 ELSE 0 THEN ;
: REC-EVENT ( status a b n -- )   \ an event with 1 or 2 bytes of data, timed in ms
  RECORDING 0= IF 2DROP 2DROP EXIT THEN
  REC-LEN /REC 16 - > IF 2DROP 2DROP REC-END EXIT THEN
  {: st a b n :}
  TICKS DUP REC-LAST - 0 MAX REC-VLQ, TO REC-LAST
  st REC-C,  a REC-C,  n 2 = IF b REC-C, THEN ;
: REC-PROGRAM ( -- )   \ the instrument, for the notes to come
  INST 8 = IF EXIT THEN  $C0 GM-PROGRAMS INST + C@ 0 1 REC-EVENT ;
: REC-BEGIN ( -- )
  0 TO REC-LEN  0 TO #REC-NOTES
  S" MThd" REC-S,  0 REC-C, 0 REC-C, 0 REC-C, 6 REC-C,  0 REC-C, 0 REC-C,  0 REC-C, 1 REC-C,
  1 REC-C, $F4 REC-C,                          \ 500 ticks a beat
  S" MTrk" REC-S,  0 REC-C, 0 REC-C, 0 REC-C, 0 REC-C,
  0 REC-C, $FF REC-C, $51 REC-C, 3 REC-C, $07 REC-C, $A1 REC-C, $20 REC-C,   \ 120 a minute: a tick is 1 ms
  TICKS DUP TO REC-LAST TO REC-START  TRUE TO RECORDING  REC-PROGRAM ;

\ ---------------------------------------------------------------- playing notes
: NOTE-START ( k -- )   \ key k went down
  DUP K-VOICE K@ 0< 0= IF TICKS SWAP K-TIME K! EXIT THEN   \ already sounding: a repeat
  DUP SEMITONE BASE + 127 MIN {: k n :}
  n LOUD INST NOTE-ON  k K-VOICE K!  n k K-NOTE K!  INST k K-INST K!  TICKS k K-TIME K!
  $90 INST CHANNEL + n LOUD 2 REC-EVENT  #REC-NOTES 1+ TO #REC-NOTES ;
: NOTE-STOP ( voice note inst -- )
  >R OVER NOTE-OFF  $80 R> CHANNEL + SWAP 64 2 REC-EVENT  DROP ;
: LET-GO ( k -- )   \ key k was let go: the note ends, or the pedal holds it
  DUP K-VOICE K@ OVER K-NOTE K@ 2 PICK K-INST K@ {: k v n i :}
  -1 k K-VOICE K!
  SUSTAIN #HOLDING #HELD < AND IF
    v #HOLDING 3 * CELLS HELD + !  n #HOLDING 3 * 1+ CELLS HELD + !  i #HOLDING 3 * 2 + CELLS HELD + !
    #HOLDING 1+ TO #HOLDING EXIT THEN
  v n i NOTE-STOP ;
: PEDAL-UP ( -- )   \ the notes the pedal held end
  #HOLDING 0 ?DO I 3 * CELLS HELD + DUP @ OVER CELL+ @ ROT 2 CELLS + @ NOTE-STOP LOOP
  0 TO #HOLDING ;
: HELD-DOWN? ( k -- flag )   \ is its key still down?
  KEY-CHAR DUP KEY-DOWN? SWAP DUP [CHAR] a [CHAR] z 1+ WITHIN IF 32 - KEY-DOWN? OR ELSE DROP THEN
  DUP IF TRUE TO DOWN-WORKS THEN ;
: LET-GOES ( -- )   \ the keys that have come up
  #KEYS 0 DO I K-VOICE K@ 0< 0= IF
    I HELD-DOWN? 0= IF
      DOWN-WORKS IF I LET-GO ELSE TICKS I K-TIME K@ - 300 > IF I LET-GO THEN THEN
    THEN THEN LOOP ;
: ALL-OFF ( -- )
  #KEYS 0 DO I K-VOICE K@ 0< 0= IF I LET-GO THEN LOOP  PEDAL-UP  NOTES-OFF ;

\ ---------------------------------------------------------------- the keyboard on the screen
7 CONSTANT KX   18 CONSTANT KW   58 CONSTANT KY   128 CONSTANT KH   11 CONSTANT BW   78 CONSTANT BH
CREATE WHERE-IN-OCTAVE 0 C, 101 C, 1 C, 102 C, 2 C, 3 C, 104 C, 4 C, 105 C, 5 C, 106 C, 6 C,
: KEY-AT ( s -- x black? )   \ a semitone's key: its left edge, and whether it is black
  12 /MOD SWAP WHERE-IN-OCTAVE + C@ DUP 100 < IF SWAP 7 * + KW * KX + FALSE EXIT THEN
  100 - SWAP 7 * + KW * KX + BW 2/ - TRUE ;
: LABEL-OF ( s row -- c-addr u )   \ the PicoCalc key that plays semitone s on a row (0 bottom, 1 top)
  IF 12 - DUP 0 17 WITHIN IF 17 + ELSE DROP -1 THEN ELSE DUP 17 < 0= IF DROP -1 THEN THEN
  DUP 0< IF DROP S" " EXIT THEN  KEY-CHAR >UPPER PAD C! PAD 1 ;
: KEY-LABELS ( s x y color -- )   \ the letters on a key, the bottom row's lowest
  {: s x y c :}
  c COLOR  x y s 0 LABEL-OF GTEXT  x y 14 - s 1 LABEL-OF GTEXT ;
0 VALUE LIT                       \ the semitones lit, as bits
: LIT? ( s -- flag )  1 SWAP LSHIFT LIT AND 0<> ;
: BLACK-KEY ( s -- )
  DUP KEY-AT DROP {: s x :}
  s LIT? IF CYAN ELSE BLACK THEN COLOR  x KY BW BH FILL-RECT
  DARK-GRAY COLOR  x KY BW BH RECT
  s x 3 + KY BH + 16 - s LIT? IF BLACK ELSE LIGHT-GRAY THEN KEY-LABELS ;
: WHITE-KEY ( s -- )   \ and the black keys either side, which lie over it
  DUP KEY-AT DROP {: s x :}
  s LIT? IF YELLOW ELSE WHITE THEN COLOR  x KY KW 1- KH FILL-RECT
  s x 6 + KY KH + 16 - GRAY KEY-LABELS
  s 1- 0 29 WITHIN IF s 1- KEY-AT NIP IF s 1- BLACK-KEY THEN THEN
  s 1+ 29 < IF s 1+ KEY-AT NIP IF s 1+ BLACK-KEY THEN THEN ;
: DRAW-KEY ( s -- )  DUP KEY-AT NIP IF BLACK-KEY ELSE WHITE-KEY THEN ;
: DRAW-KEYBOARD ( -- )
  BLACK COLOR  0 KY 2 - 320 KH 4 + FILL-RECT
  29 0 DO I KEY-AT NIP 0= IF I WHITE-KEY THEN LOOP
  BLACK COLOR  0 KY KH + 2 + 320 12 FILL-RECT
  INST 8 = IF EXIT THEN
  3 0 DO  I 12 * KEY-AT DROP 3 +  KY KH + 3 +
    <$ S" C" $+ OCTAVE I + N>$ $+ $> LIGHT-GRAY COLOR GTEXT LOOP ;
: HELD-NOW ( -- bits )   \ the semitones that voices are holding
  0  15 0 DO I VOICE-NOTE BASE - DUP 0 29 WITHIN IF 1 SWAP LSHIFT OR ELSE DROP THEN LOOP ;
: SHOW-LIT ( -- )   \ light the keys that sound
  HELD-NOW LIT {: now was :}
  now was = IF EXIT THEN  now TO LIT
  29 0 DO now was XOR 1 I LSHIFT AND IF I DRAW-KEY THEN LOOP ;

\ ---------------------------------------------------------------- the rest of the screen
0 VALUE METRO   120 VALUE TEMPO   0 VALUE NEXT-BEAT   0 VALUE PLAYING-BACK
CREATE NOTE$ 50 ALLOT   0 NOTE$ C!   0 VALUE NOTE-AT
: SAY ( c-addr u -- )  NOTE$ 50 PLACE-MAX  TICKS TO NOTE-AT ;
: TIME$ ( ms -- c-addr u )  1000 / 60 /MOD <$ N>$ $+ [CHAR] : $C+ 2 N>$0 $+ $> ;
: DRAW-SETTINGS ( -- )
  BLACK TEXT-BG !  YELLOW COLOR  0 2 INST INST$ 16 AT-FIELD
  WHITE COLOR  16 2 <$ INST 8 = IF S" drums from C2" $+ ELSE S" octave " $+ OCTAVE N>$ $+ THEN $> 15 AT-FIELD
  31 2 <$ S" loudness " $+ LOUD N>$ $+ $> 13 AT-FIELD
  SUSTAIN IF CYAN COLOR S" sustain" ELSE S" " THEN 44 2 2SWAP 9 AT-FIELD
  METRO IF LIGHT-GRAY COLOR 0 3 <$ S" Metronome: " $+ TEMPO N>$ $+ S"  beats a minute" $+ $> 53 AT-FIELD
  ELSE 0 3 S" " 53 AT-FIELD THEN ;
: DRAW-RECORDING ( -- )
  BLACK TEXT-BG !
  RECORDING IF RED COLOR 0 18 <$ S" Recording  " $+ TICKS REC-START - TIME$ $+
    S"    " $+ #REC-NOTES N>$ $+ S"  notes" $+ $> 53 AT-FIELD
    LIGHT-GRAY COLOR 0 19 S" Enter stops recording." 53 AT-FIELD EXIT THEN
  PLAYING-BACK IF GREEN COLOR 0 18 <$ S" Playing back  " $+ MIDI-TIME SWAP TIME$ $+ S"  of " $+ TIME$ $+ $>
    53 AT-FIELD  LIGHT-GRAY COLOR 0 19 S" Tab stops it." 53 AT-FIELD EXIT THEN
  REC-LEN IF WHITE COLOR 0 18 <$ S" A recording of " $+ REC-MS TIME$ $+ $> 53 AT-FIELD
    LIGHT-GRAY COLOR 0 19 S" Tab plays it back, F2 saves it, Enter records anew." 53 AT-FIELD EXIT THEN
  LIGHT-GRAY COLOR 0 18 S" Enter records what you play." 53 AT-FIELD  0 19 S" " 53 AT-FIELD ;
: DRAW-NOTE ( -- )
  BLACK TEXT-BG ! ORANGE COLOR 0 21 NOTE$ COUNT 53 AT-FIELD ;
: DRAW-ALL ( -- )
  BLACK FILL-SCREEN  S" Piano" TITLE-BAR
  DRAW-SETTINGS  DRAW-KEYBOARD  DRAW-RECORDING  DRAW-NOTE
  BLACK TEXT-BG ! GRAY COLOR
  0 23 S" Space sustain  Enter record  Tab play back  F2 F3" 53 AT-FIELD
  S" Z-/ Q-P play  arrows sound, octave  F1 help  Esc" KEY-BAR ;

: HELP ( -- )
  S" Piano: keys" TEXT-PAGE
  S" Z S X D C V G B H N J M , L . ; /   C up to E" PAGE-LINE
  S" Q 2 W 3 E R 5 T 6 Y 7 U I 9 O 0 P   an octave higher" PAGE-LINE
  S" (the letters on the keys on the screen)" PAGE-LINE
  S" " PAGE-LINE
  S" Left Right   the instrument: piano, electric piano," PAGE-LINE
  S"              organ, strings, flute, square wave," PAGE-LINE
  S"              plucked string, marimba, drums" PAGE-LINE
  S" Up Down      octave       PgUp PgDn  loudness" PAGE-LINE
  S" Space        the sustain pedal, down or up" PAGE-LINE
  S" Enter        record, or stop recording" PAGE-LINE
  S" Tab          play the recording back, or stop" PAGE-LINE
  S" F2           save the recording as a MIDI file" PAGE-LINE
  S" F3           open a MIDI file (up to 8 KB) to play" PAGE-LINE
  S" F4           metronome on or off; F5 F6 its speed" PAGE-LINE
  S" Esc          leave" PAGE-LINE
  S" " PAGE-LINE
  S" The drums: C2 kick, D2 snare, F#2 closed and A#2 open" PAGE-LINE
  S" hi-hat, C#3 crash cymbal, toms on F2 G2 A2 B2 C3 D3." PAGE-LINE
  WAIT-PAGE ;

\ ---------------------------------------------------------------- recordings
CREATE FILE-NAME 120 ALLOT
: SAVE ( -- )
  REC-LEN 0= RECORDING OR IF S" Nothing recorded yet" SAY EXIT THEN
  S" Save the recording as (a MIDI file):" FILE-NAME COUNT 118 ASK-EDIT 0= IF 2DROP EXIT THEN
  TRIM DUP 0= IF 2DROP EXIT THEN  2DUP FILE-NAME 120 PLACE-MAX
  W/O BIN CREATE-FILE IF DROP S" Could not make the file" SAY EXIT THEN {: f :}
  REC-BUF REC-LEN f WRITE-FILE  f CLOSE-FILE OR
  IF S" Could not write it all" ELSE S" Saved" THEN SAY ;
: OPEN ( -- )
  MIDI-STOP FALSE TO PLAYING-BACK  REC-END
  S" Piano: open a MIDI file" S" /music" S" MID MIDI" BROWSE 0= IF 2DROP EXIT THEN
  2DUP FILE-NAME 120 PLACE-MAX
  R/O BIN OPEN-FILE IF DROP S" Could not open it" SAY EXIT THEN {: f :}
  f FILE-SIZE DROP D>S /REC > IF f CLOSE-FILE DROP S" Too long for the piano: Music plays it" SAY EXIT THEN
  REC-BUF /REC f READ-FILE IF DROP 0 THEN TO REC-LEN  f CLOSE-FILE DROP
  REC-BUF REC-LEN MIDI-PLAY IF 0 TO REC-LEN S" Not a MIDI file this can play" SAY EXIT THEN
  MIDI-TIME NIP TO REC-MS  TRUE TO PLAYING-BACK ;
: PLAY-BACK ( -- )
  PLAYING-BACK IF MIDI-STOP FALSE TO PLAYING-BACK EXIT THEN
  RECORDING IF REC-END THEN
  REC-LEN 0= IF S" Nothing recorded yet: Enter records" SAY EXIT THEN
  ALL-OFF  REC-BUF REC-LEN MIDI-PLAY IF S" It would not play" SAY EXIT THEN
  TRUE TO PLAYING-BACK ;
: RECORD ( -- )
  RECORDING IF REC-END S" Recorded" SAY EXIT THEN
  PLAYING-BACK IF MIDI-STOP FALSE TO PLAYING-BACK THEN
  REC-BEGIN ;

\ ---------------------------------------------------------------- choosing
: NEW-INST ( n -- )   \ another instrument
  ALL-OFF  INST + 9 + 9 MOD TO INST  REC-PROGRAM  0 TO LIT  DRAW-ALL ;
: NEW-OCTAVE ( n -- )  ALL-OFF  OCTAVE + 1 MAX 6 MIN TO OCTAVE  0 TO LIT  DRAW-ALL ;
: LOUDER ( n -- )  LOUD + 10 MAX 127 MIN TO LOUD  DRAW-SETTINGS ;
: PEDAL ( -- )  SUSTAIN 0= TO SUSTAIN  SUSTAIN 0= IF PEDAL-UP THEN  DRAW-SETTINGS ;
: METRONOME ( -- )  METRO 0= TO METRO  TICKS TO NEXT-BEAT  DRAW-SETTINGS ;
: TICK-METRONOME ( -- )
  METRO 0= IF EXIT THEN
  TICKS NEXT-BEAT - 0< IF EXIT THEN
  37 90 8 NOTE-ON DROP  NEXT-BEAT 60000 TEMPO / + TO NEXT-BEAT
  TICKS NEXT-BEAT - 0> IF TICKS TO NEXT-BEAT THEN ;
: PIANO-KEY ( key -- done? )
  DUP KEY# DUP 0< 0= IF NIP NOTE-START FALSE EXIT THEN DROP
  CASE
    K-LEFT OF -1 NEW-INST FALSE ENDOF
    K-RIGHT OF 1 NEW-INST FALSE ENDOF
    K-UP OF 1 NEW-OCTAVE FALSE ENDOF
    K-DOWN OF -1 NEW-OCTAVE FALSE ENDOF
    K-PRIOR OF 10 LOUDER FALSE ENDOF
    K-NEXT OF -10 LOUDER FALSE ENDOF
    BL OF PEDAL FALSE ENDOF
    K-ENTER OF RECORD DRAW-RECORDING FALSE ENDOF
    K-TAB OF PLAY-BACK DRAW-RECORDING FALSE ENDOF
    K-F1 OF ALL-OFF HELP DRAW-ALL FALSE ENDOF
    K-F2 OF ALL-OFF SAVE DRAW-ALL FALSE ENDOF
    K-F3 OF ALL-OFF OPEN DRAW-ALL FALSE ENDOF
    K-F4 OF METRONOME FALSE ENDOF
    K-F5 OF TEMPO 5 - 30 MAX TO TEMPO DRAW-SETTINGS FALSE ENDOF
    K-F6 OF TEMPO 5 + 240 MIN TO TEMPO DRAW-SETTINGS FALSE ENDOF
    K-ESC OF TRUE ENDOF
    FALSE SWAP
  ENDCASE ;
0 VALUE SHOWN-AT
: PIANO ( -- )
  APP-SCREEN  #KEYS 0 DO -1 I K-VOICE K! LOOP  0 TO #HOLDING  0 TO LIT
  S" /music/piano.mid" FILE-NAME PLACE
  DRAW-ALL
  BEGIN
    INKEY ?DUP IF PIANO-KEY IF ALL-OFF REC-END MIDI-STOP QUIET END-APP-SCREEN EXIT THEN THEN
    LET-GOES  SHOW-LIT  TICK-METRONOME
    PLAYING-BACK IF MIDI-PLAYING? 0= IF FALSE TO PLAYING-BACK DRAW-RECORDING THEN THEN
    TICKS SHOWN-AT - 250 > IF TICKS TO SHOWN-AT
      RECORDING PLAYING-BACK OR IF DRAW-RECORDING THEN
      NOTE$ C@ IF TICKS NOTE-AT - 3000 > IF 0 NOTE$ C! THEN DRAW-NOTE THEN
    THEN
    5 MS
  AGAIN ;
