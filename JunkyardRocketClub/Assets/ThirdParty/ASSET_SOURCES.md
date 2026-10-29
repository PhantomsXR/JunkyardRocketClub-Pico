# 素材来源与授权

核验与下载日期：2026-10-11。下载自创作者官方站点；导入模型/贴图，无下载的脚本或插件。各包原始授权文件位于本目录下的 Kenney 子目录，原始下载内容位于 ArtSource/ThirdParty。

| 作者 / 资源 | 官方来源 | 授权 | 场景用途 |
|---|---|---|---|
| Kenney Survival Kit 2.0 | https://kenney.nl/assets/survival-kit | CC0 1.0 | 瓶体、箱桶、棚布、标牌、工具 |
| Kenney Nature Kit 2.1 | https://kenney.nl/assets/nature-kit | CC0 1.0 | 树木、花草、石头、道路、围栏 |
| Kenney Furniture Kit 2.0 | https://kenney.nl/assets/furniture-kit | CC0 1.0 | 工作桌、取料桌、长椅 |
| Kenney Toy Car Kit 1.2 | https://kenney.nl/assets/toy-car-kit | CC0 1.0 | 发射区路锥；轮胎、金币已导入备用 |
| Kenney Space Kit 1.0 | https://kenney.nl/assets/space-kit | CC0 1.0 | 头锥、喷嘴、尾翼的源模型 |
| Kenney Particle Pack 1.0 | https://kenney.nl/assets/particle-pack | CC0 1.0 | 纪录庆祝闪光 |
| Noto Sans CJK SC Regular | https://github.com/notofonts/noto-cjk | SIL Open Font License 1.1 | 中文 UI；字体原文件与授权随工程保留 |
| STIX Two Math Regular | https://github.com/google/fonts/tree/main/ofl/stixtwomath | SIL Open Font License 1.1 | 多语言 UI / TMP 的 ↶、↷ 回退字形；源字体和 OFL 位于 STIX 子目录 |

CC0 资源可以用于个人与商业项目，也允许改造。未要求署名，但本工程保留创作者与来源。字体遵循 OFL.txt，不单独销售字体。

## 改造与保留

- 从 Survival Kit 的 bottle / bottle-large 分离透明瓶身、纸标签和瓶盖，保留原始轮廓和 UV；改造脚本 ArtSource/adapt_kenney_bottles.py，原始许可保留。
- 从 Space Kit 的 rocket_baseA 分离单片尾翼；改造脚本 ArtSource/adapt_kenney_parts.py，原始资源和许可保留。
- Runtime/Presentation/WorkshopArt.cs 调整摆放、尺寸和部分自然材质颜色。瓶体倒置用于水火箭；模型自身轴向、材质槽和 UV 保留。
- 自制手泵、发射架、胶带、配重、CRT 终端、实体按键、CRT Shader 和音频属于本工程现有素材，不宣称来自 Kenney。
- 旧 AI 贴纸素材未删除，本轮场景和粒子不引用它。

模型与贴图 SHA-256 清单：asset-manifest.json。

## 湖边工坊美术修订

- Poly Haven **Wood Table 001**：Dimitrios Savva / Rico Cilliers，[官方资产页](https://polyhaven.com/a/wood_table_001)，[CC0 授权说明](https://polyhaven.com/license)。官方 CDN 下载 2K 漫反射和 OpenGL 法线贴图，导入 `Art/Textures/PolyHaven`。`WorkshopTimber.shader` 用世界空间三向投影、控制后的木纹明暗和轻微法线细节，统一蜂蜜色木作。下载 URL 与 SHA-256 见 `polyhaven-manifest.json`。
- 木棚、材料架、桌面工具、夹具、松树、雪山、PET 瓶、白色工坊手套和金属弹簧由本工程在 Blender 中原创建模。可编辑 `.blend` 和生成脚本在 `ArtSource/Lakeside`，导出的 FBX 在 `Art/Models/Lakeside`。未复制参考图的模型或贴图。
- 湖水波纹由工程 Shader 生成；CRT 火箭线稿为 UI Toolkit Painter2D 绘制，不使用参考图中的界面截图。
- 湖水、风声和轻鸟鸣为原创合成环境声，源码 `ArtSource/Audio/create_lakeside_ambience.py`。与原有九个反馈效果音分开，跟随声音开关。

- Poly Haven **Kloofendal 48d Partly Cloudy (Pure Sky)**：Greg Zaal / Jarod Guest，[官方资产页](https://polyhaven.com/a/kloofendal_48d_partly_cloudy_puresky)，CC0。2K HDR 用于天空和 Editor 一次性反射采样，来源、校验值见 `polyhaven-sky-manifest.json`。下载 MD5 已与官方 API 清单一致。原程序天空 Shader 保留备用。

远山独立重建源：`ArtSource/Lakeside/create_alpine_ridge.py` / `JRC_AlpineRidge.blend`；9457 顶点、18432 三角形，工程原创。PET 纵向压筋版为 4864 三角形。

## V28 多语言字体（2026-10-29）

Noto 原字体用于 12 种语言和玩家名称；五组 UI/TMP 预热图集与两组回退图集由 `Editor/ClubLocaleFontBuilder.cs` 在 Unity 中生成，位于 `Resources/Localization/Fonts`。STIX 官方字体由 Google Fonts 的上述仓库取得，不包含第三方执行脚本；未采用的 Noto Symbols 候选已清理。字体遵循各自 OFL，不单独销售字体。
