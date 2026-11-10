# V43 公开资料与设计依据

研究日期：2026-10-31。范围：全游戏信息架构、交互、视觉、动效和现有屏幕适配。以下是从公开访谈提炼的原则及本项目的应用，不是所谓“任天堂统一 UI 标准”，也不复制其角色、图标和品牌外观。

| 公开资料 | 读到的观点 | 本项目如何转化 |
|---|---|---|
| [Nintendo：Iwata Asks，Wii Channels，第 2 章](https://www.nintendo.com/en-gb/Iwata-Asks/Iwata-Asks-Wii/Iwata-Asks-Wii-Channels/2-Redefining-the-Game-User-Relationship/2-Redefining-the-Game-User-Relationship-213553.html) | 增加功能时，不能让理解更困难；电视频道这个熟悉的隐喻帮助团队组织入口。该菜单的频道刻意等权，并非“大主按钮”的依据。 | 工坊使用材料抽屉、作品集、飞行记录等符合任务的分组；不会把每个系统都做成同屏常驻按钮。 |
| [Nintendo：Ask the Developer Vol. 10，《Pikmin 4》Part 2](https://www.nintendo.com/us/whatsnew/ask-the-developer-vol-10-pikmin-4-part-2/) | 团队重视易玩性，改善镜头和控制支持；保留玩法深度，通过功能帮助减少操作障碍；回溯降低错误的重复劳动。 | 保留水火箭实验深度，默认自动充气。零件可多次安装、占位可替换、拆除可撤销；减少“为了改一片尾翼开四个窗口”的成本。 |
| [Nintendo：Ask the Developer Vol. 16，Switch 2 Part 2](https://www.nintendo.com/us/whatsnew/ask-the-developer-vol-16-nintendo-switch-2-part-2/) | 手柄布局经不同手型反复验证；磁吸连接既要牢固，也要容易拆下，并打磨接合时的触感。 | **类比而非原文 UI 规定**：装配确认应明确、拆除应轻松；用短吸附、轻音效、位置高亮确认成功。左右手切换改变操作布局，不翻转火箭世界。 |
| [Apple HIG：Layout](https://developer.apple.com/design/human-interface-guidelines/layout) / [UIKit：Safe Area](https://developer.apple.com/documentation/uikit/positioning-content-relative-to-the-safe-area) | 内容布局依据窗口与安全区域；不要把重要内容压在系统遮挡区。HIG 网页需 JS，正文检索与官方 UIKit 说明共同核对。 | 画面与暗色遮罩全屏；按钮、文字、模态窗位于实际安全区域。折叠保留区域和分屏使用现有运行时可用窗口机制，不按营销机型硬编码。 |
| [Android Developers：Make apps more accessible](https://developer.android.com/guide/topics/ui/accessibility/views/apps-views) | 建议触控目标至少 48×48 dp；可通过 padding 扩大命中区，视觉图标无需同样巨大。 | 手机常用目标 48–56 逻辑单位；最小继承项目 44 UIKit point 验收并按 Android dp 单独验证。原型 CSS px 仅为逻辑窗口示意，不直接等于设备像素。 |

## 资料到方案之间的界线

- “当前阶段只突出一个主操作”、橙色主按钮、纸张与深绿配色、具体间距和动效时长，均是针对 JRC 的设计决策，不冒充任天堂规范。
- 不增加抽卡、红点轰炸、胜负付费或复杂任务列表。研究和金币围绕改装、试飞、对照实验展开。
- 不改变已实现的飞行模型、比赛计分、核验后端和相册实现。审核的是呈现与流程；实施时接回现有业务。
- 不把气体卡片写成“氦气一定最强”。空气为基准，性能取舍由已有模拟与对照记录体现。
- 不引入额外机型承诺。Duo 名称和像素档位来自项目已有模拟配置，不表示已验证实际硬件规格。

## 本次阅读后的核心判断

现有问题不是缺少更多装饰，而是多个系统各自增加入口，导致缺少一致的层级与操作语言。因此先统一任务结构，再统一组件，最后加入能解释状态的反馈。视觉保持明亮的废品工坊气质：奶油色纸面、深绿墨色、橙色行动按钮、少量金币黄；不用品牌式仿制替代可用性设计。
