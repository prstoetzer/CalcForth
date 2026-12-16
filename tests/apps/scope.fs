\ scope.fs -- checks of the scope (apps/tools/scope.fs) on the host build:
\ the wave and spectrum of the host's stand-in signal (a 1 kHz sine), and
\ the CW decoder copying the Morse of tests/apps/make_cw.py, which run.sh
\ hands over in CALCFORTH_ADC_FILE (the wave checks run first, without it).
\ From the repository root:
\   build/host32/calcforth -q tests/apps/scope.fs                      (wave and spectrum)
\   python3 tests/apps/make_cw.py build/cw.raw "CQ DE N0CALL K"
\   CALCFORTH_ADC_FILE=build/cw.raw build/host32/calcforth -q -e "TRUE CONSTANT CW-TEST" tests/apps/scope.fs

REQUIRE apps/lib/require.fs
INCLUDE tests/apps/harness.fs
INCLUDE apps/tools/scope.fs
DECIMAL
[UNDEFINED] CW-TEST [IF] FALSE CONSTANT CW-TEST [THEN]

: WAVE-CHECKS ( -- )
  3 TO RATE#                                     \ 10 kS/s
  WAVE  HI 2770 2849 WITHIN LO 1248 1330 WITHIN AND S" the wave's highest and lowest" CHECK
  CROSSINGS 63 65 WITHIN S" 64 rising edges: 1 kHz in 64 ms" CHECK
  TRUE TO TRIGGER?  START SAMPLE MID - 0 400 WITHIN  START 1- SAMPLE MID < AND S" the trigger finds a rising edge" CHECK
  SPECTRUM  PEAK RATE #FFT */ 1000 - ABS 40 < S" the spectrum's peak is at 1 kHz" CHECK ;
: CW-CHECKS ( -- )
  CW-START  700 TO TONE TUNE
  1100 LISTEN                                    \ the whole signal: 11 seconds
  HEARD #HEARD S" CQ DE N0CALL K" SEARCH NIP NIP S" the CW decoder copies the Morse" CHECK
  DEPTH >R ['] CW-SHOW CATCH 0= DEPTH R> 1+ = AND S" and shows what it heard" CHECK
  S" 0123456789 0123456789 0123456789 0123456789 0123456789 0123456789 0123456789"
  DUP TO #HEARD HEARD SWAP MOVE   \ more than a line of it
  DEPTH >R ['] CW-SHOW CATCH 0= DEPTH R> 1+ = AND S" over more than one line" CHECK
  0  320 0 DO I 30 PIXEL@ 0<> OR  LOOP  S" and the text can be seen" CHECK   \ (white on black, row 2)
  WPM 18 23 WITHIN S" ... at about 20 words a minute" CHECK ;
CW-TEST [IF] CW-CHECKS [ELSE] WAVE-CHECKS [THEN]

CR .( scope checks: ) #PASSED @ . .( passed, ) #FAILED @ . .( failed) CR
DEPTH 0= FDEPTH 0= AND 0= [IF] .( FAIL: stacks not empty ) .S F.S CR [THEN]
