# 在线高度榜（development）

PC / iOS / Android 共用 Unity Gaming Services 项目与玩家身份。当前提交只启用 development，production 没有部署榜单或核验服务。没有构建 Unity Player 或独立服务器。

## 云端资源

- 项目：`8cce2e85-f8f6-46b1-93e1-c7678efd2e35`
- development：`0ee7403f-c8a5-4fd7-8d68-c8fd76078c76`
- production（保留、未发布）：`5230607f-f508-4795-9975-6d413d37cfb4`
- `HeightRankings`：匿名身份认证后的挑战读取、锁定设计、提交、回执、榜单查询。
- `HeightVerification`：仅可信服务账号可调用；领取租约、重复模拟后的发布与拒绝。
- Cloud Save：公开只读规则 `jrc_height_rules`，私有发射记录 `jrc_<sha256(playerId:flightId)>`，私有队列索引 `status`。
- Leaderboards：`jrc-height-p10-v1-YYYYMMDD` 每周独立榜；`jrc-height-p10-v1-all` 固定规则长期榜。保留旧周榜，晚到的核验不会串到新周。每周核验同时更新长期榜。

## 完整流程

1. 工坊安装材料并准备水量与气压。挑战存档和原来的自由工坊存档隔离。
2. 上架后将冻结蓝图、发射编号、挑战编号发送给 Cloud Code。服务器派生玩家 ID、校验标准材料池与预算，固定输入 JSON 和 SHA-256，以及物理 / 目录 / 规则 / 环境版本；15 分钟内提交有效。
3. 客户端实际结束飞行后只发送发射编号，不发送用于排名的高度。
4. Cloud Code 将记录原子地变为 pending；重复请求复用同一发射记录。
5. 可信验证器领取 3 分钟租约，在独立 PhysX 场景中通过显式装配入口和共享 RocketPhysics 力学步骤重算两次。每 60 秒续租；冻结场景只含碰撞与湖面物理数据，不加载工坊 UI，不修改玩家存档。必须完成、差值 ≤ 0.05m、0.1m 量化相同。
6. 核验服务冻结 canonical score，以 keepBest 写榜，再变为 verified。跨服务写入失败可重复发布同一分数。超过重试上限拒绝。
7. 客户端按玩家和环境保存最近 20 个待确认发射编号，断线后使用相同编号补传；过期提交明确拒绝，不制造成绩。客户端查询回执更新 UI；前十名和附近名次均读取真实数据。并列取相同分数第一次出现的序号，未使用虚构时间加分。

## 标准挑战 v1

- 单瓶；330 / 500ml 瓶、纸杯头、小 / 大纸板尾翼、细 / 标准喷嘴、普通胶带。
- 水、空气 / 氮气，最高 48 格气压，60 结构预算。
- 物理版本 10，固定步长 1/72s，Unity 6000.6.5f1。
- 该榜的材料、物理版本发生变化时必须新建规则版本和榜 ID，不能混排。

## 开发操作（无构建）

1. 正常打开 HeightWorkshop 场景，在 Play Mode 里测试 UI。
2. Unity 菜单 `Junkyard Rocket Club > Online Rankings > Validate real cloud pipeline (no build)`：用独立测试身份验证真实云端及两次物理重算，最终恢复原账号。
3. `Verify next development run (no build)`：在空闲自由工坊中领取并核验下一条任务。该命令只处理 development；现已使用独立场景。为方便观察，仍在空闲工坊执行。检查点存于 `.local/leaderboard/worker-development/checkpoint.json`，重启后先查询回执，再重算或补写。
4. `Check development connection (no build)`：真实登录和挑战读取诊断。
5. 部署脚本默认只输出离线计划，不访问网络或读取密钥。`python3 Backend/leaderboards/tools/deploy.py --environment development --apply` 明确更新 development。生产准备参见 [PRODUCTION_PREPARATION.md](PRODUCTION_PREPARATION.md)。正式周榜切换需要后续独立的配置轮换任务；不要使用初始化部署覆盖已开放的生产配置。
6. `Real UI flow - PC / Phone (no build)`：逐项检查真实鼠标 / 触控、账号入口、进入挑战、锁定、自动提交、核验入榜及原存档恢复。界面状态回归使用 Validation 下的 Ranking UI 检查。
7. Unity 菜单 `Validate independent verifier - PC / Phone (no build)`：验证新旧计分一致、两种气体、场景与存档隔离、持久检查点、续传及取消。证据保存在 `Design/LeaderboardV27/`。
8. 纯函数检查：`node Backend/leaderboards/tests/gateway.test.cjs`。

专用服务账号密钥位于本机受限文件，默认外层工作区的 `.local/leaderboard/service-account.json`（目录 0700、文件 0600，已被 Git 忽略且不在 Unity 项目内），可通过 `JRC_UGS_CREDENTIAL_FILE` 指向外部凭据文件（0600）。迁移工作区时由项目拥有者单独迁移凭据，或通过环境变量指定受限文件路径。密钥不能放入 Assets、Resources、构建、Git、截图或日志。

## 发布边界

当前已完成实际云端 development 闭环，以及 Editor / UNITY_SERVER 共用的独立核验入口、常驻消费循环和恢复机制。服务端程序尚未构建或部署，production 仍未部署，离线计划保持关闭。公开客户端没有可信核验权限。正式上线前仍需：独立权威 Unity 服务器产物与部署、跨平台 / CPU / Unity 版本误差验证、持续队列消费和监控、周榜轮换、容量和成本测量、限流与凭据轮换、生产环境单独部署和验收。服务账号当前只有本项目的 Cloud Code、Cloud Save、Leaderboards 与访问策略权限，平台不支持按环境授予这些项目角色，因此密钥仍必须由可信运维端保管。

Code Linking 已在本项目启用。通过“俱乐部 → 账号”在新设备生成关联码，在原设备检查设备和关联码后确认，即可共用同一排行榜身份；取消关联会恢复原来的本机身份。只有明确完成关联才切换身份，原匿名成绩不做自动合并。全量生涯 / 库存跨设备存档不属于此阶段，仍分别保存在各设备。卸载 / 丢失匿名凭据后不能保证恢复。

## 资料

- [UGS 访问控制与服务器权威](https://docs.unity.com/en-us/cloud-code/3.0.0/server-access-control)
- [Cloud Save Game Data](https://docs.unity.com/en-us/cloud-save/concepts/game-data)
- [Cloud Code Admin API](https://docs.unity.com/en-us/oas-cloud-code-admin/1.0.0)
- [Cloud Save Data Admin API](https://docs.unity.com/en-us/oas-cloud-save-data-admin/1.0.0)
- [Leaderboards Admin API](https://docs.unity.com/en-us/oas-leaderboards-admin/1.0.0)
- [Code-Link 账号关联](https://docs.unity.com/en-us/authentication/platform-signin/code-link)

- [独立 PhysicsScene 固定步长重算](https://docs.unity.com/en-us/engine/6000.0/script-reference/unityengine/physicsscene/simulate)
- [Cloud Save 乐观锁](https://docs.unity.com/en-us/cloud-save/concepts/write-locks)
