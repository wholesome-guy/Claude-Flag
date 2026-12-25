"""
Procedural, tileable textures for the realistic art style (no downloads, no photos):
hull planking, deck planking, sail canvas, wrought iron and rope, each as an albedo and a
normal map. Runs in Blender's own Python (it has numpy):

  blender --background --factory-startup --python Tools/Blender/realistic_textures.py -- <out dir>

Albedos are kept fairly neutral in hue so a ship's own colour can tint them in Unity.
"""
import os
import sys

import bpy
import numpy as np

OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "."
os.makedirs(OUT, exist_ok=True)
rng = np.random.default_rng(1729)


# ---------------------------------------------------------------- tileable noise

def value_noise(h, w, cells_y, cells_x, seed):
    """Smooth tileable value noise: a random lattice, wrapped, upsampled with a smoothstep."""
    r = np.random.default_rng(seed).random((cells_y, cells_x))
    y = np.linspace(0, cells_y, h, endpoint=False)
    x = np.linspace(0, cells_x, w, endpoint=False)
    y0 = np.floor(y).astype(int); x0 = np.floor(x).astype(int)
    fy = y - y0; fx = x - x0
    fy = fy * fy * (3 - 2 * fy); fx = fx * fx * (3 - 2 * fx)
    y1 = (y0 + 1) % cells_y; x1 = (x0 + 1) % cells_x
    a = r[y0][:, x0]; b = r[y0][:, x1]; c = r[y1][:, x0]; d = r[y1][:, x1]
    fx = fx[None, :]; fy = fy[:, None]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def fbm(h, w, cy, cx, octaves, seed, gain=0.5):
    total = np.zeros((h, w)); amp = 1.0; norm = 0.0
    for o in range(octaves):
        total += amp * value_noise(h, w, cy * 2 ** o, cx * 2 ** o, seed + o * 31)
        norm += amp; amp *= gain
    return total / norm


def normal_from_height(hgt, strength):
    """Tangent-space normal map (OpenGL / Unity convention: green up) from a height field."""
    dx = (np.roll(hgt, -1, axis=1) - np.roll(hgt, 1, axis=1)) * 0.5
    dy = (np.roll(hgt, -1, axis=0) - np.roll(hgt, 1, axis=0)) * 0.5
    nx = -dx * strength; ny = -dy * strength; nz = np.ones_like(hgt)
    l = np.sqrt(nx * nx + ny * ny + nz * nz)
    return np.stack([nx / l * 0.5 + 0.5, ny / l * 0.5 + 0.5, nz / l * 0.5 + 0.5], axis=-1)


def save(name, rgb, linear=False):
    """rgb: (h, w, 3) floats 0..1, row 0 at the top. Saved as PNG."""
    h, w, _ = rgb.shape
    img = bpy.data.images.new(name, w, h, alpha=False, float_buffer=False)
    img.colorspace_settings.name = "Non-Color" if linear else "sRGB"
    px = np.ones((h, w, 4), dtype=np.float32)
    px[:, :, :3] = np.clip(rgb[::-1], 0, 1)   # Blender's rows start at the bottom
    img.pixels.foreach_set(px.ravel())
    path = os.path.join(OUT, name + ".png")
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    print("TEXTURE", path)


def lerp(a, b, t):
    return a + (b - a) * t


# ---------------------------------------------------------------- planks

def planks(name, w, h, rows, plank_len_px, base, dark, seams, tar, wear, seed):
    """Horizontal planks running along U, `rows` per tile, butt joints staggered plank to plank."""
    r = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:h, 0:w]
    row_h = h / rows
    row = (yy / row_h).astype(int)
    v_in = (yy % row_h) / row_h                         # 0..1 across a plank
    offsets = r.random(rows) * plank_len_px
    u = (xx + offsets[row]) % w
    seg = (u / plank_len_px).astype(int)
    u_in = (u % plank_len_px) / plank_len_px            # 0..1 along a plank

    # Each plank has its own tone and its own grain.
    tone = r.random((rows, int(np.ceil(w / plank_len_px)) + 2))
    t = tone[row, seg]
    # Straight grain: noise stretched hard along the plank, gently warped, never closing into loops.
    warp = fbm(h, w, rows * 2, 3, 3, seed + 7)
    lines = fbm(h, w, rows * 26, 2, 3, seed + 13)
    rings = np.sin((v_in * 7 + warp * 2.5 + lines * 3 + t * 9) * np.pi * 2) * 0.5 + 0.5
    rings = rings ** 3                                  # thin dark latewood lines
    fine = fbm(h, w, rows * 40, 24, 3, seed + 11)
    grain = 1 - (0.5 * rings + 0.5 * (1 - fine))

    col = lerp(np.array(dark), np.array(base), (0.55 + 0.45 * t)[..., None])
    col = col * (0.78 + 0.32 * grain)[..., None]
    # Weathering: blotches of grey and darker water stains.
    blot = fbm(h, w, 4, 8, 4, seed + 23)
    col = lerp(col, col.mean(axis=-1, keepdims=True) * 1.08, (np.clip(blot - 0.45, 0, 1) * wear)[..., None])
    stain = fbm(h, w, 3, 3, 3, seed + 41)
    col *= (1 - 0.25 * np.clip(stain - 0.55, 0, 1) * 3)[..., None]

    # Caulked seams between rows and butt joints with treenails.
    seam = np.clip(1 - np.minimum(v_in, 1 - v_in) * row_h / seams, 0, 1) ** 2
    butt = np.clip(1 - np.minimum(u_in, 1 - u_in) * plank_len_px / (seams * 0.8), 0, 1) ** 2
    joint = np.maximum(seam, butt)
    col = lerp(col, np.array(tar), joint[..., None])
    nail = np.zeros((h, w))
    for vc in (0.28, 0.72):
        for uc in (0.04, 0.96):
            d = np.sqrt(((u_in - uc) * plank_len_px) ** 2 + ((v_in - vc) * row_h) ** 2)
            nail = np.maximum(nail, np.clip(1 - d / (row_h * 0.06), 0, 1))
    col = lerp(col, col * 0.45, nail[..., None])

    height = 1 - joint * 0.9 - nail * 0.3 + grain * 0.12 + (t * 0.08)
    save(name + "_albedo", col)
    save(name + "_normal", normal_from_height(height, 6.0), linear=True)


