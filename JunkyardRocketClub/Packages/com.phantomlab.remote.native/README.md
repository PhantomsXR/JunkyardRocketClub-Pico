# PhantomLab Remote Native Media — 双目视频与追踪回传

当前实现包含 Mac → Rokid 的双目视频，以及头部、双手关节、捏合/抓取与控制器操作回传；不代表完整 XR Remote 已经真机验收。

- Mac Apple Silicon：按眼镜提供的每眼投影、相对眼姿态和 IPD 分别渲染，GPU 合成左右并排图像 → IOSurface → VideoToolbox 硬件低延迟 H.264。捕获相机独立于 Unity Game 视窗。
- RFC 6184 RTP 单 NAL/FU-A；每个访问单元携带帧号、微秒 PTS 和实际捕获的头部旋转/追踪序号，SRTP/SRTCP 使用 libSRTP 2.8.0。每次连接的随机密钥仅通过已配对的 TLS 信令发送。
- Android ARM64 / OpenGLES3：检测硬件 H.264 解码器及 60fps 分辨率能力，MediaCodec 输出 SurfaceTexture，GPU 采样 OES 到 Unity 2D 外部纹理。仅在解码器声明支持时启用 low-latency。
- 客户端追踪快照使用反馈 SSRC 的独立 SRTP 流回传，同一 UDP 端口区分 RTP 视频、RTP 追踪与 SRTCP PLI。快照按 MTU 分片，保留最新完整快照；主机复用核心的 XR Hands / Input System 桥接，250ms 未收到有效追踪即释放输入。
- 有界队列、100ms 分片截止、丢弃破损访问单元、PLI 请求 IDR；无 CPU 原始像素回读。当前固定码率，无自适应拥塞控制或 FEC。
- 已呈现时间戳来自 SurfaceTexture；原生渲染事件按该时间戳同时更新图像与浮点姿态纹理。每个 Unity 帧只推进一次图像，确保双眼使用同一帧。Surface 同时只保留一个尚未锁存的图像；短时解码突发按序交接，已解码队列超过 50ms 时间跨度或等待时间时丢弃旧帧追赶。
- 眼镜按当前每眼投影显示对应半幅图像，并在渲染前用最新眼旋转重投影捕获帧。只支持旋转重投影，不含位置/深度重投影；超出捕获视野的区域显示黑色。姿态尚未就绪或追踪原点变化时退化为普通视频，避免整帧黑屏。
- 视频为 Background+1 且不写深度，本地手部在视频之后渲染；项目适配器仅在主机捕获相机渲染期间排除远程手部，避免视频内外出现两套手。没有远程场景深度，因此本地手不会被远端物体按深度遮挡。

## 接入

安装本包及 `com.phantomlab.remote`。主机添加 `NativeRemoteHost`，提供源 Camera 与含私钥的证书，调用 `StartHosting`；停止时调用 `StopHosting`。客户端使用 `NativeRemoteClient` 或经 `RemotePairingPanel.ClientFactory` 创建。可通过 `ConfigureCaptureCamera` 适配 URP 等管线。

默认每眼目标 640×400 / 60fps / 总码率 6Mbps；双目传输尺寸为 1280×400，硬件不支持时从协商列表中选择较小的双目尺寸。每眼投影不随视频宽高比替换为 Game 视窗 FOV。客户端不支持 Vulkan，遇到不支持的后端、编解码器或首帧超时会返回错误。displayVersion=2 的客户端必须使用匹配的主机及原生插件。更新原生插件后需重启已加载插件的 Unity Editor。

本项目仅在已有 `Rokid Remote Client` Build Profile 中覆写 OpenGLES3；全局游戏 PlayerSettings 不改。安装通用包不会自动修改其他项目设置。旧版已安装的 WebRTC 客户端不能连接原生主机，真机联调需使用匹配版本的客户端；本次未构建或安装应用。

## 原生插件与验证

`Tools/xr/build_native_remote.py` 只编译插件，不构建 Unity Player。源码在 `Native~`，引用本机 Unity PluginAPI 头文件，不分发这些头文件。脚本下载固定 SHA-256 的官方 libSRTP 源码，支持离线 `--srtp` 参数。随包提供 Mac ARM64 和 Android ARM64 二进制；不支持 Intel Mac 主机。Android ELF 使用 16KiB 段对齐。

