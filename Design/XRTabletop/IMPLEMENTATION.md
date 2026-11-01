> 当前主交互为立体物体操作，见 [SPATIAL_INTERACTION.md](SPATIAL_INTERACTION.md)。最终后台验收：完整回归 87 项、官方 XRI 模拟器 6 项均通过，见 UnityValidation/pipeline-acceptance.json。按用户要求不构建 APK；尚未做真机验收。以下保留上一版原型记录。

# Unity 围桌立体赛场原型

分支为 `codex/xr-tabletop-prototype`。使用 Unity 6000.6.5f1、现有 OpenXR 1.18.0 和 XRI 3.6.1，复用高度工坊的真实装配、物理模拟、蓝图、LAN 房间和权威回放。原型有独立场景和存档。

## 进入原型

在 Unity 菜单选择 **Junkyard Rocket Club → XR Tabletop → Open prototype**，然后按 Play；也可以直接选择 **Play prototype**。入口场景为 `JunkyardRocketClub/Assets/JunkyardRocketClub/Scenes/XRTabletopWorkshop.unity`。

没有头显时，Editor 提供固定的桌面观察视角，鼠标可以点击空间控制台。实际 XR 使用官方 XRI Starter Assets 的输入与交互，头显相机不受桌面观赛控制。

Quest 开发构建使用同一菜单下的 **Build Quest prototype APK**。它调用现有 OpenXR 配置，并以 `JRC_XR` 编译新场景，输出 `JunkyardRocketClub/Builds/Quest/JunkyardRocketClub-Tabletop.apk`。这条命令会配置 Android XR 并构建；本轮交付没有执行 APK 构建或安装。

## 原生 XRI 与 prefab

| 对象 | 实现与可编辑位置 |
| --- | --- |
| 本地 XR Origin | `Assets/JunkyardRocketClub/Prefabs/Tabletop/XRTabletopOrigin.prefab`，是官方 Starter Assets `XR Origin (XR Rig).prefab` 的 prefab variant |
| 控制器与输入 | 保留官方 Input Action Manager、Tracked Pose Driver、左右控制器 prefab、Near-Far Interactor、Poke 与交互组；桌面模式禁用行走与转向 |
| 空间 UI | Unity UI Toolkit World Space，通过 XRI `XRUIToolkitManager` 原生路由控制器输入；Editor 鼠标使用单独的射线适配 |
| 远端 avatar | `Assets/JunkyardRocketClub/Prefabs/Tabletop/XRTabletopAvatar.prefab`，原生 Unity 头部、躯干和左右手部控制器视觉，可替换各子模型 |
| avatar 控制器模型 | 官方 Starter Assets 的 `UniversalController.fbx`，没有独立的第三方 avatar 服务 |
| 官方示例资源 | `Assets/Samples/XR Interaction Toolkit/3.6.1/Starter Assets`，来自本工程已安装的 Unity 包，保留原 GUID、许可证与第三方声明 |

本地 avatar 的手部表现由 XRI 控制器 prefab 提供，远端 avatar 接收真实头和控制器姿态。当前原型使用控制器输入；光学手部追踪尚未接入 Unity XR Hands。桌面端没有追踪数据时只保留席位名字，不伪造肢体动作。没有接入 Meta Avatars SDK。

## 跑通一轮

1. 在手边夹具上装配。紧凑控制台能更换瓶体、喷嘴、三片尾翼，调整尾翼高度和撤销。**详细工具**打开原有完整装配界面，继续使用多瓶、接口、精调和蓝图等现有功能。
2. 按 **组装完成** 进入动力准备，调整水量，选择 **自动充气**。按主按钮上架，再按主按钮开始三秒倒计时；倒计时可以取消。
3. 真实火箭继续在原有米制场地模拟。桌心显示无物理权限的模型、定位点、轨迹、真实米数和最高点。头显不追随火箭。
4. 飞行结束进入个人复盘，可播放、暂停、拖动时间、前后跳一秒、完整显示轨迹、放大观察并旋转。单人主按钮返回改装，保留原设计。
5. 多人使用 **创建高度赛** 或 **附近房间**。各人准备后由房主开始共同搭建，提交蓝图后统一发射。多人结算主按钮返回原房间，保留席位，下一局清除旧轨迹。

房间仍使用现有 LAN 连接与 TLS 身份验证，不依赖新云服务。现有详细工具保留其他模式的原有入口；本轮完整联调以高度争霸为准，未宣称六种模式都已完成 XR 设备验收。

## 显示与权威数据

物理原点、质量、碰撞体和计分始终保持原有单位。`XRTabletopSpace` 只负责把录制或权威回放映射到桌心。

单人默认把 50 米映射到 60 厘米。多人在倒计时前，根据已经缓冲的共同权威轨迹确定同一个 50 米档位，并在该轮播放中锁定。所有客户端使用同一算法和相同数据。较低的入门飞行能充分占据桌心，较高比赛自动使用更高档位。

横向和纵向使用相同缩尺。超出可用体积的线段在边界正确裁切；定位点显示“超出显示范围”，不把飞行压成一条贴边轨迹。复盘时才允许重新适配范围。每次只强调选中的火箭标签，其他选手的真实高度仍可在结果与选手切换中查看。

单人录制读取原有火箭零件姿态；多人直接消费现有 `HeightMatchReplay`。回放时间、缩尺、放大副本与视角操作都不能写回原来的刚体、蓝图或成绩。

## Avatar 姿态同步

姿态通过现有已认证 TLS 连接的独立消息传输，不占用比赛命令序列。服务器以连接身份确定发送者，验证有限数值、四元数和序号，并限制频率；头像姿态不具有装配或计分权限。

头和左右控制器位置来自原生 XRI Origin。没有更新的姿态一秒后隐藏相应身体部分，避免断线时还保持抓取动作。当前为各自房间的逻辑围桌联机；没有实现同室 MR 空间锚点、透视或真人遮挡。

## 保存与验证

原型使用 `height-tabletop-save-v1.json`，原高度工坊仍使用 `height-club-save-v1.json`。验证临时替换为独立测试进度，结束时恢复；不使用玩家金币或改写原蓝图来跑测试。

菜单 **Validate playable loop (no build)** 会启动专用场景，并写入 `Design/XRTabletop/UnityValidation/acceptance.json` 和六张实际 Editor 截图。验证包含原生 prefab 加载、空间按钮命中、真实单人试射、取消与重试、复盘隔离、四个本地 TLS 客户端的真实物理高度赛、avatar 姿态传输、成绩一致性及同房间返回。

本次最终运行通过 33 项检查，错误数为 0。复盘界面同时检查所有按钮都位于面板内，且互不重叠。世界空间控件的命中与边界检查统一转换到面板本地坐标，避免把空间单位误当作像素。早期失败与中间通过记录保存在 `UnityValidation/attempts`。

四个客户端在一个 Unity Editor 进程中运行；这不等于四台头显联调。Quest 上的控制器触达、近远交互切换、文字可读性、avatar 实际追踪、性能和跨设备网络仍需真机验证。

代码入口主要为 `Runtime/XR/XRTabletopWorkshop.cs`、`XRTabletopFlight.cs`、`XRTabletopConsole.cs`、`XRTabletopAvatar.cs`、`XRTabletopPresence.cs`，以及 `Runtime/Multiplayer/HeightLanTabletopPose.cs`。Editor 入口与可重复验证在 `Editor/XRTabletopEditor.cs`。
