"""Sector props: background debris for the three sector skies and the Warden boss warship parts.

    A01_Asteroid_a..d  low-poly faceted rocks about 1 m across (HF_Rock + a few HF_RockLight facets),
                       pivot = bounding-box centre. Scale freely at runtime (DriftField fits by longest side).
    X10_Satellite      orbital defence satellite, 1.54 m span: bone-white body + orange band, two HF_Solar wings
                       (Wing_L / Wing_R, pivot at the shoulder, rotate about X), cyan lamp + `Light` node.
    X11_WreckPlate     torn enemy hull chunk ~1.2 m: curved Enamel plate, Gunmetal torn edges and ribs, dim Rose strip.
    B01_WardenHull     Warden boss hull v2, built to be destroyed in stages (the game shows / hides children by name).
                       Origin = core centre, +Y (Unity +Z) faces the player. Round 0.56 m opening in the middle.
                       Frame            what always stays: ring hoop, inner hull, bulkheads, chin, pod cradles, turret
                                        mounts, with HF_Emit_Engine ember strips that only show once armour is gone
                       Armor_Pod_L/R    outer wing section next to each pod cradle (+ the prong plates)
                       Armor_Turret_L/R inner wing section above the chin, with the barbette round the turret mount
                       Armor_Ring       cowl of the central ring: outer band, enamel arcs, crown, keel
                       Lights           rose strips (Rose)
                       Nodes: Core, Pod_L / Pod_R, Node 1..3 (shield emitters on the ring), Turret_L / Turret_R (mount
                       face on the wing front), Petal 1..4 (centres of the four core petals, 45 / 135 / 225 / 315 deg).
    B02_WeaponPod      0.26 m cannon pod: Shell (Ceramic + HF_Orange clamps), Barrel (Gunmetal, Rose muzzle), `Muzzle`
                       node at the barrel tip. Origin = pod centre, sits on B01 Pod_L / Pod_R.
    B03_ShieldNode     0.08 m emitter: Base (Titanium) + Glow (HF_Emit_Violet). Origin = base bottom, emits toward +Y.
    B04_Turret         0.14 m twin-barrel turret: Base, Barrel (pivot at the barrel root), `Muzzle` node between the
                       muzzles. Origin = base centre, barrels toward +Y, sits on B01 Turret_L / Turret_R.
    B05_CorePetal      one quadrant of the core's front armour (radius 0.04-0.25 m, 0.12-0.16 m in front of the core
                       centre), centred on the 45 degree diagonal. Origin = core centre: place four copies there and
                       turn them 0 / 90 / 180 / 270 degrees about the forward axis. Plate = backing plate.
    X20_UpgradeCard    hologram card frame 0.10 x 0.13 x 0.004 m for the in-world upgrade menu: Frame (HF_Emit_Cyan
                       border, corner brackets, bottom tab) + Back (Gunmetal, 2 mm behind the frame front). Faces +Y.

Damage stages (B02..B05): Break1 / Break2 are armour panels cut out of the part, Scar1 / Scar2 the glowing internals
under them. Intact = Break1 + Break2 shown, Scar1 + Scar2 hidden. Stage 1 = hide Break1, show Scar1. Stage 2 = also
hide Break2, show Scar2. The scars lie below the panel surface, and the part keeps a closed dark pocket under each
panel, so any combination is safe to show.

Same frame and exporter as every other build_*.py (hf_lib). Run (Blender 5.2):
    blender -b --python build_sector_props.py [-- norender] [only=B0,X20]
`only=` builds just the builders whose function name starts with one of the prefixes (FBX + previews are written,
HF_Sectors.blend and manifest.json are left alone). Previews: A01_Asteroids, X10 / X11 / X20 turnarounds, one sheet
per boss part (intact, intact rear, stage 1, stage 2; for B01: intact, rear, bare frame x 2), B01_Warden_Assembly
(intact boss), B01_Warden_Damaged, B01_Warden_F16Check (the boss around the real F16 Gatekeeper).
"""
import sys, os, random
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh
from math import radians, sin, cos, pi, atan2, asin
from mathutils import Vector, Matrix
import hf_lib as L


# ----------------------------------------------------------------------------- helpers
def rod(name, p0, p1, r, segs=8, mat="Gunmetal", r2=None):
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    ob = L.cyl(name, r, d.length, segs, "Z", mat, r2=r2)
    ob.data.transform(Matrix.Translation((p0 + p1) / 2) @ d.to_track_quat("Z", "Y").to_matrix().to_4x4())
    ob.data.update()
    return ob


def centre_pivot(ob):
    lo, hi = L.bounds([ob])
    return L.set_origin(ob, (lo + hi) / 2)


def ysec(x, y0, y1, z0, z1, ch=0.0):
    """Chamfered rectangle in the YZ plane at x (for L.loft): y0..y1 depth, z0..z1 height."""
    cy, cz, hy, hz = (y0 + y1) / 2, (z0 + z1) / 2, (y1 - y0) / 2, (z1 - z0) / 2
    c = min(ch, hy * 0.9, hz * 0.9)
    if c <= 0:
        pts = [(cy - hy, cz - hz), (cy + hy, cz - hz), (cy + hy, cz + hz), (cy - hy, cz + hz)]
    else:
        pts = [(cy - hy + c, cz - hz), (cy + hy - c, cz - hz), (cy + hy, cz - hz + c), (cy + hy, cz + hz - c),
               (cy + hy - c, cz + hz), (cy - hy + c, cz + hz), (cy - hy, cz + hz - c), (cy - hy, cz - hz + c)]
    return [(x, y, z) for y, z in pts]


def lerp_keys(keys, x):
    """Piecewise-linear lookup in [(x, value-tuple), ...]."""
    if x <= keys[0][0]:
        return keys[0][1]
    for (xa, a), (xb, b) in zip(keys, keys[1:]):
        if x <= xb:
            t = (x - xa) / (xb - xa)
            return tuple(u + (v - u) * t for u, v in zip(a, b))
    return keys[-1][1]


# ============================================================================= asteroids
def rock(name, n, dims, seed, dents=3, light_frac=0.14):
    rnd = random.Random(seed)
    bm = bmesh.new()
    vs = []
    for _ in range(n):
        v = Vector((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, 1))).normalized()
        v *= 1.0 + rnd.uniform(-0.13, 0.10)
        vs.append(bm.verts.new((v.x * dims[0] / 2, v.y * dims[1] / 2, v.z * dims[2] / 2)))
    res = bmesh.ops.convex_hull(bm, input=vs)
    bmesh.ops.delete(bm, geom=[g for g in res["geom_interior"] if isinstance(g, bmesh.types.BMVert)], context="VERTS")
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context="VERTS")
    # a few shallow crater dents and one flat-ish fracture so it is not a pebble
    for k in range(dents):
        dvec = Vector((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, 1))).normalized()
        cone, depth = rnd.uniform(0.80, 0.90), rnd.uniform(0.10, 0.18)
        for v in bm.verts:
            c = v.co.normalized().dot(dvec)
            if c > cone:
                t = (c - cone) / (1 - cone)
                v.co *= 1.0 - depth * (t ** 0.7) * (1.0 if k else 0.6)
    for _ in range(2):
        cut = Vector((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, 1))).normalized()
        lim = min(dims) / 2 * rnd.uniform(0.55, 0.70)
        for v in bm.verts:
            h = v.co.dot(cut)
            if h > lim:
                v.co -= cut * (h - lim) * 0.9
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    ob = L._obj(name, bm, "HF_Rock")
    L.mat_faces(ob, "HF_RockLight", lambda c, nrm: (nrm.z > 0.45 and rnd.random() < 0.45) or rnd.random() < light_frac * 0.5)
    return centre_pivot(ob)


