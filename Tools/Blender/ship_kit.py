"""
Builds the ship part kit (cannons, gunports, castles, rigging pieces, figurehead...)
and exports it as one FBX for Unity. Every piece is written in Unity coordinates
(x right, y up, z forward) and converted on the way in, so the numbers below match
the ones in ShipBuilder.cs.

Run headless:
  blender --background --factory-startup --python Tools/Blender/ship_kit.py -- <out.fbx>

Material slot names (hull, hullDark, accent, trim, deck, wood, woodLight, iron, rope, dark, glow) are
mapped to the ship's own colours by ShipKit.cs, so one kit serves every navy.
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit_common import *  # noqa: E402,F401,F403
from kit_common import B, PIECES, _finish_prim, bmesh, bpy  # noqa: E402

# ---------------------------------------------------------------- pieces


def cannon():
    """Ship's gun on a truck carriage. Barrel along +Z, axis at y = 0, muzzle tip at z = 1.36; wheels rest at y = -0.55."""
    p = []
    f = (0, 0, 1)
    # Barrel turned in one piece: cascabel knob, breech rings, reinforces, chase, swelled muzzle, a real bore.
    p.append(lathe((0, 0, 0), f, [(-0.93, 0.03), (-0.9, 0.09), (-0.83, 0.115), (-0.76, 0.09), (-0.71, 0.07), (-0.66, 0.13), (-0.62, 0.24),
                                  (-0.6, 0.31), (-0.52, 0.31), (-0.5, 0.275), (0.08, 0.255), (0.1, 0.28), (0.17, 0.28), (0.19, 0.235),
                                  (0.6, 0.21), (0.62, 0.225), (0.68, 0.225), (0.7, 0.2), (1.14, 0.175), (1.2, 0.2), (1.29, 0.25), (1.36, 0.235),
                                  (1.36, 0.14), (1.05, 0.12)], "iron", 14, cap=False))
    p.append(rod((0, 0, 1.06), (0, 0, 1.07), 0.125, 0.125, "dark", 10))
    for z, r in ((-0.56, 0.325), (0.135, 0.295), (1.29, 0.262)):
        p.append(lathe((0, 0, 0), f, [(z - 0.03, r - 0.05), (z - 0.03, r), (z + 0.03, r), (z + 0.03, r - 0.05)], "trim", 14, cap=False))
    p.append(bx((0, 0.29, -0.4), (0.09, 0.06, 0.14), "trim"))                 # vent field
    for s in (-1, 1):                                                          # dolphins (lifting loops)
        p.append(sweep([(s * 0.09, 0.22, 0.0), (s * 0.09, 0.33, 0.03), (s * 0.09, 0.33, 0.12), (s * 0.09, 0.21, 0.17)], [0.028] * 4, "trim", 5))
    p.append(rod((-0.4, -0.02, 0.1), (0.4, -0.02, 0.1), 0.075, 0.075, "iron", 10))
    # Carriage: stepped cheeks, iron capsquares, axles, solid trucks with iron tyres and gold hubs, a quoin.
    for s in (-1, 1):
        x = s * 0.3
        p.append(bx((x, -0.22, 0.13), (0.11, 0.34, 0.72), "wood"))
        p.append(bx((x, -0.27, -0.36), (0.11, 0.24, 0.34), "wood"))
        p.append(bx((x, -0.32, -0.62), (0.11, 0.14, 0.24), "wood"))
        p.append(bx((x, 0.05, 0.1), (0.13, 0.05, 0.3), "iron", ch=0.012))
        p.append(bx((x + s * 0.045, -0.2, 0.34), (0.05, 0.32, 0.07), "iron", ch=0.01))
        for y, z in ((-0.12, -0.02), (-0.26, -0.3), (-0.12, 0.24)):
            p.append(stud((x + s * 0.055, y, z), (s, 0, 0), 0.032, "trim", 6))
        for z in (-0.5, 0.36):
            p.append(lathe((s * 0.33, -0.37, z), (s, 0, 0), [(0, 0.15), (0, 0.18), (0.1, 0.18), (0.1, 0.13), (0.085, 0.06), (0.13, 0.055), (0.135, 0.02)], "woodLight", 12))
            p.append(lathe((s * 0.33, -0.37, z), (s, 0, 0), [(0.025, 0.17), (0.025, 0.187), (0.075, 0.187), (0.075, 0.17)], "iron", 12, cap=False))
            p.append(stud((s * 0.46, -0.37, z), (s, 0, 0), 0.05, "trim", 6))
    for z in (-0.5, 0.36):
        p.append(bx((0, -0.38, z), (0.66, 0.12, 0.14), "wood"))
    p.append(bx((0, -0.3, -0.08), (0.52, 0.07, 0.9), "wood"))
    p.append(bx((0, -0.24, -0.45), (0.24, 0.1, 0.34), "woodLight", up=(0, 1, 0.22), fwd=(0, -0.22, 1)))
    return piece("Cannon", p, 38)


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
    """Framed port, facing +Z; opening 0.72 x 0.6. The lid is planked, strapped and propped open."""
    p = [bx((0, 0, 0), (0.74, 0.62, 0.12), "dark", ch=0.005)]
    for y, h in ((-0.36, 0.12), (0.36, 0.12)):
        p.append(bx((0, y, 0.05), (1.0, h, 0.2), "trim", ch=0.03))
    for x in (-0.43, 0.43):
        p.append(bx((x, 0, 0.04), (0.12, 0.62, 0.17), "trim", ch=0.03))
        for y in (-0.36, 0.36):
            p.append(stud((x, y, 0.15), (0, 0, 1), 0.035, "iron", 6))
    a = math.radians(48)
    d = Vector((0, math.sin(a), math.cos(a)))
    n = Vector((0, -d[2], d[1]))
    hinge = Vector((0, 0.43, 0.13))
    for i in range(3):   # planks run across the lid
        p.append(bx(tuple(hinge + d * (0.12 + i * 0.215)), (0.86, 0.205, 0.075), "accent", up=tuple(d), fwd=tuple(-n), ch=0.018))
    for x in (-0.26, 0.26):
        p.append(bx(tuple(Vector((x, 0, 0)) + hinge + d * 0.32 - n * 0.045), (0.09, 0.62, 0.03), "iron", up=tuple(d), fwd=tuple(-n), ch=0.008))
        p.append(rod((x - 0.07, hinge[1], hinge[2]), (x + 0.07, hinge[1], hinge[2]), 0.04, 0.04, "iron", 7))
    return piece("Gunport", p, 30)


