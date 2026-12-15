"""Validate appended gameplay and model the XML conjunction; this is not a live game test."""
from pathlib import Path
import csv, re, sys, xml.etree.ElementTree as E
root=Path(__file__).resolve().parents[1]
config=root/'BladeForge/Config'
stock_path,baseline=map(Path,sys.argv[1:3])
new='maryBladeTanto'; old='maryBladeSeax'
doc=lambda p:E.parse(p).getroot()
files={n:doc(config/(n+'.xml')) for n in ['items','recipes','progression']}
stock={n:(stock_path/(n+'-v26.xml')).read_bytes() for n in ('items','progression')}
initial={n:doc(baseline/(n+'.xml')) for n in files}
sig=lambda e:E.tostring(e,encoding='unicode').strip()
for name in files:
    original=initial[name].find('append')
    updated=files[name].find('append')
    assert len(files[name])==1 and files[name][0].tag=='append'
    assert updated.attrib==original.attrib
    assert [sig(e) for e in list(updated)[:len(original)]]==[sig(e) for e in original]
    delta=list(updated)[len(original):]
    assert len(delta)==(2 if name=='progression' else 1)
    assert all(old not in E.tostring(e,encoding='unicode') for e in delta)
it=files['items'].find(f"append/item[@name='{new}']")
props={p.get('name'):p.get('value') for p in it.findall('property')}
assert props['Extends']=='meleeWpnBladeT1HuntingKnife'
stock_knife=re.search(rb'<item name="meleeWpnBladeT1HuntingKnife">(.*?)</item>',stock['items'],re.S).group(1)
assert re.search(rb'<property name="HoldType" value="36"',stock_knife)
assert props['CustomIcon']==new and props['Stacknumber']=='1'
assert set(props['UnlockedBy'].split(','))=={'craftingBlades','perkDeepCuts'}
passives=it.findall('effect_group/passive_effect')
def p(name,tag):return next(e for e in passives if e.get('name')==name and e.get('tags')==tag)
values=lambda name:[p(name,t).get('value') for t in ['primary','secondary']]
assert values('EntityDamage')==['23','46']; assert values('StaminaLoss')==['6','17']
assert all(abs(60/float(x)+.1-y)<1e-6 for x,y in zip(values('AttacksPerMinute'),[.57,1.12]))
assert p('MaxRange','perkDeepCuts').get('value')=='1.75'
assert p('BlockRange','perkDeepCuts').get('value')=='2.1'
assert p('DegradationMax','perkDeepCuts').get('value')=='380,608'
recipe=files['recipes'].find(f"append/recipe[@name='{new}']")
assert recipe.get('craft_area')=='workbench' and recipe.get('craft_time')=='55'
assert 'learnable' in recipe.get('tags').split(',')
stock_items={s.decode() for s in re.findall(rb'<item name="([A-Za-z0-9_]+)"',stock['items'])}
counts={i.get('name'):int(i.get('count')) for i in recipe.findall('ingredient')}
assert counts=={'resourceForgedIron':12,'resourceLeather':4,'resourceMechanicalParts':2,'resourceDuctTape':2,'resourceLegendaryParts':0}
assert set(counts) <= (stock_items | {i.get('name') for i in initial['recipes'].findall('append/recipe/ingredient')})
pr=files['progression'].find('append')
assert pr.get('xpath')=="/progression/crafting_skills/crafting_skill[@name='craftingBlades']"
assert re.search(rb'<crafting_skill name="craftingBlades" max_level="75"',stock['progression'])
assert re.search(rb'<perk name="perkDeepCuts"',stock['progression'])
assert re.search(rb'<requirement name="ProgressionLevel"[^>]*operation="GTE"',stock['progression'])
assert pr.find(f"display_entry[@item='{new}']").get('unlock_level')=='24,28,33,38,43,48'
group=next(g for g in pr.findall('effect_group') if g.find(f"passive_effect[@tags='{new}']") is not None)
rank=group.find('requirement')
eff=group.find("passive_effect[@name='RecipeTagUnlocked']")
assert rank.attrib=={'name':'ProgressionLevel','progression_name':'perkDeepCuts','operation':'GTE','value':'1'}
assert eff.attrib=={'name':'RecipeTagUnlocked','operation':'base_set','level':'24,75','value':'1','tags':new}
assert all(e.get('tags')==new for e in group.findall('passive_effect'))
def unlock(mag, perk):
    lo,hi=[int(x) for x in eff.get('level').split(',')]
    return lo<=mag<=hi and perk>=int(rank.get('value'))
assert [unlock(m,r) for m,r in [(23,0),(23,1),(24,0),(24,1),(75,0),(75,5)]]==[False,False,False,True,False,True]
assert not (config/'loot.xml').exists() and not (config/'traders.xml').exists()
loc={r['Key']:r for r in csv.DictReader((config/'Localization.csv').open())}
assert loc[new]['schinese']=='日式短刀' and loc[new]['english']=='Tantō'
assert '24级' in loc[new+'Desc']['schinese'] and '刀剑客1级' in loc[new+'Desc']['schinese']
print('Tanto XML stat/recipe checks, six simulated dual-gate cases, no loot bypass, and unchanged original trees passed.')
