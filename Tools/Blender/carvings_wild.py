"""Carvings of the cats, birds and crawling things: Cat, Leopard, Sabertooth, Crane, Peacock, Spider, Scorpion,
Dragon and the Ghost Fleet (see carving_kit.py)."""
import math

import bmesh
from mathutils import Vector

import kit_common as K
from kit_common import LOW, few, piece, sweep, lathe, bx, ring, stud, spiral
from sculpt import *  # noqa: F403


def big_cat(fur, pale, iris, nose, jaws=True, slim=1.0, ears="round", inner="c_7c4a34", heavy=1.0):
    """A great cat's head and neck, facing +z round the origin. Returns (head clay after firing, other parts)."""
    w = slim
    parts = [egg((0, 0.2, 0), (2.4 * w, 2.25, 2.6), power=2.3, tx=0.85), limb([(0, 0.75, 0.6), (0, 0.52, 1.35), (0, 0.3, 1.95)], [0.6, 0.48, 0.4], verts=14),
             *both(lambda s: egg((s * 0.4 * w, -0.12, 1.65), (0.95 * w, 0.85, 1.05), power=2.3)), *both(lambda s: egg((s * 0.9 * w, -0.35, 0.7), (0.9, 1.25, 1.4), rot=(0, s * 18, 0))),
             *both(lambda s: egg((s * 0.62 * w, 0.84, 1.05), (1.0, 0.4 * heavy, 0.75), rot=(6, s * 10, s * 22), power=2.4)),
             limb([(0, 0.0, -0.4), (0, -0.8, -1.5), (0, -1.9, -2.5), (0, -3.2, -2.7)], [1.05, 1.2, 1.4, 1.6], verts=18)]
    if not jaws:
        parts.append(egg((0, -0.72, 1.1), (1.15 * w, 0.75, 1.6), rot=(8, 0, 0), power=2.4))
    head = clay(parts, fur, 0.075, 6, 4400)
    for s in (-1, 1):
        press(head, [(s * 0.68 * w, 0.48, 1.3)], 0.34, 0.2)
        press(head, through([(s * 0.12, 1.22, 1.1), (s * 0.18, 0.92, 1.38)], 5), 0.11, 0.08)
        press(head, [(0, 0.05, 2.25), (0, -0.4, 2.2)], 0.1, 0.09)
        if jaws:
            press(head, through([(s * 0.35, 0.7, 1.58), (s * 0.5, 0.33, 1.68), (s * 0.95, 0.1, 1.2)], 8), 0.12, 0.09)
        else:
            press(head, through([(0, -0.42, 2.12), (s * 0.35, -0.55, 1.98), (s * 0.68, -0.4, 1.55), (s * 0.9, -0.12, 1.15)], 8), 0.1, 0.1)
    fire(head)
    if pale:
        paint(head, lambda q: 0.55 - ((abs(q.x) - 0.33) ** 2 / 0.4 + (q.y + 0.25) ** 2 / 0.4 + (q.z - 1.9) ** 2 / 0.7), pale)
        paint(head, lambda q: -0.55 - q.y + 0.42 * q.z - 0.5 * abs(q.x) if q.z < 0.9 else -0.6 - q.y, pale)
    p = [egg((0, 0.42, 2.08), (0.68, 0.4, 0.4), nose, (18, 0, 0), 2.5, 0.8, 0.8)]
    if jaws:
        jaw = clay([egg((0, -1.25, 1.0), (1.25 * w, 0.58, 1.85), rot=(24, 0, 0), power=2.4, tx=0.78), egg((0, -0.95, 0.15), (1.6 * w, 1.1, 1.2))], fur, 0.07, 5, 1000)
        fire(jaw)
        paint(jaw, lambda q: q.z - 0.4 + q.y * 0.35, pale or fur)
        p += [jaw, egg((0, -0.7, 0.9), (1.25 * w, 1.05, 1.45), GUM, (12, 0, 0), 2.4)]
        p.append(limb([(0, -0.92, 0.5), (0, -1.0, 1.3), (0, -1.1, 1.85), (0, -1.38, 2.12)], [0.38, 0.38, 0.31, 0.12], "c_d9636b", 9, 7))
    for s in (-1, 1):
        p += eye((s * 0.68 * w, 0.48, 1.28), 0.23, (s * 0.38, 0, 1), iris)
        if jaws:
            p.append(tooth((s * 0.38, -0.38, 1.93), (s * 0.34, -1.12, 2.02), 0.15, WHITE, (0, 0, 0.1)))
            p.append(tooth((s * 0.38, -1.28, 1.72), (s * 0.38, -0.7, 1.88), 0.12, WHITE, (0, 0, 0.08)))
            for k in range(3):
                p.append(tooth((s * (0.08 + 0.12 * k), -0.4, 2.0), (s * (0.08 + 0.12 * k), -0.58, 2.04), 0.065, WHITE, verts=5))
                p.append(tooth((s * (0.52 + 0.03 * k), -0.44, 1.66 - 0.26 * k), (s * (0.53 + 0.03 * k), -0.68, 1.66 - 0.26 * k), 0.095, WHITE, verts=5))
        if ears == "round":
            p.append(egg((s * 1.02 * w, 1.32, 0.05), (0.9, 0.95, 0.42), fur, (0, s * 20, s * -28)))
            p.append(egg((s * 1.0 * w, 1.32, 0.2), (0.55, 0.62, 0.25), inner, (0, s * 20, s * -28)))
        else:
            for m, k, dz in ((fur, 1.0, 0.0), (inner, 0.66, 0.16)):
                bm = bmesh.new()
                c = Vector((s * 0.88 * w, 0.9, 0.1 + dz))
                pts = [(-0.62, 0), (-0.42, 0.75), (0.12, 1.75), (0.5, 0.85), (0.62, 0)]
                f = [bm.verts.new(K.B(c + Vector((s * x * k, y * k + (1 - k) * 0.2, 0.1 - 0.12 * abs(x))))) for x, y in pts]
                b = [bm.verts.new(K.B(c + Vector((s * x * k * 0.95, y * k * 0.97 + (1 - k) * 0.2, -0.22)))) for x, y in pts]
                bm.faces.new(f)
                hub = bm.verts.new(K.B(c + Vector((0, 0.35 * k, -0.5 if k == 1.0 else -0.22))))
                for i in range(5):
                    bm.faces.new((b[i], b[(i + 1) % 5], hub))
                for i in range(5):
                    bm.faces.new((f[i], f[(i + 1) % 5], b[(i + 1) % 5], b[i]))
                bmesh.ops.triangulate(bm, faces=bm.faces)
                from sculpt import _new
                p.append(_new("ear", bm, m))
    return head, p


def whiskers(p, m, L=2.4):
    for s in (-1, 1):
        for k in range(4 if not LOW else 3):
            a = Vector((s * 0.72, 0.0 - 0.13 * k, 1.85))
            p.append(sweep(through([tuple(a), tuple(a + Vector((s * L * 0.5, 0.16 - 0.1 * k, 0.12))), tuple(a + Vector((s * L, 0.12 - 0.34 * k, -0.35)))], 6), [0.05, 0.045, 0.04, 0.03, 0.025, 0.018, 0.006], m, 4))


def tail(name, path, radii, fur, bands=None, tip=None, n=22):
    q = through(path, n)
    r = [v[0] for v in through([(x, 0, 0) for x in radii], n)]
    o = sweep(q, r, fur, 10)
    if bands and not LOW:
        o["tris"] = 9999
        paint(o, bands, tip)
    p = [o, egg(q[-1], (r[-1] * 2.2,) * 3, tip or fur, seg=10, rings=7)]
    piece(name, p, 50)


