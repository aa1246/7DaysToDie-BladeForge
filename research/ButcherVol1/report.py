import json, re, sys
from pathlib import Path
from xml.etree import ElementTree as X
cfg, native, output = map(Path,sys.argv[1:])
j=json.loads(native.read_text())
matches=[]
want={"SpawnEntity","RemoveEntity","AddEntity","UnloadEntity","Read","CreateEntity","Spawn","ApplyDamage","damageEntityLocal","DamageEntity","ProcessDamageResponse","ProcessDamageResponseLocal","Hit","hitTarget","FireProjectile","OnCollisionEnter","onImpact","fireShot","Raycast"}
for m in j["methods"]:
    t,n=m["type"],m["method"]
    if t in ("World","WorldBase","WorldEntitySpawner","EntityFactory","GameManager","EntityAlive","ItemActionAttack","ItemActionDynamic","NetPackageEntitySpawn","NetPackageEntityRemove") and n in want or re.search(r"^ItemActionRanged|^Projectile|^EntityAnimal|^NetPackageRangeCheckDamage|^AIDirector",t) and re.search(r"Hit|Damage|Spawn|Projectile|^Read$|^Write$|Collision|Impact|Shoot|fireShot|Execute|ProcessPackage",n,re.I):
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
for e in groups.iter("entitygroup"):
    k=e.get("name")
    if k not in spawn_refs:continue
    ids={a.get("name") for a in e.iter("entity") if a.get("name") in classes}
    for ln in (e.text or "").splitlines():
        name=ln.strip().split(",",1)[0].strip()
        if name in classes: ids.add(name)
    for k2 in sorted(ids):
        ps=props(k2)
        if not ("animal" in k2.lower() or "animal" in (ps.get("Class") or "").lower()):continue
        rec=hits.setdefault(k2,{"lineage":lineage(k2),"class":ps.get("Class"),"tags":ps.get("Tags"),"groups":[]})
        rec["groups"].append(k)
report={"gameplayTested":False,"productionEnabled":False,"known":matches,"biomeSpawnGroupCount":len(spawn_refs),"animalClassCandidates":hits,"note":"Class membership is a candidate allowlist, not evidence of this object's actual origin."}
output.write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
for m in matches:
    print(m["type"],m["method"],m["parameters"],[(c["offset"],c["type"],c["method"]) for c in m["calls"][:22]])
print("Natural biome group references:",len(spawn_refs),"animal classes from those groups:",hits)
