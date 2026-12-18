"""Check native food tags and the V3.5 digestion pipeline."""
import sys
from pathlib import Path
from xml.etree import ElementTree as E
root = Path(__file__).resolve().parents[1]
original = Path(sys.argv[1])
items=E.parse(original/"items.xml")
meals=("foodGrilledMeat","foodMeatStew","foodBaconAndEggs","foodCropYuccaFruit","foodRawMeat")
for name in meals:
    assert "food" in items.find(f"./item[@name='{name}']/property[@name='Tags']").get('value').split(',')
assert "food" not in items.find("./item[@name='drinkJarBeer']/property[@name='Tags']").get('value').split(',')
for name in meals:
    stock=items.find(f"./item[@name='{name}']")
    events=stock.findall("./effect_group/triggered_effect[@trigger='onSelfPrimaryActionEnd']")
    additions=[e for e in events if e.get("cvar")=="$foodAmountAdd"]
    assert len(additions)==1 and additions[0].get("action")=="ModifyCVar"
    assert additions[0].get("operation")=="add" and float(additions[0].get("value"))>0
    assert any(e.get("action")=="AddBuff" and "buffProcessConsumables" in e.get("buff","").split(",") for e in events)
buffs=E.parse(original/"buffs.xml")
process=buffs.find("./buff[@name='buffProcessConsumables']")
assert any(e.get("action")=="AddBuff" and e.get("buff")=="buffHealFood" for e in process.iter("triggered_effect"))
native=buffs.find("./buff[@name='buffHealFood']")
assert native.find("display_value").get("value")=="$foodAmountAdd"
assert any(e.get("action")=="ModifyStats" and e.get("stat")=="food" and e.get("operation")=="add" for e in native.iter("triggered_effect"))
cfg=E.parse(root/"BladeForge/Config/buffs.xml")
assert cfg.find(".//buff[@name='buffMaryBladeButcherMealCooldown']") is None
assert cfg.find(".//buff[@name='buffMaryBladeButcherMealRemoteV2']").get("hidden")=="true"
progression=E.parse(root/"BladeForge/Config/progression.xml")
rules=[g for g in progression.iter('effect_group') if g.find("passive_effect[@name='EntityDamage'][@value='0.10'][@tags='melee']") is not None]
assert len(rules)==1
assert {e.get('progression_name') for e in rules[0].findall("requirement[@name='ProgressionLevel']")}=={f"perkMaryBladeButcher{i:02d}" for i in range(1,7)}
print("Native food tags and digestion rules verified; no meal cooldown; seven-volume melee set gate present.")

gate = {r.get("tags"):r.attrib for r in rules[0].findall("requirement[@name='ItemHasTags']")}
assert gate == {
    'melee,weapon': dict(name='ItemHasTags', tags='melee,weapon', has_all_tags='true'),
    'tool,turretMelee,ranged': dict(name='ItemHasTags', tags='tool,turretMelee,ranged', invert='true'),
}
def tags(name):
    i=items.find(f"./item[@name='{name}']")
    return set(i.find("./property[@name='Tags']").get('value').split(','))
def eligible(t):
    return {'melee','weapon'} <= t and not (t & {'tool','turretMelee','ranged'})
for name in ('meleeWpnBladeT1HuntingKnife','meleeWpnSpearT0StoneSpear','meleeWpnClubT0WoodenClub','meleeWpnKnucklesT1IronKnuckles'):
    assert eligible(tags(name)), name
for name in ('meleeHandPlayer','meleeToolRepairT0StoneAxe','meleeToolTorch','gunBotT1JunkSledge','gunHandgunT1Pistol'):
    assert not eligible(tags(name)), name
cost=(root/'src/ButcherAttackCost.cs').read_text()
# Ranged can feed volume I; it must never enter the set's nutrition charge.
assert 'typeof(ItemActionRanged)?RangedMethod:ChargeMethod' in cost
observe=cost.split('static void ObserveAttack',1)[1].split('static void Charge',1)[0]
assert 'ButcherOpening.Attack(p)' in observe and 'Stats' not in observe and 'Charge(' not in observe
assert 'Parse("melee,weapon")' in cost and 'Parse("tool,turretMelee,ranged")' in cost
assert 'weapon.HasAllTags(MeleeWeapon)' in cost and 'weapon.HasAnyTags(Excluded)' in cost
print("Melee weapon gate matches stock weapon/tool/fist/ranged tags on both nutrition and damage.")
