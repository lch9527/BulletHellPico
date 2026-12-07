"""Fleet batch D (art bible pages 12-13): F14 Lancer, F15 Bell, F16 Gatekeeper (boss).

F14 长矛机: 两条前伸导轨, 轨尖外张, 轨尖之间保留真实负空间。判定直径 18 cm。
F15 钟罩机: 钟形谐振腔口朝前下 25 度, 罩壁由分片甲板围成, 外缘底部留一处约 80 度断面。判定直径 18 cm。
F16 守门者: 骨白四分外壳 + 十字活塞槽 + 橙色卡箍 + 梅紫虹膜, 内含珠环 / 扇面 / 发光芯。判定直径 48 cm。
Run:  blender -b --python build_fleet_D.py [-- norender]
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bmesh
from math import radians, degrees, sin, cos, asin, acos
from mathutils import Vector, Matrix
import hf_lib as L
import hf_fleet as F


# ----------------------------------------------------------------------------- local helpers
def grid_solid(name, outer, inner, mat=None, bev=0.0):
    """Closed plate between two point grids (rows x cols) of the same shape."""
    bm = bmesh.new()
    O = [[bm.verts.new(p) for p in row] for row in outer]
    I = [[bm.verts.new(p) for p in row] for row in inner]
    nr, nc = len(O), len(O[0])
    for i in range(nr - 1):
        for j in range(nc - 1):
            bm.faces.new([O[i][j], O[i][j + 1], O[i + 1][j + 1], O[i + 1][j]])
            bm.faces.new([I[i][j], I[i + 1][j], I[i + 1][j + 1], I[i][j + 1]])
    for j in range(nc - 1):
        bm.faces.new([O[0][j], I[0][j], I[0][j + 1], O[0][j + 1]])
        bm.faces.new([O[nr - 1][j], O[nr - 1][j + 1], I[nr - 1][j + 1], I[nr - 1][j]])
    for i in range(nr - 1):
        bm.faces.new([O[i][0], O[i + 1][0], I[i + 1][0], I[i][0]])
        bm.faces.new([O[i][nc - 1], I[i][nc - 1], I[i + 1][nc - 1], O[i + 1][nc - 1]])
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
    L._bevel_bm(bm, bev)
    return L._obj(name, bm, mat)


def sph(R, th, ps):
    """Point on a sphere whose pole is +Y. th = angle from +Y, ps = roll from +X towards +Z (radians)."""
    return (R * sin(th) * cos(ps), R * cos(th), R * sin(th) * sin(ps))


def rod(name, p0, p1, r, segs=10, mat="Titanium", r2=None, bev=0):
    """Cylinder between two points (transform baked)."""
    p0, p1 = Vector(p0), Vector(p1)
    d = p1 - p0
    ob = L.cyl(name, r, d.length, segs, "Z", mat, r2=r2, bev=bev)
    ob.data.transform(Matrix.Translation((p0 + p1) / 2) @ d.to_track_quat("Z", "Y").to_matrix().to_4x4())
    ob.data.update()
    return ob


def tri_ngons(ob):
    """Triangulate faces with more than 4 corners (concave lathe caps) so every importer agrees."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    big = [f for f in bm.faces if len(f.verts) > 4]
    if big:
        bmesh.ops.triangulate(bm, faces=big, quad_method="BEAUTY", ngon_method="EAR_CLIP")
    bm.to_mesh(ob.data)
    bm.free()
    return ob


def two_tone(ob, up=0.6, down=-0.6):
    L.mat_faces(ob, "EnamelLight", lambda p, n: n.z > up)
    L.mat_faces(ob, "EnamelShadow", lambda p, n: n.z < down)
    return ob


