"""HandFleet / Orbital Test Station - shared Blender modelling helpers (Blender 4.3).

Authoring frame (everything in the .blend files uses it):
    +X right, +Y forward, +Z up, metres.
FBX export turns each asset 180 degrees about Z and writes -Z forward / Y up with the
transform baked, so in Unity the asset has identity rotation, scale 1, +Z forward, +Y up
and authoring +X stays Unity +X.

Rules every asset follows:
    * one root empty per asset (the prefab root), named after the asset id
    * children are meshes or marker empties with identity rotation and unit scale;
      the object origin is the pivot of that part
    * material slot names come from PALETTE below
"""
import bpy, bmesh, os, json, math
from math import radians, sin, cos, pi
from mathutils import Vector, Matrix, Euler

SRC = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
DIRS = {k: os.path.join(SRC, k) for k in ("fbx", "blend", "previews")}
for _d in DIRS.values():
    os.makedirs(_d, exist_ok=True)
MANIFEST = os.path.join(SRC, "manifest.json")

# ----------------------------------------------------------------------------- materials
# name: (hex, metallic, roughness, emission strength, alpha)
PALETTE = {
    # station
    "HF_Hull":        ("#283D49", 0.30, 0.72, 0, 1),   # 舱壁蓝灰: wall, floor, console body
    "HF_HullDark":    ("#1A2932", 0.25, 0.82, 0, 1),   # recessed dark face of a panel
    "HF_HullLight":   ("#3A5360", 0.30, 0.66, 0, 1),   # pressed strips / raised trim
    "HF_Graphite":    ("#243038", 0.65, 0.50, 0, 1),   # 石墨: frames, seams, skeleton
    "HF_Carbon":      ("#0E1418", 0.20, 0.90, 0, 1),   # vents, nozzle interiors, rubber
    "HF_Alloy":       ("#9B958A", 0.55, 0.58, 0, 1),   # matte arch frame metal
    "HF_Bone":        ("#E6DAC5", 0.00, 0.40, 0, 1),   # 骨白陶瓷
    "HF_BoneShade":   ("#C9BCA4", 0.00, 0.48, 0, 1),   # ceramic second tone / edge
    "HF_Orange":      ("#C86232", 0.10, 0.34, 0, 1),   # 信号橙 enamel
    "HF_OrangeDark":  ("#8A3F1E", 0.10, 0.42, 0, 1),
    "HF_Glass":       ("#0B1519", 0.00, 0.06, 0, 0.62),  # smoke glass
    "HF_Emit_Warm":   ("#FFC27A", 0, 0.5, 2.6, 1),     # lamp troughs
    "HF_Emit_Engine": ("#FF9A3C", 0, 0.5, 3.0, 1),     # engine throat
    "HF_Emit_Cyan":   ("#61DDE5", 0, 0.5, 1.5, 1),     # 冰青: core, friendly
    "HF_Emit_Rose":   ("#F277A9", 0, 0.5, 1.5, 1),     # 玫红: hostile
    "HF_Emit_Lime":   ("#B9E074", 0, 0.5, 1.5, 1),     # 黄绿: pickup
    "HF_Emit_Amber":  ("#F2A33A", 0, 0.5, 1.6, 1),     # short warnings, service lamp
    "HF_Emit_Violet": ("#A070F0", 0, 0.5, 1.6, 1),     # warp / wave cue
    # fleet: same slot names as the existing Assets/HandFleet/Models/FleetPBR materials
    "Enamel":         ("#74465F", 0.15, 0.55, 0, 1),   # 梅紫搪瓷
    "EnamelLight":    ("#8F5B78", 0.15, 0.50, 0, 1),
    "EnamelShadow":   ("#54324A", 0.15, 0.62, 0, 1),
    "Gunmetal":       ("#2B2D33", 0.80, 0.50, 0, 1),
    "Titanium":       ("#7F838A", 0.90, 0.38, 0, 1),
    "Ceramic":        ("#E6DAC5", 0.00, 0.40, 0, 1),
    "Rose":           ("#F277A9", 0, 0.5, 1.5, 1),
    "Core":           ("#61DDE5", 0, 0.5, 1.5, 1),
    # sectors (build_sector_props.py)
    "HF_Rock":        ("#5A4E45", 0.00, 0.90, 0, 1),   # 小行星岩面
    "HF_RockLight":   ("#8A7262", 0.00, 0.88, 0, 1),   # lighter rock facets
    "HF_Solar":       ("#24324A", 0.40, 0.45, 0, 1),   # 太阳能板深蓝
}


