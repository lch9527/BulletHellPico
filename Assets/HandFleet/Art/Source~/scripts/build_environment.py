"""E01-E07: the ring chamber kit (art bible pages 05-06).

Ring radius 3 m, 16 bays of 22.5 degrees, wall height 3 m, floor top at z = 0.
Pivots:  E01 / E04 / E05 / E08 wall modules -> bottom-edge midpoint of the inner face
         E02 / E03 / E07 ring modules        -> ring centre at floor level (place by yaw only)
         E06 fittings                        -> their own mounting point
Run:  blender -b --python build_environment.py [-- norender]
"""
import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import hf_lib as L
from math import radians, degrees, sin, cos, asin

R, A, H, SEG = 3.0, 11.25, 3.0, 4


def ring(name, r0, r1, z0, z1, a0=-A, a1=A, mat="HF_Hull", segs=SEG, bev=0.0):
    return L.lathe(name, [(r0, z0), (r1, z0), (r1, z1), (r0, z1)], segs, a0, a1, mat=mat, bev=bev)


def adeg(width, r=R):
    return degrees(width / r)


def polar(r, a, z=0.0):
    return (r * sin(radians(a)), r * cos(radians(a)), z)


def bolt(name, loc, r=0.011, h=0.008, axis="Y", mat="HF_Graphite"):
    return L.cyl(name, r, h, 6, axis, mat, loc=loc)


def shift(parts, d):
    """Move parts (geometry and pivots) by d."""
    for p in parts:
        p.location = (p.location.x + d[0], p.location.y + d[1], p.location.z + d[2])
    return parts


# ----------------------------------------------------------------------------- E01 wall
POST = adeg(0.085)


def wall_shell(hole=None, skirt=True, beads=True, header=True):
    """Shared wall body in ring coordinates. hole = (half angle, z0, z1) cuts the back slab."""
    p = []
    if hole is None:
        p.append(ring("slab", R + 0.035, R + 0.10, 0, H, mat="HF_HullDark"))
    else:
        ha, z0, z1 = hole
        p.append(ring("slabL", R + 0.035, R + 0.10, 0, H, -A, -ha, "HF_HullDark", 1))
        p.append(ring("slabR", R + 0.035, R + 0.10, 0, H, ha, A, "HF_HullDark", 1))
        p.append(ring("slabB", R + 0.035, R + 0.10, 0, z0, -ha, ha, "HF_HullDark", 3))
        p.append(ring("slabT", R + 0.035, R + 0.10, z1, H, -ha, ha, "HF_HullDark", 3))
    if skirt:
        p.append(ring("skirt", R - 0.022, R + 0.04, 0.0, 0.20, bev=0.008))
        p.append(ring("kick", R - 0.034, R + 0.0, 0.0, 0.055, mat="HF_Graphite", bev=0.004))
    if header:
        p.append(ring("header", R - 0.022, R + 0.04, H - 0.18, H, bev=0.008))
    for s, a0, a1 in (("L", -A, -A + POST), ("R", A - POST, A)):
        p.append(ring("post" + s, R - 0.012, R + 0.04, 0.20, H - 0.18, a0, a1, segs=1, bev=0.006))
        for z in (0.27, H - 0.25):          # corner blocks with a bolt
            b0, b1 = (a0, a1 + 0.25) if s == "L" else (a0 - 0.25, a1)
            p.append(ring("blk" + s, R - 0.026, R + 0.04, z - 0.07, z + 0.07, b0, b1, "HF_Graphite", 1, 0.006))
            p.append(bolt_at(R - 0.03, (a0 + a1) / 2, z))
    if beads:
        ai = A - POST - adeg(0.07)
        bw = adeg(0.02)
        rb0, rb1 = R + 0.018, R + 0.036
        for z in (0.33, H - 0.33):
            p.append(ring("beadH", rb0, rb1, z - 0.011, z + 0.011, -ai, ai))
        for a in (-ai, ai - bw):
            p.append(ring("beadV", rb0, rb1, 0.33, H - 0.33, a, a + bw, segs=1))
        for z in (1.20, 1.275):              # the double pressed line that splits the dark face
            p.append(ring("beadM", rb0, rb1, z - 0.009, z + 0.009, -ai, ai, "HF_HullLight"))
    return p


