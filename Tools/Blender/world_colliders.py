"""
The solid shapes of the rocks, round islands and the shipwreck (Resources/WorldKit/WorldColliders.fbx).
They never change with the model quality, so every player hits the same rock whatever their settings; the models
in world_kit.py are carved to fit them.

Run headless:
  blender --background --factory-startup --python Tools/Blender/world_colliders.py -- <out.fbx>
"""
import math
import os
import random
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from kit_common import *  # noqa: E402,F401,F403
from kit_common import B, _activate  # noqa: E402
from mathutils import noise  # noqa: E402


def n3(x, y, z, seed):
    """Smooth noise in about -1..1."""
    return noise.noise(Vector((x + seed * 17.3, y + seed * 5.1, z - seed * 11.7)))


def deco_rand(seed):
    r = random.Random(seed)
    return r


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
    return piece(name, parts, 1.0)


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
    return piece(name, [o], 32.0)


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


if __name__ == "__main__":
    reset()
    for k, n in enumerate("ABC"):
        rock("Rock" + n, k + 1)
    for k, (n, hill) in enumerate((("A", 1.0), ("B", 1.3), ("C", 0.7))):
        island("Island" + n, 4 + k, hill)
    shipwreck()
    export(out_path("WorldColliders.fbx"))
