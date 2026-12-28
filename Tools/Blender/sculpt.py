"""Digital clay for the animal carvings (carving_kit.py) and creatures.

clay() melts simple shapes into one smooth body, dent() and ridge() press lines into it or raise them,
paint() colours a region with a clean edge. feather(), lock(), horn(), tooth() and eye() are the crisp
pieces laid on top. Unity coordinates throughout, like kit_common.

Colour slots: the ship's own (hull, trim, sail...), shades of them ("hullLight", "belly"), or a fixed
colour in the name: "c_f2a91c" is painted, "g_ff4010" glows.
"""
import math

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector
from mathutils.bvhtree import BVHTree

import kit_common as K
from kit_common import B, LOW, MID, few, mat, _activate, _finish_prim, sweep, lathe

WHITE, BONE, BLACK, GUM = "c_f0eee6", "c_e2d5b2", "c_0f0e12", "c_7a1c20"


NATIONS = {}


def nation(hull, trim, sail):
    """Registers a function that builds a nation's pieces, with the colours to preview them in."""
    def reg(f):
        NATIONS[f.__name__] = (f, dict(hull=hull, trim=trim, sail=sail))
        return f
    return reg


def U(b):
    """Blender vector -> Unity."""
    return Vector((-b[0], b[2], -b[1]))


def rotm(e):
    """Unity Euler angles (degrees) -> matrix in Unity coordinates."""
    x, y, z = (math.radians(a) for a in e)
    cx, sx, cy, sy, cz, sz = math.cos(x), math.sin(x), math.cos(y), math.sin(y), math.cos(z), math.sin(z)
    rx = Matrix(((1, 0, 0), (0, cx, -sx), (0, sx, cx)))
    ry = Matrix(((cy, 0, sy), (0, 1, 0), (-sy, 0, cy)))
    rz = Matrix(((cz, -sz, 0), (sz, cz, 0), (0, 0, 1)))
    return ry @ rx @ rz


def _new(name, bm, material):
    me = bpy.data.meshes.new(name)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    bm.to_mesh(me)
    bm.free()
    o = bpy.data.objects.new(name, me)
    bpy.context.collection.objects.link(o)
    return _finish_prim(o, material)


def egg(c, size, material="hull", rot=(0, 0, 0), power=2.0, tx=1.0, ty=1.0, seg=20, rings=12):
    """A rounded lump, size across; power above 2 squares it off, tx/ty narrow its front (+z)."""
    seg, rings = few(seg, 7), few(rings, 5)
    R, c = rotm(rot), Vector(c)
    bm = bmesh.new()

    def P(d):
        s = (abs(d[0]) ** power + abs(d[1]) ** power + abs(d[2]) ** power) ** (-1 / power)
        p = [v * s * 0.5 for v in d]
        f = p[2] + 0.5
        return bm.verts.new(B(c + R @ Vector((p[0] * (1 + (tx - 1) * f) * size[0], p[1] * (1 + (ty - 1) * f) * size[1], p[2] * size[2]))))
    top, bot = P((0, 1, 0)), P((0, -1, 0))
    rows = []
    for i in range(1, rings):
        ph = math.pi * i / rings
        rows.append([P((math.sin(ph) * math.cos(2 * math.pi * j / seg), math.cos(ph), math.sin(ph) * math.sin(2 * math.pi * j / seg))) for j in range(seg)])
    for j in range(seg):
        k = (j + 1) % seg
        bm.faces.new((top, rows[0][j], rows[0][k]))
        bm.faces.new((bot, rows[-1][k], rows[-1][j]))
        for a, b in zip(rows, rows[1:]):
            bm.faces.new((a[j], b[j], b[k], a[k]))
    return _new("egg", bm, material)


def bez(a, b, c, d, n=12):
    a, b, c, d = map(Vector, (a, b, c, d))
    return [tuple((1 - t) ** 3 * a + 3 * (1 - t) ** 2 * t * b + 3 * (1 - t) * t * t * c + t ** 3 * d) for t in (i / n for i in range(n + 1))]


