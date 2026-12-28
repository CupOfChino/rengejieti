# 维吉尔模组协作说明

## 当前唯一生效基线

本模组负责维吉里乌斯常态、血之洗礼、蜚蠊皇帝和「那一天，突然.....」。素材目录与独立试战沿用「生死局」。使用[框架本地开发候选](../巴士战斗框架/IL2CPP/Workshop/README.md#维吉尔本地开发候选)，业务 DLL 不能单独装入游戏。正式剧本仅开放维导助战，单名皇帝，固定拼点。正式胜利解锁伙伴，独立试战仅供练习。调查员选模型不检查通关，选齐职业和专属遭遇后开启战斗联动。实机验收和工坊发布待做。安瓿细则待定。

拇指大厅保留原助战、行动槽、鲜血屏障和救援逻辑。两边独立取材。公共状态、加载和构建由框架负责人维护，按[协作规则](../../AGENTS.md)交接。新战斗编号先查[模组清单](../../docs/模组清单.md)。
维导的心 887433 用 [Film.Stance](src/Film.cs) 各自持有[双层心光](../../tools/shared/GuideShin.cs)，从本模组 DLL 同目录读取 `ShinNative.bytes`。常态跟随主体，绽放与格挡按 RestBody 排序，前层高于披风。非荆棘分镜临时隐藏，两阶段均以原脚点为准，偏移为零，宽高各 0.35。旧 glow 帧仅供离线分镜工具使用。

## 目录与入口地图

- [正式剧本](Project_Depersonal/Assets/Resources/Config/GameModules/VERGIL945/ModuleForm.txt)从准备房 VG945DUSTPIT 的「开始接待」进入。菜单分流见 [Trial.cs](src/Trial.cs)，[Reception.cs](src/Reception.cs) 依次播放吞噬、进入 VG945EMPEROR、记录胜利并自动存档、播放连携、提交普通通关。读到战后标记时仅显示「完成接待」，不重复战斗和连携。失败、中断、技术异常不得写结局。

- [调查员入口](src/Investigator.cs) 由 Plugin.Awake 和 OnDestroy 管理。建卡索引 886531，模型 `vg945_investigator_v1`。仅自建英雄使用，伙伴与助战仍用 `vg945_guide`。近战和空手走短刀直刺，射击不触发。
- [建卡联动](src/Identity.cs)要求模型、职业「收尾人」886532 和专属遭遇「猩红视线」886533。职业只提高调查技能的分配上限至90。遭遇仅是标记，换模型清掉，入库或重建人物时换为含正式视线 887413 在内的七项伙伴特质。已转换角色由模型、职业与初始视线、向导共同识别。保留原编号、属性、神话栏及调查员人数判定。
- [短剑与入本](src/Gear.cs)覆盖 EnterModule 和 GameWorld.Install，原生技能表初始化后补齐九招和绽放行动。助战用初始武器栏，伙伴用第一档神话投影，联动调查员直接领实物。只补缺，优先查已装备和背包，换下的双槽武器回背包。Item 和 MythicalItem 共用 887410，实物保留 `IsCantDisboard`、属性 3 和 6、`Bus.NoMythicalSettlement`，伙伴 887420 由 CreateProfile 注册投影锁。图标 1005 的两份尺寸和来源见[短剑素材](设计/超高温罗马短剑/图标说明.md)。
- [试演页](设计/常态调查员/维导试演.html)直接读取[游戏帧表](resource/vfx/vergilius/investigator/animation.bytes)。[Spine 3.8.75 工程](设计/常态调查员/源工程/Vergilius.spine)含走跑循环、起停、闪避、倒地。原图优先查常态 vg945_guide 和 [poses](resource/vfx/vergilius/poses)，手与短刀分件来自 400012_VergiliusAppearance 的 Vergilius_idle.png。短刀、衣摆放在双腿后，近手留在口袋，原画已朝右。

- [角色与技能表](Project_Depersonal/Assets/Resources/Config/Game)使用 8874xx。助战 887400 初始330血，伙伴 887420 初始20血且默认未解锁。常态 887401～405，绽放 887406～409，短剑 887410，伙伴行动 887419，形态、盲血、心依次为 887431～433。887441、887442 仅作手牌绑定键。
- [入口与菜单](src/Plugin.cs)以角色实例选择牌组，禁止给伙伴 ID 绑定固定牌组。[试战与战斗判定](src/Trial.cs)检查单机、剧本和场景。`VG945TRIAL` 从 `VG945LOBBY` 进入 `VG945ARENA`，演练敌人 887480 使用 887481「皇帝的拳」。维导三槽，敌方槽数为其他存活友方槽数加三。排招、威力、容量和骰面见 [Rules.cs](src/Rules.cs)。两招三技能各入池一次，常态和绽放的手牌互不继承。旧槽、重复上次行动和技能按钮都要检查形态。
- [回合与变身](src/Turns.cs)在生死局第3回合选招前自动绽放助战。伙伴执行变身行动成功后才切换并置灰，战斗结束清理。伙伴和联动调查员的向导 887421 每回合给全队恢复2精神值（CurrentSan），血幕 887422 给自身60、其他人10层。拼点战中，从第1回合起在 `BeforeRoundStart` 将所有存活友方各自重置到600层，含助战、伙伴、调查员与召唤物，不随人数变化。沿用 `BattleSupport.ResetBarrier`，不累加。
- [逐段结算](src/Strike.cs)使用框架公共屏障、装置和伤害接口，视线反击不抽牌。燃烧先削虫甲，再计算上限与短剑溢出。截除按原段号从0起。单目标时四招按容量差额外增伤20%、30%、40%、30%。分镜与独立音轨见 [Film.cs](src/Film.cs)、[Track.cs](src/Track.cs)，按战斗结束和重开释放。
- [群攻选人](src/AreaTargets.cs)在普通战斗点人，开启拼点后可点敌方槽。确认时按速度从低到高补副目标，同速随机。显式抢线要求快过发起者。正式「瞄准心脏」与「葬礼」排好后双方各用 `BattleClash.SetPrimary` 指定对方槽并传 `locked:true`。仍能出手的红绿币保持原范围，不能因拼输排除副目标。见[群攻对拼提案](设计/血之洗礼/转译草案.md#群攻对拼提案)。
- [偏离命运与向导](src/Story.cs)限定剧情助战。助战阵亡或入场调查员全部阵亡会败北，同归于尽也判负。助战免疫原版混乱及震颤混乱，伙伴正常受影响。两版受击都在公共屏障抵扣前触发姿势，常态 `guard`、绽放 `ego-brace`。
- [结局与伙伴](src/Story.cs)使用 [Rules.cs](src/Rules.cs) 预留的皇帝角色 887450、剧本 `VERGIL945`，首版仅写入助战胜利 `VG945_GUIDED_WIN`。保留 `VG945_SOLO_WIN` 的读取兼容，不创建对应入口。正式结局写入 `ModuleEndingData`，`IsReal=true`。大厅添加结局和刷新伙伴库时检查已记录结局，调用原生 `UnlockPartner(887420)`。保持默认锁定，`PartnerData.EndingKeys` 只管经历。
- [血之洗礼设计稿](设计/血之洗礼/转译草案.md)与[双语审阅页](设计/血之洗礼/技能审阅.html)与技能表共用四招和短剑的词条来源。按 9-45 取容量 3、4、5、4，分别打 3、3、3、5 段。望写明层数与本招总收益。对抗早于本招自流血，只有前两招末段能即时引爆。
- [九招对照](设计/血之洗礼/维导九招对照.html)与[决胜对拼](设计/血之洗礼/决胜对拼.html)共用[生死局拼点](设计/血之洗礼/生死局拼点.js)的 `moves`、`foes`、`guide`。前者左栏是常规技能表快照，887401～409 改表后同步。右栏按[生死局定稿](设计/血之洗礼/转译草案.md#生死局拼点)读取 9-45 威力，保留本模组正面率、伤害倍率和命中效果。预设威力不再加 DB。试战用 [Rules.cs](src/Rules.cs) 的 `BasePower`、`FacePower`、`CoinChanceBonus`。正式决胜使用二阶段第 4 组，待实机验收。
- [生死局技能速查](设计/血之洗礼/生死局技能速查.html)在浏览器本地打开。双方威力共用 `生死局拼点.js`，常态三招群攻的容量按 `Rules.Capacity`。排招或效果变更时核对该页的 `rounds`、`opening`、`enraged`、`gs`、`es`、`caps` 和 `colors`。页内只试算首次交锋，不写入游戏。
- 决胜对拼的 `plan`、`cuts`、`belongs` 按原段号跳过碎掉普通币的动作、特效、命中与附效，红币退拼保留攻击，先碎第 I 枚是演练假设。网页内嵌穿刺、葬礼及皇帝 01/09 分镜，场景与受击取本机素材库。[血幕试算](设计/血之洗礼/决胜对拼.html#survival)用 `withstand` 和 `sequence` 逐段扣盾，溢出等量扣血。游戏内按[框架拼点](../巴士战斗框架/接口手册.md#按战斗启用拼点)配对。`Strike.Clash` 复用已付费的出手，后动槽用 `BattleClash.Consumed` 避免重复付费或结算。`Film.Play` 从剩余首段的起手切入。
- 作者设定一阶段先用低对抗小招留力，等玩家苦撑时再用「闭嘴」压制师徒、破30层预知眼。斗殴90也未必能破眼。[三人伤害对照](设计/血之洗礼/三人伤害对照.html)比较助战维导与两位伙伴的单次出招。四招使用时按容量每少1个实际目标增伤10%。心使技能对敌施加的燃烧、流血各+1，原生燃烧最多保留5层。
- 仅「溺死于血中」与「葬礼」给原本施加流血的命中段补1燃烧。三技能基础每段2燃烧、2流血，末骰1d8。葬礼基础每段1燃烧，流血1/1/2/2/2，后三骰1d8、1d10、1d10。导出写基础量，试算再计心。改后同步核对两张网页和设计稿表格。
- 超高温罗马短剑的命中附效限短剑攻击。两形态的技能施加燃烧时，计心、排除拦截后补到5层。溢出部分同一招按目标跨段累计，每2层转1层高温装置，收招只清余数。装置用公共 97264029，回合末按总层数统一向上取整。查两页的 `heatLedger` 与 `heatLoss`，三技能有心且起手4燃烧时逐段转1、1、2层。
- [血刃反击](分镜工程/反击/血刃反击.vfx.json)是绽放后闪避成功的单次反击，常态仍用「灼热切割」。取「内出血」第 III 段离刃和1d6，完整 DB，半伤向上取整。命中原攻击者施加1层流血，心不加层，虫甲可挡。不要调用整招、付费、引爆流血或叠燃烧。
- [盲血独立分镜](分镜工程/状态/01-盲血.vfx.json)复用 `vg-ego-spine` 的24帧，锚在受术者脚下。在回合末有伤害时每人只播一次。不要用葬礼的坠枪和留刺替代，也不要另发命中。原技能分镜保留。
- 「溺死于血中」II、「葬礼」III 命中叠血后算盲血。回合末每名持有者先结算流血×盲血（整笔至多15点），再额外触发1次原生流血。下一回合先结算原有流血再转盲血。见[给猫猫的补充建议](设计/血之洗礼/给猫猫的改编指南补充建议.md)。导出词条用独立编号，避免复用旧助战状态。

- [本模组入口](README.md)和[本地预览](tools/preview.cjs)使用仓库编辑器前端。[素材解析](tools/materials.cjs)从本模组读取短刀、心和受击靶。素材表在 [materials.json](resource/vfx/vergilius/materials.json)，常态、二阶段和皇帝共用一张表。
- [常态模型](Project_Depersonal/Assets/Resources/Config/Game/RoleModel/vg945_guide.txt)和[贴图索引](Project_Depersonal/Assets/Resources/Config/InternalConfigure.txt)只使用 vg945_ 前缀。技能图标按 9-45 页面 60px-999901～999909 排列。变身行动和形态分别用本机素材库 _状态图标 下的 Ego_Common 和 ActivatedEgoPassive，盲血用 BloodBranch。技能图标注册到 1006，状态到 1007。常态预览沿用 885401～885405 文件名配对 resource/vfx 与 resource/skill-audio，运行时使用 887401～887405。原助战的五个代码文件、表和双语文本在[常态参考](参考/常态助战)，仅供查阅，不能直接编译或装入新模组。
- [虫甲计算](src/EmperorShell.cs)和[游戏回调](src/Carapace.cs)供「拼点试战 · 防御害虫」和正式皇帝共用。防御害虫 887434、披风 887435 分开保存，回合初每虫40盾。拦截外来负面，余量穿透。放行指令 886153、威力降低 97264009 和自身机制。破甲窗口结束后清负面，转阶段不补当轮护盾。
- [皇帝规则](src/EmperorRules.cs)供 [生成器](tools/emperor.cjs)和[技能结算](src/EmperorStrike.cs)共用。战斗限定 `VERGIL945 / VG945EMPEROR` 的敌人 887450，十招 887451～460、七特质 887461～467、攻击害虫 887436、麻痹 887437。判定和白名单见[皇帝战规则](设计/血之洗礼/转译草案.md#皇帝战规则)。
- [皇帝回合与选槽](src/Emperor.cs)由 `GuidePlan` 在 `BattleBaseAI.OnSelectAction` 调度，保留空原生行动表。正式战读取 `Rules.Plan`、`EmperorRules.Plan`，独立试战用 `Rules.TrialPlan`。一阶段开场 1→2→3，随后循环 4→2→3。震怒当轮回满虫甲，不改招、不补盾。下一轮起循环二阶段 1～4，重新计算虫甲衰减。超出表长的槽重复末招。
- [配对优先级](src/EncounterOrder.cs)与[抢线接入](src/EncounterPairing.cs)按皇帝实例记录本轮双方 AI 槽。皇帝全部默认指向助战，普通配对只锁助战侧，避免高速助战参与玩家竞抢。决胜双锁，跳过已抢槽和盾，未接绿币先分小招，其他按固有上限降序。未接的盾由 `Defend` 单独摆姿势，减伤仍跟蓝线走。选槽、改选与撤销后重配，首次攻击时固定。预览不扣费。
- [技能效果分页](src/ForecastPages.cs)读取当前语言的 `NormalDesc` 和 `EffectDesc`。两栏各 10 行，按未缩放时间每 5 秒各翻一页，换槽从头开始。保留骰段，红线匹配原句，反红的动态威力放在关键词内。状态写作 `[[buff:103]]<color=#E76160>流血</color>`，图标与名称一起换行。[皇帝表生成器](tools/emperor.cjs)同步标记中英文本。修改后运行 [Test-Forecast.ps1](tests/Test-Forecast.ps1) 和 [check-emperor.cjs](tests/check-emperor.cjs)。
- [关键词栏](src/ForecastTerms.cs)按技能表 `BuffsLink` 与正文状态标记合并去重，通过 `BuffFactory` 取当前语言的名称、说明和图标。每 5 秒独立翻页，短词条可同屏，长词条不递归展开。截除对红币的实时加成固定在底部。[特质](src/Plugin.cs)通过框架 `TraitPages` 展开关联状态。生成表时须连同 `BuffsLink` 同步到正式表，只换 `InputText` 会漏掉原生详情。技能、特质和状态都要核对双语编号。
- [罪孽预设](src/SkillStyles.cs)按本地 9-45 登记 `SkillSins`，保留 `Skills` 的原攻击和警告等级，不再写 `SkillColors`。皇帝的盾仅登记 Normal，蓝色指向箭头独立。拼点面板用 `BusApi.TrySkillColor` 读最终色，技能效果标题用 `SetSkillHeadingBadge` 读取或清空警告。框等级、警告和硬币各自独立。构建需引用含 `SkillSins` 的框架。
- 悬停技能图读 `GetIcon`，换页或移出时丢弃旧回调。攻击害虫、防御害虫、麻痹在 `Texture/BuffIcon` 对应 `vg945_swarm`、`vg945_shell`、`vg945_paralysis`。心 887433 使用自定义心原图的本地副本 `vg945_heart`，均在 `InternalConfigure` 的 1007 注册。离线样张中流血、燃烧使用简述并借用里恩、瓦伦希娜的本地预览图，游戏中读取原生状态。装饰图集由 `node tools/forecast-art.cjs temp/forecast.png` 生成。预览资源在 `resource/vfx/vergilius/field`，4、5、6、11 格使用用户提供的 `coin.png`、`coin-red.png`、`coin-sever.png`、`weight.png` 原图。
- [拼点悬停](src/ForecastView.cs)仅在正式战和试战选招时显示鼠标所在槽的一组对拼，移出隐藏。当前配对取 `PreviewOpponent`，可接的敌槽显示试接。决胜双锁只看实际对手，单方或空盾不报胜率。维导用 `Strike.Preview`，普通近战用 `ClashDamage.PreviewMelee`，统一套 `AdjustPower`。[胜率分档](src/ForecastCard.cs)按整招拼赢概率判断。左右增伤显示技能与心的当前加成，未计后续出手、独立段落和额外状态结算。
- [决胜承伤试算](设计/血之洗礼/决胜对拼.html#heart)按原段号判断未碎命中。逐段扣盾、结算真伤和救援，维导拼输仍可幸存。在本模组目录运行 `node tests/check-heart.cjs` 验证承伤，`node tests/check-targets.cjs` 验证[群攻选槽](设计/血之洗礼/群攻选槽.html)，`pwsh -NoProfile -File tests/Test-BarrierPriority.ps1` 取实际回合逻辑核对每名受盾者按本轮最高发放值重置。
- 剧情和技能查本地 Wiki 的[主线战斗 9-45](../../巴士本地wiki/主线战斗9-45%20-%20边狱公司中文维基%20-%20灰机wiki.html)和[蜚蠊皇帝](../../巴士本地wiki/蜚蠊皇帝%20-%20边狱公司中文维基%20-%20灰机wiki.html)。动作以本机 video 原片和 E:/lim/_save/素材库 为准。玩家已确认的演出取舍优先。模型原图见 _NPC与敌人/SD/1339_Gregor_EmperorAppearance 和 400012_Vergilius_EgoAppearance。
- [绽放待机](video/维吉里乌斯-血之洗礼-待机.mp4)由 `Film.Tick` 分层绘制身体和披风，共用脚点 (248,455) 和朝向。`Rules.Breath` 每 2.8 秒纵向起伏 1.9%，`RestFrame` 和 `RestTile` 以每秒 21 帧读取 [82 帧图集](resource/vfx/vergilius/idle/ego-mantle.png)。肩甲固定，后摆分八节错开回摆，血珠离开布边后独立落地。架刀和出招时隐藏待机层，退场或重开时回收。
- [披风生成器](tools/vergilius-ego/idle.cjs)使用 `poses/ego-idle.png`。在模组目录设置 `$env:NODE_PATH=(Resolve-Path 'temp/node_modules').ProviderPath`，执行 `node tools/vergilius-ego/idle.cjs temp/待机图集`，输出目录须为新目录。变身末镜继续使用 `baptism-drip`，待机图集已包含滴血，避免重复叠加。
- [绽放走跑](设计/血之洗礼/走跑/绽放试演.html)供外部操控使用，随 `resource/vfx/vergilius/ego-move` 打包。`Film` 继续播放战斗待机，`Investigator` 继续读取常态帧。原画取 `poses/ego-idle.png` 与 `ego-run.png`，在[走跑工具](tools/vergilius-ego/stride)里由 `layers.cjs` 分离身体、血刃和披风，`cloth.cjs` 让整片披风绕肩随脚步一起起落，胸前血带同拍。起跑和收步渐变后摆宽度，避免分段波浪或换姿突然伸缩。`stride.cjs` 复用常态腿骨并让血珠脱离衣摆。
- [动作表](resource/vfx/vergilius/ego-move/index.json)路径相对表文件。`walk` 每秒 30 帧、`run` 每秒 24 帧，先播对应 `_start`，循环时首帧与起步末帧重合，松键播 `_end` 后接 `idle`。按图片左上角起算的 `(x,y)` 对齐脚点，原图朝右，朝左绕脚点镜像。`speed` 是原图像素每秒。移动帧已含滴血，静止时另读 `../idle/ego-mantle.png` 的躯干和披风两层。`animation.bytes` 仅列六段移动，沿用常态每秒 120 刻的格式。
- 使用下方画布依赖，在本模组执行 `node tools/vergilius-ego/stride/build.cjs temp/绽放动作` 和 `node tests/check-ego-stride.cjs temp/绽放动作`。确认后替换 `ego-move`，再执行 `node tests/check-ego-stride.cjs` 复核。`node tools/vergilius-ego/stride/preview.cjs temp/绽放预览` 读取成品，将输出的 HTML 和 GIF 放回 `设计/血之洗礼/走跑`，只更新页面可加 `--page-only`。
- [维导变身](分镜工程/维吉里乌斯变身/绽放EGO-血之洗礼.vfx.json)由形态切换播放。[皇帝十招](分镜工程/蟑螂皇帝/技能)仍是独立分镜。看[原件与实装同屏](分镜工程/蟑螂皇帝/原件与现版/index.html)核对技能表，用[素材索引](分镜工程/蟑螂皇帝/素材索引.html)对照原片与实装，再查[招式清单](分镜工程/蟑螂皇帝/招式清单.md)里的技能 ID、台词、战前吞噬与战后连携。皇帝动作、脚点在 [kaiser-art.cjs](tools/story945/kaiser-art.cjs)，时序在 [kaiser.cjs](tools/story945/kaiser.cjs)。`skill1～5` 是共用姿势组。`ke-` 由本模组维导素材表注册，编辑器动作前缀为 `vg_ke-`，特效为 `vg-ke-`。攻击害虫跟随受害者，不能并入维导特效。
- 9-45 的 [DustPit 背景](src/DustPitScene.cs)与地面虫群共用世界坐标，仅正式皇帝战启用。[战场对照](分镜工程/蟑螂皇帝/战场对照.html)与[战场与常驻效果](分镜工程/蟑螂皇帝/招式清单.md#战场与常驻效果)收录原片定位和素材出处。更新 field/dustpit.png 时同步场景图 vg945_dustpit.png。
- [Field](src/Field.cs)管理常驻效果，[FieldMotion](src/FieldMotion.cs)计算位置、层数分档和消散。防御虫只读现有虫甲，`Closed` 期间保留上次显示，禁止渲染时调用会推进回合的 `Carapace()`。攻击虫随受害者移动。血幕在维导发盾成功后登记，按受盾者的鲜血屏障余量显示，也适用于其他战斗。
- [变身时序](tools/story945/baptism.cjs)对应战中片第 4058 帧起的 273 帧。举刀近景、横切急拉远，披风显露后推近定格。独立语音 `9SV-BAT10-08` 从 1.558 秒起播，成片第 48 帧起字幕。沿用「望血斩」的 `drawClot` 在胸腹成球，`baptism-beads` 浮起后分批回聚，画在血团下方。换装时从中心破开，保留两侧背景和披风下摆滴血。不要再加整屏红幕或尾巴。
- [战前吞噬](video/生死局-战前吞噬.mp4)和[收尾连携](video/生死局-收尾连携.mp4)更新后，分别同步到 resource/vfx/vergilius/reception 下的 feast.mp4、duet.mp4。[ReceptionFilm.cs](src/ReceptionFilm.cs) 通过 VideoPlayer 播放，空格跳过，解码异常放行。[时序](分镜工程/蟑螂皇帝/剧情/时序.json)对应 feast.cjs 的咬合、[duet.cjs](tools/story945/duet.cjs) 的交错打击和 lance.cjs 的血枪收尾。
- 罗佳冰斧按 `duet` 的帧号调速。第 150 帧离手，159 帧出画。希斯克利夫打完后，镜头第 365 帧跟上斧头（`spin`），380 帧越过斧头（`overtake`），397 帧切入最后一击（`dive`）。刃尖在第 406 帧命中（`iceHit`），432 帧接冰晶贯穿。调追镜时保留这两个落点和台词时间。
- 三段过场均不内置音乐。维导变身和连携保留语音字幕，战前只用皇帝拟声。[声音表](分镜工程/蟑螂皇帝/剧情/声音.json)记录起点和音量。准备房与战场的 Auido.DefaultAudio 共用 [vg945_duel.ogg](Project_Depersonal/Assets/Resources/Audio/BGM/vg945_duel.ogg)，由游戏控制音乐。本地源为用户提供的《无割舍者》蜚蠊皇帝 MP3，转 44.1 kHz 双声道 Vorbis 时降 5 dB。勿在过场重复播放配乐或成片中的语音。
- [皇帝原件与现版同屏](分镜工程/蟑螂皇帝/原件与现版/index.html)从 `E:/lim/五人战斗特效/Four` 的 G1339 读取 23 个攻击段、三段拼点与一段胜出。右侧从 `resource/skills` 读取 887451～887460，左侧默认在同一套动作上按原始倍率试装原件。盾为默认防御，单看现版。[动作映射](分镜工程/蟑螂皇帝/原件与现版/动作映射.js)按 `kaiser.cjs` 取灰底实录，截除第二段对第 56 帧反拔。原件 29 个伤害标记不能直接换算成现版主击数。
- [维导原件与现版同屏](分镜工程/原件与现版/index.html)只读常态五招、血之洗礼四招和变身。实录看 `video/维导参考视频.mp4`，分段秒数查 `E:/lim/五人战斗特效/Four`，现版以 `resource/skills` 下 887401～887409、887419 的 JSON 为准。[动作映射](分镜工程/原件与现版/动作映射.js)将原表候选与按姿势试挂分开，常态第四招末点只收势，变身单看现版。试挂与实战分离，不能据此改伤害或推断固定连播。
- [血之洗礼四招](分镜工程/维吉里乌斯二阶段) 用[维吉尔分镜](打开维吉尔分镜.cmd)预览，按顺序对应 887406～887409。[视频字幕](https://www.bilibili.com/video/BV1Gmb26ZEbt/?t=79)与本机 `Skills_Assist-a1c9p3.json` 的 `40001206～09` 对应，命中数依次为 3、3、3、5。名称见[分镜生成器](tools/vergilius-ego/boards.mjs)的 `names`。人物原帧取自 `400012_Vergilius_EgoAppearance`，脚点、武器挂点和特效序列见[维吉里乌斯素材表](resource/vfx/vergilius/materials.json)的 `ego-` 项。浏览器中用[血色特效](tools/vergilius-ego/blood-art.mjs)的 `bloodArt().render(名称, 从零开始的帧号)` 得到 PNG 的 Base64 内容。
- [时间轴和原声](tools/vergilius-ego/sound.mjs) 里的 `reels` 使用本机 `video/维导参考视频.mp4` 的 30 帧原始帧号，`from` 包含、`to` 不包含。`hits` 对应攻击命中，`cuts` 是独立的声音切点。后段音效提前一帧进入，和前段做互补淡化。重切时让 `FFMPEG` 指向可执行文件，在模组目录运行 `node tools/vergilius-ego/sound.mjs temp/重切音频`，输出目录需尚不存在。素材在 `resource/sound/维吉里乌斯/血之洗礼`，改名或挪动后需同步更新编辑器的声音键。

## 高频构建与验证流程

在模组根执行 `node tests/check-reception.cjs`，可追加开发包条目或挂载后的框架根目录。检查正式表、试战隔离、场景、配乐、成片和头像。执行 `pwsh -NoProfile -File tests/Test-Reception.ps1` 用替身检查重复点击、中断、胜利顺序与读档。挂载脚本将 Project_Depersonal 合并至框架根，维吉尔的 resource 与业务 DLL 在 Bus/ClashTrial，调查员图片由 Investigator.Start 区分两种目录。

试战联调先跑框架 `tests/Test-CoinClash.ps1` 和本模组 `tests/check.ps1`。用同批开发包测试单持近战、第三回合变身、逃跑重进、战胜后重进，检查重复结算和屏障。试战不调用正式结局。用 Steam 订阅测试时，参见[框架本机试战与还原说明](../巴士战斗框架/AI协作文档.md#四各模块关键避坑点)。

### 技能与游戏接口

在本模组目录用 PowerShell 7 串行执行，输出目录均需为新目录。只读框架已有候选和当前生效的游戏程序集。

- 用 `node tools/skills.cjs temp/生成表` 生成49张表、102条双语词条和22份分镜及音轨索引。建卡职业与遭遇的中文回退见 [Identity.cs](src/Identity.cs)，英文随 [skills.cjs](tools/skills.cjs) 生成。确认差异后更新 Project_Depersonal 与 resource/skills 对应文件。勿覆盖 RoleModel、InternalConfigure 或手调分镜。正式表检查用 `./tests/check.ps1 -Stage . -Work temp/规则`，新稿用 `-Stage temp/生成表`。
- 皇帝技能、特质和状态改 [emperor.cjs](tools/emperor.cjs)，段号用 `[[stage:I]]` 等徽标，状态全名与图标由词表生成。「瞄准心脏」首行只写 `[不可改变拼点目标]`。修改中英文重点句时核对 [ForecastPages.IsKey](src/ForecastPages.cs)，用 `pwsh -NoProfile -File tests/Test-Forecast.ps1 -Stage temp/生成表` 检查翻页、下划线与图标。
- 皇帝离线检查依次运行 `pwsh -NoProfile -File tests/Test-Carapace.ps1`、`pwsh -NoProfile -File tests/Test-Emperor.ps1`、`pwsh -NoProfile -File tests/Test-EmperorHits.ps1`、`node tests/check-emperor.cjs`。最后一项可追加生成目录。逐段测试以轻量对象承接游戏调用，屏障、救援、法术回调和镜头仍需进游戏验证。
- 排招与抢线依次运行 `pwsh -NoProfile -File tests/Test-EncounterOrder.ps1` 和 `pwsh -NoProfile -File tests/Test-EncounterFlow.ps1`。前者枚举组合，后者只读加载框架的 `BattleClash` 与 `CoinClash`，以模拟角色验证双向出手、改选撤销、跳盾与决胜。实机另验 NPC 多槽、点击槽图标和箭头重绘。
- [悬停演示](设计/血之洗礼/拼点悬停.html)和[样张](设计/血之洗礼/拼点胜率预览.png)共用 [ForecastPanel](src/ForecastPanel.cs) 绘制列表。运行 `pwsh -NoProfile -File tests/Test-Forecast.ps1 -Sample temp/样张.json`，再按分镜画布依赖运行 `node tools/forecast-review.cjs temp/样张.json temp/预览.png temp/预览.html`，复核后放入设计/血之洗礼以便网页读取相对背景。实机另验双向悬停、换槽、快速移出和原生说明框遮挡。
- `$candidate` 指向框架 temp 中含 api、rules 和 pack 的有效工坊候选，`$managed` 指向该版本编译引用目录。运行 `./tools/check-game.ps1 -Candidate $candidate -Managed $managed -Output temp/编译`，再运行 `./tests/targets.ps1 -Candidate $candidate -Dll temp/编译/Vergil945.dll`。只验证单模块及方法签名。开发候选最小组合为同批框架和 `ttrpg.vergil945`，试战的三槽助战及皇帝配对需启用多行动槽。修改代码后由框架负责人用 `-WithVergil945` 重建，核对 `check/refs.csv` 和框架最终回调表。
- 建卡检查用 `pwsh -NoProfile -File ./tests/check-investigator.ps1 -Candidate $candidate -Assembly temp/编译/Vergil945.dll`，可加 `-Package` 指向维吉尔条目根目录。核对二十个建卡与动作入口、八种组合、标记替换、二十组动作、技能补齐、满槽穿戴回退、伙伴投影锁、结算标签与卸载。实机需按现有开发候选流程重建，再查短距离启停和面向。
- 常态调查员以 [分件](tools/investigator/parts.cjs)和[关节时序](tools/investigator/motion.cjs)为源，工程和帧图分别用 `node tools/investigator/spine.cjs temp/工程`、`node tools/investigator/build.cjs temp/动作` 输出到新目录。把工程 JSON 用 Spine 3.8.75 导入，再导出 JSON 交给 `node tests/check-spine.cjs <回读文件>`。手改 .spine 后须同步关节时序或单独保留手改版本。
- 核对后替换 resource/vfx/vergilius/investigator，保留原常态角色表与贴图。用 `node tools/investigator/preview.cjs temp/预览 resource/vfx/vergilius/investigator 设计/常态调查员` 重建试演页和走跑动图。页面按最终位置引用游戏帧，随模组目录一起移动。打包沿用现有 resource/vfx/vergilius 与 Project_Depersonal 两个目录。
- 接入时插件类型为 `Vergil945.Plugin`，标识 `ttrpg.vergil945`。保留 LateUpdate 和 tools/CurrentGame.cs，带上 Project_Depersonal、resource/skills、resource/vfx/vergilius、resource/sound 下的维吉里乌斯和生死局/维吉里乌斯。正式包无需本机视频。
- 实机集中验收职业与标记入库、进本与读档的短剑、伙伴投影锁、结算页排除、助战第2至3回合切换、伙伴取消与实际使用、变身后行动置灰、旧槽与重复出手、两种三技能、闪避反击、同场屏障与回合恢复、重开回到常态。复测拉线、助战同归于尽、两段短片完整播放与跳过、音乐切场、正式首通解锁和战后读档。默认解锁须保持关闭。

### 分镜与原声

1. 以本模组为工作目录。Node 22.12+ 下运行 `node tools/preview.cjs --check` 核验 22 份工程、动作和音效。双击[打开维吉尔分镜.cmd](打开维吉尔分镜.cmd)可切换各招、变身、盲血和反击。此入口只读源工程，改动用「保存工程」另存。仓库默认入口仍用于拇指大厅。
   - 清理 `temp/皇帝同屏缓存` 或更新现版后，运行 `node 分镜工程/蟑螂皇帝/原件与现版/准备预览.cjs`。皇帝原件读 `E:/lim/皇帝特效高清` 根目录及 `修边` 下的 `图层`。重采用各自的 `plan.json` 交给 `FiveFx` 的 `FxCapture.Run`，输出到 `可删除-采样中间文件/native` 和 `可删除-采样中间文件/修边/native`，再按[整理分层](分镜工程/蟑螂皇帝/原件与现版/整理分层.cjs)分别无参数和加 `--refine` 转换。保留第九招 `board.steps` 的后段换姿，只有第九招可在左侧试装时叠加四刺的自制受击光。
   - 现版分镜修改或清理 `temp/维导同屏缓存` 后，运行 `node 分镜工程/原件与现版/准备预览.cjs` 再打开同屏页。原件依赖 `E:/lim/维导特效高清` 下各套 `图层`，仅重采时用 `E:/Unity/Projects/FiveFx` 的 `FxCapture.Run` 分别读取根目录、`修边`、`终采` 的 `plan.json`，输出至各自 `native`，再依次运行 `整理分层.cjs`（无参数、`--refine`、`--wide`）。重采写入新目录，核对后再切换。[原件图层](分镜工程/原件与现版/原件图层.js)控制来源、脚点、朝向与分层。
2. 仅重画时需要画布库。在本目录运行 `npm install --prefix temp --no-save --no-package-lock --no-audit --no-fund --ignore-scripts @napi-rs/canvas@1.2.1`，PowerShell 设置 `$env:NODE_PATH="$PWD/temp/node_modules"`。可执行文件不在 PATH 时设置 FFMPEG 指向 ffmpeg.exe。单线程依序跑，输出到各自的新目录。
3. 运行 `node tools/story945/check-story.cjs` 核对两部剧情和变身的声音及帧数。变身和连携台词外静音，战前仅拟声。音轨配置和媒体跟随本模组，分镜音源键保留旧库名以兼容手调工程。
4. 二阶段运行 `node tools/vergilius-ego/check.mjs` 核对四份工程、脚点、命中、声音、衔接与贴图。重排时用 `node tools/vergilius-ego/boards.mjs temp/血之洗礼复排` 输出到新目录，再把同一目录传给 `check.mjs`，对照手调工程。编辑器逐一打开、保存再读回，检查四招命中 3、3、3、5 次，留刃时仅目标颤动，收招后靶子回位。
5. [战场常驻效果预览](video/生死局-战场常驻效果.mp4)使用离线站位示意。运行 `pwsh -NoProfile -File tests/Test-Field.ps1 -Trace temp/场景.bin` 导出绘制数据，再用 `node tools/story945/field-review.cjs temp/场景.bin temp/预览.mp4` 复查。重画透明图集用 `node tools/story945/field.cjs temp/field.png`，确认后替换 `resource/vfx/vergilius/field/field.png`。两个 Node 脚本都需指定新输出文件。

5. [生死局工具](tools/story945)在模组目录运行，灰底与战中原片在 `video`，`EMPEROR` 指向素材库的 `_NPC与敌人/SD/1339_Gregor_EmperorAppearance`。分别用 `node tools/story945/baptism.cjs temp/重排变身`、`node tools/story945/kaiser.cjs temp/重排皇帝` 输出到新目录。各自读取正式素材表，回填时仅合并对应前缀，保留手调内容。
   - [血刃成片](video/维吉里乌斯-闪避反击-血刃.mp4)用 `node tools/story945/review.cjs . temp/反击预览 反击` 重画。定镜30帧，帧号从0起。第6帧起播「15 反挑」，第11帧刀声峰值、唯一命中和受击姿势同步。
6. `node tools/story945/review.cjs . temp/变身预览 维吉里乌斯变身` 与 `node tools/story945/review.cjs . temp/皇帝预览 蟑螂皇帝/技能` 读取正式工程，用暂存路径替换 `.` 可验新稿。设 `QUICK=1` 仅抽帧。编辑器打开、保存并读回，变身应有 16 个镜头关键帧、10 层和一条独立语音。皇帝定镜，九招共 23 次主命中。「皇帝的盾」只切换 `gud` 姿势，沿用常态披风和投影，`audioCues` 留空。第九招超过 8 秒，后段换姿走 `steps[].action`，`ke-last` 从第 240 帧开始，第 262 帧末刺。改第一或第九招后同步决胜对拼页的内嵌分镜。
   - 过场用 `node tools/story945/cinema.cjs temp/剧情预览`，可追加 `feast` 或 `duet` 单独渲染。默认读取 `E:/lim/_save/素材库`，可设 `LCART`。设 `SAMPLE=48,120,218` 仅抽取指定帧，完整渲染前清空该变量。
   - 仅换声运行 `node tools/story945/soundtrack.cjs temp/换声`，再用 `node tools/story945/check-story.cjs temp/换声` 对照独立 OGG 核验显示帧、声音及台词外静音。换同名文件无需重画。改变身声音的文件名、音量或起点后须同步重建变身工程的 `audioCues`。

7. 在模组目录运行 `node tools/story945/check-kaiser.cjs`，可追加暂存目录。按编辑器每帧核对脚点、投影挂点、姿势边界与末刺。十招脚点共用 (222, 333)，靶点起始间距 338。皇帝全程站定，攻击靠虫肢伸缩，击退和抛起只写 `targetSteps`。改姿势时在 `kaiser-art.cjs` 的 `roots` 校正披风下缘，`reach` 调肢端，`place` 保留肩与拳尖。第九招的自制四刺调 `kaiser.cjs` 的 `gain` 与 `lastStrike`，保留 8 秒后的换姿。

8. 前八招用[原件序列](tools/story945/kaiser-native.cjs)，调 `profile` 的 1.25 或 4/3 倍及 `offset` 的定镜偏移。原始秒数按同屏页的主击对齐，笞刑蓄势挂收起的虫臂。运行 `node tools/story945/kaiser-native.cjs temp/皇帝原件`，核对后同步 `ke-native-*`、素材表对应项、[图层与主击](tools/story945/kaiser-native.json)和前八份分镜，再生成技能表。常规重建复用已核准的序列。
   - [Film.cs](src/Film.cs) 的 `EmperorFrames` 只在前八招按需复用并释放原件贴图。保留披风虫群和投影，[自制特效](tools/story945/kaiser-impact.cjs)仅供第九招四刺，ke-burst 虽未单独出现在实战分镜中，合成末刺仍需读取。前八招旧自制素材与旧预览在本机 `temp/归档-皇帝自制旧版`，还原见目录内清单，勿清理或打包。

## 关键避坑点

- 重画前先备份。常态、ego-、baptism-、ke- 各自只替换对应的贴图和挂点。老版常态生成器会重写整表，避免覆盖其他动作。常态五招定稿以本模组外置分镜为准。
- 常态五招改 `resource/vfx/885401～885405.vfx.json`，用 `tools/skills.cjs` 生成对应的 `resource/skills/887401～887405.json`。用 `node tests/check-impact.mjs` 校验，末尾可加生成目录。原片见 [维导参考视频](video/维导参考视频.mp4) 第 59～79 秒。[拇指大厅](../boss战%20瓦伦希娜/AI协作文档.md)使用同步的常态分镜与音轨副本，两个模组独立加载。
- 短剑换边在接触帧用 `reach=1` 和 `snap` 锁定与目标的距离，未散的弧光留在交锋处。`targetSteps` 控制击退。「我将开拓道路」连刺只震动目标。「闭嘴」第 94 帧踢中，第 107 帧蹬出，第 121 帧落地，共用一次命中。帧号从 0 算，按 30 fps 预览。`resource/skill-audio/885405.json` 的短停版接触音和踢飞音分别从第 92、105 帧起播。改动须同时复查 [Film.Play](src/Film.cs) 的碎币起播位置。
- [二阶段位移](tools/vergilius-ego/boards.mjs) 的 `slides` 依次填起步帧、落点、朝向、帧数和可选残像姿势。短踏步默认两帧，瞬移填一帧并由生成器在落点写 `snap`。停稳后固定 `reach/x/y`，击退用 `targetSteps`。二阶段用 [check.mjs](tools/vergilius-ego/check.mjs) 采样落点前的四分之一帧。
- 定镜下用大外弧和贴地双线补足原片特写。换边时残影与旧刀光留在出刀点，`veil` 只压暗背景。「望血斩」血洼牵到剑尖、血球爆开接血棘。生成 `trace-姿势` 时给 `render` 加第三参 `{img,table}`，分别传已解码的 `poses/ego-姿势.png` 和解析后的 `materials.json`。成片预览开「心」、关「望」和运镜。
- 「葬礼」每根血刺落地即钉住，血海爆发时沿原位亮起，折返末段再淡去。`blood-art.mjs` 的 `stakes` 和 `rain` 共用于 `shower`、`lances`，两组须一起生成，落枪末帧与留刺首帧须相同。`boards.mjs` 的 `rainRow` 统一同一排的坐标、朝向与缩放。复查第 131、142 帧交接处，避免刺身换位或断开。
- 对照片源时跳过带叮响的拼点。「内出血」近身右刺、换侧反刺、暗月离刃。「葬礼」从铺血洼起，末段落枪后右、左、右三次换位，末击只结算一次。片尾淡出后的归位单独排除。`high/raise` 是举剑，`palm/cast-b/cast` 只给「葬礼」召雨。「望血斩」持剑牵血。`vg-ego-stars` 留作蟑螂皇帝的「攻击害虫」，维吉里乌斯的技能不挂这组素材。
- [剧情预览](tools/story945/cinema.cjs)只需要本地素材库、本工程的片源、贴图与声音。旧接待中共用的碎镜和胜利字样已保存在 resource/battle-scene/reception。不要再跨模组引用瓦伦希娜的资源目录。