- `Tools/xr/native-tests/run_transport.py`：RTP 边界/乱序/丢失、原生 SRTP 篡改与重放拒绝、加密 UDP 回环和 PLI。
- `Tools/xr/native-tests/run_metal.py`：真实 Metal → VideoToolbox 硬件编码/解码，检查 180 帧 PTS 与色块，`--width 2560` 验证双目总分辨率。结果不是 Wi-Fi 或头显性能。
- `Tools/xr/native-tests/run_unity.py`：临时空项目独立编译，执行真实 Unity RenderTexture → 原生编码 → TLS/SRTP 接收，并验证追踪回传进入 XRHandDevice、XRI 捏合抓取、超时释放与重连；使用真实 GPU 像素检查左右眼非对称投影、旋转重投影、失效姿态回退、本地手部遮挡和独立双眼打包。不运行游戏场景、不构建 Player。
- `Tools/xr/native-tests/validate_android_bridge.py`：使用包内 Android Library 的实际 Gradle 源集编译 Debug/Release，并检查 DEX 中存在 `com.phantomlab.remote.NativeVideo`；不生成 APK/AAR。Java 桥接库自带 `build.gradle`，不能依赖 Unity 默认 Android Library 模板编译 `src` 目录。
- `Tools/xr/remote-tests/compile_android.py <project> --assembly PhantomLab.Remote.Native`：Android 条件分支的 C# 编译，不等于 IL2CPP 构建或设备验证。

当前未实现原生链路的音频双向传输、深度/位置重投影及自适应码率。双目显示与追踪回传需要更新主机与客户端；旧应用不会自动获得这些改动。Android SurfaceTexture 的真机生命周期、画面方向/色彩、Wi-Fi 丢包、长时间温升和稳定 60fps 尚待 Rokid 验收。已安装设备的旧版本黑屏问题不能据此宣称解决。

本项目的工坊适配器在 Remote 主机运行期间暂停本地 XR 模拟器及其设备生命周期组件，使用远端追踪驱动已有相机、手部显示与 XRI 交互，停止后恢复。通用包不依赖工坊程序集。

连接日志每 5 秒输出渲染线程实际锁存次数计算的 textureFps、decodedFps、TLS 心跳 RTT 与 trackingToTextureMs。后者使用客户端自身时钟关联追踪序号及实际显示帧，包含回传、主机渲染/编解码/视频传输及客户端观测延迟，不含 XR compositor/显示扫描；不是光子到光子的端到端测量。局域网性能必须以真机联调为准。

手部采集读取 XR Hands 的关节与 common gestures，并兼容基于 usage 的 OpenXR 手势设备及旧 XR feature usages。Rokid 的 `RokiHandTracking` 是 `OpenXRDevice`，原生 action map 包含 `devicePose`、`TriggerButton`、`GripButton`，部分托管布局只暴露两个按钮（使用对应骨架的追踪状态）；不能仅按 `XRController` 查找，也不能只读取模拟量 trigger/grip。原生按下与松开优先于关节距离估算；多手部子系统逐手选择有效数据，空闲子系统不会截断查找。骨架丢失时不重放残留按键。

`XR uplink` 与 `XR received` 日志包含同一个追踪序号、两手关节掩码、捏合/握持值及射线位置，在追踪或按键边沿输出（另有 10 秒状态日志），用于分别确认采集、传输和主机接收。客户端采集修复必须更新眼镜应用后才会生效；源码编译通过不等于已安装版本完成真机验收。

主机仅在接收到已追踪的控制器数据时创建 RemoteController，切回手部或追踪丢失时移除，避免占位控制器阻断 XRI 的 TrackedHand 模式。Editor 内测试世界空间 UI 时需保持 Game View 焦点；眼镜回传与 XRHandDevice 输入正常，不代表无焦点的 Editor 会派发 UI Toolkit 点击事件。

## 主机分段计时与延迟

主机每帧 `Timing` 与 `TimingReceived(frameId, timing)` 来自同一编码访问单元、同一原生单调时钟：

