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
L=['# 九把进阶刀：配方和属性','',
   '先用砍刀，再升级。品质 1 砍刀需要《刀剑客》进度 36、砍刀零件 1、锻钢 10、木头 10、胶带 3。下面九把刀都要更高的杂志进度、更多的刀系零件和材料。','',
   '## 解锁','',
   '在工作台制作。两本杂志都要达标，不用给「深度刀伤」加点。《锻造指南》是每把刀的固定门槛；继续读《刀剑客》逐档升品质。','',
   '| 刀 | 《锻造指南》 | 《刀剑客》品质 1／2／3／4／5／6 |','|---|---:|---|']
for x in prog.findall('display_entry'):
 key=x.get('item')
 if key in weapons:L.append(f"| {names[key]} | {gates[key]} | {x.get('unlock_level').replace(',','／')} |")
L+=['','## 刀系零件','',
    '武器箱里掉的「刀系零件」就是原先的砍刀零件，之前捡到的也能用，不用换成新物品。也可以在工作台制造：'
    '锻钢×4、机械零件×2、机油×1，30 秒做 1 个；《锻造指南》25、《刀剑客》40。旧的粗坯、猎刀组件、重刃组件和横刀组件已移除。零件使用新的原创图标，旧库存不受影响。','',
    '## 工作台配方（品质 1）','',
    '每种材料随着品质 1～6 按基础用量的 1～6 倍计算，品质 6 再加 1 个传奇零件。时间为配方基础时间，实际以工作台显示为准。','',
    '| 刀 | 配料 | 时间 |','|---|---|---:|']
for key in weapons:
 r=rs[key]
 material='、'.join(f"{names[i.get('name')]}×{i.get('count')}" for i in r.findall('ingredient') if int(i.get('count'))>0)
 L.append(f"| {names[key]} | {material} | {r.get('craft_time')} 秒 |")
L+=['','## 战利品','','后期武器战利品可以开出这九把刀。沿用游戏的阶段和随机品质规则，最高可到品质 6（受世界设置限制）。同品质也可能有不同的伤害、攻速、体力消耗和耐久；随机属性加在该品质自身的数值上。','','## 基础属性','',
    '轻击／重击放在一起。伤害、攻速、触及距离、耐久和有机方块修正都是配置值；攻速按每分钟的配置值表示，不是实测挥刀次数。'
    '九把刀的对敌伤害按砍刀同品质对照调整：即使新刀没抽到伤害加成，其轻击、重击也不低于同品质、无配件和人物增益的最高随机砍刀。品质伤害增长沿用砍刀的曲线。原有体力基础成本、磨损、配方成本与解锁不变。','',
    '| 刀 | 对敌伤害 | 体力消耗 | 攻速 | 对敌距离 | 耐久 Q1→Q6 | 有机方块修正 |','|---|---:|---:|---:|---:|---:|---:|']
for key in weapons:
 g=items[key].find('effect_group')
 def val(stat,tag,op='base_set'):
  return g.find(f"passive_effect[@name='{stat}'][@tags='{tag}'][@operation='{op}']").get('value')
 def lh(stat,places=None):
  v=[val(stat,phase) for phase in ('primary','secondary')]
  return '／'.join(v if places is None else [f'{float(x):.{places}f}' for x in v])
 dur=val('DegradationMax','perkDeepCuts').replace(',','→')
 organic=float(val('DamageModifier','organic','perc_add'))
 L.append(f"| {names[key]} | {lh('EntityDamage')} | {lh('StaminaLoss')} | {lh('AttacksPerMinute',1)} | {float(val('MaxRange','perkDeepCuts')):.2f} 米 | {dur} | +{organic:.0%} |")
L+=['','- **弧背猎刀：**轻击快，对尚未警觉的目标发动蹲伏攻击时，潜行加成更高。','- **锯背长刀：**触及最远，清理有机方块也更快。','- **宽刃斩刀：**重击基础伤害最高，出手慢、最耗体力。','',
    '伤害最终仍受天赋、部位、护甲和临时状态影响。有机方块修正不是对丧尸的伤害加成。三把新刀为自定义游戏网格、材质与图标，挥击仍使用游戏的刀系动作。','',
    '源配置和 V3.5.0 的砍刀配方已离线核对；未进游戏测手感。','']
out=Path('docs/九把进阶刀配方和属性.md')
v='\n'.join(L)
if a.check:assert out.read_text(encoding='utf-8')==v
else:out.write_text(v,encoding='utf-8')
