"""问仙 · 十二器. Blender 4.5 --background --factory-startup --python-exit-code 1 --python Tests/BakeRelics.py
One mesh per relic. Author coordinates are right/up/toward the viewer.
The exported packed vertices also carry one local flex mask for silk and wings.
"""
import bpy, math, pathlib, struct, zlib
from math import sin,cos,tau,pi,sqrt
from mathutils import Vector as V
root=pathlib.Path(__file__).resolve().parents[1]
src=root.parent/'Checks'/'RelicArt'/'Source'
src.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
scene=bpy.context.scene
names='听风钉 双鱼佩 飞砂囊 惊鸿镜 玄鳞甲 惊潮鼓 判命笔 蜕蝉玉 覆岳印 贯日金簪 太虚华盖 八方雷旗'.split()
out=bytearray()
def pack(fmt,*a):out.extend(struct.pack('<'+fmt,*a))
pack('I',len(names))
# Finish: satin, chased metal, jade, luminous inset.
materials={}
def mat(h,k=0):
    m=bpy.data.materials.new(h)
    m.diffuse_color=tuple((b/255)**2.2 for b in bytes.fromhex(h))+(1,)
    m.metallic=[.04,.87,.22,.02][k];m.roughness=[.64,.24,.31,.18][k]
    materials[h]=(m,k)
    return h
brass=mat('ae5422',1);gold=mat('f2a638',1);highlight=mat('ffdf80',1);light=mat('fff4c5',1)
silver=mat('9abedc',1);steel=mat('417db2',1);white=mat('faffff',3);ice=mat('b4fcff',2)
night=mat('122038');navy=mat('283e70',1);ink=mat('2b1226');wine=mat('701735')
teal=mat('096072',2);jade=mat('0bbfa9',2);mint=mat('72ffdc',2);aqua=mat('45eeff',3)
deep=mat('074242',2);blue=mat('2160be',2);sky=mat('23aadd',2);opal=mat('c1ffee',3)
red=mat('c5242d');verm=mat('fc4a28',2);honey=mat('ff8419',1);rose=mat('f35178',2)
pink=mat('ffb7a1',2);silk=mat('efcc8f');clay=mat('994221');orchid=mat('7c48cf',2)
violet=mat('311d69');plum=mat('4a268e');iris=mat('b18bff',2);moon=mat('ffeec2',3)
def start(i):
    global idx,verts,faces,cols,flex,mask
    idx=i;verts=[];faces=[];cols=[];flex=[];mask=lambda p:0
def vert(p):
    verts.append(V(p));flex.append(max(0,min(1,mask(p))))
    return len(verts)-1
def face(ids,m):faces.append(ids);cols.append(m)
def connect(rings,colors,closed=True):
    for j,(a,b) in enumerate(zip(rings,rings[1:])):
        for i in range(len(a) if closed else len(a)-1):
            k=(i+1)%len(a)
            color=colors(i,j) if callable(colors) else colors
            face((a[i],a[k],b[k],b[i]),color)
def cap(a,b,m):
    face(tuple(reversed(a)),m);face(tuple(b),m)
def polar(r,a,y=0):return V((r*cos(a),y,r*sin(a)))
def path(points,n=12):
    def bez(t):
        p=list(map(V,points))
        while len(p)>1:p=[a.lerp(b,t) for a,b in zip(p,p[1:])]
        return p[0]
    return [bez(j/n) for j in range(n+1)]
def sweep(pts,w,m,N=6,thin=1,closed=False,axis=(0,0,1)):
    rings=[];pts=list(map(V,pts));last=None
    for j,p in enumerate(pts):
        t=j/(len(pts)-1)
        tangent=(pts[min(len(pts)-1,j+1)]-pts[max(0,j-1)]).normalized()
        a=tangent.cross(V(axis))
        if a.length<.001:a=tangent.cross(V((0,1,0)))
        a.normalize()
        if last and last.dot(a)<0:a=-a
        last=a;b=tangent.cross(a)
        r=max(.014,w(t) if callable(w) else w)
        rings.append([vert(p+r*(a*cos(i*tau/N)+b*thin*sin(i*tau/N))) for i in range(N)])
    if closed:rings.append(rings[0])
    connect(rings,m)
    if not closed:cap(rings[0],rings[-1],m(0,0) if callable(m) else m)
