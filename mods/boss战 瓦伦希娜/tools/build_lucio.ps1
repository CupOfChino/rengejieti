param(
    [string]$WikiRoot
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$mod = Split-Path -Parent $PSScriptRoot
$project = Join-Path $mod 'Project_Depersonal'
$temp = Join-Path $mod 'temp'
$stage = Join-Path $temp ('lucio-build-' + [guid]::NewGuid())
$stagedProject = Join-Path $stage 'Project_Depersonal'
$source = Join-Path $mod 'resource/卢西奥'
$definition = Get-Content -LiteralPath (Join-Path $mod 'resource/lucio-shows.json') -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable
$modelKey = 'lucio_partner_model'
$portrait = 'lucio_partner_portrait'
$companionId = 885300
$utf8 = [Text.UTF8Encoding]::new($false)
$texture = 'Assets/Resources/Texture'
$mapPath = 'Assets/Resources/Config/InternalConfigure.txt'
$tables = [ordered]@{}
$lucioWords = [ordered]@{}
$roleFolder = "$texture/Charator/$modelKey"
$ghostFolder = "$texture/Effect/lucio_pose_echoes"
$wikiDesktop = Split-Path -Parent (Split-Path -Parent (Split-Path -Parent (Split-Path -Parent $mod)))
if (!$WikiRoot) {
    $localWiki = Join-Path (Split-Path -Parent (Split-Path -Parent $mod)) '巴士本地wiki'
    $WikiRoot = if (Test-Path -LiteralPath $localWiki -PathType Container) { $localWiki } else { $wikiDesktop }
}
$chapterAssets = Get-ChildItem -LiteralPath $WikiRoot -Directory -Filter '主线战斗9-42*_files' | Select-Object -First 1
if (!$chapterAssets) { throw "找不到 9-42 本地 Wiki 素材目录 $WikiRoot" }

function Read-Table([string]$Key) {
    Get-Content -LiteralPath (Join-Path $project "Assets/Resources/Config/Game/$Key.txt") -Raw -Encoding UTF8 |
        ConvertFrom-Json -AsHashtable
}

function Stage-Path([string]$Relative) {
    $path = Join-Path $stagedProject $Relative
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($path))
    $path
}

function Stage-Json([string]$Relative, $Record) {
    $text = $Record | ConvertTo-Json -Depth 55
    if ($Relative -eq 'Assets/Resources/Config/Game/Item/885314.txt') {
        # ES3 直接用 Read_int 读取 ResultFuncs 的枚举键，和伏特加的物品表相同。
        $text = $text -replace '("ResultFuncs": \{\r?\n[ \t]*)"2"(?=\s*:)', '${1}2'
        if ($text -notmatch '"ResultFuncs":\s*\{\s*2\s*:') { throw '教本缺少 ES3 可读的使用效果键 2' }
    }
    if ($Relative -eq $mapPath) { $text = $text -replace '(?m)^(\s*)"(\d+)"(?=\s*:)', '$1$2' }
    [IO.File]::WriteAllText((Stage-Path $Relative), $text + [Environment]::NewLine, $utf8)
}

function Stage-Copy([string]$Relative, [string]$Path) {
    [IO.File]::Copy($Path, (Stage-Path $Relative), $true)
    foreach ($suffix in '.rtmeta', '.rtview') {
        $old = Join-Path $project ($Relative + $suffix)
        if ([IO.File]::Exists($old)) { [IO.File]::Copy($old, (Stage-Path ($Relative + $suffix)), $true) }
    }
}

function Ref([int]$Type, [string]$Key) { [ordered]@{ ReferenceType = $Type; Key = $Key } }
function Text-Data([string]$Text) { [ordered]@{ TarKey = ''; SheetKey = ''; InputText = $Text; Characteristic = $null } }
function Empty-Ids([int]$Type) { [ordered]@{ Type = $Type; Ids = @() } }
function Stage-Table([string]$Key, $Record) { $tables["Assets/Resources/Config/Game/$Key.txt"] = $Record }
function Lucio-Text([string]$Key, [string]$Chinese, [string]$English, [bool]$Rules = $false) {
    $field = Text-Data $Chinese
    $field.TarKey = "valenna.lucio.$Key"
    $lucioWords[$field.TarKey] = @{ Field = $field; English = $English; Rules = $Rules }
    $field
}

