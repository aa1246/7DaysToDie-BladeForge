"""Original visual meshes in normalized game space. No weapon, physics or hitbox data."""
import math, struct, random
from math import sin,cos,tau,pi
from pathlib import Path
from ornate_collection import Mesh, cross, sub

# old y limits preserve the authored in-hand proportions. Design cross-sections
# use a separate parameter on each side of the ridge. The last row is the tip.
NAMES='Seax Tanto ClearingMachete Bowie Kukri Tang Arcback Sawback Broadcleaver'.split()
TITLES=['Oath of Crows','Midnight Bloom','Last Signal','Briar Saint','Sun Eater','Jade Exile','Moonfall','Railbreaker','Red Cathedral']
SIZES=[(-.36,.691),(-.351,.624),(-.36,.821),(-.355,.709),(-.369,.723),(-.343,.914),(-.264,.780),(-.264,.850),(-.264,.860)]
PROFILES=[
 [(0,51,-49),(.07,71,-52),(.105,73,-73),(.14,70,-62),(.23,67,-65),(.51,72,-73),(.69,74,-76),(.73,80,-75),(.745,68,-75),(.77,62,-75),(.81,58,-75),(.86,36,-74),(.95,-25,-66),(1,-57,-58)],
 [(0,42,-38),(.12,44,-43),(.41,48,-41),(.68,61,-36),(.755,63,-34),(.81,64,-34),(.821,64,-30),(.952,69,38),(1,71,70)],
 [(0,43,-58),(.08,45,-62),(.093,52,-51),(.14,49,-45),(.38,54,-49),(.66,70,-83),(.814,92,-99),(.825,76,-99),(.858,74,-96),(.87,100,-94),(.942,110,-66),(.977,76,-27),(1,36,35)],
 [(0,61,-53),(.079,60,-60),(.092,56,-40),(.129,54,-39),(.143,54,-72),(.43,59,-82),(.61,76,-83),(.656,89,-79),(.675,70,-77),(.71,56,-73),(.779,47,-61),(.85,52,-37),(.936,76,17),(1,104,103)],
 [(0,49,-55),(.074,65,-64),(.085,68,-35),(.112,74,-44),(.13,76,-26),(.232,81,-22),(.36,65,-58),(.49,17,-131),(.62,-5,-180),(.725,-5,-190),(.81,-7,-175),(.93,-45,-132),(1,-88,-89)],
 [(0,42,-42),(.12,44,-43),(.36,45,-41),(.63,50,-32),(.856,67,-15),(.925,76,3),(.969,81,33),(1,84,83)],
 [(0,42,-43),(.04,60,-72),(.078,61,-43),(.145,81,-33),(.25,115,-35),(.44,148,-32),(.574,144,-20),(.67,128,9),(.755,107,49),(.838,94,44),(.926,97,66),(1,155,154)],
 [(0,55,-48),(.052,69,-51),(.09,66,-60),(.115,64,-53),(.61,73,-68),(.678,93,-67),(.74,86,-64),(.755,56,-62),(.778,50,-59),(.864,49,-43),(.96,57,4),(1,53,52)],
 [(0,62,-65),(.07,85,-91),(.115,103,-88),(.16,105,-117),(.43,112,-123),(.68,123,-132),(.769,132,-130),(.803,114,-128),(.829,112,-127),(.858,139,-124),(.928,141,-107),(.95,139,-91),(.985,58,-59),(1,8,7)]]
# oxides, polished edge, spine, grip, binding, gunmetal, trim, cabochon
PALETTES=[
 '475766 ece5cf 273340 442725 8b3422 393c40 d69643 cf5e13',
 '3e495c f7f5e5 23283a 1a1620 992235 352334 e6b659 d31730',
 '49534f dfe3ce 263431 453827 64713f 233632 cc8224 e69f26',
 '576276 f4eedc 302635 70301d 35161b 363640 d6ad66 90152a',
 '34484b eeddc0 302621 46261e 8e3624 373036 e18b45 ef4016',
 '355159 e6f6ed 183b40 173531 126256 273336 ebbb63 26b889',
 '384568 e4f5ff 17213c 221d38 404489 2f3646 b7d4de 5270d5',
 '4f5c60 e7eee8 292e39 292627 874128 313437 da9142 cdc0a4',
 '513f48 f2ded2 322934 391b24 982c2d 3c3239 d89455 b91c21']

