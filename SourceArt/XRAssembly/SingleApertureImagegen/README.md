# 单口全息投影底座资产

参考图由内置 **imagegen** 生成。一个共用投影口支持三张材料卡；卡片、文字与投影光效在 Unity 中单独呈现。

- [三视图评审画布](projector-three-views.png)
- 混元输入：[正面](projector-front.png)、[左侧](projector-left.png)、[顶部](projector-top.png)，各自无文字与场景干扰。
- [混元生成结果截图](hunyuan-result.png)：在 Chrome 中将三张图放入对应视图槽位，使用混元 3.1 图生 3D，输出 50 万三角面模型。
- 原始模型：`HunyuanProjector-high.glb`。Blender 可编辑源：`Projector-PBR.blend`。
- [减面与烘焙脚本](prepare_hunyuan.py)、[实际资产报告](asset-report.json)、[图片来源与提示词索引](generation.json)。

Blender 重新展开低模 UV，将原模型的颜色、表面细节与法线烘焙到 1024×1024 贴图，并将光学玻璃校正为设计中的青色。LOD0 为 12000 三角面，LOD1 为 4800 三角面。实际归一化后尺寸约 32×19.1×5.1cm；生成图用于造型参考，尺寸以资产报告为准。

导出至 Unity 的 `Resources/XRAssembly`：`Projector.fbx`、`ProjectorLOD1.fbx`、BaseColor、Normal 与 Mask。BaseColor 使用 sRGB；Normal 和 Mask 使用线性数据。Mask 的 R 为金属度、A 为光滑度；法线为切线空间。运行时共用一套材质和贴图，原生 LODGroup 负责两档切换。

在独立 Blender 后台场景执行 `prepare_hunyuan.py` 可以重建该资产。Unity 菜单 **Junkyard Rocket Club → XR Hologram → Prepare baked PBR artwork (no build)** 配置纹理导入与材质。先前 `../references` 中的三口 Blender 渲染图已被本目录替代，不再用于混元生成。
