\ sound.fs -- checks of the sample engine (sound.c), through SOUND-RENDER,
\ which a host build has for this: the notes' pitch and envelopes, a MOD
\ made here in memory (its rows, speed, breaks, volume and end), and WAV
\ and MP3 streams (tests/apps/data/tone.mp3, a 440 Hz tone).
\ From the repository root:   tests/apps/run.sh build/host32/calcforth
\ (SCRATCH names a folder for the WAV file it writes)

REQUIRE apps/lib/require.fs
INCLUDE tests/apps/harness.fs
[UNDEFINED] SCRATCH [IF] CREATE SCRATCH 100 ALLOT  S" /tmp" SCRATCH PLACE [THEN]

\ ---------------------------------------------------------------- measuring
4410 CONSTANT #CHUNK                           \ a tenth of a second at a time
CREATE PCM #CHUNK 4 * ALLOT
: SW@ ( addr -- n )  W@ DUP $8000 AND IF $10000 - THEN ;
VARIABLE CROSSINGS   VARIABLE LAST-SIGN   VARIABLE PEAK   2VARIABLE ENERGY
: TAKE ( frames -- )   \ render that many frames, counting the left channel's crossings
  BEGIN DUP 0> WHILE
    DUP #CHUNK MIN >R  PCM R@ SOUND-RENDER
    R@ 0 ?DO PCM I 4 * + SW@
      DUP ABS PEAK @ MAX PEAK !
      DUP DUP M* ENERGY 2@ D+ ENERGY 2!
      0< DUP LAST-SIGN @ <> IF 1 CROSSINGS +! THEN LAST-SIGN !
    LOOP
    R> -
  REPEAT DROP ;
: RESET ( -- )  0 CROSSINGS !  0 PEAK !  0. ENERGY 2!  0 LAST-SIGN ! ;
: HZ ( frames -- ) ( F: -- hz )   \ the pitch of the next frames
  RESET DUP TAKE  CROSSINGS @ S>F 2E0 F/  S>F 44100E0 F/ F/ ;
: LOUDNESS ( frames -- n )   \ the root mean square of the next frames
  RESET DUP TAKE  ENERGY 2@ D>F S>F F/ FSQRT F>S ;
: SILENT? ( frames -- flag )  RESET TAKE PEAK @ 2 < ;

100 VOLUME

\ ---------------------------------------------------------------- notes

69 100 4 NOTE-ON DUP 0< 0= S" a note gets a voice" CHECK  CONSTANT FLUTE-VOICE
4410 TAKE  44100 HZ 440E0 2E0 S" the flute's A is 440 Hz" CHECK-NEAR
FLUTE-VOICE VOICE-LEVEL 0> S" the voice's level shows" CHECK
NOTES-OFF  22050 TAKE  4410 SILENT? S" released, it falls silent" CHECK
60 100 2 NOTE-ON DROP  2205 TAKE  4410 LOUDNESS  22050 TAKE  4410 LOUDNESS
  OVER - ABS SWAP 10 / < S" the organ holds its note" CHECK
NOTES-OFF 22050 TAKE
60 100 0 NOTE-ON DROP  2205 TAKE  4410 LOUDNESS  88200 TAKE  4410 LOUDNESS
  SWAP 7 10 */ < S" the piano's note dies away" CHECK
NOTES-OFF 22050 TAKE
72 100 6 NOTE-ON DROP  4410 TAKE  22050 HZ 523.25E0 4E0 S" the plucked C is 523 Hz" CHECK-NEAR
NOTES-OFF 44100 TAKE
36 127 8 NOTE-ON DROP  2205 LOUDNESS 0> S" a drum sounds" CHECK  44100 TAKE  4410 SILENT? S" ... and stops" CHECK
\ more notes than voices: the oldest give way
: MANY ( -- flag )  TRUE 20 0 DO 60 I + 80 2 NOTE-ON 0< IF DROP FALSE THEN LOOP ;
MANY S" twenty notes all get a voice" CHECK
NOTES-OFF 44100 TAKE

\ ---------------------------------------------------------------- a MOD
\ Four channels, one sample: 32 bytes of a sine wave, looped. Pattern 0:
\ C-2 at row 0 (259 Hz), C-3 with volume 32 at row 4 (518 Hz), speed 3 at
\ row 8, a break to the next order at row 12. Pattern 1: C-2 at row 0, and
\ a jump back to order 0 at row 2, which ends the song.
1084 2 1024 * + 32 + CONSTANT MOD-SIZE
CREATE MOD-BUF MOD-SIZE ALLOT  MOD-BUF MOD-SIZE ERASE
: NOTE! ( period sample effect param pattern row channel -- )
  4 * SWAP 16 * + SWAP 1024 * + 1084 + MOD-BUF + {: a :}
  a 3 + C!                                        \ the effect's parameter
  SWAP DUP 15 AND 4 LSHIFT ROT OR a 2 + C!        \ the sample's low bits, and the effect
  $F0 AND OVER 8 RSHIFT OR a C!  a 1+ C! ;        \ its high bits and the period's
