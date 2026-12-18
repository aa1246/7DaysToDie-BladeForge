"""Rebuild six ornamental game props in abstract Unity render space.
These are nonfunctional fantasy-art meshes; no collider, pose, or stats are edited.
The immutable input is the RC35 game's six visual MSE files."""
import argparse
import math
import struct
from pathlib import Path

TAU=math.tau
# Display identity: palette, badge, silhouette sweep, collar, engraving motif.
STYLES={
    "Seax":("Ash & Amber",.112,.016,.082,.034,6,7,"braid",
            ("4e535a","d8d0af","353e4b","9a6745","322225","855a41","e3b674","271e31")),
    "Tanto":("Crimson Fan",.126,.008,.084,.033,5,7,"fan",
             ("6f8d97","e4eff0","29414e","352533","a9484c","efca88","473043","217b77")),
    "ClearingMachete":("Ember Survey",.116,.024,.072,.037,5,7,"signal",
                       ("738989","d2e2d8","28383c","3d5144","a4ad70","f6a349","525f59","242c2c")),
    "Bowie":("Gilt Briar",.071,-.016,.103,.032,5,7,"briar",
             ("778b94","e7ede9","353b46","85452d","c78050","efbc6b","6b4841","38242c")),
    "Kukri":("Copper Sun",.078,-.035,.083,.036,5,7,"sun",
             ("5a7476","e0e4d2","354953","56332d","ac6650","e3a06f","644438","882d43")),
    "Tang":("Jade Cloud",.067,.023,.107,.033,5,7,"cloud",
            ("879cae","f1e6cc","2d5360","154248","59a898","e7bf70","39525a","a63f4c")),
}
def rgb(h):return tuple(int(h[i:i+2],16) for i in (0,2,4))
def clamp(v,a,b):return min(b,max(a,v))
def sub(a,b):return tuple(x-y for x,y in zip(a,b))
def cross(a,b):return (a[1]*b[2]-a[2]*b[1],a[2]*b[0]-a[0]*b[2],a[0]*b[1]-a[1]*b[0])

class Mesh:
    def __init__(self,raw):
        magic,n,s=struct.unpack_from("<4sii",raw)
        assert magic==b"MSE1" and s==8 and 3<=n<=24000
        self.vertices=[list(struct.unpack_from("<8f",raw,12+32*i)) for i in range(n)]
        self.parts=[];self.mats=[];offset=12+32*n
        for _ in range(s):
            r,g,b,metal,rough,c=struct.unpack_from("<3Bffi",raw,offset)
            offset+=15
            self.parts.append(list(struct.unpack_from(f"<{c}H",raw,offset)))
            self.mats.append(((r,g,b),metal,rough))
            offset+=2*c
        assert offset==len(raw) and sum(map(len,self.parts))==n
    def triangle(self,points,part,desired=None):
        a,b,c=points
        normal=cross(sub(b,a),sub(c,a))
        mag=math.sqrt(sum(i*i for i in normal))
        if mag<=1e-9:return
        n=tuple(t/mag for t in normal)
        if desired and sum(x*y for x,y in zip(n,desired))<0:
            b,c=c,b;n=tuple(-x for x in n)
        start=len(self.vertices)
        self.parts[part].extend((start,start+1,start+2))
        self.vertices.extend((*p,*n,p[0]*6+p[2]*1.7,p[1]*3.8) for p in (a,b,c))
    def bytes(self):
        assert 3<=len(self.vertices)<=24000 and len(self.vertices)%3==0
        chunks=[struct.pack("<4sii",b"MSE1",len(self.vertices),len(self.parts))]
        chunks.extend(struct.pack("<8f",*p) for p in self.vertices)
        for (color,metal,rough),ids in zip(self.mats,self.parts):
            chunks.append(struct.pack("<3Bffi",*color,metal,rough,len(ids)))
            chunks.append(struct.pack(f"<{len(ids)}H",*ids))
        return b"".join(chunks)
    def triangles(self):
        for part, ids in enumerate(self.parts):
            for index in range(0,len(ids),3):
                yield part,[self.vertices[j][:3] for j in ids[index:index+3]]

