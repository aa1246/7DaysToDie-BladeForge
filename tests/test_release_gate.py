"""Synthetic inputs test provenance failure behavior; these are not game references."""
import pathlib
import sys
import tempfile
import unittest
from unittest.mock import patch

sys.path.insert(0,str(pathlib.Path(__file__).resolve().parents[1]/"tools"))
import release_gate as g

class GateTests(unittest.TestCase):
    def setUp(self):
        d=tempfile.TemporaryDirectory()
        self.addCleanup(d.cleanup)
        self.root=pathlib.Path(d.name)
        (self.root/"BladeForge").mkdir()
        (self.root/"src").mkdir()
        (self.root/"src/NewBlade.cs").write_text("class Blade {}")
        (self.root/"BladeForge/ModInfo.xml").write_text('<xml><Version value="0.2.0"/></xml>')
        (self.root/"BladeForge/Config.xml").write_text("<test/>")
        # Deliberately use a stub PE recognizer ONLY for tests of stale-file checking.
        stub=patch.object(g,"require_pe",lambda data,name: None)
        stub.start()
        self.addCleanup(stub.stop)
        self.refs=[]
        for n in g.REFS:
            f=self.root/n
            f.write_bytes(n.encode())
            self.refs.append(f)
        (self.root/g.BINARY).write_bytes(b"test-only synthetic build")

    def seal(self):g.stamp(self.root,self.refs,"3.5.0")
    def test_absent_stamp(self):
        with self.assertRaisesRegex(ValueError,"No build receipt"):g.verify(self.root)
    def test_exact_snapshot(self):
        self.seal()
        self.assertEqual(g.verify(self.root)["mod_version"],"0.2.0")
    def test_old_dll(self):
        self.seal()
        (self.root/g.BINARY).write_bytes(b"old other binary")
        with self.assertRaisesRegex(ValueError,"dll_sha256"):g.verify(self.root)
    def test_gameplay_config_drift(self):
        self.seal()
        (self.root/"BladeForge/Config.xml").write_text("<changed/>")
        with self.assertRaisesRegex(ValueError,"source_sha256"):g.verify(self.root)
    def test_wrong_target(self):
        with self.assertRaisesRegex(ValueError,"V3.5.0"):g.stamp(self.root,self.refs,"3.6.0")
    def test_source_manifest_drift(self):
        self.seal()
        (self.root/"src/NewBlade.cs").write_text("different")
        with self.assertRaisesRegex(ValueError,"source_sha256"):g.verify(self.root)
    def test_source_is_not_in_receipt(self):
        self.seal()
        txt=(self.root/g.RECEIPT).read_text()
        self.assertNotIn(str(self.root),txt)
        self.assertNotIn("class Blade",txt)

if __name__=="__main__":unittest.main()
