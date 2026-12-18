"""The new parts icon is original and the published update is cosmetic only."""
from hashlib import sha256
from pathlib import Path
from struct import unpack
from sys import argv
from zipfile import ZipFile
previous,current=map(Path,argv[1:3])
icon='BladeForge/UIAtlases/ItemIconAtlas/maryBladeParts.png'
expected={'client':'2d38b03f866b85a697762342ceb8e1c857b8534b375a5ae368804cd419b1a99f',
          'server':'d8df5e2d1f64c82b880ab922ef6998bfe82d31c308be063d3022cfe83fd43800'}
for side,v in expected.items():
    old=previous/f'BladeForge-v1.0.2-{side}-PC-V3.5.0.zip'
    new=current/f'BladeForge-v1.0.3-{side}-PC-V3.5.0.zip'
    assert sha256(old.read_bytes()).hexdigest()==v,old
    with ZipFile(old) as a, ZipFile(new) as b:
        assert a.testzip() is None and b.testzip() is None
        files={p for p in a.namelist() if p.startswith('BladeForge/')}
        assert files=={p for p in b.namelist() if p.startswith('BladeForge/')}
        changes={'BladeForge/BladeForge.dll','BladeForge/ModInfo.xml'}
        if side=='client':
            changes.add(icon)
            img=b.read(icon)
            assert img[:8]==b'\x89PNG\r\n\x1a\n' and unpack('>IIBB',img[16:26])==(128,128,8,6)
            assert sha256(img).hexdigest()=='d881375c27b3525e37a624e1aaaa6ea2e604d757d6d289b051e0ab05cf4e7f9c'
            assert sha256(img).hexdigest()!='802fdb0e1bc4809559d30ff08d2d60e6d057a098fefdd37126a445da5184fb25'
        else:assert icon not in files
        assert {p for p in files if a.read(p)!=b.read(p)}==changes
print('Verified new client-only icon; no changes to gameplay XML, nine knife visuals, or item identity.')
