"""
Builds the world kit (rocks, islands, palms, lighthouse, fort pieces) and exports one FBX.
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
from kit_common import B, PIECES  # noqa: E402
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


def fort_wall(name, gate=False):
    """24 long (x), 8 tall (y -4..4), outer face toward +z."""
    p = []
    bottom = [(-12.05, -4, -1.7), (12.05, -4, -1.7), (12.05, -4, 1.7), (-12.05, -4, 1.7)]
    top = [(-12.05, 4, -1.3), (12.05, 4, -1.3), (12.05, 4, 1.3), (-12.05, 4, 1.3)]
    p.append(hexa(bottom, top, "stone", bevel=0.08))
    p.append(obox((0, -3.2, 0), (24.2, 0.8, 3.7), "stoneDark", bevel=0.05))
    p.append(obox((0, 1.2, 0), (24.15, 0.35, 3.0), "stoneDark", bevel=0.03))
    p.append(obox((0, 4.1, 0), (24.1, 0.25, 2.8), "stoneDark"))
    for k in range(11):
        x = -11 + k * 2.2
        p.append(obox((x, 4.8, 1.0), (1.2, 1.3, 0.7), "stone", bevel=0.06))
    for x in (-8.0, -3.0, 3.0, 8.0):
        if gate and abs(x) < 4:
            continue
        p.append(obox((x, 2.4, 1.36), (0.35, 1.3, 0.1), "dark"))
    if gate:
        p.append(obox((0, -1.6, 1.55), (4.0, 4.4, 0.3), "stoneDark", bevel=0.05))
        p.append(obox((0, -1.8, 1.72), (3.0, 4.0, 0.1), "dark"))
        for s in (-0.75, 0.75):
            p.append(obox((s, -1.9, 1.78), (1.4, 3.6, 0.12), "wood", bevel=0.03))
        for y in (-3.0, -1.0):
            p.append(obox((0, y, 1.85), (2.9, 0.18, 0.06), "iron"))
    return piece(name, p, 25.0)


def fort_bastion():
    """Round gun tower: y -5..5 like the old cylinder; gun deck floor at y 5.2."""
    p = []
    p.append(rod((0, -5, 0), (0, 4.3, 0), 3.95, 3.55, "stone", 16))
    p.append(rod((0, -5, 0), (0, -4.0, 0), 4.15, 4.05, "stoneDark", 16))
    p.append(rod((0, 4.3, 0), (0, 5.2, 0), 3.6, 3.95, "stoneDark", 16))
    p.append(rod((0, 5.2, 0), (0, 5.4, 0), 3.95, 3.95, "stoneDark", 16))
    merlons(p, 3.7, 5.4, 1.1, 8, 1.3, 0.5, "stone")
    for k in range(4):
        a = k / 4 * math.tau + math.pi / 4
        p.append(obox((math.cos(a) * 3.62, 1.0, math.sin(a) * 3.62), (0.35, 1.2, 0.1), "dark", fwd=(math.cos(a), 0, math.sin(a))))
    return piece("FortBastion", p, 30.0)


def fort_keep():
    """Central keep, origin at its base: walls to 18, parapet to 20, turret roof to 27."""
    p = []
    p.append(rod((0, 0, 0), (0, 17.0, 0), 6.3, 5.8, "stone", 20))
    p.append(rod((0, 0, 0), (0, 1.2, 0), 6.6, 6.5, "stoneDark", 20))
    for y in (6.0, 11.5):
        p.append(rod((0, y, 0), (0, y + 0.4, 0), 6.25 - 0.5 * y / 17, 6.2 - 0.5 * y / 17, "stoneDark", 20))
    p.append(rod((0, 17.0, 0), (0, 18.2, 0), 5.85, 6.6, "stoneDark", 20))
    merlons(p, 6.3, 18.2, 1.4, 12, 1.6, 0.6, "stone")
    for k in range(5):
        a = k / 5 * math.tau + 0.3
        for y in (8.5, 14.0):
            rr = 6.3 - 0.5 * y / 17
            p.append(obox((math.cos(a) * rr, y, math.sin(a) * rr), (0.6, 1.4, 0.25), "glow", fwd=(math.cos(a), 0, math.sin(a))))
    p.append(obox((0, 1.6, 6.3), (2.2, 3.2, 0.4), "wood", bevel=0.05))
    p.append(rod((0, 18.2, 0), (0, 22.5, 0), 2.2, 2.0, "stone", 12))
    p.append(rod((0, 22.5, 0), (0, 27.0, 0), 2.8, 0.15, "roof", 12))
    return piece("FortKeep", p, 30.0)


for build in (
    lambda: rock("RockA", 1), lambda: rock("RockB", 2), lambda: rock("RockC", 3),
    lambda: island("IslandA", 4, 1.0), lambda: island("IslandB", 5, 1.3), lambda: island("IslandC", 6, 0.7),
    lambda: palm("PalmA", 1.4, 9.0, 7), lambda: palm("PalmB", 2.6, 8.0, 8), lambda: bush("Bush", 9),
    lighthouse, lambda: fort_wall("FortWall"), lambda: fort_wall("FortGate", True), fort_bastion, fort_keep,
):
    build()

export(OUT)
