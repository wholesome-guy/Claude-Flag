"""
Builds the ship part kit (cannons, gunports, castles, rigging pieces, figurehead...)
and exports it as one FBX for Unity. Every piece is written in Unity coordinates
(x right, y up, z forward) and converted on the way in, so the numbers below match
the ones in ShipBuilder.cs.

Run headless:
  blender --background --factory-startup --python Tools/Blender/ship_kit.py -- <out.fbx>

Material slot names (hull, trim, deck, wood, iron, dark, glow, coat, skin, shirt) are
mapped to the ship's own colours by ShipKit.cs, so one kit serves every navy.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit_common import *  # noqa: E402,F401,F403
from kit_common import B, PIECES  # noqa: E402

# ---------------------------------------------------------------- pieces


def cannon():
    p = []
    # Barrel along +Z, axis at y = 0; muzzle tip at z = 1.36.
    p.append(rod((0, 0, -0.55), (0, 0, 0.15), 0.27, 0.25, "iron", 16))
    p.append(rod((0, 0, 0.15), (0, 0, 1.18), 0.22, 0.18, "iron", 16))
    p.append(rod((0, 0, 1.15), (0, 0, 1.36), 0.21, 0.235, "iron", 16))
    p.append(rod((0, 0, -0.62), (0, 0, -0.5), 0.3, 0.3, "iron", 16))
    p.append(rod((0, 0, 0.1), (0, 0, 0.2), 0.275, 0.275, "iron", 16))
    p.append(rod((0, 0, 1.355), (0, 0, 1.365), 0.13, 0.13, "dark", 12))
    p.append(rod((0, 0, -0.78), (0, 0, -0.6), 0.09, 0.12, "iron", 10))
    p.append(ellip((0, 0, -0.84), (0.12, 0.12, 0.12), "iron", 10, 6))
    p.append(rod((-0.34, 0, 0.1), (0.34, 0, 0.1), 0.07, 0.07, "iron", 8))
    # Carriage, bottom at y = -0.55.
    for s in (-1, 1):
        p.append(obox((s * 0.26, -0.2, -0.05), (0.1, 0.36, 1.1), "wood", bevel=0.02))
        p.append(obox((s * 0.26, -0.02, -0.35), (0.1, 0.18, 0.5), "wood", bevel=0.02))
        for z in (-0.42, 0.38):
            p.append(rod((s * 0.3, -0.37, z), (s * 0.4, -0.37, z), 0.18, 0.18, "wood", 12))
            p.append(rod((s * 0.4, -0.37, z), (s * 0.42, -0.37, z), 0.06, 0.06, "iron", 8))
    p.append(obox((0, -0.32, -0.05), (0.56, 0.08, 1.12), "wood", bevel=0.015))
    return piece("Cannon", p, 35)


def mortar():
    """Squat sea mortar on a timber bed. Origin on the deck under the trunnions, muzzle up and forward (+Z)."""
    p = []
    e = math.radians(66)
    d = (0, math.sin(e), math.cos(e))
    c = (0, 0.86, 0)  # trunnion axis

    def at(t, x=0.0, r=0.0):  # t along the bore, r out on the forward side
        return (x, c[1] + d[1] * t - d[2] * r, d[2] * t + d[1] * r)

    # Barrel: rounded breech, chamber, reinforcing bands, a fat lip and a hollow bore.
    p.append(lathe(c, d, [(-0.56, 0.12), (-0.52, 0.24), (-0.42, 0.34), (-0.28, 0.39), (0.12, 0.4), (0.12, 0.37), (0.68, 0.39),
                          (0.7, 0.47), (0.76, 0.5), (0.86, 0.5), (0.9, 0.46), (0.9, 0.31), (0.45, 0.29)], "iron", 24))
    p.append(rod(at(0.46), at(0.47), 0.285, 0.285, "dark", 20))
    for t, r, m in ((-0.2, 0.425, "iron"), (0.12, 0.43, "trim"), (0.42, 0.415, "iron"), (0.67, 0.43, "trim")):
        # Open hoops, so they don't plug the bore.
        p.append(lathe(c, d, [(t - 0.04, 0.36), (t - 0.04, r), (t + 0.04, r), (t + 0.04, 0.36)], m, 24, cap=False))
    # Vent, and two lifting loops on top of the barrel.
    p.append(rod(at(-0.3, 0, -0.36), at(-0.3, 0, -0.45), 0.05, 0.04, "trim", 8))
    for s in (-1, 1):
        p.append(ring(at(0.27, s * 0.13, -0.38), (1, 0, 0), 0.075, 0.022, "iron", 12, 5))
    p.append(rod((-0.72, c[1], 0), (0.72, c[1], 0), 0.12, 0.12, "iron", 14))
    # Cheeks: stepped timber sides with a rounded head, iron straps and a gold trunnion cap.
    for s in (-1, 1):
        x = s * 0.55
        p.append(obox((x, 0.42, 0), (0.2, 0.36, 1.3), "wood", bevel=0.03))
        p.append(obox((x, 0.66, 0), (0.2, 0.26, 0.86), "wood", bevel=0.03))
        p.append(rod((x - 0.1, c[1], 0), (x + 0.1, c[1], 0), 0.31, 0.31, "wood", 18))
        o = s * 0.66
        p.append(ring((o, c[1], 0), (1, 0, 0), 0.24, 0.035, "trim", 20, 6))
        p.append(rod((o - s * 0.02, c[1], 0), (o + s * 0.03, c[1], 0), 0.17, 0.15, "iron", 14))
        for z in (-0.5, 0.5):
            p.append(obox((x, 0.42, z), (0.235, 0.385, 0.11), "iron", bevel=0.012))
            for y in (0.32, 0.52):
                p.append(ellip((s * 0.67, y, z), (0.03, 0.035, 0.035), "trim", 8, 5))
    # Bed: two cross timbers under a thick plank platform, iron corners, and a wedge under the breech.
    p.append(obox((0, 0.16, 0), (1.5, 0.2, 1.6), "wood", bevel=0.03))
    for z in (-0.6, 0.6):
        p.append(obox((0, 0.05, z), (1.66, 0.12, 0.26), "wood", bevel=0.02))
    for s in (-1, 1):
        for z in (-0.72, 0.72):
            p.append(obox((s * 0.68, 0.16, z), (0.2, 0.23, 0.2), "iron", bevel=0.015))
            p.append(ellip((s * 0.68, 0.285, z), (0.05, 0.03, 0.05), "trim", 8, 5))
    p.append(obox((0, 0.34, 0.42), (0.8, 0.18, 0.2), "wood", bevel=0.03))
    p.append(obox((0, 0.33, -0.36), (0.44, 0.16, 0.36), "wood", bevel=0.03))
    return piece("Mortar", p, 35)


def swivel_gun():
    """Blunderbuss-like swivel gun. Origin at the pivot, barrel along +Z (muzzle at 0.86), foot at y = -1.2."""
    p = []
    f = (0, 0, 1)
    # Barrel with a flared, hollow muzzle.
    p.append(lathe((0, 0, 0), f, [(-0.36, 0.1), (-0.32, 0.15), (0.02, 0.145), (0.06, 0.115), (0.6, 0.1), (0.74, 0.135), (0.84, 0.2),
                                  (0.86, 0.2), (0.86, 0.15), (0.7, 0.075)], "iron", 18))
    p.append(rod((0, 0, 0.71), (0, 0, 0.72), 0.075, 0.075, "dark", 14))
    p.append(ring((0, 0, 0.845), f, 0.195, 0.022, "trim", 20, 6))
    p.append(rod((0, 0, -0.02), (0, 0, 0.05), 0.165, 0.165, "trim", 18))
    # Flintlock on the breech.
    p.append(obox((0, 0.15, -0.2), (0.12, 0.06, 0.24), "iron", bevel=0.012))
    p.append(rod((0.06, 0.16, -0.24), (0.06, 0.3, -0.3), 0.025, 0.02, "iron", 8))
    p.append(ellip((0.06, 0.31, -0.3), (0.035, 0.035, 0.035), "trim", 8, 5))
    # Wooden fore-stock strapped under the barrel.
    p.append(obox((0, -0.1, 0.36), (0.17, 0.13, 0.5), "wood", bevel=0.03))
    for z in (0.18, 0.36, 0.54):
        p.append(ring((0, -0.035, z), f, 0.135, 0.02, "iron", 16, 5))
    # Grip: a curved wooden tiller the gunner swings it by.
    pts = [(0, -0.02, -0.32), (0, -0.01, -0.52), (0, -0.06, -0.7), (0, -0.17, -0.84), (0, -0.31, -0.91)]
    rad = [0.1, 0.085, 0.075, 0.08, 0.095]
    for i in range(len(pts) - 1):
        p.append(rod(pts[i], pts[i + 1], rad[i], rad[i + 1], "wood", 12))
        p.append(ellip(pts[i + 1], (rad[i + 1],) * 3, "wood", 12, 6))
    p.append(rod((0, -0.01, -0.4), (0, -0.01, -0.34), 0.115, 0.125, "trim", 14))
    # Yoke, post and foot.
    p.append(rod((-0.23, 0, 0.1), (0.23, 0, 0.1), 0.045, 0.045, "iron", 10))
    for s in (-1, 1):
        p.append(obox((s * 0.2, -0.13, 0.1), (0.05, 0.36, 0.1), "iron", bevel=0.012))
        p.append(ellip((s * 0.235, 0, 0.1), (0.035, 0.055, 0.055), "trim", 10, 5))
    p.append(obox((0, -0.3, 0.1), (0.45, 0.06, 0.12), "iron", bevel=0.012))
    p.append(rod((0, -0.42, 0.1), (0, -0.3, 0.1), 0.09, 0.07, "trim", 12))
    p.append(rod((0, -1.15, 0.1), (0, -0.4, 0.1), 0.085, 0.06, "wood", 12))
    p.append(rod((0, -1.2, 0.1), (0, -1.12, 0.1), 0.17, 0.15, "iron", 14))
    return piece("SwivelGun", p, 35)


def gunport():
    p = []
    # Faces +Z (outward); opening 0.72 x 0.6.
    p.append(obox((0, 0, 0), (0.72, 0.6, 0.12), "dark"))
    for y in (-0.345, 0.345):
        p.append(obox((0, y, 0.02), (0.9, 0.09, 0.16), "trim", bevel=0.015))
    for x in (-0.405, 0.405):
        p.append(obox((x, 0, 0.02), (0.09, 0.6, 0.16), "trim", bevel=0.015))
    # Lid propped open, hinged at the top edge.
    d = Vector((0, math.sin(math.radians(50)), math.cos(math.radians(50))))
    hinge = Vector((0, 0.39, 0.1))
    n = Vector((0, -d[2], d[1]))  # perpendicular, facing outward/down
    p.append(obox(tuple(hinge + d * 0.33), (0.84, 0.66, 0.06), "hull", up=tuple(d), fwd=tuple(-n), bevel=0.01))
    return piece("Gunport", p, 20)


def castle_body(top_shrink, p):
    hw_b, hw_t = 0.5, 0.5 * top_shrink
    bottom = [(-hw_b, -0.5, -0.5), (hw_b, -0.5, -0.5), (hw_b, -0.5, 0.5), (-hw_b, -0.5, 0.5)]
    top = [(-hw_t, 0.5, -0.5), (hw_t, 0.5, -0.5), (hw_t, 0.5, 0.5), (-hw_t, 0.5, 0.5)]
    p.append(hexa(bottom, top, "hull", bevel=0.012))

    def hw(y):
        return hw_b + (hw_t - hw_b) * (y + 0.5)

    return hw


def stern_castle():
    """Unit box (scaled to the castle's width, height and length). Aft face is z = -0.5."""
    p = []
    hw = castle_body(0.92, p)
    # Bands wrapping the castle.
    for y, hgt in ((0.47, 0.06), (-0.04, 0.04), (-0.46, 0.05)):
        p.append(obox((0, y, 0), (hw(y) * 2 + 0.025, hgt, 1.025), "trim", bevel=0.006))
    # Upper gallery windows with pilasters.
    for i, x in enumerate((-0.34, -0.17, 0.0, 0.17, 0.34)):
        p.append(obox((x, 0.2, -0.505), (0.125, 0.3, 0.012), "trim"))
        p.append(obox((x, 0.2, -0.513), (0.09, 0.24, 0.01), "glow"))
    for x in (-0.255, -0.085, 0.085, 0.255, -0.43, 0.43):
        p.append(obox((x, 0.2, -0.512), (0.022, 0.42, 0.025), "trim"))
    # Gallery walkway with a little rail.
    p.append(obox((0, -0.06, -0.54), (0.96, 0.035, 0.09), "trim"))
    p.append(obox((0, 0.01, -0.575), (0.94, 0.018, 0.015), "trim"))
    for k in range(11):
        x = -0.45 + k * 0.09
        p.append(obox((x, -0.025, -0.575), (0.012, 0.07, 0.012), "trim"))
    # Lower stern windows.
    for x in (-0.26, 0.0, 0.26):
        p.append(obox((x, -0.25, -0.505), (0.12, 0.17, 0.012), "trim"))
        p.append(obox((x, -0.25, -0.513), (0.085, 0.12, 0.01), "glow"))
    # Quarter galleries bulging out of each side near the stern.
    for s in (-1, 1):
        p.append(ellip((s * 0.49, 0.08, -0.36), (0.06, 0.26, 0.1), "hull", 12, 8))
        p.append(obox((s * 0.545, 0.1, -0.36), (0.012, 0.11, 0.08), "glow"))
        p.append(ellip((s * 0.49, -0.16, -0.36), (0.065, 0.03, 0.11), "trim", 12, 4))
        # Side window strip.
        for z in (-0.1, 0.15, 0.38):
            p.append(obox((s * (hw(0.2) + 0.004), 0.2, z), (0.012, 0.12, 0.09), "dark"))
    return piece("SternCastle", p, 30)


def forecastle():
    p = []
    hw = castle_body(0.94, p)
    for y, hgt in ((0.46, 0.07), (-0.46, 0.05)):
        p.append(obox((0, y, 0), (hw(y) * 2 + 0.03, hgt, 1.03), "trim", bevel=0.006))
    # Bulkhead at the waist end (z = -0.5) with doors.
    for x in (-0.22, 0.22):
        p.append(obox((x, -0.15, -0.507), (0.13, 0.5, 0.012), "trim"))
        p.append(obox((x, -0.17, -0.514), (0.09, 0.42, 0.01), "dark"))
    # Catheads sticking out at the bow corners.
    for s in (-1, 1):
        p.append(obox((s * (hw(0.3) + 0.06), 0.3, 0.4), (0.16, 0.1, 0.09), "wood", bevel=0.01))
        p.append(obox((s * (hw(0.3) + 0.14), 0.3, 0.4), (0.03, 0.12, 0.11), "trim"))
    return piece("Forecastle", p, 30)


def crows_nest():
    p = []
    p.append(rod((0, -0.12, 0), (0, 0.1, 0), 0.95, 0.95, "wood", 16))
    p.append(tube((0, 0.1, 0), 0.95, 0.5, 0.07, "wood", 16))
    p.append(ring((0, 0.6, 0), (0, 1, 0), 0.95, 0.06, "trim", 24, 6))
    p.append(ring((0, 0.32, 0), (0, 1, 0), 0.97, 0.03, "trim", 24, 4))
    p.append(ring((0, -0.12, 0), (0, 1, 0), 0.95, 0.05, "trim", 24, 4))
    # Struts under the platform.
    for k in range(4):
        a = k * math.pi / 2 + math.pi / 4
        p.append(rod((0.15 * math.cos(a), -1.0, 0.15 * math.sin(a)), (0.8 * math.cos(a), -0.12, 0.8 * math.sin(a)), 0.05, 0.05, "wood", 6))
    return piece("CrowsNest", p, 40)


def yard():
    p = []
    # Along X, cylinder-like space: half length 1, radius 0.5 at the middle.
    for s in (-1, 1):
        p.append(rod((0, 0, 0), (s * 1.0, 0, 0), 0.5, 0.28, "wood", 10))
        p.append(rod((s * 0.97, 0, 0), (s * 1.05, 0, 0), 0.32, 0.32, "trim", 10))
    p.append(rod((-0.08, 0, 0), (0.08, 0, 0), 0.6, 0.6, "trim", 10))
    return piece("Yard", p, 40)


def mast():
    p = [rod((0, -1, 0), (0, 1, 0), 0.5, 0.38, "wood", 12)]
    return piece("Mast", p, 40)


def wheel():
    p = []
    # Axle along Y (ShipBuilder tilts it fore-aft), spins about Y.
    p.append(rod((0, -0.13, 0), (0, 0.13, 0), 0.12, 0.12, "trim", 12))
    p.append(ring((0, 0, 0), (0, 1, 0), 0.6, 0.05, "wood", 28, 6))
    p.append(ring((0, 0, 0), (0, 1, 0), 0.27, 0.03, "trim", 20, 4))
    for k in range(8):
        a = k * math.pi / 4
        c, s = math.cos(a), math.sin(a)
        p.append(rod((0.1 * c, 0, 0.1 * s), (0.66 * c, 0, 0.66 * s), 0.035, 0.03, "wood", 6))
        p.append(rod((0.66 * c, 0, 0.66 * s), (0.84 * c, 0, 0.84 * s), 0.045, 0.035, "wood", 6))
        p.append(ellip((0.86 * c, 0, 0.86 * s), (0.05, 0.05, 0.05), "wood", 8, 5))
    return piece("Wheel", p, 40)


def lantern():
    p = []
    # Post from the rail (origin) up to a lantern.
    p.append(rod((0, 0, 0), (0, 1.0, 0), 0.06, 0.05, "wood", 8))
    p.append(obox((0, 1.02, 0), (0.32, 0.05, 0.32), "iron"))
    p.append(rod((0, 1.04, 0), (0, 1.42, 0), 0.15, 0.15, "glow", 6))
    for k in range(6):
        a = k * math.pi / 3 + math.pi / 6
        p.append(rod((0.155 * math.cos(a), 1.04, 0.155 * math.sin(a)), (0.155 * math.cos(a), 1.42, 0.155 * math.sin(a)), 0.015, 0.015, "iron", 4))
    p.append(rod((0, 1.42, 0), (0, 1.62, 0), 0.21, 0.04, "iron", 6))
    p.append(ring((0, 1.7, 0), (1, 0, 0), 0.06, 0.015, "iron", 10, 4))
    return piece("Lantern", p, 30)


def neck(p, crest=True):
    """Bracket and neck shared by the carved heads; the head goes near (0, 1.35, 1.3)."""
    p.append(rod((0, -0.25, -0.35), (0, 0.35, 0.2), 0.27, 0.24, "trim", 10))
    for s in (-1, 1):
        p.append(ring((s * 0.2, 0.0, -0.05), (1, 0, 0), 0.17, 0.055, "trim", 14, 5))
    pts = [(0, 0.3, 0.15), (0, 0.85, 0.55), (0, 1.22, 1.05)]
    radii = [0.24, 0.2, 0.18]
    for i in range(len(pts) - 1):
        p.append(rod(pts[i], pts[i + 1], radii[i], radii[i + 1], "trim", 10))
    for c, r in zip(pts, radii):
        p.append(ellip(c, (r, r, r), "trim", 10, 6))
    if crest:
        for c, h in (((0, 0.62, 0.22), 0.28), ((0, 1.0, 0.62), 0.24), ((0, 1.36, 1.0), 0.2)):
            p.append(obox(c, (0.04, h, 0.2), "trim", up=(0, 0.6, -0.8), fwd=(0, 0.8, 0.6)))


def figurehead_serpent():
    """Sea serpent (the player's), origin where it meets the stem, looking along +Z."""
    p = []
    neck(p)
    # Broad serpent head with an open jaw, fangs and swept-back horns.
    p.append(ellip((0, 1.36, 1.3), (0.32, 0.26, 0.38), "trim", 12, 8))
    p.append(rod((0, 1.36, 1.45), (0, 1.3, 1.86), 0.24, 0.17, "trim", 10))
    p.append(ellip((0, 1.3, 1.86), (0.17, 0.1, 0.08), "trim", 10, 6))
    p.append(ellip((0, 1.0, 1.55), (0.2, 0.07, 0.3), "trim", 10, 6))
    p.append(obox((0, 1.13, 1.6), (0.26, 0.14, 0.42), "dark"))
    for s in (-1, 1):
        p.append(ellip((s * 0.25, 1.47, 1.42), (0.07, 0.07, 0.07), "dark", 8, 5))
        p.append(ellip((s * 0.24, 1.53, 1.44), (0.09, 0.03, 0.08), "trim", 8, 4))  # brow
        p.append(rod((s * 0.18, 1.5, 1.12), (s * 0.4, 1.66, 0.62), 0.09, 0.01, "trim", 6))
        p.append(rod((s * 0.1, 1.2, 1.78), (s * 0.1, 1.04, 1.76), 0.035, 0.005, "shirt", 5))
        p.append(rod((s * 0.12, 1.06, 1.62), (s * 0.12, 1.19, 1.62), 0.03, 0.004, "shirt", 5))
        p.append(ellip((s * 0.08, 1.37, 1.92), (0.03, 0.025, 0.02), "dark", 6, 4))  # nostril
    return piece("FigureheadSerpent", p, 35)


def figurehead_eagle():
    p = []
    neck(p, crest=False)
    p.append(ellip((0, 1.36, 1.28), (0.27, 0.27, 0.32), "trim", 12, 8))
    # Hooked beak.
    p.append(rod((0, 1.4, 1.45), (0, 1.33, 1.86), 0.16, 0.06, "trim", 10))
    p.append(rod((0, 1.33, 1.86), (0, 1.14, 1.9), 0.06, 0.01, "trim", 8))
    p.append(rod((0, 1.24, 1.45), (0, 1.22, 1.72), 0.1, 0.03, "trim", 8))
    for s in (-1, 1):
        p.append(ellip((s * 0.21, 1.46, 1.45), (0.06, 0.06, 0.06), "dark", 8, 5))
        p.append(ellip((s * 0.2, 1.52, 1.45), (0.1, 0.035, 0.1), "trim", 8, 4))  # stern brow
        # Folded wings along the neck.
        p.append(ellip((s * 0.24, 0.75, 0.45), (0.07, 0.42, 0.26), "trim", 10, 8))
        for k in range(3):
            p.append(rod((s * 0.25, 0.55 - k * 0.12, 0.3 - k * 0.05), (s * 0.27, 0.2 - k * 0.12, 0.05 - k * 0.08), 0.06, 0.01, "trim", 5))
    # Swept crest feathers.
    for x, y in ((0.0, 1.6), (0.12, 1.52), (-0.12, 1.52)):
        p.append(rod((x, 1.45, 1.12), (x * 1.6, y + 0.1, 0.72), 0.08, 0.01, "trim", 6))
    return piece("FigureheadEagle", p, 35)


def figurehead_lion():
    p = []
    neck(p, crest=False)
    c = Vector((0, 1.32, 1.3))
    p.append(ellip(tuple(c), (0.3, 0.3, 0.3), "trim", 12, 8))
    # Spiky mane all around the face.
    for k in range(14):
        a = k * 2 * math.pi / 14
        d = Vector((math.cos(a), math.sin(a), -0.35)).normalized()
        base = c + Vector((0, 0, -0.05))
        p.append(rod(tuple(base), tuple(base + d * 0.6), 0.16, 0.02, "trim", 6))
    p.append(ellip((0, 1.2, 1.56), (0.2, 0.14, 0.16), "trim", 10, 6))
    p.append(ellip((0, 1.29, 1.7), (0.07, 0.05, 0.04), "dark", 8, 4))
    p.append(obox((0, 1.08, 1.62), (0.18, 0.05, 0.06), "dark"))
    for s in (-1, 1):
        p.append(ellip((s * 0.12, 1.42, 1.54), (0.05, 0.05, 0.04), "dark", 8, 5))
        p.append(ellip((s * 0.12, 1.47, 1.55), (0.08, 0.025, 0.05), "trim", 8, 4))
        p.append(ellip((s * 0.24, 1.58, 1.3), (0.08, 0.09, 0.05), "trim", 8, 5))
    return piece("FigureheadLion", p, 35)


def figurehead_scroll():
    """Merchants carry a plain carved scroll."""
    p = []
    p.append(rod((0, -0.25, -0.35), (0, 0.6, 0.3), 0.27, 0.2, "trim", 10))
    p.append(rod((0, 0.6, 0.3), (0, 0.95, 0.8), 0.2, 0.14, "trim", 10))
    p.append(ring((0, 1.0, 0.95), (1, 0, 0), 0.22, 0.09, "trim", 16, 6))
    p.append(ring((0, 1.0, 0.95), (1, 0, 0), 0.08, 0.06, "trim", 12, 5))
    for s in (-1, 1):
        p.append(ring((s * 0.2, 0.0, -0.05), (1, 0, 0), 0.17, 0.055, "trim", 14, 5))
        p.append(ellip((s * 0.12, 0.55, 0.3), (0.05, 0.28, 0.12), "trim", 8, 6))
    return piece("FigureheadScroll", p, 35)


# ---------------------------------------------------------------- sail emblems
# Flat shapes in the sail's plane (x across, y up, inside -0.5..0.5). ShipBuilder bends them
# over the billowed sail. Slots: emblem (base), sail (cut-outs in sail colour), emblem2 (on top).


def emblem_skull():
    p = []
    for a, b in (((-0.46, -0.44), (0.46, 0.12)), ((0.46, -0.44), (-0.46, 0.12))):
        p.append(flat(bar(a[0], a[1], b[0], b[1], 0.1), "emblem"))
        for e in (a, b):
            for off in (-0.04, 0.04):
                p.append(flat(circle(e[0] + off, e[1] + off * (1 if e[0] * e[1] > 0 else -1), 0.055, 12), "emblem"))
    p.append(flat(circle(0, 0.1, 0.31, 24), "emblem"))
    p.append(flat([(-0.2, -0.05), (0.2, -0.05), (0.18, -0.32), (-0.18, -0.32)], "emblem"))
    for x in (-0.12, 0.12):
        p.append(flat(circle(x, 0.08, 0.085, 14), "sail"))
    p.append(flat([(0, -0.03), (0.045, -0.12), (-0.045, -0.12)], "sail"))
    for x in (-0.09, 0.0, 0.09):
        p.append(flat([(x - 0.012, -0.3), (x + 0.012, -0.3), (x + 0.012, -0.17), (x - 0.012, -0.17)], "sail"))
    return piece("EmblemSkull", p, 1)


def emblem_eagle():
    p = []
    wing = [(0.05, 0.12), (0.18, 0.3), (0.3, 0.42), (0.47, 0.46), (0.42, 0.34), (0.49, 0.26), (0.42, 0.18),
            (0.47, 0.08), (0.37, 0.04), (0.4, -0.06), (0.28, -0.04), (0.06, -0.05)]
    p.append(flat(wing, "emblem"))
    p.append(flat(mirror(wing), "emblem"))
    p.append(flat([(x * 0.11, 0.02 + y * 0.24) for x, y in circle(0, 0, 1.0, 16)], "emblem"))
    p.append(flat(circle(0, 0.28, 0.095, 14), "emblem"))
    p.append(flat([(0.05, 0.31), (0.17, 0.27), (0.12, 0.2), (0.05, 0.24)], "emblem"))
    p.append(flat([(-0.08, -0.18), (0.08, -0.18), (0.15, -0.44), (0.05, -0.36), (0.0, -0.46), (-0.05, -0.36), (-0.15, -0.44)], "emblem"))
    p.append(flat(circle(0.035, 0.3, 0.022, 8), "sail"))
    return piece("EmblemEagle", p, 1)


def emblem_lion():
    p = []
    star = []
    for i in range(28):
        r = 0.48 if i % 2 == 0 else 0.37
        a = math.pi / 2 + i * 2 * math.pi / 28
        star.append((r * math.cos(a), r * math.sin(a)))
    p.append(flat(star, "emblem"))
    p.append(flat(circle(0, -0.02, 0.27, 22), "sail"))
    for x in (-0.11, 0.11):
        p.append(flat(circle(x, 0.06, 0.045, 10), "emblem2"))
    p.append(flat([(-0.08, -0.04), (0.08, -0.04), (0.0, -0.13)], "emblem2"))
    p.append(flat([(-0.012, -0.12), (0.012, -0.12), (0.012, -0.2), (-0.012, -0.2)], "emblem2"))
    p.append(flat([(-0.14, -0.2), (0.14, -0.2), (0.1, -0.23), (-0.1, -0.23)], "emblem2"))
    return piece("EmblemLion", p, 1)


def emblem_rhino():
    p = []
    head = [(-0.46, 0.12), (-0.32, 0.28), (-0.06, 0.3), (0.1, 0.24), (0.25, 0.12), (0.38, 0.04), (0.47, -0.06),
            (0.42, -0.16), (0.2, -0.18), (0.04, -0.3), (-0.2, -0.33), (-0.42, -0.2)]
    p.append(flat(head, "emblem"))
    p.append(flat([(0.27, 0.07), (0.44, 0.44), (0.42, 0.0)], "emblem"))
    p.append(flat([(0.1, 0.2), (0.2, 0.38), (0.22, 0.14)], "emblem"))
    p.append(flat([(-0.16, 0.27), (-0.1, 0.45), (-0.02, 0.27)], "emblem"))
    p.append(flat(circle(0.06, 0.08, 0.035, 10), "sail"))
    p.append(flat(bar(-0.3, -0.05, -0.1, 0.02, 0.025), "sail"))
    p.append(flat(bar(-0.32, -0.14, -0.12, -0.08, 0.025), "sail"))
    return piece("EmblemRhino", p, 1)


def emblem_coin():
    p = []
    p.append(flat(circle(0, 0, 0.44, 28), "emblem"))
    p.append(flat(circle(0, 0, 0.35, 28), "sail"))
    p.append(flat(circle(0, 0, 0.29, 28), "emblem2"))
    return piece("EmblemCoin", p, 1)


def ram_head():
    """Iron ram with a rhino horn, nose along +Z (tip at z = 1.4)."""
    p = []
    p.append(rod((0, 0, -1.2), (0, 0, 0.6), 0.72, 0.6, "iron", 14))
    p.append(rod((0, 0, 0.6), (0, -0.05, 1.4), 0.6, 0.07, "iron", 14))
    p.append(ring((0, 0, -1.0), (0, 0, 1), 0.72, 0.1, "iron", 16, 5))
    p.append(ring((0, 0, 0.1), (0, 0, 1), 0.68, 0.07, "iron", 16, 5))
    p.append(rod((0, 0.42, 0.25), (0, 1.25, 0.85), 0.3, 0.03, "trim", 10))
    p.append(rod((0, 0.5, -0.4), (0, 0.95, -0.2), 0.2, 0.02, "trim", 8))
    for s in (-1, 1):
        p.append(ellip((s * 0.42, 0.28, 0.45), (0.08, 0.08, 0.08), "trim", 8, 5))
    return piece("RamHead", p, 35)


def baluster():
    p = []
    p.append(rod((0, 0, 0), (0, 0.12, 0), 0.06, 0.06, "trim", 8))
    p.append(ellip((0, 0.33, 0), (0.07, 0.19, 0.07), "trim", 8, 6))
    p.append(rod((0, 0.48, 0), (0, 0.8, 0), 0.04, 0.035, "trim", 8))
    p.append(obox((0, 0.82, 0), (0.1, 0.06, 0.1), "trim"))
    return piece("Baluster", p, 50)


ALL = (cannon, mortar, swivel_gun, gunport, stern_castle, forecastle, crows_nest, yard, mast, wheel,
       lantern, figurehead_serpent, figurehead_eagle, figurehead_lion, figurehead_scroll,
       ram_head, baluster, emblem_skull, emblem_eagle, emblem_lion, emblem_rhino, emblem_coin)

if __name__ == "__main__":
    OUT = out_path("ShipKit.fbx")
    reset()
    for build in ALL:
        build()
    export(OUT)
