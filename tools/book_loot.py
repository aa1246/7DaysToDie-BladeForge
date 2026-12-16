"""Build the dedicated-server loot overlay from the canonical client overlay."""
from copy import deepcopy
from xml.etree import ElementTree as ET

# Volumes with an implemented and validated dedicated-to-guest runtime path.
DEDICATED_BOOKS = ("maryBladeButcherRead05", "maryBladeButcherRead06")


def dedicated_book_loot(client_xml):
    overlay = deepcopy(ET.fromstring(client_xml))
    group = overlay.find("./insertBefore/lootgroup")
    selector = overlay.find("./append/item")
    if group is None or selector is None or selector.get("group") != group.get("name"):
        raise ValueError("Invalid base Butcher loot overlay")
    for row in list(group):
        if row.get("name") not in DEDICATED_BOOKS:
            group.remove(row)
    for name in DEDICATED_BOOKS:
        if len(group.findall(f"item[@name='{name}']")) != 2:
            raise ValueError(f"Missing read/unread loot pair for {name}")
    # Preserve the stock per-volume baseline rather than concentrating the
    # seven-volume weight on the two currently supported books.
    selector.set("prob", str(len(DEDICATED_BOOKS)))
    return ET.tostring(overlay, encoding="utf-8", xml_declaration=True)
