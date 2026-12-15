"""Separate offline development checks from releasing a newly built game DLL.

The receipt proves which inputs and references the build used. It does not
assert that those references came from a verified game build, or that the
game has been played. Record/verify the game distribution independently.
"""
import argparse
import hashlib
import json
from pathlib import Path
from xml.etree import ElementTree as ET

ROOT=Path(__file__).resolve().parents[1]
BINARY=Path("BladeForge/BladeForge.dll")
RECEIPT=Path("qa/verified-build.json")
REFS=("Assembly-CSharp.dll","UnityEngine.CoreModule.dll","0Harmony.dll")
TRACK=("src","BladeForge")

def digest(data):
    return hashlib.sha256(data).hexdigest()

def tree(root):
    names=sorted({p.relative_to(root).as_posix() for base in TRACK for p in (root/base).rglob("*")
                  if p.is_file() and p.relative_to(root)!=BINARY})
    if not names or not any(n.startswith("src/") and n.endswith(".cs") for n in names):
        raise ValueError("Source tree not present")
    return digest(json.dumps({n:digest((root/n).read_bytes()) for n in names},
                             sort_keys=True,separators=(",",":")).encode())

def require_pe(data,name):
    if len(data)<512 or data[:2]!=b"MZ":
        raise ValueError(f"{name} is not a managed build input")
    p=int.from_bytes(data[60:64],"little")
    if data[p:p+4]!=b"PE\x00\x00" or b"BSJB" not in data:
        raise ValueError(f"{name} does not contain .NET metadata")

def inventory(root):
    r=(root/BINARY).read_bytes()
    require_pe(r,BINARY.name)
    ver=ET.parse(root/"BladeForge/ModInfo.xml").find("Version").get("value")
    return {"mod_version":ver,"source_sha256":tree(root),"dll_sha256":digest(r)}

def stamp(root,refs,version):
    if version!="3.5.0":
        raise ValueError("Target this candidate at V3.5.0; use other refs only in a separate compatibility lane")
    if len(refs)!=3:raise ValueError("Exactly three official build references are required")
    official={}
    for name,path in zip(REFS,refs):
        data=Path(path).read_bytes()
        require_pe(data,name)
        official[name]=digest(data)
    record={"schema":1,"game_target":version,"ref_digests":official,**inventory(root)}
    path=root/RECEIPT
    path.parent.mkdir(parents=True,exist_ok=True)
    temp=path.with_suffix(".tmp")
    temp.write_text(json.dumps(record,indent=2,sort_keys=True)+"\n",encoding="utf-8")
    temp.replace(path)
    return record

def verify(root):
    path=root/RECEIPT
    if not path.is_file():
        raise ValueError("No build receipt. Run build.sh with verified V3.5.0 references; never package the previous DLL.")
    record=json.loads(path.read_text())
    if record.get("schema")!=1 or record.get("game_target")!="3.5.0":
        raise ValueError("Build receipt target does not match")
    if set(record.get("ref_digests",{}))!=set(REFS) or any(
       not isinstance(t,str) or len(t)!=64 or set(t)-set("0123456789abcdef") for t in record["ref_digests"].values()):
        raise ValueError("Missing reference fingerprints")
    for k,v in inventory(root).items():
        if record.get(k)!=v:
            raise ValueError(f"Build receipt is stale: {k}")
    return record

if __name__=="__main__":
    p=argparse.ArgumentParser(description=__doc__)
    p.add_argument("action",choices=("stamp","verify"))
    p.add_argument("--target",default="3.5.0")
    p.add_argument("references",nargs="*")
    a=p.parse_intermixed_args()
    try:
        out=stamp(ROOT,a.references,a.target) if a.action=="stamp" else verify(ROOT)
    except (OSError,ValueError,KeyError,AttributeError,ET.ParseError) as e:
        raise SystemExit(str(e))
    print("Verified source and assembly provenance for",out["mod_version"],"/ target",out["game_target"])
