"""Three new fictional game props. Dimensions are abstract Unity display coordinates."""
import argparse
import hashlib
import math
import math as M
from pathlib import Path
from PIL import Image, ImageDraw
from ornate_collection import Mesh, Projection, TAU, collar, ribbon, render, rgb

# Each cross section is (height along the visible render axis, left face, right face).
# These describe exaggerated stylized silhouettes only; collision and timing are native.
SPECS={
 'Arcback': ('Arcback / cold enamel',(
  (.073,-.038,.034),(.15,-.059,.044),(.23,-.091,.057),(.35,-.116,.067),
  (.50,-.108,.082),(.62,-.060,.087),(.72,.034,.075),(.78,.057,.058)),
  ('718f9f','e0edf1','293e54','243635','458c99','d3a95a','345457','235a67'),1),
 'Sawback': ('Sawback / scorched relic',(
  (.081,-.055,.043),(.15,-.073,.067),(.22,-.077,.092),(.29,-.076,.086),
  (.37,-.075,.082),(.45,-.069,.077),(.54,-.066,.073),(.64,-.058,.071),
  (.72,-.037,.061),(.85,.042,.043)),
  ('6e777d','d7e1da','303333','4f2b27','a25733','db9a50','6c3829','793f2d'),2),
 'Broadcleaver': ('Broadcleaver / burnished jade',(
  (.071,-.052,.052),(.15,-.103,.10),(.27,-.143,.14),(.45,-.154,.144),
  (.62,-.151,.155),(.73,-.131,.158),(.81,-.071,.145),(.85,.097,.138),
  (.86,.123,.125)),
  ('829392','eeeee0','284245','203b34','548674','c69962','2d5349','36767e'),3)
}
def fresh():
 m=Mesh.__new__(Mesh)
 m.vertices=[]
 m.parts=[[] for _ in range(8)]
 m.mats=[]
 return m

def cross_section(y,lo,hi,k):
 w=hi-lo
 center=(lo+hi)*.5
 return [
  (lo,y,0),(lo+w*.21,y,k),(center,y,k*1.07),(hi-w*.20,y,k),
  (hi,y,0),(hi-w*.20,y,-k),(center,y,-k*1.07),(lo+w*.21,y,-k),
 ]

