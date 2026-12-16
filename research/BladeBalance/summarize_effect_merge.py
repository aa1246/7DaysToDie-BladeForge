import json, sys
d=json.load(open(sys.argv[1],encoding="utf-8-sig"))
rows=d["methods"]
def relevant(x):
    t,m=x["type"],x["method"]
    return (
        any(s in t for s in ("ItemsFromXml","EffectsFromXml")) or
        "ItemClass" in t and any(s in m.lower() for s in ("load","clone","effect","initialize","read","copy")) or
        ("MinEffect" in t or "EffectGroup" in t) and any(s in m.lower() for s in ("read","clone","parse","copy","merge","append","add","effects")) or
        "ItemActionDynamic" in t and any("EffectManager" in c["target"] for c in x["calls"])
    )
for x in filter(relevant,rows):
    print(".".join((x["type"],x["method"])),x["parameterNames"], x["calls"][:24],x["collectionCalls"][:12])
