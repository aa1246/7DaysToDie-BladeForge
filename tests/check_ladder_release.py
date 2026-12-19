"""Check that v1.0.10 preserves v1.0.9 saves, artwork and unrelated module content."""
import csv
from hashlib import sha256
from io import StringIO
from pathlib import Path
import sys
from xml.etree import ElementTree as ET
from zipfile import ZipFile


PREVIOUS = {
    'client': 'f6f208e8114f1f731bd453fe428f3a8c79dbc51ff6977cb26acc123b44d344cf',
    'server': '9b715e4dc126c30a7b1680a15867e4dddba5ec12dbe19cb849c74244f5d2b0e6',
}
# All src/**/*.cs at v1.0.9 (2c98a34c11d099f385386faf899e8c43b3fafe8c).
PREVIOUS_SOURCE = '3b0131b76c7b7cdad94a36ef080bdb40e0520e4dcacbb68df9e91a50aee2f90f'
BLADES = ['maryBlade' + suffix for suffix in
          'Seax Tanto ClearingMachete Bowie Kukri Tang Arcback Sawback Broadcleaver'.split()]
FORGE_LEVELS = [10, 12, 16, 20, 25, 32, 40, 50, 60]
PARTS = 'meleeWpnBladeT3MacheteParts'
CONFIG = 'BladeForge/Config/'
VERSION = 'BladeForge/ModInfo.xml'
DLL = 'BladeForge/BladeForge.dll'
CHANGED = {'README.md', 'CHANGELOG.md', 'docs/九把进阶刀配方和属性.md', VERSION, DLL,
           *(CONFIG + name for name in ('items.xml', 'progression.xml', 'loot.xml', 'recipes.xml', 'Localization.csv'))}


def check_sources(root):
    """Undo only the build label and nine display thresholds before comparing to v1.0.9."""
    changes = {
        'src/ButcherSessionStatus.cs': [('Build = "v1.0.10"', 'Build = "v1.0.9"')],
        'src/RecipeUnlockPresentation.cs': [
            (f'"{blade}"=>{level},', f'"{blade}"=>{old},')
            for blade, level, old in zip(BLADES, FORGE_LEVELS, range(25, 70, 5))
        ],
    }
    # Include paths and file contents, so new hooks and deleted files also fail.
    digest = sha256()
    for name in sorted(p.relative_to(root).as_posix() for p in (root / 'src').rglob('*.cs')):
        data = (root / name).read_bytes().replace(b'\r\n', b'\n')
        for current, previous in changes.get(name, ()):
            assert data.count(current.encode()) == 1, (name, current)
            data = data.replace(current.encode(), previous.encode())
        digest.update(name.encode() + b'\0' + sha256(data).digest())
    assert digest.hexdigest() == PREVIOUS_SOURCE, 'C# changed outside build label or recipe display'


def thresholds(patch):
    """Match the displayed levels against both actual gates, including the Q6 plateau."""
    assert patch.tag == 'append' and patch.attrib == dict(xpath="/progression/crafting_skills/crafting_skill[@name='craftingBlades']")
    assert len(patch) == 2 * (len(BLADES) + 1)
    gates = {}
    for i, item in enumerate(BLADES + [PARTS]):
        display, group = patch[2*i:2*i+2]
        assert display.tag == 'display_entry' and display.get('item') == item and not len(display), item
        assert set(display.attrib) == {'item', 'unlock_level'} | ({'has_quality'} if item == PARTS else set()), item
        levels = [int(n) for n in display.attrib['unlock_level'].split(',')]
        assert 1 <= levels[0] and levels == sorted(set(levels)) and levels[-1] <= 75, item
        assert group.tag == 'effect_group' and group.attrib == {'name': item + ' magazine requirements'}, item
        assert len(group) == (2 if item == PARTS else 3) and not any(len(child) for child in group), item
        req, unlock = group[:2]
        forge = int(req.attrib['value'])
        assert forge >= 1 and req.tag == 'requirement' and req.attrib == dict(
            name='ProgressionLevel', progression_name='craftingWorkstations', operation='GTE', value=str(forge)), item
        assert unlock.tag == 'passive_effect' and unlock.attrib == dict(
            name='RecipeTagUnlocked', operation='base_set', value='1', tags=item, level=f'{levels[0]},75'), item
        if item == PARTS:
            assert len(levels) == 1 and display.get('has_quality') == 'false'
        else:
            assert len(levels) == 6 and display.get('has_quality', 'true') == 'true', item
            # Early weapons reach Q6 before the skill cap. Keep Q6 through 75.
            end = ',75' if levels[-1] < 75 else ''
            assert group[2].tag == 'passive_effect' and group[2].attrib == dict(
                name='CraftingTier', operation='base_add', tags=item, level=','.join(map(str, levels[1:])) + end,
                value='1,2,3,4,5' + (',5' if end else '')), item
        gates[item] = [(forge, level) for level in levels]
    return gates


