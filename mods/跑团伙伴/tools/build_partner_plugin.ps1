param(
    [string]$Managed='E:/SteamLibrary/steamapps/common/Depersonalization/Depersonalization-Release_Data/Managed',
    [string]$BepInEx='E:/SteamLibrary/steamapps/workshop/content/1477070/2925170762/BepInEx/core'
)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$repo=Split-Path -Parent (Split-Path -Parent $root)
$sdk=Join-Path $repo 'tools-external/dotnet'
$compiler=Join-Path $sdk 'sdk/8.0.425/Roslyn/bincore/csc.dll'
$dotnet=Join-Path $sdk 'dotnet.exe'
$temp=Join-Path $root 'temp'
$plugins=Join-Path $root 'plugins'
[void][IO.Directory]::CreateDirectory($temp)
[void][IO.Directory]::CreateDirectory($plugins)
$id=[guid]::NewGuid()
$response=Join-Path $temp "partner-$id.rsp"
$stage=Join-Path $temp "partner-$id"
[void][IO.Directory]::CreateDirectory($stage)
$assembly=Join-Path $stage 'TableCompanions.dll'
$lines=@('-target:library','-nostdlib+','-langversion:latest','-nologo','-optimize+',"-out:$assembly")
foreach($folder in $Managed,$BepInEx){
    $lines+=@(Get-ChildItem -LiteralPath $folder -File -Filter '*.dll' | Where-Object Name -ne '0Harmony20.dll' |
        ForEach-Object {"-r:$($_.FullName)"})
}
$lines+=@(Get-ChildItem -LiteralPath (Join-Path $root 'src') -File -Filter '*.cs' | ForEach-Object FullName)
try{
    [IO.File]::WriteAllLines($response,@($lines|ForEach-Object {'"'+$_+'"'}),[Text.UTF8Encoding]::new($false))
    & $dotnet $compiler "@$response"
    if($LASTEXITCODE -ne 0){throw "跑团伙伴插件编译失败：$LASTEXITCODE"}
    $final=Join-Path $plugins 'TableCompanions.dll'
    [IO.File]::Move($assembly,$final,$true)
    Write-Output $final
}finally{
    foreach($file in $response,$assembly){if([IO.File]::Exists($file)){[IO.File]::Delete($file)}}
    [IO.Directory]::Delete($stage)
}
