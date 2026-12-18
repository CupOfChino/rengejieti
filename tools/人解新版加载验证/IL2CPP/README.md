# 正式版隔离启动验证

入口源码与模块规范见[巴士底层](../../../mods/巴士战斗框架/IL2CPP/README.md)。以下步骤只在独立副本运行。测试插件会主动请求游戏退出，不能放进日常游戏、工坊或发布包。

## 已有单机版的增量更新

已有隔离包可以先运行 `Test-LocalTrialPackage.ps1 -Trial $test`，只读核对游戏版本、玩法与检查模块哈希、共享缓存路径。实际运行结果仍须按下方流程检查。重新导出目标用单独的 PowerShell 7 进程，避免接口检查用的 Cecil 0.10 与入口的 0.11 冲突。改动框架代码后即使游戏方法数不变，框架方法的元数据编号也可能改变，需更新 targets.tsv 与 refs.csv。

游戏程序版本相同时，重新编译并测试，完全退出后执行 `Update-LocalPlay.ps1 -Verified $test`。它同步日常副本的启动器、`BepInEx/plugins/Bus`、`BepInEx/BusLocal` 及发生变化的副本基线，随后运行启动器的 `--check`。失败自动还原，成功保留同级 `单机版回退-时间/原件`。手动回退时要将这一组一起还原，`游戏基线` 中的文件对应下文的副本 pc 目录。游戏本体已升级时须保留旧包并从已验证副本重新安装。不要覆盖 Steam 原版或把检测插件、退出标记复制到日常版。

战斗回归可只装 EventChecks，先于账号初始化检查原生空键首波、延迟完成、角色攻击、额外槽、锁血和指令。需要检查菜单时再加 StartupCheck。裸开隔离副本若停在「UserID 读取异常」，只说明没有完成 Steam 初始化。日常游玩用上面的启动器，在它自己的 BusPlayer.log 核对标题与接待，战斗回归通过不代表已进屋顶首轮。

- 建波先查 `Tremor.cs`。#88 的 ServerUpdateCurrentWaveEnemies 没有实例，TriggerEnemyAddedInBattle 有实例。显示层保留原始 Task，到 Run 后再校验当前战斗、动态数据和双边阵容。
- 属性配置就绪后，单项可能被移到 RoleAttrs、RoleSkills、RoleExAttrs。发装备前要等 RoleItems 存在，物品表号、UniqueKey、存档派生编号见两份 ItemLookup。大厅里临时返回的空列表不会持久化。
- 里恩战前用原生剧情状态和跳过节点，逐句构造 VoiceContext。HybridCLR 无法直接调用本机 FMOD 委托。Build-Runtime 可选编译 LocalStoryVoice，由宿主校验同库安装，传入内存采样。改读取逻辑后连同宿主重编。BepInEx/LogOutput.log 搜「巴士朗读」，BusPlayer.log 搜「战前原生剧情」。不分发音库或解码器。
- 右侧新特质列表走 UICharacterBaseTraitElement.FreshData / Reset，旧详情页仍走原控件。复用行时要同时还原外框和文字缩进。固定双栏阅读由 BusTraitHooks、RienTraitHooks 分别处理 UICharacterBaseTraitElement.OnButtonClick，按特质归属打开。OnTraitClick 也用于悬停或键盘选中，避免在那一步弹窗。隔离检查使用未绑定特质的空行，只验证点击派发，实机另测词条、滚动和返回。

### Steam 4.0.1 与安装基线 · 2026-12-18

