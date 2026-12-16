import csv
import io
import tempfile
import unittest
from pathlib import Path
from xml.etree import ElementTree as X
from zipfile import ZipFile
from check_butcher_archive import validate,ITEMS,PERKS,GROUP

class ArchiveChecks(unittest.TestCase):
    def archive(self,path,ver="0.9.0",skip=None):
        i=X.Element("configs")
        p=X.Element("configs")
        X.SubElement(p,"book_group",name=GROUP)
        for x in sorted(ITEMS):
            if x==skip: continue
            el=X.SubElement(i,"item",name=x)
            X.SubElement(el,"triggered_effect",action="SetProgressionLevel",
                trigger="onSelfPrimaryActionEnd",progression_name=x.replace("maryBladeButcherRead","perkMaryBladeButcher"))
        for x in sorted(PERKS): X.SubElement(p,"book",name=x,parent=GROUP)
        loc=io.StringIO(newline="")
        w=csv.writer(loc)
        w.writerow(("Key","english","schinese","tchinese"))
        for x in sorted(ITEMS|PERKS):
            w.writerow((x,"Test","测试","測試"))
            w.writerow((x+"Desc","Text","说明","說明"))
        with ZipFile(path,"w") as z:
            for name,value in {
                "Config/items.xml":X.tostring(i),"Config/progression.xml":X.tostring(p),
                "Config/Localization.csv":loc.getvalue(),"MaryBladeForge.dll":"test bytes only",
                "ModInfo.xml":f"<xml><Version value='{ver}'/></xml>"
            }.items():z.writestr("BladeForge/"+name,value)

    def test_valid_fixture(self):
        with tempfile.TemporaryDirectory() as d:
            p=Path(d)/"complete.zip"
            self.archive(p)
            self.assertIn("Gameplay validation is a separate",validate(p))

    def test_renamed_previous_release(self):
        with tempfile.TemporaryDirectory() as d:
            p=Path(d)/"looks-090.zip"
            self.archive(p,"0.8.1")
            with self.assertRaisesRegex(ValueError,"not a renamed old ZIP"):validate(p)

    def test_partial_book_list(self):
        with tempfile.TemporaryDirectory() as d:
            for item in ITEMS:
                p=Path(d)/"partial.zip"
                self.archive(p,skip=item)
                with self.assertRaisesRegex(ValueError,"Incomplete or duplicated"):validate(p)

    def test_install_does_not_include_research(self):
        with tempfile.TemporaryDirectory() as d:
            p=Path(d)/"leak.zip"
            self.archive(p)
            with ZipFile(p,"a") as z:z.writestr("BladeForge/research/Logic.cs","")
            with self.assertRaisesRegex(ValueError,"Test files"):validate(p)

if __name__=="__main__":unittest.main()