def palette(k): return [tuple(bytes.fromhex(s)) for s in PALETTES[k].split()]
def unit(v):
    m=math.hypot(*v)
    return tuple(q/max(m,1e-15) for q in v)
def dot(a,b):return sum(x*y for x,y in zip(a,b))
def add(a,b):return tuple(x+y for x,y in zip(a,b))

def interp(rows,t,c):
    i=next((j for j in range(len(rows)-1) if rows[j+1][0]>=t),len(rows)-2)
    def slope(j):
        a,b=rows[j],rows[j+1];return (b[c]-a[c])/(b[0]-a[0])
    def tangent(j):
        if j==0 or j==len(rows)-1:return slope(min(j,len(rows)-2))
        a,b=slope(j-1),slope(j);return 2*a*b/(a+b) if a*b>0 else 0
    a,b=rows[i],rows[i+1]; d=b[0]-a[0];u=(t-a[0])/d
    return (1-u)**2*((1+2*u)*a[c]+u*d*tangent(i))+u*u*((3-2*u)*b[c]+(u-1)*d*tangent(i+1))

class Relic(Mesh):
    def __init__(self,k):
        self.vertices=[];self.parts=[[] for _ in range(8)]
        self.mats=list(zip(palette(k),(.76,.91,.73,.06,.12,.82,.85,.45),(.38,.19,.46,.76,.65,.42,.27,.16)))
    def tri(self,s,a,b,c,hint=None,smooth=None):
        n=cross(sub(b[:3],a[:3]),sub(c[:3],a[:3]))
        if math.hypot(*n)<1e-11:return
        n=unit(n)
        if hint and dot(hint,n)<0:
            b,c=c,b;n=tuple(-v for v in n)
            if smooth:smooth=[smooth[0],smooth[2],smooth[1]]
        # Generate a private tangent frame on very small corner caps.
        if abs((b[3]-a[3])*(c[4]-a[4])-(c[3]-a[3])*(b[4]-a[4]))<1e-10:
            a=(*a[:3],.45,.45);b=(*b[:3],.53,.45);c=(*c[:3],.45,.53)
        for j,p in enumerate((a,b,c)):
            norm=smooth[j] if smooth and dot(n,smooth[j])>.25 else n
            self.parts[s].append(len(self.vertices));self.vertices.append((*p[:3],*norm,*p[3:]))
    def quad(self,s,a,b,c,d,hint=None,ns=None):
        self.tri(s,a,b,c,hint,ns[:3] if ns else None)
        self.tri(s,a,c,d,hint,[ns[i] for i in (0,2,3)] if ns else None)
    def lathe(self,rows,slots,n=12,axis=1,at=(0,0,0),flute=0):
        # Elliptical sections; bevel bands are separate material islands.
        def pos(j,i):
            y,r,h,x=rows[j];q=i*tau/n;f=1+flute*cos(4*q)
            a,b=x+r*cos(q)*f,h*sin(q)*f
            return add(at,((y,a,b),(a,y,b),(a,b,y))[axis])
        for j,slot in enumerate(slots):
            for i in range(n):
                def pt(l,k):return (*pos(l,k),k/n,l/(len(rows)-1))
                def norm(l,k):
                    n=unit(cross(sub(pos(l,k+1),pos(l,k-1)),sub(pos(j+1,k),pos(j,k))))
                    return tuple(-x for x in n) if (axis==1) != (rows[0][0]>rows[-1][0]) else n
                order=[(j,i),(j,i+1),(j+1,i+1),(j+1,i)];norms=[norm(*o) for o in order]
                self.quad(slot,*(pt(*o) for o in order),norm(j,i+.5),norms)
        for j,sign in ((0,-1),(len(rows)-1,1)):
            a,b=pos(j,0),pos(j,n//2);p=tuple((x+y)/2 for x,y in zip(a,b));h=[0,0,0];h[axis]=sign if rows[0][0]<rows[-1][0] else -sign
            def edge(i):return (*pos(j,i),.5+.43*cos(i*tau/n),.5+.43*sin(i*tau/n))
            for i in range(n):self.tri(slots[0 if j==0 else -1],(*p,.5,.5),edge(i),edge(i+1),h)
    def rail(self,points,slot,n=8):
        # Curved tubes for finger bows, ornamental quillons and winding strips.
        def sec(j,i):
            x,y,z,r=points[j];d=unit(sub(points[min(j+1,len(points)-1)][:3],points[max(0,j-1)][:3]))
            p=unit(cross(d,(0,0,1))) if abs(d[2])<.9999 else (1,0,0);b=cross(d,p)
            f=[cos(i*tau/n)*u+sin(i*tau/n)*v for u,v in zip(p,b)]
            return (*[l+r*m for l,m in zip((x,y,z),f)],i/n,j/(len(points)-1))
        for j in range(len(points)-1):
            for i in range(n):
                a,b,c,d=sec(j,i),sec(j,i+1),sec(j+1,i+1),sec(j+1,i)
                self.quad(slot,a,b,c,d,sub(sec(j,i+.5)[:3],points[j][:3]))
        for j,other in ((0,1),(-1,-2)):
            for i in range(n):self.tri(slot,(*points[j][:3],.5,.5),sec(j,i),sec(j,i+1),sub(points[j][:3],points[other][:3]))
    def jewel(self,x,y,z,r,slot=7,n=12):
        for side in (-1,1):
            self.lathe([(side*zz,r*w,r*w,0) for zz,w in [(z-.009,1),(z,.98),(z+.004,.86),(z+.004,.72),(z+.008,.62),(z+.012,.32)]],[5,6,6,slot,slot],n,2,(x,y,0))

def make(k):
    m=Relic(k);bot,top=SIZES[k];g=(-.018,-.014,.017,.006,.018,.042,.042,.047,.059)[k]
    rng=random.Random(9100+k);profile=PROFILES[k]
    ticks=set([t[0] for t in profile]+[j/31 for j in range(32) if k!=7 or not .125<j/31<.64])
    if k==7:
        for i in range(10):ticks.update(.124+.052*(i+x) for x in (.16,.24,.97))
    chips=[]
    for i in range((3,1,5,2,3,1,2,5,6)[k]):
        t=.18+.58*(i+.5+rng.uniform(-.2,.2))/(3,1,5,2,3,1,2,5,6)[k];r=rng.uniform(.0025,.007)
        chips.append((t,r,rng.uniform(.002,.0065))); ticks.update((t-r,t,t+r))
    # Sharp edge, bevel, main steel panel, recessed channel, spine.
    ring=[(0,0),(.061,.34),(.219,.79),(.31,.94),(.67,1),(.695,.84),(.77,.84),(.798,1),(.928,.94),(.981,.70),(1,0)]
    def section(t,u,h,sign):
        a,b=interp(profile,t,1)*.001,interp(profile,t,2)*.001
        if k==7 and .124<=t<.644:
            d=((t-.124)/.052)%1
            a+=.027*max(0,(u-.798)/.202)*max(0,min(1,(d-.16)/.08,(.97-d)/.58))
        b+=max(0,1-u/.219)*sum(height*max(0,1-abs(t-center)/r) for center,r,height in chips)
        thick=(.014,.012,.016,.015,.017,.012,.014,.016,.020)[k]*min(1,(a-b)/.077)*(1-.26*t)
        return (b+(a-b)*u,g-.005+(top-g+.005)*t,sign*thick*h,u,t)
    ticks=sorted(ticks)
    for sign in (-1,1):
        rings=[[section(t,u,h,sign) for u,h in ring] for t in ticks]
        for j,(a,b) in enumerate(zip(rings,rings[1:])):
            for i,slot in enumerate((1,1,0,0,2,0,2,0,2,1)):
                if k==7 and i>=7 and .12<ticks[j]<.646:slot=2 if i<9 else 1
                m.quad(slot,a[i],b[i],b[i+1],a[i+1],(0,0,sign))
    for t,y in ((0,-1),(1,1)):
        def cap(i,f):
            p=section(t,*ring[i],f)
            return (*p[:3],p[3],.5+p[2]*12)
        for i in range(len(ring)-1):m.quad(2,cap(i,1),cap(i+1,1),cap(i+1,-1),cap(i,-1),(0,y,0))
    # Oval pommel with a raised seat for the simulated tassel. Separate upper and lower ferrules.
    rad=(.043,.039,.044,.044,.046,.036,.037,.041,.046)[k];dep=.032
    def band(y,r,h,w,slot=6):
        m.lathe([(y+w*d,r*s,h*s,0) for d,s in [(-.5,.88),(-.26,1),(.26,1),(.5,.88)]],[slot,slot,slot],12)
    m.lathe([(bot+y,r*rad,z,0) for y,r,z in [(0,.72,.024),(.006,1.18,.035),(.018,1.20,.038),(.032,1.13,.036),(.044,1.05,.031),(.055,.91,.029)]],[6,5,5,6,2],16)
    m.jewel(0,bot+.018,.037,.014,6,8)
    h0,h1=bot+.042,g-.043
    def grip(t):
        w=1-.11*sin(t*pi)+.052*sin(t*pi*3+k*.62)
        x=(.006,0,.013,.009,.019,.002,.010,.003,.007)[k]*sin(t*pi)
        return (h0+t*(h1-h0),w*rad,dep*(.94+.06*cos(t*tau)),x)
    m.lathe([grip(i/14) for i in range(15)],[3]*14,16)
    for t in (.045,.93):
        y,w,z,x=grip(t);band(y,w+.005,z+.004,.013,6)
    if k in (1,4,5,6,7):
        # Counter-wound wrap; the braid is relief geometry, not a painted stripe.
        for hand in (-1,1):
            pts=[]
            for j in range(57):
                t=.05+.88*j/56;y,w,z,x=grip(t);a=hand*tau*(j/14)+pi*.5
                pts.append((x+w*cos(a),y,z*sin(a),.0064 if k!=7 else .004))
            m.rail(pts,4,5)
    else:
        for t in (.2,.5,.8):
            y,w,z,x=grip(t);m.jewel(x,y,z,.010 if t!=.5 else .013,6 if t!=.5 else 7,8)
        for t in (.105,.87):
            y,w,z,x=grip(t);band(y,w+.004,z+.004,.012,4)
    if k in (0,2,3,7,8):
        # A torn field repair binding at the base of the handle.
        for t in (.245,.293,.336):
            y,w,z,x=grip(t)
            m.lathe([(y+.018*a,w*b,z*b,x) for a,b in [(-.5,1.02),(-.32,1.08),(.35,1.07),(.46,1.04)]],[4,4,4],12)
    # Blade throat and lobed guard with stepped, contrasting ridges.
    width=(.084,.089,.089,.108,.084,.090,.095,.081,.116)[k]
    m.lathe([(g+y,r*width,d,0) for y,r,d in [(-.055,.50,.030),(-.044,.60,.036),(-.035,.65,.037),(-.024,.92,.045),(-.018,1,.049),(-.005,1,.049),(.002,.91,.046),(.008,.73,.034),(.026,.69,.026),(.032,.59,.021)]],[2,6,5,6,5,6,5,6,2],16,flute=(.04,.13,.04,.06,.09,.14,.08,.04,.065)[k])
    for sign in (-1,1):
        length=((.041,.018),(.008,.008),(.050,.023),(.063,.041),(.045,.016),(.024,.024),(.065,.062),(.030,.045),(.038,.046))[k][sign>0]
        bend=((.048,-.019),(.007,.007),(-.03,.028),(-.055,.059),(.032,-.016),(.035,.035),(-.052,.062),(.034,-.039),(.045,.039))[k][sign>0]
        pts=[(sign*(width*.66+(width*.34+length)*u),g-.013+bend*u**1.8,0,.020*(1-u*.91)) for u in (0,.29,.48,.69,.88,1)]
        if k!=1:
            m.rail(pts,5,10);m.rail([(x,y+.007,z+r*.72,r*.39) for x,y,z,r in pts],6,6)
    if k in (2,7,8):
        # Salvaged knuckle bow. The broken arch on the cleaver curves around the grip.
        extent=(.122 if k==2 else .105 if k==7 else .143)
        pts=[(-x*extent,bot+t*(g-bot),0,w) for x,t,w in [(.19,.07,.015),(.63,.095,.014),(.85,.17,.012),(.98,.29,.010),(1,.58,.012),(.97,.75,.013),(.86,.89,.018),(.54,.96,.018)]]
        m.rail(pts,5);m.rail([(x-.003,y,z+w*.82,.004) for x,y,z,w in pts],6,6)
        for j in (2,4,6):
            x,y,z,w=pts[j];m.jewel(x,y,w*.8,.008,6,8)
    m.jewel(0,g-.011,.048,.032 if k in (3,4,8) else .026,7,12)
    for sign in (-1,1):m.jewel(sign*width*.62,g-.011,.038,.011,6,8)
    assert 8000<=len(m.vertices)<=24000,(k,len(m.vertices))
    return m

if __name__=='__main__':
    for k,name in enumerate(NAMES):
        m=make(k); print(name,len(m.vertices)//3, 'triangles')
