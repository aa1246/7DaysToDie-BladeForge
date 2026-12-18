"""Prepare the original RGBA artwork master for the in-game atlas, preserving alpha."""
from pathlib import Path
from PIL import Image
import argparse
p=argparse.ArgumentParser(description=__doc__)
p.add_argument('master',type=Path)
p.add_argument('output',type=Path)
a=p.parse_args()
img=Image.open(a.master).convert('RGBA')
mask=img.getchannel('A')
assert mask.getextrema()==(0,255)
box=mask.point(lambda p:255 if p>28 else 0).getbbox()
assert box
img=img.crop(box)
img.thumbnail((116,116),Image.Resampling.LANCZOS)
tex=Image.new('RGBA',(128,128))
tex.paste(img,((128-img.width)//2,(128-img.height)//2))
tex.save(a.output,optimize=True)
