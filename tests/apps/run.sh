#!/bin/sh
# Check the apps libraries against reference values with a host build:
#   tests/apps/run.sh build/host32/calcforth
# Runs from the repository root, where the apps folder is.
set -e
FORTH=$(realpath "$1")
cd "$(dirname "$(realpath "$0")")/../.."
OUT=$("$FORTH" -q tests/apps/check.fs -e BYE < /dev/null 2>&1)
echo "$OUT" | tail -15
echo "$OUT" | grep -q "apps library checks: .* 0 failed" || { echo "apps library checks FAILED"; exit 1; }
! echo "$OUT" | grep -q "FAIL\|?"
OUT=$("$FORTH" -q tests/apps/office.fs -e BYE < /dev/null 2>&1)
echo "$OUT" | tail -5
echo "$OUT" | grep -q "office checks: .* 0 failed" || { echo "office checks FAILED"; exit 1; }
! echo "$OUT" | grep -q "FAIL\|?"
