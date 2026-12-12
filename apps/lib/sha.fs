\ sha.fs -- SHA-256 of a string or of a file, as 64 hex digits, for
\ checking what came over a link or over the air against a published sum.
\ CalcForth apps library.   REQUIRE apps/lib/sha.fs
\
\   S" abc" SHA256$ TYPE           \ ba7816bf...
\   S" big.zip" FILE-SHA256 ( c-addr u ior )
\ It uses the firmware's SHA256-INIT, SHA256-ADD and SHA256-END (1.3).

DECIMAL
CREATE SHA-HEX 64 ALLOT
: HEX-DIGIT ( n -- char )  DUP 10 < IF [CHAR] 0 ELSE [CHAR] a 10 - THEN + ;
: DIGEST>HEX ( c-addr 32 -- c-addr2 64 )   \ the bytes of a digest, as lower-case hex
  DROP 32 0 DO
    DUP I + C@  DUP 4 RSHIFT HEX-DIGIT SHA-HEX I 2* + C!  15 AND HEX-DIGIT SHA-HEX I 2* 1+ + C!
  LOOP DROP  SHA-HEX 64 ;
: SHA256$ ( c-addr u -- c-addr2 64 )  SHA256-INIT SHA256-ADD SHA256-END DIGEST>HEX ;
CREATE SHA-BUF 1024 ALLOT
: FILE-SHA256 ( c-addr u -- c-addr2 64 ior )
  R/O BIN OPEN-FILE ?DUP IF NIP SHA-HEX 64 ROT EXIT THEN {: f :}
  SHA256-INIT
  BEGIN SHA-BUF 1024 f READ-FILE ?DUP IF NIP f CLOSE-FILE DROP SHA-HEX 64 ROT EXIT THEN
    ?DUP WHILE SHA-BUF SWAP SHA256-ADD
  REPEAT
  f CLOSE-FILE DROP  SHA256-END DIGEST>HEX 0 ;
