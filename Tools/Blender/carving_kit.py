"""The animal carvings of every nation's ships, and the player's figurehead (Resources/ShipKit/CarvingKit.fbx).

Pieces are modelled for the 34 m hull, in metres, around the point ShipOrnaments places them at; ShipOrnaments
scales and animates them. Run like ship_kit.py: blender --background --factory-startup --python carving_kit.py --
<out.fbx> [--mid | --low]. For a quick look: --preview Eagle,Lion (writes ModelReview/style/carve/*.png).
"""
import math
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))

from mathutils import Vector  # noqa: E402

import kit_common as K  # noqa: E402
from kit_common import LOW, MID, few, piece, sweep, lathe, bx, ring, spiral, stud, ellip  # noqa: E402
from sculpt import *  # noqa: E402,F403
import emblems  # noqa: E402

HERE = os.path.dirname(os.path.abspath(__file__))
NATIONS = {}


def nation(hull, trim, sail, *names):
    """Registers a function that builds a nation's pieces, with the colours to preview them in."""
    def reg(f):
        NATIONS[f.__name__] = (f, dict(hull=hull, trim=trim, sail=sail))
        return f
    return reg


def skip(n, k):
    """Every k-th of n on Low, all otherwise."""
    return range(0, n, k) if LOW else range(n)


# ---------------------------------------------------------------- batch 2

