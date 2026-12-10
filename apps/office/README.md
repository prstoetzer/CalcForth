# Office

A text editor and a spreadsheet. Open them from the Office tile of the
[menu](../README.md), or on their own:

```forth
INCLUDE apps/office/office.fs
OFFICE
```

Each starts with a list of the files used last, to open one again, and
"Type a file's name..." for another; Esc there starts something new. Files
are saved under a new name first, and the old file is replaced only when
that has worked, so a full card or a dead battery cannot leave half a file.

## Text editor

![The text editor](images/editor.png)

`EDITOR` edits any text file up to about 100 KB (as much as the heap has
room for): notes, Forth programs, settings. `EDIT-FILE ( c-addr u -- )`
edits a given file. Tabs become spaces, at every eighth column; lines can
be longer than the screen, which scrolls sideways.

| Keys | |
|---|---|
| arrows, Home, End, PgUp, PgDn | move |
| Ctrl+T, Ctrl+B | the top, the bottom |
| Ctrl+L or F7 | go to a line |
| Enter, Backspace, Del, Tab | type; Enter keeps the line's indent, Tab puts two spaces |
| Ctrl+K, Ctrl+P | cut the line, copy it (lines cut or copied one after another go together) |
| Ctrl+U | put the lines back |
| Ctrl+F or F4, Ctrl+G or F5 | find (in either case), find again |
| Ctrl+R or F6 | replace: Y this one, N not this one, A all the rest |
| Ctrl+S or F2 | save |
| Ctrl+O or F3 | open a file |
| Ctrl+N | a new text |
| F1 | the keys |
| Esc | leave (asking to save the changes) |

## Spreadsheet

![The spreadsheet](images/spreadsheet.png)

`SPREADSHEET` has 26 columns (A to Z) and 99 rows of numbers, text and
formulas, saved as CSV files that other spreadsheets open.
`SHEET-FILE ( c-addr u -- )` opens a given file.

Typing starts a new entry for the chosen cell, and Enter changes what is
there; the line being typed scrolls, and Left, Right, Home and End move in
it. A formula starts with `=`:

```
=B2*1.2          =SUM(A1:A9)/COUNT(A1:A9)          =IF(C3>100,C3*0.9,C3)
```

- Operators: `+ - * / ^` and brackets; comparisons `= <> < > <= >=` give 1
  for true and 0 for false.
- Cells: `A1`; `$A$1`, `A$1` or `$A1` keep the parts with a `$` when a
  formula is copied. Ranges: `A1:C5`.
- Functions: `SUM` `AVERAGE` `MIN` `MAX` `COUNT` (of ranges and values),
  `ABS` `SQRT` `INT` `ROUND(x,n)` `MOD(a,b)` `POWER(a,b)` `IF(test,a,b)`
  `PI()` `SIN` `COS` `TAN` `ASIN` `ACOS` `ATAN` (radians) `LN` `LOG` `EXP`.
- What goes wrong shows in the cell, and in words under the sheet:
  `#DIV/0!`, `#REF!` (a cell off the sheet), `#NAME?` (a function it does
  not have), `#CYCLE!` (a formula that depends on itself), `#NUM!`,
  `#ERROR!` (a formula not written correctly).
- To keep a number as text, start it with `'`.

| Keys | |
|---|---|
| arrows, Tab, PgUp, PgDn | move |
| Home, End | column A (twice: A1), the last column used in the row |
| Enter | change what is in the cell |
| Del, Backspace | empty it |
| Ctrl+K, Ctrl+P | cut, copy the cell |
| Ctrl+U | put it in the chosen cell, its cell names moved to match |
| Ctrl+D, Ctrl+R | copy the cell down to a row, across to a column |
| Ctrl+G or F5 | go to a cell |
| Ctrl+W, Ctrl+F | a column's width, its decimal places |
| Ctrl+S or F2 | save |
| Ctrl+O or F3 | open a sheet |
| Ctrl+N | a new sheet |
| Ctrl+E | save the values only, for another program |
| F1 | the keys |
| Esc | leave (asking to save the changes) |

The sheet works everything out again after each change, a formula after
the cells it uses. A CSV file keeps the formulas, but not the widths or
decimal places. Up to 600 cells can be filled, with 16 KB of text between
them.