def _lin(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def hexc(h, a=1.0):
    h = h.lstrip("#")
    return tuple(_lin(int(h[i:i + 2], 16) / 255) for i in (0, 2, 4)) + (a,)


def M(name):
    m = bpy.data.materials.get(name)
    if m:
        return m
    hx, metal, rough, emis, alpha = PALETTE[name]
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    col = hexc(hx)
    b.inputs["Base Color"].default_value = col
    b.inputs["Metallic"].default_value = metal
    b.inputs["Roughness"].default_value = rough
    if emis > 0:
        b.inputs["Emission Color"].default_value = col
        b.inputs["Emission Strength"].default_value = emis
    if alpha < 1:
        b.inputs["Alpha"].default_value = alpha
        try:
            m.surface_render_method = "BLENDED"
        except Exception:
            pass
    m.diffuse_color = col[:3] + (alpha,)
    m.metallic = metal
    m.roughness = rough
    return m


# ----------------------------------------------------------------------------- scene
ASSETS = []
STATS = {}


def reset():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    ASSETS.clear()
    STATS.clear()


def _link(ob):
    bpy.context.scene.collection.objects.link(ob)
    return ob


def _mat4(loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1)):
    if isinstance(scale, (int, float)):
        scale = (scale, scale, scale)
    r = Euler([radians(a) for a in rot], "XYZ").to_matrix().to_4x4()
    s = Matrix.Diagonal((scale[0], scale[1], scale[2], 1))
    return Matrix.Translation(loc) @ r @ s


def xf(ob, loc=(0, 0, 0), rot=(0, 0, 0), scale=(1, 1, 1)):
    """Bake a transform into the mesh data (object keeps identity rotation/scale)."""
    m = _mat4(loc, rot, scale)
    ob.data.transform(m)
    if m.determinant() < 0:
        ob.data.flip_normals()
    ob.data.update()
    return ob


def _obj(name, bm, mat, loc=None, rot=None, scale=None, recalc=True):
    if recalc:
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    ob = _link(bpy.data.objects.new(name, me))
    if mat:
        me.materials.append(M(mat))
    if loc or rot or scale:
        xf(ob, loc or (0, 0, 0), rot or (0, 0, 0), scale or (1, 1, 1))
    return ob


def _bevel_bm(bm, w, segs=1, angle=25):
    if w <= 0:
        return
    edges = [e for e in bm.edges if len(e.link_faces) == 2 and e.calc_face_angle(0) > radians(angle)]
    if edges:
        bmesh.ops.bevel(bm, geom=edges, offset=w, offset_type="OFFSET", segments=segs,
                        profile=0.5, affect="EDGES", clamp_overlap=True)


