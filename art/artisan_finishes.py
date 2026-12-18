"""Four ornamental V1.0.2 BladeForge digital game props, from the V1.0.1 render meshes."""
import argparse, math, random, struct
from pathlib import Path
from ornate_collection import Mesh, Projection, STYLES, render, ribbon, rgb
from PIL import Image, ImageDraw, ImageFont

DESIGN={
 'ClearingMachete': ('SURVEYOR', 5, 6, 'b79b6c','464e46'),
 'Bowie': ('BRIAR & WALNUT',5,6,'d1a364','795443'),
 'Kukri': ('HIMALAYAN SUN',5,6,'cf926d','624347'),
 'Tang': ('CLOUD & JADE',5,6,'d1ae72','365b57'),
}

class OutputMesh(Mesh):
    def bytes(self):
        n=len(self.vertices)
        assert 3<=n<=24000 and n%3==0
        chunks=[struct.pack("<4sii",b"MSE1",n,len(self.parts))]
        chunks.extend(struct.pack("<8f",*p) for p in self.vertices)
        for (color,metal,rough),ids in zip(self.mats,self.parts):
            chunks.append(struct.pack("<3Bffi",*color,metal,rough,len(ids)))
            chunks.append(struct.pack(f"<{len(ids)}H",*ids))
        return b"".join(chunks)

def verify_serialized(path, mesh):
    raw=path.read_bytes()
    magic,n,parts=struct.unpack_from("<4sii",raw)
    assert (magic,n,parts)==(b"MSE1",len(mesh.vertices),8)
    i=12+n*32
    for expected in mesh.parts:
        _,_,_,_,_,c=struct.unpack_from("<3Bffi",raw,i)
        i+=15
        ids=struct.unpack_from(f"<{c}H",raw,i)
        assert ids==tuple(expected)
        i+=c*2
    assert i==len(raw)

class Finish(Projection):
    def __init__(self, mesh):
        super().__init__(mesh)
        self.zstep=.0004
    def front(self,x,y,side):
        z=super().front(x,y,side)
        return None if z is None else z+side*self.zstep

