# 发射、飞行与声音反馈

2026-10-21。当前工作以 Editor 体验为准。

## 设计依据

- 阅读本机 [cinetic 声音章节](/Users/nswells/.codex/skills/cinetic/references/sound.md)：采用瞬态／材质主体／短尾声的分层、起落包络、明确的声画触发点、频谱与峰值检查。声音强弱按可见动作安排。本轮使用其声音设计方法，未制作影片。
- 查阅 [Unity AudioSource 文档](https://docs.unity3d.com/cn/6000.0/ScriptReference/AudioSource.html)：物体声音使用空间混合和距离衰减；关键阶段提示使用较低空间混合以保持可辨认，飞行循环跟随实际火箭位置。
- 查阅 [Unity AudioGroup / Duck Volume](https://docs.unity.com/en-us/engine/6000.3/manual/audio/mixer/inspectors)：在关键反馈期间给环境声让出空间。本项目当前通过平滑调整独立音源增益实现，并未引入 Wwise 或声称已配置 AudioMixer 侧链。
- 检索 Audiokinetic 的声音分层与动态混音资料，部分原文返回 403；仅将可读取的官方摘要作为背景，具体实现以上述 Unity 文档和已读 skill 为依据。

## 四个阶段

| 实际触发点 | 视觉 | 声音 |
| --- | --- | --- |
| `Liftoff` 开始 PhysX 飞行 | 发射座压力水雾、薄环、短暂“起飞”提示；喷嘴密集液滴与 0.32–0.85 m 的透明短喷流核心 | 卡扣瞬态、PET 空腔主体、水／压缩气释放；3 个发射变体 |
| `PROPULSION_ENDED` 模型推力实际结束 | 喷流停喷，少量残余雾滴，“推进结束 / 惯性上升”随火箭短暂显示 | 独立短促泄气收尾，推进循环淡出，保留随速度变化的轻风声 |
| `APOGEE` 实际竖直速度由正转负 | 在真实峰值位置留下细高度环和实测米数 | 轻、短的两音木／玻璃质感提示；此时低速让风声减弱 |
| `LANDED` 首次有效物理接触 | 在实际接触点产生水花与扩散环，显示落地提示 | 依据碰撞相对速度缩放瓶体空腔撞击与零件轻响；3 个落地变体 |

起飞、推进结束的短文字跟随火箭，最高点标记留在峰值，落地标记留在接触位置。所有标记都是短暂世界空间对象，无碰撞体，不拦截交互。飞行阶段声音在物理事件处触发，旧展示脚本不再用“倒计时／卡扣”替代最高点／落地声音。每次飞行每个阶段只触发一次。

## 声音资源与混音

- `ArtSource/Audio/create_flight_audio.py` 生成 18 个原创声音：全部为可重现的材质模态、过滤噪声、水流脉冲组合，无第三方录音。发射与落地变体、推进／风声循环，以及抓取、装配、按钮、打气、倒计时、排气、纪录和失败音都在同一音色体系内重做。
- 48 kHz、24-bit 单声道 WAV；Unity 导入为单声道 PCM，通过 `WorkshopAssets` 显式引用。素材分析写入 `Builds/Validation/FlightFeedback/audio-analysis.json`。独立试听顺序为：倒计时、发射、推进循环、推进结束、最高点、落地、卡扣、打气、纪录。
- 阶段音使用独立音源，推进和风声循环分别控制。环境声在倒计时／飞行／落地短时间内降低，再平滑恢复。多个零件同帧装入时，同类声音在 35 ms 内不重复堆叠；复用反馈音源前停止旧播放。
- 一次性声音边缘渐变并结束于零，循环使用周期噪声构造。源文件最高 4 倍重采样峰值为 -2.38 dBFS；游戏实际输出另行采样检查，不能只凭素材峰值判断混音是否削波。

## 取景与生命周期

手机／Editor 触屏预览在倒计时期间完成发射台取景；飞行位移保持跟上真实火箭，避免双重缓动把快速上升和回落的火箭甩出视口。落地保留 1.15 秒观察接触，再转 CRT。结果音延后 0.55 秒，先让碰撞被听见。XR 保持玩家自己的头部位置与朝向。

短喷流只存在于实际有液体的推进阶段，不记录历史轨迹；液滴最长 0.28 秒消散，阶段雾滴最长 0.48 秒消散。无液体试射不产生液体喷流。重试／清空装配停止循环、喷流与残留标记，旧结算延迟音不会在新试射中触发。

## Editor 验证

`WorkshopFlightFeedbackValidation.Begin()` 在 Play Mode 使用隔离存档运行。第一轮通过真实 Mouse 设备事件点击实体发射键；可乐、清水、汽水分别进行 1 倍时间的真实起飞、推进结束、最高点、接触落地与重试，汽水包含 5° 发射。逐帧在相机与物理插值完成后检测火箭取景；保存真实 Game View 阶段截图；采样 AudioListener 输出以检查有声、静音和混音峰值。另做无液体／静音试射，恢复原存档引用、时间倍率与输入设置。

本轮验收：74 项检查通过，4 次真实飞行（3 种液体与 1 次无液体静音试射），运行时异常 0；三种液体飞行期间分别采样超过 240 个渲染帧，均保持火箭在视口内。实际混音峰值约 0.33（约 -9.6 dBFS），静音时 AudioListener 输出为零。鼠标装配回归另外 15 项通过，覆盖更换、滚动、遮挡释放、自由旋转和撤销。高度数据仅用于验证真实事件，不作为新的性能保证。

菜单 `Junkyard Rocket Club > Flight > Validate visuals and audio` 启动验收。声音重新生成后，通过 `AgentScripts/FlightFeedbackAuthoring.cs` 的 `Run()` 使用 Editor AssetDatabase 导入并补齐资源引用。试听为 `Builds/Validation/FlightFeedback/audio-palette.wav`，循环音在试听拼接处另加淡入淡出，游戏使用原始循环与运行时增益包络。

结果以 `Builds/Validation/FlightFeedback/editor-flight-feedback.json` 的最新 `passed` 为准。素材试听与自动测量不是人工听评，也不替代实际手机／Quest 扬声器与耳机检查。

## 2026-10-28：声音第二轮打磨（当前版本）

前文是首轮实现记录。本节及 `Design/AudioV18/` 的最新结果用于描述当前声音。

本轮实际阅读了声音设计师 Greg Lester 的 [How Audio Is Manipulated In Games](https://www.gameaudiolearning.com/knowledgebase/how-audio-is-manipulated-in-games)、Plarium 音频制作人 Illia Gogoliev 的 [Mobile Audio: Challenges and Solutions](https://company.plarium.com/en/articles/mobile-audio-challenges-and-solutions/)、水声设计师 John Valasis 的 [Water Foley 访谈](https://krotos.studio/blog/water-foley-behind-the-scenes)，并查阅 Unity 的 [Audio Clip 导入设置](https://docs.unity3d.com/6000.0/Documentation/Manual/class-AudioClip.html) 与 [AudioSource 优先级](https://docs.unity3d.com/6000.0/Documentation/ScriptReference/AudioSource-priority.html)。

采用的原则：重要事件通过混音获得空间；声音随实际状态变化；水花、压力空气与材质撞击应有不同身份；重复操作使用受控变体；手机使用可辨认的中频主体和有限并发。声音品质与手机扬声器表现仍需人工听评，自动峰值检查不能替代这一步。

### 当前声音

- 原创合成音库共 52 个音频，48 kHz、24-bit、单声道，总长度约 37.2 秒。生成源位于仓库 `ArtSource/Audio/create_workshop_audio_v2.py`；素材由带限噪声、短暂材质共振、非等距水滴粒子与包络构成，没有采用第三方录音。材料与声音变化使用单独的随机数发生器，不扰动游戏物理的随机序列。
- 起飞：短卡扣瞬态、PET 空腔和含水喷流。持续推进分为水流与空气两层；增益、音高与低通随实际压力变化，风声随真实速度变化。循环延长至 6 秒并处理接缝。
- 后续级启动使用独立 `stage` 音，自动分离使用 `separate` 音，结构脱落使用 `break` 音。修复后续级调用整套 `Liftoff` 导致历史和表现被重置的问题；循环在真实推力恢复时重启。
- 湖面接触使用专门的水花与水滴尾声，瓶体爆裂使用 PET 裂响与短促压力释放；这两个事件不再复用 `vent`。水面接触不叠加干地撞击。
- 纸板尾翼、金属连接件与塑料瓶体有不同装配音。常用音色使用三个变体且不连续重复。同类装配在 55 ms 内去重，对称尾翼整组安装不会同时堆叠多声。
- UI Toolkit 的固定按钮与动态卡片通过成功激活路径播放轻点击；如果动作本身已经发出装配等声音，则省略点击。滑杆在一次调整结束后反馈，不随每个拖动采样连续响。
- 反馈音使用 6 个复用音源与独立成就音源；飞行关键事件、连续层与环境层独立控制。大事件短暂压低环境声，平滑恢复；静音立即归零。短音预加载，关闭导入归一化以保留设计的增益关系。

### 验证与试听

Unity 菜单：`Junkyard Rocket Club > Validation > Audio polish - PC/Phone (no build)`。导入菜单为 `Junkyard Rocket Club > Audio > Import polished bank (no build)`。

验证使用独立临时存档、原生鼠标／触屏输入、1 倍时间的真实发射；覆盖干地接触、真实延迟启动与分离、落水、超压爆裂、静音和有限音源池。测试退出后恢复存档引用、音量、输入设备和时间倍率，不构建应用。每个平台结果存于 `Design/AudioV18/PC|Phone/validation.json`；`mixPeak` 是 Editor 对 AudioListener 的逐帧输出采样峰值，不是所有设备的真峰值保证。

试听文件：`Design/AudioV18/audio-palette.wav`，顺序为按钮、纸板装配、金属装配、打气、装水、倒计时、起飞、水流循环、空气循环、推进收尾、最高点、干地落地、落水、爆裂、分离、纪录。该文件是独立素材试听，循环片段作了试听淡入淡出；游戏时序由实际物理驱动。

2026-10-28 气体模型更新后回归：水流／空气层改为读取实际水推与气推比例，避免尚未启动的副瓶储水影响当前排气声音。待开启的延时推进单元存在时，推进间歇不会提前播放最终收尾提示；副瓶启动继续使用独立事件音。PC 和横屏手机均重新通过 55 项编辑器检查，包括实际分级／分离、落水、爆裂、循环重启、静音与混音余量；报告保存在 `Design/AudioV18/PC/validation.json` 和 `Phone/validation.json`。本轮没有构建。
