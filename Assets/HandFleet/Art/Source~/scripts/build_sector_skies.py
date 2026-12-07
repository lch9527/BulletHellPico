"""HandFleet - three sector skybox panoramas (Blender 4.3, Cycles, headless).

Derived from build_skybox.py and keeps its conventions:
    Blender +Y = player forward, +Z up, +X right. The equirectangular camera sits at the origin
    looking along +Y, so the image centre is +Y (forward), the left quarter -X, the right quarter +X.
    Directions are (azimuth, elevation) in degrees, azimuth measured from +Y toward +X.

Unlike HF_SpaceSky the sky bodies here are not lit by a lamp: every planet / moon / rock is an
emission-only material that does its own Lambert term against a fixed light vector. That keeps the
render bounce-free (fast), lets each body have an art-directed phase, and keeps colours exact under
the Standard view transform.

Run:
    "C:\\Program Files\\Blender Foundation\\Blender 4.3\\blender.exe" -b --factory-startup ^
        --python build_sector_skies.py -- [--sky orbit,lunar,rift] [--res 4096] [--samples 20] [--skip-pano]

Outputs:
    Source~/textures/HF_Sky_Orbit.png  HF_Sky_Lunar.png  HF_Sky_Rift.png   4096x2048 8-bit sRGB RGB
    Source~/textures/HF_Sky_Sectors.json                                    light / ambient / fog hints
    Source~/previews/Sky_<Name>_Panorama.png (2048x1024) and Sky_<Name>_Front.png (90 deg HFOV, forward)
"""
import bpy, os, sys, math, time, argparse, json, random
from math import radians, degrees, sin, cos, pi
from mathutils import Vector, Quaternion
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.dirname(HERE)

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ap = argparse.ArgumentParser()
ap.add_argument("--sky", default="orbit,lunar,rift")
ap.add_argument("--res", type=int, default=4096)
ap.add_argument("--samples", type=int, default=48)
ap.add_argument("--skip-pano", action="store_true")
ARGS = ap.parse_args(argv)

TEX_DIR, PREV_DIR = os.path.join(SRC, "textures"), os.path.join(SRC, "previews")
os.makedirs(TEX_DIR, exist_ok=True)
os.makedirs(PREV_DIR, exist_ok=True)
PX = 2 * pi / ARGS.res          # one pixel of the panorama, in radians


def az_el(az, el):
    a, e = radians(az), radians(el)
    return Vector((cos(e) * sin(a), cos(e) * cos(a), sin(e)))


def lin(hexstr):
    h = hexstr.lstrip("#")
    out = []
    for i in (0, 2, 4):
        c = int(h[i:i + 2], 16) / 255.0
        out.append(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4)
    return tuple(out)


# ----------------------------------------------------------------------------- node helper (as build_skybox.py)
class NB:
    VEC_OUT_VALUE = {"DOT_PRODUCT", "DISTANCE", "LENGTH"}

    def __init__(self, nt):
        self.nt = nt
        for n in list(nt.nodes):
            nt.nodes.remove(n)

    def new(self, t, **kw):
        n = self.nt.nodes.new(t)
        for k, v in kw.items():
            setattr(n, k, v)
        return n

    def set(self, sock, v):
        if isinstance(v, bpy.types.NodeSocket):
            self.nt.links.new(v, sock)
            return
        if isinstance(v, Vector):
            v = tuple(v)
        if sock.type == "VECTOR" and isinstance(v, (int, float)):
            v = (float(v),) * 3
        if sock.type == "RGBA" and len(v) == 3:
            v = tuple(v) + (1.0,)
        sock.default_value = v

    def m(self, op, a, b=0.0, c=0.0):
        n = self.new("ShaderNodeMath", operation=op)
        self.set(n.inputs[0], a)
        self.set(n.inputs[1], b)
        self.set(n.inputs[2], c)
        return n.outputs[0]

    def v(self, op, a, b=None, s=None):
        n = self.new("ShaderNodeVectorMath", operation=op)
        self.set(n.inputs[0], a)
        if b is not None:
            self.set(n.inputs[1], b)
        if s is not None:
            self.set(n.inputs["Scale"], s)
        return n.outputs["Value"] if op in self.VEC_OUT_VALUE else n.outputs["Vector"]

    def add(self, a, b): return self.m("ADD", a, b)
    def sub(self, a, b): return self.m("SUBTRACT", a, b)
    def mul(self, a, b): return self.m("MULTIPLY", a, b)
    def vadd(self, a, b): return self.v("ADD", a, b)
    def vscale(self, a, s): return self.v("SCALE", a, s=s)
    def dot(self, a, b): return self.v("DOT_PRODUCT", a, b)
    def vmul(self, a, b): return self.v("MULTIPLY", a, b)

    def smooth(self, x, lo, hi):
        n = self.new("ShaderNodeMapRange", interpolation_type="SMOOTHSTEP")
        self.set(n.inputs["Value"], x)
        n.inputs["From Min"].default_value = lo
        n.inputs["From Max"].default_value = hi
        return n.outputs["Result"]

    def gauss(self, x, sigma):
        if isinstance(sigma, (int, float)):
            q = self.mul(self.mul(x, x), -0.5 / (sigma * sigma))
        else:
            r = self.m("DIVIDE", x, sigma)
            q = self.mul(self.mul(r, r), -0.5)
        return self.m("EXPONENT", q)

    def expo(self, x, scale):
        """exp(-x / scale)"""
        return self.m("EXPONENT", self.mul(x, -1.0 / scale))

    def noise(self, vec, scale, detail=4.0, rough=0.5, w=0.0):
        n = self.new("ShaderNodeTexNoise", noise_dimensions="4D")
        self.set(n.inputs["Vector"], vec)
        n.inputs["W"].default_value = w
        n.inputs["Scale"].default_value = scale
        n.inputs["Detail"].default_value = detail
        n.inputs["Roughness"].default_value = rough
        return n

    def noise1(self, w, scale, detail=4.0, rough=0.5):
        n = self.new("ShaderNodeTexNoise", noise_dimensions="1D")
        self.set(n.inputs["W"], w)
        n.inputs["Scale"].default_value = scale
        n.inputs["Detail"].default_value = detail
        n.inputs["Roughness"].default_value = rough
        return n.outputs["Fac"]

    def rotate(self, vec, euler_deg):
        n = self.new("ShaderNodeVectorRotate", rotation_type="EULER_XYZ")
        self.set(n.inputs["Vector"], vec)
        n.inputs["Rotation"].default_value = tuple(radians(a) for a in euler_deg)
        return n.outputs["Vector"]

    def ramp(self, x, stops):
        n = self.new("ShaderNodeValToRGB")
        self.set(n.inputs["Fac"], x)
        els = n.color_ramp.elements
        while len(els) > len(stops):
            els.remove(els[-1])
        while len(els) < len(stops):
            els.new(0.5)
        for e, (pos, col) in zip(els, stops):
            e.position = pos
            e.color = tuple(col) + (1.0,)
        return n.outputs["Color"]

    def vmix(self, a, b, f):
        return self.vadd(a, self.vscale(self.v("SUBTRACT", b, a), f))

    def angle(self, d, c):
        """angle (rad) between unit vectors d and constant c"""
        return self.m("ARCCOSINE", self.m("MINIMUM", self.m("MAXIMUM", self.dot(d, c), -1.0), 1.0))

    def voronoi(self, vec, scale):
        n = self.new("ShaderNodeTexVoronoi", voronoi_dimensions="3D", feature="F1", distance="EUCLIDEAN")
        self.set(n.inputs["Vector"], vec)
        n.inputs["Scale"].default_value = scale
        n.inputs["Detail"].default_value = 0.0
        n.inputs["Randomness"].default_value = 1.0
        return n

    def sepxyz(self, vec):
        n = self.new("ShaderNodeSeparateXYZ")
        self.set(n.inputs[0], vec)
        return n.outputs

    def sepcol(self, col):
        n = self.new("ShaderNodeSeparateColor")
        self.set(n.inputs[0], col)
        return n.outputs


