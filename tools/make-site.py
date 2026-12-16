#!/usr/bin/env python3
"""Make CalcForth's website from the repository's documents.

    python3 tools/make-site.py [-o build/site]   make it
    python3 tools/make-site.py --check           make it, then follow every
                                                 link and picture inside it
    python3 tools/make-site.py --og              make site/assets/og.png first,
                                                 the picture links to it show

The pages come from the Markdown that GitHub shows (README.md, the manual,
the book, the apps' guides, the developers' documents and the changes) and
from the site's own pages in site/: the home page, getting started,
downloads and questions. The manual and the book get a page a chapter, the
words in the manual's and the library's tables get an index, and every
picture in the guides goes on a page of pictures. Links between the
documents become links between the pages, links to other files in the
repository go to GitHub, and pages link to one another by relative paths,
so the site works from GitHub Pages and from a folder alike.

`make site` runs it; .github/workflows/pages.yml builds and checks it on
each push to main and publishes it with GitHub Pages. Needs Python 3 with
markdown and beautifulsoup4, as make-epub.py does.
"""
import argparse
import hashlib
import html
import json
import os
import posixpath
import re
import shutil
import struct
import sys
import unicodedata
import urllib.parse

import markdown
from bs4 import BeautifulSoup, Comment, NavigableString

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
SITE = os.path.join(ROOT, 'site')
REPO = 'https://github.com/prstoetzer/CalcForth'
BASE = 'https://prstoetzer.github.io/CalcForth/'
BLOB = REPO + '/blob/main/'

esc = html.escape


def read(rel):
    with open(os.path.join(ROOT, rel), encoding='utf-8') as f:
        return f.read()


def version():
    m = re.search(r'CALCFORTH_VERSION\s+"([^"]+)"', read('src/core/forth.h'))
    return m.group(1)


VERSION = version()


# --------------------------------------------------------------------------
# Markdown
# --------------------------------------------------------------------------

def is_fence(line):
    return line.startswith('```') or line.startswith('~~~')


def headings(text):
    """[(line number, level, text)] for the headings outside code blocks"""
    out, fence = [], False
    for i, line in enumerate(text.split('\n')):
        if is_fence(line):
            fence = not fence
        elif not fence:
            m = re.match(r'^(#{1,6}) +(.*?)\s*#*\s*$', line)
            if m:
                out.append((i, len(m.group(1)), m.group(2)))
    return out


def chunks(text, level):
    """The text cut at the headings of that level: [(heading or None, text)]"""
    lines = text.split('\n')
    cuts = [(i, t) for i, lvl, t in headings(text) if lvl == level]
    out = [(None, '\n'.join(lines[:cuts[0][0]] if cuts else lines))]
    for k, (i, t) in enumerate(cuts):
        end = cuts[k + 1][0] if k + 1 < len(cuts) else len(lines)
        out.append((t, '\n'.join(lines[i:end])))
    return out


def plain(md_text):
    """A heading's Markdown as the text GitHub makes its anchor from"""
    s = re.sub(r'!?\[([^\]]*)\]\([^)]*\)', r'\1', md_text)
    s = s.replace('`', '')
    s = re.sub(r'(\*\*|__|\*)(.+?)\1', r'\2', s)
    return s


def gh_slug(text):
    """The anchor GitHub gives a heading (github-slugger, before numbering)"""
    out = []
    for c in text.lower():
        if c == ' ':
            out.append('-')
        elif c in '-_' or (c.isascii() and c.isalnum()):
            out.append(c)
        elif not c.isascii() and unicodedata.category(c)[0] in 'LM' or unicodedata.category(c) in ('Nd', 'Nl'):
            out.append(c)
    return ''.join(out)


class Slugger:
    """Anchors for one document: a second "Notes" is notes-1, as on GitHub"""
    def __init__(self):
        self.seen = {}

    def slug(self, text):
        base = gh_slug(text)
        s, n = base, self.seen.get(base, 0)
        while s in self.seen:
            n += 1
            s = '%s-%d' % (base, n)
        self.seen[base] = n
        self.seen[s] = 0
        return s


def section(rel, slug, body_only=False):
    """The Markdown of one section of a document, found by its anchor"""
    text = read(rel)
    lines = text.split('\n')
    hs = headings(text)
    sl = Slugger()
    for k, (i, lvl, t) in enumerate(hs):
        if sl.slug(plain(t)) == slug:
            end = next((j for j, l2, _ in hs[k + 1:] if l2 <= lvl), len(lines))
            return '\n'.join(lines[i + 1 if body_only else i:end])
    raise SystemExit('%s has no section #%s' % (rel, slug))


def fix_lists(text):
    """GitHub nests a list item under another at 2 or 3 spaces; Python-Markdown
    wants 4. Task-list boxes ([ ] and [x]) are kept for later."""
    out, fence = [], False
    for line in text.split('\n'):
        if is_fence(line):
            fence = not fence
        elif not fence:
            m = re.match(r'^( {2,3})([-*+]|\d+[.)]) ', line)
            if m:
                line = '    ' + line[len(m.group(1)):]
        out.append(line)
    return '\n'.join(out)


def md_soup(text):
    body = markdown.markdown(fix_lists(text), extensions=['tables', 'fenced_code', 'sane_lists'],
                             output_format='html')
    # a | in a table cell is written \| (GitHub shows |, even in code), but
    # Python-Markdown keeps the backslash inside code
    body = body.replace('\\|', '|')
    return BeautifulSoup('<div>' + body + '</div>', 'html.parser').div


# ---- Forth, coloured as CalcForth's screen editor colours it (src/core/editor.c)

CONTROL = {'IF', 'ELSE', 'THEN', 'BEGIN', 'WHILE', 'REPEAT', 'UNTIL', 'AGAIN', 'DO', '?DO', 'LOOP', '+LOOP',
           'LEAVE', 'CASE', 'OF', 'ENDOF', 'ENDCASE', 'EXIT', 'RECURSE', 'AHEAD', '[IF]', '[ELSE]', '[THEN]',
           'DOES>', '{:', ':}'}
DEFINE = {':', ';', ':NONAME', 'CREATE', 'VARIABLE', 'CONSTANT', 'VALUE', 'DEFER', '2CONSTANT', '2VARIABLE',
          'FCONSTANT', 'FVARIABLE', 'FVALUE', '2VALUE', 'BUFFER:', 'MARKER', 'VOCABULARY', 'IMMEDIATE',
          'BEGIN-STRUCTURE', 'END-STRUCTURE', 'FIELD:'}
NAMES_NEXT = {':', 'CREATE', 'VARIABLE', 'CONSTANT', 'VALUE', 'DEFER'}
NUMBER = re.compile(r"""^(?:[-+]?(?:\$[-+]?[0-9a-fA-F]+|\#[-+]?[0-9]+|%[-+]?[01]+|[0-9]+)\.?
                        |'.'
                        |[-+]?[0-9]+(?:\.[0-9]*)?[eE][-+]?[0-9]*)$""", re.X)