class Projection:
    def __init__(self,mesh):
        self.tris=[p for _,p in mesh.triangles()]
        self.edges=[(a,b) for p in self.tris for a,b in zip(p,p[1:]+p[:1])]
        self.sectionCache={}
    def section(self,y):
        key=round(y,6)
        if key in self.sectionCache:return self.sectionCache[key]
        points=[]
        for a,b in self.edges:
            if min(a[1],b[1])<=y<=max(a[1],b[1]) and abs(b[1]-a[1])>1e-7:
                k=(y-a[1])/(b[1]-a[1])
                points.append(a[0]+(b[0]-a[0])*k)
        answer=(min(points),max(points)) if points else (0,0)
        self.sectionCache[key]=answer
        return answer
    def front(self,x,y,side):
        d=None
        for a,b,c in self.tris:
            if not (min(a[1],b[1],c[1])-.000001<=y<=max(a[1],b[1],c[1])+.000001 and
                    min(a[0],b[0],c[0])-.000001<=x<=max(a[0],b[0],c[0])+.000001):continue
            dx,dy=b[0]-a[0],b[1]-a[1];ex,ey=c[0]-a[0],c[1]-a[1]
            det=dx*ey-dy*ex
            if abs(det)<1e-8:continue
            q,r=x-a[0],y-a[1]
            u=(q*ey-r*ex)/det;v=(dx*r-dy*q)/det
            if min(u,v,1-u-v)<-1e-6:continue
            z=(a[2]+u*(b[2]-a[2])+v*(c[2]-a[2]))*side
            d=z if d is None else max(d,z)
        return None if d is None else side*(d+.0012)
    def point(self,u,y,side):
        lo,hi=self.section(y)
        x=lo+(hi-lo)*u
        z=self.front(x,y,side)
        return None if z is None else (x,y,z)

def collar(mesh,y,rx,rz,span,style,accent,shadow,cx=0):
    ring=[]
    n=20
    for ratio,shift in ((.68,-.5),(1,-.24),(1,.24),(.68,.5)):
        pts=[]
        for i in range(n):
            a=TAU*i/n
            # The shapes are decorative rays/scallops in game-space.
            if style=="cloud":profile=1+.18*math.cos(4*a)+.09*math.cos(8*a)
            elif style=="fan":profile=1+.14*math.cos(5*a)
            elif style=="briar":profile=1+.18*math.cos(2*a)
            elif style=="sun":profile=1+.12*math.cos(8*a)
            elif style=="signal":profile=1+.14*math.cos(2*a)+.09*math.sin(a)
            else:profile=1+.08*math.cos(6*a)
            pts.append((cx+math.cos(a)*rx*ratio*profile,y+span*shift,math.sin(a)*rz*ratio*profile))
        ring.append(pts)
    for layer in range(3):
        for i in range(n):
            j=(i+1)%n
            a,b,c,d=ring[layer][i],ring[layer][j],ring[layer+1][j],ring[layer+1][i]
            o=(a[0]-cx,0,a[2])
            piece=accent if layer!=1 or i%4==0 else shadow
            mesh.triangle((a,b,c),piece,o);mesh.triangle((a,c,d),piece,o)
    for layer,sign in ((0,-1),(3,1)):
        for i in range(n):
            a,b=ring[layer][i],ring[layer][(i+1)%n]
            mesh.triangle(((cx,a[1],0),a,b),accent,(0,sign,0))

def ribbon(mesh,project,points,part,thickness=.012):
    # Project two narrow edges onto the existing render faces instead of
    # putting a floating plane through the display art.
    tris=0
    for side in (-1,1):
        previous=None
        for idx,(u,y) in enumerate(points):
            p,q=points[max(0,idx-1)],points[min(len(points)-1,idx+1)]
            lu,ly=q[0]-p[0],(q[1]-p[1])*4
            div=max(.001,math.hypot(lu,ly))
            du=-ly*thickness/div;dy=lu*thickness/(4*div)
            a=project.point(u-du,y-dy,side);b=project.point(u+du,y+dy,side)
            here=None if a is None or b is None else (a,b)
            if previous and here:
                mesh.triangle((previous[0],previous[1],here[1]),part,(0,0,side))
                mesh.triangle((previous[0],here[1],here[0]),part,(0,0,side))
                tris+=2
            previous=here
    return tris

