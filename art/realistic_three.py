"""Mesh-only visual rebuild for three fictional Unity inventory props."""
import argparse
import hashlib
import math
from pathlib import Path
from ornate_collection import Mesh, Projection, TAU, cross, sub, ribbon, render, rgb
from PIL import Image, ImageDraw

SPECS={
'Arcback':('Polished nickel, walnut',
 ((.065,-.032,.034),(.14,-.042,.047),(.24,-.061,.051),(.38,-.091,.064),(.52,-.100,.079),(.65,-.057,.067),(.73,.015,.039),(.78,.050,.0505)),
 ('78858e','e1dfd4','536069','4b3329','5b422f','c4beaa','3a2a25','7d7f72'), 6),
'Sawback':('Blackened steel, saddle leather',
 ((.068,-.048,.042),(.16,-.060,.058),(.27,-.066,.057),(.39,-.062,.055),(.58,-.050,.046),(.72,-.020,.030),(.85,.031,.0315)),
 ('666b6f','cccabe','3d4144','3f2923','9a714f','a78766','2d201f','685950'), 7),
'Broadcleaver':('Satin steel, weathered oak',
 ((.064,-.047,.042),(.16,-.089,.086),(.25,-.113,.110),(.50,-.119,.124),(.69,-.119,.134),(.77,-.079,.133),(.83,.047,.117),(.86,.107,.1075)),
 ('7c8584','e6e3d6','53635f','584132','6a4a34','bea579','352923','80775f'), 8),
}
def lo(t,a,b):return a+(b-a)*t
def clamp(t):return min(1,max(0,t))
def lerp(a,b,u):return tuple(lo(u,x,y) for x,y in zip(a,b))
def normalize(a):
 s=math.sqrt(sum(x*x for x in a))
 return tuple(x/s for x in a) if s>1e-12 else (0,0,1)
def spline(profile,y,k):
 for j, (a,b) in enumerate(zip(profile,profile[1:])):
  if y<=b[0] or j==len(profile)-2:
   p=profile[max(0,j-1)];q=profile[min(j+2,len(profile)-1)]
   d=b[k]-a[k];span=b[0]-a[0];t=clamp((y-a[0])/span);t2=t*t;t3=t2*t
   if abs(d)<1e-10:return a[k]
   v=(b[k]-p[k])*span/(b[0]-p[0])/d
   w=(q[k]-a[k])*span/(q[0]-a[0])/d
   return a[k]+d*((3*t2-2*t3)+(t3-2*t2+t)*max(0,min(2,v))+(t3-t2)*max(0,min(2,w)))
def newmesh(colors):
 m=Mesh.__new__(Mesh)
 m.vertices=[];m.parts=[[]for k in range(8)]
 m.mats=[(rgb(c),p,r) for c,p,r in zip(colors,(.70,.83,.61,.14,.25,.74,.13,.65),(.32,.29,.51,.55,.48,.39,.59,.51))]
 return m
def tri(mesh,part,points,norms,uv):
 a,b,c=points
 norm=cross(sub(b,a),sub(c,a));length=sum(x*x for x in norm)
 if length<1e-16:return
 if sum(norm[j]*(norms[0][j]+norms[1][j]+norms[2][j]) for j in range(3))<0:
  points=points[0],points[2],points[1];norms=norms[0],norms[2],norms[1];uv=uv[0],uv[2],uv[1]
 i=len(mesh.vertices)
 mesh.vertices.extend((*p,*n,*texture) for p,n,texture in zip(points,norms,uv))
 mesh.parts[part].extend((i,i+1,i+2))
