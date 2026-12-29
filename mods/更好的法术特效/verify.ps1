#Requires -Version 7.2
# 只读核对打包内容及游戏加载器要求的入口接口。不会调用游戏或模组代码。
param(
    [string]$Package = (Join-Path $PSScriptRoot '本地包\更好的法术特效'),
    [string]$Tools = [IO.Path]::GetFullPath("$PSScriptRoot\..\..\tools-external")
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath $Package).Path
$manifest = Get-Content -LiteralPath "$root\mod.json" -Raw -Encoding utf8 | ConvertFrom-Json
if ($manifest.id -cne 'cupofchino.BetterSpellVfx' -or $manifest.name -cne '更好的法术特效' -or
    $manifest.entryAssembly -cne 'BetterSpellVfx.dll' -or $manifest.entryType -cne 'BetterSpellVfx.Entry' -or
    $manifest.version -notmatch '^\d+\.\d+\.\d+$' -or $true -ne $manifest.enabled -or $true -ne $manifest.clientOnly -or
    $manifest.dependencies -or $manifest.ilPatcherAssemblies -or $manifest.conflicts) { throw '独立包清单不符合预期' }

$cecil = Get-ChildItem -LiteralPath "$Tools\ilspycmd" -Recurse -File -Filter 'Mono.Cecil.dll' | Select-Object -First 1
if (!$cecil) { throw '缺少 tools-external/ilspycmd 中的 Mono.Cecil.dll' }
Add-Type -LiteralPath $cecil.FullName
$module = [Mono.Cecil.ModuleDefinition]::ReadModule("$root\$($manifest.entryAssembly)")
try {
    $t = $module.GetType($manifest.entryType)
    if ($module.Assembly.Name.Name -cne 'BetterSpellVfx' -or !$t.IsPublic -or $t.IsAbstract -or $t.HasGenericParameters -or
        !$t.Methods.Where({ $_.IsConstructor -and $_.IsPublic -and !$_.IsStatic -and !$_.HasParameters }) -or
        !$t.Interfaces.Where({ $_.InterfaceType.FullName -ceq 'ProjectX.Modding.IProjectXModWithContext' -and
                                $_.InterfaceType.Scope.Name -ceq 'Project.Data.Runtime' })) { throw '入口类无法通过官方上下文接口实例化' }
    $refs = $module.AssemblyReferences.Name
    foreach ($name in $refs) {
        if ($name -cnotmatch '^(mscorlib|netstandard|System(\.Core)?|UnityEngine\.(\w+Module|UI)|Unity\.(Collections|Netcode\.Runtime)|Project\.(Plugins|Data\.Runtime|Scripts\.Runtime)|MemoryPack\.Core|UniTask|Newtonsoft\.Json|Sirenix\.Serialization|DOTween|spine-(csharp|unity))$') {
            throw "检测到非预期程序集引用 $name"
        }
    }
} finally { $module.Dispose() }

# 资源白名单与正式版 FramePack 同步。检验包内标识、时钟、偏移和终点。
$expected = @((1..34 | Where-Object { $_ -notin 4,20 })) + @(120,130,3201,3202,3203) +
    @(2202,2131,2132,2125,2872,2873,3059,3060,2115,2128,2656,2113,2133,2120,2637,2871,3030,3053,
      2112,2163,2337,2134,2692,2627,3050,3054,3052,2882,2886,3055,3056,3057,3058,4101,4102,4103,4104,4105)
$packs = Get-ChildItem -LiteralPath "$root\resource" -Force -Recurse -File
$diff = Compare-Object @($expected | ForEach-Object {"$_.bfx"}) @($packs.Name) -CaseSensitive
if ($diff -or $packs.Count -ne 75) { throw "演出资源缺失或仍在使用旧图集 $($diff.InputObject -join ', ')" }
foreach ($id in $expected) {
    $r = [IO.BinaryReader]::new([IO.File]::OpenRead("$root\resource\$id.bfx"))
    try {
        if ($r.ReadUInt32() -ne 0x32565342 -or $r.ReadInt32() -ne $id) { throw "帧包不是对应的演出 $id" }
        $w=$r.ReadInt32(); $h=$r.ReadInt32(); $n=$r.ReadInt32(); $peak=$r.ReadInt32(); $fps=$r.ReadInt32(); $planes=$r.ReadInt32()
        $status = $id -ge 2000 -and $id -notin 3201,3202,3203
        if ($status) {
            if ($w -ne 320 -or $h -ne 320 -or $n -ne 60 -or $peak -ne 0 -or $fps -ne 30 -or $planes -ne 1) { throw "状态时钟 $id" }
        } elseif ($w -ne 832 -or $h -ne 468 -or $n -lt 8 -or $n -gt 900 -or $peak -lt 2 -or $peak+5 -ge $n -or $fps -ne 60 -or $planes -ne 2) { throw "法术时钟 $id" }
        $count=$n*$planes
        $last=$r.ReadInt32()
        if($last -ne 36+4*$count){ throw "索引起点 $id" }
        for($k=0;$k -lt $count;$k++){
            $next=$r.ReadInt32()
            if($next -lt $last -or $next-$last -gt 4*$w*$h+8192){throw "索引次序 $id $k"}
            $last=$next
        }
        if ($last -ne $r.BaseStream.Length) {throw "帧包截断 $id"}
    } finally {$r.Dispose()}
}

$files = @('mod.json')
if (Test-Path -LiteralPath "$PSScriptRoot\resource" -PathType Container) {
    $files += Get-ChildItem -LiteralPath "$PSScriptRoot\resource" -Recurse -Force -File |
        ForEach-Object { [IO.Path]::GetRelativePath($PSScriptRoot, $_.FullName) }
}
$actual = @(Get-ChildItem -LiteralPath $root -Recurse -Force -File | ForEach-Object { [IO.Path]::GetRelativePath($root, $_.FullName) })
$difference = Compare-Object ($files + 'BetterSpellVfx.dll') $actual -CaseSensitive
if ($difference) { throw "丢失或多出文件 $($difference.InputObject -join ', ')" }
foreach ($path in $files) {
    if ($path -match '\.(dll|exe|ps1|cs|pdb|bak|tmp)$') { throw "资源目录包含开发文件 $path" }
    if ((Get-FileHash -LiteralPath "$PSScriptRoot\$path").Hash -cne (Get-FileHash -LiteralPath "$root\$path").Hash) {
        throw "包内文件与源码不一致 $path"
    }
}
Write-Host "已核对 $($manifest.id) $($manifest.version) 入口、独立依赖和 $($files.Count - 1) 个资源文件"
