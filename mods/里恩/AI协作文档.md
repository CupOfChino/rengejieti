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
| 探索步态小样 | [试走与第四版对照](特效预览/里恩步态-第五版/里恩试走.html)、[八张跑姿](特效预览/里恩步态-第五版/八张跑姿.png)、[Spine 3.8.75 工程](特效预览/里恩步态-第五版/源工程/Rien.spine)、[骨架生成脚本](特效预览/里恩步态-第五版/源工程/步态骨架.cjs)。源工程是戴面具版，正式伙伴移动沿用原实现。 |
| 调查员联动 | [独立模型包](../里恩调查员模型/AI协作文档.md) 使用第五版步态。建卡同时选择里恩、食指父辈、神谕代行者才补正式特质与技能。模型包的 SupplyKit 入本和读档时核对八件行装，RienGear.IsRienInvestigator 识别身份，EquipInvestigator 负责穿戴双蛇杖与假面。保留调查员编号与神话槽。RienDamage.IndexRole 排除只选职业的角色。修改接待战运行件需统一重建候选。 |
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

- 战前剧情由 [ProloguePlayback](src/RienPrologue.cs) 保留玩家自动播放偏好。代码 369 移除了 SetPlotAutoPlay。用 PlayerPlotAutoPlay 记录原选项，退出自身节点时仅在偏好改变后调用一次 TogglePlayerPlotAutoPlay。IsPlotAutoPlay 包含强制播放与暂停状态，不能用作偏好。
### 伙伴和装备

- 4.0.1 只在技能列表为空时初始化整张技能表。Prepare 只在已有技能时补反击，切勿提前往空表塞 886133。反击留在技艺栏，隐藏原生攻击。普通牌按阶组成 4／3／2 张牌库，通常持有 3 张，变体和印记跟随手牌位置。装「骰子」才显示全部 9 招。
- 伙伴初始特质 886141–886146、886149。886147 和 886148 只供旧档加载。原双蛇杖为 886111／886119，伙伴的神话投影在框架锁定。通关投影 886361「遗落的神谕」可转交，双手形态 886362。换栏保留实物身份，复测编辑、卸装、强制回收和旧档。
- [RienItemLookup](src/RienItemLookup.cs) 同时核对表号和 UniqueKey 派生编号。正式版结算图标还走 TryFindQuiet。新增物品须核对旧包内置索引的兼容补项。
- 伙伴指令终端 886113 与屋顶指令终端 886365 同名。两件均给斗殴 +5，击杀指令对象后下回合获得 2 层威力提升。仅 886113 每回合回复 1 点生命值。旧屋顶存档若仍持有 886113，RoofStart 分流继续阻止回血。屋顶西装 886364 只减伤，三件附加装备均不加生命值与护甲。

### 逐段攻闪与两种反击

- WeaponChecks 在实际 DiceCheckProcess 准备并播放。普通技分别为 2、3、4 段，Furioso 为 9 段。未命中也登记抽取。各段独立保留闪避、防守与援护结果。闪避仍播动作，每段只显示一次 MISS。刺剑 15 在首个打点先用 [Response](src/RienContact.cs) 托起模型，再显示空中 MISS，无受击震动和命中附效。核对日志 1/9 至 9/9，终局下令画面不参与验证。
- 普通攻击和反击不换目标。Furioso 显示全体箭头，首段优先指令对象，其余逐段随机。目标阵亡只重选失效段。三版额外的攻击成功区间 +30、大成功和困难成功各 +20 为隐藏加成，不上卡。第九段失败时保留原骰面，按正常伤害的 20% 命中。
- 普通闪避反击等概率抽一把。伙伴「不足之处填补3次」从反击开始时的缺口抽三次，允许重复。屋顶「不足之处填补1次」共两段，只有第一段补缺。装备减伤在西装与反击共用的 10 点门槛上判定，实际扣血只走一次。
- 双蛇杖削闪只认 886144、886343、886355。PrescriptRange 与 DodgeRoof 关联当前攻闪骰，基础削减 10，目标每层沉沦再减 2，至多额外减 10。不要改常驻闪避。镰刀暴击交给框架 Poise，避免重复乘倍率。
- 掩面时首次因混乱而换相的规则保持隐藏。假面转为伤口的时点、形态和强技档次分别判断。心——里恩在首次 Furioso 后或获得伤口时生效，战后移除。
- 伙伴摘面后，回合开始按 [PartnerCharge](src/Rules.cs) 检查代行。未满 9 层才计数，连续第 3 回合补满。大招就绪即归零，首次获得 1 层指令成瘾和 5 层业，留牌不重复发。用大招当轮，武器抽取和未触发反击槽都不补代行，反击槽的业照常结算。敌方保底独立使用 RoofRules.Fill。

