# Working on CalcForth

How the source is laid out, how to build and test it, how to add a word,
and how a release is made. The [README](../README.md) has the short
version of building; the [manual](MANUAL.md) describes what the words do.

## The source

| Folder | What is in it |
|---|---|
| `src/core` | the Forth system, the same on every board: the virtual machine (`vm.c`), the interpreter and compiler, the dictionary, the word sets (`words_*.c`), the console and terminal emulation, the editor, graphics, the picture, sound and video decoders, `INFLATE`, the options, the keyboard layouts |
| `src/forth` | `core.fs`, Forth source compiled into the firmware and run at start-up (`HELP`, `.ABOUT`, `JOBS`) |
| `src/pico` | the PicoCalc: start-up, the screen, the keyboard controller, the SD card, sound on the PWM, PSRAM, USB (`usb_drive.c`), the pins and buses, PIO, flash |
| `src/host` | the same interfaces on a Linux computer: a screen kept in memory (saved as PNG), sound rendered but not played, files in a folder, stand-ins for the hardware |
| `src/net` | the Pico 2 W's network: lwIP and mbedTLS glue, sockets as file ids, HTTP, TLS, NTP, telnet, the SSH client and SFTP server, and Bluetooth (BTstack) |
| `apps` | the apps and their libraries, copied to `/forth/apps` on the SD card (each folder has a guide) |
| `docs` | the manual, the book (`docs/book`, with its PDF builder), this guide, the hardware checklist, reporting a problem |
| `examples` | `selftest.fs` and other programs |
| `tools` | `fs2c.py` (core.fs into C), `release.py`, `make-epub.py`, `make-apps-zip.py`, `make-site.py` (the website), `screenshots.py` (pictures for the guides and the website), `gen_layouts.py` (the keyboard layouts' tables), and `picocalc.py` and `picocalc_mcp.py` for a computer |
| `site` | the website's own pages and its style, script and pictures (below) |
| `tests` | the test suites (below) |

The firmware is built with the Pico SDK's CMake (`CMakeLists.txt`), the host
builds with the `Makefile`. Both compile the same `src/core`; a board adds
`src/pico` (and `src/net` on the Pico 2 W), a host build `src/host` (and
`src/net` for `host-net`).

## Building

```sh
make host            # build/host/calcforth, 64-bit cells
make host32          # build/host32/calcforth, 32-bit cells like the PicoCalc's
export PICO_SDK_PATH=/path/to/pico-sdk
make host-net        # the network code on a TAP interface (run as root)
./build.sh           # the three UF2 files, into dist/
```

`build/host32/calcforth` is the one to measure memory with: its cells and
its dictionary use are the PicoCalc's (the 64-bit builds use about twice
the dictionary for the same program). The host build's options (`-q`, `-e`,
`-s`, `-i`) and its words of its own are in the manual's last section.
Environment variables stand in for hardware the computer does not have:
`CALCFORTH_UART4` (a pty for the UART on GP4 and GP5), `CALCFORTH_OPTIONS`
(the options file), `CALCFORTH_BIOS_CLOCK` (seconds since 1970, as the
custom keyboard BIOS's clock), `CALCFORTH_ADC_FILE` (16-bit samples for
`ADC-CAPTURE`; otherwise a 1 kHz sine), and `CALCFORTH_ADC_REALTIME` (the
capture takes as long as the chip's would). `tools/screenshots.py` makes
the guides' pictures of the newer programs from the host builds this way.

## Testing

| Command | What it runs | Needs |
|---|---|---|
| `make test` | the Forth-2012 test suite on 32- and 64-bit builds, the apps' checks (`tests/apps/run.sh`), typing ahead into a busy console, the Terminal on a pty, file transfers against `lrzsz` and Kermit, the computer's tool, the updater, the tutor, background jobs at the prompt, rig control on a pty, the keyboard layouts | gcc with 32-bit support; `lrzsz` and `gkermit` for the transfers |
| `make test-book` | every example in the book, typed in order, against the output the book shows | |
| `make check-asan` | the suites on a build with the address and undefined-behaviour sanitizers, the decoders' buffers each from `malloc` | |
| `make fuzz` | damaged copies of `tests/fuzz/seeds` (pictures, sounds, films, DEFLATE) through the sanitizer build; `ROUNDS=` sets how many | |
| `make test-net` | DNS, NTP, HTTP and HTTPS, TLS, telnet, SSH, SFTP (client and server), MQTT, mail, the AI chat, the updater and the Internet apps, against local servers on the TAP link | root, `PICO_SDK_PATH`, Python's `cryptography` |
| `make test-emu` | the RP2040 firmware in the rp2040js emulator: the hardware words, PIO programs and the self-test | `PICO_SDK_PATH`, node and npm |

The apps' checks drive the programs as a person would, feeding keys and
reading the screen, and compare libraries with reference values (SGP4
against Python's `sgp4`, for one). Screenshots for the guides come from the
host build too (`-s file.png`, or `SCREENSHOT`); use made-up data in them,
and say so in the picture's caption.

`.github/workflows/ci.yml` runs `make test`, `make test-book`,
`make check-asan` and `make fuzz` on every push, builds the UF2 files and
runs them in the emulator; when a release is published on GitHub it builds
the release's files and attaches them.

What none of this can show is listed in the
[hardware checklist](HARDWARE-CHECKLIST.md): go through it for each release
on a PicoCalc.

## Adding a word in C

1. Write the word as a `static void w_name(void)` that takes its arguments
   with `pop()` (and `fpop()` for floats) and leaves its results with
   `push()`, in the `words_*.c` file of its word set. Put the stack effect
   in a comment: `/* NAME ( a b -- c ) what it does */`.
2. Add it to that file's `cword_t` table: `{"NAME", w_name, 0}`, or with
   `IC` for an immediate, compile-only word. A new table is listed in
   `word_tables[]` in `src/core/boot.c`.
3. Throw errors with `forth_throw(ERR_...)`, or `forth_throw_msg()` with a
   message that says what was wrong; return iors from words that do
   input and output rather than throwing. A new error code goes in
   `forth.h` and in the manual's table of errors.
4. Hardware goes behind a function in `hal.h` or `hw.h`, written for the
   Pico in `src/pico` and for the computer in `src/host` (a stand-in that
   lets the word be tested, or -21 for "not here").
5. Document it in the manual's table for its section; `tests` should
   exercise it on the host builds.

There is room for 704 words in C on the RP2040 and 960 on the RP2350; `.FREE`
shows how many are used (about 650 on the RP2040, 750 on the Pico 2 W).
Each word's name also takes room in the dictionary, which the Pico has
least of: 92 KB free at start of 112 KB. Prefer C for anything sizeable that
is always loaded, since C costs flash, not dictionary.

## Adding Forth to the firmware

`src/forth/core.fs` is compiled at every start-up, into the dictionary
everyone shares, so keep it small: a word only belongs there if it must be
at the prompt on every board. Larger Forth goes in the apps library
(`apps/lib`), which programs load with `REQUIRE`. A word used only inside
a library goes in that library's own word list, so it does not get in the
way of the user's names.

## Writing apps and their guides

Each app is a file in its folder with a header comment (what it does, how
to start it, its keys) and an entry in its folder's menu and guide. Apps
load libraries with `REQUIRE apps/lib/name.fs` and must leave the
dictionary as they found it (the menus forget each program with `MARKER`,
and a library that keeps heap memory gives a word to free it, which
`require.fs`'s hooks run). Check what an app takes with `build/host32`: the
memory tables in `apps/README.md` and each guide say what fits on a Pico.

The documentation uses British spelling and plain words, and no em dashes;
stack effects follow the standard's notation. Every word a user can call is
in the manual, and every app in its folder's guide. Pictures in the guides
show only made-up data; `tools/screenshots.py` makes those of the newer
programs from the host builds, typing at them as a person would.

## The website

`make site` makes the website in `build/site` from the same Markdown that
GitHub shows, with `tools/make-site.py` (Python's `markdown` and
`beautifulsoup4`): the manual and the book a page a chapter, a page for
each app's guide, the developers' documents and the changes, an index of
the words in the manual's and the library's tables, a page of every
picture, and a search box. Links between the documents become links
between the pages, and links to other files go to them on GitHub.
`make check-site` then follows every link and picture inside the site,
and the CI workflow runs it, so a link that leads nowhere fails the build.

`site/` holds what is the site's own: the home page (`index.html`), the
pages on getting started, downloads, questions, the status and the
licence (Markdown, which can take a section of another document with
`{{include README.md#installing}}`), and `assets/` with the style, the
script and the pictures. `tools/screenshots.py hero` records the screen the
home page types on (`hero.png`, `hero.json` and `hero-final.png`), and
`tools/make-site.py --og` the picture a link to the site shows (`og.png`).
The colours are CalcForth's own, and Forth is coloured as the screen editor
colours it.

`.github/workflows/pages.yml` publishes the site with GitHub Pages on each
push to main that changes the documents, once the repository's Pages
source (Settings, Pages) is "GitHub Actions".

## Making a release

1. Put the version in `src/core/forth.h` (`CALCFORTH_VERSION`), in
   `CMakeLists.txt` (`pico_set_program_version`), twice in
   `docs/book/README.md`, and as a heading in `CHANGELOG.md`;
   `python3 -I tools/release.py check` confirms they agree.
2. Run the suites (`make test`, `make check-asan`, `make test-net`,
   `make test-emu`) and commit.
3. `make release` builds everything a release carries into `dist/`: the
   three UF2 files, `calcforth-apps.zip` (the apps as committed, the EPUB
   books and `apps/MANIFEST.txt`), the book's PDF, `selftest.fs`,
   `calcforth-manifest.txt` (each file's SHA-256 and size, which the
   updater on the PicoCalc reads first) and `SHA256SUMS`.
4. Make the release in GitHub's page, with the tag `v` and the version,
   and attach the files from `dist/` (the CI workflow attaches its own
   build of them when the release is published).
