"""Sea life and the Leviathan's hard parts for the world kit, in the same digital clay as the ships' carvings (sculpt.py)."""
import math

from mathutils import Vector

from carvings_sea import barnacles
from kit_common import LOW, MID, bx, few, lathe, piece, sweep
from sculpt import BLACK, BONE, GUM, WHITE, clay, egg, eye, fin, fire, horn, limb, onto, paint, press, scatter, scute, through, tooth


def by(low, mid, high):
    return low if LOW else mid if MID else high


def tail(name, stalk, length, span, back, belly, tris):
    """A tail that beats up and down: stock from the origin aft, flukes at its end."""
    parts = [limb([(0, 0, stalk * 0.5), (0, 0, -length * 0.5), (0, 0.02, -length)], [stalk, stalk * 0.72, stalk * 0.42], verts=14)]
    for s in (-1, 1):
        pts = [(0, 0.5), (0.3, 0.42), (0.7, 0.02), (1.0, -0.55), (0.66, -0.42), (0.3, -0.36), (0.06, -0.12), (0, -0.05)]
        parts += fin([(x * span, z * span * 0.75) for x, z in pts], span * 0.13, back, ((0, 0.02, -length), (s, 0.05, 0), (0, 0, 1)))
    t = clay(parts, back, span * 0.028, 3, tris)
    fire(t)
    paint(t, lambda q: -span * 0.012 - q.y, belly)
    return piece(name, [t], 60)


def whale():
    """A humpback, about 15 m: pleated throat, knobbled brow, long flippers. Tail joint at (0, 0.25, -5)."""
    blue, pale, dk = "c_40566f", "c_dfddd2", "c_1f2c39"
    b = clay([egg((0, 0.15, 2.6), (4.5, 3.6, 9.2), power=2.3, tx=0.72, ty=0.62), limb([(0, 0.1, 3.5), (0, 0.2, 0), (0, 0.25, -3.2), (0, 0.25, -5.1)], [1.75, 1.85, 1.15, 0.62], verts=20), egg((0, -0.75, 3.2), (4.2, 2.6, 7.4), power=2.3, tx=0.7, ty=0.7),
              egg((0, 1.35, -1.9), (0.62, 1.15, 2.9), rot=(-12, 0, 0), power=2.1)], blue, 0.13, 5, 5200)
    for k in range(9):
        a = (k - 4) * 0.24
        press(b, through([(1.5 * math.sin(a), -1.5 * math.cos(a) - 0.3, 6.4), (2.05 * math.sin(a), -0.65 - 1.6 * math.cos(a), 3.6), (2.0 * math.sin(a), -0.5 - 1.6 * math.cos(a), 0.2)], 8), 0.2, 0.15)
    for s in (-1, 1):
        press(b, through([(s * 1.95, 0.15, 3.0), (s * 1.95, -0.25, 4.2), (s * 1.5, -0.15, 6.0), (s * 0.5, -0.05, 7.1)], 12), 0.16, 0.13)      # the mouth line
        press(b, [(s * 2.1, 0.2, 2.55)], 0.35, 0.1)
    press(b, through([(0, 1.9, 2.0), (0, 1.55, 5.0), (0, 0.8, 6.8)], 8), 0.35, -0.14)
    fire(b)
    paint(b, lambda q: -0.55 - q.y + 0.09 * math.sin(q.z * 2.1) + (0.12 * (q.z - 1) if q.z < 1 else 0), pale)
    p = [b]
    for s in (-1, 1):
        c = onto(b, (s * 5, 0.22, 2.6), (-s, 0, 0))[0]
        p += eye(tuple(c - Vector((s * 0.05, 0, 0))), 0.17, (s, 0, 0.25), "c_141a22", slit=False)
        p.append(egg(tuple(c + Vector((-s * 0.03, 0.17, 0))), (0.34, 0.2, 0.66), blue, (6, 0, s * 12), 2.4, seg=12, rings=8))
        f = clay(fin([(-0.5, 0.75), (0.9, 0.75), (2.7, 0.15), (4.3, -1.3), (4.7, -2.1), (3.4, -1.7), (1.6, -0.85), (-0.5, -0.7)], 0.5, blue, ((s * 1.75, -0.75, 2.5), (s, -0.34, -0.05), (0, 0.1, 1))), blue, 0.07, 4, 700)
        fire(f)
        paint(f, lambda q: -0.9 - 0.34 * (abs(q.x) - 1.75) + 0.1 - q.y - 0.08, pale)
        p.append(f)
    for i, q in enumerate(scatter(b, 0.5, lambda q: q.z > 4.6 and 0.35 < q.y, 5)[: by(6, 16, 30)]):
        p.append(egg(tuple(q), (0.26, 0.2, 0.26), blue if i % 2 else "c_55708c", seg=8, rings=5))
    if not LOW:
        p += barnacles(b, 0.5, 0.13, lambda q: q.z > 5.4 and q.y < 0.3, 3, by(0, 5, 14))
        p += barnacles(b, 0.6, 0.12, lambda q: 0 < q.z < 3 and q.y > 1.2, 8, by(0, 3, 8))
    for s in (-1, 1):
        p.append(egg((s * 0.13, 1.97, 3.3), (0.13, 0.12, 0.42), dk, (8, s * 16, 0), seg=8, rings=5))
    piece("WhaleBody", p, 60)
    tail("WhaleTail", 0.62, 3.3, 3.3, blue, pale, 1500)


