"""Carvings of the sea nations: Crab, Shark, Penguin, Whale, Dolphin, Narwhal, Octopus, Pufferfish (see carving_kit.py)."""
import math

import bmesh
from mathutils import Vector

import kit_common as K
from kit_common import LOW, few, piece, sweep, lathe, bx, ring, stud, spiral
from sculpt import *  # noqa: F403


def dist(q, line):
    """Distance from q to a polyline."""
    best = 9e9
    for a, b in zip(line, line[1:]):
        a, b = Vector(a), Vector(b)
        d = b - a
        t = max(0, min(1, (q - a).dot(d) / max(1e-9, d.length_squared)))
        best = min(best, (q - a - d * t).length)
    return best


def barnacles(o, spacing, r, test, seed=2, most=30):
    """Little volcano shells growing on the clay."""
    p = []
    for i, q in enumerate(scatter(o, spacing, test, seed)[:most]):
        v = min(o.data.vertices, key=lambda v: (U(v.co) - q).length_squared)
        n = U(v.normal)
        s = r * (1 + 0.45 * math.sin(i * 2.1))
        p.append(lathe(tuple(q - n * s * 0.2), tuple(n), [(0, s), (s * 0.55, s * 0.72), (s * 0.85, s * 0.42), (s * 0.45, s * 0.2), (s * 0.4, 0)], ["c_d9d3c0", "c_bfb8a2"][i % 2], 9 if not LOW else 6))
    return p


def flukes(name, stalk, span, material, belly, notch=0.5, sweep_=0.35, L=5.0, y1=-0.2):
    """Tail stock from the origin aft to -L, and a pair of flukes: one smooth body, pale underneath."""
    parts = [limb([(0, 0, 0.6), (0, 0.1, -L * 0.4), (0, y1, -L * 0.85), (0, y1, -L - 0.3)], [stalk, stalk * 0.82, stalk * 0.46, stalk * 0.4], verts=16)]
    for s in (-1, 1):
        pts = [(0, 0.9), (0.35, 0.75), (0.75, 0.2), (1.0, -0.62), (0.7, -0.5), (0.35, -0.42), (0.08, -0.05 - notch * 0.6), (0, 0)]
        o = fin([(x * span, (z * 0.5 - x * sweep_ + 0.0) * span * 0.62) for x, z in pts], span * 0.12, material, ((0, y1, -L - 0.1), (s, 0.06, 0), (0, 0, 1)))
        parts += o
    t = clay(parts, material, 0.11, 3, 2000)
    for s in (-1, 1):
        for k in range(3):
            x = span * (0.3 + 0.18 * k)
            press(t, [(s * x * 0.35, y1 + 0.3, -L + 0.2), (s * x, y1 + 0.3, -L - 0.1 - x * sweep_ * 0.7)], 0.22, 0.08)
    press(t, [(0, stalk * 0.9, 0.6), (0, stalk * 0.5 + 0.2, -L * 0.7)], 0.4, -0.16)
    fire(t)
    paint(t, lambda q: y1 - 0.08 - q.y if q.z < -L * 0.75 else -0.3 * stalk + 0.25 * q.z * 0.1 - q.y + 0.08 * math.sin(q.z * 2), belly)
    piece(name, [t], 60)


@nation((0.62, 0.16, 0.08), (0.95, 0.85, 0.7), (0.9, 0.8, 0.65))
def Crab():
    """A red shore crab: plated arms, a crusher claw that opens, legs with banded joints, stalked eyes and a spiny shell rim."""
    shell, light, cream, dk = "c_c93a1c", "c_ec7a3a", "c_f6e2bf", "c_1f1418"
    # arm piece along +z, 1 long
    a = clay([sweep([(0, 0, -0.05), (0, 0, 0.25), (0, 0, 0.7), (0, 0, 1.05)], [0.52, 0.74, 0.8, 0.6], shell, 14)], shell, 0.075, 2, 500)
    fire(a)
    paint(a, lambda q: -0.25 - q.y, cream)
    p = [a]
    for k in range(3):
        p.append(tooth((0.3 - 0.15 * k, 0.65, 0.2 + 0.28 * k), (0.42 - 0.2 * k, 1.05, 0.24 + 0.28 * k), 0.15, light))
    piece("CrabArm", p, 50)
    piece("CrabJoint", [egg((0, 0, 0), (1.55, 1.5, 1.55), light, power=2.4), *[tooth((0.45, 0.45, z), (0.95, 1.05, z * 1.6), 0.22, cream) for z in (-0.35, 0.35)]], 50)
    # palm with the lower, fixed finger; opens upwards (C# puts CrabFinger at (0, 0.6, 3.2))
    h = clay([egg((0, 0.05, 1.7), (2.5, 2.5, 4.2), power=2.35), egg((0, 0.35, 2.7), (2.1, 1.9, 1.8)), egg((0, -0.45, 3.2), (1.75, 1.3, 2.0)),
              limb([(0, -0.6, 3.0), (0, -1.0, 4.4), (0, -0.75, 5.6), (0, -0.1, 6.35)], [0.85, 0.68, 0.42, 0.06], verts=14)], shell, 0.095, 4, 2600)
    furrows(h, [[(0.75, 0.95, 0.5), (0.95, 0.85, 1.8), (0.75, 0.75, 3.0)]], 0.25, 0.1)
    fire(h)
    paint(h, lambda q: max(-0.55 - q.y + 0.1 * math.sin(q.z * 3) if q.z < 3.4 else -1, q.z - 4.35 + 0.15 * math.sin(q.x * 5)), cream)
    paint(h, lambda q: q.z - 5.75, dk)
    p = [h]
    for k in range(7):
        t = k / 6
        p.append(egg((0, -0.46 + 0.28 * t * t - 0.12 * math.sin(t * 3.1), 3.75 + 2.1 * t), (0.42 - 0.2 * t, 0.42 - 0.2 * t, 0.4 - 0.12 * t), WHITE, seg=9, rings=6))
    for i in range(few(14, 7)):
        a = i * 2.4
        x, z = 0.85 * math.cos(a), 1.6 + 1.35 * math.sin(a) * (0.5 + 0.04 * i)
        y = 0.05 + 1.25 * math.sqrt(max(0.05, 1 - (x / 1.25) ** 2 - ((z - 1.7) / 2.1) ** 2)) * 1.02
        p.append(tooth((x, y - 0.12, z), (x * 1.15, y + 0.32, z + 0.06), 0.19, light, verts=6))
    piece("CrabClaw", p, 50)
    f = clay([limb([(0, -0.1, -0.5), (0, 0.55, 0.7), (0, 0.55, 1.9), (0, -0.1, 3.0), (0, -0.35, 3.2)], [0.8, 0.72, 0.52, 0.2, 0.05], verts=14)], light, 0.08, 7, 900)
    fire(f)
    paint(f, lambda q: q.z - 1.3 + 0.1 * math.sin(q.x * 5), cream)
    paint(f, lambda q: q.z - 2.35, dk)
    p = [f]
    for k in range(5):
        t = k / 4
        p.append(egg((0, 0.05 + 0.12 * math.sin(t * 3) - 0.1 * t * t, 0.5 + 1.75 * t), (0.36 - 0.16 * t, 0.4 - 0.16 * t, 0.36 - 0.12 * t), WHITE, seg=9, rings=6))
    for k in range(3):
        p.append(tooth((0, 0.95 + 0.1 * math.sin(k), 0.1 + 0.55 * k), (0, 1.42, 0.0 + 0.6 * k), 0.17, shell, verts=6))
    piece("CrabFinger", p, 50)
    # a walking leg: C# stretches it down to the waves (4.5 below its root)
    from carvings_wild import jointed
    jointed("CrabLeg", [(0, 0, 0), (2.9, 2.6, 0), (5.3, 0.6, 0), (6.6, -4.5, 0)], 0.56, shell, light, dk, 2, cream)
    # face under the bowsprit: mouth plates, and eyes on stalks
    b = clay([egg((0, 0, -0.2), (4.6, 2.2, 3.0), power=2.6, tx=0.85), *both(lambda s: egg((s * 0.75, -0.35, 1.15), (1.35, 1.3, 0.9), power=2.5)), *both(lambda s: egg((s * 1.45, 0.75, 0.7), (1.1, 0.8, 1.2)))], shell, 0.09, 4, 1700)
    press(b, [(0, 0.35, 1.6), (0, -1.0, 1.5)], 0.18, 0.14)
    fire(b)
    paint(b, lambda q: -0.05 - q.y + 0.35 * (q.z - 1.0), cream)
    p = [b]
    for s in (-1, 1):
        p.append(limb([(s * 1.3, 0.8, 0.9), (s * 1.55, 1.9, 1.1), (s * 1.65, 2.75, 1.3)], [0.36, 0.25, 0.3], light, 10, 6))
        p.append(egg((s * 1.68, 3.15, 1.38), (1.05, 1.15, 1.05), BLACK, seg=16, rings=11))
        p.append(egg((s * 1.86, 3.42, 1.76), (0.32, 0.32, 0.22), "c_ffffff", seg=8, rings=6))
        p.append(egg((s * 1.5, 3.0, 1.84), (0.16, 0.16, 0.12), "c_ffffff", seg=7, rings=5))
        p.append(egg((s * 1.66, 2.82, 1.28), (0.95, 0.4, 0.95), shell, seg=12, rings=7))
        for k in range(4):   # brow spines
            p.append(tooth((s * (0.35 + 0.55 * k), 0.95, 0.95 - 0.12 * k), (s * (0.4 + 0.65 * k), 1.45, 1.55 - 0.1 * k), 0.24, light))
        p.append(sweep(through([(s * 0.4, 0.75, 1.3), (s * 0.8, 1.4, 2.3), (s * 1.6, 1.3, 3.2)], 7), [0.09 * (1 - i / 8) + 0.015 for i in range(8)], cream, 5))
        for k in range(3):   # mouth feelers
            p.append(tooth((s * (0.3 + 0.32 * k), -0.35, 1.5), (s * (0.25 + 0.26 * k), -1.25 + 0.12 * k, 1.75), 0.16, light))
    piece("CrabFace", p, 50)
    piece("CrabSpike", [tooth((-0.15, -0.15, 0), (1.3, 0.55, -0.15), 0.5, shell, (0, -0.1, 0), 8), tooth((0.62, 0.17, -0.04), (1.32, 0.56, -0.15), 0.3, cream, (0, -0.04, 0), 8), egg((0, -0.15, 0), (0.7, 0.8, 1.25), light)], 50)