def bolt_at(r, a, z, rad=0.012, mat="HF_HullLight"):
    """Bolt head on the wall, facing the ring centre."""
    b = L.cyl("bolt", rad, 0.012, 6, "Y", mat)
    L.xf(b, loc=(0, r, z))
    L.xf(b, rot=(0, 0, -a))
    return b


def E01_wall():
    parts = wall_shell()
    body = L.join("Body", parts)
    L.xf(body, loc=(0, -R, 0))
    root = L.asset("E01_WallPanel", [body], "弧面壁板 22.5°，枢轴=内面底边中点。Unity 摆放: pos=(R·sinθ,0,R·cosθ), yaw=θ, R=3")
    L.node("Snap_Ruler", (R * sin(radians(A)) , R * cos(radians(A)) - R, 0.75), root)
    L.node("Snap_Lamp", (0, -0.02, 2.55), root)
    return L.finish(root)


# ----------------------------------------------------------------------------- E08 service wall (extension)
def E08_service_wall():
    parts = wall_shell()
    # louvred vent low on the dark face
    fr = L.frame("ventframe", L.crect(0.56, 0.36, 0.03), L.crect(0.48, 0.28, 0.015), 0.05, mat="HF_Graphite", bev=0.004)
    L.xf(fr, loc=(-0.18, R + 0.012, 0.72))
    parts.append(fr)
    for i in range(6):
        s = L.box("slat", (0.48, 0.012, 0.036), (-0.18, R + 0.014, 0.60 + i * 0.047), (28, 0, 0), "HF_Hull")
        parts.append(s)
    parts.append(L.box("ventback", (0.48, 0.01, 0.28), (-0.18, R + 0.032, 0.72), mat="HF_Carbon"))
    # junction box with conduit rising to the header
    parts.append(L.box("jbox", (0.20, 0.07, 0.26), (0.30, R - 0.005, 0.80), mat="HF_Graphite", bev=0.012))
    parts.append(L.box("jlid", (0.15, 0.012, 0.20), (0.30, R - 0.044, 0.80), mat="HF_Hull", bev=0.008))
    parts.append(L.box("jtag", (0.07, 0.006, 0.03), (0.30, R - 0.051, 0.86), mat="HF_Orange"))
    for x in (0.26, 0.34):
        parts.append(L.pipe("conduit", [(x, R - 0.005, 0.93), (x, R - 0.005, 2.60), (x, R + 0.03, 2.74)], 0.014, 8, "HF_Graphite"))
        for z in (1.4, 2.1):
            parts.append(L.box("clip", (0.05, 0.03, 0.022), (x, R + 0.0, z), mat="HF_HullLight", bev=0.004))
    parts.append(L.pipe("hose", [(0.30, R - 0.01, 0.67), (0.30, R - 0.03, 0.50), (0.12, R - 0.03, 0.42), (-0.06, R - 0.01, 0.50)],
                        0.012, 8, "HF_Carbon", smooth=True))
    # status lamps
    for i, m in enumerate(("HF_Emit_Amber", "HF_Carbon", "HF_Carbon")):
        parts.append(L.box("led", (0.022, 0.006, 0.012), (0.255 + i * 0.03, R - 0.051, 0.74), mat=m))
    body = L.join("Body", parts)
    L.xf(body, loc=(0, -R, 0))
    root = L.asset("E08_WallPanel_Service", [body], "拓展: 检修壁板(百叶通风口+接线盒+线管)，只放在两侧/身后")
    return L.finish(root)


