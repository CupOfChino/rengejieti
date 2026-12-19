# 巴士战斗框架 · AI 协作与维护手册

**[最高优先级 · 框架修改归属](../../AGENTS.md)**　只有负责框架的对话可以修改框架。其他模组如需改动框架，请整理需求、受影响模组、复现方法和预期结果后转交框架负责人（见仓库根 `AGENTS.local.md`）。用户明确授权当前对话修改框架时，按用户授权范围执行。

---

## 一、当前唯一生效基线

- **游戏版本**：《人格解体》Windows 单机 **4.0.1 · 本机资源 156 / 代码 154**。资源和代码可独立更新，以 `HotfixUpdate/hotfix_state.json` 的 `buildId` 和 `codeAssetBuildId` 为准。
- **加载机制**：游戏官方内置加载器 `ProjectX.Modding.RuntimeModLoader` 读取各条目根目录 `mod.json`（`IProjectXMod`）。
  - 框架（`3854908953`）入口：`Bus/BusCombat.Loader.dll` → 校验并加载 `Bus/BusCombat.GameEvents.dll.bytes`（`BusGameHost`）。
  - 其余已发布子模组入口：`Bus/BusEnable.<Id>.dll`（空标记），由框架在 `OnModsLoaded` 收齐后按 `LoadedMods.SourcePath` 定位并统一校验、加载。
  - **排错日志**：查本次 `Player.log` 的 `[BusWorkshop]`、`[BusInterlude]`、`[BusFlow]`、`[BusHand]`；旧 `DepMods` / `BusPlayer.log` 仅作历史对照。
- **程序集与规则规模（代码 154）**：
  - 校验引擎 `GameAssembly.dll` + **7 个官方热更库**（原 5 库 + 代码 154 新增 `Project.ModPatcher.Runtime` 与 `Mono.Cecil`）。
  - 当前工坊版有 289 个目标，23 处 IL 转换涉及 14 个方法体和 25 个回调，包含结算页带入投影过滤。七项构建统一使用 `-PublishedOnly`（跑团伙伴不发布，严禁碰第三方 `2919360679`）。
- **业务层版本**：`src/BusApi.cs` 标注 `0.3.2`，支持 27 个独立状态（`97264001–97264027`、`bus97264_`、`bus97264.`）。

---

## 二、目录与架构地图（去哪找什么）

| 路径 | 职责与定位 |
| --- | --- |
| `src/` | **唯一业务源码**（40+ 文件，条件编译 `DEP_CURRENT` / `BUS_GAMEPLAY` / `BUS_GAME_EVENTS`）。注册/手牌看 `BusApi.cs`、`AttackHand.cs`、`AuthorRules.cs`；状态看 `BattleStatus.cs`、`StatusSet.cs`、`Tremor.cs`、`Sinking.cs`、`Poise.cs`、`StatusLifecycle.cs`、`StatusDamage.cs`、`StatusDice.cs`；UI/镜头看 `ActionWarning.cs`、`SkillFrame.cs`、`InlineRules.cs`、`RuleWrapping.cs`、`BusTrait*.cs`、`BattleInspection.cs`、`PartnerMythicalLock.cs`；演出看 `CombatMotion.cs`、`BusCinema.cs`、`CinemaBoard.cs`、`CinemaPlates.cs`、`CinemaTrack.cs`、`SceneMotion.cs`、`SceneLyrics.cs`、`BattleScore.cs`、`BattleArrangement.cs` |
| `IL2CPP/Gameplay/` | **4.0.1 共用底层底座**：`HookRegistry.cs`、`Build-CallSites.cs`、`LocalTransforms.cs`、`InterludeWork.cs`、`LegacyHost.cs` 等 |
| `IL2CPP/Workshop/` | **4.0.1 工坊正式入口与打包链路**：`Bootstrap.cs`、`WorkshopPlugins.cs`、`BattleRules.cs`、`Build-Rules.cs`、`Build-Workshop.ps1`、`New-Workshop.ps1`、`Test-Workshop.ps1`、`StoryBank.cs`。详细命令与七项表见 [IL2CPP/Workshop/README.md](IL2CPP/Workshop/README.md) |
| `IL2CPP/`（根目录与 `compat/`） | `GameEvents.cs` / `BattleContacts.cs` / `Build-GameEvents.ps1` 为现行共用桥接；其余 `New-BusRuntime.ps1` / `BusContracts.cs` / `ModuleHost.cs` 为**旧 BepInEx 6 单机对照环境**（见 [IL2CPP/README.md](IL2CPP/README.md)） |
| `Project_Depersonal/` 与 `resource/` | 27 种状态配置表（`Config/Game/Buff/97264001–97264027.txt`）、`InternalConfigure.txt`、双语文案 `resource/status/localization.json`、纹章图与 `resource/ui/cinema_motion.js` |
| `tools/` | 离线/完整版特效编辑器副本（由仓库根 `tools/vfx-editor` 同步）、纹章/歌词/雾带/碎镜生成脚本、旧版 Mono 编译脚本 `build.ps1` |
| `tests/` | 离线回归测试：`Test-Interlude.ps1`、`Test-SharedHooks.ps1`、`Test-EditorSetup.mjs`、`RuleChecks.cs`、`BusMechanics.cs`、`BusTest.cs`（探针严禁进发布包） |
| `examples/` | 面向作者的可编译示例（`ExamplePartner.cs`、`SupportExample.cs`、`AdvancedRules.cs`、`CinemaExample.cs`、`cross.vfx.json`） |

