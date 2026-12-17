"""Validate design and the values actually in the current mod XML. No gameplay claims."""
import json
import math
import sys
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

def profile(item, stock=None):
    q=lambda stat,tag:float(passive(item,stat,tag,"base_set").get("value"))
    phases=("primary","secondary")
    dmg=[q("EntityDamage",x) for x in phases]
    stam=[q("StaminaLoss",x) for x in phases]
    cycle=[.1+60/q("AttacksPerMinute",x) for x in phases]
    own=any(e.get("name")=="MaxRange" for e in item.findall("effect_group/passive_effect"))
    source=item if own else stock
    need(source is not None,"Pass the V3.5.0 stock items.xml for inherited range verification")
    reach=float(passive(source,"MaxRange","perkDeepCuts","base_set").get("value"))
    return [dmg,stam,cycle,reach]

def validate():
    stock=(XML.parse(sys.argv[1]).find("./item[@name='meleeWpnBladeT1HuntingKnife']")
           if len(sys.argv)>1 else None)
    st=P["stages"]
    need([s["forge_guides"] for s in st]==[10,15,25,40,55,75],"Forge Ahead thresholds must increase by stage")
    d=P["quality_damage_multipliers"]
    need(len(d)==6 and d[0]==1 and d[-1]<=1.2 and sorted(d)==d,"Quality must cap damage multiplier at 1.2")
    for a,b in zip(st,st[1:]):
        need(b["magazine"]>a["magazine"],"Magazine gates must strictly increase")
        need(all(y>x for x,y in zip(a["base_damage"],b["base_damage"])),"Same-quality light/heavy damage must rise")
        need(all(x*d[-1]>y for x,y in zip(a["base_damage"],b["base_damage"])),"Fully upgraded earlier knife must overlap next Q1")
    code={i.get("name"):i for i in elx("items.xml").findall("append/item")
          if i.find("./property[@name='Extends'][@value='meleeWpnBladeT1HuntingKnife']") is not None}
    prog=elx("progression.xml").find("append")
    plans={s["id"]:s for s in st if s["status"]!="planned"}
    need(set(code)==set(plans),"Unplanned or future knife present in current builds")
    for ident,s in plans.items():
        item=code[ident]
        dmg,stamina,cycle,reach=profile(item,stock)
        need(dmg==s["base_damage"],f"Design and current XML disagree for {ident}")
        boost=passive(item,"EntityDamage","perkDeepCuts","perc_add")
        need(boost.get("tier")=="2,6" and [float(x) for x in boost.get("value").split(",")]==[.04,.2],f"Quality scale changed: {ident}")
        groups=[g for g in prog.findall("effect_group") if g.find(f"passive_effect[@name='RecipeTagUnlocked'][@tags='{ident}']") is not None]
        need(len(groups)==1,f"Recipe unlock must be a single path: {ident}")
        g=groups[0];un=g.find("passive_effect[@name='RecipeTagUnlocked']")
        need(int(un.get("level").split(",")[0])==s["magazine"],f"Magazine gate mismatch: {ident}")
        req=g.findall("requirement")
        need(len(req)==1 and req[0].attrib==dict(name="ProgressionLevel",progression_name="craftingWorkstations",operation="GTE",value=str(s["forge_guides"])),f"Only Forge Ahead may supplement the blade magazine: {ident}")
        rate=[v/t for v,t in zip(dmg,cycle)]
        print(f"{ident}: nominal no-miss light/heavy damage/sec {rate[0]:.2f}/{rate[1]:.2f}; stamina {stamina}; reach {reach:.2f}")
    seax,tanto=(profile(code[i]) for i in ("maryBladeSeax","maryBladeTanto"))
    need(tanto[3]<seax[3],"Short knife must give up reach for speed")
    need(all(tanto[1][i]<seax[1][i] and tanto[2][i]<seax[2][i] for i in range(2)),"Short knife must remain quicker and thriftier")
    print("Staged configuration and six-stage design checks passed; no live combat measured.")

if __name__=="__main__":
    try: validate()
    except (ValueError,OSError,XML.ParseError,AttributeError,KeyError) as e: raise SystemExit(str(e))