$counts = @(2, 3, 3, 4, 2, 0)
if ($definition.shows.Count -ne $counts.Count) { throw '卢西奥的技能数应为 6' }
for ($index = 0; $index -lt $counts.Count; $index++) {
    $show = $definition.shows[$index]
    if ($show.id -ne 885301 + $index -or $show.contacts.Count -ne $counts[$index]) { throw "技能编号或伤害段数有误 $($show.name)" }
    foreach ($track in 'poses','movement','effects','contacts') {
        $last = -1
        foreach ($entry in $show[$track]) {
            if ($entry[0] -lt $last -or $entry[0] -gt $show.length) { throw "分镜帧号错误 $($show.name) $track" }
            if ($track -eq 'poses' -and !$definition.poses.Contains($entry[1])) { throw "未登记的姿势 $($entry[1])" }
            $last = $entry[0]
        }
    }
    if ($show.poses[0][0] -ne 0 -or $show.movement[0][0] -ne 0 -or $show.movement[-1][1] -ne 0) {
        throw "招式需要从原位起手并归位 $($show.name)"
    }
}

$oldMap = Get-Content -LiteralPath (Join-Path $project $mapPath) -Raw -Encoding UTF8
$mapRecord = ($oldMap -replace '(?m)^(\s*)(\d+)(?=\s*:)', '$1"$2"') | ConvertFrom-Json -AsHashtable
$map = $mapRecord.ResourceReferenceConfigure.value.ResourceMap
foreach ($type in '1001','1004','1005','1006','1007','1018','1023') {
    $map[$type] = @($map[$type] | Where-Object { $_.Key -notmatch '^(lucio_|valenna_lucio_)' })
}
function Register-Image([string]$Type, [string]$Relative) {
    $key = [IO.Path]::GetFileNameWithoutExtension($Relative)
    $map[$Type] += [ordered]@{ Key = $key; Path = $Relative.Substring(7, $Relative.Length - 11); Ext = '.png' }
}