@nation((0.3, 0.36, 0.42), (0.92, 0.92, 0.9), (0.55, 0.6, 0.65))
def Shark():
    """A great white lunging out of the bow, jaws thrown open; scythe fins and a tall tail. Head's origin: middle of the skull."""
    grey, white, dk = "c_66788a", "c_eceae2", "c_1a1f26"
    h = clay([egg((0, 0.35, -1.6), (3.8, 3.7, 6.4), power=2.3), limb([(0, 0.7, -0.5), (0, 0.85, 1.8), (0, 0.95, 4.0), (0, 0.9, 4.9)], [1.85, 1.6, 0.85, 0.3], verts=20),
              *both(lambda s: egg((s * 1.05, -0.35, 0.6), (1.3, 1.5, 3.2), rot=(0, -s * 12, 0)))], grey, 0.11, 6, 4600)
    mouth = through([(-1.55, -1.0, -0.2), (-1.35, -0.4, 1.7), (0, -0.05, 3.1), (1.35, -0.4, 1.7), (1.55, -1.0, -0.2)], 24)
    for s in (-1, 1):
        press(h, [(s * 1.5, 0.95, 1.75)], 0.34, 0.12)
        press(h, [(s * 0.62, 0.55, 3.75), (s * 0.85, 0.62, 3.5)], 0.2, 0.16)
        for k in range(5):   # gill slits
            press(h, through([(s * 1.8, 1.25, -2.0 - 0.46 * k), (s * 2.0, 0.2, -1.85 - 0.46 * k), (s * 1.75, -0.8, -2.05 - 0.46 * k)], 8), 0.19, 0.22)
    fire(h)
    paint(h, lambda q: 0.42 + 0.14 * math.sin(q.z * 1.7) - q.y + 0.1 * (q.z - 1), white)
    if not LOW:
        paint(h, lambda q: 0.07 - min(dist(Vector((abs(q.x), q.y, q.z)), [(1.8, 1.25, -2.0 - 0.46 * k), (2.0, 0.2, -1.85 - 0.46 * k), (1.75, -0.8, -2.05 - 0.46 * k)]) for k in range(5)) + 0.08, dk, 0.2)
    p = [h]
    jaw = clay([limb([(-1.2, -0.3, -1.9), (-1.3, -1.75, 0.9), (0, -2.45, 2.35), (1.3, -1.75, 0.9), (1.2, -0.3, -1.9)], [0.6, 0.5, 0.5, 0.5, 0.6], verts=14), egg((0, -1.9, 0.2), (2.7, 1.1, 3.2), rot=(14, 0, 0))], white, 0.1, 4, 1500)
    p.append(fire(jaw))
    p.append(egg((0, -0.8, 0.6), (2.7, 1.9, 3.7), "c_b8323a", (10, 0, 0), 2.4, 0.85))
    p.append(egg((0, -0.95, 0.1), (1.8, 1.3, 3.2), "c_4a0d14", (10, 0, 0), 2.4, 0.85))
    p.append(sweep(mouth, [0.2] * 25, "c_d9626a", 8))
    low = through([(-1.32, -1.35, 0.0), (-1.12, -1.6, 1.15), (0, -2.0, 2.2), (1.12, -1.6, 1.15), (1.32, -1.35, 0.0)], 20)
    p.append(sweep(low, [0.2] * 21, "c_d9626a", 8))
    for row in range(1 if LOW else 2):
        n = few(17, 11)
        for i in range(n):
            t = (i + 0.5 * row) / (n - 1)
            if t > 1:
                continue
            q = Vector(mouth[min(24, int(t * 24))])
            c = 1 - abs(t - 0.5) * 1.1
            inw = Vector((-q.x * 0.12 * row, 0.1 * row, -0.22 * row))
            p.append(tooth(tuple(q + inw), tuple(q + inw * 1.5 + Vector((q.x * 0.05, -0.42 - 0.42 * c, 0.1 - 0.2 * row))), 0.2 + 0.05 * c, WHITE, verts=5))
            q = Vector(low[min(20, int(t * 20))])
            p.append(tooth(tuple(q + inw), tuple(q + inw * 1.5 + Vector((q.x * 0.04, 0.4 + 0.35 * c, 0.05))), 0.17 + 0.04 * c, WHITE, verts=5))
    for s in (-1, 1):
        c = Vector((s * 1.46, 0.95, 1.75))
        p += eye(tuple(c), 0.27, (s, 0, 0.45), "c_0f0e12", slit=False)
        p.append(ring(tuple(c + Vector((s * 0.06, 0, 0.03))), (s, 0, 0.45), 0.3, 0.06, "g_ff3a1e", 14, 6))
        p.append(egg(tuple(c + Vector((-s * 0.04, 0.3, 0))), (0.6, 0.26, 1.1), grey, (10, s * -12, s * 22), 2.5))
        # battle scars
        for k in range(2):
            a = [(s * 1.35, 1.75 - 0.3 * k, 0.4 - 0.4 * k), (s * 1.75, 1.3 - 0.3 * k, 0.1 - 0.4 * k), (s * 1.92, 0.75 - 0.3 * k, -0.4 - 0.4 * k)]
            if s > 0:
                p.append(sweep([tuple(onto(h, tuple(Vector(q) + Vector((s * 1.5, 0.4, 0))), (-s, -0.25, 0), 0.0)[0]) for q in through(a, 6)], [0.02, 0.05, 0.07, 0.07, 0.06, 0.04, 0.01], "c_b98f8c", 5))
    piece("SharkHead", p, 50)

    def finp(name, pts, thick, tip, frame=((0, 0, 0), (1, 0, 0), (0, 1, 0)), under=False):
        o = clay(fin(pts, thick, grey, frame), grey, 0.08, 7, 900)
        fire(o)
        paint(o, tip, dk if not under else white)
        return o
    # pectoral: root at the origin, out along +x, leading edge +z
    f = finp("f", [(-0.6, 1.2), (1.8, 0.9), (4.6, -0.6), (6.4, -2.6), (4.4, -2.0), (2.2, -1.4), (0.6, -1.5), (-0.6, -1.2)], 0.62, lambda q: q.x - 5.1, ((0, 0, 0), (1, 0, 0), (0, 0, 1)))
    paint(f, lambda q: -0.03 - q.y, white)
    piece("SharkFin", [f], 60)
    f = finp("d", [(1.6, -0.6), (1.2, 0.9), (0.1, 3.0), (-1.2, 4.2), (-1.0, 2.4), (-1.0, 0.9), (-1.5, -0.6)], 0.55, lambda q: q.y - 3.2, ((0, 0, 0), (0, 0, 1), (0, 1, 0)))
    piece("SharkDorsal", [f], 60)
    parts = [limb([(0, 0, 0.8), (0, 0.15, -2.0), (0, 0.3, -4.4)], [1.55, 1.05, 0.6], verts=16)]
    parts += fin([(1.2, 0.2), (-0.6, 2.4), (-3.0, 7.0), (-3.7, 7.2), (-2.6, 3.0), (-1.7, 0.6), (-1.6, -0.6), (-3.0, -3.6), (-1.2, -2.2), (0.6, -0.6)], 0.6, grey, ((0, 0.25, -4.2), (0, 0, 1), (0, 1, 0)))
    t = clay(parts, grey, 0.12, 7, 1700)
    fire(t)
    paint(t, lambda q: -0.35 - q.y if q.z > -4.0 else -1, white)
    paint(t, lambda q: q.y - 6.0 if q.y > 0 else -2.6 - q.y, dk)
    piece("SharkTail", [t], 60)


