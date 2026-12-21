param(
    [string]$GameRoot='E:/SteamLibrary/steamapps/common/Depersonalization',
    [string]$BepInEx='E:/SteamLibrary/steamapps/workshop/content/1477070/2925170762/BepInEx/core'
)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$mods=Split-Path -Parent $root
$gameData=Join-Path $GameRoot 'Depersonalization-Release_Data'
$managed=Join-Path $gameData 'Managed'
$tables=Join-Path $gameData 'StreamingAssets/Game'
$build=Join-Path $root ('temp/可直接删除/里恩构建与挂载-'+(Get-Date -Format yyyyMMdd)+'/里恩伙伴构建-'+[guid]::NewGuid())
$project=Join-Path $build 'Project_Depersonal'
$cfg=Join-Path $project 'Assets/Resources/Config'
$sample=Join-Path $mods 'boss战 瓦伦希娜/Project_Depersonal'
$profile=Get-Content -LiteralPath "$root/resource/伙伴.json" -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable
if ($profile.id -ne 886101 -or $profile.model -ne 'rien_partner_model') { throw '请同步更新伙伴标识和插件' }
function Write-RienJson($Path,$Value) {
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($Path))
    $json=ConvertTo-Json -InputObject $Value -Depth 48
    if ($Path -eq "$cfg/InternalConfigure.txt") {
        # 原版 ES3 的枚举值作键时直接读取数字。
        $json=$json -replace '(?m)^(\s*)"(\d+)"(?=\s*:)','$1$2'
    }
    [IO.File]::WriteAllText($Path,$json+[Environment]::NewLine,[Text.UTF8Encoding]::new($false))
}
function New-RienText([string]$Field) {
    [ordered]@{TarKey="rien.partner.$Field";SheetKey='';InputText=$profile.text[$Field][0];Characteristic=$null}
}
function New-RienClip([string]$Name,[string[]]$Sequence,[bool]$Loop=$false,[double]$Interval=0.1) {
    $frames=@(foreach($pose in $Sequence) {
        if (!(Test-Path -LiteralPath "$char/rien_p_$pose.png")) {throw "缺少 $pose"}
        [ordered]@{Sprite=$null; AnimSprite=[ordered]@{ReferenceType=1018;Key="rien_p_$pose"};ShowCount=1;ActiveChild=$false;ChildSprites=@()}
    })
    [ordered]@{Key=$Name;IsLoop=$Loop;IsUseOldMode=$false;IntervalTime=$Interval;Sprites=$null;SpriteDatas=$frames}
}
[void][IO.Directory]::CreateDirectory($build)
. "$PSScriptRoot/partner_frames.ps1"
$head=Join-Path $project 'Assets/Resources/Texture/HeadIcon'
[void][IO.Directory]::CreateDirectory($head)
[IO.File]::Copy("$root/resource/头像/$($profile.portrait).png","$head/$($profile.portrait).png")
# 取原版空手伙伴字段，清掉模板携带、解锁条件和特质。
$record=Get-Content -LiteralPath "$tables/PartnerData/6.txt" -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable
$a=$record.Data.value
$a.PartnerId=$profile.id
$a.DefaultUnLock=$true
$a.CanControlInBattle=$true
$a.ModuleKey=''
$a.UseNamePool=$false
$a.CharacterId=0
$a.CharacterName=New-RienText 'name'
$a.CharacterDes=New-RienText 'description'
$a.RoleModeName=$profile.model
$a.ModelPathReference=[ordered]@{ReferenceType=10002;Key=$profile.model}
$a.HeadCoverIcon=[ordered]@{ReferenceType=1001;Key=$profile.portrait}
$a.CharacterIconReference=$a.HeadCoverIcon
foreach ($entry in $profile.stats.GetEnumerator()) {$a[$entry.Key]=[int]$entry.Value}
$a.SkillSets=@(foreach($entry in $profile.skills.GetEnumerator()) {
    [ordered]@{Id=[int]$entry.Key; Value=[int]$entry.Value}
})
foreach($key in 'MythicalItemList','MagicUnlockList','EndingKeys','ExItems','CharacterNamePool','BattleTips','CharacterTags') {$a[$key]=@()}
foreach($key in 'ItemBagList','ItemEquipmentList','ItemWeaponList','ItemBagBindList','ItemEquipmentBindList','ItemWeaponBindList','ItemPoolList','Specialist','Magiclist','Bufflist','MonsterSkillList','CharacterSkillList') {
    $a[$key].Ids=@()
}
$a.CustomTags=$profile.tags
$a.BaseWeapon=100
$a.Armor=0
$a.MinItemCount=0
$a.MaxItemCount=0
Write-RienJson "$cfg/Game/PartnerData/$($profile.id).txt" $record

