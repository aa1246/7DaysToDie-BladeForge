"""Prepare raw game maps for the offline Blender preview, preserving Unity row order."""
from pathlib import Path
import sys
from PIL import Image
for f in Path(sys.argv[1]).glob('*.rgba'):
    size=256 if f.name.endswith('albedo.rgba') else 128
    a=Image.frombytes('RGBA',(size,size),f.read_bytes()).transpose(Image.Transpose.FLIP_TOP_BOTTOM)
    if f.name.endswith('finish.rgba'):
        a.getchannel('R').save(f.with_suffix('.metal.png'))
        a.getchannel('A').point(lambda i:255-i).save(f.with_suffix('.rough.png'))
    else:a.save(f.with_suffix('.png'))
