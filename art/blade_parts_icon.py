"""Reproducible transparent inventory sprite for BladeForge's shared in-game blade fittings."""
import math
from pathlib import Path
from PIL import Image, ImageDraw, ImageFilter

S=4
W=128
def xy(p):
 return tuple(round(v*S) for v in p)
def poly(draw,points,*args,**kw):
 draw.polygon([xy(p) for p in points],*args,**kw)
def line(draw,points,color,w):
 draw.line([xy(p) for p in points],fill=color,width=round(w*S),joint="curve")

def surface(points, colors, glint=.0):
 mask=Image.new("L",(W*S,W*S));poly(ImageDraw.Draw(mask),points,255)
 body=Image.new("RGBA",mask.size)
 px=body.load(); m=mask.load()
 for y in range(W*S):
  for x in range(W*S):
   if not m[x,y]:continue
   t=(.48*x+.91*y)/(W*S);t=max(0,min(1,t))
   n=(math.sin(x*.88+y*.43)+math.sin(x*.14-y*.72)*.51)*1.4
   n+=math.sin((x+y*2.1)*.11)*glint
   px[x,y]=tuple(int(max(0,min(255,colors[0][k]*(1-t)+colors[1][k]*t+n))) for k in range(3))+(255,)
 return body

def fitting(im):
 # Two chunky juxtaposed ornaments; no technical inscriptions or real components.
 outer=[(16,52),(37,29),(63,17),(88,19),(109,29),(111,42),(86,59),(60,68),(30,74),(15,67)]
 face=[(17,48),(38,26),(62,15),(87,17),(107,27),(107,37),(85,52),(58,61),(28,67),(16,60)]
 inset=[(24,48),(43,31),(65,22),(87,24),(101,29),(99,35),(83,46),(57,54),(32,61),(26,57)]
 d=ImageDraw.Draw(im)
 poly(d,outer,"#27313c");poly(d,[(28,67),(58,61),(85,52),(107,37),(111,42),(86,59),(60,68),(30,74)],"#435563")
 im.alpha_composite(surface(face,((210,221,215),(67,100,115)),6))
 d=ImageDraw.Draw(im)
 line(d,[(18,47),(38,26),(62,15),(87,17),(106,26)],"#bfdfdd",1.6)
 line(d,[(30,65),(57,60),(86,50),(106,37)],"#7fa7ad",1.1)
 poly(d,inset,"#36535d")
 small=[(30,47),(47,33),(64,27),(84,28),(93,31),(79,40),(54,48),(36,55)]
 im.alpha_composite(surface(small,((124,174,171),(50,88,100)),4))
 d=ImageDraw.Draw(im)
 line(d,[(35,51),(54,40),(69,30),(83,29)],"#d1ae72",1.25)
 line(d,[(40,48),(51,45),(63,39),(73,34),(86,32)],"#b68f56",.9)
 for cx,cy in ((28,55),(92,32)):
  draw_pin(im,cx,cy,3.5)
 
def draw_pin(im,x,y,r):
 d=ImageDraw.Draw(im)
 d.ellipse(xy((x-r-1,y-r,x+r+1,y+r+1)),fill="#252b2c")
 d.ellipse(xy((x-r,y-r-.6,x+r,y+r-.1)),fill="#ba8c59")
 d.ellipse(xy((x-r*.62,y-r*.74,x+r*.56,y+r*.48)),fill="#e3c384")
 d.ellipse(xy((x-r*.26,y-r*.29,x+r*.36,y+r*.24)),fill="#705539")
 line(d,[(x-r*.68,y-r*.2),(x-r*.45,y-r*.62)],"#f4dfaa",.75)

def collar(im):
 p=[(54,77),(66,62),(90,55),(108,57),(118,69),(114,84),(98,100),(68,105),(53,93)]
 q=[(53,77),(65,63),(89,55),(106,57),(115,67),(111,80),(95,94),(68,100),(54,90)]
 d=ImageDraw.Draw(im);poly(d,p,"#28363d")
 im.alpha_composite(surface(q,((173,195,188),(67,109,115)),5))
 d=ImageDraw.Draw(im)
 line(d,[(54,77),(65,63),(89,55),(106,57),(115,67)],"#d1d9c7",1.45)
 line(d,[(55,90),(68,100),(95,94),(111,80)],"#719ba6",1.2)
 # Broad dark cutout provides the recognizable ring silhouette at icon scale.
 rim=[(66,77),(76,68),(91,64),(106,67),(107,73),(96,85),(79,91),(68,88)]
 hole=[(69,78),(78,71),(91,67),(104,69),(103,73),(94,81),(80,86),(71,85)]
 poly(d,rim,"#caa477")
 poly(d,hole,(0,0,0,0))
 line(d,[(69,78),(78,71),(91,67),(104,69)],"#58432e",1.15)
 for x,y in ((61,81),(101,87)):
  draw_pin(im,x,y,2.4)

def loose(im):
 d=ImageDraw.Draw(im)
 poly(d,[(15,99),(34,83),(42,84),(47,93),(45,99),(27,114),(19,111)],"#303b43")
 im.alpha_composite(surface([(15,97),(34,83),(41,83),(45,90),(43,96),(25,111),(18,107)],((184,193,181),(88,111,119)),4))
 d=ImageDraw.Draw(im)
 line(d,[(16,97),(34,83),(41,83)],"#d3e2d5",1.2)
 line(d,[(25,109),(43,95),(44,90)],"#7b9aa7",1.2)
 line(d,[(20,102),(36,90)],"#9d885f",1.4)
 draw_pin(im,36,92,2.2)
 draw_pin(im,51,114,5)

if __name__=="__main__":
 root=Path(__file__).resolve().parent
 im=Image.new("RGBA",(W*S,W*S))
 fitting(im);collar(im);loose(im)
 alpha=im.getchannel("A")
 shadow=Image.new("RGBA",im.size,(11,19,27,0))
 shifted=Image.new("L",im.size);shifted.paste(alpha,(1*S,2*S))
 shadow.putalpha(shifted.filter(ImageFilter.GaussianBlur(1.1*S)).point(lambda x:round(x*.44)))
 shadow.alpha_composite(im)
 result=shadow.resize((W,W),Image.Resampling.LANCZOS)
 result.save(root/"maryBladeParts.png",optimize=True)
 small=result.resize((40,40),Image.Resampling.LANCZOS)
 small.save(root/"parts-preview-40px.png")
 assert result.size==(128,128) and result.mode=="RGBA"
 assert result.getchannel("A").getextrema()==(0,255)
 assert result.getchannel("A").getpixel((0,0))==0 and result.getchannel("A").getpixel((127,127))==0
 values=list(small.getchannel("A").getdata())
 assert 250<sum(a>128 for a in values)<1000
 assert small.getchannel("A").getbbox()[2]-small.getchannel("A").getbbox()[0]>=32
 print("Transparent 128×128 RGBA game icon; 40px opaque silhouette count:",sum(a>128 for a in values))

