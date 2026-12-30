"""Traveler's scholar furniture. Z=0 is the ground, +Y is away from the viewer."""
from studio import *
from collections import defaultdict

@lru_cache(None)
def _matte(col, rough=.82, spec=.15):
    # Guard the shared palette against accidental changes across the atlas.
    m = mat(col,0,rough).copy()
    m.node_tree.nodes.get('Principled BSDF').inputs['Specular IOR Level'].default_value=spec
    return m


@lru_cache(None)
def _woodgrain(a,b):
    m=grain(a,b)
    node=m.node_tree.nodes.get('Principled BSDF')
    node.inputs['Roughness'].default_value=.69
    node.inputs['Specular IOR Level'].default_value=.20
    return m


class _Inlay:
    """Batch painted brushwork and instrument curves by finish."""
    def __init__(self):
        self.data = defaultdict(lambda: ([], []))

    def face(self, points, m):
        v, f = self.data[m]
        n = len(v)
        v.extend(points)
        f.append(tuple(range(n, len(v))))

    def strip(self, a, b, m, close=False):
        v, f = self.data[m]
        n = len(v)
        v.extend(a)
        v.extend(b)
        for i in range(len(a) if close else len(a)-1):
            j = (i+1) % len(a)
            f.append((n+i,n+j,n+len(a)+j,n+len(a)+i))

    def line(self, points, radius, m, steps=6):
        """Round wire swept along the path. A list of radii gives a tapered brushstroke."""
        pts = [Vector(p) for p in points]
        normal = None
        for i, pt in enumerate(pts):
            d = (pts[min(i+1, len(pts)-1)] - pts[max(0,i-1)]).normalized()
            if normal is None:
                normal = Vector((0,0,1)) if abs(d.z)<.94 else Vector((0,1,0))
            side = normal.cross(d).normalized()
            normal = d.cross(side)
            r = radius[i] if isinstance(radius, (list,tuple)) else radius
            section = [tuple(pt+r*(side*cos(t*tau/steps)+normal*sin(t*tau/steps))) for t in range(steps)]
            if i:
                self.strip(prev,section,m,True)
            prev = section

    def finish(self):
        for material, (verts, faces) in self.data.items():
            mesh("琴弦与笔墨",verts,faces,material)


def _oval(g, x,y,z, rx,ry, m, n=18):
    g.face([(x+rx*cos(i*tau/n),y+ry*sin(i*tau/n),z) for i in range(n)],m)


def low_table(w, d, top, *, dark=False):
    """Plain hardwood kang table. Top is the surface carrying the objects."""
    timber=_woodgrain("482927","704533") if dark else _woodgrain("572d22","905435")
    slab=_woodgrain("603530","875039") if dark else _woodgrain("71412d","a46c45")
    thick=1.10 if top<6.1 else 1.25
    h=top-thick
    span=w*.5-1.97
    depth=d*.5-1.39
    for s in (-1,1):
        # Short recessed end frames with widened feet.
        x=s*span
        for t in (-1,1):
            y=t*depth
            box((x,y,h*.5),(2.10,1.72,h),timber,.19)
            box((x+.16*s,y,.38),(2.51,1.98,.76),timber,.16)
        box((x,0,h-.56),(1.67,depth*2,1.35),timber,.14)
        # Rounded shoulders leave a clean, open silhouette under the apron.
        lip=[(-span,h),(-span,h*.29),(-span+1.30,h*.34),
             (-span+2.10,h*.58),(-span+3.11,h*.68),(0,h*.70)]
        lip += [(-x,z) for x,z in lip[-2::-1]]
        n=len(lip)
        vertices=[(x,depth*s+y,z) for y in (-.51,.51) for x,z in lip]
        faces=[tuple(range(n)),tuple(range(n*2-1,n-1,-1))]
        faces.extend((k,n+k,n+(k+1)%n,(k+1)%n) for k in range(n))
        mesh("Recessed apron",vertices,faces,timber,bevel=.13)
    box((0,0,h-.03),(w-.85,d-.69,.55),darkwood,.13)
    box((0,0,top-thick*.5),(w,d,thick),slab,.25)