# ----------------------------------------------------------------------------- E04 door
def E04_door():
    W, DH = 0.85, 2.0
    parts = wall_shell(skirt=False, beads=False)
    yf = R - 0.10                     # front of the portal
    outer = [(-W / 2 - 0.12, 0), (W / 2 + 0.12, 0), (W / 2 + 0.12, DH - 0.02), (W / 2 - 0.02, DH + 0.12),
             (-W / 2 + 0.02, DH + 0.12), (-W / 2 - 0.12, DH - 0.02)]
    inner = [(-W / 2, 0), (W / 2, 0), (W / 2, DH - 0.07), (W / 2 - 0.07, DH), (-W / 2 + 0.07, DH), (-W / 2, DH - 0.07)]
    parts.append(L.frame("portal", outer, inner, 0.16, mat="HF_Graphite", bev=0.012, off=yf + 0.08))
    lip = [(x * 0.985, z if z == 0 else z - 0.008) for x, z in inner]
    lip2 = [(x * 0.95, z if z == 0 else z - 0.03) for x, z in inner]
    parts.append(L.frame("portal_lip", lip, lip2, 0.05, mat="HF_Hull", off=yf + 0.075))
    for sx in (-1, 1):                # orange kick caps and grab bars
        parts.append(L.box("kickcap", (0.15, 0.19, 0.27), (sx * (W / 2 + 0.065), yf + 0.075, 0.135), mat="HF_Orange", bev=0.014))
        parts.append(L.box("capplate", (0.09, 0.01, 0.05), (sx * (W / 2 + 0.065), yf - 0.022, 0.07), mat="HF_Graphite"))
        x = sx * (W / 2 + 0.06)
        parts.append(L.pipe("grab", [(x, yf + 0.0, 0.98), (x, yf - 0.05, 1.02), (x, yf - 0.05, 1.42), (x, yf + 0.0, 1.46)],
                            0.013, 8, "HF_Alloy"))
        parts.append(L.box("grabpad", (0.07, 0.012, 0.56), (x, yf - 0.004, 1.22), mat="HF_Hull", bev=0.006))
        for z in (0.45, 1.78):
            parts.append(L.cyl("pbolt", 0.012, 0.012, 6, "Y", "HF_HullLight", loc=(x, yf - 0.004, z)))
    # transom: sign plate + status bar above the door
    parts.append(L.box("transom", (0.50, 0.02, 0.10), (0, yf + 0.03, DH + 0.30), mat="HF_Graphite", bev=0.01))
    parts.append(L.box("status", (0.20, 0.008, 0.022), (0, yf + 0.018, DH + 0.30), mat="HF_Emit_Amber"))
    parts.append(L.box("threshold", (W + 0.06, 0.20, 0.016), (0, yf + 0.09, 0.008), mat="HF_Graphite", bev=0.004))
    parts.append(L.box("backfill", (W + 0.02, 0.02, DH), (0, yf + 0.15, DH / 2), mat="HF_Carbon"))
    body = L.join("Body", parts)
    L.xf(body, loc=(0, -R, 0))
    leaves = []
    for sx, nm in ((-1, "L"), (1, "R")):
        cx = sx * W / 4
        yd = yf + 0.075
        lp = [L.box("leaf", (W / 2 - 0.004, 0.04, DH - 0.012), (cx, yd, DH / 2), mat="HF_Bone", bev=0.008)]
        # pressed panel with clipped corners (like the concept door)
        o = [(x + cx, z + DH / 2) for x, z in L.crect(W / 2 - 0.09, DH - 0.26, 0.06)]
        lp.append(L.prism("press", o, 0.012, mat="HF_BoneShade", bev=0.004, off=yd - 0.022))
        hx = cx - sx * (W / 4 - 0.06)
        lp.append(L.box("slot", (0.03, 0.02, 0.22), (hx, yd - 0.018, 1.05), mat="HF_Carbon", bev=0.006))
        lp.append(L.box("kickplate", (W / 2 - 0.03, 0.008, 0.16), (cx, yd - 0.021, 0.10), mat="HF_Graphite", bev=0.004))
        leaf = L.join("Door_Leaf_" + nm, lp, origin=(cx, yd, 0))
        leaf.location.y -= R
        leaves.append(leaf)
    root = L.asset("E04_ServiceDoor", [body] + leaves,
                   "检修门模块，替换一个壁板位，枢轴同 E01。净宽 0.85 高 2.0。Door_Leaf_L/R 可沿 X 外滑 0.42 m 开门")
    L.node("Snap_Lamp", (0.72 * 0 + 0.0, -0.12, 2.55), root)
    return L.finish(root)