def bevel(ob, w, segs=1, angle=25):
    """Chamfer (segs=1) or round every edge sharper than `angle` degrees."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    _bevel_bm(bm, w, segs, angle)
    bm.to_mesh(ob.data)
    bm.free()
    return ob


def shade(ob, angle=35):
    me = ob.data
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.set_sharp_from_angle(angle=radians(angle))
    me.update()
    return ob


# ----------------------------------------------------------------------------- primitives
def box(name, size, loc=(0, 0, 0), rot=(0, 0, 0), mat=None, bev=0, segs=1):
    """Axis aligned box of `size` (x, y, z) centred on loc. bev = chamfer width."""
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1)
    bmesh.ops.scale(bm, vec=size, verts=bm.verts[:])
    _bevel_bm(bm, bev, segs)
    return _obj(name, bm, mat, loc, rot)


def prism(name, pts, depth, axis="Y", mat=None, bev=0, segs=1, off=0.0, loc=None, rot=None):
    """Extrude the 2D polygon `pts` by `depth`, centred at `off` along `axis`.
    axis 'Y': pts are (x, z)   axis 'X': pts are (y, z)   axis 'Z': pts are (x, y)"""
    bm = bmesh.new()

    def P(u, v, w):
        if axis == "Y":
            return (u, w, v)
        if axis == "X":
            return (w, u, v)
        return (u, v, w)

    lo = [bm.verts.new(P(u, v, off - depth / 2)) for u, v in pts]
    hi = [bm.verts.new(P(u, v, off + depth / 2)) for u, v in pts]
    n = len(pts)
    bm.faces.new(lo)
    bm.faces.new(hi)
    for i in range(n):
        bm.faces.new([lo[i], lo[(i + 1) % n], hi[(i + 1) % n], hi[i]])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    _bevel_bm(bm, bev, segs)
    return _obj(name, bm, mat, loc, rot)


def lathe(name, prof, segs=24, a0=0.0, a1=360.0, mat=None, closed=True, axis="Z",
          bev=0, loc=None, rot=None):
    """Revolve the (radius, height) profile about Z.
    Angles are compass style: 0 deg = +Y (forward), growing towards +X.
    closed=True wraps the profile into a ring section (and caps a partial sweep).
    closed=False: open profile; start/end it at radius 0 to get a solid.
    axis 'Y' / 'X' re-aims the revolve axis (profile height then runs along +Y / +X)."""
    bm = bmesh.new()
    full = abs((a1 - a0) - 360.0) < 1e-6
    n = segs if full else segs + 1
    rings = []
    for i in range(n):
        a = radians(a0 + (a1 - a0) * i / segs)
        s, c = sin(a), cos(a)
        rings.append([bm.verts.new((r * s, r * c, z)) for r, z in prof])
    m = len(prof)
    pm = m if closed else m - 1
    for i in range(segs):
        A, B = rings[i], rings[(i + 1) % n]
        for j in range(pm):
            j2 = (j + 1) % m
            try:
                bm.faces.new([A[j], A[j2], B[j2], B[j]])
            except ValueError:
                pass
    if not full and closed:
        bm.faces.new(rings[0])
        bm.faces.new(rings[-1])
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-7)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    _bevel_bm(bm, bev)
    ob = _obj(name, bm, mat)
    if axis == "Y":
        xf(ob, rot=(-90, 0, 0))
    elif axis == "X":
        xf(ob, rot=(0, 90, 0))
    if loc or rot:
        xf(ob, loc or (0, 0, 0), rot or (0, 0, 0))
    return ob


def loft(name, sections, mat=None, cap=True, bev=0, loc=None, rot=None):
    """Skin a list of cross-sections (each a list of 3D points, same count)."""
    bm = bmesh.new()
    rings = [[bm.verts.new(p) for p in sec] for sec in sections]
    n = len(rings[0])
    for a, b in zip(rings, rings[1:]):
        for i in range(n):
            bm.faces.new([a[i], a[(i + 1) % n], b[(i + 1) % n], b[i]])
    if cap:
        bm.faces.new(rings[0])
        bm.faces.new(rings[-1])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    _bevel_bm(bm, bev)
    return _obj(name, bm, mat, loc, rot)


def rsec(y, w, h, cx=0.0, cz=0.0, ch=0.0, top=1.0, bot=1.0):
    """Chamfered rectangle cross-section in the XZ plane at depth y (for loft()).
    top / bot scale the width of the upper / lower edge (trapezoids)."""
    hw, hh = w / 2, h / 2
    if ch <= 0:
        return [(cx - hw * bot, y, cz - hh), (cx + hw * bot, y, cz - hh),
                (cx + hw * top, y, cz + hh), (cx - hw * top, y, cz + hh)]
    c = min(ch, hw * 0.95, hh * 0.95)
    return [(cx - hw * bot + c, y, cz - hh), (cx + hw * bot - c, y, cz - hh),
            (cx + hw * bot, y, cz - hh + c), (cx + hw * top, y, cz + hh - c),
            (cx + hw * top - c, y, cz + hh), (cx - hw * top + c, y, cz + hh),
            (cx - hw * top, y, cz + hh - c), (cx - hw * bot, y, cz - hh + c)]


def crect(w, h, ch=0.0, cx=0.0, cy=0.0):
    """2D chamfered rectangle (8 points, or 4 when ch == 0), counter-clockwise."""
    hw, hh = w / 2, h / 2
    if ch <= 0:
        return [(cx - hw, cy - hh), (cx + hw, cy - hh), (cx + hw, cy + hh), (cx - hw, cy + hh)]
    c = min(ch, hw * 0.98, hh * 0.98)
    return [(cx - hw + c, cy - hh), (cx + hw - c, cy - hh), (cx + hw, cy - hh + c), (cx + hw, cy + hh - c),
            (cx + hw - c, cy + hh), (cx - hw + c, cy + hh), (cx - hw, cy + hh - c), (cx - hw, cy - hh + c)]


def frame(name, outer, inner, depth, axis="Y", mat=None, bev=0, off=0.0, loc=None, rot=None):
    """Picture-frame solid between two 2D loops with the same point count (see prism for axes)."""
    bm = bmesh.new()

    def P(u, v, w):
        if axis == "Y":
            return (u, w, v)
        if axis == "X":
            return (w, u, v)
        return (u, v, w)

    n = len(outer)
    lo_o = [bm.verts.new(P(u, v, off - depth / 2)) for u, v in outer]
    hi_o = [bm.verts.new(P(u, v, off + depth / 2)) for u, v in outer]
    lo_i = [bm.verts.new(P(u, v, off - depth / 2)) for u, v in inner]
    hi_i = [bm.verts.new(P(u, v, off + depth / 2)) for u, v in inner]
    for i in range(n):
        j = (i + 1) % n
        bm.faces.new([lo_o[i], lo_o[j], lo_i[j], lo_i[i]])
        bm.faces.new([hi_o[i], hi_o[j], hi_i[j], hi_i[i]])
        bm.faces.new([lo_o[i], lo_o[j], hi_o[j], hi_o[i]])
        bm.faces.new([lo_i[i], lo_i[j], hi_i[j], hi_i[i]])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    _bevel_bm(bm, bev)
    return _obj(name, bm, mat, loc, rot)


def cyl(name, r, h, segs=24, axis="Z", mat=None, r2=None, bev=0, loc=None, rot=None):
    """Cylinder / cone centred on the origin. r = radius at -axis end, r2 at +axis end."""
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, cap_tris=False, segments=segs,
                          radius1=r, radius2=r if r2 is None else r2, depth=h)
    _bevel_bm(bm, bev)
    ob = _obj(name, bm, mat)
    if axis == "Y":
        xf(ob, rot=(-90, 0, 0))
    elif axis == "X":
        xf(ob, rot=(0, 90, 0))
    if loc or rot:
        xf(ob, loc or (0, 0, 0), rot or (0, 0, 0))
    return ob


def sphere(name, r, segs=24, rings=12, mat=None, loc=None, scale=None):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=segs, v_segments=rings, radius=r)
    return _obj(name, bm, mat, loc, None, scale)


def ico(name, r, sub=2, mat=None, loc=None, scale=None):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=r)
    return _obj(name, bm, mat, loc, None, scale)


def torus(name, R, r, segs=32, tube=8, a0=0.0, a1=360.0, mat=None, axis="Z", loc=None, rot=None):
    prof = [(R + r * cos(2 * pi * i / tube), r * sin(2 * pi * i / tube)) for i in range(tube)]
    return lathe(name, prof, segs, a0, a1, mat, True, axis, 0, loc, rot)


def pipe(name, pts, r, segs=8, mat=None, smooth=False, res=6):
    """Round tube through 3D points. smooth=True rounds the corners (bezier)."""
    cu = bpy.data.curves.new(name + "_cu", "CURVE")
    cu.dimensions = "3D"
    cu.bevel_depth = r
    cu.bevel_resolution = max(0, segs // 4 - 1)
    cu.use_fill_caps = True
    if smooth:
        sp = cu.splines.new("BEZIER")
        sp.bezier_points.add(len(pts) - 1)
        for bp, p in zip(sp.bezier_points, pts):
            bp.co = p
            bp.handle_left_type = bp.handle_right_type = "AUTO"
        sp.resolution_u = res
    else:
        sp = cu.splines.new("POLY")
        sp.points.add(len(pts) - 1)
        for sp_p, p in zip(sp.points, pts):
            sp_p.co = (p[0], p[1], p[2], 1)
    tmp = _link(bpy.data.objects.new(name + "_tmp", cu))
    dg = bpy.context.evaluated_depsgraph_get()
    dg.update()
    me = bpy.data.meshes.new_from_object(tmp.evaluated_get(dg))
    me.name = name
    bpy.data.objects.remove(tmp, do_unlink=True)
    bpy.data.curves.remove(cu)
    ob = _link(bpy.data.objects.new(name, me))
    if mat:
        me.materials.append(M(mat))
    return ob


# ----------------------------------------------------------------------------- editing
def dup(ob, name=None):
    c = ob.copy()
    c.data = ob.data.copy()
    c.name = name or ob.name
    c.data.name = c.name
    return _link(c)


def mirror(ob, name=None, axis="X"):
    """Mirrored copy across the plane through the world origin."""
    c = dup(ob, name)
    s = {"X": (-1, 1, 1), "Y": (1, -1, 1), "Z": (1, 1, -1)}[axis]
    lx = c.location.copy()
    c.location = (0, 0, 0)
    xf(c, loc=lx)
    xf(c, scale=s)
    return c


def rcopy(ob, deg, name=None, axis="Z"):
    """Copy rotated about a world axis through the origin (baked)."""
    c = dup(ob, name)
    lx = c.location.copy()
    c.location = (0, 0, 0)
    xf(c, loc=lx)
    xf(c, rot={"X": (deg, 0, 0), "Y": (0, deg, 0), "Z": (0, 0, deg)}[axis])
    return c


def radial(ob, count, name=None, axis="Z", start=0.0, sweep=360.0, keep=True):
    """`count` copies spread over `sweep` degrees. Returns the list (original first if keep)."""
    out = [ob] if keep else []
    step = sweep / count
    for i in range(1 if keep else 0, count):
        out.append(rcopy(ob, start + step * i, (name or ob.name) + "_%d" % i, axis))
    return out


def set_mat(ob, mat):
    ob.data.materials.clear()
    ob.data.materials.append(M(mat))
    return ob


def mat_faces(ob, mat, pred):
    """Assign `mat` to faces where pred(center: Vector, normal: Vector) is true."""
    me = ob.data
    idx = None
    for i, m in enumerate(me.materials):
        if m and m.name == mat:
            idx = i
    if idx is None:
        me.materials.append(M(mat))
        idx = len(me.materials) - 1
    for p in me.polygons:
        if pred(p.center, p.normal):
            p.material_index = idx
    return ob


def join(name, parts, origin=(0, 0, 0)):
    """Merge parts into one mesh (material slots are merged by name). The parts are removed.
    `origin` becomes the pivot of the result."""
    parts = [p for p in parts if p is not None]
    bm = bmesh.new()
    mats = []
    for ob in parts:
        me = ob.data
        imap = []
        for m in me.materials:
            if m not in mats:
                mats.append(m)
            imap.append(mats.index(m))
        nv, nf = len(bm.verts), len(bm.faces)
        bm.from_mesh(me)
        bm.verts.ensure_lookup_table()
        bm.faces.ensure_lookup_table()
        mw = ob.matrix_basis
        for i in range(nv, len(bm.verts)):
            bm.verts[i].co = mw @ bm.verts[i].co
        for i in range(nf, len(bm.faces)):
            f = bm.faces[i]
            f.material_index = imap[f.material_index] if imap and f.material_index < len(imap) else 0
    o = Vector(origin)
    for v in bm.verts:
        v.co -= o
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for m in mats:
        me.materials.append(m)
    for ob in parts:
        old = ob.data
        bpy.data.objects.remove(ob, do_unlink=True)
        if old.users == 0:
            bpy.data.meshes.remove(old)
    res = _link(bpy.data.objects.new(name, me))
    res.location = o
    return res


def set_origin(ob, point):
    """Move the pivot to `point` (world) without moving the geometry."""
    p = Vector(point)
    d = p - ob.location
    ob.data.transform(Matrix.Translation(-d))
    ob.location = p
    return ob


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def split_ngons(ob):
    """Triangulate faces with more than four corners. Caps made by prism / loft / lathe are single
    n-gons and some are concave; splitting them here means the importer never has to guess."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    big = [f for f in bm.faces if len(f.verts) > 4]
    if big:
        bmesh.ops.triangulate(bm, faces=big)
        bm.to_mesh(ob.data)
    bm.free()