def decor(mesh,project,start,end,style,accent,shadow):
    lng=end-start
    def path(seq,part=accent,w=.010):
        pts=[(x,start+lng*t) for x,t in seq]
        return ribbon(mesh,project,pts,part,w)
    # All styles share a dark recessed motif and a bright accent, but their
    # game-art glyphs and guard shapes are genuinely different.
    for sign in (-1,1):
        path([(0.5+sign*(.20+.023*math.sin(t*math.pi)),t) for t in (.05,.12,.24,.42,.64,.83,.92)],shadow,.018)
    if style=="braid":
        for sign in (-1,1):
            path([(.50+sign*.14*math.sin(t*math.pi*5),t) for t in (i/35 for i in range(36))],accent,.013)
    if style=="fan":
        for i in range(5):
            t=.12+.16*i
            for sign in (-1,1):
                path([(.5,t),(.5+sign*.11,t+.035),(.5+sign*.16,t+.092)],accent,.014)
            path([(.49,t),(.49,t+.085)],shadow,.018)
    if style=="signal":
        for i in range(4):
            t=.12+i*.18
            path([(.40,t),(.55,t),(.65,t+.071),(.51,t+.071),(.40,t)],accent,.013)
    if style=="briar":
        path([(.5+.087*math.sin(t*TAU*1.5),t) for t in (i/28 for i in range(29))],accent,.012)
        for i in range(7):
            t=.10+i*.115
            center=.5+.087*math.sin(t*TAU*1.5)
            sign=(-1)**i
            path([(center,t),(center+sign*.16,t+.047),(center+sign*.06,t+.087),(center,t)],accent,.011)
    if style=="sun":
        for j in range(3):
            t=.17+j*.29
            path([(.5+.14*math.cos(a),t+.058*math.sin(a)) for a in (i*TAU/16 for i in range(17))],accent,.011)
            for sign in (-1,1):
                path([(.5,t),(.5+sign*.084,t+.021),(.5,t+.047),(.5-sign*.084,t+.021),(.5,t)],shadow,.014)
    if style=="cloud":
        for sign in (-1,1):
            path([(.5+sign*(.09+.07*math.sin(t*math.pi*5)),t) for t in (i/32 for i in range(33))],accent,.015)
        for t in (.22,.50,.78):
            path([(.5,t-.043),(.61,t),(.5,t+.043),(.39,t),(.5,t-.043)],accent,.014)

def upgrade(name,baseline):
    label,heel,sweep,rx,rz,accent,shadow,style,palette=STYLES[name]
    m=Mesh(baseline)
    low=min(p[1] for p in m.vertices);high=max(p[1] for p in m.vertices)
    for v in m.vertices:
        t=clamp((v[1]-heel)/(high-heel),0,1)
        if t>0:
            amount=.14 if name!="Kukri" else .075
            oldx=v[0]
            stretch=1+amount*math.sin(math.pi*t)
            bend=(oldx*amount*math.pi*math.cos(math.pi*t)+2*sweep*t)/(high-heel)
            v[0]=oldx*stretch+sweep*t*t
            nx=v[3]/stretch
            ny=v[4]-bend*nx
            nz=v[5]
            norm=math.sqrt(nx*nx+ny*ny+nz*nz)
            v[3:6]=(nx/norm,ny/norm,nz/norm)
    for i,color in enumerate(palette):
        metal,rough=m.mats[i][1:]
        if i==accent:metal,rough=.78,.36
        if i in (0,1) and metal>=.45:rough=.33 if i==1 else .44
        m.mats[i]=(rgb(color),metal,rough)
    project=Projection(m)
    before=len(m.vertices)
    decor(m,project,heel+(high-heel)*.15,heel+(high-heel)*.85,style,accent,shadow)
    # Two inset grip inlays placed against the same visible grip surfaces.
    for t in (.25,.52):
        y=low+(heel-low)*t
        for j in (-1,1):
            ribbon(m,project,[(.5,y-.021),(.5+j*.19,y),(.5,y+.021)],accent,.021)
    # Layered sculpted collars and a rim at the pommel. No dimensions from
    # physical blades or components go into this visual build.
    collar(m,heel-.015,rx,rz,.029,style,accent,shadow)
    collar(m,heel-.044,rx*.60,rz*.84,.014,style,accent,shadow)
    collar(m,low+.021,rx*.54,rz*.84,.025,style,accent,shadow)
    assert len(m.vertices)>before+600,(name,len(m.vertices),before)
    assert low-1e-6<=min(p[1] for p in m.vertices) and max(p[1] for p in m.vertices)<=high+1e-6
    return m