---

## 三、高频维护流程速查

### 1. 官方 4.0.1 代码热更适配

1. 先核对 `GameAssembly.dll` 与当前生效热更程序集哈希（`Resolve-GameCode.ps1`）。本机若无法自动定位 Unity 引用，在仓库根目录执行 `$env:DEP_UNITY_API=(Resolve-Path -LiteralPath 'tools-external/Depersonalization/UnityApi').Path`。
2. 检查仓库 `tools/人解新版加载验证/IL2CPP/Inspect-Transforms.cs` 与 `IL2CPP/Gameplay/Build-CallSites.cs`：
   - 确认 7 个热更库白名单（`New-Workshop.ps1` 的 `runtime.txt` 校验）；
   - 核对 `Reader.Checks` 的全部转换目标。保留 #78 历史日志的 22 项，新版另核对 `RenderDetailedInformation(bool)` 的异步状态机与神话清单、计数初值两个入口。
3. IL2CPP 登记统一用声明类型的 `Module`，避免 `Assembly.ManifestModule`。
4. 全量跑仓库 `tools/Test-CurrentSuite.ps1`（8 项 0 错误、IL/反射、行为检查），再跑 `IL2CPP/Workshop/Build-Workshop.ps1 -Overlay $overlay -PublishedOnly` 与 `Test-Workshop.ps1`；同时跑 `tests/Test-Interlude.ps1`、`tests/Test-SharedHooks.ps1`。
5. 注意：**任何子模组 DLL 改动都会改变 [WorkshopPlugins.cs](IL2CPP/Workshop/WorkshopPlugins.cs) / `Catalog` 中的哈希**，必须用 `-PublishedOnly` 统一重建并核对新旧组合，不可跳过校验。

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
- 修改框架接口后，先构建框架，再重建并回归调用方模组（里恩、瓦伦希娜等）。
- 面向外部作者的工坊交付文档包括：`README.md`、`接口手册.md`、`完整版接入指南.md`、`巴士风技能描述.md`、`Agent制作特效.md`（清单在 `IL2CPP/Workshop/New-Workshop.ps1`）。

---

## 四、各模块关键避坑点

- **伤害计算与 4.0.1 状态机**：新版 `CalculationDamage` 为异步状态机（154 为 `d__480`），在护甲前合并加值，去除已计入的攻击强化时只改列表副本。保持 `StatusDamage.AdjustDamage` 内对 `Combine` 的调用及 `Flat`/`Outgoing` 字段。
- **4.0.1 结算图标与伙伴菜单**：
  - [SettlementMythicals.cs](src/SettlementMythicals.cs) 仅筛选结算页的局部展示清单。按 `TeamItems` 的 `IsMythicalProjection()` 排除带入投影，同一 `MythicalId` 有本局实物时保留实物。大厅所有权只用于补回隐藏项的原版积分计数。禁止改写结局和奖励共用的 `ModuleClearData.MythicalItemList`。离线回归见 [Test-SettlementMythicals.ps1](tests/Test-SettlementMythicals.ps1)。
  - 结算页通过 `ItemResFactory.TryFindQuiet(int)` 加载神话物品图标（不走 `Find/FindAsync`），给 UGC 物品加索引的子模组须同步补该入口，否则出现蓝色占位图。
  - 154 的 `BattleFightContent` 仅在 `Data.BattleSkills.Count == 0` 时调用 `FreshBattleSkill`（详见里恩协作文档）。