def arched_window(p, c, w, h, out, side=(1, 0, 0), lights=2, sill=True):
    """A lit window with an arched carved frame, glazing bars and a sill. out: facing; side: its horizontal."""
    c, out, side = Vector(c), Vector(out).normalized(), Vector(side).normalized()
    up = Vector((0, 1, 0))

    def at(x, y, z=0.0):
        return tuple(c + side * x + up * y + out * z)

    def slab(k, z0, z1, m):
        pts = [(-w * k, -h * 0.5 * (2 * k)), (w * k, -h * 0.5 * (2 * k))]
        r = w * k
        base = h * 0.5 - w * 0.5
        pts += [(r * math.cos(t), base + r * 0.8 * math.sin(t)) for t in [math.pi * i / 8 for i in range(9)]]
        me = bpy.data.meshes.new("arch")
        bm = bmesh.new()
        lo = [bm.verts.new(B(at(x, y, z0))) for x, y in pts]
        hi = [bm.verts.new(B(at(x * 0.97, y * 0.985, z1))) for x, y in pts]
        bm.faces.new(hi)
        for i in range(len(pts)):
            j = (i + 1) % len(pts)
            bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(me)
        bm.free()
        o = bpy.data.objects.new("arch", me)
        bpy.context.collection.objects.link(o)
        p.append(_finish_prim(o, m))
    slab(0.66, -0.02, 0.09, "trim")
    slab(0.5, 0.0, 0.115, "glow")
    for i in range(1, lights):
        p.append(bx(at(-w * 0.5 + w * i / lights, 0.02 * h, 0.12), (0.045, h * 1.0, 0.04), "trim", fwd=tuple(out), ch=0.008))
    for y in (-0.2, 0.14):
        p.append(bx(at(0, y * h, 0.12), (w * 0.98, 0.04, 0.04), "trim", fwd=tuple(out), ch=0.008))
    if sill:
        p.append(bx(at(0, -h * 0.5 - 0.09, 0.1), (w * 1.5, 0.12, 0.2), "trim", fwd=tuple(out), ch=0.03))
    p.append(stud(at(0, h * 0.5 + w * 0.08, 0.08), tuple(out), 0.09, "trim", 8))   # keystone


def strap_door(p, c, w, h, out=(0, 0, -1)):
    """A plank door with iron straps, a ring handle and an arched-looking stepped frame."""
    c, o = Vector(c), Vector(out)
    side = Vector((o[2], 0, -o[0]))
    for i in range(4):
        x = -w * 0.5 + w * (i + 0.5) / 4
        p.append(bx(tuple(c + side * x + o * 0.05), (w / 4 * 0.94, h, 0.08), "woodLight" if i % 2 else "wood", fwd=out, ch=0.018))
    for y in (-0.3, 0.28):
        p.append(bx(tuple(c + Vector((0, y * h, 0)) + o * 0.1), (w * 0.94, 0.1, 0.04), "iron", fwd=out, ch=0.01))
        for x in (-0.36, 0.0, 0.36):
            p.append(stud(tuple(c + side * (x * w) + Vector((0, y * h, 0)) + o * 0.115), out, 0.035, "trim", 6))
    p.append(ring(tuple(c + side * (w * 0.3) + o * 0.13), out, 0.07, 0.018, "trim", 10, 5))
    for s in (-1, 1):
        p.append(bx(tuple(c + side * (s * (w * 0.5 + 0.08)) + o * 0.06), (0.16, h + 0.1, 0.18), "trim", fwd=out, ch=0.035))
    p.append(bx(tuple(c + Vector((0, h * 0.5 + 0.1, 0)) + o * 0.08), (w + 0.46, 0.2, 0.22), "trim", fwd=out, ch=0.05))


