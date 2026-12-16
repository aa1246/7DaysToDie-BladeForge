"""Find stock classes with native biome-spawn evidence, not runtime wildness or kill proof."""
import json, re, sys
from pathlib import Path
from xml.etree import ElementTree as E
config,out=map(Path,sys.argv[1:])
classes=E.parse(config/"entityclasses.xml").getroot()
groups=E.parse(config/"entitygroups.xml").getroot()
spawns=E.parse(config/"spawning.xml").getroot()
allowed_exact=("animalStag","animalDoe","animalRabbit","animalChicken","animalBoar","animalWolf","animalCoyote","animalMountainLion","animalBear")
items={n.get("name"):n for n in classes.findall("entity_class") if n.get("name")}
def chain(name):
    seen=set()
    while name:
        if name in seen or name not in items: return None
        seen.add(name)
        node=items[name];yield node
        x=node.find("property[@name='Extends']")
        name=node.get("extends") or (x.get("value") if x is not None else None)
def group_members(node):
    result={x.get("name") for x in node.iter("entity") if x.get("name")}
    result.update(re.findall(r"\b(?:animal|zombie)[A-Za-z0-9_]+\b","\n".join(node.itertext())))
    return result
group_by_name={g.get("name"):group_members(g) for g in groups.iter("entitygroup") if g.get("name")}
biomes={}
for b in spawns.iter("biome"):
    for s in b.iter("spawn"):
        for key in ("entitygroup","group"):
            val=s.get(key)
            if val in group_by_name:biomes.setdefault(val,set()).add(b.get("name","unknown"))
relevant={"Class","Tags","EntityType","IsEnemyEntity","Faction","IsTamed","IsDomestic"}
def profile(name):
    chain_nodes=list(chain(name))
    props={}
    for n in chain_nodes:
        for e in n.findall("property"):
            if e.get("name") in relevant:
                props.setdefault(e.get("name"),{"value":e.get("value"),"source":n.get("name")})
    native_groups=sorted(g for g, members in group_by_name.items() if name in members and g in biomes)
    return {"class":name,"parents":[x.get("name") for x in chain_nodes[1:]],"class_properties":props,
            "native_biome_groups":{g:sorted(biomes[g]) for g in native_groups}}
profiles={n:profile(n) for n in allowed_exact if n in items}
negatives={n:profile(n) for n in items if n.startswith("animal") and any(s in n.lower() for s in ("template","zombie","vulture","dire","snake"))}
assert len(profiles)>=5 and any(p["native_biome_groups"] for p in profiles.values()),"incomplete stock natural spawn evidence"
d={"scope":"Offline classes and native biome names only; not a runtime ownership/authority or taming check.",
   "stock_candidates":profiles,"excluded_or_requires_separate_policy":negatives}
out.write_text(json.dumps(d,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
for x in profiles.values(): print(x["class"],x["class_properties"],x["native_biome_groups"])
print("Excluded from initial candidate roster:",sorted(negatives))
