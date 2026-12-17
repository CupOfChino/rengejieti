# 原版敌对 Boss 制作调研

以本机《人格解体》Steam Build `21475384` 为准，查了武道会的莱恩、小丑、伊波、欧吉，以及黄衣之王的化身等原版配置，再和瓦伦希娜当前的伙伴实现对照。下文的原版路径以 `E:\SteamLibrary\steamapps\common\Depersonalization\Depersonalization-Release_Data\StreamingAssets` 为起点。选招、轮次、血量和波次入口依据本机程序集静态核对，实战节奏和数值还需游戏内验证。

## 角色、招式与遭遇分别在哪里

| 要查的内容 | 原版文件或编辑器字段 |
| --- | --- |
| 角色面板 | `Game/Charator/<ID>.txt`（目录原拼写）。`CharacterId`、`CharacterName`、`Strength`、`Dexterity`、`WillPower`、`Constitution`、`HP_Extra`、`MP_Extra`、`Armor`、`SkillSets`。`HP_Extra` 是生命值修正，可以是负数。 |
| 行动与被动 | `Charator` 的 `MonsterSkillList.Ids` 引用 `Game/MonsterBattleSkill`，`Bufflist.Ids` 引用 `Game/Buff`。普通战技另在 `Game/BattleSkill`。`AI` 决定如何选用角色已经拥有的行动。 |
| 敌我分组 | 剧本房间 `GameModules/<剧本>/Room/<房间>.txt` 的 `GamePlayEvent.NPC.EnterFightOption`（编辑器「进入战斗」）。`CharacterType` 记录种族或角色类别，`CanControlInBattle` 记录可否操控，实际敌我由入战分组决定。欧吉模板 `406` 的 `CanControlInBattle` 为真，武道会仍能把他放进敌方。 |
| 部署敌人 | 勾选「自定义敌人」`CustomBattleCotent`（原拼写）。`MonsterCfgIds` 按表生成敌人，`Target_EnemyKeys` 引用剧本里已有的 NPC。`CustomEnemyWave` 和 `CustomWaveMonsters` 可改成分波布置，每个位置可选配置生成或已有 NPC。 |
| 战场和结果 | `BattleSceneKey`、`BGM` 决定战场与音乐。`BattleTriggerKeys` 把遭遇标识传给技能或状态。`CustomCheckData`、`CheckData` 配胜负条件，默认检查一方全灭，也能配坚持回合数、特定角色重伤等。胜利、失败、逃脱分别接 `ConfigSuc_Opt`、`ConfigFail_Opt`、`ConfigEscape_Opt`，旧房间可见 `Suc_Opt` 等旧字段。 |

武道会遭遇在 `GameModules/TOUZIWUDAOHUI/Room/WUDAOHUIFANGJIAN.txt`，搜 `MonsterCfgIds` 中的 `207`、`401`、`510`、`406`。其中欧吉的遭遇带 `白昼`，伊波按配置 `510` 生成。朔月黑塔的 `GameModules/SHUOYUEHEIDA/Room/TIANKENGDEBU.txt` 则用 `Target_EnemyKeys` 指向房间里已有的「伊波」NPC，角色用的也是 `510`。两处都用 `黑塔_伊波` 战场，定义在 `GameModules/ZHANDOUCHANGJING/Room/HEIDA_YIBO.txt`。

教程 `GameModules/JIAOCHENGMOZU/Room/ZHANDOU.txt` 还有 `UseNpcConfigEnterFightOption` 调用「撕裂者」NPC 自己的 `OverrideFight`，可当地图交互触发战斗的样例。

读原版表时兼容 `Data` 和 `Data.value` 两种包装。引用技能、状态与角色时一起记表名和 ID。例如小丑的一个召唤物是 `Charator/408`，`Buff/408` 同时是「身手敏捷」。

## 原版面板如何定规模

角色基础生命按 `max(1, ceil(体质 × HpCalculationRatio) + HP_Extra)` 计算，程序集里 `BattleConfig.HpCalculationRatio` 的默认值为 0.2。按该默认值和角色模板估算，入场时的属性修正与状态另计。

