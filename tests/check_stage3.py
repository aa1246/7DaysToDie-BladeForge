from pathlib import Path
import csv
from xml.etree import ElementTree as ET
ROOT=Path(__file__).resolve().parents[1]
CFG=ROOT/'BladeForge/Config'
B='maryBladeClearingMachete'
C='maryBladeClearingBlank'
def read(name):
    return ET.parse(CFG/(name+'.xml')).getroot()
recipes={r.get('name'):r for r in read('recipes').findall('append/recipe')}
items={r.get('name'):r for r in read('items').findall('append/item')}
assert set(items)-{"maryBladeTang","maryBladeTangInsignia","maryBladeKukri","maryBladeKukriCore"}=={B,C,'maryBladeSeax','maryBladeTanto','maryBladeBowie','maryBladeBowieAssembly'}
assert set(recipes)==set(items)
assert {'maryBladeTang','maryBladeTangInsignia'}.issubset(items)
assert {'maryBladeKukri','maryBladeKukriCore'}.issubset(items)
for name,seconds,materials in [
    (C,30,{'resourceForgedIron':6,'resourceScrapIron':12,'resourceMechanicalParts':1}),
    (B,85,{C:1,'resourceForgedIron':16,'resourceLeather':4,'resourceMechanicalParts':3,
          'resourceDuctTape':2,'resourceLegendaryParts':0})]:
    r=recipes[name]
    assert r.get('count')=='1' and r.get('craft_area')=='workbench'
    assert int(r.get('craft_time'))==seconds
    assert {i.get('name'):int(i.get('count')) for i in r.findall('ingredient')}==materials
    assert len(r.findall('ingredient'))==len(materials)
assert 'learnable' in recipes[B].get('tags').split(',')
assert 'learnable' not in recipes[C].get('tags').split(',')
p=read('progression').find('append')
assert p.find(f"display_entry[@item='{B}']").get('unlock_level')=='32,37,42,47,52,57'
assert p.find(f"display_entry[@item='{C}']") is None
tier=[e for e in p.findall('effect_group/passive_effect') if e.get('name')=='CraftingTier' and e.get('tags')==B]
assert len(tier)==1 and tier[0].get('level')=='37,42,47,52,57,75'
assert tier[0].get('value')=='1,2,3,4,5,5'
assert not (CFG/'loot.xml').exists()
with (CFG/'Localization.csv').open(encoding='utf-8',newline='') as f:
    table={r['Key']:r for r in csv.DictReader(f)}
for key in (B,B+'Desc',C,C+'Desc'):
    assert None not in table[key] and all(table[key][k] for k in ['english','schinese','tchinese'])
assert not list(items[B].iter('triggered_effect'))
if __name__=='__main__': print('Stage 3: XML progression, workbench fallback, strings and absence of custom on-hit effects verified.')
