#!/usr/bin/env python3
"""zasm.py -- a small Z-machine assembler, to make story files that test
apps/games/zmachine.fs. It writes version 3 and version 5 stories:

    python3 tests/apps/zasm.py DIR        # DIR/ztest.z3 and DIR/ztest.z5

The stories run checks of arithmetic, branches, calls, objects,
properties, tables and text, print what they find, and then read
commands: 'look', 'take box', 'inventory', 'save', 'restore', 'quit'.
"""
import sys, os

A0 = "abcdefghijklmnopqrstuvwxyz"
A1 = "ABCDEFGHIJKLMNOPQRSTUVWXYZ"
A2 = " \n0123456789.,!?_#'\"/\\-:()"   # positions 0 (escape) and 1 (newline) are special


def zchars(text):
    out = []
    for ch in text:
        if ch == ' ':
            out.append(0)
        elif ch in A0:
            out.append(A0.index(ch) + 6)
        elif ch in A1:
            out += [4, A1.index(ch) + 6]
        elif ch == '\n':
            out += [5, 7]
        elif ch in A2[2:]:
            out += [5, A2.index(ch) + 6]
        else:
            c = ord(ch)
            out += [5, 6, c >> 5, c & 31]
    return out


def zstring(text, pad_to=None):
    zc = zchars(text)
    if pad_to is not None:
        zc = (zc + [5] * pad_to)[:pad_to]
    while len(zc) % 3:
        zc.append(5)
    if not zc:
        zc = [5, 5, 5]
    words = []
    for i in range(0, len(zc), 3):
        words.append((zc[i] << 10) | (zc[i + 1] << 5) | zc[i + 2])
    words[-1] |= 0x8000
    b = bytearray()
    for w in words:
        b += bytes([w >> 8, w & 255])
    return bytes(b)


class Var:
    def __init__(self, n):
        self.n = n


SP = Var(0)


def L(n):     # a local
    return Var(n)


def G(n):     # a global, 0-239
    return Var(16 + n)


class Ref:
    """an address worked out later: a label, a routine or a string"""
    def __init__(self, name, kind):
        self.name, self.kind = name, kind


def R(name):
    return Ref(name, 'routine')


def S(name):
    return Ref(name, 'string')


def D(name):
    return Ref(name, 'data')


TWO = dict(je=1, jl=2, jg=3, dec_chk=4, inc_chk=5, jin=6, test=7, or_=8, and_=9, test_attr=10,
           set_attr=11, clear_attr=12, store=13, insert_obj=14, loadw=15, loadb=16, get_prop=17,
           get_prop_addr=18, get_next_prop=19, add=20, sub=21, mul=22, div=23, mod=24, call_2s=25,
           call_2n=26, throw=28)
ONE = dict(jz=0, get_sibling=1, get_child=2, get_parent=3, get_prop_len=4, inc=5, dec=6,
           print_addr=7, call_1s=8, remove_obj=9, print_obj=10, ret=11, jump=12, print_paddr=13,
           load=14, not_=15, call_1n=15)
ZERO = dict(rtrue=0, rfalse=1, print_=2, print_ret=3, nop=4, save=5, restore=6, restart=7,
            ret_popped=8, pop=9, catch=9, quit=10, new_line=11, show_status=12, verify=13, piracy=15)
VAR = dict(call_vs=0, storew=1, storeb=2, put_prop=3, sread=4, aread=4, print_char=5, print_num=6,
           random=7, push=8, pull=9, split_window=10, set_window=11, call_vs2=12, erase_window=13,
           erase_line=14, set_cursor=15, get_cursor=16, set_text_style=17, buffer_mode=18,
           output_stream=19, input_stream=20, sound_effect=21, read_char=22, scan_table=23,
           not5=24, call_vn=25, call_vn2=26, tokenise=27, encode_text=28, copy_table=29,
           print_table=30, check_arg_count=31)
EXT = dict(save5=0, restore5=1, log_shift=2, art_shift=3, set_font=4, save_undo=9, restore_undo=10,
           print_unicode=11, check_unicode=12)
STORES = {'or_', 'and_', 'loadw', 'loadb', 'get_prop', 'get_prop_addr', 'get_next_prop', 'add',
          'sub', 'mul', 'div', 'mod', 'call_2s', 'get_sibling', 'get_child', 'get_parent',
          'get_prop_len', 'call_1s', 'load', 'not_', 'catch', 'call_vs', 'random', 'call_vs2',
          'read_char', 'scan_table', 'not5', 'save5', 'restore5', 'log_shift', 'art_shift',
          'set_font', 'save_undo', 'restore_undo', 'check_unicode', 'aread'}
