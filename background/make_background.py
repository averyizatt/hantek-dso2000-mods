"""Turns a picture into a plot background for plotbg.so.

python make_background.py picture.png plotbg.565 [brightness 0-1, normally 0.35]
Dark pictures work best: the grid, the trace and the text have to stay readable on top."""
import sys
from PIL import Image, ImageOps

def pack(im):   # red and blue are exchanged on this scope
    p = im.convert('RGB').tobytes(); o = bytearray()
    for i in range(0, len(p), 3): r, g, b = p[i:i + 3]; o += ((b >> 3) << 11 | (g >> 2) << 5 | r >> 3).to_bytes(2, 'little')
    return bytes(o)

if __name__ == '__main__':
    if len(sys.argv) not in (3, 4): raise SystemExit(__doc__)
    k = float(sys.argv[3]) if len(sys.argv) == 4 else .35
    im = ImageOps.fit(Image.open(sys.argv[1]).convert('RGB'), (800, 480)).point(lambda v: int(v * k)); open(sys.argv[2], 'wb').write(pack(im)); print('768000 bytes, brightness', k)
