#!/usr/bin/env python3
"""Makes one static TrueType font out of a variable one with a single wght axis.

    instance_font.py Manrope.ttf 600 "Astroport Manrope" Manrope-600.ttf

Only the standard library is needed. Outlines and advances are moved with gvar
(phantom points included); the variation tables are dropped. The family gets a
name of its own because the OFL reserves nothing here but two fonts with the
same name and different weights confuse font matching.
"""
import struct
import sys


def u16(b, o): return struct.unpack_from(">H", b, o)[0]
def s16(b, o): return struct.unpack_from(">h", b, o)[0]
def u32(b, o): return struct.unpack_from(">I", b, o)[0]


def read_tables(data):
    count = u16(data, 4)
    tables = {}
    for i in range(count):
        tag, _, offset, length = struct.unpack_from(">4sIII", data, 12 + 16 * i)
        tables[tag.decode()] = data[offset:offset + length]
    return tables


def normalized(tables, weight):
    fvar = tables["fvar"]
    axes = u16(fvar, 4)
    if u16(fvar, 8) != 1 or fvar[axes:axes + 4] != b"wght":
        raise SystemExit("only fonts with a single wght axis")
    low, default, high = (v / 65536 for v in struct.unpack_from(">iii", fvar, axes + 4))
    weight = max(low, min(high, weight))
    if weight < default:
        value = (weight - default) / (default - low)
    elif weight > default:
        value = (weight - default) / (high - default)
    else:
        value = 0.0
    avar = tables.get("avar")
    if avar:
        pairs = u16(avar, 8)
        points = [(s16(avar, 10 + 4 * i) / 16384, s16(avar, 12 + 4 * i) / 16384) for i in range(pairs)]
        for (x0, y0), (x1, y1) in zip(points, points[1:]):
            if x0 <= value <= x1:
                value = y0 if x1 == x0 else y0 + (value - x0) * (y1 - y0) / (x1 - x0)
                break
    return value


def scalar(value, peak, start, end):
    if peak == 0: return 1.0
    if value == peak: return 1.0
    if value <= start or value >= end: return 0.0
    return (value - start) / (peak - start) if value < peak else (end - value) / (end - peak)


def packed_points(b, o):
    count = b[o]; o += 1
    if count & 0x80:
        count = (count & 0x7F) << 8 | b[o]; o += 1
    if count == 0: return None, o
    points, last = [], 0
    while len(points) < count:
        control = b[o]; o += 1
        for _ in range((control & 0x7F) + 1):
            if control & 0x80: last += u16(b, o); o += 2
            else: last += b[o]; o += 1
            points.append(last)
    return points, o


def packed_deltas(b, o, count):
    out = []
    while len(out) < count:
        control = b[o]; o += 1
        run = (control & 0x3F) + 1
        if control & 0x80: out += [0] * run
        elif control & 0x40:
            out += [s16(b, o + 2 * i) for i in range(run)]; o += 2 * run
        else:
            out += [struct.unpack_from(">b", b, o + i)[0] for i in range(run)]; o += run
    return out[:count], o


def interpolate(deltas, coords, ends):
    """IUP: points without a delta follow their neighbours on the contour."""
    start = 0
    for end in ends:
        touched = [i for i in range(start, end + 1) if deltas[i] is not None]
        if not touched:
            for i in range(start, end + 1): deltas[i] = 0.0
        else:
            size = end - start + 1
            for n, first in enumerate(touched):
                second = touched[(n + 1) % len(touched)]
                i = first
                while True:
                    i = start + (i - start + 1) % size
                    if i == second: break
                    a, b = coords[first], coords[second]
                    da, db = deltas[first], deltas[second]
                    if a > b: a, b, da, db = b, a, db, da
                    x = coords[i]
                    if a == b: deltas[i] = da if da == db else 0.0
                    elif x <= a: deltas[i] = da
                    elif x >= b: deltas[i] = db
                    else: deltas[i] = da + (x - a) * (db - da) / (b - a)
        start = end + 1
    return deltas