: BE! ( n addr -- )  OVER 8 RSHIFT OVER C!  1+ C! ;   \ 16 bits, high byte first
: MAKE-MOD ( -- )
  S" test song" MOD-BUF SWAP MOVE
  S" sine" MOD-BUF 20 + SWAP MOVE                 \ sample 1: 16 words, volume 64, all looped
  16 MOD-BUF 42 + BE!  0 MOD-BUF 44 + C!  64 MOD-BUF 45 + C!  0 MOD-BUF 46 + BE!  16 MOD-BUF 48 + BE!
  31 1 DO 1 MOD-BUF 20 + I 30 * + 28 + BE! LOOP   \ the rest: empty, a loop of one word
  MOD-BUF 950 + 2 OVER C!  1+ 0 OVER C!  1+ 0 OVER C!  1+ 1 SWAP C!          \ the orders: 0 1
  S" M.K." MOD-BUF 1080 + SWAP MOVE
  428 1 0 0    0 0 0 NOTE!
  214 1 $C 32  0 4 0 NOTE!
  0 0 $F 3     0 8 0 NOTE!
  0 0 $D 0     0 12 0 NOTE!
  428 1 0 0    1 0 0 NOTE!
  0 0 $B 0     1 2 0 NOTE!
  32 0 DO I S>F 32E0 F/ 2E0 F* PI F* FSIN 100E0 F* F>S MOD-BUF 1084 + 2048 + I + C! LOOP ;
MAKE-MOD
MOD-BUF MOD-SIZE MOD-PLAY 0= S" the MOD starts" CHECK
MOD-INFO 4 = SWAP 2 = AND S" two orders, four channels" CHECK
\ A tick is 882 frames (tempo 125), a row 6 ticks; a row's notes and effects
\ are taken at the first frame of its first tick
882 TAKE  4410 HZ 259E0 6E0 S" C-2 of a 32-byte loop: 259 Hz" CHECK-NEAR
MOD-POSITION 0= SWAP 0= AND S" order 0, row 0 for 6 ticks" CHECK
5292 2* TAKE  2646 LOUDNESS ( row 3 )  2646 TAKE  2646 LOUDNESS ( row 4, at volume 32 )
  SWAP 2/ - ABS 60 < S" C20 halves the volume" CHECK
MOD-POSITION 4 = SWAP 0= AND S" row 4 after 4 rows of 6 ticks" CHECK
2646 HZ 518E0 12E0 S" C-3: 518 Hz" CHECK-NEAR
15876 TAKE  1 TAKE  MOD-POSITION 8 = SWAP 0= AND S" row 8" CHECK
4 2646 * 1- TAKE  1 TAKE  MOD-POSITION 12 = SWAP 0= AND S" speed 3: four rows of 3 ticks" CHECK
2646 TAKE  MOD-POSITION 0= SWAP 1 = AND S" the break: order 1, row 0" CHECK
3 2646 * TAKE  MOD-PLAYING? 0= S" the jump back to order 0 ends the song" CHECK
4410 SILENT? S" ... and it is silent" CHECK
: ROUND-AGAIN ( -- flag )   \ past the jump back: still playing?
  TRUE MOD-LOOP  MOD-BUF MOD-SIZE MOD-PLAY DROP  10 0 DO 26460 TAKE LOOP  MOD-PLAYING? ;
ROUND-AGAIN S" with MOD-LOOP it goes round again" CHECK
MOD-STOP FALSE MOD-LOOP  4410 SILENT? S" MOD-STOP" CHECK
MOD-BUF 100 MOD-PLAY 0< S" too short to be a MOD" CHECK

\ ---------------------------------------------------------------- a WAV file
\ A second of a 1 kHz tone at 22050 Hz, 16-bit mono, written here
CREATE WAV-NAME 120 ALLOT  SCRATCH COUNT WAV-NAME PLACE  S" /tone.wav" WAV-NAME COUNT + SWAP MOVE
  WAV-NAME C@ 9 + WAV-NAME C!
0 VALUE OUT
: W16 ( n -- )  PAD W! PAD 2 OUT WRITE-FILE THROW ;
: W32 ( n -- )  PAD L! PAD 4 OUT WRITE-FILE THROW ;
: WRITE-WAV ( -- )
  WAV-NAME COUNT W/O CREATE-FILE THROW TO OUT
  S" RIFF" OUT WRITE-FILE THROW  22050 2* 36 + W32  S" WAVEfmt " OUT WRITE-FILE THROW
  16 W32 1 W16 1 W16 22050 W32 44100 W32 2 W16 16 W16  S" data" OUT WRITE-FILE THROW  44100 W32
  22050 0 DO I S>F 22050E0 F/ 1000E0 F* 2E0 F* PI F* FSIN 20000E0 F* F>S W16 LOOP
  OUT CLOSE-FILE THROW ;
