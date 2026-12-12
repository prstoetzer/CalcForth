\ tracker.fs -- checks of the tracker (apps/media/tracker.fs): a new song
\ and its sounds, notes and effects typed in, the song's list and new
\ patterns, WAV files as samples, and a song saved, opened again and
\ played by the MOD player.
\ From the repository root:   build/host32/calcforth -q tests/apps/tracker.fs

REQUIRE apps/lib/require.fs
INCLUDE tests/apps/harness.fs
INCLUDE apps/media/tracker.fs
DECIMAL

NEW-SONG S" a new song" CHECK
NPAT 1 = SONG-LEN 1 = AND S" one pattern, one place" CHECK
1 SMP-NAME S" square" COMPARE 0= 9 SMP-NAME S" hi-hat" COMPARE 0= AND 10 SMP-LEN 0= AND S" nine sounds" CHECK
SIZE 1084 1024 + 160 + 2048 + 2000 + 1600 + 600 + = S" its size" CHECK
1 LOOPED? 7 LOOPED? 0= AND S" the waves loop, the drums do not" CHECK
SONG 1080 + 4 S" M.K." COMPARE 0= 127 ORDER C@ 0= AND S" the tag, and the last pattern pinned" CHECK

428 NOTE$ S" C-2" COMPARE 0= 113 NOTE$ S" B-3" COMPARE 0= AND 856 NOTE$ S" C-1" COMPARE 0= AND
0 NOTE$ S" ---" COMPARE 0= AND 430 NOTE-OF 12 = AND S" notes" CHECK

\ typing in a pattern
: KEYS ( c-addr u -- )  BOUNDS ?DO I C@ EDIT-KEY DROP LOOP ;
: CELL@0 ( row ch -- period sample effect param )  0 -ROT CELL CELL@ ;
2 TO OCTAVE  1 TO CUR-SMP  1 TO STEP  0 TO CUR-ROW  0 TO CUR-CH  0 TO CUR-COL
S" zq" KEYS
0 0 CELL@0 0 = SWAP 0 = AND SWAP 1 = AND SWAP 428 = AND S" Z is C-2 with sample 1" CHECK
1 0 CELL@0 2DROP 1 = SWAP 214 = AND S" Q is C-3" CHECK
CUR-ROW 2 = S" the cursor steps down" CHECK
0 TO CUR-ROW  K-RIGHT EDIT-KEY DROP K-RIGHT EDIT-KEY DROP K-RIGHT EDIT-KEY DROP
CUR-COL 3 = S" right to the effect" CHECK
S" c20" KEYS
0 0 CELL@0 32 = SWAP 12 = AND SWAP 1 = AND SWAP 428 = AND S" C20: volume 32" CHECK
CUR-ROW 1 = CUR-COL 3 = AND S" down after the third digit" CHECK
1 TO CUR-COL  S" 0a" KEYS  1 0 CELL@0 2DROP NIP 10 = S" a sample number typed in hex" CHECK
1 TO CUR-COL  S" ff" KEYS  2 0 CELL@0 2DROP NIP 31 = S" no sample past 31" CHECK
$CLEAR 0 0 0 CELL CELL$ $@ S" C-2 01 C20" COMPARE 0= S" a cell as text" CHECK
0 TO CUR-ROW 0 TO CUR-COL  K-DELETE EDIT-KEY DROP
0 0 CELL@0 32 = SWAP 12 = AND SWAP 0= AND SWAP 0= AND S" Del clears the note, not the effect" CHECK
3 TO OCTAVE  0 TO CUR-ROW  S" i" KEYS  0 0 CELL@0 2DROP DROP 0= S" no note above B-3" CHECK
CHAR - EDIT-KEY DROP  OCTAVE 2 = S" - lowers the octave" CHECK
K-TAB EDIT-KEY DROP  CUR-CH 1 = CUR-COL 0= AND S" Tab: the next channel" CHECK
0 TO CUR-CH

