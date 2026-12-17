param(
    [string]$GameTables = 'E:\SteamLibrary\steamapps\common\Depersonalization\Depersonalization-Release_Data\StreamingAssets\Game',
    [string]$ModelExample = 'E:\SteamLibrary\steamapps\workshop\content\1477070\3761894107\Project_Depersonal\Assets\Resources\Config\Game\RoleModel\Don.txt',
    [switch]$CocoPrayerOnly,
    [switch]$DoctorAndYeliuOnly,
    [switch]$HitAndPersonalityOnly,
    [switch]$HitGesturesOnly,
    [switch]$TraitFontOnly,
    [Alias('RunOnly')][switch]$MovementOnly,
    [switch]$StandingIdleOnly,
    [switch]$Es3TextOnly
)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$assets=[IO.Path]::GetFullPath((Join-Path $root 'Project_Depersonal/Assets'))
$config=Join-Path $assets 'Resources/Config'
$game=Join-Path $config 'Game'
$refCo=Join-Path $root '../可视化攻击目标/Project_Depersonal/Assets/Resources/Config'
$utf8=[Text.UTF8Encoding]::new($false)
$gap=[Environment]::NewLine*2
$runProfiles=Import-PowerShellDataFile (Join-Path $PSScriptRoot 'partner_run_profiles.psd1')
. (Join-Path $PSScriptRoot 'partner_standing_idle.ps1')

function Read-Data([string]$Path){
    (Get-Content -Raw -LiteralPath $Path -Encoding UTF8 | ConvertFrom-Json -AsHashtable)['Data']
}
function Convert-Es3Text([string]$Body){
    # 本机 ES3JSONReader 也把弯双引号当作字符串边界。
    $Body.Replace([char]0x201C,[char]0x300C).Replace([char]0x201D,[char]0x300D)
}
function Write-Utf8([string]$Path,[string]$Body){
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($Path))
    [IO.File]::WriteAllText($Path,(Convert-Es3Text $Body)+[Environment]::NewLine,$utf8)
}
function Write-Table([string]$Dir,[string]$Key,$Record){
    Write-Utf8 (Join-Path $game "$Dir/$Key.txt") ([ordered]@{Data=(Order-EasySaveType $Record)}|ConvertTo-Json -Depth 55)
}
function Order-EasySaveType($Node){
    if($Node -is [Collections.IDictionary]){
        $ordered=[ordered]@{}
        # ES3 在 value 之前读取类型标记。含多态对象的子表也遵守相同顺序。
        if($Node.Contains('__type')){$ordered['__type']=$Node['__type']}
        foreach($key in $Node.Keys){
            if($key -ne '__type'){$ordered[$key]=Order-EasySaveType $Node[$key]}
        }
        return $ordered
    }
    if($Node -is [Collections.IList]){
        return ,@(foreach($item in $Node){Order-EasySaveType $item})
    }
    return $Node
}
function Text-Data([string]$Content){[ordered]@{TarKey='';SheetKey='';InputText=$Content;Characteristic=$null}}
function Asset-Ref([int]$Kind,[string]$Key){[ordered]@{ReferenceType=$Kind;Key=$Key}}
function Data-Ids([int[]]$Ids){[ordered]@{Type=7;Ids=@($Ids)}}
function Format-Warning([string]$Message){'<color=#FF7568><b>【警告】</b></color> <color=#FFC68C>'+$Message+'</color>'}
function Format-Flavor([string]$Line,[switch]$NativeSize){
    $formatted='<color=#BC925F><i>'+$Line+'</i></color>'
    if($NativeSize){return $formatted}
    '<size=22>'+$formatted+'</size>'
}
function Copy-Tree($Value){$Value|ConvertTo-Json -Depth 55 -Compress|ConvertFrom-Json -AsHashtable}

if($Es3TextOnly){
    foreach($file in Get-ChildItem -LiteralPath $game -File -Recurse -Filter '*.txt'){
        $body=[IO.File]::ReadAllText($file.FullName)
        $updated=Convert-Es3Text $body
        if($updated -cne $body){[IO.File]::WriteAllText($file.FullName,$updated,$utf8)}
    }
    return
}

