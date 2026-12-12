#!/usr/bin/env python3
"""Work on a PicoCalc running CalcForth from a computer, over a USB serial
port (the Pico's own USB port or the PicoCalc's USB-C port): type Forth,
send and fetch files, take screenshots.

    python3 tools/picocalc.py [--port PORT] COMMAND ...

    repl                    a terminal on the console (Ctrl-] leaves)
    exec "forth code"       run the code and print what it prints
    run file.fs             send a file and INCLUDE it
    put local... [:folder]  send files (YMODEM); :folder puts them there
    get remote [local]      fetch a file (YMODEM)
    push folder [:remote]   send a folder's files, folders and all
    ls [path]   cat path   rm path   mkdir path
    screenshot shot.png     the screen, as a PNG

The port defaults to $PICOCALC_PORT, else the first /dev/ttyACM* (Linux)
or /dev/cu.usbmodem* (macOS). On Linux and macOS only Python's standard
library is needed; on Windows, install pyserial and give --port COM3.
--spawn "command" runs a host build of CalcForth instead, for testing.

The PicoCalc must be at its prompt (not inside an app). Files go over
YMODEM, using the apps library on the card (apps/lib/xfer.fs, in /forth).

Over Wi-Fi instead (a Pico 2 W running Settings > Files and updates >
Share files, or the Share files program): --wifi ADDRESS --pin PIN (or
$PICOCALC_PIN), with the address and PIN its screen shows. Then put, get,
push, ls, cat, rm and mkdir go over HTTP; the others need the serial port.

tools/picocalc_mcp.py offers the same to coding assistants, over MCP.
"""
import argparse
import base64
import glob
import json
import os
import re
import select
import struct
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
import zlib

SOH, STX, EOT, ACK, NAK, CAN = 1, 2, 4, 6, 21, 24


# ---------------------------------------------------------------- links
class Link:
    """A byte stream to the PicoCalc's console."""

    def read(self, n, timeout):
        raise NotImplementedError

    def write(self, data):
        raise NotImplementedError

    def close(self):
        pass


class FdLink(Link):
    def __init__(self, fd):
        self.fd = fd

    def read(self, n, timeout):
        r, _, _ = select.select([self.fd], [], [], max(timeout, 0))
        if not r:
            return b''
        try:
            return os.read(self.fd, n)
        except OSError:
            return b''

    def write(self, data):
        while data:
            k = os.write(self.fd, data)
            data = data[k:]


class SerialLink(FdLink):
    """A serial port, raw, on Linux or macOS (the speed matters only for the
    USB-C port: 115200 baud)."""

    def __init__(self, path, baud=115200):
        import termios
        fd = os.open(path, os.O_RDWR | os.O_NOCTTY)
        t = termios.tcgetattr(fd)
        t[0] = 0                                   # iflag
        t[1] = 0                                   # oflag
        t[2] = termios.CS8 | termios.CREAD | termios.CLOCAL
        t[3] = 0                                   # lflag
        speed = getattr(termios, 'B%d' % baud, termios.B115200)
        t[4] = t[5] = speed
        t[6][termios.VMIN] = 0
        t[6][termios.VTIME] = 0
        termios.tcsetattr(fd, termios.TCSANOW, t)
        super().__init__(fd)

    def close(self):
        os.close(self.fd)


class PySerialLink(Link):
    """pyserial, for Windows."""

    def __init__(self, port, baud=115200):
        import serial
        self.s = serial.Serial(port, baud, timeout=0)

    def read(self, n, timeout):
        end = time.time() + timeout
        while True:
            data = self.s.read(n)
            if data or time.time() >= end:
                return data
            time.sleep(0.005)

    def write(self, data):
        self.s.write(data)

    def close(self):
        self.s.close()


class SpawnLink(FdLink):
    """A host build of CalcForth on a pty, for testing."""

    def __init__(self, command, cwd=None):
        import pty
        import shlex
        argv = shlex.split(command)
        pid, fd = pty.fork()
        if pid == 0:
            if cwd:
                os.chdir(cwd)
            os.execvp(argv[0], argv)
        self.pid = pid
        super().__init__(fd)

    def close(self):
        try:
            os.write(self.fd, b'BYE\r')
            time.sleep(0.2)
            os.kill(self.pid, 15)
            os.waitpid(self.pid, 0)
        except OSError:
            pass


