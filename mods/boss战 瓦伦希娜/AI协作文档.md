# 瓦伦希娜模组协作说明

## 当前唯一生效基线

本目录负责瓦伦希娜、卢西奥、维吉里乌斯助战和拇指大厅接待。本版源码依赖巴士战斗框架的特质阅读页、行内图标、坚守（97264028）和 BattleMedia 演出保护。构建时先确认引用库已提供 SteadfastId。跨模组构建和回调由框架负责人维护，按仓库 [协作规则](../../AGENTS.md) 与 [模组清单](../../docs/模组清单.md) 分工。订阅和发布包独立于源工程。

## 目录与入口地图

- [独立调查员模型](../瓦伦希娜调查员sd小人/AI协作文档.md) 通过 [Reception.cs](../瓦伦希娜调查员sd小人/Reception.cs) 处理模型和两个「拇指父辈」的建卡判定。伙伴表 885101 的 Specialist.Ids 是初始特质依据。[ValennaPlugin](src/ValennaPlugin.cs) 的 IsValennaPartner 同时识别预设伙伴与完成转换的调查员，手牌、技能、语音和预知眼共用战斗身份。ValennaHeart.IsPreset 仍仅认预设伙伴。
- [卢西奥调查员模型](../卢西奥调查员sd小人/AI协作文档.md) 的 [建卡联动](../卢西奥调查员sd小人/Reception.cs) 使用伙伴表 885300。ValennaPlugin.LucioInvestigatorAvailable 单独控制职业与遭遇开放。[LucioShows.IsPartner](src/LucioShows.cs) 统一手牌、战斗技能与语音识别。[LucioKit.EnterModule](src/LucioKit.cs) 给自建卡按套装保护双武器和饰品，巴勒莫教材走书槽，跳过旧伙伴的意志和神话栏迁移。
- [ValennaKit](src/ValennaKit.cs) 给调查员单独处理双武器和帽子，[预知眼](src/ValennaEyeEquipment.cs) 复用换装方法。入本兜底与原生事件共用 ModuleStarts，读档不发开局金币。禁止对自建卡执行旧伙伴的姓名、基础属性迁移。

