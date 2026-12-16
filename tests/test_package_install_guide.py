import io
import sys
import unittest
from pathlib import Path
from zipfile import ZipFile
root=Path(__file__).resolve().parents[1]
sys.path.insert(0,str(root/"tools"))
from package_install_guide import CLIENT_DLL, REQUIRED_MARKERS, verify_install_archive, verify_install_text

def archive(readme, dll=False):
    b=io.BytesIO()
    with ZipFile(b,"w") as z:
        if readme is not None:z.writestr("README.md",readme)
        if dll:z.writestr(CLIENT_DLL,b"stub for archive layout test")
    return ZipFile(b)

class InstallGuide(unittest.TestCase):
    docs=(root/"README.md").read_bytes()
    def test_guidance_has_all_markers(self):
        verify_install_text(self.docs)
        for why,marker in REQUIRED_MARKERS.items():
            with self.subTest(missing=why),self.assertRaisesRegex(ValueError,"Install guide missing"):
                verify_install_text(self.docs.replace(marker.encode(),b"omitted"))
    def test_each_side_gets_guide(self):
        for side,dll in (("client",True),("server",False)):
            with self.subTest(side=side),archive(self.docs,dll) as z:
                verify_install_archive(z,side)
    def test_wrong_side_rejected(self):
        for side,dll in (("client",False),("server",True)):
            with self.subTest(side=side), archive(self.docs,dll) as z, self.assertRaisesRegex(ValueError,"DLL presence"):
                verify_install_archive(z,side)
    def test_missing_and_non_utf8_readme_rejected(self):
        with archive(None) as z, self.assertRaisesRegex(ValueError,"exactly one"):
            verify_install_archive(z,"server")
        with archive(b"\xff") as z,self.assertRaisesRegex(ValueError,"UTF-8"):
            verify_install_archive(z,"server")
    def test_unexpected_side_rejected(self):
        with archive(self.docs) as z,self.assertRaisesRegex(ValueError,"Unexpected"):
            verify_install_archive(z,"generic")

if __name__=="__main__":
    unittest.main(verbosity=2)