STAR_TINTS = [
    (0.00, (0.74, 0.83, 1.00)), (0.30, (0.88, 0.92, 1.00)), (0.55, (1.00, 0.97, 0.93)),
    (0.82, (1.00, 0.90, 0.78)), (0.93, (1.00, 0.80, 0.56)), (1.00, (1.00, 0.76, 0.50)),
]


def star_layer(nb, d, scale, count, sigma_px, base, amp, power, rot, halo=None, size_gain=0.0, bright_mul=None):
    """Stars = Voronoi feature points within +-w of the unit sphere (see build_skybox.py)."""
    w = count / (8 * pi * scale ** 3)
    rd = nb.rotate(d, rot)
    vor = nb.voronoi(rd, scale)
    pos = vor.outputs["Position"]
    acc = nb.m("COMPARE", nb.v("LENGTH", pos), 1.0, w)
    dist = nb.v("DISTANCE", rd, nb.v("NORMALIZE", pos))
    sep = nb.sepcol(vor.outputs["Color"])
    mag = nb.m("POWER", sep[0], power)
    bright = nb.mul(acc, nb.add(base, nb.mul(mag, amp)))
    if bright_mul is not None:
        bright = nb.mul(bright, bright_mul)
    # sigma in 8192-equivalent pixels is too small at 4096: use this panorama's own pixel size
    sig = sigma_px * PX
    sig = nb.mul(nb.add(1.0, nb.mul(mag, size_gain)), sig) if size_gain else sig
    lum = nb.mul(bright, nb.gauss(dist, sig))
    if halo:
        hsig, hamp = halo
        lum = nb.add(lum, nb.mul(nb.mul(bright, nb.mul(mag, hamp)), nb.gauss(dist, hsig * PX)))
    tint = nb.ramp(sep[1], STAR_TINTS)
    return nb.vscale(tint, lum)


def stars(nb, d, density=1.0, gain=1.0, bright_mul=None):
    acc = star_layer(nb, d, 30.0, int(420 * density), 0.85, 0.10 * gain, 0.50 * gain, 3.0, (0, 0, 0),
                     halo=(2.6, 0.10), size_gain=0.45, bright_mul=bright_mul)
    acc = nb.vadd(acc, star_layer(nb, d, 80.0, int(3000 * density), 0.75, 0.024 * gain, 0.13 * gain, 2.5,
                                  (31, 17, 5), bright_mul=bright_mul))
    acc = nb.vadd(acc, star_layer(nb, d, 160.0, int(12000 * density), 0.70, 0.010 * gain, 0.035 * gain, 2.0,
                                  (-13, 44, 71), bright_mul=bright_mul))
    return acc


def sun_glow(nb, d, sdir, disc_r_deg=0.32, bloom=1.0, col=(1.0, 0.84, 0.64)):
    ch = nb.v("DISTANCE", d, tuple(sdir))
    r0 = radians(disc_r_deg)
    disc = nb.sub(1.0, nb.smooth(ch, r0 * 0.75, r0 * 1.15))
    acc = nb.vscale((1.0, 0.98, 0.94), nb.mul(disc, 10.0))
    b = nb.add(nb.add(nb.mul(nb.expo(ch, 0.010), 0.45 * bloom), nb.mul(nb.expo(ch, 0.055), 0.06 * bloom)),
               nb.mul(nb.expo(ch, 0.28), 0.012 * bloom))
    return nb.vadd(acc, nb.vscale(col, b))


