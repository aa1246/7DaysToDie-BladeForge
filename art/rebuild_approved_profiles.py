"""Approved, unitless side art → MSE display prop. No game stats or colliders."""
import argparse, json, math, re
from pathlib import Path
from ornate_collection import Mesh, cross, sub, render

def points(path):
    tokens=iter(re.findall(r'[MLQZ]|-?\d+(?:\.\d+)?',path))
    curve=[]
    for command in tokens:
        if command=='Z':
            curve.append(curve[0])
        elif command in 'ML':
            curve.append(tuple(float(next(tokens)) for _ in range(2)))
        elif command=='Q':
            a=curve[-1]
            c,b=[tuple(float(next(tokens)) for _ in range(2)) for i in range(2)]
            for i in range(1,25):
                t=i/24
                curve.append(tuple((1-t)**2*x+2*t*(1-t)*y+t*t*z for x,y,z in zip(a,c,b)))
        else:
            raise ValueError(command)
    return curve

def limits(line,x):
    hits=[]
    for (a,b),(c,d) in zip(line,line[1:]):
        if min(a,c)-1e-8<=x<=max(a,c)+1e-8:
            if abs(a-c)<1e-9:hits.extend((b,d))
            else:hits.append(b+(d-b)*(x-a)/(c-a))
    return min(hits),max(hits)

def unit(v):
    n=math.sqrt(sum(x*x for x in v))
    return tuple(x/n for x in v) if n>1e-12 else (0,0,1)

RING=[0,.027,.062,.125,.22,.36,.52,.66,.81,.91,.965,.985,1.]
DEPTH=(.0,.17,.31,.56,.83,.91,1.,1.,.91,.71,.50,.36,0.)
PARAM={
 'Seax':(76,86,26), 'Tanto':(85,105,24), 'ClearingMachete':(82,103,26),
 'Bowie':(87,106,28),'Kukri':(86,108,28),'Tang':(78,101,24),
 'Arcback':(95,114,25),'Sawback':(86,105,26),'Broadcleaver':(92,112,28),
}

def make(name,definition,old):
    curve=points(definition['path'])
    lo,hi=(f(p[0] for p in curve) for f in (min,max))
    yl,yh=(f(v[1] for v in old.vertices) for f in (min,max))
    grip,blade,thickness=PARAM[name]
    scale=(yh-yl)/(hi-lo)
    old_depth=max(abs(v[2]) for v in old.vertices)
    # Every corner and projected curve sample is represented. Thin out straight runs.
    corners={lo,hi,grip-1,grip,blade,blade+1,6,13}
    corners.update(float(t[0]) for t in re.findall(r'[ML]\s*(-?\d+)(?:\.\d+)?,(-?\d+)(?:\.\d+)?',definition['path']))
    # Curves are resampled to ~1.7 art px, dense enough for an anti-aliased screen silhouette.
    ys=sorted({v for v in corners|{lo+(hi-lo)*i/121 for i in range(122)} if lo<=v<=hi})
    mesh=Mesh.__new__(Mesh);mesh.vertices=[];mesh.parts=[[] for _ in range(8)];mesh.mats=old.mats
    def xyz(x,s,face):
        low,high=limits(curve,x)
        # Use the same exact plan-view silhouette. Relief only changes thickness.
        w=high-low
        z=0
        if x<grip:
            depth=old_depth*(.82+.14*math.sin(math.pi*max(0,x/grip)))
            z=depth*max(0,math.sin(math.pi*s))**.62
        elif x<blade:
            depth=old_depth*(.74+.20*math.sin(math.pi*(x-grip)/(blade-grip)))
            z=depth*max(0,math.sin(math.pi*s))**.72
        else:
            for a,b,h,k in zip(RING,RING[1:],DEPTH,DEPTH[1:]):
                if a<=s<=b:
                    eased=(s-a)/(b-a)
                    z=(h+(k-h)*eased)*old_depth*(thickness/100)*min(1,w/13)
                    break
            if .42<s<.67:z-=old_depth*.033*math.sin(math.pi*(s-.42)/.25)*min(1,w/17)
        return -(low+w*s)*scale,yl+(x-lo)*scale,face*z
    def vert(x,s,face):
        px=xyz(x,s,face)
        a=sub(xyz(min(x+.13,hi),s,face),xyz(max(x-.13,lo),s,face))
        b=sub(xyz(x,min(s+.006,1),face),xyz(x,max(s-.006,0),face))
        n=unit(cross(a,b))
        if (n[2]*face)<0:n=tuple(-v for v in n)
        return (*px,*n,s,((x-blade)/(hi-blade) if x>=blade else (x-lo)/(blade-lo)))
    def tri(a,b,c,slot,hint):
        n=cross(sub(b[:3],a[:3]),sub(c[:3],a[:3]))
        if sum(k*k for k in n)<1e-21:return
        if sum(x*y for x,y in zip(n,hint))<0:b,c=c,b
        k=len(mesh.vertices)
        mesh.vertices.extend((a,b,c));mesh.parts[slot].extend((k,k+1,k+2))
    for a,b in zip(ys,ys[1:]):
        x=(a+b)*.5
        for j,(s,t) in enumerate(zip(RING,RING[1:])):
            v=(s+t)*.5
            if x<grip: slot=5 if x<6 else 4 if v<.08 or v>.93 or 8.5<x<11 else 3
            elif x<blade: slot=6 if v<.10 or v>.92 else 5 if not .24<v<.79 else 7
            elif v>.89:slot=1
            elif v<.098:slot=2
            else:slot=0
            for face in (-1,1):
                A,B,C,D=vert(a,s,face),vert(a,t,face),vert(b,t,face),vert(b,s,face)
                tri(A,B,C,slot,(0,0,face));tri(A,C,D,slot,(0,0,face))
    for x,face in ((lo,-1),(hi,1)):
        def cap(v,front):
            return (*xyz(x,v,front),0,face,0,v,((x-blade)/(hi-blade) if x>=blade else (x-lo)/(blade-lo)))
        for s,t in zip(RING,RING[1:]):
            A,B,C,D=cap(s,1),cap(t,1),cap(t,-1),cap(s,-1)
            tri(A,B,C,5 if face<0 else 2,(0,face,0))
            tri(A,C,D,5 if face<0 else 2,(0,face,0))
    assert all(mesh.parts) and 8000<=len(mesh.vertices)<=24000,(name,len(mesh.vertices))
    assert all(math.isfinite(k) for v in mesh.vertices for k in v)
    return mesh

if __name__=='__main__':
    p=argparse.ArgumentParser();p.add_argument('previous',type=Path);p.add_argument('resources',type=Path);p.add_argument('icons',type=Path)
    a=p.parse_args()
    profiles=json.loads(Path(__file__).with_name('approved_game_prop_profiles.json').read_text())
    for name,definition in profiles.items():
        old=Mesh((a.previous/(name+'.mse')).read_bytes())
        m=make(name,definition,old)
        (a.resources/(name+'.mse')).write_bytes(m.bytes())
        render(m,128,128,-.58,icon=True).save(a.icons/('maryBlade'+name+'.png'),optimize=True)
        print(name,len(m.vertices)//3,'triangles')
