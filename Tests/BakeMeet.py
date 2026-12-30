"""Blender 4.5.18 LTS, applied world/texture units are unzoomed map pixels.
blender -b -t 8 --factory-startup --python-exit-code 1 -P Tests/BakeMeet.py -- Art/Songling ../Checks/GrandMeet/Models
"""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
from MeetStudio import *
floor=part("天衡台 · 铺地与苔石")
monument=part("天书碑 · 碧瓦飞檐")
verm=part("旌 · 朱砂")
cyan=part("旌 · 石青")
shadow(floor,4,2,-10.7,146,144)
base=Model("须弥座 · 叠涩",floor,.28)
base.disk(0,0,-10,141.5,9.53,mortar,160)
for ri,ro,z,h,paint in [(132,145,-9.8,2.6,rubble),(135,143,-7.4,1.26,stones[0]),(139,142.7,-6.3,2.5,jade),(137,143.4,-3.9,.91,antique),(130,145.2,-3,1.54,light[1])]:
    base.ring(ri,ro,z,h,paint)
base.build()
pavers=Model("错缝青砖",floor,.116)
# Clip a running bond to the circular stone rebate. Cross-joints never line up.
def clip(poly,n,limit):
    new=[]
    for a,b in zip(poly,poly[1:]+poly[:1]):
        u=a[0]*n[0]+a[1]*n[1]-limit
        v=b[0]*n[0]+b[1]*n[1]-limit
        if u<=0:new.append(a)
        if (u<0 and v>0) or (u>0 and v<0):
            t=u/(u-v);new.append((a[0]+(b[0]-a[0])*t,a[1]+(b[1]-a[1])*t))
    return new
for row in range(-15,15):
    y=row*9.6
    for column in range(-8,8):
        x=column*18.4+(row%2)*9.2
        outline=[(x+.09,y+.09),(x+18.31,y+.09),(x+18.31,y+9.51),(x+.09,y+9.51)]
        if x*x+y*y>103*103:
            for i in range(96):
                outline=clip(outline,(cos(tau*i/96),sin(tau*i/96)),122.25)
                if not outline:break
        if len(outline)<3:continue
        a=.103
        points=[(u*cos(a)-v*sin(a),v*cos(a)+u*sin(a)) for u,v in outline]
        pavers.stone(points,-.52,.52+R.uniform(-.04,.04),R.choice(stones))
pavers.build()
edge=Model("环砌条石",floor,.15)
for i in range(48):
    a=tau*i/48
    edge.ring(131.95,145,-1.61,1.8,R.choice(light),a+.001,tau/48-.002,5)
    edge.ring(143.5,145,-9.82,2.12,R.choice(stones),a+.0015,tau/48-.003,5)
for face in [0,pi/2,pi,3*pi/2]:
    for j in range(4):
        for side in [-1,0,1]:
            lo=143+j*5.4
            x=side*16.8
            poly=[(r*cos(face)-t*sin(face),r*sin(face)+t*cos(face)) for r,t in [(lo,x-8.3),(lo+5.35,x-8.3),(lo+5.35,x+8.3),(lo,x+8.3)]]
            edge.stone(poly,-10.1,8.23-j*2.04,light[(side+j)%3])
        for side in [-1,1]:
            x=side*28.4
            poly=[(r*cos(face)-t*sin(face),r*sin(face)+t*cos(face)) for r,t in [(lo,x-3),(lo+5.35,x-3),(lo+5.35,x+3),(lo,x+3)]]
            edge.stone(poly,-10.1,9.65-j*2.04,R.choice(stones))
edge.build()
inlay=Model("天心莲 · 錾金云纹",floor)
for ri,ro,h,pigment in [(122,132,.048,jade),(122.4,123.37,.087,antique),(123.23,123.8,.098,gold),(130.7,131.8,.094,gold),(136.9,137.4,.247,antique),(141.1,141.42,.219,ivory)]:
    inlay.ring(ri,ro,-.5,h+.5,pigment,n=224)
