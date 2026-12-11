#!/usr/bin/env python3
"""Typeset the tutorial book, docs/book/README.md, as a PDF.

    python3 docs/book/pdf/build.py [--fetch-fonts] [-o OUTPUT.pdf] [--html OUTPUT.html]

`make book` runs this with --fetch-fonts and writes
build/book/programming-the-picocalc-in-forth.pdf.

Needs Python 3 with markdown, beautifulsoup4, weasyprint and pypdf, and the
fonts Charis SIL, Fira Sans and JetBrains Mono NL: --fetch-fonts downloads
them into build/book/fonts, or install them where fontconfig finds them.
"""
import argparse
import datetime
import html
import io
import os
import pathlib
import re
import urllib.request
import zipfile

import markdown
from bs4 import BeautifulSoup, NavigableString, Tag

HERE = os.path.dirname(os.path.abspath(__file__))
BOOK_DIR = os.path.dirname(HERE)
ROOT = os.path.dirname(os.path.dirname(BOOK_DIR))
OUT_DIR = os.path.join(ROOT, 'build', 'book')
FONT_DIR = os.path.join(OUT_DIR, 'fonts')
PDF_NAME = 'programming-the-picocalc-in-forth.pdf'
REPO = 'https://github.com/prstoetzer/CalcForth'
CODE_COLS = 78          # code characters per line: 365 pt / (7.8 pt x 0.6)
KEEP_LINES = 16         # code blocks up to this long are never split


# --------------------------------------------------------------------------
# Fonts, all under the SIL Open Font License
# --------------------------------------------------------------------------

GOOGLE_FONTS = 'https://raw.githubusercontent.com/google/fonts/main/ofl/'
JETBRAINS_ZIP = ('https://github.com/JetBrains/JetBrainsMono/releases/download/'
                 'v2.304/JetBrainsMono-2.304.zip')
FONTS = [   # family, weight, style, file
    ('Charis SIL', 400, 'normal', 'CharisSIL-Regular.ttf'),
    ('Charis SIL', 400, 'italic', 'CharisSIL-Italic.ttf'),
    ('Charis SIL', 700, 'normal', 'CharisSIL-Bold.ttf'),
    ('Charis SIL', 700, 'italic', 'CharisSIL-BoldItalic.ttf'),
    ('Fira Sans', 300, 'normal', 'FiraSans-Light.ttf'),
    ('Fira Sans', 400, 'normal', 'FiraSans-Regular.ttf'),
    ('Fira Sans', 400, 'italic', 'FiraSans-Italic.ttf'),
    ('Fira Sans', 600, 'normal', 'FiraSans-SemiBold.ttf'),
    ('Fira Sans', 700, 'normal', 'FiraSans-Bold.ttf'),
    ('JetBrains Mono NL', 400, 'normal', 'JetBrainsMonoNL-Regular.ttf'),
    ('JetBrains Mono NL', 400, 'italic', 'JetBrainsMonoNL-Italic.ttf'),
    ('JetBrains Mono NL', 500, 'normal', 'JetBrainsMonoNL-Medium.ttf'),
    ('JetBrains Mono NL', 600, 'normal', 'JetBrainsMonoNL-SemiBold.ttf'),
    ('JetBrains Mono NL', 700, 'normal', 'JetBrainsMonoNL-Bold.ttf'),
]


def fetch_fonts(font_dir=FONT_DIR):
    """Download any of the fonts that are not in font_dir yet."""
    os.makedirs(font_dir, exist_ok=True)
    jetbrains = None
    for family, _, _, name in FONTS:
        path = os.path.join(font_dir, name)
        if os.path.exists(path):
            continue
        if family.startswith('JetBrains'):
            if jetbrains is None:
                with urllib.request.urlopen(JETBRAINS_ZIP, timeout=120) as r:
                    jetbrains = zipfile.ZipFile(io.BytesIO(r.read()))
            data = jetbrains.read('fonts/ttf/' + name)
        else:
            folder = family.lower().replace(' ', '')
            with urllib.request.urlopen(GOOGLE_FONTS + f'{folder}/{name}', timeout=120) as r:
                data = r.read()
        with open(path + '.part', 'wb') as f:
            f.write(data)
        os.replace(path + '.part', path)
        print('fetched', name)


