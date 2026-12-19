from hashlib import sha256
from pathlib import Path
from zipfile import ZipFile
import sys

# 1.0.8 changes the runtime and module version. All artwork and gameplay XML
# must still match the verified 1.0.7 release, byte for byte.
base,new=map(Path,sys.argv[1:3])
old={'client':'bfacb400828dd5fe0bfa251f08446a051c2722a73eb8e088f69f73269b2e5b52','server':'793e62b4a9af78707a3e6a79372f0bde516a4088c49af014383620b28e6ce678'}
for side,digest in old.items():
    prev=base/f'BladeForge-v1.0.7-{side}-PC-V3.5.0.zip'
    assert sha256(prev.read_bytes()).hexdigest()==digest
    with ZipFile(prev) as a, ZipFile(new/f'BladeForge-v1.0.8-{side}-PC-V3.5.0.zip') as b:
        assert a.testzip() is None and b.testzip() is None
        assert len(b.namelist())==len(set(b.namelist())) and set(a.namelist())==set(b.namelist())
        changed={p for p in a.namelist() if a.read(p)!=b.read(p)}
        assert changed=={'README.md','CHANGELOG.md','BladeForge/ModInfo.xml','BladeForge/BladeForge.dll'},changed
        assert b.read('BladeForge/ModInfo.xml')==a.read('BladeForge/ModInfo.xml').replace(b'"1.0.7"',b'"1.0.8"')
print('Both archives preserved all 1.0.7 artwork, recipes and gameplay XML.')
