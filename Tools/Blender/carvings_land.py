"""Carvings of the heavy and hoofed nations: Crocodile, Bear, Deer, Tortoise, Elephant, Giraffe (see carving_kit.py)."""
import math

import bmesh
from mathutils import Vector

import kit_common as K
from kit_common import LOW, few, piece, sweep, lathe, bx, ring, stud
from sculpt import *  # noqa: F403


@nation((0.16, 0.24, 0.12), (0.55, 0.6, 0.25), (0.6, 0.66, 0.45))
def Crocodile():
    """Jaws gaping at the waterline (origin: the hinge), scutes for the rail, webbed feet and a crested tail."""
    skin, pale, bony = "c_5b7030", "c_c9c587", "c_3f5222"
    top = clay([egg((0, 0.75, 1.5), (4.5, 2.0, 5.0), power=2.6, tx=0.88), egg((0, 0.68, 5.7), (3.7, 1.15, 8.2), power=2.7, tx=0.76, ty=0.85),
                egg((0, 1.05, 9.05), (2.1, 0.95, 1.6), power=2.4), limb([(0, 1.3, 2.0), (0, 1.15, 5.0), (0, 1.1, 8.4)], [0.75, 0.5, 0.4]),
                *both(lambda s: egg((s * 1.85, 0.2, 0.9), (1.9, 2.1, 3.4), rot=(0, s * -8, 0), power=2.3)),
                *both(lambda s: egg((s * 1.12, 1.75, 1.55), (1.25, 1.25, 1.9), power=2.3, tx=0.8)),
                *both(lambda s: egg((s * 1.42, 0.62, 8.05), (1.0, 0.95, 1.2))), *both(lambda s: egg((s * 1.62, 0.55, 5.4), (0.9, 0.9, 1.6)))], skin, 0.105, 5, 4600)
    furrows(top, [[(0.62, 1.7, 2.9), (0.75, 1.35, 5.0), (0.62, 1.25, 7.6)], [(1.5, 1.3, 3.0), (1.55, 1.05, 4.6)], [(1.1, 0.95, 6.4), (1.15, 1.0, 7.4)]], 0.24, 0.13)
    for s in (-1, 1):
        press(top, [(s * 1.72, 1.8, 1.75)], 0.36, 0.18)
    if not LOW:
        for q in scatter(top, 0.5, lambda p: p.y > 0.5 and p.z > 2.6, 4):   # pitted hide
            press(top, [tuple(q)], 0.17, 0.06)
    noise(top, 0.06, 0.6)
    fire(top)
    paint(top, lambda q: 0.42 - q.y + 0.1 * math.sin(q.z * 3), pale)
    p = [top]
    jaw = clay([egg((0, -0.9, 5.2), (3.45, 0.85, 8.6), rot=(9, 0, 0), power=2.7, tx=0.78, ty=0.8), egg((0, -0.35, 1.2), (3.9, 1.5, 3.0), power=2.5),
                *both(lambda s: egg((s * 1.2, -1.2, 7.3), (0.95, 0.9, 1.4)))], pale, 0.11, 4, 1500)
    fire(jaw)
    paint(jaw, lambda q: abs(q.x) - 1.12 + 0.12 * math.sin(q.z * 2.6), skin)
    p.append(jaw)
    p.append(egg((0, 0.05, 4.4), (3.1, 0.5, 7.6), "c_b9525a", (3, 0, 0), 2.6, 0.75))
    p.append(egg((0, -0.45, 4.6), (2.9, 0.5, 7.4), "c_b9525a", (9, 0, 0), 2.6, 0.75))
    p.append(limb([(0, -0.25, 1.8), (0, -0.35, 4.2), (0, -0.8, 6.6), (0, -0.95, 7.6)], [0.8, 0.85, 0.7, 0.2], "c_d9737a", 10, 8))
    half = lambda z: 1.78 - 0.042 * (z - 2.4) ** 1.35 + (0.12 if 4.6 < z < 6.2 or z > 7.5 else 0)
    for s in (-1, 1):
        for i in range(few(11, 7)):
            z = 2.7 + 6.6 * i / (few(11, 7) - 1)
            big = 1.45 if i % 4 == 2 else 1.0
            x = s * (half(z) if z < 9 else 0.95)
            p.append(tooth((x * 0.97, 0.36, z), (x * 1.04, 0.36 - 0.72 * big, z + 0.05), 0.2 * big ** 0.5, BONE, (s * 0.08, 0, 0), 6))
            if z < 8.4:
                z2 = z + 0.33
                y2 = -0.42 - 0.16 * (z2 - 1.2) * 0.98
                p.append(tooth((x * 0.84, y2 - 0.12, z2), (x * 0.9, y2 + 0.72 * big, z2), 0.17, BONE, (s * 0.06, 0, 0), 6))
        p += eye((s * 1.45, 1.92, 1.78), 0.36, (s * 0.72, 0.05, 0.7), "g_ffc81e", lid=None)
        p.append(egg((s * 1.32, 2.3, 1.62), (1.05, 0.42, 1.5), bony, (14, -s * 14, s * 20), 2.6))
        p.append(egg((s * 0.48, 1.5, 9.15), (0.42, 0.26, 0.5), BLACK, (20, s * 20, 0)))
        for i in range(3):
            p.append(scute((s * (0.62 + 0.05 * i), 1.92 - 0.1 * i, 0.55 - 0.85 * i), (0.85, 0.42, 0.95), (s * 0.35, 1, 0), (0, 0, -1), bony))
        for i in range(4):
            p.append(scute((s * 0.42, 1.62 - 0.1 * i, 3.4 + 1.05 * i), (0.5, 0.26, 0.7), (s * 0.2, 1, 0), (0, 0, -1), bony))
    piece("CrocHead", p, 50)

    # ---- one keeled scute, foot at the origin, facing +x and up
    piece("CrocScute", [scute((0, 0, 0), (1.15, 0.75, 1.35), (0.7, 1, 0), (0, 0, -1), "trim"), scute((0.42, -0.62, 0.05), (0.8, 0.4, 0.95), (1, 0.2, 0), (0, 0, -1), bony)], 25)
    paw("CrocFoot", skin, BONE, 1.0, webbed=pale)

    path = through([(0, 0, 0), (0, 0.1, -3.4), (0, 0.35, -7.0), (0, 1.0, -10.2), (0, 2.1, -12.2)], 22)
    rad = [1.35 * (1 - (i / 22) ** 1.2) + 0.1 for i in range(23)]
    tail = clay([sweep(path, rad, skin, 14), limb([(0, 0, 1.0), (0, 0, -1.5)], [1.5, 1.3], verts=14)], skin, 0.12, 4, 1500)
    for i in range(2, 20):
        q = path[i]
        press(tail, [(0, q[1] + 1.4, q[2]), (1.4, q[1], q[2]), (0, q[1] - 1.4, q[2]), (-1.4, q[1], q[2]), (0, q[1] + 1.4, q[2])], 0.6, 0.0)
    fire(tail)
    paint(tail, lambda q: -0.35 - (q.y - 0.02 * q.z ** 2 * 0.55) + 0.1 * math.sin(q.z * 3), pale)
    p = [tail]
    for i in range(1, 22, 2 if LOW else 1):
        q, r = Vector(path[i]), rad[i]
        h = 0.95 * (1 - i / 30)
        for s in ((-1, 1) if i < 12 else (0,)):
            p.append(lock((s * r * 0.55, q.y + r * 0.6, q.z + 0.25), (s * r * 0.7, q.y + r + h * 0.7, q.z + 0.05), (s * r * 0.75, q.y + r + h, q.z - 0.5), 0.3, bony if i % 2 else "trim", 0.5, face=(1, 0, 0), verts=6, n=4))
    piece("CrocTail", p, 50)


