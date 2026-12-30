# 巴士战斗框架 · AI 协作与维护手册

**[最高优先级 · 框架修改归属](../../AGENTS.md)**　只有负责框架的对话可以修改框架。其他模组如需改动框架，请整理需求、受影响模组、复现方法和预期结果后转交框架负责人（见仓库根 `AGENTS.local.md`）。用户明确授权当前对话修改框架时，按用户授权范围执行。

---

## 一、当前唯一生效基线

- **游戏版本**　《人格解体》Windows 单机 **4.0.2 · 资源 643 / 代码 660**。两项编号以 `HotfixUpdate/hotfix_state.json` 的 `buildId` 和 `codeAssetBuildId` 为准。框架、多行动槽、攻击目标可视化及两场接待战的运行件须配套。独立调查员 SD 模型可单装。线上版本以发布记录为准。
- **加载机制**：游戏官方内置加载器 `ProjectX.Modding.RuntimeModLoader` 读取各条目根目录 `mod.json`（`IProjectXMod`）。
  - 框架（`3854908953`）入口：`Bus/BusCombat.Loader.dll` → 校验并加载 `Bus/BusCombat.GameEvents.dll.bytes`（`BusGameHost`）。
  - 其余已发布子模组入口：`Bus/BusEnable.<Id>.dll`（空标记），由框架在 `OnModsLoaded` 收齐后按 `LoadedMods.SourcePath` 定位并统一校验、加载。
  - **排错日志**　按 `Player.log` 里热更初始化、入口加载、更新应用的先后顺序判断运行版本。查 `[BusWorkshop]`、`[BusInterlude]`、`[BusFlow]`、`[BusHand]`。若堆栈为 `DepModEntry+WaitForBoot`，对照游戏根目录的 `DepMods/DepModLoader.log` 查旧入口。旧入口与官方 `BusNativeEntry` 使用不同的宿主校验值，不能把旧入口的报错当成新包损坏。
- **程序集与规则规模（4.0.2）**
  - 校验引擎 `GameAssembly.dll` 和当前生效的全部程序集。代码 660 使用 `HotfixUpdate/code/pc` 的七库，含 `Project.ModPatcher.Runtime` 和 `Mono.Cecil`。仅代码编号为零时使用 `StreamingAssets/HotfixBaseline/pc` 中的五库。由 [Resolve-GameCode.ps1](IL2CPP/Resolve-GameCode.ps1) 统一选取，禁止混用或补回旧库。
  - 当前七项有 299 个绑定目标、315 种规则组合，24 处 IL 转换涉及 15 个方法体和 28 个回调。带入投影按队伍快照隐藏。带 `Bus.NoMythicalSettlement` 的装备在神话编号去重前排除，同编号的正常战利品照算。七项构建统一使用 `-PublishedOnly`（跑团伙伴不发布，严禁碰第三方 `2919360679`）。
- **业务层版本**　`src/BusApi.cs` 标注 `0.3.2`。源码提供 32 个独立状态（`97264001–97264032`、`bus97264_`、`bus97264.`），包括坚守。战斗演出保护由框架和自定义背景共同提供。

---

## 二、目录与架构地图（去哪找什么）

