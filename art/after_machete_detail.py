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
  ('758991','dce2dd','445d6a','29282b','668d92','b9a379','4a5557','3a6974'),1),
 'Sawback': ('Sawback / scorched relic',(
  (.081,-.055,.043),(.15,-.073,.067),(.22,-.077,.092),(.29,-.076,.086),
  (.37,-.075,.082),(.45,-.069,.077),(.54,-.066,.073),(.64,-.058,.071),
  (.72,-.037,.061),(.85,.042,.043)),
  ('636b72','d8dbcf','35393e','422822','926545','c2a27c','5c3e35','75533a'),2),
 'Broadcleaver': ('Broadcleaver / burnished jade',(
  (.071,-.052,.052),(.15,-.103,.10),(.27,-.143,.14),(.45,-.154,.144),
  (.62,-.151,.155),(.73,-.131,.158),(.81,-.071,.145),(.85,.097,.138),
  (.86,.123,.125)),
  ('7b8787','eeebd9','415455','263833','5e8170','bba27d','405952','657a70'),3)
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
 n=24
 sections=[]
 for i in range(31):
  t=i/30.;y=-.264+t*.343
  crown=math.sin(t*math.pi)
  ribs=(.0014 if style==1 else .0025)*math.cos(TAU*t*(11 if style==2 else 8))
  cx=(style-2)*.013*(1-t)**2
  rx=.021+crown*.015+ribs
  rz=.017+crown*.008+ribs
  sections.append([(cx+math.cos(a)*rx,y,math.sin(a)*rz) for a in (j*TAU/n for j in range(n))])
 cylinder(mesh,sections,n,lambda i,y,top: 6 if i%4==0 else (4 if round((y+.264)*34)%6==0 else 3))
 collar(mesh,-.242,.042,.028,.030,'cloud' if style==3 else 'signal',5,7)
 collar(mesh,.057,.091 if style==3 else .076,.035,.035,'sun' if style==1 else 'briar',5,7)
 collar(mesh,.020,.058,.030,.019,'cloud' if style==1 else 'signal',7,6)
 # Hand-cut stitch accents and stamped metal rosettes, wrapped onto the
 # display surface. Thin light/dark sides make the pieces read as relief.
 grip=Projection(mesh)
 for j in range(16):
  y=-.215+j*.014
  length=.009
  if style==1:
   for side in (.28,.72):
    ribbon(mesh,grip,[(side-.052,y-length),(side+.052,y+length)],5,.015)
    ribbon(mesh,grip,[(side+.07,y-length),(side+.135,y+length)],6,.014)
  elif style==2:
   for side in (.28,.72):
    ribbon(mesh,grip,[(side-.07,y),(side,y+length),(side+.072,y)],4,.015)
  else:
   for side in (.29,.71):
    ribbon(mesh,grip,[(side-.08,y),(side,y+length),(side+.08,y)],6,.016)
    if j%2==0:ribbon(mesh,grip,[(side,y-length),(side+.08,y)],5,.013)
 # Aged inset sleeve at the collar/pommel; retain shape bounds.
 collar(mesh,-.217,.034,.025,.011,'briar',7,3)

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

def soft_sections(outline,style):
 # Non-overshooting Hermite interpolation smooths the long display silhouette.
 # Serration and square-drop corners remain hard where their game profiles need it.
 pts=[]
 for i,(y,lo,hi) in enumerate(outline[:-1]):
  yn,ln,hn=outline[i+1];prev=outline[max(0,i-1)];after=outline[min(len(outline)-1,i+2)]
  for j in range(3):
   u=j/3
   def at(a,b,axis):
    if (style==3 and i>=len(outline)-4):return a+(b-a)*u
    # Constrain each endpoint tangent to keep each span inside its neighbors.
    delta=b-a
    if abs(delta)<1e-8:return a
    k0=(b-prev[axis])/(yn-prev[0])*(yn-y)/delta
    k1=(after[axis]-a)/(after[0]-y)*(yn-y)/delta
    k0=max(0,min(2,k0));k1=max(0,min(2,k1))
    u2,u3=u*u,u*u*u
    return a+delta*((-2*u3+3*u2)+(u3-2*u2+u)*k0+(u3-u2)*k1)
   pts.append((y+(yn-y)*u,at(lo,ln,1),at(hi,hn,2)))
 return pts+[outline[-1]]

