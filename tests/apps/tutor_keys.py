#!/usr/bin/env python3
"""The Forth Tutor (apps/tools/tutor.fs) driven with keys through a pty on
a host build: the list of lessons, a page, a task done and checked, a
hint and an answer, an error, a definition over two lines, going back,
and the place kept for the next time.

    python3 tests/apps/tutor_keys.py build/host/calcforth
"""
import os, pty, select, shutil, signal, sys, tempfile, time, tty

BIN = os.path.realpath(sys.argv[1])
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.realpath(__file__))))
work = tempfile.mkdtemp(prefix='cf-tutor-')
shutil.copytree(os.path.join(ROOT, 'apps'), os.path.join(work, 'apps'))
results = []


def check(name, ok):
    results.append(ok)
    print(('PASS ' if ok else 'FAIL ') + name, flush=True)


def session():
    env = dict(os.environ, CALCFORTH_OPTIONS=os.path.join(work, 'options'))
    pid, fd = pty.fork()
    if pid == 0:
        os.chdir(work)
        os.execve(BIN, [BIN, '-q', '-i', '-e', 'INCLUDE apps/tools/tutor.fs TUTOR'], env)
    tty.setraw(fd)
    return pid, fd


out = b''


def pump(fd, t):
    global out
    end = time.time() + t
    while time.time() < end:
        r, _, _ = select.select([fd], [], [], 0.02)
        if r:
            try:
                out += os.read(fd, 65536)
            except OSError:
                return


def send(fd, s, t=0.6):
    os.write(fd, s)
    pump(fd, t)


def since(mark):
    return out[mark:].decode('latin-1')


DOWN, UP, ESC, ENTER = b'\x1b[B', b'\x1b[A', b'\x1b', b'\r'
pid, fd = session()
pump(fd, 2)
check('the list of lessons', 'Forth Tutor: lessons' in since(0) and 'Welcome to Forth' in since(0))
send(fd, ENTER, 1)                       # the first lesson
check('its first page', 'Welcome to Forth -- The tutor' in since(0))
mark = len(out)
send(fd, ENTER, 1)                       # the next page: a task
check('the next page, with its task', 'Numbers and the stack' in since(mark) and '10, 20 and 30' in since(mark))
mark = len(out)
send(fd, b'10 20' + ENTER, 0.8)
check('the stack after a line', 'Stack: 10 20' in since(mark) and 'Well done' not in since(mark))
mark = len(out)
send(fd, b'30' + ENTER, 0.8)
check('the task passes', 'Stack: 10 20 30' in since(mark) and 'Well done' in since(mark))
send(fd, ENTER, 1)                       # Words and spaces
mark = len(out)
send(fd, b'?' + ENTER, 0.6)
send(fd, b'?' + ENTER, 0.6)
check('a hint, then an answer', 'One answer: 25 17 +' in since(mark))
mark = len(out)
send(fd, b'NOSUCHWORD' + ENTER, 0.8)
check('an error is shown, and the tutor goes on', 'Error -13' in since(mark) and 'undefined word' in since(mark))
mark = len(out)
send(fd, b': TWICE' + ENTER, 0.6)
send(fd, b'2 * ;' + ENTER, 0.6)
send(fd, b'21 TWICE' + ENTER, 0.8)
check('a definition over two lines', 'compiling' in since(mark) and 'Stack: 42' in since(mark) and
      'Well done' in since(mark))
mark = len(out)
send(fd, b'<' + ENTER, 1)
check('back a page', 'Numbers and the stack' in since(mark))
send(fd, b'#' + ENTER, 1)                # the list
send(fd, ESC, 1.5)                       # leaves
saved = open(os.path.join(work, 'apps/tools/tutor.sav')).read().split('\n')
check('the place is kept', saved[0].startswith('111') and saved[1] == '1')
try:
    os.kill(pid, signal.SIGTERM)
except OSError:
    pass

# again: it starts where it was left
out = b''
pid, fd = session()
pump(fd, 2)
send(fd, ENTER, 1)
check('the next time, the same page', 'Numbers and the stack' in since(0))
check('the first lesson marked done', '*  1. Welcome to Forth' in since(0))
send(fd, b'#' + ENTER, 1)
send(fd, DOWN + DOWN, 0.5)
send(fd, ENTER, 1)
mark = len(out)
check('another lesson from the list', 'Arranging the stack' in since(0))
send(fd, b'#' + ENTER, 1)
send(fd, ESC, 1.5)
send(fd, b'6 7 * .\r', 1)
check('the prompt is back', '42' in since(mark))
try:
    os.kill(pid, signal.SIGTERM)
except OSError:
    pass
shutil.rmtree(work, ignore_errors=True)
if not all(results):
    print(out.decode('latin-1')[-3000:])
print('%d passed, %d failed' % (results.count(True), results.count(False)))
sys.exit(0 if all(results) else 1)