### 屋顶战与奖励

- 两阶段父辈的 [FatherLoss](src/RoofRules.cs) 按实际生命值变化累加，受伤、直扣和消耗合计 20 点发一次坚守。伤害路径等 [FatherDamage](src/RienRoofDefence.cs) 后置再发，避免触发段进入坚守自身的进度。需使用提供 SteadfastId（97264028）的巴士框架。
- 以[屋顶战机制](里恩Boss战机制.md)为准。首名调查员是良秀位，伙伴及召唤物不占此位。单人固定 6 层 Malkuth，仅带召唤物仍算单人。组队由其他调查员和伙伴共享 12 减入场调查员数。耗尽后保留状态、金光和生命值上限，胜利只给持有者恢复 50 点理智值。
- 直接伤害由 Direct 在减伤后记录锁血前数值。RoofChanges 合并刃、血缘、Malkuth、SaiKai 和原生下限。HideHudNumbers 控制专属数字。部分扣血用 ReplaceNext 校验目标和实扣值，全部挡住只补一条。吸血与击杀仍看实际生命值变化。
- 拦截沿用速度、指令对象和锁定限制。手选只接受单体攻击，同槽先比速度，同速先选者优先。检查多行动槽撤销与重新指向。终局临时牌和行动槽由 DuelBoard 恢复，不能写进存档。
- 森罗炎象 886335 装备后由 [ForestSlot](src/RienForestCard.cs) 单独替换良秀第 0 槽的外观。4.0.1 的原版外框在 `Anim_EditorAction/BG` 和 `Anim_SkillShow/BG`。两处共用「森罗炎象行动.png」，保留点击、先攻和箭头锚点。复测选敌、确认、撤销重选与退场恢复，注意多槽克隆和原生 HUD 交接时不能叠框。
- 对面里恩由 DuelBoard.Charging 标记等待下令的时段。[RenderCharge](src/RienAura.cs) 循环播放[共用墨焰](src/RienReady.cs)，人物摘面并朝向良秀。选招和撤销不中断，进入终局影片前隐藏。不要用上一轮的行动状态判断终局蓄力。
- SaiKai 的通用奖励骰、每战一次保命与触发后的战后解除重伤适用于两态。苏醒在探索、战斗每回合各恢复 1 点生命值和理智值。沉睡只额外增加 20 点理智值上限。

### 编辑器分镜与原片索引

