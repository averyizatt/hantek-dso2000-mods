"""Turns a picture into a start-up screen for the Hantek DSO2000, and back.

python make_splash.py picture.png splash.bin     800x480, 16 bits per dot = 768000 bytes, plus a preview .png
python make_splash.py --view splash.bin out.png  shows a splash file (also one read from the scope at 0x200000)

This only makes files on the PC. WRITING ONE TO THE SCOPE HAS NOT BEEN TRIED YET. See docs/FINDINGS.md.
Red and blue are exchanged, as in the scope's screen memory. Hantek's own splash is grey, so that order is a guess for this area."""
import sys
from PIL import Image, ImageOps
W, H = 800, 480

def pack(im):
    o = bytearray()
    p = im.convert('RGB').tobytes()
    for i in range(0, len(p), 3): r, g, b = p[i:i + 3]; o += ((b >> 3) << 11 | (g >> 2) << 5 | r >> 3).to_bytes(2, 'little')
    return bytes(o)

def unpack(d):
    if len(d) < W * H * 2: raise SystemExit('too short for a splash')
    o = bytearray()
    for i in range(0, W * H * 2, 2): v = d[i] | d[i + 1] << 8; o += bytes(((v & 31) * 255 // 31, (v >> 5 & 63) * 255 // 63, (v >> 11) * 255 // 31))
    return Image.frombytes('RGB', (W, H), bytes(o))

if __name__ == '__main__':
    a = sys.argv[1:]
    if len(a) == 3 and a[0] == '--view': unpack(open(a[1], 'rb').read()).save(a[2])
    elif len(a) == 2: d = pack(ImageOps.pad(Image.open(a[0]).convert('RGB'), (W, H))); open(a[1], 'wb').write(d); unpack(d).save(a[1] + '.preview.png'); print(len(d), 'bytes')
    else: raise SystemExit(__doc__)
