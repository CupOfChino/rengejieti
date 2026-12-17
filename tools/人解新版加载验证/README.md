# 新版战斗入口验证

[IL2CPP 隔离启动与实测记录](IL2CPP/README.md)已独立验证新版测试插件、热更方法签名和骰级调用。下文的只读脚本只检查磁盘基线。

在仓库根目录以 PowerShell 7 运行 `pwsh -NoProfile -File tools/人解新版加载验证/Test-FormalLoader.ps1 -AsJson`。路径不同时传入 `-GameRoot`、`-Workshop` 和 `-CecilPath`。脚本只读本机元数据，用 PowerShell 自带 Roslyn 在内存中编译 [FormalBattleProbe.cs](FormalBattleProbe.cs)，不调用游戏、不落盘 DLL。

## 2026-12-17 本机结果

Steam Build 27439983，Unity 6000.0.64.5464247。游戏使用 IL2CPP，旧运行目录 `Depersonalization-Release_Data/Managed` 已不存在。游戏自带的 `BackUpThisFolder_ButDontShipItWithYourGame/Managed` 仅提供 AOT 参考。战斗代码在 `StreamingAssets/HotfixBaseline/pc/Project.Scripts.Runtime.dll.bytes`，本地基线 MVID 为 `6c1222c6-b703-404b-aeea-4c2b8068d9dd`。探针直接引用新版的 11 个成员，包含查找对局、取得可选卡、安装临时卡和回合控制。它不会验证运行时热更版本。

- `Project.Boot.AOT.dll` 的 `BootLoader.LoadHybridClrAssembliesAsync` 读取 `HotfixBootState.OrderedHotfixAssemblyNames`。本机名单只有 Project.Data.Runtime、Project.Scripts.Runtime、Project.ES3.Generated、Assembly-CSharp 和 RTSLTypeModel。
- `UGCManager.LoadLocalWorkshopItems` 扫描 `Project_Depersonal`，`SetSteamModActive` 遇到插件标签时返回 false。战斗程序集没有直接引用 `System.Reflection.Assembly.Load*`。这些证据尚未显示游戏为第三方托管插件留有公开加载入口。
- 工坊 2925170762 的扫描器依赖 BepInEx 与 BepInEx.Preloader 5.4.17，游戏目录仍指向该预加载器。[BepInEx 官方安装说明](https://docs.bepinex.dev/master/articles/user_guide/installation/unity_il2cpp.html)为 IL2CPP 单独提供测试构建。[HybridCLR 兼容提案](https://github.com/BepInEx/Il2CppInterop/pull/251)核查时处于 Open 状态，涉及热更后的类型识别和 Harmony 支持。安装普通 IL2CPP 构建后仍需独立验证这些能力及工坊扫描。

## 判断可用的条件

优先核对本机启动日志和实际加载的战斗程序集版本。再通过受支持的插件入口，在独立离线环境验证插件初始化、选招、结算和卸载。离线脚本返回的 `RuntimeTested` 始终为 false，实测结果由独立探针报告。不要替换游戏的热更文件或擅自调整工坊扫描器。
