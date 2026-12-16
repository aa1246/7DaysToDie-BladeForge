"""Do not label a source-only fixture or a partial candidate as the v0.9 installation ZIP."""
import argparse
import csv
from pathlib import Path
from xml.etree import ElementTree as X
from zipfile import ZipFile
import io

FILES=("ModInfo.xml","Config/items.xml","Config/progression.xml","Config/Localization.csv")
ITEMS={f"maryBladeButcherRead{i:02}" for i in range(1,8)}
PERKS={f"perkMaryBladeButcher{i:02}" for i in range(1,8)}
GROUP="skillMaryBladeButcher"

def expect(condition,why):
    if not condition: raise ValueError(why)

def validate(path):
    with ZipFile(path) as z:
        expect(z.testzip() is None,"Broken archive integrity")
        names=[x.filename for x in z.infolist() if not x.is_dir()]
        expect(len(names)==len(set(names)),"Duplicated archive path")
        expect(not any(n.startswith("/") or "\\" in n or ".." in n.split("/") for n in names),
            "Invalid path in archive")
        expect(not any("research/" in n.lower() or n.lower().endswith(".zip") for n in names), "Test files or archive nested")
        loaders=[n for n in names if n.endswith("/ModInfo.xml")]
        expect(len(loaders)==1,"Expected one mod directory directly below Mods")
        prefix=loaders[0].removesuffix("ModInfo.xml")
        expect(prefix.count("/")==1,"Unexpected nesting of mod directory")
        expect(all(prefix+f in names for f in FILES),"Missing installed XML or localization")
        xml=lambda f:X.fromstring(z.read(prefix+f))
        md,it,pg=(xml(f) for f in FILES[:3])
        expect(md.find("Version") is not None and md.find("Version").get("value")=="0.9.0",
            "Install version must be 0.9.0, not a renamed old ZIP")
        vi=[e for e in it.iter("item") if e.get("name") in ITEMS]
        vp=[e for e in pg.iter("book") if e.get("name") in PERKS]
        expect(len(vi)==len(ITEMS) and {e.get("name") for e in vi}==ITEMS,"Incomplete or duplicated installed volume items")
        expect(len(vp)==len(PERKS) and {e.get("name") for e in vp}==PERKS and
               all(e.get("parent")==GROUP for e in vp),"Incomplete original-style progression group")
        expect(len([e for e in pg.iter("book_group") if e.get("name")==GROUP])==1,"Missing or duplicated series")
        for item in vi:
            perk=item.get("name").replace("maryBladeButcherRead","perkMaryBladeButcher")
            ev=[e for e in item.iter("triggered_effect") if e.get("action")=="SetProgressionLevel"]
            expect(len(ev)==1 and ev[0].get("progression_name")==perk and
                ev[0].get("trigger")=="onSelfPrimaryActionEnd","Missing independent original-style reading action")
        loc=list(csv.DictReader(io.StringIO(z.read(prefix+FILES[3]).decode("utf-8-sig"))))
        need=ITEMS | PERKS | {x+"Desc" for x in ITEMS|PERKS}
        seen=[r.get("Key") for r in loc if r.get("Key") in need and all(r.get(k) for k in ("english","schinese","tchinese"))]
        expect(len(seen)==len(need) and set(seen)==need,"Missing or duplicated en/zh book strings")
        expect(any(n.startswith(prefix) and n.lower().endswith(".dll") for n in names),"Missing game implementation DLL")
    return "Seven readable book entries and translations in the archive. Gameplay validation is a separate release gate."

if __name__=="__main__":
    p=argparse.ArgumentParser()
    p.add_argument("client",type=Path)
    p.add_argument("server",type=Path)
    files=p.parse_args()
    for f in (files.client,files.server): print(f.name,validate(f))