def preserve_unlocks(old, new):
    # Both gates are monotone GTE checks. Comparing the two coordinates of each
    # old minimum covers every already-unlocked combination of magazine counts.
    for item, qualities in old.items():
        assert len(qualities) == len(new[item])
        for q, (forge, blades) in enumerate(qualities, 1):
            current_forge, current_blades = new[item][q-1]
            assert current_forge <= forge and current_blades <= blades, (
                item, f'Q{q} relocked (Forge Ahead, Knife Guy)', (forge, blades), new[item][q-1])
    assert [new[item][0][0] for item in BLADES] == FORGE_LEVELS
    assert [new[item][0][1] for item in BLADES] == [14, 20, 26, 31, 36, 44, 51, 58, 64]
    assert new[PARTS] == [(25, 36)]


def descriptions(data):
    rows = list(csv.reader(StringIO(data.decode('utf-8-sig'))))
    assert rows[0] == ['Key', 'english', 'schinese', 'tchinese']
    result = {key: text for key, *text in rows[1:]}
    assert len(result) == len(rows) - 1 and all(len(row) == 3 for row in result.values())
    return result


def check_text(old, new, gates):
    before, after = map(descriptions, (old, new))
    assert before.keys() == after.keys()
    expected = {item + 'Desc' for item in BLADES} | {'maryBladePartsDesc'}
    assert {k for k in before if before[k] != after[k]} == expected
    for item, qualities in gates.items():
        forge, blade = qualities[0]
        if item == PARTS:
            ends = (f'Forge Ahead {forge} and Knife Guy {blade}.', f'需要《锻造指南》{forge}、《刀剑客》{blade}。',
                    f'需要《鍛造指南》{forge}、《刀劍客》{blade}。')
        else:
            ends = (f'Workbench Q1: Forge Ahead {forge}, Knife Guy {blade}.', f'品质 1 需要《锻造指南》{forge}、《刀剑客》{blade}。',
                    f'品質 1 需要《鍛造指南》{forge}、《刀劍客》{blade}。')
        key = 'maryBladePartsDesc' if item == PARTS else item + 'Desc'
        for old_text, text, suffix in zip(before[key], after[key], ends):
            assert text != old_text and text.endswith(suffix), (key, text, suffix)


def check_items(root):
    # Mask only the rebalanced numbers. All other item fields, including book
    # actions, skill tags, recipe unlock references and icon keys, must match.
    stats = {'EntityDamage', 'StaminaLoss', 'AttacksPerMinute', 'MaxRange', 'BlockRange', 'DegradationMax'}
    assert [item.get('name') for item in root[0]] == BLADES
    for item in root[0]:
        item.find("property[@name='EconomicValue']").attrib.pop('value')
        for effect in item.findall("effect_group/passive_effect[@operation='base_set']"):
            if effect.get('name') in stats:
                effect.attrib.pop('value')


def check_recipes(root):
    assert [recipe.get('name') for recipe in root[0]] == BLADES
    for recipe in root[0]:
        recipe.attrib.pop('craft_time')
        ingredients = recipe.findall('ingredient')
        assert ingredients[-1].attrib == dict(name='resourceLegendaryParts', count='0')
        tags = ','.join(i.attrib['name'] for i in ingredients[:-1])
        scale = recipe.find("effect_group/passive_effect[@name='CraftingIngredientCount'][@operation='perc_add']")
        assert scale.attrib.pop('tags') == tags, recipe.attrib
        for ingredient in ingredients[:-1]:
            assert int(ingredient.get('count')) > 0 and not len(ingredient)
            recipe.remove(ingredient)


