# 巴士联机补丁 · AI 协作

## 一、当前唯一生效基线

- [最高优先级框架归属](../../AGENTS.md)适用。本目录由框架负责人维护。官方 4.0.2 安装基线，独立 `cupofchino.BusCoop`，工坊 [3861862701](https://steamcommunity.com/sharedfiles/filedetails/?id=3861862701)「巴士底层模组联机补丁」。0.7.0 使用协议 7，不能与协议 6 及更早版本混用，已接普通战斗中的多行动槽、手牌、共享目标、行装、特质、分段攻击与本地演出、协攻、自定义心、领域效果、媒体与目标箭头。角色专属机制与单机仍有差异。文字剧本的完整接待战与剧情演出只保留在单机，不列入联机计划。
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
| [PartyMenu.cs](src/Live/PartyMenu.cs)、[Strikes.cs](src/Live/Strikes.cs) | 手牌与选中槽、实际目标、分段伤害和协攻。里恩数值对照 [Rules.cs](../里恩/src/Rules.cs) |
| [Kits.cs](src/Live/Kits.cs)、[KitLookup.cs](src/Live/KitLookup.cs)、[Supplies.cs](src/Live/Supplies.cs) | 服务端发装和物资、使用道具、装备效果，见 [发装测试](tests/KitTests.cs) 和 [补给测试](tests/SupplyStubs.cs) |
| [StatusRules.cs](src/Live/StatusRules.cs)、[时序回归](tests/NetworkRegression.cs) | 受击状态、里恩面具、代行保底、会话与配置补齐测试 |
| [Traits.cs](src/Live/Traits.cs)、[Reactions.cs](src/Live/Reactions.cs) | 充能、弹药、震颤、对抗与反击，见 [特质测试](tests/TraitTests.cs) |
| [AttackCues.cs](src/AttackCues.cs)、[AttackShows.cs](src/Live/AttackShows.cs) | 独立表现消息、角色分镜、音效和释放，见 [演出测试](tests/AttackShowTests.cs)。[构建脚本](build.ps1) 复用里恩的时序、动作、分镜与师徒的 StrikeProfiles |
| [SlotView.cs](src/SlotView.cs)、[Slots.cs](src/Live/Slots.cs) | 槽位和指向快照、房主保存与重建、执行顺序和去重。对照 [单机主流程](../多行动槽/src/CurrentFlow.cs)、[速度阈值](../多行动槽/src/SlotConstants.cs) |
| [SlotHooks.cs](src/Live/SlotHooks.cs)、[SlotInput.cs](src/Live/SlotInput.cs)、[SlotOverlay.cs](src/Live/SlotOverlay.cs) | 官方选招、准备与撤销入口，当前操作者的确认、撤回和进度条 |
| [MediaSync.cs](src/MediaSync.cs)、[Presentation.cs](src/Live/Presentation.cs) | 领域归属、房间时钟、素材摘要、挂载行动与切场 |
| [Playback.cs](src/Live/Playback.cs)、[LocalVisuals.cs](src/Live/LocalVisuals.cs) | 本机图片、视频与音乐播放，原曲静音和恢复 |
| [LocalVisuals.cs](src/Live/LocalVisuals.cs)、[ShinAttachment.cs](../自定义心/src/ShinAttachment.cs) | 联机双层心光。构建用 `BUS_COOP` 编入自定义心挂载、播放器和读帧源码。仅从已启用的 `cupofchino.XinEditor` 读取 `Bus/ShinNative.bytes` |
| [Arrows.cs](src/Live/Arrows.cs)、[ArrowRules.cs](src/ArrowRules.cs) | 选行动阶段的可见性和对抗。只编入可视化模组的 ArrowSpec 与 ArrowGraphic 源码 |
| [房间模拟](tests/Scenarios.cs)、[玩法模拟](tests/CombatTests.cs)、[同队与手牌模拟](tests/PartyTests.cs)、[多槽模拟](tests/SlotTests.cs)、[素材与调度](tests/MediaTests.cs)、[播放测试](tests/Playback/PlaybackTests.cs)、[官方入口](tests/CheckLoader.ps1) | 串行验收。房间测试用真实调度与替身输出，播放测试用真实控制逻辑与模拟设备 |

## 三、构建与验收

1. 在仓库根目录执行 `pwsh -NoProfile -File "./mods/巴士联机补丁/verify.ps1"`。默认新建 `本地包/BusCoop-0.7.0`，已有候选时另编对照并核对两个文件，防止验错包。源码改动后用 `-Package` 指定新的输出目录。独立编译用 [build.ps1](build.ps1) 的 `-Output`。 安装了里恩和师徒接待战时，可加 `-WorkshopRoot "E:\SteamLibrary\steamapps\workshop\content\1477070"`，让候选 DLL 读取实际分镜、姿势和声音索引。
2. 运行件只取已验候选中的 BusCoop.dll、mod.json。发布时另建编号目录，补带该条目的 Uploader，检查 FileId、中文标题和文案。封面单独提交。回读中英文和公开状态，并用未登录浏览器核实页面。测试用替身和虚构配置只在 tests 目录。候选不带玩家数据、脚本、SDK 和临时文件。不要将仓库根目录或模组源目录直接当工坊内容。
3. 首次双机应先核对 [日志](README.md) 的配置通道和规则摘要。覆盖同名异心、同号异效、缺配置、玩家掉线重连、战斗重开、返回单机。先对比双方心属性、首次维持费、激活技艺、摘心、轮次和换领域时剩余层数。再测房主未参战、同名异文件、改名同文件、缺图或缺曲、视频声轨、队友撤回、对抗和范围箭头。关注视频层级、设备解码、首次出声与重连时间差。未启用、配置冲突或同步未完成时不能阻塞原版战斗。
4. 角色验收先测房主与队友进本、同卡双人、普通调查员带家族肃清者、物品转交后重连。再测剧情或读图直入战斗、首轮选招、放弃与读档。两侧比对出招、落空和伤害次数，覆盖伙伴换控制者、强制闪避、协攻与反击。官方入口和三端模拟无法验证实际画面或网络时序。

5. 多槽先用单独开启「速战速决」的两人普通战测 99、100、299、300 速度和沉睡特质。再加伙伴与角色包，核对三槽混合攻击和法术、同名手牌、提前结束、快速撤准备、目标死亡、换波、重连和房主未参战。两侧录屏核对按钮、已选箭头和最后一槽。模拟替代 Unity 绘制与实际网络，不能代替这步。

## 四、关键避坑点

- 每场以战斗键和本地战斗实例隔离。房主从官方参战名单取得角色，用实际发送端、玩家反查和 CanPlayerControlBattleRole 校验。当前不代填离线玩家、托管和伙伴的自定义配置。
- 房主发起邀请 → 玩家提交值 → 房主下发排序后的规则 → 全员核对名单、本人定义和摘要 → 房主发送快照。最多 8 名参与者，每包上限 16 KiB。每 2 秒续发，10 秒失联冻结。换轮和失联立即撤下旧视图。
- `Sync.Local(battle)` 返回已确认的本地视图。空值代表没有同步权限。房主用 `Sync.HostPlan` 查询规则，用 `Sync.Publish(battle, recipient, feature, values)` 发布结果。recipient 为空时全队可见，否则只有对应操作者收到。公共和私有各最多 8 组，每组 128 个整数，空数组移除该组。不要用组号保存玩家本地 BuffId。
- `Sync.Submit` 仅表示已排队。同一操作者一次只允许一个待确认请求。房主的 `Sync.OnRequest` 按战斗、操作者和功能号分派，模块继续验证行动条件、目标及参数。ProcessedRequest 只代表协议层受理，业务结果由快照说明。订阅者卸载时解绑。重连恢复结果，禁止再次扣费或再跑伤害。
- 临时槽号仅在该战斗内有意义，不写入全局 BuffFactory。心为通道 1，领域为 2。每端确认技艺和状态表可用。状态的叠加方式、层数上限、属性与事件配置字段参与摘要，不校验第三方脚本的实际行为。
- 仅房主结算。七参 BuffData.AddBuff 给本场 880901 实例设置独立 _config，复用原模板的维护和解除事件。通道 1 按排序后的角色位标记实际绑定者，队友只替换该实例的说明。禁止改写全局表，禁止额外扣一次 880904 原表的费用。
- 按来源发放 880904、881005，结算用原生 ChangeAttr、DealCalculatedDamage 和百分比网络入口。开场先处理心，再选最低速度的展开者。展开与 BeforeRoundStart 各支付一次，行动中换人不补当轮效果。重连沿用已付轮次，参战名单临时缩短时暂停。持续百分比按独立来源回收，手选状态按实例、来源和实际增量回收，自然减层优先冲抵补丁份额。
- 单机差异待单独处理。369 的 DamagePercentChanges 对负数减伤，单机心本体两项受到伤害百分比当前传正值。单机 DomainEffects.ApplyRoundEffectTo 未列出 11 至 14，联机版按编辑器含义覆盖八项百分比预设。不要根据本地联机验证推断单机已修复。
- 领域媒体独占通道 3。开场按苏醒且有配置的参战者最低速度选人。同速取队列首位。房主只接受本次展开者和序号相符的回复。等待态含序号和角色索引，播放态再带房主时钟、标志、两份长度和 SHA256。不可传路径、文件名和文件，匹配结果不得参与后续战斗判定。
- 369 的 EnterRoomFinish 由客户端写入。未参战房主用 CurrentPhase 判断，画面只在本机参战且相机有效时启用。三参 TriggeOptionEffect 的 ActionStart 由 RunAfterTargetResolution 发出。挂载技能、法术和 881005 等原 Task 成功后才展开，ActionEnd 补上 880904 的激活。重连沿用起播时间，同一展开者不重复开场。
- 箭头只画本场可见角色。原生槽读取 TargetsKey，额外槽读取通道 7。不得为了画图重选目标、广播队友草稿或加载可视化模组的单机装备逻辑。媒体或箭头异常只回退对应表现。退出战斗时取消待加载工作、释放播放对象并恢复原曲。
- 角色启用位参与握手。全员检查技能的行动类型、原生伤害开关、投骰、目标类型及额外效果。缺表或官方改动时暂停，避免重复伤害。调查员同时查英雄类型、对应模型、职业、配套特质。伙伴检查伙伴类型和编号。不改角色编号。
- PartnerRoleData 继承 HeroRoleData，先区分队伍伙伴和调查员。非战斗阶段等网络世界和正式队伍就绪，双方预热物品模板，只有房主写入。冷读档的派生编号核实表号和 UniqueKey。入包后立即按 ModuleInfo 的 PlayerRoleContentStorage 分角色逐件记账，充能与穿戴另按原实例继续，使用存档席位区分同库键。里恩用原生双手版 886119，885203 五件只进包，885144 补给、金币与弹药分别去重。
- 战斗阶段从 GameNetRoleTriggerDispatcher.TriggerBuffFlow 外层接入。不要在 BattleRole.TriggerBuffs 的角色队列中等待会给同一角色加状态的任务。原生被动等待的子行动可在当前批次内完成，普通刷新依然排队。原生回合开始返回后，补丁任务若仍等待超过 10 秒则放行游戏流程，待任务完成重新握手。复测见 [PhaseTests](tests/PhaseTests.cs)。
- 演出消息独立于规则快照，限房主发送。按会话、战斗、轮次、序号和时钟过滤，各端自行取材。心规则为 21 项，可追加 4 项位置缩放。领域规则为 10 项，可追加开场标记。仅本人读取台词后缀与音效路径。演出仅等待每段固定前摇，不等音画加载、网络回执或动画事件，严禁在表现层结算伤害。
- 心光位置缺省为 (0, 0)，显式旧值照用。LateUpdate 先对玩家 880901 的 `xin_glow` 载体应用偏移与缩放，再由共用挂载器在子节点补偿脚点。联机不调用单机插件，不在补丁里复制帧包。脱离战斗、断线、禁用或摘心时核对释放和位置复原。配置回归见 [MediaTests](tests/MediaTests.cs)，实际遮挡和重入需双端验证。
- 通道 4 是操作者私有手牌和选牌请求，通道 5 只发本轮公共目标。按真实控制者、战斗实例和轮次校验，短标识冲突时跳过。仅在 ActionStart 成功后消耗，未及时收到槽号时按同技能首个未用槽处理。测试实机网络延迟下的同名牌标记。握手前已打开的攻击列表只补刷新一次，选目标时不抢焦点。
- [ReplayHooks](src/Live/ReplayHooks.cs) 在房主识别原版自动重放，复用 [ReplayScope](../巴士战斗框架/src/ReplayScope.cs) 的角色、战斗、轮次和技能来源匹配。已消耗的普通攻击可以重放，禁止调用 Spend。手动重复走操作者的通道 4 快照，处置及 Furioso 只走正常菜单。测试见 [ReplayTests](tests/ReplayTests.cs)。
- 多行动槽启用位为 32，全员核对 cupofchino.DuoActionSlot。房主在行动阶段首次发现可选角色时按苏醒特质 882001 与 Data.Speed 锁定本轮槽数。不加载单机插件逻辑，联机不接管幕间。外部加槽、特殊反击、代挡和 AI 预设没有移植。
- 通道 6 只给操作者发送本轮槽位，每人最多 9 个多槽角色。请求只用于核对房主已接收的选招和牌位，不用客户端输入构造技能或目标。通道 7 按序发布指向，每组最多 31 条，超出时略过整槽指向。准备前走个人通道，准备后走共享通道。不同步头顶图标文件。
- 选目标确认先走 SyncPreparedActionSnapshot，再提交槽位请求。仅在操作、角色、轮次、重选版本和行动指纹仍匹配时重试，最多 3 次，等待快照上限 5 秒。收到槽位更新后才清选招。手牌按槽预留，撤回解除预留，取消准备先记录已准备角色，等官方异步完成才重置。两条撤销 RPC 均为静态入口，通过参数战斗键找回并核对对象。执行中断线，原版保留末槽，过期额外槽不重放。
- 结果阶段在 RoundStart 后重建并在 ExecuteCurrentRoleAction 前等待同一任务。每个额外槽都用独立对象，调用 ServerApplyActionDataSnapshot 并复核，末槽留给原生。只在该角色后续槽去重 ActionStart 和 ActionEnd 的角色级效果，保留技能事件及每次原生收尾。不要拦所有 Run，否则会影响追击和反击。
- 房主从 ActionEffectProcess 取检定结果，从 ApplyForcedDodgeTargetFilter 取实际目标，按行动去重。只在处置命中后清除活标，保留同轮原猎物引用。协攻临时行动与正常手牌分开，离开串行队列后再等待 Run，结束时仅恢复仍由本次临时行动占用的槽。
- 对抗只识别当前行动的真实检定。临时骰和防御方式在结束、失败、断线和切场时归还。耗弹、反击、协攻和回收均需防止迟到回调写入新战斗。心和领域专用入口也要复核会话、轮次与行动。同一席位只允许填充此前为空的定义，按席位和功能保留固定编号。其余差异见 [范围说明](README.md)。协议字段语义变化须递增 Wire.Version 并更新 [测试](tests/Scenarios.cs)。
