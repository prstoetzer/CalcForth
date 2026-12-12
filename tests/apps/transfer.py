#!/usr/bin/env python3
"""File transfers between CalcForth's console port and the programs a
computer's terminal would run: lrzsz (rx, sx, rb, sb, rz, sz) and Kermit
(gkermit, and C-Kermit when it is installed).

    python3 tests/apps/transfer.py build/host/calcforth [-v]

CalcForth runs under a pty, as from a terminal. Each check types a word
such as RZ at its console, then joins the console to the other program,
byte for byte, until that program ends, and compares the files. Checks
whose program is not installed are skipped (apt install lrzsz gkermit
ckermit).
"""
import hashlib
import os
import pty
import random
import select
import shutil
import subprocess
import sys
import tempfile
import time

BIN = os.path.realpath(sys.argv[1])
VERBOSE = '-v' in sys.argv
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
work = tempfile.mkdtemp(prefix='xfer-')
os.environ['CALCFORTH_OPTIONS'] = os.path.join(work, 'options')
results = []

# the files: text, binary with every byte value (and runs of the bytes the
# protocols escape), a file ending in ^Z, an empty one, and a larger one
SRC = os.path.join(work, 'src')
os.makedirs(SRC)
rnd = random.Random(1)
files = {
    'notes.txt': b''.join(b'Line %d of some text for the PicoCalc\n' % i for i in range(300)),
    'every-byte.bin': bytes(range(256)) * 20 + bytes([0x18, 0x11, 0x13, 0x0d, 0x40, 0x0d, 0x7f, 0xff]) * 50,
    'ends-in-sub.bin': b'data' * 100 + b'\x1a\x1a',
    'empty.txt': b'',
    'big.bin': bytes(rnd.getrandbits(8) for _ in range(150_000)),
}
for name, data in files.items():
    with open(os.path.join(SRC, name), 'wb') as f:
        f.write(data)


def digest(path):
    with open(path, 'rb') as f:
        return hashlib.sha256(f.read()).hexdigest()


pid, fd = pty.fork()
if pid == 0:
    os.chdir(ROOT)
    os.execv(BIN, [BIN, '-q'])


def read_for(t):
    """What the console prints in t seconds."""
    out = b''
    end = time.time() + t
    while time.time() < end:
        r, _, _ = select.select([fd], [], [], 0.05)
        if r:
            try:
                out += os.read(fd, 65536)
            except OSError:
                break
    return out


def type_line(line, wait=0.5):
    os.write(fd, line.encode() + b'\r')
    return read_for(wait)


def on_tty(cmd, cwd, timeout):
    """Run cmd on a terminal of its own (C-Kermit wants one), joined to the
    console; what the console printed."""
    kpid, kfd = pty.fork()
    if kpid == 0:
        os.chdir(cwd)
        os.execvp(cmd[0], cmd)
    said = b''
    end = time.time() + timeout
    while time.time() < end:
        r, _, _ = select.select([fd, kfd], [], [], 0.1)
        if fd in r:
            data = os.read(fd, 65536)
            said = (said + data)[-4000:]
            os.write(kfd, data)
        if kfd in r:
            try:
                data = os.read(kfd, 65536)
            except OSError:
                break
            if not data:
                break
            os.write(fd, data)
        if os.waitpid(kpid, os.WNOHANG)[0]:
            break
    else:
        os.kill(kpid, 9)
        print('  (%s did not finish)' % cmd[0])
    return said + read_for(3.0)


def joined(cmd, word, cwd, timeout=120, tty=False):
    """Type word at the console, then join the console to cmd until cmd ends;
    what the console printed meanwhile and afterwards."""
    os.write(fd, word.encode() + b'\r')
    read_for(0.4)   # the echo of the line, before the port opens
    if tty:
        return on_tty(cmd, cwd, timeout)
    p = subprocess.Popen(cmd, cwd=cwd, stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                         stderr=subprocess.DEVNULL, bufsize=0)
    end = time.time() + timeout
    ended = False
    said = b''
    while time.time() < end and not ended:
        r, _, _ = select.select([fd, p.stdout], [], [], 0.1)
        if fd in r:
            data = os.read(fd, 65536)
            said = (said + data)[-4000:]
            if VERBOSE:
                print('  calcforth:', data[:60])
            try:
                p.stdin.write(data)
            except (BrokenPipeError, OSError):
                pass
        if p.stdout in r:
            data = os.read(p.stdout.fileno(), 65536)
            if VERBOSE:
                print('  %s:' % cmd[0], data[:60])
            if data:
                os.write(fd, data)
            else:   # the program has finished
                ended = True
    if not ended:
        p.kill()
        print('  (%s did not finish)' % cmd[0])
    p.wait()
    return said + read_for(3.0)


