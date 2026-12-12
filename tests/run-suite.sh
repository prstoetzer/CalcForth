#!/bin/sh
# Run the Forth-2012 test suite (Gerry Jackson et al.) against a host build.
#   tests/run-suite.sh build/host32/calcforth
# The suite is fetched into tests/forth2012-test-suite on first use.
set -e
FORTH=$(realpath "$1")
HERE=$(dirname "$(realpath "$0")")
SUITE=${SUITE:-$HERE/forth2012-test-suite}
if [ ! -d "$SUITE" ]; then
    git clone --depth 1 https://github.com/gerryjackson/forth2012-test-suite.git "$SUITE"
fi
WORK=$(mktemp -d)
CALCFORTH_OPTIONS=$WORK/options # the standard OPTION settings
export CALCFORTH_OPTIONS
cp -r "$SUITE/src/." "$WORK/"
cd "$WORK"
echo "== $FORTH"
"$FORTH" -q -x runtests.fth < /dev/null 2>&1 | tee "$WORK/output.txt" | tail -40
# the report must be there, with no errors (so that CI can rely on it)
grep -q "Forth tests completed" "$WORK/output.txt" || { echo "FAILED: the suite did not finish"; exit 1; }
grep -Eq "^Total +0 *$" "$WORK/output.txt" || { echo "FAILED: the suite found errors"; exit 1; }
echo "== floating point tests"
cd "$WORK/fp"
for t in ak-fp-test.fth fatan2-test.fs ieee-arith-test.fs ieee-fprox-test.fs fpzero-test.4th fpio-test.4th to-float-test.4th; do
    echo "-- $t"
    "$FORTH" -q -x -e 'S" ttester.fs" INCLUDED' -e "S\" $t\" INCLUDED" -e '[DEFINED] #ERRORS [IF] #ERRORS @ . CR [THEN]' < /dev/null > "$WORK/fp.txt" 2>&1 || true
    tail -6 "$WORK/fp.txt"
    grep -q "End of $t" "$WORK/fp.txt" || { echo "FAILED: $t did not finish"; exit 1; }
    if grep -Eq "#ERRORS: *[1-9]|INCORRECT RESULT|WRONG NUMBER" "$WORK/fp.txt"; then echo "FAILED: $t found errors"; exit 1; fi
done
cd /
rm -rf "$WORK"
echo "== Forth-2012 suite: no errors"
