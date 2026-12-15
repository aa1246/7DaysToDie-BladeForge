"""Validation of the isolated game art. Never starts the game."""
from pathlib import Path
from hashlib import sha256
from math import isfinite
import struct,sys
from PIL import Image
mesh,icon,preview=map(Path,sys.argv[1:])
data=mesh.read_bytes()
magic,n,g=struct.unpack_from('<4sii',data)
assert (magic,n,g)==(b'MSE1',2616,8) and len(data)==12+34*n+15*g
v=list(struct.iter_unpack('<8f',data[12:12+32*n]))
assert all(isfinite(x) and abs(x)<8 for row in v for x in row)
assert all(.95<sum(x*x for x in row[3:6])<1.05 for row in v)
assert -.361<min(row[1] for row in v)<-.350 and .820<max(row[1] for row in v)<.822
seen=set();p=12+32*n
for i in range(g):
 *rgb,metal,rough,count=struct.unpack_from('<3Bffi',data,p);p+=15
 assert 0<=metal<=1 and 0<=rough<=1 and count>0 and count%3==0
 ix=struct.unpack_from('<%dH'%count,data,p);p+=count*2
 assert max(ix)<n and len(set(ix))==count and not seen.intersection(ix)
 seen.update(ix)
 for j in range(0,count,3):
  x,y,z=(v[ix[j+k]][:3] for k in range(3))
  a=[y[k]-x[k] for k in range(3)];b=[z[k]-x[k] for k in range(3)]
  assert sum((a[k]*b[(k+1)%3]-b[k]*a[(k+1)%3])**2 for k in range(3))>0
assert p==len(data) and len(seen)==n
print('Validated',n//3,'nondegenerate triangles and',g,'surfaces.',sha256(data).hexdigest())
for path,side in [(icon,128),(preview,768)]:
 im=Image.open(path)
 assert im.mode=='RGBA' and im.size==(side,side)
 a=im.getchannel('A');x0,y0,x1,y1=a.getbbox()
 assert a.getextrema()==(0,255) and min(x0,y0,side-x1,side-y1)>4
 print(path,im.size,(x0,y0,x1,y1),sha256(path.read_bytes()).hexdigest())
