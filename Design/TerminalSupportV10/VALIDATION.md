# 电脑底座承托修复

2026-10-28，Unity 6000.6.5f1，HeightWorkshop 场景 Play Mode 验证；未构建。

原电脑的脚垫位于桌面后沿之外，底面 y=0.9986，而主桌面上沿约 y=0.94。补充与桌沿相接的木托板、承垫横条、后横梁和两条金属斜撑；电脑后移 0.10 m，避开前方工具。打气筒桥板缩短后缘，避免与托板相交。保持正面工作台、火箭和 UI 的可见性。

修复保存在 Workbench 和 WorkshopDashboard Prefab，并同步到 WorkshopLakesideAuthoring 的场景制作入口；菜单 `Junkyard Rocket Club / Environment / Repair terminal desk support` 可以重新应用。

- 两个脚垫的八个包围盒角逐点向下射线检查：全部接触 Terminal shelf，测得高度间隙为 0。
- 托板与桌面工具、打气筒、相邻小桌的包围盒没有重叠。
- 正面、侧面和背面人工视觉检查完成。
- [具体检查结果](validation.txt)
- [正面画面](workshop-front.png)
- [侧面画面](support-side.png)
- [背面与斜撑](support-rear.png)