def font_faces(font_dir=FONT_DIR):
    """@font-face rules for the fonts in font_dir; installed fonts otherwise."""
    rules = []
    for family, weight, style, name in FONTS:
        path = os.path.join(font_dir, name)
        if os.path.exists(path):
            rules.append(f'@font-face {{ font-family: "{family}"; '
                         f'src: url("{pathlib.Path(path).as_uri()}"); '
                         f'font-weight: {weight}; font-style: {style}; }}')
    return '\n'.join(rules)


def build_date():
    """Today, or SOURCE_DATE_EPOCH for a reproducible build."""
    epoch = os.environ.get('SOURCE_DATE_EPOCH')
    if epoch:
        return datetime.datetime.fromtimestamp(int(epoch), datetime.timezone.utc).date()
    return datetime.date.today()


# --------------------------------------------------------------------------
# Forth highlighting
# --------------------------------------------------------------------------

CONTROL = set('''
    : ; :NONAME DOES> IMMEDIATE RECURSE EXIT
    IF ELSE THEN DO ?DO LOOP +LOOP LEAVE UNLOOP
    BEGIN UNTIL WHILE REPEAT AGAIN CASE OF ENDOF ENDCASE
    [IF] [ELSE] [THEN] {: :}
'''.split())

# Defining words, and how many names follow them.
DEFINERS = {
    ':': 1, 'CREATE': 1, 'VARIABLE': 1, '2VARIABLE': 1, 'FVARIABLE': 1,
    'CONSTANT': 1, '2CONSTANT': 1, 'FCONSTANT': 1, 'VALUE': 1, '2VALUE': 1,
    'FVALUE': 1, 'DEFER': 1, 'MARKER': 1, 'BUFFER:': 1, 'FIELD:': 1,
    'CFIELD:': 1, 'FFIELD:': 1, '+FIELD': 1, 'BEGIN-STRUCTURE': 1,
    'SYNONYM': 2,
}

# Words that parse a string, and the character that ends it.
STRING_WORDS = {'."': '"', 'S"': '"', 'C"': '"', 'ABORT"': '"',
                'S\\"': '"', '.(': ')'}

NUMBER = re.compile(r"""^(
      [-+]?\d+\.?                         # single or double integer
    | [$#%&][-+]?[0-9a-fA-F]+             # base prefix
    | '.'                                 # character literal
    | [-+]?\d+(\.\d*)?[eE][-+]?\d*        # floating point
    | [-+]?\.\d+[eE][-+]?\d*
)$""", re.X)
SPACES = re.compile(r'\s+')
WORD = re.compile(r'\S+')


def lex_forth(text):
    """Split Forth source into lines of (class, text) segments."""
    out = []
    in_paren = False
    for line in text.split('\n'):
        segs = []
        pos, n = 0, len(line)
        names = 0           # names still to come after a defining word
        char_next = False   # the next word is a character for CHAR
        if in_paren:
            j = line.find(')')
            if j < 0:
                out.append([('c', line)])
                continue
            segs.append(('c', line[:j + 1]))
            pos, in_paren = j + 1, False
        while pos < n:
            m = SPACES.match(line, pos)
            if m:
                segs.append(('', m.group()))
                pos = m.end()
                continue
            m = WORD.match(line, pos)
            word, end = m.group(), m.end()
            up = word.upper()
            if names:
                segs.append(('d', word))
                names -= 1
            elif char_next:
                segs.append(('n', word))
                char_next = False
            elif up == '\\':
                rest = line[pos:]
                arrow = re.match(r'\\(\s*)(→.*)$', rest)
                if arrow:
                    segs.append(('c', '\\' + arrow.group(1)))
                    segs.append(('o', arrow.group(2)))
                else:
                    segs.append(('c', rest))
                end = n
            elif up == '(':
                j = line.find(')', end)
                if j < 0:
                    segs.append(('c', line[pos:]))
                    in_paren, end = True, n
                else:
                    segs.append(('c', line[pos:j + 1]))
                    end = j + 1
            elif up in STRING_WORDS:
                close = STRING_WORDS[up]
                if up == 'S\\"':
                    k = end + 1
                    while k < n and line[k] != '"':
                        k += 2 if line[k] == '\\' else 1
                    j = min(k, n - 1)
                else:
                    j = line.find(close, end + 1)
                    if j < 0:
                        j = n - 1
                segs.append(('s', word + line[end:j + 1]))
                end = j + 1
            elif up in DEFINERS:
                segs.append(('k', word))
                names = DEFINERS[up]
            elif up in CONTROL:
                segs.append(('k', word))
            elif up in ('CHAR', '[CHAR]'):
                segs.append(('', word))
                char_next = True
            elif NUMBER.match(word):
                segs.append(('n', word))
            else:
                segs.append(('', word))
            pos = end
        out.append(segs)
    return out


