"""Blender -b --factory-startup --python-exit-code 1 -P Tests/ForgeArsenal.py
Build the indexed game meshes in palm space and keep an editable, named .blend.
Run RenderArsenal.py after this file. All dimensions below in millimetres.
"""
import bpy, csv, io, math, struct, zlib
import numpy as np
from pathlib import Path
from math import sin, cos, pi, sqrt
from mathutils import Vector
from functools import lru_cache

ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT.parent/'Checks/Weapon148'
OUT.mkdir(exist_ok=True,parents=True)
FORMS='剑 刀 枪 戟 战斧 金锤 拳套 法杖 长弓'.split()
REALMS='筑基 结丹 元婴 化神'.split()
FOCI='攻击 防御 灵力 延寿 神话'.split()
MYTH=['玄武镇潮杖','金乌逐日弓','应龙布雨枪','太一开天斧']
# Lacquer, enamel, glint, blade midtone. The four schools retain their colour families.
PALETTES=[
 '441c29 c93323 ff9d41 8da9b9','172b45 31598d 79d5ec 789bb1',
 '163644 008f97 91faec 74c6cb','254536 71a44d e8f49b 99bc97',
 '672022 e7401b ffd65c df8a68','261f47 5943a2 b7a2ff 898ec3',
 '103557 148aba 97f8ff 80bbd6','553043 d95472 ffb8aa cab0ac',
 '3f1939 b62b65 ff9954 885f99','0c2742 166183 95c9e7 537596',
 '302456 685ace 86deff 9894e4','214135 3a9f68 f9ed9d 68bca5',
 '241827 a51729 ff8845 674b68','1d2737 346097 c2ddff 536881',
 '152c4e 118ca0 75ffff 5178ad','34402b 9ab248 fff4ab afbc75',
 '092738 128f8a 85fff3 609baf','532025 f67419 fff083 da6832',
 '0f3551 1694ae cabbff 659cc1','2b193b 8d49ab ffd85f 86549a']
INK='182130'; DARK='314052'; GOLD='e9ad52'; COPPER='94502b'; PALE='ffea9b'
WHITE='fcffff'; ICE='c7e3eb'; SILVER='8aa9bf'; LEATHER='412636'
@lru_cache(None)
def rgb(c):return tuple(bytes.fromhex(c))

def point(v,c):
    pts.append(tuple(v));colors.append(rgb(c));weights.append((0,0))
    return len(pts)-1

def loft(rows,closed=True):
    n=len(rows[0])
    for a,b in zip(rows,rows[1:]):
        for i in range(n):
            triangles.extend([(a[i-1],a[i],b[i]),(a[i-1],b[i],b[i-1])])
    if closed:
        for i in range(1,n-1):
            triangles.extend([(rows[0][0],rows[0][i+1],rows[0][i]),(rows[-1][0],rows[-1][i],rows[-1][i+1])])

def turned(profile,n=10,y=0,x=0,z=0,axis=2,phase=0,flat=1):
    # Each bevel ring carries its own metal value, including the recessed shadow.
    rows=[]
    for length,r,c in profile:
        row=[]
        for i in range(n):
            a=(i+phase)*2*pi/n
            u=r*cos(a);v=r*sin(a)*flat
            p=(u,v,length) if axis==2 else (u,length,v) if axis==1 else (length,u,v)
            row.append(point((x+p[0],y+p[1],z+p[2]),c))
        rows.append(row)
    loft(rows)

def band(z,r,h=14,n=10,**kw):
    turned([(z-h*.5,r*.87,COPPER),(z-h*.31,r,GOLD),(z+h*.27,r,PALE),(z+h*.5,r*.88,COPPER)],n,**kw)

def pipe(path,r,c,n=6):
    path=list(map(Vector,path))
    rows=[];norm=None
    for i,p in enumerate(path):
        a=(path[min(i+1,len(path)-1)]-path[max(i-1,0)]).normalized()
        if norm is None:norm=a.orthogonal()
        norm=(norm-a*a.dot(norm)).normalized();other=a.cross(norm)
        radius=r[i] if isinstance(r,list) else r
        rows.append([point(p+radius*(norm*cos(j*2*pi/n)+other*sin(j*2*pi/n)),c[i] if isinstance(c,list) else c) for j in range(n)])
    loft(rows)