def through(pts, n=16):
    """A smooth curve through pts."""
    P = [Vector(p) for p in pts]
    P = [2 * P[0] - P[1]] + P + [2 * P[-1] - P[-2]]
    out = []
    m = len(P) - 3
    for i in range(n + 1):
        t = i / n * m
        k = min(int(t), m - 1)
        u = t - k
        a, b, c, d = P[k:k + 4]
        out.append(tuple(0.5 * (2 * b + (c - a) * u + (2 * a - 5 * b + 4 * c - d) * u * u + (3 * b - a - 3 * c + d) * u ** 3)))
    return out


def taper(r0, r1, n, power=1.0):
    return [r0 + (r1 - r0) * (i / (n - 1)) ** power for i in range(n)]


def limb(pts, radii, material="hull", verts=14, n=16):
    """A smooth tube through a few points, radii spread along it."""
    path = through(pts, n)
    rr = [r[0] for r in through([(r, 0, 0) for r in radii], n)]
    return sweep(path, [max(0.003, r) for r in rr], material, verts)


def both(f):
    """f(side) for the left and right, flattened."""
    out = []
    for s in (-1, 1):
        r = f(s)
        out += r if isinstance(r, (list, tuple)) else [r]
    return out


def clay(parts, material="hull", voxel=0.09, smooth=6, tris=5000):
    """Melts closed shapes into one smooth body of about this many triangles (High)."""
    parts = [p for p in parts if p is not None]
    bpy.ops.object.select_all(action="DESELECT")
    for p in parts:
        p.select_set(True)
    bpy.context.view_layer.objects.active = parts[0]
    if len(parts) > 1:
        bpy.ops.object.join()
    o = bpy.context.object
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    m = o.modifiers.new("remesh", "REMESH")
    m.mode, m.voxel_size, m.use_smooth_shade = "VOXEL", voxel, True
    bpy.ops.object.modifier_apply(modifier=m.name)
    if smooth:
        m = o.modifiers.new("smooth", "SMOOTH")
        m.factor, m.iterations = 0.5, smooth
        bpy.ops.object.modifier_apply(modifier=m.name)
    o["tris"] = int(tris)
    return _finish_prim(o, material)


def fire(o, tris=None):
    """Bakes the clay down to its triangle budget for this quality. Call after dent/ridge, before paint."""
    want = (tris or o["tris"]) * (0.2 if LOW else 0.45 if MID else 1.0)
    have = sum(len(p.vertices) - 2 for p in o.data.polygons)
    if have > want:
        _activate(o)
        m = o.modifiers.new("decimate", "DECIMATE")
        m.ratio, m.use_symmetry, m.symmetry_axis = want / have, True, "X"
        bpy.ops.object.modifier_apply(modifier=m.name)
    return o


def press(o, path, radius, depth, sharp=2.0):
    """Moves the clay near a line along its normal: depth > 0 presses in, < 0 raises a ridge."""
    if LOW and radius < 0.09:
        return o
    P = [B(p) for p in path]
    vs = o.data.vertices
    move = []
    for v in vs:
        best = 1e9
        if len(P) == 1:
            best = (v.co - P[0]).length
        for a, b in zip(P, P[1:]):
            d = b - a
            t = max(0.0, min(1.0, (v.co - a).dot(d) / max(d.length_squared, 1e-9)))
            best = min(best, (v.co - a - d * t).length)
        if best < radius:
            move.append((v.index, v.normal.copy() * -depth * (1 - (best / radius) ** sharp)))
    for i, d in move:
        vs[i].co += d
    o.data.update()
    return o


def noise(o, amount, size):
    """A little hand-carved unevenness."""
    from mathutils import noise as N
    for v in o.data.vertices:
        v.co += v.normal * N.noise(v.co / size) * amount
    o.data.update()
    return o