def render(mesh,width,height,angle,icon=False):
    """Software studio preview of the *exported* mesh. Not a Unity screenshot."""
    import numpy as np
    from PIL import Image
    aa=2
    w,h=width*aa,height*aa
    yaw=.30
    c,s=math.cos(yaw),math.sin(yaw)
    a,b=math.cos(angle),math.sin(angle)
    v=np.array(mesh.vertices)
    xx=v[:,0]*c-v[:,2]*s
    yy=v[:,1]
    zz=v[:,0]*s+v[:,2]*c
    px=xx*a-yy*b
    py=xx*b+yy*a
    scale=min(.88*w/max(.01,px.max()-px.min()),.80*h/max(.01,py.max()-py.min()))
    px=(px-(px.min()+px.max())*.5)*scale+w*.50
    py=-(py-(py.min()+py.max())*.5)*scale+h*.49
    nx=v[:,3]*c-v[:,5]*s
    ny=v[:,4]
    nz=v[:,3]*s+v[:,5]*c
    N=np.column_stack((nx,ny,nz))
    diffuse=np.clip(N@np.array([-.23,.33,.915]),0,1)
    glint=np.clip(N@np.array([-.12,.19,.97]),0,1)
    zout=np.full((h,w),-1e7)
    canvas=np.zeros((h,w,4),dtype=np.uint8)
    for i, ids in enumerate(mesh.parts):
        color,metal,rough=mesh.mats[i]
        base=np.array(color,dtype=float)
        for j in range(0,len(ids),3):
            A,B,C=ids[j:j+3]
            x0=max(0,int(math.floor(min(px[A],px[B],px[C]))));x1=min(w,int(math.ceil(max(px[A],px[B],px[C])))+1)
            y0=max(0,int(math.floor(min(py[A],py[B],py[C]))));y1=min(h,int(math.ceil(max(py[A],py[B],py[C])))+1)
            if x0>=x1 or y0>=y1:continue
            den=(py[B]-py[C])*(px[A]-px[C])+(px[C]-px[B])*(py[A]-py[C])
            if abs(den)<1e-6:continue
            X,Y=np.meshgrid(np.arange(x0,x1)+.5,np.arange(y0,y1)+.5)
            U=((py[B]-py[C])*(X-px[C])+(px[C]-px[B])*(Y-py[C]))/den
            V=((py[C]-py[A])*(X-px[C])+(px[A]-px[C])*(Y-py[C]))/den
            W=1-U-V
            Z=zz[A]*U+zz[B]*V+zz[C]*W
            depth=zout[y0:y1,x0:x1]
            mask=(U>=0)&(V>=0)&(W>=0)&(Z>depth)
            if not mask.any():continue
            light=(diffuse[A]*U+diffuse[B]*V+diffuse[C]*W)[mask]
            shine=(glint[A]*U+glint[B]*V+glint[C]*W)[mask]
            micro=(np.sin(X[mask]*.28+Y[mask]*.057+i*2.51)*2+
                   np.sin(X[mask]*1.77+Y[mask]*.91)*1.9)
            gain=.68+.36*light
            spec=np.power(np.clip(shine,0,1),7+16*(1-rough))*(.11+.27*metal)
            shade=base[None,:]*gain[:,None]+spec[:,None]*np.array([143,133,115])[None,:]+micro[:,None]
            depth[mask]=Z[mask]
            target=canvas[y0:y1,x0:x1]
            target[mask,:3]=np.clip(shade,0,255).astype(np.uint8)
            target[mask,3]=255
    return Image.fromarray(canvas,"RGBA").resize((width,height),Image.Resampling.LANCZOS)

