# 瓦伦希娜模组协作说明

## 当前唯一生效基线

本目录负责瓦伦希娜、卢西奥、维吉里乌斯助战和拇指大厅接待。本版源码依赖巴士战斗框架的特质阅读页、行内图标、坚守（97264028）和 BattleMedia 演出保护。构建时先确认引用库已提供 SteadfastId。跨模组构建和回调由框架负责人维护，按仓库 [协作规则](../../AGENTS.md) 与 [模组清单](../../docs/模组清单.md) 分工。订阅和发布包独立于源工程。

## 目录与入口地图

- [独立调查员模型](../瓦伦希娜调查员sd小人/AI协作文档.md) 通过 [Reception.cs](../瓦伦希娜调查员sd小人/Reception.cs) 处理模型和两个「拇指父辈」的建卡判定。伙伴表 885101 的 Specialist.Ids 是初始特质依据。[ValennaPlugin](src/ValennaPlugin.cs) 的 IsValennaPartner 同时识别预设伙伴与完成转换的调查员，手牌、技能、语音和预知眼共用战斗身份。ValennaHeart.IsPreset 仍仅认预设伙伴。
- [卢西奥调查员模型](../卢西奥调查员sd小人/AI协作文档.md) 的 [建卡联动](../卢西奥调查员sd小人/Reception.cs) 使用伙伴表 885300。ValennaPlugin.LucioInvestigatorAvailable 单独控制职业与遭遇开放。[LucioShows.IsPartner](src/LucioShows.cs) 统一手牌、战斗技能与语音识别。[LucioKit.EnterModule](src/LucioKit.cs) 给自建卡按套装保护双武器和饰品，巴勒莫教材走书槽，跳过旧伙伴的意志和神话栏迁移。
- [ValennaKit](src/ValennaKit.cs) 给调查员单独处理双武器和帽子，[预知眼](src/ValennaEyeEquipment.cs) 复用换装方法。入本兜底与原生事件共用 ModuleStarts，读档不发开局金币。禁止对自建卡执行旧伙伴的姓名、基础属性迁移。

