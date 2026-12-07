"""F01 Sentry - the reference target ship (art bible page 09). Other fleet scripts follow this file.

哨兵: 宽额横缝与两块颊甲。横缝张开后射出单枚脉冲；受击时一侧颊甲先熏黑。判定直径 12 cm。
Run:  blender -b --python build_fleet_01.py [-- norender]
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import hf_lib as L
import hf_fleet as F


def F01_sentry():
    # ---- chassis: gunmetal core, the rose slit sits between the brow and the jaw
    c = [L.box("core", (0.064, 0.050, 0.026), (0, -0.002, -0.002), mat="Gunmetal", bev=0.004)]
    c.append(L.box("slit", (0.050, 0.004, 0.0065), (0, 0.0235, -0.0035), mat="Rose"))
    c.append(L.box("slitback", (0.056, 0.006, 0.012), (0, 0.0205, -0.0035), mat="Gunmetal"))
    c.append(L.box("spine", (0.018, 0.060, 0.010), (0, -0.008, 0.012), mat="Titanium", bev=0.002))
    for sx in (-1, 1):                               # shoulder joints and rear struts
        c.append(L.cyl("joint", 0.009, 0.014, 10, "Y", "Titanium", loc=(sx * 0.038, -0.004, -0.006)))
        c.append(L.box("strut", (0.008, 0.012, 0.030), (sx * 0.040, -0.022, -0.020), (22, 0, sx * -8), "Gunmetal", 0.0015))
        c.append(L.box("foot", (0.011, 0.020, 0.006), (sx * 0.042, -0.027, -0.035), (0, 0, 0), "Titanium", 0.0015))
    c.append(L.cyl("exhaust", 0.008, 0.010, 10, "Y", "Gunmetal", r2=0.011, loc=(0, -0.030, -0.002)))
    chassis = L.join("Chassis", c)

    # ---- jaw: drops 4 mm when the slit opens
    jaw = L.loft("Jaw", [L.rsec(0.012, 0.050, 0.010, 0, -0.0125, ch=0.003, top=1.0, bot=0.82),
                         L.rsec(0.030, 0.044, 0.008, 0, -0.0120, ch=0.003, top=1.0, bot=0.80)], "EnamelShadow")
    L.set_origin(jaw, (0, 0.012, -0.0075))

    # ---- armour
    # 1: crown - wide faceted forehead shield (three stacked sections)
    crown = L.loft("crown", [
        [(-0.036, -0.036, 0.008), (0.036, -0.036, 0.008), (0.044, -0.004, 0.006), (0.036, 0.032, 0.003), (-0.036, 0.032, 0.003), (-0.044, -0.004, 0.006)],
        [(-0.034, -0.034, 0.019), (0.034, -0.034, 0.019), (0.040, -0.004, 0.019), (0.033, 0.026, 0.015), (-0.033, 0.026, 0.015), (-0.040, -0.004, 0.019)],
        [(-0.022, -0.026, 0.027), (0.022, -0.026, 0.027), (0.026, -0.006, 0.027), (0.021, 0.012, 0.025), (-0.021, 0.012, 0.025), (-0.026, -0.006, 0.027)],
    ], "Enamel")
    L.mat_faces(crown, "EnamelLight", lambda p, n: n.z > 0.9)
    L.bevel(crown, 0.0012, 1, 20)
    # 2, 3: brow wings - flat plates that slope down and out from the crown
    wings = []
    for sx in (-1, 1):
        w = L.loft("wing", [
            [(sx * 0.040, -0.034, 0.016), (sx * 0.040, 0.028, 0.012), (sx * 0.040, 0.028, 0.004), (sx * 0.040, -0.034, 0.007)],
            [(sx * 0.071, -0.014, 0.003), (sx * 0.066, 0.020, 0.000), (sx * 0.066, 0.020, -0.006), (sx * 0.071, -0.014, -0.004)],
        ], "Enamel")
        L.mat_faces(w, "EnamelLight", lambda p, n: n.z > 0.6)
        L.mat_faces(w, "EnamelShadow", lambda p, n: n.z < -0.6)
        L.bevel(w, 0.0012, 1, 20)
        wings.append(w)
    # 4, 5: cheek plates hanging under the brow, canted outwards
    cheeks = []
    for sx in (-1, 1):
        ch = L.prism("cheek", [(-0.026, 0.012), (0.020, 0.012), (0.028, -0.006), (0.016, -0.030), (-0.018, -0.030), (-0.026, -0.010)],
                     0.008, "X", "Enamel", bev=0.0014)
        L.mat_faces(ch, "EnamelShadow", lambda p, n, sx=sx: n.x * sx < -0.5)
        L.xf(ch, rot=(0, sx * 24, sx * -10))
        L.xf(ch, loc=(sx * 0.052, 0.008, -0.014))
        cheeks.append(ch)
    # 6: rear cowl over the exhaust
    rear = L.loft("rear", [L.rsec(-0.040, 0.036, 0.016, 0, 0.004, ch=0.004, top=0.7),
                           L.rsec(-0.026, 0.050, 0.022, 0, 0.004, ch=0.005, top=0.8)], "EnamelShadow")
    L.bevel(rear, 0.001, 1, 20)

    return F.fleet("F01_Sentry", 0.12, chassis, [crown] + wings + cheeks + [rear], [jaw], [(0, 0.028, -0.0035)],
                   "哨兵 首现01。Jaw 下移 4 mm = 横缝张开；Armor 4/5 为左右颊甲")


def build_all():
    return [F01_sentry()]


if __name__ == "__main__":
    L.reset()
    roots = build_all()
    if "norender" not in sys.argv:
        L.studio()
        for r in roots:
            F.preview(r)
    L.layout(roots, gap=0.08)
    L.save("HF_Fleet_01.blend")