if($TraitFontOnly){
    foreach($file in Get-ChildItem -LiteralPath (Join-Path $game 'Trait') -File -Filter '*.txt'){
        $record=Read-Data $file.FullName
        $description=$record.value.Localization_Des
        if($description.InputText -notmatch '</?size(?:=[^>]+)?>'){continue}
        $description.InputText=$description.InputText -replace '</?size(?:=[^>]+)?>',''
        Write-Table 'Trait' $file.BaseName $record
    }
    Write-Output '已让伙伴特质风味文字沿用原版字号'
    return
}

$roster=@(
    @{Id=884101; Key='table_dorothy'; Name='多洛莉丝'; Str=25; Con=45; Dex=50; Int=75; Pow=50;
      Skill=@(25,30,40,30,53,53,58,63,80,60,40,60); Gear=884111; Spell=884121; Fx='table_fireball';
      Bio='热爱探险的贵族小姐。她将雕着古老符记的戒指带在身上，试着理解那些家书里无法说清的东西。';
      Note='神秘学检定失败时，火球会反噬施法者。'; Flavor='有些遗产不是财富，而是命运。'},
    @{Id=884102; Key='table_coco'; Name='可可'; Str=35; Con=45; Dex=50; Int=70; Pow=60;
      Skill=@(25,30,40,30,55,55,55,40,55,50,35,60); Gear=884112; Spell=884122; Fx='table_dispel';
      Bio='离开教会外出历练的见习神官。她在陌生的城镇停下来布道，也为路上受惊的人留一会儿。';
      Note='驱散需先吟唱一轮。流血和燃烧仍须另行处理。'; Flavor='握紧权杖，虔诚祈祷，主就会回应你的请求。'}
)
$magicGear=Read-Data (Join-Path $GameTables 'Item/10402.txt')
$caneGear=Read-Data (Join-Path $GameTables 'Item/1038.txt')
$attribute=Copy-Tree $caneGear.value.EquipmentConfigData.Arrts[0]
$fieldSlots=@(101,102,201,203,301,302,403,405,501,502,601,603)
$idleCounts=@(9,6,11,6)
$spellChoreography=Import-PowerShellDataFile (Join-Path $PSScriptRoot 'partner_spell_choreography.psd1')
$personalityProfiles=Import-PowerShellDataFile (Join-Path $PSScriptRoot 'partner_personality.psd1')
. (Join-Path $PSScriptRoot 'partner_content.ps1')
. (Join-Path $PSScriptRoot 'partner_second_wave.ps1')
. (Join-Path $PSScriptRoot 'partner_detective_pair.ps1')
. (Join-Path $PSScriptRoot 'partner_doctor_and_yeliu.ps1')