def forth_line(s):
    out, i, n, name_next = [], 0, len(s), False

    def put(cls, t):
        out.append('<span class="%s">%s</span>' % (cls, esc(t, quote=False)) if cls else esc(t, quote=False))

    while i < n:
        if s[i] == ' ':
            j = i
            while j < n and s[j] == ' ':
                j += 1
            put(None, s[i:j])
            i = j
            continue
        st = i
        while i < n and s[i] != ' ':
            i += 1
        w = s[st:i]
        up = w.upper()
        if name_next:
            put('d', w)
            name_next = False
        elif w == '\\':
            put('c', s[st:])
            return ''.join(out)
        elif w == '(':
            k = s.find(')', st)
            k = n if k < 0 else k + 1
            put('c', s[st:k])
            i = k
        elif (len(w) == 2 and up[0] in '.SC' and w[1] == '"') or up == 'S\\"' or up == 'ABORT"' or w == '.(':
            close = ')' if w == '.(' else '"'
            k = s.find(close, i)
            k = n if k < 0 else k + 1
            put('s', s[st:k])
            i = k
        elif up in DEFINE:
            put('d', w)
            name_next = up in NAMES_NEXT
        elif up in CONTROL:
            put('k', w)
        elif NUMBER.match(w):
            put('n', w)
        else:
            put(None, w)
    return ''.join(out)


def forth_html(code):
    return '\n'.join(forth_line(line) for line in code.split('\n'))


# --------------------------------------------------------------------------
# The pixel letters of CalcForth's console (the Spleen fonts in fonts.c)
# --------------------------------------------------------------------------

def font(name, height):
    m = re.search(name + r'_bits\[256 \* %d\] = \{(.*?)\};' % height, read('src/core/fonts.c'), re.S)
    vals = [int(x, 16) for x in re.findall(r'0x([0-9A-Fa-f]{2})', m.group(1))]
    return [vals[i * height:(i + 1) * height] for i in range(256)]


def pixel_path(text, glyphs, w, x0=0, y0=0):
    """An SVG path of the text in a bitmap font, and the rows it uses"""
    d, rows = [], set()
    for k, ch in enumerate(text):
        for y, bits in enumerate(glyphs[ord(ch)]):
            x = 0
            while x < w:
                if bits & (0x80 >> x):
                    a = x
                    while x < w and bits & (0x80 >> x):
                        x += 1
                    d.append('M%d %dh%dv1h-%dz' % (x0 + k * w + a, y0 + y, x - a, x - a))
                    rows.add(y)
                else:
                    x += 1
    return ''.join(d), rows


def wordmark_svg(cls):
    glyphs = font('font_8x16', 16)
    d, rows = pixel_path('CalcForth', glyphs, 8)
    top, bottom = min(rows), max(rows) + 1
    return ('<svg class="%s" viewBox="0 %d %d %d" aria-hidden="true" focusable="false">'
            '<path d="%s"/></svg>' % (cls, top, 9 * 8, bottom - top, d))


def social_picture(path):
    """site/assets/og.png, the picture a link to the site shows in a post or a
    chat: the name in the console's letters beside the home page's screen
    (needs Pillow; make-site.py --og makes it, and it is kept in the repository)"""
    from PIL import Image, ImageDraw
    glyphs = font('font_8x16', 16)
    im = Image.new('RGB', (1200, 630), '#000083')
    d = ImageDraw.Draw(im)

    def text(t, x, y, scale, fill):
        for k, ch in enumerate(t):
            for row, bits in enumerate(glyphs[ord(ch)]):
                for col in range(8):
                    if bits & (0x80 >> col):
                        x0, y0 = x + (k * 8 + col) * scale, y + row * scale
                        d.rectangle([x0, y0, x0 + scale - 1, y0 + scale - 1], fill=fill)

    text('CalcForth', 64, 150, 7, '#ffffff')
    text('Forth-2012 for the', 66, 300, 3, '#ffffff')
    text('ClockworkPi PicoCalc', 66, 352, 3, '#ffffff')
    text('Pico, Pico 2 and Pico 2 W', 68, 450, 2, '#14f0f0')
    shot = Image.open(os.path.join(SITE, 'assets', 'hero-final.png')).convert('RGB')
    shot = shot.resize((480, 480), Image.NEAREST)
    d.rounded_rectangle([660, 61, 660 + 480 + 27, 61 + 480 + 27], radius=16, fill='#1d1d22')
    im.paste(shot, (674, 75))
    im.save(path)


def favicon_svg():
    glyphs = font('font_5x8', 8)
    d, rows = pixel_path('CF', glyphs, 5, 3, 4)
    return ('<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 16 16" shape-rendering="crispEdges">'
            '<rect width="16" height="16" rx="2" fill="#000083"/><path fill="#fff" d="%s"/></svg>\n' % d)


# --------------------------------------------------------------------------
# Pages
# --------------------------------------------------------------------------

class Page:
    def __init__(self, url, title, group, src=None, nav_title=None, kind='doc'):
        self.url, self.title, self.group, self.src = url, title, group, src
        self.nav_title = nav_title or title
        self.kind = kind
        self.body = None            # a soup element
        self.description = ''
        self.toc = []               # (level, id, text)


PAGES = []          # in the site's order
BY_URL = {}
ANCHORS = {}        # (source, anchor) -> page url
DEFAULT = {}        # source -> page url
ALT = {}            # picture -> its description, the first time it is shown
SHOWN = []          # (picture, page, anchor of the section it is in)
WORDS = []          # (word, stack, meaning, page, row id, source)
MADE_LATER = {'words.html', 'pictures.html', '404.html'}
GROUPS = {          # the side menus, and the order of the pages in them
    'start': 'Using CalcForth', 'manual': 'Manual', 'book': 'Book', 'apps': 'Apps', 'develop': 'Developers'}


def add(page):
    PAGES.append(page)
    BY_URL[page.url] = page
    return page


def wrap(div, src):
    div['data-src'] = src
    return div


def name_headings(div, src, page, slugger, shift=0):
    """Give each heading GitHub's anchor; note which page has it"""
    for h in div.find_all(['h1', 'h2', 'h3', 'h4', 'h5', 'h6']):
        s = slugger.slug(h.get_text())
        h['id'] = s
        ANCHORS.setdefault((src, s), page.url)
        if shift:
            h.name = 'h%d' % max(1, int(h.name[1]) - shift)


def from_markdown(text, src, page, slugger, shift=0):
    div = wrap(md_soup(text), src)
    name_headings(div, src, page, slugger, shift)
    return div