@nation((0.08, 0.07, 0.1), (0.55, 0.35, 0.7), (0.35, 0.3, 0.42))
def Cat():
    """A sly temple cat: pointed ears with gold rings, a jewelled collar with a bell, and a long curling tail."""
    fur, gold = "c_24212e", "c_e0aa32"
    head, p = big_cat(fur, None, "g_7dff3a", "c_d9738c", jaws=False, slim=0.92, ears="point", inner="c_8c5ab8", heavy=0.8)
    paint(head, lambda q: 0.18 - abs(q.x) - 0.5 * abs(q.y - 1.05) if q.z > 0.6 else -1, "c_8c5ab8")
    p.append(head)
    whiskers(p, WHITE, 2.7)
    for s in (-1, 1):
        for k in range(2):
            p.append(ring((s * (1.32 - 0.1 * k), 1.35 + 0.42 * k, 0.12), (0.3 * s, 0.2, 1), 0.2, 0.05, gold, 12, 5))
        p.append(tooth((s * 0.36, -0.42, 1.98), (s * 0.35, -0.78, 2.04), 0.09, WHITE))
        # painted eye lines sweeping back, Egyptian style
        p.append(sweep(through([(s * 0.86, 0.36, 1.33), (s * 1.12, 0.2, 0.95), (s * 1.22, 0.28, 0.45)], 5), [0.03, 0.06, 0.055, 0.045, 0.03, 0.008], gold, 5))
    c, ax = Vector((0, -1.15, -1.55)), Vector((0, -0.75, -0.9))
    p.append(lathe(tuple(c), tuple(ax), [(-0.28, 1.28), (-0.24, 1.42), (0.24, 1.5), (0.28, 1.36)], "c_6b2f8f", 26, cap=False))
    for e, r in ((-0.27, 1.38), (0.27, 1.48)):
        p.append(ring(tuple(c + ax.normalized() * e), tuple(ax), r, 0.07, gold, 26, 6))
    up = Vector((0, 0.9, -0.75)).normalized()
    for i in range(few(12, 7)):
        a = 2 * math.pi * i / few(12, 7)
        o = Vector((math.cos(a), 0, 0)) + up * math.sin(a)
        p.append(egg(tuple(c + o * 1.46), (0.26, 0.26, 0.26), ["g_38e08c", gold][i % 2], seg=8, rings=6))
    p.append(lathe((0, -2.25, -0.35), (0, -1, 0.15), [(-0.1, 0.05), (0, 0.18), (0.25, 0.32), (0.5, 0.36), (0.55, 0.3), (0.5, 0)], gold, 14))
    piece("CatHead", p, 50)
    tail("CatTail", [(0, 0, 0.3), (0, 0.6, -1.8), (0, 3.6, -3.1), (0, 6.6, -1.9), (0, 7.4, 0.2), (0, 6.3, 0.9), (0, 5.8, 0.2)], [0.55, 0.5, 0.44, 0.42, 0.42, 0.4, 0.18], fur, lambda q: 1 if q.z > -0.4 and q.y > 5 else -1, "c_8c5ab8", 26)


@nation((0.65, 0.45, 0.12), (0.12, 0.1, 0.08), (0.95, 0.8, 0.45))
def Leopard():
    """A snarling leopard; rosettes scattered over its head, the hull and a long ringed tail."""
    fur, pale = "c_e0a030", "c_f7e7c0"
    head, p = big_cat(fur, pale, "g_ffcf2a", BLACK)
    face = scatter(head, 0.4 if not LOW else 0.6, lambda q: q.z > -0.2 and q.y > 0.5 and (q.z < 1.0 or abs(q.x) < 0.28), 3)
    if face:
        paint(head, dots(face, 0.11), BLACK, 0.2)
    body = scatter(head, 0.75, lambda q: q.z < -0.35 and q.y > -3.0, 5)
    paint(head, dots(body, 0.09 if not LOW else 0.16, 0.22 if not LOW else 0), BLACK, 0.19)
    p.append(head)
    whiskers(p, WHITE, 1.9)
    piece("LeopardHead", p, 50)

    # rosettes, flat against the hull (x out): broken rings round a tawny middle
    p = []
    for i, (y, z, r) in enumerate(((0.62, 0.15, 0.4), (-0.6, 1.0, 0.36), (-0.62, -0.75, 0.4), (0.62, -1.65, 0.36))):
        p.append(egg((0.0, y, z), (0.1, r * 1.35, r * 1.5), "c_a8641a", seg=12, rings=6))
        for k in range(4 if not LOW else 3):
            a0 = 2 * math.pi * k / (4 if not LOW else 3) + i
            pts = [(0.05, y + r * math.sin(a), z + r * 1.15 * math.cos(a)) for a in (a0 + 1.05 * j / 4 for j in range(5))]
            p.append(sweep(pts, [0.03, 0.12, 0.15, 0.12, 0.03], BLACK, 6))
    piece("Rosettes", p, 50)
    n = 24
    path = through([(0, 0, 0.3), (0, -1.2, -2.4), (0, -0.9, -5.6), (0, 1.7, -8.0), (0, 3.9, -8.4), (0, 4.9, -7.4)], n)
    p = []
    for i in range(0, n, 2):
        a = [tuple(Vector(path[i]).lerp(Vector(path[max(0, i - 1)]), 0.12))] + path[i + 1:i + 3]
        dark = i >= 6 and i % 4 == 2 or i >= n - 2
        p.append(sweep(a, [0.5 - 0.006 * (i + j) + (0.05 if dark else 0) for j in range(len(a))], BLACK if dark else fur, 10))
    p.append(egg(path[-1], (0.86, 0.86, 0.86), BLACK, seg=10, rings=7))
    piece("LeopardTail", p, 50)


@nation((0.3, 0.2, 0.12), (0.9, 0.85, 0.72), (0.55, 0.48, 0.38))
def Sabertooth():
    """A sabre-toothed cat wearing a skull crest, its sabres longer than its head; rib bones and stripes for the hull."""
    fur, pale, stripe = "c_b07a3e", "c_ecd9b0", "c_3b2413"
    head, p = big_cat(fur, pale, "g_ff8a1a", "c_4a2018", heavy=1.35)
    bands = [through([(s * 0.35, 1.32, 0.9 - 0.62 * k), (s * 1.15, 0.75, 0.55 - 0.66 * k), (s * 1.35, -0.25, 0.25 - 0.75 * k)], 5) for s in (-1, 1) for k in range(4)]

    def near(q):
        best = 9
        for b in bands:
            for i, (u, v) in enumerate(zip(b, b[1:])):
                u, v = Vector(u), Vector(v)
                d = v - u
                t = max(0, min(1, (q - u).dot(d) / d.length_squared))
                best = min(best, (q - u - d * t).length + 0.022 * (i + t) ** 1.6)
        return (0.17 if not LOW else 0.22) - best
    paint(head, near, stripe, 0.16)
    p.append(head)
    whiskers(p, BONE, 1.4)
    for s in (-1, 1):
        t = through([(s * 0.5, -0.15, 1.95), (s * 0.62, -1.5, 2.5), (s * 0.6, -3.0, 2.35), (s * 0.5, -4.5, 1.55)], 14)
        p.append(sweep(t, [0.36 * (1 - (i / 14) ** 1.6) + 0.015 for i in range(15)], WHITE, 11))
        p.append(ring(t[1], tuple(Vector(t[2]) - Vector(t[0])), 0.37, 0.1, "c_c9504c", 14, 6))
        d = Vector(t[5]) - Vector(t[4])
        p.append(lathe(t[4], tuple(d), [(-0.13, 0.33), (-0.1, 0.4), (0.1, 0.39), (0.13, 0.31)], "c_e0aa32", 12, cap=False))
    p += mane((0, -0.3, -0.35), [(15, 1.25, 0.8, 0.0, 1.0, 0.4, 0.5), (17, 1.4, 1.1, -0.8, 1.7, 0.5, 0.7)], [stripe, "c_7a4c24", "c_5c3819"])
    for k in range(3):   # throat beard
        x = (k - 1) * 0.35
        p.append(lock((x, -1.5, 1.0), (x * 1.2, -2.0, 1.2), (x, -2.6, 0.8), 0.24, pale, 0.6, face=(0, 0, 1)))
    # Bone crest: a small beast's skull bound to the brow with horns swept back.
    p.append(egg((0, 1.62, 0.35), (1.1, 0.75, 1.5), BONE, (8, 0, 0), 2.4, 0.7))
    p.append(egg((0, 1.5, 1.05), (0.55, 0.4, 0.8), BONE, (12, 0, 0), 2.4, 0.8))
    for s in (-1, 1):
        p.append(egg((s * 0.3, 1.68, 0.82), (0.32, 0.34, 0.3), BLACK, seg=8, rings=6))
        p.append(horn([(s * 0.42, 1.85, 0.1), (s * 1.05, 2.7, -0.4), (s * 1.15, 3.2, -1.5), (s * 0.8, 3.2, -2.4)], 0.27, BONE, 5, 9, 14))
    piece("SaberHead", p, 50)

    # a rib: hooked over the rail (origin) down the side, x out. C# places one per frame.
    b = through([(-0.35, 0.75, 0), (0.35, 0.85, 0.05), (1.0, -0.4, 0.05), (0.85, -2.0, 0), (0.35, -3.3, -0.1)], 14)
    p = [sweep(b, [(0.34 - 0.012 * i) * (1.0 + (0.3 if i in (0, 14) else 0)) for i in range(15)], BONE, 9), egg(b[0], (0.75, 0.6, 0.7), BONE)]
    p.append(ring((0.5, 0.72, 0.05), (0.8, -0.6, 0), 0.33, 0.08, "rope", 12, 5))
    piece("SaberRib", p, 50)
    # stripe, flat against the hull
    piece("SaberStripe", [sweep(through([(0, 1.35, 0.25), (0.02, 0.35, -0.1), (0.02, -0.6, 0.1), (0, -1.5, -0.35)], 8), [0.02, 0.16, 0.25, 0.28, 0.26, 0.22, 0.17, 0.1, 0.01], stripe, 6)], 50)
    tail("SaberTail", [(0, 0, 0.3), (0, 0.2, -1.2), (0, 1.0, -2.2), (0, 2.0, -2.3)], [0.55, 0.5, 0.42, 0.2], fur, None, None, 10)


