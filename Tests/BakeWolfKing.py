"""Blender 4.5.18 — wolf king mesh, weights and four sampled actions.
Run from the project with blender -b --factory-startup -P Tests/BakeWolfKing.py.
The original four-view illustration is in ../Checks/WolfKing/Source.
"""
import math
import struct
import zlib
from pathlib import Path

import bmesh
import bpy
from mathutils import Matrix, Vector

root = Path(__file__).resolve().parents[1]
output = root.parent / 'Checks' / 'WolfKing'
source = output / 'Source'
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
art = bpy.data.images.load(str(source / 'Alpha.png'))
assert tuple(art.size) == (1536, 1024)
art.pack()

# Work in the coordinates of the painted profile. Depth comes from the
# front/back studies. Convert to the map's +X forward, +Z up at the mesh.
scale = .169
def local(p):
    x, y, v = p
    return Vector(((x - 622) * scale, y * scale, (468 - v) * scale))


bones = {}
def joint(name, x, y, v, parent='Spine'):
    bones[name] = (local((x, y, v)), parent)


joint('Spine', 620, 0, 187, None)
joint('Neck', 792, 0, 145)
joint('Head', 918, 0, 89, 'Neck')
joint('Jaw', 952, 0, 133, 'Head')
joint('Tail', 435, 0, 177)
joint('Brush', 318, 0, 275, 'Tail')
joint('Tip', 205, 0, 379, 'Brush')

for side in (-1, 1):
    label = '.L' if side < 0 else '.R'
    joint('Shoulder'+label, 785, 80*side, 210)
    joint('Elbow'+label, 750, 87*side, 303, 'Shoulder'+label)
    joint('Wrist'+label, 775, 89*side, 426, 'Elbow'+label)
    joint('Hip'+label, 456, 60*side, 182)
    joint('Stifle'+label, 453, 68*side, 266, 'Hip'+label)
    joint('Hock'+label, 369, 72*side, 346, 'Stifle'+label)
    joint('Heel'+label, 346, 73*side, 427, 'Hock'+label)

bone_ids = {name: i for i, name in enumerate(bones)}
points, faces, uv, dyes, influences = [], [], [], [], []
def ease(a, b, v):
    t = max(0, min(1, (v-a)/(b-a)))
    return t*t*(3-2*t)


def curved(rows, steps=2):
    for i, (a, b) in enumerate(zip(rows, rows[1:])):
        before = rows[max(i-1, 0)]
        after = rows[min(i+2, len(rows)-1)]
        for j in range(steps):
            t = j / steps
            yield tuple(q + .5*t*((r-p) + t*(2*p-5*q+4*r-s + t*(3*q-3*r+s-p)))
                        for p, q, r, s in zip(before, a, b, after))
    yield rows[-1]


def surface(rings, bind, paint):
    base = len(points)
    count = len(rings[0])
    for j, ring in enumerate(rings):
        for i, p in enumerate(ring):
            pos = local(p)
            points.append(pos)
            a, b, t = bind(p) if callable(bind) else (bind, bind, 0.)
            influences.append((bone_ids[a], bone_ids[b], round(255*t)))
            if callable(paint):
                u, v = paint(*p)
                uv.append((u/1536, v/1024))
                dyes.append('ffffff')
            else:
                uv.append((-1., -1.))
                dyes.append(paint)
        if j:
            start = base + (j-1)*count
            for i in range(count):
                a = start+i
                b = start+(i+1)%count
                faces.append((a, b, b+count, a+count))
    faces.append(tuple(range(base+count-1, base-1, -1)))
    faces.append(tuple(range(len(points)-count, len(points))))


def profile(rows, bind, paint, count=20, steps=2, vertical=False):
    """Cross sections either from rump to muzzle, or from shoulder to toes."""
    rings = []
    for x, y, v, r, h in curved(rows, steps):
        ring = []
        for i in range(count):
            angle = math.tau*i/count
            a, b = max(.25, r)*math.cos(angle), max(.25, h)*math.sin(angle)
            ring.append((x+a, y+b, v) if vertical else (x, y+a, v+b))
        rings.append(ring)
    surface(rings, bind, paint)


