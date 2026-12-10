\ office.fs -- checks of the office programs: the spreadsheet's formulas,
\ its numbers as text, and copying formulas.
\ From the repository root:   tests/apps/run.sh build/host32/calcforth

REQUIRE apps/lib/require.fs
INCLUDE tests/apps/harness.fs

\ ---------------------------------------------------------------- the spreadsheet's formulas

INCLUDE apps/office/spreadsheet.fs
SHEET-START S" SHEET-START" CHECK
: CELL! ( c-addr u col row -- )  ENTER-CELL S" ENTER-CELL" CHECK ;
: CELL-VALUE ( col row -- ) ( F: -- r )  SLOT@ VAL@ ;
: CELL-ERROR ( col row -- n )  SLOT@ S-ERR + C@ ;
S" 10" 0 0 CELL!  S" 20" 0 1 CELL!  S" 30.5" 0 2 CELL!  S" text" 0 3 CELL!
S" =SUM(A1:A4)" 1 0 CELL!  S" =AVERAGE(A1:A3)" 1 1 CELL!  S" =A1*2+A2/4-1" 1 2 CELL!
S" =2^3^2" 1 3 CELL!  S" =IF(A1>5,100,1/0)" 1 4 CELL!  S" =1/0" 1 5 CELL!  S" =B6+1" 1 6 CELL!
S" =C1+1" 2 0 CELL!  S" =ROUND(2.5,0)+ROUND(-2.5,0)*10" 1 7 CELL!  S" =MOD(-7,3)" 1 8 CELL!
S" =FOO(1)" 1 9 CELL!  S" =B12*2" 1 10 CELL!  S" =5" 1 11 CELL!  S" =(1+2" 1 12 CELL!
RECALC
1 0 CELL-VALUE 60.5E0 1E-9 S" =SUM, text left out" CHECK-NEAR
1 1 CELL-VALUE 60.5E0 3E0 F/ 1E-9 S" =AVERAGE" CHECK-NEAR
1 2 CELL-VALUE 24E0 1E-9 S" arithmetic" CHECK-NEAR
1 3 CELL-VALUE 512E0 1E-9 S" ^ to the right" CHECK-NEAR
1 4 CELL-VALUE 100E0 1E-9 S" IF takes no notice of the other branch" CHECK-NEAR
1 5 CELL-ERROR 1 = S" #DIV/0!" CHECK
1 6 CELL-ERROR 1 = S" an error passed on" CHECK
2 0 CELL-ERROR 4 = S" #CYCLE!" CHECK
1 7 CELL-VALUE -27E0 1E-9 S" ROUND halves away from 0" CHECK-NEAR
1 8 CELL-VALUE 2E0 1E-9 S" MOD" CHECK-NEAR
1 9 CELL-ERROR 3 = S" #NAME?" CHECK
1 10 CELL-VALUE 10E0 1E-9 S" a cell worked out later" CHECK-NEAR
1 12 CELL-VALUE 3E0 1E-9 S" a ) left out at the end" CHECK-NEAR
S" =A1+$B2*C$3+$D$4+SUM(A1:B2)+LOG(A1)+1.5E3" 2 3 MOVE-REFS
S" =C4+$B5*E$3+$D$4+SUM(C4:D5)+LOG(C4)+1.5E3" S" MOVE-REFS" CHECK$
S" =A1+B2" -1 0 MOVE-REFS S" =#REF!+A2" S" MOVE-REFS off the sheet" CHECK$
1234.5E0 10 255 GENERAL$ S" 1234.5" S" GENERAL$" CHECK$
-0.001E0 10 2 GENERAL$ S" 0.00" S" GENERAL$ fixed" CHECK$
1234567890123E0 10 255 GENERAL$ S" 1.2346E12" S" GENERAL$ big" CHECK$
1E0 3E0 F/ 30 255 GENERAL$ S" 0.3333333333" S" GENERAL$ thirds" CHECK$
STORE FREE DROP

\ ---------------------------------------------------------------- summary

CR .( office checks: ) #PASSED @ . .( passed, ) #FAILED @ . .( failed) CR
DEPTH 0= FDEPTH 0= AND 0= [IF] .( FAIL: stacks not empty ) .S F.S CR [THEN]