def bird(name, neck, r0, r1, body, face, beak, L, iris, dagger, collar=None, dark=None):
    """A long-necked bird's head and neck in one piece, foot at the origin."""
    n = 20
    path = through(neck, n)
    h = Vector(path[-1])
    parts = [sweep(path, [r0 + (r1 - r0) * i / n for i in range(n + 1)], body, 16), egg(tuple(h + Vector((0, 0.1, 0.25))), (1.15, 1.1, 1.75), power=2.2, tx=0.72, ty=0.8),
             *both(lambda s: egg(tuple(h + Vector((s * 0.3, 0.36, 0.5))), (0.42, 0.24, 0.75), rot=(8, 0, s * 18)))]
    o = clay(parts, body, 0.06, 5, 2600)
    for s in (-1, 1):
        press(o, [tuple(h + Vector((s * 0.45, 0.16, 0.55)))], 0.2, 0.08)
    fire(o)
    if dark:
        paint(o, dark, face)
    p = [o]
    if dagger:
        for y, y1, r in ((0.02, -0.28, 0.27), (-0.12, -0.46, 0.2)):
            p.append(sweep(through([tuple(h + Vector((0, y, 0.85))), tuple(h + Vector((0, y - 0.06, 0.85 + L * 0.5))), tuple(h + Vector((0, y1, 0.85 + L)))], 8), [r * (1 - (i / 8) ** 1.4) + 0.015 for i in range(9)], beak, 9))
    else:
        p.append(sweep(through([tuple(h + Vector((0, 0.05, 0.85))), tuple(h + Vector((0, 0.02, 0.85 + L * 0.6))), tuple(h + Vector((0, -0.32, 0.85 + L)))], 8), [0.28 * (1 - (i / 8) ** 1.8) + 0.015 for i in range(9)], beak, 9))
        p.append(sweep(through([tuple(h + Vector((0, -0.14, 0.8))), tuple(h + Vector((0, -0.2, 0.8 + L * 0.45))), tuple(h + Vector((0, -0.24, 0.8 + L * 0.75)))], 6), [0.19 * (1 - (i / 6) ** 1.5) + 0.015 for i in range(7)], beak, 8))
    for s in (-1, 1):
        p += eye(tuple(h + Vector((s * 0.43, 0.16, 0.56))), 0.15, (s, 0, 0.4), iris, slit=False)
        p.append(egg(tuple(h + Vector((s * 0.12, 0.1, 1.15))), (0.1, 0.07, 0.24), BLACK, seg=6, rings=4))
    return p, path


def bird_ruff(p, path, i0, r, mats, rib, n=12, L=1.3, w=0.62):
    """Feathers lying down the neck from path[i0]."""
    for row in range(3):
        i = i0 - row * 2
        c, d = Vector(path[i]), (Vector(path[i]) - Vector(path[min(len(path) - 1, i + 1)])).normalized()
        up = Vector((0, -d.z, d.y))
        for k in range(few(n, 7)):
            a = 2 * math.pi * (k + 0.5 * (row % 2)) / few(n, 7)
            o = Vector((math.cos(a), 0, 0)) + up * math.sin(a)
            q = c + o * r
            p += feather(q, q + d * L + o * 0.3, o, w, mats[(k + row) % len(mats)], rib, 0.07, 0.05)


@nation((0.85, 0.85, 0.82), (0.75, 0.12, 0.1), (0.97, 0.97, 0.95))
def Crane():
    """A red-crowned crane: an S-curved neck, black throat and dagger bill, and folded wings along the sides."""
    p, path = bird("CraneNeck", [(0, -0.7, -0.6), (0, 1.5, 1.9), (0, 3.4, 2.2), (0, 5.2, 0.9), (0, 7.0, 0.35), (0, 8.1, 1.4)], 1.05, 0.44, WHITE, "c_1c1c22", "c_8a8468", 3.4, "g_ffb81c", True,
                   dark=lambda q: (0.55 * math.sin(max(0, min(1, (q.y - 3.2) / 4.6)) * math.pi)) - abs(q.x) * 0.45 - 0.05 + 0.25 * (q.z - 1.0) * (1 if q.y > 6.5 else 0.2) if 3.2 < q.y < 7.9 else -1)
    h = Vector(path[-1])
    p.append(egg(tuple(h + Vector((0, 0.56, 0.12))), (0.78, 0.42, 1.0), "c_d42a20", (-12, 0, 0), 2.3))
    for k in range(3):
        p.append(lock(tuple(h + Vector(((k - 1) * 0.16, 0.5, -0.3))), tuple(h + Vector(((k - 1) * 0.26, 0.62, -0.95))), tuple(h + Vector(((k - 1) * 0.4, 0.3, -1.7))), 0.13, "c_1c1c22", 0.5, face=(0, 1, 0)))
    bird_ruff(p, path, 7, 0.92, [WHITE, WHITE, "c_d5d9df"], "c_aeb3bd", 13, 1.6, 0.8)
    for t, w in ((9, 0.86),):   # a red silk ribbon with gold bells
        d = Vector(path[t + 1]) - Vector(path[t - 1])
        p.append(lathe(path[t], tuple(d), [(-0.2, w - 0.05), (-0.15, w + 0.05), (0.15, w + 0.04), (0.2, w - 0.06)], "c_c41f1c", 18, cap=False))
        for s in (-1, 1):
            a = Vector(path[t]) + Vector((s * 0.35, -0.2, w + 0.05))
            p.append(sweep(through([tuple(a), tuple(a + Vector((s * 0.35, -0.8, 0.35))), tuple(a + Vector((s * 0.25, -1.7, 0.2)))], 6), [0.09, 0.14, 0.15, 0.14, 0.12, 0.1, 0.04], "c_c41f1c", 5))
            p.append(egg(tuple(a + Vector((-s * 0.1, -0.12, 0.1))), (0.3, 0.3, 0.3), "c_e0aa32", seg=9, rings=6))
    piece("CraneNeck", p, 50)
    wing("CraneWing", ("c_22242c", "c_d5d9df", "c_e9ebee", WHITE), "c_7b808c", WHITE, "c_c41f1c")
    p = []
    n = few(7, 5)
    for i in range(n):
        f = i / (n - 1) * 2 - 1
        a = math.radians(f * 42)
        p += feather((f * 0.35, 0.05 * (i % 2), 0), (math.sin(a) * 4.0, -1.4 + 0.5 * abs(f), -math.cos(a) * 4.0), (0, 1, -0.2), 1.1, "c_22242c", "c_5a5e6a", 0.1, 0.12)
        p += feather((f * 0.3, 0.2, 0.1), (math.sin(a) * 2.0, -0.05, -math.cos(a) * 2.0), (0, 1, -0.1), 0.95, WHITE, "c_aeb3bd", 0.1, 0.1)
    piece("CraneTail", p, 40)


