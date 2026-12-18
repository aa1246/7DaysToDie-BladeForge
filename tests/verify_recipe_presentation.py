"""Compare BladeForge's metadata and recycled recipe detail slots to stock V3.5."""
from pathlib import Path
from xml.etree import ElementTree as E
import re
import sys
base=Path(sys.argv[1])
mod=Path("BladeForge/Config")
stock=E.parse(base/"XUi_InGame/windows.xml")
panel=stock.find(".//window[@name='craftingInfoPanel']")
assert (panel.get("width"),panel.get("height"))==("603","392")
content=panel.find("./rect[@name='contentCraftingInfo']")
assert content.get('height')=='381'
ingredients=content.find("./rect[@name='ingredients']/grid")
assert ingredients.get("controller")=="IngredientList" and len(ingredients.findall("ingredient_row"))==5
assert len(content.findall("./grid[@name='itemActions']/item_action_entry"))==3
assert content.find(".//button[@name='showunlocksButton']").get("visible")=="{showunlockedbytab}"
assert E.parse(base/"XUi_InGame/templates.xml").find(".//ingredient_row/rect").get("controller")=="IngredientEntry"
patch=E.parse(mod/"XUi_InGame/windows.xml")
slot=patch.find(".//scrollview[@name='maryBladeIngredientScroll']/grid")
assert slot.get('controller')=='IngredientList'
rows=slot.findall("ingredient_row")
assert len(rows)==6 and slot.get('rows')=='7' and {e.get('name') for e in rows}==set("123456")
recipes={e.get('name'):len(e.findall('ingredient')) for e in E.parse(mod/"recipes.xml").iter('recipe')}
assert max(recipes.values())==len(rows)
prog=E.parse(mod/"progression.xml")
levels={}
for eg in prog.iter('effect_group'):
    row=eg.find("./requirement[@progression_name='craftingWorkstations']")
    passive=eg.find("./passive_effect[@name='RecipeTagUnlocked']")
    if row is not None and passive is not None:levels[passive.get("tags")]=int(row.get("value"))
render=Path('src/RecipeUnlockPresentation.cs').read_text()
assert dict((k,int(v)) for k,v in re.findall(r'"(\w+)"=>(\d+)',render))==levels
items=E.parse(mod/'items.xml')
parts='meleeWpnBladeT3MacheteParts'
props={x.get('name'):x.find("./property[@name='UnlockedBy']") for x in items.iter('item')}
props[parts]=next(e.find("property") for e in items.findall("append") if parts in e.get("xpath",""))
assert len(levels)==10
for k in levels:assert props[k].get('value')=="craftingBlades,craftingWorkstations"
print("Stock Ingredients/Unlock controls preserved; six ingredient rows and both magazine thresholds verified.")
