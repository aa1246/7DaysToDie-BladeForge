"""Inspect only relevant stock XML anchors and their source digests."""
import collections, hashlib, json, sys
from pathlib import Path
from xml.etree import ElementTree as X

root,out=map(Path,sys.argv[1:])
docs={}
files=("items.xml","buffs.xml","progression.xml","entityclasses.xml")
raw={p:(root/p).read_bytes() for p in files}
for k,v in raw.items():docs[k]=X.fromstring(v)
kill_stats=[]
summary=collections.Counter()
samples=[]
for path,doc in docs.items():
    ancestors={v:k for k in doc.iter() for v in k}
    for e in doc.iter():
        trigger=e.get("trigger","")
        action=e.get("action","")
        keys=e.attrib
        interesting=(any(w in trigger.lower() for w in ("kill","death","died")) or
            (e.tag in ("passive_effect","triggered_effect","effect") and
             any("stamina" in x.lower() for x in (e.get("name",""), action, keys.get("stat",""),
                                                 keys.get("cvar",""),keys.get("target_stat","")))))
        if not interesting:continue
        summary[(path,trigger,action,e.get("name",""))]+=1
        kill_modify=trigger=='onSelfKilledOther' and action=='ModifyStats'
        if len(samples)>=60 and not kill_modify:continue
        p=ancestors.get(e)
        req=[c.get("name") for q in (e,p) if q is not None for c in q.findall("requirement")]
        a=p
        while a is not None and (a.tag=="effect_group" or not a.get("name")):a=ancestors.get(a)
        output=kill_stats if kill_modify else samples
        output.append(dict(file=path,owner=a.get("name") if a is not None else None,tag=e.tag,
                            trigger=trigger,action=action,effect=e.get("name"),requirements=sorted(set(req)),
                            fields=sorted(keys), native_stats_fields={k:v for k,v in keys.items() if kill_modify and k in ('stat','target','operation','value','value_type','target_stat','tags')}))
if not summary:raise ValueError("No native configuration evidence")
out.write_text(json.dumps(dict(gameplayTested=False,hostRouteConfirmed=False,game="PC V3.5.0",
    sha256={k:hashlib.sha256(v).hexdigest() for k,v in raw.items()},
    counts=[list(k)+[n] for k,n in sorted(summary.items())],examples=samples,stock_kill_stats_shapes=kill_stats),indent=2)+"\n",encoding="utf-8")