BRANCHES = {'je', 'jl', 'jg', 'dec_chk', 'inc_chk', 'jin', 'test', 'test_attr', 'jz', 'get_sibling',
            'get_child', 'verify', 'piracy', 'scan_table', 'check_arg_count',
            'save', 'restore'}             # (version 3: they branch)


class Story:
    def __init__(self, version):
        self.v = version
        self.routines = []        # (name, nlocals, [instructions])
        self.strings = {}         # name -> text
        self.labels = {}
        self.local_init = {}      # name -> starting values of locals (versions 1-4)

    def routine(self, name, nlocals, *code):
        self.routines.append((name, nlocals, list(code)))

    # ---------------------------------------------------------------- assembling

    def operand_bytes(self, op, addr):
        """(type, bytes) of an operand"""
        if isinstance(op, Var):
            return 2, bytes([op.n])
        if isinstance(op, Ref):
            val = self.resolve(op)
            return 0, bytes([(val >> 8) & 255, val & 255])
        if isinstance(op, tuple) and op[0] == 'big':
            val = op[1] & 0xFFFF
            return 0, bytes([val >> 8, val & 255])
        if 0 <= op <= 255:
            return 1, bytes([op])
        val = op & 0xFFFF
        return 0, bytes([val >> 8, val & 255])

    def resolve(self, ref):
        if self.pass_no == 1:
            return 0
        a = self.addr[ref.name]
        if ref.kind in ('routine', 'string'):
            return a // (2 if self.v == 3 else 4)
        return a

    def encode(self, ins, here):
        """the bytes of one instruction at address here"""
        name = ins[0]
        args = list(ins[1:])
        store = branch = text = None
        if name in ('print_', 'print_ret'):
            text = args.pop()
        if name in BRANCHES:
            branch = args.pop()
        if name in STORES:
            store = args.pop()
        if self.v >= 5 and name == 'catch':
            pass
        out = bytearray()
        if name in TWO:
            opc = TWO[name]
            ts = [self.operand_bytes(a, here) for a in args]
            if len(args) == 2 and all(t != 0 for t, _ in ts):
                out.append(opc | (0x40 if ts[0][0] == 2 else 0) | (0x20 if ts[1][0] == 2 else 0))
                for _, b in ts:
                    out += b
            else:
                out.append(0xC0 | opc)
                tb = 0
                for i in range(4):
                    tb |= (ts[i][0] if i < len(ts) else 3) << (6 - 2 * i)
                out.append(tb)
                for _, b in ts:
                    out += b
        elif name in ONE:
            opc = ONE[name]
            if name == 'jump':
                # the offset: worked out from where the instruction ends
                target = self.label_addr(args[0])
                off = target - (here + 3) + 2
                out += bytes([0x80 | opc, (off >> 8) & 255, off & 255])
                return bytes(out)
            t, b = self.operand_bytes(args[0], here)
            out.append(0x80 | (t << 4) | opc)
            out += b
        elif name in ZERO:
            out.append(0xB0 | ZERO[name])
        elif name in VAR:
            opc = VAR[name]
            ts = [self.operand_bytes(a, here) for a in args]
            out.append(0xE0 | opc)
            n = 8 if name in ('call_vs2', 'call_vn2') else 4
            tbs = []
            for k in range(n // 4):
                tb = 0
                for i in range(4):
                    j = k * 4 + i
                    tb |= (ts[j][0] if j < len(ts) else 3) << (6 - 2 * i)
                tbs.append(tb)
            out += bytes(tbs)
            for _, b in ts:
                out += b
        elif name in EXT:
            ts = [self.operand_bytes(a, here) for a in args]
            out += bytes([0xBE, EXT[name]])
            tb = 0
            for i in range(4):
                tb |= (ts[i][0] if i < len(ts) else 3) << (6 - 2 * i)
            out.append(tb)
            for _, b in ts:
                out += b
        else:
            raise ValueError(name)
        if store is not None:
            out.append(store.n)
        if branch is not None:
            target, on = branch
            if target in ('rtrue', 'rfalse'):
                out.append((0x80 if on else 0) | 0x40 | (1 if target == 'rtrue' else 0))
            else:
                end = here + len(out) + 2
                off = self.label_addr(target) - end + 2
                out += bytes([(0x80 if on else 0) | ((off >> 8) & 0x3F), off & 255])
        if text is not None:
            out += zstring(text)
        return bytes(out)

    def label_addr(self, name):
        if self.pass_no == 1:
            return 0
        return self.labels[name]

    def build(self, objects, dictionary, globals_init):
        v = self.v
        for self.pass_no in (1, 2):
            mem = bytearray(64)
            # abbreviations: none used, but the table must exist
            abbr = len(mem)
            mem += bytes(96 * 2)
            # objects
            objtab = len(mem)
            ndef = 31 if v == 3 else 63
            mem += bytes(ndef * 2)
            esize = 9 if v == 3 else 14
            entries = len(mem)
            mem += bytes(esize * len(objects))
            for i, ob in enumerate(objects):
                e = entries + i * esize
                attrs = 0
                for a in ob['attrs']:
                    attrs |= 1 << (31 - a if v == 3 else 47 - a)
                nb = 4 if v == 3 else 6
                mem[e:e + nb] = attrs.to_bytes(nb, 'big')
                links = [ob.get('parent', 0), ob.get('sibling', 0), ob.get('child', 0)]
                if v == 3:
                    mem[e + 4:e + 7] = bytes(links)
                else:
                    for k, x in enumerate(links):
                        mem[e + 6 + 2 * k:e + 8 + 2 * k] = x.to_bytes(2, 'big')
                ptab = len(mem)
                pa = e + (7 if v == 3 else 12)
                mem[pa:pa + 2] = ptab.to_bytes(2, 'big')
                name = zstring(ob['name'])
                mem.append(len(name) // 2)
                mem += name
                for num, data in sorted(ob['props'].items(), reverse=True):
                    if v == 3:
                        mem.append(32 * (len(data) - 1) + num)
                    elif len(data) <= 2:
                        mem.append(num | (0x40 if len(data) == 2 else 0))
                    else:
                        mem += bytes([0x80 | num, 0x80 | len(data)])
                    mem += data
                mem.append(0)
            # globals
            if len(mem) % 2:
                mem.append(0)
            glob = len(mem)
            g = bytearray(480)
            for k, val in globals_init.items():
                g[2 * k:2 * k + 2] = (val & 0xFFFF).to_bytes(2, 'big')
            mem += g
            # tables the program writes to
            self.addr = getattr(self, 'addr', {})
            for name, size in (('text', 80), ('parse', 40), ('table', 64), ('buf', 64)):
                self.addr[name] = len(mem)
                mem += bytes(size)
            mem[self.addr['text']] = 78         # the longest line to type
            mem[self.addr['parse']] = 10        # the most words to split it into
            static = len(mem)
            # dictionary (static memory)
            dic = len(mem)
            seps = b'.,'
            mem.append(len(seps))
            mem += seps
            elen = 4 if v == 3 else 6
            entry = elen + 3
            mem.append(entry)
            words = sorted(dictionary)
            encoded = sorted((zstring(w, 6 if v == 3 else 9), w) for w in words)
            mem += len(encoded).to_bytes(2, 'big')
            for enc, w in encoded:
                self.addr['w_' + w] = len(mem)
                mem += enc + bytes(3)
            # high memory: routines, then strings
            high = len(mem)
            align = 2 if v == 3 else 4
            for name, nlocals, code in self.routines:
                while len(mem) % align:
                    mem.append(0)
                self.addr[name] = len(mem)
                mem.append(nlocals)
                if v < 5:
                    init = self.local_init.get(name, [])
                    for k in range(nlocals):
                        mem += ((init[k] if k < len(init) else 0) & 0xFFFF).to_bytes(2, 'big')
                for ins in code:
                    if isinstance(ins, str):          # a label
                        self.labels[ins] = len(mem)
                        continue
                    mem += self.encode(ins, len(mem))
            for name, text in self.strings.items():
                while len(mem) % align:
                    mem.append(0)
                self.addr[name] = len(mem)
                mem += zstring(text)
            while len(mem) % 8:
                mem.append(0)
        # the header
        mem[0] = v
        mem[4:6] = high.to_bytes(2, 'big')
        start = self.addr['main'] + 1                  # the first instruction, after the locals count
        mem[6:8] = start.to_bytes(2, 'big')     # versions 1-5: the first instruction itself
        mem[8:10] = dic.to_bytes(2, 'big')
        mem[10:12] = objtab.to_bytes(2, 'big')
        mem[12:14] = glob.to_bytes(2, 'big')
        mem[14:16] = static.to_bytes(2, 'big')
        mem[18:24] = b'261210'
        mem[24:26] = abbr.to_bytes(2, 'big')
        mem[26:28] = (len(mem) // (2 if v == 3 else 4)).to_bytes(2, 'big')
        return bytes(mem)


def program(v):
    s = Story(v)
    s.strings['s_hello'] = "a packed string"
    # main: the checks, then the command loop
    loop = [
        ('call_vs', R('checks'), G(9)),
        'loop',
        ('print_', "> "),
    ]
    if v == 3:
        loop.append(('sread', D('text'), D('parse')))
    else:
        loop.append(('aread', D('text'), D('parse'), SP))
        loop.append(('pull', 16 + 5))          # pull names its variable by number
    loop += [
        ('loadw', D('parse'), 1, G(1)),                 # the first word's dictionary address
        ('je', G(1), D('w_look'), ('do_look', True)),
        ('je', G(1), D('w_take'), ('do_take', True)),
        ('je', G(1), D('w_inventory'), D('w_i'), ('do_inv', True)),
        ('je', G(1), D('w_quit'), ('do_quit', True)),
        ('je', G(1), D('w_save'), ('do_save', True)),
        ('je', G(1), D('w_restore'), ('do_restore', True)),
        ('jz', G(1), ('unknown', True)),
        ('print_', "That is a word I know, but not a command.\n"),
        ('jump', 'loop'),
        'unknown',
        ('print_', "I don't know that word.\n"),
        ('jump', 'loop'),
        'do_look',
        ('print_', "Test room. You can see: "),
        ('get_child', 1, G(2), ('look_none', False)),
        'look_next',
        ('print_obj', G(2)),
        ('print_', " "),
        ('get_sibling', G(2), G(2), ('look_next', True)),
        'look_none',
        ('new_line',),
        ('jump', 'loop'),
        'do_take',
        ('jin', 3, 1, ('take_ok', True)),
        ('print_', "You have it already.\n"),
        ('jump', 'loop'),
        'take_ok',
        ('insert_obj', 3, 4),
        ('print_', "Taken.\n"),
        ('add', G(3), 5, G(3)),
        ('jump', 'loop'),
        'do_inv',
        ('print_', "You carry: "),
        ('get_child', 4, G(2), ('inv_none', False)),
        'inv_next',
        ('print_obj', G(2)),
        ('print_', " "),
        ('get_sibling', G(2), G(2), ('inv_next', True)),
        'inv_none',
        ('new_line',),
        ('jump', 'loop'),
        'do_save',
    ]
    if v == 3:
        loop += [('save', ('saved', True)), ('print_', "Save failed.\n"), ('jump', 'loop'),
                 'saved', ('print_', "Saved.\n"), ('jump', 'loop')]
    else:
        loop += [('save5', G(6)), ('print_', "Save gave "), ('print_num', G(6)), ('new_line',), ('jump', 'loop')]
    loop.append('do_restore')
    if v == 3:
        loop += [('restore', ('restored', True)), ('print_', "Restore failed.\n"), ('jump', 'loop'),
                 'restored', ('print_', "Restored.\n"), ('jump', 'loop')]
    else:
        loop += [('restore5', G(6)), ('print_', "Restore gave "), ('print_num', G(6)), ('new_line',),
                 ('jump', 'loop')]
    loop += ['do_quit', ('print_', "Goodbye.\n"), ('quit',)]
    s.routine('main', 0, ('print_', "Z-machine test, version %d\n" % v), *loop)

    def check(name, ins_before, var, expect):
        """after ins_before, var should hold expect: print ok or the value"""
        return ins_before + [
            ('je', var, ('big', expect), (name + '_ok', True)),
            ('print_', "FAIL " + name + ": "), ('print_num', var), ('new_line',),
            ('jump', name + '_end'),
            name + '_ok', ('print_', name + " ok "),
            name + '_end',
        ]
    c = []
    c += check('add', [('add', 1000, ('big', -3000), L(1))], L(1), -2000)
    c += check('mul', [('mul', ('big', -7), 6, L(1))], L(1), -42)
    c += check('div', [('div', ('big', -7), 2, L(1))], L(1), -3)
    c += check('mod', [('mod', ('big', -7), 2, L(1))], L(1), -1)
    c += check('call', [('call_vs', R('sum3'), 1, 2, 3, L(1))], L(1), 6)
    c += check('locals', [('call_vs', R('sum3'), 10, L(1))], L(1), 22 if v < 5 else 10)
    c += check('stack', [('push', 11), ('push', 22), ('add', SP, SP, L(1))], L(1), 33)
    c += check('incchk', [('store', 2, 3), 'ic_loop', ('inc_chk', 2, 7, ('ic_done', True)),
                          ('jump', 'ic_loop'), 'ic_done', ('load', 2, L(1))], L(1), 8)
    c += check('table', [('storew', D('table'), 3, ('big', 0x1234)), ('loadb', D('table'), 7, L(1))], L(1), 0x34)
    c += check('prop', [('get_prop', 2, 5, L(1))], L(1), 0x0102)
    c += check('propdef', [('get_prop', 2, 3, L(1))], L(1), 0)
    c += check('putprop', [('put_prop', 2, 5, 77), ('get_prop', 2, 5, L(1))], L(1), 77)
    c += check('proplen', [('get_prop_addr', 2, 6, L(2)), ('get_prop_len', L(2), L(1))], L(1), 3)
    c += check('nextprop', [('get_next_prop', 2, 0, L(1))], L(1), 6)
    c += check('attr', [('set_attr', 3, 7), ('test_attr', 3, 7, ('at_y', True)), ('store', 1, 0),
                        ('jump', 'at_e'), 'at_y', ('store', 1, 1), 'at_e'], L(1), 1)
    c += check('tree', [('get_parent', 3, L(1))], L(1), 1)
    c += [('print_', "\n"), ('print_paddr', S('s_hello')), ('print_', ", "), ('print_num', ('big', -12345)),
          ('print_', ", an object: "), ('print_obj', 2), ('new_line',)]
    if v >= 5:
        c += check('scan', [('storew', D('buf'), 2, 99), ('scan_table', 99, D('buf'), 8, L(2), ('sc_y', True)),
                            ('store', L(1), 0), ('jump', 'sc_e'), 'sc_y', ('sub', L(2), D('buf'), L(1)), 'sc_e'],
                   L(1), 4)
        c += check('shift', [('log_shift', ('big', 0x8000), ('big', -15), L(1))], L(1), 1)
        c += check('ashift', [('art_shift', ('big', -16), ('big', -2), L(1))], L(1), -4)
        c += check('stream3', [('output_stream', 3, D('buf')), ('print_', "abc"), ('output_stream', ('big', -3)),
                               ('loadw', D('buf'), 0, L(1))], L(1), 3)
        c += check('catch', [('call_vs', R('thrower'), L(1))], L(1), 42)
        c += check('argc', [('call_vs', R('argc'), 1, 2, L(1))], L(1), 2)
        c += [('new_line',)]
    c += [('rtrue',)]
    s.routine('checks', 2, *c)
    s.routine('sum3', 3, ('add', L(1), L(2), SP), ('add', SP, L(3), SP), ('ret_popped',))
    s.local_init['sum3'] = [0, 5, 7]
    if v >= 5:
        s.routine('thrower', 1, ('catch', L(1)), ('call_vs', R('deep'), L(1), SP), ('ret', 1))
        s.routine('deep', 1, ('throw', 42, L(1)))
        s.routine('argc', 3, ('check_arg_count', 3, ('ac3', True)), ('check_arg_count', 2, ('ac2', True)),
                  ('ret', 0), 'ac3', ('ret', 3), 'ac2', ('ret', 2))
    objects = [
        dict(name="Test room", attrs=[], props={}, child=2),
        dict(name="brass lamp", attrs=[1], props={5: b'\x01\x02', 6: b'abc'}, parent=1, sibling=3),
        dict(name="small box", attrs=[], props={}, parent=1),
        dict(name="you", attrs=[], props={}),
    ]
    data = s.build(objects, ['look', 'take', 'box', 'inventory', 'i', 'quit', 'save', 'restore', 'lamp'],
                   {0: 1, 1: 0, 2: 0})
    return data


if __name__ == '__main__':
    out = sys.argv[1] if len(sys.argv) > 1 else '.'
    os.makedirs(out, exist_ok=True)
    for v in (3, 5):
        with open(os.path.join(out, 'ztest.z%d' % v), 'wb') as f:
            f.write(program(v))
