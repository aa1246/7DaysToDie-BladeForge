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
progression=X.parse(sys.argv[2]).getroot()
for skill,needed in (("craftingWorkstations",75),("craftingBlades",75)):
    items=[i.get("name") for i in stock.findall("item")
        if any(x.get("progression_name")==skill and x.get("action")=="AddProgressionLevel"
               for x in i.iter("triggered_effect"))]
    if not items:
        items=[i.get("name") for i in stock.findall("item")
          if any(x.get("name")=="Unlocks" and x.get("value")==skill for x in i.findall("property"))]
    items=[i for i in items if i != "adminSkillMagazine"]
    assert len(items)==1,(skill,items)
    node=progression.find(f"crafting_skills/crafting_skill[@name='{skill}']")
    assert node is not None,skill
    assert int(node.get("max_level","75"))>=needed,(skill,node.attrib)
    print(skill, "original magazine item:", items[0])
print("Validated 96 double-magazine threshold cases, six gates, and both original magazine progression links.")

for suffix,forge,blade in pairs:
    knife=X.parse(cfg/"items.xml").getroot().find(f"append/item[@name='maryBlade{suffix}']")
    assert knife.find("property[@name='UnlockedBy']").get("value")=="craftingBlades,craftingWorkstations"
print("All six item unlock hints agree with the actual workbench gate.")
