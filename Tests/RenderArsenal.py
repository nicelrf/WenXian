"""Offline orthographic rasterizer for ForgeArsenal.py. Python 3 with numpy and Pillow.
Reads the exact shipping vertices, indices and pigments. No UI-specific weapon geometry.
"""
import struct, io, zlib, math
from pathlib import Path
from concurrent.futures import ProcessPoolExecutor
import numpy as np
from PIL import Image
ROOT=Path(__file__).resolve().parents[1]
OUT=ROOT.parent/'Checks/Weapon148'
FORMS='剑 刀 枪 戟 战斧 金锤 拳套 法杖 长弓'.split()
COLS=16
ROWS=10

def read():
    binary=(ROOT/'Data/Arsenal.wxa').read_bytes()
    assert binary[:6]==b'WXAR01'
    offset,n=struct.unpack_from('<ii',binary,6)
    f=io.BytesIO(zlib.decompress(binary[14:]));f.seek(offset)
    for _ in range(n):
        key,s,r,a,L=struct.unpack('<iBBBB',f.read(8));name=f.read(L).decode()
        tip=struct.unpack('<3f',f.read(12))
        v,t=struct.unpack('<ii',f.read(8))
        xyz=np.frombuffer(f.read(v*12),'<f4').reshape(-1,3)
        index=np.frombuffer(f.read(t*2),'<u2').reshape(-1,3)
        colors=np.frombuffer(f.read(v*3),'B').reshape(-1,3)
        f.read(v*2)
        slot=144+r-1 if a==4 else s*16+(r-1)*4+a
        yield slot,key,name,s,xyz,index,colors
    assert not f.read(1)

def camera(points,style,back=False,angle=None):
    # Screen right, down, towards camera. A slight turn catches the facet just off the ridge.
    yaw=math.radians(([17,16,15,15,25,32,62,17,16][style] if angle is None else angle)+(180 if back else 0))
    tilt=math.radians(13 if style in (4,5) else -23 if style==6 else 5)
    roll=math.radians([33,34,35,30,24,25,158,26,31][style])
    sn,cs=math.sin,math.cos
    x,y,z=points.T
    u=y*cs(yaw)-x*sn(yaw);d=x*cs(yaw)+y*sn(yaw)
    v=z*cs(tilt)-d*sn(tilt);d=d*cs(tilt)+z*sn(tilt)
    return np.stack([u*cs(roll)+v*sn(roll),u*sn(roll)-v*cs(roll),d],1)

def raster(p,idx,rgb,w,h):
    # Depth test all covered subsamples. Index order and diagonal splits match Godot.
    size=np.ptp(p[:,:2],axis=0)
    p=p*min((w*.908)/size[0],(h*.92)/size[1])
    p[:,:2]+=[w/2,h/2]-(p[:,:2].max(0)+p[:,:2].min(0))/2
    tri=p[idx];lo=np.ceil(tri[:,:,:2].min(1)).astype('i')
    dim=np.maximum(0,np.floor(tri[:,:,:2].max(1)).astype('i')-lo+1)
    a,b,c=tri.transpose(1,0,2);u=b-a;v=c-a
    normal=np.cross(u,v);det=normal[:,2]
    samples=dim.prod(1)*(abs(det)>1e-5)
    pix=np.repeat(np.arange(len(tri),dtype='i'),samples)
    local=np.arange(len(pix),dtype='i')-(samples.cumsum()-samples)[pix].astype('i')
    X=lo[pix,0]+local%dim[pix,0]
    Y=lo[pix,1]+local//dim[pix,0]
    x=X-a[pix,0];y=Y-a[pix,1]
    f=(x*v[pix,1]-y*v[pix,0])/det[pix]
    g=(y*u[pix,0]-x*u[pix,1])/det[pix]
    inside=(f>=0)&(g>=0)&(f+g<=1)
    t=pix[inside];f=f[inside];g=g[inside]
    j=Y[inside]*w+X[inside]
    depth=a[t,2]+f*u[t,2]+g*v[t,2]
    zbuf=np.full(w*h,-np.inf,depth.dtype)
    np.maximum.at(zbuf,j,depth)
    front=depth==zbuf[j]
    j=j[front];t=t[front];f=f[front,None];g=g[front,None]
    normal/=np.maximum(1e-9,np.linalg.norm(normal,axis=1)[:,None])
    normal[normal[:,2]<0]*=-1
    # Cool skylight, warm key and narrow metal reflections.
    N=normal[t]
    key=np.maximum(0,N@[-.46,-.52,.72])
    sheen=np.maximum(0,N@[-.27,-.29,.916])**34
    rim=np.maximum(0,N@[.81,.45,.37])**6
    c0,c1,c2=(rgb[idx[t]].astype('f')/255).transpose(1,0,2)
    colour=(1-f-g)*c0+f*c1+g*c2
    light=colour*(.68+.48*key[:,None]) + (sheen*.47+rim*.33)[:,None]*[.91,.98,1.]
    out=np.zeros((w*h,4),'f')
    out[j,:3]=np.clip((light-.38)*1.12+.38,0,1)
    out[j,3]=1
    return out.reshape(h,w,4)