def castle_walls(p, W, H, L, shrink, rows, open_front=None):
    """Lapped planks on a leaning box, heavy corner posts, and mouldings. Centred on the origin, metres."""
    hb, ht = W * 0.5, W * 0.5 * shrink
    slope = (hb - ht) / H

    def hw(y):
        return hb - slope * (y + H * 0.5)
    b = -H * 0.5
    p.append(hexa([(-hb + 0.1, b, -L / 2 + 0.1), (hb - 0.1, b, -L / 2 + 0.1), (hb - 0.1, b, L / 2 - 0.1), (-hb + 0.1, b, L / 2 - 0.1)],
                  [(-ht + 0.1, -b, -L / 2 + 0.1), (ht - 0.1, -b, -L / 2 + 0.1), (ht - 0.1, -b, L / 2 - 0.1), (-ht + 0.1, -b, L / 2 - 0.1)], "hullDark"))
    ph = H / rows
    for i in range(rows):
        y = b + (i + 0.5) * ph
        m = "hullDark" if i == 0 else "accent" if i == rows - 1 else "hull"
        for s in (-1, 1):   # sides, each plank tipped out at its foot
            p.append(bx((s * (hw(y) - 0.02), y, 0), (0.12, ph * 1.02, L - 0.1), m, up=(-s * (slope + 0.12), 1, 0), ch=0.025))
        p.append(bx((0, y, -L / 2 + 0.04), (hw(y) * 2 - 0.1, ph * 1.02, 0.12), m, up=(0, 1, 0.12), fwd=(0, -0.12, 1), ch=0.025))
    n = max(6, int(W / 0.62))   # upright planks on the bulkhead you see from the deck
    for i in range(n):
        x = -hb + 0.1 + (W - 0.2) * (i + 0.5) / n
        p.append(bx((x * (1 + shrink) * 0.5, 0, (L / 2 - 0.02) * (1 if open_front is None else open_front)), ((W - 0.2) / n * 0.95, H - 0.05, 0.09 + 0.02 * (i % 2)), "wood" if i % 3 else "woodLight", ch=0.02))
    for sx in (-1, 1):
        for sz in (-1, 1):
            p.append(bx((sx * (hw(0) + 0.0), 0, sz * (L / 2 - 0.05)), (0.34, H + 0.04, 0.34), "hullDark", up=(-sx * slope, 1, 0), ch=0.06))
            p.append(bx((sx * hw(H * 0.36), H * 0.36, sz * (L / 2 - 0.05)), (0.42, 0.14, 0.42), "trim", ch=0.04))
    return hw


def cornice(p, y, hw, L, h, out, material="trim"):
    """A moulding round all four sides."""
    w = hw(y) * 2 + out * 2
    for s in (-1, 1):
        p.append(bx((s * (hw(y) + out * 0.5 - 0.06), y, 0), (out + 0.12, h, L + out * 2), material, ch=min(h, out) * 0.35))
        p.append(bx((0, y, s * (L / 2 + out * 0.5 - 0.06)), (w, h, out + 0.12), material, ch=min(h, out) * 0.35))


CASTLE = (8.0, 3.0, 6.2)


def stern_castle():
    """The captain's quarters, scaled by ShipBuilder from a unit box. Aft face is -z; the door faces the waist (+z).
    The hull's own transom hides the lower half of the aft face, so the windows sit high."""
    W, H, L = CASTLE
    p = []
    hw = castle_walls(p, W, H, L, 0.92, 6)
    cornice(p, H * 0.5 - 0.09, hw, L, 0.2, 0.2)
    cornice(p, H * 0.5 - 0.27, hw, L, 0.1, 0.1)
    cornice(p, -H * 0.5 + 0.12, hw, L, 0.16, 0.12)
    aft = -L / 2 - 0.02
    # Stern gallery: five tall lit windows between fluted pilasters.
    for i in range(5):
        x = (i - 2) * 1.32
        arched_window(p, (x, 0.42, aft), 0.8, 1.15, (0, 0, -1), lights=2)
    for i in range(6):
        x = (i - 2.5) * 1.32
        p.append(bx((x, 0.42, aft - 0.08), (0.17, 1.6, 0.18), "trim", ch=0.04))
        p.append(bx((x, 1.12, aft - 0.11), (0.3, 0.16, 0.26), "trim", ch=0.05))
        p.append(bx((x, -0.36, aft - 0.11), (0.3, 0.14, 0.26), "trim", ch=0.05))
    # Side cabin windows, and quarter galleries bulging out at the stern corners.
    for s in (-1, 1):
        for z in (-0.15, 1.05, 2.25):
            arched_window(p, (s * (hw(0.3) + 0.05), 0.3, z), 0.55, 0.85, (s, 0, 0), side=(0, 0, 1), lights=2)
        gz, gx = -2.05, hw(0.2)
        prof = [(-0.95, 0.12), (-0.8, 0.3), (-0.5, 0.56), (-0.42, 0.66), (-0.3, 0.6), (0.72, 0.56), (0.78, 0.7), (0.9, 0.7), (0.98, 0.5), (1.2, 0.3), (1.32, 0.1), (1.5, 0.05)]
        for (y0, r0), (y1, r1) in zip(prof, prof[1:]):
            m = "hull" if (y0, y1) == (-0.3, 0.72) else "hullDark" if y0 >= 0.9 else "trim"
            p.append(lathe((s * (gx - 0.1), 0, gz), (0, 1, 0), [(y0, r0), (y1, r1)], m, 8, cap=False))
        p.append(ellip((s * (gx - 0.1), 1.55, gz), (0.09, 0.12, 0.09), "trim", 8, 6))
        for a in (-52, 0, 52):
            r = math.radians(a)
            o = (s * math.cos(r), 0, math.sin(r))
            c = (s * (gx - 0.1) + o[0] * 0.54, 0.2, gz + o[2] * 0.54)
            p.append(bx(c, (0.3, 0.74, 0.08), "trim", fwd=o, ch=0.03))
            p.append(bx((c[0] + o[0] * 0.03, 0.2, c[2] + o[2] * 0.03), (0.2, 0.62, 0.06), "glow", fwd=o, ch=0.02))
            p.append(bx((c[0] + o[0] * 0.065, 0.2, c[2] + o[2] * 0.065), (0.2, 0.035, 0.03), "trim", fwd=o, ch=0.005))
    # The waist bulkhead: the great cabin door with a lit window either side.
    strap_door(p, (0, -0.4, L / 2 + 0.03), 1.15, 1.9, out=(0, 0, 1))
    for s in (-1, 1):
        arched_window(p, (s * 1.35, -0.1, L / 2 + 0.03), 0.6, 0.85, (0, 0, 1), lights=2)
    return rescale(piece("SternCastle", p, 32), CASTLE)


