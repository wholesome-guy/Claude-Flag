"""
Builds the ship part kit (cannons, gunports, castles, rigging pieces, figurehead, captain...)
and exports it as one FBX for Unity. Every piece is written in Unity coordinates
(x right, y up, z forward) and converted on the way in, so the numbers below match
the ones in ShipBuilder.cs.

Run headless:
  blender --background --factory-startup --python Tools/Blender/ship_kit.py -- <out.fbx>

Material slot names (hull, trim, deck, wood, iron, dark, glow, coat, skin, shirt) are
mapped to the ship's own colours by ShipKit.cs, so one kit serves every navy.
"""
import math
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

OUT = sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else "ShipKit.fbx"

bpy.ops.wm.read_factory_settings(use_empty=True)

# ---------------------------------------------------------------- helpers

PREVIEW = {
    "hull": (0.2, 0.12, 0.07), "trim": (0.62, 0.46, 0.2), "deck": (0.5, 0.37, 0.24),
    "wood": (0.3, 0.18, 0.1), "iron": (0.08, 0.08, 0.09), "dark": (0.03, 0.025, 0.02),
    "glow": (1.0, 0.72, 0.35), "coat": (0.12, 0.16, 0.32), "skin": (0.78, 0.58, 0.44),
    "shirt": (0.85, 0.82, 0.75),
}
MATS = {}


def mat(name):
    if name not in MATS:
        m = bpy.data.materials.new(name)
        c = PREVIEW.get(name, (0.5, 0.5, 0.5))
        m.diffuse_color = (c[0], c[1], c[2], 1.0)
        MATS[name] = m
    return MATS[name]


def B(u):
    """Unity point/vector -> Blender."""
    return Vector((-u[0], -u[2], u[1]))


def _finish_prim(obj, material):
    obj.data.materials.clear()
    obj.data.materials.append(mat(material))
    return obj


def _activate(obj):
    bpy.ops.object.select_all(action="DESELECT")
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


def rod(p0, p1, r0, r1=None, material="wood", verts=12, cap=True):
    """Tapered cylinder from p0 to p1 (Unity coords)."""
    r1 = r0 if r1 is None else r1
    a, b = B(p0), B(p1)
    d = b - a
    bpy.ops.mesh.primitive_cone_add(vertices=verts, radius1=r0, radius2=r1, depth=d.length,
                                    end_fill_type="NGON" if cap else "NOTHING")
    o = bpy.context.object
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(d.normalized())
    o.location = (a + b) * 0.5
    return _finish_prim(o, material)


def ellip(c, radii, material, seg=14, rings=8):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=seg, ring_count=rings, radius=1.0)
    o = bpy.context.object
    o.scale = (radii[0], radii[2], radii[1])
    o.location = B(c)
    return _finish_prim(o, material)


def ring(c, axis, major, minor, material, seg=20, mseg=6):
    bpy.ops.mesh.primitive_torus_add(major_segments=seg, minor_segments=mseg,
                                     major_radius=major, minor_radius=minor)
    o = bpy.context.object
    o.rotation_mode = "QUATERNION"
    o.rotation_quaternion = Vector((0, 0, 1)).rotation_difference(B(axis).normalized())
    o.location = B(c)
    return _finish_prim(o, material)


def obox(c, size, material, up=(0, 1, 0), fwd=(0, 0, 1), bevel=0.0):
    """Box with Unity size (x, y, z), oriented by Unity up/forward axes."""
    up = Vector(up).normalized()
    fwd = Vector(fwd).normalized()
    right = Vector((up[1] * fwd[2] - up[2] * fwd[1], up[2] * fwd[0] - up[0] * fwd[2], up[0] * fwd[1] - up[1] * fwd[0]))
    bpy.ops.mesh.primitive_cube_add(size=1.0)
    o = bpy.context.object
    rot = Matrix((B(right), B(fwd), B(up))).transposed()
    o.matrix_world = Matrix.Translation(B(c)) @ rot.to_4x4() @ Matrix.Diagonal((size[0], size[2], size[1], 1.0))
    _finish_prim(o, material)
    if bevel > 0:
        _activate(o)
        bpy.ops.object.transform_apply(location=False, rotation=False, scale=True)
        m = o.modifiers.new("bevel", "BEVEL")
        m.width = bevel
        m.segments = 2
        bpy.ops.object.modifier_apply(modifier=m.name)
    return o


