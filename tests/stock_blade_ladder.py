"""Report the pinned stock knife progression, damage and drop ladder for balance work."""
import sys, csv
from pathlib import Path
from xml.etree import ElementTree as X

cfg = Path(sys.argv[1])
prog = X.parse(cfg/'progression.xml')
items = X.parse(cfg/'items.xml')
loot = X.parse(cfg/'loot.xml')
recipes = X.parse(cfg/'recipes.xml')
for name in ('craftingBlades', 'craftingWorkstations'):
    skill = prog.find(f".//crafting_skill[@name='{name}']")
    print(name, skill.get('max_level'), [(e.get('item'), e.get('unlock_level')) for e in skill.findall('display_entry')])
for name in ('meleeWpnBladeT0BoneKnife', 'meleeWpnBladeT1HuntingKnife', 'meleeWpnBladeT3Machete'):
    item = items.find(f"./item[@name='{name}']")
    if item is None:
        continue
    print('Weapon', name, [(p.get('name'),p.get('value')) for p in item.findall('property') if p.get('name') in ('Extends','EconomicValue','RepairTools')])
    for g in item.findall('effect_group'):
        for e in g.findall('passive_effect'):
            if e.get('name') in ('EntityDamage','AttacksPerMinute','MaxRange','BlockRange','BlockDamage','StaminaLoss','DegradationMax','DamageModifier'):
                print('  ', e.get('name'), e.get('operation'), e.get('tags'), e.get('value'), e.get('tier'))
    r = recipes.find(f"./recipe[@name='{name}']")
    if r is not None:
        print('Cost', name, r.get('craft_area'), r.get('craft_time'), [(n.get('name'), n.get('count')) for n in r.findall('ingredient')])
    for group in loot.iter('lootgroup'):
        for row in group.findall(f"item[@name='{name}']"):
            print('Loot', group.get('name'), group.get('loot_quality_template'), row.get('loot_prob_template'), row.get('prob'))
for g in loot.iter('lootgroup'):
    if 'WeaponsT' in g.get('name','') and '_Melee' in g.get('name',''):
        print('Melee',g.get('name'),g.get('count'),g.get('loot_quality_template'), [(c.get('name') or c.get('group'),c.get('loot_prob_template'),c.get('prob')) for c in g.findall('item')])
for g in loot.iter():
    if g.get('name') in ['ProbT1', 'ProbT2Cap', 'ProbT3']:
        print('Ladder',g.tag,g.get('name'),g[0].attrib,g[1].attrib,g[-1].attrib)
    for ref in g.findall('item'):
        if ref.get('group') in ('groupWeaponsT1_Melee','groupWeaponsT2_Melee'):
            print('Path',g.get('name'),ref.attrib)
for skill in prog.findall(".//crafting_skill[@name='craftingWorkstations']"):
    for entry in skill.findall('display_entry'):
        print('Stations',entry.get('unlock_level'),[(c.get('item'),c.get('unlock_tier')) for c in entry])
with (cfg/'Localization.csv').open(encoding='utf-8-sig',newline='') as f:
    print('Ingredients',[(r['Key'],r['schinese']) for r in csv.DictReader(f) if r['Key'] in ('resourceForgedIron','resourceScrapIron','resourceWood','resourceLeather','resourceDuctTape','resourceForgedSteel','resourceSpring','resourceMechanicalParts','resourceCloth','resourceGlue','resourceBone','resourceOil')])
