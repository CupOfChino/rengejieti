# 瓦伦希娜模组协作说明

## 当前唯一生效基线

本目录负责瓦伦希娜、卢西奥、维吉里乌斯助战和拇指大厅接待。正式版使用巴士战斗框架的特质阅读页与行内图标。跨模组构建和回调由框架负责人维护，按仓库 [协作规则](../../AGENTS.md) 与 [模组清单](../../docs/模组清单.md) 分工。订阅和发布包独立于源工程。

## 目录与入口地图

- 实际结算优先查 [瓦伦希娜](src/StrikeResolution.cs)、[卢西奥](src/LucioAttack.cs)、[维吉里乌斯](src/VergiliusAttack.cs)、[助战数值](src/VergiliusRules.cs) 与 [接待](src/ValennaBossBattle.cs)。玩法、剧情、美术和声音入口见 [README](README.md)。
- 写法按 [巴士风技能与词条描述规范](../巴士战斗框架/巴士风技能描述.md)。改玩家所见的正文时，维护 [技能](tools/rules_skills.ps1)、[特质与状态](tools/rules_traits.ps1)、[装备与神话投影](tools/rules_items.ps1)。每行写「时机~中文~英文」，常驻句省略时机，用花括号引用状态名。风味原文在 [flavor.ps1](tools/flavor.ps1)。
- [format_rules.ps1](tools/format_rules.ps1) 的 New-ValennaRuleBook 生成双语、颜色与图标。Format-ValennaRules 按 TarKey 回填配置表、词库和 BuffsLink。表模板负责数值、名称、角色绑定和资源引用。模板里保留的旧说明会被覆盖。
- [ValennaPlugin.cs](src/ValennaPlugin.cs) 将本模组实际提供的特质逐个登记到 TraitPages。阅读页由框架处理。悬停、技能说明和装备提示见 [ValennaRuleVisuals.cs](src/ValennaRuleVisuals.cs)，特殊技能页见 [ValennaBossSkillPool.cs](src/ValennaBossSkillPool.cs)。

## 高频构建与验证流程

1. 在本目录用 PowerShell 7 操作。先备份，在模组 temp 下隔离制表。主入口为 `tools/build_data.ps1`，卢西奥入口为 `tools/build_lucio.ps1`，后者还生成贴图。两者各自保留另一侧的词条。检查 `Project_Depersonal/Assets/Resources/Config/Game` 和 `resource/localization.json` 的差异，文案改动只带回说明与链接。
2. 运行 `./tools/test_rules.ps1`、`./tools/test_guide.ps1`、`./tools/test_reception.ps1`。若改动源码，核对正式版接口。正式包中还要核对业务库内嵌的词库，勿单独替换订阅文件。
3. 客户端验收时切换中英文，分别点开短特质、带风味长文的特质与多状态特质，检查两栏滚动、点击下划线、返回位置及关闭。反复切换「解象」「闭嘴」与短技能，检查段号、换行和图标复用。

## 关键避坑点

- 瓦伦希娜的呼吸法、目标层数和「处置」半血条件在每段重新读取。「处置」的百分比增伤在使用时确定。卢西奥的「纵斩」「猎人」和向导五招按各目标使用时的层数确定点数加成。额外骰、固定点数与百分比要分开写。
- 望共用图标，瓦伦希娜关联末段专属状态 885154。向导的望在技能正文中展开，通用状态的奖励骰说明不适用。首领与伙伴的决斗高潮、狩猎目标分属不同编号。鲜血护盾与鲜血屏障也需分开。
- 新正文由框架处理 `[[stage:I]]` 和 `[[buff:ID]]`。专属旧排版仅兼容带旧分组标记的文本。神话投影的摘要保持纯文字。风味原文在词库保留弯双引号，写入 ES3 表时换成直角引号。
