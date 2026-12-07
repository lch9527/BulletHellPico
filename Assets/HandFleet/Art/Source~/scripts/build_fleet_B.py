"""Fleet batch B - F06 Needle, F07 Grenadier, F08 Shutter, F09 Frigate (art bible pages 10-11).

Follows build_fleet_01.py: every ship faces +Y, origin = centre of the hit sphere (18 cm for all four).
F06-F08 share one tail (round engine drum, enamel end cap, four small swept fins in an X).
Run:  blender -b --python build_fleet_B.py [-- norender]
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh
from math import sin, cos, radians, sqrt
import hf_lib as L
import hf_fleet as F


# ----------------------------------------------------------------------------- local helpers
def pol(t, r, y=0.0):
    """Point on a circle about the Y axis. t in degrees, 0 = up (+Z), growing towards +X."""
    return (r * sin(radians(t)), y, r * cos(radians(t)))


def spin(ob, t):
    """Rotate about the Y axis so that +Z turns towards +X by t degrees (baked)."""
    return L.xf(ob, rot=(0, t, 0))


def ring(name, r_in, r_out, y0, y1, segs=16, mat="Gunmetal", ch=0.0, t0=None, t1=None, loc=None):
    """Hollow tube (or arc segment t0..t1) about the Y axis between y0 and y1, optional outer chamfer."""
    if ch > 0:
        prof = [(r_in, y0), (r_out - ch, y0), (r_out, y0 + ch), (r_out, y1 - ch), (r_out - ch, y1), (r_in, y1)]
    else:
        prof = [(r_in, y0), (r_out, y0), (r_out, y1), (r_in, y1)]
    if t0 is None:
        return L.lathe(name, prof, segs, mat=mat, axis="Y", loc=loc)
    return L.lathe(name, prof, segs, 180 - t1, 180 - t0, mat=mat, axis="Y", loc=loc)


def rev(name, prof, segs=16, mat="Gunmetal", loc=None):
    """Solid of revolution about Y. prof = (radius, y) pairs starting and ending at radius 0."""
    return L.lathe(name, prof, segs, mat=mat, closed=False, axis="Y", loc=loc)


def tone(ob, up=0.6, dn=-0.6):
    """EnamelLight on up-facing, EnamelShadow on down-facing faces."""
    L.mat_faces(ob, "EnamelLight", lambda p, n: n.z > up)
    L.mat_faces(ob, "EnamelShadow", lambda p, n: n.z < dn)
    return ob


def shell(name, top, bot, mat):
    """Closed plate from two point grids [row][col] (outer and inner surface)."""
    bm = bmesh.new()
    nr, na = len(top), len(top[0])
    T = [[bm.verts.new(p) for p in row] for row in top]
    B = [[bm.verts.new(p) for p in row] for row in bot]
    for i in range(nr - 1):
        for j in range(na - 1):
            bm.faces.new([T[i][j], T[i + 1][j], T[i + 1][j + 1], T[i][j + 1]])
            bm.faces.new([B[i][j], B[i][j + 1], B[i + 1][j + 1], B[i + 1][j]])
        bm.faces.new([T[i][0], B[i][0], B[i + 1][0], T[i + 1][0]])
        bm.faces.new([T[i][na - 1], T[i + 1][na - 1], B[i + 1][na - 1], B[i][na - 1]])
    for j in range(na - 1):
        bm.faces.new([T[0][j], T[0][j + 1], B[0][j + 1], B[0][j]])
        bm.faces.new([T[nr - 1][j], B[nr - 1][j], B[nr - 1][j + 1], T[nr - 1][j + 1]])
    return L._obj(name, bm, mat)


def tail(y0, R, fin_r=0.086, fin_back=0.070, fin_angles=(45, 135, 225, 315)):
    """Shared F06-F08 tail behind y0: gunmetal collar + neck + nozzle (chassis parts),
    enamel end cap and four swept fins (armour). Returns (chassis_parts, cap, fins)."""
    c = [ring("collar", R * 0.5, R, y0 - 0.012, y0 + 0.003, 16, "Gunmetal", ch=0.0015),
         ring("neck", R * 0.4, R * 0.78, y0 - 0.031, y0 - 0.010, 16, "Gunmetal"),
         ring("band", R * 0.70, R * 0.87, y0 - 0.0230, y0 - 0.0175, 16, "Titanium")]
    noz = rev("nozzle", [(0, y0 - 0.040), (R * 0.42, y0 - 0.040), (R * 0.54, y0 - 0.058), (R * 0.64, y0 - 0.058),
                         (R * 0.64, y0 - 0.029), (0, y0 - 0.029)], 16, "Gunmetal")
    L.mat_faces(noz, "Titanium", lambda p, n: n.y < -0.9 and p.y < y0 - 0.057)
    c.append(noz)
    for t in (0, 90, 180, 270):                      # clamp blocks on the neck
        c.append(spin(L.box("clamp", (0.008, 0.016, 0.006), (0, y0 - 0.020, R * 0.84), mat="Gunmetal", bev=0.001), t))
    cap = L.lathe("cap", [(R * 0.66, y0 - 0.055), (R * 0.90, y0 - 0.055), (R * 1.05, y0 - 0.047),
                          (R * 1.05, y0 - 0.035), (R * 0.95, y0 - 0.029), (R * 0.66, y0 - 0.029)],
                  16, mat="Enamel", axis="Y")
    L.mat_faces(cap, "EnamelShadow", lambda p, n: n.y < -0.3 or n.z < -0.6)
    L.mat_faces(cap, "EnamelLight", lambda p, n: n.z > 0.75 and n.y > -0.3)
    fins = []
    rr = R * 0.93
    for t in fin_angles:
        c.append(spin(L.box("bracket", (0.011, 0.016, 0.010), (0, y0 - 0.010, R * 0.95), mat="Gunmetal", bev=0.0012), t))
        ya, yb = y0 - 0.001, y0 - 0.031
        yc, yd = y0 - fin_back + 0.020, y0 - fin_back
        f = L.loft("fin", [
            [(-0.0042, ya, rr), (-0.0042, yb, rr), (0.0042, yb, rr), (0.0042, ya, rr)],
            [(-0.0030, ya - 0.012, rr + 0.012), (-0.0030, yb - 0.008, rr + 0.010), (0.0030, yb - 0.008, rr + 0.010), (0.0030, ya - 0.012, rr + 0.012)],
            [(-0.0014, yc, fin_r), (-0.0014, yd, fin_r - 0.004), (0.0014, yd, fin_r - 0.004), (0.0014, yc, fin_r)],
        ], "Enamel")
        spin(f, t)
        tone(f, 0.55, -0.55)
        L.bevel(f, 0.0010, 1, 30)
        fins.append(f)
    return c, cap, fins


# ----------------------------------------------------------------------------- F06 Needle
def F06_needle():
    y0, R = -0.046, 0.033
    c, cap, fins = tail(y0, R, fin_r=0.080, fin_back=0.066)

    # ---- chassis: faceted core block and the stepped needle housing
    c.append(L.loft("core", [L.rsec(-0.046, 0.050, 0.056, ch=0.014), L.rsec(-0.004, 0.054, 0.060, ch=0.015),
                             L.rsec(0.008, 0.044, 0.046, ch=0.012)], "Gunmetal"))
    c.append(L.cyl("h1", 0.0235, 0.017, 12, "Y", "Gunmetal", loc=(0, 0.0145, 0)))
    c.append(ring("h1band", 0.018, 0.0255, 0.012, 0.017, 12, "Titanium"))
    c.append(L.cyl("h2", 0.0185, 0.014, 12, "Y", "Gunmetal", loc=(0, 0.030, 0)))
    c.append(L.cyl("h3", 0.0150, 0.016, 12, "Y", "Titanium", r2=0.0120, loc=(0, 0.045, 0)))
    c.append(ring("sleeve", 0.0072, 0.0108, 0.053, 0.061, 12, "Gunmetal"))
    c.append(ring("socket", 0.0074, 0.0100, 0.0605, 0.0625, 12, "Rose"))      # glow ring the needle slides through
    for sz in (-1, 1):                               # guard hinges
        c.append(L.cyl("hinge", 0.0055, 0.046, 10, "X", "Titanium", loc=(0, -0.043, sz * 0.0335)))
    for sx in (-1, 1):                               # side pistons beside the housing
        c.append(L.cyl("piston", 0.0045, 0.030, 8, "Y", "Titanium", loc=(sx * 0.018, 0.016, 0)))
    chassis = L.join("Chassis", c)

    # ---- needle: titanium shaft + the rose tip on the ship axis; slides along Y
    n = [L.cyl("shaft", 0.0066, 0.050, 10, "Y", "Titanium", loc=(0, 0.057, 0)),
         L.cyl("collar", 0.0098, 0.008, 10, "Y", "Gunmetal", loc=(0, 0.069, 0)),
         rev("tip", [(0, 0.078), (0.0098, 0.078), (0.0098, 0.085), (0.0008, 0.123), (0, 0.123)], 10, "Rose")]
    needle = L.join("Needle", n, origin=(0, 0.032, 0))

    # ---- guard blades: top and bottom tines of the fork, hinged at the rear
    def guard_mesh():
        return L.loft("guard", [
            L.rsec(-0.046, 0.044, 0.013, 0, 0.0375, ch=0.004, top=0.80),
            L.rsec(-0.006, 0.058, 0.022, 0, 0.0410, ch=0.006, top=0.70),
            L.rsec(0.030, 0.050, 0.020, 0, 0.0410, ch=0.005, top=0.70),
            L.rsec(0.036, 0.034, 0.013, 0, 0.0385, ch=0.004, top=0.70),
            L.rsec(0.082, 0.024, 0.010, 0, 0.0310, ch=0.003, top=0.70),
            L.rsec(0.127, 0.007, 0.004, 0, 0.0165, ch=0.001, top=0.70),
        ], "Enamel")

    gt = guard_mesh()
    tone(gt, 0.6, -0.5)
    L.bevel(gt, 0.0012, 1, 20)
    gt.name = "Guard_T"
    L.set_origin(gt, (0, -0.043, 0.0335))
    gb = guard_mesh()
    L.xf(gb, scale=(1, 1, -1))
    L.mat_faces(gb, "EnamelShadow", lambda p, n: n.z > 0.5)      # inner face of the lower tine
    L.mat_faces(gb, "EnamelLight", lambda p, n: abs(n.z) < 0.3 and abs(n.x) > 0.6 and p.z > -0.03)
    L.bevel(gb, 0.0012, 1, 20)
    gb.name = "Guard_B"
    L.set_origin(gb, (0, -0.043, -0.0335))

    # ---- armour: two cheek plates on the core sides, end cap, four fins
    cheeks = []
    outline = [(-0.046, -0.020), (-0.046, 0.020), (-0.012, 0.027), (0.016, 0.012), (0.016, -0.012), (-0.012, -0.027)]
    for sx in (-1, 1):
        ck = L.loft("cheek", [
            [(sx * 0.0262, y, z) for y, z in outline],
            [(sx * 0.0370, -0.016 + (y + 0.016) * 0.74, z * 0.70) for y, z in outline],
        ], "Enamel")
        tone(ck, 0.5, -0.5)
        L.bevel(ck, 0.0012, 1, 20)
        cheeks.append(ck)

    return F.fleet("F06_Needle", 0.18, chassis, cheeks + [cap] + fins, [needle, gt, gb], [(0, 0.125, 0)],
                   "针刺机 首现06。Needle 为中央注射针(沿Y轴伸缩，玫红针尖在轴心)；Guard_T/Guard_B 为上下两片叉形护片，"
                   "枢轴在尾端铰链；Armor 1/2 为左右颊甲，Armor 3 为尾罩，Armor 4-7 为尾翼")


# ----------------------------------------------------------------------------- F07 Grenadier
def F07_grenadier():
    y0, R = -0.036, 0.036
    c, cap, fins = tail(y0, R, fin_r=0.090, fin_back=0.070)
    RR = 0.052            # radius of the ring of launch holes
    yf = 0.076            # front face of the tubes
    angs = [30, 90, 150, 210, 270, 330]

    # ---- chassis: drum, hub with the rose centre light, six dark launch tubes
    c.append(L.cyl("drum", 0.047, 0.040, 16, "Y", "Gunmetal", loc=(0, -0.016, 0), bev=0.003))
    c.append(ring("drumband", 0.040, 0.0505, -0.031, -0.024, 16, "Titanium"))
    c.append(L.cyl("hub", 0.0290, 0.064, 12, "Y", "Gunmetal", loc=(0, 0.034, 0)))
    c.append(ring("bezel", 0.0100, 0.0160, 0.064, 0.0715, 12, "Titanium", ch=0.0015))
    c.append(L.cyl("eye", 0.0108, 0.009, 12, "Y", "Rose", r2=0.0085, loc=(0, 0.0705, 0)))
    for t in angs:
        x, _, z = pol(t, RR)
        cup = rev("tube", [(0, 0.020), (0.0165, 0.020), (0.0165, yf), (0.0195, yf), (0.0195, -0.012), (0, -0.012)],
                  12, "Gunmetal", loc=(x, 0, z))
        L.mat_faces(cup, "Titanium", lambda p, n: n.y > 0.9 and p.y > yf - 0.001)
        c.append(cup)
    for t in (0, 60, 120, 180, 240, 300):            # bolts between the tubes on the hub face
        c.append(L.cyl("bolt", 0.0028, 0.004, 6, "Y", "Titanium", loc=pol(t, 0.0225, 0.066)))
    chassis = L.join("Chassis", c)

    # ---- armour: three plates, each shrouds two neighbouring tubes
    lobes = []
    prof = [(0.0207, -0.022), (0.0225, -0.022), (0.0248, -0.013), (0.0248, yf - 0.009), (0.0232, yf - 0.003), (0.0207, yf - 0.003)]
    for ta, tb in ((330, 30), (90, 150), (210, 270)):
        parts = []
        for t in (ta, tb):
            x, _, z = pol(t, RR)
            parts.append(L.lathe("shroud", prof, 12, mat="Enamel", axis="Y", loc=(x, 0, z)))
        tm = (ta + tb) / 2 if tb > ta else 0
        web = L.prism("web", [(-0.0062, 0.036), (0.0062, 0.036), (0.0105, 0.058), (0.0080, 0.0655), (-0.0080, 0.0655), (-0.0105, 0.058)],
                      yf - 0.013 + 0.018, "Y", "Enamel", off=(yf - 0.013 - 0.018) / 2)
        spin(web, tm)
        parts.append(web)
        lobe = L.join("lobe", parts)
        tone(lobe, 0.6, -0.6)
        lobes.append(lobe)

    muz = [pol(t, RR, yf + 0.002) for t in angs]
    return F.fleet("F07_Grenadier", 0.18, chassis, lobes + [cap] + fins, [], muz,
                   "散种机 首现07。正面六孔发射盘(Muzzle 1-6 自右上起顺序一孔一个)，中心玫红小灯；"
                   "Armor 1-3 各包两根发射管，Armor 4 为尾罩，Armor 5-8 为尾翼")


# ----------------------------------------------------------------------------- F08 Shutter
def F08_shutter():
    y0, R = -0.042, 0.036
    c, cap, fins = tail(y0, R, fin_r=0.090, fin_back=0.078)
    Rd, Rs, yr = 0.078, 0.094, 0.022           # leaf outer radius, dome sphere radius, rim plane
    r_in = 0.022                               # radius of the centre opening
    base = sqrt(Rs * Rs - Rd * Rd)

    def dome(rho):
        return yr + sqrt(Rs * Rs - rho * rho) - base

    # ---- chassis: bowl body, dark under-dome, centre rings and the rose eye
    prof = [(0, y0), (0.036, y0), (0.060, -0.016), (0.069, -0.002), (0.069, 0.012)]
    for rho in (0.066, 0.054, 0.040, 0.027):
        prof.append((rho, dome(rho) - 0.0085))
    prof += [(0.024, 0.042), (0, 0.042)]
    c.append(rev("bowl", prof, 18, "Gunmetal"))
    c.append(ring("iris1", 0.0170, 0.0235, 0.040, 0.0500, 12, "Titanium", ch=0.0015))
    c.append(ring("iris2", 0.0105, 0.0175, 0.040, 0.0465, 12, "Gunmetal"))
    c.append(L.cyl("eye", 0.0110, 0.011, 12, "Y", "Rose", r2=0.0080, loc=(0, 0.0475, 0)))
    th0 = [0, 120, 240]
    for t in th0:                                    # hinge clamp + pin at every leaf's outer corner
        c.append(spin(L.box("clampR", (0.020, 0.026, 0.014), (0, -0.002, 0.0765), mat="Gunmetal", bev=0.002), t))
        c.append(L.cyl("pin", 0.0050, 0.016, 8, "Y", "Titanium", loc=pol(t + 5, 0.0715, 0.014)))
    for t in (0, 90, 180, 270):                      # ribs on the rear cone
        c.append(spin(L.box("rib", (0.009, 0.030, 0.006), (0, -0.029, 0.0495), (42.7, 0, 0), "Titanium", 0.0012), t))
    chassis = L.join("Chassis", c)

    # ---- leaves: three aperture blades on the dome, spiral seams, each one tilted so that its
    #      leading edge rides above the next leaf (real 3.5 mm dark gaps between them)
    S, gap, thick, nr, na = 70.0, 0.0055, 0.0050, 7, 10
    leaves = []
    for k, t in enumerate(th0):
        top, bot = [], []
        for i in range(nr):
            s = i / (nr - 1)
            rho = r_in + (Rd - r_in) * s
            a0 = t + S * (1 - s) ** 1.3
            span = 120.0 - (gap / rho) * 57.2958
            rt, rb = [], []
            for j in range(na):
                u = j / (na - 1)
                x, _, z = pol(a0 + span * u, rho)
                y = dome(rho) + 0.0070 * (u - 0.45)
                rt.append((x, y, z))
                rb.append((x, y - thick, z))
            top.append(rt)
            bot.append(rb)
        leaf = shell("Leaf %d" % (k + 1), top, bot, "Enamel")
        # edge walls dark so the seams stay readable
        L.mat_faces(leaf, "EnamelShadow", lambda p, n: n.y < 0.25)
        L.bevel(leaf, 0.0011, 1, 40)
        L.set_origin(leaf, pol(t + 5, 0.0715, yr - 0.004))
        leaves.append(leaf)
    L.mat_faces(leaves[0], "EnamelLight", lambda p, n: n.y > 0.25)   # the upper leaf catches the light

    # ---- armour: three rim segments between the hinge clamps, end cap, four fins
    rims = []
    for t in th0:
        rm = L.lathe("rim", [(0.0685, -0.016), (0.0770, -0.016), (0.0835, -0.008), (0.0835, 0.004), (0.0790, 0.0095), (0.0685, 0.0095)],
                     7, 180 - (t + 113), 180 - (t + 7), mat="Enamel", axis="Y")
        tone(rm, 0.6, -0.6)
        rims.append(rm)

    return F.fleet("F08_Shutter", 0.18, chassis, rims + [cap] + fins, leaves, [(0, 0.060, 0)],
                   "快门机 首现08。Leaf 1-3 为三片可分离快门叶片(枢轴在各自外缘铰链销)，叶片间保留三条暗缝，"
                   "中心玫红眼；Armor 1-3 为外缘环甲，Armor 4 为尾罩，Armor 5-8 为尾翼")


# ----------------------------------------------------------------------------- F09 Frigate
def F09_frigate():
    PX, GZ = 0.054, -0.012                     # pod centre line, gun axis height
    c = []

    # ---- chassis: bridge frame + the two fixed gun cores with their rose muzzles
    c.append(L.frame("bridge", L.crect(0.066, 0.046, 0.008, 0, -0.002), L.crect(0.040, 0.022, 0.004, 0, -0.002),
                     0.034, "Y", "Gunmetal", bev=0.0015, off=-0.004))
    c.append(L.box("bridgebar", (0.050, 0.012, 0.008), (0, -0.004, -0.002), mat="Titanium", bev=0.0015))
    for sx in (-1, 1):
        x = sx * PX
        c.append(L.cyl("gun", 0.0175, 0.146, 12, "Y", "Gunmetal", loc=(x, -0.003, GZ)))
        c.append(ring("gunband", 0.015, 0.0195, 0.030, 0.038, 12, "Titanium", loc=(x, 0, GZ)))
        c.append(ring("muzzle", 0.0122, 0.0200, 0.068, 0.087, 12, "Titanium", ch=0.002, loc=(x, 0, GZ)))
        c.append(L.cyl("lens", 0.0128, 0.011, 12, "Y", "Rose", r2=0.0105, loc=(x, 0.0785, GZ)))
        c.append(ring("exhaust", 0.0090, 0.0150, -0.094, -0.074, 12, "Titanium", loc=(x, 0, GZ)))
        c.append(L.box("keel", (0.018, 0.090, 0.010), (x, -0.020, GZ - 0.016), mat="Gunmetal", bev=0.002))
        c.append(L.cyl("joint", 0.0070, 0.010, 10, "X", "Titanium", loc=(sx * 0.0290, -0.004, 0.014)))
        c.append(L.box("rail", (0.006, 0.070, 0.014), (x - sx * 0.019, -0.006, GZ), mat="Titanium", bev=0.0015))
        for yy in (-0.052, -0.036):                  # side vents under the hood, outer side
            c.append(L.box("vent", (0.004, 0.010, 0.008), (x - sx * 0.0175, yy, GZ + 0.004), mat="Titanium", bev=0.0008))
    chassis = L.join("Chassis", c)

    # ---- pods: the hood + beak of each short nacelle (recoil along Y around the fixed gun core)
    pods = []
    for sx, nm in ((-1, "Pod_L"), (1, "Pod_R")):
        x = sx * PX
        inner = L.loft("inner", [L.rsec(-0.084, 0.028, 0.014, x, 0.012, ch=0.003), L.rsec(0.030, 0.046, 0.020, x, 0.012, ch=0.004),
                                 L.rsec(0.086, 0.026, 0.010, x, 0.011, ch=0.003)], "Gunmetal")
        hood = L.loft("hood", [
            L.rsec(-0.092, 0.034, 0.016, x, 0.0200, ch=0.005, top=0.70),
            L.rsec(-0.064, 0.052, 0.025, x, 0.0215, ch=0.007, top=0.62),
            L.rsec(0.020, 0.060, 0.026, x, 0.0210, ch=0.008, top=0.58),
            L.rsec(0.062, 0.050, 0.022, x, 0.0180, ch=0.007, top=0.52),
        ], "Enamel")
        beak = L.loft("beak", [
            L.rsec(0.0665, 0.048, 0.0205, x, 0.0172, ch=0.006, top=0.52),
            L.rsec(0.092, 0.030, 0.0120, x, 0.0135, ch=0.004, top=0.50),
            L.rsec(0.107, 0.008, 0.0040, x, 0.0105, ch=0.001, top=0.60),
        ], "Enamel")
        for o in (hood, beak):
            tone(o, 0.6, -0.6)
            L.bevel(o, 0.0012, 1, 20)
        pod = L.join(nm, [inner, hood, beak], origin=(sx * 0.0290, -0.004, 0.014))
        pods.append(pod)

    # ---- armour: jaw blade + outer flank plate + dorsal fin on each pod, bridge cover
    jaws, flanks, dfins = [], [], []
    for sx in (-1, 1):
        x = sx * PX
        jw = L.loft("jaw", [
            L.rsec(-0.014, 0.044, 0.014, x, GZ - 0.0275, ch=0.004, bot=0.65),
            L.rsec(0.056, 0.042, 0.014, x, GZ - 0.0275, ch=0.004, bot=0.65),
            L.rsec(0.101, 0.010, 0.005, x, GZ - 0.0190, ch=0.0015, bot=0.70),
        ], "Enamel")
        tone(jw, 0.6, -0.5)
        L.bevel(jw, 0.0012, 1, 20)
        jaws.append(jw)

        fl = L.prism("flank", [(-0.084, -0.008), (-0.070, 0.004), (0.046, 0.004), (0.062, -0.010), (0.044, -0.028), (-0.066, -0.028)],
                     0.007, "X", "Enamel", bev=0.0013)
        L.xf(fl, rot=(0, sx * -8, 0))
        L.xf(fl, loc=(x + sx * 0.0245, 0, 0))
        tone(fl, 0.5, -0.5)
        flanks.append(fl)

        fz = 0.0325
        df = L.loft("dfin", [
            [(x - 0.0036, -0.016, fz), (x - 0.0036, -0.074, fz), (x + 0.0036, -0.074, fz), (x + 0.0036, -0.016, fz)],
            [(x - 0.0015, -0.070, fz + 0.040), (x - 0.0015, -0.096, fz + 0.040), (x + 0.0015, -0.096, fz + 0.040), (x + 0.0015, -0.070, fz + 0.040)],
        ], "Enamel")
        L.mat_faces(df, "EnamelLight", lambda p, n: n.z > 0.5)
        L.mat_faces(df, "EnamelShadow", lambda p, n: n.y < -0.5)
        L.bevel(df, 0.0011, 1, 30)
        dfins.append(df)
    cover = L.box("cover", (0.040, 0.028, 0.007), (0, -0.004, 0.0235), mat="Enamel", bev=0.0018)
    tone(cover, 0.6, -0.6)

    muz = [(-PX, 0.090, GZ), (PX, 0.090, GZ)]
    return F.fleet("F09_Frigate", 0.18, chassis, jaws + flanks + dfins + [cover], pods, muz,
                   "护卫舰 首现09。Pod_L/Pod_R 为左右短舱外罩(枢轴在桥接关节，沿Y轴后坐)，各带一个圆形玫红炮口(Muzzle 1 左, 2 右)；"
                   "Armor 1/2 下颚刃，Armor 3/4 外侧裙甲，Armor 5/6 背鳍，Armor 7 桥盖")


def build_all():
    return [F06_needle(), F07_grenadier(), F08_shutter(), F09_frigate()]


if __name__ == "__main__":
    L.reset()
    roots = build_all()
    if "norender" not in sys.argv:
        L.studio()
        for r in roots:
            F.preview(r)
    L.layout(roots, gap=0.08)
    L.save("HF_Fleet_B.blend")
