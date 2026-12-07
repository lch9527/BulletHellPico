"""Launch pieces: what the station needs to open up and drop away when a flight starts.

    E07_CeilingPetal  one ceiling bay (sector plate + its wedge of the centre cap) on a hinge at the wall top.
                      The 16 petals swing up and out like a flower so the player can rise through the roof.
    E09_HullRim       outer skin of the ring wall with a top lip and running lights, seen from above in space.
    E11_LiftColumn    collar under the inner floor disc and four telescoping stages that extend while the
                      station sinks, so the player's platform always looks supported.

Same frame and conventions as build_environment.py (ring radius 3 m, floor top z = 0, bay 0 along +Y).
Run:  blender -b --python build_launch.py [-- norender]
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hf_lib as L
from build_environment import ring, polar, CEIL, A, SEG

HINGE = (0.0, 2.98, 3.03)      # petal hinge: bay centre, just inside the wall top


def E07_petal():
    plate = L.lathe("plate", CEIL, SEG, -A, A, mat="HF_Hull")
    L.mat_faces(plate, "HF_HullDark", lambda c, n: n.z < -0.2 and (c.x ** 2 + c.y ** 2) ** 0.5 < 1.7)
    p = [plate]
    rib = [(0.74, 3.498), (1.70, 3.421), (2.87, 3.031), (2.87, 2.955), (1.70, 3.345), (0.74, 3.44)]
    p.append(L.prism("rib", rib, 0.075, "X", "HF_Graphite", bev=0.008))
    p.append(ring("foldtrim", 1.66, 1.74, 3.395, 3.425, -A, A, "HF_Graphite", bev=0.004))
    for s in (-1, 1):
        p.append(L.lathe("coffer", [(1.90, 3.345), (2.72, 3.072), (2.72, 3.092), (1.90, 3.365)], 2, s * 2.2,
                         s * (A - 1.0), mat="HF_HullLight"))
    # this bay's wedge of the centre cap, so the cap opens with the petals instead of blocking the way up
    p.append(L.lathe("cap", [(0, 3.60), (0.74, 3.60), (0.74, 3.50), (0.66, 3.50), (0.66, 3.42), (0.30, 3.42),
                             (0.30, 3.36), (0, 3.36)], 2, -A, A, mat="HF_Graphite"))
    p.append(L.lathe("capring", [(0.30, 3.40), (0.345, 3.40), (0.345, 3.425), (0.30, 3.425)], 2, -A, A, mat="HF_Alloy"))
    p.append(L.lathe("capring2", [(0.615, 3.40), (0.66, 3.40), (0.66, 3.425), (0.615, 3.425)], 2, -A, A, mat="HF_Alloy"))
    lamp = L.lathe("lamp", [(0.345, 3.419), (0.615, 3.419), (0.615, 3.412), (0.345, 3.412)], 2, -A, A, mat="HF_Emit_Warm")
    # outside skin: two raised roof plates and an amber navigation light at the tip of the hinge end
    a = A - 0.8
    p.append(L.lathe("roof_out", [(2.90, 3.075), (1.74, 3.483), (1.74, 3.498), (2.90, 3.090)], 2, -a, a,
                     mat="HF_HullLight"))
    p.append(L.lathe("roof_in", [(1.66, 3.487), (0.80, 3.567), (0.80, 3.580), (1.66, 3.500)], 2, -a, a,
                     mat="HF_HullLight"))
    p.append(L.box("navbase", (0.07, 0.06, 0.03), (0, 2.76, 3.15), mat="HF_Graphite", bev=0.006))
    nav = L.box("nav", (0.045, 0.035, 0.02), (0, 2.76, 3.172), mat="HF_Emit_Amber", bev=0.004)
    body = L.join("Petal", p + [lamp, nav], origin=HINGE)
    root = L.asset("E07_CeilingPetal", [body],
                   "可开合顶盖瓣: 顶盖扇板 + 中心盖楔形 + 外侧屋面板/航行灯。Petal 枢轴=墙顶铰点(0, 2.98, 3.03)，"
                   "绕本地 X 轴转动即向上向外打开；16 瓣替代 E07_CeilingSector + E07_CeilingCap")
    return L.finish(root)


def E09_rim():
    n = 64
    p = [L.lathe("skin", [(3.10, -0.10), (3.18, -0.10), (3.18, 3.06), (3.10, 3.06)], n, mat="HF_Hull")]
    p.append(L.lathe("lip", [(3.10, 3.06), (3.27, 3.06), (3.27, 3.13), (3.10, 3.13)], n, mat="HF_Graphite", bev=0.01))
    p.append(L.lathe("band", [(3.18, 2.62), (3.205, 2.62), (3.205, 2.70), (3.18, 2.70)], n, mat="HF_HullLight"))
    p.append(L.lathe("foot", [(3.10, -0.10), (3.24, -0.10), (3.24, 0.08), (3.10, 0.08)], n, mat="HF_Graphite", bev=0.01))
    lights = []
    for k in range(16):
        ang = k * 22.5
        s = L.box("seam", (0.05, 0.03, 2.5), (0, 3.19, 1.33), mat="HF_Graphite")
        L.xf(s, rot=(0, 0, -(ang + 11.25)))
        p.append(s)
        run = L.box("run", (0.06, 0.02, 0.03), (0, 3.28, 3.095), mat="HF_Emit_Amber")
        L.xf(run, rot=(0, 0, -ang))
        low = L.box("low", (0.10, 0.02, 0.02), (0, 3.19, 0.35), mat="HF_Emit_Cyan")
        L.xf(low, rot=(0, 0, -(ang + 11.25)))
        lights += [run, low]
    body = L.join("Body", p + lights)
    root = L.asset("E09_HullRim", [body], "舱环外壳(r 3.10–3.27)，顶唇 + 外接缝 + 琥珀航行灯 + 青色低灯，枢轴=环心地面。"
                                         "太空里俯看站顶时用")
    return L.finish(root)


def E11_lift():
    n = 32
    c = [L.lathe("collar", [(1.20, -0.10), (1.465, -0.10), (1.465, -0.30), (1.38, -0.40), (1.20, -0.40)], n,
                 mat="HF_Graphite", bev=0.008)]
    c.append(L.lathe("hazard", [(1.466, -0.14), (1.478, -0.14), (1.478, -0.20), (1.466, -0.20)], n, mat="HF_Orange"))
    c.append(L.lathe("downlight", [(1.25, -0.401), (1.36, -0.401), (1.36, -0.395), (1.25, -0.395)], n,
                     mat="HF_Emit_Warm"))
    collar = L.join("Collar", c)
    stages = []
    for k in range(4):
        r, top, length = 1.15 - 0.12 * k, -0.30, 2.0
        s = [L.lathe("tube", [(r - 0.03, top), (r, top), (r, top - length), (r - 0.03, top - length)], n, mat="HF_Hull")]
        s.append(L.lathe("lip", [(r - 0.03, top - 0.06), (r + 0.025, top - 0.06), (r + 0.025, top), (r - 0.03, top)], n,
                         mat="HF_HullLight", bev=0.006))
        for g in range(1, 4):
            z = top - g * 0.5
            s.append(L.lathe("groove", [(r, z - 0.012), (r + 0.006, z - 0.012), (r + 0.006, z + 0.012), (r, z + 0.012)],
                             n, mat="HF_Graphite"))
        s.append(L.lathe("glow", [(r, top - length + 0.04), (r + 0.004, top - length + 0.04),
                                  (r + 0.004, top - length + 0.07), (r, top - length + 0.07)], n, mat="HF_Emit_Amber"))
        stages.append(L.join("Stage %d" % k, s, origin=(0, 0, top)))
    root = L.asset("E11_LiftColumn", [collar] + stages,
                   "升降柱: Collar 固定在内地板下沿(r 1.20–1.465)；Stage 0–3 伸缩筒各长 2 m，枢轴=筒顶(z -0.30)，"
                   "起飞时按下沉距离依次下移")
    return L.finish(root)


def build_all():
    return [E07_petal(), E09_rim(), E11_lift()]


if __name__ == "__main__":
    L.reset()
    roots = build_all()
    for r in roots:
        print("ASSET %-22s tris=%5d size=%s" % (r.name, L.STATS[r.name]["tris"], L.STATS[r.name]["size_m_unity_xyz"]))
    L.layout(roots, gap=0.4)
    L.save("HF_Launch.blend")
    if "norender" not in sys.argv:
        L.studio()
        for r in roots:
            L.turnaround(r, views=("hero", (150, 30), "side", "top"))
