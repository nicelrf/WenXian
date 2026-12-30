"""A natural arch in nephrite-bearing rock, built from scratch in Blender.
No scene libraries, imported objects, prefab plants or external textures.
Run via Tests/BakeMountainGates.py -- <art> <models> --kind jade.
"""
from math import cos, sin, pi, tau, exp, radians
from random import Random
from functools import lru_cache

import bpy
from mathutils import Vector as V

rng = Random()
u, pick = rng.uniform, rng.choice
up = V((0,0,1))


def radial(a):
    return V((cos(a),sin(a),0))


@lru_cache(None)
def rgb(hexcode):
    return V(tuple(x/255 for x in bytes.fromhex(hexcode)))


def material(name, grain, light, *, gloss=.88, veins=False, fading=False):
    mat = bpy.data.materials.new(name)
    mat.use_nodes = True
    tree = mat.node_tree
    link = tree.links.new
    bs = tree.nodes.get("Principled BSDF")
    bs.inputs["Roughness"].default_value = gloss
    bs.inputs["Specular IOR Level"].default_value = .17
    bs.inputs["Emission Strength"].default_value = light

    def node(kind,x,y):
        n = tree.nodes.new("ShaderNode"+kind)
        n.location = (x,y)
        return n

    pigment = node("VertexColor",-790,490)
    pigment.layer_name = "岩彩"
    if fading:
        link(pigment.outputs[1],bs.inputs["Alpha"])
    coord = node("TexCoord",-1350,200)
    warp = node("VectorMath",-1160,150)
    warp.operation = "MULTIPLY"
    warp.inputs[1].default_value = (1,.86,.35) if veins else (1,1,.78)
    link(coord.outputs["Object"],warp.inputs[0])
    grainfield = node("TexNoise",-947,80)
    link(warp.outputs[0],grainfield.inputs[0])
    for key,value in {"Scale":grain,"Detail":4.3,"Roughness":.64,"Distortion":.31}.items():
        grainfield.inputs[key].default_value = value
    ramp = node("ValToRGB",-700,80)
    link(grainfield.outputs[0],ramp.inputs[0])
    stops = ramp.color_ramp.elements
    stops[0].position,stops[0].color = .24,(.35,.47,.58,1)
    stops[1].position,stops[1].color = .74,(1.48,1.37,1.16,1)
    if veins:
        for t,c in [(.39,(.63,.73,.72)),(.418,(.31,.37,.37)),(.44,(1.21,1.2,1.07)),
                    (.49,(.82,.91,.89)),(.56,(1.17,1.12,1.02)),(.58,(.84,.89,.9))]:
            stops.new(t).color = (*c,1)
    pattern = ramp.outputs[0]
    if veins and gloss>.7:
        band = node("VectorMath",-1150,-365)
        band.operation = "MULTIPLY"
        band.inputs[1].default_value = (.13,.22,1.15)
        link(coord.outputs["Object"],band.inputs[0])
        stripes = node("TexNoise",-935,-385)
        stripes.inputs["Scale"].default_value = .29
        stripes.inputs["Detail"].default_value = 3.7
        link(band.outputs[0],stripes.inputs[0])
        fold = node("ValToRGB",-714,-349)
        link(stripes.outputs[0],fold.inputs[0])
        deck = fold.color_ramp.elements
        deck[0].position,deck[0].color = .276,(.49,.56,.56,1)
        deck[1].position,deck[1].color = .716,(1.22,1.13,.96,1)
        deck.new(.463).color = (.8,.86,.87,1)
        deck.new(.48).color = (.36,.41,.48,1)
        deck.new(.50).color = (1.32,1.27,1.22,1)
        deck.new(.586).color = (.7,.76,.78,1)
        layers = node("MixRGB",-485,-57)
        layers.blend_type = "MULTIPLY"
        layers.inputs[0].default_value = .71
        link(pattern,layers.inputs[1])
        link(fold.outputs[0],layers.inputs[2])
        pattern = layers.outputs[0]
    paint = node("MixRGB",-308,300)
    paint.blend_type = "MULTIPLY"
    paint.inputs[0].default_value = .92
    link(pigment.outputs[0],paint.inputs[1])
    link(pattern,paint.inputs[2])
    link(paint.outputs[0],bs.inputs["Base Color"])
    link(paint.outputs[0],bs.inputs["Emission Color"])
    if veins:
        relief = node("Bump",-360,-150)
        relief.inputs["Distance"].default_value = .29
        relief.inputs["Strength"].default_value = .39
        link(pattern,relief.inputs["Height"])
        link(relief.outputs[0],bs.inputs["Normal"])
    return mat


