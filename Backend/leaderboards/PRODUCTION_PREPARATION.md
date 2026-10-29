# 常驻核验与生产准备 V27

本阶段完成代码和部署准备，在 Unity Editor 内验证。没有 Unity Player / Dedicated Server 构建，没有创建云主机、费用承诺或生产部署。客户端仍连接 development。

## 独立入口

`HeightVerificationHost` 是未来独立服务器场景的入口；只在 `UNITY_SERVER` 自动启动，Editor 不自动启动。它需要显式传入 WorkshopAssets 和冻结的 HeightVerificationWorld。启动配置由外部 `JRC_VERIFIER_CONFIG` 文件提供；模板 `worker-production.example.json` 的 `enabled` 和 `productionApproved` 均为 false。

`HeightVerificationSimulation.Run(job, cancellation)` 接收冻结蓝图、版本和几何快照。每次创建新的本地 PhysX 场景，复用 WorkshopSession 的真实装配位置 / RocketSpec 求值以及 RocketPhysics.SimulateStep，不调用工坊 Start、UI、动画、结算或存档。步长来自规则文件，连续两次重算，量化到 0.1m；两次差值须 ≤0.05m。当前标准材料池只支持单瓶，节点结构或越界输入明确拒绝。

几何快照保存在 `Assets/JunkyardRocketClub/Verification/HeightVerificationWorld.asset`，包含顶点、索引、碰撞形状、接触参数、发射台、重力和层碰撞矩阵，以及湖面物理是否启用。使用纯数据而非正在运行的 Mesh 引用；每次重算生成自己的原生物理对象。校验不匹配时拒绝运行，不修改编辑器的全局物理设置。PC 和手机预览均使用同一份权威快照，不随渲染精度改变排名。

开发环境暂时兼容原 `environmentHash`，便于新旧验证器对照。生产计划使用 `原环境版本:world:几何SHA256`，并启用 `p10-standard-v2` 新榜，不把不同核验约定混入原开发榜。Unity 版本固定为 6000.6.5f1，跨平台 / CPU 与无图形服务器产物的对照仍是后续部署前提。

## 持久恢复

- `HeightVerificationWorker.RunOnce` 处理一条；`RunContinuously` 串行消费，空队列 5 秒轮询，临时故障指数退避，上限 60 秒。
- 本地检查点按项目 / 环境隔离，单个文件锁防止两个实例共同消费；原子替换前 fsync。macOS / Linux 目录 0700、文件 0600；不得放在公开目录。检查点不含服务密钥或令牌。
- `claimed → computed → publishing → finished` 与输入、结果一起持久化。Unity JsonUtility 会将 null 子对象恢复为空对象，因此必须依据已提交阶段判断有无结果，不能依据非 null 判断。
- 重启首先查可信 `status`；已经入榜直接结束；结果未落盘则重算；结果已落盘则复用冻结输入对应的结果补写。失去租约时重新领取同一条任务，不使用其他 worker 的租约。
- 云端租约 180 秒，每 60 秒续期。旧租约不能发布；CAS 保证并发只有一个领取者。`release` 保留 pending 并设重试退避；硬崩溃由租约自然过期恢复。
- 发布前先冻结 canonical score，再向周榜 / 总榜做 keepBest 写入。部分成功或响应丢失可以继续补写同一分数，禁止改分或将已冻结成绩改为拒绝。
- 确定无效的输入 / 模拟会写明确 rejected 回执；基础设施错误保留检查点重试。最多领取五次；没有冻结成绩的毒任务拒绝，已有冻结成绩但多次发布失败的任务标记 blocked，保留成绩并要求后续运维处理，不抹掉已部分写入的记录。
- 新任务按物理 / 材料 / 规则 / 场景版本构造 queue 键。生产只查询匹配版本；development 另有旧 status 队列迁移兼容。索引在新任务入队前建立。

检查点损坏或环境不符时停止处理该检查点，不悄悄丢弃后重新领取另一任务。后续部署时监控需覆盖这类错误和 blocked 任务。暂不自动删除被榜单元数据引用的已核验记录。

## 生产离线清单

```sh
PYTHONDONTWRITEBYTECODE=1 python3 Backend/leaderboards/tools/deploy.py --environment production --output Backend/leaderboards/production.plan.json
```

此命令不读凭据、不访问云端；保存环境 ID、规则、两份脚本 SHA256、索引、访问策略、榜单和未满足的上线前提。

生产 `publicEnabled=false`、`verificationEnabled=false`。即使未来仅执行资源初始化，客户端入口和可信写榜仍然关闭。真正初始化需要显式 `--apply` 和精确的项目 / 环境确认参数；现阶段没有执行。脚本没有开放生产开关的参数，并拒绝覆盖已经开放的生产规则。

初始化会先合并访问策略、保留非本功能的安全规则，再建榜、索引和锁槽，最后写关闭配置并发布接口。缺少快照时不允许初始化生产。

## 后续放行条件

1. 确认服务商、区域、规格与费用上限。
2. 允许生成独立服务器产物；在目标 Linux x86-64 主机验证双重重算、性能、内存及与 Editor 的计分差异。
3. 创建生产运行凭据，区分部署 / 运行权限。UGS 项目角色本身不提供硬性的环境隔离，不能把另一个密钥当成环境安全边界。
4. 部署服务器并补齐健康检查、告警、周榜轮换、备份、密钥轮换及 blocked 任务恢复工具。
5. 在独立验收榜验证真实断网 / 进程终止 / 主机重启 / 跨周恢复，再灰度开放生产；不能将 Editor 模拟故障测试当作这些主机级测试已经通过。

## 验证证据

- `Design/LeaderboardV27/pc.json`、`phone.json`：Unity 直接运行的独立物理、原流程对照和检查点恢复。
- `backend-recovery.json`：执行真实 Cloud Code 源码的本地 CAS / 时间 / 故障注入测试。
- `integration.json`：真实 development 的领取、续租、释放、退避、查询、独立重算、身份隔离和双榜写入。
- `world.json`：冻结几何数量和 SHA256；`production.plan.json` 是离线计划，不是云端部署成功证明。
- `Attempts/` 保留修复过程的失败证据，最终结果以 `acceptance.json` 为准。
