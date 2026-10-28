# iPhone / iPhone Duo 适配与画质配置

2026-10-27。只在 Unity 编辑器验证；没有构建、导出 Xcode 工程或连接手机。

## 研究依据与处理决定

- [Apple：Prepare your app for iPhone Duo](https://developer.apple.com/videos/play/tech-talks/111461/)：按窗口空间重排，分别处理四边安全区；背景铺满，交互控件避开系统区域。保持普通 iPhone 横屏偏好，同时容纳内屏和分屏产生的窄窗口。
- [Unity 官方：Duo 与 SDK 27 的适配变更](https://discussions.unity.com/t/info-ipados-27-sdk-27-adaptability-changes-iphone-duo-updates/1737980)：旧 SDK 存在兼容窗口；完整屏幕体验需要 SDK 27.1。Unity 的 DPI / cutouts 支持仍有局限，因此使用 UIKit 当前 Unity view 的 bounds 和预留区域，不依赖机型名、主屏或 DPI 表。
- [Apple：Duo 技术规格](https://support.apple.com/en-us/148588)：外屏 2034×1398、内屏 2670×1878 像素用于编辑器尺寸覆盖。验证中的 @3x 点坐标、单边 240/90 px、底部 63 px 和折痕带均为合成压力场景，不是实际设备安全区测量值；运行时查询真实 view 和系统区域。
- [Unity：iOS Player 设置](https://docs.unity.com/en-us/engine/6000.0/manual/platform-specific/iphone/getting-started/class-player-settings-ios)：采用 Metal、原生窗口分辨率、窗口尺寸变化重算、只写 backbuffer、Automatic memoryless depth。保留 iOS 15 最低版本；不使用 Forced memoryless depth。
- [Unity：URP 性能](https://docs.unity.com/en-us/engine/6000.6/manual/analysis/graphics-performance-profiling/in-urp/understand-performance/understand-performance)：减少额外 render texture 拷贝和渲染像素，iPhone 专用 URP 默认关闭不需要的 opaque/depth copy；后处理如果确有深度需求仍可请求深度。
- [Unity：targetFrameRate](https://docs.unity.cn/6000.0/Documentation/ScriptReference/Application-targetFrameRate.html)、[Apple：游戏性能与画质](https://developer.apple.com/documentation/Metal/improving-your-games-graphics-performance-and-settings)：默认目标 60 帧，提供省电 30 帧。该目标不代表已测得的真机帧率。

## 已实现

- UI 用当前 UIKit view 的点尺寸保持按钮大小，避免展开后仍以 440 单位高度把所有控件放大。Android 继续使用原有参考尺寸，PC 保持原布局。
- 四边安全区独立计算，并补充 corner-adapted layout region 和 iOS 27.1 active reserved regions。折痕/遮挡将交互区域保守地收进一个最大的无障碍矩形；场景与遮罩仍覆盖整个窗口。不是双窗或双场景渲染。
- 有足够高度的窄窗口将部件检查器移到底部（短横屏保留侧边面板）、材料与主操作分成两行；类别弹层自动换行并按可用高度约束位置；蓝图库导航横排，卡片可缩为一列；结果页改为上下布局。
- 窗口变化结束未完成拖动并重新取景，不重建或丢弃火箭、液量和装配图。修复安装检查器错误显示拆卸页脚。
- iPhone 专属 Quality tier 与 Resources/Performance/iPhonePipeline。Metal、IL2CPP、低强度托管剥离、增量 GC、多线程渲染；普通手机偏好左右横屏，关闭 Requires Fullscreen 兼容限制。
- UI 保持原生分辨率，3D 高画质像素预算 240 万、最大 scale 0.95；省电预算 150 万、最大 scale 0.8。展开内屏高画质约 0.69，外屏约 0.92。2× MSAA、1024 主光阴影、两级级联和低成本软阴影，保留 PBR 反射。
- iOS PBR 贴图使用 ASTC 6×6、最大 2048；界面及图标不套用该压缩规则。
- 温度 Fair 降低 3D 像素预算；Serious / Critical 或低电量模式切换 30 帧、缩短阴影距离并进一步减少像素。解除限制后延迟 30 秒恢复，避免反复跳档。像素预算、恢复时长是项目的初始调优值，需真机长时间 profiling 再定。

## 验证范围

Unity Play Mode：外屏、展开内屏、旋转内屏、窄分屏；100% / 125% / 150% 界面缩放，左右手布局；非对称安全区；首页、类别选择、部件检查器、设置、动力准备、蓝图库和结果页。检查控件安全边界、UI panel 命中、主操作至少 44 UIKit points、遮罩全窗口覆盖、切换时装配数据保留，以及合成折痕避让。测试通过 UI 对应的真实游戏命令驱动，命中测试使用 UI Toolkit panel.Pick；不等同硬件触摸测试。

- 1461 项布局与策略检查通过，0 失败、0 运行时错误；PC 安全区回归 96 项通过，原有 16:9 手机 HUD 回归 324 项通过。结果页使用合成报告，仅验证布局，没有将其当作真实飞行。
- 详细布局结果：[validation.json](validation.json)。
- Metal Shader 阶段 66 项编译通过，0 失败。
- Metal 交叉编译：[shader-compilation.json](shader-compilation.json)。包含 PET、液体、天空、地形以及反射/级联软阴影组合；编译 Shader 阶段，没有构建 Player。
- 原生桥接：通过本机 iOS 27.1 SDK 的 arm64 / iOS 15 deployment target clang++ `-fsyntax-only` 检查。未执行原生链接、签名、运行测试。

## 后续真机验证边界

尚未验证实际 Duo Reserved Regions 返回值、实机折叠连续动画、原生插件链接/调用、GPU 帧时、功耗或热稳定性。Unity Device Simulator 不提供完整 Duo 行为；编辑器矩阵仅验证我们自己的布局和策略。后续获准构建后，应在 Xcode 27.1 Device Hub 和真机测量这些项目，不能将这里的目标帧率称为“已达到最佳性能”。

## Unity 直接预览

当前 iOS 目标下启用 Touch Preview 后，Play 会自动使用 iPhone 专用画质。菜单 `Junkyard Rocket Club / Mobile / Preview Size` 新增 Duo Outer、Inner、Split View（明确标为 simulated 3x）。选择后直接 Play；这些菜单不会构建。完整矩阵可用 `Validation / iPhone Duo layouts (no build)` 重跑。普通预览尺寸会清除 Duo 点比例模拟，避免污染 PC / 原有手机预览。