def doc_page(src, url, group, nav_title=None):
    """One document, one page"""
    text = read(src)
    title = plain(next((t for _, lvl, t in headings(text) if lvl == 1), os.path.basename(src)))
    page = add(Page(url, title, group, src, nav_title))
    page.body = from_markdown(text, src, page, Slugger())
    DEFAULT[src] = url
    return page


def chapter_name(title):
    t = re.sub(r'^(\d+|Appendix [A-Z])\.\s*', '', plain(title))
    return gh_slug(t) or 'chapter'


def split_doc(src, folder, group, drop=(), contents=None):
    """A long document, a page a chapter (its ## headings) and an index page
    with what comes before the first chapter, and a list of the chapters"""
    text = read(src)
    parts = chunks(text, 2)
    slugger = Slugger()
    head = parts[0][1]
    title = plain(next((t for _, lvl, t in headings(head) if lvl == 1), folder))
    index = add(Page(folder + '/index.html', title, group, src, 'Contents', kind='index'))
    DEFAULT[src] = index.url
    index.body = from_markdown(head, src, index, slugger)
    pages = []
    for t, body in parts[1:]:
        if t in drop:
            contents_md = body if t == contents else None
            if contents_md:
                index.body.append(from_markdown(contents_md, src, index, slugger))
            else:
                for _, _, ht in headings(body):
                    slugger.slug(plain(ht))
            continue
        url = '%s/%s.html' % (folder, chapter_name(t))
        page = add(Page(url, plain(t), group, src))
        page.body = from_markdown(body, src, page, slugger, shift=1)
        pages.append(page)
    if not contents:
        ul = BeautifulSoup('<ol class="chapters"></ol>', 'html.parser').ol
        for p in pages:
            li = BeautifulSoup('<li><a href="site:%s">%s</a></li>' % (esc(p.url), esc(p.title)), 'html.parser').li
            subs = [h for h in p.body.find_all('h2')]
            if subs:
                inner = BeautifulSoup('<ul></ul>', 'html.parser').ul
                for h in subs:
                    inner.append(BeautifulSoup('<li><a href="site:%s#%s">%s</a></li>' % (
                        esc(p.url), esc(h['id']), esc(h.get_text())), 'html.parser').li)
                li.append(inner)
            ul.append(li)
        h = BeautifulSoup('<h2 id="chapters">Chapters</h2>', 'html.parser').h2
        index.body.append(h)
        index.body.append(wrap(ul, 'site/'))
    return index, pages


# ---- the site's own pages: front matter, Markdown or HTML, and includes

INCLUDE = re.compile(r'^\{\{include (\S+?)#(\S+?)( body)?\}\}\s*$')
FILE = re.compile(r'^\{\{file (\S+?)\}\}\s*$')


def front(text):
    meta = {}
    if text.startswith('---\n'):
        end = text.index('\n---\n', 4)
        for line in text[4:end].split('\n'):
            k, _, v = line.partition(':')
            meta[k.strip()] = v.strip()
        text = text[end + 5:]
    return meta, text


def site_page(name, url, group, nav_title=None, kind='doc'):
    src = 'site/' + name
    meta, text = front(read(src))
    text = text.replace('{{version}}', VERSION)
    page = add(Page(url, meta.get('title', name), group, src, nav_title or meta.get('nav'), kind))
    page.description = meta.get('description', '')
    DEFAULT[src] = url
    slugger = Slugger()
    div = BeautifulSoup('<div></div>', 'html.parser').div
    wrap(div, src)
    piece = []

    def flush():
        if piece:
            div.append(from_markdown('\n'.join(piece), src, page, slugger))
            piece.clear()

    for line in text.split('\n'):
        m = INCLUDE.match(line)
        f = FILE.match(line)
        if f:
            flush()
            pre = soup_of('<pre class="screen text"></pre>').pre
            pre.string = read(f.group(1)).rstrip('\n')
            div.append(pre)
        elif m:
            flush()
            inc, anchor, body = m.group(1), m.group(2), bool(m.group(3))
            part = from_markdown(section(inc, anchor, body), inc, page, slugger)
            # the included headings are found where they are included
            for h in part.find_all(re.compile('^h[1-6]$')):
                ANCHORS[(inc, h['id'])] = page.url
            div.append(part)
        else:
            piece.append(line)
    flush()
    page.body = div
    return page


# --------------------------------------------------------------------------
# Links and pictures
# --------------------------------------------------------------------------

SITE_PATH = urllib.parse.urlparse(BASE).path      # /CalcForth/


def rel(from_url, to_url):
    if from_url == '404.html':          # shown at any address: links from the site's root
        return SITE_PATH + to_url
    return posixpath.relpath(to_url, posixpath.dirname(from_url) or '.')


def png_size(path):
    with open(path, 'rb') as f:
        head = f.read(24)
    if head[:8] == b'\x89PNG\r\n\x1a\n':
        return struct.unpack('>II', head[16:24])
    return None


def source_of(el):
    for p in [el] + list(el.parents):
        if getattr(p, 'attrs', None) and p.attrs.get('data-src'):
            return p['data-src']
    return None


def target(href, src, page, warn):
    """Where a link written in src (a file in the repository) leads, from page"""
    if href.startswith('site:'):                   # made here: a page of the site, by its address
        path, _, frag = href[5:].partition('#')
        return ('' if path == page.url and frag else rel(page.url, path)) + ('#' + frag if frag else '')
    if re.match(r'^[a-zA-Z][a-zA-Z0-9+.-]*:', href) or href.startswith('//'):
        return href
    path, _, frag = href.partition('#')
    if not path:
        to = ANCHORS.get((src, frag)) if frag else page.url
        if to is None and page.body is not None and page.body.find(id=frag):
            to = page.url
        if to is None:
            warn('%s: no #%s in %s' % (page.url, frag, src))
            to = page.url
        return ('' if to == page.url else rel(page.url, to)) + ('#' + frag if frag else '')
    base = posixpath.dirname(src) if not src.endswith('/') else src.rstrip('/')
    repo = posixpath.normpath(posixpath.join(base, path))
    if repo.startswith('..'):                      # GitHub's own pages, as releases/latest
        return urllib.parse.urljoin(BLOB + src, href)
    if repo.startswith('site/assets/'):
        return rel(page.url, repo[5:]) + ('#' + frag if frag else '')
    if repo.startswith('site/') and (repo[5:] in BY_URL or repo[5:] in MADE_LATER):
        repo_page = repo[5:]
        return rel(page.url, repo_page) + ('#' + frag if frag else '')
    doc = repo if repo in DEFAULT else (repo + '/README.md' if repo + '/README.md' in DEFAULT else None)
    if doc:
        to = ANCHORS.get((doc, frag)) if frag else DEFAULT[doc]
        if to is None:
            warn('%s: %s has no #%s' % (page.url, doc, frag))
            to = DEFAULT[doc]
        return rel(page.url, to) + ('#' + frag if frag else '')
    if os.path.isfile(os.path.join(ROOT, repo)) and repo.lower().endswith(('.png', '.jpg', '.gif', '.svg')):
        return rel(page.url, picture(repo))
    if not os.path.exists(os.path.join(ROOT, repo)):
        warn('%s: %s leads to %s, which is not in the repository' % (page.url, src, repo))
    kind = 'tree' if os.path.isdir(os.path.join(ROOT, repo)) else 'blob'
    return '%s/%s/main/%s' % (REPO, kind, repo) + ('#' + frag if frag else '')