def check_config(old, new):
    def trees(name):
        return [ET.fromstring(z.read(CONFIG + name + '.xml')) for z in (old, new)]
    for name, mask in [('items', check_items), ('recipes', check_recipes)]:
        before, after = trees(name)
        for root in (before, after):
            mask(root)
        assert ET.tostring(before) == ET.tostring(after), name + ': unrelated change'
    before, after = trees('progression')
    previous, current = thresholds(before[0]), thresholds(after[0])
    preserve_unlocks(previous, current)
    del before[0], after[0]
    assert ET.tostring(before) == ET.tostring(after), 'Seven-volume perks or requirements changed'
    check_text(old.read(CONFIG + 'Localization.csv'), new.read(CONFIG + 'Localization.csv'), current)
    before, after = trees('loot')
    assert (after.tag, after.attrib) == (before.tag, before.attrib)
    assert [ET.tostring(c) for c in before[:2]] == [ET.tostring(c) for c in after[:2]], 'Book pool changed'
    assert [(p.tag, p.get('xpath')) for p in after[2:]] == [
        (op, f"/lootcontainers/lootgroup[@name='groupWeaponsT{t}_Melee']")
        for t in (1, 2) for op in ('insertBefore', 'append')]
    assert [item.get('name') for item in after[2][0]] == BLADES[:4]
    assert [item.get('name') for item in after[4][0]] == BLADES[5:]
    assert [item.get('name') for item in after[5] if item.get('name')] == [BLADES[4]]
    assert len(after[2]) == len(after[3]) == len(after[4]) == 1 and len(after[5]) == 2


def compare(previous, current, side):
    with ZipFile(previous) as old, ZipFile(current) as new:
        assert len(new.namelist()) == len(set(new.namelist())) and set(new.namelist()) == set(old.namelist()), side
        # Reading every entry verifies its CRC and compares actual bytes, not ZIP metadata.
        changed = {k for k in old.namelist() if old.read(k) != new.read(k)}
        assert changed == CHANGED, (side, changed ^ CHANGED)
        assert {CONFIG + 'buffs.xml', CONFIG + 'XUi_InGame/windows.xml'} <= set(new.namelist())
        assert ('BladeForge/MaryModule.xml' in new.namelist()) == (side == 'client')
        for ext, count in (('.mse', 9), ('.rgba', 9), ('.png', 10)):
            assert sum(p.endswith(ext) for p in new.namelist()) == (count if side == 'client' else 0), (side, ext)
        assert new.read(VERSION) == old.read(VERSION).replace(b'"1.0.9"', b'"1.0.10"')
        assert 'v1.0.10'.encode('utf-16le') in new.read(DLL)
        assert new.read('CHANGELOG.md').startswith(b'## v1.0.10 ')
        assert new.read('CHANGELOG.md').endswith(old.read('CHANGELOG.md'))
        check_config(old, new)
        return {k: sha256(new.read(k)).digest() for k in new.namelist() if k in CHANGED}


if __name__ == '__main__':
    base, dist = map(Path, sys.argv[1:])
    check_sources(Path(__file__).resolve().parents[1])
    results = {}
    for side, digest in PREVIOUS.items():
        old = base / f'BladeForge-v1.0.9-{side}-PC-V3.5.0.zip'
        assert sha256(old.read_bytes()).hexdigest() == digest, old
        results[side] = compare(old, dist / f'BladeForge-v1.0.10-{side}-PC-V3.5.0.zip', side)
    assert results['client'] == results['server'], 'Client/server payload mismatch'
    print('Verified both archives against 1.0.9. All 54 quality gates and the parts recipe remain unlocked '
          'at their old magazine counts. English and both Chinese descriptions agree. Seven volumes, '
          'book pool, combat code (including IV, VI and VII), HUD, MaryModule, nine meshes, '
          'nine textures and ten icons preserved.')
