import json,sys
x=json.load(open(sys.argv[1],encoding="utf-8-sig"))
for m in x["report"]:
    if len(m["evidence"])==0:continue
    print(m["type"]+"."+m["method"],m["parameters"])
    for n in m["evidence"]:
        if n["detail"].startswith("jump=") and m["type"] in ("ItemValue","MinEffectController"):continue
        print(n["offset"],n["opcode"],n["detail"])
