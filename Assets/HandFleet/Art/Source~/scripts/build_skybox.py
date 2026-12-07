"""HandFleet - deep-space skybox panorama (Blender 4.3, Cycles, headless).

Run from anywhere:
    "C:\\Program Files\\Blender Foundation\\Blender 4.3\\blender.exe" -b --factory-startup ^
        --python "<this folder>\\build_skybox.py"
Optional arguments after "--":
    --res 4096        panorama width (height = width / 2), default 8192
    --samples 32      Cycles AA samples for the panorama, default 32
    --skip-pano       keep the existing HF_SpaceSky.png, only redo the previews
    --out-dir DIR     write sky + previews into DIR instead of Source~ (for tests)

Outputs (default):
    Source~/textures/HF_SpaceSky.png         8192x4096 8-bit sRGB RGB equirectangular
    Source~/previews/Sky_Panorama.png        2048x1024 downscale
    Source~/previews/Sky_View_Front.png      1600x1000, 90 deg HFOV, looking +Y
    Source~/previews/Sky_View_Down.png       ... looking +Y, 40 deg down
    Source~/previews/Sky_View_Back.png       ... looking -Y, 20 deg up (straddles the seam)

Orientation: Blender +Y = player forward, +Z up, +X right. The equirectangular camera
sits at the origin looking along +Y, so the image centre is +Y, the left quarter -X,
the right quarter +X, the top row straight up.
Directions are given as (azimuth, elevation) in degrees: azimuth from +Y toward +X.

Everything except the planet and the moon is procedural in the world shader and is
evaluated per camera-ray direction, so stars are round at the poles and the seam is
continuous. Stars are 3D Voronoi feature points that lie (almost) on the unit sphere,
drawn as Gaussians of fixed angular size (>= ~1.6 px FWHM at 8192 wide).
The view transform is Standard / look None, so authored colours come out unchanged.
"""
import bpy, os, sys, math, time, argparse
from math import radians, sin, cos, pi
from mathutils import Vector, Quaternion
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.dirname(HERE)

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ap = argparse.ArgumentParser()
ap.add_argument("--res", type=int, default=8192)
ap.add_argument("--samples", type=int, default=32)
ap.add_argument("--skip-pano", action="store_true")
ap.add_argument("--out-dir", default="")
ARGS = ap.parse_args(argv)

if ARGS.out_dir:
    TEX_DIR = PREV_DIR = ARGS.out_dir
else:
    TEX_DIR, PREV_DIR = os.path.join(SRC, "textures"), os.path.join(SRC, "previews")
os.makedirs(TEX_DIR, exist_ok=True)
os.makedirs(PREV_DIR, exist_ok=True)
SKY_PATH = os.path.join(TEX_DIR, "HF_SpaceSky.png")

PX = 2 * pi / 8192.0  # one pixel of the final 8192-wide panorama, in radians


def az_el(az, el):
    a, e = radians(az), radians(el)
    return Vector((cos(e) * sin(a), cos(e) * cos(a), sin(e)))


def lin(hexstr):
    """sRGB hex -> linear RGB tuple."""
    h = hexstr.lstrip("#")
    out = []
    for i in (0, 2, 4):
        c = int(h[i:i + 2], 16) / 255.0
        out.append(c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4)
    return tuple(out)


# ----------------------------------------------------------------------------- layout
SUN_DIR = az_el(-55, 32)
PLANET_DIR = az_el(15, -38)
PLANET_ANG_R = radians(34)
PLANET_DIST = 100.0
MOON_DIR = az_el(74, 15)
MOON_ANG_R = radians(0.75)
MOON_DIST = 300.0

# Milky Way: a great circle fitted (least squares) through the requested path
# az 120 / el -20  ->  zenith area (behind)  ->  az -110 / el 10.
_pts = [az_el(120, -20), az_el(160, 72), az_el(-150, 75), az_el(-110, 10)]
_M = sum((np.outer(p, p) for p in _pts), np.zeros((3, 3)))
_w, _v = np.linalg.eigh(_M)
BAND_N = Vector(_v[:, 0]).normalized()           # pole of the band plane
if BAND_N.z < 0:
    BAND_N = -BAND_N