@nation((0.12, 0.14, 0.18), (0.55, 0.6, 0.68), (0.62, 0.64, 0.66))
def Eagle():
    """Head and neck thrusting forward off the stem; a wing for each side; a spread tail."""
    gold, horn_, dusk = "c_f0a81c", "c_c97a12", "c_c9ccd2"
    # ---- head: origin at the skull's middle, facing +z
    head = clay([egg((0, 0.1, 0), (2.3, 2.1, 3.0), power=2.2, tx=0.72, ty=0.8), egg((0, 0.62, -0.35), (1.9, 1.0, 2.3), power=2.2),
                 limb([(0, -0.1, -0.4), (0, -0.7, -1.5), (0, -1.7, -2.6), (0, -2.8, -3.0)], [1.0, 1.15, 1.35, 1.5], verts=18),
                 *both(lambda s: egg((s * 0.62, 0.56, 0.62), (0.75, 0.42, 1.7), rot=(16, -s * 16, s * 20), power=2.4)),   # the brow shelf
                 *both(lambda s: egg((s * 0.72, -0.35, 0.35), (0.7, 0.8, 1.3), rot=(0, s * 12, 0)))], WHITE, 0.075, 7, 4200)
    for s in (-1, 1):
        press(head, [(s * 1.0, 0.2, 0.75)], 0.42, 0.22)
        press(head, through([(s * 0.75, -0.25, 1.3), (s * 1.0, -0.42, 0.7), (s * 1.1, -0.35, 0.1)], 6), 0.13, 0.07)
    p = [fire(head)]
    for s in (-1, 1):
        p += eye((s * 0.86, 0.2, 0.86), 0.27, (s * 0.8, -0.05, 0.62), "g_ffb81c", slit=False)
        p.append(egg((s * 0.84, 0.5, 0.86), (0.62, 0.26, 1.35), WHITE, (18, -s * 24, s * 26), 2.6, 0.75, 0.8))
    # Beak: a deep hooked upper bill with a fleshy cere, a cutting edge, and an open lower bill with a tongue.
    top = through([(0, 0.28, 0.95), (0, 0.42, 1.6), (0, 0.3, 2.3), (0, -0.2, 2.85), (0, -0.95, 2.95)], 14)
    upper = clay([sweep(top, [0.66 * (1 - (i / 14) ** 2.3) + 0.05 for i in range(15)], gold, 14),
                  egg((0, 0.0, 1.6), (1.02, 0.62, 1.7), gold, power=2.6, tx=0.6)], gold, 0.06, 4, 1100)
    p.append(fire(upper))
    p.append(egg((0, 0.24, 1.12), (1.28, 0.98, 0.72), horn_, power=2.6, tx=0.86))
    for s in (-1, 1):
        p.append(egg((s * 0.52, 0.42, 1.4), (0.14, 0.13, 0.3), BLACK, (0, 0, s * 20), seg=8, rings=5))
    p.append(egg((0, -0.3, 1.5), (0.72, 0.34, 1.5), "c_8c1f22", (12, 0, 0), 2.2, 0.6))
    p.append(limb([(0, -0.38, 0.9), (0, -0.62, 1.5), (0, -0.66, 2.1), (0, -0.56, 2.4)], [0.42, 0.38, 0.24, 0.05], gold, 10, 8))
    p.append(limb([(0, -0.28, 1.2), (0, -0.34, 1.8), (0, -0.2, 2.2)], [0.17, 0.14, 0.03], "c_d9535a", 6, 5))
    # Hackles: overlapping feathers in rows down the neck, longest at the throat ruff.
    spine = through([(0, 0.3, -0.55), (0, -0.45, -1.45), (0, -1.45, -2.45), (0, -2.6, -3.0)], 5)
    for r in range(5):
        c = Vector(spine[r])
        d = (Vector(spine[r + 1]) - Vector(spine[max(0, r - 1)])).normalized()
        n = few(11 + r, 7)
        up = Vector((0, -d.z, d.y))
        rad = 1.0 + 0.13 * r
        for i in range(n):
            a = 2 * math.pi * (i + 0.5 * (r % 2)) / n
            o = Vector((math.cos(a), 0, 0)) + up * math.sin(a)
            q = c + o * rad * (1.02 if o.y > -0.5 else 1.1)
            L = 1.15 + 0.12 * r
            p += feather(q, q + d * L + o * (0.42 if r else 0.3), o, 0.82 + 0.05 * r, WHITE if (i + r) % 3 else dusk, rib="c_aeb3bd", thick=0.09, bend=0.05)
    # Swept crest.
    for i, (x, y) in enumerate(((-0.42, 0.95), (0, 1.12), (0.42, 0.95), (-0.75, 0.6), (0.75, 0.6))):
        p.append(lock((x, y, 0.1), (x * 1.2, y + 0.42, -0.8), (x * 1.8, y + 0.5 - abs(x) * 0.3, -1.75), 0.27, WHITE, 0.5, face=(x, 1, 0)))
    piece("EagleHead", p, 50)

    # ---- wing: laid along a plane x = 0 facing +x, shoulder at the origin, swept aft (-z); C# bends it to the hull
    p = []
    arm = through([(0, 0, 0), (0, 0.35, -2.2), (0, -0.1, -5.0), (0, -0.65, -7.6)], 14)

    def on(t, dy=0.0):
        k = min(13, int(t * 14))
        return Vector(arm[k]).lerp(Vector(arm[k + 1]), t * 14 - k) + Vector((0, dy, 0))
    rows = [(8, 0.28, 1.0, 7.6, 5.2, 4, 14, 1.35, "c_66758f", 0.0), (11, 0.06, 0.95, 3.7, 3.4, 27, 19, 1.15, "c_93a1b6", 0.12),
            (13, 0.02, 0.97, 2.35, 2.2, 36, 24, 0.98, "c_c3cbd6", 0.24), (15, 0.0, 0.98, 1.35, 1.3, 46, 30, 0.8, WHITE, 0.36)]
    for n, t0, t1, l0, l1, a0, a1, w, m, out in rows:
        n = few(n, 6) if LOW else n
        for i in range(n):
            f = i / (n - 1)
            r = on(t0 + (t1 - t0) * f, -0.1)
            L, a = l1 + (l0 - l1) * f if n == 8 else l0 + (l1 - l0) * f, math.radians(a1 + (a0 - a1) * f if n == 8 else a0 + (a1 - a0) * f)
            if n == rows[0][0]:
                a, L = math.radians(30 - 26 * f), 4.2 + 3.6 * f
            r.x = out + 0.012 * (i % 2)
            p += feather(r, r + Vector((0, -math.sin(a), -math.cos(a))) * L, (1, 0, 0), w * (1.45 if LOW else 1.0), m, rib="c_39455c" if m != WHITE else "c_aeb3bd", thick=0.11, bend=0.012)
    p.append(sweep([(0.42 + 0.02 * i / 14, y, z) for i, (x, y, z) in enumerate(arm)], [0.34 * (1 - 0.55 * i / 14) for i in range(15)], WHITE, 9))
    for t in (0.0, 0.33, 0.66):   # gilt bands on the leading edge
        q, q2 = on(t + 0.03), on(t + 0.08)
        p.append(sweep([(0.42, q.y, q.z), (0.42, q2.y, q2.z)], [0.4 - 0.13 * t] * 2, gold, 9))
    piece("EagleWing", p, 40)

    # ---- tail: origin at the root, spreading aft
    p = []
    n = few(9, 7)
    for i in range(n):
        f = i / (n - 1) * 2 - 1
        a = math.radians(f * 52)
        d = Vector((math.sin(a) * 0.95, 0.12 + 0.16 * abs(f) , -math.cos(a)))
        L = 5.6 - 1.1 * abs(f)
        p += feather((f * 0.35, 0.05 * (i % 2), 0), Vector((f * 0.35, 0.05 * (i % 2), 0)) + d * L, (0, 1, 0.1), 1.5, "trim" if i % 2 else WHITE, rib="hullDark", thick=0.12, bend=0.03)
    for i in range(few(7, 5)):
        f = i / (few(7, 5) - 1) * 2 - 1
        a = math.radians(f * 50)
        p += feather((f * 0.3, 0.2, 0.1), (math.sin(a) * 2.4, 0.42, -math.cos(a) * 2.4), (0, 1, 0), 0.95, "hullLight", rib="hullDark", thick=0.12)
    p.append(egg((0, 0.1, 0.1), (1.5, 0.8, 1.2), "trim"))
    piece("EagleTail", p, 40)

