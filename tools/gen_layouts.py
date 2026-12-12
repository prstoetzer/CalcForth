# tools/gen_layouts.py -- makes src/core/kbdlayout_tables.h:
#   python3 tools/gen_layouts.py src/core/kbdlayout_tables.h
# Generates src/core/kbdlayout_tables.h: the layouts of Bluetooth (and USB)
# keyboards, by HID usage. Positions 0-52 are usages 0x04-0x38, 53 is 0x64
# (the ISO key beside left Shift). \x01-\x05 are dead keys: grave, acute,
# circumflex, diaeresis, tilde; \x00 is nothing.
import sys
CTRL = "\r\x1b\b\t "
L = {}
def lay(name, title, normal, shift, altgr=None):
    assert len(normal) == 54, (name, 'normal', len(normal))
    assert len(shift) == 54, (name, 'shift', len(shift))
    if altgr is None: altgr = "\x00" * 54
    assert len(altgr) == 54, (name, 'altgr', len(altgr))
    L[name] = (title, normal, shift, altgr)
def ag(pairs):   # altgr from {position: char}
    a = ["\x00"] * 54
    for k, v in pairs.items(): a[k] = v
    return "".join(a)
LET = "abcdefghijklmnopqrstuvwxyz"
D = lambda c: {'`': '\x01', '´': '\x02', '^': '\x03', '¨': '\x04', '~': '\x05'}[c]
# positions: 0-25 letters (US places), 26-35 digits 1-0, 36-40 Enter Esc BS Tab Space,
# 41 -, 42 =, 43 [, 44 ], 45 \, 46 non-US #, 47 ;, 48 ', 49 `, 50 ,, 51 ., 52 /, 53 ISO key
lay("us", "US", LET + "1234567890" + CTRL + "-=[]\\#;'`,./" + "\\",
    LET.upper() + "!@#$%^&*()" + CTRL + "_+{}|~:\"~<>?" + "|")
lay("uk", "UK", LET + "1234567890" + CTRL + "-=[]##;'`,./" + "\\",
    LET.upper() + "!\"£$%^&*()" + CTRL + "_+{}~~:@¬<>?" + "|",
    ag({49: '¦'}))
lay("de", "German", "abcdefghijklmnopqrstuvwxzy" + "1234567890" + CTRL + "ß" + D('´') + "ü+##öä" + D('^') + ",.-" + "<",
    "ABCDEFGHIJKLMNOPQRSTUVWXZY" + "!\"§$%&/()=" + CTRL + "?" + D('`') + "Ü*''ÖÄ°;:_" + ">",
    ag({16: '@', 27: '²', 28: '³', 32: '{', 33: '[', 34: ']', 35: '}', 41: '\\', 44: '~', 53: '|'}))
lay("fr", "French", "qbcdefghijkl,noparstuvzxyw" + "&é\"'(-è_çà" + CTRL + ")=" + D('^') + "$**mù²;:!" + "<",
    "QBCDEFGHIJKL?NOPARSTUVZXYW" + "1234567890" + CTRL + "°+" + D('¨') + "£\x00\x00M%\x00./§" + ">",
    ag({27: '~', 28: '#', 29: '{', 30: '[', 31: '|', 32: '`', 33: '\\', 34: '^', 35: '@', 41: ']', 42: '}', 44: '¤'}))
lay("es", "Spanish", LET + "1234567890" + CTRL + "'¡" + D('`') + "+ççñ" + D('´') + "º,.-" + "<",
    LET.upper() + "!\"\x00$%&/()=" + CTRL + "?¿" + D('^') + "*ÇÇ\x00" + D('¨') + "ª;:_" + ">",
    ag({26: '|', 27: '@', 28: '#', 29: '~', 31: '¬', 43: '[', 44: ']', 45: '}', 46: '}', 48: '{', 49: '\\'}))
lay("it", "Italian", LET + "1234567890" + CTRL + "'ìè+ùùòà\\,.-" + "<",
    LET.upper() + "!\"£$%&/()=" + CTRL + "?^é*§§ç°|;:_" + ">",
    ag({43: '[', 44: ']', 47: '@', 48: '#'}))
NORD_SHIFT_DIGITS = "!\"#¤%&/()="
NORD_AG = {27: '@', 28: '£', 29: '$', 32: '{', 33: '[', 34: ']', 35: '}'}
lay("se", "Swedish and Finnish", LET + "1234567890" + CTRL + "+" + D('´') + "å" + D('¨') + "''öä§,.-" + "<",
    LET.upper() + NORD_SHIFT_DIGITS + CTRL + "?" + D('`') + "Å" + D('^') + "**\x00Ä½;:_" + ">",
    ag({**NORD_AG, 41: '\\', 44: D('~'), 53: '|'}))
lay("no", "Norwegian", LET + "1234567890" + CTRL + "+\\å" + D('¨') + "''øæ|,.-" + "<",
    LET.upper() + NORD_SHIFT_DIGITS + CTRL + "?" + D('`') + "Å" + D('^') + "**ØÆ§;:_" + ">",
    ag({**NORD_AG, 42: D('´'), 44: D('~')}))
lay("dk", "Danish", LET + "1234567890" + CTRL + "+" + D('´') + "å" + D('¨') + "''æø½,.-" + "<",
    LET.upper() + NORD_SHIFT_DIGITS + CTRL + "?" + D('`') + "Å" + D('^') + "**ÆØ§;:_" + ">",
    ag({**NORD_AG, 42: '|', 44: D('~'), 53: '\\'}))
lay("dvorak", "US Dvorak", "axje.uidchtnmbrl'poygk,qf;" + "1234567890" + CTRL + "[]/=\\\\s-`wvz" + "\\",
    "AXJE>UIDCHTNMBRL\"POYGK<QF:" + "!@#$%^&*()" + CTRL + "{}?+||S_~WVZ" + "|")

def esc(s):
    out = ""
    for ch in s:
        b = ord(ch)
        assert b < 256, (ch, s)
        out += "\\x%02x" % b
    return out
with open(sys.argv[1], "w") as f:
    f.write("/* Made by tools/gen_layouts.py: the keyboard layouts, by HID usage (see kbdlayout.c). */\n")
    f.write("static const kbd_layout_t layouts[] = {\n")
    for name, (title, n, s, a) in L.items():
        f.write('    {"%s", "%s",\n     "%s",\n     "%s",\n     "%s"},\n' % (name, title, esc(n), esc(s), esc(a)))
    f.write("};\n")
print(len(L), "layouts")
