#!/usr/bin/env python3
"""An MCP server (the Model Context Protocol, over stdio) that lets a coding
assistant work on a PicoCalc running CalcForth, through tools/picocalc.py:
run Forth at its prompt, read, write, list and delete files on its SD card,
and look at its screen.

    python3 tools/picocalc_mcp.py [--port /dev/ttyACM0] [--root /forth]

To add it to Claude Code, for example:

    claude mcp add picocalc -- python3 /path/to/CalcForth/tools/picocalc_mcp.py --port /dev/ttyACM0

The PicoCalc must be at its prompt. Only Python's standard library is
needed on Linux and macOS (pyserial on Windows, as for picocalc.py).
With --wifi ADDRESS --pin PIN the file tools go over Wi-Fi to the
PicoCalc's Share files program instead; the forth and screenshot tools
then need the serial port and say so.
"""
import argparse
import base64
import json
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import picocalc  # noqa: E402

VERSION = '1.3.0'
TOOLS = [
    {'name': 'forth',
     'description': "Run Forth at the PicoCalc's CalcForth prompt and return what it printed. "
                    'Several lines may be given; each is typed in turn. Definitions stay until '
                    'the PicoCalc restarts. Errors come back as CalcForth prints them.',
     'inputSchema': {'type': 'object', 'properties': {
         'code': {'type': 'string', 'description': 'Forth source to type at the prompt'},
         'timeout': {'type': 'number', 'description': 'seconds to wait for each line (default 30)'}},
         'required': ['code']}},
    {'name': 'read_file',
     'description': "Read a file from the PicoCalc's SD card. Text comes back as text; other files as base64.",
     'inputSchema': {'type': 'object', 'properties': {
         'path': {'type': 'string', 'description': 'its path on the card, such as /forth/autoexec.fs'}},
         'required': ['path']}},
    {'name': 'write_file',
     'description': "Write a file to the PicoCalc's SD card (replacing one of that name). The folder must exist.",
     'inputSchema': {'type': 'object', 'properties': {
         'path': {'type': 'string', 'description': 'its path on the card'},
         'content': {'type': 'string', 'description': 'the text, or base64 if base64 is true'},
         'base64': {'type': 'boolean', 'description': 'content is base64 (for a binary file)'}},
         'required': ['path', 'content']}},
    {'name': 'list_files',
     'description': 'List a folder on the SD card, with sizes.',
     'inputSchema': {'type': 'object', 'properties': {
         'path': {'type': 'string', 'description': 'the folder (default: the current one)'}}}},
    {'name': 'delete_file',
     'description': 'Delete a file from the SD card.',
     'inputSchema': {'type': 'object', 'properties': {'path': {'type': 'string'}}, 'required': ['path']}},
    {'name': 'screenshot',
     'description': "The PicoCalc's screen (320 x 320) as a PNG picture.",
     'inputSchema': {'type': 'object', 'properties': {}}},
]


class Server:
    def __init__(self, args):
        self.args = args
        self.pc = None

    def device(self):
        if self.pc is None:
            if self.args.wifi:
                self.pc = picocalc.WifiCard(self.args.wifi, self.args.pin, self.args.root)
            else:
                self.pc = picocalc.PicoCalc(picocalc.open_link(self.args), self.args.root)
                self.pc.drain(0.5, 3.0)
        return self.pc

    def call(self, name, a):
        pc = self.device()
        if name == 'forth':
            return [{'type': 'text', 'text': pc.exec(a['code'], float(a.get('timeout', 30))) or '(nothing printed)'}]
        if name == 'read_file':
            data = pc.get(a['path'])
            try:
                text = data.decode('utf-8')
                if '\0' not in text:
                    return [{'type': 'text', 'text': text}]
            except UnicodeDecodeError:
                pass
            return [{'type': 'text', 'text': 'base64:' + base64.b64encode(data).decode()}]
        if name == 'write_file':
            data = base64.b64decode(a['content']) if a.get('base64') else a['content'].encode('utf-8')
            folder, base = os.path.split(a['path'])
            pc.put([(base, data)], folder or None)
            return [{'type': 'text', 'text': '%s: %d bytes written' % (a['path'], len(data))}]
        if name == 'list_files':
            return [{'type': 'text', 'text': pc.ls(a.get('path', '')) or '(empty)'}]
        if name == 'delete_file':
            ok = pc.rm(a['path'])
            return [{'type': 'text', 'text': ('deleted ' if ok else 'could not delete ') + a['path']}]
        if name == 'screenshot':
            return [{'type': 'image', 'data': base64.b64encode(pc.screenshot()).decode(), 'mimeType': 'image/png'}]
        raise KeyError(name)

    def handle(self, msg):
        method, mid = msg.get('method'), msg.get('id')
        if method == 'initialize':
            result = {'protocolVersion': msg.get('params', {}).get('protocolVersion', '2025-06-18'),
                      'capabilities': {'tools': {}},
                      'serverInfo': {'name': 'picocalc', 'version': VERSION}}
        elif method == 'tools/list':
            result = {'tools': TOOLS}
        elif method == 'tools/call':
            p = msg.get('params', {})
            try:
                result = {'content': self.call(p.get('name'), p.get('arguments') or {}), 'isError': False}
            except KeyError as e:
                return {'jsonrpc': '2.0', 'id': mid, 'error': {'code': -32602, 'message': 'no tool %s' % e}}
            except Exception as e:   # the PicoCalc's or the link's trouble, told to the assistant
                result = {'content': [{'type': 'text', 'text': '%s: %s' % (type(e).__name__, e)}], 'isError': True}
        elif method == 'ping':
            result = {}
        elif mid is None:      # a notification: no answer
            return None
        else:
            return {'jsonrpc': '2.0', 'id': mid, 'error': {'code': -32601, 'message': 'unknown method ' + str(method)}}
        return {'jsonrpc': '2.0', 'id': mid, 'result': result}


def main():
    ap = argparse.ArgumentParser(description='An MCP server for a PicoCalc running CalcForth.')
    ap.add_argument('--port')
    ap.add_argument('--baud', type=int, default=115200)
    ap.add_argument('--root', default='/forth', help='the folder on the card that holds apps/')
    ap.add_argument('--spawn', help='a host build of CalcForth instead (testing)')
    ap.add_argument('--cwd')
    ap.add_argument('--wifi', metavar='ADDRESS', help="files only, over Wi-Fi, through the PicoCalc's Share files")
    ap.add_argument('--pin', default=os.environ.get('PICOCALC_PIN', ''))
    server = Server(ap.parse_args())
    for raw in sys.stdin:
        raw = raw.strip()
        if not raw:
            continue
        try:
            msg = json.loads(raw)
        except json.JSONDecodeError:
            reply = {'jsonrpc': '2.0', 'id': None, 'error': {'code': -32700, 'message': 'not JSON'}}
        else:
            reply = server.handle(msg)
        if reply is not None:
            sys.stdout.write(json.dumps(reply) + '\n')
            sys.stdout.flush()
    if server.pc and getattr(server.pc, 'link', None):
        server.pc.link.close()


if __name__ == '__main__':
    main()