function Add-Item($c,[bool]$Staff){
    $item=if($Staff){Copy-Tree $caneGear}else{Copy-Tree $magicGear}
    $data=$item.value
    $data.ItemId=$c.Gear
    $data.UniqueKey=$null
    $name=if($Staff){'教会权杖'}else{'魔力戒指'}
    $effect=if($Staff){
        '意志 +10，普通攻击基础伤害 1D4。习得驱散、圣光、圣壁。施法消耗的魔法值蓄入权杖，下次普通攻击命中时追加等量法术伤害，行动结束时清空。'
    }else{
        '魔法值上限 +8。习得火球术、屏障术、造雾术、祝福术。理智低于 65 时，战斗轮开始恢复 1 点，每场最多 2 点，每个副本最多 5 点。'
    }
    $data.ItemName=Text-Data $name
    $data.ItemDes=Text-Data $c.Flavor
    $data.ItemEffectDes=Text-Data $effect
    $data.IconPath=$null
    $data.IconPathReference=Asset-Ref 1004 ($c.Key+'_gear')
    $data.IsBindCharacter=$true
    $data.IsCantDisboard=$true
    foreach($key in 'ItemStaticAffixList','ItemDynamicAffixList','ItemAttrValue','BuffsLink','Terms','GetItemOpts','EndingOpts'){$data[$key]=@()}
    $data.MythicalId=0
    $data.EditorSheetKey=$null
    $equipment=$data.EquipmentConfigData
    $equipment.InfoDatas=Copy-Tree $magicGear.value.EquipmentConfigData.InfoDatas
    $spells=if($Staff){@(884122,884126,884127)}else{@(884121,884123,884124,884125)}
    foreach($event in $equipment.InfoDatas){
        $template=Copy-Tree $event.BaseOptions[0]
        $event.BaseOptions=@(foreach($id in $spells){
            $option=Copy-Tree $template
            $option.Magic.Id=$id
            $option
        })
    }
    $equipment.EnableOverrideDesc=$true
    $equipment.OverrideDesc=Text-Data ($effect+$gap+(Format-Warning $c.Note))
    $equipment.Skills=@()
    $equipment.Arrts=@()
    if($Staff){
        $will=Copy-Tree $attribute
        $will.RoleAttr.Type=4
        $will.RoleAttr.Value='10'
        $equipment.Arrts=@($will)
        $equipment.Damage.Value='1D4'
        $equipment.Damage.DB_Bonus=0
        $equipment.Damage.UseCommonEffect=$true
        $equipment.Damage.CommonEffectId=1
    }
    Write-Table 'Item' "$($c.Gear)" $item
}
function New-FrameEffect([string]$Name,[bool]$Self,[double]$Time){
    $record=[ordered]@{Duration=$Time;EffectShows=@(
        [ordered]@{__type='MOD.PlayRoleEffectData,Assembly-CSharp';IsSelf=$Self;UseFrameEffect=$true;
          FxPath=$null;FxPathReference=(Asset-Ref 10001 $null);EffectName=$Name;EffectAnimName='idle';
          Duration=$Time;PlayCenterPoint=$false;UseSameFx=$true;PointUseFrameEffect=$false;
          PlayCenterPointFxPath=$null;PointFxPathReference=(Asset-Ref 10001 $null);
          PointEffectName=$null;PointEffectAnimName=$null;PointType=2;IsGroupCenter=$false;DelayTime=0})}
    if($Name.EndsWith('_charge')){
        $record.EffectShows+=@([ordered]@{
            __type='MOD.PlayRoleAnimationData,Assembly-CSharp';IsSelf=$true;SpriteAnimName='cast';
            SpriteAnimFirst=$true;BackToDefault=$true;DelayTime=0
        })
    }
    $record
}
function New-PartnerImpact([string]$Name,[bool]$Self){
    $record=New-FrameEffect $Name $Self .91
    $accent=(New-FrameEffect ($Name+'_accent') $Self .65).EffectShows[0]
    $accent.DelayTime=if($Name -eq 'table_fireball'){.30}else{.12}
    $record.EffectShows+=@($accent)
    Add-PartnerShowLayers $record $Name $Self
}
function Add-PartnerShowLayers($Record,[string]$Name,[bool]$Self){
    $design=$spellChoreography[$Name]
    if(!$design){throw "法术缺少演出设计：$Name"}
    $signature=(New-FrameEffect ($Name+'_signature') $Self .56).EffectShows[0]
    $signature.DelayTime=$design.Start
    $signature.PointType=$design.Anchor
    if($design.Group -and !$Self){$signature.PlayCenterPoint=$true}
    $trail=(New-FrameEffect ($Name+'_trail') $Self .56).EffectShows[0]
    $trail.DelayTime=$design.TailStart
    $trail.PointType=$design.Anchor
    if($design.Group -and !$Self){$trail.PlayCenterPoint=$true}
    $Record.EffectShows+=@($signature,$trail)
    $Record
}
function Write-FrameAnimation([string]$Name,[int]$Frames,[double]$Interval,[double]$Size,[bool]$Loop=$false){
    $record=[ordered]@{__type='BaseSheetData,Assembly-CSharp';value=[ordered]@{
        __type='CustomSpriteConfigData,Assembly-CSharp';EffectName=$Name;
        AnimationList=@([ordered]@{AnimName='idle';IsLoop=$Loop;ExtraAnims=@(
            for($i=0;$i -lt $Frames;$i++){
                [ordered]@{AnimSprite=(Asset-Ref 1023 ($Name+"_"+$i));IsInternal=$false;ResLoadPath=$null;
                  UseAtals=$false;SpriteName=$null;ShowCount=1}
            })});
        AnimSpeed=$Interval;AnimSize=@{x=$Size;y=$Size};SortName='Chara';SortOrder=50;
        DefaultPlayAnim='idle';UseLightEffect=$false;EditorSheetKey=$null}}
    Write-Table 'ExtraAnim' $Name $record
}
function Buff-Option([int]$Id,[int]$Change,[int]$Target){
    [ordered]@{__type='BattleSkillEvent.BuffChangeOption,Assembly-CSharp';ChangeType=$Change;BuffId=$Id;TargetType=$Target;
        LayerValue=0;IgnoreLayerChangeOnFirstRound=$false;IsTemp=$false;CustomChangeCount=$false;
        ChangeCount=$null;RemoveByEffectType=$false;BuffEffectType=0;ExceptList=@()}
}
function Event-Block([int]$Trigger,[object[]]$Options){
    [ordered]@{Trigger=$Trigger;EffectChecks=@();EffectOption=@($Options);AnyCheckReach=$false}
}