class Part:
    def __init__(self,name,*surfaces):
        self.name,self.surfaces = name,surfaces
        self.verts,self.faces,self.paints,self.ids = [],[],[],[]

    def point(self,co):
        self.verts.append(tuple(co))
        return len(self.verts)-1

    def face(self,indices,color,material_id=0,alpha=None):
        self.faces.append(indices)
        self.ids.append(material_id)
        for i in indices:
            self.paints.extend((*color,alpha[i] if alpha else 1))

    def build(self,root):
        data = bpy.data.meshes.new(self.name)
        data.from_pydata(self.verts,[],self.faces)
        for m in self.surfaces:
            data.materials.append(m)
        data.polygons.foreach_set("material_index",self.ids)
        layer = data.color_attributes.new("岩彩","BYTE_COLOR","CORNER")
        layer.data.foreach_set("color_srgb",self.paints)
        assert not data.validate(),self.name
        data.update()
        obj = bpy.data.objects.new(self.name,data)
        bpy.context.scene.collection.objects.link(obj)
        obj.parent = root
        return obj


def moon(rock,gem):
    # Sweep an uneven cross section between two fans of pitched rock.
    # The aperture breaks off at ground level. The jade belongs to the
    # exposed inside of the rock itself, not a separate frame over the opening.
    arch = Part("穿月 · 透岩玉脉",rock,gem)
    arc = []
    # Across the tunnel: (fraction from opening, lateral depth, mineral seam).
    section = [(0,0,1),(.014,-.40,1),(.07,-.76,1),(.18,-.89,1),
               (.25,-1,0),(.41,-1.1,0),(.64,-.96,0),(.84,-.78,0),
               (1,-.45,0),(1.04,.05,0),(.97,.51,0),(.88,.72,0),
               (.75,.96,0),(.49,1,0),(.27,.9,0),(.16,.88,1),(.05,.68,1),(.015,.42,1)]
    count = 76
    for i in range(count+1):
        a = radians(-69+318*i/count)
        # The roof is folded towards the high western shoulder.
        bulge = 16*exp(-((a-2.06)/.44)**2)+7*exp(-((a-.32)/.45)**2)
        rim = 30.5+1.15*cos(3*a+.2)+.68*sin(6*a)+.44*sin(11*a)+u(-.55,.55)
        mass = 14+bulge+2*sin(5*a)+2.1*sin(10*a+1)+u(-1.7,1.7)
        thick = 10+2.7*sin(2.4*a+.75)+2*cos(5*a)+u(-.87,.87)
        row = []
        for j,(t,b,exposed) in enumerate(section):
            shift = (.225+.09*sin(6*a)+.048*cos(15*a)) if j in (3,15) else t
            if j in (4,14):
                shift = .33+.10*sin(6*a)+.025*cos(17*a)
            r = rim+mass*shift+u(-.42,.42)+(.36 if exposed else 1.24)*sin(8.4*a+j*.71)
            angle = a+sin(j*1.7+a*3)*.025+u(-.01,.01)
            z = max(-.25,28.3+r*sin(angle))
            x = r*1.065*cos(angle)-z*.041+1.13
            y = 2*sin(a*3)+thick*b+u(-.68,.68)
            row.append(arch.point((x,y,z)))
        arc.append(row)
    for i in range(count):
        a = radians(-69+318*(i+.5)/count)
        for j,(_,_,ore) in enumerate(section):
            k = (j+1)%len(section)
            p,q,r,s = arc[i][j],arc[i][k],arc[i+1][k],arc[i+1][j]
            if ore:
                value = .58+.23*sin(5*a+.4*j)+.14*cos(8*a+j)+u(-.11,.11)
                color = rgb("1c645b").lerp(rgb("8fdbc1"),value)
                if j in (1,2,16):
                    color = color.lerp(rgb("bbefcc"),.39+.25*sin(a*9))
                if j in (3,15):
                    color *= .78
            else:
                frac = .48+.24*sin(7*a+j*.4)+.25*sin(a)
                color = rgb("505b60").lerp(rgb("ada996"),frac)
                if j in (4,14):
                    color = color.lerp(rgb("436d59"),.55)
                if j in (8,9):
                    color = color.lerp(rgb("aba988"),.49)
            color *= u(.9,1.09)
            arch.face((p,q,r),color,ore)
            arch.face((p,r,s),color*u(.89,1.09),ore)
    for row in [arc[0][::-1],arc[-1]]:
        arch.face(row,rgb("615e51"))
    return arch


