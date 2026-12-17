# 萨克斯刀 · Unity 画面资源

原创低多边形虚构游戏道具，仅用于游戏表现。文件中的数值是归一化游戏显示坐标，不是实物数据。没有使用第三方刀具模型、制造商商标或原版资源作为生成素材。

- `Seax.blend`：可编辑原始网格、材质、预览灯光。
- `build_seax.py`：用 Blender 重建网格、材质、预览图和 Unity 读取的 `Seax.mse`。
- `export_icon.py`：从该 Blender 渲染生成 128×128 RGBA 物品栏图标。
- 游戏运行时不加载 Blender 文件，也不修改世界场景。

游戏客户端从原版 held item 工厂拿到合法的独立模型实例后，才尝试替换该模组物品的刚体网格显示，保留原版手部连接、动画和物理组件。模型资源缺失、原版套件有多套网格、渲染器类型不兼容、挂点方向不明确或着色器不可用，都保留原版猎刀外观。掉落、服务器、本体及其他物件不改。预览图为 Blender 实际网格离线渲染，不是 Windows 游戏截图。


### RC36 装饰系列

用 `python3 art/ornate_collection.py 原RC35的Resources目录 BladeForge --preview preview.png` 构建六个新 MSE、透明物品图标和离线网格排版。预览依赖 NumPy 和 Pillow；没有替换 Unity 材质以外的游戏系统，也没有实际制造用途。