# Nebulae: (centre, angular sigma (rad), colour, intensity, noise seed)
NEBULAE = [
    (az_el(-118, 26), 0.50, lin("#A070F0"), 0.013, 3.1),
    (az_el(-158, -8), 0.42, lin("#61DDE5"), 0.009, 7.7),
]
BG = lin("#03050A")


# ----------------------------------------------------------------------------- node helper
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

    # convenience
    def add(self, a, b): return self.m("ADD", a, b)
    def sub(self, a, b): return self.m("SUBTRACT", a, b)
    def mul(self, a, b): return self.m("MULTIPLY", a, b)
    def vadd(self, a, b): return self.v("ADD", a, b)
    def vscale(self, a, s): return self.v("SCALE", a, s=s)

    def smooth(self, x, lo, hi):
        n = self.new("ShaderNodeMapRange", interpolation_type="SMOOTHSTEP")
        self.set(n.inputs["Value"], x)
        n.inputs["From Min"].default_value = lo
        n.inputs["From Max"].default_value = hi
        return n.outputs["Result"]

    def gauss(self, x, sigma):
        """exp(-x^2 / (2 sigma^2)); sigma constant or socket."""
        if isinstance(sigma, (int, float)):
            q = self.mul(self.mul(x, x), -0.5 / (sigma * sigma))
        else:
            r = self.m("DIVIDE", x, sigma)
            q = self.mul(self.mul(r, r), -0.5)
        return self.m("EXPONENT", q)

    def noise(self, vec, scale, detail=4.0, rough=0.5, w=0.0):
        n = self.new("ShaderNodeTexNoise", noise_dimensions="4D")
        self.set(n.inputs["Vector"], vec)
        n.inputs["W"].default_value = w
        n.inputs["Scale"].default_value = scale
        n.inputs["Detail"].default_value = detail
        n.inputs["Roughness"].default_value = rough
        return n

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


STAR_TINTS = [
    (0.00, (0.74, 0.83, 1.00)),   # cool blue-white
    (0.30, (0.88, 0.92, 1.00)),
    (0.55, (1.00, 0.97, 0.93)),   # white
    (0.82, (1.00, 0.90, 0.78)),   # warm white
    (0.93, (1.00, 0.80, 0.56)),   # pale amber
    (1.00, (1.00, 0.76, 0.50)),
]


def star_layer(nb, d, scale, count, sigma_px, base, amp, power, rot,
               halo=None, accept_mul=None, bright_mul=None, size_gain=0.0):
    """Stars = Voronoi feature points within +-w of the unit sphere.
    Expected count over the full sphere = 8*pi*w*scale^3 (times accept_mul)."""
    w = count / (8 * pi * scale ** 3)
    rd = nb.rotate(d, rot)
    vor = nb.new("ShaderNodeTexVoronoi", voronoi_dimensions="3D", feature="F1",
                 distance="EUCLIDEAN")
    nb.set(vor.inputs["Vector"], rd)
    vor.inputs["Scale"].default_value = scale
    vor.inputs["Detail"].default_value = 0.0
    vor.inputs["Randomness"].default_value = 1.0
    pos = vor.outputs["Position"]
    eps = w if accept_mul is None else nb.mul(accept_mul, w)
    acc = nb.m("COMPARE", nb.v("LENGTH", pos), 1.0, eps)
    dist = nb.v("DISTANCE", rd, nb.v("NORMALIZE", pos))
    sep = nb.new("ShaderNodeSeparateColor")
    nb.set(sep.inputs[0], vor.outputs["Color"])
    r, g = sep.outputs[0], sep.outputs[1]
    mag = nb.m("POWER", r, power)                         # 0..1, heavy toward faint
    bright = nb.mul(acc, nb.add(base, nb.mul(mag, amp)))
    if bright_mul is not None:
        bright = nb.mul(bright, bright_mul)
    sig = sigma_px * PX
    sig = nb.mul(nb.add(1.0, nb.mul(mag, size_gain)), sig) if size_gain else sig
    lum = nb.mul(bright, nb.gauss(dist, sig))
    if halo:
        hsig, hamp = halo
        lum = nb.add(lum, nb.mul(nb.mul(bright, nb.mul(mag, hamp)), nb.gauss(dist, hsig * PX)))
    tint = nb.ramp(g, STAR_TINTS)
    return nb.vscale(tint, lum)