def sweep(rows, bind, paint, axis=(0, 1, 0), count=7, steps=2):
    """Tapered solid sweep. Its width follows the silhouette, not the camera."""
    path = list(curved(rows, steps))
    rings = []
    for i, (x, y, v, w, h) in enumerate(path):
        center = Vector((x, y, v))
        tangent = Vector(path[min(len(path)-1, i+1)][:3])-Vector(path[max(0, i-1)][:3])
        lateral = Vector(axis)
        if lateral.cross(tangent).length < .001:
            lateral = Vector((1, 0, 0))
        width = lateral.cross(tangent).normalized()
        depth = tangent.cross(width).normalized()
        rings.append([center + width*max(w, .18)*math.cos(math.tau*j/count)
                      + depth*max(h, .18)*math.sin(math.tau*j/count) for j in range(count)])
    surface(rings, bind, paint)


def bead(p, radii, bind, color, count=8):
    x, y, v = p
    a, b, c = radii
    profile([(x+a*math.sin(t), y, v, b*math.cos(t), c*math.cos(t))
             for t in (-1.48, -.8, 0, .8, 1.48)],
            bind, color, count, 1)





def coat(x, y, v):
    return x, v


def tail_color(x, y, v):
    return 264+(x-264)*.81, 317+(v-317)*.79 + 17*ease(180, 106, x)


def neck(p):
    return 'Spine', 'Neck', ease(730, 889, p[0])


def brush(p):
    x = p[0]
    if x > 375:
        return 'Spine', 'Tail', ease(490, 385, x)
    if x > 245:
        return 'Tail', 'Brush', ease(371, 267, x)
    return 'Brush', 'Tip', ease(240, 119, x)


def torso():
    # Rump, tuck, ribs, chest and the high ridge of the withers.
    profile([(362, 0, 187, 18, 14), (404, 0, 179, 63, 61), (463, 0, 179, 94, 78),
             (502, 0, 175, 91, 77), (552, 0, 177, 72, 77), (589, 0, 190, 69, 84),
             (644, 0, 196, 77, 105), (697, 0, 192, 91, 126), (765, 0, 174, 107, 142),
             (813, 0, 170, 109, 148), (861, 0, 171, 96, 129), (900, 0, 174, 71, 101),
             (923, 0, 171, 53, 70), (937, 0, 156, 20, 38)],
            neck, lambda x, y, v: (min(898, x), max(v, 110) if x < 620 else v), 26, 2)
    profile([(666, 0, 129, 41, 29), (721, 0, 115, 82, 67), (771, 0, 110, 96, 82),
             (829, 0, 105, 99, 87), (879, 0, 106, 104, 84), (914, 0, 112, 96, 78),
             (947, 0, 116, 76, 63), (966, 0, 110, 57, 42)],
            neck, lambda x, y, v: (min(874, x), max(38, v)), 24, 2)
    # Chest faces forward and uses the symmetric white bib in the front view.
    profile([(870, 0, 98, 50, 62), (903, 0, 134, 64, 76), (909, 0, 160, 55, 82),
             (888, 0, 208, 55, 79), (879, 0, 238, 48, 66), (855, 0, 284, 44, 51),
             (838, 0, 310, 37, 27), (820, 0, 328, 8, 2)], neck,
            lambda x, y, v: (1293+y*.68, 274+(v-165)*.21), 24, 2, True)
    for side in (-1, 1):
        sweep([(914, 40*side, 117, 22, 12), (944, 49*side, 150, 32, 17),
               (942, 29*side, 183, 23, 16), (940, 0, 221, 2, 1)], neck,
              lambda x, y, v: (1293+y*.42, 176+(v-123)*.23), axis=(1, 0, 0), count=12, steps=3)
    sweep([(440, 0, 164, 42, 44), (379, 1, 192, 56, 52), (331, 5, 247, 59, 53),
           (282, 9, 314, 67, 56), (232, 16, 365, 66, 56), (178, 24, 385, 50, 47),
           (135, 28, 368, 34, 32), (109, 30, 342, 13, 14), (101, 30, 325, .8, .9)],
          brush, tail_color, count=20, steps=3)