# ----------------------------------------------------------------------------- E05 window
def E05_window():
    W, WH, ZC = 0.95, 0.45, 2.12
    ha = degrees(asin((W / 2) / (R + 0.035)))
    parts = wall_shell(hole=(ha, ZC - WH / 2, ZC + WH / 2), beads=False)
    yf = R - 0.105
    parts.append(L.frame("wframe", L.crect(W + 0.17, WH + 0.17, 0.10, 0, ZC), L.crect(W, WH, 0.055, 0, ZC), 0.17,
                         mat="HF_Graphite", bev=0.012, off=yf + 0.085))
    parts.append(L.frame("wlip", L.crect(W, WH, 0.055, 0, ZC), L.crect(W - 0.035, WH - 0.035, 0.045, 0, ZC), 0.04,
                         mat="HF_Hull", off=yf + 0.05))
    for sx in (-1, 1):
        for sz in (-1, 1):
            parts.append(L.cyl("wbolt", 0.012, 0.01, 6, "Y", "HF_HullLight",
                               loc=(sx * (W / 2 + 0.02), yf - 0.004, ZC + sz * (WH / 2 + 0.045))))
        for i in range(4):               # cyan tick marks inside the frame
            parts.append(L.box("tick", (0.028 if i % 2 else 0.04, 0.004, 0.005),
                               (sx * (W / 2 - 0.05), yf + 0.074, ZC - 0.12 + i * 0.08), mat="HF_Emit_Cyan"))
    # lower dark face keeps a pressed frame
    ai = A - POST - adeg(0.07)
    for z in (0.33, ZC - WH / 2 - 0.20):
        parts.append(ring("beadH", R + 0.018, R + 0.036, z - 0.011, z + 0.011, -ai, ai))
    for a in (-ai, ai - adeg(0.02)):
        parts.append(ring("beadV", R + 0.018, R + 0.036, 0.33, ZC - WH / 2 - 0.20, a, a + adeg(0.02), segs=1))
    body = L.join("Body", parts)
    L.xf(body, loc=(0, -R, 0))
    glass = L.box("Glass", (W - 0.02, 0.008, WH - 0.02), (0, yf + 0.06 - R, ZC), mat="HF_Glass")
    score = L.box("ScorePlane", (W - 0.14, 0.004, WH - 0.12), (0, yf + 0.10 - R, ZC), mat="HF_Carbon")
    L.set_origin(score, (0, yf + 0.098 - R, ZC))
    # shallow dark box behind the glass; switch it off when X01_ObservationRoom is used
    rb = L.frame("recess", L.crect(W + 0.04, WH + 0.04, 0, 0, ZC), L.crect(W + 0.02, WH + 0.02, 0, 0, ZC), 0.22,
                 mat="HF_Carbon", off=yf + 0.20)
    rb2 = L.box("recessback", (W + 0.04, 0.01, WH + 0.04), (0, yf + 0.31, ZC), mat="HF_Carbon")
    recess = L.join("RecessBox", [rb, rb2])
    L.xf(recess, loc=(0, -R, 0))
    root = L.asset("E05_ScoreWindow", [body, glass, score, recess],
                   "观察窗/计分窗模块，替换一个壁板位，枢轴同 E01。净宽 0.95 高 0.45，窗心高 2.12。ScorePlane 为数字平面")
    L.node("Score_Anchor", (0, yf + 0.095 - R, ZC), root)
    return L.finish(root)


# ----------------------------------------------------------------------------- E02 arch
BEAM = [(2.64, 2.56), (2.86, 2.56), (2.90, 2.60), (2.90, 2.76), (2.86, 2.80), (2.64, 2.80), (2.60, 2.76), (2.60, 2.60)]


def E02_beam():
    p = [L.lathe("beam", BEAM, SEG, -A, A, mat="HF_Alloy")]
    p.append(ring("trough", 2.625, 2.755, 2.535, 2.562, -A + 1.2, A - 1.2, "HF_Graphite", bev=0.004))
    lamp = ring("LampFace", 2.655, 2.725, 2.528, 2.537, -A + 1.9, A - 1.9, "HF_Emit_Warm")
    p.append(ring("clamp", 2.588, 2.912, 2.548, 2.812, A - 0.9, A, "HF_Graphite", 1, 0.006))
    for a in (-6, 6):                      # top service plates
        pl = L.box("plate", (0.16, 0.14, 0.012), (0, 2.75, 2.806), mat="HF_Graphite", bev=0.004)
        L.xf(pl, rot=(0, 0, -a))
        p.append(pl)
    for a in (-7.5, -2.5, 2.5, 7.5):
        p.append(bolt_at(2.598, a, 2.68, 0.011, "HF_Graphite"))
    body = L.join("Body", p + [lamp])
    root = L.asset("E02_ArchBeam", [body], "承重拱架横梁 22.5° 弧段，枢轴=环心地面。灯面材质槽 HF_Emit_Warm 独立")
    return L.finish(root)


