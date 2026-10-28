# 移动火箭接触泡沫 · V16

问题：V15 为静态石头烘焙了轮廓场，火箭瓶身的透明 PET 材质使用 ZWrite Off，未提供稳定的动态交界。因此入水时有水花与扩散涟漪，水面却缺少贴着瓶身的轮廓泡沫。

## 实现

- 根据实际火箭部件的网格和当帧变换生成局部浸水遮罩，包含瓶身、头锥、尾翼、喷嘴、连接结构和分离部件。
- 捕获时按湖面波高裁剪，只绘制水面以下部分。裁剪与湖水顶点、CPU 浮力使用同一组波浪参数；GPU 波形函数共用 `ClubLakeWaves.hlsl`。
- 遮罩经过水平／垂直柔化，生成仅位于轮廓外侧的接触带，再与湖水已有噪声和泡沫色融合。瓶身透明材质的深度状态没有改变，瓶子内部不会被接触带填白。
- 轮廓随位置、旋转和浸水变化；部件离水、完全沉入水下或离开湖区后清除。并联、分离部件按实际网格一起参与。
- 使用三张局部 256×256、无深度缓冲、无 mip 的 RGBA32 贴图，共约 0.75 MiB GPU 存储。仅有接触部件时执行绘制，无游戏运行时 CPU 像素回读。
- 捕获材质以 Resources 资源引用保留 shader，避免仅靠 Shader.Find 导致打包剔除。

## 参考

- [Unity — ZWrite](https://docs.unity.com/en-us/engine/6000.3/manual/materials-and-shaders/shaders/writing-custom/shader-writing/sl/writing-shader-render-state-commands/set-zwrite)：透明材质通常关闭深度写入，因此普通场景深度交界不足以覆盖透明瓶身。
- [Unity — CommandBuffer.DrawMesh](https://docs.unity.cn/6000.2/Documentation/ScriptReference/Rendering.CommandBuffer.DrawMesh.html)：使用独立材质绘制实际网格到接触遮罩。
- 全屏过滤使用 URP Core 的全屏三角形方法，保持渲染纹理的 UV 约定；不创建额外场景相机。

## Unity 内验证（无构建）

菜单：`Junkyard Rocket Club / Validation / Moving water foam - PC (no build)` 与 `Phone (no build)`。

使用真实透明 PET 瓶和装配部件，在隔离存档中检查：

- 横躺、俯视、倾斜、竖直、双轴平移与三瓶并联。
- 对局部浸水遮罩、外轮廓带及最终湖水上的动态泡沫分别计数。
- 遮罩内部没有被外侧泡沫填白。
- 离水、完全没入水下、移出湖区的阴性检查，确认无残留。
- shader 编译与材质资源可用性，以及固定的局部贴图预算。

结果、遮罩和实际画面见 `PC/`、`Phone/`。这些是 Unity Editor 的 PC 与手机横屏预览；未构建安装包。

2026-10-28 最终结果：PC 与手机预览各通过 50 项动态接触检查，运行错误列表为空。手机实际发射／落水／重试闭环回归通过 95 项检查。未构建。