def limbs(side):
    suffix = '.L' if side < 0 else '.R'
    def fore(p):
        v = p[2]
        if v < 242:
            return 'Spine', 'Shoulder'+suffix, ease(120, 232, v)
        if v < 360:
            return 'Shoulder'+suffix, 'Elbow'+suffix, ease(250, 340, v)
        return 'Elbow'+suffix, 'Wrist'+suffix, ease(393, 439, v)

    def hind(p):
        v = p[2]
        if v < 211:
            return 'Spine', 'Hip'+suffix, ease(109, 205, v)
        if v < 308:
            return 'Hip'+suffix, 'Stifle'+suffix, ease(226, 291, v)
        if v < 386:
            return 'Stifle'+suffix, 'Hock'+suffix, ease(311, 378, v)
        return 'Hock'+suffix, 'Heel'+suffix, ease(399, 446, v)

    def leg(rows, bind):
        def pigment(x, y, v):
            center = 375-.3*(v-340) if bind == hind else 757+.21*(v-325)
            u = x+(center-x)*.72*ease(262, 334, v)
            return u, min(426, v)
        profile([(x, side*y, v, rx, ry) for x, y, v, rx, ry in rows],
                bind, pigment, 18, 2, True)

    leg([(783, 57, 106, 35, 18), (789, 66, 141, 50, 38), (789, 74, 181, 64, 51),
         (784, 78, 220, 76, 54), (771, 78, 261, 69, 48), (755, 81, 303, 49, 42),
         (761, 85, 334, 44, 41), (767, 87, 371, 36, 35), (770, 88, 411, 33, 32),
         (777, 89, 428, 34, 35), (794, 89, 444, 43, 43), (796, 89, 460, 42, 40),
         (798, 89, 467, 37, 32)], fore)
    leg([(455, 40, 116, 37, 21), (444, 48, 147, 64, 42), (445, 58, 189, 84, 53),
         (444, 64, 228, 91, 56), (443, 67, 265, 78, 50), (430, 70, 300, 65, 41),
         (393, 71, 330, 52, 36), (375, 72, 348, 41, 31), (360, 72, 380, 33, 29),
         (350, 73, 415, 35, 32), (346, 73, 427, 35, 34), (350, 73, 443, 43, 41),
         (355, 73, 461, 46, 39), (356, 73, 467, 39, 36)], hind)
    for x, y, joint_name in ((777, 89, 'Wrist'), (333, 73, 'Heel')):
        bind = joint_name+suffix
        for i in range(4):
            toe_y = side*(y+(i-1.5)*24)
            toe_x = x+49-6*(i-1.5)**2
            profile([(toe_x-42, toe_y, 449, 9, 13), (toe_x-20, toe_y, 445, 15, 20),
                     (toe_x-1, toe_y, 445, 15, 22), (toe_x+12, toe_y, 450, 13, 17),
                     (toe_x+17, toe_y, 456, 5, 10)], bind,
                    lambda u, d, v: (1201+(abs(d)-y)*.94, 449+(v-448)*.77), 10, 2)
            sweep([(toe_x+10, toe_y, 443, 4, 4.5), (toe_x+16, toe_y, 448, 6, 5.4),
                   (toe_x+19, toe_y, 457, 4.1, 4.1), (toe_x+20, toe_y, 465, .7, .7)],
                  bind, '292834', count=6, steps=1)