def ring(y,z,ry,rz,r,c=GOLD,x=0,start=0,end=2*pi,n=20):
    pipe([(x,y+ry*cos(a),z+rz*sin(a)) for a in np.linspace(start,end,n+1)],r,c)

def cab(y,z,r,deep,aspect=1,n=8,tone=None):
    # Faceted inset on both sides. The gold collet is visible in profile.
    for side in (1,-1):
        turned([(side*a,b,c) for a,b,c in [(0,r*.74,COPPER),(deep*.74,r,GOLD),
               (deep*.90,r*.89,PALE),(deep*.94,r*.69,INK),(deep,r*.66,tone or enamel),
               (deep+r*.27,r*.28,glow),(deep+r*.29,r*.16,WHITE)]],
               n,y=y,z=z,axis=0,flat=aspect)

def leaf(path,depth=15,direction=2,offset=0,tint=None,gilt=False):
    # Section across a forged blade. Continuous ridge, two stepped grind lines, narrow bright edges.
    profile=[(-1,.045,PALE if gilt else WHITE),(-.71,.53,GOLD if gilt else ICE),
             (-.67,.53,COPPER if gilt else DARK),(-.12,.94,tint or metal),(0,1,PALE if gilt else WHITE),
             (.14,.94,COPPER if gilt else DARK),(.72,.52,tint or metal),(.75,.51,PALE if gilt else ICE),
             (1,.045,PALE if gilt else WHITE)]
    rows=[]
    for y,z,w in path:
        d=min(depth,w*.7)
        row=[]
        for side in (-1,1):
            for t,k,c in (profile if side==1 else reversed(profile)):
                row.append(point((offset+side*d*k,y+(t*w if direction==2 else 0),z+(t*w if direction==1 else 0)),c))
        rows.append(row)
    loft(rows)

def wing(y,z,side,w,h,mode,depth=12,gilt=True,offset=0):
    # swept feather, square horn, recurved moon, fork, teardrop or straight prong
    contours=[
      [(0,0,.43),(.37,.1,1),(.74,.42,.68),(1,1,.03)],
      [(0,0,.56),(.55,0,.58),(.68,.25,.95),(.92,.54,.9),(1,1,.15)],
      [(0,0,.5),(.52,.12,.9),(1,.42,.82),(.89,.77,.41),(.60,1,.03)],
      [(0,0,.52),(.4,.23,1),(.62,.52,.38),(1,1,.03)],
      [(0,0,.32),(.32,.2,.75),(.68,.47,1),(.90,.71,.62),(1,1,.04)],
      [(0,0,.8),(.27,.41,.78),(.8,.66,.78),(1,1,.04)]]
    leaf([(y+side*w*a,z+h*b,max(.65,min(50,max(12,w*.205))*r)) for a,b,r in contours[mode%6]],
         depth,1,offset,enamel if not gilt else GOLD,gilt)

def knot(y,z,w,length,colour,side=1,move=False):
    k=len(pts)
    for i in range(3):
        dx=(i-1)*w*.36
        pipe([(0,y,z),(dx,y+side*w*.55,z-length*.32),(dx*1.35,y+side*(w*1.2+dx),z-length*.73),
              (dx*.55,y+side*w*1.55+dx*1.8,z-length*(1-i*.055))],
              [w*.21,w*.26,w*.31,1],[GOLD,colour,colour,glow],5)
    if move:
        for i in range(k,len(pts)):
            weights[i]=(3+style,min(255,round(255*max(0,(z-pts[i][2])/length)**1.6)))

def haft(bottom,top,r,grip=100):
    turned([(bottom,r*.54,INK),(bottom+48,r*1.05,base),(bottom+64,r,enamel),
            (-grip,r*.92,base),(grip,r*.95,base),(top-60,r,enamel),(top,r*1.13,DARK)],10)
    for z in [bottom+40,bottom+72,-grip,grip,top-48,top-13]:
        band(z,r*1.19,14 if z!=top-13 else 26,8)
    turned([(-grip,r*1.045,LEATHER),(grip,r*1.05,base)],10)
    for i in range(7):
        a=-grip+(i+.5)*(2*grip/7)
        turned([(a-5,r*1.055,INK),(a+1,r*1.10,enamel if i%3 else GOLD),(a+5,r*1.07,base)],8)
    for j in range(3):
        a=j*2*pi/3
        pipe([(cos(a)*r,sin(a)*r,z) for z in [bottom+76,-grip-12]],2.35,GOLD,4)

