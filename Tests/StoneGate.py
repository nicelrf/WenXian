"""Mountain-side ruins. Invoked by BakeMountainGates.py inside Blender."""
import sys
import bpy
from math import pi, tau, sin, cos, sqrt, radians
from mathutils import Vector as V


def bake_stone(out, models, workshop, args):
    # Same Cycles sky, two suns, camera, vertex pigments, grass and crags as the mountains.
    sys.path.insert(0, str(workshop / "BlenderScenery" / "Production"))
    import studio as st
    from studio import Batch, rng, u, rand, pick, tint, mix, clamp, X, Y, Z, rad
    from wild import crag, boulder, pine, vines, pad, spray
    from field import tuft

    scene = st.s
    scene.render.threads = 7
    scene.render.filter_size = 1.12
    scene.cycles.samples = 4 if args.proof else 12
    scene.cycles.transparent_max_bounces = 12
    scene.cycles.seed = 829
    # Orthographic projection to a 192 x 172 map rectangle. Local (0,0,0) projects to (96,121).
    st.view(192, 172, 2 if args.proof else 4, (0,0,35 / cos(pi/6)))
    with bpy.data.libraries.load(str(workshop / "Highlands" / "models" / "ridge0.blend"), link=False) as (_, data):
        data.materials = ["山石 · 云母斑", "石脉 · 砂土与坡脚", "松针 · 新叶"]
    granite, soil, leaves = data.materials
    bronze = st.shader("青铜 · 烟金", .52, .32, .67, .16, .18)
    celadon = st.shader("岫玉 · 青白沁", .33, .39, .37, .22, .065)
    glow = st.shader("萤石 · 灵光", .38, .16, .35, .84)
    bark = st.timber

    # A pale mineral vein within the jade. Object coordinates keep it fixed when the gate turns.
    def veining():
        tree = celadon.node_tree
        bsdf = tree.nodes.get("Principled BSDF")
        base = bsdf.inputs["Base Color"].links[0].from_socket
        def add(kind, x, y):
            node = tree.nodes.new("ShaderNode"+kind)
            node.location = (x,y)
            return node
        link = tree.links.new
        stretch = add("VectorMath",-920,-370)
        stretch.operation = "MULTIPLY"
        stretch.inputs[1].default_value = (.35,.65,1.1)
        link(add("TexCoord",-1140,-370).outputs["Object"], stretch.inputs[0])
        tex = add("TexNoise",-710,-370)
        tex.inputs["Scale"].default_value = .25
        tex.inputs["Detail"].default_value = 3.2
        tex.inputs["Distortion"].default_value = .46
        link(stretch.outputs[0],tex.inputs["Vector"])
        ramp = add("ValToRGB",-480,-380)
        link(tex.outputs["Fac"],ramp.inputs[0])
        col = ramp.color_ramp
        col.elements[0].position, col.elements[0].color = .25,(.38,.62,.68,1)
        col.elements[1].position, col.elements[1].color = .68,(1.28,1.27,1.12,1)
        for t,c in [(.47,(.72,.88,.94,1)),(.51,(1.68,1.45,1.28,1)),(.526,(.81,.93,.98,1))]:
            col.elements.new(t).color = c
        m = add("MixRGB",-145,-200)
        m.blend_type = "MULTIPLY"
        m.inputs[0].default_value = .88
        link(base,m.inputs[1])
        link(ramp.outputs[0],m.inputs[2])
        link(m.outputs[0],bsdf.inputs["Base Color"])
        link(m.outputs[0],bsdf.inputs["Emission Color"])

    veining()

    def weather(batch, amount=.25):
        ob = batch.mesh()
        if ob is None:
            return
        mod = ob.modifiers.new("迎光石棱", "BEVEL")
        mod.width, mod.segments, mod.angle_limit = amount, 2, .68
        return ob

    def cut_stone(batch, center, size, pigment, damage=.6, angle=0):
        """Each stone has an individually chipped perimeter and a worn upper arris."""
        w,d,h = (v*.5 for v in size)
        cut = min(w*.45,d*.45,damage*2.4)
        outline = []
        for x,y in ((-1,-1),(1,-1),(1,1),(-1,1)):
            a = (x*(w-cut*u(.6,1.3)),y*d)
            b = (x*w,y*(d-cut*u(.6,1.3)))
            outline.extend((b,a) if x*y>0 else (a,b))
        def row(z,k):
            return [V(center)+st.turn((x*(1-k/w)+u(-.27,.27)*damage,
                                       y*(1-k/d)+u(-.27,.27)*damage,z+u(-.2,.2)*damage),angle)
                    for x,y in outline]
        chamfer = min(h*.52,damage)
        batch.rings([row(-h,.2*chamfer),row(h-chamfer,0),row(h,.88*chamfer)],
                    lambda j,i:tint(pigment, (.84 if j==0 else 1.08)*u(.93,1.06)))

    def footing():
        """Uneven feathered bank receives real shadows. Leave the approaches open on both sides."""
        earth = Batch("缓坡 · 沙土与草根",soil)
        scree = Batch("石径 · 青石与崩角",granite)
        greens = Batch("石隙 · 草叶",leaves)
        radii = [(.04,.9),(.26,1),(.5,1),(.71,1),(.80,.94),(.88,.76),(.95,.34),(1,0)]
        rx,ry = 86,39
        n = 136
        def at(a,t):
            edge = 1 + (.034*cos(5*a)+.028*sin(11*a)+.024*cos(19*a))*t
            return V((edge*t*rx*cos(a),edge*t*ry*sin(a),(.75+.52*sin(9*a))*clamp(3-3.2*t)-.28))
        for i in range(n):
            a = tau*i/n
            for t,_ in radii:
                earth.pts([at(a,t)])
        k = len(radii)
        for i in range(n):
            for j in range(k-1):
                p,q = i*k+j,((i+1)%n)*k+j
                c = mix("534e3a","989354",j/7+u(-.16,.16))
                earth.face((p,p+1,q+1,q),tint(c,u(.92,1.12)))
        earth.face(tuple(range(0,k*n,k)),"675739")
        base = earth.mesh().data
        colors = base.color_attributes["色料"].data
        for loop in base.loops:
            t,alpha = radii[loop.vertex_index%k]
            colors[loop.index].color[3] = alpha
        for i in range(142):
            p = at(u(0,tau),u(.62,.96))
            if abs(p.x)<20:
                continue
            if rand()<.62:
                r = u(.53,2.4)
                boulder(scree,p.x,p.y,p.z,r,r*u(.58,1.1),r*u(.54,1.2))
            tuft(greens,p,u(1.4,4.1))
            if rand()<.32:
                spray(greens,p,u(2.4,4.3),pick(["8ba84d","80a342","749334"]),10,.71)
        # Steps decrease in width towards the path and break up into independent flagstones.
        for i in range(-4,5):
            y = i*7.1
            level = [7,6.6,5.2,3.5,1.8][abs(i)]
            start = -[28,27,26,23,19][abs(i)]+u(-2,1.5)
            cuts = [start,u(-13,-4),u(5,14),-start+u(-1.5,1.5)]
            for j in range(3):
                x = .5*(cuts[j]+cuts[j+1])
                h = level+u(-.16,.18)
                cut_stone(scree,(x,y+u(-.22,.22),h/2),(cuts[j+1]-cuts[j]-.16,7.4,h),
                          tint(pick(["989e92","a7a797","9d9e8d","878f88"]),u(.92,1.12)),.52,u(-.03,.03))
        weather(scree,.13)
        greens.mesh()

    def garden():
        rock = Batch("石脊 · 叠嶂",granite)
        f = Batch("悬藤 · 松萝",leaves)
        wood,needles = Batch("松根 · 盘干",bark),Batch("松枝 · 横翠",leaves)
        pieces = [(-51,4,19,18,72,-4,1),(-63,-2,13,14,41,-3,-3),(-48,-12,14,11,29,-4,-2),
                  (51,2,20,19,53,3,2),(62,6,13,14,32,5,-1),(47,-14,15,12,23,4,2),
                  (-46,16,15,11,37,-5,0),(46,15,13,12,29,6,-3)]
        pine(wood,needles,(-55,4,70),32,-.95,1)
        pine(wood,needles,(54,4,51),20,1,0)
        for x,y,w,d,h,dx,dy in pieces:
            rows = crag(rock,(x,y,0),w,d,h,(dx,dy),pick(["b4a287","b7aa92","b7ad9f","a7a492"]))
            vines(f,rows,(x,y,0),w,d,h,(dx,dy),.78)
        for side in (-1,1):
            for i in range(54):
                x = side*u(25,68)
                y = pick([-1,1])*u(9,24)*sqrt(1-(x/78)**2)
                w = u(1.2,5.3)
                boulder(rock,x,y,.13,w,w*u(.6,1),w*u(.68,1.42))
                if rand()<.63:
                    pad(f,(x,y,w*.62),w*u(.62,1.3),pick(["447041","568434","759732"]),.62,n=7)
                    spray(f,(x,y,w),w*.85,pick(["75a23c","9dbd4b"]),11,.73)
        rock.v = [(x,y,max(-.12,z)) for x,y,z in rock.v]
        rock.mesh()
        f.mesh()
        wood.mesh()
        needles.mesh()

    def ivy(batch, pos, length, sign, density=1):
        x,y,z = pos
        for j in range(density):
            root = V((x+u(-2.5,2.5),y,z))
            steps = int(length*u(.48,1.15))
            phase = u(0,tau)
            line = [root+V((sin(i*.37+phase)+.06*i,sign*(.43+.5*sin(i*.52)), -i)) for i in range(steps)]
            batch.rod(line,.19,"637337",5)
            for i,p in enumerate(line):
                if i%2==0 or rand()<.32:
                    spray(batch,p,u(1.25,2.6)*(1-.51*i/steps),pick(["71983e","609235","a2b644","91ac3a"]),7,.36)

    def band(batch, x, y, z, r, width, depth, pigment, a0=0, a1=tau, steps=64):
        """A cut arc with flat faces, bevels and a visible inner reveal."""
        h = width*.5
        t = depth*.5
        k = min(.48,.58*h,.58*t)
        profile = [(-h,-t+k),(-h+k,-t),(h-k,-t),(h,-t+k),(h,t-k),(h-k,t),(-h+k,t),(-h,t-k)]
        rings = []
        for j in range(steps+1):
            a = a0+(a1-a0)*j/steps
            rings.append([(x+(r+dr)*cos(a),y+dy,z+(r+dr)*sin(a)) for dr,dy in profile])
        batch.rings(rings,pigment,caps=a1-a0<tau-.001)

    def bi(frame, jade, light, y, z, size, sign):
        for radius,width,offset,pigment,part in [(.83,.43,0,"514634",frame),(.88,.18,.35,"c1a066",frame),
            (.58,.45,.48,"61bba6",jade),(.29,.14,.53,"d9bc7b",frame)]:
            band(part,0,y+sign*offset,z,size*radius,size*width,1.7,pigment,steps=32)
        for i in range(8):
            a = tau*i/8
            frame.ball((size*.87*cos(a),y+sign*1.15,z+size*.87*sin(a)),(.36,.27,.36),"c4af83",6,3)
        light.ball((0,y+.6*sign,z),(size*.2,1,size*.2),"9bf1d2")


    def ancient_gate():
        pillars = Batch("太古 · 断石",granite)
        scroll = Batch("饕纹 · 阴刻",st.stone)
        jade = Batch("玉璧 · 云篆",celadon)
        copper = Batch("铜饰 · 绿锈",bronze)
        light = Batch("玉心",glow)
        green = Batch("石衣 · 薜荔",leaves)
        for sign in (-1,1):
            x = sign*33
            for z,w,d,h,c in [(6,29,29,11,"797e74"),(13,25,26,4,"929787"),
                              (18,21,21,6,"838978"),(42,19,20,43,"8a8b78"),
                              (65,22,23,5,"a19c85"),(69,27,26,4.6,"858b79")]:
                cut_stone(pillars,(x,0,z),(w,d,h),c,1.26,u(-.023,.023))
            for s in (-1,1):
                # Long chiselled grooves, stepped inward like a seal, in the faces of the uprights.
                def face(a,b,depth=10.36):
                    return (x+sign*a,s*depth,b)
                for edge in (-1,1):
                    scroll.beam(face(edge*6,22),face(edge*6,61),.78,"676e5d",5)
                    scroll.beam(face(edge*5,22),face(edge*5,61),.45,"afac91",5)
                scroll.slab((x,s*10.05,42),(8,.77,37),"465654")
                # Bronze cloud shoulders surround the eye of the pillar.
                for direction in (-1,1):
                    pattern = [(.45,59),(3.2,56.8),(3.2,51.8),(.46,49.1),(.46,46.2),
                               (3.2,43.8),(3.2,39.6),(1.55,38),(1.55,35.8),(3,34.4),(3,31),(.4,26)]
                    copper.rod([face(a*direction,b,10.58) for a,b in pattern],.58,"a9a37e",6)
                    jade.rod([face(a*direction,b,10.65) for a,b in [(0,44.5),(1.74,42),(0,39.5)]],
                             [.41,.63,.38],"78bfa4",6)
                band(jade,x,s*10.67,54,1.67,1.01,1.1,"7db39a",steps=20)
                light.ball(face(0,54,10.78),(.86,.67,.86),"86dec4")
                jade.beam(face(0,36,10.65),face(0,30,10.65),.48,"659d85",6)
                copper.slab((x,s*11.96,65),(18,.71,.86),"9b8153")
        # Two megalithic courses and broken ends, with a central sun disk.
        cut_stone(pillars,(0,0,76),(101,23,10.6),"838b81",1.36)
        cut_stone(pillars,(0,.3,82),(110,25,5.2),"a6a18b",1.07)
        for i in range(-3,4):
            cut_stone(pillars,(i*15,.4,85.2),(14.8,22,3.6+u(-1,1.6)),"9e9b85",.95,u(-.04,.04))
        for s in (-1,1):
            cut_stone(pillars,(0,12*s,77.3),(22,5,20),"757f72",1)
            bi(copper,jade,light,s*14.8,77.6,8.48,s)
            for sign in (-1,1):
                def line(x,z):
                    return (x*sign,s*11.9,z)
                for j in range(3):
                    a = 12.2+10.6*j
                    path = [(0,72.8),(0,78.4),(8.6,78.4),(8.6,73.5),(3.4,73.5),(3.4,75.7),(6,75.7)]
                    scroll.rod([line(a+x,z) for x,z in path],.77,"a3a487",5)
                ivy(green,(sign*u(38,48),s*13,86),u(22,38),s,5)
                ivy(green,(sign*u(15,31),s*12.5,85),u(7,21),s,2)
                for _ in range(24):
                    p = V((sign*u(13,54),s*u(3,12),u(85.7,86.8)))
                    w = u(1.7,5.4)
                    pad(green,p,w,pick(["638539","7e963c","536f36"]),.52,n=8)
                    spray(green,p+Z*w*.37,w*.81,pick(["758d32","9ba944","b0bc57"]),12,.58)
        # Fractured shoulder with a persistent, off-centre cap of moss.
        for j in range(11):
            x = -45+u(-7,12)
            y = u(-8,8)
            w = u(2,6)
            boulder(pillars,x,y,85,w,w*.9,w*u(.6,1.05))
            pad(green,(x,y,86+w*.56),w*.84,pick(["51823c","7c983b","a3aa45"]),.53)
        weather(pillars,.49)
        for group in (scroll,copper,jade,light,green):
            group.mesh()

    def mist():
        # Only a little light at the threshold. No opaque interior, rim or floating emblem.
        mat = st.shader("飞岚 · 槛边薄雾",.12,.39,.84,.83)
        tree = mat.node_tree
        link = tree.links.new
        nodes = tree.nodes
        bsdf = nodes.get("Principled BSDF")
        attr = next(n for n in nodes if n.type=="VERTEX_COLOR")
        link(attr.outputs["Alpha"],bsdf.inputs["Alpha"])
        batch = Batch("过门 · 云丝",mat)
        cols, rows = 78,22
        for j in range(rows):
            t = j/(rows-1)
            for i in range(cols):
                x = (i/(cols-1)*2-1)*22
                z = 7+t*35
                batch.pts([(x,0,z)])
                if i and j:
                    k = j*cols+i
                    batch.face((k-cols-1,k-cols,k,k-1),mix("b0f5d5","348785",t*1.6))
        plane = batch.mesh()
        plane.visible_shadow = False
        colors = plane.data.color_attributes["色料"].data
        for lp in plane.data.loops:
            x,y,z = plane.data.vertices[lp.vertex_index].co
            h = (z-7)/35
            wisp = sin(.58*z+x*.16+sin(x*.26+h*9)*.7)
            alpha = (.27+.14*wisp+.13*st.n2(x*.26,z*.33))*clamp((1-h)**2.1)*clamp((z-7)/2)
            width = 21.5
            colors[lp.index].color[3] = alpha*clamp((width-abs(x))*.27)

    def build_stone():
        kind = "stone"
        root = st.group("太古石门")
        rng.seed(18145)
        footing()
        garden()
        ancient_gate()
        mist()
        for ob in root.children:
            assert not ob.data.validate(verbose=True), ob.name
        print("GATE",kind,len(root.children),sum(len(o.data.polygons) for o in root.children),flush=True)
        for i in args.facing:
            deg = (41,-41,-139,139)
            root.rotation_euler.z = radians(deg[i])
            bpy.context.view_layer.update()
            if i==args.facing[0] and not args.proof:
                scene.render.filepath = "//"+kind+"-preview.png"
                for screen in bpy.data.screens:
                    for area in screen.areas:
                        if area.type=="VIEW_3D":
                            sp = area.spaces.active
                            sp.shading.color_type="VERTEX"
                            sp.overlay.show_overlays=False
                            sp.clip_end=5000
                            sp.region_3d.view_perspective="CAMERA"
                bpy.ops.wm.save_as_mainfile(filepath=str(models/(kind+".blend")),compress=True)
            scene.render.filepath = str(out/f"{kind}{i}.png")
            bpy.ops.render.render(write_still=True)
        for ob in list(st.coll.objects):
            bpy.data.objects.remove(ob,do_unlink=True)
        bpy.data.collections.remove(st.coll)
        for mesh in list(bpy.data.meshes):
            if not mesh.users:
                bpy.data.meshes.remove(mesh)

    build_stone()

