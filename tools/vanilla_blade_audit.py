"""V3.5.0 stock-to-BladeForge comparison: keep outputs limited to supported field evidence."""
import csv, hashlib, io, json, re, sys
from pathlib import Path
from xml.etree import ElementTree as X

folder,out=map(Path,sys.argv[1:])
localizations=[p for p in folder.iterdir() if p.name.lower() in {"localization.txt","localization.csv"}]
assert len(localizations)==1,[p.name for p in localizations]
sources={p.name:p.read_bytes() for p in [folder/"items.xml",folder/"progression.xml",folder/"buffs.xml",localizations[0]]}
stock=X.fromstring(sources["items.xml"])
mods=X.parse("BladeForge/Config/items.xml").getroot()
progress=X.fromstring(sources["progression.xml"])
buffs=X.fromstring(sources["buffs.xml"])
texts={}
data=sources[localizations[0].name].decode("utf-8-sig")
for row in csv.DictReader(io.StringIO(data)):
    clean={k.strip().casefold():v for k,v in row.items() if k is not None}
    key=clean.get("key")
    if key:
        texts[key]={k:clean.get(k) for k in ("english","schinese","tchinese")}
if not texts or not any(x.get("schinese") for x in texts.values()):
    raise ValueError("Pinned stock localization has no usable Simplified Chinese column")
def pick(root,path):
    nodes=root.findall(path)
    assert len(nodes)==1,(path,len(nodes))
    return nodes[0]
knife=pick(stock,"item[@name='meleeWpnBladeT1HuntingKnife']")
machetes=[x for x in stock.findall("item") if re.fullmatch(r"meleeWpnBlade.*Machete",x.get("name",""),re.I)]
assert len(machetes)==1,len(machetes)
acts={"Class","HitmaskOverride","GrazeStart","GrazeEnd","GrazeDamageMultiplier","DamageType","Range","DamageEntity","Buff","Delay","AttackAngle","AttackDuration","MaxRaycastDistance","SwingAngle","DamageMultiplier"}
wanted={"EntityDamage","DamageModifier","TargetArmor","AttacksPerMinute","StaminaLoss","MaxRange","BlockRange",
    "DismemberChance","HarvestCount","GrazeDamageMultiplier","BuffProcChance","BuffStackCount","SneakDamageMultiplier","SpellResist"}
def profile(el):
    return dict(
      parent=next((p.get("value") for p in el.findall("property") if p.get("name")=="Extends"),None),
      action_slots={slot.get("class"):{v.get("name"):v.get("value") for v in slot.findall("property")
        if v.get("name") in acts or re.search("graze|sweep|range|angle|mask",v.get("name",""),re.I)}
        for slot in el.findall("property") if slot.get("class") in ("Action0","Action1")},
      stats=[{k:v for k,v in f.attrib.items() if k in ("name","operation","value","tags","tier","level")}
        for f in el.iter("passive_effect") if f.get("name") in wanted or re.search("graze|dismember|bleed|head",f.get("name",""),re.I)],
      effects=sorted({(f.get("trigger",""),f.get("action",""),f.get("buff","")) for f in el.iter("triggered_effect")}),
    )
names=("workstationSkillMagazine","bladesSkillMagazine","craftingWorkstations","craftingBlades","perkDeepCuts",
       knife.get("name"),machetes[0].get("name"))
book_labels={k:texts.get(k) for k in names}
assert all(book_labels[k] and book_labels[k]["schinese"] for k in names[:2])
traits=next(e for e in progress.iter() if e.get("name")=="perkDeepCuts")
reference={}
queue=[knife,machetes[0]]
while queue:
    el=queue.pop(0);name=el.get("name")
    if name in reference:continue
    val=profile(el);reference[name]=val
    if val["parent"]:
        queue.append(pick(stock,f"item[@name='{val['parent']}']"))
weapons={}
for e in mods.findall("append/item"):
    pr=profile(e)
    if pr["parent"]!=knife.get("name"):continue
    prop=e.find("property[@name='UnlockedBy']")
    assert prop is not None and prop.get("value")=="craftingBlades,craftingWorkstations"
    weapons[e.get("name")]=pr
assert len(weapons)==6
report=dict(build="PC V3.5.0",facts_only=True,gameplay_tested=False,
    source_sha256={k:hashlib.sha256(v).hexdigest() for k,v in sources.items()},localized_labels=book_labels,
    stock_weapon_profiles=reference,stock_combat_perk=profile(traits),mod_weapon_profiles=weapons,
    actual_bleeding_buff_ids=sorted({e.get("name") for e in buffs.iter("buff")
        if re.search("bleed",e.get("name",""),re.I)})[:35])
out.write_text(json.dumps(report,ensure_ascii=False,indent=2)+"\n",encoding="utf-8")
for k,v in book_labels.items():
    if v: print(k,v["english"],v["schinese"])
print("Compared 6 customized blade profiles against pinned stock weapon data and localization.")