def wire(pts,w,m,n=10,N=5):sweep(path(pts,n),w,m,N)
def leaf(pts,w,m,vein=highlight,n=9,thin=.32):
    P=path(pts,n)
    sweep(P,lambda t:w*(sin(pi*t)**.68)*(1.2-.46*t),m,8,thin)
    if vein:
        sweep([v+V((0,0,thin*w*sin(pi*i/n)**.68)) for i,v in enumerate(P)],lambda t:w*.105*(1.13-t),vein,4)
def hoop(p,rx,ry,w,m,N=20,axis='z',n=5):
    rings=[]
    for j in range(N):
        a=j*tau/N
        def pt(b):
            x,y,z=(rx+w*cos(b))*cos(a),(ry+w*cos(b))*sin(a),w*sin(b)
            return V(p)+V((x,y,z) if axis=='z' else (x,z,-y))
        rings.append([vert(pt(k*tau/n)) for k in range(n)])
    connect(rings+[rings[0]],m)
def ball(p,r,m,N=10,L=6):
    a,b,c=r if isinstance(r,tuple) else (r,r,r);rings=[]
    for j in range(1,L):
        t=j*pi/L
        rings.append([vert(V(p)+V((a*sin(t)*cos(i*tau/N),b*cos(t),-c*sin(t)*sin(i*tau/N)))) for i in range(N)])
    rings=[list(reversed(row)) for row in rings]
    connect(rings,m)
    for row,s in [(rings[0],1),(rings[-1],-1)]:
        center=vert(V(p)+V((0,b*s,0)))
        for i,x in enumerate(row):
            y=row[(i+1)%N];face((x,center,y) if s==1 else (x,y,center),m)
def pearl(p,r,m=opal):ball(p,r,m,7,4)
def cab(p,r,m,ratio=1):
    x,y,z=p
    ball(p,(r*1.22,r*1.22*ratio,r*.59),brass)
    hoop((x,y,z+.28*r),r,r*ratio,r*.19,highlight,14)
    ball((x,y,z+.41*r),(r*.9,r*.9*ratio,r*.64),m)
    pearl((x-.32*r,y+.34*ratio*r,z+.92*r),.14*r,white)
def lathe(rows,N=20,lobes=0,ratio=1):
    # (height, radius, material on band above, optional depth of fluting)
    rings=[]
    for y,r,m,*flute in rows:
        F=flute[0] if flute else 0
        rings.append([vert((cos(a)*r*(1+F*cos(lobes*a)),y,-sin(a)*r*ratio*(1+F*cos(lobes*a)))) for a in (i*tau/N for i in range(N))])
    connect(rings,lambda i,j:rows[j][2]);cap(rings[0],rings[-1],rows[-1][2])
def ring(y,r,w,m):hoop((0,y,0),r,r,w,m,24,'y')
def drop(p,size,m=red):
    x,y,z=p
    pearl(p,size*.2,light)
    pearl((x,y-.36*size,z),size*.18,jade)
    for i in [-1,0,1]:
        wire([(x,y-.53*size,z),(x+i*.07*size,y-.87*size,z+.1*size),(x+(i*.25+.1)*size,y-(1.5-.2*abs(i))*size,z)],lambda t:size*(.06+.07*t),m if i else gold,4)
