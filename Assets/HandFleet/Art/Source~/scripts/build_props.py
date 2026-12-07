"""X01-X08: extension props that make the test chamber look serviced (not in the art bible register).

They belong at the sides and behind the player; the target zone in front stays empty.
Free-standing props: pivot = centre of the footprint on the floor, operating side faces -Y
(put the back against a wall).  X01 uses the E01 wall pivot, X07 the ring centre.
Run:  blender -b --python build_props.py [-- norender]
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hf_lib as L
import build_player as P
from math import sin, cos, radians

R, A = 3.0, 11.25


def X01_observation_room():
    """Lit room behind the E05 window. Same pivot as the window module; disable E05's RecessBox."""
    y0, y1, z0, z1, w = 0.13, 1.45, 1.78, 2.72, 1.7
    p = []
    p.append(L.box("floor", (w, y1 - y0, 0.04), (0, (y0 + y1) / 2, z0 - 0.02), mat="HF_Graphite"))
    p.append(L.box("ceil", (w, y1 - y0, 0.04), (0, (y0 + y1) / 2, z1 + 0.02), mat="HF_Hull"))
    p.append(L.box("back", (w, 0.04, z1 - z0), (0, y1 + 0.02, (z0 + z1) / 2), mat="HF_Hull"))
    for sx in (-1, 1):
        p.append(L.box("side", (0.04, y1 - y0, z1 - z0), (sx * (w / 2 + 0.02), (y0 + y1) / 2, (z0 + z1) / 2), mat="HF_Hull"))
    for x in (-0.45, 0.25):                                   # ceiling troffers - the warm light the player sees
        p.append(L.box("troffer", (0.36, 0.045, 0.012), (x, 0.75, z1 - 0.006), mat="HF_Emit_Warm"))
        p.append(L.box("troffer2", (0.36, 0.045, 0.012), (x + 0.1, 1.15, z1 - 0.006), mat="HF_Emit_Warm"))
    p.append(L.box("strip", (1.3, 0.012, 0.014), (0, y1 - 0.006, z1 - 0.16), mat="HF_Emit_Warm"))
    # console desk along the window with two small screens
    p.append(L.box("desk", (1.5, 0.30, 0.05), (0, 0.42, z0 + 0.34), mat="HF_Graphite", bev=0.01))
    for x, m in ((-0.48, "HF_Emit_Cyan"), (-0.18, "HF_Carbon"), (0.50, "HF_Emit_Cyan")):
        p.append(L.box("screen", (0.20, 0.02, 0.13), (x, 0.50, z0 + 0.46), (-14, 0, 0), m))
    # equipment racks on the back wall
    for x in (-0.62, -0.30, 0.56):
        p.append(L.box("rack", (0.26, 0.20, 0.70), (x, y1 - 0.10, z0 + 0.35), mat="HF_Hull", bev=0.01))
        p.append(L.box("rackled", (0.16, 0.006, 0.012), (x, y1 - 0.203, z0 + 0.60), mat="HF_Emit_Amber"))
    # robot arm reaching up (the silhouette in the concept window)
    ax = 0.18
    p.append(L.cyl("armbase", 0.08, 0.10, 12, "Z", "HF_Alloy", loc=(ax, 0.95, z0 + 0.05)))
    p.append(L.box("arm1", (0.07, 0.07, 0.46), (ax - 0.08, 0.95, z0 + 0.31), (0, -20, 0), "HF_Alloy", 0.012))
    p.append(L.cyl("elbow", 0.055, 0.09, 12, "Y", "HF_Orange", loc=(ax - 0.16, 0.95, z0 + 0.53)))
    p.append(L.box("arm2", (0.40, 0.055, 0.055), (ax + 0.02, 0.95, z0 + 0.60), (0, -22, 0), "HF_Alloy", 0.01))
    p.append(L.cyl("wrist", 0.04, 0.07, 12, "Y", "HF_Graphite", loc=(ax + 0.21, 0.95, z0 + 0.675)))
    p.append(L.box("tool", (0.05, 0.04, 0.12), (ax + 0.24, 0.95, z0 + 0.62), mat="HF_Graphite", bev=0.006))
    body = L.join("Body", p)
    root = L.asset("X01_ObservationRoom", [body], "拓展: 观察窗后的控制室(暖灯+机械臂剪影)。枢轴同 E01；启用时关闭 E05 的 RecessBox")
    return L.finish(root)