def hexa(bottom, top, material, bevel=0.0):
    """Eight-corner solid from 4 bottom and 4 top corners (Unity coords, same winding)."""
    me = bpy.data.meshes.new("hexa")
    bm = bmesh.new()
    vs = [bm.verts.new(B(p)) for p in list(bottom) + list(top)]
    faces = [(0, 1, 2, 3), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7)]
    for f in faces:
        bm.faces.new([vs[i] for i in f])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new("hexa", me)
    bpy.context.collection.objects.link(o)
    _finish_prim(o, material)
    if bevel > 0:
        _activate(o)
        m = o.modifiers.new("bevel", "BEVEL")
        m.width = bevel
        m.segments = 2
        m.limit_method = "ANGLE"
        bpy.ops.object.modifier_apply(modifier=m.name)
    return o


def prism(points_xz, y0, y1, material, scale_top=1.0):
    """Extruded polygon (Unity XZ outline) from y0 to y1, optionally shrinking toward the top."""
    me = bpy.data.meshes.new("prism")
    bm = bmesh.new()
    lo = [bm.verts.new(B((x, y0, z))) for x, z in points_xz]
    hi = [bm.verts.new(B((x * scale_top, y1, z * scale_top))) for x, z in points_xz]
    n = len(points_xz)
    bm.faces.new(lo)
    bm.faces.new(hi)
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new("prism", me)
    bpy.context.collection.objects.link(o)
    return _finish_prim(o, material)


def tube(c, radius, height, thickness, material, verts=16):
    bpy.ops.mesh.primitive_cylinder_add(vertices=verts, radius=radius, depth=height, end_fill_type="NOTHING")
    o = bpy.context.object
    o.location = B((c[0], c[1] + height * 0.5, c[2]))
    _finish_prim(o, material)
    _activate(o)
    m = o.modifiers.new("solid", "SOLIDIFY")
    m.thickness = thickness
    bpy.ops.object.modifier_apply(modifier=m.name)
    return o


PIECES = []


def piece(name, parts, smooth_angle=40.0):
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    if len(parts) > 1:
        bpy.ops.object.join()
    o = bpy.context.object
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    o.name = name
    o.data.name = name
    try:
        bpy.ops.object.shade_smooth_by_angle(angle=math.radians(smooth_angle))
    except Exception:
        bpy.ops.object.shade_flat()
    PIECES.append(o)
    return o


# ---------------------------------------------------------------- pieces


def cannon():
    p = []
    # Barrel along +Z, axis at y = 0; muzzle tip at z = 1.36.
    p.append(rod((0, 0, -0.55), (0, 0, 0.15), 0.27, 0.25, "iron", 16))
    p.append(rod((0, 0, 0.15), (0, 0, 1.18), 0.22, 0.18, "iron", 16))
    p.append(rod((0, 0, 1.15), (0, 0, 1.36), 0.21, 0.235, "iron", 16))
    p.append(rod((0, 0, -0.62), (0, 0, -0.5), 0.3, 0.3, "iron", 16))
    p.append(rod((0, 0, 0.1), (0, 0, 0.2), 0.275, 0.275, "iron", 16))
    p.append(rod((0, 0, 1.355), (0, 0, 1.365), 0.13, 0.13, "dark", 12))
    p.append(rod((0, 0, -0.78), (0, 0, -0.6), 0.09, 0.12, "iron", 10))
    p.append(ellip((0, 0, -0.84), (0.12, 0.12, 0.12), "iron", 10, 6))
    p.append(rod((-0.34, 0, 0.1), (0.34, 0, 0.1), 0.07, 0.07, "iron", 8))
    # Carriage, bottom at y = -0.55.
    for s in (-1, 1):
        p.append(obox((s * 0.26, -0.2, -0.05), (0.1, 0.36, 1.1), "wood", bevel=0.02))
        p.append(obox((s * 0.26, -0.02, -0.35), (0.1, 0.18, 0.5), "wood", bevel=0.02))
        for z in (-0.42, 0.38):
            p.append(rod((s * 0.3, -0.37, z), (s * 0.4, -0.37, z), 0.18, 0.18, "wood", 12))
            p.append(rod((s * 0.4, -0.37, z), (s * 0.42, -0.37, z), 0.06, 0.06, "iron", 8))
    p.append(obox((0, -0.32, -0.05), (0.56, 0.08, 1.12), "wood", bevel=0.015))
    return piece("Cannon", p, 35)


