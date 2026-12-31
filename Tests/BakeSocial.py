"""Rebuild Data/SocialMotion.wxa with Blender 4.5 in background mode.

blender -b --factory-startup --python-exit-code 1 -P Tests/BakeSocial.py
The bind points are in the 400 units/m coordinate system of GroundModels.
Forward is -Y. Standing tracks plant the soles. Seated tracks keep the
ankles crossed, while sit and rise turn out each knee in sequence.
"""
from pathlib import Path
from math import radians, sqrt, sin, cos, pi, floor
from mathutils import Vector as V, Matrix as M, Euler
import numpy as np
import struct, zlib, re

root=Path(__file__).resolve().parents[1]
source=(root/'Game/SocialMotion.cs').read_text('utf8')
names=re.findall(r'\w+',source.split('enum SocialPose {')[1].split('}')[0])
links=re.findall(r'\((\w+),(\w+)\)',source.split('[] Links=[')[1].split('];')[0])

# The palms are placed relative to the middle of the shoulder line:
# outward (negative crosses the body), forward and up. A hand at rest
# follows gravity, even while the torso bends. The last seven controls
# are chest pitch, head pitch, torso twist, gaze yaw, roll, dip and blink.
low=(118,22,-193)
side=(123,51,-184)
chest=(13,100,-57)
fold=(-22,90,-87)
poses={}
def pose(name,right=low,left=low,pitch=2,nod=0,turn=0,yaw=0,roll=0,dip=3,blink=0):
    poses[name]=np.array([*right,*left,pitch,nod,turn,yaw,roll,dip,blink],float)

pose('Rest')
pose('Nod',pitch=7,nod=21,dip=5,blink=.75)
pose('Bow',(17,141,-72),(15,139,-63),24,29,dip=10,blink=.82)
pose('DeepBow',(16,128,-89),(10,126,-82),53,57,dip=22,blink=1)
pose('Wave',(172,56,159),side,-2,-6,7,-4,6,4)
pose('WaveBack',(98,111,165),side,1,-3,11,2,1,4)
pose('Point',(104,184,43),fold,6,-6,19,-7,2,7)
pose('Explain',(123,165,-32),chest,4,0,10,-3,3)
pose('OpenArms',(203,110,-46),(204,102,-36),-4,-6,-3,0,-1,5)
pose('Salute',(13,138,-4),(13,134,3),7,11,dip=6)
pose('FoldArms',(-69,112,-58),(-77,94,-94),-4,-6,-11,6,-4,6)
pose('ShakeLeft',side,low,-1,-2,5,29,-5)
pose('ShakeRight',side,low,-1,-2,-5,-29,5)
pose('Think',(17,126,27),fold,5,9,-8,-7,-7)
pose('ReturnSalute',(13,117,-36),(14,112,-26),12,15,2,0,2,6)
pose('Give',(13,194,-45),fold,10,10,13,3,-3,8)
pose('Receive',(31,180,-60),(31,180,-60),14,17,0,0,0,9)
pose('Thank',(13,111,-69),(15,107,-58),29,37,-1,0,0,11,.97)
pose('Heal',(58,188,-6),(58,185,5),9,3,-3,0,0,17)
pose('Hurt',(-14,81,-68),(-71,87,-98),26,35,11,8,-11,38,.92)
pose('Form',(95,191,2),(56,93,-75),12,1,34,1,-6,39)
pose('Fist',(15,161,-17),(16,153,-7),2,-3,8,1,-4,21)
pose('ClapOpen',(138,131,4),(138,131,15),-3,-1,-6,0,-3,4)
pose('Clap',(14,153,20),(14,149,23),3,-3,-3,0,-1,6)
pose('Comfort',(61,175,-27),chest,9,6,8,-3,-6,10)
pose('Beckon',(153,108,54),low,8,1,9,-7,5,9)
pose('Listen',side,fold,8,2,-7,5,8,7)
pose('Look',(104,138,54),low,-6,-14,10,14,2,6)
pose('Pledge',(-18,91,-16),side,0,-5,9,-2,-2,4)
pose('Refuse',(55,146,23),(131,102,-21),-9,-8,-11,16,7,9)
pose('Cheer',(171,54,162),(157,46,166),-6,-16,9,-6,-4,3)
pose('Invite',chest,(206,120,-36),6,4,-19,12,3,6)
pose('Teach',(109,156,63),(24,116,-49),1,-1,14,-3,-4,7)
pose('Mimic',(43,112,-47),(116,165,-24),11,6,-26,3,3,29)
pose('Pray',(13,104,7),(13,104,7),10,17,0,0,0,6,1)
pose('LiftCup',(32,140,7),chest,3,-2,-3,0,4,6)
pose('Sip',(16,82,55),chest,-4,-6,-5,-2,1,8,.54)
pose('WindUp',(201,19,37),(88,167,-55),17,4,-30,7,-9,46)
pose('Skim',(35,184,-48),(183,34,-79),24,9,32,-8,8,55)
pose('Scoop',(37,153,-147),(63,150,-132),39,34,9,9,3,79)
pose('Skyward',(114,170,89),fold,-8,-31,8,9,-6,4)
pose('Pluck',(57,139,-115),(97,153,-122),13,17,-3,9,-3,11)
pose('Tune',(99,147,-133),(55,150,-108),15,15,5,-3,2,13)
pose('PlaceStone',(61,188,-135),fold,25,33,13,-2,-2,45)
pose('DipBrush',(72,115,-61),(18,127,-113),16,24,12,1,3,13)
pose('Write',(29,161,-56),(86,142,-115),16,19,-6,0,-2,14)
pose('CastRod',(48,135,-35),(9,172,1),6,2,-11,5,1,17)
pose('DrawBow',(20,69,44),(8,207,26),2,0,-34,1,4,20)
pose('Loose',(116,46,39),(8,207,26),-4,-3,-36,1,3,19)
pose('RaiseBlade',(174,96,136),(88,177,-18),-5,2,-28,3,-7,23)
pose('Cut',(21,204,-62),(184,27,-59),19,8,35,6,9,47)
pose('Fan',(124,69,48),fold,1,-4,4,8,-5,5,.31)
assert list(poses)==names

