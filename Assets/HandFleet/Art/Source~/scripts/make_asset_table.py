"""Write ../ASSETS.md from manifest.json (plain Python, run by rebuild_all.py)."""
import json, os

SRC = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
GROUPS = [("E", "环境套件 Environment"), ("P", "玩家机 Player"), ("D", "飞行甲板 Flight deck"),
          ("F0", "目标舰队 Fleet"), ("F1", "目标舰队 Fleet"), ("U", "补给 Pickups"), ("S", "弹幕形状 Shots"),
          ("FX", "特效网格 FX"), ("X", "扩展道具 Props"), ("A", "小行星 Asteroids"), ("B", "Boss 战舰部件 Boss parts")]


def group(name):
    for key, title in sorted(GROUPS, key=lambda g: -len(g[0])):
        if name.startswith(key):
            return title
    return "其他"


def main():
    with open(os.path.join(SRC, "manifest.json"), encoding="utf-8") as f:
        data = json.load(f)
    out = ["# HandFleet 素材清单", "",
           "由 `scripts/make_asset_table.py` 根据 `manifest.json` 生成，不要手改。尺寸为 Unity 轴向 X × Y × Z（米）。", ""]
    order = []
    for _, title in GROUPS:
        if title not in order:
            order.append(title)
    total = 0
    for title in order:
        names = [n for n in sorted(data) if group(n) == title]
        if not names:
            continue
        out += ["## " + title, "", "| 资源 | 三角面 | 尺寸 (m) | 部件 | 挂点 | 材质槽 | 说明 |", "|---|---:|---|---|---|---|---|"]
        for n in names:
            a = data[n]
            total += a["tris"]
            size = " × ".join("%.3f" % v for v in a["size_m_unity_xyz"])
            parts = ", ".join(a.get("parts", {}))
            hit = a.get("hit_diameter_m")
            note = a.get("note", "").replace("|", "/").replace("\n", " ")
            if hit:
                note = "命中直径 %.2f m。%s" % (hit, note)
            out.append("| `%s` | %d | %s | %s | %s | %s | %s |" % (
                n, a["tris"], size, parts, ", ".join(a.get("nodes", [])) or "—", ", ".join(a.get("materials", [])), note))
        out.append("")
    out.insert(3, "共 %d 个资源，合计 %d 三角面。" % (len(data), total))
    out.insert(4, "")
    with open(os.path.join(SRC, "ASSETS.md"), "w", encoding="utf-8") as f:
        f.write("\n".join(out))
    print("ASSETS.md: %d assets, %d tris" % (len(data), total))


if __name__ == "__main__":
    main()
