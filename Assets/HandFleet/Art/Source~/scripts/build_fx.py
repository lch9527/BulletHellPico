"""U01 pickup, the twelve shot shapes and the lock / warp / beam / debris meshes (art bible pages 14-15).

The runtime keeps drawing these procedurally; the meshes are the authored version of the same
outlines so the art can be swapped in without changing a hit size.
    * shots (S01-S12) travel along +Y, origin = centre of the dangerous volume, and are normalised
      so the dangerous extent has DIAMETER 1 - scale the object by the shot diameter in metres
    * U01 / U02 are real size (pickup sweep radius 4 cm)
    * FX frames and rings are normalised to a unit box / unit radius
Run:  blender -b --python build_fx.py [-- norender]
"""
import sys, os
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy, bmesh, random
import hf_lib as L
from mathutils import Vector

L.PALETTE["HF_Shield"] = ("#61DDE5", 0.0, 0.25, 0.35, 0.28)
ROSE, CYAN = "HF_Emit_Rose", "HF_Emit_Cyan"


def spindle(name, prof, segs, mat, scale=None):
    """Solid of revolution about the travel axis (+Y). prof = (radius, y) from tail to nose."""
    o = L.lathe(name, prof, segs, mat=mat, closed=False, axis="Y")
    if scale:
        L.xf(o, scale=scale)
    return o


def shot(code, name, parts, note, smooth=40):
    body = L.join("Body", parts) if isinstance(parts, list) else parts
    body.name = "Body"
    root = L.asset("%s_%s" % (code, name), [body], note)
    return L.finish(root, smooth=smooth)


def shots():
    out = []
    # S01 BOLT - friendly: cyan-white front core, forked tail
    core = spindle("core", [(0, -0.35), (0.20, -0.10), (0.24, 0.20), (0, 0.80)], 8, CYAN)
    forks = []
    for sx in (-1, 1):
        f = L.loft("fork", [L.rsec(-0.20, 0.13, 0.09, sx * 0.10, 0, ch=0.02), L.rsec(-0.80, 0.07, 0.05, sx * 0.24, 0, ch=0.012),
                            L.rsec(-1.25, 0.012, 0.012, sx * 0.30, 0, ch=0.003)], CYAN)
        forks.append(f)
    out.append(shot("S01", "Bolt", [core] + forks, "友方弹 BOLT：青白前芯 + 分叉尾迹"))
    # S02 PULSE - compact slug
    out.append(shot("S02", "Pulse", spindle("p", [(0, -0.42), (0.36, -0.36), (0.50, -0.10), (0.50, 0.12), (0.30, 0.42), (0, 0.55)], 10, ROSE),
                    "脉冲 PULSE：哨兵/护卫舰的紧凑弹头"))
    # S03 DART - needle
    out.append(shot("S03", "Dart", spindle("d", [(0, -1.1), (0.16, -0.75), (0.20, 0.10), (0, 1.5)], 6, ROSE),
                    "针弹 DART：针刺机与首阶段 Boss", smooth=25))
    # S04 BEAD - solid bead
    out.append(shot("S04", "Bead", L.ico("b", 0.5, 2, ROSE), "珠弹 BEAD：实心珠，编出带缺口的环阵", smooth=60))
    # S05 SLIVER - thin flake
    sl = L.loft("s", [L.rsec(-0.90, 0.02, 0.01, 0, 0, ch=0.003), L.rsec(-0.25, 0.50, 0.11, 0, 0, ch=0.03),
                      L.rsec(0.20, 0.42, 0.09, 0, 0, ch=0.03), L.rsec(1.0, 0.02, 0.01, 0, 0, ch=0.003)], ROSE)
    out.append(shot("S05", "Sliver", sl, "薄片 SLIVER：末阶段 Boss 的五路扇片", smooth=25))
    # S06 SEED - seed / teardrop, fat end forward
    out.append(shot("S06", "Seed", spindle("s", [(0, -0.85), (0.14, -0.55), (0.36, -0.10), (0.50, 0.25), (0.42, 0.52), (0.18, 0.68), (0, 0.72)],
                                           10, ROSE, (1, 1, 0.82)), "种弹 SEED：散种机的六枚种形弹头", smooth=50))
    # S07 SIGHT - hair-thin shaft with a small bright tip
    shaft = spindle("shaft", [(0, -3.0), (0.07, -2.6), (0.07, 0.30), (0, 0.34)], 6, ROSE)
    tip = L.ico("tip", 0.22, 1, ROSE, loc=(0, 0.42, 0))
    out.append(shot("S07", "Sight", [shaft, tip], "狙击弹 SIGHT：极细长轴 + 小而亮的弹尖"))
    # S08 BAR - upright slot, same shape as the battleship's seven ports
    out.append(shot("S08", "Bar", L.box("b", (0.30, 0.36, 1.0), mat=ROSE, bev=0.10), "栅弹 BAR：战列舰七路等向平射", smooth=25))
    # S09 SKIP - head followed by three shrinking dots
    sk = [L.ico("h", 0.5, 2, ROSE)]
    for r, y in ((0.30, -0.95), (0.21, -1.62), (0.13, -2.10)):
        sk.append(L.ico("dot", r, 1, ROSE, loc=(0, y, 0)))
    out.append(shot("S09", "Skip", sk, "跳点弹 SKIP：主弹后跟三个渐小尾点", smooth=60))
    # S10 PETAL - wide flat petal
    pe = L.loft("p", [L.rsec(-0.55, 0.10, 0.04, 0, 0, ch=0.01), L.rsec(-0.20, 0.72, 0.16, 0, 0, ch=0.05), L.rsec(0.12, 1.0, 0.20, 0, 0, ch=0.07),
                      L.rsec(0.40, 0.70, 0.14, 0, 0, ch=0.05), L.rsec(0.60, 0.10, 0.03, 0, 0, ch=0.01)], ROSE)
    out.append(shot("S10", "Petal", pe, "瓣弹 PETAL：三枚宽扁花瓣横向散开", smooth=30))
    # S11 TILE - square frame; the thin face is a second mesh that is switched on with the pulse
    fr = L.frame("Frame", L.crect(1.0, 1.0, 0.08), L.crect(0.84, 0.84, 0.05), 0.07, mat="HF_Emit_Amber")
    fill = L.box("Fill", (0.84, 0.02, 0.84), mat=ROSE)
    root = L.asset("S11_Tile", [fr, fill], "方块脉冲 TILE：Frame=0.72 s 预告框(琥珀)，Fill=0.14 s 脉冲时补的薄面(玫红)。面朝 ±Y")
    out.append(L.finish(root, smooth=25))
    # S12 RING - open ring, about 80 degrees missing; gap at the bottom
    ring = L.lathe("r", [(0.44 + 0.06 * c, 0.06 * s) for c, s in ((1, 0), (0.5, 0.87), (-0.5, 0.87), (-1, 0), (-0.5, -0.87), (0.5, -0.87))],
                   28, 180 + 40, 180 + 320, ROSE)
    L.xf(ring, rot=(90, 0, 0))             # stand the ring up so it faces along the travel axis
    out.append(shot("S12", "Ring", ring, "开口环 RING：危险在环缘，约 80° 缺口(朝下)与中心可穿；钟罩机"))
    return out


