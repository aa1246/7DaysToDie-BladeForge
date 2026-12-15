# 日式短刀 · 游戏美术资源

原创虚构道具，使用归一化游戏坐标，无现实尺寸或制作说明。可编辑资源为 `Tanto.blend`；Blender 建模和渲染由 `build_tanto.py` 生成。深灰冷钢、暗色布缠纹与小面积旧黄铜饰圈构成与萨克斯刀不同的图标和手持剪影。

```sh
blender -b -t 4 -P art/build_tanto.py -- preview
python art/export_tanto_icon.py preview/Tanto-preview.png package/UIAtlases/ItemIconAtlas/maryBladeTanto.png
cp preview/Tanto.mse package/Resources/Tanto.mse
python art/check_tanto.py package/Resources/Tanto.mse package/UIAtlases/ItemIconAtlas/maryBladeTanto.png preview/Tanto-preview.png
```

使用同套 MSE1 读取格式和本机手持外观接口：+Y 指向刀身、+Z 为画面深度、手部视觉原点为零。预览为离线 Blender 网格渲染，不是游戏截图。尚未在 Windows 游戏中确认手持对齐。