def mane(c, rings, mats, face=(0, 0, 1), squash=1.0):
    """Locks of hair round a head at c: rings of (count, start radius, length, z start, sweep back, thickness, droop)."""
    p = []
    c = Vector(c)
    for r, (n, r0, L, z, back, th, droop) in enumerate(rings):
        n = few(n, 7)
        for i in range(n):
            a = 2 * math.pi * (i + 0.5 * (r % 2)) / n
            o = Vector((math.cos(a), math.sin(a) * squash, 0))
            wob = 1 + 0.16 * math.sin(i * 2.4 + r)
            root = c + o * r0 + Vector((0, 0, z))
            bend = root + o * L * 0.55 * wob + Vector((0, 0, 0.12))
            tip = root + o * L * wob + Vector((0.18 * math.sin(i * 1.7), -droop * (1 - o.y) * 0.5, -back))
            p.append(lock(tuple(root), tuple(bend), tuple(tip), th * (1.25 if LOW else 1), mats[(i + r) % len(mats)], 0.5, face=(o.x * 0.5, o.y * 0.5, 1)))
    return p


@nation((0.25, 0.08, 0.06), (0.85, 0.65, 0.2), (0.92, 0.86, 0.7))
def Lion():
    """A roaring lion's head with a full mane; a tufted tail."""
    fur, pale = "trim", "c_f3e3bb"
    head = clay([egg((0, 0.2, 0), (2.5, 2.4, 2.7), power=2.3, tx=0.85), limb([(0, 0.75, 0.6), (0, 0.55, 1.4), (0, 0.32, 2.05)], [0.62, 0.52, 0.44], verts=14),
                 *both(lambda s: egg((s * 0.42, -0.12, 1.72), (0.98, 0.92, 1.15), power=2.3)),
                 *both(lambda s: egg((s * 0.95, -0.35, 0.75), (0.9, 1.3, 1.5), rot=(0, s * 18, 0))),
                 *both(lambda s: egg((s * 0.62, 0.86, 1.1), (1.05, 0.46, 0.75), rot=(6, s * 10, s * 22), power=2.4))], fur, 0.07, 6, 4400)
    for s in (-1, 1):
        press(head, [(s * 0.68, 0.5, 1.32)], 0.34, 0.2)
        press(head, through([(s * 0.35, 0.72, 1.62), (s * 0.5, 0.35, 1.72), (s * 0.95, 0.12, 1.25)], 8), 0.12, 0.09)   # snarl folds
        press(head, through([(s * 0.12, 1.25, 1.15), (s * 0.18, 0.95, 1.42)], 5), 0.11, 0.09)
        for k in range(3):   # whisker rows
            press(head, [(s * (0.62 + 0.1 * k), -0.1 - 0.13 * k, 2.14 - 0.1 * k)], 0.09, 0.06)
    fire(head)
    paint(head, lambda q: 0.62 - ((abs(q.x) - 0.35) ** 2 / 0.4 + (q.y + 0.2) ** 2 / 0.45 + (q.z - 1.95) ** 2 / 0.75), pale)
    p = [head]
    jaw = clay([egg((0, -1.28, 1.05), (1.35, 0.62, 1.95), rot=(24, 0, 0), power=2.4, tx=0.78), egg((0, -1.0, 0.2), (1.7, 1.1, 1.2))], fur, 0.07, 5, 1100)
    fire(jaw)
    paint(jaw, lambda q: q.z - 0.75 + q.y * 0.35 + 0.35, pale)
    p.append(jaw)
    p.append(egg((0, -0.72, 0.95), (1.3, 1.1, 1.5), GUM, (12, 0, 0), 2.4))
    p.append(limb([(0, -0.95, 0.5), (0, -1.02, 1.3), (0, -1.12, 1.95), (0, -1.42, 2.25)], [0.4, 0.4, 0.33, 0.12], "c_d9636b", 9, 7))
    p.append(egg((0, 0.42, 2.18), (0.72, 0.42, 0.42), BLACK, (18, 0, 0), 2.5, 0.8, 0.8))
    for s in (-1, 1):
        p += eye((s * 0.68, 0.5, 1.3), 0.21, (s * 0.35, 0, 1), "g_ffab1a", lid=None)
        p.append(tooth((s * 0.4, -0.38, 2.02), (s * 0.36, -1.12, 2.12), 0.15, WHITE, (0, 0, 0.1)))
        p.append(tooth((s * 0.4, -1.32, 1.82), (s * 0.4, -0.74, 1.98), 0.13, WHITE, (0, 0, 0.08)))
        for k in range(3):
            p.append(tooth((s * (0.08 + 0.13 * k), -0.4, 2.1 - 0.02 * k), (s * (0.08 + 0.13 * k), -0.6, 2.14), 0.07, WHITE, verts=5))
            p.append(tooth((s * (0.54 + 0.03 * k), -0.44, 1.75 - 0.28 * k), (s * (0.55 + 0.03 * k), -0.68, 1.75 - 0.28 * k), 0.1, WHITE, verts=5))
        p.append(egg((s * 1.12, 1.3, 0.35), (0.85, 0.9, 0.42), fur, (0, s * 20, s * -30)))
        p.append(egg((s * 1.1, 1.3, 0.5), (0.52, 0.58, 0.25), "c_7c2c14", (0, s * 20, s * -30)))
    reds = ["c_a8451c", "c_8a3216", "c_b9621f"]
    p += mane((0, 0.05, 0), [(17, 1.05, 1.15, 0.55, 0.55, 0.36, 0.35), (19, 1.2, 1.7, 0.05, 1.0, 0.44, 0.6), (19, 1.25, 2.2, -0.6, 1.6, 0.5, 0.9)], reds)
    for k in range(5):   # beard
        x = (k - 2) * 0.27
        p.append(lock((x, -1.5, 1.1), (x * 1.2, -2.0, 1.3), (x * 0.9, -2.75 + abs(x) * 0.6, 0.95), 0.24, reds[k % 3], 0.6, face=(0, 0, 1)))
    p.append(egg((0, -0.3, -1.2), (2.9, 3.2, 3.0), "c_8a3216"))
    piece("LionHead", p, 50)

    path = through([(0, 0, 0), (0, -0.9, -2.0), (0, 0.2, -3.8), (0, 2.2, -4.2), (0, 3.4, -3.4)], 18)
    p = [sweep(path, [0.42 * (1 - i / 18 * 0.45) for i in range(19)], fur, 10)]
    for i in range(few(9, 6)):
        a = 2 * math.pi * i / few(9, 6)
        o = Vector((math.cos(a) * 0.5, math.sin(a) * 0.2, math.sin(a) * 0.45))
        r0 = Vector(path[-1])
        p.append(lock(tuple(r0 - Vector((0, 0.25, 0))), tuple(r0 + o * 1.3 + Vector((0, 0.5, 0.3))), tuple(r0 + o * 0.5 + Vector((0, 1.75, 0.95))), 0.36, reds[i % 3], 0.6, face=tuple(o)))
    piece("LionTail", p, 50)


