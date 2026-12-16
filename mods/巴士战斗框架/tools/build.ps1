param(
  [string]$Managed = 'E:\SteamLibrary\steamapps\common\Depersonalization\Depersonalization-Release_Data\Managed',
  [string]$Core = 'E:\SteamLibrary\steamapps\workshop\content\1477070\2925170762\BepInEx\core',
  [string]$Sdk = '',
  [switch]$Tests
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (!$Sdk) { $Sdk = Join-Path (Split-Path -Parent (Split-Path -Parent $root)) 'tools-external/dotnet' }
$dotnet = Join-Path $Sdk 'dotnet.exe'
$csc = Join-Path $Sdk 'sdk/8.0.425/Roslyn/bincore/csc.dll'
$temp = Join-Path $root 'temp'
$output = Join-Path $root 'plugins/BusCombat.dll'
foreach ($path in @($dotnet,$csc,$Managed,$Core)) {
    if (!(Test-Path -LiteralPath $path)) { throw "找不到 $path" }
}
[void][IO.Directory]::CreateDirectory("$root/plugins")
[void][IO.Directory]::CreateDirectory($temp)
$refs = foreach ($dir in @($Managed,$Core)) {
    foreach ($f in (Get-ChildItem -LiteralPath $dir -File -Filter '*.dll')) {
        if ($f.Name -ne '0Harmony20.dll') { '-r:' + $f.FullName }
    }
}
function Build-BusAssembly([string]$Name, [string[]]$Inputs) {
    $rsp=Join-Path $temp "$Name.rsp"
    $params=@('-nologo','-langversion:latest','-nostdlib+','-target:library','-optimize+','-deterministic+',"-out:$temp/$Name.dll") + $refs + $Inputs
    try {
        Set-Content -LiteralPath $rsp -Encoding UTF8 -Value ($params | ForEach-Object { '"' + $_ + '"' })
        & $dotnet exec $csc -noconfig "@$rsp"
        if ($LASTEXITCODE -ne 0) { throw "$Name 编译失败" }
    } finally {
        if (Test-Path -LiteralPath $rsp) { Remove-Item -LiteralPath $rsp -Force }
    }
}
$inputs = @(Get-ChildItem -LiteralPath "$root/src" -File -Filter '*.cs' | Sort-Object Name | ForEach-Object { $_.FullName })
foreach ($f in (Get-ChildItem -LiteralPath "$root/resource/ui","$root/resource/status" -File | Sort-Object Name)) {
    if ($f.Extension -in '.png','.json') { $inputs += "-resource:$($f.FullName),BusCombat.$($f.Name)" }
}
$inputs += "-resource:$root/Project_Depersonal/Assets/Resources/Texture/BuffIcon/bus97264_sinking.png,BusCombat.bus97264_sinking.png"
$inputs += "-resource:$root/Project_Depersonal/Assets/Resources/Texture/BuffIcon/bus97264_rupture.png,BusCombat.bus97264_rupture.png"
$plateFrames=Join-Path $temp 'cinema_motion.json'
try {
    & node -e "const fs=require('fs'),data=require(process.argv[1]);fs.writeFileSync(process.argv[2],JSON.stringify(data))" "$root/resource/ui/cinema_motion.js" $plateFrames
    if($LASTEXITCODE -ne 0){ throw '全屏演出时间表生成失败' }
    $inputs += "-resource:$plateFrames,BusCombat.cinema_motion.json"
    Build-BusAssembly 'BusCombat' $inputs
} finally {
    if(Test-Path -LiteralPath $plateFrames){Remove-Item -LiteralPath $plateFrames -Force}
}
if ($Tests) {
    $testSources = @(Get-ChildItem -LiteralPath "$root/tests","$root/examples" -File -Filter '*.cs' | ForEach-Object { $_.FullName })
    Build-BusAssembly 'BusTest1212' (@("-r:$temp/BusCombat.dll") + $testSources)
}
if (Test-Path -LiteralPath $output) {
    $backup = Join-Path $temp '上一次编译.dll'
    Copy-Item -LiteralPath $output -Destination $backup -Force
    if ((Get-FileHash -LiteralPath $backup).Hash -ne (Get-FileHash -LiteralPath $output).Hash) { throw '旧版备份异常' }
}
Copy-Item -LiteralPath "$temp/BusCombat.dll" -Destination $output -Force
if ((Get-FileHash -LiteralPath $output).Hash -ne (Get-FileHash -LiteralPath "$temp/BusCombat.dll").Hash) { throw '输出文件损坏' }
Remove-Item -LiteralPath "$temp/BusCombat.dll" -Force
if ($backup) { Remove-Item -LiteralPath $backup -Force }
Write-Output "编译完成 $output"