def background_node(nb, col):
    bgn = nb.new("ShaderNodeBackground")
    nb.set(bgn.inputs["Color"], col)
    bgn.inputs["Strength"].default_value = 1.0
    out = nb.new("ShaderNodeOutputWorld")
    nb.set(out.inputs["Surface"], bgn.outputs[0])


def world_dir(name):
    wd = bpy.data.worlds.new(name)
    wd.use_nodes = True
    nb = NB(wd.node_tree)
    d = nb.v("NORMALIZE", nb.new("ShaderNodeTexCoord").outputs["Generated"])
    return wd, nb, d


def basis(c):
    """Two unit vectors perpendicular to c (e1 toward world up)."""
    up = Vector((0, 0, 1))
    e1 = (up - up.dot(c) * c).normalized()
    return e1, c.cross(e1).normalized()


# ----------------------------------------------------------------------------- sky bodies
def body_sphere(name, ddir, ang_r_deg, dist, segs=256, rings=128):
    r = dist * sin(radians(ang_r_deg))
    bpy.ops.mesh.primitive_uv_sphere_add(segments=segs, ring_count=rings, radius=1.0, location=tuple(ddir * dist))
    ob = bpy.context.active_object
    ob.name = name
    ob.scale = (r,) * 3
    bpy.ops.object.shade_smooth()
    return ob


def emit_material(name, build):
    """build(nb, geo, p) -> colour socket.  geo = Geometry node, p = object coords (unit sphere)."""
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    nb = NB(mat.node_tree)
    geo = nb.new("ShaderNodeNewGeometry")
    p = nb.new("ShaderNodeTexCoord").outputs["Object"]
    col = build(nb, geo, p)
    em = nb.new("ShaderNodeEmission")
    nb.set(em.inputs["Color"], col)
    em.inputs["Strength"].default_value = 1.0
    out = nb.new("ShaderNodeOutputMaterial")
    nb.set(out.inputs["Surface"], em.outputs[0])
    return mat


def sphere_normal(nb, geo, centre):
    return nb.v("NORMALIZE", nb.v("SUBTRACT", geo.outputs["Position"], tuple(centre)))


def earth_surface(nb, p):
    """Teal ocean / ice-blue bands / soft clouds of HF_SpaceSky, plus faint land for city lights.
    Returns (albedo, cloud, land)."""
    warp = nb.v("SUBTRACT", nb.noise(p, 2.2, 4.0, 0.55, w=1.0).outputs["Color"], 0.5)
    pw = nb.vadd(p, nb.vscale(warp, 0.22))
    z = nb.sepxyz(pw)["Z"]
    bands = nb.add(0.5, nb.mul(nb.m("SINE", nb.add(nb.mul(z, 11.0), 0.7)), 0.5))
    streak = nb.noise(nb.v("MULTIPLY", pw, (1.0, 1.0, 7.0)), 2.4, 8.0, 0.60, w=2.0).outputs["Fac"]
    cloud = nb.smooth(nb.add(nb.mul(streak, 0.68), nb.mul(bands, 0.32)), 0.50, 0.76)
    ocean_n = nb.smooth(nb.noise(p, 3.0, 5.0, 0.55, w=3.0).outputs["Fac"], 0.35, 0.70)
    ocean = nb.vmix(lin("#2A5866"), lin("#4F8D9E"), ocean_n)
    land = nb.smooth(nb.noise(p, 1.7, 7.0, 0.58, w=21.0).outputs["Fac"], 0.54, 0.60)
    surf = nb.vmix(ocean, lin("#5F7660"), nb.mul(land, 0.55))
    polar = nb.smooth(nb.m("ABSOLUTE", z), 0.80, 0.93)
    surf = nb.vmix(surf, lin("#A9BCC6"), polar)
    base = nb.vmix(surf, lin("#C3CED6"), nb.mul(cloud, 0.85))
    return base, cloud, land


def crater_height(nb, p, scales=((3.5, 1.0, 0.55), (8.0, 0.55, 0.6), (18.0, 0.28, 0.7), (40.0, 0.14, 0.75))):
    """Sum of bowl+rim craters on Voronoi cells. scales = (cell scale, weight, fraction of cells cratered)."""
    h = 0.0
    for i, (sc, wgt, frac) in enumerate(scales):
        vor = nb.voronoi(nb.rotate(p, (17 * i, 41 * i, 7 * i)), sc)
        rnd = nb.sepcol(vor.outputs["Color"])
        rad = nb.add(0.18, nb.mul(rnd[0], 0.30))
        x = nb.m("DIVIDE", vor.outputs["Distance"], rad)
        bowl = nb.sub(1.0, nb.smooth(x, 0.15, 1.0))
        rim = nb.gauss(nb.sub(x, 1.0), 0.16)
        cr = nb.sub(nb.mul(rim, 0.32), nb.mul(bowl, 0.75))
        on = nb.m("LESS_THAN", rnd[1], frac)
        term = nb.mul(nb.mul(cr, on), wgt)
        h = term if isinstance(h, float) else nb.add(h, term)
    return h


def moon_albedo(nb, p, h, lo="#5E5B58", hi="#A3A09B"):
    maria = nb.smooth(nb.noise(nb.rotate(p, (20, 0, 40)), 1.4, 5.0, 0.55, w=31.0).outputs["Fac"], 0.50, 0.60)
    fine = nb.noise(p, 9.0, 6.0, 0.6, w=33.0).outputs["Fac"]
    a = nb.vmix(lin(hi), lin(lo), nb.add(nb.mul(maria, 0.75), nb.mul(fine, 0.25)))
    # fresh crater rims slightly brighter, floors slightly darker
    return nb.vscale(a, nb.add(1.0, nb.mul(h, 0.35)))


def bumped(nb, geo, h, distance):
    b = nb.new("ShaderNodeBump")
    b.inputs["Strength"].default_value = 1.0
    b.inputs["Distance"].default_value = distance
    nb.set(b.inputs["Height"], h)
    nb.set(b.inputs["Normal"], geo.outputs["Normal"])
    return b.outputs["Normal"]