def box_uv(ob, scale=1.0):
    """Box projection, 1 UV unit = 1/scale metres. Gives every mesh a usable UV0."""
    me = ob.data
    if me.uv_layers:
        return
    uv = me.uv_layers.new(name="UV0")
    for p in me.polygons:
        n = p.normal
        ax = max(range(3), key=lambda i: abs(n[i]))
        for li in p.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co + ob.location
            if ax == 0:
                u, v = co.y, co.z
            elif ax == 1:
                u, v = co.x, co.z
            else:
                u, v = co.x, co.y
            uv.data[li].uv = (u * scale, v * scale)


# ----------------------------------------------------------------------------- assets
def _clean(name):
    """Strip Blender's automatic .001 suffix."""
    import re
    return re.sub(r"\.\d{3}$", "", name)


def asset(name, parts=(), note=""):
    """Create the root empty of an asset and parent `parts` to it."""
    root = _link(bpy.data.objects.new(name, None))
    root.empty_display_type = "PLAIN_AXES"
    root.empty_display_size = 0.05
    root["note"] = note
    for p in parts:
        if p is not None:
            p.parent = root
            p["part"] = _clean(p.name)
    ASSETS.append(root)
    return root


def node(name, loc, parent, size=0.01):
    """Marker empty (muzzle, dock, snap point ...)."""
    e = _link(bpy.data.objects.new(name, None))
    e.empty_display_type = "ARROWS"
    e.empty_display_size = size
    e.location = loc
    e.parent = parent
    e["part"] = name
    return e


