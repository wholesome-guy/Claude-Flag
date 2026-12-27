"""
Builds the world kit (rocks, islands, palms, lighthouse, naval battery, pirate bay) and exports one FBX.
Pieces are written in Unity coordinates; WorldProps.cs places them and maps the material
slots (rock, sand, grass, stone, roof...) to real materials.

Run headless:
  blender --background --factory-startup --python Tools/Blender/world_kit.py -- <out.fbx>
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit_common import *  # noqa: E402,F401,F403
from kit_common import B, PIECES, _activate, _finish_prim  # noqa: E402
from mathutils import noise  # noqa: E402

OUT = out_path("WorldKit.fbx")
reset()


def n3(x, y, z, seed):
    """Smooth noise in about -1..1."""
    return noise.noise(Vector((x + seed * 17.3, y + seed * 5.1, z - seed * 11.7)))


def paint(obj, pick):
    """Assign each face a material slot by name: pick(center_unity, normal_unity) -> slot."""
    names = []
    me = obj.data
    for poly in me.polygons:
        c, n = poly.center, poly.normal
        cu = (-c.x, c.z, -c.y)
        nu = (-n.x, n.z, -n.y)
        name = pick(cu, nu)
        if name not in names:
            names.append(name)
    me.materials.clear()
    for nm in names:
        me.materials.append(mat(nm))
    for poly in me.polygons:
        c, n = poly.center, poly.normal
        poly.material_index = names.index(pick((-c.x, c.z, -c.y), (-n.x, n.z, -n.y)))


def deco_rand(seed):
    r = random.Random(seed)
    return r


# ---------------------------------------------------------------- rocks
# Unit rock: about 1 across, from y = -0.45 (under water) to y = 0.75. Scaled by size in Unity.


def boulder(center, radius, height, seed, sub=2):
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=sub, radius=1.0)
    o = bpy.context.object
    for v in o.data.vertices:
        d = v.co.normalized()
        f = 1.0 + 0.28 * n3(d.x * 1.7, d.y * 1.7, d.z * 1.7, seed) + 0.08 * n3(d.x * 5, d.y * 5, d.z * 5, seed + 3)
        p = d * f
        u = (-p.x * radius, p.z * height, -p.y * radius)
        if u[1] < -0.45:
            u = (u[0] * 0.8, -0.45, u[2] * 0.8)
        v.co = B((u[0] + center[0], u[1] + center[1], u[2] + center[2]))
    return o


def rock(name, seed):
    r = deco_rand(seed)
    parts = [boulder((0, 0.15, 0), 0.5, 0.6, seed)]
    for k in range(r.randint(1, 2)):
        a = r.uniform(0, math.tau)
        rad = r.uniform(0.2, 0.3)
        parts.append(boulder((math.cos(a) * 0.38, -0.05 + rad * 0.3, math.sin(a) * 0.38), rad, rad * r.uniform(0.9, 1.4), seed + 10 + k, 1))
    o = piece(name, parts, 1.0)

    def pick(c, nrm):
        if nrm[1] > 0.62 and n3(c[0] * 4, c[1] * 4, c[2] * 4, seed) > 0.15:
            return "moss"
        if nrm[1] > 0.45:
            return "rockLight"
        return "rock"
    paint(o, pick)
    return o


# ---------------------------------------------------------------- islands
# Unit island: radius 1 across x/z (scaled by the island radius), heights in metres.


def island(name, seed, hill=1.0):
    segs, rings = 48, 14
    profile = [  # (radius fraction, height m)
        (1.06, -3.5), (1.0, -1.2), (0.93, 0.3), (0.86, 1.4), (0.8, 2.2), (0.76, 3.4), (0.7, 4.2),
        (0.6, 4.9), (0.5, 5.6), (0.4, 6.2), (0.3, 6.8), (0.2, 7.2), (0.1, 7.5), (0.0, 7.6),
    ]
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    grid = []
    for k, (rf, h) in enumerate(profile):
        row = []
        n = 1 if rf == 0.0 else segs
        for i in range(n):
            th = i / segs * math.tau
            shore = 0.86 + 0.14 * (0.5 + 0.5 * n3(math.cos(th) * 1.3, math.sin(th) * 1.3, 0.0, seed))
            r = rf * shore
            x, z = math.cos(th) * r, math.sin(th) * r
            y = h
            if h > 3.0:  # rolling hills on the grass
                y += hill * 1.8 * n3(x * 2.2, z * 2.2, 1.0, seed + 1) * min(1.0, (h - 3.0) / 2.0)
            row.append(bm.verts.new(B((x, y, z))))
        grid.append(row)
    for k in range(len(grid) - 1):
        a, b = grid[k], grid[k + 1]
        for i in range(segs):
            j = (i + 1) % segs
            if len(b) == 1:
                bm.faces.new((a[i], a[j], b[0]))
            else:
                bm.faces.new((a[i], a[j], b[j], b[i]))
    bm.faces.new(list(reversed(grid[0])))  # closed bottom, so the collider is solid
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(mat("sand"))
    o = piece(name, [o], 32.0)

    def pick(c, nrm):
        if c[1] < 2.4:
            return "sand"
        # Unity stretches x/z by the island radius (~45 m), so judge slopes on the stretched shape.
        sx, sy, sz = nrm[0] / 45.0, nrm[1], nrm[2] / 45.0
        if sy / math.sqrt(sx * sx + sy * sy + sz * sz) < 0.8:
            return "rockLight"
        return "grass" if n3(c[0] * 3, c[2] * 3, 2.0, seed) > -0.25 else "grassDark"
    paint(o, pick)
    return o


# ---------------------------------------------------------------- plants


def leaf(base, angle, length, droop, width, material):
    """A drooping, V-folded palm frond starting at base and heading out at angle."""
    me = bpy.data.meshes.new("leaf")
    bm = bmesh.new()
    steps = 6
    dx, dz = math.cos(angle), math.sin(angle)
    left, mid, right = [], [], []
    for s in range(steps + 1):
        t = s / steps
        out = length * t
        y = base[1] + length * 0.25 * t - droop * t * t
        w = width * (math.sin(math.pi * min(1.0, t * 1.1)) * 0.9 + 0.1) * (1 - t * 0.6)
        cx, cz = base[0] + dx * out, base[2] + dz * out
        px, pz = -dz, dx
        mid.append(bm.verts.new(B((cx, y + 0.12, cz))))
        left.append(bm.verts.new(B((cx + px * w, y - 0.1 * w, cz + pz * w))))
        right.append(bm.verts.new(B((cx - px * w, y - 0.1 * w, cz - pz * w))))
    for s in range(steps):
        bm.faces.new((left[s], left[s + 1], mid[s + 1], mid[s]))
        bm.faces.new((mid[s], mid[s + 1], right[s + 1], right[s]))
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new("leaf", me)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(mat(material))
    return o


def palm(name, bend, height, seed):
    r = deco_rand(seed)
    p = []
    pts = []
    for i in range(8):
        t = i / 7
        pts.append((bend * t * t, height * t, 0.0))
    for i in range(7):
        r0 = 0.42 - 0.2 * (i / 7)
        p.append(rod(pts[i], pts[i + 1], r0, r0 * 0.82, "bark", 8))
        p.append(ring(pts[i + 1], (0, 1, 0), r0 * 0.85, 0.06, "barkDark", 10, 4))
    top = pts[-1]
    for k in range(8):
        a = k / 8 * math.tau + r.uniform(-0.2, 0.2)
        p.append(leaf(top, a, r.uniform(3.6, 4.6), r.uniform(1.8, 2.8), 0.75, "leaf" if k % 2 else "leafDark"))
    for k in range(3):
        a = k / 3 * math.tau
        p.append(ellip((top[0] + math.cos(a) * 0.32, top[1] - 0.35, top[2] + math.sin(a) * 0.32), (0.2, 0.22, 0.2), "barkDark", 8, 5))
    return piece(name, p, 50.0)


def bush(name, seed):
    r = deco_rand(seed)
    p = []
    for k in range(5):
        a = r.uniform(0, math.tau)
        d = r.uniform(0.0, 0.8)
        rad = r.uniform(0.7, 1.1)
        bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=1, radius=1.0)
        o = bpy.context.object
        o.scale = (rad, rad, rad * 0.75)
        o.location = B((math.cos(a) * d, rad * 0.5, math.sin(a) * d))
        o.data.materials.append(mat("leaf" if k % 2 else "leafDark"))
        p.append(o)
    return piece(name, p, 1.0)


# ---------------------------------------------------------------- buildings


def merlons(p, radius, y0, h, count, w, depth, material, gaps=True):
    for k in range(count):
        a = k / count * math.tau
        c = (math.cos(a) * radius, y0 + h * 0.5, math.sin(a) * radius)
        p.append(obox(c, (w, h, depth), material, fwd=(math.cos(a), 0, math.sin(a)), bevel=0.04))


def lighthouse():
    """Origin at the base; lamp at about y = 22."""
    p = []
    bands = [(0, 5, "white"), (5, 8, "red"), (8, 13, "white"), (13, 16, "red"), (16, 19.5, "white")]
    for y0, y1, m in bands:
        r0 = 3.0 - 0.8 * (y0 / 19.5)
        r1 = 3.0 - 0.8 * (y1 / 19.5)
        p.append(rod((0, y0, 0), (0, y1, 0), r0, r1, m, 16))
    p.append(rod((0, 19.5, 0), (0, 20.1, 0), 3.0, 3.0, "stoneDark", 16))
    for k in range(16):
        a = k / 16 * math.tau
        p.append(rod((math.cos(a) * 2.85, 20.1, math.sin(a) * 2.85), (math.cos(a) * 2.85, 21.1, math.sin(a) * 2.85), 0.06, 0.06, "iron", 4))
    p.append(ring((0, 21.1, 0), (0, 1, 0), 2.85, 0.07, "iron", 24, 4))
    p.append(rod((0, 20.1, 0), (0, 23.0, 0), 1.6, 1.6, "glow", 8))
    for k in range(8):
        a = k / 8 * math.tau + math.pi / 8
        p.append(rod((math.cos(a) * 1.62, 20.1, math.sin(a) * 1.62), (math.cos(a) * 1.62, 23.0, math.sin(a) * 1.62), 0.08, 0.08, "iron", 4))
    p.append(rod((0, 23.0, 0), (0, 25.0, 0), 2.1, 0.2, "red", 8))
    p.append(ellip((0, 25.3, 0), (0.35, 0.35, 0.35), "iron", 8, 5))
    p.append(obox((0, 1.4, 2.95), (1.4, 2.8, 0.3), "dark"))
    for y in (9.5, 15.0):
        p.append(obox((0, y, 2.62 - 0.8 * (y / 19.5) + 0.35), (0.6, 1.1, 0.2), "dark"))
    return piece("Lighthouse", p, 30.0)


# ---------------------------------------------------------------- naval battery (the fort island)
# Low, thick, sloping walls built to take cannon fire: no towers, no battlements, guns everywhere.


def gun_barrel(p, x, y, z, s=1.0):
    """A gun run out toward +z; (x, y, z) is where it leaves the wall."""
    p.append(rod((x, y, z - 1.2 * s), (x, y, z + 1.0 * s), 0.34 * s, 0.26 * s, "iron", 12))
    p.append(rod((x, y, z + 0.9 * s), (x, y, z + 1.2 * s), 0.29 * s, 0.33 * s, "iron", 12))
    p.append(rod((x, y, z + 1.195 * s), (x, y, z + 1.21 * s), 0.19 * s, 0.19 * s, "dark", 10))


def shot_pile(p, x, y, z, r=0.24):
    for lvl, n in enumerate((3, 2, 1)):
        for i in range(n):
            for j in range(n):
                o = (n - 1) * 0.5
                p.append(ellip((x + (i - o) * 2 * r, y + r + lvl * r * 1.42, z + (j - o) * 2 * r), (r, r, r), "iron", 8, 6))


def battery_wall(name, gate=False):
    """A 24 m curtain wall, base at y = 0, wall walk at 5.6, outer face toward +z, guns run out of casemates."""
    p = []
    p.append(hexa([(-12.2, -3, -2.6), (12.2, -3, -2.6), (12.2, -3, 3.4), (-12.2, -3, 3.4)],
                  [(-12.2, 5.4, -2.2), (12.2, 5.4, -2.2), (12.2, 5.4, 1.9), (-12.2, 5.4, 1.9)], "stone", bevel=0.06))
    p.append(hexa([(-12.2, -3, 3.2), (12.2, -3, 3.2), (12.2, -3, 4.1), (-12.2, -3, 4.1)],
                  [(-12.2, 1.1, 2.6), (12.2, 1.1, 2.6), (12.2, 1.1, 3.1), (-12.2, 1.1, 3.1)], "stoneDark", bevel=0.05))
    p.append(obox((0, 5.5, -0.1), (24.4, 0.3, 4.5), "stoneDark", bevel=0.04))
    # A thick sloping parapet with splayed gaps, not merlons.
    for x0, x1 in ((-12.2, -8.4), (-6.8, -0.8), (0.8, 6.8), (8.4, 12.2)):
        p.append(hexa([(x0, 5.6, 0.4), (x1, 5.6, 0.4), (x1, 5.6, 2.0), (x0, 5.6, 2.0)],
                      [(x0 + 0.15, 6.7, 0.5), (x1 - 0.15, 6.7, 0.5), (x1 - 0.15, 6.35, 1.6), (x0 + 0.15, 6.35, 1.6)], "stone", bevel=0.05))
    for x in (-7.6, 0.0, 7.6):
        if gate and x == 0.0:
            continue
        # Casemate: a dark opening with a stone frame and a gun run out of it.
        z = 2.45
        p.append(obox((x, 2.9, z), (2.2, 1.7, 0.7), "dark"))
        p.append(obox((x, 3.95, z + 0.12), (2.9, 0.42, 0.8), "stoneDark", bevel=0.04))
        p.append(obox((x, 1.92, z + 0.3), (2.9, 0.36, 0.9), "stoneDark", bevel=0.04))
        for s in (-1, 1):
            p.append(obox((x + s * 1.28, 2.95, z + 0.16), (0.4, 1.8, 0.8), "stoneDark", bevel=0.04))
        gun_barrel(p, x, 2.75, z + 0.7, 1.15)
    for x in (-3.8, 3.8):  # buttresses
        p.append(hexa([(x - 0.8, -3, 2.8), (x + 0.8, -3, 2.8), (x + 0.8, -3, 4.5), (x - 0.8, -3, 4.5)],
                      [(x - 0.6, 5.2, 1.6), (x + 0.6, 5.2, 1.6), (x + 0.6, 5.2, 2.3), (x - 0.6, 5.2, 2.3)], "stoneDark", bevel=0.05))
    if gate:
        p.append(obox((0, 1.7, 3.0), (5.2, 5.2, 1.5), "stoneDark", bevel=0.08))
        p.append(obox((0, 1.3, 3.75), (3.6, 4.0, 0.12), "dark"))
        for s in (-1, 1):
            p.append(obox((s * 0.88, 1.2, 3.85), (1.68, 3.8, 0.16), "wood", bevel=0.03))
            for y in (0.0, 1.3, 2.6):
                p.append(obox((s * 0.88, y, 3.95), (1.68, 0.18, 0.08), "iron"))
        p.append(obox((0, 4.75, 3.4), (4.0, 0.7, 0.8), "stone", bevel=0.05))
        for s in (-1, 1):  # an anchor plate and lanterns either side
            p.append(obox((s * 2.2, 3.2, 3.95), (0.34, 0.5, 0.34), "glow"))
            p.append(obox((s * 2.2, 3.52, 3.95), (0.44, 0.1, 0.44), "iron"))
        p.append(ring((0, 4.95, 3.86), (0, 0, 1), 0.2, 0.05, "iron", 12, 5))
        p.append(rod((0, 4.2, 3.86), (0, 4.8, 3.86), 0.06, 0.06, "iron", 6))
    return piece(name, p, 25.0)


def battery_bastion():
    """An arrowhead gun platform, base y = 0, deck at 6.6; its point faces +z. The gun stands over a low parapet."""
    p = []
    out = [(0, 6.6), (5.2, 1.6), (4.0, -3.8), (-4.0, -3.8), (-5.2, 1.6)]

    def ringpts(k, y):
        return [(x * k, y, z * k) for x, z in out]

    def slab(k0, y0, k1, y1, m):
        me = bpy.data.meshes.new("slab")
        bm = bmesh.new()
        lo = [bm.verts.new(B(q)) for q in ringpts(k0, y0)]
        hi = [bm.verts.new(B(q)) for q in ringpts(k1, y1)]
        bm.faces.new(lo)
        bm.faces.new(hi)
        for i in range(5):
            j = (i + 1) % 5
            bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
        bm.to_mesh(me)
        bm.free()
        o = bpy.data.objects.new("slab", me)
        bpy.context.collection.objects.link(o)
        return _finish_prim(o, m)
    p.append(slab(1.28, -3, 1.0, 6.2, "stone"))
    p.append(slab(1.36, -3, 1.22, 0.9, "stoneDark"))
    p.append(slab(1.05, 6.1, 1.05, 6.6, "stoneDark"))
    # Low parapet along the four outer sides; the gun fires over it.
    for i, j in ((0, 1), (1, 2), (3, 4), (4, 0)):
        a, b = Vector(out[i]), Vector(out[j])
        m = (a + b) * 0.5 * 0.94
        d = (b - a).normalized()
        n = Vector((d[1], -d[0]))
        if n.dot(m) < 0:
            n = -n
        p.append(obox((m[0], 6.95, m[1]), ((b - a).length * 0.93, 0.75, 0.9), "stone", fwd=(n[0], 0, n[1]), bevel=0.06))
    # A gun poking from each flank, below the deck.
    for s in (-1, 1):
        a, b = Vector((0, 6.6)), Vector((s * 5.2, 1.6))
        m = (a + b) * 0.5 * 1.08
        d = (b - a).normalized()
        n = Vector((d[1] * -s, d[0] * s))
        if n.dot(m) < 0:
            n = -n
        p.append(obox((m[0], 3.2, m[1]), (1.8, 1.4, 0.5), "dark", fwd=(n[0], 0, n[1])))
        p.append(obox((m[0], 4.05, m[1]), (2.4, 0.35, 0.8), "stoneDark", fwd=(n[0], 0, n[1]), bevel=0.04))
        q = m + n * 0.2
        p.append(rod((q[0], 3.1, q[1]), (q[0] + n[0] * 1.3, 3.1, q[1] + n[1] * 1.3), 0.34, 0.3, "iron", 12))
        p.append(rod((q[0] + n[0] * 1.29, 3.1, q[1] + n[1] * 1.29), (q[0] + n[0] * 1.31, 3.1, q[1] + n[1] * 1.31), 0.19, 0.19, "dark", 10))
    shot_pile(p, -2.4, 6.6, -2.4)
    p.append(rod((2.5, 6.6, -2.5), (2.5, 7.6, -2.5), 0.4, 0.4, "wood", 12))
    p.append(rod((2.5, 6.8, -2.5), (2.5, 6.9, -2.5), 0.43, 0.43, "iron", 12))
    p.append(rod((2.5, 7.3, -2.5), (2.5, 7.4, -2.5), 0.43, 0.43, "iron", 12))
    return piece("BatteryBastion", p, 25.0)


def battery_keep():
    """The blockhouse: a squat gun house (deck at 9.5) with a signal mast like a ship's (top at 27)."""
    p = []

    def tier(h0, h1, w0, w1, m, bv=0.08):
        p.append(hexa([(-w0, h0, -w0), (w0, h0, -w0), (w0, h0, w0), (-w0, h0, w0)],
                      [(-w1, h1, -w1), (w1, h1, -w1), (w1, h1, w1), (-w1, h1, w1)], m, bevel=bv))
    tier(-2, 9.0, 6.9, 5.7, "stone")
    tier(-2, 1.6, 7.3, 6.9, "stoneDark")
    tier(9.0, 9.5, 6.2, 6.2, "stoneDark", 0.04)
    for s in (-1, 1):
        for ax in (0, 1):
            for t in (-1, 1):  # corner parapet blocks with wide gun gaps between
                c = (s * 5.7, 10.0, t * 4.1) if ax else (t * 4.1, 10.0, s * 5.7)
                p.append(obox(c, (1.0, 1.1, 3.6) if ax else (3.6, 1.1, 1.0), "stone", bevel=0.06))
    for k in range(4):
        a = k * math.pi / 2
        f = (math.sin(a), 0, math.cos(a))
        r = (math.cos(a), 0, -math.sin(a))
        for x in (-2.6, 2.6):  # two gun ports a side
            c = (f[0] * 6.12 + r[0] * x, 5.6, f[2] * 6.12 + r[2] * x)
            p.append(obox(c, (1.7, 1.3, 0.5), "dark", fwd=f))
            p.append(obox((c[0], 6.45, c[2]), (2.3, 0.32, 0.8), "stoneDark", fwd=f, bevel=0.03))
            p.append(rod((c[0], 5.5, c[2]), (c[0] + f[0] * 1.35, 5.5, c[2] + f[2] * 1.35), 0.32, 0.27, "iron", 12))
            p.append(rod((c[0] + f[0] * 1.34, 5.5, c[2] + f[2] * 1.34), (c[0] + f[0] * 1.36, 5.5, c[2] + f[2] * 1.36), 0.17, 0.17, "dark", 10))
        # A gun on the roof in each gap.
        o = (f[0] * 4.7, 10.25, f[2] * 4.7)
        p.append(rod((o[0] - f[0] * 0.9, o[1], o[2] - f[2] * 0.9), (o[0] + f[0] * 1.9, o[1], o[2] + f[2] * 1.9), 0.34, 0.26, "iron", 12))
        p.append(obox((o[0] - f[0] * 0.1, 9.8, o[2] - f[2] * 0.1), (0.8, 0.6, 1.6), "wood", fwd=f, bevel=0.03))
    p.append(obox((0, 1.4, 6.85), (2.2, 3.2, 0.5), "stoneDark", bevel=0.05))
    p.append(obox((0, 1.2, 7.1), (1.6, 2.7, 0.2), "wood", bevel=0.03))
    # Signal mast with a yard, stays and a crow's nest.
    p.append(rod((0, 9.5, 0), (0, 27, 0), 0.38, 0.16, "bark", 10))
    p.append(rod((-4.2, 20.5, 0.3), (4.2, 20.5, 0.3), 0.15, 0.15, "bark", 8))
    p.append(rod((0, 16.6, 0), (0, 17.1, 0), 1.1, 1.35, "wood", 12))
    p.append(tube((0, 17.1, 0), 1.35, 0.9, 0.1, "wood", 12))
    for s in (-1, 1):
        for t in (-1, 1):
            p.append(rod((0.1 * s, 19.5, 0.1 * t), (5.2 * s, 9.6, 5.2 * t), 0.05, 0.05, "dark", 5))
    for s in (-1, 1):  # strings of signal flags from the yard ends
        for i in range(4):
            y = 19.7 - i * 1.55
            p.append(obox((s * (4.0 - i * 0.12), y, 0.3), (1.15, 1.0, 0.06), ("red", "white", "blue", "yellow")[(i + (s > 0)) % 4]))
        p.append(rod((s * 4.1, 20.5, 0.3), (s * 3.5, 9.8, 0.3), 0.035, 0.035, "dark", 4))
    return piece("BatteryKeep", p, 25.0)


