# 巴士战斗框架

## 4.0.1 工坊版

Windows 单机玩家先订阅 [DepModLoader](https://steamcommunity.com/sharedfiles/filedetails/?id=3857858378)，退出游戏，在该前置的目录运行一次 `一键安装前置_Install.bat`。之后订阅并启用巴士战斗框架和想玩的角色或功能，重启游戏即可。框架可独立使用。Steam 验证文件或更新游戏可能会还原入口。游戏根目录的 `DepMods/DepModLoader.log` 应能看到 `BusCombat.Loader.dll`。如果游戏代码更新后提示不匹配，请等待兼容更新。

里恩完整拆火功能还需多行动槽。战前原声按需读取同一 Steam 库里玩家已安装的《边狱巴士》。瓦伦希娜需要同时订阅自定义心和自定义播放战斗背景和 BGM。仅使用伙伴时多行动槽可选，完整接待和直接接待均需[多行动槽 3813306323](https://steamcommunity.com/sharedfiles/filedetails/?id=3813306323)。玩家不需要编辑器或解包工具，作者读取原版打包帧时请自备解包工具。

开发仓库中的构建和测试入口见 `IL2CPP/Workshop/README.md`。以下内容仅用于旧版开发参考。

## 旧版 0.2.1

给《人格解体》角色模组作者的独立前置。使用游戏自身的程序集、BepInEx 和 Harmony。无需订阅自定义背景、自定义心、瓦伦希娜、里恩或多行动槽。默认不占用任何伙伴或技能。检测到兼容的多行动槽接口时可为额外槽显示警告和锁定已选手牌。

[工坊订阅](https://steamcommunity.com/sharedfiles/filedetails/?id=3854908953) · [Git 项目与源码](https://github.com/CupOfChino/rengejieti/tree/master/mods/%E5%B7%B4%E5%A3%AB%E6%88%98%E6%96%97%E6%A1%86%E6%9E%B6) · [必需的插件支持](https://steamcommunity.com/sharedfiles/filedetails/?id=2925170762)

## 战斗规则接入

[作者接口手册](接口手册.md)列出 27 种状态、下回合预告、援护、职业标签及特质回调。[援护与特质示例](examples/SupportExample.cs)展示如何绑定技能和开启双栏阅读。流血与烧伤直接使用人格解体的流血 103 和燃烧 104。

0.2.1 起，普通攻击默认把攻击强化、等级差和易损相加。角色额外加值可在注册时填入 `BusProfile.DamageBonus`，见[可编译示例](examples/AdvancedRules.cs)。呼吸法暴击单独结算。

## 选择编辑器

**离线版只供预览。** [特效编辑器.html](特效编辑器.html) 可以试画面、调位移和保存本地视觉工程。真正配置语音和音效，须用完整版接入《人格解体》的游戏路径及自己的角色模组目录。

**完整版**含我们制作角色时使用的编辑器、素材扫描、动作分镜、镜头、音轨、逐帧检查和联机预览代码。请先看 [给作者和 AI 的接入指南](完整版接入指南.md)，复制 tools 后让 AI 填 [作者配置.json](tools/作者配置.json)，再双击 [打开特效编辑器.cmd](tools/打开特效编辑器.cmd)。音轨写入你指定的角色工程，角色插件还须读取它。包内不含其他角色的素材库。

[按需接入的预知、追击和防御骰示例](examples/AdvancedRules.cs) · [可编译的伙伴示例](examples/ExamplePartner.cs) · [越身示例工程](examples/cross.vfx.json) · [接口与重写示例](接口手册.md) · [巴士风技能描述与双语范例](巴士风技能描述.md) · [给 Agent 的制作指南](Agent制作特效.md)

## 先试一个效果

1. 用 Chrome 或 Edge 打开 `特效编辑器.html`。自带「渡光 · 越身」示例。空格播放，方向键逐帧。第 11 帧有一次命中，第 12 帧回身，第 23 帧瞬移归位。
2. 点「人物位移」选择第 12 帧，把路程从 1.34 改为 1.15。看越身距离缩短。切到「右侧出招」再看一次。
3. 选「主弧」，把锚定从出招方改到目标，观察跟随变化。切回出招方后保存工程。整个过程在浏览器本地完成，不需要 Node 或额外插件。

## 在角色模组接入

先让游戏的插件加载器和本框架都正常加载。框架的运行文件为 `plugins/BusCombat.dll`、`Project_Depersonal` 和 `resource/status/tremor.ogg`。不要把 DLL 或状态表再复制一份到每个角色包。开发时给角色的编译命令追加对框架 DLL 的引用。这里假定你的构建脚本已有游戏与 BepInEx 引用。

```powershell
$cscArgs += "-r:$RepoRoot\mods\巴士战斗框架\plugins\BusCombat.dll"
```

将 [ExamplePartner.cs](examples/ExamplePartner.cs) 放进你的源码目录，将 [cross.vfx.json](examples/cross.vfx.json) 复制到自己模组的 `resource`。在现有的插件类上声明依赖，在初始化时注册一次。下面的大写编号变量由你的角色表、特质表和技能表提供。用自己的插件 GUID 作为所有者。

```csharp
using System.IO;
using BepInEx;
using BusCombat;
using Game;

[BepInPlugin("example.author.partner", "示例伙伴", "1.0.0")]
[BepInDependency(BusPlugin.Id, "0.2.1")]
public sealed class PartnerPlugin : BaseUnityPlugin
{
    private ExamplePartner partner;

    private void Awake()
    {
        string root = Directory.GetParent(Path.GetDirectoryName(Info.Location)).FullName;
        partner = new ExamplePartner(Info.Metadata.GUID, root, ROLE_ID, TRAIT_ID,
            COMMON_SKILL_ID, STRONG_SKILL_ID, FINAL_SKILL_ID);
    }

    private void OnDestroy() => partner?.Dispose();
}
```

把示例中的 `await partner.Play(actor, target, cancel)` 接在自己技能的演出入口。若无需自定义撤销，可传 `CancellationToken.None`。示例按第一个命中点施加 4 层震颤并引爆一次，不替原生技能扣血。请先确认技能本身有没有相同的状态事件，以免重复施加。只想显示状态的作者可直接在表里按编号引用，或用 `BattleStatus.Grant`，无需注册手牌。

## 兼容和发布

- 本版使用独立的 `97264001–97264027`、`bus97264_` 图标和 `bus97264.` 文本键。请在自己的表中为新内容选择另一段。注册时发现同类 ID 冲突会拒绝整份新配置，先注册的作者保持不变。
- 已发布角色继续使用它们原来的状态和前置。本框架不会迁移旧存档、修改旧 Buff 或自动合并两个来源的混乱进度。请为同一招选择一套状态接口。两种不同编号的增益同时施加时，各自按独立来源生效。
- 工坊仅要求插件支持这个前置。示例和测试默认不会加载。接口插件可用性以你自己的游戏环境为准。
- 从 Git 项目源码编译用 PowerShell 7 运行 `./tools/build.ps1`。可传 `-Managed`、`-Core`、`-Sdk` 覆盖路径，SDK 根须包含 dotnet.exe 与 sdk/8.0.425。加 `-Tests` 会额外编译示例和后台验证插件到 temp。发布包请排除 temp 和 tests。

## 目前的边界

编辑器支持静态角色参考图、位移轨、游戏动作键、前后景、PNG/JPEG 序列、命中轨和单帧导出。参考图只用于摆位，真实姿势由角色的模型动画表提供。内嵌图片的通用图层可直接播放。原工程的专属镜头、Spine、声音、特殊骨骼锚点和角色私人逻辑需另接。请保留原工程，在副本中调试。
