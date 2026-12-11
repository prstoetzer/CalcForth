#!/usr/bin/env python3
"""A scripted SSH server for checking CalcForth's SSH client (src/net/ssh.c)
and the Terminal app, over the host-net build's TAP link.  It runs no
programs: after the key exchange and the login it draws a made-up page and
answers lines typed ("big" sends 20000 bytes, "rekey" starts a new key
exchange, "quit" ends the session).  What happened goes to a log.

The cryptography is the `cryptography` package's, and the host key blob and
fingerprint come from its OpenSSH encoding, so the client is checked against
an independent implementation of each piece.

  ssh_lab.py LOG [--key ed25519|ecdsa|rsa] [--hostalg NAMES] [--kex NAMES]
             [--cipher NAMES] [--mac NAMES] [--kbd] [--no-strict] [--port N] [--any]
It waits for 10.77.0.1 (made when CalcForth joins CalcLab), and serves one
connection.  User n0call, password "made-up pw"."""
import base64, hashlib, hmac, os, socket, struct, sys, time
from cryptography.hazmat.primitives import hashes, serialization
from cryptography.hazmat.primitives.asymmetric import ec, ed25519, padding, rsa, utils, x25519
from cryptography.hazmat.primitives.ciphers import Cipher, algorithms, modes
from cryptography.hazmat.primitives.ciphers.aead import AESGCM

USER, PASSWORD = b'n0call', b'made-up pw'
LOG = None


def log(*a):
    print(*a, file=LOG, flush=True)


def u32(n): return struct.pack('>I', n)
def string(b): return u32(len(b)) + b


