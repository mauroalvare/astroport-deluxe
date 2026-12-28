"""Cuts the launcher's fonts down for the web page and packs them as WOFF: python Tools/site/fonts.py

Keeps the letters of the languages these fonts can write (Latin and Cyrillic), and their kerning in the short form
of the old `kern` table: Unbounded's own is 480 KB. Only the standard library is needed.
"""
import struct
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
KEEP = [(0x20, 0x7E), (0xA0, 0x17F), (0x400, 0x45F), (0x490, 0x491), (0x2010, 0x2026), (0x2039, 0x203A), (0x20AC, 0x20AC), (0x2212, 0x2212)]
DROP = {"DSIG", "GDEF", "GPOS", "GSUB", "meta", "STAT", "HVAR", "fpgm", "prep", "cvt ", "gasp"}


def tables(data: bytes) -> dict[str, bytes]:
    count = struct.unpack(">H", data[4:6])[0]
    found = {}
    for i in range(count):
        tag, _, start, size = struct.unpack(">4sIII", data[12 + 16 * i:28 + 16 * i])
        found[tag.decode()] = data[start:start + size]
    return found


def characters(cmap: bytes) -> dict[int, int]:
    """Every character of the font's Unicode table (format 4 or 12) and its glyph."""
    best, found = {}, {}
    for i in range(struct.unpack(">H", cmap[2:4])[0]):
        _, _, at = struct.unpack(">HHI", cmap[4 + 8 * i:12 + 8 * i])
        kind, found = struct.unpack(">H", cmap[at:at + 2])[0], {}
        if kind == 4:
            n = struct.unpack(">H", cmap[at + 6:at + 8])[0] // 2
            row = lambda k, sign="H": struct.unpack(f">{n}{sign}", cmap[at + 14 + k:at + 14 + k + 2 * n])
            ends, starts, deltas, offsets = row(0), row(2 * n + 2), row(4 * n + 2), row(6 * n + 2)
            for s, (end, start, delta, offset) in enumerate(zip(ends, starts, deltas, offsets)):
                for c in range(start, min(end, 0xFFFE) + 1):
                    if offset:
                        where = at + 14 + 6 * n + 2 + 2 * s + offset + 2 * (c - start)
                        glyph = struct.unpack(">H", cmap[where:where + 2])[0]
                        glyph = (glyph + delta) & 0xFFFF if glyph else 0
                    else:
                        glyph = (c + delta) & 0xFFFF
                    if glyph:
                        found[c] = glyph
        elif kind == 12:
            for g in range(struct.unpack(">I", cmap[at + 12:at + 16])[0]):
                start, end, glyph = struct.unpack(">III", cmap[at + 16 + 12 * g:at + 28 + 12 * g])
                found |= {c: glyph + c - start for c in range(start, end + 1)}
        if len(found) > len(best):
            best = found
    return best


def write_cmap(chars: dict[int, int]) -> bytes:
    groups = []
    for c in sorted(chars):
        if groups and c == groups[-1][1] + 1 and chars[c] == groups[-1][2] + c - groups[-1][0]:
            groups[-1][1] = c
        else:
            groups.append([c, c, chars[c]])
    twelve = struct.pack(">HHIII", 12, 0, 16 + 12 * len(groups), 0, len(groups)) + b"".join(struct.pack(">III", *g) for g in groups)
    segments = [(a, b, (g - a) & 0xFFFF) for a, b, g in groups] + [(0xFFFF, 0xFFFF, 1)]
    n = len(segments)
    top = 1
    while top * 2 <= n:
        top *= 2
    pack = lambda values: struct.pack(f">{n}H", *values)
    four = struct.pack(">HHHHHHH", 4, 16 + 8 * n, 0, 2 * n, 2 * top, top.bit_length() - 1, 2 * (n - top))
    four += pack([s[1] for s in segments]) + b"\0\0" + pack([s[0] for s in segments]) + pack([s[2] for s in segments]) + pack([0] * n)
    return struct.pack(">HHHHIHHI", 0, 2, 3, 1, 20, 3, 10, 20 + len(four)) + four + twelve


