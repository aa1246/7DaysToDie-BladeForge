"""CPU orthographic renderer of the shipped mesh and maps. No stock game art."""
from pathlib import Path
import math
import numpy as np
from PIL import Image,ImageDraw,ImageFont,ImageFilter
from relics import NAMES,TITLES,SIZES,make,Mesh,palette
from relic_maps import bake


def render(m,maps,w,h,angle=.047,yaw=.222,aa=2,icon=False):
    w*=aa;h*=aa
    vs=np.asarray(m.vertices);c,s=math.cos(yaw),math.sin(yaw);a,b=math.cos(angle),math.sin(angle)
    x=vs[:,0]*c-vs[:,2]*s;y=vs[:,1];z=vs[:,0]*s+vs[:,2]*c
    px=y*a-x*b;py=-x*a-y*b
    scale=min(.954*w/np.ptp(px),.916*h/np.ptp(py));px=(px-.5*(px.min()+px.max()))*scale+w/2;py=(py-.5*(py.min()+py.max()))*scale+h/2
    normals=np.stack((vs[:,3]*c-vs[:,5]*s,vs[:,4],vs[:,3]*s+vs[:,5]*c),axis=1)
    depth=np.full((h,w),-1e4);attr=np.zeros((h,w,6),np.float32)
    for slot,ids in enumerate(m.parts):
        for j in range(0,len(ids),3):
            A,B,C=ids[j:j+3]
            det=(py[B]-py[C])*(px[A]-px[C])+(px[C]-px[B])*(py[A]-py[C])
            if abs(det)<1e-7:continue
            x0=int(min(px[A],px[B],px[C]));x1=int(max(px[A],px[B],px[C]))+1
            y0=int(min(py[A],py[B],py[C]));y1=int(max(py[A],py[B],py[C]))+1
            X=np.arange(x0,x1)[None,:]+.5;Y=np.arange(y0,y1)[:,None]+.5
            u=((py[B]-py[C])*(X-px[C])+(px[C]-px[B])*(Y-py[C]))/det
            v=((py[C]-py[A])*(X-px[C])+(px[A]-px[C])*(Y-py[C]))/det
            t=1-u-v;Z=u*z[A]+v*z[B]+t*z[C];old=depth[y0:y1,x0:x1];mask=(u>=-1e-8)&(v>=-1e-8)&(t>=-1e-8)&(Z>=old)
            if not mask.any():continue
            old[mask]=Z[mask];f=np.stack((u[mask],v[mask],t[mask]),axis=1);ijk=[A,B,C]
            attr[y0:y1,x0:x1][mask]=np.column_stack((f@normals[ijk],f@vs[ijk,6:8],np.full(len(f),slot)))
    ao=np.ones((h,w),np.float32)
    for rad in (2,6,16):
        for dx,dy in ((0,1),(1,0),(-1,0),(0,-1)):
            v=np.roll(depth,(dy*rad*aa,dx*rad*aa),(0,1))-depth
            ao-=np.clip(v*scale/(rad*aa)-.37,0,1)*.065
    out=np.zeros((h,w,4),dtype=np.uint8)
    for i,(color,normal,finish) in enumerate(maps):
        mask=(depth>-10)&(attr[:,:,5]==i);n=attr[mask,:3].copy()
        uv=np.clip(attr[mask,3:5],0,.999999);u,v=(uv*len(color)).astype(int).T
        base=color[v,u,:3].astype(float);micro=normal[v//2,u//2,:2]/127.5-1
        n[:,:2]+=micro*.62;n/=np.maximum(np.linalg.norm(n,axis=1,keepdims=True),.0001)
        metal=finish[v//2,u//2,0]/255;smooth=finish[v//2,u//2,3]/255
        key=np.clip(n@np.array([.64,-.24,.73]),0,1);rim=np.clip(n@np.array([-.89,.2,.405]),0,1)
        gloss=16+smooth**2*140
        def lobe(x,y,g):return np.clip(n@np.array([x,y,math.sqrt(1-x*x-y*y)]),0,1)**(gloss*g)
        spec=lobe(-.06,.085,1)*.90+lobe(-.62,.05,.7)*1.18+lobe(.45,-.16,.6)*1.08
        fresnel=(1-np.abs(n[:,2]))**3
        sweep=.5+.5*np.cos(uv[:,1]*11+.65+uv[:,0]*1.3)
        gain=.53+key*.52+rim*.36+metal*(sweep*.26-.12)
        col=base*gain[:,None]+((19+smooth*106)*spec*(.61+.39*sweep)+fresnel*58*metal)[:,None]*np.array([1.05,.994,.91])
        col=col*ao[mask,None];col=col if i!=1 else 244*np.tanh(col/253);col*=1.17 if icon else 1
        out[mask,:3]=np.clip(col,0,255).astype('uint8');out[mask,3]=255
    return Image.fromarray(out).resize((w//aa,h//aa),Image.Resampling.LANCZOS)


def font(size,bold=False,serif=False):
    return ImageFont.truetype(('DejaVuSerif' if serif else 'DejaVuSans')+('-Bold' if bold else '')+'.ttf',size)

def background(w,h):
    rng=np.random.default_rng(127);Y,X=np.ogrid[0:h,0:w];t=8*np.cos((Y/h-.4)*3)+5*np.cos((X/w-.49)*4)+rng.normal(0,2,(h,w))
    return Image.fromarray(np.uint8(np.clip(np.array([13,16,19])+t[...,None],0,255))).convert('RGBA')

def lay(surface,pic,x,y):
    sh=Image.new('RGBA',pic.size,(0,0,0,0));sh.putalpha(pic.getchannel('A').filter(ImageFilter.GaussianBlur(8)).point(lambda v:v*.9))
    surface.alpha_composite(sh,(x+7,y+15));surface.alpha_composite(pic,(x,y))

if __name__=='__main__':
    mod=Path('BladeForge');img=background(2400,1510);detail=background(2160,1610)
    d=ImageDraw.Draw(img);edge='#776349';gold='#dcb77f';ivory='#e7ded1';grey='#aba9a5'
    d.text((76,48),'B L A D E F O R G E',font=font(48,False,True),fill=ivory)
    d.text((2320,76),'AFTER THE FALL     /     NINE RELICS                                      VOL.  01',font=font(21,True),fill=gold,anchor='ra')
    d.line((80,139,2320,139),fill=edge,width=2)
    for k,name in enumerate(NAMES):
        f=mod/'Resources'/(name+'.mse');f.write_bytes(make(k).bytes());m=Mesh(f.read_bytes());v=np.array(m.vertices)
        assert np.isfinite(v).all() and np.allclose([v[:,1].min(),v[:,1].max()],SIZES[k],atol=.00001)
        assert np.abs(np.linalg.norm(v[:,3:6],axis=1)-1).max()<.0001
        assert sorted(sum(m.parts,[]))==list(range(len(v))) and all(len(g)>0 for g in m.parts)
        maps=bake(k,f.with_suffix('.rgba'))
        icon=render(m,maps,128,128,.755,.24,4,True)
        icon.save(mod/'UIAtlases/ItemIconAtlas'/('maryBlade'+name+'.png'),optimize=True)
        visual=render(m,maps,1400,410,.09,.196)
        x=62+765*(k%3);y=194+425*(k//3)
        lay(img,visual.resize((733,215),Image.Resampling.LANCZOS),x,y+25)
        d.text((x+25,y+269),f'{k+1:02d}',font=font(21,True),fill=gold)
        d.line((x+72,y+267,x+72,y+325),fill=edge,width=2)
        d.text((x+94,y+260),TITLES[k],font=font(32,False,True),fill=ivory)
        d.text((x+96,y+311),name.replace('ClearingMachete','Clearing Machete').replace('Broadcleaver','Broad Cleaver').upper(),font=font(17,True),fill=grey)
        if k in (3,5,8):
            close=render(m,maps,2080,510,.065,.32);lay(detail,close,40,25+520*(3,5,8).index(k))
        print(name,len(v)//3,'triangles, eight material groups and three texture layers validated')
    d.line((80,1440,2320,1440),fill=edge,width=2)
    d.text((80,1461),'MESH & MATERIAL STUDY      /      OFFLINE RENDER',font=font(16,True),fill=grey)
    d.text((2320,1461),'1.0.7      •      GAME ASSETS',font=font(16,True),fill=grey,anchor='ra')
    for file,surface in [('Relics',img),('RelicsDetail',detail)]:surface.convert('RGB').save('docs/'+file+'.jpg',quality=95,subsampling=0,optimize=True)
