# Test data

Made-up files for `tests/apps/radio.fs`:

- `cty-sample.dat`: a few entities in the format of AD1C's country file,
  cty.dat, with an exact call (`=KH6ZZ`) and a prefix with its own zones
  (`VY1(1)[2]`). It is not the real file, which is not part of CalcForth.
- `qrz-*.xml`: answers in the form QRZ.com's XML service gives them: a
  login, a record for a made-up station (W9XYZ), a call not found and a
  session that has run out. No real login or record is in them.

Made-up files for `tests/apps/sound.fs`:

- `tone.mp3`: half a second of a 440 Hz sine wave, mono, 44.1 kHz at
  64 kbit/s, with an ID3 tag whose title is "Test tone". It was made with
  ffmpeg (`ffmpeg -f lavfi -i sine=440:d=0.5 -b:a 64k -metadata
  title="Test tone" tone.mp3`).
- `two-notes.mid`: a Standard MIDI File, format 1 with three tracks and
  480 ticks a quarter note. Track 1 holds the tempo: 120 beats a minute,
  then 240 from one second on. Track 2 plays program 81 (a square lead):
  an A (note 69) for half a second, then an E (note 76) from 1 s to
  1.25 s. Track 3 plays a bass drum (note 36) on channel 10 at 0.5 s. It
  was written byte by byte from those events.

Made-up files for `tests/apps/images.fs`:

- `squares.png`, `squares.gif`, `squares.bmp`, `squares.jpg`: a picture
  32 pixels wide and 16 high, made with Pillow: four squares, red, green,
  blue and white, from left to right.
- `words.txt`, and `words.deflate`: the same text compressed as raw
  DEFLATE data (Python's zlib with no header), to check `INFLATE`.

Made-up files for `tests/apps/media.fs`:

- `book.zip`: a ZIP file shaped like an EPUB book, made with Python's
  `zipfile`: `mimetype` stored as it is, and `META-INF/container.xml`, a
  chapter `OEBPS/one.xhtml` (a heading, an entity, lists, a picture's
  description, a script, a dash) and `OEBPS/big.txt` (2000 numbered lines)
  compressed with DEFLATE.
- `colours.avi`: four frames, red, green, blue and white, 32 x 16 pixels,
  at 4 frames a second as Motion-JPEG, with a second of a 440 Hz tone as
  8000 Hz 16-bit PCM. The frames were drawn with Pillow and put together
  with ffmpeg (`ffmpeg -framerate 4 -i f%d.png -i tone.wav -c:v mjpeg
  -q:v 2 -pix_fmt yuvj420p -c:a pcm_s16le -ar 8000 -ac 1 -shortest
  colours.avi`).
