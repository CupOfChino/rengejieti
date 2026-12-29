# 瓦伦希娜调查员sd小人

## 当前唯一生效基线

- [瓦伦希娜调查员 SD 小人 3861135846](https://steamcommunity.com/sharedfiles/filedetails/?id=3861135846) 可独立订阅，无强制前置。工坊包内含对应编号的 `Uploader`，封面取 `frames/rest_0.png`。从 Git 检出后按下方流程运行 [build.ps1](build.ps1)，生成 mod.json、ValennaInvestigator.dll、animation.bytes 和 frames。单装即可建卡走跑，普通近战与空手用 [skill1_4.png](原画/skill1_4.png)，射击不登记刀姿。
- 模型列表显示「瓦伦希娜」，建卡索引 886511，存档模型键 `valenna_investigator_v1`，资源前缀 `va_inv_886511_`。本机已撤下游戏目录的 `Mods/ValennaInvestigator` 开发版挂载。工坊版和本地版共用 `cupofchino.ValennaInvestigator`，同时只能启用一份。
- 配套接待战加载成功后开放职业「拇指父辈」886512，建卡技能上限 90。仅此模型显示同名遭遇 886513。模型、职业和遭遇齐全时，入库前用正式伙伴的 9 项永久初始特质替换遭遇，入本和读档查漏。装备和战斗逻辑由接待战提供。
- [试跑页](本地包/瓦伦希娜试跑.html) 读取同级模型目录里的成品帧。新检出时用下方生成试跑命令在新包旁生成预览页，支持连续冲刺、起收步、行走和基础战斗反应。[八张跑姿](本地包/八张跑姿.png) 按每个动作第一格排版。行走采用稳头、修前襟版。跑步采用里恩第五版节奏与加大长发、披风后摆的造型。

## 目录与入口地图

| 用途 | 入口 |
| --- | --- |
| 注册和卸载 | [mod.json](mod.json)、[ValennaInvestigator.cs](ValennaInvestigator.cs)。只走原生 ModHooks，头像同时处理 HasRes 预检和 GetRes。模型过渡检查当前动作与票号，避免异步回调打断后续动作。 |
| 可选联动 | [Reception.cs](Reception.cs) 检查 [接待战入口](../boss战%20瓦伦希娜/src/ValennaPlugin.cs) 的 InvestigatorAvailable。职业、遭遇与存档转换在模型侧，装备与战斗身份在接待战侧。只复制伙伴模型的 valenna_* 专属动作，保留独立步态。`RegisterOptions` 按当前语言填写中英文说明，职业与遭遇保留按钮原名。 |
| 源素材 | [原画](原画) 取自作者本机瓦伦希娜接待战。冲步用 [mov.png](原画/mov.png)，待机行走图集在 [thumb_father](原画/thumb_father)。战斗姿势支点参考接待战的 src/ValennaPoses.cs，本包已独立保存需要的素材。 |
| 走路 | [行走工程](行走/源工程/Valencina.spine)、[步态](行走/步态.cjs)、[单独试走](行走/瓦伦希娜试走.html)。脚底定位和膝盖由 plant 求解，头部竖直缓冲需投影到倾斜的胸骨局部轴。 |
| 跑步 | [冲刺工程](跑步/源工程/ValencinaRun.spine)、[分件与腿形](跑步/造型.cjs)、[骨架和节奏](跑步/步态.cjs)、[长发披风对照](本地包/长发披风对照.mp4)。两腿独立换姿。长发 mane 在手臂后单独成层，用 hair、tips、wisp 逐段带动，帽檐与雪茄保持稳定。金边前襟由 coat、edge 控制，里衬 tail 按离腰部的距离分配权重，向后扬起时检查网格翻折。 |
| 装包 | [frames.cjs](frames.cjs) 读取两个源工程的 JSON。跑步读取同级 images，行走用本包原画图集。构建用 [build.ps1](build.ps1)，隔离验证用 [verify.ps1](verify.ps1)。 |

## 高频构建与验证流程

在本目录用 PowerShell 7、带 pngjs 和 @napi-rs/canvas 的 Node、仓库内 dotnet、本机游戏库。试跑预览另需 FFMPEG 环境变量或 PATH 中的 ffmpeg。输出选用空的新路径。

```powershell
node 行走/导出工程.cjs
node 跑步/检查.cjs
& .\build.ps1 -Output '.\temp\自查\瓦伦希娜调查员sd小人'
pwsh -NoProfile -File .\verify.ps1 -Package '.\temp\自查\瓦伦希娜调查员sd小人'
node 跑步/生成试跑.cjs '.\temp\自查\瓦伦希娜调查员sd小人'
```

- 改腿形或骨架脚本后，先运行 `node 跑步/步态.cjs temp/新跑姿`。用 Spine 3.8.75 从新目录的 ValencinaRun.json 导入同名项目，保留相邻 images。导出 JSON 到另一目录，运行 `node 跑步/检查.cjs temp/新跑姿 temp/回读/ValencinaRun.json`，验证插槽、脚底、网格与循环后一起更新跑步/源工程的 .json、.spine 和 images。手调过的 Spine 工程先备份，脚本不会反向读取手调参数。
- 走路改动后运行 `node 行走/导出工程.cjs temp/新走姿`，导入和回读 Valencina.json，再运行 `node 行走/生成试走.cjs temp/试走预览 temp/行走回读/Valencina.json`。行走和跑步的试演文件均需主动重新生成。
- 验证脚本在单独的 pwsh 中把 Unity 的日志、路径和 JSON 调用接到内存替身，实际调用本机 RuntimeModLoader，检查模型登记、时值、建卡去重、头像和卸载。不会启动游戏或读取存档。

## 关键避坑点

- 原生加载器的内部测试参数会随热更变化。代码 369 的 CollectModPackageDirectory 增加 preview，ActivateLoadedAssemblies 增加 stopOnPatchFailure。单机工坊离线验收两者均传 false。参数数量异常时先核对 verify.ps1 与本机签名，独立模型本身仍走 IProjectXMod。
- 待机、战斗待机和特殊待机都采用伙伴的 24 帧呼吸，3 秒一轮。首帧为原画/idle_#596.png，其余在原画/待机。预知眼闪避沿用伙伴的循环时序，改用调查员朝右的 evade。接待战 ValennaAppearance.MirroredPoses 负责眼睛和剑鞘的镜像挂点，不能再翻转整个人物。
- 本机的 `本地包/瓦伦希娜调查员sd小人` 保留旧试测版，不入 Git。发布时核对工坊成品的 24 张 `rest_*.png` 和动作表，再以 `verify.ps1 -Package` 复验。勿直接上传旧试测目录。
- 原生 OnAttack 可能共用 attack。按当前行动和检定武器分流，空手技能与 brawl 允许刀姿，射击、施法及未知动作不触发。联动角色由接待战的技能演出接管。
- 验证联动时给 verify.ps1 增加 -ReceptionItems 参数，传入包含 3845388588、3854908953 和 3810876729 的条目父目录。测试在内存模拟框架注册，实机仍需检查装备换槽、手牌、预知眼和特殊技能演出。接待战代码更新要使用配套框架清单，模型独立打包。

- 运行时计时表每秒 120 格，ShowCount 按原生 0.1 秒除以 12。行走 30 fps 每帧 4 格，首步接 walk 第 17 帧，循环 34 帧，默认收步用 walk_stop_alt。跑步 24 fps 每帧 5 格，左右脚相差 12 帧，蹬伸、回收、换脚、发力各占 6、2、2、2 帧。换脚时前掌向前折平，后跟抬起。
- 原图朝左，包内角色帧和横向锚点同时翻到朝右，头像不翻。试跑页默认按原画朝向展示。不要打包源码目录或直接挂载工作区根目录。预览页移动时需带上相邻模型包。
- 先按用户确认的姿势与原画核对轮廓和层级，再用同级里恩调查员模型作步频及接口参考。只在本模组目录维护，避免覆盖接待战工程。
