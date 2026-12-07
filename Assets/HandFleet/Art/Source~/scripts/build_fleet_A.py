"""Fleet A - F02 Tumbler, F03 Follower, F04 Skipper, F05 Sniper (art bible pages 09-10).

Same layout as build_fleet_01.py: one function per ship returning F.fleet(...).
Run:  blender -b --python build_fleet_A.py [-- norender] [-- only=F04]   (only= skips the .blend save)
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh
from math import sin, cos, radians, hypot
import hf_lib as L
import hf_fleet as F


# ----------------------------------------------------------------------------- local helpers
def _clip(ob, co, no):
    """Cut away everything on the +no side of the plane through co and cap the cut."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    res = bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-7,
                                 plane_co=co, plane_no=no, clear_outer=True, clear_inner=False)
    edges = [e for e in res["geom_cut"] if isinstance(e, bmesh.types.BMEdge)]
    if edges:
        bmesh.ops.contextual_create(bm, geom=edges)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()
    return ob


def _tri_ngons(ob):
    """Triangulate faces with more than four corners (concave caps survive any importer)."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    ng = [f for f in bm.faces if len(f.verts) > 4]
    if ng:
        bmesh.ops.triangulate(bm, faces=ng)
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.update()
    return ob


def _check(root):
    """Print open edges / inside-out shells per part (every shell must be a closed solid)."""
    for o in L.meshes(root):
        bm = bmesh.new()
        bm.from_mesh(o.data)
        bad = sum(1 for e in bm.edges if len(e.link_faces) != 2)
        seen, shells, inv = set(), 0, 0
        for f0 in bm.faces:
            if f0 in seen:
                continue
            stack, vol = [f0], 0.0
            seen.add(f0)
            while stack:
                f = stack.pop()
                vs = [v.co for v in f.verts]
                for i in range(1, len(vs) - 1):
                    vol += vs[0].dot(vs[i].cross(vs[i + 1])) / 6.0
                for e in f.edges:
                    for g in e.link_faces:
                        if g not in seen:
                            seen.add(g)
                            stack.append(g)
            shells += 1
            inv += vol < 0
        bm.free()
        if bad or inv:
            print("CHECK FAIL %s / %s: open edges=%d inverted shells=%d of %d" % (root.name, o.name, bad, inv, shells))
    print("CHECK done %s" % root.name)


def _ship(name, hit_d, chassis, armor, moving, muzzles, note):
    for o in [chassis] + list(armor) + list(moving):
        _tri_ngons(o)
    root = F.fleet(name, hit_d, chassis, armor, moving, muzzles, note)
    _check(root)
    return root


def _tone(ob, up=0.6, down=-0.6):
    """Sentry convention: light enamel on up-facing faces, shadow enamel on down-facing ones."""
    L.mat_faces(ob, "EnamelLight", lambda p, n: n.z > up)
    L.mat_faces(ob, "EnamelShadow", lambda p, n: n.z < down)
    return ob


# ----------------------------------------------------------------------------- F02 Tumbler
def _ring16(w, ch):
    """Chamfered square as 16 points (long sides split in three) - pairs up with _circle16."""
    p = L.crect(w, w, ch)
    out = []
    for k in range(4):
        a, b = p[2 * k], p[2 * k + 1]
        for t in (0.0, 1 / 3, 2 / 3, 1.0):
            out.append((a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t))
    return out


def _circle16(r):
    return [(r * cos(radians(-123.75 + 22.5 * i)), r * sin(radians(-123.75 + 22.5 * i))) for i in range(16)]


def F02_tumbler():
    A, T, W, CH = 0.076, 0.010, 0.130, 0.022     # face distance, plate thickness, plate width, corner cut
    AX = {"X": 0, "Y": 1, "Z": 2}

    # ---- chassis: gunmetal cube, clipped corner blocks, roll-axle caps on +-X, square mouth on +Y
    c = [L.box("core", (0.135, 0.135, 0.135), mat="Gunmetal", bev=0.006)]
    for sx in (-1, 1):
        for sy in (-1, 1):
            for sz in (-1, 1):
                b = L.box("corner", (0.024, 0.024, 0.024), (sx * 0.067, sy * 0.067, sz * 0.067), mat="Gunmetal")
                _clip(b, (sx * 0.060, sy * 0.079, sz * 0.079), (sx, sy, sz))
                L.bevel(b, 0.0022)
                c.append(b)
    for sx in (-1, 1):
        cap = L.lathe("axle", [(0, 0.060), (0.037, 0.060), (0.037, 0.083), (0.033, 0.087), (0.024, 0.087),
                               (0.022, 0.083), (0, 0.083)], 16, mat="Titanium", closed=False, axis="X")
        L.mat_faces(cap, "Gunmetal", lambda p, n: hypot(p.y, p.z) < 0.0215 and p.x > 0.08)
        bar = L.box("axlebar", (0.005, 0.042, 0.010), (0.0845, 0, 0), mat="Titanium", bev=0.0012)
        hub = L.cyl("axlehub", 0.008, 0.006, 8, "X", "Titanium", loc=(0.085, 0, 0))
        for o in (cap, bar, hub):
            if sx < 0:
                L.xf(o, scale=(-1, 1, 1))
            c.append(o)
    c.append(L.frame("bezel", L.crect(0.062, 0.062, 0.008), L.crect(0.046, 0.046, 0.005), 0.014, "Y", "Gunmetal",
                     bev=0.0015, off=A - 0.004))
    c.append(L.frame("bezel2", L.crect(0.048, 0.048, 0.005), L.crect(0.035, 0.035, 0.003), 0.010, "Y", "Gunmetal",
                     off=A - 0.006))
    c.append(L.box("mouth", (0.037, 0.006, 0.037), (0, A - 0.006, 0), mat="Rose"))
    chassis = L.join("Chassis", c)

    # ---- armour: six face plates
    def stamp_plate(axis, sgn):
        """Face plate with the engraved square stamp (groove floor = shadow enamel)."""
        i = AX[axis]
        base = L.prism("pb", L.crect(W, W, CH), 0.006, axis, "Enamel", bev=0.0012, off=sgn * (A - T + 0.003))
        L.mat_faces(base, "EnamelShadow", lambda p, n: n[i] * sgn > 0.9)
        rim = L.frame("pr", L.crect(W, W, CH), L.crect(0.062, 0.062, 0.006), 0.005, axis, "Enamel",
                      bev=0.0015, off=sgn * (A - 0.0025))
        isl = L.prism("pi", L.crect(0.047, 0.047, 0.004), 0.005, axis, "Enamel", bev=0.0015, off=sgn * (A - 0.0025))
        if axis == "Z":
            for o in (rim, isl):
                L.mat_faces(o, "EnamelLight" if sgn > 0 else "EnamelShadow", lambda p, n: n.z * sgn > 0.9)
        return L.join("plate", [base, rim, isl])

    front = L.frame("front", L.crect(W, W, CH), L.crect(0.064, 0.064, 0.008), T, "Y", "Enamel", bev=0.0018,
                    off=A - T / 2)
    studs = [L.box("stud", (0.008, 0.002, 0.008), (sx * 0.045, A + 0.0002, sz * 0.045), mat="EnamelShadow")
             for sx in (-1, 1) for sz in (-1, 1)]
    front = L.join("front", [front] + studs)
    top = stamp_plate("Z", 1)
    back = stamp_plate("Y", -1)
    bottom = stamp_plate("Z", -1)
    sides = []
    for sx in (1, -1):
        s = L.frame("side", _ring16(W, CH), _circle16(0.040), T, "X", "Enamel", bev=0.0016, off=sx * (A - T / 2))
        L.mat_faces(s, "EnamelShadow", lambda p, n: hypot(p.y, p.z) < 0.043 and abs(n.x) < 0.5)
        sides.append(s)

    return _ship("F02_Tumbler", 0.18, chassis, [front, top, back, bottom] + sides, [], [(0, A, 0)],
                 "翻滚方靶 首现02。绕 X 轴按 90° 翻转；Armor 1 为带方口的正面板，Armor 2/3/4 为顶/背/底方形印模板，"
                 "Armor 5/6 为围住侧面滚轴大圆盖的侧板")


# ----------------------------------------------------------------------------- F03 Follower
def F03_follower():
    # ---- chassis: thin gunmetal spine, round eye socket with the single rose eye
    c = [L.lathe("core", [(0, -0.014), (0.0060, -0.014), (0.0085, -0.008), (0.0095, 0.004), (0, 0.004)], 8,
                 a0=22.5, a1=382.5, mat="Gunmetal", closed=False, axis="Y")]
    c.append(L.lathe("socket", [(0.0072, 0.002), (0.0115, 0.002), (0.0115, 0.016), (0.0098, 0.018), (0.0072, 0.018)],
                     12, mat="Gunmetal", axis="Y"))
    c.append(L.cyl("eye", 0.0074, 0.004, 12, "Y", "Rose", loc=(0, 0.0135, 0)))
    for sx in (-1, 1):
        c.append(L.cyl("hookjoint", 0.004, 0.010, 6, "Z", "Titanium", loc=(sx * 0.0115, -0.001, 0)))
    chassis = L.join("Chassis", c)

    # ---- armour
    # 1: nose - hood on the socket that runs out into a sharp beak over the eye
    nose = L.loft("nose", [L.rsec(-0.004, 0.018, 0.006, 0, 0.0115, ch=0.002, top=0.60),
                           L.rsec(0.008, 0.024, 0.008, 0, 0.0120, ch=0.003, top=0.55),
                           L.rsec(0.019, 0.018, 0.006, 0, 0.0135, ch=0.002, top=0.50),
                           L.rsec(0.037, 0.003, 0.002, 0, 0.0135, ch=0.0005, top=0.60)], "Enamel")
    _tone(nose)
    # 2, 3: hooks - forward-swept blades whose barbs sweep back (diamond section)
    hooks = []
    for sx in (-1, 1):
        h = L.loft("hook", [
            [(sx * 0.008, 0.014, 0.000), (sx * 0.008, 0.005, 0.0035), (sx * 0.008, -0.004, 0.000), (sx * 0.008, 0.005, -0.0035)],
            [(sx * 0.033, 0.036, 0.004), (sx * 0.0305, 0.028, 0.0068), (sx * 0.028, 0.019, 0.004), (sx * 0.0305, 0.028, 0.0012)],
            [(sx * 0.0462, -0.012, -0.002), (sx * 0.0457, -0.0115, -0.0014), (sx * 0.0452, -0.012, -0.002), (sx * 0.0457, -0.0115, -0.0026)],
        ], "Enamel")
        _tone(h, 0.3, -0.3)
        hooks.append(h)
    # 4: tail - long slim blade that sheathes the spine
    tail = L.loft("tail", [L.rsec(-0.007, 0.024, 0.019, 0, 0.0005, ch=0.004, top=0.70),
                           L.rsec(-0.026, 0.016, 0.011, 0, 0.0020, ch=0.003, top=0.60),
                           L.rsec(-0.068, 0.002, 0.002, 0, 0.0040, ch=0.0006)], "Enamel")
    _tone(tail)
    # 5: chin plate under the socket
    chin = L.loft("chin", [L.rsec(-0.004, 0.014, 0.005, 0, -0.0105, ch=0.0015, bot=0.70),
                           L.rsec(0.010, 0.020, 0.006, 0, -0.0110, ch=0.0020, bot=0.70),
                           L.rsec(0.021, 0.010, 0.004, 0, -0.0115, ch=0.0010, bot=0.70)], "EnamelShadow")

    return _ship("F03_Follower", 0.08, chassis, [nose] + hooks + [tail, chin], [], [(0, 0.018, 0)],
                 "追击蜂 首现03。Armor 1 尖鼻、Armor 2/3 左右双钩、Armor 4 细长尾段、Armor 5 下颏板；击毁时这些零件向后甩")


# ----------------------------------------------------------------------------- F04 Skipper
def F04_skipper():
    CX = 0.012                       # centre line of the fat shell
    RX = 0.006                       # centre line of the top channel that carries the ridges
    MX, MZ = -0.004, -0.014          # axis of the round mouth: low, off-centre
    TH = 0.009                       # shell thickness

    # ---- chassis
    c = [L.loft("core", [L.rsec(0.064, 0.062, 0.043, CX, -0.0125, ch=0.012, top=0.7),
                         L.rsec(0.012, 0.090, 0.060, CX, -0.0100, ch=0.012, top=0.7),
                         L.rsec(-0.040, 0.094, 0.063, CX, -0.0065, ch=0.012, top=0.7),
                         L.rsec(-0.082, 0.066, 0.049, CX, -0.0035, ch=0.012, top=0.7),
                         L.rsec(-0.090, 0.050, 0.036, CX, -0.0040, ch=0.010, top=0.7)], "Gunmetal")]
    barrel = L.lathe("barrel", [(0.0135, 0.064), (0.0170, 0.064), (0.0170, 0.095), (0.0152, 0.097), (0.0135, 0.095)],
                     16, mat="Gunmetal", axis="Y", loc=(MX, 0, MZ))
    L.mat_faces(barrel, "Titanium", lambda p, n: p.y > 0.0945)
    c.append(barrel)
    c.append(L.cyl("mouth", 0.0137, 0.006, 16, "Y", "Rose", loc=(MX, 0.091, MZ)))
    c.append(L.box("browpost", (0.018, 0.014, 0.013), (RX, 0.056, 0.0155), mat="Gunmetal", bev=0.002))
    c.append(L.box("riser1", (0.022, 0.030, 0.024), (RX, 0.021, 0.020), mat="Gunmetal", bev=0.002))
    c.append(L.box("riser2", (0.022, 0.028, 0.020), (RX, -0.024, 0.029), mat="Gunmetal", bev=0.002))
    c.append(L.box("riser3", (0.020, 0.022, 0.022), (RX, -0.064, 0.030), mat="Gunmetal", bev=0.002))
    c.append(L.box("keel", (0.046, 0.080, 0.014), (CX, -0.004, -0.043), mat="Gunmetal", bev=0.004))
    for sx in (-1, 1):
        c.append(L.box("skid", (0.008, 0.060, 0.006), (CX + sx * 0.030, -0.006, -0.0405), mat="Titanium", bev=0.0015))
        ex = L.cyl("exhaust", 0.011, 0.012, 10, "Y", "Titanium", r2=0.013, loc=(CX + sx * 0.014, -0.093, -0.004))
        L.mat_faces(ex, "Gunmetal", lambda p, n: n.y < -0.9)
        c.append(ex)
    # side pod skeleton (ship's left flank)
    c.append(L.box("podcore", (0.018, 0.078, 0.028), (-0.073, -0.030, -0.012), mat="Gunmetal", bev=0.003))
    c.append(L.cyl("podjoint", 0.010, 0.018, 10, "X", "Titanium", loc=(-0.052, -0.030, -0.010)))
    c.append(L.box("podstrut", (0.016, 0.010, 0.008), (-0.052, -0.012, 0.000), mat="Gunmetal", bev=0.0015))
    c.append(L.cyl("podnozzle", 0.007, 0.008, 8, "Y", "Titanium", r2=0.0085, loc=(-0.073, -0.071, -0.012)))
    chassis = L.join("Chassis", c)

    # ---- armour
    # 1: octagonal cowl around the mouth
    cowl = L.lathe("cowl", [(0.0200, 0.0665), (0.0290, 0.0665), (0.0290, 0.078), (0.0255, 0.092), (0.0225, 0.094),
                            (0.0200, 0.090)], 8, a0=22.5, a1=382.5, mat="Enamel", axis="Y", loc=(MX, 0, MZ))
    L.mat_faces(cowl, "EnamelShadow", lambda p, n: hypot(p.x - MX, p.z - MZ) < 0.021 or n.z < -0.6)
    L.mat_faces(cowl, "EnamelLight", lambda p, n: n.z > 0.6)
    L.bevel(cowl, 0.0014, 1, 20)
    # 2: brow visor from the cowl up to the first ridge
    brow = L.loft("brow", [L.rsec(0.090, 0.040, 0.004, 0.001, 0.0140, ch=0.0012, top=0.85),
                           L.rsec(0.066, 0.056, 0.005, 0.001, 0.0235, ch=0.0016, top=0.90),
                           L.rsec(0.047, 0.058, 0.006, 0.001, 0.0272, ch=0.0020, top=0.90)], "Enamel")
    _tone(brow)
    L.bevel(brow, 0.0012, 1, 20)

    # 3, 4: fat side shells - bent slabs covering flank and shoulder; an off-centre channel stays open on top
    def shell_sec(y, xo, zb, zt, sx):
        xi = 0.016 + sx * (RX - CX)
        pts = [(xo - 0.010, zb), (xo, zb + 0.012), (xo - 0.001, zt - 0.013), (xo - 0.011, zt - 0.002), (xi, zt),
               (xi, zt - TH), (xo - 0.014, zt - 0.002 - TH), (xo - TH - 0.001, zt - 0.016), (xo - TH, zb + 0.015),
               (xo - 0.016, zb + 0.004)]
        return [(CX + sx * x, y, z) for x, z in pts]

    shells = []
    for sx in (-1, 1):
        s = L.loft("shell", [shell_sec(0.066, 0.042, -0.026, 0.020, sx),
                             shell_sec(0.012, 0.056, -0.032, 0.031, sx),
                             shell_sec(-0.009, 0.0568, -0.0312, 0.0330, sx),
                             shell_sec(-0.012, 0.0544, -0.0311, 0.0313, sx),      # panel seam
                             shell_sec(-0.015, 0.0570, -0.0310, 0.0336, sx),
                             shell_sec(-0.040, 0.058, -0.030, 0.036, sx),
                             shell_sec(-0.082, 0.044, -0.020, 0.032, sx)], "Enamel")
        L.mat_faces(s, "EnamelLight", lambda p, n: n.z > 0.6)
        L.mat_faces(s, "EnamelShadow", lambda p, n, sx=sx: n.z < -0.3 or n.x * sx < -0.3)
        L.bevel(s, 0.0016, 1, 20)
        shells.append(s)

    # 5, 6, 7: three staggered ridge blocks stepping up along the back, each smaller than the last
    def ridge(yf, yr, zf, zr, z1, w, cx, over, slope=0.42):
        ln = yf - yr
        prof = [(yf, zf + 0.004), (yf, zf), (yr, zr), (yr - over, z1 - 0.005), (yr - over, z1), (yf - slope * ln, z1)]
        r = L.prism("ridge", prof, w, "X", "Enamel", off=cx)
        L.mat_faces(r, "EnamelLight", lambda p, n: n.z > 0.7)
        L.mat_faces(r, "EnamelShadow", lambda p, n: n.z < -0.3)
        L.bevel(r, 0.0022, 1, 20)
        slots = [L.box("slot", (0.0016, ln * 0.34, 0.0034), (cx + sx * w / 2, yr + ln * 0.30, z1 - 0.0060),
                       mat="EnamelShadow") for sx in (-1, 1)]
        return L.join("ridge", [r] + slots)

    ridges = [ridge(0.044, 0.000, 0.0255, 0.0335, 0.043, 0.062, RX - 0.006, 0.003),
              ridge(-0.004, -0.042, 0.0345, 0.0380, 0.050, 0.050, RX + 0.005, 0.003),
              ridge(-0.046, -0.078, 0.0375, 0.0350, 0.057, 0.038, RX - 0.003, 0.005, 0.5)]

    # 8: side pod shell
    pod = L.prism("pod", L.crect(0.070, 0.056, 0.015, -0.030, -0.012), 0.030, "X", "Enamel", bev=0.002, off=-0.073)
    _tone(pod)
    vent = L.box("podvent", (0.002, 0.030, 0.007), (-0.0884, -0.030, -0.004), mat="EnamelShadow")
    pod = L.join("pod", [pod, vent])

    return _ship("F04_Skipper", 0.18, chassis, [cowl, brow] + shells + ridges + [pod], [],
                 [(MX, 0.097, MZ)],
                 "跳针机 首现03。圆口偏低偏心；Armor 5/6/7 为由前到后逐级升高、逐级变小的三级背脊（对应 Skip 弹的三枚尾点），"
                 "Armor 8 为左舷吊舱壳")


# ----------------------------------------------------------------------------- F05 Sniper
def F05_sniper():
    RZ = 0.80                        # the body is flatter than it is wide

    # ---- chassis: spindle core, rear drum, ring mount, the long barrel with the rose dot on its tip
    c = [L.lathe("core", [(0, -0.034), (0.018, -0.034), (0.018, -0.028), (0.0205, -0.012), (0.0195, 0.012),
                          (0.013, 0.031), (0.013, 0.034), (0, 0.034)], 10, mat="Gunmetal", closed=False, axis="Y")]
    drum = L.lathe("drum", [(0, -0.030), (0.0225, -0.030), (0.0245, -0.033), (0.0245, -0.039), (0.0215, -0.040),
                            (0.0215, -0.044), (0.0245, -0.045), (0.0245, -0.052), (0.0180, -0.052), (0.0150, -0.047),
                            (0, -0.047)], 12, mat="Gunmetal", closed=False, axis="Y")
    L.mat_faces(drum, "Titanium", lambda p, n: hypot(p.x, p.z) < 0.0225 and -0.0445 < p.y < -0.0395)
    c.append(drum)
    c.append(L.lathe("ring", [(0.0100, 0.032), (0.0220, 0.032), (0.0220, 0.043), (0.0195, 0.046), (0.0130, 0.046),
                              (0.0100, 0.044)], 16, mat="Titanium", axis="Y"))
    barrel = L.lathe("barrel", [(0, 0.030), (0.0125, 0.030), (0.0125, 0.050), (0.0085, 0.052), (0.0085, 0.064),
                                (0.0110, 0.065), (0.0110, 0.071), (0.0055, 0.073), (0.0055, 0.100), (0.0085, 0.101),
                                (0.0085, 0.112), (0, 0.112)], 12, mat="Gunmetal", closed=False, axis="Y")
    L.mat_faces(barrel, "Titanium", lambda p, n: 0.0735 < p.y < 0.0995)
    c.append(barrel)
    c.append(L.lathe("dot", [(0, 0.110), (0.0068, 0.110), (0.0068, 0.1135), (0.0040, 0.1155), (0, 0.1155)], 12,
                     mat="Rose", closed=False, axis="Y"))
    for sx in (-1, 1):
        c.append(L.box("finroot", (0.010, 0.020, 0.013), (sx * 0.0255, -0.041, 0), mat="Gunmetal", bev=0.0015))
    chassis = L.join("Chassis", c)

    # ---- armour shells: faceted plates lofted from annular sectors (angle from +Z towards +X)
    def sector(y, r, a0, a1, n, th=0.006):
        ang = [radians(a0 + (a1 - a0) * i / n) for i in range(n + 1)]
        out = [(r * sin(a), y, r * RZ * cos(a)) for a in ang]
        inn = [((r - th) * sin(a), y, (r - th) * RZ * cos(a)) for a in reversed(ang)]
        return out + inn

    def shell(a0, a1, n, sta):
        s = L.loft("shell", [sector(y, r, a0, a1, n) for y, r in sta], "Enamel")
        L.mat_faces(s, "EnamelLight", lambda p, n: n.z > 0.6)
        L.mat_faces(s, "EnamelShadow", lambda p, n: n.z < -0.6 or (n.x * p.x + n.z * p.z < 0 and abs(n.y) < 0.5))
        L.bevel(s, 0.0012, 1, 20)
        return s

    CHEEK = [(-0.028, 0.030), (-0.012, 0.035), (0.012, 0.033), (0.031, 0.0235)]     # (y, outer radius)
    top = shell(-34, 34, 2, [(-0.026, 0.031), (-0.010, 0.0365), (0.010, 0.0345), (0.026, 0.027)])
    cheek_r = shell(48, 132, 2, CHEEK)
    cheek_l = shell(-132, -48, 2, CHEEK)
    belly = shell(146, 214, 2, [(-0.024, 0.029), (-0.010, 0.033), (0.012, 0.031), (0.028, 0.0235)])

    # ---- fins: two swept side fins on the drum, small dorsal and ventral fins
    fins = []
    for sx in (-1, 1):
        def fsec(x, yl, yt, t, sh, z):
            return [(sx * x, yl, z), (sx * x, yl - sh, z + t), (sx * x, yt + sh, z + t),
                    (sx * x, yt, z), (sx * x, yt + sh, z - t), (sx * x, yl - sh, z - t)]
        f = L.loft("fin", [fsec(0.021, -0.030, -0.052, 0.0050, 0.006, 0.0),
                           fsec(0.060, -0.064, -0.076, 0.0024, 0.003, -0.018)], "Enamel")
        _tone(f, 0.5, -0.5)
        L.bevel(f, 0.0008, 1, 20)
        fins.append(f)
    dorsal = L.prism("dorsal", [(-0.030, 0.022), (-0.046, 0.048), (-0.055, 0.048), (-0.051, 0.022)], 0.005, "X",
                     "Enamel", bev=0.001)
    ventral = L.prism("ventral", [(-0.032, -0.022), (-0.050, -0.022), (-0.053, -0.040), (-0.046, -0.040)], 0.005, "X",
                      "EnamelShadow", bev=0.001)

    return _ship("F05_Sniper", 0.12, chassis, [top, cheek_r, cheek_l, belly] + fins + [dorsal, ventral], [],
                 [(0, 0.1155, 0)],
                 "长镜狙击机 首现04。长光筒穿过短环座并与细弹同轴，筒口单一小亮点提示蓄势；Armor 5/6 为后掠侧翼，"
                 "Armor 7/8 为背鳍与腹鳍")


# ----------------------------------------------------------------------------- build
SHIPS = [F02_tumbler, F03_follower, F04_skipper, F05_sniper]


def build_all(only=None):
    return [fn() for fn in SHIPS if not only or fn.__name__.upper().startswith(only.upper())]


if __name__ == "__main__":
    only = next((a[5:] for a in sys.argv if a.startswith("only=")), None)
    L.reset()
    roots = build_all(only)
    if "norender" not in sys.argv:
        L.studio()
        for r in roots:
            F.preview(r)
    L.layout(roots, gap=0.08)
    if not only:
        L.save("HF_Fleet_A.blend")