- 4.0.1 于 12 月 18 日下发的资源编号为 111，代码编号为 125。两者独立递增，不比较大小。Resolve-GameCode.ps1、LocalBuild.cs 和 Start-Local.cs 均保留平台、分支与编号有效性检查，启动时按当前来源逐个核对五库哈希。更新后按新代码重新生成接口清单、业务包、运行时和启动器，下载版要把隔离副本的安装基线恢复为原版。StartupCheck 中 S942B 只核对 92 句原生对白的语音标识，另由游戏资源工厂读取两首曲目时长，不播放声音。
- 先看 `HotfixUpdate/hotfix_state.json` 的版本与代码编号。4.0.1 未下载热更时曾为 `buildId=0`、`codeAssetBuildId=0`，此时从 `StreamingAssets/HotfixBaseline/pc` 读取五库，避免沿用 4.0.0 的下载目录。单机启动器同时核对本体、副本及改写后的五库指纹。更新游戏后需重建副本。
- 编号为零时，`GetHotfixCodeDir` 即使命中也不会决定实际加载路径。若将暂存包复制进独立测试副本，启动前执行 `Sync-LocalBaseline.ps1 -Trial $test -Apply`，五库对照后只替换副本中有变化的文件，实测仅 `Project.Scripts.Runtime.dll.bytes`。脚本不用 `-Apply` 时只读。直接用 `New-LocalGameplay.ps1` 输出到测试副本的 `BepInEx/BusLocal` 时自动执行。保留副本自带的 `aot.list` 和 `aot_meta`，无需再放到 BusLocal。代码编号大于零时沿用下载版入口。
- 4.0.1 已去掉开发版 Managed。编译和转换通过 `mods/巴士战斗框架/IL2CPP/Resolve-GameReferences.ps1` 取当前 `aot_meta`，另从同库 Unity Managed 或 `DEP_UNITY_API` 补齐标准库和 Unity 模块。缺失的 Cinemachine、TextMeshPro、Sirenix.Serialization.Config、Rewired_Core 由 `DEP_EXTRA_MANAGED` 或本机 `tools-external/Depersonalization/Managed` 的四个独立引用提供。编译缓存位于巴士框架 `temp/可直接删除/编译引用-*`，不要打进运行包。
- `New-BusRuntime.ps1` 可用 `-InteropSource` 指向已验证的 19 个本机互操作 DLL，默认取日常版的 `BepInEx/interop`。先核对本地互操作库组合与 GameAssembly 的 SHA-256，缺少完整 AOT 参考集时不能直接把裁剪后的编译引用拿来生成引导接口。
- 八模组静态核对通过 85 项 IL 与反射检查、21 项模拟。实际构建核对 1664 项资源，22 项转换落在 13 个方法体，写入 257 处游戏接入和 14 处模组联动，两份 `skipped.tsv` 均为空。后续热更仍须重新核对动态定位、转换与游戏侧哈希。

### 热更 #105 的版本核对

2026-12-17 的状态文件中 buildId 和 codeAssetBuildId 都为 105，平台清单实际为 b103_pc，构建代码按清单记作 #103。先让 Steam 本体完成更新并退出，核对 HotfixUpdate 的状态、清单摘要及五个代码文件。大包断线可以按官方清单续传，校验大小和 SHA-256 后仅预放缺少的带摘要文件名的 bundle。同名目录索引、代码和状态交给游戏提交。

从 #88 升级要重新导出方法编号。Inspect-Transforms.cs 按原方法的 AsyncStateMachineAttribute 核对，_ChangeAttr 由 282 改为 283，CalculationDamage 仍为 479。CheckCrazyTraitState 的两处筛选从 337 改为 338，要一起检查 Build-CallSites.cs 和可视化攻击目标的 SecretTraitAvailability.cs。筛选分别读取 TraitData.Type 和 IsCrazyTrait，避免误接入只检查 CurrentState 的同型方法。


### 大厅房间路径与共享缓存

日常单机版、Steam 本体及旧验收副本可能共用 LocalLow 下的 CacheData。撤掉临时副本前和切换版本后运行 [Test-CachePaths.ps1](Test-CachePaths.ps1)，检查四种主缓存及 LocalizationSource 下的 MPT 是否还指向「本地Mod测试/temp/可直接删除」。脚本支持多层工坊测试目录，只读，可用 -CacheDir 指定备份。启动器的 --check 只校验游戏与模组文件，未涵盖这些缓存。

- 案例为 2026-12-17 的代码 #88。日志已出现「大厅模组与角色准备完成」，随后 2088 次读取错误都指向已撤掉的巴士热更78-1217。真正卡住的调用在 HallWorldInstance.Install → CoreHelper.GetRoomConfig → ESLoadManager.GetMptPath，抛出 Invalid path。先核对报错文件在当前 StreamingAssets 下是否存在。
- 确认退出游戏后，只移出命中失效目录的 ModuleCacheData.MPT、ResCfgCacheData.MPT、ResLibCacheData.MPT、VoiceRootCache_v2.MPT，按文件校验备份。保留 GameCacheData.MPT、LocalizationSource、热更及所有玩家存档。首次重建会慢一些，复查新文件内容、日志中旧目录和房间报错，再以实际进入大厅为准。后续验收优先隔离数据目录。
- 复测时四份缓存各有 14、4492、1158、1 处路径改指日常副本。查两份状态表预加载各 1684/1684、LoadHallWorld 后有 ClientRoomTirggerEvent 且不再出现旧目录和 Invalid path。

