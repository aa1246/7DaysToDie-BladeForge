import json, unittest
from xml.etree import ElementTree as X
from itertools import product
from reading_probe import *

ITEMS = """<items>
<item name="bookBarBrawling1BasicMoves">
<property name="Extends" value="bookTemplate"/>
<effect_group><triggered_effect trigger="onSelfPrimaryActionEnd" action="SetProgressionLevel" progression_name="perkBarBrawling1BasicMoves" level="-1"><requirement name="ProgressionLevel" progression_name="perkBarBrawling1BasicMoves" operation="Equals" value="0"/></triggered_effect><triggered_effect trigger="onSelfPrimaryActionEnd" action="SetProgressionLevel" progression_name="perkBarBrawling8Complete" level="-1"><requirement name="PerksUnlocked" skill_name="skillBarBrawling" operation="GTE" value="7"/></triggered_effect><triggered_effect trigger="onSelfPrimaryActionEnd" action="GiveExp" exp="50"/></effect_group>
</item>
<item name="bookTemplate"><property class="Action0"><property name="Class" value="Eat"/></property></item>
</items>"""
PROGRESSION = """<progression><attributes><attribute name="attVanillaBooks"/></attributes><skills><book_group name="skillBarBrawling" parent="attVanillaBooks"/></skills><perks><book name="perkBarBrawling1BasicMoves" parent="skillBarBrawling" max_level="1" desc_key="stock"/><book name="perkBarBrawling8Complete" parent="skillBarBrawling" max_level="1"/></perks></progression>"""

class Probe(unittest.TestCase):
    def fresh(self):
        return X.fromstring(ITEMS), X.fromstring(PROGRESSION)
    def test_isolated(self):
        a,b=self.fresh()
        before=X.tostring(a),X.tostring(b)
        report=build(a,b)
        self.assertEqual((X.tostring(a),X.tostring(b)),before)
        self.assertIn(SERIES,report["sample_perk_leaf"])
        self.assertNotIn("Stock",report["sample_item"])
        for old in (STOCK_ITEM,STOCK_PERK,"GiveExp","Extends","PlaySound"):
            self.assertNotIn(old,report["sample_item"])
        self.assertEqual(report["stock_action_source"], "bookTemplate")
        self.assertNotIn(STOCK_COMPLETE,report["sample_item"])
        e=X.fromstring(report["sample_item"]).find("effect_group/triggered_effect")
        self.assertEqual(e.get("level"),"-1")
        self.assertEqual(e.find("requirement").attrib,{"name":"ProgressionLevel","progression_name":PERK,"operation":"Equals","value":"0"})
    def test_append_targets_do_not_replace_stock_nodes(self):
        a,b=self.fresh()
        report=build(a,b)
        for root,key,ids in ((a,"sample_item_patch",[ITEM]),(b,"sample_progression_patch",[SERIES,PERK])):
            before = {e.get("name"):X.tostring(e) for e in root.iter() if e.tag in ("item","book","book_group")}
            patch=X.fromstring(report[key])
            appended=[]
            for op in patch:
                self.assertEqual(op.tag,"append")
                target=op.get("xpath").split("/")[2:]
                collection=root if not target else root.find("/".join(target))
                self.assertIsNotNone(collection)
                for child in op:
                    self.assertNotIn(child.get("name"),before)
                    collection.append(child)
                    appended.append(child.get("name"))
            self.assertEqual(appended,ids)
            for id,xml in before.items():
                self.assertEqual(X.tostring(named(root,id)),xml)
    def test_ambiguity_stops(self):
        a,b=self.fresh()
        group=a.find("item/effect_group")
        group.append(X.fromstring(X.tostring(group[0])))
        with self.assertRaises(ValueError):build(a,b)
    def test_cycle_stops(self):
        a,b=self.fresh()
        child=named(a,"bookTemplate")
        child.remove(child[0])
        X.SubElement(child,"property",name="Extends",value=STOCK_ITEM)
        with self.assertRaisesRegex(ValueError,"cyclic"):build(a,b)
    def test_native_guard_group_scope(self):
        a,b=self.fresh()
        group=a.find("item/effect_group")
        own=group.find("triggered_effect")
        guard=own.find("requirement")
        own.remove(guard)
        group.insert(0,guard)
        result=X.fromstring(build(a,b)["sample_item"])
        self.assertEqual(result.find("effect_group/requirement").get("progression_name"),PERK)
        self.assertIsNone(result.find("effect_group/triggered_effect/requirement"))
    def test_target_stops(self):
        a,b=self.fresh()
        a.find("item/effect_group/triggered_effect").set("target","other")
        with self.assertRaises(ValueError):build(a,b)
    def test_conflict_stops(self):
        a,b=self.fresh()
        X.SubElement(b,"perk",name=PERK)
        with self.assertRaises(ValueError):build(a,b)
    def test_progression_permutations(self):
        for level,same,right,committed in product([0,1],repeat=4):
            with self.subTest(level=level,same=same,right=right,committed=committed):
                original={STOCK_PERK:1,STOCK_COMPLETE:0,"perkDeepCuts":5,PERK:level}
                reader="local" if same else "remote"
                item=ITEM if right else STOCK_ITEM
                updated=model_read(original,reader,"local",item,bool(committed))
                self.assertEqual(updated[PERK],int(level or (same and right and committed)))
                self.assertEqual({k:v for k,v in updated.items() if k!=PERK},
                                 {k:v for k,v in original.items() if k!=PERK})
                restored=model_restore(json.loads(json.dumps(updated)))
                self.assertEqual(restored,updated)
                self.assertEqual(model_read(restored,reader,"local",item,bool(committed)),updated)
                self.assertEqual(original[PERK],level)
    def test_invalid_identity_and_commit_never_grant(self):
        for bad_id in (None,""," ","\t",0,False,[],{}):
            with self.subTest(id=bad_id):
                self.assertEqual(model_read({},bad_id,bad_id,ITEM,True),{})
        for bad_commit in (0,1,"true","false",None,[],{}):
            with self.subTest(commit=bad_commit):
                self.assertEqual(model_read({},"local","local",ITEM,bad_commit),{})
        self.assertEqual(model_read({},"local","local",ITEM,True),{PERK:1})
    def test_invalid_state_stops(self):
        for v in (-1,2,True,None,"1"):
            with self.subTest(v=v),self.assertRaises(ValueError):model_restore({PERK:v})

if __name__ == "__main__":
    unittest.main(verbosity=2)
