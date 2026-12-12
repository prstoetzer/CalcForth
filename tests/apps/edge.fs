\ edge.fs -- the core words given lengths they should not get: a negative
\ count is taken as empty (as FILL, ERASE, TYPE and SPACES take it), so a
\ mistake in a program ends in a wrong answer, not a write across memory.
\ From the repository root:   tests/apps/run.sh build/host32/calcforth

REQUIRE apps/lib/require.fs
INCLUDE tests/apps/harness.fs
DECIMAL

CREATE CS 300 ALLOT
S" abc" CS PLACE  S" xyz" DROP -5 CS PLACE  CS C@ 0= S" PLACE with a negative count: empty" CHECK
S" abc" CS PLACE  S" xyz" DROP -5 CS +PLACE  CS COUNT S" abc" COMPARE 0= S" +PLACE with a negative count: unchanged" CHECK
S" abc" CS PLACE  S" " CS +PLACE  CS COUNT S" abc" COMPARE 0= S" +PLACE with nothing" CHECK
S" abc" CS PLACE  S" abcd" 6 /STRING CS PLACE  CS C@ 0= S" PLACE after /STRING went past the end" CHECK
S" abc" S" ab" DROP -5 SEARCH NIP NIP S" SEARCH for a negative length finds it at once" CHECK
S" abc" DROP -5 S" xy" SEARCH 0= NIP NIP S" SEARCH in a negative length finds nothing" CHECK
S" abc" DROP -5 S" xyz" DROP -5 S= S" S= of two negative lengths: equal, both empty" CHECK
S" abc" DROP -5 S" abc" S= 0= S" S= of a negative and a real length: different" CHECK
S" text" S" edge-name" DROP -5 REPLACES  S" edge-name" DROP -5 S" text" DROP -3 REPLACES
TRUE S" REPLACES with negative lengths" CHECK
: EDGE-LIT [ S" abc" DROP -5 ] SLITERAL ;  EDGE-LIT NIP 0= S" SLITERAL with a negative length: empty" CHECK
CS 10 -5 FILL  CS -5 ERASE  CS -5 BLANK  S" x" DROP -5 TYPE  -5 SPACES
TRUE S" FILL, ERASE, BLANK, TYPE and SPACES with negative counts" CHECK

\ an empty folder in Files: nothing to sort (1.2.6 went round its sort for ever)
S" build/edge-empty" MAKE-DIR DROP
INCLUDE apps/files/filer.fs
MAX-ENTRIES 1+ /ENTRY * ALLOCATE THROW TO ENTRIES
S" build/edge-empty" CWD PLACE  READ-FOLDER  #ENTRIES 0= S" Files: an empty folder" CHECK
ENTRIES FREE DROP  S" build/edge-empty" DELETE-DIR DROP

CR .( edge checks: ) #PASSED @ . .( passed, ) #FAILED @ . .( failed) CR
DEPTH 0= FDEPTH 0= AND 0= [IF] .( FAIL: stacks not empty ) .S F.S CR [THEN]
