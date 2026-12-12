#!/usr/bin/env python3
"""Mutation fuzzing of CalcForth's file decoders on a sanitizer host build.

Usage: fuzz_media.py FORTH SEEDS WORK ROUNDS [BATCH] [SEED]
(make fuzz runs it on build/asan/calcforth with tests/fuzz/seeds)

Each round writes BATCH mutated copies of the seed files and runs one
CalcForth session over them, each file under CATCH.  A batch that crashes
(a sanitizer report, a signal, or no "BATCH DONE" line) is replayed a file
at a time to find the file, which is kept in WORK/crashes.
"""
import os, random, struct, subprocess, sys, shutil

FORTH, SEEDS, WORK = os.path.realpath(sys.argv[1]), sys.argv[2], os.path.realpath(sys.argv[3])
ROUNDS = int(sys.argv[4])
BATCH = int(sys.argv[5]) if len(sys.argv) > 5 else 100
random.seed(int(sys.argv[6]) if len(sys.argv) > 6 else 0)

KINDS = {'.png': 'FZ-IMG', '.jpg': 'FZ-IMG', '.gif': 'FZ-IMG', '.bmp': 'FZ-IMG', '.mod': 'FZ-MOD', '.mid': 'FZ-MID',
         '.mp3': 'FZ-MP3', '.wav': 'FZ-WAV', '.avi': 'FZ-AVI', '.deflate': 'FZ-INF'}
seeds = [(f, open(os.path.join(SEEDS, f), 'rb').read()) for f in sorted(os.listdir(SEEDS))
         if os.path.splitext(f)[1] in KINDS]
INTS = [0, 1, 2, 0x7f, 0x80, 0xff, 0x100, 0x7fff, 0x8000, 0xffff, 0x10000, 0x7fffffff, 0x80000000, 0xffffffff]

def mutate(b):
    b = bytearray(b)
    for _ in range(random.choice([1, 1, 2, 3, 4, 8, 16])):
        if not b:
            b = bytearray(os.urandom(16))
        i = random.randrange(len(b))
        r = random.random()
        if r < 0.30:
            b[i] ^= 1 << random.randrange(8)
        elif r < 0.50:
            b[i] = random.randrange(256)
        elif r < 0.72:
            w = random.choice([1, 2, 4])
            v = random.choice(INTS) & ((1 << (8 * w)) - 1)
            b[i:i + w] = struct.pack(random.choice('<>') + {1: 'B', 2: 'H', 4: 'I'}[w], v)
        elif r < 0.82:
            b = b[:random.randrange(len(b) + 1)]
        elif r < 0.92:
            j = random.randrange(len(b))
            b[i:i] = b[j:j + random.randrange(1, 65)]
        else:
            del b[i:i + random.randrange(1, 65)]
    return bytes(b)

PRELUDE = r'''
CREATE FZBUF 16384 ALLOT
VARIABLE FZFID
: FZLOAD ( c-addr u -- addr u ) R/O BIN OPEN-FILE THROW FZFID !
   FZBUF 16384 FZFID @ READ-FILE THROW  FZFID @ CLOSE-FILE THROW  FZBUF SWAP ;
: FZ-IMG ( c-addr u -- ) 2DUP IMAGE-SIZE DROP 2DROP  0 0 320 320 IMAGE-DRAW DROP ;
: FZ-IMGP ( c-addr u -- ) 3 5 40 30 IMAGE-PART  0 0 100 100 IMAGE-DRAW DROP ;
: FZ-MOD ( c-addr u -- ) FZLOAD MOD-PLAY 0= IF 30 MS MOD-POSITION 2DROP MOD-INFO 2DROP MOD-STOP THEN ;
: FZ-MID ( c-addr u -- ) FZLOAD MIDI-PLAY 0= IF 30 MS MIDI-TIME 2DROP MIDI-STOP THEN ;
: FZ-MP3 ( c-addr u -- ) MP3-PLAY 0= IF 30 MS STREAM-INFO DROP 2DROP STREAM-STOP THEN ;
: FZ-WAV ( c-addr u -- ) WAV-PLAY 0= IF 30 MS STREAM-INFO DROP 2DROP STREAM-STOP THEN ;
: FZ-AVI ( c-addr u -- ) VIDEO-OPEN 0= IF VIDEO-INFO 2DROP 2DROP  6 0 DO VIDEO-FRAME DROP 5 MS LOOP
   500 VIDEO-SEEK DROP VIDEO-FRAME DROP VIDEO-CLOSE THEN ;
VARIABLE FZOUT
: FZ-INF ( c-addr u -- ) R/O BIN OPEN-FILE THROW FZFID !
   S" {OUT}" W/O BIN CREATE-FILE THROW FZOUT !
   FZFID @ FZOUT @ INFLATE DROP  FZFID @ CLOSE-FILE DROP  FZOUT @ CLOSE-FILE DROP ;
: TRY ( c-addr u xt -- ) CATCH IF 2DROP THEN  DEPTH IF .( STACK LEFT ) .S CR ABORT THEN ;
'''

def script(files):
    lines = [PRELUDE.replace('{OUT}', os.path.join(WORK, 'inflated.out'))]
    for path, kind in files:
        lines.append(f'S" {path}" \' {kind} TRY')
        if kind == 'FZ-IMG' and random.random() < 0.3:
            lines.append(f'S" {path}" \' FZ-IMGP TRY')
    lines.append('.( BATCH DONE) CR BYE')
    return '\n'.join(lines) + '\n'

def run(files, tag):
    sp = os.path.join(WORK, f'run-{tag}.fs')
    open(sp, 'w').write(script(files))
    env = dict(os.environ, ASAN_OPTIONS='detect_leaks=0:abort_on_error=0', UBSAN_OPTIONS='print_stacktrace=1')
    try:
        p = subprocess.run([FORTH, '-q', sp], stdin=subprocess.DEVNULL, capture_output=True, timeout=600, env=env)
        out = p.stdout.decode('latin-1') + p.stderr.decode('latin-1')
        ok = 'BATCH DONE' in out and 'ERROR: AddressSanitizer' not in out and 'runtime error' not in out
    except subprocess.TimeoutExpired as e:
        out, ok = 'TIMEOUT', False
    return ok, out

os.makedirs(os.path.join(WORK, 'crashes'), exist_ok=True)
found = 0
for rnd in range(ROUNDS):
    d = os.path.join(WORK, 'cur')
    shutil.rmtree(d, ignore_errors=True)
    os.makedirs(d)
    files = []
    for k in range(BATCH):
        name, data = random.choice(seeds)
        ext = os.path.splitext(name)[1]
        p = os.path.join(d, f'{k}{ext}')
        open(p, 'wb').write(mutate(data))
        files.append((p, KINDS[ext]))
    ok, out = run(files, 'batch')
    if ok:
        continue
    # find the culprit
    for p, kind in files:
        ok1, out1 = run([(p, kind)], 'one')
        if not ok1:
            found += 1
            keep = os.path.join(WORK, 'crashes', f'r{rnd}-{os.path.basename(p)}')
            shutil.copy(p, keep)
            first = [l for l in out1.splitlines() if 'ERROR' in l or 'runtime error' in l or 'SUMMARY' in l or 'TIMEOUT' in l][:3]
            print(f'CRASH {keep} ({kind}): ' + ' | '.join(first), flush=True)
            open(keep + '.log', 'w').write(out1)
            break
    else:
        print(f'round {rnd}: batch failed but no single file did; output tail: {out[-300:]!r}', flush=True)
print(f'done: {ROUNDS} rounds of {BATCH}, {found} crashing files', flush=True)
sys.exit(1 if found else 0)
