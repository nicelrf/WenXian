"""Blender 4.5 LTS. The pair spacing is shared with World.MeetCushion.
blender -b --factory-startup --python-exit-code 1 -P Tests/BakeMeetSeats.py -- Art/Songling ../Checks/GrandMeet/Bagua
"""
from pathlib import Path
import sys
sys.path.insert(0,str(Path(__file__).resolve().parent))
from MeetStudio import *
scene.name="问仙 · 观礼席"
reed=mat("湘竹绞编","93531e","e8bc68",1.8,0,.32)
reed2=mat("细藤","be803f","ffdb80",2.16,0,.35)
pine=mat("松花青绫","174149","34746a",.72)
auburn=mat("枣红锦","751f16","bc5830",.8)
china=mat("汝瓷","93c6c8","f2f2dd",.51)
tea=mat("茶汤","77310e","b88124",.52)
lacquer=mat("梨木","5e301b","bd6340",.87)
glow=mat("提花","e3b975")
def outline(x,y,u,v,c):
    return [(x+i,y+j) for i,j in ((-u+c,-v),(u-c,-v),(u,-v+c),(u,v-c),(u-c,v),(-u+c,v),(-u,v-c),(-u,-v+c))]
def board(o,x,y,z,u,v,c,h,m):
    o.stone(outline(x,y,u,v,c),z,h,m)
def loop(o,points,r,m,n=7):
    for a,b in zip(points,points[1:]):o.rod(a,b,r,m,n)

def dais(col,d):
    half=d*.5+20
    base=Model("细琢青石 · 低矮束腰与莲瓣足",col,.19)
    for z,u,v,h,paint in [(-3.65,half,20,1.34,rubble),(-2.32,half-.92,19.14,1.23,jade),
        (-1.42,half-.46,19.58,.48,antique),(-1.03,half+.16,20.16,1.11,light[1])]:
        board(base,0,0,z,u,v,4.8,h,paint)
    for i in (-1,1):
        for j in (-1,1):
            x,y=i*(half-4.3),j*16
            base.box(x,y,.06,5.1,5.1,.89,jade)
            base.box(x,y,.95,4.54,4.54,.67,light[0])
            base.lathe(x,y,[(1.61,1.81),(2.12,1.55),(2.65,.7)],antique,8)
    base.build()
    inlay=Model("石上铺席 · 云纹经纬",col)
    for i,paint in enumerate([jade,antique,pine]):
        board(inlay,0,0,.08+.065*i,half-2-.91*i,17.43-.91*i,4,.064,paint)
    for j in [-1,1]:
        for i in range(-int(half-9),int(half-7),4):
            y=j*14.56
            inlay.sheet([(i-1,y,.29),(i,y-.56,.29),(i+1,y,.29),(i,y+.56,.29)],glow)
    inlay.build()
    dark=Model("席下阴翳",col)
    for i,scale in enumerate([1.055,1.034,1.02,.995]):
        dark.sheet([(x+1.15,y+.77,-3.93+i*.04) for x,y in outline(0,0,half*scale,20*(scale+.063),6.23)],shade[i])
    dark.build().visible_shadow=False

def zabuton(col,x):
    o=Model("蒲团 · 藤芯锦缘",col)
    o.lathe(x,0,[(.24,11.44),(.51,12.27),(1.1,12.71),(1.83,12.84),(2.94,12.1),(3.16,11.52)],auburn,48)
    for z,r in ((.8,12.6),(2.27,12.7),(3.06,11.76)):
        o.lathe(x,0,[(z-.2,r),(z,r+.18),(z+.2,r-.03)],gold,48)
    o.lathe(x,0,[(3.1,11.25),(3.34,10.92),(3.64,7.23),(3.35,.62)],reed,48)
    o.disk(x,0,3.33,1.18,.42,antique,16)
    for j in range(16):
        a=tau*j/16
        w=1.13
        o.sheet([(x+r*cos(a)-t*sin(a),r*sin(a)+t*cos(a),z) for t,z,r in
                 ((0,1.11,12.76),(w,1.62,12.86),(0,2.1,12.77),(-w,1.62,12.86))],glow)
    o.build()
    cord=Model("藤丝盘编 · 双股滚边",col)
    for k in range(1,12):
        points=[]
        for j in range(73):
            a=j*tau/72
            r=k*.89+.73+.061*cos(a*24)
            height=3.68-.041*abs(k-7)+.052*sin(a*24)
            points.append((x+r*cos(a),r*sin(a),height))
        loop(cord,points,.175,reed2 if k%2==1 else reed,4)
    cord.build()