# ============================================================================= F14 Lancer
def F14_lancer():
    RX, RZ = 0.046, -0.010          # rail centre line
    PY, FL = 0.088, 14.0            # rail-tip pivot depth, outward flare of the tips (degrees)

    # ---- chassis: body core with the eye, cross beam, the two rail beams and the tip tongues
    c = [L.box("core", (0.046, 0.056, 0.028), (0, -0.038, 0.009), mat="Gunmetal", bev=0.003)]
    c.append(L.box("beam", (0.152, 0.018, 0.012), (0, -0.036, -0.008), mat="Gunmetal", bev=0.002))
    c.append(L.box("keel", (0.022, 0.052, 0.010), (0, -0.036, -0.013), mat="Titanium", bev=0.002))
    c.append(L.cyl("eyehouse", 0.0185, 0.016, 8, "Y", "Gunmetal", bev=0.002, loc=(0, -0.004, 0.012), rot=(0, 22.5, 0)))
    c.append(L.cyl("eyerim", 0.0138, 0.003, 12, "Y", "Titanium", loc=(0, 0.0045, 0.012)))
    c.append(L.cyl("eye", 0.0108, 0.003, 12, "Y", "Rose", loc=(0, 0.0062, 0.012)))
    for ex in (-0.011, 0.011):
        c.append(L.cyl("exhaust", 0.0065, 0.010, 8, "Y", "Gunmetal", r2=0.0085, loc=(ex, -0.088, 0.010)))
    h = []                                                    # right half, mirrored below
    h.append(L.box("rail", (0.014, 0.144, 0.020), (RX, 0.019, RZ), mat="Gunmetal", bev=0.002))
    h.append(L.box("railtop", (0.008, 0.110, 0.004), (RX, 0.034, RZ + 0.0115), mat="Titanium", bev=0.001))
    h.append(L.box("railkeel", (0.006, 0.120, 0.004), (RX, 0.026, RZ - 0.0115), mat="Titanium", bev=0.001))
    for y in (-0.006, 0.034, 0.074):
        h.append(L.box("clamp", (0.022, 0.013, 0.027), (RX, y, RZ), mat="Gunmetal", bev=0.002))
    h.append(L.cyl("piston", 0.0045, 0.022, 8, "X", "Titanium", loc=(0.029, -0.016, RZ + 0.006)))
    h.append(L.cyl("root", 0.011, 0.018, 8, "Y", "Gunmetal", loc=(RX, -0.058, RZ), rot=(0, 22.5, 0)))
    tongue = L.prism("tongue", [(-0.010, -0.004), (0.002, -0.004), (0.002, 0.056), (-0.002, 0.056), (-0.010, 0.048)],
                     0.024, "Z", "Gunmetal", bev=0.001)
    # rose strip: one vertical band wrapped round the inner front corner of the tip
    s1 = L.box("strip", (0.0016, 0.008, 0.020), (-0.0102, 0.044, 0), mat="Rose")          # on the inner face
    s2 = L.box("strip", (0.0016, 0.008, 0.020), (0, 0, 0), mat="Rose")                    # on the nose chamfer
    L.xf(s2, rot=(0, 0, -45))
    L.xf(s2, loc=(-0.0076, 0.0512, 0))
    for ob in (tongue, s1, s2):
        L.xf(ob, rot=(0, 0, -FL))
        L.xf(ob, loc=(RX, PY, RZ))
        h.append(ob)
    hr = L.join("half", h)
    hl = L.mirror(hr, "halfL")
    chassis = L.join("Chassis", c + [hr, hl])

    # ---- armour
    # 1: body cowl
    cowl = L.loft("cowl", [L.rsec(-0.068, 0.050, 0.038, 0, 0.015, ch=0.011, top=0.74),
                           L.rsec(-0.046, 0.068, 0.050, 0, 0.017, ch=0.014, top=0.74),
                           L.rsec(-0.022, 0.066, 0.048, 0, 0.017, ch=0.014, top=0.74),
                           L.rsec(-0.008, 0.052, 0.040, 0, 0.015, ch=0.011, top=0.78)], "Enamel")
    two_tone(cowl)
    L.bevel(cowl, 0.0015, 1, 20)

    # 2, 3: rail sleeves - long outer plates
    def sleeve():
        s = L.prism("sleeve", [(-0.012, 0.002), (0.076, 0.002), (0.084, -0.006), (0.084, -0.022), (0.076, -0.027),
                               (-0.004, -0.027), (-0.012, -0.019)], 0.009, "X", "Enamel", bev=0.0015, off=0.0580)
        r = L.box("rib", (0.004, 0.050, 0.010), (0.0635, 0.034, -0.012), mat="Enamel", bev=0.0012)
        s = L.join("sleeve", [s, r])
        two_tone(s)
        L.mat_faces(s, "EnamelShadow", lambda p, n: n.x < -0.5)
        return s
    sl_r = sleeve()
    sl_l = L.mirror(sl_r, "sleeveL")

    # 4, 5: flared rail tips
    def tip():
        t = L.loft("tip", [L.rsec(-0.004, 0.013, 0.028, 0.0095, 0, ch=0.004),
                           L.rsec(0.036, 0.021, 0.032, 0.0135, 0, ch=0.005),
                           L.rsec(0.050, 0.017, 0.026, 0.0115, 0, ch=0.005),
                           L.rsec(0.060, 0.008, 0.016, 0.0070, 0, ch=0.003)], "Enamel")
        L.bevel(t, 0.0012, 1, 20)
        L.xf(t, rot=(0, 0, -FL))
        L.xf(t, loc=(RX, PY, RZ))
        two_tone(t)
        return t
    tp_r = tip()
    tp_l = L.mirror(tp_r, "tipL")

    # 6, 7: shoulder plate + outer pod + upright fin (one piece per side)
    def shoulder():
        a = L.box("bridge", (0.046, 0.030, 0.008), (0.060, -0.040, 0.008), mat="Enamel", bev=0.002)
        pod = L.prism("pod", [(-0.068, -0.016), (-0.018, -0.016), (-0.008, -0.006), (-0.014, 0.012), (-0.060, 0.012),
                              (-0.068, 0.002)], 0.017, "X", "Enamel", bev=0.002, off=0.0860)
        fin = L.prism("fin", [(-0.018, 0.0), (0.018, 0.0), (-0.001, 0.060), (-0.015, 0.060)], 0.006, "X", "Enamel", bev=0.0012)
        L.xf(fin, rot=(0, 9, 0))
        L.xf(fin, loc=(0.044, -0.044, 0.010))
        s = L.join("shoulder", [a, pod, fin])
        two_tone(s, 0.7, -0.7)
        return s
    sh_r = shoulder()
    sh_l = L.mirror(sh_r, "shoulderL")

    # 8: rear cowl
    rear = L.loft("rear", [L.rsec(-0.087, 0.034, 0.022, 0, 0.013, ch=0.006, top=0.7),
                           L.rsec(-0.070, 0.054, 0.038, 0, 0.014, ch=0.009, top=0.74)], "EnamelShadow")
    L.bevel(rear, 0.0012, 1, 20)

    parts = [cowl, sl_l, sl_r, tp_l, tp_r, sh_l, sh_r, rear]
    for o in [chassis] + parts:
        tri_ngons(o)
    return F.fleet("F14_Lancer", 0.18, chassis, parts, [], [(0, 0.134, RZ)],
                   "长矛机 首现14。两条导轨前伸越出判定球，轨尖外张并留有真实负空间；玫红条在轨尖内侧 (Chassis)。"
                   "Armor 2/3 导轨护板，Armor 4/5 轨尖，Armor 6/7 肩甲+立鳍")


