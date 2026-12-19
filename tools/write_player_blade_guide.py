"""Generate the current recipe guide from native and mod XML."""
import argparse,csv
from pathlib import Path
from xml.etree import ElementTree as X
p=argparse.ArgumentParser(description=__doc__)
p.add_argument('stock',type=Path)
p.add_argument('--check',action='store_true')
a=p.parse_args()
cfg=Path('BladeForge/Config')
def labels(path):
 with path.open(encoding='utf-8-sig',newline='') as f:return {r['Key']:r['schinese'] for r in csv.DictReader(f)}
names=labels(a.stock/'Localization.csv')|labels(cfg/'Localization.csv')
prog=X.parse(cfg/'progression.xml').find('append')
rs={x.get('name'):x for x in X.parse(cfg/'recipes.xml').iter('recipe')}
gates={g.find("passive_effect[@name='RecipeTagUnlocked']").get('tags'):g.find('requirement').get('value') for g in prog.findall('effect_group')}
weapons=[x.get('item') for x in prog.findall('display_entry') if x.get('has_quality')!='false']
items={x.get('name'):x for x in X.parse(cfg/'items.xml').iter('item')}
part='meleeWpnBladeT3MacheteParts'
assert len(weapons)==9
L=['# 九把进阶刀的配方和属性','',
   '原版猎刀在《刀剑客》11 解锁，砍刀在 36 解锁。两者之间可以做四把锻铁刀。到 36 时可以在砍刀和库克里之间选，之后还有四把各有专长的锻钢刀。','',
   '## 工作台解锁进度','',
   '两本杂志都要达标，均以 75 为上限。工作台在《锻造指南》10 解锁，每把刀的锻造门槛固定。继续读《刀剑客》就能提升可制作品质，无需给「深度刀伤」加点。','',
   '| 刀 | 《锻造指南》 | 《刀剑客》品质 1／2／3／4／5／6 |','|---|---:|---|']
for x in prog.findall('display_entry'):
 key=x.get('item')
 if key in weapons:L.append(f"| {names[key]} | {gates[key]} | {x.get('unlock_level').replace(',','／')} |")
L+=['','前四把刀在《刀剑客》39、48、56、65 就能分别做出品质 6。继续读到 75 也会保留最高品质。原版砍刀的六档进度与库克里相同，但库克里另需《锻造指南》25。','',
    '## 刀系零件','',
    '前四把刀只用锻铁和常见辅料。砍刀与五把锻钢刀用的「刀系零件」就是原来的砍刀零件，武器战利品和旧库存里的都能用。'
    '读到《锻造指南》25 和《刀剑客》36 后，也能消耗锻钢×4、机械零件×2、机油×1，在工作台花 30 秒做 1 个。','',
    '## 工作台配方（品质 1）','',
    '品质 1～6 的普通材料分别按下表的 1～6 倍计算，品质 6 另需 1 个传奇零件。制作时间以工作台显示为准。','',
    '| 刀 | 配料 | 基础时间 |','|---|---|---:|']
for key in weapons:
 r=rs[key]
 material='、'.join(f"{names[i.get('name')]}×{i.get('count')}" for i in r.findall('ingredient') if int(i.get('count'))>0)
 L.append(f"| {names[key]} | {material} | {r.get('craft_time')} 秒 |")
L+=['','原版砍刀品质 1 消耗刀系零件×1、锻钢×10、木头×10、胶带×3，基础时间为 60 秒。','',
    '## 战利品','',
    '下表为原版武器战利品中有机会抽到各刀的搜刮阶段。它与杂志进度分开计算，达到阶段不保证开出武器。品质和随机属性沿用原版规则。','',
    '| 搜刮阶段 | 可抽到的刀 |','|---|---|',
    '| 30～107 | 萨克斯刀、日式短刀、开山刀、鲍伊刀，共用猎刀池的一份权重 |',
    '| 88 起 | 库克里，抽取权重为同池砍刀的一半 |',
    '| 146 起 | 唐风横刀、弧背猎刀、锯背长刀、宽刃斩刀，共用后期抽取机会 |','',
    '## 基础属性','',
    '表中依次为轻击／重击，攻速单位是每分钟攻击次数。伤害按品质 1、无随机加成、无配件和人物增益计算。作为对照，原版猎刀伤害为 12／36，砍刀为 25／50，砍刀耗体为 16／32.7。','',
    '| 刀 | 对敌伤害 | 体力消耗 | 攻速 | 对敌距离 | 耐久 Q1→Q6 | 有机方块修正 |','|---|---:|---:|---:|---:|---:|---:|']
for key in weapons:
 g=items[key].find('effect_group')
 def val(stat,tag,op='base_set'):
  values=[p.get('value') for p in g.findall('passive_effect') if p.get('name')==stat and p.get('operation')==op and tag in p.get('tags','').split(',')]
  assert len(values)==1, (key,stat,tag,values)
  return values[0]
 def lh(stat):
  v=[val(stat,phase) for phase in ('primary','secondary')]
  return '／'.join(v)
 dur=val('DegradationMax','perkDeepCuts').replace(',','→')
 organic=float(val('DamageModifier','organic','perc_add'))
 L.append(f"| {names[key]} | {lh('EntityDamage')} | {lh('StaminaLoss')} | {lh('AttacksPerMinute')} | {float(val('MaxRange','perkDeepCuts')):.2f} 米 | {dur} | +{organic*100:g}% |")
L+=['','## 怎么选','',
    '- 萨克斯刀屠宰时磨损降低 15%。日式短刀最省体力，距离也最短。',
    '- 开山刀适合隔开身位。鲍伊刀的刃稍短，换来更高的单击伤害和耐久。',
    '- 库克里比砍刀每次轻击省 1 点体力、重击省 2.7 点，单击伤害略低。',
    '- 唐风横刀兼顾距离与攻速。弧背猎刀适合伏击，对未警觉的目标发动蹲伏攻击能获得额外伤害。',
    '- 锯背长刀的攻击距离最远。宽刃斩刀单次重击伤害最高，也最耗体力。','',
    '实际伤害还会受品质、随机属性、天赋、命中部位和护甲影响。有机方块修正只影响对应方块。以上数值按 Steam PC V3.5.0 配置核对，尚未实机测试。','']
out=Path('docs/九把进阶刀配方和属性.md')
v='\n'.join(L)
if a.check:assert out.read_text(encoding='utf-8')==v
else:out.write_bytes(v.encode('utf-8'))