def members(root):
    return [root] + list(root.children_recursive)


def meshes(root):
    return [o for o in members(root) if o.type == "MESH"]


def bounds(objs):
    bpy.context.view_layer.update()
    lo = Vector((1e9, 1e9, 1e9))
    hi = Vector((-1e9, -1e9, -1e9))
    for o in objs:
        if o.type != "MESH":
            continue
        for c in o.bound_box:
            w = o.matrix_world @ Vector(c)
            for i in range(3):
                lo[i] = min(lo[i], w[i])
                hi[i] = max(hi[i], w[i])
    return lo, hi


def _turn(objs):
    """Rotate an asset 180 degrees about Z in place (mesh data + local positions)."""
    done = set()
    r = Matrix.Rotation(pi, 4, "Z")
    for o in objs:
        if o.type == "MESH" and o.data.name not in done:
            o.data.transform(r)
            o.data.update()
            done.add(o.data.name)
        o.location = (-o.location.x, -o.location.y, o.location.z)


def finish(root, smooth=35, export=True, uv_scale=1.0):
    """Shade, UV, record stats and export the asset to fbx/<name>.fbx. Call once per asset,
    while the root is still at the world origin."""
    # Part names repeat between assets ("Body", "Armor 1", "Muzzle"). Blender needs unique object
    # names, so parts carry their clean name while this asset is exported and are stored in the
    # .blend as "<asset>.<part>" afterwards.
    kids = [o for o in members(root) if o is not root]
    for o in kids:
        if "part" not in o:
            o["part"] = _clean(o.name)
    for o in kids:
        o.name = "__tmp__" + o["part"]
    for o in kids:
        o.name = o["part"]
        assert o.name == o["part"], "part name %s is taken" % o["part"]
    ms = meshes(root)
    for o in ms:
        split_ngons(o)
        if smooth:
            shade(o, smooth)
        box_uv(o, uv_scale)
    lo, hi = bounds(ms)
    size = hi - lo
    STATS[root.name] = {
        "note": root.get("note", ""),
        "tris": sum(tris(o) for o in ms),
        # Unity axes: x = authoring x, y = authoring z, z = authoring y
        "size_m_unity_xyz": [round(size.x, 4), round(size.z, 4), round(size.y, 4)],
        "parts": {o.name: {"tris": tris(o), "materials": [m.name for m in o.data.materials]} for o in ms},
        "nodes": [o.name for o in members(root) if o.type == "EMPTY" and o is not root],
        "materials": sorted({m.name for o in ms for m in o.data.materials}),
    }
    if export:
        export_fbx(root)
    for o in kids:
        o.name = root.name + "." + o["part"]
        if o.type == "MESH":
            o.data.name = o.name
    return root


