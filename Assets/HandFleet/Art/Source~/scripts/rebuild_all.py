"""Rebuild every HandFleet art asset in order (plain Python, not run inside Blender).

    python rebuild_all.py              models + FBX + blends + preview renders (about 15 minutes)
    python rebuild_all.py norender     models + FBX + blends only (about 1 minute)
    python rebuild_all.py fleet_B fx   only the named modules

The modules run one after another because they all merge their numbers into manifest.json.
"""
import os, subprocess, sys, time

HERE = os.path.dirname(os.path.abspath(__file__))
BLENDER = os.environ.get("BLENDER", r"C:\Program Files\Blender Foundation\Blender 4.3\blender.exe")
MODULES = ["environment", "player", "deck", "fx", "props",
           "fleet_01", "fleet_A", "fleet_B", "fleet_C", "fleet_D", "launch",
           "lineup", "station"]          # the last two only render, they export nothing


def main():
    args = sys.argv[1:]
    norender = "norender" in args
    picked = [a for a in args if a != "norender"] or MODULES
    failed = []
    for m in picked:
        script = os.path.join(HERE, "build_%s.py" % m)
        if not os.path.exists(script):
            print("%-12s missing" % m)
            failed.append(m)
            continue
        if norender and m in ("lineup", "station"):
            continue
        cmd = [BLENDER, "-b", "--python", script] + (["--", "norender"] if norender else [])
        t = time.time()
        r = subprocess.run(cmd, cwd=HERE, capture_output=True, text=True, errors="replace")
        bad = r.returncode != 0 or "Traceback" in r.stdout or "Traceback" in r.stderr
        print("%-12s %s  %.0f s" % (m, "FAILED" if bad else "ok", time.time() - t))
        if bad:
            failed.append(m)
            print((r.stdout + r.stderr)[-3000:])
    subprocess.run([sys.executable, os.path.join(HERE, "make_asset_table.py")], cwd=HERE)
    blends = os.path.join(os.path.dirname(HERE), "blend")
    for f in os.listdir(blends):                 # Blender leaves a .blend1 backup on every re-save
        if f.endswith(".blend1"):
            os.remove(os.path.join(blends, f))
    print("failed: %s" % ", ".join(failed) if failed else "all built")
    return 1 if failed else 0


if __name__ == "__main__":
    sys.exit(main())