# 仅复用卢西奥工程的原生音效和碰撞结构，不引用他的模型、技能或物品。
$role=Get-Content -LiteralPath "$sample/Assets/Resources/Config/Game/RoleModel/lucio_partner_model.txt" -Encoding UTF8 -Raw | ConvertFrom-Json -AsHashtable
$model=$role.Data.value
$model.ModelName=$profile.model
$model.Speaker=$profile.text.name[0]
$model.HeadIcons[0].IconResference=$a.HeadCoverIcon
$model.AnimationList=@(
    foreach ($prefix in '','open_') {
        $breathing=@(foreach ($n in 0..23) { "${prefix}idle_$n" })
        foreach ($key in 'idle','battle_idle','sp_idle') { New-RienClip ($prefix+$key) $breathing $true 0.125 }
        $travel=@(foreach ($n in 0,1,2,1) { "${prefix}move_$n" })
        foreach ($key in 'move','walk','run') { New-RienClip ($prefix+$key) $travel $true }
        $base=[ordered]@{
            attack=@('tuck','spread','spread','reach','idle_0')
            cast=@('reach','tuck','spread','reach','idle_0')
            shoot=@('tuck','spread','reach','idle_0')
            guard=@('guard','guard','guard','idle_0')
        }
        foreach ($key in $base.Keys) { New-RienClip ($prefix+$key) @(foreach ($id in $base[$key]) { $prefix+$id }) }
        foreach ($key in 'gethit','hurt','dodge','death') {
            $srcKey=if ($key -eq 'hurt') {'gethit'} else {$key}
            if ($key -eq 'death') {
                New-RienClip ($prefix+$key) $sequences[$prefix+$srcKey] $false (1.0/30)
            } else {
                # 用第一张反应切图，跳过旧的待机、退步、回弹。旧精灵键用于存量资源兼容。
                $still=($sequences[$prefix+$srcKey])[3]
                New-RienClip ($prefix+$key) @($still) $false 0.20
            }
        }
        New-RienClip ($prefix+'coma') @($sequences[$prefix+'death'][-1]) $true
    }
)
$model.PointPosDatas[0].AnimKeys=@($model.AnimationList.Key)
Write-RienJson "$cfg/Game/RoleModel/$($profile.model).txt" $role
$map=[ordered]@{}
foreach ($group in @(@('1001',$head),@('1018',$char))) {
    $map[$group[0]]=@(foreach ($file in Get-ChildItem -LiteralPath $group[1] -File -Filter '*.png' | Sort-Object Name) {
        $path=[IO.Path]::GetRelativePath("$project/Assets",$file.FullName).Replace('\','/')
        [ordered]@{Key=$file.BaseName; Path=$path.Substring(0,$path.Length-4); Ext='.png'}
    })
}
Write-RienJson "$cfg/InternalConfigure.txt" ([ordered]@{ResourceReferenceConfigure=[ordered]@{
    __type='ResourceReferenceConfigure,Assembly-CSharp'; value=[ordered]@{ResourceMap=$map}
}})
[IO.File]::Copy("$sample/Project.rtmeta","$project/Project.rtmeta")
& py -3.11 -B -X utf8 "$root/tools/combat_data.py" $project
if ($LASTEXITCODE -ne 0) {throw '生成里恩战斗数据失败'}
# 旧头像仍占原来的编辑器序号。新剧情头像追加在旧贴图之后，避免改变物品、技能和场景的资源 ID。
$portraitFiles=@(Get-ChildItem -LiteralPath $head -File -Filter 'rien_prologue_*.png' | Sort-Object Name | ForEach-Object { 'HeadIcon/'+$_.Name })
$textureOrder=@('Charator',"HeadIcon/$($profile.portrait).png",'ItemIcon','MythologicalObj','BuffIcon','SkillIcon','SceneTexture')+$portraitFiles
& "$mods/跑团伙伴/tools/sync_editor_textures.ps1" -Managed $managed -ProjectPath $project -TextureFolders $textureOrder

$dotnet=Join-Path (Split-Path -Parent $mods) 'tools-external/dotnet'
$compiler=Join-Path $dotnet 'sdk/8.0.425/Roslyn/bincore/csc.dll'
[void][IO.Directory]::CreateDirectory("$build/plugins")

$compilerArgs=@('-target:library','-nostdlib+','-langversion:latest','-nologo','-optimize+','-deterministic+',
    "-out:$build/plugins/RienPartner.dll","-resource:$build/text.json,Rien.Text.json")
foreach ($folder in $managed,$BepInEx) {
    $compilerArgs+=@(Get-ChildItem -LiteralPath $folder -File -Filter '*.dll' | Where-Object Name -ne '0Harmony20.dll' | ForEach-Object { "-r:$($_.FullName)" })
}
$compilerArgs+=@(Get-ChildItem -LiteralPath $hd -Filter '*.png' -File | Sort-Object Name | ForEach-Object { "-resource:$($_.FullName),Rien.HD.$($_.Name)" })
# 存档按 UniqueKey 派生的编号读物品。仅索引这次打包的物品表，以便首次读档时按需载入。
$itemKeys=[ordered]@{}
foreach($file in Get-ChildItem -LiteralPath "$project/Assets/Resources/Config/Game/Item" -File -Filter '*.txt' | Sort-Object Name){
    $text=[IO.File]::ReadAllText($file.FullName)
    $item=($text -replace '(?m)^(\s*)(\d+)(?=\s*:)', '$1"$2"' | ConvertFrom-Json -AsHashtable -Depth 128).Data.value
    if([string]$item.ItemId -cne $file.BaseName){throw "里恩物品表号不匹配 $($file.Name)"}
    if(!$item.UniqueKey){continue}
    if($itemKeys.Values -ccontains $item.UniqueKey){throw "里恩物品键重复 $($item.UniqueKey)"}
    $itemKeys[$file.BaseName]=$item.UniqueKey
}
if(!$itemKeys.Count){throw '里恩物品索引为空'}
[IO.File]::WriteAllText("$build/item-keys.json",(ConvertTo-Json -InputObject $itemKeys -Compress),[Text.UTF8Encoding]::new($false))
$compilerArgs+="-resource:$build/item-keys.json,Rien.ItemKeys.json"
$compilerArgs+="-resource:$root/resource/屋顶/战前/S950B.json,Rien.Roof.S950B.json"
$compilerArgs+="-r:$mods/巴士战斗框架/plugins/BusCombat.dll"
foreach($pose in Get-ChildItem -LiteralPath "$root/resource/sd/左脸/面具演出" -Filter '*.png' -File | Sort-Object Name){
    $compilerArgs+="-resource:$($pose.FullName),Rien.Cinema.$($pose.Name)"
}
$compilerArgs+="-resource:$root/resource/sd/左脸/持柄与衔接/skill1_6_#9222.png,Rien.Cinema.grip.png"
$compilerArgs+="-resource:$root/resource/屋顶/镜头.js,Rien.Cinema.track"
$compilerArgs+="-resource:$root/resource/屋顶/飘词.js,Rien.Cinema.lyrics"
$compilerArgs+="-resource:$root/resource/屋顶/飘词.png,Rien.Cinema.glyphs"
$compilerArgs+="-resource:$root/resource/状态图标/同场其他状态/Gebura之刃.png,Rien.Cinema.ira.png"
& node "$root/tools/finale.cjs" --check
if($LASTEXITCODE -ne 0){throw '终局分镜不一致，请运行 node tools/finale.cjs 重新生成'}
$compilerArgs+="-resource:$root/resource/屋顶/终局.js,Rien.Cinema.finale"
foreach($piece in Get-ChildItem -LiteralPath "$root/resource/屋顶/终局" -File -Filter '*.png'){
    $compilerArgs+="-resource:$($piece.FullName),Rien.Cinema.end.$($piece.Name)"
}
$compilerArgs+=@(Get-ChildItem -LiteralPath "$root/src" -Filter '*.cs' -File | Sort-Object Name | ForEach-Object { $_.FullName })
& py -3.11 -B -X utf8 "$root/tools/pack_film.py" "$build/film"
if ($LASTEXITCODE -ne 0) {throw '高速分镜转换失败'}
foreach($media in Get-ChildItem -LiteralPath "$root/resource/战斗/演出" -File -ErrorAction SilentlyContinue){
    $file=Join-Path "$build/film" $media.Name
    if (!(Test-Path -LiteralPath $file)) {$file=$media.FullName}
    $compilerArgs+="-resource:$file,Rien.Show.$($media.Name)"
}
foreach($chunk in Get-ChildItem -LiteralPath "$build/film" -File -Filter '*.part' | Sort-Object Name){
    $compilerArgs+="-resource:$($chunk.FullName),Rien.Show.$($chunk.Name)"
}
foreach($poseFile in Get-ChildItem -LiteralPath "$root/resource/战斗/演出/poses" -File -Filter '*.png' | Sort-Object Name){
    $compilerArgs+="-resource:$($poseFile.FullName),Rien.Show.poses.$($poseFile.Name)"
}
foreach ($i in 0..2) {
    $compilerArgs+="-resource:$root/resource/战斗/BuffIcon/rien_buff_$($i+886163).png,Rien.Show.unlock$($i+1).png"
}
# 与自定义心共用原图。随本插件嵌入，不需要额外安装自定义心。
for ($i=1;$i -le 20;$i++){
    $seq=$i.ToString("00")
    $flame=Join-Path $mods "自定义心/Project_Depersonal/Assets/Resources/Texture/ExtraAnim/xin_glow_$seq.png"
    if (![IO.File]::Exists($flame)) {throw "缺少心的第 $seq 帧"}
    $compilerArgs+="-resource:$flame,Rien.Show.heart$seq.png"
}
[IO.File]::WriteAllLines("$build/compile.rsp", [string[]]($compilerArgs | ForEach-Object {'"'+$_+'"'}), [Text.UTF8Encoding]::new($false))
& "$dotnet/dotnet.exe" $compiler "@$build/compile.rsp"
if($LASTEXITCODE -ne 0){throw '伙伴插件编译失败'}
Write-Output "构建目录 $build"
# 只落盘本次生成的文件。已有文件先留副本，核对失败时恢复。
$changed=[Collections.Generic.List[object]]::new()
try {
    foreach($source in Get-ChildItem -LiteralPath $project,"$build/plugins" -File -Recurse) {
        $rel=[IO.Path]::GetRelativePath($build,$source.FullName)
        $dst=Join-Path $root $rel
        $sha=(Get-FileHash -LiteralPath $source.FullName).Hash
        $copy=$null
        if ([IO.File]::Exists($dst)) {
            if ((Get-FileHash -LiteralPath $dst).Hash -eq $sha) {continue}
            $copy=Join-Path "$build/上版" $rel
            [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($copy))
            [IO.File]::Copy($dst,$copy)
            if ((Get-FileHash -LiteralPath $copy).Hash -ne (Get-FileHash -LiteralPath $dst).Hash) {throw "备份出错 $rel"}
        }
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dst))
        $changed.Add(@{path=$dst;backup=$copy})
        [IO.File]::Copy($source.FullName,$dst,$true)
        if ((Get-FileHash -LiteralPath $dst).Hash -ne $sha) {throw "写入错误 $rel"}
    }
} catch {
    foreach ($change in $changed) {
        if ($change.backup) { [IO.File]::Copy($change.backup,$change.path,$true) }
        elseif ([IO.File]::Exists($change.path)) { [IO.File]::Delete($change.path) }
    }
    throw
}
Write-Output "伙伴 $($a.PartnerId)，动作 $($model.AnimationList.Count) 组，本次变更 $($changed.Count) 个文件"
