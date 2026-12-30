"""Low table settings for seated travellers. +Y is away from the viewer."""
from studio import *
from scholar import low_table, _woodgrain
from mathutils import Matrix


def _scaled(create, pos, scale):
    """Compact vessels keep the far side of each low table visible."""
    existing=set(bpy.context.scene.objects)
    create(0,0,0)
    bpy.context.view_layer.update()
    place=Matrix.Translation(pos) @ Matrix.Scale(scale,4)
    for ob in set(bpy.context.scene.objects)-existing:
        ob.matrix_world=place @ ob.matrix_world


def _sweep(points, radii, m, n=12, cap=True):
    """Tapered clay handles, stems and bent bamboo. Transport the cross section."""
    path = [Vector(p) for p in points]
    verts, faces = [], []
    for j, pos in enumerate(path):
        tangent = (path[min(j+1, len(path)-1)] - path[max(0, j-1)]).normalized()
        if not j:
            u = tangent.orthogonal().normalized()
        else:
            u = (u - tangent*u.dot(tangent)).normalized()
        v = tangent.cross(u)
        for i in range(n):
            angle = tau*i/n
            verts.append(tuple(pos + radii[j]*(cos(angle)*u + sin(angle)*v)))
            if j:
                a, b = j*n+i, j*n+(i+1)%n
                faces.append((a-n, b-n, b, a))
    if cap:
        faces.extend([tuple(reversed(range(n))), tuple(range(len(verts)-n, len(verts)))])
    return mesh("Hand formed", verts, faces, m, smooth=True)


def _curve(ctrl, r1, r2, m, count=20):
    a,b,c,d = map(Vector,ctrl)
    pts, radii = [], []
    for i in range(count+1):
        t=i/count
        s=1-t
        pts.append(a*s**3 + b*(3*t*s*s) + c*(3*s*t*t) + d*t**3)
        radii.append(r1*s+r2*t)
    return _sweep(pts,radii,m)


def _leaf(p, angle, length, m):
    # Keel down the middle, gently drooping tip.
    x,y,z=p
    verts,faces=[],[]
    for i in range(13):
        t=i/12
        for j in (-1,0,1):
            w=.24*j*sin(pi*t)**.8
            verts.append((x+length*(t*cos(angle)-w*sin(angle)),
                          y+length*(t*sin(angle)+w*cos(angle)),
                          z+length*(.30*sin(2.2*t)-.32*abs(w)-.14*t*t)))
        if i:
            for j in range(2):
                k=3*i+j
                faces.append((k-3,k,k+1,k-2))
    mesh("Leaf",verts,faces,m,smooth=True)


def _tea_cup(x,y,z,s=1):
    glazed=mat("84b9a4",.02,.40)
    celadon=mat("2e675d",.04,.36)
    def vessel(prof,m):
        lathe((x,y,z),[(s*r,s*h) for r,h in prof],m)
    vessel([(0,0),(1.06,0),(1.10,.23),(1,.39)],celadon)
    vessel([(.92,.28),(1.13,.39),(1.42,.64),(1.65,.98),(1.86,1.51),(2.08,2.26),
            (2.11,2.37),(2.01,2.42),(1.91,2.28),(1.65,1.54),(1.3,1.03),(.8,.76),(0,.76)],glazed)
    ring((x,y,z+2.37*s),2.07*s,.104*s,celadon)
    cyl((x,y,z+2.03*s),1.84*s,.05*s,mat("98601c",.08,.20))


def _wine_cup(x,y,z,s=1):
    cobalt=mat("284972",.07,.35)
    def vessel(prof,m):
        lathe((x,y,z),[(s*r,s*h) for r,h in prof],m)
    vessel([(0,0),(1.27,0),(1.27,.16),(.85,.33),(.53,.64),(.49,1.10),(.7,1.39)],porcelain)
    vessel([(.5,1.21),(.91,1.39),(1.29,1.56),(1.62,1.93),(1.84,2.42),(1.99,3.03),
            (2.06,3.20),(1.90,3.23),(1.63,2.47),(1.33,2.07),(.82,1.73),(0,1.62)],porcelain)
    ring((x,y,z+.14*s),1.26*s,.095*s,cobalt)
    ring((x,y,z+2.76*s),1.93*s,.149*s,cobalt)
    cyl((x,y,z+2.89*s),1.8*s,.055*s,mat("8e4431",.07,.23))


