\ media.fs -- checks of the libraries the media programs read with (zip.fs,
\ html.fs, view.fs and browse.fs) and of the video words (video.c), on a
\ host build, with made-up files in tests/apps/data: book.zip, a ZIP file
\ shaped like an EPUB book, and colours.avi, four frames (red, green, blue,
\ white) of 32 x 16 Motion-JPEG at 4 a second, with a second of sound.
\ From the repository root:   tests/apps/run.sh build/host32/calcforth
\ (SCRATCH names a folder for the files it writes)

REQUIRE apps/lib/require.fs
INCLUDE tests/apps/harness.fs
REQUIRE apps/lib/zip.fs
REQUIRE apps/lib/html.fs
REQUIRE apps/lib/view.fs
REQUIRE apps/lib/browse.fs
[UNDEFINED] SCRATCH [IF] CREATE SCRATCH 100 ALLOT  S" /tmp" SCRATCH PLACE [THEN]
DECIMAL

CREATE PATH 120 ALLOT
: SCRATCH$ ( c-addr u -- c-addr' u' )   \ a name in the scratch folder
  SCRATCH COUNT PATH PLACE  S" /" PATH +PLACE  PATH +PLACE  PATH COUNT ;
CREATE BUF 600 ALLOT
: SLURP ( c-addr u -- c-addr' u' )   \ a short file, whole, into BUF
  R/O OPEN-FILE THROW {: f :}  BUF 600 f READ-FILE THROW  f CLOSE-FILE THROW  BUF SWAP ;

\ ---------------------------------------------------------------- zip.fs
S" tests/apps/data/book.zip" ZIP-OPEN 0= S" ZIP-OPEN" CHECK
ZIP-ENTRIES 4 = S" ZIP-ENTRIES" CHECK
VARIABLE #NAMES   VARIABLE BIG-SEEN
: NAME-SEEN ( c-addr u -- )  1 #NAMES +!  S" OEBPS/big.txt" COMPARE 0= IF TRUE BIG-SEEN ! THEN ;
0 #NAMES !  FALSE BIG-SEEN !  ' NAME-SEEN ZIP-EACH
#NAMES @ 4 = BIG-SEEN @ AND S" ZIP-EACH: every name" CHECK
S" OEBPS/missing.xhtml" ZIP-FIND 0= S" ZIP-FIND: a name that is not there" CHECK
S" mimetype" ZIP-FIND S" ZIP-FIND: a stored file" CHECK
ZIP-METHOD 0= ZIP-SIZE 20 = AND S" ZIP-METHOD and ZIP-SIZE: stored" CHECK
BUF 100 ZIP-READ 0= SWAP 20 = AND S" ZIP-READ: stored" CHECK
BUF 20 S" application/epub+zip" S" ZIP-READ: the stored bytes" CHECK$
S" META-INF/container.xml" ZIP-FIND S" ZIP-FIND: a deflated file" CHECK
ZIP-METHOD 8 = ZIP-SIZE 110 = AND S" ZIP-METHOD and ZIP-SIZE: deflated" CHECK
BUF 200 ZIP-READ 0= SWAP 110 = AND S" ZIP-READ: deflated" CHECK
BUF 21 S\" <?xml version=\"1.0\"?>" S" ZIP-READ: the inflated bytes" CHECK$
BUF 50 ZIP-READ 0= SWAP 50 = AND S" ZIP-READ: at most max bytes" CHECK
: BIG-LAST ( -- c-addr u )   \ the last line of the big file taken out
  S" big.txt" SCRATCH$ R/O OPEN-FILE THROW {: f :}
  51974 0 f REPOSITION-FILE THROW  BUF 100 f READ-LINE THROW DROP  f CLOSE-FILE THROW  BUF SWAP ;
: BIG-SIZE ( -- u )  S" big.txt" SCRATCH$ R/O OPEN-FILE THROW {: f :} f FILE-SIZE THROW D>S f CLOSE-FILE THROW ;
S" OEBPS/big.txt" ZIP-FIND DROP  S" big.txt" SCRATCH$ ZIP-EXTRACT 0= S" ZIP-EXTRACT" CHECK
BIG-SIZE 52000 = S" ZIP-EXTRACT: the size" CHECK
BIG-LAST S" line of text number 01999" S" ZIP-EXTRACT: the last line" CHECK$
S" OEBPS/one.xhtml" ZIP-FIND DROP  S" one.xhtml" SCRATCH$ ZIP-EXTRACT 0= S" ZIP-EXTRACT: a chapter" CHECK
ZIP-CLOSE
S" tests/apps/data/words.txt" ZIP-OPEN 0<> S" ZIP-OPEN: not a ZIP file" CHECK
ZIP-CLOSE

\ ---------------------------------------------------------------- html.fs
: CONVERT ( -- )   \ the chapter as text
  S" one.xhtml" SCRATCH$ R/O OPEN-FILE THROW  S" one.txt" SCRATCH$ W/O CREATE-FILE THROW {: i o :}
  i o HTML>TEXT  i CLOSE-FILE THROW  o CLOSE-FILE THROW ;
CONVERT
S" one.txt" SCRATCH$ SLURP
S\" \x01Chapter One\n\nFish & chips at the caf\xE9.\n\n\xB7 first\n\xB7 second\n\n1. one\n2. two\n\nAn [old map] here.\n\n\x01Part -- two\n\nThe end.\n\n"
S" HTML>TEXT: headings, entities, lists, pictures, scripts left out" CHECK$

\ ---------------------------------------------------------------- view.fs
: INDEX-FILE ( -- )
  S" one.txt" SCRATCH$ R/O OPEN-FILE THROW TO VFID  VFID FILE-SIZE THROW D>S TO VSIZE  0 TO VBASE  VINDEX ;
