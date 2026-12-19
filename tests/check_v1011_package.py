from pathlib import Path
from sys import argv
from zipfile import ZipFile

prev, dist = map(Path, argv[1:])
for side in ('client', 'server'):
    before = prev / f'BladeForge-v1.0.10-{side}-PC-V3.5.0.zip'
    after = dist / f'BladeForge-v1.0.11-{side}-PC-V3.5.0.zip'
    with ZipFile(before) as old, ZipFile(after) as new:
        assert new.testzip() is None
        assert set(old.namelist()) == set(new.namelist())
        for name in sorted(old.namelist()):
            original, body = old.read(name), new.read(name)
            if name == 'BladeForge/ModInfo.xml':
                assert body == original.replace(b'"1.0.10"', b'"1.0.11"')
            elif name == 'BladeForge/BladeForge.dll':
                assert body != original and 'v1.0.11'.encode('utf-16le') in body
            elif name == 'BladeForge/Config/items.xml':
                assert body.count(b'tags="primary,perkDeepCuts,knife"') == 9
                assert body.count(b'tags="primary,perkDeepCuts,perkFlurryOfAgility"') == 9
                normalized = body.replace(b'tags="primary,perkDeepCuts,knife"', b'tags="primary"')
                normalized = normalized.replace(b'tags="primary,perkDeepCuts,perkFlurryOfAgility"', b'tags="primary"')
                assert normalized == original, 'Only the two query tags should change on the nine blades'
            elif name == 'CHANGELOG.md':
                assert original == body[body.index(b'## v1.0.10 '):]
            else:
                assert original == body, name
print('Verified both archives, unchanged custom art and combat values, recipes, progression and loot.')
