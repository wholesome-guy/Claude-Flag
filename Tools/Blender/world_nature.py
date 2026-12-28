"""
Rocks, islands, trees, the shipwreck and the cargo (crates and barrels) of the world kit.

Rocks are chiselled: every chunk is a convex block cut to follow the solid shape in world_colliders.py, with bevelled
arrises that catch the light. Fixed colours ("c_rrggbb", and "d_rrggbb" for leaves seen from both sides) all fold into
one material each in Unity (KitPalette), so detail costs triangles but no extra draw calls.
"""
import math
import random

import bmesh
import bpy
from mathutils import Vector, noise
from mathutils.bvhtree import BVHTree

import kit_common as K
import world_colliders as C
from kit_common import B, LOW, MID, few, mat, bx, ellip, hexa, lathe, obox, piece, rescale, ring, rod, spiral, stud, sweep, _finish_prim
from sculpt import U, _new, egg, limb, onto, paint, through, bez

STONE, STONE_D, STONE_L, WET, MOSS, MOSS_L = "c_6e6a68", "c_57545a", "c_8b857f", "c_3b3b42", "c_4d6b31", "c_6f8f3c"
WEED, SHELL = "c_3f6638", "c_c9c0a8"
SAND, SAND_L, SAND_W, DIRT = "c_ecd08d", "c_f5dfa6", "c_cba666", "c_7d5a35"
GRASS, GRASS_D, GRASS_L = "c_62a53f", "c_4b8c37", "c_86bb48"
BARK, BARK_D, BARK_L = "c_80593a", "c_5b3d28", "c_a07a52"
WOOD, WOOD_D, WOOD_L, TAR = "c_6d4a2e", "c_4a3120", "c_94704a", "c_2b2220"
IRON, RUST = "c_2a2a30", "c_7a452a"


def by(low, mid, high):
    return low if LOW else mid if MID else high


def n3(p, scale=1.0, seed=0):
    return noise.noise(Vector((p[0] * scale + seed * 17.3, p[1] * scale + seed * 5.1, p[2] * scale - seed * 11.7)))


# ---------------------------------------------------------------- chiselled stone

def chunk(pts, material=STONE, bevel=0.03, flat=9.0):
    """A convex block through (or inside) pts with softened arrises."""
    bm = bmesh.new()
    vs = [bm.verts.new(B(p)) for p in pts]
    r = bmesh.ops.convex_hull(bm, input=vs)
    junk = [g for g in r["geom_interior"] + r["geom_unused"] if isinstance(g, bmesh.types.BMVert)]
    bmesh.ops.delete(bm, geom=list(set(junk)), context="VERTS")
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(flat), verts=bm.verts[:], edges=bm.edges[:])
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=bevel * 0.4)
    if not LOW and bevel > 0:
        bmesh.ops.bevel(bm, geom=bm.edges[:], offset=bevel, offset_type="OFFSET", segments=1, profile=0.6, affect="EDGES", clamp_overlap=True)
    return _new("chunk", bm, material)


def sliced(o, planes, spread, seed, material=STONE, bevel=0.03, flat=9.0):
    """Cuts the (roughly convex) object into slabs along parallel planes and shifts them, like split strata.
    planes: list of (point, normal) in Unity space, ordered along the normal."""
    r = random.Random(seed)
    out = []
    src = bmesh.new()
    src.from_mesh(o.data)
    cuts = [None] + planes + [None]
    for lo, hi in zip(cuts, cuts[1:]):
        bm = src.copy()
        for pl, keep in ((lo, 1), (hi, -1)):
            if pl is None:
                continue
            bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], plane_co=B(pl[0]), plane_no=B(pl[1]) * keep, clear_inner=True)
        pts = [U(v.co) for v in bm.verts]
        bm.free()
        if len(pts) < 6:
            continue
        c = sum(pts, Vector()) / len(pts)
        k, dy = r.uniform(0.94, 1.08), r.uniform(-0.13, 0.12) * spread
        pts = [Vector((c.x + (p.x - c.x) * k, c.y + (p.y - c.y) * r.uniform(0.99, 1.0) + (dy * min(1, max(0, p.y / 0.4)) if p.y > 0 else 0), c.z + (p.z - c.z) * k)) for p in pts]
        out.append(chunk(pts, material, bevel, flat))
    src.free()
    bpy.data.objects.remove(o)
    return out


def tint(o, rules):
    """Colours whole facets: rules is a list of (slot, test(centre, normal)), the first that fits wins; none keeps its own."""
    me = o.data
    for slot, test in rules:
        if slot not in [m.name for m in me.materials]:
            me.materials.append(mat(slot))
    idx = {m.name: i for i, m in enumerate(me.materials)}
    for p in me.polygons:
        c, n = U(p.center), U(p.normal)
        for slot, test in rules:
            if test(c, n):
                p.material_index = idx[slot]
                break
    return o


def slim(o):
    """Joins the triangles of each flat, one-coloured patch again."""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(2.5), verts=bm.verts[:], edges=bm.edges[:], delimit={"MATERIAL", "SHARP"})
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    bm.to_mesh(o.data)
    bm.free()
    return o


def facets(o, angle=26):
    """Flat facets with rounded arrises: the bevels are shaded towards their big neighbours."""
    K._activate(o)
    if not LOW:
        m = o.modifiers.new("wn", "WEIGHTED_NORMAL")
        m.mode, m.weight, m.keep_sharp = "FACE_AREA", 90, True
        bpy.ops.object.modifier_apply(modifier=m.name)
    return o


def weed(at, length, seed, width=0.03, mat_=WEED):
    """A strand of seaweed hanging down and out from a point."""
    r = random.Random(seed)
    p = Vector(at)
    pts = [p]
    for i in range(3):
        p = p + Vector((r.uniform(-0.25, 0.25), -1.0, r.uniform(-0.25, 0.25))) * length / 3
        pts.append(p)
    return sweep([tuple(q) for q in pts], [width, width * 1.3, width, width * 0.2], mat_, 4)


