"""Check the single canonical book pool used by both install archives."""
from fractions import Fraction
from xml.etree import ElementTree as ET

BOOKS = tuple(f"maryBladeButcherRead{i:02d}" for i in range(1, 8))


def validate_book_loot(xml):
    overlay = ET.fromstring(xml)
    group = overlay.find("./insertBefore/lootgroup")
    selector = overlay.find("./append/item")
    if group is None or selector is None or selector.get("group") != group.get("name"):
        raise ValueError("Invalid shared Butcher loot overlay")
    if selector.get("count") != "1" or group.get("count") != "1" or selector.get("prob") != "7":
        raise ValueError("Keep a single native draw with seven-volume weight")
    expected = {(name, op): weight for name in BOOKS
                for op,weight in (("LT", Fraction(1)), ("GTE", Fraction(1, 4)))}
    for row in list(group):
        req = row.find("requirement")
        key = (row.get("name"), req.get("operation") if req is not None else None)
        if key not in expected or Fraction(row.get("prob")) != expected.pop(key):
            raise ValueError(f"Invalid or duplicate read/unread loot coverage: {key}")
    if expected:
        raise ValueError("All seven books must be present on both sides")