def tea_service(col):
    o=Model("石几 · 透雕枨与漆盘",col,.13)
    for i in (-1,1):
        for j in (-1,1):
            x,y=7.74*i,5.21*j
            o.box(x,y,.29,3.14,3.1,.82,jade)
            o.box(x,y,1.11,2.35,2.42,4.81,light[1])
            o.box(x,y,4.14,3.37,3.4,.73,antique)
        o.box(7.74*i,0,1.26,1.57,11,.98,light[2])
        o.box(0,5.2*i,4.32,15.5,1.56,1.45,jade)
        o.box(0,5.2*i,4.26,4.21,1.74,.8,gold)
    for z,u,v,h,c in [(5.2,9.6,7.11,1.14,jade),(6.27,10.41,7.8,1.29,light[0]),
                      (7.56,9.45,6.65,.43,cedar),(7.98,9.14,6.28,.31,antique),(8.29,8.87,6.01,.21,lacquer)]:
        board(o,0,0,z,u,v,1.35,h,c)
    o.build()
    o=Model("天青茶具 · 两盏一壶",col)
    o.lathe(0,1,[(8.5,1.8),(8.86,1.8),(9.16,2.91),(10.68,3.39),(11.88,3.21),
                  (12.72,2.5),(13.12,1.84),(13.36,1.85)],china,28)
    o.disk(0,1,13.33,2.15,.22,jade,24)
    o.lathe(0,1,[(13.55,2.24),(14.06,1.54),(14.12,.48),(14.5,.82),(15,.6)],china,24)
    o.loft([[(x,y+r*cos(j*tau/12),z+r*sin(j*tau/12)) for j in range(12)]
            for x,y,z,r in [(2,1,10.37,1.38),(4.26,1,11.2,.87),(5.64,1,13,.6),(6.47,1,13.21,.73)]],china)
    loop(o,[(-2.26-3.24*sin(j*pi/14),1,11.14+1.87*cos(j*pi/14)) for j in range(15)],.44,china)
    for sign in [-1,1]:
        x,y=sign*5.58,-2.84
        o.lathe(x,y,[(8.5,1.55),(8.74,2.44),(8.85,2.44)],china)
        o.lathe(x,y,[(8.85,1.02),(9.28,1.24),(10,1.91),(10.84,2.14),(10.86,1.77),(10.49,1.64)],china)
        o.disk(x,y,10.52,1.68,.1,tea)
    o.build()
def terrace(col,sign):
    # Narrower on the court side. The three lines face the inner aisle.
    base=Model("青石扇面 · 嵌铜卦纹",col,.14)
    for border,z,h,m in [(0,-6.1,1.7,rubble),(1,-4.4,.45,antique),(2,-3.95,.41,light[2])]:
        u,v=54-border,66-border
        a,b=-37+border,30-border
        base.stone([(-u+5,a),(u-5,a),(u,a+4),(v,b-5),(v-4,b),(-v+4,b),(-v,b-5),(-u,a+4)],z,h,m)
    for side in [-1,1]:
        base.box(side*31,-27,-3.54,32,1.48,.27,jade)
        base.box(side*31,-27,-3.26,29,.52,.15,antique)
    for j in range(3):
        y=-30+j*3
        if sign&(1<<j):base.box(0,y,-3.54,19,1.69,.33,jade)
        else:
            for side in [-1,1]:base.box(side*5.6,y,-3.54,7.8,1.69,.33,jade)
    base.build()

# Six sides of the octagon, leaving the two flanks of the memorial open.
# Project the rotated meshes through the same lens as the arena.
fans=[]
for i,angle in enumerate((202.5,337.5,157.5,22.5,112.5,67.5)):
    bench=part(f"八方观礼席 · {i+1}")
    terrace(bench,(6,3,2,5,4,1)[i])
    dais(bench,64)
    for x in (-32,32):zabuton(bench,x)
    tea_service(bench)
    for obj in bench.objects:obj.rotation_euler.z=-radians(angle+90)
    fans.append((bench,radians(angle)))
    render(bench,f"MeetFan{i}",160,100)

# Temporary rows across a shoal are supported by square 32 x 32 modules.
deck=part("临水栈道 · 榫接栎木")
pile=Model("双梁铜帽",deck,.13)
for x in (-12,12):
    pile.box(x,0,-6.2,4.2,32,4.45,cedar)
    for y in (-13,13):
        pile.disk(x,y,-7,2.7,4,jade,10)
        pile.disk(x,y,-4.4,2.8,.7,antique,10)
pile.box(0,0,-3.25,32.08,32.08,1.75,cedar)
pile.build()
beam=Model("栎木面板",deck,.093)
oak=[mat("旧栎木",a,b,.32) for a,b in [("695039","a68962"),("795e46","c1a57b"),("654e3e","b99c75")]]
for i in range(6):
    y=-16+(i+.5)*32/6
    beam.box(0,y,-1.51,31.87,32/6-.14,1.56,oak[i%3])
    for x in (-12,12):beam.disk(x,y,.049,.58,.17,antique,8)
beam.build()
render(deck,"MeetDeck",36,32)
if not proof:
    deck.hide_render=True
    for col,a in fans:
        col.hide_render=False
        for obj in col.objects:obj.location+=V((256*cos(a),-256*sin(a),0))
    frame(690,360,-40)
    scene.render.resolution_percentage=50
    for screen in bpy.data.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                area.spaces.active.overlay.show_overlays=False
                area.spaces.active.region_3d.view_perspective="CAMERA"
    scene.render.filepath=str(store/"Seats.png")
    print("GALLERY MODELS",len(scene.objects),sum(len(m.polygons) for m in bpy.data.meshes))
    bpy.ops.wm.save_as_mainfile(filepath=str(store/"观礼席.blend"),compress=True)
    bpy.ops.render.render(write_still=True)
