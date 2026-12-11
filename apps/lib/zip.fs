\ zip.fs -- reading ZIP files (EPUB books are ZIP files): finding a file
\ in one by its name, and taking it out into a file or into memory.
\ CalcForth apps library.   REQUIRE apps/lib/zip.fs
\
\   S" book.epub" ZIP-OPEN THROW
\   S" META-INF/container.xml" ZIP-FIND IF  PAD 200 ZIP-READ ( u ior )  THEN
\   S" OEBPS/one.xhtml" ZIP-FIND IF  S" one.xhtml" ZIP-EXTRACT ( ior )  THEN
\   ZIP-CLOSE
\
\ ZIP-FIND makes the file it finds the current one: ZIP-SIZE is its size
\ when taken out. ZIP-EACH ( xt -- ) runs xt ( c-addr u -- ) on each name.
\ Files stored as they are or compressed with DEFLATE (as nearly all are)
\ can be taken out; not encrypted ones, nor ZIP64 files over 4 GB.
\ ZIP-READ takes out through a file, ZIP-TEMP (zip.tmp in the current
\ folder), and needs the firmware's INFLATE (CalcForth 1.2.5).

REQUIRE apps/lib/util.fs
DECIMAL

0 VALUE ZIP-FID   0 VALUE ZIP-ENTRIES   0 VALUE ZIP-DIR    \ the file; its directory
0 VALUE ZIP-METHOD   0 VALUE ZIP-CSIZE   0 VALUE ZIP-SIZE   0 VALUE ZIP-AT   \ the current file
CREATE ZIP-HDR 48 ALLOT   CREATE ZIP-NAME 256 ALLOT   CREATE ZIP-TAIL 256 ALLOT   0 VALUE ZIP-FROM
: ZIP-TEMP ( -- c-addr u )  S" zip.tmp" ;
: LE@ ( addr n -- u )  0 SWAP 0 ?DO OVER I + C@ I 8 * LSHIFT OR LOOP NIP ;   \ little-endian bytes
: ZIP-AT! ( u -- ior )  S>D ZIP-FID REPOSITION-FILE ;
: ZIP-GET ( addr u -- ior )   \ exactly u bytes from where the file is
  TUCK ZIP-FID READ-FILE ?DUP IF NIP NIP EXIT THEN  <> IF -331 ELSE 0 THEN ;

: ZIP-CLOSE ( -- )  ZIP-FID IF ZIP-FID CLOSE-FILE DROP 0 TO ZIP-FID THEN ;
\ Open a ZIP file: find its directory, from the record at its end
: ZIP-OPEN ( c-addr u -- ior )
  ZIP-CLOSE  R/O BIN OPEN-FILE ?DUP IF NIP EXIT THEN TO ZIP-FID
  ZIP-FID FILE-SIZE DROP D>S {: size :}
  size 22 < IF ZIP-CLOSE -331 EXIT THEN
  size 256 - 0 MAX TO ZIP-FROM                        \ the last 256 bytes, or all
  ZIP-FROM ZIP-AT! DROP  ZIP-TAIL size ZIP-FROM - ZIP-GET IF ZIP-CLOSE -331 EXIT THEN
  size ZIP-FROM - 22 - BEGIN DUP 0< 0= WHILE         \ "PK" 5 6, from the end back
    ZIP-TAIL OVER + 4 S\" PK\x05\x06" COMPARE 0= IF
      ZIP-TAIL + DUP 10 + 2 LE@ TO ZIP-ENTRIES  16 + 4 LE@ TO ZIP-DIR  0 EXIT THEN
  1- REPEAT DROP ZIP-CLOSE -331 ;