$portraitPath = "$texture/HeadIcon/$portrait.png"
Stage-Copy $portraitPath (Join-Path $source '卢西奥头像.png')
Register-Image '1001' $portraitPath
$whiteMask = [Drawing.Imaging.ColorMatrix]::new([single[][]]@(
    [single[]]@(0,0,0,0,0), [single[]]@(0,0,0,0,0), [single[]]@(0,0,0,0,0),
    [single[]]@(0,0,0,1,0), [single[]]@(1,1,1,0,1)
))
$attributes = [Drawing.Imaging.ImageAttributes]::new()
try {
    $attributes.SetColorMatrix($whiteMask)
    foreach ($pose in $definition.poses.Keys) {
        $filename = if ($pose -eq 'skill3_11_12') { 'skill3_11,12' } else { $pose }
        $src = Join-Path $source "$filename.png"
        $relative = "$roleFolder/lucio_pose_$pose.png"
        Stage-Copy $relative $src
        Register-Image '1018' $relative
        $maskPath = "$ghostFolder/valenna_lucio_ghost_$pose.png"
        $image = [Drawing.Bitmap]::new($src)
        try {
            $x, $y = $definition.poses[$pose]
            if ($x -lt 0 -or $x -ge $image.Width -or $y -lt 0 -or $y -ge $image.Height) { throw "姿势锚点出界 $pose" }
            $bitmap = [Drawing.Bitmap]::new($image.Width, $image.Height, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
            $graphics = [Drawing.Graphics]::FromImage($bitmap)
            try {
                $graphics.CompositingMode = [Drawing.Drawing2D.CompositingMode]::SourceCopy
                $graphics.DrawImage($image, [Drawing.Rectangle]::new(0,0,$image.Width,$image.Height), 0, 0,
                    $image.Width, $image.Height, [Drawing.GraphicsUnit]::Pixel, $attributes)
                $bitmap.Save((Stage-Path $maskPath), [Drawing.Imaging.ImageFormat]::Png)
            } finally { $graphics.Dispose(); $bitmap.Dispose() }
        } finally { $image.Dispose() }
        foreach ($suffix in '.rtmeta', '.rtview') {
            $existing = Join-Path $project ($maskPath + $suffix)
            if ([IO.File]::Exists($existing)) { [IO.File]::Copy($existing, (Stage-Path ($maskPath + $suffix)), $true) }
        }
        Register-Image '1023' $maskPath
    }
} finally { $attributes.Dispose() }

if (-not ('ValennaBattle.IdleBreathPainter' -as [type])) {
    Add-Type -Path @((Join-Path $mod 'src/ValennaPoses.cs'), (Join-Path $PSScriptRoot 'IdleBreathPainter.cs'))
}
function Stage-LucioIdle([string]$SourcePose, [string]$FramePrefix, [bool]$Ready) {
    $idleSource = [Drawing.Bitmap]::new((Join-Path $source "$SourcePose.png"))
    $frames = @()
    if (!$Ready) { $frames += $SourcePose }
    try {
        $width = $idleSource.Width
        $height = $idleSource.Height
        $rect = [Drawing.Rectangle]::new(0,0,$width,$height)
        $original = [byte[]]::new($width * $height * 4)
        $argb = [Drawing.Imaging.PixelFormat]::Format32bppArgb
        $data = $idleSource.LockBits($rect, 'ReadOnly', $argb)
        try {
            for ($row = 0; $row -lt $height; $row++) {
                $pixel = [IntPtr]::Add($data.Scan0, $row * $data.Stride)
                [Runtime.InteropServices.Marshal]::Copy($pixel, $original, $row * $width * 4, $width * 4)
            }
        } finally { $idleSource.UnlockBits($data) }
        $startFrame = if ($Ready) { 0 } else { 1 }
        for ($frame = $startFrame; $frame -lt [ValennaBattle.ValennaPoses]::IdleBreathFrames; $frame++) {
            $pose = '{0}{1:D2}' -f $FramePrefix, $frame
            $relative = "$roleFolder/lucio_pose_$pose.png"
            $pixels = [ValennaBattle.IdleBreathPainter]::DrawLucio($original, $width, $height, $frame, $Ready)
            $bitmap = [Drawing.Bitmap]::new($width,$height,$argb)
            try {
                $data = $bitmap.LockBits($rect, 'WriteOnly', $argb)
                try {
                    for ($row = 0; $row -lt $height; $row++) {
                        $pixel = [IntPtr]::Add($data.Scan0, $row * $data.Stride)
                        [Runtime.InteropServices.Marshal]::Copy($pixels, $row * $width * 4, $pixel, $width * 4)
                    }
                } finally { $bitmap.UnlockBits($data) }
                $bitmap.Save((Stage-Path $relative), [Drawing.Imaging.ImageFormat]::Png)
            } finally { $bitmap.Dispose() }
            foreach ($suffix in '.rtmeta', '.rtview') {
                $old = Join-Path $project ($relative + $suffix)
                if ([IO.File]::Exists($old)) { [IO.File]::Copy($old, (Stage-Path ($relative + $suffix)), $true) }
            }
            Register-Image '1018' $relative
            $frames += $pose
        }
    } finally { $idleSource.Dispose() }
    $frames
}

$idleFrames = @(Stage-LucioIdle 'idle' 'idle_breath_' $false)
$readyFrames = @(Stage-LucioIdle 'skill3_3' 'ready_breath_' $true)

function Model-Clip([string]$Key, [string[]]$Poses, [bool]$Loop, [double]$Interval = 0.16) {
    [ordered]@{
        Key = $Key; IsLoop = $Loop; IsUseOldMode = $false; IntervalTime = $Interval; Sprites = $null
        SpriteDatas = @(foreach ($pose in $Poses) {
            [ordered]@{ Sprite = $null; AnimSprite = Ref 1018 "lucio_pose_$pose"; ShowCount = 1; ActiveChild = $false; ChildSprites = @() }
        })
    }
}

$modelRecord = Read-Table 'RoleModel/valenna_test_model'
$model = $modelRecord.Data.value
$model.ModelName = $modelKey
$model.Speaker = '卢西奥'
$model.HeadIcons[0].IconResference = Ref 1001 $portrait
$model.AnimationList = @(
    (Model-Clip 'idle' $idleFrames $true ([ValennaBattle.ValennaPoses]::IdleBreathInterval))
    (Model-Clip 'battle_idle' $idleFrames $true ([ValennaBattle.ValennaPoses]::IdleBreathInterval))
    (Model-Clip 'lucio_duel_ready' $readyFrames $true ([ValennaBattle.ValennaPoses]::IdleBreathInterval))
    (Model-Clip 'walk' 'move' $true)
    (Model-Clip 'move' 'move' $true)
    (Model-Clip 'attack' 'skill2_2' $false)
    (Model-Clip 'guard' 'gud' $false)
    (Model-Clip 'gethit' 'dmg' $false)
    (Model-Clip 'hurt' 'dmg' $false)
    (Model-Clip 'dodge' 'miss' $false)
    (Model-Clip 'death' 'retire' $false)
    (Model-Clip 'coma' 'retire' $false)
    foreach ($pose in $definition.poses.Keys) { Model-Clip "lucio_pose_$pose" $pose $true }
)
$model.PointPosDatas[0].AnimKeys = @($model.AnimationList.Key)
Stage-Json "Assets/Resources/Config/Game/RoleModel/$modelKey.txt" $modelRecord

$partnerRecord = Read-Table 'PartnerData/885101'
$partner = $partnerRecord.Data.value
$partner.PartnerId = $companionId
$partner.CharacterName = Lucio-Text 'Partner.Name' '卢西奥' 'Lucio'
$partner.CharacterDes = Lucio-Text 'Partner.Description' '蜘蛛巢 · 拇指子辈' 'House of Spiders · The Thumb Apprentice'
$partner.CustomTags = @('手指','拇指','蜘蛛巢')
$partner.HeadCoverIcon = Ref 1001 $portrait
$partner.CharacterIconReference = $partner.HeadCoverIcon
$partner.RoleModeName = $modelKey
$partner.ModelPathReference = Ref 10002 $modelKey
$partner.Strength = 65
$partner.Dexterity = 55
$partner.Constitution = 75
$partner.WillPower = 60
$partner.SkillSets = @($partner.SkillSets | Where-Object { $_.Id -in 101,102,201,203,301,302,403,405,501,502,601,603 })
($partner.SkillSets | Where-Object Id -eq 101).Value = 70
$partner.MythicalItemList = @()
foreach ($field in 'ItemBagList','ItemEquipmentList','ItemWeaponList','ItemBagBindList','ItemEquipmentBindList','ItemWeaponBindList','ItemPoolList') {
    $partner[$field] = Empty-Ids 7
}
$partner.Specialist = Empty-Ids 2
$partner.CharacterSkillList.Ids = @($definition.shows | ForEach-Object id)
$partner.AI.CommonActions = @()
. (Join-Path $PSScriptRoot 'lucio_rules_data.ps1')
. (Join-Path $PSScriptRoot 'lucio_books_data.ps1')
. (Join-Path $PSScriptRoot 'guard_data.ps1')
Stage-Table "PartnerData/$companionId" $partnerRecord

. (Join-Path $PSScriptRoot 'lucio_skill_text.ps1')
$skillText = @(
    'Sword of Palermo', 'Vertical Slash', 'Hunter', 'Sezionatura di Cervo', 'Measure with the Blade', 'I Will Protect'
)

for ($index = 0; $index -lt $definition.shows.Count; $index++) {
    $show = $definition.shows[$index]
    $isGuard = $index -eq 5
    $isCounter = $index -eq 4
    $isTechnique = $index -ge 4
    $resourceId = 130601 + $index
    $image = Get-ChildItem -LiteralPath $chapterAssets.FullName -File -Filter "*px-$resourceId.png" | Select-Object -First 1
    if (!$image) { throw "找不到技能图标 $resourceId" }
    $icon = "lucio_skill_$resourceId"
    $relative = "$texture/SkillIcon/$icon.png"
    Stage-Copy $relative $image.FullName
    Register-Image '1006' $relative

    $template = if ($isGuard) { 885151 } else { 885121 }
    $record = Read-Table "BattleSkill/$template"
    $skill = $record.Data.value
    $skill.Id = $show.id
    if ($isTechnique) { $skill.ActionType = 2; $skill.SkillType = 2 }
    if ($isGuard -or $isCounter) { $skill.TargetSelectDatas[0].TargetType = 1 }
    if ($isGuard) { $skill.HideInSkillSelectList = $true }
    $textKey = "BattleSkill.$($show.id)"
    $skill.Name = Lucio-Text "$textKey.Name" $show.name $skillText[$index]
    $rules = Get-LucioSkillRules $show
    $skill.Description = Lucio-Text "$textKey.Description" $rules.Zh $rules.En $true
    $skill.EffectDesc = Text-Data ''
    $skill.ShowPriority = 13 - $index
    $skill.BuffsLink = $rules.Links
    $skill.ShowCheck = @([ordered]@{
        __type = 'BattleSkillEvent.FilterCheck,Assembly-CSharp'; FilterType = 3
        SelfTraitFilter = [ordered]@{ TraitFilter = @([ordered]@{ FilterType = 0; TraitId = 885321; Not = $false }) }
        CompareType = 3; CompareValue = 0
    })
    $skill.NeedDice = !$isTechnique
    if ($isTechnique) { $skill.DiceConfig = $null }
    if (!$isGuard) {
        $skill.CustomDamage.Value = "1D$($show.dice[0])"
        $skill.CustomDamage.DB_Bonus = 1
    }
    $skill.NeedDamage = $false
    $skill.DirectDamage = $false
    $skill.UseWeaponDamage = $false
    $skill.UseWeaponDiceConfig = $false
    $skill.EffectList = @()
    $skill.UseCustomIcon = $true
    $skill.BattleSkillIcon = "UI/Textures/Icon/Skill/$icon"
    $skill.BattleSkillIconReference = Ref 1006 $icon
    $skill.UseCustomSkillElementIcon = $true
    $skill.CustomSkillElementIconPath = $skill.BattleSkillIcon
    $skill.CustomSkillElementIconReference = $skill.BattleSkillIconReference
    $skill.BindingCharacter = $false
    $skill.BindingCharacters = $false
    $skill.BindingCharacterId = 0
    $skill.BindingHero = $false
    $skill.BindingDataList = @()
    Stage-Table "BattleSkill/$($show.id)" $record
}

if (-not ('ValennaBattle.StrikeProfiles' -as [type])) {
    Add-Type -Path (Join-Path $mod 'src/StrikeProfiles.cs')
}
. (Join-Path $PSScriptRoot 'format_rules.ps1')
. (Join-Path $PSScriptRoot 'english.ps1')
$null = Format-ValennaRules $tables
$lexiconPath = Join-Path $mod 'resource/localization.json'
$lexicon = Get-Content -LiteralPath $lexiconPath -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable
foreach ($id in 885310..885313) { [void]$lexicon.Remove("valenna.lucio.Item.$id.Description") }
foreach ($entry in $lucioWords.GetEnumerator()) {
    $word = $entry.Value
    $zh = $word.Field.InputText
    $en = if ($word.Rules) { Format-ValennaEnglishRule $word.English } else { $word.English }
    $word.Field.InputText = $zh
    $lexicon[$entry.Key] = [ordered]@{ zh = $zh; en = $en }
}
foreach ($entry in $tables.GetEnumerator()) { Stage-Json $entry.Key $entry.Value }
$stagedLexicon = Join-Path $stage 'localization.json'
[IO.File]::WriteAllText($stagedLexicon, ($lexicon | ConvertTo-Json -Depth 7) + [Environment]::NewLine, $utf8)

Stage-Json $mapPath $mapRecord
Stage-Copy 'Project.rtmeta' (Join-Path $project 'Project.rtmeta')
$sync = Join-Path (Split-Path -Parent $mod) '跑团伙伴/tools/sync_editor_textures.ps1'
& $sync -ProjectPath $stagedProject -TextureFolders 'Charator','Effect','HeadIcon','SkillIcon','ItemIcon','BuffIcon','MythologicalObj'

$changed = [Collections.Generic.List[object]]::new()
$files = @(
    foreach ($file in Get-ChildItem -LiteralPath $stagedProject -Recurse -File) {
        $relative = [IO.Path]::GetRelativePath($stagedProject, $file.FullName)
        @{ Source = $file.FullName; Destination = (Join-Path $project $relative); Key = $relative }
    }
    @{ Source = $stagedLexicon; Destination = $lexiconPath; Key = 'resource/localization.json' }
)
try {
    foreach ($file in $files) {
        $key = $file.Key
        $destination = $file.Destination
        $hash = (Get-FileHash -LiteralPath $file.Source).Hash
        $backup = $null
        if ([IO.File]::Exists($destination)) {
            if ((Get-FileHash -LiteralPath $destination).Hash -eq $hash) { continue }
            $backup = Join-Path $stage "previous/$key"
            [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($backup))
            [IO.File]::Copy($destination, $backup)
        }
        $changed.Add(@{ Path = $destination; Backup = $backup })
        [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination))
        [IO.File]::Copy($file.Source, $destination, $true)
        if ((Get-FileHash -LiteralPath $destination).Hash -ne $hash) { throw "写入校验失败 $key" }
    }
} catch {
    foreach ($entry in $changed) {
        if ($entry.Backup) { [IO.File]::Copy($entry.Backup, $entry.Path, $true) }
        else { [IO.File]::Delete($entry.Path) }
    }
    throw
}

$resolved = (Resolve-Path -LiteralPath $stage).Path
$resolvedTemp = (Resolve-Path -LiteralPath $temp).Path
if (!(Split-Path -Parent $resolved).Equals($resolvedTemp, [StringComparison]::OrdinalIgnoreCase)) { throw '暂存路径错误' }
Remove-Item -LiteralPath $resolved -Recurse
Write-Output "卢西奥：已校验 6 项技能、$($definition.poses.Count) 个姿势和动作表，写入 $($changed.Count) 个文件"