function New-PartnerRecord($c,[int]$ExtraMana=0){
    $rec=Read-Data (Join-Path $GameTables 'PartnerData/6.txt')
    $role=$rec.value
    $role.PartnerId=$c.Id
    $role.DefaultUnLock=$true
    foreach($key in 'EndingKeys','MythicalItemList','MagicUnlockList','ExItems'){$role[$key]=@()}
    $role.ModuleKey=''
    $role.CharacterId=0
    $role.CharacterName=Text-Data $c.Name
    $role.CharacterDes=Text-Data ($c.Bio+$gap+(Format-Warning $c.Note)+$gap+(Format-Flavor $c.Flavor))
    $role.HeadCoverIcon=Asset-Ref 1001 ($c.Key+'_head')
    $role.CharacterIconReference=Asset-Ref 1001 ($c.Key+'_head')
    $role.RoleModeName=$c.Key
    $role.ModelPathReference=Asset-Ref 10002 $c.Key
    $role.Strength=$c.Str
    $role.Constitution=$c.Con
    $role.Dexterity=$c.Dex
    $role.Intelligence=$c.Int
    $role.WillPower=$c.Pow
    $role.MP_Extra=$ExtraMana
    $role.Luck=if($c.ContainsKey('Luck')){$c.Luck}else{60}
    if($c.ContainsKey('Career')){$role.Career.Id=$c.Career}
    if($c.ContainsKey('WalkSpeed')){$role.WalkSpeed=$c.WalkSpeed}
    if($c.Skill.Count -ne $fieldSlots.Count){throw "$($c.Name) 的技能表不完整"}
    $role.SkillSets=@(for($i=0;$i -lt $fieldSlots.Count;$i++){[ordered]@{Id=$fieldSlots[$i];Value=$c.Skill[$i]}})
    foreach($key in 'Specialist','Bufflist','Magiclist','CharacterSkillList','MonsterSkillList'){$role[$key].Ids=@()}
    foreach($key in 'ItemBagList','ItemEquipmentList','ItemWeaponList','ItemBagBindList','ItemEquipmentBindList','ItemWeaponBindList'){
        $role[$key]=Data-Ids @()
    }
    $rec
}

function Write-PartnerProfile($record){
    $role=$record.value
    $profile=$personalityProfiles[$role.RoleModeName]
    if($profile.Id -ne $role.PartnerId){throw "伙伴性格配置与角色 ID 不符：$($role.RoleModeName)"}
    $personality=@($profile.StockTraits)
    if($profile.Personality){$personality=@($profile.Personality.Id)+$personality}
    $oldTraits=$role.Specialist.Ids
    $role.Specialist.Ids=$personality+@($oldTraits|Where-Object {$_ -notin $personality})
    Write-Table 'PartnerData' "$($role.PartnerId)" $record
}

