<a id="401-工坊接入与打包维护"></a>

# 工坊接入与打包维护

源码适配 **《人格解体》4.0.2 · 资源 643 / 代码 660（Windows 单机，官方内置加载器）**。线上版本以工坊发布记录为准。发布仅使用七项正式候选及独立模型包，维吉尔开发候选只供本机验证。独立调查员 SD 模型和联机补丁使用各自入口，不加入七项框架清单。重建流程见[框架适配清单](../../AI协作文档.md#1-官方-401-代码热更适配)。

---

## 一、玩家安装与订阅关系

1. **官方内置加载器**：4.0.2 由游戏内置加载器读取各工坊条目，订阅并在游戏内启用后**重启游戏**即可，无需外置 BepInEx 或旧前置（旧 `DepModLoader` `3857858378` 已下线，请勿混装残留 `winhttp.dll` 或旧测试包）。
2. **订阅搭配**：
   - 先启用 [巴士战斗框架 3854908953](https://steamcommunity.com/sharedfiles/filedetails/?id=3854908953)，再按需启用其他功能与角色模组。
   - **里恩**可单独搭配框架使用，完整拆火功能另需多行动槽；战前原声按需读取同一 Steam 库中已安装的《边狱巴士》（S950B），未找到音库时仍保留对白。
   - **瓦伦希娜**需要自定义心、自定义播放战斗背景和 BGM；仅使用伙伴时多行动槽可选，完整接待与直接接待均需多行动槽 `3813306323`；可视化攻击目标可选。
   - 普通游玩不需要特效编辑器或解包工具；作者读取原版打包帧时请自备解包工具。

---

<a id="二401-运行原理与版本校验"></a>

## 二、运行原理与版本校验

依据优先级：当前 `Player.log` → 当前生效的官方热更程序集 → `ProjectX.Modding.RuntimeModLoader` 行为 → 本仓库源码与实测记录。

1. **统一入口（[Bootstrap.cs](Bootstrap.cs)）**：
   - 每个工坊条目根目录都有 `mod.json`，指向 `Bus/` 下唯一的入口 DLL（`BusNativeEntry : IProjectXMod`）。
   - 框架条目使用 `Bus/BusCombat.Loader.dll`；其余子模组条目只带轻量标记入口 `Bus/BusEnable.<Id>.dll`（空实现，仅声明自身已启用）。
   - 框架在 `RuntimeModLoader.OnModsLoaded` 收齐所有已加载条目后，通过 `LoadedMods` 的 `SourcePath` 定位真实安装目录，避免依赖工坊加载顺序或程序集 `Location`。
2. **宿主启动与强哈希校验（[WorkshopPlugins.cs](WorkshopPlugins.cs)）**：
   - `BusCombat.Loader.dll` 校验 `Bus/BusCombat.GameEvents.dll.bytes` 哈希无误后加载 `BusGameHost.Start()`，退出时经 `OnUnload` 清理。
   - 宿主读取打包时生成的 `Catalog` 清单，依次核对：
     - 引擎 `GameAssembly.dll` 哈希；
     - 本次实际加载的全部游戏程序集哈希。4.0.2 初始编号 0/0 有效，使用安装目录 `StreamingAssets/HotfixBaseline/pc` 的五库。代码编号为正时改用 `HotfixUpdate/code/pc`。代码 660 包含七库，须连同 `Mono.Cecil` 和 `Project.ModPatcher.Runtime` 一起校验。
     - 规则文件（`rules.bytes`、`applied.tsv`、`bind.tsv`、`transformed.tsv`、`transforms.tsv`）；
     - 各已启用子模组的 `<Id>.dll.bytes`、调用点表 `<Id>.tsv` 与 `<Id>.assets` 长度。
   - **重要**：即使没有新增回调，只要任意子模组 DLL 有改动，`Catalog` 中的模块哈希也会变，必须用 `-PublishedOnly` 统一重建框架与涉及条目，绝不可绕过哈希检查。
3. **共享回调与解释体绑定（[Build-Rules.cs](Build-Rules.cs) / [BattleRules.cs](BattleRules.cs)）**：
   - 构建期复用单机版的目标核对、调用点与 IL 转换器；当多个模组修改同一游戏方法时，按实际订阅组合位掩码生成独立实现。
   - 运行期仅在核对通过的 Windows x64 引擎上工作，依赖 [Unity 6000.0 HybridCLR 解释方法布局](https://github.com/focus-creative-games/il2cpp_plus/blob/6000.0.x-main/libil2cpp/il2cpp-class-internals.h) 与 [PreJitMethod](https://www.hybridclr.cn/docs/reference/runtime-api)。启动时先对框架自身的两个方法做可逆自检，确认无误才绑定目标解释体；`OnUnload` 时撤销仍归框架持有的绑定。不要与另一套替换同一批方法的插件混装。
4. **原生对白解码（[StoryBank.cs](StoryBank.cs)）**：
   - 按需读取本机单声道 FSB5 对白（参考 [FSB5 结构](https://github.com/vgmstream/vgmstream/blob/master/src/meta/fsb5.c) 与 [FADPCM 帧结构](https://github.com/vgmstream/vgmstream/blob/master/src/coding/fadpcm_decoder.c)），严禁分发原声音库、第三方解码器或玩家配置。

---

## 本地热更检查

`-Watch` 同时监测 Steam 安装基线和本地热更目录。构建、检查与独立模型和联机补丁的默认验证命令共用 [Resolve-GameCode.ps1](../Resolve-GameCode.ps1) 选取当前代码。Steam 升级后若旧热更目录已清空，应先核对游戏版本及 `codeAssetBuildId`。

在仓库根目录使用 PowerShell 7.2 以上版本。每行命令独立使用，默认只检查。安装需要 Steam 在线、本机七项均已订阅和启用，游戏已退出。本机若挂有维吉尔拼点试战，先依照[试战还原说明](../../AI协作文档.md#四各模块关键避坑点)恢复正式七项。

```powershell
$check='./mods/巴士战斗框架/IL2CPP/Workshop/Invoke-HotfixCheck.ps1'
pwsh -NoProfile -File $check
pwsh -NoProfile -File $check -Watch
pwsh -NoProfile -File $check -Build
pwsh -NoProfile -File $check -InstallAndTest
pwsh -NoProfile -File $check -Candidate '<已检查的 pack/items 目录>' -InstallAndTest
```

- `-Watch` 等待本机官方更新写入稳定、游戏退出后检查一次。可与构建或验收开关合用。官方更新仍由游戏完成，不轮询官方服务器，不常驻或代点下载。
- 检查引擎、全部生效程序集、资源与代码编号、清单摘要。结果在框架 `temp/热更监测/`。保留 `verified.json`、`observed.json` 和 `previous.json`，后续按程序集、绑定和转换表校验值复用接口签名。重新订阅后若回到上一版，会自动对照旧快照。首次检测已经更新且没有快照时，可用 `-Before` 指向含旧 `hotfix_state.json` 和旧 `pc/` 的目录，必须与已安装 Catalog 一致。
- `check.json` 区分引擎、代码、仅编号、资源变化及相同版本。`methods.tsv` 比较重载、静态性和异步外层方法，列出编号迁移、状态机更名和缺失。`Migrated` 只标记已按当前官方代码库哈希核实的完整签名迁移。其余接口缺失或有歧义时仍需人工复核。签名相同仍可能有行为变化，未知代码版本仍需更新转换器及验证规则。伤害结算要同时核对 `Inspect-Transforms.cs` 的异步目标和 `Build-CallSites.cs` 的值类型限制，战斗阶段入口按 `ServerEnterPhase(EFightPhase)` 的异步标记定位。
- `-Build` 强制运行原有 `Build-Workshop.ps1 -PublishedOnly`，沿用下方引用参数。`-InstallAndTest` 在代码不匹配时自动构建，匹配时直接复验本机运行件。可显式指定候选或加 `-Build`。只对当前七项回调不减少的热更使用，刻意变更回调需另行审查。
- 验收会备份差异、只复制七个已订阅目录内同名的 `Bus/` 运行文件。保留本地配置、外置资源与上传信息。自定义心的 `Bus/ShinNative.bytes` 只核对哈希，缺失或不匹配时先同步自定义心，热更脚本不会覆盖素材。`Test-MenuReady` 等待框架启动、总加载时间和标题采样同时出现。空日志或仅有 BootGuard 大厅就绪时继续等。随后核对版本、七项来源、回调错误与待处理数、实际调用及正常退出。通过后保留本机运行件。失败且进程已退出时还原本次替换，若游戏仍运行或文件另有改动，先按 `changes.json` 和 `backup/` 核对。不会上传、读入冒险或创建联机房间。
- 主菜单日志不能证明战斗或多人同步正常。独立联机补丁另跑 `mods/巴士联机补丁/verify.ps1`。监测脚本自身的离线回归见 [Test-HotfixCheck.ps1](../../tests/Test-HotfixCheck.ps1)。

## 打包

在仓库根目录启动独立的 PowerShell 7 进程执行构建与校验（仅生成候选包到 `mods/巴士战斗框架/temp/`，不安装、不触碰线上工坊）：

```powershell
pwsh -NoProfile -File './mods/巴士战斗框架/IL2CPP/Workshop/Build-Workshop.ps1' -Overlay $overlay -PublishedOnly
pwsh -NoProfile -File './mods/巴士战斗框架/IL2CPP/Workshop/Test-Workshop.ps1' -Items './工坊待上传/<本次目录>' -Staging -PublishedOnly
```

- `-Overlay` 指向包含 `BepInEx/core/Mono.Cecil.dll` 的引用目录。热更脚本默认复用 `temp/热更监测/references`（本机 0.11.4），缺失时取仓库外置 AssetStudio 引用。切换 Cecil 小版本可能改变重写后的 DLL 哈希，更新时保持同一套引用并比较实际运行件。
- `-LegacyCore`：旧接口检查用的 BepInEx 5 `core` 目录（含 Mono.Cecil 0.10，默认读取本机 `2925170762/BepInEx/core`）。
- 自定义心 `3801085814` 提供单机和联机共用的 `Bus/ShinNative.bytes`。构建前按[心光封装说明](../../../自定义心/AI协作文档.md#原版心光)准备数据。透明挂点随工程保留，旧帧、网页及采集目录不打入条目。
- 拇指大厅向导通过加载器定位自定义心。独立维吉尔从自己 `Bus/` 读取同一份数据，开发候选和拼点试战均可单独加载。两边源码中的 `resource/vfx/vergilius/glow/xin_glow_*.png` 留给分镜工具，构建时跳过。
- `-ReuseBuild`：同版本源码已有通过的接口检查记录时可复用构建。
- `-PublishedOnly`：仍校验全部 8 项共用转换输入，但最终只生成 7 个已发布条目，不生成未发布的跑团伙伴目录和宿主清单。
- 脚本会在工作目录写入 `pc.txt` 指向本次试编目录，验收完成后按任务清理临时目录。

### 维吉尔本地开发候选

在仓库根目录运行以下命令。仅框架负责人构建，沿用上文的构建引用。

```powershell
pwsh -NoProfile -File './mods/巴士战斗框架/IL2CPP/Workshop/Build-Workshop.ps1' -Overlay $overlay -WithVergil945
```

- 只生成 `temp/维吉尔开发候选-*/pack/items`。候选包含原七项的本地副本和 `ttrpg.vergil945`，不带跑团伙伴。维吉尔没有工坊 ID 和 Uploader。禁止用于七项热更安装或发布，`-PublishedOnly` 与此开关互斥。
- 最小组合为同批的 `3854908953` 和 `ttrpg.vergil945`。助战双槽另启用 `3813306323`。维吉尔不依赖瓦伦希娜，二者同启时瓦伦希娜沿用自己的前置。禁用维吉尔时，宿主跳过它的入口及补丁注册。
- `Build-GameplaySources.ps1` 直接编入维吉尔的 `src/*.cs` 和 `tools/CurrentGame.cs`，使用本批 BusCombat 与 GameEvents。先编译再采集。查 `game/Vergil945.hooks.json`、`check/refs.csv` 和最终的 `Bus/applied.tsv`。跨模组声明由 `Build-CallSites.cs` 按完整签名在游戏侧模块重新定位。用最终的 `Bus/BusCombat.tsv` 验证 `StatusDice.Bonus`、`BattleStatus.Grant` 和 `GrantLayers`，不能照搬检查库编号。正式七项不带维吉尔专用回调。
- 新增外置音效目录时同步更新 `New-Workshop.ps1` 和 `Test-Vergil945.ps1`。目前包含维吉里乌斯、生死局/维吉里乌斯和蜚蠊皇帝三组，逐项验证场景引用。
- 修改维吉尔代码后连同开发宿主重建。构建自动执行 [Test-Vergil945.ps1](../../tests/Test-Vergil945.ps1)，可在独立 pwsh 中用 `-Candidate` 指向含 api、rules 和 pack 的候选根目录复验。数值与演出另按[维吉尔协作说明](../../../维吉尔/AI协作文档.md)验收。

### 工坊说明维护

七个战斗与功能条目的简中、英文简介首行保留[巴士底层模组联机补丁](https://steamcommunity.com/sharedfiles/filedetails/?id=3861862701)的可点击提示，提醒房主与队友一起启用。独立 SD 模型可单用，不加这条提示。框架在热更声明前保留分组目录，收录联机补丁、四个功能模组、两项接待战和三个调查员模型。新增条目时同步复核目录和补丁页适用范围。

所有《人格解体》工坊条目的简中和英文简介都在**正文末尾**保留一份热更与反馈说明，放在原有介绍、链接和版权声明之后。保留大标题和加粗重点。更新时替换旧版提醒，合并同义段落，避免在顶部或正文重复。英文页使用对应译文。请保留各模组原有的反馈渠道和专属说明。

共用巴士战斗框架的条目采用以下文案。里恩和瓦伦希娜的 SD 小人均需说明可独立使用。建卡和模型加载问题在对应模型页反馈，父辈身份、装备或战斗联动问题在各自接待战页反馈。其他独立模组也应按实际依赖调整开头。

```text
[h1]⚠ 官方热更可能导致模组失效，请反馈后耐心等待修复[/h1]
为了方便统一管理、维护和后续功能拓展，我的多个模组共用巴士战斗框架，由框架统一接入并调用相关战斗功能。

这也意味着，官方每次热更都有可能导致多个模组同时失效。大多数情况下，只需要我将底层框架与新版游戏同步并重新打包即可恢复。如果官方修改了我所使用的游戏逻辑，则需要额外的时间进行排查和适配。

[b]我无法保证官方不会修改我使用的逻辑，也无法保证每次官方更新后都能第一时间完成适配。[/b]

[h1]关于问题反馈[/h1]
作者白天还要上班，平时只能利用晚上的空闲时间制作和维护模组。经常关注更新记录的朋友应该也知道，我的大部分更新都是晚上十点以后才发布的。

发现问题后，在对应模组下反馈一次即可。如果已经有人反馈了相同的问题，耐心等待修复就好。

[b]同一个底层问题，没有必要挨个模组评论、催促。这样做并不会让我提前下班，也不会让修复速度变快，只会徒增困扰。[/b]

模组制作是个人爱好，维护也需要时间和精力。希望大家能够相互理解，感谢支持。
```

发布前分别读取简中、英文快照。只变更文件时仅提交内容。变更本地化说明时，对每种语言同时设置 `SetItemUpdateLanguage`、原文标题 `SetItemTitle` 和完整的 `SetItemDescription`。只设置描述可能清空该语言标题。提交后回读双语标题、正文、封面、标签、可见性与依赖数量，内容更新另核 Steam 下载清单和文件哈希。

### 当前工坊条目与依赖总表

| 条目 | 内部模块 ID | 工坊编号 | 所需项目 |
| --- | --- | --- | --- |
| 巴士战斗框架 | `BusCombat` | `3854908953` | 无额外工坊前置 |
| 多行动槽 | `DuoActionSlot` | `3813306323` | 巴士框架 |
| 可视化攻击目标 | `AttackTargetVisualizer` | `3801731500` | 巴士框架 |
| 自定义心 | `XinEditor` | `3801085814` | 巴士框架 |
| 自定义播放战斗背景和 BGM | `CustomBattleBg` | `3810876729` | 巴士框架 |
| 里恩 | `RienPartner` | `3856165907` | 巴士框架；完整拆火另需多行动槽 |
| 里恩调查员 SD 小人 | `RienInvestigator` | `3860441371` | 单装无前置。食指父辈身份另需里恩接待战及框架，详见[建卡条件](../../../里恩调查员模型/AI协作文档.md) |
| 瓦伦希娜 | `ValennaBattle` | `3845388588` | 巴士框架、自定义心、背景和 BGM；完整/直接接待均另需多行动槽 |
| 瓦伦希娜调查员 SD 小人 | `ValennaInvestigator` | `3861135846` | 单装无前置。拇指父辈身份另需瓦伦希娜接待战、巴士框架、自定义心、背景和 BGM，详见[建卡条件](../../../瓦伦希娜调查员sd小人/AI协作文档.md) |
| 卢西奥调查员 SD 小人 | `LucioInvestigator` | `3861757738` | 单装无前置。拇指子辈身份另需拇指接待战、巴士框架、自定义心、背景和 BGM，详见[建卡条件](../../../卢西奥调查员sd小人/AI协作文档.md) |
| [巴士底层模组联机补丁](https://steamcommunity.com/sharedfiles/filedetails/?id=3861862701) | `BusCoop` | `3861862701` | 独立可选。全队启用同版本补丁和所选模组及其前置，完整接待战和剧情仍为单机。见[联机补丁手册](../../../巴士联机补丁/AI协作文档.md) |
| 跑团伙伴 | `TableCompanions` | 未发布（`0`） | `-PublishedOnly` 排除；占位 `0` 严禁上传到第三方 `2919360679` |

### 发布红线

- 只提交 `pack/items/<条目号>` 内容，严禁上传游戏程序集、测试模块、旧 `plugins/`、`DepMods/`、`.rienpath`、`manifest.MPT`、个人设置、工坊简介 txt 或项目根目录。
- 只改外置资源时同步检查同名 `.assets` 是否嵌入了旧副本；瓦伦希娜打包由 [Sync-StoryResources.ps1](Sync-StoryResources.ps1) 补齐资源索引。
- 工坊双语标题与说明须在同一语言内成对提交，勿用源目录旧 `Uploader` 覆盖线上文案，提交后回读字节数、标题、说明、封面、标签与可见性。
- 线上回读通过后，按[发布后清理规则](../../../../docs/AI协作文档.md#工坊发布包留存)整理被替代的旧包，保留对应发布记录。

---

## 幕间与行动回调联调

排查性能与战斗流程时，先看本次 `Player.log` 的 `[BusWorkshop]`、`[BusInterlude]`、`[BusFlow]`、`[BusHand]`，并运行 `tests/Test-Interlude.ps1`、`tests/Test-SharedHooks.ps1` 做离线回归（离线测试不能替代进游戏实测）。

### 1. 幕间加载优化（[InterludeWork.cs](../Gameplay/InterludeWork.cs)）

- 原版 `FactoryConfigLoader.CheckFolderCanMatch` 对 `TextModule` 不按目录匹配，会把大量其他表混入 `AllInterlude` 扫描，导致首次打开幕间极慢（代码 144 实测优化前 `Open` 58.4 秒，其中 `LoadAllInterludeData` 占 56.5 秒）。
- `InterludeWork` 在标题/大厅稳定 1 秒后分帧筛选（每帧至多 96 项，目标 1 ms），只切换 `AllInterlude` 内存清单，剔除工坊标准工程中已确认非故事表的目录/房间/ModuleForm 与根目录说明文档；未知目录、旧式散装、度假与重名配置仍交还原版。
- 玩家提前点开幕间时立即收束剩余筛选并衔接原版读取。旧日志读表总时长含分帧等待，不能直接当作实际卡顿耗时，复测看 `[BusInterlude]` 的候选数、命中与分段耗时。

### 2. 入本、行动回调与共享手牌

- `[BusFlow]` 监控角色入本内外层与 `ActionStart`（三参/五参重载）。原版 `RunAfterTargetResolution` 经过三参入口，掷骰与效果结算有直达五参的分支，仅看到五参调用栈不代表漏钩。
- 共享 [AttackHand](../../src/AttackHand.cs) 优先按技能实例引用识别，重建时只接受本幕实际选牌绑定的行动槽及相同角色/来源/编号；用 `[BusHand]` 回归撤选、同名多张、内外层重复命中与下幕补牌（瓦伦希娜的 `PartnerAttackHand` 另行验收）。
- [Test-SharedHooks.ps1](../../tests/Test-SharedHooks.ps1) 覆盖多模组共享回调的正常等待、前缀拦截、异步异常与任务取消：`Finalizer` 在同步返回时还原上下文，异步收尾须把先前任务串入新返回值。

### 3. 角色与跨模组重点回归项

- **代码 154 专项**：`CoreHelper+<CalculationDamage>d__480`（149 及以前为 `d__479`/`d__478`）伤害状态机、`ItemResFactory.TryFindQuiet(int)` 结算页神话物品图标回退、里恩伙伴菜单（`BattleFightContent` 仅在 `Data.BattleSkills.Count == 0` 时调用 `FreshBattleSkill`）。
- **瓦伦希娜 & 维吉里乌斯**：核对 `RoleData.GetDiceBorderAddValue`（猩红视线/预知眼/里恩共存）、七参 `BuffData.AddBuff` Postfix 的 `ref Task` 传递、特殊技能页转换（向导 `ChooseSkills` + 原版 `AddRange` + 里恩 `Fill`）、点击维吉里乌斯小人与头顶 HUD 均能打开 5 招详情、600 屏障跳数、卢西奥退场后的语音循环与互斥、完整接待与直接接待装备隔离。
- **自定义心 / 领域**：普通状态目录仅在编辑窗打开时共享按需进度，由仓库 `tools/shared/BuffPreview.cs` 增量渲染；回归旧值回显、搜索、切人、不保存关闭与重开。

---

## 历史基线对照（仅作考古参考）

| 日期 | 游戏基线 | 关键变化与验证状态 |
| --- | --- | --- |
| **2026-12-20（已发布）** | 4.0.1 资源 156 / 代码 154 | 七库校验，伤害状态机 `d__480`，结算图标使用 `TryFindQuiet`。按队伍快照隐藏带入投影。神话编号去重前排除带 `Bus.NoMythicalSettlement` 的装备，同编号正常战利品保留。工坊版共 291 个目标、24 处转换、15 个方法体、27 个回调。 |
| 2026-12-18 / 12-19 | 4.0.1 资源 137 / 代码 149 | 切换至官方内置加载器 `mod.json` + `BusCombat.Loader.dll`；隔离副本验证 7 项启动/卸载（651 回调、286 方法、0 错）；12-19 配套刷新瓦伦希娜与编辑器首次引导 |
| 2026-12-18 | 4.0.1 资源 137 / 代码 144 | 官方引入 `ProjectX.Modding.ModHooks`，277 个直接目标中 264 个方法号变更；旧前置 `3857858378` 下线，正式切换到官方内置加载器；定位并实现 `InterludeWork` 幕间分帧优化 |
| 2026-12-18 | 4.0.1 资源 111→137 / 代码 125 | 早期使用 `DepModLoader 2.0` 外置前置完成 8 项首轮联调（666 回调、0 错）及瓦伦希娜资源补登（637 条，SHA-256 `DA871CBD...`），实机验证完整接待 BGM 切换；隔离路径需控制全路径 `< 260` 字符以免原版 MDJX 漏读本地化表 |