@nation((0.06, 0.07, 0.09), (0.95, 0.95, 0.97), (0.95, 0.96, 0.98))
def Penguin():
    """An emperor penguin standing at the bow in a red scarf and flying goggles; flippers, webbed feet, a white bib for the hull."""
    blk, white, gold, orange, red = "c_1c2230", "c_f4f3ee", "c_f5b52a", "c_f07a1a", "c_c9281f"
    b = clay([limb([(0, -4.6, -1.3), (0, -2.8, -0.35), (0, -1.0, -0.2), (0, 0.3, 0.05)], [1.8, 1.95, 1.4, 1.1], verts=20), egg((0, 0.35, 0.1), (2.3, 2.15, 2.4), power=2.2), *both(lambda s: egg((s * 0.5, 0.15, 0.7), (0.9, 0.95, 0.9)))], blk, 0.09, 6, 3000)
    fire(b)
    paint(b, lambda q: min(q.z + 0.1 + 0.25 * (q.y + 1.2), 1.62 - abs(q.x) * 1.05, -0.55 - q.y) if q.y < -0.4 else -1, white)
    paint(b, lambda q: 0.62 - math.sqrt(((abs(q.x) - 0.98) / 0.8) ** 2 + ((q.y + 0.12) / 1.15) ** 2 + ((q.z - 0.35) / 0.95) ** 2), gold)
    p = [b]
    p.append(sweep(through([(0, 0.22, 1.05), (0, 0.18, 1.8), (0, -0.05, 2.65), (0, -0.32, 3.05)], 9), [0.42 * (1 - (i / 9) ** 1.7) + 0.02 for i in range(10)], "c_2b2f3a", 10))
    p.append(sweep(through([(0, -0.08, 1.0), (0, -0.16, 1.7), (0, -0.32, 2.5)], 7), [0.3 * (1 - (i / 7) ** 1.6) + 0.02 for i in range(8)], orange, 9))
    for s in (-1, 1):
        p += eye((s * 0.68, 0.55, 0.98), 0.2, (s * 0.65, 0, 1), "c_f4f3ee", slit=False)
        # goggles pushed up on the brow
        c, d = Vector((s * 0.5, 1.22, 0.86)), Vector((s * 0.25, 0.55, 1)).normalized()
        p.append(lathe(tuple(c), tuple(d), [(-0.12, 0.42), (0.14, 0.44), (0.2, 0.38), (0.12, 0.3), (0.0, 0.3)], "c_b8842a", 16))
        p.append(egg(tuple(c + d * 0.1), (0.6, 0.6, 0.3), "g_5cc8ff", (-28, s * 14, 0), seg=12, rings=7))
    p.append(lathe((0, 1.02, 0.05), (0, 0.86, -0.4), [(-0.13, 1.13), (-0.11, 1.2), (0.11, 1.12), (0.13, 1.04)], "c_5a3a22", 22, cap=False))
    # knitted scarf, ends blowing aft
    n = few(28, 14)
    loop = [(1.42 * math.sin(a), -0.92 + 0.12 * math.sin(a * 2), 0.0 + 1.42 * math.cos(a)) for a in (2 * math.pi * i / n for i in range(n + 1))]
    p.append(sweep(loop, [0.36 + (0.03 if i % 2 else -0.03) for i in range(n + 1)], red, 9))
    p.append(sweep([(x * 1.03, y - 0.36, z * 1.04) for x, y, z in loop], [0.27] * (n + 1), "c_f0e6cf", 8))
    for k, (dy, L) in enumerate(((0.2, 3.4), (-0.5, 2.7))):
        q = through([(1.3, -0.95, -0.5), (1.75, -0.75 + dy * 0.5, -1.4), (1.6, -0.35 + dy, -L * 0.7), (1.95, 0.1 + dy, -L)], 9)
        for i in range(9):
            a, c = Vector(q[i]), Vector(q[i + 1])
            p.append(bx(tuple((a + c) / 2), (0.14, 0.78, (c - a).length * 1.12), red if i % 3 else "c_f0e6cf", fwd=tuple(c - a), ch=0.04))
        for j in range(4):
            a = Vector(q[-1]) + Vector((0, 0.28 - 0.19 * j, 0))
            p.append(sweep([tuple(a), tuple(a + Vector((0.12, 0.04, -0.45)))], [0.07, 0.05], "c_f0e6cf", 5))
    for i in range(few(9, 5)):   # breast feathers at the edge of the bib
        a = (i / (few(9, 5) - 1) - 0.5) * 1.9
        p += feather((1.35 * math.sin(a), -1.45, 1.22 * math.cos(a) + 0.02), (1.5 * math.sin(a), -2.5, 1.5 * math.cos(a) + 0.12), (math.sin(a), 0.2, math.cos(a)), 0.62, white if i % 2 else "c_dfe3ea", "c_b9c0cc", 0.09, 0.03)
    piece("PenguinHead", p, 50)

    # flipper: hangs from the origin along +x
    f = clay(fin([(-0.2, 0.75), (1.4, 0.95), (3.6, 0.55), (5.0, -0.3), (4.2, -0.75), (2.0, -0.9), (-0.2, -0.75)], 0.55, blk, ((0, 0, 0), (1, 0, 0), (0, 0, 1))), blk, 0.08, 6, 800)
    fire(f)
    paint(f, lambda q: q.y - 0.04 - 0.05 * abs(q.z), "c_2c3650")
    paint(f, lambda q: abs(q.z + 0.05) - 0.68 + 0.09 * q.x if q.y > 0 else -1, white)
    p = [f]
    for r in range(3):
        for i in range(few(5 - r, 3)):
            x = 0.5 + 0.95 * i + 0.45 * r
            p += feather((x, 0.26 - 0.03 * i, 0.42 - 0.4 * r), (x + 1.15, 0.2 - 0.03 * i, 0.32 - 0.38 * r), (0, 1, 0), 0.5, ["c_2c3650", "c_3a4766"][(i + r) % 2], None, 0.06, 0.02)
    piece("PenguinFlipper", p, 50)
    # foot: ankle at the origin, toes aft (-z)
    f = clay([egg((0, 0.05, -0.2), (1.2, 0.75, 1.3)), *[limb([(0, 0.0, -0.3), (x * 0.6, 0.1, -1.4), (x, 0.02, -2.5)], [0.42, 0.32, 0.26], verts=10) for x in (-1.15, 0, 1.15)],
              *[egg((x, 0.0, -1.5), (1.1, 0.2, 1.7)) for x in (-0.5, 0.5)]], orange, 0.07, 3, 1000)
    p = [fire(f)] + [horn([(x, 0.08, -2.6), (x * 1.05, 0.1, -2.95), (x * 1.08, -0.12, -3.2)], 0.17, "c_2b2f3a", 0, 7, 6) for x in (-1.15, 0, 1.15)]
    piece("PenguinFoot", p, 50)
    # white side for the hull (x out): a long oval with a feathered lower edge, 26 long
    p = fin([(13, 0.2), (9, 1.1), (0, 1.35), (-9, 1.1), (-13, 0.2), (-9, -0.9), (0, -1.3), (9, -0.9)], 0.26, white, ((0.0, 0, 0), (0, 0, 1), (0, 1, 0)))
    for i in range(few(21, 13)):
        f = i / (few(21, 13) - 1) * 2 - 1
        y = -0.15 + 0.95 * math.sqrt(max(0, 1 - f * f)) * 1.2
        p += feather((0.1, y, f * 12.0 + 0.4), (0.12, y - 0.75, f * 12.0 - 0.75), (1, 0, 0), 1.1, white if i % 2 else "c_dfe3ea", "c_b9c0cc", 0.09, 0.02)
    piece("PenguinSide", p, 45)