def spur(part,foot,extent,sway,shade,edges=12):
    # Vertical fractures continue over separate ledges of each inclined shard.
    width,depth,height = extent
    phase = u(0,tau)
    skew = u(-.12,.12)
    ribs = [(tau*(j+u(-.22,.22))/edges, u(.77,1.17),u(-.25,.19)) for j in range(edges)]
    slices = [(-.18,.91),(.16,1),(.54,.86),(.71,.8),(.93,.65),(1,.35)] if height>9 else [
        (-.19,.88),(.35,1),(.86,.78),(1,.55)]
    rows = []
    for n,(t,k) in enumerate(slices):
        ring = []
        for a,rad,split in ribs:
            f = k*rad*u(.92,1.09)
            x = width*f*cos(a+phase)+sway[0]*t
            y = depth*f*sin(a+phase)+sway[1]*t
            h = height*(t+k*(split*.19+skew*cos(a)+u(-.041,.041)))
            ring.append(part.point(V(foot)+V((x,y,h))))
        if n:
            last = rows[-1]
            for j,(_,_,split) in enumerate(ribs):
                p,q,r,s = last[j-1],last[j],ring[j],ring[j-1]
                face = shade*(.71+t*.33+split*.61+u(-.063,.063))
                part.face((p,q,r),face)
                part.face((p,r,s),face*u(.88,1.11))
        rows.append(ring)
    part.face(rows[0][::-1],shade*.63)
    part.face(rows[-1],shade*1.12)


def landscape(rock,gem):
    components = []
    # The eastern lip sits lower. Its spurs alternate with leaning fins of
    # different widths so the model has its own silhouette from both sides.
    for side,slopes in [
        ("北崖",[(-51,4,15,14,90,9,1),(-54,-7,11,11,63,2,-2),(-43,7,10,11,62,2,0),
                 (-63,4,12,12,42,4,2),(-40,-7,9,8,36,-8,-2),(-47,15,17,9,58,1,-1),
                 (-31,3,8,8,14,-8,0),(-53,-16,9,8,27,3,1),(-60,14,12,11,20,4,1)]),
        ("东麓",[(50,4,13,13,56,-6,1),(54,-4,14,14,40,1,-2),(44,-10,9,9,34,-3,1),
                 (62,6,10,11,28,-6,2),(44,12,10,11,33,5,-2),(28,0,9,9,14,9,-1),
                 (38,-15,9,9,14,-1,-1),(52,15,9,9,20,1,0),(59,-13,10,8,18,2,0)])]:
        part = Part("斜层 · "+side,rock)
        for x,y,w,d,h,dx,dy in slopes:
            col = rgb(pick(["828577","84857a","898675","929183","9c9886"]))
            spur(part,(x,y,0),(w,d,h),(dx,dy),col,17)
            for _ in range(4):
                a = u(0,tau)
                foot = (x+w*.62*cos(a),y+d*.61*sin(a),0)
                t = u(.38,.91)
                spur(part,foot,(w*u(.22,.56),d*u(.24,.64),h*t),(dx*t,dy*t),col*u(.84,1.13),9)
        components.append(part)
    agate = Part("断面 · 碎玉",gem)
    for k in [-1,1]:
        for s in [-1,1]:
            for _ in range(7):
                h = u(2.4,9.7)
                spur(agate,(k*u(20,30),s*u(7,12),0),(h*.29,h*.28,h),(k*h*.47,u(-1,1)),
                     rgb(pick(["4c9380","62b49a","93cbb2","427569"])),6)
    components.append(agate)
    return components