def render(record):
    slot,key,name,style,xyz,idx,col=record
    p=camera(xyz,style)
    if style==6:
        # Pair the actual two gauntlets. A reversed yaw reveals the opposite plate.
        q=camera(xyz,style,True)
        p+=np.array([-.068,-.084,-.11]);q+=np.array([.068,.084,.11])
        p=np.vstack([p,q]);idx=np.vstack([idx,idx+len(xyz)]);col=np.vstack([col,col])
    W,H=480,600
    surface=raster(p,idx,col,W,H)
    alpha=surface[:,:,3]
    result=[]
    for size in [40,80,160]:
        # Dark ink by depth coverage, for both the parchment and the jade slots.
        k=W//size
        radius={40:9,80:6,160:4}[size]
        rim=alpha.copy()
        for axis in [0,1]:
            start=rim.copy()
            for step in range(1,radius+1):
                np.maximum(rim,np.roll(start,step,axis=axis),out=rim)
                np.maximum(rim,np.roll(start,-step,axis=axis),out=rim)
        ink=(rim-alpha)*.88
        rgba=surface.copy()
        rgba[:,:,:3]+=ink[:,:,None]*[.069,.103,.137]
        rgba[:,:,3]+=ink
        # Supersampled coverage in premultiplied space.
        pixels=rgba.reshape(H//k,k,W//k,k,4).mean((1,3))
        pixels[:,:,:3]/=np.maximum(1e-6,pixels[:,:,3:])
        z=np.rint(pixels.clip(0,1)*255).astype('B')
        assert not z[[0,-1],:,3].any() and not z[:,[0,-1],3].any(),name
        result.append(z)
    return slot,key,name,style,result

def main():
    entries=list(read())
    assert sorted(t[0] for t in entries)==list(range(148))
    output=[np.zeros((ROWS*w*5//4,COLS*w,4),'B') for w in [40,80,160]]
    items=[]
    with ProcessPoolExecutor(max_workers=4) as pool:
        for slot,key,name,style,tiles in pool.map(render,entries,chunksize=3):
            for sheet,tile in zip(output,tiles):
                h,w,_=tile.shape;x=slot%COLS*w;y=slot//COLS*h
                sheet[y:y+h,x:x+w]=tile
            items.append((slot,key,name,style))
    for w,sheet in zip([40,80,160],output):
        # Reject silhouettes that differ only by colour, even in the smallest baked tier.
        planes=sheet.reshape(ROWS,w*5//4,COLS,w,4).transpose(0,2,1,3,4).reshape(-1,w*5//4,w,4)[:148,:,:,3]
        seen={}
        for i,alpha in enumerate(planes):
            mask=(alpha>115).tobytes()
            if mask in seen:print('DUP',w,i,seen[mask])
            seen[mask]=i
        assert len(seen)==148 and (planes>115).sum((1,2)).min()>50
        Image.fromarray(sheet).save(ROOT/f'Data/Arsenal{w}.png')
        print('ATLAS',w,len(planes),'unique masks. Min covered pixels',int((planes>115).sum((1,2)).min()))
    # Self-contained catalogue, accessible offline alongside the rig and screenshots.
    import base64
    uri='data:image/png;base64,'+base64.b64encode((ROOT/'Data/Arsenal160.png').read_bytes()).decode()
    html="""<!DOCTYPE html><html lang="zh"><meta charset="utf-8"><meta name="viewport" content="width=device-width">
<title>问仙 · 百四十八兵</title><style>
body{margin:4vw;background:#112c29;color:#f4ebd1;font:16px 'Microsoft Yahei'}h1,h2,b{font-family:'Source Han Serif CN','SimSun',serif}
h1{font-size:38px;letter-spacing:5px}h2{color:#eec67b;border-bottom:1px solid #638376;padding:18px 0 12px}
main{display:grid;grid-template-columns:repeat(auto-fit,minmax(160px,1fr));gap:8px}article{background:#1c4039;text-align:center;padding:8px 0 18px}
.light article{background:#efe8d5;color:#142e2b}.light small{color:#57695c}small{color:#9bbca9;display:block;font-size:13px;padding:6px}b{font-size:20px;letter-spacing:2px}
button{border:1px solid #b19664;padding:10px 22px;background:#204b42;color:#f7eacc;cursor:pointer}i{display:block;width:160px;height:200px;margin:auto;background-image:url("""+uri+""")}
</style><h1>问仙 · 百四十八兵</h1><p>九类常规兵器与四件神话兵器　 / 　与实装模型共用网格</p>
<button onclick="document.body.classList.toggle('light')">切换纸色与青玉底</button>"""
    for group,title in enumerate(FORMS+['神话']):
        html+=f'<h2>{title}</h2><main>'
        for slot,key,name,style in sorted(items):
            if slot//16!=group:continue
            tag='神话' if group==9 else '攻击 防御 灵力 延寿'.split()[slot%4]
            rank='筑基 结丹 元婴 化神'.split()[slot%4 if group==9 else slot%16//4]
            html+=f'<article><i style="background-position:-{slot%16*160}px -{slot//16*200}px"></i><b>{name}</b><small>{rank} · {tag}</small></article>'
        html+='</main>'
    (OUT/'百四十八兵.html').write_text(html+'</html>',encoding='utf-8')

if __name__=='__main__':main()