COPIED = {}


def picture(repo):
    """A picture from the repository, copied into the site: its URL there"""
    url = 'media/' + repo
    COPIED[repo] = url
    return url


def section_anchor(el):
    """The anchor of the heading a thing is under"""
    h = el.find_previous(re.compile('^h[1-6]$'))
    return h.get('id', '') if h else ''


def links_and_pictures(page, warn):
    for a in page.body.find_all('a', href=True):
        src = source_of(a) or page.src
        a['href'] = target(a['href'], src, page, warn)
        if a['href'].startswith('http') and not a['href'].startswith(BASE):
            a['class'] = a.get('class', []) + ['out']
    for img in page.body.find_all('img', src=True):
        src = source_of(img) or page.src
        s = img['src']
        if s.startswith('site:'):
            img['src'] = rel(page.url, s[5:])
            continue
        if re.match(r'^[a-zA-Z]+:', s):
            continue
        repo = posixpath.normpath(posixpath.join(posixpath.dirname(src), s))
        if repo.startswith('site/assets/'):
            img['src'] = rel(page.url, repo[5:])
            continue
        if not os.path.isfile(os.path.join(ROOT, repo)):
            warn('%s: picture %s is missing' % (page.url, repo))
            continue
        img['src'] = rel(page.url, picture(repo))
        size = png_size(os.path.join(ROOT, repo))
        if size:
            img['width'], img['height'] = size
        img['loading'] = 'lazy'
        img['decoding'] = 'async'
        alt = img.get('alt', '')
        if alt and repo not in ALT:
            ALT[repo] = alt
        SHOWN.append((repo, page, section_anchor(img)))


# --------------------------------------------------------------------------
# Shaping the pages
# --------------------------------------------------------------------------

def soup_of(markup):
    return BeautifulSoup(markup, 'html.parser')


def shape(page):
    body = page.body
    # code: Forth coloured as the editor colours it, the rest as it is
    for code in body.find_all('code'):
        pre = code.parent if code.parent.name == 'pre' else None
        if not pre:
            continue
        lang = ' '.join(code.get('class', []))
        pre['class'] = ['screen']
        if 'language-forth' in lang:
            text = code.get_text()
            code.clear()
            code.append(soup_of(forth_html(text.rstrip('\n'))))
    # task lists, as GitHub shows them
    for li in body.find_all('li'):
        first = li.contents[0] if li.contents else None
        if isinstance(first, NavigableString):
            m = re.match(r'^\[( |x|X)\] ', str(first))
            if m:
                first.replace_with(NavigableString(str(first)[4:]))
                box = soup_of('<input type="checkbox" disabled%s>' % (' checked' if m.group(1) != ' ' else ''))
                li.insert(0, box)
                li['class'] = li.get('class', []) + ['task']
    # pictures: alone in a paragraph, a figure with its description; several
    # in one, a row of them
    for p in body.find_all('p'):
        imgs = p.find_all('img', recursive=False)
        others = [c for c in p.contents if not (getattr(c, 'name', None) == 'img' or
                                                (isinstance(c, NavigableString) and not c.strip()))]
        if not imgs or others:
            continue
        row = soup_of('<div class="shots"></div>').div
        for img in imgs:
            fig = soup_of('<figure class="shot"></figure>').figure
            fig.append(img.extract())
            if img.get('alt'):
                cap = soup_of('<figcaption></figcaption>').figcaption
                cap.string = img['alt']
                fig.append(cap)
            row.append(fig)
        if len(imgs) == 1:
            row = row.figure.extract()
        p.replace_with(row)
    # tables: pictures in a grid, the rest able to scroll sideways on a phone
    for table in body.find_all('table'):
        cells = table.find_all(['td', 'th'])
        if cells and all(c.find('img') or not c.get_text(strip=True) for c in table.find_all('td')) \
                and table.find('img'):
            grid = soup_of('<div class="shots grid"></div>').div
            for img in table.find_all('img'):
                fig = soup_of('<figure class="shot"></figure>').figure
                fig.append(img.extract())
                if img.get('alt'):
                    cap = soup_of('<figcaption></figcaption>').figcaption
                    cap.string = img['alt']
                    fig.append(cap)
                grid.append(fig)
            table.replace_with(grid)
            continue
        heads = [th.get_text(strip=True).lower() for th in table.find_all('th')]
        if heads and heads[0] in ('word', 'words') and len(heads) >= 2:
            table['class'] = ['words']
            word_rows(page, table, heads)
        holder = soup_of('<div class="table"></div>').div
        table.wrap(holder)
    # headings: a link to themselves
    for h in body.find_all(['h2', 'h3', 'h4']):
        if h.get('id'):
            a = soup_of('<a class="here" href="#%s" aria-label="Link to this section">#</a>' % esc(h['id'])).a
            h.append(a)
    page.toc = [(int(h.name[1]), h['id'], h.get_text().rstrip('#').strip())
                for h in body.find_all(['h2', 'h3']) if h.get('id')]
    if not page.description:
        p = body.find('p')
        if p:
            t = re.sub(r'\s+', ' ', p.get_text()).strip()
            page.description = t if len(t) < 200 else t[:197].rsplit(' ', 1)[0] + '...'


def word_id(name):
    """A word's anchor: FILL-CIRCLE is #w-fill-circle, and ?DO #w-_3fdo"""
    return 'w-' + ''.join(c.lower() if (c.isascii() and c.isalnum()) or c == '-' else '_%02x' % ord(c)
                          for c in name)


def word_rows(page, table, heads):
    has_stack = len(heads) > 2 and heads[1].startswith('stack')
    for tr in table.find_all('tr'):
        tds = tr.find_all('td')
        if not tds:
            continue
        names = [c.get_text() for c in tds[0].find_all('code') if ' ' not in c.get_text().strip()]
        if not names:
            continue
        stack = tds[1].get_text(' ', strip=True) if has_stack and len(tds) > 1 else ''
        meaning = tds[-1].get_text(' ', strip=True) if len(tds) > 1 else ''
        effects = re.findall(r'\([^()]*\)', stack)
        stacks = effects if len(effects) == len(names) > 1 else [stack] * len(names)
        ids = []
        for k, nm in enumerate(names):          # each word an anchor: the row's, or a mark in its first cell
            wid, n = word_id(nm), 1
            while page.body.find(id=wid if n == 1 else '%s-%d' % (wid, n)):
                n += 1
            wid = wid if n == 1 else '%s-%d' % (wid, n)
            if k == 0 and not tr.get('id'):
                tr['id'] = wid
            else:
                tds[0].insert(0, soup_of('<span class="anchor" id="%s"></span>' % esc(wid)).span)
            ids.append(wid)
        h2 = tr.find_previous('h2')
        place = h2.get_text().rstrip('#').strip() if h2 is not None and page.group == 'apps' else page.title
        for nm, st, wid in zip(names, stacks, ids):
            WORDS.append((nm, st, meaning, page, wid, page.group, place))


