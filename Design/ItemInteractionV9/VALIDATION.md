# 物品浏览与装配交互 V9

2026-10-28。依据用户审核通过的调整计划实现；仅在 Unity 编辑器 Play Mode 验证，没有构建安装包或导出 Xcode 工程。

## 修复与行为

- 手机的材料 ScrollView 明确设为 Horizontal，PC 物品网格保持 Vertical。取消安装状态隐藏其他卡片的规则，选中零件后仍能继续浏览和更换材料。
- 卡片显示已装数量，并添加轻量滚动条。分类各自保存浏览位置，等待实际内容尺寸和滚动范围稳定后再恢复；不依赖固定毫秒延迟。
- 保留 Unity 原生触摸滚动；从图片、文字和空隙起滑都能滚动。补齐捕获到卡片或 contentContainer 时的 move/up/cancel 处理，取消触摸和失焦后不会留下错误指针状态或惯性。
- Unity 的触屏预览支持用鼠标拖动材料行。PC 保留滚轮、触控板事件和拖放安装；失焦取消后不产生松手误选。
- 材料列表始终用于选择要添加的材料；点击实际火箭部件用于编辑。唯一位置的替换明确标记“更换”，不自动转去编辑第一个同类已装部件。
- 手机安装时仅显示紧凑操作条：名称、对称数量、选位置、详情和取消。点高亮接口即可安装；已拥有零件不再重复显示“安装”按钮。“选位置”提供可点击的列表替代。安装后关闭操作条，可撤销整组尾翼。
- 编辑状态默认只有更换、拆下、调整。展开调整才显示适用的位置、旋转或时序等选项。主瓶胶带可在实际胶带范围点选，也可由主瓶的调整列表进入编辑。
- 安装错误留在操作条内，原因按钮显示完整说明，避免大型浮动通知遮挡作品。

## 验证方式

Phone 和 PC 主验证通过 InputSystem 的虚拟 Touchscreen / Mouse 注入按下、连续移动、松开、取消、滚轮等事件，走运行时 UI Toolkit 和游戏输入路径，不直接调用按钮命令字典来代替这些操作。触控板覆盖使用小数双轴 scroll 事件；不是物理触控板或手机实机测试。

Phone 矩阵：1334×750、2034×1398、2670×1878、1335×1878；100% / 150% 缩放、左右手、不对称安全区。Duo 的点比例与安全区是编辑器合成压力场景。检查放置条和操作入口的可达性，并在放置状态继续执行真实滑动事件。

覆盖从图片/文字/间隙起滑、首尾物品、慢滑和快滑、反向取消、分类位置恢复、滑动不误选/安装且不影响镜头、点击接口安装、对称数量选择、更换整组尾翼、直接点选胶带拆卸、整组撤销、位置列表、点击实际部件、调整收拢/展开、拆卸、PC 拖放和取消后恢复，以及 Unity 手机预览鼠标平移。

结果：

- [手机交互结果](Phone/validation.json)：236 项通过，连续完成两轮；无运行错误。
- [PC 交互结果](PC/validation.json)：64 项通过；无运行错误。
- [上层装配回归](../AssemblyRepairV6/Mobile16x9/validation.json)：77 项通过，包含串联、并联瓶体的尾翼、胶带和独立喷口安装与拆卸。
- [iPhone 布局回归](../IPhoneDuoV8/validation.json)：1461 项通过，覆盖安全区、缩放、左右手以及准备、蓝图库、结算页面。
- [手机常规 HUD 回归](../MobileHudV7/16x9/validation.json)：324 项通过，包含分类弹层、工作台可用面积和安装错误就地提示。

## 公开资料依据

- [Unity ScrollView 文档](https://docs.unity.com/en-us/engine/6000.6/manual/uitoolkits/uielements/uie-uxml-element-scroll-view)：滚动方向需配置 mode，内容横向布局不会自动切换方向。
- [Unity 开发者论坛的触摸滚动分析](https://discussions.unity.com/t/scrollview-touch-inertia-issues-and-workaround-ui-toolkit/1709712)：关注捕获后的事件接收面与惯性停止。实现使用公开接口，不反射修改 Unity 私有速度字段。
- [Apple 拖放指南](https://developer.apple.com/design/human-interface-guidelines/drag-and-drop)：拖放操作提供点击替代，并支持撤销。
- [Game Accessibility Guidelines](https://gameaccessibilityguidelines.com/ensure-controls-are-as-simple-as-possible-or-provide-a-simpler-alternative/) 和 [NN/G 渐进展示](https://www.nngroup.com/articles/progressive-disclosure/)：减少常驻操作，复杂参数按需展开。

## 重跑

Unity 菜单 `Junkyard Rocket Club / Validation / Item scrolling and assembly - Phone (no build)` 或 `PC (no build)`。测试使用临时进度文件；运行时暂时停用其他 Unity 输入设备，避免真实鼠标与注入的触摸互相干扰，不影响操作系统输入。结束后移除虚拟输入设备、恢复设备和输入设置及原有进度对象，并退出 Play Mode；手动停止 Play Mode 也会恢复输入设备和设置。