def curve(a,b,t,table=poses):
    v=table[a]*(1-t)+table[b]*t
    # Leave clearance in front of the belt and outside both sleeves.
    arc=sin(pi*t)
    for k in (0,3):
        reach=np.linalg.norm(table[a][k:k+3]-table[b][k:k+3])
        v[k]+=min(29,.16*reach)*arc
        v[k+1]+=min(52,.28*reach)*arc
    v[11]+=arc*min(4,abs(table[b][6]-table[a][6])*.08)
    return v

frames=list(poses.values())
for name in names[1:]:
    frames.extend(curve('Rest',name,k/5) for k in range(1,5))
for a,b in links:
    frames.extend(curve(a,b,k/5) for k in range(1,5))
frames[108:108]=[poses['Rest']]*32

# Hands rest on the raised knees instead of dropping to the ground. Keep
# both forearms clear of the lap, and lean from the waist over a low desk.
seated={k:v.copy() for k,v in poses.items()}
for v in seated.values():
    for i in (0,3):
        if v[i+2]<-170:v[i:i+3]=(109,111,-111)
    v[11]=0
    v[6]=min(29,v[6])
def tailor(k,right,left=None,lean=None,nod=None):
    v=seated[k]
    v[:3]=right
    if left is not None:v[3:6]=left
    if lean is not None:v[6]=lean
    if nod is not None:v[7]=nod