def export_fbx(root):
    objs = members(root)
    keep = root.location.copy()
    root.location = (0, 0, 0)
    _turn(objs)
    bpy.context.view_layer.update()
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = root
    bpy.ops.export_scene.fbx(
        filepath=os.path.join(DIRS["fbx"], root.name + ".fbx"), use_selection=True,
        object_types={"EMPTY", "MESH"}, axis_forward="-Z", axis_up="Y",
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS", bake_space_transform=True,
        mesh_smooth_type="OFF", use_mesh_modifiers=False, add_leaf_bones=False, bake_anim=False,
        use_custom_props=False)
    _turn(objs)
    root.location = keep
    bpy.context.view_layer.update()


def layout(roots=None, gap=0.15, row_width=None):
    """Spread asset roots along X (wrapping into rows along -Y) so the .blend is browsable."""
    roots = roots or ASSETS
    sizes = []
    for r in roots:
        r.location = (0, 0, 0)
    bpy.context.view_layer.update()
    for r in roots:
        lo, hi = bounds(meshes(r))
        sizes.append((lo, hi))
    total = sum(hi.x - lo.x + gap for lo, hi in sizes)
    row_width = row_width or max(total / max(1, round(len(roots) ** 0.5)), max(hi.x - lo.x for lo, hi in sizes))
    x = y = 0.0
    row_d = 0.0
    for r, (lo, hi) in zip(roots, sizes):
        w, d = hi.x - lo.x, hi.y - lo.y
        if x > 0 and x + w > row_width:
            x = 0.0
            y -= row_d + gap
            row_d = 0.0
        r.location = (x - lo.x, y - hi.y, 0)
        x += w + gap
        row_d = max(row_d, d)
    bpy.context.view_layer.update()