def spearhead(z0,z1,r,mode):
    shape=[
        [(0,.45),(.27,1),(.75,.37),(1,.012)],[(0,.65),(.12,.96),(.49,.84),(.64,1),(1,.01)],
        [(0,.26),(.28,.5),(.56,1),(.79,.64),(1,.01)],[(0,.46),(.12,1),(.33,.68),(.46,.89),(1,.01)],
        [(0,.81),(.3,.82),(.75,.68),(1,.01)],[(0,.64),(.19,1),(.28,.56),(.65,.86),(1,.01)]][mode%6]
    leaf([(0,z0+t*(z1-z0),max(.8,r*w)) for t,w in shape],18)
    for side in (-1,1):
        pipe([(side*18.6,0,z0+t*(z1-z0)) for t in [.03,.31,.65]],[3,6,1],GOLD,5)

def sword():
    # Breaker / frost / moon / spring; vermilion / citadel / dew / wine;
    # dragon / tide / dawn / youth; extinction / eons / river of stars / eternity.
    length,width,sweep,pointness,guard,rise,shape=([
        (958,57,0,.75,151,64,1),(910,69,0,.85,170,-37,5),(984,43,0,.88,133,94,2),(901,50,0,.72,125,52,4),
        (997,63,0,.83,184,120,0),(898,79,0,.92,157,38,1),(964,47,0,.69,159,-81,2),(939,55,0,.81,120,72,3),
        (979,59,0,.82,178,97,3),(940,74,0,.84,197,-52,2),(993,52,0,.71,149,137,4),(917,62,0,.9,145,107,0),
        (1002,83,0,.78,196,142,1),(974,73,0,.89,204,75,5),(988,56,0,.81,178,-74,0),(960,64,0,.72,177,116,2)
    ] if style==0 else [
        (910,73,150,.80,134,53,3),(875,97,85,.89,160,-47,1),(889,56,235,.82,112,64,2),(935,63,108,.75,131,-60,4),
        (864,103,178,.77,155,72,1),(903,78,78,.93,142,26,5),(939,67,129,.86,170,115,0),(875,74,231,.68,124,-70,2),
        (936,69,73,.84,183,-59,5),(891,96,125,.72,170,87,3),(807,102,297,.73,119,95,2),(933,61,194,.86,148,65,4),
        (911,112,108,.91,204,80,3),(961,84,64,.94,161,122,1),(857,88,243,.68,180,-92,0),(950,81,149,.79,174,72,5)
    ])[variant]
    # A continuous fullered spine even on the narrow blades.
    def curve(t):return sweep*(.67*t**2.5+.33*t**9)
    def Z(t):return 114+t*length
    profile=[(0,.90),(.07,1),(.16,[.76,1,.81,.91][focus]),(.32,[.76,.90,.84,.83][rank-1]),
             (.55,[.89,.78,.64,.95][variant%4]),(pointness,.63+(.37 if style else 0)),
             ((pointness+1)*.5,.37+(.38 if style else 0)),(.98,.11+(.16 if style else 0)),(1,.013)]
    leaf([(curve(t),Z(t),w*width) for t,w in profile],19 if style else 16)
    for side in [-1,1]:
        x=side*(19 if style else 16)
        for sign in [-1,1]:
            pipe([(x,curve(t)+width*sign*off,Z(t)) for t,off in [(.03,0),(.11,.29),(.19,.11),(.22,0),(.41,0)]],
                 [3,3,2,3,.6],PALE,5)
        pipe([(x,curve(t),Z(t)) for t in [.04,.11,.18,.25,.52,.65]],[3,width*.15,5,4,2,.4],enamel,6)
        wing(0,101,side,guard,rise if side<0 or not style else -rise*.77,shape,20)
        if rank>=2:wing(0,104,side,guard*.71,-rise*.81,shape+1,18,False)
        if rank==4:wing(0,116,side,guard*.60,abs(rise)*1.7,shape+3,16)
    if style:
        for i in range([1,3,0,2][focus]):
            t=.37+.09*i
            ring(curve(t)+width*.86,Z(t),20,27,5.5,PALE,n=12)
        if rank>=3:
            for i in range(3):
                t=.55-.09*i
                wing(curve(t)+width*.53,Z(t),1,58-7*i,55,0,8,False)
    elif variant in [2,5,8,11,13,14,15]:
        ring(0,135,guard*.61,64+5*rank,8,GOLD,n=24)
    haft(-173,111,25,79)
    # Over-under cord on the grip and a separate gilt blade collar. These facets
    # catch a highlight during the turntable even when the blade faces away.
    for sign in (-1,1):
        pipe([(27*cos(a),27*sin(a),sign*(a/pi-4)*18) for a in np.linspace(0,8*pi,41)],
             2.6,PALE if sign==1 else enamel,6)
    turned([(119,22,COPPER),(123,24,PALE),(148,22,GOLD),(152,21,PALE),(157,19,base)],
           12,flat=width/21)
    for sign in (-1,1):
        pipe([(sign*23,0,137),(sign*19,0,180),(sign*15,0,214)],[7,10,.5],enamel,6)
    turned([(-209,8,PALE),(-180,41,GOLD),(-158,33,base),(-149,32,GOLD)],6+focus)
    cab(0,107,51 if style else 46,33,1.13,4+2*(variant%3))
    cab(0,-176,30,35,1,6)
    knot(0,-202,27,143,enamel,1 if style else -1,True)
    return (0,sweep,Z(1))

