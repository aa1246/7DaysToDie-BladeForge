"""Generate the transparent 128px game icon from a rendered preview (Pillow)."""
from pathlib import Path
import sys
from PIL import Image,ImageEnhance
src,dst=(Path(s) for s in sys.argv[1:])
img=Image.open(src).convert('RGBA');img=img.crop(img.getchannel('A').point(lambda n:255 if n>12 else 0).getbbox())
rgb=ImageEnhance.Brightness(img.convert('RGB')).enhance(1.14)
new=rgb.convert('RGBA');new.putalpha(img.getchannel('A'));new.thumbnail((111,111),Image.Resampling.LANCZOS)
canvas=Image.new('RGBA',(128,128));canvas.paste(new,((128-new.width)//2,(128-new.height)//2));canvas.save(dst,optimize=True)