def U01_pickup():
    """Two crossed narrow rhombus frames around one empty centre."""
    def diamond(h, w):
        return [(0, -h), (w, 0), (0, h), (-w, 0)]
    a = L.frame("a", diamond(0.036, 0.022), diamond(0.0285, 0.0158), 0.0046, mat="HF_Emit_Lime")
    b = L.frame("b", diamond(0.036, 0.022), diamond(0.0285, 0.0158), 0.0046, "X", "HF_Emit_Lime")
    body = L.join("Body", [a, b])
    root = L.asset("U01_Pickup", [body], "黄绿镂空升级环：两道相交窄菱框，高 72 mm，适配拾取扫掠半径 4 cm；绕 Y(竖轴)自转")
    return L.finish(root, smooth=20)


def U02_energy():
    c = L.lathe("c", [(0, -0.013), (0.0075, -0.006), (0.0075, 0.006), (0, 0.013)], 6, mat=CYAN, closed=False)
    band = L.lathe("band", [(0.0070, -0.0022), (0.0086, -0.0022), (0.0086, 0.0022), (0.0070, 0.0022)], 6, mat="HF_Graphite")
    root = L.asset("U02_EnergyDrop", [L.join("Body", [c, band])], "拓展: 能量掉落物(手势战役)，青色六棱晶 + 石墨箍，高 26 mm")
    return L.finish(root, smooth=20)


def FX01_lock():
    """Four corner brackets of a unit square facing -Y; each corner is its own object so they can close in."""
    parts = []
    for i, (sx, sz) in enumerate(((-1, 1), (1, 1), (1, -1), (-1, -1)), 1):
        pts = [(0, 0), (0.30, 0), (0.30, 0.045), (0.045, 0.045), (0.045, 0.30), (0, 0.30)]
        c = L.prism("Corner %d" % i, [(sx * (0.5 - x), sz * (0.5 - z)) for x, z in pts], 0.02, mat=CYAN)
        L.set_origin(c, (sx * 0.5, 0, sz * 0.5))
        parts.append(c)
    dot = L.ico("AimDot", 0.035, 1, CYAN)
    root = L.asset("FX01_LockFrame", parts + [dot], "青白四角锁定框：单位方框(边长 1)，四角独立可收拢；AimDot=瞄线终点亮点")
    return L.finish(root, smooth=25)