tailor('Pluck',(60,166,-49),(108,166,-50),13,21)
tailor('Tune',(118,169,-50),(54,170,-47),14,19)
tailor('PlaceStone',(47,181,-89),(104,112,-95),23,33)
tailor('DipBrush',(102,157,17),(89,164,-46),15,25)
tailor('Write',(23,181,3),(128,159,-47),17,22)
tailor('Receive',(40,173,-78),(40,173,-78),16,21)
tailor('Give',(26,185,-50),(45,105,-64),11,11)
tailor('Scoop',(70,178,-91),(85,171,-91),21,27)
tailor('Think',(13,111,30),(81,120,-97),7,13)
tailor('Listen',(110,107,-111),(32,98,-70),7,8)
tailor('Sip',(17,85,52),(38,86,-60),-3,-6)
seat_start=len(frames)
frames+=list(seated.values())
for a,b in [('Rest',v) for v in names[1:]]+links:
    frames.extend(curve(a,b,k/3,seated) for k in (1,2))
descent=len(frames)
for i in range(1,8):
    t=i/8
    v=poses['Rest']*(1-t)+seated['Rest']*t
    # Reach slightly out to balance as the pelvis settles between the heels.
    v+=sin(pi*t)*np.array([34,21,20,42,15,8,22,24,0,0,2,0,.4])
    frames.append(v)

def rotation(x=0,y=0,z=0):
    return Euler(tuple(map(radians,(x,y,z))),'XYZ').to_matrix().to_4x4()
T=M.Translation
def hinge(anchor,at,rot):
    return T(at)@rot@T(-anchor)
def swing(a,z,p,q):
    return hinge(a,p,(z-a).rotation_difference(q-p).to_matrix().to_4x4())
def bend(anchor,target,l1,l2,pole):
    line=(target-anchor).normalized()
    span=min(l1+l2-.7,max(abs(l1-l2)+.7,(target-anchor).length))
    along=(l1*l1+span*span-l2*l2)/(2*span)
    away=(pole-line*pole.dot(line)).normalized()
    elbow=anchor+line*along+away*sqrt(max(0,l1*l1-along*along))
    return elbow,anchor+line*span

# These are the bind parameters of the eight original Blender bodies.
# Each produces the two garment rigs (split panels and full-length robe).
height=[.52,.51,.79,.765,.951,.935,1.,1.]
width=[.693,.683,.858,.833,1.008,.965,1.,1.]
depth=[.702,.702,.843,.843,.995,.995,1.,1.]
# The existing meditating lower body owns age-specific knee, ankle and
# robe-panel controls. Reuse the folded legs, never its arms or expression.
with (root/'Data/GroundModels.wxa').open('rb') as src:
    if src.read(6)!=b'WXGR01':raise ValueError('ground motion version')
    resting=np.fromfile(src,dtype='<f4',count=16*268*97*4).reshape(16,268,97,4)
    legs=[[M(v.tolist()).to_4x4() for v in resting[r,132,:96].reshape(32,3,4)] for r in range(16)]
    del resting
def smooth(x):
    a=max(0,min(x,1))
    return a*a*(3-2*a)
