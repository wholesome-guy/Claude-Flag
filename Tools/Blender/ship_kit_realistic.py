"""
The realistic ship kit: the same part names, origins and sizes as ship_kit.py (so ShipBuilder
places them the same way), modelled with real proportions and more detail, and UV-mapped for the
procedural wood, iron and canvas textures (see realistic_textures.py). Figureheads, emblems and the
ram are shared with the toon kit; they carry each navy's identity.

  blender --background --factory-startup --python Tools/Blender/ship_kit_realistic.py -- <out.fbx>

UVs: each part is mapped as if it were at its usual size in the game (a castle is a unit box
scaled to about 8 x 3 x 6 m), so planks come out the same width everywhere: 1 UV = TILE metres.
"""
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit_common import *  # noqa: E402,F401,F403
from kit_common import B, PIECES  # noqa: E402
import ship_kit as toon  # noqa: E402

TILE = 2.5   # metres of texture per UV unit (hull planks are ~0.31 m wide)


# ---------------------------------------------------------------- UVs

def uv_map(o, typical=(1, 1, 1), grain_up=False):
    """Cube-project UVs as if the piece were scaled to `typical` (Unity x, y, z) in the game.
    grain_up turns the texture so wood grain runs along the piece's height (masts)."""
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active = o
    sx, sy, sz = typical
    s = (sx, sz, sy)                       # Unity (x, y, z) -> Blender (x, z-up)
    o.scale = s
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.cube_project(cube_size=TILE, correct_aspect=True, clip_to_bounds=False, scale_to_bounds=False)
    if grain_up:
        bpy.ops.uv.select_all(action="SELECT")
        bpy.ops.transform.rotate(value=math.pi / 2, orient_axis="Z")
    bpy.ops.object.mode_set(mode="OBJECT")
    o.scale = (1 / s[0], 1 / s[1], 1 / s[2])
    bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)


def turned(points, material, verts=20):
    """A lathe-turned part around the Unity Y axis: points are (radius, y) from bottom to top."""
    parts = []
    for (r0, y0), (r1, y1) in zip(points, points[1:]):
        if abs(y1 - y0) < 1e-4:
            continue
        parts.append(rod((0, y0, 0), (0, y1, 0), max(r0, 0.002), max(r1, 0.002), material, verts))
    return parts


# ---------------------------------------------------------------- guns

