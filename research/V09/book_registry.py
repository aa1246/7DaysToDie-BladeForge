"""Build all seven book-read XML entries as a single, non-installable schema fixture."""
import copy
import csv
import io
import json
from pathlib import Path
from xml.etree import ElementTree as X
from reading_probe import build as probe, named, SERIES, ITEM, PERK, READ

def fixtures(items, progression):
    spec = json.loads(Path(__file__).with_name("butcher_text.json").read_text(encoding="utf-8"))
    if len(spec) != 7 or any(len(row) != 6 or any(not isinstance(s, str) or not s.strip() for s in row) for row in spec):
        raise ValueError("Expected exactly seven trilingual volumes")
    if any(len(set(row[c] for row in spec)) != 7 for c in (0,1,2)):
        raise ValueError("Duplicate volume title")
    stock = probe(items,progression)
    items_patch = X.fromstring(stock["sample_item_patch"])
    prog_patch = X.fromstring(stock["sample_progression_patch"])
    iappend = items_patch.find("append")
    pappend = next(x for x in prog_patch if x.find("book") is not None)
    i0, p0 = list(iappend)[0], list(pappend)[0]
    iappend.remove(i0)
    pappend.remove(p0)
    book_rows = [[SERIES,"Butcher of Butchers","屠夫屠者","屠夫屠者"],
        [SERIES+"Desc","A collection of seven wasteland field guides.","七卷荒野实用秘技。","七卷荒野實用秘技。"],
        [SERIES+"LongDesc","Collect all seven to unlock a cooked-meat fullness bonus.","集齐七卷，熟肉额外回复20%饱食度，最多8点，每2分钟一次。","集齊七卷，熟肉額外回復20%飽食度，最多8點，每2分鐘一次。"]]
    for n,(cn,tw,en,desc,desctw,descen) in enumerate(spec,1):
        item = f"maryBladeButcherRead{n:02}"
        perk = f"perkMaryBladeButcher{n:02}"
        if any(e.get("name") in (item,perk) for root in (items,progression) for e in root.iter()):
            raise ValueError(f"Identifier already exists: volume {n}")
        ni,np = copy.deepcopy(i0),copy.deepcopy(p0)
        ni.set("name",item)
        np.set("name",perk)
        for node in ni.iter():
            if node.get("progression_name") == PERK: node.set("progression_name",perk)
        for k,v in list(np.attrib.items()):
            if v.startswith(PERK):np.set(k,perk+v[len(PERK):])
        X.SubElement(ni,"property",name="DescriptionKey",value=item+"Desc")
        triggers = list(ni.iter("triggered_effect"))
        guards = list(ni.iter("requirement"))
        if (len(triggers)!=1 or triggers[0].get("trigger")!=READ or triggers[0].get("progression_name")!=perk
                or guards!=[next((g for g in guards if g.get("operation")=="Equals" and
                                 g.get("value")=="0" and g.get("progression_name")==perk), None)]):
            raise ValueError(f"Unexpected independent read contract in volume {n}")
        iappend.append(ni)
        pappend.append(np)
        title=[en,f"屠夫屠者·卷{n}：{cn}",f"屠夫屠者·卷{n}：{tw}"]
        for key in (item,perk):book_rows.extend([[key,*title],[key+"Desc",descen,desc,desctw]])
        book_rows.extend([[perk+"LongDesc",descen,desc,desctw]])
    s=io.StringIO(newline="")
    w=csv.writer(s,lineterminator="\n")
    w.writerow(["Key","english","schinese","tchinese"])
    w.writerows(book_rows)
    for patch,selector in ((items_patch,".//item"), (prog_patch,".//book")):
        if len({e.get("name") for e in patch.findall(selector)})!=7:
            raise ValueError("Incomplete or colliding book registry")
    return items_patch,prog_patch,s.getvalue()

if __name__ == "__main__":
    import sys
    config=Path(sys.argv[1])
    items,prog=(X.parse(config/f).getroot() for f in ("items.xml","progression.xml"))
    original=tuple(X.tostring(e) for e in (items,prog))
    a,b,c=fixtures(items,prog)
    assert original==tuple(X.tostring(e) for e in (items,prog))
    assert list(csv.reader(io.StringIO(c)))[0]==["Key","english","schinese","tchinese"]
    print("Seven independent native read entries and trilingual names/tooltips verified. No installed items, loot or package.")
