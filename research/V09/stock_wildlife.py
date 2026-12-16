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
    result={value for x in node.iter() if x.tag.lower() in {"e","entity"}
            if (value:=x.get("n") or x.get("name"))}
    result.update(re.findall(r"\b(?:animal|zombie)[A-Za-z0-9_]+\b","\n".join(node.itertext())))
    return result
assert group_members(E.fromstring('<entitygroup><e n="animalRabbit" p="5"/><entity name="animalStag"/></entitygroup>'))=={"animalRabbit","animalStag"}
group_nodes={g.get("name").casefold():g for g in groups.iter() if g.tag.lower()=="entitygroup" and g.get("name") and (len(g) or (g.text or "").strip())}
group_by_name={g:group_members(node) for g,node in group_nodes.items()}
def nested_groups(node):
    for x in node.iter():
        if x is node: continue
        if x.tag.lower() in {"entitygroup","group","groupref","entitygroupref","entity"}:
            for key in ("name","ref","group","entitygroup"):
                value=x.get(key,"").casefold()
                if value in group_by_name: yield value
    # Current lists can mix literal entity names with other group identifiers.
    for token in re.findall(r"\b[A-Za-z_][A-Za-z0-9_]*\b","\n".join(node.itertext())):
        n=token.casefold()
        if n in group_by_name:yield n
group_children={g:set(nested_groups(node))-{g} for g,node in group_nodes.items()}
def expand(g):
    found=set();visited=set();todo=[g]
    while todo:
        curr=todo.pop()
        if curr in visited:continue
        visited.add(curr);found.update(group_by_name[curr]);todo.extend(group_children[curr])
    return {v.casefold() for v in found}
expanded={g:expand(g) for g in group_by_name}
biomes={}
for region in spawns.iter():
    if region.tag.lower() not in {"biome","biomespawn","spawnbiome"}:continue
    label=region.get("name",region.get("biome","unknown"))
    for s in region.iter():
        for key in ("entitygroup","group","name","ref"):
            val=s.get(key,"").casefold()
            if val in group_by_name:biomes.setdefault(val,set()).add(label)
print("Stock parser shape:",classes.tag,groups.tag,spawns.tag,"stock animal class count",sum(x.lower().startswith("animal") for x in items),"group count",len(group_nodes),"biome groups",len(biomes))
print("Representative biome nodes",[(x.tag,sorted(x.attrib)) for x in list(spawns.iter())[:8]])
relevant={"Class","Tags","EntityType","IsEnemyEntity","Faction","IsTamed","IsDomestic"}
def profile(name):
    chain_nodes=list(chain(name))
    props={}
    for n in chain_nodes:
        for e in n.findall("property"):
            if e.get("name") in relevant:
                props.setdefault(e.get("name"),{"value":e.get("value"),"source":n.get("name")})
    native_groups=sorted(g for g, members in expanded.items() if name.casefold() in members and g in biomes)
    return {"class":name,"parents":[x.get("name") for x in chain_nodes[1:]],"class_properties":props,
            "native_biome_groups":{g:sorted(biomes[g]) for g in native_groups}}
profiles={n:profile(n) for n in allowed_exact if n in items}
negatives={n:profile(n) for n in items if n.startswith("animal") and any(s in n.lower() for s in ("template","zombie","vulture","dire","snake"))}
assert len(profiles)>=5,"incomplete stock animal identification"
assert all(profiles[k]["native_biome_groups"] for k in ("animalStag","animalRabbit")), "Expected both pinned stock animals in native biome lists"
d={"scope":"Offline classes and native biome names only; not a runtime ownership/authority or taming check.",
   "stock_candidates":profiles,"excluded_or_requires_separate_policy":negatives}
out.write_text(json.dumps(d,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
for x in profiles.values(): print(x["class"],x["class_properties"],x["native_biome_groups"])
print("Excluded from initial candidate roster:",sorted(negatives))
