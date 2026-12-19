"""Seeded material baker. Pixel rows begin at V=0, matching Unity's SetPixelData."""
from math import sin,cos,pi,tau
import numpy as np
from PIL import Image,ImageDraw
from relics import palette,NAMES
from pathlib import Path


def engraving(k):
    # Lay out the inlay in the blade's long direction, then unroll to its UVs.
    w,h=1536,(313,230,334,314,334,180,299,243,406)[k]
    img=Image.new('L',(w,h));p=ImageDraw.Draw(img)
    def line(pts,width=4,ink=255):p.line(pts,fill=ink,width=width,joint='curve')
    def disc(x,y,r,ink=255):p.ellipse((x-r,y-r,x+r,y+r),fill=ink)
    def star(x,y,r,n,phase=0,ink=255):
        p.polygon([(x+r*(1 if i%2==0 else .42)*cos(phase+pi*i/n),y+r*(1 if i%2==0 else .42)*sin(phase+pi*i/n)) for i in range(2*n)],fill=ink)
    def leaf(x,y,r,a):
        def pt(i,j):return (x+r*(i*cos(a)-j*sin(a)),y+r*(i*sin(a)+j*cos(a)))
        p.polygon([pt(0,0),pt(.35,.18),pt(.74,.12),pt(1,0),pt(.68,-.18),pt(.36,-.2)],255)
        line([pt(.25,0),pt(.7,0)],2,0)
    y=h*.497; cx=210;rt=min(49,h*.16)
    for x in (67,84,99):line([(x,h*.15),(x+14,h*.28),(x+14,h*.64),(x,h*.72)],3)
    for yy,wt,end in ((.136,2,1270),(.18,4,1230),(.261,5,1395),(.283,2,1340),(.655,2,1210)):
        line([(105,yy*h),(end-85,yy*h),(end,(yy-.042)*h)],wt)
    for i in range(19):
        x=129+i*56
        if k in (0,2,7,8):p.polygon([(x,h*.215),(x+8,h*.194),(x+25,h*.215),(x+8,h*.234)],196)
        elif k in (1,5):p.arc((x,h*.13,x+60,h*.235),0,180,250,3)
        else:disc(x,h*.212,3)
    disc(cx,y,rt+5);disc(cx,y,rt,0)
    if k in (2,4,7):
        for j in range((12,18,8)[(2,4,7).index(k)]):
            a=tau*j/(12,18,8)[(2,4,7).index(k)];line([(cx+rt*.62*cos(a),y+rt*.62*sin(a)),(cx+rt*.87*cos(a+.15),y+rt*.87*sin(a+.15))],5)
        disc(cx,y,rt*.52);disc(cx,y,rt*.35,0);star(cx,y,rt*.29,6)
    elif k==6:
        disc(cx,y,rt*.82);disc(cx+rt*.24,y-rt*.20,rt*.64,0);star(cx+rt*.33,y-rt*.25,11,4)
    elif k==0:
        # Heraldic raven.
        p.polygon([(169,y-15),(194,y-27),(208,y-24),(219,y-10),(237,y-12),(225,y+13),(199,y+28),(205,y+7),(191,y-10)],255);disc(199,y-17,4,0)
    elif k==8:
        line([(cx,y-rt*.82),(cx,y+rt*.84)],9);line([(cx-rt*.57,y-6),(cx+rt*.57,y-6)],8);star(cx,y-6,16,4,pi/4)
    else:
        for j in range(5 if k==1 else 8):
            a=tau*j/(5 if k==1 else 8);disc(cx+rt*.51*cos(a),y+rt*.51*sin(a),rt*.31)
        disc(cx,y,rt*.39,0);star(cx,y,rt*.33,6)
    for sign in (-1,1):
        points=[]
        for x in range(276,1295,3):
            t=(x-276)/1019; amp=(1-t)**.56
            wave=sin(t*tau*(2+k%3)+k*.35)
            yy=y+sign*amp*h*(.075+.048*wave)
            if k in (2,7,8):yy=y+sign*amp*h*(.05+.065*abs(((x-276)%152)/76-1))
            points.append((x,yy))
        line(points,4 if k not in (2,7) else 6)
        if k in (0,3,4,8):
            for j,(x,yy) in enumerate(points[8:-24:23]):
                leaf(x,yy,54-j*1.9,sign*(-.48 if j%2==0 else .32))
        elif k in (1,5,6):
            for j,(x,yy) in enumerate(points[17:-42:53]):
                rr=13-j*1.35
                line([(x+rr*(1-t/11)*cos(t),yy+sign*rr*(1-t/11)*sin(t)) for t in np.arange(0,9,.2)],3)
    if k in (2,7):
        for j in range(11):
            x=322+j*71;line([(x,y+9),(x+20,y-10)],10 if j%3 else 5)
    if k in (1,5,6):
        for j in range(6):star(353+140*j,y,13-j,4,.1*j)
    if k==8:
        for j in range(5):star(365+j*155,y,17-j,4)
    return np.array(img.resize((512,512),Image.Resampling.LANCZOS),float)[::-1,:].T/255


