#!/usr/bin/env python3
"""Make pictures of CalcForth's programs for the guides and the website,
from the host build, as a person would see them on a PicoCalc.

    python3 tools/screenshots.py [--host build/host32/calcforth] [name ...]

Each picture is made by starting the host build in a pseudo-terminal, in a
scratch copy of the apps, typing at it, and asking it for the screen
(SIGUSR1, as `calcforth -s` arranges); the pictures go where the guides
expect them, in each folder's images/. Everything they show is made up:
the songs, signals, files and messages come from this script or from the
test servers (tests/net/servers.py), never from anyone's real data.

The network programs need the host-net build and the test network that
tests/net/run.sh uses (root, a TAP interface): pass --net to make them
too. With names, only those pictures are made; `hero` is the screen the
website's home page types on (site/assets/hero.png and hero.json).
"""
import argparse
import os
import pty
import re
import select
import shutil
import signal
import subprocess
import tempfile
import time
import tty

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))

UP, DOWN, LEFT, RIGHT = b'\x1b[A', b'\x1b[B', b'\x1b[D', b'\x1b[C'
ESC, ENTER, TAB, BS = b'\x1b', b'\r', b'\t', b'\x7f'
F1, F2, F3, F4 = b'\x1bOP', b'\x1bOQ', b'\x1bOR', b'\x1bOS'


def K(s):
    return ('keys', s.encode() if isinstance(s, str) else s)


def W(t):
    return ('wait', t)


SHOT = ('shot', 1)
BEST = ('shot', 12)     # for screens drawn over and over: the fullest of a dozen


def forth(line):
    """A line typed at the prompt."""
    return K(line.encode() + ENTER)


# a made-up signal for the Scope: a tone of 1.2 kHz with a little of its
# third harmonic, 16-bit samples around the ADC's middle
def scope_signal(path, rate=10000, n=40000):   # at the Scope's first rate
    import math
    with open(path, 'wb') as f:
        for i in range(n):
            t = i / rate
            v = 2048 + 900 * math.sin(2 * math.pi * 1200 * t) + 220 * math.sin(2 * math.pi * 3600 * t + 0.6)
            f.write(int(max(0, min(4095, v))).to_bytes(2, 'little'))


# made-up Morse for the Scope's decoder (N0CALL is no one's call sign) at 20
# words a minute on a 700 Hz tone, sampled as ADC-CAPTURE gives it
def morse_signal(path, text='CQ CQ CQ DE N0CALL N0CALL K GM ES TNX FER CALL UR RST 599 599 '
                 'NAME ALEX QTH TESTVILLE HW AR', wpm=20, tone=700, rate=8000):
    import math
    import random
    code = {'A': '.-', 'B': '-...', 'C': '-.-.', 'D': '-..', 'E': '.', 'F': '..-.', 'G': '--.', 'H': '....',
            'I': '..', 'J': '.---', 'K': '-.-', 'L': '.-..', 'M': '--', 'N': '-.', 'O': '---', 'P': '.--.',
            'Q': '--.-', 'R': '.-.', 'S': '...', 'T': '-', 'U': '..-', 'V': '...-', 'W': '.--', 'X': '-..-',
            'Y': '-.--', 'Z': '--..', '0': '-----', '1': '.----', '2': '..---', '3': '...--', '4': '....-',
            '5': '.....', '6': '-....', '7': '--...', '8': '---..', '9': '----.'}
    dit = 1.2 / wpm
    marks = []
    for w, word in enumerate(text.split()):
        if w:
            marks.append((False, 7 * dit))
        for c, ch in enumerate(word):
            if c:
                marks.append((False, 3 * dit))
            for e, el in enumerate(code[ch]):
                if e:
                    marks.append((False, dit))
                marks.append((True, dit if el == '.' else 3 * dit))
    # silence first, while the Scope starts on its wave, and a long silence
    # after, so that the message is heard once in the picture
    marks = [(False, 3.0)] + marks + [(False, 30.0)]
    noise = random.Random(73)       # a little hiss, the same each time
    with open(path, 'wb') as f:
        t = 0.0
        for on, dur in marks:
            for _ in range(int(dur * rate)):
                v = 2048 + (800 * math.sin(2 * math.pi * tone * t) if on else 0) + noise.gauss(0, 24)
                f.write(int(max(0, min(4095, v))).to_bytes(2, 'little'))
                t += 1 / rate


