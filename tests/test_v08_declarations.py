"""Guard the v0.8 six-weapon declaration contract, not engine combat values."""
import csv
import re
import unittest
from pathlib import Path
from xml.etree import ElementTree as X

ROOT=Path(__file__).resolve().parents[1]
CONFIG=ROOT/"BladeForge/Config"
WEAPONS={
    "maryBladeSeax":(10,12), "maryBladeTanto":(15,24),
    "maryBladeClearingMachete":(25,32), "maryBladeBowie":(40,44),
    "maryBladeKukri":(55,56), "maryBladeTang":(75,66),
}
STATS=("EntityDamage","AttacksPerMinute","StaminaLoss")

class Declarations(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.items={e.attrib["name"]:e for e in X.parse(CONFIG/"items.xml").findall("append/item")}
        with (CONFIG/"Localization.csv").open(encoding="utf-8-sig",newline="") as f:
            cls.text={r["Key"]:r for r in csv.DictReader(f)}
    def test_six_supported_blades(self):
        given={k for k,v in self.items.items() if v.find("property[@name='UnlockedBy']") is not None and
             any(x.get("name")=="EntityDamage" for x in v.iter("passive_effect"))}
        self.assertEqual(given,set(WEAPONS))
    def test_light_heavy_declarations_are_unambiguous(self):
        for id in WEAPONS:
            weapon=self.items[id]
            if weapon.find("effect_group") is None:self.fail(id)
            for phase in ("primary","secondary"):
                for stat in STATS:
                    with self.subTest(id=id,phase=phase,stat=stat):
                        rows=[e for e in weapon.iter("passive_effect") if e.get("name")==stat and
                            e.get("operation")=="base_set" and phase in e.get("tags","").split(",")]
                        self.assertEqual(len(rows),1)
                        self.assertGreater(float(rows[0].get("value")),0)
                        self.assertNotIn("tier",rows[0].attrib)
    def test_preserve_two_magazine_declaration_and_localized_q1(self):
        for id,(forge,knife) in WEAPONS.items():
            with self.subTest(id=id):
                prop=self.items[id].find("property[@name='UnlockedBy']")
                self.assertEqual(set(prop.get("value").split(",")),{"craftingBlades","craftingWorkstations"})
                r=self.text[id+"Desc"]
                cn=next(val for key,val in r.items() if key and key.lower()=="schinese")
                self.assertRegex(cn,rf"《锻造指南》进度{forge}(?!\d)")
                self.assertRegex(cn,rf"《刀剑客》进度{knife}(?!\d)")
    def test_do_not_activate_experimental_perks_in_item_declarations(self):
        raw=(CONFIG/"items.xml").read_text(encoding="utf-8-sig")
        self.assertIsNone(re.search(r"maryButcher(?:Vol|Research)|ClearingSweepExperimental",raw,re.I))

if __name__=="__main__":
    unittest.main(verbosity=2)