def onto(o, p, direction, lift=0.0):
    """Where a ray from p (Unity) along direction meets the clay, and the normal there; (p, -direction) if it misses."""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    tree = BVHTree.FromBMesh(bm)
    bm.free()
    d = B(direction).normalized()
    hit, n, _, _ = tree.ray_cast(B(p), d)
    if hit is None:
        return Vector(p), -Vector(direction).normalized()
    if n.dot(d) > 0:
        n = -n
    return U(hit + n * lift), U(n)


def paint(o, f, material, detail=0.0):
    """Gives the part where f(unity point) > 0 its own colour, with a clean contour instead of a jagged one.
    detail > 0 first cuts edges near the contour down to about that length (for spots and stripes)."""
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.triangulate(bm, faces=bm.faces)
    for _ in range(3 if detail and not LOW else 0):
        cut = [e for e in bm.edges if e.calc_length() > detail * (1.7 if MID else 1) and abs(f(U((e.verts[0].co + e.verts[1].co) / 2))) < e.calc_length() * 0.75]
        if not cut:
            break
        bmesh.ops.subdivide_edges(bm, edges=cut, cuts=1, use_grid_fill=False)
        bmesh.ops.triangulate(bm, faces=bm.faces)
    val = {v: f(U(v.co)) for v in bm.verts}
    for v in val:
        if abs(val[v]) < 1e-5:
            val[v] = 1e-5
    fresh = set()
    for e in list(bm.edges):
        a, b = e.verts
        if val[a] * val[b] < 0:
            t = val[a] / (val[a] - val[b])
            _, nv = bmesh.utils.edge_split(e, a, min(0.96, max(0.04, t)))
            val[nv] = 0.0
            fresh.add(nv)
    for fc in list(bm.faces):
        cut = [v for v in fc.verts if v in fresh]
        if len(cut) == 2 and not any(set(cut) == set(e.verts) for e in fc.edges):
            bmesh.utils.face_split(fc, cut[0], cut[1])
    names = [m.name for m in o.data.materials]
    if material not in names:
        o.data.materials.append(mat(material))
        names.append(material)
    idx = names.index(material)
    for fc in bm.faces:
        fc.smooth = True
        if max((val[v] for v in fc.verts), key=abs) > 0:
            fc.material_index = idx
    bmesh.ops.triangulate(bm, faces=bm.faces)
    bm.to_mesh(o.data)
    bm.free()
    return o


# ---------------------------------------------------------------- crisp pieces

def feather(root, tip, face, width, material, rib=None, thick=0.05, bend=0.0, notch=True):
    """A carved feather from root to tip lying on a surface facing `face`: a ribbed, tapering vane with a split edge.
    bend lifts the middle off the surface."""
    root, tip, n = Vector(root), Vector(tip), Vector(face).normalized()
    d = tip - root
    n = (n - d.normalized() * n.dot(d.normalized())).normalized()
    side = d.normalized().cross(n)
    prof = [(0.0, 0.16), (0.12, 0.6), (0.35, 0.98), (0.62, 1.0), (0.84, 0.72), (1.0, 0.0)]
    if LOW:
        prof = [(0.0, 0.25), (0.35, 1.0), (0.75, 0.85), (1.0, 0.0)]
    bm = bmesh.new()

    def at(t, x, y):
        lift = bend * math.sin(math.pi * min(1, t)) * d.length
        return bm.verts.new(B(root + d * t + side * x * width * 0.5 + n * (y + lift)))
    rows = []
    for i, (t, w) in enumerate(prof):
        if w == 0:
            rows.append([at(t, 0, thick * 0.5)])
            continue
        cut = 0.8 if notch and not LOW and i in (3,) else 1.0
        rows.append([at(t, -w, 0), at(t, 0, thick), at(t, w * cut, 0), at(t, 0, -thick * 0.5)])
    for a, b in zip(rows, rows[1:]):
        for k in range(4):
            j = (k + 1) % 4
            if len(b) == 1:
                bm.faces.new((a[k], a[j], b[0]))
            else:
                bm.faces.new((a[k], a[j], b[j], b[k]))
    bm.faces.new(rows[0])
    out = [_new("feather", bm, material)]
    if not LOW and rib:
        L = [root + d * t + n * (thick * 0.95 + bend * math.sin(math.pi * t) * d.length) for t in (0, 0.35, 0.62, 0.86)]
        out.append(sweep([tuple(q) for q in L], [width * r for r in (0.05, 0.045, 0.035, 0.012)], rib, 4))
    return out