def solve(r,controls,seat=0,gait=None):
    j=r//2
    h,b,d=height[j],width[j],depth[j]
    pitch,nod,twist,yaw,roll,dip,blink=controls[6:]
    if j in (4,5):
        pitch+=4
        nod+=3.5
    def joint(x,y,z):return V((x*b,y*d,z*h))
    hip=joint(0,0,326)
    weight=V((roll*.93*b,(.32*pitch-.24*dip)*h,-dip*h))
    settle=smooth(seat)
    if seat==1:
        weight=V((0,0,-243*h))
    elif seat:
        weight.z-=243*h*settle
        weight.y+=h*(sin(pi*seat)*29-.32*pitch*settle)
        weight.x*=1-settle
    elif gait is not None:
        # Each ankle has a world-space contact. Lower the pelvis as much
        # as the longer of the two reaches requires, never stretch a limb.
        weight.y=0
        weights=rotation(0,0,twist*.24)
        for i,s in enumerate((-1,1)):
            A,K,F=joint(s*32,0,335),joint(s*43,-2,196),joint(s*(44 if j%2 else 50),0,41)
            delta=gait[i][0]-(hip+weights@(A-hip))
            length=(K-A).length+(F-K).length-1.5
            span2=length**2-(delta.x-weight.x)**2-delta.y**2
            assert span2>0
            weight.z=min(weight.z,delta.z+sqrt(span2))
    pelvis=hinge(hip,hip+weight,rotation(0,0,twist*.24*(1-settle)))
    mid=joint(0,0,376)
    body=hinge(mid,pelvis@mid,rotation(pitch,.51*roll,twist))
    n=joint(0,0,491)
    neck=hinge(n,body@n,rotation((pitch+nod)/2,roll*.74,(yaw+twist)/2))
    p=V((0,0,508*h+11))
    head=hinge(p,neck@p,rotation(nod,roll,yaw))
    hairline=V((0,69,508*h+52))
    hair=hinge(hairline,head@hairline,rotation(nod*.60+2,roll*.71,yaw*.74))
    end=hairline+V((0,7,-100))
    tip=hinge(end,hair@end,rotation(nod*.32+3,roll*.4,yaw*.42))
    bones=[M.Identity(4),pelvis,body,neck,head,head,hair,tip]
    palms=[]
    for i,s in enumerate((-1,1)):
        A,E=joint(s*64,0,463),joint(s*83,0,377)
        wrist=joint(s*98.84,-7.55,262.76)
        if j==4:wrist=V((s*99.63,-7.51,249.88))
        if j==5:wrist=V((s*95.38,-7.51,245.68))
        x,y,z=controls[i*3:i*3+3]
        goal=body@joint(0,0,463)+rotation(0,0,twist*.52)@V((s*x*b,-y*h,z*h))
        shoulder=body@A
        elbow,palm=bend(shoulder,goal,(E-A).length,(wrist-E).length,V((.85*s,.21,-1.25)))
        upper=swing(A,E,shoulder,elbow)
        # Carry the forearm along with the upper arm before bending. A
        # direct half-turn from bind space can twist the sleeve inside out.
        fore=swing(elbow,upper@wrist,elbow,palm)@upper
        assert (fore@wrist-palm).length<.001
        palms.append(palm)
        bones.extend([upper,fore,fore])
        # Standing social actions have planted feet. The processional
        # tracks below prescribe the ankle and sole of each foot separately.
        A,K,F=joint(s*32,0,335),joint(s*43,-2,196),joint(s*(44 if j%2 else 50),0,41)
        silk=joint(s*101,29,297)
        if seat:
            start=11+i*11
            thigh,shin,sole,*skirts=legs[r][start:start+7]
            if seat<1:
                # The right foot folds first. Knees track outwards; the
                # second boot turns over the first instead of passing through it.
                u=smooth((seat-.16-.11*i)/.72)
                neutral=T((0,0,-1 if j>=6 else 0))
                aim=(neutral@F).lerp(sole@F,u)+V((0,0,h*(8+28*i)*sin(pi*u)))
                sole=hinge(F,aim,neutral.lerp(sole,u).to_quaternion().to_matrix().to_4x4())
                pole=V((s*(.23+1.12*u),-1,-.17*u))
                knee,at=bend(pelvis@A,aim,(A-K).length,(F-K).length,pole)
                thigh=swing(A,K,pelvis@A,knee)
                shin=swing(K,F,knee,at)
                # Follow the moving knees until both legs are fully folded.
                if r%2:
                    skirts=[M.Identity(4).lerp(v,settle) for v in skirts]
                else:
                    skirts=[m.lerp(v,smooth((seat-.42)/.54)) for m,v in zip((thigh,shin)*2,skirts)]
            bones.extend([thigh,shin,sole,*skirts])
            bones.append(hinge(silk,fore@silk,rotation(7,-s*6,twist*.20)))
            continue
        sole=T((0,0,-1 if j>=6 else 0)) if gait is None else hinge(F,gait[i][0],rotation(gait[i][1]))
        knee,at=bend(pelvis@A,sole@F,(A-K).length,(F-K).length,V((s*.17,-1,0)))
        assert (at-sole@F).length<.01
        thigh=swing(A,K,pelvis@A,knee)
        shin=swing(K,F,knee,at)
        bones.extend([thigh,shin,sole])
        for sign in (-1,1):
            if r%2 and gait is not None:
                # A closed robe follows the leading knee and the trailing
                # boot. Lift its hem clear of the stone riser on each side.
                rise=max(0,(sole@F-F).z)
                advance=(knee-K).y
                sweep=(sole@F-F).y
                lead=min(advance,0) if sign<0 else max(0,sweep)
                bones.extend([T((s*5*b,lead*.75+sign*5*d,weight.z*.55+rise*.34)),
                              T((s*7*b,sweep*.76+lead*.14+sign*8*d,(sole@F-F).z*.86+7*h))])
            elif r%2:
                # Give a full robe room at the leading knee, with a
                # lighter displacement near its hem. Split panels can
                # instead follow the legs on their own side.
                reach=min(0,(knee-K).y+18*h) if sign<0 else 0
                bones.extend([T((s*(2+dip*.12)*b,reach*.73+sign*3*d,-dip*.45*h)),
                              T((s*(3+dip*.16)*b,reach*.31+sign*6*d,dip*.17*h))])
            else:
                bones.extend([T((s*3*b,sign*3*d,1))@thigh,T((s*4*b,sign*4*d,3))@shin])
        bones.append(hinge(silk,fore@silk,rotation(7,-s*6,twist*.20)))
    mantle=joint(0,52,453)
    cape=hinge(mantle,body@mantle,rotation(5+.18*pitch,.5*roll,.42*twist))
    train=joint(0,76,295)
    bones.extend([cape,hinge(train,cape@train,rotation(7+.10*pitch+42*settle,.3*roll,.2*twist))])
    assert len(bones)==32
    # The shader turns the head around its posed neck, not the seat centre.
    # Store the pivot beside the blink key without adding any texture fetch
    # to other animations. Height normalizes the waist blend across ages.
    pivot=neck@p
    return [list(v) for matrix in bones for v in list(matrix)[:3]]+[[blink,pivot.x,pivot.y,h]],palms