# ----------------------------------------------------------------------------- world
def build_world():
    wd = bpy.data.worlds.new("HF_SpaceSky")
    wd.use_nodes = True
    nb = NB(wd.node_tree)
    tc = nb.new("ShaderNodeTexCoord")
    d = nb.v("NORMALIZE", tc.outputs["Generated"])      # world: ray direction

    # background, with a very slow +-12 % variation so it is not dead flat
    bgv = nb.add(0.88, nb.mul(nb.noise(d, 1.3, 2.0, 0.5, w=11.0).outputs["Fac"], 0.24))
    acc = nb.vscale(BG, bgv)

    # ---- Milky Way
    warp = nb.v("SUBTRACT", nb.noise(d, 1.6, 3.0, 0.5, w=1.0).outputs["Color"], 0.5)
    dw = nb.vadd(d, nb.vscale(warp, 0.10))
    t = nb.v("DOT_PRODUCT", dw, tuple(BAND_N))
    core = nb.gauss(t, 0.12)
    wide = nb.gauss(t, 0.30)
    clump = nb.add(0.30, nb.mul(nb.smooth(nb.noise(d, 3.0, 6.0, 0.62, w=2.0).outputs["Fac"],
                                          0.33, 0.72), 1.25))
    dn = nb.noise(d, 4.2, 10.0, 0.64, w=4.0).outputs["Fac"]
    ridge = nb.sub(1.0, nb.m("ABSOLUTE", nb.sub(nb.mul(dn, 2.0), 1.0)))
    lanes = nb.mul(nb.smooth(ridge, 0.80, 0.97), nb.gauss(t, 0.11))
    rift = nb.mul(nb.gauss(nb.sub(t, 0.028), 0.033),
                  nb.smooth(nb.noise(d, 2.3, 4.0, 0.55, w=5.0).outputs["Fac"], 0.40, 0.62))
    dust = nb.sub(1.0, nb.mul(nb.m("MAXIMUM", lanes, rift), 0.85))
    glow = nb.mul(nb.add(nb.mul(core, clump), nb.mul(wide, 0.28)), dust)
    acc = nb.vadd(acc, nb.vscale((0.0016, 0.0020, 0.0033), glow))
    warm = nb.mul(nb.mul(nb.mul(core, core), clump), dust)
    acc = nb.vadd(acc, nb.vscale((0.0008, 0.0006, 0.0004), warm))
    band_stars = nb.mul(nb.mul(core, clump), dust)

    # ---- nebulae (colour in the dark, never shapes)
    for (c, rho, col, inten, seed) in NEBULAE:
        rad = nb.gauss(nb.v("DISTANCE", d, tuple(c)), rho)
        shape = nb.smooth(nb.noise(d, 1.7, 8.0, 0.58, w=seed).outputs["Fac"], 0.40, 0.80)
        fine = nb.add(0.55, nb.mul(nb.noise(d, 5.0, 6.0, 0.55, w=seed + 3).outputs["Fac"], 0.9))
        amt = nb.mul(nb.mul(nb.mul(rad, shape), fine), inten)
        acc = nb.vadd(acc, nb.vscale(col, amt))

    # ---- stars (in 3D directions)
    acc = nb.vadd(acc, star_layer(nb, d, 30.0, 420, 0.90, 0.10, 0.50, 3.0, (0, 0, 0),
                                  halo=(3.2, 0.10), size_gain=0.45))
    acc = nb.vadd(acc, star_layer(nb, d, 80.0, 3200, 0.78, 0.022, 0.12, 2.5, (31, 17, 5)))
    acc = nb.vadd(acc, star_layer(nb, d, 160.0, 16000, 0.72, 0.008, 0.032, 2.0, (-13, 44, 71)))
    acc = nb.vadd(acc, star_layer(nb, d, 250.0, 70000, 0.70, 0.006, 0.028, 2.0, (57, -23, 12),
                                  accept_mul=band_stars, bright_mul=nb.add(0.4, nb.mul(dust, 0.6))))

    # ---- sun: small hot disc + soft warm bloom
    ch = nb.v("DISTANCE", d, tuple(SUN_DIR))
    r0 = radians(0.30)
    disc = nb.sub(1.0, nb.smooth(ch, r0 * 0.75, r0 * 1.15))
    acc = nb.vadd(acc, nb.vscale((1.0, 0.98, 0.94), nb.mul(disc, 10.0)))
    bloom = nb.add(nb.add(nb.mul(nb.m("EXPONENT", nb.mul(ch, -1 / 0.010)), 0.45),
                          nb.mul(nb.m("EXPONENT", nb.mul(ch, -1 / 0.055)), 0.055)),
                   nb.mul(nb.m("EXPONENT", nb.mul(ch, -1 / 0.28)), 0.010))
    acc = nb.vadd(acc, nb.vscale((1.0, 0.84, 0.64), bloom))

    bgn = nb.new("ShaderNodeBackground")
    nb.set(bgn.inputs["Color"], acc)
    bgn.inputs["Strength"].default_value = 1.0
    out = nb.new("ShaderNodeOutputWorld")
    nb.set(out.inputs["Surface"], bgn.outputs[0])

    # the sky is a backdrop only: it must not light the planet
    vis = wd.cycles_visibility
    vis.camera, vis.diffuse, vis.glossy, vis.transmission, vis.scatter = True, False, False, False, False
    wd.cycles.sampling_method = "NONE"
    return wd


