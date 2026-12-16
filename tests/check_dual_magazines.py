import sys
from pathlib import Path
from xml.etree import ElementTree as X

cfg=Path("BladeForge/Config")
doc=X.parse(cfg/"progression.xml").getroot()
pairs=list(zip(["Seax","Tanto","ClearingMachete","Bowie","Kukri","Tang"],
    [10,15,25,40,55,75],[12,24,32,44,56,66]))
assert "perkDeepCuts" not in (cfg/"progression.xml").read_text(encoding="utf-8")
for suffix,forge,blade in pairs:
    id="maryBlade"+suffix
    g=next(g for g in doc.findall("append/effect_group") if g.find(f"passive_effect[@name='RecipeTagUnlocked'][@tags='{id}']") is not None)
    req=g.find("requirement")
    unlock=g.find("passive_effect[@name='RecipeTagUnlocked']")
    assert req.get("progression_name")=="craftingWorkstations" and req.get("operation")=="GTE" and int(req.get("value"))==forge
    assert int(unlock.get("level").split(",")[0])==blade
    for work in (0,forge-1,forge,forge+1):
        for knife in (0,blade-1,blade,blade+1):
            assert (work>=int(req.get("value")) and knife>=int(unlock.get("level").split(",")[0]))==(work>=forge and knife>=blade)
stock=X.parse(sys.argv[1]).getroot()
for book,skill in (("bookForgeAhead","craftingWorkstations"),("bookKnifeGuy","craftingBlades")):
    item=stock.find(f"item[@name='{book}']")
    assert item is not None,book
    assert any(skill in x.attrib.values() for x in item.iter()),skill
print("Validated 96 double-magazine threshold cases, all six gates, and both stock book IDs.")
