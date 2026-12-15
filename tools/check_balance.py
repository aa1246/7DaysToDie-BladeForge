"""Validate design and the values actually in the current mod XML. No gameplay claims."""
import json
import math
from pathlib import Path
from xml.etree import ElementTree as XML

ROOT=Path(__file__).resolve().parents[1]
P=json.loads((ROOT/"design/blade_targets.json").read_text())
CS=ROOT/"BladeForge/Config"

def need(ok,what):
    if not ok:
        raise ValueError(what)

def elx(path):
    return XML.parse(CS/path).getroot()

def passive(item,stat,tag,operation):
    entries=[e for e in item.findall("effect_group/passive_effect") if
             (e.attrib.get("name"),e.attrib.get("tags"),e.attrib.get("operation"))==(stat,tag,operation)]
    need(len(entries)==1,f"{item.get('name')}: ambiguous {stat}/{tag}/{operation}")
    return entries[0]

def profile(item):
    q=lambda stat,tag:float(passive(item,stat,tag,"base_set").get("value"))
    phases=("primary","secondary")
    dmg=[q("EntityDamage",x) for x in phases]
    stam=[q("StaminaLoss",x) for x in phases]
    cycle=[.1+60/q("AttacksPerMinute",x) for x in phases]
    return [dmg,stam,cycle,q("MaxRange","perkDeepCuts")]

def validate():
    st=P["stages"]
    need([s["rank"] for s in st]==list(range(6)),"Knife expertise ladder must advance one rank each stage")
    d=P["quality_damage_multipliers"]
    need(len(d)==6 and d[0]==1 and d[-1]<=1.2 and sorted(d)==d,"Quality must cap damage multiplier at 1.2")
    for a,b in zip(st,st[1:]):
        need(b["magazine"]>a["magazine"],"Magazine gates must strictly increase")
        need(all(y>x for x,y in zip(a["base_damage"],b["base_damage"])),"Same-quality light/heavy damage must rise")
        need(all(x*d[-1]>y for x,y in zip(a["base_damage"],b["base_damage"])),"Fully upgraded earlier knife must overlap next Q1")
    code={i.get("name"):i for i in elx("items.xml").findall("append/item")}
    code.pop("maryBladeClearingBlank")  # The only intermediate item is not a weapon.
    code.pop("maryBladeBowieAssembly")  # Intermediate item, not a weapon.
    code.pop("maryBladeKukriCore")  # Intermediate item.
    code.pop("maryBladeTangInsignia")  # Intermediate item.
    prog=elx("progression.xml").find("append")
    plans={s["id"]:s for s in st if s["status"]!="planned"}
    need(set(code)==set(plans),"Unplanned or future knife present in current builds")
    for ident,s in plans.items():
        item=code[ident]
        dmg,stamina,cycle,reach=profile(item)
        need(dmg==s["base_damage"],f"Design and current XML disagree for {ident}")
        boost=passive(item,"EntityDamage","perkDeepCuts","perc_add")
        need(boost.get("tier")=="2,6" and [float(x) for x in boost.get("value").split(",")]==[.04,.2],f"Quality scale changed: {ident}")
        groups=[g for g in prog.findall("effect_group") if g.find(f"passive_effect[@name='RecipeTagUnlocked'][@tags='{ident}']") is not None]
        need(len(groups)==1,f"Recipe unlock must be a single path: {ident}")
        g=groups[0];un=g.find("passive_effect[@name='RecipeTagUnlocked']")
        need(int(un.get("level").split(",")[0])==s["magazine"],f"Magazine gate mismatch: {ident}")
        if s["rank"]:
            req=g.find("requirement[@name='ProgressionLevel'][@progression_name='perkDeepCuts']")
            need(req is not None and req.get("operation")=="GTE" and int(req.get("value"))==s["rank"],
                 f"Perk and magazine must both gate the same recipe: {ident}")
        else:
            need(g.find("requirement") is None,f"Intro knife became gated: {ident}")
        rate=[v/t for v,t in zip(dmg,cycle)]
        print(f"{ident}: nominal no-miss light/heavy damage/sec {rate[0]:.2f}/{rate[1]:.2f}; stamina {stamina}; reach {reach:.2f}")
    seax,tanto=(profile(code[i]) for i in ("maryBladeSeax","maryBladeTanto"))
    need(tanto[3]<seax[3],"Short knife must give up reach for speed")
    need(all(tanto[1][i]<seax[1][i] and tanto[2][i]<seax[2][i] for i in range(2)),"Short knife must remain quicker and thriftier")
    print("Staged configuration and six-stage design checks passed; no live combat measured.")

if __name__=="__main__":
    try: validate()
    except (ValueError,OSError,XML.ParseError,AttributeError,KeyError) as e: raise SystemExit(str(e))