@nation((0.2, 0.26, 0.34), (0.75, 0.78, 0.8), (0.7, 0.75, 0.8))
def Whale():
    """A humpback's head for a bow (9.5 wide; waterline at y = 0), throat pleats, knobbled lips, barnacles; long flippers and flukes."""
    blue, pale, dk = "c_3f566e", "c_dcd9cc", "c_22303e"
    h = clay([egg((0, 1.55, -0.6), (9.0, 4.3, 10.4), power=2.75, tx=0.7, ty=0.62), egg((0, 2.3, -3.2), (7.6, 3.4, 6.0), power=2.5), limb([(0, 2.9, -2.5), (0, 2.75, 0.5), (0, 1.9, 3.9)], [1.4, 1.2, 0.7])], blue, 0.19, 6, 3600)
    lip = lambda s: [(s * 4.35, 2.0, -4.2), (s * 4.55, 0.85, -2.6), (s * 4.3, 0.75, 0.2), (s * 3.4, 0.9, 2.9), (s * 1.8, 1.0, 4.6), (0, 1.05, 5.0)]
    for s in (-1, 1):
        press(h, [(s * 4.05, 1.75, -2.9)], 0.62, 0.22)
        press(h, through([(s * 1.1, 3.9, -3.4), (s * 1.0, 3.55, 0.0), (s * 0.7, 2.4, 3.4)], 8), 0.5, 0.18)
    fire(h)
    p = [h]
    j = clay([egg((0, -0.35, -0.5), (8.7, 3.4, 10.9), power=2.6, tx=0.74, ty=0.75), egg((0, -0.8, -2.0), (8.2, 3.6, 7.0), power=2.4)], pale, 0.17, 4, 3400)
    for k in range(10):   # pleats
        a = (k - 4.5) * 0.3
        press(j, through([(4.3 * math.sin(a) * 0.8, -0.4 - 1.35 * math.cos(a), 4.0), (4.6 * math.sin(a), -0.5 - 1.9 * math.cos(a), 0.0), (4.6 * math.sin(a), -0.6 - 2.1 * math.cos(a), -5.0)], 8), 0.33, 0.28)
    fire(j)
    paint(j, lambda q: q.y - 0.42 + 0.1 * math.sin(q.z * 2.2), blue)
    for v in j.data.vertices:
        v.co.z += 0.5
    p.append(j)
    for s in (-1, 1):
        line = through(lip(s), 20)
        line = [tuple(onto(h, (q[0] * 1.6 + s * 0.4, q[1], q[2] + (2.4 if q[2] > 4 else 0)), (-q[0] - s * 0.01, 0, -max(0, q[2] - 2.0)), 0.02)[0]) if abs(q[0]) > 0.5 else q for q in line]
        p.append(sweep(line[:-3], [0.13 + 0.05 * math.sin(math.pi * i / 17) for i in range(18)], dk, 7))
        c = Vector((s * 4.1, 1.72, -2.9))
        c = onto(h, (s * 7, 1.72, -2.9), (-s, 0, 0))[0]
        p += eye(tuple(c - Vector((s * 0.1, 0, 0))), 0.36, (s, 0, 0.3), "g_ffcf6a", slit=False)
        p.append(egg(tuple(c + Vector((-s * 0.05, 0.36, 0))), (0.7, 0.42, 1.35), blue, (8, 0, s * 12), 2.4))
        p.append(egg(tuple(c + Vector((-s * 0.05, -0.4, 0))), (0.6, 0.3, 1.2), blue, (0, 0, 0), 2.4))
    for i, q in enumerate(scatter(h, 0.95, lambda q: q.z > 0.2 and q.y > 1.5, 7)[:26]):   # tubercles
        p.append(egg(tuple(q), (0.5, 0.4, 0.5), blue if i % 2 else "c_526b84", seg=9, rings=6))
    p += barnacles(h, 0.85, 0.3, lambda q: q.z > 2.6 and q.y > 1.3 and (abs(q.x) > 0.8), 3, 12)
    p += barnacles(j, 0.8, 0.27, lambda q: q.z > 2.6 and q.y < 0.2 and q.y > -1.6, 5, 8)
    p.append(lathe((0, 4.0, -3.6), (0, 1, 0.1), [(-0.2, 1.0), (0.25, 0.9), (0.3, 0.7), (0.05, 0.5), (-0.1, 0)], dk, 16))
    for s in (-1, 1):
        p.append(egg((s * 0.32, 4.16, -3.6), (0.3, 0.2, 0.95), BLACK, (0, s * 14, 0), seg=10, rings=6))
    # harpoons still in its hide: a survivor
    for a, d in (((1.9, 3.2, -1.0), (0.5, 0.8, -0.35)), ((-2.4, 3.2, -2.4), (-0.55, 0.8, -0.2))):
        a, d = Vector(a), Vector(d).normalized()
        p.append(sweep([tuple(a), tuple(a + d * 2.6)], [0.09, 0.08], "wood", 6))
        p.append(sweep([tuple(a - d * 0.4), tuple(a + d * 0.5)], [0.06, 0.13], "iron", 6))
        p.append(sweep(through([tuple(a + d * 0.7), tuple(a + d * 0.7 + Vector((0.5, -0.3, -0.8))), tuple(a + d * 0.2 + Vector((0.7, -1.2, -1.7)))], 7), [0.055] * 8, "rope", 5))
    piece("WhaleHead", p, 60)

    f = clay(fin([(-0.6, 1.0), (1.6, 1.1), (4.4, 0.7), (7.0, -0.4), (7.9, -1.5), (6.2, -1.4), (3.6, -1.3), (1.4, -1.2), (-0.6, -1.0)], 0.8, blue, ((0, 0, 0), (1, 0, 0), (0, 0, 1))), blue, 0.1, 5, 1300)
    for k in range(6):
        x = 1.2 + 1.05 * k
        press(f, [(x, 0, 1.12 - 0.045 * x * x)], 0.55, -0.24)
    fire(f)
    paint(f, lambda q: -0.05 - q.y + 0.06 * math.sin(q.x * 3), pale)
    p = [f] + barnacles(f, 0.9, 0.24, lambda q: q.y > 0.1 and q.z > 0.1, 4, 7)
    piece("WhaleFlipper", p, 60)
    flukes("WhaleFlukes", 1.9, 8.4, blue, pale, 0.55, 0.32, 5.0, -0.35)


