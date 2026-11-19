定位卡对齐 + 手机第三视角观战（首版）

已实现
- 已完整使用通用 Package Host / Publisher / Viewer / Discovery / Alignment；旧观战角色、帧协议和重复实现已删除。
- 通信协议为 2，打印定位卡内容 jrc-tabletop-card-v1 保持不变；不要混用旧手机包与新版头显端。
- 同一 Wi-Fi 的 Package TLS 独立观战端点，独立于四个玩家席位；最多两个手机观战端。
- 手机接入 Android ARCore / iOS ARKit，使用自身相机拍摄现实玩家和桌面，叠加实时部件、液量、飞行、喷流、爆裂/触地/最高点/纪录特效。
- 每位玩家的组装和浮空材料分别同步；比赛中的火箭及关键飞行特效由房主统一发布，避免重复，也覆盖以队伍为单位的合作赛。
- 观战端没有游戏 WorkshopSession、组装/抓取组件、经济结算、麦克风或准备状态；客户端与服务器均禁止观战端执行比赛命令。
- 单独的 _uxrobs._tcp 自动发现通道持续发布满员/进行中房间。原玩家 _jrcparty._tcp 的列表及可加入规则不变。
- 四人房间无需腾出位置。观战退出、掉线不改变玩家名单或比赛流程。

定位方式
- Rokid：现有 OpenXR + 官方 Rokid AR Foundation 图像追踪，读取整张参考图。
- Quest 3 / 3S：官方 MRUK 83 原生 QR 追踪库，外接现有 Unity OpenXR instance/session；不导入 Meta 的交互 Rig，不接管手势。
- 手机：AR Foundation 6.6.2 + 对应 6.6.2 ARCore / ARKit 图像追踪。
- 所有设备把结果换算到整张卡的中心：+X 向卡片右侧，+Y 为桌面法线，+Z 向印刷图上方。
- 多次稳定观测约 0.75 秒后锁定。首次识别失败不会使用猜测坐标。
- 房主发布公共场景的卡片相对位置/朝向/尺度；其他头显对齐公共景观与对应座位发射位置。个人组装区、材料/UI 锚点、XR Origin 不移动，原 UI 布局和补间不变。
- 个人操作台不强制叠在同一位置；这是公共场景对齐和观战，不新增同时争抢同一火箭的编辑逻辑。
- 没有可靠定位卡时头显继续原放置方案；手机等待各玩家识别定位卡，不绘制未对齐玩家的虚拟内容。

打印
1. 打开本目录 WorkshopCard-240x180mm.svg，按实际尺寸 100% 打印在 A4 横向纸上；也可使用 PNG（254 dpi）。禁止“适合纸张”缩放。
2. 裁切后的整张卡必须是 240 × 180 mm；QR 黑色编码区是 120 × 120 mm，不包含留白。
3. 卡片平放、固定在桌面上，避免反光或弯折。每台设备都需看清整张卡/QR 一次；锁定后不要移动卡片。
4. QR 内容是 jrc-tabletop-card-v1。它只标识空间参考，不含房间密码或账号信息。
5. PNG 已用 OpenCV 从完整图片实际解码验证。生成器位于 Tools/xr/generate-workshop-card.py。

Editor 查看与配置
- 手机场景：Assets/JunkyardRocketClub/Scenes/PhoneMRObserver.unity。
- 手机配置：Build Profiles 中 Phone MR Observer Android / Phone MR Observer iOS。
- 切换到手机配置时 Android 使用 ARCore；返回头显配置恢复原来的 Android OpenXR Loader。iOS 使用 ARKit。
- 独立的手机 URP renderer 包含 AR 相机背景，不修改头显原 renderer。
- Quest QR 原生库仅 Android ARM64，Rokid、手机和 Editor 都不会加载它。
- Editor 菜单：Junkyard Rocket Club > XR Tabletop > Shared card and phone observer。
  Prepare assets：重建定位卡库、Rokid 原生识别数据库和手机场景/配置，不打包。
  Validate provider configuration：检查各设备 provider/原生库隔离，并恢复原 Android Loader。
  Validate observer：运行四个 TLS 玩家 + 观战回归；使用合成定位卡位姿，不依赖真实手机相机，不打包。
- 本目录 editor-observer.png 是 Editor 合成位姿验证图，灰色背景不是手机透视相机实拍。
- 二进制原生库版本/官方来源/SHA256/许可见 Assets/JunkyardRocketClub/Plugins/QuestCard/。

以后真机测试流程
1. 同版本头显客户端创建房间，其他头显照常加入、照常手掌停留 3 秒放置场景。
2. 头显看向固定定位卡；Quest 首次会请求系统空间权限。房主识别完成后，其公共场景成为空间基准。
3. 手机使用独立观战配置运行，允许相机和本地网络权限，选择房间（有密码则填写），对准同一张卡。
4. 手机固定在三脚架上，保留 AR 相机的实际内参和追踪；首版没有虚拟摇镜/轨道镜头控制。
5. 检查现实手指/桌沿与虚拟发射盘是否贴合，绕桌检查四个座位方向，然后测试装配和一次完整飞行。
6. 同一 Wi-Fi 需要允许设备互访与 mDNS；自动发现不可用时，可在手机填写房主独立观战端点的完整 xrobs:// 邀请地址（不是游戏 jrc:// 地址）。

本轮验证边界
- 已完成：Editor 编译，真实本机 TLS 多端回归，公共场景/座位的卡片坐标换算，手机场景实际渲染，QR 解码，Rokid 原生图像库预处理，ARCore/ARKit/Quest/Rokid 配置隔离，Android 房间发现 Java 编译，以及原有头显启动/放置/场景出现回归。
- 尚未完成：Rokid + Quest + 真实手机的共同实卡精度、QR 原生 SDK 运行、ARCore/ARKit 相机透视和持续帧率。尤其 Quest QR 的平面坐标轴转换需要实卡交叉核验；数学回归不代表已验证真机精度。
- 设备必须实际提供相应图像/QR 追踪能力；不声称所有型号 Quest 都支持 QR。Quest 3 / 3S 是这轮目标机型。
- 固定机位/静止定位卡是首版边界。没有接入云锚点、深度遮挡、手机语音或录像分享；真人通过相机显示，不叠一份 Avatar。
- 移动定位卡、重新设置系统空间或重启 AR 会话后，需要重新进入房间并识别同一卡片；首版不提供持久空间恢复。
- 本轮未生成 APK / Xcode 构建，未安装任何设备；旧安装包不含新协议，需要之后获准打包的同版本客户端才能真机联调。

官方资料与本地参考
- Unity AR Foundation 图像追踪：https://docs.unity3d.com/Packages/com.unity.xr.arfoundation@6.6/manual/features/image-tracking.html
- Meta MRUK QR：https://developers.meta.com/vr/documentation/unity/unity-mr-utility-kit-qrcode-detection/
- Meta MRUK QR 示例：https://developers.meta.com/vr/documentation/unity/unity-sample-mruk-qr-code/
- 官方 MRUK 83 npm：https://npm.developer.oculus.com/com.meta.xr.mrutilitykit/-/com.meta.xr.mrutilitykit-83.0.0.tgz
- 项目嵌入的官方 Rokid provider：Packages/com.rokid.openxr/Runtime/ARFoundation/。