def arch_foot(side):
    """side = +1: brace reaches towards +X (left foot of a span), -1 mirrored."""
    yc = 2.775
    p = [L.box("column", (0.16, 0.20, 2.26), (0, yc, 0.28 + 1.13), mat="HF_Alloy", bev=0.018)]
    p.append(L.box("base", (0.22, 0.27, 0.30), (0, yc - 0.01, 0.15), mat="HF_Orange", bev=0.022))
    p.append(L.box("baseplate", (0.10, 0.012, 0.07), (0, yc - 0.148, 0.09), mat="HF_Graphite"))
    p.append(L.box("collar", (0.185, 0.225, 0.07), (0, yc, 0.36), mat="HF_Graphite", bev=0.01))
    p.append(L.box("collar2", (0.185, 0.225, 0.05), (0, yc, 1.55), mat="HF_Graphite", bev=0.01))
    # stepped foot fins either side
    fin = [(0.10, 0.0), (0.26, 0.0), (0.26, 0.08), (0.18, 0.16), (0.18, 0.40), (0.10, 0.48)]
    for sx in (-1, 1):
        f = L.prism("fin", [(sx * x, z) for x, z in fin], 0.09, mat="HF_Graphite", bev=0.008, off=yc + 0.02)
        p.append(f)
    # orange knuckle wrapping the beam / column joint, with a sensor eye
    p.append(L.box("knuckle", (0.24, 0.37, 0.37), (0, 2.75, 2.675), mat="HF_Orange", bev=0.03))
    p.append(L.cyl("eye", 0.045, 0.02, 12, "Y", "HF_Graphite", loc=(0, 2.562, 2.69)))
    p.append(L.cyl("lens", 0.026, 0.024, 12, "Y", "HF_Carbon", loc=(0, 2.558, 2.69)))
    p.append(L.box("kplate", (0.012, 0.16, 0.12), (side * 0.121, 2.75, 2.66), mat="HF_Graphite", bev=0.004))
    # triangular truss brace under the beam on the span side
    o = [(0.08, 1.82), (0.08, 2.555), (0.70, 2.555), (0.70, 2.50)]
    i = [(0.13, 2.02), (0.13, 2.50), (0.52, 2.50), (0.52, 2.48)]
    br = L.frame("brace", [(side * x, z) for x, z in o], [(side * x, z) for x, z in i], 0.055, mat="HF_Graphite",
                 bev=0.006, off=yc - 0.02)
    p.append(br)
    p.append(L.box("bracepad", (0.03, 0.10, 0.20), (side * 0.085, yc - 0.02, 1.93), mat="HF_HullLight", bev=0.006))
    body = L.join("Body", p)
    nm = "E02_ArchFoot_L" if side > 0 else "E02_ArchFoot_R"
    root = L.asset(nm, [body], "拱脚(立柱+橙色肘节+斜撑)，枢轴=环心地面，立在壁板接缝前。L/R 镜像，斜撑朝向跨内")
    return L.finish(root)


