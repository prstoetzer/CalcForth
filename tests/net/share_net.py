#!/usr/bin/env python3
"""The Share files program (apps/net/share.fs) over the test network: the
PIN, the page, and files sent, fetched, listed, renamed and deleted, as a
browser or curl would.

    python3 share_net.py build/host-net/calcforth   (run.sh runs it, in its work folder)
"""
import base64
import http.client
import json
import os
import socket
import subprocess
import sys
import time

FORTH = os.path.realpath(sys.argv[1])
HERE = os.getcwd()
CARD = os.path.join(HERE, 'share-card')
HOST, PORT, PIN = '10.77.0.2', 8090, '4711'
passed = failed = 0


def check(ok, what):
    global passed, failed
    if ok:
        passed += 1
    else:
        failed += 1
        print('FAIL:', what)


def auth(pin=PIN):
    return {'Authorization': 'Basic ' + base64.b64encode(('anyone:' + pin).encode()).decode()}


def ask(method, path, body=None, headers=None):
    c = http.client.HTTPConnection(HOST, PORT, timeout=20)
    h = auth() if headers is None else headers
    c.request(method, path, body=body, headers=h)
    r = c.getresponse()
    data = r.read()
    c.close()
    return r.status, dict((k.lower(), v) for k, v in r.getheaders()), data


def raw(text, body=b''):
    """A request as it is written, for paths a client would tidy."""
    s = socket.create_connection((HOST, PORT), timeout=20)
    s.sendall(text.encode() + body)
    got = b''
    while True:
        b = s.recv(4096)
        if not b:
            break
        got += b
    s.close()
    return got


def main():
    os.makedirs(CARD, exist_ok=True)
    with open('share.fs', 'w') as f:
        f.write('S" CalcLab" S" forth2012" WIFI-CONNECT THROW\n'
                'INCLUDE apps/net/share.fs\n'
                'S" %s" SHARE-ROOT PLACE  S" %s" SHARE-PIN  %d TO SHARE-PORT\n'
                'SHARE\n' % (CARD, PIN, PORT))
    log = open('share-forth.out', 'w')
    proc = subprocess.Popen([FORTH, '-q', 'share.fs'], stdin=subprocess.DEVNULL, stdout=log, stderr=log)
    try:
        for _ in range(100):
            try:
                socket.create_connection((HOST, PORT), timeout=1).close()
                break
            except OSError:
                time.sleep(0.2)
        run()
    finally:
        proc.kill()
        proc.wait()
        log.close()
    print('share files: %d passed, %d failed' % (passed, failed))