SHOTS = {
    # ---- menus that changed in 1.3
    'tools-menu': ('apps/tools/images/tools.png', [
        forth('INCLUDE apps/tools/tools.fs'), forth('TOOLS'), W(1.5), SHOT]),
    'games-menu': ('apps/games/images/games.png', [
        forth('INCLUDE apps/games/games.fs'), forth('GAMES'), W(1.5), SHOT]),
    'media-menu': ('apps/media/images/media.png', [
        forth('INCLUDE apps/media/media.fs'), forth('MEDIA'), W(1.5), SHOT]),
    # ---- Tools
    'tutor': ('apps/tools/images/tutor.png', [
        forth('INCLUDE apps/tools/tutor.fs'), forth('TUTOR'), W(1.5), K(ENTER), W(1), K(ENTER), W(1),
        K(b'10 20' + ENTER), W(0.8), SHOT]),
    'calc-algebra': ('apps/tools/images/calc-algebra.png', [
        forth('INCLUDE apps/tools/calc.fs'), forth('CALC'), W(1.2), K(TAB), W(0.4),
        K(b'2*(3+4)^2' + ENTER), W(0.4), K(b'sqrt(ans)/7' + ENTER), W(0.4),
        K(b'4k7*100n' + ENTER), W(0.4), K(b'sin(30)+cos(60)' + ENTER), W(0.6), SHOT]),
    'graph': ('apps/tools/images/graph.png', [
        forth('INCLUDE apps/tools/graph.fs'), forth('GRAPH'), W(1.2), K(ENTER), W(2), SHOT]),
    'scope-wave': ('apps/tools/images/scope.png', [
        ('env', 'CALCFORTH_ADC_FILE', 'scope.raw'), ('env', 'CALCFORTH_ADC_REALTIME', '1'),
        forth('INCLUDE apps/tools/scope.fs'), forth('SCOPE'), W(2.5), BEST]),
    'scope-spectrum': ('apps/tools/images/scope-spectrum.png', [
        ('env', 'CALCFORTH_ADC_FILE', 'scope.raw'), ('env', 'CALCFORTH_ADC_REALTIME', '1'),
        forth('INCLUDE apps/tools/scope.fs'), forth('SCOPE'), W(1.5), K('s'), W(2.5), BEST]),
    'scope-cw': ('apps/tools/images/scope-cw.png', [
        ('env', 'CALCFORTH_ADC_FILE', 'morse.raw'), ('env', 'CALCFORTH_ADC_REALTIME', '1'),
        forth('INCLUDE apps/tools/scope.fs'), forth('SCOPE'), W(1.5), K('c'), W(24), SHOT]),
    # ---- Media
    'tracker': ('apps/media/images/tracker.png', [
        forth('INCLUDE apps/media/tracker.fs'), forth('TRACKER'), W(1.5),
        # a made-up tune: the sample 1 (square), notes on the first channel, a step of 2 rows
        K(b'>'), W(0.2),
        K(b'z'), W(0.15), K(b'c'), W(0.15), K(b'b'), W(0.15), K(b'q'), W(0.15),
        K(b'b'), W(0.15), K(b'c'), W(0.15), K(b'x'), W(0.15), K(b'v'), W(0.15),
        K(TAB), W(0.1), K(b'['), W(0.1), K(b']'), W(0.1), K(b']'), W(0.1),
        K(b'z'), W(0.15), K(b'z'), W(0.15), K(b'v'), W(0.15), K(b'v'), W(0.15),
        K(b'\x1b[H'), W(0.3), SHOT]),
    'tracker-samples': ('apps/media/images/tracker-samples.png', [
        forth('INCLUDE apps/media/tracker.fs'), forth('TRACKER'), W(1.5), K(F2), W(1), SHOT]),
    # ---- Games
    'chip8': ('apps/games/images/chip8.png', [
        forth('INCLUDE apps/games/chip8.fs'), forth('CHIP8'), W(1.5), K('k'), W(1.5)]
        + [K('w'), W(0.08)] * 10 + [SHOT]),        # W is the keypad's 5, held
}

