#!/usr/bin/env python3
"""Make the data files of the World programs (apps/world):

    python3 tools/world-data.py FACTBOOK NE_DIR ZONEINFO apps/world

  FACTBOOK  a copy of https://github.com/factbook/factbook.json (the CIA World
            Factbook as JSON, public domain)
  NE_DIR    a folder with Natural Earth's ne_110m_coastline.geojson and
            ne_110m_admin_0_boundary_lines_land.geojson (public domain), from
            https://github.com/nvkelso/natural-earth-vector/tree/master/geojson
  ZONEINFO  the tz database, compiled: /usr/share/zoneinfo (zone.tab,
            iso3166.tab and the zone files)

It writes:

  atlas.dat    a record for each country and territory: its name, the time
               zone of its capital as a POSIX TZ string, then lines of facts,
               "label|text", and an empty line
  atlas.idx    the index of atlas.dat, sorted by name: 48 bytes a country --
               its name (a counted string, up to 39 characters), the
               latitude and longitude of its capital (or of the country) in
               hundredths of a degree, and the record's place in atlas.dat (two
               16-bit halves, the low one first); all little-endian
  cities.dat   cities for the world clock, sorted: "name|country|lat|lon|TZ"
  coast.dat    the coastline, and
  borders.dat  the land borders, both as apps/lib/world.dat: polylines, each
               a 16-bit point count and the points as longitude and latitude
               in tenths of a degree; a count of 0 ends it

Text is in Latin-1, which the PicoCalc's font has; other letters lose their
accents. The time zones are the tz rules for now (the footer of each zone
file), so Morocco's change for Ramadan is not in them.
"""
import datetime
import glob
import html
import json
import os
import re
import struct
import sys
import time
import unicodedata
from zoneinfo import ZoneInfo

START = int(datetime.datetime(2026, 12, 1, tzinfo=datetime.timezone.utc).timestamp())

# ---------------------------------------------------------------- text

def latin1(s):
    """Text the PicoCalc can show: Latin-1, other letters without accents."""
    out = []
    for ch in s:
        if ch in '‘’':
            ch = "'"
        elif ch in '“”':
            ch = '"'
        elif ch in '–—':
            ch = '-'
        try:
            ch.encode('latin-1')
            out.append(ch)
        except UnicodeEncodeError:
            base = unicodedata.normalize('NFKD', ch)
            base = ''.join(c for c in base if not unicodedata.combining(c))
            try:
                base.encode('latin-1')
                out.append(base)
            except UnicodeEncodeError:
                out.append('?')
    return ''.join(out)


def clean(s):
    """Factbook text without HTML, on one line."""
    s = re.sub(r'<br\s*/?>', ' ', s)
    s = re.sub(r'<[^>]+>', '', s)
    s = html.unescape(s)
    s = s.replace('|', '/')
    return latin1(re.sub(r'\s+', ' ', s).strip())


def cut(s, n):
    """At most n characters, ending at a word."""
    if len(s) <= n:
        return s
    s = s[:n]
    i = max(s.rfind(' '), s.rfind(','))
    if i > n // 2:
        s = s[:i]
    return s.rstrip(' ,;:-') + '...'


def text(d, *path):
    for p in path:
        if not isinstance(d, dict):
            return None
        d = d.get(p)
        if d is None:
            return None
    if isinstance(d, dict):
        d = d.get('text')
    return clean(d) if isinstance(d, str) else None


def first_text(d):
    """The text of the first part of a section with parts by year."""
    if not isinstance(d, dict):
        return None
    for k, v in d.items():
        if isinstance(v, dict) and 'text' in v:
            return clean(v['text'])
    return None


def coords(s):
    """'51 30 N, 0 05 W' as degrees."""
    m = re.match(r'(\d+) (\d+) ([NS]), (\d+) (\d+) ([EW])', s or '')
    if not m:
        return None
    lat = int(m[1]) + int(m[2]) / 60
    lon = int(m[4]) + int(m[5]) / 60
    return (-lat if m[3] == 'S' else lat, -lon if m[6] == 'W' else lon)

# ---------------------------------------------------------------- time zones

TZ_CACHE = {}


