import json, re, sys
from pathlib import Path
from xml.etree import ElementTree as X
cfg, native, output = map(Path,sys.argv[1:])
j=json.loads(native.read_text())
matches=[]
want={"SpawnEntity","RemoveEntity","AddEntity","UnloadEntity","Read","CreateEntity","Spawn","ApplyDamage","damageEntityLocal","DamageEntity","ProcessDamageResponse","ProcessDamageResponseLocal","Hit","hitTarget","FireProjectile","OnCollisionEnter","onImpact","fireShot","Raycast"}
for m in j["methods"]:
    t,n=m["type"],m["method"]
    if ((t.startswith(("World","EntitySpawner","Biome","SpawnManager","EntityFactory")) and re.search(r"Spawn|RemoveEntity|AddEntity|ReadEntity|UnloadEntity|CreateEntity",n,re.I)) or (t in ("EntityAlive","ItemActionAttack","ItemActionDynamic","NetPackageEntitySpawn","NetPackageEntityRemove") and n in want)) or re.search(r"^ItemActionRanged|^Projectile|^EntityAnimal|^NetPackageRangeCheckDamage|^AIDirector",t) and re.search(r"Hit|Damage|Spawn|Projectile|^Read$|^Write$|Collision|Impact|Shoot|fireShot|Execute|ProcessPackage",n,re.I):
        keep=[a for a in m["calls"] if re.search(r"Damage|Spawn|Remove|Entit.*(?:Add|Get|Register)|Health|Projectile|Hit|Read|Write|IsRemote|IsServer",a["type"]+"."+a["method"],re.I)]
        if keep:
            matches.append({**m,"calls":keep[:65]})
assert any(x["type"]=="EntityAlive" and x["method"]=="DamageEntity" for x in matches)
root=X.parse(cfg/"entityclasses.xml").getroot()
classes={n.get("name"):n for n in root.iter("entity_class") if n.get("name")}
def lineage(ident):
    seq=[]
    while ident and ident in classes:
        if ident in seq: raise ValueError("cycle")
        seq.append(ident)
        e=classes[ident]
        ident=e.get("extends") or next((p.get("value") for p in e.findall("property") if p.get("name")=="Extends"),None)
    return seq
def props(ident):
    flat={}
    for key in reversed(lineage(ident)):
        flat.update({p.get("name"):p.get("value") for p in classes[key].findall("property")})
    return flat
geom=X.parse(cfg/"spawning.xml").getroot()
spawn_refs={el.get("entitygroup") for el in geom.iter("spawn") if el.get("entitygroup")}
groups=X.parse(cfg/"entitygroups.xml").getroot()
hits={}
from collections import Counter
print("Config shape:",root.tag,len(classes),geom.tag,groups.tag,Counter(e.tag for e in groups), "Spawn refs sampled:", sorted(spawn_refs)[:40])
all_context={}
for e in groups:
    k=e.get("name")
    if not k:continue
    ids={a.get("name") for a in e.iter("entity") if a.get("name") in classes}
    for ln in (e.text or "").splitlines():
        words=[n for n in re.findall(r"[a-zA-Z_]\w*",ln) if n in classes]
        ids.update(words)
    for k2 in sorted(ids):
        ps=props(k2)
        if not ("animal" in k2.lower() or "animal" in (ps.get("Class") or "").lower()):continue
        rec=all_context.setdefault(k2,{"lineage":lineage(k2),"class":ps.get("Class"),"tags":ps.get("Tags"),"groups":[]})
        rec["groups"].append(k)
        if k in spawn_refs:hits[k2]=rec
report={"gameplayTested":False,"productionEnabled":False,"known":matches,"nativeLifecycleEnums":j["enums"],"biomeSpawnGroupCount":len(spawn_refs),"animalClassCandidates":hits,"animalGroupCoverage":all_context,"note":"Class membership is a candidate allowlist, not evidence of this object's actual origin."}
output.write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
for m in matches:
    if m["type"] in ("EntityAlive","World","WorldBase","EntityFactory","NetPackageRangeCheckDamageEntity") or any(c["method"] in ("SetSpawnerSource","SpawnEntityInWorld","damageEntityLocal","ApplyLocalBodyDamage","set_Health") for c in m["calls"]):
        print(m["type"],m["method"],m["parameters"],[(c["offset"],c["type"],c["method"]) for c in m["calls"] if c["method"] in ("SetSpawnerSource","SpawnEntityInWorld","OnEntityLoaded","OnEntityUnload","RemoveEntity","GetEntity","ApplyLocalBodyDamage","DamageEntity","damageEntityLocal","ProcessDamageResponseLocal","set_Health","get_Health","ProcessDamageResponse")])
print("Natural biome group references:",len(spawn_refs),"animal classes from those groups:",hits)
print("Animal groups including non-biome refs:",all_context)
print("Native lifecycle enums:",j["enums"])
