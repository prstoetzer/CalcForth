#!/usr/bin/env python3
"""Check tools/picocalc.py and tools/picocalc_mcp.py against a host build,
which they run on a pty in place of a PicoCalc (--spawn).

    python3 tests/apps/host_tool.py build/host/calcforth
"""
import base64
import json
import os
import shutil
import subprocess
import sys
import tempfile

BIN = os.path.realpath(sys.argv[1])
ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
TOOL = os.path.join(ROOT, 'tools', 'picocalc.py')
MCP = os.path.join(ROOT, 'tools', 'picocalc_mcp.py')
work = tempfile.mkdtemp(prefix='cf-tool-')
env = dict(os.environ, CALCFORTH_OPTIONS=os.path.join(work, 'options'))
SPAWN = ['--spawn', BIN + ' -q', '--cwd', ROOT, '--root', ROOT]
results = []


def check(ok, what):
    results.append(bool(ok))
    print(('ok    ' if ok else 'FAIL  ') + what, flush=True)


def tool(*args, timeout=180):
    p = subprocess.run([sys.executable, TOOL] + SPAWN + list(args), capture_output=True, env=env, timeout=timeout)
    return p.stdout.decode('latin-1'), p.returncode


remote = os.path.join(work, 'card')
os.makedirs(remote)
local = os.path.join(work, 'local')
os.makedirs(os.path.join(local, 'sub'))
blob = bytes(range(256)) * 30
with open(os.path.join(local, 'blob.bin'), 'wb') as f:
    f.write(blob)
with open(os.path.join(local, 'sub', 'note.txt'), 'w') as f:
    f.write('a note in a folder\n')
with open(os.path.join(local, 'prog.fs'), 'w') as f:
    f.write(': SQUARE ( n -- n2 ) DUP * ;\n7 SQUARE .\n')

out, rc = tool('exec', '1 2 + .  6 7 * .')
check(out.strip() == '3 42', 'exec: what the Forth printed (%r)' % out.strip())
out, rc = tool('exec', 'NO-SUCH-WORD')
check('undefined word' in out, 'exec: an error as CalcForth gives it')
out, rc = tool('put', os.path.join(local, 'blob.bin'), ':' + remote)
check(open(os.path.join(remote, 'blob.bin'), 'rb').read() == blob, 'put: a binary file into a folder')
dest = os.path.join(work, 'back.bin')
out, rc = tool('get', os.path.join(remote, 'blob.bin'), dest)
check(os.path.exists(dest) and open(dest, 'rb').read() == blob, 'get: the same file back')
out, rc = tool('ls', remote)
check('blob.bin' in out, 'ls: the folder lists it')
out, rc = tool('push', local, ':' + os.path.join(remote, 'pushed'))
check(open(os.path.join(remote, 'pushed', 'sub', 'note.txt')).read() == 'a note in a folder\n',
      'push: a folder and the folder in it')
out, rc = tool('rm', os.path.join(remote, 'blob.bin'))
check(not os.path.exists(os.path.join(remote, 'blob.bin')), 'rm: the file has gone')
shot = os.path.join(work, 'shot.png')
out, rc = tool('screenshot', shot)
check(os.path.exists(shot) and open(shot, 'rb').read(8) == b'\x89PNG\r\n\x1a\n', 'screenshot: a PNG')
out, rc = tool('put', os.path.join(local, 'blob.bin'), ':' + os.path.join(work, 'no-such-folder'))
check(rc != 0 and not os.path.exists(os.path.join(ROOT, 'blob.bin')), 'put to a folder that is not there: refused')

# the MCP server: a few requests, a line of JSON each
reqs = [
    {'jsonrpc': '2.0', 'id': 1, 'method': 'initialize', 'params': {'protocolVersion': '2025-06-18'}},
    {'jsonrpc': '2.0', 'method': 'notifications/initialized'},
    {'jsonrpc': '2.0', 'id': 2, 'method': 'tools/list'},
    {'jsonrpc': '2.0', 'id': 3, 'method': 'tools/call', 'params': {'name': 'forth', 'arguments': {'code': ': CUBE DUP DUP * * ;\n4 CUBE .'}}},
    {'jsonrpc': '2.0', 'id': 4, 'method': 'tools/call', 'params': {'name': 'write_file', 'arguments': {
        'path': os.path.join(remote, 'mcp.txt'), 'content': 'written by an assistant\n'}}},
    {'jsonrpc': '2.0', 'id': 5, 'method': 'tools/call', 'params': {'name': 'read_file', 'arguments': {'path': os.path.join(remote, 'mcp.txt')}}},
    {'jsonrpc': '2.0', 'id': 6, 'method': 'tools/call', 'params': {'name': 'write_file', 'arguments': {
        'path': os.path.join(remote, 'mcp.bin'), 'content': base64.b64encode(blob).decode(), 'base64': True}}},
    {'jsonrpc': '2.0', 'id': 7, 'method': 'tools/call', 'params': {'name': 'list_files', 'arguments': {'path': remote}}},
    {'jsonrpc': '2.0', 'id': 8, 'method': 'tools/call', 'params': {'name': 'screenshot', 'arguments': {}}},
    {'jsonrpc': '2.0', 'id': 9, 'method': 'tools/call', 'params': {'name': 'delete_file', 'arguments': {'path': os.path.join(remote, 'mcp.txt')}}},
    {'jsonrpc': '2.0', 'id': 10, 'method': 'tools/call', 'params': {'name': 'no_such_tool', 'arguments': {}}},
]
p = subprocess.run([sys.executable, MCP] + SPAWN, input=''.join(json.dumps(r) + '\n' for r in reqs).encode(),
                   capture_output=True, env=env, timeout=600)
replies = {}
for line in p.stdout.decode().splitlines():
    msg = json.loads(line)
    replies[msg.get('id')] = msg
check(replies.get(1, {}).get('result', {}).get('serverInfo', {}).get('name') == 'picocalc', 'MCP: initialize')
names = [t['name'] for t in replies.get(2, {}).get('result', {}).get('tools', [])]
check({'forth', 'read_file', 'write_file', 'list_files', 'delete_file', 'screenshot'} <= set(names), 'MCP: the tools listed')
text = lambda i: replies.get(i, {}).get('result', {}).get('content', [{}])[0].get('text', '')
check(text(3).strip() == '64', 'MCP: forth runs code (%r)' % text(3))
check(text(5) == 'written by an assistant\n', 'MCP: write_file and read_file')
check(open(os.path.join(remote, 'mcp.bin'), 'rb').read() == blob, 'MCP: write_file, binary')
check('mcp.bin' in text(7), 'MCP: list_files')
img = replies.get(8, {}).get('result', {}).get('content', [{}])[0]
check(img.get('type') == 'image' and base64.b64decode(img.get('data', ''))[:4] == b'\x89PNG', 'MCP: screenshot')
check(not os.path.exists(os.path.join(remote, 'mcp.txt')), 'MCP: delete_file')
check('error' in replies.get(10, {}), 'MCP: an unknown tool is an error')

shutil.rmtree(work, ignore_errors=True)
print('host tool checks: %d passed, %d failed' % (results.count(True), results.count(False)))
sys.exit(0 if all(results) else 1)
