# 多语言维护（V28）

支持简体中文、繁体中文、英语、日语、韩语、法语、德语、西班牙语、巴西葡萄牙语、意大利语、俄语、印尼语。首次跟随系统；不支持的系统语言回退英语。入口为「帮助与设置 → 界面 → 语言」，切换即时生效并保存在本机 `JRC.InterfaceLanguage`。选择「跟随系统」可恢复自动选择。

## 资源与显示边界

- `JunkyardRocketClub/Assets/JunkyardRocketClub/Resources/Localization/{code}.json`：每种语言 1,433 条主表文案；`Extra/` 每种语言 18 条追加显示文案，含原 8 条场景/在线活动和 V29 的相册/快拆提示。
- `ClubLocale` 只读本地资源，不调用翻译网络服务。不改变全局 `CultureInfo`、部件定义、物理参数、蓝图 ID、存档语言内容或排行榜规则摘要。
- `ClubLocaleView.Set(element, source)` 记录源文案；`ApplyTree` 处理 UXML 与旧控件，切换语言时从原文重译。TMP 世界标签和分享卡片也在显示时翻译。
- 新界面优先使用 `ClubLocale.Get("稳定键或原文模板", args)` 和 `{0}` 格式参数。旧界面拼接了物理读数，因此保留「完整词句 → 格式模板 → 最长源词匹配」适配。后者无法保证所有语言的语序，新增功能应逐步改为完整模板。
- 用户作品名必须用 `ClubLocale.Raw(name)` 保护；它仅用于 UI 拼接，不能写进蓝图或上传为作品名称。输入框内容不翻译。作品名称下拉框添加 `locale-authored`，语言选项添加 `locale-native`，两者的字段标题仍可翻译。
- 常规缺失条目读取英语表作为回退；新增且尚未登记的旧文案仍会显示源文案，需在发布前登记。远端动态活动标题也需要提前补入 `Extra`；游戏不会临时发送它们去翻译。

## 更新流程

1. `python3 Tools/localization/extract.py` 更新源目录及简中表。键为源文案 SHA-256 的前 12 位，排序变化不会错配已有翻译；修改原句会生成新键。
2. 补齐 `drafts/{code}.json` 中新增键。这里是明确授权后生成的机器辅助初稿，不能把内部文案自动发送给第三方。日语历史修订保存在 `ja-reviewed.json`。
3. 在 `finalize.py` 的 `ROWS` 或语言专属覆盖表维护人工术语；不要只改编译后的 JSON，下次生成会覆盖。
4. `python3 Tools/localization/finalize.py` 生成 11 种译文表。未完成或格式参数不一致的报告不能验收。场景/在线显示别名维护在 `world-labels.json`，运行 `compile_world_labels.py` 编译。
5. `python3 Tools/localization/verify.py` 检查键、覆盖、占位符、保留标记和现有云端规则哈希。报告默认输出到 `Design/LocalizationV28/offline-validation.json`，也可用 `--output Design/MediaRepairV29/localization.json` 指定本轮记录，保留历史验收。
6. Unity 菜单 `Junkyard Rocket Club → Localization → Prepare twelve language fonts (no build)` 预热字体；然后分别运行 PC、Phone 验证菜单，检查实际截图。

没有添加 Unity Localization 包。当前界面主要由运行时代码创建，集中显示适配与离线表不要求重写游戏模型。文本校对与后续新功能仍需持续维护。

## 字体与排版

界面和 TMP 各有简中、繁中、日、韩、拉丁/西里尔五组预热图集。全部语言名称都包含在各组字形中，玩家始终能认出自己的语言。主字体使用工程原有 Noto Sans CJK SC；STIX Two Math 为撤销/重做曲线箭头补字。作品名称另有动态 Noto 回退，支持玩家混合书写。字体原文件与 OFL 授权保留在 ThirdParty。

Unity 6.6 Advanced Text Generator 不支持 Static UI 字体。UI 图集采用 **Dynamic + 预热 + 保留源字体**；经典 TMP 图集采用 Static，作品名称回退为 Dynamic。分享导出的 TMP 字体由原导出组件单独管理，避免替换材质后出现描边或透明度问题。

材料卡片明确限制文字宽度，长名称裁切后可在部件详情/桌面悬浮提示阅读。手机保留横屏，较长语言的分类按钮使用单行类别；PC 工具栏给文字预留宽度。设置内容继续滚动，主要操作保持在固定页脚。

## 验证与边界

Unity 6000.6.5f1、macOS Metal、PC 1600×900 和手机横屏预览 1334×750。自动检查使用隔离进度副本和虚拟鼠标/触控，结束后恢复用户进度引用、语言选择、输入设备及预览开关，回到 Edit Mode。

检查覆盖：12 语言切换与持久化、真实下拉菜单选择、设置安全区域、材料文字边界、全部已登记字形、交互原理页、分享卡片/视频叠字、混合语言作品名，以及切换前后的蓝图、物理规格与规则文件一致性。分享图使用工坊相机和合成成绩验证字体，不代表实际飞行成绩或新导出设计。未进行 Player/服务器构建，也没有进行 iPhone/Android 真机测试。

**译文状态：机器辅助初稿 + 常用 UI/科学术语校订。** 完整资源覆盖不等于母语质量验收；上线前仍需母语审校，尤其是研究说明、实验观察和旧拼接句的语序。本轮不宣称完成专业商业本地化或配音。

参考：[Unity UI 本地化](https://docs.unity3d.com/cn/6000.0/Manual/best-practice-guides/ui-toolkit-for-advanced-unity-developers/localization.html)、[字体回退](https://docs.unity3d.com/kr/6000.0/Manual/UIE-fallback-font.html)、[Unity 6.6 ATG 字体迁移](https://docs.unity.com/en-us/engine/6000.6/manual/uitoolkits/uielements/uie-work-with-text/migrate-static-font-assets)、[STIX Two Math 源码与授权](https://github.com/google/fonts/tree/main/ofl/stixtwomath)。