# ----------------------------------------------------------------------------- objects
def uv_sphere(name, radius, loc):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=256, ring_count=128, radius=1.0, location=loc)
    ob = bpy.context.active_object
    ob.name = name
    ob.scale = (radius,) * 3
    bpy.ops.object.shade_smooth()
    return ob


def principled(nb, base, rough, spec):
    p = nb.new("ShaderNodeBsdfPrincipled")
    nb.set(p.inputs["Base Color"], base)
    nb.set(p.inputs["Roughness"], rough)
    p.inputs["Specular IOR Level"].default_value = spec
    out = nb.new("ShaderNodeOutputMaterial")
    nb.set(out.inputs["Surface"], p.outputs[0])
    return p


def planet_material():
    mat = bpy.data.materials.new("HF_SkyPlanet")
    mat.use_nodes = True
    nb = NB(mat.node_tree)
    p = nb.new("ShaderNodeTexCoord").outputs["Object"]
    warp = nb.v("SUBTRACT", nb.noise(p, 2.2, 4.0, 0.55, w=1.0).outputs["Color"], 0.5)
    pw = nb.vadd(p, nb.vscale(warp, 0.22))
    sx = nb.new("ShaderNodeSeparateXYZ")
    nb.set(sx.inputs[0], pw)
    z = sx.outputs["Z"]
    bands = nb.add(0.5, nb.mul(nb.m("SINE", nb.add(nb.mul(z, 11.0), 0.7)), 0.5))
    streak = nb.noise(nb.v("MULTIPLY", pw, (1.0, 1.0, 7.0)), 2.4, 8.0, 0.60, w=2.0).outputs["Fac"]
    cloud = nb.smooth(nb.add(nb.mul(streak, 0.68), nb.mul(bands, 0.32)), 0.50, 0.76)
    ocean_n = nb.smooth(nb.noise(p, 3.0, 5.0, 0.55, w=3.0).outputs["Fac"], 0.35, 0.70)
    ocean = nb.vmix(lin("#2A5866"), lin("#4F8D9E"), ocean_n)      # deep teal -> ice blue
    polar = nb.smooth(nb.m("ABSOLUTE", z), 0.80, 0.93)
    surf = nb.vmix(ocean, lin("#A9BCC6"), polar)
    base = nb.vmix(surf, lin("#C3CED6"), nb.mul(cloud, 0.85))
    rough = nb.add(0.62, nb.mul(cloud, 0.30))
    principled(nb, base, rough, 0.06)                              # no hot ocean glint
    return mat