@nation((0.22, 0.22, 0.2), (0.35, 0.42, 0.25), (0.55, 0.52, 0.45))
def Rhino():
    """An armoured rhino head over the ram; skin-fold plates that C# bends onto the hull."""
    hide = "c_7b7d78"
    head = clay([egg((0, 0.6, -0.6), (3.0, 3.1, 3.2), power=2.4), limb([(0, 0.75, 0.0), (0, 0.15, 1.7), (0, -0.35, 3.0)], [1.35, 1.12, 0.95], verts=18),
                 egg((0, -0.45, 3.1), (1.95, 1.75, 1.6), power=2.6), egg((0, -1.25, 1.5), (1.8, 1.2, 3.4), rot=(8, 0, 0), power=2.5, tx=0.8),
                 egg((0, 0.62, 2.55), (1.35, 0.8, 1.3)), egg((0, 1.35, 0.95), (1.05, 0.7, 1.0)),
                 *both(lambda s: egg((s * 0.98, 0.72, 1.0), (0.8, 0.55, 1.3), rot=(24, s * 6, s * 18), power=2.4)),
                 *both(lambda s: egg((s * 1.1, -0.4, 0.2), (1.0, 1.8, 2.0)))], hide, 0.085, 6, 4600)
    for s in (-1, 1):
        press(head, [(s * 1.12, 0.36, 1.12)], 0.36, 0.2)
        press(head, through([(s * 0.3, -1.1, 3.95), (s * 0.95, -0.98, 3.3), (s * 1.08, -0.7, 2.2), (s * 1.2, -0.75, 1.3)], 10), 0.17, 0.17)   # mouth
        for k in range(4):   # folds behind the jaw and over the eye
            z = -0.1 - 0.42 * k
            press(head, through([(s * 0.5, 2.05 - 0.1 * k, z), (s * 1.6, 0.9, z - 0.1), (s * 1.65, -0.8, z + 0.15)], 8), 0.15, 0.12)
        for k in range(3):
            press(head, through([(s * 0.75, 0.32 - 0.2 * k, 2.1 - 0.14 * k), (s * 1.15, -0.05 - 0.2 * k, 1.75 - 0.1 * k), (s * 1.2, -0.35 - 0.15 * k, 1.3)], 6), 0.1, 0.06)
    noise(head, 0.05, 0.5)
    fire(head)
    paint(head, lambda q: -0.85 - q.y + 0.12 * q.z * 0.5, "c_a39d8e")
    p = [head]
    p.append(horn([(0, 0.75, 2.75), (0, 1.75, 3.45), (0, 3.1, 3.75), (0, 4.9, 3.35)], 0.78, BONE, 7, 13, 18))
    p.append(horn([(0, 1.5, 1.05), (0, 2.25, 1.35), (0, 3.05, 1.3)], 0.5, BONE, 4, 11, 12))
    for z, y, r in ((2.75, 0.85, 0.86), (1.05, 1.55, 0.58)):   # iron collars on the horns
        p.append(ring((0, y, z), (0, 0.8, 0.45), r, 0.13, "iron", 18, 7))
    for s in (-1, 1):
        p += eye((s * 1.13, 0.38, 1.12), 0.2, (s, 0, 0.55), "g_ff5a14", slit=False)
        p.append(egg((s * 1.05, 0.68, 1.15), (0.55, 0.3, 0.95), hide, (20, -s * 10, s * 24), 2.6))
        p.append(egg((s * 0.55, -0.1, 3.82), (0.34, 0.42, 0.22), BLACK, (0, s * 35, s * 25)))
        ear = through([(s * 0.95, 1.75, -0.65), (s * 1.35, 2.5, -0.7), (s * 1.5, 3.1, -0.95)], 6)
        p.append(sweep(ear, [0.3, 0.42, 0.45, 0.4, 0.3, 0.17, 0.03], hide, 10))
        p.append(egg((s * 1.27, 2.42, -0.42), (0.36, 0.95, 0.24), "c_5a3f38", (-12, s * 16, s * -22)))
        p.append(tooth((s * 0.42, -1.3, 3.3), (s * 0.46, -0.75, 3.75), 0.15, BONE))
    # War harness: an iron brow plate, riveted straps and a studded collar.
    p.append(bx((0, 1.72, 0.05), (1.5, 0.2, 1.5), "iron", up=(0, 1, 0.25), fwd=(0, -0.25, 1), ch=0.07, taper=0.9))
    for x in (-0.55, 0.55):
        for z in (-0.45, 0.45):
            p.append(stud((x, 1.86 - z * 0.25, 0.05 + z), (0, 1, 0.25), 0.13, "trim", 8))
    p.append(lathe((0, 0.3, -1.75), (0, 0.12, 1), [(-0.35, 1.72), (-0.3, 1.86), (0.3, 1.86), (0.35, 1.72)], "iron", 22, cap=False))
    for i in range(few(13, 9)):
        a = 2 * math.pi * i / few(13, 9)
        o = Vector((math.cos(a), math.sin(a), 0))
        p.append(lathe(tuple(Vector((0, 0.3, -1.75)) + o * 1.82), tuple(o), [(0, 0.2), (0.12, 0.16), (0.5, 0.015)], "trim", 7))
    p.append(egg((0, 0.3, -2.0), (3.62, 3.62, 2.6), hide, power=2.6))
    piece("RhinoHead", p, 50)

    # plate in the hull's plane: y up, z along, x out of the side
    p = []
    out = through([(0, -1.25, 2.7), (0, 0.2, 3.1), (0, 1.35, 2.5), (0, 1.5, 0), (0, 1.35, -2.5), (0, 0.1, -2.95), (0, -1.35, -2.4), (0, -1.55, 0), (0, -1.25, 2.7)], few(26, 14))[:-1]
    import bmesh
    from sculpt import _new
    bm = bmesh.new()
    rows = []
    for f, x in ((1.0, 0.0), (0.97, 0.26), (0.86, 0.34), (0.5, 0.42)):
        rows.append([bm.verts.new(K.B((x, q[1] * f, q[2] * f))) for q in out])
    hub = bm.verts.new(K.B((0.45, 0, 0)))
    for a, b in zip(rows, rows[1:]):
        for i in range(len(out)):
            bm.faces.new((a[i], a[(i + 1) % len(out)], b[(i + 1) % len(out)], b[i]))
    for i in range(len(out)):
        bm.faces.new((rows[-1][i], rows[-1][(i + 1) % len(out)], hub))
    p.append(_new("plate", bm, hide))
    p.append(sweep([(0.27, q[1] * 0.985, q[2] * 0.985) for q in out] + [(0.27, out[0][1] * 0.985, out[0][2] * 0.985)], [0.11] * (len(out) + 1), "iron", 6))
    for i in range(0, len(out), 2 if not LOW else 4):
        q = out[i]
        p.append(stud((0.34, q[1] * 0.84, q[2] * 0.84), (1, 0, 0), 0.13, "trim", 7))
    for k in (-1, 0, 1):
        p.append(sweep([(0.36, 1.05, k * 1.35 + 0.12), (0.45, 0.2, k * 1.35 - 0.05), (0.4, -1.05, k * 1.35 + 0.12)], [0.05, 0.1, 0.05], "c_5e605b", 5))
    piece("RhinoPlate", p, 45)