def lambert(nb, n, ldir, wrap=0.0, power=1.0):
    ndl = nb.dot(n, tuple(ldir))
    if wrap:
        ndl = nb.m("DIVIDE", nb.add(ndl, wrap), 1.0 + wrap)
    lam = nb.m("MAXIMUM", ndl, 0.0)
    return nb.m("POWER", lam, power) if power != 1.0 else lam


def rock_mesh(name, ddir, ang_r_deg, dist, seed):
    rnd = random.Random(seed)
    r = dist * sin(radians(ang_r_deg))
    bpy.ops.mesh.primitive_ico_sphere_add(subdivisions=2, radius=1.0, location=tuple(ddir * dist))
    ob = bpy.context.active_object
    ob.name = name
    sx, sy, sz = (rnd.uniform(0.6, 1.3) for _ in range(3))
    bumps = [(Vector((rnd.gauss(0, 1), rnd.gauss(0, 1), rnd.gauss(0, 1))).normalized(), rnd.uniform(-0.35, 0.25))
             for _ in range(7)]
    for v in ob.data.vertices:
        n = v.co.normalized()
        k = 1.0 + sum(a * max(0.0, n.dot(b)) ** 3 for b, a in bumps)
        v.co = Vector((n.x * sx, n.y * sy, n.z * sz)) * k
    ob.scale = (r,) * 3
    ob.rotation_euler = (rnd.uniform(0, 6.28), rnd.uniform(0, 6.28), rnd.uniform(0, 6.28))
    return ob


# ============================================================================= Sky 1: low orbit
ORBIT = dict(
    planet_dir=az_el(0, -52), planet_r=49.0, planet_dist=100.0,
    sun=(-62, 9),
)


def build_orbit():
    C = ORBIT["planet_dir"]
    R = radians(ORBIT["planet_r"])
    S = az_el(*ORBIT["sun"])
    e1, e2 = basis(C)
    S_perp = (S - S.dot(C) * C).normalized()

    wd, nb, d = world_dir("HF_Sky_Orbit")
    acc = nb.vscale(lin("#03050A"), nb.add(0.85, nb.mul(nb.noise(d, 1.3, 2.0, 0.5, w=11.0).outputs["Fac"], 0.3)))
    # faint cool nebula high up behind
    neb = nb.mul(nb.gauss(nb.v("DISTANCE", d, tuple(az_el(150, 40))), 0.55),
                 nb.smooth(nb.noise(d, 1.7, 8.0, 0.58, w=4.0).outputs["Fac"], 0.42, 0.80))
    acc = nb.vadd(acc, nb.vscale(lin("#7B62C8"), nb.mul(neb, 0.010)))
    acc = nb.vadd(acc, stars(nb, d))
    acc = nb.vadd(acc, sun_glow(nb, d, S, 0.34, 1.2, (1.0, 0.78, 0.52)))

    # atmosphere halo above the limb.  h = angular height above the limb (rad)
    h = nb.sub(nb.angle(d, C), R)
    hp = nb.m("MAXIMUM", h, 0.0)
    dp = nb.v("NORMALIZE", nb.v("SUBTRACT", d, nb.vscale(tuple(C), nb.dot(d, tuple(C)))))
    side = nb.dot(dp, tuple(S_perp))                    # +1 = limb under the sun, -1 = night limb
    day = nb.smooth(side, -0.45, 0.35)
    halo = nb.add(nb.mul(nb.expo(hp, 0.006), 0.55), nb.add(nb.mul(nb.expo(hp, 0.025), 0.10),
                                                           nb.mul(nb.expo(hp, 0.09), 0.025)))
    daycol = nb.vmix((0.010, 0.020, 0.040), (0.30, 0.62, 1.0), day)
    acc = nb.vadd(acc, nb.vscale(daycol, halo))
    # sunrise: warm band hugging the limb, strongest under the sun
    near_sun = nb.expo(nb.angle(d, S), 0.65)
    rise = nb.mul(nb.mul(near_sun, nb.smooth(side, 0.2, 0.95)),
                  nb.add(nb.mul(nb.expo(hp, 0.010), 0.9), nb.mul(nb.expo(hp, 0.05), 0.22)))
    acc = nb.vadd(acc, nb.vscale((1.0, 0.46, 0.16), rise))
    # aurora curtains on the night limb: teal low, violet high
    night = nb.sub(1.0, nb.smooth(side, -0.55, -0.05))
    cur_v = nb.vadd(nb.vscale(dp, 16.0), nb.vscale(tuple(C), nb.mul(hp, 4.0)))
    cur = nb.smooth(nb.noise(cur_v, 1.0, 2.0, 0.4, w=7.0).outputs["Fac"], 0.42, 0.70)
    cur = nb.mul(cur, nb.smooth(nb.noise(nb.vscale(dp, 3.0), 1.0, 2.0, 0.5, w=9.0).outputs["Fac"], 0.38, 0.62))
    band = nb.mul(nb.gauss(nb.sub(h, 0.035), 0.022), nb.smooth(h, -0.002, 0.006))
    aur = nb.mul(nb.mul(nb.mul(cur, band), night), 0.20)
    aur_col = nb.vmix((0.16, 0.95, 0.70), (0.55, 0.28, 1.0), nb.smooth(h, 0.02, 0.07))
    acc = nb.vadd(acc, nb.vscale(aur_col, aur))
    background_node(nb, acc)

    # ---- planet
    cw = C * ORBIT["planet_dist"]

    def planet(nb, geo, p):
        n = sphere_normal(nb, geo, cw)
        base, cloud, land = earth_surface(nb, p)
        ndl = nb.dot(n, tuple(S))
        lam = nb.m("POWER", nb.m("MAXIMUM", nb.m("DIVIDE", nb.add(ndl, 0.05), 1.05), 0.0), 0.8)
        # warm terminator
        tw = nb.mul(nb.gauss(nb.sub(ndl, 0.03), 0.05), 0.5)
        lit_col = nb.vmix(base, nb.vmul(base, (1.6, 0.85, 0.55)), tw)
        col = nb.vscale(lit_col, nb.add(nb.mul(lam, 1.45), 0.006))
        # atmospheric limb glow (day side only), seen as fresnel on the disc
        mu = nb.m("MAXIMUM", nb.dot(n, geo.outputs["Incoming"]), 0.0)
        rim = nb.m("POWER", nb.sub(1.0, mu), 9.0)
        dayr = nb.smooth(ndl, -0.25, 0.30)
        col = nb.vadd(col, nb.vscale((0.30, 0.60, 1.0), nb.mul(nb.mul(rim, dayr), 0.55)))
        col = nb.vadd(col, nb.vscale((1.0, 0.45, 0.15), nb.mul(nb.mul(rim, nb.gauss(nb.sub(ndl, 0.03), 0.05)), 0.5)))
        # city lights on the night side
        vor = nb.voronoi(p, 120.0)
        dots = nb.sub(1.0, nb.smooth(vor.outputs["Distance"], 0.06, 0.20))
        rnd = nb.sepcol(vor.outputs["Color"])[0]
        cluster = nb.smooth(nb.noise(p, 5.0, 4.0, 0.5, w=23.0).outputs["Fac"], 0.44, 0.66)
        nightm = nb.sub(1.0, nb.smooth(ndl, -0.10, 0.04))
        shade_c = nb.sub(1.0, nb.mul(cloud, 0.85))
        city = nb.mul(nb.mul(nb.mul(land, cluster), nb.mul(nightm, shade_c)),
                      nb.add(nb.mul(dots, nb.add(0.25, nb.mul(rnd, 0.75))), 0.006))
        col = nb.vadd(col, nb.vscale((1.0, 0.60, 0.26), nb.mul(city, 1.1)))
        return col

    pl = body_sphere("Planet", C, ORBIT["planet_r"], ORBIT["planet_dist"])
    pl.rotation_mode = "QUATERNION"
    pl.rotation_quaternion = Quaternion(C, radians(-25)) @ Vector((0, 0, 1)).rotation_difference(
        (Vector((0, 0, 1)) * cos(radians(30)) + e2 * sin(radians(30))).normalized())
    pl.data.materials.append(emit_material("HF_Orbit_Planet", planet))
    return wd