def gable(p, w, d, y0, h, rise, wall, roof, over=0.6, ridge_x=True, post="barkDark"):
    """A timber-framed house body: ridge along x (or z), front toward +z."""
    p.append(obox((0, y0 + h * 0.5, 0), (w, h, d), wall, bevel=0.03))
    a, b = (w, d) if ridge_x else (d, w)
    fw = (0, 0, 1) if ridge_x else (1, 0, 0)

    def pt(u, y, v):  # u along the ridge, v across it
        return (u, y, v) if ridge_x else (v, y, u)
    top = y0 + h
    p.append(hexa([pt(-a / 2, top, -b / 2), pt(a / 2, top, -b / 2), pt(a / 2, top, b / 2), pt(-a / 2, top, b / 2)],
                  [pt(-a / 2, top + rise, -0.04), pt(a / 2, top + rise, -0.04), pt(a / 2, top + rise, 0.04), pt(-a / 2, top + rise, 0.04)], wall))
    sl = math.hypot(b / 2, rise)
    for s in (-1, 1):
        along = Vector((0, -rise, s * b / 2)).normalized()
        n = Vector((0, b / 2, s * rise)).normalized()
        L = sl + over
        c = Vector((0, top + rise, 0)) + along * (L * 0.5) + n * 0.14
        if ridge_x:
            p.append(obox((0, c[1], c[2]), (a + over * 2, 0.26, L), roof, up=tuple(n), fwd=tuple(along), bevel=0.03))
        else:
            p.append(obox((c[2], c[1], 0), (a + over * 2, 0.26, L), roof, up=(n[2], n[1], 0), fwd=(along[2], along[1], 0), bevel=0.03))
    p.append(obox(pt(0, top + rise + 0.22, 0), (a + over * 2 + 0.1, 0.24, 0.5) if ridge_x else (0.5, 0.24, a + over * 2 + 0.1), post, bevel=0.03))
    for sx in (-1, 1):
        for sz in (-1, 1):
            p.append(obox((sx * w / 2, y0 + h / 2, sz * d / 2), (0.3, h, 0.3), post))
    for sz in (-1, 1):
        p.append(obox((0, top - 0.1, sz * d / 2), (w, 0.26, 0.2), post))
        p.append(obox((0, y0 + 0.13, sz * d / 2), (w, 0.26, 0.2), post))