| 路径 | 职责与定位 |
| --- | --- |
| `src/` | **唯一业务源码**（40+ 文件，条件编译 `DEP_CURRENT` / `BUS_GAMEPLAY` / `BUS_GAME_EVENTS`）。注册/手牌看 `BusApi.cs`、`AttackHand.cs`、`AuthorRules.cs`；状态看 `BattleStatus.cs`、`StatusSet.cs`、`Tremor.cs`、`Sinking.cs`、`Poise.cs`、`StatusLifecycle.cs`、`StatusDamage.cs`、`StatusDice.cs`；UI/镜头看 `ActionWarning.cs`、`SkillFrame.cs`、`InlineRules.cs`、`RuleWrapping.cs`、`BusTrait*.cs`、`BattleInspection.cs`、`PartnerMythicalLock.cs`；演出看 `CombatMotion.cs`、`BusCinema.cs`、`CinemaBoard.cs`、`CinemaPlates.cs`、`CinemaTrack.cs`、`SceneMotion.cs`、`SceneLyrics.cs`、`BattleScore.cs`、`BattleArrangement.cs` |
| `IL2CPP/Gameplay/` | **共用运行入口**：`HookRegistry.cs`、`Build-CallSites.cs`、`LocalTransforms.cs`、`InterludeWork.cs`、`LegacyHost.cs` 等 |
| `IL2CPP/Workshop/` | **工坊正式入口与打包流程**：`Bootstrap.cs`、`WorkshopPlugins.cs`、`BattleRules.cs`、`Build-Rules.cs`、`Build-Workshop.ps1`、`New-Workshop.ps1`、`Test-Workshop.ps1`、`StoryBank.cs`。详细命令与七项表见 [IL2CPP/Workshop/README.md](IL2CPP/Workshop/README.md) |
| `IL2CPP/`（根目录与 `compat/`） | `GameEvents.cs` / `BattleContacts.cs` / `Build-GameEvents.ps1` 为现行共用桥接；其余 `New-BusRuntime.ps1` / `BusContracts.cs` / `ModuleHost.cs` 为**旧 BepInEx 6 单机对照环境**（见 [IL2CPP/README.md](IL2CPP/README.md)） |
| `Project_Depersonal/` 与 `resource/` | 32 种状态配置表（`Config/Game/Buff/97264001–97264032.txt`）、`InternalConfigure.txt`、双语文案 `resource/status/localization.json`、纹章图与 `resource/ui/cinema_motion.js` |
| `tools/` | 离线/完整版特效编辑器副本（由仓库根 `tools/vfx-editor` 同步）、纹章/歌词/雾带/碎镜生成脚本、旧版 Mono 编译脚本 `build.ps1` |
| `tests/` | 离线回归测试：[Test-InlineRules.ps1](tests/Test-InlineRules.ps1)、`Test-Interlude.ps1`、`Test-SharedHooks.ps1`、`Test-EditorSetup.mjs`、`RuleChecks.cs`、`BusMechanics.cs`、`BusTest.cs`（探针严禁进发布包） |
| `examples/` | 面向作者的可编译示例（`ExamplePartner.cs`、`SupportExample.cs`、`AdvancedRules.cs`、`CinemaExample.cs`、`cross.vfx.json`） |

---

## 三、高频维护流程速查

<a id="1-官方-401-代码热更适配"></a>

### 1. 官方版本更新与代码热更适配