def cannon():
    """A long gun on a truck carriage. Barrel along +Z, bore axis at y = 0, muzzle at z = 1.36,
    carriage bottom at y = -0.55: the same frame as the toon cannon."""
    p = []
    # Barrel: base ring, first and second reinforce, chase, muzzle swell (a proper long-gun taper).
    prof = [(-0.6, 0.255), (-0.5, 0.26), (-0.49, 0.245), (0.05, 0.235), (0.06, 0.245), (0.12, 0.245),
            (0.13, 0.222), (0.55, 0.21), (0.56, 0.218), (0.6, 0.218), (0.61, 0.198), (1.18, 0.168),
            (1.24, 0.178), (1.3, 0.195), (1.36, 0.19)]
    for (z0, r0), (z1, r1) in zip(prof, prof[1:]):
        p.append(rod((0, 0, z0), (0, 0, z1), r0, r1, "iron", 20, cap=False))
    p.append(rod((0, 0, -0.6), (0, 0, -0.61), 0.255, 0.255, "iron", 20))
    p.append(rod((0, 0, 1.355), (0, 0, 1.362), 0.12, 0.12, "dark", 16))        # bore
    p.append(ring((0, 0, 1.36), (0, 0, 1), 0.155, 0.035, "iron", 20, 6))      # muzzle lip
    # Cascabel: neck and button behind the breech.
    p.append(rod((0, 0, -0.61), (0, 0, -0.72), 0.14, 0.07, "iron", 14))
    p.append(ellip((0, 0, -0.78), (0.085, 0.085, 0.085), "iron", 14, 8))
    # Trunnions and their caps.
    p.append(rod((-0.36, 0, 0.12), (0.36, 0, 0.12), 0.07, 0.07, "iron", 12))
    for s in (-1, 1):
        p.append(obox((s * 0.3, 0.07, 0.12), (0.1, 0.035, 0.2), "iron", bevel=0.008))
    # Carriage cheeks: stepped brackets, as real truck carriages have.
    for s in (-1, 1):
        x = s * 0.3
        steps = [(-0.62, -0.48, -0.02), (-0.48, -0.25, -0.1), (-0.25, 0.0, -0.17), (0.0, 0.45, -0.06)]
        for z0, z1, top in steps:
            p.append(obox((x, (top - 0.47) * 0.5, (z0 + z1) * 0.5), (0.09, top + 0.47, z1 - z0), "wood", bevel=0.012))
        # Iron bolts through the cheeks.
        for z in (-0.4, -0.1, 0.25):
            p.append(rod((x - 0.055, -0.3, z), (x + 0.055, -0.3, z), 0.022, 0.022, "iron", 8))
    # Axletrees and four solid trucks with iron hubs.
    for z in (-0.45, 0.32):
        p.append(obox((0, -0.4, z), (0.78, 0.1, 0.12), "wood", bevel=0.01))
        for s in (-1, 1):
            p.append(rod((s * 0.36, -0.4, z), (s * 0.44, -0.4, z), 0.15 if z > 0 else 0.13, 0.15 if z > 0 else 0.13, "wood", 18))
            p.append(rod((s * 0.44, -0.4, z), (s * 0.465, -0.4, z), 0.045, 0.045, "iron", 10))
    p.append(obox((0, -0.36, -0.08), (0.5, 0.05, 0.95), "wood", bevel=0.008))    # bed
    p.append(prism([(-0.12, -0.55), (0.12, -0.55), (0.12, -0.2), (-0.12, -0.2)], -0.33, -0.2, "wood"))  # quoin
    # Breeching rope ring bolts and the rope itself, looped round the cascabel.
    for s in (-1, 1):
        p.append(ring((s * 0.34, -0.15, -0.55), (1, 0, 0), 0.035, 0.012, "iron", 10, 4))
        p.append(rod((s * 0.34, -0.15, -0.55), (s * 0.05, 0, -0.76), 0.022, 0.022, "rope", 6))
    o = piece("Cannon", p, 35)
    uv_map(o, (1, 1, 1))
    return o


def gunport():
    """Faces +Z (outward); opening 0.72 x 0.6, lid hinged at the top and propped open."""
    p = []
    p.append(obox((0, 0, -0.02), (0.72, 0.6, 0.12), "dark"))
    # Frame: sill, lintel and sides, slightly proud of the hull.
    for y in (-0.34, 0.34):
        p.append(obox((0, y, 0.03), (0.92, 0.08, 0.12), "trim", bevel=0.01))
    for x in (-0.4, 0.4):
        p.append(obox((x, 0, 0.03), (0.08, 0.6, 0.12), "trim", bevel=0.01))
    d = Vector((0, math.sin(math.radians(48)), math.cos(math.radians(48))))
    hinge = Vector((0, 0.38, 0.1))
    n = Vector((0, -d[2], d[1]))
    c = hinge + d * 0.34
    # Lid of three vertical boards, two iron hinge straps, a ring for the port lanyard.
    for k, x in enumerate((-0.27, 0.0, 0.27)):
        p.append(obox((x, c[1], c[2]), (0.27, 0.66, 0.07), "hull", up=tuple(d), fwd=tuple(-n), bevel=0.006))
    for x in (-0.22, 0.22):
        sc = hinge + d * 0.25 + n * 0.04
        p.append(obox((x, sc[1], sc[2]), (0.06, 0.52, 0.015), "iron", up=tuple(d), fwd=tuple(-n)))
        p.append(rod((x - 0.05, hinge[1], hinge[2]), (x + 0.05, hinge[1], hinge[2]), 0.025, 0.025, "iron", 8))
    rc = hinge + d * 0.62 + n * 0.05
    p.append(ring(tuple(rc), tuple(n), 0.04, 0.012, "iron", 10, 4))
    o = piece("Gunport", p, 25)
    uv_map(o, (1, 1, 1))
    return o