FORE = (6.0, 1.9, 4.5)


def forecastle():
    """Scaled from a unit box like the stern castle; its doors face the waist (-z)."""
    W, H, L = FORE
    p = []
    hw = castle_walls(p, W, H, L, 0.94, 4, open_front=-1)
    cornice(p, H * 0.5 - 0.08, hw, L, 0.18, 0.18)
    cornice(p, H * 0.5 - 0.23, hw, L, 0.08, 0.09)
    cornice(p, -H * 0.5 + 0.1, hw, L, 0.14, 0.1)
    for s in (-1, 1):
        strap_door(p, (s * 1.35, -0.1, -L / 2 - 0.05), 0.85, 1.3)
        # Knightheads and catheads at the bow corners, with a carved face plate and the anchor tackle's sheaves.
        p.append(bx((s * (hw(0.4) + 0.42), 0.62, L / 2 - 0.45), (1.2, 0.26, 0.28), "woodLight", up=(-s * 0.18, 1, 0), ch=0.04))
        p.append(bx((s * (hw(0.4) + 1.0), 0.73, L / 2 - 0.45), (0.1, 0.36, 0.38), "trim", ch=0.04))
        p.append(stud((s * (hw(0.4) + 1.05), 0.73, L / 2 - 0.45), (s, 0, 0), 0.12, "trim", 8))
        p.append(bx((s * (hw(0) + 0.2), 0.35, L / 2 - 0.45), (0.3, 0.5, 0.2), "wood", up=(-s * 0.8, 1, 0), ch=0.04))
    arched_window(p, (0, 0.05, -L / 2 - 0.04), 0.6, 0.75, (0, 0, -1), lights=2)
    return rescale(piece("Forecastle", p, 32), FORE)


def stern_gallery():
    """The carved transom, facing -z: lit windows, a shell crest and scrolls. 6 wide, y = 0 at the rail down to -2.5."""
    p = []
    z = -0.05
    p.append(bx((0, -0.12, z - 0.06), (6.0, 0.26, 0.3), "trim", ch=0.07))
    p.append(bx((0, -0.34, z - 0.02), (5.8, 0.12, 0.2), "accent", ch=0.03))
    for x in (-1.95, -1.05, 1.05, 1.95):
        arched_window(p, (x, -1.0, z), 0.56, 0.72, (0, 0, -1), lights=2)
    for x in (-2.42, -1.5, -0.62, 0.62, 1.5, 2.42):
        p.append(bx((x, -0.98, z - 0.05), (0.15, 1.1, 0.16), "trim", ch=0.04))
    # Shell crest in the middle: ribs fanning out of a boss.
    p.append(ellip((0, -1.15, z - 0.05), (0.52, 0.52, 0.09), "accent", 16, 6))
    for k in range(9):
        a = math.radians(-8 + k * 24.5)
        d = (math.cos(a), math.sin(a), 0)
        p.append(sweep([(0, -1.2, z - 0.12), (d[0] * 0.28, -1.2 + d[1] * 0.28, z - 0.2), (d[0] * 0.55, -1.2 + d[1] * 0.55, z - 0.12)], [0.03, 0.075, 0.05], "trim", 6))
    p.append(ellip((0, -1.22, z - 0.16), (0.16, 0.16, 0.12), "trim", 10, 6))
    p.append(bx((0, -1.72, z - 0.05), (5.0, 0.14, 0.2), "trim", ch=0.04))
    # Name board and scrolls below.
    p.append(bx((0, -1.98, z - 0.03), (2.3, 0.3, 0.14), "hullDark", ch=0.04))
    for s in (-1, 1):
        p += spiral((s * 1.5, -2.02, z - 0.08), 0.26, 1.4, 0.065, "trim", start=math.pi / 2, flip=-s)
        p += spiral((s * 2.62, -0.62, z - 0.1), 0.24, 1.4, 0.06, "trim", start=-math.pi / 2, flip=s)
        p.append(sweep([(s * 1.55, -1.77, z - 0.08), (s * 2.0, -1.95, z - 0.08), (s * 2.35, -1.8, z - 0.08)], [0.05, 0.06, 0.02], "trim", 6))
    return piece("SternGallery", p, 35)


def rudder():
    """Hung on the transom, origin at its head, blade down to y = -3.6 and aft (-z)."""
    p = []
    for i in range(3):
        p.append(bx((0, -1.9 - i * 0.05, -0.2 - i * 0.34), (0.24, 3.4 - i * 0.3, 0.32), "hullDark" if i % 2 else "wood", ch=0.04))
    p.append(bx((0, 0.0, -0.2), (0.3, 0.7, 0.36), "wood", ch=0.05))
    for y in (-0.6, -1.7, -2.8):
        p.append(bx((0, y, -0.46), (0.3, 0.13, 0.98), "iron", ch=0.02))
        p.append(rod((0, y - 0.12, 0.02), (0, y + 0.12, 0.02), 0.09, 0.09, "iron", 8))
        for z in (-0.3, -0.7):
            for s in (-1, 1):
                p.append(stud((s * 0.15, y, z), (s, 0, 0), 0.04, "trim", 6))
    return piece("Rudder", p, 32)


