# MR tabletop Meadow 地形层次

已接入正式 XRAssemblyWorkshop 场景和 XRAssemblyStage prefab；不生成安装包。

- 外围三处低缓坡、一处浅凹和局部短坡肩；最高抬升约 0.028 米（原画坐标），沿用原有场地人数缩放。单人实际最高抬升约 3.6 厘米，四人约 4.3 厘米。
- 建筑基座及四个发射位保护区保持原高度，所有对象的 XZ 位置、旋转与缩放保持不变。树木、灌木仅沿 Y 方向贴合新地面；路灯、风向袋等通过烘焙网格贴地。
- 湖面位置、范围和既有移动端水 Shader 保留。局部岸坡、岸石大小和埋入深度变化，以及宽窄不一的沙草过渡，缓解等宽环状观感。水边内沿保持低于湖面。
- 草地使用 420 簇、1,260 片不透明草叶，共 6,300 个三角面；高度、密度分区变化，外围降低并稀疏。保留现有风、手部推压、发射位遮罩和减少动态效果偏好。
- 备用草网格与柔和外裙同步贴地；外缘仍淡出到真实桌面。没有草壳、透明毛发或 dither。
- 只有新地表材质启用坡面明暗。主光、环境光、曝光和反射配置不变；水平面的基础亮度维持原值，坡面局部有明暗变化。
- 所有地形和植被网格在 Editor 预生成；运行时不重建地形、不新增碰撞体，也不改变真实尺寸的火箭模拟世界。
- 原有 UI 布局、按钮、说明文字、出现/消失/切换/翻页动画未改。

## 验证

Editor authoring 检查 8 项通过；Play Mode 检查 35 项通过，运行时错误为 0。覆盖 1–4 人场地、发射位/组装位、手部遮挡、备用草路径、草地材质预算、移动端水 Shader，以及自由 MR 隐藏/恢复。全部存储景观网格（含未激活发射台与备用草）共 98,367 个三角面。未做头显性能计时，未打包。

## 预览与复现

- `00-before-overview.png`：修改前。
- `01-after-overview.png`：修改后总览。
- `02-after-hills.png`、`03-after-shore.png`：缓坡与湖岸近景。
- `runtime-1-players.png` 至 `runtime-4-players.png`：实际 Play Mode 人数切换。
- `authoring-validation.txt`、`validate-meadow-relief-acceptance.json`：具体检查结果。

打开 `Assets/JunkyardRocketClub/Scenes/XRAssemblyWorkshop.unity` 即可查看正式场景。选中 XR Assembly Stage 的 XRSharedArenaLayout，沿用既有“编辑器预览人数”可查看 1–4 人。

作者工具位于 `Editor/XRMeadowReliefEditor.cs`。通过现有 Editor 桥接命令 `meadow-relief-apply` 可按原始 FBX 和备用草源网格重新烘焙，不累计变形。`vegetation-base.json` 保存原始植被 Y；植被数量变化时工具会要求审查该基础记录。`validate-meadow-relief` 运行上述 Play Mode 检查。
