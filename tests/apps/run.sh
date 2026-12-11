#!/bin/sh
# Check the apps libraries against reference values, and the programs'
# own working, with a host build:
#   tests/apps/run.sh build/host32/calcforth
# Runs from the repository root, where the apps folder is. Needs python3,
# to make the Z-machine's test stories.
set -e
FORTH=$(realpath "$1")
cd "$(dirname "$(realpath "$0")")/../.."
# the standard OPTION settings, whatever ~/.calcforth-options holds
CALCFORTH_OPTIONS=$(mktemp -u /tmp/calcforth-options.XXXXXX)
export CALCFORTH_OPTIONS
trap 'rm -f "$CALCFORTH_OPTIONS"' EXIT
OUT=$("$FORTH" -q tests/apps/check.fs -e BYE < /dev/null 2>&1)
echo "$OUT" | tail -15
echo "$OUT" | grep -q "apps library checks: .* 0 failed" || { echo "apps library checks FAILED"; exit 1; }
! echo "$OUT" | grep -q "FAIL\|?"
OUT=$("$FORTH" -q tests/apps/office.fs -e BYE < /dev/null 2>&1)
echo "$OUT" | tail -5
echo "$OUT" | grep -q "office checks: .* 0 failed" || { echo "office checks FAILED"; exit 1; }
! echo "$OUT" | grep -q "FAIL\|?"
STORIES=$(mktemp -d)
trap 'rm -rf "$STORIES" "$CALCFORTH_OPTIONS"' EXIT
python3 tests/apps/zasm.py "$STORIES"
OUT=$("$FORTH" -q -e "CREATE ZSTORIES 100 ALLOT S\" $STORIES\" ZSTORIES PLACE" tests/apps/programs.fs -e BYE < /dev/null 2>&1)
echo "$OUT" | tail -5
echo "$OUT" | grep -q "programs checks: .* 0 failed" || { echo "programs checks FAILED"; exit 1; }
! echo "$OUT" | grep -q "FAIL\|?"
OUT=$("$FORTH" -q -e "CREATE SCRATCH 100 ALLOT S\" $STORIES\" SCRATCH PLACE" tests/apps/radio.fs -e BYE < /dev/null 2>&1)
echo "$OUT" | tail -5
echo "$OUT" | grep -q "radio checks: .* 0 failed" || { echo "radio checks FAILED"; exit 1; }
! echo "$OUT" | grep -q "FAIL\|?"
OUT=$("$FORTH" -q -e "CREATE SCRATCH 100 ALLOT S\" $STORIES\" SCRATCH PLACE" tests/apps/sound.fs -e BYE < /dev/null 2>&1)
echo "$OUT" | tail -5
echo "$OUT" | grep -q "sound checks: .* 0 failed" || { echo "sound checks FAILED"; exit 1; }
! echo "$OUT" | grep -q "FAIL\|?"
OUT=$("$FORTH" -q -e "CREATE SCRATCH 100 ALLOT S\" $STORIES\" SCRATCH PLACE" tests/apps/images.fs -e BYE < /dev/null 2>&1)
echo "$OUT" | tail -5
echo "$OUT" | grep -q "image checks: .* 0 failed" || { echo "image checks FAILED"; exit 1; }
! echo "$OUT" | grep -q "FAIL\|?"
OUT=$("$FORTH" -q -e "CREATE SCRATCH 100 ALLOT S\" $STORIES\" SCRATCH PLACE" tests/apps/media.fs -e BYE < /dev/null 2>&1)
echo "$OUT" | tail -5
echo "$OUT" | grep -q "media checks: .* 0 failed" || { echo "media checks FAILED"; exit 1; }
! echo "$OUT" | grep -q "FAIL\|?"
OUT=$("$FORTH" -q -e "CREATE SCRATCH 100 ALLOT S\" $STORIES\" SCRATCH PLACE" tests/apps/hardware.fs -e BYE < /dev/null 2>&1)
echo "$OUT" | tail -5
echo "$OUT" | grep -q "hardware checks: .* 0 failed" || { echo "hardware checks FAILED"; exit 1; }
! echo "$OUT" | grep -q "FAIL\|?"
"$FORTH" -q tests/apps/pio-v1.fs -e BYE < /dev/null 2>&1 | diff - tests/apps/pio-v1.txt || { echo "PIO version 1 listing FAILED"; exit 1; }
echo "PIO version 1 listing: as pioasm makes it"
OUT=$("$FORTH" -q tests/apps/options.fs -e BYE < /dev/null 2>&1)
echo "$OUT" | tail -5
echo "$OUT" | grep -q "options checks: .* 0 failed" || { echo "options checks FAILED"; exit 1; }
! echo "$OUT" | grep -q "FAIL\|?"