def leaflet(part,base,delta,width,hue):
    side = V((delta.y,-delta.x,.07)).normalized()*width
    mid = base+delta*.46+up*width*.48
    p,q,r,s,t = [part.point(v) for v in (base,mid+side,base+delta,mid-side,mid+up*width*.52)]
    part.face((p,q,r,t),hue)
    part.face((p,t,r,s),hue*.83)


def rosette(part,base,radius,count):
    for i in range(count):
        az = tau*(i+u(-.42,.42))/count
        d = radius*u(.57,1.13)
        tip = (radial(az)+up*u(.36,1.35))*d
        hue = rgb(pick(["62913f","99b33e","5c934d","afbf58","679d45"]))
        leaflet(part,base,tip,d*u(.105,.29),hue)


def meadow(rock,humus,leaf):
    ground = Part("穿山 · 碎土",humus)
    grit = Part("水磨 · 岩屑",rock)
    grass = Part("溪草 · 石菖蒲",leaf)
    fade = []
    n = 98
    for j in range(n):
        a = tau*j/n
        jag = 1+.038*sin(a*11)+.026*cos(18*a)+u(-.023,.023)
        for k in range(13):
            t = (k+.08)/12.08
            x = 81*cos(a)*t*jag
            y = 36*sin(a)*t*jag
            z = min(1,abs(x)/24)*(.75+.33*sin(x)+.28*cos(y))*(1-t**3)
            ground.point((x,y,z))
            fade.append(min(1, max(0,(1-t)*4.8)))
    for j in range(n):
        for k in range(12):
            p,q = j*13+k,((j+1)%n)*13+k
            x,y,z = ground.verts[p]
            t = min(1,abs(x-3*sin(y*.10))*.04)
            paint = rgb("b3996b").lerp(rgb("687848"),t)
            ground.face((p,p+1,q+1,q),paint*u(.83,1.08),alpha=fade)
    for _ in range(294):
        a = u(0,tau)
        x,y = 76*cos(a)*u(.58,1),32*sin(a)*u(.51,1)
        if abs(x)<12:
            continue
        size = u(.54,2.55)
        if 30<abs(x)<58 and abs(y)<22:
            size *= 2.9
        spur(grit,(x,y,.2),(size,size*.81,size*u(.4,.98)),(size*.21,-size*.18),
             rgb(pick(["777970","8d907b","aaa992","a3a394"])),7)
        if u(0,1)<.77:
            rosette(grass,V((x+size,y,.48)),u(1.35,3.7),rng.randint(6,12))
    for _ in range(81):
        x,y = u(-17,17),u(-28,28)
        r = u(.27,1.6)
        spur(grit,(x,y,.09),(r*1.53,r,r*.35),(.03,.12),rgb("aba891")*u(.7,1.1),6)
    # Low weathering apron follows the rock toes instead of tracing the
    # outline of the whole footprint. The worn central strip stays flush.
    for side in (-1,1):
        for count in range(82):
            a = u(0,tau)
            x = (45+26*cos(a))*side
            y = 20*sin(a)+u(-3.7,3.7)
            size = u(1.32,5.9)
            spur(grit,(x,y,.18),(size,size*.8,size*u(.47,1.46)),(.28,.49),
                 rgb(pick(["85867a","a4a394","8d9483","7f826e"])),8)
            base = V((x,y,.48+size*.57))
            if u(0,1)<.61:
                rosette(grass,base,size*u(.78,1.52),12)
                spur(grass,base,(size*.85,size*.8,size*.45),(.44,.09),rgb("699134"),8)
    return ground,grit,grass


