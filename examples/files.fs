\ files.fs -- reading and writing files on the SD card
\ CalcForth example.   INCLUDE files.fs   then  MAKE-NOTES  WC notes.txt
\ The shell words LS CD PWD CAT CP MV RM MKDIR DF work at the prompt too.

DECIMAL

\ Write a file line by line.
: MAKE-NOTES ( -- )
  S" notes.txt" W/O CREATE-FILE THROW >R
  S" CalcForth was here."            R@ WRITE-LINE THROW
  S" Forth files are plain text,"     R@ WRITE-LINE THROW
  S" so CAT and EDIT work on them."   R@ WRITE-LINE THROW
  R> CLOSE-FILE THROW
  ." wrote notes.txt" CR ;

\ Add a line to the end of an existing file.
: APPEND-LINE ( c-addr u "file" -- )
  PARSE-NAME R/W OPEN-FILE THROW >R
  R@ FILE-SIZE THROW R@ REPOSITION-FILE THROW
  R@ WRITE-LINE THROW
  R> CLOSE-FILE THROW ;

\ Count lines, words and characters, like the Unix wc command.
CREATE LBUF 256 ALLOT
: WORDS-IN ( c-addr u -- n )
  0 FALSE {: a u n in? :}
  u 0 ?DO
    a I + C@ BL >  DUP in? 0= AND IF n 1+ TO n THEN  TO in?
  LOOP n ;
: WC ( "file" -- )
  PARSE-NAME R/O OPEN-FILE THROW >R
  0 0 0                                  ( lines words chars )
  BEGIN LBUF 256 R@ READ-LINE THROW WHILE
    >R  ROT 1+  ROT LBUF R@ WORDS-IN +  ROT R> + 1+
  REPEAT DROP
  R> CLOSE-FILE THROW
  ROT . ." lines  " SWAP . ." words  " . ." characters" CR ;

\ Show a file with line numbers.
: NL ( "file" -- )
  PARSE-NAME R/O OPEN-FILE THROW >R  1
  BEGIN LBUF 256 R@ READ-LINE THROW WHILE
    OVER 4 .R SPACE  LBUF SWAP TYPE CR  1+
  REPEAT 2DROP R> CLOSE-FILE THROW ;

CR .( Try:  MAKE-NOTES  WC notes.txt  NL notes.txt)
CR .(       S" one more line" APPEND-LINE notes.txt  CAT notes.txt) CR