def find_port():
    if os.environ.get('PICOCALC_PORT'):
        return os.environ['PICOCALC_PORT']
    for pattern in ('/dev/ttyACM*', '/dev/cu.usbmodem*', '/dev/ttyUSB*', '/dev/cu.usbserial*'):
        found = sorted(glob.glob(pattern))
        if found:
            return found[0]
    raise SystemExit('no PicoCalc found: give --port (or set PICOCALC_PORT)')


def open_link(args):
    if getattr(args, 'spawn', None):
        return SpawnLink(args.spawn, getattr(args, 'cwd', None))
    port = args.port or find_port()
    if os.name == 'nt' or port.upper().startswith('COM'):
        return PySerialLink(port, args.baud)
    return SerialLink(port, args.baud)


# ---------------------------------------------------------------- the console
ANSI = re.compile(rb'\x1b\[[0-9;?]*[A-Za-z]')
PROMPT = re.compile(rb'(ok|compiled)\r*\n$')


class PicoCalc:
    def __init__(self, link, root='/forth'):
        self.link = link
        self.root = root          # the folder that holds apps/ on the card
        self.n = 0

    def drain(self, quiet=0.3, limit=5.0):
        """What comes until the console has been quiet for a moment."""
        out = b''
        end = time.time() + limit
        while time.time() < end:
            data = self.link.read(65536, quiet)
            if not data:
                break
            out += data
        return out

    def line(self, text, timeout=30.0):
        """Type a line and wait for its prompt; what came."""
        self.link.write(text.encode('latin-1') + b'\r')
        out = b''
        end = time.time() + timeout
        while time.time() < end:
            data = self.link.read(65536, 0.1)
            out += data
            if PROMPT.search(ANSI.sub(b'', out)):
                break
        return out

    def exec(self, code, timeout=30.0):
        """Run Forth and give back what it printed (without the echo of the
        lines typed, or the prompts)."""
        self.drain(0.1, 1.0)
        self.n += 1
        start, end = '{{%d}}' % self.n, '{{/%d}}' % self.n
        self.line('.( %s)' % start, 5.0)
        lines = code.splitlines() or ['']
        out = b''
        for ln in lines:
            out += self.line(ln, timeout)
        out += self.line('.( %s)' % end, timeout)
        text = ANSI.sub(b'', out).decode('latin-1').replace('\r', '')
        text = text.split(start, 1)[-1].split('.( %s)' % end, 1)[0]
        for ln in lines:   # the echoes of the lines typed
            if ln.strip():
                text = text.replace(ln, '', 1)
        text = re.sub(r'\s*(ok|compiled)\n', '\n', text)
        return text.strip('\n ')

    def need_xfer(self):
        if self.exec('[DEFINED] RB .').strip().endswith('-1'):
            return
        back = self.cwd()
        self.cd(self.root)
        self.exec('REQUIRE apps/lib/require.fs\nREQUIRE apps/lib/xfer.fs', 60)
        self.cd(back)

    def cwd(self):
        return self.exec('PWD').strip().splitlines()[-1].strip()

    def cd(self, path):
        out = self.exec('CD ' + path)
        if out.strip():   # CD says nothing unless it fails
            raise IOError('cannot go to %s: %s' % (path, out.strip()))

    # ---- files, over YMODEM
    def put(self, files, folder=None):
        """files: [(name, bytes)] into the current folder, or folder."""
        self.need_xfer()
        back = None
        if folder:
            back = self.cwd()
            self.cd(folder)
        self.drain(0.1, 1.0)
        self.link.write(b'RB\r')
        try:
            ymodem_send(self.link, files)
        finally:
            self.drain(0.5, 5.0)
            if back:
                self.cd(back)

    def get(self, path):
        """A file's bytes."""
        self.need_xfer()
        folder, name = os.path.split(path)
        back = None
        if folder:
            back = self.cwd()
            self.cd(folder)
        self.drain(0.1, 1.0)
        self.link.write(b'SB ' + name.encode('latin-1') + b'\r')
        try:
            got = ymodem_receive(self.link)
        finally:
            self.drain(0.5, 5.0)
            if back:
                self.cd(back)
        if not got:
            raise IOError('%s did not come (is it there?)' % path)
        return got[0][1]

    def ls(self, path=''):
        return self.exec('LS ' + path)

    def rm(self, path):
        out = self.exec('S" %s" DELETE-FILE .' % path)
        return out.strip().endswith('0')

    def mkdir(self, path):
        return self.exec('S" %s" MAKE-DIR .' % path).strip().endswith('0')

    def screenshot(self):
        """The screen as a PNG."""
        # kept for a moment beside the apps (a host build may not write to /)
        tmp = self.root.rstrip('/') + '/picocalc-shot.bmp'
        out = self.exec('0 0 320 320 S" %s" SAVE-BMP .' % tmp, 60).split()
        if out[-1:] != ['0']:
            raise IOError('the screen could not be saved on the card: %s' % ' '.join(out))
        data = self.get(tmp)
        self.exec('S" %s" DELETE-FILE DROP' % tmp)
        return bmp_to_png(data)