def cup():
    _tea_cup(0,0,0)


def goblet():
    _wine_cup(0,0,0)


def _bun(x,y,z,s=1,twist=0):
    # Shape the dough as ten overlapping pleats twisting into a pinched opening.
    n=100
    verts,faces=[],[]
    profile=[(.02,0,0),(1.01,.01,.01),(1.51,.19,.02),(1.85,.54,.04),(2.04,1.02,.08),
             (2.03,1.53,.13),(1.89,2,.2),(1.61,2.48,.22),(1.23,2.89,.22),(.99,3.09,.27),
             (.76,3.32,.23),(.49,3.35,.12),(.30,3.08,.04),(.01,2.92,0)]
    for j,(r,h,gather) in enumerate(profile):
        for i in range(n):
            a=tau*i/n
            crease=((1+cos(a*10))*.5)**2.5
            rho=s*(r+gather*(.38-1.38*crease))
            phi=a+twist+.088*j
            verts.append((x+rho*cos(phi),y+rho*sin(phi),z+s*(h-.65*gather*crease)))
            if j:
                a0, a1 = n*j+i, n*j+(i+1)%n
                faces.append((a0-n,a1-n,a1,a0))
    mesh("Folded steamed dough",verts,faces,mat("fde4ba",0,.77),smooth=True)
    ball((x,y,z+3.10*s),(.35*s,.35*s,.10*s),"b97336")


def bun():
    _bun(0,0,0)


def _pot(x,y,z):
    clay=mat("8d432f",.02,.57)
    warm=mat("a65736",.05,.44)
    def p(u,v,h):
        return (x+u,y+v,z+h)
    lathe(p(0,0,0),[(0,0),(2.45,0),(2.61,.28),(2.55,.56),(3.38,.97),(3.97,1.59),
          (4.27,2.41),(4.30,3.08),(4.14,3.76),(3.80,4.48),(3.29,4.99),(2.5,5.46),
          (2.4,5.7),(2.53,5.95),(0,5.95)],clay)
    lathe(p(0,0,5.91),[(0,0),(2.75,0),(2.77,.24),(2.48,.36),(1.79,.77),(.83,1.06),(0,1.06)],warm)
    ball(p(0,0,7.37),(.78,.78,.69),clay)
    _curve([p(3.46,0,4.51),p(7.56,0,7.51),p(8.65,0,.92),p(3.67,0,1.57)],.48,.52,clay)
    _curve([p(-3.41,0,2.83),p(-6.33,0,3.03),p(-5.27,0,5.96),p(-8.38,0,6.40)],1.10,.53,clay)
    end=p(-8.38,0,6.40)
    rot=(0,-1.43,0)
    ring(end,.52,.10,warm,rot)
    cyl(end,.44,.035,"381c16",rot=rot)

def tea():
    low_table(26.6,17.0,5.5)
    _scaled(_pot,(-1.33,2.31,5.50),.87)
    # Each traveller picks up a separate cup when the toast begins.
    # Glazed caddy with a plain wood lid and bamboo measure.
    x,y,z=8.22,3.47,5.5
    lathe((x,y,z),[(0,0),(1.48,0),(1.79,.34),(1.95,1.05),(1.95,2.92),(1.84,3.23),
         (1.55,3.49),(1.55,3.93),(0,3.93)],mat("31544d",.05,.39),16)
    cyl((x,y,z+3.90),1.77,.5,wood,.14)
    ball((-10.21,3.53,5.80),(.8,1.75,.32),"bd8342",(0,0,-.31))
    ball((-10.21,3.53,6.04),(.58,1.37,.12),"794922",(0,0,-.31))
    rod((-10.46,2.68,5.77),(-11.74,-1.27,5.77),.24,"c08b4e")


