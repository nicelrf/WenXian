"""Blender 4.5 LTS. Bake four long-grass patches at four texels per map unit.

blender -b --factory-startup --python-exit-code 1 -P Tests/BakeProduceGrass.py -- Art/Songling/ProduceGrass.png
"""

import math
from pathlib import Path
from random import Random
import sys

import bpy
from mathutils import Vector


def pigment(hex_color):
    return tuple(
        ((int(hex_color[i:i+2], 16) / 255 + .055) / 1.055) ** 2.4
        for i in (0, 2, 4)
    )


def foliage():
    mat = bpy.data.materials.new("草叶与草穗")
    mat.use_nodes = True
    tree = mat.node_tree
    paint = tree.nodes.new("ShaderNodeVertexColor")
    paint.layer_name = "Pigment"
    leaf = tree.nodes.get("Principled BSDF")
    leaf.inputs["Roughness"].default_value = .86
    leaf.inputs["Specular IOR Level"].default_value = .17
    leaf.inputs["Emission Strength"].default_value = .22
    through = tree.nodes.new("ShaderNodeBsdfTranslucent")
    tree.links.new(paint.outputs["Color"], leaf.inputs["Base Color"])
    tree.links.new(paint.outputs["Color"], leaf.inputs["Emission Color"])
    tree.links.new(paint.outputs["Color"], through.inputs["Color"])
    mix = tree.nodes.new("ShaderNodeMixShader")
    mix.inputs[0].default_value = .22
    tree.links.new(leaf.outputs[0], mix.inputs[1])
    tree.links.new(through.outputs[0], mix.inputs[2])
    tree.links.new(mix.outputs[0], tree.nodes.get("Material Output").inputs[0])
    return mat


def contact_shadow():
    mat = bpy.data.materials.new("根际草荫")
    mat.use_nodes = True
    tree = mat.node_tree
    paint = tree.nodes.new("ShaderNodeVertexColor")
    paint.layer_name = "Pigment"
    shade = tree.nodes.new("ShaderNodeEmission")
    shade.inputs["Color"].default_value = (*pigment("343f23"), 1)
    clear = tree.nodes.new("ShaderNodeBsdfTransparent")
    mix = tree.nodes.new("ShaderNodeMixShader")
    tree.links.new(paint.outputs["Alpha"], mix.inputs[0])
    tree.links.new(clear.outputs[0], mix.inputs[1])
    tree.links.new(shade.outputs[0], mix.inputs[2])
    tree.links.new(mix.outputs[0], tree.nodes.get("Material Output").inputs[0])
    return mat


class Patch:
    def __init__(self):
        self.points = []
        self.faces = []
        self.colors = []

    def vertex(self, point, color):
        self.colors.append(color)
        self.points.append(point)
        return len(self.points) - 1

    def ribbon(self, root, direction, height, reach, width, base, tip, stem=False):
        along = Vector((math.cos(direction), math.sin(direction), 0))
        cross = Vector((-along.y, along.x, 0))
        row = None
        for i in range(7):
            t = i / 6
            rise = t if stem else t * (1.5 - .5 * t) - .32 * (reach / height) * t ** 4
            center = root + along * reach * t ** 1.65 + Vector((0, 0, height * rise))
            breadth = width * (1 - .55 * t) if stem else width * (1 - t) * (.34 + 1.46 * math.sin(math.pi * t))
            color = tuple(a + (b - a) * t ** .66 for a, b in zip(base, tip))
            if i == 6 and not stem:
                end = self.vertex(center, (*color, 1))
                self.faces.extend(((row[0], end, row[1]), (row[1], end, row[2])))
                break
            bank = Vector((.5, 0, 0)) * breadth if stem else (cross * .52 + Vector((0, 0, t * .24))) * breadth
            next_row = (
                self.vertex(center - bank, (*(c * .80 for c in color), 1)),
                self.vertex(center + along * breadth * .24, (*color, 1)),
                self.vertex(center + bank, (*(c * 1.08 for c in color), 1)),
            )
            if row is not None:
                self.faces.extend((
                    (row[0], next_row[0], next_row[1], row[1]),
                    (row[1], next_row[1], next_row[2], row[2]),
                ))
            row = next_row
        return center

    def shadow(self, x, y, radius, depth):
        center = self.vertex((x, y, depth), (0, 0, 0, .28))
        rings = []
        for scale, opacity in ((.42, .17), (.73, .073), (1, 0)):
            rings.append([
                self.vertex((x + math.cos(a) * radius * scale, y + math.sin(a) * radius * scale * .79, depth),
                            (0, 0, 0, opacity))
                for a in (i * math.tau / 16 for i in range(16))
            ])
        for i in range(16):
            j = (i + 1) % 16
            self.faces.append((center, rings[0][i], rings[0][j]))
            for inner, outer in zip(rings, rings[1:]):
                self.faces.append((inner[i], outer[i], outer[j], inner[j]))

    def build(self, name, material):
        mesh = bpy.data.meshes.new(name)
        mesh.from_pydata(self.points, [], self.faces)
        mesh.update()
        colors = mesh.color_attributes.new(name="Pigment", type="FLOAT_COLOR", domain="POINT")
        colors.data.foreach_set("color", [component for color in self.colors for component in color])
        mesh.materials.append(material)
        obj = bpy.data.objects.new(name, mesh)
        bpy.context.scene.collection.objects.link(obj)
        return obj


