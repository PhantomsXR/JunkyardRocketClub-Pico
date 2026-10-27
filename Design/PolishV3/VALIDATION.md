# 画面与体验打磨 v3：Unity 验证

2026-10-26，Unity 6000.6.5f1。所有运行均在 Unity Editor Play 模式完成；没有 Player 构建、平台切换或发布。手机采用原生 Input System 触控模拟，保持横屏。

## 2026-10-27 瓶体透明材质修复

- PET 改为 URP 介电反射与预乘透明混合，保留高光，减轻瓶壁偏色、灰雾；降低模压法线强度并移除随机闪点。
- 发现两个质量档位均关闭了实时探针，原先 RenderProbe 没有产生纹理。统一 PC/手机的一次捕获组件，运行时启用捕获所需开关，退出时恢复；PC 128、手机 64 分辨率，ViaScripting 仅启动捕获一次。项目质量配置保持原值。
- 液体体积只画正面，液面双面并校正背面法线，绘制顺序为 RGB 吸收 2990 → 体积高光 3000 → 液面高光 3010 → 瓶壁 3100；液体使用四个内部 Renderer（体积/液面各一层吸收与高光），材质实例随瓶子销毁。
- 按公开资料复核后，撤去按“离液面高度”着色的做法，使用直线视线与容器/液面边界求交，并用六次轮廓采样近似实际光程；吸收采用 `exp(-系数 × 光程)`。清水、可乐、汽水分别采用美术选定的吸收系数（非实测物性），转动瓶子时根据穿过液体的距离变化。水面使用约 0.02 的介电基础反射，保留高光，收敛泡沫亮度。物理参数与玩家存档不改动。
- 彩色透光采用 Multiply 将逐通道 Beer-Lambert 透射率乘入背景，随后绘制预乘高光，避免标量 Alpha 混色让深色可乐染入绿色背景。相对原来的两个内部 Renderer 增加两次绘制，共享网格，不增加屏幕颜色拷贝或独立 stencil；光程仍为直线近似，没有背景折射、全内反射或光谱渲染。
- 依据：[Unity 6.6 URP 混合与保留高光](https://docs.unity.com/en-us/engine/6000.6/manual/materials-and-shaders/built-in/shaders-in-universalrp/reference/blending-modes)、[Filament：吸收与光程](https://google.github.io/filament/main/materials.html#materialmodels/litmodel/absorption)、[PBRT 4：薄介电材料](https://pbr-book.org/4ed/Reflection_Models/Dielectric_BSDF#ThinDielectricBSDF)。URP 细节同时对照项目 PackageCache 中实际使用的 17.6 BRDF.hlsl，避免把 HDRP 设置直接套到项目。
- 根据开发者拆解与论坛复核，补充瓶身偏心速度采样，捕捉转动造成的扰动；泡沫随扰动出现并消退。气泡使用重力对齐方向和抗锯齿，清水不生成装饰性气泡。来源及采用范围见 ArtSource README 的“开发者拆解与论坛复核”。
- PC 1600×900、手机横屏 1334×750 编辑器检查七种状态：空瓶、30% 清水/可乐/汽水、85% 液位、90° 横置、180° 倒置。具体记录与截图在 `unity/bottle-fix/pc/`、`unity/bottle-fix/mobile/`，采样体积误差均小于 1.5%，液面世界法线向上；两个 shader 受支持且编译信息为空，反射纹理实际存在。
- 近景使用场景真实瓶体和对应平台管线、后处理；倾斜检查同步瓶体 Transform 与刚体姿态，等待液面响应后截图，检查后恢复原状态。另保留各平台 Game View 截图。没有构建，没有新增飞行回归结论。
- 最后一次 PC 干净启动检查后，Unity Console 错误 0、警告 0；退出 Play，恢复 PC 1600×900 编辑视图与原反射质量开关。
- PC 连续晃动 1.2 秒后静置检查：扰动峰值 0.3839766，结束时约 3.86e-11，消退检查通过，记录在 `unity/bottle-fix/pc/agitation.txt`。

## 2026-10-27 树木回退与岸线修正

- 撤回运行时统一橡树替换，48 处原树实例恢复显示；模型、材质、旋转、缩放与回退前场景源数据一致。树木也不再经过环境材质替换。
- 俯视复查发现原布点本身有树落在湖内，已修正 Garden.prefab 的 22 处树位，并同步修正场景生成逻辑。以完整树冠包围盒检查椭圆湖面，另留 0.8m 岸线间隔。
- PC 1600×900、手机横屏 1334×750 Play 检查：48 处树实例全部显示，新橡树实例 0，带岸线间隔的树冠/湖面相交 0；原模型、材质、旋转、缩放逐项比对一致。已查看玩家视角和俯视截图。
- 本次只做场景回退与岸线检查，下方职业/飞行结果为 10 月 26 日的既有回归记录，未作为本次美术验收依据。
- 修正截图：`unity/tree-rollback/pc-game-view.png`、`unity/tree-rollback/pc-environment.png`、`unity/tree-rollback/mobile-game-view.png`、`unity/tree-rollback/mobile-environment.png`。

## 2026-10-26 回归结果

| 模式 | Game View | 检查数 | 两次实测峰值 | 结果 |
|---|---|---:|---|---|
| PC | 1600 × 900 | 278 | 29.87731 m, 29.87731 m | 通过 |
| Mobile | 1334 × 750 | 289 | 29.87731 m, 29.87731 m | 通过 |
| MobileWide | 2532 × 1170 | 289 | 29.87731 m, 29.87731 m | 通过 |

- 多结构 PC 回归：467 项检查、35 次实际 PhysX 飞行通过，日志错误列表为空。覆盖轻量/大容量/低阻单瓶、串联储液、并联推进、延迟分级与实际分离、弹簧起飞、气球辅助、结构锁定、重试复原、蓝图库、18 条里程碑证明与五类结构的对比飞行。
- 结构配置检查：72 组参数可重复；重新生成了 15,681 个清水比较样本，五类结构各有满足共同材料/质量/预算/压力约束的优势候选。基准记录物理版本 6，并按液体密度计算质量。
- 职业流程通过原生鼠标/触屏事件点选；新清水、可乐、汽水按钮实际点击后验证状态，先带压再换液时检查卸压。每个平台各完成两次真实起飞、顶点、下落、触地、停稳、结果与再试流程。
- 两个新 PBR shader 均存在、受支持且没有 shader 编译错误；当时场景替换 48 棵树、7 块石头、86 个叶簇；树木替换已于 10 月 27 日撤回。
- 三种液体均验证 0° / 90° / 180° 朝向：截面存在、采样体积误差小于 1.5%、液面保持水平；另检查 0%、5%、85% 和恢复 30% 液位。
- 每次职业试飞检查 `GROUND_CONTACT` 在 `LANDED` 之前，停稳阶段仍为非运动学刚体且位置实际变化。停稳后相机回到工坊，结果按钮在可见屏幕内，125%/150% 字号缩放下不重叠。
- 验证使用 `Builds/Validation/.../runs/<随机标识>` 的独立存档，保留原玩家钱包与试飞档案。

## 可直接查看的画面

PC 制备界面，实际选液按钮与 48 格压力：

![PC](unity/pc/02-power.png)

透明 PET 与可乐的实际运行画面：

![Cola](unity/pc/liquid-cola.png)

手机横屏：

![Mobile](unity/mobile/02-power.png)

超宽横屏：

![Wide](unity/wide/02-power.png)

## 文件与复现

- `career-pc.json` / `career-mobile.json` / `career-wide.json`：逐条检查和结果。
- `structures-pc.json`：35 次实际飞行、里程碑、比较数据。
- `competition-v6.json`：清水结构候选与共同约束。
- `unity/`：实际 Game View 截图，包含装配、制备、跟随飞行、结果与三种液体近景。
- [模型、烘焙与完整提示词](../../ArtSource/PolishV3/README.md)。高模、Blender 工程及源贴图保存在 Unity Assets 外；橡树三档 LOD 与合并 PBR 通道图仅保留为制作记录，当前场景恢复使用原树。
- 打开 Unity 项目里的 `Assets/JunkyardRocketClub/Scenes/HeightWorkshop.unity` 后进入 Play；美术替换在启动时应用。菜单 `Junkyard Rocket Club / Height Club` 可重跑对应 PC、Mobile、Wide、Structures 验证。

## 实际边界

液面采用等体积采样、截面和阻尼晃动近似，没有 CFD、真实光线折射或瓶体碰撞形变。移动端的真机 GPU、帧率、功耗和触感尚未验收。本轮没有实现多人或 XR。
