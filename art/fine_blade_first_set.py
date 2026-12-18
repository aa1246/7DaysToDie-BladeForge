"""Digital prop relief and trim on the existing Seax and Tanto game meshes."""
from pathlib import Path
from array import array
import math,struct,sys
from ornate_collection import Mesh,Projection,render,rgb
TAU=math.tau

def pack(mesh):
 n=len(mesh.vertices); assert n<=24000 and n%3==0
 result=bytearray(struct.pack('<4sii',b'MSE1',n,8))
 for v in mesh.vertices: result.extend(struct.pack('<8f',*v))
 for (color,m,r),idx in zip(mesh.mats,mesh.parts):
  result.extend(struct.pack('<3Bffi',*color,m,r,len(idx)))
  result.extend(array('H',idx).tobytes())
 return result

class Surface:
 def __init__(self,mesh,relevant):
  self.project=Projection(mesh)
  self.project.tris=[v for i,v in mesh.triangles() if i in relevant]
  self.project.edges=[(a,b) for v in self.project.tris for a,b in zip(v,v[1:]+v[:1])]
  self.min=min(v[1] for v in mesh.vertices)
  self.max=max(v[1] for v in mesh.vertices)
  self.memo={}
 def point(self,u,y,side,height):
  k=(round(u,7),round(y,7),side)
  if k not in self.memo:self.memo[k]=self.project.point(u,y,side)
  p=self.memo[k]
  return None if p is None else (p[0],p[1],p[2]+side*height)

def tube_trim(mesh,s,side,points,metal,shadow,width=.018,rise=.003):
 rings=[]
 for j,(u,y) in enumerate(points):
  p=points[max(0,j-1)]; q=points[min(j+1,len(points)-1)]
  du,dy=q[0]-p[0],(q[1]-p[1])*5
  n=max(1e-6,math.hypot(du,dy))
  a,b=-dy/n*width,du/n*width/5
  row=[s.point(u+a*t,y+b*t,side,h*rise) for t,h in ((-1,0),(-.46,.72),(.46,.72),(1,0))]
  rings.append(row)
 for prev,next_ in zip(rings,rings[1:]):
  for j in range(3):
   a,b,c,d=prev[j],prev[j+1],next_[j+1],next_[j]
   if None in (a,b,c,d):continue
   m=shadow if j in (0,2) else metal
   mesh.triangle((a,b,c),m,(0,0,side));mesh.triangle((a,c,d),m,(0,0,side))

def stud(mesh,s,u,y,side,rx,ry,height,metal,shadow,facets=10):
    def loop(scale,z):
     return [s.point(u+scale*rx*math.cos(TAU*j/facets),y+scale*ry*math.sin(TAU*j/facets),side,z) for j in range(facets)]
    loops=[loop(1,.0007),loop(.92,height*.45),loop(.57,height*.92),loop(.17,height)]
    if any(p is None for row in loops for p in row):return
    for k,(prev,next_) in enumerate(zip(loops,loops[1:])):
     for j in range(facets):
      w=(j+1)%facets;a,b,c,d=prev[j],prev[w],next_[w],next_[j]; m=shadow if k==0 else metal
      mesh.triangle((a,b,c),m,(0,0,side));mesh.triangle((a,c,d),m,(0,0,side))
    c=s.point(u,y,side,height)
    for j in range(facets):mesh.triangle((c,loops[-1][j],loops[-1][(j+1)%facets]),metal,(0,0,side))

def diamond(mesh,s,u,y,side,w,h,hi,low):
 loop=[(u-w,y),(u,y-h),(u+w,y),(u,y+h),(u-w,y)]
 tube_trim(mesh,s,side,loop,hi,low,.021,.0033)
 stud(mesh,s,u,y,side,w*.57,h*.58,.004,low,hi,8)

