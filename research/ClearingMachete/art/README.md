# 开山刀 · 隔离游戏美术原型

独立的概念阶段游戏模型，不能单独安装。只供玛丽刀系锻造后续版本接入；未加入日式短刀版本，不代表可玩发布。模型和图标均为原创，采用宽阔钝圆游戏剪影、低反光石墨灰与苔绿色防滑纹理，不使用现实制造尺寸、零件图或标记。

```sh
blender -b -t 4 -P art/build_clearing.py -- preview
python art/export_clearing_icon.py preview/ClearingMachete-preview.png package/UIAtlases/ItemIconAtlas/maryBladeClearingMachete.png
cp preview/ClearingMachete.mse package/Resources/ClearingMachete.mse
python art/check_clearing.py package/Resources/ClearingMachete.mse package/UIAtlases/ItemIconAtlas/maryBladeClearingMachete.png preview/ClearingMachete-preview.png
```

`ClearingMachete.blend` 可编辑；MSE1 文件与前两款使用相同的展示格式，+Y 为画面延伸方向。PNG 为 Blender 离线渲染，不是游戏截图。未编译或运行新的游戏代码。