def glyph_deltas(gvar, glyph, value, coords, ends):
    """(dx, dy) for every point plus the four phantom points."""
    count = len(coords)
    total = [[0.0] * count, [0.0] * count]
    flags = u16(gvar, 14)
    base = u32(gvar, 16)
    if flags & 1: a, b = u32(gvar, 20 + 4 * glyph), u32(gvar, 24 + 4 * glyph)
    else: a, b = 2 * u16(gvar, 20 + 2 * glyph), 2 * u16(gvar, 22 + 2 * glyph)
    if a == b: return total
    data = gvar[base + a:base + b]
    shared_offset = u32(gvar, 8)
    tuples = u16(data, 0)
    body = u16(data, 2)
    shared = None
    if tuples & 0x8000: shared, body = packed_points(data, body)
    head = 4
    for _ in range(tuples & 0x0FFF):
        size, index = u16(data, head), u16(data, head + 2); head += 4
        if index & 0x8000: peak = s16(data, head) / 16384; head += 2
        else: peak = s16(gvar, shared_offset + 2 * (index & 0x0FFF)) / 16384
        start, end = min(peak, 0.0), max(peak, 0.0)
        if index & 0x4000:
            start, end = s16(data, head) / 16384, s16(data, head + 2) / 16384; head += 4
        factor = scalar(value, peak, start, end)
        at = body
        body += size
        if factor == 0: continue
        points = shared
        if index & 0x2000: points, at = packed_points(data, at)
        n = count if points is None else len(points)
        xs, at = packed_deltas(data, at, n)
        ys, at = packed_deltas(data, at, n)
        for axis, values in ((0, xs), (1, ys)):
            if points is None: deltas = [float(v) for v in values]
            else:
                deltas = [None] * count
                for p, v in zip(points, values):
                    if p < count: deltas[p] = float(v)
                real = count - 4
                tail = [0.0 if d is None else d for d in deltas[real:]]
                if ends is None: head_part = [0.0 if d is None else d for d in deltas[:real]]
                else: head_part = interpolate(deltas[:real], [c[axis] for c in coords[:real]], ends)
                deltas = head_part + tail
            row = total[axis]
            for i, d in enumerate(deltas): row[i] += factor * d
    return total


def rounded(v): return int(v + 0.5) if v >= 0 else -int(-v + 0.5)


def simple_glyph(data):
    contours = s16(data, 0)
    ends = [u16(data, 10 + 2 * i) for i in range(contours)]
    o = 10 + 2 * contours
    hints = u16(data, o); o += 2 + hints
    n = ends[-1] + 1 if ends else 0
    flags = []
    while len(flags) < n:
        f = data[o]; o += 1
        flags.append(f)
        if f & 8:
            flags += [f] * data[o]; o += 1
    axes = []
    for short, same in ((2, 16), (4, 32)):
        value, row = 0, []
        for f in flags:
            if f & short:
                value += data[o] if f & same else -data[o]; o += 1
            elif not f & same:
                value += s16(data, o); o += 2
            row.append(value)
        axes.append(row)
    return ends, flags, list(zip(*axes)) if n else []


def write_simple(ends, flags, points):
    xs, ys = [p[0] for p in points], [p[1] for p in points]
    out = struct.pack(">hhhhh", len(ends), min(xs), min(ys), max(xs), max(ys))
    out += b"".join(struct.pack(">H", e) for e in ends) + struct.pack(">H", 0)
    new, xb, yb, px, py = bytearray(), b"", b"", 0, 0
    for f, (x, y) in zip(flags, points):
        flag = f & 0x41
        for delta, short, same in ((x - px, 2, 16), (y - py, 4, 32)):
            if delta == 0: flag |= same; piece = b""
            elif -255 <= delta <= 255:
                flag |= short | (same if delta > 0 else 0); piece = bytes([abs(delta)])
            else: piece = struct.pack(">h", delta)
            if short == 2: xb += piece
            else: yb += piece
        new.append(flag)
        px, py = x, y
    return out + bytes(new) + xb + yb