# ---------------------------------------------------------------- castles

def window_grid(p, x, y, z, w, h, cols, rows, face=-1):
    """A glazed sash: a dark-lit pane field with thin glazing bars, on a face pointing ±Z."""
    p.append(obox((x, y, z), (w, h, 0.012), "glow"))
    for i in range(1, cols):
        p.append(obox((x - w / 2 + i * w / cols, y, z + face * 0.004), (0.008, h, 0.01), "trim"))
    for j in range(1, rows):
        p.append(obox((x, y - h / 2 + j * h / rows, z + face * 0.004), (w, 0.008, 0.01), "trim"))


def stern_castle():
    """Unit box (scaled to the castle's width, height and length). Aft face is z = -0.5."""
    p = []
    hw = toon.castle_body(0.9, p)
    # Mouldings: taffrail cap, two string courses, a heavy wale at the foot.
    for y, hgt, out in ((0.48, 0.04, 0.03), (0.06, 0.02, 0.015), (-0.2, 0.02, 0.015), (-0.47, 0.06, 0.03)):
        p.append(obox((0, y, 0), (hw(y) * 2 + out, hgt, 1.0 + out), "trim", bevel=0.004))
    # Upper gallery: five glazed lights between carved pilasters.
    for x in (-0.34, -0.17, 0.0, 0.17, 0.34):
        p.append(obox((x, 0.27, -0.503), (0.13, 0.28, 0.008), "trim"))
        window_grid(p, x, 0.27, -0.509, 0.1, 0.22, 3, 4)
    for x in (-0.425, -0.255, -0.085, 0.085, 0.255, 0.425):
        p.append(obox((x, 0.27, -0.51), (0.02, 0.36, 0.02), "trim"))
        p.append(obox((x, 0.46, -0.515), (0.035, 0.03, 0.03), "trim"))   # capital
        p.append(obox((x, 0.08, -0.515), (0.035, 0.03, 0.03), "trim"))   # base
    # Stern walk on brackets, with turned balusters.
    p.append(obox((0, 0.02, -0.545), (0.98, 0.025, 0.09), "trim"))
    p.append(obox((0, 0.1, -0.585), (0.96, 0.014, 0.014), "trim"))
    for k in range(23):
        x = -0.462 + k * 0.042
        p.append(rod((x, 0.033, -0.585), (x, 0.093, -0.585), 0.006, 0.006, "trim", 6))
    for x in (-0.4, -0.13, 0.13, 0.4):
        p.append(obox((x, -0.02, -0.53), (0.02, 0.06, 0.07), "trim"))
    # Lower counter lights.
    for x in (-0.28, 0.0, 0.28):
        p.append(obox((x, -0.3, -0.503), (0.14, 0.16, 0.008), "trim"))
        window_grid(p, x, -0.3, -0.509, 0.11, 0.12, 3, 2)
    # Quarter galleries on each side with their own little windows and a finial below.
    for s in (-1, 1):
        p.append(ellip((s * 0.47, 0.14, -0.36), (0.07, 0.24, 0.12), "hull", 16, 10))
        p.append(ellip((s * 0.47, 0.38, -0.36), (0.06, 0.05, 0.1), "trim", 14, 6))
        p.append(rod((s * 0.47, -0.1, -0.36), (s * 0.47, -0.22, -0.36), 0.05, 0.005, "trim", 10))
        for z in (-0.42, -0.3):
            p.append(obox((s * 0.535, 0.16, z), (0.008, 0.12, 0.07), "glow"))
        for z in (-0.05, 0.15, 0.35):
            p.append(obox((s * (hw(0.27) + 0.004), 0.27, z), (0.008, 0.14, 0.1), "trim"))
            p.append(obox((s * (hw(0.27) + 0.008), 0.27, z), (0.006, 0.1, 0.07), "dark"))
    o = piece("SternCastle", p, 30)
    uv_map(o, (8, 3, 6))
    return o