def window(p, x, y, z, w=1.0, h=1.1, side=None):
    if side:
        f, sz = (side, 0, 0), 0
        p.append(obox((x, y, z), (w, h, 0.14), "glow", fwd=f))
        for t in (-1, 1):
            p.append(obox((x + side * 0.04, y, z + t * (w / 2 + 0.05)), (0.14, h + 0.2, 0.2), "barkDark", fwd=f))
        return
    p.append(obox((x, y, z), (w, h, 0.14), "glow"))
    p.append(obox((x, y, z + 0.06), (0.09, h, 0.1), "barkDark"))
    p.append(obox((x, y, z + 0.06), (w, 0.09, 0.1), "barkDark"))
    for t in (-1, 1):
        p.append(obox((x + t * (w / 2 + 0.24), y, z + 0.05), (0.42, h + 0.1, 0.1), "wood", bevel=0.02))
    p.append(obox((x, y - h / 2 - 0.1, z + 0.12), (w + 0.3, 0.14, 0.3), "barkDark"))


def door(p, x, y, z, w=1.5, h=2.5):
    p.append(obox((x, y + h / 2, z), (w + 0.4, h + 0.25, 0.16), "barkDark"))
    p.append(obox((x, y + h / 2, z + 0.07), (w, h, 0.14), "wood", bevel=0.02))
    for t in (0.25, 0.75):
        p.append(obox((x, y + h * t, z + 0.16), (w, 0.12, 0.06), "iron"))