for i in range(24):
    a=i*tau/24
    for sign in (-1,1):
        x=127*cos(a);y=127*sin(a)
        # Curled scrolls and tiny leaves inside the enamel border.
        def pos(u,v,z=.125):return (x-u*sign*sin(a)+v*cos(a),y+u*sign*cos(a)+v*sin(a),z)
        for j in range(13):
            def node(t,w):
                angle=1.63+tau*1.06*t;r=2.36-1.93*t+w
                return pos(9.6+r*cos(angle),r*sin(angle))
            inlay.sheet([node(j/13,-.37),node((j+1)/13,-.37),node((j+1)/13,.37),node(j/13,.37)],gold)
        inlay.sheet([pos(2.2,0),pos(6.5,2.2),pos(9.52,2.7),pos(6.51,1.4)],gold)
        inlay.sheet([pos(2.5,-.32),pos(5.4,.23),pos(7.1,-1.06),pos(4.7,-1.56)],brass)
        inlay.sheet([pos(0,2.6),pos(2.1,0),pos(0,-2.6)],gold)
    inlay.disk(x,y,.142,.94,.12,ivory,8)
inlay.disk(0,0,.05,28,.06,antique,128)
inlay.disk(0,0,.11,26.8,.05,jade,128)
inlay.ring(24.5,25.06,.16,.07,gold,n=128)
inlay.disk(0,0,.16,4.85,.12,gold,32)
inlay.disk(0,0,.28,3.7,.08,antique,32)
inlay.disk(0,0,.36,2.71,.10,brass,32)
for i in range(8):
    a=i*pi/4
    def pt(x,y,z):return (x*cos(a)-y*sin(a),x*sin(a)+y*cos(a),z)
    inlay.sheet([pt(x,y,.24) for x,y in [(5,0),(9,-3.4),(15,-4.45),(18.7,-3.18),(22,0),(18.7,3.18),(15,4.45),(9,3.4)]],gold)
    for sign in [-1,1]:
        inlay.sheet([pt(x,sign*y,.253) for x,y in [(6.5,0),(13.4,2.26),(17,1.2),(19.7,0)]],brass)
        inlay.sheet([pt(x,sign*y,.26) for x,y in [(7.8,0),(15.1,.67),(17.8,0)]],antique)
    a+=pi/8
    inlay.sheet([pt(x,y,.28) for x,y in [(8,0),(13,-.8),(20,0),(13,.8)]],antique)
    inlay.disk(*pt(21,0,.24),1.15,.11,brass,18)
inlay.build()
# Patches of stonecrop, yellow grass, rubble and scattered alpine blossoms.
moss=[mat('附生叶 %s'%code,code) for code in ['66782f','92a539','8da744','5a883e','b0ba52','506c32']]
bloom=[mat("花瓣 "+c,c) for c in ['ffde80','f9ecca','edb68d']]
def bindweed(group,slots):
    ground=Model("苔脚 · 山野",group)
    for x,y,z,r in slots:
        for _ in range(int(2.4*r)):
            a=R.uniform(0,tau);k=R.random()*r
            u=x+cos(a)*k;v=y+sin(a)*k
            size=R.uniform(.73,2.0)
            if R.random()<.23:
                ground.lathe(u,v,[(z,size),(z+size*.65,size*.76),(z+size*.99,size*.38)],R.choice(stones),6)
                continue
            ground.disk(u,v,z+.01,size,.06,moss[5],8)
            for j in range(6):
                a=R.uniform(0,tau);d=size*R.uniform(.6,2.22);h=R.uniform(.35,1.44)*size
                def leaf(q,r,t):
                    return u+q*cos(a)+r*sin(a),v+q*sin(a)-r*cos(a),z+t
                ground.sheet([leaf(0,0,0),leaf(d*.65,-.64,h*.73),leaf(d,0,h),leaf(d*.58,.65,h*.74)],R.choice(moss))
            if R.random()<.23:
                tone=R.choice(bloom)
                for j in range(5):
                    a=j*tau/5
                    ground.sheet([(u,v,z+1.7),(u+1.2*cos(a),v+1.2*sin(a),z+2.5),(u+1.16*cos(a+.97),v+1.16*sin(a+.97),z+2.37)],tone)
    ground.build()
patches=[]
for i in range(68):
    a=R.uniform(0,tau);r=R.uniform(143,154)
    if abs(sin(2*a))>.43:patches.append((r*cos(a),r*sin(a),-9.65,R.uniform(1,6)))
