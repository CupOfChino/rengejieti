#Requires -Version 7.2
# 在独立进程加载实际配对代码，桩仅替换游戏对象、随机源和画面显示。
$ErrorActionPreference='Stop'
$src=Get-Content "$PSScriptRoot/../src/BattleClash.cs" -Raw
$src='#define DEP_CURRENT'+[Environment]::NewLine+$src
$rules=Get-Content "$PSScriptRoot/../src/CoinClash.cs" -Raw
$src+=[Environment]::NewLine+$rules.Substring($rules.IndexOf('namespace BusCombat'))
$src+=[Environment]::NewLine+(Get-Content "$PSScriptRoot/ClashFlowCases.cs" -Raw)
Add-Type -TypeDefinition $src -CompilerOptions '/warn:0'
[BusCombat.ClashFlowCases]::Run()
