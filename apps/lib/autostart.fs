\ autostart.fs -- whether the PicoCalc starts with the menu: a line in
\ autoexec.fs (in the folder CalcForth starts in) that loads apps/menu.fs.
\ Used by the home screen's P key and by Settings.
\   AUTOSTART? ( -- flag )        does autoexec.fs start the menu?
\   SET-AUTOSTART ( flag -- ior ) add or take out that line, keeping the others

REQUIRE apps/lib/util.fs
DECIMAL

CREATE AUTO-BUF 258 ALLOT
: CONTAINS? ( c-addr u c-addr2 u2 -- flag )   \ is the second in the first, in either case?
  {: a u b v :}
  u v - 1+ 0 MAX 0 ?DO a I + u I - b v PREFIX? IF TRUE UNLOOP EXIT THEN LOOP FALSE ;
: AUTOSTART? ( -- flag )
  S" autoexec.fs" R/O OPEN-FILE IF DROP FALSE EXIT THEN {: f :}
  FALSE
  BEGIN AUTO-BUF 256 f READ-LINE 0= AND WHILE
    AUTO-BUF SWAP S" apps/menu.fs" CONTAINS? OR
  REPEAT DROP  f CLOSE-FILE DROP ;

\ autoexec.fs is rewritten through autoexec.new
: SET-AUTOSTART ( flag -- ior )
  {: on | in out n kept :}
  S" autoexec.new" W/O CREATE-FILE IF DROP -1 EXIT THEN TO out
  S" autoexec.fs" R/O OPEN-FILE 0= IF TO in
    BEGIN AUTO-BUF 256 in READ-LINE 0= AND WHILE TO n
      AUTO-BUF n S" apps/menu.fs" CONTAINS? 0= IF AUTO-BUF n out WRITE-LINE DROP  kept 1+ TO kept THEN
    REPEAT DROP  in CLOSE-FILE DROP
  ELSE DROP THEN
  on IF S" INCLUDE apps/menu.fs  MENU" out WRITE-LINE DROP  kept 1+ TO kept THEN
  out CLOSE-FILE DROP
  S" autoexec.fs" DELETE-FILE DROP
  kept IF S" autoexec.new" S" autoexec.fs" RENAME-FILE ELSE S" autoexec.new" DELETE-FILE DROP 0 THEN ;
