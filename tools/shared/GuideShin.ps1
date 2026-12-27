# 两个向导分别编进自己的程序集。共享原始播放代码，不引用对方的 DLL。
Get-Item -LiteralPath "$PSScriptRoot/GuideShin.cs",
    "$PSScriptRoot/../../mods/自定义心/src/ShinPlayer.cs",
    "$PSScriptRoot/../../mods/自定义心/src/ShinSequence.cs"
