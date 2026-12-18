"""Continuously unwrap the digital blade faces so the engraved inlays track each silhouette."""
import math,struct,sys
from pathlib import Path
from bisect import bisect_left

for f in sorted(Path(sys.argv[1]).glob('*.mse')):
 raw=bytearray(f.read_bytes());magic,n,k=struct.unpack_from('<4sii',raw);assert magic==b'MSE1'
 off=12+n*32;active=set()
 for p in range(k):
  m=struct.unpack_from('<3Bffi',raw,off);off+=15
  ids=struct.unpack_from(f'<{m[5]}H',raw,off);off+=2*m[5]
  if p in (0,1,2):active.update(ids)
 assert len(active)>200
 cloud={}
 for i in active:
  x,y=struct.unpack_from('<ff',raw,12+i*32)
  yy=round(y,5)
  a,b=cloud.get(yy,(x,x))
  cloud[yy]=(min(x,a),max(x,b))
 ts=sorted(k for k,(a,b) in cloud.items() if b-a>.006)
 if len(ts)<8:raise ValueError(f)
 for i in active:
  x,y=struct.unpack_from('<ff',raw,12+i*32)
  j=max(1,min(len(ts)-1,bisect_left(ts,y)));p,q=ts[j-1],ts[j]
  v=max(0,min(1,(y-p)/(q-p)))
  l,h=[a+(b-a)*v for a,b in zip(cloud[p],cloud[q])]
  u=max(.015,min(.985,(x-l)/max(.006,h-l)))
  t=max(.008,min(.992,(y-ts[0])/(ts[-1]-ts[0])))
  struct.pack_into('<ff',raw,12+i*32+24,u,t)
 f.write_bytes(raw)
 print(f.name,len(active),'blade-face UV vertices')