def upgrade(name,raw):
    m=OutputMesh(raw)
    count=len(m.vertices)
    bounds=[(min(p[i] for p in m.vertices),max(p[i] for p in m.vertices)) for i in range(3)]
    low, high = bounds[1]
    heel=STYLES[name][1]
    start=heel+(high-heel)*.12
    length=(high-heel)*.68
    f=Finish(m)
    label,gold,bronze,gc,bc=DESIGN[name]
    m.mats[gold]=(rgb(gc),.74,.42)
    m.mats[bronze]=(rgb(bc),.39,.55)
    def blade(seq,part=gold,w=.008,z=.00044):
        f.zstep=z
        ribbon(m,f,[(u,start+length*t) for u,t in seq],part,w)
    def handle(seq,part=gold,w=.009,z=.0005):
        f.zstep=z
        ribbon(m,f,[(u,low+(heel-low)*t) for u,t in seq],part,w)
    def ellipse(fn,u,t,rx,ry,part=gold,n=12,w=.007,z=.00051,phase=0):
        return fn([(u+rx*math.cos(phase+a*math.tau/n),t+ry*math.sin(phase+a*math.tau/n)) for a in range(n+1)],part,w,z)
    # Two fine frame lines and dulled surface scuffs, outside the central ornament.
    for side in [-1,1]:
        blade([(.5+side*(.29+.018*math.sin(i*math.pi/16)),.05+i*.88/16) for i in range(17)],bronze,.009)
    rng=random.Random(name)
    for i in range(25):
        u=rng.uniform(.10,.90); t=rng.uniform(.04,.97)
        if .31<u<.69 or (u<.13 and t>.8): continue
        blade([(u,t),(u+.024,t+.023),(u+.035,t+.04)],2 if i%4 else 1,.0047,.00019)
    if name=='ClearingMachete':
        # Stamped survey marks and layered dark hardware.
        for i in range(8):
            t=.12+i*.099; u=.60 if i%2 else .36
            blade([(u-.07,t),(u+.075,t),(u+.095,t+.021)],gold,.013)
            blade([(u-.046,t+.029),(u+.053,t+.029)],bronze,.012)
        for t in (.31,.65):
            ellipse(handle,.50,t,.139,.081,6,w=.018,n=10)
            ellipse(handle,.50,t,.083,.045,5,w=.012,n=8)
        for t in (.17,.83):
            handle([(.22,t),(.34,t+.04),(.65,t+.04),(.77,t)],5,.019)
    elif name=='Bowie':
        # Leaf sprays in brass; subdued oxide lines around the grip inlays.
        for i in range(6):
            t=.10+i*.14
            for s in [-1,1]:
                blade([(.49,t),(.49+s*.16,t+.065),(.49+s*.108,t+.077),(.49,t)],gold,.009)
                blade([(.49+s*.06,t+.034),(.49+s*.128,t+.064)],bronze,.009)
        for t in (.29,.61):
            ellipse(handle,.5,t,.178,.122,6,w=.023,n=14)
            ellipse(handle,.5,t,.132,.085,5,w=.013,n=14)
            handle([(.45,t-.039),(.55,t+.043)],6,.013)
    elif name=='Kukri':
        # Alternating warm ring medallions and aged copper on a dark handle.
        for i in range(3):
            t=.19+i*.305
            ellipse(blade,.46,t,.122,.039,gold,n=18,w=.010)
            ellipse(blade,.46,t,.071,.023,bronze,n=13,w=.009)
            for a in range(8):
                z=a*math.tau/8
                blade([(.46+.155*math.cos(z),t+.051*math.sin(z)),(.46+.201*math.cos(z),t+.068*math.sin(z))],gold,.009)
        for t in (.19,.43,.68):
            ellipse(handle,.50,t,.143,.063,6,w=.021)
            ellipse(handle,.50,t,.105,.039,5,n=10,w=.013)
    else:
        # Interleaving fine cloud curls and a restrained geometric woven grip.
        for i in range(4):
            t=.17+i*.202
            for side in [-1,1]:
                def curl(a):
                    r=.175*(1-a/9)
                    return (.50+side*(.087+r*math.cos(a*.59)), t+r*.31*math.sin(a*.59))
                blade([curl(a) for a in range(9)],gold,.010)
                blade([(.50,t+.020),(.50+side*.23,t+.025)],bronze,.009)
        for i in range(3):
            t=.24+i*.19
            handle([(.22,t),(.49,t+.087),(.78,t),(.5,t-.085),(.22,t)],5,.019)
            handle([(.37,t),(.49,t+.043),(.62,t),(.49,t-.042),(.37,t)],6,.015)
    # Shallow solid relief, not extra polygons on the original surface: every
    # boss contains three shaded face bands, and its normal is geometric.
    def boss(u,y,ru,ry,rise,metal,patina,facets=12):
        for side in (-1,1):
            f.zstep=.0004
            rings=[]
            for radius,lift in ((1,0),(.86,.38),(.60,.77),(.26,1)):
                ring=[]
                for j in range(facets):
                    theta=math.tau*j/facets
                    p=f.point(u+ru*radius*math.cos(theta),y+ry*radius*math.sin(theta),side)
                    if p is None: return
                    ring.append((p[0],p[1],p[2]+side*lift*rise))
                rings.append(ring)
            for k in range(3):
                for j in range(facets):
                    jj=(j+1)%facets
                    p,q=rings[k][j],rings[k][jj]
                    r,s=rings[k+1][j],rings[k+1][jj]
                    part=patina if k==0 or (k==1 and j%5==0) else metal
                    m.triangle((p,q,s),part,(0,0,side));m.triangle((p,s,r),part,(0,0,side))
            p=f.point(u,y,side)
            if p:
                tip=(p[0],p[1],p[2]+side*rise)
                for j in range(facets):
                    m.triangle((tip,rings[-1][j],rings[-1][(j+1)%facets]),metal,(0,0,side))

    if name=='ClearingMachete':
        # Worn brass fasteners pick out two visible olive grip plates.
        for t in (.24,.38,.52,.66):
            for u in (.31,.69):
                boss(u,low+(heel-low)*t,.065,(heel-low)*.025,.0017,5,7)
        for t in (.16,.38,.60,.82):
            boss(.52,start+length*t,.061,length*.015,.0011,6,2)
    elif name=='Bowie':
        # Decorative pins have their own worn bevel and burnished centres.
        for t in (.20,.34,.50,.64,.75):
            boss(.49,low+(heel-low)*t,.076,(heel-low)*.030,.0017,5,6)
        for i in range(7):
            boss(.36 if i%2 else .62,start+length*(.12+.115*i),.032,length*.011,.0010,5,6)
    elif name=='Kukri':
        for t in (.19,.43,.68):
            for u in (.36,.63):
                boss(u,low+(heel-low)*t,.058,(heel-low)*.033,.0016,5,6)
        for t in (.19,.495,.80):
            boss(.46,start+length*t,.050,length*.015,.0012,5,6,16)
    else:
        for t in (.19,.31,.43,.55,.67,.79):
            boss(.48,low+(heel-low)*t,.057,(heel-low)*.024,.0015,5,6)
        for t in (.17,.372,.574,.776):
            boss(.52,start+length*t,.037,length*.011,.0012,5,6)
    assert 9000 <= len(m.vertices) <= 24000, (name,count,len(m.vertices))
    for i,(lo,hi) in enumerate(bounds):
        eps=.004 if i==2 else 1e-6
        assert lo-eps<=min(p[i] for p in m.vertices)<=lo+eps and hi-eps<=max(p[i] for p in m.vertices)<=hi+eps
    assert all(math.isfinite(v) for vtx in m.vertices for v in vtx)
    assert all(.997<sum(d*d for d in p[3:6])<1.003 for p in m.vertices)
    assert sorted(j for group in m.parts for j in group)==list(range(len(m.vertices))) and all(len(g)%3==0 for g in m.parts)
    assert all(math.isfinite(v) and 0<=v<=1 for _,a,b in m.mats for v in (a,b))
    assert all(a!=b and b!=c and c!=a for _,(a,b,c) in m.triangles())
    return m

