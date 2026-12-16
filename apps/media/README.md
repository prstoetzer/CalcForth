# Media

Music, a piano, a tracker for writing MOD songs, pictures, painting, videos
and books, from the SD card.
Open them from the Media tile of the [menu](../README.md), or on their own:

```forth
INCLUDE apps/media/media.fs
MEDIA
```

![The Media menu](images/media.png)

Each program is loaded when it is chosen and forgotten when it ends, and
each can be loaded by itself too (`INCLUDE apps/media/music.fs` then
`MUSIC`; `PIANO`, `TRACKER`, `PICTURES`, `PAINT`, `VIDEOS` and `BOOKS`
likewise).

They look for their files in folders at the top of the card, `/music`,
`/pictures`, `/videos` and `/books`, and start at the top of the card if
there is no such folder. Choosing a file works the same in each: Up, Down,
PgUp, PgDn, Home and End choose; Enter opens a folder or a file; Backspace
or Left goes up a folder; Esc leaves. Only the folders and the kinds of
file the program can use are shown.

## Music

MOD, MIDI, MP3 and WAV files, one after another through a folder: Enter
plays a file, then the rest of its folder.

![Playing a MOD (a made-up one)](images/music.png)

| Key | What it does |
|---|---|
| Space | pause, and go on |
| Left, Right | ten seconds back or on (in a MOD, the place in the song) |
| Up, Down | louder, quieter |
| N, P | the next file; the one before (or this one again from its start) |
| S | shuffle the folder, or not |
| R | repeat the folder, then the one file, then neither |
| I | more about the file: its kind, length, channels or bit rate |
| F1 | the keys |
| Esc | back to the files, where Tab comes back to the music and Esc stops it and leaves |

The screen shows the title and artist (from an MP3's ID3 tags, a WAV's
`INFO` list, a MOD's title or a MIDI file's text), the time, a bar of how
far it has played, and the level of each side.

- **MOD** files (ProTracker, with four to eight channels, and the old
  15-sample Soundtracker files) and **MIDI** files (format 0 and 1) are
  read into memory, so one has to fit: in the heap (48 KB on a Pico, 64 KB
  on a Pico 2 W, 128 KB on a Pico 2) or else in what is free of the
  dictionary. MIDI files are played on CalcForth's eight instruments (piano,
  electric piano, organ, strings, flute, square wave, plucked string and
  marimba) and its drums: each General MIDI instrument by the nearest of
  them.
- **MP3** files (MPEG-1, 2 and 2.5 layer III, at any bit rate) need a
  Pico 2 or Pico 2 W: the Pico's processor has no floating-point unit to
  decode them in time.
- **WAV** files: 8, 16 or 24-bit PCM, mono or stereo, at any rate.

MP3 and WAV files are played from the card as they go, so they can be any
length. The firmware's [sound words](../../docs/MANUAL.md#4-sound-and-video)
play the same files from programs of your own.

## Piano

The PicoCalc's keyboard as a musical keyboard, on CalcForth's eight
instruments or its drums.

![The piano](images/piano.png)

| Keys | What they play |
|---|---|
| Z S X D C V G B H N J M , L . ; / | C up to the E an octave and a third above: the white notes on the bottom row, the black ones (S D G H J L ;) on the row above |
| Q 2 W 3 E R 5 T 6 Y 7 U I 9 O 0 P | the same an octave higher |

Notes sound while their keys are held, as on a piano, and light on the
picture of the keyboard. The piano asks the keyboard which keys are down
(`KEY-DOWN?`); if the keyboard's firmware cannot say, a note stops when its
key stops repeating.

| Key | What it does |
|---|---|
| Left, Right | the instrument: piano, electric piano, organ, strings, flute, square wave, plucked string, marimba, drums |
| Up, Down | the octave |
| PgUp, PgDn | how hard the keys are struck |
| Space | hold the notes on, like a piano's sustain pedal, until it is pressed again |
| Enter | start and stop recording |
| Tab | play the recording back |
| F2, F3 | save the recording as a MIDI file; open one |
| F4, F5, F6 | a metronome; slower; faster |
| F1 | the keys |
| Esc | leave |

## Tracker

A tracker for writing songs as ProTracker MOD files, which the Music player
and other trackers play: four channels of notes in patterns of 64 rows,
played in the order of the song's list, with up to 31 samples. A new song
starts with nine sounds made by the tracker (square, pulse, saw, triangle,
sine, noise, kick, snare and hi-hat); others can come from WAV files.
Songs are saved in `/music`, and four-channel MODs open to be changed.