| 角色 | 体质 | HP_Extra | 基础生命估算 |
| --- | ---: | ---: | ---: |
| 小丑 `401` | 60 | 1 | 13 |
| 欧吉 `406` | 90 | 24 | 42 |
| 莱恩 `207` | 500 | −25 | 75 |
| 黄衣之王的化身 `210` | 300 | 20 | 80 |
| 伊波 `510` | 300 | 100 | 160 |

这五套模板的护甲栏都为 0。小丑主要靠礼物盒和开场保护制造压力，伊波靠邪垢和逆流，莱恩靠半血后的招式变化。瓦伦希娜的生命值要结合预知眼能争取几轮、队伍一轮能造成多少有效伤害、Boss 每轮能出几招一起测。

## 选招与行动轮

`Game.Role.AI.BattleBaseAI` 从 `AI.CommonActions` 取默认池，从 `AI.Strategys` 取指定策略。动作项的 `IsMonster` 要和技能表类别一致，角色也要实际持有该技能。AI 会先检查可用性，包括技能的 `ShowCheck`，再按随机、固定顺序或优先级规则挑选。优先级模式先取最高值，同值按列表顺序。`ReserveAfterSelect` 关闭时会从当前池移走已选择的条目，池耗尽或需要重试时会重建。目标还受技能的 `TargetSelectDatas` 与 AI 的 `PreferData` 约束。

| 设计时说的时点 | 原版 Buff 事件 | 可配置的用途 |
| --- | --- | --- |
| 大行动轮开始，双方选行动前 | `BeforeRoundStart = 15`，首轮在 `LookStage`，后续在 `PreprepareStage` | 回资源、选择标记、召唤本轮敌人。 |
| 双方已装备行动，准备执行 | `RoundStart = 2`，进入 `ResultStage` | 开打前生效的状态。需要影响本轮选招时使用上一个时点。 |
| 大行动轮结束 | `RoundEnd = 3` | 按轮衰减、轮末判断血线。 |
| 血量实际变化 | `HpChange = 32` | 在血量变化时做表现或登记新策略。 |

上述编号属于 `EBuffTriggerType`。技能 `EffectList.Trigger` 用的是 `EBattleSkillTrigger`，数字 `15` 在那里代表 `BeforeTrigger`。`Buff_ChangeAIStrategyOption` 将策略键写入 `BattleFightContent.BattleAIStrategyKeyTable`，AI 下次选行动时读取。该表按 `CharacterId`（运行时 `ConfigId`）索引，在同一战斗放多个同 ID 实例时，它们会共同读到这条策略。要让多个实例各走各的阶段，需给它们独立的配置 ID 或另存实例状态。

## 可以直接查表的原版样例