def main():
    a=argparse.ArgumentParser(description=__doc__)
    a.add_argument('baseline',type=Path, help='v1.0.1 BladeForge/Resources')
    a.add_argument('output',type=Path, help='staging directory')
    a=a.parse_args()
    R=a.output/'BladeForge/Resources'; I=a.output/'BladeForge/UIAtlases/ItemIconAtlas'
    R.mkdir(parents=True,exist_ok=True); I.mkdir(parents=True,exist_ok=True)
    out=Image.new('RGBA',(1120,907),'#161c23'); d=ImageDraw.Draw(out)
    font=lambda size:ImageFont.truetype('DejaVuSans.ttf',size)
    d.text((32,24),'BLADE FORGE   /   THE ARTISAN FINISHES',font=font(28),fill='#eadac4')
    d.text((34,61),'04 CUSTOM GAME MESHES  ·  OFFLINE ART PREVIEW',font=font(14),fill='#90a8ac')
    for i,name in enumerate(DESIGN):
        raw=(a.baseline/(name+'.mse')).read_bytes()
        m=upgrade(name,raw); (R/(name+'.mse')).write_bytes(m.bytes())
        verify_serialized(R/(name+'.mse'),m)
        icon=render(m,128,128,-.60,icon=True)
        assert icon.size==(128,128) and icon.getchannel('A').getextrema()==(0,255)
        icon.save(I/('maryBlade'+name+'.png'),optimize=True)
        x=25+(i%2)*545;y=98+(i//2)*395
        d.rounded_rectangle((x,y,x+525,y+375),radius=14,fill='#212c35',outline='#3c4850')
        out.alpha_composite(render(m,483,300,-1.41),dest=(x+22,y+12))
        d.text((x+20,y+312),DESIGN[name][0],font=font(23),fill='#eadac4')
        d.text((x+20,y+340),name, font=font(15), fill='#a6b7b9')
        d.text((x+472,y+329),f'{i+1:02}',font=font(19),fill='#a4937f')
        print(f'{name}: {len(Mesh(raw).vertices)//3} -> {len(m.vertices)//3} render triangles; 8 material slots; bounds retained')
    out.convert('RGB').save(a.output/'preview.jpg',quality=93)
    out.resize((756,612),Image.Resampling.LANCZOS).convert('RGB').save(a.output/'preview-small.jpg',quality=89)

if __name__=='__main__': main()