def gunport():
    p = []
    # Faces +Z (outward); opening 0.72 x 0.6.
    p.append(obox((0, 0, 0), (0.72, 0.6, 0.12), "dark"))
    for y in (-0.345, 0.345):
        p.append(obox((0, y, 0.02), (0.9, 0.09, 0.16), "trim", bevel=0.015))
    for x in (-0.405, 0.405):
        p.append(obox((x, 0, 0.02), (0.09, 0.6, 0.16), "trim", bevel=0.015))
    # Lid propped open, hinged at the top edge.
    d = Vector((0, math.sin(math.radians(50)), math.cos(math.radians(50))))
    hinge = Vector((0, 0.39, 0.1))
    n = Vector((0, -d[2], d[1]))  # perpendicular, facing outward/down
    p.append(obox(tuple(hinge + d * 0.33), (0.84, 0.66, 0.06), "hull", up=tuple(d), fwd=tuple(-n), bevel=0.01))
    return piece("Gunport", p, 20)


def castle_body(top_shrink, p):
    hw_b, hw_t = 0.5, 0.5 * top_shrink
    bottom = [(-hw_b, -0.5, -0.5), (hw_b, -0.5, -0.5), (hw_b, -0.5, 0.5), (-hw_b, -0.5, 0.5)]
    top = [(-hw_t, 0.5, -0.5), (hw_t, 0.5, -0.5), (hw_t, 0.5, 0.5), (-hw_t, 0.5, 0.5)]
    p.append(hexa(bottom, top, "hull", bevel=0.012))

    def hw(y):
        return hw_b + (hw_t - hw_b) * (y + 0.5)

    return hw


def stern_castle():
    """Unit box (scaled to the castle's width, height and length). Aft face is z = -0.5."""
    p = []
    hw = castle_body(0.92, p)
    # Bands wrapping the castle.
    for y, hgt in ((0.47, 0.06), (-0.04, 0.04), (-0.46, 0.05)):
        p.append(obox((0, y, 0), (hw(y) * 2 + 0.025, hgt, 1.025), "trim", bevel=0.006))
    # Upper gallery windows with pilasters.
    for i, x in enumerate((-0.34, -0.17, 0.0, 0.17, 0.34)):
        p.append(obox((x, 0.2, -0.505), (0.125, 0.3, 0.012), "trim"))
        p.append(obox((x, 0.2, -0.513), (0.09, 0.24, 0.01), "glow"))
    for x in (-0.255, -0.085, 0.085, 0.255, -0.43, 0.43):
        p.append(obox((x, 0.2, -0.512), (0.022, 0.42, 0.025), "trim"))
    # Gallery walkway with a little rail.
    p.append(obox((0, -0.06, -0.54), (0.96, 0.035, 0.09), "trim"))
    p.append(obox((0, 0.01, -0.575), (0.94, 0.018, 0.015), "trim"))
    for k in range(11):
        x = -0.45 + k * 0.09
        p.append(obox((x, -0.025, -0.575), (0.012, 0.07, 0.012), "trim"))
    # Lower stern windows.
    for x in (-0.26, 0.0, 0.26):
        p.append(obox((x, -0.25, -0.505), (0.12, 0.17, 0.012), "trim"))
        p.append(obox((x, -0.25, -0.513), (0.085, 0.12, 0.01), "glow"))
    # Quarter galleries bulging out of each side near the stern.
    for s in (-1, 1):
        p.append(ellip((s * 0.49, 0.08, -0.36), (0.06, 0.26, 0.1), "hull", 12, 8))
        p.append(obox((s * 0.545, 0.1, -0.36), (0.012, 0.11, 0.08), "glow"))
        p.append(ellip((s * 0.49, -0.16, -0.36), (0.065, 0.03, 0.11), "trim", 12, 4))
        # Side window strip.
        for z in (-0.1, 0.15, 0.38):
            p.append(obox((s * (hw(0.2) + 0.004), 0.2, z), (0.012, 0.12, 0.09), "dark"))
    return piece("SternCastle", p, 30)


