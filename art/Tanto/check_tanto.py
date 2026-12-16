"""Check the exact serialized art payload and PNG, without starting the game."""
from pathlib import Path
from hashlib import sha256
from math import isfinite
import struct,sys
from PIL import Image

mesh,icon,preview=map(Path,sys.argv[1:])
data=mesh.read_bytes()
magic,n,groups=struct.unpack_from('<4sii',data)
assert magic==b'MSE1' and n==3234 and groups==8
assert len(data)==12+34*n+15*groups
v=tuple(struct.iter_unpack('<8f', data[12:12+32*n]))
assert len(v)==n and all(isfinite(x) and abs(x)<8 for q in v for x in q)
assert all(.95<sum(x*x for x in q[3:6])<1.05 for q in v)
y=[q[1] for q in v]
assert -.352<min(y)<-.348 and .623<max(y)<.626
used=set()
pos=12+32*n
for i in range(groups):
 a,b,c,m,r,j=struct.unpack_from('<3Bffi',data,pos);pos+=15
 assert 0<=m<=1 and 0<=r<=1 and j>0 and j%3==0
 indices=struct.unpack_from(f'<{j}H',data,pos);pos+=2*j
 assert all(k<n for k in indices)
 assert len(set(indices))==j and not used.intersection(indices)
 used.update(indices)
 for k in range(0,j,3):
  x,y,z=(v[indices[k+o]][:3] for o in range(3))
  a=[y[l]-x[l] for l in range(3)]; b=[z[l]-x[l] for l in range(3)]
  assert sum((a[l]*b[(l+1)%3]-b[l]*a[(l+1)%3])**2 for l in range(3))>0
assert pos==len(data) and used==set(range(n))
stride=1
for p,s in [(icon,128),(preview,768)]:
 im=Image.open(p)
 assert im.size==(s,s) and im.mode=='RGBA'
 a=im.getchannel('A');b=a.getbbox()
 assert a.getextrema()==(0,255) and min(b[0],b[1],s-b[2],s-b[3])>4
 print(p,im.size,b,sha256(p.read_bytes()).hexdigest())
print(f'{n//3} nondegenerate triangles, {groups} surface groups, compatible MSE1 byte layout. SHA-256:',sha256(data).hexdigest())