def merge(segs):
    """Join neighbouring segments of the same class."""
    out = []
    for cls, text in segs:
        if not text:
            continue
        if out and out[-1][0] == cls:
            out[-1] = (cls, out[-1][1] + text)
        else:
            out.append((cls, text))
    return out


def split_at(segs, pos):
    head, tail, count = [], [], 0
    for cls, text in segs:
        if count + len(text) <= pos:
            head.append((cls, text))
        elif count >= pos:
            tail.append((cls, text))
        else:
            k = pos - count
            head.append((cls, text[:k]))
            tail.append((cls, text[k:]))
        count += len(text)
    return head, tail


def rstrip_segs(segs):
    segs = list(segs)
    while segs and not segs[-1][1].rstrip():
        segs.pop()
    if segs:
        segs[-1] = (segs[-1][0], segs[-1][1].rstrip())
    return segs


def lstrip_segs(segs):
    segs = list(segs)
    while segs and not segs[0][1].lstrip():
        segs.pop(0)
    if segs:
        segs[0] = (segs[0][0], segs[0][1].lstrip())
    return segs


def choose_break(segs, cols, low):
    """Pick where to break a line that is longer than `cols`.

    Prefers, in order: just before a comment, at a phrase gap (two or more
    spaces), late in the line; and avoids leaving a stub such as " ;" for
    the next line or splitting a string literal.
    """
    text = ''.join(t for _, t in segs)
    kinds = ''.join((c or ' ')[0] * len(t) for c, t in segs)
    best, best_score = None, None
    for i in range(max(low, 1), min(cols, len(text) - 1) + 1):
        if text[i] != ' ' or text[i - 1] == ' ':
            continue
        j = i
        while j < len(text) and text[j] == ' ':
            j += 1
        if j >= len(text):
            continue
        tail = len(text) - j
        score = i
        if text[j] == '\\':
            score += 40
        if kinds[i] == 's':
            score -= 60
        elif j - i >= 2:
            score += 28
        if tail < 14:
            score -= 40
        if best_score is None or score > best_score:
            best, best_score = i, score
    return best if best is not None else cols


def wrap_segments(segs, cols):
    """Wrap one line to `cols` characters, breaking at spaces.

    Returns (continued, segments) pairs.  Continuation lines get a hanging
    indent, and the stylesheet marks them in the gutter.
    """
    text = ''.join(t for _, t in segs)
    if len(text) <= cols:
        return [(False, segs)]
    indent = len(text) - len(text.lstrip(' '))
    pad = min(indent + 2, 24)
    out, first = [], True
    while True:
        text = ''.join(t for _, t in segs)
        if len(text) <= cols:
            out.append((not first, segs))
            return out
        low = (indent if first else pad) + 12
        cut = choose_break(segs, cols, low)
        head, tail = split_at(segs, cut)
        out.append((not first, rstrip_segs(head)))
        segs = [('', ' ' * pad)] + lstrip_segs(tail)
        first = False


def render_code(lang, text, stats):
    text = text.expandtabs(8).rstrip('\n')
    if lang == 'forth':
        lines, cls = lex_forth(text), 'code'
    else:
        lines, cls = [[('', l)] for l in text.split('\n')], 'code output'
    rows = []
    for segs in lines:
        parts = wrap_segments(segs, CODE_COLS)
        if len(parts) > 1:
            stats['wrapped'] += 1
        for cont, part in parts:
            inner = ''.join(
                f'<span class="{c}">{html.escape(t, quote=False)}</span>' if c
                else html.escape(t, quote=False)
                for c, t in merge(part))
            rows.append(f'<span class="cont">{inner}</span>' if cont else inner)
    if len(rows) <= KEEP_LINES:
        cls += ' keep'
    return f'<pre class="{cls}">' + '\n'.join(rows) + '</pre>'


# --------------------------------------------------------------------------
# Markdown to structured HTML
# --------------------------------------------------------------------------

def slug(text):
    text = re.sub(r'[^\w\s-]', '', text.lower())
    return re.sub(r'[\s_-]+', '-', text).strip('-')


