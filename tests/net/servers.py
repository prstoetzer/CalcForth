#!/usr/bin/env python3
"""Test servers for CalcForth's host-net build, on the computer's side of
the cf0 TAP link (10.77.0.1).  DNS answers test.lan and pool.ntp.org with
10.77.0.1; NTP, HTTP (8080), HTTPS (8443 RSA, 8444 ECDSA), a TCP line echo
(7007) and a UDP echo (7008) run in threads until killed."""
import os, socket, ssl, struct, threading, time, http.server, socketserver, sys

HERE = os.path.dirname(os.path.abspath(__file__))
NAMES = {b"test.lan": "10.77.0.1", b"pool.ntp.org": "10.77.0.1", b"time.test": "10.77.0.1", b"api.open-meteo.com": "10.77.0.1"}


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
        elif p.startswith("/q?"):
            self.send(200, ("query was " + p[3:] + "\r\n").encode())
        else:
            self.send(404, b"not found\r\n")

    def do_HEAD(self):
        self.send(200, b"")

    def do_POST(self):
        n = int(self.headers.get("Content-Length", 0))
        body = self.rfile.read(n)
        reply = b"got %d bytes of %s: %s\r\n" % (n, self.headers.get("Content-Type", "?").encode(), body)
        self.send(201, reply)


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
    for t in [dns, ntp, tcp_echo, udp_echo]:
        threading.Thread(target=t, daemon=True).start()
    threading.Thread(target=http_server, args=(8080,), daemon=True).start()
    threading.Thread(target=http_server, args=(8443, os.path.join(HERE, "server.pem"), os.path.join(HERE, "server.key")), daemon=True).start()
    threading.Thread(target=http_server, args=(8444, os.path.join(HERE, "ec.pem"), os.path.join(HERE, "ec.key")), daemon=True).start()
    threading.Thread(target=http_server, args=(443, os.path.join(HERE, "server.pem"), os.path.join(HERE, "server.key")), daemon=True).start()
    print("servers up", flush=True)
    while True:
        time.sleep(3600)