def qin():
    """Fuxi guqin, thirteen shell markers, seven strings at z=8.5."""
    g=_Inlay()
    before=set(bpy.context.scene.objects)
    low_table(26.2,8.35,5.65, dark=True)
    for x in (-9,9):
        box((x,0,5.96),(1.32,5.35,.65),ebony,.17)
    # Fuxi outline. The neck and waist pinch in independently of the convex crown.
    sections=[(-15.5,2.43),(-15.28,2.81),(-14.16,2.85),(-13.3,2.71),(-12.75,2.43),
              (-12.31,2.40),(-11.8,2.60),(-11.42,2.96),(-10.87,3.05),(2.98,3.56),
              (6.68,3.83),(7.45,3.82),(8.04,3.60),(8.33,3.18),(8.66,2.98),
              (9.41,2.92),(10.3,3.00),(10.76,3.25),(11.25,3.77),(11.74,3.92),
              (14.89,3.98),(15.30,3.77),(15.5,3.30)]
    def crown(u):
        return 8.21-.61*u*u
    colors=[ebony,ebony,darkwood,darkwood,darkwood]
    last=None
    for x,w in sections:
        index=[(.88,6.25),(.98,6.43),(1,6.58),(1,7.14),(.99,7.33),(.968,7.44)]
        pts=[(x,-w*u,z) for u,z in index]
        pts.extend((x,w*i/16,crown(i/16)) for i in range(-15,16))
        pts.extend((x,w*u,z) for u,z in reversed(index))
        if last:
            for n in range(len(pts)):
                k=(n+1)%len(pts)
                j=min(n,len(pts)-2-n)
                m=ebony if j<0 else colors[j] if j<5 else _matte("#351419",.52) if j<7 else _matte("#512523",.52)
                g.face([last[n],pts[n],pts[k],last[k]],m)
        else:
            g.face(pts,ebony)
        last=pts
    g.face(last[::-1],ebony)
    for x,d in ((-14.2,5.57),(12.82,7.68)):
        box((x,0,8.11),(.50,d,.72),ebony,.11)
    for i in range(7):
        y=(i-3)*.57
        g.line([(-15.21,y*.87,7.97),(-14.2,y*.92,8.5),(12.82,y*1.18,8.5),(14.91,y*1.25,8.17)],
               .063-i*.0034,_matte("c6ad80"))
    for p in (1/8,1/6,1/5,1/4,1/3,2/5,1/2,3/5,2/3,3/4,4/5,5/6,7/8):
        x=-14.2+p*27.02
        y=-2.29-p*.27
        w=next(wa+(wb-wa)*(x-xa)/(xb-xa) for (xa,wa),(xb,wb) in zip(sections,sections[1:]) if xa<=x<=xb)
        ball((x,y,crown(y/w)+.03),(.19,.205,.10),_matte("decaae"))
    # Short, muted silk tied at the exposed end.
    for i in (-1,1):
        y=i*1.04
        cyl((14.24,y,5.94),.33,.79,darkwood,.075)
        g.line([(14.24,y,5.58),(14.27,y-.15,4.96),(14.38,y-.22,4.41)],.108,"783729")
        ball((14.38,y-.22,4.42),.29,"713b2e")
        lathe((14.38,y-.22,1.93),[(0,0),(.42,0),(.34,1.35),(.20,2.45)],"833629",16)
    g.finish()
    # Rotate the entire stand about the floor centre without changing prior studio objects.
    from mathutils import Matrix
    bpy.context.view_layer.update()
    for ob in set(bpy.context.scene.objects)-before:
        ob.matrix_world=Matrix.Rotation(radians(6),4,'Z') @ ob.matrix_world


def _bowl(x,y,white):
    profile=[(0,0),(.96,0),(1.13,.12),(1.13,.38),(1.59,.52),(1.96,.78),
             (2.23,1.20),(2.28,1.73),(2.18,2.25),(1.94,2.49),(1.73,2.58),(1.64,2.44),
             (1.84,1.99),(1.71,1.42),(1.18,1.02),(0,.95)]
    lathe((x,y,4.72),profile,darkwood if white else wood)
    cyl((x,y,6.76),1.78,.34,ink,.09)
    stone=porcelain if white else mat("#202437",.12,.24)
    for i in range(5):
        a=i*tau/5
        ball((x+1.08*cos(a),y+1.08*sin(a),7.18+.08*cos(3*a)),(.71,.71,.36),stone,(.22,sin(a)*.36,a))
    ball((x,y,7.43),(.82,.82,.37),stone,(.3,.15,0))


def weiqi():
    g=_Inlay()
    low_table(29.8,22.32,4.72, dark=True)
    box((0,0,4.96),(21.64,21.64,.48),wood,.16)
    box((0,0,5.60),(21.42,21.42,.80),_woodgrain("a36434","c78543"),.14)
    # Playing plane z=6, spacing 2.35 in both axes, centre intersection (0,0).
    rules=_matte("#24170f",.95,.015)
    for i in range(-4,5):
        r=.124 if abs(i)==4 else .089
        v=i*2.35
        edge=r*1.37
        g.face([(-9.5,v-edge,6.006),(9.5,v-edge,6.006),(9.5,v+edge,6.006),(-9.5,v+edge,6.006)],rules)
        g.face([(v-r,-9.5,6.01),(v+r,-9.5,6.01),(v+r,9.5,6.01),(v-r,9.5,6.01)],rules)
    for x,y in [(0,0)]+[(s*4.7,t*4.7) for s in (-1,1) for t in (-1,1)]:
        _oval(g,x,y,6.015,.27,.27,rules)
    for s in (-1,1):
        _bowl(12.75*s,3.55*s,s>0)
    g.finish()