### 正式版战斗与界面回归

12 月 17 日 22:34，#105 的隔离验收完成。8 个玩法模块、636 个回调、85 次调用，零报错、零待接入。246 个原生方法与 2 个框架方法核对通过，单机版 34 个文件与验收包一致。记录在巴士框架的 `temp/验收记录-1217-105`。#109 的 PC 清单摘要与 #105 相同，游戏仍可能要求提交配置更新。未跑完整接待。

12 月 17 日 22:04 的 #88 隔离副本完成短测，用时约 38 秒。246 个原生方法匹配，另 2 个为框架方法。8 个玩法模块、636 个回调、85 次调用、零报错、零待接入。已核对首波、锁血、备用槽增减、特质点击归属、Buff 图标和 45 句原声匹配。日常版 34 个文件与验收包哈希一致。没有实测双持菜单最终显示、完整接待、实战伤害、音量与缩放画面。报告在巴士战斗框架的 `temp/验收记录-1217-2205`。

运行隔离验收时只启动一次。PowerShell 立刻返回提示符很正常，查看同路径进程及 `run-probe.once.started`。两次启动会让一份进程持有一次性标记，另一份没有退出检查，日志还可能混写。观察端给入口 160 秒准备，超时只表示没收到完整结果。出现两份日志时保留现场，等进程都退出，再用新标记重测，不能拼接报告。

- 先对照实机 #88 的调用链。瓦伦主动技的检定从 `TriggerHandOptionEffect` 进入，空动作表还会跳过成功触发。检查 ValennaPlugin、ValennaHunt、预知与装填。处置另看最终目标和强制闪避。完整接待要查卢西奥半血当轮及下轮准备时的属性来源列表，避免漏掉援军。
- 瓦伦希娜完整接待分开查半血触发和进场。日志若已有「卢西奥达到半血」和父辈语音，接着出现「角色摆位已失效」，查 ValennaReceptionPhases.cs 的 EnterNextRound。#109（PC 清单 b103_pc）中 AddBattleNpc 建模后，AddRoleToCurrentWaveEnemies 只把敌人写入战斗列表。SetRole 按角色 Key 经 CoreHelper.GetFightContentRoom 查房间，依赖 NPC 的 BattleRecordKey。增援先调用原生 TryAttachSummonRoleToBattleOnAuthority 登记归属，再检查房间。这个方法只设置归属和同步标记，保留原生临时敌人的回收方式。
- 实机验收看下一轮仅一位父辈、卢西奥半血锁解除、两人均可行动、回合准备正常，另测增援中重开。首波隔离检查不覆盖中途增援。
- 屋顶的良秀位排除伙伴。开战与转阶段加槽、共享 Malkuth、刃和血缘的队友判定含正式伙伴，排除召唤物。主角速度 50、瓦伦 110、卢西奥 55 时，正常槽数按此顺序从 1/2/1 变为 1/2/2。核对日志「良秀位」「Malkuth」「转阶段非召唤队员」。首轮和二阶段分别测试，别只看角色详情。
- `AttackHand` 记录普通调查员首次开攻击列表时的装备、已装攻击和原生分组。框架保留原生可用性，`SkillFrame` 在异步绑定期间暂时透明，原生 SetMasked 或池回收时恢复。默认 Tab 展开灰色技能。多槽按实际牌面将显示数据传给 LocalBattle.DrawSlot，警示等级由角色档案决定。手动缩放后用原生 FollowRolePos 同步整组 HUD。
- S950B 在 PlayVoiceSource 的七参上下文重载接入，避免发音人设置提前拦住本地原声。只在解码时增加音量，保留取消、跳过和翻页计时。分别选「无发音人」和有发音人测试，确认但丁和旁白无合成朗读。
- 经历特质行使用 Button_Select 和 HBox，基础特质仍走原底图。预知眼提示排版后要清除 U+2063、U+2064，人物库标题也要支持只传 RoleData 的情况。测试经历行复用、选中和详情返回。

### 大厅和幕间隔离验收