| 要做的机制 | 原版样例与对应文件 |
| --- | --- |
| 半血换招 | **莱恩** `Charator/207`、`Buff/325`。每轮结束检查 `当前 HP ≤ 50%`，切到「莱恩二阶段」，移除残存理性 `203` 并获得无边怒火 `327`。普通池有爪击 `46`、捶打 `8`，二阶段加入高优先级的徒手攻击 `45`，并保留已选行动项。 |
| 小怪逐轮进场 | **小丑** `Charator/401`、`Buff/407`、`Buff/408`、`Buff/412`。状态 `407` 在第 1、2、3 轮选行动前召唤礼物盒 `408`、`409`、`410`，有「黄昏」标识时第三轮改为从前两种抽一。小丑死亡时有清理友方召唤的事件。另有首轮开局加免伤状态 `412`、到第 3 轮末解除的配置。 |
| 蓄层大招与剧情分支 | **伊波** `Charator/510`、`MonsterBattleSkill/67`、`MonsterBattleSkill/68`、`Buff/505`。「沉溺」给自身加邪垢，邪垢上限 2。「逆流」要求邪垢等于 2，AI 优先级 20 高于「沉溺」的 5，发动时清邪垢。角色提示写的是 3 层，选招以实际表为准。「逆流」里还能查到数字卡、战斗记录和结果事件的组合。 |
| 血量变化换策略，受击换外观 | **欧吉** `Charator/406`、`Buff/421`。遭遇带「白昼」时，血量变化到低于 50% 会登记「鹋第二阶段」，把次元裂缝 `55` 加到行动池。其他 `BeHit` 分支按受击条件用 `Buff_SwitchRoleModelOption` 换外观并调整对应状态。 |
| 阶段上状态栏，场外也有对策 | **黄衣之王的化身** `Charator/210`、`Buff/320–322`、`Buff/328`。「前奏」轮末检查自身精神值 ≤ 30，进入「变奏」；「变奏」检查自身生命 ≤ 50%，进入「尾声」；「尾声」检查精神值是否比上轮提高，满足时回到「前奏」。阶段状态可见，分别携带不同的回合效果。角色的 `BattleTips` 还直接提示可通过探索取得「梅尔德」或「传世名曲」来抵消相应的战斗压力。 |
| 同一敌人在不同遭遇有不同选招 | **刽子手** `Charator/402`、`Buff/413–414`、`MonsterBattleSkill/59`。「黄昏」遭遇在入战时切换到「刽子手黄昏阶段」，附加的「嗜血」层数影响「追击钩锁」的重复攻击次数。 |

小丑的召唤是往当前战斗加角色。房间的 `CustomWaveMonsters` 则按整组推进，运行时入口是 `BattleFightContent._UpdateCustomWaveCurrentWaveEnemies`。莱恩的换策略继续使用同一个角色。多段命中处理也有独立入口，若需求是让 Boss 在同一大轮独立选多张行动，参见本地[多行动槽调研](多行动槽-需求与设计.md)。

换招和保命有各自的配置入口。只登记新策略时，致死伤害仍可能在下次 AI 选招前结束战斗。若设计要求必进下一阶段，可查 `Buff/823`「不死不休」的 `Buff_ChangeHpBottomLimitOption`，它演示了设置与移除生命下限。若设计允许通过重伤结束遭遇，可在 `CheckData` 查 `SpecRoleSevereWound`，并给结果事件接相应剧情。

## 模型、演出与伤害

- `ModelPathReference.Key` 连接 `Game/RoleModel`。如 `Charator/510` 对应 `RoleModel/Model_NPC_101.txt`，可查 `AnimationList` 与 `PointPosDatas`，把头顶图标、受击、脚底阴影分别放到对应锚点。`Game/ExtraAnim` 可查帧动画配置。
- `CustomDamage` 设伤害类型、伤害骰及受击演出，可引用 `Game/CommonBattleEffectShow` 或填写 `EffectShow`。`EffectList` 里的 `PlayEffectShowOption` 等事件可把起手、成功、失败和收势分开挂接。
- 把 `MonsterBattleSkill/67` 当作演出时序的样例。它有 `BeforeTrigger` 的文字和界面处理，`CustomDamage.EffectShow` 配了 `FXSKill67`、音效和延迟 `3.2` 秒的 `PlayHitData`。自定义招式时要对齐受击画面与实扣血，尤其是多段伤害和中途死亡。

## 接到瓦伦希娜工程时的入口

可控伙伴使用 `PartnerData/885101`，敌方使用 `Charator/885201`，正式剧本为 `VALENNABOSS`，由 [boss_data.ps1](../mods/boss战%20瓦伦希娜/tools/boss_data.ps1) 生成。Boss 共用 `valenna_test_model` 和巴勒莫剑术的姿势、特效和音轨，开战时通过 [ValennaBattleScene.cs](../mods/boss战%20瓦伦希娜/src/ValennaBattleScene.cs) 播放拇指大厅背景和音乐。