def lock(root, bend, tip, r, material, flat=0.55, face=None, verts=7, n=7):
    """A carved lock of hair or fur: fat at a third, drawn out to a point, flattened across `face`."""
    root, bend, tip = Vector(root), Vector(bend), Vector(tip)
    n = 4 if LOW else 5 if MID else n
    verts = 5 if LOW else 6 if MID else verts
    path = [Vector(p) for p in bez(root, root.lerp(bend, 0.8), bend.lerp(tip, 0.35), tip, n)]
    f = Vector(face).normalized() if face is not None else (bend - root.lerp(tip, 0.5))
    if f.length < 1e-4:
        f = Vector((0, 1, 0))
    bm = bmesh.new()
    rows = []
    for i, p in enumerate(path):
        t = i / n
        d = (path[min(i + 1, n)] - path[max(i - 1, 0)]).normalized()
        u = (f - d * f.dot(d)).normalized()
        w = d.cross(u)
        rr = r * (0.62 + 1.25 * t if t < 0.3 else math.cos((t - 0.3) / 0.7 * math.pi / 2) ** 0.8)
        if i == n:
            rows.append([bm.verts.new(B(p))])
            continue
        ring = []
        for k in range(verts):
            a = 2 * math.pi * k / verts + math.pi / 2
            x, y = math.cos(a), math.sin(a)
            ring.append(bm.verts.new(B(p + w * x * rr + u * y * rr * flat * (1.25 if k == 0 else 1.0))))
        rows.append(ring)
    for a, b in zip(rows, rows[1:]):
        for k in range(verts):
            j = (k + 1) % verts
            bm.faces.new((a[k], a[j], b[0]) if len(b) == 1 else (a[k], a[j], b[j], b[k]))
    bm.faces.new(rows[0])
    return _new("lock", bm, material)


def horn(pts, r, material=BONE, rings=0, verts=10, n=14, tip=0.012, groove=0.12):
    """A curved horn through pts, with growth rings near its base."""
    n = max(n, rings * 3) if not LOW else 6
    path = through(pts, n)
    rad = []
    for i in range(n + 1):
        t = i / n
        q = r * (1 - t) ** 0.85 + tip
        if rings and not LOW and t < 0.75:
            q *= 1 + groove * math.cos(t / 0.75 * rings * 2 * math.pi) * (1 - t)
        rad.append(q)
    return sweep(path, rad, material, verts)


def tooth(a, b, r, material=BONE, curve=(0, 0, 0), verts=7):
    a, b, c = Vector(a), Vector(b), Vector(curve)
    m = a.lerp(b, 0.5) + c
    n = 3 if LOW else 5
    return sweep(bez(a, a.lerp(m, 0.7), m.lerp(b, 0.4), b, n), [r * (1 - (i / n) ** 1.7) + 0.006 for i in range(n + 1)], material, 4 if LOW else verts)


