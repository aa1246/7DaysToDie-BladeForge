"""Make the in-game custom icon from the original mesh render (Pillow required)."""
from pathlib import Path
from PIL import Image, ImageEnhance
import sys
src, dst = map(Path,sys.argv[1:])
im=Image.open(src).convert('RGBA')
bbox=im.getchannel('A').point(lambda n:255 if n>12 else 0).getbbox()
im=im.crop(bbox)
alpha=im.getchannel('A')
lite=ImageEnhance.Brightness(im.convert('RGB')).enhance(1.13)
lite=ImageEnhance.Contrast(lite).enhance(1.03)
im=lite.convert('RGBA')
im.putalpha(alpha)
im.thumbnail((112,112),Image.Resampling.LANCZOS)
canvas=Image.new('RGBA',(128,128))
canvas.paste(im,((128-im.width)//2,(128-im.height)//2))
canvas.save(dst,optimize=True)
print(dst,canvas.size,canvas.getchannel('A').getbbox())