bindweed(floor,patches)
# Small stele shrine. The text is an actual extruded inscription, packed with
# the scene so a change in the user's system fonts cannot affect the render.
shadow(monument,3,1,-.38,35,15)
stand=Model("龟趺与碑心",monument,.32)
for z,w,d,h,m in [(0,52,22,2.2,stones[3]),(2,49,20,1.7,light[0]),(3.55,46,18,4,stones[4]),(7.5,49,19.4,1,antique),(8.45,51,20,1.83,light[1]),(10,35,14,2.1,stones[2]),(12,32,11,54,light[2]),(13,26,12.5,51,antique),(13.85,24.6,13,49.25,jade),(64,40,17,2.9,light[0]),(66.6,43,20,1.6,cedar),(68,46,22,1.3,gold),(69,50,24,1.3,cedar)]:
    stand.box(0,0,z,w,d,h,m)
for sign in (-1,1):
    x=sign*16.9
    for z,r,h,m in [(10,3.8,2.4,jade),(12,3.36,1.64,ivory),(13.52,2.6,49.52,light[2]),(14.47,2.94,1.42,gold),(59.8,3.01,1.3,gold),(61.5,3.62,2.86,stones[2])]:
        stand.disk(x,0,z,r,h,m,10)
    for y in (-6.8,6.8):
        stand.box(x,y,62.8,4.7,3.11,1.67,cedar)
    for x0 in [-21,21]:
        stand.disk(x0,sign*7,9.8,2.6,2.45,stones[1],8)
        stand.disk(x0,sign*7,12.2,1.82,1.68,gold,8)
    stand.box(sign*10.93,-6.66,15.55,.46,.41,45.77,gold)
for z in (15.42,61.5):stand.box(0,-6.67,z,22.42,.52,.54,gold)
stand.build()
ttf=bpy.data.fonts.load(str(Path(__file__).resolve().parents[1]/"Art/Folio/MaShanZheng-Regular.ttf"))
ttf.pack()
for i,c in enumerate("大会碑"):
    curve=bpy.data.curves.new("金书 · "+c,"FONT")
    curve.font=ttf;curve.body=c;curve.align_x='CENTER';curve.align_y='CENTER'
    curve.size=15.35;curve.extrude=.19;curve.bevel_depth=.083;curve.bevel_resolution=2
    curve.materials.append(brass)
    word=link("铭 · "+c,curve,monument)
    word.rotation_euler=(pi/2,0,0);word.location=(0,-6.72,53.7-i*15.14)
roof=Model("青瓦 · 翘角",monument)
def ridge(u,v):
    return (u*(20.5+11*v),v*15.9,83-15.2*v+2.55*v*v+abs(u)**4*(1.2+4.7*v))
for s in (-1,1):
    def r(u,v,h=0):
        x,y,z=ridge(u,v)
        return (x,y*s,z+h)
    for j in range(26):
        u=-1+j/13
        for k in range(5):
            v=k/5
            roof.sheet([r(u,v),r(u+1/13,v),r(u+1/13,v+.2),r(u,v+.2)],clay)
            roof.rod(r(u,v),r(u,v+.2),.51,clay,8)
            if j in (0,25):
                t=1 if j==25 else -1
                roof.rod(r(t,v,.6),r(t,v+.2,.6),1.2,gold,10)
        roof.rod(r(u,1),r(u+1/13,1),1.48,jade,10)
        roof.rod(r(u,1,-1.05),r(u+1/13,1,-1.05),.54,antique,10)
        roof.rod(r(u,.91,.22),r(u,1.064,.09),.61,clay,8)
    for sign in (-1,1):
        x,y,z=r(sign,1)
        roof.lathe(x,y,[(z,.75),(z+2.5,1.2),(z+5,.18)],gold)
    roof.rod((0,0,83.55),(19*s,0,84.65),1.63,jade)
    roof.rod((0,0,84.76),(19.5*s,0,85.92),.74,gold)
    roof.rod((19*s,0,84.72),(24*s,0,89.42),1.16,gold)