@nation((0.06, 0.2, 0.45), (0.9, 0.72, 0.25), (0.88, 0.96, 0.93))
def Peacock():
    """A sapphire neck with a jewelled crest, teal wings, and one tall fan feather that C# fans out by the dozen."""
    blue, teal, gold = "c_1746b0", "c_128f86", "c_e8b832"
    p, path = bird("PeacockNeck", [(0, -0.7, -0.6), (0, 1.2, 1.5), (0, 3.0, 1.7), (0, 4.7, 0.9), (0, 6.0, 1.5)], 1.05, 0.46, blue, WHITE, "c_d8d2c0", 1.15, "g_fff2c0", False,
                   dark=lambda q: 0.2 - abs(q.y - 6.12 + 0.3 * (q.z - 2.0)) if q.z > 1.55 and abs(q.x) > 0.24 else -1)
    h = Vector(path[-1])
    bird_ruff(p, path, 9, 0.84, [teal, "c_1f6fd0", "c_2aa36a"], gold, 12, 1.2, 0.68)
    bird_ruff(p, path, 5, 1.0, ["c_1f6fd0", teal, blue], gold, 13, 1.4, 0.78)
    for i in range(5):
        a = (i - 2) * 0.27
        b = h + Vector((a * 0.35, 0.55, -0.05))
        t = b + Vector((math.sin(a) * 1.9, math.cos(a) * 1.9, -0.45 - abs(a) * 0.4))
        p.append(sweep(through([tuple(b), tuple(b.lerp(t, 0.5) + Vector((0, 0.05, -0.1))), tuple(t)], 5), [0.05] * 6, gold, 5))
        p.append(egg(tuple(t), (0.42, 0.56, 0.2), teal, (0, 0, -math.degrees(a)), seg=10, rings=7))
        p.append(egg(tuple(t + Vector((0, 0.02, 0.07))), (0.22, 0.3, 0.16), "g_4fd8ff", (0, 0, -math.degrees(a)), seg=8, rings=6))
    d = Vector(path[12]) - Vector(path[10])
    p.append(lathe(path[11], tuple(d), [(-0.17, 0.72), (-0.14, 0.84), (0.14, 0.82), (0.17, 0.7)], gold, 18, cap=False))
    p.append(egg(tuple(Vector(path[11]) + Vector((0, 0.05, 0.83))), (0.42, 0.42, 0.25), "g_ff4a6a", seg=10, rings=7))
    piece("PeacockNeck", p, 50)
    wing("PeacockWing", (blue, teal, "c_2aa36a", "c_1f6fd0"), "c_e8b832", blue, gold)

    # one fan feather, 10 tall from the origin, showing its eye to both -z (astern) and +z
    p = [sweep([(0, 0, 0), (0, 5, 0), (0, 9.4, 0)], [0.13, 0.1, 0.05], gold, 6)]
    n = few(9, 5)
    for i in range(n):   # loose barbs up the quill
        y = 2.4 + 5.6 * i / (n - 1)
        for s in (-1, 1):
            p += feather((0, y - 0.6, 0.02 * s), (s * (0.8 + 0.5 * i / n), y + 0.8, 0), (0, 0, 1), 0.66 if not LOW else 1.0, ["c_1c8a5c", teal, "c_2aa36a"][i % 3], None, 0.06, 0, notch=False)
    for w, h, m, t, y in ((2.9, 2.9, "c_1c8a5c", 0.16, 8.6), (2.25, 2.2, gold, 0.24, 8.65), (1.7, 1.6, "c_22b8c9", 0.32, 8.65), (1.05, 1.0, "c_14267a", 0.4, 8.6)):
        p.append(egg((0, y, 0), (w, h, t), m, seg=16, rings=7))
    piece("PeacockFeather", p, 40)
    p = []
    for i in range(few(9, 6)):   # short stiff fan behind the big one, hiding the quills' feet
        f = i / (few(9, 6) - 1) * 2 - 1
        a = f * 1.35
        p += feather((0, 0, 0), (math.sin(a) * 3.1, math.cos(a) * 3.1, -0.25), (0, 0, -1), 1.15, ["c_8a5a2a", "c_b57f3e"][i % 2], "c_5a3818", 0.1, 0.03)
    p.append(egg((0, 0.2, 0), (1.5, 1.3, 1.1), blue))
    piece("PeacockFanFoot", p, 40)


@nation((0.1, 0.06, 0.12), (0.7, 0.1, 0.15), (0.25, 0.2, 0.28))
def Spider():
    """A widow: a furred face with eight eyes and dripping fangs, plated legs and a great marked abdomen."""
    body, hair, red = "c_2b2033", "c_4a3a57", "c_d01f2c"
    face = clay([egg((0, 0.2, -0.4), (3.6, 2.7, 3.2), power=2.4, tx=0.85), egg((0, 0.1, 0.9), (2.5, 1.9, 1.6), power=2.3), *both(lambda s: egg((s * 0.62, -0.95, 1.15), (1.05, 1.7, 1.2), rot=(-14, 0, 0), power=2.3)),
                 *both(lambda s: egg((s * 0.95, 0.95, 0.85), (1.0, 0.45, 1.0), rot=(18, 0, s * 14)))], body, 0.085, 5, 3000)
    press(face, [(0, -0.4, 1.9), (0, -1.6, 1.7)], 0.16, 0.18)
    fire(face)
    paint(face, lambda q: 0.13 - abs(abs(q.x) - 0.42 - 0.2 * (q.z + 1)) if q.y > 0.9 and q.z < 0.5 else -1, red)
    p = [face]
    for s in (-1, 1):
        for x, y, z, r in ((0.36, 0.55, 1.62, 0.36), (0.98, 0.62, 1.3, 0.25), (0.42, 1.12, 1.3, 0.2), (1.35, 0.98, 0.72, 0.17)):
            c = Vector((s * x, y, z))
            p.append(egg(tuple(c - Vector((0, 0, r * 0.25))), (r * 2.35, r * 2.2, r * 1.8), BLACK, seg=12, rings=8))
            p.append(egg(tuple(c), (r * 1.9, r * 1.8, r * 1.9), "g_ff2a1e", seg=12, rings=8))
            if not LOW:
                p.append(egg(tuple(c + Vector((s * r * 0.3, r * 0.4, r * 0.72))), (r * 0.4,) * 3, "c_ffffff", seg=7, rings=5))
        p.append(horn([(s * 0.62, -1.65, 1.45), (s * 0.85, -2.5, 2.05), (s * 0.55, -3.4, 1.95), (s * 0.2, -4.0, 1.5)], 0.42, "c_120d16", 0, 10, 12))
        p.append(egg((s * 0.17, -4.12, 1.46), (0.22, 0.36, 0.22), "g_7dff3a", seg=8, rings=6))
        # palps
        p.append(limb([(s * 1.25, -0.5, 1.0), (s * 2.0, 0.2, 2.1), (s * 2.0, -0.7, 3.2), (s * 1.6, -1.6, 3.5)], [0.32, 0.27, 0.27, 0.14], body, 9, 12))
        p.append(limb([(s * 2.02, -0.25, 2.75), (s * 1.98, -0.75, 3.2)], [0.31, 0.3], red, 9, 3))
    for i in range(few(26, 12)):   # bristles
        a = i * 2.4
        r = math.sqrt((i + 0.5) / 26)
        o = Vector((math.cos(a) * r * 1.55, 1.25 - r * r * 0.7, -0.55 + math.sin(a) * r * 1.2))
        p.append(lock(tuple(o), tuple(o * 1.12 + Vector((0, 0.3, -0.12))), tuple(o * 1.2 + Vector((0, 0.72, -0.42))), 0.1, hair, 0.7, verts=5, n=4))
    piece("SpiderFace", p, 50)

    ab = clay([egg((0, 0, 0), (6.8, 5.8, 7.8), power=2.15), egg((0, -0.6, 3.9), (1.9, 1.7, 2.2)), egg((0, -1.9, -3.4), (1.6, 1.4, 1.4))], body, 0.16, 5, 3000)
    for k in range(4):
        z = 1.9 - 1.25 * k
        press(ab, [tuple(Vector((math.cos(a) * 3.35, math.sin(a) * 2.85, z)) * 1.0) for a in (math.pi * j / 12 for j in range(13))], 0.5, 0.16)
    fire(ab)
    # the hourglass on the stern, a chain of red marks along the back
    paint(ab, lambda q: 0.24 + 0.62 * abs(q.y + 0.1) - abs(q.x) - (0 if abs(q.y + 0.1) < 1.55 else 9) if q.z < -2.2 else -1, "g_ff2a1e")
    paint(ab, lambda q: max(0.75 - 0.13 * k - abs(q.x) * (1 + 0.5 * abs(q.z - 1.3 + 1.3 * k)) - 1.5 * abs(q.z - 1.3 + 1.3 * k) for k in range(3)) if q.y > 1.0 else -1, red)
    p = [ab]
    for i in range(few(60, 22)):
        a = i * 2.399
        y = 1 - 1.5 * (i + 0.5) / 60
        r = math.sqrt(max(0, 1 - y * y))
        o = Vector((math.cos(a) * r * 3.35, y * 2.85, math.sin(a) * r * 3.8))
        if o.z < -2.3:
            continue
        p.append(lock(tuple(o), tuple(o * 1.09), tuple(o * 1.14 + Vector((0, 0.1, -0.75))), 0.12, hair, 0.7, verts=5, n=4))
    for s in (-1, 1):
        p.append(tooth((s * 0.35, -2.1, -3.9), (s * 0.5, -2.35, -4.8), 0.22, "c_120d16"))
    p.append(sweep(through([(0, -2.2, -4.6), (0.1, -3.6, -4.9), (0, -5.4, -4.8)], 6), [0.05] * 7, "c_e8e8f0", 4))
    piece("SpiderAbdomen", p, 50)
    # a leg from the rail over the water: C# turns it and stretches it down to the waves (5.5 below its root)
    jointed("SpiderLeg", [(0, 0, 0), (3.4, 4.6, 0), (7.4, 2.2, 0), (9.5, -5.5, 0)], 0.52, body, hair, "c_120d16", 4, red)


