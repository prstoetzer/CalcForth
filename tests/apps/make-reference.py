#!/usr/bin/env python3
"""Make the reference data for tests/apps/check.fs.

Needs the Python sgp4 (2.x) and ephem packages. Writes sample.json and
sample.tle (a few satellites from an AMSAT GP file) and reference.fs (the
values check.fs compares the libraries with). Run from the repository root:

    python3 tests/apps/make-reference.py apps/sattrack/amsat-gp.json
"""
import json, math, sys, os
from sgp4.api import Satrec, WGS72, jday
from sgp4 import exporter
import ephem

HERE = os.path.dirname(os.path.abspath(__file__))
feed = json.load(open(sys.argv[1]))
want = ['ISS', 'SO-50', 'AO-07', 'RS-44', 'QO-100', 'FO-29']
recs = [r for r in feed if r.get('AMSAT_NAME') in want]
nulls = [r for r in feed if not r.get('EPOCH')][:1]
assert len(recs) == len(want)
json.dump(recs + nulls, open(os.path.join(HERE, 'sample.json'), 'w'), indent=4)

def epoch_jd(s):
    date, time = s.split('T'); y, mo, d = map(int, date.split('-')); h, mi, sec = time.split(':')
    jd, fr = jday(y, mo, d, int(h), int(mi), float(sec)); return jd + fr

def satrec(r):
    s = Satrec()
    s.sgp4init(WGS72, 'i', int(r['NORAD_CAT_ID']), epoch_jd(r['EPOCH']) - 2433281.5, r['BSTAR'],
               r['MEAN_MOTION_DOT'] / (1440.0 * 1440.0 / (2 * math.pi)), 0.0, r['ECCENTRICITY'],
               math.radians(r['ARG_OF_PERICENTER']), math.radians(r['INCLINATION']),
               math.radians(r['MEAN_ANOMALY']), r['MEAN_MOTION'] * 2 * math.pi / 1440,
               math.radians(r['RA_OF_ASC_NODE']))
    s.classification = 'U'; s.intldesg = r['OBJECT_ID'][2:4] + r['OBJECT_ID'][5:].replace('-', '')
    s.elnum = r['ELEMENT_SET_NO']; s.revnum = r['REV_AT_EPOCH']
    return s

with open(os.path.join(HERE, 'sample.tle'), 'w') as f:
    for r in recs:
        l1, l2 = exporter.export_tle(satrec(r))
        f.write(r['AMSAT_NAME'] + '\n' + l1 + '\n' + l2 + '\n')

out = []
def fl(x):
    s = repr(float(x))
    return s.upper() if 'e' in s else s + 'E0'
def val(name, x): out.append(f'{fl(x)} FCONSTANT {name}')
def vec(name, t, r, v):   # minutes from the epoch, then position (km) and velocity (km/s)
    out.append(f'CREATE {name} ' + ' '.join(fl(x) + ' F,' for x in (t, *r, *v)))

# dates and sidereal time
jd, fr = jday(2026, 12, 10, 6, 45, 30); val('R-JD1', jd + fr)
def gmst(j):
    t = (j - 2451545) / 36525
    temp = -6.2e-6 * t * t * t + 0.093104 * t * t + (876600.0 * 3600 + 8640184.812866) * t + 67310.54841
    return (temp * math.pi / 180 / 240) % (2 * math.pi)
val('R-GMST1', gmst(jd + fr))

# observer FN31pr, 50 m
lat0, lon0, h0 = 41.729166666666664, -72.70833333333333, 0.05
a = 6378.137; f = 1 / 298.257223563
def observer(j):
    lat = math.radians(lat0); th = gmst(j) + math.radians(lon0)
    c = 1 / math.sqrt(1 + f * (f - 2) * math.sin(lat) ** 2); s_ = (1 - f) ** 2 * c
    return (a * c + h0) * math.cos(lat), (a * s_ + h0) * math.sin(lat), lat, th
def look(r, v, j):
    rc, zc, lat, th = observer(j)
    ox, oy, oz = rc * math.cos(th), rc * math.sin(th), zc
    w = 7.292115e-5
    rx, ry, rz = r[0] - ox, r[1] - oy, r[2] - oz
    vx, vy, vz = v[0] + w * oy, v[1] - w * ox, v[2]
    rng = math.sqrt(rx * rx + ry * ry + rz * rz)
    rate = (rx * vx + ry * vy + rz * vz) / rng
    S = math.sin(lat) * math.cos(th) * rx + math.sin(lat) * math.sin(th) * ry - math.cos(lat) * rz
    E = -math.sin(th) * rx + math.cos(th) * ry
    Z = math.cos(lat) * math.cos(th) * rx + math.cos(lat) * math.sin(th) * ry + math.sin(lat) * rz
    return math.degrees(math.atan2(E, -S)) % 360, math.degrees(math.asin(Z / rng)), rng, rate
