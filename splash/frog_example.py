"""Draws the example start-up screen: a frog riding a red scope trace.

python frog_example.py out.png [plain]   plain = without grid and trace, for use behind the plot"""
import math, sys
from PIL import Image, ImageDraw, ImageFilter
S = 3; W, H = 800 * S, 480 * S; RED, DIM = (255, 59, 59), (70, 14, 16)
grid = Image.new('RGB', (W, H), (6, 6, 8)); g = ImageDraw.Draw(grid)
PLAIN = 'plain' in sys.argv[2:]
if PLAIN: grid = Image.new('RGB', (W, H)); g = ImageDraw.Draw(Image.new('RGB', (W, H)))
for i in range(1, 16): g.line((i * 50 * S, 0, i * 50 * S, H), fill=(22, 22, 26), width=S)
for i in range(1, 10): g.line((0, i * 48 * S, W, i * 48 * S), fill=(22, 22, 26), width=S)
ink = Image.new('RGB', (W, H)); d = ImageDraw.Draw(ink)
def y(x):  # flat trace that rises into the frog's back
    t = (x - 400) / 150; return 330 - (34 * math.sin((x) / 13) * math.exp(-((abs(x - 400) - 250) / 60) ** 2) if abs(t) > 1 else 0)
if not PLAIN: d.line([(x * S, y(x) * S) for x in range(0, 262)], fill=RED, width=4 * S, joint='curve'); d.line([(x * S, y(x) * S) for x in range(538, 801)], fill=RED, width=4 * S, joint='curve')
def el(cx, cy, rx, ry, **k): d.ellipse(((cx - rx) * S, (cy - ry) * S, (cx + rx) * S, (cy + ry) * S), **k)
def arc(cx, cy, rx, ry, a, b, w=4): d.arc(((cx - rx) * S, (cy - ry) * S, (cx + rx) * S, (cy + ry) * S), a, b, fill=RED, width=w * S)
for s in (-1, 1): el(400 + s * 104, 300, 46, 36, fill=DIM, outline=RED, width=4 * S)          # back legs
el(400, 262, 118, 78, fill=DIM, outline=RED, width=4 * S)                                       # body and head
for s in (-1, 1):
    el(400 + s * 62, 184, 36, 36, fill=DIM, outline=RED, width=4 * S); el(400 + s * 62, 184, 21, 21, fill=(242, 242, 242)); el(400 + s * 58, 186, 10, 13, fill=(6, 6, 8))
    el(400 + s * 14, 236, 3, 3, fill=RED)
    for k in (-14, 0, 14): el(400 + s * 128 + k, 334, 9, 7, fill=RED)                           # toes
arc(400, 226, 78, 52, 20, 160)
im = Image.composite(ink, grid, ink.convert('L').point(lambda v: 255 if v > 8 else 0)); glow = ink.filter(ImageFilter.GaussianBlur(9 * S))
im = Image.eval(im, lambda v: v); from PIL import ImageChops
ImageChops.add(im, glow.point(lambda v: v // 2)).resize((800, 480), Image.LANCZOS).save(sys.argv[1] if len(sys.argv) > 1 else 'frog.png')
