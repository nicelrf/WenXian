"""Blender 4.5 LTS, run with -b -t 6 -P Tests/BakeValley.py -- <model directory>.
Uses the mountain workshop's orthographic camera, Cycles lights and pigments.
"""
import sys
from math import sin, cos, tau
from pathlib import Path

import bpy

project = Path(__file__).resolve().parents[1]
output = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
output.mkdir(exist_ok=True, parents=True)
sys.path.insert(0, str(project.parent / "Checks" / "BlenderScenery" / "Production"))
from studio import Batch, V, Z, clamp, group, mix, n2, pick, rad, rng, s, shader, stone, tint, u, view
from wild import boulder, crag, pad, spray
from field import tuft

rng.seed(413869)
group("山谷 · 层岩溪床")
bed = Batch("浅槽 · 砂砾与地衣", shader("浅槽 · 石粉", .72, .24, .95, .136))
slabs = Batch("出露 · 节理石脊与卵砾", stone)
plants = Batch("湿苔 · 碎叶与岩生草", shader("草尖 · 透光", .66, .23, .91, .20))


def relief(x, y):
    # Periodic folds. Silt settles in the hollows, leaving granite ledges
    # and small pockets of moss along the eroded edges.
    a, b = x * tau / 512, y * tau / 512
    bend = .47 * sin(2*a + b) + .24 * sin(4*b - a)
    fold = sin(3*b - a + bend)
    scatter = n2(5*cos(a), 6*sin(a), 6*sin(b) + 4*cos(b))
    bank = clamp(.48 + .40*fold + .23*cos(5*a + b) + .34*scatter)
    z = 2.8*bank**2 + .38*sin(11*a + 8*b + bend) + .26*cos(19*b - a)
    return z, bank


def ground():
    count = 256
    colors = []
    for j in range(count + 1):
        for i in range(count + 1):
            x, y = i*2 - 256, j*2 - 256
            z, bank = relief(x, y)
            bed.v.append((x, y, z))
            base = mix("bcae8f", "657570", bank)
            moss = clamp(.3 + .5*sin((x + 2*y)*tau/128) - abs(bank - .67)*2)
            colors.append(mix(base, "77854e", moss*.66))
            if i and j:
                k = j*(count+1)+i
                bed.face((k-count-2, k-count-1, k, k-1), "ffffff")
    obj = bed.mesh()
    pigment = obj.data.color_attributes["色料"]
    for loop in obj.data.loops:
        c = colors[loop.vertex_index]
        pigment.data[loop.index].color_srgb = (*[channel/255 for channel in c], 1)
    return obj


def shale(x, y, width):
    z, _ = relief(x, y)
    root = V((x, y, z))
    sides = rng.randint(6, 9)
    angle = .26 + u(-.32, .29)
    axis, cross = rad(angle), rad(angle + tau/4)
    depth = u(.39, .67)
    shape = [(axis*cos(i*tau/sides) + cross*depth*sin(i*tau/sides))*width*u(.84, 1.14)
             for i in range(sides)]
    height = width*u(.18, .44)
    color = pick(["899083", "aaa692", "89958f", "958d80", "b9ac91", "77817f"])
    for layer in range(rng.randint(1, 3)):
        def ring(scale, lift):
            return [root + p*scale + Z*(height*lift + .09*p.x) for p in shape]
        slabs.rings([ring(.94, -.66), ring(1, .36), ring(.81, .74), ring(.45, .8)],
                    lambda j, i: tint(color, (.62, .87, 1.06, 1.13)[j]*u(.92, 1.07)))
        root += Z*height*.6 - cross*width*.075
        shape = [p*u(.63, .84) for p in shape]


floor = ground()
for _ in range(630):
    x, y = u(-256, 256), u(-256, 256)
    z, bank = relief(x, y)
    if bank > .72 and rng.random() < .44:
        w = u(4, 9)
        crag(slabs, (x, y, z-.86), w, w*.47, w*u(.38, .82), (1.2, .6),
             pick(["aba391", "b1a891", "a5a691"]))
    if bank > .26:
        shale(x, y, u(2.3, 6.7))
    for _ in range(rng.randint(3, 7)):
        px, py = x + u(-9, 9), y + u(-6, 6)
        size = u(.35, 1.8 + 1.8*bank)
        boulder(slabs, px, py, relief(px, py)[0]-.16*size, size, size*.72, size*u(.36, .76))

for _ in range(1850):
    x, y = u(-256, 256), u(-256, 256)
    z, bank = relief(x, y)
    if bank < .22:
        continue
    p = V((x, y, z-.17))
    tuft(plants, p, u(1.1, 3.7), pick(["6c8a48", "698849", "91a056", "50735a"]), rng.randint(4, 8))
    if .36 < bank < .74 and rng.random() < .24:
        pad(plants, p, u(1.8, 4.2), "617d4b", .27, n=9)
        spray(plants, p+Z*.9, 3.48, "8ea44c", 9, .51)

for obj in (floor, slabs.mesh(), plants.mesh()):
    print(obj.name, len(obj.data.vertices), "vertices", len(obj.data.loop_triangles), "triangles")
    for dx in (-512, 0, 512):
        for dy in (-512, 0, 512):
            if dx or dy:
                repeat = obj.copy()
                obj.users_collection[0].objects.link(repeat)
                repeat.location = (dx, dy, 0)

view(512, 256, 4)
s.render.threads = 6
s.cycles.samples = 12
s.render.filter_size = 1.08
s.render.filepath = str(project / "Art" / "Songling" / "AlpineValley.png")
bpy.ops.wm.save_as_mainfile(filepath=str(output / "Valley.blend"), compress=True)
bpy.ops.render.render(write_still=True)
