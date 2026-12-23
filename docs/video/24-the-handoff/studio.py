"""Five original animated inserts. Run in Blender with --background --factory-startup."""

from math import pi, cos, sin, sqrt, atan2, radians
from pathlib import Path
from mathutils import Vector, Matrix
import argparse
import bpy
import sys

TAU = pi * 2
FPS = 30
DURATION = dict(clock=108, context=170, climb=151, engineer=151, ident=142)
HOME = Path(__file__).resolve().parent.parent / ".cache" / "24-the-handoff" / "plates"
parser = argparse.ArgumentParser()
parser.add_argument("shot", choices=DURATION)
parser.add_argument("--size", type=int, default=100)
parser.add_argument("--samples", type=int, default=24)
parser.add_argument("--frames", help="Space-free list of frame numbers, or first:last")
parser.add_argument("--cpu", action="store_true")
parser.add_argument("--output", type=Path)
arg = parser.parse_args(sys.argv[sys.argv.index("--") + 1 :])
N = DURATION[arg.shot]
dest = arg.output or HOME / arg.shot
dest.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = "CYCLES"
sc.cycles.samples = arg.samples
sc.cycles.max_bounces = 6
sc.cycles.diffuse_bounces = 2
sc.cycles.glossy_bounces = 4
sc.cycles.transmission_bounces = 4
sc.cycles.sample_clamp_indirect = 3
sc.cycles.use_denoising = True
sc.cycles.adaptive_threshold = 0.013
sc.render.use_persistent_data = True
sc.render.resolution_x = 1920
sc.render.resolution_y = 1080
sc.render.resolution_percentage = arg.size
sc.render.use_motion_blur = True
sc.render.motion_blur_shutter = 0.42
sc.render.fps = FPS
sc.render.image_settings.file_format = "PNG"
sc.render.image_settings.color_mode = "RGB"
sc.render.image_settings.compression = 12
sc.frame_start = 0
sc.frame_end = N - 1
sc.view_settings.view_transform = "AgX"
sc.view_settings.look = "AgX - Medium High Contrast"
sc.view_settings.exposure = -0.65
if not arg.cpu and sys.platform == "darwin":
    devices = bpy.context.preferences.addons["cycles"].preferences
    devices.compute_device_type = "METAL"
    devices.get_devices()
    for device in devices.devices:
        device.use = device.type == "METAL"
    sc.cycles.device = "GPU"


def mix(a, b, t):
    return a + (b - a) * t


def sat(x):
    return max(0, min(1, x))


def ease(x):
    t = sat(x)
    return t * t * (3 - 2 * t)


def span(p, a, b):
    return ease((p - a) / (b - a))


