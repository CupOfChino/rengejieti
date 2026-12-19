# 里恩模组协作文档

## 当前唯一生效基线

- 《人格解体》4.0.1 官方工坊入口，里恩条目 3856165907，依赖巴士战斗框架。角色实现以本目录的 `src/`、`Project_Depersonal/` 和 `resource/` 为准。正式版编译使用 `DEP_CURRENT`，每次热更以当次五个库重新校验。旧插件只供构建取素材，不能从其文本判断现行规则。
- 角色、职业、独立接待和奖励归里恩。共享加载、回调与构建归框架负责人。先看[仓库协作规则](../../AGENTS.md)、[框架接口](../巴士战斗框架/接口手册.md)和[当前工坊入口](../巴士战斗框架/IL2CPP/Workshop/README.md)。离线校验不会更新统一候选、订阅或工坊。
- 规则依据依次为用户确认的约定、实际结算与测试、[屋顶战机制](里恩Boss战机制.md)。文案遵循[巴士风技能与词条描述规范](../巴士战斗框架/巴士风技能描述.md)。本地 Wiki 的 9-50 用于核对原名、剧情和风味，演出优先看[本地原片](video/39982270738-1-192.mp4)。遇到差异先指出，改描述时不要顺带改数值。

## 目录与入口地图

| 查什么 | 入口与边界 |
| --- | --- |
| 伙伴、职业、初始化 | [伙伴配置](resource/伙伴.json)、[RienPartner](src/RienPartner.cs)、[RienGear](src/RienGear.cs)。伙伴 886101，职业神谕代行者，标签依次为神谕代行者、手指、食指、蜘蛛巢。 |
| 攻击、检定、反击 | [RienActions](src/RienActions.cs)、[RienRolls](src/RienRolls.cs)、[RienCounter](src/RienCounter.cs)。伙伴 886121–886133，屋顶覆盖卡 886321–886333，锁定良秀的技能 886134。 |
| 减伤、增伤与回合 | [Rules](src/Rules.cs)、[RienDamage](src/RienDamage.cs)、[RienTurns](src/RienTurns.cs)。公共状态与伤害加算接入 BusProfile。 |
| 屋顶接待 | [RienRoof](src/RienRoof.cs)、[RienPrologue](src/RienPrologue.cs)、[屋顶演出](里恩Boss战演出梳理.md)。RIENBOSS、RIENROOF、RIENASHES，敌方 886301。 |
| 两阶段、拦截与保命 | [RoofRules](src/RoofRules.cs)、[RienRoofRounds](src/RienRoofRounds.cs)、[RienRoofSlots](src/RienRoofSlots.cs)、[RienRoofDefence](src/RienRoofDefence.cs)。 |
| 终局与奖励 | [RienDuel](src/RienDuel.cs)、[RienForestCard](src/RienForestCard.cs)、[RienFinale](src/RienFinale.cs)、[RienRewards](src/RienRewards.cs)。森罗炎象 886335 是临时技能。 |
| 中英文、状态链接与投影 | [里恩描述规范](技能描述规范.md)、[生成器](tools/combat_data.py)、[正式版双语表](resource/屋顶/战斗文本.json)、[特质阅读器](src/RienTraitReader.cs)、[装备文字](src/RienGearText.cs)。 |
| 人物和武器演出 | [武器分镜索引](里恩武器分镜索引.md)、[认片记录](参考视频武器动作盘点.md)、[动作索引](resource/weapon-actions.json)、[姿势配对](tools/pose-forms.json)、[烘焙](tools/bake.mjs)。 |
| 语音和字幕 | [配音时间表](里恩配音时间表.md)、[RienAudio](src/RienAudio.cs)、[播报条件](src/Announcements.cs)、[战前对白](resource/屋顶/战前/S950B.json)。 |

## 高频构建与验证流程

从本模组目录运行，使用 PowerShell 7，逐项执行。所有临时文件放本模组 `temp/`，修改前备份，核对后清理本次文件。