def pole():
    # tip length, belly, left and right wing span, hooks
    L,W,A,B,mode=([
        (340,66,83,83,0),(280,83,129,129,1),(399,48,79,79,2),(300,57,104,104,4),
        (331,81,128,128,3),(267,74,165,165,5),(304,58,118,118,1),(365,53,112,112,0),
        (352,86,151,151,5),(281,98,134,134,1),(393,55,160,160,2),(369,78,144,144,4),
        (395,93,146,146,3),(318,88,178,178,1),(390,73,174,174,2),(324,79,145,145,0),
        (383,89,179,179,3)
    ] if style==2 else [
        (295,56,49,214,2),(319,59,167,167,5),(342,48,66,210,0),(317,62,176,176,4),
        (282,77,159,235,3),(286,85,203,203,1),(361,62,94,241,2),(324,61,184,184,0),
        (345,65,206,206,3),(290,88,114,255,5),(395,59,179,231,2),(347,68,210,210,4),
        (385,72,228,228,0),(360,87,169,264,1),(402,70,221,221,2),(353,83,141,273,4)
    ])[min(variant,16)]
    top=1190-L
    haft(-948,top+14,29,124)
    spearhead(top,1190,W,mode)
    turned([(-997,3,WHITE),(-920,40,metal),(-890,30,GOLD)],8)
    for side,width in [(-1,A),(1,B)]:
        if style==3:
            height=[184,141,233,101][focus]
            wing(0,top-25,side,width,height*.66,mode,22,True)
            y=side*width*.92
            if mode in [0,2,3,4]:
                leaf([(y*.65,top-128,1),(y*.97,top-36,31),(y,top+47,55),
                      (y*.95,top+height*.65,43),(y*.62,top+height,1)],18)
            else:
                leaf([(y*.94,top-53,1),(y,top+61,54),(y,top+height,42),(y*1.19,top+height+71,1)],17)
            wing(0,top-77,side,width,-40-(mode%3)*42,mode+3,16,False)
        else:
            wing(0,top,side,width,[-87,66,134,-119,223][focus],mode,16)
            if rank>1 or myth:wing(0,top,side,width*.73,90 if focus==0 else -87,mode+1,14,False)
        knot(24*side,top-52,28,190+30*rank,enamel,side)
    cab(0,top+6,51,42,1.33,4 if focus==0 else 6)
    if rank>1 or myth:ring(0,top+5,A*.64,93,7,PALE)
    if myth:
        # Paired antler tines, inverse scales and a rain pearl.
        for s in [-1,1]:
            pipe([(0,0,top),(0,105*s,top+44),(0,96*s,top+156),(0,153*s,top+269)],
                 [29,22,14,1],[COPPER,GOLD,GOLD,PALE],10)
            for i in range(3):wing(95*s,top+92+i*35,s,77-i*13,58,0,10)
        for i in range(5):cab(0,top-99-i*46,31,34,1.42,4)
    return (0,0,1190)

