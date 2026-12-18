"""Generate the player-facing recipe/stat guide from mod and pinned stock XML."""
import argparse
import csv
from pathlib import Path
from xml.etree import ElementTree as X

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('stock', type=Path)
parser.add_argument('--check', action='store_true')
args = parser.parse_args()
cfg = Path('BladeForge/Config')
read = lambda folder, name: X.parse(folder / (name + '.xml'))
with (cfg / 'Localization.csv').open(encoding='utf-8-sig', newline='') as f:
    labels = {r['Key']: r['schinese'] for r in csv.DictReader(f)}
with (args.stock / 'Localization.csv').open(encoding='utf-8-sig', newline='') as f:
    stock_labels = {r['Key']: r['schinese'] for r in csv.DictReader(f)}
assert stock_labels['bladesSkillMagazine'] == '刀剑客'
assert stock_labels['workstationSkillMagazine'] == '锻造指南'
assert stock_labels['perkDeepCutsName'] == '深度刀伤'
def label(key):
    return labels.get(key) or stock_labels[key]

mod_items = {e.get('name'): e for e in read(cfg, 'items').iter('item')}
stock_items = {e.get('name'): e for e in read(args.stock, 'items').iter('item')}
recipes = {e.get('name'): e for e in read(cfg, 'recipes').iter('recipe')}
gates = [g for g in read(cfg, 'progression').findall('append/effect_group')
         if g.find("passive_effect[@name='RecipeTagUnlocked']") is not None]
assert len(gates) == 6
lines = ['# 六把刀：从解锁到上手', '',
         '六把刀和四种组件都在工作台制作，每次产出 1 件。把两本杂志读到表里的进度即可，**不用给「深度刀伤」加点**。'
         '《锻造指南》的门槛取决于刀型；同一把刀从品质 1 升到 6，只需要继续读《刀剑客》。', '',
         '| 刀 | 《锻造指南》最低进度 | 《刀剑客》品质 1／2／3／4／5／6 |',
         '|---|---:|---|']
ids = []
for g in gates:
    unlock = g.find("passive_effect[@name='RecipeTagUnlocked']")
    item = unlock.get('tags')
    ids.append(item)
    forge, = g.findall('requirement')
    assert forge.get('progression_name') == 'craftingWorkstations' and forge.get('operation') == 'GTE'
    tier = g.find("passive_effect[@name='CraftingTier']")
    tier_points = tier.get('level').split(',')
    tier_adds = tier.get('value').split(',')
    assert tier.get('tags') == item and len(tier_points) == len(tier_adds)
    assert tier_adds in (list('12345'), list('123455')) and tier_points[-1] == '75'
    levels = [unlock.get('level').split(',')[0], *tier_points[:5]]
    assert len(levels) == 6 and list(map(int, levels)) == sorted(set(map(int,levels)))
    lines.append(f"| {label(item)} | {forge.get('value')} | {'／'.join(levels)} |")
lines += ['', '## 工作台配方', '', '下面是品质 1 的材料和基础时间。每升一级品质，表中四种常规材料多消耗基础用量的 50%（游戏取整）；组件仍是 1 件。'
          '品质 6 再加 1 个传奇零件。点开工作台的配料页，可看你当前这档品质实际需要的数量。', '',
          '| 刀 | 品质 1 配料 | 基础时间 |', '|---|---|---:|']
def materials(r):
    return '、'.join(f"{label(e.get('name'))}×{e.get('count')}" for e in r.findall('ingredient') if int(e.get('count'))>0)
for item in ids:
    r = recipes[item]
    assert r.get('craft_area') == 'workbench' and r.get('count') == '1' and 'learnable' in r.get('tags').split(',')
    for ing in r.findall('ingredient'):
        k = ing.get('name')
        assert k in mod_items or k in stock_items
    scalable, legendary = r.findall('effect_group/passive_effect')
    assert scalable.attrib == {'name':'CraftingIngredientCount','level':'2,6','operation':'perc_add',
                                'value':'.5,2.5','tags':','.join(x.get('name') for x in r.findall('ingredient')[:4])}
    assert legendary.attrib == {'name':'CraftingIngredientCount','level':'6','operation':'base_add','value':'1','tags':'resourceLegendaryParts'}
    assert r.find("ingredient[@name='resourceLegendaryParts']").get('count') == '0'
    lines.append(f"| {label(item)} | {materials(r)} | {r.get('craft_time')} 秒 |")
lines += ['', '### 组件', '', '| 组件 | 配料 | 基础时间 |', '|---|---|---:|']
for item, r in recipes.items():
    if item in ids:
        continue
    assert r.get('craft_area') == 'workbench' and r.get('count') == '1' and 'learnable' not in r.get('tags')
    assert r.find('effect_group') is None
    lines.append(f"| {label(item)} | {materials(r)} | {r.get('craft_time')} 秒 |")
lines += ['', '## 六把刀的基础属性', '',
          '斜线前后分别是轻击／重击。伤害和体力是品质 1 的配置基础值；攻速是每分钟的配置值，不是实测挥击次数。'
          '护甲、命中部位、天赋和增益会改变最终伤害。品质 2～6 的基础对敌伤害分别提高 4%、8%、12%、16%、20%。', '',
          '| 刀 | 对敌伤害 | 体力消耗 | 基础攻速 | 触及距离 | 耐久（品质 1→6） | 对有机方块修正 |',
          '|---|---:|---:|---:|---:|---:|---:|']
stock_knife = stock_items['meleeWpnBladeT1HuntingKnife']
for item in ids:
    obj = mod_items[item]
    def val(stat, tag, operation='base_set', inherit=False):
        def test(x):
            return [e.get('value') for e in x.findall('effect_group/passive_effect')
                    if (e.get('name'), e.get('tags'), e.get('operation')) == (stat, tag, operation)]
        value, = test(obj) or (test(stock_knife) if inherit else [])
        return value
    def phases(stat, digits=None):
        values = [val(stat, t) for t in ('primary','secondary')]
        return '／'.join(values if digits is None else [f'{float(v):.{digits}f}' for v in values])
    reach = val('MaxRange','perkDeepCuts',inherit=True)
    durability = val('DegradationMax','perkDeepCuts').replace(',', '→')
    organic = float(val('DamageModifier','organic','perc_add',inherit=True))
    boost = val('EntityDamage','perkDeepCuts','perc_add')
    assert boost == '.04,.20'
    lines.append(f"| {label(item)} | {phases('EntityDamage')} | {phases('StaminaLoss')} | "
                 f"{phases('AttacksPerMinute',1)} | {float(reach):.2f} 米 | {durability} | +{organic:.0%} |")
lines += ['', '有机方块修正不是对丧尸的直接伤害加成。暴击、出血、潜行等仍按游戏和已学特长结算，不另给六把刀各加一套爆头倍率。', '',
          '本页与 V3.5.0 的配方、物品和两本杂志数据对照；不作为实机伤害或攻速实测。', '']
output = Path('docs/六把刀配方和属性.md')
if args.check:
    assert output.read_text(encoding='utf-8') == '\n'.join(lines), 'Regenerate the player guide from the source configs'
else:
    output.write_text('\n'.join(lines), encoding='utf-8')
