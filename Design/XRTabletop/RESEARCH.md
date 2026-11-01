# Meta XR 公开资料与设计依据

查阅日期为 2026 年 11 月 1 日。来源均为 Meta 官方开发者文档或官方示例仓库。文档中的产品尺寸与测试阈值属于本作提案，不能视为 Meta 的规定。

| 来源与页面标示日期 | 可直接支持的内容 | 对本作的推导 |
| --- | --- | --- |
| [Key considerations](https://developers.meta.com/vr/design/mr-design-guideline/) · 2025 年 10 月 7 日 | 实际空间作为设计起点；空间固定内容、适应坐站与不同环境，减少头部固定内容 | 用稳定试验桌组织核心循环，给手动放桌和小空间路径 |
| [Choosing an interaction model](https://developers.meta.com/vr/design/hands-choosing-an-interaction-model/) · 2026 年 9 月 29 日 | 从少量主要动作开始；直接与间接输入同时存在时需处理优先级 | 抓取和选择为核心；同手近触与射线互斥，完整单手替代路径 |
| [Hands UI best practices](https://developers.meta.com/vr/design/hands-ui-best-practices/) · 2026 年 9 月 24 日 | 近触约 42 至 46 厘米、间接约 0.8 至 3 米；目标约 2.5° 至 3°，相邻间隔至少 12 毫米；不把复杂菜单绑定移动手腕；稳定布局与视听反馈 | 夹具和控制座近身，复杂阅读板远距；独立碰撞区；选项生成后锁定空间 |
| [Limitations and Mitigations](https://developers.meta.com/vr/design/hands-limitations-mitigations/) · 2026 年 9 月 14 日 | 追踪体积、手部遮挡和环境会影响检测；减少双手遮挡、支持单手 | 不要求双手交叉绕瓶；丢追踪不等同松手提交 |
| [Typography](https://developers.meta.com/vr/design/styles_typography/) · 2026 年 4 月 19 日 | 字体、层级和真实设备检查影响空间可读性，现实背景会改变文字效果 | 读数有稳定底座，按距离和实际字面测试 CJK，提供大字 |
| [Avatars design](https://developers.meta.com/vr/design/bp-avatars/) · 2026 年 2 月 26 日 | 比例、设备动作与身体表示应可信，注意身体与真实姿势冲突 | 远端先用头、手和半身；同室不重复覆盖真人；不伪造眼动 |
| [Meta Avatars SDK](https://developers.meta.com/vr/downloads/package/meta-avatars-sdk/) · 2025 年 9 月 11 日 | 40.0.1 是最终版本，进入 End-of-Feature；既有服务仍运营，应用仍可构建和提交 | 自有轻量 avatar 为首版，Meta 形象接入为可替换选项 |
| [Colocated Experiences MR Motif](https://developers.meta.com/vr/blog/colocated-experiences-mr-motif-mixed-reality-multi-user-spatial-anchors/) · 2025 年 5 月 14 日 | 同室发现、共享锚点和空间共享承担不同能力，并有权限、联网及测试条件 | 锚点不是网络替代品；同室对齐、漂移与权限失败单列验收 |
| [Unity MRMotifs 官方仓库](https://github.com/oculus-samples/Unity-MRMotifs/tree/main) | 提供包括同室与空间共享的示例项目 | 实现阶段用于最小兼容性试验，不直接整体搬入现有工程 |

资料没有规定水火箭必须 tabletop，也没有提供本作的桌径、缩尺、头像样式或社交玩法。推荐方案来自本作的三个目标：手边装配、清楚比较垂直高度、多人共同观察。设计文档中的具体选择须通过原型验证。

当前代码事实核实范围：Unity 包依赖；六种现有多人模式及参数限制；独立物理模拟与轨迹编码；房间准备和统一时间观看；屏幕追随相机的设备分支。没有把既有设计文档当作本次方案依据。
