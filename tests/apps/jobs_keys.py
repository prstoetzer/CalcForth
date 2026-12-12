#!/usr/bin/env python3
"""Background jobs at the prompt, through a pty on a host build: a job runs
while the prompt waits for a key; Ctrl-C stops a job that never ends, and
after that Ctrl-C still stops a program; a job's output does not upset the
line being typed.

    python3 tests/apps/jobs_keys.py build/host/calcforth
"""
import os, pty, select, sys, tempfile, time, tty

BIN = os.path.realpath(sys.argv[1])
results = []


def check(name, ok):
    results.append(ok)
    print(('PASS ' if ok else 'FAIL ') + name, flush=True)


work = tempfile.mkdtemp(prefix='cf-jobs-')
env = dict(os.environ, CALCFORTH_OPTIONS=os.path.join(work, 'options'))
pid, fd = pty.fork()
if pid == 0:
    os.chdir(work)
    os.execve(BIN, [BIN, '-q'], env)
tty.setraw(fd)
out = b''


def pump(t):
    global out
    end = time.time() + t
    while time.time() < end:
        r, _, _ = select.select([fd], [], [], 0.02)
        if r:
            try:
                d = os.read(fd, 4096)
            except OSError:
                return
            if not d:
                return
            out += d


def send(s, t=0.5):
    os.write(fd, s.encode() if isinstance(s, str) else s)
    pump(t)


pump(0.5)
send("VARIABLE N  : TICK 1 N +! ;  ' TICK 100 EVERY DROP\r", 1.2)
mark = len(out)
send("N @ .( ticks=) . CR\r", 0.5)
tail = out[mark:].decode(errors='replace')
try:
    n = int(tail.rsplit('ticks=', 1)[1].split()[0])   # (the line typed shows ticks= too)
except (IndexError, ValueError):
    n = -1
check('a job runs while the prompt waits (%d ticks in about a second)' % n, 6 <= n <= 16)
send("STOP-JOBS\r")

send(": FOREVER BEGIN AGAIN ;  ' FOREVER 100 EVERY DROP\r", 0.6)
send(b'\x03', 0.6)
check('Ctrl-C stops a job that never ends', b'Job 0 stopped: error -28' in out)
mark = len(out)
send(": SPIN 0 BEGIN 1+ DUP 0= UNTIL ;  SPIN .( spun) CR\r", 0.4)
send(b'\x03', 0.6)
tail = out[mark:]
check('then Ctrl-C still stops a program', b'interrupt' in tail and b'spun\r\n' not in tail)
mark = len(out)
send("JOBS .( none) CR\r", 0.4)
check('and no job is left', b'none' in out[mark:] and b'every' not in out[mark:])

mark = len(out)
send(": NOTE ;  ' NOTE 50 EVERY DROP\r", 0.3)
send("1 2 +", 0.4)
send(" .( sum=) . CR\r", 0.4)
check('typing goes on while a job runs', b'sum=3' in out[mark:])
send("STOP-JOBS BYE\r", 0.5)
try:
    os.waitpid(pid, 0)
except ChildProcessError:
    pass
print('%d passed, %d failed' % (results.count(True), results.count(False)))
sys.exit(0 if all(results) else 1)
