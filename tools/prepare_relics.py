"""Stage reviewed artwork and metadata for the 1.0.7 game build."""
from pathlib import Path
from xml.etree import ElementTree as ET

root=Path(__file__).resolve().parents[1]
version=ET.parse(root/'BladeForge/ModInfo.xml').find('Version').get('value')
if version=='1.0.7':raise SystemExit(0)
assert version=='1.0.6'

def edit(name,old,new,c=1):
    p=root/name;s=p.read_text();assert s.count(old)==c,(name,old);p.write_text(s.replace(old,new))
edit('art/relics.py','h[axis]=sign','h[axis]=sign if rows[0][0]<rows[-1][0] else -sign')
edit('art/relics.py','The broken arch on the cleaver floats clear of the grip.','The broken arch on the cleaver curves around the grip.')
edit('art/relic_studio.py','eight UV islands','eight material groups')
edit('BladeForge/ModInfo.xml','库克里、唐风横刀。','库克里、唐风横刀、弧背猎刀、锯背长刀和宽刃斩刀。')
edit('BladeForge/ModInfo.xml','1.0.6','1.0.7')
edit('BladeForge/MaryModule.xml','max="6"','max="9"',2)
edit('src/ButcherSessionStatus.cs','Build = "v1.0.6"','Build = "v1.0.7"')
edit('tools/package.py','assert set(module_paths)==client_entries', '''client_entries.update({p[:-4]+'.rgba' for p in client_entries if p.endswith('.mse')})
assert set(module_paths)==client_entries''')
edit('tests/blade-art/Program.cs','if(k<6)foreach','foreach')
edit('tests/blade-art/Program.cs','double duration=SeaxPose.Duration(heavy,k==1,k==2,k==3,k==4,k==5);','double duration=SeaxPose.Duration(heavy,k);')
edit('tests/blade-art/Program.cs','j<=100;','j<=1000;')
edit('tests/blade-art/Program.cs','var key=SeaxPose.Evaluate(heavy,j*duration/100,k==1,k==2,k==3,k==4,k==5);','''var key=SeaxPose.Evaluate(heavy,j*duration/1000,k);
            if(k<6) {
                var legacy=SeaxPose.Evaluate(heavy,j*duration/1000,k==1,k==2,k==3,k==4,k==5);
                Check(legacy.Roll==key.Roll && legacy.Tilt==key.Tilt);
            }''')
edit('tests/blade-art/Program.cs','j==100)','j==1000)')
edit('tests/blade-art/Program.cs','poses.Count==12','poses.Count==18')
edit('tests/blade-art/Program.cs','72 original albedo and normal maps with separate finish maps, twelve preexisting light/heavy pose curves','legacy generator regression, eighteen light/heavy pose curves')
edit('README.md','[九把刀的新轮廓与材质预览](https://github.com/aa1246/7DaysToDie-BladeForge/blob/master/docs/九刀定型预览.jpg)（实际游戏资源的离线渲染）','''[末世遗珍 · 九把刀全览](https://github.com/aa1246/7DaysToDie-BladeForge/blob/v1.0.7/docs/Relics.jpg) · [鲍伊刀、横刀和斩刀近景](https://github.com/aa1246/7DaysToDie-BladeForge/blob/v1.0.7/docs/RelicsDetail.jpg)

九把刀各有不同的轮廓、护手和旧化纹样。刀脊的磨损、刃口的细小缺口和握柄的缠带，都在武器模型与材质上。预览为离线光照渲染，游戏中的手部、动态刀穗及环境光照以实际画面为准。''')
edit('CHANGELOG.md','## v1.0.6 · 九刀动态刀穗','''## v1.0.7 · 末世遗珍

- 九刀重新建模并重画图标。鸦纹、鎏金花叶、月相银饰与旧铜镶边搭配风化钢、缠布和战损刃口。保留握持长度、配方、伤害和掉落。
- 刀穗通过金属扣连接到每把刀的实际柄尾。弧背猎刀、锯背长刀和宽刃斩刀补全轻重挥刀姿态。
- 贴图在构建时预生成。装载时先写第零层，再生成远景层级。缺损的贴图会触发有限重试，期间显示自制模型的材质底色。
- 九刀主体合计 52,812 个三角面。贴图精度集中在刀面，九套贴图含完整层级的理论占用约 49.5 MiB。专服不含这些资源。
- 客户端与专服同版更新。旧档物品 ID 不变。已做离线测试，尚未实机验证。

## v1.0.6 · 九刀动态刀穗''')
path=root/'art/README.md'
path.write_text('''# 末世遗珍 · v1.0.7

从仓库根目录运行 `python3 art/relic_studio.py` 生成九把游戏道具的网格、材质、透明物品图标和预览图。云端构建使用 NumPy 2.2.6 和 Pillow 11.3.0。仅重建材质可运行 `python3 art/relic_maps.py`。

- `relics.py` 生成轮廓、分层护手、编绳和刀柄镶件。显示尺寸沿用旧物品的纵向范围。
- `relic_maps.py` 为每个材质组按顺序烘焙 RGBA32 颜色、切线空间法线和金属度/光滑度贴图。首组为 512、256、256，其余七组为 256、128、128。每把刀 4,325,376 字节。
- `relic_studio.py` 从 MSE 读回几何，用同一批贴图渲染。预览省略游戏运行时的手部、动态刀穗和场景光照。
- `tests/check_relic_release.py` 检查双端压缩包、网格、贴图和玩法资源。当前版本缺贴图时使用自制刀具的底色，模型文件损坏时会记录警告。

## 历代制作记录

以下为历史版本的工作流和当时的显示行为。

'''+path.read_text())
