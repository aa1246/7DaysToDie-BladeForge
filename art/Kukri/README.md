# 库克里游戏资源
用 Blender 在抽象游戏坐标中生成的虚构渲染道具，不是制造图。运行 `blender -b -t 6 -P art/Kukri/build_kukri.py -- preview`；用 `python art/Kukri/export_kukri_icon.py preview/Kukri-preview.png <icon.png>` 制作图标，再用 `python art/Kukri/check_kukri.py <mesh> <icon> <webp>` 校验网格及图片。预览不是游戏截图。
