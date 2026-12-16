import json, sys
d=json.load(open(sys.argv[1],encoding="utf-8-sig"))
print("Passive stat enum ids:",d["passiveIds"])
for r in d["queries"]:
    print("QUERY",r["type"],r["method"],r["queryOffset"],r["candidateEnums"],r["tagFields"],r["namedContext"])
for r in d["dispatch"]:
    if len(r["dispatch"]):print("DISPATCH",r["type"],r["method"],r["parameters"],r["dispatch"][:35])
