# Terrain 地形灰模

本阶段只建立地形结构和桌面兼容性预览，未替换正式地图，未打包。

- 原生编辑场景：`JunkyardRocketClub/Assets/JunkyardRocketClub/Scenes/XRTerrainGroundAuthoring.unity`
- TerrainData 与三层可绘制 TerrainLayer：`JunkyardRocketClub/Assets/JunkyardRocketClub/Art/Terrain/LakePark/`
- 桌面预览 Prefab：同目录下的 `LakeParkTerrainPreview.prefab`
- 生成入口：编辑器命令桥 `terrain-ground-graybox`。重新生成会覆盖本阶段的灰模高度场、图层、预览场景和预览 Prefab。

湖盆、岸坡、环湖路及外围缓丘来自同一份 129×129 高度场。灰色表示地形及图层过渡，保留的建筑和植被用于判断原有场景位置关系。灰模没有最终草地贴图和新增草簇。

树木和灌木在预览中已按高度场重新落地。原导入模型把路灯、花卉等按材质合并，部分装饰仍使用原来的高度；正式接入前需要拆分并重新贴地。当前预览不作为可直接替换正式地图的完成版。

原生 Terrain 在本项目 Unity 6000.6.5f1 中的 `SampleHeight` 测试未正确跟随父节点旋转和缩放，具体测量见 `native-terrain-transform-probe.json`。因此源场景保留可雕刻、可绘制的 Terrain，桌面预览从同一高度场烘焙为一张连续网格，使用 Terrain 的图层权重贴图。两种地面不会同时显示。

预览地面为 24,384 个三角形、12,289 个顶点，使用 16 位索引和不透明哑光材质。它不包含毛发层、透明草片、噪声法线或抖动淡出。此预算和编辑器坐标验证不代表头显帧率或舒适度已通过实机测试。

`validation.txt` 记录高度场一致性、桌面位姿采样、碰撞体及正式场景保护检查。`06-tabletop-heightfield-only.png` 隐藏水面和场景物件，用于直接检查湖盆与地形高差；`04-tabletop-terrain-context.png` 与 `05-tabletop-terrain-low.png` 用于查看场景关系。

参考资料：

- [Unity 6.6 Terrain 高度场](https://docs.unity.com/en-us/engine/6000.6/manual/creating-environments/script-terrain/terrain-height)
- [Terrain Layer](https://docs.unity3d.com/6000.6/Documentation/Manual/class-TerrainLayer.html)
- [URP Terrain Lit](https://docs.unity3d.com/6000.6/Documentation/Manual/urp/shader-terrain-lit.html)
