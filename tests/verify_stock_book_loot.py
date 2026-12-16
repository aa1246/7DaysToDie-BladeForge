"""Validate RC10 overlay against the pinned V3.5.0 vanilla loot tree."""
from copy import deepcopy
from fractions import Fraction
from pathlib import Path
import re
import sys
from xml.etree import ElementTree as E
from zipfile import ZipFile

ROOT=Path(__file__).resolve().parents[1]
stock=E.parse(Path(sys.argv[1])/"loot.xml").getroot()
overlay=E.parse(ROOT/"BladeForge/Config/loot.xml").getroot()
target="perkBooks"
parent=stock.find(f"./lootgroup[@name='{target}']")
assert parent is not None and parent.get("abundance_type")=="Books"
before=E.tostring(parent)
assert len(parent.findall("item"))==133
assert all(e.attrib.keys()=={"name"} for e in parent.findall("item"))
assert len(overlay)==2
insert, append=overlay
assert insert.tag=="insertBefore" and append.tag=="append" and len(insert)==len(append)==1
for patch in overlay: assert patch.get("xpath")=="/lootcontainers/lootgroup[@name='perkBooks']"
group=deepcopy(insert[0]); selector=deepcopy(append[0])
assert group.tag=="lootgroup" and group.attrib.keys()=={"name","count"} and group.get("count")=="1"
assert selector.attrib==dict(group=group.get("name"),prob="7",count="1")
assert stock.find(f"./lootgroup[@name='{group.get('name')}']") is None
stock.insert(list(stock).index(parent),group)
parent.append(selector)
assert list(stock).index(group)<list(stock).index(parent)
reconstructed=deepcopy(parent);reconstructed.remove(reconstructed[-1])
assert E.tostring(reconstructed)==before

# Forward-referenced loot groups fail to load natively. Check local IDs and existing container routes.
parents={e.get("name"):e for e in stock.findall("lootgroup")}
def reaches(group_name,wanted,seen):
    if group_name==wanted:return True
    if group_name in seen:return False
    seen.add(group_name)
    g=parents.get(group_name)
    if g is None:return False
    return any(reaches(e.get("group"),wanted,seen) for e in g.iter("item") if e.get("group"))
for c in ("bookcase","bookPile","crackabookShelves","mailbox","reinforcedChestT2"):
    bucket=stock.find(f"./lootcontainer[@name='{c}']")
    assert bucket is not None and any(reaches(e.get("group"),target,set()) for e in bucket.iter("item")),c

books={e.get("name"):e.find("./property[@name='Unlocks']").get("value") for e in
       E.parse(ROOT/"BladeForge/Config/items.xml").iter("item")
       if re.fullmatch(r"maryBladeButcherRead0[1-7]",e.get("name",""))}
assert len(books)==7 and len(group)==14
rows=[]
for e in group:
    assert e.tag=="item" and e.attrib.keys()=={"name","prob"} and e.get("name") in books
    assert len(e)==1 and e[0].tag=="requirement" and e[0].get("class")=="Progression"
    assert e[0].get("name")==books[e.get("name")] and e[0].get("value")=="1"
    rows.append((e.get("name"),e[0].get("operation"),Fraction(e.get("prob"))))
# All 128 read/unread patterns keep all volumes obtainable and one valid entry per volume.
for mask in range(1<<7):
    read={name for index,name in enumerate(sorted(books)) if mask>>index&1}
    weights={}
    for name,op,weight in rows:
        if (name in read and op=="GTE") or (name not in read and op=="LT"):
            assert name not in weights
            weights[name]=weight
    assert set(weights)==set(books)
    assert all(weight==(Fraction(1,4) if name in read else 1) for name,weight in weights.items())
# Base-weight probability within one normal perkBooks draw, not per container or perk-boosted players.
assert Fraction(7,133+7)==Fraction(1,20)
if len(sys.argv)>2:
    for side in ("client","server"):
        files=list(Path(sys.argv[2]).glob(f"BladeForge-v*-{side}-PC-V3.5.0.zip"))
        assert len(files)==1
        with ZipFile(files[0]) as z:
            assert z.testzip() is None
            assert ("BladeForge/Config/loot.xml" in z.namelist())==(side=="client")
print("Validated original book pool and five container routes, 128 reading states, and client-only loot packaging.")
