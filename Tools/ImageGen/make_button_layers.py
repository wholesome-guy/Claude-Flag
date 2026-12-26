"""Split the Steampunk pack's button plate into two layers so the game can colour only the inside.

ButtonFrame.png : the plate with its dark face cut out (the brass ring stays untouched).
ButtonFace.png  : a white mask of the face, keeping the face's own shading, for tinting in palette colours.

The face is found by flood-filling from the centre over pixels close to the face's brown, so the mask follows
the face's real shape (including the curved cut-outs by the end caps). The mask is grown by 2 px so it tucks
under the frame and no seam shows.

Run from the project root:  python Tools/ImageGen/make_button_layers.py
"""
from collections import deque

import numpy as np
from PIL import Image

SRC = "Assets/ThirdParty/SteampunkUI/Art/Steampunk_UI_Buttons_4.png"
RECT = (101, 452, 715, 254)  # the uiButton sprite rect (x, y from the bottom, w, h)
OUT = "Assets/Naval/Resources/UI/"

im = Image.open(SRC).convert("RGBA")
x, y, w, h = RECT
plate = np.array(im.crop((x, im.height - y - h, x + w, im.height - y))).astype(np.float32)
rgb = plate[..., :3]

seed = (h // 2, w // 2)
ref = rgb[seed].copy()
lum = rgb.mean(axis=2)
face_like = (np.abs(rgb - ref).max(axis=2) < 26) & (plate[..., 3] > 200)

mask = np.zeros((h, w), bool)
q = deque([seed])
mask[seed] = True
while q:
    cy, cx = q.popleft()
    for ny, nx in ((cy + 1, cx), (cy - 1, cx), (cy, cx + 1), (cy, cx - 1)):
        if 0 <= ny < h and 0 <= nx < w and not mask[ny, nx] and face_like[ny, nx]:
            mask[ny, nx] = True
            q.append((ny, nx))


def dilate(m, n):
    for _ in range(n):
        g = m.copy()
        g[1:] |= m[:-1]; g[:-1] |= m[1:]; g[:, 1:] |= m[:, :-1]; g[:, :-1] |= m[:, 1:]
        m = g
    return m


grown = dilate(mask, 2)

# Face: shading relative to the face's median brightness (1.0 = typical face pixel), so a tint lands as that colour.
med = np.median(lum[mask])
shade = np.clip(lum / med, 0.6, 1.12) / 1.12  # a typical face pixel lands near 0.9; the bevel glint is capped
face = np.zeros((h, w, 4), np.uint8)
face[..., :3] = (shade[..., None] * 255).astype(np.uint8)
face[..., 3] = np.where(grown, 255, 0)
Image.fromarray(face).save(OUT + "ButtonFace.png")

frame = plate.astype(np.uint8).copy()
frame[mask, 3] = 0
Image.fromarray(frame).save(OUT + "ButtonFrame.png")

print(f"face pixels {mask.sum()} of {w * h}, median lum {med:.1f}, saved to {OUT}")