def inline_md(text):
    """Markdown for one line of inline text, without the <p>."""
    out = markdown.markdown(text, extensions=['smarty'])
    return re.sub(r'^<p>|</p>$', '', out.strip())


def read_book(path):
    src = open(path, encoding='utf-8').read()
    lines = src.split('\n')
    start = lines.index('## Preface')
    head, body = lines[:start], lines[start:]

    title = head[0].lstrip('# ').strip()
    first = next(line for line in head[1:] if line.strip())
    subtitle = re.sub(r'\[([^\]]+)\]\([^)]+\)', r'\1', first).strip()

    # The part structure lives only in the contents list.
    parts = []
    for line in head:
        m = re.match(r'^- (Part ([IVX]+))\. (.+)$', line)
        if m:
            parts.append({'label': m.group(1), 'title': m.group(3),
                          'anchors': []})
            continue
        if line.strip() == '- Appendices':
            parts.append({'label': '', 'title': 'Appendices', 'anchors': []})
            continue
        m = re.match(r'^\s+- \[(.+?)\]\(#(.+?)\)$', line)
        if m and parts:
            parts[-1]['anchors'].append(m.group(1))

    # Pull out the code blocks so Markdown leaves them alone.
    blocks, out, k = [], [], 0
    while k < len(body):
        m = re.match(r'^```(\w*)\s*$', body[k])
        if m:
            j = k + 1
            while body[j].strip() != '```':
                j += 1
            blocks.append((m.group(1), '\n'.join(body[k + 1:j])))
            out += ['', f'CFCODEBLOCK{len(blocks) - 1}X', '']
            k = j + 1
            continue
        out.append(body[k])
        k += 1
    return title, subtitle, parts, blocks, '\n'.join(out)


XREF = re.compile(
    r'\b(?:(Chapter) (\d{1,2})'
    r'|(Chapters) (\d{1,2}(?:(?:, | to | and | or )\d{1,2})+)'
    r'|(Appendix) ([ABC])'
    r'|(Part) (III|II|I))\b')


def link_xrefs(soup, root, chapter_ids):
    """Turn "Chapter 5", "Appendix B" and "Part II" into links."""
    skip = {'a', 'code', 'pre', 'h1', 'h2', 'h3', 'h4', 'figcaption'}
    count = 0
    for node in list(root.find_all(string=XREF)):
        if any(p.name in skip for p in node.parents):
            continue
        text, pos, pieces = str(node), 0, []

        def link(label, target):
            if target not in chapter_ids:
                return NavigableString(label)
            a = soup.new_tag('a', href='#' + target, attrs={'class': 'xref'})
            a.string = label
            return a

        for m in XREF.finditer(text):
            pieces.append(NavigableString(text[pos:m.start()]))
            if m.group(1):
                pieces.append(link(m.group(0), f'ch-{m.group(2)}'))
            elif m.group(3):
                pieces.append(NavigableString('Chapters '))
                for bit in re.split(r'(\d+)', m.group(4)):
                    if bit.isdigit():
                        pieces.append(link(bit, f'ch-{bit}'))
                    elif bit:
                        pieces.append(NavigableString(bit))
            elif m.group(5):
                pieces.append(link(m.group(0), f'app-{m.group(6).lower()}'))
            else:
                num = {'I': 1, 'II': 2, 'III': 3}[m.group(8)]
                pieces.append(link(m.group(0), f'part-{num}'))
            pos = m.end()
            count += 1
        pieces.append(NavigableString(text[pos:]))
        for piece in pieces:
            node.insert_before(piece)
        node.extract()
    return count