- [师徒对照](分镜工程/师徒原版与现版/index.html) 的「方案对照」左侧为瓦伦希娜实战帧，右侧为自制分镜。卢西奥仍用自制，左侧仅供比较。原版分层保留 35 段原始秒数。动作点、图层倍率及解象交接在 [招式映射.js](分镜工程/师徒原版与现版/招式映射.js)。
- 瓦伦希娜七招由 [StrikeSequence](src/StrikeSequence.cs) 驱动，[StrikeNative](src/StrikeNative.cs) 按分镜时钟 × 0.6 读取 [实战包](resource/vfx/valenna/slashes.bytes)。武器挂脚点，受击挂目标中心，处置回身才翻转。解象自末斩的转刀起势接回 [StrikeEffects](src/StrikeEffects.cs)，ElephantFinishWind 只放大外风。原件缺失可回退，卢西奥、预知和接待仍用旧素材。
- [瓦伦希娜试走](分镜工程/瓦伦希娜步态/瓦伦希娜试走.html) 为独立小样，未改游戏移动。可编辑的 [Spine 3.8.75 工程](分镜工程/瓦伦希娜步态/源工程/Valencina.spine) 和 images 同放。动作见 [步态.cjs](分镜工程/瓦伦希娜步态/步态.cjs)，使用 [1379 图集](valencina_ref/spine_import/thumb_father)，保留帽檐和下巴角度，靠剑手随步伐摆动，另一手叉腰。起步接 walk 第 17 帧，循环共 34 帧，按第 0 或 17 帧分别接 walk_stop 或 walk_stop_alt。
- 实际结算优先查 [瓦伦希娜](src/StrikeResolution.cs)、[卢西奥](src/LucioAttack.cs)、[维吉里乌斯](src/VergiliusAttack.cs)、[助战数值](src/VergiliusRules.cs) 与 [接待](src/ValennaBossBattle.cs)。玩法、剧情、美术和声音入口见 [README](README.md)。
- 技能边框由 [ValennaActionWarning.Configure](src/ValennaActionWarning.cs) 按本地 Wiki 9-42 登记 [SkillSins](../巴士战斗框架/接口手册.md#技能罪孽与显示色)。预知为忧郁，师徒的「解鹿」分别为傲慢和暴怒。保留 `SkillFramesOnly`、角色筛选与各自警告等级。
- 写法按 [巴士风技能与词条描述规范](../巴士战斗框架/巴士风技能描述.md)。改玩家所见的正文时，维护 [技能](tools/rules_skills.ps1)、[特质与状态](tools/rules_traits.ps1)、[装备与神话投影](tools/rules_items.ps1)。每行写「时机~中文~英文」，常驻句省略时机，用花括号引用状态名。风味原文在 [flavor.ps1](tools/flavor.ps1)。
- [format_rules.ps1](tools/format_rules.ps1) 的 New-ValennaRuleBook 生成双语、颜色与图标。Format-ValennaRules 按 TarKey 回填配置表、词库和 BuffsLink。表模板负责数值、名称、角色绑定和资源引用。模板里保留的旧说明会被覆盖。伏特加装备确认另查 [build_data.ps1](tools/build_data.ps1) 和 [english.ps1](tools/english.ps1)。
- [技能文案](tools/rules_skills.ps1)将各段相同的条件写在首段前。瓦伦希娜的呼吸法、目标燃烧与震颤的骰点加成及处置半血翻倍由 [ResolveHit](src/StrikeResolution.cs) 逐段重判，处置百分比增伤由 Begin 在出招时确定。耗弹、末段望、命中与暴击附效仍按段写。回焰、裂光追击仅供旧档兼容，保持隐藏。
- [ValennaPlugin.cs](src/ValennaPlugin.cs) 将本模组实际提供的特质逐个登记到 TraitPages。阅读页由框架处理。悬停、技能说明和装备提示见 [ValennaRuleVisuals.cs](src/ValennaRuleVisuals.cs)，特殊技能页见 [ValennaBossSkillPool.cs](src/ValennaBossSkillPool.cs)。
- [维吉尔](../维吉尔/AI协作文档.md)独立维护血之洗礼、蜚蠊皇帝与生死局。本模组保留常态向导、原接待和常态素材表，无需加载维吉尔。
- 向导的心 885433 由 [VergiliusFilm](src/VergiliusFilm.cs) 调用[双层挂载](../../tools/shared/GuideShin.cs)，从已启用的自定义心读取 `Bus/ShinNative.bytes`。向导与瓦伦希娜预设伙伴、两种接待首领的心光均为脚点零偏移、宽高 0.35。后两类由 [PresetVisualOrigin](src/ValennaHeart.cs) 在缩放后对齐 Shin.Foot，自建调查员仍沿用个人设置。分镜中用临时身体排序，脚点仍跟随原模型。保留「望」的环与状态逻辑，勿给心额外开启表内特效。

## 高频构建与验证流程

- 分层原件来自 E:/lim/五人战斗特效/Four 与 E:/lim/师徒特效高清/图层。先看 [采样说明](分镜工程/师徒原版与现版/采样说明.md)。在预览目录运行 `node 打包实战.cjs ../../temp/新斩击.bytes`，核对后备份替换实战包，移出旧缓存再运行 `node 准备预览.cjs "发布包中 3845388588 的绝对目录"`。
- 正式构建从 plugins/ValennaBattle.dll 提取素材，程序按 src 编译。[StrikeArt](src/StrikeArt.cs) 先查包内，再按唯一文件名查 Project_Depersonal 下 Texture/Effect 的原图。重建旧素材容器后用 [Optimize-StrikeArt.ps1](tools/Optimize-StrikeArt.ps1) 预检，确认后加 `-Apply`。保留联机补丁直读帧、卢西奥专用帧和完整散图。
- 分发时在本模组目录运行 [stage_workshop.cjs](tools/stage_workshop.cjs) 生成独立副本，命令为 `node tools/stage_workshop.cjs "<正式七项候选>/3845388588" "<已存在的分发父目录>/3845388588"`。仅略过资源表明确直读 PNG、保留元数据且已逐字节验证的重复图像预览。开发工程保留完整三件套。向导分镜和音效若有独立开发改动，按本次发布范围对照上次清单。对最终七项组合重新核验加载清单与订阅版本。
- 试走在分镜工程的瓦伦希娜步态目录单独构建。Node 需要 pngjs 和 @napi-rs/canvas。运行 `node 导出工程.cjs <新目录>` 验证网格、接缝、头肩水平摆幅和远腿相对前襟的可见轮廓。导入 Valencina.json 后用 Spine 回导 JSON。设置 FFMPEG 后运行 `node 生成试走.cjs <另一个新目录> <回导的JSON>` 生成试走页与视频。旧编辑器直接导出的 PNG 可能透明度异常，预览按回读网格绑定原始图集。
- 试走的 head 平移仍沿胸骨 body_2 的局部轴，竖直缓冲要按胸骨朝向换算，否则会随每一步前后伸缩。复核时看帽檐和近肩的相对位置。首步单独调整 body_8 至 body_11，检查抬膝时裤腿是否越过金边前襟外缘。
1. 在本目录用 PowerShell 7 操作。先备份，在模组 temp 下隔离制表。主入口为 `tools/build_data.ps1`，卢西奥入口为 `tools/build_lucio.ps1`，后者还生成贴图。两者各自保留另一侧的词条。检查 `Project_Depersonal/Assets/Resources/Config/Game` 和 `resource/localization.json` 的差异，文案改动只带回说明与链接。
2. 运行 `./tools/test_rules.ps1`、`./tools/test_guide.ps1`、`./tools/test_reception.ps1`。另开 PowerShell 7 运行 [接待媒体检查](tools/test_reception_media.ps1)，内存验证保护、冲突、取消与重开。若改动源码，核对正式版接口。正式包中还要核对业务库内嵌的词库，勿单独替换订阅文件。
3. 客户端验收时切换中英文，分别点开短特质、带风味长文的特质与多状态特质，检查两栏滚动、点击下划线、返回位置及关闭。反复切换「解象」「闭嘴」与短技能，检查段号、换行和图标复用。

## 关键避坑点

- 震颤随对应伤害段一起出现。按 [StrikeResolution.BurstCount](src/StrikeResolution.cs) 的伤害段判定，解兔 2、解鹿 3、子弹贯穿 3、解象 4、处置 5。HitAtBurstPeak 在峰值提交，零延迟段直接提交。伤害数字、引爆数字与起音通过同一个 BurstFeedback.FinishTarget 放出，实际引爆才响，同组只起音一次。复测闪避、护盾、暴击多次引爆和重开，勿给分镜另叠固定引爆音。

- [狩猎](src/ValennaHunt.cs) 每场每方一个猎物，调查员和伙伴共用活标，伤害取整余量各自保留。点选用 CanExecute，结算用 CanResolve。首次「处置」清标，后续已锁定的同轮「处置」可打原本仍可选的目标，失去猎物增伤与震颤强化，不续算补标。同方同轮多名卢西奥阵亡时，下一轮由在场的一名师傅按最后记录的击杀者复仇一次。复测猎手退场、复仇换标和同轮双处置。
- [协攻](src/LucioBattle.cs) 按战斗、角色和行动轮限次。师傅的主动攻击和反击共用每名卢西奥的一次机会。异步准备期间占位，[实际出手](src/LucioActions.cs)前才消耗，目标提前死亡不扣尚未出手者。多名小卢共用目标上的决斗高潮，后续解鹿按出手时层数重判范围。
- [预知反击](src/ValennaPrescience.cs) 在 AttackWindow.Finish 结算完整闪避。「解兔」走 StrikeSequence.Play 和 [逐段命中](src/StrikeResolution.cs)，不重开行动。改为 Run 前须先阻止反击互相触发。复测双方瓦伦希娜都带卢西奥，协攻可被反击，次数仍按出手人扣。

- 战前剧情由 [ProloguePlayback](src/ValennaPrologue.cs) 保留玩家自动播放偏好。代码 369 移除了 SetPlotAutoPlay。用 PlayerPlotAutoPlay 记录原选项，退出自身节点时仅在偏好改变后调用一次 TogglePlayerPlotAutoPlay。IsPlotAutoPlay 包含强制播放与暂停状态，不能用作偏好。
- 常态向导使用本目录 [素材表](resource/vfx/vergilius/materials.json)，勿并入二阶段和皇帝素材。`D:/codexmcp` 下的 `valenna_vergil_fx.py` 会重写整表，`valenna_vergil_shows.py` 只认识常态姿势。重做常态时在隔离目录生成再合并，保留常态挂点和待机配置。
- 向导常态五招与维吉尔模组同步，实战直接读本模组的 `resource/vfx/885401.vfx.json` 到 `885405.vfx.json` 及 `resource/skill-audio` 同号音轨。换边用 `snap`，击退用 `targetSteps`。以 30 fps 从第 0 帧计，「闭嘴」第 94 帧踢中，107 帧蹬出，121 帧落地。短停版接触音与踢飞音提前两帧播放。用 `./tools/test_guide.ps1` 核验，避免旧生成脚本覆盖手调分镜。
- [接待阶段](src/ValennaReceptionPhases.cs) 按两版首领的实际扣血累计。原生伤害用 NotifyActualHpDamage，直接扣血用 _ChangeAttr，二者互斥。开场调血不累计，达到 20 后再授予框架坚守。只有卢西奥按单次超过 20 减伤。安瓿 885207、885229 都在零层保留图标与同一来源的 10 点生命上限，结束及重开清除。
- [猩红视线](src/VergiliusAttack.cs) 在三参 TriggeOptionEffect 放行前先等虚弱生效，五参入口补判定。按行动对象复用任务，勿按骰子、段号或目标计次。原生反击用 StrickBackProcess 实参和 StrickBackStart，脚本反击用 CounterGaze。用里恩 Furioso 转火重投、解兔和普通反击分别复测。
- [命中结果](src/ValennaPrescience.cs) 合并普通失败和强制闪避，StrikeResolution.Miss 只触发一次闪避提示和每段发射消耗。解鹿、解象和处置不走此分支。
- [开场](resource/battle-scene/reception/opening.json) 和 [远景](resource/battle-scene/reception/duel.json) 以鞋底对齐。vgp-、vgf- 借用向导动作与特效，vap-、vat- 引用瓦伦希娜角色帧与双刺帧。mirror- 只在远景按图层翻转，红弧原帧朝右、瓦伦希娜原帧朝左。禁用罗佳帧 skill1_7、hc、hcm 和 vap-cut_lower。穿刺震动只改 [885404](resource/vfx/885404.vfx.json) 的 targetSteps。
- 两条接待由 [ValennaBossEncounter](src/ValennaBossEncounter.cs) 在入战前开启 [演出保护](src/ValennaBattleScene.cs)。每帧和 BattleSetup.Prefix 抢在首次换歌及开战触发前申请一次，沿用 ttrpg.valenna-battle。卸载、重开由 ValennaHunt.EndBattle 回收，退出作用域兜底。他方占用时跳过媒体接管，普通伙伴战不申请。发布时须配套包含 BattleMedia 的框架与自定义背景，见[接口手册](../巴士战斗框架/接口手册.md)第 6.5 节。
- [片尾](resource/battle-scene/reception/finale.json) 卢西奥命中主控的亮刃用 thumb-edge0 从顶部到底部分条显隐。保持角度不变，cut-glass 起声即击飞，碎镜随主控移动，再换成格里高尔。
- 格里高尔的身体始终取 gd 受击原帧。反击时先画 gregor-extended 的前臂或 bough 的左段，随后由 gd 的 sheet 隐去下垂虫臂，保留原腰带和双腿。勿整张使用旧拼图或恢复 gregor-braced。换臂时用 tools/test_reception.ps1 核对取景、叠层和袖口位置。
- 瓦伦希娜的呼吸法、目标层数和「处置」半血条件在每段重新读取。「处置」的百分比增伤在使用时确定。卢西奥的「纵斩」「猎人」和向导五招按各目标使用时的层数确定点数加成。额外骰、固定点数与百分比要分开写。
- 望共用图标，瓦伦希娜关联末段专属状态 885154。向导的望在技能正文中展开，通用状态的奖励骰说明不适用。首领与伙伴的决斗高潮、狩猎目标分属不同编号。鲜血护盾与鲜血屏障也需分开。
- 新正文由框架处理 `[[stage:I]]` 和 `[[buff:ID]]`。专属旧排版仅兼容带旧分组标记的文本。神话投影的摘要保持纯文字。风味原文在词库保留弯双引号，写入 ES3 表时换成直角引号。