def figurehead_serpent():
    """The player's sea serpent, gilded: rears off the stem with fins spread and jaws open. ShipBuilder scales it."""
    g, dk = "trim", "trimDark"
    path = through([(0, -0.5, -0.55), (0, 0.05, 0.08), (0, 0.55, 0.32), (0, 1.02, 0.42), (0, 1.36, 0.78)], 12)
    head = clay([sweep(path, [0.34 - 0.012 * i for i in range(13)], g, 14), egg((0, 1.42, 1.08), (0.62, 0.52, 0.8), power=2.3, tx=0.8),
                 limb([(0, 1.42, 1.2), (0, 1.36, 1.6), (0, 1.33, 1.92)], [0.23, 0.18, 0.15], verts=12), egg((0, 1.35, 1.93), (0.36, 0.24, 0.3)),
                 *both(lambda s: egg((s * 0.2, 1.6, 1.24), (0.2, 0.12, 0.46), rot=(12, -s * 8, s * 18)))], g, 0.032, 5, 3000)
    for s in (-1, 1):
        press(head, [(s * 0.24, 1.5, 1.32)], 0.12, 0.06)
        press(head, through([(s * 0.13, 1.44, 1.86), (s * 0.19, 1.4, 1.6), (s * 0.27, 1.32, 1.3)], 6), 0.05, 0.03)
    p = [fire(head)]
    p.append(fire(clay([limb([(0, 1.2, 1.0), (0, 1.06, 1.35), (0, 1.02, 1.78)], [0.22, 0.17, 0.1], verts=12)], g, 0.035, 3, 500)))
    p.append(egg((0, 1.22, 1.35), (0.3, 0.2, 0.7), GUM, (6, 0, 0)))
    p.append(limb([(0, 1.13, 1.2), (0, 1.13, 1.6), (0, 1.2, 1.9), (0, 1.15, 2.12)], [0.07, 0.06, 0.045, 0.01], "c_c8323a", 6, 7))
    for s in (-1, 1):
        p += eye((s * 0.235, 1.5, 1.32), 0.075, (s * 0.8, 0, 0.6), "g_38e08c")
        p.append(egg((s * 0.225, 1.585, 1.32), (0.19, 0.08, 0.3), g, (14, -s * 14, s * 24)))
        p.append(tooth((s * 0.12, 1.28, 1.95), (s * 0.11, 1.02, 1.93), 0.04, WHITE, (0, 0, 0.03)))
        p.append(tooth((s * 0.08, 1.06, 1.75), (s * 0.08, 1.24, 1.8), 0.032, WHITE))
        for k in range(3):
            p.append(tooth((s * 0.155, 1.28, 1.78 - 0.14 * k), (s * 0.155, 1.17, 1.77 - 0.14 * k), 0.026, WHITE, verts=5))
        p.append(horn([(s * 0.17, 1.62, 1.0), (s * 0.3, 1.86, 0.78), (s * 0.36, 1.95, 0.42), (s * 0.3, 2.12, 0.14)], 0.085, WHITE, 5, 8, 12, 0.006))
        # Webbed fins behind the jaw.
        for k, (y, z, L) in enumerate(((1.78, 0.52, 0.0), (1.5, 0.3, 0.0), (1.2, 0.34, 0.0))):
            tip = (s * (0.66 - 0.05 * k), y, z)
            p.append(sweep(through([(s * 0.24, 1.36, 1.0), (s * 0.44, 0.5 * (1.4 + y), 0.5 * (0.95 + z)), tip], 5), [0.045, 0.042, 0.035, 0.028, 0.018, 0.004], g, 5))
        p += fin([(0, 0), (0.42, 0.2), (0.86, 0.42), (0.72, 0.18), (0.86, 0.02), (0.66, -0.12), (0.74, -0.32), (0.3, -0.16)], 0.05, "accent",
                 ((s * 0.26, 1.36, 0.98), (s * 0.55, 0.0, -0.8), (0, 1, 0)))
        p += spiral((s * 0.24, -0.08, 0.1), 0.24, 1.5, 0.06, g, u=(0, 0, 1), v=(0, 1, 0), start=1.2)
        p.append(stud((s * 0.29, -0.08, 0.1), (s, 0, 0), 0.07, "accent", 8))
    # Dorsal sail, belly plates and rows of scales.
    for i in range(1, 12):
        q, d = Vector(path[i]), (Vector(path[i]) - Vector(path[i - 1])).normalized()
        back = Vector((0, d.z, -d.y))
        r = 0.34 - 0.012 * i
        h = 0.2 + 0.16 * math.sin(i / 12 * math.pi)
        p.append(lock(tuple(q + back * r * 0.7), tuple(q + back * (r + h * 0.7) + d * 0.04), tuple(q + back * (r + h) - d * 0.2), 0.1, "accent", 0.4, face=(1, 0, 0), verts=5, n=4))
        if i % (3 if LOW else 1) == 0:
            p.append(egg(tuple(q - back * r * 0.82), (r * 1.25, 0.14, 0.2), "c_f3dfa0", (math.degrees(math.atan2(d.z, d.y)) , 0, 0), 2.6, seg=10, rings=6))
        if not LOW:
            for s in (-1, 1):
                for a in (0.1, 0.62, -0.42):
                    o = Vector((s * math.cos(a), 0, 0)) + back * math.sin(a)
                    p.append(egg(tuple(q + o * r * 0.97 + d * (0.05 if a == 0.1 else 0)), (0.075, 0.17, 0.13), dk, (math.degrees(math.atan2(d.z, d.y)), 0, -s * math.degrees(a)), seg=6, rings=4))
    piece("FigureheadSerpent", p, 50)


