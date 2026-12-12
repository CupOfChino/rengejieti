# 巴士战斗框架协作约定

## 入口

- 制作技能时先读 [巴士风技能描述](巴士风技能描述.md)。整招条件放骰段前，局部词条写进每个生效骰段，中英文和状态链接一并核对。本地范例看瓦伦希娜的 BattleSkill/885128.txt、resource/localization.json 和 tools/format_rules.ps1。只参考写法，不沿用旧状态键。

- 读者先看 [README](README.md)、[接口手册](接口手册.md)、[完整示例](examples/ExamplePartner.cs) 和 [Agent 制作指南](Agent制作特效.md)。离线版只供预览。完整工作流请看 [完整版接入指南](完整版接入指南.md)。配置语音和音效必须先接入游戏路径及作者自己的模组目录。
- 特殊攻击先读 [进阶规则示例](examples/AdvancedRules.cs)，再核对 SkillRules、DiceDefence 和 DamageRoll。补闪避要在伤害和附效前统一询问，败后追击按每次出招每个目标计数。游戏更新后复核 CalculationDamage 的原始骰、致命分支和目标修正入口。
- 注册和抽牌从 `src/BusApi.cs`、`src/AttackHand.cs` 读。警告查 `WarningArt`、`ActionWarning`、`SkillFrame`，说明文字查 `InlineRules`。状态表在 `Project_Depersonal/Assets/Resources/Config/Game/Buff`，资源登记在同级上方的 InternalConfigure.txt，语言在 `resource/status/localization.json`。
- `src/BattleStatus.cs` 为十个独立状态的入口，`Tremor.cs` 管混乱计量与反馈，`StatusLifecycle.cs` 管速度、守护、攻击强化和清理。攻击等级、威力、斗殴和暴击分查 StatusDamage、StatusDice、Poise。
- `CombatClip.cs` 定义 JSON 合同，`CombatMotion.cs` 管位移、重入保护、命中与复原，`ClipRenderer.cs` 管前后景和素材生命周期。先看框架当前实现与实际游戏程序集，再看本地已有角色模组演出、用户提供的参考视频和逐帧图。Wiki 用于核对姿势和含义，不推断未证实的帧序。

## 本地编辑器更新后必须同步模组版

本地完整版在仓库的 `tools/vfx-editor`，有模型扫描和角色专用分镜。模组里的 `tools/vfx-editor` 和启动器跟随仓库同步。只在上游源目录改代码，`tools/作者配置.json` 不参与同步，发布时保持空白。社区包只写作者选定的角色工程，原有角色同步逻辑只供维护仓库使用。模组内的离线版由同目录的 `bus-edition.template.html` 和 `animation.mjs` 组成，免服务运行。不要直接编辑生成的 `特效编辑器.html`。在仓库根运行下面的命令。

```powershell
node tools/vfx-editor/sync-bus.mjs --check
node tools/vfx-editor/sync-bus.mjs --write
node tools/vfx-editor/sync-bus.mjs --check
```

共用采样与绘制算法可直接同步。完整版界面、场景、音效、导入或导出等改动须先核对，移植通用部分到离线模板，再用 `--write --reviewed` 更新记录。新加入的本地编辑器模块也要纳入同步脚本的文件清单。专属素材不打包，社区版不写其他订阅。同步脚本会拒绝覆盖单独改过的模组版，先人工核对差异。协议变化时还须同步游戏端、示例和手册，不能只刷新校验值。

## 兼容约束和复测

- 只依赖游戏和插件加载接口。保留旧模组原来的编号、逻辑和依赖，勿向已有订阅者追加本前置。新框架的 97264001 到 97264010 独立登记。角色模组之间使用各自 GUID，避免静态单例委托互相覆盖。玩家未配置的角色不接管攻击菜单。
- 最小化后台并发。先运行 `tools/build.ps1 -Tests`。示例须能一起编译。开发者后台探针在 `tests/BusTest.cs`，只接受专用启动参数和结果目录。探针不进入发布包。后台数据与渲染器采样验证不能替代可见战斗验收。
- 2026-12-12 复测覆盖 10 个状态表和图标、550 组数值、注册冲突回滚与注销、抽取及保留手牌、图标占位与回收、示例双向共 74 帧。第 11 帧存成 0.366667 秒，读回时和 11/30 秒会有尾差。图层起点、动作关键帧、命中点要用一致的微小容差。预览比较原速和慢放，重点看第 10、11、12、23 帧。
- 真正接伙伴时再验多槽改选、撤选、同名牌、单方与对抗、护甲和减伤、免疫、倒地、换波和重开。留意同场存在其他模组同名状态的情况。里恩当前没有在这里注册，装备和技能由角色作者决定。
- 工坊更新只提交运行文件和面向作者的资料，排除 temp、测试探针、私人资源和开发备份。保留自定义背景与旧角色的独立工坊流程。Steam 更新中断时从本次发布清单核对实际文件，避免修改订阅缓存元数据。