\ the song's list and patterns
CREATE KEEP-1 32 ALLOT   1 SMP-DATA KEEP-1 32 MOVE
SIZE 0 1 SET-PAT  NPAT 2 = 0 ORDER C@ 1 = AND 127 ORDER C@ 1 = AND SIZE ROT 1024 + = AND S" a new pattern" CHECK
1 SMP-DATA 32 KEEP-1 32 COMPARE 0= S" the samples moved with it" CHECK
0 K-INSERT SONG-KEY DROP  SONG-LEN 2 = 1 ORDER C@ 1 = AND S" Ins adds a place" CHECK
1 0 SET-PAT  1 ORDER C@ 0= NPAT 2 = AND S" the second place plays pattern 0" CHECK
0 CHAR - SONG-KEY DROP  0 ORDER C@ 0= NPAT 2 = AND S" pattern 1 kept when no place plays it" CHECK
0 1 SET-PAT
0 GO-POS  CUR-PAT 1 = S" place 1 is pattern 1" CHECK
1 GO-POS  CUR-PAT 0= S" place 2 is pattern 0" CHECK

\ WAV files as samples
10 S" tests/apps/data/ramp16.wav" WAV>SAMPLE 0= 10 SMP-LEN 500 = AND S" a 16-bit WAV, every other frame" CHECK
10 SMP-DATA C@ 128 = 10 SMP-DATA 499 + C@ 127 = AND S" ... from -128 to 127" CHECK
11 S" tests/apps/data/ramp8.wav" WAV>SAMPLE 0= 11 SMP-LEN 300 = AND S" an 8-bit stereo WAV" CHECK
11 SMP-DATA C@ 128 = 11 SMP-DATA 299 + C@ 127 = AND S" ... its left channel" CHECK
12 S" tests/apps/data/words.txt" WAV>SAMPLE NOT-A-MOD = S" a text file is not a WAV" CHECK
1 SMP-DATA 32 KEEP-1 32 COMPARE 0= S" the first sample is as it was" CHECK

\ saved, opened again, played
SIZE CONSTANT SAVED-SIZE
CREATE COPY 16000 ALLOT   SONG COPY SAVED-SIZE MOVE
S" build/tracker-test.mod" SAVE-SONG 0= CHANGED 0= AND S" saved" CHECK
DROP-SONG
S" build/tracker-test.mod" OPEN-SONG 0= S" opened" CHECK
SIZE SAVED-SIZE = SONG SIZE COPY SAVED-SIZE COMPARE 0= AND NPAT 2 = AND S" the same song" CHECK
SONG-PATH COUNT S" build/tracker-test.mod" COMPARE 0= S" its name kept" CHECK
SONG SIZE MOD-PLAY 0= S" the MOD player takes it" CHECK
MOD-INFO 4 = SWAP 2 = AND MOD-SAMPLES 31 = AND S" two places, four channels, 31 samples" CHECK
1 0 0 MOD-CELL $00000C20 = 1 1 0 MOD-CELL $00D6A000 = AND S" the player sees the notes" CHECK
MOD-STOP
PLAY-PATTERN SONG-LEN 1 = PLAYING 1 = AND S" a pattern plays alone" CHECK
STOP SONG-LEN 2 = 0 ORDER C@ 1 = AND PLAYING 0= AND S" ... and the list is back" CHECK
S" tests/apps/data/words.txt" OPEN-SONG NOT-A-MOD = SONG 0<> AND SIZE SAVED-SIZE = AND S" a text file is not a MOD; the song stays" CHECK
DROP-SONG  S" build/tracker-test.mod" DELETE-FILE DROP

CR .( tracker checks: ) #PASSED @ . .( passed, ) #FAILED @ . .( failed) CR
DEPTH 0= FDEPTH 0= AND 0= [IF] .( FAIL: stacks not empty ) .S F.S CR [THEN]