def figurehead_scroll():
    """The merchants' figurehead: a horn of plenty on carved acanthus, a great coin on its brow."""
    p = []
    path = through([(0, -0.5, -0.5), (0, 0.05, 0.05), (0, 0.55, 0.15), (0, 1.0, 0.42), (0, 1.25, 1.0)], 14)
    p.append(sweep(path, [0.2 + 0.018 * i for i in range(15)], "trim", 14))
    for i in range(1, 14, 3 if LOW else 1):
        q, d = Vector(path[i]), (Vector(path[min(14, i + 1)]) - Vector(path[i - 1])).normalized()
        p.append(ring(tuple(q), tuple(d), 0.205 + 0.018 * i, 0.03, "trimDark", 14, 5))
    p.append(ring(path[-1], (0, 0.25, 0.97), 0.48, 0.1, "c_f0b429", 20, 8))
    # Spilling fruit and coins.
    fruit = ["c_c8321f", "c_e0861a", "c_7a9a2e", "c_f0b429", "c_7a2a55"]
    for i in range(few(15, 8)):
        a = i * 2.4
        r = 0.09 + 0.32 * math.sqrt(i / 15)
        p.append(egg((math.cos(a) * r, 1.3 + math.sin(a) * r * 0.95, 0.93 + 0.28 * (1 - r) - 0.1 * math.sin(a) * r), (0.27, 0.27, 0.27), fruit[i % 5], seg=10, rings=7))
    for s in (-1, 1):
        for k in range(3):   # acanthus leaves
            y0, z0 = -0.2 + 0.36 * k, -0.1 + 0.15 * k
            p += feather((s * 0.2, y0, z0), (s * 0.5, y0 + 0.55, z0 - 0.28 + 0.1 * k), (s, 0.2, -0.1), 0.34, "c_f0b429" if k % 2 else "trim", rib="trimDark", thick=0.05, bend=0.14)
        p += spiral((s * 0.24, -0.1, 0.2), 0.26, 1.5, 0.06, "trim", u=(0, 0, 1), v=(0, 1, 0), start=1.2)
    p.append(lathe((0, 0.3, 0.42), (0, 0.45, 1), [(0, 0.3), (0.07, 0.3), (0.09, 0.27), (0.06, 0.24), (0.06, 0.0)], "c_f0b429", 20))
    p.append(egg((0, 0.31, 0.49), (0.2, 0.22, 0.08), "c_c97a12", (-24, 0, 0)))
    piece("FigureheadScroll", p, 50)


