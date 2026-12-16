"""Research only: isolate native book progression shape without modifying game files."""
from pathlib import Path
from xml.etree import ElementTree as X
from hashlib import sha256
import argparse, json

ITEM = "maryBladeButcherRead04"
PERK = "perkMaryBladeButcher04"
SERIES = "skillMaryBladeButcher"
READ = "onSelfPrimaryActionEnd"
STOCK_ITEM = "bookBarBrawling1BasicMoves"
STOCK_PERK = "perkBarBrawling1BasicMoves"
STOCK_COMPLETE = "perkBarBrawling8Complete"
STOCK_SERIES = "skillBarBrawling"

def unique(nodes):
    seq = list(nodes)
    if len(seq) != 1:
        raise ValueError(f"Expected one matching node, got {len(seq)}")
    return seq[0]

def named(root, name):
    try:
        return unique(e for e in root.iter() if e.get("name") == name)
    except ValueError as err:
        raise ValueError(f"{root.tag} named({name}): {err}") from err

def ancestry(root, node):
    parents = {child: parent for parent in root.iter() for child in parent}
    path = [node]
    while path[-1] is not root:
        path.append(parents[path[-1]])
    return list(reversed(path))

def xp(path):
    return "/" + "/".join(e.tag + ("[@name='%s']" % e.get("name") if e.get("name") else "") for e in path)

def inherited_actions(items, stock):
    visited = set()
    while stock is not None:
        name = stock.get("name")
        if name in visited:
            raise ValueError("Book inheritance is cyclic")
        visited.add(name)
        own = stock.findall("property[@class='Action0']")
        if own:
            return unique(own), name
        parent = stock.find("property[@name='Extends']")
        stock = named(items, parent.get("value")) if parent is not None else None
    raise ValueError("Action0 was not found")

def build(items, progression):
    original = [X.tostring(root) for root in (items, progression)]
    for root in (items, progression):
        if any(e.get("name") in {ITEM, PERK, SERIES} for e in root.iter()):
            raise ValueError("Research identifiers already exist")
    book = named(items, STOCK_ITEM)
    node = named(progression, STOCK_PERK)
    complete = named(progression, STOCK_COMPLETE)
    path = ancestry(progression, node)
    action, action_source = inherited_actions(items, book)
    if unique(action.findall("property[@name='Class']")).get("value") != "Eat":
        raise ValueError("Unrecognized native read action class")
    if path[-1].tag != "book" or path[-2].tag != "perks" or node.get("parent") != STOCK_SERIES:
        raise ValueError("Unexpected native progression book shape")
    series = named(progression, STOCK_SERIES)
    series_path = ancestry(progression,series)
    if series.tag != "book_group" or series_path[-2].tag != "skills":
        raise ValueError("Expected separate native book group")
    group_parent = series.get("parent")
    if not group_parent or group_parent in (SERIES,STOCK_SERIES):
        raise ValueError("Expected valid base grouping for native book series")
    named(progression, group_parent)
    book_group = X.Element("book_group",{"name":SERIES,"parent":group_parent,
                                         "name_key":SERIES,"desc_key":SERIES+"Desc",
                                         "long_desc_key":SERIES+"LongDesc"})
    if series.get("icon"):
        book_group.set("icon",series.get("icon"))
    def native_read(perk):
        return unique(e for e in book.iter("triggered_effect") if
                      e.get("trigger") == READ and e.get("action") == "SetProgressionLevel"
                      and e.get("progression_name") == perk)
    native = native_read(STOCK_PERK)
    native_collection = native_read(STOCK_COMPLETE)
    def guards(effect):
        effect_parent=ancestry(book,effect)[-2]
        return [(g,scope) for root,scope in ((effect,"effect"), (effect_parent,"group"))
                for g in root.findall("requirement")]
    guard,scope = unique((g,s) for g,s in guards(native) if g.get("name")=="ProgressionLevel"
                         and g.get("progression_name")==STOCK_PERK)
    expected_guard = {"name":"ProgressionLevel","progression_name":STOCK_PERK,"operation":"Equals","value":"0"}
    if guard.attrib != expected_guard or len(guard) or native.get("level") != "-1":
        raise ValueError("Single-volume action guard diverged")
    if not any(e.get("name") == "PerksUnlocked" and e.get("skill_name")==STOCK_SERIES
               and e.get("operation") == "GTE" and e.get("value")=="7"
               for e,_ in guards(native_collection)):
        raise ValueError("Series completion guard not confirmed")
    reference_field = "progression_name"
    # Never inherit stock book actions, built-in XP, collection requirements or sound.
    item = X.Element("item", name=ITEM)
    X.SubElement(item, "property", name="Stacknumber", value="1")
    use = X.SubElement(item, "property", {"class":"Action0"})
    X.SubElement(use, "property", name="Class", value="Eat")
    group = X.SubElement(item, "effect_group")
    event = X.SubElement(group, "triggered_effect", {**native.attrib, reference_field:PERK})
    X.SubElement(event if scope=="effect" else group, "requirement", {**expected_guard, "progression_name":PERK})
    if set(event.attrib) - {"trigger","action",reference_field,"level","level_offset","operation","value","target"}:
        raise ValueError("Unreviewed stock read-effect field")
    if event.get("target","self").lower() != "self":
        raise ValueError("Read action targets someone else")
    # Research only: standalone progression element using the same stock leaf and ancestor kind.
    # Preserve only schema keys that are relevant to an independent one-level perk, no original effects.
    clone = X.Element(node.tag, name=PERK)
    for field in ("max_level","base_skill_point_cost","description_key","name_key","desc_key","long_desc_key"):
        if field in node.attrib:
            clone.set(field, node.get(field))
    for field in ("description_key","name_key","desc_key","long_desc_key"):
        if field in clone.attrib:
            clone.set(field, PERK + {"name_key":"","long_desc_key":"LongDesc"}.get(field,"Desc"))
    if "parent" in node.attrib:
        clone.set("parent", SERIES)
    if clone.get("max_level") != "1":
        raise ValueError("Expected one-level progression")
    if [X.tostring(root) for root in (items, progression)] != original:
        raise ValueError("Stock XML mutation")
    gate_shapes = [(p.tag,p.get("name"),p.get("operation"),sorted(p.attrib))
                   for p in complete.iter("requirement")]
    progress_patch = X.Element("configs")
    X.SubElement(progress_patch,"append",xpath=xp(series_path[:-1])).append(book_group)
    X.SubElement(progress_patch,"append",xpath=xp(path[:-1])).append(clone)
    item_patch = X.Element("configs")
    X.SubElement(item_patch,"append",xpath="/items").append(item)
    report = {
        "stock_item_xpath":xp(ancestry(items, book)),
        "stock_progression_xpath":xp(path),
        "stock_completion_xpath":xp(ancestry(progression, complete)),
        "stock_action_source":action_source,
        "stock_action_class":"Eat",
        "reference_field":reference_field,
        "read_effect":dict(event.attrib),
        "stock_read_guard":[{k:v for k,v in e.attrib.items() if k in {"name","operation","value","progression_name","level"}}
                            for e in book.iter("requirement")],
        "stock_series_xpath":xp(series_path),
        "stock_series_fields":sorted(series.attrib),
        "stock_progression_fields":sorted(node.attrib),
        "stock_completion_requirements":gate_shapes,
        "sample_item":X.tostring(item, encoding="unicode"),
        "sample_perk_leaf":X.tostring(clone, encoding="unicode"),
        "sample_progression_patch":X.tostring(progress_patch, encoding="unicode"),
        "sample_item_patch":X.tostring(item_patch, encoding="unicode"),
        "mode":"static research; no runtime, distribution, stock progression edits or reward",
    }
    return report

