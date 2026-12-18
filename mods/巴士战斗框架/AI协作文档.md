# 巴士战斗框架协作约定

**[最高优先级 · 框架修改归属](../../AGENTS.md)**　只有负责框架的对话可以修改框架。其他模组请整理需求后发给框架对话统一处理。不清楚框架范围或负责对话时先联系用户。用户另行授权时听用户的安排。

## 工坊版 4.0.1 · 资源 137、代码 149

幕间性能、入本和行动回调复核见 [4.0.1 联调](IL2CPP/Workshop/README.md#幕间与行动回调联调)。定位用 `Player.log` 的 `[BusInterlude]`、`[BusFlow]`、`[BusHand]`。旧日志的读表总时长含分帧等待，不能用来估算幕间耗时。复测运行 `tests/Test-Interlude.ps1` 和 `tests/Test-SharedHooks.ps1`，再对照七项同启的实际游戏日志。

- **启动**　先看 [工坊接入和依赖表](IL2CPP/Workshop/README.md)。游戏内置加载器读取各条目的 `mod.json`。框架入口为 `Bus/BusCombat.Loader.dll`，子模组入口为 `Bus/BusEnable.<模块名>.dll`。在 `OnModsLoaded` 收齐条目后，从 `LoadedMods` 的 `SourcePath` 定位安装目录。查本次 `Player.log` 中的 `BusWorkshop`，旧版 `DepMods` 日志只供历史对照。
- **构建**　热更后核对引擎和五个游戏程序集，重新采集声明式、动态回调和转换方法。新增回调须重建共享目标表。IL2CPP 登记使用声明类型的 `Module`，避免 `Assembly.ManifestModule`。七项发布用 [构建脚本](IL2CPP/Workshop/Build-Workshop.ps1) 的 `-PublishedOnly`，跑团伙伴不在发布范围。发布时机由用户决定。
- **验收范围**　2026-12-18 七项已发布。隔离副本验证了官方入口的启动和卸载，651 个回调、286 个游戏方法，注册错误和待绑定均为零。代码 149 的首次幕间计时、整场战斗和干净账号订阅仍需单独实测。

## 伙伴神话物品锁定 · 2026-12-18

正式版用 [BusProfile.LockPartnerMythicalItem](src/AuthorRules.cs) 注册伙伴与神话投影编号，调用见[接口手册](接口手册.md)。[PartnerMythicalLock](src/PartnerMythicalLock.cs) 按格子当前绑定的编辑页和实际投影判断。核查新版时先看原生 UICharacterMythicalItemInfoPage.InitGradeElements 与格子的 OnButtonClick、左右箭头、OnElementClick。下拉选择直接改槽数据，会绕过 RoleData.SetMythicalItem。回归同一格换人复用、玩家版、其他栏位、悬停和只读页。

新版发布需重新生成接入清单。兼容旧单机版时，子模组可参考 [RienGear.RegisterPartnerUI](../里恩/src/RienGear.cs)，先检查框架有无接口，以免旧 DLL 在伙伴初始化时缺少方法。

## 旧单机开发入口 · 2026-12-17

先看[运行时与业务层边界](IL2CPP/README.md)。构建独立入口用 IL2CPP/New-BusRuntime.ps1，用 tools/人解新版加载验证/IL2CPP 验证七个接口模块和一个战斗测试模块。主线程登记、战斗对象与输入镜头由 [GameEvents](IL2CPP/GameEvents.cs) 维护。BootCompleted 早于角色属性表，子模组需要表时等 OnGameData。角色攻击、受击只做通知，实际生命下限由原生 HpBottomLimit 控制。新版巴士无其他模组依赖，所有业务模组先加载巴士。状态组、下回合队列、跳字和技能警示统一在底层维护。禁止从子模组反向取队列或启动前强行查找后加载的组件。

输入兼容仅适用于 27439983 基线的隔离副本。先查[菜单长测记录](../../tools/人解新版加载验证/IL2CPP/README.md)，不要将输入试验、测试探针或游戏文件打入发布包。三次输入初始化通过，后续停在官方强制热更。

## 正式版基线 · 2026-12-17

查[统一验证与版本边界](../../docs/人解正式版兼容核查-20261217.md)。新版伤害计算为异步状态机，在护甲计算前合并加值，移除已计入的攻击强化时只改本次列表副本。即时跳字走 ShowHudNumLocal，延迟跳字按 BattleSettlementContext 分开记录。新版同名手牌由来源键与临时实例共同识别。更新后同时回归里恩和多行动槽。

## 战斗待命镜头

[BattleInspection](src/BattleInspection.cs) 对全体战斗生效。只在 ActionStage 的 ActionShow 待命界面接受滚轮，画面中心平滑放大到 2 倍，按住左键拖动画面。只改本帧正交输出，限制在原生取景内。选择技能、目标、下令、出招、剧情、弹窗和重开要交还原生镜头。鼠标按在按钮、可拖控件或滚动框上时不操作镜头。用 [RuleChecks](tests/RuleChecks.cs) 检查中心、方向、极限与复原。进游戏同时测普通关卡、屋顶与瓦伦希娜的技能特写，核对头像、目标框和战斗日志滚动。

## 减免震颤、破裂与沉沦

[BusProfile.StatusImpact](src/BusApi.cs) 可按目标、状态编号和本次影响量返回调整后的非负整数。未命中本模组目标时返回原值。接入点在 [Tremor](src/Tremor.cs) 的震颤表累积和 [Sinking](src/Sinking.cs) 的体力、理智损失，层数消耗仍走原流程。两阶段减免示例见 [里恩屋顶](../里恩/src/RienRoofDefence.cs) 的 `RoofImpact`。修改接口后先构建框架，再构建调用模组。

## 0.3.2 开场预载与场景横移 · 2026-12-17

- [CinemaPlates](src/CinemaPlates.cs) 提供 `BusCinema.EmblemWarmup`。在准备房间创建，在 Unity 主线程逐帧调用 `Step()`，将同一实例交给 `BattleReel.Opening`。传入后由 [BusCinema](src/BusCinema.cs) 补载、接管并释放贴图。取消接待或离开时由持有方释放未交接的实例。纹章须从第 0 秒播放，未绘制时不计入开场时长，限步只持续到纹章结束。
- [SceneMotion](src/SceneMotion.cs) 的 `HoldHorizontalDuringCinema` 仅暂停所选节点横移，竖向接片仍使用场景时钟。参考 [里恩屋顶](../里恩/src/RienRoof.cs)，时钟和画面检查见 [verify_partner.ps1](../里恩/tools/verify_partner.ps1)。

## 0.3.1 纹章坐标 · 2026-12-17

- [CinemaPlates](src/CinemaPlates.cs) 的 RotateLocal 以逻辑画布的锚点旋转，再乘屏幕缩放。中心纹章、四角锁链、常驻雾带与 [CinemaBoard](src/CinemaBoard.cs) 插图共用。回归时检查 900 以外的窗口高度，尤其留意底边红雾能否贴住窗口下沿。

## 0.3.0 通用演出 · 2026-12-16

- 先看[独立调用示例](examples/CinemaExample.cs)和[里恩的实际接入](../里恩/src/RienCinema.cs)。[BusCinema](src/BusCinema.cs) 接收 BattleReel，管理播放、音效、跳过和释放。调用方给出 Current 判断战斗是否仍有效，持久边链由调用方 Dispose。角色编号、剧情、选人及专用资源留在角色侧。
- [CinemaTrack](src/CinemaTrack.cs) 对齐原画脚点，按画高 900 插值。短片用 `shortCut` 的两列递增时间映射播放秒与源秒，`ShortTime` 查原片姿势，`ShortElapsed` 反查音效或动作触发点。可设 `shortDuration` 提前收尾，播放时读取 `ShortLength`，没有配置沿用原时长算法。见[友方摘面具](../里恩/src/RienCinema.cs)。
- [SceneMotion](src/SceneMotion.cs) 按已登记的原生节点名挂漂移与粒子，必须先在关卡配置战场，不能进战后替换底图。水平视差用 `Drift.HorizontalOnly`。`VerticalWrap` 指每秒滚动的图高，正值上升，负值下降。先在关卡放两片同图，中心相隔一个图高，接片排在运动反方向，底部由地板遮住。`OverlayOffset` 决定歌词比底图高几层，默认 8，里恩 14，灰烬再高一层。
- [四角锁链](src/CinemaPlates.cs)只滚动 `uv == 3` 的取样位置，中央断链沿用纹章图。常驻边框从 IRA 末帧继续滚动。`KeepCorners` 第三个参数传 true 叠加流雾，默认仍只留链条。[雾带生成脚本](tools/edge_fog.cjs)供预览和插件共用，改完重建框架。
- [SceneLyrics](src/SceneLyrics.cs) 挂在场景中，按原生音源采样位置读取分句和字形，不负责切歌。传入原场景节点名、正交画高和本场有效条件，结束时调用 Dispose。字形池按最大叠句长度分配。画高 900，x 从中央起算，y 自顶向下。预览和图集制作见 [scene_lyrics.js](tools/scene_lyrics.js)，调用与重播测试见 [里恩](../里恩/src/RienLyrics.cs)及其 verify_partner.ps1。
- [BattleArrangement](src/BattleArrangement.cs)让原生主轨保留原唱，`Prepare` 预载同时间轴的 OGG。每帧调用 `Follow`，伴奏期间返回空以隐藏歌词。可选长回环先在原轨回跳，再到 `swapAt` 等拍换声。把句柄交给 `SceneLyrics.Accompaniment`，切终局前释放并还原主音量。无伴奏时沿用 `BattleTime`。
- [BattleScore](src/BattleScore.cs) 只接管调用方筛选过的原生 BGM。战斗回环补偿本帧越界时间。先注册 BindEnding，退场释放句柄。默认只定位一次高潮。可选的 `mix.sections` 每行是放映秒与曲内秒，`overlap` 控制相邻乐段等功率交叠，`gain` 每行是放映秒与原音量倍率。由 `CinemaEvents.Advance` 驱动，切曲、跳过和退场要清理附加音源。实例见里恩的 `tools/finale.cjs`。[碎镜生成器](tools/cinema_glass.cjs)提供可复用镜面图集和飞散轨迹，传入时间、位置与半径即可。角色姿势和身份切换归角色模组。用 [CinemaBoard](src/CinemaBoard.cs) 的 inserts 调整独立镜头长度，按放映时间排好 at，Locate 返回分镜和局部时间。保留特效原速。
- [CinemaBoard 与 CinemaEvents](src/CinemaBoard.cs) 提供多图层关键帧和单次事件，参见[屋顶终局](../里恩/src/RienFinale.cs)。画高 900，横坐标以中线为零，纵坐标从顶端算起。按图层顺序绘制，`@` 交现场回调，`#` 画色块，其余按资源名读取。按时间先后注册动作，Update 跨帧只触发一次。跳过或重开不补动作，别在 GUI 重绘时触发攻击。需要保留最后一句尾音时开启 `BattleReel.WaitForAudio`，持有最后画面，最多等 15 秒。
- 只需保留余音且要立即交回操作时，可启用 `BattleReel.AllowAudioTail`，例如里恩开场。默认关闭。自然结束会解除画面与指针拦截，余音最多保留 15 秒。跳过、取消、Current 失效或新演出开始会停止余音。两项同时启用时以 WaitForAudio 为准。带 seek 的对白独占一个 AudioSource，重新定位不打断 PlayOneShot 音效。
- `CinemaBoard.Layer.sheet` 可按 `fps` 播放仅存可见区域的序列帧，默认播一次。持续效果设 `loop=true`，按首个关键帧的相对秒数循环取帧，末关键帧后退出。`width/height` 是单帧画布尺寸。`frames` 每六个整数为画布 x、y、宽、高、图集 u、v，左上为原点，图块留一像素边距。前后遮挡和跨镜头相位见[里恩旋风](../里恩/tools/charge.cjs)。
- 分镜贴图和序列帧可设 `silhouette=true`，按原有透明度画纯黑剪影。同一张图后续层省略此项即可恢复原色。里恩终局的受击黑影见 [finale.cjs](../里恩/tools/finale.cjs)，网页用透明蒙版缓存同样的轮廓。
- `CinemaBoard.overlay` 在主镜头或插入镜头之后绘制，使用整段放映时间。固定歌词等跨镜头项目放这里，沿用 Layer 的关键帧和 Sheet。用[字幕工具](tools/cinema_lyrics.js)按歌词表和切歌点生成整句图集与时间表，演出不另启音源。
- [CinemaPlates](src/CinemaPlates.cs) 可单播 Proelium、BrokenClock 或 Blades。以调用时刻为零点，时长取 EmblemDuration。先核用户录像，再查本地素材和[里恩分镜](../里恩/里恩Boss战演出梳理.md)。图集和链节用本地素材，其他高清分层见[纹章绘制页](tools/纹章绘制.html)，图层文件放在 resource/ui/cinema_*.png。
- 调节[逐帧参数](resource/ui/cinema_motion.js)后先看[三段连播](../里恩/里恩Boss战演出原型.html)。构建机需 Node，运行 `tools/build.ps1 -Tests` 会打入 30 帧每秒的控制表并编译示例。游戏端不用 Node。里恩的 `tools/verify_partner.ps1` 核对 DLL 与预览页共用的逐帧表、贴图哈希和退场顺序。
- 强光分层要保住图案和字样。红板掠光跟各条入场，金色先射出光束再卷起浪头，亮芯熄灭后留烟。红点先出，剑花不随红环缩放。细碎光点合到 scatter，大粒子再单独运动。灰度光图透明端保留白色，否则强光中会出现灰边。里恩在开场第 8–34 秒逐张预热，增加图层时核对预热范围。

## 0.2.1 普通攻击伤害

- 规则和接入方式见[接口手册](接口手册.md)、[AdvancedRules](examples/AdvancedRules.cs)。[DamageStep](src/DamageStep.cs) 接收各角色的固定值和千分数，注册与注销随 BusProfile 一起生效。状态和加成取本段实际目标，暴击仍归 Poise。
- [StatusDamage](src/StatusDamage.cs) 在护甲前合计。攻击强化按 SourceKey 找原生记录，用 CalculationDamage 的局部变量只跳过这条记录的乘算。游戏更新时核对攻击方 Percent、Add、Mul 和 CalculateReducDamage 的位置。保持 AdjustDamage 内对 Combine 的调用、Flat 与 Outgoing 字段，旧里恩 0.4.28 会接管它自己的武器段。新里恩 0.4.29 只注册回调。
- 构建用 `tools/build.ps1 -Tests`。纯算式见 [RuleChecks](tests/RuleChecks.cs)，攻击强化去重、法术排除和登记生命周期见 [BusMechanics.CheckDamage](tests/BusMechanics.cs)。发布先更新框架，再更新依赖它的角色。

## 0.2.0 的通用战斗接口

- 规则以[接口手册](接口手册.md)和[可编译例子](examples/SupportExample.cs)为入口。先查看本版源码和用户确认的差异，再参考同级的 `boss战 瓦伦希娜/src/LucioGuard.cs`、`自定义播放战斗背景和BGM/src/NextRoundBuffs.cs`、`里恩/src/RienTrait*.cs`。不向瓦伦希娜增加框架依赖。
- [援护](src/SupportDefense.cs)按真正的单体命中接手，恢复原行动目标，延迟附效查 GetTargets。普通一招消耗一次。里恩每把单独投骰，第二把起先 BeginSegment，重新以原队友对抗，只有再次失败才可能再次扣层。[卢西奥兼容](src/LucioCompatibility.cs)在 Start 后按旧版签名接入，旧模组负责自身的技能、奖励及归位。升级旧版先检查 FindGuard 和 FinishGuardedAction.Finish。
- [下回合](src/NextRoundBuffs.cs)同装自定义背景时委托旧队列，独立时自己补丁，检查遮罩、空列表和重开。[作者规则](src/AuthorRules.cs)含职业标签、特质回调与阅读页注册，开战与获得可共用同一回调，防止递归重入。双栏排版和点击见 BusTraitReader、BusTraitHooks、BusTraitLinks。
- 破裂与沉沦在 [Sinking.cs](src/Sinking.cs) 同次取命中前层数，破裂直接改当前生命。两种威力在 StatusDice 中分别相加，仅普通威力进 StatusDamage。图标来自 `E:/lim/_save/素材库/_状态图标` 的 Burst、ParryingResultUp/Down、Reduction、Endurance、Disarming、Charge、SupportProtect。新增时同步 InternalConfigure、状态表、两语文本和 LastId。流血 103、燃烧 104 走原版。
- [BusMechanics](tests/BusMechanics.cs) 与 [BusTest](tests/BusTest.cs) 在带专用参数的后台游戏中运行，替代随机骰、状态写入或原生动作体。对有前缀接管的异步动作，测试用转写替换原生方法体，避免 HarmonyX 在跳过原方法时仍执行测试前缀。

- 0.2.0 与里恩 0.4.24、瓦伦希娜 0.8.0 同装的 Unity 后台模拟通过 27 份状态及图标、550 组数值和里恩分段回调。同装场景使用前置队列，双栏阅读与飘字仍需实战目测。

## 0.1.5 的状态飘字

- [沉沦](src/Sinking.cs) 触发时按受击前层数算出扣减额，显示沉沦图标、负号、红边蓝字。数值为提交给扣理智或扣血接口的额度，测试模式或其他减伤可能影响最终扣血。[构建脚本](tools/build.ps1) 直接嵌入状态表对应的 `bus97264_sinking.png`。
- [Tremor.AddStagger](src/Tremor.cs) 仅对实际前移量大于零的情况显示钢笔尖及金边数字。引爆从 Accumulate 进入独立反馈，保留原提示、音效与灼热列。三类数字在同一目标的最高层画布分行显示，按绝对值同步缩放。只有引爆行创建提示并占用提示高度。
- 后台 Unity 核对普通前移 7、沉沦 −3、−4、−30 的图标、描边、层级和堆叠，再接一次灼热引爆检查双列。测试桩替代扣血，实机战斗另看遮挡和实际扣减。

## 0.1.4 的沉沦说明

- [沉沦](src/Sinking.cs) 的层数以受击前为准。1～10 层与超过 10 层分别列出理智损失和消耗，无理智系统的替代伤害、战斗结束移除各单列。中英两档都直接以层数条件开头。游戏会把带空格的行首圆点单独折成一行。同步修改状态表 `Buff/97264016.txt` 和 [中英文文本](resource/status/localization.json)。验收边界为 10 层损失 3、消耗 1，11 层损失 4、消耗 3。

## 0.1.3 的位移接口

- [CombatMotion.Actor](src/CombatMotion.cs) 供自定义分镜复用播放器的根节点移动、归位和阵位校验。例见[接口手册](接口手册.md)及里恩的 `RienRender.cs`。同时检查两侧出手、未命中、打断和回位。
- 强壮使用本地解包 `Enhancement` 红箭头。回合结束的标签统一用 `#55D8EF`，修改时同步检查状态表与 `resource/status/localization.json`。

## 0.1.2 的界面回归

- 技能框染色与警告等级可分别登记。已选图标复用或清空时也要通知作者，入口见 [BusApi](src/BusApi.cs)、[接口手册](接口手册.md)。候选菜单在原版异步设置图标后再加标记。
- 自定义特质警告先登记 Traits 非零等级，再用同编号 TraitBadges 指定边框色和图标。图标由提供者持有至注销，等级仍控制警戒带。里恩 886347「对抗」使用一级、绿色友方三叹号。检查列表和详情在自定义、默认、无警告间切换时不残留颜色、图标。
- 旧瓦伦希娜会再次识别六位颜色关键词。数据保留原写法，框架排版时才把不透明色展开为八位，保留已有的链接透明度。图标占位色必须与旧模组明显不同，并同步 [InlineRules](src/InlineRules.cs) 和 [RuleWrapping](src/RuleWrapping.cs)。复用同一文本控件切换装备和技能，在多种宽度下查重复图标、串位和原始编号。排版失败只显示可读文字。

## 入口

### 多角色编辑器入口

默认入口仍使用原作者配置。角色可在自己的启动脚本中设置 `VFX_AUTHOR_CONFIG` 指向单独的 JSON。以此文件所在目录为基准解析 `game` 和 `mod`，`previews` 将音轨编号映射到角色模组目录内的 .vfx.json，`sourceAssets` 可优先读取 Assets 下的动作，`modelIds` 按模型文件夹名保留既有分镜编号。整招或按动作读轨由角色插件决定。离线 HTML 只供预览，保存语音与音效需使用接入游戏路径的完整版。修改本地工具后核对并执行 `node tools/vfx-editor/sync-bus.mjs --write --reviewed`，再不加参数检查，避免打包本机角色路径。

- 制作技能时先读 [巴士风技能描述](巴士风技能描述.md)。整招条件放骰段前，局部词条写进每个生效骰段，中英文和状态链接一并核对。本地范例看瓦伦希娜的 BattleSkill/885128.txt、resource/localization.json 和 tools/format_rules.ps1。只参考写法，不沿用旧状态键。

- 读者先看 [README](README.md)、[接口手册](接口手册.md)、[完整示例](examples/ExamplePartner.cs) 和 [Agent 制作指南](Agent制作特效.md)。离线版只供预览。完整工作流请看 [完整版接入指南](完整版接入指南.md)。配置语音和音效必须先接入游戏路径及作者自己的模组目录。
- 特殊攻击先读 [进阶规则示例](examples/AdvancedRules.cs)，再核对 SkillRules、DiceDefence 和 DamageRoll。补闪避要在伤害和附效前统一询问，败后追击按每次出招每个目标计数。游戏更新后复核 CalculationDamage 的原始骰、致命分支和目标修正入口。
- 注册和抽牌从 `src/BusApi.cs`、`src/AttackHand.cs` 读。警告查 `WarningArt`、`ActionWarning`、`SkillFrame`。一级使用 Wiki 黄色单叹号，只显示徽标和边框。二级和三级再加滚动条。按每张技能卡或特质的本条标识登记，勿从上一张卡底部的 Warning 条推断，说明文字查 `InlineRules`。状态表在 `Project_Depersonal/Assets/Resources/Config/Game/Buff`，资源登记在同级上方的 InternalConfigure.txt，语言在 `resource/status/localization.json`。
- `src/BattleStatus.cs` 为 27 个独立状态的入口，`Tremor.cs` 管混乱计量与反馈，`StatusLifecycle.cs` 管速度、守护、攻击强化和清理。攻击等级、威力、斗殴和暴击分查 StatusDamage、StatusDice、Poise。沉沦由 Sinking.cs 读取受击前层数。业的回合效果只由框架执行。加入新状态时同步检查 Grant 上限、清除时机、图标、双语文案与 tests/BusTest.cs。
- `CombatClip.cs` 定义 JSON 合同，`CombatMotion.cs` 管位移、重入保护、命中与复原，`ClipRenderer.cs` 管前后景和素材生命周期。先看框架当前实现与实际游戏程序集，再看本地已有角色模组演出、用户提供的参考视频和逐帧图。Wiki 用于核对姿势和含义，不推断未证实的帧序。

## 本地编辑器更新后必须同步模组版

本地完整版在仓库的 `tools/vfx-editor`，有模型扫描和角色专用分镜。模组里的 `tools/vfx-editor` 和启动器跟随仓库同步。只在上游源目录改代码，`tools/作者配置.json` 不参与同步，发布时保持空白。社区包只写作者选定的角色工程，原有角色同步逻辑只供维护仓库使用。模组内的离线版由同目录的 `bus-edition.template.html` 和 `animation.mjs` 组成，免服务运行。不要直接编辑生成的 `特效编辑器.html`。在仓库根运行下面的命令。

```powershell
node tools/vfx-editor/sync-bus.mjs --check
node tools/vfx-editor/sync-bus.mjs --write
node tools/vfx-editor/sync-bus.mjs --check
```

共用采样与绘制算法可直接同步。完整版界面、场景、音效、导入或导出等改动须先核对，移植通用部分到离线模板，再用 `--write --reviewed` 更新记录。新加入的本地编辑器模块也要纳入同步脚本的文件清单。专属素材不打包，社区版不写其他订阅。同步脚本会拒绝覆盖单独改过的模组版，先人工核对差异。协议变化时还须同步游戏端、示例和手册，不能只刷新校验值。

## 待办

### 工坊完整版特效编辑器首次配置

目标是让新作者在工作副本中完成接入，无需手填 JSON。工坊简介和[完整版接入指南](完整版接入指南.md)已注明解包工具需自备。当前可按指南手动配置，编辑器内仍缺少以下引导。

- [ ] **选择工程**　自动查找 Steam 游戏目录，允许手动修正。在界面选择角色工程，从 `BattleSkill` 表读取编号和名称，勾选技能后保存到工作副本的 `tools/作者配置.json`。发布包保持空白配置。
- [ ] **按功能提示依赖**　启动时检查 Node.js 20 或以上版本。素材库设置中说明，预览 `resources.assets` 的贴图和特效帧需指定游戏目录、开启 `scanLibrary` 并自备 AssetStudioCLI（`AssetStudioModCLI.exe`）。框架不分发该工具。连接游戏预览时检查「可视化攻击目标」`3801731500`。缺少可选工具仍应允许读取明文配置、编辑自有素材和音轨。
- [ ] **验收与同步**　从空白工坊副本选择角色、载入分镜，保存后重开并核对音轨。分别验证缺少可选工具时的提示、工作副本的写入范围及其他订阅未被改动。按上节流程同步编辑器，并更新接入指南的首次配置步骤。

## 兼容约束和复测

- 保留旧模组编号和角色逻辑。框架的 97264001 到 97264027 独立登记。各角色模组使用各自的 GUID，避免静态单例委托互相覆盖。玩家未配置的角色不接管攻击菜单。当前工坊依赖见[七项清单](IL2CPP/Workshop/README.md#打包)。
- 最小化后台并发。先运行 `tools/build.ps1 -Tests`。示例须能一起编译。开发者后台探针在 `tests/BusTest.cs`，只接受专用启动参数和结果目录。探针不进入发布包。后台数据与渲染器采样验证不能替代可见战斗验收。
- 历史验证（0.1.1）覆盖与里恩同场的 19 张表和图标、550 组数值、47 组补丁、手牌和 74 帧示例。
- 2026-12-12 复测覆盖 10 个状态表和图标、550 组数值、注册冲突回滚与注销、抽取及保留手牌、图标占位与回收、示例双向共 74 帧。第 11 帧存成 0.366667 秒，读回时和 11/30 秒会有尾差。图层起点、动作关键帧、命中点要用一致的微小容差。预览比较原速和慢放，重点看第 10、11、12、23 帧。
- 伙伴回归覆盖多槽改选、撤销、同名牌独立消耗、下一幕补牌、单方与对抗、护甲和减伤、免疫、倒地、换波及重开。里恩的共享手牌与瓦伦希娜的独立手牌分别验证，留意其他模组的同名状态。
- 工坊更新只提交各条目验收过的运行文件和作者资料。排除 temp、测试探针、私人资源和开发备份。Steam 更新中断时从本次发布清单核对实际文件，避免修改订阅缓存元数据。
