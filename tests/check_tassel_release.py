"""Published previous standalone archives pin every non-runtime payload byte."""
from hashlib import sha256
from pathlib import Path
from zipfile import ZipFile
import sys
old,new=map(Path,sys.argv[1:3])
hashes={
 'client':'040f50cf33ce1e7d06ec7525606c588f8ecbfc79e15f31b650501bcbbd93afb0',
 'server':'fff66e4119d4b9c09a1fa1c09e079a81d7c38f0a35bbd038e51b0c3a108126a5',
}
for side,digest in hashes.items():
 base=old/f'BladeForge-v1.0.5-{side}-PC-V3.5.0.zip'
 assert sha256(base.read_bytes()).hexdigest()==digest
 with ZipFile(base) as a, ZipFile(new/f'BladeForge-v1.0.6-{side}-PC-V3.5.0.zip') as b:
  assert a.testzip() is None and b.testzip() is None
  names={n for n in a.namelist() if n.startswith('BladeForge/')}
  assert names=={n for n in b.namelist() if n.startswith('BladeForge/')}
  assert {n for n in names if a.read(n)!=b.read(n)}=={'BladeForge/BladeForge.dll','BladeForge/ModInfo.xml'}
  assert ('BladeForge/Resources/Tang.mse' in names)==(side=='client')
print('Pinned dual ZIPs verified: knife shapes, texture sources, icons, items, recipes, loot and config are byte-identical.')
