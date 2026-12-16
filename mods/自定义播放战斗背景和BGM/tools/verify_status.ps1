param([switch]$Installed, [string]$Workshop='E:\SteamLibrary\steamapps\workshop\content\1477070', [switch]$IncludeLegacyRien)
# 从各自插件和数据包读取，不启动游戏，也不更改游戏数据。
$ErrorActionPreference='Stop'
$bg=Split-Path -Parent $PSScriptRoot
$mods=Split-Path -Parent $bg
$val=Join-Path $mods 'boss战 瓦伦希娜'
$rien=Join-Path $mods '里恩'
if ($Installed) {
    $bg=Join-Path $Workshop '3810876729'
    $val=Join-Path $Workshop '3845388588'
    $rien=Join-Path $Workshop '3031614456'
}
$ids=885131,885132,885133,885134,885148,885153,885205,885333,885336,885337,885339
$root='Project_Depersonal/Assets/Resources'
function Get-BattleIconMap([string]$folder){
    $raw=Get-Content -LiteralPath "$folder/$root/Config/InternalConfigure.txt" -Raw -Encoding UTF8
    $data=($raw -replace '([{,]\s*)(\d+)(?=\s*:)', '$1"$2"')|ConvertFrom-Json -AsHashtable -Depth 100
    $data.ResourceReferenceConfigure.value.ResourceMap['1007']
}
function Confirm-StatusPlugin([string]$plugin,[bool]$provider) {
    $reader=[Mono.Cecil.ReaderParameters]::new()
    $resolver=[Mono.Cecil.DefaultAssemblyResolver]::new()
    $resolver.AddSearchDirectory("$Workshop/2925170762/BepInEx/core")
    $reader.AssemblyResolver=$resolver
    $asm=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($plugin,$reader)
    try {
        $attrs=$asm.MainModule.Types.CustomAttributes | Where-Object { $_.AttributeType.FullName -eq 'BepInEx.BepInPlugin' }
        $deps=@($asm.MainModule.Types.CustomAttributes | Where-Object { $_.AttributeType.FullName -eq 'BepInEx.BepInDependency' })
        $id='codex.depersonal.custombattlebg'
        if ($provider) {
            if ($attrs.ConstructorArguments[0].Value -ne $id -or [version]$attrs.ConstructorArguments[2].Value -lt [version]'0.3.0') { throw "前置版本不符 $plugin" }
            # 同时核对编译后异步方法的 MoveNext，防止仍按外部状态表读层、分发引爆。
            $foreignIds=686122775,68612299,68614495,68612256
            $tremor=$asm.MainModule.GetType('CustomBattleBg.Status.Tremor')
            if (!$tremor) { throw "缺少震颤结算 $plugin" }
            foreach ($type in $asm.MainModule.GetTypes()) {
                if ($type.Namespace -ne 'CustomBattleBg.Status' -and !$type.FullName.StartsWith('CustomBattleBg.Status.')) {continue}
                foreach ($field in $type.Fields) {
                    if ($field.HasConstant -and $field.Constant -is [int] -and $field.Constant -in $foreignIds) {
                        throw "仍有外部震颤常量 $($field.FullName)"
                    }
                }
                foreach ($method in $type.Methods) {
                    if (!$method.HasBody) {continue}
                    foreach ($op in $method.Body.Instructions) {
                        if ($op.OpCode.Code -eq [Mono.Cecil.Cil.Code]::Ldc_I4 -and $op.Operand -in $foreignIds) {
                            throw "仍有外部震颤引用 $($method.FullName)"
                        }
                    }
                }
            }
            foreach ($key in 'localization.json','stagger_nib.png','stagger_badge.png','tremor_burst_icon.png','scorch_burst_icon.png'){
                if ("CustomBattleBg.Status.$key" -notin $asm.MainModule.Resources.Name){throw "共享资源缺失 $key"}
            }
            if ($asm.MainModule.AssemblyReferences.Name -match 'RienPartner|ValennaBattle') {throw '前置反向依赖角色'}
        } else {
            $bgdeps=@($deps | Where-Object { $_.ConstructorArguments[0].Value -eq $id })
            if ($bgdeps.Count -ne 1 -or $bgdeps[0].ConstructorArguments[1].Value -ne '0.3.0'){throw "缺少版本依赖 $plugin"}
            if ($asm.MainModule.AssemblyReferences.Name -match 'RienPartner|ValennaBattle') {throw "角色之间存在硬引用 $plugin"}
            if ($asm.MainModule.Types.FullName -match '\.(ValennaTremor|ValennaDomainDamage|CriticalDamageNumbers|BurstHitNumbers)$'){throw "角色仍含旧的通用实现 $plugin"}
        }
        Write-Output "$($attrs.ConstructorArguments[0].Value) $($attrs.ConstructorArguments[2].Value)"
    } finally { $asm.Dispose(); $resolver.Dispose() }
}
if (!('Mono.Cecil.AssemblyDefinition' -as [type])) {Add-Type -Path "$Workshop/2925170762/BepInEx/core/Mono.Cecil.dll"}
Confirm-StatusPlugin "$bg/plugins/CustomBattleBg.dll" $true
Confirm-StatusPlugin "$val/plugins/ValennaBattle.dll" $false
# 里恩 0.5.0 已改用巴士。仅核对仍依赖此前置的旧版时才加入里恩组合。
if ($IncludeLegacyRien) { Confirm-StatusPlugin "$rien/plugins/RienPartner.dll" $false }
$defs=@(Get-BattleIconMap $bg)
if(!(Test-Path -LiteralPath "$bg/resource/status/tremor.ogg" -PathType Leaf)){throw '缺少独立引爆音效'}
$assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$bg/plugins/CustomBattleBg.dll")
try {
    $entry=$assembly.MainModule.Resources | Where-Object Name -eq 'CustomBattleBg.Status.localization.json'
    $dictionary=[Text.Encoding]::UTF8.GetString($entry.GetResourceData()) | ConvertFrom-Json -AsHashtable
    if(!$Installed) {
        $inputText=Get-Content -LiteralPath "$bg/resource/status/localization.json" -Raw -Encoding UTF8
        if($inputText -cne [Text.Encoding]::UTF8.GetString($entry.GetResourceData())){throw '状态双语表变化后需要重新构建前置'}
    }
} finally {$assembly.Dispose()}
$private=Get-Content -LiteralPath "$val/resource/localization.json" -Raw -Encoding UTF8|ConvertFrom-Json -AsHashtable
foreach($word in $dictionary.Keys){
    if($private.Contains($word) -or !$dictionary[$word].en -or !$dictionary[$word].zh){throw "词条重复或不完整 $word"}
}
foreach($id in $ids){
    $buff=(Get-Content -LiteralPath "$bg/$root/Config/Game/Buff/$id.txt" -Raw -Encoding UTF8|ConvertFrom-Json -AsHashtable).Data.value
    if ($buff.Id -ne $id -or !$dictionary.Contains($buff.Name.TarKey) -or !$dictionary.Contains($buff.Des.TarKey)){throw "状态表错误 $id"}
    if ($id -eq 885133) {continue} # 旧版烧伤转原生燃烧
    $icons=@($defs | Where-Object Key -eq $buff.IconPathReference.Key)
    if ($icons.Count -ne 1 -or !(Test-Path -LiteralPath "$bg/Project_Depersonal/Assets/$($icons[0].Path)$($icons[0].Ext)")) {throw "状态图标错误 $id"}
}
$modes=if ($IncludeLegacyRien) {1,2,3} else {1}
foreach ($mode in $modes) {
    $others=@(if ($mode -band 1) {$val}; if ($mode -band 2) {$rien})
    $registered=@($defs.Key)
    foreach ($dir in $others) {
        foreach ($id in $ids) {if(Test-Path -LiteralPath "$dir/$root/Config/Game/Buff/$id.txt"){throw "重复状态 $dir/$id"}}
        foreach($row in Get-BattleIconMap $dir){if($row.Key -in $registered){throw "重复图标 $($row.Key)"}; $registered+=$row.Key}
    }
    Write-Output "通过 前置 + $(($others | ForEach-Object {Split-Path -Leaf $_}) -join ' + ')，共用 $($ids.Count) 张表"
}
