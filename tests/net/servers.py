#!/usr/bin/env python3
"""Test servers for CalcForth's host-net build, on the computer's side of
the cf0 TAP link (10.77.0.1).  DNS answers test.lan and pool.ntp.org with
10.77.0.1; NTP, HTTP (8080), HTTPS (8443 RSA, 8444 ECDSA), a TCP line echo
(7007) and a UDP echo (7008) run in threads until killed."""
import base64, hashlib, json, os, socket, ssl, struct, threading, time, http.server, socketserver, sys
import urllib.parse

HERE = os.path.dirname(os.path.abspath(__file__))
NAMES = {b"test.lan": "10.77.0.1", b"pool.ntp.org": "10.77.0.1", b"time.test": "10.77.0.1", b"api.open-meteo.com": "10.77.0.1",
         b"assets.test": "10.77.0.1"}
RELEASE = os.path.join(HERE, "release")   # files for the updater's checks (update_net.py makes them)
TAG = "v9.9.9"   # the release that "latest" leads to


def asset_id(name):   # GitHub names a release file's blob by a UUID, not by its name
    h = hashlib.sha256(name.encode()).hexdigest()
    return "%s-%s-%s-%s-%s" % (h[:8], h[8:12], h[12:16], h[16:20], h[20:32])


def b64url(data):
    return base64.urlsafe_b64encode(data).rstrip(b"=").decode()


def signed_query(name):
    """The query of a release file's address as GitHub gives it: a storage
    signature and a JWT, so the address is about 1,100 characters long
    (GitHub's are 900 to 960).  Without all of it GitHub answers 618."""
    q = lambda t: urllib.parse.quote(t, safe="")
    claims = {"iss": "github.com", "aud": "release-assets.test", "key": "key1", "exp": 1798000000,
              "nbf": 1797999700, "path": "releaseassetproduction.blob.test", "name": name, "pad": "x" * 200}
    body = b64url(json.dumps(claims, separators=(",", ":")).encode())
    head = b64url(b'{"alg":"HS256","typ":"JWT"}')
    jwt = "%s.%s.%s" % (head, body, b64url(hashlib.sha256(body.encode()).digest()))
    return "&".join([
        "sp=r", "sv=2018-11-09", "sr=b", "spr=https", "se=2026-12-19T12%3A00%3A00Z",
        "rscd=attachment%3B+filename%3D" + q(name), "rsct=application%2Foctet-stream",
        "skoid=00000000-0000-4000-8000-000000000001", "sktid=00000000-0000-4000-8000-000000000002",
        "skt=2026-12-19T11%3A00%3A00Z", "ske=2026-12-19T13%3A00%3A00Z", "sks=b", "skv=2018-11-09",
        "sig=" + q(base64.b64encode(hashlib.sha256(name.encode()).digest()).decode()), "jwt=" + jwt,
        "response-content-disposition=attachment%3B%20filename%3D" + q(name),
        "response-content-type=application%2Foctet-stream"])


def signed_url(name):
    return ("https://assets.test:8443/github-production-release-asset/123456789/%s?%s"
            % (asset_id(name), signed_query(name)))


def dns():
    s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    s.bind(("0.0.0.0", 53))
    while True:
        q, addr = s.recvfrom(512)
        tid, flags, qd = struct.unpack(">HHH", q[:6])
        i, labels = 12, []
        while q[i]:
            labels.append(q[i + 1:i + 1 + q[i]]); i += q[i] + 1
        qend = i + 5
        name = b".".join(labels).lower()
        ip = NAMES.get(name)
        if ip:
            hdr = struct.pack(">HHHHHH", tid, 0x8180, 1, 1, 0, 0)
            ans = b"\xc0\x0c" + struct.pack(">HHIH", 1, 1, 60, 4) + socket.inet_aton(ip)
        else:
            hdr = struct.pack(">HHHHHH", tid, 0x8183, 1, 0, 0, 0)
            ans = b""
        s.sendto(hdr + q[12:qend] + ans, addr)


def ntp():
    s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    s.bind(("0.0.0.0", 123))
    while True:
        q, addr = s.recvfrom(512)
        t = time.time() + 2208988800
        secs, frac = int(t), int((t % 1) * 2**32)
        r = bytearray(48)
        r[0] = (0 << 6) | (4 << 3) | 4  # LI 0, version 4, server
        r[1] = 2                          # stratum
        r[24:32] = q[40:48]               # originate = client's transmit
        struct.pack_into(">II", r, 32, secs, frac)
        struct.pack_into(">II", r, 40, secs, frac)
        s.sendto(bytes(r), addr)