- `gpuPrepareMs`：原生提交到调用 VideoToolbox 编码，含渲染事件排队、GPU 完成和完成回调调度。`renderQueueMs` 与 `gpuWaitMs` 为其细分，两者之和等于该段。
- `codecMs`：调用 VideoToolbox 到编码回调完成 Annex-B 打包、入队，含系统回调交付开销，不声称是芯片内部的纯硬件执行时间。
- `outputWaitMs`：编码结果入队到发送端取出结果。此后 SRTP/UDP、接收、解码和 compositor 不在计时内。
- `gpuCommandMs`：包含该帧的整个 Metal command buffer 的 GPU 执行时间，是辅助诊断项，不能再加到总耗时上。

`TimingSummary` 和每五秒 `Host timing` 日志给出最近 300 个样本的均值与 P95。总耗时 P95 从同帧总和单独计算；各段 P95 不能相加。已有 Editor“编码链路耗时”行悬停可查看最新三段值，未新增布局或入口。

主机在完成双眼打包和 IOSurface 拷贝编码事件后通过 Unity Metal V2 接口提前提交当前 command buffer；编码结果由专用线程取出并入 SRTP 队列，避免等待主线程下一次 Update。停止或重连时先结束取帧线程，再释放传输和编码器。姿态元数据使用并发帧号表，视频及其姿态保持配对。

`Tools/xr/native-tests/profile_host.py` 通过现有 Pipeline 端点采集已运行主机，预热 3 秒后记录 20 秒 CSV。`--ab` 在同一连接运行原方式、仅后台取帧、仅提前提交、组合优化及重复对照，每段预热 3 秒并采样 15 秒，结束恢复组合优化。测试期间保持连接；不会构建或安装应用。固定分辨率/码率，并尽量保持场景负载一致。

## 低分辨率与并行解码

默认将每眼宽高各减半（640×400），两眼合计 1280×400，像素数为原 2560×800 的 25%，目标码率 6Mbps。保持左右眼独立投影、IPD、完整画面和本地手部，不裁切视野。已安装客户端原本就提供此硬件解码档位，因此分辨率调整可只更新主机；并行解码改动需要匹配的新客户端/Android 原生库，源码变更不会自动更新已安装应用。

主机保留异步硬编和后台编码输出。客户端由 SRTP 接收线程唤醒专用压缩码流送入线程，持续送入原生队列，Unity Update 不再负责稳态送帧。MediaCodec 使用异步可用缓冲回调，输入和输出由两个原生工作线程并行处理，避免输入等待或 Surface 输出背压互相阻塞；短时输出按序交接，超过呈现队列时间预算才丢弃旧的已解码画面。停止时先结束送帧，再停止/回收解码器及渲染资源。

纹理更新仍在 Unity 渲染线程执行，改用 NDK SurfaceTexture API，避免逐帧 JNI float 数组分配；没有新的已释放帧时跳过重复纹理更新。元数据继续按 SurfaceTexture 的真实时间戳绑定，双眼共用同一帧。

新版 `XR media` 日志同时输出 receivedFps / fedFps / decodedFps / textureFps、RTP 访问单元丢失、接收队列丢弃、原生输入队列重置和已解码输出丢弃。`DecoderStats.queueMs/decodeMs/renderWaitMs` 对应最近实际锁存图像的同一 PTS，使用原生单调时钟，分别表示原生接收至入硬件、入硬件至输出回调、输出回调至纹理锁存；不包含 compositor 或显示扫描。

`run_metal.py --width 1280 --height 400 --bitrate 6000000` 验证半分辨率硬件链路；`--dump <path>` 可生成 `run_android_decoder.py --fixture <path>` 使用的固定色块/姿态验证流。后者使用临时 app_process DEX/GLES3 pbuffer 测试器调用生产 Android 原生库，检查真实硬件解码、颜色、姿态纹理、帧序及释放，不生成/安装 APK 或 AAR。原生独立测试也不等于完整 Unity/XR 客户端验收。

本轮低分辨率实测：Mac 主机 1197 帧，59.8fps；GPU 准备、编码回调和取出三段总耗时平均 6.29ms / P95 10.96ms。Rokid 独立原生测试向生产库送入 202 帧，全部入硬件，解码 201 帧（无 EOS 的末帧保留 1 帧），持续解码约 59.9fps，队列无重置，颜色/姿态纹理检查通过。该测试约 3.4 秒，不含 Wi-Fi、完整 Unity XR 场景或 compositor，不能当作端到端稳定 60fps 验收。完整报告位于 `Design/XRRemote/NativeBaseline/half-threaded-acceptance.json`。