def X02_tool_cart():
    p = [L.box("body", (0.56, 0.38, 0.56), (0, 0, 0.44), mat="HF_Hull", bev=0.015)]
    p.append(L.box("top", (0.60, 0.42, 0.03), (0, 0, 0.735), mat="HF_Bone", bev=0.008))
    p.append(L.frame("toprim", L.crect(0.60, 0.42, 0.02), L.crect(0.56, 0.38, 0.012), 0.03, "Z", "HF_Bone", off=0.765))
    for i in range(4):
        z = 0.24 + i * 0.125
        p.append(L.box("drawer", (0.50, 0.012, 0.105), (0, -0.194, z), mat="HF_Graphite", bev=0.006))
        p.append(L.box("pull", (0.16, 0.014, 0.018), (0, -0.204, z + 0.025), mat="HF_Orange", bev=0.005))
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.append(L.cyl("wheel", 0.05, 0.03, 12, "X", "HF_Carbon", loc=(sx * 0.22, sy * 0.13, 0.05)))
            p.append(L.box("fork", (0.05, 0.03, 0.08), (sx * 0.22, sy * 0.13, 0.12), mat="HF_Graphite", bev=0.005))
    p.append(L.pipe("handle", [(0.30, -0.15, 0.62), (0.36, -0.15, 0.80), (0.36, 0.15, 0.80), (0.30, 0.15, 0.62)], 0.012, 8, "HF_Alloy"))
    # things left on the tray
    p.append(L.box("case", (0.20, 0.13, 0.05), (-0.14, 0.05, 0.775), (0, 0, 12), "HF_Orange", 0.008))
    p.append(L.cyl("can", 0.03, 0.09, 10, "Z", "HF_Bone", loc=(0.12, 0.08, 0.795)))
    p.append(L.box("wrench", (0.16, 0.022, 0.008), (0.06, -0.09, 0.754), (0, 0, -25), "HF_Alloy", 0.002))
    root = L.asset("X02_ToolCart", [L.join("Body", p)], "拓展: 检修工具车 0.6×0.42×0.8")
    return L.finish(root)


def X03_parts_crate():
    p = [L.box("box", (0.50, 0.36, 0.24), (0, 0, 0.13), mat="HF_Hull", bev=0.012)]
    p.append(L.box("lid", (0.52, 0.38, 0.05), (0, 0, 0.275), mat="HF_Bone", bev=0.01))
    for sx in (-1, 1):
        for sy in (-1, 1):
            p.append(L.box("corner", (0.05, 0.05, 0.30), (sx * 0.235, sy * 0.165, 0.15), mat="HF_Graphite", bev=0.008))
        p.append(L.box("latch", (0.05, 0.014, 0.07), (sx * 0.12, -0.184, 0.235), mat="HF_Orange", bev=0.004))
        p.append(L.pipe("grip", [(sx * 0.255, -0.06, 0.16), (sx * 0.285, -0.06, 0.16), (sx * 0.285, 0.06, 0.16), (sx * 0.255, 0.06, 0.16)],
                        0.008, 6, "HF_Alloy"))
    p.append(L.box("label", (0.14, 0.004, 0.07), (0, -0.181, 0.12), mat="HF_Bone"))
    p.append(L.box("stripe", (0.14, 0.005, 0.014), (0, -0.182, 0.145), mat="HF_Orange"))
    root = L.asset("X03_PartsCrate", [L.join("Body", p)], "拓展: 零件箱 0.52×0.38×0.30，可堆叠")
    return L.finish(root)


def X04_canister():
    p = [L.lathe("tank", [(0, 0.03), (0.105, 0.03), (0.115, 0.05), (0.115, 0.43), (0.10, 0.47), (0.05, 0.49), (0, 0.49)], 16,
                 mat="HF_Bone", closed=False)]
    p.append(L.lathe("band", [(0.114, 0.30), (0.119, 0.30), (0.119, 0.37), (0.114, 0.37)], 16, mat="HF_Orange"))
    p.append(L.lathe("foot", [(0, 0.0), (0.12, 0.0), (0.12, 0.035), (0, 0.035)], 16, mat="HF_Graphite", closed=False))
    p.append(L.cyl("neck", 0.04, 0.05, 12, "Z", "HF_Graphite", loc=(0, 0, 0.51)))
    p.append(L.cyl("valve", 0.055, 0.016, 8, "Z", "HF_Orange", loc=(0, 0, 0.545)))
    p.append(L.pipe("hose", [(0.04, 0, 0.52), (0.13, 0, 0.50), (0.16, 0, 0.38), (0.14, 0.02, 0.20)], 0.011, 8, "HF_Carbon", smooth=True))
    p.append(L.box("gauge", (0.05, 0.02, 0.05), (0, -0.115, 0.22), mat="HF_Graphite", bev=0.006))
    p.append(L.cyl("dial", 0.018, 0.006, 10, "Y", "HF_Bone", loc=(0, -0.127, 0.22)))
    root = L.asset("X04_CoolantCanister", [L.join("Body", p)], "拓展: 冷却剂罐(骨白+橙箍) 高 0.55，概念图左侧出现过")
    return L.finish(root, smooth=45)