# ----------------------------------------------------------------------------- E03 floor
def E03_floor():
    a = A - 0.09
    # The inner plate (r < 1.465) is its own mesh: in the game it stays under the player as the lift deck while
    # the rest of the station sinks away at launch.
    q = [ring("pan_in", 0.60, 1.465, -0.10, -0.034, mat="HF_Carbon")]
    q.append(ring("inner", 0.60, 1.455, -0.034, 0.0, -a, a, bev=0.005))
    q.append(ring("tread", 0.74, 0.78, -0.01, 0.002, -a + 1.0, a - 1.0, "HF_HullDark"))
    p = [ring("pan", 1.465, 3.10, -0.10, -0.034, mat="HF_Carbon")]
    # grate: frame + 7 arcs + 9 radial bars over the dark pan
    g0, g1 = 1.475, 2.345
    p.append(ring("gframe_in", g0, g0 + 0.045, -0.034, 0.0, -a, a, "HF_Graphite", bev=0.004))
    p.append(ring("gframe_out", g1 - 0.045, g1, -0.034, 0.0, -a, a, "HF_Graphite", bev=0.004))
    n_arc = 7
    for k in range(1, n_arc + 1):
        r = g0 + 0.045 + (g1 - g0 - 0.09) * k / (n_arc + 1)
        p.append(ring("garc", r - 0.011, r + 0.011, -0.022, -0.001, -a, a, "HF_Graphite"))
    rm, rl = (g0 + g1) / 2, g1 - g0
    n_rad = 8
    for k in range(n_rad + 1):
        ang = -a + 2 * a * k / n_rad
        wide = k in (0, n_rad)
        b = L.box("grad", (0.05 if wide else 0.020, rl, 0.034 if wide else 0.021), (0, rm, -0.017 if wide else -0.0115),
                  mat="HF_Graphite")
        L.xf(b, rot=(0, 0, -ang))
        p.append(b)
    p.append(ring("orange", 2.385, 2.407, -0.034, 0.0015, -A, A, "HF_Orange"))
    p.append(ring("outer", 2.44, 3.10, -0.034, 0.0, -a, a, bev=0.005))
    p.append(ring("outer_tread", 2.52, 2.90, -0.01, 0.002, -a + 0.7, a - 0.7, "HF_HullDark"))
    for r in (0.68, 1.38, 2.50, 2.93):
        for s in (-1, 1):
            b = L.cyl("fbolt", 0.012, 0.006, 6, "Z", "HF_Graphite", loc=polar(r, s * (a - adeg(0.05, r)), 0.002))
            (q if r < 1.465 else p).append(b)
    body = L.join("Body", p)
    inner = L.join("Inner", q)
    root = L.asset("E03_FloorSector", [body, inner], "扇形地板 22.5°，枢轴=环心，顶面 z=0。Inner=内平板(r<1.465，起飞时随玩家留下)；"
                                                     "Body=格栅带(r 1.48–2.35) + 橙色环线 + 外平板")
    return L.finish(root)


def E03_hub():
    p = [L.lathe("hub", [(0, -0.10), (0.61, -0.10), (0.61, -0.004), (0.585, 0.0), (0.27, 0.0), (0.27, -0.012), (0, -0.012)],
                 32, mat="HF_Hull", closed=False)]
    p.append(L.lathe("ringo", [(0.222, -0.02), (0.262, -0.02), (0.262, 0.002), (0.222, 0.002)], 32, mat="HF_Orange"))
    p.append(L.lathe("center", [(0, -0.02), (0.215, -0.02), (0.215, 0.0), (0.19, 0.006), (0, 0.006)], 32, mat="HF_Graphite",
                     closed=False))
    p.append(L.lathe("trim", [(0.575, -0.02), (0.612, -0.02), (0.612, 0.002), (0.575, 0.002)], 32, mat="HF_Graphite"))
    for k in range(8):
        ang = k * 45
        s = L.box("seam", (0.012, 0.29, 0.006), (0, 0.42, 0.0005), mat="HF_Graphite")
        L.xf(s, rot=(0, 0, -ang))
        p.append(s)
        p.append(L.cyl("hbolt", 0.013, 0.006, 6, "Z", "HF_HullLight", loc=polar(0.50, ang + 22.5, 0.002)))
    for k in range(4):                          # socket for the flight-deck pedestal
        sl = L.box("socket", (0.03, 0.07, 0.008), (0, 0.13, 0.006), mat="HF_Carbon")
        L.xf(sl, rot=(0, 0, -(k * 90 + 45)))
        p.append(sl)
    body = L.join("Body", p)
    root = L.asset("E03_FloorHub", [body], "地板中心盘 r=0.6，带飞行台底座插槽")
    return L.finish(root)


def E03_rail():
    """Extension: guard rail segment that sits on the outer plate (concept sheet E03)."""
    r = 2.62
    p = []
    for a in (-A + 0.6, 0, A - 0.6):
        x, y, _ = polar(r, a)
        p.append(L.pipe("stanchion", [(x, y, 0.0), (x, y, 0.92)], 0.02, 8, "HF_Graphite"))
        p.append(L.box("foot", (0.09, 0.09, 0.03), (x, y, 0.015), mat="HF_Graphite", bev=0.006))
    for z, rad, m in ((0.94, 0.024, "HF_Orange"), (0.50, 0.014, "HF_Graphite")):
        pts = [polar(r, -A + 0.6 + (2 * A - 1.2) * i / 6, z) for i in range(7)]
        p.append(L.pipe("rail", pts, rad, 8, m))
    body = L.join("Body", p)
    root = L.asset("E03_FloorRail", [body], "拓展: 护栏 22.5° 弧段(橙色扶手)，枢轴=环心，立在外平板 r=2.62")
    return L.finish(root)