def build_chapters(md_text, blocks, stats):
    md = markdown.Markdown(extensions=['tables', 'sane_lists', 'smarty'],
                           extension_configs={'smarty': {'smart_dashes': False}})
    # a | in a table cell is written \| (GitHub shows |, even in code), but
    # Python-Markdown keeps the backslash inside code
    soup = BeautifulSoup(md.convert(md_text).replace('\\|', '|'), 'html.parser')

    for p in soup.find_all('p'):
        m = re.fullmatch(r'CFCODEBLOCK(\d+)X', p.get_text().strip())
        if m:
            code = BeautifulSoup(render_code(*blocks[int(m.group(1))], stats),
                                 'html.parser')
            p.replace_with(code)

    chapters, cur = [], None
    for node in list(soup.contents):
        if isinstance(node, Tag) and node.name == 'h2':
            cur = {'heading': node.get_text().strip(), 'nodes': []}
            chapters.append(cur)
        elif cur is not None:
            cur['nodes'].append(node.extract())

    for ch in chapters:
        h = ch['heading']
        m = re.match(r'^(\d+)\. (.+)$', h)
        a = re.match(r'^Appendix ([A-Z])\. (.+)$', h)
        if m:
            ch.update(kind='chapter', key=m.group(1), id=f'ch-{m.group(1)}',
                      label=f'Chapter {m.group(1)}', mark=m.group(1),
                      title=m.group(2))
        elif a:
            ch.update(kind='appendix', key=a.group(1), id=f'app-{a.group(1).lower()}',
                      label=f'Appendix {a.group(1)}', mark=a.group(1),
                      title=a.group(2))
        else:
            ch.update(kind='preface', key='p', id=slug(h), label='', mark='',
                      title=h)
    return soup, chapters


def finish_chapter(soup, ch, titles, answer_ids, stats):
    """Sections, figures, exercises and answers for one chapter."""
    root = soup.new_tag('div', attrs={'class': 'chapter-body'})
    for node in ch['nodes']:
        root.append(node)

    # Section ids for the contents and the running heads.
    ch['sections'] = []
    used = set()
    for h3 in root.find_all('h3'):
        text = h3.get_text().strip()
        sid = f"{ch['id']}--{slug(text)}"
        n = 2
        while sid in used:
            sid = f"{ch['id']}--{slug(text)}-{n}"
            n += 1
        used.add(sid)
        h3['id'] = sid
        ch['sections'].append((h3.decode_contents(), sid))

    # Figures: an image alone in a paragraph.
    fig = 0
    for p in root.find_all('p'):
        kids = [k for k in p.contents if not (isinstance(k, NavigableString) and not k.strip())]
        if len(kids) == 1 and isinstance(kids[0], Tag) and kids[0].name == 'img':
            fig += 1
            img = kids[0]
            label = f"Figure {ch['key']}.{fig}"
            figure = soup.new_tag('figure', id=f"fig-{ch['key']}-{fig}")
            frame = soup.new_tag('div', attrs={'class': 'screen'})
            frame.append(soup.new_tag('img', src=img['src'], alt=img.get('alt', '')))
            figure.append(frame)
            cap = soup.new_tag('figcaption')
            lab = soup.new_tag('span', attrs={'class': 'fig-label'})
            lab.string = label
            cap.append(lab)
            cap.append(NavigableString(' ' + img.get('alt', '')))
            figure.append(cap)
            nxt = p.find_next_sibling()
            if nxt is not None and nxt.name == 'p' and nxt.get_text().strip() == img.get('alt', '').strip() \
                    and nxt.find('em') is not None:
                nxt.decompose()
            p.replace_with(figure)
            stats['figures'] += 1

    # Tables: drop an empty header row; keep short tables on one page.
    for table in root.find_all('table'):
        thead = table.find('thead')
        if thead is not None and not thead.get_text().strip():
            thead.decompose()
        if len(table.find_all('tr')) <= 12:
            table['class'] = table.get('class', []) + ['keep']

    # Keep a paragraph that introduces a listing or table with it.
    for p in root.find_all('p'):
        nxt = p.find_next_sibling()
        if nxt is not None and nxt.name in ('pre', 'table') and p.get_text().rstrip().endswith(':'):
            p['class'] = p.get('class', []) + ['lead']

    # Exercises: the heading and everything up to the next section.
    for h3 in root.find_all('h3'):
        if h3.get_text().strip() != 'Exercises' or ch['kind'] != 'chapter':
            continue
        box = soup.new_tag('div', attrs={'class': 'exercises'}, id=f"ex-{ch['key']}")
        h3.insert_before(box)
        node = box.next_sibling
        while node is not None and not (isinstance(node, Tag) and node.name in ('h2', 'h3') and node is not h3):
            nxt = node.next_sibling
            box.append(node.extract())
            node = nxt
        h3['class'] = ['ex-title']
        if f"ans-{ch['key']}" in answer_ids:
            p = soup.new_tag('p', attrs={'class': 'ex-answers'})
            a = soup.new_tag('a', href=f"#ans-{ch['key']}", attrs={'class': 'pageref'})
            a.string = 'Answers on page '
            p.append(a)
            box.append(p)
        stats['exercises'] += 1

    # Appendix B: link each answer section to its chapter's exercises.
    if ch['kind'] == 'appendix' and ch['key'] == 'B':
        for h3 in root.find_all('h3'):
            m = re.fullmatch(r'Chapter (\d+)', h3.get_text().strip())
            if not m:
                continue
            num = m.group(1)
            h3['id'] = f'ans-{num}'
            h3.string = f'Chapter {num}: {titles.get(num, "")}'
            back = soup.new_tag('p', attrs={'class': 'ans-back'})
            a = soup.new_tag('a', href=f'#ex-{num}', attrs={'class': 'pageref'})
            a.string = 'Exercises on page '
            back.append(a)
            h3.insert_after(back)
        for strong in root.find_all('strong'):
            if re.fullmatch(r'\d+\.', strong.get_text()) and strong.parent.name == 'p' \
                    and strong.parent.contents[0] is strong:
                strong['class'] = ['ans-num']
        ch['sections'] = []   # the answer sections are not listed in the contents
    ch['body'] = root