# ============================================================================= Sky 2: lunar belt
LUNAR = dict(moon_dir=az_el(-40, 8), moon_r=27.0, moon_dist=300.0,
             earth_dir=az_el(27, 21), earth_r=2.6, earth_dist=600.0, sun=(46, 13))


def build_lunar():
    S = az_el(*LUNAR["sun"])
    M, E = LUNAR["moon_dir"], LUNAR["earth_dir"]
    wd, nb, d = world_dir("HF_Sky_Lunar")
    acc = nb.vscale(lin("#04050A"), nb.add(0.85, nb.mul(nb.noise(d, 1.3, 2.0, 0.5, w=12.0).outputs["Fac"], 0.3)))
    # faint Milky-Way-like band, high behind
    band_n = az_el(30, 35).cross(az_el(-140, 20)).normalized()
    t = nb.dot(nb.vadd(d, nb.vscale(nb.v("SUBTRACT", nb.noise(d, 1.6, 3.0, 0.5, w=1.0).outputs["Color"], 0.5), 0.1)),
               tuple(band_n))
    clump = nb.add(0.3, nb.mul(nb.smooth(nb.noise(d, 3.0, 6.0, 0.62, w=2.0).outputs["Fac"], 0.33, 0.72), 1.2))
    acc = nb.vadd(acc, nb.vscale((0.0014, 0.0017, 0.0026), nb.mul(nb.add(nb.gauss(t, 0.12), nb.mul(nb.gauss(t, 0.3), 0.3)),
                                                                   clump)))
    acc = nb.vadd(acc, stars(nb, d, 1.0, 1.0))
    # warm, subtle dust haze around the sun
    cs = nb.angle(d, S)
    dust = nb.add(0.45, nb.mul(nb.noise(nb.vscale(d, 1.0), 2.2, 6.0, 0.6, w=5.0).outputs["Fac"], 1.1))
    haze = nb.mul(nb.add(nb.mul(nb.expo(cs, 0.22), 0.05), nb.mul(nb.expo(cs, 0.7), 0.012)), dust)
    acc = nb.vadd(acc, nb.vscale((1.0, 0.70, 0.42), haze))
    acc = nb.vadd(acc, sun_glow(nb, d, S, 0.36, 1.4, (1.0, 0.86, 0.66)))
    background_node(nb, acc)

    # ---- Moon: lit from the right / upper right, a little toward the viewer
    Lm = (S + (-M) * 0.35 + Vector((0, 0, 0.25))).normalized()
    mw = M * LUNAR["moon_dist"]
    mr = LUNAR["moon_dist"] * sin(radians(LUNAR["moon_r"]))

    def moon(nb, geo, p):
        h = crater_height(nb, p)
        n = bumped(nb, geo, h, mr * 0.010)
        alb = moon_albedo(nb, p, h)
        lam = lambert(nb, n, Lm, wrap=0.02, power=0.9)
        ns = nb.dot(sphere_normal(nb, geo, mw), tuple(Lm))
        lam = nb.mul(lam, nb.smooth(ns, -0.06, 0.10))       # no bump light leaking past the terminator
        earthshine = nb.mul(nb.smooth(nb.dot(sphere_normal(nb, geo, mw), tuple(E)), -0.2, 1.0), 0.012)
        return nb.vscale(alb, nb.add(nb.mul(lam, 1.05), earthshine))

    mo = body_sphere("Moon", M, LUNAR["moon_r"], LUNAR["moon_dist"])
    mo.rotation_euler = (radians(12), radians(-20), radians(35))
    mo.data.materials.append(emit_material("HF_Lunar_Moon", moon))

    # ---- small blue Earth near the sun (art-directed gibbous phase)
    Le = (S + (-E) * 1.1).normalized()
    ew = E * LUNAR["earth_dist"]

    def earth(nb, geo, p):
        n = sphere_normal(nb, geo, ew)
        base, cloud, land = earth_surface(nb, p)
        base = nb.vmul(base, (0.85, 1.0, 1.25))
        lam = lambert(nb, n, Le, wrap=0.04, power=0.8)
        mu = nb.m("MAXIMUM", nb.dot(n, geo.outputs["Incoming"]), 0.0)
        rim = nb.mul(nb.m("POWER", nb.sub(1.0, mu), 3.0), nb.smooth(nb.dot(n, tuple(Le)), -0.2, 0.4))
        return nb.vadd(nb.vscale(base, nb.add(nb.mul(lam, 1.6), 0.004)), nb.vscale((0.35, 0.65, 1.0), nb.mul(rim, 0.7)))

    ea = body_sphere("Earth", E, LUNAR["earth_r"], LUNAR["earth_dist"], 128, 64)
    ea.rotation_euler = (radians(23), radians(10), radians(-30))
    ea.data.materials.append(emit_material("HF_Lunar_Earth", earth))

    # ---- distant asteroid silhouettes, rim-lit by the sun
    def rock(nb, geo, p):
        # flat-shaded faceted rock: geometry normal is the face normal on a flat-shaded mesh
        lam = lambert(nb, geo.outputs["Normal"], S, power=1.0)
        return nb.vscale(lin("#6E6258"), nb.add(nb.mul(lam, 0.9), 0.015))

    rmat = emit_material("HF_Lunar_Rock", rock)
    rnd = random.Random(5)
    spots = [(78, 4, 1.4), (92, -6, 0.6), (104, 9, 0.9), (121, -2, 0.5), (138, 6, 1.1), (-118, -8, 0.8),
             (-135, 3, 0.45), (160, -12, 0.7), (68, 15, 0.35), (-95, 18, 0.4)]
    for i, (az, el, ar) in enumerate(spots):
        r = rock_mesh("Rock%d" % i, az_el(az, el), ar, 250.0, 100 + i)
        r.data.materials.append(rmat)
    return wd