def clump(patch, rng, x, y, size, count, stalks):
    palette = [
        ("415d2b", "8faa4f"), ("50652d", "afb05b"), ("334f2e", "73964b"),
        ("526e3c", "9fb45d"), ("59683b", "b2ad68"), ("405a33", "859e5c"),
    ]
    for _ in range(count):
        direction = rng.uniform(0, math.tau)
        root = Vector((x + rng.uniform(-1.8, 1.8) * size, y + rng.uniform(-1.4, 1.4) * size, 0))
        base, tip = map(pigment, rng.choice(palette))
        patch.ribbon(root, direction, rng.uniform(4.2, 12.7) * size,
                     rng.uniform(2.5, 7.9) * size, rng.uniform(.69, 1.58) * size, base, tip)
    stem_base, stem_tip = pigment("566538"), pigment("9d9d5c")
    for _ in range(stalks):
        direction = rng.uniform(0, math.tau)
        root = Vector((x + rng.uniform(-1.1, 1.1), y + rng.uniform(-.9, .9), 0))
        tip = patch.ribbon(root, direction, rng.uniform(11.3, 16.8) * size,
                           rng.uniform(1.6, 4.4) * size, .35, stem_base, stem_tip, stem=True)
        # Tiny paired spikelets give the long stems a ripe, irregular outline.
        rachis = patch.ribbon(tip, direction, 3.2 * size, .67 * size, .29, stem_tip, stem_tip, stem=True)
        for j in range(8):
            top = tip.lerp(rachis, j / 8)
            grain = pigment(rng.choice(("b9a976", "b6ac76", "cabd8b", "a69b67")))
            patch.ribbon(top, direction + (-1) ** j * 1.3, rng.uniform(.79, 1.26) * size,
                         rng.uniform(.42, .84) * size, rng.uniform(.43, .72) * size, stem_tip, grain)


def stage(columns, rows, anchor=96):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    scene.render.engine = "CYCLES"
    scene.cycles.samples = 32
    scene.cycles.max_bounces = 4
    scene.cycles.diffuse_bounces = 1
    scene.render.film_transparent = True
    scene.render.resolution_x, scene.render.resolution_y = columns * 128, rows * 128
    scene.render.resolution_percentage = 100
    scene.render.dither_intensity = 0
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_mode = "RGBA"
    scene.view_settings.view_transform = "Standard"
    scene.world = bpy.data.worlds.new("山野天光")
    scene.world.use_nodes = True
    sky = scene.world.node_tree.nodes.get("Background")
    sky.inputs[0].default_value = (.66, .77, .93, 1)
    sky.inputs[1].default_value = .83
    sun = bpy.data.lights.new("山野日照", "SUN")
    sun.energy, sun.color, sun.angle = 2.3, (1, .91, .73), math.radians(18)
    lamp = bpy.data.objects.new("山野日照", sun)
    scene.collection.objects.link(lamp)
    lamp.rotation_euler = Vector((-.69, -.48, .96)).to_track_quat("Z", "Y").to_euler()

    camera = bpy.data.cameras.new("松岭等距 2:1")
    camera.type, camera.ortho_scale = "ORTHO", max(columns, rows) * 32
    scene.camera = bpy.data.objects.new("松岭等距 2:1", camera)
    scene.collection.objects.link(scene.camera)
    scene.camera.rotation_euler.x = math.pi / 3
    # An atlas tile is 32 map units wide. Its projected ground anchor is (64, anchor).
    shift = (anchor - 64) / 8
    scene.camera.location = (0, -120 * math.sqrt(3) / 2 + shift, 60 + shift * math.sqrt(3))
    return scene


def bake(output):
    scene = stage(4, 1)
    variants = (
        ((-5, 1, .77, 11, 1), (0, 0, 1, 15, 3), (5, -2, .72, 10, 0), (-3, -3, .48, 7, 0)),
        ((-6, -1, .68, 9, 0), (-1, 2, .91, 14, 2), (5, 1, .89, 13, 1), (2, -3, .58, 9, 0)),
        ((-3, 1, .87, 13, 1), (2, 2, 1.04, 17, 3), (0, -3, .69, 11, 0), (7, -1, .53, 8, 0)),
        ((-6, 0, .81, 13, 1), (0, 2, .68, 11, 0), (6, -1, .94, 13, 2), (1, -3, .51, 7, 0)),
    )
    leaves, shadows = Patch(), Patch()
    for i, layout in enumerate(variants):
        rng = Random(3973 + 71 * i)
        center = (i - 1.5) * 32
        for j, (x, y, size, count, stalks) in enumerate(layout):
            clump(leaves, rng, center + x, y, size, count, stalks)
            shadows.shadow(center + x + 1.1, y + .4, 5.8 * size, -.02 - j * .01)
    leaves.build("长草坡 · 四种草簇", foliage())
    shadows.build("长草坡 · 贴地软影", contact_shadow()).visible_shadow = False
    scene.render.filepath = str(output)
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    bake(Path(sys.argv[sys.argv.index("--") + 1]).resolve())