# ============================================================================= F15 Bell
def F15_bell():
    TILT = -25.0                    # mouth faces +Y and 25 degrees down
    OFF = (0.0, 0.0, 0.016)      # recentres the tilted bell on the hit sphere

    def place(ob):
        L.xf(ob, rot=(TILT, 0, 0))
        L.xf(ob, loc=OFF)
        return ob

    # everything is modelled in the "bell frame": axis = +Y, h = depth along it (mouth at h = +0.068),
    # lathe compass angle 0 = bottom (-Z), 90 = +X, 180 = top
    NA, NB = 42.0, 318.0            # the skirt covers NA..NB, the rest (84 deg, bottom) is the cut-out
    UP_OUT = [(0.033, -0.034), (0.041, -0.018), (0.050, 0.000), (0.054, 0.008)]
    UP_IN = [(0.048, 0.008), (0.044, 0.000), (0.035, -0.018), (0.027, -0.034)]
    SK_OUT = [(0.058, 0.010), (0.069, 0.036), (0.072, 0.036), (0.081, 0.058), (0.085, 0.060), (0.085, 0.068)]
    SK_IN = [(0.079, 0.068), (0.079, 0.060), (0.075, 0.058), (0.064, 0.036), (0.052, 0.010)]

    # ---- chassis
    c = [L.lathe("hub", [(0, -0.056), (0.014, -0.056), (0.014, -0.038), (0.024, -0.036), (0.033, -0.016),
                         (0.040, 0.000), (0.040, 0.006), (0.036, 0.008), (0, 0.008)], 14, closed=False, axis="Y", mat="Gunmetal")]
    c.append(L.lathe("emitrim", [(0.019, 0.008), (0.0245, 0.008), (0.0245, 0.0125), (0.019, 0.0125)], 14, axis="Y", mat="Titanium"))
    c.append(L.cyl("emitter", 0.0185, 0.004, 14, "Y", "Rose", loc=(0, 0.0095, 0)))
    c.append(L.lathe("openring", [(0.0300, 0.008), (0.0355, 0.008), (0.0355, 0.0105), (0.0300, 0.0105)], 12, NA, NB,
                     axis="Y", mat="Rose"))
    c.append(L.lathe("collar", [(0.024, -0.041), (0.037, -0.041), (0.037, -0.033), (0.024, -0.033)], 12, axis="Y", mat="Titanium"))
    c.append(L.lathe("hoop", [(0.038, 0.003), (0.0565, 0.003), (0.0565, 0.011), (0.038, 0.011)], 16, axis="Y", mat="Gunmetal"))
    c.append(L.lathe("rimhoop", [(0.072, 0.061), (0.0775, 0.061), (0.0775, 0.066), (0.072, 0.066)], 15, NA - 1.5, NB + 1.5,
                     axis="Y", mat="Gunmetal"))
    n_st = 5
    step = (NB - NA) / n_st
    for i in range(n_st + 1):                                  # skirt ribs, they also frame the cut-out
        a = NA + step * i
        c.append(L.lathe("rib", [(0.048, 0.010), (0.056, 0.010), (0.0825, 0.062), (0.0825, 0.067), (0.074, 0.067)],
                         1, a - 1.6, a + 1.6, axis="Y", mat="Gunmetal"))
    for a in (0.0, 180.0):                                     # ribs between the two shoulder halves
        c.append(L.lathe("rib2", [(0.024, -0.034), (0.031, -0.034), (0.052, 0.008), (0.046, 0.008)],
                         1, a - 2.5, a + 2.5, axis="Y", mat="Gunmetal"))
    # yoke: two arms from the neck down to the shoulder, a top bracket and the antenna rods
    for sx in (-1, 1):
        for pts in ([(0.012, -0.066), (0.046, -0.066), (0.050, -0.058), (0.012, -0.058)],
                    [(0.046, -0.066), (0.060, -0.050), (0.053, -0.046), (0.041, -0.060)],
                    [(0.053, -0.052), (0.060, -0.052), (0.060, -0.022), (0.053, -0.022)],
                    [(0.034, -0.030), (0.060, -0.030), (0.060, -0.021), (0.036, -0.021)]):
            c.append(L.prism("yoke", [(sx * x, y) for x, y in pts], 0.009, "Z", "Gunmetal", bev=0.0012))
        for x, y in ((0.047, -0.062), (0.0565, -0.049), (0.0565, -0.026)):
            c.append(L.cyl("knuckle", 0.0058, 0.012, 8, "Z", "Titanium", loc=(sx * x, y, 0)))
        c.append(L.cyl("antenna", 0.0018, 0.018, 6, "Y", "Titanium", loc=(sx * 0.014, -0.086, 0.008)))
        c.append(L.cyl("antbase", 0.0036, 0.005, 6, "Y", "Gunmetal", loc=(sx * 0.014, -0.0785, 0.008)))
    c.append(L.cyl("antenna", 0.0013, 0.026, 6, "Y", "Titanium", loc=(0, -0.090, -0.008)))
    c.append(L.cyl("antbase", 0.0032, 0.005, 6, "Y", "Gunmetal", loc=(0, -0.0785, -0.008)))
    c.append(L.box("bracket", (0.010, 0.034, 0.007), (0, -0.046, 0.0235), (-14, 0, 0), "Gunmetal", 0.0015))
    c.append(L.box("bracketfoot", (0.016, 0.010, 0.010), (0, -0.031, 0.036), (0, 0, 0), "Gunmetal", 0.0015))
    chassis = place(L.join("Chassis", c))

    def bell_tones(ob):
        # run in the bell frame: faces looking at the axis are the dark inside of the bell
        L.mat_faces(ob, "EnamelShadow", lambda p, n: n.x * p.x + n.z * p.z < -0.3 * (p.x * p.x + p.z * p.z) ** 0.5)
        place(ob)
        L.mat_faces(ob, "EnamelLight", lambda p, n: n.z > 0.72)
        return tri_ngons(ob)

    # ---- armour
    # 1: crown drum
    crown = L.lathe("crown", [(0, -0.076), (0.020, -0.076), (0.027, -0.070), (0.027, -0.056), (0.022, -0.052), (0, -0.052)],
                    12, closed=False, axis="Y", mat="Enamel")
    place(crown)
    L.mat_faces(crown, "EnamelLight", lambda p, n: n.z > 0.72)
    L.mat_faces(crown, "EnamelShadow", lambda p, n: n.z < -0.6)
    # 2, 3: the two shoulder halves (upper bell)
    halves = [bell_tones(L.lathe("shoulder", UP_OUT + UP_IN, 10, a0, a1, axis="Y", mat="Enamel", bev=0.0012))
              for a0, a1 in ((3.0, 177.0), (183.0, 357.0))]
    # 4..8: five skirt staves; the 84 degree gap between the first and the last is the cut-out
    staves = [bell_tones(L.lathe("stave", SK_OUT + SK_IN, 5, NA + step * i + 1.6, NA + step * (i + 1) - 1.6,
                                 axis="Y", mat="Enamel", bev=0.0012)) for i in range(n_st)]

    tri_ngons(chassis)
    tri_ngons(crown)
    mz = Matrix.Rotation(radians(TILT), 4, "X") @ Vector((0, 0.068, 0)) + Vector(OFF)
    return F.fleet("F15_Bell", 0.18, chassis, [crown] + halves + staves, [], [tuple(mz)],
                   "钟罩机 首现15。罩口朝前下 25 度，口内玫红发射器；Armor 1 冠，Armor 2/3 上罩两半，"
                   "Armor 4-8 五片裙甲，裙缘底部缺一段 (约 80 度) 即断面")