def lantern(p, x, y, z):
    p.append(obox((x, y, z), (0.3, 0.42, 0.3), "glow"))
    p.append(obox((x, y + 0.27, z), (0.42, 0.1, 0.42), "iron"))
    p.append(obox((x, y - 0.25, z), (0.36, 0.08, 0.36), "iron"))


def barrel(p, x, y, z, r=0.42, h=1.1):
    p.append(rod((x, y, z), (x, y + h * 0.5, z), r * 0.84, r, "wood", 12))
    p.append(rod((x, y + h * 0.5, z), (x, y + h, z), r, r * 0.84, "wood", 12))
    for t in (0.18, 0.8):
        p.append(rod((x, y + h * t, z), (x, y + h * t + 0.08, z), r * 0.97, r * 0.97, "iron", 12))


def crate(p, x, y, z, s=1.0, yaw=0.0):
    f = (math.sin(yaw), 0, math.cos(yaw))
    p.append(obox((x, y + s / 2, z), (s, s, s), "bark", fwd=f, bevel=0.02))
    for t in (0.08, 0.92):
        p.append(obox((x, y + s * t, z), (s * 1.06, s * 0.14, s * 1.06), "barkDark", fwd=f))


def skull(p, c, s, m="white"):
    x, y, z = c
    p.append(ellip((x, y + 0.1 * s, z), (0.5 * s, 0.48 * s, 0.16 * s), m, 14, 8))
    p.append(obox((x, y - 0.38 * s, z), (0.5 * s, 0.36 * s, 0.2 * s), m, bevel=0.04 * s))
    for t in (-1, 1):
        p.append(ellip((x + t * 0.19 * s, y + 0.06 * s, z + 0.13 * s), (0.13 * s, 0.15 * s, 0.08 * s), "dark", 10, 6))
        p.append(rod((x - 0.75 * s * t, y - 0.7 * s, z - 0.05 * s), (x + 0.75 * s * t, y + 0.0 * s - 0.1 * s, z - 0.05 * s), 0.08 * s, 0.08 * s, m, 8))


