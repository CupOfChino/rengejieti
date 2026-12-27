# 里恩模组协作文档

## 当前唯一生效基线

- 《人格解体》4.0.1 官方工坊入口，里恩条目 3856165907，依赖巴士战斗框架。角色实现以本目录的 `src/`、`Project_Depersonal/` 和 `resource/` 为准。正式版编译使用 `DEP_CURRENT`，每次热更以当次五个库重新校验。旧插件只供构建取素材，不能从其文本判断现行规则。
- 角色、职业、独立接待和奖励归里恩。共享加载、回调与构建归框架负责人。先看[仓库协作规则](../../AGENTS.md)、[框架接口](../巴士战斗框架/接口手册.md)和[当前工坊入口](../巴士战斗框架/IL2CPP/Workshop/README.md)。离线校验不会更新统一候选、订阅或工坊。
- 规则依据依次为用户确认的约定、实际结算与测试、[屋顶战机制](里恩Boss战机制.md)。文案遵循[巴士风技能与词条描述规范](../巴士战斗框架/巴士风技能描述.md)。本地 Wiki 的 9-50 用于核对原名、剧情和风味，原版单段时序以原包时间轴为准，实战选招、遮挡与镜头参考[本地原片](video/39982270738-1-192.mp4)。遇到差异先指出，改描述时不要顺带改数值。

## 目录与入口地图