def materials(k,i):
    size=512 if i==0 else 256
    rng=np.random.default_rng(107000+k*100+i)
    v,u=np.mgrid[:size,:size]/size
    def noise(a,b=None):
        im=Image.fromarray(rng.standard_normal((b or a,a),dtype=np.float32))
        return np.array(im.resize((size,size),Image.Resampling.BICUBIC))
    sat=lambda x:np.clip(x,0,1)
    def mix(rgb,paint,q):return rgb+(np.array(paint)-rgb)*sat(q)[...,None]
    pat=palette(k);grain=noise(size);mottle=noise(13,29);detail=noise(51,139);stain=noise(5,11)
    grit=grain*.22+detail*.32+mottle*.48+stain*.42
    pits=sat((detail*.5+grain*.54+mottle*.34-1.04)*1.4)
    hair=noise(7,size);polish=noise(size,16)
    metal=np.full_like(u,(.74,.95,.73,.07,.10,.74,.85,.41)[i]);smooth=np.full_like(u,(.52,.81,.39,.22,.32,.45,.67,.88)[i]); relief=grit*.10
    rgb=np.array(pat[i])*(1+.097*grit[...,None])
    if i in (0,1,2):
        # Laminated-steel tide lines and cross-grinding marks.
        phase=u*181+stain*1.35+np.sin(v*21+u*3+k)*3+np.sin(v*5+u*22)*1.36+detail*.12
        folds=np.sin(phase)+.64*np.cos(phase*.49)+.21*np.sin(phase*2.1)
        if i==0:
            grind=sat((.315-u)*11)*.72+.36*sat((u-.88)*16)
            channel=sat((u-.675)*51)*sat((.796-u)*51)
            rgb=mix(rgb,pat[1],grind);rgb=mix(rgb,pat[2],channel*.86)
            rgb+=(folds*7.5+hair*2+polish*3-grit*4+grain*2)[...,None]
            heat=sat((.22-v+stain*.028)*4.1)
            rgb=mix(rgb,(37,30,40),heat*.71)
            gold=engraving(k);cut=np.maximum.reduce([np.roll(gold,j,axis=a) for a in (0,1) for j in (-2,2)])
            rgb*=1-.52*cut[...,None];rgb=mix(rgb,np.minimum(251,np.array(pat[6])*1.14+13),gold*(1-.25*pits))
            relief+=.055*folds-.29*cut+.41*gold
            smooth+=gold*.24+grind*.11-channel*.17;metal+=gold*.16
            rust=sat((mottle*.49+stain*.32+detail*.28+grain*.11-.66)*2)*sat((u-.62)*1.9+(.17-v)*2.6+.29)
            rgb=mix(rgb,(133,56,29),rust*.73);metal*=1-rust*.76;smooth*=1-rust*.69;relief-=rust*.24
        elif i==1:
            rgb*=np.clip(1.23-u*2.05,.64,1.14)[...,None];rgb+=(hair*8+polish*4+5*folds)[...,None]
            rgb=mix(rgb,(248,246,236),sat((.038-u)*35)*.68);relief+=hair*.094
        else:rgb+=(folds*4+polish*4)[...,None]
        # Isolated abrasion, dried oxide flecks and a few fine scratches. No glow.
        marks=Image.new('L',(size,size));p=ImageDraw.Draw(marks)
        for j in range((166,58,37)[i]):
            a,b=rng.uniform(0,size,2);dx,dy=rng.normal(0,(36,4) if j%4 else (8,13))
            p.line((a,b,a+dx,b+dy),fill=int(rng.uniform(25,169)))
        scars=np.array(marks)/255
        rgb=mix(rgb,(208,208,196),scars*.76);relief-=scars*.36
        oxide=sat((grit+detail*.19-1.12)*2)*(.52+.28*np.sin(v*17))
        rgb=mix(rgb,(77,29,19),oxide*(.77 if i!=1 else .36))
        # Oxide blooms follow the blade heel and spine. Scattered old impact stains stay matte.
        stress=(1.14 if k in (0,2,4,7,8) else .68)
        dirt=sat((.54*mottle+.33*detail+.19*grain+.28*stain+.32*np.cos(u*18+v*4)-.52)*1.9)*stress
        grime=dirt*(.34+.46*sat(1.4-v*5)+.37*sat((u-.8)*4))
        rgb=mix(rgb,(106,43,21),grime);smooth*=1-.57*sat(grime);metal*=1-.48*sat(grime)
        if i==1:
            edge=sat((u-.012)*10);rgb*=.89
            flecks=sat((.26*grain+.53*detail+.32*stain+.43*mottle-.64)*2.7)*edge*stress
            rgb=mix(rgb,(73,29,20),flecks*.93);smooth*=1-.74*sat(flecks);relief-=flecks*.22
        if i==0 and k in (2,7,8):
            paint=sat((v-.038)*240)*sat((.33-v)*85)*sat((u-.82)*90)*sat((.919-u)*106)
            stripes=paint*sat(np.sin(v*207+u*12)*12+.5)*sat(.83+detail*.46+grain*.5)
            rgb=mix(rgb,(231,145,38) if k!=8 else (186,46,25),stripes);smooth*=1-.51*stripes
    elif i==3:
        if k in (0,3,8):
            wood=np.sin(u*148+grit*.84+np.cos(v*13+u*3)*1.2+stain*1.4)
            rgb*=(1+wood*.14+.08*polish+.12*stain)[...,None];relief+=wood*.13
            edge=sat((abs((u+.25)% .5-.25)-.18)*27)
            rgb=mix(rgb,pat[2],edge*.8)
        else:
            braid=np.cos((u*5+v*13)*tau)*np.cos((u*5-v*13)*tau)
            relief+=.13*braid+.07*grain
            rgb*=(1+.25*braid+.10*detail)[...,None]
            rgb=mix(rgb,pat[6],.58*sat((braid-.8)*6))
    elif i==4:
        w=np.cos(u*tau*70)+np.sin(v*tau*74);rgb*=(1+.11*w+.14*stain)[...,None];relief+=w*.19
        rgb=mix(rgb,pat[6],sat((np.cos(u*tau*4)-.89)*10)*.58)
        rgb=mix(rgb,(175,147,99),sat((mottle*.44+grain*.37+detail*.51-.72)*1.3)*.55)
    elif i in (5,6):
        trim=np.sin(u*tau*16+np.sin(v*tau*3)*1.5)
        relief+=.055*trim+.043*polish
        rgb+=(trim*5+polish*4+grain*4)[...,None]
        tarnish=sat((grit-.38)*1.9)
        rgb=mix(rgb,(29,65,61) if k in (4,5,6) else (68,35,21),tarnish*(.51 if i==6 else .36))
        smooth-=tarnish*.2
    else:
        facet=np.cos(12*np.arctan2(v-.5,u-.5))*.2
        rgb*=(.96+facet+.25*stain+.18*np.sin(v*26+grit))[...,None];relief*=.34
    rgb*=1-pits[...,None]*(.40 if i not in (1,7) else .17)
    relief-=pits*.24;smooth+=.044*grit-.16*pits
    def half(a):return a.reshape(size//2,2,size//2,2).mean(axis=(1,3))
    dv,du=np.gradient(half(relief));nx=-du*1.26;ny=-dv*1.26;nz=np.ones_like(nx)
    normals=np.dstack((nx,ny,nz));normals/=np.linalg.norm(normals,axis=2,keepdims=True)
    def enc(c,alpha):return np.clip(np.dstack((c,alpha)),0,255).astype(np.uint8)
    return enc(rgb,np.full_like(u,255)),enc((normals+1)*127.5,nz*255),enc(np.dstack((half(metal)*255,nz*0,nz*0)),half(smooth)*255)


def bake(k,path):
    maps=[materials(k,i) for i in range(8)]
    raw=b''.join(a.tobytes() for group in maps for a in group)
    assert len(raw)==4325376 and all(np.isfinite(a).all() for group in maps for a in group)
    path.write_bytes(raw);return maps

if __name__=='__main__':
    for k,name in enumerate(NAMES):bake(k,Path('BladeForge/Resources')/(name+'.rgba'))