def bay_tavern():
    """The tavern: two storeys, the upper one jutting over a porch; base y = 0, front +z, 13 x 9 m."""
    p = []
    p.append(obox((0, -0.6, 0), (12.6, 1.6, 8.6), "stoneDark", bevel=0.05))
    parts = []
    gable(parts, 12, 8, 0.2, 3.4, 0.02, "stone", "barkDark", over=0.0)
    p += parts
    up = []
    gable(up, 13, 9.4, 3.7, 3.2, 3.8, "plaster", "roof", over=0.7)
    p += up
    for x in (-4.2, -1.5, 1.5, 4.2):  # half-timber framing
        p.append(obox((x, 5.3, 4.74), (0.24, 3.2, 0.14), "barkDark"))
    for x in (-5.4, 5.4):
        p.append(obox((x, 5.3, 4.74), (0.22, 3.6, 0.13), "barkDark", up=(0.42 * (1 if x < 0 else -1), 0.9, 0)))
    for x in (-3.0, 0.0, 3.0):
        window(p, x, 5.4, 4.76, 1.1, 1.3)
    for x in (-4.0, 4.0):
        window(p, x, 2.0, 4.06, 1.5, 1.3)
    door(p, 0, 0.2, 4.06, 2.0, 2.8)
    # Porch: posts under the jut and steps.
    for x in (-6.0, -2.2, 2.2, 6.0):
        p.append(obox((x, 1.9, 5.7), (0.3, 3.6, 0.3), "barkDark"))
    p.append(obox((0, 3.75, 5.1), (13.2, 0.25, 1.9), "wood", bevel=0.03))
    p.append(obox((0, 0.05, 5.2), (13.0, 0.3, 2.4), "wood", bevel=0.03))
    p.append(obox((0, 4.75, 6.0), (13.2, 0.14, 0.14), "bark"))
    for i in range(14):
        p.append(obox((-6.5 + i, 4.3, 6.0), (0.12, 0.9, 0.12), "bark"))
    for x in (-2.2, 2.2):
        lantern(p, x, 3.1, 5.95)
    # Dormer, chimney and the skull over the balcony.
    p.append(obox((-4.4, 9.4, -1.6), (1.3, 4.6, 1.3), "stoneDark", bevel=0.05))
    p.append(obox((-4.4, 11.8, -1.6), (1.6, 0.35, 1.6), "stone", bevel=0.04))
    p.append(obox((0, 8.6, 2.9), (2.2, 2.2, 2.0), "plaster"))
    for s in (-1, 1):
        p.append(obox((s * 0.75, 10.05, 3.0), (1.9, 0.2, 2.5), "roof", up=(s * 0.6, 0.8, 0)))
    window(p, 0, 8.6, 3.93, 1.0, 1.0)
    skull(p, (0, 7.35, 4.95), 0.95)
    # Hanging sign: a foaming mug.
    p.append(obox((6.9, 5.2, 4.9), (2.2, 0.16, 0.16), "iron"))
    p.append(obox((7.2, 4.1, 4.9), (1.5, 1.6, 0.16), "wood", bevel=0.03))
    for z in (4.99, 4.81):
        p.append(obox((7.15, 3.95, z), (0.62, 0.85, 0.06), "yellow"))
        p.append(obox((7.15, 4.45, z), (0.76, 0.26, 0.07), "white", bevel=0.02))
        p.append(ring((7.55, 3.95, z), (0, 0, 1), 0.22, 0.05, "yellow", 12, 5))
    for x in (6.8, 7.6):
        p.append(rod((x, 4.9, 4.9), (x, 5.2, 4.9), 0.03, 0.03, "iron", 5))
    barrel(p, -5.0, 0.2, 5.4)
    barrel(p, -4.1, 0.2, 5.5)
    barrel(p, 5.1, 0.2, 5.4)
    for s in (-1, 1):
        window(p, s * 6.52, 5.4, 0.5, 1.2, 1.3, side=s)
    return piece("BayTavern", p, 25.0)


def bay_shop(name, roof, a1, sign):
    """A market shop with a striped awning over an open counter; front +z, 7 x 6 m."""
    p = []
    p.append(obox((0, -0.6, 0), (7.4, 1.5, 6.4), "stoneDark", bevel=0.04))
    body = []
    gable(body, 7, 6, 0.1, 3.6, 2.8, "plaster" if sign != "anchor" else "bark", roof, over=0.6, ridge_x=False)
    p += body
    door(p, 2.2, 0.1, 3.05, 1.3, 2.4)
    p.append(obox((-1.1, 1.85, 3.02), (3.6, 1.7, 0.16), "dark"))
    p.append(obox((-1.1, 0.95, 3.5), (3.9, 0.18, 1.1), "wood", bevel=0.02))
    p.append(obox((-1.1, 0.5, 3.4), (3.6, 0.9, 0.7), "barkDark"))
    # Goods on the counter.
    for i, m in enumerate(("red", "yellow", "leaf", "yellow", "red")):
        p.append(ellip((-2.5 + i * 0.7, 1.22, 3.55), (0.26, 0.2, 0.26), m, 8, 5))
    # Awning in stripes on two poles.
    n = 7
    for i in range(n):
        x = -3.0 + (i + 0.5) * 3.9 / n
        p.append(obox((x, 2.95, 4.05), (3.9 / n + 0.01, 0.1, 2.2), a1 if i % 2 == 0 else "white", up=(0, 0.94, 0.34), fwd=(0, -0.34, 0.94)))
        p.append(obox((x, 2.42, 5.08), (3.9 / n + 0.01, 0.42, 0.07), a1 if i % 2 == 0 else "white"))
    for x in (-3.0, 0.9):
        p.append(rod((x, 0.0, 5.0), (x, 2.6, 5.0), 0.08, 0.08, "bark", 6))
    window(p, 0, 4.9, 3.06, 1.0, 1.0)
    # Sign over the gable.
    if sign == "anchor":
        z = 3.5
        p.append(rod((2.2, 3.0, z), (2.2, 4.5, z), 0.09, 0.09, "iron", 8))
        p.append(ring((2.2, 4.68, z), (0, 0, 1), 0.18, 0.05, "iron", 12, 5))
        p.append(rod((1.75, 4.2, z), (2.65, 4.2, z), 0.07, 0.07, "iron", 8))
        for s in (-1, 1):
            p.append(rod((2.2, 3.0, z), (2.2 + s * 0.62, 3.35, z), 0.09, 0.05, "iron", 8))
    else:
        p.append(obox((2.2, 3.4, 3.35), (1.7, 0.9, 0.14), "wood", bevel=0.03))
        for i in range(3):
            p.append(rod((1.75 + i * 0.45, 3.4, 3.42), (1.75 + i * 0.45, 3.4, 3.47), 0.17, 0.17, "yellow", 12))
    crate(p, 3.0, 0.0, 4.4, 0.9, 0.3)
    barrel(p, -3.6, 0.0, 3.7)
    return piece(name, p, 25.0)