已安装旧客户端在同一低分辨率测试中，解码计数约 40–47fps，TLS 心跳 RTT 约 21–114ms。旧版 textureFps 仅统计主线程观察到的 PTS 变化（约 37–43fps），无法精确反映渲染线程锁存次数。新版本已改用原生锁存计数，并拆分接收/送帧/解码/锁存阶段；仍需匹配客户端的完整 Wi-Fi 实测来区分网络、送帧调度和渲染停顿，本轮未构建或安装客户端。

### Wi-Fi 突发引起的停顿修复

2026-11-17 21:59 更新的客户端已含异步解码，22:00–22:05 真机日志确认：多段接收约 60fps 且 RTP 丢帧计数不变，接收队列丢弃却仍增长；最新样本原生输入队列重置 26 次，accepted 比 submitted 多 78 帧。原先接收队列上限 2 帧、原生输入上限 3 帧，短时批量到达就清除仍完整的预测帧，随后等待 IDR，放大了网络/调度抖动。

接收队列和原生输入队列现在允许最多 8 帧、捕获时间跨度最多 100ms 的短时突发，消费者仍立即取帧，无固定预缓冲。超过任一上限仍清理并请求关键帧，保持延迟和内存有界，不在丢弃依赖帧后继续解码 P 帧。已解码输出交接策略见下节，不能仅以最新帧覆盖来代替稳定呈现。

真实加密 UDP 回归加入 6 帧突发、过量积压及 IDR 恢复：旧 2 帧策略在同一用例失败，新策略通过（总计 191 项）。`run_android_decoder.py --preload 5` 在初始化前暂存 5 帧，验证真实原生库不会因短时积压丢弃依赖链；该测试不构建或安装应用。证据位于 `Design/XRRemote/NativeBaseline/latest-stutter/`。完整客户端的修复后 Wi-Fi 验收仍需更新应用，不能用独立原生测试代替。

本次修复后的 Rokid 原生突发测试已通过：初始化前预送 5 帧，202 帧全部入硬件、201 帧解码（末帧保留 1 帧），约 60.0fps；queueResets=0，颜色及姿态纹理检查通过。原生队列 P95 等待约 0.31ms，解码回调 P95 20.13ms，回调至纹理锁存 P95 9.32ms。对应 `latest-stutter/burst-android-hardware.json`；各段 P95 不可相加。仍未打包或安装包含本次队列修复的 Unity 客户端，完整 Wi-Fi 流畅度不能据此宣称已验收。

### 解码输出与纹理呈现交接

22:13 重打包客户端的连续约 25 秒实测确认接收、送帧和硬件解码均约 59.8fps、输入队列零重置，但纹理锁存约 47.3fps。1496 帧解码对应 1183 次纹理锁存，其中 77 帧是输出工作线程主动丢弃，其余差值包含 Surface 合并和采样边界在途帧。`SurfaceTexture.updateTexImage` 选择最新图像并可能跳过先前图像，见 [Android 官方说明](https://developer.android.com/reference/android/graphics/SurfaceTexture)。这不是纯硬件解码性能不足的证据。

原生输出工作线程现改为同一时间只向 Surface 提交一个未锁存图像；Unity 渲染线程完成图像及同 PTS 姿态纹理更新后，再唤醒输出线程。输入和回调线程仍独立，不在 Unity 主线程等待解码。不加入固定预缓冲；短时突发按序呈现，如果已解码队列的捕获跨度或已解码等待超过 50ms，则释放旧输出而不显示，以限制追赶延迟。只丢已解码帧，不破坏 H.264 参考链；双眼仍共用同一 PTS，旋转重投影和本地手部不变。

此策略可能让突发中的帧多等待一两个显示周期，须同时比较纹理帧率、帧间隔和呈现等待，不能仅用 decodedFps 宣称流畅。`run_android_decoder.py --burst 3 --render-fps 80 --native-library <path>` 使用同一编码流、按 60fps 的 PTS 将三帧成批送达，在 80fps 渲染下对照不同原生库；突发测试重新生成连续 PTS，原始编码内容/帧号/姿态不变。这是独立硬件测试，不包含 Wi-Fi 或完整 Unity XR 场景。当前原生代码编译通过，真机对照尚待眼镜重新联网；未打包或安装应用。
