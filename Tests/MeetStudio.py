"""Common Blender camera, lighting, materials and geometry for the tournament."""
import bpy, sys, math, random
from pathlib import Path
from math import sin, cos, pi, tau, radians, sqrt
from mathutils import Vector as V
out, store = [Path(s).resolve() for s in sys.argv[sys.argv.index("--")+1:][:2]]
for dest in (out,store):dest.mkdir(parents=True,exist_ok=True)
proof="--proof" in sys.argv
R=random.Random(7428)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
scene=bpy.context.scene
scene.name="问仙 · 天衡台"
scene.render.engine='CYCLES'
scene.render.film_transparent=True
scene.render.image_settings.file_format='PNG'
scene.render.image_settings.color_mode='RGBA'
scene.render.resolution_percentage=100
scene.render.dither_intensity=0
scene.render.filter_size=1.25
scene.view_settings.view_transform='Standard'
scene.cycles.samples=4 if proof else 14
scene.cycles.max_bounces=4
scene.cycles.diffuse_bounces=1
scene.cycles.use_denoising=True
scene.world=bpy.data.worlds.new('山岚')
scene.world.use_nodes=True
sky=scene.world.node_tree.nodes.get("Background")
sky.inputs[0].default_value=(.46,.62,.89,1)
sky.inputs[1].default_value=.8
def link(name,data,group=None):
    obj=bpy.data.objects.new(name,data)
    (group or scene.collection).objects.link(obj)
    return obj
for key,d,energy,c,angle in [('昼光',(-.69,-.48,.96),2.95,(1,.884,.68),9),('漫射',(.32,.8,.53),.68,(.76,.88,1),20)]:
    lamp=link(key,bpy.data.lights.new(key,'SUN'))
    lamp.data.energy,lamp.data.color,lamp.data.angle=energy,c,radians(angle)
    lamp.location=V(d)*360
    lamp.rotation_euler=V(d).to_track_quat('Z','Y').to_euler()
cam=link("正交 · 松岭",bpy.data.cameras.new("等距 2:1"))
cam.data.type='ORTHO'
cam.data.clip_end=2000
cam.rotation_euler=(pi/3,0,0)
scene.camera=cam

def rgb(s):
    return tuple(((int(s[i:i+2],16)/255+.055)/1.055)**2.4 for i in [0,2,4])+(1,)
def mat(name,c1,c2=None,scale=.19,metal=0,grain=.13,alpha=1):
    m=bpy.data.materials.new(name)
    m.diffuse_color=rgb(c1)
    m.use_nodes=True
    graph=m.node_tree
    p=graph.nodes.get('Principled BSDF')
    p.inputs['Base Color'].default_value=rgb(c1)
    p.inputs['Metallic'].default_value=metal
    p.inputs['Roughness'].default_value=.78-metal*.33
    p.inputs['Alpha'].default_value=alpha
    if c2:
        def node(kind,x,y):
            item=graph.nodes.new('ShaderNode'+kind)
            item.location=(x,y)
            return item
        uv=node('TexCoord',-1200,0)
        n=node('TexNoise',-1000,0)
        n.inputs['Scale'].default_value=scale
        n.inputs['Detail'].default_value=5
        n.inputs['Roughness'].default_value=.69
        graph.links.new(uv.outputs['Object'],n.inputs['Vector'])
        col=node('ValToRGB',-720,100)
        for e,pos,c in zip(col.color_ramp.elements,(.29,.71),(c1,c2)):
            e.position=pos;e.color=rgb(c)
        graph.links.new(n.outputs['Fac'],col.inputs['Fac'])
        graph.links.new(col.outputs[0],p.inputs['Base Color'])
        bump=node('Bump',-430,-190)
        bump.inputs['Strength'].default_value=grain
        bump.inputs['Distance'].default_value=.56
        graph.links.new(n.outputs[0],bump.inputs['Height'])
        graph.links.new(bump.outputs[0],p.inputs['Normal'])
    return m

flags=[]
def part(name):
    col=bpy.data.collections.new(name)
    scene.collection.children.link(col)
    flags.append(col)
    return col