- 正式版代码 #88 的大厅缓存可用游戏内置加载方法在隔离副本中读取。只读备份的 `GameHallData` 和复制的 `CacheData/ResCfgCacheData.MPT`，不把角色库交给运行中的 HallWorld。日志「调查员共 0 个」出现在大厅读档前时，等读档后按角色库 Key 和唯一姓名复核，不清理未匹配的配置。
- 配置就绪后用临时 UIInterludePanel 调用原生 `_onClickVacationMode`。验证 8 个入口的空角色分支，再对有特质的临时角色打开、关闭心和领域编辑器。添加、移除单测需要 `RoleGrowthHelper.BindInterlude` 与成对的 UnbindInterlude。脱离幕间时 AddTrait 可走网络分支，即使 Task 完成也须检查角色身上的实际特质。
- 特质阅读器测试要在已激活的 UICharacterTraitInfoPage 父节点下绑定特质行，设置 IsOpen，点击 OnButtonClick 后检查两个 ScrollRect 和关闭。失活的父节点会让 GetComponentInParent 找不到所属页面。已用缓存中两阶段共 12 项里恩 Boss 特质验证。测试没有覆盖屏幕排版、真实人物外观和存档写回。
- 物品核对同时用表号与 GameHelper.UniqueKeyToInt。遗落的神谕的表号 886361 对应存档编号 -442395637。ES3 配置存在未加引号的整数键，严格 JSON 解析报错时先核实原生读取结果。

### 12 月 17 日单机首战复测

日常副本以配置 #92、代码 #88 进入 RIENBOSS，已观察到背包穿戴预知眼、52 行战前剧情、本机语音可用、原生快进按钮允许、进入屋顶选招、首次伤害和第二幕。隔离测试已校验 45 句音频和 45 个对话上下文，但听感仍以玩家实测为准。关闭时有一次 GamePoolManager.ClearPoolCache 空引用，发生在 Launcher.Uninitialize，勿与建波阶段混淆。

首战暴露了三处时序差异。复测时查以下信号。

- 初始化也调用 UpdateControlRoleOnRoundStart。首次定槽移到双方 BeforeRoundStart 之后、首个 ServerActionSelect 之前。搜索「正式版选招前，第 1 幕」。一名调查员带瓦伦希娜和卢西奥时预计我方 2 / 1 / 1，里恩 5。
- 角色动作资源在 DownloadExternalResource 或 _LoadResByRTE 后、写缓存前处理。旧 _LoadResByExtra 路径未命中会把 550 PPU 当成 64。切换角色和待机帧时一起检查脚点与尺寸。
- 房间编辑器的 LoadSceneInit 用于反填配置。实际房间挂 UpdateSyncSprite，并从现有渲染器补找缓存层。RIENASHES 的两个 _next 节点复用贴图，保留层序和节点名。过场查「镜头已接入屋顶图层 8/8，雾层 6/6」。
- 选招和选目标的技能说明共用 _ShowSelectSkillInfo。正式版会把 NormalDesc 当成附注再包一层富文本。Buff 的 HUD 提示写 Text_NameContent，背包提示写 _itemDescElements。两条路径都在 UIDetailedTipPanel.Open 的异步任务内直接赋值，必须等任务完成，再核对面板是否已复用。

### 订阅入口的边界