- **伙伴神话物品锁定（`PartnerMythicalLock.cs`）**：按格子当前绑定编辑页与实际投影判断；下拉选择会直接改槽数据并绕过 `RoleData.SetMythicalItem`。核查新版时对照 `UICharacterMythicalItemInfoPage.InitGradeElements` 与格子点击/左右箭头事件。
- **幕间优化与共享钩子**：详查 [IL2CPP/Workshop/README.md#幕间与行动回调联调](IL2CPP/Workshop/README.md#幕间与行动回调联调)。旧日志读表总时长包含分帧等待，不能据此估算卡顿。
- **援护与分段连招（`SupportDefense.cs` / `LucioCompatibility.cs`）**：普通单体每招消耗 1 层；多段独立投骰连招在第二段起调用 `BeginSegment`，延迟附效用 `Target` 取实际受击者；旧卢西奥已接招时框架不重复接走。
- **排版与旧模组兼容（`InlineRules.cs` / `RuleWrapping.cs`）**：保留六位颜色原写法，排版时才展开为八位并保留已有链接透明度，图标占位色必须与旧瓦伦希娜明显区分；切换技能/装备复用同一 `Text` 时重点查残留与错位。
- **沉沦、破裂与飘字（`Sinking.cs` / `Tremor.cs` / `CriticalDamageNumbers.cs`）**：沉沦与破裂均按受击前层数计算（10 层损 3 耗 1，11 层损 4 耗 3），`BusProfile.StatusImpact` 只调影响量不改消耗；中文描述避免行首圆点带空格被单独折行。
- **大演出与场景音画（`BusCinema.cs` / `CinemaPlates.cs` / `CinemaBoard.cs` / `SceneMotion.cs` / `BattleArrangement.cs`）**：
  - 纹章预热 `EmblemWarmup` 须在主线程逐帧 `Step()`，未交接前由持有方 `Dispose()`；纹章从第 0 秒起播，限步持续到纹章结束。
  - `RotateLocal` 按逻辑画布锚点旋转再乘缩放，回归时检查非 900 窗口高度（尤其底边红雾贴合）。
  - 灰度光图透明端须保留白色以防强光灰边；改动 `resource/ui/cinema_motion.js` 或 `tools/edge_fog.cjs` 后须重建框架（构建机需 Node，游戏端不需要）。
  - `WaitForAudio` 与 `AllowAudioTail` 均最多保留 15 秒尾音，同开以 `WaitForAudio` 为准；带 `seek` 的对白使用独立 `AudioSource` 不打断单次音效。
- **战斗待命镜头（`BattleInspection.cs`）**：只改本帧正交输出，离开 `ActionShow` 或点击 UI 控件立即交还原生；回归时覆盖普通关、屋顶与瓦伦希娜技能特写。
- **编辑器与打包约束**：社区版 `tools/作者配置.json` 必须留空；4.0.1 识别 `Depersonalization-Release.exe` + `il2cpp_data`（不再强求 `Managed`）；角色私有启动器可通过 `VFX_AUTHOR_CONFIG` 指定独立 JSON。打包排除 `temp/`、测试探针与私人路径，最小化后台并发。

---

## 五、版本演进速览

| 阶段 / 版本 | 核心里程碑 |
| --- | --- |
| **4.0.1 代码 154（2026-12-19）** | 适配 149→154 官方热更（7 库入 Catalog、伤害 `d__480`、`TryFindQuiet`）；完成 154 版框架/瓦伦希娜/里恩上传 |
| **4.0.1 代码 149（2026-12-18/19）** | 正式切换官方内置加载器（`mod.json` + `BusCombat.Loader.dll`），七项同启 651 回调 0 错；上线完整版特效编辑器首次图形化引导；新增伙伴固定神话物品锁定 |
| **4.0.1 代码 125–144（2026-12-17/18）** | 完成 IL2CPP + HybridCLR 移植、共享回调/转换体系、`InterludeWork` 幕间分帧优化、`StoryBank` FSB5 解码与 27439983 单机对照验证 |
| **0.3.0–0.3.2（2026-12-16/17）** | 抽出完整通用演出套件（`BusCinema`、`CinemaPlates`、`CinemaBoard`、`CinemaTrack`、`SceneMotion`、`SceneLyrics`、`BattleScore`、`BattleArrangement`）、开场纹章预热、战斗待命镜头与 `StatusImpact` 减免回调 |
| **0.2.0–0.2.1** | 补齐 27 种状态（破裂/拼点威力/虚弱/忍耐/破绽/充能/援护防御）、通用援护与分段连招、下回合队列、职业标签、特质双栏页、普通攻击伤害统一加算与进阶规则（预知/追击/教本） |
| **0.1.0–0.1.5** | 建立框架基础：10→19 种状态、警告等级与自定义技能框/特质徽标、手牌与同档变体、`CombatMotion` 位移播放器（含 `Actor`）、行内图标排版与状态飘字 |