def heavy():
    # Double crescent, single thunder axe, poll hooks and temple hammers.
    shaft=550 if style==4 else 516
    haft(-696,shaft,33,125)
    band(-674,46,46)
    if style==4:
        span,other,up,down,mode=[
          (343,103,186,228,0),(284,284,142,174,1),(322,166,170,216,2),(268,268,218,120,3),
          (383,104,206,303,4),(310,310,181,199,1),(321,229,174,159,3),(352,128,143,251,5),
          (337,337,243,263,0),(383,181,195,284,1),(364,85,228,296,2),(326,326,169,248,4),
          (404,188,225,302,3),(361,361,171,252,5),(324,324,257,211,2),(393,242,172,300,4),
          (389,389,245,294,2)][16 if myth else variant]
        for s,w in [(-1,span),(1,other)]:
            if w<205:
                wing(0,485,s,w,118,mode,38)
                continue
            c=491
            # Radial bevels flow along the full curved cutting edge.
            path=[]
            for t in np.linspace(-1,1,13):
                edge=w*(1-(.11+.045*(mode%3))*t*t)
                inside=w*(.38+(.55 if mode%2==0 else .42)*abs(t)**1.55)
                if mode in [1,4]:inside+=26*sin(3*pi*t)
                path.append((s*(edge+inside)*.5,c+t*(down if t<0 else up),max(1,(edge-inside)*.5)))
            leaf(path,36)
            pipe([(0,s*w*.64,c-87),(0,s*w*.47,c),(0,s*w*.68,c+94)],[15,27,12],GOLD,9)
            wing(0,c,s,w*.77,-down*.6,mode,36,False)
            wing(0,c,s,w*.76,up*.63,mode+1,32)
            if rank>=3 or myth:wing(0,c+28,s,w*.48,up,mode+3,23,True)
            if myth:
                ring(s*169,c,123,149,11,PALE)
                for i in range(5):
                    a=(i-2)*.53
                    cab(s*(154+102*cos(a)),c+139*sin(a),19,42,1,5)
        cab(0,490,94,76,1.23,4+2*(rank%3))
        if myth:
            ring(0,490,176,176,15,GOLD,n=32)
            ring(0,490,140,140,8,PALE,n=32)
            spearhead(550,785,68,4)
            for s in [-1,1]:cab(0,490+s*45,23,102,1,8,INK if s==1 else PALE)
        return (0,-span*.94,491+up*.77)
    n,reach,radius,crest=[
        (8,245,145,1),(4,268,172,0),(12,226,152,2),(8,197,164,3),
        (6,264,144,3),(8,286,179,2),(10,228,185,0),(5,255,147,1),
        (7,281,169,3),(4,265,192,2),(12,201,190,1),(8,239,158,0),
        (6,264,190,1),(4,293,178,3),(10,234,166,2),(12,186,196,3)][variant]
    z=469
    turned([(-reach*.91,radius*.79,base),(-reach*.6,radius*.77,enamel),(0,radius*1.02,base),
            (reach*.6,radius*.77,enamel),(reach*.91,radius*.79,base)],n,z=z,axis=1,phase=.5)
    for s in [-1,1]:
        turned([(s*reach*t,radius*k,c) for t,k,c in [(.46,.94,COPPER),(.51,1,PALE),(.59,.97,GOLD),
             (.65,.84,INK),(.77,.91,metal),(.81,1,GOLD),(.95,1,PALE),(1,.91,DARK),(1.02,.71,metal)]],
             n,z=z,axis=1,phase=.5)
        for i in range(n):
            a=2*pi*i/n
            x=cos(a)*radius*.82;h=sin(a)*radius*.82
            pipe([(x,s*reach*.42,z+h),(x*1.23,s*reach*.65,z+h*1.23),(x*1.18,s*reach*.83,z+h*1.18)],10,GOLD,5)
        if crest:wing(0,z+83,s,54+26*crest,117+18*rank,crest,23)
    cab(0,z,radius*.58,radius*1.08,1,n)
    if crest==3:ring(0,z,140,207,13)
    return (0,-reach*1.02,z+radius*.43)

