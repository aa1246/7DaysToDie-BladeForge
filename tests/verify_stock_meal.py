"""Check the food allowlist against original Steam V3.5 items and the native digestion pipeline."""
import re
import sys
from pathlib import Path
from xml.etree import ElementTree as E
root = Path(__file__).resolve().parents[1]
original = Path(sys.argv[1])
source=(root/"src/ButcherMealRules.cs").read_text().split("Cooked = ",1)[1].split("};",1)[0]
meals = re.findall(r'"(food\w+)"',source)
assert len(meals)==len(set(meals))==12
items=E.parse(original/"items.xml")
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
cooldown=E.parse(root/"BladeForge/Config/buffs.xml").find("./append/buff")
assert cooldown.get("hidden")=="true" and cooldown.find("duration").get("value")=="120"
assert cooldown.find("stack_type").get("value")=="ignore" and not list(cooldown.iter("effect_group"))
print(f"{len(meals)} exact native cooked-meal additions and stock digestion verified")