def jointed(name, pts, r, material, joint, claw, spines=0, bands=None):
    """One leg from the origin through its joints (Unity metres), thicker mid-segment, spiked at the joints."""
    p = []
    k = len(pts) - 1
    for i in range(k):
        a, b = Vector(pts[i]), Vector(pts[i + 1])
        r0, r1 = r * (1 - i / (k + 0.6)), r * (1 - (i + 1) / (k + 0.6))
        n = 6
        mid = [r0 * 0.8, r0 * 1.12, r0 * 1.1, r0, (r0 + r1) / 2, r1 * 0.95, r1 * 0.75]
        last = i == k - 1
        if last:
            mid = [r0 * 0.8, r0, r0 * 0.9, r0 * 0.72, r0 * 0.5, r0 * 0.28, 0.02]
        sag = Vector((0, 0.05 * (b - a).length, 0))
        path = [tuple(a.lerp(b, t / n) + sag * math.sin(math.pi * t / n)) for t in range(n + 1)]
        p.append(sweep(path, mid, claw if last and claw else material, 9))
        if bands and not last:
            q = a.lerp(b, 0.72) + sag * math.sin(math.pi * 0.72)
            p.append(sweep([tuple(q - (b - a) * 0.045), tuple(q + (b - a) * 0.045)], [r0 * 0.98, r0 * 0.94], bands, 9))
        if i:
            p.append(egg(tuple(a), (r0 * 2.35, r0 * 2.35, r0 * 2.35), joint, seg=10, rings=7))
            p.append(tooth(tuple(a), tuple(a + Vector((0, r0 * 2.6, 0)) + (a - Vector(pts[i - 1])).normalized() * r0 * 1.3), r0 * 0.6, joint))
        for s in range(0 if LOW else spines):
            t = (s + 1) / (spines + 1)
            q = a.lerp(b, t) + sag * math.sin(math.pi * t)
            p.append(tooth(tuple(q), tuple(q + Vector((0, r0 * 2.0, (-1) ** s * r0 * 0.9))), r0 * 0.24, joint, verts=4))
    piece(name, p, 50)


@nation((0.2, 0.13, 0.08), (0.85, 0.55, 0.15), (0.86, 0.74, 0.52))
def Scorpion():
    """An armoured scorpion: plated pincers, back plates for the hull, legs, tail segments and a venom-green sting."""
    plate, gold, dk = "c_5a3216", "c_d98a22", "c_2c180c"

    def seg(c, r, h, m, z0, z1):
        """A flaring armour ring along z."""
        return lathe(c, (0, 0, 1), [(z0, r * 0.7), (z0 + 0.12 * (z1 - z0), r * 0.98), (z0 + 0.75 * (z1 - z0), r * 1.08), (z1, r * 0.96), (z1 - 0.06, r * 0.6)], m, 14)
    # arm parts run along +z, 1 unit = 1 m; C# stretches them between shoulder, elbow and wrist
    p = [sweep([(0, 0, 0), (0, 0, 0.5), (0, 0, 1)], [0.6, 0.66, 0.6], dk, 10)]
    for i in range(3):
        p.append(seg((0, 0, 0), 0.82 - 0.03 * i, 1, plate if i % 2 == 0 else gold, 0.04 + 0.31 * i, 0.34 + 0.31 * i))
    piece("ScorpionArm", p, 45)
    p = [egg((0, 0, 0), (1.7, 1.6, 1.7), gold, power=2.5)]
    for k in range(3):
        a = (k - 1) * 0.8
        p.append(tooth((0.5, 0.55, a * 0.5), (0.95, 1.35, a), 0.26, dk))
    piece("ScorpionJoint", p, 45)
    # hand: palm forward (+z), fixed finger on the outside (+x)
    h = clay([egg((0, 0, 1.15), (2.0, 1.65, 3.2), power=2.5, tx=1.0), egg((0.35, 0, 2.3), (1.3, 1.25, 1.4)), limb([(0.4, 0, 2.3), (0.95, 0.02, 3.7), (0.55, 0, 4.9), (0.05, 0, 5.3)], [0.55, 0.46, 0.25, 0.04], verts=12)], plate, 0.075, 4, 1900)
    furrows(h, [[(0.45, 0.8, 0.0), (0.55, 0.85, 1.2), (0.45, 0.7, 2.3)]], 0.17, 0.1)
    fire(h)
    paint(h, lambda q: q.z - 3.0 - 0.2 * q.y, gold)
    p = [h]
    for k in range(6):
        t = k / 5
        p.append(tooth((0.52 + 0.25 * math.sin(t * 3), 0, 3.0 + 1.7 * t), (0.22 + 0.25 * math.sin(t * 3), 0, 3.1 + 1.7 * t), 0.13, BONE, verts=5))
    for k in range(3):
        p.append(tooth((0.2 - 0.2 * k, 0.75, 0.5 + 0.6 * k), (0.3 - 0.2 * k, 1.35, 0.45 + 0.6 * k), 0.2, gold))
    piece("ScorpionHand", p, 50)
    f = clay([limb([(0, 0, -0.35), (-0.55, 0, 0.9), (-0.45, 0, 2.0), (0.25, 0, 2.95)], [0.5, 0.45, 0.27, 0.04], verts=12)], plate, 0.06, 2, 600)
    fire(f)
    paint(f, lambda q: q.z - 0.8, gold)
    p = [f] + [tooth((-0.28 + 0.12 * k * k * 0.3, 0, 0.6 + 0.45 * k), (0.05 + 0.12 * k * k * 0.3, 0, 0.65 + 0.45 * k), 0.12, BONE, verts=5) for k in range(4)]
    piece("ScorpionFinger", p, 50)
    jointed("ScorpionLeg", [(0, 0, 0), (2.3, 1.5, 0.1), (4.3, 0.2, 0.3), (5.6, -2.6, 0.5)], 0.42, plate, gold, dk, 2)
    # a plate for the hull side (x out): overlapping lames
    p = []
    for k in range(3):
        y = 0.75 - 0.72 * k
        p.append(egg((0.05, y, 0), (0.42 - 0.06 * k, 0.95, 2.3 - 0.35 * k), gold if k == 1 else plate, (0, 0, 14), 3.0, seg=16, rings=9))
    for z in (-0.85, 0.85):
        p.append(stud((0.3, 0.8, z), (1, 0.2, 0), 0.13, "iron", 7))
    piece("ScorpionPlate", p, 45)
    # tail: one segment about 2 across, along +z, ridged and spiked on its outer side (+y)
    s = clay([egg((0, 0, 0), (2.05, 1.85, 2.3), power=2.6), *both(lambda q: egg((q * 0.6, 0.72, -0.1), (0.5, 0.5, 2.1), power=2.4))], plate, 0.09, 4, 900)
    furrows(s, [[(0.95, 0.1, -0.9), (1.05, 0.1, 0.0), (0.95, 0.1, 0.9)], [(0, 0.95, -0.9), (0.05, 1.0, 0.9)]], 0.2, 0.12)
    fire(s)
    paint(s, lambda q: q.y - 0.62, gold)
    p = [s] + [tooth((q * 0.62, 0.8, -0.6), (q * 0.78, 1.45, -1.05), 0.2, dk) for q in (-1, 1)]
    piece("ScorpionSegment", p, 50)
    # the sting: bulb at the origin, tip at (0, -2.8, 2.4)
    b = clay([egg((0, 0, 0), (2.1, 2.05, 2.7), power=2.2), egg((0, -0.2, 1.1), (1.2, 1.2, 1.4))], gold, 0.09, 4, 1000)
    furrows(b, [[(0.55, 0.85, -1.0), (0.65, 0.95, 0.0), (0.45, 0.7, 1.1)]], 0.18, 0.12)
    fire(b)
    p = [b, horn([(0, -0.25, 1.0), (0, 0.05, 2.35), (0, -1.1, 3.05), (0, -2.8, 2.4)], 0.6, dk, 0, 12, 14)]
    p.append(egg((0, -2.72, 2.43), (0.36, 0.55, 0.36), "g_9dff2a", seg=9, rings=7))
    for q in (-1, 1):
        p.append(egg((q * 0.82, 0.25, 0.2), (0.65, 0.8, 1.2), "g_9dff2a", seg=12, rings=8))
        p.append(ring((q * 0.95, 0.25, 0.2), (1, 0.15, 0), 0.5, 0.1, dk, 14, 6))
    piece("ScorpionSting", p, 50)
    # face at the bow
    f = clay([egg((0, 0, 0), (3.6, 1.7, 3.6), power=2.6, tx=0.75), *both(lambda q: egg((q * 0.55, -0.45, 1.75), (0.85, 0.9, 1.2)))], plate, 0.09, 4, 1300)
    furrows(f, [[(0.25, 0.85, 1.5), (0.35, 0.9, 0), (0.3, 0.8, -1.4)], [(1.0, 0.7, 1.2), (1.25, 0.7, 0), (1.2, 0.6, -1.2)]], 0.17, 0.1)
    fire(f)
    paint(f, lambda q: q.z - 1.35 + 0.3 * abs(q.x), gold)
    p = [f]
    for q in (-1, 1):
        p.append(egg((q * 0.32, 0.86, 0.55), (0.42, 0.36, 0.42), "g_ff4a1e", seg=10, rings=7))
        for k in range(3):
            p.append(egg((q * (1.05 + 0.1 * k), 0.55, 1.05 - 0.3 * k), (0.24, 0.24, 0.24), "g_ff4a1e", seg=8, rings=5))
        p.append(tooth((q * 0.5, -0.5, 2.2), (q * 0.2, -0.95, 3.1), 0.32, dk, (q * 0.2, 0, 0)))
    piece("ScorpionFace", p, 50)