\ Each file named in the directory: xt ( c-addr u -- flag ), until it gives true
0 VALUE ZIP-XT
: ZIP-ENTRY ( -- ior )   \ the next entry of the directory: its name into ZIP-NAME
  ZIP-HDR 46 ZIP-GET ?DUP IF EXIT THEN
  ZIP-HDR 4 S\" PK\x01\x02" COMPARE IF -331 EXIT THEN
  ZIP-HDR 10 + 2 LE@ TO ZIP-METHOD  ZIP-HDR 20 + 4 LE@ TO ZIP-CSIZE  ZIP-HDR 24 + 4 LE@ TO ZIP-SIZE
  ZIP-HDR 42 + 4 LE@ TO ZIP-AT
  ZIP-HDR 28 + 2 LE@ {: n :}
  n 255 MIN ZIP-NAME C!  ZIP-NAME 1+ n 255 MIN ZIP-GET ?DUP IF EXIT THEN
  ZIP-FID FILE-POSITION DROP D>S n 255 MIN - n +       \ past the name, its extra field and comment
  ZIP-HDR 30 + 2 LE@ + ZIP-HDR 32 + 2 LE@ + ZIP-AT! ;
: ZIP-SEARCH ( xt -- flag )   \ true if xt said so for a file, which is then the current one
  TO ZIP-XT  ZIP-DIR ZIP-AT! IF FALSE EXIT THEN
  ZIP-ENTRIES 0 ?DO
    ZIP-ENTRY IF FALSE UNLOOP EXIT THEN
    ZIP-NAME COUNT ZIP-XT EXECUTE IF TRUE UNLOOP EXIT THEN
  LOOP FALSE ;
: ZIP-EACH ( xt -- )   \ xt ( c-addr u -- ) for every name
  TO ZIP-XT  ZIP-DIR ZIP-AT! IF EXIT THEN
  ZIP-ENTRIES 0 ?DO ZIP-ENTRY IF UNLOOP EXIT THEN  ZIP-NAME COUNT ZIP-XT EXECUTE LOOP ;
CREATE ZIP-WANT 256 ALLOT
: ZIP-SAME? ( c-addr u -- flag )  ZIP-WANT COUNT COMPARE 0= ;
: ZIP-FIND ( c-addr u -- flag )   \ a file by its whole name (as folder/name)
  ZIP-WANT 256 PLACE-MAX  ['] ZIP-SAME? ZIP-SEARCH ;

\ Take the current file out into an open file
: ZIP-DATA ( -- ior )   \ to the current file's data: past its local header
  ZIP-AT ZIP-AT! ?DUP IF EXIT THEN
  ZIP-HDR 30 ZIP-GET ?DUP IF EXIT THEN
  ZIP-HDR 4 S\" PK\x03\x04" COMPARE IF -331 EXIT THEN
  ZIP-AT 30 + ZIP-HDR 26 + 2 LE@ + ZIP-HDR 28 + 2 LE@ + ZIP-AT! ;
CREATE ZIP-COPY 512 ALLOT
: ZIP-STORED ( fid -- ior )   \ copy the bytes of a file stored as it is
  {: out :}  ZIP-SIZE
  BEGIN DUP 0> WHILE
    ZIP-COPY OVER 512 MIN ZIP-GET ?DUP IF NIP EXIT THEN
    ZIP-COPY OVER 512 MIN out WRITE-FILE ?DUP IF NIP EXIT THEN
    512 -
  REPEAT DROP 0 ;
: ZIP>FILE ( fid -- ior )   \ the current file's contents, written to an open file
  ZIP-DATA ?DUP IF NIP EXIT THEN
  ZIP-METHOD 0= IF ZIP-STORED EXIT THEN
  ZIP-METHOD 8 <> IF DROP -332 EXIT THEN
  ZIP-FID SWAP INFLATE ;
: ZIP-EXTRACT ( c-addr u -- ior )   \ into a file of that name
  W/O BIN CREATE-FILE ?DUP IF NIP EXIT THEN
  DUP ZIP>FILE  SWAP CLOSE-FILE OR ;
: ZIP-READ ( addr max -- u ior )   \ into memory: at most max bytes of it
  {: a max :}
  ZIP-TEMP ZIP-EXTRACT ?DUP IF 0 SWAP EXIT THEN
  ZIP-TEMP R/O BIN OPEN-FILE ?DUP IF NIP 0 SWAP EXIT THEN
  >R  a max R@ READ-FILE  R> CLOSE-FILE DROP
  ZIP-TEMP DELETE-FILE DROP ;