def forecastle():
    p = []
    hw = castle_body(0.94, p)
    for y, hgt in ((0.46, 0.07), (-0.46, 0.05)):
        p.append(obox((0, y, 0), (hw(y) * 2 + 0.03, hgt, 1.03), "trim", bevel=0.006))
    # Bulkhead at the waist end (z = -0.5) with doors.
    for x in (-0.22, 0.22):
        p.append(obox((x, -0.15, -0.507), (0.13, 0.5, 0.012), "trim"))
        p.append(obox((x, -0.17, -0.514), (0.09, 0.42, 0.01), "dark"))
    # Catheads sticking out at the bow corners.
    for s in (-1, 1):
        p.append(obox((s * (hw(0.3) + 0.06), 0.3, 0.4), (0.16, 0.1, 0.09), "wood", bevel=0.01))
        p.append(obox((s * (hw(0.3) + 0.14), 0.3, 0.4), (0.03, 0.12, 0.11), "trim"))
    return piece("Forecastle", p, 30)


def crows_nest():
    p = []
    p.append(rod((0, -0.12, 0), (0, 0.1, 0), 0.95, 0.95, "wood", 16))
    p.append(tube((0, 0.1, 0), 0.95, 0.5, 0.07, "wood", 16))
    p.append(ring((0, 0.6, 0), (0, 1, 0), 0.95, 0.06, "trim", 24, 6))
    p.append(ring((0, 0.32, 0), (0, 1, 0), 0.97, 0.03, "trim", 24, 4))
    p.append(ring((0, -0.12, 0), (0, 1, 0), 0.95, 0.05, "trim", 24, 4))
    # Struts under the platform.
    for k in range(4):
        a = k * math.pi / 2 + math.pi / 4
        p.append(rod((0.15 * math.cos(a), -1.0, 0.15 * math.sin(a)), (0.8 * math.cos(a), -0.12, 0.8 * math.sin(a)), 0.05, 0.05, "wood", 6))
    return piece("CrowsNest", p, 40)


def yard():
    p = []
    # Along X, cylinder-like space: half length 1, radius 0.5 at the middle.
    for s in (-1, 1):
        p.append(rod((0, 0, 0), (s * 1.0, 0, 0), 0.5, 0.28, "wood", 10))
        p.append(rod((s * 0.97, 0, 0), (s * 1.05, 0, 0), 0.32, 0.32, "trim", 10))
    p.append(rod((-0.08, 0, 0), (0.08, 0, 0), 0.6, 0.6, "trim", 10))
    return piece("Yard", p, 40)


def mast():
    p = [rod((0, -1, 0), (0, 1, 0), 0.5, 0.38, "wood", 12)]
    return piece("Mast", p, 40)


