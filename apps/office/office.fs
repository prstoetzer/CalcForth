\ office.fs -- a menu of the office programs: a text editor, a
\ spreadsheet, a calendar and a to-do list. Each is loaded from the SD
\ card when chosen and forgotten when it ends.
\   INCLUDE apps/office/office.fs   then   OFFICE
\ Each can also be loaded on its own: INCLUDE apps/office/editor.fs  EDITOR

REQUIRE apps/lib/require.fs
REQUIRE apps/lib/screen.fs
REQUIRE apps/lib/files.fs
REQUIRE apps/lib/launch.fs
DECIMAL

CREATE OFFICE-MENU
  ," " ," Office" ," "
  ," editor" ," Text editor" ," notes, programs, any text file"
  ," spreadsheet" ," Spreadsheet" ," numbers and formulas, as CSV"
  ," " ," Planning" ," "
  ," calendar" ," Calendar" ," months, events, birthdays"
  ," todo" ," To-do list" ," tasks, priorities, due dates"
  0 C, 0 C, 0 C,

: OFFICE ( -- )  OFFICE-MENU S" apps/office/" S" Office" LAUNCHER ;