def check(ok, what):
    results.append(bool(ok))
    print(('ok    ' if ok else 'FAIL  ') + what)


def same(dst, names, what, strip_sub=False):
    for n in names:
        want = files[n]
        if strip_sub:
            want = want.rstrip(b'\x1a')
        p = os.path.join(dst, n)
        for f in os.listdir(dst):   # (C-Kermit may send names in capitals)
            if f.lower() == n.lower():
                p = os.path.join(dst, f)
        got = open(p, 'rb').read() if os.path.exists(p) else None
        check(got == want, '%s: %s (%s bytes)' % (what, n, len(want)))


def fresh(name):
    d = os.path.join(work, name)
    os.makedirs(d)
    return d


def have(prog):
    return shutil.which(prog) is not None


read_for(1.0)
type_line('REQUIRE apps/lib/require.fs')
type_line('REQUIRE apps/lib/xfer.fs', 1.0)
for lib in ('zmodem', 'kermit'):
    if os.path.exists(os.path.join(ROOT, 'apps/lib/%s.fs' % lib)):
        type_line('REQUIRE apps/lib/%s.fs' % lib, 1.0)

# ---- XMODEM and YMODEM, with lrzsz
if have('sx'):
    inbox = fresh('xm-in')
    type_line('CD ' + inbox)
    out = joined(['sx', '-k', os.path.join(SRC, 'notes.txt')], 'RX notes.txt', SRC)
    check(b'1 file(s)' in out, 'XMODEM: RX reports one file')
    same(inbox, ['notes.txt'], 'XMODEM into CalcForth')
    out = joined(['sx', os.path.join(SRC, 'ends-in-sub.bin')], 'RX ends-in-sub.bin', SRC)
    same(inbox, ['ends-in-sub.bin'], 'XMODEM, its padding taken off', strip_sub=True)
    type_line('CD ' + SRC)
    outbox = fresh('xm-out')
    joined(['rx', '-c', 'every-byte.bin'], 'SX every-byte.bin', outbox)
    got = open(os.path.join(outbox, 'every-byte.bin'), 'rb').read()
    check(got[:len(files['every-byte.bin'])] == files['every-byte.bin'] and
          set(got[len(files['every-byte.bin']):]) <= {0x1a}, 'XMODEM from CalcForth: every-byte.bin')

    inbox = fresh('ym-in')
    type_line('CD ' + inbox)
    names = ['notes.txt', 'every-byte.bin', 'ends-in-sub.bin', 'empty.txt', 'big.bin']
    out = joined(['sb'] + [os.path.join(SRC, n) for n in names], 'RB', SRC)
    check(b'5 file(s)' in out, 'YMODEM: RB reports five files')
    same(inbox, names, 'YMODEM into CalcForth')
    type_line('CD ' + SRC)
    outbox = fresh('ym-out')
    joined(['rb'], 'SB notes.txt big.bin ends-in-sub.bin', outbox)
    same(outbox, ['notes.txt', 'big.bin', 'ends-in-sub.bin'], 'YMODEM from CalcForth')
else:
    print('skip  XMODEM and YMODEM: lrzsz is not installed')