def finish():
    mesh=bpy.data.meshes.new(names[idx])
    mesh.from_pydata([(p.x,-p.z,p.y) for p in verts],[],faces)
    palette=list(dict.fromkeys(cols))
    for k in palette:mesh.materials.append(materials[k][0])
    for f,c in zip(mesh.polygons,cols):f.material_index=palette.index(c);f.use_smooth=True
    assert not mesh.validate(verbose=True)
    mesh.update(); mesh.calc_loop_triangles()
    obj=bpy.data.objects.new(names[idx],mesh);scene.collection.objects.link(obj)
    obj.location=((idx%3-1)*125,0,(1.5-idx//3)*125)
    g=obj.vertex_groups.new(name='灵动')
    for i,w in enumerate(flex):
        if w>0:g.add([i],w,'REPLACE')
    center=sum((V(a) for a in obj.bound_box),V((0,0,0)))/8
    radius=max((v.co-center).length for v in mesh.vertices)
    buf={};ids=[]
    for tri in mesh.loop_triangles:
        assert tri.area>1e-9,(idx,tri.index)
        c=palette[tri.material_index]
        for i in tri.vertices:
            key=i,c
            if key not in buf:buf[key]=len(buf)
            ids.append(buf[key])
    print(f'{names[idx]}   {len(buf)} vtx   {len(ids)//3} tris')
    assert max(ids)<65535
    pack('II',len(buf),len(ids))
    for i,c in buf:
        p=(mesh.vertices[i].co-center)*(32000/radius)
        n=mesh.vertices[i].normal
        pack('hhhbbbBBBBB',round(p.x),round(p.z),round(-p.y),round(127*n.x),round(127*n.z),round(-127*n.y),*bytes.fromhex(c),materials[c][1],round(255*flex[i]))
    pack(str(len(ids))+'H',*ids)

# Piercing wind. The four blade planes meet at a bright central fuller.
start(0)
sweep([(x,0,0) for x in [-22,-18,-9,10,41]],lambda t:[2.9,5.1,3.6,2.6,.09][round(t*4)],lambda i,j:[steel,ice,silver,white,ice,steel,navy,steel][i],8,.63)
leaf([(-18,0,3),(-6,0,2.6),(30,0,.6)],1.34,teal,aqua)
for s in [-1,1]:
    for j in range(3):
        tip=(-38+j*6,s*(16-5*j),-1)
        leaf([(-12,0,0),(-17,s*(9-2*j),0),(-29,s*(7-3*j),-1),tip],2.6-j*.4,[ice,sky,teal][j],gold)
    wire([(-26,0,2),(-22,s*12,1),(-11,s*6,0),(-8,s*3,0)],.83,gold)
    pearl((-21,s*6,1),1.26,aqua)
hoop((-27,0,0),6,6,1.2,highlight)
cab((-18,0,3),4.25,jade)
mask=lambda p:(-p[0]-31)/14
for s in [-1,1]:
    leaf([(-32,0,0),(-38,s*6,1),(-43,-s*2,0),(-49,4*s,0)],1.45,verm if s>0 else red,None)
finish()

# Two high-relief carp carved around the empty centre of a jade bi.
start(1)
hoop((0,5,0),25,25,2.2,gold,36);hoop((0,5,0),22.8,22.8,1,teal,32)
hoop((0,34,0),4,5,1.3,highlight)
for s,m,l in [(1,jade,teal),(-1,silk,honey)]:
    def fish(x,y,z=2):return (s*x,5+s*y,z)
    P=path([fish(-5,11),fish(4,25),fish(26,10),fish(11,-6),fish(6,-8)],16)
    sweep(P,lambda u:1.1+8.3*sin(pi*u**.62)**.76,m,12,.58)
    ball(fish(-1,14,3),(7.5,6.8,5.1),m)
    eye=fish(-3,15,8);pearl(eye,2.6,highlight);pearl(fish(-3,15,9.4),1.8,night);pearl(fish(-3.45,15.6,11),.6,white)
    wire([fish(3,20,6),fish(8,13,9),fish(3,9,6)],.72,gold)
    for i in range(4):
        a=.83-i*.34
        wire([fish(16*cos(a-.18),16*sin(a-.18),6.7),fish(11*cos(a),11*sin(a),8.8),fish(8*cos(a-.2),8*sin(a-.2),6.7)],.48,highlight,6)
    leaf([fish(8,11,6),fish(0,9,8),fish(-2,2,6)],2.65,l)
    for q in [-1,1]:
        leaf([fish(10,-4,5),fish(4,-7,7),fish(-2+q*4,-8-q*5,8)],3.6,l)
cab((0,5,6),2.6,verm)
mask=lambda p:(-p[1]-19)/22
for i in [-1,1]:
    wire([(0,-19,0),(8*i,-23,0),(6*i,-27,0)],.8,red)
    drop((6*i,-27,0),8,verm)
finish()

# Gathered brocade with eight reinforcing gold seams and a cinnabar cord.
start(2)
lathe([(-27,7,clay),(-24,14,gold),(-22,17,red,.04),(-14,23,clay,.04),(-2,24,honey,.045),(11,19,clay,.075),(19,9,red,.095),(25,14,silk,.16),(30,15,brass,.14),(28,12,wine,.13),(22,7,wine)],40,8,.83)
for i in range(8):
    a=i*tau/8
    def seam(r,y):return (cos(a)*r,y,sin(a)*r*.84)
    wire([seam(16,-22),seam(31,-12),seam(26,4),seam(10,19)],.85,highlight)
    pearl(seam(23,-13),1.65,gold)
for i in range(16):
    a=(i+.5)*tau/16
    def knot(r,b,y):return (r*cos(a+b),y,.83*r*sin(a+b))
    sweep([knot(24,0,-12),knot(25.3,.132,-5),knot(24.6,0,2),knot(25.3,-.132,-5),knot(24,0,-12)],.66,gold,5)
    pearl(knot(25.3,0,-5),1.25,highlight)
for y in [16,18,20]:hoop((0,y,0),12,10,1.5,red if y==18 else gold,24,'y')
for s in [-1,1]:
    wire([(0,18,9),(30*s,38,12),(36*s,8,0),(0,18,10)],1.55,verm,16)
    wire([(0,18,10),(29*s,21,13),(29*s,8,0),(29*s,-4,3)],1.2,red)
    drop((29*s,-5,3),10)
    for i in range(3):
        leaf([(s*4,-9,21),(s*(16-i),-7+i*4,19),(s*(21-i*5),3+i*4,13)],3,red,highlight)
cab((0,-5,20.5),8,teal);cab((0,-5,26),4,jade);cab((0,17,12),3,mint)
finish()

# Petalled hand mirror. The curved glass and enamel catch light separately.
start(3)
lathe([(-43,1,highlight),(-39,4,gold),(-36,2,wine),(-18,3,highlight),(-14,6,brass),(-11,3,gold)],12)
ball((0,9,0),(22,22,4),brass,24)
ball((0,9,2),(19,19,5.2),rose,24,10)
for r,z,w,m in [(22,2,1.6,gold),(19,3.6,1.2,highlight),(16.6,5.1,.5,pink)]:hoop((0,9,z),r,r,w,m,32)
for i in range(12):
    a=i*tau/12
    def M(r,w,z):return (r*cos(a)-w*sin(a),9+r*sin(a)+w*cos(a),z)
    leaf([M(20,-2,1),M(23,-6,1),M(31 if not i%3 else 27,0,1)],3.9,gold,light)
    pearl(M(22,0,3.7),2.1,verm if i%3 else mint)
    if i%2==0:leaf([M(1,0,7.5),M(8,6,7.3),M(15,2,5.5)],1.55,pink,None)
cab((0,9,7),3.7,moon)
hoop((0,9,-2.7),16,16,1,highlight)
for i in range(8):
    a=tau*i/8
    leaf([(0,9,-4),(9*cos(a-.6),9+9*sin(a-.6),-5),(15*cos(a),9+15*sin(a),-3)],2.88,gold,None,7)
    pearl((18*cos(a),9+18*sin(a),-2.5),1.42,light)
ball((0,9,-5),4.4,jade)
for s in [-1,1]:
    wire([(0,-25,0),(s*9,-11,0),(s*23,-20,0),(s*28,-7,0)],1.1,gold)
    drop((s*21,-14,0),7,rose)
cab((0,-17,4),3.6,jade)
finish()

# Overlapping lamellar cuirass with pauldrons like the whiskers of a dragon.
start(4)
ball((0,0,0),(24,29,12),night,16)
for s in [-1,1]:
    for j in range(3):
        leaf([(s*9,8-j*5,5),(s*24,20-j*6,5),(s*38,16-j*5,1),(s*(44-j*2),30-j*11,0)],6.8,navy if j%2 else teal,gold)
    wire([(0,8,16),(s*12,14,13),(s*13,20,7),(s*12,30,3)],2.3,gold)
    wire([(0,9,16),(s*8,18,14),(s*9,21,7),(s*8,29,4)],.85,highlight)
    cab((s*24,14,10),5.2,jade)
for j in range(4):
    for i in range(-2,3):
        x=i*(8.3+.9*j);y=j*8-27+abs(i)*3;z=10+j*1.9-abs(i)*2.5
        leaf([(x,y+9,z),(x,y+1,z+3),(x*.86,y-7,z+1)],5.6,[navy,teal,steel][(i+j+6)%3],None,6)
        sweep([(x-4.8,y+2,z+2.8),(x-3,y-2,z+3.1),(x*.86,y-6,z+2),(x+3,y-2,z+3.1),(x+4.8,y+2,z+2.8)],.59,gold,5)
        pearl((x,y+1,z+3.7),.81,mint)
for s in [-1,1]:
    leaf([(0,-5,17),(s*8,5,19),(s*24,5,12)],3.5,gold,light)
cab((0,6,19),6.6,teal,1.28);cab((0,6,23),3.8,aqua,1.35)
finish()

# Vermilion sea drum. Cap is in the XY plane; barrel runs along Z.
start(5)
# Barrel sides stop at the rims so the stretched drumhead and inlays sit above the lacquer.
sweep([(0,0,z) for z in [-14,-9,0,9,14]],lambda t:[27.4,30,32,30,27.4][round(t*4)],red,32,1,False,(0,1,0))
for z in [-14,14]:
    ball((0,0,z),(29,29,2),teal,32)
    hoop((0,0,z*1.095),19.5,19.5,.55,jade,32)
    for r,w,m in [(28.5,2.1,brass),(26,1.9,gold),(23,1.5,wine),(21.5,.75,light)]:hoop((0,0,z),r,r,w,m,36)
    for i in range(24):
        a=i*tau/24
        pearl((26*cos(a),26*sin(a),z*1.14),1.38,highlight)
for z in [-7,0,7]:hoop((0,0,z),32.2 if z==0 else 30.7,32.2 if z==0 else 30.7,.94,gold,32)
for i in range(3):
    a=i*tau/3
    def wave(r,b,z=16.85):return (r*cos(a+b),r*sin(a+b),z)
    wire([wave(20,-.48),wave(21,.3),wave(15,1.6),wave(3,1.3),wave(14,.05)],lambda t:2.6*sin(t*pi)**.6+.14,highlight,16)
    leaf([wave(18,-.4),wave(6,-.32),wave(6,1.4)],2.3,jade,mint)
cab((0,0,17),4.9,sky)
for i in range(12):
    a=tau*i/12
    pearl((31.3*cos(a),31.3*sin(a),4),1.32,highlight)
    pearl((31.3*cos(a),31.3*sin(a),-4),1.32,highlight)
for s in [-1,1]:
    hoop((s*32,4,0),6,7,1.55,highlight,16)
    wire([(s*36,1,0),(s*48,15,0),(s*47,-7,0),(s*37,-14,0)],1.5,verm)
    drop((s*37,-14,1),11)
finish()
# Imperial calligraphy brush, laid along X. Split bristles hold a bead of ink.
start(6)
sweep([(x,0,0) for x in [-36,-29,-22,8,15,20]],lambda t:[2.4,3.8,3,4,5,5][round(5*t)],lambda i,j:[gold,wine,night,red,brass][j],14)
for x,r,m in [(-33,3,light),(-28,4,gold),(-23,3.5,highlight),(-20,3.5,brass),(7,4,highlight),(10,4.5,gold),(14,5,jade),(19,5.5,light)]:
    sweep([(x-1,0,0),(x+1,0,0)],r,m,12)
for j in range(3):
    sweep([(-21+29*i/23,3.65*sin(i*.42+tau*j/3),3.65*cos(i*.42+tau*j/3)) for i in range(24)],.52,verm if j==0 else gold,5)
sweep([(19,0,0),(24,.5,0),(30,.1,0),(36,-2,0),(44,0,0)],lambda t:[5,6,4,2,.1][round(t*4)],lambda i,j:[silk,light,wine,ink][j],14)
for i in [-1,1]:
    wire([(22,i*4,3),(27,i*6,3),(37,-4,1),(43,-.1,0)],.42,red)
    leaf([(-18,0,0),(-20,i*12,1),(-32,i*4,1),(-37,i*9,0)],2.6,gold,light)
hoop((-39,0,0),4,4,1.1,gold)
cab((-23,0,4),3.8,verm)
mask=lambda p:(-p[0]-27)/22
for s in [-1,1]:
    leaf([(-26,0,2),(-31,s*22,3),(-41,0,0),(-53,s*13,-4)],2.8,red if s>0 else verm,honey,12)
finish()

# Buried jade cicada. The hinge mask lets the wings open about the thorax.
start(7)
for s in [-1,1]:
    mask=lambda p:(abs(p[0])-4)/38
    for j in range(2):
        P=[(s*4,11-j*6,1),(s*15,30-j*27,1),(s*37,35-j*56,3),(s*(43-j*9),24-j*48,1)]
        leaf(P,8.6 if not j else 7.4,jade if j==0 else teal,mint,14,.22)
        for k in [-1,1]:
            wire([P[0],(s*15,28-j*29+k*13,2),(s*37,34-j*53+k*9,3),P[-1]],.7,highlight,12)
        for k in range(4):
            q=path(P,10)
            x,y,z=q[4+k];d=q[7+k]
            wire([(x,y,z+2),(x+s*3,y-2,4),(d.x,d.y-2,3)],.4,ice,6)
    mask=lambda p:0
    wire([(s*3,13,3),(s*4,23,7),(s*16,26,6)],.59,gold)
    pearl((s*15.9,26,6),1.5,moon)
    pearl((s*6.6,12,5),3.1,highlight)
    pearl((s*6.6,12,7),2.2,deep)
leaf([(0,20,0),(0,3,4),(0,-27,3)],8.8,teal,mint,12,.76)
for j in range(5):
    k=7-j*.91;y=-j*3.9
    wire([(-k,y,5),(0,y-7,13-.94*j),(k,y,5)],.88,highlight)
ball((0,15,4),(6.1,4.6,3.5),jade)
for s in [-1,1]:
    pearl((6.2*s,15,6),2.16,night)
    pearl((6.2*s-.4,15.8,7.67),.72,light)
cab((0,6,9),6.4,jade,1.32);cab((0,7,14),3.7,opal,1.25)
finish()

# The mountain seal. Bevelled nephrite plinth, key fret and sculpted coiled dragon.
start(8)
base=[]
for y,r in [(-31,24),(-29,27),(-26,27),(-25,25),(-11,25),(-10,27),(-7,27),(-5,24),(-4,21)]:
    h=r-2
    base.append([vert((x,y,z)) for x,z in [(-h,r),(h,r),(r,h),(r,-h),(h,-r),(-h,-r),(-r,-h),(-r,h)]])
connect(base,lambda i,j:[red,gold,highlight,teal,gold,brass,highlight,jade][j]);cap(base[0],base[-1],deep)
for a in [0,pi/2,pi,3*pi/2]:
    for j in range(-1,2):
        def fret(x,y):return ((x+j*15)*cos(a)+25.2*sin(a),y,25.2*cos(a)-(x+j*15)*sin(a))
        sweep([fret(x,y) for x,y in [(-7,-23),(-7,-13),(5,-13),(5,-20),(-2,-20),(-2,-16),(2,-16)]],.97,highlight,5)
ring(-2,17,3,gold)
P=path([(-18,-.5,4),(-34,16,-9),(20,32,-8),(28,4,2),(7,1,11),(-11,13,10),(-4,24,10)],28)
sweep(P,lambda t:2+5*t**.4,brass,10)
for i,p in enumerate(P):
    if i%2:continue
    ball(p,4.2+i*.09,gold,8,5)
    leaf([p,p+V((2,7,1)),p+V((8,11,0))],2.4,highlight,None,5)
ball((-9,22,11),(10,8,8),gold,12)
ball((-18,19,15),(8,4.5,5),honey)
for s in [-1,1]:
    z=11+5*s
    wire([(-12,25,z),(-6,32,z),(7,30,z),(11,40,z)],lambda t:2.75*(1-t)+.14,highlight)
    wire([(-15,27,z),(-8,33,z),(-5,38,z)],lambda t:1.8*(1-t)+.12,gold)
    leaf([(-13,25,z),(-10,24,z+s*4),(-2,29,z+s*8)],2.8,light,None)
    pearl((-14,23,z+s*2.4),2.1,night)
    pearl((-14.5,23.5,z+s*3.6),1.2,opal)
    wire([(-22,19,15+s*3),(-33,24,15+s*7),(-30,5,16+s*9),(-18,9,17+s*10)],.85,highlight)
cab((0,-1,20),4,verm)
finish()

# Solar phoenix: hollow eye, layered remiges and two prongs.
start(9)
for s in [-1,1]:
    leaf([(-17,s*3,0),(22,s*4,0),(49,s*1,0)],2.9,gold,light,10,.64)
    for j in range(6):
        x=-38+j*6.7;y=s*(15+j*3.45)
        leaf([(-5,0,1+j*.44),(6,s*(11+j*2),1),(-19+j*2,s*(6+j*2),1+j*.5),(x,y,0)],3.55,[red,verm,honey,gold,highlight,light][j],highlight if j<3 else honey,12)
    for j in range(3):
        leaf([(-7,s*2,5),(-10,s*12,6),(-24+j*6,s*(9+4*j),4)],2.8,honey,light)
    leaf([(-6,0,0),(-27,s*21,1),(-35,s*3,1),(-48,s*11,0)],2.8,verm,highlight,14)
    cab((-31,s*11,3),2.25,verm)
hoop((-14,0,-1),13,13,1.7,highlight)
leaf([(-28,0,3),(3,-4,5),(1,11,4),(14,6,4)],4.7,gold,light,14,.8)
cab((-7,0,8),4.7,verm)
pearl((6,6,8),1.56,wine);pearl((6.3,6.4,9),.6,white)
finish()

# Two tiers of scalloped damask, pearl swags and articulated pendant ribbons.
start(10)
for y,r in [(0,39),(13,25)]:
    N=60;levels=[]
    for j in range(6):
        t=j/5
        levels.append([vert(polar(4+(r-4)*t,y= y+14*(1-t)**2-4*t**3*(.5-.5*cos(a*10)),a=a)) for a in (i*tau/N for i in range(N))])
    connect(levels,lambda i,j: [orchid,plum,navy,violet,blue][j] if i%6 not in [0,5] else [iris,orchid,plum,blue,sky][j])
    sweep([verts[k] for k in levels[-1]],1.08,highlight,5,1,True,(0,1,0))
    for i in range(10):
        a=i*tau/10;p=polar(r,a,y)
        sweep([verts[row[i*6]] for row in levels],.84,gold,5)
        pearl(p,1.69,moon)
        if y>0:continue
        P=path([p,polar(42,a+pi/10,-18),polar(39,a+pi/5,0)],8)
        sweep(P,.45,highlight,4)
        for k in [2,4,6]:pearl(P[k],1.27,ice)
        mask=lambda v:-v[1]/27
        wire([p,p+V((0,-13,0)),p+V((0,-19,0))],.5,gold,5)
        pearl(p+V((0,-15,0)),1.65,aqua)
        leaf([p+V((0,-17,0)),p+polar(5,a,-20),p+polar(3,a,-29)],1.65,iris,light,6)
        mask=lambda v:0
lathe([(22,5,brass),(26,8,highlight),(29,4,blue),(33,3,gold),(36,4,highlight),(44,.15,light)],14)
ring(29,5,1,light);ball((0,35,0),3.27,mint)
finish()

# Storm standard. Wind weights start at zero along the pole and rise out to the split tails.
start(11)
sweep([(-22,-43,0),(-22,34,0)],1.26,gold,9)
leaf([(-22,24,0),(-22,34,0),(-22,46,0)],4.6,highlight,light,7,.72)
cab((-22,29,3),3.35,iris)
for y in [23,20,-11,-14]:pearl((-22,y,0),2.44,brass if y in (20,-14) else light)
mask=lambda p:(p[0]+22)/52
def banner(x,y,dz=0):
    return (x,y+4*sin((x+21)*.108),4.7*sin((x+21)*.16+y*.049)+dz)
strip=[]
for i in range(22):
    t=i/21;x=-22+t*52
    strip.append([vert(banner(x,y)) for y in [-11+.9*t,-9+t,-6+t,17-t,19-t,22-t]])
connect(strip,lambda i,j:[gold,orchid,violet,orchid,highlight][i],False)
for h in [-10,20]:
    for j in [0,1]:
        P=[banner(24,h-j*3),banner(38,h-4-j*6),banner(42,h+4-j*10),banner(47-j*6,h-14-j*4)]
        leaf(P,2.45,red if j else orchid,gold if j else light)
for r in [12,10]:
    sweep([banner(1+r*cos(i*tau/30),5+r*sin(i*tau/30),1) for i in range(30)],.76,highlight if r==12 else iris,5,1,True)
for i in range(2):
    P=[banner(x+1,y+5,1.7+i) for x,y in [(5,13),(-6,-1),(6,2),(-5,-13)]]
    sweep(P,2.48-i,orchid if not i else white,6)
for s in [-1,1]:
    sweep([banner(s*x+1,y+5,1) for x,y in [(12,0),(17,4),(20,0),(17,-4),(12,0)]],1,highlight,5)
finish()
bpy.ops.wm.save_as_mainfile(filepath=str(src/'十二器.blend'))
file=root/'Data'/'RelicModels.wxa'
file.write_bytes(b'WXRA01'+zlib.compress(out,9))
print('WXRA01',len(out),file.stat().st_size)
