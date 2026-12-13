# Guardian R3 — Bound Runner and Independent ACK Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 已认证的应用绑定不因控制 ACK 卡住而错过定时关闭；一次请求、证据和资源清理分别判定。

**Architecture:** 守护端本地签发绑定，R2 注册所有异步操作，唯一状态所有者串行处理有编号的完成事件。控制 ACK、应用 ACK、绝对时间唤醒互不占用关闭工作槽。仅当前会话实施，延续既有审阅修复轮次。

**Tech Stack:** Windows PowerShell、.NET 10、C#、xUnit、可控单调时钟与内存假资源。

**Spec:** [批准设计 §§2–5,7](../specs/2026-12-03-guardian-batch-c-contract-revision-design.md) · [母清单 R3](2026-12-03-guardian-batch-c-revision-checklist.md#r3--bound-runner-independent-ack-and-send-evidence) · [R1–R2 交接](../../roadmap/2026-12-03-guardian-batch-c-repair.md)

## Global Constraints

- 本文待确认，非执行许可。基线 152615cc，历史 Guardian 234/234、全套 643/643，不是本轮结果。仅后续单独批准 R3 源码与模拟测试；R4–R6、原生接入、App/helper 还原构建运行、实机、安装、安全设置和新线协议均排除。
- 保留全部既有检查：固定 SyntheticOnly 清单、源码/产物/启动器哈希、路径与祖先不可重解析、普通令牌/SID/会话、零目标预检、精确命令含尾空格、原始句柄与权限、连接实例、密钥分离、认证方向/序列/挑战。不可用同值对象替代本地所有者，不记录密钥、帧或句柄。
- READY 独立预算 ≤10000ms；唯一 T0 至 BOUND ≤10000ms，排他上界 10001。第 290000ms 到期争取一次；请求物理完成、应用接受与原窗口调用均须 <300000ms；退出、证据与最终裁定均须 <360000ms。到界优先，无宽限、强杀、重发、补读、重启或重置 T0。
- 双控制 ACK 前禁止提示。每步 ≤60000ms，最后提示 ≤210000ms，WaitNext ≤2000ms。R3 不发送手机提示或键鼠输入，不代替 R5 的输入撤销。只有应用能正常关闭自己的原窗口；守护端不得签发退出或最终验收证明。

## Review Focus

1. 同元数据不同本地所有者或密钥副本混入 → 任何副作用前拒绝（A）。
2. ACK 永不返回、计时器已消费 → 不阻塞、不空转、不重复申请（B）。
3. 队列中的旧完成与边界同到 → 先重读时间，不能借旧时间发请求（B/C）。
4. 写入已发生但回执失败或应用先确认 → 不抹去事实、不虚报成功（C/D）。
5. 公开任务结束而回调仍占用密钥 → 限时返回，清理后也不升级结果（E）。

---

## 文件和执行门槛

以下路径相对 `clients/windows/`。共享目录 S=`CloseGuardian.Shared/`，适配 W=`CloseGuardian.Windows/`，测试 T=`Talenro.Demo.Tests/`，宿主 H=`Talenro.CloseGuardian/`。仅新建 S/GuardianRunnerBinding.cs 和 T/GuardianRunnerFixture.cs；前者显式链接到 T/Talenro.Demo.Tests.csproj、H/Talenro.CloseGuardian.csproj，后者仅测试。其他文件见各项。不得把 InvocationScope、协调端签发器或清单加载器链接到 helper。

- [ ] 正式批准后读 AGENTS、设计、母清单、原审阅和交接；核对分支、变更归属、普通令牌、无遗留测试会话、仅 Core 项目引用、Program.Main 仍返回 2。依赖缺失或会话未退出即停，只读核对，不自动重跑。
- [ ] 从仓库根目录串行执行以下命令。M 先做一次新基线。F(X) 将下例类名换为指定类；G 过滤 `FullyQualifiedName~Guardian`，M 无过滤。只运行托管假资源；原隔离测试允许属性求值和 Validate*，不得执行 App/helper Build 或 Restore。

```powershell
dotnet test ./clients/windows/Talenro.Demo.Tests/Talenro.Demo.Tests.csproj --no-restore --filter FullyQualifiedName~GuardianEffectRunnerTests
dotnet test ./clients/windows/Talenro.Demo.Tests/Talenro.Demo.Tests.csproj --no-restore --filter FullyQualifiedName~Guardian
dotnet test ./clients/windows/Talenro.Demo.Tests/Talenro.Demo.Tests.csproj --no-restore
```

每次记录实际发现/通过/失败/跳过、退出码、会话结束与断言。RED 必须是指定断言或预期缺契约，锁文件/环境失败不算；GREEN 必须有匹配用例、零失败/意外跳过、退出码 0。只用完成屏障、finally 释放、测试专用 5 秒失败保护，不 sleep、不扩大运行或测试超时。每步提交前核对明确文件和暂存差异；后续任务不得依赖未提交夹具。

### A — 守护端本地绑定与注册入口

文件：S/GuardianRunnerBinding.cs、GuardianSessionBinding.cs、GuardianHandshake.cs、GuardianEffectRunner.cs、GuardianOperations.cs，两个项目链接、T/GuardianRunnerFixture.cs、GuardianEffectRunnerTests.cs、GuardianOutboundPreparationTests.cs。

- [ ] 编写 `ForeignRunnerOwnerRejected`：使用两套真实认证的假会话，逐一替换控制、握手、App 密钥所有者、原进程租约、管道、时钟来源、注册表；即使值相同也断言 `Assert.Equal(0, effects)`。无绑定、已撤销、重复进入、旧裸参数同样拒绝；同源正例可进入一次。
- [ ] F(GuardianEffectRunnerTests) 与 F(GuardianOutboundPreparationTests) 分别确认 RED。
- [ ] 新增内部 `GuardianRunnerBinding`，由守护端可信装配在认证 ASSIGN、原句柄接管、ACK2 成功后一次签发；`GuardianControlSession.AttachGuardianBinding(GuardianSessionBinding value) -> bool` 仅 Guardian、stage 3、adopted、未 armed 且完整 assignedPolicy/身份一致。不得放宽现有协调端 stage 1 的 AttachBinding。固定本地资源引用和分离密钥所有者，内部创建唯一握手及由 T0/频率构造的 GuardianClock 和同源 OperationRegistry；不得从外部传入任意成功标志或裸 App key 代替所有权。跨进程只比较认证线数据和各自留存事实。
- [ ] 将 GuardianRunnerPorts 改为受控创建的不可变端口集，入口 `GuardianEffectRunner(GuardianRunnerPorts ports)` 只接受上述绑定及登记的依赖。身份三阶段使用不同一次性 IRegisteredPeerIdentity，传输和回执使用 IRegisteredFrameTransport/IRegisteredReceiptSink；控制读、父进程观察、控制 ACK 发送改为接受 OperationContext、返回 Task<AdapterResult<byte[]/AdapterValue<bool>/SendReceipt>> 的三个独立委托（分别对应三种载荷）。适配器不得从裸 Task/Settlement 推断退休。同步迁移旧测试夹具并保留原断言，不留旧入口绕过。
- [ ] 重跑两类 F 至 GREEN，提交 A 文件。若无法证明本地签发来源或需要增加权限、线字段，停止并报告，不造假绑定。

### B — 控制 ACK 与绝对计时解耦

文件：S/GuardianEffectRunner.cs、GuardianState.cs、GuardianHandshake.cs、GuardianOperations.cs，T/GuardianRunnerFixture.cs、GuardianEffectRunnerTests.cs、GuardianStateTests.cs。

- [ ] `BoundAckCannotBlockTick`：真实握手后分别挂起、抛错、丢失 ACK3，另挂起控制读；每次等待所有者处理屏障。289999 时 `Assert.Equal(0, claims)`，290000 有效前提下 `Assert.Equal(1, claims)`、`Assert.InRange(sends,0,1)`，协调端未收到双 ACK 时提示数 0。记录每个绝对期限订阅次数，已消费等待不得重复订阅；BOUND 落盘 10000 可接受，10001/失败/未决不得发送。
- [ ] `ConcurrentTriggersClaimOnce`：认证 Early、父进程丢失、定时同时及交换先后；断言只消费一次、回执原因等于解码原因。注入重复/未知编号、旧代完成、时钟倒退、频率变化、队列溢出、取消与 300000/360000 同批完成，断言无新增请求。F(GuardianEffectRunnerTests)、F(GuardianStateTests) 确认 RED。
- [ ] 保留 `RunAsync(CancellationToken) -> Task<AdapterStatus>`；用 R2 Register/Submit 登记全部工作、等待和回调；按本地注册表、操作 Id、阶段和代次验证完成。每次唤醒和每个效果前重新取时；先处理取消/失效/硬期限，再串行取首个有效触发并锁定原因。时间等待使用绝对 10001、290000、300000、360000，已消费即移除，先登记下一等待，不阻塞单项任务。状态机只有一个写入者；重复触发不重发。
- [ ] 应用认证 BOUND 立即 armed，BOUND 写入仍用 10001，不再由 armed 选择 300000。落盘后 ACK3 独立登记，失败只关闭控制通道及提示资格，不撤销有效应用绑定；不得把坏身份或缺失必要回执归为单纯 ACK 丢失。控制失败不得提前擦除仍在使用的帧。两类 F GREEN 后提交 B。

### C — 发送前复核与真实时间

文件：S/GuardianEffectRunner.cs、GuardianState.cs、GuardianOperations.cs，W/LocalPipe.cs、PeerIdentity.cs、GuardianReceipts.cs，T/GuardianEffectRunnerTests.cs、GuardianTransportTests.cs、GuardianPeerIdentityTests.cs、GuardianReceiptTests.cs。

- [ ] `IdentityDriftBeforeClaimOrWrite` 在申请及实际写入前分别改变 PID、原生成时间、CIM PID/时间、路径、尾空格、会话、令牌、实例或存活状态，`Assert.Equal(0, writes)`；不变正例一次。CLAIM 卡到 300000 或盖章 299999 但处理时 300000 也零写入。
- [ ] `PhysicalWriteIsNotIntent`：完整 299999、恰好 300000、部分、异常、迟到、回执失败；断言一次尝试，只有确证完整且及时的物理写入可记及时，缺落盘不能成功。F(GuardianEffectRunnerTests)、F(GuardianTransportTests) 先 RED。
- [ ] 初验、申请、CLAIM 落盘后紧邻实际发送的复核均核对同一连接及原租约、原始身份和精确策略；最后复核到写入之间无阻塞持久化。写前再验时间和撤权，先消耗一次性发送权。沿用 `SendRegisteredAsync(PipeLease,ReadOnlyMemory<byte>,long,OperationContext)`；以实际 WriteAsync 开始/完成及字节数形成 SendReceipt，必要时单独保存只读物理事实，迟到不能恢复效果权限。SEND_STARTED、SEND_COMPLETE 按真实事件顺序写，ReceiptStamp 单记持久化时刻；不把预写意图当实际开始，不伪造失败时间。R4 才做跨生产者证明。
- [ ] 前述 F 和 F(GuardianPeerIdentityTests)、F(GuardianReceiptTests) GREEN，提交 C。

### D — 应用 ACK 仅用于终态记账

文件：S/GuardianHandshake.cs、GuardianEffectRunner.cs，T/GuardianHandshakeTests.cs、GuardianOutboundPreparationTests.cs、GuardianEffectRunnerTests.cs。

- [ ] `ApplicationAckIsNotControlAck`：有效 v1 App→Guardian ACK seq4；替换成控制 ACK3、错方向/域/序列/身份/策略/挑战/密钥、重放、丢失、迟到及部分发送后伪成功。断言 `Assert.Equal(1, readsAfterClose)`（完整请求路径）、无重读重发、`Assert.False(runner.Finalized)`；有效 ACK 不能补足发送或退出证据。F(GuardianEffectRunnerTests) 先 RED。
- [ ] 同一已绑定应用管道在唯一请求后登记一次读取，与发送证据写入独立；`GuardianHandshake.ValidateApplicationAck(BoundSession session, ReadOnlyMemory<byte> frame, long nowMs) -> bool` 只接受本次签发的会话、现有 v1 认证和 NextReceive=4，关闭请求 NextSend=3。允许接收事实先于发送完成观察，不能据此提前成功。300000 后仅可收集证据；丢失至取消或 360000 返回 Unknown，不把 ACK 当应用调用或原进程退出。
- [ ] F(GuardianHandshakeTests)、F(GuardianOutboundPreparationTests)、F(GuardianEffectRunnerTests) GREEN，提交 D。

### E — 限时返回与最终写入

文件：S/GuardianOperations.cs、GuardianEffectRunner.cs，H/GuardianHost.cs，T/GuardianOperationTests.cs、GuardianEffectRunnerTests.cs、GuardianHostTests.cs。

- [ ] `FinalWriterRetiresBeforeReturn` 和 `CapQuarantinesLiveUsers`：阻塞取消回调、ACK、等待或最后写入；初始 `Assert.False(runner.ResourcesSettled.IsCompleted)`；正常顺序为效果退休→FINAL 落盘→最终写入者退休→释放一次→返回。360000 未清理时 Unknown/Failed 且未提前释放；稍后释放也不得改变结果。宿主空依赖、第二次运行拒绝。三类 F 先 RED。
- [ ] R2 现有 FreezeEffects 只冻结登记，RetireAsync 会封闭全部；补 `FreezeAndRetireEffectsAsync() -> Task<RetirementSummary>` 只取消并汇合效果组，保留证据组、最终写入与总限时唤醒。截止观察不得等待自身退休；最终写入后封闭证据组，独立观察剩余清理与绝对上限，禁止循环等待。资源从获取起为 pending，撤权立即生效；未证明退休的资源隔离，超限只允许清理。宿主仍单次委托，无启动器，Program.Main 仍返回 2。
- [ ] 三类 F、G、M 依次 GREEN；检查无新增启动路径、密钥输出、App 接线、协调端证明签发或原生权限。记录实际覆盖、限制和未决项，更新执行记录、current-status 与 repository-recovery；只提交明确的 E 文件和文档，普通推送原开发分支并核对远端 SHA。不得合并 main 或宣称批次 C/实机验收通过。