@nation((0.42, 0.55, 0.66), (0.9, 0.93, 0.95), (0.85, 0.92, 0.97))
def Dolphin():
    """A laughing dolphin leaping off the stem, garlanded with shells; scythe flippers, dorsal and flukes."""
    top, pale, dk = "c_4f86a8", "c_eef2f2", "c_27475e"
    h = clay([limb([(0, -2.6, -4.2), (0, -1.0, -2.2), (0, 0.0, -0.3), (0, 0.3, 0.7)], [1.9, 1.75, 1.45, 1.1], verts=20), egg((0, 0.45, 0.75), (2.35, 2.05, 2.5), power=2.15), limb([(0, 0.0, 1.5), (0, -0.05, 2.7), (0, 0.08, 4.1)], [0.62, 0.46, 0.32], verts=14)], top, 0.085, 6, 4200)
    for s in (-1, 1):
        press(h, [(s * 0.98, 0.42, 1.1)], 0.27, 0.1)
        press(h, [(s * 0.35, 0.45, 1.95), (s * 0.85, 0.15, 1.75)], 0.2, 0.12)   # crease where the beak starts
    fire(h)
    paint(h, lambda q: (-0.28 - q.y + 0.06 * (q.z - 1.5)) if q.z > 1.3 else (-0.28 - q.y + 0.62 * (q.z - 1.3) - 0.08 * math.sin(q.z * 2)), pale)
    paint(h, lambda q: q.y - 0.75 - 0.6 * (q.z + 0.4) if q.z < 0.6 else (0.3 - abs(q.x) * 1.3 if q.y > 0.7 else -1), dk)
    p = [h]
    j = clay([limb([(0, -0.62, 1.0), (0, -0.62, 2.2), (0, -0.42, 3.9)], [0.62, 0.42, 0.25], verts=14)], pale, 0.07, 3, 800)
    p.append(fire(j))
    p.append(egg((0, -0.3, 2.3), (0.72, 0.42, 2.7), "c_d9626a", (-4, 0, 0), 2.3, 0.55))
    for s in (-1, 1):
        for k in range(few(9, 6)):
            z = 3.85 - (1.9 / few(9, 6) * 1.0) * k
            x = 0.2 + 0.03 * k * 9 / few(9, 6)
            p.append(tooth((s * x, -0.18 + 0.03 * (z - 2), z), (s * x, -0.36 + 0.03 * (z - 2), z + 0.02), 0.065, WHITE, verts=5))
        p.append(sweep(through([(s * 0.3, -0.24, 3.6), (s * 0.5, -0.32, 2.3), (s * 0.92, -0.2, 1.5), (s * 1.16, 0.12, 1.05)], 9), [0.045, 0.05, 0.05, 0.055, 0.06, 0.06, 0.055, 0.045, 0.03, 0.01], dk, 5))   # the smile
        p += eye((s * 1.02, 0.42, 1.12), 0.2, (s, 0, 0.45), "c_1b2a3a", slit=False)
        p.append(egg((s * 1.0, 0.62, 1.1), (0.32, 0.14, 0.6), top, (0, 0, s * 16)))
    p.append(egg((0, 1.44, 0.2), (0.4, 0.14, 0.28), BLACK, (10, 0, 0), seg=10, rings=5))
    # a garland of shells, starfish and pearls
    c0, ax = Vector((0, -0.75, -1.35)), Vector((0, 0.62, 0.78)).normalized()
    up = Vector((0, ax.z, -ax.y))
    n = few(18, 10)
    p.append(ring(tuple(c0), tuple(ax), 1.68, 0.1, "rope", 28, 6))
    for i in range(n):
        a = 2 * math.pi * i / n
        o = Vector((math.cos(a), 0, 0)) + up * math.sin(a)
        q = c0 + o * 1.76
        if i % 3 == 0:      # starfish
            t = ax.cross(o)
            for k in range(5):
                b = 2 * math.pi * k / 5
                d = ax * math.cos(b) + t * math.sin(b)
                p.append(tooth(tuple(q + o * 0.05), tuple(q + d * 0.55), 0.17, "c_f0862a", tuple(o * 0.06), 5))
        elif i % 3 == 1:    # scallop
            t = ax.cross(o)
            for k in range(5):
                b = (k - 2) * 0.42
                d = ax * -math.cos(b) + t * math.sin(b)
                p.append(tooth(tuple(q + d * 0.5 + o * 0.1), tuple(q - d * 0.08 + o * 0.08), 0.13, ["c_f3b8a8", "c_fbe3d6"][k % 2], tuple(o * 0.07), 6))
        else:
            p.append(egg(tuple(q + o * 0.05), (0.36, 0.36, 0.36), "c_f7f3ff", seg=10, rings=7))
    piece("DolphinHead", p, 50)
    f = clay(fin([(-0.4, 0.75), (1.5, 0.7), (3.4, -0.2), (4.7, -1.6), (3.0, -1.2), (1.3, -0.9), (-0.4, -0.8)], 0.46, top, ((0, 0, 0), (1, 0, 0), (0, 0, 1))), top, 0.07, 6, 800)
    fire(f)
    paint(f, lambda q: -0.03 - q.y, pale)
    piece("DolphinFlipper", [f], 60)
    # a leaping wave of paint for the hull (x out), pale belly line: 7 long
    p = []
    for i in range(2):
        z = 1.75 - 3.5 * i
        p.append(sweep(through([(0.05, -0.9, z + 1.9), (0.07, -0.2, z + 0.9), (0.08, 0.35, z - 0.2), (0.07, 0.1, z - 1.0), (0.06, -0.25, z - 0.7), (0.05, -0.15, z - 0.3)], 12), [0.34, 0.36, 0.35, 0.33, 0.31, 0.28, 0.25, 0.22, 0.19, 0.16, 0.13, 0.1, 0.05], pale if i else "c_7fd0e0", 6))
    p.append(sweep([(0.04, -0.95, 3.6), (0.04, -0.95, -3.6)], [0.26, 0.26], pale, 6))
    piece("DolphinWave", p, 50)
    flukes("DolphinFlukes", 1.2, 5.4, top, pale, 0.5, 0.4, 3.6, 0.2)


