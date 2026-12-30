"""Blender in background mode: --python render.py -- bake_dir tea wine ..."""
from pathlib import Path
import sys,importlib
sys.dont_write_bytecode=True
sys.path.insert(0,str(Path(__file__).resolve().parent))
from studio import *
import os
folder,*batch=sys.argv[sys.argv.index('--')+1:]
dest=Path(folder);dest.mkdir(exist_ok=True,parents=True)
# Width in model units, camera aim above the foot in projected model units.
plans={}
def add(module,width,up,items):
    for name in items.split():plans[name]=(module,width,up)
add('banquet',42,8,'tea wine picnic')
add('banquet',8,1.6,'cup goblet bun')
add('banquet',24,0,'rush')
add('scholar',42,8,'qin weiqi painting0 painting1 painting2 painting3')
add('scholar',22,0,'brush')
add('relics',22,3,'fan flower')
add('relics',54,0,'blade')
add('tokens',16,0,'scroll gift pill pouch')
add('relics',16,0,'fish')
add('relics',8,0,'black white pebble float_tip')
add('relics',28,0,'rod_base rod_tip')
if not batch:batch=list(plans)
scene=bpy.context.scene
scene.render.engine='CYCLES';scene.cycles.device='CPU'
scene.cycles.samples=int(os.getenv('TOUR_SAMPLES','12'))
scene.cycles.use_denoising=True
scene.cycles.max_bounces=4;scene.cycles.diffuse_bounces=2;scene.cycles.glossy_bounces=2
scene.cycles.use_adaptive_sampling=True
scene.render.threads_mode='FIXED';scene.render.threads=int(os.getenv('TOUR_THREADS','5'))
scene.render.film_transparent=True;scene.render.resolution_percentage=100
scene.render.image_settings.file_format='PNG';scene.render.image_settings.color_mode='RGBA'
scene.view_settings.view_transform='AgX'
scene.view_settings.look='AgX - Very High Contrast'
scene.view_settings.exposure=.18
world=scene.world;world.use_nodes=True
world.node_tree.nodes['Background'].inputs['Color'].default_value=(.70,.79,.97,1)
world.node_tree.nodes['Background'].inputs['Strength'].default_value=.46
def light(name,pos,power,size,rgb):
    data=bpy.data.lights.new(name,'AREA');data.energy=power;data.shape='DISK';data.size=size;data.color=rgb
    o=bpy.data.objects.new(name,data);scene.collection.objects.link(o);o.location=pos;o.rotation_euler=(-Vector(pos)).to_track_quat('-Z','Y').to_euler()
def bake(name):
    for o in list(bpy.data.objects):bpy.data.objects.remove(o,do_unlink=True)
    mod,width,up=plans[name]
    if name.startswith('painting'):importlib.import_module(mod).painting(int(name[-1]))
    else:getattr(importlib.import_module(mod),name)()
    cam=bpy.data.cameras.new('orthographic');cam.type='ORTHO';cam.ortho_scale=width
    eye=bpy.data.objects.new('camera',cam);scene.collection.objects.link(eye)
    eye.location=(0,-86.6025404,50+up/.866025404);eye.rotation_euler=(pi/3,0,0);cam.clip_end=200;scene.camera=eye
    light('sun',(-36,-31,58),59000,30,(1,.873,.68))
    light('sky',(44,-19,35),20400,36,(.72,.9,1))
    light('rim',(18,32,46),52500,24,(1,.82,.56))
    light('bounce',(-30,-44,6),7600,32,(.94,.82,.74))
    scene.render.resolution_x=scene.render.resolution_y=int(os.getenv('TOUR_WIDTH','0')) or (512 if width>=40 else 256)
    scene.render.filepath=str(dest/(name+'.png'))
    if os.getenv('TOUR_SAVE','0')=='1':
        scene.render.filepath='//'+name+'.png'
        bpy.ops.wm.save_as_mainfile(filepath=str(dest/(name+'.blend')),compress=True)
        if os.getenv('TOUR_MODELS_ONLY','0')=='1':return
        scene.render.filepath=str(dest/(name+'.png'))
    bpy.ops.render.render(write_still=True)
    print('BAKED',name,flush=True)
for item in batch:bake(item)