# the network programs, on the host-net build, against the made-up servers
# below on the host's side of its TAP link (10.77.0.1); the test network's
# made-up Wi-Fi is joined first
WIFI = forth('S" CalcLab" S" forth2012" WIFI-CONNECT DROP')
NET_SHOTS = {
    'settings-files': ('apps/settings/images/files.png', [
        forth('INCLUDE apps/settings/settings.fs'), forth('S" apps/settings/files.fs" INCLUDED'), W(1.5), SHOT]),
    'share': ('apps/net/images/share.png', [
        WIFI, W(3), forth('INCLUDE apps/net/share.fs'), forth('S" 4711" SHARE-PIN'), forth('SHARE'), W(3), SHOT]),
    'mqtt': ('apps/net/images/mqtt.png', [
        ('file', 'apps/net/mqtt.cfg', '10.77.0.1|1883|picocalc|home/#|||0\n'),
        WIFI, W(3), forth('INCLUDE apps/net/mqtt.fs'), forth('MQTT'), W(6), SHOT]),
    'chat': ('apps/net/images/chat.png', [
        ('file', 'apps/net/chat.cfg', 'http://10.77.0.1:8090/v1/chat/completions\nllama3.2\n\nBe brief.\n'),
        WIFI, W(3), forth('INCLUDE apps/net/chat.fs'), forth('CHAT'), W(1.5), K(ENTER), W(0.8),
        K(b'Why is the sky blue?' + ENTER), W(5), SHOT]),
}

CHAT_ANSWER = ("Sunlight is a mix of colours. Air molecules scatter short wavelengths far more than long "
               "ones (Rayleigh scattering), so blue light is bounced around the whole sky and reaches your "
               "eyes from every direction, while the sun itself looks a little yellow.")

# made-up readings for the MQTT picture
MQTT_MESSAGES = [('home/greenhouse/temp', '21.4'), ('home/greenhouse/humidity', '63'),
                 ('home/garage/door', 'closed'), ('home/porch/light', 'on'),
                 ('home/shack/swr', '1.3'), ('home/greenhouse/temp', '21.6'),
                 ('home/weather/wind', '12 km/h W'), ('home/shack/rig', '14.074 MHz FT8')]


def demo_servers():
    """A language model and an MQTT broker, both made up, for the pictures."""
    import http.server
    import json
    import socket
    import socketserver
    import threading

    class Chat(http.server.BaseHTTPRequestHandler):
        def log_message(self, *a):
            pass

        def do_POST(self):
            self.rfile.read(int(self.headers.get('Content-Length', 0)))
            body = json.dumps({'id': 'made-up', 'object': 'chat.completion', 'model': 'llama3.2',
                               'choices': [{'index': 0, 'finish_reason': 'stop',
                                            'message': {'role': 'assistant', 'content': CHAT_ANSWER}}]}).encode()
            self.send_response(200)
            self.send_header('Content-Type', 'application/json')
            self.send_header('Content-Length', str(len(body)))
            self.end_headers()
            self.wfile.write(body)

    class Server(socketserver.ThreadingMixIn, http.server.HTTPServer):
        allow_reuse_address = True
        daemon_threads = True

    chat = Server(('0.0.0.0', 8090), Chat)
    threading.Thread(target=chat.serve_forever, daemon=True).start()

    def packet(first, body):
        n, length = len(body), b''
        while True:
            b = n % 128
            n //= 128
            length += bytes([b | (0x80 if n else 0)])
            if not n:
                return bytes([first]) + length + body

    def client(c):
        try:
            while True:
                head = c.recv(1)
                if not head:
                    return
                mult, n = 1, 0
                while True:
                    b = c.recv(1)[0]
                    n += (b & 127) * mult
                    mult *= 128
                    if not b & 128:
                        break
                body = b''
                while len(body) < n:
                    body += c.recv(n - len(body))
                kind = head[0] & 0xF0
                if kind == 0x10:                       # CONNECT
                    c.sendall(packet(0x20, b'\0\0'))
                elif kind == 0x80:                     # SUBSCRIBE: SUBACK, then the readings
                    c.sendall(packet(0x90, body[:2] + b'\0'))
                    for topic, msg in MQTT_MESSAGES:
                        t = topic.encode()
                        c.sendall(packet(0x30, len(t).to_bytes(2, 'big') + t + msg.encode()))
                        time.sleep(0.3)
                elif kind == 0xC0:                     # PINGREQ
                    c.sendall(packet(0xD0, b''))
                elif kind == 0xE0:                     # DISCONNECT
                    return
        except (OSError, IndexError):
            pass
        finally:
            c.close()

    broker = socket.socket()
    broker.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
    broker.bind(('0.0.0.0', 1883))
    broker.listen(5)

    def accept():
        while True:
            c, _ = broker.accept()
            threading.Thread(target=client, args=(c,), daemon=True).start()
    threading.Thread(target=accept, daemon=True).start()