def read(config, output):
    paths = [config/f for f in ("items.xml", "progression.xml")]
    blobs = [p.read_bytes() for p in paths]
    items, prog = map(X.fromstring, blobs)
    book, perk, complete = named(items, STOCK_ITEM), named(prog, STOCK_PERK), named(prog, STOCK_COMPLETE)
    series_parent = ancestry(prog, perk)[-2]
    action, action_source = inherited_actions(items, book)
    actual = {
        "stock_sha256":{p.name:sha256(b).hexdigest() for p,b in zip(paths,blobs)},
        "stock_item_xpath":xp(ancestry(items,book)),
        "stock_progression_xpath":xp(ancestry(prog,perk)),
        "stock_completion_xpath":xp(ancestry(prog,complete)),
        "stock_progression_fields":sorted(perk.keys()),
        "stock_series_fields":sorted(series_parent.keys()),
        "stock_skill_xpath":xp(ancestry(prog,named(prog,STOCK_SERIES))),
        "stock_skill_field_names":sorted(named(prog,STOCK_SERIES).keys()),
        "stock_skill_parent":named(prog,STOCK_SERIES).get("parent"),
        "stock_read_scopes":[{"parent_tag":ancestry(book,e)[-2].tag,
                              "target":e.get("progression_name"),
                              "effect_guard_names":[g.get("name") for g in e.findall("requirement")],
                              "group_guard_names":[g.get("name") for g in ancestry(book,e)[-2].findall("requirement")]}
                             for e in book.iter("triggered_effect") if e.get("action")=="SetProgressionLevel"],
        "stock_progression_max_level":perk.get("max_level"),
        "stock_progression_parent_id":perk.get("parent"),
        "stock_action_source":action_source,
        "stock_action_class":action.findtext("property[@name='Class']") or (
            action.find("property[@name='Class']").get("value") if action.find("property[@name='Class']") is not None else None),
        "stock_read_own_effects":[{k:v for k,v in e.attrib.items() if k in ("action","trigger","progression_name","perk","level","operation","target","value")}
                                  for e in book.iter("triggered_effect") if e.get("trigger")==READ],
        "stock_item_requirements":[dict(e.attrib) for e in book.iter("requirement")],
        "stock_completion_requirements":[dict(e.attrib) for e in complete.iter("requirement")],
        "gameplay_tested":False,
        "production_enabled":False,
    }
    try:
        actual["research_slice"] = build(items,prog)
    except ValueError as err:
        actual["schema_gate_failed"] = str(err)
    output.write_text(json.dumps(actual, ensure_ascii=False, indent=2)+"\n", encoding="utf-8")
    if "schema_gate_failed" in actual:
        raise SystemExit(actual["schema_gate_failed"])

def model_restore(saved):
    result = dict(saved)
    if type(result.get(PERK,0)) is not int or result.get(PERK,0) not in (0,1):
        raise ValueError("Invalid local research level")
    return result

def model_read(saved, reader, owner, item, committed):
    result = model_restore(saved)
    if (committed is True and type(owner) is str and bool(owner.strip())
            and type(reader) is str and reader == owner and item == ITEM):
        result[PERK] = 1
    return result

if __name__ == "__main__":
    cli=argparse.ArgumentParser()
    cli.add_argument("config",type=Path)
    cli.add_argument("output",type=Path)
    a=cli.parse_args()
    read(a.config,a.output)