def composite_parts(data):
    o, parts = 10, []
    while True:
        flags, glyph = u16(data, o), u16(data, o + 2)
        start = o; o += 4
        if flags & 1: args = (s16(data, o), s16(data, o + 2)); o += 4
        else: args = struct.unpack_from(">bb", data, o); o += 2
        size = 2 if flags & 8 else 4 if flags & 0x40 else 8 if flags & 0x80 else 0
        scale = data[o:o + size]; o += size
        parts.append([flags, glyph, args, scale])
        if not flags & 0x20: return parts


def instance(data, weight, family):
    t = read_tables(data)
    value = normalized(t, weight)
    glyphs = u16(t["maxp"], 4)
    long_loca = s16(t["head"], 50) == 1
    loca = [u32(t["loca"], 4 * i) if long_loca else 2 * u16(t["loca"], 2 * i) for i in range(glyphs + 1)]
    metrics = u16(t["hhea"], 34)
    hmtx = t["hmtx"]
    advance = [u16(hmtx, 4 * min(i, metrics - 1)) for i in range(glyphs)]
    bearing = [s16(hmtx, 4 * i + 2) if i < metrics else s16(hmtx, 4 * metrics + 2 * (i - metrics)) for i in range(glyphs)]
    out, boxes = [], [None] * glyphs
    for g in range(glyphs):
        raw = t["glyf"][loca[g]:loca[g + 1]]
        parts = ends = None
        if not raw: points, xmin = [], 0
        elif s16(raw, 0) >= 0:
            ends, flags, points = simple_glyph(raw); xmin = s16(raw, 2)
        else:
            parts = composite_parts(raw); points = [p[2] for p in parts]; xmin = s16(raw, 2)
        phantom = [(xmin - bearing[g], 0), (xmin - bearing[g] + advance[g], 0), (0, 0), (0, 0)]
        dx, dy = glyph_deltas(t["gvar"], g, value, list(points) + phantom, ends)
        n = len(points)
        advance[g] = max(0, rounded(phantom[1][0] + dx[n + 1]) - rounded(phantom[0][0] + dx[n]))
        origin = rounded(phantom[0][0] + dx[n])
        moved = [(rounded(p[0] + dx[i]), rounded(p[1] + dy[i])) for i, p in enumerate(points)]
        if not raw: out.append(b"")
        elif parts is None:
            moved = [(x - origin, y) for x, y in moved]
            out.append(write_simple(ends, flags, moved) if moved else raw)
            boxes[g] = (min(p[0] for p in moved), min(p[1] for p in moved), max(p[0] for p in moved), max(p[1] for p in moved))
        else:
            body = b""
            for i, (flags, glyph, args, scale) in enumerate(parts):
                flags &= ~0x0100                       # no instructions follow
                if flags & 2: args = moved[i]
                flags |= 1
                body += struct.pack(">HHhh", flags, glyph, args[0], args[1]) + scale
            out.append((parts, moved, body))
    def box(g):                                         # composites: from their parts
        if boxes[g] is None and isinstance(out[g], tuple):
            parts, moved, _ = out[g]
            found = []
            for (flags, glyph, _, scale), (x, y) in zip(parts, moved):
                b = box(glyph)
                if b is None: continue
                a, bb, c, d = 1.0, 0.0, 0.0, 1.0
                if len(scale) == 2: a = d = s16(scale, 0) / 16384
                elif len(scale) == 4: a, d = s16(scale, 0) / 16384, s16(scale, 2) / 16384
                elif len(scale) == 8: a, bb, c, d = (s16(scale, 2 * k) / 16384 for k in range(4))
                corners = [(b[i], b[j]) for i in (0, 2) for j in (1, 3)]
                xs = [a * px + c * py + x for px, py in corners]
                ys = [bb * px + d * py + y for px, py in corners]
                found.append((min(xs), min(ys), max(xs), max(ys)))
            boxes[g] = tuple(rounded(f(v)) for f, v in zip((min, min, max, max), zip(*found))) if found else (0, 0, 0, 0)
        return boxes[g]
    glyf, offsets = bytearray(), [0]
    for g in range(glyphs):
        b = box(g)
        item = out[g]
        if isinstance(item, tuple): item = struct.pack(">hhhhh", -1, *b) + item[2]
        glyf += item + b"\0" * (-len(item) % 4)
        offsets.append(len(glyf))
        bearing[g] = b[0] if b else 0
    real = [b for b in boxes if b]
    head = bytearray(t["head"])
    struct.pack_into(">hhhh", head, 36, min(b[0] for b in real), min(b[1] for b in real), max(b[2] for b in real), max(b[3] for b in real))
    struct.pack_into(">H", head, 44, 0)                 # macStyle: regular
    struct.pack_into(">h", head, 50, 1)
    struct.pack_into(">I", head, 8, 0)
    hhea = bytearray(t["hhea"])
    struct.pack_into(">H", hhea, 10, max(advance))
    struct.pack_into(">H", hhea, 34, glyphs)
    os2 = bytearray(t["OS/2"])
    struct.pack_into(">H", os2, 4, int(weight))
    struct.pack_into(">H", os2, 62, (u16(os2, 62) & ~0x61) | 0x40)
    maxp = bytearray(t["maxp"])
    struct.pack_into(">H", maxp, 26, 0)                 # no glyph instructions left
    names = {1: family, 2: "Regular", 4: f"{family} {int(weight)}", 6: f"{family} {int(weight)}".replace(" ", "")}
    old, storage = t["name"], u16(t["name"], 4)
    for i in range(u16(old, 2)):
        p, _, l, n, size, o = struct.unpack_from(">6H", old, 6 + 12 * i)
        if p == 3 and l == 0x409 and n in (0, 5, 13, 14):
            names.setdefault(n, old[storage + o:storage + o + size].decode("utf-16-be"))
    records, text = b"", b""
    for n in sorted(names):
        s = names[n].encode("utf-16-be")
        records += struct.pack(">6H", 3, 1, 0x409, n, len(s), len(text)); text += s
    name = struct.pack(">3H", 0, len(names), 6 + len(records)) + records + text
    keep = {k: t[k] for k in ("cmap", "post", "GDEF", "GPOS", "GSUB", "gasp") if k in t}
    keep.update({"head": bytes(head), "hhea": bytes(hhea), "OS/2": bytes(os2), "maxp": bytes(maxp), "name": name,
                 "glyf": bytes(glyf), "loca": b"".join(struct.pack(">I", o) for o in offsets),
                 "hmtx": b"".join(struct.pack(">Hh", a, b) for a, b in zip(advance, bearing))})
    return write_font(keep)


def checksum(b):
    b += b"\0" * (-len(b) % 4)
    return sum(struct.unpack(f">{len(b) // 4}I", b)) & 0xFFFFFFFF


def write_font(tables):
    tags = sorted(tables)
    power = 1
    while power * 2 <= len(tags): power *= 2
    header = struct.pack(">IHHHH", 0x00010000, len(tags), power * 16, power.bit_length() - 1, (len(tags) - power) * 16)
    offset, directory, body = 12 + 16 * len(tags), b"", b""
    where = 0
    for tag in tags:
        b = tables[tag]
        if tag == "head": where = offset
        directory += struct.pack(">4sIII", tag.encode(), checksum(b), offset, len(b))
        padded = b + b"\0" * (-len(b) % 4)
        body += padded; offset += len(padded)
    font = bytearray(header + directory + body)
    struct.pack_into(">I", font, where + 8, (0xB1B0AFBA - checksum(bytes(font))) & 0xFFFFFFFF)
    return bytes(font)


if __name__ == "__main__":
    source, weight, family, target = sys.argv[1:5]
    with open(source, "rb") as f: font = instance(f.read(), float(weight), family)
    with open(target, "wb") as f: f.write(font)
    print(target, len(font))