- [瓦伦希娜试走](分镜工程/瓦伦希娜步态/瓦伦希娜试走.html) 为独立小样，未改游戏移动。可编辑的 [Spine 3.8.75 工程](分镜工程/瓦伦希娜步态/源工程/Valencina.spine) 和 images 同放。动作见 [步态.cjs](分镜工程/瓦伦希娜步态/步态.cjs)，使用 [1379 图集](valencina_ref/spine_import/thumb_father)，保留帽檐和下巴角度，靠剑手随步伐摆动，另一手叉腰。起步接 walk 第 17 帧，循环共 34 帧，按第 0 或 17 帧分别接 walk_stop 或 walk_stop_alt。
- 实际结算优先查 [瓦伦希娜](src/StrikeResolution.cs)、[卢西奥](src/LucioAttack.cs)、[维吉里乌斯](src/VergiliusAttack.cs)、[助战数值](src/VergiliusRules.cs) 与 [接待](src/ValennaBossBattle.cs)。玩法、剧情、美术和声音入口见 [README](README.md)。
- 写法按 [巴士风技能与词条描述规范](../巴士战斗框架/巴士风技能描述.md)。改玩家所见的正文时，维护 [技能](tools/rules_skills.ps1)、[特质与状态](tools/rules_traits.ps1)、[装备与神话投影](tools/rules_items.ps1)。每行写「时机~中文~英文」，常驻句省略时机，用花括号引用状态名。风味原文在 [flavor.ps1](tools/flavor.ps1)。
- [format_rules.ps1](tools/format_rules.ps1) 的 New-ValennaRuleBook 生成双语、颜色与图标。Format-ValennaRules 按 TarKey 回填配置表、词库和 BuffsLink。表模板负责数值、名称、角色绑定和资源引用。模板里保留的旧说明会被覆盖。
- [ValennaPlugin.cs](src/ValennaPlugin.cs) 将本模组实际提供的特质逐个登记到 TraitPages。阅读页由框架处理。悬停、技能说明和装备提示见 [ValennaRuleVisuals.cs](src/ValennaRuleVisuals.cs)，特殊技能页见 [ValennaBossSkillPool.cs](src/ValennaBossSkillPool.cs)。
- [血之洗礼四招](分镜工程/维吉里乌斯二阶段) 用编辑器「打开工程」预览，尚未分配战斗技能编号。按[视频字幕](https://www.bilibili.com/video/BV1Gmb26ZEbt/?t=79)命名，前两招如需换名，只调[分镜生成器](tools/vergilius-ego/boards.mjs)的 `names` 和对应文件名、工程名。人物原帧取自 `400012_Vergilius_EgoAppearance`，脚点、武器挂点和特效序列见[维吉里乌斯素材表](resource/vfx/vergilius/materials.json)的 `ego-` 项。浏览器中用[血色特效](tools/vergilius-ego/blood-art.mjs)的 `bloodArt().render(名称, 从零开始的帧号)` 得到 PNG 的 Base64 内容。
- [时间轴和原声](tools/vergilius-ego/sound.mjs) 里的 `reels` 使用本机 `video/维导参考视频.mp4` 的 30 帧原始帧号，`from` 包含、`to` 不包含。`hits` 对应攻击命中，`cuts` 是独立的声音切点。后段音效提前一帧进入，和前段做互补淡化。重切时让 `FFMPEG` 指向可执行文件，在模组目录运行 `node tools/vergilius-ego/sound.mjs temp/重切音频`，输出目录需尚不存在。素材在 `resource/sound/维吉里乌斯/血之洗礼`，改名或挪动后需同步更新编辑器的声音键。

## 高频构建与验证流程

- 试走在分镜工程的瓦伦希娜步态目录单独构建。Node 需要 pngjs 和 @napi-rs/canvas。运行 `node 导出工程.cjs <新目录>` 验证网格、接缝、头肩水平摆幅和远腿相对前襟的可见轮廓。导入 Valencina.json 后用 Spine 回导 JSON。设置 FFMPEG 后运行 `node 生成试走.cjs <另一个新目录> <回导的JSON>` 生成试走页与视频。旧编辑器直接导出的 PNG 可能透明度异常，预览按回读网格绑定原始图集。
- 试走的 head 平移仍沿胸骨 body_2 的局部轴，竖直缓冲要按胸骨朝向换算，否则会随每一步前后伸缩。复核时看帽檐和近肩的相对位置。首步单独调整 body_8 至 body_11，检查抬膝时裤腿是否越过金边前襟外缘。
1. 在本目录用 PowerShell 7 操作。先备份，在模组 temp 下隔离制表。主入口为 `tools/build_data.ps1`，卢西奥入口为 `tools/build_lucio.ps1`，后者还生成贴图。两者各自保留另一侧的词条。检查 `Project_Depersonal/Assets/Resources/Config/Game` 和 `resource/localization.json` 的差异，文案改动只带回说明与链接。
2. 运行 `./tools/test_rules.ps1`、`./tools/test_guide.ps1`、`./tools/test_reception.ps1`。另开 PowerShell 7 运行 [接待媒体检查](tools/test_reception_media.ps1)，内存验证保护、冲突、取消与重开。若改动源码，核对正式版接口。正式包中还要核对业务库内嵌的词库，勿单独替换订阅文件。
3. 客户端验收时切换中英文，分别点开短特质、带风味长文的特质与多状态特质，检查两栏滚动、点击下划线、返回位置及关闭。反复切换「解象」「闭嘴」与短技能，检查段号、换行和图标复用。
4. 二阶段运行 `node tools/vergilius-ego/check.mjs` 核对四份工程、脚点、命中、声音与贴图。重排时用 `node tools/vergilius-ego/boards.mjs temp/血之洗礼复排` 输出到尚不存在的目录，先对照手调工程。编辑器逐一打开、保存再读回，确认四招命中数为 3、3、3、5，留刃时仅目标颤动，收招后靶子回位。

## 关键避坑点

- 战前剧情由 [ProloguePlayback](src/ValennaPrologue.cs) 保留玩家自动播放偏好。代码 369 移除了 SetPlotAutoPlay。用 PlayerPlotAutoPlay 记录原选项，退出自身节点时仅在偏好改变后调用一次 TogglePlayerPlotAutoPlay。IsPlotAutoPlay 包含强制播放与暂停状态，不能用作偏好。
- 向导常态和二阶段共用一张素材表。`D:/codexmcp` 下的 `valenna_vergil_fx.py` 会重写整表，`valenna_vergil_shows.py` 只认识常态姿势。重做常态时在隔离目录生成再合并，保留 `ego-` 项和待机配置。常态五招的动作与位移以 `resource/vfx/885401.vfx.json` 到 `885405.vfx.json` 为准，旧脚本会恢复留刃抖动和滑步回摆。
- [维吉里乌斯滑步](tools/vergilius-ego/boards.mjs)用 `slides` 排出发帧、落点和朝向。30 帧下通常用 2 到 3 帧，常态跨场的滑铲用 4 帧。停稳后直到下次冲刺，`reach/x/y` 固定，允许原地转身。连刺颤动和击飞用 `targetSteps`。常态复测见 [test_guide.ps1](tools/test_guide.ps1)，二阶段用 [check.mjs](tools/vergilius-ego/check.mjs) 采样脚点。
- 对照片源时跳过带叮响的拼点。「内出血」近身右刺、换侧反刺、暗月离刃。「葬礼」从铺血洼起，末段落枪后右、左、右三次换位，末击只结算一次。片尾淡出后的归位单独排除。`high/raise` 是举剑，`palm/cast-b/cast` 只给「葬礼」召雨。「望血斩」持剑牵血。`vg-ego-stars` 留作蟑螂皇帝的「攻击害虫」，维吉里乌斯的技能不挂这组素材。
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
