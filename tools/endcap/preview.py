"""Blender 4.3 review model. Run from the repository root with factory settings."""

import re
import sys
from pathlib import Path
from math import cos, sin, tau
import bpy
from mathutils import Vector

output = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
output.mkdir(exist_ok=True, parents=True)
scene = Path("Assets/Scenes/SampleScene.unity").read_text()
scripts = Path("Assets/Scripts")
manager = (scripts / "CylinderChunkManager.cs").read_text()
bootstrap = (scripts / "WorldBootstrap.cs").read_text()
assert (scripts / "WorldBootstrap.cs.meta").read_text().split("guid: ")[1].split()[0] in scene
assert "manager.GenerateWorld();" in bootstrap
assert "cap.Generate(world.radius, 16, angularChunks * angularResolution, 100f," in manager
assert "world.length * .5f, false" in manager and "-world.length * .5f, true" in manager
R, L, stripes = [
    int(re.search(r"^  " + key + r": (\d+)$", scene, re.M)[1])
    for key in ("radius", "length", "landStripes")
]
N = int(re.search("angularChunks = (\\d+)", manager)[1]) * int(
    re.search("angularResolution = (\\d+)", manager)[1]
)
assert (R, L, stripes, N) == (4000, 32000, 3, 288), "Recheck design against changed scene"
bpy.ops.wm.read_factory_settings(use_empty=True)
s = bpy.context.scene
s.render.engine = "CYCLES"
s.cycles.samples = 12
s.cycles.use_denoising = False
s.render.resolution_x, s.render.resolution_y = 1152, 864
s.render.resolution_percentage = 100
s.world = bpy.data.worlds.new("Sky")
s.world.use_nodes = True
wn = s.world.node_tree
bg = wn.nodes["Background"]
sky = wn.nodes.new("ShaderNodeTexEnvironment")
sky.image = bpy.data.images.load(str(Path("Assets/Materials/starfield_8k.png").resolve()))
mix = wn.nodes.new("ShaderNodeMixRGB")
mix.inputs[1].default_value = (0.24, 0.34, 0.48, 1)
wn.links.new(wn.nodes.new("ShaderNodeLightPath").outputs["Is Camera Ray"], mix.inputs[0])
wn.links.new(sky.outputs[0], mix.inputs[2])
wn.links.new(mix.outputs[0], bg.inputs[0])
for loc, power in [((1, -2, 3), 3.8), ((-2, 1, -2), 2.1)]:
    bpy.ops.object.light_add(type="SUN")
    sun = bpy.context.object
    sun.rotation_euler = Vector(loc).to_track_quat("Z", "Y").to_euler()
    sun.data.energy = power
    sun.data.angle = 0.08


def finish(name, color, alpha=1):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    shader = mat.node_tree.nodes["Principled BSDF"]
    shader.inputs["Base Color"].default_value = (*color, 1)
    shader.inputs["Alpha"].default_value = alpha
    shader.inputs["Roughness"].default_value = 0.32
    if alpha < 1:
        # Approximate the grazing-angle increase of CylinderGlass.
        nodes = mat.node_tree.nodes
        edge = nodes.new("ShaderNodeLayerWeight")
        ramp = nodes.new("ShaderNodeValToRGB")
        ramp.color_ramp.elements[0].color = (alpha, alpha, alpha, 1)
        ramp.color_ramp.elements[1].color = (0.35, 0.35, 0.35, 1)
        mat.node_tree.links.new(edge.outputs["Facing"], ramp.inputs[0])
        mat.node_tree.links.new(ramp.outputs[0], shader.inputs["Alpha"])
    return mat


ivory = finish("Porcelain", (0.83, 0.83, 0.73))
steel = finish("Anodized blue", (0.085, 0.19, 0.26))
amber = finish("Solar yellow", (1, 0.46, 0.045))
glass = finish("Glazing", (0.5, 0.65, 0.7), 0.025)
land = finish("Land proxy", (0.19, 0.36, 0.14))
wall = finish("Shell", (0.22, 0.19, 0.15))
proposed = []


def build(name, vertices, faces, material, concept=False):
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(vertices, [], faces)
    assert not mesh.validate()
    obj = bpy.data.objects.new(name, mesh)
    s.collection.objects.link(obj)
    mesh.materials.append(material)
    if concept:
        proposed.append(obj)
        assert all(abs(z) <= L / 2 and x * x + y * y <= R**2 + 0.01 for x, y, z in vertices)
    return obj


def point(i, r, z):
    angle = (i % N) * tau / N
    return (cos(angle) * r, sin(angle) * r, z)


# Simplified context, with the same six sector boundaries as CylinderChunk.
for i in range(6):
    a = i * N // 6
    radii = (R, R + 20) if i % 2 else (R, R + 300)
    for j, r in enumerate(radii):
        verts = [point(k, r, z) for k in range(a, a + 49) for z in (-L / 2, L / 2)]
        faces = [(k, k + 1, k + 3, k + 2) for k in range(0, 96, 2)]
        build("Reference shell", verts, faces, glass if i % 2 else (wall if j else land))
    if not i % 2:
        for z in (-L / 2, L / 2):
            build(
                "Reference land edge",
                [point(k, r, z) for k in range(a, a + 49) for r in radii],
                faces,
                wall,
            )


