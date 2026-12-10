\ qrz.fs -- looking up a callsign in QRZ.com's XML service, on a Pico 2 W:
\ the name, address, grid square, licence and more. It needs a QRZ.com
\ login (most fields need a QRZ XML Logbook Data subscription), typed into
\ My station in the Radio menu.
\ CalcForth apps library.   REQUIRE apps/lib/qrz.fs
\
\   S" AA7BQ" QRZ-LOOKUP ?DUP IF QRZ-ERROR$ TYPE ELSE S" fname" QRZ-FIELD TYPE THEN
\
\ The session key from logging in is kept for the lookups after it, and a
\ new one is asked for when it runs out.
\
\ A Pico has no Wi-Fi, and little room: there, only stand-ins for
\ QRZ-LOOKUP, QRZ-ERROR$, QRZ-TAG and QRZ-FIELD are loaded, which say that
\ QRZ.com needs a Pico 2 W, and the 26 KB of the rest is left for the
\ program.

DECIMAL
-1001 CONSTANT QRZ-FAILED      \ the ior when QRZ.com answered with an error

[UNDEFINED] WIFI-SETUP  UNUSED 64000 <  AND [IF]   \ no Wi-Fi, little room
: QRZ-ERROR$ ( ior -- c-addr u )  DROP S" QRZ.com needs a Pico 2 W" ;
: QRZ-LOOKUP ( c-addr u -- ior )  2DROP QRZ-FAILED ;
: QRZ-TAG ( name u -- c-addr u true | false )  2DROP FALSE ;
: QRZ-FIELD ( name u -- c-addr u )  2DROP PAD 0 ;
[ELSE]

REQUIRE apps/lib/text.fs
REQUIRE apps/lib/web.fs
REQUIRE apps/lib/station.fs
DECIMAL

CREATE QRZ-KEY 64 ALLOT   0 QRZ-KEY C!
CREATE QRZ-WHY 82 ALLOT   0 QRZ-WHY C!
3500 CONSTANT /QRZ   CREATE QRZ-XML /QRZ ALLOT   0 VALUE #QRZ
CREATE QRZ-OUT 130 ALLOT

: QRZ-URL ( -- )  <URL S" https://xmldata.qrz.com/xml/current/?" URL+ ;
: QRZ-AGENT ( -- )  S" ;agent=CalcForth" URL+ ;
: QRZ-ERROR$ ( ior -- c-addr u )   \ what went wrong, in words
  DUP QRZ-FAILED = IF DROP QRZ-WHY COUNT EXIT THEN  WEB-ERROR$ ;
: QRZ-TAG ( name u -- c-addr u true | false )   \ an element of the last answer
  QRZ-XML #QRZ 2SWAP ELEMENT ;
: QRZ-ERROR? ( -- flag )   \ did the answer hold an error? (kept in QRZ-WHY)
  S" Error" QRZ-TAG IF 80 MIN QRZ-WHY 82 PLACE-MAX TRUE ELSE FALSE THEN ;
: QRZ-GET ( -- ior )   \ the URL made, into QRZ-XML
  URL> QRZ-XML /QRZ FETCH SWAP TO #QRZ ;
: QRZ-LOGIN ( -- ior )
  QRZ-USER NIP 0= QRZ-PASS NIP 0= OR IF
    S" Type your QRZ.com login into My station first" QRZ-WHY 82 PLACE-MAX  QRZ-FAILED EXIT THEN
  QRZ-URL S" username=" URL+ QRZ-USER URL-ENC+ S" ;password=" URL+ QRZ-PASS URL-ENC+ QRZ-AGENT
  QRZ-GET ?DUP IF EXIT THEN
  S" Key" QRZ-TAG IF 62 MIN QRZ-KEY 64 PLACE-MAX 0 EXIT THEN
  QRZ-ERROR? 0= IF S" QRZ.com gave no session key" QRZ-WHY 82 PLACE-MAX THEN
  0 QRZ-KEY C!  QRZ-FAILED ;
: QRZ-ASK ( c-addr u -- ior )   \ one lookup with the session key there is
  QRZ-URL S" s=" URL+ QRZ-KEY COUNT URL+ S" ;callsign=" URL+ URL-ENC+ QRZ-AGENT  QRZ-GET ;
: SESSION-OVER? ( -- flag )   \ an error saying the key is no good?
  QRZ-WHY COUNT S" ession" SEARCH NIP NIP  QRZ-WHY COUNT S" key" SEARCH NIP NIP OR ;
: QRZ-LOOKUP ( c-addr u -- ior )   \ a callsign; 0 when its record came
  QRZ-KEY C@ 0= IF QRZ-LOGIN ?DUP IF NIP NIP EXIT THEN THEN
  2DUP QRZ-ASK ?DUP IF NIP NIP EXIT THEN
  QRZ-ERROR? IF SESSION-OVER? IF                       \ log in again, once
    QRZ-LOGIN ?DUP IF NIP NIP EXIT THEN  2DUP QRZ-ASK ?DUP IF NIP NIP EXIT THEN
    QRZ-ERROR? IF 2DROP QRZ-FAILED EXIT THEN
  ELSE 2DROP QRZ-FAILED EXIT THEN THEN
  2DROP  S" Callsign" QRZ-TAG IF 2DROP 0 ELSE
    S" No record came back" QRZ-WHY 82 PLACE-MAX QRZ-FAILED THEN ;
\ A field of the callsign's record, such as fname, name, addr2, grid: its
\ text, with &amp; and the like undone, or nothing
: QRZ-FIELD ( name u -- c-addr u )
  2>R S" Callsign" QRZ-TAG 0= IF 2R> 2DROP QRZ-OUT 0 EXIT THEN
  2R> ELEMENT 0= IF QRZ-OUT 0 EXIT THEN
  128 MIN QRZ-OUT SWAP 2DUP 2>R MOVE 2R> XML-UNESCAPE TRIM ;

[THEN]
