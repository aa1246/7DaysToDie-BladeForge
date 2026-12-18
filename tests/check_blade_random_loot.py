"""Validate the exact native loot graph and stat rows used by the nine knives."""
from pathlib import Path
from xml.etree import ElementTree as ET
from zipfile import ZipFile
import hashlib,json,struct,sys,zlib

stock=Path(sys.argv[1])
cfg=Path('BladeForge/Config')
original=ET.parse(stock/'loot.xml').getroot()
patch=ET.parse(cfg/'loot.xml').getroot()
items=ET.parse(cfg/'items.xml').getroot()
blades=[e for e in items.findall('./append/item') if e.find("property[@name='Extends'][@value='meleeWpnBladeT1HuntingKnife']") is not None]
assert len(blades)==9
names={e.get('name') for e in blades}
ref=ET.parse(stock/'items.xml').find("./item[@name='meleeWpnBladeT3Machete']")
assert len(ref.findall('stats/stat'))==40
def stats(it):return [p.attrib for p in it.findall('stats/stat')]
for it in blades:
    assert len(it.findall('stats'))==1 and stats(it)==stats(ref)
    assert not it.findall("property[@name='ShowQuality']") or it.find("property[@name='ShowQuality']").get('value')=='true'
assert ref.find("property[@name='ShowQuality']").get('value')=='true'
assert ET.parse(stock/'items.xml').find("./item[@name='meleeWpnBladeT1HuntingKnife']/property[@name='ShowQuality']").get('value')=='true'
parent_name='groupWeaponsT2_Melee'
scope=f"/lootcontainers/lootgroup[@name='{parent_name}']"
selector=next(p[0] for p in patch.findall('append') if p.get('xpath')==scope)
group=next(p[0] for p in patch.findall('insertBefore') if p.get('xpath')==scope)
assert selector.attrib=={'group':group.get('name'),'loot_prob_template':'ProbT3','prob':'0'}
parent=original.find(f"./lootgroup[@name='{parent_name}']")
assert parent.find("./item[@name='meleeWpnBladeT3Machete']") is not None
assert group.get('count')=='1' and group.get('loot_quality_template')==parent.get('loot_quality_template')=='QLTemplateT2'
assert {i.get('name') for i in group}==names and len(group)==9
assert all(set(i.attrib)=={'name','prob'} and float(i.get('prob'))>0 for i in group)
original.insert(list(original).index(parent),group)
parent.append(selector)
assert list(original).index(group)<list(original).index(parent)
probs=original.find(".//lootprobtemplate[@name='ProbT3']").findall('loot')
assert probs[0].attrib=={'level':'0,145','prob':'0'} and probs[1].get('level')=='146,147'
assert all(float(p.get('prob'))>0 for p in probs[1:])
quality=original.find(".//lootqualitytemplate[@name='QLTemplateT2']")
assert {int(x.get('quality')) for x in quality.iter('loot')}==set(range(1,7))
groups={x.get('name'):x for x in original.findall('lootgroup')}
def reachable(name,seen):
    if name==group.get('name'):return True
    if name in seen or name not in groups:return False
    return any(reachable(i.get('group'),seen|{name}) for i in groups[name].findall('item') if i.get('group'))
containers=[e.get('name') for e in original.findall('lootcontainer')
            if any(reachable(i.get('group'),set()) for i in e.findall('item') if i.get('group'))]
assert 'reinforcedChestT3' in containers and len(containers)>5
print('Native crate routes:',len(containers),'; nine knives, native Q1–6 and 40 native random effect rows each.')
part='meleeWpnBladeT3MacheteParts'
assert any(p.get('name')=='CustomIcon' and p.get('value')=='maryBladeParts' for p in items.iter('property'))
assert sum(p.get('name')==part for p in patch.iter('item'))==0
png_path='BladeForge/UIAtlases/ItemIconAtlas/maryBladeParts.png'
png=Path(png_path).read_bytes()
assert png[:8]==b'\x89PNG\r\n\x1a\n'
assert struct.unpack('>IIBBBBB',png[16:29])[:4]==(128,128,8,6)
assert hashlib.sha256(png).hexdigest()=='d881375c27b3525e37a624e1aaaa6ea2e604d757d6d289b051e0ab05cf4e7f9c'
if len(sys.argv)>2:
    for side in ('client','server'):
        file=Path(sys.argv[2])/f'BladeForge-v1.0.3-{side}-PC-V3.5.0.zip'
        with ZipFile(file) as z:
            assert (png_path in z.namelist())==(side=='client')
            if side=='client':assert z.read(png_path)==png
            for p in ('loot.xml','items.xml'):
                assert z.read(f'BladeForge/Config/{p}')==(cfg/p).read_bytes()
print('Native melee loot, random stats and exact client-only parts artwork verified.')
