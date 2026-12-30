"""Shared modelling primitives for the travelling collection (Blender, Z up)."""
import bpy, math
from math import *
from mathutils import Vector
from functools import lru_cache

@lru_cache(None)
def mat(hexstr,metal=0,rough=.45,glow=0):
    hx=hexstr.lstrip('#')
    col=tuple(((int(hx[j:j+2],16)/255+.055)/1.055)**2.4 for j in (0,2,4))+(1.,)
    m=bpy.data.materials.new(hx)
    m.diffuse_color=col
    m.use_nodes=True
    node=m.node_tree.nodes.get('Principled BSDF')
    node.inputs['Base Color'].default_value=col
    node.inputs['Metallic'].default_value=metal
    node.inputs['Roughness'].default_value=rough
    if glow:
        node.inputs['Emission Color'].default_value=col
        node.inputs['Emission Strength'].default_value=glow
    return m

def grain(a,b):
    m=mat(a,0,.32)
    t=m.node_tree
    tc=t.nodes.new('ShaderNodeTexCoord')
    scale=t.nodes.new('ShaderNodeVectorMath')
    scale.operation='MULTIPLY'
    scale.inputs[1].default_value=(1.3,10,4.8)
    tex=t.nodes.new('ShaderNodeTexNoise')
    tex.inputs['Scale'].default_value=3
    tex.inputs['Detail'].default_value=3
    c=t.nodes.new('ShaderNodeValToRGB')
    for e,k,v in zip(c.color_ramp.elements,(a,b),(.26,.77)):
        e.position=v
        e.color=mat(k).diffuse_color
    for f,g in ((tc.outputs['Generated'],scale.inputs[0]),(scale.outputs[0],tex.inputs['Vector']),(tex.outputs['Fac'],c.inputs[0]),(c.outputs[0],t.nodes.get('Principled BSDF').inputs['Base Color'])):
        t.links.new(f,g)
    return m
wood=grain('60291e','a95632')
darkwood=grain('291316','653323')
ebony=grain('171221','35212a')
gold=mat('efb650',.73,.275)
brass=mat('c18136',.68,.34)
jade=mat('51ae99',.13,.24)
porcelain=mat('f1f5e6',.04,.215)
paper=mat('ffe7b4',0,.62)
ink=mat('252431',.04,.46)
red=mat('ba3822',.09,.34)
tea_green=mat('78af70',.02,.41)
def finish(o,m,bevel=0):
    if m is not None:o.data.materials.append(mat(m) if isinstance(m,str) else m)
    if bevel>0:
        b=o.modifiers.new('polished edges','BEVEL')
        b.width=bevel;b.segments=3;b.harden_normals=True
        b.limit_method='ANGLE'
        b.angle_limit=.42
        o.modifiers.new('weighted faces','WEIGHTED_NORMAL')
    return o
def mesh(name,verts,faces,m,smooth=False,bevel=0):
    data=bpy.data.meshes.new(name)
    data.from_pydata(verts,[],faces)
    data.update()
    o=bpy.data.objects.new(name,data)
    bpy.context.collection.objects.link(o)
    if smooth:data.polygons.foreach_set('use_smooth',[True]*len(data.polygons))
    return finish(o,m,bevel)
def box(pos,dims,m,bevel=0,rot=(0,0,0)):
    a,b,c=(v*.5 for v in dims)
    verts=[(x,y,z) for z in (-c,c) for (x,y) in ((-a,-b),(a,-b),(a,b),(-a,b))]
    o=mesh('joinery',verts,[(3,2,1,0),(4,5,6,7)]+[(i,(i+1)%4,(i+1)%4+4,i+4) for i in range(4)],m,bevel=bevel)
    o.location=pos;o.rotation_euler=rot
    return o
def lathe(pos,profile,m,n=48):
    vs=[];fs=[]
    for i,(r,z) in enumerate(profile):
        for j in range(n):
            a=tau*j/n
            vs.append((max(.00005,r)*cos(a),max(.00005,r)*sin(a),z))
            if i:
                v=(i-1)*n
                k=v+(j+1)%n
                fs.append((v+j,k,k+n,v+j+n))
    o=mesh('turned',vs,fs,m,True)
    o.location=pos
    return o
def cyl(pos,r,h,m,bevel=0,rot=(0,0,0),n=48):
    vs=[(r*cos(tau*j/n),r*sin(tau*j/n),z) for z in (-h/2,h/2) for j in range(n)]
    faces=[tuple(reversed(range(n))),tuple(range(n,n*2))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)]
    o=mesh('cylinder',vs,faces,m,bevel=bevel)
    for poly in list(o.data.polygons)[2:]:poly.use_smooth=True
    o.location=pos;o.rotation_euler=rot;return o
def ball(pos,radii,m,rot=(0,0,0)):
    o=lathe(pos,[(cos(j*pi/16),sin(j*pi/16)) for j in range(-8,9)],m,28)
    o.scale=(radii,)*3 if isinstance(radii,(int,float)) else radii
    o.rotation_euler=rot;return o
def ring(pos,r,tube,m,rot=(0,0,0)):
    o=lathe(pos,[(r+tube*cos(j*tau/12),tube*sin(j*tau/12)) for j in range(13)],m)
    o.rotation_euler=rot;return o
def tube(points,r,m,closed=False):
    curve=bpy.data.curves.new('inlay','CURVE')
    curve.dimensions='3D';curve.bevel_depth=r;curve.bevel_resolution=2;curve.use_fill_caps=True
    s=curve.splines.new('POLY');s.points.add(len(points)-1);s.use_cyclic_u=closed
    for p,pt in zip(s.points,points):p.co=(*pt,1)
    o=bpy.data.objects.new('inlay',curve);bpy.context.collection.objects.link(o)
    return finish(o,m)
def rod(a,b,r,m):
    a,b=Vector(a),Vector(b)
    o=cyl((a+b)*.5,r,(a-b).length,m,n=24)
    o.rotation_euler=(b-a).to_track_quat('Z','Y').to_euler()
    return o