def eye(c, r, look, iris, slit=True, lid=None, white=None, squash=1.0):
    """Set into a dark socket, looking along `look`: iris (glowing), pupil, glint, and a heavy lid if asked."""
    c, look = Vector(c), Vector(look).normalized()
    up = Vector((0, 1, 0))
    side = up.cross(look).normalized()
    up = look.cross(side)
    out = [egg(c - look * r * 0.25, (r * 2.25, r * 2.1 * squash, r * 1.7), BLACK, seg=12, rings=8)]
    out.append(egg(c, (r * 1.9, r * 1.75 * squash, r * 1.9), white or iris, seg=12, rings=8))
    if white:
        out.append(egg(c + look * r * 0.55, (r * 1.15, r * 1.15, r * 1.15), iris, seg=10, rings=6))
    m = [Vector(v) for v in (side, up, look)]
    front = c + look * r * (1.06 if white else 0.93)
    pw, ph = (0.13, 0.62) if slit else (0.36, 0.36)
    ring = [front + m[0] * math.cos(a) * r * pw + m[1] * math.sin(a) * r * ph * squash for a in (2 * math.pi * k / 8 for k in range(8))]
    bm = bmesh.new()
    vs = [bm.verts.new(B(p - look * r * 0.05)) for p in ring]
    hub = bm.verts.new(B(front + look * r * 0.12))
    base = bm.verts.new(B(front - look * r * 0.3))
    for k in range(8):
        bm.faces.new((vs[k], vs[(k + 1) % 8], hub))
        bm.faces.new((vs[(k + 1) % 8], vs[k], base))
    bmesh.ops.triangulate(bm, faces=bm.faces)
    out.append(_new("pupil", bm, BLACK))
    if not LOW:
        out.append(egg(front + up * r * 0.38 * squash + side * r * 0.34 + look * r * -0.02, (r * 0.24,) * 3, "c_ffffff", seg=8, rings=5))
    if lid:
        out.append(egg(c + up * r * 0.62 * squash + look * r * 0.1, (r * 2.6, r * 1.1, r * 2.3), lid, seg=12, rings=8))
    return out


def scute(c, size, face, along, material, ridge=True):
    """A bony plate on a surface facing `face`, its keel running `along`: a low pyramid with a chamfered foot."""
    c, n = Vector(c), Vector(face).normalized()
    a = Vector(along)
    a = (a - n * a.dot(n)).normalized()
    s = n.cross(a)
    w, h, l = size
    bm = bmesh.new()
    pts = [(-1, -0.7), (-0.6, -1), (0.6, -1), (1, -0.7), (1, 0.5), (0.0, 1), (-1, 0.5)]
    low = [bm.verts.new(B(c + s * x * w * 0.5 + a * y * l * 0.5 - n * h * 0.3)) for x, y in pts]
    mid = [bm.verts.new(B(c + s * x * w * 0.42 + a * y * l * 0.42 + n * h * 0.35)) for x, y in pts]
    if ridge:
        t0, t1 = bm.verts.new(B(c + a * l * 0.18 + n * h)), bm.verts.new(B(c - a * l * 0.3 + n * h * 0.8))
    k = len(pts)
    for i in range(k):
        j = (i + 1) % k
        bm.faces.new((low[i], low[j], mid[j], mid[i]))
    if ridge:
        for i in range(k):
            j = (i + 1) % k
            ti, tj = (t1 if i in (0, 1, 2, 3) else t0), (t1 if j in (0, 1, 2, 3) else t0)
            bm.faces.new((mid[i], mid[j], tj) if ti is tj else (mid[i], mid[j], tj, ti))
    else:
        bm.faces.new(mid)
    bm.faces.new(low)
    return _new("scute", bm, material)