WRITE-WAV
WAV-NAME COUNT WAV-PLAY 0= S" WAV-PLAY" CHECK
STREAM-INFO DROP 1 = SWAP 22050 = AND S" its rate and channels" CHECK
4410 TAKE  22050 HZ 1000E0 4E0 S" the WAV's 1 kHz, played at 44.1 kHz" CHECK-NEAR
STREAM-TIME 1000 = SWAP 600 - ABS 10 < AND S" STREAM-TIME: 0.6 of 1 s" CHECK
200 STREAM-SEEK  STREAM-TIME DROP 200 = S" STREAM-SEEK" CHECK
44100 TAKE  STREAM-PLAYING? 0= S" the stream ends" CHECK
WAV-NAME COUNT DELETE-FILE DROP
S" no-such-file.wav" WAV-PLAY 0< S" a file that is not there" CHECK
S" tests/apps/harness.fs" WAV-PLAY 0< S" a file that is not a WAV" CHECK

\ ---------------------------------------------------------------- an MP3 file
S" tests/apps/data/tone.mp3" MP3-PLAY 0= S" MP3-PLAY" CHECK
STREAM-INFO 64 = ROT 44100 = ROT 1 = AND AND S" 44.1 kHz mono at 64 kbps" CHECK
STREAM-TIME NIP 520 - ABS 30 < S" about half a second long" CHECK
4410 TAKE  13230 HZ 440E0 4E0 S" the MP3's tone is 440 Hz" CHECK-NEAR
44100 TAKE  STREAM-PLAYING? 0= S" the MP3 ends" CHECK
QUIET  4410 SILENT? S" QUIET" CHECK

\ ---------------------------------------------------------------- a MIDI file
\ tests/apps/data/two-notes.mid: an A (440 Hz), a square wave, for half a
\ second, a drum at 0.5 s, then at 1 s the tempo doubles and an E (659 Hz)
\ plays for a quarter of a second; 1.25 s in all
CREATE MIDI-BUF 512 ALLOT
: LOAD-MIDI ( -- u )
  S" tests/apps/data/two-notes.mid" R/O BIN OPEN-FILE THROW >R
  MIDI-BUF 512 R@ READ-FILE THROW  R> CLOSE-FILE THROW ;
LOAD-MIDI CONSTANT MIDI-SIZE
MIDI-BUF MIDI-SIZE MIDI-PLAY 0= S" MIDI-PLAY" CHECK
MIDI-PLAYING? S" MIDI-PLAYING?" CHECK
MIDI-TIME 1250 = SWAP 0= AND S" MIDI-TIME: 1.25 s long, at the start" CHECK
4410 TAKE  13230 HZ 440E0 2E0 S" the A" CHECK-NEAR
MIDI-TIME DROP 400 - ABS 2 < S" 0.4 s on" CHECK
26460 TAKE  2205 TAKE  6615 HZ 659.26E0 6E0 S" the E, after the tempo changes" CHECK-NEAR
8820 TAKE  MIDI-PLAYING? 0= S" the song ends" CHECK
4410 TAKE  4410 SILENT? S" ... and the note stops" CHECK
MIDI-BUF MIDI-SIZE MIDI-PLAY DROP  1000 MIDI-SEEK  MIDI-TIME DROP 1000 = S" MIDI-SEEK" CHECK
2205 TAKE  6615 HZ 659.26E0 6E0 S" ... plays from there" CHECK-NEAR
TRUE MIDI-LOOP  22050 TAKE  MIDI-PLAYING? S" MIDI-LOOP goes round again" CHECK
FALSE MIDI-LOOP  MIDI-STOP  22050 TAKE  4410 SILENT? S" MIDI-STOP" CHECK
MIDI-BUF 10 MIDI-PLAY 0< S" too short to be a MIDI file" CHECK
\ VOICE-NOTE: the note a voice holds
60 100 0 NOTE-ON DUP VOICE-NOTE 60 = S" VOICE-NOTE" CHECK
DUP NOTE-OFF  441 TAKE  VOICE-NOTE -1 = S" ... none once it is let go" CHECK
NOTES-OFF 22050 TAKE

\ ---------------------------------------------------------------- summary

CR .( sound checks: ) #PASSED @ . .( passed, ) #FAILED @ . .( failed) CR
DEPTH 0= FDEPTH 0= AND 0= [IF] .( FAIL: stacks not empty ) .S F.S CR [THEN]