def chapter_html(ch, soup):
    head = soup.new_tag('header', attrs={'class': 'chapter-head'})
    if ch['mark']:
        big = soup.new_tag('div', attrs={'class': 'chapter-mark'})
        big.string = ch['mark']
        head.append(big)
        lab = soup.new_tag('div', attrs={'class': 'chapter-label'})
        lab.string = ch['label'].split()[0]
        head.append(lab)
    h2 = soup.new_tag('h2', attrs={'class': 'chapter-title'})
    h2.string = ch['title']
    if ch['kind'] == 'preface':
        rh = ch['title']
        bm = ch['title']
    else:
        rh = f"{ch['label']} · {ch['title']}"
        bm = f"{ch['mark']}. {ch['title']}" if ch['kind'] == 'chapter' else f"{ch['label']}. {ch['title']}"
    h2['data-rh'] = rh
    h2['data-bm'] = bm
    head.append(h2)
    cls = {'preface': 'chapter preface', 'chapter': 'chapter', 'appendix': 'chapter appendix'}[ch['kind']]
    return f'<section class="{cls}" id="{ch["id"]}">{head}{ch["body"]}</section>'


# --------------------------------------------------------------------------
# Front matter and parts
# --------------------------------------------------------------------------

def esc(text):
    return html.escape(text, quote=True)


def cover_html(title, version):
    return f'''
<section class="cover">
  <div class="cover-top">
    <div class="cover-kicker">CalcForth {version}</div>
    <h1 class="cover-title"><span class="ct1">Programming the</span>
      <span class="ct2">PicoCalc in Forth</span></h1>
    <div class="cover-sub">A tutorial for CalcForth on the ClockworkPi PicoCalc</div>
  </div>
  <div class="cover-art"><div class="cover-screen"><img src="images/tree.png" alt=""></div></div>
  <div class="cover-foot">The Forth language &#183; Graphics and sound &#183; Networking on the Pico 2 W</div>
</section>'''


def title_html(title, subtitle, version):
    m = re.match(r'^(A tutorial for .+? on the ClockworkPi PicoCalc): (.+)$', subtitle)
    sub1, sub2 = (m.group(1), m.group(2)) if m else (subtitle, '')
    sub2 = sub2[:1].upper() + sub2[1:] if sub2 else ''
    tp_title = esc(title).replace(' the PicoCalc', ' the<br>PicoCalc', 1)
    return f'''
<section class="titlepage">
  <div class="tp-rule"></div>
  <h1 class="tp-title">{tp_title}</h1>
  <p class="tp-sub">{inline_md(sub1)}</p>
  <p class="tp-sub2">{inline_md(sub2)}</p>
  <div class="tp-bottom">
    <div class="tp-ver">For CalcForth {version}</div>
    <div class="tp-url">github.com/prstoetzer/CalcForth</div>
  </div>
</section>'''


def copyright_html(title, version, license_text, date):
    paras = [p.strip().replace('\n', ' ') for p in license_text.strip().split('\n\n')]
    lic = ''.join(f'<p>{esc(p)}</p>' for p in paras[2:])
    today = date.strftime('%B %Y')
    return f'''
<section class="copyright">
  <div class="cp-block">
    <p class="cp-title"><em>{esc(title)}</em></p>
    <p>This edition: {today}, for CalcForth {version}.</p>
    <p>{esc(paras[1].replace("(c)", "©"))}. The book is part of CalcForth and is released under the MIT License:</p>
    <div class="cp-license">{lic}</div>
    <p>The source of this book, CalcForth itself and the examples are at
       <a href="{REPO}">{REPO.replace("https://", "")}</a>.</p>
    <p class="cp-colophon">Set in Charis SIL, Fira Sans and JetBrains Mono.</p>
  </div>
</section>'''