def subpoint(r, j):
    x, y, z = r; p = math.hypot(x, y); e2 = f * (2 - f)
    phi = math.atan2(z, p)
    for _ in range(20):
        c = 1 / math.sqrt(1 - e2 * math.sin(phi) ** 2)
        phi = math.atan2(z + a * c * e2 * math.sin(phi), p)
    c = 1 / math.sqrt(1 - e2 * math.sin(phi) ** 2)
    lon = (math.degrees(math.atan2(y, x) - gmst(j)) + 180) % 360 - 180
    return math.degrees(phi), lon, p / math.cos(phi) - a * c

iss = [r for r in recs if r['AMSAT_NAME'] == 'ISS'][0]
s = satrec(iss); ep = epoch_jd(iss['EPOCH'])
val('R-ISS-EPOCH', ep)
for i, t in enumerate([0.0, 1440.0, -720.0, 4320.0]):
    e, r, v = s.sgp4_tsince(t)
    vec(f'ISS-POS{i}', t, r, v)
qo = [r for r in recs if r['AMSAT_NAME'] == 'QO-100'][0]
sq = satrec(qo)
for i, t in enumerate([0.0, 2880.0]):
    e, r, v = sq.sgp4_tsince(t)
    vec(f'QO-POS{i}', t, r, v)
ao7 = [r for r in recs if r['AMSAT_NAME'] == 'AO-07'][0]
sa = satrec(ao7)
e, r, v = sa.sgp4_tsince(10000.0)
vec('AO7-POS0', 10000.0, r, v)

# look angles and the point below, a day after the ISS epoch
j = ep + 1.0
e, r, v = s.sgp4_tsince(1440.0)
az, el, rng, rate = look(r, v, j)
val('R-AZ', az); val('R-EL', el); val('R-RANGE', rng); val('R-RATE', rate)
la, lo, hh = subpoint(r, j)
val('R-LAT', la); val('R-LON', lo); val('R-HEIGHT', hh)

# the next ISS pass from FN31pr after its epoch, by brute force
def el_at(j):
    e, r, v = s.sgp4_tsince((j - ep) * 1440); return look(r, v, j)
def cross(lo, hi, rising):
    for _ in range(50):
        m = (lo + hi) / 2
        if (el_at(m)[1] >= 0) == rising: hi = m
        else: lo = m
    return hi if rising else lo
j = ep; step = 2 / 86400
while el_at(j)[1] >= 0: j += step          # not in a pass at the start
while el_at(j + step)[1] < 0: j += step
aos = cross(j, j + step, True)
j = aos + step
while el_at(j)[1] >= 0: j += step
los = cross(j - step, j, False)
lo_, hi_ = aos, los
for _ in range(200):
    m1 = lo_ + (hi_ - lo_) * 0.382; m2 = lo_ + (hi_ - lo_) * 0.618
    if el_at(m1)[1] < el_at(m2)[1]: lo_ = m1
    else: hi_ = m2
tca = (lo_ + hi_) / 2
val('R-AOS', aos); val('R-LOS', los); val('R-TCA', tca); val('R-MAXEL', el_at(tca)[1])
val('R-AOSAZ', el_at(aos)[0]); val('R-LOSAZ', el_at(los)[0])

# the Sun and the Moon from FN31pr (ephem, apparent topocentric)
obs = ephem.Observer(); obs.lat = str(lat0); obs.lon = str(lon0); obs.elevation = 50
obs.pressure = 0; obs.date = ephem.Date(R := (jd + fr) - 2415020.0)
sun = ephem.Sun(obs); moon = ephem.Moon(obs)
val('R-SUNAZ', math.degrees(sun.az)); val('R-SUNEL', math.degrees(sun.alt))
val('R-MOONAZ', math.degrees(moon.az)); val('R-MOONEL', math.degrees(moon.alt))

# sunlit or in the Earth's shadow: ephem's opinion of the ISS at two times
l1, l2 = exporter.export_tle(s)
es = ephem.readtle('ISS', l1, l2)
found = {}
for k in range(0, 400):
    t = ep + 0.3 + k * 60 / 86400
    obs.date = ephem.Date(t - 2415020.0); es.compute(obs)
    key = 'R-DARK' if es.eclipsed else 'R-LIT'
    # well away from a shadow boundary: same state a minute either side
    ok = True
    for dt in (-90, 90):
        obs.date = ephem.Date(t + dt / 86400 - 2415020.0); es.compute(obs)
        if es.eclipsed != (key == 'R-DARK'): ok = False
    if ok and key not in found: found[key] = t
