# Rokid AR Studio：Unity XR 接入

本轮继续使用 Unity 6000.6.5f1、OpenXR 1.18、XR Hands 1.10、XRI 3.6.1 和现有世界空间 UI Toolkit。交互逻辑、Input Actions、场景锚点、UI 布局、已有动画以及火箭物理均未更改。未打包、未安装 APK。

## 官方资料与选择

- [Rokid 开发平台](https://developerdoc.rokid.com/)：AR Studio 走 YodaOS-Master 空间应用路线，支持 OpenXR／XRI。
- [用户提供的 MRTK3 支持页](https://custom.rokid.com/prod/rokid_web/c88be4bcde4c42c0b8b53409e1fa1701/pc/cn/9f40ac8d948545bb8e0b4d3c6fea411f.html?documentId=caf8754b2bdc48da991a3cbfe5123889)：已读取其公开正文；借鉴设备与 Hand Tracking 配置，本项目不引入 MRTK3。
- [官方 SDK 目录数据](https://ar.rokidcdn.com/developerDoc/prod/SDK/zh-cn.json)及[官方包注册表](https://npm.rokid.com/com.rokid.openxr)：固定接入文档对应的 `com.rokid.openxr@3.0.3`。注册表也提供 4.0.2，本轮没有升级到该版本。
- SDK README 指向的语雀接入指南目前重定向登录页，未声称已读取该页正文。实际接口、原生 manifest 和 Unity 依赖均已直接检查下载的官方 SDK。

## 当前配置

`Assets/Settings/Build Profiles/XR Tabletop Rokid.asset` 复用原有 `XRAssemblyWorkshop.unity`，附加 `JRC_XR`、`JRC_ROKID`。在 File → Build Profiles 中激活它即可切换设备配置。本轮已实际激活并检查宏编译生效；不需要点击 Build。

Rokid 基础配置启用官方 Rokid Support、Controller Profile、HandTracking Profile，以及 Unity Hand Tracking Subsystem、标准 Hand Interaction Profile、Rokid ARFoundation Support（平面辅助放置）。其余 Quest 专属功能关闭。Rokid Hand Tracking Aim 保持可选；它们不会替换本项目的 Input Actions 或交互逻辑。实际激活列表见 `active-profile.json`。

Android 继续使用现有 ARM64、最低 API 32。所有原有 Unity 包的解析版本保持不变；没有导入厂商场景、相机 Rig、输入替换工具或 UI 样例。

Unity 的 Android OpenXR 功能表由多个 Build Profile 共用。`XRRokidSetup` 在激活 Rokid 时切换功能表；离开时根据 `Quest OpenXR Baseline.json` 恢复原设置。Rokid AAR 使用原生插件 inclusion delegate 隔离，Quest 配置不包含它及其 manifest。官方 SDK 的原生内容未修改；仅有三个 Editor 集成补丁，详见包内 `JRC-INTEGRATION.md`。

## MR／OST 显示

Rokid 的显示策略使用透明清屏，放置前、桌面工坊和自由 MR 均不绘制天空背景，也不请求 Quest 视频透视。Meadow 场景灯光、反射与桌面内容保留。

复用已有 `OST-CoolWhite` palette；若用户选择的是其他现有 OST palette，继续使用其选择。运行时不改写 palette library。离开 OST 则恢复原有 palette 与背景行为。黑色在眼镜中不提供遮挡，Editor 黑色透明区域不代表真实房间画面。

## 验证与边界

- `validate-rokid-openxr` 通过现有 Editor 验证桥执行；结果见同目录 acceptance 和 summary。
- 验证覆盖实际 feature 切换／恢复、原生插件隔离条件、OST palette、透明背景、UI 与锚点不位移、原有菜单指尖点击和开关动画、原有窗口关闭、自由 MR。
- `active-profile.json` 检查当前 Rokid profile、实际 `JRC_ROKID` 编译、原生插件 inclusion 条件及显示策略。
- `sdk-provenance.json` 保存来源与校验值；`01-rokid-ost-tabletop.png` 为 Editor 显示检查，不代表眼镜实拍。

尚无 Rokid 真机验证。本轮 Editor 指尖测试不能证明设备运行时会完整提供标准 pinch／grasp 数据；双目显示、真实环境中的 UI 对比度、手指／pinch／grab、放置及追踪恢复仍需连接 AR Studio 检查。未为弥补未验证的运行时差异擅自修改输入绑定或交互逻辑。