def rock(name, seed):
    """A sea stack about 1 across, from y = -0.45 under water to 0.75."""
    r = random.Random(seed * 7)
    core = C.boulder((0, 0.15, 0), 0.5, 0.6, seed)
    yaw, lean = r.uniform(0, math.tau), r.uniform(0.25, 0.5)
    n = Vector((math.cos(yaw), lean, math.sin(yaw))).normalized()
    k = 3 if LOW else 4
    offs = sorted((i + r.uniform(0.28, 0.72)) / k - 0.5 for i in range(k))[: k - 1]
    parts = sliced(core, [(Vector((0, 0.15, 0)) + n * f * 0.95, n) for f in offs], 1.0, seed, bevel=by(0, 0.016, 0.02), flat=by(26, 20, 17))
    rr = C.deco_rand(seed)      # the same side boulders as the solid shape
    for j in range(rr.randint(1, 2)):
        a, rad = rr.uniform(0, math.tau), rr.uniform(0.2, 0.3)
        c = (math.cos(a) * 0.38, -0.05 + rad * 0.3, math.sin(a) * 0.38)
        b = C.boulder(c, rad, rad * rr.uniform(0.9, 1.4), seed + 10 + j, 1)
        parts += sliced(b, [(Vector(c) + n * 0.03, n)], 0.5, seed + j, bevel=by(0, 0.012, 0.015), flat=by(24, 18, 14))
    if not LOW:                 # split-off blocks at the foot
        for j in range(by(0, 2, 5)):
            a = r.uniform(0, math.tau)
            q, s = Vector((math.cos(a) * 0.5, r.uniform(-0.12, 0.0), math.sin(a) * 0.5)), r.uniform(0.06, 0.13)
            parts.append(chunk([q + Vector([r.gauss(0, 1) for _ in range(3)]).normalized() * s * r.uniform(0.8, 1.1) for _ in range(11)], STONE_D, 0.009, 14))
    o = piece(name, parts, 28)
    tint(o, [(STONE_L, lambda c, m: m.y > 0.55), (STONE_D, lambda c, m: m.y < -0.05 or n3(c, 3.0, seed) > 0.22)])
    wet = lambda q: 0.035 + 0.03 * n3(q, 5, seed) - q.y          # noqa: E731
    paint(o, wet, WET)
    top = max(U(v.co).y for v in o.data.vertices)
    mossy = lambda q: n3(q, 3.4, seed + 5) + 0.9 * (q.y - top * 0.55) - 0.02   # noqa: E731
    before = [p.material_index for p in o.data.polygons]
    paint(o, mossy, MOSS, detail=by(0, 0, 0.2))
    names = [m.name for m in o.data.materials]
    gone = names.index(MOSS)
    for p in o.data.polygons:
        if p.material_index == gone and U(p.normal).y < 0.35:
            p.material_index = names.index(STONE)
    del before
    slim(o)
    extra = []
    if not LOW:
        for j in range(by(0, 3, 14)):   # barnacles along the waterline, moss tufts on top
            a = r.uniform(0, math.tau)
            p, m = onto(o, Vector((math.cos(a) * 2, r.uniform(-0.01, 0.07), math.sin(a) * 2)), (-math.cos(a), 0, -math.sin(a)))
            if (p - Vector((0, p.y, 0))).length < 0.9:
                extra.append(lathe(tuple(p), tuple(m), [(-0.004, 0.017), (0.012, 0.011), (0.006, 0.003)], SHELL, 5, cap=False))
        for j in range(by(0, 2, 7)):
            a = r.uniform(0, math.tau)
            p, m = onto(o, Vector((math.cos(a) * 2, 0.05, math.sin(a) * 2)), (-math.cos(a), 0, -math.sin(a)))
            if (p - Vector((0, p.y, 0))).length < 0.9:
                extra.append(weed(p + m * 0.008, r.uniform(0.08, 0.16), seed * 50 + j, 0.011))
        for j in range(by(0, 3, 8)):
            a, d = r.uniform(0, math.tau), r.uniform(0, 0.33)
            p, m = onto(o, Vector((math.cos(a) * d, 2, math.sin(a) * d)), (0, -1, 0))
            if m.y > 0.6 and mossy(p) > 0:
                extra += tuft(p, 0.07, seed * 90 + j, (MOSS, MOSS_L), 3)
    if extra:
        K.PIECES.remove(o)
        o = piece(name, [o] + extra, 28)
    return facets(o)


# ---------------------------------------------------------------- growing things

def tuft(at, h, seed, mats=(GRASS_L, GRASS_D), blades=5, spread=0.55):
    """A clump of grass: folded blades (seen from both sides, so one layer each)."""
    r = random.Random(seed)
    at = Vector(at)
    out = []
    for m_i, m in enumerate(mats):
        bm = bmesh.new()
        for k in range(blades):
            if k % len(mats) != m_i:
                continue
            a = (k + r.uniform(-0.3, 0.3)) / blades * math.tau
            d, s = Vector((math.cos(a), 0, math.sin(a))), Vector((-math.sin(a), 0, math.cos(a)))
            hh, w = h * r.uniform(0.7, 1.15), h * 0.13
            p0, p1, p2 = at - Vector((0, h * 0.1, 0)), at + d * hh * spread * 0.4 + Vector((0, hh * 0.62, 0)), at + d * hh * spread + Vector((0, hh, 0))
            v = [bm.verts.new(B(q)) for q in (p0 - s * w * 0.6, p0 + s * w * 0.6, p1 + s * w, p1 - s * w, p2)]
            bm.faces.new((v[0], v[1], v[2], v[3]))
            bm.faces.new((v[3], v[2], v[4]))
        out.append(_new("tuft", bm, "d" + m[1:]))
    return out


def frond(top, a, length, droop, width, seed, mats):
    """A palm frond: a rib with a notched blade each side, folded like a roof and curling down to the tip."""
    r = random.Random(seed)
    d, s = Vector((math.cos(a), 0, math.sin(a))), Vector((-math.sin(a), 0, math.cos(a)))
    n = by(4, 4, 6)

    def rib(t):
        return top + d * length * (t - 0.1 * t * t) + Vector((0, length * 0.34 * t - droop * 1.25 * t ** 2.2, 0))
    out = []
    for side, m in ((1, mats[0]), (-1, mats[1])):
        bm = bmesh.new()
        prev = bm.verts.new(B(rib(0.02)))
        root = prev
        for i in range(n):
            t0, t1 = 0.06 + 0.94 * i / n, 0.06 + 0.94 * (i + 1) / n
            w = width * math.sin(math.pi * min(1, 0.16 + 0.84 * (i + 0.7) / n) ** 0.8) + 0.05
            q = rib(t1)
            tip = rib(min(1.0, t1 + 0.09)) + s * side * w * r.uniform(0.9, 1.1) - Vector((0, w * 0.5, 0))
            nxt = bm.verts.new(B(q))
            tv = bm.verts.new(B(tip))
            if i == 0:
                bm.faces.new((root, tv, nxt))
            else:
                inner = bm.verts.new(B(rib(t0) + s * side * w * 0.36 - Vector((0, w * 0.16, 0))))
                bm.faces.new((prev, inner, tv, nxt))
            prev = nxt
        out.append(_new("frond", bm, "d" + m[1:]))
    if not LOW and not MID:
        out.append(sweep([tuple(rib(t) + Vector((0, 0.02, 0))) for t in (0, 0.35, 0.7, 0.97)], [0.07, 0.055, 0.035, 0.01], "c_b9b04e", 3))
    return out


def palm(name, bend, height, seed):
    """A leaning palm with a ringed trunk, a skirt of dry leaves and coconuts."""
    r = random.Random(seed)
    n = by(4, 6, 8)
    path = [(bend * t * t, height * t, 0.12 * math.sin(t * 5)) for t in (i / n for i in range(n + 1))]
    p = []
    if LOW:
        p.append(sweep(path, [0.44 - 0.22 * i / n for i in range(n + 1)], BARK, 5))
    else:                       # each year's growth is a collar, wider at its top
        for i in range(n):
            a, b = Vector(path[i]), Vector(path[i + 1])
            r0 = 0.4 - 0.2 * i / n + (0.12 if i == 0 else 0)
            p.append(rod(tuple(a), tuple(b), r0 * 0.93, r0 * 1.05, BARK if i % 2 else BARK_L, 7, cap=False))
        for k in range(5):      # root flare
            a = k / 5 * math.tau
            p.append(sweep([(math.cos(a) * 0.2, 0.55, math.sin(a) * 0.2), (math.cos(a) * 0.45, 0.12, math.sin(a) * 0.45), (math.cos(a) * 0.75, -0.25, math.sin(a) * 0.75)], [0.16, 0.13, 0.05], BARK_D, 5))
    top = Vector(path[-1])
    green = [("c_4f9c37", "c_3b7f30"), ("c_67ad3c", "c_4a8f34"), ("c_3f8a3a", "c_306c2e")]
    k = by(7, 8, 9)
    for i in range(k):
        p += frond(top + Vector((0, 0.1, 0)), (i + r.uniform(-0.25, 0.25)) / k * math.tau, r.uniform(3.7, 4.7), r.uniform(1.9, 3.0), 0.95, seed * 31 + i, green[i % 3])
    if not LOW:
        for i in range(by(0, 1, 3)):   # young upright leaves and old dry ones
            p += frond(top, i * 2.4 + 0.5, 2.0, -0.5, 0.42, seed * 71 + i, green[1])
            p += frond(top - Vector((0, 0.25, 0)), i * 1.7 + 1.1, 2.2, 3.6, 0.42, seed * 73 + i, ("c_a98a45", "c_8a6c36"))
        for i in range(4):
            a = i / 4 * math.tau + 0.4
            p.append(egg((top.x + math.cos(a) * 0.36, top.y - 0.28, top.z + math.sin(a) * 0.36), (0.42, 0.46, 0.42), BARK_D, seg=8, rings=6))
    return piece(name, p, 65)


