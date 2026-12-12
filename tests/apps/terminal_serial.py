#!/usr/bin/env python3
"""Check the Terminal app (apps/net/terminal.fs) over a serial port: a host
build's UART on GP4/GP5 is joined to a pty (CALCFORTH_UART4), which this
script plays the device on.  The console is driven through another pty.
Prints PASS/FAIL lines and a count; exits 1 if anything failed.

    python3 tests/apps/terminal_serial.py build/host/calcforth
"""
import os, pty, select, shutil, subprocess, sys, tempfile, termios, time, tty

BIN = os.path.realpath(sys.argv[1])
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.realpath(__file__))))
work = tempfile.mkdtemp(prefix='cf-term-')
shutil.copytree(os.path.join(ROOT, 'apps'), os.path.join(work, 'apps'))
with open(os.path.join(work, 'apps/net/terminal.cfg'), 'w') as f:
    f.write('Pins|4 5|9600|serial|vt100|1|\n')

dev_master, dev_slave = pty.openpty()  # the device at the other end of the wire
tty.setraw(dev_master)
tty.setraw(dev_slave)
env = dict(os.environ, CALCFORTH_UART4=os.ttyname(dev_slave),
           CALCFORTH_OPTIONS=os.path.join(work, 'options'))
pid, fd = pty.fork()
if pid == 0:
    os.chdir(work)
    os.execve(BIN, [BIN, '-q', '-i'], env)
# the parent keeps the device's side open too, so the master never reads EIO
out = b''
dev_in = b''


def pump(t):
    global out, dev_in
    end = time.time() + t
    while time.time() < end:
        r, _, _ = select.select([fd, dev_master], [], [], 0.02)
        for x in r:
            try:
                data = os.read(x, 65536)
            except OSError:
                continue
            if x == fd:
                out += data
            else:
                dev_in += data


def send(s, t=0.4):
    os.write(fd, s)
    pump(t)


results = []


def check(name, ok):
    results.append(ok)
    print(('PASS ' if ok else 'FAIL ') + name, flush=True)


pump(1)
send((': DOWNLOADS$ S" %s" ;\r' % os.path.join(work, 'dl')).encode(), 0.5)   # not the computer's /downloads
send(b'INCLUDE apps/net/terminal.fs\r', 2)
send(b'TERMINAL\r', 1.5)
send(b'\r', 2)                         # connect: GP4 and GP5 at 9600 baud
send(b'hello\r', 1)
check('keys go out of the serial port', b'hello\r' in dev_in)
os.write(dev_master, b'PONG from the device\r\n')
pump(1.5)
check('what the device sends is shown', b'PONG from the device' in out)
os.write(dev_master, b'\x1b[2J\x1b[5;10HAT 5,10')
pump(1.5)
check('the device can drive the screen (VT100)', b'AT 5,10' in out)


def relay(cmd, t=40):
    """Run cmd as the device's side of the wire until it ends."""
    global out
    p = subprocess.Popen(cmd, cwd=src, stdin=subprocess.PIPE, stdout=subprocess.PIPE,
                         stderr=subprocess.DEVNULL, bufsize=0)
    end = time.time() + t
    while time.time() < end:
        r, _, _ = select.select([fd, dev_master, p.stdout], [], [], 0.05)
        if fd in r:
            try:
                out += os.read(fd, 65536)
            except OSError:
                pass
        if dev_master in r:
            data = os.read(dev_master, 65536)
            try:
                p.stdin.write(data)
            except OSError:
                pass
        if p.stdout in r:
            data = os.read(p.stdout.fileno(), 65536)
            if not data:
                break
            os.write(dev_master, data)
    else:
        p.kill()
    p.wait()
    pump(2)


# file transfers started at the device's end: the Terminal begins receiving
src = os.path.join(work, 'src')
os.makedirs(src)
payload = bytes(range(256)) * 40 + b'the end\n'
with open(os.path.join(src, 'sent.bin'), 'wb') as f:
    f.write(payload)
dl = os.path.join(work, 'dl')
if shutil.which('sz'):
    relay(['sz', 'sent.bin'])
    got = os.path.join(dl, 'sent.bin')
    check('ZMODEM from the device starts by itself, into the downloads folder',
          os.path.exists(got) and open(got, 'rb').read() == payload)
    send(b' ', 1)                      # the key that clears the message
    if os.path.exists(got):
        os.remove(got)
if shutil.which('gkermit'):
    relay(['gkermit', '-X', '-P', '-i', '-s', 'sent.bin'])
    got = os.path.join(dl, 'sent.bin')
    check('Kermit from the device starts by itself',
          os.path.exists(got) and open(got, 'rb').read() == payload)
    send(b' ', 1)
os.write(dev_master, b'still here\r\n')
pump(1.5)
check('the session carries on after a transfer', b'still here' in out)
os.kill(pid, 15)
try:
    os.waitpid(pid, 0)
except OSError:
    pass
shutil.rmtree(work, ignore_errors=True)
if '-v' in sys.argv:
    print(out.decode('latin-1')[-2000:])
print('terminal serial checks: %d passed, %d failed' % (results.count(True), results.count(False)))
sys.exit(0 if all(results) else 1)