@nation((0.42, 0.3, 0.18), (0.6, 0.5, 0.35), (0.97, 0.95, 0.9))
def Merchant():
    """The two hull-mounted figureheads (player's serpent, merchants' horn of plenty) and deck cargo."""
    figurehead_serpent()
    figurehead_scroll()
    crate()
    barrel()
    sacks()
    net()


def crate():
    """A braced crate, 1 m, origin under its middle: planked sides, corner irons, a stencilled mark, rope handles."""
    p = []
    w, y = 0.5, (0, 1, 0)
    n = 1 if LOW else 4
    for ax in (0, 1):
        for s in (-1, 1):
            f = (s, 0, 0) if ax == 0 else (0, 0, s)
            t = (0, 0, 1) if ax == 0 else (1, 0, 0)
            for k in range(n):
                h = 0.86 / n
                c = Vector(f) * 0.43 + Vector((0, 0.07 + h * (k + 0.5), 0))
                p.append(bx(tuple(c), (0.88, h * 0.95, 0.06), "woodLight" if (k + ax) % 2 else "c_9a6b3c", up=y, fwd=f, ch=0.012))
            for a in (-1, 1):   # frame
                p.append(bx(tuple(Vector(f) * 0.46 + Vector(t) * a * 0.42 + Vector((0, 0.5, 0))), (0.14, 1.0, 0.08), "wood", up=y, fwd=f, ch=0.015))
                p.append(bx(tuple(Vector(f) * 0.46 + Vector((0, 0.5 + a * 0.43, 0))), (0.98, 0.14, 0.085), "wood", up=y, fwd=f, ch=0.015))
            q = Vector(t) * 0.36
            b = Vector((q.x, 0.72, q.z))
            p.append(bx(tuple(Vector(f) * 0.47 + Vector((0, 0.5, 0))), (0.12, 1.0, 0.05), "wood", up=tuple(b), fwd=f, ch=0.012))
    for k in range(1 if LOW else 5):
        d = 0.94 / (1 if LOW else 5)
        p.append(bx((-0.47 + d * (k + 0.5), 0.97, 0), (d * 0.95, 0.06, 0.96), "woodLight" if k % 2 else "c_9a6b3c", ch=0.012))
    for x in (-1, 1):
        for z in (-1, 1):
            for yy in (0.05, 0.95):
                p.append(bx((x * 0.45, yy, z * 0.45), (0.2, 0.14, 0.2), "iron", ch=0.02))
                p.append(stud((x * 0.55, yy, z * 0.42), (x, 0, 0), 0.028, "trim", 6))
    piece("Crate", p, 35)