def page_ref(target, roman=False):
    cls = 'pg roman' if roman else 'pg'
    return f'<a class="{cls}" href="#{target}"></a>'


def brief_contents(chapters, parts):
    rows = []
    pref = [c for c in chapters if c['kind'] == 'preface'][0]
    rows.append(f'<li class="b-front"><a href="#{pref["id"]}">Preface</a>{page_ref(pref["id"], True)}</li>')
    for i, part in enumerate(parts, 1):
        pid = f'part-{i}' if part['label'] else 'part-app'
        name = f"{part['label']}: {part['title']}" if part['label'] else part['title']
        rows.append(f'<li class="b-part"><a href="#{pid}">{esc(name)}</a></li>')
        for ch in part['chapters']:
            rows.append(f'<li class="b-ch"><a href="#{ch["id"]}"><span class="b-lab">{esc(ch["label"])}:</span> '
                        f'{esc(ch["title"])}</a>{page_ref(ch["id"])}</li>')
    return f'''
<section class="toc brief" id="brief-contents">
  <h2 class="toc-title" data-bm="Brief Contents">Brief Contents</h2>
  <ul class="brief-list">{''.join(rows)}</ul>
</section>'''


def detail_contents(chapters, parts):
    rows = []

    def chapter_rows(ch, roman=False):
        num = ch['mark']
        lab = f'<span class="d-num">{esc(num)}</span>' if num else ''
        rows.append(f'<li class="d-ch"><a href="#{ch["id"]}">{lab}<span class="d-t">{esc(ch["title"])}</span></a>'
                    f'{page_ref(ch["id"], roman)}</li>')
        for inner, sid in ch['sections']:
            rows.append(f'<li class="d-sec"><a href="#{sid}">{inner}</a>{page_ref(sid, roman)}</li>')

    pref = [c for c in chapters if c['kind'] == 'preface'][0]
    chapter_rows(pref, roman=True)
    for i, part in enumerate(parts, 1):
        pid = f'part-{i}' if part['label'] else 'part-app'
        name = f"{part['label']}: {part['title']}" if part['label'] else part['title']
        rows.append(f'<li class="d-part"><a href="#{pid}">{esc(name)}</a></li>')
        for ch in part['chapters']:
            chapter_rows(ch)
    return f'''
<section class="toc detail" id="contents">
  <h2 class="toc-title" data-bm="Contents in Detail">Contents in Detail</h2>
  <ul class="detail-list">{''.join(rows)}</ul>
</section>'''


def part_html(i, part, first):
    pid = f'part-{i}' if part['label'] else 'part-app'
    label = part['label'] or ''
    bm = f"{part['label']}: {part['title']}" if part['label'] else part['title']
    items = ''.join(
        f'<li><a href="#{ch["id"]}"><span class="pc-num">{esc(ch["mark"])}</span>'
        f'<span class="pc-t">{esc(ch["title"])}</span></a>{page_ref(ch["id"])}</li>'
        for ch in part['chapters'])
    cls = 'part first' if first else 'part'
    lab = f'<div class="part-label">{esc(label)}</div>' if label else ''
    return f'''
<section class="{cls}" id="{pid}">
  <div class="part-band"><div class="part-inner">{lab}
    <h1 class="part-title" data-bm="{esc(bm)}">{esc(part['title'])}</h1></div></div>
  <ul class="part-chapters">{items}</ul>
</section>'''


# --------------------------------------------------------------------------

