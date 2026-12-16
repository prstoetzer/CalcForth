# CalcForth host build (Linux) for development and testing.
#   make            64-bit host binary  build/host/calcforth
#   make host32     32-bit host binary  build/host32/calcforth (same cell size as the Pico)
#   make test       run the Forth-2012 test suites, the apps library checks and the
#                   console typing-ahead checks (tests/paste.py) with both
#   make test-apps  just the apps library checks (tests/apps)
#   make host-net   host binary with Wi-Fi simulated over a TAP device (needs PICO_SDK_PATH, root)
#   make test-net   network tests against local servers on that TAP device
#   make test-book  the book's examples against the output the book shows
#   make check-asan the test suites on a build with the address and undefined-behaviour sanitizers
#   make fuzz       damaged pictures, sounds and films through that build (ROUNDS=20)
#   make test-emu   the RP2040 firmware in the rp2040js emulator (needs PICO_SDK_PATH, node)
#   make firmware   build the PicoCalc UF2 files (needs PICO_SDK_PATH)
#   make book       the tutorial book as a PDF, build/book/programming-the-picocalc-in-forth.pdf
#   make release    every file a release attaches, in dist/, with SHA256SUMS (commit first)

CC      ?= gcc
CFLAGS  ?= -O2 -g -Wall -Wextra -Wno-unused-parameter -Wno-sign-compare -std=gnu11 -fwrapv -DCALCFORTH_MP3
SRC_CORE := $(wildcard src/core/*.c)
SRC_HOST := $(wildcard src/host/*.c)
FORTH_SRC := src/forth/core.fs

all: host

build/gen/core_fs.c: $(FORTH_SRC) tools/fs2c.py
	@mkdir -p build/gen
	python3 -I tools/fs2c.py $@ $(FORTH_SRC)

build/host/calcforth: $(SRC_CORE) $(SRC_HOST) build/gen/core_fs.c src/core/*.h
	@mkdir -p build/host
	$(CC) $(CFLAGS) -Isrc/core -o $@ $(SRC_CORE) $(SRC_HOST) build/gen/core_fs.c -lm

build/host32/calcforth: $(SRC_CORE) $(SRC_HOST) build/gen/core_fs.c src/core/*.h
	@mkdir -p build/host32
	$(CC) -m32 -msse2 -mfpmath=sse $(CFLAGS) -Isrc/core -o $@ $(SRC_CORE) $(SRC_HOST) build/gen/core_fs.c -lm

host: build/host/calcforth
host32: build/host32/calcforth

# ---- host build with networking, for testing the Pico 2 W code ----
# Uses lwIP and mbedTLS from the Pico SDK and a TAP interface (run as root).
HN      := build/host-net
LWIP    := $(PICO_SDK_PATH)/lib/lwip
MBED    := $(PICO_SDK_PATH)/lib/mbedtls
LWIP_SRC := $(wildcard $(LWIP)/src/core/*.c) $(wildcard $(LWIP)/src/core/ipv4/*.c) \
            $(LWIP)/src/netif/ethernet.c $(LWIP)/src/apps/altcp_tls/altcp_tls_mbedtls_mem.c
MBED_SRC := $(wildcard $(MBED)/library/*.c)
NETINC  := -Isrc/net -I$(LWIP)/src/include -I$(LWIP)/contrib/ports/unix/port/include \
           -I$(LWIP)/src/apps/altcp_tls -I$(MBED)/include -DMBEDTLS_CONFIG_FILE='"cf_mbedtls_config.h"'
NETLIB_OBJ := $(patsubst $(LWIP)/%.c,$(HN)/lwip/%.o,$(LWIP_SRC)) \
              $(patsubst $(MBED)/%.c,$(HN)/mbedtls/%.o,$(MBED_SRC)) $(HN)/altcp_tls_mbedtls.o
NET_SRC := $(wildcard src/net/net_*.c) src/net/ssh.c src/net/ed25519.c

$(HN)/lwip/%.o: $(LWIP)/%.c src/net/lwipopts.h
	@mkdir -p $(dir $@)
	@$(CC) -O2 -w $(NETINC) -c $< -o $@
$(HN)/mbedtls/%.o: $(MBED)/%.c src/net/cf_mbedtls_config.h
	@mkdir -p $(dir $@)
	@$(CC) -O2 -w $(NETINC) -c $< -o $@
$(HN)/altcp_tls_mbedtls.o: $(PICO_SDK_PATH)/src/rp2_common/pico_lwip/altcp_tls_mbedtls.c
	@mkdir -p $(dir $@)
	@$(CC) -O2 -w $(NETINC) -c $< -o $@

$(HN)/calcforth: $(SRC_CORE) $(SRC_HOST) $(NET_SRC) build/gen/core_fs.c src/core/*.h src/net/*.h $(NETLIB_OBJ)
	@test -n "$(PICO_SDK_PATH)" || (echo "set PICO_SDK_PATH to a Pico SDK with lib/lwip and lib/mbedtls"; false)
	$(CC) $(CFLAGS) -DCALCFORTH_NET -Isrc/core $(NETINC) -o $@ $(SRC_CORE) $(SRC_HOST) $(NET_SRC) \
	    build/gen/core_fs.c $(NETLIB_OBJ) -lm

host-net: $(HN)/calcforth

# network tests on the TAP interface: needs root, python3 and openssl
test-net: host-net
	tests/net/run.sh $(HN)/calcforth

# the keyboard layouts' own checks, in C
build/kbdlayout_test: tests/c/kbdlayout_test.c src/core/kbdlayout.c src/core/kbdlayout.h src/core/kbdlayout_tables.h
	@mkdir -p build
	$(CC) $(CFLAGS) -Isrc/core -o $@ tests/c/kbdlayout_test.c src/core/kbdlayout.c

test: host host32 build/kbdlayout_test
	build/kbdlayout_test
	tests/run-suite.sh build/host32/calcforth
	tests/run-suite.sh build/host/calcforth
	tests/apps/run.sh build/host32/calcforth
	tests/apps/run.sh build/host/calcforth
	python3 tests/paste.py build/host32/calcforth
	python3 tests/paste.py build/host/calcforth
	python3 tests/apps/terminal_serial.py build/host/calcforth
	python3 tests/apps/transfer.py build/host/calcforth
	python3 tests/apps/host_tool.py build/host/calcforth
	python3 tests/apps/update_check.py build/host32/calcforth
	python3 tests/apps/files_page.py build/host/calcforth
	python3 tests/apps/tutor_keys.py build/host/calcforth
	python3 tests/apps/jobs_keys.py build/host32/calcforth
	python3 tests/apps/rig_serial.py build/host/calcforth

# the apps library checks on their own
test-apps: host host32
	tests/apps/run.sh build/host32/calcforth
	tests/apps/run.sh build/host/calcforth

# the book's examples, typed in order, against what the book says they print
# (several minutes: the examples' pauses take their real time)
test-book: host32
	python3 tests/book/check.py build/host32/calcforth

# ---- the sanitizers and fuzzing ----
# check-asan: the test suites on a host build with the address and
# undefined-behaviour sanitizers, the decoders' buffers taken from malloc so
# their ends are watched; fuzz: damaged copies of tests/fuzz/seeds through it
ASAN_FLAGS := -O1 -fsanitize=address,undefined -fno-sanitize-recover=all -fno-omit-frame-pointer -DCALCFORTH_SANITIZE
ASAN_ENV := ASAN_OPTIONS=detect_leaks=0 UBSAN_OPTIONS=print_stacktrace=1
ROUNDS ?= 20

build/asan/calcforth: $(SRC_CORE) $(SRC_HOST) build/gen/core_fs.c src/core/*.h
	@mkdir -p build/asan
	$(CC) $(CFLAGS) $(ASAN_FLAGS) -Isrc/core -o $@ $(SRC_CORE) $(SRC_HOST) build/gen/core_fs.c -lm

asan: build/asan/calcforth

check-asan: asan
	$(ASAN_ENV) tests/run-suite.sh build/asan/calcforth
	$(ASAN_ENV) tests/apps/run.sh build/asan/calcforth
	$(ASAN_ENV) python3 tests/paste.py build/asan/calcforth
	$(ASAN_ENV) python3 tests/apps/terminal_serial.py build/asan/calcforth
	$(ASAN_ENV) python3 tests/apps/transfer.py build/asan/calcforth
	$(ASAN_ENV) python3 tests/apps/update_check.py build/asan/calcforth

fuzz: asan
	$(ASAN_ENV) python3 -I tests/fuzz/fuzz_media.py build/asan/calcforth tests/fuzz/seeds build/fuzz $(ROUNDS)

# the RP2040 firmware in the rp2040js emulator: hardware words, PIO and the
# self-test (needs PICO_SDK_PATH, node and npm; tests/emu/README.md)
test-emu:
	@test -n "$(PICO_SDK_PATH)" || (echo "set PICO_SDK_PATH to build the RP2040 firmware"; false)
	cmake -S . -B build/pico -DPICO_BOARD=pico -DCMAKE_BUILD_TYPE=Release
	cmake --build build/pico -j"$$(nproc 2>/dev/null || echo 4)"
	tests/emu/run.sh build/pico/calcforth-pico.uf2

firmware:
	./build.sh

# the tutorial book as a PDF; the first run downloads the fonts (docs/book/pdf/README.md)
BOOK_PDF := build/book/programming-the-picocalc-in-forth.pdf
$(BOOK_PDF): docs/book/README.md $(wildcard docs/book/images/*) docs/book/pdf/build.py docs/book/pdf/book.css LICENSE
	python3 -I docs/book/pdf/build.py --fetch-fonts -o $@

book: $(BOOK_PDF)

# EPUB editions of the book, the manual, the apps' guides and the README, for
# the Books app (copy them to /books on the SD card) or any e-book reader
epub:
	python3 -I tools/make-epub.py -o build/epub

# the website, in build/site, as .github/workflows/pages.yml publishes it with
# GitHub Pages (tools/make-site.py; Python's markdown and beautifulsoup4);
# check-site then follows every link and picture inside it
site:
	python3 -I tools/make-site.py -o build/site

check-site:
	python3 -I tools/make-site.py -o build/site --check

# the apps for the SD card, with the EPUB editions in books/, as the release has it
apps-zip: epub
	python3 -I tools/make-apps-zip.py -o dist/calcforth-apps.zip

# everything a release attaches, in dist/: the UF2 files, the apps zip (the
# apps as committed, the EPUB books and apps/MANIFEST.txt), the book's PDF,
# the self-test, calcforth-manifest.txt for updates over the air, and
# SHA256SUMS. Commit first: the zip is made from HEAD. Needs PICO_SDK_PATH
# and the book's Python packages (docs/book/pdf/README.md).
release:
	python3 -I tools/release.py check
	rm -rf dist
	mkdir -p dist
	./build.sh
	$(MAKE) apps-zip book
	cp $(BOOK_PDF) examples/selftest.fs dist/
	python3 -I tools/release.py manifest dist
	python3 -I tools/release.py sums dist
	ls -l dist

clean:
	rm -rf build

.PHONY: all host host32 host-net test test-apps test-net test-book asan check-asan fuzz test-emu firmware book epub site check-site apps-zip release clean
