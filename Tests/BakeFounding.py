"""Blender 4.5 LTS. Pass Art/Songling and a directory for the editable model after --."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parent))
from MeetStudio import *

scene.name="问仙 · 开山募捐"
base=part("竹席与落影")
stall=part("开山棚")
bamboo=mat("湘竹","814325","d9a15a",.17)
rope=mat("麻绳","855833","f7d497",.55)
teal=mat("石青染布","23595b","589089",.14)
edge=mat("暗花绫","164044","306567",.24)
lining=mat("旧绢","dbbc81","fff0c5",.18)
saffron=mat("招募幡","c36a1d","ffcf53",.23)
ink=mat("烟岚","52635c")
ochre=mat("朱漆","8c261d","bd4f27",.5)
gem=mat("萤石","23acac","a8ffe0",.4,.22)
lamp=mat("暖灯","ffac40","fff7ab",.35)
for m,col,lightness in [(lamp,'ffbc54',1.25),(gem,'36ffdd',.42)]:
    p=m.node_tree.nodes.get("Principled BSDF")
    p.inputs["Emission Color"].default_value=rgb(col)
    p.inputs["Emission Strength"].default_value=lightness
shadow(base,3,17,-.8,86,40)
rug=Model("蒲席金边",base,.13)
rug.box(0,9,-.38,119,68,.36,cedar)
for i in range(57):
    rug.box(i*2-56,9,0,1.93,66,.26,rope if i%4 else bamboo)
for x in [-55,55]:
    rug.box(x,9,.19,3,66,.19,edge)
for y in [-22,40]:
    rug.box(0,y,.27,116,3,.15,edge)
    rug.box(0,y,.44,116,.58,.1,gold)
rug.build()
wood=Model("四柱竹架",stall,.09)
for side in [-1,1]:
    x=side*59
    for y in [0,50]:
        wood.disk(x,y,.1,3.4,2.5,rubble,10)
        wood.rod((x,y,1),(x,y,60),1.65,bamboo)
        for z in [4,16,28,40,51,55]:
            wood.disk(x,y,z,1.93,1,rope if z>45 else antique,12)
        wood.rod((x,y,43),(x-side*11,y,54),.85,cedar)
        wood.rod((x,y,42),(x,14 if y==0 else 36,55),.9,bamboo)
    wood.rod((x,-4,55),(x,52,55),1.6,cedar)
    wood.rod((x,24,54),(x,24,79),1.58,bamboo)
    for y in [-4,51]:
        if side==1:wood.rod((-61,y,55),(61,y,55),1.22,bamboo)
        wood.rod((x,y,55),(x,24,79),1.6,bamboo)
wood.rod((-61,24,79),(61,24,79),1.5,cedar)
wood.build()

# The entire frame sits inside the canvas. The far pitch drops more than
# the 30-degree game camera rises so its edge cannot peek over the ridge.
cloth=Model("青篷 · 金线滚边",stall)
def roof(x,t,s):
    span=35 if s<0 else 31
    lift=(x/65)**4
    sag=2.6 if s<0 else 1.25
    fold=.36*cos(x*pi/10.5)*sin(t*pi)
    z=83-25*t-sag*sin(t*pi)+(1.1+1.8*t)*lift+fold
    return (x,24+s*span*t,z)
def hanging(x,v):
    _,y,z=roof(x,1,-1)
    return (x,y-.48*sin(pi*v),z-6*v)
# Check the projected outline and the physical clearance at the ridge.
for x in range(-65,66):
    last=roof(x,0,1)[2]*cos(pi/6)
    for j in range(1,19):
        _,y,z=roof(x,j/18,1)
        screen_z=z*cos(pi/6)+(y-24)*cos(.155)*sin(pi/6)
        assert screen_z<last
        last=screen_z
        for s in [-1,1]:
            _,y,z=roof(x,j/18,s)
            if abs(y-24)<=2:assert z>80.5
def strip(fun,u,v,l,h,p):
    cloth.sheet([fun(x,y) for x,y in [(u,l),(v,l),(v,h),(u,h)]],p)
for i in range(130):
    x=i-65
    paint=gold if i in (1,128) else edge if i<4 or i>125 else teal
    for s in [-1,1]:
        for j in range(18):
            a,b=(j/18,(j+1)/18) if s>0 else ((j+1)/18,j/18)
            trim=edge if j==0 or j==17 and paint!=gold else paint
            strip(lambda u,v:roof(u,v,s),x,x+1,a,b,trim)
    for a,b,c in [(0,.54,gold if paint==gold else edge),(.54,.69,gold),(.69,1,edge)]:
        strip(hanging,x,x+1,b,a,c)
# Close the ends under both roof slopes, keeping the ridge and corner bindings
# continuous even from the oblique view over the left side of the stall.
for s in [-1,1]:
    for slope in [-1,1]:
        for j in range(18):
            p,q=[roof(s*65,k/18,slope) for k in (j,j+1)]
            points=[p,q,(q[0],q[1],54.9),(p[0],p[1],54.9)]
            cloth.sheet(points if s*slope<0 else points[::-1],edge)
    for i in range(28):
        for j in range(14):
            def curtain(u,v):
                return (s*(58+1.1*sin(6*pi*u)+2.3*cos(v*6)),1+48*u+v*(11*(1-u)),53-51*v)
            strip(curtain,i/28,(i+1)/28,j/14,(j+1)/14,edge if i<4 else teal)
cloth.build()

# Painted hanging scroll. Cut-paper peaks and a gilded mountain gate are geometry.
scroll=Model("山门图卷",stall)
scroll.box(0,45,4,107,.8,51,lining)
for z in [4,54]:
    scroll.rod((-56,45,z),(56,45,z),1.25,antique)
for x in [-52,52]:
    scroll.box(x,44.45,4,1.7,.16,51,gold)
for k,c in enumerate(["b8bb99","819e8d","51827a"]):
    mist=mat("千峰"+str(k),c)
    for j in range(12):
        x=R.uniform(-41,41);z=R.uniform(19,42)-k*5
        if abs(x)<16:z-=10
        scroll.sheet([(x+u,44-.3*k,max(4,v)) for u,v in [(-10,5),(-4,z-6),(0,z),(2,z-2),(10,5)]],mist)
for x in [-14,0,14]:
    h=37 if x==0 else 28
    for sign in (-1,1):
        scroll.box(x+sign*6,42,5,1.6,1,h-6,ochre)
        scroll.box(x+sign*6,42,5,2.7,1.6,4,ink)
    scroll.box(x,42,h-7,15,1.6,2,antique)
    scroll.sheet([(x+u,41,h+v) for u,v in [(-10,-1),(-6,-2),(-3,3),(3,3),(6,-2),(10,-1),(7,-4),(-7,-4)]],jade)
scroll.box(0,41,30,7,1,3,ink)
for x in [-2,0,2]:scroll.box(x,40,31,1,.3,1,gold)
painted=scroll.build()
painted.scale.z=.77
painted.location.y=-24
# Soft bounced light inside the tent.
bounce=link("灯影",bpy.data.lights.new("灯影","AREA"))
bounce.data.energy=5600
bounce.data.shape='RECTANGLE'
bounce.data.size=90
bounce.data.size_y=29
bounce.data.color=(1,.86,.66)
bounce.location=(0,-22,36)
bounce.rotation_euler=V((0,1,-.35)).to_track_quat('-Z','Y').to_euler()

desk=Model("书案与捐箱",stall,.18)
for x in [-50,-16]:
    for y in [-5,9]:
        desk.box(x,y,0,2.7,2.7,15,cedar)
        desk.box(x,y,.1,3,3,1.85,antique)
desk.box(-33,2,12,38,15,3,cedar)
desk.box(-33,2,15,42,19,1.7,bamboo)
desk.box(-33,2,16.7,41,18,.45,edge)
desk.box(-33,-7.1,5,15,.7,12,teal)
desk.box(-33,-7.6,5,15,.4,.8,gold)
for s in [-1,1]:
    desk.box(-34+s*3,0,17.2,5.9,10,.95,lining)
    for i in range(4):
        desk.box(-34+s*3,-3+i*2,18.17,4,.37,.08,ink)
desk.disk(-45,6,17,2,5,antique,12)
for i in range(5):
    desk.rod((-45,6,20),(-45+R.uniform(-3,3),6+R.uniform(-2,2),R.uniform(26,31)),.36,cedar)
desk.box(-20,1,17.3,12,9,6,cedar)
desk.box(-20,6,22,12,.9,7,bamboo)
desk.box(-20,1,22.7,12.4,9.4,.8,gold)
desk.box(-20,-3.8,19.4,2,.6,2.8,brass)
for i in range(22):
    x=R.uniform(-4,4);y=R.uniform(-2,2)
    desk.lathe(x-20,y+1,[(23,1.6),(24,1.4),(26-abs(x)*.4,.37)],gem,6)
desk.build()
for s in [-1,1]:
    x=49*s
    lantern=Model("绫灯",stall)
    lantern.rod((x,-4,55),(x,-4,29),.43,ochre)
    lantern.lathe(x,-4,[(32,3),(34,5.2),(39,5.8),(44,5.2),(46,3)],lamp,20)
    for z in (31,46):lantern.disk(x,-4,z,3.5,1.5,ochre,16)
    for z in range(34,45,2):lantern.disk(x,-4,z,5.8-abs(39-z)*.105,.26,antique,20)
    lantern.lathe(x,-4,[(24,1),(29,.35),(30,1.2),(31,.3)],ochre,12)
    lantern.build()
    x=s*72
    mast=Model("金幡 · 开山",stall)
    mast.disk(x,6,0,4.3,3,rubble,10)
    mast.rod((x,6,1),(x,6,84),1.15,bamboo)
    mast.rod((x-s*3,6,78),(x+s*23,6,78),.9,antique)
    mast.lathe(x,6,[(79,1.4),(81,2.1),(83,1),(88,.07)],gold,10)
    for z in [5,21,39,55,73,77]:
        mast.disk(x,6,z,1.37,1.4,rope)
    def banner(u,v,d=0):
        return (x+s*(3+u*17+2.1*v*sin(5*v)),6+1.26*sin(9*u+5*v)-d,77-v*(47+12*(2*u-1)**2))
    for i in range(20):
        for j in range(36):
            mast.sheet([banner(u/20,v/36) for u,v in [(i,j),(i+1,j),(i+1,j+1),(i,j+1)]],
                ochre if i in (0,19) or j in (2,34) else saffron)
    for i in range(8):
        def pt(a,b):
            t=i*pi/4
            return banner(.5+(a*cos(t)-b*sin(t))/17,.44+(a*sin(t)+b*cos(t))/49,.55)
        mast.sheet([pt(a,b) for a,b in [(1,0),(4,-1.25),(6.6,0),(4,1.25)]],ochre)
    for u in [0,1]:
        a,b,z=banner(u,1)
        mast.lathe(a,b,[(z-7,1),(z-2,.4),(z-1,1),(z,.6)],ochre,10)
    mast.build()

for col in [base,stall]:
    for obj in col.objects:
        obj.rotation_euler.z=.155
        obj.location.x+=3.5
render(base,"FoundingMat",224,144,46)
render(stall,"FoundingTent",224,144,46)
for g in flags:g.hide_render=False
frame(224,144,46)
scene.render.filepath=str(store/"大棚迎客.png")
for win in bpy.data.screens:
    for area in win.areas:
        if area.type=="VIEW_3D":
            area.spaces.active.overlay.show_overlays=False
            area.spaces.active.region_3d.view_perspective="CAMERA"
bpy.ops.wm.save_as_mainfile(filepath=str(store/"开山募捐.blend"),compress=True)
bpy.ops.render.render(write_still=True)
print("Founding objects",len(scene.objects),"faces",sum(len(m.polygons) for m in bpy.data.meshes))
