# Files

The folders and files on the SD card: go through the folders, read a file
as text or as bytes, edit it, copy, rename, move and delete, and make
folders. Open it from the Files tile of the [menu](../README.md), or on
its own:

```forth
INCLUDE apps/files/filer.fs
FILER
```

![The apps folder](images/filer.png)

It starts in the folder CalcForth started in (`./`, which is `/forth` on
the PicoCalc). Folders come first, in blue, with each file's size and the
date it was last changed.

| Key | What it does |
|---|---|
| Up, Down | choose a folder or file |
| Enter | go into a folder, or read a file as text |
| Backspace, Left | the folder above |
| V, H, E | a file as text, as bytes (hex and characters), or in the text editor |
| C | copy a file, to a new name or into a folder |
| R | rename, or move into another folder |
| D, Del | delete a file, or an empty folder (it asks first) |
| N | make a new folder |
| S | sort by name, size or date |
| I | a file's size and date |
| F1 | the keys |
| Esc | leave |

Files needs CalcForth 1.2.4 or later: it reads the folders with the
firmware's `DIR-OPEN`, `DIR-READ`, `DIR-INFO` and `DIR-CLOSE` (see the
[manual](../../docs/MANUAL.md#6-files)), which programs of your own can use
too.