def end(sign):
    def depth(r):
        return 100 * (1 - (r / R) ** 2)

    def axial(d):
        return sign * (L / 2 - d)

    # Same fan, grid and diagonals as CylinderEndCap.Generate.
    verts = [(0, 0, axial(100))]
    faces = []
    for row in range(16):
        r = R * (row + 1) / 16
        for i in range(N):
            verts.append(point(i, r, axial(depth(r))))
            a = 1 + row * N + i
            b = 1 + row * N + (i + 1) % N
            if row == 0:
                faces.append((0, a, b))
            else:
                faces.extend([(a - N, a, b - N), (b - N, a, b)])
    if sign > 0:
        faces = [f[::-1] for f in faces]
    assert all(verts[-N + i] == point(i, R, sign * L / 2) for i in range(N))
    pane = build("Dish", verts, faces, glass)

    # Sweep closed sections over the same angular stations as the glass.
    def rail(name, section, mat, spans=((0, N),)):
        v, f = [], []
        m = len(section)
        for start, stop in spans:
            base = len(v)
            for i in range(start, stop + 1):
                v.extend(point(i, r, axial(d)) for r, d in section)
                if i == start:
                    continue
                for k in range(m):
                    a = len(v) - 2 * m + k
                    b = len(v) - 2 * m + (k + 1) % m
                    f.append((a, b, b + m, a + m))
            if stop - start < N:
                f.extend([tuple(range(base, base + m)), tuple(reversed(range(len(v) - m, len(v))))])
        build(name, v, f, mat, True)

    rail(
        "Rim",
        [(3830, 21), (3860, 1), (4000, 1), (4000, 94), (3970, 121), (3880, 121), (3830, 82)],
        steel,
    )
    rail(
        "Crown",
        [(3870, 0), (3980, 0), (3980, 127), (3870, 127)],
        ivory,
        [(i, i + 11) for i in range(0, N, 12)],
    )
    rail("Rim stripe", [(3848, 6), (3860, 1), (3860, 111), (3848, 101)], amber)
    for r, w, h, mat in [
        (490, 47, 42, steel),
        (540, 22, 48, ivory),
        (438, 9, 38, amber),
        (1500, 9, 11, ivory),
        (2500, 16, 19, steel),
        (2530, 7, 22, ivory),
        (3280, 8, 10, ivory),
    ]:
        d = depth(r)
        rail("Hoop", [(r - w, d - h), (r + w, d - h), (r + w, d + h), (r - w, d + h)], mat)

    # Tapered paired spars on band boundaries, lighter intermediate mullions.
    for major in (True, False):
        v, f = [], []
        for i in range(0, N, 12):
            if (i % 48 == 0) != major:
                continue
            angle = tau * i / N
            for side in ((-1, 1) if major else (0,)):
                for j in range(15):
                    r = 510 + j * 3350 / 14
                    w = (14 + 19 * j / 14) if major else 8
                    h = w * 1.1
                    offset = side * (w + 6 + 22 * j / 14)
                    a = len(v)
                    for t, z in [(-w, -h), (w, -h), (w, h), (-w, h)]:
                        v.append(
                            (
                                r * cos(angle) - (offset + t) * sin(angle),
                                r * sin(angle) + (offset + t) * cos(angle),
                                axial(max(1, depth(r) + z)),
                            )
                        )
                    if j:
                        for k in range(4):
                            b, c = a + k, a + (k + 1) % 4
                            f.append((b - 4, c - 4, c, b))
        build("Twin ribs" if major else "Mullions", v, f, ivory if major else steel, True)
    return pane


panes = [end(1), end(-1)]
assert len(proposed) % 2 == 0
half = len(proposed) // 2
for front, back in zip(proposed[:half] + panes[:1], proposed[half:] + panes[1:]):
    assert len(front.data.vertices) == len(back.data.vertices)
    for v, w in zip(front.data.vertices, back.data.vertices):
        assert (v.co.x, v.co.y, v.co.z) == (w.co.x, w.co.y, -w.co.z)
print(f"Validated {half} mirrored frame parts per end and {N} shell samples per dish")
bpy.ops.object.camera_add()
camera = s.camera = bpy.context.object
camera.data.clip_end = 100000
camera.data.clip_start = 1
views = [
    ("A-interior", (0, 0, 6000), (0, 0, 16000), 29),
    ("B-exterior", (0, 0, -27000), (0, 0, -16000), 32),
    ("A-oblique", (8300, -5500, 23400), (0, 0, 15300), 34),
    ("B-join", (2950, -940, -14300), (3740, 0, -16000), 38),
]
for label, eye, target, lens in views:
    camera.location = eye
    camera.rotation_euler = (Vector(target) - Vector(eye)).to_track_quat("-Z", "Y").to_euler()
    camera.data.lens = lens
    if label == "A-interior":
        sky.image.pack()
        for area in bpy.context.screen.areas:
            if area.type == "VIEW_3D":
                area.spaces.active.clip_end = camera.data.clip_end
                area.spaces.active.region_3d.view_perspective = "CAMERA"
        bpy.ops.wm.save_as_mainfile(filepath=str(output / "Endcap-study.blend"), compress=True)
        if "--model-only" in sys.argv:
            break
    for after in (False, True):
        for obj in proposed:
            obj.hide_render = not after
        for pane, sign in zip(panes, (1, -1)):
            # Unity's Cull Back hides the near dish when viewed from outside.
            pane.hide_render = not after and sign * eye[2] > L / 2
        s.render.filepath = str(output / (label + ("-after.png" if after else "-before.png")))
        bpy.ops.render.render(write_still=True)
