"""Scale check: the Kestrel and the whole target fleet F01-F16 side by side at true size.

Renders previews/Fleet_Lineup.png and previews/Fleet_Lineup_Front.png. Nothing is exported or saved.
Run:  blender -b --python build_lineup.py
"""
import sys, os, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
import hf_lib as L

L.export_fbx = lambda root: None            # scale check only: never touch the exported FBX files
import build_player as P

FLEET_MODULES = ("build_fleet_01", "build_fleet_A", "build_fleet_B", "build_fleet_C", "build_fleet_D")

if __name__ == "__main__":
    L.reset()
    ships = []
    for mod in FLEET_MODULES:
        ships += importlib.import_module(mod).build_all()
    ships.sort(key=lambda r: r.name)
    kestrel = [r for r in P.build_all() if r.name == "P01_Kestrel"]
    keep = set()
    for r in ships + kestrel:
        keep.update(L.members(r))
    for o in list(bpy.context.scene.objects):
        if o not in keep:
            bpy.data.objects.remove(o)
    kestrel[0].rotation_euler = (0, 0, 3.14159265)      # the player ship faces the fleet
    L.layout(kestrel + ships, gap=0.13, row_width=2.1)
    L.studio(samples=64)
    L.render(kestrel + ships, "Fleet_Lineup", (14, 48), margin=1.04, res=(2400, 1350))
    L.render(kestrel + ships, "Fleet_Lineup_Front", (0.01, 12), margin=1.04, res=(2400, 1100))