joints=np.empty((16,len(frames),97,4),'<f4')
palms=np.empty((16,len(frames),2,3),'<f4')
for r in range(16):
    for k,controls in enumerate(frames):
        t=0 if k<seat_start else 1 if k<descent else (k-descent+1)/8
        joints[r,k],palms[r,k]=solve(r,controls,t)
assert np.isfinite(joints).all() and np.isfinite(palms).all()
rot=joints[:,:,:96,:3].reshape(-1,3,3)
assert np.max(np.abs(np.linalg.det(rot)-1))<.001
assert len(frames)*8<=8192
def check_angles(track,limit):
    # Reject sudden turns between neighbouring samples of any joint,
    # including both endpoints and the moving sleeves.
    turns=rot.reshape(16,len(frames),32,3,3)[:,track]
    angle=np.arccos(np.clip(((turns[:,:-1]*turns[:,1:]).sum((-1,-2))-1)*.5,-1,1))
    assert np.max(angle)<radians(limit),(track,np.max(angle))
def check_track(first,last,slots):
    check_angles([first]+[n if n<108 else n+32 for n in slots]+[last],60)
cursor=len(names)
for i in range(1,len(names)):
    check_track(0,i,range(cursor,cursor+4))
    cursor+=4
for a,b in links:
    check_track(names.index(a),names.index(b),range(cursor,cursor+4))
    cursor+=4
assert cursor+32==seat_start
assert descent-seat_start==len(names)+2*(len(names)-1+len(links))
assert len(frames)==descent+7
for i,(a,b) in enumerate([('Rest',n) for n in names[1:]]+links):
    begin=seat_start+len(names)+2*i
    check_angles([seat_start+names.index(a),begin,begin+1,seat_start+names.index(b)],85)