INDEX-FILE
#VL 16 = S" VINDEX: a file's lines" CHECK
#VHEADS 2 = S" VINDEX: the headings" CHECK
0 VHEAD? 1 VHEAD? 0= AND S" VHEAD?" CHECK
108 VLINE-OF 14 = S" VLINE-OF" CHECK
14 VSTART 108 = S" VSTART" CHECK
14 VLINE-TEXT S" The end." S" VLINE-TEXT" CHECK$
VPOS VSIZE = S" VINDEX: the whole file" CHECK
VFREE  VFID CLOSE-FILE THROW  0 TO VFID
CREATE LONG 200 ALLOT
: LONG-TEXT ( -- )   \ one paragraph of 39 words, 194 characters
  LONG 0  39 0 DO  S" word " 2OVER + SWAP MOVE  5 +  LOOP ;
LONG-TEXT 1- TO VSIZE TO VBASE  0 TO VFID  VINDEX
#VL 4 = S" VINDEX: a paragraph broken at spaces" CHECK
1 VSTART 50 = S" VINDEX: the second line starts after a space" CHECK
VFREE

\ ---------------------------------------------------------------- browse.fs
S" PNG GIF" B-KINDS PLACE  S" tests/apps/data" BROWSE-DIR PLACE  B-OPEN
B-WHY C@ 0= S" B-OPEN: the folder read" CHECK
#FOUND 2 = S" B-OPEN: only the kinds wanted" CHECK
0 FOUND S" tests/apps/data/squares.gif" S" FOUND: in the order of their names" CHECK$
1 FOUND S" tests/apps/data/squares.png" S" FOUND: the second" CHECK$
S" " B-KINDS PLACE  B-OPEN  #FOUND 10 > S" B-OPEN: every kind" CHECK
S" tests/apps/no-such-folder" BROWSE-DIR PLACE  B-OPEN  B-WHY C@ 0<> S" B-OPEN: a folder that is not there" CHECK
B-FREE
S" film.Final.JPG" EXTENSION S" JPG" S" EXTENSION" CHECK$
S" README" EXTENSION NIP 0= S" EXTENSION: none" CHECK
S" /music/old/tune.mod" BASE-NAME S" tune.mod" S" BASE-NAME" CHECK$
500 SIZE$ S" 500 B" S" SIZE$: bytes" CHECK$
2048 SIZE$ S" 2 KB" S" SIZE$: KB" CHECK$
1572864 SIZE$ S" 1.5 MB" S" SIZE$: MB" CHECK$

\ ---------------------------------------------------------------- video
: RGB@ ( x y -- r g b )   \ a pixel's colour, as 0-255 parts
  PIXEL@ DUP 11 RSHIFT 31 AND 255 31 */  OVER 5 RSHIFT 63 AND 255 63 */  ROT 31 AND 255 31 */ ;
: SHOWING? ( r g b -- flag )   \ is the middle of the frame about this colour?
  {: r g b :}  16 8 RGB@ {: r2 g2 b2 :}
  r r2 - ABS 48 <  g g2 - ABS 48 < AND  b b2 - ABS 48 < AND ;
PAGE
S" tests/apps/data/colours.avi" VIDEO-OPEN 0= S" VIDEO-OPEN" CHECK
VIDEO-INFO 4 = SWAP 400 = AND SWAP 16 = AND SWAP 32 = AND S" VIDEO-INFO" CHECK
VIDEO-SOUND 16 = SWAP 1 = AND SWAP 8000 = AND S" VIDEO-SOUND" CHECK
VIDEO-TIME NIP 1000 = S" VIDEO-TIME: its length" CHECK
VIDEO-SHOWN -1 = S" VIDEO-SHOWN: none yet" CHECK
0 0 32 16 VIDEO-BOX
VIDEO-FRAME S" VIDEO-FRAME" CHECK
VIDEO-SHOWN 0= S" VIDEO-SHOWN: the first frame" CHECK
255 0 0 SHOWING? S" VIDEO-FRAME: the first frame is red" CHECK
500 VIDEO-SEEK 0= S" VIDEO-SEEK" CHECK
VIDEO-FRAME DROP
VIDEO-SHOWN 2 = S" VIDEO-SEEK: the frame at half a second" CHECK
0 0 255 SHOWING? S" VIDEO-SEEK: the third frame is blue" CHECK
TRUE VIDEO-PAUSE  VIDEO-TIME DROP  300 MS VIDEO-FRAME DROP  VIDEO-TIME DROP
- ABS 20 < S" VIDEO-PAUSE holds it" CHECK
FALSE VIDEO-PAUSE
: TO-END ( -- flag )   \ play on; true if it ends within two seconds
  2000 0 DO VIDEO-FRAME 0= IF TRUE UNLOOP EXIT THEN 1 MS LOOP FALSE ;
TO-END S" VIDEO-FRAME: false at the end" CHECK
VIDEO-SHOWN 3 = S" VIDEO-FRAME: the last frame shown" CHECK
255 255 255 SHOWING? S" VIDEO-FRAME: the last frame is white" CHECK
VIDEO-CLOSE
S" tests/apps/data/book.zip" VIDEO-OPEN 0<> S" VIDEO-OPEN: not a video" CHECK
VIDEO-CLOSE  PAGE

\ ---------------------------------------------------------------- summary
CR .( media checks: ) #PASSED @ . .( passed, ) #FAILED @ . .( failed) CR
DEPTH 0= FDEPTH 0= AND 0= [IF] .( FAIL: stacks not empty ) .S F.S CR [THEN]
