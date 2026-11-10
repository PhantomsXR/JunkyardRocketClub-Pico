# 单口全息材料卡与装配显示

当前工作分支为 `codex/xr-tabletop-prototype`。参考图和设计稿由内置 imagegen 生成；实际投影器使用混元 3.1 的三视图图生 3D 结果，随后在 Blender 减面、重新展开 UV 并烘焙 PBR。

## 图片与资产

- [最新单口设计画布](assembly-hifi-single-aperture.png)：一个投影口呈现三张材料卡。
- [三视图及建模流程](../../SourceArt/XRAssembly/SingleApertureImagegen/README.md)：正面、左侧、顶部均为 imagegen 生成，替代先前 Blender 渲染参考图。
- [混元生成结果](../../SourceArt/XRAssembly/SingleApertureImagegen/hunyuan-result.png)：原始 500000 三角面，归一化后约 32×19.1×5.1cm。
- [实际低模与贴图报告](../../SourceArt/XRAssembly/SingleApertureImagegen/asset-report.json)：原烘焙为 LOD0 12000 面、LOD1 4800 面及 1024×1024 贴图；本轮连续表面与 2048² 贴图见下方视觉精修记录。保留原始 GLB、可编辑 Blender 文件及重建脚本。

夹具由 Blender 制作并烘焙，复用现有木材贴图、工坊和树木资产。装配画布仍是视觉目标，Unity 实景的环境细节、光照与版式需要继续校准，不能把模型完成或自动检查通过当成高保真还原已经完成。

## 独立 Unity 场景

新增 `Assets/JunkyardRocketClub/Scenes/XRAssemblyWorkshop.unity`，通过 **Junkyard Rocket Club → XR Hologram → Open authored assembly scene (no build)** 打开。原有 `XRTabletopWorkshop` 场景保留。

新场景包含独立的游戏入口、`XRAssemblyStage.prefab` 实例、官方 Hands Rig 的项目 Variant、生产模拟环境和灯光。Stage 保存桌体、单口投影底座及 LOD、装配夹具、湖景地形、水面、微缩树木、码头和唯一发射台；材质与程序网格保存到 `Art/XRAssemblyStageAssets.asset`，重新打开场景后可直接检查和调整。`XRAssemblySceneLayout` 通过序列化引用连接材料区、装配参考点和发射台。

编辑模式中的三卡和瓶体是明确命名的布局预览，进入 Play 后自动退出；实际材料卡、装配副本、安装目标和飞行轨迹继续按真实目录、蓝图与试飞记录生成。运行时复用场景底座和 Rig，不再重复生成它们。

## 本轮视觉精修

按确认稿的暖木、青绿金属、象牙白、青色全息和琥珀反馈继续制作。独立场景和 Stage Prefab 已更新，以下均为 Unity 中真实资产及效果。

- 桌体重新制作圆角、青绿裙边、黄铜收边与嵌入铭牌。新的 1024² 暖橡木基色由 Blender 程序材质烘焙，降低旧桌面的粗黑纹理。
- 微缩湖景加入连续起伏岸线、沙岸、圆润岸石、灌木和错落树木；小屋具有木板、窗框、门、屋顶接缝和门廊，码头采用独立木板与桩。发射台仍沿用唯一固定参考点。
- 室内新增木墙、窗框、地板、横梁与窗外地面。使用暖色主光、冷色补光、实际阴影与反射；编辑预览的反射探针在 Play 时停用，运行时仍只捕获一次。
- 原混元底座低模有大量断裂顶点，单纯减面及重新烘焙不能消除斑驳。本轮从保存的高模重新生成连续表面、展开 UV，保留 12000 / 4800 三角面两级 LOD，重新烘焙 2048² 搪瓷 / 黄铜基色和金属度 / 光滑度贴图。底座贴合桌面，不再悬空。
- 全息卡片加入柔光边、清晰细轮廓、低透明光学区和独立拥有状态衬底；模型与卡片仍为分开的原生选择 / 抓取目标，无常驻自转或闪烁。导航与完成按钮使用搪瓷和金属边，对称数量具有明确琥珀选中态。
- 湖水增加细波法线、反射、岸边浅水色与光照阴影，保留 XR 立体 / 实例化支持。

源文件位于 `SourceArt/XRAssembly/ScenePolish/`：`ScenePolish.blend`、`ProjectorRefined.blend`、`ProjectorFinish.blend`，模型统计见 `asset-report.json`、`projector-surface-report.json`。重制顺序为 `build_scene.py` → `bake_oak.py` → `retopologize_projector.py` → `refinish_projector.py`，然后执行 Unity **Refine authored workshop (no build)**。原混元高模、imagegen 三视图和旧烘焙源文件均保留。

该轮是可运行的视觉精修，仍采用适合实时显示的风格化树木与原有火箭部件；它没有达到设计画布的照片级细节。头显文字角尺寸、手部遮挡、舒适度与真实性能仍待佩戴确认。

## Unity 当前接入

材料卡显示真实目录名称、关键参数与拥有状态，最多三张并排，可主动切换为单件。点卡体聚焦，捏取独立的立体样品；购买采用单独确认，价格与前后余额沿用现有经济规则。目录索引按需展开，拿取时停用导航。三个样品共用一个投影口与投影光束。

装配夹具使用有尺寸上限的显示副本，接口、选中部件和安装预览映射到该坐标系。实际部件坐标、尺寸、碰撞、质量和高度成绩不随显示缩放改变。保留原生 XRI Socket 安装、对称数量、拆卸、局部调节、撤销和重做；支持点选样品、锁定接口后用明确安装触点提交的替代路线。

完成装配按钮进入原有动力准备。动力、发射和复盘继续复用已有系统，本轮没有重新设计这些阶段。原有次级功能收在档案入口中。输入使用官方 XRI Hands Rig 与 XR Hands；多人和 avatar 没有在本轮扩展。

## 运行与检查

Unity 菜单 **Junkyard Rocket Club → XR Hologram → Play single player (no build)**。资产重建后先执行 **Prepare baked PBR artwork (no build)**，配置贴图颜色空间、法线和 PBR 材质。

自动检查菜单为 **Validate material slice (no build)**。使用临时存档，结果写入 [acceptance.json](UnityValidation/acceptance.json)，并检查原进度文件不变。报告包含真实装配、解锁、撤销、试飞和复盘数据核对；自动化使用原生 Direct / Poke Interactor，不代表真人手部追踪或头显舒适性已验证。

当前新场景报告为 35 项通过、运行期错误 0，未执行播放器构建。包括三卡与单卡布局、真实材料信息、单口投影与 PBR / LOD 资源、明确解锁扣款、原生抓取安装、点选安装替代路线、撤销 / 重做，以及装配显示缩放与真实高度成绩分离。

以下为 Unity 单目离屏画面，自动测试设备模型被隐藏。它们用于核对真实落地状态，不是 imagegen 图片或头显实拍。

![材料卡](UnityValidation/00-material-cards.png)

![装配状态](UnityValidation/02-installed-assembly.png)

尚需头显校准近远交互、FOV、文字角尺寸、遮挡、追踪丢失与真实性能。真实桌面检测、放置确认和空间锚点仍未实现；当前工作台保存于新场景的固定虚拟位置。