def wheel():
    p = []
    # Axle along Y (ShipBuilder tilts it fore-aft), spins about Y.
    p.append(rod((0, -0.13, 0), (0, 0.13, 0), 0.12, 0.12, "trim", 12))
    p.append(ring((0, 0, 0), (0, 1, 0), 0.6, 0.05, "wood", 28, 6))
    p.append(ring((0, 0, 0), (0, 1, 0), 0.27, 0.03, "trim", 20, 4))
    for k in range(8):
        a = k * math.pi / 4
        c, s = math.cos(a), math.sin(a)
        p.append(rod((0.1 * c, 0, 0.1 * s), (0.66 * c, 0, 0.66 * s), 0.035, 0.03, "wood", 6))
        p.append(rod((0.66 * c, 0, 0.66 * s), (0.84 * c, 0, 0.84 * s), 0.045, 0.035, "wood", 6))
        p.append(ellip((0.86 * c, 0, 0.86 * s), (0.05, 0.05, 0.05), "wood", 8, 5))
    return piece("Wheel", p, 40)


def lantern():
    p = []
    # Post from the rail (origin) up to a lantern.
    p.append(rod((0, 0, 0), (0, 1.0, 0), 0.06, 0.05, "wood", 8))
    p.append(obox((0, 1.02, 0), (0.32, 0.05, 0.32), "iron"))
    p.append(rod((0, 1.04, 0), (0, 1.42, 0), 0.15, 0.15, "glow", 6))
    for k in range(6):
        a = k * math.pi / 3 + math.pi / 6
        p.append(rod((0.155 * math.cos(a), 1.04, 0.155 * math.sin(a)), (0.155 * math.cos(a), 1.42, 0.155 * math.sin(a)), 0.015, 0.015, "iron", 4))
    p.append(rod((0, 1.42, 0), (0, 1.62, 0), 0.21, 0.04, "iron", 6))
    p.append(ring((0, 1.7, 0), (1, 0, 0), 0.06, 0.015, "iron", 10, 4))
    return piece("Lantern", p, 30)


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


def flat(points, material, z=0.0):
    me = bpy.data.meshes.new("flat")
    bm = bmesh.new()
    vs = [bm.verts.new(B((x, y, z))) for x, y in points]
    bm.faces.new(vs)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bmesh.ops.subdivide_edges(bm, edges=bm.edges[:], cuts=2, use_grid_fill=True)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new("flat", me)
    bpy.context.collection.objects.link(o)
    return _finish_prim(o, material)


def circle(cx, cy, r, n=20, start=0.0):
    return [(cx + r * math.cos(start + 2 * math.pi * i / n), cy + r * math.sin(start + 2 * math.pi * i / n)) for i in range(n)]


def bar(x0, y0, x1, y1, w):
    dx, dy = x1 - x0, y1 - y0
    l = math.hypot(dx, dy)
    nx, ny = -dy / l * w * 0.5, dx / l * w * 0.5
    return [(x0 + nx, y0 + ny), (x1 + nx, y1 + ny), (x1 - nx, y1 - ny), (x0 - nx, y0 - ny)]


def mirror(pts):
    return [(-x, y) for x, y in reversed(pts)]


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
    """Iron ram with a rhino horn, nose along +Z (tip at z = 1.4)."""
    p = []
    p.append(rod((0, 0, -1.2), (0, 0, 0.6), 0.72, 0.6, "iron", 14))
    p.append(rod((0, 0, 0.6), (0, -0.05, 1.4), 0.6, 0.07, "iron", 14))
    p.append(ring((0, 0, -1.0), (0, 0, 1), 0.72, 0.1, "iron", 16, 5))
    p.append(ring((0, 0, 0.1), (0, 0, 1), 0.68, 0.07, "iron", 16, 5))
    p.append(rod((0, 0.42, 0.25), (0, 1.25, 0.85), 0.3, 0.03, "trim", 10))
    p.append(rod((0, 0.5, -0.4), (0, 0.95, -0.2), 0.2, 0.02, "trim", 8))
    for s in (-1, 1):
        p.append(ellip((s * 0.42, 0.28, 0.45), (0.08, 0.08, 0.08), "trim", 8, 5))
    return piece("RamHead", p, 35)


