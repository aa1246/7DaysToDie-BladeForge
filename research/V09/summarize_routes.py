import json,sys
d=json.load(open(sys.argv[1],encoding="utf-8-sig"))
r=d["review"]
for row in r:
    m=row["method"].lower()
    wanted="damageresponse" in m or m in {"hit","hittarget","damageentity","spawnentityinworld","removeentity","addentity","loadentity","unloadentity","get_health","set_health","resolvehit","executeaction"}
    if not wanted:continue
    print(f'{row["type"]}.{row["method"]}',row["parameters"],row["calls"][:28])
assert any(x["type"]=="EntityAlive" and x["method"]=="DamageEntity" for x in r)
assert any(x["type"]=="World" and x["method"]=="SpawnEntityInWorld" for x in r)