def make_gallery(meshes,path):
    import numpy as np
    from PIL import Image,ImageDraw,ImageFont,ImageFilter
    w,h=1428,1018
    Y,X=np.ogrid[:h,:w]
    radial=np.maximum(0,1-np.hypot((X-w*.52)/w,(Y-h*.43)/h)*1.58)
    img=np.zeros((h,w,3),dtype=np.uint8)
    for c,base in enumerate((12,16,22)):img[:,:,c]=(base+radial*(11+3*c)).astype(np.uint8)
    gallery=Image.fromarray(img,"RGB").convert("RGBA")
    draw=ImageDraw.Draw(gallery)
    def font(n,weight=""):
        suffix="-Bold" if weight else ""
        try:return ImageFont.truetype("DejaVuSans"+suffix+".ttf",n)
        except OSError:return ImageFont.load_default()
    draw.text((62,42),"B L A D E F O R G E",font=font(42,"b"),fill="#f2e2c6")
    draw.text((66,101),"ORNAMENTAL COLLECTION   /   06 GAME PROPS",font=font(17,"b"),fill="#9ab3bc")
    draw.line((62,137,w-62,137),fill="#59514a",width=2)
    for i,(name,mesh) in enumerate(meshes.items()):
        x=62+(i%2)*660;y=166+(i//2)*258
        _,_,_,_,_,accent,_,_,palette=STYLES[name]
        tone=rgb(palette[accent])
        draw.rounded_rectangle((x,y,x+632,y+229),radius=13,fill="#182129",outline="#37454e",width=1)
        draw.rectangle((x+17,y+29,x+20,y+198),fill=tone)
        thumb=render(mesh,569,148,-1.43+(i%2)*.12)
        shadow=Image.new("RGBA",thumb.size,(0,0,0,0))
        shadow.putalpha(thumb.getchannel("A").filter(ImageFilter.GaussianBlur(8)).point(lambda a:int(a*.56)))
        gallery.alpha_composite(shadow,(x+40,y+22))
        gallery.alpha_composite(thumb,(x+40,y+12))
        draw.text((x+38,y+166),STYLES[name][0],font=font(26,"b"),fill="#f3e5d2")
        draw.text((x+40,y+199),name.replace("ClearingMachete","Clearing Machete").upper(),font=font(12,"b"),fill=tone)
        draw.text((x+565,y+188),f"{i+1:02d}",font=font(23,"b"),fill="#677a83")
    draw.text((63,958),"ORNAMENTAL MESH STUDY  /  OFFLINE GAME-MESH PREVIEW",font=font(12),fill="#85999f")
    path.parent.mkdir(parents=True,exist_ok=True)
    gallery.convert("RGB").save(path,optimize=True)

def verify_output(base,assets):
    seen=set()
    for name,style in STYLES.items():
        old=Mesh((base/(name+".mse")).read_bytes());data=(assets/"Resources"/(name+".mse")).read_bytes()
        m=Mesh(data)
        assert data not in seen and len(m.vertices)>=len(old.vertices)+600
        seen.add(data)
        indices=sorted(v for group in m.parts for v in group)
        assert indices==list(range(len(m.vertices))) and all(len(g)>=3 and len(g)%3==0 for g in m.parts)
        assert abs(max(v[1] for v in old.vertices)-max(v[1] for v in m.vertices))<1e-5
        assert abs(min(v[1] for v in old.vertices)-min(v[1] for v in m.vertices))<1e-5
        assert all(.95<sum(x*x for x in row[3:6])<1.05 for row in m.vertices)
        from PIL import Image
        im=Image.open(assets/"UIAtlases"/"ItemIconAtlas"/("maryBlade"+name+".png")).convert("RGBA")
        assert im.size==(128,128) and im.getchannel("A").getextrema()==(0,255)
    print("Verified six distinct layered mesh exports and six transparent item icons; longitudinal render bounds preserved.")

if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("baseline",type=Path)
    p.add_argument("module",type=Path)
    p.add_argument("--preview",type=Path)
    p.add_argument("--check",action="store_true")
    args=p.parse_args()
    if not args.check:
        meshes={}
        for name in STYLES:
            mesh=upgrade(name,(args.baseline/(name+".mse")).read_bytes())
            meshes[name]=mesh
            f=args.module/"Resources"/(name+".mse")
            f.parent.mkdir(parents=True,exist_ok=True);f.write_bytes(mesh.bytes())
            icon=args.module/"UIAtlases"/"ItemIconAtlas"/("maryBlade"+name+".png")
            icon.parent.mkdir(parents=True,exist_ok=True)
            render(mesh,128,128,-.57,icon=True).save(icon,optimize=True)
            print(name,len(mesh.vertices)//3,"render triangles")
        if args.preview:make_gallery(meshes,args.preview)
    verify_output(args.baseline,args.module)