check_angles([0,*range(descent,len(frames)),seat_start],50)
hips=joints[:,seat_start:descent,3:6]
assert np.all(hips==hips[:,:1]),'moving seated hips'
for start in (11,22):
    lower=joints[:,seat_start:descent,3*start:3*(start+7)]
    assert np.all(lower==lower[:,:1]),'moving crossed ankles or robe'

# Extra tournament clips share the same armature and shader. Read the actual
# conversion factor for every rig. A robe, a short model or a child uses its
# own stride instead of changing the timing with the spectator camera.
with (root/'Data/Strides.wxa').open('rb') as src:
    assert src.read(6)==b'WXST01'
    spans=np.frombuffer(zlib.decompress(src.read(struct.unpack('<I',src.read(4))[0])),'<f4').reshape(16,3)
units={}
with (root/'Data/FlightModels.wxa').open('rb') as src:
    assert src.read(6)==b'WX3D01'
    src.seek((96*16+12)*16*112+64,1)
    sizes=np.fromfile(src,dtype='<u4',count=54+1728+432)
    src.seek(int(sizes[:54].sum()),1)
    for n in sizes[54:54+1728]:
        offset=src.tell()
        header=zlib.decompressobj().decompress(src.read(1024),16)
        _,_,r,unit=struct.unpack('<iiif',header)
        assert unit==units.setdefault(r,unit)
        src.seek(offset+int(n))
assert len(units)==16

def meet_walk(r,t,stairs):
    j=r//2
    h,b=height[j],width[j]
    unit=units[r]*.696
    feet=[]
    if stairs:
        # Root samples exactly match World.RiteMotion. Do not apply the
        # height of the staircase again in the renderer. Contact points
        # are absolute treads. The next boot plants before its partner lifts.
        k=4*t
        step=floor(k)
        u=k-step
        ground=step+smooth((u-(.36 if stairs<0 else .05))/.59)
        run=5.5/unit
        rise=stairs*2.25/(unit*.91651514)
        sway=sin(k*pi)
        for i,s in enumerate((-1,1)):
            at=level=0
            lift=tip=0
            # Close the trailing foot on the last stair. Alternate the feet
            # on the four full steps, with a short double-support phase.
            contacts=(((0,.73,1),(1.68,2.67,3),(3.66,4,4)),
                      ((.66,1.67,2),(2.66,3.65,4)))
            for start,end,dest in contacts[i]:
                if k>=end:
                    at=level=dest
                    continue
                if k<=start:break
                q=(k-start)/(end-start)
                w=sin(pi*q)
                at+=(dest-at)*smooth(q)
                # Clear each riser early going up. Lower the toe after
                # passing the lip on descent, with a soft knee on contact.
                level+=(dest-level)*smooth(q+(1 if stairs>0 else -1)*.22*w)
                lift=h*(109 if end-start>.5 else 63)*w*w
                tip=11*sin(2*pi*q)-8*stairs*w
                break
            y=(k-at)*run
            z=(level-ground)*rise+lift
            feet.append((V((s*(44 if j%2 else 50)*b,y,41*h+z-(1 if j>=6 else 0))),tip))
        front=np.clip((feet[1][0].y-feet[0][0].y)/(1.2*run),-1,1)
        amount=smooth(min(k,4-k)/.38)
        dip=3+amount*(32+14*sway*sway)
        lean=2+amount*(11 if stairs>0 else 5)
    else:
        # One cycle is exactly one measured pair of footsteps. Each
        # planted half-cycle travels backwards at the speed of the root.
        stride=spans[r,1]
        sway=sin(2*pi*t)
        for i,s in enumerate((-1,1)):
            q=(t+.5*i)%1
            w=max(0,2*q-1)
            reach=stride*(.25-q+smooth(w))
            lift=83*h*sin(pi*w)**2
            feet.append((V((s*(44 if j%2 else 50)*b,-reach,41*h+lift-(1 if j>=6 else 0))),19*sin(2*pi*w)))
        front=cos(2*pi*t)
        lean=6
        dip=13+26*front**2
        amount=1
    arm=121*front
    controls=np.array([118,32-arm,-180+abs(front)*17,118,32+arm,-180+abs(front)*17,
        lean,lean*.43,-10*front,2*front,6*sway,dip,0])
    controls=poses['Rest']*(1-amount)+controls*amount
    return solve(r,controls,gait=feet)

