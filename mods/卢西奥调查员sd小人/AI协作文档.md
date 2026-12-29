# 卢西奥调查员 SD 小人

## 当前唯一生效基线

[mod.json](mod.json) 的独立模组 `cupofchino.LucioInvestigator` 在建卡列表登记「卢西奥」。建卡索引 886521，模型键 `lucio_investigator_v1`，贴图前缀 `lu_inv_886521_`。无强制前置，单装仅提供模型和动作。本地生成包在 `本地包/卢西奥调查员sd小人/`，不入 Git。[工坊 3861757738](https://steamcommunity.com/sharedfiles/filedetails/?id=3861757738) 已公开。单装和联动已离线验证，实机流程待复测。

启用[拇指接待战 3845388588](https://steamcommunity.com/sharedfiles/filedetails/?id=3845388588)及其前置后，职业「拇指子辈」886522 对所有模型可见，仅将建卡技能上限设为 90。同名遭遇 886523 仅卢西奥可选。三项选齐时，角色入库前把遭遇换成伙伴 885300 的 5 项永久特质（885321–885325），入本与读档补齐。进本穿戴巴勒莫剑、切斩刀、胸章、红领带、巴勒莫教材，教本和手牌骰放入背包。攻击使用伙伴手牌。

用[离线试走页](行走/卢西奥试走.html)和[离线试跑页](跑步/卢西奥试跑.html)切换连续动作、起停、横向移动和两种收步。用[半速踏步对照](跑步/踏步慢放对照.gif)右侧核对每次踏地时辫身和发梢的先后顺序。

| 动作 | 完整起停 | 动图 | 分解 |
| --- | --- | --- | --- |
| 行走 | [试走视频](行走/卢西奥行走.mp4) | [行走](行走/卢西奥行走.gif) | [步态分解](行走/步态分解.png) |
| 跑步 | [试跑视频](跑步/卢西奥试跑.mp4) | [连续冲刺](跑步/卢西奥试跑.gif) | [八张跑姿](跑步/八张跑姿.png) |

- 待机沿用伙伴背手站姿。起步时放开长辫，近手扶鞘，另一只手绕过袖口搭上刀柄。走路时腰部带动胸肩微前倾，头部随肩起伏。长辫贴肩垂在刀鞘后方，发梢在小腿后轻摆。收步时近手先离鞘，接住辫子再把它带回腰后。用[半速特写](行走/收步拢辫慢放.gif)核对手掌和发梢的时序。
- 原画和默认预览朝左。打包时帧图与脚底锚点一起翻转，头像保留原方向。普通近战与空手用 `skill1_4` 直刺，射击不套用。待机用伙伴呼吸，闪避、格挡、受击、倒地用伙伴对应姿势。
- 行走按 30 fps 制作，`walk_start` 用 21 帧接 `walk` 第 0 帧。每周期 34 帧，循环末帧和首帧重合。远脚在前的第 0 帧接 `walk_stop`，近脚在前的第 17 帧接 `walk_stop_alt`。收步各 24 帧后回 `idle`。
- 跑步沿用伙伴的前倾扶刀冲刺原画。与里恩、瓦伦希娜一样，`run` 每秒 24 帧、左右各一步，每步蹬伸 6 帧，回收、换脚和发力各 2 帧。第 24 帧只闭合曲线，播放时取第 0 至 23 帧。

## 目录与入口地图

| 内容 | 入口 |
| --- | --- |
| 独立包 | [入口](LucioInvestigator.cs)处理建卡、头像、模型请求和动作衔接。[帧表](frames.cjs)以 120 Hz 写入 animation.bytes，原始锚点依据接待战 resource/lucio-shows.json 的 poses。只打包 mod.json、LucioInvestigator.dll、animation.bytes 与 frames。 |
| 伙伴联动 | [Reception.cs](Reception.cs) 负责建卡、换模型清理、初始特质与专属动作。以接待战 PartnerData/885300.txt 的 Specialist.Ids 为准。[ValennaPlugin](../boss战%20瓦伦希娜/src/ValennaPlugin.cs) 提供 LucioInvestigatorAvailable 与 PrepareLucioInvestigator，[LucioKit](../boss战%20瓦伦希娜/src/LucioKit.cs) 负责装备，[LucioShows](../boss战%20瓦伦希娜/src/LucioShows.cs) 识别战斗身份并绑定 885301–885306。`RegisterOptions` 按当前语言填写中英文说明，职业与遭遇保留按钮原名。 |
| 工坊 | [中文](工坊/model.zh.txt)和[英文](工坊/model.en.txt)简介与标题、更新说明同目录。封面用[解鹿准备帧](../boss战%20瓦伦希娜/Project_Depersonal/Assets/Resources/Texture/Charator/lucio_partner_model/lucio_pose_ready_breath_00.png)，在上传时单独指定。接待战代码变动须与巴士框架同步核验清单。模型不绑定强制前置。 |
| 头像和战斗 | [头像](原画/portrait.png)取自接待战 HeadIcon/lucio_partner_portrait.png。[呼吸](原画/待机)和[战斗](原画/战斗)取自 Charator/lucio_partner_model。待机第 0 格沿用原画/idle.png。 |
| 独立素材 | [原画](原画)中的 thumb_disciple 图集、骨架和贴图来自瓦伦希娜接待战的 valencina_ref/spine/1306_* 和 resource/卢西奥。先看伙伴 idle.png 核对比例与站姿。重建无需读取其他模组。 |
| 分件与动画 | [分件](行走/分件.cjs)拆原袖、裤管和鞋，补手套与内侧轮廓。[步态](行走/步态.cjs)控制重心、脚底支点、握刀和跟随。[骨架读取](行走/骨架读取.cjs)仅采样本工程使用的轨道。 |
| 可编辑工程 | [Lucio.spine](行走/源工程/Lucio.spine)、[Lucio.json](行走/源工程/Lucio.json) 与 [images](行走/源工程/images) 配套保存。Spine 3.8.75 打开 .spine 即可。 |
| 导出和预览 | [导出工程](行走/导出工程.cjs)检查接缝、网格、支撑脚和握刀位置。[生成试走](行走/生成试走.cjs)校验回读骨架并从[模板](行走/试走模板.html)生成单文件预览。 |
| 冲刺原画与分件 | [move.png](原画/move.png)取自接待战 lucio_partner_model/lucio_pose_move.png。服色、头发、握刀和蹬伸轮廓以这张图为准。[造型](跑步/造型.cjs)补齐两侧裤腿、鞋、剑鞘与袖口。[步态](跑步/步态.cjs)控制换图、承重和发梢跟随。 |
| 跑步工程 | [LucioRun.spine](跑步/源工程/LucioRun.spine)、[LucioRun.json](跑步/源工程/LucioRun.json) 与 [images](跑步/源工程/images) 配套，内含连续跑步。起停由[起收步](跑步/起收步.cjs)和[生成试跑](跑步/生成试跑.cjs)调用行走骨架拼接。 |
| 试跑核对 | [读取](跑步/读取.cjs)按帧选双腿附件再采样。[检查](跑步/检查.cjs)对比回读结果、网格、图层、接地和循环。[试跑模板](跑步/试跑模板.html)显示 24 fps 预览。 |
| 冲刺长辫 | [辫梢](跑步/辫梢.cjs)沿原图中回勾的发丝布置截面，把两绺发尖在网格中分别展开。跑步脚本的 follow 从重心轨道 lift 取样，braid 和 ripple 控制各节起伏与延迟。long_lock 与 short_lock 控制两绺收尖的时间差。 |

## 高频构建与验证流程

从模组目录用 PowerShell 7 运行[构建](build.ps1)和[独立加载检查](verify.ps1)。输出目录必须尚不存在。已有本地包时先在 temp 下生成新版，确认后再替换。构建读取当前游戏热更库与仓库 tools-external 下的 .NET 及 Unity 引用，运行包无需开发工具。

```powershell
$out = "temp/模型-$(Get-Date -Format yyyyMMdd-HHmmss)/卢西奥调查员sd小人"
./build.ps1 -Output $out
pwsh -NoProfile -File ./verify.ps1 -Package $out
```

离线检查使用游戏加载器验证清单、头像、动作、近战分流及模拟接待战的 16 种建卡组合。加 `-ReceptionItems <含工坊编号的目录>` 核对配套接待战的身份、满槽选位和专属动作。测试未发布代码时可另传 `-ReceptionAssembly <游戏侧 ValennaBattle.dll>` 和 `-ReceptionConfig <接待战 Config/Game 目录>`。实机复查职业、遭遇、入本配装与背包、读档、攻击手牌及朝向。

在本目录用 PowerShell 7、带 pngjs 和 @napi-rs/canvas 的 Node、Spine 3.8.75 与 FFmpeg。若 FFmpeg 未加入 PATH，将 `$env:FFMPEG` 指向可执行文件。每次用新的空目录，按顺序运行。

```powershell
$spine = 'E:\Spine3.8.75最终修正优化版\Spine.com'
$work = (New-Item -ItemType Directory -Path "temp/试走-$(Get-Date -Format yyyyMMdd-HHmmss)").FullName
node 行走/导出工程.cjs "$work/工程"
& $spine -i "$work/工程/Lucio.json" -o "$work/工程/Lucio.spine" -r Lucio
& $spine -i "$work/工程/Lucio.spine" -o "$work/回读" -e "行走/回读设置.json"
node 行走/生成试走.cjs "$work/预览" "$work/回读/Lucio.json"
```

单独重建跑步时沿用上方的 `$spine`。

```powershell
$work = (New-Item -ItemType Directory -Path "temp/试跑-$(Get-Date -Format yyyyMMdd-HHmmss)").FullName
node 跑步/步态.cjs "$work/工程"
& $spine -i "$work/工程/LucioRun.json" -o "$work/工程/LucioRun.spine" -r LucioRun
& $spine -i "$work/工程/LucioRun.spine" -o "$work/回读" -e "行走/回读设置.json"
node 跑步/检查.cjs "$work/工程" "$work/回读/LucioRun.json"
node 跑步/生成试跑.cjs "$work/预览" "$work/工程" "$work/回读/LucioRun.json"
```

快速检查可运行 `node 行走/导出工程.cjs` 和 `node 跑步/检查.cjs`。后者默认读现有跑步工程，改动跑姿脚本后需重新导出。更新正式文件之前先备份，确认新工程与预览正常再整套替换，最后清理本次临时目录。

## 关键避坑点

- 旧版接待战没有卢西奥专用接口，不能只检查瓦伦希娜的 InvestigatorAvailable。确认身份时同时检查模型、职业和首尾两项初始特质。战斗只借用 lucio_ 专属动作，保留独立模型的走跑和头像。自建卡跳过预设伙伴的意志迁移和神话栏修复。

- 原生动画按 0.1 秒间隔播放，帧表时值除以 12 得 ShowCount。起步用远脚，游戏包的行走收步用远脚、跑步收步用近脚。交互页可单独切换两种收步。
- 冲刺每踏一步，长辫起伏一次。身体压到最低后，辫身中段晚约 2 格、长发尖晚约 4 格到达最低点。检查脚本从第 8、20 格两次着地分别测量，第二步跨越循环边界。调过延迟后，复查起收步脚本的 hair_1、hair_4 和 hair_6 能否接住相应高度。
- 冲刺拉直发尾时保留两绺的分叉和少量回弯。网格边缘按轮廓存储，内点随后写入。不要按原图横坐标硬拉回勾部分，否则两绺发尖会交叠。

- 原图集采用预乘透明度，导出独立图片只解除一次预乘。旧网格按骨骼索引存权重，新增骨骼应追加，避免重排。
- 腰刀的 body_6 和背剑的 body_7 分开驱动。手套位置跟腰刀，远手出袖和越过刀柄分两次切图层。检查起步和收步时注意袖口、腕部和刀柄遮挡。
- 行走时 body_3 保持在原领口，避免单独平移头部造成缩颈。步态脚本的 ponytail 控制九节辫子，sweep 管各节角度，inward 管内收，hair_4 只继承位移，hair_9 保留双轴缩放。
- 辫子与刀鞘在画面上应有交叠。导出脚本检查所有动作中 hair 位于 wep 和 wep2 后方，稳定行走时逐帧检查两者有实色交叠且发梢伸出鞘下。改图层后复查[垂落对照](行走/辫尾垂落对照.gif)右侧轮廓。
- 两种收步共用步态脚本的 gather 和 gatherWeight。以第 0 帧为起点，第 4 帧后近手离鞘，第 10 帧握住 hair_5，第 12 帧后带辫前收，发尾逐节跟随。接触时 near_glove 在 hair 前、wep2 后。手掌松开前跟随第五节的位置，导出脚本检查手套与辫子的实际相交、移动方向和遮挡顺序。
- 动画原地播放。行走预览的地面位移每周期 203 个画面像素。试跑用每步 488 像素的标尺模拟位移，地面随承重脚推进。更改步距要同步确认预览刻度。
- 试跑先借行走起步放辫握刀，再压身 5 格，从第 20 格接入冲刺。近脚从第 8、9 格收步，远脚用第 20、21 格，起身后接同侧行走收步。压身复用行走的 plant 固定鞋底，握刀坐标需扣除导出后的手腕、手套设置姿势。
- 脚本重建读取原画和步态参数，手调过的 .spine 不会自动同步到脚本。保留手改工程，再决定如何合并。

## 历史对照

[半速发尾对照](跑步/辫梢慢放对照.gif)保留了拉直发尾前后的造型。常规重建不会更新对照动图。

[长辫内收对照](行走/长辫内收对照.gif)保留辫子悬在腰刀上方的旧版，[头肩与长辫对照](行走/头肩与长辫对照.gif)保留更早的头肩调整。对照动图单独留存，重新生成试走时不会更新。
