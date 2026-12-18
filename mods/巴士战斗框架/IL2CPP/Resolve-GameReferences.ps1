#Requires -Version 7.2
# 返回编译和 Cecil 共同使用的引用目录。不能把这里的文件当成新的 IL2CPP 入口或游戏热更代码。
param([Parameter(Mandatory)][string]$Game,[string]$UnityApi=$env:DEP_UNITY_API,
      [string]$Extra=$env:DEP_EXTRA_MANAGED)
$ErrorActionPreference='Stop'
$Game=(Get-Item -LiteralPath $Game).FullName
$original="$Game/Depersonalization-Release_BackUpThisFolder_ButDontShipItWithYourGame/Managed"
if(Test-Path -LiteralPath "$original/Project.Plugins.dll" -PathType Leaf){
    return (Get-Item -LiteralPath $original).FullName
}
$aot="$Game/Depersonalization-Release_Data/StreamingAssets/HotfixBaseline/pc/aot_meta"
$repo=(Get-Item -LiteralPath $PSScriptRoot).Parent.Parent.Parent.FullName
if(!$UnityApi){
    $parent=Split-Path -Parent $Game
    if((Split-Path -Leaf $parent) -eq '本地Mod测试'){$parent=Split-Path -Parent (Split-Path -Parent $parent)}
    $ref=Get-ChildItem -Path "$parent/*/*_Data/Managed/netstandard.dll" -File -ErrorAction SilentlyContinue |
        Where-Object { $_.Length -lt 120000 -and [Reflection.AssemblyName]::GetAssemblyName($_.FullName).Version -eq [version]'2.1.0.0' -and
            (Test-Path -LiteralPath "$($_.DirectoryName)/UnityEngine.CoreModule.dll") } | Select-Object -First 1
    $UnityApi=$ref.DirectoryName
}
if(!$UnityApi){throw '请将 DEP_UNITY_API 指向包含 netstandard 2.1 的 Unity Managed 目录'}
if(!$Extra){$Extra="$repo/tools-external/Depersonalization/Managed"}
$files=@{}
foreach($file in Get-ChildItem -LiteralPath $UnityApi -File -Filter '*.dll'){
    if($file.BaseName -match '^(mscorlib|netstandard|System(\..*)?|UnityEngine(\..*)?)$'){$files[$file.Name]=$file}
}
# Harmony 读取序列化配置，Cecil 写回 Rewired 参数的默认枚举值。两者也必须是托管引用。
foreach($name in 'Unity.Cinemachine.dll','Unity.TextMeshPro.dll','Sirenix.Serialization.Config.dll','Rewired_Core.dll'){
    $path=if($Extra -and (Test-Path -LiteralPath "$Extra/$name")){"$Extra/$name"}else{"$UnityApi/$name"}
    if(!(Test-Path -LiteralPath $path)){throw "缺少 $name，请指定 DEP_EXTRA_MANAGED 为包含 Cinemachine、TextMeshPro、Sirenix.Serialization.Config、Rewired_Core 的引用目录"}
    $files[$name]=Get-Item -LiteralPath $path
}
# 项目的插件、序列化库和 UI 均取本次安装的元数据。裁剪后的标准库和 CoreModule 只适合运行时补充元数据。
foreach($file in Get-ChildItem -LiteralPath $aot -Filter '*.dll.bytes' -File){
    $name=$file.BaseName
    if($name -match '^(mscorlib|System|System.Core|UnityEngine.CoreModule)\.dll$'){continue}
    if([Reflection.AssemblyName]::GetAssemblyName($file.FullName).Name -cne [IO.Path]::GetFileNameWithoutExtension($name)){
        throw "AOT 文件名与内容不符 $file"
    }
    $files[$name]=$file
}
foreach($name in 'UnityEngine.UI','UniTask','Project.Plugins','Sirenix.Serialization','UnityEngine.CoreModule','netstandard'){
    if(!$files["$name.dll"]){throw "编译引用缺少 $name"}
}
# 同一输入只复制一次。按真实文件标识分目录，切换安装版本不会沿用上一版 AOT。
$stamp=foreach($name in $files.Keys|Sort-Object){
    $f=$files[$name]
    "$name|$($f.FullName)|$($f.Length)|$($f.LastWriteTimeUtc.Ticks)"
}
$key=[Convert]::ToHexString([Security.Cryptography.SHA256]::HashData([Text.Encoding]::UTF8.GetBytes(($stamp -join [char]10)))).Substring(0,16)
$dest="$repo/mods/巴士战斗框架/temp/可直接删除/编译引用-$key"
$mutex=[Threading.Mutex]::new($false,"Local\Depersonalization_Refs_$key")
$held=$false
try{
    try{$held=$mutex.WaitOne(120000)}catch [Threading.AbandonedMutexException]{$held=$true}
    if(!$held){throw '等待同版本编译引用超时'}
    [void][IO.Directory]::CreateDirectory($dest)
    foreach($name in $files.Keys){
        $f=$files[$name]
        if(!(Test-Path -LiteralPath "$dest/$name")){[IO.File]::Copy($f.FullName,"$dest/$name",$false)}
        if((Get-Item -LiteralPath "$dest/$name").Length -ne $f.Length){throw "引用缓存损坏，请清理 $dest"}
    }
}finally{
    if($held){[void]$mutex.ReleaseMutex()}
    $mutex.Dispose()
}
(Get-Item -LiteralPath $dest).FullName
