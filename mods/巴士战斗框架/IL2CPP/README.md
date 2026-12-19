# IL2CPP 运行时与单机对照入口

> **定位说明**：本目录包含两块职责不同的内容：
> 1. **`Gameplay/` 与 `Workshop/`**：**现行 4.0.1 工坊正式版**的核心底座与打包链路。工坊安装、打包、热更适配与联调请直接看 [Workshop/README.md](Workshop/README.md)。
> 2. **本页其余脚本（`New-BusRuntime.ps1`、`Build-Runtime.ps1`、`BusContracts.cs`、`ModuleHost.cs` 等）**：**2026-12-17 过渡期留下的 BepInEx 6 IL2CPP 本地单机开发/对照环境**，用于隔离测试与底层验证，**不参与 4.0.1 官方工坊启动**。

严禁将任何独立测试副本覆盖到 Steam 游戏本体目录。

---

## 一、现行共用底座（工坊版与单机版共用）

正式版业务源码位于 [../src](../src)，编译时定义 `DEP_CURRENT`（并按需叠加 `BUS_GAMEPLAY` / `BUS_GAME_EVENTS`）。`IL2CPP/Gameplay/` 与根目录桥接文件被工坊正式版复用：

| 文件 / 模块 | 职责 |
| --- | --- |
| [GameEvents.cs](GameEvents.cs) | 通过 Unity 同步上下文挂接原生事件管理器，维护本机战斗状态、属性表就绪回调（`IGameDataModule`）与战斗镜头驱动 |
| [BattleContacts.cs](BattleContacts.cs) | 封装本机战斗中的 Attack / Hit 观察订阅（只读通知；真实生命下限由原生 `HpBottomLimit` 控制） |
| [Gameplay/HookRegistry.cs](Gameplay/HookRegistry.cs) / [Gameplay/LocalTransforms.cs](Gameplay/LocalTransforms.cs) / [Gameplay/Build-CallSites.cs](Gameplay/Build-CallSites.cs) | 统一管理跨模组回调分派、调用点采集与 IL 转换规则（如 4.0.1 伤害状态机与特殊技能页转换） |
| [Gameplay/InterludeWork.cs](Gameplay/InterludeWork.cs) | 幕间分帧预筛与 `AllInterlude` 候选清单优化，减少首次打开幕间耗时 |
| [Gameplay/LegacyHost.cs](Gameplay/LegacyHost.cs) / `LegacyPatches.cs` / `LegacyReflection.cs` | 为保留旧式 `BaseUnityPlugin` + `[HarmonyPatch]` 写法的业务源码提供 4.0.1 宿主桥接 |
| [Resolve-GameCode.ps1](Resolve-GameCode.ps1) / [Resolve-GameReferences.ps1](Resolve-GameReferences.ps1) | 解析当前生效的 `HotfixUpdate` 或 `HotfixBaseline` 游戏程序集目录与编译引用 |
| [Build-GameEvents.ps1](Build-GameEvents.ps1) | 构建宿主桥接库 `BusCombat.GameEvents.dll`（工坊版会带入生成的 `Catalog.cs`） |

### 共享业务机制归属（`../src`）

所有业务模组在 4.0.1 下均先依赖巴士框架启动，跨模组共享能力统一在框架内维护，禁止子模组反向抓取队列或启动前硬查未加载组件：

- **[下回合状态](../src/NextRoundBuffs.cs)**：统一排队与 HUD 预告，自定义背景仅做转发。
- **[状态组](../src/StatusSet.cs)**：统一 `972640xx` 与 `885xxx` 两套状态的计算与结算，各自保留独立混乱计量；呼吸法同击至多暴击并消耗一次。
- **[跳字](../src/CriticalDamageNumbers.cs)**：统一即时与延迟跳字，里恩锁血、瓦伦希娜护盾只通过 `DeferredDamageNumbers` 提交替换值。
- **[技能警示](../src/ActionWarning.cs)、[边框](../src/SkillFrame.cs)、[换行](../src/RuleWrapping.cs)**：统一渲染与排版；纯展示技能可用 `SkillFramesOnly` 排除攻击判定；多行动槽为可选接入，不是框架启动依赖。
- **[战斗待命镜头](../src/BattleInspection.cs)**：正式版依靠帧回调与战斗 UI 状态复位，旧版保留 Harmony 前置。

---

## 二、本地单机过渡环境（BepInEx 6 IL2CPP，历史对照）

以下内容适配早期《人格解体》Steam build 27439983，固定运行环境为 BepInEx 6 IL2CPP be.793 + .NET + Il2CppInterop。完整单机复跑流程见 [单机验收流程](../../../tools/人解新版加载验证/IL2CPP/README.md)。

### 生成与自检

- [New-BusRuntime.ps1](New-BusRuntime.ps1)：从固定校验值的官方 BepInEx 6 ZIP 与本地游戏 AOT 参考集生成独立运行目录，不读取工坊 DLL 或玩家存档。
- [Build-Runtime.ps1](Build-Runtime.ps1)：生成 `BepInEx/plugins/Bus/BusCombat.Contracts.dll`（仅引用 `netstandard`）和 `BusCombat.Runtime.dll`（插件 ID `ttrpg.bus-combat.runtime`）。
- [BusRuntime.cs](BusRuntime.cs)：轮询 AOT 的 `ProjectX.BootAOT.HotfixBootState.BootCompleted`，待热更类表就绪后再读取游戏接口（切勿用固定延时替代该标志）。
- [GameMetadata.cs](GameMetadata.cs)：在已接入运行时的线程读取方法声明用于版本核对，不向外暴露原生指针。
- [LocalBuild.cs](LocalBuild.cs) / [Gameplay/LocalPlugins.cs](Gameplay/LocalPlugins.cs)：单机副本下核对热更文件哈希并按清单加载八个业务模组，日志见 `BusPlayer.log` 的 `BusLocal`。

```powershell
$lab = & './mods/巴士战斗框架/IL2CPP/New-BusRuntime.ps1' -Zip $zip
pwsh -NoProfile -File './mods/巴士战斗框架/IL2CPP/tests/Test-Host.ps1' -Overlay "$lab/overlay"
```

### 单机 `IBusModule` 模块契约

1. 业务模块仅引用 [BusContracts.cs](BusContracts.cs)（`.NET Standard 2.1`），提供公开无参的 `IBusModule` 实现：`Start(BusContext game)` 登记逻辑、`Dispose()` 释放。初始化在后台线程，不得直接操作 Unity 场景、UI 或存档。
2. 需要同步主线程战斗回调时，可将 `BusBattle.<Id>.dll` 作为同名嵌入资源打入 `BusModule.<Id>.dll` 并提供无参 `BusBattle.<Id>.Entry : IBattleModule`，由 [GameBridge.cs](GameBridge.cs) 校验后在主线程启动。
3. 模块路径为 `BepInEx/BusModules/BusModule.<Id>.dll`（`Id` 以 ASCII 字母开头，允许字母/数字/下划线，≤64 位），并在同目录 `modules.tsv` 中按 `Id<TAB>SHA-256<TAB>依赖Id列表` 登记；[ModuleHost.cs](ModuleHost.cs) 会整表预检、按依赖拓扑启动并反向卸载。

### 早期验证与输入试验边界

- 2026-12-17 在隔离副本中通过了空载、接口检查模块与 #92/代码 #88 的菜单及两场接待数据检查。
- `compat/New-WindowInput.ps1` 仅是针对 build 27439983 原始副本输入初始化报错的一次性试验脚本，产物只放临时目录，绝不打入任何发布包。