def _scroll_scene(g,phase):
    """Opaque pigment shapes, increasing in value towards the mist and distance."""
    if phase<=0:
        return
    base=8.505
    def pigment(col):
        factor=.87 if col.startswith("f") else .75
        return _matte("".join("%02x"%round(int(col[i:i+2],16)*factor) for i in (0,2,4)),.95,.025)
    def wash(points,col):
        nonlocal base
        base+=.0011
        g.face([(x,y,base) for x,y in points],pigment(col))
    def dab(x,y,r,s,col):
        nonlocal base
        base+=.001
        _oval(g,x,y,base,r,s,pigment(col))
    def stroke(points,r,col):
        nonlocal base
        base+=.001
        a,b=[],[]
        for i,(x,y) in enumerate(points):
            x0,y0=points[max(0,i-1)]
            x1,y1=points[min(len(points)-1,i+1)]
            t=atan2(y1-y0,x1-x0)
            w=r*(1.1-.92*i/(len(points)-1))
            a.append((x+sin(t)*w,y-cos(t)*w,base))
            b.append((x-sin(t)*w,y+cos(t)*w,base))
        g.strip(a,b,pigment(col))
    dab(2.38,3.15,.89,1.10,"cd4c27")
    wash([(-11,.7),(-9.4,1.9),(-8.8,1.5),(-6.6,3.35),(-5.83,2.5),(-4.1,3.98),
          (-3,3.39),(-2.48,2.5),(-1.3,3.58),(.79,1.03),(1.55,1.63),(3,.4),
          (4.88,1.73),(6.1,1.04),(7.3,1.25),(7.4,-1.39),(-10.7,-1.2)],"9cae99")
    wash([(-10,-.5),(-8.4,1.39),(-7,1.69),(-5.4,2.7),(-3.45,1.12),(-2.63,1.9),
          (-.5,.1),(1.6,1.43),(3.3,.74),(4.6,1.48),(5.7,.74),(7.17,-.4),(7,-1.8),
          (-4,-1.4)],"5d928d")
    for x,y,r in ((2,.6,2.98),(4,.36,2.83),(-4.8,2.02,1.73),(-5.4,1.78,2.9),(-1.7,-.67,5.4)):
        dab(x,y,r,.18,"f3e1b4")
    for i in range(0,8,2):
        x=-6.7+((i*11)%9)*.98
        y=-1.55-i*.49
        stroke([(x,y),(x+1.97,y+.085),(x+4.69,y-.04)],.069,"75a995")
    if phase<2:
        return
    # Mineral blues in the valleys, malachite and rice-paper light on the ridges.
    for x,y,w,h in [(-1.6,-1.77,2.5,3.63),(-4.25,-1.82,3.46,5.83),(-7.17,-2.64,3.14,5.13),
                    (4.75,-2.15,2.6,4.26),(6.01,-2.73,1.66,3.07)]:
        def mountain(points,c):
            wash([(x+a*w,y+b*h) for a,b in points],c)
        mountain([(-1,0),(-.73,.23),(-.56,.66),(-.32,.70),(-.25,.86),(-.09,1),
                  (.09,.97),(.21,.90),(.34,.61),(.47,.58),(.65,.26),(.97,.02),(.3,-.04)],"2c5157")
        mountain([(-.98,.02),(-.61,.31),(-.52,.67),(-.32,.7),(-.18,.91),(-.07,1),
                  (.13,.90),(.03,.72),(.10,.53),(-.22,.32),(-.27,.12)],"497b70")
        mountain([(-.83,.10),(-.43,.52),(-.25,.66),(-.09,.92),(-.12,.63),(-.01,.57),
                  (-.38,.30),(-.42,.23)],"81a27a")
        mountain([(.12,.62),(.41,.45),(.55,.24),(.82,.08),(.52,.10),(.17,.26)],"305855")
        for j in range(0,4,2):
            a=x+w*(j*.12-.34)
            stroke([(a,y+.56*h),(a-.21,y+.40*h),(a-.16,y+.31*h),(a-.57,y+.12*h)],.056,"254746")
    for x,y,r in ((-.1,-1.63,3.48),(-1.63,-1.92,2.7),(-6.1,-.76,2.08),(4.03,-1.76,2.7)):
        dab(x,y,r,.16,"f5e5b8")
    if phase<3:
        return
    wash([(-11,-4.9),(-11,-3.37),(-9.11,-2.82),(-7.42,-3.01),(-6.83,-4.02),
          (-4.84,-4.93),(-3.26,-5.17),(-7.48,-5.42)],"205148")
    wash([(1.15,-4.28),(3.91,-3.12),(6.4,-2.81),(7.52,-3.69),(7.33,-5.16),(4.21,-4.81)],"317664")
    for x,y,h in [(-9.87,-4.16,4.95),(-8.52,-3.73,3.11),(-6.96,-4.18,2.67),(5.82,-3.51,2.98),
                  (6.88,-3.94,3.71),(2.65,-4.45,2.18)]:
        stroke([(x,y),(x+.2,y+h*.36),(x-.05,y+h*.65),(x+.19,y+h)],.145,"1b3031")
        for j in range(4):
            width=.16+h*(.187-.025*j)
            a=x+(.16 if j%2==1 else -.14)
            b=y+(.38+.19*j)*h
            dab(a,b,width,.076*h,"133636")
            dab(a-.28*width,b+.13,width*.55,.046*h,"317554")
    for x in (3.67,4.28,4.94):
        stroke([(x,-3.77),(x,-2.18)],.115,"ab321d")
    wash([(2.96,-2.11),(3.58,-2.08),(4.27,-1.27),(4.92,-2.01),(5.63,-2.04),
          (5.34,-2.49),(3.39,-2.53)],"1e3437")
    for x,y in ((.62,2.49),(-.54,2.96),(1.03,1.76)):
        stroke([(x-.39,y+.17),(x,y),(x+.39,y+.32)],.081,"152f36")
    # Handwritten two-character signature 山水 and vermilion seal.
    for p in [[(6.8,4.78),(6.83,3.57)],[(6.32,4.42),(6.31,3.57),(7.24,3.63),(7.29,4.49)],
              [(6.82,3.31),(6.80,2.07),(6.53,2.17)],[(6.08,2.89),(6.58,2.90),(6.12,2.14)],
              [(7.33,3.11),(6.94,2.77),(7.44,2.12)]]:
        stroke(p,.103,"1f2b32")
    wash([(6.28,1.62),(7.27,1.62),(7.27,.65),(6.28,.65)],"bc3024")
    stroke([(6.48,1.39),(7.06,1.39),(7.04,1.04),(6.64,1.04),(6.65,.83)],.07,"ffe6a6")


