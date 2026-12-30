"""Blender 4.5: blender -b --factory-startup --python-exit-code 1 -P Tests/BakeRoadTalk.py

Use the shipped stride data as the source of every moving joint. Only the
upper body is stored. Feet, knees, robe panels and pelvis always remain in
the original gait. Units, bone names and axes match the 400 units/m rig.
"""
from pathlib import Path
from math import radians, sqrt
from mathutils import Vector as V, Matrix as M, Euler
import numpy as np
import struct, zlib

data=Path(__file__).resolve().parents[1]/'Data'
with (data/'Strides.wxa').open('rb') as f:
    assert f.read(6)==b'WXST01'
    def packet():return zlib.decompress(f.read(struct.unpack('<I',f.read(4))[0]))
    packet()
    walk=np.frombuffer(packet(),'<f4').reshape(16,120,97,4)[8:,:48,:96].reshape(8,48,32,3,4)

# Chest, neck, head, eyelids, hair, both arms, silk drapes and cape.
upper=[2,3,4,5,6,7,8,9,10,18,19,20,21,29,30,31]
assert np.array_equal(walk[::2,:,upper],walk[1::2,:,upper])
T=M.Translation
def rot(x=0,y=0,z=0):
    return Euler(tuple(map(radians,(x,y,z))),'XYZ').to_matrix().to_4x4()
def move(anchor,at,orientation):return T(at)@orientation@T(-anchor)
def turn(anchor,angles):return move(anchor,anchor,angles)
def aim(a,b,x,y):
    return move(a,x,(b-a).rotation_difference(y-x).to_matrix().to_4x4())
def elbow(a,b,l1,l2,pole):
    axis=(b-a).normalized()
    length=min(l1+l2-.55,max(abs(l1-l2)+.6,(b-a).length))
    mid=(l1*l1-l2*l2+length*length)/(2*length)
    pole=(pole-axis*pole.dot(axis)).normalized()
    return a+axis*mid+pole*sqrt(max(0,l1*l1-mid*mid)),a+axis*length

# Facing side, head pitch, shoulder twist, bank, optional near palm
# (outward, forward, up) relative to the centre of the shoulder line.
# Mirrored gestures still use the correct phase of the two alternating arms.
motions=[
    (49, 2, 9, 4,None),           # glance
    (43,18,10, 3,None),           # nod
    (78,-6,24, 6,None),           # look back
    (47, 2,14, 3,(176,118,-40)),  # explain
    (14,-7, 5, 1,(122,186,26)),   # point ahead
    (55,-9,15, 3,(235, 71,29)),   # point to the side
    (69,-4,19, 6,(188, 32,121)),  # signal
    (32, 6,11,-2,(  8, 94,-42)),  # hand to chest
    (37,15,16, 4,(169,116,-91)),  # mind the step
    (38,-15,9,-4,(137,152,  4)),  # share a laugh
    (31,-1, 5, 5,( 28,120, 23)),  # ponder
    (44, 0, 8,-4,(151,132, 68)),  # illustrate a technique
]

def solve(g,base,motion,side,w):
    h=[.951,.935,1.,1.][g]
    b=[1.008,.965,1.,1.][g]
    d=[.995,.995,1.,1.][g]
    def xyz(x,y,z):return V((x*b,y*d,z*h))
    yaw,nod,twist,bank,hand=motion
    # Use the existing motion at each gait sample so the arms, mantle and
    # hair can trail a turn while the other arm continues its full swing.
    x=base.copy()
    c=base[2]@xyz(0,0,376)
    chest=turn(c,rot(.06*nod*w,bank*side*w*.55,twist*side*w))
    x[2]=chest@base[2]
    root=x[2]@xyz(0,0,491)
    neck=turn(root,rot(.36*nod*w,bank*side*w*.24,(yaw-twist)*side*w*.38))@chest
    x[3]=neck@base[3]
    pivot=x[3]@V((0,0,508*h+11))
    head=turn(pivot,rot(.58*nod*w,bank*side*w*.21,(yaw-twist)*side*w*.62))@neck
    x[4]=head@base[4];x[5]=head@base[5]
    hair=turn(x[4]@V((0,69,508*h+52)),rot(-.35*nod*w,0,-.29*yaw*side*w))@head
    x[6]=hair@base[6]
    x[7]=turn(x[6]@V((0,76,508*h-48)),rot(-.20*nod*w,0,-.21*yaw*side*w))@hair@base[7]
    cape=turn(x[2]@xyz(0,52,453),rot(0,0,-.5*twist*side*w))@chest
    x[30]=cape@base[30];x[31]=cape@base[31]
    for s,i in [(-1,8),(1,19)]:
        for k in [i,i+1,i+2,i+10]:x[k]=chest@base[k]
        if hand is None or s!=side:continue
        A,E=xyz(s*64,0,463),xyz(s*83,0,377)
        P=V((s*[99.63,95.38,98.84,98.84][g],[-7.51,-7.51,-7.55,-7.55][g],[249.88,245.68,262.76,262.76][g]))
        shoulder=x[2]@A
        goal=x[2]@xyz(0,0,463)+V((s*hand[0]*b,-hand[1]*h,hand[2]*h))
        palm=(x[i+2]@P).lerp(goal,w)+V((s*21*b,-38*h,0))*(4*w*(1-w))
        e,p=elbow(shoulder,palm,(A-E).length,(P-E).length,V((s*.85,.23,-1.35)))
        x[i]=aim(A,E,shoulder,e)
        forearm=aim(e,x[i]@P,e,p)@x[i]
        x[i+1]=forearm;x[i+2]=forearm
        silk=xyz(s*101,29,297)
        x[i+10]=move(silk,forearm@silk,rot(8,-s*5,twist*side*.24*w))
        assert (forearm@P-p).length<.001
    return [list(row) for n in upper for row in list(x[n])[:3]]

out=np.empty((4,len(motions),2,48,2,48,4),'<f4')
for rig in range(4):
    for k in range(48):
        base=[M(np.vstack((m,[0,0,0,1]))) for m in walk[rig*2,k]]
        for i,motion in enumerate(motions):
            for j,s in enumerate((-1,1)):
                for level,w in enumerate((.5,1.)):
                    out[rig,i,j,k,level]=solve(rig,base,motion,s,w)
assert np.isfinite(out).all()
assert np.max(abs(np.linalg.det(out[:,:,:,:,:,:,:3].reshape(-1,3,3))-1))<.001
rows=4*len(motions)*2*48
assert rows<=8192
payload=zlib.compress(out.tobytes(),7)
(data/'RoadTalk.wxa').write_bytes(b'WXRT01'+struct.pack('<I',rows)+payload)
print('ROAD TALK',rows,'rows, compressed',len(payload))