# --------------------------------------------------------------------------
# The frame around each page
# --------------------------------------------------------------------------

NAV = [('start.html', 'Get started', None), ('manual/index.html', 'Manual', 'manual'),
       ('book/index.html', 'Book', 'book'), ('apps/index.html', 'Apps', 'apps'),
       ('words.html', 'Words', None), ('downloads.html', 'Downloads', None)]

FOOT = [('faq.html', 'Questions'), ('pictures.html', 'Pictures'), ('develop/index.html', 'Developers'),
        ('changes.html', 'Changes'), ('status.html', 'Status'), ('licence.html', 'Licence')]

ASSET_HASH = {}


def asset(name, root):
    return '%sassets/%s?v=%s' % (root, name, ASSET_HASH.get(name, ''))


def canonical(url):
    if url == 'index.html':
        return BASE
    if url.endswith('/index.html'):
        return BASE + url[:-len('index.html')]
    return BASE + url


def group_pages(group):
    return [p for p in PAGES if p.group == group and p.kind != 'hidden']


def frame(page, wordmark):
    root = rel(page.url, 'index.html')[:-len('index.html')]
    if page.url == '404.html':
        root = SITE_PATH
    here = page.url
    full = page.title if page.url == 'index.html' else '%s - CalcForth' % page.title
    nav = []
    for url, label, grp in NAV:
        cur = ' aria-current="page"' if (page.url == url or (grp and page.group == grp)) else ''
        nav.append('<a href="%s"%s>%s</a>' % (esc(rel(here, url)), cur, esc(label)))
    siblings = group_pages(page.group) if page.group in GROUPS else []
    side = ''
    if siblings and page.kind != 'home':
        items = []
        for p in siblings:
            cur = ' aria-current="page"' if p is page else ''
            items.append('<li><a href="%s"%s>%s</a></li>' % (esc(rel(here, p.url)), cur, esc(p.nav_title)))
        side = ('<nav class="side" aria-label="%s"><details open><summary>%s</summary><ol>%s</ol>'
                '</details></nav>' % (esc(GROUPS[page.group]), esc(GROUPS[page.group]), ''.join(items)))
    toc = ''
    if len(page.toc) >= 3 and page.kind not in ('home', 'pictures', 'words'):
        items = ''.join('<li class="l%d"><a href="#%s">%s</a></li>' % (lvl, esc(i), esc(t))
                        for lvl, i, t in page.toc)
        toc = ('<nav class="toc" aria-label="On this page"><details open><summary>On this page</summary>'
               '<ol>%s</ol></details></nav>' % items)
    prev = nxt = ''
    if page in siblings:
        k = siblings.index(page)
        if k > 0:
            prev = '<a rel="prev" href="%s"><kbd>&larr;</kbd> %s</a>' % (
                esc(rel(here, siblings[k - 1].url)), esc(siblings[k - 1].nav_title))
        if k + 1 < len(siblings):
            nxt = '<a rel="next" href="%s">%s <kbd>&rarr;</kbd></a>' % (
                esc(rel(here, siblings[k + 1].url)), esc(siblings[k + 1].nav_title))
    keys = ('<span class="keys"><kbd>/</kbd> search' + (', <kbd>&larr;</kbd><kbd>&rarr;</kbd> pages' if prev or nxt
                                                          else '') + ', <kbd>T</kbd> light or dark</span>')
    foot = ' '.join('<a href="%s">%s</a>' % (esc(rel(here, u)), esc(t)) for u, t in FOOT)
    body = str(page.body)
    layout = 'with-side' if side else 'no-side'
    if page.kind == 'home':
        layout = 'home'
    edit = ''
    if page.src and not page.src.endswith('/') and page.kind != 'home':
        edit = '<p class="source">Made from <a class="out" href="%s%s">%s</a> in the repository.</p>' % (
            BLOB, esc(page.src), esc(page.src))
    return '''<!DOCTYPE html>
<html lang="en-GB" data-root="{root}">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width, initial-scale=1">
<title>{title}</title>
<meta name="description" content="{desc}">
{canonical}
<meta property="og:type" content="website">
<meta property="og:site_name" content="CalcForth">
<meta property="og:title" content="{title}">
<meta property="og:description" content="{desc}">
<meta property="og:url" content="{canon}">
<meta property="og:image" content="{base}assets/og.png">
<meta name="twitter:card" content="summary_large_image">
<meta name="theme-color" content="#000083">
<link rel="icon" href="{root}assets/favicon.svg" type="image/svg+xml">
<link rel="stylesheet" href="{css}">
<script>try{{var t=localStorage.getItem('calcforth-theme');if(t)document.documentElement.dataset.theme=t}}catch(e){{}}</script>
<script src="{js}" defer></script>
</head>
<body class="{kind}">
<a class="skip" href="#text">Skip to the text</a>
<header class="titlebar">
<div class="bar">
<a class="brand" href="{root}index.html" aria-label="CalcForth, the home page">{wordmark}</a>
<button class="menu" type="button" aria-expanded="false" aria-controls="nav">Menu</button>
<nav class="main" id="nav" aria-label="The site">{nav}</nav>
<noscript><style>nav.main{{display:flex!important}}</style></noscript>
<div class="tools">
<form class="search" role="search" onsubmit="return false">
<label class="sr" for="q">Search the site</label>
<input id="q" type="search" placeholder="Search" autocomplete="off" spellcheck="false" aria-controls="results" aria-expanded="false">
<div id="results" class="results" role="listbox" hidden></div>
</form>
<button class="theme" type="button" aria-label="Light or dark"><span></span></button>
</div>
</div>
</header>
<div class="page {layout}">
{side}
<main id="text" tabindex="-1">
<article>
{body}
{edit}
</article>
</main>
{toc}
</div>
<div class="keybar{bare}">{prev}{keys}{next}</div>
<footer class="foot"><p>{foot} <a class="out" href="{repo}">GitHub</a></p>
<p>CalcForth {version}. Free software under the MIT licence. Made from the documents in the repository.</p>
</footer>
</body>
</html>
'''.format(root=root, title=esc(full), desc=esc(page.description), canon=canonical(page.url), base=BASE,
           css=asset('site.css', root), js=asset('site.js', root), kind=esc(page.kind), wordmark=wordmark,
           nav=''.join(nav), layout=layout, side=side, body=body, edit=edit, toc=toc, prev=prev or '<span></span>',
           next=nxt or '<span></span>', keys=keys, foot=foot, repo=REPO, version=esc(VERSION),
           bare='' if prev or nxt else ' bare',
           canonical='<meta name="robots" content="noindex">' if page.kind == 'hidden' else
           '<link rel="canonical" href="%s">' % canonical(page.url))


