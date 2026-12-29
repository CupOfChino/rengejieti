# 更好的法术特效 · AI 协作手册

## 当前唯一生效基线

- 2.0.0 独立本地包 是全量验收基线。官方代码模组 `cupofchino.BetterSpellVfx`，Windows 单机 4.0.2。无表覆盖、无新增游戏 ID，不依赖巴士框架。不改游戏目录、共享加载器和原版判定，联机保留原生演出。
- 视觉以 [重制设计方案](法术特效重制设计方案.md) 第三至五节和 [全量离线剧场](特效预览/全量验收/法术剧场.html) 为准。第二版定稿 19，第三版定稿 14、16、6、23。五招绘制模块锁定。修改公共绘制逻辑后用 Locked.cjs 核对历史剧场。
- 原版法术 1 至 34，缺 4、20。含剧情法术 27、29、32、33、34。法术栏为 32 种法术加 2 段衍生，其中塔罗四结果分列，共 37 段。另有 33 种状态。网页不访问游戏或网络。
- 机制参考依次看当前日志、LocalLow/MeowNature/Depersonalization-Release 下热更状态与实际资源、游戏安装的 `Depersonalization-Release_Data/StreamingAssets/Game/Magic` 及 `Game/Buff`、模拟回归。卡面看 SpritePathReference.Key 与本地 magiccard 包，勿随独立包分发原版资源。

## 目录与入口地图

- `tools/proof/Stage.js` 集中定义 Sheet、Spells、动作时钟、顿点、分镜与共享绘制函数。标号从 F000 起，命中时 f 暂停，phase 推进细节。小招以 96 帧为主，18 的 72 帧映射到同一设计时钟。八拍按 marks，连续八帧取 hit−2 至 hit+5。
- Pressure / Stellar / Malice / Veil / Eclipse 为五招定稿。Wither 负责枯萎，Vermilion 负责赤印与 120，Nightmare / Ember 负责两种召唤。Tarot 负责四张牌与状态共用纹章。Dirge 包含痛苦之歌及精神诅咒，Sanctum 包含石阵与守护，Omen 管血肉、锋刃和预兆。Auras.js 按四组绘制状态，基准中心 (640,436)，露出面部与动作。
- `tools/proof/Baker.cjs` 以同一组 JS 矢量函数分景烘焙。正式导出不加载 hall 或 figures。法术按 832×468、60 Hz、前后两层，状态按 320×320、30 Hz、两秒循环。每个 BSV2 帧包存小端时钟、偏移表及逐帧独立的原始 Deflate RGBA。空层用相同的起止偏移表示。修改矢量后必须同时更新 resource、剧场和分镜。
- `src/Entry.cs` 通过 IProjectXModWithContext、原生任务与九个 ModHooks 识别施法、伤害、演出节点和状态。HookTiming.cs 存原始时钟及事件键。Stage.cs 按当前镜头与角色投影，映射独立前后景，真实精灵副本只作叠影。FramePack.cs 随用随读，避免预载整包，同一状态多人共用帧纹理。切换场景或卸载时释放材质、网格和文件句柄。
- `src/StatusTracker.cs` 用实际 GetTargets、Run、OnAction 跟踪持有者和 SourceKey。仅恢复法术专属的 25 种状态。8 种通用状态须有来源。非 OverlyLayer 状态层数可为 0。只在实际层数失效或角色离场后清理。
- 编号 120 指赤印的独立伤害，130 为惑心负面演出。塔罗 32、3201～3203 对应 1055～1058。状态资源键为 2000 加 Buff 编号，石阵守护另有 4101～4105 五种减层显示，满层为 3059。共 75 个资源。内部编号不写入游戏表。
- `tools/proof/Review.cjs` 生成法术总览、四组状态全景、分镜及缩略图。Package.cjs 从 Theatre.html、源脚本、示意角色与缩略图生成独立网页。验收件均在 [全量验收](特效预览/全量验收/)。

## 高频构建与验证

正式帧包位于 [resource](resource/)，使用 Git LFS 保存。首次检出后在仓库根目录运行 `git lfs pull --include="mods/更好的法术特效/resource/*.bfx"`，确认 75 个文件均已下载。进入本模组目录用 PowerShell 7 串行执行以下命令。已有帧包时直接构建，无需安装 Node 或图形开发工具。

```powershell
./build.ps1
./verify.ps1
pwsh -NoProfile -File ./tools/tests/Test-Hooks.ps1
pwsh -NoProfile -File ./tools/tests/Test-Loader.ps1
pwsh -NoProfile -File ./tools/tests/Test-Packs.ps1
```

- build 使用本机生效的热更程序集和仓库 tools-external 的 UnityApi、Roslyn。先构建候选，再校验、替换。verify 复核入口、依赖、文件哈希和全部资源索引。Test-Packs 用正式 C# 解压器逐帧读取。模拟宿主与加载器测试不覆盖 Unity 相机、精灵排序或实机性能。
- 改演出前，先把已有源码、将重做的同名帧包和预览备份到本模组 temp。Baker 会拒绝覆盖同名资源。局部烘焙时将 all 替换为对应的一个或多个资源编号，石阵使用 3059 同时更新六档。没有旧封面和缩略图缓存时先全量运行 Review，之后可带编号局部重做。最后重新构建和验证。

```powershell
$env:RAYON_NUM_THREADS='1'
$env:UV_THREADPOOL_SIZE='1'
npm install --prefix ./temp/full --ignore-scripts --no-audit --no-fund @napi-rs/canvas@1.2.1
node --expose-gc --max-old-space-size=160 tools/proof/Baker.cjs all
node --expose-gc tools/proof/Review.cjs
node tools/proof/Package.cjs
node --expose-gc tools/proof/Locked.cjs
node tools/proof/Browser.cjs
```

## 关键避坑点

- 同一行动可多次施法。用实际命中名单排除闪避，追加召唤的 self 是新角色。状态 120 可脱离施法任务。30 的正负分支由不同原版视觉键决定，不能在开场预判。32 共用同一视觉键，先读本次 BuffChangeOption 的实际牌，再按目标已经持有的状态兜底。
- 不改检查、时长、伤害或状态。缺少镜头、角色或资源时放行原版。离线替身的击退和灵体位移只供审片，真实动作由游戏驱动。合成折光、遮罩及叠加顺序在不同镜头和角色上可能有差异。实战重点检查多目标、闪避、前排献祭、角色切换、填满召唤位、探索、同时多状态与低帧率。
- 正式包只取 mod.json、BetterSpellVfx.dll、resource/*.bfx。工具、原画、剧场、测试源与临时备份均不进入包。测试和编码保持串行，帧缓冲分批释放。