# ---------------------------------------------------------------- over Wi-Fi
class WifiCard:
    """The SD card over Wi-Fi, through the PicoCalc's Share files program
    (apps/net/share.fs): files only, with the PIN its screen shows."""

    def __init__(self, address, pin, folder='/forth'):
        self.base = (address if '://' in address else 'http://' + address).rstrip('/')
        self.auth = 'Basic ' + base64.b64encode(('picocalc:' + pin).encode()).decode()
        self.folder = folder

    def ask(self, method, path, body=None):
        req = urllib.request.Request(self.base + urllib.parse.quote(path, safe='/?=&'), data=body,
                                     method=method, headers={'Authorization': self.auth})
        try:
            with urllib.request.urlopen(req, timeout=120) as r:
                return r.status, r.read()
        except urllib.error.HTTPError as e:
            return e.code, e.read()

    def path(self, p):
        return p if p.startswith('/') else self.folder.rstrip('/') + '/' + p

    def cwd(self):
        return self.folder

    def put(self, files, folder=None):
        for name, data in files:
            dest = (self.path(folder) if folder else self.folder).rstrip('/') + '/' + name
            st, text = self.ask('PUT', '/files' + dest, data)
            if st >= 300:
                raise IOError('%s: %s' % (dest, text.decode('utf-8', 'replace').strip()))

    def get(self, path):
        st, data = self.ask('GET', '/files' + self.path(path))
        if st != 200:
            raise IOError('%s: %s' % (path, data.decode('utf-8', 'replace').strip()))
        return data

    def ls(self, path=''):
        items = json.loads(self.get(path or self.folder))
        items.sort(key=lambda i: (not i['dir'], i['name'].lower()))
        return '\n'.join(i['name'] + '/' if i['dir'] else '%8d  %s' % (i['size'], i['name']) for i in items)

    def rm(self, path):
        return self.ask('DELETE', '/files' + self.path(path))[0] == 200

    def mkdir(self, path):
        return self.ask('POST', '/mkdir' + self.path(path))[0] == 201

    def exec(self, code, timeout=30.0):
        raise IOError('typing Forth needs the USB serial port, not --wifi')

    def screenshot(self):
        raise IOError('screenshots need the USB serial port, not --wifi')


# ---------------------------------------------------------------- YMODEM
def crc16(data):
    c = 0
    for b in data:
        c ^= b << 8
        for _ in range(8):
            c = ((c << 1) ^ 0x1021) if c & 0x8000 else c << 1
            c &= 0xFFFF
    return c


def wait_byte(link, wanted, timeout):
    end = time.time() + timeout
    cans = 0
    while time.time() < end:
        b = link.read(1, end - time.time())
        if not b:
            continue
        if b[0] == CAN:
            cans += 1
            if cans >= 2:
                raise IOError('the PicoCalc cancelled the transfer')
            continue
        cans = 0
        if b[0] in wanted:
            return b[0]
    raise IOError('no answer from the PicoCalc')


def send_block(link, n, data):
    size = 1024 if len(data) > 128 else 128
    data = data.ljust(size, b'\x1a' if n else b'\0')
    pkt = bytes([STX if size == 1024 else SOH, n & 255, 255 - (n & 255)]) + data + struct.pack('>H', crc16(data))
    for _ in range(10):
        link.write(pkt)
        if wait_byte(link, (ACK, NAK), 10) == ACK:
            return
    raise IOError('block %d was not taken' % n)