def make(name):
 label,outline,colors,style=SPECS[name]
 mesh=fresh()
 mesh.mats=[(rgb(h),metal,rough) for h,metal,rough in zip(colors,(.67,.87,.55,.10,.28,.74,.20,.50),(.46,.32,.51,.64,.57,.40,.66,.49))]
 sections=[]
 body=saw_sections(outline) if style==2 else soft_sections(outline,style)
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
  line([(.5+sign*.239,t) for t in (i/28 for i in range(29))],2,.021)
  line([(.5+sign*.258,t) for t in (i/23 for i in range(24))],7,.008)
  for t in (.065,.13,.20,.28,.35,.43,.50,.57,.65,.72,.80,.87,.93):
   u=.5+sign*.27
   line([(u,t-.013),(u+sign*.04,t),(u,t+.013)],2,.007)
 for r in (.33,.67):
  pts=[(.50,y) for y in (-.248+r*.025,-.242+r*.026,-.234+r*.027)]
  # Subtle edge glint along rear collar, mirrored by ribbon on both faces.
  ribbon(mesh,p,pts,7,.028)
 if style==1:
  # Silvered leaf scrolls with bilateral stems, inset around oval copper seals.
  for sign in (-1,1):
   line([(.5+sign*(.07+.13*math.sin(t*math.pi*2)**2),t) for t in (i/24 for i in range(25))],4,.017)
   for a in (.13,.38,.63,.83):
    k=.5+sign*(.07+.13*math.sin(a*math.pi*2)**2)
    line([(k,a),(k+sign*.12,a+.021),(k+sign*.08,a+.056),(k,a+.056)],6,.012)
  for t in (.19,.55,.85):
   for u,mat in ((.108,5),(.081,7)):
    line([(.5+u*math.cos(q),t+(u*.58)*math.sin(q)) for q in (j*TAU/12 for j in range(13))],mat,.012)
 elif style==2:
  # Broken-copper trellis with rivet heads and hollow oxidized stencil marks.
  for i in range(5):
   t=.077+i*.175
   line([(.30,t),(.48,t+.056),(.66,t+.056),(.48,t+.118),(.30,t+.118)],5,.019)
   line([(.31,t+.025),(.47,t+.069),(.57,t+.071),(.47,t+.100),(.31,t+.100)],4,.012)
   for u,d in ((.31,.021),(.66,.086)):
    line([(u-.042,t+d),(u,t+d+.016),(u+.042,t+d),(u,t+d-.016),(u-.042,t+d)],5,.013)
   line([(.55,t),(.69,t),(.76,t+.05)],7,.017)
 else:
  # Brass pins around elongated inset panels, with a green braided filigree path.
  for t in (.18,.48,.78):
   line([(.50,t-.142),(.72,t),(.50,t+.142),(.28,t),(.50,t-.142)],5,.016)
   line([(.50,t-.108),(.667,t),(.50,t+.108),(.333,t),(.50,t-.108)],7,.015)
   line([(.5+.102*math.cos(q),t+.077*math.sin(q)) for q in (j*TAU/14 for j in range(15))],4,.020)
   for u in (.23,.77):
    line([(u-.032,t),(u,t+.014),(u+.032,t),(u,t-.014),(u-.032,t)],5,.014)
  for sign in (-1,1):
   line([(.50+sign*(.028+.012*math.sin(t*math.pi*9)),t) for t in (i/27 for i in range(28))],4,.012)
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

