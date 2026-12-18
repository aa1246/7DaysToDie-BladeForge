"""Release checks for the dual-end support descriptions and build identity."""
import csv
import io
from pathlib import Path
import re
import sys
import zipfile
from xml.etree import ElementTree

root = Path(__file__).resolve().parents[1]
status = (root / 'src/ButcherSessionStatus.cs').read_text()
tag = re.search(r'const string Build = "([^"]+)";', status).group(1)
assert tag == sys.argv[1]
assert 'PlayerSpawnedInWorld.RegisterHandler(OnSpawn)' in status
assert 'if (!data.IsLocalPlayer) return;' in status
assert 'WorldStaticData.AllConfigsReceivedAndLoaded()' in status
assert 'ButcherCombo.Enabled && ButcherCombo.SlotHookEnabled' in status
assert 'ButcherMeal.HostEnablesRemote(ButcherCombo.RemoteRules)' in status
assert 'GameUpdate' not in status and 'NetPackage' not in status
loc = 'BladeForge/Config/Localization.csv'
buffs = 'BladeForge/Config/buffs.xml'
marker = 'buffMaryBladeButcherComboRemoteV2'
dll = 'BladeForge/BladeForge.dll'
source = (root / loc).read_bytes()
rows = list(csv.DictReader(io.StringIO(source.decode('utf-8'))))
by_key = {r['Key']: r for r in rows}
assert len(by_key) == len(rows)
for key in ('skillMaryBladeButcherDesc','skillMaryBladeButcherLongDesc'):
    for lang,text_marker in [('english','All seven volumes and the set'),('schinese','七卷与套装均有同版联机实现'),('tchinese','七卷與套裝均有同版連線實作')]:
        assert text_marker in by_key[key][lang], (key,lang)
        assert '只在本地主机' not in by_key[key][lang]
for vol in range(1, 8):
    for key in (f'maryBladeButcherRead{vol:02d}Desc',
                f'perkMaryBladeButcher{vol:02d}Desc',
                f'perkMaryBladeButcher{vol:02d}LongDesc'):
        row = by_key[key]
        assert None not in row, key
        flags = ('matching BladeForge builds', '支持联机', '支援連線')
        for lang, flag in zip(('english','schinese','tchinese'), flags):
            assert flag in row[lang], (key, lang)
for side in ('client','server'):
    archives = list(Path(sys.argv[2]).glob(f'BladeForge-v*-{side}-PC-V3.5.0.zip'))
    assert len(archives) == 1
    with zipfile.ZipFile(archives[0]) as archive:
        assert archive.read(loc) == source
        definitions = ElementTree.fromstring(archive.read(buffs)).findall(f".//buff[@name='{marker}']")
        assert len(definitions) == 1 and definitions[0].get('hidden') == 'true'
        assert [child.tag for child in definitions[0]] == ['stack_type','duration']
        assert definitions[0].find('duration').get('value') == '1'
        flags=ElementTree.fromstring(archive.read(buffs)).findall(".//buff[@name='buffMaryBladeButcherMapRemoteV2']")
        assert len(flags)==1 and flags[0].get('hidden')=='true'
        entity=ElementTree.fromstring(archive.read(buffs)).findall(".//buff[@name='buffMaryBladeButcherEntityRemoteV2']")
        assert len(entity)==1 and entity[0].get('hidden')=='true'
        meat=ElementTree.fromstring(archive.read(buffs)).findall(".//buff[@name='buffMaryBladeButcherMeatRemoteV2']")
        assert len(meat)==1 and meat[0].get('hidden')=='true'
        bleed=ElementTree.fromstring(archive.read(buffs)).findall(".//buff[@name='buffMaryBladeButcherBleedRemoteV2']")
        assert len(bleed)==1 and bleed[0].get('hidden')=='true'
        effects=ElementTree.fromstring(archive.read(buffs))
        speed=effects.find(".//buff[@name='buffMaryBladeButcherAttackSpeed']")
        for flag in ("buffMaryBladeButcherOpeningRemoteV2","buffMaryBladeButcherOpeningHitV1"):
            assert effects.find(f".//buff[@name='{flag}']").get("hidden")=="true"
        cooldown=effects.find(".//buff[@name='buffMaryBladeButcherKillSpeedCooldown']")
        assert speed.find('duration').get('value')=='5'
        assert cooldown is None
        assert speed.find(".//passive_effect").attrib=={'name':'AttacksPerMinute','operation':'perc_add','value':'.10','tags':'melee'}
        assert speed.find('stack_type').get('value')=='effect'
        retreat=effects.find(".//buff[@name='buffMaryBladeButcherRetreatActive']")
        assert retreat.get("hidden")=="false" and retreat.find("duration").get("value")=="3"
        assert {p.get("name") for p in retreat.findall(".//passive_effect")}=={"RunSpeed","AttributeLevel"}
        assert retreat.find(".//passive_effect[@name='AttributeLevel'][@tags='attStrength']").get("value")=="10"
        if side=="client":
            module=ElementTree.fromstring(archive.read("BladeForge/MaryModule.xml"))
            assert module.find("./Status[@id='buffMaryBladeButcherRetreatActive']") is not None
        assembly = archive.read(dll)
        assert b'NetPackageMaryBladeMapHarvest' in assembly
        assert assembly == (root / dll).read_bytes()
        assert tag.encode('utf-16le') in assembly, side
print('Verified 63 localized book descriptions, the packaged build ID and identical dual-end DLLs.')
