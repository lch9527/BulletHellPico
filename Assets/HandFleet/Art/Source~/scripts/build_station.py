"""Assembly check: builds the whole chamber from the kit and renders it from the player's eye.

Nothing is exported here. The result is blend/HF_Station_Assembly.blend (a layout reference for the
Unity scene) and previews/Station_*.png. Bay k sits at compass angle k * 22.5 deg, bay 0 straight
ahead (+Y). Floor top is z = 0 and the dock point (arena origin) is ORIGIN_H above it.
Run:  blender -b --python build_station.py
"""
import sys, os, importlib
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import bpy
from math import radians, sin, cos, atan2
from mathutils import Vector
import hf_lib as L

L.export_fbx = lambda root: None            # assembly only: never touch the exported FBX files
import build_environment as E
import build_player as P
import build_deck as D
import build_props as X
import build_fx as FX

R = 3.0
H0 = D.ORIGIN_H
EYE = Vector((0.0, -0.80, 1.50))
FLEET_MODULES = ("build_fleet_01", "build_fleet_A", "build_fleet_B", "build_fleet_C", "build_fleet_D")


def polar(r, a, z=0.0):
    return (r * sin(radians(a)), r * cos(radians(a)), z)


def inst(root, loc=(0, 0, 0), yaw=0.0, rot=None, scale=1.0, skip=()):
    """Linked copy of an asset hierarchy placed at loc and turned by compass yaw."""
    e = bpy.data.objects.new(root.name + "_i", None)
    bpy.context.scene.collection.objects.link(e)
    e.empty_display_size = 0.02
    e.location = loc
    e.rotation_euler = rot if rot else (0, 0, -radians(yaw))
    e.scale = (scale, scale, scale)
    mp = {root: e}
    todo = [o for o in root.children_recursive if o.get("part") not in skip]
    while todo:
        for o in list(todo):
            if o.parent in mp:
                c = o.copy()
                bpy.context.scene.collection.objects.link(c)
                c.parent = mp[o.parent]
                mp[o] = c
                todo.remove(o)
    return e


def by_name(roots):
    return {r.name: r for r in roots}


def build():
    L.reset()
    lib = {}
    lib.update(by_name(E.build_all()))
    lib.update(by_name(P.build_all()))
    lib.update(by_name(D.build_all()))
    lib.update(by_name(X.build_all()))
    lib.update(by_name(FX.build_all()))
    for mod in FLEET_MODULES:
        try:
            lib.update(by_name(importlib.import_module(mod).build_all()))
        except Exception as ex:            # fleet scripts that are not there yet are simply left out
            print("SKIP", mod, ex)
    originals = list(bpy.context.scene.objects)

    # ---- ring
    for k in range(16):
        a = k * 22.5
        inst(lib["E03_FloorSector"], yaw=a)
        inst(lib["E07_CeilingSector"], yaw=a)
        wall = {0: "E05_ScoreWindow", 3: "E04_ServiceDoor", 6: "E08_WallPanel_Service", 9: "E08_WallPanel_Service",
                11: "E08_WallPanel_Service"}.get(k, "E01_WallPanel")
        inst(lib[wall], polar(R, a), a, skip=("RecessBox",) if k == 0 else ())
        seam = a + 11.25
        ruler = inst(lib["E06_RulerStrip"], polar(R - 0.014, seam, 0.75), seam)
        if k not in (0, 3):
            inst(lib["E06_SignalLampHead"], polar(R - 0.024, a, 2.905), a)
        if 4 <= k <= 12:
            inst(lib["X07_CableTray"], yaw=a)
    inst(lib["X01_ObservationRoom"], polar(R, 0), 0)
    inst(lib["E03_FloorHub"])
    inst(lib["E07_CeilingCap"])
    for c in (0, 90, 180, 270):               # four arch groups, each spans three bays
        inst(lib["E02_ArchFoot_L"], yaw=c - 33.75)
        inst(lib["E02_ArchFoot_R"], yaw=c + 33.75)
        for d in (-22.5, 0, 22.5):
            inst(lib["E02_ArchBeam"], yaw=c + d)
    for a in (112.5, 247.5, 157.5, 202.5):
        inst(lib["E06_ServiceLamp"], polar(R - 0.024, a, 2.30), a)

    # ---- flight deck at the arena origin, ship lifted out of the cradle like the key art
    inst(lib["D00_FlightDeck"], (0, 0, H0))
    inst(lib["D05_Pedestal"], (0, 0, H0))
    inst(lib["P01_Kestrel"], (0.20, 0.06, H0 + 0.17), rot=(radians(6), radians(-14), radians(-8)))

    # ---- targets 2.0 - 2.6 m from the eye, facing the player, with a few beads in the air
    spots = [(-0.95, 1.55, 1.78), (0.78, 1.75, 1.42), (0.12, 2.05, 2.02), (-0.42, 1.9, 1.30), (1.25, 1.35, 1.95),
             (-1.35, 1.25, 1.40)]
    wave = ["F01_Sentry", "F09_Frigate", "F12_Battleship", "F02_Tumbler", "F06_Needle", "F01_Sentry"]
    for name, sp in zip([w for w in wave if w in lib], spots):
        d = EYE - Vector(sp)
        inst(lib[name], sp, rot=(0, 0, atan2(-d.x, d.y)))
    for sp in ((-0.42, 0.95, 1.62), (0.30, 1.30, 1.52), (0.55, 0.75, 1.72), (-0.15, 1.6, 1.86)):
        inst(lib["S02_Pulse"], sp, rot=(0, 0, radians(180)), scale=0.03)
    inst(lib["U01_Pickup"], (-0.55, 0.55, 1.40), yaw=30)

    # ---- serviced look: only beside and behind the player
    inst(lib["X05_Workbench"], polar(2.62, 180), 180)
    inst(lib["X08_WallLocker"], polar(2.78, 202.5), 202.5)
    inst(lib["X08_WallLocker"], polar(2.78, 213), 213)
    inst(lib["X02_ToolCart"], polar(2.25, 150), 135)
    inst(lib["X03_PartsCrate"], polar(2.45, 118), 118)
    inst(lib["X03_PartsCrate"], polar(2.45, 118, 0.305), 124)
    inst(lib["X03_PartsCrate"], polar(2.40, 104), 96)
    inst(lib["X04_CoolantCanister"], polar(2.45, 255), 250)
    inst(lib["X04_CoolantCanister"], polar(2.55, 262), 300)
    inst(lib["X06_DroneRack"], polar(2.72, 236), 236)
    for name, z in (("F03_Follower", 0.75), ("F01_Sentry", 1.20)):      # captured targets on the rack
        if name in lib:
            x, y, _ = polar(2.72 - 0.26, 236)
            inst(lib[name], (x, y, z + 0.06 + 0.035), 236 + 180)
    for o in originals:
        o.hide_render = True
        o.hide_viewport = True
    return lib


