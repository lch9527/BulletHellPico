"""D01-D04 flight deck + D05 pedestal (art bible page 08).

Every deck asset shares ONE origin: the dock point = the origin of the parked Kestrel (its core
centre, the arena origin). Drop them all at the same transform and they fit together.
The player stands on the -Y side and looks along +Y; the ship is parked nose forward.

    D01_Cradle        twin rail cradle (orange V pads fit the two nacelles)
    D02_ConsoleShell  plinth + slanted console housing with the readout window and drawer pocket
    D03_KeyCap        shared key cap          D03_Drawer   settings drawer (slides along -Y)
    D03_SliderKnob    volume knob (slides along X in the drawer track)
    D04_WindowCover   smoke cover of the two readout windows
    D04_GuideLight    light bar let into the rail flank     D04_LaunchArrow  independent arrow
    D05_Pedestal      extension: floor pedestal (head / stretchable column / base)
    D00_FlightDeck    everything above in one hierarchy, ready to become one prefab
Run:  blender -b --python build_deck.py [-- norender]
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hf_lib as L
import build_player as P

EX, EZ, ER = P.ENG_X, P.ENG_Z, P.ENG_R
Y_NEAR, Y_FAR = -0.172, -0.055              # rail ends (near = player side)
PL_X0, PL_X1, PL_Y0, PL_Y1 = -0.215, 0.082, -0.208, -0.012   # plinth footprint
PL_TOP, PL_BOT = -0.074, -0.125
CON_X = -0.146                               # console centre line
CON_W = 0.118
FACE_C = (CON_X, -0.161, 0.016)              # centre of the slanted panel
FACE_TILT = -36.03                           # rotation about X that lays a -Y facing plate on the slope
ORIGIN_H = 1.05                              # height of the dock point above the floor

# V trough tangent to a nacelle (circle centre z = EZ, radius ER)
V_TOP = [(-0.0205, -0.0223), (-0.0103, -0.0325), (0.0103, -0.0325), (0.0205, -0.0223)]
V_LOW = [(x, z - 0.0016) for x, z in V_TOP]


def face_point(p):
    """Panel-local point (x across, -y out of the panel, z up the slope) -> deck coordinates."""
    return L._mat4(FACE_C, (FACE_TILT, 0, 0)) @ L.Vector(p)


def on_face(ob, pivot=None):
    """Move a part modelled flat (XZ plane, facing -Y, centred on the panel) onto the console slope."""
    L.xf(ob, rot=(FACE_TILT, 0, 0))
    L.xf(ob, loc=FACE_C)
    return ob


# ----------------------------------------------------------------------------- D01
def cradle_body():
    p = []
    for sx in (-1, 1):
        cx = sx * EX
        sec = [(-0.022, -0.060), (0.022, -0.060), (0.022, -0.0250)] + list(reversed(V_LOW)) + [(-0.022, -0.0250)]
        p.append(L.prism("rail", [(x + cx, z) for x, z in sec], Y_FAR - Y_NEAR, mat="HF_Bone", bev=0.0018,
                         off=(Y_FAR + Y_NEAR) / 2))
        liner = [(x + cx, z) for x, z in V_LOW] + [(x + cx, z) for x, z in reversed(V_TOP)]
        p.append(L.prism("pad", liner, 0.098, mat="HF_Orange", off=-0.112))
        p.append(L.box("track", (0.007, 0.094, 0.0012), (cx, -0.112, -0.0322), mat="HF_Carbon"))
        # tapered nose at the far end, orange stop block at the near end
        p.append(L.loft("nose", [L.rsec(Y_FAR - 0.0005, 0.044, 0.035, cx, -0.0425, ch=0.003),
                                 L.rsec(Y_FAR + 0.022, 0.030, 0.016, cx, -0.052, ch=0.003)], "HF_Bone", bev=0.0012))
        p.append(L.box("stop", (0.047, 0.013, 0.033), (cx, Y_NEAR - 0.004, -0.0435), mat="HF_Orange", bev=0.003))
        p.append(L.box("latch", (0.020, 0.010, 0.006), (cx, Y_NEAR - 0.002, -0.0255), mat="HF_Graphite", bev=0.0012))
        # recess that takes the guide light on the outer flank
        p.append(L.box("lightslot", (0.003, 0.092, 0.011), (cx + sx * 0.0222, -0.112, -0.046), mat="HF_Graphite"))
        for y in (-0.150, -0.075):
            p.append(L.cyl("railbolt", 0.0026, 0.003, 8, "X", "HF_Graphite", loc=(cx + sx * 0.0222, y, -0.0335)))
    # sled under both rails; the middle stays low so the core shows between the rails
    p.append(L.box("sled", (0.122, 0.146, 0.015), (0, -0.108, -0.0668), mat="HF_Graphite", bev=0.004))
    p.append(L.box("channel", (0.016, 0.120, 0.002), (0, -0.112, -0.0585), mat="HF_Carbon"))
    for y in (-0.150, -0.112, -0.074):
        p.append(L.box("rib", (0.018, 0.006, 0.010), (0, y, -0.0555), mat="HF_Graphite", bev=0.0012))
    return L.join("Cradle", p)


def guide_light(sx, name="GuideLight"):
    x = sx * (EX + 0.0222) + sx * 0.0012
    g = L.box(name, (0.0024, 0.084, 0.0058), (x, -0.112, -0.046), mat="HF_Emit_Cyan", bev=0.0008)
    L.set_origin(g, (x, -0.112, -0.046))
    return g


def launch_arrow():
    pts = [(0.0, 0.016), (0.022, -0.006), (0.022, -0.016), (0.0, 0.006), (-0.022, -0.016), (-0.022, -0.006)]
    a = L.prism("LaunchArrow", pts, 0.002, "Z", "HF_Emit_Cyan")
    b = L.prism("arrow2", [(x, y - 0.016) for x, y in pts], 0.002, "Z", "HF_Emit_Cyan")
    a = L.join("LaunchArrow", [a, b])
    L.xf(a, loc=(0, -0.190, PL_TOP + 0.0012))
    L.set_origin(a, (0, -0.190, PL_TOP))
    return a


# ----------------------------------------------------------------------------- D02
def console_shell():
    p = []
    cx, cy = (PL_X0 + PL_X1) / 2, (PL_Y0 + PL_Y1) / 2
    w, d = PL_X1 - PL_X0, PL_Y1 - PL_Y0
    p.append(L.box("rim", (w, d, 0.013), (cx, cy, PL_TOP - 0.0065), mat="HF_Bone", bev=0.004))
    p.append(L.box("plinth", (w - 0.008, d - 0.008, 0.040), (cx, cy, PL_BOT + 0.020), mat="HF_Hull", bev=0.004))
    for sx in (PL_X0 + 0.022, PL_X1 - 0.022):
        for sy in (PL_Y0 + 0.022, PL_Y1 - 0.022):
            p.append(L.cyl("foot", 0.011, 0.006, 12, "Z", "HF_Carbon", loc=(sx, sy, PL_BOT - 0.002)))
    for i in range(7):                                   # vent row in the plinth front under the cradle
        p.append(L.box("vent", (0.004, 0.002, 0.020), (-0.036 + i * 0.012, PL_Y0 + 0.0035, PL_BOT + 0.021), mat="HF_Carbon"))
    for sx in (PL_X0 + 0.014, PL_X1 - 0.014):
        p.append(L.cyl("screw", 0.0032, 0.002, 8, "Y", "HF_Graphite", loc=(sx, PL_Y0 + 0.0035, PL_BOT + 0.021)))
    # console housing: one slanted shell
    prof = [(-0.2075, PL_TOP - 0.002), (-0.2075, -0.044), (-0.2000, -0.038), (-0.1220, 0.070), (-0.1120, 0.076),
            (-0.0500, 0.076), (-0.0360, 0.062), (-0.0220, PL_TOP - 0.002)]
    p.append(L.prism("housing", prof, CON_W, "X", "HF_Bone", bev=0.005, off=CON_X))
    p.append(L.box("lid", (CON_W - 0.034, 0.044, 0.002), (CON_X, -0.081, 0.0768), mat="HF_BoneShade", bev=0.0008))
    for sx in (-1, 1):                                   # side vents and screws
        for i in range(5):
            p.append(L.box("svent", (0.0016, 0.0045, 0.030), (CON_X + sx * CON_W / 2, -0.090 + i * 0.010, 0.012),
                           mat="HF_Carbon"))
        p.append(L.cyl("sscrew", 0.003, 0.002, 8, "X", "HF_Graphite", loc=(CON_X + sx * CON_W / 2, -0.150, -0.050)))
        p.append(L.cyl("sscrew", 0.003, 0.002, 8, "X", "HF_Graphite", loc=(CON_X + sx * CON_W / 2, -0.045, -0.050)))
    # maintenance cover on the back
    hatch = L.box("hatch", (0.086, 0.0016, 0.084), (0, 0, 0), mat="HF_BoneShade", bev=0.0008)
    L.xf(hatch, rot=(5.8, 0, 0))
    L.xf(hatch, loc=(CON_X, -0.0287, -0.004))
    p.append(hatch)
    for sx in (-1, 1):
        for z in (-0.040, 0.030):
            p.append(L.cyl("hscrew", 0.0028, 0.003, 8, "Y", "HF_Graphite", loc=(CON_X + sx * 0.037, -0.0287 + (z + 0.004) * -0.1014, z)))
    # dark face plate on the slope, with the readout opening
    plate = L.frame("plate", L.crect(0.102, 0.126, 0.006), L.crect(0.084, 0.032, 0.003, 0, 0.022), 0.003, mat="HF_Hull",
                    off=-0.0015)
    face = [plate]
    face.append(L.box("mullion", (0.003, 0.003, 0.032), (0, -0.0015, 0.022), mat="HF_Hull"))
    face.append(L.box("ledwell", (0.040, 0.0012, 0.009), (0, -0.0034, 0.050), mat="HF_Graphite", bev=0.0005))
    for sx in (-1, 1):                                   # key wells
        face.append(L.frame("well", L.crect(0.042, 0.028, 0.006, sx * 0.023, -0.016), L.crect(0.037, 0.023, 0.005, sx * 0.023, -0.016),
                            0.002, mat="HF_Graphite", off=-0.004))
        for z in (-0.056, 0.056):
            face.append(L.cyl("pscrew", 0.0026, 0.0016, 8, "Y", "HF_Graphite", loc=(sx * 0.044, -0.0034, z)))
    face.append(L.box("label", (0.060, 0.0008, 0.006), (0, -0.0033, -0.042), mat="HF_Graphite"))
    for f in face:
        on_face(f)
    p += face
    # drawer pocket in the vertical front strip
    p.append(L.box("pocket", (0.082, 0.0012, 0.030), (CON_X, -0.2078, -0.060), mat="HF_Carbon"))
    p.append(L.frame("pocketrim", L.crect(0.090, 0.038, 0.004, CON_X, -0.060), L.crect(0.082, 0.030, 0.002, CON_X, -0.060), 0.003,
                     mat="HF_Graphite", off=-0.2085))
    return L.join("Shell", p)


def readouts():
    out = []
    for sx, nm in ((-1, "Readout_Best"), (1, "Readout_Power")):
        r = L.box(nm, (0.0395, 0.0006, 0.031), (sx * 0.0212, -0.0004, 0.022), mat="HF_Carbon")
        on_face(r)
        lo, hi = L.bounds([r])
        L.set_origin(r, (lo + hi) / 2)
        out.append(r)
    led = on_face(L.box("StatusLed", (0.034, 0.0012, 0.0046), (0, -0.0042, 0.050), mat="HF_Emit_Cyan"))
    lo, hi = L.bounds([led])
    L.set_origin(led, (lo + hi) / 2)
    return out + [led]


def window_cover():
    c = [L.box("glass", (0.086, 0.0012, 0.034), (0, -0.0040, 0.022), mat="HF_Glass")]
    c.append(L.frame("bezel", L.crect(0.091, 0.039, 0.004, 0, 0.022), L.crect(0.085, 0.033, 0.003, 0, 0.022), 0.0024,
                     mat="HF_Graphite", off=-0.0042))
    for f in c:
        on_face(f)
    w = L.join("WindowCover", c)
    lo, hi = L.bounds([w])
    L.set_origin(w, (lo + hi) / 2)
    return w


def key_cap(sx=0, mat="HF_Bone", name="KeyCap", placed=True):
    """Shared key cap; pivot = centre of its underside, +local 'out of panel' is the press axis."""
    k = L.box("cap", (0.0355, 0.0075, 0.0215), (0, -0.0037, 0), mat=mat, bev=0.0032, segs=2)
    stem = L.box("stem", (0.020, 0.004, 0.010), (0, 0.002, 0), mat="HF_Graphite")
    k = L.join(name, [k, stem])
    if placed:
        L.xf(k, loc=(sx * 0.023, -0.0045, -0.016))
        on_face(k)
        L.set_origin(k, face_point((sx * 0.023, -0.0045, -0.016)))
    return k


def drawer(placed=True):
    """Tray 78 x 92 x 24 mm with an orange pull. Pivot = centre of the front face when closed."""
    yf = -0.2090 if placed else 0.0
    zc = -0.060 if placed else 0.0
    xc = CON_X if placed else 0.0
    d = []
    d.append(L.box("front", (0.0795, 0.004, 0.0275), (xc, yf - 0.002, zc), mat="HF_Graphite", bev=0.0012))
    d.append(L.box("pull", (0.036, 0.007, 0.009), (xc, yf - 0.0068, zc), mat="HF_Orange", bev=0.0026, segs=2))
    d.append(L.box("floor", (0.076, 0.092, 0.002), (xc, yf + 0.046, zc - 0.0115), mat="HF_Graphite"))
    for sx in (-1, 1):
        d.append(L.box("side", (0.002, 0.092, 0.018), (xc + sx * 0.037, yf + 0.046, zc - 0.0035), mat="HF_Graphite"))
    d.append(L.box("back", (0.076, 0.002, 0.018), (xc, yf + 0.091, zc - 0.0035), mat="HF_Graphite"))
    # volume slider track on the tray floor
    d.append(L.box("slot", (0.058, 0.006, 0.0012), (xc, yf + 0.030, zc - 0.0100), mat="HF_Carbon"))
    for i in range(11):
        d.append(L.box("tick", (0.0008, 0.004 if i % 5 == 0 else 0.0026, 0.0006), (xc - 0.025 + i * 0.005, yf + 0.0385, zc - 0.0102),
                       mat="HF_Bone"))
    for i, m in enumerate(("HF_Emit_Cyan", "HF_Carbon")):            # two toggle wells (palette / flashes)
        d.append(L.box("toggle", (0.016, 0.010, 0.0016), (xc - 0.015 + i * 0.030, yf + 0.064, zc - 0.0098), mat=m, bev=0.0005))
    dr = L.join("Drawer", d, origin=(xc, yf, zc))
    return dr


def slider_knob(placed=True):
    yf, zc, xc = (-0.2090, -0.060, CON_X) if placed else (0.0, 0.0, 0.0)
    k = L.loft("knob", [L.rsec(-0.006, 0.010, 0.0015, 0, 0.00075, ch=0.0005),
                        L.rsec(-0.0055, 0.0086, 0.006, 0, 0.003, ch=0.002, top=0.8),
                        L.rsec(0.0055, 0.0086, 0.006, 0, 0.003, ch=0.002, top=0.8),
                        L.rsec(0.006, 0.010, 0.0015, 0, 0.00075, ch=0.0005)], "HF_Orange")
    grip = L.box("grip", (0.0012, 0.008, 0.0012), (0, 0, 0.0062), mat="HF_Graphite")
    k = L.join("SliderKnob", [k, grip])
    piv = (xc, yf + 0.030, zc - 0.0094)
    L.xf(k, loc=piv)
    L.set_origin(k, piv)
    return k


# ----------------------------------------------------------------------------- D05
def pedestal_parts():
    z0 = PL_BOT - 0.004
    head = L.loft("Pedestal_Head", [L.rsec(0, 0.250, 0.150, -0.066, -0.110, ch=0.02),
                                    L.rsec(0.050, 0.150, 0.130, -0.030, -0.110, ch=0.02),
                                    L.rsec(0.085, 0.120, 0.120, 0.0, -0.110, ch=0.03)], "HF_Graphite")
    # the loft above was written along +Y; stand it up so its length runs down -Z
    L.xf(head, rot=(-90, 0, 0))                      # y -> -z, z -> y
    L.xf(head, loc=(0, 0, z0))
    L.bevel(head, 0.003, 1, 25)
    collar = L.cyl("collar", 0.070, 0.022, 8, "Z", "HF_Orange", loc=(0, -0.110, z0 - 0.096), bev=0.003)
    head = L.join("Pedestal_Head", [head, collar], origin=(0, -0.110, z0))
    col_top = z0 - 0.107
    col_len = ORIGIN_H + col_top - 0.16              # down to the base top
    col = L.cyl("col", 0.052, col_len, 8, "Z", "HF_Graphite", loc=(0, -0.110, col_top - col_len / 2))
    sleeve = L.cyl("sleeve", 0.058, 0.20, 8, "Z", "HF_Bone", loc=(0, -0.110, col_top - 0.16), bev=0.004)
    band = L.cyl("band", 0.060, 0.016, 8, "Z", "HF_Orange", loc=(0, -0.110, col_top - 0.285))
    col = L.join("Pedestal_Column", [col, sleeve, band], origin=(0, -0.110, col_top))
    zb = -ORIGIN_H
    base = [L.lathe("base", [(0, 0.16), (0.075, 0.16), (0.095, 0.11), (0.150, 0.075), (0.190, 0.045), (0.190, 0.0), (0, 0.0)], 8,
                    mat="HF_Graphite", closed=False)]
    base.append(L.lathe("basering", [(0.150, 0.045), (0.196, 0.045), (0.196, 0.062), (0.150, 0.075)], 8, mat="HF_Hull"))
    for k in range(4):
        fin = L.prism("fin", [(0.070, 0.0), (0.230, 0.0), (0.230, 0.030), (0.110, 0.150), (0.070, 0.150)], 0.030, "X", "HF_Graphite",
                      bev=0.004)
        L.xf(fin, rot=(0, 0, k * 90 + 45))
        base.append(fin)
        cap = L.box("fincap", (0.034, 0.050, 0.034), (0, 0.215, 0.017), mat="HF_Orange", bev=0.004)
        L.xf(cap, rot=(0, 0, k * 90 + 45))
        base.append(cap)
    for b in base:
        L.xf(b, rot=(0, 0, 22.5))
        L.xf(b, loc=(0, -0.110, zb))
    base = L.join("Pedestal_Base", base, origin=(0, -0.110, zb))
    return [head, col, base]


# ----------------------------------------------------------------------------- assets
def build_all():
    roots = []
    r = L.asset("D01_Cradle", [cradle_body()], "双轨托座。原点=停泊飞船原点(核心球心)。橙色 V 形托面贴合两侧尾舱，中部下挖")
    L.node("Dock", (0, 0, 0), r)
    roots.append(L.finish(r))
    r = L.asset("D02_ConsoleShell", [console_shell()] + readouts(),
                "飞行台外壳(底座+斜面仪表台)。Readout_Best / Readout_Power 为两个数字窗平面，StatusLed 独立；背部有维护盖")
    L.node("Panel_Center", FACE_C, r)
    roots.append(L.finish(r))
    r = L.asset("D03_KeyCap", [key_cap(placed=False)], "共用键帽 35.5×21.5 mm，枢轴=底面中心，沿 -Y 按下 2 mm；橙色键换材质 HF_Orange")
    roots.append(L.finish(r))
    r = L.asset("D03_Drawer", [drawer(False)], "设置抽屉，枢轴=闭合时面板中心，沿 -Y 拉出最多 0.07 m。内有音量滑轨与两个开关位")
    roots.append(L.finish(r))
    r = L.asset("D03_SliderKnob", [slider_knob(False)], "音量滑钮，枢轴=滑轨中心，沿 X ±0.025 m 移动")
    roots.append(L.finish(r))
    wc = window_cover()
    r = L.asset("D04_WindowCover", [wc], "仪表窗烟色罩(含石墨边框)，位置已对齐 D02 斜面")
    roots.append(L.finish(r))
    g = guide_light(1)
    g.location = (0, 0, 0)
    r = L.asset("D04_GuideLight", [g], "托槽导光条 84 mm，枢轴=中心；左右各一条，嵌在托槽外侧槽内")
    roots.append(L.finish(r))
    a = launch_arrow()
    a.location = (0, 0, 0)
    r = L.asset("D04_LaunchArrow", [a], "启动箭头(双折线)，独立网格，平放，指向 +Z(机身)")
    roots.append(L.finish(r))
    r = L.asset("D05_Pedestal", pedestal_parts(),
                "拓展: 落地底座。原点=停泊点；默认停泊点离地 %.2f m。Pedestal_Column 枢轴在顶端，可沿 Y 缩放适配高度" % ORIGIN_H)
    L.node("Floor", (0, -0.110, -ORIGIN_H), r)
    roots.append(L.finish(r))

    # one-prefab assembly
    dr, kn = drawer(), slider_knob()
    parts = [cradle_body(), console_shell()] + readouts() + [window_cover(), key_cap(-1, "HF_Bone", "Key_Settings"),
             key_cap(1, "HF_Orange", "Key_Menu"), dr, kn, guide_light(-1, "GuideLight_L"), guide_light(1, "GuideLight_R"),
             launch_arrow()]
    r = L.asset("D00_FlightDeck", parts, "飞行台整件(D01–D04 同一层级)。活动件: Key_Settings / Key_Menu / Drawer / SliderKnob / "
                                         "GuideLight_L/R / LaunchArrow / StatusLed / WindowCover")
    # the knob stays a direct child of the root: the FBX axis bake only holds for one level of
    # hierarchy. Re-parent it under Drawer in the Unity prefab so it rides with the drawer.
    L.node("Dock", (0, 0, 0), r)
    L.node("Panel_Center", FACE_C, r)
    roots.append(L.finish(r))
    return roots


if __name__ == "__main__":
    L.reset()
    roots = build_all()
    for r in roots:
        print("ASSET %-26s tris=%5d size=%s" % (r.name, L.STATS[r.name]["tris"], L.STATS[r.name]["size_m_unity_xyz"]))
    if "norender" not in sys.argv:
        L.studio()
        deck = roots[-1]
        ship = P.P01_kestrel("_fit_Kestrel", export=False)
        L.STATS.pop("_fit_Kestrel", None)
        files = [L.render([deck, ship], "D00__a", (205, 30), res=(1200, 900)),
                 L.render([deck, ship], "D00__b", (150, 24), res=(1200, 900)),
                 L.render([deck], "D00__c", (200, 34), res=(1200, 900)),
                 L.render([deck, ship], "D00__d", (180, 6), res=(1200, 900))]
        L.sheet("D00_FlightDeck", files)
        ped = [r for r in roots if r.name == "D05_Pedestal"][0]
        files = [L.render([deck, ship, ped], "D05__a", (205, 16), res=(900, 1200)),
                 L.render([deck, ship, ped], "D05__b", (140, 10), res=(900, 1200))]
        L.sheet("D05_Pedestal", files)
        small = [r for r in roots if r.name.startswith(("D03", "D04"))]
        for r in small:
            r.hide_render = False
        L.layout(small, gap=0.02)
        L.render(small, "D03_D04_Parts", (200, 40), res=(1200, 700))
        import bpy
        for o in L.members(ship):
            bpy.data.objects.remove(o, do_unlink=True)
        L.ASSETS.remove(ship)
    L.layout(roots, gap=0.12)
    L.save("HF_FlightDeck.blend")
