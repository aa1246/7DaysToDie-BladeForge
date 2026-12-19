"""Check BladeForge loot against the pinned PC V3.5.0 tables and both installers."""
from decimal import Decimal
from hashlib import sha256
from pathlib import Path
import sys
from xml.etree import ElementTree as ET
from zipfile import ZipFile


ROOT = Path(__file__).resolve().parents[1]
CFG = ROOT / "BladeForge/Config"
ICON = "BladeForge/UIAtlases/ItemIconAtlas/maryBladeParts.png"
T1, T2 = "groupWeaponsT1_Melee", "groupWeaponsT2_Melee"
HUNTER, MACHETE = "meleeWpnBladeT1HuntingKnife", "meleeWpnBladeT3Machete"
EARLY = {"maryBladeSeax": "1.4", "maryBladeTanto": "1.3",
         "maryBladeClearingMachete": "1.2", "maryBladeBowie": "1"}
MID = "maryBladeKukri"
LATE = {"maryBladeTang": ".70", "maryBladeArcback": ".60",
        "maryBladeSawback": ".50", "maryBladeBroadcleaver": ".40"}
ALL = set(EARLY) | {MID} | set(LATE)
CRATES = {"reinforcedChestT1", "reinforcedChestT3", "shotgunMessiahCrate", "weaponsBagSmall"}


def check(ok, message):
    if not ok:
        raise ValueError(message)


def check_items(stock, mod):
    for name in (HUNTER, MACHETE):
        weapon = stock.find(f"item[@name='{name}']")
        check(weapon.find("property[@name='ShowQuality']").get("value") == "true", name)
    reference = [x.attrib for x in stock.findall(f"item[@name='{MACHETE}']/stats/stat")]
    check(len(reference) == 40, "Unexpected stock machete random stats")
    blades = [x for x in mod.findall("append/item")
              if x.find(f"property[@name='Extends'][@value='{HUNTER}']") is not None]
    check(len(blades) == 9 and {x.get("name") for x in blades} == ALL, "Unexpected blade roster")
    for blade in blades:
        check(len(blade.findall("stats")) == 1
              and [x.attrib for x in blade.findall("stats/stat")] == reference
              and all(x.get("value") == "true" for x in blade.findall("property[@name='ShowQuality']")),
              f"Random stats or quality display changed for {blade.get('name')}")
    check(mod.find(".//property[@name='CustomIcon'][@value='maryBladeParts']") is not None,
          "Missing parts icon binding")


def apply_weapons(stock, patch):
    # verify_stock_book_loot.py checks all 128 reading states for the first pair.
    check(patch.tag == "configs" and len(patch) == 6, "Unexpected loot patch count")
    for i, target in enumerate(("perkBooks", T1, T2)):
        insert, append = patch[2*i:2*i+2]
        path = {"xpath": f"/lootcontainers/lootgroup[@name='{target}']"}
        check(insert.tag == "insertBefore" and append.tag == "append"
              and insert.attrib == append.attrib == path and len(insert) == 1, target)
        if target == "perkBooks":
            check(not any(x.get("name") in ALL for x in insert.iter("item"))
                  and len(append) == 1 and append[0].get("group") == "maryBladeButcherPerkBooks",
                  "Weapon entry in book pool")
            continue
        if target == T1:
            name, quality, weights, base, size = "maryBladeHuntingMelee", "QLTemplateT1", EARLY, HUNTER, 5
            expected = [{"group": name, "prob": "1"}]
        else:
            name, quality, weights, base, size = "maryBladeLateGameMelee", "QLTemplateT2", LATE, MACHETE, 6
            expected = [{"name": MID, "prob": "0.5"}, {"group": name, "loot_prob_template": "ProbT3"}]
        parent, = stock.findall(f"lootgroup[@name='{target}']")
        rows = parent.findall("item")
        check(len(rows) == size and parent.find(f"item[@name='{base}']") is not None
              and parent.get("loot_quality_template") == quality and parent.get("count", "1") == "1"
              and all("prob" not in row.attrib and "loot_prob_template" not in row.attrib for row in rows),
              f"Unexpected stock pool or base weights in {target}")
        template, = stock.findall(f".//lootqualitytemplate[@name='{quality}']")
        check({int(x.get("quality")) for x in template.iter("loot") if Decimal(x.get("prob")) > 0}
              == set(range(1, 7)), f"Missing quality ranks in {quality}")
        group = insert[0]
        check(group.tag == "lootgroup" and group.attrib == {
            "name": name, "count": "1", "loot_quality_template": quality
        } and stock.find(f"lootgroup[@name='{name}']") is None, name)
        check(all(x.tag == "item" and not len(x) for x in [*group, *append])
              and [x.attrib for x in group] == [{"name": k, "prob": v} for k, v in weights.items()]
              and [x.attrib for x in append] == expected, f"Invalid members, weights or gate in {target}")
        stock.insert(list(stock).index(parent), group)
        parent.extend(append)
        check(list(stock).index(group) < list(stock).index(parent), f"Forward reference to {name}")