for k, t in found.items(): val(k, t)

# Maidenhead
def grid(lat, lon, n=6):
    lon += 180; lat += 90; s = ''
    divs = [18, 10, 24, 10, 24]; wlon, wlat = 360.0, 180.0
    for i in range(n // 2):
        wlon /= divs[i]; wlat /= divs[i]
        a_, b_ = int(lon // wlon), int(lat // wlat); lon -= a_ * wlon; lat -= b_ * wlat
        base = ord('0') if i % 2 else (ord('a') if i else ord('A'))
        s += chr(base + a_) + chr(base + b_)
    return s
out.append(f': R-GRID1 S" {grid(-33.86, 151.21)}" ;')
out.append(f': R-GRID2 S" {grid(lat0, lon0, 8)}" ;')


# great-circle distance and bearing between the centres of FN31pr and JO01ab
def centre(g):
    lon = (ord(g[0]) - 65) * 20 + int(g[2]) * 2 + (ord(g[4].lower()) - 97) / 12 + 1 / 24 - 180
    lat = (ord(g[1]) - 65) * 10 + int(g[3]) + (ord(g[5].lower()) - 97) / 24 + 1 / 48 - 90
    return math.radians(lat), math.radians(lon)
(p1, l1_), (p2, l2_) = centre('FN31pr'), centre('JO01ab')
d = 2 * math.asin(math.sqrt(math.sin((p2 - p1) / 2) ** 2 + math.cos(p1) * math.cos(p2) * math.sin((l2_ - l1_) / 2) ** 2))
val('R-GCDIST', d * 6371.0)
val('R-GCBRG', math.degrees(math.atan2(math.sin(l2_ - l1_) * math.cos(p2),
    math.cos(p1) * math.sin(p2) - math.sin(p1) * math.cos(p2) * math.cos(l2_ - l1_))) % 360)
val('R-FOOT400', 6378.135 * math.acos(6378.135 / (6378.135 + 400)))
val('R-DOPP', -145.8e6 * 5 / 299792.458)

# SGP4 on its own, from elements given directly: orbits that exercise every branch
cases = [('MOLNIYA', 2461380.25, 2.00563, 0.7231, 63.4, 210.5, 270.1, 15.7, 1.2e-4),
         ('GPS', 2461380.75, 2.00560, 0.0031, 55.1, 120.2, 40.3, 300.0, 1e-5),
         ('LOWPERI', 2461381.1, 16.05, 0.0006, 51.6, 10.0, 80.0, 30.0, 5e-4),
         ('ECC-LEO', 2461381.3, 13.2, 0.15, 98.0, 45.0, 120.0, 60.0, 2e-5),
         ('LOWINC-GEO', 2461380.0, 1.0027, 0.0003, 0.05, 80.0, 10.0, 200.0, 0.0),
         ('HEO-24H', 2461380.0, 1.0030, 0.25, 28.0, 30.0, 120.0, 10.0, 1e-5)]
times = [37.5, 1440.0, -720.0]
for k, (name, ep_, n, e, i, raan, argp, m, bstar) in enumerate(cases):
    sr = Satrec()
    sr.sgp4init(WGS72, 'i', 1, ep_ - 2433281.5, bstar, 0.0, 0.0, e, math.radians(argp), math.radians(i),
                math.radians(m), n * 2 * math.pi / 1440, math.radians(raan))
    out.append(f'\\ {name}: epoch n e i raan argp m bstar, then for {len(times)} times t x y z vx vy vz')
    out.append(f'CREATE CASE{k} ' + ' '.join(fl(x) + ' F,' for x in (ep_, n, e, i, raan, argp, m, bstar)))
    for t in times:
        err, r, v = sr.sgp4_tsince(t)
        assert err == 0
        out.append('  ' + ' '.join(fl(x) + ' F,' for x in (t, *r, *v)))
out.append(f'{len(cases)} CONSTANT #CASES  {len(times)} CONSTANT #TIMES')
out.append('CREATE CASE-LIST ' + ' '.join(f'CASE{k} ,' for k in range(len(cases))))

open(os.path.join(HERE, 'reference.fs'), 'w').write(
    '\\ reference.fs -- values for check.fs, made by make-reference.py (python sgp4 '
    + __import__('sgp4').__version__ + ', ephem ' + ephem.__version__ + ')\n'
    + '\n'.join(out) + '\n')
print('wrote', len(out), 'reference values; times', found)