def cylinder(mesh,sections,n,surfaces):
 for p,q in zip(sections,sections[1:]):
  cx=(p[0][0]+p[n//2][0]+q[0][0]+q[n//2][0])*.25
  cz=(p[0][2]+p[n//2][2]+q[0][2]+q[n//2][2])*.25
  for i in range(n):
   j=(i+1)%n
   a,b,c,d=p[i],p[j],q[j],q[i]
   normal=((a[0]+b[0]+c[0]+d[0])*.25-cx,0,(a[2]+b[2]+c[2]+d[2])*.25-cz)
   mat=surfaces(i,a[1],d[1])
   mesh.triangle((a,b,c),mat,normal);mesh.triangle((a,c,d),mat,normal)
 for sec,s in ((sections[0],-1),(sections[-1],1)):
  mid=tuple(sum(p[k] for p in sec)/len(sec) for k in range(3))
  for i in range(n):mesh.triangle((mid,sec[i],sec[(i+1)%n]),2 if n==8 else 6,(0,s,0))

def handle(mesh,style):
 n=16
 sections=[]
 for i in range(26):
  t=i/25.;y=-.264+t*.343
  crown=math.sin(t*math.pi)
  ribs=(.0012 if style==1 else .0023)*math.cos(TAU*t*(8 if style==2 else 6))
  cx=(style-2)*.013*(1-t)**2
  rx=.021+crown*.017+ribs
  rz=.017+crown*.008+ribs
  sections.append([(cx+math.cos(a)*rx,y,math.sin(a)*rz) for a in (j*TAU/n for j in range(n))])
 cylinder(mesh,sections,n,lambda i,y,top: 6 if i%4==0 else (4 if round((y+.264)*34)%6==0 else 3))
 collar(mesh,-.242,.042,.028,.030,'cloud' if style==3 else 'signal',5,7)
 collar(mesh,.057,.091 if style==3 else .076,.035,.035,'sun' if style==1 else 'briar',5,7)
 collar(mesh,.020,.058,.030,.019,'cloud' if style==1 else 'signal',7,6)
 for t in (.28,.50,.72):
  y=-.264+t*.343
  # embossed enamel bands, not dimensional grips
  collar(mesh,y,.039,.029,.010,'signal',4,3)

def saw_sections(outline):
 # Extra serration is silhouette-only and remains connected to the displayed prop.
 def section(y):
  for a,b in zip(outline,outline[1:]):
   if a[0]<=y<=b[0]:
    u=(y-a[0])/(b[0]-a[0])
    return a[1]+(b[1]-a[1])*u,a[2]+(b[2]-a[2])*u
  raise ValueError(y)
 profile=dict((y,(lo,hi)) for y,lo,hi in outline)
 for i in range(6):
  y=.238+i*.064
  for dt,offset in ((0,0),(.024,.021),(.039,.005)):
   lo,hi=section(y+dt);profile[y+dt]=(lo,hi+offset)
 return [(y,*profile[y]) for y in sorted(profile)]

def make(name):
 label,outline,colors,style=SPECS[name]
 mesh=fresh()
 mesh.mats=[(rgb(h),metal,rough) for h,metal,rough in zip(colors,(.67,.87,.55,.10,.28,.74,.20,.50),(.46,.32,.51,.64,.57,.40,.66,.49))]
 sections=[]
 body=saw_sections(outline) if style==2 else outline
 for i,(y,left,right) in enumerate(body):
  k=(.014+.008*math.sin(i/(len(body)-1)*math.pi)) if i<len(body)-1 else .0022
  sections.append(cross_section(y,left,right,k))
 cylinder(mesh,sections,8,lambda i,y,top:(1,0,2,2,2,2,0,1)[i])
 handle(mesh,style)
 p=Projection(mesh)
 start,end=outline[1][0]+.014,outline[-2][0]-.020
 def line(points,mat,w=.015):
  return ribbon(mesh,p,[(u,start+(end-start)*t) for u,t in points],mat,w)
 for sign in (-1,1):
  line([(.5+sign*.23,t) for t in (.02,.23,.43,.60,.83,.98)],2,.024)
 if style==1:
  for sign in (-1,1):
   line([(.5+sign*(.060+.12*math.sin(t*math.pi*2)**2),t) for t in (i/30 for i in range(31))],4,.022)
  for t in (.19,.55,.85):
   line([(.5+.11*math.cos(q),t+.08*math.sin(q)) for q in (j*TAU/16 for j in range(17))],5,.017)
 elif style==2:
  for i in range(4):
   t=.10+i*.22
   line([(.33,t),(.48,t+.06),(.66,t+.06),(.48,t+.13),(.33,t+.13)],5,.022)
   line([(.55,t),(.69,t),(.76,t+.06)],7,.022)
 else:
  for t in (.20,.50,.80):
   line([(.5,t-.13),(.70,t),(.5,t+.13),(.30,t),(.5,t-.13)],5,.018)
   line([(.5+.093*math.cos(q),t+.075*math.sin(q)) for q in (j*TAU/16 for j in range(17))],7,.024)
 return mesh

def export(root,preview):
 for name in SPECS:
  mesh=make(name);raw=mesh.bytes();roundtrip=Mesh(raw)
  assert all(.95<sum(a*a for a in p[3:6])<1.05 for p in roundtrip.vertices)
  assert sorted(j for group in roundtrip.parts for j in group)==list(range(len(roundtrip.vertices)))
  assert all(len(g)>=3 and len(g)%3==0 for g in roundtrip.parts)
  assert min(v[1] for v in roundtrip.vertices)<-.19<.45<max(v[1] for v in roundtrip.vertices)
  assert max(v[1] for v in roundtrip.vertices)-min(v[1] for v in roundtrip.vertices)<1.35
  f=root/'Resources'/(name+'.mse');f.parent.mkdir(parents=True,exist_ok=True);f.write_bytes(raw)
  ico=root/'UIAtlases'/'ItemIconAtlas'/('maryBlade'+name+'.png')
  ico.parent.mkdir(parents=True,exist_ok=True)
  icon=render(mesh,128,128,-.61,icon=True)
  assert icon.size==(128,128) and icon.getchannel('A').getextrema()==(0,255)
  icon.save(ico,optimize=True)
  print(name,len(mesh.vertices)//3,"triangles",hashlib.sha256(raw).hexdigest(),hashlib.sha256(ico.read_bytes()).hexdigest())
 if preview:
  bg=Image.new('RGBA',(960,688),'#121921')
  d=ImageDraw.Draw(bg)
  for i,name in enumerate(SPECS):
   mesh=make(name);y=14+i*221
   d.rounded_rectangle((18,y,940,y+206),radius=12,fill='#202a33',outline='#596572')
   img=render(mesh,760,172,-1.43)
   bg.alpha_composite(img,(105,y+15));d.text((42,y+172),SPECS[name][0],fill='#ddd6c9')
  bg.convert('RGB').save(preview,optimize=True)

if __name__=='__main__':
 p=argparse.ArgumentParser(description=__doc__)
 p.add_argument('module',type=Path);p.add_argument('--preview',type=Path)
 a=p.parse_args();export(a.module,a.preview)

