"""Fleet group C (art bible pages 11-12): F10 Spindle, F11 Comet, F12 Battleship, F13 Carrier.

F10 纺锤机   细腰竖轴 + 赤道环盘，环盘 8 等分：7 个玫红发射口 + 1 个暗缺口。判定直径 18 cm。
F11 彗星冲撞机 厚重撞角 + 两片后掠翼与立尾，撞角侧面一道斜玫红缝。判定直径 18 cm。
F12 战列舰   平直炮梁正面 7 个竖直炮口，两端肩甲分件。判定直径 26 cm。
F13 蜂群母舰  两个前开口机库舱 + 中央舰桥与桅杆。判定直径 36 cm。
Run:  blender -b --python build_fleet_C.py [-- norender] [only=F10,F12]
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from math import sin, cos, radians
import bmesh
from mathutils import Vector
import hf_lib as L
import hf_fleet as F


# ----------------------------------------------------------------------------- local helpers
def lerp(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(len(a)))


def tone(ob, light=0.6, shadow=-0.6):
    """EnamelLight on up-facing faces, EnamelShadow on down-facing ones (None = skip)."""
    if light is not None:
        L.mat_faces(ob, "EnamelLight", lambda p, n: n.z > light)
    if shadow is not None:
        L.mat_faces(ob, "EnamelShadow", lambda p, n: n.z < shadow)
    return ob


def slab(name, quad, lo, hi, mat, n=None):
    """Thin solid on a slanted face: `quad` (4 points on the face) pushed from lo to hi along n."""
    q = [Vector(p) for p in quad]
    n = Vector(n) if n is not None else (q[1] - q[0]).cross(q[3] - q[0])
    n.normalize()
    return L.loft(name, [[tuple(p + n * lo) for p in q], [tuple(p + n * hi) for p in q]], mat)


def wall_sec(po, pi, yf, yb):
    """Cross-section of a tube wall at one corner of an (x, z) outline: front edge follows yf(z),
    the back edge is at yb (a depth, or a function of z like yf)."""
    fb = yb if callable(yb) else (lambda z: yb)
    return [(po[0], yf(po[1]), po[1]), (po[0], fb(po[1]), po[1]), (pi[0], fb(pi[1]), pi[1]), (pi[0], yf(pi[1]), pi[1])]


def shell(name, outer, inner, idx, yf, yb, mat, trim=0.0):
    """Open piece of a tube wall running over the outline corners `idx` (closed solid)."""
    secs = []
    for j, k in enumerate(idx):
        po, pi = outer[k], inner[k]
        if trim and j in (0, len(idx) - 1):
            k2 = idx[1] if j == 0 else idx[-2]
            t = trim / (Vector(outer[k2]) - Vector(po)).length
            po, pi = lerp(po, outer[k2], t), lerp(pi, inner[k2], t)
        secs.append(wall_sec(po, pi, yf, yb))
    return L.loft(name, secs, mat)


def tube(name, outer, inner, yf, yb, mat):
    """Whole tube wall between two (x, z) outlines, open at both ends of the bore."""
    bm = bmesh.new()
    rings = [[bm.verts.new(p) for p in wall_sec(po, pi, yf, yb)] for po, pi in zip(outer, inner)]
    for a, b in zip(rings, rings[1:] + rings[:1]):
        for i in range(4):
            bm.faces.new([a[i], a[(i + 1) % 4], b[(i + 1) % 4], b[i]])
    return L._obj(name, bm, mat)


def dome(name, r, h, back, mat, segs=8, a0=0.0, loc=None):
    """Low lens bulging towards +Y (emitter / eye glass)."""
    prof = [(0, h), (r * 0.6, h * 0.78), (r, 0), (r, -back), (0, -back)]
    return L.lathe(name, prof, segs, a0=a0, a1=a0 + 360.0, mat=mat, closed=False, axis="Y", loc=loc)


# ----------------------------------------------------------------------------- F10 Spindle
def F10_spindle():
    # ---- chassis: axle, two faceted gunmetal bulbs, waist ribs that flare onto the clamp plates
    up = [L.lathe("core", [(0, 0.097), (0.0095, 0.097), (0.0295, 0.064), (0.018, 0.034), (0, 0.034)], 8,
                  mat="Gunmetal", closed=False)]
    rib = L.prism("rib", [(0.006, 0.033), (0.0215, 0.033), (0.0342, 0.064), (0.013, 0.0965), (0.006, 0.0965)],
                  0.006, "X", "Gunmetal")
    up += L.radial(rib, 4)
    w1 = L.prism("flare", [(0.006, 0.009), (0.037, 0.009), (0.017, 0.016), (0.006, 0.016)], 0.004, "X", "Gunmetal")
    w2 = L.prism("neck", [(0.006, 0.016), (0.017, 0.016), (0.0125, 0.034), (0.006, 0.034)], 0.004, "X", "Gunmetal")
    up += L.radial(w1, 8) + L.radial(w2, 8)
    up.append(L.lathe("clamp", [(0.010, 0.0065), (0.039, 0.0065), (0.035, 0.0095), (0.010, 0.0095)], 16, mat="Titanium"))
    up.append(L.cyl("flange", 0.0135, 0.005, 8, "Z", "Titanium", loc=(0, 0, 0.0985)))
    up.append(L.cyl("collar", 0.0095, 0.006, 8, "Z", "Gunmetal", r2=0.0072, loc=(0, 0, 0.104)))
    up.append(L.lathe("spike", [(0, 0.121), (0.0062, 0.1065), (0, 0.1065)], 6, mat="Titanium", closed=False))
    top = L.join("top", up)
    bot = L.mirror(top, "bot", "Z")
    axle = L.cyl("axle", 0.011, 0.080, 8, "Z", "Gunmetal")
    chassis = L.join("Chassis", [axle, top, bot])

    # ---- armour: four quarter shells on each bulb, the gunmetal ribs show in the gaps
    prof = [(0.0125, 0.095), (0.033, 0.064), (0.0215, 0.035), (0.015, 0.035), (0.026, 0.064), (0.007, 0.095)]
    shells = []
    for k in range(4):
        s = L.lathe("shell", prof, 2, a0=8 + 90 * k, a1=82 + 90 * k, mat="Enamel")
        L.bevel(s, 0.0012, 1, 50)
        shells.append(s)
    shells += [L.mirror(s, "shell_low", "Z") for s in shells]
    for s in shells:
        tone(s, 0.3, -0.3)

    # ---- disc: spins about Z. Eight rim positions 45 degrees apart: 1..7 carry an emitter,
    #      position 0 (straight ahead, +Y) is the dark notch = the exit of the bead ring.
    d = [L.lathe("carrier", [(0.054, -0.0045), (0.094, -0.007), (0.094, 0.007), (0.054, 0.0045)], 21,
                 a0=22.5, a1=337.5, mat="Gunmetal")]
    d.append(L.lathe("gapweb", [(0.054, -0.003), (0.083, -0.003), (0.083, 0.003), (0.054, 0.003)], 3,
                     a0=-22.5, a1=22.5, mat="Gunmetal"))
    plate_prof = [(0.058, -0.006), (0.088, -0.0115), (0.098, -0.0095), (0.098, 0.0095), (0.088, 0.0115), (0.058, 0.006)]
    r_face = 0.098 * cos(radians(41 / 6))
    muzzles = []
    for k in range(1, 8):
        a = 45.0 * k
        pl = L.lathe("plate", plate_prof, 3, a0=a - 20.5, a1=a + 20.5, mat="Enamel")
        tone(pl, 0.5, -0.5)
        L.bevel(pl, 0.0012, 1, 50)
        d.append(pl)
        d.append(L.cyl("socket", 0.0100, 0.008, 10, "Y", "Gunmetal", loc=(0, r_face + 0.001, 0), rot=(0, 0, 0)))
        L.xf(d[-1], rot=(0, 0, -a))
        d.append(dome("lens", 0.0076, 0.0045, 0.003, "Rose", 8, loc=(0, r_face + 0.005, 0)))
        L.xf(d[-1], rot=(0, 0, -a))
        muzzles.append((0.108 * sin(radians(a)), 0.108 * cos(radians(a)), 0.0))
    for s in (-1, 1):                                  # titanium gate posts either side of the notch
        d.append(L.box("post", (0.005, 0.014, 0.025), (0, 0.091, 0), mat="Titanium", bev=0.001))
        L.xf(d[-1], rot=(0, 0, s * 22.5))
    for k in range(8):
        d.append(L.box("spoke", (0.008, 0.038, 0.005), (0, 0.038, 0), mat="Gunmetal"))
        L.xf(d[-1], rot=(0, 0, 22.5 + 45 * k))
    d.append(L.lathe("hub", [(0.0155, -0.0045), (0.026, -0.0045), (0.026, 0.0045), (0.0155, 0.0045)], 16, mat="Titanium"))
    disc = L.join("Disc", d)

    return F.fleet("F10_Spindle", 0.18, chassis, shells, [disc], muzzles,
                   "纺锤机 首现10。Disc 绕 Z 轴自转；环盘 8 等分，7 个玫红发射口 (Muzzle 1-7)，正前方 (+Y) 的暗缺口为出口")


# ----------------------------------------------------------------------------- F11 Comet
def F11_comet():
    TIP, BARB, HWB = 0.130, 0.014, 0.046               # ram tip, depth of the barbs, half width there
    REAR = -0.004                                      # rear end of the ram plates

    def k(y):
        return (TIP - y) / (TIP - BARB)

    def hw(y):                                         # half width of the arrowhead at depth y
        return HWB * k(y)

    def ze(y):                                         # height of the leading edge: the nose dips
        return -0.016 + 0.012 * k(y)

    def blade(y, w, b, t, r):
        z = ze(y)
        return [(-r, y, z - b - t), (r, y, z - b - t), (w, y, z - b), (w, y, z + b),
                (r, y, z + b + t), (-r, y, z + b + t), (-w, y, z + b), (-w, y, z - b)]

    # ---- chassis: titanium ram blade (the leading edge between the two ram plates), fuselage, engine
    c = [L.loft("blade", [blade(TIP, 0.0012, 0.0012, 0.0008, 0.0006), blade(TIP - 0.024, hw(TIP - 0.024), 0.0042, 0.002, 0.004),
                          blade(BARB, HWB, 0.0055, 0.004, 0.026), blade(REAR + 0.002, 0.038, 0.0055, 0.004, 0.026)], "Titanium")]

    def edge(y, dz=0.0):
        return Vector((hw(y), y, ze(y) + dz))

    n = Vector((TIP - BARB, HWB, 0))                   # the single slanted slit on the starboard edge
    c.append(slab("bezel", [edge(0.099, -0.0022), edge(0.046, -0.0048), edge(0.046, 0.0048), edge(0.099, 0.0022)],
                  -0.003, 0.0008, "Gunmetal", n))
    c.append(slab("slit", [edge(0.095, -0.0009), edge(0.050, -0.0036), edge(0.050, 0.0036), edge(0.095, 0.0009)],
                  -0.003, 0.0020, "Rose", n))
    c.append(L.loft("fuselage", [L.rsec(0.016, 0.060, 0.032, 0, -0.002, 0.007), L.rsec(-0.064, 0.064, 0.034, 0, -0.002, 0.007),
                                 L.rsec(-0.100, 0.046, 0.026, 0, 0.000, 0.006)], "Gunmetal"))
    c.append(L.box("engine", (0.044, 0.046, 0.018), (0, -0.070, 0.021), mat="Gunmetal", bev=0.004))
    for y in (-0.054, -0.064, -0.074, -0.084):
        c.append(L.box("vent", (0.034, 0.004, 0.003), (0, y, 0.0305), mat="Titanium"))
    c.append(L.box("keel", (0.014, 0.090, 0.010), (0, -0.040, -0.022), mat="Titanium", bev=0.002))
    for sx in (-1, 1):
        c.append(L.box("intake", (0.010, 0.030, 0.012), (sx * 0.030, -0.062, 0.017), mat="Gunmetal", bev=0.002))
        c.append(L.cyl("nozzle", 0.014, 0.020, 10, "Y", "Titanium", r2=0.011, loc=(sx * 0.015, -0.103, -0.001)))
        c.append(L.cyl("throat", 0.010, 0.002, 10, "Y", "Gunmetal", loc=(sx * 0.015, -0.1135, -0.001)))
    chassis = L.join("Chassis", c)

    # ---- armour 1, 2: the ram. Upper plate (with a raised spine plate) is the polished bright part
    def upper(y, w, z0, lip, zt, r):
        return [(-w, y, z0), (w, y, z0), (w, y, z0 + lip), (r, y, zt), (-r, y, zt), (-w, y, z0 + lip)]

    UP = [(TIP - 0.026, 0.0075, -0.0097, 0.0036, -0.0030, 0.0020),
          (BARB, 0.041, 0.0005, 0.0040, 0.0270, 0.0140),
          (REAR, 0.034, 0.0010, 0.0040, 0.0260, 0.0140)]
    ram_up = L.loft("ram_up", [upper(*p) for p in UP], "EnamelLight")
    L.bevel(ram_up, 0.0015, 1, 20)

    def spine(y):                                      # second layer riding on the ridge of the upper plate
        a, b = (UP[0], UP[1]) if y > BARB else (UP[1], UP[2])
        p = lerp(a, b, (y - a[0]) / (b[0] - a[0]))
        w, zl, zt, r = p[1], p[2] + p[3], p[4], p[5]
        return upper(y, r + 0.5 * (w - r), zl + 0.5 * (zt - zl) - 0.001, 0.0036, zt + 0.0032, r * 0.8)

    sp = L.loft("spine", [spine(0.078), spine(BARB), spine(REAR + 0.003)], "EnamelLight")
    L.bevel(sp, 0.0012, 1, 20)
    ram_up = L.join("ram_up", [ram_up, sp])

    def lower(y, w, z1, lip, zb, kw):
        return [(-kw, y, zb), (kw, y, zb), (w, y, z1 - lip), (w, y, z1), (-w, y, z1), (-w, y, z1 - lip)]

    ram_low = L.loft("ram_low", [lower(TIP - 0.026, 0.0075, -0.0162, 0.0036, -0.0235, 0.0020),
                                 lower(BARB, 0.041, -0.0085, 0.0040, -0.0320, 0.0120),
                                 lower(REAR, 0.034, -0.0085, 0.0040, -0.0300, 0.0120)], "Enamel")
    tone(ram_low, None, -0.3)
    L.bevel(ram_low, 0.0015, 1, 20)

    # ---- armour 3: dorsal plate between the ram and the engine block
    dorsal = L.loft("dorsal", [L.rsec(-0.009, 0.050, 0.014, 0, 0.019, 0.004, top=0.7),
                               L.rsec(-0.026, 0.056, 0.020, 0, 0.022, 0.004, top=0.7),
                               L.rsec(-0.044, 0.052, 0.016, 0, 0.020, 0.004, top=0.75)], "Enamel")
    tone(dorsal, None, -0.6)
    L.bevel(dorsal, 0.0012, 1, 20)

    # ---- armour 4, 5: swept wings, blunt leading edge, thin trailing edge, layered root plate
    def wsec(x, yl, yt, zc, t):
        return [(x, yl, zc - 0.5 * t), (x, yl - 0.004, zc + 0.35 * t), (x, yl - 0.38 * (yl - yt), zc + 0.6 * t),
                (x, yt, zc + 0.001), (x, yt, zc - 0.001)]

    W = [wsec(0.026, 0.008, -0.084, -0.004, 0.016), wsec(0.070, -0.024, -0.096, -0.008, 0.011),
         wsec(0.108, -0.086, -0.114, -0.013, 0.005)]
    wing = L.loft("wing", W, "Enamel")
    tone(wing, None, -0.5)
    L.bevel(wing, 0.001, 1, 50)

    def wtop(i, s, u):                                 # point on the rear top face between sections i and i+1
        return lerp(lerp(W[i][2], W[i][3], u), lerp(W[i + 1][2], W[i + 1][3], u), s)

    def wpatch(name, i, s0, s1, u0, u1, h):
        return slab(name, [wtop(i, s0, u0), wtop(i, s0, u1), wtop(i, s1, u1), wtop(i, s1, u0)], -0.001, h, "Enamel")

    parts = [wing, wpatch("root", 0, 0.0, 0.50, 0.0, 0.50, 0.0040), wpatch("panel", 0, 0.60, 0.94, 0.10, 0.84, 0.0020),
             wpatch("tip", 1, 0.10, 0.62, 0.12, 0.80, 0.0018)]
    wing = L.join("wing", parts)
    wings = [L.mirror(wing, "wing_l"), wing]

    # ---- armour 6, 7: upright fins, canted outwards
    fins = []
    for sx in (-1, 1):
        f = L.prism("fin", [(-0.040, 0.0), (-0.094, 0.0), (-0.116, 0.068), (-0.096, 0.068)], 0.008, "X", "Enamel", bev=0.002)
        g = L.prism("finfoot", [(-0.034, 0.0), (-0.096, 0.0), (-0.100, 0.010), (-0.046, 0.010)], 0.013, "X", "Enamel", bev=0.002)
        f = L.join("fin", [f, g])
        L.mat_faces(f, "EnamelShadow", lambda p, n, sx=sx: n.x * sx < -0.5)
        L.xf(f, rot=(0, sx * 20, 0))
        L.xf(f, loc=(sx * 0.068, 0, -0.009))
        fins.append(f)

    return F.fleet("F11_Comet", 0.18, chassis, [ram_up, ram_low, dorsal] + wings + fins, [], [(0, TIP, ze(TIP))],
                   "彗星冲撞机 首现11。Armor 1/2 为上下撞角板（钛合金刃口属于 Chassis），右舷刃口一道斜玫红缝；Armor 4/5 后掠翼，Armor 6/7 立尾")


# ----------------------------------------------------------------------------- F12 Battleship
def F12_battleship():
    XS = [(i - 3) * 0.031 for i in range(7)]           # the seven gun slots
    ZS = -0.010
    # ---- chassis: hull core + the straight gun beam with seven framed slots
    c = [L.box("hull", (0.236, 0.172, 0.0375), (0, -0.004, -0.00625), mat="Gunmetal", bev=0.004)]
    c.append(L.box("beam", (0.234, 0.030, 0.046), (0, 0.070, -0.009), mat="Gunmetal", bev=0.003))
    for z in (0.006, -0.026):
        c.append(L.box("beamrail", (0.230, 0.004, 0.005), (0, 0.0855, z), mat="Titanium"))
    for x in XS:
        c.append(L.frame("house", L.crect(0.023, 0.042, 0.004, x, ZS), L.crect(0.011, 0.030, 0.0025, x, ZS),
                         0.014, "Y", "Gunmetal", off=0.091))
        c.append(L.box("slot", (0.0125, 0.006, 0.0315), (x, 0.092, ZS), mat="Rose"))
    for sx in (-1, 1):
        c.append(L.box("mount", (0.030, 0.110, 0.034), (sx * 0.125, 0.0, -0.004), mat="Gunmetal", bev=0.003))
        for x in (0.040, 0.062, 0.084, 0.106):
            c.append(L.box("rail", (0.006, 0.050, 0.006), (sx * x, -0.062, 0.0145), mat="Titanium", bev=0.001))
    c.append(L.box("crossbar", (0.220, 0.006, 0.008), (0, -0.088, 0.0145), mat="Gunmetal", bev=0.0015))
    c.append(L.box("crossbar", (0.220, 0.005, 0.006), (0, -0.040, 0.0140), mat="Gunmetal", bev=0.001))
    for x in (-0.066, 0.0, 0.066):
        c.append(L.box("engine", (0.046, 0.012, 0.024), (x, -0.094, -0.006), mat="Titanium", bev=0.003))
        c.append(L.box("throat", (0.034, 0.004, 0.014), (x, -0.0995, -0.006), mat="Gunmetal"))
    chassis = L.join("Chassis", c)

    # ---- armour 1-4: deck plates (front pair overhangs the slot frames as a brow)
    decks = []
    for sx in (-1, 1):
        pf = [(0.094, 0.012), (0.094, 0.018), (0.085, 0.027), (0.034, 0.027), (0.034, 0.012)]
        d = L.join("deck_f", [L.prism("deck_f", pf, 0.042, "X", "Enamel", bev=0.002, off=sx * 0.024),
                              L.prism("deck_f", pf, 0.068, "X", "Enamel", bev=0.002, off=sx * 0.082)])
        tone(d, 0.9, None)
        decks.append(d)
    for sx in (-1, 1):
        d = L.prism("deck_m", [(0.031, 0.012), (0.031, 0.030), (-0.020, 0.030), (-0.034, 0.020), (-0.034, 0.012)],
                    0.084, "X", "Enamel", bev=0.002, off=sx * 0.074)
        tone(d, 0.9, None)
        hatch = L.box("hatch", (0.044, 0.030, 0.005), (sx * 0.078, 0.003, 0.0305), mat="Enamel", bev=0.0015)
        decks.append(L.join("deck_m", [d, hatch]))
    # ---- armour 5: low bridge block in the centre channel
    bridge = L.loft("bridge", [L.rsec(0.030, 0.050, 0.010, 0, 0.016, 0.003, top=0.8),
                               L.rsec(0.004, 0.054, 0.030, 0, 0.026, 0.004, top=0.8),
                               L.rsec(-0.036, 0.054, 0.042, 0, 0.032, 0.004, top=0.75),
                               L.rsec(-0.062, 0.046, 0.034, 0, 0.028, 0.004, top=0.75)], "Enamel")
    tone(bridge, 0.8, None)
    L.bevel(bridge, 0.0015, 1, 20)
    # ---- armour 6, 7: shoulder armour at the two ends, clear of the first and last slot
    prof = [(0.100, -0.022), (0.100, 0.016), (0.082, 0.034), (-0.072, 0.034), (-0.094, 0.018), (-0.094, -0.024),
            (-0.078, -0.036), (0.084, -0.036)]

    def ssec(x, k=1.0):
        return [(x, y * k, -0.002 + (z + 0.002) * k) for y, z in prof]

    sh = L.loft("shoulder", [ssec(0.119), ssec(0.164), ssec(0.172, 0.86)], "Enamel")
    tone(sh, 0.8, -0.5)
    L.bevel(sh, 0.0025, 1, 20)
    pad = L.box("pad", (0.026, 0.090, 0.006), (0.140, -0.002, 0.034), mat="Enamel", bev=0.002)
    boss = L.loft("boss", [ssec(0.170, 0.62), ssec(0.1765, 0.55)], "Enamel")
    tone(boss, 0.8, -0.5)
    L.bevel(boss, 0.0015, 1, 20)
    port = L.box("port", (0.024, 0.004, 0.016), (0.145, 0.0995, -0.003), mat="Gunmetal", bev=0.0015)
    sh = L.join("shoulder", [sh, pad, boss, port])
    shoulders = [L.mirror(sh, "shoulder_l"), sh]
    # ---- armour 8: belly plate
    belly = L.box("belly", (0.200, 0.130, 0.012), (0, -0.012, -0.0295), mat="EnamelShadow", bev=0.004)

    return F.fleet("F12_Battleship", 0.26, chassis, decks + [bridge] + shoulders + [belly], [],
                   [(x, 0.099, ZS) for x in XS],
                   "战列舰 首现12。炮梁与 7 个竖直炮口 (Muzzle 1-7) 属于 Chassis；Armor 6/7 为两端肩甲，可独立碎裂，不遮挡首尾炮口")


# ----------------------------------------------------------------------------- F13 Carrier
def F13_carrier():
    CX, CZ, PW, PH, CH = 0.155, -0.030, 0.140, 0.170, 0.038

    def octo(s):                                       # pod outline shrunk by s (x, z)
        return L.crect(PW - 2 * s, PH - 2 * s, CH - 0.586 * s, CX, CZ)

    def yf(z):                                         # bay mouth plane: top lip further forward = opens forward-down
        return 0.115 + 0.25 * (z - CZ)

    YB = -0.105
    # ---- chassis, +X half: hangar liner (hollow), floor with launch rails, rear cap, strut to the bridge
    s = [tube("liner", octo(0.006), octo(0.015), lambda z: yf(z) - 0.005, -0.100, "Gunmetal")]
    s.append(L.prism("back", octo(0.008), 0.010, "Y", "Gunmetal", off=-0.096))
    s.append(L.loft("cap", [[(x, -0.100, z) for x, z in octo(0.004)],
                            [(x, -0.138, z) for x, z in L.crect(0.085, 0.105, 0.024, CX, CZ)]], "Gunmetal"))
    s.append(L.frame("nozzle", L.crect(0.070, 0.088, 0.020, CX, CZ), L.crect(0.050, 0.066, 0.014, CX, CZ),
                     0.008, "Y", "Titanium", off=-0.140))
    s.append(L.box("floor", (0.088, 0.180, 0.006), (CX, -0.008, -0.088), mat="Gunmetal"))
    for dx in (-0.022, 0.022):
        s.append(L.box("rail", (0.006, 0.170, 0.005), (CX + dx, -0.008, -0.083), mat="Titanium"))
    for y in (0.060, 0.020, -0.020, -0.060):
        s.append(L.box("tie", (0.056, 0.006, 0.003), (CX, y, -0.0842), mat="Titanium"))
    for y in (0.035, -0.035):
        s.append(L.frame("rib", octo(0.0145), octo(0.021), 0.006, "Y", "Gunmetal", off=y))
    s.append(L.frame("door", L.crect(0.064, 0.080, 0.016, CX, CZ + 0.008), L.crect(0.048, 0.064, 0.010, CX, CZ + 0.008),
                     0.004, "Y", "Titanium", off=-0.090))
    s.append(L.loft("strut", [[(0.040, -0.035, 0.026), (0.040, 0.060, 0.026), (0.040, 0.060, 0.046), (0.040, -0.035, 0.046)],
                              [(0.105, -0.035, 0.026), (0.105, 0.060, 0.026), (0.124, 0.060, 0.046), (0.124, -0.035, 0.046)]],
                    "Gunmetal"))
    for y in (0.035, -0.035):
        s.append(L.box("brace", (0.084, 0.014, 0.016), (0.060, y, -0.016), (0, 38, 0), "Gunmetal", 0.002))
    s.append(L.box("cheek", (0.028, 0.024, 0.022), (0.063, 0.068, 0.040), mat="Gunmetal", bev=0.003))
    s.append(L.box("cheekslit", (0.016, 0.003, 0.005), (0.063, 0.0795, 0.040), mat="Rose"))
    right = L.join("right", s)
    left = L.mirror(right, "left")
    # ---- chassis, centre: core, face block with the eye, keel, mast tower
    c = [L.box("core", (0.090, 0.150, 0.056), (0, 0.005, 0.034), mat="Gunmetal", bev=0.006)]
    c.append(L.box("face", (0.070, 0.024, 0.052), (0, 0.082, 0.031), mat="Gunmetal", bev=0.004))
    c.append(L.lathe("bezel", [(0.014, 0), (0.0215, 0), (0.0215, 0.009), (0.014, 0.009)], 8, a0=22.5, a1=382.5,
                     mat="Titanium", axis="Y", loc=(0, 0.094, 0.031)))
    c.append(dome("eye", 0.0135, 0.006, 0.003, "Rose", 8, a0=22.5, loc=(0, 0.098, 0.031)))
    c.append(L.box("keel", (0.034, 0.110, 0.012), (0, 0.0, 0.003), mat="Gunmetal", bev=0.003))
    c.append(L.box("stern", (0.060, 0.012, 0.034), (0, -0.074, 0.034), mat="Titanium", bev=0.003))
    c.append(L.box("tower", (0.040, 0.044, 0.030), (0, -0.047, 0.074), mat="Gunmetal", bev=0.004))
    c.append(L.box("tier", (0.024, 0.024, 0.010), (0, -0.047, 0.093), mat="Titanium", bev=0.002))
    c.append(L.cyl("mastfoot", 0.006, 0.008, 8, "Z", "Gunmetal", loc=(0, -0.047, 0.102)))
    c.append(L.cyl("mast", 0.0022, 0.042, 6, "Z", "Titanium", loc=(0, -0.047, 0.125)))
    for sx in (-1, 1):
        c.append(L.cyl("aerial", 0.0018, 0.026, 6, "Z", "Titanium", loc=(sx * 0.009, -0.047, 0.111)))
    chassis = L.join("Chassis", c + [right, left])

    # ---- armour 1-4: pod shells. Corner order of octo(): 0 inner-bottom, 1 outer-bottom, 2/3 outer wall,
    #      4 outer-top, 5 inner-top, 6/7 inner wall (left bare: gunmetal liner)
    O0, O1 = octo(0), octo(0.010)

    def pod_shell(name, idx):                          # wall piece + raised collars round the mouth and the stern
        parts = [shell(name, O0, O1, idx, yf, YB, "Enamel", 0.003)]
        L.bevel(parts[0], 0.003, 1, 25)
        parts.append(shell("lip", octo(-0.004), octo(0.004), idx, lambda z: yf(z) - 0.006, lambda z: yf(z) - 0.026,
                           "Enamel", 0.003))
        parts.append(shell("band", octo(-0.003), octo(0.004), idx, lambda z: -0.084, -0.106, "Enamel", 0.003))
        for q in parts[1:]:
            L.bevel(q, 0.002, 1, 25)
        return parts

    tp = L.box("toppanel", (0.050, 0.110, 0.006), (CX, -0.005, CZ + PH / 2), mat="Enamel", bev=0.002)
    top = L.join("pod_top", pod_shell("pod_top", [3, 4, 5, 6]) + [tp])
    tone(top, 0.8, None)
    sp = L.box("sidepanel", (0.006, 0.110, 0.060), (CX + PW / 2, -0.005, CZ), mat="Enamel", bev=0.002)
    low = L.join("pod_low", pod_shell("pod_low", [7, 0, 1, 2, 3]) + [sp])
    tone(low, None, -0.6)
    pods = [L.mirror(top, "pod_top_l"), top, L.mirror(low, "pod_low_l"), low]
    # ---- armour 5: bridge hood   6, 7: shoulder covers   8: face plate around the eye
    hood = L.loft("hood", [L.rsec(0.086, 0.082, 0.018, 0, 0.067, 0.005, top=0.8),
                           L.rsec(0.030, 0.092, 0.026, 0, 0.073, 0.007, top=0.72),
                           L.rsec(-0.022, 0.090, 0.026, 0, 0.073, 0.007, top=0.72)], "Enamel")
    tone(hood, 0.8, None)
    L.bevel(hood, 0.002, 1, 20)
    cover = L.loft("cover", [[(0.049, -0.056, 0.018), (0.049, 0.066, 0.018), (0.049, 0.066, 0.070), (0.049, -0.056, 0.070)],
                             [(0.080, -0.050, 0.018), (0.080, 0.060, 0.018), (0.113, 0.060, 0.052), (0.113, -0.050, 0.052)]],
                   "Enamel")
    tone(cover, 0.8, -0.6)
    L.bevel(cover, 0.004, 1, 20)
    covers = [L.mirror(cover, "cover_l"), cover]
    face = L.frame("faceplate", L.crect(0.082, 0.064, 0.018, 0, 0.031), L.crect(0.048, 0.048, 0.014, 0, 0.031),
                   0.012, "Y", "Enamel", bev=0.002, off=0.095)

    return F.fleet("F13_Carrier", 0.36, chassis, pods + [hood] + covers + [face], [],
                   [(-CX, yf(CZ), CZ), (CX, yf(CZ), CZ)],
                   "蜂群母舰 首现13。两侧机库舱前开口略朝下，Muzzle 1/2 = 左右舱口（Follower 出生点）；Armor 1-4 舱壳，Armor 5 舰桥顶盖，Armor 8 独眼面板")


BUILDERS = [("F10", F10_spindle), ("F11", F11_comet), ("F12", F12_battleship), ("F13", F13_carrier)]


def build_all(only=None):
    return [fn() for key, fn in BUILDERS if not only or key in only]


if __name__ == "__main__":
    L.reset()
    only = None
    for a in sys.argv:
        if a.startswith("only="):
            only = a[5:].split(",")
    roots = build_all(only)
    if "norender" not in sys.argv:
        L.studio()
        for r in roots:
            F.preview(r)
    L.layout(roots, gap=0.08)
    if not only:                                       # partial debug runs leave the .blend and manifest alone
        L.save("HF_Fleet_C.blend")