# ============================================================================= F16 Gatekeeper
def F16_gatekeeper():
    RS, RSI = 0.240, 0.224          # outer armour sphere: outer / inner radius
    RH = 0.218                      # gunmetal inner hull
    CV, CH = 0.030, 0.042           # half width of the vertical / horizontal channel of the cross
    TH_OPEN, TH_REAR = 43.0, 150.0  # polar angle (from +Y) of the front opening and of the rear cut
    RI, TI = 0.222, 0.010           # iris dome radius and petal thickness
    TH_IRIS = 37.4

    # ---- chassis ------------------------------------------------------------------------------
    hull = [(0, -0.196), (0.0955, -0.196)]
    hull += [(RH * sin(radians(t)), RH * cos(radians(t))) for t in (146, 132, 118, 104, 90, 76, 62, 50, 40)]
    hull += [(0.131, 0.165), (0.127, 0.120), (0.104, 0.104), (0.055, 0.097), (0, 0.095)]
    c = [L.lathe("hull", hull, 24, closed=False, axis="Y", mat="Gunmetal")]
    # iris ring: frame of the front opening, carries the petal hinges
    ring = [(R * sin(radians(t)), R * cos(radians(t))) for R, t in ((0.204, 37.6), (0.230, 39.1), (0.2345, 39.9), (0.2365, 41.8),
                                                                    (0.233, 42.5), (0.212, 42.7))]
    c.append(L.lathe("irisring", ring, 28, axis="Y", mat="Gunmetal"))
    for k in range(8):
        pm = radians(45 * k + 22.5)
        dp = radians(5.0)
        c.append(rod("hinge", sph(0.2335, radians(40.0), pm - dp), sph(0.2335, radians(40.0), pm + dp), 0.0055, 6, "Titanium"))
    # the cross: two raised gunmetal tracks in the channels (they skip the front opening)
    c.append(L.lathe("trackV", [(0.214, -0.021), (0.2245, -0.021), (0.2265, -0.018), (0.2265, 0.018), (0.2245, 0.021), (0.214, 0.021)],
                     24, 44, 316, axis="X", mat="Gunmetal"))
    c.append(L.lathe("trackH", [(0.214, -0.031), (0.2255, -0.031), (0.2275, -0.028), (0.2275, 0.028), (0.2255, 0.031), (0.214, 0.031)],
                     24, 44, 316, axis="Z", mat="Gunmetal"))

    def piston(pa, pb, r):
        """Hydraulic strut from pa (iris end) to pb (clamp end)."""
        pa, pb = Vector(pa), Vector(pb)
        d = pb - pa
        out = [rod("prod", pa, pb, r * 0.62, 10, "Titanium"),
               rod("psleeve", pa + d * 0.44, pb, r, 12, "Titanium"),
               rod("pcollar", pa + d * 0.36, pa + d * 0.46, r * 1.22, 10, "Gunmetal"),
               rod("pband", pa + d * 0.70, pa + d * 0.77, r * 1.14, 10, "Gunmetal"),
               rod("pfoot", pa - d * 0.05, pa + d * 0.07, r * 1.0, 8, "Gunmetal")]
        return out

    RP = 0.234
    for sz in (-1, 1):                                         # top / bottom pistons in the vertical channel
        c += piston((0, RP * cos(radians(46)), sz * RP * sin(radians(46))),
                    (0, RP * cos(radians(67)), sz * RP * sin(radians(67))), 0.017)
    for sx in (-1, 1):                                         # left / right pistons in the horizontal channel
        c += piston((sx * RP * sin(radians(46)), RP * cos(radians(46)), 0),
                    (sx * RP * sin(radians(67)), RP * cos(radians(67)), 0), 0.022)
    for sz in (-1, 1):                                         # short rear struts
        c.append(rod("rstrut", (0, RP * cos(radians(112)), sz * RP * sin(radians(112))),
                     (0, RP * cos(radians(140)), sz * RP * sin(radians(140))), 0.012, 8, "Titanium"))
    for sx in (-1, 1):
        c.append(rod("rstrut", (sx * RP * sin(radians(112)), RP * cos(radians(112)), 0),
                     (sx * RP * sin(radians(140)), RP * cos(radians(140)), 0), 0.016, 8, "Titanium"))

    # orange clamps at 76 degrees from the front on each arm of the cross: two lugs gripping the shell edges,
    # a spine joining them on the rear side (C shape, open towards the front where the piston enters) and a lock block
    def clamp(axis, lug, spine, lock, r1, w_in, w_out):
        out = []
        for s in (-1, 1):
            out.append(L.lathe("lug", [(0.236, s * w_in), (r1, s * w_in), (r1, s * w_out), (0.236, s * w_out)],
                               3, lug[0], lug[1], axis=axis, mat="HF_Orange", bev=0.003))
        out.append(L.lathe("spine", [(0.238, -w_out), (r1 + 0.003, -w_out), (r1 + 0.003, w_out), (0.238, w_out)],
                           2, spine[0], spine[1], axis=axis, mat="HF_Orange", bev=0.003))
        out.append(L.lathe("lock", [(0.222, -w_in), (r1 - 0.008, -w_in), (r1 - 0.008, w_in), (0.222, w_in)],
                           3, lock[0], lock[1], axis=axis, mat="Gunmetal", bev=0.003))
        return out

    top = clamp("X", (271, 297), (263, 274), (274, 292), 0.256, 0.021, 0.050)      # axis X: 270 = up, 360 = front
    right = clamp("Z", (63, 89), (86, 97), (68, 86), 0.258, 0.031, 0.068)          # axis Z: 90 = +X, 0 = front
    c += top + [L.mirror(o, axis="Z") for o in top]
    c += right + [L.mirror(o, axis="X") for o in right]
    # rear engine block
    c.append(L.lathe("engine", [(0, -0.190), (0.092, -0.190), (0.092, -0.202), (0.072, -0.206), (0.064, -0.228),
                                (0.052, -0.238), (0.040, -0.238), (0.040, -0.214), (0, -0.214)],
                     16, closed=False, axis="Y", mat="Gunmetal"))
    c.append(L.lathe("enginering", [(0.066, -0.214), (0.076, -0.214), (0.076, -0.206), (0.066, -0.206)], 16, axis="Y", mat="Titanium"))
    # core socket in the middle of the cavity
    c.append(L.cyl("stalk", 0.010, 0.070, 8, "Y", "Gunmetal", loc=(0, 0.130, 0)))
    c.append(L.lathe("cup", [(0.013, 0.158), (0.028, 0.158), (0.028, 0.168), (0.021, 0.172), (0.013, 0.166)], 10, axis="Y", mat="Titanium"))
    for k in range(12):                                        # fan ribs on the cavity floor
        a = radians(30 * k + 15)
        c.append(rod("frib", (0.034 * cos(a), 0.0995, 0.034 * sin(a)), (0.120 * cos(a), 0.118, 0.120 * sin(a)), 0.004, 4, "Titanium"))
    chassis = L.join("Chassis", c)

    # ---- outer armour: four quarter shells, each made of five ceramic panels --------------------
    def panel(th0, th1, nth, f0, f1, nps, r_out):
        outer, inner = [], []
        for i in range(nth + 1):
            th = radians(th0 + (th1 - th0) * i / nth)
            rho = RS * sin(th)
            pa, pb = asin(CH / rho), acos(CV / rho)
            fo, fi = [], []
            for j in range(nps + 1):
                ps = pa + (pb - pa) * (f0 + (f1 - f0) * j / nps)
                fo.append(sph(r_out, th, ps))
                fi.append(sph(RSI, th, ps))
            outer.append(fo)
            inner.append(fi)
        return grid_solid("panel", outer, inner, "Ceramic", 0.003)

    def quarter():
        p = [panel(TH_OPEN, 63.0, 2, 0.00, 0.555, 4, RS + 0.005),      # raised inner tier
             panel(TH_OPEN, 63.0, 2, 0.585, 1.00, 3, RS + 0.005),
             panel(64.4, 99.0, 4, 0.00, 0.42, 3, RS),                  # big limb panels
             panel(64.4, 99.0, 4, 0.445, 1.00, 4, RS),
             panel(100.4, TH_REAR, 5, 0.00, 1.00, 7, RS)]              # rear panel
        return L.join("shell", p)

    q1 = quarter()                                               # +X +Z
    q2 = L.mirror(q1, "shell2", "X")                             # -X +Z
    q3 = L.mirror(q1, "shell3", "Z")                             # +X -Z
    q4 = L.mirror(q2, "shell4", "Z")                             # -X -Z
    shells = [q2, q1, q4, q3]                                    # Armor 1..4 = upper -X, upper +X, lower -X, lower +X

    # ---- iris: eight plum petals, closed. Hinge pivot on the iris ring ---------------------------
    def slit_gap(ps_deg, rho):
        """Half width of the seam beside a petal edge; the vertical seam widens into the centre slit."""
        if abs((ps_deg % 180.0) - 90.0) > 1e-3:
            return 0.0004                                         # the chamfers make the visible seam, no light leaks
        t = min(1.0, max(0.0, (rho - 0.026) / 0.016))
        return 0.0046 + (0.0004 - 0.0046) * t

    petals = []
    for k in range(8):
        a_d, b_d = 45.0 * k, 45.0 * (k + 1)
        th_tip = 2.4 if k in (1, 2, 5, 6) else 1.4               # the four petals beside the slit stop a little earlier
        outer, inner = [], []
        for th_d, R in ((th_tip, RI), (6.0, RI), (10.5, RI), (16.5, RI), (23.4, RI), (24.0, RI - 0.005), (30.6, RI - 0.005),
                        (TH_IRIS, RI - 0.005)):
            th = radians(th_d)
            rho = RI * sin(th)
            a = radians(a_d) + asin(slit_gap(a_d, rho) / rho)
            b = radians(b_d) - asin(slit_gap(b_d, rho) / rho)
            outer.append([sph(R, th, a + (b - a) * j / 3) for j in range(4)])
            inner.append([sph(R - TI, th, a + (b - a) * j / 3) for j in range(4)])
        p = grid_solid("Iris %d" % (k + 1), outer, inner, "Enamel", 0.0016)
        L.mat_faces(p, "EnamelShadow", lambda c_, n: n.dot(c_) < 0)
        L.set_origin(p, sph(RI - 0.005 - TI / 2, radians(TH_IRIS), radians(a_d + 22.5)))
        petals.append(p)

    # ---- emitter ring: eight equal positions on an arc above the core, seven lit, one empty -------
    ZE, EMPTY = 0.047, 2                                         # position index 2 (third from the -X end) is the empty one
    e = [L.lathe("ecarrier", [(0.150, ZE - 0.013), (0.165, ZE - 0.013), (0.165, ZE + 0.013), (0.150, ZE + 0.013)],
                 8, -42, 42, axis="Z", mat="Gunmetal", bev=0.002)]
    for k in range(8):
        phi = (k - 3.5) * 10.5
        col = L.lathe("ecollar", [(0.0098, 0.0), (0.0140, 0.0), (0.0140, 0.014), (0.0098, 0.014)], 8, axis="Y", mat="Titanium")
        L.xf(col, loc=(0, 0.163, ZE))
        L.xf(col, rot=(0, 0, -phi))
        e.append(col)
        if k != EMPTY:
            lens = L.cyl("elens", 0.0108, 0.004, 8, "Y", "Rose", loc=(0, 0.1735, ZE))
            L.xf(lens, rot=(0, 0, -phi))
            e.append(lens)
    emitter = L.join("EmitterRing", e)
    L.set_origin(emitter, (0, 0.158, ZE))

    # ---- fan ports: five thin horizontal slots on an arc below the core --------------------------
    ZF = -0.047
    f = [L.lathe("fcarrier", [(0.150, ZF - 0.011), (0.164, ZF - 0.011), (0.164, ZF + 0.011), (0.150, ZF + 0.011)],
                 8, -42, 42, axis="Z", mat="Gunmetal", bev=0.002)]
    for k in range(5):
        phi = (k - 2) * 17.0
        port = [L.box("fhouse", (0.041, 0.012, 0.017), (0, 0.168, ZF), mat="Gunmetal", bev=0.002),
                L.box("fslot", (0.033, 0.003, 0.0056), (0, 0.1745, ZF), mat="Rose"),
                L.box("flip", (0.037, 0.005, 0.0022), (0, 0.1745, ZF + 0.0048), mat="Titanium"),
                L.box("flip", (0.037, 0.005, 0.0022), (0, 0.1745, ZF - 0.0048), mat="Titanium")]
        for o in port:
            L.xf(o, rot=(0, 0, -phi))
        f += port
    fan = L.join("FanPorts", f)
    L.set_origin(fan, (0, 0.158, ZF))

    # ---- glow core ------------------------------------------------------------------------------
    core = L.ico("GlowCore", 0.020, 2, "Rose", loc=(0, 0.180, 0))
    L.set_origin(core, (0, 0.180, 0))

    for o in [chassis] + shells + petals + [emitter, fan, core]:
        tri_ngons(o)
    return F.fleet("F16_Gatekeeper", 0.48, chassis, shells, petals + [emitter, fan, core], [(0, 0.226, 0)],
                   "守门者 BOSS 首现16。Armor 1-4 骨白四分外壳 (上-X / 上+X / 下-X / 下+X)，十字槽、活塞与橙色卡箍在 Chassis；"
                   "Iris 1-8 虹膜瓣 (轴在外缘虹膜环上，闭合时留中缝)；EmitterRing 珠环八位七发一空 (自 -X 端数第 3 位为空)；"
                   "FanPorts 扇面五路薄缝；GlowCore 发光芯")


