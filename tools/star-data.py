#!/usr/bin/env python3
"""Make apps/world/stars.dat for the star chart, from the Yale Bright Star
Catalogue (5th revised edition, Hoffleit and Warren 1991) in the JSON form
of github.com/brettonw/YaleBrightStarCatalog (bsc5-short.json).

    tools/star-data.py bsc5-short.json apps/world/stars.dat

The file, little-endian:
  "STR1"
  u16 n stars, brightest first; each: u16 RA (2^16 to 24 h), s16 Dec
      (hundredths of a degree), u8 magnitude ((V + 2) * 30), u8 colour
      (0 blue-white, 1 white, 2 yellow, 3 orange-red, from the temperature)
  u16 n lines; each: u16 star, u16 star (the constellations' figures below)
  u16 n names; each: u16 star, u8 length, the name
  u16 n constellations; each: u16 RA, s16 Dec (the middle of its bright
      stars), 3 letters
Stars to magnitude 5.0 (J2000 positions)."""
import json, math, struct, sys

LIMIT = 5.0
NAMED = 1.6        # stars this bright are named on the chart

# The figures: stars named by Bayer letter (in the constellation, unless
# given as "Con letter"), joined in order; "|" starts a new line
GREEK = dict(alp='α', bet='β', gam='γ', del_='δ', eps='ε', zet='ζ', eta='η', the='θ', iot='ι',
             kap='κ', lam='λ', mu='μ', nu='ν', xi='ξ', omi='ο', pi='π', rho='ρ', sig='σ',
             tau='τ', ups='υ', phi='φ', chi='χ', psi='ψ', ome='ω')
FIGURES = {
    'UMa': 'alp bet gam del alp | del eps zet eta',
    'UMi': 'alp del eps zet bet gam eta zet',
    'Cas': 'eps del gam alp bet',
    'Cep': 'alp bet gam iot zet alp',
    'Ori': 'alp gam | alp zet | gam del | del eps zet | zet kap | del bet | lam alp | lam gam',
    'CMa': 'bet alp del eps | del eta',
    'CMi': 'alp bet',
    'Gem': 'alp bet | alp eps mu | bet del zet gam',
    'Tau': 'gam del eps | gam the alp | alp zet | eps bet',
    'Aur': 'alp bet the Tau:bet iot alp',
    'Leo': 'alp eta gam zet mu eps | gam del bet the alp',
    'Vir': 'alp gam del eps | gam eta bet',
    'Boo': 'alp rho gam bet del eps alp',
    'CrB': 'the bet alp gam del eps iot',
    'Her': 'eps zet eta pi eps',
    'Lyr': 'alp eps | alp zet | zet bet gam del zet',
    'Cyg': 'alp gam eta bet | del gam eps',
    'Aql': 'gam alp bet | alp del',
    'Sco': 'bet del pi | del sig alp tau eps mu zet eta the iot kap lam',
    'Sgr': 'gam del eps zet phi lam del | phi sig tau zet',
    'Peg': 'alp bet And:alp gam alp',
    'And': 'alp del bet gam',
    'Per': 'gam alp del eps zet | alp bet',
    'Cru': 'alp gam | bet del',
    'Cen': 'alp bet',
    'Ari': 'alp bet gam',
    'Tri': 'alp bet gam alp',
    'Dra': 'gam bet nu xi gam | xi del eps | zet eta the iot alp kap lam',
    'Lib': 'alp bet',
    'Crv': 'gam del bet eps gam',
    'Del': 'alp bet del gam alp | bet eps',
}

def parse_ra(s):   # "05h 14m 32.3s"
    h, m, sec = s.replace('h', '').replace('m', '').replace('s', '').split()
    return (float(h) + float(m) / 60 + float(sec) / 3600) * 15.0

def parse_dec(s):  # "-08° 12′ 06″"
    sign = -1 if s.strip().startswith('-') else 1
    t = s.replace('°', ' ').replace('′', ' ').replace('″', ' ').replace('+', '').replace('-', '').split()
    return sign * (float(t[0]) + float(t[1]) / 60 + float(t[2]) / 3600)

def colour(k):
    k = float(k or 6000)
    return 0 if k >= 10000 else 1 if k >= 7000 else 2 if k >= 5000 else 3

def main(src, dst):
    cat = json.load(open(src, encoding='utf-8'))
    stars = []
    for s in cat:
        v = float(s['V'])
        if v > LIMIT:
            continue
        stars.append(dict(ra=parse_ra(s['RA']), dec=parse_dec(s['Dec']), v=v, k=s.get('K'),
                          b=s.get('B', ''), c=s.get('C', ''), n=s.get('N', '')))
    stars.sort(key=lambda s: s['v'])
    index = {}
    for i, s in enumerate(stars):        # the brightest star with each Bayer letter
        if s['b'] and s['c']:
            index.setdefault((s['c'], s['b'][0]), i)

    def star(con, letter):
        if ':' in letter:
            con, letter = letter.split(':')
        g = GREEK['del_' if letter == 'del' else letter]
        if (con, g) not in index:
            print('no star %s %s: its lines are left out' % (letter, con), file=sys.stderr)
            return None
        return index[(con, g)]

    lines = []
    for con, fig in FIGURES.items():
        for part in fig.split('|'):
            names = part.split()
            for a, b in zip(names, names[1:]):
                i, j = star(con, a), star(con, b)
                if i is not None and j is not None:
                    lines.append((i, j))
    named = [(i, s['n']) for i, s in enumerate(stars) if s['n'] and s['v'] <= NAMED]
    cons = {}
    for s in stars:
        if s['c'] and s['v'] <= 4.5:
            cons.setdefault(s['c'], []).append(s)
    middles = []
    for con, ss in sorted(cons.items()):
        x = sum(math.cos(math.radians(s['dec'])) * math.cos(math.radians(s['ra'])) for s in ss)
        y = sum(math.cos(math.radians(s['dec'])) * math.sin(math.radians(s['ra'])) for s in ss)
        z = sum(math.sin(math.radians(s['dec'])) for s in ss)
        ra = math.degrees(math.atan2(y, x)) % 360
        dec = math.degrees(math.atan2(z, math.hypot(x, y)))
        middles.append((ra, dec, con))

    out = bytearray(b'STR1')
    out += struct.pack('<H', len(stars))
    for s in stars:
        out += struct.pack('<HhBB', int(round(s['ra'] / 360 * 65536)) % 65536, int(round(s['dec'] * 100)),
                           min(255, int(round((s['v'] + 2) * 30))), colour(s['k']))
    out += struct.pack('<H', len(lines))
    for a, b in lines:
        out += struct.pack('<HH', a, b)
    out += struct.pack('<H', len(named))
    for i, n in named:
        n = n.encode('latin-1', 'replace')[:20]
        out += struct.pack('<HB', i, len(n)) + n
    out += struct.pack('<H', len(middles))
    for ra, dec, con in middles:
        out += struct.pack('<Hh', int(round(ra / 360 * 65536)) % 65536, int(round(dec * 100))) + con.encode()[:3].ljust(3)
    open(dst, 'wb').write(out)
    print('%d stars, %d lines, %d names, %d constellations, %d bytes' % (
        len(stars), len(lines), len(named), len(middles), len(out)))

if __name__ == '__main__':
    main(sys.argv[1], sys.argv[2])