# --------------------------------------------------------------------------
# The pages made here: the home page's parts, words, pictures
# --------------------------------------------------------------------------

def app_guides():
    """The apps' guides, in the order apps/README.md lists them"""
    order = []
    for m in re.finditer(r'\]\(([a-z]+)/README\.md\)', read('apps/README.md')):
        if m.group(1) not in order:
            order.append(m.group(1))
    for name in sorted(os.listdir(os.path.join(ROOT, 'apps'))):
        if os.path.isfile(os.path.join(ROOT, 'apps', name, 'README.md')) and name not in order:
            order.append(name)
    return order


def first_sentence(page):
    p = page.body.find('p')
    t = re.sub(r'\s+', ' ', p.get_text()).strip() if p else ''
    m = re.match(r'(.+?[.:])(\s|$)', t)
    t = m.group(1) if m else t
    return t.rstrip(':') + ('.' if t.endswith(':') else '')


EXTRA_PICTURES = [   # pictures no guide shows, for the page of pictures
    ('docs/img/console.png', 'Words, colours and graphics at the prompt'),
    ('docs/img/mandel.png', 'The Mandelbrot set (examples/mandel.fs)'),
    ('docs/img/snowflake.png', 'A Koch snowflake in turtle graphics (examples/turtle.fs)'),
    ('docs/img/clock.png', 'An analog clock (examples/clock.fs)'),
    ('docs/img/snake.png', 'Snake (examples/snake.fs)'),
    ('docs/img/network.png', 'Wi-Fi, ping, the weather and CURL, on the host build\'s test network'),
]

STRIP = ['apps/sattrack/images/track.png', 'apps/world/images/world.png', 'apps/tools/images/scope-cw.png',
         'apps/radio/images/logbook.png', 'apps/games/images/chess.png', 'apps/media/images/books.png',
         'apps/net/images/browser.png', 'apps/office/images/spreadsheet.png', 'apps/tools/images/graph.png',
         'apps/sattrack/images/sky.png', 'docs/img/mandel.png', 'apps/media/images/tracker.png']


def caption_of(repo):
    """A picture's name, as words, when nothing describes it"""
    return os.path.splitext(os.path.basename(repo))[0].replace('-', ' ').capitalize()


def shot_html(repo, caption, link=None, lazy=True):
    w, h = png_size(os.path.join(ROOT, repo)) or (320, 320)
    img = '<img src="site:%s" alt="%s" width="%d" height="%d"%s decoding="async">' % (
        esc(picture(repo)), esc(caption), w, h, ' loading="lazy"' if lazy else '')
    if link:
        img = '<a href="site:%s">%s</a>' % (esc(link), img)
    return '<figure class="shot">%s<figcaption>%s</figcaption></figure>' % (img, esc(caption))


def tiles():
    """What apps/README.md says is behind each tile of the home screen"""
    out = {}
    for line in section('apps/README.md', 'the-menu', body_only=True).split('\n'):
        m = re.match(r'^\| *([^|]+?) *\| *(.*\]\(([a-z]+)/README\.md\).*?) *\|$', line)
        if m:
            text = plain(m.group(2))
            text = text.split(': ', 1)[1] if ': ' in text else text
            out[m.group(3)] = (m.group(1), text[0].upper() + text[1:].rstrip('.') + '.')
    return out


def home_parts(page, wordmark_big):
    guides = []
    behind = tiles()
    for name in app_guides():
        p = BY_URL.get('apps/%s.html' % name)
        if p:
            title, text = behind.get(name, (p.title, first_sentence(p)))
            guides.append('<div><dt><a href="site:%s">%s</a></dt><dd>%s</dd></div>' % (
                esc(p.url), esc(title if name in behind else p.title), esc(text)))
    strip = ''.join(shot_html(r, ALT.get(r) or dict(EXTRA_PICTURES).get(r) or caption_of(r),
                              link=next((pg.url + ('#' + a if a else '') for rr, pg, a in SHOWN if rr == r), None))
                    for r in STRIP if os.path.isfile(os.path.join(ROOT, r)))
    hero = json.loads(read('site/assets/hero.json'))
    transcript = esc(hero.get('transcript', '\n'.join(hero['lines'])))
    live = ('<figure class="device"><div class="screen-live" data-sheet="assets/hero.png" '
            'data-steps="assets/hero.json"><img class="still" src="assets/hero-final.png" width="320" '
            'height="320" alt="CalcForth\'s screen after a few lines of Forth: sums, a word defined and used, a '
            'square root, a row of stars and a yellow circle"></div><figcaption><button class="replay" '
            'type="button" hidden>Type it again</button><span>What CalcForth printed: the host build draws the '
            'PicoCalc\'s screen pixel for pixel.</span></figcaption><pre class="sr">%s</pre></figure>' % transcript)
    docs = []
    for url, title, text in [
            ('start.html', 'Get started', 'Choosing the firmware for your Pico, putting it on the PicoCalc, the '
             'first lines of Forth, the keys, and the apps.'),
            ('manual/index.html', 'The manual', 'Everything beyond the standard: the console, graphics, sound, '
             'files, the editor, the network, the pins and buses, Bluetooth, and how it is all put together.'),
            ('book/index.html', 'Programming the PicoCalc in Forth', 'A book in 22 chapters, from the first '
             'number on the stack to programs on the network, with exercises and answers.'),
            ('apps/index.html', 'The apps\' guides', 'What each program does and the keys it uses, and the '
             'library of words they are built from.'),
            ('words.html', 'Words', 'Every word the manual and the library describe, A to Z, with its stack '
             'effect.'),
            ('develop/index.html', 'Developers', 'The source, the builds and tests, adding words, releases, '
             'and what only a PicoCalc can check.')]:
        docs.append('<div><dt><a href="site:%s">%s</a></dt><dd>%s</dd></div>' % (esc(url), esc(title), esc(text)))
    news = section('CHANGELOG.md', gh_slug(VERSION), body_only=True).strip().split('\n\n')[0]
    return {
        'news': str(from_markdown(news, 'CHANGELOG.md', page, Slugger())),
        'wordmark': wordmark_big,
        'version': esc(VERSION),
        'hero': live,
        'guides': '<dl class="guides">%s</dl>' % ''.join(guides),
        'strip': '<div class="strip">%s</div>' % strip,
        'docs': '<dl class="docs">%s</dl>' % ''.join(docs),
        'menu': shot_html('apps/images/menu.png', ALT.get('apps/images/menu.png', 'The apps\' home screen'),
                          link='apps/index.html'),
    }