@nation((0.36, 0.38, 0.42), (0.2, 0.22, 0.26), (0.8, 0.82, 0.85))
def Narwhal():
    """A mottled narwhal in a silver bridle, its spiral lance far longer than the bowsprit (C# stretches it, 20 long)."""
    grey, pale, dk = "c_8a97a6", "c_e9ecec", "c_3c4654"
    h = clay([egg((0, 0.3, -0.4), (3.7, 3.3, 4.6), power=2.2), limb([(0, 0.1, -1.0), (0, -0.8, -3.0), (0, -1.6, -4.6)], [1.75, 1.9, 1.9], verts=20), egg((0, -0.25, 1.65), (2.0, 1.35, 1.2), power=2.3), egg((0, 0.75, 0.9), (2.5, 1.9, 2.2)),
              *both(lambda s: egg((s * 0.75, -0.35, 1.3), (1.2, 1.0, 1.4)))], grey, 0.095, 6, 3800)
    for s in (-1, 1):
        press(h, [(s * 1.5, 0.35, 0.75)], 0.32, 0.14)
        press(h, through([(0, -0.55, 2.3), (s * 0.75, -0.62, 1.9), (s * 1.4, -0.4, 1.0), (s * 1.6, -0.05, 0.4)], 8), 0.13, 0.13)
    fire(h)
    paint(h, lambda q: -0.35 - q.y + 0.3 * q.z * 0.5 + 0.1 * math.sin(q.z * 3), pale)
    sp = scatter(h, 0.52 if not LOW else 0.85, lambda q: q.y > -0.1 - 0.5 * (q.z < -1.5) and not (q.z > 1.6 and abs(q.x) < 0.8), 6)
    paint(h, dots(sp, 0.15 if not LOW else 0.24), dk, 0.2)
    p = [h]
    for s in (-1, 1):
        p += eye((s * 1.52, 0.35, 0.8), 0.23, (s, 0, 0.45), "g_5cc8ff", slit=False)
        p.append(egg((s * 1.48, 0.62, 0.8), (0.42, 0.22, 0.85), grey, (4, 0, s * 20)))
        p.append(stud((s * 1.72, -0.35, -0.6), (s, 0, 0), 0.32, "c_dfe5ea", 12))
        p.append(sweep(through([(s * 1.74, -0.35, -0.6), (s * 1.35, -0.1, 1.2), (s * 0.55, 0.32, 2.12)], 8), [0.1] * 9, "c_dfe5ea", 6))
        p.append(sweep(through([(s * 1.76, -0.35, -0.6), (s * 1.55, 1.1, -0.75), (s * 0.7, 1.9, -0.75), (0, 2.02, -0.75)], 9), [0.1] * 10, "c_dfe5ea", 6))
        p.append(egg((s * 1.8, -0.35, -0.6), (0.3, 0.36, 0.36), "g_5cc8ff", seg=10, rings=7))
    p.append(lathe((0, 0.25, 1.75), (0, -0.05, 1), [(0, 0.95), (0.18, 1.0), (0.3, 0.9), (0.55, 0.86), (0.6, 0.72)], "c_dfe5ea", 18))
    for i in range(few(8, 5)):
        a = 2 * math.pi * i / few(8, 5)
        o = Vector((math.cos(a), math.sin(a), 0))
        p.append(egg(tuple(Vector((0, 0.24, 1.95)) + o * 0.95), (0.24, 0.24, 0.24), ["c_e0aa32", "g_5cc8ff"][i % 2], seg=8, rings=6))
    piece("NarwhalHead", p, 50)
    # the lance: twisted flutes round a taper
    n, m = (22, 7) if LOW else (46, 9) if K.MID else (84, 12)
    bm = bmesh.new()
    rows = []
    for i in range(n + 1):
        t = i / n
        r = 0.78 * (1 - t) ** 0.8 + 0.02
        row = []
        for j in range(m):
            a = 2 * math.pi * j / m
            q = r * (1 + 0.17 * math.cos(3 * a - 1.0 * t * 2 * math.pi * 9))
            row.append(bm.verts.new(K.B((math.cos(a) * q, math.sin(a) * q, 20 * t))))
        rows.append(row)
    for a, b in zip(rows, rows[1:]):
        for j in range(m):
            bm.faces.new((a[j], a[(j + 1) % m], b[(j + 1) % m], b[j]))
    bm.faces.new(rows[0])
    bm.faces.new(rows[-1])
    from sculpt import _new
    p = [_new("lance", bm, BONE)]
    for z, r in ((1.2, 0.86), (7.5, 0.62), (13.0, 0.42)):
        p.append(lathe((0, 0, z), (0, 0, 1), [(-0.3, r - 0.04), (-0.26, r + 0.06), (0.26, r + 0.04), (0.3, r - 0.07)], "c_dfe5ea", 14, cap=False))
    piece("NarwhalLance", p, 60)
    # mottling for the hull (x out)
    p = []
    for i, (y, z, r) in enumerate(((0.55, 0.3, 0.42), (-0.35, 1.0, 0.32), (-0.6, -0.5, 0.46), (0.35, -1.1, 0.3), (0.85, 1.35, 0.26), (0.0, 0.25, 0.2), (-0.2, -1.6, 0.24))):
        p.append(egg((0.0, y, z), (0.14, r * 1.5, r * 2.1), dk if i % 3 else pale, (25 * math.sin(i * 2), 0, 0), 2.2, seg=12, rings=7))
    piece("NarwhalMottle", p, 50)
    flukes("NarwhalFlukes", 1.45, 5.8, grey, pale, 0.75, 0.25, 4.2, 0.0)


