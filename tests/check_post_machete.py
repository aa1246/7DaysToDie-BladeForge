"""Compare new progression and material costs to the exact PC V3.5.0 stock files."""
from collections import Counter
from decimal import Decimal
from pathlib import Path
from xml.etree import ElementTree as E
import csv
import sys

stock,stock_recipes,previous=map(Path,sys.argv[1:])
cfg=Path('BladeForge/Config')
read=lambda d,n:E.parse(d/f'{n}.xml')
item_id='meleeWpnBladeT3Machete'
part_id=item_id+'Parts'
base=E.parse(stock_recipes)
stock_recipe=base.find(f"./recipe[@name='{item_id}']")
native_scrap=base.find(f"./recipe[@name='{part_id}']")
assert native_scrap.find('wildcard_forge_category') is not None
assert stock_recipe.get('craft_area')=='workbench'
prog_stock=read(stock,'progression')
base_gate=prog_stock.find(f".//crafting_skill[@name='craftingBlades']/display_entry[@item='{item_id}']")
base_levels=list(map(int,base_gate.get('unlock_level').split(',')))
assert base_levels==[36,43,51,59,67,75]
assert len(read(stock,'loot').findall(f".//lootgroup[@name='weaponParts']/item[@name='{part_id}']"))==1
assert len(read(stock,'loot').findall(f".//lootgroup[@name='groupWeapons_MeleeParts']/item[@name='{part_id}']"))==1
assert not any(x.get('name')==part_id for x in read(cfg,'loot').iter('item')), 'No double drops'
known={item.get('name') for item in read(stock,'items').iter('item')}
items=read(cfg,'items')
weapons={e.get('name'):e for e in items.findall('./append/item') if e.find("property[@name='Extends'][@value='meleeWpnBladeT1HuntingKnife']") is not None}
assert len(weapons)==9
recipe_doc=read(cfg,'recipes')
r={e.get('name'):e for e in recipe_doc.iter('recipe')}
assert r.keys()==set(weapons)|{part_id}
assert len(r)==len(list(recipe_doc.iter('recipe')))
assert recipe_doc.find('insertBefore').get('xpath')==f"/recipes/recipe[@name='{part_id}' and wildcard_forge_category]"
assert r[part_id].find('wildcard_forge_category') is None and r[part_id].get('craft_area')=='workbench'
assert r[part_id].get('count')=='1' and {x.get('name') for x in r[part_id].findall('ingredient')} <= known
assert not ({x.get('name') for x in r[part_id].findall('ingredient')} & {part_id,*weapons})
with (cfg/'Localization.csv').open(encoding='utf-8',newline='') as f:
    loc={row['Key']:row for row in csv.DictReader(f)}
assert loc[part_id]['schinese']=='刀系零件'
removed={'maryBladeClearingBlank','maryBladeBowieAssembly','maryBladeKukriCore','maryBladeTangInsignia'}
for path in cfg.glob('*'):
    if path.is_file():
        assert not any(x in path.read_text(encoding='utf-8-sig') for x in removed), path
gates=read(cfg,'progression').find('append')
def passive_by_name(group,name):
    return group.find(f"passive_effect[@name='{name}']")
def costs(recipe):
    return {e.get('name'):int(e.get('count')) for e in recipe.findall('ingredient')}
vanilla_cost=costs(stock_recipe)
prevforge=10
prevparts=0
prev_start=base_levels[0]
for display in gates.findall('display_entry'):
    id=display.get('item')
    g=next(g for g in gates.findall('effect_group') if passive_by_name(g,'RecipeTagUnlocked').get('tags')==id)
    unlock=passive_by_name(g,'RecipeTagUnlocked')
    req,=g.findall('requirement')
    assert req.get('progression_name')=='craftingWorkstations' and req.get('operation')=='GTE'
    forge=int(req.get('value'))
    levels=list(map(int,display.get('unlock_level').split(',')))
    assert unlock.get('level')==f'{levels[0]},75'
    assert all(i in known for i in costs(r[id]))
    assert r[id].get('craft_area')=='workbench' and 'learnable' in r[id].get('tags').split(',')
    assert 'workbenchCrafting' in r[id].get('tags').split(',')
    if id==part_id:
        assert (forge,levels)==(25,[40])
        assert passive_by_name(g,'CraftingTier') is None
        continue
    assert forge>prevforge and levels[0]>prev_start and len(levels)==6
    assert all(a>=b for a,b in zip(levels,base_levels))
    assert len(set(levels))==6 and sorted(levels)==levels and levels[-1]==75
    tier=passive_by_name(g,'CraftingTier')
    assert tier.get('level')==','.join(map(str,levels[1:])) and tier.get('value')=='1,2,3,4,5'
    native_cost=costs(r[id])
    assert native_cost[part_id]>prevparts
    assert all(native_cost.get(k,0)>=v for k,v in vanilla_cost.items())
    assert r[id].get('count')==stock_recipe.get('count') and int(r[id].get('craft_time'))>int(stock_recipe.get('craft_time'))
    assert len(native_cost)==6
    scale=r[id].find("./effect_group/passive_effect[@operation='perc_add']")
    legend=r[id].find("./effect_group/passive_effect[@operation='base_add']")
    assert scale.get('level')=='2,6' and scale.get('value')=='1,5' and set(scale.get('tags').split(','))==set(native_cost)-{'resourceLegendaryParts'}
    assert legend.attrib=={'name':'CraftingIngredientCount','operation':'base_add','value':'1','tags':'resourceLegendaryParts','level':'6'}
    prevforge=forge;prevparts=native_cost[part_id];prev_start=levels[0]

def rows(e):return {(p.get('name'),p.get('tags'),p.get('operation')):p.get('value') for p in e.findall('effect_group/passive_effect')}
hunter=rows(read(stock,'items').find("./item[@name='meleeWpnBladeT1HuntingKnife']"))
old={e.get('name'):e for e in E.parse(previous).findall('./append/item') if e.get('name') in weapons}
assert len(old)==6
scaled={'EntityDamage','BlockDamage','AttacksPerMinute','MaxRange','BlockRange','DegradationMax','DamageModifier'}
num=lambda v:tuple(Decimal(x) for x in v.split(','))
for id,e in old.items():
    x,y=rows(e),rows(weapons[id])
    for k,value in y.items():
        if k[0]=="EntityDamage":continue  # v1.0.1 raises this independently to the native machete floor
        if (k[0] in scaled and k[2]=='base_set') or k[:2]==('DamageModifier','organic'):
            assert num(value)==tuple(v*Decimal('1.5') for v in num(x.get(k) or hunter[k])),(id,k,value)
        elif k in x:
            assert num(x[k])==num(value),(id,k)
print('Verified nine post-machete gates, all stock material floors, original parts loot and retained non-damage +50% rules on each original blade.')