def home_page():
    meta, text = front(read('site/index.html'))
    page = add(Page('index.html', meta.get('title', 'CalcForth'), 'home', 'site/index.html', kind='home'))
    page.description = meta.get('description', '')
    DEFAULT['site/index.html'] = 'index.html'
    DEFAULT['README.md'] = 'index.html'
    slugger = Slugger()
    page.parts = []

    def include(m):
        src, anchor, body = m.group(1), m.group(2), bool(m.group(3))
        div = from_markdown(section(src, anchor, body), src, page, slugger)
        for h in div.find_all(re.compile('^h[1-6]$')):
            ANCHORS[(src, h['id'])] = page.url
        page.parts.append(div)
        return '<!--part %d-->' % (len(page.parts) - 1)

    page.raw = re.sub(r'\{\{include (\S+?)#(\S+?)( body)?\}\}', include, text)
    return page


def fill_home(page, wordmark_big, warn):
    parts = home_parts(page, wordmark_big)
    text = re.sub(r'\{\{(\w+)\}\}', lambda m: parts[m.group(1)], page.raw)
    div = wrap(soup_of('<div>%s</div>' % text).div, 'site/index.html')
    for c in div.find_all(string=lambda t: isinstance(t, Comment)):
        m = re.match(r'\s*part (\d+)\s*$', str(c))
        if m:
            c.replace_with(page.parts[int(m.group(1))])
    page.body = div


def words_page():
    page = add(Page('words.html', 'Words', 'words', 'site/', kind='words'))
    page.description = ('Every word CalcForth\'s manual and its apps\' library describe, A to Z, with its stack '
                        'effect and what it does.')
    seen = {}
    for nm, stack, meaning, pg, rid, grp, place in WORDS:
        if grp in ('manual', 'apps'):
            seen.setdefault(nm.upper(), []).append((nm, stack, meaning, pg, rid, grp, place))
    groups = {}
    for key in sorted(seen, key=lambda k: (not k[0].isalpha(), k)):
        letter = key[0] if key[0].isalpha() else '#'
        groups.setdefault(letter, []).append(key)
    letters = sorted(groups, key=lambda c: (c != '#', c))
    out = ['<h1>Words</h1>',
           '<p class="lede">The words CalcForth adds to Forth-2012, as the <a href="site:manual/index.html">manual</a> '
           'describes them, and the words of the <a href="site:apps/lib.html">apps\' library</a>. The standard\'s own '
           'words are in the <a class="out" href="https://forth-standard.org/standard/words">Forth-2012 '
           'standard</a>. Type a word in the search box to find it on any page.</p>',
           '<p class="letters">%s</p>' % ' '.join('<a href="#%s">%s</a>' % (
               'sym' if c == '#' else c.lower(), 'Symbols' if c == '#' else c) for c in letters)]
    for c in letters:
        out.append('<h2 id="%s">%s</h2><dl class="index">' % ('sym' if c == '#' else c.lower(),
                                                              'Symbols' if c == '#' else c))
        for key in groups[c]:
            for nm, stack, meaning, pg, rid, grp, place in seen[key]:
                where = ('library, ' if grp == 'apps' else '') + place
                m = meaning if len(meaning) <= 150 else meaning[:147].rsplit(' ', 1)[0] + '...'
                out.append('<div><dt><a href="site:%s#%s"><code>%s</code></a> <span class="stack">%s</span></dt>'
                           '<dd>%s <span class="where">%s</span></dd></div>' % (
                               esc(pg.url), esc(rid), esc(nm), esc(stack), esc(m), esc(where)))
        out.append('</dl>')
    page.body = wrap(soup_of('<div>%s</div>' % ''.join(out)).div, 'site/')
    page.toc = []
    return page


def pictures_page():
    page = add(Page('pictures.html', 'Pictures', 'pictures', 'site/', kind='pictures'))
    page.description = 'Pictures of CalcForth and its programs on the PicoCalc\'s screen.'
    out = ['<h1>Pictures</h1>',
           '<p class="lede">CalcForth\'s screens, as the PicoCalc shows them, from the host build: what they show '
           'is made up, the songs, messages and signals as much as the people. Each picture leads to the part of '
           'the guide it comes from.</p>']
    done, groups = set(), {}
    names = {'book': 'The book', 'manual': 'The manual', 'start': 'Getting started', 'develop': 'Developers'}
    for repo, pg, anchor in SHOWN:
        if repo in done or pg.kind in ('home', 'pictures'):
            continue
        done.add(repo)
        key = pg.url if pg.group == 'apps' else pg.group
        title = pg.title if pg.group == 'apps' else names.get(pg.group, pg.title)
        groups.setdefault(key, (title, []))[1].append((repo, pg, anchor))
    rank = {'book': 1, 'manual': 2, 'start': 3, 'develop': 4}
    slug = Slugger()
    for key, (title, items) in sorted(groups.items(), key=lambda kv: (
            rank.get(kv[0], 0), PAGES.index(kv[1][1][0][1]))):
        out.append('<h2 id="%s">%s</h2><div class="shots grid">' % (slug.slug(title), esc(title)))
        for repo, pg, anchor in items:
            link = pg.url + ('#' + anchor if anchor else '')
            out.append(shot_html(repo, ALT.get(repo) or caption_of(repo), link=link))
        out.append('</div>')
    out.append('<h2 id="examples">The examples</h2><div class="shots grid">')
    for repo, cap in EXTRA_PICTURES:
        if repo not in done:
            out.append(shot_html(repo, cap))
    out.append('</div>')
    page.body = wrap(soup_of('<div>%s</div>' % ''.join(out)).div, 'site/')
    return page


def not_found_page():
    page = add(Page('404.html', 'Page not found', 'none', 'site/', kind='hidden'))
    page.description = 'There is no page here.'
    page.body = wrap(soup_of(
        '<div><h1>Page not found</h1><p class="lede">There is no page at this address. It may have moved when '
        'the documents changed: the <a href="site:index.html">home page</a> leads to everything, and the search box '
        'finds words and sections.</p></div>').div, 'site/')
    return page


# --------------------------------------------------------------------------
# Search, the site map, and checking
# --------------------------------------------------------------------------

