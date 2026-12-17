"""Check vanilla ToolCategory fields used for corpse eligibility."""
from pathlib import Path
import sys
from xml.etree import ElementTree as ET

root = ET.parse(Path(sys.argv[1]) / "items.xml").getroot()
for name, multiplier in {
    "meleeWpnBladeT0BoneKnife": 4.5,
    "meleeWpnBladeT1HuntingKnife": 5.0,
    "meleeWpnBladeT3Machete": 4.7,
}.items():
    item = root.find(f"./item[@name='{name}']")
    assert item is not None, name
    for mode in ("Action0", "Action1"):
        row = item.find(f"./property[@class='{mode}']/property[@class='ToolCategory']/property[@name='Butcher']")
        assert row is not None and float(row.get("value")) == 0 and float(row.get("param1")) == multiplier, (name, mode)
    assert item.findall("./effect_group/passive_effect[@name='HarvestCount'][@tags='butcherHarvest']"), name
print("Verified 3 stock blades, both action slots, distinct damage and resource-yield properties.")
