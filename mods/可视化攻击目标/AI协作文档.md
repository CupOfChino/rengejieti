# 可视化攻击目标维护手册

## 当前基线

官方 4.0.2 Windows 单机，资源 611、代码 621。工坊条目 `3801731500` 与[巴士战斗框架](../巴士战斗框架/IL2CPP/Workshop/README.md)配合使用。物品和特质仍归本条目所有，旧存档和其他模组按原编号引用。遵守[框架归属规则](../../AGENTS.md)。

## 目录与入口

- [AttackTargetPlugin](src/AttackTargetPlugin.cs) 启动箭头和装备逻辑。[ArrowLayer](src/ArrowLayer.cs) 与 [ArrowGraphic](src/ArrowGraphic.cs) 负责指向显示。开发版读取框架 `BattleClash.MainTarget`，指定主目标画实线，副目标画虚线。`IsDirectedGuard` 标记的防御跳过互指合线，在 `PickColor` 复用蓝色 `ArrowStyle.Interference`，头部指向实际承接者。未登记技能保留原画法，多槽另查 `PatchArrowCompat`。
- [SecretRuntime](src/SecretRuntime.cs) 登记特质、战斗和说明补丁。[SecretTraits](src/SecretTraits.cs) 保管百合花四件装备编号。双剑逻辑见 [ZangHua](src/ZangHua.cs) 和 [JingJi](src/JingJi.cs)。
- 茉莉的中英文规则由 [SecretRuleText](src/SecretRuleText.cs) 覆盖装备、状态和术语。特质英文另见 [SecretText](src/SecretText.cs)。改动时同步 Game 表与 tools 下对应的制表脚本，武器的 ItemEffectDes、OverrideDesc 两处要一致。保留【状态名】供 [SecretRuleIcons](src/SecretRuleIcons.cs) 匹配。
- [SecretTraitAccess](src/SecretTraitAccess.cs) 管理茉莉四项专属特质的本机白名单。配置位置和写法见 [README](README.md#茉莉特质白名单)。[SecretTraitAvailability](src/SecretTraitAvailability.cs) 负责随机池排除和面板过滤。
- [物品表](Project_Depersonal/Assets/Resources/Config/Game/Item/) 为发布输入。维护时先核对现行表、实际游戏接口和对应源码，旧模板和实验目录仅作参考。

## 构建与验证

- `tools/make_zanghua_item.ps1`、`make_jingji_item.ps1`、`make_baihehua_item.ps1`、`make_baihehua_equips.ps1` 分别生成两把武器及百合花系列。用 `-ModRoot` 指向隔离目录试写，核对差异，避免覆盖后续修订的正式表。
- 在仓库根目录执行 `pwsh -NoProfile -File mods/巴士战斗框架/tests/Test-SettlementMythicals.ps1`，用 `-Visualizer` 指定其他待测模组目录。用 `tools/verify_resource_map.ps1` 核对图片索引。涉及共享回调的构建交由框架负责人统一处理。
- 按当前版本顺序试编框架与可视化，核对 `Test-CurrentHooks.ps1` 后单独运行 `pwsh -NoProfile -File mods/可视化攻击目标/tools/test_secret_access.ps1`。它用真实游戏类型和临时角色库检查白名单、同名隔离、成长回填、伙伴与重复清理，不读玩家存档。联调应验证普通特质仍能取得，退出重进后名单外不再出现四项特质。

## 兼容注意

- `CheckCrazyTraitState` 的两个筛选谓词分别读 `TraitData.Type`、`MOD_Dynamic_Trait.IsCrazyTrait`。代码 621 采用编号 353。核对 `SecretTraitAvailability.TargetMethods` 与框架 `IL2CPP/Gameplay/Build-CallSites.cs` 选择同一组，连同 `WakeCrazyTrait` 共三个方法都须在工坊 `bind.tsv` 中。后者只取读取 `IsCrazyTrait` 的版本，跳过检查 `CurrentState` 的同型函数。普通接口检查不执行 `BUS_GAMEPLAY` 分支，应以打包后的 DLL 单独验证。

- 仅对 `880021/880022/880023/880030` 执行限制。调查员以 `RoleLibraryData.Key` 为准。副本用 `RoleLibraryKey`，大厅原卡可能为空，此时只按 `BaseData` 对象引用反查。禁止按名字、模型、配置号或当前持有的特质放行。本机白名单不进仓库和工坊。
- `HallWorld.FreshLibRole()` 之前清理 `LibraryRoles` 和 `LibraryPartners` 的原卡、切换、状态和成长记录，兼顾插件加载晚于大厅的情况。保留备份组、装备和其他特质。拦截 `TraitHelper.AddTrait(RoleData,...)` 及 `ClientAddAndCreateTrait`，拒绝时返回已完成任务。`RoleGrowthHelper.BuildRole` 能绕过添加入口，需同步过滤返回副本。角色库通过原版正常保存落盘。

- 葬花 `880001`、荆棘 `880006` 的神话编号均为 26。百合花、百合花链、百合花戒指、百合花环 `880002` 至 `880005` 的神话编号均为 0。保留物品编号、原神话属性、绑定及充能规则。
- 六件物品的 `TagList` 均保留 [Bus.NoMythicalSettlement](../巴士战斗框架/接口手册.md#排除特定装备的神话结算)。框架在神话去重前排除它们。同编号的正常战利品仍可入账，已有大厅解锁不回收。只改表或只更新框架都不能启用此规则。
- 实机回归先在旧档确认双剑和饰品能正常读取，再测仅持有六件装备、同时取得原版物品 `10680` 两种结算。前者应无对应神话奖励，后者只计原版物品。