def check_routes(stock):
    # Check *every* incoming edge, including the duplicate T2 route in TPlus.
    for target, gate in ((T1, "ProbT1"), (T2, "ProbT2Cap")):
        links = [x for x in stock.iter("item") if x.get("group") == target]
        check(links and all(x.get("loot_prob_template") == gate and "prob" not in x.attrib
                            for x in links), f"Unexpected route to {target}")
    curves = {}
    for tpl in stock.iter("lootprobtemplate"):
        curves[tpl.get("name")] = [(*map(int, row.get("level").split(",")), Decimal(row.get("prob")))
                                   for row in tpl.findall("loot") if row.get("level")]
    # Cover each native interval and both sides of each expected transition.
    stages = {1, 29, 30, 87, 88, 107, 108, 125, 126, 145, 146, 165, 166, 183, 184, 999999}
    for gate, first, last, peak in (("ProbT1", 30, 107, 68), ("ProbT2Cap", 88, 999999, 126),
                                    ("ProbT3", 146, 999999, 184)):
        next_level = 0
        for lo, hi, prob in curves[gate]:
            check(lo == next_level and lo <= hi and 0 <= prob <= 1
                  and (first <= lo <= last) == (prob > 0) == (first <= hi <= last),
                  f"Invalid {gate} interval {lo}-{hi}")
            if lo == first:
                check(prob == Decimal(".05"), f"Unexpected initial weight in {gate}")
            next_level = hi + 1
            stages.update((lo, hi))
        check(next_level == 1000000, f"Incomplete {gate}")
        check([(lo, hi) for lo, hi, p in curves[gate] if p == 1]
              == [(peak, peak + 1 if gate == "ProbT1" else last)], f"Unexpected peak in {gate}")

    # Follow positive XML weights in file order, from the blade entries back up to containers.
    # This checks eligibility, not the final probability after the game's random rolls.
    for stage in sorted(stages):
        groups, containers = {}, {}
        for node in stock:
            if node.tag not in ("lootgroup", "lootcontainer"):
                continue
            found = set()
            for row in node.findall("item"):
                name = row.get("name")
                choices = {name} if name in ALL else groups.get(row.get("group"))
                if not choices:
                    continue
                gate = row.get("loot_prob_template")
                if gate:
                    if not any(lo <= stage <= hi and p > 0 for lo, hi, p in curves[gate]):
                        continue
                elif Decimal(row.get("prob", "1")) <= 0:
                    continue
                found.update(choices)
            if found:
                table = groups if node.tag == "lootgroup" else containers
                table[node.get("name")] = found
        expected = set(EARLY) if 30 <= stage <= 107 else set()
        if stage >= 88:
            expected.add(MID)
        if stage >= 146:
            expected.update(LATE)
        check(all(x <= expected for x in containers.values()), f"Early or expired drop at {stage}")
        for crate in CRATES:
            actual = containers.get(crate, set())
            check(actual == expected, f"{crate} stage {stage} differs for {actual ^ expected}")
    print(f"Verified {len(stages)} loot stages across {len(CRATES)} crates. "
          "Four knives at 30-107, Kukri from 88, four late knives from 146.")


def check_packages(dist):
    version = ET.parse(ROOT / "BladeForge/ModInfo.xml").find("Version").get("value")
    icon = (ROOT / ICON).read_bytes()
    check(sha256(icon).hexdigest() == "d881375c27b3525e37a624e1aaaa6ea2e604d757d6d289b051e0ab05cf4e7f9c",
          "Unexpected parts icon")
    for side in ("client", "server"):
        with ZipFile(dist / f"BladeForge-v{version}-{side}-PC-V3.5.0.zip") as archive:
            check(archive.testzip() is None and len(set(archive.namelist())) == len(archive.namelist()), side)
            for xml in ("loot.xml", "items.xml"):
                check(archive.read(f"BladeForge/Config/{xml}") == (CFG / xml).read_bytes(), f"{side} {xml}")
            check((ICON in archive.namelist()) == (side == "client"), f"{side} parts icon")
            if side == "client":
                check(archive.read(ICON) == icon, "Client parts icon mismatch")


if __name__ == "__main__":
    stock_dir, dist_dir = map(Path, sys.argv[1:])
    check_items(ET.parse(stock_dir / "items.xml").getroot(), ET.parse(CFG / "items.xml").getroot())
    loot = ET.parse(stock_dir / "loot.xml").getroot()
    apply_weapons(loot, ET.parse(CFG / "loot.xml").getroot())
    check_routes(loot)
    check_packages(dist_dir)
    print("Both packages match the verified loot and 40 native random stat rows per blade.")