def _porcelain_ewer(x,y,z):
    # Slender willow neck with a raised spout.
    blue=mat("294c72",.05,.40)
    def p(u,v,h):return (x+u,y+v,z+h)
    lathe(p(0,0,0),[(0,0),(1.83,0),(1.89,.29),(1.72,.46),(2.28,.72),(2.92,1.36),
          (3.28,2.38),(3.41,3.41),(3.32,4.27),(2.91,5.18),(2.41,5.79),
          (1.62,6.48),(1.18,7.24),(.95,8.02),(.98,8.87),(1.14,9.34),(1.46,9.69),(0,9.71)],porcelain)
    for h,r,w in [(1.07,2.70,.16),(5.54,2.69,.19),(9.52,1.31,.14)]:
        ring(p(0,0,h),r,w,blue)
    lathe(p(0,0,9.68),[(0,0),(1.55,0),(1.46,.27),(.97,.56),(.55,.65),(0,.67)],porcelain)
    ball(p(0,0,10.57),(.46,.46,.46),blue)
    _curve([p(-2.75,0,3.24),p(-5.71,0,3.99),p(-5.05,0,8.23),p(-7,0,8.72)],.99,.43,porcelain)
    ring(p(-7,0,8.73),.43,.09,blue,(0,-1.32,0))
    cyl(p(-7,0,8.73),.35,.03,"1c2e42",rot=(0,-1.32,0))
    _curve([p(.97,0,8.57),p(5.52,0,10.73),p(7.08,0,3.52),p(3.19,0,2.88)],.35,.51,porcelain)
    # One painted lotus. The large petals read clearly at map scale.
    for i in range(5):
        a=tau*i/5
        ball(p(.79*sin(a),-3.31,3.46+.79*cos(a)),(.40,.14,.71),blue,(0,a,0))


def _dish(x,y,z,r,m):
    lathe((x,y,z),[(0,0),(.54*r,0),(.58*r,.22),(.77*r,.35),(.97*r,.88),(r,1),
         (.97*r,1.09),(.87*r,.96),(.73*r,.71),(.54*r,.54),(0,.54)],m)


def wine():
    woodtop=_woodgrain("56291f","8a4832")
    for i in range(4):
        a=pi*.25+i*pi*.5
        def p(r,h):return (r*cos(a),r*.78*sin(a),h)
        _curve([p(10.12,4.12),p(12.83,3.25),p(10.45,1.75),p(11.23,.62)],1.49,.96,darkwood)
        ball(p(11.34,.57),(1.57,1.16,.56),woodtop,(0,0,a))
    cyl((0,0,3.79),11.54,1.47,darkwood,.22).scale.y=.78
    cyl((0,0,4.94),12.95,1.12,woodtop,.25).scale.y=.78
    _scaled(_porcelain_ewer,(-3.36,2.34,5.5),.86)
    _dish(5.58,2.23,5.5,3.46,mat("628c7c",0,.42))
    for a,b,h,tone in [(-1.10,-.89,0,"99351d"),(.98,-.86,0,"ce8b2f"),
                        (.14,1.13,0,"9b9c39"),(-.27,0,1.46,"a24229")]:
        ball((5.58+a,2.23+b,7.10+h),(1.13,1.10,1.03),tone)
    _leaf((5.25,2.26,9.37),.2,1.96,"547238")


def _basket(x,y,z):
    """Shallow bamboo basket with a bent handle."""
    straw=mat("cf9452",0,.65)
    honey=mat("ab7132",0,.68)
    bark=mat("714226",0,.66)
    lathe((x,y,z),[(0,.02),(4.03,.03),(5.1,4.91),(4.57,4.63),(3.69,.39),(0,.39)],honey,24).scale.y=.76
    for h,r,th,m in [(.29,4.17,.19,bark),(2.38,4.60,.23,straw),(4.95,5.07,.27,straw)]:
        ring((x,y,z+h),r,th,m).scale.y=.76
    for i in range(16):
        a=tau*i/16
        rod((x+4*cos(a),y+3.04*sin(a),z+.36),(x+5.04*cos(a),y+3.83*sin(a),z+4.77),.15,honey)
    def bent(t):
        return Vector((x+5.11*cos(t),y+.47*sin(t),z+3.88+7.42*sin(t)))
    tube([bent(pi*t/32) for t in range(33)],.40,honey)
    tube([bent(pi/2+i*.063) for i in range(-5,6)],.54,bark)
    ball((x,y,z+4.16),(4.62,3.33,1.62),mat("985046",0,.82))
    ball((x+.94,y+.76,z+4.85),(3.24,1.87,1.44),mat("ad6550",0,.82),(0,-.21,.21))


