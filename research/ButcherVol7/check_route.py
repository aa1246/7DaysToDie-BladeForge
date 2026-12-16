import json, sys
d=json.load(open(sys.argv[1],encoding="utf-8-sig"))
m=d["methods"]
def find(t,n): return [x for x in m if x["type"]==t and x["method"].lower()==n.lower()]
def edges(t,n,dt,dn):
    out=[]
    for x in find(t,n):
        for c in x["calls"]:
            if c["type"]==dt and c["method"].lower()==dn.lower():
                out.append({"source":t+"."+x["method"],"sourceToken":x["methodToken"],"target":dt+"."+c["method"],"offset":c["offset"],"sourceParameters":x["parameters"]})
    if not out: raise SystemExit(f"Expected native edge missing: {t}.{n} -> {dt}.{dn}")
    return out
assert len([x for x in find("ItemActionDynamicMelee","ExecuteAction") if len(x["parameters"])==2])==1
route=edges("ItemActionDynamic","hitTarget","ItemActionAttack","Hit")
try: route+=edges("ItemActionAttack","Hit","Entity","DamageEntity")
except SystemExit: route+=edges("ItemActionAttack","Hit","EntityAlive","DamageEntity")
interesting=[]
for x in m:
    if x["method"].lower() not in ("hittarget","hit","grazecast","executeaction","onholdingupdate"): continue
    symbols=[c for c in x["calls"] if any(k.lower() in c["method"].lower() for k in ("Hit","Graze","Damage","FireEvent","MinEvent"))]
    if symbols: interesting.append({"type":x["type"],"method":x["method"],"parameters":x["parameters"],"calls":symbols})
report={"route":route,"related":interesting,"note":"Offsets are metadata evidence, not callback order or authority proof.","gameplayTested":False}
with open(sys.argv[2],"w",encoding="utf-8") as f: json.dump(report,f,indent=2)
print(json.dumps(report,indent=2))