def asteroids():
    spec = [("a", 185, (1.00, 0.92, 0.84), 11, 3, "圆钝块"),
            ("b", 170, (1.22, 0.70, 0.66), 23, 3, "长条块"),
            ("c", 180, (1.00, 0.86, 0.52), 37, 2, "扁平碎片"),
            ("d", 240, (0.92, 0.90, 0.86), 41, 5, "坑洼块")]
    roots = []
    for key, n, dims, seed, dents, desc in spec:
        body = rock("Body", n, dims, seed, dents)
        root = L.asset("A01_Asteroid_" + key, [body],
                       "背景小行星(%s)，约 %.1f m，枢轴=包围盒中心，平直面片着色。HF_Rock + 少量 HF_RockLight 亮面" % (desc, max(dims)))
        roots.append(L.finish(root, smooth=0))
    return roots


# ============================================================================= X10 satellite
def X10_satellite():
    p = []
    body = L.cyl("body", 0.16, 0.44, 8, "Y", "HF_Bone", bev=0.008)
    L.xf(body, rot=(0, 22.5, 0))
    p.append(body)
    band = L.cyl("band", 0.168, 0.10, 8, "Y", "HF_Orange", bev=0.004, loc=(0, 0.02, 0))
    L.xf(band, rot=(0, 22.5, 0))
    p.append(band)
    for y in (-0.15, 0.15):
        seam = L.cyl("seam", 0.163, 0.012, 8, "Y", "HF_BoneShade", loc=(0, y, 0))
        L.xf(seam, rot=(0, 22.5, 0))
        p.append(seam)
    nose = L.cyl("nose", 0.15, 0.07, 8, "Y", "HF_BoneShade", r2=0.10, loc=(0, 0.255, 0))
    L.xf(nose, rot=(0, 22.5, 0))
    p.append(nose)
    p.append(L.cyl("lensring", 0.07, 0.02, 16, "Y", "HF_Graphite", loc=(0, 0.297, 0)))
    lamp = L.cyl("lamp", 0.048, 0.012, 16, "Y", "HF_Emit_Cyan", loc=(0, 0.305, 0))
    # rear: graphite service ring + nozzle
    p.append(L.cyl("rear", 0.13, 0.05, 12, "Y", "HF_Graphite", loc=(0, -0.245, 0)))
    p.append(L.cyl("nozzle", 0.05, 0.07, 12, "Y", "HF_Carbon", r2=0.075, loc=(0, -0.300, 0)))
    p.append(L.lathe("nozzle_in", [(0.045, -0.334), (0.068, -0.334), (0.068, -0.330), (0.045, -0.330)], 12, axis="Y",
                     mat="HF_Graphite"))
    # top antenna mast + dish, side sensor box
    p.append(rod("mast", (0, -0.08, 0.15), (0, -0.08, 0.36), 0.008, 6, "HF_Graphite"))
    p.append(L.lathe("dish", [(0, 0.0), (0.07, 0.025), (0.075, 0.032), (0.0, 0.012)], 12, closed=True, mat="HF_Bone",
                     loc=(0, -0.08, 0.34)))
    p.append(L.box("tip", (0.016, 0.016, 0.03), (0, -0.08, 0.385), mat="HF_Orange"))
    p.append(L.box("sensor", (0.07, 0.12, 0.06), (0, 0.06, -0.165), mat="HF_Graphite", bev=0.006))
    p.append(L.box("sensorlens", (0.04, 0.01, 0.03), (0, 0.124, -0.165), mat="HF_Carbon"))
    body = L.join("Body", p + [lamp])

    wings = []
    for s, nm in ((-1, "Wing_L"), (1, "Wing_R")):
        w = [rod("arm", (s * 0.15, 0, 0), (s * 0.31, 0, 0), 0.02, 8, "HF_Graphite")]
        w.append(L.box("yoke", (0.03, 0.06, 0.05), (s * 0.31, 0, 0), mat="HF_Alloy", bev=0.004))
        cx = s * 0.55
        w.append(L.box("panel", (0.46, 0.27, 0.010), (cx, 0, 0), mat="HF_Solar"))
        w.append(L.frame("rim", L.crect(0.47, 0.28, cx=cx), L.crect(0.455, 0.265, cx=cx), 0.016, "Z", "HF_Graphite"))
        for k in (-1, 1):
            w.append(L.box("div", (0.006, 0.265, 0.014), (cx + k * 0.077, 0, 0), mat="HF_Graphite"))
        w.append(L.box("divh", (0.455, 0.006, 0.014), (cx, 0, 0), mat="HF_Graphite"))
        wings.append(L.join(nm, w, origin=(s * 0.15, 0, 0)))
    root = L.asset("X10_Satellite", [body] + wings,
                   "轨道防御卫星 翼展 1.54 m。Body 骨白+橙带+青色灯；Wing_L/R 太阳翼(HF_Solar)，枢轴在肩部 x=±0.15，绕本地 X 轴转动。"
                   "Light=青色灯中心；枢轴=机身中心，灯朝 +Z")
    L.node("Light", (0, 0.312, 0), root, 0.03)
    return L.finish(root, smooth=30)


# ============================================================================= X11 wreck plate
def crumple(x, z):
    return 0.013 * sin(9.0 * x + 1.3) * cos(7.0 * z)