def fin(outline, thick, material, frame, edge=0.25, rays=0, ray_mat=None):
    """A fleshy fin: a 2D outline (counter-clockwise) swollen in the middle and thin at the rim.
    frame = (origin, u, v) in Unity space; rays run from the first point outwards."""
    o0, u, v = (Vector(q) for q in frame)
    u, v = u.normalized(), v.normalized()
    n = u.cross(v).normalized()
    pts = through([(x, y, 0) for x, y in outline] + [(outline[0][0], outline[0][1], 0)], few(len(outline) * 4, len(outline)))[:-1]
    cx = sum(p[0] for p in pts) / len(pts)
    cy = sum(p[1] for p in pts) / len(pts)
    bm = bmesh.new()

    def ringat(f, h):
        return [bm.verts.new(B(o0 + u * (cx + (x - cx) * f) + v * (cy + (y - cy) * f) + n * h)) for x, y, _ in pts]
    rim = ringat(1.0, 0)
    for s in (-1, 1):
        prev = rim
        for f, h in ((0.8, 0.62), (0.45, 1.0)) if not LOW else ((0.6, 0.9),):
            cur = ringat(f, s * h * thick * 0.5)
            for i in range(len(pts)):
                j = (i + 1) % len(pts)
                bm.faces.new((prev[i], prev[j], cur[j], cur[i]))
            prev = cur
        hub = bm.verts.new(B(o0 + u * cx + v * cy + n * s * thick * 0.5))
        for i in range(len(pts)):
            bm.faces.new((prev[i], prev[(i + 1) % len(pts)], hub))
    out = [_new("fin", bm, material)]
    if rays and not LOW:
        k = len(pts)
        for i in range(rays):
            x, y, _ = pts[int(k * (0.2 + 0.6 * i / max(1, rays - 1)))]
            p0, p1 = pts[0], (x, y)
            for s in (-1, 1):
                q = [o0 + u * (p0[0] + (p1[0] - p0[0]) * t) + v * (p0[1] + (p1[1] - p0[1]) * t) + n * s * thick * h
                     for t, h in ((0.15, 0.32), (0.55, 0.46), (0.95, 0.06))]
                out.append(sweep([tuple(z) for z in q], [thick * 0.16, thick * 0.13, thick * 0.03], ray_mat or material, 4))
    return out


# ---------------------------------------------------------------- shared animal parts

def wing(name, mats, rib, edge, band):
    """A folded wing laid along a plane x = 0 facing +x, shoulder at the origin, swept aft (-z); C# bends it to the hull.
    mats: flight feathers, then three rows of coverts."""
    p = []
    arm = through([(0, 0, 0), (0, 0.35, -2.2), (0, -0.1, -5.0), (0, -0.65, -7.6)], 14)

    def on(t, dy=0.0):
        k = min(13, int(t * 14))
        return Vector(arm[k]).lerp(Vector(arm[k + 1]), t * 14 - k) + Vector((0, dy, 0))
    rows = [(8, 0.28, 1.0, 7.6, 5.2, 4, 14, 1.35, mats[0], 0.0), (11, 0.06, 0.95, 3.7, 3.4, 27, 19, 1.15, mats[1], 0.12),
            (13, 0.02, 0.97, 2.35, 2.2, 36, 24, 0.98, mats[2], 0.24), (15, 0.0, 0.98, 1.35, 1.3, 46, 30, 0.8, mats[3], 0.36)]
    for n, t0, t1, l0, l1, a0, a1, w, m, out in rows:
        if LOW:
            n = few(n, 6)
        elif MID and n > 8:      # fewer, broader coverts
            n, w = few(n), w * 1.3
        for i in range(n):
            f = i / (n - 1)
            r = on(t0 + (t1 - t0) * f, -0.1)
            L, a = l1 + (l0 - l1) * f if n == 8 else l0 + (l1 - l0) * f, math.radians(a1 + (a0 - a1) * f if n == 8 else a0 + (a1 - a0) * f)
            if n == rows[0][0]:
                a, L = math.radians(30 - 26 * f), 4.2 + 3.6 * f
            r.x = out + 0.012 * (i % 2)
            p += feather(r, r + Vector((0, -math.sin(a), -math.cos(a))) * L, (1, 0, 0), w * (1.45 if LOW else 1.0), m, rib=rib if m != mats[3] else mats[2], thick=0.11, bend=0.012)
    p.append(sweep([(0.42 + 0.02 * i / 14, y, z) for i, (x, y, z) in enumerate(arm)], [0.34 * (1 - 0.55 * i / 14) for i in range(15)], edge, 9))
    for t in (0.0, 0.33, 0.66):   # gilt bands on the leading edge
        q, q2 = on(t + 0.03), on(t + 0.08)
        p.append(sweep([(0.42, q.y, q.z), (0.42, q2.y, q2.z)], [0.4 - 0.13 * t] * 2, band, 9))
    K.piece(name, p, 40)