@nation((0.24, 0.14, 0.08), (0.6, 0.4, 0.2), (0.78, 0.66, 0.5))
def Bear():
    """A roaring war-bear under an iron cap, clawed paws over the sides, a stub of a tail."""
    fur, dark, tan = "c_6b4122", "c_4a2b16", "c_b58553"
    head = clay([egg((0, 0.35, -0.1), (4.0, 3.5, 3.8), power=2.3, tx=0.9), egg((0, -0.3, 2.35), (2.0, 1.55, 2.7), power=2.5, tx=0.85, ty=0.9), limb([(0, 1.1, 0.9), (0, 0.55, 2.1), (0, 0.3, 3.3)], [1.0, 0.72, 0.5]),
                 *both(lambda s: egg((s * 1.45, -0.55, 0.8), (1.7, 2.1, 2.2), rot=(0, s * 16, 0))), *both(lambda s: egg((s * 0.95, 1.05, 1.5), (1.65, 0.7, 1.2), rot=(4, s * 10, s * 24), power=2.5)),
                 *both(lambda s: egg((s * 0.62, -0.55, 2.9), (1.1, 1.0, 1.5)))], fur, 0.1, 5, 4200)
    for s in (-1, 1):
        press(head, [(s * 1.02, 0.62, 1.86)], 0.42, 0.26)
        for k in range(3):
            press(head, through([(s * (0.18 + 0.1 * k), 0.95 - 0.24 * k, 2.2 + 0.36 * k), (s * (0.75 + 0.06 * k), 0.62 - 0.3 * k, 2.15 + 0.34 * k), (s * (1.05), 0.1 - 0.25 * k, 1.95 + 0.32 * k)], 6), 0.13, 0.1)
    noise(head, 0.05, 0.4)
    fire(head)
    paint(head, lambda q: q.z - 1.75 - 0.9 * max(0, q.y - 0.1) + 0.12 * math.sin(q.x * 7), tan)
    p = [head]
    jaw = clay([egg((0, -2.0, 1.85), (1.75, 0.75, 2.5), rot=(22, 0, 0), power=2.5, tx=0.8), egg((0, -1.4, 0.4), (2.5, 1.7, 1.9))], fur, 0.1, 4, 1000)
    fire(jaw)
    paint(jaw, lambda q: q.z - 1.35 + 0.1 * math.sin(q.x * 6), tan)
    p.append(jaw)
    p.append(egg((0, -1.15, 1.7), (1.75, 1.5, 2.3), GUM, (14, 0, 0), 2.4))
    p.append(limb([(0, -1.5, 0.9), (0, -1.6, 2.0), (0, -1.75, 2.9), (0, -2.15, 3.3)], [0.55, 0.56, 0.46, 0.15], "c_d9636b", 9, 7))
    p.append(egg((0, 0.42, 3.55), (1.2, 0.72, 0.72), BLACK, (14, 0, 0), 2.6, 0.8, 0.85))
    for s in (-1, 1):
        p += eye((s * 1.02, 0.62, 1.88), 0.25, (s * 0.35, 0, 1), "g_ff3a12", slit=False)
        p.append(tooth((s * 0.66, -0.75, 3.15), (s * 0.6, -2.0, 3.3), 0.25, WHITE, (0, 0, 0.14)))
        p.append(tooth((s * 0.6, -2.25, 2.75), (s * 0.6, -1.2, 3.0), 0.22, WHITE, (0, 0, 0.12)))
        for k in range(3):
            p.append(tooth((s * (0.12 + 0.17 * k), -0.85, 3.3), (s * (0.12 + 0.17 * k), -1.15, 3.35), 0.1, WHITE, verts=5))
            p.append(tooth((s * (0.84 + 0.04 * k), -0.8, 2.75 - 0.42 * k), (s * (0.84 + 0.04 * k), -1.2, 2.75 - 0.42 * k), 0.16, WHITE, verts=5))
        p.append(egg((s * 1.78, 1.6, -0.35), (1.25, 1.3, 0.6), fur, (-8, s * 25, s * -30)))
        p.append(egg((s * 1.8, 1.6, -0.12), (0.75, 0.82, 0.35), dark, (-8, s * 25, s * -30)))
    # Iron cap: a ridged bowl with a studded rim, three war spikes and a nose guard.
    p.append(lathe((0, 1.1, 0.0), (0, 1, 0.12), [(0, 1.72), (0.16, 1.78), (0.3, 1.66), (0.75, 1.32), (1.1, 0.72), (1.26, 0)], "iron", 20))
    p.append(ring((0, 1.2, 0.02), (0, 1, 0.12), 1.72, 0.13, "trim", 24, 6))
    for i in range(few(14, 8)):
        a = 2 * math.pi * i / few(14, 8)
        p.append(stud((math.cos(a) * 1.8, 1.36 - math.sin(a) * 0.2, math.sin(a) * 1.8), (math.cos(a), 0.2, math.sin(a)), 0.13, "iron", 7))
    for x, z, h, lean in ((0, 0.2, 1.9, 0.0), (-0.95, 0.1, 1.5, -0.55), (0.95, 0.1, 1.5, 0.55)):
        p.append(horn([(x, 2.0 - abs(x) * 0.35, z), (x + lean * 0.7, 2.2 + h * 0.5, z + 0.15), (x + lean * 1.2, 2.2 + h, z + 0.6)], 0.36, "iron", 0, 8, 7))
    p.append(bx((0, 1.0, 1.9), (0.36, 1.1, 0.16), "iron", up=(0, 1, -0.55), fwd=(0, 0.5, 1), ch=0.04))
    # Shaggy ruff.
    p += mane((0, -0.1, -0.2), [(17, 1.7, 0.75, 0.35, 0.95, 0.5, 0.5), (19, 1.85, 0.95, -0.35, 1.5, 0.6, 0.7), (19, 1.85, 1.15, -1.1, 2.0, 0.66, 0.9)], [fur, dark, "c_7f5230"])
    for k in range(5):
        x = (k - 2) * 0.4
        p.append(lock((x, -2.2, 1.2), (x * 1.2, -2.9, 1.4), (x, -3.7 + abs(x) * 0.6, 0.9), 0.33, [fur, dark][k % 2], 0.6, face=(0, 0, 1)))
    p.append(egg((0, -0.2, -1.6), (4.2, 4.2, 3.4), dark))
    piece("BearHead", p, 50)
    paw("BearPaw", fur, BONE, 1.15)
    p = [egg((0, 0, 0), (1.5, 1.4, 1.3), fur)]
    for i in range(few(12, 7)):
        a = i * 2.4
        r = 0.55 * math.sqrt((i + 1) / 12)
        o = Vector((math.cos(a) * r, math.sin(a) * r, 0))
        p.append(lock(tuple(o + Vector((0, 0, -0.2))), tuple(o * 1.7 + Vector((0, 0.1, -0.7))), tuple(o * 1.9 + Vector((0, -0.3, -1.3))), 0.3, [fur, dark][i % 2], 0.6))
    piece("BearTail", p, 50)