def X05_workbench():
    p = [L.box("top", (1.20, 0.52, 0.045), (0, 0, 0.88), mat="HF_Bone", bev=0.01)]
    p.append(L.box("apron", (1.12, 0.46, 0.10), (0, 0, 0.81), mat="HF_Hull", bev=0.008))
    for sx in (-1, 1):
        p.append(L.frame("leg", L.crect(0.46, 0.80, 0.03, 0, 0.40), L.crect(0.36, 0.66, 0.02, 0, 0.42), 0.05, "X", "HF_Graphite",
                         bev=0.006, off=sx * 0.53))
    p.append(L.box("shelf", (1.04, 0.40, 0.03), (0, 0, 0.22), mat="HF_Hull", bev=0.006))
    p.append(L.box("backboard", (1.20, 0.03, 0.46), (0, 0.245, 1.13), mat="HF_Hull", bev=0.008))
    p.append(L.box("lamp", (0.80, 0.05, 0.02), (0, 0.20, 1.33), mat="HF_Graphite", bev=0.005))
    p.append(L.box("lampface", (0.74, 0.03, 0.004), (0, 0.19, 1.318), mat="HF_Emit_Warm"))
    for i in range(5):                                        # tool silhouettes on the pegboard
        p.append(L.box("tool", (0.03, 0.012, 0.14 + (i % 2) * 0.05), (-0.44 + i * 0.11, 0.224, 1.12), mat="HF_Alloy", bev=0.003))
    p.append(L.box("vise", (0.10, 0.12, 0.08), (0.48, -0.16, 0.94), mat="HF_Graphite", bev=0.01))
    p.append(L.box("visejaw", (0.10, 0.02, 0.05), (0.48, -0.235, 0.955), mat="HF_Orange", bev=0.004))
    # a spare Kestrel nacelle and spine on a little stand: the ship is serviced here
    stand = L.box("stand", (0.16, 0.20, 0.012), (-0.10, -0.04, 0.9085), mat="HF_Graphite", bev=0.003)
    p.append(stand)
    for sx in (-1, 1):
        p.append(L.box("post", (0.012, 0.012, 0.035), (-0.10 + sx * 0.05, -0.04, 0.93), mat="HF_Alloy"))
    cowl = P.cowl(1)
    cowl.location = (-0.10, -0.04, 0.975)
    p.append(cowl)
    sp = P.spine(1)
    L.xf(sp, rot=(0, 0, 70))
    L.xf(sp, loc=(-0.36, -0.10, 0.916))
    p.append(sp)
    p.append(L.box("tray", (0.22, 0.14, 0.02), (0.20, -0.05, 0.9125), mat="HF_Graphite", bev=0.004))
    for i in range(3):
        p.append(L.cyl("bolt", 0.012, 0.02, 6, "Z", "HF_Alloy", loc=(0.14 + i * 0.05, -0.05 + (i % 2) * 0.03, 0.93)))
    root = L.asset("X05_Workbench", [L.join("Body", p)], "拓展: 检修工作台 1.2×0.52，台面放着备用尾舱和机脊")
    return L.finish(root)