function Write-PartnerPersonalityTraits {
    foreach($profile in ($personalityProfiles.Values|Sort-Object Id)){
        $trait=$profile.Personality
        if($trait){Write-PartnerTrait $trait.Id $trait.Name $trait.Description $trait.Flavor -Type 2}
    }
}

function Set-PartnerHitClips($model){
    $key=$model.ModelName
    $profile=$personalityProfiles[$key]
    $poses=if($profile.HitAtlas){
        @("${key}_hit_impact","${key}_hit_recover","${key}_pose_guard")
    }else{
        @("${key}_hit_impact","${key}_pose_hurt","${key}_hit_recover")
    }
    foreach($clip in $model.AnimationList|Where-Object Key -in 'hurt','gethit'){
        $clip.IntervalTime=.1
        $clip.SpriteDatas=@(for($i=0;$i -lt $poses.Count;$i++){
            [ordered]@{Sprite=$null;AnimSprite=(Asset-Ref 1018 $poses[$i]);ShowCount=$profile.Beats[$i];ActiveChild=$false;ChildSprites=@()}
        })
    }
}

function Set-PartnerMovementClips($Model){
    $key=$Model.ModelName
    if(!$runProfiles.ContainsKey($key)){return}
    # 对齐原版 Model_Custom_004～007 的八拍循环。
    $interval=.1
    $beats=8
    foreach($walk in $Model.AnimationList|Where-Object Key -in 'move','walk'){
        $walk.IntervalTime=$interval
        $hold=$beats/[double]$walk.SpriteDatas.Count
        foreach($frame in $walk.SpriteDatas){$frame.ShowCount=$hold}
    }
    $clip=$Model.AnimationList|Where-Object Key -eq 'run'
    if(!$clip){throw "角色缺少奔跑动作配置：$key"}
    $clip.IntervalTime=$interval
    $clip.SpriteDatas=@(for($i=0;$i -lt $beats;$i++){
        $frame="${key}_pose_run_$i"
        $path=Join-Path $assets "Resources/Texture/Charator/$key/poses/$frame.png"
        if(!(Test-Path -LiteralPath $path)){throw "找不到奔跑帧：$path"}
        [ordered]@{Sprite=$null;AnimSprite=(Asset-Ref 1018 $frame);ShowCount=1;ActiveChild=$false;ChildSprites=@()}
    })
}

function Set-PartnerStandingIdleClips($Model){
    $key=$Model.ModelName
    if($key -notin $standingIdleRoles){return}
    $frames=@(foreach($sample in Get-StandingIdleSequence $key){
        $path=Join-Path $assets ('Resources/Texture/'+$sample.Path)
        if(!(Test-Path -LiteralPath $path)){throw "找不到待机帧：$path"}
        [ordered]@{Sprite=$null;AnimSprite=(Asset-Ref 1018 $sample.Key);ShowCount=1;ActiveChild=$false;ChildSprites=@()}
    })
    foreach($clip in $Model.AnimationList|Where-Object Key -in 'idle','sp_idle','battle_idle'){
        $clip.IntervalTime=$standingIdleInterval
        $clip.SpriteDatas=$frames
    }
}