def compact(src, dest):
    """The host build's PNG, stored small: with its own colours as a palette
    when it has no more than 256 (a screen of text and lines has a dozen), so
    nothing changes but the size"""
    from PIL import Image
    im = Image.open(src).convert('RGB')
    colours = im.getcolors(256)
    if colours is None:
        im.save(dest, optimize=True)
        return
    pal = Image.new('P', (1, 1))
    pal.putpalette([v for _, c in colours for v in c])
    small = im.quantize(colors=len(colours), palette=pal, dither=Image.Dither.NONE)
    if list(small.convert('RGB').getdata()) != list(im.getdata()):
        raise RuntimeError('%s: the palette changed a colour' % dest)
    small.save(dest, optimize=True)


class Session:
    def __init__(self, host, work, env, args=('-q',)):
        self.out = b''
        self.shot_dir = tempfile.mkdtemp(prefix='cf-shots-')
        self.base = os.path.join(self.shot_dir, 's.png')
        self.count = 0
        pid, fd = pty.fork()
        if pid == 0:
            os.chdir(work)
            os.execve(host, [host, '-s', self.base] + list(args), env)
        tty.setraw(fd)
        self.pid, self.fd = pid, fd
        self.pump(1.0)

    def pump(self, t):
        end = time.time() + t
        while time.time() < end:
            r, _, _ = select.select([self.fd], [], [], 0.02)
            if r:
                try:
                    d = os.read(self.fd, 65536)
                except OSError:
                    return
                if not d:
                    return
                self.out += d

    def keys(self, data):
        for i in range(0, len(data), 64):
            os.write(self.fd, data[i:i + 64])
            self.pump(0.05)

    def take(self, target):
        want = os.path.join(self.shot_dir, 's-%d.png' % self.count)
        self.count += 1
        os.kill(self.pid, signal.SIGUSR1)
        end = time.time() + 10
        while time.time() < end and not os.path.exists(want):
            self.pump(0.02)
        self.pump(0.1)          # let the file be written whole
        if not os.path.exists(want):
            raise RuntimeError('no picture came for %s' % target)
        return want

    def shot(self, target, n=1):
        # the host takes a picture at its next poll, which can come while a
        # screen is half drawn: of n pictures, the one with most lit is kept
        pics = [self.take(target) for _ in range(n)]
        best = pics[-1]
        if n > 1:
            from PIL import Image
            def lit(p):
                return sum(1 for px in Image.open(p).convert('L').getdata() if px > 24)
            best = max(pics, key=lit)
        os.makedirs(os.path.dirname(target), exist_ok=True)
        compact(best, target)

    def close(self):
        try:
            os.kill(self.pid, signal.SIGTERM)
            os.waitpid(self.pid, 0)
        except (OSError, ChildProcessError):
            pass
        shutil.rmtree(self.shot_dir, ignore_errors=True)


def run(host, name, target, steps, out_root):
    work = tempfile.mkdtemp(prefix='cf-work-')
    try:
        shutil.copytree(os.path.join(ROOT, 'apps'), os.path.join(work, 'apps'))
        scope_signal(os.path.join(work, 'scope.raw'))
        morse_signal(os.path.join(work, 'morse.raw'))
        env = dict(os.environ, CALCFORTH_OPTIONS=os.path.join(work, 'options'), HOME=work)
        for s in steps:
            if s[0] == 'env':
                env[s[1]] = os.path.join(work, s[2]) if s[2].endswith('.raw') else s[2]
            elif s[0] == 'file':
                with open(os.path.join(work, s[1]), 'w') as f:
                    f.write(s[2])
        sess = Session(host, work, env)
        try:
            for s in steps:
                if s[0] == 'keys':
                    sess.keys(s[1])
                elif s[0] == 'wait':
                    sess.pump(s[1])
                elif s[0] == 'shot':
                    sess.shot(os.path.join(out_root, target), s[1])
        finally:
            sess.close()
        print('%-16s %s' % (name, target))
    finally:
        shutil.rmtree(work, ignore_errors=True)


# the lines the website's home page types on its picture of the screen, one
# at a time, as the host build answered them
HERO = [
    '2 3 + .',
    ': SQUARE ( n -- n*n )  DUP * ;',
    '12 SQUARE .',
    '2E0 FSQRT F.',
    ': STARS  0 DO [CHAR] * EMIT LOOP ;',
    '7 STARS',
    'YELLOW COLOR 250 240 44 FILL-CIRCLE',
]
HERO_FONT = 2          # the 8x16 letters, which can be read on a phone
CELL_W, CELL_H = 8, 16
STATUS_H = 8           # the status line's height (src/core/console.h)


