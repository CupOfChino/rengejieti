# 巴士正式版入口 0.2.0

**工坊 4.0.1**　先读 [DepModLoader 入口、独立订阅与候选打包](Workshop/README.md)。以下为原单机开发版的验证路径。两种入口共用业务源码、资源和回调登记，禁止把独立副本覆盖到 Steam 本体。

本地开发版适配《人格解体》Steam build 27439983。固定运行环境为 BepInEx 6 IL2CPP be.793、配套 .NET 和 Il2CppInterop。巴士负责八个游戏侧模块的依赖顺序、资源、主线程和战斗回调。工坊 BepInEx 5 只用于旧接口编译对照。构建与测试见[单机验收流程](../../../tools/人解新版加载验证/IL2CPP/README.md)。下方空载检查沿用早期记录。

## 从哪里开始

- [New-BusRuntime.ps1](New-BusRuntime.ps1) 从固定校验值的官方 ZIP 和本地游戏 AOT 参考集生成独立目录。生成过程不读取其他模组、工坊 DLL 或玩家存档。构建示例中的 `$zip` 为本地 [官方原包](https://builds.bepinex.dev/projects/bepinex_be/793/BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793%2Bdbc82f0.zip)。
- [Build-Runtime.ps1](Build-Runtime.ps1) 生成 `BepInEx/plugins/Bus/BusCombat.Contracts.dll` 和 `BusCombat.Runtime.dll`。前者只引用 netstandard，后者是唯一的业务加载入口，插件标识为 `ttrpg.bus-combat.runtime`。日常构建不包含测试插件。
- [BusRuntime.cs](BusRuntime.cs) 只轮询 AOT 的 `ProjectX.BootAOT.HotfixBootState.BootCompleted`，确认启动完成后读取骰级和战斗接口。启动时能枚举到热更程序集也可能还没建好类表，在此之前查询类曾使测试副本崩溃。超时或启动标志缺失时停止加载并报告错误，勿用固定延时取代标志。
- [GameMetadata.cs](GameMetadata.cs) 在已接入游戏运行时的线程读取方法信息，不向子模组暴露原生指针。方法声明可用于版本检查，不能据此判断战斗补丁已执行。

```powershell
$lab = & './mods/巴士战斗框架/IL2CPP/New-BusRuntime.ps1' -Zip $zip
pwsh -NoProfile -File './mods/巴士战斗框架/IL2CPP/tests/Test-Host.ps1' -Overlay "$lab/overlay"
```

## 子模组约定

1. 只引用 [公共契约](BusContracts.cs) 的 DLL，目标 .NET Standard 2.1。提供一个公开、可无参构造的 `IBusModule` 实现。使用 `Start(BusContext game)` 登记自己的逻辑，使用 `Dispose()` 撤销本模块的登记。初始化在后台线程，不在此调用 Unity 场景、UI 或存档操作。读方法声明可用 `game.Methods`，骰级和对抗用 `game.GetLevel`、`game.Holds`。
2. 业务模块路径为 `BepInEx/BusModules/BusModule.<Id>.dll`。Id 以 ASCII 字母开始，后续允许字母、数字和下划线，最多 64 位。只使用受信任的本地模块。清单哈希用于检测内容不一致，不提供签名认证或代码隔离。
3. 在同目录的 `modules.tsv` 中每行写三列，以制表符分隔，依次为 Id、完整 SHA-256、以英文逗号分隔的依赖 Id。无依赖时保留末尾制表符。以 # 开头的行是注释。后续增加内容可以修改清单，无须修改巴士源码。没有目录或清单时独立运行。
4. [ModuleHost.cs](ModuleHost.cs) 整表预检，按依赖顺序启动。缺失、循环及加载失败只阻止关联模块。重复 Id、路径异常和清单语法错误会拒绝整份清单。反向释放已启动模块。当前不支持进程内替换程序集，更新 DLL 后重启测试副本。

## 共享机制的归属

正式版业务源码在 [src](../src)，使用 `DEP_CURRENT` 检查，与本目录的运行时构建分开。所有其他模组的正式版试编先依赖巴士。背景和自定义心仍是瓦伦希娜的业务依赖。状态和技能表保留各自编号，避免影响原存档。

- [下回合状态](../src/NextRoundBuffs.cs) 统一队列及 HUD。背景仅转发排队和刷新。旧版如重新构建背景，先构建巴士。
- [状态组](../src/StatusSet.cs) 统一 972640xx 与 885xxx 两套状态的计算和结算，保留独立计量。呼吸法同击至多暴击并消耗一次。角色特有加成与特效由登记方提供。
- [跳字](../src/CriticalDamageNumbers.cs) 处理即时和延迟数字。里恩锁血及瓦伦护盾只提交替换值，各自保留扣血规则。
- [技能警示](../src/ActionWarning.cs)、[边框](../src/SkillFrame.cs)、[换行](../src/RuleWrapping.cs) 统一处理。瓦伦只登记编号和显示条件，纯展示技能不参与攻击判定。多槽是可选接入，不能作为巴士的启动依赖。

## 游戏主线程与子模组

- [GameBridge](GameBridge.cs) 只读入口自身和通过清单校验的模块中的固定嵌入资源。游戏侧库由 [Build-GameEvents.ps1](Build-GameEvents.ps1) 引用本机游戏、UniTask 和 SDK 标准库构建。DLL 只作为构建引用及嵌入资源，不单独放进插件目录。
- 子模组仍用同一行清单和一个 `BusModule.Id.dll`。需要同步战斗回调时，把 `BusBattle.Id.dll` 以同名资源编入其中。提供无参的 `BusBattle.Id.Entry : IBattleModule`。先在宿主完成原有 `IBusModule.Start`，随后主线程执行战斗模块的 `Start(BattleContacts)`。任一步失败都不登记成功。方法签名仍以本地游戏当前基线为准。
- [GameEvents](GameEvents.cs) 通过游戏的 Unity 同步上下文登记，跟随现有事件管理器的创建、更换与释放。仅接本机战斗。入场和行动开始、结束可不带键，换轮带战斗键，命中和掉血带角色。没有本机战斗或角色归属不匹配时跳过。需要配置表的模块可实现 `IGameDataModule`，在全局属性表可用后接收通知。真实配置加载通知仍待完整启动验收。
- [BattleContacts](BattleContacts.cs) 在 `Start` 订阅 Attack、Hit，战斗中用 `Observe(role)` 跟踪指定角色。切换战斗或事件管理器时自动解除，需对新角色重新登记。原版回调传入的是临时数值，改动它不能减伤。不能把 GetHit、GetDamage 和实际扣血量混为一谈。入场或攻击时已经没有目标的情况要另测。
- [战斗镜头](../src/BattleInspection.cs) 共用原有缩放、拖动和复位计算。正式版依靠帧回调和战斗 UI 状态复位，旧版保留 Harmony 前置。未验证真实点击帧、剧情遮挡及 Cinemachine 图像输出。

## 单机玩法与验收边界

本机副本由 [LocalBuild.cs](LocalBuild.cs) 在启动时核对五个热更文件，符合版本才选取临时构建。完成后解除选择逻辑。游戏侧通过 [LocalPlugins.cs](Gameplay/LocalPlugins.cs) 按清单启动八个模组。跨模组回调按程序集和写出后的方法编号分组。[LocalTransforms.cs](Gameplay/LocalTransforms.cs) 仅在已核对完整映射、主线程和单机环境中启用转换。启动检查模块与实际玩法模块分开计数，日常版的接口检查模块数量为 0 属于正常情况，实际玩法看 BusPlayer.log 的 BusLocal。

12 月 17 日 #92／代码 #88 已在隔离进程通过菜单和两场接待数据检查，详见[单机验收](../../../tools/人解新版加载验证/IL2CPP/README.md)。后续先做实战验收。早期输入排查记录如下。

[隔离实测与复跑](../../../tools/人解新版加载验证/IL2CPP/README.md) 使用独立的接口检查模块。已通过空载、七个接口检查模块加一个事件测试模块的短测。原始副本的输入初始化报错。另有只针对 build 27439983 的[单机输入试验](compat/New-WindowInput.ps1)，只输出临时文件，不包含在运行时包里。批处理副本 3 次输入初始化通过，后续官方强制更新失败。真实键鼠、完整玩法、场景、剧情和实战尚未验收。正式安装和工坊保持原样。
