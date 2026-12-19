#!/usr/bin/env python3
"""Settings' Files and updates page (apps/settings/files.fs), driven with
keys through a pty on a host build: the page opens from Settings, an update
from a release's zip on the card goes in through the file browser, the
update is undone, and the serial transfer and USB drive items open and
close. Screenshots go to the work folder (-s), for a look.

    python3 tests/apps/files_page.py build/host/calcforth [shots-folder]
"""
import os
import pty
import select
import shutil
import signal
import sys
import tempfile
import time

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import update_check as uc   # noqa: E402  (the same card and release)

BIN = os.path.realpath(sys.argv[1])
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.realpath(__file__))))
SHOTS = os.path.realpath(sys.argv[2]) if len(sys.argv) > 2 else None
work = tempfile.mkdtemp(prefix='cf-files-')
card = os.path.join(work, 'card')
shutil.copytree(os.path.join(ROOT, 'apps'), os.path.join(work, 'apps'))
uc.write_card(card)
inner = uc.manifest(uc.NEW, uc.RELEASE, uc.OLD_KINDS)
with open(os.path.join(card, 'calcforth-apps.zip'), 'wb') as f:
    f.write(uc.make_zip(uc.NEW, inner))
with open(os.path.join(work, 'go.fs'), 'w') as f:
    f.write('REQUIRE apps/lib/require.fs\nREQUIRE apps/lib/update.fs\n'
            'S" %s" U-ROOT PLACE\n: DOWNLOADS$ S" %s/downloads" ;\n'
            'INCLUDE apps/settings/settings.fs\nSETTINGS\n' % (card, card))

env = dict(os.environ, CALCFORTH_OPTIONS=os.path.join(work, 'options'))
pid, fd = pty.fork()
if pid == 0:
    os.chdir(work)
    os.execve(BIN, [BIN, '-q', '-i', '-s', os.path.join(work, 'shot.png'), 'go.fs'], env)
import tty   # noqa: E402
tty.setraw(fd)   # keys reach it one at a time, not a line at a time
out = b''
results = []
shots = 0


def pump(t):
    global out
    end = time.time() + t
    while time.time() < end:
        r, _, _ = select.select([fd], [], [], 0.02)
        if r:
            try:
                out += os.read(fd, 65536)
            except OSError:
                return


def send(s, t=0.5):
    os.write(fd, s)
    pump(t)


def shot():
    """A screenshot now: shot-N.png in the work folder."""
    global shots
    os.kill(pid, signal.SIGUSR1)
    pump(0.5)
    shots += 1
    return os.path.join(work, 'shot-%d.png' % (shots - 1))


def check(name, ok):
    results.append(ok)
    print(('PASS ' if ok else 'FAIL ') + name, flush=True)


UP, DOWN, END, ESC, ENTER = b'\x1b[A', b'\x1b[B', b'\x1b[F', b'\x1b', b'\r'
pump(3)
send(DOWN * 17, 1)
first = shot()
send(ENTER, 3)                      # Files and updates
page = shot()
check('the page opens', os.path.exists(page))
send(DOWN, 0.5)                     # Update from a zip on the card
send(ENTER, 1.5)                    # the file browser, at the card's top
browse = shot()
send(END, 0.5)                      # the zip: the last thing there
send(ENTER, 6)                      # checks and puts the files in
done = shot()
send(b' ', 1)
check('the update from the zip went in', uc.read(card, 'forth/apps/demo/a.fs') == uc.NEW['forth/apps/demo/a.fs'])
check('the owner\'s file kept', uc.read(card, 'forth/apps/sattrack/amsat-gp.json') ==
      uc.CHANGED_BY_OWNER['forth/apps/sattrack/amsat-gp.json'])
send(DOWN, 0.5)                     # Undo the last update
send(ENTER, 1)
send(b'y', 3)
undone = shot()
send(b' ', 1)
check('undone', uc.read(card, 'forth/apps/demo/a.fs') == uc.OLD['forth/apps/demo/a.fs'])
send(DOWN * 3, 0.5)                 # Receive over USB serial
send(ENTER, 4)                      # loads serial.fs, asks which protocol
serial = shot()
send(ESC, 1.5)
send(DOWN * 2, 0.5)                 # The card as a USB drive
send(ENTER, 1)
send(b' ', 1)
send(ESC, 1.5)                      # back to Settings
back = shot()
send(ESC, 2)                        # Settings ends
mark = len(out)
send(b'6 7 * .\r', 1)
text = out.decode('latin-1')
check('no word was missing and nothing went wrong', ' ? ' not in text and 'undefined' not in text.lower())
check('the prompt is back', b'42' in out[mark:])
try:
    os.kill(pid, signal.SIGTERM)
except OSError:
    pass
if SHOTS:
    os.makedirs(SHOTS, exist_ok=True)
    for name, path in (('settings', first), ('files', page), ('browse', browse), ('done', done),
                       ('undone', undone), ('serial', serial), ('back', back)):
        if os.path.exists(path):
            shutil.copy(path, os.path.join(SHOTS, name + '.png'))
if not all(results):
    print(text[-3000:])
shutil.rmtree(work, ignore_errors=True)
print('%d passed, %d failed' % (results.count(True), results.count(False)))
sys.exit(0 if all(results) else 1)