@nation((0.5, 0.36, 0.22), (0.95, 0.9, 0.8), (0.98, 0.94, 0.86))
def Deer():
    """A proud stag rising off the stem with a great rack of antlers and a flower garland; a white scut."""
    coat, cream, dark = "c_a8703a", "c_f2e6cc", "c_5a3518"
    head = clay([egg((0, 0.15, 0), (1.75, 1.75, 2.2), power=2.2, tx=0.85), limb([(0, 0.2, 0.5), (0, -0.2, 1.7), (0, -0.55, 2.75)], [0.78, 0.56, 0.44], verts=14), egg((0, -0.6, 2.8), (0.92, 0.75, 0.85), power=2.4),
                 limb([(0, -0.25, 0.1), (0, -1.1, -0.7), (0, -2.4, -1.2), (0, -4.0, -1.0)], [0.75, 0.85, 1.05, 1.35], verts=16),
                 egg((0, -0.6, 0.6), (1.2, 0.9, 1.9), rot=(18, 0, 0)), *both(lambda s: egg((s * 0.55, 0.52, 0.55), (0.6, 0.35, 0.9), rot=(12, s * 8, s * 16)))], coat, 0.065, 6, 3600)
    for s in (-1, 1):
        press(head, [(s * 0.68, 0.24, 0.72)], 0.28, 0.13)
        press(head, through([(s * 0.18, -0.78, 3.15), (s * 0.42, -0.75, 2.6), (s * 0.5, -0.6, 1.9)], 6), 0.09, 0.07)
        press(head, through([(s * 0.5, -0.05, 1.0), (s * 0.45, -0.3, 1.8)], 5), 0.12, 0.05)
    fire(head)
    paint(head, lambda q: max(0.62 - abs(q.x) - 1.2 * abs(q.z + 0.1 - 0.25 * (q.y + 2.2)) * (q.y < -1.0) - (0.9 if q.y >= -1.0 else 0), -0.62 - q.y - 0.12 * q.z if q.z > 0.4 else -1), cream)
    p = [head, egg((0, -0.46, 3.17), (0.58, 0.42, 0.3), BLACK, (10, 0, 0), 2.5)]
    for s in (-1, 1):
        p += eye((s * 0.66, 0.24, 0.74), 0.2, (s, 0.02, 0.45), "c_3a1d0c", slit=False)
        p.append(egg((s * 0.62, 0.45, 0.72), (0.3, 0.12, 0.55), coat, (6, s * 14, s * 26)))
        # leaf-shaped ears held out to the side
        d = Vector((s * 1.0, 0.28, -0.25))
        r = Vector((s * 0.7, 0.62, -0.35))
        p += feather(r, r + d * 1.65, (0, 0.35, 1), 0.85, coat, None, 0.16, 0.05, notch=False)
        p += feather(r + Vector((0, 0, 0.1)), r + d * 1.4 + Vector((0, 0, 0.12)), (0, 0.35, 1), 0.5, "c_e8c3a0", None, 0.12, 0.05, notch=False)
        # antlers: a sweeping beam with tines all pointing up
        beam = through([(s * 0.42, 0.9, -0.2), (s * 1.3, 2.4, -1.1), (s * 3.0, 3.9, -1.7), (s * 4.0, 6.0, -1.1), (s * 3.6, 7.9, -0.1)], 18)
        p.append(sweep(beam, [(0.33 * (1 - i / 18) ** 0.7 + 0.03) * (1 + 0.06 * math.sin(i * 2.4)) for i in range(19)], BONE, 9))
        p.append(ring(beam[0], (s * 0.5, 0.8, -0.4), 0.34, 0.1, BONE, 12, 6))
        for i, (o, L) in ((2, ((0.15, 0.35, 1.0), 1.7)), (6, ((0.15, 1.0, 0.65), 2.3)), (9, ((-0.1, 1.0, 0.5), 2.5)), (12, ((-0.35, 1.0, 0.45), 2.1)), (15, ((0.5, 1.0, -0.2), 1.4))):
            a, d = Vector(beam[i]), Vector((s * o[0], o[1], o[2])).normalized()
            p.append(horn([tuple(a), tuple(a + d * L * 0.5 + Vector((0, -0.12 * L, 0.12 * L))), tuple(a + d * L)], 0.2, BONE, 0, 7, 8))
    # A garland of leaves and blossoms round the neck, and chest ruff.
    for i in range(few(20, 11)):
        a = 2 * math.pi * i / few(20, 11)
        o = Vector((math.cos(a), 0.42 * math.sin(a), 0.95 * math.sin(a)))
        c = Vector((0, -1.75, -1.02)) + o * 1.08
        if i % 3 == 0:
            for k in range(1 if LOW else 5):
                b = 2 * math.pi * k / 5
                p.append(egg(tuple(c + o * 0.16 + Vector((0, math.sin(b) * 0.2, math.cos(b) * 0.2))), (0.24, 0.24, 0.24), ["c_e05a5a", "c_f5f0ff"][i // 3 % 2], seg=7, rings=5))
            p.append(egg(tuple(c + o * 0.28), (0.2, 0.2, 0.2), "c_f2b92a", seg=7, rings=5))
        else:
            p += feather(tuple(c), tuple(c + o * 0.42 + Vector((0.3 * math.sin(i * 3), -0.45, 0.2))), tuple(o), 0.42, ["c_4f7a2c", "c_6d9a3a"][i % 2], "c_3a5c20", 0.07, 0.1, notch=False)
    for k in range(7):
        x = (k - 3) * 0.24
        p.append(lock((x, -2.5, -0.35), (x * 1.3, -3.2, 0.25), (x * 1.1, -4.1 + abs(x) * 0.5, -0.05), 0.24, cream if k % 2 else "c_d9c29a", 0.6, face=(0, 0, 1)))
    piece("DeerHead", p, 50)

    # cluster of dapples, flat against the hull (x out)
    p = []
    for i, (y, z, r) in enumerate(((0.0, 0.0, 0.5), (0.62, 1.25, 0.4), (-0.7, 1.1, 0.34), (0.45, -1.3, 0.42), (-0.62, -1.05, 0.36))):
        p.append(egg((0.02, y, z), (0.16, r * 1.1, r * 1.9), cream, (12 * math.sin(i), 0, 0), 2.3, seg=14, rings=8))
    piece("Dapples", p, 50)

    p = [egg((0, 0.5, -0.15), (0.7, 1.4, 0.6), coat)]
    for i in range(few(15, 9)):
        f = i / (few(15, 9) - 1)
        x = 0.5 * math.sin(i * 2.4)
        p.append(lock((x * 0.5, 0.2 + 0.9 * f, -0.3), (x, 1.0 + 0.9 * f, -0.75), (x * 1.5, 1.6 + 0.9 * f, -0.7 - 0.3 * (1 - f)), 0.3, WHITE, 0.6, face=(0, 0, -1)))
    piece("DeerTail", p, 50)


@nation((0.15, 0.3, 0.28), (0.6, 0.55, 0.3), (0.55, 0.62, 0.5))
def Tortoise():
    """A carved shell for the waist (unit size: C# stretches it to the hull), a beaked head and scaled flippers."""
    # ---- shell: a dome 1 long, 1 wide, 0.5 high, with raised scutes. Laid out in the stretched size (12 x 7 x 21 m).
    S = Vector((12, 7, 21))
    dome = lambda r, a: Vector((0.5 * r * math.cos(a), 0.5 * math.sqrt(max(0, 1 - r ** 2.3)), 0.5 * r * math.sin(a)))
    big = lambda q: Vector((q.x * S.x, q.y * S.y, q.z * S.z))
    top = [dome(abs(z), math.pi / 2 if z > 0 else -math.pi / 2) for z in (-0.72, -0.37, 0.0, 0.37, 0.72)]
    top += [dome(r, a) for s_ in (1, -1) for r, a in ((0.78, s_ * 0.95), (0.62, s_ * 0.3), (0.62, math.pi - s_ * 0.3), (0.78, math.pi - s_ * 0.95))]
    rim = [dome(0.985, 2 * math.pi * (i + 0.5) / 26) for i in range(26)]
    seeds = [big(q) for q in top + rim]
    n = len(top)

    def cell(q):
        d = sorted(((big(q) - c).length, i) for i, c in enumerate(seeds))
        return d[1][0] - d[0][0], d[0][1], d[0][0]
    bm = bmesh.new()
    rings, seg = (9, 24) if LOW else (16, 40) if K.MID else (26, 72)

    def at(r, a):
        q = dome(r, a)
        gap, i, d = cell(q)
        lift = -0.018 * max(0, 1 - gap / 0.5) + 0.014 * max(0, 1 - d / 2.6) + (0 if LOW or gap < 0.5 else 0.0028 * math.cos(gap * 7))
        return bm.verts.new(K.B(q + Vector((q.x, q.y * 1.3 + 0.03, q.z)).normalized() * lift))
    hub = at(0, 0)
    rows = [[at(math.sin((i / rings) * math.pi / 2) ** 0.92, 2 * math.pi * j / seg) for j in range(seg)] for i in range(1, rings + 1)]
    for j in range(seg):
        bm.faces.new((hub, rows[0][j], rows[0][(j + 1) % seg]))
        for a, b in zip(rows, rows[1:]):
            bm.faces.new((a[j], b[j], b[(j + 1) % seg], a[(j + 1) % seg]))
    from sculpt import _new
    o = _new("shell", bm, "c_35755d")
    def only(test):
        def f(q):
            gap, i, _ = cell(q)
            return gap if test(i) else -gap
        return f
    paint(o, only(lambda i: i < n and i % 2 == 1), "c_4c9174")
    paint(o, only(lambda i: i >= n), "c_a39a4e")
    if not LOW:
        paint(o, lambda q: 0.24 - cell(q)[0], "c_1d3b34")
    piece("TortoiseShell", [o], 60)

    skin, pale, dk = "c_6f8a4a", "c_c2bb7a", "c_3f5a35"
    neck = through([(0, -0.9, -0.9), (0, 0.1, 0.9), (0, 1.3, 1.7), (0, 2.1, 2.7)], 12)
    head = clay([sweep(neck, [1.25 - 0.035 * i for i in range(13)], skin, 16), egg((0, 2.4, 3.4), (2.1, 1.75, 2.7), power=2.4, tx=0.82, ty=0.85), egg((0, 2.05, 4.2), (1.45, 1.2, 1.4), power=2.5),
                 *both(lambda s: egg((s * 0.75, 2.2, 3.0), (0.9, 1.1, 1.5))), *both(lambda s: egg((s * 0.62, 2.95, 3.65), (0.8, 0.42, 1.2), rot=(12, 0, s * 18)))], skin, 0.08, 5, 3300)
    for i in range(1, 11):
        q, d = Vector(neck[i]), (Vector(neck[min(12, i + 1)]) - Vector(neck[i - 1])).normalized()
        up = Vector((0, d.z, -d.y))
        press(head, [tuple(q + Vector((math.cos(a), 0, 0)) * 1.22 + up * math.sin(a) * 1.22) for a in (2 * math.pi * k / 12 for k in range(13))], 0.2, 0.13)
    for s in (-1, 1):
        press(head, [(s * 0.88, 2.62, 3.85)], 0.3, 0.16)
        press(head, through([(s * 0.1, 1.95, 4.9), (s * 0.6, 1.9, 4.4), (s * 0.85, 2.0, 3.6), (s * 1.0, 2.2, 3.1)], 8), 0.11, 0.1)
    fire(head)
    paint(head, lambda q: 1.62 - q.y + (0.9 * (q.z - 2.6) * 0.3) if q.z > 2.2 else (q.z * 0.75 + 0.1 - q.y - 0.55), pale)
    p = [head]
    p.append(fire(clay([limb([(0, 2.75, 4.35), (0, 2.5, 4.9), (0, 1.9, 5.08)], [0.5, 0.42, 0.06], verts=12), egg((0, 2.25, 4.6), (1.15, 0.75, 0.9), power=2.6)], "c_d8c98a", 0.06, 3, 500)))
    for s in (-1, 1):
        p += eye((s * 0.84, 2.62, 3.86), 0.24, (s * 0.8, 0, 0.6), "g_ffd23a", slit=False)
        p.append(egg((s * 0.76, 2.9, 3.8), (0.62, 0.26, 0.85), skin, (10, -s * 10, s * 26), 2.5))
        p.append(egg((s * 0.2, 2.58, 4.98), (0.13, 0.1, 0.12), BLACK, seg=7, rings=5))
        for i in range(4):
            p.append(scute((s * 0.36, 3.25 - 0.03 * i * i, 3.6 - 0.55 * i), (0.6, 0.16, 0.6), (s * 0.3, 1, 0), (0, 0, -1), dk))
    piece("TortoiseHead", p, 50)

    def flipper(name, L):
        w = L * 0.42
        p = fin([(0, 0.35 * w), (0.3 * L, 0.62 * w), (0.72 * L, 0.4 * w), (L, -0.35 * w), (0.8 * L, -0.42 * w), (0.4 * L, -0.42 * w), (0, -0.45 * w)], 0.62, skin, ((0, 0, 0), (1, -0.2, -0.25), (0, 0, 1)))
        o = clay(p, skin, 0.1, 2, 1000)
        u = Vector((1, -0.2, -0.25)).normalized()
        v = Vector((0, 0, 1))
        seeds = [u * L * (0.06 + 0.15 * i) + v * w * (0.32 * (j - 1) + (0.16 if i % 2 else 0)) for i in range(7) for j in range(4)]

        def gap(q):
            d = sorted(((q - c - Vector((0, q.y - c.y, 0))).length, k) for k, c in enumerate(seeds))
            return d[1][0] - d[0][0], d[0][1]
        fire(o)
        if not LOW:
            paint(o, lambda q: gap(q)[0] - 0.12, dk, 0.2)
        paint(o, lambda q: -0.02 - (q - u * q.dot(u)).y, pale)
        p = [o]
        piece(name, p, 50)
    flipper("TurtleFlipper", 6.4)
    flipper("TurtleHindFlipper", 4.0)


@nation((0.38, 0.38, 0.4), (0.75, 0.7, 0.6), (0.7, 0.7, 0.72))
def Elephant():
    """A royal war elephant: embroidered headdress and gold browband, banded tusks, a wrinkled trunk and sail-like ears."""
    hide, dk, pink = "c_80848c", "c_5c6068", "c_b58480"
    head = clay([egg((0, 0.1, -0.1), (3.9, 3.9, 3.6), power=2.3, tx=0.9), *both(lambda s: egg((s * 0.85, 1.3, 0.1), (1.9, 1.7, 2.4))), limb([(0, 0.4, 1.0), (0, -0.6, 1.7), (0, -1.5, 2.3)], [1.35, 1.05, 0.9]),
                 *both(lambda s: egg((s * 1.35, -0.95, 0.9), (1.5, 1.9, 2.0))), *both(lambda s: egg((s * 1.35, 0.75, 1.15), (0.95, 0.5, 1.2), rot=(12, s * 12, s * 22))), egg((0, -1.9, 0.7), (1.7, 1.2, 2.0), rot=(24, 0, 0))], hide, 0.095, 6, 3800)
    for s in (-1, 1):
        press(head, [(s * 1.52, 0.42, 1.25)], 0.32, 0.17)
        for k in range(4):
            a = 0.35 + 0.3 * k
            press(head, through([(s * 1.52 + s * 0.5 * math.cos(a), 0.4 - 0.55 * math.sin(a), 1.2 - 0.2 * k), (s * 1.5, 0.4 - 0.85 - 0.12 * k, 1.3 - 0.1 * k)], 4), 0.09, 0.05)
    noise(head, 0.05, 0.5)
    fire(head)
    p = [head]
    for s in (-1, 1):
        p += eye((s * 1.5, 0.42, 1.28), 0.22, (s, 0, 0.6), "g_ffb02a", slit=False)
        p.append(egg((s * 1.42, 0.7, 1.25), (0.62, 0.26, 0.85), hide, (14, -s * 8, s * 24), 2.5))
        t = through([(s * 1.05, -1.2, 1.5), (s * 1.6, -2.7, 3.2), (s * 1.9, -2.9, 5.6), (s * 1.6, -1.3, 7.6), (s * 1.25, 0.5, 8.6)], 20)
        p.append(sweep(t, [0.5 * (1 - (i / 20) ** 1.8) + 0.03 for i in range(21)], BONE, 12))
        for i, w in ((1, 0.62), (6, 0.55), (12, 0.42)):
            d = Vector(t[i + 1]) - Vector(t[i - 1])
            p.append(lathe(t[i], tuple(d), [(-0.2, w - 0.02), (-0.17, w + 0.06), (0.17, w + 0.05), (0.2, w - 0.03)], "c_e0aa32", 14, cap=False))
        for i in (16, 18):
            d = Vector(t[i + 1]) - Vector(t[i - 1])
            p.append(lathe(t[i], tuple(d), [(-0.1, 0.26), (0.1, 0.24)], "iron", 12, cap=False))
    # Headdress: a draped red cloth with a gold hem, tassels, a great jewel and a plume.
    bm = bmesh.new()
    nu, nv = few(16, 8), few(10, 6)
    grid = []
    for j in range(nv + 1):
        v = j / nv
        row = []
        for i in range(nu + 1):
            u = i / nu * 2 - 1
            drop = v * (1 - 0.45 * abs(u) ** 2)
            a = -0.95 + 2.15 * drop          # over the crown to the forehead
            r = 2.24 + 0.05 * math.cos(u * 12) * v
            row.append(bm.verts.new(K.B((u * (1.75 - 0.35 * v) * 1.06, 0.15 + r * math.cos(a) * (1 - 0.16 * u * u), -0.1 + r * math.sin(a) * 0.93))))
        grid.append(row)
    for a, b in zip(grid, grid[1:]):
        for i in range(nu):
            f1 = bm.faces.new((a[i], a[i + 1], b[i + 1], b[i]))
    from sculpt import _new
    cloth = _new("cloth", bm, "c_9c2230")
    m = cloth.modifiers.new("t", "SOLIDIFY")
    m.thickness, m.offset = 0.12, 1
    K._activate(cloth)
    import bpy
    bpy.ops.object.modifier_apply(modifier=m.name)
    p.append(cloth)
    hem = [U(cloth.data.vertices[nv * (nu + 1) + i].co) for i in range(nu + 1)]
    p.append(sweep([tuple(q + Vector((0, 0, 0.05))) for q in hem], [0.11] * len(hem), "c_e0aa32", 6))
    for i in range(1, nu, 2):
        q = hem[i]
        p.append(lathe(tuple(q + Vector((0, -0.05, 0.1))), (0, -1, 0.1), [(0, 0.05), (0.06, 0.13), (0.16, 0.1), (0.5, 0.17), (0.52, 0)], "c_e0aa32", 8))
    p.append(egg((0, 1.05, 2.0), (0.85, 1.05, 0.4), "c_e0aa32", (-20, 0, 0)))
    p.append(egg((0, 1.07, 2.12), (0.52, 0.7, 0.36), "g_28c8b4", (-20, 0, 0)))
    for i in range(5):
        a = (i - 2) * 0.32
        p += feather((a * 0.4, 2.2, 0.3), (a * 2.6, 4.3 - abs(a) * 0.9, -0.5), (0, 0.3, 1), 0.7, ["c_f0e6cf", "c_9c2230"][i % 2], "c_e0aa32", 0.08, 0.06)
    p.append(lathe((0, 1.95, 0.35), (0, 1, 0), [(0, 0.45), (0.18, 0.42), (0.35, 0.22), (0.5, 0.2)], "c_e0aa32", 12))
    p.append(egg((0, -0.4, -1.5), (4.1, 4.6, 3.6), hide))
    piece("ElephantHead", p, 50)

    # trunk: origin at its root
    path = through([(0, 0.3, -0.3), (0, -1.3, 0.9), (0, -3.1, 2.1), (0, -4.0, 3.7), (0, -3.3, 5.2), (0, -2.1, 5.6)], 30)
    rad = [(0.98 * (1 - i / 30) + 0.4 * (i / 30)) * (1 + (0.05 if i % 2 else -0.05) * (0 if LOW else 1)) for i in range(31)]
    p = [sweep(path, rad, hide, 14)]
    p.append(lathe(path[-1], (0, 1, 0.25), [(-0.1, 0.36), (0.12, 0.5), (0.2, 0.42), (0.1, 0.24), (-0.15, 0.1)], pink, 14))
    p.append(tooth((0, path[-1][1] + 0.1, path[-1][2] + 0.42), (0, path[-1][1] + 0.55, path[-1][2] + 0.5), 0.18, hide))
    for i in (6, 12, 18):
        d = Vector(path[i + 1]) - Vector(path[i - 1])
        r = rad[i] * 1.02
        p.append(lathe(path[i], tuple(d), [(-0.22, r), (-0.18, r + 0.12), (0.18, r + 0.1), (0.22, r)], "c_e0aa32", 16, cap=False))
        for k in range(few(8, 5)):
            a = 2 * math.pi * k / few(8, 5)
            dn = d.normalized()
            o = Vector((math.cos(a), 0, 0)) + Vector((0, dn.z, -dn.y)) * math.sin(a)
            p.append(stud(tuple(Vector(path[i]) + o * (r + 0.1)), tuple(o), 0.12, "c_9c2230", 7))
    piece("ElephantTrunk", p, 50)

    # ear: root at the origin, spreading along +x, front facing +z
    out = [(0, 1.0), (0.7, 2.2), (2.0, 2.7), (3.3, 2.2), (3.9, 0.9), (3.7, -0.5), (3.0, -1.7), (2.1, -2.9), (1.2, -2.5), (0.5, -1.4), (0, -0.7)]
    p = fin(out, 0.42, hide, ((0, 0, 0), (1, 0, 0), (0, 1, 0)))
    p += fin([(0.35 + (x - 0.35) * 0.78, y * 0.76) for x, y in out], 0.3, pink, ((0, 0, 0.17), (1, 0, 0.02), (0, 1, 0)))
    for x, y in ((2.9, 1.7), (3.1, 0.3), (2.5, -1.2), (1.5, -1.8)):
        p.append(sweep(through([(0.3, 0.1, 0.3), (x * 0.55, y * 0.5 + 0.15, 0.4), (x, y, 0.24)], 6), [0.13, 0.12, 0.11, 0.09, 0.07, 0.05, 0.02], hide, 5))
    for y in (-2.3, -2.75):
        p.append(ring((1.75 - (y + 2.3) * 0.6, y, 0.05), (1, 0, 0.3), 0.36, 0.07, "c_e0aa32", 14, 6))
    piece("ElephantEar", p, 50)


@nation((0.55, 0.3, 0.1), (0.95, 0.75, 0.35), (0.98, 0.85, 0.55))
def Giraffe():
    """A patchwork neck 17 high, head and ossicones on top; coat patches for the hull."""
    coat, patch, cream = "c_f0c465", "c_9a5420", "c_fbeccb"
    H, N = 17.0, 34
    RR = lambda i: 1.4 - 0.024 * i
    path = through([(0, -0.6, -0.4), (0, H * 0.32, 0.9), (0, H * 0.7, 2.0), (0, H, 3.6)], N)
    neck = clay([sweep(path, [RR(i) for i in range(N + 1)], coat, 18), egg((0, H + 0.45, 4.2), (1.6, 1.6, 2.2), power=2.2, tx=0.85),
                 limb([(0, H + 0.5, 4.5), (0, H + 0.12, 5.7), (0, H - 0.2, 6.7)], [0.68, 0.52, 0.46], verts=14), egg((0, H - 0.22, 6.75), (1.0, 0.85, 0.9), power=2.4),
                 *both(lambda s: egg((s * 0.6, H + 0.75, 4.75), (0.55, 0.36, 0.9), rot=(10, 0, s * 18)))], coat, 0.1, 5, 5200)
    for s in (-1, 1):
        press(neck, [(s * 0.68, H + 0.5, 4.85)], 0.28, 0.12)
        press(neck, through([(s * 0.15, H - 0.45, 7.15), (s * 0.48, H - 0.42, 6.5), (s * 0.55, H - 0.2, 5.8)], 6), 0.1, 0.08)
    # Coat: cells of a jittered grid round the neck, cream lines between them.
    seeds = []
    for i in range(1, N - 3):
        q, d = Vector(path[i]), (Vector(path[i + 1]) - Vector(path[i - 1])).normalized()
        r, up = RR(i), Vector((0, d.z, -d.y))
        for k in range(5 if i % 2 else 4):
            a = 2 * math.pi * (k + 0.35 * math.sin(i * 1.9 + k)) / (5 if i % 2 else 4) + i * 0.55
            if i % 2 == 0 and not LOW or i % 2:
                seeds.append(q + Vector((math.cos(a), 0, 0)) * r + up * math.sin(a) * r)
    fire(neck)

    def cells(q):
        d = sorted((q - c).length for c in seeds)
        return d[1] - d[0] - (0.24 if not LOW else 0.3) if q.y < H - 0.1 and q.z < 5.0 else -1
    paint(neck, cells, patch)
    paint(neck, lambda q: q.z - 5.7, cream)
    p = [neck]
    for s in (-1, 1):
        p += eye((s * 0.66, H + 0.5, 4.87), 0.21, (s, 0, 0.4), "c_2a1408", slit=False)
        for k in range(3):
            p.append(tooth((s * 0.78, H + 0.68, 4.75 + 0.12 * k), (s * 1.05, H + 0.8, 4.75 + 0.17 * k), 0.035, BLACK, verts=4))
        p.append(limb([(s * 0.38, H + 1.05, 3.9), (s * 0.5, H + 1.75, 3.7), (s * 0.55, H + 2.25, 3.65)], [0.24, 0.17, 0.17], coat, 9, 6))
        p.append(egg((s * 0.56, H + 2.35, 3.65), (0.5, 0.42, 0.5), "c_5a2c10"))
        r = Vector((s * 0.7, H + 0.85, 3.7))
        d = Vector((s, 0.22, -0.25))
        p += feather(r, r + d * 1.5, (0, 0.3, 1), 0.62, coat, None, 0.15, 0.05, notch=False)
        p += feather(r + Vector((0, 0, 0.09)), r + d * 1.25 + Vector((0, 0, 0.1)), (0, 0.3, 1), 0.36, "c_e2a58c", None, 0.1, 0.05, notch=False)
        p.append(egg((s * 0.24, H + 0.02, 7.12), (0.15, 0.13, 0.12), BLACK, seg=7, rings=5))
    for i in range(1, N):   # brush mane down the back
        q, d = Vector(path[i]), (Vector(path[min(N, i + 1)]) - Vector(path[i - 1])).normalized()
        b, r = Vector((0, d.z, -d.y)), RR(i)
        for x in ((0,) if LOW else (-0.1, 0.1)):
            p.append(lock(tuple(q + b * r * 0.8 + Vector((x, 0, 0))), tuple(q + b * (r + 0.45) + Vector((x, 0, 0)) + d * 0.25), tuple(q + b * (r + 0.62) + Vector((x * 2, 0, 0)) + d * 0.75), 0.2, "c_6b3414" if i % 2 else "c_80431c", 0.5, face=(1, 0, 0), verts=5, n=4))
    for y, r in ((1.3, 1.36), (1.62, 1.34)):   # beaded collars
        p.append(ring((0, y, 0.4), (0, 1, 0.38), r + 0.18, 0.12, "accent" if y < 1.5 else "c_2c8f8a", 26, 6))
    for i in range(few(18, 9)):
        a = 2 * math.pi * i / few(18, 9)
        p.append(tooth((math.cos(a) * 1.58, 1.18 - 0.36 * math.sin(a), 0.36 + math.sin(a) * 1.48), (math.cos(a) * 1.84, 0.65 - 0.36 * math.sin(a), 0.4 + math.sin(a) * 1.73), 0.13, "c_e0aa32", verts=5))
    piece("GiraffeNeck", p, 50)

    # coat patches, flat against the hull (x out)
    p = []
    for i, (y, z, w, h) in enumerate(((0.5, 0.1, 1.5, 1.05), (-0.62, 0.95, 1.35, 0.95), (-0.68, -0.78, 1.45, 0.95), (0.55, 1.75, 1.2, 0.95), (0.5, -1.55, 1.2, 0.95))):
        o = [(math.cos(a) * w * 0.5 * (1 + 0.13 * math.sin(a * 5 + i)), math.sin(a) * h * 0.5 * (1 + 0.1 * math.cos(a * 4 + i))) for a in (2 * math.pi * k / 7 for k in range(7))]
        p += fin(o, 0.2, patch, ((0.02, y, z), (0, 0, 1), (0, 1, 0)))
    piece("GiraffePatches", p, 50)