@nation((0.32, 0.12, 0.35), (0.85, 0.45, 0.6), (0.45, 0.3, 0.5))
def Octopus():
    """A great octopus riding the stern: spotted mantle with golden eyes, arms with paired suckers that curl from the waves."""
    skin, pink, spot = "c_7a2f86", "c_f0a0b4", "c_b04fae"
    # mantle: about 9 wide, 11 tall, 10 long, origin at its middle; faces forward (+z)
    m = clay([egg((0, 1.2, -0.6), (8.8, 9.0, 9.2), rot=(-22, 0, 0), power=2.15), egg((0, -2.6, 1.9), (7.4, 4.6, 5.4), power=2.3), *both(lambda s: egg((s * 3.1, -1.6, 2.9), (2.9, 3.1, 3.2))), egg((0, 4.6, -2.6), (3.2, 3.2, 3.6))], skin, 0.21, 6, 4200)
    for s in (-1, 1):
        press(m, [(s * 3.7, -1.35, 4.0)], 1.05, 0.4)
        press(m, through([(s * 0.8, -0.2, 4.6), (s * 1.6, 1.6, 4.2), (s * 1.4, 4.0, 2.4)], 6), 0.55, 0.22)
    noise(m, 0.12, 1.1)
    fire(m)
    sp = scatter(m, 1.5, lambda q: q.y > -1.6, 3)
    paint(m, dots(sp, 0.42), spot, 0.42)
    paint(m, lambda q: -3.4 - q.y, pink)
    p = [m]
    for s in (-1, 1):
        c, d = Vector((s * 3.62, -1.35, 3.72)), Vector((s * 0.62, 0.05, 0.8)).normalized()
        p.append(egg(tuple(c), (2.1, 2.0, 2.1), "g_ffc22e", seg=18, rings=12))
        side = Vector((0, 1, 0)).cross(d).normalized()
        q = c + d * 0.86
        p.append(bx(tuple(q), (1.35, 0.36, 0.5), BLACK, fwd=tuple(d), ch=0.12))
        p.append(egg(tuple(c + d * 0.98 + Vector((0, 0.42, 0)) + side * 0.35), (0.36, 0.36, 0.2), "c_ffffff", seg=8, rings=6))
        p.append(egg(tuple(c + Vector((0, 0.85, 0)) - d * 0.05), (2.7, 1.15, 2.6), skin, (12, s * 38, s * -12), 2.3))
        p.append(egg(tuple(c + Vector((0, -0.95, 0)) - d * 0.05), (2.5, 0.8, 2.4), skin, (0, s * 38, 0), 2.3))
    for i, q in enumerate(scatter(m, 1.25, lambda q: q.y > 2.2 or q.z < -1.5 and q.y > -2, 9)[:22 if not LOW else 8]):   # warts
        p.append(egg(tuple(q), (0.6, 0.6, 0.6), spot if i % 2 else "c_8f3f9a", seg=9, rings=6))
    piece("OctopusMantle", p, 60)

    def arm(name, pts, r, curl, inward):
        """A tapering arm through pts ending in a curl; suckers in two rows on the side facing `inward`."""
        n = 22
        base = through(pts, n)
        e, d = Vector(base[-1]), (Vector(base[-1]) - Vector(base[-2])).normalized()
        inn = Vector(inward)
        inn = (inn - d * inn.dot(d)).normalized()
        path = list(base)
        R, a = curl, 0.0
        for i in range(12 if not LOW else 6):
            step = (R * 0.6)
            a += step / R
            d2 = d * math.cos(a) + inn * math.sin(a)
            e = e + d2 * step * (0.9 if not LOW else 1.6)
            path.append(tuple(e))
            R *= 0.9 if not LOW else 0.8
        k = len(path)
        rad = [r * (1 - i / (k - 1)) ** 0.85 + 0.05 for i in range(k)]
        o = sweep(path, rad, skin, 12)
        o["tris"] = 9999
        fr = []
        for i in range(k):
            dd = (Vector(path[min(k - 1, i + 1)]) - Vector(path[max(0, i - 1)])).normalized()
            ii = Vector(inward)
            if i > n:
                ii = inn * dd.dot(d) - d * dd.dot(inn)
            ii = (ii - dd * ii.dot(dd)).normalized()
            fr.append((Vector(path[i]), dd, ii, rad[i]))

        def under(q):
            c, dd, ii, rr = min(fr, key=lambda f: (q - f[0]).length_squared)
            return (q - c).dot(ii) - 0.3 * rr
        paint(o, under, pink)
        p = [o]
        for i in range(2, k - 3, 1 if not LOW else 3):
            c, dd, ii, rr = fr[i]
            sd = dd.cross(ii)
            for s in (-1, 1):
                q = c + (ii * 0.86 + sd * s * 0.44).normalized() * rr
                ax = (ii + sd * s * 0.5).normalized()
                u = rr * 0.36
                p.append(lathe(tuple(q - ax * u * 0.2), tuple(ax), [(0, u), (u * 0.7, u * 0.88), (u * 0.15, u * 0.35), (u * 0.1, 0)] if not (LOW or K.MID) else [(0, u), (u * 0.7, u * 0.8), (u * 0.5, 0)], "c_fbd3d8", 7))
            if not LOW and i % 2 == 0:   # a spot on the back
                p.append(egg(tuple(c - ii * rr * 0.93), (rr * 0.6, rr * 0.3, rr * 0.75), spot, seg=7, rings=4))
        piece(name, p, 60)
    arm("OctopusArmA", [(0, 0, 0), (2.0, -0.6, 0), (4.2, 1.6, 0), (4.6, 4.6, 0)], 0.98, 0.95, (-1, 0, 0))
    arm("OctopusArmB", [(0, 0, 0), (2.8, -0.8, 0), (6.0, 1.4, 0), (6.9, 4.4, 0), (6.2, 6.0, 0)], 1.02, 1.05, (-1, 0, 0))
    arm("OctopusBowArm", [(0, 0, 0), (1.0, 0.2, 2.2), (2.3, 2.4, 3.6), (2.5, 4.8, 3.0)], 0.86, 0.85, (-0.6, 0, 0.8))


