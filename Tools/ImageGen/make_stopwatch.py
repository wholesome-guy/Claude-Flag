"""
The upgrade clock's face: the brass case from an AI take (out/extra/stopwatch_2.jpg) with its garbled
dial painted over by a clean one (no hands: the game draws its own). Writes
Assets/Naval/Resources/UI/Stopwatch.png. The dial centre and radius in that image are printed for RunHUD.
"""
import math
import os
import sys
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.join(HERE, "out", "extra", "stopwatch_2.jpg")
DST = os.path.join(HERE, "..", "..", "Assets", "Naval", "Resources", "UI", "Stopwatch.png")
CX, CY, R = 518, 575, 322          # the dial in the source take
BEZEL = 376                        # outer edge of the case
FONT = "C:/Windows/Fonts/georgiab.ttf"

im = Image.open(SRC).convert("RGBA")
W = im.width
# The clean dial, drawn 2x and scaled down for smooth edges.
S = 2
D = Image.new("RGBA", (R * 2 * S, R * 2 * S), (0, 0, 0, 0))
dd = ImageDraw.Draw(D)
c = R * S
# Aged ivory, smoothly darker towards the rim.
import numpy as np
yy, xx = np.mgrid[0:c * 2, 0:c * 2]
d = np.clip(np.hypot(xx - c + 0.5, yy - c + 0.5) / c, 0, 1) ** 2.2
base, rim = np.array([241, 231, 202]), np.array([205, 184, 140])
rgb = base[None, None, :] * (1 - d[..., None]) + rim[None, None, :] * d[..., None]
D = Image.fromarray(np.dstack([rgb, np.full(d.shape, 255)]).astype(np.uint8), "RGBA")
dd = ImageDraw.Draw(D)
ink = (38, 26, 20, 255)
# Minute track: two fine rings and sixty ticks, every fifth long.
for rr, w in ((c * 0.955, 3 * S), (c * 0.86, 2 * S)):
    dd.ellipse([c - rr, c - rr, c + rr, c + rr], outline=ink, width=w)
for t in range(60):
    a = math.radians(t * 6 - 90)
    long = t % 5 == 0
    r0, r1 = c * (0.84 if long else 0.875), c * 0.955
    dd.line([c + math.cos(a) * r0, c + math.sin(a) * r0, c + math.cos(a) * r1, c + math.sin(a) * r1], fill=ink, width=(6 if long else 3) * S // 2 * 2)
# Seconds numerals, stopwatch style: 60 at the top.
font = ImageFont.truetype(FONT, 62 * S // 2 * 2 // 2)
for t in range(12):
    a = math.radians(t * 30 - 90)
    txt = str(60 if t == 0 else t * 5)
    rr = c * 0.70
    x, y = c + math.cos(a) * rr, c + math.sin(a) * rr
    dd.text((x, y), txt, font=font, fill=ink, anchor="mm")
D = D.resize((R * 2, R * 2), Image.LANCZOS)
shade = Image.new("L", D.size, 0)
ImageDraw.Draw(shade).ellipse([0, 0, R * 2 - 1, R * 2 - 1], outline=150, width=16)
shade = shade.filter(ImageFilter.GaussianBlur(10))
dark = Image.new("RGBA", D.size, (40, 22, 10, 255))
mask = Image.new("L", D.size, 0)
ImageDraw.Draw(mask).ellipse([0, 0, R * 2 - 1, R * 2 - 1], fill=255)
D = Image.composite(dark, D, shade)
im.paste(D, (CX - R, CY - R), mask)

# Cut the case and crown out of the dark backdrop.
alpha = Image.new("L", im.size, 0)
ad = ImageDraw.Draw(alpha)
ad.ellipse([CX - BEZEL, CY - BEZEL, CX + BEZEL, CY + BEZEL], fill=255)
lum = im.convert("L").point(lambda v: 255 if v > 30 else 0).filter(ImageFilter.MaxFilter(9)).filter(ImageFilter.MinFilter(9))
crown = Image.new("L", im.size, 0)
ImageDraw.Draw(crown).rectangle([CX - 170, 0, CX + 170, CY - BEZEL + 40], fill=255)
from PIL import ImageChops
alpha = ImageChops.lighter(alpha, ImageChops.multiply(lum, crown)).filter(ImageFilter.GaussianBlur(1.2))
im.putalpha(alpha)

# Square crop around the case; the crown sits above.
half = BEZEL + 12
top = 20
size = max(half * 2, CY + half - top)
box = (CX - size // 2, CY + half - size, CX + size // 2, CY + half)
out = im.crop(box).resize((512, 512), Image.LANCZOS)
os.makedirs(os.path.dirname(DST), exist_ok=True)
out.save(DST)
sc = 512 / size
print("saved", os.path.normpath(DST))
print(f"dial centre uv = ({(CX - box[0]) * sc / 512:.4f}, {(CY - box[1]) * sc / 512:.4f}) from top-left, radius = {R * sc / 512:.4f}")