def FX02_warp():
    def flat_ring(name, r, w):
        o = L.lathe(name, [(r - w, -0.01), (r, -0.01), (r, 0.01), (r - w, 0.01)], 48, mat="HF_Emit_Violet")
        L.xf(o, rot=(90, 0, 0))
        return o
    outer = flat_ring("Ring_Outer", 1.0, 0.045)
    inner = flat_ring("Ring_Inner", 0.42, 0.045)
    ticks = []
    for k in range(4):
        t = L.box("tick", (0.03, 0.02, 0.14), (0, 0, 1.0 + 0.05), mat="HF_Emit_Violet")
        L.xf(t, rot=(0, k * 90 + 45, 0))
        ticks.append(t)
    outer = L.join("Ring_Outer", [outer] + ticks)
    root = L.asset("FX02_WarpRings", [outer, inner], "紫色跃迁预告：外环(半径 1)收缩、内环扩张、相向运动后相遇；两环独立，面朝 ±Y")
    return L.finish(root, smooth=30)


def FX03_beam():
    beam = L.cyl("Beam", 0.5, 1.0, 8, "Y", ROSE, loc=(0, 0.5, 0))
    warn = L.cyl("WarningLine", 0.5, 1.0, 4, "Y", "HF_Emit_Amber", loc=(0, 0.5, 0))
    L.xf(warn, scale=(0.08, 1, 0.08))
    root = L.asset("FX03_LancerBeam", [beam, warn], "长矛机危险束：单位长度(+Y)、直径 1 的八棱柱；WarningLine=琥珀细预告线。原点在起点")
    return L.finish(root, smooth=50)


def FX04_debris():
    rnd = random.Random(16)
    parts = []
    for i in range(6):
        bm = bmesh.new()
        sx, sy, sz = rnd.uniform(0.012, 0.022), rnd.uniform(0.008, 0.016), rnd.uniform(0.003, 0.006)
        for _ in range(9):
            bm.verts.new((rnd.uniform(-sx, sx), rnd.uniform(-sy, sy), rnd.uniform(-sz, sz)))
        bmesh.ops.convex_hull(bm, input=bm.verts[:])
        bmesh.ops.recalc_face_normals(bm, faces=bm.faces[:])
        me = bpy.data.meshes.new("Shard %d" % (i + 1))
        bm.to_mesh(me)
        bm.free()
        o = L._link(bpy.data.objects.new("Shard %d" % (i + 1), me))
        me.materials.append(L.M("Enamel"))
        L.mat_faces(o, "Gunmetal", lambda p, n: n.z < -0.55)
        o.location = ((i % 3 - 1) * 0.05, (i // 3) * 0.045, 0)
        parts.append(o)
    root = L.asset("FX04_ArmorShards", parts, "击毁碎甲 6 片(通用补充；首选仍是复用真实舰体装甲片)，外搪瓷内枪灰")
    return L.finish(root, smooth=15)


def FX05_shield():
    o = L.ico("Dome", 1.0, 2, "HF_Shield")
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if v.co.y < -0.05], context="VERTS")
    bm.to_mesh(o.data)
    bm.free()
    root = L.asset("FX05_ShieldDome", [o], "拓展: 手势战役护盾罩(手背朝外)。半径 1 的前半球折面壳，单面，需双面/半透明材质")
    return L.finish(root, smooth=10)


def build_all():
    return [U01_pickup(), U02_energy()] + shots() + [FX01_lock(), FX02_warp(), FX03_beam(), FX04_debris(), FX05_shield()]


if __name__ == "__main__":
    L.reset()
    roots = build_all()
    for r in roots:
        print("ASSET %-26s tris=%5d size=%s" % (r.name, L.STATS[r.name]["tris"], L.STATS[r.name]["size_m_unity_xyz"]))
    if "norender" not in sys.argv:
        L.studio(bg="#232D38")
        shots_ = [r for r in roots if r.name.startswith("S")]
        files = [L.render([r], "Shots__%d" % i, (150, 30), res=(520, 400), margin=1.25) for i, r in enumerate(shots_)]
        L.sheet("S01-S12_Shots", files, 4)
        L.turnaround(roots[0], views=((30, 15), (0.01, 2), (90, 2), (60, 50)), res=(700, 700))
        fx = [r for r in roots if r.name.startswith("FX")]
        files = [L.render([r], "FX__%d" % i, (200, 20), res=(700, 700)) for i, r in enumerate(fx)] + \
                [L.render([roots[1]], "FX__u2", (30, 20), res=(700, 700))]
        L.sheet("FX_Meshes", files, 3)
    L.layout(roots, gap=0.3)
    L.save("HF_FX.blend")
