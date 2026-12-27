#requires -Version 7.2
# 静态检查新版临时产物。只读元数据，不运行游戏、插件或 Harmony。
# 动态 TargetMethod(s)、手工 Patch、Transpiler 的 IL 匹配仍须单独复核。
param(
    [string[]]$Mod,
    [string]$Game = 'E:/SteamLibrary/steamapps/common/Depersonalization',
    [string]$Core = 'E:/SteamLibrary/steamapps/workshop/content/1477070/2925170762/BepInEx/core',
    [switch]$SummaryOnly,
    [string]$HotfixRoot,
    [string]$UnityApi=$env:DEP_UNITY_API,
    [string]$VergilGameplay
)
$ErrorActionPreference = 'Stop'
[Console]::OutputEncoding = $OutputEncoding = [Text.UTF8Encoding]::new($false)
$root = Split-Path -Parent $PSScriptRoot
$hot = & "$root/mods/巴士战斗框架/IL2CPP/Resolve-GameCode.ps1" -Game $Game -HotfixRoot $HotfixRoot
$managed=& "$root/mods/巴士战斗框架/IL2CPP/Resolve-GameReferences.ps1" -Game $Game -UnityApi $UnityApi
$mods = [ordered]@{
    '巴士战斗框架'='BusCombat'; '多行动槽'='DuoActionSlot'; '里恩'='RienPartner'
    'boss战 瓦伦希娜'='ValennaBattle'; '自定义心'='XinEditor'; '可视化攻击目标'='AttackTargetVisualizer'
    '跑团伙伴'='TableCompanions'; '自定义播放战斗背景和BGM'='CustomBattleBg'
}
if (!$Mod) { $Mod = @($mods.Keys) }
if ($VergilGameplay) {
    if ($Mod.Count -ne 1 -or $Mod[0] -cne '维吉尔') { throw '游戏侧维吉尔检查须单独指定 -Mod 维吉尔' }
    $VergilGameplay=(Get-Item -LiteralPath $VergilGameplay).FullName
    $base=(Get-Item -LiteralPath "$root/mods/巴士战斗框架/temp").FullName
    if (!$VergilGameplay.StartsWith("$base\",[StringComparison]::OrdinalIgnoreCase)) { throw '只检查框架 temp 内的游戏侧候选' }
    $mods['维吉尔']='Vergil945'
}
# 实验插件只在显式指定时核查，不能混入正式模组依赖。
if ('可视化攻击目标/experiments/斩击粒子' -in $Mod) { $mods['可视化攻击目标/experiments/斩击粒子']='LimbusSlashFx' }
[void][Reflection.Assembly]::LoadFrom("$Core/Mono.Cecil.dll")
$resolver = [Mono.Cecil.DefaultAssemblyResolver]::new()
$resolver.AddSearchDirectory($Core)
$resolver.AddSearchDirectory($managed)
$reader = [Mono.Cecil.ReaderParameters]::new()
$reader.AssemblyResolver = $resolver
$modules = @{}
$paths = @{}
foreach ($file in Get-ChildItem -LiteralPath $managed,$Core -Filter '*.dll' -File) {
    $paths[$file.BaseName] = $file.FullName
}
foreach ($file in Get-ChildItem -LiteralPath $hot -Filter '*.dll.bytes' -File) {
    $paths[[IO.Path]::GetFileNameWithoutExtension($file.BaseName)] = $file.FullName
}
foreach ($name in $mods.Keys) {
    $paths[$mods[$name]] = "$root/mods/$name/temp/可直接删除/正式版接口检查/$($mods[$name]).dll"
}
if ($VergilGameplay) {
    # HarmonyLib 在游戏侧由同次构建的 GameEvents 提供。读取同版 BusCombat 的方法签名。
    $resolver.AddSearchDirectory($VergilGameplay)
    $resolver.AddSearchDirectory((Get-Item "$VergilGameplay/../api").FullName)
    foreach ($id in 'Vergil945','BusCombat') { $paths[$id] = "$VergilGameplay/$id.dll" }
}

function Get-HookType($reference) {
    if (!$reference) { return }
    if ($reference -is [Mono.Cecil.TypeDefinition]) { return $reference }
    $assembly = $reference.Scope.Name -replace '\.dll$',''
    if (!$paths[$assembly] -or !(Test-Path -LiteralPath $paths[$assembly] -PathType Leaf)) { return }
    if (!$modules[$assembly]) {
        $modules[$assembly] = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($paths[$assembly], $reader)
    }
    return $modules[$assembly].MainModule.GetType($reference.GetElementType().FullName)
}
function Test-HookType($expect, $actual) {
    $wanted = $expect.FullName.TrimEnd('&')
    $got = $actual.FullName.TrimEnd('&')
    if ($wanted -ceq $got) { return $true }
    if ($expect.IsByReference) { return $false }
    if ($wanted -eq 'System.Object') { return $true }
    for ($parent = Get-HookType $actual; $parent; $parent = Get-HookType $parent.BaseType) {
        if ($parent.FullName -ceq $wanted -or $parent.Interfaces.InterfaceType.FullName -ccontains $wanted) {
            return $true
        }
    }
    return $false
}
function Get-HookKind($method) {
    foreach ($kind in 'Prefix','Postfix','Finalizer','Transpiler') {
        if ($method.Name -ceq $kind -or $method.CustomAttributes.AttributeType.Name -contains "Harmony$kind") {
            return $kind
        }
    }
}
function Get-HookSpec($attributes) {
    $spec = @{ Type=$null; Method=$null; Kind=0; Args=$null; Variations=$null }
    foreach ($attribute in $attributes) {
        foreach ($item in $attribute.ConstructorArguments) {
            switch ($item.Type.FullName) {
                'System.Type'               { $spec.Type = $item.Value }
                'System.String'             { $spec.Method = $item.Value }
                'HarmonyLib.MethodType'     { $spec.Kind = [int]$item.Value }
                'System.Type[]'             { $spec.Args = @($item.Value | ForEach-Object { $_.Value.FullName }) }
                'HarmonyLib.ArgumentType[]' { $spec.Variations = @($item.Value | ForEach-Object { $_.Value }) }
                default { throw "未支持的 HarmonyPatch 构造参数 $($item.Type.FullName)" }
            }
        }
    }
    switch ($spec.Kind) {
        0 {}
        1 { $spec.Method = 'get_' + $spec.Method }
        2 { $spec.Method = 'set_' + $spec.Method }
        3 { $spec.Method = '.ctor' }
        4 { $spec.Method = '.cctor' }
        default { throw "需要单独查验的 Harmony 方法类型 $($spec.Kind)" }
    }
    for ($i=0; $i -lt $spec.Variations.Count; ++$i) {
        $spec.Args[$i] += @('','&','&','*')[$spec.Variations[$i]]
    }
    return $spec
}
function Find-HookTarget($spec) {
    $type = Get-HookType $spec.Type
    if (!$type) { throw "新版程序集缺少类型 $($spec.Type.FullName)" }
    $expected = $spec.Args
    $available = [Collections.Generic.List[string]]::new()
    for (; $type; $type = Get-HookType $type.BaseType) {
        $hits = @(
            foreach ($candidate in $type.Methods) {
                if ($candidate.Name -cne $spec.Method) { continue }
                $available.Add($candidate.FullName)
                if ($null -ne $expected -and ($candidate.Parameters.Count -ne $expected.Count -or
                    ($candidate.Parameters.ParameterType.FullName -join '|') -cne ($expected -join '|'))) { continue }
                $candidate
            }
        )
        if ($hits.Count -gt 1) { throw "重载不唯一，须指定参数。$($available -join ' / ')" }
        if ($hits.Count -eq 1) { return $hits[0] }
        if ($spec.Method -in '.ctor','.cctor') { break }
    }
    throw "未匹配方法或重载。请求参数 ($($expected -join ', '))，现有 $($available -join ' / ')"
}
function Test-HookMethod($patch, $kind, $target, $state) {
    if (!$patch.IsStatic) { throw '补丁方法必须为静态' }
    $ret = $patch.ReturnType.FullName
    if ($kind -eq 'Prefix' -and $ret -eq 'System.Boolean' -and
        $target.ReturnType.FullName -like 'System.Threading.Tasks.Task*' -and
        '__result' -notin $patch.Parameters.Name -and ($patch.Body.Instructions.OpCode.Name -contains 'ldc.i4.0')) {
        throw '可能跳过异步原方法却没有返回任务，请检查 __result'
    }
    $skipFirst = $false
    switch ($kind) {
        Prefix { if ($ret -notin 'System.Void','System.Boolean') { throw "Prefix 返回类型 $ret 无效" } }
        Finalizer { if ($ret -notin 'System.Void','System.Exception') { throw "Finalizer 返回类型 $ret 无效" } }
        Postfix {
            if ($ret -ne 'System.Void') {
                if ($ret -cne $target.ReturnType.FullName -or $patch.Parameters[0].ParameterType.FullName -cne $ret) {
                    throw "传递结果的 Postfix 返回类型与首参须匹配 $($target.ReturnType.FullName)"
                }
                $skipFirst = $true
            }
        }
        Transpiler {
            if ($ret -ne 'System.Collections.Generic.IEnumerable`1<HarmonyLib.CodeInstruction>') { throw "Transpiler 返回类型 $ret 无效" }
            foreach ($arg in $patch.Parameters) {
                if ($arg.ParameterType.FullName -notin $ret,'System.Reflection.Emit.ILGenerator','System.Reflection.MethodBase','System.Reflection.MethodInfo') {
                    throw "Transpiler 输入类型 $($arg.ParameterType.FullName) 需复核"
                }
            }
            return
        }
    }
    foreach ($arg in $patch.Parameters) {
        if ($skipFirst) { $skipFirst = $false; continue }
        $id = $arg.Name
        $actual = $null
        $expected = $arg.ParameterType
        $valueType = $expected.FullName.TrimEnd('&')
        if ($id -ceq '__state') {
            if ($state.Type -and $state.Type -cne $valueType) { throw "__state 类型不一致，$($state.Type) / $valueType" }
            $state.Type = $valueType
            continue
        } elseif ($id -ceq '__result') {
            $actual = $target.ReturnType
            if ($actual.FullName -eq 'System.Void') { throw '原方法无返回值，不能注入 __result' }
        } elseif ($id -ceq '__instance') {
            if ($target.IsStatic) { throw '静态原方法没有实例' }
            $actual = $target.DeclaringType
        } elseif ($id -in '__args','__runOriginal','__originalMethod','__exception') {
            $allowed = @{__args='System.Object[]';__runOriginal='System.Boolean';__originalMethod=@('System.Reflection.MethodBase','System.Reflection.MethodInfo');__exception='System.Exception'}
            if ($valueType -notin $allowed[$id]) { throw "$id 类型 $valueType 不匹配" }
            continue
        } elseif ($id -cmatch '^___(.+)$') {
            $fieldName = $Matches[1]
            for ($owner=$target.DeclaringType; $owner; $owner=Get-HookType $owner.BaseType) {
                $field = $owner.Fields | Where-Object Name -CEQ $fieldName | Select-Object -First 1
                if ($field) { $actual = $field.FieldType; break }
            }
        } elseif ($id -cmatch '^__(\d+)$') {
            $index = [int]$Matches[1]
            if ($index -lt $target.Parameters.Count) { $actual = $target.Parameters[$index].ParameterType }
        } else {
            foreach ($p in $target.Parameters) {
                if ($p.Name -ceq $id) { $actual = $p.ParameterType; break }
            }
        }
        if (!$actual) { throw "找不到注入参数 $id，原方法参数为 $($target.Parameters.Name -join ', ')" }
        if (!(Test-HookType $expected $actual)) { throw "$id 需要 $($expected.FullName)，新版为 $($actual.FullName)" }
    }
}
function Get-HookRows($plugin) {
    foreach ($class in $plugin.GetTypes()) {
        $attributes = @($class.CustomAttributes | Where-Object { $_.AttributeType.FullName -eq 'HarmonyLib.HarmonyPatch' })
        $dynamic = $class.Methods.Name -contains 'TargetMethod' -or $class.Methods.Name -contains 'TargetMethods' -or
            $class.Methods.CustomAttributes.AttributeType.Name -match '^HarmonyTargetMethods?$'
        if ($dynamic -and $attributes.Count) {
            [pscustomobject]@{ Patch=$class.FullName; Target=''; Signature=''; Status='动态'; Detail='单独核对目标及 IL' }
            continue
        }
        $states = @{}
        foreach ($method in $class.Methods) {
            $local = @($method.CustomAttributes | Where-Object { $_.AttributeType.FullName -eq 'HarmonyLib.HarmonyPatch' })
            if (!$attributes.Count -and !$local.Count) { continue }
            $kind = Get-HookKind $method
            if (!$kind) { continue }
            $row = [ordered]@{ Patch="$($class.FullName)::$($method.Name)"; Target=''; Signature=''; Status='通过'; Detail='' }
            try {
                $spec = Get-HookSpec ($attributes + $local)
                $row.Target = "$($spec.Type.FullName)::$($spec.Method)"
                $target = Find-HookTarget $spec
                $row.Signature = $target.FullName
                if (!$states[$target.FullName]) { $states[$target.FullName] = @{} }
                Test-HookMethod $method $kind $target $states[$target.FullName]
            } catch {
                $row.Status = '错误'
                $row.Detail = $_.Exception.Message
            }
            [pscustomobject]$row
        }
    }
}
$failed = $false
try {
    foreach ($name in $Mod) {
        if (!$mods.Contains($name)) { throw "未知模组 $name" }
        $path = $paths[$mods[$name]]
        $folder = Split-Path -Parent $path
        $log = "$folder/检查.log"
        if (!(Test-Path -LiteralPath $path) -or ((Test-Path -LiteralPath $log) -and
                (Select-String -LiteralPath $log -Pattern 'error CS\d+' -Quiet))) {
            Write-Warning "$name 尚无本轮成功编译结果，请先运行 Test-CurrentMod.ps1"
            $failed = $true
            continue
        }
        if (!$modules[$mods[$name]]) {
            $modules[$mods[$name]] = [Mono.Cecil.AssemblyDefinition]::ReadAssembly($path, $reader)
        }
        $rows = @(Get-HookRows $modules[$mods[$name]].MainModule)
        $errors = @($rows | Where-Object Status -eq '错误')
        $dynamicCount = @($rows | Where-Object Status -eq '动态').Count
        $report = if ($VergilGameplay) { "$folder/Vergil945.hooks.json" } else { "$folder/补丁检查.json" }
        [IO.File]::WriteAllText($report, (ConvertTo-Json -InputObject $rows -Depth 5), [Text.UTF8Encoding]::new($false))
        "$name 声明式补丁方法 $($rows.Count-$dynamicCount)，错误 $($errors.Count)，动态目标类 $dynamicCount"
        if ($errors.Count) {
            $failed = $true
            if (!$SummaryOnly) { foreach ($err in $errors) { "$($err.Patch) -> $($err.Target) $($err.Detail)" } }
        }
    }
} finally {
    foreach ($assembly in $modules.Values) { $assembly.Dispose() }
    $resolver.Dispose()
}
if ($failed) { exit 1 }
exit 0
