"""Smooth game-prop rebuild of Seax and Tanto. Only legacy art length anchors are read."""
from array import array
import math
from pathlib import Path
import struct
import sys
from ornate_collection import Mesh,render
T=math.tau

def smooth_table(rows,y):
    for a,b in zip(rows,rows[1:]):
        if y<=b[0]:
            f=min(1,max(0,(y-a[0])/(b[0]-a[0])))
            f=f*f*(3-2*f)
            return tuple(x+(v-x)*f for x,v in zip(a[1:],b[1:]))
    return rows[-1][1:]

class Prop(Mesh):
    def __init__(self,colors):
        self.vertices=[]
        self.parts=[[] for _ in range(8)]
        metallic=(.82,.88,.59,.06,.10,.84,.58,.50)
        rough=(.39,.27,.48,.70,.74,.38,.48,.41)
        self.mats=[(tuple(bytes.fromhex(c)),m,r) for c,m,r in zip(colors,metallic,rough)]
    def face(self,a,b,c,slot,out):
        p,q,r=[v[0] for v in (a,b,c)]
        a1,b1=[tuple(t[i]-p[i] for i in range(3)) for t in (q,r)]
        cross=(a1[1]*b1[2]-a1[2]*b1[1],a1[2]*b1[0]-a1[0]*b1[2],a1[0]*b1[1]-a1[1]*b1[0])
        if sum(x*x for x in cross)<1e-20:return
        if sum(x*y for x,y in zip(cross,out))<0:b,c=c,b
        n=len(self.vertices);self.parts[slot].extend((n,n+1,n+2))
        self.vertices.extend((*p,*normal,u,v) for p,normal,u,v in (a,b,c))
    def dump(self):
        n=len(self.vertices); assert n<=24000 and n%3==0
        result=bytearray(struct.pack('<4sii',b'MSE1',n,8))
        for v in self.vertices:result.extend(struct.pack('<8f',*v))
        for (color,metal,rough),ix in zip(self.mats,self.parts):
            assert ix
            result.extend(struct.pack('<3Bffi',*color,metal,rough,len(ix)))
            result.extend(array('H',ix).tobytes())
        return result

def unit(x):
    l=max(1e-14,math.sqrt(sum(v*v for v in x)))
    return tuple(v/l for v in x)
def vecdiff(x,y):return tuple(a-b for a,b in zip(x,y))
def cross(x,y):return (x[1]*y[2]-x[2]*y[1],x[2]*y[0]-x[0]*y[2],x[0]*y[1]-x[1]*y[0])

def ring(mesh,start,end,form,band,long=24,radial=24):
    def vertex(i,j):
        t=i/long; a=j/radial*T
        pos=form(t,a)
        da=vecdiff(form(t,a+.001),form(t,a-.001))
        dt=vecdiff(form(min(1,t+.001),a),form(max(0,t-.001),a))
        normal=unit(cross(dt,da))
        out=(math.cos(a),0,math.sin(a))
        if sum(a*b for a,b in zip(normal,out))<0:normal=tuple(-n for n in normal)
        return pos,normal,j/radial,t
    rs=[[vertex(i,j) for j in range(radial+1)] for i in range(long+1)]
    for i in range(long):
        for j in range(radial):
            a,b,c,d=rs[i][j],rs[i][j+1],rs[i+1][j+1],rs[i+1][j]
            out=a[1];m=band((i+.5)/long,(j+.5)/radial*T)
            mesh.face(a,b,c,m,out);mesh.face(a,c,d,m,out)
    for i,t,sgn in ((0,0,-1),(long,1,1)):
        row=rs[i]; at=tuple(sum(v[0][j] for v in row[:-1])/radial for j in range(3))
        y=start if i==0 else end
        c=((at[0],y,at[2]),(0,sgn,0),.5,t)
        for j in range(radial):
            def cap(v):
                a=v[2]*T;return v[0],(0,sgn,0),.5+math.cos(a)*.49,.5+math.sin(a)*.49
            mesh.face(c,cap(row[j]),cap(row[j+1]),band(t,(j+.5)/radial*T),(0,sgn,0))