def mane(c, rings, mats, face=(0, 0, 1), squash=1.0):
    """Locks of hair round a head at c: rings of (count, start radius, length, z start, sweep back, thickness, droop)."""
    p = []
    c = Vector(c)
    for r, (n, r0, L, z, back, th, droop) in enumerate(rings):
        n = few(n, 7)
        for i in range(n):
            a = 2 * math.pi * (i + 0.5 * (r % 2)) / n
            o = Vector((math.cos(a), math.sin(a) * squash, 0))
            wob = 1 + 0.16 * math.sin(i * 2.4 + r)
            root = c + o * r0 + Vector((0, 0, z))
            bend = root + o * L * 0.55 * wob + Vector((0, 0, 0.12))
            tip = root + o * L * wob + Vector((0.18 * math.sin(i * 1.7), -droop * (1 - o.y) * 0.5, -back))
            p.append(lock(tuple(root), tuple(bend), tuple(tip), th * (1.25 if LOW else 1), mats[(i + r) % len(mats)], 0.5, face=(o.x * 0.5, o.y * 0.5, 1)))
    return p


def scatter(o, spacing, test=lambda p: True, seed=1):
    """Points spread over the clay at least `spacing` apart (always the same ones)."""
    import random
    rnd = random.Random(seed)
    vs = [U(v.co) for v in o.data.vertices]
    rnd.shuffle(vs)
    out = []
    for p in vs:
        if test(p) and all((p - q).length > spacing for q in out):
            out.append(p)
    return out


def dots(centres, r, ring=0.0):
    """A paint() field: spots of radius r round these points, or broken rings (rosettes) of radius `ring`."""
    def f(q):
        i, d = min(((i, (q - c).length) for i, c in enumerate(centres)), key=lambda t: t[1])
        size = 1 + 0.25 * math.sin(i * 2.3)
        if not ring:
            return r * size - d
        e = q - centres[i]
        gap = 0.45 * r * math.sin(3 * math.atan2(e.y, e.z + e.x) + i)
        return r + gap - abs(d - ring * size)
    return f


def paw(name, material, claw=BONE, scale=1.0, webbed=None):
    """A great paw gripping the side: x out of the hull, forearm coming down from the rail."""
    k = scale
    toes = [(-0.95, 0.15), (-0.32, 0.42), (0.36, 0.42), (0.98, 0.12)]
    o = clay([limb([(-1.0, 2.0, -1.7), (0.0, 1.35, -0.95), (0.45, 0.1, 0.0)], [0.7, 0.85, 0.8], verts=14), egg((-0.75, 1.9, -1.5), (1.5, 1.4, 1.5)), egg((0.4, -0.15, 0.05), (1.5, 1.7, 2.3), power=2.4),
              *[egg((0.6, -0.75 - dy, z), (0.95, 1.25, 0.72), power=2.3) for z, dy in toes]], material, 0.075, 5, 1300)
    for z in (-0.64, 0.02, 0.68):
        press(o, [(1.1, -0.3, z), (1.0, -1.5, z)], 0.17, 0.14)
    p = [fire(o)]
    for z, dy in toes:
        y = -1.15 - dy
        p.append(horn([(0.85, y, z), (1.25, y - 0.45, z + 0.05), (1.0, y - 1.25, z + 0.12)], 0.24, claw, 0, 8, 7))
    if webbed:
        for (z0, d0), (z1, d1) in zip(toes, toes[1:]):
            p.append(egg((0.55, -1.15 - (d0 + d1) / 2, (z0 + z1) / 2), (0.3, 0.9, 0.7), webbed, seg=8, rings=6))
    for q in p:
        q.scale = (k, k, k)
        q.location = q.location * k
    K.piece(name, p, 50)


