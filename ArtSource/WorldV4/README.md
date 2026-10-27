# Lakeside sky, atmosphere and flight terrain

2026-10-27. 原始数学与程序化资产，运行时不需要 Python。测试只在 Unity Editor 中进行，不构建播放器。

## 公开资料与本项目取舍

- [Sean O’Neil, GPU Gems 2, Accurate Atmospheric Scattering](https://developer.nvidia.com/gpugems/gpugems2/part-ii-shading-lighting-and-shadows/chapter-16-accurate-atmospheric-scattering)：阅读单次散射、指数密度、光学深度、Rayleigh / Mie 相位函数及查表部分。项目离线积分两个观察高度的晴天天空，HDR 在线性空间采样；没有复制来源代码。
- [Asirvatham / Hoppe, GPU Gems 2, Terrain Rendering Using GPU-Based Geometry Clipmaps](https://developer.nvidia.com/gpugems/gpugems2/part-i-geometric-complexity/chapter-2-terrain-rendering-using-gpu-based-geometry)：参考近密远疏和边界连续原则。这里是固定发射谷地的同心方环，**不是**随相机移动、流式更新的完整 geometry clipmap。
- [Gameidea 开发者：Making a Stylized Sky Shader With Volumetric Clouds](https://gameidea.org/2025/01/22/making-a-stylized-sky-shader-with-volumetric-clouds/)：阅读作者的 Godot 天空 / 云实现与造型讨论。项目采用世界坐标锚定的曲面云层交点、三维噪声和向阳面明暗，控制移动端片元成本；没有实现文章中的体积步进。
- [Unity 开发者论坛：Introducing the Vector API](https://discussions.unity.com/t/introducing-the-vector-api-in-unity-2022-1/864911) 与 [MeshGenerationContext.Allocate](https://docs.unity.cn/6000.2/Documentation/ScriptReference/UIElements.MeshGenerationContext.Allocate.html)：核对原生线图标、纸张轮廓及渐变网格的绘制和顺时针索引约定。

Hillaire 2020 只取得摘要，全文 PDF 未成功读取，因此不将其列为已完整阅读的实现依据。这里也没有多重散射 LUT、动态昼夜、天气或完整体积云。

## 可复现资产

`bake_atmosphere.py` 使用 numpy，40 段视线积分 × 12 段阳光光学深度积分，球形地球和大气壳。地面与 1500m 两张 256×128 Radiance HDR，太阳高度 48°。Mie g=0.76；加入很小的美术补光，补偿省略的多次散射。运行报告见 `bake-report.json`。

```sh
python3 ArtSource/WorldV4/bake_atmosphere.py
```

Unity 菜单 `Junkyard Rocket Club / Polish / Configure atmospheric sky lookups` 设置为线性、Clamp、无 mipmap、无压缩的二维 HDR 纹理。

`ClubAtmosphere.hlsl` 统一天空颜色和随高度变化的透射率，作用于新地形、工坊木材、卡通材质、湖水和透明瓶 / 液体。近处 8m 保留清晰，远处通过指数密度积分和远端淡出建立层次。天空 LUT 在 0–1500m 插值，当前高度生涯上限 130m 在此范围内。

地形完整半宽 24km，镜头远裁剪 12km。PC 中心 96×96 网格 + 64 环，手机中心 64×64 + 48 环；两边共享边界位置、采样法线与顶点色。中心至约 2km 的环参与静态碰撞，远处只绘制，避免千米级三角面造成物理查询不稳定。该碰撞范围覆盖当前发射谷地；未来若开放自由飞行 / 远距离漫游，需要扩展碰撞流式加载。

保留原始树木模型和摆放修复；本轮没有新增统一树种或随机植树。旧小地块和分离山体在高度模式运行时停用，原始资源保留。

## 视觉验收

见 `Design/WorldAndUIV4/VALIDATION.md` 和该目录的 Unity 截图。手机画面在编辑器横屏预览验证；尚未测量真机 GPU 帧耗、热量和内存。
