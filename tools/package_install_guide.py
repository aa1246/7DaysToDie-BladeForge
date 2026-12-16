"""Ensure the actual player-facing installation guide reaches both archives."""
from zipfile import ZipFile

CLIENT_DLL = "BladeForge/BladeForge.dll"
REQUIRED_MARKERS = {
    "current install section": "## 安装",
    "client vs dedicated": "**client**",
    "dedicated vs client": "**server**",
    "actual source ZIP exclusion": "Source code",
    "vanilla Mods destination": "`Mods`",
    "nested Mary destination": "`Mods/MaryMod/mod`",
    "only one installation": "二选一",
    "original Harmony stays": "`0_TFP_Harmony`",
}

def verify_install_text(data):
    try:
        readme=data.decode("utf-8-sig")
    except UnicodeDecodeError as exc:
        raise ValueError("Install guide is not UTF-8") from exc
    missing=[why for why,mark in REQUIRED_MARKERS.items() if mark not in readme]
    if missing:
        raise ValueError("Install guide missing: "+", ".join(missing))

def verify_install_archive(archive: ZipFile, side):
    if side not in ("client","server"):
        raise ValueError("Unexpected archive side")
    names=archive.namelist()
    if names.count("README.md")!=1:
        raise ValueError("Expected exactly one packaged README.md")
    verify_install_text(archive.read("README.md"))
    actual=names.count(CLIENT_DLL)
    if actual != 1:
        raise ValueError("Expected exactly one shared gameplay DLL in "+side+" archive")
    if side=="server" and any(n.startswith(("BladeForge/Resources/","BladeForge/UIAtlases/")) or n=="BladeForge/MaryModule.xml" for n in names):
        raise ValueError("Client-only files in server archive")