@nation((0.22, 0.05, 0.05), (0.85, 0.6, 0.15), (0.55, 0.1, 0.08))
def Dragon():
    """A horned, bearded dragon on a rearing neck, jaws open and glowing; folded wings, spines and a spade tail."""
    red, belly, dk, gold = "c_9c2018", "c_e8b45a", "c_4f0d0d", "c_e0a02a"
    n = 26
    path = through([(0, -1.0, -1.2), (0, 0.9, 1.4), (0, 3.6, 2.5), (0, 5.8, 1.9), (0, 7.0, 3.6)], n)
    rad = [1.55 - 0.029 * i for i in range(n + 1)]
    H = Vector((0, 7.0, 4.0))

    def q_(x, y, z):
        return tuple(H + Vector((x, y, z)))
    head = clay([sweep(path, rad, red, 18), egg(q_(0, 0.35, 0.9), (2.5, 2.0, 2.8), power=2.4, tx=0.85), limb([q_(0, 0.5, 1.4), q_(0, 0.28, 2.6), q_(0, 0.2, 3.7)], [0.95, 0.74, 0.62], verts=14),
                 egg(q_(0, 0.12, 3.75), (1.45, 0.95, 1.1), power=2.5), *both(lambda s: egg(q_(s * 0.42, 0.55, 3.8), (0.62, 0.5, 0.8))), *both(lambda s: egg(q_(s * 0.8, 0.98, 1.45), (0.95, 0.46, 1.6), rot=(14, -s * 10, s * 24), power=2.5)),
                 *both(lambda s: egg(q_(s * 1.0, -0.15, 0.6), (0.95, 1.3, 1.7)))], red, 0.1, 5, 6200)
    for s in (-1, 1):
        press(head, [q_(s * 1.02, 0.62, 1.7)], 0.36, 0.2)
        press(head, through([q_(s * 0.35, 0.7, 3.3), q_(s * 0.6, 0.5, 2.6), q_(s * 0.9, 0.2, 2.1)], 6), 0.14, 0.1)
        for k in range(3):
            press(head, through([q_(s * 0.2, 0.95 - 0.12 * k, 2.3 + 0.42 * k), q_(s * 0.68, 0.55 - 0.1 * k, 2.35 + 0.42 * k)], 4), 0.12, 0.08)
    # belly plates and scales pressed into the clay
    frames = []
    for i in range(1, n):
        c, d = Vector(path[i]), (Vector(path[i + 1]) - Vector(path[i - 1])).normalized()
        frames.append((c, d, Vector((0, d.z, -d.y)), rad[i]))
    for c, d, b, r in frames[:-3]:
        press(head, [tuple(c - b * r * 0.92 + Vector((x, 0.12 * abs(x), 0))) for x in (-0.8, -0.4, 0, 0.4, 0.8)], 0.13, 0.11)
    if not LOW:
        for i, (c, d, b, r) in enumerate(frames[:-2]):
            for k in range(7):
                a = -0.35 + 1.9 * (k + 0.5 * (i % 2)) / 6
                for s in (-1, 1):
                    press(head, [tuple(c + (Vector((s * math.cos(a), 0, 0)) + b * math.sin(a)) * r)], 0.2, -0.085)
    fire(head)

    def under(q):
        c, d, b, r = min(frames, key=lambda f: (q - f[0]).length)
        return -(q - c).dot(b) - 0.42 * r if (q - H).z < 0.6 else -1
    paint(head, under, belly)
    p = [head]
    jaw = clay([egg(q_(0, -1.05, 2.3), (1.55, 0.62, 3.0), rot=(18, 0, 0), power=2.5, tx=0.72), egg(q_(0, -0.6, 0.7), (1.9, 1.2, 1.5))], red, 0.08, 4, 1100)
    fire(jaw)
    paint(jaw, lambda q: -0.95 - (q - H).y - 0.3 * ((q - H).z - 2.0), belly)
    p.append(jaw)
    p.append(egg(q_(0, -0.42, 1.5), (1.5, 1.2, 2.0), "g_ff7a18", (12, 0, 0), 2.4))
    p.append(limb([q_(0, -0.6, 1.2), q_(0, -0.68, 2.4), q_(0, -0.95, 3.4)], [0.4, 0.36, 0.2], "c_b3262c", 9, 6))
    for s in (-1, 1):
        for k in (-1, 1):
            p.append(sweep(through([q_(s * 0.06, -0.95, 3.35), q_(s * 0.12, -0.95, 3.9), q_(s * 0.3, -0.75, 4.35)], 5), [0.12, 0.1, 0.08, 0.06, 0.04, 0.008], "c_b3262c", 5)) if k == 1 else None
        p += eye(q_(s * 1.0, 0.62, 1.72), 0.27, (s * 0.8, 0, 0.6), "g_ffc21e")
        p.append(egg(q_(s * 0.95, 0.92, 1.72), (0.75, 0.3, 1.25), red, (16, -s * 12, s * 26), 2.6))
        p.append(egg(q_(s * 0.36, 0.72, 4.12), (0.26, 0.2, 0.3), "g_ff5a14", (20, s * 30, 0), seg=8, rings=6))
        p.append(tooth(q_(s * 0.5, -0.1, 3.95), q_(s * 0.46, -1.05, 4.05), 0.18, BONE, (0, 0, 0.12)))
        p.append(tooth(q_(s * 0.42, -1.4, 3.35), q_(s * 0.44, -0.62, 3.55), 0.15, BONE, (0, 0, 0.1)))
        for k in range(few(6, 4)):
            z = 3.45 - 0.38 * k
            p.append(tooth(q_(s * (0.55 + 0.04 * k), -0.12, z), q_(s * (0.58 + 0.04 * k), -0.52 - 0.12 * (k % 2), z), 0.12, BONE, verts=5))
            p.append(tooth(q_(s * (0.45 + 0.05 * k), -1.28 + 0.13 * k, z - 0.3), q_(s * (0.48 + 0.05 * k), -0.88 + 0.13 * k, z - 0.25), 0.1, BONE, verts=5))
        p.append(horn([q_(s * 0.65, 1.15, 0.5), q_(s * 1.35, 2.0, -0.7), q_(s * 1.75, 2.6, -2.2), q_(s * 1.3, 3.6, -3.4)], 0.44, BONE, 8, 11, 20))
        p.append(horn([q_(s * 1.0, 0.45, 0.2), q_(s * 1.75, 0.6, -0.7), q_(s * 2.1, 0.9, -1.7)], 0.28, BONE, 4, 9, 12))
        # frilled cheeks: spines with skin between
        for k in range(3):
            a = q_(s * 1.15, -0.1 - 0.42 * k, 0.45)
            p.append(horn([a, q_(s * (1.8 - 0.1 * k), -0.05 - 0.6 * k, -0.35), q_(s * (2.35 - 0.2 * k), 0.1 - 0.78 * k, -1.15)], 0.14, gold, 0, 6, 6))
        p += fin([(0, 0.25), (1.75, 0.55), (1.35, 0.0), (1.55, -0.62), (1.05, -0.75), (1.2, -1.35), (0, -0.95)], 0.12, "c_d9581e", (q_(s * 1.1, -0.1, 0.4), (s * 0.62, 0, -0.78), (0, 1, 0)))
        for k in range(2):   # whiskers
            p.append(sweep(through([q_(s * 0.62, 0.15 - 0.12 * k, 3.9), q_(s * 1.6, 0.3 - 0.5 * k, 3.6), q_(s * 2.2, -0.5 - 0.6 * k, 2.6), q_(s * 2.7, -0.1 - 0.7 * k, 1.8)], 10), [0.08 * (1 - i / 10) + 0.012 for i in range(11)], gold, 5))
    for k in range(3):   # chin beard
        p.append(lock(q_((k - 1) * 0.28, -1.55, 2.9), q_((k - 1) * 0.35, -2.1, 3.0), q_((k - 1) * 0.3, -2.7 + 0.25 * abs(k - 1), 2.5), 0.2, gold, 0.6, face=(0, 0, 1)))
    for i, (c, d, b, r) in enumerate(frames[1:-2]):   # dorsal crest
        if LOW and i % 2:
            continue
        h = 0.75 + 0.45 * math.sin(i / 22 * math.pi)
        p.append(lock(tuple(c + b * r * 0.75 + d * 0.2), tuple(c + b * (r + h * 0.7)), tuple(c + b * (r + h) - d * 0.65), 0.3, gold if i % 2 else dk, 0.4, face=(1, 0, 0), verts=6, n=5))
    piece("DragonNeck", p, 50)

    # folded wing along the hull (x out, shoulder at the origin, swept aft): finger bones with webbing between
    p = []
    sh, wr = Vector((0.4, 0, 0)), Vector((0.55, 1.7, -2.6))
    tips = [Vector((0.15, 1.5, -10.2)), Vector((0.15, 0.1, -9.6)), Vector((0.15, -1.2, -8.2)), Vector((0.15, -2.1, -6.2)), Vector((0.15, -2.3, -3.6))]
    p.append(limb([tuple(sh), tuple(sh.lerp(wr, 0.5) + Vector((0.12, 0.3, 0.25))), tuple(wr)], [0.5, 0.36, 0.34], red, 10, 8))
    p.append(egg(tuple(wr), (0.75, 0.8, 0.8), red))
    p.append(horn([tuple(wr + Vector((0.1, 0.2, 0.1))), tuple(wr + Vector((0.45, 0.9, 0.5))), tuple(wr + Vector((0.4, 1.2, 1.2)))], 0.24, BONE, 0, 8, 8))
    bones = [through([tuple(wr), tuple(wr.lerp(t, 0.45) + Vector((0.22, 0.42 - 0.12 * i, 0))), tuple(t)], 8) for i, t in enumerate(tips)]
    for b in bones:
        p.append(sweep(b, [0.2 * (1 - i / 8) + 0.03 for i in range(9)], red, 7))
    from sculpt import _new
    fans = bones + [through([tuple(wr), tuple(sh.lerp(wr, 0.4) + Vector((0, -0.8, -0.5))), tuple(sh + Vector((-0.2, -1.7, -1.4)))], 8)]
    m = 3 if LOW else 5
    for k, (b0, b1) in enumerate(zip(fans, fans[1:])):
        bm = bmesh.new()
        g = []
        for i in range(9):
            row = []
            for j in range(m + 1):
                t = j / m
                q = Vector(b0[i]).lerp(Vector(b1[i]), t)
                pull = math.sin(math.pi * t) * (i / 8) ** 2
                q = q.lerp(wr, 0.16 * pull) + Vector((-0.16 * math.sin(math.pi * t) * (i / 8), 0, 0))
                row.append(q)
            g.append(row)
        vs = [[[bm.verts.new(K.B(q + Vector((o, 0, 0)))) for q in row] for row in g] for o in (0.0, -0.1)]
        for a in range(8):
            for j in range(m):
                bm.faces.new((vs[0][a][j], vs[0][a][j + 1], vs[0][a + 1][j + 1], vs[0][a + 1][j]))
                bm.faces.new((vs[1][a][j], vs[1][a + 1][j], vs[1][a + 1][j + 1], vs[1][a][j + 1]))
        for j in range(m):
            bm.faces.new((vs[0][8][j], vs[0][8][j + 1], vs[1][8][j + 1], vs[1][8][j]))
        p.append(_new("web", bm, "c_d9581e" if k % 2 == 0 else "c_c4481a"))
    piece("DragonWing", p, 45)

    piece("DragonSpine", [lock((0, -0.3, 0), (0.15, 0.75, 0.05), (0.35, 1.55, -0.85), 0.5, gold, 0.42, face=(1, 0, 0), verts=7, n=6), egg((0, -0.15, 0), (0.7, 0.5, 1.2), dk)], 50)

    n = 26
    path = through([(0, 0, 0.5), (0, -1.2, -3.0), (0, -2.6, -7.0), (0, -2.3, -11.0), (0, -0.2, -13.6)], n)
    rad = [1.15 * (1 - i / n) ** 0.9 + 0.13 for i in range(n + 1)]
    t = clay([sweep(path, rad, red, 14)], red, 0.1, 2, 1900)
    fire(t)
    fr = [(Vector(path[i]), (Vector(path[i + 1]) - Vector(path[i - 1])).normalized(), rad[i]) for i in range(1, n)]

    def tb(q):
        c, d, r = min(fr, key=lambda f: (q - f[0]).length)
        return -(q - c).dot(Vector((0, -d.z, d.y))) - 0.45 * r
    paint(t, tb, belly)
    p = [t]
    for i, (c, d, r) in enumerate(fr):
        if LOW and i % 2:
            continue
        b = Vector((0, -d.z, d.y))
        h = 0.9 * (1 - i / 32)
        p.append(lock(tuple(c + b * r * 0.7), tuple(c + b * (r + h * 0.7) + d * 0.1), tuple(c + b * (r + h) + d * 0.6), 0.26, gold if i % 2 else dk, 0.4, face=(1, 0, 0), verts=6, n=4))
    e = Vector(path[-1])
    p += fin([(0, -0.3), (1.0, 0.1), (1.75, 1.0), (0.9, 1.5), (0, 3.4), (-0.9, 1.5), (-1.75, 1.0), (-1.0, 0.1)], 0.42, gold, (tuple(e), (1, 0, 0), (0, 0.62, -0.78)))
    p.append(sweep([tuple(e), tuple(e + Vector((0, 1.7, -2.2)))], [0.24, 0.04], dk, 7))
    piece("DragonTail", p, 50)