# ---- ZMODEM, with lrzsz
if have('sz') and os.path.exists(os.path.join(ROOT, 'apps/lib/zmodem.fs')):
    inbox = fresh('zm-in')
    type_line('CD ' + inbox)
    names = ['notes.txt', 'every-byte.bin', 'ends-in-sub.bin', 'empty.txt', 'big.bin']
    out = joined(['sz'] + [os.path.join(SRC, n) for n in names], 'RZ', SRC)
    check(b'5 file(s)' in out, 'ZMODEM: RZ reports five files')
    same(inbox, names, 'ZMODEM into CalcForth')
    inbox2 = fresh('zm-in-esc')
    type_line('CD ' + inbox2)
    joined(['sz', '-e', os.path.join(SRC, 'every-byte.bin')], 'RZ', SRC)
    same(inbox2, ['every-byte.bin'], 'ZMODEM into CalcForth, control characters escaped')
    # a file cut short is carried on from where it stopped
    inbox3 = fresh('zm-resume')
    with open(os.path.join(inbox3, 'big.bin'), 'wb') as f:
        f.write(files['big.bin'][:60_000])
    type_line('CD ' + inbox3)
    joined(['sz', '-r', os.path.join(SRC, 'big.bin')], 'RZ', SRC)
    same(inbox3, ['big.bin'], 'ZMODEM into CalcForth, carried on after 60000 bytes')
    type_line('CD ' + SRC)
    outbox = fresh('zm-out')
    out = joined(['rz', '-b'], 'SZ notes.txt every-byte.bin big.bin empty.txt', outbox)
    check(b'4 file(s)' in out, 'ZMODEM: SZ reports four files')
    same(outbox, ['notes.txt', 'every-byte.bin', 'big.bin', 'empty.txt'], 'ZMODEM from CalcForth')
    outbox2 = fresh('zm-out-esc')
    joined(['rz', '-b', '-e'], 'SZ every-byte.bin', outbox2)
    same(outbox2, ['every-byte.bin'], 'ZMODEM from CalcForth, to a receiver that wants control characters escaped')
else:
    print('skip  ZMODEM: lrzsz or zmodem.fs is missing')

# ---- Kermit
kermit_lib = os.path.exists(os.path.join(ROOT, 'apps/lib/kermit.fs'))
if have('gkermit') and kermit_lib:
    inbox = fresh('gk-in')
    type_line('CD ' + inbox)
    out = joined(['gkermit', '-X', '-P', '-i', '-s', 'notes.txt', 'every-byte.bin', 'empty.txt'], 'RK', SRC)
    check(b'3 file(s)' in out, 'Kermit: RK reports three files')
    same(inbox, ['notes.txt', 'every-byte.bin', 'empty.txt'], 'Kermit (G-Kermit) into CalcForth')
    type_line('CD ' + SRC)
    outbox = fresh('gk-out')
    joined(['gkermit', '-X', '-P', '-i', '-w', '-r'], 'SK notes.txt every-byte.bin', outbox)
    same(outbox, ['notes.txt', 'every-byte.bin'], 'Kermit from CalcForth to G-Kermit')
else:
    print('skip  Kermit with G-Kermit: gkermit or kermit.fs is missing')
if have('kermit') and kermit_lib:
    inbox = fresh('ck-in')
    type_line('CD ' + inbox)
    ck = ['kermit', '-B', '-Y', '-q', '-i', '-C', 'set file names literal, set send packet-length 2000, set window 4']
    out = joined(ck + ['-s', 'big.bin', 'every-byte.bin'], 'RK', SRC, timeout=180, tty=True)
    same(inbox, ['big.bin', 'every-byte.bin'], 'Kermit (C-Kermit, long packets) into CalcForth')
    type_line('CD ' + SRC)
    outbox = fresh('ck-out')
    joined(['kermit', '-B', '-Y', '-q', '-i', '-C', 'set file names literal, set receive packet-length 2000', '-r'], 'SK big.bin notes.txt', outbox, timeout=180, tty=True)
    same(outbox, ['big.bin', 'notes.txt'], 'Kermit from CalcForth to C-Kermit')
else:
    print('skip  Kermit with C-Kermit: kermit or kermit.fs is missing')

os.write(fd, b'BYE\r')
read_for(0.5)
shutil.rmtree(work, ignore_errors=True)
print('transfer checks: %d passed, %d failed' % (results.count(True), results.count(False)))
sys.exit(0 if results and all(results) else 1)
