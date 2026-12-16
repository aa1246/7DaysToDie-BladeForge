import json,sys
d=json.load(open(sys.argv[1],encoding="utf-8-sig"))
must={"collectharvesteditem","harvestonattack","harvestoncompletion"}
found={r["name"].lower() for r in d["report"]}
if not {"collectharvesteditem","harvestonattack"}<=found:
    raise SystemExit(f"Missing required native collection paths: {must-found}")
for x in d["report"]:
    if any(k in x["name"].lower() or k in x["type"].lower() for k in ("harvest","hittarget")) or any("collectHarvestedItem" in y["target"] for y in x["calls"]):
        print(f'{x["type"]}.{x["name"]}',x["ps"],x["calls"][:45])