def stern_crest():
    """Carving that crowns the taffrail: a sunburst boss, two scrolls and finials. 4 wide, origin on the deck edge, faces -z."""
    p = []
    p.append(sweep([(-2.0, 0.5, 0), (-1.3, 0.62, 0), (-0.6, 1.1, 0), (0, 1.32, 0), (0.6, 1.1, 0), (1.3, 0.62, 0), (2.0, 0.5, 0)],
                   [0.1, 0.12, 0.13, 0.14, 0.13, 0.12, 0.1], "trim", 8))
    p.append(lathe((0, 0.72, 0.1), (0, 0, -1), [(0, 0.5), (0.1, 0.5), (0.16, 0.44), (0.16, 0.36), (0.12, 0.34)], "trim", 20))
    p.append(ellip((0, 0.72, -0.06), (0.32, 0.32, 0.1), "accent", 14, 6))
    for k in range(12):
        a = k * math.pi / 6
        p.append(rod((0.3 * math.cos(a), 0.72 + 0.3 * math.sin(a), -0.04), (0.62 * math.cos(a), 0.72 + 0.62 * math.sin(a), 0.0), 0.06, 0.015, "trim", 5))
    for s in (-1, 1):
        p += spiral((s * 1.12, 0.32, 0), 0.34, 1.5, 0.08, "trim", start=math.pi / 2, flip=-s)
        p += spiral((s * 1.86, 0.26, 0), 0.22, 1.3, 0.06, "trim", start=math.pi / 2, flip=s)
    p.append(lathe((0, 1.4, 0), (0, 1, 0), [(0, 0.1), (0.06, 0.14), (0.14, 0.08), (0.2, 0.12), (0.34, 0.09), (0.5, 0.01)], "trim", 8))
    return piece("SternCrest", p, 38)


def crows_nest():
    """A coopered fighting top: flared staves, iron hoops, a rope-bound rim, carved knees."""
    p = []
    p.append(lathe((0, -0.12, 0), (0, 1, 0), [(0, 0.3), (0, 0.98), (0.05, 1.02), (0.12, 1.02), (0.16, 0.96), (0.16, 0.3)], "woodLight", 16))
    n = 14
    for k in range(n):
        a = k * 2 * math.pi / n
        d = (math.cos(a), 0, math.sin(a))
        p.append(bx((d[0] * 0.92, 0.36, d[2] * 0.92), (0.4, 0.72, 0.08), "wood" if k % 2 else "woodLight", up=(d[0] * 0.16, 1, d[2] * 0.16), fwd=d, ch=0.02))
    for y, r in ((0.14, 0.935), (0.5, 0.995)):
        p.append(lathe((0, y, 0), (0, 1, 0), [(-0.04, r - 0.05), (-0.04, r), (0.04, r + 0.012), (0.04, r - 0.05)], "iron", 20, cap=False))
    p.append(ring((0, 0.74, 0), (0, 1, 0), 0.985, 0.075, "trim", 24, 6))
    for k in range(8):
        a = k * math.pi / 4 + 0.2
        p.append(stud((1.05 * math.cos(a), -0.05, 1.05 * math.sin(a)), (math.cos(a), 0, math.sin(a)), 0.05, "trim", 6))
    for k in range(6):
        a = k * math.pi / 3
        c, q = math.cos(a), math.sin(a)
        p.append(sweep([(0.22 * c, -1.15, 0.22 * q), (0.36 * c, -0.75, 0.36 * q), (0.62 * c, -0.4, 0.62 * q), (0.92 * c, -0.13, 0.92 * q)], [0.05, 0.075, 0.08, 0.06], "wood", 6))
    p.append(lathe((0, -1.2, 0), (0, 1, 0), [(0, 0.3), (0.0, 0.36), (0.12, 0.36), (0.12, 0.3)], "iron", 12, cap=False))
    return piece("CrowsNest", p, 38)


def yard():
    """Along X, half length 1, radius 0.5 at the middle (ShipBuilder stretches x by ~7 m, y and z by ~0.35 m)."""
    p = []
    xax = (1, 0, 0)
    p.append(lathe((0, 0, 0), xax, [(-1.0, 0.24), (-0.6, 0.38), (-0.2, 0.5), (0.2, 0.5), (0.6, 0.38), (1.0, 0.24)], "wood", 10))
    for s in (-1, 1):
        p.append(lathe((s * 0.985, 0, 0), (s, 0, 0), [(0, 0.24), (0.005, 0.36), (0.035, 0.38), (0.045, 0.2), (0.07, 0.24), (0.085, 0.1)], "trim", 10))
        for x, r in ((0.22, 0.56), (0.45, 0.5), (0.7, 0.42)):
            p.append(lathe((s * x, 0, 0), xax, [(-0.012, r - 0.12), (-0.012, r), (0.012, r), (0.012, r - 0.12)], "iron", 10, cap=False))
        # Studding-sail boom in its irons.
        p.append(rod((s * 0.42, 0.72, 0.3), (s * 1.08, 0.62, 0.3), 0.2, 0.14, "woodLight", 7))
        for x in (0.5, 0.86):
            p.append(lathe((s * x, 0.7, 0.3), xax, [(-0.008, 0.16), (-0.008, 0.28), (0.008, 0.28), (0.008, 0.16)], "iron", 8, cap=False))
    for x in (-0.035, 0, 0.035):   # the sling: rope turns round the middle
        p.append(lathe((x, 0, 0), xax, [(-0.015, 0.48), (-0.01, 0.62), (0.01, 0.62), (0.015, 0.48)], "rope", 10, cap=False))
    return piece("Yard", p, 40)


