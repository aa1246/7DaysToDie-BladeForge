"""Compare the two 1.0.9 installers to their published 1.0.8 counterparts."""
import csv
from hashlib import sha256
from io import StringIO
from pathlib import Path
import sys
from zipfile import ZipFile


PREVIOUS = {
    'client': '00c652f69bbac31293fa020c6758f7d0b8244a5b08229275fdcdf3ef0b5dc679',
    'server': '65152f1beec153ba0cb437dbdab756a1539b06ad7a106bf8ec33e413f862371b',
}
LOCALIZATION = 'BladeForge/Config/Localization.csv'


def descriptions(data):
    rows = list(csv.reader(StringIO(data.decode('utf-8-sig'))))
    assert rows[0] == ['Key', 'english', 'schinese', 'tchinese']
    result = {key: text for key, *text in rows[1:]}
    assert len(result) == len(rows) - 1 and all(len(row) == 3 for row in result.values())
    return result


def check_descriptions(before, after):
    old, new = descriptions(before), descriptions(after)
    assert old.keys() == new.keys()
    status = 'maryBladeRetreatStatusDesc'
    expected = {status}
    for vol, numbers in [('04', ('30%', '20%')), ('06', ('40%', '12%', '30', '3 ')),
                         ('07', ('2.5', '2 ', '50%'))]:
        keys = (f'maryBladeButcherRead{vol}Desc', f'perkMaryBladeButcher{vol}Desc',
                f'perkMaryBladeButcher{vol}LongDesc')
        expected.update(keys)
        first = new[keys[0]]
        assert all(new[k] == first for k in keys), vol
        for text in first:
            assert all(n in text for n in numbers), text
    assert all('12%' in text and '+30' in text for text in new[status])
    assert {k for k in new if new[k] != old[k]} == expected


def compare(previous, current, side):
    replacements = {
        'BladeForge/ModInfo.xml': ('"1.0.8"', '"1.0.9"'),
        'BladeForge/Config/buffs.xml': ('value="10" tags="attStrength"', 'value="30" tags="attStrength"'),
        'BladeForge/Config/progression.xml': ('value=".10" tags="maryButcherKnifeGuy"',
                                              'value=".20" tags="maryButcherKnifeGuy"'),
    }
    if side == 'client':
        replacements['BladeForge/MaryModule.xml'] = ('跑速 +12% · 力量 +10', '跑速 +12% · 力量 +30')
    with ZipFile(previous) as old, ZipFile(current) as new:
        assert old.testzip() is None and new.testzip() is None
        assert len(new.namelist()) == len(set(new.namelist()))
        assert set(new.namelist()) == set(old.namelist())
        changed = {p for p in old.namelist() if old.read(p) != new.read(p)}
        expected = {'README.md', 'CHANGELOG.md', 'BladeForge/BladeForge.dll', LOCALIZATION, *replacements}
        assert changed == expected, (side, changed ^ expected)
        for path, (before, after) in replacements.items():
            data = old.read(path)
            assert data.count(before.encode()) == 1, path
            assert new.read(path) == data.replace(before.encode(), after.encode()), path
        check_descriptions(old.read(LOCALIZATION), new.read(LOCALIZATION))
        assert new.read('CHANGELOG.md').endswith(old.read('CHANGELOG.md'))
        if side == 'client':
            for suffix, count in [('.mse', 9), ('.rgba', 9), ('.png', 10)]:
                assert sum(p.endswith(suffix) for p in new.namelist()) == count


if __name__ == '__main__':
    base, dist = map(Path, sys.argv[1:])
    for side, digest in PREVIOUS.items():
        old = base / f'BladeForge-v1.0.8-{side}-PC-V3.5.0.zip'
        assert sha256(old.read_bytes()).hexdigest() == digest
        compare(old, dist / f'BladeForge-v1.0.9-{side}-PC-V3.5.0.zip', side)
    print('Both packages verified. Only IV, VI, VII descriptions and intended settings changed. '
          'Nine models, nine texture sets, ten icons, weapon stats and all recipes match 1.0.8.')