def foliage(parts,leaf,flower):
    # Grow on the actual ledges, sampling the model in its local coordinates.
    moss = Part("岩衣 · 苔面",leaf)
    fern = Part("羽叶 · 蕨丛",leaf)
    runners = Part("石隙 · 悬萝",leaf)
    bells = Part("野花 · 紫白",flower)
    for part in parts:
        for face in part.faces:
            if len(face)<5:
                continue
            pts = [V(part.verts[i]) for i in face]
            center = sum(pts,V())/len(pts)
            if center.z<6 or max(p.z for p in pts)-min(p.z for p in pts)>6:
                continue
            size = (pts[0]-center).length
            if size<1.2 or u(0,1)<.18:
                continue
            for _ in range(7):
                bud = center.lerp(pick(pts),u(.14,.89))
                rosette(fern,bud,u(.6,1.15)*min(size,4.4),8)
                w = min(size,5.1)*u(.52,1.12)
                spur(moss,bud,(w,w,.59*w),(.1,.1),rgb(pick(["5a813e","7ca536","91ae35"])),8)
    # A discontinuous sunlit growth with small tenacious hanging stems.
    rock = parts[0]
    for i in range(26,55):
        if i in (35,36,37,42,48):
            continue
        for j in (7,8,9,10,11):
            if u(0,1)<.25:
                continue
            p = V(rock.verts[i*18+j])
            h = u(1.45,4.3)
            spur(moss,p,(h*1.25,h*.95,h*.4),(.3,.04),rgb(pick(["628536","799930","86a642"])),8)
            rosette(fern,p+up*h*.29,h*.85,9)
    for i in [31,32,35,41,45,46,47,50,52]:
        for j,s in [(5,-1),(13,1)]:
            origin = V(rock.verts[i*18+j])
            length = u(7,23)*(1.4 if i in (31,46) else .8)
            if i in (35,41):
                length = min(length,5)
            previous = origin
            for k in range(round(length)):
                p = origin+V((.9*sin(k*.39+i),s*(1.56+.48*sin(k*.4)),-k))
                if k:
                    a,b,c,d = (runners.point(v) for v in (previous,previous+V((.17,0,0)),p+V((.17,0,0)),p))
                    runners.face((a,b,c,d),rgb("5d753e"))
                previous = p
                tip = V(((-1)**k*u(1,2.2),s*u(.2,1.4),-u(.7,1.7)))
                leaflet(runners,p,tip,u(.44,.83),rgb(pick(["649330","a3b540","6a963e"])))
                if k>length*.51 and i in (31,35,46,47):
                    spur(bells,p,(.79,.75,1.24),(.15,.11),rgb(pick(["f6e8ff","cbafff","c1a0e2"])),5)
    # Leaves spring from the rock surface in loose, downturned sprays.
    # Sparse growth on the vertical ribs keeps long mineral fractures visible.
    for part in parts[1:]:
        candidates = []
        for x,y,z in part.verts:
            if (abs(x)>43 or abs(y)>10) and z>10 and abs(x)>36:
                candidates.append(V((x,y,z)))
        for _ in range(37):
            p = pick(candidates)
            d = u(1.3,3.35)
            for _ in range(3):
                h = d*u(.48,.97)
                start = p+radial(u(0,tau))*d*.45
                spur(moss,start,(h*1.45,h,h*.52),(.17,.1),rgb(pick(["648a2e","4a713c","6c9d2c"])),7)
                rosette(fern,start+up*h*.33,h*.87,9)
                for j in range(11):
                    a = u(0,tau)
                    tip = radial(a)*u(.68,1.06)*h-up*u(.22,.97)*h
                    leaflet(fern,start,tip,h*u(.14,.29),rgb(pick(["7a972e","477a35","599533"])))
    return moss,fern,runners,bells