# ============================================================================= Sky 3: the rift
RIFT = dict(centre=(0, 17), half_len=9.5, half_w=1.7, moon_dir=az_el(-47, 33), moon_r=3.0, key=(58, 42))


def build_rift():
    RC = az_el(*RIFT["centre"])
    K = az_el(*RIFT["key"])
    wd, nb, d = world_dir("HF_Sky_Rift")
    acc = nb.vscale(lin("#06030F"), nb.add(0.85, nb.mul(nb.noise(d, 1.3, 2.0, 0.5, w=13.0).outputs["Fac"], 0.3)))

    # ---- nebula: violet clouds everywhere, magenta and denser toward the rift
    front = nb.add(0.35, nb.mul(nb.gauss(nb.v("DISTANCE", d, tuple(RC)), 0.75), 0.9))
    n1 = nb.noise(d, 1.2, 4.0, 0.55, w=41.0).outputs["Fac"]
    n2 = nb.noise(nb.rotate(d, (30, 10, 70)), 3.2, 8.0, 0.62, w=43.0).outputs["Fac"]
    dens = nb.mul(nb.smooth(n1, 0.30, 0.85), nb.add(0.45, nb.mul(n2, 0.8)))
    lanes = nb.smooth(nb.noise(d, 2.6, 6.0, 0.6, w=47.0).outputs["Fac"], 0.55, 0.70)
    dens = nb.mul(dens, nb.sub(1.0, nb.mul(lanes, 0.4)))
    hue = nb.add(nb.mul(nb.gauss(nb.v("DISTANCE", d, tuple(RC)), 0.6), 0.7), nb.mul(n2, 0.4))
    neb_col = nb.ramp(hue, [(0.0, lin("#341A8A")), (0.35, lin("#6222B0")), (0.7, lin("#B02C9A")), (1.0, lin("#E0448E"))])
    acc = nb.vadd(acc, nb.vscale(neb_col, nb.mul(nb.mul(dens, front), 0.10)))

    # sparse stars, dimmed inside dense cloud
    acc = nb.vadd(acc, stars(nb, d, 0.45, 0.9, bright_mul=nb.sub(1.0, nb.mul(dens, 0.6))))
    # a cold distant key star (the light that keeps enemies readable)
    acc = nb.vadd(acc, sun_glow(nb, d, K, 0.22, 0.6, (0.80, 0.82, 1.0)))

    # ---- the rift: jagged vertical tear in (azimuth, elevation) space around az 0
    xyz = nb.sepxyz(d)
    el = nb.m("ARCSINE", xyz["Z"])
    az = nb.m("ARCTAN2", xyz["X"], xyz["Y"])
    hl = radians(RIFT["half_len"])
    v = nb.m("DIVIDE", nb.sub(el, radians(RIFT["centre"][1])), hl)          # -1 .. 1 along the tear
    taper = nb.m("POWER", nb.m("MAXIMUM", nb.sub(1.0, nb.mul(v, v)), 0.0), 0.7)
    zig = nb.sub(nb.noise1(nb.mul(v, 1.0), 2.2, 6.0, 0.72), 0.5)
    zig_lo = nb.sub(nb.noise1(nb.mul(v, 1.0), 2.2, 0.0, 0.5), 0.5)
    zig2 = nb.sub(nb.noise1(nb.add(nb.mul(v, 1.0), 17.0), 9.0, 3.0, 0.6), 0.5)
    xoff = nb.add(nb.mul(zig, 0.095), nb.mul(zig2, 0.018))
    width = nb.mul(nb.mul(taper, radians(RIFT["half_w"])),
                   nb.add(0.75, nb.mul(nb.noise1(nb.add(v, 5.0), 5.0, 4.0, 0.6), 0.5)))
    width = nb.add(width, 0.0002)
    u = nb.m("ABSOLUTE", nb.sub(az, xoff))
    us = nb.m("ABSOLUTE", nb.sub(az, nb.mul(zig_lo, 0.095)))      # smooth centre line for the glow
    core = nb.mul(nb.sub(1.0, nb.smooth(nb.m("DIVIDE", u, width), 0.45, 1.0)), nb.smooth(taper, 0.0, 0.08))
    beyond = nb.m("MAXIMUM", nb.sub(nb.m("ABSOLUTE", v), 1.0), 0.0)
    dseg = nb.m("SQRT", nb.add(nb.mul(us, us), nb.mul(nb.mul(beyond, hl), nb.mul(beyond, hl))))
    inner = nb.expo(nb.m("MAXIMUM", nb.sub(dseg, nb.mul(taper, radians(RIFT["half_w"]))), 0.0), 0.014)
    outer = nb.add(nb.mul(nb.expo(dseg, 0.05), 0.20), nb.mul(nb.expo(dseg, 0.20), 0.05))
    acc = nb.vadd(acc, nb.vscale((1.0, 0.92, 0.97), nb.mul(core, 1.15)))
    acc = nb.vadd(acc, nb.vscale((1.0, 0.42, 0.72), nb.mul(inner, 0.85)))
    acc = nb.vadd(acc, nb.vscale((0.85, 0.22, 0.62), outer))
    # pink energy wisps: thin ridged filaments curling around the tear
    wv = nb.vadd(nb.vscale(d, 1.0), nb.vscale(nb.v("SUBTRACT", nb.noise(d, 2.0, 2.0, 0.5, w=51.0).outputs["Color"], 0.5), 0.25))
    wn = nb.noise(wv, 4.5, 5.0, 0.55, w=53.0).outputs["Fac"]
    ridge = nb.sub(1.0, nb.m("ABSOLUTE", nb.sub(nb.mul(wn, 2.0), 1.0)))
    wisp = nb.mul(nb.smooth(ridge, 0.90, 0.99), nb.expo(dseg, 0.22))
    wisp = nb.mul(wisp, nb.smooth(nb.noise(d, 3.0, 2.0, 0.5, w=55.0).outputs["Fac"], 0.42, 0.62))
    acc = nb.vadd(acc, nb.vscale((1.0, 0.45, 0.78), nb.mul(wisp, 0.45)))
    background_node(nb, acc)

    # ---- small moon, lit pink by the rift
    M = RIFT["moon_dir"]
    Lr = (RC + (-M) * 0.5).normalized()
    Lk = (K + (-M) * 0.4).normalized()
    mw = M * 300.0
    mr = 300.0 * sin(radians(RIFT["moon_r"]))

    def moon(nb, geo, p):
        h = crater_height(nb, p, ((3.0, 1.0, 0.6), (8.0, 0.5, 0.6), (18.0, 0.25, 0.7)))
        n = bumped(nb, geo, h, mr * 0.012)
        alb = moon_albedo(nb, p, h, "#55505A", "#9A94A0")
        ns = sphere_normal(nb, geo, mw)
        pink = nb.mul(lambert(nb, n, Lr, wrap=0.03, power=0.9), nb.smooth(nb.dot(ns, tuple(Lr)), -0.05, 0.1))
        cold = nb.mul(lambert(nb, n, Lk, power=1.0), 0.18)
        col = nb.vadd(nb.vscale(nb.vmul(alb, (1.0, 0.36, 0.64)), nb.mul(pink, 1.5)),
                      nb.vscale(nb.vmul(alb, (0.75, 0.8, 1.0)), cold))
        return nb.vadd(col, nb.vscale(alb, 0.006))

    mo = body_sphere("Moon", M, RIFT["moon_r"], 300.0, 128, 64)
    mo.rotation_euler = (radians(30), radians(5), radians(60))
    mo.data.materials.append(emit_material("HF_Rift_Moon", moon))
    return wd