本机旧入口为 Doorstop 3.4.0，配置指向工坊 2925170762 的 BepInEx.Preloader 5.4.17，工坊扫描器 BepInEx.Workshop.dll 是它的 patcher。旧 Doorstop 能识别 IL2CPP，但旧配置未提供对应宿主。当前实测组合是 Doorstop 4.6、CoreCLR 和 BepInEx 6 IL2CPP，见 [Doorstop 4 运行时变化](https://github.com/NeighTools/UnityDoorstop/releases/tag/v4.0.0) 和 [BepInEx IL2CPP 安装说明](https://docs.bepinex.dev/master/articles/user_guide/installation/unity_il2cpp.html)。

代码 #88 的 UGCManager.SetSteamModActive 遇到 Plugin 标签直接返回 false。订阅项目能下载、能加载关卡数据，都不能证明插件代码已运行。现有本地包仍绑定开发机的资源路径和五个热更文件，不能直接当工坊发行包。未来先验证一次性启用，再验证从工坊路径解析插件、版本检查和回退。订阅和加载的分工见 [Steamworks 工坊接入](https://partner.steamgames.com/doc/features/workshop/implementation)。

Windows Build 27439983（2026-12-17）复核时，按以下顺序区分发行文件、前置启动和游戏加载。

1. Steam 清单 1477071_5812885573769430526 中的 winhttp.dll 和 doorstop_config.ini 均与安装文件的 SHA-1 一致。该版本仍随包分发旧引导，配置指定[原前置 2925170762](https://steamcommunity.com/sharedfiles/filedetails/?id=2925170762&l=schinese)。新增工坊 ID 不会改变这个路径。
2. 旧版日志显示 Preloader 先加载 BepInEx.Workshop，再由 WorkshopLoader.Initialize 调用 ModMag.Init 扫描订阅目录。更新后未见同样的启动记录。恢复时先看前置日志时间及扫描记录，再验证各模组能否加载。
3. 代码 #88 的 HotfixBootState.OrderedHotfixAssemblyNames 只列五个游戏程序集。Battlehub.RTScripting 能从编辑器工程读 RuntimeAssembly，未查到普通订阅触发它的路径。NetworkModManifest.Capture 跳过 Plugin，联机数据同步也不能作为 DLL 启动依据。

[官方测试答疑](https://www.taptap.cn/moment/851970947782020789) 提及测试期插件兼容问题。[正式上线公告](https://www.taptap.cn/moment/882304041311274088) 介绍联机模组同步，未说明单机 C# 插件如何接入。后续优先核对新版单机入口示例、原前置更新及官方旧版分支。

### 编辑器脚本与工坊配置对照

2026-12-17，代码 #88。离线使用同一份最小测试工程，包含剧本、房间和只写日志的 LabNote 组件。没有执行组件。自动审批阻止了隔离副本启动，以下结果不等同于游戏进程内测试。

- 用正式版 Battlehub.RTEditor 的 ProjectAsyncImpl.GetExt 和 FileSystemStorageAsync.GetValueAsync 读独立工程，确认 Values/RuntimeAssembly.rtrun 的 3584 字节与原样本一致。补上 RuntimeTypeGuids.txt 后，编辑器存储层也能读到类型表。读取文件不代表已经实例化脚本。
- 从 Project.Scripts.Runtime 反编译提取 FactoryConfigLoader 的扫描方法，离线改用 .NET 的任务和时钟，按 Windows 普通模式运行。GetUGCFolderTxtFiles 只收录 ModuleForm.txt、房间文件和补入的类型表。ExtraUGCProject 只扫描 Assets/Resources/Config，得到剧本和房间。两条路径都没收录 .cs 或 .rtrun。
- 正式版备份的 216 个托管程序集及本次 5 个热更文件中，未见对 Battlehub.RTScripting 的直接程序集引用。该库自身在场，仍需区分编辑器组件、反射和正常订阅入口。以后复查先看 ScriptingInit 是否在普通启动场景实例化、RuntimeScriptsManager 是否打开了订阅工程。已有巴士入口的副本不能用来证明工坊能独立启动巴士。

## 单机玩法验收 · 2026-12-17

本机热更已从配置 79、代码 78 升至配置 92、代码 88。先查实际进程的 `HotfixRuntimeEntry`，再查 `HotfixUpdate/hotfix_state.json` 与 `code/pc` 五个文件的哈希，最后才参考 Steam 基线。只更新配置时也要复查工坊角色和房间。代码升级会改变方法编号，伤害结算状态机这次由 478 变成 479。

日常本地入口在游戏目录的 `本地Mod测试/巴士单机本地版/启动巴士单机版.exe`。先登录 Steam，退出已有游戏。启动器检查本体和五个热更文件，不接受旧代码与新模组混装。使用单机模式，保留工坊数据工程和源码仓库的外置资源路径。日常运行日志为副本根目录的 BusPlayer.log 及 BepInEx/LogOutput.log。退出后从 Steam 启动即可回到原版入口。两者使用同一份玩家数据，原版不会因此获得新插件。

17:28 隔离副本实测到可交互的标题菜单。619 项业务回调起步，8 个玩法模块，2436 次回调、7 次内部转换，报告 0 错误、0 待接入。两份剧本各注册一次，ModuleManager 对 RIENBOSS 和 VALENNABOSS 分别返回 1 个房间，两组伙伴和 Boss 配置存在。临时角色验证里恩职业、额外槽增减、锁血和指令。已验证新缓存写入，复测没有大厅反击空引用。第一次重建全量数据时还出现与原版相同的第三方 Excel 1252 编码提示，后续从缓存启动未出现。日常包剔除所有检查模块，启动器通过 --check。尚未验证真实选角、渲染、接待实战和结算。

1. 在仓库根目录串行跑 `tools/Test-CurrentSuite.ps1` 和本目录的 `Export-ProbeTargets.ps1 -OutputDir <新检查目录>`。旧工坊库只供接口检查。换一个 PowerShell 7 进程构建运行时，避免两套 Cecil 混用。
2. 用下文的 `New-LocalProbe.ps1` 准备临时入口和接口清单，保留其 overlay、build、check。执行 `Build-GameplaySources.ps1 -Game $game -Overlay $overlay -Work $mods -Bridge $bridge -EmbedAssets`。其中 $bridge 为 build 下的 BusCombat.GameEvents.dll，$mods 为巴士 temp 内新目录。每个业务程序集独立配一份资源包，核对 1664 项，直接嵌入里恩整包会超过解释器可用容量。
3. 执行 `$pc = & ./tools/人解新版加载验证/IL2CPP/New-LocalBattleBuild.ps1 -Overlay $overlay -Gameplay $mods -Bridge $bridge -Check $check`。先合并 22 个转换，再为 248 个游戏方法及 14 个跨模组方法生成回调，写回后复查签名。Transforms-78.txt 是历史映射样例。新版本必须按真实五文件哈希、方法签名和转换结果复核，不能只改编号。不得修改正式热更目录。
4. 在独立测试副本装入同一套 overlay、接口检查模块、EventChecks 和 StartupCheck。执行 `New-LocalGameplay.ps1 -Overlay $overlay -Assemblies $mods -Pc $pc -Output "$test/BepInEx/BusLocal"`。测试包只在本地使用，玩法清单含本机资源路径。Steam 保持登录，副本需要本作的 Steam 上下文。保留原版的 DontLoadModsList.txt。已有同键工坊工程时不要重复放入 ExtraUGCProject。
5. `probe.txt` 内核对模块数、回调错误、待接入项、两道锁血、职业、多槽、实际可点击按钮和两份剧本数据。标题界面的提示按钮与菜单按钮独立。默认不点界面。只在已获授权的隔离副本中可用 retry-steam.once、retry-userid.once 各重试一次，confirm-resource.once 的内容必须逐字匹配下载询问。测试会请求游戏退出，确认已退出再运行 `Install-LocalPlay.ps1 -Verified $test`。游玩目录仅保留巴士入口，不能有 LocalBattleProbe.dll、BusModules 或一次性标记。

注意游戏会共用 LocalLow 数据并轮换自动备份。启动前备份存档，测试后按相对路径及哈希比较。大厅刷新里恩时按配置技能补齐反击，无活动剧本时不要写临时来源。自定义技能动作及心的清理事件留在运行时视图，直接挂到共享表会使 MemoryPack 无法保存 ResCfgCacheData.MPT。进入菜单与战斗内完整验收分开记录。

## 按键初始化及菜单长测 · 2026-12-17

Steam build 27439983 的无插件副本也会在 `KeyboardMoveWindowGuard..ctor` 抛出 `NotSupportManaged2NativeFunctionMethod`。先核实[HybridCLR 错误说明](https://www.hybridclr.cn/docs/help/commonerrors)和本机日志。只有旧基线 SHA-256 为 `6590A4F06DE4755749B2161DD2A1502238ED435EA1C2E8D3FB4C14EF4F9EE36A` 时才适用[输入兼容试验](../../../mods/巴士战斗框架/IL2CPP/compat/WindowInput.cs)。新版本先测未改的副本。

1. 用下方“复跑”准备一次性游戏副本和探针。对 `$lab/overlay` 执行下列命令，确认已备份游戏数据基线。输出只供独立副本测试，不随前置发布。
2. 在独立副本的 `Depersonalization-Release_Data/StreamingAssets/HotfixBaseline/pc` 只使用生成的同名文件，原安装、官方热更缓存保持原样。不要把临时目录中任何游戏 DLL 提交到 Git。若副本中已有同名文件，先确认是独立文件并备份。
3. 加入 overlay 后从副本根目录运行批处理模式。看 `probe.txt` 里的 `startup`、Unity 的 LocalTest.log 和巴士加载日志。菜单检查最多等 360 秒，按钮激活须连续采样四次。终止一次性等待可在副本 BepInEx 下放置 `end-check.once`，下一次移走该文件。只写了 battle-metadata-ready 的普通短测不能确认菜单可用。

```powershell
$inputBuild = & './mods/巴士战斗框架/IL2CPP/compat/New-WindowInput.ps1' -Overlay "$lab/overlay"
& './tools/人解新版加载验证/IL2CPP/New-StartupCheck.ps1' -Overlay "$lab/overlay" -BattleApi "$lab/build/BusCombat.GameEvents.dll" -Work "$lab/build"
```

隔离试验只改构造、窗口归属和移动按键采样三处。使用游戏已有的焦点、鼠标视口和本地 GetKey，保留暂停、Rewired 映射、组合键及松键逻辑。视口边界无法区分其他窗口遮挡，真实切窗操作还需验收。105178 个方法编号和签名与原基线一致。3 次按键管理器初始化通过，239 个方法复核通过。两轮菜单长测都遇到官方启动热更下载或校验失败且 forceUpdate=True，未能进入菜单。没有哈希不匹配详情，不能断定为代理或某个文件。后续结果见下方正式安装的热更复核。实测见巴士模组 `temp/巴士输入验证-20261217/启动对照.txt`。

## 正式安装的热更复核 · 2026-12-17

- 区分 Steam 安装版本、游戏内强制更新、模组运行三步。看 `Player.log` 里的 `HotfixRuntimeEntry` 实际版本和 `HotfixUpdate/hotfix_state.json`。本机 4.0.0 release/pc 经原版更新器应用 #79／代码资源 #78。自动重启报 `Collection cannot be null`，手动再开后已加载新版本。原 `KeyboardMoveWindowGuard` 构造异常未再出现，勿把旧输入补丁套到新版。
- 本次原版更新器每个对象限 30 秒，最多并行 8 个，重试时会重建临时下载目录。最大界面包单下 27.16 秒通过，同时下载两个包时 30 秒只收到 73,138,176／85,441,609 字节。旧日志只报下载或校验失败，不能仅据此断定代理故障。经用户授权，按官方最新接口返回的资源清单核对 SHA-256 和大小，仅新增 10 个界面资源到 `HotfixUpdate/aa/pc`，由原版下载其余 75 项并写状态。落盘 85 项复核通过。遇到新版本需重新获取清单，不改状态文件、不跳过校验。
- 本次运行程序集在 `HotfixUpdate/code/pc/Project.Scripts.Runtime.dll.bytes`，MVID 为 `e52ef90a-413a-438b-b151-7269cf30ed47`。与旧 `巴士战斗回调实测-20261217/targets.tsv` 静态比对，237 个游戏方法签名都在，234 个元数据编号改变。另有 2 个 Unity、2 个框架目标不在上述计数内。检查工具仍默认使用安装基线，需切换引用、重新导出目标并用隔离副本重跑。工坊枚举不能证明玩法 DLL 已加载。读表报 `Encoding 1252` 时按紧随异常的 xlsx 路径分辨具体工坊条目。

## 复跑

使用 PowerShell 7，在仓库根目录执行。先核实本机游戏基线与本机 SDK，使用完整路径指定官方 [BepInEx 6 IL2CPP be.793 压缩包](https://builds.bepinex.dev/projects/bepinex_be/793/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793%2Bdbc82f0.zip) `$zip`。脚本会核对 SHA-256。

```powershell
pwsh -NoProfile -File tools/Test-CurrentSuite.ps1
pwsh -NoProfile -File tools/人解新版加载验证/IL2CPP/New-LocalProbe.ps1 -Zip $zip
```

1. 用构建输出的验证包目录作为 `$lab`。独立副本放入 `本地Mod测试/temp/可直接删除/<本次测试名>`，只复制当前版本的程序、Unity 数据和依赖。不要混入旧前置。备份本地存档，确认游戏已退出。在空白副本里加入 `$lab/overlay` 内容。默认只有巴士和独立观察用的 [LocalBattleProbe](LocalBattleProbe.cs)，不含业务模组。
2. 如需验证七个模块，执行下方命令。只把 `$lab/checks` 生成的 `BusModule.*.dll` 及 `modules.tsv` 放在另一份独立测试副本的 `BepInEx/BusModules`。这些模块只校验各自的方法签名，与原模组的玩法 DLL 不同。清单将瓦伦列在最前，运行时它必须等自定义心和背景就绪。
3. 仅在测试副本执行 `Depersonalization-Release.exe -batchmode -nographics -logFile LocalTest.log`，工作目录为副本根目录。探针要求路径和一次性标记。检查 `BepInEx/LogOutput.log` 有 BootCompleted、加载顺序正确，`probe.txt` 为零或七个模块且末行是 battle-metadata-ready，Unity 正常关闭。不得只看进程退出码。把副本 `BepInEx` 内的 `observed.tsv`、`probe.txt` 放入相应的 `$lab/check`，与 `targets.tsv`、`refs.csv` 配对比较。

```powershell
pwsh -NoProfile -File tools/人解新版加载验证/IL2CPP/New-ModuleChecks.ps1 -Overlay "$lab/overlay" -Check "$lab/check" -OutputDir "$lab/checks"
pwsh -NoProfile -File tools/人解新版加载验证/IL2CPP/Compare-ProbeTargets.ps1 -Directory "$lab/check"
```

## 0.2.0 战斗回调验证

按照上面的构建步骤生成新的 `$lab`，使用下列两条命令替换原来的七模块命令。只给隔离副本复制八份外层模块及清单。游戏退出后再把 probe.txt 和 observed.tsv 放回 check 目录，执行第二条命令。

```powershell
pwsh -NoProfile -File tools/人解新版加载验证/IL2CPP/New-ModuleChecks.ps1 -Overlay "$lab/overlay" -Check "$lab/check" -OutputDir "$lab/checks" -BattleApi "$lab/build/BusCombat.GameEvents.dll"
pwsh -NoProfile -File tools/人解新版加载验证/IL2CPP/Compare-ProbeTargets.ps1 -Directory "$lab/check" -RequireBattleEvents
```

[EventChecks](EventChecks.cs) 是一次性测试模块，依赖里恩接口检查。只允许批处理模式、隔离路径且未创建世界。用独立事件管理器及新建角色测试 14 次派发和 6 次原生 OnAttack，核对角色回调、里恩指令 I、重绑和移除。受击委托单独触发，尚未跑完整 OnHit。测试使用原生 ChangeAttr 和属性下限，临时空表只供属性名与幕间界面本地化查询，离开同步作用域时恢复。不得带入正常前置。

2026-12-17 复核记录在巴士模组的 `temp/巴士战斗回调实测-20261217`。probe.txt 为八模块，solo.txt 为空载，数值实测.log 来自最后一次短测。游戏进程退出后还要查 Unity 日志，不能只看成功标记。延长运行后，无插件图形副本、0.1.0 空载与 0.2.0 八模块副本在 `KeyboardMoveWindowGuard..ctor` 均遇到 `NotSupportManaged2NativeFunctionMethod`，见启动对照.txt。后续版本先确认输入初始化不再报错，再验收配置、真实角色、菜单和战斗。

## 0.1.0 实机结果与诊断 · 2026-12-17

- Steam build 27439983，Unity 6000.0.64f1。[GenerateInterop.cs](GenerateInterop.cs) 只读 AOT 参考集，按唯一短名对齐引用，处理两种 modreq，单线程生成 10 个库。完整 Cpp2IL 曾在 3.5 GB 内存上限下失败。当前集合仅用于验证入口。保持互操作预加载及自动更新关闭。不要伪造生成缓存。
- 启用 UnityLogListening 时，加载器注册 Unity 日志回调发生 AccessViolationException。关闭后避开该问题。另一次热更刚登记就查询类型，也在启动时崩溃。入口已改为等待 AOT 的 BootCompleted，它在游戏完成 InvokeHotfixRuntimeEntryAsync 之后才设为真。不要用早期类型缓存或固定秒数判断游戏已就绪。
- 统一前核过 618 条声明。合并后 574 条中有 572 条对应 239 个不同的游戏或 Unity 方法，按参数、返回值、实例或静态和方法编号比对一致。另两条里恩补丁指向框架内部。动态目标类 32 个，需分别复查。运行时读取 MVID 抛出异常，不能宣称游戏热更与本地程序集逐字节相同。
- 最终版本零模块、七个检查模块两次均正常退出。[DiceCheck.cs](DiceCheck.cs) 通过巴士读取游戏骰级 0、5、2、0、1、3、4，用当前里恩和框架判断核对 49 种组合。Harmony 后置回调只作用于测试插件自己的函数，49 次且卸载通过。未对实际游戏方法打补丁或进入战斗。
- 业务编译产物仍是 BaseUnityPlugin。当前共 20 个 Transpiler，巴士 4 个、里恩 2 个、瓦伦希娜 8 个、可视化目标 5 个、跑团伙伴 1 个。游戏反射返回 Il2CppSystem.Reflection 类型，Harmony 接收 System.Reflection.MethodBase。解释器方法可能共用入口。[HybridCLR 兼容提案](https://github.com/BepInEx/Il2CppInterop/pull/251) 未在本机采用，后续必须验证游戏方法回调不会影响其他方法，原函数执行一次，重开和卸载不残留。