class Model:
    def __init__(self,name,parent,bevel=0):
        self.name,self.parent,self.bevel=name,parent,bevel
        self.v=[];self.f=[];self.mi=[];self.mats=[]
    def face(self,index,material):
        self.f.append(tuple(index))
        if material not in self.mats:self.mats.append(material)
        self.mi.append(self.mats.index(material))
    def sheet(self,points,material):
        at=len(self.v);self.v.extend(points)
        self.face(range(at,len(self.v)),material)
    def loft(self,rows,material):
        start=len(self.v);n=len(rows[0])
        for row in rows:self.v.extend(row)
        self.face(range(start+n-1,start-1,-1),material)
        for k in range(len(rows)-1):
            a=start+k*n
            for j in range(n):
                b=a+(j+1)%n
                self.face((a+j,b,b+n,a+j+n),material)
        a=len(self.v)-n
        self.face(range(a,a+n),material)
    def stone(self,points,z,h,material):
        self.loft([[(x,y,zz) for x,y in points] for zz in (z,z+h)],material)
    def box(self,x,y,z,w,d,h,m):
        self.stone([(x+w*a/2,y+d*b/2) for a,b in [(-1,-1),(1,-1),(1,1),(-1,1)]],z,h,m)
    def disk(self,x,y,z,r,h,m,n=64):
        self.stone([(x+r*cos(tau*i/n),y+r*sin(tau*i/n)) for i in range(n)],z,h,m)
    def lathe(self,x,y,profile,m,n=16):
        self.loft([[(x+r*cos(tau*i/n),y+r*sin(tau*i/n),z) for i in range(n)] for z,r in profile],m)
    def ring(self,ri,ro,z,height,m,start=0,span=tau,n=144):
        # Distinct, closed annular courses, with real reveals along the edges.
        at=len(self.v)
        for j in range(n+1):
            a=start+span*j/n
            for r,h in ((ri,z),(ro,z),(ro,z+height),(ri,z+height)):
                self.v.append((r*cos(a),r*sin(a),h))
        for i in range(n):
            a=at+i*4
            for j in range(4):
                b=a+(j+1)%4
                self.face((a+j,a+j+4,b+4,b),m)
        if span<tau:
            self.face(range(at,at+4),m)
            self.face(reversed(range(at+n*4,at+n*4+4)),m)
    def rod(self,a,b,r,m,n=10):
        x=(V(b)-V(a)).normalized()
        y=x.orthogonal().normalized();z=x.cross(y)
        self.loft([[V(v)+r*(y*cos(tau*j/n)+z*sin(tau*j/n)) for j in range(n)] for v in (a,b)],m)
    def build(self):
        mesh=bpy.data.meshes.new(self.name)
        mesh.from_pydata(self.v,[],self.f)
        for m in self.mats:mesh.materials.append(m)
        mesh.polygons.foreach_set("material_index",self.mi)
        mesh.update()
        obj=link(self.name,mesh,self.parent)
        if self.bevel:
            mod=obj.modifiers.new("磨边",'BEVEL')
            mod.width=self.bevel;mod.segments=2
            mod.harden_normals=True;mod.use_clamp_overlap=False
            mod.limit_method="ANGLE";mod.angle_limit=.47
            obj.modifiers.new("平整石面",'WEIGHTED_NORMAL')
        return obj
jade=mat('玄青地','223941','416160',.25,.16)
mortar=mat('灰浆','3f4c50','58655d')
rubble=mat('暗青岩','464f53','8b9388')
antique=mat('古铜','855629','d4974b',.27,.42)
gold=mat('金箔','cd8a34','ffdf86',.37,.28,.065)
ivory=mat('白玉','bdc1a7','ebddb8',.24)
clay=mat('陶瓦','194149','457470',.26,.13)
cedar=mat('漆木','46231c','89452c')
brass=mat('莲子','e3a949','ffe098',.4,.22,.075)
stones=[mat('青石 %02d'%i,a,b,.133,0,.18) for i,(a,b) in enumerate([
 ('747f7f','b8bbaa'),('718083','b1b7ae'),('808884','c1c4b7'),
 ('717e7c','a8b1aa'),('858c85','bdbead'),('748180','b4bab0'),('788788','bfc3b5')])]
light=[mat('石栏 %02d'%i,a,b,.143) for i,(a,b) in enumerate([('a4a89a','d3cdb6'),('919e96','cccebb'),('92a19e','c2c1ad')])]
shade=[mat('草荫 %02d'%i,'202e28',alpha=a) for i,a in enumerate([.095,.19,.29,.5])]
def shadow(parent,x,y,z,w,d):
    dark=Model('落影',parent)
    for i,scale in enumerate([1.095,1.052,1.02,.97]):
        dark.sheet([(x+w*scale*cos(a*tau/96),y+d*scale*sin(a*tau/96),z+.035*i) for a in range(96)],shade[i])
    obj=dark.build();obj.visible_shadow=False

def frame(width,height,rise=0):
    sc=2 if proof else 4
    scene.render.resolution_x,scene.render.resolution_y=width*sc,height*sc
    cam.data.ortho_scale=max(width,height)
    cam.location=(0,-600*cos(pi/6),300+rise/cos(pi/6))
def render(col,name,width,height,rise=0):
    if "--only" in sys.argv and name not in sys.argv: return
    for layer in flags:layer.hide_render=layer!=col
    frame(width,height,rise)
    scene.render.filepath=str(out/(name+".png"))
    bpy.ops.render.render(write_still=True)
