"""Compare the exact previous public packages; the pass is cosmetic only."""
from pathlib import Path
import hashlib
import struct
import sys
from zipfile import ZipFile
previous,current=map(Path,sys.argv[1:3])
names=['Seax','Tanto','ClearingMachete','Bowie','Kukri','Tang','Arcback','Sawback','Broadcleaver']
visual={f'BladeForge/Resources/{n}.mse' for n in names}|{f'BladeForge/UIAtlases/ItemIconAtlas/maryBlade{n}.png' for n in names}
allowed={'BladeForge/BladeForge.dll','BladeForge/ModInfo.xml'}
pin={'client':'7b2abbbdd70360c4c7a65e4ee79b250f51094834b33804528ad4d82d0697423f',
     'server':'52b5e18b4288643682f2a1a025d5bdaff8a963b2f7706a3dfc8e0cdd964fe708'}
def mesh(data):
    magic,n,s=struct.unpack_from('<4sii',data);assert magic==b'MSE1' and s==8
    assert len(data)==12+34*n+15*s and n%3==0
    ys=[struct.unpack_from('<f',data,16+32*i)[0] for i in range(n)]
    return n,min(ys),max(ys)
for side in ('client','server'):
    base=previous/f'BladeForge-v1.0.1-{side}-PC-V3.5.0.zip'
    assert hashlib.sha256(base.read_bytes()).hexdigest()==pin[side]
    update=current/f'BladeForge-v1.0.2-{side}-PC-V3.5.0.zip'
    with ZipFile(base) as a,ZipFile(update) as b:
        assert a.testzip() is None and b.testzip() is None
        old={p for p in a.namelist() if p.startswith('BladeForge/')}
        assert old=={p for p in b.namelist() if p.startswith('BladeForge/')}
        changed={p for p in old if a.read(p)!=b.read(p)}
        assert changed==allowed|(visual if side=='client' else set()), changed
        if side=='client':
            for item in names:
                key=f'BladeForge/Resources/{item}.mse'
                c,low,high=mesh(a.read(key));n,l,h=mesh(b.read(key))
                assert 9000<=n<=24000 and n>=c*1.45 and abs(low-l)<1e-5 and abs(high-h)<1e-5,(item,c,n,low,l,high,h)
                print(f'{item}: {c//3} → {n//3} triangles; grip bounds unchanged')
print('All nine meshes and icons replaced; every gameplay XML and the shared parts icon identical on both targets.')