def save(blend_name):
    """Save the .blend and merge this run's stats into manifest.json."""
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(DIRS["blend"], blend_name), compress=True)
    data = {}
    if os.path.exists(MANIFEST):
        with open(MANIFEST, "r", encoding="utf-8") as f:
            data = json.load(f)
    for k, v in STATS.items():
        v["blend"] = blend_name
        data[k] = v
    with open(MANIFEST, "w", encoding="utf-8") as f:
        json.dump(dict(sorted(data.items())), f, indent=1, ensure_ascii=False)


# ----------------------------------------------------------------------------- preview renders
_STUDIO = {}


def studio(res=(1280, 960), samples=40, bg="#5B6A7E"):
    """Neutral studio: blue-grey backdrop, warm key, cool fill (like the concept sheets)."""
    sc = bpy.context.scene
    sc.render.engine = "CYCLES"
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        for kind in ("OPTIX", "CUDA", "HIP", "ONEAPI"):
            try:
                prefs.compute_device_type = kind
                prefs.get_devices()
                devs = [d for d in prefs.devices if d.type == kind]
                if devs:
                    for d in prefs.devices:
                        d.use = d.type == kind
                    sc.cycles.device = "GPU"
                    break
            except Exception:
                continue
    except Exception:
        pass
    sc.cycles.samples = samples
    sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 4
    sc.render.resolution_x, sc.render.resolution_y = res
    sc.render.film_transparent = False
    sc.view_settings.view_transform = "Standard"
    sc.view_settings.look = "None"
    sc.render.image_settings.file_format = "PNG"
    w = sc.world or bpy.data.worlds.new("HF_World")
    sc.world = w
    w.use_nodes = True
    bgn = w.node_tree.nodes["Background"]
    bgn.inputs[0].default_value = hexc(bg)
    bgn.inputs[1].default_value = 1.15
    if _STUDIO:
        return
    gm = bpy.data.materials.new("_Backdrop")
    gm.use_nodes = True
    b = gm.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = hexc(bg)
    b.inputs["Roughness"].default_value = 0.95
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=1)
    me = bpy.data.meshes.new("_Backdrop")
    bm.to_mesh(me)
    bm.free()
    me.materials.append(gm)
    g = _link(bpy.data.objects.new("_Backdrop", me))

    def sun(name, col, power, rot, shadow=True, angle=18):
        d = bpy.data.lights.new(name, "SUN")
        d.color = hexc(col)[:3]
        d.energy = power
        d.angle = radians(angle)
        d.use_shadow = shadow
        o = _link(bpy.data.objects.new(name, d))
        o.rotation_euler = [radians(a) for a in rot]
        return o

    lights = [sun("_Key", "#FFE9D2", 5.2, (48, 0, 140)),
              sun("_Fill", "#A9C8FF", 1.7, (62, 0, -75), False),
              sun("_Rim", "#DCE8FF", 2.2, (115, 0, -20), False)]
    cd = bpy.data.cameras.new("_Cam")
    cd.lens = 70
    cam = _link(bpy.data.objects.new("_Cam", cd))
    sc.camera = cam
    _STUDIO.update(ground=g, cam=cam, lights=lights)


