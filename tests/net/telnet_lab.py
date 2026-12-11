#!/usr/bin/env python3
"""A scripted telnet server for checking the Terminal app (apps/net/terminal.fs)
over the host-net build's TAP link.  It runs no programs: it agrees the
options, asks for the terminal type and window size, draws a made-up
full-screen page with VT100 sequences, asks where the cursor is, then echoes
each line typed until "quit".  What the client sent goes to telnet_lab.log.
It waits for the link (10.77.0.1, made when CalcForth joins CalcLab) to
appear and listens only there, on port 2323."""
import socket, struct, sys, time

IAC, DONT, DO, WONT, WILL, SB, SE = 255, 254, 253, 252, 251, 250, 240
LOG = None


def log(*a):
    print(*a, file=LOG, flush=True)


def listen():
    while True:
        try:
            s = socket.socket()
            s.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
            s.bind(('10.77.0.1', 2323))
            s.listen(1)
            return s
        except OSError:
            s.close()
            time.sleep(0.2)


class Conn:
    def __init__(self, c):
        self.c, self.state, self.sb = c, 0, b''
        self.ttype, self.size, self.opts = None, None, []

    def take(self, data):
        """the bytes typed, with the telnet commands noted and taken out"""
        out = bytearray()
        for b in data:
            if self.state == 0:
                if b == IAC: self.state = 1
                else: out.append(b)
            elif self.state == 1:
                if b == IAC: out.append(b); self.state = 0
                elif b in (WILL, WONT, DO, DONT): self.cmd = b; self.state = 2
                elif b == SB: self.sb = b''; self.state = 3
                else: self.state = 0
            elif self.state == 2:
                self.opts.append({WILL: 'WILL', WONT: 'WONT', DO: 'DO', DONT: 'DONT'}[self.cmd] + ' %d' % b)
                if self.cmd == WILL and b == 24:
                    self.c.sendall(bytes([IAC, SB, 24, 1, IAC, SE]))
                self.state = 0
            elif self.state == 3:
                if b == IAC: self.state = 4
                else: self.sb += bytes([b])
            else:
                if b == SE:
                    if self.sb[:2] == b'\x18\x00': self.ttype = self.sb[2:].decode()
                    if self.sb[:1] == b'\x1f' and len(self.sb) >= 5: self.size = struct.unpack('>HH', self.sb[1:5])
                    self.state = 0
                else:
                    self.sb += bytes([b]); self.state = 3
        return bytes(out)

    def read(self, t):
        self.c.settimeout(t)
        try:
            d = self.c.recv(1024)
        except socket.timeout:
            return b''
        if not d:
            raise EOFError
        return self.take(d)


E = '\x1b'
PAGE = (E + '[?1049h' + E + '[2J' + E + '[H' + E + '[7m' + ' MADE-UP EDITOR '.center(53) + E + '[0m' +
        E + '[3;1H' + E + '(0lqqqqqqqqqqqqqqqqqqqqqqqqk' + E + '(B' +
        E + '[4;1H' + E + '(0x' + E + '(B ' + E + '[32mgreen' + E + '[0m and ' + E + '[1;33myellow' + E + '[0m text   ' + E + '(0x' + E + '(B' +
        E + '[5;1H' + E + '(0mqqqqqqqqqqqqqqqqqqqqqqqqj' + E + '(B' +
        E + '[7;1H┌─ UTF-8 ─┐ é ü ñ ° ← ↑ → ↓ █ ░' +
        E + '[8;1H└─────────┘' +
        E + '[10;20r' + E + '[20;1H' + ''.join('scrolled line %d\r\n' % i for i in range(1, 15)) + E + '[r' +
        E + '[26;1H' + E + '[7m' + ' quit ends it '.ljust(53) + E + '[0m' +
        E + '[22;1H' + E + '[6n')


def session(c):
    k = Conn(c)
    c.sendall(bytes([IAC, DO, 24, IAC, DO, 31, IAC, WILL, 1, IAC, WILL, 3]))
    end = time.time() + 3
    while time.time() < end and (k.ttype is None or k.size is None):
        k.read(0.2)
    log('options', ' '.join(k.opts))
    log('ttype', k.ttype)
    log('size', k.size)
    c.sendall(PAGE.encode())
    got = b''
    end = time.time() + 3
    while time.time() < end and b'R' not in got:
        got += k.read(0.2)
    log('cursor report', repr(got))
    c.sendall((E + '[23;1Htype a line: ').encode())
    line = b''
    while True:
        d = k.read(30)
        for b in d:
            if b in (13, 10):
                if line:
                    log('line', repr(line))
                    if line.strip() == b'quit':
                        c.sendall(b'\r\nbye\r\n')
                        return
                    c.sendall(b'\r\nyou typed: ' + line + b'\r\ntype a line: ')
                line = b''
            elif b in (8, 127):
                if line:
                    line = line[:-1]
                    c.sendall(b'\b \b')
            elif b == 0:
                pass
            else:
                line += bytes([b])
                if b >= 32:
                    c.sendall(bytes([b]))


def serve(logpath):
    """listen, take one connection, and keep a log of it"""
    global LOG
    LOG = open(logpath, 'w')
    s = listen()
    log('listening')
    c, a = s.accept()
    log('connection')
    try:
        session(c)
    except EOFError:
        log('the client closed')
    c.close()
    s.close()
    log('done')


if __name__ == '__main__':
    serve(sys.argv[1] if len(sys.argv) > 1 else 'telnet_lab.log')
