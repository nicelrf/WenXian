"""Bake the two mud-track tiles using the Songling ground projection.

blender -b --factory-startup --python-exit-code 1 -P Tests/BakeProduceTracks.py -- Art/Songling/ProduceTracks.png
"""

import math
from pathlib import Path
import sys

import bpy
from mathutils import Vector, noise

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from BakeProduceGrass import Patch, pigment


def smooth(lo, hi, value):
    t = min(1, max(0, (value - lo) / (hi - lo)))
    return t * t * (3 - 2 * t)


def mud_material():
    mat = bpy.data.materials.new("湿泥与踏痕")
    mat.use_nodes = True
    tree = mat.node_tree
    color = tree.nodes.new("ShaderNodeVertexColor")
    color.layer_name = "Pigment"
    clay = tree.nodes.get("Principled BSDF")
    clay.inputs["Roughness"].default_value = .89
    clay.inputs["Specular IOR Level"].default_value = .20
    clear = tree.nodes.new("ShaderNodeBsdfTransparent")
    fade = tree.nodes.new("ShaderNodeMixShader")
    tree.links.new(color.outputs["Color"], clay.inputs["Base Color"])
    tree.links.new(color.outputs["Alpha"], fade.inputs[0])
    tree.links.new(clear.outputs[0], fade.inputs[1])
    tree.links.new(clay.outputs[0], fade.inputs[2])
    tree.links.new(fade.outputs[0], tree.nodes.get("Material Output").inputs[0])
    return mat


PAW = (
    (0, -.57, 1.20, .92), (-.48, -.83, .64, .58), (.50, -.90, .61, .58),
    (-1.16, .69, .40, .55), (-.42, 1.40, .44, .64),
    (.43, 1.49, .44, .61), (1.22, .83, .40, .52),
)
HOOF = ((-.56, .12, .39, 1.27), (.55, .15, .39, 1.30))

class Print:
    def __init__(self, x, y, angle, size, depth, pads):
        self.x, self.y, self.size, self.depth = x, y, size, depth
        self.cos, self.sin = math.cos(angle), math.sin(angle)
        self.pads = pads

    def sample(self, x, y, grain):
        dx, dy = (x - self.x) / self.size, (y - self.y) / self.size
        u, v = dx * self.sin - dy * self.cos, dx * self.cos + dy * self.sin
        nearest = min(math.hypot((u - a) / ru, (v - b) / rv) for a, b, ru, rv in self.pads)
        nearest += grain * .16
        depth = (1 - smooth(.38, 1.03, nearest)) * self.depth
        rim = smooth(.68, 1.01, nearest) * (1 - smooth(1.04, 1.70, nearest)) * self.depth
        contact = 1 - smooth(.52, 1.53, math.hypot(u / 2.48, (v - .18) / 2.90) + grain * .25)
        return depth, rim, contact


def track_patch(center, trail, pads, seed, material, worn=False):
    patch = Patch()
    footprints = [Print(*shape, pads) for shape in trail]
    step = .22
    columns, rows = 117, 111
    soil, hollow = pigment("8d7650"), pigment("372b1a")
    for j in range(rows):
        y = (j - (rows - 1) / 2) * step
        for i in range(columns):
            x = (i - (columns - 1) / 2) * step
            earth = noise.noise_vector(Vector((x * .47, y * .47, seed)))
            grit = noise.noise_vector(Vector((x * 2.80, y * 2.80, seed)))[0]
            contacts = [print_.sample(x, y, earth[0]) for print_ in footprints]
            depth = max(hit[0] for hit in contacts)
            rim = max(hit[1] for hit in contacts)
            moisture = max(hit[2] for hit in contacts)
            path = 0
            if worn:
                back = x * .74 + y * .67
                cross = y * .74 - x * .67 + earth[0] * .94
                path = (1 - smooth(6.2, 13.1, abs(back))) * (1 - smooth(.95, 4.7, abs(cross)))
            mud = max(moisture, path * .85)
            opacity = smooth(.16, .93, mud + (earth[1] * .44 + grit * .18) * mud ** .45) * (.65 if worn else .20)
            opacity = max(opacity, depth * .98, rim * .56)
            height = -.52 * depth + .14 * rim + earth[1] * .048 + grit * .025
            shade = 1 + earth[2] * .19 + grit * .16 + rim * .15
            rgb = tuple((a + (b - a) * depth) * shade for a, b in zip(soil, hollow))
            patch.vertex((center + x, y, height), (*rgb, opacity))
    for j in range(rows - 1):
        for i in range(columns - 1):
            v = j * columns + i
            patch.faces.append((v, v + 1, v + 1 + columns, v + columns))
    obj = patch.build("兽径 · 凹陷泥面", material)
    for face in obj.data.polygons:
        face.use_smooth = True
    obj.visible_shadow = False


def bake(output):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 40
    scene.cycles.transparent_max_bounces = 8
    scene.render.film_transparent = True
    scene.render.resolution_x, scene.render.resolution_y = 256, 128
    scene.render.resolution_percentage = 100
    scene.render.dither_intensity = 0
    scene.render.image_settings.color_mode = "RGBA"
    scene.view_settings.view_transform = "Standard"
    scene.world = bpy.data.worlds.new("山野天光")
    scene.world.use_nodes = True
    sky = scene.world.node_tree.nodes.get("Background")
    sky.inputs[0].default_value = (.66, .77, .93, 1)
    sky.inputs[1].default_value = .81
    sun = bpy.data.lights.new("山野日照", "SUN")
    sun.energy, sun.color, sun.angle = 2.15, (1, .91, .73), math.radians(18)
    lamp = bpy.data.objects.new("山野日照", sun)
    scene.collection.objects.link(lamp)
    lamp.rotation_euler = Vector((-.69, -.48, .96)).to_track_quat("Z", "Y").to_euler()

    camera = bpy.data.cameras.new("松岭等距 2:1")
    camera.type, camera.ortho_scale = "ORTHO", 64
    scene.camera = bpy.data.objects.new(camera.name, camera)
    scene.collection.objects.link(scene.camera)
    scene.camera.rotation_euler.x = math.pi / 3
    # The projected ground anchor of each 128 px tile is (64, 86).
    anchor = (86 - 64) / 4
    scene.camera.location = (0, -120 * math.sqrt(3) / 2 + anchor / 2, 60 + anchor * math.sqrt(3) / 2)

    material = mud_material()
    track_patch(-16, ((-8.1, -5.5, .72, 1.36, .89), (-2.7, -3.7, .54, 1.56, .99),
                      (2.1, 3.2, .84, 1.34, .93), (7.4, 5.1, .67, 1.26, .74)), PAW, 4, material, worn=True)
    track_patch(16, ((-3.8, -2.9, .87, 1.43, 1), (3.6, 2.5, .91, 1.29, .93)),
                HOOF, 11, material)
    scene.render.filepath = str(output)
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    bake(Path(sys.argv[sys.argv.index("--") + 1]).resolve())