def furrows(o, paths, radius=0.12, depth=0.08):
    for q in paths:
        for s in (-1, 1):
            press(o, [(s * x, y, z) for x, y, z in through(q, 8)], radius, depth)


# ---------------------------------------------------------------- previews

def _hex(name):
    h = name.split("_")[1]
    c = [int(h[i:i + 2], 16) / 255 for i in (0, 2, 4)]
    return [x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c]


def recolour(hull=(0.2, 0.12, 0.07), trim=(0.62, 0.46, 0.2), sail=(0.9, 0.85, 0.7), hull_dark=None):
    """Preview materials in a nation's colours (same rules as ShipOrnaments.Paint)."""
    mix = lambda a, b, t: [x + (y - x) * t for x, y in zip(a, b)]
    lin = lambda c: [x ** 2.2 for x in c]
    known = {"hull": hull, "trim": trim, "sail": sail, "hullDark": hull_dark or mix(hull, (0, 0, 0), 0.35), "hullLight": mix(hull, (1, 1, 1), 0.18),
             "belly": mix(hull, (0.92, 0.9, 0.85), 0.65), "trimDark": mix(trim, (0, 0, 0), 0.4), "iron": (0.3, 0.31, 0.34), "wood": (0.4, 0.26, 0.15), "woodLight": (0.6, 0.44, 0.28), "rope": (0.7, 0.58, 0.38), "accent": (0.55, 0.12, 0.1), "dark": (0.05, 0.05, 0.05)}
    for n, m in K.MATS.items():
        base = n.split(".")[0]
        c = _hex(base) if base[:2] in ("c_", "g_") else lin(known.get(base, (0.5, 0.5, 0.5)))
        m.diffuse_color = (*c, 1)


def preview(objs, path, views=((35, 12), (90, 8), (0, 10)), size=640):
    """Renders the pieces from a few sides (yaw from the front, pitch) into one strip."""
    sc = bpy.context.scene
    sc.render.engine = "BLENDER_WORKBENCH"
    sh = sc.display.shading
    sh.light, sh.color_type, sh.show_cavity, sh.show_shadows = "STUDIO", "MATERIAL", True, True
    sh.cavity_type = "BOTH"
    sh.shadow_intensity = 0.35
    sc.display.light_direction = (-0.45, -0.55, 0.7)
    sc.view_settings.view_transform = "Standard"
    sc.render.film_transparent = False
    if sc.world is None:
        sc.world = bpy.data.worlds.new("w")
    sc.world.color = (0.25, 0.42, 0.55)
    sc.render.resolution_x = sc.render.resolution_y = size
    for o in bpy.data.objects:
        o.hide_render = o not in objs
    pts = [o.matrix_world @ v.co for o in objs for v in o.data.vertices]
    lo = Vector(min(p[i] for p in pts) for i in range(3))
    hi = Vector(max(p[i] for p in pts) for i in range(3))
    mid, rad = (lo + hi) / 2, (hi - lo).length / 2
    cam = bpy.data.objects.get("cam") or bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    if cam.name not in sc.collection.objects:
        sc.collection.objects.link(cam)
    cam.data.type, cam.data.ortho_scale = "ORTHO", rad * 1.75
    cam.data.clip_end = 1000
    sc.camera = cam
    files = []
    for k, (yaw, pitch) in enumerate(views):
        y, p = math.radians(yaw), math.radians(pitch)
        d = B((math.sin(y) * math.cos(p), math.sin(p), math.cos(y) * math.cos(p)))
        cam.location = mid + d * rad * 4
        cam.rotation_euler = (-d).to_track_quat("-Z", "Y").to_euler()
        f = f"{path}_{k}.png"
        sc.render.filepath = f
        bpy.ops.render.render(write_still=True)
        files.append(f)
    return files