def head():
    # Bridge with a distinct stop, broad occiput, faceted muzzle and solid jaw.
    def face(x, y, v):
        # Leave a clear plane for the modeled eyes and the nose leather.
        bridge = ease(958, 1028, x)
        return 904+(x-890)*.25, 50+(v-40)*.71+bridge*18

    profile([(870, 0, 96, 32, 38), (895, 0, 90, 64, 53), (923, 0, 88, 72, 54),
             (947, 0, 86, 68, 48), (970, 0, 91, 53, 47), (989, 0, 98, 39, 46),
             (1005, 0, 112, 32, 34), (1019, 0, 122, 31, 26), (1040, 0, 131, 26, 18),
             (1051, 0, 130, 17, 10), (1056, 0, 126, 8, 5)], 'Head', face, 26, 2)
    profile([(948, 0, 127, 19, 7), (971, 0, 131, 23, 8), (996, 0, 138, 23, 7),
             (1025, 0, 145, 21, 5), (1047, 0, 143, 13, 3)], 'Head', '312534', 18)
    for side in (-1, 1):
        profile([(951, 21*side, 121, 13, 11), (974, 17*side, 121, 22, 16),
                 (995, 14*side, 127, 20, 15), (1024, 10*side, 135, 18, 13),
                 (1042, 7*side, 135, 11, 10), (1053, 4*side, 132, 6, 4)],
                'Head', lambda x, y, v: (980+(x-975)*.52, 118+(v-122)*.46), 18)
    profile([(949, 0, 134, 21, 7), (974, 0, 138, 32, 9), (1000, 0, 144, 29, 11),
             (1024, 0, 150, 23, 10), (1040, 0, 150, 16, 8), (1047, 0, 146, 9, 4)],
            'Jaw', lambda x, y, v: (974+y*.32, 135+(v-142)*.22), 20)
    bead((995, 0, 138), (43, 20, 6), 'Jaw', '472b3a')
    bead((1009, 0, 137), (24, 15, 5.4), 'Jaw', 'a25965')
    profile([(1036, 0, 125, 8, 6), (1043, 0, 126, 17, 9), (1050, 0, 126, 18, 10),
             (1058, 0, 124, 12, 7), (1061, 0, 123, 6, 4)], 'Head', '292733', 16)
    bead((1050, 0, 117.8), (7, 10, 2.3), 'Head', '585765')
    for side in (-1, 1):
        def detail(path, paint, bind='Head', axis=(.78, 1, 0), count=10):
            sweep([(x, side*y, v, w, h) for x, y, v, w, h in path],
                  bind, paint, axis=(axis[0], side*axis[1], axis[2]), count=count, steps=2)

        # Broad triangular ear, recessed concha and a narrow silver fold.
        detail([(916, 37, 67, 32, 24), (919, 42, 40, 24, 17),
                (922, 46, 19, 13, 10), (928, 48, 3, 2, 1.5)], '282734', axis=(1, .36, 0), count=14)
        detail([(932, 38, 58, 19, 9), (932, 43, 41, 15, 6),
                (931, 46, 21, 6, 4), (929, 46, 12, .6, .7)], '3e3c4b', axis=(1, .36, 0))
        detail([(938, 36, 55, 12, 4), (939, 42, 40, 9, 3), (934, 46, 21, .5, .8)],
               '242330', axis=(1, .36, 0))
        detail([(941, 34, 56, 9, 4), (941, 33, 46, 5, 3), (937, 36, 33, .4, .4)],
               '6c6874', axis=(1, .36, 0))
        # The swept plane under the brow is visible in both side and front views.
        detail([(957, 56, 71, .5, .6), (979, 44, 83, 7, 5), (994, 33, 91, 6.8, 5.2),
                (1016, 12, 106, .5, .4)], '30303e')
        detail([(976, 48, 85, .4, .4), (991, 39, 93, 6.1, 3.9), (1002, 30, 97, 5.8, 3.2),
                (1014, 16, 104, .4, .4)], '121822')
        detail([(984, 44, 90, .36, .36), (994, 39, 94.5, 3.8, 2.4),
                (1001, 33, 97, 3.5, 2.5), (1010, 22, 101, .3, .3)], '98dfe9')
        bead((1000, side*36.5, 94.7), (2.3, 2.7, 3.4), 'Head', '1c2c39')
        bead((1002, side*37.9, 93.3), (1.38, 1.4, 1.4), 'Head', 'f3fdff', 8)
        detail([(963, 44, 67, .5, .5), (980, 35, 72, 8.2, 6.8),
                (997, 24, 81, 7.5, 5.2), (1007, 11, 92, 1.3, 1)], 'c7c1c5')
        bead((1056, side*11.2, 125), (4.1, 3.1, 3), 'Head', '191821', 8)
        detail([(974, 32, 132, .4, .4), (992, 29, 138, 2.3, 2.1), (1026, 21, 148, 2.6, 1.9),
                (1047, 11, 144, .9, .8)], '25222e')
        for i in range(4):
            x, y = 1028-11*i, 15+i*2.75
            v = 144-i*2.4
            r = 4.1 if not i else 2.6
            height = 13 if not i else 5
            detail([(x, y, v-6, r, r), (x-.6, y, v, r*.77, r*.81),
                    (x-3, y, v+height, .28, .26)], 'e7e4db', count=7)
            detail([(x-6, y-1, v+6, r*.83, r*.8), (x-5, y, v+3, r*.6, r*.6),
                    (x-4, y, v-height*.54, .26, .21)], 'e7e4db', 'Jaw', count=7)
        # Three broad planes per side give the ruff its stepped silhouette.
        detail([(988, 22, 112, 6, 5), (956, 56, 107, 18, 13), (925, 83, 102, 13, 10),
                (881, 105, 113, .7, .8)], lambda x, y, v: (939+(x-950)*.53, 103+(v-105)*.85),
               axis=(0, 1, 0), count=14)
        detail([(935, 48, 67, 12, 13), (894, 74, 72, 25, 20), (850, 82, 87, 19, 17),
                (810, 79, 94, .7, .8)], lambda x, y, v: (min(x, 888), v),
               axis=(0, 1, 0), count=14)
        detail([(955, 49, 114, 19, 16), (905, 80, 121, 32, 21), (866, 100, 135, 22, 20),
                (830, 115, 144, .7, .8)], coat, axis=(0, 1, 0), count=14)