def _cake(x,y,z,body,center):
    # Petal-moulded bean cakes, raised seal at the centre.
    n=60
    verts,faces=[],[]
    for j,(r,h,lobe) in enumerate([(0,0,0),(1.18,0,.11),(1.30,.16,.16),(1.32,1.04,.16),
                                     (1.20,1.3,.16),(.82,1.34,.10),(.48,1.12,.04),(0,1.12,0)]):
        for i in range(n):
            a=tau*i/n
            rho=r+lobe*cos(a*6)
            verts.append((x+rho*cos(a),y+rho*sin(a),z+h))
            if j:
                k=j*n+i
                b=j*n+(i+1)%n
                faces.append((k-n,b-n,b,k))
    mesh("Flower cake",verts,faces,body,smooth=True)
    ball((x,y,z+1.32),(.48,.48,.20),center)


@lru_cache(None)
def _peach_skin():
    m=mat("e64f40",0,.63)
    tree=m.node_tree
    tc=tree.nodes.new("ShaderNodeTexCoord")
    axes=tree.nodes.new("ShaderNodeSeparateXYZ")
    color=tree.nodes.new("ShaderNodeValToRGB")
    for entry,k,t in zip(color.color_ramp.elements,("e4aa69","c04f44"),(.27,.88)):
        entry.position=t
        entry.color=mat(k).diffuse_color
    tree.links.new(tc.outputs['Generated'],axes.inputs['Vector'])
    tree.links.new(axes.outputs['Z'],color.inputs['Fac'])
    tree.links.new(color.outputs['Color'],tree.nodes.get("Principled BSDF").inputs['Base Color'])
    return m


def _peach(x,y,z,s,angle):
    # A round peach narrows into a blushed point with a shallow natural cleft.
    profile=[(.02,0),(.75,.12),(1.14,.37),(1.49,.84),(1.54,1.49),(1.46,1.99),
             (1.21,2.41),(.75,2.80),(.40,3.01),(.125,3.24),(.03,3.32)]
    n=48
    verts,faces=[],[]
    for j,(r,h) in enumerate(profile):
        for i in range(n):
            a=i*tau/n
            rho=s*r*(1-.114*max(0,cos(a+1.45-.22*sin(h*1.13)))**30)
            verts.append((x+rho*cos(a)+.14*s*(h/3.32)**2,y+rho*sin(a),z+h*s))
            if j:
                k=j*n+i
                q=j*n+(i+1)%n
                faces.append((k-n,q-n,q,k))
    mesh("Blushing peach",verts,faces,_peach_skin(),smooth=True)
    _leaf((x+.10,y,z+2.69*s),angle,2.29*s,"428239")
    _leaf((x+.08,y+.05,z+2.64*s),angle+.87,1.86*s,"7c9d27")


def picnic():
    low_table(31.5,20.7,5.31)
    # Recessed woven mat on the table. Keep the front edge free for seated hands.
    box((0,0,5.405),(29.69,19,.19),mat("ae8651",0,.77),.094)
    for s in (-1,1):
        box((s*13.94,0,5.51),(.77,18.98,.08),mat("495f52",0,.81),.04)
    _scaled(_basket,(-6.88,4.30,5.5),.76)
    dish=mat("496c61",0,.42)
    _dish(-7.67,-3.96,5.5,4.54,dish)
    for x,y,t in [(-9.39,-4.68,-.18),(-5.95,-4.82,.21),(-7.56,-1.99,-.34)]:
        _bun(x,y,6.20,.81,t)
    _dish(2.10,-4.41,5.5,3.97,mat("dac9a6",0,.5))
    for x,y,c,d in [(.70,-4.92,"cd9a56","924024"),(3.57,-5,"d69479","b85131"),
                    (2.02,-2.52,"8b9857","ded4a2")]:
        _cake(x,y,6.21,c,d)
    _dish(7.51,3.36,5.5,4.14,dish)
    _peach(6.09,2.29,6.20,1.00,2.78)
    _peach(9.23,2.80,6.20,.96,.28)
    _peach(7.53,4.97,6.20,1.03,1.24)

def rush():
    # Plain, low rush mat. A muted edge picks out the woven binding.
    straw=mat("b7a071",0,.98)
    band=mat("786444",0,.96)
    lathe((0,0,0),[(0,0),(9.92,0),(10.28,.16),(10.38,.55),(10.18,.81),(9.7,.95),(0,.97)],straw,40)
    ring((0,0,.61),10.2,.21,band)
    for r in (7.9,8.8,9.6):
        ring((0,0,.96),r,.105,mat("9f895c",0,.94))
