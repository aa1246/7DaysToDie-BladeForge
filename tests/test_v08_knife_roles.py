import unittest, math
from pathlib import Path
from xml.etree import ElementTree as E
ROOT=Path(__file__).resolve().parents[1]
items={x.get("name"): x for x in E.parse(ROOT/"BladeForge/Config/items.xml").findall("append/item")}
def stat(name,key,tag=None):
    it=items["maryBlade"+name]
    rows=[x for x in it.iter("passive_effect") if x.get("name")==key and x.get("operation")=="base_set" and (tag is None or x.get("tags")==tag)]
    assert len(rows)==1
    return rows[0].get("value")
class Role(unittest.TestCase):
    def test_same_heavy_threshold_less_stamina(self):
        for quality,scale,health in [(1,1,100),(6,1.2,200)]:
            with self.subTest(quality=quality):
                hit=lambda n: math.ceil(health/(scale*float(stat(n,"EntityDamage","secondary"))))
                self.assertEqual(hit("Kukri"),hit("Tang"))
                self.assertLess(hit("Kukri")*float(stat("Kukri","StaminaLoss","secondary")),hit("Tang")*float(stat("Tang","StaminaLoss","secondary")))
    def test_kukri_retains_tradeoffs(self):
        for key,tag in [("AttacksPerMinute","secondary"),("MaxRange",None),("EntityDamage","secondary")]:
            self.assertLess(float(stat("Kukri",key,tag)),float(stat("Tang",key,tag)))
        self.assertLess(float(stat("Bowie","StaminaLoss","secondary")),float(stat("Kukri","StaminaLoss","secondary")))
        charm=lambda n:[float(x) for x in stat(n,"DegradationMax").split(",")]
        self.assertTrue(all(k>t for k,t in zip(charm("Kukri"),charm("Tang"))))
if __name__=="__main__":unittest.main(verbosity=2)