def run():
    st, h, _ = ask('GET', '/', headers={})
    check(st == 401 and 'basic' in h.get('www-authenticate', '').lower(), 'no PIN: asked for one (%d)' % st)
    st, _, _ = ask('GET', '/', headers=auth('1234'))
    check(st == 401, 'the wrong PIN: refused (%d)' % st)
    st, h, page = ask('GET', '/')
    check(st == 200 and h.get('content-type', '').startswith('text/html') and b'PicoCalc files' in page,
          'the page (%d %s)' % (st, h.get('content-type')))

    st, _, _ = ask('PUT', '/files/docs/note.txt', b'hello')
    check(st == 201 and open(os.path.join(CARD, 'docs/note.txt'), 'rb').read() == b'hello', 'a file sent (%d)' % st)
    big = bytes((i * 7 + i // 256) & 255 for i in range(200000))
    st, _, _ = ask('PUT', '/files/docs/big.bin', big)
    check(st == 201 and open(os.path.join(CARD, 'docs/big.bin'), 'rb').read() == big, '200 KB sent (%d)' % st)
    got = raw('PUT /files/docs/cont.txt HTTP/1.1\r\nHost: x\r\nAuthorization: %s\r\nContent-Length: 6\r\n'
              'Expect: 100-continue\r\n\r\n' % auth()['Authorization'], b'curl!\n')
    check(got.startswith(b'HTTP/1.1 100 Continue') and b'201 Created' in got, 'Expect: 100-continue, as curl sends')
    st, _, _ = ask('PUT', '/files/docs/caf%C3%A9%20au%20lait.txt', b'utf-8 name')
    check(st == 201 and os.path.exists(os.path.join(CARD, 'docs/café au lait.txt')), 'a name with a space and UTF-8')

    st, h, data = ask('GET', '/files/docs')
    items = json.loads(data) if st == 200 else []
    names = {i['name']: i for i in items}
    check(st == 200 and h.get('content-type') == 'application/json', 'a folder, as JSON (%d)' % st)
    check(names.get('note.txt', {}).get('size') == 5 and names['note.txt']['dir'] is False, 'its list: %r' % items)
    check('café au lait.txt' in names and names.get('big.bin', {}).get('size') == 200000, 'its list: %r' % names.keys())
    st, h, data = ask('GET', '/files/docs/big.bin')
    check(st == 200 and data == big and h.get('content-length') == '200000', 'a file fetched (%d)' % st)
    st, h, data = ask('HEAD', '/files/docs/note.txt')
    check(st == 200 and h.get('content-length') == '5' and data == b'', 'HEAD (%d)' % st)
    st, h, data = ask('GET', '/files/')
    check(st == 200 and any(i['name'] == 'docs' and i['dir'] for i in json.loads(data)), 'the top of the card')

    st, _, _ = ask('POST', '/mkdir/docs/sub/deeper')
    check(st == 201 and os.path.isdir(os.path.join(CARD, 'docs/sub/deeper')), 'folders made (%d)' % st)
    st, _, _ = ask('POST', '/rename/docs/note.txt?to=%2Fdocs%2Fsub%2Frenamed%20note.txt')
    check(st == 200 and os.path.exists(os.path.join(CARD, 'docs/sub/renamed note.txt')), 'renamed and moved (%d)' % st)
    st, _, _ = ask('DELETE', '/files/docs/sub/renamed%20note.txt')
    check(st == 200 and not os.path.exists(os.path.join(CARD, 'docs/sub/renamed note.txt')), 'deleted (%d)' % st)
    st, _, _ = ask('DELETE', '/files/docs/sub')
    check(st == 409 and os.path.isdir(os.path.join(CARD, 'docs/sub')), 'a folder with things in it stays (%d)' % st)
    st, _, _ = ask('DELETE', '/files/docs/sub/deeper')
    check(st == 200 and not os.path.exists(os.path.join(CARD, 'docs/sub/deeper')), 'an empty folder deleted')

    for path in ('/files/../share.fs', '/files/docs/%2e%2e/%2e%2e/share.fs', '/files/docs\\..\\x'):
        got = raw('GET %s HTTP/1.1\r\nHost: x\r\nAuthorization: %s\r\n\r\n' % (path, auth()['Authorization']))
        check(got.startswith(b'HTTP/1.1 403'), 'off the card: refused: %s %r' % (path, got[:30]))
    st, _, _ = ask('GET', '/files/nothere.txt')
    check(st == 404, 'not there (%d)' % st)
    st, _, _ = ask('POST', '/files/docs/big.bin', b'x')
    check(st == 405, 'POST to a file (%d)' % st)
    st, _, _ = ask('GET', '/elsewhere')
    check(st == 404, 'not a thing it serves (%d)' % st)
    tool()


def tool():
    """tools/picocalc.py and its MCP server, over Wi-Fi."""
    if not os.path.exists('picocalc.py'):
        return
    pc = [sys.executable, 'picocalc.py', '--wifi', '%s:%d' % (HOST, PORT), '--pin', PIN, '--root', '/docs']
    os.makedirs('tree/sub', exist_ok=True)
    for name, data in (('tree/one.fs', b': ONE 1 ;\n'), ('tree/sub/two.txt', b'two\n')):
        with open(name, 'wb') as f:
            f.write(data)

    def run(*a):
        r = subprocess.run(pc + list(a), capture_output=True, text=True, timeout=120)
        return r.returncode, r.stdout + r.stderr

    rc, out = run('put', 'tree/one.fs', ':/docs/fromtool')
    check(rc == 0 and open(os.path.join(CARD, 'docs/fromtool/one.fs'), 'rb').read() == b': ONE 1 ;\n',
          'picocalc.py put over Wi-Fi: %r' % out)
    rc, out = run('ls', '/docs/fromtool')
    check(rc == 0 and 'one.fs' in out, 'picocalc.py ls: %r' % out)
    rc, out = run('cat', 'fromtool/one.fs')
    check(rc == 0 and out == ': ONE 1 ;\n', 'picocalc.py cat, from --root: %r' % out)
    rc, out = run('push', 'tree', ':/docs/pushed')
    check(rc == 0 and open(os.path.join(CARD, 'docs/pushed/sub/two.txt'), 'rb').read() == b'two\n',
          'picocalc.py push: %r' % out)
    rc, out = run('rm', '/docs/pushed/sub/two.txt')
    check(rc == 0 and not os.path.exists(os.path.join(CARD, 'docs/pushed/sub/two.txt')), 'picocalc.py rm: %r' % out)
    rc, out = run('exec', '1 2 + .')
    check(rc != 0 and 'serial' in out, 'typing Forth needs the serial port: %r' % out[-80:])

    mcp = subprocess.Popen([sys.executable, 'picocalc_mcp.py', '--wifi', '%s:%d' % (HOST, PORT), '--pin', PIN],
                           stdin=subprocess.PIPE, stdout=subprocess.PIPE, text=True)
    msgs = [{'jsonrpc': '2.0', 'id': 1, 'method': 'initialize', 'params': {}},
            {'jsonrpc': '2.0', 'id': 2, 'method': 'tools/call',
             'params': {'name': 'write_file', 'arguments': {'path': '/docs/mcp.txt', 'content': 'from MCP'}}},
            {'jsonrpc': '2.0', 'id': 3, 'method': 'tools/call',
             'params': {'name': 'read_file', 'arguments': {'path': '/docs/mcp.txt'}}},
            {'jsonrpc': '2.0', 'id': 4, 'method': 'tools/call',
             'params': {'name': 'list_files', 'arguments': {'path': '/docs'}}},
            {'jsonrpc': '2.0', 'id': 5, 'method': 'tools/call', 'params': {'name': 'forth', 'arguments': {'code': '1'}}}]
    out, _ = mcp.communicate('\n'.join(json.dumps(m) for m in msgs) + '\n', timeout=120)
    replies = {r['id']: r for r in map(json.loads, out.split('\n')[:-1])}
    text = lambda i: replies.get(i, {}).get('result', {}).get('content', [{}])[0].get('text', '')
    check(open(os.path.join(CARD, 'docs/mcp.txt'), 'rb').read() == b'from MCP', 'MCP write_file over Wi-Fi')
    check(text(3) == 'from MCP' and 'mcp.txt' in text(4), 'MCP read_file and list_files: %r' % replies.get(4))
    check(replies.get(5, {}).get('result', {}).get('isError'), 'MCP forth needs the serial port')


if __name__ == '__main__':
    main()