- 探索步态使用 `resource/sd/左脸` 原图。待机上下呼吸，起步放手，单手插兜行走，收步站稳再抚胸。行走收短步幅，承重腿接近伸直。跑步扶面具。`run` 以 `waist` 插槽切换 8 张整身图，`dashLeft` 是原始 `基础动作/move.png`。`beats` 每步 12 格，蹬伸、回收、换脚、发力分别占 6、2、2、2 格。换脚时脚跟抬起，前掌向前折平贴地。改腿形看 `parts`，改重心看 `dashArc`、`dashPose`。腾空时髋部平移连续插值，接地时用阶梯曲线让鞋形与高度同时切换。`showcase` 是 30 fps 合成演示，独立动作从 `idle`、`walk`、`run` 和走跑的 `_start`、`_end` 选取。工程保留同级 `images/`。原生 PNG 导出遇首段发白时先留 45 帧待机作预滚。Node 加载 `@napi-rs/canvas` 后运行生成脚本会另建 `temp/RienRig-*`，不会自动刷新已保存的工程或内嵌数据的试走页。
- [逐帧核对表](里恩武器分镜索引.md#编辑器分镜与原片索引)按 30 fps、从零计数。左右脸按角色自身判断，戴面具和摘面具单独配对。待机只做上下呼吸，脚点对齐靶心，穿身换边单独验证。人物动作、光效和伤害段数分别校验。
- 伙伴摘面具由 [PartnerUnmask](src/RienCinema.cs) 读取 4.1 秒短版，左脸原图按 PositionSide 翻转。脚点用每姿 Anchor 和距顶 450 像素，面具落地后不能按图高重算。假面调查员保留短片，Boss 保留长片。
- 镰刀 8、37 的握柄十字光在 [StrikeLight](src/RienStrikeLight.cs)。长枪 [LanceAir](src/RienLance.cs) 对齐枪尖，单刺一环、二次贯刺和越靶两环。原片参照 796、835、2555、3226 帧。改轮廓后运行 [bake_lights.ps1](tools/bake_lights.ps1) 的 `-OutputDir` 输出到新目录，核对后同步六张 light 图。运行时仅读入成图，旧包缺图才走低密度轮廓函数。
- 断空 [RienRift](src/RienRift.cs) 在穿身前帧末按屏幕左下原点局部取景一次。取景与显示各用对应的靶心和刃线，透明度不参与位移。Cover 只在切片完全显现且目标完整入镜时暂时隐藏原身。复测 Boss 连段换边、震屏、出屏和中断后模型恢复。
- 武器保留高采样原稿，按各招近景倍率绘制，单层宽 1120 到 2600。导出时对每个完整图层按预乘透明度做 Lanczos 缩放，宽高取约三分之二，保持 5∶3，成品宽 745 到 1735。RGB 各通道就近取 5 的倍数，减色不改透明度。独立四倍人物和光效贴图维持原样。比较画质时用同一帧、同一身高，不能改变靶心、位移或时钟。
- 只重绘武器特效用 `node tools/bake.mjs --fx-only`，可加 `--clips=6,20,36`。只重做就绪墨焰用 `node tools/bake.mjs --smoke`。导出后运行 `py -3.11 -B tools/pack_film.py <新成品目录> <原始分镜目录>`。比对 sequence 未变后，仅同步成品目录的 RIF2 到 `resource/战斗/演出`。不要用未裁边 PNG 流覆盖。整套为 40 段和一条 ready 墨焰。
- 两种形态只换人物，墨焰共用 `ready-mask.frames`。由分镜 12 的 Spine 05 六轨分别错开接缝，前后层各 360×216，保留原 PNG。30 fps 正放 0..108，背烟消散不混回待机，124..132 只用于戴面冲步。墨焰锚点始终为 (426,369)，分镜 11 的人物仍用横坐标 520。核对连续三圈、换边、终局等待和两种冲步。
- [pack_film](tools/pack_film.py) 构建时按完整帧分块，目标每块 2 MiB。RIX2 索引、.part 和里恩代码必须一起更新。[舞台](src/RienStage.cs) 在判定和换手期间预读起手，[Film](src/RienFilm.cs) 只提前读下一块。后台只取独立字节流，跳帧或预读未完成时按实际帧号直接读，贴图仍在主线程更新。待机只缓存已播过的压缩帧，失去就绪或离场时释放。验收需覆盖预读失败、中断、收墨与下一招重叠。
- [RoofMedia](src/RienRoofMedia.cs) 只在 RIENBOSS 的 Install 前缀申请一次保护，跨阶段保留到终幕结束、卸载或重开。占用冲突时跳过媒体接管，旧框架无接口时沿用原流程。联调时一起检查框架和自定义背景版本。
- 改招时同步对应的 sequence、底片和切图，不覆盖其他武器目录。检查两种形态、左右方向、同武器连抽、移动和受击中断。编辑器入口见[自查指南](../../tools/vfx-editor/Agent自查指南.md)。
- 战前对白按 S950B 实际编号匹配。开场沿用房间音乐，转战斗换 SAIKAI。音轨受技能起手和武器接触分别驱动，盘点用 [里恩配音时间表](里恩配音时间表.md)。
- [屋顶开场](src/RienRoof.cs) 在 4.0.1 通过五参 `BattleFightContent.InstallAsync` 的 `NoteRetry` 申请[演出保护](src/RienRoofMedia.cs)。首次入战和重开均直接走异步入口。仅在未登记时由 `OpenRoof` 补登记，已有其他演出时让行。换包要重采回调，检查 `bind.tsv` 的 `InstallAsync`。日志应从“命定之战预载完成”走到“镜头已接入屋顶图层”和“命定之战接管”，再核对摘面与终局。
