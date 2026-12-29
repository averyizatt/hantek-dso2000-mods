"""Builds the stealth red theme from YOUR OWN scope's files. No Hantek files are included here.

usage: python build_theme.py FILES OUT
FILES needs these, copied from /dso/app on the scope:  phoenix   res_drawable.bin   drawable/*.ico  (from res/drawable)
Made for software 3.0.1 (250509). It stops if the colour table is not where that version has it."""
import colorsys, glob, gzip, hashlib, os, struct, sys, tarfile

here = os.path.dirname(os.path.abspath(__file__))
sha = lambda b: hashlib.sha256(b).hexdigest()
rd = lambda p: open(p, 'rb').read()
TRACE, TEXT, MATH, ACCENT = (tuple(bytes.fromhex(s)) for s in ('ff3b3b', 'f2f2f2', 'ff9a3b', 'c42222'))
KEEP = {'stop', 'updating', 'folder', 'warning', 'mime_audio', 'mime_image', 'mime_text', 'mime_unknown', 'mime_video', 'powerpng', 'power', 'power_light', 'dir_id', 'file_id'}
FOCUS = ('item_b', 'menuitem_b', 'btn_active', 'btn_focus', 'file_sel_focus', 'keyboard_candidate_hl', 'btn_radio', 'progress')  # green highlights become red so white text stays readable

def recolour(p, highlight):
    r, g, b, a = p
    if max(r, g, b) - min(r, g, b) < 24: return p
    hue, s, v = colorsys.rgb_to_hsv(r / 255, g / 255, b / 255); d = hue * 360
    t = TRACE if 35 <= d < 75 else (ACCENT if highlight else TEXT) if 75 <= d < 165 else ACCENT if 165 <= d < 262 else MATH if 262 <= d < 348 else None
    if t is None: return p
    white = (1 - s) * v
    return tuple(min(255, int(c * v * s + 255 * white)) for c in t) + (a,)

def main(src, out):
    pkg = os.path.join(out, 'theme'); os.makedirs(os.path.join(pkg, 'icons'), exist_ok=True); new, old = {}, {}
    for f in sorted(glob.glob(os.path.join(src, 'drawable', '*.ico'))):
        k = os.path.basename(f)[:-4]; b = rd(f)
        if k in KEEP or b[:4] == b'\x89PNG': continue
        w, h = struct.unpack('<II', b[:8])
        if len(b) != 8 + w * h * 4: print('skipped', k); continue
        memo = {}; hl = k.startswith(FOCUS); px = bytearray()
        for i in range(8, len(b), 4):
            q = b[i:i + 4]
            if q not in memo: memo[q] = bytes(recolour(tuple(q), hl))
            px += memo[q]
        n = b[:8] + bytes(px)
        if n != b: new[k], old[k] = n, b; open(os.path.join(pkg, 'icons', k + '.ico'), 'wb').write(n)
    # the trace colours are a table inside the scope's program
    ph = bytearray(rd(os.path.join(src, 'phoenix'))); pat = bytes.fromhex('0080ffff00ffffff00ff00ffffff00ffff0000ffff00ff'); at = ph.find(pat)
    if ph.count(pat) != 1 or at != 0xbb1f4: raise SystemExit('Colour table not where expected: this is a different software version. Nothing was built.')
    before = sha(ph)
    for o, c in ((36, TRACE), (8, TEXT), (20, MATH)): ph[at + o:at + o + 3] = bytes(c)
    esc = lambda c: ''.join('\\%03o' % x for x in c); text = lambda n, s: open(os.path.join(pkg, n), 'w', newline='\n').write(s)
    text('info', f"OLD={before}\nNEW={sha(ph)}\nP1='{at + 36} {esc(TRACE)}'\nP2='{at + 8} {esc(TEXT)}'\nP3='{at + 20} {esc(MATH)}'\n")
    text('icons.new.sha', ''.join(f'{sha(v)}  {k}.ico\n' for k, v in new.items())); text('icons.old.sha', ''.join(f'{sha(v)}  {k}.ico\n' for k, v in old.items()))
    # the same pictures are packed a second time inside res_drawable.bin
    b0 = rd(os.path.join(src, 'res_drawable.bin')); b1 = bytearray(b0); m = {}
    for k in new:
        if m.setdefault(old[k], new[k]) != new[k]: raise SystemExit('two equal icons got different colours: ' + k)
    places = 0
    for o, n in m.items():
        j = b0.find(o)
        if j < 0: raise SystemExit('an icon is missing from res_drawable.bin')
        while j >= 0: b1[j:j + len(o)] = n; places += 1; j = b0.find(o, j + len(o))
    text('info2', f'BOLD={sha(b0)}\nBNEW={sha(b1)}\n'); open(os.path.join(out, 'res_red.bin.gz'), 'wb').write(gzip.compress(bytes(b1), 9, mtime=0))
    for x in ('theme.sh', 'guard.sh'): open(os.path.join(pkg, x), 'wb').write(rd(os.path.join(here, x)).replace(b'\r\n', b'\n'))
    with tarfile.open(os.path.join(out, 'stealth_red.tar.gz'), 'w:gz', format=tarfile.USTAR_FORMAT) as t: t.add(pkg, 'theme')
    print('icons changed', len(new), '| packed places', places, '| program', sha(ph)[:16], '| packed', sha(b1)[:16])

if __name__ == '__main__':
    if len(sys.argv) != 3: raise SystemExit(__doc__)
    main(sys.argv[1], sys.argv[2])
