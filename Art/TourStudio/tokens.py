"""Original travelling curios. Local front -Y, up Z."""
from studio import *
from contextlib import contextmanager
from mathutils import Matrix
from random import Random


@contextmanager
def _pose(x, y=0, z=0, offset=(0, 0, 0), scale=1):
    before = set(bpy.context.scene.objects)
    yield
    turn = Matrix.Translation(offset) @ Matrix.Scale(scale,4)
    for axis, angle in zip("ZYX", (z, y, x)):
        turn @= Matrix.Rotation(radians(angle), 4, axis)
    bpy.context.view_layer.update()
    for obj in bpy.context.scene.objects:
        if obj not in before:
            obj.matrix_world = turn @ obj.matrix_world


def _finish(name, colours, scale, rough, coat=0, silk=0, bump=0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    tree = m.node_tree
    bs = tree.nodes.get('Principled BSDF')
    bs.inputs['Roughness'].default_value = rough
    bs.inputs['Coat Weight'].default_value = coat
    bs.inputs['Coat Roughness'].default_value = .19
    bs.inputs['Sheen Weight'].default_value = silk
    if silk:
        bs.inputs['Sheen Tint'].default_value = mat(colours[-1]).diffuse_color
        bs.inputs['Anisotropic'].default_value = .35
    tex = tree.nodes.new('ShaderNodeTexNoise')
    tex.inputs['Scale'].default_value = scale
    tex.inputs['Detail'].default_value = 4.1
    tex.inputs['Distortion'].default_value = .84
    ramp = tree.nodes.new('ShaderNodeValToRGB')
    ramp.color_ramp.interpolation = 'EASE'
    for i, colour in enumerate(colours):
        k = .23 + .54*i/(len(colours)-1)
        e = ramp.color_ramp.elements[i] if i < 2 else ramp.color_ramp.elements.new(k)
        e.position = k
        e.color = mat(colour).diffuse_color
    tree.links.new(tex.outputs['Fac'], ramp.inputs[0])
    tree.links.new(ramp.outputs[0], bs.inputs['Base Color'])
    if bump:
        grain = tree.nodes.new('ShaderNodeTexNoise')
        grain.inputs['Scale'].default_value = 95
        grain.inputs['Detail'].default_value = 2
        relief = tree.nodes.new('ShaderNodeBump')
        relief.inputs['Strength'].default_value = bump
        relief.inputs['Distance'].default_value = .055
        tree.links.new(grain.outputs['Fac'], relief.inputs['Height'])
        tree.links.new(relief.outputs[0], bs.inputs['Normal'])
    return m


def _path(points, n=8):
    """Catmull-Rom embroidery and cord paths through the supplied knots."""
    v = list(map(Vector, points))
    v = [v[0]] + v + [v[-1]]
    out = []
    for a,b,c,d in zip(v, v[1:], v[2:], v[3:]):
        for j in range(n):
            t = j/n
            out.append(tuple(b + .5*t*((c-a) + t*((2*a-5*b+4*c-d) + t*(3*b-3*c+d-a)))))
    return out + [tuple(v[-1])]


def _thread(points, width, m):
    return tube(_path(points), width, m)


def _grid(name, fn, rows, cols, material, closed=False):
    stride = cols if closed else cols+1
    vertices = [fn(i/rows, j/cols) for i in range(rows+1) for j in range(stride)]
    faces = []
    for i in range(rows):
        for j in range(cols):
            a, b = i*stride+j, i*stride+(j+1)%stride
            faces.append((a,b,b+stride,a+stride))
    return mesh(name, vertices, faces, material, True)


def _leaf(point, a, b, half, curve, m):
    dx,dz = b[0]-a[0],b[1]-a[1]
    length = hypot(dx,dz)
    def pos(t, v):
        sway = curve*4*t*(1-t) + half*(2*v-1)*sin(pi*t)**.82*(1.32-.75*t)
        return point(a[0]+dx*t-dz*sway/length, a[1]+dz*t+dx*sway/length)
    _grid('brush stroke',pos,13,2,m)


_face = (pi/2,0,0)
_light = mat('ffd77f',.62,.26)
_threadgold = mat('ffc659',.47,.34,.06)
_shadegold = mat('a66023',.66,.35)
_russet = mat('9e1c16',.08,.33)
_cord = mat('df321f',.035,.38)
_darkjade = mat('074440',.18,.36)


def _fringe(x,y,z,length,r,colour,lean=.27):
    """A wrapped tassel head and independently swept silk strands."""
    ball((x,y,z+.16*r),(.8*r,.8*r,.9*r),colour)
    lathe((x,y,z),[(.32*r,.86*r),(.75*r,.58*r),(.91*r,.01*r),(.77*r,-.43*r),
                   (.96*r,-.81*r),(.23*r,-.87*r)],gold)
    ring((x,y,z-.55*r),.83*r,.12*r,_light)
    for j in range(31):
        angle = j*2.4
        rr = r*(.35+.65*sqrt((j+1)/31))
        dx,dy = cos(angle)*rr,sin(angle)*rr
        end = length*(.98+.028*sin(j*6.73))
        _thread([(x+dx*.55,y+dy*.55,z-.72*r),
                 (x+dx+.15*lean,y+dy,z-.4*length),
                 (x+dx*1.15+.64*lean,y+dy,z-.74*length),
                 (x+dx*1.32+lean,y+dy*1.25,z-end)],r*.204,colour if j%7 else _threadgold)


def scroll():
    # Ink follows the same softly curling sheet as the gilded borders.
    vellum = _finish('mulberry paper',('dfba7d','ffe4aa','fff1d2'),8,.69,bump=.12)
    silk = _finish('mounting silk',('103237','21514c','529480'),14,.52,silk=.21)
    pine = mat('152c27',0,.77)
    wash = mat('536957',0,.88)
    def page(x,z):
        return .09*cos(1.2*x) + .045*z*sin(1.4*x) - .29*(abs(x)/4.81)**12
    def draw(x,z):
        return x,page(x,z)-.05,z
    def rule(x1,z1,x2,z2,r,m):
        tube([draw(x1+(x2-x1)*i/50,z1+(z2-z1)*i/50) for i in range(51)],r,m)
    with _pose(-18,-7,-11):
        for lo,hi,m in ((-4.84,-4.07,silk),(-4.07,4.07,vellum),(4.07,4.84,silk)):
            def sheet(v,u):
                x,z = lo+(hi-lo)*u,6.04*v-3.02
                return (x,page(x,z),z)
            o = _grid('handscroll',sheet,8,96,m)
            o.modifiers.new('paper edge','SOLIDIFY').thickness=.055
        for sign in (-1,1):
            x = 4.83*sign
            cyl((x,-.18,0),.48,6.2,darkwood,.04)
            cyl((x,-.18,0),.51,5.84,silk,.035)
            rule(4.09*sign,-3,4.09*sign,3,.048,gold)
            rule(3.91*sign,-2.86,3.91*sign,2.86,.018,brass)
            rule(-3.92,sign*2.85,3.92,sign*2.85,.018,brass)
            for end in (-1,1):
                ring((x,-.18,2.73*end),.509,.042,_light)
                cyl((x,-.18,3.06*end),.54,.27,gold,.05)
                cyl((x,-.18,3.32*end),.36,.39,wood,.04)
                cyl((x,-.18,3.55*end),.48,.22,gold,.06)
                ball((x,-.18,3.65*end),(.29,.29,.14),jade)
            for i in range(8):
                z=-2.36+i*.67
                tube([(x,-.698,z+.25),(x+.25,-.64,z),(x,-.698,z-.25),
                      (x-.25,-.64,z)],.025,brass,True)
        for level,ridge in enumerate(((-1.4,-1.1,-1.5,-.85,-1,-.28,.07,-.51,-.7,-.32,-1.1),
                                       (-1.8,-1.4,-1.7,-1.8,-1.38,-1.63,-1.2,-1.55,-1.7,-1.3,-1.55))):
            def hills(v,u):
                f=u*(len(ridge)-1)
                k=min(len(ridge)-2,int(f))
                h=ridge[k]+(ridge[k+1]-ridge[k])*(f-k)+.08*sin(u*67)+.03*sin(u*142)
                x,z=7.55*u-3.775,-2.72+v*(h+2.72)
                return x,page(x,z)-.012*(level+1),z
            _grid('distant peaks',hills,2,176,('d3c497','b4b293')[level])
        for s,dx,lean in ((wash,-3.1,.14),(pine,-2.08,.37)):
            for j in range(4):
                z=-2.65+j*1.34
                a=dx+(z+2.6)*lean
                rule(a,z,a+1.29*lean,z+1.29,.085 if s==pine else .05,s)
                rule(a-.12,z+.06,a+.14,z+.03,.063,s)
        for stem,leaves,m in [
            ([(-1.58,-1.24),(-.74,-.6),(.62,-.14),(1.64,.38)],
             [((-.76,-.59),(-.28,-1.99)),((-.41,-.51),(.63,-1.54)),((.26,-.24),(.67,1.09)),
              ((.67,-.11),(1.66,-1.13)),((.84,-.04),(2.37,-.44)),((1.28,.19),(2.37,1.01))],pine),
            ([(-1.13,.05),(-1.75,.53),(-2.6,.71),(-3.44,1.31)],
             [((-1.71,.48),(-1.91,1.56)),((-1.98,.62),(-2.7,-.32)),((-2.56,.71),(-3.51,.08))],wash),
            ([(-.57,1.39),(.1,1.65),(1.16,1.88),(1.65,2.29)],
             [((0,1.61),(.38,2.55)),((.34,1.72),(1.02,.67)),((.62,1.76),(1.77,1.08)),
              ((1.18,1.9),(2.31,1.73)),((1.31,2.02),(2.03,2.66))],pine)]:
            _thread([draw(*p) for p in stem],.046,m)
            for i,(a,b) in enumerate(leaves):
                _leaf(draw,a,b,.13+.027*(i%3),.14 if i%2 else -.15,m)
        # Calligraphic marks and negative-space cinnabar seal.
        for i in range(4):
            z=2.38-.52*i
            rule(3.17,z,3.51,z+.07,.039,ink)
            rule(3.33,z+.15,3.23+.09*(i%2),z-.26,.054,ink)
            rule(3.18,z-.16,3.52,z-.26,.037,ink)
        x,z=3.28,-1.99
        box(draw(x,z),(.82,.032,.83),red,.012)
        for i in range(3):
            tube([(x-.27+.26*i,page(x,z)-.085,z+.26),
                  (x-.27+.26*i,page(x,z)-.085,z-.21),
                  (x-.15+.26*i,page(x,z)-.085,z-.21)],.028,paper)


def _bow(x,y,z,scale,m,edge):
    # Two folded loops, each ribbon with a pair of woven selvedges.
    for side in (-1,1):
        def pos(t,v):
            u=t*tau
            spread=(v-.5)*(.42+.54*sin(t*pi))
            return (x+side*scale*(1.24-1.23*cos(u)-spread*.2),
                    y+scale*(.31*sin(u)+spread+.34*sin(pi*t)**2),
                    z+scale*(.55-.54*cos(u)+.64*sin(u)+spread*.34))
        strip=_grid('folded brocade',pos,60,6,m)
        strip.modifiers.new('silk thickness','SOLIDIFY').thickness=.07
        for v in (.07,.93):
            tube([pos(j/64,v) for j in range(65)],.036*scale,edge)
    ball((x,y,z+.12*scale),(.62*scale,.61*scale,.62*scale),m)
    for a in (-.22,.22):
        ring((x+a*scale,y,z+.12*scale),.586*scale,.047*scale,edge,(0,pi/2,0))


def gift():
    dye = _finish('vermilion brocade',('7b071b','bb1420','f64d35'),4.5,.44,silk=.29,bump=.25)
    fold = _finish('silk knot',('ad1016','e72b1c','ff6942'),5,.39,silk=.29,bump=.21)
    with _pose(-2,0,-16,(0,0,-.35)):
        # Soft superellipsoid corners, folds pulling up to the gathered knot.
        def bend(t):
            return copysign(abs(t)**.43,t)
        def cloth(v,u):
            a=tau*u
            p=pi*(v-.5)
            edge=cos(p)**.48*(1-.25*max(v-.53,0))
            pull=1+sin(16*a+v*2)*.043*(.2+v)+.026*cos(8*a)
            return (4.38*edge*pull*bend(cos(a)),3.14*edge*pull*bend(sin(a)),
                    -1.06+2.47*bend(sin(p))+.37*(1-edge)*v)
        _grid('wrapped parcel',cloth,70,144,dye,True)
        # Each sash tapers as the ends gather together.
        for s in (-1,1):
            for d in (-1,1):
                def sash(t,v):
                    spread=(v-.5)*(2.26-.97*t)
                    a=t*pi/2
                    return (s*(2.78*(1-t)+spread+.19*sin(pi*t)),
                            d*(3.26*cos(a)**.79 + .21*sin(t*pi) + .12*cos(spread*2)),
                            -.24+2.2*sin(a)**.92 + .05*sin(10*t))
                _grid('silk gathered over lid',sash,36,16,fold)
                for u in (.08,.92):
                    tube([sash(i/44,u) for i in range(45)],.047,_threadgold)
        for s in (-1,1):
            _thread([(s*3.84,-2.23,-2.48),(s*3.15,-2.97,-1.88),
                     (s*2.12,-3.26,-1.02),(s*.67,-3.24,-.38),(0,-3.3,-.24)],.12,fold)
            for angle in (-1,1):
                _thread([(s*.23,-3.42,-.17),(s*1.14,-3.35,-.22+.42*angle),
                         (s*1.6,-3.36,-.18),(s*1.28,-3.4,-.18-.24*angle),
                         (s*.59,-3.5,-.14)],.082,_threadgold)
        _bow(0,-.06,1.91,1.25,fold,_threadgold)
        # Ruyi clasp with a flower-shaped gilt backing.
        for j in range(6):
            a=tau*j/6
            ball((.52*sin(a),-3.42,-.23+.52*cos(a)),(.28,.16,.34),gold,(0,a,0))
        ring((0,-3.59,-.24),.51,.126,_light,_face)
        ball((0,-3.59,-.24),(.386,.23,.386),jade)
        for x in (-2.37,2.37):
            for j in (-1,0,1):
                ball((x+.24*j,-3.26,-2.06+.25*abs(j)),(.14,.069,.25),
                     _threadgold,(0,.49*j,0))


def pill():
    glaze = _finish('ice crackle celadon',('14655f','66c4aa','e6ffde'),3.2,.21,coat=.52,bump=.045)
    cap = _finish('cinnabar lacquer',('841322','da2d15','f76738'),5,.34,coat=.46)
    with _pose(-10,-9,4,(-.28,0,0)):
        lathe((0,0,0),[(.01,-4.6),(1.25,-4.6),(1.47,-4.46),(1.55,-4.34),
                       (2.06,-4.07),(2.46,-3.7),(2.79,-3.18),(2.97,-2.64),
                       (3.04,-2.12),(3.02,-1.64),(2.92,-1.03),(2.68,-.56),
                       (2.3,-.16),(1.59,.32),(1.32,.57),(1.27,.77),
                       (1.38,.98),(1.88,1.39),(2,1.72),(2.02,2.07),(1.91,2.43),
                       (1.63,2.77),(1.08,3.05),(.79,3.28),(.77,3.63),(.99,3.68),
                       (.98,3.95),(.55,4.01),(.52,3.78),(.01,3.77)],glaze,88)
        ring((0,0,-4.4),1.5,.096,gold)
        for z,r in ((3.41,.798),(3.65,.951),(3.94,1.0),(1.22,1.68)):
            ring((0,0,z),r,.071,gold)
        cyl((0,0,4.07),.74,.46,_russet,.06)
        cyl((0,0,4.45),1.07,.69,cap,.16)
        ring((0,0,4.27),1.067,.073,_light)
        ball((0,0,4.81),(.54,.54,.23),gold)
        for i,(z,r) in enumerate(((.4,1.54),(.64,1.42),(.88,1.45),(1.09,1.61))):
            ring((0,0,z),r,.147,_cord if i!=2 else _russet)
        # Fired-in lotus emblem follows the curve, a bright pearl at its centre.
        def emblem(x,z):
            return (x,-sqrt(3.065**2-x*x-.89*(z+2.05)**2)-.048,z)
        for j in range(8):
            a=tau*j/8
            direct=lambda r:(r*cos(a),-2.02+r*sin(a))
            _leaf(emblem,direct(.49),direct(1.65 if j%2==0 else 1.4),.29,0,
                  _threadgold if j%2 else _darkjade)
        ring((0,-3.126,-2.03),.6,.09,gold,_face)
        ball((0,-3.16,-2.03),(.46,.23,.46),cap)
        _thread([(1.27,-.67,.63),(2.59,-1.04,.86),(3.29,-1.02,1.73),
                 (2.41,-.86,1.68),(2.35,-1.29,.57),(3.38,-1.26,.09),
                 (3.56,-1.47,-.78)],.13,_cord)
        ball((3.53,-1.47,-.48),.32,jade)
        _fringe(3.57,-1.48,-.98,3.15,.45,_cord,.54)


def pouch():
    brocade = _finish('indigo brocade',('141735','234680','558dbe'),6.2,.49,silk=.37,bump=.29)
    with _pose(-5,2,-5,(0,0,.01)):
        knots=[(-4.31,.12,.01),(-4.17,1.92,.02),(-3.67,3.06,.035),
               (-2.7,3.83,.05),(-1.59,4.01,.059),(-.44,3.72,.063),
               (.54,3.04,.068),(1.29,2.04,.094),(1.68,1.57,.11),
               (2.1,1.42,.14),(2.66,1.74,.14),(3.28,2.25,.17),
               (3.87,2.47,.18)]
        values=_path(knots,8)
        def surface(v,u):
            i=round(v*(len(values)-1))
            z,r,k=values[i]
            a=u*tau
            fold=10*a+.52*sin(z*1.12+2*a)
            radius=r*(1+k*(cos(fold)+.38*sin(2*fold+1.24)))
            return (radius*cos(a),radius*.82*sin(a),z+.15*(sin(6*a)+.7*cos(10*a))*v**5)
        o=_grid('drawstring purse',surface,len(values)-1,160,brocade,True)
        o.modifiers.new('double silk lining','SOLIDIFY').thickness=.126
        cyl((0,0,-4.23),1.04,.18,brocade,.08)
        for v in (1,.97,.88):
            tube([surface(v,u/160) for u in range(160)],.059 if v==1 else .037,_threadgold,True)
        # A small stack of cast coins glimpsed through the open collar.
        for j in range(4):
            x,y,z=(.38*(-1)**j,.26*sin(j),2.96+.18*j)
            cyl((x,y,z),1.19,.172,gold,.05)
            if j==3:
                ring((x,y,z+.081),1.05,.05,_light)
                box((x,y,z+.086),(.49,.5,.018),_shadegold)
        for h in (1.57,1.81,2.05,2.26):
            ring((0,0,h),1.78,.133,_threadgold).scale.y=.83
        for side in (-1,1):
            _thread([(side*.21,-1.55,1.88),(side*1.75,-1.12,1.53),
                     (side*2.97,-.94,2.46),(side*3.39,-.99,1.53),
                     (side*2.25,-1.53,1.28),(side*.4,-1.65,1.94)],.127,_threadgold)
            _thread([(side*2.65,-1.23,1.16),(side*3.59,-1.47,1.06),(side*4.2,-1.88,.25),
                     (side*4.26,-1.91,-.68)],.091,_threadgold)
            ball((side*4.19,-1.91,.03),.25,red)
            _fringe(side*4.26,-1.92,-.54,1.62,.27,_threadgold,.24*side)
        # Gilt cloud stitching follows the actual folds, behind the hanging coin.
        def sew(a,z):
            i=min(range(len(values)),key=lambda i:abs(values[i][0]-z))
            x,y,z=surface(i/(len(values)-1),(a-pi/2)/tau)
            return x*1.014,y*1.014,z
        for side in (-1,1):
            for h in (-2.26,-1.13):
                _thread([sew(side*a,h+dz) for a,dz in
                         ((.42,-.14),(.67,-.43),(.91,.28),(1.22,.31),(1.27,-.05),
                          (1.07,-.21),(.99,-.06))],.054,_threadgold)
        _thread([(0,-1.36,2),(0,-2.91,.74),(0,-3.36,-.21)],.147,_threadgold)
        ball((0,-1.7,1.77),.39,_cord)
        ball((0,-2.9,.72),.34,jade)
        # Antique cash piece with a square perforation.
        center=-1.36
        def coin(v,u):
            a=u*tau
            inner=.41/max(abs(cos(a)),abs(sin(a)))
            outer=1.36
            r=inner+(outer-inner)*v
            return (r*sin(a),-3.48,center+r*cos(a))
        disc=_grid('cash',coin,4,80,brass,True)
        disc.modifiers.new('cast bronze','SOLIDIFY').thickness=.15
        ring((0,-3.56,center),1.31,.115,_light,_face)
        tube([(x,-3.58,center+z) for x,z in ((-.42,-.42),(.42,-.42),(.42,.42),(-.42,.42))],
             .071,_light,True)
        for i in range(4):
            a=i*pi/2
            def mark(x,z):
                return (x*cos(a)+(.88+z)*sin(a),-3.58,center-x*sin(a)+(.88+z)*cos(a))
            for line in (((-.23,.13),(.2,.13)),((-.11,.24),(-.08,-.16)),((.13,.21),(.08,-.2)),((-.23,-.1),(.2,-.1))):
                tube([mark(*v) for v in line],.047,_light)
