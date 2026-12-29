"""Draws a name in the red theme, for the start-up screen or behind the trace (800x480).

python wordmark.py "your text" splash.png              text on a scope trace, with a faint grid
python wordmark.py "your text" background.png plain    only the text, for behind the real grid and trace
"""
import math, sys
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont
W, H, S = 800, 480, 3

def font(size):
    for n in ('seguisb.ttf', 'segoeuib.ttf', 'arialbd.ttf', 'DejaVuSans-Bold.ttf'):
        try: return ImageFont.truetype(n, size)
        except OSError: pass
    return ImageFont.load_default(size)

def draw(text, plain):
    im = Image.new('RGB', (W * S, H * S)); ink = Image.new('RGB', im.size); d = ImageDraw.Draw(ink)
    size = 120 * S; f = font(size)
    while d.textlength(text, font=f) > (560 if plain else 600) * S: size -= S; f = font(size)
    y = 145 if plain else 205      # above the middle line, so the trace at rest does not run through the text
    name, dot, end = text.rpartition('.'); x = (W * S - d.textlength(text, font=f)) / 2
    if not dot: name, end = text, ''
    d.text((x, y * S), name, font=f, fill=(245, 245, 247), anchor='lm'); d.text((x + d.textlength(name, font=f), y * S), dot + end, font=f, fill=(255, 48, 48), anchor='lm')
    if plain: return ink.resize((W, H), Image.LANCZOS)
    g = ImageDraw.Draw(im)
    for i in range(1, 16): g.line([(i * 50 * S, 0), (i * 50 * S, H * S)], fill=(24, 24, 27), width=S)
    for i in range(0, 10): g.line([(0, (i * 50 + 15) * S), (W * S, (i * 50 + 15) * S)], fill=(24, 24, 27), width=S)
    def trace(px): u = (px - W / 2) / 120; return 315 - 46 * math.exp(-u * u) * math.cos((px - W / 2) / 13)
    d.line([(px * S / 2, trace(px / 2) * S) for px in range(0, W * 2 + 2)], fill=(255, 48, 48), width=4 * S, joint='curve')
    glow = ink.filter(ImageFilter.GaussianBlur(11 * S)).point(lambda v: int(v * .45))
    return ImageChops.lighter(ImageChops.add(im, glow), ink).resize((W, H), Image.LANCZOS)

if __name__ == '__main__':
    if len(sys.argv) not in (3, 4): raise SystemExit(__doc__)
    draw(sys.argv[1], len(sys.argv) == 4).save(sys.argv[2])