def glove():
    # Hand sockets use one rig unit per 2.5 mm. Local -Z points towards the knuckles.
    n,reach,flange,claw,gem=[
      (6,98,67,13,4),(8,125,78,0,8),(10,87,59,32,6),(7,112,72,0,5),
      (6,121,72,39,6),(4,136,85,0,4),(9,126,63,23,8),(8,102,67,14,5),
      (7,131,80,43,4),(6,144,91,12,6),(10,95,66,30,8),(8,129,75,0,5),
      (5,137,87,28,4),(8,152,88,0,8),(12,140,73,50,6),(9,124,78,16,5)][variant]
    turned([(-72,31,base),(-61,49,LEATHER),(-39,60,base),(-17,57,base),(12,44,LEATHER),
            (38,49,base),(reach-11,flange-4,enamel),(reach,flange,base)],n,flat=.85)
    for i in range(rank+1):
        t=i/(rank+1)
        zz=15+(reach-18)*t
        r=48+(flange-47)*t
        turned([(zz,r+5,GOLD),(zz+6,r+7,PALE),(zz+9,r+6,COPPER),
                (zz+19,r+9,enamel),(zz+25,r+7,base)],n,flat=.9)
    band(reach,flange+6,18,n,flat=.89)
    for side in [-1,1]:
        wing(0,25,side,flange*.93,reach*.75,variant%6,13,True,side*31)
        for dx in [-1,1]:
            pipe([(side*29,dx*30,14),(side*43,dx*40,reach*.62),
                  (side*flange*.74,dx*flange*.65,reach+17+focus*7)],[10,13,2],GOLD,6)
    cab(0,45,36,flange*.94,1.14,gem)
    for i in range(4):
        x=(i-1.5)*29;length=81+(1 if i in (1,2) else -1)*6
        turned([(-length-claw,2 if claw else 13,ICE),(-length,16,PALE),(-length+7,18,GOLD),
                (-54,18,metal),(-32,16,enamel),(-22,12,base)],6,x=x,flat=1.36)
    band(-21,61,13,n,flat=.92)
    return (0,0,-87-claw)

def staff():
    radius,shape,sides,core,mode=[
        (139,0,0,55,0),(134,1,4,81,1),(153,2,6,52,2),(141,3,5,59,4),
        (162,4,3,51,0),(159,1,8,93,5),(182,0,0,46,2),(144,3,8,58,3),
        (174,4,5,66,1),(151,1,6,55,5),(174,2,7,61,0),(157,3,4,81,4),
        (181,4,7,70,3),(183,1,4,98,2),(192,2,8,58,5),(178,3,10,67,4),
        (195,5,6,83,2)][16 if myth else variant]
    z=743
    haft(-863,z-radius+24,30,115)
    turned([(-885,5,WHITE),(-833,53,GOLD),(-788,32,base)],6)
    cab(0,z,core,core*.71,1.25 if shape==1 else 1,4 if shape==1 else 8)
    ring(0,z,core*1.10,core*1.16,6,PALE)
    if shape==0:
        # Crescent, suspended crystal and two pointed ends.
        leaf([(0,z-radius,4),(-radius*.65,z-radius*.68,32),(-radius*.89,z,43),
              (-radius*.74,z+radius*.76,25),(0,z+radius*1.17,1)],22,tint=GOLD,gilt=True)
        ring(0,z,radius*.75,radius*.93,10,enamel,start=pi*1.52,end=pi*2.36)
    elif shape==1:
        ring(0,z,radius,radius,17,GOLD,n=sides)
        ring(0,z,radius*.78,radius*.78,9,glow,n=sides)
        spearhead(z+radius-24,z+radius+78,30,mode)
    elif shape==2:
        ring(0,z,radius*.77,radius*.78,12,enamel)
        for i in range(sides):
            a=2*pi*i/sides
            cab(cos(a)*radius*.83,z+sin(a)*radius*.81,24,21,1,6)
        ring(0,z,radius,radius,6,PALE)
    elif shape==3:
        for i in range(sides):
            a=2*pi*i/sides
            ring(69*cos(a),z+69*sin(a),radius*.54,radius*.55,8,GOLD if i%2 else enamel,n=10)
    elif shape==4:
        for i in range(sides):
            a=2*pi*i/sides+pi*.5


            pipe([(0,k*cos(a+.27*t),z+k*sin(a+.27*t)) for t,k in enumerate([core*.75,radius*.57,radius*.92,radius*1.19])],
                 [11,26,20,1],[COPPER,GOLD,enamel,PALE],8)
    else:
        # Xuanwu, six shell panels surrounded by a double wave and serpent.
        ring(0,z,radius*.91,radius*.94,16,GOLD,n=6)
        for i in range(6):
            a=2*pi*i/6
            cab(cos(a)*117,z+sin(a)*117,46,38,1,6)
        pipe([(34*sin(a*2),radius*cos(a),z+radius*sin(a)) for a in np.linspace(-pi*.52,pi*1.24,32)],
             [12+8*sin(i*.19)**2 for i in range(32)],enamel,9)
        cab(-151,z-114,30,38,1,6)
    for s in (-1,1):
        wing(0,z-radius-12,s,radius*.91,radius*.72,mode,20,True)
        if rank>1 or myth:wing(0,z-radius-39,s,radius*1.17,radius*.64,mode+2,13,False)
        knot(s*radius*.57,z-radius+14,23,152+rank*20,enamel,s)
    cab(0,z-radius-27,43,41,1.26,6)
    return pts[max(range(len(pts)),key=lambda i:pts[i][2])]