def loft(mesh,rings,material,ylong=( -.264,.86)):
 n=len(rings[0]);last=len(rings)-1
 frame=[]
 for j,ring in enumerate(rings):
  ns=[]
  for i,p in enumerate(ring):
   along=sub(rings[min(last,j+1)][i],rings[max(0,j-1)][i])
   around=sub(ring[(i+1)%n],ring[(i-1)%n])
   q=normalize(cross(around,along))
   mid=tuple(sum(p[k] for p in ring)/n for k in range(3))
   if q[0]*(p[0]-mid[0])+q[2]*(p[2]-mid[2])<0:q=tuple(-x for x in q)
   ns.append(q)
  frame.append(ns)
 def mapped(j,i):
  p=rings[j][i%n];v=(p[1]-ylong[0])/(ylong[1]-ylong[0])
  return p,frame[j][i%n],(i/n,v)
 for j in range(last):
  y=(rings[j][0][1]+rings[j+1][0][1])*.5
  for i in range(n):
   a,b,c,d=mapped(j,i),mapped(j,i+1),mapped(j+1,i+1),mapped(j+1,i)
   mat=material(i,n,y)
   tri(mesh,mat,*zip(a,b,c));tri(mesh,mat,*zip(a,c,d))
 for j,sign in ((0,-1),(last,1)):
  ring=rings[j];mid=tuple(sum(p[k] for p in ring)/n for k in range(3))
  for i in range(n):
   a,b,c=(mid,(0,sign,0),(.5,.5)),(ring[i],(0,sign,0),(0,0)),(ring[(i+1)%n],(0,sign,0),(1,0))
   tri(mesh,material(i,n,ring[i][1]),*zip(a,b,c))
def blade(mesh,profile,style):
 low,high=profile[0][0],profile[-1][0]
 yy=set(a[0] for a in profile)
 yy.update(lo(i/28,low,high) for i in range(29))
 if style==7:
  for i in range(7):
   x=.236+i*.059
   yy.update((x,x+.015,x+.027,x+.040))
 def tooth(y):
  if style!=7:return 0
  x=(y-.236)/.059
  if x<0 or x>6.68:return 0
  t=(x%1)*.059
  if 0<t<.028:return .014*(t/.027 if t<.027 else 1)
  if .028<=t<.042:return .014*(.042-t)/.014
  return 0
 rings=[]
 # Interior shine shoulder and concave middle fuller are sculpted across
 # each cross-section, rather than colored flats on a polygon “blade”.
 steps=[(0,.02),(.046,.28),(.105,.68),(.176,.91),(.24,.86),(.31,.69),(.42,.65),(.53,.67),(.65,.78),(.758,.95),(.871,1),(.950,.82),(.986,.49),(1,.10)]
 for y in sorted(yy):
  a,b=spline(profile,y,1),spline(profile,y,2)+tooth(y)
  t=(y-low)/(high-low)
  z=(.018+.003*math.sin(math.pi*t))*(.18+.82*min(1,(b-a)*14))
  front=[(lo(u,a,b),y,z*v) for u,v in steps]
  back=[(x,Y,-Z) for x,Y,Z in front[-2:0:-1]]
  front[0]=(a,y,0);front[-1]=(b,y,0)
  rings.append(front+back)
 def mats(i,n,y):
  # On both faces 0.0 is the polished edge and 0.5 the dark spine.
  j=min(i,n-1-i)
  return 1 if j<3 else 2 if 4<=j<=6 or j>=12 else 0
 loft(mesh,rings,mats,(low,high))
def grip(mesh,style):
 # All ornamental reshaping stays inside the inherited local grip envelope.
 sections=[]
 for i in range(28):
  t=i/27;y=lo(t,-.264,.078)
  smooth=math.sin(t*math.pi)**.65
  shift=({6:-.009,7:-.014,8:.006}[style])*(1-t)**2
  ridges=.0012*math.cos(t*TAU*(6 if style!=7 else 8))
  sections.append([(shift+math.copysign(abs(math.cos(a))**.77,math.cos(a))*(.018+.018*smooth+ridges),
           y,math.copysign(abs(math.sin(a))**.83,math.sin(a))*(.015+.010*smooth+ridges))
          for a in [j*TAU/20 for j in range(20)]])
 loft(mesh,sections,lambda i,n,y:4 if (-.219 < y < -.207 or -.045 < y < -.033) else (3 if i%5 else 6))
 # Smoothed lobed vintage furniture. No unconnected glitter or magic elements.
 def furniture(y,rx,rz,span,flutes):
  sections=[]
  for h,f in ((-.5,.65),(-.40,.85),(-.24,.96),(0,1),(.24,.96),(.40,.85),(.50,.65)):
   sections.append([(math.cos(a)*rx*f*(1+.065*math.cos(flutes*a)),y+h*span,
                    math.sin(a)*rz*f*(1+.065*math.cos(flutes*a)))
                    for a in [j*TAU/22 for j in range(22)]])
  loft(mesh,sections,lambda i,n,y:5 if i%4==0 else 7)
 furniture(-.242,.035,.024,.035,4)
 furniture(.062,.067 if style!=8 else .074,.032,.033,2)
 furniture(.023,.047,.028,.013,4)