def bay_house():
    """A crooked little hillside house on stilts, front +z, 5.5 x 5 m; the stilts go down 4 m."""
    p = []
    for sx in (-1, 1):
        for sz in (-1, 1):
            p.append(rod((sx * 2.4, -4, sz * 2.2), (sx * 2.4, 0.2, sz * 2.2), 0.2, 0.18, "barkDark", 8))
    p.append(obox((0, 0.1, 0.5), (6.2, 0.25, 6.6), "wood", bevel=0.03))
    b = []
    gable(b, 5.2, 4.6, 0.2, 2.9, 2.5, "bark", "thatch", over=0.8)
    p += b
    door(p, -1.2, 0.2, 2.36, 1.2, 2.2)
    window(p, 1.2, 1.75, 2.38, 1.0, 1.0)
    window(p, 2.62, 1.75, 0, 1.0, 1.0, side=1)
    window(p, -2.62, 1.75, 0, 1.0, 1.0, side=-1)
    for i in range(7):
        p.append(obox((-3.0 + i, 0.7, 3.7), (0.1, 1.0, 0.1), "bark"))
    p.append(obox((0, 1.2, 3.7), (6.2, 0.12, 0.14), "bark"))
    return piece("BayHouse", p, 25.0)


def bay_quay():
    """A 24 m stretch of planked quay, 14 m deep (z -7..7), deck top at y = 0, on piles going 7 m down."""
    p = []
    for i in range(12):
        x = -11 + i * 2
        p.append(obox((x, -0.15 + 0.03 * n3(i, 0, 0, 3), 0), (1.94, 0.3, 14.0), "wood" if i % 3 else "bark", bevel=0.02))
    for z in (-5, 0, 6.4):
        p.append(obox((0, -0.5, z), (24, 0.45, 0.5), "barkDark"))
    for i in range(5):
        for z in (0.5, 6.4):
            p.append(rod((-11 + i * 5.5, -7, z), (-11 + i * 5.5, 0.0 if z < 6 else 0.95, z), 0.34, 0.3, "barkDark", 9))
    p.append(obox((0, 0.12, 6.75), (24, 0.24, 0.3), "barkDark"))
    return piece("BayQuay", p, 25.0)


def bay_pier():
    """A 10 m length of pier along z (-5..5), 5 m wide, deck top at y = 0."""
    p = []
    for i in range(10):
        p.append(obox((0.05 * n3(i, 1, 0, 5), -0.13, -4.5 + i), (5.0, 0.26, 0.95), "wood" if i % 4 else "bark", bevel=0.02))
    for x in (-2.1, 2.1):
        p.append(obox((x, -0.45, 0), (0.35, 0.4, 10), "barkDark"))
        for z in (-3.6, 3.6):
            p.append(rod((x * 1.12, -7, z), (x * 1.12, 0.9, z), 0.3, 0.27, "barkDark", 9))
            p.append(ring((x * 1.12, 0.45, z), (0, 1, 0), 0.32, 0.07, "thatch", 12, 5))
    return piece("BayPier", p, 25.0)


def bay_crane():
    """A wooden harbour crane lifting a netted crate; the arm reaches toward +z."""
    p = []
    p.append(obox((0, 0.25, 0), (2.6, 0.5, 2.6), "barkDark", bevel=0.04))
    p.append(rod((0, 0.4, 0), (0, 7.4, 0), 0.34, 0.26, "bark", 10))
    p.append(rod((0, 5.0, -0.9), (0, 8.6, 6.4), 0.24, 0.17, "bark", 9))
    p.append(rod((0, 3.0, 0), (0, 7.0, 3.1), 0.14, 0.14, "bark", 8))
    p.append(rod((0, 7.3, 0), (0, 8.5, 6.2), 0.05, 0.05, "dark", 5))
    p.append(rod((0, 8.5, 6.3), (0, 4.5, 6.3), 0.05, 0.05, "dark", 5))
    p.append(rod((-0.9, 1.6, 0), (0.9, 1.6, 0), 0.4, 0.4, "wood", 12))
    p.append(ring((1.05, 1.6, 0), (1, 0, 0), 0.75, 0.06, "iron", 16, 5))
    for k in range(3):
        a = k * math.pi / 3
        p.append(rod((1.05, 1.6 - 0.75 * math.cos(a), -0.75 * math.sin(a)), (1.05, 1.6 + 0.75 * math.cos(a), 0.75 * math.sin(a)), 0.04, 0.04, "iron", 5))
    crate(p, 0, 3.0, 6.3, 1.3, 0.4)
    for s in (-1, 1):
        for t in (-1, 1):
            p.append(rod((s * 0.7, 4.3, 6.3 + t * 0.7), (0, 5.0, 6.3), 0.03, 0.03, "dark", 4))
    return piece("BayCrane", p, 25.0)


def bay_cargo():
    """A heap of landed plunder: crates, barrels, sacks and an open chest."""
    p = []
    crate(p, 0, 0, 0, 1.2, 0.1)
    crate(p, 1.35, 0, 0.1, 1.1, -0.15)
    crate(p, 0.6, 1.2, 0, 1.0, 0.5)
    barrel(p, -1.2, 0, 0.3)
    barrel(p, -1.3, 0, -0.65)
    barrel(p, 2.4, 0, -0.3)
    for i, (x, z) in enumerate(((-0.5, 1.2), (0.3, 1.35), (-0.1, 1.9))):
        p.append(ellip((x, 0.28, z), (0.48, 0.32, 0.38), "cloth", 10, 6))
    p.append(obox((1.7, 0.3, 1.4), (1.2, 0.6, 0.8), "barkDark", bevel=0.03))
    p.append(ellip((1.7, 0.62, 1.4), (0.5, 0.2, 0.3), "yellow", 10, 6))
    p.append(obox((1.7, 0.95, 0.95), (1.2, 0.7, 0.14), "barkDark", up=(0, 0.95, -0.3), fwd=(0, 0.3, 0.95), bevel=0.03))
    return piece("BayCargo", p, 25.0)


def bay_lamp():
    p = []
    p.append(rod((0, 0, 0), (0, 3.6, 0), 0.13, 0.1, "barkDark", 8))
    p.append(rod((0, 3.5, 0), (0, 3.5, 0.8), 0.06, 0.06, "iron", 6))
    lantern(p, 0, 3.05, 0.75)
    return piece("BayLamp", p, 25.0)


