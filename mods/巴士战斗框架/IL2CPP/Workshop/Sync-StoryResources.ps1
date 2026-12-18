#requires -Version 7.2
# 仅在打包副本补齐原生资源表。订阅目录和开发工程仅供只读核对。
param([Parameter(Mandatory)][string]$Item,[switch]$CheckOnly)
$ErrorActionPreference='Stop'
$dir=(Get-Item -LiteralPath $Item).FullName
if((Split-Path $dir -Leaf) -cne '3845388588'){throw '瓦伦希娜条目号不匹配'}
if(!$CheckOnly){
    $temp=Join-Path (Get-Item $PSScriptRoot).Parent.Parent.FullName 'temp'
    if(!$dir.StartsWith("$temp\",[StringComparison]::OrdinalIgnoreCase) -or !$dir.EndsWith('\pack\items\3845388588')){throw '只能生成候选包的索引'}
    for($p=[IO.DirectoryInfo]::new("$dir\Project_Depersonal\Assets\Resources\Config");$p;$p=$p.Parent){
        if($p.LinkTarget){throw '索引目录不能是链接'}
    }
}
$root=Join-Path $dir 'Project_Depersonal\Assets'
$path=Join-Path $root 'Resources\Config\InternalConfigure.txt'
if((Get-Item -LiteralPath $path).LinkTarget){throw '索引不能是链接'}
$doc=([IO.File]::ReadAllText($path) -replace '(?m)^(\s*)([0-9]+):','$1"$2":') | ConvertFrom-Json -AsHashtable
$map=$doc.ResourceReferenceConfigure.value.ResourceMap
if(!$map -or !$map['1018']){throw '缺失角色资源表'}
$required=@(
    @('1','Audio/BGM','valenna_*.mp3',2),
    @('1001','Texture/HeadIcon','valenna_story_*.png',7),
    @('1001','Texture/HeadIcon','vergilius_portrait.png',1),
    @('1004','Texture/ItemIcon','vergilius_dagger_icon.png',1),
    @('1006','Texture/SkillIcon','vergilius_move_*.png',5),
    @('1007','Texture/BuffIcon','vergilius_heat.png',1),
    @('1018','Texture/Charator/vergilius_guide','vergilius_*.png',28)
)
$total=0
$added=0
foreach($spec in $required){
    $type,$folder,$pattern,$minimum=$spec
    $files=@(Get-ChildItem -LiteralPath "$root/Resources/$folder" -File -Filter $pattern|Sort-Object Name)
    if($files.Count -lt $minimum){throw "$folder 缺少 $pattern"}
    foreach($file in $files){
        $key=$file.BaseName
        $relative="Resources/$folder/$key"
        $found=@($map[$type]|Where-Object {$_ -and $_.Key -eq $key})
        if(!$found.Count){
            if($CheckOnly){throw "资源未登记 $type $key"}
            if(!$map.Contains($type)){$map[$type]=@()}
            $map[$type]+=[ordered]@{Key=$key;Path=$relative;Ext=$file.Extension}
            $added++
        }elseif($found.Count -ne 1 -or $found[0].Key -cne $key -or $found[0].Path -cne $relative -or $found[0].Ext -cne $file.Extension){
            throw "资源映射冲突 $type $key"
        }
        if(!$file.Length){throw "空文件 $key"}
        $total++
    }
}
foreach($key in 'valenna_thumbs_down','valenna_and_day_passes'){
    if(@($map['1']|Where-Object {$_.Key -ceq $key}).Count -ne 1 -or !(Test-Path -LiteralPath "$root/Resources/Audio/BGM/$key.mp3")){throw "缺少剧情音乐 $key"}
}
if($added){
    # 游戏的 ES3 格式要求字典的数字键不带双引号。
    $text=($doc|ConvertTo-Json -Depth 30) -replace '(?m)^(\s*)"([0-9]+)":','$1$2:'
    [IO.File]::WriteAllText($path,$text+[Environment]::NewLine,[Text.UTF8Encoding]::new($false))
}
Write-Host "已核对 $total 项剧情和维吉里乌斯资源，补登 $added 项。"
