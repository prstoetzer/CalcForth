#!/usr/bin/env python3
"""Make apps/lib/world.dat, the coastline that apps/lib/worldmap.fs draws.

    python3 tools/world-map.py ne_110m_coastline.geojson apps/lib/world.dat

The input is Natural Earth's 1:110m coastline (public domain):
https://github.com/nvkelso/natural-earth-vector/blob/master/geojson/ne_110m_coastline.geojson

The lines are simplified (Douglas-Peucker, 0.5 degrees, about half a pixel
on the PicoCalc's 320-pixel-wide map) and islands smaller than a degree and
a half are left out. The file is a list of polylines, each a 16-bit point
count followed by that many points, each a longitude and a latitude in
tenths of a degree, all little-endian signed 16-bit numbers; a count of 0
ends the file.
"""
import json
import struct
import sys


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
    left = simplify(points[:index + 1], tol)
    right = simplify(points[index:], tol)
    return left[:-1] + right


def main():
    src, dst = sys.argv[1], sys.argv[2]
    data = json.load(open(src))
    out = bytearray()
    lines = points = 0
    for feature in data['features']:
        geometry = feature['geometry']
        parts = geometry['coordinates']
        if geometry['type'] == 'LineString':
            parts = [parts]
        for part in parts:
            xs = [p[0] for p in part]
            ys = [p[1] for p in part]
            if max(xs) - min(xs) < 1.5 and max(ys) - min(ys) < 1.5:
                continue
            line = simplify([(p[0], p[1]) for p in part], 0.5)
            if len(line) < 2:
                continue
            out += struct.pack('<h', len(line))
            for lon, lat in line:
                out += struct.pack('<hh', round(lon * 10), round(lat * 10))
            lines += 1
            points += len(line)
    out += struct.pack('<h', 0)
    open(dst, 'wb').write(out)
    print(f'{dst}: {lines} lines, {points} points, {len(out)} bytes')


if __name__ == '__main__':
    main()
