"""Blender 4.5 LTS. Bake the nine rock, soil, woodland and wetland harvest sites.

blender -b --factory-startup --python-exit-code 1 -P Tests/BakeProduceWild.py -- Art/Songling/ProduceWild.png
"""

from math import cos, hypot, pi, sin, tau
from pathlib import Path
from random import Random
import sys

import bpy
from mathutils import Vector, noise

sys.dont_write_bytecode = True
sys.path.insert(0, str(Path(__file__).resolve().parent))
from BakeProduceGrass import Patch, contact_shadow, foliage, pigment, stage
from BakeProduceTracks import mud_material, smooth


def mix(a, b, t):
    return tuple(x + (y - x) * t for x, y in zip(a, b))


class Site:
    def __init__(self, slot):
        self.origin = Vector(((slot % 4 - 1.5) * 32, (1.5 - slot // 4) * 64, 0))
        self.rng = Random(54709 + slot * 311)
        self.solid, self.leaves, self.earth, self.shade = Patch(), Patch(), Patch(), Patch()

    def oval(self, x, y, radius, depth=-.055):
        self.shade.shadow(self.origin.x + x + .65, self.origin.y + y + .7, radius, depth)

    def stem(self, nodes, palette, sides=7):
        colors = [pigment(c) for c in palette]
        points = [(Vector(p), r) for p, r in nodes]
        ring = None
        phase = self.rng.uniform(0, tau)
        tint = [self.rng.uniform(.17, .94) for _ in range(sides)]
        for i, (point, radius) in enumerate(points):
            direction = points[min(len(points) - 1, i + 1)][0] - points[max(0, i - 1)][0]
            width = direction.orthogonal().normalized()
            depth = direction.cross(width).normalized()
            next_ring = []
            for j, value in enumerate(tint):
                a = phase + j * tau / sides
                edge = radius * (width * cos(a) + depth * sin(a))
                name = mix(colors[0], colors[1], value)
                if len(colors) > 2 and j == 1:
                    name = mix(name, colors[2], .59)
                next_ring.append(self.solid.vertex(self.origin + point + edge, (*name, 1)))
            if ring:
                for j in range(sides):
                    k = (j + 1) % sides
                    self.solid.faces.append((ring[j], ring[k], next_ring[k], next_ring[j]))
            else:
                self.solid.faces.append(tuple(reversed(next_ring)))
            ring = next_ring
        self.solid.faces.append(tuple(ring))

    def leaf(self, start, tip, width, dark, light, lift=0.8, teeth=.08):
        start, tip = Vector(start), Vector(tip)
        line = tip - start
        across = Vector((-line.y, line.x, 0)).normalized()
        color0, color1 = pigment(dark), pigment(light)
        last = self.leaves.vertex(self.origin + start, (*color0, 1))
        stages = 10 if teeth > .1 else 7
        for i in range(1, stages):
            t = i / stages
            wave = sin(pi * t)
            middle = start.lerp(tip, t)
            middle.z += lift * wave
            edge = across * (width * wave ** .86 * (1 - teeth * (i % 2)))
            color = mix(color0, color1, .31 + t * .66)
            ridge = self.leaves.vertex(self.origin + middle, (*color, 1))
            middle.z -= width * wave * .22
            left = self.leaves.vertex(self.origin + middle - edge, (*(k * .75 for k in color), 1))
            right = self.leaves.vertex(self.origin + middle + edge, (*(k * 1.10 for k in color), 1))
            face = (left, ridge, right)
            if i == 1:
                self.leaves.faces.extend(((last, left, ridge), (last, ridge, right)))
            else:
                self.leaves.faces.extend(((last[0], left, ridge, last[1]), (last[1], ridge, right, last[2])))
            last = face
        end = self.leaves.vertex(self.origin + tip, (*color1, 1))
        self.leaves.faces.extend(((last[0], end, last[1]), (last[1], end, last[2])))

    def blade(self, x, y, z, angle, height, lean, width, dark, light):
        root = self.origin + Vector((x, y, z))
        return self.leaves.ribbon(root, angle, height, lean, width, pigment(dark), pigment(light)) - self.origin

    def stone(self, x, y, z, axes, dark, light, vein=None, sides=12, rings=8, moss=None):
        sx, sy, sz = axes
        a0 = self.rng.uniform(0, tau)
        stretch = [self.rng.uniform(.78, 1.21) for _ in range(sides)]
        bend = self.rng.uniform(-.23, .23)
        rock0, rock1 = pigment(dark), pigment(light)
        last = None
        for j in range(rings + 1):
            t = j / rings
            # Keep irregular angular sides and a mostly buried, flat base.
            profile = cos((t * .96 - .27) * pi / 2) * (1 - t ** 2.9) + .025
            ring = []
            for i in range(sides):
                a = a0 + i * tau / sides
                radial = profile * stretch[i] * self.rng.uniform(.91, 1.09)
                u = cos(a) * sx * radial + t * sx * bend
                v = sin(a) * sy * radial
                height = sz * t + sin(a * 3 + a0) * .13 * sz * sin(pi * t)
                f = noise.noise(Vector((u * .44, v * .44, height * .46 + a0)))
                c = mix(rock0, rock1, min(1, max(0, .34 + .52 * t + f * .53)))
                if vein:
                    drift = height - .62 * u + .18 * v + f * .61
                    main = 1 - smooth(.22, .90, abs(drift - sz * .68))
                    split = 1 - smooth(.07, .40, abs(drift - sz * .37 - v * .21))
                    c = mix(c, pigment(vein), max(.87 * main, .55 * split))
                if moss:
                    nap = noise.noise(Vector((u * .67, v * .67, height * .43 + a0)))
                    amount = smooth(.39,.75,t+nap*.34+f*.31)
                    c = mix(c,mix(pigment("364f35"),pigment(moss),.54+nap*.44),amount*.95)
                ring.append(self.solid.vertex(self.origin + Vector((x + u, y + v, z + height)), (*c, 1)))
            if last:
                for i in range(sides):
                    k = (i + 1) % sides
                    self.solid.faces.append((last[i], last[k], ring[k], ring[i]))
            last = ring
        self.solid.faces.append(tuple(last))

    def ground(self, width, depth, dark, light, striped=False):
        # Grain and erosion soften the boundary so the patch blends into terrain.
        low, high = pigment(dark), pigment(light)
        columns, rows = 81, 59
        salt = self.rng.uniform(0, 50)
        for j in range(rows):
            y = (2 * j / (rows - 1) - 1) * depth
            for i in range(columns):
                x = (2 * i / (columns - 1) - 1) * width
                drift = noise.noise(Vector((x * .26, y * .32, salt)))
                grain = noise.noise(Vector((x * 2.6, y * 2.6, salt + 12)))
                radius = hypot(x / width, y / depth) + .20 * drift
                opacity = .95 * (1 - smooth(.46, .95, radius)) * (.88 + .15 * grain)
                color = .49 + drift * .34 + grain * .31
                if striped:
                    color += .30 * sin(y * 1.08 + x * .22 + drift * 2.4)
                rgb = mix(low, high, min(1, max(0, color)))
                self.earth.vertex(self.origin + Vector((x, y, .012 + .04 * drift)), (*rgb, opacity))
        for j in range(rows - 1):
            for i in range(columns - 1):
                p = j * columns + i
                self.earth.faces.append((p, p + 1, p + 1 + columns, p + columns))

    def scatter(self, count, width, depth, big, dark, light):
        for _ in range(count):
            theta, r = self.rng.uniform(0, tau), self.rng.random() ** .64
            x, y = cos(theta) * r * width, sin(theta) * r * depth
            s = self.rng.uniform(.12, big)
            self.stone(x, y, .024, (s, s * .71, s * .64), dark, light, sides=6, rings=3)

    def install(self, name, leaf, earth, ground, solid):
        if self.solid.faces:
            self.solid.build(name, solid)
        for patch, suffix, material in (
            (self.leaves, " · 叶片", leaf), (self.earth, " · 地表", earth), (self.shade, " · 落影", ground),
        ):
            if patch.faces:
                patch.build(name + suffix, material).visible_shadow = patch is self.leaves


def iron(s):
    s.oval(1, -.1, 12)
    s.stone(-3, 1, -.46, (7.2, 5.9, 11.3), "3d4240", "8b8675", "af724a", sides=19, rings=19)
    s.stone(4.9, -.6, -.42, (6.1, 4.1, 6.5), "423a35", "847970", "a46140", sides=16, rings=13)
    s.stone(-6, -4, -.14, (3.6, 2.7, 2.3), "524842", "96806b", "b3815c", sides=10, rings=7)
    s.scatter(20, 11.3, 7, .58, "544b42", "a38c73")


def sand(s):
    s.ground(13.7, 9.8, "252d2b", "93897b", striped=True)
    s.scatter(78, 10.9, 7.4, .41, "4b4d46", "b2b19b")
    s.stone(-5.1, 2, -.08, (2.25, 1.6, 1.02), "51544c", "96958a", sides=7, rings=5)
    s.stone(4.8, -.1, -.05, (1.82, 1.2, .67), "454d4b", "839092", sides=8, rings=4)


def reeds(s):
    for n, (x, y, h, bend) in enumerate(((-5.4, 1.1, 16.8, -1.8), (-1.5, 1.9, 19.6, 1.8),
                                          (3.5, 0, 18.1, 3.3), (5.9, -2.5, 15.8, 2))):
        top = Vector((x+bend, y+.5, h))
        s.oval(x,y,4.65,-.035-n*.007)
        s.stem((((x,y,-.1),.28), ((x+bend*.27,y,h*.59),.22), (top,.075)), ("56613d","a19d58"), 6)
        for j in range(7):
            root = (x+bend*j*.053, y, .9+j*1.02)
            s.blade(*root,s.rng.uniform(0,tau),s.rng.uniform(3.2,8.6),
                    s.rng.uniform(4,7.1),s.rng.uniform(.63,1.2),"526e33","a8ac60")
        tip = top+Vector((bend*.57,.85,3.45))
        s.stem(((top,.12),(tip,.035)),("89815b","b6a279"),5)
        for j in range(31):
            t=j/31
            start=top.lerp(tip,t)
            a=s.rng.uniform(0,tau)
            spread=(.30+1.12*sin(t*pi))*s.rng.uniform(.65,1.35)
            end=start+Vector((cos(a)*spread+bend*.15,sin(a)*spread,s.rng.uniform(.5,1.6)))
            s.leaf(start,end,s.rng.uniform(.14,.32),"a29362",s.rng.choice(("dfca9e","d3bc92","c1ad7a")),.14,0)


def bark(s):
    for x, y, h, direction in ((-3.4,.4,17.3,-1),(4.6,1.7,11.6,1),(.85,-2.8,7.3,1)):
        s.oval(x,y,5.5 if direction<0 else 4.2, -.023 if direction<0 else -.041)
        s.stem((((x,y,-.22),1.16),((x+.5*direction,y,h*.36),.77),
                ((x+1.2*direction,y+.2,h*.73),.47),((x+2*direction,y+.5,h),.095)),
                ("554b38","a69a76","d0bf9f"),9)
        for j in range(3):
            a=j*2.2+x
            end=(x+cos(a)*2.4,y+sin(a)*2.4,-.12)
            s.stem((((x,y,.35),.52),(end,.07)),("534833","827253"),6)
        for j in range(8):
            t=.43+j*.073
            angle=j*2.4+direction*.58
            root=Vector((x+direction*t*1.35,y+.24*t,h*t))
            d=Vector((cos(angle),sin(angle),0))
            end=root+d*(h*.21)+Vector((0,0,h*.12))
            s.stem(((root,.35 if t<.7 else .23),(end,.052)),("65533b","a69d71"),6)
            for k in range(6):
                leaf_base=root.lerp(end,.31+k*.13)
                a=angle+(-1)**k*s.rng.uniform(.60,1.54)
                length=s.rng.uniform(2.8,4.65)*(.53+h*.030)
                leaf_tip=leaf_base+Vector((cos(a)*length,sin(a)*length,s.rng.uniform(-1.05,.74)))
                s.leaf(leaf_base,leaf_tip,length*.36,"3e6334",
                       s.rng.choice(("81a04f","93a251","769647","628842")), .58,.22)
    for x,y in ((-5.9,-1.7),(-.75,-1.6),(6.1,2)):
        s.stone(x,y,-.01,(.86,.62,.38),"766b54","9a896e",sides=7,rings=4)


def pine(s):
    for x,y,h in ((-3.2,.7,18.1),(4.6,-.3,13.4)):
        s.oval(x,y,5.3,-.021 if x<0 else -.04)
        s.stem((((x,y,-.1),.91),((x-.5,y+.3,h*.48),.50),((x+.45,y,h),.07)),
               ("534632","8f795a"),7)
        for row,r in enumerate((5.6,4.65,3.35,2.1,1.24)):
            z=h*(.29+row*.153)
            size=r*(.72 if x>0 else 1)
            for j in range(4):
                a=row*.44+j*pi/2+s.rng.uniform(-.28,.28)
                root=Vector((x,y,z))
                end=root+Vector((cos(a)*size,sin(a)*size,.55+row*.11))
                s.stem(((root,.27-row*.039),(end,.03)),("5c543b","918464"),5)
                for k in range(16):
                    start=root.lerp(end,s.rng.uniform(.33,1))
                    angle=a+s.rng.uniform(-1.75,1.75)
                    length=s.rng.uniform(1.2,2.55)
                    tip=start+Vector((cos(angle)*length,sin(angle)*length,s.rng.uniform(-.36,.84)))
                    s.leaf(start,tip,s.rng.uniform(.24,.55),"2c5140",
                           s.rng.choice(("4f7758","63865c","759963","547a54")),.24,0)
    s.scatter(20,9,5,.35,"5d5039","aa9469")
    for x,y in ((.1,-4.4),(4.2,-3.6),(-6.2,2.6)):
        s.stone(x,y,.04,(.57,.83,.72),"654c33","a1825b",sides=8,rings=4)


def moss(s):
    s.oval(0,0,11.4)
    for x,y,h,r in ((-5.1,0,3.7,5.3),(2.6,.9,6.65,6.5),(6.2,-2.7,2.9,4.2)):
        s.stone(x,y,-.21,(r,r*.74,h),"444b46","77847a",sides=20,rings=13,moss="7b9658")
        for _ in range(10):
            a, q = s.rng.uniform(0,tau), s.rng.uniform(.13,.62)
            u,v=cos(a)*q*r,sin(a)*q*r*.74
            # Most nodules run into the rock so only a broken nap shows through.
            height=h*(.99-q**1.48)
            radius=s.rng.uniform(.65,1.22)
            s.stone(x+u,y+v,height-radius*.49,(radius,radius*.81,radius*.64),"385039",
                    s.rng.choice(("718955","648356","8b9556","667e4d")),sides=8,rings=4)
    s.scatter(12,11,7,.68,"525f56","84877b")


def poor_iron(s):
    s.ground(12.6,9.2,"725240","bb9869")
    s.scatter(48,10.9,6.7,.58,"5d5248","ab8569")
    for x,y,a in ((-3.7,-1.2,2.35),(.7,1.7,2.8),(5.4,-.55,1.67),(-4.9,2.9,1.15),(1,-3.8,1.42)):
        s.stone(x,y,-.12,(a,a*.67,a*.89),"423e37","826950","b5754d",sides=9,rings=8)


def fiber(s):
    s.oval(0,.4,10)
    for k,(x,y) in enumerate(((-5.9,.9),(0,-.7),(5.5,1.55))):
        for j in range(17):
            a=s.rng.uniform(0,tau)
            start=(x+s.rng.uniform(-1.65,1.65),y+s.rng.uniform(-1.4,1.4),.24)
            length=s.rng.uniform(2.8,6.9)
            end=(start[0]+cos(a)*length,start[1]+sin(a)*length,s.rng.uniform(.5,2.8))
            s.leaf(start,end,s.rng.uniform(.27,.56),"70663c",
                   s.rng.choice(("ccc191","aea16f","c3ae81","8a9165")), s.rng.uniform(.4,2.3),.11)
        s.blade(x,y,.02,k*2.15,4.9,2.4,.53,"60683b","a4a36d")


def soot(s):
    s.ground(12.2,8.65,"484740","817966")
    for nodes in (
        (((-8,-3,.45),.66),((-1,-.75,.86),1.06),((7,2.2,1.15),.79),((8.9,3.65,1.48),.4)),
        (((-2.8,-.95,.52),.59),((-.6,1.35,1.25),.59),((3.1,5.6,.77),.16)),
        (((-5.6,3,.39),.31),((-.8,3.8,.82),.52),((2.15,6,.48),.15)),
        (((-4.7,-4.3,.55),.52),((-.75,-4.2,.49),.31),((1.6,-3.1,.42),.16)),
    ):
        s.stem(nodes,("282923","57574b","837967"),8)
    s.scatter(45,10.1,6.3,.58,"49463e","968f7d")
    s.scatter(27,8.3,4.9,.49,"332d28","696058")


def bark_and_stone():
    mat=bpy.data.materials.new("山野木石")
    mat.use_nodes=True
    tree=mat.node_tree
    color=tree.nodes.new("ShaderNodeVertexColor")
    color.layer_name="Pigment"
    surface=tree.nodes.get("Principled BSDF")
    surface.inputs["Roughness"].default_value=.88
    surface.inputs["Emission Strength"].default_value=.075
    tree.links.new(color.outputs["Color"],surface.inputs["Base Color"])
    tree.links.new(color.outputs["Color"],surface.inputs["Emission Color"])
    return mat


def bake(output):
    scene = stage(4,4)
    leaf, earth, shade, solid = foliage(), mud_material(), contact_shadow(), bark_and_stone()
    recipes = (
        (0,"含铁岩层",iron), (1,"黑砂滩",sand), (3,"青苇荡",reeds),
        (4,"楮树林",bark), (5,"松林",pine), (6,"岩阴墨苔",moss),
        (8,"含铁砂土",poor_iron), (10,"草木纤维",fiber), (11,"草木炭烟",soot),
    )
    for slot, name, shape in recipes:
        site = Site(slot)
        shape(site)
        site.install(name, leaf, earth, shade, solid)
    scene.render.filepath = str(output)
    bpy.ops.render.render(write_still=True)


if __name__ == "__main__":
    bake(Path(sys.argv[sys.argv.index("--") + 1]).resolve())
