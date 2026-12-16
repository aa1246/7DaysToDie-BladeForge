"""Narrow stock scope evidence: never infer effect-group merge or a runtime value."""
from pathlib import Path
from xml.etree import ElementTree as E
import json, sys

target={"AttacksPerMinute","EntityDamage","StaminaLoss"}
stock_ids=("meleeWpnBladeT1HuntingKnife","meleeWpnBladeT3Machete")
moves={"primary","secondary"}

def reqs(node):
    return [{a:b for a,b in n.attrib.items() if a in ("name","operation","value","tags","cvar","progression_name","target")}
            for n in node.findall("requirement")]
def get_fields(item):
    out=[]
    for i,group in enumerate(item.findall("effect_group")):
        for effect in group.findall("passive_effect"):
            if effect.get("name") not in target:continue
            out.append({"group_index":i,"group_name":group.get("name"),"group_scope":{k:v for k,v in group.attrib.items() if k!="name"},
                "group_requirements":reqs(group),"effect_requirements":reqs(effect),
                **{k:v for k,v in effect.attrib.items() if k in ("name","operation","value","tags","tier","level")}})
    return out
def pick(root,key):
    found=[n for n in root.findall("item") if n.get("name")==key]
    if len(found)!=1:raise ValueError(f"Expected exactly one item {key}")
    if found[0].find("property[@name='Extends']") is not None:raise ValueError(f"Unexpected stock parent: {key}")
    return get_fields(found[0])
def overlay_fields(x):
    parent=x.find("property[@name='Extends']")
    if parent is None or parent.get("value")!=stock_ids[0]:return None
    return get_fields(x)
def is_phase(row,phase):
    tags=set(filter(None,row.get("tags","").split(",")))
    return phase in tags or not tags & moves
def check_synthetic():
    x=E.fromstring('<item><effect_group name="sample"><requirement name="block"/><passive_effect name="AttacksPerMinute" operation="base_add" value="-4" tags="secondary"><requirement name="inner"/></passive_effect></effect_group></item>')
    a=get_fields(x)[0];assert a["group_requirements"]==[{"name":"block"}]
    assert a["effect_requirements"]==[{"name":"inner"}]
    assert is_phase(a,"secondary") and not is_phase(a,"primary")
    assert is_phase({"tags":"perkDeepCuts"},"primary") and is_phase({"tags":"perkDeepCuts"},"secondary")
    assert get_fields(E.fromstring("<item/>"))==[]
check_synthetic()
root=E.parse(sys.argv[1]).getroot()
mod=E.parse("BladeForge/Config/items.xml").getroot()
stock={id:pick(root,id) for id in stock_ids}
mod_fields={x.get("name"):j for x in mod.findall("append/item") if (j:=overlay_fields(x)) is not None}
assert len(mod_fields)==6
issues=[]
for key,fields in mod_fields.items():
    for f in stock[stock_ids[0]]:
        if f.get("operation") not in ("base_add","perc_add"):continue
        for phase in moves:
            if not is_phase(f,phase):continue
            if any(x["name"]==f["name"] and x.get("operation")=="base_set" and is_phase(x,phase) for x in fields):
                issues.append({"weapon":key,"phase":phase,"competing_stock_row":f})
report={"kind":"static scoped declarations, overlap is not merge proof","gameplayTested":False,"stock":stock,"potential_inherited_rows":issues}
Path(sys.argv[2]).write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
for key,rows in stock.items():
    print(key)
    for row in rows:print(row)
print("Potential inherited modifier rows:",len(issues))