def build(book_dir, out_pdf, out_html=None, font_dir=FONT_DIR):
    import weasyprint

    date = build_date()
    stats = {'wrapped': 0, 'figures': 0, 'exercises': 0}
    title, subtitle, parts, blocks, md_text = read_book(os.path.join(book_dir, 'README.md'))
    version = re.search(r'CalcForth\]\([^)]*\) (\d+\.\d+\.\d+)', open(os.path.join(book_dir, 'README.md'), encoding='utf-8').read())
    version = version.group(1) if version else ''
    license_text = open(os.path.join(book_dir, '..', '..', 'LICENSE'), encoding='utf-8').read()

    soup, chapters = build_chapters(md_text, blocks, stats)
    titles = {c['key']: c['title'] for c in chapters if c['kind'] == 'chapter'}
    answer_ids = set()
    for c in chapters:
        if c['kind'] == 'appendix' and c['key'] == 'B':
            for node in c['nodes']:
                if isinstance(node, Tag) and node.name == 'h3':
                    m = re.fullmatch(r'Chapter (\d+)', node.get_text().strip())
                    if m:
                        answer_ids.add(f'ans-{m.group(1)}')
    for c in chapters:
        finish_chapter(soup, c, titles, answer_ids, stats)

    # Attach chapters to parts, using the titles in the contents list.
    def plain(text):
        return text.translate(str.maketrans('‘’“”', "''\"\""))

    by_heading = {plain(c['heading']): c for c in chapters}
    for part in parts:
        part['chapters'] = [by_heading[plain(h)] for h in part['anchors']]
    in_parts = {id(c) for p in parts for c in p['chapters']}
    assert all(id(c) in in_parts for c in chapters if c['kind'] != 'preface'), 'chapter outside a part'

    ids = {c['id'] for c in chapters} | {f'part-{i}' for i in range(1, 4)}
    xrefs = sum(link_xrefs(soup, c['body'], ids) for c in chapters)

    pieces = [cover_html(title, version), title_html(title, subtitle, version),
              copyright_html(title, version, license_text, date),
              brief_contents(chapters, parts), detail_contents(chapters, parts)]
    pieces.append(chapter_html([c for c in chapters if c['kind'] == 'preface'][0], soup))
    for i, part in enumerate(parts, 1):
        pieces.append(part_html(i, part, first=(i == 1)))
        for ch in part['chapters']:
            pieces.append(chapter_html(ch, soup))

    css = font_faces(font_dir) + '\n' + open(os.path.join(HERE, 'book.css'), encoding='utf-8').read()
    doc = f'''<!DOCTYPE html>
<html lang="en"><head><meta charset="utf-8">
<title>{esc(title)}</title>
<meta name="author" content="CalcForth contributors">
<meta name="description" content="{esc(subtitle)}">
<meta name="keywords" content="Forth, CalcForth, PicoCalc, ClockworkPi, Raspberry Pi Pico, tutorial">
<meta name="dcterms.created" content="{date.isoformat()}">
<style>{css}</style></head>
<body>{''.join(pieces)}</body></html>'''
    if out_html:
        open(out_html, 'w', encoding='utf-8').write(doc)
    document = weasyprint.HTML(string=doc, base_url=book_dir + '/').render()
    front = next(i for i, page in enumerate(document.pages) if 'part-1' in page.anchors)
    raw = out_pdf + '.tmp'
    document.write_pdf(raw)
    finish_pdf(raw, out_pdf, front)
    os.remove(raw)
    stats.update(pages=len(document.pages), front_pages=front, xrefs=xrefs,
                 blocks=len(blocks), chapters=len(chapters))
    return stats


def finish_pdf(src, dst, front):
    """Page labels that match the printed folios, and open with the outline."""
    from pypdf import PdfWriter
    writer = PdfWriter(clone_from=src)
    n = len(writer.pages)
    writer.set_page_label(0, front - 1, style='/r', start=1)
    writer.set_page_label(front, n - 1, style='/D', start=1)
    writer.page_mode = '/UseOutlines'
    writer.compress_identical_objects()
    with open(dst, 'wb') as f:
        writer.write(f)


if __name__ == '__main__':
    ap = argparse.ArgumentParser(description='Typeset the tutorial book as a PDF.')
    ap.add_argument('-o', '--output', default=os.path.join(OUT_DIR, PDF_NAME),
                    help=f'the PDF to write (default build/book/{PDF_NAME})')
    ap.add_argument('--html', help='also write the HTML that is typeset')
    ap.add_argument('--fetch-fonts', action='store_true',
                    help='first download the fonts into build/book/fonts')
    args = ap.parse_args()
    if args.fetch_fonts:
        fetch_fonts()
    out = os.path.abspath(args.output)
    os.makedirs(os.path.dirname(out), exist_ok=True)
    stats = build(BOOK_DIR, out, args.html)
    print(f"{args.output}: {stats['pages']} pages, {stats['blocks']} listings, "
          f"{stats['wrapped']} long code lines wrapped")
