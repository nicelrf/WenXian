"""问仙 · 法修十诀。Blender 4.5 -b --factory-startup --python-exit-code 1 -P Tests/BakeSpellSeals.py
Only the 32 standard map joints. X points left, -Y forward, 400 units/metre.
Each take uses its own time in ms. Frame 15 is always the game's cast release.
"""
from pathlib import Path
from math import sqrt,radians
from mathutils import Vector as V,Matrix as M,Euler
import numpy as np
import zlib

ice,fire,bolt,rain=300,400,600,800
beats=[ice,ice,fire,fire,fire,bolt,bolt,rain,rain,rain]
# Wrist X, forward distance, height and direction, in the actor's frame.
def h(x,y,z,mode):return (x,y,z,mode)
base=([0,20,2,7,2,0],h(-66,116,399,'vert'),h(77,76,345,'low'))
def seq(k,keys):
 w=beats[k]
 return [(0,*base),*keys,(w+420,*base)]
keys=[
# 1 咫尺凝霜，剑指直送
seq(0,[
 (108,[-6,26,2,-12,3,0],h(-87,101,455,'vert'),h(61,108,370,'down')),
 (175,[-5,25,1,-12,2,0],h(-85,107,463,'vert'),h(71,97,367,'down')),
 (300,[22,30,9,24,1,0],h(-34,249,450,'edge'),h(120,13,328,'low')),
 (367,[24,31,9,26,2,0],h(-27,251,447,'edge'),h(123,5,323,'low')),
 (503,[10,23,4,20,3,0],h(-40,176,425,'edge'),h(108,36,329,'low'))]),
# 2 腰际斜挑，左手出冰，右手守印
seq(1,[
 (115,[0,35,7,19,8,-5],h(-32,115,436,'vert'),h(5,112,308,'in')),
 (197,[6,33,6,3,5,-2],h(-43,100,434,'vert'),h(34,164,336,'up')),
 (300,[13,21,3,-29,0,4],h(-67,68,407,'vert'),h(98,211,466,'lift')),
 (375,[14,20,0,-32,0,4],h(-69,64,402,'vert'),h(130,185,493,'lift')),
 (515,[2,17,1,-16,2,1],h(-65,87,381,'vert'),h(158,99,435,'out'))]),
# 3 拇、中指相扣，寸劲弹开
seq(2,[
 (124,[-5,24,1,-5,4,1],h(-110,93,418,'vert'),h(62,76,344,'low')),
 (245,[-8,21,-2,-18,1,3],h(-130,93,473,'vert'),h(75,48,349,'low')),
 (322,[-7,20,-2,-15,0,3],h(-124,98,478,'vert'),h(76,44,348,'low')),
 (400,[7,21,3,7,0,0],h(-96,173,467,'flick'),h(85,35,341,'low')),
 (466,[8,21,3,8,0,0],h(-95,180,468,'flick'),h(89,31,340,'low')),
 (553,[3,20,2,7,1,0],h(-73,150,456,'edge'),h(82,52,342,'low'))]),
# 4 右诀点火，左掌承起
seq(3,[
 (135,[0,25,5,10,9,0],h(-31,130,446,'in'),h(26,112,345,'up')),
 (235,[0,30,6,6,10,0],h(-29,144,414,'dip'),h(24,132,347,'up')),
 (312,[2,22,3,-10,5,0],h(-60,114,453,'vert'),h(28,159,372,'up')),
 (400,[13,19,1,-23,0,1],h(-111,31,427,'vert'),h(44,221,429,'up')),
 (500,[11,17,0,-26,-2,1],h(-122,17,412,'vert'),h(55,225,444,'up')),
 (640,[4,19,0,-11,1,0],h(-108,59,389,'vert'),h(83,151,411,'up'))]),
# 5 两臂收火，掌根同送
seq(4,[
 (110,[-8,32,4,7,7,0],h(-175,69,335,'up'),h(174,60,338,'up')),
 (214,[-16,39,5,7,10,0],h(-66,115,364,'vert'),h(66,106,364,'vert')),
 (293,[-15,35,1,3,6,0],h(-39,104,386,'vert'),h(39,104,386,'vert')),
 (400,[27,40,12,1,4,0],h(-43,226,416,'push'),h(43,225,415,'push')),
 (475,[30,41,13,2,4,0],h(-55,231,415,'push'),h(55,232,414,'push')),
 (602,[11,27,4,5,5,0],h(-106,147,397,'push'),h(106,147,397,'push'))]),
# 6 一手定向，一手高引再折下
seq(5,[
 (163,[0,21,1,2,4,0],h(-40,113,440,'vert'),h(53,145,365,'down')),
 (340,[-7,14,-3,-12,-10,6],h(-127,64,581,'sky'),h(38,196,426,'edge')),
 (451,[-10,14,-5,-15,-9,5],h(-129,35,620,'sky'),h(42,205,437,'edge')),
 (524,[0,22,1,5,-2,2],h(-122,131,557,'lift'),h(59,150,398,'down')),
 (600,[16,41,13,21,8,-2],h(-58,216,377,'dip'),h(79,86,372,'vert')),
 (677,[20,44,14,24,9,-3],h(-56,202,329,'dip'),h(80,80,370,'vert')),
 (805,[11,26,6,15,5,0],h(-83,144,339,'down'),h(71,87,364,'vert'))]),
# 7 从两翼向中收，双指合峰
seq(6,[
 (169,[-6,21,-3,-7,1,-3],h(-160,64,499,'vert'),h(128,79,341,'up')),
 (305,[-15,17,-5,0,-3,0],h(-202,84,464,'vert'),h(203,85,462,'vert')),
 (434,[-9,24,1,4,6,0],h(-86,122,372,'in'),h(86,122,372,'in')),
 (533,[0,34,5,3,10,0],h(-33,130,381,'vert'),h(33,130,381,'vert')),
 (600,[2,27,1,0,4,0],h(-35,126,443,'join'),h(35,126,443,'join')),
 (696,[2,26,1,0,2,0],h(-35,125,441,'join'),h(35,125,441,'join')),
 (773,[1,24,2,2,4,0],h(-46,125,423,'join'),h(46,125,423,'join')),
 (876,[0,23,2,2,5,0],h(-57,121,408,'vert'),h(59,114,405,'vert'))]),
# 8 两袖交叠，再横分火云
seq(7,[
 (174,[0,29,6,11,9,1],h(-34,96,400,'vert'),h(45,117,360,'up')),
 (355,[-9,30,1,17,6,1],h(27,143,407,'in'),h(-22,119,342,'in')),
 (506,[-12,23,-3,11,0,1],h(35,126,483,'in'),h(-32,119,413,'in')),
 (627,[-10,20,-5,8,-3,1],h(30,124,489,'in'),h(-31,118,420,'in')),
 (728,[0,14,-4,2,-5,0],h(-121,112,508,'out'),h(107,132,473,'out')),
 (800,[3,16,-3,0,-4,0],h(-236,34,479,'wing'),h(236,35,478,'wing')),
 (899,[3,17,-1,1,0,0],h(-233,21,445,'wing'),h(233,25,445,'wing')),
 (1028,[1,23,2,1,5,0],h(-177,68,357,'low'),h(177,73,356,'low'))]),
# 9 双手托举，沉肩下按
seq(8,[
 (190,[1,39,9,0,10,0],h(-43,104,315,'up'),h(43,104,315,'up')),
 (353,[-4,25,1,0,0,0],h(-55,135,435,'up'),h(55,135,435,'up')),
 (504,[-11,14,-7,0,-12,0],h(-136,81,588,'lift'),h(136,81,588,'lift')),
 (606,[-14,14,-9,0,-12,0],h(-143,65,591,'lift'),h(143,65,591,'lift')),
 (694,[-3,22,-2,0,-3,0],h(-125,135,525,'push'),h(125,135,525,'push')),
 (800,[19,49,14,0,12,0],h(-75,181,335,'down'),h(75,181,335,'down')),
 (883,[21,52,15,0,12,0],h(-78,159,308,'down'),h(78,159,308,'down')),
 (1039,[7,32,8,5,7,0],h(-115,102,336,'low'),h(110,103,338,'low'))]),
# 10 右手画弧，左掌切落
seq(9,[
 (146,[0,23,2,8,4,0],h(-37,112,435,'vert'),h(37,112,403,'vert')),
 (315,[-6,36,7,27,8,6],h(-24,154,326,'in'),h(140,58,411,'vert')),
 (483,[-10,23,-3,3,0,-7],h(-215,62,450,'out'),h(63,113,461,'vert')),
 (641,[-14,15,-8,-26,-8,8],h(-146,13,592,'sky'),h(39,170,493,'push')),
 (727,[0,18,0,-32,-2,9],h(-143,3,593,'sky'),h(56,201,448,'down')),
 (800,[11,37,9,-33,7,11],h(-169,-16,521,'out'),h(95,178,316,'dip')),
 (894,[12,39,10,-32,8,12],h(-181,-19,500,'out'),h(106,161,305,'dip')),
 (1034,[4,30,5,-14,5,4],h(-160,43,427,'vert'),h(89,119,328,'low'))])
]


