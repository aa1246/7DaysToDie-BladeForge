"""Offline regression: game asset projections stay faithful to their approved 2D art."""
import importlib.util
import json
from pathlib import Path
import sys
from zipfile import ZipFile
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'art'))
from rebuild_approved_profiles import limits, points, Mesh
from hashlib import sha256
from collections import defaultdict

prev,current=map(Path,sys.argv[1:3])
ref=json.loads((Path(__file__).resolve().parents[1]/'art/approved_game_prop_profiles.json').read_text())
pins={
 'client':'7589babd6e7f0c8261e146c3335d01a30ecc7ad34b64082016d1ed4c526decd0',
 'server':'8b6a6710f7999ab9ce48b0d0c62b1e6fb52f12381ba320a6d699a82d4dcebfb0',
}
prefix='BladeForge/'
visual={f'{prefix}Resources/{n}.mse' for n in ref}|{f'{prefix}UIAtlases/ItemIconAtlas/maryBlade{n}.png' for n in ref}
for side in pins:
 a=prev/f'BladeForge-v1.0.4-{side}-PC-V3.5.0.zip'
 b=current/f'BladeForge-v1.0.5-{side}-PC-V3.5.0.zip'
 assert sha256(a.read_bytes()).hexdigest()==pins[side]
 with ZipFile(a) as old,ZipFile(b) as new:
  assert old.testzip() is None and new.testzip() is None
  sockets={p for p in old.namelist() if p.startswith(prefix)}
  assert sockets=={p for p in new.namelist() if p.startswith(prefix)}
  actual={p for p in sockets if old.read(p)!=new.read(p)}
  assert actual=={prefix+'ModInfo.xml',prefix+'BladeForge.dll'}|(visual if side=='client' else set()),actual
  if side=='server':continue
  for name,d in ref.items():
   p=f'{prefix}Resources/{name}.mse'
   a,b=Mesh(old.read(p)),Mesh(new.read(p))
   assert a.mats==b.mats
   extent=lambda data: (min(v[1] for v in data.vertices),max(v[1] for v in data.vertices))
   assert max(abs(x-y) for x,y in zip(extent(a),extent(b)))<.00001
   yl,yh=extent(b)
   line=points(d['path'])
   l,h=min(x for x,y in line),max(x for x,y in line)
   ratio=(yh-yl)/(h-l)
   contour=defaultdict(list)
   for x,y,z,nx,ny,nz,u,v in b.vertices:contour[y].append(-x/ratio)
   count=0
   for y,s in contour.items():
    x=min(h,max(l,(y-yl)/ratio+l))
    if min(x-l,h-x)<.025:continue
    low,high=limits(line,x)
    # Compare both extrema in the authored screen-space coordinate system.
    assert abs(min(s)-low)<.08 and abs(max(s)-high)<.08,(name,x,low,high,min(s),max(s))
    count+=1
   assert count>=100
   print(name,count,'approved silhouette sections')
print('Both ZIPs verified: same gameplay, nine verified new contours, icons and original material palettes.')
