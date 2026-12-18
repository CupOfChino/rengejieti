# 里恩模组协作文档

## 正式版屋顶战 · 2026-12-18

- **锁血飘字**　[Direct](src/RienDamage.cs) 在反击与西装减伤后保存换相前的伤害。[RoofChanges](src/RienRoofDefence.cs) 在刃、血缘、Malkuth 和 SaiKai 判完后处理数字，也覆盖直接改血时的里恩体力下限。4.0.1 的 `playAnim` 只管动画，`HideHudNumbers` 才控制隐藏。实扣大于零时用框架 `ReplaceNext` 匹配目标和原数字，归零时沿原生结算队列或即时路径补一次。回归见 [check_roof](tools/check_roof.cs)，实机重点看连续触底、当轮免伤和转阶段是否每击只出一个数字。
- **4.0.1 分段与闪避**　七项同启的屋顶实战只留下 28 条 886133 反击记录，不能据此认定普通攻击和强技已工作。正式版 [WeaponChecks](src/RienActions.cs) 在实际执行的 DiceCheckProcess 准备并播放，内层逐段掷骰交还原生。普通技按阶为 2、3、4 段，三版 Furioso 都应在日志出现第 1/9 至 9/9 段。不要用终局下令画面代替普通强技轮验收。
- [WeaponRoll](src/RienRolls.cs) 分开保存每段的闪避结果。原生判定落败且对方成功闪避、或命中前被强制闪避时仍播动作，末次接触闪一次 MISS，不触发命中伤害和受击反馈。复测首段、中段及末段连续闪避、援护换人和中途死亡。瓦伦希娜使用其独立的 PartnerAttackHand，手牌固定需区分它与框架 AttackHand 的扣牌路径。
- **终局行动槽**　[ForestSlot](src/RienForestCard.cs) 跟随良秀本轮选招实例或来源键，同时处理编辑牌和已选技能牌。回退重选及 [DuelBoard.Restore](src/RienDuel.cs) 时恢复。离线编译与模拟已通过，重打候选后仍须核对单槽和启用多行动槽时的实机显示。

- 大厅伙伴页的双蛇杖在 [RienGear.Register](src/RienGear.cs) 通过[框架接口](../巴士战斗框架/接口手册.md)登记固定投影，伙伴 886101 对应神话编号 886111。玩家版「遗落的神谕」886361 保持可编辑。玩家可选列表仍由 [RienRewards](src/RienRewards.cs) 隔离。首次启用要连同框架重新生成正式版回调。
- 混装回归时查本地单机版 `BepInEx/BusLocal/BusCombat.dll.bytes` 与 `pc/applied.tsv`。旧框架可能缺少 LockPartnerMythicalItem 和 TraitBadges，RegisterPartnerUI 用运行时查询，旧版复用已接入的 FreshView 绑定点击和箭头回调。检查格子换人复用、普通卸装、强制回收和 StaffInventory.Restore，切勿在这些路径覆盖已有的非空投影。

- 双蛇杖削减闪避只认伙伴 886144 和屋顶 886343、886355。886147 仅为旧档占位。见 [PrescriptRange](src/RienActions.cs) 和 [DodgeRoof](src/RienRoofDefence.cs)，用当前攻闪骰或补掷的单颗闪避骰关联行动，交给框架合并区间，勿改常驻闪避。共用说明在 [rien_markup.py](tools/rien_markup.py)，新旧阶段和伙伴三条本地化都要同步。

- Malkuth 的初始层数与发给谁共用 [OpenRules](src/RienRoofRounds.cs) 的单人判定。单人良秀固定 6 层，仅带召唤物也算单人。一名调查员带伙伴则给伙伴 11 层。改动时同步 886312 状态、886345 特质和屋顶战斗文本。
- Malkuth 持有与保命次数分开。SetCrown 耗尽时直接写 CurLayer 为 0 并刷新 HUD，参考瓦伦希娜 ValennaBattleStatus 的空弹仓。通用 Set 和原生 ChangeLayer 都会清除零层。金光和胜利回复看 HoldsCrown，保命看 Stock。ClearRoof 在敌方 BattleEnd 清理前从 Shared 给实际持有者各回 50 精神，包含零层，不用终局临时队伍。直接完成、重开与败北不发。

- Boss 装备在 [roof_room.py](tools/roof_room.py) 的 886301 模板中设置。双蛇杖走武器绑定，万能工具 886116 和指令终端 886113 走装备绑定。奖励骰和击杀增益分别沿用 RienActions.ExtraDice 与 RienDamage.Contact，后者只认实际死亡。RienTurns.StartRound 先分流至 RoofStart，按用户要求保留该顺序，避免屋顶里恩触发终端回血。开场 438 体力、0 护甲。
- 绑定的屋顶西装 886364 单独生成，保留伙伴西装 886114 的图标，清空体力与护甲。正式版旧包的物品键在 [RienItemLookup](src/RienItemLookup.cs) 补齐。西装和反击共用 [RienDamage.Direct](src/RienDamage.cs) 的最终伤害，再由 [Rules.CounterGuard](src/Rules.cs) 同时判定 10 点门槛。西装仅算一件，低档 5%、高档 20%，不计入反击次数或守护。

- 数值和冲突规则先看[机制与回归](里恩Boss战机制.md)中用户确认的口径。选槽入口在 [RienRoofAim](src/RienRoofAim.cs)，[RienRoofSlots](src/RienRoofSlots.cs) 记录角色和逻辑槽，优先级在 [RoofRules](src/RoofRules.cs)。要求敌方持有「对抗」，标记、最终目标与撤销都要核对。绿色图标取自本地 Wiki 主线 9-42 的友方危险等级 3，需要配套框架的 TraitBadges。
- 终局卡见 [RienForestCard](src/RienForestCard.cs)。美术优先用作者提供的本地 Wiki「森罗炎象」保存页。更换素材时运行 [forest_card.ps1](tools/forest_card.ps1) 生成 resource/屋顶 的竖卡和行动图。正式版加载本地资源时检查这两张图、对抗.png 和战斗文本.json。改表后用 [combat_data.py](tools/combat_data.py) 在模组 temp 生成，同时核对并同步战斗文本.json，避免旧资源内的译文覆盖新表。
- 正式版优先跑仓库 tools 下的 Test-CurrentMod 和 Test-CurrentHooks，先框架后里恩。规则和配置用 tools/check_roof.cs、tools/verify_combat.py。旧 Managed 的 verify_roof_native.ps1 仅供旧版。详情和界面回收仍需在游戏中核验。
- 4.0.1 离线核对过 1,931 项规则。联动检查用新框架与里恩，另六个模块取本机同版本已编译副本，核对五库哈希并按签名重新定位后接入游戏 263 处、模组 14 处，跳过项为零。正式打包要重新生成接入清单，单独替换里恩 DLL 无法启用新增回调。

## 0.5.9 · 终局与正式版迁移

- **正式版联调**　选目标等 UIBattlePanel.AddTargetAsync 或 RemoveLastSelectTarget 完成后再转火。编辑中的行动取当前角色指针，其他槽读快照。检查第一人对里恩选招后立即分流，撤销也应即时还原。
- **战前原声**　LocalStoryVoice.cs 使用 OPENONLY 读取 S950B。每句在 Sound_ReadData 前先 Sound_SeekData 到该条起点，否则首句约 0.89 秒会读到满幅杂音。重建宿主，保留原有 1.5 倍软限幅。45/45 只验证可用性，仍需检查采样突变。
- **回忆立绘与回场**　作者提供的良秀-小-default.webp 和 166px-里恩-default.webp 按原尺寸转为终局 child、smile 和 father。两张小良秀暂时共用同一表情，海滩背影单独绘制。回到屋顶四句始终保持 follow，字幕署名独立。运行 node tools/finale.cjs 后，正式版 Build-GameplaySources 从当前资源目录读取终局表与图片，旧插件只提供资源索引。

- 里恩在二阶段 10 体力停手，下一轮单挑。看[机制与验收](里恩Boss战机制.md)、[对决](src/RienDuel.cs)和[新版临时技能](src/RienCurrent.cs)。按良秀位死亡判接待失败，独立于其他队员的存活情况。
- 旧版离线核过 52 个原生接口、1,918 项规则和双人下令流程。新版用[统一检查](../../docs/人解正式版兼容核查-20261217.md)，角色与技能要按键写入，转火改 `TargetsKey`，临时技能配置只绑定单个实例。不要用旧版的通过记录代表新版实机。当前挂载未升级。

## 里恩 Boss 战 · 0.5.8 本地测试，配套巴士战斗框架 0.3.2

- Git 检出后用 `git lfs pull --include="mods/里恩/plugins/RienPartner.dll"` 取回成品，或在本机依次运行 [构建](tools/build_partner.ps1)、[检查](tools/verify_partner.ps1) 和 [原生验证](tools/verify_roof_native.ps1)。只有里恩成品 DLL 使用 LFS。提交前检查 `git lfs status`，推送后核对远端对象。编辑器需要 `特效预览` 下的分镜 JSON 和 Spine 源工程。导出的样片、对照图、参考录像和本机挂载路径留在本地。