def forecastle():
    p = []
    hw = toon.castle_body(0.93, p)
    for y, hgt, out in ((0.47, 0.05, 0.03), (-0.47, 0.05, 0.03), (0.0, 0.018, 0.012)):
        p.append(obox((0, y, 0), (hw(y) * 2 + out, hgt, 1.0 + out), "trim", bevel=0.004))
    # Beakhead bulkhead at the waist end, with two doors and a ship's bell in a small belfry.
    for x in (-0.24, 0.24):
        p.append(obox((x, -0.13, -0.505), (0.14, 0.52, 0.01), "trim"))
        p.append(obox((x, -0.15, -0.51), (0.1, 0.44, 0.01), "dark"))
        p.append(rod((x + 0.03, -0.15, -0.52), (x + 0.03, -0.15, -0.53), 0.008, 0.008, "iron", 6))
    for x in (-0.07, 0.07):
        p.append(obox((x, 0.68, -0.42), (0.025, 0.42, 0.025), "trim"))
    p.append(obox((0, 0.9, -0.42), (0.2, 0.03, 0.06), "trim", bevel=0.004))
    p.append(rod((0, 0.72, -0.42), (0, 0.86, -0.42), 0.05, 0.025, "iron", 16))
    p.append(ring((0, 0.72, -0.42), (0, 1, 0), 0.05, 0.008, "iron", 16, 4))
    # Catheads for the anchors.
    for s in (-1, 1):
        p.append(obox((s * (hw(0.3) + 0.07), 0.3, 0.4), (0.18, 0.09, 0.08), "wood", bevel=0.008))
        p.append(rod((s * (hw(0.3) + 0.15), 0.25, 0.4), (s * (hw(0.3) + 0.15), 0.35, 0.4), 0.012, 0.012, "iron", 6))
    o = piece("Forecastle", p, 30)
    uv_map(o, (8, 2.6, 6))
    return o


# ---------------------------------------------------------------- spars and tops

def crows_nest():
    """A fighting top: a D-shaped platform on trestle- and crosstrees, with a low rail."""
    p = []
    # Platform: round front, flat back, made of radial boards.
    outline = [(0.95 * math.cos(a), 0.95 * math.sin(a) * 0.9 + 0.05) for a in [math.pi * (i / 16) for i in range(17)]]
    outline += [(-0.95, -0.55), (0.95, -0.55)]
    pts = [(x, z) for x, z in outline]
    p.append(prism(pts, -0.06, 0.06, "wood"))
    # Trestletrees fore and aft, crosstrees athwartships.
    for x in (-0.22, 0.22):
        p.append(obox((x, -0.13, 0.0), (0.12, 0.14, 1.6), "wood", bevel=0.01))
    for z in (-0.4, 0.25, 0.65):
        p.append(obox((0, -0.2, z), (1.9, 0.08, 0.1), "wood", bevel=0.008))
    # Rail around the round edge.
    for i in range(0, 17, 2):
        a = math.pi * i / 16
        x, z = 0.92 * math.cos(a), 0.92 * math.sin(a) * 0.9 + 0.05
        p.append(rod((x, 0.06, z), (x, 0.55, z), 0.022, 0.02, "wood", 8))
    for i in range(16):
        a0, a1 = math.pi * i / 16, math.pi * (i + 1) / 16
        p.append(rod((0.92 * math.cos(a0), 0.55, 0.92 * math.sin(a0) * 0.9 + 0.05),
                     (0.92 * math.cos(a1), 0.55, 0.92 * math.sin(a1) * 0.9 + 0.05), 0.028, 0.028, "trim", 8))
    # Futtock shrouds running down from the rim to below the top.
    for k in range(5):
        x = -0.8 + k * 0.4
        p.append(rod((x, -0.05, -0.5), (x * 0.25, -1.0, -0.05), 0.014, 0.014, "rope", 6))
        p.append(rod((x, -0.05, 0.5), (x * 0.25, -1.0, 0.05), 0.014, 0.014, "rope", 6))
    o = piece("CrowsNest", p, 40)
    uv_map(o, (1, 1, 1))
    return o