def necklace():
    for side in (-1, 1):
        sweep([(770, 0, 67, 8, 9), (802, side*73, 99, 8, 8),
               (838, side*107, 130, 8, 7), (880, side*103, 172, 8, 7),
               (917, side*74, 192, 8, 6), (936, side*49, 209, 8, 7), (938, 0, 230, 8, 6)], 'Neck', '48352c',
              axis=(1, 0, -.7), count=10, steps=4)
    bead((932, 0, 226), (6, 7, 10), 'Neck', 'a9814d')
    bead((934, 0, 250), (10, 14, 19.5), 'Neck', '503e2d', 16)
    bead((938, 0, 250), (9, 12.6, 17.8), 'Neck', 'b18b51', 16)
    bead((941, 0, 250), (8.5, 11.7, 16), 'Neck', '396368', 16)
    bead((945, 0, 248), (6, 9, 12), 'Neck', '518589', 12)
    bead((950, -3.5, 242), (1.9, 2.4, 4.1), 'Neck', 'c1d9d4')


torso()
for side in (-1, 1):
    limbs(side)
head()
necklace()


def geometry():
    mesh = bpy.data.meshes.new('苍狼王 · 蒙皮')
    mesh.from_pydata(points, [], faces)
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges)
    bm.to_mesh(mesh)
    bm.free()
    assert all((v.co-p).length < .00003 for p, v in zip(points, mesh.vertices))
    assert len(mesh.vertices) == len(points) and not mesh.validate()
    materials = {}
    coords = mesh.uv_layers.new(name='毛色')
    for face in mesh.polygons:
        face.use_smooth = True
        vertex = face.vertices[0]
        shade = dyes[vertex] if uv[vertex][0] < 0 else 'coat'
        if shade not in materials:
            mat = bpy.data.materials.new(shade)
            if shade == 'coat':
                mat.use_nodes = True
                nodes = mat.node_tree.nodes
                tex = nodes.new('ShaderNodeTexImage')
                tex.image = art
                tex.location = (-400, 300)
                nodes.active = tex
                mat.node_tree.links.new(tex.outputs[0], nodes.get('Principled BSDF').inputs[0])
            else:
                mat.diffuse_color = tuple((v/255)**2.2 for v in bytes.fromhex(shade))+(1.,)
            materials[shade] = len(mesh.materials)
            mesh.materials.append(mat)
        face.material_index = materials[shade]
        for i in face.loop_indices:
            u, v = uv[mesh.loops[i].vertex_index]
            coords.data[i].uv = (u, 1-v)
    mesh.update()
    mesh.calc_loop_triangles()
    assert min(f.area for f in mesh.polygons) > 1e-7
    print('MESH', len(mesh.vertices), 'vertices', len(mesh.loop_triangles), 'triangles', len(bones), 'joints')
    obj = bpy.data.objects.new('苍狼王', mesh)
    scene.collection.objects.link(obj)
    return obj


