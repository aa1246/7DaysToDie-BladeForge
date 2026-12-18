"""Rebuild four digital game props from editable casting silhouettes, not legacy faces."""
import argparse, math, struct
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
from ornate_collection import Mesh,render,rgb

# Coordinates are dimensionless native render-space stylization points; no physical fabrication data.
DATA={
 'ClearingMachete':(.115,[(-.049,.053),(-.056,.066),(-.074,.081),(-.104,.098),(-.108,.099),(-.089,.089),(-.014,.058)],'84949a,d2d2bd,496167,455348,252c2a,74664e,343a37,b49b6b'),
 'Bowie':(.090,[(-.044,.047),(-.052,.055),(-.069,.067),(-.076,.062),(-.068,.044),(-.053,-.005),(-.026,-.025)],'8b99a0,dedbd0,52616c,6d4335,392b2c,ad8050,6a5040,c49e67'),
 'Kukri':(.080,[(-.032,.044),(-.064,.023),(-.131,-.021),(-.204,-.059),(-.250,-.106),(-.218,-.145),(-.187,-.181)],'838986,d8d3b7,515e59,68453b,332d2b,956044,5d4639,b8865f'),
 'Tang':(.110,[(-.034,.038),(-.039,.042),(-.035,.047),(-.027,.055),(-.019,.064),(-.002,.070),(.052,.053)],'8396a4,dcd4c2,445963,20433d,212e2e,8f784e,413d36,a79161'),
}
BLADE_T=(0,.13,.33,.54,.76,.91,1)
RING=(-1,-.91,-.72,-.43,-.26,-.112,-.067,0,.19,.43,.72,.91,1)
def blend(a,b,t): return a+(b-a)*t
def curve(points,t):
    for i,(u,a) in enumerate(points[:-1]):
        w,b=points[i+1]
        if t<=w+1e-9:
            q=min(1,max(0,(t-u)/(w-u)))
            p0=points[max(0,i-1)][1];p3=points[min(len(points)-1,i+2)][1]
            m0=(b-p0)*.40;m1=(p3-a)*.40
            return (2*q**3-3*q*q+1)*a+(q**3-2*q*q+q)*m0+(-2*q**3+3*q*q)*b+(q**3-q*q)*m1
    return points[-1][1]

class Output(Mesh):
    def __init__(self, colors):
        self.vertices=[];self.parts=[[] for _ in colors]
        self.mats=[(rgb(c),m,r) for c,m,r in zip(colors,[.79,.84,.72,.04,.06,.70,.52,.62],[.39,.28,.52,.58,.68,.46,.56,.47])]
    def tri(self,data,slot,normal):
        xyz=[p[:3] for p in data]; a,b,c=xyz
        ab=[b[i]-a[i] for i in range(3)];ac=[c[i]-a[i] for i in range(3)]
        n=(ab[1]*ac[2]-ab[2]*ac[1],ab[2]*ac[0]-ab[0]*ac[2],ab[0]*ac[1]-ab[1]*ac[0]);q=math.sqrt(sum(x*x for x in n))
        if q<1e-10: return
        if sum(n[i]*normal[i] for i in range(3))<0: data=(data[0],data[2],data[1]);n=tuple(-x for x in n)
        j=len(self.vertices); self.parts[slot].extend((j,j+1,j+2))
        for p in data:
            pn=p[5:] or tuple(x/q for x in n)
            self.vertices.append((*p[:3],*pn,*p[3:5]))
    def quad(self,a,b,c,d,s,n):
        self.tri((a,b,c),s,n);self.tri((a,c,d),s,n)
    def bytes(self):
        n=len(self.vertices)
        assert n<=24000 and n%3==0
        out=[struct.pack('<4sii',b'MSE1',n,8)]
        out.extend(struct.pack('<8f',*v) for v in self.vertices)
        for (color,m,r),ids in zip(self.mats,self.parts):
            assert len(ids)%3==0 and len(ids)>0
            out.append(struct.pack('<3Bffi',*color,m,r,len(ids)))
            out.append(struct.pack(f'<{len(ids)}H',*ids))
        return b''.join(out)