def atmosphere_material():
    mat = bpy.data.materials.new("HF_SkyAtmosphere")
    mat.use_nodes = True
    nb = NB(mat.node_tree)
    geo = nb.new("ShaderNodeNewGeometry")
    # outward normal from the position (the shading normal flips on back faces)
    n_out = nb.v("NORMALIZE", nb.v("SUBTRACT", geo.outputs["Position"],
                                   tuple(PLANET_DIR * PLANET_DIST)))
    ndi = nb.m("ABSOLUTE", nb.v("DOT_PRODUCT", n_out, geo.outputs["Incoming"]))
    f = nb.sub(1.0, ndi)
    lit = nb.smooth(nb.v("DOT_PRODUCT", n_out, tuple(SUN_DIR)), -0.22, 0.50)
    rim = nb.add(nb.mul(nb.m("POWER", f, 7.0), 0.42), nb.mul(nb.m("POWER", f, 2.0), 0.018))
    em = nb.new("ShaderNodeEmission")
    nb.set(em.inputs["Color"], nb.vscale((0.62, 0.88, 1.0), nb.mul(rim, lit)))
    em.inputs["Strength"].default_value = 1.0
    tr = nb.new("ShaderNodeBsdfTransparent")
    add = nb.new("ShaderNodeAddShader")
    nb.set(add.inputs[0], tr.outputs[0])
    nb.set(add.inputs[1], em.outputs[0])
    out = nb.new("ShaderNodeOutputMaterial")
    nb.set(out.inputs["Surface"], add.outputs[0])
    return mat


def moon_material():
    mat = bpy.data.materials.new("HF_SkyMoon")
    mat.use_nodes = True
    nb = NB(mat.node_tree)
    p = nb.new("ShaderNodeTexCoord").outputs["Object"]
    n1 = nb.smooth(nb.noise(p, 3.0, 6.0, 0.6, w=9.0).outputs["Fac"], 0.35, 0.70)
    base = nb.vmix(lin("#4A4A4C"), lin("#7A7876"), n1)
    principled(nb, base, 0.92, 0.10)
    return mat


def build_scene():
    sc = bpy.context.scene
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    sc.world = build_world()

    planet = uv_sphere("HF_SkyPlanet", PLANET_DIST * sin(PLANET_ANG_R), PLANET_DIR * PLANET_DIST)
    up = Vector((0, 0, 1))
    axis = (up - up.dot(PLANET_DIR) * PLANET_DIR).normalized()
    axis = Quaternion(PLANET_DIR, radians(22)) @ axis              # tilt bands on screen
    axis = (axis * cos(radians(18)) - PLANET_DIR * sin(radians(18))).normalized()
    planet.rotation_mode = "QUATERNION"
    planet.rotation_quaternion = up.rotation_difference(axis)
    planet.data.materials.append(planet_material())

    shell = uv_sphere("HF_SkyAtmo", PLANET_DIST * sin(PLANET_ANG_R) * 1.016, PLANET_DIR * PLANET_DIST)
    shell.data.materials.append(atmosphere_material())
    shell.visible_shadow = False

    moon = uv_sphere("HF_SkyMoon", MOON_DIST * sin(MOON_ANG_R), MOON_DIR * MOON_DIST)
    moon.data.materials.append(moon_material())

    sun = bpy.data.objects.new("HF_SkySun", bpy.data.lights.new("HF_SkySun", "SUN"))
    sun.data.energy = 2.4
    sun.data.angle = radians(0.5)
    sun.rotation_mode = "QUATERNION"
    sun.rotation_quaternion = up.rotation_difference(SUN_DIR)    # local +Z -> toward the sun
    sc.collection.objects.link(sun)

    cam = bpy.data.objects.new("HF_SkyCam", bpy.data.cameras.new("HF_SkyCam"))
    sc.collection.objects.link(cam)
    cam.location = (0, 0, 0)
    cam.rotation_euler = (radians(90), 0, 0)                      # look +Y, up +Z
    cam.data.clip_start, cam.data.clip_end = 0.1, 2000.0
    sc.camera = cam
    return sc, cam


