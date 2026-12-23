#Requires -Version 7.2
# 独立进程运行，避免与房间模拟或游戏 DLL 中的 Unity 类型混用。
$ErrorActionPreference='Stop'
$base=[IO.Path]::GetFullPath("$PSScriptRoot/../..")
$impl=@('MediaSync','Profiles','Protocol','Session','Room','Live/Playback') |
    ForEach-Object { Join-Path $base "src/$_.cs" }
$impl+=(Get-ChildItem -LiteralPath $PSScriptRoot -File -Filter '*.cs').FullName
Add-Type -Path $impl
"播放控制离线断言通过 $([PlaybackTests]::Run()) 项，未使用真实音视频设备。"
