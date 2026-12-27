"""Shared helpers for the Blender kit scripts (ship_kit.py, world_kit.py).

Everything is written in Unity coordinates (x right, y up, z forward) and converted by B().
Each piece is one joined object whose material slot names are mapped to real materials in Unity.
"""
import math
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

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


def lathe(origin, axis, profile, material, verts=20, cap=True):
    """Surface of revolution: profile is a list of (distance along axis, radius), Unity coords."""
    a = B(axis).normalized()
    u = a.orthogonal().normalized()
    v = a.cross(u)
    o0 = B(origin)
    me = bpy.data.meshes.new("lathe")
    bm = bmesh.new()
    rows = []
    for t, r in profile:
        rows.append([bm.verts.new(o0 + a * t + (u * math.cos(2 * math.pi * i / verts) + v * math.sin(2 * math.pi * i / verts)) * r)
                     for i in range(verts)])
    for lo, hi in zip(rows, rows[1:]):
        for i in range(verts):
            j = (i + 1) % verts
            bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    if cap:
        bm.faces.new(rows[0])
        bm.faces.new(rows[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new("lathe", me)
    bpy.context.collection.objects.link(o)
    return _finish_prim(o, material)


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



def out_path(default):
    return sys.argv[sys.argv.index("--") + 1] if "--" in sys.argv else default


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    PIECES.clear()
    MATS.clear()


def export(path):
    bpy.ops.object.select_all(action="DESELECT")
    for o in PIECES:
        o.select_set(True)
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, axis_forward="-Z", axis_up="Y",
                             bake_space_transform=True, apply_unit_scale=True,
                             apply_scale_options="FBX_SCALE_ALL", mesh_smooth_type="FACE",
                             use_mesh_modifiers=True, add_leaf_bones=False)
    for o in PIECES:
        print("PIECE", o.name, len(o.data.polygons), [m.name for m in o.data.materials])
    print("EXPORTED", path)