@nation((0.28, 0.36, 0.34), (0.55, 0.95, 0.75), (0.6, 0.75, 0.7))
def Ghost():
    """The drowned captain of the Ghost Fleet: a crowned skull in a torn shroud, reaching ahead with a lantern; chains and ribs."""
    bone, cloth, rot, glow = "c_cfd8c4", "c_4f6b64", "c_37504a", "g_5dffb0"
    sk = clay([egg((0, 0.45, 0), (2.1, 2.1, 2.5), power=2.2), egg((0, -0.45, 0.75), (1.45, 1.1, 1.3), power=2.4), *both(lambda s: egg((s * 0.78, -0.12, 0.72), (0.62, 0.42, 1.0), rot=(0, -s * 24, 0))),
               *both(lambda s: egg((s * 0.48, 0.5, 1.02), (0.9, 0.34, 0.5), rot=(0, 0, s * 12)))], bone, 0.065, 5, 3000)
    for s in (-1, 1):
        press(sk, [(s * 0.46, 0.2, 1.15)], 0.42, 0.34)
        press(sk, [(s * 0.1, -0.22, 1.4)], 0.17, 0.2)
        press(sk, [(s * 0.98, -0.65, 0.5)], 0.42, 0.18)
        press(sk, through([(s * 0.3, 1.45, 0.7), (s * 0.5, 1.3, 0.2), (s * 0.45, 1.5, -0.3)], 6), 0.07, 0.06)
    fire(sk)
    p = [sk]
    for s in (-1, 1):
        p.append(egg((s * 0.46, 0.2, 0.98), (0.72, 0.66, 0.5), BLACK, seg=12, rings=8))
        p.append(egg((s * 0.44, 0.18, 1.14), (0.34, 0.3, 0.3), glow, seg=10, rings=7))
        p.append(egg((s * 0.1, -0.24, 1.36), (0.17, 0.3, 0.2), BLACK, (0, 0, s * 16), seg=7, rings=5))
    for i in range(8):
        a = (i - 3.5) * 0.235
        x, z = 0.68 * math.sin(a), 0.72 + 0.72 * math.cos(a)
        if i != 5:
            p.append(bx((x, -0.92, z), (0.16, 0.34, 0.12), "c_e2dcb8", fwd=(math.sin(a), 0, math.cos(a)), ch=0.02))
        p.append(bx((x * 0.95, -1.5, z - 0.05), (0.15, 0.32, 0.12), "c_e2dcb8", fwd=(math.sin(a), 0, math.cos(a)), ch=0.02))
    jaw = clay([limb([(-0.85, -0.6, 0.15), (-0.8, -1.55, 0.6), (0, -1.85, 1.4), (0.8, -1.55, 0.6), (0.85, -0.6, 0.15)], [0.2, 0.26, 0.32, 0.26, 0.2], verts=10)], bone, 0.06, 3, 700)
    p.append(fire(jaw))
    # rusted crown with ghost-fire gems
    p.append(lathe((0, 1.12, -0.05), (0, 1, 0.1), [(-0.16, 1.0), (-0.12, 1.1), (0.28, 1.1), (0.32, 1.02)], "c_8a7434", 20, cap=False))
    for i in range(8):
        a = 2 * math.pi * i / 8
        o = Vector((math.sin(a), 0, math.cos(a)))
        c = Vector((0, 1.38, -0.05)) + o * 1.06
        p.append(tooth(tuple(c), tuple(c + Vector((0, 0.95 if i % 2 == 0 else 0.55, 0)) + o * 0.12), 0.2, "c_8a7434", verts=5))
        p.append(egg(tuple(c + o * 0.06 + Vector((0, -0.08, 0))), (0.22, 0.22, 0.22), glow, seg=8, rings=5))
    # hood and shroud: ragged strips trailing aft
    p.append(lathe((0, -0.2, -0.75), (0, 0.35, 1), [(-1.5, 1.5), (-0.8, 1.5), (0.1, 1.45), (0.7, 1.32), (0.62, 1.2), (0, 1.2)], cloth, 20, cap=False))
    for i in range(few(26, 14)):
        a = 2 * math.pi * i / few(26, 14)
        o = Vector((math.cos(a), math.sin(a), 0))
        r = Vector((0, -0.5, -1.3)) + o * 1.32
        L = 2.6 + 1.3 * math.sin(i * 2.2)
        p.append(lock(tuple(r), tuple(r + o * 0.75 + Vector((0, -0.6, -L * 0.45))), tuple(r + o * 0.9 + Vector((0, -1.6 - 0.6 * math.sin(i), -L))), 0.55, cloth if i % 3 else rot, 0.3, face=tuple(o), verts=6))
    p.append(egg((0, -1.6, -2.0), (2.7, 3.6, 3.2), rot))
    for k in range(4):   # ribs through the torn cloth
        y = -2.0 - 0.52 * k
        p.append(sweep(through([(-1.05 + 0.08 * k, y + 0.25, -0.9), (-0.85, y, 0.0 - 0.1 * k), (0, y - 0.22, 0.4 - 0.12 * k), (0.85, y, 0.0 - 0.1 * k), (1.05 - 0.08 * k, y + 0.25, -0.9)], 12), [0.12] * 13, bone, 7))
    p.append(sweep([(0, -1.7, 0.2), (0, -3.9, 0.0)], [0.16, 0.12], bone, 7))
    p.append(egg((0, -2.6, -0.5), (1.2, 1.7, 1.0), glow, seg=12, rings=8))
    # one arm reaches forward with a lantern
    sh, el, wr = (1.35, -1.8, -0.7), (2.1, -2.2, 1.6), (1.1, -1.3, 3.8)
    p.append(limb([sh, (1.9, -1.9, 0.3), el], [0.62, 0.55, 0.42], cloth, 10, 8))
    for i in range(5):
        a = i * 1.26
        r = Vector(el) + Vector((0.3 * math.cos(a), 0.3 * math.sin(a), 0))
        p.append(lock(tuple(r), tuple(r + Vector((0.25 * math.cos(a), -0.5, 0.2))), tuple(r + Vector((0.3 * math.cos(a), -1.3 - 0.3 * math.sin(i), 0))), 0.26, rot, 0.4))
    for d in (-0.1, 0.12):
        p.append(limb([(el[0] + d, el[1], el[2]), ((el[0] + wr[0]) / 2 + d, -1.8, 2.7), (wr[0] + d, wr[1], wr[2])], [0.13, 0.09, 0.13], bone, 7, 6))
    for k in range(4):
        x = wr[0] - 0.24 + 0.16 * k
        p.append(sweep(through([(x, wr[1], wr[2]), (x, wr[1] + 0.22, wr[2] + 0.42), (x, wr[1] - 0.05, wr[2] + 0.68), (x, wr[1] - 0.3, wr[2] + 0.5)], 6), [0.09, 0.07, 0.08, 0.06, 0.07, 0.05, 0.03], bone, 6))
    c = Vector((wr[0], wr[1] - 0.2, wr[2] + 0.5))
    p.append(ring(tuple(c + Vector((0, -0.15, 0))), (1, 0, 0), 0.3, 0.06, "iron", 14, 6))
    p.append(lathe(tuple(c + Vector((0, -0.45, 0))), (0, -1, 0), [(0, 0.08), (0.12, 0.42), (0.2, 0.5), (0.26, 0.5), (0.26, 0.3)], "iron", 12))
    p.append(egg(tuple(c + Vector((0, -1.12, 0))), (0.68, 0.95, 0.68), glow, seg=12, rings=8))
    for k in range(6):
        a = 2 * math.pi * k / 6
        o = Vector((math.cos(a) * 0.44, 0, math.sin(a) * 0.44))
        p.append(sweep([tuple(c + o + Vector((0, -0.68, 0))), tuple(c + o * 1.1 + Vector((0, -1.12, 0))), tuple(c + o + Vector((0, -1.58, 0)))], [0.04] * 3, "iron", 5))
    p.append(lathe(tuple(c + Vector((0, -1.55, 0))), (0, -1, 0), [(0, 0.52), (0.1, 0.52), (0.2, 0.35), (0.32, 0.08)], "iron", 12))
    piece("GhostCaptain", p, 50)
    # a swag of chain, 4 m long (z), hung on the hull side, with weed
    p = []
    n = 9 if LOW else 15
    for i in range(n):
        f = i / (n - 1) * 2 - 1
        p.append(ring((0.12, -1.0 + f * f, f * 2.0), (1, 0, 0) if i % 2 else (0.1, 1, f), 0.2, 0.06, "iron", 10, 5))
    for i in range(6):
        f = i / 5 * 2 - 1
        p.append(lock((0.1, -0.95 + f * f, f * 1.8), (0.25, -1.5 + f * f, f * 1.8 + 0.1), (0.1, -2.1 + f * f - 0.3 * (i % 2), f * 1.8 - 0.15), 0.16, "c_3f7a4a", 0.4, face=(1, 0, 0), verts=5, n=4))
    for s in (-1, 1):
        p.append(egg((0.1, 0.05, s * 2.0), (0.3, 0.4, 0.4), "iron", power=2.6))
    piece("GhostChain", p, 50)