# ----------------------------------------------------------------------------- E07 ceiling
CEIL = [(2.90, 2.88), (2.975, 2.88), (2.975, 3.00), (3.10, 3.00), (3.10, 3.06), (2.95, 3.06), (1.70, 3.48), (0.70, 3.56),
        (0.70, 3.50), (1.70, 3.42), (2.90, 3.02)]


def E07_ceiling():
    plate = L.lathe("plate", CEIL, SEG, -A, A, mat="HF_Hull")
    L.mat_faces(plate, "HF_HullDark", lambda c, n: n.z < -0.2 and (c.x ** 2 + c.y ** 2) ** 0.5 < 1.7)
    p = [plate]
    rib = [(0.74, 3.498), (1.70, 3.421), (2.87, 3.031), (2.87, 2.955), (1.70, 3.345), (0.74, 3.44)]
    p.append(L.prism("rib", rib, 0.075, "X", "HF_Graphite", bev=0.008))
    p.append(ring("foldtrim", 1.66, 1.74, 3.395, 3.425, -A, A, "HF_Graphite", bev=0.004))
    for s in (-1, 1):                      # two shallow coffers so the plate is not a blank sheet
        cf = L.lathe("coffer", [(1.90, 3.345), (2.72, 3.072), (2.72, 3.092), (1.90, 3.365)], 2, s * 2.2, s * (A - 1.0),
                     mat="HF_HullLight")
        p.append(cf)
    body = L.join("Body", p)
    root = L.asset("E07_CeilingSector", [body], "顶盖扇板 22.5°，枢轴=环心地面(顶盖在 z 2.88–3.56)。外侧折边压住墙顶接缝")
    return L.finish(root)


def E07_cap():
    p = [L.lathe("cap", [(0, 3.60), (0.74, 3.60), (0.74, 3.50), (0.66, 3.50), (0.66, 3.42), (0.30, 3.42), (0.30, 3.36),
                         (0, 3.36)], 32, mat="HF_Graphite", closed=False)]
    lamp = L.lathe("LampFace", [(0.345, 3.419), (0.615, 3.419), (0.615, 3.412), (0.345, 3.412)], 32, mat="HF_Emit_Warm")
    p.append(L.lathe("lamp_rim_in", [(0.30, 3.40), (0.345, 3.40), (0.345, 3.425), (0.30, 3.425)], 32, mat="HF_Alloy"))
    p.append(L.lathe("lamp_rim_out", [(0.615, 3.40), (0.66, 3.40), (0.66, 3.425), (0.615, 3.425)], 32, mat="HF_Alloy"))
    for k in range(8):
        sp = L.box("spoke", (0.03, 0.27, 0.012), (0, 0.48, 3.409), mat="HF_Graphite")
        L.xf(sp, rot=(0, 0, -(k * 45 + 22.5)))
        p.append(sp)
    p.append(L.lathe("hubdet", [(0, 3.33), (0.16, 3.33), (0.20, 3.36), (0, 3.36)], 16, mat="HF_Hull", closed=False))
    p.append(L.cyl("sensor", 0.05, 0.03, 12, "Z", "HF_Carbon", loc=(0, 0, 3.318)))
    body = L.join("Body", p + [lamp])
    root = L.asset("E07_CeilingCap", [body], "顶盖中心盘 + 宽暖主灯环(灯面槽 HF_Emit_Warm)，枢轴=环心地面")
    L.node("KeyLight", (0, 0, 3.40), root)
    return L.finish(root)