roof.lathe(0,0,[(82,3.65),(85,3.1),(86.5,4.5),(87.5,3.6),(88.3,1.73),(90.4,2.6),(93,1.48),(96,.08)],gold,12)
roof.build()
bindweed(monument,[(s*x,y,.3,3.36) for s in [-1,1] for x,y in [(22,-10),(26,0),(24,6)]])
# Both standards are independent folds of cloth, not a reflected lighting pass.
for group,side,col1,col2 in [(verm,-1,'8d1e17','d24624'),(cyan,1,'0d4855','207975')]:
    shadow(group,2,1,-.43,9,5)
    pole=Model("旌杆 · 束金",group,.106)
    pole.box(0,0,0,9,9,1.7,stones[1])
    pole.box(0,0,1.65,7,7,2.38,light[1])
    pole.disk(0,0,3.9,2.87,1.33,antique,10)
    pole.disk(0,0,5,.99,68,cedar,12)
    pole.rod((-3*side,0,67),(24*side,0,67),.78,antique,12)
    pole.lathe(0,0,[(69,1.4),(70,2.32),(71,1.2),(73,2.33),(79.5,.05)],gold,10)
    for z in [5,15,59,64,66,68]:
        pole.disk(0,0,z,1.29,1.25,gold,10)
    pole.build()
    satin=mat("绫罗",col1,col2,.21,.055,.066)
    cloth=Model("垂旒 · 绣日",group)
    def cloth_pt(u,v,f=0):
        return (side*(2+u*19+v*(2+1.57*sin(5*v+1.3*u+side))),1.65*sin(8*u+v*2.65)*(.27+v)+.68*cos(12*v)-f,
            66.35-v*(38.95+10.4*abs(u*2-1)**1.8)+1.38*sin(4.8*v+u*3)*v)
    def panel(a,b,c,d,q,t):
        cloth.sheet([cloth_pt(u,v,t) for u,v in [(a,c),(b,c),(b,d),(a,d)]],q)
    for j in range(20):
        a=j/20;b=a+.05
        for k in range(24):
            panel(a,b,k/24,(k+1)/24,antique if j in (0,19) or k in (0,22) else satin,0)
        for line in [.091,.84,.882]:panel(a,b,line,line+.015,gold,.19)
    def iris(x,y,t=.21):return cloth_pt(.5+x/19,.485-y/40,t)
    for i in range(8):
        def petal(q,w,t=.31):
            a=i*pi/4
            return iris(q*cos(a)-w*sin(a),q*sin(a)+w*cos(a),t)
        for a,b in [(.5,3.1),(3.1,5.7)]:
            wa=1.27 if a==3.1 else .19;wb=1.27 if b==3.1 else .13
            cloth.sheet([petal(a,-wa),petal(a,wa),petal(b,wb),petal(b,-wb)],brass)
    for i in range(36):
        def point(j,k):return iris(cos(tau*j/36)*k,sin(tau*j/36)*k,.23)
        cloth.sheet([point(i,6.44),point(i,7.05),point(i+1,7.05),point(i+1,6.44)],gold)
    for u in [0,.98]:
        x,y,z=cloth_pt(u,.996)
        cloth.lathe(x,y,[(z-5.7,.87),(z-1.6,.39),(z-1,.71),(z,.36)],gold,8)
    cloth.build()
render(floor,"MeetCourt",368,214)
render(monument,"MeetStele",96,120,42)
render(verm,"MeetScarlet",64,96,34)
render(cyan,"MeetTeal",64,96,34)
for layer in flags:layer.hide_render=False
if not proof:
    for group,x,y,z in [(monument,0,168,-9),(verm,-87,151,-9),(cyan,87,151,-9)]:
        for obj in group.objects:obj.location+=V((x,y,z))
    frame(414,310,39)
    scene.render.filepath=str(store/"Court.png")
    for window in bpy.data.screens:
        for area in window.areas:
            if area.type=="VIEW_3D":
                area.spaces.active.overlay.show_overlays=False
                area.spaces.active.region_3d.view_perspective="CAMERA"
    print("MODELS",len(scene.objects),sum(len(m.polygons) for m in bpy.data.meshes))
    bpy.ops.wm.save_as_mainfile(filepath=str(store/"TianHeng.blend"),compress=True)
    bpy.ops.render.render(write_still=True)