def search_index():
    entries = []
    for page in PAGES:
        if page.kind in ('hidden', 'words', 'pictures', 'home'):
            continue
        cur = {'t': page.title, 'p': page.title, 'u': page.url, 'x': []}
        parts = [cur]
        for el in page.body.descendants:
            if getattr(el, 'name', None) in ('h2', 'h3') and el.get('id'):
                cur = {'t': el.get_text().rstrip('#').strip(), 'p': page.title,
                       'u': page.url + '#' + el['id'], 'x': []}
                parts.append(cur)
            elif getattr(el, 'name', None) in ('p', 'li', 'td', 'dd', 'pre', 'figcaption') and \
                    not el.find_parent(['p', 'li', 'td', 'dd', 'pre']):
                cur['x'].append(el.get_text(' '))
        for e in parts:
            text = re.sub(r'\s+', ' ', ' '.join(e['x'])).strip()
            if text or e is parts[0]:
                entries.append({'t': e['t'], 'p': e['p'], 'u': e['u'], 'x': text[:1200]})
    for nm, stack, meaning, pg, rid, grp, place in WORDS:
        entries.append({'w': nm, 's': stack, 'x': meaning[:300], 'p': place if grp == 'apps' else pg.title,
                        'u': pg.url + '#' + rid})
    return entries


def sitemap():
    urls = ''.join('<url><loc>%s</loc></url>\n' % esc(canonical(p.url)) for p in PAGES if p.kind != 'hidden')
    return ('<?xml version="1.0" encoding="UTF-8"?>\n'
            '<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">\n%s</urlset>\n' % urls)


def check(out):
    """Every link and picture inside the site leads somewhere that is there"""
    ids, bad = {}, []
    files = []
    for dirpath, _, names in os.walk(out):
        for n in names:
            if n.endswith('.html'):
                files.append(os.path.relpath(os.path.join(dirpath, n), out).replace(os.sep, '/'))
    soups = {}
    for f in files:
        with open(os.path.join(out, f), encoding='utf-8') as fh:
            soups[f] = BeautifulSoup(fh.read(), 'html.parser')
        ids[f] = {el['id'] for el in soups[f].find_all(id=True)}
    for f, soup in soups.items():
        for el in soup.find_all(['a', 'img', 'link', 'script']):
            ref = el.get('href') or el.get('src')
            if not ref or re.match(r'^[a-zA-Z][a-zA-Z0-9+.-]*:', ref) or ref.startswith('//'):
                continue
            path, _, frag = ref.partition('#')
            path = path.split('?')[0]
            if path.startswith(SITE_PATH):
                path = posixpath.relpath(path[len(SITE_PATH):] or '.', posixpath.dirname(f) or '.')
            to = posixpath.normpath(posixpath.join(posixpath.dirname(f), path)) if path else f
            if not os.path.exists(os.path.join(out, to)):
                bad.append('%s: %s is not there' % (f, ref))
            elif frag and to.endswith('.html') and frag not in ids.get(to, ()):
                bad.append('%s: %s has no #%s' % (f, to, frag))
    return bad, len(files)


# --------------------------------------------------------------------------

def build(out, strict):
    problems = []

    def warn(msg):
        problems.append(msg)

    wordmark = wordmark_svg('wordmark')
    big = wordmark_svg('wordmark big')

    # the pages, in the site's order
    home = home_page()
    site_page('start.md', 'start.html', 'start', 'Get started')
    site_page('downloads.md', 'downloads.html', 'start', 'Downloads')
    site_page('faq.md', 'faq.html', 'start', 'Questions')
    split_doc('docs/MANUAL.md', 'manual', 'manual')
    split_doc('docs/book/README.md', 'book', 'book', drop=('Contents',), contents='Contents')
    doc_page('apps/README.md', 'apps/index.html', 'apps', 'The apps')
    for name in app_guides():
        doc_page('apps/%s/README.md' % name, 'apps/%s.html' % name, 'apps')
    doc_page('docs/DEVELOPING.md', 'develop/index.html', 'develop')
    doc_page('docs/REPORTING.md', 'develop/reporting.html', 'develop')
    doc_page('docs/HARDWARE-CHECKLIST.md', 'develop/hardware.html', 'develop')
    doc_page('docs/book/pdf/README.md', 'develop/book-pdf.html', 'develop')
    doc_page('CHANGELOG.md', 'changes.html', 'develop')
    site_page('status.md', 'status.html', 'develop', 'Status')
    site_page('licence.md', 'licence.html', 'develop', 'Licence')

    for page in PAGES:
        if page is not home:
            links_and_pictures(page, warn)
            shape(page)
    fill_home(home, big, warn)
    links_and_pictures(home, warn)
    shape(home)
    for page in (words_page(), pictures_page(), not_found_page()):
        links_and_pictures(page, warn)
        if page.kind != 'words':
            shape(page)

    # write it all
    if os.path.isdir(out):
        shutil.rmtree(out)
    os.makedirs(os.path.join(out, 'assets'))
    for name in sorted(os.listdir(os.path.join(SITE, 'assets'))):
        shutil.copyfile(os.path.join(SITE, 'assets', name), os.path.join(out, 'assets', name))
    with open(os.path.join(out, 'assets', 'favicon.svg'), 'w') as f:
        f.write(favicon_svg())
    for name in ('site.css', 'site.js'):
        with open(os.path.join(out, 'assets', name), 'rb') as f:
            ASSET_HASH[name] = hashlib.sha256(f.read()).hexdigest()[:10]
    for page in PAGES:
        path = os.path.join(out, page.url)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, 'w', encoding='utf-8') as f:
            f.write(frame(page, wordmark))
    for repo, url in COPIED.items():
        dest = os.path.join(out, url)
        os.makedirs(os.path.dirname(dest), exist_ok=True)
        shutil.copyfile(os.path.join(ROOT, repo), dest)
    with open(os.path.join(out, 'search.json'), 'w', encoding='utf-8') as f:
        json.dump(search_index(), f, ensure_ascii=False, separators=(',', ':'))
    with open(os.path.join(out, 'sitemap.xml'), 'w', encoding='utf-8') as f:
        f.write(sitemap())
    with open(os.path.join(out, 'robots.txt'), 'w') as f:
        f.write('User-agent: *\nAllow: /\nSitemap: %ssitemap.xml\n' % BASE)
    open(os.path.join(out, '.nojekyll'), 'w').close()
    for p in problems:
        print('warning:', p, file=sys.stderr)
    return problems


def main():
    ap = argparse.ArgumentParser(description=__doc__.split('\n')[0])
    ap.add_argument('-o', '--out', default=os.path.join(ROOT, 'build', 'site'))
    ap.add_argument('--check', action='store_true', help='then follow every link and picture inside the site')
    ap.add_argument('--og', action='store_true', help='make site/assets/og.png again first (needs Pillow)')
    args = ap.parse_args()
    if args.og:
        social_picture(os.path.join(SITE, 'assets', 'og.png'))
    problems = build(args.out, args.check)
    print('%d pages, %d pictures, %d words in %s' % (len(PAGES), len(COPIED), len({w[0] for w in WORDS}),
                                                     os.path.relpath(args.out, os.getcwd())))
    if args.check:
        bad, n = check(args.out)
        for b in bad:
            print('broken:', b, file=sys.stderr)
        print('checked %d pages: %d broken links' % (n, len(bad)))
        if bad or problems:
            sys.exit(1)


if __name__ == '__main__':
    main()