- 准备房间和重开时用 [PrepareOpening](src/RienRoof.cs) 预热命定之战，主线程每帧最多解码一张。复用框架 `EmblemWarmup`，加载空档不计演出时长。开场日志搜「命定之战接管」，完整预热应为 10 张。剧情和战斗共用屋顶横移、楼景升降和雾灰时钟，地板保持反向横移。框架的冻结选项在这里关闭。回归用 [verify_partner.ps1](tools/verify_partner.ps1) 模拟长帧与完整播放，另用原生验证检查屋顶各层的实际配置。
- 开战与转阶段各加一槽、转阶段固定 Boss 槽数、拦截及强制解放见 [屋顶机制](里恩Boss战机制.md)。战斗用 [RoofRules](src/RoofRules.cs)，回归用 [check_roof](tools/check_roof.cs)。先按最新玩家约定，再查本地 9-50 资料和游戏原生流程。锁血飘字及两版双蛇杖另跑 [原生验证](tools/verify_roof_native.ps1)。
- [战前资料](resource/屋顶/战前)取自本地汉化包 `Lang/LLC_zh-CN/StoryData/S950B.json`。父女头像取工作区「主线战斗9-50」的 `70px-剧情头像-里恩.png`（白假面）和良秀，manager 用用户提供的但丁原图。战前内容、资源键、预览曲和验收入口见[接待与奖励](里恩Boss战机制.md#接待重开与奖励)。构建时在所有旧纹理之后分配这三张头像的编辑器编号。
- 伙伴和屋顶共用 [时机与状态配色](tools/rien_markup.py)。屋顶表由 [roof_content](tools/roof_content.py) 生成，词条用方括号显式标注，典故留在斜体末段。9-50 的「女儿」是怠惰黄、危险等级 3，图标 134810 取自 `E:/lim/_save/素材库/_图标与UI/Sprite/SkillIcon/Ep9_3`，两处技能图标均用 `rien_skill_134`。
- 镜头换帧以原画下半身为基准校正 [镜头.js](resource/屋顶/镜头.js) 中的锚点。开场和摘面具禁止整身偏移。独立攻击人物层与待机共用材质、颜色及心焰透明度，墨迹另行渲染。
- 选人时仅过滤伙伴 886101。选中剧本和准备房间用 `Call_New_Index.ogg`。确认后先走[战前文字团对话](src/RienPrologue.cs)，共 52 条，逐条留在原生历史，使用原版加速跳过。进入战斗才切 SAIKAI。开场 41.73 秒原有的 `sq_3` 是连续按键声，已移除。角色光效见 [RienRoofLights](src/RienRoofLights.cs)。
- [本机战前语音](src/LocalStoryVoice.cs)由原生 VoiceManager 播放。按 `S903V-(2051+id)` 查找，跳过但丁和旁白。仅识别同一 Steam 库的 S950B 及已核验的 x64 解码器。更新后先核对版本、哈希和 45 个音轨，再更新适配。不随包分发外部库和录音。
- [三档 Furioso](src/RienFuriosoPage.cs) 在新版角色详情「特殊技能」页独立展示 886330 至 886332。新版在原生面板 AddRange 后填充，避开瓦伦希娜的 FindAll。旧版兼容入口仍保留。实战及反击名称统一由 RoofSkill 生成，勿改伙伴牌池。
- 同行调查员由 `BattleNpcRole.IsHeroNpc` 标记，另排除 `IsPartner` 和召唤物。屋顶说明卡和「女儿」必须设 `IsCover`，否则原生会给所有人类。重开用 `ShowOpt` 重置确认状态。额外运行 `tools/verify_roof_native.ps1` 覆盖旧档技能、阵容、强制清槽和强技收尾。

- 从[推进顺序与交接](里恩Boss战演出梳理.md#推进顺序与交接)接手。用[本地原型](里恩Boss战演出原型.html)或[三段静音短片](特效预览/屋顶-开场三段.mp4)核对[原片](里恩Boss战分镜对照.html)。[开场音效](resource/屋顶/开场音效.js)已接 Malkuth 两声、IRA 三声。[有声短片](特效预览/屋顶-纹章音效.mp4)含交还操作后的余音。Proelium Fatale 八个空位留给用户。运镜先看录像，再查本地原素材。机制参考 9-50 本地 Wiki。
- [RienCinema](src/RienCinema.cs) 按[镜头表](resource/屋顶/镜头.js)安排姿势、对白和音效，调用[框架](../巴士战斗框架/AI协作文档.md)绘制。敌方保留 33.70 秒剧情。我方里恩与戴假面的调查员共用 [4.10 秒无对白短版](特效预览/屋顶-友方摘面具.mp4)。从松手前 1 秒起播，落地后快速回脸，按开关就收镜。四处动作声按 ShortElapsed 重新定位。通过 [RevealWound](src/RienTurns.cs) 选片，不扩大里恩被动的生效范围。播放失败才回原 38 帧。
- [关卡生成](tools/roof_room.py)写入 RIENBOSS → RIENROOF → RIENASHES。新旧默认战场字段和[迎战入口](src/RienRoof.cs)须一致，不能开战后换背景。[原生屋顶](里恩Boss战演出原型.html#roof)预置 14 层。左楼上升、右楼下降，各有两片共用贴图，前排立柱与窗格只参与横移。开场、摘面具和终局用 `DrawRoof` 读取同一组场景节点。[IRA 到常驻](里恩Boss战演出原型.html#chains)保持中央断链不动，屏幕角链持续滚动，退场后约 5 秒明暗一轮。`BusCinema.KeepCorners` 第三个参数启用双层流雾。详见[分层与实录](里恩Boss战演出梳理.md#楼景与角链)。敌方 886301 采用独立的两阶段规则。开战固定第一位调查员，排除伙伴与召唤物，挂 886180 良秀头像，投影描述与风味见 [roof_room.py](tools/roof_room.py)。
- 「蜘蛛巢 屋顶」的[接待与重开](src/RienRoof.cs)和[通关奖励](src/RienRewards.cs)共用一条结算路径。原杖 886111 仅里恩自带，通关投影 886361 面向玩家。实物按游戏的 `ItemData.GetUniqueId()` 查询。规则与编号见[接待、重开与奖励](里恩Boss战机制.md#接待重开与奖励)。单人时召唤物可以成为指令对象，不能维持良秀的血缘锁血和续刃。
- [屋顶机制与实机检查表](里恩Boss战机制.md)记录 438 / 241 体力、两阶段指令、转火、共享保命和来源。改数值先查 [RoofRules](src/RoofRules.cs) 和 [配置生成器](tools/roof_content.py)。两个父辈特质的外部削减保护见 [RienRoofDefence](src/RienRoofDefence.cs)。构建后在独立 PowerShell 7 运行 `tools/verify_roof_native.ps1` 检查原生接口。
- 依次运行框架 `tools/build.ps1 -Tests`、本目录 `tools/build_partner.ps1`、`tools/verify_partner.ps1`。预览页掉帧时会降低播放分辨率，暂停或逐帧查看时恢复原画高。当前只做过离线验证。进游戏先检查房间初载、重开、跳过和胜利清理，避免伙伴和敌方同时在场时串镜头。
- [终局](src/RienFinale.cs)跟随屋顶开战时的第一位调查员，倒地或离场暂用开战画面，重开解除绑定。终局用[碎镜投影](tools/projection.cjs)。10.46 秒切到良秀，26.606 秒自动挥刀，27.076 秒命中。150.396 秒白光回场恢复首位调查员。只替换演出画面，不再调用人物攻击，不改角色或伤害。对面的里恩始终无面具，`rien.png` 对应伙伴 `open_idle`，红场只留冲击和墨线，28.201 秒起在黑白画面中用 `recoil.png` 和 `open.gethit` 的脚点播放受击黑影，复色和回场保持无面具受击。另见[终局检查点](里恩Boss战演出梳理.md#终局原型的检查点)。
- [最后一击预览](特效预览/屋顶-最后一击.mp4)从高潮切入，34.076 秒进回忆。鞘边十字白光表示出鞘，挥刀时旋风仍在。长斩痕留给里恩受击后，收势固定长度逐渐变细。[刃光绘制](tools/终局刃光.js)由绘制页加载，位置和时序见 `finale.cjs` 的 cuts、diagonal、aftermath。
- [风势与脚点](tools/charge.cjs)让[第一秒就看见脚边旋风](特效预览/屋顶-出鞘与受击.png)，之后每隔约 2–3 秒添一股，23 秒起共九股。用调查员身高计算风幅，跨镜头保持转向和风势。最初十几秒的风有明暗起伏，脚边白雾从两侧错开进入，10 次短促阵风带走亮屑。`spiral.cjs` 生成 `gust.png`，前后各 84 帧，夹住 `@hero`，每次各播一遍。[原有半速对照](特效预览/屋顶-蓄力环绕对照.mp4)只展示 [spiral.cjs](tools/spiral.cjs) 的单次气浪，现在位于 24.076–25.876 秒，局部 6–7.8 秒。改后运行 `node tools/finale.cjs`，重新构建，再用 `tools/verify_partner.ps1` 校验贴图、风势、出鞘和受击。
- [对峙镜头](tools/crescendo.cjs)分两段插入，开场 13.10 秒，第二段从 18.20 秒起占 4.976 秒，气浪、挥刀和回忆各自保持原速。[BattleScore](../巴士战斗框架/src/BattleScore.cs) 按 [finale.cjs](tools/finale.cjs) 的 music 控制战斗回环，终局从曲内 222.663 秒开始，人声只播一遍。进入回忆自动压低伴奏，钢琴回环三次，末句后随白场淡出。试听[接缝](里恩Boss战演出原型.html#piano)和[屋顶四句](特效预览/屋顶-回忆后四句.mp4)。友方摘面具不切歌。
- [碎镜变身](里恩Boss战演出原型.html#mirror)复用框架的 [cinema_glass.cjs](../巴士战斗框架/tools/cinema_glass.cjs)。用户指定从「森罗炎象」的立刀姿势衔接，竖持、转身、前倾和挥刀取自本地 `E:\lim\_save\素材库\04_Ryoshu\特效\EGO技能特效\SkillViewEGO_2040121` 的 `skill1_1–7、10–13`。分镜按脚点叠蓝紫反光。拔刀互动暂缓。主体切换和回场见 `RienFinale.cs`、HTML 的 `projection` 时间段。
- [收势半速对照](特效预览/屋顶-刃光收势对照.mp4)左旧右新。复色后固定两端，主刃与 14 道细刃逐渐变细、分段熄灭。白弧用 arc、arcwire、arcchips 沿同一曲线换笔宽。中心亮痕 remnant 在屋顶四句开始时沿用切黑前的坐标、角度、厚度和亮度。[回场四句](特效预览/屋顶-回忆后四句.mp4)期间，人物、主斩痕和上方弧光保持不动，最后一句说完才淡白。`tools/verify_partner.ps1` 会检查四句和单次攻击。
- [分镜配置](tools/finale.cjs)读取[对白](resource/屋顶/回忆对白.json)。改后运行 `node tools/finale.cjs`，再构建插件。[预览](里恩Boss战演出原型.html#ending)和游戏共用[终局表](resource/屋顶/终局.js)与图层。海滩、走廊背景取自本地 Wiki，人物与特效见[绘制页](tools/终局绘制.html)。海滩 11 句、走廊 7 句、屋顶 4 句。[从约定开始试听](里恩Boss战演出原型.html#return)。
- **回忆语音**　先按本机 `S950A.json` 排序，跳过第 11 号地点条目。`S950A.assets.bank` 以子文件名匹配，不能用容器内的物理顺序。`resource/sound/03 剧情与反应/屋顶回忆` 共 21 段，2104–2125 中跳过 2123。回到屋顶的第 2 句用首位调查员名字和字幕，末两句分开。游戏按 `RienFinale.cs` 播放，网页按 `voices` 的实际音长跳转。替换音频后重新生成分镜和插件，核对尾音。
- [整曲试听](里恩Boss战演出原型.html#lyrics)默认跳到 IRA，点「首句」可从第一句听。[屋顶飘词](src/RienLyrics.cs)读取原生战场的 `rien_roof_saikai`。本机 `resource/屋顶/SAIKAI.mp3` 来自用户提供的歌曲，另有构建副本 `Project_Depersonal/Assets/Resources/Audio/BGM/rien_roof_saikai.mp3`。伴奏 `resource/屋顶/SAIKAI_Inst.ogg` 来自用户的 `D:\CloudMusic\电台节目\Setrailiess - [无割舍者] SAIKAI (伴奏).mp3`。保留全长，转 48 kHz Vorbis，缺文件沿用单轨回环。本次仅供本机试听，发布前另核实录音和歌词的分发范围。
- **战斗换声**　先看[两条实录对拍](里恩Boss战演出梳理.md#歌曲与飘词)。[一阶段](里恩Boss战演出原型.html#loop)每圈交替，[二阶段](里恩Boss战演出原型.html#phase2)同轨回跳后在间奏换声，允许[高潮伴奏](里恩Boss战演出原型.html#instrumental)通过。只在原唱时画金字。终局必须先释放 `SceneLyrics` 和伴奏，再交给 `BindEnding`。实机需复测伴奏中摘面具、提前结束、重开时的音量与切歌。
- [歌词生成器](tools/lyrics.cjs)用 9-50 页的 33 个句界与本机汉化词表交叉核对。更换版本先看[对拍记录](里恩Boss战演出梳理.md#歌曲与飘词)，别改战斗计时。换文字先备份移出旧表，运行 `node tools/lyrics.cjs` 再用[字形页](tools/歌词字形.html)导出同序图集。
- [终局红字](../巴士战斗框架/tools/cinema_lyrics.js)复用第 22–33 句，1.082–64.087 秒固定在顶部，末句延至海滩。改字后先运行 `node tools/finale.cjs`，打开[终局绘制页](tools/终局绘制.html)选择本机汉化包 `Font/Context/ChineseFont.ttf`，保存 `verse.png` 至 `resource/屋顶/终局`。重建两插件后运行 `tools/verify_partner.ps1`，对照[有声预览](特效预览/屋顶-最后一击.mp4)复核换句。

## 通用伤害接口 · 0.4.29

- 最低依赖巴士战斗框架 0.2.1。[RienGear](src/RienGear.cs) 注册 [RienDamage](src/RienDamage.cs) 的 PersonalBonus、Reduce。前者只返回装备、指令、理智差和技能百分比，后者记录基础与总增伤，再处理独立折扣、形态及装备减伤。原始骰修正、致命一击的独立入口和暴击保持分开。
- 公共加算与攻击强化去重迁入[框架](../巴士战斗框架/src/StatusDamage.cs)。勿恢复 0.4.28 的 WeaponSum 和 NativePercent。更新工坊时先核对前置已发布。

## 里恩增伤 · 0.4.28（历史实现）

- [Rules](src/Rules.cs) 使用千分数。双蛇杖每层增伤 2.5%，10 层封顶 25%，两种装备形态共用。减伤仍为每层 5%，上限 50%。指令对象受到食指伤害加 10%，加护及理智差沿用旧值。心的失血档位见下方。
- [RienDamage](src/RienDamage.cs) 的 `WeaponSum` 只接管里恩 `Segment`。在框架 [StatusDamage.AdjustDamage](../巴士战斗框架/src/StatusDamage.cs) 调用 Combine 前读取 Flat 与 Outgoing，先加固定值，再合计武器、技能、装备、指令、理智差、攻击强化、等级和易损的百分比，向上取整一次。只跳过同一条攻击强化记录的后续乘算。抗性、护甲、末刀保底、反击折扣与呼吸法暴击单独处理。
- 更新框架或游戏时核对 Combine 的入参、Flat / Outgoing 和游戏攻击方 Percent 读取位置。[武器段] 日志的“基础、合计增伤”在目标减伤前读取。回归用 [check_moves.cs](tools/check_moves.cs) 与 [verify_combat.py](tools/verify_combat.py)。12 月 15 日复盘是调整前数据。
- 已通过本地构建、配置和动作回归，并用游戏与工坊框架 DLL 离线检查两处补丁及同值不同来源的增伤。未实战验证平衡。工坊 3856165907 已更新，回读包大小 194269154 字节。只提交内容和日志，线上中文简介有作者后加的体积说明，后续改简介前先读回两种语言。

## 大剑、换面与落空 · 0.4.27

- 大剑 33「越身回劈」第一刀穿身，第二刀从原片第 20 帧（从 0 起）举剑换向。[烘焙](tools/bake.mjs) 不再反翻第二刀人物，保留原刀弧和两处打点。[RienTiming](src/RienTiming.cs) 同步更新朝向、受击方向与斜光。其他穿身沿用出手侧。
- 分镜 10 在 `mask` 字段里存一条跨形态人物轨，共 38 帧、8 张姿势，前后墨迹分层。此处不按当前伤口切轨。[RienRender](src/RienRender.cs) 让人物继承角色材质和颜色，心焰保持待机亮度。改原画后用 `node tools/bake.mjs --clips=10,33 --full`，核对清单与姿势引用后再构建。
- [RienActions](src/RienActions.cs) 把当前目标的原生 MISS 延后到本段最后一个接触帧。19 接 43 只在补刀提示，镰刀前导不提示，Furioso 败北末刀仍按 20% 命中。下次日志搜 `[武器段]`。对照 [12 月 15 日伤害复盘](里恩伤害复盘-20261215.md) 时区分原版跳字日志和暴击后的实际扣血。平衡建议未实施。
- 本地构建、verify_partner 和落空回调离线模拟通过。随 0.4.28 发布，游戏内换面受光与飘字还需目测。

## 戴面具准备的体积试验 · 仅本地预览

- [Spine 轻量播放试作](特效预览/Spine轻量播放试作/说明.md) 可在同一帧切换原版和试作。正式分镜仍用 `特效预览/Furioso-Replica 戴面具准备 Spine05/戴面具准备.vfx.json`，勿将试作包或前端代码带入工坊。
- 此包只把前 124 帧的两层脚边墨焰改为 Spine 网格加像素补偿。原版和试作按 30 帧/秒比较 133 帧，含冲步。启动前在内存还原，体积收益仅按本段的二进制素材计算。游戏里的合成帧另需验证，不能套用本段的压缩率。

## 选敌、起手对抗与穿身 · 0.4.26

- 里恩只直接依赖巴士战斗框架 0.2.0。下回合状态统一走 [BusCombat.NextRoundBuffs](../巴士战斗框架/src/NextRoundBuffs.cs)。装有背景模组时框架自动共用队列，禁止再从角色插件二次排队。
- [RienActions](src/RienActions.cs) 以行动实际目标为准，普通技目标死亡即停。Furioso 才优先指令对象，开招排定九段，余段在范围内独立随机。[RienRolls](src/RienRolls.cs) 暂存原生攻闪，按每个实际选中者第一组调用一次群攻展示。后续组开招暗投，失效时仅当段重选补暗骰。伤害、援护与反击留在出手时，未出手段只释放待处理任务。瓦伦希娜 0.8.1 的 ValennaPrescience 按攻击骰保存同招各段闪避。
- 穿身期间 [RienRender](src/RienRender.cs) 与 [RienTiming](src/RienTiming.cs) 锁定出手侧，下一段才重选方向。26、30、33 的人物翻面由 [bake.mjs](tools/bake.mjs) 纠正，重建时核对脚点、命中帧和素材清单，40、41 禁止再对尾段镜像。保留原音轨。
- 工坊条目为 3856165907。更新时读取 Uploader 的 FileId，中文、英文分别使用本目录的工坊简介文件，语言切换时标题和正文同时提交。封面和截图依次为工坊图片 1、2、3。前置关联由作者自行管理。
- 离线构建依次运行 tools/build_partner.ps1、tools/verify_partner.ps1。工坊只带 Project_Depersonal、plugins/RienPartner.dll、resource 下 sound、skill-audio、voice-subtitles.json 和 Uploader。勿发布本机指向文件、源工程和 temp。
- 2026-12-17 屋顶本机测试复用已启用的订阅目录，里恩 3856165907（0.5.8）与框架 3854908953（0.3.2）配套挂载。避免再用 3031614456 重复加载。`plugins/RienPartner.Local.rienpath` 指向本地资源。原版和校验清单在 `temp/屋顶本机挂载-20261217`，撤下测试前保留。还原前比对 `挂载清单.json` 的 before、after 和当前哈希，保留玩家或 Steam 后续改动。工坊更新后先核对启动日志。
- 2026-12-14 已撤下宿主 3031614456 中的 580 个测试文件，保留模型切换插件。正式订阅版约 194.33 MB，其中 40 份特效分镜约 132.80 MB，双态就绪帧约 25.08 MB，均嵌在 DLL。查体积时按内嵌资源名分类，14 份高速分镜经 tools/pack_film.py 转码，开发目录体积与成品不同。

## 旧档空白特质 · 0.4.25

- 正式特质为 886141–886146 和 886149。旧装备说明 886147、测试项 886148 保留无事件兼容表。后者为空，原版在缺字时显示本地化键。旧档的 Config 可能未绑定，按存档 Id 清退，见 [RienGear](src/RienGear.cs) 的 RetireLegacyTraits。读档清退后缺 886149 时只补说明，心状态 886158 的条件不变。
- 馆藏预览可直接打开角色页。[RienTraitHooks](src/RienTraitHooks.cs) 在原版 Open 复制列表前兜底。核对「指令成瘾」和「心——里恩」以及原版疯狂症状，旧项不能占用键盘焦点。兼容表若要增加事件，须同步调整清退逻辑和 [校验](tools/verify_combat.py)。

## 援护交接 · 0.4.24

- 最低巴士战斗框架版本 0.2.0。[RienGear.Register](src/RienGear.cs) 登记三种 Furioso 的 Ultimate 标签。[RienActions.Play](src/RienActions.cs) 第二把起在兑现每次对抗前调用 SupportDefense.BeginSegment 结束上一把援护。Result 只将本段演出、状态和命中交给实际接招者，原指令对象和整招的预知记录保留。连续命中时每次援护另耗一层，闪避成功不耗。
- 接口见[巴士框架手册](../巴士战斗框架/接口手册.md)。特质页和数值仍用伙伴已有实现，勿重复注册同一特质页。

## 食指与心 · 0.4.23

- **归属**　[伙伴配置](resource/伙伴.json)已含「食指」和「神谕代行者」。[IndexRole](src/RienDamage.cs) 识别显式标签和四个职业（神谕代行者、代行者、苦行者、传令员），职业名按完整中文匹配。原生 RoleCustomTagCheck 的食指查询也走此处。战斗额外兼容旧档的里恩和食指父辈。
- **对抗**　[PrescriptRange](src/RienActions.cs) 在[巴士框架 StatusDice](../巴士战斗框架/src/StatusDice.cs) 的 Bonus 中读取同批攻守骰。指令对象 886153 对食指时判定成功区间 -10，攻守均生效。多人共用一颗攻骰只扣一次，单骰、同侧、非对抗和不投骰跳过。框架升级后核对 Bonus 签名、Current 作用域、复用还原及临时反击行动。
- **心**　[GainHeart 与 StartRound](src/RienTurns.cs) 处理战中新增伤口 886152、带伤开战及 Furioso 攻击结束。心 886158 只保留一份，战斗结束移除。每回合开始，按缺失生命每 10% 发攻击强化（上限 5），每 20% 发强壮（上限 4）。用 [HeartLayers](src/Rules.cs) 直接算分数。200 生命剩 180 即达首档。说明见 [combat_data.py](tools/combat_data.py)，验证见 [check_moves.cs](tools/check_moves.cs) 及 [verify_combat.py](tools/verify_combat.py)。

## Furioso、伤口与暴击 · 0.4.22

- **行动槽**　[RienActions.FuriosoReserved](src/RienActions.cs) 参照[框架手牌](../巴士战斗框架/src/AttackHand.cs) 与[多行动槽接口](../多行动槽/接口文档.md)，三个版本合计占用一次，普通牌仍可选。检查置灰、点击和重复上次行动，排除正在编辑的槽。UIBattlePanel 的 _heroRole 是属性，必须读 BattleHelper.BattleHeroInfo。若启动时 Harmony 报字段不存在，后续补丁也可能没加载。
- **回合效果**　[RienTurns.StartRound](src/RienTurns.cs) 在换面后发放伤口的攻等提升和防等降低各 6 层。指令成瘾保留 +50，在[瓦伦希娜的狩猎压速](../boss战%20瓦伦希娜/src/LucioBattle.cs) 后由 [AddictionFloor](src/RienDamage.cs) 兜底 200，失去成瘾立即失效。
- **检定**　三版九段在原有加成之外，攻击成功区间 +30，大成功和困难成功各 +20，隐藏数值不写入卡面。用 StatusDice.Current 限定实际攻击骰。第九段对抗失败保留骰面，结算时仍进入命中分支，伤害单独乘 20% 后再结算暴击。其他镰刀可被闪避。
- **暴击**　镰刀只给本段标记，交给[巴士框架 Poise](../巴士战斗框架/src/Poise.cs) 处理倍率、飘字和扣层。没有呼吸法时传递不挂到角色的空标记，有层数时传原实例。不要提前置 IsCritical 或手乘暴击倍率，会跳过框架结算。
- **验证**　运行 tools/verify_partner.ps1 -Installed。后台模拟保留多槽数据、处置压速、攻闪流程和暴击补丁，替换随机、界面与扣血。固定 50 点，三版末刀对抗失败时 0、5、12 层呼吸法分别得到 12、12、14 点，消耗 0、1、2 层。零层获胜为 60 点。实际画面仍需游戏内验收。

## 逐段攻闪与两种反击 · 0.4.21

- **顺序**　[RienActions](src/RienActions.cs) 在同一次 Run 内预抽武器、排定目标并预掷全部对抗。每段出手时才记抽取。整招没有额外开招骰。每段原生 OneByOne 对抗胜利才进入 Hit 投伤害骰。失败播空招并继续，前导和重复回调不加骰。三阶的 2 层沉沦按整招首次对抗胜利结算一次。
- **检定**　[Rules](src/Rules.cs) 定义各武器名称与成功区间，联合检定取斗殴和对应属性的较低值。镰刀先投再保底成功，命中必暴击。Furioso 末刀例外见上节。Furioso 首段锁定指令对象，后续目标开招时随机确定，各段临时使用单一目标。
- **预知眼**　先看原版 BattleActiveBehaviorData.DiceCheckProcess、DiceShowAndTriggerEffectProcess，再看[瓦伦希娜预知](../boss战%20瓦伦希娜/src/ValennaPrescience.cs) 的 AttackWindow、ApplyDodgeDice、RecordSegment。同一行动内各防守者分别继承成功闪避的奖励。每段新建行动会丢失继承，单独调用 UpdateDiceResultData 会绕过骰面和闪避流程。
- **反击**　[RienCounter](src/RienCounter.cs) 为反击单开一次对敌行动，使用相同的逐段检定。闪避反击等权抽一把打收尾，不占技艺槽。886133 保留两次前置对抗和补缺规则，出手后三段分别对抗。「处置」885129 仍跳过技艺且不消耗次数。文本及骰配置核对见 [combat_data.py](tools/combat_data.py) 和 [verify_combat.py](tools/verify_combat.py)。
- **验证**　运行 `tools/verify_partner.ps1 -Installed`。后台双模组模拟固定骰点，保留原生分段检定和预知窗口，替换界面、动作、伤害及状态回调。四段收到四组攻闪骰，首段预置 2 颗奖励骰，第二段继承，未闪过后归零。另测九段、镰刀保底后被闪、两种反击及处置。未进存档验收画面。

## 假面隐藏效果 · 0.4.20

- **触发与限次**　[RienTurns](src/RienTurns.cs) 在里恩戴着假面时记录本场第一次实际混乱，回合结束解除并转为伤口。即使提前解除混乱，摘面仍会兑现。计数跟随战斗和角色，重开或下一战重置，不写存档或装备说明。
- **状态与时序**　先看[巴士框架 Tremor](../巴士战斗框架/src/Tremor.cs) 和原版 Buff 101。混乱共用原生昏迷，Single 类型的 CurLayer 可以为 0，须检查有效实例。通过原生 RemoveBuff 触发解除，不直接改异常状态。混乱条前移、免疫或已是伤口不触发。
- **形态**　两条路径共用 RevealWound。混乱当回合末转化，优先于 60% 锁血的下回合转化，释放假面血量下限并取消重复摘面和恐慌。伤口控制摘面、成瘾和 Furioso 版本，指令解放另算。后台模拟覆盖高血量、同轮锁血、单独锁血、重复混乱和跨战重置。动画和恐慌按调用次数验证，未在玩家存档实战。


## 武器动作和音轨 · 0.4.18

- **六式校正**　[双向对照](特效预览/里恩-0.4.18-六式双向对照.mp4)先放戴面具原速，再放反向摘面具半速。手斧 0、40 共用低挥，烘焙时从衣领处分开头和身体，保持握柄与脚点。鞭子 29 跳过反向过渡姿势 3、7、13。镰刀 17 仅调整回扫的刃面和墨迹。手半剑 30 在第 14 帧亮弧，15 帧出斩，16 帧命中后越身，音轨仍按原片计时。
- **分层**　[烘焙工具](tools/bake.mjs) 可用 `--clips=0,4,17,30` 局部导出，核对后同步对应 bin、人物切图和 sequence.json。0、4 的 PNG 分三排，依次是后景、前景、命中闪光，尺寸为 480×864，勿直接纳入双层高速打包。[RienFilm](src/RienFilm.cs) 和 [RienRender](src/RienRender.cs) 共同读取。40、41 仅给前后景加穿身位移差，命中闪光保持在靶点。修改后同步六个武器分镜，保留 resource/skill-audio。
- **待办**　用户暂缓整招回原站位。带靶连放截至收势，实战回位另查 RienActions 的 EndSequence 和巴士框架 CombatMotion.Actor.Restore。

- **先看当前菜单**　[配音时间表](里恩配音时间表.md)列出 28 个可选武器动作和旧轨去向。[连放试听](特效预览/里恩-0.4.18-九把武器连段与配音.mp4)按武器展示首、中、末。上下文里的“起手、中途、收尾”只影响动作选择，保留 [Rules.Draw](src/Rules.cs) 和反击的武器概率。
- **实战**　[RienMoves.Pick](src/RienMoves.cs) 按段位选分镜，首段起手，末段收尾。普通武器在中间段重复时交替中途和起手。镰刀中途为 17、19。两种面具只切换人物轨，起手统一 27，末段统一 37。末段单独抽镰用 17 前导，Furioso 用 17、19，已衔接的动作不重播。只有最后一击进伤害结算。
- **衔接**　[RienActions](src/RienActions.cs) 同目标同武器省略换手 9 并保留上一段落脚侧。[RienRender](src/RienRender.cs) 由 Stage 保留收势，按实际脚距衔接下一招，接招前不推进声音。盘镰 19 与下劈 43 走同一个 Channel 和 886245，后半按 [SpinEnd](src/RienTiming.cs) 偏移。旧轨 886220、886244 只供查档，切勿反复合并或覆盖作者新配置。
- **编辑器**　[配置](tools/rien-editor.json) 的 skillGroups 同时决定两个菜单的分组与顺序。[武器连段](特效预览/武器连段)从 Unity 后台带靶模拟中按实际音轨时钟取样，专供配音预览。改动作后先核对 [原片索引](resource/weapon-actions.json)、[时序](src/RienTiming.cs) 和 [演出](src/RienRender.cs)，保留美术原工程。预览画面在首次音轨更新后起算，停身期间音轨时钟不动的重复采样合并。连放视频保留实际变速和卡肉，声音按 61 个配置落点离线混合。
- **复核**　运行 tools/verify_partner.ps1 -Installed，检查出招和菜单逐项对应以及旧片素材。0.4.18 已用后台模拟角色双向连放九组，确认 56 次动作各结算一次。未在玩家存档实战。

## 正常伤害与分镜配音 · 0.4.16

- [装备和状态生成](tools/combat_data.py)以[本地原文](resource/战斗/原文.json)为准。双蛇杖的其他栏、持武两份物品 886111、886119 共用投影末句。假面 886151 受到伤害 -25%，取消额外护甲。灼烧着的伤口 886152 受到伤害 -40%。[Incoming](src/RienDamage.cs) 换面时优先伤口，两个倍率只取一个。
- 0.4.16 曾按素材分别建 44 条轨。现在用 28 条武器轨和 4 条共用轨，旧 JSON 文件保留。后续校验以 0.4.17 分组为准。
- [里恩编辑器](tools/rien-editor.json) 的 assetMods 从配置文件所在目录解析，只额外读取 [自定义心](../自定义心) 的金焰素材，保留旧工程图层编号。游戏端仍由构建脚本嵌入 20 帧。无需全库扫描。音源和音轨读写都在里恩工程下。
- 本机后台 Unity 模拟普通伤害 100，分别核对 100、75、60 及换面重叠 60，检查旧补丁已撤和四个派生动作。无窗口浏览器逐一打开 57 条分镜，检查 196 个音频、字幕与图层，886244 试存回读后还原空轨。实战响度与选音留给作者。

## 刺剑贴身上挑 · 0.4.15

- 仅调整刺剑 15。先看 [仰身挑刺原工程](特效预览/04%20刺剑-仰身挑刺-摘面具.vfx.json) 和本地原片 2780–2805 帧。地面靶横坐标 323，空中靶约 387，里恩约 478。实战保留敌人原来的横坐标。[RienTiming.Position](src/RienTiming.cs) 和 [bake.mjs](tools/bake.mjs) 中的 upper 一起将起手、落脚和刃光向敌人移近 64 个工程像素。只重烘 `--clips=15`，导出时剔除演示靶。
- [RienContact.Response](src/RienContact.cs) 在命中时从压身末段托起敌人。第 12、17、21 帧都在空中起振，取消连续横推，最后一次结算，29 帧落回地面。落空不创建受击动作。验证时同时看敌人、实体剑尖、靶闪及里恩脚底。[左右两侧原速和半速预览](特效预览/里恩-0.4.15-刺剑贴身上挑.mp4)。

## 锥平刺与刺剑上挑 · 0.4.14

- 对照 [武器动作索引](resource/weapon-actions.json)。锥的 1 是短平刺，34 是穿身平刺，42 使用 1 的平刺切图和单独音轨，改用更大的前踏距离。三招都沿地面水平出手。刺剑 15 才是仰身挑刺，使用 upper 原片，手臂抬高、受击者浮空。不要再将锥的平刺原画旋转成上挑。
- 检查时要看人物层支撑脚的可见像素、墨轨、亮刃和目标升降。只看原生模型坐标会漏掉额外的贴图旋转。[原速与半速对照](特效预览/里恩-0.4.14-锥平刺与刺剑上挑.mp4) 前两段为踏步平刺、仰身挑刺，后接短刺、穿身，末尾半速重放前两段。

## 出手时序与双向断空 · 0.4.13

- **固定出手侧与地面**　[RienStage](src/RienStage.cs) 在连段开始时记录目标的地面位置，新目标首次转向时补记。换手和选侧使用上一段实际落脚点 LastFoot，结束后释放。不要根据挨打后的精灵包围盒重新瞄准。[RienRender](src/RienRender.cs)  中的突刺使用固定地面与视角，锥的墨轨和亮刃都保持水平。
- **位移先行**　手半剑竖劈 2、手斧上抡 13、锤子上抡 22 和拼点派生 35 先用 0.2 秒落位。换手 9 提前在刃距外 40 工程像素落脚。负时间只移动起手姿势，零时刻起播放前后景和动作音轨。斧锤横扫沿用原时序。
- **出刃速度与亮度**　[RienTiming.Advance](src/RienTiming.cs) 只把 Fast 列出的突刺、鞭击、镰刀回斩及剑类压劈加速到 1.25 倍。逻辑时钟仍为每秒 40 帧，蓄力、卡肉、落位与断空各段保持原时长。[烘焙脚本](tools/bake.mjs) 的 bladeHits 取 Beats 经 SourceTime 换算后的原片帧，42 复用 1。调打点时同步调整相应原片和 [运行时锋光](src/RienStrikeLight.cs)，避免人物、地面和余墨一起闪。
- **左右断空**　[RienRift](src/RienRift.cs) 用本段起手侧确定 slideDirection。右起时镜像刀线、沿刃顶点和采样方向，法向仍按刀线两岸区分。只翻刀光会让窗框错向。两套镰刀的出入场位置不同，遮罩要取实际角色坐标。
- **回归**　运行 `tools/verify_partner.ps1 -Installed`，覆盖 20、30、60、120 FPS 时钟。[12 段原速预览](特效预览/里恩-0.4.13-双向断空与出刃.mp4) 用后台 Unity 模拟战斗的精灵层与网格合成。复测先看换手接上抡，再让目标受外力移动，最后对照左右斩的窗框。无图形模式可核对 348 个顶点及采样偏移，实际取景仍需图形客户端确认。

## 双蛇杖的栏位 · 0.4.12

- **中途读档（0.5.8）**　参照仓库 [AI 协作文档](../../docs/AI协作文档.md) 中瓦伦希娜 0.8.5 的排查。原版存的是 `UniqueKey` 派生编号，首次读档时只有数字文件名。假面和西装若缺配置会占掉两个饰品格。[构建脚本](tools/build_partner.ps1) 将本包键表放进 `Rien.ItemKeys.json`，[RienItemLookup](src/RienItemLookup.cs) 仅从当前工厂的 UGC 登记项按需补配置。保留已发布的键、实例和穿戴顺序，勿在读档时补发物品。
- **回归**　用 [verify_roof_native](tools/verify_roof_native.ps1) 检查原生编号、两版杖和持有人切换。冷读须重建物品工厂，不先访问商店。队长装备两把原版武器、假面、西装、杖和另三件饰品，换用「遗落的神谕」复测，分别单人和带队员。离线 ES3 模拟中原版命中 0/11，修复后 11/11，四组各存读三次，核对背包、归属、实例键和八格显示。缺少物品记录的存档无法靠补配置恢复。
- **按持有人切换**见 [RienGear](src/RienGear.cs)。同一件神谕终端的正式表号为 886111。里恩伙伴使用 886119 的双手锁定模板，其他角色使用 886111 的「其他」格（`EEquipType.None`），可正常卸下。保留实例的 Id 和 SourceKey，切换形态时复制配置。原生 Id 可能是 UniqueKey 哈希，加载表时先用 UGC 的 ItemId 找到模板。
- **判定入口**原生背包直接读取 Config.ItemType。单件、批量入包、物品 Reload、角色 FreshData 和装备面板切人均需核对。物品和角色两层装配方法都要拦截错误栏位。旧档里其他人手持的杖转到普通格，四格已满则放回背包。
- **伤害**见 [combat_data.py](tools/combat_data.py) 与 [RienActions.Hit](src/RienActions.cs)。双蛇杖本体不继承样板的 1D8，DB_Bonus 为 0。保留非空 Damage 对象供原生读取，九种抽取武器仍由各段生成伤害骰。表校验见 [verify_combat.py](tools/verify_combat.py)。

## 穿身、连刺与空间斩 · 0.4.12

- **选招**由 [RienMoves.Pick](src/RienMoves.cs) 决定，0.4.17 的末段与前导规则见文首。
- **穿身停顿**由 [Crossing](src/RienTiming.cs) 管理。[RienRender](src/RienRender.cs) 用 cursor 走整段，local 在 PauseAt 停 0.2 秒。普通穿身停在靶心，断空停在敌人身后。落空、原地出手和换手均跳过卡肉。
- **穿刺特效不停**仅 3、24、32、34、36 命中穿身时生效。人物停顿期间 EffectTime 连续取样约 1.5 帧原片，EffectAdvance 让墨光前送 26 个工程像素。恢复后 4 帧内人物追上，墨光顺势再进 10 像素。只移动特效，人物每帧按世界坐标重新定位。命中白闪仍留在靶心，音效、受击与结算跟原打点。改动后运行 [check_moves](tools/check_moves.cs) 检查 20、30、60、120 帧每秒的停身和特效前进。
- **穿刺距离**五种穿身的 ThroughReach 以戴面具断空 37 的收势脚点为准，穿过靶心后 365 工程像素，约 1.98 个身高。只延长实际穿身的那一刺。34 和 36 至少留两个采样点到位，避免 20 FPS 少走末帧。
- **断空时序**举镰时握柄聚光。8 在第 22 帧、37 在第 17 帧直接瞬移到身后，同时出现全长的 36° 细线。停顿结束后顺势前滑 42 个工程像素，刃面两帧内增宽提亮，银光沿刃滑过。空间 0.3 秒展开，0.3 秒满幅，0.6 秒复原。PaintSpace 全程保持 5.4 个身高的刃长，复原时只收细、变暗。墨尾从命中起半速播放，与白刃一起退尽。用 [bake.mjs](tools/bake.mjs) 的 `--clips=8,37` 导出纯墨层。握柄光和斜光独立生成，勿叠回旧银弧和靶心爆光。
- **背景错位**见 [RienRift](src/RienRift.cs) 和 [葬花参考](../可视化攻击目标/src/BladeScreenRift.cs)。亮刃前取一次战斗画面，两侧沿刃各偏移 0.46 个身高。用带横竖线的背景检查错位和复原。ClearBody 保护起手与收刀位置。复原时先平移，接近重合才降低取景透明度，避免双影。
- **突刺蓄力**看 [RienTiming](src/RienTiming.cs) 的 WindupEnd、PoseClip 和 SourceTime。长枪、刺剑、锥子后撤 8 帧即 0.2 秒。3 的第 12、18、33 帧对齐原 17、19、24，前两刺后定势三帧，借同态 32 的第 28 帧回腕再穿身。32 打点为 11、26，长枪 20 为 11、29。
- **蓄力光和击中光**取戴面具越身断空工程的 `import-rien-b6-masked_space_cut-charge`（从 0 计）。镰刀用第 3 帧 `charge.png`，突刺用第 7 帧 `thrust-charge.png`，细十字随手亮起且不旋转。用 [bake.mjs](tools/bake.mjs) 的 `--clips=1,3,6,15,20,24,32,34,36` 导出，42 共用 1。靶闪缩到 53%，不透明度乘 0.68，先于锋线绘制。[RienStrikeLight](src/RienStrikeLight.cs) 把穿身白闪放第 6 层，突刺锋线和尖光放第 7、8 层。单刺放大锋线，人物比例不变。
- **朝向与站位**以 [RienStage](src/RienStage.cs) 首次记录的各目标地面为准。穿刺 3、24、32、34、36 保持出手方向，24、32 切勿重新引入烘好的转身帧。突刺收势保留至下一分镜首帧或整招退出，结束和中断必须释放。鞭子 7、23、29 的末次下压与连续突刺的锋线见 [RienStrikeLight](src/RienStrikeLight.cs)。
- **特效播放**由构建脚本调用 [pack_film.py](tools/pack_film.py) 将 14 条高速分镜转换成按非透明区间存储的 RGBA 数据，原 PNG 工程保留。[RienFilm](src/RienFilm.cs) 复用相邻帧，透明边缘按预乘颜色插值。改过原资源要重新构建 DLL，运行 `tools/verify_partner.ps1 -Installed` 核对两套时间轴和内嵌数据。
- **突刺覆墨**导出时第 1 层先合成靶闪和刃面，人物放第 2 层，前景墨放第 9 层，压在运行时锋线之上。大片墨底保留 56% 不透明度，飞墨、墨丝、墨滴沿用原透明度。原工程和人物轨保留。
- **回归与演示**[0.4.12 加长穿刺](特效预览/里恩-0.4.12-空间斩与加长穿刺.mp4) 和 [0.4.11 原距离](特效预览/里恩-0.4.11-空间斩与五种穿刺.mp4) 按相同顺序合成。后台 Unity 以原版敌人模型核对双向落点、卡肉、墨光持续前移和断空收细。装备测试加载实际物品表，以模拟角色调用原生装卸、转交、重载并检查错误栏位和旧档迁移。测试进程跳过了属性和装备事件，实际存档的属性、完整战斗取景仍需在游戏中核对。沉沦和混乱值前移飘字见[巴士战斗框架](../巴士战斗框架/AI协作文档.md) 0.1.5。
- **测试**可用原版 Model_Enemy_003 的 funeralMonster1_Idle_1_150，见可视化攻击目标模组的特效编辑器缓存。测双向穿身、目标浮空后换手、鞭梢下压、错位合拢。勿在 BepInEx 的 Awake 中手动 Camera.Render，URP 此时可能尚未初始化。无窗口相机输出可能为空，须区分网格试算和实机取景。

## 连段、穿身和受击 · 0.4.6

- **素材索引**　[RienMoves.Source](src/RienMoves.cs) 的 40、41、42 分别为穿身斧、穿身锤、踏步平刺锥，使用 0、4、1 的素材。43 是盘镰后接的下劈，用 18 的高举与下压姿势。音轨按 AudioId 取。旧版轮换和拼点短版已停用。
- **每击有反馈，每段只结算一次。** [RienTiming](src/RienTiming.cs) 的 Beats 以 0 为首帧，按本地分镜的靶闪亮度、出刃与二次回锋核对。动作索引里的 contacts 标的是初闪，可能缺少后续打点。[RienActions](src/RienActions.cs) 让 19 接 43，Furioso 尾段依次为 17、18、19、43、37 或 8。前导动作仅传 RecoilOnly，最后一刀的末次亮峰才传 Hit。未命中不推人。[RienContact](src/RienContact.cs) 管理斜光、每击震动、上挑和长柄推距，复位时检查原模型与位置。
- **先看脚点曲线，再看帧率。** 穿身的水平位移按渲染时间连续取样，同姿势区间复用完整切图。已烘入残影的帧要单独保留。换手第 6 帧仍按原方案换位。用 [RienRender](src/RienRender.cs) 核对实战，以 [分镜索引](resource/战斗/演出/sequence.json) 和本地工程核对素材。长柄举落以 Pose 的姿势表为准，避免盘链前重复举鞭、盘镰后空手闪回。里恩受击与闪避直接切单张，死亡和昏迷保留旧序列。
- **攻击清晰度与遮挡**见 [分镜导出](tools/bake.mjs) 和 [播放](src/RienRender.cs)。用 `node tools/bake.mjs --poses` 从本地动作原图重烘所有独立人物轨。按画布四倍采样并裁掉透明边，姿势、逐帧 maskOffset / openOffset 与 sequence.json 同步更换。用原始眼位或脚点减去裁边偏移再翻转。人物跟随目标最外层有效 SortingGroup 的层和顺序，前景特效独立抬高。
- **重烘长柄**运行 `node tools/bake.mjs --long-poses`，只生成两态人物层和索引。宽画布基准 672×336，眼部在 (336, 160)，不改变原 480×576 双层特效。先检查新图透明边界、脚点和打点，备份后按索引同步 poses 及 sequence.json。最后用 `tools/verify_partner.ps1 -Installed` 核对轮换、打点、穿身和本机文件。无窗口 Unity 模拟角色能检查回调和复位，观感仍需在完整战斗中确认。

## 目标朝向、武器动作和回合效果 · 0.4.5

- **先抽武器，再抽表现。** [Rules](src/Rules.cs) 决定武器与伤害，[RienMoves](src/RienMoves.cs) 独立按首段、中段、末段和本招使用记录选动作。两态共用动作池，同一武器用完一轮再重复。锤和镰的拼点分支只在对抗时替换同名动作。见 [动作索引](resource/weapon-actions.json) 和 [分镜编号](resource/战斗/演出/sequence.json)。29 为过顶盘链，Furioso 第九段固定接 17、18、19 和戴面具 37 或摘面具 8，只有最后一刀结算。
- **先对脚点，再看人物。** [RienActions](src/RienActions.cs) 在检定后重新看相机右轴上的敌我位置。转火和自带穿身的衔接沿用当下所在侧。共用换手第 6 帧转到下一招首帧脚点。[RienRender](src/RienRender.cs) 按首帧轨迹判入场侧，工程角色槽只作兜底。原生待机朝右，两套准备朝左，阵位还可能镜像。参考卢西奥的 LucioShows.FaceReadyTarget。穿身后校正人物与望请改 [bake.mjs](tools/bake.mjs) 的 turnBody，勿把整幅和残影一起翻回去。仰身挑刺排除编辑器的 lifted 假人，由真实受击者短暂升降。
- **下回合效果**从框架的 [NextRoundBuffs](../巴士战斗框架/src/NextRoundBuffs.cs) 登记。当轮 HUD 只显示带遮罩的预览，由目标下回合开始事件发放。勿再建第二份队列。指令终端的击杀标记在受击前读取。双蛇杖实效为 886144，886147 只留表兼容旧档，由 [Prepare](src/RienGear.cs) 移除。心焰按自定义心 xin_glow 与原生 RTECustomAnimConfig 的 ShowCount × 0.1 / AnimSpeed 计，每帧 0.1 秒。
- **回归**运行 `tools/verify_partner.ps1 -Installed` 检查本机挂载及 [抽取、转向用例](tools/check_moves.cs)。本版在 Unity 无窗口测试进程里用模拟角色核对了双向首帧及中断复位、两组连段共 24 个分镜、2+1 层攻击等级提升合并预览和次轮实际叠层。未在玩家存档跑整场。

## Furioso 就绪、反击与镜头核对

- [战斗表](tools/combat_data.py) 的三种 Furioso 全部选原生 Enemy_All 一轮。「可视化攻击目标」读取行动的 Targets，执行时保留该名单。首段锁定指令对象，之后每段只抽一名仍合法的敌人。第九段的几刀共用一次结算。
- [就绪层](src/RienReady.cs) 保留原生呼吸，脚边墨焰放大 1.5 倍。摘面具 36 帧首尾交叠 9 帧，戴面具 124 帧交叠 15 帧，循环周期分别为 27 和 109 帧。选招已经蓄势，执行时直接从分镜 11 第 36 帧或 12 第 124 帧冲步，当前墨焰在原地淡出。帧号从零算。运行 `node tools/bake.mjs --ready` 后，两个 ready-*.frames 与 11.bin、12.bin 成套更新。
- [播放](src/RienRender.cs) 以 30 帧工程为基准。攻击人物、脚点和望按 40 帧每秒推进，命中附近刀光按瓦伦希娜的 50 帧每秒推进，偏差限定两帧，命中帧必须显示。换手仍为两倍速。双态待机只上下起伏。
- [分层烘焙](tools/bake.mjs) 用原片靶心定位。攻击前后景放大 1.5 倍，锥和锤子放大 2 倍。脚影、聚墨和握柄随人物保持原比例。36 组攻击各在人物轨后追加 8 帧纯墨，留在原地淡出 0.2 秒。不要把尾墨计入动作 count、音轨或命中。锥的长光带在角色身后，避免挡脸。旧版尺寸可对照[双态准备和攻击](特效预览/Furioso双态准备与攻击余墨.mp4)与[技能标记](特效预览/指令花-选招与行动槽局部测试.mp4)。
- 伙伴[不足之处填补3次](src/RienCounter.cs) 用 886133 技艺槽，图标见本地 Wiki「主线战斗9-50」60px-134710.png。动作槽去重和对抗参考瓦伦希娜模组的 LucioGuard、LucioAttack。防守斗殴胜免伤，败仍反击，伤害降低 80%，每段独立对闪避。按不同反击槽计数，在 [RienDamage.Direct](src/RienDamage.cs) 中按护甲和暴击等结算后的数值判定，低于 10 每槽减伤 5%，达到 10 时每槽改为 10%，下令时每槽获 1 层守护。减伤相加后统一取整，按锁定槽数计算，不随反击次数消耗。屋顶 Boss 使用「不足之处填补1次」，对抗失败伤害降低 95%，两段仅首段补缺，未触发不给计数。伙伴三次从反击开始时的未抽取集合独立抽，允许重复，全齐后九选一。每个未触发槽在回合末直接获得 3 层代行、10 层业，无需伪造抽取记录。反击不占普通手牌名额。
- [指令成瘾](src/RienAura.cs) 在摘面具待机时按参考图的脸部轮廓显示。原图与导出的原生角色朝向相反，随 open_idle 的帧号同步呼吸。改脚点时对照 [待机生成](tools/partner_frames.ps1) 和 [参考图](resource/战斗/演出/addiction.png) 一起校准。[新版录屏](特效预览/指令成瘾-鬼脸停留1.5秒.mp4) 约 2.2 秒触发成瘾，5 秒叠加准备墨焰。FaceAlpha 在进入成瘾待机后淡入 0.25 秒，完整停留 1.5 秒，淡出 0.25 秒，原脸保持 0.5 秒后循环。切换呼吸帧和就绪墨焰不能重置计时。对照 [第 202 帧](特效预览/指令成瘾-额角核对.png) 看额角是否露白。

## 人物双态与共用特效 · 0.4.3

- 先看 [动作索引](resource/weapon-actions.json) 和本地 SD 原图集。1347 戴面具，1348 摘面具。左右脸、文件后缀和技能版本均不能代替形态。锤子背身上抡的戴面具图是 `skill3_14,15_#7676.png`，B2 和 B9 的工程都要核对。
- [基础动作](tools/partner_frames.ps1) 在原键和 `open_` 键各建 15 组。两套反应从 [分镜帧表](tools/reaction-frames.json) 取脚点。[运行入口](src/RienReactions.cs) 沿用瓦伦希娜工程的 LucioReactions，把原版 Hit 和 Dodge 接到精灵动画。死亡复用受击到最后一张后仰姿势，失能停在该帧。禁止异步回正覆盖死亡或下一动作。
- 锁血当回合仍戴面具，实际获得「灼烧着的伤口」后才切换。成瘾的计数、加速、红脸和 Furioso 增益只在摘面具后生效。复测时包括战后恢复假面、低血量跨战斗、回身和末段连续镰刀。
- 武器和换手分镜按「后景、人物、前景」合成。两态共用一条特效、位移和命中轨，角色与角色残影单独切换。10 为摘面具过渡，11、12 是两种不同的准备动作。Spine 05 仍按下文的原流程导入前后层，播放端直接读透明帧。详见 [烘焙工具](tools/bake.mjs) 与 [运行渲染](src/RienRender.cs)。
- 一至九在 [里恩音频](src/RienAudio.cs) 解码 `01 自动播报/代行报数/` 时仅增益一次，乘 1.5 后平滑限峰。不要再调总音量。

## 动作跟随和指令表现 · 0.4.2

- 优先复用原版与本地同类角色的做法。战斗中 HUD 的 `HUDElement.FollowRolePos` 读取原生角色的头、脚和前后锚点。[RienActions](src/RienActions.cs) 用框架的 `CombatMotion.Actor` 记录整招起点，[RienRender](src/RienRender.cs) 把实际根节点移动到分镜脚点。原点只读一次，避免受击者把整段画面带走。整招结束或打断统一复位，换位不能改逻辑阵位。
- 目标反馈对照瓦伦希娜工程 `src/LucioShows.cs` 的 HitReaction 和 `resource/lucio-shows.json`，三帧推退、十帧内收回。只有真实命中触发，连砍的演出帧不另算伤害。待机参考 `ValennaPoses.IdleBreathShift`，见 [partner_frames.ps1](tools/partner_frames.ps1)。检查 24 帧上身起伏、脚点和躯干衔接。
- 先看本地「主线战斗 9-50」里恩技能表和「李箱蜘蛛巢食指父辈」解放图，再看 `E:/lim/_save/素材库/_状态图标`。四条指令均用用户指定的蓝色终端。强壮用 Enhancement 红箭头。解放三个阶段分别用圆心、交叉光、宽星芒，直接引用 886163–886165 的图。目标花缩为先前的 2/3。[技能标记](src/RienStamp.cs) 沿用框架的技能原色，不额外染蓝。选招花瓣尖端越过上下边线，头顶行动槽按图标定尺寸，周围的解放粒子尺寸翻倍。检查切牌和取消选择。
- 神话投影上栏沿用原生 Text_Des，详情 110 宽、字号 6、两行，横格 80 宽、三行。保留预制体锚点和自动高度。技能每个独立效果单列，期限在风味前，见[描述规范](技能描述规范.md)。

## 选招指令与图标 · 0.4.1

- [RienTurns](src/RienTurns.cs) 在 `BeforeRoundStart` 发指令。原版 `BattleFightContent.EnterPhase` 在首轮 LookStage、随后 PreprepareStage 发这个事件，等到 `RoundStart` 玩家已选完。按轮去重，重开菜单不能重抽。按手牌位置随机标两张，同名牌分开算。Furioso 就绪时固定占其中一张。
- 候选、已选和取消分别核对 [RienActions](src/RienActions.cs)、[RienStamp](src/RienStamp.cs) 与框架的 `ActionIconChanged`。技能框有绿、蓝、天蓝、红四档，警告独立。目标花与技能花取自用户两张不同的参考图，原图存于 `resource/战斗/演出/order-target.png` 和 `order-petal.png`。文字用屏幕整像素定位，检查胸前跳字、头顶 `_CLEAR_` 和半透明底框。
- 固定特质后，两栏的状态都可继续点开。返回要恢复先前的滚动位置。886149「心——里恩」只展示规则，886158 的获得与结算见上方「食指与心」。装备直赋和复用见 [RienGearText](src/RienGearText.cs)。神话投影按原版上方描述、下方效果填写，测图鉴时连同背包一起核对。
- 图标回归请同时加载瓦伦希娜。双蛇杖切到「粉碎声音，踏平思维」再切回来，三次应分别为 4、19、4 个图标。窄栏换行时也应跟紧状态名。风味沿用瓦伦希娜的棕色斜体，见[描述规范](技能描述规范.md)。

## 特质阅读和战斗反馈 · 0.4.0

- 悬停预览沿用原版。点里恩特质才固定，双栏各自支持拖动、滚轮和翻页。点解放、指令或武器下划线看右栏，Esc 先返回再关闭。用户选用手动翻页。原版悬停也调用 `OnTraitClick`，所以在 [RienTraitHooks](src/RienTraitHooks.cs) 绑定实际按钮。固定页独立于原版鼠标移出时关闭的对象，见 [RienTraitReader](src/RienTraitReader.cs)。
- 文字以[描述规范](技能描述规范.md)与 [combat_data.py](tools/combat_data.py) 为准。悬浮副栏直接赋值时须补 `BusApi.Decorate`。图标占位紧接六位颜色标签，[RienTraitLinks](src/RienTraitLinks.cs) 在实际文字网格中取点击范围。用 [verify_combat.py](tools/verify_combat.py) 检查全部可展开词条。
- 假面、西装分别走原版 Book、Cloth 两个专用格。旧档占位有不可卸的物品时保留原格，不强摘。假面转伤口只改装备实例显示，状态继续结算效果。图鉴单独用 [RienMythArt](src/RienMythArt.cs) 排版。攻击只显示本人的手牌及已就绪的对应大招，[RienStamp](src/RienStamp.cs) 按牌位同步候选和已选的蓝花。每段先挂武器状态，段落结束时清掉。
- [指令参考视频](https://www.bilibili.com/video/BV11VcjzrEP6/) 约 28 秒。完成提示定格为 `_CLEAR_`，两侧均为下划线。点阵动画见 [RienDisplay](src/RienDisplay.cs)，目标花和三级解放拖尾见 [RienAura](src/RienAura.cs)。[心焰](src/RienHeart.cs) 在构建时内嵌相邻「自定义心」的 20 帧，游戏内不新增依赖。516×638 图的脚点从左上量为 (258,489)，Unity 从左下量为 (258,149)。回归要看待机、穿身和收势。
- 音源复核要把解码波形与本地 FMOD 音源逐条比对，再试听报数。先前部分 `Sound_ReadData` 缓存时长正确却缺开头、尾部爆音。改按子音频索引用 `Sound_Lock` 取 PCM，保留原路径，已核对 195 条。测试宿主音源指针用 `.rienpath`，避免游戏把路径当作 ES3 数据读取。

- 后台回归在测试进程内加载真实 UGC 表，用模拟面板触发列表按钮，再调用原生 `CloseTriatInfo`。本次双蛇杖为两页、9 个武器链接，已测首词、拖动、翻页往返和 Esc。另测 50 行五页往返、40 组补丁、17 句 Unity 解码和心焰脚点。实机仍要看不同分辨率与完整战斗。构建临时副本按日归入 `temp/可直接删除`，保留外面的本机挂载清单。

## 指令完成音效 · 0.3.2

[传呼机音效原视频](https://www.bilibili.com/video/BV1xLfsBxEK8/) 的最后一次完整播放截自 4.830–6.290 秒。[指令完成 CLEAR](<resource/sound/04 战斗音效/指令/指令完成 CLEAR.ogg>) 是 48 kHz 立体声。索引键 `rien_order_clear`。自 0.4.0 起，新指令出现和成功结算时都与各自的点阵动画同步起播一次，走音效通道，保留胜利时的尾音。更换时直接替换同路径的 Ogg 并重启，勿再给技能音轨重复添加。入口见 `RienDisplay.cs` 的 `Aura.Text` 和 `RienAudio.cs` 的 `Sound.OrderText`。

## 战斗语音与音轨

本机后台复核了 53 张表、26 组补丁、17 句自动播报的 Unity 解码和有效采样、解放与就绪去重。隔离调用受击和最终扣血入口，检查了输入 0、1、999、无理智追伤、队友和移除特质。编辑器已验证分镜、音轨保存和回读。实际对战中的响度、字幕位置和连招衔接仍需试听。

- 双击 [打开里恩特效编辑器.cmd](打开里恩特效编辑器.cmd)。13 条整招轨道从起手开始计时，只展示一个代表分镜。跟着抽取动作播放的声音放在对应的 28 条武器音轨。另有 4 条共用轨道。两种轨道会同时生效，同一音效只放一处。按原工程帧号对齐，回身衔接 2 倍速，Replica 冲步 1.3 倍速，冲步之前的蓄势音不补播。组 0 全播放，同一非零组每次随机抽一个。
- [编辑器配置](tools/rien-editor.json) 接入本机游戏和源工程。音轨保存到 `resource/skill-audio/<编号>.json`，整招 886121–886133，武器和共用动作取 RienMoves.AudioId，详见文首。动作表增删或重排时同步核对编号和分镜。运行中的本机测试宿主下次施放重读音轨。正式包要带 `resource/sound`、`resource/voice-subtitles.json` 和已保存的音轨，切勿打包挂载脚本生成的 `plugins/RienPartner.Local.rienpath`。
- 自动播报由 [Announcements.cs](src/Announcements.cs)、[RienTurns.cs](src/RienTurns.cs) 和 [RienAudio.cs](src/RienAudio.cs) 处理。编辑器中「01 自动播报」仅供试听，无需重复绑定。以本机 Limbus Company 的 `Lang/LLC_zh-CN/BattleSpeechBubbleDlg-a1c9p3.json` 里 9SV-BAT17 为里恩台词依据。Wiki 李箱蜘蛛巢食指父辈只用于比对时机。原声来自本机 FMOD，文件、出处和现有台词见 [语音索引](resource/voice-subtitles.json)。没有台词的短音保留空字幕。
- 新武器使代行实际增加一层才报 10–18，对应一至九。成瘾直接填满不补数。解放 I、II 在获得后的回合开始播 03、04，III 获得当下触发 05，每阶段每战一次。Replica 首次和再次就绪分别 22、23，Crescendo 31、32，Lacrimosa 35。保留就绪状态不重播。自动语音依次播放，失效的就绪提醒丢弃。相撞的手动技能语音跳过，音效照常，战斗结束或重开清空。
- 屋顶敌方另有[使用技能的台词表](里恩配音时间表.md#屋顶敌方出招)，优先看本地「食指父辈-里恩」音频栏。第一段有效攻击在 Draw 报数之前调用 Sound.Attack，后续段和反击不补。手配整招台词优先。友方的技能台词仍由编辑器配置。
- 0.4.16 已移除演出测试开关、固定 1 点、沉沦伤害拦截和 Furioso 暂缓流血燃烧的逻辑。886148 只留无文字、无事件的兼容表，旧档清理见上方「旧档空白特质」。

## 伙伴战斗 · 0.3.0

本机 Unity 后台检查通过 52 张表、25 组补丁、标签和警告等级，29 组演出逐组解码首帧。尚未在玩家回合完整跑完九段。人物模型切换测试宿主为 3031614456。正式版框架从工坊 3854908953 更新，最低版本见文首。

- 职业「神谕代行者」和标签在 [伙伴.json](resource/伙伴.json)。伙伴 886101 与屋顶敌方 886301 共用四个关键词，按用户指定顺序为「神谕代行者、手指、食指、蜘蛛巢」。构建后由 verify_combat.py、verify_roof.py 核对两张表。9-50 两阶段的黄色单叹号归食指父辈，指令之意和神谕终端为红色三叹号，指令执行为橙色双叹号。三档普通招式中只有第三档显示双叹号。Replica 和 Crescendo 标三叹号，Lacrimosa 在 9-50 没有单独的警告。三者都算强力技能。
- 伙伴依赖巴士战斗框架 0.2.0。通用状态由框架单独登记，见[接口手册](../巴士战斗框架/接口手册.md)。使用方不要重复结算沉沦、业、威力和望。
- 规则优先级为用户明确修订、9-50 原版角色、李箱食指父辈页、其他伙伴工程。风味只用本地 Wiki 原文，见 [原文索引](resource/战斗/原文.json)。同特质的两段都保留。四条指令统一写作「指令【终端】I」至「指令【终端】IV」，期限句排在风味之后。第九枚硬币取自李箱页的 30px-硬币9.png。
- [RienGear](src/RienGear.cs) 装备和警告，[RienTurns](src/RienTurns.cs) 指令、锁血和跨战斗计数，[RienActions](src/RienActions.cs) 指令标记、转火和逐段命中，[RienDamage](src/RienDamage.cs) 伤害骰及承伤，[Rules](src/Rules.cs) 权重和上限。普通手牌按 4/3/2 抽档，再等权选技能名和图标。两枚指令标记按牌位区分。装备骰子显示全部九招。
- 偏好只将对应武器权重调至 115，其他仍为 100。鞭属打击，镰属斩击。业按比例降低匹配组概率，上限减半。三种 Furioso 前八段都可重复，末段整套镰刀只结算一次。双蛇杖特质的速度 +25 常驻。只在回合开始检查九层代行，锁血回合不再扣血，下回合摘面具。
- [RienRender](src/RienRender.cs) 负责透明帧、接触时点和武器锚点，[RienAura](src/RienAura.cs) 负责花、花瓣、指令屏和成瘾。基础动作不画金环，只有实际生成「望」才叠加金环，每层一个。普通攻击不使用常驻金环。
- 修改分镜先更新 [动作索引](resource/weapon-actions.json) 和 [姿势配对](tools/pose-forms.json)。运行 `node tools/bake.mjs` 输出到模组 temp 下独立目录，改摘面具过渡时加 `--full`。用 `--clips=24,29` 可单独重建指定编号，此时只合并输出目录的增量图，保留其余分镜引用的 PNG。先备份，再同步数字 bin、ready-*.frames、poses 和 sequence.json 到 resource/战斗/演出。上半张是后景，下半张是前景，人物按内容去重。保留同级指令等 PNG，不要带入 Chrome 缓存。用 verify_combat.py 核对后再构建和挂载。
- 改装备、技能、特质和 Buff 表请改 [combat_data.py](tools/combat_data.py)。构建顺序为前置 tools/build.ps1 -Tests、里恩 tools/build_partner.ps1、tools/verify_partner.ps1。再运行 `py -3.11 -B tools/verify_combat.py` 核对引用、风味、段数与帧文件。ES3 把中文弯双引号也视作分隔符。游戏配置回退文字使用「」，DLL 内嵌本地化和来源 JSON 保留原文。只做 Python 解析会漏掉这种错误。完整战斗验收还要看进场旧伙伴、标记与转火、无理智敌人、60% 锁血、40% 形态、跨战斗九层、三形态收尾。静态读表通过不能替代这些检查。

- 查图优先看[本地 9-50 图鉴](resource/状态图标/图鉴.html)，再按[素材索引](resource/状态图标/索引.json)查 E:/lim/_save/素材库/_状态图标。Wiki 负责核对词条与阶段，解包 PNG 提供原图。03 是手半剑，06 是大剑。图库含同战斗其他角色状态，不能据此给里恩加效果。

## 可控伙伴 · 2026-12-12

[基础动作与属性预览](特效预览/里恩伙伴-基础动作.mp4)用正式插件里的高清序列和伙伴表导出。里恩（`PartnerData/886101`）默认为戴面具形态，幕间解锁，战斗可控。基础行动 100 保留，伙伴进入模组时补齐装备。

- [伙伴配置](resource/伙伴.json)是中英文称谓、六维和技能值的来源。参考瓦伦希娜、卢西奥的伙伴表和瓦伦希娜自身加成，以敏捷、斗殴、运动见长。力量 70、敏捷 75、智力 60、意志 70、体质 75、幸运 50。旧伙伴按存档标识补发，避免读档重复发放。
- [头像与参考](resource/头像/制作记录.md)使用 64×64 透明 PNG。人物帧以本地 Wiki 9-50 戴面具站姿和本模组左脸素材为准。[导出脚本](tools/partner_frames.ps1)按原分镜脚点转为原生朝右，呼吸保持下半身固定。原版成年亚南可见高 51 像素，里恩约 52 像素。原生图 64 PPU，[里恩插件](src/RienPartner.cs)只替换 `rien_p_*` 对应高清帧，550 PPU，另处理职业称谓和双语。不要再套瓦伦希娜的强制翻面。
- PowerShell 7 依次运行 `tools/build_partner.ps1`、`tools/verify_partner.ps1`，游戏退出时运行 `tools/test_install.ps1`、`tools/verify_partner.ps1 -Installed`。构建复用卢西奥模型表结构及跑团伙伴的纹理登记工具，运行时只用本模组资源和现有插件加载器。游戏内容在 `Project_Depersonal` 和 `plugins/RienPartner.dll`，上层 `Assets` 仍供特效编辑器使用。预览入口为 `tools/preview_partner.ps1`。
- 本地试挂于已启用的「人物模型切换 Re2.0」目录 `3031614456`，可用 `tools/test_install.ps1 -Unmount` 撤挂。保留 `temp/里恩伙伴-本机挂载清单.json`。 仅供本机联调。

## Furioso-Replica 连段试演

### 已认可的换手节奏 · 2026-12-12

[双速换手与瞬移试演](特效预览/Furioso-Replica-双速换手与瞬移.mp4) · [四次换手半速对照](特效预览/Furioso-Replica-四次换手半速对照.mp4) · [动作覆盖与待核项](参考视频武器动作盘点.md)。同一组抽签，新版 491 帧。以下做法用于后续连段，当前只在编辑器试演验证。

- **只加速换手。** 先扣掉下一招自带的重复聚墨，再按两倍速采样回身。手斧起手自带的 3 帧缩成 2 帧，四次独立回身由 11、9、6、9 帧改为 6、4、3、5 帧。保留收臂、聚墨和落脚，攻击与命中沿用各自的原速，用新起点重算整段的命中帧。共用 11 帧源动作保留。
- **换边要接住上一招的余势。** 以对练脚点为基准，从上一招收脚处起身，在墨最浓时切到另一侧，落脚对齐下一招起势。人物和随身墨一起转向，原地残影、前一招的余墨和靶光留在原侧。瞬移前 1 帧引出细墨，之后约 5 帧散尽，不加受击闪光。先拉开镜头给落点留空间，尤其检查长枪进出画面的两帧。
- **中段随机，镰刀收尾固定。** 本片第 200、262、294、336 帧换边，长枪、锤子、刺剑、镰刀依次站在靶的右、左、右、左。换抽签后按实际起落点重排，已有越身的招式避免再翻一次。第 339 帧起连续用原片 1812–1963 帧的连砍、盘镰、穿身突刺，段内不插换手。最后命中在第 457 帧。
- **复核与复现。** 原速看整套重心，半速按各次回身首帧对齐比较。用 `D:/codexmcp/rien_furioso_blink_1212.py` 生成 `双速连段.json`，同名 `.mjs` 从工作区直接编码，`rien_furioso_blink_compare_1212.py` 生成对照。样片帧号从 0 起，只适用于这次抽签。

### 初版 · 同侧换手

[戴面具版随机连段](特效预览/Furioso-Replica-随机连段试演.mp4)为编辑器试演，30 帧/秒，共 509 帧，无声。原片手半剑越身开场后，本次抽到手斧、长枪、锤子、刺剑。抽取结果只用于这条样片，未写入战斗逻辑。

- **固定收尾**从样片第 357 帧（11.90 秒）开始，按原片第 1812–1963 帧连续接镰刀回环连扫、举镰横扫、低身连扫接盘镰、越身突刺。中间不插换手。第 475 帧是最后一次命中。
- 换武器时用共用回身聚墨调整脚点，按下一招起手裁掉重复等待。镜头以同一对练脚点为基准，穿身前提前跟移。重放本次抽签用 `D:/codexmcp/rien_furioso_sequence_1212.py` 生成 `连段.json`，再传给同目录的 `rien_furioso_stage_1212.mjs` 逐帧渲染。换抽签组合时需重校朝向、距离与镜头。

## 当前版 · 金属流光与换手回旋

[九把武器同速对照及慢放](特效预览/九把武器-金属流光与回旋.mp4)的第三栏为当前工程。末尾从 41.23 秒起以三分之一速度复看换鞭和镰刀收势。[关键帧](video/鞭镰回旋-原片与调整前后.jpg)标了原片帧号。下方旧合辑保留制作过程。

- 36 份武器分镜分别处理刃腹、窄脊与锋线。亮面沿弧滑动，深色折面留出间隔。摘面具时海蓝更亮，穿身镰刀仍用银白内圈。起手墨、脚边焰和靶光保持原有材质。三条鞭子的回旋都拆成前后两段，过顶盘链在工程第 17–32 帧接入，手腕转过后再向右放链。
- 连抽镰刀第 22–25 帧用已有的 `b11_again_3_catch`，面向右靶，镰头甩向左后方。第 26 帧接 `b11_again_0_open` 与共用聚墨首帧。对应原片 2720–2724。索引中 `catch5`、`open6` 都是收势事件，唯一命中仍在第 14 帧。旧稿的 `back5` 不再使用。
- 生成和检查入口在 `D:/codexmcp/` 的 `rien_molten_1212.py`、`rien_orbits_1212.py`、`rien_metal_reel_1212.py`。已有工程可直接编辑。批量重建以首轮复校后工程为输入，各武器只施加一次材质变换。逐组后台渲染，核验完只将本次临时产物和临时备份归入 `temp/可直接删除`。原始切图备份与仍在使用的文件放在该目录之外。

## 复校版工程与预览

[九把武器同速对照](特效预览/九把武器-原片与复校前后.mp4)并排播放原片、复校前和复校后的运镜画面。以 [动作索引](resource/weapon-actions.json) 指向的 36 份武器工程和同名 GIF 为准。下文各批次视频、局部特写保留当时的版本，固定镜头可在编辑器关闭预览运镜查看。

- 30 个独立动作和 6 个变体保留原角色轨、脚点与 41 个接触时点。靶心蓝晕、白芯斜芒和飞片分轨，强度按原片区分。没有登记靶闪的三段只修刃光和墨迹。不能按新增图层数推算伤害次数。
- 摘面具的大剑、手半剑和回环镰刀沿刃转蓝，膝边压刃保留前景覆墨。穿身镰刀沿用银白内锋和细海蓝边。墨滴从实际边缘飞离，晚于亮刃落下。Furioso-Replica 的[戴面具准备](特效预览/Furioso-Replica%20戴面具准备%20Spine05/戴面具准备.gif)在原有 Spine 05 后层另加两段连续的放射墨刺，沿用第 124 帧的冲步。
- 后续改动优先直接打开现有工程。复校脚本在 `D:/codexmcp/`，`rien_film_impacts_1212.py` 按原片帧定义命中，`rien_film_surfaces_1212.py` 调刃面与散墨，`rien_prep_radial_1212.py` 处理蓄势。批量用 `rien_restore_batch_1212.py` 时须从复校前的阶段工程开始，不能重复叠加 `import-film-*`。实导用 `rien_two_cameras_1212.mjs`，清单和校对图放到模组 temp 独立目录。较早的无镜头工程只需固定视野。
- 镰刀 C 左仍待原片确认，见[六帧辨认图](video/镰刀C行-翻柄与垂刃对照.jpg)和[认片结论](参考视频武器动作盘点.md)。不要据导出编号推定动作顺序。

## 已确认的演出设计

里恩的攻击动作按武器制作。同一技能的每段攻击从九把武器的动作中抽取符合该段条件的动作，因此多次使用同一技能可以播出不同动作。首抽、连续抽取与 Furioso 固定收尾按下列认片记录区分。素材文件名里的 `skill1`、`skill2`、`skill3` 是导出时的原名。

- 动作与特效的顺序以[本地技能演示原片](video/39982270738-1-192.mp4)为准。原片为 30 fps，逐帧分别记录出手、墨迹初现、金属刀光亮起及消退。原片覆盖到的武器优先做入特效编辑器，供 GIF 审看。
- 戴面具与摘面具共用同一把武器的动作、脚点、命中时点和镜头轨。先制作原片中能看清的一种形态，另一种替换对应的人物切图并调色。戴面具时以黑墨、银白和少量冷蓝为主，摘面具后海蓝更亮。摘面具的背后金焰继续引用「自定义心」的 `xin_glow`。音效由用户处理。
- 接入游戏时，用同一战场和相机下的原版成年男性调查员作模型大小参照。按站立姿势的脚底到头顶对比，排除武器、拖尾和特效占用的像素，再统一换算左右脸与出招帧的每单位像素数，核对换姿时脚底和站位。

部分招式可以让窄副锋领先换姿一至两帧，收势后留少量碎墨、余芒继续变化。先选发力特别快或收刀后原靶仍清楚的地方试，分别调整副锋和残墨的轨道。主刃与首次可辨靶光按原片重拍核对，原速看节奏、固定镜头看接点。

## 共用换武器衔接

里恩每次攻击后会回身缩起，等墨水凝成下一把武器。按前后姿势确定换武器的边界，按靶上独立出现的大蓝白受击光辨认伤害段；一次大闪跨过多个画面时只记一次。首抽镰刀和连续再抽镰刀分别对照原片 2666、2698 帧附近，Furioso 固定镰刀收尾对照 1812–1963 帧。

[共用回身聚墨](特效预览/回身聚墨-原片与编辑器实接.mp4)用原片 523–533 帧，索引为 `specialActions.shared_weapon_ink_handoff`。两种形态的模型动作键分别是 `shared_turn_ink_masked`、`shared_turn_ink_unmasked`；同一动作内部第 6 帧提膝，第 11 帧交给下一招。两种形态均保留原片墨色，摘面具另配背后金焰。四条墨轨以演员脚点定位，重用时随演员一同放到对应侧；若整招水平翻面，同步翻墨轨并取反横向偏移。接已有起手时替换重复的蓄墨帧。原速影片末尾在编辑器中实际接回锤子低扫。重建入口为 `D:/codexmcp/rien_shared_weapon_handoff_1211.py`。

## 第十二批 · 大剑膝边压刃、转换与反应

大剑在原片 2506 帧镜像朝右压到膝边，脚点取人物承重脚，剑尖在脚底以下。出刃叠放顺序从后到前为厚墨底、银蓝剑光、翻过刃面的湿墨与飞滴。弧顶的墨片会局部遮断银脊，右靶白芯对第 2509 帧，刃光先退，墨弧和墨滴随后散尽。[原片与编辑器对照](特效预览/大剑膝边压刃-原片与两种镜头.mp4)

摘面具 `mask_transition`、受击 `received_hit`、闪避 `evade_step` 在动作索引的 `specialActions` 下。面具转换只制作摘下的方向。受击、闪避各保留戴面具和摘面具两种形态。`source.timingStatus` 为 `authored-preview` 时，帧长仍待动作录像复核。原始姿势在 `resource/sd/左脸/面具演出`、`左脸/基础动作`，成对切图按手势、脸与鞋的位置配对。重建入口为 `D:/codexmcp/rien_knee_mask_reactions_1211.py`。各版本预览和镰刀 C 左图的待认提示见[动作盘点](参考视频武器动作盘点.md)。

## 第十一批 · 首抽、连抽与两段突刺

[六段原片与编辑器同速对照](特效预览/第十一批武器-原片与两种镜头.mp4)覆盖手斧低挥、镰刀首抽与连抽、手半剑单手斜垂收剑和刺剑两段贯穿。原帧与受击时点见[武器动作盘点](参考视频武器动作盘点.md)。两条首抽镰刀来自不同示例，摘面具示例在两次出弧之间留的时间较长。要给同一示例换面具，沿用该工程的原时序，换人物与刃缘颜色即可。

改刀光时，用同一帧、同一镜头比较人物身高与挥弧跨度，并分别看亮刃、背光面和外侧破墨。此批手斧沿低位斜切拉长，镰刀两向展开，手半剑在靶侧翻出单边亮锋。刺剑第一刺仍细，第二刺在贯穿时展开两缕错位刃光。首抽镰刀接连抽时，余锋和墨滴都要续播上一帧的进度。见[四把武器修订前后同帧图](特效预览/第十一批-刃光修订前后.jpg)。

连续抽镰可按原片 2697 → 2698 直接接到换握。接点上，上一道弧的墨仍在退，角色已经开始回身。低挥手斧在 522 帧收住，可直接衔接 523 帧开始的共用聚墨。刺剑的两次靶光分别挂在工程第 16、31 帧，中间留出回腕的姿势。接到战斗时按索引取对应打点。

制作脚本为 `D:/codexmcp/rien_eleventh_batch_1211.py`，原片墨屑与弧线在 `D:/codexmcp/rien_b11_surface_1211.py`，银白刃面、脱开的海蓝余锋和碰撞碎光在 `D:/codexmcp/rien_b11_edge_light_1211.py`，编辑器实导与增量装配在 `D:/codexmcp/rien_b11_review_1211.py`。重建时把输出放在模组 temp 下独立工作目录的「定稿」子目录。复核工具的 model、render、deliver、validate 四步使用该工作目录。角色模型和脚点按动作键合并。

## 编辑器分镜与原片索引

第十批后的[待认动作清单](参考视频武器动作盘点.md)和[原始姿势对照图](video/待认动作-姿势对照.jpg)使用同一组 A–J 编号。认片时把起手、是否越靶和收势一起核对；同姿势的左右脸、面具变体或鞭链形变只作对应参照。

01 手斧、02 锥、03 手半剑已完成第一种形态的编辑器分镜。[本批运镜与固定镜头对照](特效预览/三把武器-原片与两种镜头.mp4)三栏均以原片 30 fps 同速播放。第二批已新增手半剑越身回斩、刺剑仰身挑刺和锤子背身上抡。[第二批三栏同速对照](特效预览/第二批武器-原片与两种镜头.mp4) · [后续武器动作盘点](参考视频武器动作盘点.md)

[特效预览目录](特效预览)里的 `.vfx.json` 可从项目的[人物特效编辑器](../../tools/vfx-editor/Agent自查指南.md)打开，同名 GIF 来自编辑器画布。预览对手使用原版「成年亚南」的待机模型（`Model_Hero_000`）。关掉画布上的「预览运镜」可以检查人物脚点和墨迹位置。固定镜头下，两人站直时从头顶到脚底的可见高度均为 184 像素。正式游戏中的每单位像素数仍需同场、同相机校准。

| 预览 | 原片范围（30 fps，从第 0 帧计） | 动作与特效时点 |
| --- | --- | --- |
| 手斧 · 摘面具 | 3403–3415 | 3406 背身高举、蓝弧和左靶爆光同拍。3413 短柄上方仍有弧光遮挡，斧头取本地共用背身切图。最后两帧维持高举，人物保持原色。 |
| 锥 · 摘面具 | 2304–2341 | 2304 单脚持柄，2310 开步，2317 伸锥并展线，2319 靶侧斜芒开始入画，2322 已能看清白芯，2341 仍维持伸锥。 |
| 手半剑 · 戴面具 | 885–926 | 885 双手已过头，896 压身落剑，899 靶侧白芒入画。908 后刃光退成墨弧，926 仍保持低姿。 |
| 大剑 · 戴面具 | 394–435 | 396 伸手，409 墨纹绕腰，417 大剑越肩，425 落刃，426–428 金属边与命中闪亮起 |
| 刺剑 · 戴面具 | 346–393 | 349 聚墨，358–360 横剑预备，361 双高度刺线，362 首次靶点闪，373 切回单剑定姿 |
| 锤子 · 戴面具 | 523–560 | 529 单脚蓄力，534 开腿挥锤并出现低位横弧，537–538 命中峰，544 起以碎墨为主 |
| 长枪 · 摘面具 | 3214–3235 | 3220 先伸黑锥长枪，3222 海蓝枪轨，3224 竖向冲击环，3226 靶点星闪 |
| 鞭子 · 摘面具 | 2206–2245 | 2210 将鞭链抛向后方，2214 换姿并起大弧，2218 靶点星闪，2226 蓝光随鞭链扫过低沿 |
| 镰刀 · 摘面具 | 3737–3785 | 3739 手位预闪，3750 举镰，3755 斩出，3760 靶点星闪，3762 收镰并留横向残光 |

### 二修的取帧和分层

六段照原片每秒 30 帧制作。[同速对照影片](特效预览/六把武器-原片与编辑器同速对照.mp4)左栏为原片、右栏为当前编辑器，逐帧共用一条时钟，依次播放刺剑 346–383、锤子 523–555、大剑 395–435、长枪 3213–3238、鞭子 2208–2242、镰刀 3735–3785。区间含两端。去掉了首轮为单招演示添加的待机和回位。用于武器抽取的起手、收尾条件仍由用户后续梳理。

- **墨水的形态。** 用户指出首轮像黑烟。以大剑第 412、417 和 423 帧为准，检查腰前是否有成片的浓墨、能透出背景的不规则孔口，以及被拉长后才断掉的笔锋。分别对齐角色与镜头，取绕腰墨的前后缘制作透明层，按刺剑、锤子、长枪与鞭子的实际姿势重新摆放。局部笔尖、飞溅、刃面纹理仍用 `resource/sd/共用特效`。墨的主体靠形状破开、变细和离散来收束。
- **各把武器的重拍。** 刺剑保留高低刺线和强弱不同的三个打点。锤子低位横扫的白芯在前几帧最宽，深色刃缘随即露出。大剑落刃后 3 帧靶点亮起。长枪先伸黑锥，随后才有海蓝枪轨、竖向冲击环和白芯。鞭子的首次抛出和第 2226 帧的低沿续甩分别发力。镰刀预闪、越身、左靶爆光和落镰各用独立图层。锤子第 523–528 帧被墨遮住的姿势，暂用同侧蓄力切图衔接。
- **运镜与颜色。** 预览镜头跟随举刃、命中和拉远，按编辑器双人对练的构图调整近景幅度。镜头键保存在工程的 `stage.camera.keys`。透明特效帧按战场挂点导出，预览镜头只参与画布和检查图。戴面具时看第 365 帧刺剑尖附近天蓝与银白的分界，摘面具后同时看刀光与墨锋的海蓝。背后金焰继续引用「自定义心」，音轨留空。

**镰刀收尾要穿到目标身后。** 原片第 3737 帧，蓝靶在里恩右边；到第 3772 帧，靶已经在他左边。第 3755 帧原位留影，第 3759 帧先闪一条细切线，第 3760 帧画面出现上下错开的两截黑边，然后靶点爆亮、里恩在另一侧现身收镰。第 3772 帧仍有一条长斜痕钉在原来的靶位。编辑器保持左往右穿身。摘面具版在 3755–3756 举镰冲步，3757 贴靶前切收势，3758 穿过靶位，3760 仍由原靶位触发爆光。参考另外一次戴面具的穿身可看第 1910–1963 帧。`rien_revision_finisher.py` 提供原版分镜与切面，`rien_scythe_visible_pass.py` 的 `revise` 同步可见姿势、脚点和长墨尾，其模型按键合并。`stage.fracture` 让当前画面的两侧在命中瞬间沿切面错开，透明素材导出仍使用世界坐标。接入游戏时，要以实际敌人的站位计算穿身终点和受击点，保持切痕落在原靶位。

预览模型动作表在 `Assets/Resources/Config/Game/RoleModel/rien_editor_preview.txt`，逐帧脚点在 `Assets/Resources/Texture/RoleModel/里恩武器动作预览/pose-pivots.json`。二修生成入口为 `D:\codexmcp\rien_revision_build.py`，武器实现分在同目录的 `rien_revision_masked.py`、`rien_revision_sword.py`、`rien_revision_blue.py` 和 `rien_revision_whip.py`。生成时用本机 Python 3.11，`RIEN_MOD_DIR` 指向里恩模组，`RIEN_FFMPEG` 指向本机 FFmpeg，可将输出指定为模组 temp 下的新目录。首轮脚本 `rien_weapon_editor_20261209.py` 仍提供共用的姿势与图层编码。GIF 通过 `rien_editor_gif_20261209.mjs` 从实际编辑器画布导出，`rien_revision_compare.py` 把 GIF 和原片按对应帧并排编码。

镰刀收镰时，对照[原片第 3771 帧与编辑器](特效预览/镰刀-原片3771帧对照.png)。外弧能看出墨面、局部破口和被甩开的墨滴，深色集中在着墨处。工程第 36 帧里恩已越身，目标原位仍有明亮的长斜刃和白芯，随后渐细。这是第 25 帧接触后留下的刀光，技能命中索引仍取第 25 帧。

戴面具刃边的冷色可逐帧查刺剑 362–375、锤子 534–541、大剑 427–431。刺剑重点看 365 和 370 帧，锤子看 537 帧低位弧的前缘，大剑看 427–428 帧下劈时的刃腹。

### 外围墨滴的运动

目前九把武器的 25 份编号工程均已装配外围墨滴。每滴墨从当帧刃缘或起手墨膜的外轮廓甩出，先保留挥动方向，再受重力斜落。较大的水滴会拖出一颗小珠；低位墨滴碰到脚下地面时分成两小滴。刃面反光、仍牵在刃口的墨丝和靶上亮屑各用自己的图层。

重建编号工程时，先完成该动作的姿势和墨层，再用 `D:\codexmcp\rien_weapon_gravity_drops.py 原工程.vfx.json 新工程.vfx.json` 生成最终工程。脚本按动作区分挑、刺、劈与蓄势，使用工程的世界坐标，重做时从尚未加过外围墨滴的输入生成。[上抡、贯刺和穿身的原速与慢放](特效预览/外围墨滴-原速与慢放.mp4)。

### 武器动作的取用边界

[武器动作索引](resource/weapon-actions.json)供后续按武器与动作 ID 取用。已登记 01 至 09 九把武器的编辑器动作。索引以每秒 30 帧记时，区间左闭右开，例如 `[15, 20]` 播放第 15 至 19 帧。每个动作保留完整工程、GIF、原片位置、内部子段和可见命中点。命中点记录靶上首次亮闪，实际打几段伤害、哪些动作可作起手或收尾，待技能规则确定后再配置。

镰刀的一次穿身斩包含原位出刃、越过目标和背后收镰。整段抽取时保留换边后的脚点和留在原靶位的切痕。需要单看一个子段时，用索引区间除以 30，传给编辑器 GIF 导出的 `--start` 和 `--end`；从完整工程的时钟开始取帧，可看到前一拍留下的墨与刃光。

本轮锋芒直接跟随武器位置。刺剑按两把剑各自的高度和前踏挂光；大剑按越肩和下劈时的刃面转折挂光；锤子与鞭子在低位弧上分先后亮边；长枪沿枪身延伸硬尖；镰刀在切开和背后落镰时分别留光。主生成入口已调用 `D:\codexmcp\rien_edge_build.py`，具体武器在同目录的 `rien_edge_swords.py`、`rien_edge_impact.py`、`rien_edge_sweep.py`。

### 手斧、锥和手半剑的复用

本批生成入口是 `D:\codexmcp\rien_batch_weapons_1210.py`，腰墨和靶心在同目录的 `rien_batch_effects_1210.py`，刃面运动在 `rien_blade_flow_1210.py`。设置 `RIEN_MOD_DIR`、`RIEN_FFMPEG`，用 Python 3.11 运行入口并传一个全新输出目录。默认按原片各做一种形态。`--form masked` 或 `--form unmasked` 使用同一套取帧和位移，更换配对模型、金焰和刃光。生成到新目录的模型动作与脚点需按键合并进现有表。

三份工程的缩放都在 `stage.camera.keys`。关掉编辑器「预览运镜」即可原位审看。手半剑、锥的命中标记按近镜边缘首次可辨的靶光设置，中心在后续帧入画。手斧末两帧的人物染红经用户确认为录制遗漏，收尾按人物本色处理。

调刃光时可在固定镜头逐层开关墨面、碎墨、钢色、亮浪、副锋和飞屑。手斧的亮部由下沿卷向高举的短柄，锥的亮锋由手向左靶推进后回收，手半剑的银白外沿从弧顶落向剑尖。靶心和拖长的斜芒用各自的轨道收光。

### 第二批武器与实体接触校准

| 动作 | 原片帧（含两端） | 固定镜头的核对点 |
| --- | --- | --- |
| 手半剑 · 贴靶越身回斩（戴面具） | 1397–1435 | 1411 肩后横剑，1412 越到靶左，1413 从靶后回斩。留影沿来路停留，1433–1434 身形变淡，1435 翻面垂剑。独立靶闪未能确认，索引用两个事件分别标记越身、出弧。 |
| 刺剑 · 仰身挑刺（摘面具） | 2780–2805 | 2784 压身，2785 剑锋上挑、靶腾空。2790 锐光近竖直，2794 又转斜。2801 靶仍在上方，2802 落回地面。索引登记首次可见打点。 |
| 锤子 · 背身上抡（戴面具） | 1100–1128 | 1108 横臂，1110 背身举锤出弧，1111 左靶见白芯。锤头一侧先亮白，再露出冷蓝内缘，1125 上弧保留厚黑墨面，下沿散开几块断墨，1127–1128 能看清双端方锤。 |

生成入口为 `D:\codexmcp\rien_second_batch_1210.py`，环境变量和形态选项沿用首批。动作索引中三条新动作分别使用 `backcut`、`upper`、`hammer`。角色配置和脚点按键增量合并。冲步或翻面需要画布以外的脚点时，生成器会补透明边并平移脚点，以便编辑器保留位移。刺剑挑起期间使用编辑器原版成年亚南待机帧跟随上挑，在接入实战时应对当前受击者应用对应的升降与落点。手半剑越身同样按实际对手重算起落位置。

校准锥的触点时，在工程第 15 帧关掉运镜与全部特效。800 × 480 固定画布上，实体锥尖约在 (277, 254)，落在对手躯干内，白芯跟在同一位置。[锥的实体命中帧](特效预览/锥-实体命中核对.png)

### 第三批武器与两次打点

[原片、运镜与固定镜头同速对照](特效预览/第三批武器-原片与两种镜头.mp4) · [锤子第 1125 帧修改前后](特效预览/锤子-第1125帧墨迹核对.png)

| 动作与工程形态 | 原片帧（含两端） | 校准点 |
| --- | --- | --- |
| 大剑 · 反手甩斩（戴面具） | 217–252 | 先垂剑，回收持柄，222 剑靠到额前，235 反甩，238 左靶亮起，收尾时剑拖在身后。 |
| 鞭子 · 过顶盘链再甩（摘面具） | 3118–3180 | 3124 右靶第一次可辨。3138–3148 单独的横向盘链经过角色前后，3149 放链，3152 右靶再亮，结尾露出下垂的链梢。 |
| 镰刀 · 原侧回环连扫（戴面具） | 1812–1846 | 1817 低弧出现，1820 右靶亮起，1825–1828 近手护脸、镰刃留在左侧（`skill3_25_#7734.png` 水平翻转）。1829–1839 换 `skill3_23_#9441.png` 并水平翻转，手压到右下，长刃从下方扫回。里恩留在靶左，收尾举镰。1837 起上弧撕出牵丝和飞滴，1846 右侧仍见脱离刃弧的墨块。 |

生成入口为 `D:\codexmcp\rien_third_batch_1210.py`。形态参数沿用 `--form source|masked|unmasked`。刃面材质与世界坐标曲线在同目录的 `rien_third_strokes_1210.py`，原片读取与锤尾分层取墨在 `rien_film_1210.py`。重建需要设置 `RIEN_MOD_DIR` 和 `RIEN_FFMPEG`。镰刀收尾的墨膜和飞滴由同目录的 `rien_scythe_spray.py` 单独生成，见[回扫飞墨对照](特效预览/镰刀-回扫收尾飞墨对照.png)。动作索引使用 `reverse_cast`、`overhead_chain`、`same_side_reel`，打点层与运镜可分别调整。

### 第四批武器

[原片、运镜、固定镜头同速对照](特效预览/第四批武器-原片与两种镜头.mp4) · [关闭特效后的实体触点](特效预览/第四批武器-实体触点.png) · [起手与命中特效修改前后](特效预览/第四批武器-墨与锋光修改前后.png)

| 动作（本批均戴面具） | 原片帧（含两端） | 动作和打点 |
| --- | --- | --- |
| 刺剑 · 越靶突刺 | 616–653 | 先在靶右护脸，630 出平剑，634 左缘可见靶光，最后在靶左持剑。近镜遮挡了换边的脚步，工程将跨靶放在第 21 帧，脚点由可见的起止位置补间。 |
| 长枪 · 二次贯刺 | 795–851 | 796 左缘可见第一处靶光。第一刺后撤枪提膝，831 横枪，833 第二道枪轨出现，835 气浪张开，837 靶光在左缘可辨，838 更完整。收尾枪尖退离目标。 |

生成入口为 `D:\codexmcp\rien_fourth_batch_1210.py`，形态选项沿用首批。索引 ID 为 `cross_thrust` 和 `double_lance`。起手墨由大剑工程 `06 大剑-戴面具.vfx.json` 的两道腰墨逐帧复用，另叠外围卷丝，护脸和收枪时可从墨间看见身体。刃面、墨片、亮芯、靶心裂光和沿刃飞散的青紫碎光各有独立时长。长枪第一刺在原片第 796 帧同时亮起前高后低的两道气浪，第二刺两道气浪相隔两帧展开。以上图层的生成参数在 `D:\codexmcp\rien_fourth_inkflow.py`。两种镜头共用世界坐标下的脚点与打点。实战接入时按敌我距离重算越靶落点和两刺枪尖的接触位置。

### 第五批镰刀接续

[第五批原片、运镜、固定镜头同速对照](特效预览/第五批镰刀-原片与两种镜头.mp4) · [四个关键帧](特效预览/第五批镰刀-关键帧对照.png)

| 动作（均戴面具） | 原片帧（含两端） | 校准点 |
| --- | --- | --- |
| 举镰回身横扫 `overhead_reap` | 1847–1877 | 接第三批最后的高举姿势。1852 向右压镰，1858 可见右靶白芒，1863 镰头已甩回人物左侧。1874 提膝收柄，下沿剩墨丝。 |
| 低身连扫接盘镰 `cross_reel` | 1878–1909 | 1878 屈身握枝柄，1888 抬镰、右靶见光；1890 镰在身后，1893 过顶，1895 镰压回右下。1893、1896 靶光随回锋再亮，索引记作演出事件。1902 双手托起横盘，1909 接回举镰。 |

两段共用第三批镰刀的左右站位。逐姿势核对手和刃的位置，压镰取 `skill3_23_#9441.png`，回身取 `skill3_22_#6766.png`，低身连扫的反手取 `skill3_26_#9020.png`，三张在预览里均水平翻转。生成入口 `D:\codexmcp\rien_fifth_batch_1210.py`，原片取材及墨迹生成在同目录 `rien_fifth_scythe_fx.py`。近镜裁掉的刃弧由同次挥动中看得清的帧补足。银锋、蓝紫刃面、浓墨、碎光和盘镰前后圈各自可调。

低身连扫试用先行锋：工程第 8 帧（原片 1886）先走细刃，第 10 帧（1888）才换抬镰姿势、展开主弧和靶闪。只需调独立轨“换姿前 · 银蓝先行锋”的起点。生成器参数 `LEAD_FRAMES` 设为 0 即恢复同拍。[同拍与提前两帧对照](特效预览/第五批镰刀-先行锋提前两帧对照.mp4)含原速和起手四倍慢放。

### 第六批 · 大剑越身回劈与戴面具镰刀收尾

[本批三栏同速对照](特效预览/第六批武器-原片与两种镜头.mp4) · [刃面与穿身修改前后](特效预览/第六批-刃面与穿身修订对照.png) · [戴面具镰刀连扫至断空，原片 1812–1963](特效预览/镰刀-连扫至断空完整对照.mp4)

| 动作 | 原片帧（含两端） | 核对点 |
| --- | --- | --- |
| 大剑 · 越身回劈 | 697–752 | 分镜在 709 先出窄锋，711 反手甩剑，714 左靶见白芯；717–720 里恩裹墨换到靶左，举剑朝右。分镜在 728 提前出第二道细锋，730 镜头切近，732 能看清低身落剑。第 735 帧只见刃面局部，用同片 1716–1722 的同姿势远景补足弧形。亮白反光沿宽蓝黑刃面退至刃尖，最后留断墨。第二劈记为出刃事件。 |
| 镰刀 · 越身断空（戴面具） | 1910–1963 | 接第五批盘镰，1911 握柄发光，1922 出窄锋，1924 裹身。1925 举镰冲步，前景墨环沿每帧脚点横移，同时扩散、裂开、向下甩滴。加宽的内锋扫过手前，刃腹以银白和中性钢灰换面，高光沿镰尖滑过，仅外刃口带一线海蓝（摘面具略亮），先于墨滴收光。1927 贴靶换收势，1928 穿过，1930 原靶爆亮。尾迹取自原片 1943 帧的尖梭、平行墨丝与近身墨团，墨滴从经过的位置落地。摘面具从 3755 起复用，接各自收尾。[1926 帧](特效预览/镰刀-前移斜劈第1926帧.png) · [固定镜头](特效预览/镰刀-穿身随行墨环-固定镜头.gif) |

生成入口 `D:\codexmcp\rien_sixth_batch_1210.py`，握柄光瓣与起手墨在同目录 `rien_sixth_effects.py`，回劈刃面的原片取样、穿身墨尾与靶后整幅残墨在 `rien_sixth_cut_revision.py`；两种镰刀的尾迹取材、墨膜裂散与落滴在 `rien_scythe_wet_ink.py`。大剑索引为 `06.actions.crossing_cleave`。镰刀在已有 `09.actions.scythe_unmasked_space_cut` 上增加 `variants.masked`，旧字段继续指向摘面具预览。两段录像的起止、留镜时长各按片源；随机抽取时镰刀穿身只计一个动作，在该动作上选形态。

### 第七批 · 越靶贯刺接架剑横斩

[原片、运镜与固定镜头连续回放](特效预览/第七批武器-原片与两种镜头.mp4)。两段均为摘面具，使用原片 2545–2585 帧的同一条时钟，分别可在编辑器打开。

| 动作 | 原片帧（含两端） | 核对点 |
| --- | --- | --- |
| 长枪 · 越靶回身贯刺 | 2545–2565 | 2545 压身在靶左，2547 已到靶右。2548 一拍人在画外，脚点由前后站位补间。2554 两道气浪与靶上初闪同现，2555 亮芯增强，定枪时墨线继续破碎。收在 `07.actions.lance_unmasked_thrust.variants.unmasked_crossing`，与原单刺共用一个抽取项。 |
| 大剑 · 架剑横斩 | 2566–2585 | 2566 额侧架剑，剑根多层棘状护手可对摘面具切图 `skill2_2_#9637.png`。2571 翻腕横斩，剑斜拖向右，2572 左靶见白芯。2581 后墨弧分裂，2585 撤剑换握。独立动作 `06.actions.guard_sweep`。 |

生成入口 `D:\codexmcp\rien_seventh_batch_1210.py`，可传 `--form masked|unmasked` 复用同一分镜。枪尾墨线和外围飞滴在整段时钟生成，再从 2566 帧拆进大剑工程。调弧形看 2571 的完整亮弧和 2585 的远景碎墨，两个端点分别取刃面和余墨材质，银锋单轨先退。重建时像前六批一样按键合并模型动作与脚点。本批的外围墨滴已在入口生成。

第七批之后的[原片候选与关键帧图](参考视频武器动作盘点.md#第七批之后的原片候选)记录了手半剑的两种收势、鞭子落链和锥的越靶变体。第 2816、3426 帧的侧身横切已经用户确认为手半剑，两处共用一项。

### 第八批 · 手半剑横切与高位落鞭

[原片、运镜和固定镜头同速回放](特效预览/第八批武器-原片与两种镜头.mp4)。两段为摘面具，原片和工程共用 30 帧时钟。

| 武器 | 原片帧（含两端） | 校对点 |
| --- | --- | --- |
| 手半剑 · 侧身横切 | 2806–2830 | 2807 裹墨换到靶左。2813 先行细锋，2815 双臂横展，主刃与右靶同亮。之后银白反光扫向回锋，靶光退去时墨弧向手前收紧。用户确认的 3426 是这一招的另一次横切。 |
| 鞭子 · 高位横甩接落链 | 2433–2463 | 2433 俯身，2436 地面短链展开，2439 横甩与首次右靶亮闪同拍。2449 实体链还拖在身左，2450 压柄、链落身右，橙花单列为回亮事件。握柄与脚点固定后，弯曲仍沿链节传向梢端，2463 收稳。 |

重建入口为 `D:/codexmcp/rien_eighth_batch_1210.py`，形态可传 `--form masked|unmasked`。动作索引键为 `03.actions.side_cut` 和 `08.actions.high_cast_drop`。调起手速度可移动先行窄锋轨。若要改落鞭余动，调整生成入口的 `flex`，再重建角色帧。外围飞墨取自当帧墨缘，在战场坐标中继续斜落。

手半剑第 2816 帧看回锋的上侧，墨脊搭住刃腹，银白内锋与海蓝细线独立通过。鞭子第 2447 帧看上沿已经裂开的墨孔和仍连续的内侧蓝线。两段都可分别调整外墨、牵丝、墨脊、刃面和高光轨，收势时墨滴继续下落。[同帧修改前后及局部放大](特效预览/第八批-墨层与刃缘修订对照.png)

### 第九批 · 手半剑低位收剑与两种拼点换位

- **手半剑**用原片 437–466。443 靶右起刀，445 腰际反光，447 靶位斜闪，465 双手压剑至膝边。穿靶时原片近景遮住脚点，编辑器按穿身前后可见的位置补间。起刀被近景裁掉的左段取 443 完整弧，收剑处另取 453–459 的墨月。独立动作键为 `03.actions.crossing_low_cut`。
- **锤子**用 46–62。47 换到靶右，48 转背上抡，55 切到压身，头顶的墨继续裂到 62。**镰刀**用 136–147。137 重叠，138 仍举镰，139–140 压柄回扫，141 压身，147 仍留脚前低弧。两段原片均未见可单独确认的靶闪，索引只记越身、挥动和换姿事件。分支分别挂在 `05.actions.hammer`、`09.actions.overhead_reap` 的 `variants.masked_clash_crossing` 下，抽招时沿用各自主动作的权重。

[原片、运镜与固定镜头同速回放](特效预览/第九批武器-原片与两种镜头.mp4)共 59 帧。默认戴面具，重建入口为 `D:/codexmcp/rien_ninth_batch_1210.py`。场景镜头可在编辑器单独关闭。原片弧面、刃锋和高光分别取样，飞出的墨滴在战场坐标下斜落。[原片选段和逐帧辨认依据](参考视频武器动作盘点.md)

### 第十批 · 锥的换边入场、架柄格挡与摘面具准备

[三段原片、运镜与固定镜头](特效预览/第十批-锥、格挡与准备-原片与两种镜头.mp4)按原速 30 帧/秒同步。重建入口为 `D:/codexmcp/rien_tenth_batch_1210.py`，原片形态用 `--form original`。下列帧号均从原片零帧起算，含两端。

| 分镜与索引 | 校对点 |
| --- | --- |
| 锥 · 越靶回身平刺，`02.actions.awl_level_thrust.variants.unmasked_crossing` | 2367–2388。2372 尚在靶左，2373 越到靶右，2380 原靶首闪，工程第 13 帧。实物锥尖抵到靶胸时，腰墨向前缘和上下展开，银蓝刃腹加宽，靶闪以原靶胸为中心放大。调放大幅度时保留锥尖落点及第 13 帧首闪。 |
| 共用架柄格挡，`specialActions.shared_clash_guard` | 26–45。斜柄朝右上，37 首次交锋，38–40 金碎片向外散，43 有最后一小笔余火。`block` 记在工程第 11 帧，伤害接点为空。 |
| Furioso[Crescendo] 摘面具准备，`specialActions.furioso_crescendo_unmasked_prep` | 3272–3331。站姿占工程 [0,36)，[36,43) 为低透明度压身，[43,60) 为实身冲步、减速停住。3332 已转入下一次出手。脚边前后层使用戴面具 Spine 05 已预滚后的连续第 31–66 帧，以原速播放。身后金焰沿用自定义心，本段原片另供放射墨纹。 |

导入编辑器时，模型动作键最长 40 个字符；过长会回到默认待机。给特殊长招式保留完整索引名，模型内用短键。整切的气焰层在临界帧前收掉，避免刚换成冲步时多留一帧浓墨。

### Furioso-Replica 准备

本次戴面具准备采用 **Spine 3.8.75 脚边修订 05**。改墨焰时打开动画 `prepare`，看整招时打开已合成人物、背焰和冲步的编辑器工程。后续按特殊动作 `furioso_replica_masked_prep` 取用，独立于九把武器的动作池。[Spine 源工程](特效预览/Furioso-Replica%20戴面具准备%20Spine05/源工程/戴面具准备-墨焰.spine) · [完整编辑器工程](特效预览/Furioso-Replica%20戴面具准备%20Spine05/戴面具准备.vfx.json) · [整段 GIF](特效预览/Furioso-Replica%20戴面具准备%20Spine05/戴面具准备.gif)

用户强调待机的辨识点是占据大半画面的气焰和站定按胸的反差。对照原片第 1264、1321、1378、1387 帧，看脸和按胸的手是否清楚、背后灰黑气焰是否大幅展开、深色重心是否随脚边各团错开变化。原片 1264 帧对应工程第 0 帧，30 帧/秒。第 123 帧仍有完整气势，第 124 帧（原片 1388 帧，4.133 秒）撤气压身，第 132 帧结束。

背后的气焰展开时形似双翼。按胸的手附近有几股流纹近直地汇入，往外有的半途断开，有的汇成片。各股显墨的长度与浓淡分别变化：有时几道深墨同现，有时以浅烟为主，同一拍可同时见到长淡笔、短浓笔。上方大部分是透灰的烟面，画面的深色重心在脚边。原片第 1285–1288、1327–1330、1351–1354 帧可跟踪内流的暗节，同时看脚旁另一簇墨的上沿升起和回落。

#### Spine 脚边墨焰的制作方法

1. **先在同一灰底上跟一滴墨。** 从它尚未出现开始，连续逐帧看浓点落下、贴地摊开、薄膜翻卷、开孔、断丝，直到灰底重新露出。右侧样本可查原片第 1327–1377 帧。取局部亮度分离浓墨与半透明薄边，排除穿过取样框的速度线、鞋光和相邻墨滴。同底对照确认墨质后，再分取左侧和鞋前的形态。[单团扩散慢放](<D:/codexmcp/Furioso_AB_20261209/脚边修订05/预览/同一团墨 扩散前后四分之一速.gif>)
2. **浓墨与烟气分开运动。** 前层用 21 张透明墨形，左侧 6 张、鞋前 6 张、右侧 9 张。根部着地，宽边先横向铺开，一侧先推，另一侧晚几帧跟上。孔边卷起、拉细，最后从局部断开。两张形态用两个槽短暂叠化，交接期间共用同一方向的网格形变，避免双重墨边。若看着像触手，逐帧检查黑边有没有变宽、开孔和断开，尤其留意从头摆到尾的长尖。
3. **分出上浮的烟和能透底的墨孔。** 后层只用 `haze`、`stain` 两张烟纹。下缘先贴地，上沿升起并横向扩散，到高处逐渐变淡。附近墨膜开孔时下调对应烟层的浓度，让孔里露出灰底。11 个浓墨落点错开出生与退场，同一落点再次出墨时改变宽窄、倾角与落地位置，使鞋边能在拥挤与留白之间变化。
4. **把单团放回整身，以原速定节奏。** 用单团慢放查卷边与破孔，用原速看上部内流、脚边翻涌和冲步是否合拍。原片第 1267、1274、1295、1302 帧分别对应工程第 3、10、31、38 帧，适合检查浓淡分布。最后连续播放第 123–125 帧，观察撤气和脚点。左右栏共用人物、背景、原速和冲步时点。[原片、普通版与 Spine 全身同速对照](<D:/codexmcp/Furioso_AB_20261209/普通序列帧对照06/预览/Furioso 原片 · 普通序列帧06 · Spine05 全身同速.mp4>)

调整落点、寿命和扩散幅度，查 `全圈墨面.py` 中的 `SITES` 和 `edge_motion`。调整后层升烟，查 `上浮烟气.py`。从同一修订分别导出人物前后的两层，按画布定位点配准，去掉 45 帧预滚，再取各 124 帧装进编辑器。后层在人物后面，前层在鞋前，保留原分镜的背焰和冲步时间轴。配套脚本及取样窗口见[05 制作记录](<D:/codexmcp/Furioso_AB_20261209/脚边修订05/AI协作与审片说明.md>)。从两轨原生 PNG 装回分镜用[编辑器装配脚本](<D:/codexmcp/rien_furioso_spine_to_editor.py>)。普通序列帧 06 留作破孔、断丝与鞋底明暗的对照。[两种做法实测](<D:/codexmcp/Furioso_AB_20261209/普通序列帧对照06/AI协作与实测.md>)

#### 早期序列帧样例

脚边先铺一层淡墨，从鞋旁沿地面向两侧扩散，填进浓墨之间的空隙。前景墨团按滴落后的洇染来做。地面不同位置错开出现小而浓的墨点，前沿先快后慢地沿不规则墨纹铺开，边缘变薄，内侧浓墨留得更久。相邻的新滴和旧迹可以搭接。脚边四处墨面错开起势，先贴地向两侧铺宽，上沿像受风的火焰一样飘动。偏摆从宽墨根往上传，尖端迟几帧侧翻、分开，再洇薄。深处留着墨脊，薄处能透出底灰。[两侧卷墨特写](特效预览/Furioso-Replica%20两侧卷墨特写.gif)按编辑器原速展示两侧外缘。对照原片第 1295 到 1302 帧，跟住一处落点看墨迹面积怎样增长；第 1323 到 1332 帧还可以看右侧新墨点如何接上。外围暖灰淡烟有单独图层，左右浮动的节奏与墨簇错开。用户指定的四个检查点是原片第 1267、1274、1295、1302 帧，对应工程从零计的第 3、10、31、38 帧。[四帧预览](特效预览/Furioso-Replica%20待机四帧.png)按同一顺序排布。[脚边翻墨同速对照](特效预览/Furioso-Replica%20脚边翻墨同速对照.gif)从原片第 1295 帧起截取连续 60 帧，左右两栏保留同一播放速度。

背焰在 `D:\codexmcp\rien_furioso_wing.py`，脚下墨滴和烟底在同目录的 `rien_furioso_ground.py`。四处墨焰的位置、宽高和起拍在 `rien_furioso_inkfilm.py` 的 `PATCHES` 中，上沿的偏摆和浓淡由 `flame_mask` 绘制。脚边使用 `resource/sd/共用特效` 中的 Smoke、Splash 和 lightning 材质，分别形成底层烟晕、洇开时逐渐显露的墨纹和翻折的薄边。前后层、外围淡烟和姿势由 `rien_furioso_prep.py` 合成。本机用带 NumPy 和 Pillow 的 Python 3.11 生成。

工程以 30 fps 播放，[单独待机 GIF](特效预览/Furioso-Replica%20待机.gif)为 `[0, 124)`，完整准备另含 `[124, 133)` 的压身冲步。姿势内嵌了左脸的 `idle_#6771.png` 和 `move.png`。[Furioso 同速对照](特效预览/Furioso-Replica%20待机与冲步-原片同速对照.mp4)的两栏逐帧同步，左栏保留原片完整画面。对照影片用 `rien_revision_compare.py --only Furioso-Replica` 生成。

## 素材目录

原图集中在 [resource/sd](resource/sd)。左右按里恩自身判断，以面具或黑红纹所在的脸侧来配对。同一侧可以同时有戴面具和露出黑红纹的画面。以待机为例，左脸是 [idle_#6771.png](resource/sd/左脸/基础动作/idle_%236771.png) 和 [idle_#4781.png](resource/sd/左脸/基础动作/idle_%234781.png)，右脸是 [idle.png](resource/sd/右脸/基础动作/idle.png) 和 [idle_#5165.png](resource/sd/右脸/基础动作/idle_%235165.png)。

| 目录 | 用途 | PNG 数 |
| --- | --- | ---: |
| `左脸` | 按武器归档的左脸动作，以及基础动作、持柄与衔接、面具演出 | 130 |
| `右脸` | 按武器归档的右脸动作，以及基础动作、持柄与衔接 | 64 |
| `共用动作` | 手斧、锤子的背身帧，两组各 4 张 | 8 |
| `共用特效` | 刀痕、血花、遮罩、粒子等独立贴图。逐段挂载关系留给分镜确定 | 126 |
| `原始图集` | 1347、1348 各 7 页，另有血花图集和 `index_father.png` 拆件图 | 16 |

武器文件夹编号对应游戏的 `RienWeapon01` 至 `RienWeapon09`。按武器轮廓归档，同一原名带 `#` 的差分有时是不同的武器。比如同一组 `skill3_23` 有鞭子和镰刀两套。现有原图的数量如下。“持柄与衔接”收录只看得见共用金色握柄，或仅凭单帧无法确定武器的姿势。

| 武器 | 左脸 | 右脸 | 共用动作 |
| --- | ---: | ---: | ---: |
| 01 手斧 | — | 2 | 4 |
| 02 锥 | 8 | — | — |
| 03 手半剑 | 10 | 6 | — |
| 04 刺剑 | 22 | — | — |
| 05 锤子 | — | 2 | 4 |
| 06 大剑 | 10 | 4 | — |
| 07 长枪 | 6 | — | — |
| 08 鞭子 | — | 18 | — |
| 09 镰刀 | — | 16 | — |

## 参考顺序

[本地 Wiki「主线战斗 9-50」](<../../巴士本地wiki/主线战斗9-50 - 边狱公司中文维基 - 灰机wiki.html>)可核对里恩的阶段条件、技能名和武器词条。面具转换另见[动作盘点 H 项](参考视频武器动作盘点.md)，其中区分本地武器原片和剧情合集的时间轴。

1. **里恩项目的规则与用户给出的原片。** 以本页确认的规则确定模组行为。定分镜时优先核对原片中的起手、命中、收招和前后姿势，素材名仅作定位。
2. **里恩本机素材与游戏词条。** 武器形态可对照 `E:\lim\_save\素材库\_状态图标\RienWeapon*`。英文武器键和名称在本机《边狱巴士》`LimbusCompany_Data/Assets/Resources_moved/Localize/en/EN_BattleKeywords-a1c9p3.json`，中文简称可对照[中文 Wiki 的武器名称](https://limbuscompany.huijiwiki.com/wiki/%E6%9D%8E%E7%AE%B1%E8%9C%98%E8%9B%9B%E5%B7%A2%E9%A3%9F%E6%8C%87%E7%88%B6%E8%BE%88)。原版逐段用武器的设计可对照[主线战斗 9-50](https://limbuscompany.wiki.gg/wiki/Rien/Enemy)。
3. **《人格解体》原版和瓦伦希娜工程。** 遭遇、换阶段、AI 选招及胜负入口先查[原版敌对 Boss 制作调研](../../docs/原版敌对Boss制作调研.md)，再看瓦伦希娜的 [boss_data.ps1](../boss战%20瓦伦希娜/tools/boss_data.ps1)、[ValennaBossEncounter.cs](../boss战%20瓦伦希娜/src/ValennaBossEncounter.cs) 和 [ValennaReceptionPhases.cs](../boss战%20瓦伦希娜/src/ValennaReceptionPhases.cs)。

## 可复用的制作经验

- **按姿势记录脚点。** 瓦伦希娜在 [ValennaPoses.cs](../boss战%20瓦伦希娜/src/ValennaPoses.cs) 记录原图像素坐标，游戏和特效浏览器共用锚点。里恩先选实际的左右脸原帧，再按各帧脚点对齐，额外核对换边后眼部和武器挂点。
- **先做单个武器的完整分镜。** 参考[瓦伦希娜招式演出分段](../boss战%20瓦伦希娜/招式演出分段.md)的时间点记录法，把换姿、移动、刀光、命中闪光、停顿和回位逐项标出来。里恩以武器动作作为可抽取单元，跨武器拼接时再检查前一段末姿与后一段首姿。
- **分开验证演出与伤害。** 瓦伦希娜的 [StrikeSequence.cs](../boss战%20瓦伦希娜/src/StrikeSequence.cs) 调度演出和命中节点，[StrikeResolution.cs](../boss战%20瓦伦希娜/src/StrikeResolution.cs) 逐段走原生受击流程。先在特效浏览器看分镜，再进战斗核对跳字和扣血是否同拍，以及中途击倒和中断时能否归位。涉及防守时，查[新增防守技能后的回归用例](../../docs/AI协作文档.md#新增防守技能后的回归用例)。
