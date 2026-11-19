# PhantomLab XR Remote 0.1

面向 **Apple Silicon Mac 主机 → Rokid OpenXR 客户端** 的独立 UPM 串流原型。核心程序集不依赖游戏代码、XR Observer、URP 或 Rokid SDK 托管程序集。Rokid 原生扫码适配器按需显式调用；应用自行提供对应厂商运行时。

已实现视频、输入和音频链路。已通过 Wi-Fi ADB 连接 RG-stationPro，取得原客户端日志并定位 XR 视口尺寸转换错误。**新版相机扫码、Rokid 真机串流、Wi-Fi 持续 60fps、动作到显示延迟及热稳定性尚未验收**。本次没有构建、安装 APK 或生成分发归档。

## 接入任意项目

包标识为 `com.phantomlab.remote`，公共命名空间和程序集为 `PhantomLab.Remote`。不依赖游戏脚本、场景、Prefab 或 UI；安装后不会自动启动服务。主机和客户端分别由应用显式创建组件。

```csharp
using PhantomLab.Remote;

// Host: certificate must include its private key. The app owns the camera and tracking origin.
var host = gameObject.AddComponent<RemoteHost>();
host.StartHosting(sourceCamera, trackingOrigin, certificate);
var pairingQr = RemoteQrCode.Encode(
    RemoteQrInvite.Create(host.Invite(hostLanIp), host.PairingCode).ToString());
// Display pairingQr in the host application's existing UI.
```

```csharp
using PhantomLab.Remote;
using UnityEngine;

// Client: keep the device's existing native XR camera and tracking origin.
nativeXrCamera.clearFlags = CameraClearFlags.SolidColor;
nativeXrCamera.backgroundColor = Color.black;
var panel = gameObject.AddComponent<RemotePairingPanel>();
panel.xrCamera = nativeXrCamera;
panel.trackingOrigin = nativeTrackingOrigin;
panel.CameraFactory = () => new RokidRemoteQrCamera();
```

`RokidRemoteQrCamera` 是包内可复用的相机适配器，在 Android Rokid 设备上显式调用厂商原生预览 API；应用仍需安装并启用 Rokid OpenXR SDK。其他设备实现 `IRemoteQrCamera` 并提供到 `CameraFactory`，无需修改配对或媒体代码。相机帧仅用于本地扫码，不上传到主机。应用需要声明并允许相机权限；Rokid SDK 的 Android 清单已声明该权限。


诊断扫码取景时可显式设置 `panel.showCameraPreview = true`。眼镜端会显示送入解码器的相机帧，保持原始宽高比并随头部视角移动；连接、暂停和退出时清理预览。预览和扫码最多每秒五帧，解码在后台进行。日志仅记录帧尺寸、格式、计数和识别状态，不输出二维码内容或配对码。

主机显示二维码，头显自动扫描后校验主机证书并配对，无需手势输入数字。二维码五分钟有效，应用应在到期前刷新，连接后隐藏。配对失败会释放会话并恢复扫码；失焦、暂停、退出和开始连接时释放相机。识别以单个后台任务执行，每秒最多五帧，串流时不扫码。

客户端应使用仅含原生 XR Rig 和 Remote 引导组件的独立场景；游戏场景、资源和状态留在主机。声音与追踪通过连接传输。应用自行配置各平台构建、application identifier、XR Loader、相机及麦克风权限；本包不会修改项目构建配置。

## 依赖与接入边界

- Unity 6，项目使用 6000.6.5f1；必须启用 Input System（或 Both）。
- 当前媒体后端固定为 `com.unity.webrtc@3.0.0`。上游已标记弃用，依赖被集中封装在 `RemotePeer`；当前版本只对记录中的 Mac/Metal 场景进行了验证，不代表后续 Unity/平台兼容性承诺。
- Android 使用 ARM64、原生 OpenXR 与设备厂商 Loader。现有 Rokid profile、Loader gate、SDK 由项目负责，核心包不会自动更换。
- 主机调用 `RemoteHost.StartHosting(camera, trackingOrigin, certificate)`。证书必须含私钥；调用者负责其生命周期，直到主机停止。核心不捆绑证书库。本项目适配器复用已有 Bouncy Castle 证书生成器。
- 客户端调用 `RemoteClient.Connect(camera, trackingOrigin, trustedInvite, code)`。`trackingOrigin` 为原生相机的追踪偏移父级，与手部关节所属的 session space 一致；不能传任意场景根。
- `TrackingFactory` 可提供厂商追踪适配；`OutgoingAudioFactory` 可接入应用已有音频总线/回声处理。每次连接必须返回新的、可被 peer 释放的媒体轨道。
- 主机独占一个远程输入源；不能与本地 XR 手部设备或 XRI 模拟器同时控制一个 rig。

## 媒体与 XR

主机根据客户端实际双眼非对称投影、眼部偏移渲染两个相机，GPU 合成为单条 H.264 左右眼视频。没有逐帧截图、PNG/JPEG 压缩或 CPU 像素回读。16 像素高的隐藏标记区携带帧号和 CRC16；姿态矩阵由无序 DataChannel 发送，客户端在 GPU 上核对视频中的标记后才使用对应矩阵。