def tcp_echo():
    srv = socket.socket(); srv.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
    srv.bind(("0.0.0.0", 7007)); srv.listen(5)
    while True:
        c, _ = srv.accept()
        def serve(c):
            f = c.makefile("rwb")
            f.write(b"ECHO READY\r\n"); f.flush()
            for line in f:
                f.write(b"> " + line.rstrip(b"\r\n").upper() + b"\r\n"); f.flush()
                if line.strip() == b"BYE":
                    break
            c.close()
        threading.Thread(target=serve, args=(c,), daemon=True).start()


def udp_echo():
    s = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
    s.bind(("0.0.0.0", 7008))
    while True:
        d, addr = s.recvfrom(2048)
        s.sendto(b"udp:" + d[::-1], addr)


BIG = bytes((i * 7 + i // 256) & 0xFF for i in range(200 * 1024))
PROG = b""": NET-HELLO ( -- ) .\" Hello from the network\" CR ;
: NET-SQUARE ( n -- n*n ) DUP * ;
.( prog.fs loaded over the network) CR
"""


try:
    HELLO = open(os.path.join(HERE, "hello-net.fs"), "rb").read()
except OSError:
    HELLO = b".( hello-net.fs is missing) CR\n"
PAGE = b"<html><head><title>Example Domain</title></head><body>A page for the self-test.</body></html>\r\n"


class H(http.server.BaseHTTPRequestHandler):
    protocol_version = "HTTP/1.1"

    def log_message(self, *a):
        pass

    def send(self, code, body, ctype="text/plain", extra=()):
        self.send_response(code)
        self.send_header("Content-Type", ctype)
        self.send_header("Content-Length", str(len(body)))
        for k, v in extra:
            self.send_header(k, v)
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        p = self.path
        if p == "/":
            self.send(200, PAGE, "text/html")
        elif p == "/hello-net.fs":
            self.send(200, HELLO)
        elif p == "/hello.txt":
            self.send(200, b"Hello from the test server\r\nSecond line\r\n")
        elif p == "/prog.fs":
            self.send(200, PROG)
        elif p == "/big":
            self.send(200, BIG, "application/octet-stream")
        elif p == "/redirect":
            self.send(302, b"moved", extra=[("Location", "/hello.txt")])
        elif p == "/relative/redirect":
            self.send(301, b"", extra=[("Location", "../hello.txt")])
        elif p == "/abs-redirect":
            self.send(307, b"", extra=[("Location", "http://test.lan:8080/hello.txt")])
        elif p == "/loop":
            self.send(302, b"", extra=[("Location", "/loop")])
        elif p == "/chunked":
            self.send_response(200)
            self.send_header("Content-Type", "text/plain")
            self.send_header("Transfer-Encoding", "chunked")
            self.end_headers()
            for part in [b"chunk one\r\n", b"chunk two is longer\r\n", b"x" * 3000 + b"\r\n", b"last\r\n"]:
                self.wfile.write(b"%x;ext=1\r\n" % len(part) + part + b"\r\n")
            self.wfile.write(b"0\r\nX-Trailer: yes\r\n\r\n")
        elif p == "/close":
            self.send_response(200)
            self.send_header("Content-Type", "text/plain")
            self.send_header("Connection", "close")
            self.end_headers()
            self.wfile.write(b"no length, ends when the connection closes\r\n")
            self.close_connection = True
        elif p == "/utf8":
            self.send(200, "café “quoted” — dash … °C ☃ end\r\n".encode(), "text/plain; charset=utf-8")
        elif p.startswith("/v1/forecast?"):
            body = (b'{"latitude":51.5,"longitude":0.0,"generationtime_ms":0.05,"utc_offset_seconds":0,'
                    b'"timezone":"GMT","elevation":7.0,"current_units":{"time":"iso8601","interval":"seconds",'
                    b'"temperature_2m":"\xc2\xb0C","relative_humidity_2m":"%","wind_speed_10m":"km/h","weather_code":"wmo code"},'
                    b'"current":{"time":"2026-12-09T02:00","interval":900,"temperature_2m":-3.4,'
                    b'"relative_humidity_2m":87,"wind_speed_10m":12.25,"weather_code":61}}')
            self.send(200, body, "application/json")
        elif p.startswith("/release/latest/download/"):   # as GitHub does: to the newest release,
            name = p.rsplit("/", 1)[1]
            self.send(302, b"", extra=[("Location", "https://test.lan:8443/release/download/%s/%s" % (TAG, name))])
        elif p.startswith("/release/download/%s/" % TAG):   # then to a signed address on another host
            self.send(302, b"", extra=[("Location", signed_url(p.rsplit("/", 1)[1]))])
        elif p.startswith("/github-production-release-asset/"):
            self.signed_asset(p)
        elif p == "/qredirect?x=1":   # a redirect to another query of the same path
            self.send(302, b"", extra=[("Location", "?moved=yes")])
        elif p == "/qredirect?moved=yes":
            self.send(200, b"query redirect followed: moved=yes\r\n")
        elif p == "/next-redirect":   # a path whose query holds a URL
            self.send(302, b"", extra=[("Location", "/q?next=https://x.test/y")])
        elif p.startswith("/long-redirect"):   # a redirect longer than the old 512-byte buffers
            self.send(302, b"", extra=[("Location", "/long-target?" + "a" * 1100)])
        elif p.startswith("/long-target?"):
            self.send(200, b"long redirect followed, query of %d characters\r\n" % len(p.split("?", 1)[1]))
        elif p == "/too-long-redirect":   # one longer than CalcForth follows: not to be followed cut short
            self.send(302, b"", extra=[("Location", "/hello.txt?" + "b" * 1600)])
        elif p.startswith("/hello.txt?"):
            print("CUT REDIRECT FOLLOWED", len(p), flush=True)
            self.send(200, b"a cut redirect was followed\r\n")
        elif p.startswith("/assets/"):
            self.asset(p.split("?", 1)[0].rsplit("/", 1)[1])
        elif p.startswith("/cut/"):   # says the whole length, sends half, and hangs up
            data = self.release_file(p.rsplit("/", 1)[1])
            if data is None:
                return
            self.send_response(200)
            self.send_header("Content-Length", str(len(data)))
            self.end_headers()
            self.wfile.write(data[:len(data) // 2])
            self.wfile.flush()
            self.close_connection = True
        elif p.startswith("/q?"):
            self.send(200, ("query was " + p[3:] + "\r\n").encode())
        else:
            self.send(404, b"not found\r\n")

    def signed_asset(self, p):   # GitHub's release-assets host: the whole signed address, or 618
        path, _, query = p.partition("?")
        names = os.listdir(RELEASE) if os.path.isdir(RELEASE) else []
        name = next((n for n in names if asset_id(n) == path.rsplit("/", 1)[1]), None)
        if name is None:
            return self.send(404, b"not found\r\n")
        if query != signed_query(name):
            print("ASSET %s %d 618" % (name, len(p)), flush=True)
            body = b"jwt:jwt-not-provided"
            self.send_response(618, "jwt:jwt-not-provided")
            self.send_header("Content-Type", "text/plain")
            self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            self.wfile.write(body)
            return
        print("ASSET %s %d ok" % (name, len(p)), flush=True)
        self.asset(name)

    def release_file(self, name):
        path = os.path.join(RELEASE, os.path.basename(name))
        if not os.path.isfile(path):
            self.send(404, b"not found\r\n")
            return None
        with open(path, "rb") as f:
            return f.read()

    def asset(self, name):   # a release file, with HTTP ranges as GitHub's servers have
        data = self.release_file(name)
        if data is None:
            return
        rng = self.headers.get("Range")
        if not rng:
            self.send(200, data, "application/octet-stream")
            return
        print("RANGE %s %s" % (name, rng), flush=True)
        start = int(rng.split("=", 1)[1].split("-", 1)[0])
        if start >= len(data):
            self.send(416, b"", extra=[("Content-Range", "bytes */%d" % len(data))])
        else:
            self.send(206, data[start:], "application/octet-stream",
                      extra=[("Content-Range", "bytes %d-%d/%d" % (start, len(data) - 1, len(data)))])

    def chat(self, body):
        try:
            req = json.loads(body)
        except ValueError:
            return self.send(400, b'{"error":{"message":"that is not JSON"}}', "application/json")
        msgs = req.get("messages", [])
        last = msgs[-1]["content"] if msgs else ""
        print("CHAT", self.path, req.get("model"), len(msgs), repr(last[:40]), flush=True)
        if self.path == "/api/chat":
            reply = {"model": req.get("model"), "message": {"role": "assistant", "content": "Ollama heard: " + last},
                     "done": True}
            return self.send(200, json.dumps(reply).encode(), "application/json")
        if self.headers.get("Authorization") != "Bearer sk-made-up":
            return self.send(401, b'{"error":{"message":"Incorrect API key provided"}}', "application/json")
        text = 'You said "%s".\nMessages: %d, caf\u00e9 \u2014 end' % (last, len(msgs))
        reply = {"id": "made-up", "object": "chat.completion", "model": req.get("model"),
                 "choices": [{"index": 0, "message": {"role": "assistant", "content": text},
                              "finish_reason": "stop"}]}
        self.send(200, json.dumps(reply).encode(), "application/json")

    def do_HEAD(self):
        self.send(200, b"")

    def do_POST(self):
        n = int(self.headers.get("Content-Length", 0))
        body = self.rfile.read(n)
        if self.path in ("/v1/chat/completions", "/api/chat"):   # a made-up language model
            return self.chat(body)
        reply = b"got %d bytes of %s: %s\r\n" % (n, self.headers.get("Content-Type", "?").encode(), body)
        self.send(201, reply)


# ---------------------------------------------------------------- MQTT
MQTT_CLIENTS = []   # [socket, [topic filters]]
MQTT_LOCK = threading.Lock()


def mqtt_match(flt, topic):
    f, t = flt.split("/"), topic.split("/")
    for i, part in enumerate(f):
        if part == "#":
            return True
        if i >= len(t) or (part != "+" and part != t[i]):
            return False
    return len(f) == len(t)


def mqtt_packet(first, body):
    n, ln = len(body), b""
    while True:
        b = n & 127
        n >>= 7
        ln += bytes([b | (128 if n else 0)])
        if not n:
            return bytes([first]) + ln + body


def mqtt_client(c):
    """A broker for one client: MQTT 3.1.1, QoS 0, user n0call and the lab's password if a login is given."""
    f = c.makefile("rb")
    me = [c, []]

    def read():
        first = f.read(1)
        if not first:
            raise EOFError
        n, sh = 0, 0
        while True:
            b = f.read(1)[0]
            n |= (b & 127) << sh
            sh += 7
            if not b & 128:
                break
        return first[0], f.read(n)

    try:
        first, body = read()
        assert first == 0x10 and body[2:6] == b"MQTT"
        flags = body[7]
        i = 10
        cid_n = struct.unpack(">H", body[i:i + 2])[0]; cid = body[i + 2:i + 2 + cid_n]; i += 2 + cid_n
        user = pw = None
        if flags & 0x80:
            un = struct.unpack(">H", body[i:i + 2])[0]; user = body[i + 2:i + 2 + un]; i += 2 + un
        if flags & 0x40:
            pn = struct.unpack(">H", body[i:i + 2])[0]; pw = body[i + 2:i + 2 + pn]; i += 2 + pn
        code = 0 if user is None or (user, pw) == (b"n0call", b"made-up pw") else 4
        print("MQTT connect", cid.decode(), "user", user, "code", code, flush=True)
        c.sendall(mqtt_packet(0x20, bytes([0, code])))
        if code:
            return
        with MQTT_LOCK:
            MQTT_CLIENTS.append(me)
        while True:
            first, body = read()
            kind = first & 0xF0
            if kind == 0x30:   # PUBLISH: to everyone whose filter matches, at QoS 0
                tn = struct.unpack(">H", body[:2])[0]
                topic = body[2:2 + tn].decode()
                msg = body[2 + tn:]
                print("MQTT publish", topic, len(msg), "retain" if first & 1 else "", flush=True)
                out = mqtt_packet(0x30, struct.pack(">H", tn) + topic.encode() + msg)
                with MQTT_LOCK:
                    for sock, filters in MQTT_CLIENTS:
                        if any(mqtt_match(x, topic) for x in filters):
                            try:
                                sock.sendall(out)
                            except OSError:
                                pass
            elif kind == 0x80:   # SUBSCRIBE
                pid = body[:2]
                tn = struct.unpack(">H", body[2:4])[0]
                me[1].append(body[4:4 + tn].decode())
                print("MQTT subscribe", me[1][-1], flush=True)
                c.sendall(mqtt_packet(0x90, pid + b"\x00"))
                if mqtt_match(me[1][-1], "lab/kept"):   # a retained message, as a broker keeps one
                    c.sendall(mqtt_packet(0x31, struct.pack(">H", 8) + b"lab/kept" + b"kept for you"))
            elif kind == 0xC0:
                print("MQTT ping", flush=True)
                c.sendall(bytes([0xD0, 0]))
            elif kind == 0xE0:
                print("MQTT disconnect", flush=True)
                return
    except (EOFError, OSError, IndexError, AssertionError) as e:
        print("MQTT client gone", repr(e), flush=True)
    finally:
        with MQTT_LOCK:
            if me in MQTT_CLIENTS:
                MQTT_CLIENTS.remove(me)
        c.close()


def mqtt_broker():
    srv = socket.socket(); srv.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
    srv.bind(("0.0.0.0", 1883)); srv.listen(5)
    while True:
        c, _ = srv.accept()
        threading.Thread(target=mqtt_client, args=(c,), daemon=True).start()


# ---------------------------------------------------------------- SMTP
def smtp_client(c, n):
    """A mail server for one client: n0call and the lab's password; the message goes in mail-N.eml."""
    f = c.makefile("rb")

    def say(t):
        c.sendall(t.encode() + b"\r\n")

    def line():
        l = f.readline()
        if not l:
            raise EOFError
        return l.rstrip(b"\r\n")

    try:
        say("220 test.lan made-up mail server")
        authed = False
        while True:
            cmd = line()
            up = cmd.upper()
            print("SMTP", cmd[:60].decode("latin-1"), flush=True)
            if up.startswith(b"EHLO"):
                say("250-test.lan hello\r\n250-AUTH PLAIN LOGIN\r\n250 8BITMIME")
            elif up.startswith(b"AUTH PLAIN "):
                authed = base64.b64decode(cmd[11:]) == b"\0n0call\0made-up pw"
                say("235 2.7.0 welcome" if authed else "535 5.7.8 those are not right")
            elif up.startswith(b"MAIL FROM:"):
                say("250 2.1.0 ok" if authed else "530 5.7.0 log in first")
            elif up.startswith(b"RCPT TO:"):
                say("550 5.1.1 no such person" if b"nobody@" in cmd else "250 2.1.5 ok")
            elif up == b"DATA":
                say("354 go ahead")
                msg = []
                while True:
                    l = line()
                    if l == b".":
                        break
                    msg.append(l)
                with open(os.path.join(HERE, "mail-%d.eml" % n), "wb") as out:
                    out.write(b"\n".join(msg) + b"\n")
                say("250 2.0.0 queued")
            elif up == b"QUIT":
                say("221 2.0.0 bye")
                return
            else:
                say("502 5.5.1 not that")
    except (EOFError, OSError) as e:
        print("SMTP gone", repr(e), flush=True)
    finally:
        c.close()


def smtp_server():
    ctx = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
    ctx.load_cert_chain(os.path.join(HERE, "server.pem"), os.path.join(HERE, "server.key"))
    srv = socket.socket(); srv.setsockopt(socket.SOL_SOCKET, socket.SO_REUSEADDR, 1)
    srv.bind(("0.0.0.0", 465)); srv.listen(5)
    n = 0
    while True:
        c, _ = srv.accept()
        n += 1
        try:
            c = ctx.wrap_socket(c, server_side=True)
        except (ssl.SSLError, OSError):
            continue
        threading.Thread(target=smtp_client, args=(c, n), daemon=True).start()


class TS(socketserver.ThreadingMixIn, http.server.HTTPServer):
    daemon_threads = True
    allow_reuse_address = True


def http_server(port, cert=None, key=None):
    srv = TS(("0.0.0.0", port), H)
    if cert:
        ctx = ssl.SSLContext(ssl.PROTOCOL_TLS_SERVER)
        ctx.load_cert_chain(cert, key)
        srv.socket = ctx.wrap_socket(srv.socket, server_side=True)
    srv.serve_forever()


if __name__ == "__main__":
    for t in [dns, ntp, tcp_echo, udp_echo, mqtt_broker, smtp_server]:
        threading.Thread(target=t, daemon=True).start()
    threading.Thread(target=http_server, args=(8080,), daemon=True).start()
    threading.Thread(target=http_server, args=(8443, os.path.join(HERE, "server.pem"), os.path.join(HERE, "server.key")), daemon=True).start()
    threading.Thread(target=http_server, args=(8444, os.path.join(HERE, "ec.pem"), os.path.join(HERE, "ec.key")), daemon=True).start()
    threading.Thread(target=http_server, args=(443, os.path.join(HERE, "server.pem"), os.path.join(HERE, "server.key")), daemon=True).start()
    print("servers up", flush=True)
    while True:
        time.sleep(3600)