T=M.Translation
def R(x=0,y=0,z=0):return Euler(tuple(radians(a) for a in (x,y,z)),'XYZ').to_matrix().to_4x4()
def turn(p,x=0,y=0,z=0):return T(p)@R(x,y,z)@T(-p)
def proj(a,b,c,d):return T(c)@(b-a).rotation_difference(d-c).to_matrix().to_4x4()@T(-a)
def soft(t):
 t=min(1,max(0,t))
 return t*t*(3-2*t)
def direction(mode,s):
 return V({'vert':(-.14*s,-.25,1),'join':(-.61*s,-.07,1),'sky':(.1*s,-.15,1),
   'edge':(-.07*s,-1,.04),'up':(-.23*s,-1,.11),'low':(.33*s,-.64,-.7),
   'lift':(.16*s,-.87,.63),'down':(-.06*s,-1,-.07),'in':(-.83*s,-.45,.27),
   'out':(.89*s,-.39,.46),'wing':(s,-.18,.01),'push':(.25*s,-.34,1),
   'flick':(-.2*s,-1,.32),'dip':(-.18*s,-.7,-.68)}[mode]).normalized()
def path(seq,t):
 i=min(len(seq)-2,max(0,sum(f[0]<=t for f in seq)-1))
 a,b,c,d=[seq[max(0,min(k,len(seq)-1))] for k in (i-1,i,i+1,i+2)]
 length=c[0]-b[0];u=min(1,max(0,(t-b[0])/length));v=soft(u)
 def pt(key):return np.array([*key[1],*key[2][:3],*key[3][:3]],float)
 def tangent(a,b,c):
  x,y,z=map(pt,(a,b,c))
  return np.where((y-x)*(z-y)>0,(z-x)/(c[0]-a[0]),0)
 vals=pt(b)*(1-v)+pt(c)*v+u*(1-u)*length*((1-u)*tangent(a,b,c)-u*tangent(b,c,d))
 hands=[]
 for j,s in [(2,-1),(3,1)]:
  rotation=direction(b[j][3],s).slerp(direction(c[j][3],s),v)
  x,y,z=vals[6+(j-2)*3:9+(j-2)*3];hands.append((V((x,-y,z)),rotation))
 return vals[:6],hands