def bake_pass(output,models,facings,proof):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.preferences.filepaths.save_version = 0
    rng.seed(418071)
    sc = bpy.context.scene
    sc.name = "问仙 · 青玉月门"
    sc.render.engine = "CYCLES"
    sc.render.threads_mode = "FIXED"
    sc.render.threads = 7
    sc.cycles.samples = 4 if proof else 14
    sc.cycles.use_adaptive_sampling = False
    sc.cycles.use_denoising = True
    sc.cycles.max_bounces = 3
    sc.cycles.diffuse_bounces = 1
    sc.render.film_transparent = True
    sc.render.resolution_percentage = 100
    sc.render.resolution_x,sc.render.resolution_y = (384,344) if proof else (768,688)
    sc.render.image_settings.file_format = "PNG"
    sc.render.image_settings.color_mode = "RGBA"
    sc.render.dither_intensity = 0
    sc.render.filter_size = 1.12
    sc.view_settings.view_transform = "Standard"
    sc.world = bpy.data.worlds.new("山岚")
    sc.world.use_nodes = True
    background = sc.world.node_tree.nodes.get("Background")
    background.inputs[0].default_value = (.46,.62,.89,1)
    background.inputs[1].default_value = .8

    def obj(name,data):
        result = bpy.data.objects.new(name,data)
        sc.collection.objects.link(result)
        return result

    # Same map light directions, camera elevation, physical scale and point of contact.
    for name,d,energy,c,angle in [("昼光",(-.69,-.48,.96),2.95,(1,.884,.68),9),
                                  ("漫射",(.32,.8,.53),.68,(.76,.88,1),20)]:
        sun = obj(name,bpy.data.lights.new(name,"SUN"))
        sun.data.energy,sun.data.color,sun.data.angle = energy,c,radians(angle)
        sun.location = V(d)*320
        sun.rotation_euler = V(d).to_track_quat("Z","Y").to_euler()
    camera = obj("山间",bpy.data.cameras.new("地图 · 正交"))
    camera.data.type = "ORTHO"
    camera.data.ortho_scale = 192
    camera.location = (0,-400*cos(pi/6),200+35/cos(pi/6))
    camera.rotation_euler = (pi/3,0,0)
    sc.camera = camera
    root = obj("月下 · 山口",None)
    stone = material("片麻岩 · 细理",.34,.093,veins=True)
    jade = material("青玉 · 天然沁色",.36,.53,gloss=.35,veins=True)
    leaf = material("石生叶 · 野青",.68,.14)
    petal = material("花被 · 雪紫",.6,.29)
    earth = material("碎土 · 松软边缘",.49,.053,fading=True)
    parts = [moon(stone,jade),*landscape(stone,jade)]
    parts.extend(foliage(parts[:3],leaf,petal))
    parts.extend(meadow(stone,earth,leaf))
    for part in parts:
        part.verts = [(x,y,max(-.18,z)) for x,y,z in part.verts]
        part.build(root)
    print("GATE jade",len(parts),sum(len(p.faces) for p in parts),flush=True)
    for i in facings:
        root.rotation_euler.z = radians((25,-25,-155,155)[i])
        bpy.context.view_layer.update()
        if not proof and i==facings[0]:
            sc.render.filepath = "//jade-preview.png"
            for screen in bpy.data.screens:
                for area in screen.areas:
                    if area.type=="VIEW_3D":
                        space = area.spaces.active
                        space.shading.color_type = "VERTEX"
                        space.overlay.show_overlays = False
                        space.region_3d.view_perspective = "CAMERA"
            bpy.ops.wm.save_as_mainfile(filepath=str(models/"jade.blend"),compress=True)
        sc.render.filepath = str(output/f"jade{i}.png")
        bpy.ops.render.render(write_still=True)