def yard():
    """Along X, half length 1, radius 0.5 at the slings (ShipBuilder scales it ~6 x 0.34 x 0.34)."""
    p = []
    # Octagonal centre, tapering round arms, yardarm cleats and a footrope.
    p.append(rod((-0.18, 0, 0), (0.18, 0, 0), 0.5, 0.5, "wood", 8))
    for s in (-1, 1):
        p.append(rod((s * 0.18, 0, 0), (s * 0.96, 0, 0), 0.48, 0.26, "wood", 16))
        p.append(rod((s * 0.96, 0, 0), (s * 1.04, 0, 0), 0.24, 0.2, "wood", 12))
        p.append(ring((s * 0.9, 0, 0), (1, 0, 0), 0.28, 0.06, "iron", 16, 4))
        p.append(obox((s * 0.93, 0.27, 0), (0.03, 0.1, 0.1), "wood"))
        # Footrope hanging under the yard, in stirrups.
        p.append(rod((s * 0.08, -1.3, 0.25), (s * 0.95, -0.95, 0.25), 0.05, 0.05, "rope", 6))
        for k in (0.35, 0.65):
            p.append(rod((s * k, 0, 0.2), (s * (k + 0.02), -1.2 + (k - 0.08) * 0.35 * 0.5, 0.25), 0.04, 0.04, "rope", 5))
    for x in (-0.12, 0.12):
        p.append(ring((x, 0, 0), (1, 0, 0), 0.52, 0.06, "iron", 16, 4))
    o = piece("Yard", p, 40)
    uv_map(o, (6, 0.34, 0.34))
    return o


def mast():
    """Unit mast from y -1 to 1 (scaled ~0.7 x 10 x 0.7): tapered, with iron hoops and a cap."""
    p = []
    p.append(rod((0, -1, 0), (0, 0.9, 0), 0.5, 0.38, "wood", 16))
    p.append(rod((0, 0.9, 0), (0, 1.0, 0), 0.38, 0.36, "wood", 16))
    for k in range(9):
        y = -0.85 + k * 0.16
        r = 0.5 - (y + 1) / 2 * 0.12
        p.append(ring((0, y, 0), (0, 1, 0), r, 0.025, "iron", 18, 4))
    p.append(obox((0, 1.0, 0.18), (0.9, 0.04, 1.1), "wood", bevel=0.01))      # cap
    # Wooldings: rope bound round the lower mast.
    for k in range(3):
        y = -0.6 + k * 0.08
        p.append(ring((0, y, 0), (0, 1, 0), 0.5, 0.035, "rope", 18, 6))
    o = piece("Mast", p, 40)
    uv_map(o, (0.7, 10, 0.7), grain_up=True)
    return o


def wheel():
    """Axle along Y (ShipBuilder tilts it fore-aft), spins about Y. Ten spokes, brass hub."""
    p = []
    p.append(rod((0, -0.16, 0), (0, 0.16, 0), 0.13, 0.13, "trim", 18))
    p.append(ring((0, 0, 0), (0, 1, 0), 0.62, 0.045, "wood", 40, 8))
    p.append(ring((0, 0.035, 0), (0, 1, 0), 0.62, 0.018, "trim", 40, 6))
    p.append(ring((0, 0, 0), (0, 1, 0), 0.22, 0.03, "trim", 24, 6))
    for k in range(10):
        a = k * math.pi / 5
        c, s = math.cos(a), math.sin(a)
        p.append(rod((0.12 * c, 0, 0.12 * s), (0.66 * c, 0, 0.66 * s), 0.03, 0.024, "wood", 8))
        # Turned handle: neck, bulb, knob.
        p.append(rod((0.66 * c, 0, 0.66 * s), (0.74 * c, 0, 0.74 * s), 0.026, 0.02, "wood", 8))
        p.append(ellip((0.79 * c, 0, 0.79 * s), (0.04, 0.04, 0.04), "wood", 10, 6))
        p.append(rod((0.82 * c, 0, 0.82 * s), (0.88 * c, 0, 0.88 * s), 0.02, 0.028, "wood", 8))
    o = piece("Wheel", p, 40)
    uv_map(o, (1, 1, 1))
    return o