1. 优先使用 [Invoke-HotfixCheck.ps1](IL2CPP/Workshop/README.md#本地热更检查) 对照上次快照。默认只检查，`-Build` 串行重建，`-InstallAndTest` 才写本机并验证标题画面。手动核对 `GameAssembly.dll` 与当前生效的程序集哈希（`Resolve-GameCode.ps1`）。本机若无法自动定位 Unity 引用，在仓库根目录执行 `$env:DEP_UNITY_API=(Resolve-Path -LiteralPath 'tools-external/Depersonalization/UnityApi').Path`。
2. 检查仓库 `tools/人解新版加载验证/IL2CPP/Inspect-Transforms.cs` 与 `IL2CPP/Gameplay/Build-CallSites.cs`：
   - 按本批生效目录核对全部程序集白名单（`New-Workshop.ps1` 的 `runtime.txt` 校验）。
   - **4.0.2 适配**　`Inspect-Transforms.cs` 分别核对安装基线与热更版本，不能用安装基线的编号 0 跳过校验。通过 `AsyncStateMachineAttribute` 定位回合开始、HUD 状态展示与结算生成和展示。伤害、属性变化、骰子结算及目标确认后的状态机须按实际程序集复核。HUDBuffElement.UpdateBuffLayerShow 新增两参重载，NextRoundBuffs.ShadePending 只接无参入口。特质悬停卡 SetElement 的第四参为 RoleLibraryData。热更后须在 tools/Test-CurrentMod.ps1 核准主库并生成四参编译副本。可视化、三款独立模型及维吉尔都需精确绑定 RoleGrowthHelper.BuildRole(RoleLibraryData)。原始 #78 日志保留作历史转换输入。
   - 重新采集回调并生成规则及 `Catalog`。用已发布组合的完整签名、转换回调和 `bind.tsv` 逐条比对。疯狂特质筛选须同步检查 `Build-CallSites.cs` 与 `SecretTraitAvailability.cs`，确认条件成员仍为 `Type` 和 `IsCrazyTrait`。更名映射在 [Hotfix.Runtime.ps1](IL2CPP/Workshop/Hotfix.Runtime.ps1) 按官方主库哈希限定。伤害状态机变更需同时检查动态入口和方法体转换，另查 `SetDamageCore`、`OnHitCore` 与结算页新增的原生分支。
3. IL2CPP 登记统一用声明类型的 `Module`，避免 `Assembly.ManifestModule`。
4. 构建入口 `IL2CPP/Workshop/Build-Workshop.ps1 -Overlay $overlay -PublishedOnly` 已包含 `tools/Test-CurrentSuite.ps1`（8 项、IL 与反射、行为检查）和 `Test-Workshop.ps1`。另跑 `tests/Test-HotfixCheck.ps1`、`tests/Test-Interlude.ps1`、`tests/Test-SharedHooks.ps1`。
5. **子模组 DLL 改动会改变 [WorkshopPlugins.cs](IL2CPP/Workshop/WorkshopPlugins.cs) 使用的 `Catalog` 哈希**。已发布七项用 `-PublishedOnly` 统一重建并核对新旧组合。独立维吉尔用 [`-WithVergil945` 本地开发候选](IL2CPP/Workshop/README.md#维吉尔本地开发候选)，同批重建开发宿主，禁止混入发布或安装流程。

### 2. 本地特效编辑器改动与同步

模组内的 `tools/vfx-editor` 与离线页 `特效编辑器.html` 由仓库上游 `tools/vfx-editor` 生成，**只改上游源目录，严禁直接编辑模组副本或生成的 `特效编辑器.html`**，发布前保持 `tools/作者配置.json` 为空模板。

```powershell
# 在仓库根目录执行
node tools/vfx-editor/sync-bus.mjs --check
node tools/vfx-editor/sync-bus.mjs --write          # 核对并移植通用变更后可加 --reviewed
node tools/vfx-editor/sync-bus.mjs --check
node mods/巴士战斗框架/tests/Test-EditorSetup.mjs
```

### 3. 新增或修改框架状态 / 公开接口

- 新增状态须同步：`Project_Depersonal/.../Buff/`、`InternalConfigure.txt`、`resource/status/localization.json`、`src/BattleStatus.cs`（常量、`LastId`、`Grant` 上限）、`src/StatusLifecycle.cs`（清除时机）、[接口手册.md](接口手册.md) 与 `tests/BusTest.cs`。
- **状态文案**　按[巴士风技能描述](巴士风技能描述.md)核对表内 `Des.InputText` 和 `Des.TarKey` 对应的双语词条。前十项还须同步自定义背景的同源旧表，保留旧编号和键，映射见 [check_status_text](tests/check_inline_catalog.py)。鲜血护盾与安瓿的战中说明由 [BattleSupport.Describe](src/SupportHooks.cs) 按实际效果生成。两套词库均由 [Build-GameplaySources.ps1](../../tools/人解新版加载验证/IL2CPP/Build-GameplaySources.ps1) 读取当前源码打包。运行 `tests/Test-InlineRules.ps1 -Catalog`、`tests/Test-BattleSupport.ps1`、`tests/Test-Steadfast.ps1`，有候选时给行内测试加 `-Items` 核对包内外词库。
- 修改框架接口后，先构建框架，再重建并回归调用方模组（里恩、瓦伦希娜等）。
- **调查员手牌**　[接待战](../里恩/src/RienGear.cs) 通过 [BusProfile.BindHand](接口手册.md#调查员与伙伴复用牌组) 将 `IsRienInvestigator` 绑定到同一配置的伙伴牌组。固定编号优先，沿用 `Deck.Eligible`。无编号匹配时才查条件，不注册通用零编号，不改角色 ID。多个条件同时命中时保留原菜单并报告冲突。
  - [AttackHand](src/AttackHand.cs) 按战斗和角色引用隔离 `HandState`，只共用牌组定义。[Test-CurrentFlow.ps1](../../tools/Test-CurrentFlow.ps1) 覆盖同队各三张、普通调查员不受影响、同名牌分槽标记、撤销保留和消耗后补牌。框架与里恩配套构建，独立[调查员模型](../里恩调查员模型/AI协作文档.md)不进框架清单。
  - [重放规则](接口手册.md#重复上次行动) 见 [ActionReplay.cs](src/ActionReplay.cs)。[ReplayScope.cs](src/ReplayScope.cs) 由单机和联机分别编译。热更后同时复核五参 OnAction、RunCore、重复按钮 Core 和 PrepareBattleSkill。瓦伦希娜、卢西奥用独立牌组，须配套构建瓦伦希娜接待战。联机另跑 [verify.ps1](../巴士联机补丁/verify.ps1)。
- [坚守](src/Steadfast.cs) 通过 `SetDamage` 减伤，按 `NotifyActualHpDamage` 的实际扣血累计。查 [BusSteadfast] 日志确认授予结果与每档首次减伤，屏障前数值和实际扣血分开核对。复用守护图标，勿在 `InternalConfigure.txt` 重复注册。原生伤害骰由 `StatusDamage` 逐目标处理，自行预掷用 [手动接口](接口手册.md#坚守接入)。运行 `tests/Test-Steadfast.ps1 -Package <框架候选目录>` 核对词库与机制。工坊的 `BusCombat.localization.json` 由 `Build-GameplaySources.ps1` 读取当前源码目录词库。
- **瓦伦希娜联调**　统一构建须重采 `SetDamage` 与 `StrickBackProcess` 的作用范围、`NotifyActualHpDamage` 的 Task 后缀、三参 `TriggeOptionEffect` 前缀。完整及直接接待均测同回合 12+8 后才获得坚守，触发当击不计入新状态。卢西奥仍需单击超过 20。向导遭多段或反击时只在判定前施加一次虚弱。复核 MISS、安瓿、4 份特质表、2 份安瓿表、双语词库、opening/duel 和 `885404.vfx.json`。
- **维导心光**　[共享源码清单](../../tools/shared/GuideShin.ps1)由正式接口检查、维吉尔独立检查与游戏侧构建读取，编译符号为 `BUS_GUIDE_SHIN`。拇指大厅读取已启用的自定义心，维吉尔开发包另带相同数据。两份模组切换可见身体时均复测脚点、披风和前后层，检查开发包不带旧心光帧。
- **演出保护**　[BattleMedia.cs](src/BattleMedia.cs) 按战斗与演出方标识保护里恩屋顶及瓦伦希娜两条接待。[自定义背景](../自定义播放战斗背景和BGM/AI协作文档.md) 拦截媒体请求，保留领域机制。四项须配套检查。离线验证见 [Test-BattleMedia.ps1](tests/Test-BattleMedia.ps1) 和 [接待媒体检查](../boss战%20瓦伦希娜/tools/test_reception_media.ps1)。
- **里恩高清分镜**　[Build-GameplaySources.ps1](../../tools/人解新版加载验证/IL2CPP/Build-GameplaySources.ps1) 调用 [pack_film.py](../里恩/tools/pack_film.py)，从当前演出目录写入已压缩的底片、索引及光效。准备 Python 3.11 和 Pillow。构建只校验、分块，不重复缩放或减色。验收时逐字节核对小底片，超过 8 MiB 的底片按 `Rien.Show.` 的 RIX2 索引逐帧比对 `.part` 与源 RIF2，覆盖两段待机墨焰。旧插件的嵌入资源数量不能作为高清包验收依据。
- 面向外部作者的工坊交付文档包括：`README.md`、`接口手册.md`、`完整版接入指南.md`、`巴士风技能描述.md`、`Agent制作特效.md`（清单在 `IL2CPP/Workshop/New-Workshop.ps1`）。

---

## 四、各模块关键避坑点

- **技能罪孽与染色**　[作者接口](接口手册.md#技能罪孽与显示色)的预设取仓库 `巴士本地wiki/主线战斗9-45*.html` 的技能名条，按 `data-textskill-color` 核对。[SkillSins.cs](src/SkillSins.cs) 在注册副本中补全罪孽和颜色，旧亮色只参与反查。[BusApi.cs](src/BusApi.cs) 按三张表的并集查重、注销，攻击资格只看显式 `Skills` 与 `SkillFramesOnly`。菜单及行动槽共用 [SkillFrame.cs](src/SkillFrame.cs)。改动后运行 [Test-SkillSins.ps1](tests/Test-SkillSins.ps1) 和 [手牌流程测试](../../tools/Test-CurrentFlow.ps1)，后者分段读取登记源码。

- **特质页**　原版行和详情由 [InlineRules.cs](src/InlineRules.cs) 与 [BusTraitHooks.cs](src/BusTraitHooks.cs) 处理。[BetterTraitPage.cs](src/BetterTraitPage.cs) 在页面 Open 返回后仅识别启用的三栏根节点。卡片回收会清空 Trait 并残留旧 TraitId，按当前 Trait 绑定整卡和三态标题。固定后点详情标题可进入巴士或里恩阅读页。第三方改版后用 [Test-TraitPage.ps1](tests/Test-TraitPage.ps1) 核对实际订阅 DLL 和候选，另测排序、搜索、角标、右键和重开切换。无需新前置。

- **技能拼点**　[按战斗启用拼点](接口手册.md#按战斗启用拼点)只在场景明确登记后生效。规则见 [CoinClash.cs](src/CoinClash.cs)，主目标、抢线、锁定和消耗见 [BattleClash.cs](src/BattleClash.cs)。`SetPrimary` 可单独用于普通战斗主副箭头。定向防御追加 `MarkDirectedGuard`，颜色由可视化负责。麻痹用 `ClashPower.Adjusted`，交锋数取 `ClashOutcome.Clashes`。维吉尔、可视化和多行动槽均引用此开发接口，验收时同批编译。近战和演出分别在 ClashDamage、ClashView。改规则先分别运行 [Test-CoinClash.ps1](tests/Test-CoinClash.ps1) 和 [Test-ClashFlow.ps1](tests/Test-ClashFlow.ps1)，再跑全套接口与维吉尔开发候选。手牌隔离测试只取部分源文件，保留 `CopyClash` 的 partial 声明和实现。
- **拼点预览**　`BattleClash.PreviewOpponent` 共用执行时的互指筛选，`CanPreviewClaim` 判断试接资格。整招胜率用 `ClashForecast.WinChance`，与实战共用误差阈值及连续平局上限。修改碎币、麻痹、反红或平局规则时同步核对两套计算。悬停不写目标、不扣资源、不抽随机数。卡片与技能提示由使用方绘制。

- **剧本共用状态**　[接口与迁移步骤](接口手册.md#剧本共用状态与救援)。`src/BattleSupport.cs` 管高温、屏障和护盾，`Ampules.cs` 管受益名单与救援，`SupportHooks.cs` 管时机与清场，`CriticalDamageNumbers.cs` 的 `ReadLimit` 按资格处理 1 HP 下限。只登记新号，角色侧未切换时沿用旧结算。重建后跑 `tests/Test-BattleSupport.ps1 -Items <pack/items>`，核查角色独立与组合、词库、回调归属。维吉尔目前没有独立战斗入口。

- **选目标时的技能图标**　代码 369 在行动未确认时显示通用图，并将玩家排除在确认图标刷新之外。[TargetIcon](src/ActionWarning.cs) 在 ShowTargetSelectMenu 完成后读取自定义技能图，原生只换 LocalSelectingHint，多槽只换对应的编辑槽。保持单机限制，回读时核对角色、行动、技能、界面和原图。复测「纵斩」指向、取消重选、切人、连按确认和第二槽，不改出手顺序。

- **伤害计算与状态机**　`CalculationDamage` 的状态机须同时匹配 `Inspect-Transforms.cs` 和 `Build-CallSites.cs`，并保留双方角色字段校验。在护甲前合并加值，去除已计入的攻击强化时只改列表副本。保持 `StatusDamage.AdjustDamage` 内对 `Combine` 的调用及 `Flat`/`Outgoing` 字段。
- **结算图标与伙伴菜单**：
  - [结算生成与展示](src/SettlementMythicals.cs) 分两步。`SettlementItemTags.TryCollect` 在神话编号进入去重集合之前跳过 [Bus.NoMythicalSettlement](接口手册.md#排除特定装备的神话结算)，不占清单名额、计分或解锁。可视化模组物品 880001 至 880006 使用该标签。禁止按共享的神话编号 0、26 一刀切，也不要事后改写奖励清单。
  - `SettlementMythicals.Visible` 只筛选显示。按队伍快照区分带入投影与实物，带标签装备不能作为同编号实物替补。只有隐藏的普通投影保留原版积分判定。离线跑 [Test-SettlementMythicals.ps1](tests/Test-SettlementMythicals.ps1)，加 `-Visualizer` 指向条目 3801731500 可直接核对候选表。
  - 结算页通过 `ItemResFactory.TryFindQuiet(int)` 加载神话物品图标（不走 `Find/FindAsync`），给 UGC 物品加索引的子模组须同步补该入口，否则出现蓝色占位图。
  - 154 的 `BattleFightContent` 仅在 `Data.BattleSkills.Count == 0` 时调用 `FreshBattleSkill`（详见里恩协作文档）。
- **伙伴神话物品锁定（`PartnerMythicalLock.cs`）**：按格子当前绑定编辑页与实际投影判断；下拉选择会直接改槽数据并绕过 `RoleData.SetMythicalItem`。核查新版时对照 `UICharacterMythicalItemInfoPage.InitGradeElements` 与格子点击/左右箭头事件。
- **幕间优化与共享钩子**：详查 [IL2CPP/Workshop/README.md#幕间与行动回调联调](IL2CPP/Workshop/README.md#幕间与行动回调联调)。旧日志读表总时长包含分帧等待，不能据此估算卡顿。
- **援护与分段连招（`SupportDefense.cs` / `LucioCompatibility.cs`）**：普通单体每招消耗 1 层；多段独立投骰连招在第二段起调用 `BeginSegment`，延迟附效用 `Target` 取实际受击者；旧卢西奥已接招时框架不重复接走。
- **排版与旧模组兼容（`InlineRules.cs` / `RuleWrapping.cs`）**：保留六位颜色原写法，排版时才展开为八位并保留已有链接透明度，图标占位色必须与旧瓦伦希娜明显区分；切换技能/装备复用同一 `Text` 时重点查残留与错位。
  - **悬停框来源兼容**　[BusInlineRules](src/InlineRules.cs) 从 `Text_NameContent` 拆分「对象模组来源显示」的完整尾注，保留颜色、换行和 v1.6.4 可选的 F3 编号行。只更新尾注时复用图标，切换正文或关闭时清图并丢弃过期的加载结果。
  - **离线复测**　在框架目录运行 `pwsh -NoProfile -File tests/Test-InlineRules.ps1 -Catalog` 查源工程。换用 `-Items 'E:/SteamLibrary/steamapps/workshop/content/1477070'` 查订阅及包内词库。游戏不在默认位置时加 `-Game` 指定根目录。[资源检查](tests/check_inline_catalog.py) 需 Python 3.11 和 Pillow，检查表、双语标记、实际图标提供方和 PNG。排版测试模拟 Unity 顶点和载图，无法证明游戏内可见。作者写法见[接口手册](接口手册.md#描述中加入行内图标)。
  - **实机复测**　用「解象」885128（4 段共 23 枚图标，共通加成只列一次）、「纵斩」885302、里恩屋顶「指令【终端】I」886350 和「逐渐完备的教材」885334，依次检查首次显示、滚动、F3 切换和复用。若仍见空位，查实际 `Sprite`、子 `Image`、裁剪和轴心。
  - **行动槽悬停排版**　4.0.2 的 `UITextSymbolWrap` 会在框架排版后为标点插入换行。`MatchesLayout` 以框架的 `_layoutBody` 为准，仅允许增加换行，按实际顶点重定位。勿每帧还原原文，也勿忽略作者写入的段落、数字或标签变化。
- **首领狩猎状态栏**　[ValennaHunt](../boss战%20瓦伦希娜/src/ValennaHunt.cs) 独立管理 885208。各插件 `Awake` 后由 `BusPlugin.Start` 读取旧 `StatusHooks.HudMark`，销毁时断开。[NextRoundBuffs](src/NextRoundBuffs.cs) 只向 HUD 和 `ShowRoleBuffSnapshot` 的显示副本加入当前猎物标记。勿改真实状态表、原始快照或伙伴的 885139。跑 [Test-HudMark.ps1](tests/Test-HudMark.ps1) 核对空栏、换标、处置和退场，传 `-Items` 与 `-CecilPath` 可核对三方候选。
- **沉沦、破裂与飘字（`Sinking.cs` / `Tremor.cs` / `CriticalDamageNumbers.cs`）**：沉沦与破裂均按受击前层数计算（10 层损 3 耗 1，11 层损 4 耗 3），`BusProfile.StatusImpact` 只调影响量不改消耗；中文描述避免行首圆点带空格被单独折行。
- **大演出与场景音画（`BusCinema.cs` / `CinemaPlates.cs` / `CinemaBoard.cs` / `SceneMotion.cs` / `BattleArrangement.cs`）**：
  - 纹章预热 `EmblemWarmup` 须在主线程逐帧 `Step()`，未交接前由持有方 `Dispose()`；纹章从第 0 秒起播，限步持续到纹章结束。
  - `RotateLocal` 按逻辑画布锚点旋转再乘缩放，回归时检查非 900 窗口高度（尤其底边红雾贴合）。
  - 灰度光图透明端须保留白色以防强光灰边；改动 `resource/ui/cinema_motion.js` 或 `tools/edge_fog.cjs` 后须重建框架（构建机需 Node，游戏端不需要）。
  - `WaitForAudio` 与 `AllowAudioTail` 均最多保留 15 秒尾音，同开以 `WaitForAudio` 为准；带 `seek` 的对白使用独立 `AudioSource` 不打断单次音效。
- **战斗待命镜头（`BattleInspection.cs`）**：只改本帧正交输出，离开 `ActionShow` 或点击 UI 控件立即交还原生；回归时覆盖普通关、屋顶与瓦伦希娜技能特写。
- **编辑器与打包约束**：社区版 `tools/作者配置.json` 必须留空；编辑器识别 `Depersonalization-Release.exe` + `il2cpp_data`（不再强求 `Managed`）；角色私有启动器可通过 `VFX_AUTHOR_CONFIG` 指定独立 JSON。打包排除 `temp/`、测试探针与私人路径，最小化后台并发。

---

- **本机拼点试战**　[临时挂载](tests/Install-ClashTrial.ps1)只接受本机维吉尔开发候选，默认核对计划。获得本机订阅修改授权后使用 `-Apply`。脚本单独编译 `BUS_CLASH_TRIAL` 宿主，通过框架的 `Bus/ClashTrial` 加载维吉尔，合并资源表。`UGCManager.GetUGCFolderTimeMap` 读取 `Uploader` 修改时间作为索引键，只调整本机时间戳并保存原值，文件内容不变。其他订阅只读。还原包在 `temp/拼点试战还原-候选编号`。退出游戏后双击其中的 `还原拼点试战.cmd`，若 Steam 已局部更新，按 plan.json 逐项核对哈希并备份。只移出仍匹配试战的独有文件，被覆盖的配置与回调表须从同一批正式包恢复，避免回滚新版宿主。试战期间保留还原包，先还原再做本机热更或工坊维护。开发候选的跨模组补丁也须写入目标模组的 .tsv 并回读令牌，尤其是虫甲所需的 BattleStatus.Grant 和 GrantLayers。禁止上传本机挂载目录。

## 五、版本演进速览

| 阶段 / 版本 | 核心里程碑 |
| --- | --- |
| **4.0.1 代码 154（2026-12-19）** | 适配 149→154 官方热更（7 库入 Catalog、伤害 `d__480`、`TryFindQuiet`）；完成 154 版框架/瓦伦希娜/里恩上传 |
| **4.0.1 代码 149（2026-12-18/19）** | 正式切换官方内置加载器（`mod.json` + `BusCombat.Loader.dll`），七项同启 651 回调 0 错；上线完整版特效编辑器首次图形化引导；新增伙伴固定神话物品锁定 |
| **4.0.1 代码 125–144（2026-12-17/18）** | 完成 IL2CPP + HybridCLR 移植、共享回调/转换体系、`InterludeWork` 幕间分帧优化、`StoryBank` FSB5 解码与 27439983 单机对照验证 |
| **0.3.0–0.3.2（2026-12-16/17）** | 抽出完整通用演出套件（`BusCinema`、`CinemaPlates`、`CinemaBoard`、`CinemaTrack`、`SceneMotion`、`SceneLyrics`、`BattleScore`、`BattleArrangement`）、开场纹章预热、战斗待命镜头与 `StatusImpact` 减免回调 |
| **0.2.0–0.2.1** | 补齐 27 种状态（破裂/拼点威力/虚弱/忍耐/破绽/充能/援护防御）、通用援护与分段连招、下回合队列、职业标签、特质双栏页、普通攻击伤害统一加算与进阶规则（预知/追击/教本） |
| **0.1.0–0.1.5** | 建立框架基础：10→19 种状态、警告等级与自定义技能框/特质徽标、手牌与同档变体、`CombatMotion` 位移播放器（含 `Actor`）、行内图标排版与状态飘字 |