def hero(host, out_root):
    """site/assets/hero.png: the screen at the start and after each of the
    lines, one picture under another (hero-final.png: the last of them);
    site/assets/hero.json: where each line is typed, for the page to type
    it a letter at a time, and what the console printed"""
    from PIL import Image, ImageChops
    import json
    work = tempfile.mkdtemp(prefix='cf-work-')
    try:
        env = dict(os.environ, CALCFORTH_OPTIONS=os.path.join(work, 'options'), HOME=work)
        subprocess.run([host, '-q', '-x', '-e', 'OPTION FONT %d' % HERO_FONT], cwd=work, env=env,
                       check=True, stdout=subprocess.DEVNULL, stderr=subprocess.DEVNULL)
        sess = Session(host, work, env, args=('-q', '-e', 'CURSOR-OFF'))
        try:
            sess.pump(1.0)
            pics = [Image.open(sess.take('hero')).convert('RGB')]
            for line in HERO:
                sess.keys(line.encode() + ENTER)
                sess.pump(1.0)
                pics.append(Image.open(sess.take('hero')).convert('RGB'))
            said = sess.out.decode('utf-8', 'replace')
        finally:
            sess.close()
        # what the console printed, for those who cannot see the picture
        said = re.sub(r'\x1b\[[0-9;?]*[A-Za-z]|\x1b.', '', said).replace('\r', '')
        said = '\n'.join(line.rstrip() for line in said.split('\n') if line.strip())
        w, h = pics[0].size
        steps = []
        for i, line in enumerate(HERO):
            diff = ImageChops.difference(pics[i], pics[i + 1])
            y = next(y for y in range(STATUS_H, h)            # under the status line
                     if any(diff.getpixel((x, y)) != (0, 0, 0) for x in range(w)))
            row = STATUS_H + (y - STATUS_H) // CELL_H * CELL_H
            x = next(x for x in range(w) if any(diff.getpixel((x, yy)) != (0, 0, 0)
                                                 for yy in range(row, row + CELL_H)))
            steps.append({'x': x // CELL_W * CELL_W, 'y': row, 'n': len(line)})
        sheet = Image.new('RGB', (w, h * len(pics)))
        for i, im in enumerate(pics):
            sheet.paste(im, (0, i * h))
        out = os.path.join(out_root, 'site', 'assets')
        os.makedirs(out, exist_ok=True)
        sheet.save(os.path.join(out, 'hero.png'))
        pics[-1].save(os.path.join(out, 'hero-final.png'))
        for name in ('hero.png', 'hero-final.png'):
            compact(os.path.join(out, name), os.path.join(out, name))
        with open(os.path.join(out, 'hero.json'), 'w') as f:
            json.dump({'w': w, 'h': h, 'cell': [CELL_W, CELL_H], 'top': STATUS_H, 'lines': HERO, 'steps': steps,
                   'transcript': said}, f, indent=1)
            f.write('\n')
        print('%-16s %s' % ('hero', 'site/assets/hero.png, hero.json'))
    finally:
        shutil.rmtree(work, ignore_errors=True)


def main():
    ap = argparse.ArgumentParser(description=__doc__.split('\n')[0])
    ap.add_argument('--host', default=os.path.join(ROOT, 'build/host32/calcforth'))
    ap.add_argument('--net', action='store_true', help='the network programs too (host-net, test network)')
    ap.add_argument('--net-host', default=os.path.join(ROOT, 'build/host-net/calcforth'))
    ap.add_argument('-o', '--out', default=ROOT, help='where the images/ folders are (the repository)')
    ap.add_argument('names', nargs='*')
    args = ap.parse_args()
    todo = [(n, args.host) + SHOTS[n] for n in SHOTS]
    if args.net:
        todo += [(n, args.net_host) + NET_SHOTS[n] for n in NET_SHOTS]
        demo_servers()
    if args.names:
        todo = [t for t in todo if t[0] in args.names]
    for name, host, target, steps in todo:
        run(os.path.realpath(host), name, target, steps, args.out)
    if not args.names or 'hero' in args.names:
        hero(os.path.realpath(args.host), args.out)


if __name__ == '__main__':
    main()