def studio_objects():
    return [_STUDIO["ground"], _STUDIO["cam"]] + _STUDIO["lights"] if _STUDIO else []


VIEWS = {  # azimuth from front (+Y) towards +X, elevation; degrees
    "hero": (38, 24), "rear": (148, 30), "side": (90, 6), "top": (0.01, 89), "front": (0, 8),
    "back": (180, 12), "low": (32, 6),
}


def render(objs, name, view="hero", ground=None, margin=1.1, res=None, lens=70):
    """Render `objs` (asset roots or objects) alone to previews/<name>.png.
    view: key of VIEWS or (azimuth, elevation). ground: z of the backdrop plane
    (None = a little below the asset)."""
    if not _STUDIO:
        studio()
    sc = bpy.context.scene
    if res:
        sc.render.resolution_x, sc.render.resolution_y = res
    show = set()
    for o in objs:
        show.update(members(o))
    extra = set(studio_objects())
    for o in sc.objects:
        o.hide_render = not (o in show or o in extra)
    lo, hi = bounds([o for o in show])
    ctr = (lo + hi) / 2
    rad = (hi - lo).length / 2
    az, el = VIEWS[view] if isinstance(view, str) else view
    az, el = radians(az), radians(el)
    d = Vector((sin(az) * cos(el), cos(az) * cos(el), sin(el)))
    cam = _STUDIO["cam"]
    cam.data.lens = lens
    aspect = sc.render.resolution_x / sc.render.resolution_y
    th = 18 / lens
    tv = 18 / lens / aspect
    q = (-d).to_track_quat("-Z", "Y")
    right, up = q @ Vector((1, 0, 0)), q @ Vector((0, 1, 0))
    dist = 0.0
    for ix in (lo.x, hi.x):
        for iy in (lo.y, hi.y):
            for iz in (lo.z, hi.z):
                rel = Vector((ix, iy, iz)) - ctr
                dist = max(dist, rel.dot(d) + max(abs(rel.dot(right)) / th, abs(rel.dot(up)) / tv))
    dist *= margin
    cam.location = ctr + d * dist
    cam.rotation_euler = q.to_euler()
    cam.data.clip_start = dist * 0.02
    cam.data.clip_end = dist * 40
    g = _STUDIO["ground"]
    g.scale = (rad * 400, rad * 400, 1)
    g.hide_render = ground == "none"
    if ground != "none":
        g.location = (ctr.x, ctr.y, lo.z - rad * 0.12 if ground is None else ground)
    sc.render.filepath = os.path.join(DIRS["previews"], name + ".png")
    bpy.ops.render.render(write_still=True)
    for o in sc.objects:
        o.hide_render = False
    return sc.render.filepath


def sheet(name, files, cols=2):
    """Stitch rendered PNGs into one sheet previews/<name>.png and delete the parts."""
    import numpy as np
    tiles = []
    for f in files:
        im = bpy.data.images.load(f)
        w, h = im.size
        a = np.empty(w * h * 4, dtype=np.float32)
        im.pixels.foreach_get(a)
        tiles.append(a.reshape(h, w, 4))
        bpy.data.images.remove(im)
    h, w = tiles[0].shape[:2]
    rows = (len(tiles) + cols - 1) // cols
    out = np.zeros((rows * h, cols * w, 4), dtype=np.float32)
    out[..., 3] = 1
    for i, t in enumerate(tiles):
        r, c = divmod(i, cols)
        y0 = (rows - 1 - r) * h
        out[y0:y0 + h, c * w:(c + 1) * w] = t
    img = bpy.data.images.new("_sheet", cols * w, rows * h, alpha=False)
    img.pixels.foreach_set(out.ravel())
    img.filepath_raw = os.path.join(DIRS["previews"], name + ".png")
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)
    for f in files:
        if os.path.basename(f) != name + ".png":
            os.remove(f)


def turnaround(root, name=None, views=("hero", "rear", "side", "top"), res=(960, 720), ground=None):
    """Four-view sheet of one asset."""
    name = name or root.name
    files = [render([root], "%s__%s" % (name, v if isinstance(v, str) else i), v, ground, res=res)
             for i, v in enumerate(views)]
    sheet(name, files, 2)