function Write-PartnerModel($c){
    $model=Read-Data $ModelExample
    $m=$model.value
    $m.ModelName=$c.Key
    $m.Speaker=$c.Name
    $m.HeadIcons=@([ordered]@{MatchParames=@();Type=0;Offset=@{x=0;y=0};Icon=$null;
      IconResference=(Asset-Ref 1001 ($c.Key+'_head'))})
    $walk=@('walk_a','walk_b','walk_c','walk_d')
    function New-PartnerModelClip([string]$Action,[bool]$Loop,[double]$Interval,[string[]]$Poses,[double[]]$Counts){
        [ordered]@{Key=$Action;IsLoop=$Loop;IsUseOldMode=$false;IntervalTime=$Interval;Sprites=$null;
            SpriteDatas=@(for($i=0;$i -lt $Poses.Count;$i++){
                $key=$c.Key+'_'+$Poses[$i]
                [ordered]@{Sprite=$null;AnimSprite=(Asset-Ref 1018 $key);ShowCount=$Counts[$i];ActiveChild=$false;ChildSprites=@()}
            })}
    }
    $idle=@('idle_0','idle_1','idle_2','idle_3')
    $steps=@($walk|ForEach-Object {'pose_'+$_})
    $m.AnimationList=@(
        (New-PartnerModelClip 'idle' $true .1 $idle $idleCounts)
        (New-PartnerModelClip 'sp_idle' $true .1 $idle $idleCounts)
        (New-PartnerModelClip 'battle_idle' $true .1 $idle $idleCounts)
        (New-PartnerModelClip 'move' $true .14 $steps @(1,1,1,1))
        (New-PartnerModelClip 'walk' $true .14 $steps @(1,1,1,1))
        (New-PartnerModelClip 'run' $true .085 $steps @(1,1,1,1))
        (New-PartnerModelClip 'attack' $false .09 @('pose_windup','pose_strike','pose_guard') @(2,2,1))
        (New-PartnerModelClip 'shoot' $false .09 @('pose_guard','pose_aim','pose_guard') @(1,3,1))
        (New-PartnerModelClip 'cast' $false .1 @('pose_guard','pose_cast','pose_guard') @(1,3,1))
        (New-PartnerModelClip 'hurt' $false .1 @('pose_hurt','pose_guard') @(2,1))
        (New-PartnerModelClip 'gethit' $false .1 @('pose_hurt','pose_guard') @(2,1))
        (New-PartnerModelClip 'dodge' $false .1 @('pose_dodge','pose_guard') @(2,1))
        (New-PartnerModelClip 'death' $false .11 @('pose_hurt','pose_dodge','pose_fallen') @(2,2,4))
    )
    if($c.Key -eq 'table_coco'){
        $prayer=@(0..7|ForEach-Object {"prayer_$_"})
        $m.AnimationList+=@((New-PartnerModelClip 'prayer' $true .1 $prayer @(2,2,2,2,2,2,2,2)))
    }
    Set-PartnerHitClips $m
    Set-PartnerMovementClips $m
    Set-PartnerStandingIdleClips $m
    Write-Table 'RoleModel' $c.Key $model
}

if($StandingIdleOnly){
    foreach($key in $standingIdleRoles){
        $model=Read-Data (Join-Path $game "RoleModel/$key.txt")
        Set-PartnerStandingIdleClips $model.value
        Write-Table 'RoleModel' $key $model
    }
    & (Join-Path $PSScriptRoot 'sync_resource_map.ps1')
    Write-Output '已更新可可和多洛莉丝的裙摆待机时序'
    return
}

if($MovementOnly){
    foreach($key in ($runProfiles.Keys|Sort-Object)){
        $model=Read-Data (Join-Path $game "RoleModel/$key.txt")
        Set-PartnerMovementClips $model.value
        Write-Table 'RoleModel' $key $model
    }
    & (Join-Path $PSScriptRoot 'sync_resource_map.ps1')
    Write-Output '已更新六位伙伴的行走和奔跑节奏'
    return
}

if($HitAndPersonalityOnly -or $HitGesturesOnly){
    if($HitAndPersonalityOnly){Write-PartnerPersonalityTraits}
    foreach($key in ($personalityProfiles.Keys|Sort-Object)){
        $profile=$personalityProfiles[$key]
        if($HitGesturesOnly -and !$profile.HitAtlas){continue}
        if($HitAndPersonalityOnly){Write-PartnerProfile (Read-Data (Join-Path $game "PartnerData/$($profile.Id).txt"))}
        $model=Read-Data (Join-Path $game "RoleModel/$key.txt")
        Set-PartnerHitClips $model.value
        Write-Table 'RoleModel' $key $model
    }
    & (Join-Path $PSScriptRoot 'sync_resource_map.ps1')
    Write-Output '已更新伙伴的受击动画配置'
    return
}

if($CocoPrayerOnly){
    Write-FrameAnimation 'table_coco_prayer_wave' 24 .1 1.5625 $true
    Write-PartnerModel $roster[1]
    & (Join-Path $PSScriptRoot 'sync_resource_map.ps1')
    Write-Output '已生成可可的祈祷姿势及聚魔波纹配置'
    return
}

