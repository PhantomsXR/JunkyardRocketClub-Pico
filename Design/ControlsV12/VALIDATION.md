# 全局滚动条与数值滑杆 V12

2026-10-28。Unity UI Toolkit 共享皮肤，PC 与手机使用同一套视觉规则，保留原生拖动、指针捕获、滚轮、触摸和键盘行为。没有构建安装包。

## 设计调整

- 分离数值 Slider 与 Scroller 内部 Slider 的样式。清理原有全局滑块规则，避免橙色数值握柄、尺寸和边框污染滚动条。
- 数值滑杆：柔和的圆角轨道、随值变化的填充、奶油色握柄和三条细握纹；水量采用蓝绿色，压力按实际安全／边缘／危险状态变化。
- PC 握柄约 28×26 单位，手机约 32×30；操作轨道至少 44／50 单位高。外观保持轻量，输入区域保留足够高度。
- 滚动条：移除箭头按钮、重边框和默认描边，改为细胶囊；竖向可操作通道 14 单位，实际绘制宽度 6 单位。手机材料行保留细横向位置提示，内容区仍支持整行手势滚动。
- 浅色纸面、深色材料盘、悬停、焦点、按下、禁用与高对比度状态统一处理。没有添加影响精确操作的尺寸缩放动画。
- `WorkshopControls.uss` 为共享皮肤；`WorkshopControlSkin` 只给真正的参数滑杆开启原生填充并加入不接收指针的握纹，不替换原生控件或回调。
- 修复时序字段的旧布局：标签不再占用横向轨道宽度，改为标题在上、轨道与数字输入在下；数字输入框使用同一套圆角与焦点配色。
- 覆盖工坊、准备、部件调整时序、设置与模态框、原理帮助、蓝图库、试验记录和结算滚动区域。原有 CRT、部件卡、装配检查与手机导航文档也接入共享皮肤。

## 资料依据

- [Unity Slider 文档](https://docs.unity3d.com/6000.0/Documentation/Manual/UIE-uxml-element-Slider.html) 与 [Scroller 文档](https://docs.unity3d.com/6000.0/Documentation/Manual/UIE-uxml-element-Scroller.html)：用对应的 USS 层级设置原生控件，分清数值调整与滚动位置。
- [Unity Foundations：Slider](https://www.foundations.unity.com/components/slider)：连续调整、即时反馈和禁用状态的表达。
- [Apple HIG：Sliders](https://developer.apple.com/design/human-interface-guidelines/sliders)：填充表示已选范围、熟悉的方向和即时反馈。
- [Game Accessibility Guidelines：控制尺寸与间距](https://gameaccessibilityguidelines.com/ensure-interactive-elements-virtual-controls-are-large-and-well-spaced-particularly-on-small-or-touch-screens/)：精度与触控范围应兼顾；手机的细滚动条同时提供内容区滑动替代。

## 验证

Unity Play Mode 中使用虚拟 Mouse／Touchscreen 注入连续真实输入，检查材料浏览不误安装、PC 滚轮、设置和蓝图库滚动条直接拖动、动态原理滑杆、水量滑杆、压力危险状态及无水时禁用。额外检查轨道与握柄对齐、数值填充、滚动条没有数值握柄、所有活动 UI Document 均挂载共享样式。

手机：1334×750、2532×1170、2034×1398、1335×1878；PC：1600×900、1280×720；100%／150% 缩放及合成安全区。属于编辑器模拟，无手机实机测试。

- [PC 结果](PC/validation.json)：132 项通过。
- [手机结果](Phone/validation.json)：176 项通过。
- [数字输入布局复核](PC/numeric-layout.txt)：修复输入框继承大内边距造成的文字裁切后，在 Unity 确认文字内容高度充足，数值完整可读。

截图：[手机水量滑杆](Phone/water-slider.png)、[手机蓝图库滚动条](Phone/library-scrollbar.png)、[PC 水量滑杆](PC/water-slider.png)、[PC 时序滑杆与数字输入](PC/timing-delay.png)。

重跑菜单：`Junkyard Rocket Club / Validation / Control skin - PC (no build)` 或 `Phone (no build)`。使用临时进度与蓝图样本，退出后恢复原始进度对象、输入设备和设置；不会消耗真实存档的首次帮助提示。