客户端按原生双眼视图采样，执行旋转重投影，然后交由 XR runtime 显示。投影每帧初始化，原生 XR 的 `onBeforeRender` 回调再进行临近显示的更新；没有该回调的编辑器或非 XR 环境也能更新视图。显示和打包着色器显式声明纹理属性，支持独立项目中的材质绑定。元数据纹理使用显式全精度 `sampler2D_float`，避免移动端默认半精度舍入帧号、CRC 和投影系数，误判合法视频帧并输出黑色。缺少匹配元数据、追踪失效或越出源视锥时输出黑色。标记区使用协商后的**归一化高度**，在 WebRTC 动态缩放视频后保持正确。帧元数据存储固定 128 槽，拒绝过旧数据与旧追踪原点。

H.264 的 level 按实际设备能力协商，分辨率需要满足该 level 的宏块/秒预算。Android 查询硬件 AVC 解码器的 level 和尺寸范围。当前 Unity Apple 原生 codec factory 固定报告 3.1，而 VideoToolbox 可处理更高 level，因此保持原生 codec preferences 不变，在受设备能力约束的 SDP 中协商选定 level。该路径已经用真实编解码验证，其他后端仍需对应测试。

当前重投影仅修正旋转；没有深度辅助平移重投影、运动矢量、视锥之外的内容补全，也没有原生合成层提交插件。**不能据此声称已达到通用沉浸式 XR 串流的舒适性指标。** Rokid 为光学透视，远端背景使用黑色，不传输真实环境相机画面、平面网格、空间锚或真实环境深度。

游戏混音使用 Opus 下行，麦克风使用 Opus 上行。内置主机播放源提供 DSP 块参考，从发送混音中减去收到的语音，避免数字回送。它不是完整的声学回声消除器；头显扬声器到麦克风的实际回声表现需要真机验证。可通过音频工厂接入已有的 AEC/音频总线。

## 输入、连接与资源

- 头部与控制器使用包拥有的虚拟 Input System 设备；手部通过真实的自定义 XR Hands subsystem 及标准 `XRHandDevice` 提供给 XRI。
- 快速状态走无序、无重传通道；按钮边沿与周期完整快照走可靠通道。按序号去重，失效时释放输入，避免卡住选择/抓取。
- `RemoteHost.SendHaptic` 可向设备发送震动命令；未把所有第三方原生 haptic 后端自动桥接到该 API。
- TLS 1.2 信令先验证完整 SHA-256 证书指纹，再发送六位码。媒体使用 WebRTC 自带的加密；配对失败限速，消息大小与队列有上限。
- 自动发现使用 UDP 广播 47772；TLS 默认 TCP 47771；媒体使用协商的 UDP 端口。没有公网信令、STUN/TURN 服务依赖。路由器客户端隔离、VPN 选路和防火墙仍会影响互访。
- 发现公告本身不可信。扫码直接传递可信屏幕中的完整证书指纹和配对码，仍先校验证书再提交配对码。原生 `RemoteClient.Connect` API 保留，不能把发现公告自动当成可信邀请。
- QR 编解码使用官方 ZXing.Net 0.16.11（Apache-2.0），程序集、许可证和来源校验信息在 `Runtime/Plugins/ZXing`。独立核心只定义 `IRemoteQrCamera`；Rokid 相机回调适配为包内 `RokidRemoteQrCamera`，不改变厂商 SDK。
- `XRRenderParameter.viewport` 为归一化区域，眼睛分辨率通过视口尺寸乘渲染纹理尺寸取得，兼容双层纹理和左右眼横排。能力协商异常会进入失败状态并释放会话，避免协程因未捕获异常停住。
- 停止时删除捕获相机、纹理和包拥有的输入设备，恢复主机原先的帧率、VSync、后台运行及项目适配策略。安装包不会启动服务或改变已保存的场景。

## 验证

`Tools/xr/remote-tests/run.py` 创建隔离 Unity 项目，使用真实 TLS、ICE/DTLS、H.264/Opus、Metal/VideoToolbox 和 URP。追踪样本与音频输入由测试提供，**不是头显硬件或 Wi-Fi 测试**。

```sh
python3 Tools/xr/remote-tests/run.py --urp --eye-size 1440 --duration 30
# Also resolve all four PhantomLab packages in a project containing only test fixtures:
python3 Tools/xr/remote-tests/run.py --all-extensions --urp --eye-size 1440 --duration 2
```

可用 `--webrtc /path/to/extracted/com.unity.webrtc` 指向已校验的官方包；否则由 UPM 解析固定版本。需允许 Unity 访问本机授权、网络及 GPU；不要使用 `-nographics`。测试不会构建应用。

结果位于隔离项目的 `results.json`；本次验收副本位于仓库 `Design/XRRemote`。扫码回归 `qr-pairing-regression.json` 包括实际 QR 图像经相机帧接口触发 TLS/WebRTC、旋转灰度图识别、暂停/恢复、协商异常恢复及资源释放；相机输入由测试提供，不能替代 Rokid 真实相机验收。`qr-android-compile.json` 记录核心与 Rokid 回调分支的 Android C# 编译，未运行 Android 构建。其中明确记录实际解码尺寸、测量时长、真实帧计数、硬件编解码器，以及 `headsetValidated=false`、`buildRun=false`。

真机验收仍需：指定型号的手部/控制器输入、双眼与光学显示、麦克风权限和回声、同一 AP 的持续帧率与帧间隔、转头延迟、重定位、Wi-Fi 丢包/断线、30 分钟温升，以及客户端资源释放。当前短时回环结果不能代替这些指标。