def lantern():
    """Post from the rail (origin) up to a hexagonal stern lantern with glazed sides."""
    p = []
    p.append(rod((0, 0, 0), (0, 0.95, 0), 0.06, 0.045, "wood", 12))
    p.append(obox((0, 0.97, 0), (0.3, 0.04, 0.3), "iron"))
    p.append(rod((0, 1.0, 0), (0, 1.38, 0), 0.15, 0.16, "glow", 6))
    for k in range(6):
        a = k * math.pi / 3 + math.pi / 6
        x, z = 0.162 * math.cos(a), 0.162 * math.sin(a)
        p.append(rod((x, 1.0, z), (x * 1.06, 1.38, z * 1.06), 0.012, 0.012, "iron", 6))
    p.append(ring((0, 1.0, 0), (0, 1, 0), 0.16, 0.014, "iron", 6, 4))
    p.append(ring((0, 1.38, 0), (0, 1, 0), 0.17, 0.014, "iron", 6, 4))
    p.append(rod((0, 1.38, 0), (0, 1.56, 0), 0.19, 0.05, "iron", 6))
    p.append(ellip((0, 1.6, 0), (0.04, 0.04, 0.04), "iron", 8, 5))
    p.append(ring((0, 1.68, 0), (1, 0, 0), 0.045, 0.01, "iron", 10, 4))
    o = piece("Lantern", p, 30)
    uv_map(o, (1, 1, 1))
    return o


def baluster():
    prof = [(0.05, 0.0), (0.05, 0.08), (0.035, 0.1), (0.04, 0.16), (0.065, 0.3), (0.06, 0.38),
            (0.03, 0.48), (0.026, 0.62), (0.035, 0.7), (0.03, 0.76)]
    p = turned(prof, "trim", 10)
    p.append(obox((0, 0.79, 0), (0.09, 0.05, 0.09), "trim"))
    o = piece("Baluster", p, 50)
    uv_map(o, (1, 1, 1), grain_up=True)
    return o


# ---------------------------------------------------------------- captain

CAPTAIN_PIVOTS = {
    "CaptainBody": (0.0, 0.0, 0.0),        # feet
    "CaptainHead": (0.0, 1.47, 0.0),       # top of the neck
    "CaptainArmL": (-0.22, 1.4, 0.0),      # shoulders
    "CaptainArmR": (0.22, 1.4, 0.0),
}


def repivot(o, pivot):
    """Moves the mesh so <pivot> (game coordinates) becomes its origin, for a part that turns there."""
    o.data.transform(Matrix.Translation(-Vector(B(pivot))))