def X06_drone_rack():
    p = [L.box("rail", (0.06, 0.05, 1.50), (0, 0.0, 1.05), mat="HF_Graphite", bev=0.01)]
    p.append(L.box("foot", (0.36, 0.30, 0.04), (0, -0.08, 0.02), mat="HF_Graphite", bev=0.01))
    p.append(L.box("mast", (0.06, 0.05, 0.30), (0, 0.0, 0.17), mat="HF_Graphite"))
    for i, z in enumerate((0.75, 1.20, 1.65)):
        p.append(L.box("arm", (0.05, 0.22, 0.04), (0, -0.13, z), mat="HF_Alloy", bev=0.008))
        p.append(L.frame("cradle", L.crect(0.20, 0.14, 0.03, 0, -0.26), L.crect(0.15, 0.09, 0.02, 0, -0.26), 0.02, "Z", "HF_Orange",
                         bev=0.004, off=z + 0.01))
        p.append(L.box("tag", (0.07, 0.006, 0.03), (0, -0.028, z + 0.07), mat="HF_Bone"))
        p.append(L.box("led", (0.02, 0.006, 0.008), (0, -0.029, z + 0.11), mat="HF_Emit_Amber" if i else "HF_Emit_Cyan"))
    root = L.asset("X06_DroneRack", [L.join("Body", p)], "拓展: 靶机挂架(3 个橙色托环，托环内径 15×9 cm 可放停机的哨兵)")
    for i, z in enumerate((0.75, 1.20, 1.65)):
        L.node("Slot %d" % (i + 1), (0, -0.26, z + 0.06), root)
    return L.finish(root)


def X07_cable_tray():
    p = []
    r0, r1, z = 2.80, 2.96, 2.42
    p.append(L.lathe("tray", [(r0, z), (r1, z), (r1, z + 0.05), (r1 - 0.012, z + 0.05), (r1 - 0.012, z + 0.012), (r0 + 0.012, z + 0.012),
                              (r0 + 0.012, z + 0.05), (r0, z + 0.05)], 4, -A, A, mat="HF_Graphite"))
    for k, (rr, m, rad) in enumerate(((2.845, "HF_Carbon", 0.016), (2.885, "HF_Orange", 0.012), (2.920, "HF_Carbon", 0.014))):
        pts = [(rr * sin(radians(a)), rr * cos(radians(a)), z + 0.012 + rad) for a in (-A, -A / 2, 0, A / 2, A)]
        p.append(L.pipe("cable", pts, rad, 6, m))
    for a in (-A + 2.5, A - 2.5):
        b = L.box("bracket", (0.03, 0.20, 0.03), (0, 2.90, z - 0.015), mat="HF_Alloy", bev=0.004)
        L.xf(b, rot=(0, 0, -a))
        p.append(b)
    root = L.asset("X07_CableTray", [L.join("Body", p)], "拓展: 线缆桥架 22.5° 弧段，枢轴=环心地面，贴墙高 2.42 m")
    return L.finish(root)


def X08_locker():
    p = [L.box("body", (0.50, 0.30, 1.80), (0, 0, 0.92), mat="HF_Hull", bev=0.012)]
    p.append(L.box("plinth", (0.46, 0.26, 0.04), (0, 0, 0.02), mat="HF_Graphite"))
    for sx in (-1, 1):
        p.append(L.box("door", (0.225, 0.014, 1.66), (sx * 0.118, -0.152, 0.93), mat="HF_Bone", bev=0.006))
        p.append(L.prism("press", [(x + sx * 0.118, zz + 0.93) for x, zz in L.crect(0.16, 1.40, 0.03)], 0.006, mat="HF_BoneShade",
                         off=-0.161))
        p.append(L.box("pull", (0.016, 0.02, 0.16), (sx * 0.022, -0.166, 1.0), mat="HF_Orange", bev=0.005))
        for i in range(4):
            p.append(L.box("vent", (0.11, 0.004, 0.008), (sx * 0.118, -0.165, 1.56 + i * 0.022), mat="HF_Carbon"))
    p.append(L.box("sign", (0.12, 0.006, 0.04), (0, -0.153, 1.80), mat="HF_Orange"))
    root = L.asset("X08_WallLocker", [L.join("Body", p)], "拓展: 靠墙储物柜 0.5×0.3×1.84")
    return L.finish(root)


BUILDERS = [X01_observation_room, X02_tool_cart, X03_parts_crate, X04_canister, X05_workbench, X06_drone_rack, X07_cable_tray,
            X08_locker]


def build_all():
    return [b() for b in BUILDERS]


if __name__ == "__main__":
    L.reset()
    roots = build_all()
    for r in roots:
        print("ASSET %-26s tris=%5d size=%s" % (r.name, L.STATS[r.name]["tris"], L.STATS[r.name]["size_m_unity_xyz"]))
    if "norender" not in sys.argv:
        L.studio()
        files = [L.render([r], "X__%d" % i, (205, 22), res=(800, 800)) for i, r in enumerate(roots)]
        L.sheet("X01-X08_Props", files, 4)
    L.layout(roots, gap=0.4)
    L.save("HF_Props.blend")