def mat(name, rgb, metallic=0, rough=0.28, emit=0, texture=0, clearcoat=0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    shader = m.node_tree.nodes.get("Principled BSDF")
    ins = shader.inputs
    ins["Base Color"].default_value = (*rgb, 1)
    ins["Metallic"].default_value = metallic
    ins["Roughness"].default_value = rough
    ins["Coat Weight"].default_value = clearcoat
    if emit:
        ins["Emission Color"].default_value = (*rgb, 1)
        ins["Emission Strength"].default_value = emit
    if texture:
        nodes = m.node_tree.nodes
        wire = m.node_tree.links.new
        coords = nodes.new("ShaderNodeTexCoord")
        noise = nodes.new("ShaderNodeTexNoise")
        noise.inputs["Scale"].default_value = 104
        noise.inputs["Detail"].default_value = 2.3
        bump = nodes.new("ShaderNodeBump")
        bump.inputs["Strength"].default_value = texture
        bump.inputs["Distance"].default_value = 0.012
        wire(coords.outputs["Object"], noise.inputs["Vector"])
        wire(noise.outputs["Fac"], bump.inputs["Height"])
        wire(bump.outputs[0], ins["Normal"])
    return m


black = mat("Powder coat", (0.017, 0.018, 0.022), 0.38, 0.41, texture=0.14)
tire = mat("Elastomer", (0.007, 0.008, 0.011), 0.08, 0.53)
metal = mat("Satin aluminium", (0.42, 0.455, 0.49), 0.94, 0.23, texture=0.052)
slate = mat("Machined graphite", (0.072, 0.079, 0.097), 0.82, 0.31, texture=0.105)
chrome = mat("Edge polish", (0.7, 0.74, 0.77), 1, 0.135)
dial = mat("Vitreous enamel", (0.006, 0.006, 0.009), 0.52, 0.29, clearcoat=0.18)
ceramic = mat("Porcelain", (0.80, 0.72, 0.59), 0.18, 0.25, texture=0.03, clearcoat=0.18)
paper = mat("Ivory stock", (0.80, 0.759, 0.68), 0.03, 0.54, texture=0.12)
white = mat("Warm markings", (0.89, 0.86, 0.8), 0.15, 0.34, 0.13)
grey = mat("Pewter", (0.23, 0.235, 0.25), 0.4, 0.34)
red = mat("Signal lacquer", (0.72, 0.028, 0.004), 0.27, 0.225, 0.13, texture=0.025, clearcoat=0.44)
ruby = mat("Vermilion lens", (0.78, 0.021, 0.003), 0.46, 0.188, 0.16, clearcoat=0.27)
on = mat("Live", (1, 0.042, 0.006), 0.18, 0.23, 3.9)
warm = mat("Ivory LED", (1, 0.87, 0.71), 0.18, 0.27, 2.85)
amber = mat("Waiting", (1, 0.35, 0.015), 0.18, 0.27, 1.6)


def shape(name, verts, faces, loc, material, bevel=0, parent=None, smooth=False):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    sc.collection.objects.link(obj)
    obj.parent = parent
    obj.location = loc
    mesh.materials.append(material)
    if smooth:
        for f in mesh.polygons:
            f.use_smooth = True
    if bevel:
        edge = obj.modifiers.new("Cut edge", "BEVEL")
        edge.width = bevel
        edge.segments = 4 if bevel < 0.06 else 8
        edge.harden_normals = True
        edge.limit_method = "ANGLE"
        normal = obj.modifiers.new("Weighted flats", "WEIGHTED_NORMAL")
        normal.keep_sharp = True
    return obj


def group(name, loc=(0, 0, 0), parent=None):
    obj = bpy.data.objects.new(name, None)
    sc.collection.objects.link(obj)
    obj.parent = parent
    obj.location = loc
    return obj


def extrude(points, height, pos, material, edge=0, parent=None):
    verts = [(x, y, z) for z in (-height / 2, height / 2) for x, y in points]
    n = len(points)
    faces = [tuple(reversed(range(n))), tuple(range(n, 2 * n))]
    faces.extend((i, (i + 1) % n, (i + 1) % n + n, i + n) for i in range(n))
    return shape("Stock", verts, faces, pos, material, edge, parent)


def slab(pos, dims, material, edge=0.018, parent=None, angle=0, corner=0):
    x, y, z = [n * 0.5 for n in dims]
    if corner:
        r = min(x, y, corner)
        pts = []
        for i, (a, b) in enumerate([(x - r, y - r), (-x + r, y - r), (-x + r, -y + r), (x - r, -y + r)]):
            for j in range(11):
                theta = (i + j / 10) * pi / 2
                pts.append((a + r * cos(theta), b + r * sin(theta)))
    else:
        pts = [(-x, -y), (x, -y), (x, y), (-x, y)]
    obj = extrude(pts, z * 2, pos, material, edge, parent)
    obj.rotation_euler.z = angle
    return obj


def turn(profile, material, pos=(0, 0, 0), edge=0, parent=None, n=160):
    # The section runs anticlockwise in radius and height. Each ring shares its seam.
    vs = [(r * cos(i * TAU / n), r * sin(i * TAU / n), z) for r, z in profile for i in range(n)]
    faces = []
    for j in range(len(profile)):
        a = j * n
        b = (j + 1) % len(profile) * n
        for i in range(n):
            k = (i + 1) % n
            faces.append((a + i, a + k, b + k, b + i))
    return shape("Lathe", vs, faces, pos, material, edge, parent, True)


def optic(profile, material, pos, parent, n=144):
    """A closed lens. Each optical pole has a single vertex and a continuous normal."""
    points = [(0, 0, profile[0][1])]
    for r, z in profile[1:-1]:
        points.extend((r * cos(i * TAU / n), r * sin(i * TAU / n), z) for i in range(n))
    cap = len(points)
    points.append((0, 0, profile[-1][1]))
    faces = []
    for i in range(n):
        k = (i + 1) % n
        faces.extend([(0, 1 + k, 1 + i), (cap - n + i, cap - n + k, cap)])
        for row in range(len(profile) - 3):
            a = 1 + row * n
            b = a + n
            faces.append((a + i, a + k, b + k, b + i))
    return shape("Polished glass", points, faces, pos, material, parent=parent, smooth=True)


def ring(r, ri, h, z, material, edge=0.012, parent=None, x=0, y=0, n=160):
    return turn([(ri, -h / 2), (r, -h / 2), (r, h / 2), (ri, h / 2)], material, (x, y, z), edge, parent, n)


def puck(r, h, z, material, edge=0.012, parent=None, x=0, y=0, n=128):
    pts = [(r * cos(i * TAU / n), r * sin(i * TAU / n)) for i in range(n)]
    body = extrude(pts, h, (x, y, z), material, edge, parent)
    for f in body.data.polygons:
        f.use_smooth = len(f.vertices) == 4
    return body


def ball(pos, radius, material, parent=None):
    bpy.ops.mesh.primitive_uv_sphere_add(segments=80, ring_count=48, radius=radius, location=pos)
    obj = bpy.context.object
    for f in obj.data.polygons:
        f.use_smooth = True
    obj.data.materials.append(material)
    obj.parent = parent
    return obj


def screw(x, y, z, r=0.066, parent=None):
    puck(r * 1.15, 0.012, z, tire, 0.005, parent, x, y, 32)
    puck(r, 0.024, z + 0.006, metal, 0.008, parent, x, y, 40)
    puck(r * 0.46, 0.007, z + 0.018, tire, 0.002, parent, x, y, 6)


def radial(radius, z, length, width, height, count, material, parent=None, first=0, step=None, omit=0):
    vs, fs = [], []
    for i in range(count):
        if omit and not i % omit:
            continue
        a = first + i * (step or TAU / count)
        n = len(vs)
        for side in [-1, 1]:
            for dx, dy in [(-1, -1), (1, -1), (1, 1), (-1, 1)]:
                r = radius + length * 0.5 * dx
                w = width * 0.5 * dy
                vs.append((r * cos(a) - w * sin(a), r * sin(a) + w * cos(a), z + height * 0.5 * side))
        fs.extend(
            tuple(n + t for t in f)
            for f in ((3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5), (2, 3, 7, 6), (3, 0, 4, 7))
        )
    return shape("Graticule", vs, fs, (0, 0, 0), material, min(width, length, height) * 0.22, parent)


def light(loc, energy, color, size, height=None, aim=(0, 0, 0.4)):
    data = bpy.data.lights.new("Softbox", "AREA")
    data.energy = energy
    data.color = color
    data.shape = "RECTANGLE" if height else "DISK"
    data.size = size
    if height:
        data.size_y = height
    obj = bpy.data.objects.new("Softbox", data)
    sc.collection.objects.link(obj)
    obj.location = loc
    obj.rotation_euler = (Vector(aim) - Vector(loc)).to_track_quat("-Z", "Y").to_euler()
    return obj


sc.world = bpy.data.worlds.new("Studio")
sc.world.color = (0.075, 0.08, 0.092)
light((-3, -4, 7.5), 382, (1, 0.88, 0.76), 5, 2)
light((4, 3, 5), 510, (0.76, 0.855, 1), 4, 0.86)
light((-5, 3, 2.18), 510, (1, 0.175, 0.045), 4, 0.75)
light((0.05, 4.5, 6.3), 152, (1, 0.96, 0.87), 5, 0.7)
light((2, -4, 2), 105, (0.78, 0.87, 1), 3, 0.22)
slab((0, 0, -0.52), (88, 88, 0.48), black, 0.06)
lens = bpy.data.cameras.new("Macro")
cam = bpy.data.objects.new("Macro", lens)
sc.collection.objects.link(cam)
sc.camera = cam
lens.dof.use_dof = True
lens.dof.aperture_blades = 9
lens.clip_start = 0.05


def key(obj, frame, *properties):
    for field in properties:
        obj.keyframe_insert(data_path=field, frame=frame)


def camera(frame, loc, look, focus, focal=55, ap=0.55, roll=0):
    cam.location = loc
    cam.rotation_euler = (
        (Vector(look) - Vector(loc)).to_track_quat("-Z", "Y").to_matrix() @ Matrix.Rotation(roll, 3, "Z")
    ).to_euler()
    lens.lens = focal
    lens.dof.focus_distance = (Vector(focus) - Vector(loc)).dot(
        cam.rotation_euler.to_matrix() @ Vector((0, 0, -1))
    )
    lens.dof.aperture_fstop = ap
    key(cam, frame, "location", "rotation_euler")
    key(lens, frame, "lens", "dof.focus_distance", "dof.aperture_fstop")


def timeline():
    for frame in range(-1, N + 1):
        yield frame, frame / (N - 1)


def logo(z, scale=1, parent=None):
    r = 0.5 * scale
    ring(r * 1.085, r * 0.915, 0.052 * scale, z, metal, 0.013 * scale, parent)
    dots = []
    for j in range(5):
        theta = pi * 0.5 + j * TAU / 5
        x, y = cos(theta) * r, sin(theta) * r
        puck(0.214 * scale, 0.07 * scale, z + 0.015 * scale, dial, 0.017 * scale, parent, x, y)
        cap = puck(0.167 * scale, 0.076 * scale, z + 0.046 * scale, ruby, 0.033 * scale, parent, x, y)
        dots.append(cap)
    return dots


def housing():
    for r, h, z, m in [
        (2.65, 0.47, -0.015, tire),
        (2.59, 0.33, 0.255, metal),
        (2.596, 0.08, 0.22, black),
        (2.56, 0.36, 0.59, slate),
        (2.48, 0.18, 0.81, black),
    ]:
        puck(r, h, z, m, 0.034)
    radial(2.565, 0.563, 0.048, 0.034, 0.24, 280, metal)
    ring(2.53, 2.31, 0.102, 0.792, chrome, 0.016)
    ring(2.485, 2.32, 0.115, 0.843, red, 0.023)
    ring(2.325, 2.26, 0.124, 0.876, chrome, 0.022)
    ring(2.248, 2.22, 0.042, 0.89, slate, 0.007)
    puck(2.22, 0.158, 0.81, dial, 0.052)
    radial(2.382, 0.903, 0.073, 0.018, 0.011, 120, tire, omit=5)
    radial(2.397, 0.903, 0.117, 0.037, 0.012, 24, white)
    for side in [-1, 1]:
        x = side * 2.716
        for r, len_, m in [(0.41, 0.38, slate), (0.337, 0.41, chrome), (0.303, 0.445, ruby)]:
            crown = puck(r, len_, 0.299, m, 0.022, None, x, 0)
            crown.rotation_euler.y = pi / 2
        for j in [-1, 1]:
            screw(side * 2.31, j * 2.27, -0.255, 0.095)
    for rad in [2.73, 2.794, 2.829, 3.37, 3.43, 4.63, 6.87]:
        ring(rad + 0.016, rad, 0.013, -0.277, slate, 0.004)
    radial(3.104, -0.27, 0.30, 0.038, 0.019, 180, tire)


def seven(x, y, digit):
    segs = ["abcdef", "bc", "abdeg", "abcdg", "bcfg", "acdfg", "acdefg", "abc", "abcdefg", "abcdfg"]
    for letter, px, py, angle in [
        ("a", 0, 0.51, 0),
        ("g", 0, 0, 0),
        ("d", 0, -0.51, 0),
        ("b", 0.228, 0.256, 90),
        ("c", 0.228, -0.256, 90),
        ("f", -0.228, 0.256, 90),
        ("e", -0.228, -0.256, 90),
    ]:
        length = 0.202 if not angle else 0.233
        pts = [
            (-length, 0),
            (0.05 - length, -0.049),
            (length - 0.05, -0.049),
            (length, 0),
            (length - 0.05, 0.049),
            (0.05 - length, 0.049),
        ]
        lit = letter in segs[digit]
        lamp = extrude(pts, 0.031, (x + px, y + py, 0.914), warm if lit else black, 0.009)
        lamp.rotation_euler.z = radians(angle)


def clock():
    housing()
    ring(1.991, 1.979, 0.008, 0.894, slate, 0.002)
    radial(2.115, 0.901, 0.082, 0.013, 0.011, 120, grey, omit=10)
    radial(2.093, 0.901, 0.172, 0.028, 0.015, 12, white)
    for x, number in [(-1.447, 1), (-0.69, 0), (0.334, 1), (1.119, 5)]:
        seven(x, 0.022, number)
    for y in [-0.138, 0.182]:
        puck(0.061, 0.028, 0.916, on, 0.009, None, -0.177, y, 40)
    small = group("Brand", (0, 1.266, 0.91))
    logo(0, 0.54, small)
    for i in range(-3, 4):
        slab(
            (i * 0.175, -1.072, 0.912),
            (0.116, 0.061, 0.028),
            [on, on, amber, slate, slate, slate, slate][i + 3],
            0.01,
        )
    needle = group("Sweep")
    radial(2.146, 0.958, 0.233, 0.067, 0.041, 1, on, needle)
    radial(2.147, 0.955, 0.218, 0.039, 0.039, 6, red, needle, 0.046, 0.036)
    ring(2.18, 2.174, 0.01, 0.922, red, 0.003)
    for f, p in timeline():
        u = span(p, -0.18, 0.68)
        v = span(p, 0.53, 1.15)
        a = -(0.11 + p * 0.45) - TAU * mix(0.55, 0.96, u)
        needle.rotation_euler.z = a
        key(needle, f, "rotation_euler")
        camera(
            f,
            (mix(-1.16, 0.005, u), -4.2 + 2.05 * u - 0.48 * v, 3.06 + 7.37 * u - 0.38 * v),
            (mix(-1.22, -0.05, u), mix(-1.567, 0.144, u), 0.85),
            (-0.08, -1.65 + 1.65 * u, 0.934),
            63 - 6 * u,
            0.215 + 0.31 * u,
            0.198 * (1 - u) - 0.04 * v,
        )


def ident():
    housing()
    rotor = group("Hub", (0, 0, 0.906))
    lights = logo(0.0, 2.25, rotor)
    radial(2.07, 0.897, 0.065, 0.014, 0.015, 100, grey)
    for f, p in timeline():
        u = span(p, -0.24, 0.7)
        v = span(p, 0.02, 0.68)
        rotor.rotation_euler.z = -((1 - v) ** 1.5) * TAU * 0.48
        key(rotor, f, "rotation_euler")
        for i, bulb in enumerate(lights):
            bulb.location.z = 0.103 + 0.235 * (1 - span(p, 0.025 + 0.071 * i, 0.44 + 0.05 * i))
            key(bulb, f, "location")
        camera(
            f,
            (-2.7 * (1 - u), -4.69 + 4.685 * u, 3.175 + 8.53 * u + 1.04 * p),
            (0, -0.82 * (1 - u), 0.77),
            (0, -0.97 * (1 - u), 1),
            53,
            0.244 + 0.61 * u,
            -0.05 * (1 - u),
        )


def label(string, location, size, ink, parent=None):
    data = bpy.data.curves.new("Face", type="FONT")
    data.body = string
    data.align_x = "CENTER"
    data.align_y = "CENTER"
    data.size = size
    data.extrude = 0.002
    data.materials.append(ink)
    obj = bpy.data.objects.new("Face", data)
    sc.collection.objects.link(obj)
    obj.location = location
    obj.parent = parent
    return obj


def plinth():
    slab((0, 0, -0.185), (6, 5.35, 0.19), tire, 0.055, corner=0.49)
    slab((0, 0, -0.068), (5.96, 5.3, 0.125), slate, 0.044, corner=0.46)
    slab((0, 0, 0.004), (5.87, 5.21, 0.064), black, 0.025, corner=0.42)
    for side in [-1, 1]:
        for j in [-1, 1]:
            screw(2.62 * side, 2.33 * j, 0.045, 0.069)
    for i in range(3):
        slab((2.17, 1.91 - 0.152 * i, 0.044), (0.6, 0.075, 0.021), tire, 0.01, corner=0.032)


def context():
    plinth()
    for i in range(4):
        sheet = group("Document", (-0.19 + i * 0.07, 0.20 - i * 0.067, 0.093 + 0.095 * i))
        sheet.rotation_euler.z = radians(24 - 6 * i)
        slab((0, 0, 0), (2.72, 3.45, 0.085), [slate, metal, red, paper][i], 0.026, sheet, corner=0.143)
        for j in range(5):
            x = 1.145 - j * 0.56
            puck(0.058, 0.008, 0.043, tire, 0.001, sheet, x, 1.51, 28)
    slab((-0.63, 1.133, 0.046), (0.945, 0.133, 0.012), black, 0.004, sheet, corner=0.028)
    for i in range(3):
        slab((-0.03, 0.854 - 0.129 * i, 0.047), (2.108, 0.053, 0.012), grey, 0.005, sheet)
    for i in range(4):
        m = red if i == 1 else slate
        y = 0.282 - i * 0.453
        if i == 1:
            label("3", (-1.005, y, 0.055), 0.257, m, sheet)
            # A flagged one remains distinct when the lens crosses the page.
            digit = [
                (0, 0),
                (0.111, 0),
                (0.111, 0.025),
                (0.070, 0.025),
                (0.070, 0.175),
                (0.047, 0.175),
                (0.003, 0.142),
                (0.017, 0.122),
                (0.042, 0.141),
                (0.042, 0.025),
                (0, 0.025),
            ]
            extrude(digit, 0.004, (-0.919, y - 0.084, 0.055), m, 0.0007, sheet)
        else:
            label(str(32 - i), (-0.932, y, 0.055), 0.257, m, sheet)
        slab((0.22, y + 0.05, 0.045), (1.68, 0.081, 0.01), m, 0.0035, sheet, corner=0.019)
        slab(
            (-0.098 + i * 0.025, y - 0.073, 0.045),
            (1.044 + i * 0.05, 0.055, 0.01),
            grey,
            0.004,
            sheet,
            corner=0.014,
        )
    slab((0.0, -0.171, 0.045), (2.46, 0.39, 0.004), ceramic, 0.001, sheet, corner=0.035)
    for i in [0, 1]:
        slab(
            (1.47, 1.118 - 0.435 * i, 0.02),
            (0.239, 0.281, 0.104),
            [red, metal][i],
            0.022,
            sheet,
            corner=0.053,
        )
    # Double-convex glass over the failed row. Its focus travels down the page.
    lensMat = mat("Optical glass", (0.974, 0.99, 1), 0, 0.015)
    pbr = lensMat.node_tree.nodes.get("Principled BSDF")
    pbr.inputs["Transmission Weight"].default_value = 1
    pbr.inputs["IOR"].default_value = 1.51
    reader = group("Loupe")
    ring(0.945, 0.822, 0.193, 0.04, metal, 0.032, reader)
    ring(0.957, 0.838, 0.098, 0.021, red, 0.022, reader)
    ring(0.937, 0.806, 0.084, 0.122, chrome, 0.019, reader)
    ring(0.874, 0.784, 0.087, 0.137, black, 0.015, reader)
    radial(0.836, 0.179, 0.058, 0.011, 0.01, 80, white, reader, omit=5)
    radial(0.839, 0.18, 0.069, 0.021, 0.011, 16, red, reader)
    arc = [(0.807 * i / 40, 0.045 + 0.12 * (1 - (i / 40) ** 2)) for i in range(41)]
    glass = optic([(r, -z) for r, z in arc] + arc[::-1], lensMat, (0, 0, 0.043), reader)
    glass.visible_shadow = False
    handle = group("Grip", parent=reader)
    handle.rotation_euler.z = radians(-29)
    for x, length, r, ink in [
        (1.122, 0.454, 0.105, chrome),
        (1.37, 0.23, 0.171, red),
        (1.998, 1.125, 0.194, slate),
        (2.557, 0.184, 0.18, chrome),
        (2.679, 0.122, 0.158, ruby),
    ]:
        part = puck(r, length, 0, ink, 0.032, handle, x, 0, 64)
        part.rotation_euler.y = pi * 0.5
    for i in range(11):
        ridged = ring(0.197, 0.178, 0.028, 0.0, tire, 0.007, handle, 1.63 + i * 0.067, 0, 64)
        ridged.rotation_euler.y = pi * 0.5
    for f, p in timeline():
        scan = span(p, 0.08, 0.593)
        reader.location = (
            0.473 - 1.371 * scan,
            0.91 - 1.39 * scan,
            1.157 - 0.218 * scan + 0.018 * sin(TAU * p),
        )
        reader.rotation_euler = (0.11 - 0.10 * scan, 0.087 - 0.13 * scan, 0.19 - 0.17 * scan)
        key(reader, f, "location", "rotation_euler")
        w = span(p, -0.12, 0.54)
        camera(
            f,
            (-1.3 - 1.24 * w, -5.735 + 2.15 * p, 5.27 + 4.08 * w + 0.70 * p),
            (-0.023 - 1.733 * w, 0.064 - 0.34 * w, 0.711),
            (-0.34, -0.34, 0.628),
            64 - 7 * w,
            0.215 + 0.28 * w,
            -0.115 + 0.195 * p,
        )


def climb():
    plinth()
    base = group("Escapement", (-0.015, 0, 0))
    base.rotation_euler.z = radians(14)
    bottom = 0.182
    slab((0, 0, 0.12), (4.61, 2.94, 0.16), slate, 0.036, base, corner=0.37)
    slab((0, 0, 0.216), (4.44, 2.77, 0.07), chrome, 0.028, base, corner=0.33)
    slab((0, 0, 0.267), (4.41, 2.72, 0.069), dial, 0.027, base, corner=0.32)
    columns = []
    xs = [-1.286, 0, 1.286]
    tops = [0.845, 1.548, 2.251]
    for i, (x, z) in enumerate(zip(xs, tops)):
        h = z - bottom
        keys = group("Step", (x, 0.0, bottom), base)
        columns.append(keys)
        slab((0, 0, h / 2 - 0.096), (1.183, 1.73, h - 0.192), slate, 0.048, keys, corner=0.092)
        slab((0, 0, h - 0.159), (1.183, 1.752, 0.097), metal, 0.022, keys, corner=0.086)
        slab((0, 0, h - 0.103), (1.183, 1.75, 0.021), red, 0.007, keys, corner=0.092)
        slab((0, 0, h - 0.044), (1.206, 1.769, 0.088), ceramic, 0.035, keys, corner=0.097)
        puck(0.474, 0.009, h + 0.001, metal, 0.003, keys)
        puck(0.431, 0.008, h + 0.007, black, 0.003, keys)
        ring(0.386, 0.37, 0.011, h + 0.01, red, 0.004, keys)
        txt = label("0" + str(i + 1), (0, -0.87, h - 0.36), 0.263, white, keys)
        txt.rotation_euler.x = pi / 2
        for j in [-1, 1]:
            slab((0, j * 1.09, 0.307), (1.1, 0.065, 0.017), tire, 0.006, keys, corner=0.023)
            slab((0, j * 1.09, 0.318), (0.32, 0.035, 0.012), on, 0.004, keys, corner=0.017)
    for side in [-1, 1]:
        for i in range(15):
            slab((side * 2.105, 0.102 * (i - 7), 0.312), (0.079, 0.046, 0.020), slate, 0.005, base)
        screw(side * 2.06, -1.137, 0.306, 0.05, base)
        screw(side * 2.06, 1.137, 0.306, 0.05, base)
    pearl = ball((0, 0, 0), 0.385, ruby, base)
    for z in [-0.091, 0.091]:
        ring(sqrt(0.3854**2 - z**2), sqrt(0.3854**2 - z**2) - 0.008, 0.008, z, red, 0.003, pearl)
    # Between impacts the ball follows a ballistic arc. Each key gives under the impact.
    points = [
        (-0.11, -2.475, 2.015),
        (0.155, xs[0], tops[0]),
        (0.402, xs[1], tops[1]),
        (0.649, xs[2], tops[2]),
        (0.819, xs[2], tops[2]),
        (0.913, xs[2], tops[2]),
        (0.953, xs[2], tops[2]),
        (1.2, xs[2], tops[2]),
    ]
    for f, p in timeline():
        for i, obj in enumerate(columns):
            dt = p - points[i + 1][0]
            obj.location.z = bottom - 0.063 * sin(pi * sat(dt / 0.072)) ** 2
            key(obj, f, "location")
        j = next(k for k in range(1, len(points)) if p < points[k][0])
        t0, x0, z0 = points[j - 1]
        t1, x1, z1 = points[j]
        v = (p - t0) / (t1 - t0)
        lift = 0.5 * 5.36 * (N / FPS) ** 2 * (p - t0) * (t1 - p) if j < 7 else 0
        x = mix(x0, x1, v)
        pearl.location = (x, 0, mix(z0, z1, v) + lift + 0.397)
        pearl.rotation_euler.y = 1.65 * x
        key(pearl, f, "location", "rotation_euler")
        camera(
            f,
            (2.76 - 5.86 * p, -9.3 - 0.78 * p, 7.34 - 1.28 * p),
            (-1.814 + 0.093 * p, 0.16, 1.22 + 0.42 * span(p, 0.285, 0.493) - 0.202 * span(p, 0.756, 1.01)),
            (x, 0, mix(0.89, 2.363, p)),
            49.2 - 2.35 * p,
            0.54 + 0.179 * p,
            -0.06 + 0.097 * p,
        )


def engineer():
    plinth()
    g = group("Dynamometer")
    g.rotation_euler.z = -0.113
    # Two independent sweep hands start together and settle against separate measuring stops.
    for r, h, z, m in [
        (2.15, 0.264, 0.186, slate),
        (2.12, 0.106, 0.326, chrome),
        (2.075, 0.124, 0.42, metal),
        (2.037, 0.088, 0.512, tire),
        (1.973, 0.088, 0.573, red),
        (1.799, 0.071, 0.611, paper),
    ]:
        puck(r, h, z, m, 0.032, g)
    ring(1.886, 1.767, 0.075, 0.639, chrome, 0.027, g)
    ring(1.754, 1.73, 0.035, 0.648, slate, 0.01, g)
    for i in range(8):
        theta = i * pi / 4
        screw(1.921 * cos(theta), 1.921 * sin(theta), 0.623, 0.035, g)
    for index in range(61):
        angle = radians(225 - index * 4.5)
        wide = index % 5 == 0
        length = 0.205 if wide else 0.1
        pos = 1.59 - length / 2
        m = red if index >= 50 else dial
        slab(
            (pos * cos(angle), pos * sin(angle), 0.651),
            (length, 0.032 if wide else 0.016, 0.01),
            m,
            0.003,
            g,
            angle,
        )
        if wide and index % 10 == 0:
            label(str(index), (1.219 * cos(angle), 1.219 * sin(angle), 0.658), 0.19, m, g)
    ring(0.888, 0.88, 0.014, 0.654, grey, 0.003, g)
    needles = []
    for j, m in enumerate([slate, red]):
        hand = group("Indicator", (0, 0, 0.734 + 0.077 * j), g)
        needles.append(hand)
        extrude(
            [(-0.335, -0.081), (0, -0.065), (1.494, -0.023), (1.494, 0.023), (0, 0.065), (-0.335, 0.081)],
            0.052,
            (0, 0, 0),
            m,
            0.017,
            hand,
        )
        puck(0.098, 0.043, 0.022, chrome, 0.008, hand, -0.281, 0, 48)
        x = -0.344 + j * 0.688
        slab((x, -1.243, 0.661), (0.573, 0.369, 0.039), m, 0.019, g, corner=0.076)
        label("AB"[j], (x, -1.24, 0.69), 0.294, white, g)
    for r, h, z, m in [
        (0.23, 0.115, 0.693, metal),
        (0.174, 0.173, 0.796, chrome),
        (0.115, 0.073, 0.891, black),
        (0.056, 0.046, 0.927, red),
    ]:
        puck(r, h, z, m, 0.021, g)
    for x in [-2.409, 2.409]:
        for i in range(3):
            y = i * 0.26 - 0.27
            puck(0.088, 0.028, 0.051, tire, 0.01, g, x, y, 40)
            puck(0.057, 0.044, 0.076, on if i == 0 else slate, 0.022, g, x, y, 40)
    for f, p in timeline():
        u = span(p, -0.08, 0.52)
        camera(
            f,
            (-3.16 + 2.546 * u, -3.312 - 2.086 * p, 4.57 + 4.095 * u),
            (-0.653 - 0.964 * u, 0.516 - 0.68 * u, 0.568),
            (-0.297, 0.66 - 0.713 * u, 0.686),
            60 - 13 * u,
            0.204 + 0.51 * u,
            -0.18 + 0.27 * p,
        )
        for j, obj in enumerate(needles):
            k = p - 0.093
            t = span(k, -0.012, 0.293 + 0.143 * (1 - j))
            jiggle = sin(k * 44) * (1 - span(k, 0.306, 0.674)) * 0.05
            obj.rotation_euler.z = radians(225 - (202 if j == 0 else 74) * t) + jiggle
            key(obj, f, "rotation_euler")


if arg.shot in globals():
    globals()[arg.shot]()
else:
    raise ValueError("Unknown camera")
if not arg.frames:
    frames = range(N)
elif ":" in arg.frames:
    a, b = map(int, arg.frames.split(":"))
    frames = range(a, b + 1)
else:
    frames = map(int, arg.frames.split(","))
for frame in frames:
    assert 0 <= frame < N
    filename = dest / f"{frame:04d}.png"
    if filename.exists():
        continue
    sc.frame_set(frame)
    sc.render.filepath = str(filename)
    bpy.ops.render.render(write_still=True)
    print("Rendered", filename, flush=True)
