#!/usr/bin/env python3
"""Run the book's examples on a host build and compare what they print with
what the book says they print.

    python3 tests/book/check.py build/host32/calcforth [-v]

The book shows output as a comment after the line, "\\ → 42". Every Forth
listing in docs/book/README.md is typed into one CalcForth session, in the
book's order, as a reader would type it; each line with an arrow is
bracketed by markers, and what it printed between them must match the
comment (spaces aside). Lines in skip.txt are typed but not compared: their
comment describes the result rather than quoting it, or the result depends
on the hardware, the time or the network.
"""
import os
import re
import subprocess
import sys
import tempfile

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
BOOK = os.path.join(ROOT, 'docs', 'book', 'README.md')
SKIP = os.path.join(os.path.dirname(os.path.abspath(__file__)), 'skip.txt')
ANSI = re.compile(r'\x1b\[[0-9;?]*[A-Za-z]')


# A listing whose first line says it waits for keys, runs until Brk, or needs
# a PicoCalc, a Pico 2 W, wiring or files on the card is not typed at all.
# One that needs words from the chapter is: the session has them by then.
NOT_HERE = re.compile(r'^\\ (Runs until|Waits|On a |Needs (?!.*from (the chapter|Chapter)))')


def listings():
    """(line number, text, typed) of every line inside ```forth listings."""
    out, inside, typed = [], False, True
    with open(BOOK, encoding='utf-8') as f:
        for n, line in enumerate(f, 1):
            line = line.rstrip('\n')
            if line.startswith('```'):
                inside = line.strip() == '```forth'
                first = True
                continue
            if inside:
                if first:
                    typed = not NOT_HERE.match(line)
                    first = False
                out.append((n, line, typed))
    return out


def skipped():
    """skip.txt: "N why" leaves line N uncompared; "x N why" or "x N-M why"
    does not type those lines at all (they wait for a key, run until Brk,
    or need hardware the host build does not have)."""
    compare, untyped = set(), set()
    if os.path.exists(SKIP):
        with open(SKIP, encoding='utf-8') as f:
            for line in f:
                m = re.match(r'\s*(x\s+)?(\d+)(?:-(\d+))?', line)
                if m:
                    lo = int(m.group(2))
                    hi = int(m.group(3) or lo)
                    (untyped if m.group(1) else compare).update(range(lo, hi + 1))
    return compare, untyped


def norm(t):
    return ' '.join(t.split())


def main():
    forth = os.path.realpath(sys.argv[1])
    verbose = '-v' in sys.argv
    lines, (skip, untyped) = listings(), skipped()
    lines = [(n, line) for n, line, typed in lines if typed and n not in untyped]
    script, checks = [], {}
    i = 0
    while i < len(lines):
        n, line = lines[i]
        code, arrow, want = line.partition('\\ →')
        wants = [want.strip()] if arrow else []
        # lines holding only an arrow go on with the output of the line above them
        j = i + 1
        while j < len(lines) and lines[j][0] == lines[j - 1][0] + 1:
            c2, a2, w2 = lines[j][1].partition('\\ →')
            if not a2 or c2.strip():
                break
            wants.append(w2.strip())
            j += 1
        if wants and code.strip() and n not in skip:
            checks[n] = ' '.join(wants)
            script += ['.( <<<%d>>>)' % n, code, '.( <<</%d>>>)' % n]
        elif code.strip() or not arrow:
            script.append(code if arrow else line)
        i = j
    script.append('BYE')
    if '--dump' in sys.argv:   # the session as it is typed, to run by hand
        with open(sys.argv[sys.argv.index('--dump') + 1], 'w', encoding='latin-1', errors='replace') as f:
            f.write('\n'.join(script) + '\n')
        return
    work = tempfile.mkdtemp()
    # the book's times are a PicoCalc's, whose clock starts in UTC
    env = dict(os.environ, CALCFORTH_OPTIONS=os.path.join(work, 'options'), TZ='UTC')
    try:
        p = subprocess.run([forth, '-q'], input='\n'.join(script).encode('latin-1', 'replace') + b'\n',
                           capture_output=True, cwd=work, env=env, timeout=1200)
        raw = p.stdout
    except subprocess.TimeoutExpired as e:
        raw = e.stdout or b''
        last = re.findall(rb'<<<(\d+)>>>', raw)
        print('the session did not finish: it was still running after line %s' % (last[-1].decode() if last else '?'))
    out = ANSI.sub('', raw.decode('latin-1'))
    passed = failed = 0
    for n, want in checks.items():
        m = re.search(r'<<<%d>>>(.*?)<<</%d>>>' % (n, n), out, re.S)
        got = m.group(1) if m else '(no output: the session stopped before this line)'
        if norm(got) == norm(want):
            passed += 1
        else:
            failed += 1
            print('line %d: the book says %r, CalcForth printed %r' % (n, want, norm(got)))
    if verbose:
        print(out[-3000:])
    print('book examples: %d passed, %d failed, %d not compared, %d lines not typed' % (passed, failed, len(skip), len(untyped)))
    sys.exit(1 if failed else 0)


if __name__ == '__main__':
    main()
