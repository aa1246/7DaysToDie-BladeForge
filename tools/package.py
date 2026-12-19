from pathlib import Path
from xml.etree import ElementTree as ET
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo
import hashlib
from release_gate import verify as verify_build
from package_install_guide import verify_install_archive, verify_install_text
from book_loot import validate_book_loot

root=Path(__file__).resolve().parents[1]
verify_build(root)
module=root/'BladeForge'
version=ET.parse(module/'ModInfo.xml').find('Version').get('value')
module_paths={p.relative_to(root).as_posix():p.read_bytes() for p in module.rglob('*') if p.is_file()}
client_entries={
    'BladeForge/ModInfo.xml',
    'BladeForge/MaryModule.xml',
    'BladeForge/BladeForge.dll',
    'BladeForge/Config/items.xml',
    'BladeForge/Config/buffs.xml',
    'BladeForge/Config/loot.xml',
    'BladeForge/Config/recipes.xml',
    'BladeForge/Config/progression.xml',
    'BladeForge/Config/Localization.csv',
    'BladeForge/Config/XUi_InGame/windows.xml',
    'BladeForge/Resources/Seax.mse',
    'BladeForge/Resources/Tanto.mse',
    'BladeForge/Resources/ClearingMachete.mse',
    'BladeForge/Resources/Bowie.mse',
    'BladeForge/Resources/Kukri.mse',
    'BladeForge/Resources/Tang.mse',
    'BladeForge/UIAtlases/ItemIconAtlas/maryBladeTang.png',
    'BladeForge/UIAtlases/ItemIconAtlas/maryBladeKukri.png',
    'BladeForge/UIAtlases/ItemIconAtlas/maryBladeBowie.png',
    'BladeForge/UIAtlases/ItemIconAtlas/maryBladeClearingMachete.png',
    'BladeForge/UIAtlases/ItemIconAtlas/maryBladeSeax.png',
    'BladeForge/UIAtlases/ItemIconAtlas/maryBladeTanto.png',
}
for name in ('Arcback','Sawback','Broadcleaver'):
    client_entries.add(f'BladeForge/Resources/{name}.mse')
    client_entries.add(f'BladeForge/UIAtlases/ItemIconAtlas/maryBlade{name}.png')
client_entries.add("BladeForge/UIAtlases/ItemIconAtlas/maryBladeParts.png")
client_entries.update({p[:-4]+'.rgba' for p in client_entries if p.endswith('.mse')})
assert set(module_paths)==client_entries
server_entries={n for n in client_entries if n.startswith('BladeForge/Config/') or n in ('BladeForge/ModInfo.xml','BladeForge/BladeForge.dll')}
validate_book_loot(module_paths['BladeForge/Config/loot.xml'])
docs={p.relative_to(root).as_posix():p.read_bytes() for p in [root/'README.md',root/'CHANGELOG.md',root/'docs/九把进阶刀配方和属性.md']}
verify_install_text(docs['README.md'])
out=root/'dist'
out.mkdir(exist_ok=True)
for side,paths in [('client',client_entries),('server',server_entries)]:
    fname=out/f'BladeForge-v{version}-{side}-PC-V3.5.0.zip'
    files={n:module_paths[n] for n in paths}|docs
    with ZipFile(fname,'w',ZIP_DEFLATED,compresslevel=9) as zipf:
        for name,body in sorted(files.items()):
            info=ZipInfo(name,(2026,1,1,0,0,0))
            info.create_system=3
            info.external_attr=0o100644<<16
            zipf.writestr(info,body,ZIP_DEFLATED,compresslevel=9)
    with ZipFile(fname) as zipf:
        assert zipf.testzip() is None and set(zipf.namelist())==set(files)
        verify_install_archive(zipf,side)
        for name,expected in files.items():
            assert zipf.read(name)==expected
    print(fname.name,hashlib.sha256(fname.read_bytes()).hexdigest())
