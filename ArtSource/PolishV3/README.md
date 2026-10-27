# 画面、液体与飞行体验打磨 v3

2026-10-26。范围：PC、横屏移动端；Unity 6000.6.5f1 编辑器验证，不构建。多人和 XR 保持后续范围。

## 美术制作与来源

- `References/RoundedOak.png`：通过内置 `image_gen` 生成的全新模型参考图，使用 imagegen skill；最终完整提示词见 `IMAGE_PROMPT.txt`。没有将该参考图作为运行时 UI 或场景贴片。
- 按用户授权，通过 Chrome 操作 [腾讯混元 3D](https://3d.hunyuan.tencent.com/)，图生 3D V3.1，单图、50k。实际输出 50,000 三角面、32,014 顶点，含 4096 PBR 颜色/法线/金属粗糙度贴图。生成使用 1 个账户积分（20 → 19），无充值。下载的高模保存在 `Models/RoundedOak_High.glb`。生成结果截图见 `Previews/Hunyuan50k.jpg`。
- Blender 5.2.1 LTS：保留原始高模；对游戏网格做 0.026m 体素重网格、轻度平滑与减面，消除生成接缝；重新 UV 展开并从高模烘焙颜色、切线法线、粗糙度、AO。颜色不包含直接/间接光烘焙；对叶色做明亮绿色校正。
- 三档树木 LOD：8,000 / 2,560 / 800 三角面，2048 贴图。遮蔽在绿色通道、平滑度在 alpha 通道、金属度为零，使用 URP/Lit；法线为 OpenGL 切线空间。具体数据见 `Models/bake-report.json`，实际 Blender 预览见 `Previews/Oak_LOD0.png`。
- PET 瓶采用可精确控制轮廓的旋转体建模，不使用 AI 猜测尺寸；高模 49,344 / 游戏网格 4,672 三角面，1024 切线法线烘焙包含模压环纹。保留 `Models/PETBottle_high_low_baked.blend` 与 `Models/pet-bake-report.json`。
- 游戏资产在 `JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/Polish`；高模、Blender 工程及 `Textures/` 中独立 AO/粗糙度烘焙源图位于 Unity Assets 外；运行时使用合并通道图，避免重复打包。`prepare_game_assets.py`、`make_pet_bottle.py`、`render_asset_preview.py` 可重跑；在本机需要 Blender 的正常 macOS 图形运行环境。

## 实现

- 瓶体为透明薄壁 PET；2026-10-27 修复为 URP 介电反射与预乘混合，降低偏色与法线强度、移除随机闪点，并修复一次反射捕获受质量开关禁用的问题。液体体积与液面分开排序，体积避免双面叠加。喷嘴为圆润机加工轮廓，区分金属与涂层。
- 水/可乐/汽水使用容器内液体 shader：视线光程吸收近似、PBR 高光、液面涟漪与含气量相关气泡/薄泡沫。制备面板可选择三种液体，换液会卸压；密度与流量效率使用已有物理参数，含气量不额外增加火箭推力。
- 512 个等体积采样点决定任意朝向下的液面，动态重建截面；晃动受运动加速度影响，使用带阻尼的响应。喷出时读取真实剩余推进液，结束后保留未消耗的液体。
- 环境运行时替换石头、叶簇，统一日光、环境色和后处理；保留原始场景对象。手机反射采用 64 分辨率的一次捕获。
- 2026-10-27 按用户反馈撤回统一橡树替换：恢复场景原有树木的模型、缩放与材质；修正原场景中位于湖面范围内的树位，树冠与岸线保留 0.8m 间隔。上述混元橡树和烘焙源文件仅保留为制作记录，当前场景不再加载或实例化它们。
- 面板淡入/小幅位移、按钮过渡、倒计时脉冲、远景与跟随视角平滑过渡，遵循已有“减少动态效果”设置；隐藏面板立即释放输入。更新 32 张原生零件缩略图。
- 真实刚体推进、重力、阻力、质量/重心仍由原有模型驱动；瓶身采用圆润胶囊代理，保留连续碰撞检测和插值；分离支路继承角速度与该位置速度。
- 首次触地记录 `GROUND_CONTACT`，停止推进后继续 PhysX 弹跳/翻滚；低速稳定 0.32 秒或最多 1.8 秒后记录 `LANDED` 并结算。相机短暂停留后回到工坊；水喷流和落地粒子按瓶体尺度收敛，移除高度模式的装饰光圈。
- `FlightReport.CurrentPhysicsVersion` 升为 6，区分新的碰撞/落地事件语义。

## 验证和边界

编辑器结果、截图和实际检查清单见 `../../Design/PolishV3/VALIDATION.md`。验证使用独立的随机测试存档目录，不覆盖玩家钱包或试飞记录。

液体是体积守恒的平面截切与晃动近似，不是 CFD；没有真正的流体网格、折射光线追踪、每个气泡刚体或瓶体形变。移动端使用编辑器触控模拟，真机帧率、温度、触感及最终 Android/iOS GPU 表现仍需设备验收。自动减面保留了可追溯高模，但不是人工四边面重拓扑。

## 2026-10-27 透明材质复核

先区分薄瓶壁与液体体积，再处理高光、吸收、排序；液体吸收应随观察方向上的光程变化，不以垂直液深代替。当前用六次容器轮廓采样近似直线光程，配合逐通道指数衰减的乘法透光，以及独立预乘高光层，不包含真实背景折射。具体采用项、边界和截图见验证文档。

- [Unity 6.6：URP 混合模式与 Preserve Specular Lighting](https://docs.unity.com/en-us/engine/6000.6/manual/materials-and-shaders/built-in/shaders-in-universalrp/reference/blending-modes)
- [Filament：Absorption 与 thickness](https://google.github.io/filament/main/materials.html#materialmodels/litmodel/absorption)
- [PBRT 4：薄介电界面](https://pbr-book.org/4ed/Reflection_Models/Dielectric_BSDF#ThinDielectricBSDF)

### 开发者拆解与论坛复核

- [Gil Damoiseaux，80.lv 第一人称拆解](https://80.lv/articles/simulating-liquids-in-a-bottle-with-a-shader)：参考受扰动程度驱动泡沫并逐渐消退的思路；保留当前真实截面，避免顶点压平在收口瓶形上穿帮。未移植其 compute-buffer 弹簧网络。
- [Alec Tremblay，啤酒瓶材质开发记录](https://alectremblay.com/landshark)：用偏离旋转中心的采样点感知转动；本项目改为在瓶身上方取速度点。保留逐瓶参数，避免共享 stencil 带来的跨瓶串扰。
- [Iby，RealTimeVFX 作者讨论](https://realtimevfx.com/t/liquid-bottle-simulation-vfx/14700)：核对双面透明叠加的常见伪影，采用体积正面与独立液面，分开排序。
- [Polycount，Creating PBR Glass Material](https://polycount.com/discussion/157704/creating-pbr-glass-material) 与[瓶子进入引擎后失真案例](https://polycount.com/discussion/199611/i-dont-understand-why-these-glass-bottles-look-so-unrealistic-in-engine)：检查非金属反射、高光与透明度的分离、实际环境捕获；具体实现仍核对本项目 URP 17.6，未照搬旧引擎参数。

据此补充：含气泡液体静置时保留少量气泡，泡沫随扰动衰减；气泡沿液面法线方向上浮，倒置后不会沿瓶体局部 Y 轴倒着走。气泡噪声使用 float，避免 half 在大数散列时丢失小数，边缘加导数抗锯齿。清水不附加装饰性气泡。

本项目后续材质调整沿用：先定义目标观感 → 查理论/引擎实现与开发者案例/论坛经验 → 写清采用项和适用边界 → 在当前场景、PC/横屏手机及不同液位/姿态检查。公开演示的效果与实际项目中的性能、遮挡限制分别核对。

## 查阅的公开资料

- [Unity URP PBR shading](https://docs.unity.com/en-us/engine/6000.0/manual/materials-and-shaders/built-in/shaders-in-universalrp/shading-model)
- [Unity URP indirect lighting and reflections](https://docs.unity.com/en-us/engine/6000.0/manual/materials-and-shaders/shaders/writing-custom-shaders-urp/use-built-in-shader-methods/indirect-lighting)
- [Unity Rigidbody interpolation](https://docs.unity.com/en-us/engine/6000.3/manual/physics-section/physics-overview/rigidbody/rigidbody-interpolation)
- [Unity collision detection modes](https://docs.unity.com/en-us/engine/6000.6/manual/physics-section/physics-overview/physics-optimization/cpu/rigidbody-collision-modes)
- [混元 3D 官方文档](https://cloud.tencent.cn/document/product/1804/120696)