def posix_tz(zoneinfo, zone):
    """A POSIX TZ string for a zone: the one at the end of its compiled file,
    if that gives the zone's offsets over the next year; if not (as for
    Morocco, whose changes are listed one by one), the offset most used."""
    if zone in TZ_CACHE:
        return TZ_CACHE[zone]
    data = open(os.path.join(zoneinfo, zone), 'rb').read()
    tail = data.rstrip(b'\n')
    rule = tail[tail.rfind(b'\n') + 1:].decode('ascii')
    real = ZoneInfo(zone)
    os.environ['TZ'] = rule
    time.tzset()
    offsets = {}
    good = True
    for step in range(0, 400 * 4):
        t = START + step * 6 * 3600
        want = int(datetime.datetime.fromtimestamp(t, real).utcoffset().total_seconds())
        offsets[want] = offsets.get(want, 0) + 1
        if time.localtime(t).tm_gmtoff != want:
            good = False
    if not good:
        off = max(offsets, key=offsets.get)
        sign = '-' if off > 0 else '+'
        h, m = divmod(abs(off) // 60, 60)
        name = f'<{"+" if off >= 0 else "-"}{h:02d}{m:02d}>' if m else f'<{"+" if off >= 0 else "-"}{h:02d}>'
        rule = f'{name}{sign if off else ""}{h}' + (f':{m:02d}' if m else '')
        print(f'{zone}: rule {rule} (its own changes are not in it)')
    TZ_CACHE[zone] = rule
    return rule


def read_zones(zoneinfo):
    zones = []
    for line in open(os.path.join(zoneinfo, 'zone.tab'), encoding='utf-8'):
        if line.startswith('#'):
            continue
        cc, c, tz = line.split('\t')[:3]
        m = re.match(r'([+-]\d+)([+-]\d+)', c)
        la, lo = m[1], m[2]
        lat = int(la[1:3]) + int(la[3:5]) / 60 + (int(la[5:7]) / 3600 if len(la) > 5 else 0)
        lon = int(lo[1:4]) + int(lo[4:6]) / 60 + (int(lo[6:8]) / 3600 if len(lo) > 6 else 0)
        zones.append((cc, -lat if la[0] == '-' else lat, -lon if lo[0] == '-' else lon, tz.strip()))
    countries = {}
    for line in open(os.path.join(zoneinfo, 'iso3166.tab'), encoding='utf-8'):
        if not line.startswith('#'):
            cc, name = line.rstrip('\n').split('\t')
            countries[cc] = name
    return zones, countries


def nearest_zone(zones, lat, lon, cc=None):
    def d(z):
        dl = abs(z[2] - lon) % 360
        dl = min(dl, 360 - dl)
        return (z[1] - lat) ** 2 + dl ** 2
    same = [z for z in zones if z[0] == cc]
    return min(same or zones, key=d)

# ---------------------------------------------------------------- the atlas

SKIP = {'xx', 'ee'}           # the world, the European Union


def country(path, zones, zoneinfo):
    gec = os.path.basename(path)[:-5]
    region = os.path.basename(os.path.dirname(path))
    if region in ('oceans', 'meta', 'world') or gec in SKIP:
        return None
    d = json.load(open(path, encoding='utf-8'))
    gov = d.get('Government', {})
    name = text(gov, 'Country name', 'conventional short form')
    if not name or name.lower() == 'none':
        name = text(gov, 'Country name', 'conventional long form')
    if not name or name.lower() == 'none':
        return None
    name = name.split(';')[0].strip()
    name = {'Gaza Strip': 'Gaza Strip', 'Gaza': 'Gaza Strip'}.get(name, name)
    cap = text(gov, 'Capital', 'name')
    where = coords(text(gov, 'Capital', 'geographic coordinates'))
    if where is None:
        where = coords(text(d, 'Geography', 'Geographic coordinates'))
        cap = None
    if where is None:
        return None
    facts = []

    def fact(label, value, n=150):
        if value and value.lower() not in ('none', 'na', 'not available'):
            facts.append((label, cut(value, n)))

    tld = text(d, 'Communications', 'Internet country code') or ''
    cc = tld.strip().lstrip('.')[:2].upper()
    cc = {'UK': 'GB'}.get(cc, cc)
    tz = posix_tz(zoneinfo, nearest_zone(zones, *where, cc)[3]) if cap else ''
    if cap:
        fact('Capital', cap.split(';')[0].strip(), 60)
    fact('Where', text(d, 'Geography', 'Location'), 110)
    pop = text(d, 'People and Society', 'Population', 'total') or text(d, 'People and Society', 'Population')
    fact('Population', pop, 60)
    area = d.get('Geography', {}).get('Area', {})
    total = None
    if isinstance(area, dict):
        for k, v in area.items():
            if k.strip() == 'total' and isinstance(v, dict):
                total = clean(v.get('text', ''))
    fact('Area', total, 60)
    fact('Languages', text(d, 'People and Society', 'Languages'), 110)
    fact('Government', text(gov, 'Government type'), 90)
    fact('Independence', text(gov, 'Independence'), 90)
    money = text(d, 'Economy', 'Exchange rates', 'Currency')
    if money:
        money = re.sub(r'\s*per US dollar.*$', '', money)
    fact('Currency', money, 60)
    fact('GDP a head', first_text(d.get('Economy', {}).get('Real GDP per capita')), 60)
    fact('Life expectancy', text(d, 'People and Society', 'Life expectancy at birth', 'total population'), 60)
    fact('Highest point', text(d, 'Geography', 'Elevation', 'highest point'), 60)
    fact('Symbols', text(gov, 'National symbol(s)'), 90)
    fact('Internet', tld, 20)
    return {'name': latin1(name), 'lat': where[0], 'lon': where[1], 'tz': tz, 'facts': facts,
            'cap': cap.split(';')[0].strip() if cap else None}


def write_atlas(entries, out):
    entries.sort(key=lambda e: e['name'].lower())
    dat = bytearray()
    idx = bytearray()
    for e in entries:
        place = len(dat)
        rec = e['name'] + '\n' + e['tz'] + '\n'
        rec += ''.join(f'{k}|{v}\n' for k, v in e['facts']) + '\n'
        dat += rec.encode('latin-1')
        name = e['name'].encode('latin-1')[:39]
        idx += bytes([len(name)]) + name.ljust(39, b'\0')
        idx += struct.pack('<hhHH', round(e['lat'] * 100), round(e['lon'] * 100), place & 0xFFFF, place >> 16)
    open(os.path.join(out, 'atlas.dat'), 'wb').write(dat)
    open(os.path.join(out, 'atlas.idx'), 'wb').write(idx)
    print(f'atlas: {len(entries)} countries, {len(dat)} + {len(idx)} bytes')

# ---------------------------------------------------------------- cities

EXTRA = [   # big cities that are neither capitals nor in zone.tab
    ('Mumbai', 'India', 19.08, 72.88, 'Asia/Kolkata'),
    ('Bangalore', 'India', 12.97, 77.59, 'Asia/Kolkata'),
    ('Chennai', 'India', 13.08, 80.27, 'Asia/Kolkata'),
    ('San Francisco', 'United States', 37.77, -122.42, 'America/Los_Angeles'),
    ('Seattle', 'United States', 47.61, -122.33, 'America/Los_Angeles'),
    ('Las Vegas', 'United States', 36.17, -115.14, 'America/Los_Angeles'),
    ('Houston', 'United States', 29.76, -95.37, 'America/Chicago'),
    ('Dallas', 'United States', 32.78, -96.80, 'America/Chicago'),
    ('Atlanta', 'United States', 33.75, -84.39, 'America/New_York'),
    ('Miami', 'United States', 25.76, -80.19, 'America/New_York'),
    ('Boston', 'United States', 42.36, -71.06, 'America/New_York'),
    ('Montreal', 'Canada', 45.50, -73.57, 'America/Toronto'),
    ('Rio de Janeiro', 'Brazil', -22.91, -43.17, 'America/Sao_Paulo'),
    ('Barcelona', 'Spain', 41.39, 2.17, 'Europe/Madrid'),
    ('Munich', 'Germany', 48.14, 11.58, 'Europe/Berlin'),
    ('Frankfurt', 'Germany', 50.11, 8.68, 'Europe/Berlin'),
    ('Milan', 'Italy', 45.46, 9.19, 'Europe/Rome'),
    ('Edinburgh', 'United Kingdom', 55.95, -3.19, 'Europe/London'),
    ('Manchester', 'United Kingdom', 53.48, -2.24, 'Europe/London'),
    ('St Petersburg', 'Russia', 59.94, 30.31, 'Europe/Moscow'),
    ('Osaka', 'Japan', 34.69, 135.50, 'Asia/Tokyo'),
    ('Cape Town', 'South Africa', -33.92, 18.42, 'Africa/Johannesburg'),
]


def write_cities(zones, countries, capitals, zoneinfo, out):
    cities = {}
    for cc, lat, lon, tz in zones:
        name = tz.split('/')[-1].replace('_', ' ')
        cities[(name, cc)] = (name, latin1(countries.get(cc, cc)), lat, lon, posix_tz(zoneinfo, tz))
    for e in capitals:
        if e['cap'] and e['tz']:
            cap = cut(e['cap'], 30).replace('|', '/')
            key = (cap, e['name'])
            if not any(k[0] == cap for k in cities):
                cities[key] = (latin1(cap), e['name'], e['lat'], e['lon'], e['tz'])
    for name, land, lat, lon, tz in EXTRA:
        cities[(name, land)] = (name, land, lat, lon, posix_tz(zoneinfo, tz))
    rows = sorted(cities.values(), key=lambda c: (c[0].lower(), c[1].lower()))
    with open(os.path.join(out, 'cities.dat'), 'wb') as f:
        for name, land, lat, lon, tz in rows:
            f.write(f'{name}|{land}|{lat:.2f}|{lon:.2f}|{tz}\n'.encode('latin-1'))
    print(f'cities: {len(rows)}')

# ---------------------------------------------------------------- lines

def simplify(points, tol):
    """Douglas-Peucker."""
    if len(points) < 3:
        return points
    (x1, y1), (x2, y2) = points[0], points[-1]
    dx, dy = x2 - x1, y2 - y1
    norm = (dx * dx + dy * dy) ** 0.5
    best, index = -1.0, 0
    for i in range(1, len(points) - 1):
        px, py = points[i]
        if norm == 0:
            d = ((px - x1) ** 2 + (py - y1) ** 2) ** 0.5
        else:
            d = abs(dy * px - dx * py + x2 * y1 - y2 * x1) / norm
        if d > best:
            best, index = d, i
    if best <= tol:
        return [points[0], points[-1]]
    return simplify(points[:index + 1], tol)[:-1] + simplify(points[index:], tol)


def write_lines(src, dst, tol, smallest):
    data = json.load(open(src, encoding='utf-8'))
    out = bytearray()
    lines = points = 0
    for feature in data['features']:
        g = feature['geometry']
        parts = [g['coordinates']] if g['type'] == 'LineString' else g['coordinates']
        for part in parts:
            xs = [p[0] for p in part]
            ys = [p[1] for p in part]
            if max(xs) - min(xs) < smallest and max(ys) - min(ys) < smallest:
                continue
            line = simplify([(p[0], p[1]) for p in part], tol)
            pts = []
            for lon, lat in line:
                p = (round(lon * 10), round(lat * 10))
                if not pts or pts[-1] != p:
                    pts.append(p)
            if len(pts) < 2:
                continue
            out += struct.pack('<h', len(pts))
            for p in pts:
                out += struct.pack('<hh', *p)
            lines += 1
            points += len(pts)
    out += struct.pack('<h', 0)
    open(dst, 'wb').write(out)
    print(f'{os.path.basename(dst)}: {lines} lines, {points} points, {len(out)} bytes')


def main():
    factbook, ne, zoneinfo, out = sys.argv[1:5]
    zones, countries = read_zones(zoneinfo)
    entries = []
    for path in sorted(glob.glob(os.path.join(factbook, '*', '*.json'))):
        e = country(path, zones, zoneinfo)
        if e:
            entries.append(e)
    write_atlas(entries, out)
    write_cities(zones, countries, entries, zoneinfo, out)
    write_lines(os.path.join(ne, 'ne_110m_coastline.geojson'), os.path.join(out, 'coast.dat'), 0.1, 0.3)
    write_lines(os.path.join(ne, 'ne_110m_admin_0_boundary_lines_land.geojson'),
                os.path.join(out, 'borders.dat'), 0.1, 0.0)


if __name__ == '__main__':
    main()