def bay_boat():
    """A rowing boat, 5 m, keel at y = -0.4, bow +z."""
    me = bpy.data.meshes.new("boat")
    bm = bmesh.new()
    st = [(-2.5, 0.62, 0.62), (-1.6, 0.92, 0.5), (0, 1.05, 0.46), (1.5, 0.8, 0.54), (2.5, 0.07, 0.8)]
    rows = []
    for z, w, top in st:
        rows.append([bm.verts.new(B(q)) for q in ((-w, top, z), (-w * 0.75, 0.0, z * 0.97), (0, -0.4, z * 0.9), (w * 0.75, 0.0, z * 0.97), (w, top, z),
                                                   (w * 0.84, top, z * 0.96), (w * 0.6, 0.05, z * 0.9), (-w * 0.6, 0.05, z * 0.9), (-w * 0.84, top, z * 0.96))])
    for a, b in zip(rows, rows[1:]):
        for i in range(9):
            j = (i + 1) % 9
            bm.faces.new((a[i], a[j], b[j], b[i]))
    bm.faces.new(rows[0])
    bm.faces.new(rows[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new("boat", me)
    bpy.context.collection.objects.link(o)
    _finish_prim(o, "wood")
    p = [o]
    for z in (-1.3, 0.2):
        p.append(obox((0, 0.36, z), (1.7, 0.1, 0.4), "bark"))
    for s in (-1, 1):
        p.append(rod((s * 0.4, 0.5, -1.6), (s * 0.55, 0.62, 2.0), 0.05, 0.05, "bark", 6))
    return piece("BayBoat", p, 25.0)


# ---------------------------------------------------------------- horizon island
# Unit radius AND unit height: Unity scales it to a big mountain (radius ~400, height ~150).


def far_island(name, seed):
    segs = 56
    profile = [(1.04, -0.05), (1.0, 0.0), (0.95, 0.03), (0.9, 0.08), (0.8, 0.22), (0.7, 0.36), (0.6, 0.5),
               (0.5, 0.62), (0.4, 0.74), (0.3, 0.84), (0.2, 0.92), (0.1, 0.97), (0.0, 1.0)]
    me = bpy.data.meshes.new(name)
    bm = bmesh.new()
    grid = []
    for rf, h in profile:
        row = []
        n = 1 if rf == 0.0 else segs
        for i in range(n):
            th = i / segs * math.tau
            shore = 0.8 + 0.2 * (0.5 + 0.5 * n3(math.cos(th) * 1.6, math.sin(th) * 1.6, 0.0, seed))
            r = rf * shore
            x, z = math.cos(th) * r, math.sin(th) * r
            # Ridged peaks: a main summit plus a couple of craggy shoulders.
            ridge = 1.0 - abs(n3(x * 2.6, z * 2.6, 3.0, seed + 2))
            y = h * (0.55 + 0.6 * ridge * ridge) if h > 0.05 else h
            row.append(bm.verts.new(B((x, y, z))))
        grid.append(row)
    for k in range(len(grid) - 1):
        a, b = grid[k], grid[k + 1]
        for i in range(segs):
            j = (i + 1) % segs
            if len(b) == 1:
                bm.faces.new((a[i], a[j], b[0]))
            else:
                bm.faces.new((a[i], a[j], b[j], b[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    o.data.materials.append(mat("rock"))
    o = piece(name, [o], 1.0)

    def pick(c, nrm):
        if c[1] < 0.04:
            return "sand"
        sx, sy, sz = nrm[0] / 400.0, nrm[1] / 150.0, nrm[2] / 400.0
        up = sy / math.sqrt(sx * sx + sy * sy + sz * sz)
        if up > 0.82 and c[1] < 0.75:
            return "grass" if n3(c[0] * 5, c[2] * 5, 4.0, seed) > -0.2 else "grassDark"
        return "rockLight" if up > 0.55 else "rock"
    paint(o, pick)
    return o


# ---------------------------------------------------------------- shipwreck
# About 30 m long, origin at the waterline, bow up out of the water (+z), stern sunk.


def shipwreck():
    p = []
    # Broken hull: a lofted half-ship tilted up, the stern end ragged.
    me = bpy.data.meshes.new("wreckhull")
    bm = bmesh.new()
    rings = []
    for k in range(9):
        zn = k / 8  # 0 = broken end, 1 = bow
        z = -12 + 26 * zn
        hw = 4.2 * (1 - zn ** 2.6) + 0.15
        row = []
        for j in range(7):
            t = j / 6  # 0 = gunwale, 1 = keel
            th = t * math.pi / 2
            x = hw * math.cos(th) ** 0.6
            y = 2.2 - 5.0 * math.sin(th) ** 1.4 + (0.9 * zn * zn)
            if k == 0:  # jagged broken edge
                y += (0.9 if j % 2 else -0.4)
            row.append((x, y, z))
        rings.append(row)
    vl = [[bm.verts.new(B(pt)) for pt in row] for row in rings]
    vr = [[bm.verts.new(B((-pt[0], pt[1], pt[2]))) for pt in row] for row in rings]
    for k in range(8):
        for j in range(6):
            bm.faces.new((vl[k][j], vl[k + 1][j], vl[k + 1][j + 1], vl[k][j + 1]))
            bm.faces.new((vr[k][j], vr[k][j + 1], vr[k + 1][j + 1], vr[k + 1][j]))
    bm.to_mesh(me)
    bm.free()
    hull = bpy.data.objects.new("wreckhull", me)
    bpy.context.collection.objects.link(hull)
    hull.data.materials.append(mat("hull"))
    _activate(hull)
    sol = hull.modifiers.new("solid", "SOLIDIFY")
    sol.thickness = 0.35
    bpy.ops.object.modifier_apply(modifier=sol.name)
    p.append(hull)
    # Ribs showing at the broken end.
    for k in range(4):
        z = -11.5 + k * 1.3
        for s in (-1, 1):
            p.append(rod((s * 3.6, 2.6 - k * 0.2, z), (s * 2.6, -1.5, z), 0.16, 0.12, "wood", 6))
    # Deck planks, some missing.
    for k in range(12):
        if k in (2, 5, 6, 9):
            continue
        z = -9 + k * 1.9
        w = 3.6 * (1 - ((z + 12) / 26) ** 2.6) + 0.2
        p.append(obox((0, 1.8 + 0.9 * ((z + 12) / 26) ** 2, z), (w * 1.9, 0.12, 1.6), "wood", up=(0, 0.996, -0.08)))
    # Snapped mast with a scrap of sail.
    p.append(rod((0, 1.6, 3.0), (0.8, 9.5, 2.0), 0.4, 0.32, "wood", 8))
    p.append(rod((0.8, 9.5, 2.0), (1.0, 10.4, 1.9), 0.32, 0.05, "wood", 6))
    p.append(rod((-3.2, 7.0, 2.3), (3.6, 7.6, 2.3), 0.18, 0.18, "wood", 6))
    sail = [(-3.0, 7.0), (2.6, 7.4), (1.6, 4.2), (0.4, 5.2), (-0.6, 3.6), (-2.2, 4.8)]
    me = bpy.data.meshes.new("rag")
    bm = bmesh.new()
    vs = [bm.verts.new(B((x, y, 2.45 + 0.25 * math.sin(x)))) for x, y in sail]
    bm.faces.new(vs)
    bm.to_mesh(me)
    bm.free()
    rag = bpy.data.objects.new("rag", me)
    bpy.context.collection.objects.link(rag)
    rag.data.materials.append(mat("cloth"))
    p.append(rag)
    # Barrels and a crate in the water nearby, and barnacles.
    p.append(rod((5.5, -0.4, -4.0), (5.5, 0.8, -4.0), 0.55, 0.55, "wood", 10))
    p.append(ring((5.5, 0.1, -4.0), (0, 1, 0), 0.57, 0.05, "iron", 12, 4))
    p.append(rod((-6.0, -0.3, 6.0), (-5.4, 0.5, 6.6), 0.5, 0.5, "wood", 10))
    p.append(obox((4.0, 0.0, 9.0), (1.4, 1.2, 1.4), "wood", up=(0.2, 0.98, 0.0), bevel=0.05))
    for k in range(10):
        a = k * 2.4
        p.append(ellip((3.9 * math.cos(a * 0.3) * 0.9, -0.6 + 0.3 * math.sin(a), -6 + k * 1.6), (0.35, 0.25, 0.35), "moss", 6, 4))
    o = piece("Shipwreck", p, 30.0)
    # Tilt: bow up, broken stern sinking.
    o.rotation_mode = "XYZ"
    o.rotation_euler = (math.radians(-14), 0, math.radians(8))
    _activate(o)
    bpy.ops.object.transform_apply(location=False, rotation=True, scale=False)
    return o


# ---------------------------------------------------------------- sea life
# Body and tail are separate pieces; the tail's origin is the joint, so Unity can beat it.


def whale():
    p = []
    # Chunky cartoon whale, about 15 m: big rounded head, tapering to the tail stock (z = -5).
    p.append(ellip((0, 0, 2.0), (2.3, 2.0, 4.8), "whale", 16, 10))
    p.append(ellip((0, -0.4, 4.6), (2.0, 1.7, 2.6), "whale", 16, 10))
    p.append(rod((0, 0.1, -1.5), (0, 0.25, -5.0), 1.7, 0.6, "whale", 14))
    # Pale throat grooves along the belly.
    p.append(ellip((0, -1.25, 3.0), (1.6, 0.8, 3.8), "whaleBelly", 14, 8))
    for x in (-0.7, -0.25, 0.25, 0.7):
        p.append(rod((x, -1.95, 5.6), (x * 1.1, -1.6, 0.8), 0.06, 0.05, "whale", 5))
    for s in (-1, 1):
        p.append(ellip((s * 1.55, 0.35, 5.0), (0.2, 0.22, 0.2), "dark", 8, 5))
        p.append(ellip((s * 1.6, 0.45, 5.05), (0.09, 0.1, 0.09), "whaleBelly", 6, 4))
        # Long pectoral flippers.
        fl = obox((s * 2.9, -1.1, 2.2), (3.2, 0.25, 1.1), "whale", up=(s * 0.3, 0.95, 0.0), fwd=(0.0, 0.0, 1.0))
        p.append(fl)
    p.append(obox((0, 1.6, -1.8), (0.25, 0.8, 1.2), "whale", up=(0, 0.8, -0.6), fwd=(0, 0.6, 0.8)))  # dorsal hump
    p.append(ellip((0, 1.75, 4.2), (0.25, 0.1, 0.4), "dark", 8, 4))  # blowhole
    body = piece("WhaleBody", p, 40.0)

    t = []
    t.append(rod((0, 0, 0), (0, 0, -2.4), 0.6, 0.3, "whale", 12))
    flukes = [(0.0, -1.8), (2.6, -3.4), (3.2, -4.4), (1.6, -3.9), (0.0, -3.2), (-1.6, -3.9), (-3.2, -4.4), (-2.6, -3.4)]
    me = bpy.data.meshes.new("fluke")
    bm = bmesh.new()
    top = [bm.verts.new(B((x, 0.12, z))) for x, z in flukes]
    bot = [bm.verts.new(B((x, -0.12, z))) for x, z in flukes]
    bm.faces.new(top)
    bm.faces.new(list(reversed(bot)))
    for i in range(len(flukes)):
        j = (i + 1) % len(flukes)
        bm.faces.new((top[i], top[j], bot[j], bot[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    fo = bpy.data.objects.new("fluke", me)
    bpy.context.collection.objects.link(fo)
    fo.data.materials.append(mat("whale"))
    t.append(fo)
    tail = piece("WhaleTail", t, 40.0)
    return body, tail


def dolphin():
    p = []
    # About 2.6 m, tail joint at z = -1.0.
    p.append(ellip((0, 0, 0.1), (0.38, 0.42, 1.15), "dolphin", 14, 9))
    p.append(ellip((0, -0.12, 0.2), (0.3, 0.26, 0.95), "dolphinBelly", 12, 7))
    p.append(rod((0, 0.02, 1.05), (0, -0.05, 1.55), 0.16, 0.08, "dolphin", 10))   # beak
    p.append(ellip((0, 0.12, 0.95), (0.3, 0.3, 0.35), "dolphin", 12, 7))          # melon
    p.append(rod((0, 0.05, -0.6), (0, 0.08, -1.05), 0.22, 0.12, "dolphin", 10))
    p.append(obox((0, 0.5, -0.1), (0.06, 0.5, 0.42), "dolphin", up=(0, 0.75, -0.66), fwd=(0, 0.66, 0.75)))  # dorsal fin
    for s in (-1, 1):
        p.append(ellip((s * 0.24, 0.12, 0.95), (0.05, 0.06, 0.05), "dark", 6, 4))
        p.append(obox((s * 0.42, -0.25, 0.45), (0.42, 0.05, 0.2), "dolphin", up=(s * 0.4, 0.9, 0.0)))
    body = piece("DolphinBody", p, 40.0)
    t = []
    t.append(rod((0, 0, 0), (0, 0, -0.35), 0.12, 0.08, "dolphin", 8))
    fl = [(0.0, -0.25), (0.42, -0.5), (0.5, -0.66), (0.2, -0.58), (0.0, -0.5), (-0.2, -0.58), (-0.5, -0.66), (-0.42, -0.5)]
    me = bpy.data.meshes.new("dfluke")
    bm = bmesh.new()
    top = [bm.verts.new(B((x, 0.03, z))) for x, z in fl]
    bot = [bm.verts.new(B((x, -0.03, z))) for x, z in fl]
    bm.faces.new(top)
    bm.faces.new(list(reversed(bot)))
    for i in range(len(fl)):
        j = (i + 1) % len(fl)
        bm.faces.new((top[i], top[j], bot[j], bot[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    fo = bpy.data.objects.new("dfluke", me)
    bpy.context.collection.objects.link(fo)
    fo.data.materials.append(mat("dolphin"))
    t.append(fo)
    tail = piece("DolphinTail", t, 40.0)
    return body, tail


for build in (
    lambda: rock("RockA", 1), lambda: rock("RockB", 2), lambda: rock("RockC", 3),
    lambda: island("IslandA", 4, 1.0), lambda: island("IslandB", 5, 1.3), lambda: island("IslandC", 6, 0.7),
    lambda: palm("PalmA", 1.4, 9.0, 7), lambda: palm("PalmB", 2.6, 8.0, 8), lambda: bush("Bush", 9),
    lighthouse, lambda: battery_wall("BatteryWall"), lambda: battery_wall("BatteryGate", True), battery_bastion, battery_keep,
    bay_tavern, lambda: bay_shop("BayShopA", "thatch", "red", "coins"), lambda: bay_shop("BayShopB", "slate", "blue", "anchor"),
    bay_house, bay_quay, bay_pier, bay_crane, bay_cargo, bay_lamp, bay_boat,
    lambda: far_island("IslandFarA", 21), lambda: far_island("IslandFarB", 22), lambda: far_island("IslandFarC", 23),
    shipwreck, whale, dolphin,
):
    build()

export(OUT)