def build(name,old):
    h,shape,palette=DATA[name]
    dims=[(min(p[i] for p in old.vertices),max(p[i] for p in old.vertices)) for i in range(3)]
    (xmin,xmax),(lo,hi),(zmin,zmax)=dims
    out=Output(palette.split(','))
    def blade(t,u,side):
        left,right=(curve(list(zip(BLADE_T,seq)),t) for seq in zip(*shape))
        left=max(xmin,left);right=min(xmax,right)
        y=blend(h,hi,t); s=(u+1)*.5
        c=blend(left,right,s)
        tip=max(.022,min(1,(1-t)*8))
        z=(.0108+.0017*(1-t))*(math.sin(math.pi*s)**.58)*tip
        # Hand-ground facet and a shallow longitudinal fuller are part of the new steel geometry.
        xg=abs(s-(.38 if name!='Kukri' else .53))
        if xg<.14:
            z-=.0017*(1-xg/.14)**1.25*math.sin(math.pi*t)**.9
        if name=='Tang': z*=.85
        return (c,y,side*z,s,t)
    stations=tuple(i/51 for i in range(52));edge_ring=RING
    for side in (-1,1):
        for i in range(len(stations)-1):
            t,k=stations[i:i+2]
            for j,(u,v) in enumerate(zip(edge_ring,edge_ring[1:])):
                slot=1 if j in (0,len(edge_ring)-2) else 2 if j in (1,len(edge_ring)-3) else 0
                step_pattern={'ClearingMachete':(11,13,20,22,29,31),'Bowie':tuple(range(8,32)),
                     'Kukri':(12,13,14,23,24,25,34,35,36),'Tang':tuple(range(5,38))}
                if j==5 and i in step_pattern[name]: slot=7
                if j==4 and i in step_pattern[name] and name in ('Bowie','Tang'): slot=2
                out.quad(blade(t,u,side),blade(t,v,side),blade(k,v,side),blade(k,u,side),slot,(0,0,side))
    # Mirror sides meet at the smoothly tapering contour. Join the two short end rings.
    for t,sgn in [(0,-1),(1,1)]:
        for u,v in zip(edge_ring,edge_ring[1:]):
            out.quad(blade(t,u,1),blade(t,v,1),blade(t,v,-1),blade(t,u,-1),2,(0,sgn,0))
    def revolved(stations,side_count,style,slot_for,cap=True):
        def point(i,j):
            y,rx,rz,cx=stations[i];u=j/side_count
            a=u*math.tau
            sx=math.cos(a);sz=math.sin(a)
            if style=='guard':
                fac=1+({'ClearingMachete':.034,'Bowie':.050,'Kukri':.070,'Tang':.085}[name])*math.cos((4 if name!='Tang' else 6)*a)
            elif name=='Tang':
                fac=1-.037*max(0,math.cos(7*math.tau*(y-lo)/(h-lo)+2*a))**5
            elif name=='ClearingMachete':
                fac=1-.042*max(0,math.cos(8*math.tau*(y-lo)/(h-lo)))**5
            else:
                fac=1-.009*math.cos(2*a+4*y)
            x=max(xmin,min(xmax,cx+rx*sx*fac))
            z=max(zmin,min(zmax,rz*sz*fac))
            # Soft normals along organic-contour sections, radial in view space.
            radius0=stations[max(0,i-1)][1];radius1=stations[min(len(stations)-1,i+1)][1]
            dy=stations[min(len(stations)-1,i+1)][0]-stations[max(0,i-1)][0]
            slope=(radius1-radius0)/max(1e-4,dy)
            n=(sx/max(.01,rx),-slope/max(.01,rx),sz/max(.01,rz))
            d=math.sqrt(sum(t*t for t in n))
            return x,y,z,u,(y-lo)/(h-lo),*(n0/d for n0 in n)
        for i in range(len(stations)-1):
            for j in range(side_count):
                a,b=point(i,j),point(i,j+1);c,d=point(i+1,j+1),point(i+1,j)
                mid=(j+.50)*math.tau/side_count
                out.quad(a,b,c,d,slot_for(i,j),(math.cos(mid),0,math.sin(mid)))
        for i,v in ([(0,-1),(len(stations)-1,1)] if cap else []):
            y,rx,rz,c=stations[i]; center=(c,y,0,.5,.5,0,v,0)
            for j in range(side_count):
                a,b=point(i,j),point(i,j+1)
                out.tri((center,(*a[:5],0,v,0),(*b[:5],0,v,0)),slot_for(max(0,i-1),j),(0,v,0))
    def intervals(knots,steps):
        return sorted(set([i/steps for i in range(steps+1)] +[t for t,_ in knots]))
    broad=name in ('Bowie','Tang')
    collarsize=(max(abs(xmin),xmax) if broad else .091 if name=='Kukri' else .076)
    if name=='ClearingMachete':collarsize=.070
    zpeak=min(abs(zmin),zmax)
    base=.041 if name!='Tang' else .038
    axis=[(0,.54),(.04,.85),(.12,1.15),(.25,1.01),(.56,.94),(.72,1.025),(.90,.97),(1,.77)]
    wa=.75 if name=='Tang' else .68
    stops=[]
    for t in intervals(axis,23):
        y=blend(lo,h-.039,t)
        x=base*curve(axis,t)
        c=(-.004*math.sin(math.pi*t) if name=='ClearingMachete' else .0035*math.sin(math.tau*t) if name=='Kukri' else 0)
        stops.append((y,x,x*wa,c))
    revolved(stops,26,'grip',lambda i,j:4 if (i in (1,len(stops)-3)) else 3)
    # Metal collar and guard are independent solid bevels, with no floating decor.
    guards=[(h-.077,.034,zpeak*.58,0),(h-.070,.043,zpeak*.68,0),(h-.052,.048,zpeak*.78,0),
      (h-.047,collarsize*.70,zpeak*.89,0),(h-.041,collarsize*.96,zpeak,0),
      (h-.033,collarsize,zpeak,0),(h-.022,collarsize*.90,zpeak*.94,0),
      (h-.016,collarsize*.64,zpeak*.82,0),(h-.010,.046,zpeak*.71,0),(h+.007,.038,zpeak*.56,0)]
    revolved(guards,32,'guard',lambda i,j: 7 if i==5 and j%8 in (1,2,3,4) else 6 if i in (0,2,7) else 5)
    pommel=[(blend(lo,h,.009),base*.82,zpeak*.61,0),(blend(lo,h,.028),base*1.13,zpeak*.81,0),
           (blend(lo,h,.051),base*1.20,zpeak*.93,0),(blend(lo,h,.067),base*1.12,zpeak*.90,0),
           (blend(lo,h,.085),base*1.05,zpeak*.77,0)]
    revolved(pommel,28,'guard',lambda i,j: 7 if i==2 else 5 if i<3 else 6)
    for part in out.parts: assert len(part)>0,(name,len(part))
    for i,(mn,mx) in enumerate(dims):
        a=min(v[i] for v in out.vertices);b=max(v[i] for v in out.vertices)
        assert mn-1e-6<=a and b<=mx+1e-6
        if i==1: assert abs(a-mn)<1e-7 and abs(b-mx)<1e-7
    assert all(math.isfinite(k) for v in out.vertices for k in v)
    assert all(.999<sum(x*x for x in v[3:6])<1.001 and 0<=v[6]<=1 and -1e-6<=v[7]<=1.02 for v in out.vertices)
    assert 10000 < len(out.vertices) < 24000 and sorted(i for part in out.parts for i in part)==list(range(len(out.vertices)))
    return out

