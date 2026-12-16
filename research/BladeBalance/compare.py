"""Offline declaration-only comparison for six BladeForge weapons and two stock knives."""
import json, math, sys
from pathlib import Path
from xml.etree import ElementTree as X

stock, out=map(Path,sys.argv[1:])
vanilla={x.attrib["name"]:x for x in X.parse(stock/"items.xml").getroot().findall("item") if "name" in x.attrib}
mods={x.attrib["name"]:x for x in X.parse("BladeForge/Config/items.xml").findall("append/item") if x.find("property[@name='Extends'][@value='meleeWpnBladeT1HuntingKnife']") is not None}
names={"maryBladeSeax":"萨克斯刀","maryBladeTanto":"日式短刀","maryBladeClearingMachete":"开山刀","maryBladeBowie":"鲍伊刀","maryBladeKukri":"库克里","maryBladeTang":"唐风横刀","meleeWpnBladeT1HuntingKnife":"猎刀","meleeWpnBladeT3Machete":"砍刀"}
assert set(mods)=={k for k in names if k.startswith("mary")}
def chain(x):
    seen=set()
    while x is not None:
        key=x.attrib["name"]
        if key in seen: raise ValueError("Cycle in item inheritance: "+key)
        seen.add(key)
        yield x
        e=x.find("property[@name='Extends']")
        x=vanilla[e.attrib["value"]] if e is not None else None
def field(root,k,phase,q,op="base_set"):
    for node in chain(root):
        opts=[]
        for group in node.findall("effect_group"):
            if group.find("requirement") is not None: continue
            for v in group.findall("passive_effect"):
                if v.get("name")!=k or v.get("operation")!=op or v.find("requirement") is not None: continue
                tags=set(filter(None,v.get("tags","").split(",")))
                if ("primary" in tags or "secondary" in tags) and phase not in tags: continue
                if tags-{"primary","secondary","perkDeepCuts","butcherHarvest"}: continue
                tier=list(map(int,v.get("tier","1,6").split(",")))
                vals=list(map(float,v.attrib["value"].split(",")))
                if len(tier)==2 and not tier[0]<=q<=tier[1]:continue
                if len(tier)!=2 and q not in tier:continue
                if len(vals)==1: value=vals[0]
                elif len(tier)==len(vals)>2:value=vals[tier.index(q)]
                elif len(tier)==len(vals)==2:value=vals[0]+(vals[1]-vals[0])*(q-tier[0])/(tier[1]-tier[0])
                else: continue
                opts.append((int(phase in tags),v.attrib,value))
        if opts:
            mx=max(o[0] for o in opts)
            best=[row for row in opts if row[0]==mx]
            if len({round(row[2],10) for row in best})!=1: return {"unknown":"ambiguous same-item declarations","source":node.attrib["name"]}
            return {"value":best[0][2],"source":node.attrib["name"],"declaration":best[0][1]}
    return None
def num(x): return x.get("value") if x else None
def metrics(d,a,s):
    if not all(v is not None and v>0 for v in (d,a,s)): return None
    grades={}
    for hp in (100,150,200):
        hits=math.ceil(hp/d-1e-10)
        grades[str(hp)]={"hits":hits,"stamina":hits*s}
    return {"damage":round(d,4),"apm":round(a,4),"period_from_apm":round(60/a,4),"stamina":s,"paper_dps":round(d*a/60,4),
      "damage_per_stamina":round(d/s,4),"thresholds":grades}
assert metrics(50,60,10)["thresholds"]["100"]=={"hits":2,"stamina":20}
assert metrics(49,60,10)["thresholds"]["100"]["hits"]==3
assert metrics(None,60,10) is None
assert metrics(50,0,10) is None
rows={}
for key,label in names.items():
    root=mods.get(key) if key in mods else vanilla[key]
    rows[key]={"label":label,"quality":{}}
    for q in (1,6):
        phases={}
        for phase in ("primary","secondary"):
            raw={k:field(root,k,phase,q) for k in ("EntityDamage","AttacksPerMinute","StaminaLoss","MaxRange","DegradationMax")}
            quality=field(root,"EntityDamage",phase,q,"perc_add") if key in mods and q==6 else None
            if key in mods:
                assert all(num(raw[k]) is not None for k in raw),(key,q,phase,raw)
                if q==6:assert num(quality)==0.20,(key,quality)
            d=num(raw["EntityDamage"])
            if d is not None and quality: d*=1+num(quality)
            phases[phase]={"declared":raw,"mod_quality_damage_delta":quality,"metrics":metrics(d,num(raw["AttacksPerMinute"]),num(raw["StaminaLoss"]))}
        rows[key]["quality"][q]=phases
out.write_text(json.dumps({"notes":"XML declaration-only model; not engine stacking, animation timings, stamina regen, armor, damage rounding, head damage, bleed, stagger or actual gameplay. No vanilla quality overlay applied if not demonstrable; do not display Q6 as an engine total.", "profiles":rows},ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
for k,row in rows.items():
    for q,ph in row["quality"].items():
        for phase,r in ph.items():
            print(row["label"],q,phase,r["metrics"] or {k:num(v) for k,v in r["declared"].items()})