# ----------------------------------------------------------------------------- E06 fittings
def E06_ruler():
    LEN = 1.6
    p = [L.box("spine", (0.058, 0.018, LEN), (0, -0.009, LEN / 2), mat="HF_Graphite", bev=0.005)]
    p.append(L.box("face", (0.036, 0.004, LEN - 0.20), (0, -0.0195, LEN / 2), mat="HF_HullLight"))
    ticks = []
    for i in range(1, 8):
        long = i % 2 == 0
        ticks.append(L.box("tick", (0.026 if long else 0.016, 0.003, 0.006), (0, -0.0225, i * 0.2), mat="HF_Emit_Cyan"))
    for z in (0.045, LEN - 0.045):
        p.append(L.box("cap", (0.075, 0.03, 0.09), (0, -0.013, z), mat="HF_Graphite", bev=0.012))
        ticks.append(L.box("lamp", (0.045, 0.006, 0.04), (0, -0.0295, z), mat="HF_Emit_Cyan", bev=0.004))
    body = L.join("Body", p)
    marks = L.join("Marks", ticks)
    root = L.asset("E06_RulerStrip", [body, marks], "距离标尺 1.6 m，枢轴=背面底端，贴在壁板接缝。Marks(刻度+端灯)独立网格可降亮")
    return L.finish(root)


def E06_lamp_head():
    p = [L.cyl("base", 0.0125, 0.008, 12, "Y", "HF_Graphite", loc=(0, -0.004, 0))]
    p.append(L.cyl("collar", 0.010, 0.006, 12, "Y", "HF_Alloy", loc=(0, -0.010, 0)))
    lens = L.sphere("Lens", 0.008, 12, 6, "HF_Emit_Cyan", loc=(0, -0.013, 0), scale=(1, 0.8, 1))
    body = L.join("Body", p + [lens])
    root = L.asset("E06_SignalLampHead", [body], "信号灯头 直径 0.025 m，枢轴=背面中心，GPU 实例化")
    return L.finish(root, smooth=50)


def E06_service_lamp():
    p = [L.box("back", (0.11, 0.02, 0.19), (0, -0.01, 0), mat="HF_Graphite", bev=0.012)]
    bulb = L.lathe("Bulb", [(0, -0.055), (0.026, -0.05), (0.034, -0.02), (0.034, 0.02), (0.026, 0.05), (0, 0.055)], 12,
                   mat="HF_Emit_Amber", closed=False)
    L.xf(bulb, loc=(0, -0.04, 0))
    for z in (-0.03, 0, 0.03):
        p.append(L.pipe("cageh", [(-0.045, -0.02, z), (-0.045, -0.06, z), (0, -0.082, z), (0.045, -0.06, z), (0.045, -0.02, z)],
                        0.0035, 6, "HF_Alloy"))
    p.append(L.pipe("cagev", [(0, -0.02, -0.075), (0, -0.07, -0.06), (0, -0.082, 0), (0, -0.07, 0.06), (0, -0.02, 0.075)],
                    0.0035, 6, "HF_Alloy"))
    p.append(L.box("capT", (0.085, 0.045, 0.022), (0, -0.03, 0.078), mat="HF_Graphite", bev=0.006))
    p.append(L.box("capB", (0.085, 0.045, 0.022), (0, -0.03, -0.078), mat="HF_Graphite", bev=0.006))
    body = L.join("Body", p + [bulb])
    root = L.asset("E06_ServiceLamp", [body], "琥珀检修灯(带护笼)，枢轴=背面中心，只靠边使用")
    return L.finish(root, smooth=50)


BUILDERS = [E01_wall, E08_service_wall, E04_door, E05_window, E02_beam, lambda: arch_foot(1), lambda: arch_foot(-1),
            E03_floor, E03_hub, E03_rail, E07_ceiling, E07_cap, E06_ruler, E06_lamp_head, E06_service_lamp]


def build_all():
    return [b() for b in BUILDERS]


if __name__ == "__main__":
    L.reset()
    roots = build_all()
    for r in roots:
        print("ASSET %-26s tris=%5d size=%s" % (r.name, L.STATS[r.name]["tris"], L.STATS[r.name]["size_m_unity_xyz"]))
    if "norender" not in sys.argv:
        L.studio()
        for r in roots:
            wall = r.name[:3] in ("E01", "E04", "E05", "E08")
            views = ((205, 14), (150, 20), (180, 4), (90, 6)) if wall else ("hero", "rear", "side", "top")
            if r.name.startswith(("E03", "E07", "E02_ArchBeam")):
                views = ((200, 28), (20, 30), (90, 8), (0.01, 89))
            if r.name.startswith("E07"):
                L.turnaround(r, views=((200, -28), (160, 30), (90, 4), (0.01, -89)), ground="none")
            else:
                L.turnaround(r, views=views)
    L.layout(roots, gap=0.4)
    L.save("HF_Environment.blend")