def dolphin():
    """A bottlenose, about 2.7 m. Tail joint at (0, 0.08, -1.05)."""
    top, pale, dk = "c_5d86a6", "c_edf1f1", "c_37576f"
    b = clay([limb([(0, 0.08, -1.12), (0, 0.06, -0.6), (0, 0.0, 0.15), (0, 0.02, 0.8), (0, 0.04, 1.02)], [0.13, 0.27, 0.43, 0.34, 0.26], verts=20), egg((0, 0.1, 0.92), (0.58, 0.52, 0.66), power=2.15),
              limb([(0, -0.02, 1.1), (0, -0.04, 1.28), (0, -0.02, 1.44)], [0.16, 0.115, 0.075], verts=12)]
             + fin([(-0.36, 0), (0.1, 0.02), (0.36, 0.0), (0.16, 0.2), (-0.12, 0.46), (-0.27, 0.52), (-0.22, 0.25)], 0.1, top, ((0, 0.36, -0.08), (0, 0, 1), (0, 1, 0))), top, 0.03, 5, 2600)
    for s in (-1, 1):
        press(b, [(s * 0.09, 0.1, 1.2), (s * 0.2, 0.03, 1.16)], 0.05, 0.025)
        press(b, through([(s * 0.05, -0.045, 1.43), (s * 0.13, -0.065, 1.3), (s * 0.25, -0.02, 1.05)], 6), 0.035, 0.02)
        press(b, [(s * 0.29, 0.1, 0.98)], 0.06, 0.02)
    fire(b)
    paint(b, lambda q: (-0.06 - q.y) if q.z > 1.12 else (-0.12 - q.y + 0.1 * math.sin(q.z * 2.4 + 0.8)), pale)
    paint(b, lambda q: q.y - 0.24 - 0.14 * math.sin(q.z * 2.2 + 1.2) if q.z < 0.75 else -1, dk)
    p = [b]
    for s in (-1, 1):
        c = onto(b, (s * 1, 0.1, 0.98), (-s, 0, 0))[0]
        p += eye(tuple(c - Vector((s * 0.02, 0, 0))), 0.045, (s, 0, 0.35), "c_16202a", slit=False)
        f = clay(fin([(-0.1, 0.17), (0.2, 0.16), (0.5, -0.05), (0.68, -0.32), (0.4, -0.2), (0.18, -0.15), (-0.1, -0.15)], 0.085, top, ((s * 0.3, -0.2, 0.42), (s, -0.5, 0), (0, 0, 1))), top, 0.02, 4, 260)
        p.append(fire(f))
    p.append(egg((0, 0.345, 0.95), (0.09, 0.03, 0.06), BLACK, seg=8, rings=4))
    piece("DolphinBody", p, 60)
    tail("DolphinTail", 0.125, 0.55, 0.52, top, pale, 620)


TEAL, TEAL_L, TEAL_D, SAIL, SAIL_D, BELLY = "c_1f6b6e", "c_3b938d", "c_124649", "c_d95430", "c_8f2a1d", "c_d0bb78"


