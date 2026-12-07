"""Shared conventions for the target fleet F01-F16 (art bible pages 09-13).

Every ship:
    * origin = centre of the hit sphere; the ship faces +Y (towards the player) in the authoring
      frame, so its muzzle / bright mouth is on the +Y side
    * `Chassis`   - the gunmetal skeleton that survives until the kill, holds the emissive mouth
    * `Armor 1..N` - enamel plates, each its own mesh with the pivot at its centroid so the runtime
      can scorch, crack and throw them individually (same naming as the existing FleetPBR models)
    * extra moving parts keep their own descriptive names (Jaw, Petal 1, Iris 3 ...), pivot = hinge
    * `Muzzle` (and `Muzzle 1..N` for multi-barrel ships) marker nodes
    * material slots: Enamel / EnamelLight / EnamelShadow / Gunmetal / Titanium / Rose (emissive)
      and Ceramic / Core for the boss - the names of the existing FleetPBR materials
"""
import hf_lib as L
from mathutils import Vector


def centre_pivot(ob):
    lo, hi = L.bounds([ob])
    L.set_origin(ob, (lo + hi) / 2)
    return ob


def fleet(name, hit_d, chassis, armor, moving=(), muzzles=((0, 0, 0),), note=""):
    """Assemble, name, export. hit_d = hit diameter in metres (2 x EnemyRadius)."""
    chassis.name = "Chassis"
    for i, a in enumerate(armor, 1):
        a.name = "Armor %d" % i
        centre_pivot(a)
    root = L.asset(name, [chassis] + list(armor) + list(moving), note)
    for i, m in enumerate(muzzles):
        L.node("Muzzle" if len(muzzles) == 1 else "Muzzle %d" % (i + 1), m, root, size=hit_d * 0.1)
    L.finish(root, smooth=22)   # low angle keeps the enamel facets crisp
    st = L.STATS[name]
    st["hit_diameter_m"] = hit_d
    lo, hi = L.bounds(L.meshes(root))
    far = max(Vector((x, y, z)).length for x in (lo.x, hi.x) for y in (lo.y, hi.y) for z in (lo.z, hi.z))
    ctr = (lo + hi) / 2
    print("FLEET %-18s tris=%5d size=%s  hit_d=%.2f  bbox/hit=%.2f  bbox centre offset=%s" % (
        name, st["tris"], st["size_m_unity_xyz"], hit_d, max(hi - lo) / hit_d, tuple(round(c, 3) for c in ctr)))
    return root


def preview(root, res=(960, 720)):
    """Front 3/4 (what the player sees), rear 3/4, side, straight front."""
    L.turnaround(root, views=((28, 16), (152, 26), (90, 4), (0.01, 2)), res=res)