def review():
    scene.render.engine = 'BLENDER_WORKBENCH'
    scene.render.resolution_x = 1152
    scene.render.resolution_y = 712
    scene.display.render_aa = '16'
    scene.view_settings.view_transform = 'Standard'
    scene.view_settings.exposure = .72
    scene.world = bpy.data.worlds.new('青灰')
    scene.world.color = (.185, .22, .245)
    shading = scene.display.shading
    shading.light = 'STUDIO'
    shading.color_type = 'TEXTURE'
    shading.show_specular_highlight = False
    shading.show_cavity = True
    shading.cavity_type = 'BOTH'
    shading.curvature_ridge_factor = .38
    shading.curvature_valley_factor = .48
    shading.cavity_ridge_factor = .22
    shading.cavity_valley_factor = .83
    camera = bpy.data.objects.new('复验', bpy.data.cameras.new('正交'))
    scene.collection.objects.link(camera)
    scene.camera = camera
    camera.data.type = 'ORTHO'

    def view(center, vector, span):
        direction = Vector(vector)
        camera.location = Vector(center)+direction
        camera.rotation_euler = (-direction).to_track_quat('-Z', 'Y').to_euler()
        camera.data.ortho_scale = span

    scene.frame_set(1)
    view((0, 0, 38), (158, -255, 65), 168)
    for area in bpy.context.screen.areas:
        if area.type == 'VIEW_3D':
            space = area.spaces.active
            space.shading.color_type = 'TEXTURE'
            space.overlay.show_overlays = False
            space.region_3d.view_location = (0, 0, 38)
            space.region_3d.view_rotation = camera.rotation_euler.to_quaternion()
            space.region_3d.view_distance = 149
            space.region_3d.view_perspective = 'ORTHO'
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(source/'Alpha.blend'), compress=True)
    for name, frame, direction, span in (
        ('profile', 1, (0, -280, 0), 182),
        ('front', 1, (280, 0, 0), 146),
        ('three-quarter', 1, (186, -201, 58), 164),
        ('rear', 1, (-280, 0, 8), 146),
        ('howl', 38, (64, -280, 86), 183),
        ('leap', 63, (130, -240, 78), 183),
        ('run', 86, (127, -242, 80), 183),
    ):
        scene.frame_set(frame)
        view((-6, 0, 40 if frame != 38 else 46), direction, span)
        scene.render.filepath = str(output / (name+'.png'))
        bpy.ops.render.render(write_still=True)





