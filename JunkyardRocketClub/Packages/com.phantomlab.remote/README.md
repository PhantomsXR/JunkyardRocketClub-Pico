# PhantomLab Remote core

通用 XR Remote 的配对、TLS 信令、扫码相机接口、发现和追踪协议。核心不再依赖 Unity.WebRTC；媒体由独立后端提供。

当前项目使用 `com.phantomlab.remote.native` 的原生双目视频与旋转重投影实现。调用方在专用客户端场景创建 `RemotePairingPanel`，设置 `xrCamera`、`trackingOrigin`、`CameraFactory` 和 `ClientFactory`。例如：

```csharp
panel.ClientFactory = go => go.AddComponent<PhantomLab.Remote.Native.NativeRemoteClient>();
```

Mac 窗口的二维码继续传递完整证书指纹与六位配对码。先校验证书，再通过 TLS 发送配对码；发现广播不能替代可信二维码。

包不引用游戏程序集，也不自动创建场景、修改图形 API 或改变游戏交互。证书由调用方提供，包不绑定证书生成库。

旧后端保存在仓库 `Extensions/com.phantomlab.remote.webrtc`，未安装到当前项目。需要旧链路时显式添加该包及 Unity.WebRTC 依赖，其原有 API 位于 `PhantomLab.Remote.WebRTC` 程序集，命名空间保持 `PhantomLab.Remote`。

原生基线的实现范围、复现步骤和验收限制见 Native 包 README。