def mpint(n):
    if n == 0:
        return u32(0)
    b = n.to_bytes((n.bit_length() + 8) // 8, 'big')
    return u32(len(b)) + b


def namelist(names): return string(','.join(names).encode())


class Reader:
    def __init__(self, b): self.b, self.i = b, 0
    def u8(self): self.i += 1; return self.b[self.i - 1]
    def u32(self): self.i += 4; return struct.unpack('>I', self.b[self.i - 4:self.i])[0]
    def str(self): n = self.u32(); self.i += n; return self.b[self.i - n:self.i]
    def bool(self): return self.u8() != 0


class Keys:
    """one direction's cipher and MAC"""
    def __init__(self, cipher='none', mac=None, iv=b'', key=b'', mkey=b''):
        self.cipher, self.mac = cipher, mac
        self.gcm = 'gcm' in cipher
        self.etm = bool(mac) and 'etm' in mac
        if self.gcm:
            self.aead, self.iv = AESGCM(key), bytearray(iv)
        elif cipher != 'none':
            c = Cipher(algorithms.AES(key), modes.CTR(iv))
            self.enc, self.dec = c.encryptor(), c.decryptor()
        self.mkey = mkey

    def block(self): return 8 if self.cipher == 'none' else 16
    def clear_len(self): return self.cipher != 'none' and (self.gcm or self.etm)

    def next_iv(self):
        n = int.from_bytes(self.iv[4:], 'big') + 1
        self.iv[4:] = (n % 2 ** 64).to_bytes(8, 'big')


class Conn:
    def __init__(self, sock, opt):
        self.s, self.opt = sock, opt
        self.rx, self.tx = Keys(), Keys()
        self.seq_rx = self.seq_tx = 0
        self.buf = b''
        self.session_id = None
        self.strict = False

    def need(self, n):
        while len(self.buf) < n:
            d = self.s.recv(65536)
            if not d:
                raise EOFError
            self.buf += d
        out, self.buf = self.buf[:n], self.buf[n:]
        return out

    def line(self):
        while b'\n' not in self.buf:
            d = self.s.recv(4096)
            if not d:
                raise EOFError
            self.buf += d
        i = self.buf.index(b'\n')
        out, self.buf = self.buf[:i + 1], self.buf[i + 1:]
        return out.rstrip(b'\r\n')

    def send(self, payload):
        k = self.tx
        bs = k.block()
        head = 1 if k.clear_len() else 5
        pad = bs - (head + len(payload)) % bs
        if pad < 4:
            pad += bs
        body = bytes([pad]) + payload + os.urandom(pad)
        plen = u32(len(body))
        seq = u32(self.seq_tx)
        if k.cipher == 'none':
            pkt = plen + body
        elif k.gcm:
            pkt = plen + k.aead.encrypt(bytes(k.iv), body, plen)
            k.next_iv()
        elif k.etm:
            ct = k.enc.update(body)
            pkt = plen + ct + hmac.new(k.mkey, seq + plen + ct, hashlib.sha256).digest()
        else:
            mac = hmac.new(k.mkey, seq + plen + body, hashlib.sha256).digest()
            pkt = k.enc.update(plen + body) + mac
        self.seq_tx = (self.seq_tx + 1) % 2 ** 32
        self.s.sendall(pkt)

    def recv(self):
        k = self.rx
        seq = u32(self.seq_rx)
        if k.cipher == 'none':
            plen = self.need(4)
            body = self.need(struct.unpack('>I', plen)[0])
        elif k.gcm:
            plen = self.need(4)
            n = struct.unpack('>I', plen)[0]
            body = k.aead.decrypt(bytes(k.iv), self.need(n + 16), plen)
            k.next_iv()
        elif k.etm:
            plen = self.need(4)
            n = struct.unpack('>I', plen)[0]
            ct = self.need(n)
            mac = self.need(32)
            assert hmac.compare_digest(mac, hmac.new(k.mkey, seq + plen + ct, hashlib.sha256).digest()), 'bad MAC'
            body = k.dec.update(ct)
        else:
            first = k.dec.update(self.need(16))
            n = struct.unpack('>I', first[:4])[0]
            rest = k.dec.update(self.need(n + 4 - 16))
            whole = first + rest
            mac = self.need(32)
            assert hmac.compare_digest(mac, hmac.new(k.mkey, seq + whole, hashlib.sha256).digest()), 'bad MAC'
            body = whole[4:]
        self.seq_rx = (self.seq_rx + 1) % 2 ** 32
        pad = body[0]
        return body[1:len(body) - pad]


def host_key(kind):
    if kind == 'ed25519':
        key = ed25519.Ed25519PrivateKey.generate()
        algs = ['ssh-ed25519']
    elif kind == 'ecdsa':
        key = ec.generate_private_key(ec.SECP256R1())
        algs = ['ecdsa-sha2-nistp256']
    else:
        key = rsa.generate_private_key(public_exponent=65537, key_size=2048)
        algs = ['rsa-sha2-512', 'rsa-sha2-256']
    text = key.public_key().public_bytes(serialization.Encoding.OpenSSH, serialization.PublicFormat.OpenSSH)
    blob = base64.b64decode(text.split()[1])
    return key, algs, blob


def sign(key, alg, h):
    if alg == 'ssh-ed25519':
        return string(b'ssh-ed25519') + string(key.sign(h))
    if alg == 'ecdsa-sha2-nistp256':
        r, s = utils.decode_dss_signature(key.sign(h, ec.ECDSA(hashes.SHA256())))
        return string(alg.encode()) + string(mpint(r) + mpint(s))
    hh = hashes.SHA512() if alg.endswith('512') else hashes.SHA256()
    return string(alg.encode()) + string(key.sign(h, padding.PKCS1v15(), hh))


def choose(client, server, what):
    for name in client:
        if name in server:
            return name
    raise ValueError('nothing in common for ' + what)


def kex(c, opt, key, key_algs, blob, v_c, v_s, client_init=None):
    """one key exchange; client_init is the client's KEXINIT if it has come"""
    kexes = opt['kex'] + (['kex-strict-s-v00@openssh.com'] if opt['strict'] and c.session_id is None else [])
    mine = (bytes([20]) + os.urandom(16) + namelist(kexes) + namelist(key_algs) + namelist(opt['cipher']) +
            namelist(opt['cipher']) + namelist(opt['mac']) + namelist(opt['mac']) + namelist(['none']) +
            namelist(['none']) + namelist([]) + namelist([]) + b'\0' + u32(0))
    c.send(mine)
    theirs = client_init or c.recv()
    while theirs[0] != 20:
        theirs = c.recv()
    r = Reader(theirs)
    r.i = 17
    lists = [r.str().decode().split(',') for _ in range(10)]
    if c.session_id is None:
        c.strict = opt['strict'] and 'kex-strict-c-v00@openssh.com' in lists[0]
    kx = choose(lists[0], opt['kex'], 'kex')
    hk = choose(lists[1], key_algs, 'host key')
    enc_cs = choose(lists[2], opt['cipher'], 'cipher')
    enc_sc = choose(lists[3], opt['cipher'], 'cipher')
    mac_cs = None if 'gcm' in enc_cs else choose(lists[4], opt['mac'], 'mac')
    mac_sc = None if 'gcm' in enc_sc else choose(lists[5], opt['mac'], 'mac')
    log('kex', kx, hk, enc_cs, mac_cs, 'strict' if c.strict else 'not strict')
    m = c.recv()
    assert m[0] == 30, 'expected KEX_ECDH_INIT'
    q_c = Reader(m[1:]).str()
    if kx.startswith('curve25519'):
        e = x25519.X25519PrivateKey.generate()
        q_s = e.public_key().public_bytes(serialization.Encoding.Raw, serialization.PublicFormat.Raw)
        shared = e.exchange(x25519.X25519PublicKey.from_public_bytes(q_c))
    else:
        e = ec.generate_private_key(ec.SECP256R1())
        q_s = e.public_key().public_bytes(serialization.Encoding.X962, serialization.PublicFormat.UncompressedPoint)
        shared = e.exchange(ec.ECDH(), ec.EllipticCurvePublicKey.from_encoded_point(ec.SECP256R1(), q_c))
    k = mpint(int.from_bytes(shared, 'big'))
    h = hashlib.sha256(string(v_c) + string(v_s) + string(theirs) + string(mine) + string(blob) + string(q_c) +
                       string(q_s) + k).digest()
    if c.session_id is None:
        c.session_id = h
    c.send(bytes([31]) + string(blob) + string(q_s) + string(sign(key, hk, h)))

    def derive(letter, n):
        out = hashlib.sha256(k + h + letter + c.session_id).digest()
        while len(out) < n:
            out += hashlib.sha256(k + h + out).digest()
        return out[:n]

    def keys(enc, mac, iv_l, key_l, mac_l):
        gcm = 'gcm' in enc
        klen = 32 if '256' in enc else 16
        return Keys(enc, mac, derive(iv_l, 12 if gcm else 16), derive(key_l, klen),
                    derive(mac_l, 32) if mac else b'')

    c.send(bytes([21]))
    c.tx = keys(enc_sc, mac_sc, b'B', b'D', b'F')
    if c.strict:
        c.seq_tx = 0
    m = c.recv()
    assert m[0] == 21, 'expected NEWKEYS, got %d' % m[0]
    c.rx = keys(enc_cs, mac_cs, b'A', b'C', b'E')
    if c.strict:
        c.seq_rx = 0
    log('keys in use')


def serve(logpath, opt):
    global LOG
    LOG = open(logpath, 'w')
    while True:
        try:
            ls = socket.socket()
            ls.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
            ls.bind(('0.0.0.0' if opt['any'] else '10.77.0.1', opt['port']))
            ls.listen(1)
            break
        except OSError:
            ls.close()
            time.sleep(0.2)
    log('listening')
    s, _ = ls.accept()
    try:
        session(s, opt)
    except EOFError:
        log('the client closed the connection')
    except Exception as ex:
        log('error', repr(ex))
    s.close()
    ls.close()
    log('done')


def session(s, opt):
    key, key_algs, blob = host_key(opt['key'])
    if opt['hostalg']:
        key_algs = opt['hostalg']
    log('fingerprint', 'SHA256:' + base64.b64encode(hashlib.sha256(blob).digest()).decode().rstrip('='))
    c = Conn(s, opt)
    v_s = b'SSH-2.0-LabSSH_1.0'
    s.sendall(b'A made-up server, for tests\r\n' + v_s + b'\r\n')
    v_c = c.line()
    log('client', v_c.decode())
    kex(c, opt, key, key_algs, blob, v_c, v_s)
    m = c.recv()
    assert m[0] == 5 and Reader(m[1:]).str() == b'ssh-userauth'
    c.send(bytes([6]) + string(b'ssh-userauth'))
    # logging in
    tries = 0
    while True:
        m = c.recv()
        r = Reader(m[1:])
        user, service, method = r.str(), r.str(), r.str()
        if method == b'password' and not opt['kbd']:
            r.bool()
            pw = r.str()
            tries += 1
            log('password try', tries, 'right' if (user, pw) == (USER, PASSWORD) else 'wrong')
            if (user, pw) == (USER, PASSWORD):
                break
        elif method == b'keyboard-interactive':
            c.send(bytes([60]) + string(b'') + string(b'Made-up lab') + string(b'') + u32(1) +
                   string(b'Password: ') + b'\0')
            a = c.recv()
            ra = Reader(a[1:])
            n = ra.u32()
            pw = ra.str() if n else b''
            tries += 1
            log('keyboard-interactive try', tries, 'right' if (user, pw) == (USER, PASSWORD) else 'wrong')
            if (user, pw) == (USER, PASSWORD):
                break
        c.send(bytes([51]) + namelist(['keyboard-interactive'] if opt['kbd'] else ['password', 'keyboard-interactive']) + b'\0')
    c.send(bytes([53]) + string(b'Welcome to the made-up lab.\r\n') + string(b''))
    c.send(bytes([52]))
    log('logged in')
    c.send(bytes([80]) + string(b'hostkeys-00@openssh.com') + b'\0' + string(blob))
    c.send(bytes([80]) + string(b'made-up-request@lab') + b'\1')
    # the channel (the answer to the request may come before or after)
    m = c.recv()
    while m[0] in (81, 82):
        log('global request answer', m[0])
        m = c.recv()
    r = Reader(m[1:])
    assert m[0] == 90 and r.str() == b'session'
    theirs, window, maxpkt = r.u32(), r.u32(), r.u32()
    log('channel window', window, 'packet', maxpkt)
    c.send(bytes([91]) + u32(theirs) + u32(7) + u32(1 << 20) + u32(32768))
    while True:
        m = c.recv()
        if m[0] in (81, 82):
            log('global request answer', m[0])
            continue
        r = Reader(m[1:])
        assert m[0] == 98
        r.u32()
        what, reply = r.str(), r.bool()
        if what == b'pty-req':
            term, cols, rows = r.str(), r.u32(), r.u32()
            r.u32(), r.u32()
            log('pty', term.decode(), cols, rows, 'modes', r.str().hex())
        log('channel request', what.decode())
        if reply:
            c.send(bytes([99]) + u32(theirs))
        if what == b'shell':
            break
    sent = 0

    def out(data):
        nonlocal window, sent
        while data:
            while window == 0:
                handle(c.recv())
            k = min(len(data), window, maxpkt)
            c.send(bytes([94]) + u32(theirs) + string(data[:k]))
            window -= k
            sent += k
            data = data[k:]

    line = b''
    done = False

    def handle(m):
        nonlocal window, line, done
        r = Reader(m[1:])
        if m[0] == 93:
            r.u32()
            window += r.u32()
        elif m[0] == 98:
            r.u32()
            what = r.str()
            r.bool()
            if what == b'window-change':
                log('window change', r.u32(), r.u32())
        elif m[0] == 94:
            r.u32()
            for b in r.str():
                if b == 13:
                    log('line', repr(line))
                    if line == b'quit':
                        done = True
                        return
                    if line == b'big':
                        out(b'\r\n' + b''.join(b'%05d made-up text to fill the window\r\n' % i for i in range(500)))
                        log('big sent')
                    elif line == b'rekey':
                        kex(c, opt, key, key_algs, blob, v_c, v_s)
                        out(b'\r\nnew keys\r\n')
                    else:
                        out(b'\r\nyou typed: ' + line + b'\r\n')
                    out(b'lab$ ')
                    line = b''
                elif b in (8, 127):
                    if line:
                        line = line[:-1]
                        out(b'\b \b')
                elif b >= 32:
                    line += bytes([b])
                    out(bytes([b]))
        elif m[0] == 20:
            kex(c, opt, key, key_algs, blob, v_c, v_s, client_init=m)
        elif m[0] in (81, 82):
            log('global request answer', m[0])
        elif m[0] in (96, 97, 1):
            done = True

    E = '\x1b'
    out(('Hello from the lab: ' + E + '[32mgreen' + E + '[0m, ' + E + '[1;33myellow' + E + '[0m\r\n'
         '┌──────┐ é ü ñ ← ↑ → ↓\r\n└──────┘\r\nlab$ ').encode())
    while not done:
        handle(c.recv())
    log('sent', sent)
    c.send(bytes([98]) + u32(theirs) + string(b'exit-status') + b'\0' + u32(0))
    c.send(bytes([96]) + u32(theirs))
    c.send(bytes([97]) + u32(theirs))
    try:
        while True:
            m = c.recv()
            if m[0] in (97, 1):
                log('client closed the channel')
                break
    except EOFError:
        pass


def options(argv):
    opt = {'key': 'ed25519', 'kex': ['curve25519-sha256', 'curve25519-sha256@libssh.org', 'ecdh-sha2-nistp256'],
           'cipher': ['aes128-gcm@openssh.com', 'aes256-gcm@openssh.com', 'aes128-ctr', 'aes256-ctr'],
           'mac': ['hmac-sha2-256-etm@openssh.com', 'hmac-sha2-256'], 'kbd': False, 'strict': True,
           'port': 2222, 'any': False, 'hostalg': None}
    i = 0
    while i < len(argv):
        a = argv[i]
        if a in ('--key', '--port'):
            opt[a[2:]] = argv[i + 1] if a == '--key' else int(argv[i + 1]); i += 1
        elif a in ('--kex', '--cipher', '--mac', '--hostalg'):
            opt[a[2:]] = argv[i + 1].split(','); i += 1
        elif a == '--kbd': opt['kbd'] = True
        elif a == '--no-strict': opt['strict'] = False
        elif a == '--any': opt['any'] = True
        i += 1
    return opt


if __name__ == '__main__':
    serve(sys.argv[1], options(sys.argv[2:]))