# ---------------------------------------------------------------- canvas

def canvas(name, w, h, seed):
    yy, xx = np.mgrid[0:h, 0:w]
    # Plain weave: alternating over/under threads.
    weave = (np.sin(xx * np.pi * 2 / 4) * np.sin(yy * np.pi * 2 / 4)) * 0.5 + 0.5
    slub = fbm(h, w, 64, 8, 3, seed) * 0.6 + fbm(h, w, 8, 64, 3, seed + 5) * 0.4
    base = np.array([0.86, 0.82, 0.72])
    col = base * (0.9 + 0.12 * weave + 0.1 * (slub - 0.5))[..., None]
    # Vertical cloth panels with sewn seams every 1/8 of the tile.
    panel = 8
    px = (xx % (w / panel)) / (w / panel)
    seam = np.clip(1 - np.minimum(px, 1 - px) * (w / panel) / 3.0, 0, 1)
    stitch = (np.sin(yy * np.pi * 2 / 6) > 0.3) * np.clip(1 - np.abs(px - 0.03) * (w / panel) / 1.2, 0, 1)
    tone = np.random.default_rng(seed).random(panel)[(xx / (w / panel)).astype(int) % panel]
    col *= (0.96 + 0.06 * tone)[..., None]
    col = lerp(col, col * 0.78, seam[..., None] * 0.6)
    col = lerp(col, col * 0.7, stitch[..., None] * 0.5)
    # Weather: grime soaking up from the foot, salt-grey patches.
    grime = fbm(h, w, 3, 6, 4, seed + 9)
    foot = (yy / h) ** 3
    col *= (1 - 0.22 * np.clip(grime * 1.4 - 0.4, 0, 1) - 0.18 * foot)[..., None]
    height = weave * 0.4 + slub * 0.3 - seam * 0.6 - stitch * 0.3
    save(name + "_albedo", col)
    save(name + "_normal", normal_from_height(height, 2.5), linear=True)


# ---------------------------------------------------------------- iron

def iron(name, w, h, seed):
    n = fbm(h, w, 8, 8, 5, seed)
    pits = fbm(h, w, 48, 48, 2, seed + 3)
    rust = np.clip(fbm(h, w, 5, 5, 4, seed + 7) * 1.6 - 0.75, 0, 1)
    base = np.array([0.16, 0.16, 0.17]) * (0.8 + 0.4 * n)[..., None]
    rusty = np.array([0.34, 0.17, 0.08]) * (0.7 + 0.5 * pits)[..., None]
    col = lerp(base, rusty, rust[..., None])
    height = n * 0.5 - np.clip(pits - 0.6, 0, 1) * 1.5 + rust * 0.3
    save(name + "_albedo", col)
    save(name + "_normal", normal_from_height(height, 5.0), linear=True)


# ---------------------------------------------------------------- rope

def rope(name, w, h, seed):
    """Laid rope along U (the line renderer's length): diagonal strands."""
    yy, xx = np.mgrid[0:h, 0:w]
    strands = np.sin((xx / w * 6 + yy / h) * np.pi * 2) * 0.5 + 0.5
    fibre = fbm(h, w, 16, 64, 3, seed)
    col = np.array([0.42, 0.33, 0.21]) * (0.6 + 0.35 * strands + 0.2 * fibre)[..., None]
    edge = np.abs(yy / h - 0.5) * 2
    col *= (1 - 0.45 * edge ** 2)[..., None]
    save(name + "_albedo", col)


planks("hull_planks", 1024, 1024, rows=8, plank_len_px=640, base=(0.50, 0.40, 0.29), dark=(0.30, 0.22, 0.15),
       seams=2.2, tar=(0.07, 0.055, 0.04), wear=0.5, seed=11)
planks("deck_planks", 1024, 1024, rows=10, plank_len_px=900, base=(0.72, 0.62, 0.47), dark=(0.52, 0.43, 0.32),
       seams=1.6, tar=(0.1, 0.08, 0.06), wear=0.9, seed=23)
planks("trim_wood", 512, 512, rows=2, plank_len_px=512, base=(0.62, 0.5, 0.34), dark=(0.42, 0.32, 0.21),
       seams=1.0, tar=(0.2, 0.15, 0.1), wear=0.3, seed=37)
canvas("sail_canvas", 1024, 1024, seed=5)
iron("iron", 512, 512, seed=3)
rope("rope", 256, 64, seed=9)
print("DONE")