def bend(a,c,m,n,pole):
 line=(c-a).normalized();span=(c-a).length;along=(m*m+span*span-n*n)/(2*span)
 pole=(pole-line*pole.dot(line)).normalized()
 return a+line*along+pole*sqrt(max(0,m*m-along*along))

def sample(rig,seq,t):
 j=rig//2;closed=rig%2
 h,b,d=[(.951,1.008,.995),(.935,.965,.995),(1.,1.,1.),(1.,1.,1.)][j]
 def joint(x,y,z):return V((x*b,y*d,z*h))
 (advance,drop,lean,yaw,nod,roll),hands=path(seq,t)
 old,_=path(seq,max(0,t-88));lag=(lean-old[2])*.63+(advance-old[0])*.17
 lag*=soft((seq[-1][0]-t)/140)
 if j<2:lean+=2;nod+=2
 P=T((0,-advance*h,-drop*h))@turn(joint(0,0,326),0,0,.32*yaw)
 mid=joint(0,0,376);C=T(P@mid)@R(lean,roll,yaw)@T(-mid)
 neck=joint(0,0,491);N=T(C@neck)@R(.5*lean+.5*nod,.55*roll,.39*yaw)@T(-neck)
 at=V((0,0,508*h+11));head=T(N@at)@R(nod,.2*roll,.13*yaw)@T(-at)
 line=V((0,69,508*h+52))
 hair=head@turn(line,-.56*nod+lag*.54,-.19*lag,-.26*yaw)
 tip=hair@turn(line+V((0,7,-100)),-.18*nod+lag*.43,.16*lag,-.27*yaw)
 bones=[M.Identity(4),P,C,N,head,head,hair,tip]
 for s,(dest,aim) in zip([-1,1],hands):
  A,E,W=joint(s*64,0,463),joint(s*83,0,377),joint(s*96,-4,294)
  shoulder=C@A;m=(E-A).length;n=(W-E).length
  to=dest*h;line=to-shoulder
  if line.length>m+n-1:to=shoulder+line.normalized()*(m+n-1)
  pole=V((s*.98,.2,-.85))
  if line.z>30:pole.y+=min(1,(line.z-30)/80)*.72
  elbow=bend(shoulder,to,m,n,pole)
  upper=proj(A,E,shoulder,elbow)
  fore=proj(elbow,upper@W,elbow,to)@upper
  # Turn only the existing rigid hand. Sleeves follow the forearm.
  start=(fore@joint(s*100,-9,250)-to).normalized()
  palm=start.slerp(aim,min(1,radians(70)/max(.001,start.angle(aim))))
  hand=proj(to,to+start,to,to+palm)@fore
  assert (hand@W-to).length<.001
  bones.extend([upper,fore,hand])
  A,B,Q=joint(s*32,0,335),joint(s*43,-2,196),joint(s*(44 if j%2 else 50),0,41)
  F=T(joint(s*15,s*62,0))@turn(Q,0,0,15 if s>0 else -12)
  hip=P@A;foot=F@Q;knee=bend(hip,foot,(A-B).length,(B-Q).length,V((s*.41,-1,0)))
  thigh,shin=proj(A,B,hip,knee),proj(B,Q,knee,foot)
  bones.extend([thigh,shin,F])
  for sign in [-1,1]:
   if closed:
    offs=min(-12*h,(knee-B).y-10*h) if sign<0 else max(22*h,(knee-B).y*.4+10*h)
    bones.extend([T((s*8*b,offs,-drop*h*.53))@turn(B,0,0,yaw*.06),
                  T(joint(s*15,(73 if sign<0 else 96)*sign+lag*.51,10))])
   else:
    bones.extend([T(joint(s*5,sign*7,3))@thigh,T(joint(s*6,sign*11+lag*.61,8))@shin])
  silk=joint(s*101,29,297)
  bones.append(T(fore@silk)@R(4+lag,-6*s,0)@T(-silk))
 cape=C@turn(joint(0,52,453),-lean*.7+lag*.6+8,1,-yaw*.59)
 bones.extend([cape,cape@turn(joint(0,76,295),lag*.52+5,.3*lag)])
 assert len(bones)==32
 return [list(row) for bone in bones for row in list(bone)[:3]]+[[0,0,0,0]]

data=np.zeros((8,10,24,97,4),'<f4')
for r in range(8):
 for k,(w,seq) in enumerate(zip(beats,keys)):
  for f in range(24):
   t=w*f/15 if f<=15 else w+(f-15)*420/8
   data[r,k,f]=sample(r,seq,t)
  assert np.allclose(data[r,k,0],data[r,k,-1])
 assert len({m.tobytes() for m in data[r,:,15]})==10
assert np.isfinite(data).all()
dest=Path(__file__).resolve().parents[1]/'Data/SpellSeals.wxa'
dest.write_bytes(b'WXSS01'+zlib.compress(data.tobytes(),9))
print('SpellSeals',data.shape,dest.stat().st_size)