def mast():
    """y from -1 to 1, radius 0.5 to 0.3 (stretched ~12x in y): iron hoops, rope wooldings and a gilded truck."""
    up = (0, 1, 0)

    def r(y):
        return 0.5 - 0.1 * (y + 1)
    p = [lathe((0, 0, 0), up, [(y, r(y)) for y in (-1, -0.6, -0.2, 0.2, 0.6, 0.985)], "woodLight", 12)]
    for y in (-0.88, -0.45, 0.42, 0.86):
        p.append(lathe((0, y, 0), up, [(-0.008, r(y) - 0.05), (-0.008, r(y) + 0.06), (0.008, r(y) + 0.06), (0.008, r(y) - 0.05)], "iron", 12, cap=False))
    for y in (-0.7, -0.25):
        for k in range(3):
            q = y + k * 0.011
            p.append(lathe((0, q, 0), up, [(-0.005, r(q) - 0.03), (-0.003, r(q) + 0.07), (0.003, r(q) + 0.07), (0.005, r(q) - 0.03)], "rope", 12, cap=False))
    p.append(lathe((0, 0.98, 0), up, [(0, 0.3), (0.004, 0.46), (0.014, 0.52), (0.024, 0.46), (0.03, 0.2), (0.032, 0.03)], "trim", 10))
    return piece("Mast", p, 40)


def mast_foot():
    """Mast collar and fife rail: belaying pins with coiled lines. Origin on the deck at the mast."""
    p = [lathe((0, 0, 0), (0, 1, 0), [(0, 0.78), (0.1, 0.78), (0.16, 0.7), (0.16, 0.6), (0.34, 0.52), (0.4, 0.42)], "wood", 8)]
    p.append(lathe((0, 0.2, 0), (0, 1, 0), [(0, 0.5), (0, 0.62), (0.07, 0.6), (0.07, 0.5)], "iron", 12, cap=False))
    for sx in (-1, 1):
        for sz in (-1, 1):
            p.append(lathe((sx * 1.0, 0, sz * 0.7), (0, 1, 0), [(0, 0.13), (0.1, 0.13), (0.16, 0.08), (0.45, 0.12), (0.75, 0.08), (0.86, 0.12), (1.04, 0.12), (1.1, 0.05)], "wood", 8))
        p.append(bx((sx * 1.0, 0.88, 0), (0.22, 0.14, 1.75), "woodLight", ch=0.035))
        for i in range(4):
            z = -0.45 + i * 0.3
            p.append(lathe((sx * 1.0, 0.66, z), (0, 1, 0), [(0, 0.025), (0.28, 0.03), (0.32, 0.055), (0.44, 0.05), (0.5, 0.02)], "trim", 6))
            # A hank of line hung on the pin.
            p.append(sweep([(sx * 1.12, 0.98, z - 0.05), (sx * 1.17, 0.7, z - 0.11), (sx * 1.15, 0.42, z), (sx * 1.17, 0.7, z + 0.11), (sx * 1.12, 0.98, z + 0.05)],
                           [0.035, 0.045, 0.05, 0.045, 0.035], "rope", 5))
    return piece("MastFoot", p, 38)


def coil(p, x, y, z, r, turns=3):
    for i in range(turns):
        p.append(ring((x, y + 0.05 + i * 0.075, z), (0, 1, 0), r - 0.025 * i, 0.05, "rope", 12, 5))


def hatch():
    """Cargo hatch: a heavy coaming with a grating over the dark hold. 2 x 1.8 m, origin on the deck."""
    p = [bx((0, 0.08, 0), (1.7, 0.1, 1.5), "dark", ch=0.005)]
    for s in (-1, 1):
        p.append(bx((s * 0.95, 0.15, 0), (0.24, 0.34, 1.9), "wood", ch=0.05))
        p.append(bx((0, 0.15, s * 0.85), (2.1, 0.34, 0.24), "wood", ch=0.05))
        for t in (-1, 1):
            p.append(bx((s * 0.95, 0.2, t * 0.85), (0.3, 0.32, 0.3), "iron", ch=0.03))
            p.append(stud((s * 0.95, 0.36, t * 0.85), (0, 1, 0), 0.06, "trim", 7))
    for i in range(6):
        p.append(bx((-0.7 + i * 0.28, 0.26, 0), (0.09, 0.09, 1.5), "woodLight", ch=0.015))
    for i in range(5):
        p.append(bx((0, 0.28, -0.58 + i * 0.29), (1.68, 0.09, 0.09), "woodLight", ch=0.015))
    coil(p, 1.35, 0, 0.55, 0.26)
    return piece("Hatch", p, 32)


def stair():
    """Companion ladder up to a castle deck: unit height (scaled in y), foot at z = 0.95, head at z = 0. 0.95 wide."""
    p = []
    n = 6
    for i in range(n):
        y = (i + 0.6) / n
        p.append(bx((0, y - 0.04, 0.95 * (1 - (i + 0.5) / n)), (0.86, 0.045, 0.24), "woodLight", ch=0.012))
    for s in (-1, 1):
        p.append(bx((s * 0.46, 0.49, 0.48), (0.1, 1.36, 0.22), "wood", up=(0, 1, -0.95), fwd=(0, 0.95, 1), ch=0.025))
        p.append(bx((s * 0.46, 0.2, 0.92), (0.11, 0.62, 0.12), "wood", ch=0.025))
        p.append(ellip((s * 0.46, 0.54, 0.92), (0.085, 0.045, 0.085), "trim", 8, 5))
    return piece("Stair", p, 32)