def meet_fold(r,t):
    # Stand, gather the sleeves, brace with open palms, then settle the
    # knees in succession. Running backwards gives a braced rise.
    v=poses['Rest']*(1-t)+seated['Rest']*t
    reach=sin(pi*t)
    v+=reach*np.array([22,63,12,31,51,15,27,31,-3,-1,3,0,.34])
    v[1]+=35*sin(2*pi*t)
    v[4]-=13*sin(2*pi*t)
    return solve(r,v,t)

def meet_sleeves(r,t):
    v=poses['Rest'].copy()
    for i in (0,1):
        w=sin(pi*smooth((t-i*.12)/.88))
        v[i*3:i*3+3]+=w*np.array([-79,106,92])
    v[6:12]+=sin(pi*t)*np.array([7,18,-4,1,0,6])
    return solve(r,v)

def founding_invite(r,t):
    # A slight lead of the right wrist, then a joined, asymmetrical grip.
    # The chest carries both hands through the bow. Heels stay planted.
    v=poses['Rest'].copy()
    bow=smooth((t-.28)/.16)*(1-smooth((t-.53)/.17))
    head=smooth((t-.24)/.19)*(1-smooth((t-.55)/.18))
    for i in (0,1):
        up=smooth((t-.028*i)/.228)*(1-smooth((t-.699-.024*(1-i))/.238))
        target=np.array([10+i,136-6*i+8*bow,-20+7*i-29*bow])
        sl=slice(3*i,3*i+3)
        v[sl]=v[sl]*(1-up)+target*up+sin(pi*up)*np.array([24,62,-8])
    v[6:13]+=np.array([14*bow,22*head,0,0,0,4*bow,.6*head**3])
    return solve(r,v)

def meet_frames(r):
    yield from (meet_walk(r,k/40,0) for k in range(40))
    for sign in (1,-1):
        yield from (meet_walk(r,k/48,sign) for k in range(49))
    yield from (meet_fold(r,k/32) for k in range(33))
    yield from (meet_sleeves(r,k/16) for k in range(17))

    yield from (founding_invite(r,k/40) for k in range(41))

extra=np.empty((16,229,97,4),'<f4')
contacts=np.empty((16,229,2,3),'<f4')
for r in range(16):
    for k,(bones,points) in enumerate(meet_frames(r)):
        extra[r,k]=bones
        contacts[r,k]=points
    assert k==228
    assert np.allclose(extra[r,188],joints[r,0]) and np.allclose(extra[r,-1],joints[r,0])
    gap=np.linalg.norm(contacts[r,199:216,0]-contacts[r,199:216,1],axis=1)
    assert np.max(gap)<26,(r,gap)
    assert np.allclose(extra[r,188:,11*3+6:11*3+9],extra[r,188,11*3+6:11*3+9])
    assert np.allclose(extra[r,188:,22*3+6:22*3+9],extra[r,188,22*3+6:22*3+9])
assert np.isfinite(extra).all() and np.isfinite(contacts).all()
assert np.max(np.abs(np.linalg.det(extra[:,:,:96,:3].reshape(-1,3,3))-1))<.001
assert (len(frames)+extra.shape[1])*8<=8192
joints=np.concatenate((joints,extra),axis=1)
palms=np.concatenate((palms,contacts),axis=1)
data=zlib.compress(joints.tobytes()+palms.tobytes(),7)
(root/'Data/SocialMotion.wxa').write_bytes(b'WXSO03'+struct.pack('<I',joints.shape[1]*16)+data)
print('SOCIAL RIGS',joints.shape,'transitions',len(links),'compressed',len(data))