def light(kind, name, loc, power, color, size=1.0, target=None, spot=None):
    d = bpy.data.lights.new(name, kind)
    d.energy = power
    d.color = L.hexc(color)[:3]
    if kind == "AREA":
        d.shape = "DISK"
        d.size = size
    elif kind == "POINT":
        d.shadow_soft_size = size
    o = bpy.data.objects.new(name, d)
    bpy.context.scene.collection.objects.link(o)
    o.location = loc
    if target is not None:
        o.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    return o


def camera(name, loc, target, lens):
    cd = bpy.data.cameras.new(name)
    cd.lens = lens
    cd.clip_start = 0.02
    cd.clip_end = 50
    o = bpy.data.objects.new(name, cd)
    bpy.context.scene.collection.objects.link(o)
    o.location = loc
    o.rotation_euler = (Vector(target) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    return o


def shoot(cam, name, res, hide=()):
    sc = bpy.context.scene
    sc.camera = cam
    sc.render.resolution_x, sc.render.resolution_y = res
    hidden = []
    for o in sc.objects:
        if not o.hide_render and any(h in o.name for h in hide):
            o.hide_render = True
            hidden.append(o)
    sc.render.filepath = os.path.join(L.DIRS["previews"], name + ".png")
    bpy.ops.render.render(write_still=True)
    for o in hidden:
        o.hide_render = False


if __name__ == "__main__":
    build()
    L.studio(samples=160)
    for o in L.studio_objects():
        o.hide_render = True
    sc = bpy.context.scene
    sc.cycles.max_bounces = 6
    try:
        sc.view_settings.view_transform = "Filmic"
        sc.view_settings.look = "Medium High Contrast"
    except Exception:
        pass
    sc.view_settings.exposure = 0.9
    bg = sc.world.node_tree.nodes["Background"]
    bg.inputs[0].default_value = L.hexc("#2A3A4C")
    bg.inputs[1].default_value = 0.22
    for m, e in (("HF_Emit_Warm", 9.0), ("HF_Emit_Cyan", 2.4), ("HF_Emit_Rose", 3.0), ("Rose", 3.0), ("HF_Emit_Engine", 4.0),
                 ("HF_Emit_Amber", 3.0), ("HF_Emit_Lime", 2.6)):
        if m in bpy.data.materials:
            bpy.data.materials[m].node_tree.nodes["Principled BSDF"].inputs["Emission Strength"].default_value = e
    light("AREA", "Key", (0, 0, 3.39), 300, "#FFDDB8", 1.1, (0, 0, 0))            # one wide warm key under the cap
    light("AREA", "DeckFill", (0.2, -1.4, 2.7), 40, "#FFE8D0", 1.5, (0.1, 0.1, 1.1))
    light("AREA", "CoolBounce", (-2.2, -1.2, 1.4), 110, "#86AEEA", 2.0, (0.5, 2.9, 1.5))
    eye = camera("Cam_Eye", EYE, (0.10, 2.4, 1.50), 17)
    shoot(eye, "Station_PlayerView", (1800, 1100))
    wide = camera("Cam_Deck", (-0.62, -1.05, 1.62), (0.25, 1.2, 1.25), 24)
    shoot(wide, "Station_DeckView", (1800, 1100))
    back = camera("Cam_Back", (0.0, 1.35, 1.55), (0.0, -2.6, 1.15), 15)
    shoot(back, "Station_BehindPlayer", (1800, 1100))
    top = camera("Cam_Cutaway", (0.0, -5.4, 7.6), (0, 0.15, 0.9), 34)
    shoot(top, "Station_Cutaway", (1600, 1200), hide=("E07_", "X07_"))
    bpy.ops.wm.save_as_mainfile(filepath=os.path.join(L.DIRS["blend"], "HF_Station_Assembly.blend"), compress=True)
