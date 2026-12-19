"""Compare new progression and material costs to the exact PC V3.5.0 stock files."""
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
# craftingWorkstations nests workstation items beneath a shared level list.
workbench, = [int(entry.attrib['unlock_level'].split(',')[int(child.attrib['unlock_tier']) - 1])
              for entry in prog_stock.findall(".//crafting_skill[@name='craftingWorkstations']/display_entry")
              for child in entry if child.get('item') == 'workbench']
assert workbench == 10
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
    ingredients = recipe.findall('ingredient')
    result = {row.attrib['name']: int(row.attrib['count']) for row in ingredients}
    assert len(result) == len(ingredients), recipe.get('name')
    return result


legendary = 'resourceLegendaryParts'
iron, steel = 'resourceForgedIron', 'resourceForgedSteel'
wood, tape, leather = 'resourceWood', 'resourceDuctTape', 'resourceLeather'
spring, mechanical = 'resourceSpring', 'resourceMechanicalParts'
hunting = base.find("./recipe[@name='meleeWpnBladeT1HuntingKnife']")
assert costs(hunting) == {iron: 8, wood: 4, leather: 2, tape: 2, legendary: 0}
assert costs(stock_recipe) == {part_id: 1, steel: 10, wood: 10, tape: 3, legendary: 0}
assert int(stock_recipe.get('craft_time')) == 60
assert costs(r[part_id]) == {steel: 4, mechanical: 2, 'resourceOil': 1}
assert int(r[part_id].get('craft_time')) == 30

# Forge Ahead, Knife Guy Q1, workbench seconds, base ingredients (before quality scaling).
ladder = {
    'maryBladeSeax': (10, 14, 32, {iron: 8, wood: 5, tape: 2, leather: 2}),
    'maryBladeTanto': (12, 20, 38, {iron: 10, wood: 5, tape: 2, leather: 3}),
    'maryBladeClearingMachete': (16, 26, 45, {iron: 14, wood: 8, tape: 3, leather: 3}),
    'maryBladeBowie': (20, 31, 52, {iron: 16, wood: 8, tape: 3, leather: 4, spring: 1}),
    'maryBladeKukri': (25, 36, 60, {part_id: 1, steel: 10, wood: 8, tape: 3, leather: 2}),
    'maryBladeTang': (32, 44, 80, {part_id: 2, steel: 14, wood: 10, tape: 4, mechanical: 2}),
    'maryBladeArcback': (40, 51, 95, {part_id: 3, steel: 17, wood: 12, tape: 5, leather: 4}),
    'maryBladeSawback': (50, 58, 115, {part_id: 4, steel: 20, wood: 14, tape: 6, spring: 4}),
    'maryBladeBroadcleaver': (60, 64, 140, {part_id: 5, steel: 24, wood: 16, tape: 7, mechanical: 5}),
}
assert weapons.keys() == ladder.keys()
assert [d.get('item') for d in gates.findall('display_entry')] == [*ladder, part_id]
for display in gates.findall('display_entry'):
    key = display.attrib['item']
    group, = [g for g in gates.findall('effect_group') if passive_by_name(g, 'RecipeTagUnlocked').get('tags') == key]
    unlock = passive_by_name(group, 'RecipeTagUnlocked')
    req, = group.findall('requirement')
    assert req.get('name') == 'ProgressionLevel' and req.get('progression_name') == 'craftingWorkstations'
    assert req.get('operation') == 'GTE' and int(req.get('value')) >= workbench, key
    forge = int(req.get('value'))
    levels = list(map(int, display.get('unlock_level').split(',')))
    assert unlock.get('level') == f'{levels[0]},75' and unlock.get('value') == '1', key
    recipe = r[key]
    assert recipe.get('craft_area') == 'workbench' and recipe.get('count') == stock_recipe.get('count'), key
    assert {'learnable', 'workbenchCrafting'} <= set(recipe.get('tags').split(',')), key
    amounts = costs(recipe)
    assert amounts.keys() <= known, (key, amounts.keys() - known)
    tier = passive_by_name(group, 'CraftingTier')
    if key == part_id:
        assert (forge, levels) == (25, [base_levels[0]]) and tier is None
        continue
    expected_forge, first, seconds, materials = ladder[key]
    assert (forge, levels[0], int(recipe.get('craft_time'))) == (expected_forge, first, seconds), key
    assert amounts == {**materials, legendary: 0}, (key, amounts)
    assert len(levels) == 6 and sorted(set(levels)) == levels and levels[-1] <= 75, key
    if first < base_levels[0]:
        assert all(a < b for a, b in zip(levels, base_levels)) and iron in amounts and part_id not in amounts, key
    elif first == base_levels[0]:
        assert levels == base_levels and amounts[part_id] == 1, key
    else:
        assert all(a >= b for a, b in zip(levels, base_levels)) and amounts[part_id] > 1, key
    # Earlier Q6 milestones still need an endpoint at the native skill cap.
    tail = levels[-1] < 75
    assert tier.get('level') == ','.join(map(str, levels[1:])) + (',75' if tail else ''), key
    assert tier.get('value') == '1,2,3,4,5' + (',5' if tail else ''), key
    scale, legend = recipe.findall('./effect_group/passive_effect')
    assert scale.attrib == dict(name='CraftingIngredientCount', operation='perc_add', level='2,6',
                               value='1,5', tags=','.join(materials)), key
    assert legend.attrib == dict(name='CraftingIngredientCount', operation='base_add', level='6',
                                value='1', tags=legendary), key

# Compare to the nine shipped 1.0.9 profiles. Ignore only the values changed by
# this balance pass, preserving block damage, organic modifiers and tier scaling.
def retained_profile(item):
    adjusted = {'EntityDamage', 'AttacksPerMinute', 'MaxRange', 'BlockRange', 'StaminaLoss', 'DegradationMax'}
    item.find("property[@name='EconomicValue']").attrib.pop('value')
    for effect in item.findall("effect_group/passive_effect[@operation='base_set']"):
        if effect.get('name') in adjusted:
            effect.attrib.pop('value')
    return E.tostring(item)


old = {e.get('name'): e for e in E.parse(previous).findall('./append/item') if e.get('name') in weapons}
assert old.keys() == weapons.keys()
for key in weapons:
    assert retained_profile(old[key]) == retained_profile(weapons[key]), key
print('Verified four iron blades before the machete, one concurrent steel blade and four later blades. '
      'Stock workbench level, materials, legendary parts, parts drops and unchanged 1.0.9 properties passed.')
