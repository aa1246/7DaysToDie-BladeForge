"""Verify both installed overlays against the pinned V3.5.0 vanilla loot tree."""
from copy import deepcopy
from fractions import Fraction
from pathlib import Path
import re
import sys
from xml.etree import ElementTree as E
from zipfile import ZipFile

ROOT = Path(__file__).resolve().parents[1]
STOCK = Path(sys.argv[1]) / "loot.xml"
INSTALL = "BladeForge/Config/loot.xml"
SOURCE = (ROOT / INSTALL).read_bytes()
BOOKS = {e.get("name"): e.find("./property[@name='Unlocks']").get("value") for e in
         E.parse(ROOT / "BladeForge/Config/items.xml").iter("item")
         if re.fullmatch(r"maryBladeButcherRead0[1-7]", e.get("name", ""))}
assert len(BOOKS) == 7


def verify(xml, available, weight):
    stock = E.parse(STOCK).getroot()
    target = "perkBooks"
    parent = stock.find(f"./lootgroup[@name='{target}']")
    assert parent is not None and parent.get("abundance_type") == "Books"
    before = E.tostring(parent)
    assert len(parent.findall("item")) == 133
    assert all(e.attrib.keys() == {"name"} for e in parent.findall("item"))

    overlay = E.fromstring(xml)
    assert overlay.tag == "configs"
    overlay = [p for p in overlay if p.get("xpath") == "/lootcontainers/lootgroup[@name='perkBooks']"]
    assert len(overlay) == 2
    insert, append = overlay
    assert insert.tag == "insertBefore" and append.tag == "append" and len(insert) == len(append) == 1
    for patch in overlay:
        assert patch.attrib == {"xpath": "/lootcontainers/lootgroup[@name='perkBooks']"}
    group = deepcopy(insert[0])
    selector = deepcopy(append[0])
    assert group.tag == "lootgroup" and group.attrib == dict(name="maryBladeButcherPerkBooks", count="1")
    assert selector.tag == "item" and selector.attrib == dict(group=group.get("name"), prob=str(weight), count="1")
    assert stock.find(f"./lootgroup[@name='{group.get('name')}']") is None
    stock.insert(list(stock).index(parent), group)
    parent.append(selector)
    assert list(stock).index(group) < list(stock).index(parent)
    reconstructed = deepcopy(parent)
    reconstructed.remove(reconstructed[-1])
    assert E.tostring(reconstructed) == before

    groups = {e.get("name"): e for e in stock.findall("lootgroup")}
    def reaches(name, seen):
        if name == target:
            return True
        if name in seen or name not in groups:
            return False
        return any(reaches(e.get("group"), seen | {name}) for e in groups[name].iter("item") if e.get("group"))
    for name in ("bookcase", "bookPile", "crackabookShelves", "mailbox", "reinforcedChestT2"):
        bucket = stock.find(f"./lootcontainer[@name='{name}']")
        assert bucket is not None and any(reaches(e.get("group"), set()) for e in bucket.iter("item")), name

    assert len(group) == 2 * len(available)
    rows = []
    for e in group:
        assert e.tag == "item" and e.attrib.keys() == {"name", "prob"} and e.get("name") in available
        assert len(e) == 1 and e[0].tag == "requirement"
        assert e[0].attrib == dict(name=BOOKS[e.get("name")], value="1", operation=e[0].get("operation"), **{"class": "Progression"})
        rows.append((e.get("name"), e[0].get("operation"), Fraction(e.get("prob"))))
    for mask in range(1 << len(available)):
        read = {name for index, name in enumerate(sorted(available)) if mask >> index & 1}
        weights = {}
        for name, op, chance in rows:
            if (name in read and op == "GTE") or (name not in read and op == "LT"):
                assert name not in weights
                weights[name] = chance
        assert weights == {name: Fraction(1, 4) if name in read else Fraction(1) for name in available}


verify(SOURCE, set(BOOKS), 7)
if len(sys.argv) > 2:
    for side in ("client", "server"):
        files = list(Path(sys.argv[2]).glob(f"BladeForge-v*-{side}-PC-V3.5.0.zip"))
        assert len(files) == 1
        with ZipFile(files[0]) as z:
            assert z.testzip() is None and z.namelist().count(INSTALL) == 1
            xml = z.read(INSTALL)
            assert xml == SOURCE, f"{side} must use the full shared book pool"
            verify(xml, set(BOOKS), 7)
            for config in ("items.xml", "progression.xml", "buffs.xml"):
                name = f"BladeForge/Config/{config}"
                assert z.read(name) == (ROOT / name).read_bytes(), (side, config)
print("Verified five vanilla routes, 128 reading states per side, shared seven-book loot, and unchanged vanilla draws.")
