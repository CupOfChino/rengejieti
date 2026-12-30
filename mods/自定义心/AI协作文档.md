# 自定义心协作手册

## 一、当前生效基线

4.0.2 官方内置加载器。工坊条目 3801085814 与巴士战斗框架 3854908953 配套。版本以[框架手册](../巴士战斗框架/IL2CPP/Workshop/README.md)为准。框架改动按[仓库协作规则](../../AGENTS.md)交接。优先核对本次游戏日志、正在使用的官方代码和运行包，再看源码及历史说明。

## 二、目录与入口

- [HeartMenu.cs](src/HeartMenu.cs) 拦截幕间时光。880901 编辑，880902 添加，880903 移除。入口表在 `Project_Depersonal/Assets/Resources/Config/Game/InterludeVacat`。
- 幕间编辑可选至多4项属性加成和2条附加效果，限额见 [HeartModel.cs](src/HeartModel.cs) 的 MaxExtraStats、MaxEffects。文案要同步幕间表、默认状态 880901、激活技艺 880904、HeartModel 自定义状态说明与 [XinText.cs](src/XinText.cs) 英文覆盖。
- [HeartEditorWindow.cs](src/HeartEditorWindow.cs) 管理开窗、草稿、保存与确认。[HeartStore.cs](src/HeartStore.cs) 读写 `XinEditor/hearts.cfg`。角色键为 RoleLibraryKey，旧档另有名称回退。
- [HeartVisualRoleKey.cs](src/HeartVisualRoleKey.cs) 查找幕间角色的外观键。[HeartVisualSettings.cs](src/HeartVisualSettings.cs) 独立读写 `XinEditor/visuals.cfg`。两份配置均在游戏的 LocalLow 目录。
- 编辑窗的两层 `RawImage` 走 UGUI 默认材质，`ShinPlayer.Layer.UploadPreview` 在当前色彩空间把预乘 RGB 除以透明度，保留半浮点高光。前后层夹住角色，网格在最上方。战斗使用独立的粒子材质与预乘混合。若预览已就绪却出现绿黑矩形，先查这两层是否误用了战斗材质。
- [编辑窗](src/HeartVisualPreview.cs) 和 [战斗挂载](src/HeartFxWidthFitter.cs) 共用 [ShinPlayer](src/ShinPlayer.cs) 与 [双层读帧器](src/ShinSequence.cs)。单机和[联机补丁](../巴士联机补丁/src/Live/LocalVisuals.cs) 都由 [ShinAttachment](src/ShinAttachment.cs) 挂载，仅读自定义心条目的 `Bus/ShinNative.bytes`。位置缺省为 (0, 0)，默认宽高 0.30。显式保存过的数值保持不变。
- 默认状态 880901 和动态心仍依赖 `xin_glow/idle`。保留透明的 `xin_mount` 及 1023 登记，跟随游戏状态创建、回收。心光在子节点补偿至角色脚点，相对角色排序 −1、+2。资源缺失时检查日志中的 `[Shin]`，不要删除状态或重置玩家配置。

