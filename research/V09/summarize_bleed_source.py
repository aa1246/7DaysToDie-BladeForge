import json, sys
from pathlib import Path
from xml.etree import ElementTree as ET
base=Path(sys.argv[1])
native=json.load(open(sys.argv[2],encoding="utf-8-sig"))
buffs=ET.parse(base/"buffs.xml").getroot()
progress=ET.parse(base/"progression.xml").getroot()
stock=next(x for x in buffs.iter("buff") if x.get("name")=="buffInjuryBleeding")
perks=next(x for x in progress.iter() if x.get("name")=="perkDeepCuts")
tick_rules=[{k:v for k,v in x.attrib.items() if k in ("trigger","action","buff","cvar","operation","target","stat")} for x in stock.iter("triggered_effect")]
sources=[{k:v for k,v in x.attrib.items() if k in ("trigger","action","buff","target")} for x in perks.iter("triggered_effect") if "buffInjuryBleeding" in str(x.attrib)]
print("Stock bleeding tick actions:",tick_rules)
print("Stock knife perk contributors:",sources)
for row in native["declared"]:
    if row["type"] in {"BuffValue","BuffInstance","EntityBuffs","MinEventParams"}:
        print("DECLARED",row)
for row in native["report"]:
    x=row["type"];m=row["method"]
    if x in {"EntityBuffs","BuffValue","BuffInstance","MinEventActionAddBuff"} or ("damage" in x.lower() and m=="Execute"):
        sig=[z for z in row["symbols"] if any(t in z["ident"].lower() for t in ("instig","source","cvar","health","damage","addbuff","buffvalue","read","write","update","modify","refresh","entityid","notify","event"))]
        if sig: print("ROUTE",x,m,row["parameters"],sig[:37])
result={"stock_bleed_actions":tick_rules,"stock_knife_appliers":sources,"native_declarations":native["declared"],"routes":native["report"],"scope":"Static config and signatures only."}
assert any("self" in str(x.get("trigger","")).lower() for x in tick_rules)
assert len(sources)>=1
Path(sys.argv[3]).write_text(json.dumps(result,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
