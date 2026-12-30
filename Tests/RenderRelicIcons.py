"""Render the integrated relic, skiff and flying sword meshes using the same panel lighting."""
from RenderArsenal import ROOT, raster
from PIL import Image
import numpy as np
import math, io, struct, zlib

def models():
    b=(ROOT/'Data/RelicModels.wxa').read_bytes()
    assert b[:6]==b'WXRA01'
    f=io.BytesIO(zlib.decompress(b[6:]))
    assert struct.unpack('<i',f.read(4))[0]==12
    for i in range(12):
        n,count=struct.unpack('<ii',f.read(8))
        t=np.frombuffer(f.read(n*14),[('p','3i2'),('n','3i1'),('c','3B'),('uv','2B')])
        idx=np.frombuffer(f.read(count*2),'<u2').reshape(-1,3)
        yield t['p'].astype('f')/32000,idx,t['c']
    with (ROOT/'Data/FlightModels.wxa').open('rb') as f:
        assert f.read(6)==b'WX3D01'
        f.seek(16*112*(96*16+12)+16*4,1)
        sizes=np.frombuffer(f.read((54+1728+432)*4),'<u4')
        for size in sizes[:2]:
            t=np.frombuffer(zlib.decompress(f.read(int(size))),[('p','3f'),('c','3B')])
            yield t['p'],np.arange(len(t)).reshape(-1,3),t['c']

def main():
    atlas=np.zeros((2*100,7*80,4),'B')
    for i,(xyz,ids,rgb) in enumerate(models()):
        yaw={5:-.55,8:-.51,11:.12,12:-.52,13:-.59}.get(i,.18)
        tilt=.31 if i in (8,10) else .14
        roll=.56 if i in (0,6,9) else .2 if i in (1,3) else 0
        sn,cs=math.sin,math.cos
        x,y,z=xyz.T
        if i>=12:
            u=x*cs(yaw)-y*sn(yaw);v=y*cs(yaw)+x*sn(yaw);a=.7 if i==12 else 1.26
            v,d=v*sn(a)+z*cs(a),z*sn(a)-v*cs(a)
        else:
            u=x*cs(yaw)+z*sn(yaw);d=z*cs(yaw)-x*sn(yaw)
            v,d=y*cs(tilt)-d*sn(tilt),d*cs(tilt)+y*sn(tilt)
        p=np.stack([u*cs(roll)+v*sn(roll),u*sn(roll)-v*cs(roll),d],1)
        s=raster(p,ids,rgb,320,400)
        alpha=s[:,:,3];rim=alpha.copy()
        for ax in [0,1]:
            rim=np.maximum.reduce([np.roll(rim,j,axis=ax) for j in range(-4,5)])
        s+=(rim-alpha)[:,:,None]*np.array([.06,.08,.1,.9])
        px=s.reshape(100,4,80,4,4).mean((1,3))
        px[:,:,:3]/=np.maximum(.001,px[:,:,3:])
        assert px[:,:,3].sum()>120
        r,c=divmod(i,7)
        atlas[r*100:r*100+100,c*80:c*80+80]=np.rint(px.clip(0,1)*255).astype('B')
    Image.fromarray(atlas).save(ROOT/'Data/RelicIcons.png')
if __name__=='__main__':main()
