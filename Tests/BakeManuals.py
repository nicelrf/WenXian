"""Blender 4.5  /  问仙   万剑一发 · 狼神降
blender -b --factory-startup --python Tests/BakeManuals.py
The editable meshes and keyed armature are saved before sampling evaluated
poses. File layout: two groups, then per-group rigid meshes, RGB triangles,
and the 3x4 bind-to-pose matrix of each bone for every animation sample.
"""
import bpy, math, struct, pathlib, zlib
from mathutils import Vector as V
from math import sin,cos,pi,tau,radians
root=pathlib.Path(__file__).resolve().parents[1]
source=root.parent/"Checks"/"Manual3D"/"Source"
source.mkdir(parents=True,exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
ctx=bpy.context
scene=ctx.scene
ctx.preferences.filepaths.save_version=0
colors={}
data=bytearray()
def put(fmt,*a): data.extend(struct.pack('<'+fmt,*a))
def color(hex):
    if hex not in colors:
        mat=bpy.data.materials.new(hex)
        mat.diffuse_color=tuple((v/255)**2.2 for v in bytes.fromhex(hex))+(1,)
        mat.metallic=.78 if hex in metals else .08
        mat.roughness=.26 if hex in metals else .68
        colors[hex]=mat
    return colors[hex]
steel='87c9dc';ice='d6faff';edge='fffef2';ink='152038';blue='31537b';az='20d5da'
gold='f5ba50';bronze='97431d';light='ffe599';deep='075660';sea='139692';sky='73ffe5'
metals=[steel,ice,edge,blue,gold,bronze,light,deep,az,sea,sky]
def collection(name):
    global col,parts,geo
    col=bpy.data.collections.new(name);scene.collection.children.link(col)
    parts={};geo={}
def bone(name,center=(0,0,0),parent=None):
    global verts,faces
    parts[name]=(V(center),parent)
    verts=[];faces=[]
    geo[name]=(verts,faces)
def join(rings,c,closed=True):
    n=len(rings[0]);i=len(verts)
    for j,r in enumerate(rings):
        verts.extend(r)
        if j:
            for k in range(n):
                a=i+(j-1)*n+k;b=i+(j-1)*n+(k+1)%n
                faces.append(((a,b,b+n,a+n),c(k,j-1) if callable(c) else c))
    if closed:
        faces.append((tuple(range(i+n-1,i-1,-1)),c(0,0) if callable(c) else c))
        faces.append((tuple(range(len(verts)-n,len(verts))),c(0,len(rings)-2) if callable(c) else c))
def loft(c,*profiles,n=12):
    # Longitudinal sections (x, centre height, half-width, half-height[, y]).
    join([[(p[0],(p[4] if len(p)>4 else 0)+p[2]*cos(i*tau/n),p[1]+p[3]*sin(i*tau/n)) for i in range(n)] for p in profiles],c)
def stroke(c,*path,n=7,axis=(0,1,0),flat=1):
    pts=[V(p[:3]) for p in path];rings=[]
    for j,p in enumerate(pts):
        d=(pts[min(len(pts)-1,j+1)]-pts[max(j-1,0)]).normalized()
        v=d.cross(V(axis))
        if v.length<.001:v=d.cross(V((1,0,0)))
        v.normalize();u=v.cross(d)
        rings.append([p+path[j][3]*(cos(tau*i/n)*u*flat+sin(tau*i/n)*v) for i in range(n)])
    join(rings,c)
def oval(c,x,y,z,r,w,h,n=9):
    loft(c,*[(x+r*a,z,w*b,h*b,y) for a,b in [(-1,.12),(-.67,.79),(0,1),(.67,.79),(1,.12)]],n=n)
def lock(c,start,bend,tip,width,flat=.7):
    a,b,t=map(V,[start,bend,tip])
    stroke(c,(*a,width*.66),(*b,width),(*b.lerp(t,.56),width*.57),(*t,.035),n=6,flat=flat)
def ring(c,at,r,w):
    x,y,z=at
    join([[(x+(r+w*cos(k*tau/7))*cos(i*tau/20),y+(r+w*cos(k*tau/7))*sin(i*tau/20),z+w*sin(k*tau/7)) for k in range(7)] for i in range(21)],c,False)
def mesh_objects():
    result={}
    for key,(points,polys) in geo.items():
        mesh=bpy.data.meshes.new(key)
        mesh.from_pydata(points,[],[f for f,c in polys])
        shades=list(dict.fromkeys(c for f,c in polys))
        for c in shades: mesh.materials.append(color(c))
        for f,(_,c) in zip(mesh.polygons,polys):f.material_index=shades.index(c)
        mesh.update();mesh.calc_loop_triangles()
        ob=result[key]=bpy.data.objects.new(key,mesh);col.objects.link(ob)
    return result
def export(objects,frames=1,rig=None):
    put('II',len(objects),frames)
    count=0
    for key,obj in objects.items():
        m=obj.data
        put('I',len(m.loop_triangles));count+=len(m.loop_triangles)
        for tri in m.loop_triangles:
            data.extend(bytes.fromhex(m.materials[tri.material_index].name))
            for k in tri.vertices:put('fff',*m.vertices[k].co)
        for f in range(1,frames+1):
            if rig:
                scene.frame_set(f)
                b=rig.pose.bones[key];M=b.matrix@b.bone.matrix_local.inverted()
            else:M=obj.matrix_basis
            for r in range(3): put('ffff',*M[r])
    print(col.name,len(objects),"parts",count,"triangles",frames,"samples")
collection("万剑一发 · 霜华")
bone("霜华 · 双刃青锋")
# A peaked ridge, recessed turquoise grooves and two separate honed bevels.
section=[(0,.54),(.32,.43),(.53,.29),(1,.30),(1.47,.04),(1.49,0),(1.47,-.04),(1,-.30),(.53,-.29),(.32,-.43),(0,-.54)]
section+=[(-y,z) for y,z in section[1:-1][::-1]]
hues=[ice,deep,steel,ice,edge,edge,edge,blue,sea,steel,ice,deep,steel,ice,edge,edge,edge,blue,sea,steel]
join([[(x,y*k,z*k) for y,z in section] for x,k in [(-9.7,1.08),(-6,1.01),(8,.84),(13,.72),(17,.39),(19,.01)]],lambda i,j:hues[i])
for s in [-1,1]:
    # Curved swallow wings, crest, and the split gold chape.
    stroke(gold,(-10,0,0,1.25),(-10.6,s*2,0,.99),(-10.1,s*3.55,0,.67),(-8.1,s*4.68,0,.06),n=9,axis=(0,0,1),flat=.69)
    stroke(light,(-10.8,s*1.2,.76,.38),(-10.9,s*2.9,.45,.37),(-9.9,s*3.95,.22,.15),(-8.1,s*4.68,0,.02),axis=(0,0,1))
    stroke(bronze,(-10.8,s*.94,-.6,.62),(-10.05,s*2.51,-.39,.47),(-8.6,s*2.57,0,.02),axis=(0,0,1))
    stroke(sea,(-10.1,s*1.5,.14,.63),(-9.35,s*2.36,.09,.53),(-7.69,s*2.68,0,.02),axis=(0,0,1))
    for a in [-1,1]:
        stroke(gold,(-10,s*1,.2*a,.8),(-8.3,s*1,.34*a,.5),(-6.3,s*.37,.42*a,.05),axis=(0,0,1),flat=.6)
    stroke(light,(-9.8,0,s*.67,.65),(-7.6,0,s*.66,.45),(-4,0,s*.48,.03),flat=.81)
    oval(deep,-10.3,0,s*.91,1.76,1.28,.48)
    oval(sky,-10.3,0,s*1.29,.98,.79,.34,6)
loft(deep,(-17.1,0,.59,.57),(-16,0,.77,.67),(-12,0,.78,.68),(-10.9,0,.58,.58))
for x in [-16.91,-16.37,-11.86,-11.44]:
    loft(gold,(x-.16,0,.84,.81),(x,0,.99,.9),(x+.17,0,.88,.85))
for i in range(6):
    x=-16+i*.68
    stroke(sea,*[(x+k/18*.71,.72*cos(tau*k/18),.68*sin(tau*k/18),.145) for k in range(19)],n=5,axis=(1,0,0))
ring(gold,(-18.1,0,0),1.19,.375)
oval(light,-17,0,0,.64,1.09,.94)
oval('9c241e',-19.34,0,0,.55,.55,.46)
for s in [-1,1]:
    stroke('c53221' if s==1 else 'ff7642',(-19.5,0,0,.28),(-21,s*.76,.23,.42),(-23,s*1.05,-.41,.35),(-25,s*.78,-1,.08),flat=1.2)
sword=mesh_objects();export(sword)
next(iter(sword.values())).location=(0,-50,10)
collection("狼神降 · 啸月")
white='f6f8ff';snow='d6e4f2';glacier='a6c7dc';shadow='7095b7';dusk='425476';night='1c2c48';black='0d1527'
bone("Spine",(0,0,35))
def mantle(i,j):return [glacier,shadow,blue,blue,shadow,glacier,snow,snow,white,white,snow,glacier][i]
loft(mantle,(-36,36,4,6),(-31,36,10,13),(-23,37,12,14),(-11,39,10,10),(-1,38,12,13),(11,38,14,17),(22,39,14,18),(30,40,8,12))
# Shoulder blades, back stripe, flanks and guard hairs.
for s in [-1,1]:
    for j in range(4):
        x=14-j*10;y=12-abs(j-1)*.75;h=43-j*.4
        lock([snow,glacier,shadow,glacier][j],(x+6,s*(y-2),h+1),(x,s*y,h),(x-14,s*y,h-6),4.4,.52)
        lock(blue,(x+4,s*(y-3),h+4),(x-2,s*(y-1),h+5),(x-14,s*(y-1),h+3),3.6,.65)
    for j in range(3):
        x=9-j*6
        lock(snow,(x+4,s*7,31),(x,s*7,29),(x-8,s*7,24+j),3.4)
for j in range(4):
    x=13-j*9
    lock(dusk,(x+4,0,49),(x,0,51),(x-16,0,52-j*.9),3.3,1.8)
bone("Ruff",(15,0,39),"Spine")
stroke(snow,(17,0,31,12),(21,0,44,17),(27,0,53,14),(32,0,57,9),n=13,flat=.94)
for x,h,r,l in [(25,57,6,18),(18,54,7,19),(11,51,5,12)]:
    lock(white,(x+6,0,h-1),(x,0,h+2),(x-l,0,h+8),r,1.32)
for s in [-1,1]:
    for j,(x,y,h,w) in enumerate([(23,10,55,6),(17,14,51,6),(12,15,44,5),(19,15,39,5),(24,13,32,4)]):
        lock([white,glacier,snow,white,snow][j],(x+4,s*(y-3),h),(x-1,s*y,h),(x-15,s*(y+2),h+6-j*4),w,.69)
    # Gilt crescent torque against a dark blue band and stone set on its clasp.
    for c,o,rad in [(night,0,3.2),(gold,2,1.05),(light,-2,.78),(sea,0,1.32)]:
        stroke(c,(15+o,0,61,rad),(18+o,s*11,56,rad),(21+o,s*(17.5 if c==night else 20.1),46,rad),
               (27+o,s*16,36,rad),(32+o,0,30,rad),n=9,flat=.82)
    for c,y,w in [(gold,20.7,6.4),(night,21.5,4.8),(az,22.3,3.75),(sky,22.9,2.45)]:
        stroke(c,(22,s*y,40-w*.5,.08),(21,s*y,46,w*.74),(20,s*y,51+w*.4,.07),flat=.28,n=6)
    lock(white,(31,4*s,42),(31,7*s,37),(27,10*s,21),6)
lock(white,(32,0,41),(33,0,34),(25,0,17),6,1.1)
oval(gold,34,0,32,2.8,4.6,4.4)
lock(az,(35,0,31),(35,0,27),(33,0,20),2.8,1)
bone("Skull",(29,0,54),"Ruff")
loft(snow,(25,55,6,7),(30,56,11,12),(37,56,12,12.5),(43,55,10,10),(47,53,8,7),(50,52,6.2,5))
# Stop, bridge, paired muzzle pads and solid nose.
loft(glacier,(37,57,8,8),(44,56,7.5,7.5),(49,54,6,5),(56,53,5.8,4),(59,53,4,3))
loft(black,(40,49,6,2),(48,48,7.5,2.5),(57,48,5,1.3))
loft(black,(55,53,5.65,3.6),(59,53.5,5,3.55),(61,54,3.6,1.85))
for s in [-1,1]:
    oval(white,51,s*4.3,51,6.5,3.62,3.72)
    oval(night,59.4,3.45*s,54,.95,1.19,.93)
    # Upright triangular ears with folded edges, dark tips, and inner fur.
    stroke(lambda i,j:night if j==2 else dusk,(30,s*7.1,60,5.2),(30,s*9,66,5.6),(28,s*10.3,72,3.27),(24.5,s*12.9,80,.19),n=7)
    lock(glacier,(34.5,s*8,63),(34.3,s*9.8,67),(26.2,s*12.8,77),3.8,1.16)
    lock(blue,(35.8,s*8.6,64),(35.5,s*10,67),(27,s*12.5,76),2.54,1.25)
    lock(white,(35,s*8,62),(34.7,s*7,65),(32,s*4.4,70),2.25)
    for i in range(3):
        x=37+i;z=60-4.2*i
        lock([snow,white,glacier][i],(x+1,s*9,z),(x-3,s*12,z),(x-14,s*(17-i),z+3.8-4*i),4.15,.8)
    # Swept eye mask, luminous narrow eye, dark pupil, white brow.
    lock(night,(47,7.7*s,55),(42.5,10.4*s,56),(33,13*s,63),3.15,.64)
    lock(az,(46.4,s*9.36,55.7),(43,s*12.5,56.8),(37,s*13.7,60.2),1.85,.74)
    lock(sky,(46.4,s*9.8,55.9),(43,s*13.35,57.1),(38,s*14,59.8),1.06,.61)
    oval(black,43.75,s*13.98,57,.41,.24,1.12,6)
    lock(white,(47,s*8.5,59.1),(42,s*11,61.9),(32,s*13.4,65),2.05,.83)
    lock(blue,(45,s*8.1,53),(41,s*10.6,52),(34,s*14.3,53.8),1.24)
    for i in range(4):
        x=54-i*2.6;w=1.34 if not i else .85
        stroke(edge,(x,s*5.4,49,w),(x-.2,s*5.6,47,w*.85),(x-1.24,s*5.72,42 if not i else 45,.04),n=6)
lock(gold,(34,0,68),(40,0,67.1),(49,0,59),2.15,1.39)
lock(sea,(36,0,69.4),(40,0,68.9),(47,0,62),1.43,1.23)
bone("Jaw",(39,0,48),"Skull")
loft(snow,(37,47,5,4),(42,45,7.5,4),(50,44,6,2.57),(55,44,4.5,2.2),(57,45,2.5,1.34))
loft('521e35',(40,47,5,2),(47,46,6,1.9),(55,46,4,.83))
oval('b44a53',49,0,46,6,3,.9)
for s in [-1,1]:
    stroke(ice,(52,s*5,45,1.08),(52.75,s*5,48.9,.04))
# Four articulated, digitigrade legs. Hocks fold independently from stifles.
for s in [-1,1]:
    for rear in [False,True]:
        name=('Hind' if rear else 'Fore')+('.L' if s<0 else '.R')
        y=s*8.2;x=(-26 if rear else 17)+s*(3 if rear else -3)
        knee=x+(6 if rear else -3);ankle=knee+(-11 if rear else 4)
        bone(name,(x,y,39),"Spine")
        stroke(lambda i,j:snow if j<2 else shadow,(x-1,y,45,6),(x,y,38,11 if rear else 9),(knee,y,26,7.1),(knee,y,20,5.2),n=10,flat=.76)
        lock(glacier,(x-4,y,37),(x-7,y,32),(knee-10,y,23),4.23)
        lock(white,(x+3,y+s*4,35),(knee+1,y+s*4,29),(knee-4,y+s*6,21),4.12)
        bone(name+' · Shin',(knee,y,22),name)
        stroke(lambda i,j:[shadow,blue,night,night][j],(knee,y,25,4.9),(knee,y,21,5.2),(ankle,y,11,3.8),(ankle+.4,y,6,3.25),(ankle+1,y,3,3.9),n=9)
        for c,h in [(gold,10.8),(az,9.6)]:
            stroke(c,(ankle,y,h-.56,4),(ankle,y,h,4.22),(ankle,y,h+.56,4))
        bone(name+' · Paw',(ankle,y,5),name+' · Shin')
        oval(night,ankle+2,y,4.5,6.42,5.53,4.35)
        for j in [-1,0,1]:
            a=ankle+7.3-abs(j);b=y+j*3.54
            oval(blue,a,b,2.87,4.05,2.24,2.76,7)
            lock(ice,(a+2,b,3),(a+3.4,b,2.8),(a+6.2,b,.5),1.26)
bone("Tail",(-29,0,40),"Spine")
stroke(blue,(-27,0,40,5),(-37,0,39,7),(-47,2,34,8),(-54,4,31,9),n=11)
for s in [-1,1]:
    lock(glacier,(-32,0,43),(-42,s*3,41),(-55,s*6,42),5.62)
    lock(shadow,(-37,s*4,37),(-43,s*7,34),(-56,s*8,28),4.5)
bone("Plume",(-49,3,33),"Tail")
stroke(snow,(-45,2,34,6),(-54,4,31,10),(-64,7,31,8),(-74,9,35,4),(-81,9,44,.06),n=11)
for s in [-1,1]:
    lock(white,(-49,s*4+3,35),(-56,s*6+4,36),(-72,s*4+9,42),5.52)
    lock(glacier,(-49,s*5+3,30),(-56,s*7+4,28),(-72,s*4+9,24),4.14)
    lock(ice,(-51,s*4+4,26),(-58,s*5+4,25),(-72,s*4+9,27),1.7)
lock(white,(-56,5,36),(-66,7,36),(-78,8,46),4.59,1.1)
wolf=mesh_objects()
arm=bpy.data.armatures.new("啸月骨架")
rig=bpy.data.objects.new("啸月 · 待机 / 长啸 / 腾扑",arm);col.objects.link(rig)
ctx.view_layer.objects.active=rig
bpy.ops.object.mode_set(mode='EDIT')
for key,(p,parent) in parts.items():
    b=arm.edit_bones.new(key);b.head=p;b.tail=p+V((0,5,0))
    if parent:b.parent=arm.edit_bones[parent]
bpy.ops.object.mode_set(mode='OBJECT')
for key,ob in wolf.items():
    ob.parent=rig
    g=ob.vertex_groups.new(name=key)
    g.add(list(range(len(ob.data.vertices))),1,'REPLACE')
    mod=ob.modifiers.new("啸月",type="ARMATURE");mod.object=rig
scene.frame_start=1;scene.frame_end=51;scene.render.fps=20
for i,name in [(1,"守护"),(18,"长啸"),(35,"扑杀")]:scene.timeline_markers.new(name,frame=i)
def rotate(key,y,z=0,x=0):
    b=rig.pose.bones[key];b.rotation_mode='XYZ'
    b.rotation_euler=(radians(x),radians(y),radians(z))
    b.keyframe_insert(data_path="rotation_euler",frame=f,group=key)
for f in range(1,52):
    seq,t=divmod(f-1,17);t/=16
    breath=sin(tau*t) if seq==0 else 0
    howl=sin(pi*t)**.78 if seq==1 else 0
    leap=sin(pi*t)**1.45 if seq==2 else 0
    paw=sin(pi*t*1.24)*leap
    rotate("Ruff",-2*breath-13*howl+11*leap,1.9*breath)
    rotate("Skull",-1.8*breath-29*howl+5*leap,-4*leap)
    rotate("Jaw",5+3*breath+22*howl+17*leap)
    rotate("Tail",5*breath+17*howl+9*leap,13*sin(t*tau))
    rotate("Plume",9*sin(t*tau-.4)+11*leap,13*sin(t*tau-1))
    for s in [-1,1]:
        for rear in [False,True]:
            name=('Hind' if rear else 'Fore')+('.L' if s<0 else '.R')
            rotate(name, (38+s*11)*leap if rear else -(45+15*s)*leap-12*paw,0,s*8*leap)
            rotate(name+' · Shin',-14*leap if rear else -31*paw)
            rotate(name+' · Paw',22*leap if rear else 32*leap+8*paw)
export(wolf,51,rig)
(root/'Data'/'ManualModels.wxa').write_bytes(b'WXMM01'+zlib.compress(data,9))
scene.frame_set(1)
scene.render.engine="BLENDER_WORKBENCH"
shade=scene.display.shading;shade.light='STUDIO';shade.color_type='MATERIAL'
shade.show_cavity=True;shade.cavity_type='WORLD';shade.curvature_ridge_factor=1.1
shade.show_specular_highlight=True;scene.view_settings.view_transform="Standard";scene.view_settings.exposure=.55
scene.world=bpy.data.worlds.new('雾');scene.world.color=(.085,.131,.177)
scene.render.resolution_x=1280;scene.render.resolution_y=900;scene.render.resolution_percentage=100
cam=bpy.data.objects.new("观测",bpy.data.cameras.new("正交"));scene.collection.objects.link(cam);scene.camera=cam
cam.data.type='ORTHO'
def view(at,distance,span):
    cam.location=V(at)+V(distance);cam.rotation_euler=(-V(distance)).to_track_quat('-Z','Y').to_euler()
    cam.data.ortho_scale=span
def render(name):
    scene.render.filepath=str(source/(name+'.png'))
    bpy.ops.render.render(write_still=True)
view((0,0,34),(120,-280,85),177)
for a in ctx.screen.areas:
    if a.type=='VIEW_3D':
        space=a.spaces.active;space.shading.color_type='MATERIAL'
        space.region_3d.view_distance=145;space.region_3d.view_location=(0,0,32)
        space.region_3d.view_rotation=cam.rotation_euler.to_quaternion()
        space.region_3d.view_perspective='ORTHO';space.overlay.show_overlays=False
bpy.ops.wm.save_as_mainfile(filepath=str(source/'Jian-YueLang.blend'),compress=True)
for ob in sword.values():ob.hide_render=True
render("wolf")
scene.frame_set(42);view((0,0,33),(210,-260,70),177);render("wolf-pounce")
for ob in wolf.values():ob.hide_render=True
for ob in sword.values():ob.hide_render=False
scene.render.resolution_y=470
view((-3,-50,10),(33,-74,120),46);render("blade")

