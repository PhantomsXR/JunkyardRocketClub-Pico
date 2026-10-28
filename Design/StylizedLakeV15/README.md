# 风格化湖水与石头交界 · V15

目标：让水色、浪花和岸边读起来更明确，并补上石头与水相接处的泡沫。保持现有平静小湖的波高、落水与浮力逻辑。

## 公开资料

- [Roystan — Toon Water](https://roystan.net/articles/toon-water/)：参考深度配色、噪声阈值、交界泡沫和流动扰动的组织方式。该文章面向旧版 Unity，本项目使用 URP HLSL 实现。
- [Cyanilux — Shoreline Shader Breakdown](https://www.cyanilux.com/tutorials/shoreline-shader-breakdown/)：参考重建世界位置后使用垂直深度的方式，减少视角变化导致的岸线宽度变化；静态岸边信息与深度交界可共同参与泡沫。
- [Unity — Reconstruct world space positions in URP](https://docs.unity3d.com/6000.0/Documentation/Manual/urp/writing-shaders-urp-reconstruct-world-position.html)：核对深度采样、不同图形 API 的裁剪空间约定和逆 VP 矩阵重建。

## 实现与原因

- 原来的泡沫取眼空间深度，接触带很薄，透明度还在边缘衰减。改为世界空间垂直深度；泡沫有独立颜色和强度，接触处保留不透明度。
- 检查发现运行时湖内圆润石头的底面为 Y=0.038，平均水面为 Y=0.032，几何接触不稳定。只对湖内石头调整浸水深度，平均浸入高度为石头高度的 28%；陆地石头不受影响。
- 俯视时，石头上部会挡住下方交界，仅用屏幕深度无法让泡沫沿外侧轮廓可见。为静态石头的水平轮廓生成符号距离场，并与真实深度交界结合。轮廓来自运行时实际网格的凸包；编辑器中不可读网格使用包围盒椭圆近似。
- 采用较亮的青蓝／浅薄荷水色、柔和深浅色带、小块浅色波纹和较克制的反射与高光。交界纹样由无缝流动噪声打散，带缓慢推进的泡沫边缘。
- 静态石头泡沫宽度约 12 cm；距离场为 1024×512 RGBA32、带 mipmap，单张 GPU 数据约 2.7 MiB，片元阶段增加一次采样。运行时根据场景中的圆润石头生成一次，结束时释放。
- 编辑器和运行时共用细分水面生成函数。Scene View 开启需要的深度纹理，平面草地预览使用现有湖盆参数补偿水底深度；运行时仍使用连续谷地。编辑器菜单 `Junkyard Rocket Club / Art / Apply stylized lake` 可重生成材质、无缝纹理、静态岸边场和当前场景预览。
- 落水扰动的 CPU／GPU 波高函数没有改变，水花、阻力、浮力与试飞结算保留。

## Unity 内验证（无构建）

入口：`Junkyard Rocket Club / Validation / Stylized lake - PC (no build)`、`Phone (no build)`。

- 使用真实场景中浸水的石头，分别检查斜视、俯视、低角度和正交相机。
- 临时使用材质副本输出泡沫遮罩，统计石头附近可见的泡沫像素。关闭泡沫强度时，相同区域的泡沫像素必须为零。
- 对比不同时间的遮罩，确认纹样在变化。
- 对深水中心点做阴性检查，确认交界泡沫没有覆盖深水区。
- 检查 shader 支持与编译消息；保留 PC 5,365 顶点、手机 2,425 顶点的水面预算。
- 采用独立临时进度，并保护真实存档的首次帮助与引导标记。完成后恢复相机、材质、时间倍率并退出 Play Mode。

截图：`PC/stone-oblique.png`、`PC/stone-top.png`、`PC/lake-wide.png`，手机目录同名。遮罩 PNG 与 JSON 测试报告也保存在相应目录。此处验证使用 Unity Editor 的 PC 与手机横屏预览。

2026-10-28 最终结果：PC 与手机预览各通过 14 项水面视觉检查，均无运行错误；手机完整试飞／落水闭环回归通过 95 项检查。额外渲染编辑模式中的已保存原始场景，确认石头交界泡沫可见（`editor-preview.png`）。Unity 未构建安装包。