def setup_render(sc, w, h, samples, filter_width=1.5):
    sc.render.engine = "CYCLES"
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        for kind in ("OPTIX", "CUDA", "HIP", "ONEAPI"):
            try:
                prefs.compute_device_type = kind
                prefs.get_devices()
                devs = [d for d in prefs.devices if d.type == kind]
                if devs:
                    for d in prefs.devices:
                        d.use = d.type == kind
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
    cy.transparent_max_bounces = 16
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
    print("[sky] device:", cy.device)


def render_panorama(sc, cam):
    cam.data.type = "PANO"
    try:
        cam.data.panorama_type = "EQUIRECTANGULAR"
    except Exception:
        cam.data.cycles.panorama_type = "EQUIRECTANGULAR"
    setup_render(sc, ARGS.res, ARGS.res // 2, ARGS.samples)
    sc.render.filepath = SKY_PATH
    t0 = time.time()
    bpy.ops.render.render(write_still=True)
    dt = time.time() - t0
    print("[sky] panorama %dx%d rendered in %.1f s -> %s" % (ARGS.res, ARGS.res // 2, dt, SKY_PATH))
    return dt


def render_previews(sc, cam):
    for ob in sc.objects:
        if ob.type != "CAMERA":
            ob.hide_render = True
    img = bpy.data.images.load(SKY_PATH, check_existing=False)
    wd = bpy.data.worlds.new("HF_SkyPreview")
    wd.use_nodes = True
    nb = NB(wd.node_tree)
    tc = nb.new("ShaderNodeTexCoord")
    mp = nb.new("ShaderNodeMapping", vector_type="VECTOR")
    nb.set(mp.inputs["Vector"], tc.outputs["Generated"])
    # Blender's environment lookup puts +X at the image centre; ours has +Y there.
    mp.inputs["Rotation"].default_value = (0.0, 0.0, radians(-90))
    env = nb.new("ShaderNodeTexEnvironment", interpolation="Cubic")
    env.image = img
    nb.set(env.inputs["Vector"], mp.outputs["Vector"])
    bgn = nb.new("ShaderNodeBackground")
    nb.set(bgn.inputs["Color"], env.outputs["Color"])
    out = nb.new("ShaderNodeOutputWorld")
    nb.set(out.inputs["Surface"], bgn.outputs[0])
    sc.world = wd

    cam.data.type = "PERSP"
    cam.data.lens_unit = "FOV"
    cam.data.sensor_fit = "HORIZONTAL"
    cam.data.angle = radians(90)
    setup_render(sc, 1600, 1000, 16, filter_width=1.0)
    for name, rx, rz in (("Front", 90, 0), ("Down", 50, 0), ("Back", 110, 180)):
        cam.rotation_euler = (radians(rx), 0.0, radians(rz))
        sc.render.filepath = os.path.join(PREV_DIR, "Sky_View_%s.png" % name)
        bpy.ops.render.render(write_still=True)
        print("[sky] preview", sc.render.filepath)

    small = bpy.data.images.load(SKY_PATH, check_existing=False)
    small.scale(2048, 1024)
    small.filepath_raw = os.path.join(PREV_DIR, "Sky_Panorama.png")
    small.file_format = "PNG"
    small.save()
    print("[sky] preview", small.filepath_raw)


def main():
    print("[sky] Milky Way band pole:", tuple(round(x, 4) for x in BAND_N))
    sc, cam = build_scene()
    if not ARGS.skip_pano:
        render_panorama(sc, cam)
    t0 = time.time()
    render_previews(sc, cam)
    print("[sky] previews in %.1f s" % (time.time() - t0))


main()