def main():
    p=argparse.ArgumentParser();p.add_argument('source',type=Path);p.add_argument('output',type=Path);a=p.parse_args()
    R=a.output/'BladeForge/Resources';I=a.output/'BladeForge/UIAtlases/ItemIconAtlas'
    R.mkdir(parents=True,exist_ok=True);I.mkdir(parents=True,exist_ok=True)
    sheet=Image.new('RGBA',(1120,860),'#1b2027');d=ImageDraw.Draw(sheet)
    f=lambda n:ImageFont.truetype('DejaVuSans.ttf',n)
    d.text((35,23),'BLADE FORGE / REMODELLED COLLECTION',font=f(27),fill='#ded8c7')
    d.text((35,61),'New custom geometry • offline render preview',font=f(15),fill='#9faeb0')
    for i,name in enumerate(DATA):
        old=Mesh((a.source/(name+'.mse')).read_bytes())
        m=build(name,old); raw=m.bytes()
        magic,verts,parts=struct.unpack_from('<4sii',raw)
        assert magic==b'MSE1' and verts==len(m.vertices) and parts==8
        (R/(name+'.mse')).write_bytes(raw)
        ico=render(m,128,128,-.63,icon=True)
        assert ico.getchannel('A').getextrema()==(0,255)
        ico.save(I/('maryBlade'+name+'.png'),optimize=True)
        x=25+(i%2)*545;y=99+(i//2)*371
        d.rounded_rectangle((x,y,x+525,y+350),radius=11,fill='#25303a',outline='#424a4c')
        sheet.alpha_composite(render(m,485,268,-1.44),dest=(x+20,y+5))
        d.text((x+25,y+302),name,font=f(21),fill='#ded8c7')
        print(name,len(m.vertices)//3,[len(ids)//3 for ids in m.parts])
    sheet.convert('RGB').save(a.output/'preview.jpg',quality=94)
    sheet.resize((756,581),Image.Resampling.LANCZOS).convert('RGB').save(a.output/'preview-small.jpg',quality=90)
if __name__=='__main__':main()