@nation((0.85, 0.7, 0.25), (0.4, 0.3, 0.15), (0.95, 0.9, 0.7))
def Pufferfish():
    """A pop-eyed puffer: buck teeth in pouting lips, a prickly cream belly, fluttering fins; one spike that C# plants by the dozen."""
    gold, cream, brown = "c_e8b52c", "c_faf0d2", "c_6b4414"
    h = clay([egg((0, 0.0, -0.8), (6.0, 5.0, 5.6), power=2.1), egg((0, -0.1, 1.75), (2.6, 2.2, 1.7), power=2.2), *both(lambda s: egg((s * 1.95, 0.95, 0.9), (1.9, 1.9, 1.7)))], gold, 0.12, 6, 3600)
    for s in (-1, 1):
        press(h, [(s * 2.1, 0.98, 1.6)], 0.75, 0.25)
        press(h, through([(s * 1.3, -0.9, 1.9), (s * 1.7, -0.2, 1.7), (s * 1.6, 0.4, 1.9)], 6), 0.2, 0.12)
    fire(h)
    paint(h, lambda q: -0.55 - q.y + 0.3 * q.z * 0.6 - 0.12 * math.sin(q.x * 3), cream)
    sp = scatter(h, 0.95, lambda q: q.y > 0.2 and q.z < 1.0, 4)
    paint(h, dots(sp, 0.27), brown, 0.3)
    p = [h]
    p.append(sweep(through([(-0.85, -0.12, 2.35), (-0.55, 0.42, 2.72), (0, 0.55, 2.85), (0.55, 0.42, 2.72), (0.85, -0.12, 2.35)], 12), [0.2 + 0.17 * math.sin(math.pi * i / 12) for i in range(13)], "c_f08a76", 10))
    p.append(sweep(through([(-0.85, -0.16, 2.35), (-0.5, -0.72, 2.62), (0, -0.86, 2.72), (0.5, -0.72, 2.62), (0.85, -0.16, 2.35)], 12), [0.2 + 0.17 * math.sin(math.pi * i / 12) for i in range(13)], "c_e07564", 10))
    p.append(egg((0, -0.15, 2.4), (1.4, 0.8, 0.5), "c_4a0d14"))
    for s in (-1, 1):
        p.append(bx((s * 0.21, 0.05, 2.72), (0.38, 0.5, 0.2), WHITE, up=(0, -1, 0), ch=0.05, taper=0.92))
        p.append(bx((s * 0.19, -0.42, 2.66), (0.35, 0.3, 0.2), WHITE, ch=0.05, taper=0.92))
        c, d = Vector((s * 2.08, 1.0, 1.48)), Vector((s * 0.55, 0.05, 0.85)).normalized()
        p.append(egg(tuple(c), (1.62, 1.68, 1.5), "c_fffdf2", seg=18, rings=12))
        p.append(egg(tuple(c + d * 0.42), (1.02, 1.06, 0.85), "g_3ac8c0", (0, math.degrees(math.atan2(d.x, d.z)), 0), seg=14, rings=9))
        p.append(egg(tuple(c + d * 0.62), (0.62, 0.66, 0.62), BLACK, (0, math.degrees(math.atan2(d.x, d.z)), 0), seg=12, rings=8))
        p.append(egg(tuple(c + d * 0.8 + Vector((0, 0.24, 0))), (0.24, 0.26, 0.2), "c_ffffff", seg=8, rings=6))
        p.append(egg(tuple(c + Vector((0, 0.72, -0.1))), (1.85, 0.75, 1.75), gold, (12, s * 30, s * -14), 2.3))
        p.append(egg((s * 0.36, 0.95, 2.3), (0.2, 0.2, 0.2), brown, seg=8, rings=5))
    piece("PufferFace", p, 60)
    piece("PufferSpike", [tooth((0, -0.2, 0), (0.06, 1.45, 0), 0.32, cream, verts=8), tooth((0.04, 0.72, 0), (0.062, 1.47, 0), 0.165, brown, verts=8), egg((0, 0, 0), (0.95, 0.4, 0.95), gold, seg=10, rings=6)], 50)

    def fan(name, L, a0, a1, n, w):
        """A pleated fin from the origin along +x."""
        p = []
        for i in range(n):
            a = math.radians(a0 + (a1 - a0) * i / (n - 1))
            d = Vector((math.cos(a), 0, math.sin(a)))
            q = d * L * (1 - 0.12 * abs(i / (n - 1) * 2 - 1))
            p += feather(tuple(d * 0.1 + Vector((0, 0.03 * (i % 2), 0))), tuple(q), (0, 1, 0), w, [gold, "c_f4cf5a"][i % 2], None, 0.22, 0, notch=False)
            p.append(sweep([tuple(d * 0.1), tuple(q * 0.55), tuple(q * 0.97)], [0.13, 0.11, 0.03], brown, 5))
        p.append(egg((0, 0, 0), (0.95, 0.7, 1.1), gold))
        piece(name, p, 45)
    fan("PufferFin", 2.7, -75, 60, few(7, 5), 1.15)
    fan("PufferTail", 3.9, -48, 48, few(8, 5), 1.35)
    p = []
    for i, (y, z, r) in enumerate(((0.45, 0.2, 0.55), (-0.45, 1.1, 0.42), (-0.5, -0.8, 0.5), (0.5, -1.5, 0.4), (0.55, 1.6, 0.36))):
        p.append(egg((0.0, y, z), (0.16, r * 1.7, r * 2.0), brown, (0, 0, 0), 2.2, seg=14, rings=8))
    piece("PufferSpots", p, 50)