def baluster():
    p = []
    p.append(rod((0, 0, 0), (0, 0.12, 0), 0.06, 0.06, "trim", 8))
    p.append(ellip((0, 0.33, 0), (0.07, 0.19, 0.07), "trim", 8, 6))
    p.append(rod((0, 0.48, 0), (0, 0.8, 0), 0.04, 0.035, "trim", 8))
    p.append(obox((0, 0.82, 0), (0.1, 0.06, 0.1), "trim"))
    return piece("Baluster", p, 50)


def captain():
    """Feet at the origin, facing +Z, hands on a wheel 0.85 ahead."""
    p = []
    for s in (-1, 1):
        p.append(obox((s * 0.13, 0.17, 0.04), (0.17, 0.34, 0.27), "dark", bevel=0.03))
        p.append(rod((s * 0.12, 0.32, 0), (s * 0.12, 0.72, 0), 0.09, 0.1, "dark", 8))
    p.append(rod((0, 0.5, 0), (0, 1.0, 0), 0.38, 0.3, "coat", 12))
    p.append(rod((0, 1.0, 0), (0, 1.5, 0), 0.3, 0.32, "coat", 12))
    p.append(rod((0, 0.94, 0), (0, 1.04, 0), 0.32, 0.32, "dark", 12))
    p.append(obox((0, 0.99, 0.32), (0.12, 0.09, 0.03), "trim"))
    p.append(obox((0, 1.3, 0.28), (0.15, 0.34, 0.06), "shirt"))
    for s in (-1, 1):
        p.append(ellip((s * 0.3, 1.5, 0), (0.13, 0.06, 0.13), "trim", 10, 5))
        shoulder, elbow, hand = (s * 0.34, 1.45, 0.02), (s * 0.38, 1.22, 0.3), (s * 0.3, 1.24, 0.64)
        p.append(rod(shoulder, elbow, 0.095, 0.085, "coat", 8))
        p.append(rod(elbow, hand, 0.085, 0.08, "coat", 8))
        p.append(ellip(hand, (0.075, 0.075, 0.075), "skin", 8, 5))
        p.append(ellip((s * 0.075, 1.83, 0.18), (0.028, 0.03, 0.02), "dark", 6, 4))
    p.append(rod((0, 1.5, 0), (0, 1.62, 0), 0.1, 0.1, "skin", 8))
    p.append(ellip((0, 1.78, 0), (0.21, 0.22, 0.2), "skin", 14, 8))
    p.append(ellip((0, 1.76, 0.2), (0.05, 0.05, 0.05), "skin", 8, 5))
    p.append(ellip((0, 1.65, 0.09), (0.18, 0.12, 0.14), "dark", 12, 6))
    # Tricorn hat: a triangular brim with a point at the front.
    tri = [(0.0, 0.36), (0.34, -0.22), (-0.34, -0.22)]
    p.append(prism(tri, 1.92, 2.04, "dark", scale_top=1.08))
    p.append(rod((0, 1.92, 0), (0, 2.12, 0), 0.18, 0.15, "dark", 10))
    p.append(ring((0, 1.97, 0), (0, 1, 0), 0.18, 0.02, "trim", 14, 4))
    return piece("Captain", p, 35)


for build in (cannon, gunport, stern_castle, forecastle, crows_nest, yard, mast, wheel,
              lantern, figurehead_serpent, figurehead_eagle, figurehead_lion, figurehead_scroll,
              ram_head, baluster, captain, emblem_skull, emblem_eagle, emblem_lion, emblem_rhino, emblem_coin):
    build()

bpy.ops.object.select_all(action="DESELECT")
for o in PIECES:
    o.select_set(True)
bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, axis_forward="-Z", axis_up="Y",
                         bake_space_transform=True, apply_unit_scale=True,
                         apply_scale_options="FBX_SCALE_ALL", mesh_smooth_type="FACE",
                         use_mesh_modifiers=True, add_leaf_bones=False)
for o in PIECES:
    print("PIECE", o.name, len(o.data.polygons), [m.name for m in o.data.materials])
print("EXPORTED", OUT)
