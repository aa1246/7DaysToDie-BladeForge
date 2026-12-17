"""Verify this mod's patch surface and resolve identifiers against a local stock-format reference."""
import csv, sys
from pathlib import Path
import xml.etree.ElementTree as E

repo=Path(__file__).resolve().parents[1]
ref=Path(sys.argv[1])
base=repo/'BladeForge'
patch=base/'Config'
stock={x:E.parse(ref/f'{x}-v26.xml').getroot() for x in ('items','recipes','progression')}
mod={x:E.parse(patch/f'{x}.xml').getroot() for x in ('items','recipes','progression')}
root='maryBladeSeax'
for k,t in mod.items():
    assert len(t)==1 and t[0].tag=='append'
it=mod['items'].find('append/item')
properties={p.get('name'):p.get('value') for p in it.findall('property')}
assert it.get('name')==root and properties['CustomIcon']==root and properties['Stacknumber']=='1'
stock_items={i.get('name'):i for i in stock['items'].findall('item')}
st=stock_items[properties['Extends']]
pp={p.get('name'):p.get('value') for p in st.findall('property')}
assert st.get('name')=='meleeWpnBladeT1HuntingKnife'
assert pp['HoldType']=='36' and 'hunting_knifePrefab' in pp['Meshfile']
assert pp['RepairTools']=='resourceRepairKit' and pp['UnlockedBy']=='craftingBlades'
assert st.find("property[@class='Action0']/property[@name='Class']").get('value')=='DynamicMelee'
assert st.find("property[@class='Action1']/property[@name='UsePowerAttackAnimation']").get('value')=='true'
effects=it.findall('effect_group/passive_effect')
def eff(name, **attrs):
    return next(e for e in effects if e.get('name')==name and all(e.get(k)==v for k,v in attrs.items()))
assert [eff('EntityDamage',tags=t).get('value') for t in ('primary','secondary')]==['21','44']
assert [eff('StaminaLoss',tags=t).get('value') for t in ('primary','secondary')]==['7','19']
for t,cycle in [('primary',.64),('secondary',1.2)]:
    assert abs(.1+60/float(eff('AttacksPerMinute',tags=t).get('value'))-cycle)<1e-6
assert eff('EntityDamage',operation='perc_add').attrib=={'name':'EntityDamage','operation':'perc_add','value':'.04,.20','tier':'2,6','tags':'perkDeepCuts'}
assert eff('DegradationMax').get('value')=='500,800'
assert not any(e.get('name')=='DegradationPerUse' for e in effects)
assert st.find("effect_group/passive_effect[@name='DegradationPerUse']").get('value')=='1'
recipe=mod['recipes'].find('append/recipe')
assert recipe.get('name')==root and recipe.get('craft_area')=='workbench' and recipe.get('craft_time')=='40'
seq=[('resourceForgedIron',8),('resourceWood',3),('resourceLeather',2),('resourceDuctTape',1),('resourceLegendaryParts',0)]
assert [(e.get('name'),int(e.get('count'))) for e in recipe.findall('ingredient')]==seq
assert all(n in stock_items for n,c in seq)
sk=stock['progression'].find("./crafting_skills/crafting_skill[@name='craftingBlades']")
assert sk is not None and sk.get('max_level')=='75'
pr=mod['progression'].find('append')
assert pr.get('xpath')=="/progression/crafting_skills/crafting_skill[@name='craftingBlades']"
assert pr.find('display_entry').get('item')==root and pr.find('display_entry').get('unlock_level')=='12,16,21,26,31,36'
assert all(p.get('tags')==root for p in pr.find('effect_group').findall('passive_effect'))
loc={r['Key']:r for r in csv.DictReader((patch/'Localization.csv').open())}
assert loc[root]['schinese']=='萨克斯刀' and loc[root]['tchinese']=='薩克斯刀'
assert loc[root]['english']=='Seax' and loc[properties['DescriptionKey']]['schinese']=='旧式单刃，握着不起眼，用上一整天也不心疼。'
assert E.parse(base/'ModInfo.xml').find('Name').get('value')=='MaryBladeForge'
assert E.parse(base/'MaryModule.xml').getroot().get('id')=='MaryBladeForge'
print('Seax XML/tests: stock-format selectors, one new weapon, 6 quality thresholds, craft area/cost, localization and non-destructive patch surface verified.')