def bow():
    # The four bodies share the nock coordinates, never a screen-space stretch.
    flare,belly,draw,width,hook=[
        (84,92,130,31,0),(123,74,125,43,1),(133,117,156,26,2),(79,82,95,32,4),
        (148,125,168,43,0),(91,104,95,49,1),(108,68,150,34,2),(159,139,123,29,3),
        (158,96,145,48,3),(114,79,90,56,5),(166,140,155,34,2),(117,104,143,46,4),
        (177,153,173,44,0),(87,119,112,61,1),(147,78,179,40,2),(137,154,145,51,4),
        (179,139,157,51,0)][16 if myth else variant]
    turned([(-168,24,GOLD),(-122,30,base),(100,27,base),(168,32,GOLD)],10)
    for j in range(-4,5):band(j*26,31,11,8)
    for s in [-1,1]:
        k=len(pts)
        path=[(0,111,27),(-26,168,width),(-belly*.82,255,width*1.09),(-belly,336,width),
              (-belly*.88,425,width*.74),(-54,512,width*.67),(draw*.34,607,width*.72),
              (draw*.30,663,width*.6),(-15,718,17),(-70,748,11)]
        leaf([(y,s*z,w) for y,z,w in path],20,tint=enamel)
        pipe([(0,y,s*z) for y,z,w in path],[max(9,w*.51) for y,z,w in path],base,8)
        for sign in [-1,1]:
            pipe([(0,y+sign*w*.84,s*z) for y,z,w in path],[6,9,10,8,6,6,6,5,6,5],GOLD,6)
        wing(-11,s*156,-1,flare,s*(138 if hook%2 else 209),hook,15)
        wing(-belly*.78,s*287,-1,flare*.75,s*(108+rank*20),hook+2,15,False)
        if rank>=3 or myth:wing(-belly*.88,s*425,-1,flare*.81,s*130,hook,15)
        cab(-belly*.91,s*309,width*.96,32,1.42,4+focus%3*2)
        cab(-18,s*163,31,29,1.47,6)
        if myth:
            for j in range(4):
                wing(-belly*.76,s*(248+51*j),-1,222-27*j,s*(81+13*j),0,18,j%2==0)
            ring(-belly-32,s*325,87,87,10,PALE)
            cab(-belly-32,s*325,54,42,1,12,'ff761b')
        for i in range(k,len(pts)):
            weights[i]=(0 if s<0 else 2,round(255*min(1,max(0,(abs(pts[i][2])-124)/610))**1.8))
    k=len(pts)
    pipe([(0,-70,-748),(0,153,0),(0,-70,748)],4.3,PALE,8)
    for i in range(24):weights[k+i]=(i//8,255)
    return (-41,-160,36)

def motion():
    # Reuse only the integrated skeleton, arrow and measured control trajectories.
    # No previous weapon meshes are shipped in this bank.
    raw=(ROOT/'Data/HeldModels.wxa').read_bytes()
    assert raw[:6]==b'WXHB03'
    f=io.BytesIO(zlib.decompress(raw[6:]))
    rig=f.read(96*8*464*16+(4*160+4*16+4*24)*48+8*64*12)
    controls=np.zeros((4,16,5,4),'<f4')
    for _ in range(16):
        k,n,m,v,c=struct.unpack('<5i',f.read(20))
        xyz=np.frombuffer(f.read(n*12),'f').reshape(-1,3)
        indices=f.read(m*2)
        for _ in range(c):
            f.read(4);color=f.read(n*3)
        if k==50:
            arrow=struct.pack('<ii',n,m)+xyz.tobytes()+indices+color
            continue
        f.read(16*12)
        if not v:continue
        stride=((n+1023)//1024)*1024
        keys=np.frombuffer(f.read(v*16*stride*8),'e').reshape(v,16,stride,4)[:,:,:n,:3].astype('f')
        if k==8:
            controls[:,:,:3,:3]=keys[:,:,-24:].reshape(4,16,3,8,3).mean(3)-np.array([[0,-.070,-.748],[0,.153,0],[0,-.070,.748]])
        if k<2:
            i=xyz[:,2].argmin()
            controls[:,:,3+k,:3]=keys[:,:,i]-xyz[i]
    assert not f.read(1)
    return rig+controls.astype('<f2').tobytes()+arrow

def build():
    global pts,colors,triangles,weights,style,rank,focus,base,enamel,glow,metal,variant,myth
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene=bpy.context.scene
    bpy.context.preferences.filepaths.save_version=0
    material=bpy.data.materials.new('金石与漆 · 顶点色')
    material.use_nodes=True
    tree=material.node_tree
    node=tree.nodes.new('ShaderNodeVertexColor');node.layer_name='Silk'
    bs=tree.nodes.get('Principled BSDF')
    tree.links.new(node.outputs[0],bs.inputs['Base Color'])
    bs.inputs['Metallic'].default_value=.42
    bs.inputs['Roughness'].default_value=.32
    cols=[]
    for form in FORMS:
        col=bpy.data.collections.new(form);scene.collection.children.link(col);cols.append(col)
    data=io.BytesIO()
    entries=[]
    unique=set()
    with (ROOT/'Docs/五境装备全录.csv').open(encoding='utf-8-sig') as f:
        items=[row for row in csv.DictReader(f) if row['部位']=='武器']
    assert len(items)==148
    for row in items:
        name=row['名称'];key=int(row['图鉴编号'])
        rank=REALMS.index(row['境界'])+1;focus=FOCI.index(row['主属性'])
        myth=focus==4
        style=[7,8,2,4][MYTH.index(name)] if myth else next(i for i,s in enumerate(FORMS) if name.endswith(s))
        variant=rank+15 if myth else (rank-1)*4+focus
        base,enamel,glow,metal=PALETTES[variant].split()
        pts=[];colors=[];triangles=[];weights=[]
        tip=[sword,sword,pole,pole,heavy,heavy,glove,staff,bow][style]()
        vertices=np.asarray(pts,dtype='<f4')*.001
        idx=np.asarray(triangles,dtype='<u2')
        assert len(pts)<65535 and np.isfinite(vertices).all()
        assert vertices.tobytes() not in unique
        unique.add(vertices.tobytes())
        a,b,c=vertices[idx].transpose(1,0,2)
        assert (np.linalg.norm(np.cross(b-a,c-a),axis=1)>1e-12).all(),name
        mesh=bpy.data.meshes.new(name)
        mesh.from_pydata(vertices.tolist(),[],triangles);mesh.update()
        assert not mesh.validate(),name
        mesh.materials.append(material)
        attr=mesh.color_attributes.new(name='Silk',type='FLOAT_COLOR',domain='POINT')
        attr.data.foreach_set('color_srgb',np.c_[np.asarray(colors)/255,np.ones(len(pts))].astype('f').ravel())
        obj=bpy.data.objects.new(name,mesh);cols[style].objects.link(obj)
        obj['图鉴编号']=key;obj['主属性']=row['主属性'];obj['境界']=row['境界']
        obj.location=(0,(16 if myth else variant)*1.12,-style*2.7)
        encoded=name.encode('utf8')
        data.write(struct.pack('<iBBBB',key,style,rank,focus,len(encoded))+encoded)
        data.write(struct.pack('<3fii',*(np.array(tip)*.001),len(pts),idx.size))
        data.write(vertices.tobytes()+idx.tobytes()+bytes(np.array(colors,'B'))+bytes(np.array(weights,'B')))
        entries.append([key,name,style,variant,len(pts),len(triangles)])
    motiondata=motion()
    bank=b'WXAR01'+struct.pack('<ii',len(motiondata),len(entries))+zlib.compress(motiondata+data.getvalue(),7)
    (ROOT/'Data/Arsenal.wxa').write_bytes(bank)
    with (OUT/'网格统计.csv').open('w',encoding='utf-8-sig',newline='') as f:
        writer=csv.writer(f);writer.writerow(['编号','名称','形制','式样','顶点','三角面']);writer.writerows(entries)
    bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'百四十八兵.blend'),compress=True)
    print('FORGED',len(unique),len(bank),'bytes',sum(row[-1] for row in entries),'triangles')

build()
