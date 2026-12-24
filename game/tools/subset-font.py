#!/usr/bin/env python3
"""Cuts a Noto Sans CJK font (SIL Open Font License) down to the characters the app may need, so it can travel inside the app.
Keeps ASCII, Chinese punctuation, the 5401 everyday characters of Big5 and every character used in the project's own text.
Usage: python3 game/tools/subset-font.py in.otf out.otf. Needs nothing but Python; reads CID-keyed CFF only, which is what Noto CJK is."""
import glob, os, struct, sys

def u16(d, o): return struct.unpack_from('>H', d, o)[0]
def u32(d, o): return struct.unpack_from('>I', d, o)[0]

def index(d, o):
    """a CFF INDEX: its items and where it ends"""
    n = u16(d, o)
    if n == 0: return [], o + 2
    size, base = d[o + 2], o + 3; at = [int.from_bytes(d[base + i * size:base + (i + 1) * size], 'big') for i in range(n + 1)]; data = base + (n + 1) * size - 1
    return [d[data + at[i]:data + at[i + 1]] for i in range(n)], data + at[n]

def make_index(items):
    at = [1]
    for i in items: at.append(at[-1] + len(i))
    size = max(1, (at[-1].bit_length() + 7) // 8)
    return struct.pack('>HB', len(items), size) + b''.join(a.to_bytes(size, 'big') for a in at) + b''.join(items)

def dict_items(d):
    """the entries of a CFF DICT as (operator, numbers, raw bytes)"""
    out, nums, i, start = [], [], 0, 0
    while i < len(d):
        b = d[i]
        if b <= 21:
            op = b; i += 1
            if b == 12: op = 1200 + d[i]; i += 1
            out.append((op, nums, d[start:i])); nums = []; start = i
        elif b == 28: nums.append(struct.unpack_from('>h', d, i + 1)[0]); i += 3
        elif b == 29: nums.append(struct.unpack_from('>i', d, i + 1)[0]); i += 5
        elif b == 30:
            i += 1
            while d[i] & 15 != 15 and d[i] >> 4 != 15: i += 1
            i += 1; nums.append(None)
        elif b <= 246: nums.append(b - 139); i += 1
        elif b <= 250: nums.append((b - 247) * 256 + d[i + 1] + 108); i += 2
        else: nums.append(-(b - 251) * 256 - d[i + 1] - 108); i += 2
    return out

def number(v): return b'\x1d' + struct.pack('>i', v)
def with_offsets(d, new):
    out = b''
    for op, nums, raw in dict_items(d): out += b''.join(number(v) for v in new[op]) + (bytes([12, op - 1200]) if op >= 1200 else bytes([op])) if op in new else raw
    return out

def cut_cff(c, keep):
    names, o = index(c, c[2]); tops, o = index(c, o); strings, o = index(c, o); gsubrs, o = index(c, o)
    top = {op: nums for op, nums, _ in dict_items(tops[0])}; glyphs, _ = index(c, top[17][0]); n = len(glyphs)
    glyphs = [g if i in keep else b'\x0e' for i, g in enumerate(glyphs)] # a glyph that is not kept is empty, the numbering stays
    # charset and FDSelect: copy them whole
    o = top[15][0]; fmt, i, seen = c[o], o + 1, 1
    if fmt == 0: i += 2 * (n - 1)
    else:
        while seen < n: left = c[i + 2] if fmt == 1 else u16(c, i + 2); i += 3 if fmt == 1 else 4; seen += left + 1
    charset = c[o:i]; o = top[1237][0]; fdselect = c[o:o + 1 + n] if c[o] == 0 else c[o:o + 5 + 3 * u16(c, o + 1)]
    fds, _ = index(c, top[1236][0]); privates = []
    for f in fds:
        size, at = {op: nums for op, nums, _ in dict_items(f)}[18]; p = c[at:at + size]; subrs = b''; pd = {op: nums for op, nums, _ in dict_items(p)}
        if 19 in pd: s = at + pd[19][0]; subrs = c[s:index(c, s)[1]]; p = with_offsets(p, {19: [0]}); p = with_offsets(p, {19: [len(p)]})
        privates.append((p, subrs))
    head = c[:c[2]] + make_index(names); rest = make_index(strings) + make_index(gsubrs); chars = make_index(glyphs)
    blank = make_index([with_offsets(tops[0], {15: [0], 17: [0], 1236: [0], 1237: [0]})]); at = len(head) + len(blank) + len(rest)
    pos = {15: [at]}; at += len(charset); pos[1237] = [at]; at += len(fdselect); pos[17] = [at]; at += len(chars); body = b''; new = []
    for (p, s), f in zip(privates, fds): new.append(with_offsets(f, {18: [len(p), at + len(body)]})); body += p + s
    pos[1236] = [at + len(body)]
    return head + make_index([with_offsets(tops[0], pos)]) + rest + charset + fdselect + chars + body + make_index(new)

def read_cmap(d):
    for i in range(u16(d, 2)):
        o = u32(d, 8 + i * 8)
        if u16(d, o) == 12:
            m = {}
            for g in range(u32(d, o + 12)):
                a, b, s = struct.unpack_from('>III', d, o + 16 + g * 12)
                for c in range(a, b + 1): m[c] = s + c - a
            return m
    raise SystemExit('no usable character table')

def wanted():
    w = set(range(0x20, 0x7f)) | {0xa0, 0xb7, 0xd7, 0x2013, 0x2014, 0x2018, 0x2019, 0x201c, 0x201d, 0x2026, 0x2190, 0x2191, 0x2192, 0x2193} | set(range(0x3000, 0x3020)) | set(range(0xff01, 0xff5f)) | set(range(0x3105, 0x312a))
    for a in range(0xa4, 0xc7):
        for b in list(range(0x40, 0x7f)) + list(range(0xa1, 0xff)):
            try: w.add(ord(bytes([a, b]).decode('big5')))
            except (UnicodeDecodeError, TypeError): pass
    root = os.path.join(os.path.dirname(os.path.abspath(__file__)), '../../unity/Assets')
    for f in glob.glob(root + '/Scripts/**/*.cs', recursive=True) + glob.glob(root + '/Resources/*.json'): w |= {ord(c) for c in open(f, encoding='utf-8').read() if ord(c) > 126}
    return w

def main(src, out):
    d = open(src, 'rb').read(); tables = {}
    for i in range(u16(d, 4)): t, _, o, n = struct.unpack_from('>4sIII', d, 12 + i * 16); tables[t] = d[o:o + n]
    full = read_cmap(tables[b'cmap']); w = wanted(); m = {c: full[c] for c in sorted(w) if c in full}; missing = [chr(c) for c in w if c not in full]
    rows = [struct.pack('>III', c, c, g) for c, g in m.items()]; sub = struct.pack('>HHIII', 12, 0, 16 + 12 * len(rows), 0, len(rows)) + b''.join(rows)
    keepers = {t: tables[t] for t in (b'OS/2', b'head', b'hhea', b'hmtx', b'maxp', b'name', b'post') if t in tables}
    keepers[b'cmap'] = struct.pack('>HHHHI', 0, 1, 3, 10, 12) + sub; keepers[b'CFF '] = cut_cff(tables[b'CFF '], set(m.values()) | {0})
    names = sorted(keepers); k = len(names); p = 1 << (k.bit_length() - 1); at = 12 + 16 * k; rec = body = b''
    for t in names:
        b = keepers[t]; b = b[:8] + b'\0\0\0\0' + b[12:] if t == b'head' else b; q = b + b'\0' * (-len(b) % 4)
        rec += struct.pack('>4sIII', t, sum(struct.unpack('>%dI' % (len(q) // 4), q)) & 0xffffffff, at + len(body), len(b)); body += q
    open(out, 'wb').write(b'OTTO' + struct.pack('>HHHH', k, p * 16, p.bit_length() - 1, (k - p) * 16) + rec + body)
    print(f'{out}: {len(m)} characters, {os.path.getsize(out) / 1e6:.1f} MB' + (f', not in the font: {"".join(missing)}' if missing else ''))

main(*sys.argv[1:3])