![A made-up song's first pattern](images/tracker.png) ![The samples a new song starts with](images/tracker-samples.png)

On the pattern, each channel has a note, a sample and an effect. The
bottom two rows of letters are a piano keyboard, as in the Piano: Z S X D C
V G B H N J M are C up to B, and Q 2 W 3 E R 5 T 6 Y 7 U I the octave
above, written with the sample chosen. On the sample and effect columns,
0-9 and A-F type hex digits.

| Key | What it does |
|---|---|
| arrows, Tab | move; the next channel |
| Home, End | the first and last row |
| Del or Backspace | clear what the cursor is on |
| - and = | the octave, 1 to 3 |
| [ and ] | the sample to write with |
| < and > | how many rows to step after a note (0 to 8) |
| PgUp, PgDn | the pattern before and after in the song |
| Space | play the pattern, or stop |
| Enter | play the song from here, or stop |
| F2 | the samples: Enter makes one of the nine sounds, W takes a WAV file, V volume, T fine tune, N name, L loop, U use it to write with |
| F3 | the song's list of patterns: Enter edits one, + and - change it, Ins adds a place, Del drops one |
| F4 | files: S save, O open, N new song, T title |
| F1 | the keys and the effects |
| Esc | leave (it asks first if the song has changed) |

The effects are ProTracker's: 0 arpeggio, 1 and 2 slides, 3 slide to the
note, 4 vibrato, A volume slide, B jump, C volume, D next pattern, E the
special ones, F speed or tempo. A WAV file (8 or 16 bits) becomes an 8-bit
sample from its first channel, its rate halved as often as needed to be no
faster than 24 kHz, and up to 64 KB of it.

## Pictures

JPEG, PNG, GIF and BMP files, one by one, closer up, or as a slide show.

![A picture (a made-up one)](images/pictures.png)

| Key | What it does |
|---|---|
| Right or PgDn, Left or PgUp | the next picture, the one before |
| Enter or +, - | closer (2, 4 and 8 times), and back |
| arrows | when closer, move about (PgUp and PgDn then change pictures) |
| 1, 0 | the picture's own pixels; the whole picture again |
| S | start and stop a slide show |
| I | the picture's name and size |
| F1 | the keys |
| Esc | back to the list |

A picture bigger than the screen is made smaller to fit it (a smaller one
is shown at its own size). JPEG files may be baseline (as most are), not
progressive; a GIF shows its first picture; PNG files may be of any kind,
and their transparent parts show black. Each picture is read from the card
as it is drawn, so its size does not matter.

## Paint

Draw pictures with the keyboard, and keep them as BMP files.

![Paint, drawing on a picture](images/paint.png)

| Key | What it does |
|---|---|
| arrows | move the cross (faster when held) |
| Space | use the tool |
| 1 to 9, 0 | the tools: pencil, brush, eraser, line, rectangle, ellipse, fill, spray, text, and the colour picker |
| C | choose the colour, from 32 |
| PgUp, PgDn | the size of the brush, eraser and spray |
| F | rectangles and ellipses filled, or not |
| U, R | undo and redo (20 steps with PSRAM) |
| N | start again |
| O | open a picture (BMP, PNG, GIF or JPEG) |
| S | save as a BMP file (in `/pictures` if the card has it) |
| F1 | the keys |
| Esc | leave |

The pencil, brush, eraser and spray draw while their pen is down: Space
puts it down, and up again. A line, rectangle or ellipse goes from where
Space was pressed to where it is pressed again (Esc gives up).

## Videos

AVI files with Motion-JPEG pictures and PCM sound.

![A video (a made-up one)](images/videos.png)

| Key | What it does |
|---|---|
| Space | pause, and go on |
| Left, Right | ten seconds back or on |
| Up, Down | louder, quieter |
| I | keep the time showing |
| F1 | the keys |
| Esc | back to the list |

Make videos for it on a computer with [ffmpeg](https://ffmpeg.org):

```sh
ffmpeg -i film.mp4 -vf "scale=320:-2,fps=15" -c:v mjpeg -q:v 5 \
       -c:a pcm_s16le -ar 22050 -ac 1 film.avi
```

A Pico 2 keeps up with 320 x 240 at 15 frames a second, a Pico with
240 x 180 at 12 (`scale=240:-2,fps=12`). Frames that come too late are
left out, so the sound plays on at its own pace. The
[manual](../../docs/MANUAL.md#videos) has more.

## Books

EPUB books and plain text files, to read a page at a time, with a list of
the chapters, words to find, and the place kept for next time.

![Reading a book (a made-up one)](images/books.png)

| Key | What it does |
|---|---|
| Space, PgDn or Right; PgUp or Left | the next page; the one before |
| Up, Down | a line |
| Home, End | the start and the end |
| S | the chapters, to choose one |
| [ and ] | the chapter before and after |
| F, N | find words; find them again |
| Esc | back to the list of books |

The first time an EPUB book is opened, its chapters are made into one text
file, in a folder `.text` beside the book; that takes a few seconds, and
after that the book opens at once, where it was left. EPUB 2 and 3 books
without DRM can be read: their text, headings and lists, and the
descriptions of their pictures (not the pictures themselves). Letters the
PicoCalc's fonts do not have are shown as the nearest they do.

A Pico or a Pico 2 W can hold the pages of a book of about 1.5 MB of text,
a Pico 2 twice that; beyond it, the book stops early and says so. A book's
list of parts and its table of contents are read from the book a piece at a
time, so one of hundreds of chapters opens as a short one does; the lists
take about 90 bytes of the heap for each part.

## Memory

The media menu loads the libraries the programs share, and with the main
menu takes 22 KB of the dictionary. Then the book reader takes 56 KB more,
the tracker 37 KB, the piano and the music player 20 KB, painting 15 KB,
and pictures and videos 4 KB, so all of them fit on a Pico, which has 92 KB
free. The music
player keeps a MOD or MIDI file in the heap (or else the dictionary), and
choosing a file keeps up to 300 names of a folder in 14 KB of the heap.