def bulb(mesh,y0,y1,rx,rz,slot, trim=None, profile=0):
    def form(t,a):
        f=.72+.28*math.sin(math.pi*t)**.60
        ripple=1+profile*math.cos(4*a)*math.sin(math.pi*t)
        return math.cos(a)*rx*f*ripple,y0+(y1-y0)*t,math.sin(a)*rz*f
    ring(mesh,y0,y1,form,lambda t,a:trim if trim is not None and (t<.12 or t>.88) else slot,10,26)

def props(name,old):
    o=Mesh(old)
    lo=min(v[1] for v in o.vertices);hi=max(v[1] for v in o.vertices)
    s=name=='Seax';collar=.092 if s else .084
    colors=('777c7b','c5cac5','535c5c','543222','3e2920','af8c49','4b5150','887243') if s else ('858b8c','c7cecf','505e63','36262a','643a38','aa8c60','474d51','69594b')
    mesh=Prop(colors)
    # Continuous metal faces replace the angular stock prop. All dimensions are render units.
    profile=([(0,.058,.051),( .14,.062,.055),(.48,.071,.058),(.68,.068,.045),(.84,.061,.015),(.94,.031,-.005),(1,.005,-.0055)] if s else
             [(0,.049,.043),(.23,.052,.044),(.54,.059,.042),(.76,.061,.033),(.88,.055,.019),(1,.014,.0136)])
    def blade(t,a):
        low,high=smooth_table(profile,t)
        low,high=-low,high
        k=math.cos(a);flat=.64+(.36*math.sin(a)**2)
        x=(low+high)*.5+(high-low)*.5*k
        z=math.copysign((abs(math.sin(a))**.52)*flat,math.sin(a))*(.018*(1-t*.74)+.0015)
        # Fine taper under the point avoids a blunt slab edge in a first-person profile.
        z*=1-.95*t**24
        return x,collar+(hi-collar)*t,z
    def bladeband(t,a):
        ca=math.cos(a)
        if ca<-.91:return 1
        if ca>.94:return 2
        return 0
    ring(mesh,collar,hi,blade,bladeband,43,34)
    # Smooth sculpted handle, widened only within the old grip proportions.
    grip0=lo+.023;grip1=collar-.038
    def grip(t,a):
        band=.025*math.sin(t*math.tau*7) if not s else 0
        swell=.85+.15*math.sin(math.pi*t)**.6+band
        return math.cos(a)*(.047 if s else .038)*swell,grip0+(grip1-grip0)*t,math.sin(a)*(.031 if s else .027)*swell
    ring(mesh,grip0,grip1,grip,lambda t,a:4 if abs(math.sin(t*math.pi*(6 if s else 8)+a*2))<(.12 if s else .16) else 3,27,24)
    # Low-profile, rounded metal furniture and an inset contrasting guard band.
    bulb(mesh,lo,lo+.030,.046 if s else .037,.032 if s else .027,5,6,.1)
    bulb(mesh,collar-.044,collar+.004,.071 if s else .060,.035 if s else .034,5,7,.12 if not s else .04)
    bulb(mesh,collar-.071,collar-.043,.049 if s else .037,.032 if s else .028,6,5,.04)
    return mesh

if __name__=='__main__':
 root=Path(sys.argv[1]);out=Path(sys.argv[2])
 for n in ('Seax','Tanto'):
    m=props(n,(root/'Resources'/f'{n}.mse').read_bytes())
    (out/'Resources'/f'{n}.mse').write_bytes(m.dump())
    render(m,128,128,-.55,icon=True).save(out/'UIAtlases/ItemIconAtlas'/f'maryBlade{n}.png',optimize=True)
    print(n,len(m.vertices)//3)