def leviathan():
    """The sea serpent's head (its throat at the origin, body radius 1.25), dorsal sail, back plates and tail."""
    h = clay([egg((0, 0.15, 0.45), (3.0, 2.75, 3.7), power=2.3, tx=0.78, ty=0.85), egg((0, 0.42, 2.35), (2.35, 1.45, 4.7), rot=(4, 0, 0), power=2.4, tx=0.52, ty=0.62), egg((0, 0.5, 4.2), (1.25, 0.85, 1.1), power=2.2),
              *[egg((s * 0.75, 1.0, 1.25), (0.85, 0.6, 2.7), rot=(10, -s * 10, s * 20), power=2.3, tx=0.5, ty=0.6) for s in (-1, 1)],
              *[egg((s * 1.15, -0.1, 0.5), (0.9, 1.5, 2.0), power=2.2) for s in (-1, 1)]], TEAL, 0.09, 4, 4600)
    for s in (-1, 1):
        press(h, [(s * 1.02, 0.68, 1.62)], 0.4, 0.2)
        press(h, through([(s * 0.32, 1.12, 3.9), (s * 0.5, 1.12, 2.8), (s * 0.8, 0.9, 2.0)], 8), 0.16, 0.09)
        press(h, [(s * 0.3, 0.92, 4.45)], 0.17, 0.12)
        for k in range(3):                      # snarl lines on the lip
            press(h, [(s * 1.0, 0.45, 2.0 + 0.5 * k), (s * 0.85, 0.15, 2.3 + 0.5 * k)], 0.12, 0.07)
    press(h, through([(0, 1.6, 0.2), (0, 1.3, 1.8), (0, 1.05, 3.6)], 8), 0.22, -0.13)
    fire(h)
    paint(h, lambda q: -0.12 - q.y - 0.02 * q.z, BELLY)
    paint(h, lambda q: q.y - 1.05 + 0.13 * (q.z - 0.5) - 0.12 * math.sin(q.z * 5), TEAL_D)
    p = [h]
    jaw = lambda x, y, z: tuple(Vector((x, -0.35, 0.7)) + Vector((0, y * 0.899 - z * 0.438, y * 0.438 + z * 0.899)))      # noqa: E731  hinged 26 degrees open
    j = clay([limb([jaw(0, -0.1, -0.2), jaw(0, -0.2, 1.4), jaw(0, -0.08, 3.1)], [0.95, 0.72, 0.42], verts=16), *[limb([jaw(s * 0.75, 0.1, -0.1), jaw(s * 0.6, 0.12, 1.6), jaw(s * 0.2, 0.18, 3.2)], [0.3, 0.22, 0.17], verts=10) for s in (-1, 1)]], TEAL, 0.08, 4, 1700)
    fire(j)
    paint(j, lambda q: -0.62 - 0.46 * (q.z - 0.7) - q.y + 0.0, BELLY)
    p.append(j)
    p.append(egg((0, -0.22, 1.7), (1.75, 0.9, 3.2), GUM, rot=(13, 0, 0), power=2.3, tx=0.6, ty=0.7))
    p.append(sweep(through([jaw(0, 0.25, 0.6), jaw(0, 0.42, 1.6), jaw(0, 0.5, 2.5), jaw(0, 0.85, 3.2)], 8), [0.36, 0.38, 0.38, 0.36, 0.33, 0.29, 0.24, 0.17, 0.05], "c_b8434a", 8))
    for s in (-1, 1):
        n = few(8, 5)
        for t in range(n):                      # fangs: two great ones, the rest smaller
            f = t / (n - 1)
            z, x = 1.35 + 3.0 * f, s * (1.0 - 0.62 * f)
            L = 1.15 if t == n - 2 else 0.42 + 0.16 * (t % 2)
            p.append(tooth((x, 0.12, z), (x * 0.98, 0.0 - L, z + 0.12), 0.19 if L > 1 else 0.12, BONE, (s * 0.05, 0, 0.12), 7))
        n = few(7, 4)
        for t in range(n):
            f = t / (n - 1)
            x = s * (0.72 - 0.42 * f)
            p.append(tooth(jaw(x, 0.15, 0.9 + 2.2 * f), jaw(x, 0.62 + (0.42 if t == n - 2 else 0.1 * (t % 2)), 1.0 + 2.2 * f), 0.13, BONE, (0, 0, 0.08), 7))
        p += eye((s * 1.04, 0.72, 1.6), 0.26, (s, 0.05, 0.55), "g_ffd23a", slit=True)
        p.append(egg((s * 0.98, 0.98, 1.6), (0.75, 0.3, 1.15), TEAL_D, (10, -s * 8, s * 24), 2.4, seg=14, rings=8))
        p.append(egg((s * 0.31, 0.9, 4.5), (0.2, 0.15, 0.32), BLACK, (20, s * 20, 0), seg=8, rings=5))
        p.append(horn([(s * 0.65, 1.15, 0.5), (s * 1.0, 1.95, -0.7), (s * 1.35, 1.85, -2.3), (s * 1.5, 1.35, -3.6)], 0.37, BONE, 5, 10))
        p.append(horn([(s * 1.15, 0.65, 0.1), (s * 1.7, 0.95, -0.7), (s * 2.05, 0.7, -1.9)], 0.23, BONE, 3, 8))
        p.append(horn([(s * 0.34, 0.75, 3.75), (s * 0.4, 1.25, 3.6), (s * 0.45, 1.55, 3.15)], 0.13, BONE, 0, 7))
        # cheek frill: a scalloped sail between spines
        root = Vector((s * 1.15, 0.0, 0.1))
        tips = [root + Vector((s * (1.0 + 0.5 * math.cos(a)), math.sin(a) * 2.2, -1.5 - 0.2 * k)) for k, a in enumerate(math.radians(-62 + 32 * k) for k in range(5))]
        for a, b in zip(tips, tips[1:]):
            m = (a + b) / 2
            m = root.lerp(m, 0.8)
            p.append(web(root, a, m, b, SAIL, SAIL_D))
        for t in tips:
            p.append(horn([tuple(root), tuple(root.lerp(t, 0.5) + Vector((s * 0.12, 0, 0.1))), tuple(root.lerp(t, 1.12))], 0.13, TEAL_L, 0, 6, 6))
        for k in range(few(4, 2)):              # barbels under the chin
            z = 1.2 + 0.55 * k
            q = Vector(jaw(s * 0.4, -0.5, z))
            p.append(sweep(through([tuple(q), tuple(q + Vector((s * 0.15, -0.5, -0.25))), tuple(q + Vector((s * 0.1, -0.8, -0.75)))], 5), [0.1, 0.09, 0.07, 0.05, 0.03, 0.01], TEAL_L, 5))
    crest = [Vector((0, 1.45, 1.1)), Vector((0, 1.55, 0.3)), Vector((0, 1.5, -0.5)), Vector((0, 1.4, -1.2))]
    tops = [c + Vector((0, 0.7 + 0.25 * k, -0.65 - 0.12 * k)) for k, c in enumerate(crest)]
    for k in range(3):
        p.append(web(crest[k], tops[k], (tops[k] + tops[k + 1]) / 2 - Vector((0, 0.3, 0)), tops[k + 1], SAIL, SAIL_D, crest[k + 1]))
    for a, b in zip(crest, tops):
        p.append(horn([tuple(a - Vector((0, 0.2, 0))), tuple(a.lerp(b, 0.5) + Vector((0, 0.08, 0.06))), tuple(b)], 0.12, TEAL_L, 0, 6, 6))
    for i, q in enumerate(scatter(h, 0.42, lambda q: q.y > 0.55 and q.z < 1.9 and abs(q.x) > 0.3, 4)[: by(0, 14, 34)]):
        n = onto(h, tuple(q + Vector((q.x, q.y, 0)).normalized() * 0.8), tuple(-Vector((q.x, q.y, 0)).normalized()))[1]
        p.append(scute(tuple(q), (0.34, 0.09, 0.42), tuple(n), (0, 0, -1), TEAL_L if i % 3 == 0 else TEAL_D))
    piece("SerpentHead", p, 48)

    # Dorsal sail for a body of radius 1, its foot along z: spines with a scalloped web, leaning aft.
    p = []
    feet = [Vector((0, 0.8, 0.75 - 0.42 * k)) for k in range(4)]
    tops = [f + Vector((0, 0.55 + 0.32 * math.sin(k * 1.05), -0.55 - 0.1 * k)) for k, f in enumerate(feet)]
    for k in range(3):
        p.append(web(feet[k], tops[k], (tops[k] + tops[k + 1]) / 2 - Vector((0, 0.16, -0.05)), tops[k + 1], SAIL, SAIL_D, feet[k + 1]))
    for a, b in zip(feet, tops):
        p.append(horn([tuple(a - Vector((0, 0.1, 0))), tuple(a.lerp(b, 0.5) + Vector((0, 0.05, 0.04))), tuple(b + (b - a) * 0.12)], 0.085, TEAL_L, 0, 6, 6))
    piece("SerpentFin", p, 40)

    # Armour for a body of radius 1 (height 0.88): keeled plates down the back, lozenges on the flanks, belly bands.
    p = []
    for s in (-1, 1):
        for a, w, l, m in ((62, 0.42, 0.8, TEAL_D), (34, 0.36, 0.66, TEAL_L), (6, 0.3, 0.5, TEAL_D))[: by(1, 2, 3)]:
            t = math.radians(a)
            for z in (0.5, -0.45):
                n = Vector((s * math.cos(t), math.sin(t) / 0.88, 0)).normalized()
                p.append(scute((s * math.cos(t) * 0.99, 0.88 * math.sin(t) * 0.99, z + (0.24 if m == TEAL_L else 0)), (w, 0.1, l), tuple(n), (0, 0, -1), m))
    for z in (0.62, 0.0, -0.62)[: by(1, 3, 3)]:
        arc = [(1.0 * math.cos(t), 0.88 * math.sin(t), z - 0.1 * math.cos((t + math.pi / 2) * 1.5)) for t in (math.radians(-152 + 124 * k / 8) for k in range(9))]
        p.append(sweep(arc, [0.05, 0.09, 0.1, 0.1, 0.1, 0.1, 0.1, 0.09, 0.05], BELLY, 5))
    piece("SerpentPlates", p, 34)

    # The tail: a tall crescent like an eel's, spined.
    p = []
    hub = Vector((0, 0, 0.3))
    tips = [Vector((s * x, y, z)) for s, x, y, z in ((1, 2.5, 0.12, -2.6), (1, 1.75, 0.08, -2.35), (1, 0.85, 0.04, -2.0), (1, 0, 0, -1.75), (-1, 0.85, 0.04, -2.0), (-1, 1.75, 0.08, -2.35), (-1, 2.5, 0.12, -2.6))]
    for a, b in zip(tips, tips[1:]):
        p.append(web(hub, a, hub.lerp((a + b) / 2, 0.84), b, SAIL, SAIL_D))
    for t in tips:
        p.append(horn([tuple(hub), tuple(hub.lerp(t, 0.5) + Vector((0, 0.1, 0.1))), tuple(hub.lerp(t, 1.08))], 0.14, TEAL_L, 0, 6, 6))
    p.append(limb([(0, 0, 1.2), (0, 0, 0.3), (0, 0, -0.5)], [0.36, 0.33, 0.12], TEAL, 10))
    piece("SerpentTail", p, 40)


