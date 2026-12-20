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
assert "manager.endCaps = endCaps;" in bootstrap and "new EndCapGeometry" in (scripts / "CylinderEndCap.cs").read_text()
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
s.cycles.samples = 10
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
    mat.diffuse_color = (*color, alpha)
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


white = finish("Porcelain white", (0.86, 0.86, 0.86))
steel = finish("Graphite gray", (0.17, 0.17, 0.17))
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
        assert all(abs(z) <= L / 2 + 850 and x * x + y * y <= R**2 + 10 for x, y, z in vertices)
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


# The C# geometry test writes the actual local-space meshes. Split material
# groups into independently editable objects and discard unused back vertices.
for label, sign in [('A', 1), ('B', -1)]:
    vertices, groups = [], {}
    for line in (output / (label + '.obj')).read_text().splitlines():
        kind, *values = line.split()
        if kind == 'v':
            x, y, z = map(float, values)
            vertices.append((x, y, z + sign * L / 2))
        elif kind == 'g':
            faces = groups[values[0]] = []
        elif kind == 'f':
            faces.append(tuple(int(v) - 1 for v in values))
    assert vertices[0] == (0, 0, sign * (L / 2 + 800))
    for name, mat in [('Glazing', glass), ('White', white), ('Graphite', steel)]:
        faces = groups[name]
        used = sorted({i for face in faces for i in face})
        index = {v: i for i, v in enumerate(used)}
        obj = build(label + ' ' + name, [vertices[i] for i in used],
                    [tuple(index[v] for v in face) for face in faces], mat, True)
        obj.data.polygons.foreach_set('use_smooth', [True] * len(faces))

bpy.ops.object.camera_add()
camera = s.camera = bpy.context.object
camera.data.clip_end = 150000
camera.data.clip_start = 1
views = [
    ('A-oblique', (9500, -6500, 21600), (0, 0, 15000), 35),
    ('B-near', (2650, -780, -17700), (3660, 0, -16280), 36),
    ('A-side', (0, -12400, 16000), (0, 0, 16000), 42),
    ('Both-far', (36000, -25000, 11500), (0, 0, 0), 37),
    ('B-interior', (0, 0, -6200), (0, 0, -16000), 28),
]
for label, eye, target, lens in views:
    camera.location = eye
    camera.rotation_euler = (Vector(target) - Vector(eye)).to_track_quat('-Z', 'Y').to_euler()
    camera.data.lens = lens
    if label == 'A-side':
        camera.rotation_euler = (1.57079632679, 0, 0)
        camera.data.type = 'ORTHO'
        camera.data.ortho_scale = 10200
        s.render.resolution_y = 440
    elif label == 'Both-far':
        camera.data.type = 'ORTHO'
        camera.data.ortho_scale = 40000
        camera.rotation_euler.rotate_axis('Z', 1.57079632679)
        s.render.resolution_y = 440
    else:
        camera.data.type = 'PERSP'
        s.render.resolution_y = 864
    if label == 'A-oblique':
        sky.image.pack()
        for area in bpy.context.screen.areas:
            if area.type == 'VIEW_3D':
                area.spaces.active.clip_end = camera.data.clip_end
                area.spaces.active.region_3d.view_perspective = 'CAMERA'
        bpy.ops.wm.save_as_mainfile(filepath=str(output / 'Endcap-domes.blend'), compress=True)
        if '--model-only' in sys.argv:
            break
    s.render.filepath = str(output / (label + '.png'))
    bpy.ops.render.render(write_still=True)