def gatekeeper_open_sheets(root):
    """The emitter ring and fan ports hide behind the closed iris: render the boss with the petals removed,
    plus a sheet of the inner parts alone. (L.render() rewrites hide_render from the root's member list,
    so the petals are detached from the root while rendering instead of being flagged hidden.)"""
    kids = {o["part"]: o for o in root.children}
    petals = [o for n, o in kids.items() if n.startswith("Iris ")]
    for p in petals:
        p.parent = None
    L.turnaround(root, "F16_Gatekeeper_open", views=((0.01, 2), (28, 16), (90, 4), (152, 26)))
    for p in petals:
        p.parent = root
    inner = [kids["EmitterRing"], kids["FanPorts"], kids["GlowCore"]]
    files = [L.render(inner, "F16_Gatekeeper_parts__0", (0.01, 2), res=(960, 720)),
             L.render(inner, "F16_Gatekeeper_parts__1", (30, 20), res=(960, 720)),
             L.render(petals, "F16_Gatekeeper_parts__2", (0.01, 2), res=(960, 720)),
             L.render(petals, "F16_Gatekeeper_parts__3", (150, 20), res=(960, 720))]
    L.sheet("F16_Gatekeeper_parts", files, 2)


def build_all():
    return [F14_lancer(), F15_bell(), F16_gatekeeper()]


if __name__ == "__main__":
    L.reset()
    roots = build_all()
    if "norender" not in sys.argv:
        L.studio()
        for r in roots:
            F.preview(r)
            if r.name == "F16_Gatekeeper":
                gatekeeper_open_sheets(r)
    L.layout(roots, gap=0.08)
    L.save("HF_Fleet_D.blend")