def build(name,original):
 m=Mesh(original)
 seax=name=='Seax'
 if seax:
  # Blued steel, burnished brass and warm oil-darkened leather.
  palette=('59656a','c8c7ba','333c42','6e4c38','332923','75543a','bc944e','534139')
  accent,shadow,stone,wrap=6,7,3,5
  grip={3,4,5}
  face_start=.155
 else:
  # Silver steel, subtle silver-gold filigree, lacquer-red silk and green stone.
  palette=('647681','d6d5ca','354d57','3c2729','68312c','bda36a','564143','315e54')
  accent,shadow,stone,wrap=5,6,7,4
  grip={3,4,7}
  face_start=.145
 for i,c in enumerate(palette):
  _,metal,rough=m.mats[i];m.mats[i]=(rgb(c),metal,rough)
 for i,metal,rough in ((accent,.87,.30),(shadow,.54,.57),(stone,.12,.39),(wrap,.06,.76)):
  m.mats[i]=(m.mats[i][0],metal,rough)
 steel=Surface(m,{0,1,2})
 hilt=Surface(m,grip)
 end=max(v[1] for v in m.vertices)
 field_end=face_start+(end-face_start)*.78
 length=field_end-face_start
 for side in (-1,1):
  t=lambda f:face_start+f*length
  # Thin raised borders have shaded edges, not color slapped onto a face.
  for sign in (-1,1):
   tube_trim(m,steel,side,[(.51+sign*(.23+.027*math.sin(i*math.pi/25)),t(.04+i*.035)) for i in range(26)],accent,shadow,.014,.0032)
   tube_trim(m,steel,side,[(.51+sign*(.17+.026*math.sin(i*math.pi/23)),t(.07+i*.038)) for i in range(24)],shadow,2,.009,.0029)
  if seax:
   for sign in (-1,1):
    tube_trim(m,steel,side,[(.51+sign*.12*math.sin(i*TAU*3/54),t(.09+i*.01504)) for i in range(55)],accent,shadow,.024,.0040)
   for j in range(1,6):
    v=.09+j*.132
    stud(m,steel,.51,t(v),side,.045,length*.013,.0050,stone,accent,12)
  else:
   for j in range(4):
    v=.12+j*.218
    for ray in range(-2,3):
     du=ray*.077
     tube_trim(m,steel,side,[(.51,t(v)),(.51+du*.38,t(v+.029)),(.51+du,t(v+.082-abs(ray)*.006))],accent,shadow,.012,.0035)
    for k in (-1,1):
     tube_trim(m,steel,side,[(.51+k*.158*i/12,t(v+.082-.040*(i/12)**2)) for i in range(13)],accent,shadow,.010,.0031)
    stud(m,steel,.51,t(v),side,.046,length*.013,.0049,stone,accent,12)
  # Sculpted grip inlays edged in contrasting metal and tiny stitch ridges.
  for j in range(4):
   y0=-.273+j*.069
   diamond(m,hilt,.51,y0,side,.245,.025,accent,stone)
   for k in (-1,1):
    for i in (0,1,2):
     y=y0+.013*(i-1)
     u=.5+k*(.30+.027*(i%2))
     tube_trim(m,hilt,side,[(u-.033,y-.008),(u,y),(u+.034,y+.006)],wrap,shadow,.024,.003)
  for y in (-.326,-.007):
   for j,u in enumerate((.28,.50,.72)):
    stud(m,hilt,u,y,side,.079,.012,.0044,accent,shadow,10)
 return m

def main():
 base=Path(sys.argv[1]); out=Path(sys.argv[2])
 for n in ('Seax','Tanto'):
  mesh=build(n,(base/'Resources'/f'{n}.mse').read_bytes())
  (out/'Resources'/f'{n}.mse').write_bytes(pack(mesh))
  render(mesh,128,128,-.56,icon=True).save(out/'UIAtlases/ItemIconAtlas'/f'maryBlade{n}.png',optimize=True)
  if len(sys.argv)>3:
   output=Path(sys.argv[3]);output.mkdir(parents=True,exist_ok=True)
   render(mesh,1000,410,-1.42).save(output/f'{n}-fine.png')
  print(n,len(mesh.vertices)//3,'triangles')
if __name__=='__main__':main()