def pivot(name, pitch=0, yaw=0, roll=0):
    anchor = bones[name][0]
    rot = (Matrix.Rotation(math.radians(yaw), 4, 'Z') @ Matrix.Rotation(math.radians(pitch), 4, 'Y')
           @ Matrix.Rotation(math.radians(roll), 4, 'X'))
    return Matrix.Translation(anchor) @ rot @ Matrix.Translation(-anchor)


def link(a, b, start, end):
    rotation = (b-a).rotation_difference(end-start).to_matrix().to_4x4()
    return Matrix.Translation(start) @ rotation @ Matrix.Translation(-a)


def plant(pose, suffix, rear, step, lift, rock):
    """Solve the supporting two links with a level pad and a rolling hock."""
    names = ['Hip', 'Stifle', 'Hock', 'Heel'] if rear else ['Shoulder', 'Elbow', 'Wrist']
    joints = [n+suffix for n in names]
    first, second, last = joints[0], joints[1], joints[-1]
    hip, knee, ankle = (bones[n][0] for n in (first, second, last))
    start = pose['Spine'] @ hip
    foot = ankle+Vector((step, 0, lift))
    pose[last] = Matrix.Translation(foot-ankle)
    target, lower = foot, ankle
    if rear:
        lower = bones[joints[2]][0]
        target = foot + Matrix.Rotation(math.radians(rock), 3, 'Y') @ (lower-ankle)
        pose[joints[2]] = link(lower, ankle, target, foot)
    direction = target-start
    d = direction.length
    unit = direction.normalized()
    normal = unit.cross(Vector((0, 1, 0))).normalized()
    a, b = (hip-knee).length, (knee-lower).length
    along = (a*a-b*b+d*d)/(2*d)
    height = math.sqrt(max(0, a*a-along*along))
    mid = start + along*unit + (height if rear else -height)*normal
    pose[first] = link(hip, knee, start, mid)
    pose[second] = link(knee, lower, mid, target)


def action(clip, t):
    phase = t*math.tau
    breath = math.sin(phase) if clip == 0 else 0
    howl = math.sin(math.pi*t)**.91 if clip == 1 else 0
    leap = math.sin(math.pi*t)**1.6 if clip == 2 else 0
    moving = clip == 3
    bounce = -3.4-1.6*math.cos(2*phase) if moving else .5*breath
    pose = {'Spine': Matrix.Translation((0, 0, bounce+3*leap))}
    pose['Neck'] = pose['Spine'] @ pivot('Neck', -1.9*breath-16*howl+8*leap)
    pose['Head'] = pose['Neck'] @ pivot('Head', -1.4*breath-33*howl+6*leap, -4*leap)
    pose['Jaw'] = pose['Head'] @ pivot('Jaw', 27*howl+19*leap)
    pose['Tail'] = pose['Spine'] @ pivot('Tail', 3*breath+8*howl+18*leap+(10 if moving else 0), 10*math.sin(phase))
    pose['Brush'] = pose['Tail'] @ pivot('Brush', 3*math.sin(phase-.4)+9*leap, 9*math.sin(phase-.7))
    pose['Tip'] = pose['Brush'] @ pivot('Tip', 6*math.sin(phase-.85), 10*math.sin(phase-1.15))
    for side in (-1, 1):
        suffix = '.L' if side < 0 else '.R'
        for rear in (False, True):
            if moving:
                u = (t+(.5 if rear == (side < 0) else 0)) % 1
                stride = 1-4*u if u < .5 else -math.cos(math.tau*(u-.5))
                lift = max(0, -math.sin(math.tau*u))**2
                plant(pose, suffix, rear, 12*stride+(6 if rear else 0), 9*lift, -24*stride-12*lift)
            else:
                offset = (20 if rear else -6) if side > 0 else 0
                transfer = 1-ease(0, .6, leap)
                lift = 4*leap+5*math.sin(math.pi*t) if clip == 2 else 0
                plant(pose, suffix, rear, offset*transfer, lift, -12*transfer if rear and side > 0 else 0)
        if leap > .0001:
            push = math.sin(phase)*leap
            for names, angles in [
                (('Shoulder', 'Elbow', 'Wrist'), (-42*leap+side*10*leap, -20*leap-18*push, 24*leap+12*push)),
                (('Hip', 'Stifle', 'Hock', 'Heel'), (22*leap, 11*leap, 13*leap, 16*leap)),
            ]:
                carried = Matrix.Identity(4)
                for name, angle in zip(names, angles):
                    name += suffix
                    carried = carried @ pivot(name, angle)
                    pose[name] = pose['Spine'] @ carried @ pose['Spine'].inverted() @ pose[name]
    return pose