# ============================================================================= render
SKIES = {
    "orbit": ("HF_Sky_Orbit.png", "Orbit", build_orbit),
    "lunar": ("HF_Sky_Lunar.png", "Lunar", build_lunar),
    "rift": ("HF_Sky_Rift.png", "Rift", build_rift),
}

# hints for the Unity side (azimuth from forward toward +X / right, elevation up; degrees)
SECTOR_INFO = {
    "orbit": dict(name="Low orbit", sun_azimuth_deg=ORBIT["sun"][0], sun_elevation_deg=ORBIT["sun"][1],
                  light_color="#FFD6A8", light_intensity=1.15, ambient_color="#22384A", fog_tint="#2C5266",
                  notes="Planet centre az 0 / el -52, angular radius 49 deg: limb top at el -3 straight ahead. "
                        "Sunrise front-left just above the limb, night side with city lights and aurora to the right."),
    "lunar": dict(name="Lunar belt", sun_azimuth_deg=LUNAR["sun"][0], sun_elevation_deg=LUNAR["sun"][1],
                  light_color="#FFF1DE", light_intensity=1.30, ambient_color="#262A33", fog_tint="#3A3530",
                  notes="Moon centre az -40 / el 8, angular radius 27 deg, lit from the right. Earth az 27 / el 21, "
                        "radius 2.6 deg. Dust haze around the sun; small rock silhouettes at the sides and behind."),
    "rift": dict(name="The rift", sun_azimuth_deg=RIFT["key"][0], sun_elevation_deg=RIFT["key"][1],
                 light_color="#DCD8FF", light_intensity=0.85, ambient_color="#2A1838", fog_tint="#4A1E52",
                 rim_light=dict(azimuth_deg=RIFT["centre"][0], elevation_deg=RIFT["centre"][1],
                                color="#FF8CC6", intensity=0.6),
                 notes="Key = cold distant star upper right. The rift (az 0, el 7.5-26.5) is a pink back/rim light "
                       "behind the enemies; keep it weaker than the key so ship fronts stay readable."),
}


