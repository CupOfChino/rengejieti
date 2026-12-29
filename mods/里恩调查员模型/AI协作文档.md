# 里恩调查员模型

## 当前唯一生效基线

- 《人格解体》4.0.1 单机。[里恩调查员 SD 小人 3860441371](https://steamcommunity.com/sharedfiles/filedetails/?id=3860441371) 可独立订阅，单装无需巴士框架或接待战。与[里恩接待战 3856165907](https://steamcommunity.com/sharedfiles/filedetails/?id=3856165907) 双向链接，保留可选联动。
- [开发包](本地包/里恩调查员模型) 使用 `animation.txt`。工坊包采用 `animation.bytes`、对应读取路径的 `RienInvestigator.dll`、`mod.json`、`frames/` 和 `Uploader`。工坊封面选 `frames/guard.png`。不要打入工作区源文件、试演页或本机回退目录。
- 在创建调查员的模型列表选择「里恩」。只提供一个戴面具入口，存档使用 `rien_investigator_v1`。摘面具共用模型键，接待战根据伤口切换 `open_` 组。单装使用戴面具动作。两种形态均将近战 `attack` 和徒手 `brawl` 映射到同一套 0.60 秒大剑下劈。射击 `shoot` 不登记，不影响接待战的专属演出。
- 配套接待战成功注册后，所有模型可见职业「神谕代行者」，仅将建卡时每项调查技能的可分配上限设为 90。只有里恩模型可见遭遇「食指父辈」。两项在建卡列表置顶，按钮以 ◆ 标示。旧接待战没有就绪属性，按单装处理。
- 里恩模型、神谕代行者和食指父辈同时选中，确认建卡时将遭遇标记换成伙伴的正式食指父辈，再补齐另外六项。七项都是初始永久特质。满足条件的旧卡在组装角色时补齐，入本和读档再查漏。副本中发放八件行装，自动穿戴假面、双蛇杖，攻击使用伙伴的手牌选择。
- 接待战仍需它原有的巴士战斗框架。改动接待战源码后，由框架负责人统一更新配套候选与清单。独立包不捆绑接待战 DLL，不覆盖原订阅或存档。
- 本机使用工坊订阅版。游戏根目录 `Mods/RienInvestigator` 的开发版与工坊版共用 `cupofchino.RienInvestigator`，实测时避免同时加载两份，检查日志中的来源路径。接待战和框架按[现行工坊基线](../巴士战斗框架/IL2CPP/Workshop/README.md)配套。

## 目录与入口地图

| 用途 | 文件 |
| --- | --- |
| 加载、模型、图片、起步收步、基础反应 | [RienInvestigator.cs](RienInvestigator.cs)、[mod.json](mod.json)。建卡索引 886501，图像资源前缀 ri_inv_886501_。 |
| 建卡与技能上限 | [Reception.cs](Reception.cs)。职业 886502，遭遇标记 886503。GetEncounterTraits 按模型补入，换模型时清掉已选值。UICharGenSkillElement.FreshElemens 前由 ValueChange.Target 找到所属面板，只改 MaxValue。`RegisterOptions` 按当前语言填写中英文说明，职业与遭遇保留按钮原名。 |
| 特质与入本保底 | 同文件 StoreCard 在 HallWorld.AddLibraryRole(RoleLibraryData) 和 RoleGrowthHelper.BuildRole 前检查 BaseData。EnsureActor 在 GameNetRoleTrigger.EnterModule 和 GameWorld.Install 完成后补漏，由 SupplyKit 核对行装。 |
| 角色识别与装备 | [RienGear.cs](../里恩/src/RienGear.cs) 的 IsRienInvestigator、EquipInvestigator，[RienDamage.cs](../里恩/src/RienDamage.cs) 的 IndexRole。只在入本及读档恢复时复用接待战的换装逻辑，原有同类装备走游戏卸装流程，已有对应装备优先复用。 |
| 原画与时间表 | [第五版骨架](../里恩/特效预览/里恩步态-第五版/源工程/Rien.json)、[基础动作](../里恩/resource/sd/左脸/基础动作)、[战斗分镜](../里恩/resource/战斗/演出/sequence.json)。[frames.cjs](frames.cjs) 调用 [spine-reader.cjs](spine-reader.cjs) 导出双形态。 |
| 检查与试演 | [验证脚本](verify.ps1)、[双形态试演](本地包/双形态试演.html)。按用户确认的节奏和角色造型制作，接口以本机热更库为准，角色规则以[接待战手册](../里恩/AI协作文档.md)和配置表为准。 |

## 高频构建与验证流程

在本目录打开 PowerShell 7，使用仓库自带 dotnet、本机游戏库及带 @napi-rs/canvas 的 Node。输出目录须不存在。以下命令只写入本模组 temp。

```powershell
& .\build.ps1 -Output '.\temp\自查\里恩调查员模型' -Preview
pwsh -NoProfile -File .\verify.ps1 -Package '.\temp\自查\里恩调查员模型'
pwsh -NoProfile -File .\verify-equipment.ps1
```

- 不带 Package 参数时检查交付包。每次用独立 pwsh 进程，脚本在内存中替代 Unity 日志、路径和 JSON 调用，实际调用 RuntimeModLoader 和 ModHooks。按热更库入口核对加载与卸载，走原生头像预检、技能行、角色入库和旧卡组装回调。接待就绪、动态特质增删、战斗技能增删和装备接口使用模拟对象。脚本不启动游戏、不读取存档。
- [换装检查](verify-equipment.ps1) 提取模型包的 SupplyKit 和接待战的身份、换装方法体，模拟空背包、部分已有、变体、充能、失败回穿、物品转交及重复读档。游戏的格子规则和状态事件仍需实机验证。
- [试演模板](试演模板.html) 的生成页和模型目录须保持相邻。浏览器直接打开即可逐帧、半速、转向。检查走路放手、收步抚胸、冲刺快换脚、下劈鞋底及两态对齐。
- 实机联调先单装检查角色库头像、保存读档、转向与短点移动、闪避受击后回待机。再启用配套接待战，检查普通技能能否加到 90、换职业恢复、少选一项不联动、三项齐全时建卡后即有七项、旧卡补齐、入本换装、攻击选牌、重复读档无复制、伙伴同队、摘面具及复原。

## 关键避坑点

- 原生加载器的内部测试参数会随热更变化。代码 369 的 CollectModPackageDirectory 增加 preview，ActivateLoadedAssemblies 增加 stopOnPatchFailure。单机工坊离线验收两者均传 false。参数数量异常时先核对 verify.ps1 与本机签名，独立模型本身仍走 IProjectXMod。
- 游戏会把工坊中的 `.txt` 收入建卡候选。发布时在隔离副本同步修改读取路径和动作表文件名，内容保持原样。只改动作表时，保留工坊 DLL，把开发包的动作表内容同步到工坊包的 `animation.bytes`。用 `verify.ps1 -Package` 对最终工坊目录复验，勿将读取 `animation.txt` 的开发 DLL 与 `animation.bytes` 混装。

- 角色库的 UINewRoleCardElement.FreshMessageInfo 先查 ResourceLibraryHelper.HasRes。只有 1001 类型的 ri_inv_886501_portrait 由 HasPortrait 确认存在，再经 ResourceReferenceRuntimeBridge.GetRes 读取包内 frames/portrait.png。详情能显示头像时，仍要单独检查卡片预检和读档后的卡片显示。
- 帧时值按 30 fps 写入。游戏 Play 会重置间隔为 0.1 秒，ShowCount 需除以 3。左脸原片在 frames.cjs 的 save 中翻成游戏所需的朝右帧，裁切后的支点为 (r-x, y-t)。头像保持原图。剑刃允许低于脚底。修改骨架后要重新导出。
- 886141–886146 与 886149 在角色库标记 IsInitGet，新增记录采用 Wake 状态。七项配置就绪并补齐后才移除 886503，模板选项可保留该编号。886147、886148 是旧档占位。战斗技能为 886121–886133。原生 FreshBattleSkill 初始化前保留空列表。不要改擅长列表、全局上限、初始值和总点数。
- 副本物品记录缺键时先调用 RoleData.AddItemRecord。按 ItemId 查 886111–886118，复用双蛇杖及其变体，额外六件只入包。新增的 886118 给 1 次充能。额外物品入包成功后按副本与卡片逐件记账，避免转交后读档重发。查 Player.log 中的「调查员行装现有」和两件穿戴结果，勿在大厅发装备或改伙伴神话槽。
- 自建调查员保留原始 ConfigId。接待战调用 [BusProfile.BindHand](../巴士战斗框架/接口手册.md#调查员与伙伴复用牌组)，按 IsRienInvestigator 复用伙伴 886101 的三张手牌规则。同队里恩共用指令对象，抽牌、手牌标记、消耗和进度相互独立，普通调查员保留原菜单。独立模型无需引用框架，单装时不发牌。
- 参考顺序为用户确认规则、本机对应版本的热更代码和原表、本模块验证、[生命树模型的加载参考](../生命树奥萝菈人物模型/AI协作文档.md)。框架构建与发布遵循[项目规则](../../AGENTS.md)。
