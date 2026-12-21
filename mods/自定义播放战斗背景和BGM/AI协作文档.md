# 自定义播放战斗背景和BGM · AI 协作文档

## 一、当前唯一生效基线

游戏 4.0.1 的官方加载入口。条目 `3810876729` 通过巴士战斗框架 `3854908953` 加载。本地源码使用 `BusCombat.BattleMedia`，与框架配套验证。旧接口检查库和旧订阅包不能验证新入口。并行开发先读仓库 [模组规则](../../AGENTS.md) 和 [框架协作说明](../巴士战斗框架/AI协作文档.md)。

## 二、目录与入口地图

- [接口文档](接口文档.md) 面向模组作者。[DomainApiRuntime.cs](src/DomainApiRuntime.cs) 负责外部注册、请求方标识与行动绑定。[DomainBattle.cs](src/DomainBattle.cs) 负责战斗触发、场景切换和退出清理。
- [DomainEffects.cs](src/DomainEffects.cs) 结算领域状态和每轮效果。[DomainPresentation.cs](src/DomainPresentation.cs) 控制展开文字和音效。玩家配置读写见 [DomainStore.cs](src/DomainStore.cs)，玩家的本地媒体不打包。
- [BattleBgLayer.cs](src/BattleBgLayer.cs) 管理背景层及视频协程。[BattleBgm.cs](src/BattleBgm.cs) 管理加载、静音和原曲恢复。演出保护规则由框架 [BattleMedia.cs](../巴士战斗框架/src/BattleMedia.cs) 提供。

## 三、高频构建与验证流程

- 在仓库根目录运行 `pwsh -NoProfile -File "./mods/巴士战斗框架/tests/Test-BattleMedia.ps1"`。该[离线测试](../巴士战斗框架/tests/Test-BattleMedia.ps1) 使用模拟音源和可控协程，覆盖领域结算入口、播放权限、迟到的请求、退战与重开。
- 正式验收按框架手册串行检查框架、自定义背景、依赖它的角色，再统一生成与验证工坊包。游戏热更后重查五库。不得把单独编译的 DLL 塞进旧的工坊清单。
- 实机验收先测普通战斗的开战领域与手动换景，再测里恩屋顶、瓦伦希娜完整及直接接待。携带会自动展开的领域，在演出中主动展开并重开战斗，核对音乐、视频、领域效果与下一场普通战斗。

## 四、关键避坑点

- 玩家领域没有演出方标识。外部领域用注册时的 `requester`，停止和注销也要透传。保护只限制媒体，不得提前返回而跳过 `DomainEffects.ApplyOnOpen`。同一领域再次请求时仅补被挡住的媒体，不重复发状态。
- 开战前持有者可能先播音乐。记录原曲不能占用受保护战斗的首次自动展开机会。重开时不能把自定义曲目键或视频静音键当作游戏原曲。
- 申请保护时撤掉其他方的背景层，作废尚未加载完的歌曲和旧曲结束后的自动恢复。旧请求完成时只释放自己的资源，不能清除新请求。退出或重开清理本地播放状态，框架负责战斗句柄。