def barrel():
    """An oak cask, 1.1 m tall and 0.84 across, origin in its middle: raised staves, iron hoops, sunk heads."""
    prof = [(-0.55, 0.33), (-0.36, 0.385), (0, 0.42), (0.36, 0.385), (0.55, 0.33)]
    p = []
    n = 9 if LOW else 14
    import bmesh
    from sculpt import _new
    bm = bmesh.new()
    if LOW:
        p.append(lathe((0, 0, 0), (0, 1, 0), prof, "c_8a5a30", 18))
    else:
        for i in range(n):
            a0, a1, am = (2 * math.pi * (i + f) / n for f in (0.03, 0.97, 0.5))
            rows = []
            for y, r in prof:
                rows.append([bm.verts.new(K.B((math.cos(a) * r * q, y, math.sin(a) * r * q))) for a, q in ((a0, 0.97), (am, 1.015), (a1, 0.97))])
            for a, b in zip(rows, rows[1:]):
                for k in range(2):
                    bm.faces.new((a[k], a[k + 1], b[k + 1], b[k]))
        o = _new("staves", bm, "c_8a5a30")
        o.data.materials.append(K.mat("c_a06f3e"))
        for f in o.data.polygons:
            c = sum((U(o.data.vertices[v].co) for v in f.vertices), Vector()) / len(f.vertices)
            f.material_index = int((math.atan2(c.z, c.x) % (2 * math.pi)) / (2 * math.pi) * n) % 2
            if f.normal.dot(Vector((f.center.x, f.center.y, 0))) < 0:
                f.flip()
        p.append(o)
        p.append(lathe((0, 0, 0), (0, 1, 0), [(-0.53, 0.3), (0, 0.39), (0.53, 0.3)], "c_4a2e18", 14))
    for y, r in ((-0.46, 0.365), (-0.2, 0.415), (0.2, 0.415), (0.46, 0.365)):
        if LOW and abs(y) > 0.4:
            continue
        p.append(lathe((0, y, 0), (0, 1, 0), [(-0.045, r), (-0.045, r + 0.03), (0.045, r + 0.03), (0.045, r)], "iron", 16, cap=False))
    for s in (-1, 1):
        if not LOW:
            for k in range(3):
                p.append(bx(((k - 1) * 0.19, s * 0.525, 0), (0.18, 0.03, 0.56 if k == 1 else 0.44), "c_a06f3e", ch=0.008))
    p.append(lathe((0.42, 0.02, 0), (1, 0, 0), [(0, 0.06), (0.03, 0.05), (0.04, 0.0)], "c_4a2e18", 8))
    piece("Barrel", p, 35)


def sacks():
    """A tied sack, 1 m wide, sitting on the ground."""
    body = clay([egg((0, 0.33, 0), (1.05, 0.68, 0.82), power=2.5), egg((0, 0.55, 0), (0.6, 0.5, 0.5)), limb([(0, 0.6, 0), (0, 0.86, 0.02)], [0.22, 0.1], verts=10),
                 *both(lambda s: egg((s * 0.42, 0.2, 0.22), (0.34, 0.34, 0.34)))], "c_c4a878", 0.045, 4, 900)
    for i in range(6):
        a = i * math.pi / 3
        press(body, [(0.05 * math.cos(a), 0.78, 0.05 * math.sin(a)), (0.4 * math.cos(a), 0.55, 0.32 * math.sin(a))], 0.1, 0.05)
    p = [fire(body), ring((0, 0.8, 0.01), (0, 1, 0), 0.13, 0.035, "rope", 12, 6)]
    p += [lock((0, 0.82, 0), (0.1 * math.cos(a), 0.98, 0.1 * math.sin(a)), (0.26 * math.cos(a), 1.06, 0.26 * math.sin(a)), 0.08, "c_d3ba8c", 0.5, face=(0, 1, 0)) for a in (0.3, 1.6, 2.9, 4.1, 5.3)]
    piece("Sack", p, 50)


def net():
    """A cargo net thrown over a unit cube (scaled by C#), sagging into a lattice, with lashings at its feet."""
    p = []
    n = 2 if LOW else 4
    for i in range(n):
        f = (i + 0.5) / n * 2 - 1
        x = f * 0.46
        for a in (0, 1):
            pts = [(x, 0.02, -0.57), (x, 0.55, -0.53), (x, 1.0, -0.5), (x, 1.03, 0), (x, 1.0, 0.5), (x, 0.55, 0.53), (x, 0.02, 0.57)]
            if a:
                pts = [(z, y, q) for q, y, z in pts]
            p.append(sweep(pts, [0.028] * 7, "rope", 5))
    for y in (0.3, 0.65):
        q = 0.55
        c = 0.46
        p.append(sweep([(-c, y, -q), (c, y, -q), (q, y, -c), (q, y, c), (c, y, q), (-c, y, q), (-q, y, c), (-q, y, -c), (-c, y, -q)], [0.026] * 9, "rope", 5))
    piece("CargoNet", p, 50)



ALL = lambda: [f for f, _ in NATIONS.values()]


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    K.reset()
    if "--preview" in argv:
        out = os.path.join(HERE, "..", "..", "ModelReview", "style", "carve")
        os.makedirs(out, exist_ok=True)
        level = "low" if LOW else "mid" if MID else "high"
        if argv[argv.index("--preview") + 1] == "Emblems":
            emblems.build_all()
            emblems.sheet(os.path.abspath(os.path.join(out, "emblems")))
            return
        for name in argv[argv.index("--preview") + 1].split(","):
            f, colours = NATIONS[name]
            first = len(K.PIECES)
            f()
            for o in K.PIECES[first:]:
                recolour(**colours)
                preview([o], os.path.abspath(os.path.join(out, f"{o.name}_{level}")))
                print("PIECE", o.name, sum(len(q.vertices) - 2 for q in o.data.polygons), [m.name for m in o.data.materials])
        return
    for f in ALL():
        f()
    emblems.build_all()
    K.export(argv[0])


if __name__ == "__main__":
    main()