def captain():
    """Feet at the origin, facing +Z, hands on a wheel 0.85 ahead. Real proportions (~1.8 m).
    Built as four parts that ShipBuilder rigs and CaptainRig animates: the body (pivot at the
    feet), the head (pivot at the neck) and the two arms (pivots at the shoulders)."""
    body, head, arms = [], [], {-1: [], 1: []}
    for s in (-1, 1):
        # Boots with turned-down cuffs, breeches, stockings hidden.
        body.append(obox((s * 0.11, 0.05, 0.05), (0.12, 0.1, 0.28), "dark", bevel=0.03))
        body.append(rod((s * 0.11, 0.08, 0), (s * 0.11, 0.5, 0), 0.065, 0.07, "dark", 12))
        body.append(rod((s * 0.11, 0.46, 0), (s * 0.11, 0.56, 0), 0.085, 0.085, "dark", 12))
        body.append(rod((s * 0.11, 0.55, 0), (s * 0.1, 0.92, 0), 0.075, 0.09, "shirt", 12))
    # Long coat: skirts flaring below the waist, open at the front.
    body.append(rod((0, 0.5, -0.02), (0, 0.95, -0.02), 0.3, 0.21, "coat", 18))
    body.append(rod((0, 0.95, 0), (0, 1.42, 0), 0.2, 0.23, "coat", 18))
    body.append(obox((0, 1.15, 0.17), (0.18, 0.5, 0.04), "shirt"))                 # waistcoat
    for y in (1.0, 1.1, 1.2, 1.3):
        body.append(ellip((0.07, y, 0.2), (0.012, 0.012, 0.008), "trim", 6, 4))   # buttons
    body.append(rod((0, 0.96, 0), (0, 1.03, 0), 0.215, 0.215, "dark", 18))        # belt
    body.append(obox((0, 0.995, 0.215), (0.07, 0.06, 0.012), "trim"))
    # Sword hilt at the left hip.
    body.append(rod((-0.24, 0.98, 0.05), (-0.3, 0.6, -0.25), 0.02, 0.016, "dark", 6))
    body.append(ring((-0.24, 1.02, 0.07), (0.3, 0.2, 0.9), 0.05, 0.008, "trim", 10, 4))
    body.append(rod((0, 1.4, 0), (0, 1.5, 0), 0.055, 0.055, "skin", 10))           # neck
    body.append(ellip((0, 1.47, 0.07), (0.08, 0.05, 0.05), "shirt", 10, 6))       # cravat
    for s in (-1, 1):
        shoulder, elbow, hand = (s * 0.22, 1.4, 0.0), (s * 0.27, 1.17, 0.28), (s * 0.22, 1.2, 0.62)
        a = arms[s]
        a.append(ellip((s * 0.2, 1.42, 0), (0.08, 0.05, 0.08), "coat", 10, 5))
        a.append(rod(shoulder, elbow, 0.06, 0.055, "coat", 10))
        a.append(rod(elbow, hand, 0.055, 0.07, "coat", 10))                       # turned-back cuff
        a.append(ellip(hand, (0.045, 0.05, 0.05), "skin", 8, 6))
    # Head (about 1/7.5 of the height), hair tied back, beard, tricorn.
    head.append(ellip((0, 1.62, 0.01), (0.1, 0.125, 0.11), "skin", 16, 10))
    head.append(ellip((0, 1.6, 0.1), (0.022, 0.03, 0.025), "skin", 8, 5))        # nose
    for s in (-1, 1):
        head.append(ellip((s * 0.035, 1.645, 0.095), (0.012, 0.008, 0.006), "dark", 6, 4))
        head.append(ellip((s * 0.1, 1.62, 0.0), (0.015, 0.03, 0.02), "skin", 6, 4))  # ears
    head.append(ellip((0, 1.55, 0.05), (0.085, 0.05, 0.07), "dark", 12, 6))     # beard
    head.append(rod((0, 1.6, -0.1), (0, 1.45, -0.14), 0.03, 0.02, "dark", 8))   # queue
    tri = [(0.0, 0.24), (0.21, -0.14), (-0.21, -0.14)]
    head.append(prism(tri, 1.72, 1.8, "dark", scale_top=1.06))
    head.append(rod((0, 1.72, 0), (0, 1.84, 0), 0.105, 0.09, "dark", 14))
    head.append(ring((0, 1.76, 0), (0, 1, 0), 0.105, 0.01, "trim", 16, 4))
    out = []
    for name, parts in (("CaptainBody", body), ("CaptainHead", head), ("CaptainArmL", arms[-1]), ("CaptainArmR", arms[1])):
        o = piece(name, parts, 35)
        uv_map(o, (1, 1, 1))
        repivot(o, CAPTAIN_PIVOTS[name])
        out.append(o)
    return out


# ---------------------------------------------------------------- shared with the toon kit

def shared(build, typical=(1, 1, 1)):
    o = build()
    uv_map(o, typical)
    return o


if __name__ == "__main__":
    OUT = out_path("ShipKit.fbx")
    reset()
    for build in (cannon, gunport, stern_castle, forecastle, crows_nest, yard, mast, wheel, lantern, baluster, captain):
        build()
    for build in (toon.figurehead_serpent, toon.figurehead_eagle, toon.figurehead_lion, toon.figurehead_scroll,
                  toon.ram_head, toon.emblem_skull, toon.emblem_eagle, toon.emblem_lion, toon.emblem_rhino, toon.emblem_coin):
        shared(build)
    export(OUT)
