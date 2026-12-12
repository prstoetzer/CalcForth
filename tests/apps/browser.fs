\ browser.fs -- the web browser's pictures: a page's pictures become
\ numbered links (spacers and counters left out), a link to a picture is
\ seen as one, and a picture comes to the card whole. Pages come from
\ files through web.fs's FAKE-URL.
\ From the repository root:   build/host32/calcforth -q tests/apps/browser.fs

REQUIRE apps/lib/require.fs
INCLUDE tests/apps/harness.fs
INCLUDE apps/net/browser.fs
DECIMAL

: PAGE-HTML ( -- c-addr u )  S" build/browser-page.html" ;
: WRITE-PAGE ( -- )
  PAGE-HTML W/O CREATE-FILE THROW {: f :}
  S" <html><head><title>Pictures</title></head><body><p>A <img src='squares.png' alt='test squares'>" f WRITE-LINE THROW
  S" picture, a counter <img src='count.gif' width='1' height='1'>, one in the page" f WRITE-LINE THROW
  S" <img src='data:image/png;base64,AAAA' alt='inline'>, one without words <img src='/img/photo.jpg'>" f WRITE-LINE THROW
  S" and <a href='squares.png'>a link to it</a>.</p></body></html>" f WRITE-LINE THROW
  f CLOSE-FILE THROW ;
WRITE-PAGE
S" pics.test/page" PAGE-HTML FAKE-URL
S" squares.png" S" tests/apps/data/squares.png" FAKE-URL

S" https://pics.test/page" NEXT-URL /ADDR LS!  0 POST-BODY !
GO S" the page came" CHECK
CREATE TXT 2000 ALLOT
: PAGE-TEXT ( -- c-addr u )  PAGE-TXT R/O OPEN-FILE THROW {: f :} TXT 2000 f READ-FILE THROW  f CLOSE-FILE THROW TXT SWAP ;
: HAS? ( c-addr u -- flag )  PAGE-TEXT 2SWAP SEARCH NIP NIP ;
S" [1][test squares]" HAS? S" a picture with words is link 1" CHECK
S" count.gif" HAS? 0= S" [2][picture]" HAS? AND S" the counter is left out; one without words is link 2" CHECK
S" [inline]" HAS? S" a picture in the page shows its words" CHECK
S" [3]a link to it" HAS? S" an ordinary link is 3" CHECK
#LINKS 3 = S" three links" CHECK
L-KIND C@ 3 = L-KIND 1+ C@ 3 = AND L-KIND 2 + C@ 0= AND S" two pictures and a link" CHECK
1 CELLS L-URL + @ LTEXT@ S" https://pics.test/img/photo.jpg" COMPARE 0= S" the picture's address is resolved" CHECK

S" https://pics.test/squares.png" PICTURE? S" a .png address is a picture" CHECK
S" https://pics.test/a.jpeg?size=2" PICTURE? S" .jpeg with a query" CHECK
S" https://pics.test/a?b=c.png" PICTURE? 0= S" .png in the query is not" CHECK
S" https://pics.test/notes.txt" PICTURE? 0= S" a .txt is not" CHECK
S" https://pics.test/dir/my%20cat.JPG?x=1" SAFE-NAME PIC-NAME COUNT S" my_20cat.JPG" COMPARE 0= S" a safe name" CHECK
S" https://pics.test/img?id=3" SAFE-NAME PIC-NAME COUNT S" img.jpg" COMPARE 0= S" a name given an ending" CHECK
S" https://pics.test/" SAFE-NAME PIC-NAME COUNT S" picture.jpg" COMPARE 0= S" no name at all" CHECK

S" https://pics.test/squares.png" WEB-OPEN 0= S" the picture opens" CHECK
DUP SAVE-STREAM SWAP CLOSE-FILE DROP 0= S" it comes to the card" CHECK
PIC-TMP IMAGE-SIZE 0= ROT 32 = AND SWAP 16 = AND S" it is the 32 x 16 picture" CHECK
PIC-TMP R/O OPEN-FILE THROW DUP FILE-SIZE THROW D>S 95 = S" all 95 bytes" CHECK CLOSE-FILE DROP

PIC-TMP DELETE-FILE DROP  PAGE-TXT DELETE-FILE DROP  PAGE-HTML DELETE-FILE DROP
CR .( browser checks: ) #PASSED @ . .( passed, ) #FAILED @ . .( failed) CR
DEPTH 0= FDEPTH 0= AND 0= [IF] .( FAIL: stacks not empty ) .S F.S CR [THEN]
