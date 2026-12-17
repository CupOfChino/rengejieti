#Requires -Version 7.2
# 在仓库根目录通过 Test-CurrentSuite.ps1 -ReuseBuild 后运行。
param(
    [Parameter(Mandatory)][string]$OutputDir,
    [string]$Game='E:/SteamLibrary/steamapps/common/Depersonalization',
    [string]$CecilPath='E:/SteamLibrary/steamapps/workshop/content/1477070/2925170762/BepInEx/core/Mono.Cecil.dll'
)
$ErrorActionPreference='Stop'
$repo=(Get-Item $PSScriptRoot).Parent.Parent.Parent.FullName
$mods='巴士战斗框架','多行动槽','可视化攻击目标','自定义心','跑团伙伴','自定义播放战斗背景和BGM','boss战 瓦伦希娜','里恩'
$relative='temp/可直接删除/正式版接口检查'
$current=& "$repo/mods/巴士战斗框架/IL2CPP/Resolve-GameCode.ps1" -Game $Game
$hot=Join-Path $current 'Project.Scripts.Runtime.dll.bytes'
$managed="$Game/Depersonalization-Release_BackUpThisFolder_ButDontShipItWithYourGame/Managed"
$hash=(Get-FileHash -LiteralPath $hot).Hash
[void][Reflection.Assembly]::LoadFrom($CecilPath)
$modules=@(
    [Mono.Cecil.ModuleDefinition]::ReadModule([IO.Path]::GetFullPath($hot))
    [Mono.Cecil.ModuleDefinition]::ReadModule([IO.Path]::GetFullPath("$managed/UnityEngine.UI.dll"))
    [Mono.Cecil.ModuleDefinition]::ReadModule([IO.Path]::GetFullPath("$repo/mods/巴士战斗框架/$relative/BusCombat.dll"))
)
try {
    $targets=[Collections.Generic.Dictionary[string,string]]::new([StringComparer]::Ordinal)
    $refs=[Collections.Generic.List[object]]::new()
    foreach($mod in $mods){
        $dir="$repo/mods/$mod/$relative"
        $proof=Get-Content -LiteralPath "$dir/编译依据.json" -Raw|ConvertFrom-Json -AsHashtable
        if($proof.Game -ne $hash){throw "$mod 基线过期"}
        foreach($entry in (Get-Content -LiteralPath "$dir/补丁检查.json" -Raw|ConvertFrom-Json)){
            if($entry.Status -eq '动态'){continue}
            if($entry.Status -ne '通过'){throw "$mod 离线检查未通过"}
            $sig=$entry.Signature
            if(!$targets.ContainsKey($sig)){
                $typeName=($entry.Target -split '::')[0]
                $decl=@(foreach($m in $modules){$type=$m.GetType($typeName);if($type){$type.Methods|Where-Object FullName -CEQ $sig}})
                if($decl.Count -ne 1){throw "无法唯一匹配 $sig"}
                $method=$decl[0]
                $targets.Add($sig,(@($method.Module.Name,$method.DeclaringType.Namespace,$method.DeclaringType.Name,
                    $method.Name,$method.Parameters.Count,$method.IsStatic,$method.MetadataToken.ToUInt32(),$sig) -join [char]9))
            }
            $refs.Add([PSCustomObject]@{Mod=$mod;Patch=$entry.Patch;Signature=$sig})
        }
    }
    [void][IO.Directory]::CreateDirectory($OutputDir)
    foreach($name in 'targets.tsv','refs.csv'){if(Test-Path -LiteralPath "$OutputDir/$name"){throw "请选择新目录，$name 已存在"}}
    [IO.File]::WriteAllLines("$OutputDir/targets.tsv",[string[]]$targets.Values,[Text.UTF8Encoding]::new($false))
    $refs|Export-Csv -LiteralPath "$OutputDir/refs.csv" -Encoding utf8
    "声明 $($refs.Count)，去重后 $($targets.Count)"
} finally {foreach($m in $modules){$m.Dispose()}}