def ymodem_send(link, files):
    for name, data in files:
        wait_byte(link, (ord('C'),), 60)
        send_block(link, 0, name.encode('latin-1') + b'\0' + str(len(data)).encode() + b'\0')
        wait_byte(link, (ord('C'),), 30)
        n = 1
        for i in range(0, len(data), 1024):
            send_block(link, n, data[i:i + 1024])
            n += 1
        for _ in range(10):
            link.write(bytes([EOT]))
            if wait_byte(link, (ACK, NAK), 10) == ACK:
                break
    wait_byte(link, (ord('C'),), 30)
    send_block(link, 0, b'')


def read_block(link, timeout):
    """(number, data) of a block; (-2, None) for EOT; None for nothing or damage."""
    end = time.time() + timeout
    while time.time() < end:
        b = link.read(1, end - time.time())
        if not b:
            continue
        if b[0] == EOT:
            return -2, None
        if b[0] == CAN:
            raise IOError('the PicoCalc cancelled the transfer')
        if b[0] not in (SOH, STX):
            continue
        size = 1024 if b[0] == STX else 128
        rest = b''
        stop = time.time() + 5
        while len(rest) < size + 4 and time.time() < stop:
            rest += link.read(size + 4 - len(rest), stop - time.time())
        if len(rest) < size + 4 or rest[0] != 255 - rest[1] or crc16(rest[2:2 + size + 2]) != 0:
            return None
        return rest[0], rest[2:2 + size]
    return None


def ymodem_receive(link):
    files = []
    while True:
        blk = None
        for _ in range(20):
            link.write(b'C')
            blk = read_block(link, 3)
            if blk and blk[0] == 0:
                break
        if not blk or blk[0] != 0:
            raise IOError('no file came')
        head = blk[1]
        if not head.rstrip(b'\0'):
            link.write(bytes([ACK]))
            return files
        name, rest = head.split(b'\0', 1)
        size = int(rest.split(b'\0', 1)[0].split(b' ')[0] or b'0')
        link.write(bytes([ACK]))
        link.write(b'C')
        data, want, eots = b'', 1, 0
        while True:
            blk = read_block(link, 10)
            if blk is None:
                link.write(bytes([NAK]))
                continue
            n, d = blk
            if n == -2:
                if eots == 0:
                    eots = 1
                    link.write(bytes([NAK]))
                    continue
                link.write(bytes([ACK]))
                break
            if n == (want - 1) & 255:
                link.write(bytes([ACK]))
                continue
            data += d
            want += 1
            link.write(bytes([ACK]))
        files.append((name.decode('latin-1'), data[:size]))