def detail(mesh,profile,style):
 view=Projection(mesh)
 y0=profile[1][0];y1=profile[-2][0]-.040
 def path(points,material,w=.01):
  return ribbon(mesh,view,[(u,lo(t,y0,y1)) for u,t in points],material,w)
 def seal(u,t,a,b,mat):
  path([(u+a*math.cos(j*TAU/14),t+b*math.sin(j*TAU/14)) for j in range(15)],mat,.009)
 for edge in (.25,.73):
  path([(edge,t) for t in [i/20 for i in range(21)]],2,.012)
 if style==6:
  path([(.54+.095*math.sin(t*TAU),t) for t in [i/24 for i in range(25)]],5,.012)
  for t in (.15,.38,.62,.86):
   u=.54+.095*math.sin(t*TAU)
   path([(u,t),(u+.09,t+.025),(u+.073,t+.052),(u+.026,t+.043),(u,t)],5,.010)
 elif style==7:
  for t in (.14,.33,.52,.71,.90):
   path([(.44,t-.044),(.55,t),(.65,t-.049),(.55,t+.052),(.44,t-.044)],5,.009)
 else:
  for t in (.19,.49,.78):
   seal(.54,t,.113,.055,5)
   seal(.54,t,.083,.037,2)
   for d in (-1,1):
    path([(.68,t),(.71,t+d*.036),(.76,t+d*.053)],5,.009)
 # Grip hardware and leather stitch retained as subdued, recessed visual detail.
 def mark(u,cy,dx,dy,mat):
  return ribbon(mesh,view,[(u-dx,cy),(u,cy+dy),(u+dx,cy),(u,cy-dy),(u-dx,cy)],mat,.026)
 if style==7:
  for k in range(12):
   y=-.216+k*.019;u=.35
   for u in (.31,.69):
    ribbon(mesh,view,[(u-.08,y-.006),(u+.08,y+.006)],4,.022)
 else:
  for y in (-.188,-.119,-.050):
   mark(.5,y,.092,.013,5)
   mark(.5,y,.045,.007,7)
def make(name):
 label,prof,colors,s=SPECS[name]
 mesh=newmesh(colors)
 blade(mesh,prof,s);grip(mesh,s);detail(mesh,prof,s)
 return mesh
def export(root,preview):
 gallery=Image.new('RGBA',(1050,677),'#141a20');d=ImageDraw.Draw(gallery)
 for i,name in enumerate(SPECS):
  mesh=make(name);raw=mesh.bytes();candidate=Mesh(raw)
  assert len(candidate.vertices)<=24000 and len(candidate.parts)==8
  assert all(len(g)>=3 and len(g)%3==0 for g in candidate.parts)
  assert len({j for g in candidate.parts for j in g})==len(candidate.vertices)
  assert all(.95<sum(a*a for a in p[3:6])<1.05 for p in candidate.vertices)
  assert abs(min(p[1] for p in candidate.vertices)+.264)<1e-5
  assert abs(max(p[1] for p in candidate.vertices)-SPECS[name][1][-1][0])<1e-5
  f=root/'Resources'/(name+'.mse'); f.parent.mkdir(parents=True,exist_ok=True);f.write_bytes(raw)
  ico=root/'UIAtlases'/'ItemIconAtlas'/('maryBlade'+name+'.png');ico.parent.mkdir(parents=True,exist_ok=True)
  icon=render(mesh,128,128,-.61,icon=True)
  assert icon.size==(128,128) and icon.getchannel('A').getextrema()==(0,255)
  icon.save(ico,optimize=True)
  y=14+i*220
  d.rounded_rectangle((14,y,1036,y+207),radius=10,fill='#202830',outline='#465462')
  gallery.alpha_composite(render(mesh,850,191,-1.46),(96,y+4))
  d.text((31,y+174),name+' / '+SPECS[name][0],fill='#d3d5ce')
  print(name,len(mesh.vertices)//3, 'triangles',hashlib.sha256(raw).hexdigest(),hashlib.sha256(ico.read_bytes()).hexdigest())
 if preview:gallery.convert('RGB').save(preview,optimize=True)
if __name__=='__main__':
 p=argparse.ArgumentParser(description=__doc__)
 p.add_argument('module',type=Path);p.add_argument('--preview',type=Path)
 a=p.parse_args();export(a.module,a.preview)

