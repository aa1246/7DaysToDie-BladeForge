"""Check the two magazine gates against the supplied stock progression.xml."""
from pathlib import Path
import sys
from xml.etree import ElementTree as ET


MOD = Path(__file__).resolve().parents[1] / "BladeForge" / "Config" / "progression.xml"
BLADES = ("Seax", "Tanto", "ClearingMachete", "Bowie", "Kukri", "Tang",
          "Arcback", "Sawback", "Broadcleaver")
PARTS = "meleeWpnBladeT3MacheteParts"
TARGET = "/progression/crafting_skills/crafting_skill[@name='craftingBlades']"


def check(ok, message):
    if not ok:
        raise ValueError(message)


def one(nodes, label):
    check(len(nodes) == 1, f"{label}: expected one entry, found {len(nodes)}")
    return nodes[0]


def stock_limit(skills, name):
    node = one(skills.findall(f"crafting_skill[@name='{name}']"), name)
    # A skill may override its section's XML default. Never assume a numeric cap.
    source = node if "max_level" in node.attrib else skills
    raw = source.get("max_level", "").strip()
    check(raw.isascii() and raw.isdecimal() and int(raw) > 0,
          f"Missing or invalid stock {name} max_level={raw!r}")
    print(f"Stock {name} max_level={raw} (from {source.tag})")
    return int(raw)


def report_strength(stock):
    section = stock.find("attributes")
    strength = stock.find("attributes/attribute[@name='attStrength']")
    if strength is None:
        print("Stock attStrength absent. No temporary attribute cap inferred.")
        return
    print("Stock attStrength (progression only, no temporary attribute cap inferred)")
    for key in ("min_level", "max_level"):
        source = strength if key in strength.attrib else section
        print(f"  {key}={source.get(key, 'unspecified')} (from {source.tag})")
    for effect in strength.iter("passive_effect"):
        print(f"  {effect.get('name')} level={effect.get('level', 'unspecified')} "
              f"tags={effect.get('tags', 'unspecified')}")


def validate(stock, mod):
    check(stock.tag == "progression", "Expected stock <progression> root")
    skills = one(stock.findall("crafting_skills"), "stock crafting_skills")
    blade_max = stock_limit(skills, "craftingBlades")
    forge_max = stock_limit(skills, "craftingWorkstations")
    report_strength(stock)

    patch = one([p for p in mod.findall("append") if p.get("xpath") == TARGET], TARGET)
    items = ["maryBlade" + suffix for suffix in BLADES] + [PARTS]
    check(len(patch.findall("display_entry")) == len(patch.findall("effect_group")) == len(items),
          "Expected nine blade entries plus one parts entry and their ten effect groups")
    for item in items:
        display = one(patch.findall(f"display_entry[@item='{item}']"), item)
        groups = [g for g in patch.findall("effect_group") if g.find(
            f"passive_effect[@name='RecipeTagUnlocked'][@tags='{item}']") is not None]
        group = one(groups, f"{item} effect group")
        req = one(group.findall("requirement"), f"{item} requirement")
        check(req.get("name") == "ProgressionLevel" and req.get("operation") == "GTE"
              and req.get("progression_name") == "craftingWorkstations", f"{item} invalid forge gate")
        forge = int(req.attrib["value"])
        check(1 <= forge <= forge_max, f"{item} needs craftingWorkstations {forge}, cap {forge_max}")
        levels = [int(n) for n in display.attrib["unlock_level"].split(",")]
        check(1 <= levels[0] and levels == sorted(set(levels)) and levels[-1] <= blade_max,
              f"{item} invalid craftingBlades levels {levels}, cap {blade_max}")
        unlock = one(group.findall("passive_effect[@name='RecipeTagUnlocked']"), f"{item} unlock")
        check(unlock.get("operation") == "base_set" and unlock.get("value") == "1"
              and unlock.get("level") == f"{levels[0]},{blade_max}",
              f"{item} must unlock at {levels[0]} and stay unlocked through {blade_max}")

        tiers = group.findall("passive_effect[@name='CraftingTier']")
        if item == PARTS:
            check(not tiers and display.get("has_quality") == "false" and (forge, levels) == (25, [36]),
                  f"{item} expected a single ungraded recipe at forge 25 and blades 36")
        else:
            check(display.get("has_quality", "true") == "true" and len(levels) == 6,
                  f"{item} expected six quality thresholds")
            tier = one(tiers, f"{item} CraftingTier")
            expected_tiers = levels[1:]
            expected_values = [1, 2, 3, 4, 5]
            if levels[-1] < blade_max:
                # Keep the same +5 quality bonus after reaching Q6 early.
                expected_tiers.append(blade_max)
                expected_values.append(5)
            check(tier.get("tags") == item and tier.get("operation") == "base_add"
                  and tier.get("value") == ",".join(map(str, expected_values))
                  and tier.get("level") == ",".join(map(str, expected_tiers)),
                  f"{item} Q2-Q6 must match display and hold Q6 through {blade_max}")
        print(f"{item} craftingWorkstations={forge} craftingBlades={display.get('unlock_level')}")
    print("Verified 54 blade quality thresholds and the parts recipe, including both magazine caps.")


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit("Usage: python3 tests/check_magazine_limits.py STOCK_CONFIG_DIR")
    validate(ET.parse(Path(sys.argv[1]) / "progression.xml").getroot(), ET.parse(MOD).getroot())