| 查什么 | 入口与边界 |
| --- | --- |
| 伙伴、职业、初始化 | [伙伴配置](resource/伙伴.json)、[RienPartner](src/RienPartner.cs)、[RienGear](src/RienGear.cs)。伙伴 886101，职业神谕代行者，标签依次为神谕代行者、手指、食指、蜘蛛巢。 |
| 攻击、检定、反击 | [RienActions](src/RienActions.cs)、[RienRolls](src/RienRolls.cs)、[RienCounter](src/RienCounter.cs)。伙伴 886121–886133，屋顶覆盖卡 886321–886333，锁定良秀的技能 886134。 |
| 技能框 | [RienGear.Register](src/RienGear.cs) 按本地 Wiki 9-50 登记 [SkillSins](../巴士战斗框架/接口手册.md#技能罪孽与显示色)。886121–132 每三招依次为暴食、傲慢、忧郁、暴怒。886133 与 886134 均为怠惰。屋顶沿用原技能 ID，警告独立登记。 |
| 减伤、增伤与回合 | [Rules](src/Rules.cs)、[RienDamage](src/RienDamage.cs)、[RienTurns](src/RienTurns.cs)。公共状态与伤害加算接入 BusProfile。 |
| 屋顶接待 | [RienRoof](src/RienRoof.cs)、[RienPrologue](src/RienPrologue.cs)、[屋顶演出](里恩Boss战演出梳理.md)。RIENBOSS、RIENROOF、RIENASHES，敌方 886301。 |
| 两阶段、拦截与保命 | [RoofRules](src/RoofRules.cs)、[RienRoofRounds](src/RienRoofRounds.cs)、[RienRoofSlots](src/RienRoofSlots.cs)、[RienRoofDefence](src/RienRoofDefence.cs)。 |
| 终局与奖励 | [RienDuel](src/RienDuel.cs)、[RienForestCard](src/RienForestCard.cs)、[RienFinale](src/RienFinale.cs)、[RienRewards](src/RienRewards.cs)。森罗炎象 886335 是临时技能。 |
| 中英文、状态链接与投影 | [里恩描述规范](技能描述规范.md)、[生成器](tools/combat_data.py)、[正式版双语表](resource/屋顶/战斗文本.json)、[特质阅读器](src/RienTraitReader.cs)、[装备文字](src/RienGearText.cs)。 |
| 人物和武器演出 | [独立段与武器表](里恩武器分镜索引.md)、[选段](src/RienMoves.cs)、[时序与反应](src/RienOfficial.cs)、[正式播放](src/RienPlayback.cs)、[打包](tools/pack_official.mjs)。旧编辑器分镜只作对照和共用素材维护。 |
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

- [TeamOrder](src/RienTurns.cs) 按战斗和行动轮为友方里恩选一个指令对象。普通命中不清标，只要还有成员能选中就保留原目标，目标退场或全员无法选中时统一改派。复测调查员和伙伴先后选牌、其他队友击杀目标和回合末清理。个人印记牌、进度、终端击杀收益各自结算，普通攻击仍可自由选敌。屋顶首领沿用独立目标。

- 4.0.1 只在技能列表为空时初始化整张技能表。Prepare 只在已有技能时补反击，切勿提前往空表塞 886133。反击留在技艺栏，隐藏原生攻击。普通牌按阶组成 4／3／2 张牌库，通常持有 3 张，变体和印记跟随手牌位置。装「骰子」才显示全部 9 招。
- 伙伴初始特质 886141–886146、886149。886147 和 886148 只供旧档加载。原双蛇杖为 886111／886119，伙伴的神话投影在框架锁定。通关投影 886361「遗落的神谕」可转交，双手形态 886362。换栏保留实物身份，复测编辑、卸装、强制回收和旧档。
- [RienItemLookup](src/RienItemLookup.cs) 同时核对表号和 UniqueKey 派生编号。正式版结算图标还走 TryFindQuiet。新增物品须核对旧包内置索引的兼容补项。
- 伙伴指令终端 886113 与屋顶指令终端 886365 同名。两件均给斗殴 +5，击杀指令对象后下回合获得 2 层威力提升。仅 886113 每回合回复 1 点生命值。旧屋顶存档若仍持有 886113，RoofStart 分流继续阻止回血。屋顶西装 886364 只减伤，三件附加装备均不加生命值与护甲。

### 逐段攻闪与两种反击

- WeaponChecks 在实际 DiceCheckProcess 准备并播放。普通技分别为 2、3、4 段，Furioso 为 9 段。未命中也登记抽取。各段独立保留闪避、防守与援护结果。闪避仍播动作，每段只显示一次 MISS。刺剑 15 在首个打点先用 [ImpactMotion](src/RienPlayback.cs) 托起模型，再显示空中 MISS，无受击震动和命中附效。核对日志 1/9 至 9/9，终局下令画面不参与验证。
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
- 原版双阶段资料在 `E:\lim\五人战斗特效\Rien`。先看 `README.md`、`AI协作文档.md` 和 `logic/evidence.md`。用 `按姿势查.tsv` 的 actorAction 反查主图和挂件，再按 `moves/<段号>.json` 的秒数核对。技能武器号与 S 编号不同，见 [OfficialKey](src/RienMoves.cs)。
- 正式出招沿用 [RienActions](src/RienActions.cs) 每段的抽取、判定与选靶。两形态各 27 个独立武器段和 1 个连镰段，按可接点衔接，末段播完。多次受击只在最后一个有效打点结算一次。旧 0 至 43 号只作逻辑编号和工程对照，不能用素材源编号选官方段。
- 本机 `特效预览/里恩-全武器官方高清/index.html` 与 `图层/`、`采样索引.json` 配套，82 段可独立选择，拼点和胜出仅供对照。`#1347-N125-463` 普通三段，`#1347-F-71394275` 大招。切面具保留抽取。普通试演按 0 层业抽，试演均为单靶全命中。页面及视频不进正式包。
- S3-3 与 S10 以 `skill3_28` 换成 `skill3_29,30` 的末击帧为准，落刃前 0.20 秒用 [RaisedScythe](src/RienStrikeLight.cs) 在握柄 (438,547) 展开旧版十字光。落刃同帧熄光穿身，人物停 0.2 秒后滑 0.1 秒。银刃减薄三分之一，方向与上层官方斜光一致。S10 复用同形态 `Fx_Hit_Ripper` 的七种共用可见材质，保留现版空间错位，避开 `Fx_Hit_Ripper_last` 全屏灰底。
- [Handoff](src/RienPlayback.cs) 用 9 号共用墨烟，普通和反击按 30 fps，Furioso 按 60 fps。共 11 帧，烟幕中预先解码下一招的人物及两轨挂件，索引 6 在最淡处直接切换落脚点，三轨一起显现并交给下一段复用。相同目标连续使用同武器省略换手，保留出手后的突刺和穿身。准备、换面用 10 至 12 号。
- [Stage](src/RienStage.cs) 固定靶脚点，按实际身高换算。刺剑 S4-1 挑空，S4-2 逐刺推远，S4-3 穿身。命中光跟随受击模型，固定镜头。核对双向转身、换靶、闪避、死亡和中断后复位。
- [SizeEffects](src/RienOfficial.cs) 按整套特效的最大边固定分档。长边达 1500 像素的图层和断空刀光放大 1/4，其余放大 1/3，人物和贴身挂件保持原比例。换采样后同步核对高清预览的 largeLayers。
- [里恩心光](src/RienHeart.cs) 优先由 [RienShin](src/RienShin.cs) 读取自定义心 3801085814 的 Bus/ShinNative.bytes。戴摘面具均按脚点零偏移、宽高 0.35 定位，30 fps 首轮 180 帧，尾部十帧叠化后接第 67 帧。状态结束回收，缺少素材或不支持半浮点时回退内置 20 帧。与 Furioso 待机墨焰和武器心环分开。
- [三人心光调节页](特效预览/三人心光比例/index.html) 同屏预览维导、瓦伦希娜和里恩。默认零偏移、宽高 0.35，每人一组脚点偏移和宽高，形态共用，数值只保存在浏览器。共用自定义心的 `实验/原版心光/本机数据.js`。重建时先备份移出该页同目录的 `战斗帧.js`，再在该目录运行 `node prepare.cjs` 核对本机订阅和源素材。预览不进正式包。
- 图层改动先用 `node tools/pack_official.mjs temp/新目录` 生成并核对，再整体替换 `resource/战斗/演出/官方图层/`。原采样 150 像素每单位，30 fps。保留裁剪和锚点，普通颜色与加色按预乘结果合成 RGBA，极亮处与网页分层混合可有差别。PNG 保留零行滤波，压缩等级 3、6 逐张取较小值，每块最多 2 MiB。
- 共用特效按所有引用中最晚可播的一帧保留。能收尾的段保留到 end，其余取 join。修改武器池或接续逻辑时，同步核对 [打包器](tools/pack_official.mjs) 的 finish 和 [分块校验](tools/pack_film.py) 的 FINISH。S3-3 兼作普通收尾，不能按大招中途接续点裁切。
- `pwsh -NoProfile -File tools/verify_official.ps1` 核对武器池、受击、落刃和时轴。`py -3.11 -B -X utf8 tools/pack_film.py temp/新打包目录` 核对分块并输出到全新目录。用 `node tools/official_audio.mjs` 按脚本参数重建官方音轨。重建前备份，校验完成后清理自己的临时输出。
- 伙伴摘面具由 [PartnerUnmask](src/RienCinema.cs) 读取 4.1 秒短版，左脸原图按 PositionSide 翻转。脚点用每姿 Anchor 和距顶 450 像素，面具落地后不能按图高重算。假面调查员保留短片，Boss 保留长片。
- 前八槽按 [Rules.Draw](src/Rules.cs) 独立抽取，S10 只用于 Furioso 末槽。与同靶镰刀相接，前段是 S3-1 则从 40/60 秒续，是 S3-3 则从末刀前 0.60 秒续。普通末槽镰刀用完整 S3-3。不要叠旧 17、19、43 前导。
- 断空 [RienRift](src/RienRift.cs) 在穿身前帧末按屏幕左下原点局部取景一次。取景与显示各用对应的靶心和刃线，透明度不参与位移。[CutClock](src/RienTiming.cs) 让错位与宽刃同步，落刃后 0.025 秒开始，0.325 秒完全错开。S3-3 只压缩复原尾段，在收势结束前归位。Cover 只在切片完全显现且目标完整入镜时暂时隐藏原身。复测 Boss 连段换边、震屏、出屏和中断后模型恢复。
- 旧工程用 [烘焙工具](tools/bake.mjs) 与 `resource/weapon-actions.json` 查原片。`sequence.json` 保留 40 条元数据供编辑器、准备与收势。正式演出根目录只留 9 至 12 号通用 `.bin`、音轨 `999.bin`，其他旧分镜已归档。勿用整批旧导出覆盖正式目录。
- 旧 poses 原图全部保留供编辑。[换面切图筛选](tools/get_transition_poses.ps1) 只把 10 号换面用的 8 张嵌入取材插件。无法重建旧 Mono 工程时可用 `pwsh -NoProfile -File tools/pack_pose_source.ps1 -OutputDirectory temp/新目录` 检查并生成候选，备份核验后再替换 `plugins/RienPartner.dll`。这个 DLL 仅供正式构建取材，不能在旧客户端直接运行。
- 两种形态只换人物，墨焰共用 `ready-mask.frames`。由分镜 12 的 Spine 05 六轨分别错开接缝，前后层各 360×216，保留原 PNG。30 fps 正放 0..108，背烟消散不混回待机，124..132 只用于戴面冲步。墨焰锚点始终为 (426,369)，分镜 11 的人物仍用横坐标 520。核对连续三圈、换边、终局等待和两种冲步。
- [pack_film](tools/pack_film.py) 将 `official-*.part` 输出到打包根目录。构建自动收集这些文件以及共用 RIX2 分块。[OfficialParts](src/RienPlayback.cs) 每次行动只缓存最近六块，后台预读字节流，主线程解码贴图。独立特效到期释放贴图，透明间隔继续复用，人物保留到换手或收势，中断统一清理。双阶段贴图按各自 form 查，部分 1348 挂件复用 1347。
- [RoofMedia](src/RienRoofMedia.cs) 只在 RIENBOSS 的 Install 前缀申请一次保护，跨阶段保留到终幕结束、卸载或重开。占用冲突时跳过媒体接管，旧框架无接口时沿用原流程。联调时一起检查框架和自定义背景版本。
- 本机旧版恢复资料见 `E:\lim\里恩演出归档\切换官方前-2026-12-27-0923\README.md`。归档与模组目录分开，保留编辑器引用的 `.vfx.json` 与工具。不要整目录覆盖并行开发的其他功能。
- 战前对白按 S950B 实际编号匹配。开场沿用房间音乐，转战斗换 SAIKAI。音轨受技能起手和武器接触分别驱动，盘点用 [里恩配音时间表](里恩配音时间表.md)。
- [Sound.Official](src/RienAudio.cs) 按原始秒数播放 `999.bin` 的音效与战斗短声。每次行动独立的 [InkMix](src/RienMoves.cs) 去除换手后同速零秒重声。原换手与官方墨响共用间隔计数，密集时分别用 70% → 22.5% → 15% 和 100% → 62% → 46%，1 至 1.92 秒平滑恢复。保留独立打击声和非零秒音效。
- [屋顶开场](src/RienRoof.cs) 在 4.0.1 通过五参 `BattleFightContent.InstallAsync` 的 `NoteRetry` 申请[演出保护](src/RienRoofMedia.cs)。首次入战和重开均直接走异步入口。仅在未登记时由 `OpenRoof` 补登记，已有其他演出时让行。换包要重采回调，检查 `bind.tsv` 的 `InstallAsync`。日志应从“命定之战预载完成”走到“镜头已接入屋顶图层”和“命定之战接管”，再核对摘面与终局。
