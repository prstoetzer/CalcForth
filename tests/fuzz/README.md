# Fuzzing the decoders

`make fuzz` builds CalcForth for the host with the address and
undefined-behaviour sanitizers (`build/asan/calcforth`, as `make
check-asan` uses) and feeds it damaged copies of the files here: each
round writes 100 copies of seeds with bits flipped, bytes changed, numbers
set to edge values, and pieces cut, copied or dropped, and loads them all
with `IMAGE-SIZE`, `IMAGE-DRAW` (and `IMAGE-PART`), `MOD-PLAY`,
`MIDI-PLAY`, `MP3-PLAY`, `WAV-PLAY`, the `VIDEO-` words or `INFLATE`, each
under `CATCH`. A round that crashes is replayed a file at a time, and the
file that crashed is kept in `build/fuzz/crashes` with the sanitizer's
report. Run more rounds with `make fuzz ROUNDS=200`.

In the sanitizer build the decoders take their buffers from `malloc`
rather than the Forth heap (`CALCFORTH_SANITIZE`), so that reading or
writing past the end of one is caught.

The seeds are made-up files: the test pictures, sounds and film from
`tests/apps/data`; small pictures drawn with Pillow (gradients and
squares) in each PNG colour type and bit depth, with a palette and
transparency, BMPs in each mode, an animated and an interlaced GIF, and
JPEGs that are baseline, progressive, grey, CMYK, with restart markers
and with 4:2:2 and 4:4:4 sampling; WAV tones written with Python's
`wave` module; and a short MOD tune written byte by byte.

A file that once crashed the firmware belongs in `tests/apps/data/damaged`
with a check in the test files, so that the fix stays in place.
