"""P01 Kestrel + P02 core (art bible page 07).

Origin = centre of the 4 cm hit core (the runtime hit origin). Length 0.24, span 0.15.
Parts: Spine_L / Spine_R (bone ceramic), Cowl_L / Cowl_R (orange engine cowls with nozzle),
Frame (graphite skeleton + core yoke), Core, F0-F4 (finger-driven vanes, pivot = hinge),
nodes Engine, Engine_L, Engine_R, Muzzle, Dock.
Run:  blender -b --python build_player.py [-- norender]
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hf_lib as L

ENG_X, ENG_Z, ENG_R = 0.031, -0.004, 0.0275     # nacelle centre offset and radius
ENG_Y0, ENG_LEN = -0.155, 0.088                 # nacelle rear end and length
CORE_R = 0.02
MUZZLE_Y = 0.10                                  # HandFleetRun.GunMuzzle

#        y       cx     cz     w      h
SPINE = [(-0.106, 0.047, 0.006, 0.013, 0.016),
         (-0.094, 0.049, 0.005, 0.022, 0.029),
         (-0.064, 0.056, 0.006, 0.026, 0.027),
         (-0.030, 0.0625, 0.008, 0.026, 0.020),
         (0.010, 0.0615, 0.007, 0.022, 0.015),
         (0.050, 0.052, 0.004, 0.015, 0.011),
         (0.076, 0.044, 0.002, 0.010, 0.008)]


def spine(sx):
    secs = [L.rsec(y, w, h, sx * cx, cz, ch=min(w, h) * 0.30, top=0.70) for y, cx, cz, w, h in SPINE]
    main = L.loft("spine", secs, "HF_Bone")
    L.bevel(main, 0.0009, 2, 30)
    # raised second-tone inlay along the top face
    inl = [L.rsec(y, w * 0.34, 0.0016, sx * cx, cz + h / 2 + 0.0002, ch=0) for y, cx, cz, w, h in SPINE[1:-1]]
    inlay = L.loft("inlay", inl, "HF_BoneShade")
    # graphite tip cap
    y, cx, cz, w, h = SPINE[-1]
    tip = L.loft("tip", [L.rsec(y - 0.0005, w + 0.0012, h + 0.0012, sx * cx, cz, ch=0.0026, top=0.72),
                         L.rsec(y + 0.007, w * 0.86, h * 0.9, sx * (cx - 0.002), cz, ch=0.002, top=0.75),
                         L.rsec(y + 0.0105, w * 0.5, h * 0.55, sx * (cx - 0.003), cz, ch=0.001)], "HF_Graphite")
    # seam strap where the two ceramic shells meet
    y, cx, cz, w, h = -0.006, 0.0624, 0.0077, 0.0228, 0.0164
    strap = L.loft("strap", [L.rsec(y - 0.0012, w + 0.0008, h + 0.0008, sx * cx, cz, ch=0.0048, top=0.70),
                             L.rsec(y + 0.0012, w + 0.0008, h + 0.0008, sx * cx, cz, ch=0.0048, top=0.70)], "HF_Graphite")
    return L.join("Spine_L" if sx < 0 else "Spine_R", [main, inlay, tip, strap])


def cowl(sx):
    y0 = ENG_Y0
    prof = [(0.0196, 0.0), (0.0222, 0.0), (0.0250, 0.004), (0.0262, 0.030), (0.0275, 0.0335), (0.0275, 0.064),
            (0.0258, 0.070), (0.0240, 0.080), (0.0165, 0.088), (0.0, 0.088), (0.0, 0.036), (0.0150, 0.036),
            (0.0186, 0.012)]
    c = L.lathe("cowl", prof, 28, mat="HF_Orange", axis="Y")
    # inside of the nozzle is dark, the rear lip is a second orange
    L.mat_faces(c, "HF_Carbon", lambda p, n: (p.x ** 2 + p.z ** 2) ** 0.5 < 0.0192 and p.y < 0.0365 and p.y > 0.0005)
    L.mat_faces(c, "HF_OrangeDark", lambda p, n: p.y < 0.0045)
    parts = [c]
    parts.append(L.lathe("band", [(0.0272, 0.047), (0.0281, 0.047), (0.0281, 0.0505), (0.0272, 0.0505)], 28,
                         mat="HF_OrangeDark", axis="Y"))
    parts.append(L.lathe("collar", [(0.0236, 0.071), (0.0266, 0.071), (0.0266, 0.0775), (0.0236, 0.0775)], 28,
                         mat="HF_Graphite", axis="Y"))
    parts.append(L.cyl("throat", 0.0152, 0.001, 20, "Y", "HF_Emit_Engine", loc=(0, 0.0345, 0)))
    parts.append(L.lathe("plug", [(0, 0.016), (0.0045, 0.018), (0.0075, 0.034), (0, 0.034)], 12, mat="HF_Graphite",
                         closed=False, axis="Y"))
    for k in range(4):                                  # turbine stators in the throat
        v = L.box("stator", (0.0014, 0.012, 0.0125), (0, 0.028, 0.0098), mat="HF_Graphite")
        L.xf(v, rot=(0, k * 90 + 45, 0))
        parts.append(v)
    # flat service panel on the outboard flank
    parts.append(L.box("hatch", (0.002, 0.020, 0.014), (sx * 0.0272, 0.056, 0.0), mat="HF_OrangeDark", bev=0.0006))
    ob = L.join("Cowl_L" if sx < 0 else "Cowl_R", parts)
    L.xf(ob, loc=(sx * ENG_X, y0, ENG_Z))
    L.set_origin(ob, (sx * ENG_X, y0 + ENG_LEN / 2, ENG_Z))
    return ob


def frame():
    g = "HF_Graphite"
    p = []
    oct_in = [(0.0105 * c, 0.0105 * s - 0.050) for c, s in
              ((0.924, -0.383), (0.924, 0.383), (0.383, 0.924), (-0.383, 0.924), (-0.924, 0.383), (-0.924, -0.383),
               (-0.383, -0.924), (0.383, -0.924))]
    outer = L.crect(0.050, 0.046, 0.012, 0, -0.050)
    outer = outer[2:] + outer[:2]                       # start on the +x side like the inner loop
    p.append(L.frame("deck", outer, oct_in, 0.011, "Z", g, bev=0.0012, off=0.006))
    p.append(L.lathe("ringlip", [(0.0105, 0.0), (0.0128, 0.0), (0.0128, 0.0135), (0.0105, 0.0135)], 16, mat="HF_Carbon",
                     loc=(0, -0.050, 0.0)))
    p.append(L.box("crossbeam", (0.108, 0.011, 0.007), (0, -0.046, 0.0055), mat=g, bev=0.0015))
    p.append(L.box("saddle", (0.022, 0.034, 0.024), (0, -0.088, -0.001), mat=g, bev=0.004))
    p.append(L.box("saddle_top", (0.014, 0.026, 0.004), (0, -0.090, 0.012), mat="HF_Carbon", bev=0.001))
    for sx in (-1, 1):                                  # engine pylons
        p.append(L.box("pylon", (0.012, 0.022, 0.012), (sx * 0.014, -0.078, 0.004), mat=g, bev=0.002))
    # ventral truss (the triangle under the frame in the side view)
    o = [(-0.092, -0.004), (-0.020, -0.004), (-0.078, -0.027)]
    i = [(-0.079, -0.008), (-0.039, -0.008), (-0.073, -0.0205)]
    p.append(L.frame("truss", o, i, 0.007, "X", g, bev=0.001))
    # stem and C-shaped yoke that holds the core (open towards the nose)
    p.append(L.box("stem", (0.007, 0.010, 0.006), (0, -0.0285, 0.003), mat=g, bev=0.001))
    p.append(L.torus("yoke", 0.0262, 0.0026, 28, 8, 82, 278, g))
    for sx in (-1, 1):
        p.append(L.cyl("pin", 0.0022, 0.0066, 10, "X", "HF_Alloy", loc=(sx * 0.0232, 0, 0)))
        p.append(L.sphere("yoke_end", 0.0034, 10, 6, g, loc=(sx * 0.0262 * 0.990, 0.0262 * 0.139, 0)))
    ob = L.join("Frame", p)
    return ob


def vanes():
    out = []
    # F0 / F1: dorsal fins on the nacelles
    for i, sx in ((0, -1), (1, 1)):
        fin = L.prism("fin", [(-0.052, 0.0), (-0.024, 0.0), (-0.038, 0.011), (-0.052, 0.013)], 0.0028, "X", "HF_Bone",
                      bev=0.0007)
        tab = L.prism("fintab", [(-0.052, 0.0095), (-0.041, 0.0082), (-0.0385, 0.0105), (-0.052, 0.0128)], 0.0032, "X",
                      "HF_Orange")
        f = L.join("F%d" % i, [fin, tab])
        L.xf(f, loc=(sx * ENG_X, -0.090, ENG_Z + ENG_R - 0.0015))
        L.set_origin(f, (sx * ENG_X, -0.110, ENG_Z + ENG_R - 0.0015))
        out.append(f)
    # F2 / F3: outboard strakes low on the nacelles
    for i, sx in ((2, -1), (3, 1)):
        s = L.prism("strake", [(0.0, -0.014), (0.011, -0.010), (0.011, 0.012), (0.0, 0.018)], 0.0026, "Z", "HF_Graphite",
                    bev=0.0006)
        if sx < 0:
            L.xf(s, scale=(-1, 1, 1))
        L.xf(s, rot=(0, sx * 24, 0))
        L.xf(s, loc=(sx * (ENG_X + ENG_R * 0.93), -0.118, ENG_Z - ENG_R * 0.36))
        s.name = "F%d" % i
        L.set_origin(s, (sx * (ENG_X + ENG_R * 0.93), -0.118, ENG_Z - ENG_R * 0.36))
        out.append(s)
    # F4: ventral keel under the truss (thumb stabiliser)
    k = L.prism("keel", [(-0.070, 0.0), (-0.036, 0.0), (-0.050, -0.013), (-0.070, -0.015)], 0.003, "X", "HF_Bone", bev=0.0007)
    L.xf(k, loc=(0, 0, -0.0265))
    k.name = "F4"
    L.set_origin(k, (0, -0.053, -0.0265))
    out.append(k)
    return out


def P01_kestrel(name="P01_Kestrel", with_core=True, export=True):
    parts = [spine(-1), spine(1), cowl(-1), cowl(1), frame()] + vanes()
    if with_core:
        parts.append(L.sphere("Core", CORE_R, 32, 16, "HF_Emit_Cyan"))
    root = L.asset(name, parts, "玩家机总成。原点=命中核心球心；全长 0.24 翼展 0.15；F0–F4 为手指驱动导流片(枢轴=铰点)")
    L.node("Muzzle", (0, MUZZLE_Y, 0), root)
    L.node("Engine", (0, ENG_Y0, ENG_Z), root)
    L.node("Engine_L", (-ENG_X, ENG_Y0 + 0.034, ENG_Z), root)
    L.node("Engine_R", (ENG_X, ENG_Y0 + 0.034, ENG_Z), root)
    L.node("Dock", (0, ENG_Y0 + ENG_LEN / 2, ENG_Z - ENG_R), root)
    return L.finish(root, smooth=40, export=export)


def P02_core():
    core = L.sphere("Core", CORE_R, 32, 16, "HF_Emit_Cyan")
    root = L.asset("P02_Core", [core], "判定核心球 直径 0.04，独立发光材质，不随闪烁放大")
    return L.finish(root, smooth=60)


def build_all():
    return [P01_kestrel(), P02_core()]


if __name__ == "__main__":
    L.reset()
    roots = build_all()
    for r in roots:
        print("ASSET %-26s tris=%5d size=%s" % (r.name, L.STATS[r.name]["tris"], L.STATS[r.name]["size_m_unity_xyz"]))
    if "norender" not in sys.argv:
        L.studio()
        # rear-above first: it is the angle the player reads the ship from
        L.turnaround(roots[0], views=((158, 32), (0.01, 89), (90, 4), (35, 22)), res=(1200, 900))
        L.turnaround(roots[0], "P01_Kestrel_b", views=((180, 12), (0, 10), (140, -25), (215, 38)), res=(1200, 900))
    L.layout(roots, gap=0.1)
    L.save("HF_Player.blend")
