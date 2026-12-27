#requires -Version 7.2
# 为八个条目生成可独立订阅的运行目录。校验完成后再部署，不触碰线上工坊。
param([Parameter(Mandatory)][string]$Game,[Parameter(Mandatory)][string]$Gameplay,
    [Parameter(Mandatory)][string]$Pc,[Parameter(Mandatory)][string]$Rules,
    [Parameter(Mandatory)][string]$Work,[switch]$CodeOnly,[switch]$PublishedOnly,[switch]$WithVergil945)
$ErrorActionPreference='Stop'
if($WithVergil945 -and $PublishedOnly){throw '维吉尔没有工坊条目，不能加入发布构建'}
$env:DOTNET_PROCESSOR_COUNT='1'
$il=(Get-Item $PSScriptRoot).Parent.FullName
$mods=(Get-Item $il).Parent.Parent.FullName
$Work=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Work)
if(!$Work.StartsWith("$mods\巴士战斗框架\temp\",[StringComparison]::OrdinalIgnoreCase) -or (Test-Path $Work)){throw "只在框架 temp 的新目录打包 $Work"}
for($dir=[IO.DirectoryInfo]::new($Work);$dir;$dir=$dir.Parent){if($dir.LinkTarget){throw '目录不能是链接'}}
$code=& "$il/Resolve-GameCode.ps1" -Game $Game
$engine=(Get-FileHash -LiteralPath "$Game/GameAssembly.dll").Hash
if($engine -notin '0E037C5944463AD196A9273993ACE1665C6657863E786F270BC4DB04090F69B4','20E1372CA0A75F93F54B4E4AC051F4916235ED7C6ABA5B668EC476256DB19677'){throw '当前引擎版本未经过工坊适配测试'}
$patched=Join-Path (Split-Path $Pc) 'patched-mods'
foreach($folder in $Pc,$patched){if((Get-Item "$folder/skipped.tsv").Length){throw "回调清单不完整 $folder"}}
[void][Reflection.Assembly]::LoadFrom((Get-Item "$Pc/../Mono.Cecil.dll").FullName)
$map=[ordered]@{
    BusCombat=@('巴士战斗框架','3854908953',1)
    DuoActionSlot=@('多行动槽','3813306323',0)
    AttackTargetVisualizer=@('可视化攻击目标','3801731500',2)
    XinEditor=@('自定义心','3801085814',0)
    TableCompanions=@('跑团伙伴','0',16)
    CustomBattleBg=@('自定义播放战斗背景和BGM','3810876729',0)
    ValennaBattle=@('boss战 瓦伦希娜','3845388588',8)
    RienPartner=@('里恩','3856165907',4)
}
# 用本地 Mod ID 定位。只有声明式回调，不占用 IL 转换组合位。
if($WithVergil945){$map['Vergil945']=@('维吉尔','ttrpg.vergil945',0)}
$expected=foreach($id in $map.Keys){$id+" "+(Get-FileHash "$Gameplay/$id.dll").Hash+" "+(Get-FileHash "$Gameplay/$id.assets").Hash}
if(Compare-Object $expected (Get-Content "$Pc/../gameplay-inputs.txt") -CaseSensitive){throw '模组与回调包不匹配'}
# 统一校验转换器的全部输入后再选发布子集。没有正式条目的工程不写目录和宿主模块清单。
if($PublishedOnly -or $WithVergil945){$map.Remove('TableCompanions')}
$bus="$Work/items/3854908953/Bus"
[void][IO.Directory]::CreateDirectory($bus)
$files=foreach($line in Get-Content "$Pc/runtime.txt"){
    $name,$source,$target=$line.Split(' ')
    if((Get-FileHash "$code/$name").Hash -ne $source){throw "游戏版本不匹配 $name"}
    "game|$name|$source"
}
# 按本批有效程序集完整生成 Catalog。4.0.2 安装基线为五库，4.0.1 代码 400 热更为七库。
if($files.Count -lt 5){throw '热更清单异常'}
foreach($file in 'rules.bytes','applied.tsv','bind.tsv','transformed.tsv','transforms.tsv'){
    Copy-Item -LiteralPath "$Rules/$file" -Destination $bus
    $files+="bus|$file|"+(Get-FileHash -LiteralPath "$bus/$file").Hash
}
if((Get-FileHash "$Pc/applied.tsv").Hash -ne (Get-FileHash "$bus/applied.tsv").Hash){throw '回调编号与工坊版本不一致'}
$catalog=foreach($id in $map.Keys){
    $mod,$number,$bit=$map[$id]
    $src="$mods/$mod"
    $root="$Work/items/$number"
    $dir="$root/Bus"
    [void][IO.Directory]::CreateDirectory($dir)

    $binary="$Gameplay/$id.dll"
    $sites='-'
    if(Test-Path "$patched/$id.dll"){
        $binary="$patched/$id.dll"
        Copy-Item -LiteralPath "$patched/$id.tsv" -Destination $dir
        $sites=(Get-FileHash -LiteralPath "$dir/$id.tsv").Hash
    }
    $a=[Mono.Cecil.ModuleDefinition]::ReadModule((Get-Item $binary).FullName)
    try{
        $type=@($a.Types|Where-Object {$_.BaseType -and $_.BaseType.Name -eq 'BaseUnityPlugin'})
        if($type.Count -ne 1 -or $a.Assembly.Name.Name -cne $id){throw "插件身份异常 $id"}
        $entry=$type[0].FullName
    }finally{$a.Dispose()}
    Copy-Item -LiteralPath $binary -Destination "$dir/$id.dll.bytes"
    Copy-Item -LiteralPath "$Gameplay/$id.assets" -Destination $dir
    $entryName='BusCombat.Loader'
    if($id -ne 'BusCombat'){
        $entryName="BusEnable.$id"
        & "$PSScriptRoot/Build-Bootstrap.ps1" -Game $Game -Work "$Work/markers/$id" -Marker $id
        Copy-Item -LiteralPath "$Work/markers/$id/$entryName.dll" -Destination $dir
    }
    $manifest=[ordered]@{id="cupofchino.$id";name=$mod;enabled=$true;entryAssembly="Bus/$entryName.dll";entryType='BusNativeEntry'}
    if($id -eq 'Vergil945'){$manifest.id=$number}
    [IO.File]::WriteAllText("$root/mod.json",($manifest|ConvertTo-Json))
    $hash=(Get-FileHash -LiteralPath "$dir/$id.dll.bytes").Hash
    $size=(Get-Item -LiteralPath "$dir/$id.assets").Length
    "$id|$number|$entry|$hash|$sites|$size|$bit"
}
$catalogSource='namespace BusCombat.Gameplay { internal static class Catalog { internal const string Engine="'+$engine+'";'+
    'internal static readonly string[] Files={"'+($files -join '","')+'"};'+
    'internal static readonly string[] Modules={"'+($catalog -join '","')+'"}; } }'
[IO.File]::WriteAllText("$Work/Catalog.cs",$catalogSource)
& "$il/Build-GameEvents.ps1" -Game $Game -Work "$Work/host" -WorkshopCatalog "$Work/Catalog.cs"
& "$PSScriptRoot/Build-Bootstrap.ps1" -Game $Game -HostFile "$Work/host/BusCombat.GameEvents.dll" -Work "$Work/loader"
Copy-Item -LiteralPath "$Work/host/BusCombat.GameEvents.dll" -Destination "$bus/BusCombat.GameEvents.dll.bytes"
Copy-Item -LiteralPath "$Work/loader/BusCombat.Loader.dll" -Destination "$Work/items/3854908953/Bus"
if($CodeOnly){return}
foreach($id in $map.Keys){
    $mod,$number,$bit=$map[$id]
    $src="$mods/$mod"
    $root="$Work/items/$number"
    $include=@('Project_Depersonal')
    if($id -in 'XinEditor','Vergil945'){
        # 维吉尔可独立启用，随包带同源双层数据。拇指大厅直接复用自定义心。
        $shin="$mods/自定义心/实验/原版心光/ShinNative.bytes"
        if(!(Test-Path -LiteralPath $shin -PathType Leaf)){throw '缺少心光数据，请运行自定义心/实验/原版心光/build.ps1 -KeepBytes'}
        Copy-Item -LiteralPath $shin -Destination "$root/Bus/ShinNative.bytes"
    }
    if($id -eq 'Vergil945'){$include+=@('resource/skills','resource/vfx/vergilius','resource/sound/维吉里乌斯','resource/sound/生死局/维吉里乌斯','resource/sound/蜚蠊皇帝')}
    if($id -eq 'RienPartner'){$include+=@('resource/屋顶','resource/skill-audio','resource/sound','resource/voice-subtitles.json')}
    if($id -eq 'ValennaBattle'){$include+=@('resource/battle-scene','resource/skill-audio','resource/sound','resource/vfx','resource/voice-subtitles.json','resource/localization.json','resource/lucio-shows.json','resource/battle-dialogue.json','resource/skill-camera.json')}
    if($id -eq 'BusCombat'){$include+=@('resource','examples','tools/vfx-editor','tools/打开特效编辑器.cmd','工坊图片/封面.png','特效编辑器.html','接口手册.md','巴士风技能描述.md','Agent制作特效.md','完整版接入指南.md','README.md')}
    if($id -eq 'CustomBattleBg'){$include+=@('resource/status','共享战斗状态.md','接口文档.md')}
    if($id -eq 'DuoActionSlot'){$include+='接口文档.md'}
    foreach($path in $include){
        $dest="$root/$path"
        [void][IO.Directory]::CreateDirectory((Split-Path $dest))
        if(($id -eq 'ValennaBattle' -and $path -eq 'resource/vfx') -or
           ($id -eq 'Vergil945' -and $path -eq 'resource/vfx/vergilius')){
            # 旧金焰仍供离线分镜取材。仅跳过维导原心光帧，其他特效照常打包。
            foreach($file in [IO.Directory]::EnumerateFiles("$src/$path",'*','AllDirectories')){
                $key=[IO.Path]::GetRelativePath($src,$file).Replace('\','/')
                if($key -match '^resource/vfx/vergilius/glow/xin_glow_[0-9]{2}\.png$'){continue}
                [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName("$root/$key"))
                [IO.File]::Copy($file,"$root/$key",$false)
            }
            continue
        }
        Copy-Item -LiteralPath "$src/$path" -Destination $dest -Recurse
    }
    if($id -eq 'ValennaBattle'){
        & "$PSScriptRoot/Sync-StoryResources.ps1" -Item $root
    }
    if($id -eq 'BusCombat'){
        [IO.File]::WriteAllText("$root/tools/作者配置.json",'{"game":"","mod":"","skills":{},"scanLibrary":false}')
    }
    if($id -eq 'Vergil945'){Write-Host "$mod $number 仅本地开发";continue}
    $u=Get-Content -LiteralPath "$src/Uploader" -Encoding UTF8 -Raw|ConvertFrom-Json -AsHashtable
    $details=$u.Uploader.value
    if([string]$details.FileId -cne $number){throw "条目与工程不匹配 $id"}
    foreach($key in 'PreviewPath','ContentPath'){if([IO.Path]::IsPathRooted([string]$details[$key])){$details[$key]=''}}
    [IO.File]::WriteAllText("$root/Uploader",($u|ConvertTo-Json -Depth 20))
    Write-Host "$mod $number 已打包"
}
Write-Output "$Work/items"