1. 仅改词条时按[生成与验证](技能描述规范.md#生成与验证)操作。只更新已核对的表和双语覆盖文件。不要用老版伙伴插件覆盖官方包。
2. 完整数据检查用 `py -3.11 -B -X utf8 tools/verify_combat.py`，它会串行调用 [verify_text](tools/verify_text.py) 与 [verify_roof](tools/verify_roof.py)。回归还检查音轨、底片、立绘和屋顶场景。快速自查可单独运行文案脚本。
3. 纯规则在新的 PowerShell 进程内运行以下命令。正式版编译与钩子校验另行执行，需同一套游戏引用及框架离线产物。并行打包时避免覆盖对方正在使用的检查目录。

```powershell
$env:DOTNET_PROCESSOR_COUNT = '1'
Add-Type -Path 'src/Rules.cs','src/RoofRules.cs','tools/check_roof.cs'
[RienPartner.RoofChecks]::Run()
$env:DEP_UNITY_API = (Resolve-Path '../../tools-external/Depersonalization/UnityApi').Path
& ../../tools/Test-CurrentMod.ps1 -Mod '里恩' -SummaryOnly
& ../../tools/Test-CurrentHooks.ps1 -Mod '里恩'
```

4. 重建候选由负责框架的对话统一执行。实机检查顺序为攻击手牌与反击、三版 Furioso 分段与闪避、单人与组队屋顶战、终局、装备转交和存读档。静态钩子检查不能验证动态目标或画面。
5. 仅在用户授权时更新工坊。沿用本条目中文及英文简介、封面和截图，前置由作者维护。发布记录按仓库规则单独存放。

## 关键避坑点

### 伙伴和装备

- 4.0.1 只在技能列表为空时初始化整张技能表。Prepare 只在已有技能时补反击，切勿提前往空表塞 886133。反击留在技艺栏，隐藏原生攻击。普通牌按阶组成 4／3／2 张牌库，通常持有 3 张，变体和印记跟随手牌位置。装「骰子」才显示全部 9 招。
- 伙伴初始特质 886141–886146、886149。886147 和 886148 只供旧档加载。原双蛇杖为 886111／886119，伙伴的神话投影在框架锁定。通关投影 886361「遗落的神谕」可转交，双手形态 886362。换栏保留实物身份，复测编辑、卸装、强制回收和旧档。
- [RienItemLookup](src/RienItemLookup.cs) 同时核对表号和 UniqueKey 派生编号。正式版结算图标还走 TryFindQuiet。新增物品须核对旧包内置索引的兼容补项。
- 伙伴指令终端 886113 与屋顶指令终端 886365 同名。两件均给斗殴 +5，击杀指令对象后下回合获得 2 层威力提升。仅 886113 每回合回复 1 点生命值。旧屋顶存档若仍持有 886113，RoofStart 分流继续阻止回血。屋顶西装 886364 只减伤，三件附加装备均不加生命值与护甲。

### 逐段攻闪与两种反击

- WeaponChecks 在实际 DiceCheckProcess 准备并播放。普通技分别为 2、3、4 段，Furioso 为 9 段。未命中也登记抽取。各段独立保留闪避、防守与援护结果。闪避仍播动作，接触时只显示一次 MISS。用实际日志核对连续 1/9 至 9/9，终局下令画面不参与这项验证。
- 普通攻击和反击不换目标。Furioso 显示全体箭头，首段优先指令对象，其余逐段随机。目标阵亡只重选失效段。三版额外的攻击成功区间 +30、大成功和困难成功各 +20 为隐藏加成，不上卡。第九段失败时保留原骰面，按正常伤害的 20% 命中。
- 普通闪避反击等概率抽一把。伙伴「不足之处填补3次」从反击开始时的缺口抽三次，允许重复。屋顶「不足之处填补1次」共两段，只有第一段补缺。装备减伤在西装与反击共用的 10 点门槛上判定，实际扣血只走一次。
- 双蛇杖削闪只认 886144、886343、886355。PrescriptRange 与 DodgeRoof 关联当前攻闪骰，基础削减 10，目标每层沉沦再减 2，至多额外减 10。不要改常驻闪避。镰刀暴击交给框架 Poise，避免重复乘倍率。
- 掩面时首次因混乱而换相的规则保持隐藏。假面转为伤口的时点、形态和强技档次分别判断。心——里恩在首次 Furioso 后或获得伤口时生效，战后移除。
- 伙伴摘面后，回合开始按 [PartnerCharge](src/Rules.cs) 检查代行。未满 9 层才计数，连续第 3 回合补满。大招就绪即归零，首次获得 1 层指令成瘾和 5 层业，留牌不重复发。用大招当轮，武器抽取和未触发反击槽都不补代行，反击槽的业照常结算。敌方保底独立使用 RoofRules.Fill。

### 屋顶战与奖励

- 以[屋顶战机制](里恩Boss战机制.md)为准。首名调查员是良秀位，伙伴及召唤物不占此位。单人固定 6 层 Malkuth，仅带召唤物仍算单人。组队由其他调查员和伙伴共享 12 减入场调查员数。耗尽后保留状态、金光和生命值上限，胜利只给持有者恢复 50 点理智值。
- 直接伤害由 Direct 在减伤后记录锁血前数值。RoofChanges 合并刃、血缘、Malkuth、SaiKai 和原生下限。HideHudNumbers 控制专属数字。部分扣血用 ReplaceNext 校验目标和实扣值，全部挡住只补一条。吸血与击杀仍看实际生命值变化。
- 拦截沿用速度、指令对象和锁定限制。手选只接受单体攻击，同槽先比速度，同速先选者优先。检查多行动槽撤销与重新指向。终局临时牌和行动槽由 DuelBoard 恢复，不能写进存档。
- 森罗炎象 886335 装备后由 [ForestSlot](src/RienForestCard.cs) 单独替换良秀第 0 槽的外观。4.0.1 的原版外框在 `Anim_EditorAction/BG` 和 `Anim_SkillShow/BG`。两处共用「森罗炎象行动.png」，保留点击、先攻和箭头锚点。复测选敌、确认、撤销重选与退场恢复，注意多槽克隆和原生 HUD 交接时不能叠框。
- 对面里恩由 DuelBoard.Charging 标记等待下令的时段。[RenderCharge](src/RienAura.cs) 循环播放 [ReadyFlame](src/RienReady.cs) 的摘面版前后墨焰，朝向良秀。选招和撤销不中断，进入终局影片前隐藏。不要用上一轮的行动状态判断终局蓄力。
- SaiKai 的通用奖励骰、每战一次保命与触发后的战后解除重伤适用于两态。苏醒在探索、战斗每回合各恢复 1 点生命值和理智值。沉睡只额外增加 20 点理智值上限。

### 编辑器分镜与原片索引

- [逐帧核对表](里恩武器分镜索引.md#编辑器分镜与原片索引)按 30 fps、从零计数。左右脸按角色自身判断，戴面具和摘面具单独配对。待机只做上下呼吸，脚点对齐靶心，穿身换边单独验证。人物动作、光效和伤害段数分别校验。
- 戴面具准备使用 Spine 05 脚边墨焰，核对预滚与实接动作。烘焙后同步 sequence、底片和切图，不覆盖其他武器目录。每次改招检查两种形态、左右方向、同武器连抽、移动和受击中断。编辑器入口见[自查指南](../../tools/vfx-editor/Agent自查指南.md)。
- 战前对白按 S950B 实际编号匹配。开场沿用房间音乐，转战斗换 SAIKAI。音轨受技能起手和武器接触分别驱动，盘点用 [里恩配音时间表](里恩配音时间表.md)。
