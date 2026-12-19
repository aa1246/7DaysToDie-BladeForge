"""Read the game exports, including every pixel stream, independently of the art generator."""
from hashlib import sha256
from pathlib import Path
from zipfile import ZipFile
import sys, struct, io
import numpy as np
from PIL import Image
from xml.etree import ElementTree as et

base,new=map(Path,sys.argv[1:3])
models='Seax Tanto ClearingMachete Bowie Kukri Tang Arcback Sawback Broadcleaver'.split()
assert len(models)==9
old={'client':'1805dfb9205f409ef98c9729eb73d37519f3b095cfd509226a5e54ecd63c2b9e','server':'57bec505f1a06f08c6bac00f17d4d85319df883fc7c3066f5369d2cc98e6d66e'}
meshes={f'BladeForge/Resources/{s}.mse' for s in models}
icons={f'BladeForge/UIAtlases/ItemIconAtlas/maryBlade{s}.png' for s in models}
streams={f'BladeForge/Resources/{s}.rgba' for s in models}
unique=[set(),set(),set()];triangles=0

def validate_mesh(blob,previous):
    magic,n,h=struct.unpack_from('<4sii',blob);assert magic==b'MSE1' and 8000<=n<=24000 and n%3==0 and h==8
    data=np.frombuffer(blob,offset=12,count=n*8,dtype='<f4').astype(float).reshape(n,8)
    oldn=struct.unpack_from('<i',previous,4)[0];y=np.frombuffer(previous,offset=12,count=oldn*8,dtype='<f4').reshape(oldn,8)[:,1]
    assert np.allclose([data[:,1].min(),data[:,1].max()],[y.min(),y.max()],atol=1e-6)
    assert np.isfinite(data).all() and np.max(abs(data))<=8 and data[:,6:].min()>=0 and data[:,6:].max()<=1
    assert np.allclose(np.linalg.norm(data[:,3:6],axis=1),1,atol=.0001)
    delta=np.hypot(data[:,0],data[:,1]-y.min()-.018)
    support=data[delta<=delta.min()+.003,2].max()
    assert delta.min()<.006 and .035<support<.055
    idx=[];offset=12+n*32
    for i in range(h):
        r,g,b,metal,rough,count=struct.unpack_from('<3Bffi',blob,offset);offset+=15
        assert 0<=metal<=1 and 0<=rough<=1 and count>=3 and count%3==0
        tri=np.frombuffer(blob,'<u2',count=count,offset=offset);offset+=count*2
        idx.extend(tri.tolist())
        a,b,c=data[tri].reshape(-1,3,8).transpose((1,0,2))
        u,v=b-a,c-a;face=np.cross(u[:,:3],v[:,:3]);normal=(a+b+c)[:,3:6]
        assert (np.linalg.norm(face,axis=1)>1e-14).all() and ((face*normal).sum(axis=1)>0).all()
        assert (np.abs(u[:,6]*v[:,7]-u[:,7]*v[:,6])>1e-12).all()
        if i in (0,1):assert (np.ptp(np.stack((a[:,7],b[:,7],c[:,7])),axis=0)<.12).all()
    assert offset==len(blob) and sorted(idx)==list(range(n))
    return n//3

def validate_textures(blob):
    assert len(blob)==4325376
    off=0
    for slot in range(8):
        n=512 if not slot else 256
        for i,size in enumerate((n,n//2,n//2)):
            raw=blob[off:off+size**2*4];off+=len(raw);unique[i].add(sha256(raw).digest())
            px=np.frombuffer(raw,np.uint8).reshape(-1,4)
            if i==0:assert (px[:,3]==255).all() and px[:,:3].std()>3
            if i==1:assert (px[:,3]==255).all() and (px[:,2]>127).all() and np.abs(np.linalg.norm(px[:,:3]/127.5-1,axis=1)-1).max()<.015
            if i==2:assert (px[:,1:3]==0).all() and np.ptp(px[:,3])>3
    assert off==len(blob)

for side,digest in old.items():
    previous=base/f'BladeForge-v1.0.6-{side}-PC-V3.5.0.zip'
    assert sha256(previous.read_bytes()).hexdigest()==digest
    with ZipFile(previous) as a,ZipFile(new/f'BladeForge-v1.0.7-{side}-PC-V3.5.0.zip') as b:
        assert a.testzip() is None and b.testzip() is None
        before={p for p in a.namelist() if p.startswith('BladeForge/')}
        after={p for p in b.namelist() if p.startswith('BladeForge/')}
        assert len(b.namelist())==len(set(b.namelist()))
        assert after==before|(streams if side=='client' else set())
        changed={p for p in before if a.read(p)!=b.read(p)}
        expected={'BladeForge/ModInfo.xml','BladeForge/BladeForge.dll'}
        if side=='client':expected|=icons|meshes|{'BladeForge/MaryModule.xml'}
        assert changed==expected,changed^expected
        assert et.fromstring(b.read('BladeForge/ModInfo.xml')).find('Version').get('value')=='1.0.7'
        if side=='client':
            fields=et.fromstring(b.read('BladeForge/MaryModule.xml')).findall('Field')
            assert sum(f.get('max')=='9' for f in fields)==2
            for name in models:
                p='BladeForge/Resources/'+name
                triangles+=validate_mesh(b.read(p+'.mse'),a.read(p+'.mse'))
                validate_textures(b.read(p+'.rgba'))
                im=Image.open(io.BytesIO(b.read(f'BladeForge/UIAtlases/ItemIconAtlas/maryBlade{name}.png')))
                assert im.size==(128,128) and im.mode=='RGBA' and im.getchannel('A').getextrema()==(0,255)
        else:assert not any('/Resources/' in p or '/UIAtlases/' in p or p.endswith('MaryModule.xml') for p in after)
assert [len(x) for x in unique]==[72,72,72]
assert triangles==52812
print('9 meshes,',triangles,'triangles, 216 distinct baked maps, 9 transparent icons, identical gameplay XML, client-only visual assets verified.')