def setup_render(sc, w, h, samples, filter_width=1.5):
    sc.render.engine = "CYCLES"
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        for kind in ("OPTIX", "CUDA", "HIP", "ONEAPI"):
            try:
                prefs.compute_device_type = kind
                prefs.get_devices()
                devs = [dv for dv in prefs.devices if dv.type == kind]
                if devs:
                    for dv in prefs.devices:
                        dv.use = dv.type == kind
                    sc.cycles.device = "GPU"
                    break
            except Exception:
                continue
    except Exception:
        pass
    cy = sc.cycles
    cy.samples = samples
    cy.use_adaptive_sampling = False
    cy.use_denoising = False
    cy.max_bounces = 0
    cy.diffuse_bounces = cy.glossy_bounces = cy.transmission_bounces = cy.volume_bounces = 0
    cy.transparent_max_bounces = 4
    cy.caustics_reflective = cy.caustics_refractive = False
    cy.filter_width = filter_width
    cy.seed = 7
    r = sc.render
    r.resolution_x, r.resolution_y, r.resolution_percentage = w, h, 100
    r.film_transparent = False
    r.dither_intensity = 1.0
    r.image_settings.file_format = "PNG"
    r.image_settings.color_mode = "RGB"
    r.image_settings.color_depth = "8"
    r.image_settings.compression = 15
    sc.display_settings.display_device = "sRGB"
    sc.view_settings.view_transform = "Standard"
    sc.view_settings.look = "None"
    sc.view_settings.exposure = 0.0
    sc.view_settings.gamma = 1.0


def make_camera(sc):
    cam = bpy.data.objects.new("SkyCam", bpy.data.cameras.new("SkyCam"))
    sc.collection.objects.link(cam)
    cam.rotation_euler = (radians(90), 0, 0)
    cam.data.clip_start, cam.data.clip_end = 0.1, 3000.0
    sc.camera = cam
    return cam


def render_previews(sc, cam, path, label):
    for ob in sc.objects:
        if ob.type != "CAMERA":
            ob.hide_render = True
    img = bpy.data.images.load(path, check_existing=False)
    wd = bpy.data.worlds.new("Preview")
    wd.use_nodes = True
    nb = NB(wd.node_tree)
    mp = nb.new("ShaderNodeMapping", vector_type="VECTOR")
    nb.set(mp.inputs["Vector"], nb.new("ShaderNodeTexCoord").outputs["Generated"])
    mp.inputs["Rotation"].default_value = (0.0, 0.0, radians(-90))
    env = nb.new("ShaderNodeTexEnvironment", interpolation="Cubic")
    env.image = img
    nb.set(env.inputs["Vector"], mp.outputs["Vector"])
    background_node(nb, env.outputs["Color"])
    sc.world = wd
    cam.data.type = "PERSP"
    cam.data.lens_unit = "FOV"
    cam.data.sensor_fit = "HORIZONTAL"
    cam.data.angle = radians(90)
    setup_render(sc, 1600, 1000, 8, filter_width=1.0)
    cam.rotation_euler = (radians(90), 0.0, 0.0)
    sc.render.filepath = os.path.join(PREV_DIR, "Sky_%s_Front.png" % label)
    bpy.ops.render.render(write_still=True)
    small = bpy.data.images.load(path, check_existing=False)
    small.scale(2048, 1024)
    small.filepath_raw = os.path.join(PREV_DIR, "Sky_%s_Panorama.png" % label)
    small.file_format = "PNG"
    small.save()


def render_sky(key):
    fname, label, builder = SKIES[key]
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    path = os.path.join(TEX_DIR, fname)
    sc.world = builder()
    cam = make_camera(sc)
    if not ARGS.skip_pano:
        cam.data.type = "PANO"
        try:
            cam.data.panorama_type = "EQUIRECTANGULAR"
        except Exception:
            cam.data.cycles.panorama_type = "EQUIRECTANGULAR"
        setup_render(sc, ARGS.res, ARGS.res // 2, ARGS.samples)
        sc.render.filepath = path
        t0 = time.time()
        bpy.ops.render.render(write_still=True)
        print("[sky] %s %dx%d in %.1f s -> %s" % (key, ARGS.res, ARGS.res // 2, time.time() - t0, path))
    render_previews(sc, cam, path, label)


def write_json():
    jpath = os.path.join(TEX_DIR, "HF_Sky_Sectors.json")
    data = {
        "convention": "equirectangular, image centre = forward (Unity +Z / Blender +Y); azimuth in degrees "
                      "from forward toward right (+X), elevation in degrees above the horizon. A directional "
                      "light that shines FROM (az, el) has Unity euler rotation (x = el, y = 180 + az, z = 0).",
        "skies": {},
    }
    for key, (fname, label, _) in SKIES.items():
        info = dict(SECTOR_INFO[key])
        info = {"file": fname, "resolution": [ARGS.res, ARGS.res // 2], **info}
        az, el = info["sun_azimuth_deg"], info["sun_elevation_deg"]
        info["unity_light_euler"] = [el, (180 + az) % 360, 0]
        data["skies"][label] = info
    with open(jpath, "w", encoding="utf-8") as f:
        json.dump(data, f, indent=1)
    print("[sky] wrote", jpath)


def main():
    for key in [k.strip() for k in ARGS.sky.split(",") if k.strip()]:
        render_sky(key)
    write_json()


main()
