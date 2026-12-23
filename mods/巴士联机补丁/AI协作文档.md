# 巴士联机补丁 · AI 协作

## 一、当前唯一生效基线

- [最高优先级框架归属](../../AGENTS.md)适用。本目录由框架负责人维护。官方 4.0.1 资源 347、代码 369，独立 `cupofchino.BusCoop`，工坊 [3861862701](https://steamcommunity.com/sharedfiles/filedetails/?id=3861862701)「巴士底层模组联机补丁」。后续更新使用同一条目。0.5.0 使用协议 5，已接普通战斗中的多行动槽、手牌、共享目标、基础分段攻击、协攻、自定义心、领域效果、媒体与目标箭头。角色专属机制与单机仍有差异。文字剧本的完整接待战与剧情演出只保留在单机，不列入联机计划。
- 优先核对当前热更目录的 Project.Data.Runtime 与 Project.Scripts.Runtime、实际 Player.log、[框架工坊手册](../巴士战斗框架/IL2CPP/Workshop/README.md)、各模组源码和本目录测试。模拟结果不证明两台游戏互通。
- 只用官方 ModContext 网络、ModHooks 和世界生命周期。无单机框架二进制依赖，不进入七项 Catalog，不解除原有单机限制。普通补丁更新只重建本包。若其他模组改变配置格式或作用时机，单独复核适配器和协议版本。

## 二、目录与入口地图

| 入口 | 职责 |
| --- | --- |
| [mod.json](mod.json)、[Entry.cs](src/Entry.cs) | 官方上下文、进出世界、网络通道、角色控制校验、回收 |
| [Protocol.cs](src/Protocol.cs) | 有界消息、规则校验、排序、摘要和临时槽号 |
| [Session.cs](src/Session.cs) | 房主与玩家状态、重试、回执、超时、私有信息 |
| [Room.cs](src/Room.cs) | 每场独立的 Sync API 与换轮、断线处理 |
| [Profiles.cs](src/Profiles.cs) | 心与领域的只读数值适配，查 [HeartStore](../自定义心/src/HeartStore.cs) 和 [DomainStore](../自定义播放战斗背景和BGM/src/DomainStore.cs) |
| [BattleHooks.cs](src/Live/BattleHooks.cs)、[Combat.cs](src/Live/Combat.cs) | 房主登记回调，按战斗实例串行处理技艺、领域、费用及轮次 |
| [Hearts.cs](src/Live/Hearts.cs)、[Contributions.cs](src/Live/Contributions.cs) | 心实例配置、副本说明、按来源和真实增量回收。规则对照 [心](../自定义心/src/HeartBuffBuilder.cs)、[领域](../自定义播放战斗背景和BGM/src/DomainEffects.cs) |
| [PartyCards.cs](src/PartyCards.cs)、[Party.cs](src/Live/Party.cs) | 模组开关、牌池、角色身份、控制权和目标。对照 [里恩指令](../里恩/src/RienTurns.cs)、[师徒牌组](../boss战%20瓦伦希娜/src/PartnerAttackHand.cs) |
| [PartyMenu.cs](src/Live/PartyMenu.cs)、[Strikes.cs](src/Live/Strikes.cs) | 本人三张牌、标记与选中槽，房主核对行动、闪避、伤害和协攻。构建时仅从里恩编入纯计算的 [Rules.cs](../里恩/src/Rules.cs) |
| [SlotView.cs](src/SlotView.cs)、[Slots.cs](src/Live/Slots.cs) | 槽位和指向快照、房主保存与重建、执行顺序和去重。对照 [单机主流程](../多行动槽/src/CurrentFlow.cs)、[速度阈值](../多行动槽/src/SlotConstants.cs) |
| [SlotHooks.cs](src/Live/SlotHooks.cs)、[SlotInput.cs](src/Live/SlotInput.cs)、[SlotOverlay.cs](src/Live/SlotOverlay.cs) | 官方选招、准备与撤销入口，当前操作者的确认、撤回和进度条 |
| [MediaSync.cs](src/MediaSync.cs)、[Presentation.cs](src/Live/Presentation.cs) | 领域归属、房间时钟、素材摘要、挂载行动与切场 |
| [Playback.cs](src/Live/Playback.cs) | 本机图片、视频与音乐播放，原曲静音和恢复 |
| [Arrows.cs](src/Live/Arrows.cs)、[ArrowRules.cs](src/ArrowRules.cs) | 选行动阶段的可见性和对抗。只编入可视化模组的 ArrowSpec 与 ArrowGraphic 源码 |
| [房间模拟](tests/Scenarios.cs)、[玩法模拟](tests/CombatTests.cs)、[同队与手牌模拟](tests/PartyTests.cs)、[多槽模拟](tests/SlotTests.cs)、[素材与调度](tests/MediaTests.cs)、[播放测试](tests/Playback/PlaybackTests.cs)、[官方入口](tests/CheckLoader.ps1) | 串行验收。房间测试用真实调度与替身输出，播放测试用真实控制逻辑与模拟设备 |

## 三、构建与验收

1. 在仓库根目录执行 `pwsh -NoProfile -File "./mods/巴士联机补丁/verify.ps1"`。默认新建 `本地包/BusCoop-0.5.0`，已有候选时另编对照并核对两个文件，防止验错包。源码改动后用 `-Package` 指定新的输出目录。独立编译用 [build.ps1](build.ps1) 的 `-Output`。
2. 运行件只取已验候选中的 BusCoop.dll、mod.json。发布时另建编号目录，补带该条目的 Uploader，检查 FileId、中文标题和文案。封面单独提交。回读中英文和公开状态，并用未登录浏览器核实页面。测试用替身和虚构配置只在 tests 目录。候选不带玩家数据、脚本、SDK 和临时文件。不要将仓库根目录或模组源目录直接当工坊内容。
3. 首次双机应先核对 [日志](README.md) 的配置通道和规则摘要。覆盖同名异心、同号异效、缺配置、玩家掉线重连、战斗重开、返回单机。先对比双方心属性、首次维持费、激活技艺、摘心、轮次和换领域时剩余层数。再测房主未参战、同名异文件、改名同文件、缺图或缺曲、视频声轨、队友撤回、对抗和范围箭头。关注视频层级、设备解码、首次出声与重连时间差。未启用、配置冲突或同步未完成时不能阻塞原版战斗。
4. 角色验收用三端模拟和真实官方入口登记，覆盖每类三个角色、同名牌、清标、协攻次数、断线、旧任务与离场。首次实机先确认首轮选招是否晚到，测取消改选同名牌、房主未参战、伙伴换控制者与协攻期间原行动能否还原。官方回调可登记不代表实机每条路径都命中。

5. 多槽先用单独开启「速战速决」的两人普通战测 99、100、299、300 速度和沉睡特质。再加伙伴与角色包，核对三槽混合攻击和法术、同名手牌、提前结束、快速撤准备、目标死亡、换波、重连和房主未参战。两侧录屏核对按钮、已选箭头和最后一槽。模拟替代 Unity 绘制与实际网络，不能代替这步。

## 四、关键避坑点

- 每场以战斗键和本地战斗实例隔离。房主从官方参战名单取得角色，用实际发送端、玩家反查和 CanPlayerControlBattleRole 校验。当前不代填离线玩家、托管和伙伴的自定义配置。
- 房主发起邀请 → 玩家提交值 → 房主下发排序后的规则 → 全员核对名单、本人定义和摘要 → 房主发送快照。最多 8 名参与者，每包上限 16 KiB。每 2 秒续发，10 秒失联冻结。换轮和失联立即撤下旧视图。
- `Sync.Local(battle)` 返回已确认的本地视图。空值代表没有同步权限。房主用 `Sync.HostPlan` 查询规则，用 `Sync.Publish(battle, recipient, feature, values)` 发布结果。recipient 为空时全队可见，否则只有对应操作者收到。公共和私有各最多 8 组，每组 128 个整数，空数组移除该组。不要用组号保存玩家本地 BuffId。
- `Sync.Submit` 仅表示已排队。同一操作者一次只允许一个待确认请求。房主的 `Sync.OnRequest` 按战斗、操作者和功能号分派，模块继续验证行动条件、目标及参数。ProcessedRequest 只代表协议层受理，业务结果由快照说明。订阅者卸载时解绑。重连恢复结果，禁止再次扣费或再跑伤害。
- 临时槽号仅在该战斗内有意义，不写入全局 BuffFactory。心为通道 1，领域为 2。每端确认技艺和状态表可用。手选状态的叠加方式、层数上限及事件类型参与摘要，不校验第三方脚本的实际行为。
- 仅房主结算。七参 BuffData.AddBuff 给本场 880901 实例设置独立 _config，复用原模板的维护和解除事件。通道 1 按排序后的角色位标记实际绑定者，队友只替换该实例的说明。禁止改写全局表，禁止额外扣一次 880904 原表的费用。
- 按来源发放 880904、881005，结算用原生 ChangeAttr、DealCalculatedDamage 和百分比网络入口。开场先处理心，再选最低速度的展开者。展开与 BeforeRoundStart 各支付一次，行动中换人不补当轮效果。重连沿用已付轮次，参战名单临时缩短时暂停。持续百分比按独立来源回收，手选状态按实例、来源和实际增量回收，自然减层优先冲抵补丁份额。
- 单机差异待单独处理。369 的 DamagePercentChanges 对负数减伤，单机心本体两项受到伤害百分比当前传正值。单机 DomainEffects.ApplyRoundEffectTo 未列出 11 至 14，联机版按编辑器含义覆盖八项百分比预设。不要根据本地联机验证推断单机已修复。
- 领域媒体独占通道 3。开场按苏醒且有配置的参战者最低速度选人。同速取队列首位。房主只接受本次展开者和序号相符的回复。等待态含序号和角色索引，播放态再带房主时钟、标志、两份长度和 SHA256。不可传路径、文件名和文件，匹配结果不得参与后续战斗判定。
- 369 的 EnterRoomFinish 由客户端写入。未参战房主用 CurrentPhase 判断，画面只在本机参战且相机有效时启用。三参 TriggeOptionEffect 的 ActionStart 由 RunAfterTargetResolution 发出。挂载技能、法术和 881005 等原 Task 成功后才展开，ActionEnd 补上 880904 的激活。重连沿用起播时间，同一展开者不重复开场。
- 箭头只画本场可见角色。原生槽读取 TargetsKey，额外槽读取通道 7。不得为了画图重选目标、广播队友草稿或加载可视化模组的单机装备逻辑。媒体或箭头异常只回退对应表现。退出战斗时取消待加载工作、释放播放对象并恢复原曲。
- 角色启用位参与握手。全员检查技能的行动类型、原生伤害开关、投骰、目标类型及额外效果。缺表或官方改动时暂停，避免重复伤害。调查员同时查英雄类型、对应模型、职业、配套特质。伙伴检查伙伴类型和编号。普通战不发持久装备，不改角色编号。
- 通道 4 是操作者私有手牌和选牌请求，通道 5 只发本轮公共目标。按真实控制者、战斗实例和轮次校验，短标识冲突时跳过。仅在 ActionStart 成功后消耗，未及时收到槽号时按同技能首个未用槽处理。测试实机网络延迟下的同名牌标记。握手前已打开的攻击列表只补刷新一次，选目标时不抢焦点。
- 多行动槽启用位为 32，全员核对 cupofchino.DuoActionSlot。房主在行动阶段首次发现可选角色时按苏醒特质 882001 与 Data.Speed 锁定本轮槽数。不加载单机插件逻辑，联机不接管幕间。外部加槽、特殊反击、代挡和 AI 预设没有移植。
- 通道 6 只给操作者发送本轮槽位，每人最多 9 个多槽角色。请求只用于核对房主已接收的选招和牌位，不用客户端输入构造技能或目标。通道 7 按序发布指向，每组最多 31 条，超出时略过整槽指向。准备前走个人通道，准备后走共享通道。不同步头顶图标文件。
- 选目标确认先走 SyncPreparedActionSnapshot，再提交槽位请求。仅在操作、角色、轮次、重选版本和行动指纹仍匹配时重试，最多 3 次，等待快照上限 5 秒。收到槽位更新后才清选招。手牌按槽预留，撤回解除预留，取消准备先记录已准备角色，等官方异步完成才重置。
- 结果阶段在 RoundStart 后重建并在 ExecuteCurrentRoleAction 前等待同一任务。每个额外槽都用独立对象，调用 ServerApplyActionDataSnapshot 并复核，末槽留给原生。只在该角色后续槽去重 ActionStart 和 ActionEnd 的角色级效果，保留技能事件及每次原生收尾。不要拦所有 Run，否则会影响追击和反击。
- 房主从 ActionEffectProcess 取检定结果，从 ApplyForcedDodgeTargetFilter 取实际目标，按行动去重。只在处置命中后清除活标，保留同轮原猎物引用。协攻临时行动与正常手牌分开，离开串行队列后再等待 Run，结束时仅恢复仍由本次临时行动占用的槽。
- 当前使用原生一次判定与分段伤害。角色差异见 [范围说明](README.md)。后续补独立对抗、装备被动、震颤引爆、弹药与反击，反击必须保留来源和重入限制。协议字段语义变化须递增 Wire.Version，更新 [测试](tests/Scenarios.cs)。