def rig_and_export(obj):
    armature = bpy.data.armatures.new('苍狼王 · 骨架')
    rig = bpy.data.objects.new('守势 · 仰啸 · 扑杀 · 奔袭', armature)
    scene.collection.objects.link(rig)
    bpy.context.view_layer.objects.active = rig
    bpy.ops.object.mode_set(mode='EDIT')
    for name, (p, parent) in bones.items():
        bone = armature.edit_bones.new(name)
        bone.head = p
        bone.tail = p+Vector((0, 4, 0))
        if parent:
            bone.parent = armature.edit_bones[parent]
    bpy.ops.object.mode_set(mode='OBJECT')
    groups = [obj.vertex_groups.new(name=name) for name in bones]
    for i, (a, b, weight) in enumerate(influences):
        if weight < 255:
            groups[a].add([i], 1-weight/255, 'REPLACE')
        if weight:
            groups[b].add([i], weight/255, 'REPLACE')
    obj.parent = rig
    obj.modifiers.new('蒙皮', 'ARMATURE').object = rig
    scene.frame_end = 100
    scene.render.fps = 24
    for clip, title in enumerate(('守势', '仰啸', '扑杀', '奔袭')):
        scene.timeline_markers.new(title, frame=clip*25+1)
        for i in range(25):
            pose = action(clip, i/24)
            for name, (_, parent) in bones.items():
                bone = rig.pose.bones[name]
                local_pose = pose[parent].inverted() @ pose[name] if parent else pose[name]
                rest = bone.bone.matrix_local
                bone.matrix_basis = rest.inverted() @ local_pose @ rest
                for attr in ('location', 'rotation_quaternion'):
                    bone.keyframe_insert(data_path=attr, frame=clip*25+i+1, group=name)

    mesh = obj.data
    assert len(mesh.vertices) < 65536
    data = bytearray(struct.pack('<4I', len(mesh.vertices), len(mesh.loop_triangles), len(bones), scene.frame_end))
    for vertex, coords, tint, bind in zip(mesh.vertices, uv, dyes, influences):
        data.extend(struct.pack('<8f6B', *vertex.co, *vertex.normal, *coords, *bytes.fromhex(tint), *bind))
    for triangle in mesh.loop_triangles:
        data.extend(struct.pack('<3H', *reversed(triangle.vertices)))
    # Sample the actual armature. Each palette row uses three RGBA texels per bone.
    for frame in range(1, scene.frame_end+1):
        scene.frame_set(frame)
        for name in bones:
            bone = rig.pose.bones[name]
            matrix = bone.matrix @ bone.bone.matrix_local.inverted()
            for row in range(3):
                data.extend(struct.pack('<4f', *matrix[row]))
    # The profile and front study supply the UV color atlas. No image
    # planes, sprites or camera-dependent geometry are exported.
    atlas = (source/'Alpha.png').read_bytes()
    data.extend(struct.pack('<I', len(atlas)))
    data.extend(atlas)
    packed = b'WXWK01'+zlib.compress(data, 9)
    (root/'Data'/'WolfKing.wxa').write_bytes(packed)
    print('WOLF KING', len(packed), 'bytes', scene.frame_end, 'pose samples')
    rig.hide_set(True)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj


wolf = geometry()
rig_and_export(wolf)
review()