def web(root, a, m, b, colour, dark, root2=None):
    """A piece of finned skin from a root (or between two) out to spines a and b, its rim dipping to m; seen from both sides."""
    import bmesh
    from kit_common import B
    from sculpt import _new
    root, root2 = Vector(root), Vector(root2) if root2 is not None else None
    bm = bmesh.new()
    v = lambda q: bm.verts.new(B(q))      # noqa: E731
    c = (root + a + b + m) / 4 if root2 is None else (root + root2 + a + b) / 4
    c = Vector(c)
    pts = [root, a, a.lerp(m, 0.55) - (a.lerp(b, 0.3) - m) * 0.1, m, b.lerp(m, 0.55) - (a.lerp(b, 0.7) - m) * 0.1, b] + ([root2] if root2 is not None else [])
    if LOW:
        pts = [root, a, m, b] + ([root2] if root2 is not None else [])
    ring, hub = [v(q) for q in pts], v(c)
    faces = [bm.faces.new((ring[i], ring[(i + 1) % len(ring)], hub)) for i in range(len(ring))]
    o = _new("web", bm, "d" + colour[1:])
    if not LOW:                             # darker towards the rim
        from kit_common import mat
        o.data.materials.append(mat("d" + dark[1:]))
        for i, f in enumerate(o.data.polygons):
            if i in (2, 3):
                f.material_index = 1
    del faces
    return o


BUILD = {"whale": whale, "dolphin": dolphin, "leviathan": leviathan}


def build():
    for f in BUILD.values():
        f()