def brush():
    """Tip at origin, +X towards the loop."""
    h=(0,pi/2,0)
    for seg,col in [
        ([(0,0),(.094,.23),(.26,.66),(.38,1.04)],ink),
        ([(.38,1.04),(.43,1.31),(.39,1.78),(.30,2.18)],"#d5c6ab")]:
        lathe((0,0,0),seg,col).rotation_euler=h
    cyl((2.52,0,0),.41,.93,ebony,.05,h)
    cyl((5.05,0,0),.32,4.19,"#a7642d",.04,h)
    cyl((7.41,0,0),.38,.69,darkwood,.04,h)
    ring((7.94,0,0),.27,.076,"733630",(pi/2,0,0))


def painting(phase=3):
    """Ink wash and xuan paper at z=8.5, centred on (-1.77,-.31)."""
    g=_Inlay()
    low_table(29,15,8.36)
    silk=_matte("#3c615a")
    box((-1.77,-.31,8.4),(21.71,13.49,.08),silk,.03)
    for sign in (-1,1):
        x=-1.77+sign*10.55
        cyl((x,-.31,9.20),.76,13.56,paper,.084,(pi/2,0,0))
        for t in (-1,1):
            y0=-.31+t*6.58
            cyl((x,y0,9.20),.802,.59,silk,.044,(pi/2,0,0))
            cyl((x,y0+t*.67,9.20),.50,1.04,darkwood,.08,(pi/2,0,0))
    box((-1.77,-.31,8.47),(19.82,11.76,.06),_matte("#dcc39f"),.019)
    _scroll_scene(g,phase)
    x,y=11.68,-3.16
    box((x,y,8.79),(3.76,5.65,.86),ebony,.39)
    box((x,y,9.12),(3.47,5.40,.27),_matte("#493940"),.11)
    ball((x,y+.47,9.25),(1.41,1.69,.12),_matte("#070813",.39,.04))
    box((x+.28,y-1.56,9.5),(2.60,.67,.51),ink,.095,(0,0,.23))
    box((-13.38,-3.10,8.96),(1.45,1.49,1.21),"8b3927",.17,(0,0,.23))
    # One spare bamboo brush on a stone rest.
    box((x,2.14,8.66),(3.78,1.18,.68),silk,.25)
    for d in (-1,1):
        ball((x+.86*d,2.16,9.05),(.51,.49,.64),silk)
    rod((x,1.21,9.38),(x+.32,6.54,8.57),.235,wood)
    g.line([(x,1.21,9.38),(x,.61,9.48),(x-.06,-.45,9.60)],[.204,.28,.024],ink,12)
    g.finish()