def helm_stand():
    """What the wheel turns on: two carved uprights, the rope drum, and a compass binnacle ahead. Origin on the deck under the axle (y = 1.15)."""
    p = []
    for z in (-0.22, 0.32):
        p.append(bx((0, 0.55, z), (0.3, 1.16, 0.12), "wood", ch=0.035, taper=0.75))
        p.append(bx((0, 0.06, z), (0.8, 0.14, 0.2), "wood", ch=0.035))
        for s in (-1, 1):
            p.append(sweep([(s * 0.34, 0.12, z), (s * 0.24, 0.3, z), (s * 0.14, 0.62, z)], [0.06, 0.055, 0.03], "trim", 6))
        p.append(lathe((0, 1.15, z - 0.07), (0, 0, 1), [(0, 0.15), (0.0, 0.19), (0.14, 0.19), (0.14, 0.15)], "trim", 12))
    p.append(lathe((0, 1.15, -0.16), (0, 0, 1), [(0, 0.2), (0.05, 0.13), (0.4, 0.13), (0.44, 0.2)], "woodLight", 12))
    for i in range(5):
        p.append(ring((0, 1.15, -0.06 + i * 0.065), (0, 0, 1), 0.145, 0.032, "rope", 12, 5))
    # Binnacle: a brass-hooded compass on an octagonal cabinet.
    b = (0.95, 0, 0.1)
    p.append(lathe(b, (0, 1, 0), [(0, 0.3), (0.08, 0.3), (0.12, 0.24), (0.66, 0.22), (0.7, 0.29), (0.78, 0.29)], "wood", 8))
    p.append(lathe((b[0], 0.78, b[2]), (0, 1, 0), [(0, 0.24), (0.1, 0.24), (0.2, 0.17), (0.26, 0.06), (0.32, 0.05), (0.36, 0.01)], "trim", 12))
    p.append(bx((b[0], 0.88, b[2] - 0.2), (0.2, 0.13, 0.1), "glow", ch=0.02))
    return piece("HelmStand", p, 38)


def anchor():
    """Hung under the cathead, ring at the origin, flat against the hull (thin in x), crown at y = -1.9."""
    p = [ring((0, -0.12, 0), (1, 0, 0), 0.14, 0.035, "iron", 14, 6)]
    p.append(bx((0, -1.0, 0), (0.13, 1.6, 0.15), "iron", ch=0.03))
    p.append(bx((0, -0.36, 0), (0.2, 0.2, 1.5), "wood", ch=0.05))
    for z in (-0.45, 0.45):
        p.append(bx((0, -0.36, z), (0.23, 0.23, 0.08), "iron", ch=0.02))
    for s in (-1, 1):
        p.append(sweep([(0, -1.86, 0), (0, -1.8, s * 0.3), (0, -1.58, s * 0.56), (0, -1.26, s * 0.68)], [0.1, 0.09, 0.075, 0.05], "iron", 7))
        p.append(bx((0, -1.34, s * 0.6), (0.3, 0.34, 0.06), "iron", up=(0, 1, s * 0.35), fwd=(0, -s * 0.35, 1), ch=0.02, taper=0.3))
    return piece("Anchor", p, 38)


def channel():
    """Chain-wale outside the hull: a bracketed shelf with three deadeyes and their chains. Along z, out toward +x, origin at the hull."""
    p = [bx((0.16, 0, 0), (0.46, 0.12, 1.4), "wood", ch=0.03)]
    p.append(bx((0.38, 0.0, 0), (0.06, 0.18, 1.44), "trim", ch=0.018))
    for z in (-0.5, 0.0, 0.5):
        p.append(lathe((0.26, 0.26, z), (1, 0, 0), [(-0.07, 0.08), (-0.045, 0.14), (0.045, 0.14), (0.07, 0.08)], "dark", 10))
        p.append(lathe((0.26, 0.6, z), (1, 0, 0), [(-0.07, 0.08), (-0.045, 0.14), (0.045, 0.14), (0.07, 0.08)], "dark", 10))
        for k in (-0.07, 0.0, 0.07):
            p.append(rod((0.26, 0.26, z + k), (0.26, 0.6, z + k), 0.018, 0.018, "rope", 4, cap=False))
        p.append(rod((0.28, 0.14, z), (0.05, -0.62, z * 0.94), 0.035, 0.035, "iron", 5))
        p.append(stud((0.03, -0.65, z * 0.94), (1, 0, 0), 0.075, "iron", 7))
    return piece("Channel", p, 35)


def rail_cap():
    """Handrail along z (unit length, scaled): a moulded cap at y = 0.9 and a foot rail."""
    p = [bx((0, 0.9, 0), (0.28, 0.13, 1.0), "woodLight", ch=0.035)]
    p.append(bx((0, 0.81, 0), (0.17, 0.07, 1.0), "trim", ch=0.02))
    p.append(bx((0, 0.05, 0), (0.2, 0.1, 1.0), "trim", ch=0.025))
    return piece("RailCap", p, 30)


def wheel():
    """Axle along Y (ShipBuilder tilts it fore and aft), spins about Y. Handles reach 0.9."""
    p = []
    y = (0, 1, 0)
    p.append(lathe((0, 0, 0), y, [(-0.17, 0.03), (-0.15, 0.08), (-0.1, 0.09), (-0.09, 0.17), (0.09, 0.17), (0.1, 0.09), (0.15, 0.08), (0.17, 0.03)], "trim", 14))
    # Felloe: a squared wooden rim with brass bands let into both faces.
    p.append(lathe((0, 0, 0), y, [(-0.055, 0.53), (-0.055, 0.67), (0.055, 0.67), (0.055, 0.53), (-0.055, 0.53)], "woodLight", 32, cap=False))
    for s in (-1, 1):
        p.append(lathe((0, s * 0.055, 0), y, [(-0.01, 0.575), (s * 0.014, 0.58), (s * 0.014, 0.62), (-0.01, 0.625)], "trim", 32, cap=False))
    p.append(ring((0, 0, 0), y, 0.3, 0.035, "wood", 20, 6))
    for k in range(8):
        a = k * math.pi / 4
        d = (math.cos(a), 0, math.sin(a))
        p.append(lathe((0, 0, 0), d, [(0.12, 0.04), (0.2, 0.045), (0.26, 0.03), (0.4, 0.05), (0.5, 0.03), (0.54, 0.04)], "wood", 7, cap=False))
        p.append(lathe((0, 0, 0), d, [(0.66, 0.035), (0.7, 0.03), (0.78, 0.055), (0.86, 0.045), (0.91, 0.015)], "wood", 7))
        p.append(stud((d[0] * 0.6, 0.06, d[2] * 0.6), y, 0.03, "trim", 6))
    # The king spoke: a turk's-head knot marks rudder amidships.
    p.append(ring((0.72, 0, 0), (1, 0, 0), 0.05, 0.02, "rope", 10, 5))
    return piece("Wheel", p, 40)