def lump(c, size, seed, mats, sub, cut=0.0):
    """A clump of leaves: a chunky ball, light on top, shaded below."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=0.5)
    c = Vector(c)
    for v in bm.verts:
        d = U(v.co)
        k = 1 + 0.42 * n3(d, 3.3, seed) + (0.2 * n3(d, 7, seed + 2) if sub > 1 else 0)
        if d.y < 0:
            d.y *= 0.62
        v.co = B(c + Vector((d.x * size[0], d.y * size[1], d.z * size[2])) * k)
    o = _new("lump", bm, mats[1])
    return tint(o, [(mats[0], lambda q, m: m.y > 0.42 + 0.25 * n3(q, 1.3, seed)), (mats[2], lambda q, m: m.y < -0.12)])


def leaves(o_list, count, size, seed, mats):
    """Single leaves standing out of the clumps, to break up their outline."""
    r = random.Random(seed)
    out = []
    bms = [bmesh.new() for _ in mats]
    for i in range(count):
        o = o_list[i % len(o_list)]
        f = o.data.polygons[r.randrange(len(o.data.polygons))]
        p, n = U(f.center), U(f.normal)
        if n.y < -0.3:
            continue
        side = n.cross(Vector((r.uniform(-1, 1), r.uniform(-0.4, 1), r.uniform(-1, 1)))).normalized()
        side = (side - n * side.dot(n) + n * r.uniform(-0.1, 0.1)).normalized()
        d = side.cross(n)
        d = ((d if d.y < 0 else -d) + n * 0.42).normalized()        # tips hang outwards, like shingles
        side = d.cross(n).normalized()
        p = p + n * 0.02
        L = size * r.uniform(0.75, 1.25)
        bm = bms[i % len(mats)]
        v = [bm.verts.new(B(q)) for q in (p - d * L * 0.25, p + d * L * 0.3 + side * L * 0.3, p + d * L, p + d * L * 0.3 - side * L * 0.3)]
        bm.faces.new((v[0], v[1], v[2]))
        bm.faces.new((v[0], v[2], v[3]))
    for bm, m in zip(bms, mats):
        out.append(_new("leaves", bm, "d" + m[1:]))
    return out


GREENS = [("c_7ab648", "c_549a3a", "c_376f30"), ("c_5da545", "c_3f8638", "c_2b602e"), ("c_9cc653", "c_74ab40", "c_4c7f34")]


def tree(name, seed, crowns, mats):
    """A broadleaf tree about 7 m tall: forked trunk, clumped crown."""
    p = []
    p.append(sweep([(0.05, -0.3, 0), (0, 0.6, 0), (0.12, 2.2, 0.05), (0.05, 4.0, 0)], [0.62, 0.36, 0.3, 0.2], BARK, by(5, 6, 8)))
    if not LOW:
        for k, (x, y, z) in enumerate(((1.4, 4.4, 0.3), (-1.2, 4.0, -0.7))):
            p.append(sweep([(0.08, 1.9 + 0.3 * k, 0), (x * 0.5, 3.0, z * 0.5), (x, y, z)], [0.2, 0.15, 0.08], BARK_D, 5))
    lumps = [lump(c, s, seed + i, mats, by(1, 2 if i == 0 else 1, 2)) for i, (c, s) in enumerate(crowns if not LOW else crowns[:3])]
    p += lumps
    if not LOW:
        p += leaves(lumps, by(0, 18, 44), 0.95, seed + 40, mats[:2])
    return piece(name, p, 60)


def pine(name, seed, tiers, height):
    """A layered pine: jagged skirts of needles."""
    r = random.Random(seed)
    p = [sweep([(0, -0.3, 0), (0, 2.0, 0), (0, height * 0.7, 0)], [0.42, 0.28, 0.1], BARK_D, by(4, 5, 7))]
    mats = ("c_3f8a4c", "c_2c6e42", "c_1e5136")
    for t in range(tiers):
        f = t / tiers
        y0, rad = 1.5 + (height - 2.6) * f, 2.75 * (1 - f) ** 0.85 + 0.35
        y1 = y0 + (height - 1.5) / tiers * 1.55
        k = by(6, 8, 10)
        bm = bmesh.new()
        apex, hub = bm.verts.new(B((0, min(y1, height), 0))), bm.verts.new(B((0, y0 + 0.55, 0)))
        rim = []
        for i in range(k * 2):
            a = (i + (t % 2)) / (2 * k) * math.tau
            q = rad * ((1.0 if i % 2 == 0 else 0.74) + r.uniform(-0.05, 0.05))
            rim.append(bm.verts.new(B((math.cos(a) * q, y0 - (0.42 if i % 2 == 0 else 0.0) + r.uniform(-0.08, 0.08), math.sin(a) * q))))
        for i in range(k * 2):
            j = (i + 1) % (k * 2)
            bm.faces.new((rim[i], rim[j], apex))
            bm.faces.new((rim[j], rim[i], hub))
        o = _new("tier", bm, mats[1])
        p.append(tint(o, [(mats[2], lambda c, m: m.y < 0), (mats[0], lambda c, m: n3(c, 1.1, seed + t) > 0.05)]))
    return piece(name, p, 20)


def bush(name, seed, flowers=None):
    r = random.Random(seed)
    g = GREENS[seed % 3]
    spots = [((0, 0.55, 0), (2.0, 1.7, 1.9)), ((0.95, 0.4, 0.3), (1.4, 1.2, 1.4)), ((-0.8, 0.36, 0.55), (1.3, 1.1, 1.3)), ((-0.2, 0.35, -0.9), (1.4, 1.1, 1.3))]
    lumps = [lump(c, s, seed + i, g, by(1, 2 if i == 0 else 1, 2)) for i, (c, s) in enumerate(spots[: by(2, 3, 4)])]
    p = list(lumps)
    if not LOW:
        p += leaves(lumps, by(0, 12, 26), 0.5, seed + 9, g[:2])
        if flowers:
            for i in range(by(0, 4, 8)):
                o = lumps[i % len(lumps)]
                f = max((o.data.polygons[r.randrange(len(o.data.polygons))] for _ in range(5)), key=lambda q: U(q.normal).y)
                c, n = U(f.center), U(f.normal)
                p.append(lathe(tuple(c), tuple(n), [(0.0, 0.03), (0.1, 0.16), (0.07, 0.06)], flowers, 5))
    return piece(name, p, 22)


# ---------------------------------------------------------------- round islands (haven, fort)
R_ISLE = 48.0


def island(name, seed, hill=1.0):
    """Unit island like the solid shape (radius 1, heights in metres): wet sand, beach, a raised lip of turf, meadow."""
    segs = by(48, 84, 132)
    prof = [(1.06, -3.5), (1.0, -1.2), (0.93, 0.3), (0.86, 1.4), (0.8, 2.2), (0.76, 3.4), (0.7, 4.2),
            (0.6, 4.9), (0.5, 5.6), (0.4, 6.2), (0.3, 6.8), (0.2, 7.2), (0.1, 7.5), (0.0, 7.6)]

    def h(rf):
        for (a, ha), (b, hb) in zip(prof, prof[1:]):
            if rf >= b:
                return ha + (hb - ha) * (a - rf) / (a - b)
        return prof[-1][1]

    def at(rf, th, lift=0.0):
        shore = 0.86 + 0.14 * (0.5 + 0.5 * C.n3(math.cos(th) * 1.3, math.sin(th) * 1.3, 0.0, seed))
        x, z, y = math.cos(th) * rf * shore, math.sin(th) * rf * shore, h(rf)
        if y > 3.0:
            y += hill * 1.8 * C.n3(x * 2.2, z * 2.2, 1.0, seed + 1) * min(1.0, (y - 3.0) / 2.0)
        return Vector((x * R_ISLE, y + lift, z * R_ISLE))
    lip = 0.785
    rings = [(1.06, 0, SAND_W), (1.0, 0, SAND_W), (0.955, 0, SAND_W), (0.93, 0, SAND), (0.89, 0.06, SAND), (0.85, 0, SAND), (0.82, 0.05, SAND_L),
             (lip, 0.0, DIRT), (lip - 0.002, 0.5, GRASS_L), (lip - 0.03, 0.32, GRASS), (0.7, 0.08, GRASS), (0.65, 0.03, GRASS), (0.6, 0, GRASS), (0.5, 0, GRASS), (0.4, 0, GRASS),
             (0.3, 0, GRASS), (0.2, 0, GRASS), (0.1, 0, GRASS), (0.0, 0, GRASS)]
    if LOW:
        rings = [q for q in rings if q[0] not in (0.955, 0.89, 0.82, 0.65)]
    bm = bmesh.new()
    slots = []
    grid = []
    for k, (rf, lift, m) in enumerate(rings):
        row = []
        for i in range(1 if rf == 0 else segs):
            th = i / segs * math.tau
            f = rf
            if abs(rf - lip) < 0.035:     # the turf edge wanders in and out in scallops
                f += 0.016 * n3((math.cos(th) * 9, math.sin(th) * 9, 0), 1, seed) + 0.007 * abs(math.sin(th * 23 + 2 * n3((th, 0, 0), 1, seed)))
            row.append(bm.verts.new(B(at(f, th, lift))))
        grid.append(row)
    mats = []
    for k in range(len(grid) - 1):
        a, b, m = grid[k], grid[k + 1], rings[k][2]
        if m not in mats:
            mats.append(m)
        for i in range(segs):
            j = (i + 1) % segs
            f = bm.faces.new((a[i], a[j], b[0]) if len(b) == 1 else (a[i], a[j], b[j], b[i]))
            f.material_index = mats.index(m)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    if sum(f.normal.z * f.calc_area() for f in bm.faces) < 0:
        bmesh.ops.reverse_faces(bm, faces=bm.faces)
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    for m in mats:
        me.materials.append(mat(m))
    r = random.Random(seed)

    def grass(q):
        return math.hypot(q.x, q.z) - 0
    # Darker and lighter meadow patches, a few bare sandy hollows on the beach.
    inner = lambda q: 0.7 * R_ISLE * 0.86 - math.hypot(q.x, q.z)      # noqa: E731
    paint(o, lambda q: min(n3(q, 0.11, seed + 3) - 0.14, inner(q)), GRASS_D, detail=0 if LOW else by(0, 2.4, 1.6))
    paint(o, lambda q: min(n3(q, 0.09, seed + 8) - 0.24, inner(q)), GRASS_L, detail=0 if LOW else by(0, 2.4, 1.6))
    parts = [o]

    def spot(lo, hi):
        th, rf = r.uniform(0, math.tau), math.sqrt(r.uniform(lo * lo, hi * hi))
        return at(rf, th)
    for i in range(by(0, 60, 170)):
        parts += tuft(spot(0.05, 0.755), r.uniform(0.5, 1.0), seed * 200 + i, (GRASS_L, GRASS_D), by(0, 4, 5))
    for i in range(by(0, 10, 26)):          # wild flowers
        q = spot(0.1, 0.74)
        for j in range(3):
            s = q + Vector((r.uniform(-0.6, 0.6), 0, r.uniform(-0.6, 0.6)))
            parts.append(lathe(tuple(s + Vector((0, 0.38, 0))), (r.uniform(-0.3, 0.3), 1, r.uniform(-0.3, 0.3)), [(-0.42, 0.02), (0.0, 0.03), (0.08, 0.17), (0.05, 0.05)], ("c_f4d14a", "c_f2f0ea", "c_e0668f")[i % 3], 5))
    for i in range(by(7, 12, 18)):          # boulders in the turf edge and on the beach
        q = spot(0.77, 0.86) if i % 3 else spot(0.2, 0.7)
        s = r.uniform(0.7, 1.9)
        parts.append(tint(chunk([q + Vector([r.gauss(0, 1) for _ in range(3)]).normalized() * s * r.uniform(0.75, 1.1) for _ in range(12)], STONE, 0.1, 16), [(STONE_L, lambda c, m: m.y > 0.5), (STONE_D, lambda c, m: m.y < 0)]))
    if not LOW:
        for i in range(by(0, 5, 12)):       # shells and starfish
            q = spot(0.83, 0.93) + Vector((0, 0.06, 0))
            if i % 2:
                bm = bmesh.new()
                star = [bm.verts.new(B(q + Vector((math.cos(k * math.pi / 5) * (0.5 if k % 2 == 0 else 0.2), 0.02, math.sin(k * math.pi / 5) * (0.5 if k % 2 == 0 else 0.2))))) for k in range(10)]
                hub = bm.verts.new(B(q + Vector((0, 0.17, 0))))
                for k in range(10):
                    bm.faces.new((star[k], star[(k + 1) % 10], hub))
                parts.append(_new("star", bm, "c_e2703a"))
            else:
                parts.append(egg(q, (0.5, 0.26, 0.4), "c_f2ddc9", rot=(0, i * 50, 0), seg=8, rings=5))
        for i in range(by(0, 1, 3)):        # driftwood
            q, a = spot(0.86, 0.91), r.uniform(0, math.tau)
            d = Vector((math.cos(a), 0, math.sin(a)))
            parts.append(sweep([tuple(q - d * 1.8), tuple(q + Vector((0, 0.25, 0))), tuple(q + d * 1.6 + Vector((0, 0.1, 0))), tuple(q + d * 2.4 + Vector((0, 0.7, 0)))], [0.2, 0.26, 0.18, 0.05], "c_b9a888", 6))
    return rescale(piece(name, parts, 40), (R_ISLE, 1, R_ISLE))


# ---------------------------------------------------------------- shipwreck

def shipwreck():
    """About 30 m long, origin at the waterline: the bow half of a galleon driven up a reef, its waist torn open."""
    r = random.Random(5)
    p = []

    def hw(zn):
        return 4.2 * (1 - max(0.0, zn) ** 2.6) + 0.15

    def side(zn, t, out=0.0):
        """Hull surface: zn 0 = broken end, 1 = bow; t 0 = gunwale, 1 = keel."""
        th = t * math.pi / 2
        c, s = max(0.0, math.cos(th)), math.sin(th)
        return Vector((hw(zn) * c ** 0.6 + out * max(0.35, c), 2.2 - 5.0 * s ** 1.4 + 0.9 * zn * zn - out * s * 0.6, -12 + 26 * zn))

    def strip(z0, z1, t0, t1, out, s, material, thick=0.16):
        """A plank laid on the hull between two heights, with thickness and ragged ends."""
        n = max(1, int((z1 - z0) * by(4, 7, 10)) + 1)
        rows = []
        bm = bmesh.new()
        for i in range(n + 1):
            zn = z0 + (z1 - z0) * i / n
            row = []
            for t, o_ in ((t0, out), (t1, out + 0.03), (t1, out - thick), (t0, out - thick)):
                zz = zn + (r.uniform(-0.012, 0.012) if i in (0, n) else 0)
                q = side(min(1.0, zz), t, o_)
                row.append(bm.verts.new(B((q.x * s, q.y, q.z))))
            rows.append(row)
        for a, b in zip(rows, rows[1:]):
            for k in range(4):
                bm.faces.new((a[k], a[(k + 1) % 4], b[(k + 1) % 4], b[k]))
        bm.faces.new(rows[0])
        bm.faces.new(rows[-1])
        return _new("plank", bm, material)
    strakes = by(6, 8, 10)
    woods = (WOOD_D, WOOD, "c_5a3c27", "c_7c593a")
    for s in (-1, 1):
        for k in range(strakes):
            t0, t1 = k / strakes, (k + 0.97) / strakes
            z = r.uniform(-0.01, 0.13)          # each plank starts where it snapped
            while z < 0.985:
                L = r.uniform(0.28, 0.5) if not LOW else 0.5
                e = min(1.0, z + L) if z + L < 0.9 else 1.0
                gone = not (z > 0.55) and r.random() < 0.16
                if not gone:
                    p.append(strip(z, e - 0.004, t0, t1, 0.0 + 0.03 * (k % 2), s, woods[(k + int(z * 9)) % 4] if k < strakes - 3 else TAR))
                z = e
        for t, w, m in ((0.02, 0.05, "c_8a6a2e"), (0.3, 0.05, WOOD_L), (0.42, 0.04, "c_8a6a2e")):   # gilt sheer and wales
            p.append(strip(0.12 + t * 0.2, 1.0, t, t + w, 0.16, s, m, 0.2))
        for k in range(by(5, 7, 10)):           # ribs, bare at the broken end
            zn = -0.03 + k * (0.62 / by(5, 7, 10))
            bare = 1.0 if zn < 0.2 else 0.0
            pts = [side(max(0, zn), t, -0.3) + Vector((0, bare * (1.0 - t) * r.uniform(0.6, 1.6) if t == 0 else 0, min(0, zn) * 26)) for t in (0, 0.25, 0.5, 0.75, 1.0)]
            p.append(sweep([(q.x * s, q.y, q.z) for q in pts], [0.2, 0.22, 0.24, 0.24, 0.2], WOOD_L if bare else WOOD, 4))
        for k in range(2):                      # gun ports, one gun still run out
            zn = 0.34 + k * 0.2
            q, q1 = side(zn, 0.17, 0.12), side(zn + 0.05, 0.17, 0.12)
            f = (q1 - q).normalized()
            n = Vector((-f.z * -1, 0, -f.x)).normalized()
            n = n if n.x > 0 else -n
            c = Vector((q.x * s, q.y, q.z))
            no = (n.x * s, 0, n.z)
            p.append(bx(tuple(c), (1.25, 1.05, 0.16), "c_8a6a2e", fwd=no))
            p.append(bx(tuple(c + Vector(no) * 0.06), (0.92, 0.74, 0.16), "c_0f0e12", fwd=no))
            if k == (s > 0):
                e = c + Vector(no) * 1.5 + Vector((0, -0.35, 0))
                p.append(lathe(tuple(c - Vector(no) * 0.3), tuple(e - c), [(0, 0.3), (0.5, 0.29), (0.55, 0.34), (0.65, 0.34), (0.7, 0.26), (1.5, 0.22), (1.55, 0.28), (1.75, 0.3), (1.76, 0.17), (1.4, 0.15)], IRON, 12))
            else:
                p.append(bx(tuple(c + Vector((0, 0.6, 0)) + Vector(no) * 0.35), (0.98, 0.1, 0.8), WOOD, up=(no[0] * -0.5, 0.86, no[2] * -0.5), fwd=no))
        n = by(5, 8, 12)                        # bulwark posts and what is left of the rail
        for k in range(n):
            zn = 0.16 + 0.8 * k / n
            q = side(zn, 0)
            h = r.uniform(0.7, 1.0) if k % 4 else r.uniform(0.25, 0.5)
            p.append(bx((q.x * s * 0.97, q.y + h / 2, q.z), (0.22, h, 0.24), WOOD_L))
        for a, b in ((0.3, 0.58), (0.66, 0.97)):
            qs = [side(a + (b - a) * i / 4, 0) for i in range(5)]
            p.append(sweep([(q.x * s * 0.97, q.y + 0.98, q.z) for q in qs], [0.14] * 5, WOOD_D, 4))
    # Keel, stem with its scroll and what remains of the bowsprit.
    p.append(sweep([(0, -2.75, -13.5), (0, -2.85, -4), (0, -2.75, 6), (0, -1.9, 12.6), (0, 0.6, 14.35), (0, 3.4, 14.9), (0, 4.6, 15.9)], [0.24, 0.3, 0.32, 0.34, 0.34, 0.28, 0.2], WOOD_D, 6))
    p += [q for q in spiral((0, 5.0, 15.4), 0.75, 1.3, 0.2, "c_a8823a", u=(0, 0, 1), v=(0, 1, 0), start=-0.6, flip=1)]
    p.append(sweep([(0, 3.3, 11.0), (0, 5.4, 15.2), (0.1, 6.6, 17.4)], [0.36, 0.3, 0.25], WOOD, 8))
    p.append(chunk([(0.1 + r.uniform(-0.24, 0.24), 6.6 + r.uniform(-0.1, 0.9), 17.4 + r.uniform(-0.1, 0.9)) for _ in range(9)], WOOD_L, 0))
    # Deck planks lying fore and aft, some sprung or missing, over beams.
    for k in range(by(5, 7, 9)):
        z = -10.5 + k * (22 / by(5, 7, 9))
        zn = (z + 12) / 26
        w = hw(zn) * 0.93
        p.append(bx((0, 1.5 + 0.9 * zn * zn, z), (w * 2, 0.26, 0.3), WOOD_D))
    rows = by(7, 11, 15)
    for i in range(rows):
        x = (i - (rows - 1) / 2) * 7.6 / rows
        z = -11.5 + r.uniform(0, 3.5)
        while z < 12.5:
            L = r.uniform(3.0, 6.5) * by(1.5, 1.2, 1)
            e = z + L
            zn = (e + 12) / 26
            if zn > 1 or abs(x) > hw(zn) * 0.9:
                while e > z + 1 and ((e + 12) / 26 > 1 or abs(x) > hw(min(1, (e + 12) / 26)) * 0.9):
                    e -= 0.5
                if e - z < 1.2:
                    break
            hole = abs(x + 1.2) < 1.3 and -3 < (z + e) / 2 < 4
            if not hole and r.random() > (0.3 if z < -3 else 0.06):
                y0, y1 = (1.78 + 0.9 * ((q + 12) / 26) ** 2 for q in (z, e))
                up = r.uniform(0.15, 0.6) if r.random() < 0.1 else 0
                d = Vector((0, y1 - y0 + up, e - z)).normalized()
                p.append(bx((x, (y0 + y1 + up) / 2, (z + e) / 2), (7.6 / rows - 0.05, 0.13, e - z - 0.08), (WOOD_L, "c_86633f", "c_a07c53")[(i * 2 + int(z)) % 3], up=(0, d.z, -d.y), fwd=tuple(d), ch=0.03))
            z = e
    # The mast snapped off, its top hanging in the shrouds, with a torn sail.
    p.append(lathe((0, 1.4, 3.0), (0.08, 1, -0.12), [(0, 0.62), (0.5, 0.6), (0.55, 0.46), (3.6, 0.42), (3.65, 0.5), (3.95, 0.5), (4.0, 0.41), (7.8, 0.36)], WOOD, 12))
    top = Vector((0.62, 9.1, 2.06))
    for k in range(6):
        a = k / 6 * math.tau
        q = top + Vector((math.cos(a) * 0.24, 0, math.sin(a) * 0.24))
        p.append(sweep([tuple(q - Vector((0, 0.6, 0))), tuple(q + Vector((math.cos(a) * 0.12, r.uniform(0.5, 1.6), math.sin(a) * 0.12)))], [0.17, 0.02], WOOD_L, 4))
    yl, yr = Vector((-4.0, 6.5, 2.75)), Vector((4.3, 7.7, 2.5))
    p.append(sweep([tuple(yl), tuple(yl.lerp(yr, 0.5) + Vector((0, 0.05, 0))), tuple(yr)], [0.12, 0.24, 0.12], WOOD_D, 7))
    p.append(ring(tuple(yl.lerp(yr, 0.52)), (0.95, 0.15, 0), 0.34, 0.09, "c_b99a62", 12, 5))
    hem = [3.1, 4.6, 2.9, 4.2, 5.4, 3.4, 2.5, 3.9, 3.2]
    m = by(8, 12, 24)
    for lay, tone in ((0.0, "d_d8cfb4"),):
        bm = bmesh.new()
        rows_ = []
        kk = by(2, 4, 6)
        for i in range(m + 1):
            f = i / m
            t = yl.lerp(yr, 0.07 + 0.84 * f)
            j = min(int(f * 8), 7)
            u = f * 8 - j
            L = (hem[j] * (1 - u) + hem[j + 1] * u) + (0.45 if i % 2 else 0) * (not LOW)
            rows_.append([bm.verts.new(B(t + Vector((0.1 * math.sin(v * 3 + f * 9), -L * v, 0.22 + 0.75 * math.sin(v * math.pi * 0.8) * (0.7 + 0.3 * math.sin(f * 7)))))) for v in (q / kk for q in range(kk + 1))])
        for i, (a, b) in enumerate(zip(rows_, rows_[1:])):
            for k in range(kk):
                if not LOW and (i * 24 // m, k * 6 // kk) in ((7, 2), (8, 2), (8, 3), (16, 1), (17, 1), (17, 2)):
                    continue            # shot holes
                bm.faces.new((a[k], a[k + 1], b[k + 1], b[k]))
        o = _new("rag", bm, tone)
        paint(o, lambda q: math.sin((q.x - 0.3) * 2.1) - 0.45, "d_a33a30")
        p.append(o)
    for s in (-1, 1):                           # shrouds and rat lines, one side torn loose
        ends = [(s * 3.95, 2.5, 3.0 - k * 1.1) for k in range(3)]
        hang = Vector((0.45 + s * 0.3, 7.6, 2.2))
        for k, e in enumerate(ends):
            if s < 0 and k == 1:
                p.append(sweep([tuple(hang), (hang.x - 0.6, 5.0, 1.6), (hang.x - 0.3, 3.4, 1.0), (hang.x - 1.0, 2.7, 0.2)], [0.05] * 4, TAR, 4))
                continue
            p.append(sweep([tuple(hang), e], [0.06, 0.06], TAR, 4))
        if s > 0 and not LOW:
            for k in range(6):
                f = 0.2 + k * 0.11
                p.append(sweep([tuple(hang.lerp(Vector(ends[0]), f)), tuple(hang.lerp(Vector(ends[2]), f))], [0.035] * 2, TAR, 4))
    # Spilled cargo, and what the sea has grown on her.
    for c, m_, yaw in (((2.0, 2.15, -5.2), None, 0.3), ((-2.3, 2.1, -7.0), None, 1.0)):
        p += crate_parts(Vector(c), 1.25, yaw)
    p += cask(Vector((1.0, 2.15, -8.6)), 0.62, 1.4, axis=(1, 0.05, 0.3))
    p += cask(Vector((5.5, -0.35, -4.0)), 0.58, 1.35, axis=(0.15, 1, 0.1))
    p += cask(Vector((-6.1, -0.25, 6.2)), 0.55, 1.3, axis=(0.8, 0.45, 0.5))
    p += crate_parts(Vector((4.6, -0.5, 9.4)), 1.35, 0.5)
    hull = [side(zn, t, 0.07) for zn in (0.1, 0.2, 0.33, 0.45, 0.56, 0.68, 0.8, 0.9) for t in (0.42, 0.55, 0.68, 0.8)]
    for i in range(by(6, 30, 90)):
        q = hull[r.randrange(len(hull))]
        s = r.choice((-1, 1))
        zn = min(0.97, max(0.02, (q.z + 12) / 26 + r.uniform(-0.05, 0.05)))
        t = r.uniform(0.4, 0.95)
        q, q2 = side(zn, t, 0.05), side(zn, t, 0.3)
        n = (q2 - q).normalized()
        if i % 4:
            R = r.uniform(0.1, 0.22)
            p.append(lathe((q.x * s, q.y, q.z), (n.x * s, n.y, n.z), [(-0.05, R), (R * 0.8, R * 0.6), (R * 0.85, R * 0.3), (R * 0.4, R * 0.2)], SHELL, 6))
        else:
            q = side(zn, 0.36, 0.2)
            p.append(weed((q.x * s, q.y, q.z), r.uniform(0.9, 2.0), i, 0.1))
    o = piece("Shipwreck", p, 32)
    o.rotation_mode = "XYZ"                     # bow up, broken stern sinking: the solid shape's tilt
    o.rotation_euler = (math.radians(-14), 0, math.radians(8))
    K._activate(o)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
    return o


# ---------------------------------------------------------------- cargo

def crate_parts(c, s, yaw):
    """A small planked crate standing on c."""
    f = Vector((math.sin(yaw), 0, math.cos(yaw)))
    g = Vector((f.z, 0, -f.x))
    up = Vector((0, 1, 0))
    m = c + up * s / 2
    p = [bx(tuple(m), (s * 0.9, s * 0.9, s * 0.9), WOOD_D, fwd=tuple(f))]
    if LOW:
        p[0] = bx(tuple(m), (s, s, s), WOOD, fwd=tuple(f))
    else:
        for d, w in ((f, g), (-f, g), (g, f), (-g, f)):
            for i in range(3):
                p.append(bx(tuple(m + d * s * 0.46 + up * s * (i - 1) * 0.29), (s * 0.94, s * 0.26, s * 0.08), (WOOD, WOOD_L, "c_7c593a")[i], fwd=tuple(d)))
            for e in (-1, 1):
                p.append(bx(tuple(m + d * s * 0.5 + w * e * s * 0.43), (s * 0.14, s * 1.02, s * 0.1), WOOD_D, fwd=tuple(d)))
    for e in (-1, 1):
        p.append(bx(tuple(m + up * e * s * 0.48), (s * 1.06, s * 0.1, s * 1.06), WOOD_D, fwd=tuple(f)))
    return p


def cask(c, r, h, axis=(0, 1, 0), wood=(WOOD, WOOD_L), iron=IRON, band=None, detail=1.0):
    """A coopered barrel: staves with grooves between them, set-in lids, hoops with rivets. c is the middle of its foot."""
    a = Vector(axis).normalized()
    u = a.orthogonal().normalized()
    v = a.cross(u)
    n = by(9, 12, 16)

    def rad(t):
        return r * (1 - 0.23 * (2 * t - 1) ** 2)
    p = []
    ts = by((0, 0.5, 1), (0, 0.25, 0.75, 1), (0, 0.2, 0.4, 0.6, 0.8, 1))

    def pt(ang, q, t):
        return c + a * (h * t) + (u * math.cos(ang) + v * math.sin(ang)) * q
    def turned(prof, material):
        """A band or lid turned on the same facets as the staves, so nothing pokes through on the coarser levels."""
        bm = bmesh.new()
        rows = [[bm.verts.new(B(pt(i / n * math.tau, q, t / h))) for i in range(n)] for t, q in prof]
        for lo, hi in zip(rows, rows[1:]):
            for i in range(n):
                bm.faces.new((lo[i], lo[(i + 1) % n], hi[(i + 1) % n], hi[i]))
        for f in bm.faces:
            f.normal_update()
            m = f.calc_center_median() - B(c)
            up = B(a)
            flat = abs(f.normal.dot(up)) > 0.8
            m = up * (m.dot(up) - h / 2) if flat else m - up * m.dot(up)
            if f.normal.dot(m) < 0:
                f.normal_flip()
        me = bpy.data.meshes.new("turned")
        bm.to_mesh(me)
        bm.free()
        o = bpy.data.objects.new("turned", me)
        bpy.context.collection.objects.link(o)
        return _finish_prim(o, material)
    for g in range(2 if not LOW else 1):
        bm = bmesh.new()
        for i in range(n):
            if not LOW and i % 2 != g:
                continue
            a0, a1 = i / n * math.tau, (i + 1) / n * math.tau
            gap = 0.0 if LOW else 0.16 * (a1 - a0)
            rows = []
            for t in ts:
                q = rad(t)
                rows.append([bm.verts.new(B(pt(x, y, t))) for x, y in (((a0, q), (a1, q)) if LOW else ((a0, q * 0.955), (a0 + gap, q), (a1 - gap, q), (a1, q * 0.955)))])
            for lo, hi in zip(rows, rows[1:]):
                for k in range(len(lo) - 1):
                    bm.faces.new((lo[k], lo[k + 1], hi[k + 1], hi[k]))
        bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=0.0005)
        for f in bm.faces:                      # outwards
            d = f.calc_center_median() - B(c)
            d -= B(a) * d.dot(B(a))
            if f.normal.dot(d) < 0:
                f.normal_flip()
        me = bpy.data.meshes.new("staves")
        bm.to_mesh(me)
        bm.free()
        o = bpy.data.objects.new("staves", me)
        bpy.context.collection.objects.link(o)
        p.append(_finish_prim(o, wood[g]))
    for t, s in ((0, -1), (1, 1)):              # chime and set-in lid
        q, e = rad(t), c + a * h * t
        d = a * s
        end = h * t
        p.append(turned([(end, q * 0.99), (end, q * 0.86), (end - s * 0.05 * h, q * 0.84), (end - s * 0.05 * h, 0.001)] if not LOW else [(end, q), (end, 0.001)], wood[1]))
        if not LOW and detail >= 1:
            p.append(bx(tuple(e - d * 0.035 * h), (q * 1.6, 0.05 * h, q * 0.3), wood[0], up=tuple(d), fwd=tuple(u)))
    for t in (0.07, 0.22, 0.78, 0.93):
        w = 0.05
        q = max(rad(t - w / 2), rad(t + w / 2)) + r * 0.035
        e0, e1 = h * (t - w / 2), h * (t + w / 2)
        p.append(turned([(e0, q * 0.94), (e0, q), (e1, q), (e1, q * 0.94)], iron))
        if not LOW:
            for k in range(by(0, 1, 2)):
                x = t * 9 + k * math.pi
                p.append(stud(tuple(pt(x, q - 0.002, t)), tuple(u * math.cos(x) + v * math.sin(x)), r * 0.05, iron, 5))
    if band:
        prof = [(h * (0.5 + y), rad(0.5 + y) + r * 0.025) for y in (-0.12, 0, 0.12)]
        p.append(turned([(prof[0][0], prof[0][1] * 0.94)] + prof + [(prof[-1][0], prof[-1][1] * 0.94)], band))
    return p


def barrel():
    """1 m tall round its middle: slots wood, woodLight, iron, band are filled in by BarrelModel.cs."""
    p = cask(Vector((0, -0.5, 0)), 0.36, 1.0, wood=("wood", "woodLight"), iron="iron", band="band")
    if not LOW:
        p.append(lathe((0, 0, 0.36), (0, 0, 1), [(-0.02, 0.055), (0.035, 0.05), (0.045, 0.03)], "woodLight", 8))   # bung
    return piece("Barrel", p, 35)


W, H, D = 1.6, 1.1, 1.2         # LootCrate.CrateW, CrateH, CrateD
HINGE = Vector((0, H / 2, D / 2))


def loot_crate():
    """The loot crate, whole, without its lid, and the lid alone (round its hinge)."""
    boards = ("c_77593a", "c_64482f", "c_94794f", "c_6d5034")
    batten, iron, gold = "c_4b3320", IRON, "g_ffcc40"

    def body(hollow):
        r = random.Random(11)
        p = []
        if not hollow:
            p.append(bx((0, 0, 0), (W - 0.12, H - 0.12, D - 0.12), "c_17110d"))
        n = 4
        ih = H - 0.12
        for s in (-1, 1):
            for i in range(n):              # long and short sides
                y = -ih / 2 + (i + 0.5) * ih / n
                p.append(bx((r.uniform(-0.01, 0.01), y, s * (D / 2 - 0.035)), (W - 0.1, ih / n - 0.022, 0.07), boards[r.randrange(4)], up=(r.uniform(-0.012, 0.012), 1, 0), ch=0.014))
                p.append(bx((s * (W / 2 - 0.035), y, r.uniform(-0.01, 0.01)), (0.07, ih / n - 0.022, D - 0.12), boards[r.randrange(4)], ch=0.014))
        for i in range(4):
            p.append(bx((0, -H / 2 + 0.05, -D / 2 + (i + 0.5) * D / 4), (W - 0.08, 0.08, D / 4 - 0.02), boards[i], ch=0.012))
        for sx in (-1, 1):
            for sz in (-1, 1):              # corner posts, with iron angles and rivets
                p.append(bx((sx * (W / 2 - 0.05), -0.02, sz * (D / 2 - 0.05)), (0.17, H - 0.02, 0.17), batten, ch=0.022))
                for y in (-H / 2 + 0.14,) if LOW else (-H / 2 + 0.14, H / 2 - 0.2):
                    p.append(bx((sx * (W / 2 - 0.04), y, sz * (D / 2 - 0.04)), (0.19, 0.17, 0.19), iron, ch=0.012))
                    p.append(stud((sx * (W / 2 - 0.05), y, sz * (D / 2 + 0.055)), (0, 0, sz), 0.03, "c_8b8d95", 6) if not LOW and not MID else None)
                    p.append(stud((sx * (W / 2 + 0.055), y, sz * (D / 2 - 0.05)), (sx, 0, 0), 0.03, "c_8b8d95", 6) if not LOW and not MID else None)
            p.append(bx((sx * (W / 2 + 0.015), -H / 2 + 0.07, 0), (0.09, 0.14, D - 0.3), batten))
            if not LOW:                     # rope handles through iron eyes
                for sz in (-1, 1):
                    p.append(ring((sx * (W / 2 + 0.05), 0.16, sz * 0.2), (0, 0, 1), 0.05, 0.018, iron, 8, 4))
                p.append(sweep(through([(sx * (W / 2 + 0.05), 0.16, -0.2), (sx * (W / 2 + 0.1), 0.02, -0.15), (sx * (W / 2 + 0.12), -0.05, 0), (sx * (W / 2 + 0.1), 0.02, 0.15), (sx * (W / 2 + 0.05), 0.16, 0.2)], 8), [0.032] * 9, "c_c2a36c", 6))
        for s in (-1, 1):
            p.append(bx((0, -H / 2 + 0.07, s * (D / 2 + 0.015)), (W - 0.3, 0.14, 0.09), batten))
            if s:                           # a brace across, and a gilt coin
                a, b = Vector((-W / 2 + 0.17, -H / 2 + 0.17, 0)), Vector((W / 2 - 0.17, H / 2 - 0.15, 0))
                d = (b - a).normalized()
                m = (a + b) / 2
                p.append(bx((m.x, m.y, s * (D / 2 + 0.012)), (0.12, (b - a).length, 0.06), batten, up=tuple(d), ch=0.012))
                p.append(lathe((0, m.y, s * (D / 2 + 0.03)), (0, 0, s), [(0, 0.19), (0.035, 0.185), (0.04, 0.15), (0.028, 0.14), (0.028, 0.001)], "c_c9962e", by(16, 16, 20), cap=False))
        return p

    def lid(o0):
        r = random.Random(12)
        p = []
        y = H / 2
        for i in range(5):
            z = -D / 2 + (i + 0.5) * D / 5
            p.append(bx((r.uniform(-0.012, 0.012), y + 0.0, z), (W + 0.04, 0.075, D / 5 - 0.016), boards[r.randrange(4)], ch=0.014))
        for x in (-W / 2 + 0.16, W / 2 - 0.16):
            p.append(bx((x, y + 0.055, 0), (0.15, 0.06, D + 0.06), batten, ch=0.014))
            if not LOW:
                for z in (-D / 2 + 0.1, 0.0, D / 2 - 0.1):
                    p.append(stud((x, y + 0.085, z), (0, 1, 0), 0.03, "c_8b8d95", 6) if not MID else None)
        # The golden plate that shows a crate from far away: a compass star on a raised disc.
        p.append(bx((0, y + 0.045, 0), (0.86, 0.03, 0.66), iron, ch=0.01))
        p.append(bx((0, y + 0.058, 0), (0.78, 0.03, 0.58), gold, ch=0.01))
        if not LOW:
            bm = bmesh.new()
            pts = [(math.sin(k * math.pi / 8) * q, math.cos(k * math.pi / 8) * q) for k, q in ((k, 0.26 if k % 4 == 0 else 0.18 if k % 2 == 0 else 0.075) for k in range(16))]
            rim = [bm.verts.new(B((x, y + 0.074, z))) for x, z in pts]
            hub = bm.verts.new(B((0, y + 0.115, 0)))
            for k in range(16):
                bm.faces.new((rim[k], rim[(k + 1) % 16], hub))
            p.append(_new("star", bm, "c_7a4d12"))
        for x in (-0.45, 0.45):             # hinge straps at the back edge
            p.append(bx((x, y + 0.05, D / 2 - 0.16), (0.09, 0.035, 0.36), iron, ch=0.008))
            p.append(rod((x - 0.07, y + 0.02, D / 2 + 0.035), (x + 0.07, y + 0.02, D / 2 + 0.035), 0.035, 0.035, iron, 8))
        for q in p:
            if q is not None:
                q.location = q.location - B(o0)
        return p
    piece("LootCrate", body(False) + lid(Vector()), 32)
    piece("LootCrateBody", body(True), 32)
    piece("LootCrateLid", lid(HINGE), 32)


def ground_cover():
    """Grass, flowers, pebbles and shells strewn over the forest islands on Medium and High."""
    r = random.Random(3)
    p = []
    for i in range(3):
        p += tuft((r.uniform(-0.5, 0.5), 0, r.uniform(-0.5, 0.5)), r.uniform(0.6, 0.95), i, (GRASS_L, GRASS_D), by(3, 4, 5))
    piece("GrassTuft", p, 40)
    p = tuft((0, 0, 0), 0.6, 9, (GRASS_L, GRASS_D), 4)
    for i in range(5):
        s = Vector((r.uniform(-0.7, 0.7), 0.5, r.uniform(-0.7, 0.7)))
        p.append(lathe(tuple(s), (r.uniform(-0.3, 0.3), 1, r.uniform(-0.3, 0.3)), [(-0.55, 0.02), (0.0, 0.03), (0.09, 0.19), (0.05, 0.05)], ("c_f4d14a", "c_f2f0ea", "c_e0668f")[i % 3], 5))
    piece("Flowers", p, 40)
    p = []
    for i in range(4):
        q, s = Vector((r.uniform(-0.8, 0.8), 0.05, r.uniform(-0.8, 0.8))), r.uniform(0.15, 0.42)
        p.append(tint(chunk([q + Vector([r.gauss(0, 1) for _ in range(3)]).normalized() * s * r.uniform(0.75, 1.1) for _ in range(9)], STONE, 0.0, 16), [(STONE_L, lambda c, m: m.y > 0.5)]))
    piece("Pebbles", p, 28)
    bm = bmesh.new()
    star = [bm.verts.new(B(Vector((math.cos(k * math.pi / 5) * (0.5 if k % 2 == 0 else 0.2), 0.03, math.sin(k * math.pi / 5) * (0.5 if k % 2 == 0 else 0.2))))) for k in range(10)]
    hub = bm.verts.new(B((0, 0.17, 0)))
    for k in range(10):
        bm.faces.new((star[k], star[(k + 1) % 10], hub))
    piece("Shells", [_new("star", bm, "c_e2703a"), egg((0.9, 0.06, 0.3), (0.45, 0.24, 0.36), "c_f2ddc9", seg=8, rings=5), egg((-0.4, 0.05, 0.9), (0.3, 0.2, 0.36), "c_e8b9a8", seg=8, rings=5)], 40)


# ---------------------------------------------------------------- all of it

BUILD = {
    "rocks": lambda: [rock("Rock" + n, k + 1) for k, n in enumerate("ABC")],
    "islands": lambda: [island("Island" + n, 4 + k, h) for k, (n, h) in enumerate((("A", 1.0), ("B", 1.3), ("C", 0.7)))],
    "palms": lambda: [palm("PalmA", 1.4, 9.0, 7), palm("PalmB", 2.6, 8.0, 8)],
    "trees": lambda: [
        tree("TreeA", 1, [((0, 5.2, 0), (4.6, 4.0, 4.6)), ((1.7, 4.3, 0.6), (3.0, 2.5, 3.0)), ((-1.5, 4.5, -0.9), (2.9, 2.5, 2.9)), ((0.2, 4.2, -1.7), (2.6, 2.2, 2.6))], GREENS[0]),
        tree("TreeB", 2, [((0.2, 5.6, 0), (3.8, 4.4, 3.8)), ((-1.3, 4.2, 0.7), (2.8, 2.4, 2.8)), ((1.3, 4.0, -0.6), (2.5, 2.2, 2.5))], GREENS[1]),
        tree("TreeC", 3, [((0, 4.7, 0), (5.2, 3.0, 5.2)), ((2.0, 4.0, -0.4), (2.9, 2.0, 2.9)), ((-1.9, 4.1, 0.6), (3.0, 2.1, 3.0)), ((0.1, 5.7, 0.3), (2.8, 2.2, 2.8))], GREENS[2])],
    "pines": lambda: [pine("PineA", 4, by(3, 4, 5), 8.4), pine("PineB", 5, by(3, 3, 4), 7.2)],
    "bushes": lambda: [bush("Bush", 9), bush("BushB", 10, "c_e8608a"), bush("BushC", 11, "c_f3d04c")],
    "cover": ground_cover,
    "wreck": shipwreck,
    "barrel": barrel,
    "crate": loot_crate,
}


def build():
    for f in BUILD.values():
        f()