def kerning(gpos: bytes, glyphs: list[int]) -> bytes:
    """The pairs of these glyphs that the font brings together or apart, as a `kern` table."""
    u16 = lambda at: struct.unpack(">H", gpos[at:at + 2])[0]
    i16 = lambda at: struct.unpack(">h", gpos[at:at + 2])[0]

    def ranges(at: int) -> dict[int, int]:
        """A coverage (glyph: index) or a list of classes (glyph: class): both have the same two shapes but for the first."""
        return {g: u16(at + 4 + 6 * r + 4) + g - u16(at + 4 + 6 * r) for r in range(u16(at + 2)) for g in range(u16(at + 4 + 6 * r), u16(at + 6 + 6 * r) + 1)}

    def coverage(at: int) -> dict[int, int]:
        return {u16(at + 4 + 2 * i): i for i in range(u16(at + 2))} if u16(at) == 1 else ranges(at)

    def classes(at: int) -> dict[int, int]:
        if u16(at) == 1:
            return {u16(at + 2) + i: u16(at + 6 + 2 * i) for i in range(u16(at + 4))}
        return {g: u16(at + 4 + 6 * r + 4) for r in range(u16(at + 2)) for g in range(u16(at + 4 + 6 * r), u16(at + 6 + 6 * r) + 1)}

    features, lookups = u16(6), u16(8)
    wanted = sorted({u16(features + u16(features + 2 + 6 * f + 4) + 4 + 2 * i) for f in range(u16(features)) if gpos[features + 2 + 6 * f:features + 6 + 6 * f] == b"kern"
                     for i in range(u16(features + u16(features + 2 + 6 * f + 4) + 2))})
    pairs, some = {}, set(glyphs)
    for number in wanted:
        lookup = lookups + u16(lookups + 2 + 2 * number)
        done = {}
        for s in range(u16(lookup + 4)):
            at, kind = lookup + u16(lookup + 6 + 2 * s), u16(lookup)
            if kind == 9:
                kind, at = u16(at + 2), at + struct.unpack(">I", gpos[at + 4:at + 8])[0]
            if kind != 2 or not u16(at + 4) & 4:
                continue
            first, second = u16(at + 4), u16(at + 6)
            skip, size = 2 * (first & 3).bit_count(), 2 * (first.bit_count() + second.bit_count())
            covered = coverage(at + u16(at + 2))
            if u16(at) == 1:
                for left in some & covered.keys():
                    row = at + u16(at + 10 + 2 * covered[left])
                    for i in range(u16(row)):
                        where = row + 2 + i * (2 + size)
                        done.setdefault((left, u16(where)), i16(where + 2 + skip))
            else:
                lefts, rights, wide = classes(at + u16(at + 8)), classes(at + u16(at + 10)), u16(at + 14)
                for left in some & covered.keys():
                    for right in some:
                        done.setdefault((left, right), i16(at + 16 + (lefts.get(left, 0) * wide + rights.get(right, 0)) * size + skip))
        for pair, value in done.items():
            pairs[pair] = pairs.get(pair, 0) + value
    # What is less than a hundredth of the letter's size cannot be seen.
    found = sorted((*pair, value) for pair, value in pairs.items() if abs(value) >= 10 and some.issuperset(pair))
    found = found if len(found) < 10900 else sorted(sorted(found, key=lambda p: -abs(p[2]))[:10900])
    top = 1
    while top * 2 <= len(found):
        top *= 2
    body = struct.pack(">HHHH", len(found), 6 * top, top.bit_length() - 1, 6 * (len(found) - top)) + b"".join(struct.pack(">HHh", *p) for p in found)
    return struct.pack(">HHHHH", 0, 1, 0, 6 + len(body), 1) + body


def cut(data: bytes) -> dict[str, bytes]:
    font = tables(data)
    chars = {c: g for c, g in characters(font["cmap"]).items() if any(a <= c <= b for a, b in KEEP)}
    count, wide = struct.unpack(">H", font["maxp"][4:6])[0], struct.unpack(">h", font["head"][50:52])[0]
    loca = struct.unpack(f">{count + 1}{'I' if wide else 'H'}", font["loca"][:(count + 1) * (4 if wide else 2)])
    if not wide:
        loca = [2 * v for v in loca]
    outline = lambda g: font["glyf"][loca[g]:loca[g + 1]]
    keep, todo = set(), [0, *chars.values()]
    while todo:
        glyph = todo.pop()
        if glyph in keep:
            continue
        keep.add(glyph)
        shape = outline(glyph)
        if len(shape) > 10 and struct.unpack(">h", shape[:2])[0] < 0:  # made of other glyphs
            at, more = 10, True
            while more:
                flags, part = struct.unpack(">HH", shape[at:at + 4])
                todo.append(part)
                at += 4 + (4 if flags & 1 else 2) + (2 if flags & 8 else 4 if flags & 0x40 else 8 if flags & 0x80 else 0)
                more = flags & 0x20
    glyf, places = b"", [0]
    for g in range(count):
        shape = outline(g) if g in keep else b""
        glyf += shape + b"\0" * (-len(shape) % 4)
        places.append(len(glyf))
    basic = [g for c, g in chars.items() if c <= 0xFF or 0x410 <= c <= 0x44F or 0x2010 <= c]
    font["kern"] = kerning(font["GPOS"], basic)
    font = {tag: table for tag, table in font.items() if tag not in DROP}
    head = bytearray(font["head"])
    head[8:12] = b"\0\0\0\0"
    head[50:52] = struct.pack(">h", 1)
    post = bytearray(font["post"][:32])
    post[:4] = b"\0\3\0\0"  # without the names of the glyphs
    font |= {"cmap": write_cmap(chars), "glyf": glyf, "loca": struct.pack(f">{count + 1}I", *places), "head": bytes(head), "post": bytes(post)}
    return dict(sorted(font.items()))


def checksum(table: bytes) -> int:
    table += b"\0" * (-len(table) % 4)
    return sum(struct.unpack(f">{len(table) // 4}I", table)) & 0xFFFFFFFF


def woff(font: dict[str, bytes]) -> bytes:
    rows, body, at = b"", b"", 44 + 20 * len(font)
    for tag, table in font.items():
        packed = zlib.compress(table, 9)
        if len(packed) >= len(table):
            packed = table
        rows += struct.pack(">4sIIII", tag.encode(), at + len(body), len(packed), len(table), checksum(table))
        body += packed + b"\0" * (-len(packed) % 4)
    plain = 12 + 16 * len(font) + sum(len(t) + -len(t) % 4 for t in font.values())
    return struct.pack(">4sIIHHIHHIIIII", b"wOFF", 0x00010000, at + len(body), len(font), 0, plain, 1, 0, 0, 0, 0, 0, 0) + rows + body


if __name__ == "__main__":
    out = ROOT / "site/fonts"
    out.mkdir(parents=True, exist_ok=True)
    for name in ("Unbounded-700", "Manrope-500", "Manrope-700"):
        made = woff(cut((ROOT / f"Launcher/Assets/Fonts/{name}.ttf").read_bytes()))
        (out / f"{name}.woff").write_bytes(made)
        print(name, len(made))
    for name in ("Unbounded", "Manrope"):
        (out / f"OFL-{name}.txt").write_bytes((ROOT / f"Launcher/Assets/Fonts/OFL-{name}.txt").read_bytes())