- [维导心光](../../tools/shared/GuideShin.cs)复用 ShinPlayer 和 ShinSequence 的战斗绘制。改动共用源码或数据后检查拇指大厅及独立维吉尔。编译入口与打包边界见[框架手册](../巴士战斗框架/IL2CPP/Workshop/README.md#维吉尔本地开发候选)。
## 三、构建与验证

在仓库根目录按[框架打包流程](../巴士战斗框架/IL2CPP/Workshop/README.md#打包)生成七项候选。用 PowerShell 7 指定同批次的 `pack/items` 运行外观配置测试。

```powershell
pwsh -NoProfile -File ./mods/自定义心/tools/test_preview.ps1 -Items $items
pwsh -NoProfile -File ./mods/自定义心/tools/test_visuals.ps1 -Items $items
```

[预览检查](tools/test_preview.ps1)由框架的 `Test-Workshop.ps1 -Staging` 自动执行。它读取最终候选里的心插件，检查两层位置、UGUI 纹理上传与战斗材质调用。手动运行时可用 `-CecilPath` 指定构建引用中的 Mono.Cecil.dll。热更沿用正式包时，若出现绿色矩形，先比对实装 `XinEditor.dll.bytes` 与候选的哈希，重建配套宿主并验证最后选用的七项组合。普通主菜单验收不打开编辑窗。

外观配置测试使用实际工坊 DLL、当前生效的游戏程序集及临时配置。不开游戏，不读取玩家的心配置。该检查覆盖外观草稿、存读和角色键回退，画面需另测。可用 X 0.05、Y 0、宽高各 0.25 和 0.35 对照角色遮挡、透明边缘和金色高光，再单独调整宽高、调大偏移使画面超出边界，再关闭重开。

### 原版心光

- [预览](实验/原版心光/index.html)可切换人物、背景、前后层和旧版心光。首轮 180 帧，常驻时用额外 10 帧叠化尾段再接第 0067 帧。取消持续心光可核对完整起势。
- 正式构建直接使用 Git 中的 [ShinNative.bytes](实验/原版心光/ShinNative.bytes)。单机和联机共用同一份数据。丢失时从当前提交还原该文件，常规打包无需本机采集工程。
- 网页预览用的 `本机数据.js` 与预览图不入库。生成预览时，用 PowerShell 7.4 以上运行 `pwsh -NoProfile -File ./mods/自定义心/实验/原版心光/build.ps1 -Items $items`。传入包含里恩与瓦伦希娜两项调查员模型的目录，并准备本机采集工程和对照旧帧。旧帧可从提交 `d87310cb` 的 `mods/自定义心/Project_Depersonal/Assets/Resources/Texture/ExtraAnim/` 恢复到 `归档/旧版心焰/ExtraAnim/`。
- 仅在更新正式采集数据时加 `-KeepBytes`，它会覆盖仓库中的正式文件。先核对 `E:/lim/战斗特效试点/Shin/原版提取/Unity实测/README.md` 及双层工程。[封装器](实验/原版心光/ShinPack.cs)从浮点序列写入半浮点帧，逐帧比对原版合成轨。原点 (192,312)，48 像素/单位，预乘混合用 One / OneMinusSrcAlpha。采集为 Gamma，线性项目按黑底亮度换算。
- [打包](../巴士战斗框架/IL2CPP/Workshop/New-Workshop.ps1)仅分发 `ShinNative.bytes` 和游戏工程中的透明挂点，数据摘要见[结构检查](../巴士战斗框架/IL2CPP/Workshop/Test-Workshop.ps1)。原始资源、预览及[旧版 20 帧与配置](归档/旧版心焰/)不随自定义心上传。里恩独立构建和编辑器部分旧分镜仍引用归档。共享心光源码有变化时须一并检查联机补丁。
- 离线验收后，实机重点复核编辑窗重开、角色移动和转向、首次激活与再次挂载、移除状态、双端遮挡及场景调色。热更后验证技能 880904 的初次与重复初始化。

## 四、排查编辑入口

1. 确认本次启动日志中有 `[BusWorkshop] XinEditor 来自`、`[自定义心] 钩子已挂：Patch_InterludeVacation` 和框架启动时的 `errors=0 pending=0`。数据表能显示菜单，不能证明编辑回调已加载。
2. 热更后对照 `UIInterludePanel.OnClickEnterProject` 的实际调用及 `_onClickVacationMode` 的四参重载、参数名与返回类型。该入口由多个模组共用，需核对候选 `check/refs.csv` 和最终 `bind.tsv`。心编辑由前缀接管并返回已完成的 `Task<bool>`，原版后续幕间逻辑不会执行。
3. 已有特质时苏醒、沉睡均可编辑。无特质时会提示先添加，未选中调查员时不会打开。瓦伦希娜伙伴的预设心另有锁定。点不开时检查「幕间入口出错」「打开编辑窗失败」，记录调查员类型和发生步骤。排查时不要移除心或清空玩家配置。