# ---------------------------------------------------------------- pictures
def bmp_to_png(bmp):
    """A 24-bit or 16-bit BMP (as SAVE-BMP writes) as a PNG."""
    off, = struct.unpack_from('<I', bmp, 10)
    w, h = struct.unpack_from('<ii', bmp, 18)
    bpp, = struct.unpack_from('<H', bmp, 28)
    comp, = struct.unpack_from('<I', bmp, 30)
    rows = []
    stride = (w * bpp // 8 + 3) & ~3
    for y in range(abs(h)):
        src = y if h < 0 else abs(h) - 1 - y
        row = bmp[off + src * stride: off + src * stride + w * bpp // 8]
        out = bytearray()
        if bpp == 24:
            for x in range(w):
                bl, g, r = row[3 * x:3 * x + 3]
                out += bytes((r, g, bl))
        elif bpp == 16:
            for x in range(w):
                v, = struct.unpack_from('<H', row, 2 * x)
                if comp == 3:     # RGB 565
                    r, g, bl = (v >> 11) << 3, ((v >> 5) & 63) << 2, (v & 31) << 3
                else:             # RGB 555
                    r, g, bl = ((v >> 10) & 31) << 3, ((v >> 5) & 31) << 3, (v & 31) << 3
                out += bytes((r, g, bl))
        elif bpp == 32:
            for x in range(w):
                bl, g, r, _ = row[4 * x:4 * x + 4]
                out += bytes((r, g, bl))
        else:
            raise ValueError('a BMP with %d bits a pixel' % bpp)
        rows.append(b'\0' + bytes(out))

    def chunk(t, d):
        return struct.pack('>I', len(d)) + t + d + struct.pack('>I', zlib.crc32(t + d) & 0xffffffff)
    return (b'\x89PNG\r\n\x1a\n' + chunk(b'IHDR', struct.pack('>IIBBBBB', w, abs(h), 8, 2, 0, 0, 0)) +
            chunk(b'IDAT', zlib.compress(b''.join(rows), 9)) + chunk(b'IEND', b''))


# ---------------------------------------------------------------- the commands
def repl(link):
    """The console in this terminal; Ctrl-] leaves."""
    import termios
    import tty
    if not sys.stdin.isatty():
        raise SystemExit('repl needs a terminal')
    old = termios.tcgetattr(0)
    tty.setraw(0)
    try:
        while True:
            r, _, _ = select.select([0], [], [], 0.02)
            if r:
                data = os.read(0, 1024)
                if b'\x1d' in data:
                    break
                link.write(data)
            data = link.read(65536, 0)
            if data:
                os.write(1, data)
    finally:
        termios.tcsetattr(0, termios.TCSADRAIN, old)
        print()


def main(argv=None):
    ap = argparse.ArgumentParser(description='Work on a PicoCalc running CalcForth from a computer.')
    ap.add_argument('--port', help='the serial port (default: $PICOCALC_PORT, or the first one found)')
    ap.add_argument('--baud', type=int, default=115200)
    ap.add_argument('--spawn', help='run this host build of CalcForth instead (testing)')
    ap.add_argument('--cwd', help='its working folder')
    ap.add_argument('--root', default='/forth', help='the folder on the card that holds apps/ (default /forth)')
    ap.add_argument('--wifi', metavar='ADDRESS', help='over Wi-Fi, to the Share files program at this address')
    ap.add_argument('--pin', default=os.environ.get('PICOCALC_PIN', ''), help="its PIN (or $PICOCALC_PIN)")
    ap.add_argument('command')
    ap.add_argument('args', nargs='*')
    args = ap.parse_args(argv)
    if args.wifi:
        link, pc = None, WifiCard(args.wifi, args.pin, args.root)
        if args.command in ('repl', 'run'):
            ap.error(args.command + ' needs the USB serial port, not --wifi')
    else:
        link = open_link(args)
        pc = PicoCalc(link, args.root)
    try:
        if link:
            pc.drain(0.5, 3.0)
        cmd, a = args.command, args.args
        if cmd == 'repl':
            repl(link)
        elif cmd == 'exec':
            print(pc.exec(' '.join(a)))
        elif cmd == 'run':
            for path in a:
                with open(path, 'rb') as f:
                    pc.put([(os.path.basename(path), f.read())])
                print(pc.exec('INCLUDE ' + os.path.basename(path), 300))
        elif cmd == 'put':
            folder = a.pop()[1:] if a and a[-1].startswith(':') else None
            files = []
            for path in a:
                with open(path, 'rb') as f:
                    files.append((os.path.basename(path), f.read()))
            pc.put(files, folder)
            print('sent %d file(s)' % len(files))
        elif cmd == 'get':
            data = pc.get(a[0])
            dest = a[1] if len(a) > 1 else os.path.basename(a[0])
            with open(dest, 'wb') as f:
                f.write(data)
            print('%s: %d bytes' % (dest, len(data)))
        elif cmd == 'push':
            top = a[0]
            remote = a[1][1:] if len(a) > 1 and a[1].startswith(':') else pc.cwd()
            for dirpath, dirs, names in os.walk(top):
                dirs.sort()
                rel = os.path.relpath(dirpath, top)
                folder = remote if rel == '.' else remote.rstrip('/') + '/' + rel.replace(os.sep, '/')
                pc.mkdir(folder)    # (a folder there already is no matter)
                files = []
                for n in sorted(names):
                    with open(os.path.join(dirpath, n), 'rb') as f:
                        files.append((n, f.read()))
                if files:
                    pc.put(files, folder)
                    print('%s: %d file(s)' % (folder, len(files)))
        elif cmd == 'ls':
            print(pc.ls(a[0] if a else ''))
        elif cmd == 'cat':
            sys.stdout.buffer.write(pc.get(a[0]))
        elif cmd == 'rm':
            print(('deleted ' if pc.rm(a[0]) else 'could not delete ') + a[0])
        elif cmd == 'mkdir':
            print(('made ' if pc.mkdir(a[0]) else 'could not make ') + a[0])
        elif cmd == 'screenshot':
            png = pc.screenshot()
            dest = a[0] if a else 'picocalc.png'
            with open(dest, 'wb') as f:
                f.write(png)
            print('%s: %d bytes' % (dest, len(png)))
        else:
            ap.error('unknown command: ' + cmd)
    finally:
        if link:
            link.close()


if __name__ == '__main__':
    main()