def X11_wreck():
    rnd = random.Random(7)
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=13, y_segments=10, size=0.66)
    # create_grid lies in XY; keep faces inside a jagged outline
    def lim(th):
        return 0.52 * (1 + 0.16 * sin(3 * th + 0.7) + 0.09 * sin(7 * th + 2.1)) * (1 if (int(th * 9) % 2) else 0.9)
    dead = []
    for f in bm.faces:
        c = f.calc_center_median()
        r, th = c.length, atan2(c.y, c.x)
        if r > lim(th) * (1.0 if abs(c.y) < 0.4 else 0.85) or abs(c.y) > 0.42:
            dead.append(f)
    bmesh.ops.delete(bm, geom=dead, context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    for v in bm.verts:
        if v.is_boundary:
            v.co.x += rnd.uniform(-0.035, 0.035)
            v.co.y += rnd.uniform(-0.035, 0.035)
    # map to authoring frame: plate faces +Y, bent like a piece of a hull (convex toward the player),
    # built as an explicit closed solid (front / back / torn side faces) so normals are reliable
    TH = 0.045
    jit = {v.index: rnd.uniform(-0.004, 0.004) for v in bm.verts}

    def ys(x, z):
        return -0.32 * x * x - 0.18 * z * z + crumple(x, z)
    out = bmesh.new()
    F, B = {}, {}
    for v in bm.verts:
        x, z = v.co.x, v.co.y
        F[v.index] = out.verts.new((x, ys(x, z) + jit[v.index], z))
        B[v.index] = out.verts.new((x, ys(x, z) + jit[v.index] - TH, z))
    mats = {}
    for f in bm.faces:
        ids = [v.index for v in f.verts]
        mats[out.faces.new([F[i] for i in ids])] = 0
        mats[out.faces.new([B[i] for i in reversed(ids)])] = 1
    for e in bm.edges:
        if e.is_boundary:
            i, j = e.verts[0].index, e.verts[1].index
            mats[out.faces.new([F[i], F[j], B[j], B[i]])] = 2
    bmesh.ops.recalc_face_normals(out, faces=out.faces[:])
    for f, m in mats.items():
        f.material_index = m
    bm.free()
    me = bpy.data.meshes.new("plate")
    out.to_mesh(me)
    out.free()
    for m in ("Enamel", "EnamelShadow", "Gunmetal"):
        me.materials.append(L.M(m))
    ob = L._link(bpy.data.objects.new("plate", me))

    def surf(x, z, off):
        return (x, -0.32 * x * x - 0.18 * z * z + crumple(x, z) + off, z)

    p = [ob]
    # inner ribs (gunmetal) and a raised light panel on the outside
    for z, x1 in ((-0.12, 0.26), (0.14, 0.36)):
        pts = [surf(x, z, -0.05) for x in (-0.40, -0.2, 0.0, 0.15, x1)]
        p.append(L.pipe("rib", pts, 0.022, segs=4, mat="Gunmetal"))
    for x in (-0.12,):
        pts = [surf(x, z, -0.05) for z in (-0.30, -0.1, 0.1, 0.28)]
        p.append(L.pipe("rib", pts, 0.02, segs=4, mat="Gunmetal"))
    # the panel: a thin raised strip of EnamelLight with the broken Rose light along it
    strip = []
    for x0, x1 in ((-0.36, -0.06), (0.02, 0.24)):
        xs = [x0 + (x1 - x0) * i / 3 for i in range(4)]
        strip.append(L.pipe("lightbed", [surf(x, 0.03, 0.008) for x in xs], 0.020, segs=4, mat="EnamelLight"))
        strip.append(L.pipe("light", [surf(x, 0.03, 0.022) for x in xs[0:1] + xs[1:3] + xs[3:]], 0.008, segs=4,
                            mat="Rose"))
    spar = [surf(x, -0.25, -0.035) for x in (-0.38, -0.2, 0.0, 0.12, 0.22)]
    p.append(L.pipe("spar", spar, 0.032, segs=4, mat="Gunmetal"))
    inset = [[surf(x, z, 0.028) for z in (0.14, 0.30)] for x in (-0.30, -0.08)]
    p.append(L.loft("inset", [[surf(x, 0.14, 0.012), surf(x, 0.30, 0.012), surf(x, 0.30, 0.04), surf(x, 0.14, 0.04)]
                              for x in (-0.32, -0.20, -0.06)], "EnamelLight"))
    body = L.join("Body", p + strip)
    centre_pivot(body)
    body.location = (0, 0, 0)
    lo, hi = L.bounds([body])
    root = L.asset("X11_WreckPlate", [body],
                   "撕裂的敌舰外壳碎片 约 1.1 m：弧形梅紫搪瓷板(外侧朝 +Z)，枪铁撕裂边与内肋，断开的暗玫红灯条(Rose)。枢轴=包围盒中心")
    return L.finish(root, smooth=28)


# ============================================================================= boss helpers
EMBER = "HF_Emit_Engine"      # orange glow of exposed internals: every Scar part and the strips of the hull Frame
STAGE_HIDE = {0: {"Scar1", "Scar2"}, 1: {"Break1", "Scar2"}, 2: {"Break1", "Break2"}}   # parts hidden per damage stage


def prune_mats(ob):
    """Drop material slots no face uses, so a split part does not export empty sub-meshes."""
    me = ob.data
    used = sorted({p.material_index for p in me.polygons})
    if len(used) == len(me.materials):
        return ob
    mats = [me.materials[i] for i in used]
    remap = {old: new for new, old in enumerate(used)}
    idx = [remap[p.material_index] for p in me.polygons]
    me.materials.clear()
    for m in mats:
        me.materials.append(m)
    me.polygons.foreach_set("material_index", idx)
    me.update()
    return ob


def mesh_obj(name, bm, mats):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    for m in mats:
        me.materials.append(L.M(m))
    return prune_mats(L._link(bpy.data.objects.new(name, me)))


def cull(ob, pred):
    """Delete the faces for which pred(centre, normal) is true: faces that are always buried in a
    neighbour of the same object."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.normal_update()
    dead = [f for f in bm.faces if pred(f.calc_center_median(), f.normal)]
    bmesh.ops.delete(bm, geom=dead, context="FACES")
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()
    return ob


def rad(c):
    """Unit direction from the Y axis to point c."""
    v = Vector((c.x, 0.0, c.z))
    return v.normalized() if v.length > 1e-9 else Vector((1.0, 0.0, 0.0))


def back(c, n):
    return n.y < -0.9


def inward(c, n):
    return n.dot(rad(c)) < -0.9


def qface(bm, vs, want, mi=0):
    """Face through `vs` wound so that its normal points along `want`."""
    f = bm.faces.new(vs)
    f.normal_update()
    if f.normal.dot(want) < 0:
        f.normal_flip()
    f.material_index = mi
    return f


def rev_parts(prof, segs, pick, depth, mats, main="Shell"):
    """Revolve the open (radius, height) profile about Y and split the skin into named objects.

    pick(i, j) names the object of the cell between angle steps i, i + 1 and profile points j, j + 1
    (angle = 360 * i / segs in the lathe convention: 0 = bottom, 90 = +X, 180 = top).
    `main` keeps its own skin and, under every cell given to another object, a closed pocket `depth` deep
    (walls mats[1], floor mats[2]); the other objects are flush lids (mats[0]) over those pockets.
    Hiding a lid therefore shows the pocket and never a hole. Returns {name: object}."""
    m = len(prof)
    hc = sum(h for _, h in prof) / m
    nr = []
    for j in range(m):
        a, b = prof[max(j - 1, 0)], prof[min(j + 1, m - 1)]
        n = Vector((b[1] - a[1], a[0] - b[0]))
        n = n.normalized() if n.length > 1e-9 else Vector((1.0, 0.0))
        if n.x * prof[j][0] + n.y * (prof[j][1] - hc) < 0:
            n = -n
        nr.append(n)

    def pos(i, j, lvl=0):
        r, h = prof[j]
        if r > 1e-9:
            r = max(r - nr[j].x * depth * lvl, 0.0)
        h -= nr[j].y * depth * lvl
        a = 2 * pi * (i % segs) / segs
        return Vector((r * sin(a), h, -r * cos(a)))

    def out(i2, j):
        a = 2 * pi * i2 / segs
        n = nr[j] + nr[j + 1]
        return Vector((n.x * sin(a), n.y, -n.x * cos(a)))

    bms, cache = {}, {}

    def vert(k, i, j, lvl):
        key = (k, 0 if prof[j][0] <= 1e-9 else i % segs, j, lvl)
        if key not in cache:
            if k not in bms:
                bms[k] = bmesh.new()
            cache[key] = bms[k].verts.new(pos(i, j, lvl))
        return cache[key]

    def face(k, corners, want, mi):
        vs = []
        for c in corners:
            v = vert(k, *c)
            if v not in vs:
                vs.append(v)
        if len(vs) >= 3:
            qface(bms[k], vs, want, mi)

    def key_of(i, j):
        return pick(i % segs, j) if 0 <= j < m - 1 else None

    for i in range(segs):
        for j in range(m - 1):
            k = key_of(i, j)
            c = [(i, j), (i + 1, j), (i + 1, j + 1), (i, j + 1)]
            ctr = sum((pos(a, b) for a, b in c), Vector()) / 4
            face(k, [p + (0,) for p in c], out(i + 0.5, j), 0)
            if k == main:
                for (e0, e1), nb in (((c[0], c[3]), key_of(i - 1, j)), ((c[1], c[2]), key_of(i + 1, j)),
                                     ((c[0], c[1]), key_of(i, j - 1)), ((c[3], c[2]), key_of(i, j + 1))):
                    if nb is not None and nb != main:
                        mid = (pos(*e0) + pos(*e1)) / 2
                        face(main, [e0 + (0,), e1 + (0,), e1 + (1,), e0 + (1,)], mid - ctr, 1)
            else:
                face(main, [p + (1,) for p in c], out(i + 0.5, j), 2)
    return {k: mesh_obj(k, bm, mats) for k, bm in bms.items()}


def rev_bar(name, prof, j, t0, t1, d0, d1, a0, a1, segs, mat):
    """Bar lying under the revolved skin: along profile segment j from t0 to t1, buried d0..d1 below the
    surface, swept from a0 to a1 degrees (lathe convention)."""
    (ra, ha), (rb, hb) = prof[j], prof[j + 1]
    n = Vector((hb - ha, ra - rb)).normalized()
    if n.x < 0:
        n = -n

    def P(t, d):
        return (ra + (rb - ra) * t - n.x * d, ha + (hb - ha) * t - n.y * d)
    ob = L.lathe(name, [P(t0, d0), P(t1, d0), P(t1, d1), P(t0, d1)], segs, a0, a1, mat, True, "Y")
    return cull(ob, lambda c, f: f.dot(Vector((n.x * rad(c).x, n.y, n.x * rad(c).z))) < -0.7)     # buried underside


def fan(name, r0, r1, yf, thick, gap, segs, mat, back=True):
    """Annular quadrant slab centred on the 45 degree diagonal of the XZ plane (x > 0, z > 0), facing +Y.
    yf(r) = y of the front face. The straight edges run parallel to the X and Z axes, `gap` away from them."""
    bm = bmesh.new()

    def ring(r, y):
        a0 = asin(gap / r)
        a1 = pi / 2 - a0
        return [bm.verts.new((r * cos(a0 + (a1 - a0) * i / segs), y, r * sin(a0 + (a1 - a0) * i / segs)))
                for i in range(segs + 1)]
    fi, fo = ring(r0, yf(r0)), ring(r1, yf(r1))
    bi, bo = ring(r0, yf(r0) - thick), ring(r1, yf(r1) - thick)
    for i in range(segs):
        rad = (fo[i].co + fo[i + 1].co) * Vector((1, 0, 1))
        qface(bm, [fi[i], fo[i], fo[i + 1], fi[i + 1]], Vector((0, 1, 0)))
        if back:
            qface(bm, [bi[i], bo[i], bo[i + 1], bi[i + 1]], Vector((0, -1, 0)))
        qface(bm, [fo[i], fo[i + 1], bo[i + 1], bo[i]], rad)
        qface(bm, [fi[i], fi[i + 1], bi[i + 1], bi[i]], -rad)
    qface(bm, [fi[0], fo[0], bo[0], bi[0]], Vector((0, 0, -1)))
    qface(bm, [fi[-1], fo[-1], bo[-1], bi[-1]], Vector((-1, 0, 0)))
    return L._obj(name, bm, mat, recalc=False)


def bolt(name, line, w, y_of, h, mat):
    """Jagged crack: the polyline `line` of polar points (radius, degrees from +X towards +Z) widened to
    `w`, lying on the surface y = y_of(radius) and standing `h` proud of it. Open underneath."""
    pts = [Vector((r * cos(radians(a)), r * sin(radians(a)))) for r, a in line]
    left, right = [], []
    for i, p in enumerate(pts):
        d = (pts[min(i + 1, len(pts) - 1)] - pts[max(i - 1, 0)]).normalized()
        nrm = Vector((-d.y, d.x))
        k = 0.35 if i in (0, len(pts) - 1) else 1.0          # pointed ends
        left.append(p + nrm * w / 2 * k)
        right.append(p - nrm * w / 2 * k)
    loop = left + right[::-1]
    bm = bmesh.new()
    top = [bm.verts.new((p.x, y_of(p.length) + h, p.y)) for p in loop]
    bot = [bm.verts.new((p.x, y_of(p.length) - 0.001, p.y)) for p in loop]
    qface(bm, top, Vector((0, 1, 0)))
    n = len(loop)
    for i in range(n):
        j = (i + 1) % n
        e = loop[j] - loop[i]
        o = Vector((-e.y, e.x))               # the loop runs clockwise: outside is on its left
        qface(bm, [top[i], top[j], bot[j], bot[i]], Vector((o.x, 0, o.y)))
    return L._obj(name, bm, mat, recalc=False)


# ============================================================================= B01 Warden hull
RING_IN, RING_OUT = 0.28, 0.325
HOOP_OUT = 0.302                  # the frame hoop that stays when the ring cowl is gone
RING_SEGS = 36
NODE_R, NODE_Y = 0.3025, 0.092
NODES = [(0.0, NODE_R), (-NODE_R * sin(radians(60)), -NODE_R * cos(radians(60))),
         (NODE_R * sin(radians(60)), -NODE_R * cos(radians(60)))]        # (x, z): top, lower-left, lower-right
NODE_ANG = (180, 300, 60)         # the same three places as lathe angles (0 = bottom, 90 = +X, 180 = top)
POD_X = 0.78
TURRET_X, TURRET_Z, TURRET_Y = 0.42, 0.21, 0.106      # turret mount: (x, height) on the wing, y = mount face
PETAL_R, PETAL_Y = 0.13, 0.14                         # petal markers: radius from the core axis, y in front of it

# wing keys: x -> (y_back, y_front, z_bottom, z_top)
WING = [(0.295, (-0.17, 0.075, -0.13, 0.14)), (0.37, (-0.19, 0.10, -0.245, 0.25)), (0.46, (-0.18, 0.09, -0.20, 0.22)),
        (0.64, (-0.16, 0.05, -0.17, 0.18))]
WING_X = [k[0] for k in WING]
XS = 0.48        # x where the wing armour splits: inside = turret section, outside = pod section
ZS = -0.08       # inner section: armour above this height, the fixed chin of the frame below
WING_CH = 0.03

# ring cross-sections (radius, y). Hoop (inner band) + cowl (outer band) together are the old solid ring.
HOOP = [(RING_IN, -0.07), (RING_IN, 0.07), (RING_IN + 0.012, 0.085), (HOOP_OUT, 0.085), (HOOP_OUT, -0.085),
        (RING_IN + 0.012, -0.085)]
COWL = [(HOOP_OUT, 0.085), (RING_OUT - 0.01, 0.085), (RING_OUT, 0.07), (RING_OUT, -0.07), (RING_OUT - 0.01, -0.085),
        (HOOP_OUT, -0.085)]


def wing_sec(x, s, part="full", inset=0.0):
    """Wing cross-section at x on side s (-1 left, +1 right): the full chamfered box, or only the part
    above ('upper') / below ('lower') the ZS split."""
    y0, y1, z0, z1 = lerp_keys(WING, x)
    y0, y1, z0, z1 = y0 + inset, y1 - inset, z0 + inset, z1 - inset
    c = WING_CH
    if part == "full":
        return ysec(s * x, y0, y1, z0, z1, c)
    if part == "upper":
        pts = [(y0, ZS), (y1, ZS), (y1, z1 - c), (y1 - c, z1), (y0 + c, z1), (y0, z1 - c)]
    else:
        pts = [(y0 + c, z0), (y1 - c, z0), (y1, z0 + c), (y1, ZS), (y0, ZS), (y0, z0 + c)]
    return [(s * x, y, z) for y, z in pts]


def wloft(name, secs, s, mat):
    return L.loft(name, secs if s > 0 else secs[::-1], mat)


def wing_plate(s, x0, x1, mat, zlo=None, zhi=None, th=0.02):
    """Raised armour plate on the wing front between x0 and x1 (zlo / zhi override the default height)."""
    out = []
    for x in (x0, x1):
        y0, y1, z0, z1 = lerp_keys(WING, x)
        zc, hz = (z0 + z1) / 2, (z1 - z0) / 2
        out.append(ysec(s * x, y1 - 0.004, y1 + th, zc - hz * 0.86 + 0.02 if zlo is None else zlo,
                        zc + hz * 0.80 if zhi is None else zhi, 0.012))
    return cull(wloft("plate", out, s, mat), back)        # the back is sunk 4 mm into the wing


def wing_vent(s, x):
    """Vent slat on the wing back at x: 5 mm proud of the surface, 3 mm sunk into it."""
    y0 = lerp_keys(WING, x)[0]
    return cull(L.box("vent", (0.05, 0.008, 0.14), (s * x, y0 - 0.001, 0.01), mat="EnamelShadow"), lambda c, n: n.y > 0.9)


def B01_warden():
    fr, lights = [], []                                   # Frame, Lights
    arm = {n: [] for n in ("Armor_Ring", "Armor_Pod_L", "Armor_Pod_R", "Armor_Turret_L", "Armor_Turret_R")}

    # ---- core ring: the inner hoop stays; the cowl (outer band + enamel arcs, three arcs between the shield
    #      nodes, plus crown and keel) breaks away
    fr.append(L.lathe("hoop", HOOP, RING_SEGS, axis="Y", mat="Gunmetal"))
    bore = L.lathe("bore", [(RING_IN - 0.003, -0.018), (RING_IN + 0.001, -0.018), (RING_IN + 0.001, 0.018),
                            (RING_IN - 0.003, 0.018)], RING_SEGS, axis="Y", mat="Rose")
    lights.append(cull(bore, lambda c, n: n.dot(rad(c)) > 0.9))
    for a in NODE_ANG:        # lathe angle a (axis Y) maps to (r sin a, h, -r cos a)
        fr.append(L.lathe("nodeblock", COWL, 2, a - 10, a + 10, axis="Y", mat="Gunmetal"))
        arm["Armor_Ring"].append(L.lathe("cowl", COWL, 10, a + 10, a + 110, axis="Y", mat="Gunmetal"))
        arm["Armor_Ring"].append(cull(L.lathe("arc", [(RING_IN + 0.013, 0.083), (RING_OUT - 0.0125, 0.083),
                                                      (RING_OUT - 0.010, 0.104), (RING_IN + 0.012, 0.104)],
                                              8, a + 12, a + 108, axis="Y", mat="Enamel"), back))
        fr.append(cull(L.lathe("ember", [(0.293, 0.083), (0.300, 0.083), (0.300, 0.088), (0.293, 0.088)],
                               4, a + 40, a + 80, axis="Y", mat=EMBER), back))      # under the enamel arc
    for x, z in NODES:
        fr.append(L.cyl("socket", 0.032, 0.012, 8, "Y", "Titanium", loc=(x, NODE_Y - 0.004, z)))
    # crown and keel: armour caps over a gunmetal block that carries the crown light
    arm["Armor_Ring"].append(L.prism("crown", [(-0.10, 0.31), (0.10, 0.31), (0.06, 0.345), (-0.06, 0.345)], 0.12, "Y",
                                     "Enamel", off=-0.01))
    arm["Armor_Ring"].append(L.prism("keel", [(-0.12, -0.31), (0.12, -0.31), (0.07, -0.35), (-0.07, -0.35)], 0.12,
                                     "Y", "EnamelShadow", off=-0.01))
    fr.append(L.prism("crownblock", [(-0.085, 0.293), (0.085, 0.293), (0.05, 0.340), (-0.05, 0.340)], 0.111, "Y",
                      "Gunmetal", off=-0.0095))
    fr.append(L.prism("keelblock", [(-0.10, -0.293), (0.10, -0.293), (0.06, -0.345), (-0.06, -0.345)], 0.111, "Y",
                      "Gunmetal", off=-0.0095))
    lights.append(cull(L.box("crownlight", (0.08, 0.016, 0.010), (0, 0.052, 0.334), mat="Rose"), back))

    # ---- wings, mirrored
    for s, sfx in ((-1, "_L"), (1, "_R")):
        AT, AP = arm["Armor_Turret" + sfx], arm["Armor_Pod" + sfx]

        # frame: inner hull, bulkheads, longerons, the fixed chin
        fr.append(wloft("inner", [ysec(s * x, y0 + 0.012, y1 - 0.05, z0 + 0.035, z1 - 0.045)
                                  for x, (y0, y1, z0, z1) in WING], s, "Gunmetal"))
        for x in (0.335, 0.405, XS, 0.56):
            fr.append(wloft("rib", [wing_sec(x - 0.007, s, inset=0.006), wing_sec(x + 0.007, s, inset=0.006)], s,
                            "EnamelShadow"))
        fr.append(wloft("longeron", [ysec(s * x, y1 - 0.036, y1 - 0.022, z1 - 0.036, z1 - 0.022)
                                     for x, (y0, y1, z0, z1) in WING], s, "Titanium"))
        sill = []
        for x in (XS, 0.64):
            y0, y1, z0, z1 = lerp_keys(WING, x)
            sill.append(ysec(s * x, y1 - 0.055, y1 - 0.003, z0 + 0.029, z0 + 0.054))
        fr.append(wloft("sill", sill, s, "Gunmetal"))
        fr.append(wloft("chin", [wing_sec(x, s, "lower") for x in (0.295, 0.37, 0.46, XS)], s, "Gunmetal"))
        fr.append(wing_plate(s, 0.385, 0.47, "Enamel", zhi=ZS - 0.008))
        # ember conduits on the inner hull, between the bulkheads (hidden inside the armour while it is on)
        for xa, xb, z in ((0.345, 0.395, 0.04), (0.415, 0.47, 0.04), (0.49, 0.55, 0.04), (0.57, 0.625, 0.04),
                          (0.49, 0.55, -0.06), (0.415, 0.47, -0.035)):
            em = []
            for x in (xa, xb):
                yc = lerp_keys(WING, x)[1] - 0.05
                em.append(ysec(s * x, yc - 0.002, yc + 0.006, z - 0.008, z + 0.008))
            fr.append(cull(wloft("ember", em, s, EMBER), back))
        # turret mount: bracket on the inner hull + the round pad the turret sits on
        fr.append(L.box("mountbracket", (0.08, 0.085, 0.085), (s * TURRET_X, 0.0275, TURRET_Z - 0.0125),
                        mat="Gunmetal"))
        fr.append(L.cyl("mount", 0.046, 0.036, 10, "Y", "Titanium", loc=(s * TURRET_X, TURRET_Y - 0.018, TURRET_Z)))
        # wing-tip cradle for the weapon pod: two prongs + a back plate
        for sz in (-1, 1):
            pr = [ysec(s * 0.62, -0.15, 0.04, sz * 0.10 if sz > 0 else -0.175, 0.175 if sz > 0 else -0.10, 0.015),
                  ysec(s * 0.94, -0.12, 0.03, sz * 0.105 if sz > 0 else -0.15, 0.15 if sz > 0 else -0.105, 0.012)]
            fr.append(wloft("prong", pr, s, "Gunmetal"))
            ar = [ysec(s * 0.66, 0.03, 0.05, sz * 0.112 if sz > 0 else -0.168, 0.168 if sz > 0 else -0.112, 0.008),
                  ysec(s * 0.90, 0.02, 0.04, sz * 0.112 if sz > 0 else -0.146, 0.146 if sz > 0 else -0.112, 0.008)]
            AP.append(cull(wloft("prongplate", ar, s, "Enamel"), back))
            em = []
            for x in (0.69, 0.87):
                yf = 0.04 - (x - 0.62) / 0.32 * 0.01
                em.append(ysec(s * x, yf - 0.002, yf + 0.005, sz * 0.129 - 0.005, sz * 0.129 + 0.005))
            fr.append(cull(wloft("ember", em, s, EMBER), back))
            lights.append(L.box("tiplight", (0.035, 0.012, 0.014), (s * 0.925, 0.032, sz * 0.128), mat="Rose"))
        fr.append(L.box("backplate", (0.26, 0.03, 0.22), (s * POD_X, -0.125, 0), mat="Gunmetal"))
        fr.append(L.cyl("podseat", 0.05, 0.02, 8, "Y", "Titanium", loc=(s * POD_X, -0.10, 0)))

        # turret armour: the inner wing above the chin, its front plate, the barbette round the mount, half the fin
        AT.append(wloft("shell", [wing_sec(x, s, "upper") for x in (0.295, 0.37, 0.46, XS)], s, "Gunmetal"))
        AT.append(wing_plate(s, 0.385, 0.47, "Enamel", zlo=ZS + 0.008, zhi=0.145))
        AT.append(L.prism("barbette", [(s * x, z) for x, z in ((0.362, 0.150), (0.478, 0.150), (0.478, 0.238),
                                                               (0.462, 0.252), (0.378, 0.252), (0.362, 0.238))],
                          0.12, "Y", "EnamelShadow", off=0.04))
        AT.append(L.prism("fin", [(s * 0.38, 0.24), (s * XS, 0.215), (s * XS, 0.2503), (s * 0.42, 0.268)], 0.05, "Y",
                          "EnamelShadow", off=-0.06))
        AT.append(wing_vent(s, 0.42))
        # pod armour: the outer wing next to the cradle, its plate, the other half of the fin, the prong plates
        AP.append(wloft("shell", [wing_sec(XS, s), wing_sec(0.64, s)], s, "Gunmetal"))
        AP.append(wing_plate(s, 0.49, 0.63, "EnamelLight"))
        AP.append(L.prism("fin", [(s * XS, 0.215), (s * 0.58, 0.19), (s * 0.60, 0.215), (s * XS, 0.2503)], 0.05, "Y",
                          "EnamelShadow", off=-0.06))
        AP.append(wing_vent(s, 0.54))

        # rose light strip under the plates (follows the wing bottom, sunk 4 mm into the surface)
        st = []
        for x in (0.39, 0.46, 0.62):
            y0, y1, z0, z1 = lerp_keys(WING, x)
            st.append(ysec(s * x, y1 - 0.004, y1 + 0.012, z0 + 0.035, z0 + 0.048))
        lights.append(cull(wloft("strip", st, s, "Rose"), back))

    parts = [L.join("Frame", fr)] + [L.join(n, p) for n, p in arm.items()] + [L.join("Lights", lights)]
    root = L.asset("B01_WardenHull", parts,
                   "Boss 战舰外框 v2(可分阶段破坏)：翼展 1.88 m，中心圆孔直径 0.56 m。Frame=始终保留的骨架(枪铁肋/内壳/下颌+橙色余烬灯条)；"
                   "Armor_Pod_L/R=翼外段装甲，Armor_Turret_L/R=翼内段上部装甲(含炮塔座围壳)，Armor_Ring=中心环外罩，"
                   "五块装甲各为独立网格，隐藏任意一块都露出骨架；Lights=玫红灯条。原点=核心中心，正面朝 +Z。"
                   "Core 放核心；Pod_L/R 放 B02；Node 1..3 放 B03；Turret_L/R 放 B04；Petal 1..4=四片 B05 的中心标记")
    L.node("Core", (0, 0, 0), root, 0.05)
    L.node("Pod_L", (-POD_X, 0, 0), root, 0.04)
    L.node("Pod_R", (POD_X, 0, 0), root, 0.04)
    for i, (x, z) in enumerate(NODES, 1):
        L.node("Node %d" % i, (x, NODE_Y + 0.002, z), root, 0.02)
    L.node("Turret_L", (-TURRET_X, TURRET_Y, TURRET_Z), root, 0.03)
    L.node("Turret_R", (TURRET_X, TURRET_Y, TURRET_Z), root, 0.03)
    for i in range(4):
        a = radians(45 + 90 * i)
        L.node("Petal %d" % (i + 1), (PETAL_R * cos(a), PETAL_Y, PETAL_R * sin(a)), root, 0.02)
    return L.finish(root, smooth=26)


# ============================================================================= B02 weapon pod
POD_S = 0.88      # authored at 0.30 m, scaled to ~0.26 m overall
POD_SEGS = 12
POD_PROF = [(0.0, -0.105), (0.040, -0.105), (0.062, -0.090), (0.072, -0.060), (0.074, 0.000), (0.070, 0.040),
            (0.058, 0.068), (0.040, 0.080), (0.034, 0.080)]


def B02_pod():
    S = POD_S
    prof = [(r * S, h * S) for r, h in POD_PROF]

    def pick(i, j):               # 30 degree steps: Break1 on the -X shoulder, Break2 on the +X shoulder and flank
        if j in (5, 6) and 7 <= i <= 9:
            return "Break1"
        if j in (4, 5, 6) and 1 <= i <= 3:
            return "Break2"
        return "Shell"
    skin = rev_parts(prof, POD_SEGS, pick, 0.007 * S, ("Ceramic", "Gunmetal", "Gunmetal"))
    s = [cull(L.lathe("seam", [(0.071, -0.022), (0.0765, -0.022), (0.0765, -0.016), (0.071, -0.016)], POD_SEGS,
                      axis="Y", mat="Gunmetal"), inward)]
    # orange clamps: two C-bands with lock blocks
    for y in (-0.055, 0.030):
        clamp = L.lathe("clamp", [(0.069, y - 0.011), (0.081, y - 0.011), (0.081, y + 0.011), (0.069, y + 0.011)], 10,
                        210, 510, axis="Y", mat="HF_Orange")
        s.append(cull(clamp, inward) if y < 0 else clamp)      # the front clamp bridges the Break2 pocket
        s.append(L.prism("lock", [(-0.012, 0.076), (0.012, 0.076), (0.009, 0.092), (-0.009, 0.092)], 0.026, "Y",
                         "HF_Orange", off=y))
    # side rails / mounting lug at the back (sits on the hull seat)
    s.append(cull(L.cyl("lug", 0.030, 0.03, 8, "Y", "Gunmetal", loc=(0, -0.115, 0)), lambda c, n: n.y > 0.9))
    for sx in (-1, 1):
        s.append(L.box("rail", (0.012, 0.11, 0.016), (sx * 0.073, -0.01, 0), mat="Gunmetal"))
    s.append(cull(L.lathe("collar", [(0.0, 0.078), (0.036, 0.078), (0.036, 0.095), (0.0, 0.095)], POD_SEGS,
                          closed=False, axis="Y", mat="Gunmetal"), back))
    for o in s:
        L.xf(o, scale=S)
    shell = prune_mats(L.join("Shell", [skin["Shell"]] + s))
    b = [cull(L.cyl("barrel", 0.020, 0.07, 10, "Y", "Gunmetal", loc=(0, 0.125, 0)), lambda c, n: abs(n.y) > 0.9),
         L.cyl("brake", 0.027, 0.03, 10, "Y", "Gunmetal", loc=(0, 0.150, 0)),
         cull(L.cyl("bore", 0.017, 0.003, 10, "Y", "Rose", loc=(0, 0.165, 0)), back)]
    for k in range(3):
        b.append(L.box("port", (0.058, 0.004, 0.008), (0, 0.142 + k * 0.007, 0), mat="Titanium"))
    for o in b:
        L.xf(o, scale=S)
    barrel = L.join("Barrel", b, origin=(0, 0.09 * S, 0))
    # scars: glowing windings + a titanium rib on the pocket floor, 2-3 mm under the lid surface
    sc1 = [rev_bar("coil", prof, 5, 0.18, 0.52, 0.003, 0.0066, 216, 294, 3, EMBER),
           rev_bar("coil", prof, 6, 0.30, 0.72, 0.003, 0.0066, 222, 288, 3, EMBER),
           rev_bar("rib", prof, 5, 0.04, 0.96, 0.002, 0.0064, 268, 272, 1, "Titanium")]
    sc2 = [rev_bar("coil", prof, 5, 0.22, 0.58, 0.003, 0.0066, 36, 114, 3, EMBER),
           rev_bar("coil", prof, 6, 0.28, 0.70, 0.003, 0.0066, 42, 108, 3, EMBER),
           rev_bar("coil", prof, 4, 0.08, 0.36, 0.003, 0.0066, 36, 114, 3, EMBER),
           rev_bar("rib", prof, 5, 0.04, 0.96, 0.002, 0.0064, 58, 62, 1, "Titanium")]
    parts = [shell, barrel, skin["Break1"], skin["Break2"], L.join("Scar1", sc1), L.join("Scar2", sc2)]
    root = L.asset("B02_WeaponPod", parts,
                   "Boss 炮舱 长 0.26 m：Shell=陶瓷壳+橙色卡箍(枢轴=舱心)，Barrel=枪铁炮管+玫红炮口(枢轴=炮管根部，可后坐)。"
                   "Break1/Break2=从壳上切下的两块陶瓷装甲(阶段 1/2 隐藏)，壳体在其下自带暗色凹槽；"
                   "Scar1/Scar2=凹槽里的橙色发光线圈(对应阶段起显示)。Muzzle=炮口；原点=舱心，挂在 B01 的 Pod_L/Pod_R")
    L.node("Muzzle", (0, 0.168 * S, 0), root, 0.02)
    return L.finish(root, smooth=30)


# ============================================================================= B03 shield node
def B03_node():
    prof = [(0.0, 0.0), (0.036, 0.0), (0.040, 0.006), (0.034, 0.016), (0.022, 0.022), (0.0, 0.022)]

    def pick(i, j):               # two dish segments between the prongs (prongs at 60 / 180 / 300 degrees)
        if j in (2, 3) and i in (3, 4):
            return "Break1"
        if j in (2, 3) and i in (7, 8):
            return "Break2"
        return "Base"
    skin = rev_parts(prof, 12, pick, 0.003, ("Titanium", "Gunmetal", "Gunmetal"), main="Base")
    base = [skin["Base"]]
    for k in range(3):
        a = radians(90 + 120 * k)
        pa = (0.030 * cos(a), 0.012, 0.030 * sin(a))
        pb = (0.020 * cos(a), 0.046, 0.020 * sin(a))
        d = (Vector(pb) - Vector(pa)).normalized()
        base.append(cull(rod("prong", pa, pb, 0.0045, 6, "Titanium"), lambda c, n, d=d: n.dot(d) < -0.9))
        base.append(L.box("tip", (0.008, 0.008, 0.008), pb, mat="Gunmetal"))
    base.append(cull(L.cyl("cup", 0.016, 0.008, 8, "Y", "Gunmetal", loc=(0, 0.025, 0)), back))
    b = prune_mats(L.join("Base", base))
    g = L.ico("Glow", 0.015, 1, "HF_Emit_Violet", loc=(0, 0.040, 0), scale=(1, 1.35, 1))
    g = L.join("Glow", [g], origin=(0, 0.040, 0))
    sc1 = L.join("Scar1", [rev_bar("crack", prof, 3, 0.20, 0.50, 0.0013, 0.0034, 96, 123, 1, EMBER),      # stepped crack
                           rev_bar("crack", prof, 3, 0.46, 0.76, 0.0013, 0.0034, 117, 144, 1, EMBER)])
    sc2 = L.join("Scar2", [rev_bar("crack", prof, 3, 0.46, 0.76, 0.0013, 0.0034, 216, 243, 1, EMBER),
                           rev_bar("crack", prof, 3, 0.20, 0.50, 0.0013, 0.0034, 237, 264, 1, EMBER)])
    root = L.asset("B03_ShieldNode", [b, g, skin["Break1"], skin["Break2"], sc1, sc2],
                   "护盾发射节点 直径 0.08 m：Base=钛金属底座+三爪，Glow=紫色发光核(HF_Emit_Violet，枢轴=核心)。"
                   "Break1/Break2=底座盘面的两块扇形壳片，Scar1/Scar2=其下的橙色发光裂纹。"
                   "原点=底座底面中心，发射方向 +Z，挂在 B01 的 Node 1..3")
    return L.finish(root, smooth=30)


# ============================================================================= B04 turret
def B04_turret():
    def cheek(s):                 # one armour half: a tapered shell over half of the inner body
        secs = []
        for y, hw, hz in ((0.010, 0.070, 0.042), (0.064, 0.062, 0.036)):
            c = 0.012
            secs.append([(s * x, y, z) for x, z in ((0.005, -hz), (hw - c, -hz), (hw, -hz + c), (hw, hz - c),
                                                     (hw - c, hz), (0.005, hz))])
        return [wloft("cheek", secs, s, "Enamel"),
                cull(L.box("brow", (0.036, 0.003, 0.012), (s * 0.036, 0.0655, 0.024), mat="EnamelLight"), back)]

    base = [L.cyl("turntable", 0.056, 0.010, 10, "Y", "Titanium", loc=(0, 0.005, 0)),
            L.loft("body", [L.rsec(0.010, 0.120, 0.066, ch=0.010), L.rsec(0.058, 0.108, 0.058, ch=0.010)], "Gunmetal"),
            L.box("spine", (0.010, 0.056, 0.088), (0, 0.039, 0), mat="EnamelShadow")]
    b = []
    for sx in (-1, 1):            # hexagonal barrels: sleeve, tube, muzzle brake, rose bore
        b.append(cull(L.lathe("gun", [(0.0, 0.058), (0.015, 0.058), (0.015, 0.074), (0.010, 0.074), (0.010, 0.128),
                                      (0.014, 0.128), (0.014, 0.150), (0.0, 0.150)], 6, closed=False, axis="Y",
                              mat="Gunmetal", loc=(sx * 0.030, 0, 0)), lambda c, n: n.y < -0.9 and c.y < 0.06))
        b.append(cull(L.cyl("bore", 0.009, 0.003, 6, "Y", "Rose", loc=(sx * 0.030, 0.150, 0)), back))
    b.append(L.box("yoke", (0.050, 0.010, 0.012), (0, 0.068, 0), mat="Titanium"))
    barrel = L.join("Barrel", b, origin=(0, 0.060, 0))
    # scars: glowing cracks on the inner body, 3-4 mm proud of it and under the cheek armour
    sc1 = [L.box("crack", (0.018, 0.003, 0.005), (-0.044, 0.059, 0.019), (0, 25, 0), EMBER),
           L.box("crack", (0.012, 0.003, 0.004), (-0.047, 0.059, -0.020), (0, -20, 0), EMBER),
           L.box("crack", (0.004, 0.022, 0.016), (-0.0575, 0.034, 0.004), mat=EMBER)]
    sc2 = [L.box("crack", (0.020, 0.003, 0.005), (0.043, 0.059, -0.019), (0, 30, 0), EMBER),
           L.box("crack", (0.026, 0.020, 0.005), (0.032, 0.034, 0.0320), mat=EMBER),
           L.box("crack", (0.004, 0.016, 0.012), (0.0575, 0.040, -0.006), mat=EMBER)]
    parts = [L.join("Base", base), barrel, L.join("Break1", cheek(-1)), L.join("Break2", cheek(1)),
             L.join("Scar1", sc1), L.join("Scar2", sc2)]
    root = L.asset("B04_Turret", parts,
                   "Boss 双管炮塔 宽 0.14 m：Base=钛转盘+枪铁内体+中脊，Barrel=双六角炮管+玫红炮口(枢轴=炮管根部，可后坐)。"
                   "Break1/Break2=左/右半搪瓷装甲(阶段 1/2 隐藏)，Scar1/Scar2=内体上的橙色发光裂纹。"
                   "Muzzle=两炮口之间；原点=底面中心，炮口朝 +Z，挂在 B01 的 Turret_L/Turret_R")
    L.node("Muzzle", (0, 0.152, 0), root, 0.02)
    return L.finish(root, smooth=30)


# ============================================================================= B05 core petal
PETAL_R0, PETAL_R1 = 0.04, 0.25
PETAL_TILE = 0.008


def petal_y(r):
    """Front of the armour tiles: 0.16 m in front of the core centre at the hub, 0.14 at the rim (shallow cone)."""
    return 0.16 - (r - PETAL_R0) / (PETAL_R1 - PETAL_R0) * 0.02


def B05_petal():
    def tray(r):
        return petal_y(r) - PETAL_TILE
    plate = fan("Plate", PETAL_R0, PETAL_R1, tray, 0.012, 0.004, 5, "Gunmetal")
    b1 = fan("Break1", 0.050, 0.140, petal_y, PETAL_TILE + 0.001, 0.012, 4, "EnamelLight", back=False)   # skirts reach
    b2 = fan("Break2", 0.150, 0.242, petal_y, PETAL_TILE + 0.001, 0.012, 5, "Enamel", back=False)        # 1 mm into Plate
    s1 = bolt("Scar1", [(0.056, 40), (0.092, 49), (0.100, 33), (0.136, 41)], 0.006, tray, 0.003, EMBER)
    s2 = bolt("Scar2", [(0.156, 55), (0.192, 47), (0.202, 60), (0.238, 52)], 0.007, tray, 0.003, EMBER)
    root = L.asset("B05_CorePetal", [plate, b1, b2, s1, s2],
                   "核心护甲瓣(四分之一圆，沿 45° 对角线)：半径 0.04–0.25 m，厚 0.02 m，位于核心中心前方 0.12–0.16 m。"
                   "Plate=枪铁底板，Break1=内圈搪瓷甲片，Break2=外圈甲片，Scar1/Scar2=底板上的橙色发光裂纹。"
                   "原点=核心中心：放四份并绕前向轴转 0/90/180/270°，相邻瓣间隙 8 mm")
    return L.finish(root, smooth=30)


# ============================================================================= X20 upgrade card
def X20_card():
    W, H, T = 0.10, 0.13, 0.004
    fr = [L.frame("border", L.crect(W, H, 0.008), L.crect(W - 0.006, H - 0.006, 0.0062), T, "Y", "HF_Emit_Cyan")]
    for sx in (-1, 1):
        for sz in (-1, 1):        # L-shaped corner brackets just inside the border
            pts = [(0.042, 0.057), (0.042, 0.041), (0.0395, 0.041), (0.0395, 0.0545), (0.026, 0.0545), (0.026, 0.057)]
            fr.append(L.prism("bracket", [(sx * x, sz * z) for x, z in pts], T, "Y", "HF_Emit_Cyan"))
    fr.append(L.prism("tab", [(-0.022, -0.0625), (0.022, -0.0625), (0.016, -0.0525), (-0.016, -0.0525)], T, "Y",
                      "HF_Emit_Cyan"))
    back = L.prism("Back", L.crect(W - 0.005, H - 0.005, 0.0064), 0.0018, "Y", "Gunmetal", off=-0.0009)
    root = L.asset("X20_UpgradeCard", [L.join("Frame", fr), back],
                   "升级卡全息边框 0.10 × 0.13 × 0.004 m：Frame=青色发光细边+四角折角+底部标签(HF_Emit_Cyan)，"
                   "Back=枪铁暗色底板，正面比边框低 2 mm(文字放在底板前 2 mm 即与边框齐平)。原点=中心，正面朝 +Z")
    return L.finish(root, smooth=30)


BUILDERS = [asteroids, X10_satellite, X11_wreck, B01_warden, B02_pod, B03_node, B04_turret, B05_petal, X20_card]


def build_all(only=None):
    roots = []
    for b in BUILDERS:
        if only and not any(b.__name__.startswith(p) for p in only):
            continue
        r = b()
        roots += r if isinstance(r, list) else [r]
    return roots


# ============================================================================= previews
ARMOR = {"Armor_Ring", "Armor_Pod_L", "Armor_Pod_R", "Armor_Turret_L", "Armor_Turret_R"}


def inst(src, loc=(0, 0, 0), hide=(), rot_y=0.0):
    """Loose copies of the meshes of asset `src` at `loc`, turned rot_y degrees about the forward axis,
    leaving out the parts named in `hide`."""
    out = []
    base = Matrix.Translation(Vector(loc)) @ Matrix.Rotation(radians(rot_y), 4, "Y")
    for o in L.meshes(src):
        if o["part"] in hide:
            continue
        c = L.dup(o, "_pv_" + o.name)
        c.parent = None
        c.matrix_world = base @ Matrix.Translation(o.matrix_world.translation - src.matrix_world.translation)
        out.append(c)
    return out


def drop(objs):
    for o in objs:
        for m in L.members(o):
            bpy.data.objects.remove(m, do_unlink=True)


def boss(by, damaged=False):
    """The assembled boss: hull + 2 pods + 2 turrets + 3 shield nodes + 4 core petals.
    damaged: Armor_Pod_L and Armor_Turret_R gone, both pods at stage 2, the right turret at stage 1."""
    hull = by["B01_WardenHull"]
    at = {o["part"]: Vector(o.location) for o in hull.children if o.type == "EMPTY"}
    objs = inst(hull, hide={"Armor_Pod_L", "Armor_Turret_R"} if damaged else ())
    for nm in ("Pod_L", "Pod_R"):
        objs += inst(by["B02_WeaponPod"], at[nm], STAGE_HIDE[2 if damaged else 0])
    objs += inst(by["B04_Turret"], at["Turret_L"], STAGE_HIDE[0])
    objs += inst(by["B04_Turret"], at["Turret_R"], STAGE_HIDE[1 if damaged else 0])
    for i in (1, 2, 3):
        objs += inst(by["B03_ShieldNode"], at["Node %d" % i], STAGE_HIDE[0])
    for k in range(4):            # -90 k about authoring Y = +90 k about Unity Z: quadrants 45 / 135 / 225 / 315
        objs += inst(by["B05_CorePetal"], at["Core"], STAGE_HIDE[0], rot_y=-90 * k)
    return objs


def gatekeeper():
    """The F16 Gatekeeper from HF_Fleet_D.blend at the origin (empty list when it does not load)."""
    path = os.path.join(L.DIRS["blend"], "HF_Fleet_D.blend")
    try:
        with bpy.data.libraries.load(path, link=False) as (src, dst):
            dst.objects = [n for n in src.objects if n.startswith("F16_Gatekeeper.") or n == "F16_Gatekeeper"]
        groot = [o for o in dst.objects if o and o.name == "F16_Gatekeeper"]
        for o in dst.objects:
            if o is not None:
                bpy.context.scene.collection.objects.link(o)
        if groot:
            groot[0].location = (0, 0, 0)
            return [groot[0]]
    except Exception as e:
        print("gatekeeper not loaded:", e)
    return []


def sheet(name, shots, cols=2, res=(960, 720)):
    """shots = [(objects, view), ...] rendered and stitched into previews/<name>.png."""
    files = [L.render(objs, "%s__%d" % (name, i), v, res=res) for i, (objs, v) in enumerate(shots)]
    L.sheet(name, files, cols)


def part_sheet(root, shots):
    """One sheet per asset. shots = [(names of hidden parts, view), ...]."""
    sheet(root.name, [([o for o in L.meshes(root) if o["part"] not in hide], v) for hide, v in shots])


def assembly_preview(roots):
    """B01_Warden_Assembly.png (intact) and B01_Warden_Damaged.png, with a plain stand-in for the core, plus
    B01_Warden_F16Check.png: the same intact boss around the real F16 Gatekeeper (from HF_Fleet_D.blend)."""
    by = {r.name: r for r in roots}
    core = [L.sphere("_core", 0.21, 32, 16, "Ceramic", scale=(1, 0.5, 1))]
    intact = boss(by) + core
    sheet("B01_Warden_Assembly", [(intact, v) for v in ((0.01, 4), (30, 16), (90, 4), (150, 24))])
    gate = gatekeeper()
    if gate:
        sheet("B01_Warden_F16Check", [(intact[:-1] + gate, v) for v in ((30, 16), (90, 4))])
        drop(gate)
    drop(intact[:-1])
    hurt = boss(by, damaged=True) + core
    sheet("B01_Warden_Damaged", [(hurt, v) for v in ((0.01, 4), (32, 14), (-32, 14), (-60, 30))])
    drop(hurt)


if __name__ == "__main__":
    only = [a[5:].split(",") for a in sys.argv if a.startswith("only=")]
    only = only[0] if only else None                 # e.g. only=B0,X20 : builder name prefixes, nothing is saved
    L.reset()
    roots = build_all(only)
    for r in roots:
        print("ASSET %-22s tris=%5d size=%s nodes=%s" % (r.name, L.STATS[r.name]["tris"], L.STATS[r.name]["size_m_unity_xyz"],
                                                       L.STATS[r.name]["nodes"]))
        for nm, st in L.STATS[r.name]["parts"].items():
            print("      %-16s tris=%5d %s" % (nm, st["tris"], st["materials"]))
    if "norender" not in sys.argv:
        L.studio()
        rocks = [r for r in roots if r.name.startswith("A01")]
        if rocks:
            files = [L.render([r], "A__%d" % i, (30, 20), res=(800, 800)) for i, r in enumerate(rocks)]
            L.sheet("A01_Asteroids", files, 4)
        for r in roots:
            if r.name == "B01_WardenHull":           # intact front / rear, then the bare frame
                part_sheet(r, [((), (28, 16)), ((), (152, 26)), (ARMOR, (28, 16)), (ARMOR, (0.01, 4))])
            elif r.name.startswith("B0"):            # intact front / rear, damage stage 1, stage 2
                part_sheet(r, [(STAGE_HIDE[0], (28, 16)), (STAGE_HIDE[0], (152, 26)), (STAGE_HIDE[1], (-32, 18)),
                               (STAGE_HIDE[2], (0.01, 12))])
            elif r.name.startswith("X"):
                L.turnaround(r, views=((28, 16), (152, 26), (90, 4), (0.01, 2)))
        if all(n in {r.name for r in roots} for n in ("B01_WardenHull", "B02_WeaponPod", "B03_ShieldNode",
                                                      "B04_Turret", "B05_CorePetal")):
            assembly_preview(roots)
    if only is None:
        L.layout(roots, gap=0.3)
        L.save("HF_Sectors.blend")