| 接入点 | 当前实现与首次接入的检查项 |
| --- | --- |
| AI 调用已有招式 | 原版 `BattleBaseAI.CheckActionCanUse` 按技能 ID 和 `IsMonster` 匹配角色持有的技能。首次试战可用 `IsMonster = false` 选现有 `BattleSkill/885121`「切割攻击」和 `885124`「尖端打击」，并确保 Boss 在 AI 第一次选招前持有招式及其要求的「巴勒莫之剑」特质 `885141`。 |
| 演出与实际扣血 | [ValennaPlugin.cs](../mods/boss战%20瓦伦希娜/src/ValennaPlugin.cs) 的 `StrikePlayback` 按特质和技能 ID 启动，[StrikeResolution.cs](../mods/boss战%20瓦伦希娜/src/StrikeResolution.cs) 也按当前 ID 取段数和各段效果。正式 Boss 若使用独立技能 ID，需要显式映射到对应演出，并确定 Boss 自己的检定、段数和伤害。测试覆盖首段扣血、末段结算、中途击倒、归位与清理。 |
| 预知眼与狩猎目标 | 伙伴的自动补装备流程围绕 `885101`，敌版的充能和过热从 Boss 入战入口初始化。[ValennaHunt.cs](../mods/boss战%20瓦伦希娜/src/ValennaHunt.cs) 已按敌我方向找候选，但每个战斗实例只有一个标记者。若伙伴与 Boss 可以同场，标记、处置资格和清除需要区分来源。还要测猎物倒下后的重选和处置失去有效目标时的后备招。 |
| 多行动槽 | 现有插件声明「多行动槽」为软前置。需要一轮独立选多张牌时，可用 `SetExtraSlotCountForConfigId` 为 Boss 模板预设额外槽，联调逐槽选招、目标预警和同一轮的资源消耗。同一轮的槽位会共享 AI 行动池，处置在多个槽位被同时预选时要有去重或执行期兜底。见[多行动槽接口](../mods/多行动槽/接口文档.md#31-预设角色--怪物创作时登记)。 |

## 瓦伦希娜正式版设计

正式文字剧本由 `boss_data.ps1` 生成。开团和准备页见 `ValennaBossEncounter.cs`，战斗机制见 `ValennaBossBattle.cs`，副本武器见 `ValennaReceptionWeapons.cs`。实机验证由玩家启动。

### 剧本入口

在原生开团列表的「众创模组」按「文字模组」筛选，选择「拇指大厅 · 瓦伦希娜」开团。此剧本的伙伴名单排除可控伙伴瓦伦希娜 `885101`。开团时给队长发放 500 材料、5000 金币。开场页面依序提供三个选项。

| 顺序 | 选项 | 去向 |
| --- | --- | --- |
| 1 | 开始接待 | 进入 Boss 战，胜利后队长获得「家族肃清者」特质 |
| 2 | 和黑市商人交易 | 武器商店 |
| 3 | 购置药品 | 药品商店 |

`GameModules/VALENNABOSS/ModuleForm` 以 `Type = 1` 登记文字模组，`UIRoleSelectPanel` 负责组队时筛选伙伴。旧版 `Game/TextModule/VALENNABOSS` 设 `IsLock = true`，覆盖早期测试目录里的幕间登记。当前三人上限沿用原版队伍规模。两个商店沿用《卡森德拉的黑色嘉年华》`GameModules/KASENDELADEHEISEJIANIANHUA/ModuleForm.txt` 中哈里森军火店和医院药店的商品及价格。

剧本封面、准备页场景图和两家店的展示图共同引用拇指大厅原图 `valenna_thumb_hall`，来源为 `E:/lim/_save/素材库/_地图背景/BattleMapPreset_Cp9_Thumbfinger/battle_thumb.png`。文字房的原生遮罩按版面调整画幅。文字房的商店配置参考工坊 `3252047536` 同为文字房的「欧吉的黑点」，通过 `RoleImgReference` 载入展示图并走原生 `EnterShopOption`。此处没有探索摄像机，图片缺失时应跳过两家店的摄像机跟随。

### 副本赠装和胜利奖励

「巴勒莫之剑」和「家族肃清者」两套装备使用相同的名称、图标和外观，各自有独立的物品 ID。队长赢得接待后，通过原生特质发放和正常结算获得并保留「家族肃清者」。持有特质的角色下一次进入任意剧本时，由原生 `EnterModule` 事件逐人发放强化套装到各自背包。套装包含铳剑、切斩刀、指挥官的帽子、上等雪茄和高浓度伏特加，排除预知眼。进本事件同一角色在本次剧本只登记一次。持有者可以再次选择拇指大厅开团，结局记录照常保留。

| 物品 | 专属调整 |
| --- | --- |
| 巴勒莫——铳剑 | 攻击命中时进行一次射击检定。成功且有加速弹时消耗 1 发，对同一目标造成一次 1d6 点射击伤害，并引爆震颤。保留其它现有效果。武器在副手时免除副手惩罚骰，武器说明同步写明。 |
| 巴勒莫——切斩刀 | 攻击命中后对目标施加 2 层震颤。成功闪避后用这把刀反击时，把目标的震颤转为震颤·灼热并引爆 1 次。保留其它现有效果。武器在副手时免除副手惩罚骰，武器说明同步写明。 |
| 指挥官的帽子 | 戴上时获得交涉 +5、护甲 +1、最大生命值 +4。「家族肃清者」版额外获得体质 +10。 |
| 高浓度伏特加 | 伙伴、Boss 和副本版共享醉酒规则。饮用时恢复 1d4 精神值，随后 8 个回合内，行动检定获得 1 颗惩罚骰。战斗轮和探索回合共用计数。 |

物品原表由 [build_data.ps1](../mods/boss战%20瓦伦希娜/tools/build_data.ps1) 生成。副本武器要按实际出手武器判断主副手和反击，铳剑额外射击只在原攻击命中时触发一次，射击伤害本身跳过同一触发。震颤转换和引爆优先复用 [ValennaTremor.cs](../mods/boss战%20瓦伦希娜/src/ValennaTremor.cs)。醉酒沿用 `Buff/885150`，时长使用原生回合计数，[ValennaSupplies.cs](../mods/boss战%20瓦伦希娜/src/ValennaSupplies.cs) 让探索回合也检查到期，并在两类行动检定中计入醉酒惩罚骰。

### 入战和专属加成

| 对象 | 规则 |
| --- | --- |
| 入战演出 | Boss 获得「心」，播放对卢西奥的入场语音，切换拇指大厅战斗背景和 BGM。随机标记一名敌方为「狩猎目标」，首轮使用普通逻辑 1。 |
| 接待继续 | 带有 `valenna.reception.continue` 的场次入战时给 Boss 施加 `Buff/885206`。当前生命值乘以 80%，向下取整且最低保留 1 点。状态持续到战斗结束，期间受到的负面状态伤害减少 75%，技能每次施加震颤时额外施加 1 层。图标沿用原版「虚弱」。 |
| Boss 面板 | 以可控伙伴的面板为基准，最大生命 +80、意志 +100、护甲 +1。 |
| Boss 预知眼 | 按当前在场的敌方人数计算。三人及以上闪避消耗 1 层、受到攻击伤害消耗 2 层；两人分别消耗 3 层；一人分别消耗 5 层。预知眼通常恢复 +10，过热期间沿用专属恢复流程。 |
| Boss 弹药 | 每回合开始补充 5 发加速弹。 |
| 调查员鲜血护盾 | 瓦伦希娜登场时按我方非召唤成员人数分配。单人 300 层。完整接待双人每人 250 层，三人每人 200 层。直接接待双人每人 200 层，三人每人 150 层。回合开始恢复 5 层，上限 300。图标沿用原版「流血」。原生减伤和护甲结算后，每层抵消 1 点伤害，超出盾量的部分扣生命。跳字显示扣盾前的结算伤害。护甲 +1，攻击命中后下回合给目标施加 1 层束缚。护甲和束缚持续至战斗结束。 |
| 调查员主动闪避 | 使用原版战斗技能 10，按原版主手装备条件显示。 |

入场录音 `9SV-BAT8-15` 已收录在 [voice-subtitles.json](../mods/boss战%20瓦伦希娜/resource/voice-subtitles.json)，对应 `resource/sound/技能音频/2阶段中 拇指子辈 无法战斗并独自战斗时.ogg`，开头是「别碍事，滚一边去！卢西奥……」。战场沿用 [ValennaBattleScene.cs](../mods/boss战%20瓦伦希娜/src/ValennaBattleScene.cs)。束缚使用茉莉 `880050` 的图标，减速和清理逻辑参考「可视化攻击目标」的 `JingJi.cs`。延迟施加复用 [ValennaNextRoundBuffs.cs](../mods/boss战%20瓦伦希娜/src/ValennaNextRoundBuffs.cs)。`ValennaBossBattle.ReceptionDamage` 在 `BattleRole.SetDamage` 处理扣盾、跳字和接待继续的负面状态减伤。

### 「boss战——速战速决」

- Boss 在原有槽数上增加 1 槽，开战时每有一名敌方参战者再增加 1 槽。只统计一次，后续敌方增援、召唤和减员都维持开战时定下的 Boss 槽数。以原有 1 槽为例，开战时有 1、2、3 名敌人，Boss 分别为 3、4、5 槽。
- 开战时按原版速度和同速站位顺序决定首位敌方角色，分配本场额外 1 槽。这一槽从首轮起生效，后续顺位变化时仍归开战时选中的角色。
- Boss 的攻击免疫诱敌等行动取消效果，闪避检定通过原版特质效果获得 1 颗奖励骰。使用原版免疫配置抵挡昏迷（眩晕）、魅惑和恐惧。
- 通过[多行动槽的战斗内接口](../mods/多行动槽/接口文档.md)把加槽绑定到该场战斗。槽数提供逻辑读取入战时的计数，逐槽选择的真实行动和目标交给多行动槽的指向显示。

### 每轮选招

点开瓦伦希娜的战斗详情，切到「特殊技能」，可查看处置、解象和解鹿。悬停头顶任一行动槽可读这一槽的招式说明。长说明框限制为画布高度的 46%，标题固定，正文稍作停留后自动滚动到末尾。

| 阶段 | 行动逻辑 | 第 1 槽 | 第 2 槽 | 第 3 槽及之后 |
| --- | --- | --- | --- | --- |
| 普通 | 1 | 处置 | 解象 | 切割攻击 |
| 普通 | 2 | 解象 | 子弹贯穿 | 尖端打击 |
| 普通 | 3 | 解象 | 解鹿 | 切割攻击 |
| 普通 | 4 | 解鹿 | 解鹿 | 切割攻击 |
| 过热 | 1 | 子弹贯穿 | 尖端打击 | 尖端打击 |
| 过热 | 2 | 解鹿 | 切割攻击 | 切割攻击 |

- 普通阶段有有效狩猎目标时使用逻辑 1，所有槽指向该目标。没有有效狩猎目标时按 2 → 3 → 4 循环。
- 过热期间按过热逻辑 1 → 2 循环，解除后回到普通选招规则。处置轮以外，每个槽优先选择本轮被分配次数最少的有效目标，并在并列时随机。五槽对三人时分成 2、2、1。
- 已选目标倒下时，只替换指向该角色的待执行槽，按现存有效目标补齐。生命归零、退场或逃跑的角色不参与选取。
- 瓦伦希娜规则的震颤引爆按当前层数的一半向上取整增加混乱，单次仍受目标意志三分之一的上限限制。
- 狩猎目标的重标沿用伙伴规则。「处置」击杀后下轮补标，无目标时每三轮补标。具体时点参考 [ValennaHunt.cs](../mods/boss战%20瓦伦希娜/src/ValennaHunt.cs) 的轮末登记和下轮选招前施加流程。
- 重开时在原版卸载阶段清理旧的狩猎记录。重新入战时选取狩猎目标，并据此确定新战斗的首轮选招。
- 槽位超过三个时，所有额外槽使用本轮逻辑的第三槽技能。联调时核对每个槽都选出独立行动，普通逻辑 1 的额外槽也锁定同一个狩猎目标。