$magicBase=Read-Data (Join-Path $GameTables 'Magic/16.txt')
$dmgBase=Copy-Tree $magicBase.value.CustomDamage
$normalDice=(Read-Data (Join-Path $refCo 'Game/BattleSkill/880071.txt')).value.DiceConfig
if($DoctorAndYeliuOnly){
    $cd=Read-Data (Join-Path $game 'Buff/884131.txt')
    Write-DoctorAndYeliu
    & (Join-Path $PSScriptRoot 'sync_resource_map.ps1')
    Write-Output '已生成洁黛蒂与夜柳的伙伴配置'
    return
}
Write-PartnerPersonalityTraits
Write-FrameAnimation 'table_coco_prayer_wave' 24 .1 1.5625 $true
foreach($c in $roster){
    $staff=$c.Key -eq 'table_coco'
    Add-Item $c $staff
    $rec=New-PartnerRecord $c $(if($staff){0}else{8})
    $role=$rec.value
    if($staff){
        $role.ItemWeaponBindList.Ids=@($c.Gear)
        $role.ItemEquipmentBindList.Ids=@(884115,884116)
        $role.ItemBagList.Ids=@(884117)
        $role.Specialist.Ids=@(884157,884158,884159,884160,884161)
    }else{
        $role.ItemEquipmentBindList.Ids=@($c.Gear,884113,884114)
        $role.Specialist.Ids=@(884151,884152,884153,884154,884155,884156)
        $role.Magiclist.Ids=@(884128)
    }
    Write-PartnerProfile $rec
    Write-PartnerModel $c
    Write-FrameAnimation $c.Fx 14 .065 1.15
    Write-FrameAnimation ($c.Fx+'_charge') 8 .0625 .86
    Write-FrameAnimation ($c.Fx+'_accent') 14 .046 1.05

    $magic=Copy-Tree $magicBase
    $spell=$magic.value
    $spell.Id=$c.Spell
    $spell.Name=Text-Data $(if($staff){'驱散'}else{'火球术'})
    $spell.MagicDesc=Text-Data (Format-Flavor $c.Flavor)
    $spell.SpritePath=$null
    $spell.SpritePathReference=Asset-Ref 1008 ($c.Fx+'_card')
    $spell.BindingCharacter=$false
    $spell.BindingHero=$false
    $spell.BindingCharacterId=0
    $spell.UseLimit=1
    $spell.CheckList=@()
    $spell.AnyLimitCheckReach=$false
    $spell.EffectShow=New-FrameEffect ($c.Fx+'_charge') $true .50
    $spell.EditorSheetKey=$null
    if($staff){
        $spell.Type=3
        $spell.CostRound=2
        $spell.Costs=@(@{DataType=2;Attribute=0;ExtraAttr=103;Skill=0;ItemFilter=$null;Count='1D4';CostType=1})
        $spell.TargetSelectDatas[0].TargetType=5
        $spell.NeedDamage=$false
        $spell.CustomDamage=$null
        $spell.DamageValueType=0
        $spell.NeedDice=$false
        $spell.ShowCheckList=@(@{__type='BattleSkillEvent.BuffCheck,Assembly-CSharp';Id=884131;IsExit=$false;IsTarget=$false})
        $show=@{__type='BattleSkillEvent.PlayEffectShowOption,Assembly-CSharp';TargetType=1;
            UseCommonEffect=$false;EffectShow=(New-PartnerImpact $c.Fx $false);IsUnBlock=$true}
        $spell.MagicEffectList=@((Event-Block 5 @($show,(Buff-Option 128 2 2),(Buff-Option 102 2 2),
            (Buff-Option 884131 1 0))))
        $spell.EffectDesc=Text-Data ('消耗 1D4 魔法值，吟唱一轮。完成时驱散友方全体的恐惧和伤害型负面状态。冷却 3 轮。'+
            $gap+(Format-Warning $c.Note))
    }else{
        $spell.Costs=@(@{DataType=2;Attribute=0;ExtraAttr=103;Skill=0;ItemFilter=$null;Count='4';CostType=1},
            @{DataType=2;Attribute=0;ExtraAttr=102;Skill=0;ItemFilter=$null;Count='1D2';CostType=1})
        $spell.NeedDice=$true
        $spell.DiceType=1
        $spell.DiceCheckType=2
        $spell.ResultCheckType=2
        $spell.DiceConfig=Copy-Tree $normalDice
        $spell.DiceConfig.SelfDiceData.CheckType=1
        $spell.DiceConfig.SelfDiceData.Attr=0
        $spell.DiceConfig.SelfDiceData.Skill=502
        $spell.CustomDamage=Copy-Tree $dmgBase
        $spell.CustomDamage.Value='1D8+2'
        $spell.CustomDamage.AddAttrs=@(1)
        $spell.CustomDamage.EffectShow=New-PartnerImpact $c.Fx $false
        $spell.CustomDamage.EffectShow.EffectShows+=@(@{__type='MOD.PlayHitData,Assembly-CSharp';DelayTime=.33})
        $recoil=Copy-Tree $dmgBase
        $recoil.Value='1D2'
        $recoil.AddAttrs=@(1)
        $recoil.EffectShow=New-PartnerImpact $c.Fx $true
        $recoil.EffectShow.EffectShows+=@(@{__type='MOD.PlayHitData,Assembly-CSharp';DelayTime=.33})
        $selfDamage=@{__type='BattleSkillEvent.DirectDamageOption,Assembly-CSharp';Damage=$recoil;TargetType=0;
            DamageRatio=1;DamageCount=1;IsDirectDamage=$false;IsCritical=$false}
        $spell.MagicEffectList=@((Event-Block 7 @($selfDamage)))
        $spell.EffectDesc=Text-Data ('消耗 4 魔法值及 1D2 理智。神秘学检定成功时，对单体造成 1D8+2 火焰法术伤害。'+
            $gap+(Format-Warning '失败时仍消耗魔法值，火球反噬造成 1D2 火焰法术伤害。'))
    }
    Write-Table 'Magic' "$($c.Spell)" $magic
}
$cd=Read-Data (Join-Path $GameTables 'Buff/692.txt')
$status=$cd.value
$status.Id=884131
$status.Name=Text-Data '驱散冷却'
$status.Des=Text-Data '驱散刚刚完成。倒数结束后可再次吟唱。'
$status.IconPathReference=Asset-Ref 1007 'table_dispel_cd'
$status.LayerCount.Value='3'
$status.MaxLayer=3
$status.OverrideInitLayer=$false
$status.UseFxPrefab=$null
$status.FxPlayType=0
$status.Arrts=@()
foreach($event in $status.Events){
    foreach($action in $event.Funcs){
        if($action.RecordKey){$action.RecordKey='TableCompanions_DispelFresh'}
        if($action.BuffId -eq 692){$action.BuffId=884131}
    }
    foreach($check in $event.Checks){if($check.Key){$check.Key='TableCompanions_DispelFresh'}}
}
$status.Events=@($status.Events|Where-Object EBuffTrigger -ne 11)
$status.EditorSheetKey=$null
Write-Table 'Buff' '884131' $cd
Write-ExtraPartnerTables
Write-SecondWavePartners
Write-DetectivePartners
Write-DoctorAndYeliu
foreach($name in ($spellChoreography.Keys|Sort-Object)){
    Write-FrameAnimation ($name+'_signature') 14 .04 $spellChoreography[$name].Scale
    Write-FrameAnimation ($name+'_trail') 14 .04 $spellChoreography[$name].Scale
}

$meta=Join-Path $root 'Project_Depersonal/Project.rtmeta'
if(!(Test-Path -LiteralPath $meta)){
    Copy-Item -LiteralPath (Join-Path $root 'assets/template/Project.rtmeta') -Destination $meta
}
& (Join-Path $PSScriptRoot 'sync_resource_map.ps1')
Write-Output '已生成八名伙伴的技能、装备、特质、动作与演出。'