def lantern():
    """Great stern lantern on a scrolled bracket, origin on the rail, top at y = 1.95."""
    p = [lathe((0, 0, 0), (0, 1, 0), [(0, 0.12), (0.08, 0.12), (0.14, 0.06), (0.5, 0.05), (0.62, 0.09), (0.7, 0.05), (0.86, 0.06), (0.92, 0.2), (0.98, 0.26), (1.03, 0.26)], "trim", 8)]
    p.append(lathe((0, 1.0, 0), (0, 1, 0), [(0, 0.17), (0.24, 0.215), (0.48, 0.17)], "glow", 6))
    for k in range(6):
        a = k * math.pi / 3
        c, s = math.cos(a), math.sin(a)
        p.append(sweep([(0.2 * c, 1.0, 0.2 * s), (0.245 * c, 1.24, 0.245 * s), (0.2 * c, 1.49, 0.2 * s)], [0.025, 0.022, 0.025], "trim", 5))
    p.append(lathe((0, 1.46, 0), (0, 1, 0), [(0, 0.22), (0.02, 0.29), (0.07, 0.29), (0.1, 0.22), (0.2, 0.14), (0.26, 0.12), (0.28, 0.16), (0.32, 0.15), (0.4, 0.05), (0.44, 0.07), (0.5, 0.01)], "iron", 12))
    for s in (-1, 1):
        p += spiral((s * 0.17, 0.78, 0), 0.13, 1.2, 0.025, "trim", start=math.pi / 2, flip=-s, steps=10, verts=5)
    return piece("Lantern", p, 38)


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
    """Forged ram: a fluted iron beak with a horned brow, tip at z = 1.4, socketed over the log."""
    p = []
    f = (0, 0, 1)
    p.append(lathe((0, 0, 0), f, [(-1.2, 0.66), (-1.2, 0.76), (-1.05, 0.78), (-1.02, 0.7), (-0.2, 0.68), (-0.16, 0.76), (0.02, 0.76), (0.06, 0.68), (0.55, 0.52), (1.0, 0.27), (1.32, 0.09), (1.4, 0.02)], "iron", 16))
    for z, r in ((-1.12, 0.79), (-0.07, 0.77)):
        for k in range(10):
            a = k * math.pi / 5
            p.append(stud((r * math.cos(a) * 0.98, r * math.sin(a) * 0.98, z), (math.cos(a), math.sin(a), 0), 0.07, "trim", 6))
    for k in range(6):   # flutes running to the tip
        a = k * math.pi / 3 + math.pi / 6
        c, s = math.cos(a), math.sin(a)
        p.append(sweep([(0.66 * c, 0.66 * s, 0.05), (0.52 * c, 0.52 * s, 0.6), (0.2 * c, 0.2 * s, 1.15)], [0.09, 0.075, 0.02], "iron", 6))
    p.append(sweep([(0, 0.5, 0.2), (0, 0.85, 0.36), (0, 1.12, 0.66), (0, 1.28, 1.08)], [0.27, 0.19, 0.11, 0.015], "trim", 9))
    p.append(sweep([(0, 0.55, -0.45), (0, 0.85, -0.32), (0, 1.02, -0.08)], [0.17, 0.1, 0.012], "trim", 8))
    for s in (-1, 1):
        p.append(ellip((s * 0.45, 0.34, 0.4), (0.1, 0.1, 0.1), "glow", 9, 6))
        p.append(bx((s * 0.43, 0.47, 0.42), (0.3, 0.09, 0.34), "iron", up=(-s * 0.55, 1, 0.3), ch=0.03))
    return piece("RamHead", p, 36)


def baluster():
    """Turned rail post, 0.86 tall (RailCap sits on it)."""
    p = [lathe((0, 0.08, 0), (0, 1, 0), [(0, 0.07), (0.05, 0.1), (0.1, 0.055), (0.24, 0.105), (0.42, 0.06), (0.52, 0.042), (0.6, 0.08), (0.66, 0.05), (0.74, 0.06)], "trim", 7, cap=False)]
    return piece("Baluster", p, 50)


ALL = (cannon, mortar, swivel_gun, gunport, stern_castle, forecastle, stern_gallery, stern_crest, rudder, crows_nest, yard, mast,
       mast_foot, hatch, stair, helm_stand, anchor, channel, rail_cap, wheel,
       lantern, figurehead_serpent, figurehead_eagle, figurehead_lion, figurehead_scroll,
       ram_head, baluster, emblem_skull, emblem_eagle, emblem_lion, emblem_rhino, emblem_coin)

if __name__ == "__main__":
    OUT = out_path("ShipKit.fbx")
    reset()
    for build in ALL:
        build()
    export(OUT)
