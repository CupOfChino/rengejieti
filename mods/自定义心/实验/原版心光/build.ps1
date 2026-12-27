#requires -Version 7.4
param(
    [string]$Source='E:/lim/战斗特效试点/Shin/原版提取/Unity实测',
    [string]$Items,
    [switch]$KeepBytes
)
$ErrorActionPreference='Stop'
[Diagnostics.Process]::GetCurrentProcess().PriorityClass='BelowNormal'
$mod=Split-Path -Parent (Split-Path -Parent $PSScriptRoot)
$repo=Split-Path -Parent (Split-Path -Parent $mod)
if(!$Items){$Items="$repo/工坊待上传/4.0.2-状态文案-1227"}
$work="$mod/temp/shin-$([guid]::NewGuid().ToString('N'))"
[void][IO.Directory]::CreateDirectory($work)
function Get-PngData([string]$File) {
    'data:image/png;base64,'+[Convert]::ToBase64String([IO.File]::ReadAllBytes($File))
}
function Get-Actor([string]$Item, [int]$Rate) {
    $line=Get-Content -LiteralPath "$Items/$Item/animation.bytes" -Encoding utf8 -First 1
    $names=$line.Split('|')
    if ($names[0] -ne 'idle'){throw "找不到 $Item 待机帧"}
    $images=@{}
    $time=0
    $poses=foreach ($pose in $names[2..($names.Length-1)]) {
        $name,$x,$y,$ticks=$pose.Split(',')
        if(!$images.ContainsKey($name)){$images[$name]=Get-PngData "$Items/$Item/frames/$name.png"}
        $time+=[int]$ticks
        @{file=$name;x=[int]$x;y=[int]$y;end=$time}
    }
    if($time -ne $Rate*3){throw "请核对 $Item 待机时长"}
    @{rate=$Rate;images=$images;poses=$poses}
}
try {
    Add-Type -Path "$mod/src/ShinSequence.cs","$PSScriptRoot/ShinPack.cs" -CompilerOptions '/optimize+'
    [ShinPack]::Build($Source,"$work/ShinNative.bytes","$work/data.js")
    $assets=@{
        rien=Get-Actor '3860441371' 30
        val=Get-Actor '3861135846' 120
        roof=Get-PngData "$repo/mods/里恩/resource/屋顶/battle_house_spiders_rooftop_ashes.png"
        old=@(1..20 | ForEach-Object { Get-PngData ("$mod/归档/旧版心焰/ExtraAnim/xin_glow_{0:d2}.png" -f $_) })
    }
    [IO.File]::AppendAllText("$work/data.js","const assets="+($assets|ConvertTo-Json -Depth 8 -Compress)+";")
    [IO.File]::Copy("$work/data.js","$PSScriptRoot/本机数据.js",$true)
    if ($KeepBytes) {[IO.File]::Copy("$work/ShinNative.bytes","$PSScriptRoot/ShinNative.bytes",$true)}
} finally {
    foreach($name in 'ShinNative.bytes','data.js'){
        if(Test-Path -LiteralPath "$work/$name"){Remove-Item -LiteralPath "$work/$name" -Force}
    }
    if(!(Get-ChildItem -LiteralPath $work -Force)){Remove-Item -LiteralPath $work}
}
