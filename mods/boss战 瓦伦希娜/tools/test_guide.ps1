#Requires -Version 7.2
# 离线检查助战规则、双语数据、原声和编辑器分镜，不读存档。
param([string]$IndexPath)
$ErrorActionPreference='Stop'
$mod=Split-Path -Parent $PSScriptRoot
$resources="$mod/Project_Depersonal/Assets/Resources"
$script:passed=0
function Assert-Guide($ok,[string]$message){
    if(!$ok){throw $message}
    $script:passed++
}
function Read-GuideFile([string]$file){
    $raw=Get-Content -LiteralPath $file -Raw -Encoding utf8
    ($raw -replace '(?m)^(\s*)(\d+)(?=\s*:)', '$1"$2"')|ConvertFrom-Json -AsHashtable -Depth 100
}
function Read-GuideData([string]$name){
    (Read-GuideFile "$resources/Config/Game/$name.txt").Data.value
}
# 按游戏查询用的「类型 + 键」核对，不能靠文件存在或全表中出现过同名键判定。
if(!$IndexPath){$IndexPath="$resources/Config/InternalConfigure.txt"}
$rawIndex=Get-Content -LiteralPath $IndexPath -Raw -Encoding utf8
Assert-Guide ($rawIndex -notmatch '"\d+"\s*:') 'ES3 资源类型必须使用裸数字键'
$index=(Read-GuideFile $IndexPath).ResourceReferenceConfigure
Assert-Guide ($index.__type -ceq 'ResourceReferenceConfigure,Assembly-CSharp') '资源表类型'
$map=$index.value.ResourceMap
$verified=@{}
function Assert-GuideResource([string]$type,[string]$key,[string]$folder,[string]$ext='.png'){
    $path="Resources/$folder/$key"
    if($verified.ContainsKey("$type/$key")){return}
    $rows=@($map[$type]|Where-Object {$_.Key -eq $key})
    Assert-Guide ($rows.Count -eq 1 -and $rows[0].Key -ceq $key) "资源未登记、重名或大小写不符 $type $key"
    Assert-Guide ($rows[0].Path -ceq $path -and $rows[0].Ext -ceq $ext) "资源映射错误 $type $key，应为 $path$ext"
    Assert-Guide ((Get-Item -LiteralPath "$resources/$folder/$key$ext").Length -gt 0) "资源为空 $type $key"
    $verified["$type/$key"]=$true
}
function Assert-GuideTexture($reference,[int]$type,[string]$key,[string]$folder){
    Assert-Guide ($reference.ReferenceType -eq $type -and $reference.Key -ceq $key) "贴图引用错误 $type $key，实际为 $($reference.ReferenceType) $($reference.Key)"
    Assert-GuideResource $type $key "Texture/$folder"
}
$scene=Get-Content -LiteralPath "$mod/src/ValennaStoryScene.cs" -Raw
foreach($track in @{HallMusic='valenna_thumbs_down';MemoryMusic='valenna_and_day_passes'}.GetEnumerator()){
    $key=[regex]::Match($scene,('\b'+$track.Key+'\s*=\s*"([^"]+)"')).Groups[1].Value
    Assert-Guide ($key -ceq $track.Value) "剧情音乐引用 $($track.Key)"
    Assert-GuideResource 1 $key 'Audio/BGM' '.mp3'
    Assert-Guide ((Get-Item -LiteralPath "$resources/Audio/BGM/$key.mp3").Length -gt 50000) "背景音乐 $key"
}
foreach($type in 1009,1013,1019,1021){Assert-GuideResource $type 'valenna_thumb_hall' 'Texture/CG'}
if(!('ValennaBattle.VergiliusRules' -as [type])){
    Add-Type -TypeDefinition ((Get-Content "$mod/src/VergiliusRules.cs" -Raw).Replace('internal ','public '))
}
$r=[ValennaBattle.VergiliusRules]
$pairs=@('12','21','13','23','14','24','15','25','34')
foreach($i in 0..17){
    $moves=@($r::Move($i,0),$r::Move($i,1))
    Assert-Guide ((($moves|ForEach-Object {$_-885400}) -join '') -eq $pairs[$i%9]) "轮次 $i"
    $duels=@($moves|Where-Object {$r::Capacity($_) -eq 1}).Count
    Assert-Guide ($duels -eq @(2,2,1,1,1,1,1,1,0)[$i%9]) "卢西奥对抗 $i"
}
foreach($count in 1..3){
    Assert-Guide ($r::Shield($true,$count) -eq 600) '向导屏障'
    Assert-Guide ($r::Shield($false,$count) -eq @(150,100,100)[$count-1]) '友方屏障'
    Assert-Guide ($r::EyeLoss($count) -eq 4-$count) '预知眼'
}
foreach($i in 0..8){
    Assert-Guide ($r::DodgePenalty($i) -eq [math]::Min(20,10+2*$i)) "削闪 $i"
}
Assert-Guide ($r::HeatCost(320,2) -eq 4 -and $r::HeatCost(200,1) -eq 1) '高温'
Assert-Guide ($r::Reduced(21,$false) -eq 21 -and $r::Reduced(21,$true) -eq 6) '后续减伤'
$loss=[ValennaBattle.VergiliusRules+ReceptionLoss]::new()
Assert-Guide (!$loss.Crossed(1,12) -and !$loss.Crossed(1,-5) -and !$loss.Crossed(1,7)) '治疗不抵扣，累计19点不触发'
Assert-Guide ($loss.Crossed(1,1) -and !$loss.Crossed(1,45)) '恰好20点触发，同回合不重复'
Assert-Guide (!$loss.Crossed(2,19) -and !$loss.Crossed(3,1) -and $loss.Crossed(3,20)) '跨回合清零，单段可跨线'
foreach($trait in 885202,885228,885224){
    $links=(Read-GuideData "Trait/$trait").BuffsLink
    Assert-Guide (($links -contains 97264028) -eq ($trait -ne 885224)) "仅两版瓦伦希娜首领关联坚守 $trait"
}
foreach($ampule in 885207,885229){
    $spec=Read-GuideData "Buff/$ampule"
    Assert-Guide ($spec.IsShowUI -and $spec.OverlayType -eq 1 -and !$spec.Duration -and
      $spec.InitLayer -eq $(if($ampule -eq 885207){6}else{3}) -and $spec.Des.InputText.Contains('生命值上限+10')) "安瓿共享层与生命上限 $ampule"
}
# 三参、五参、九段改目标、重投都等待原任务。另开一槽或独立反击重新计数。
$countGaze=[int[]]@(0)
$pending=[System.Threading.Tasks.TaskCompletionSource[bool]]::new()
$give=[Func[System.Threading.Tasks.Task]]{ $countGaze[0]++; return $pending.Task }
$oneUse=[ValennaBattle.VergiliusRules+GazeUse]::new()
foreach($i in 1..13){
    if($i -eq 3){$pending.SetResult($true)}
    Assert-Guide ([object]::ReferenceEquals($pending.Task,$oneUse.Once($give)) -and $countGaze[0] -eq 1) "虚弱按整招去重 $i"
}
foreach($i in 2,3){
    $nextUse=[ValennaBattle.VergiliusRules+GazeUse]::new()
    [void]$nextUse.Once($give)
    Assert-Guide ($countGaze[0] -eq $i) '独立技能和独立反击分开触发'
}
Assert-Guide ($r::Tears(1,330) -eq 0 -and $r::Tears(330,330) -eq 10) '血泪'
foreach($round in 5..32){
    $cursor=$r::RotationRound($round,5,15)
    $index=if($round -lt 15){($round-5)%9}else{4+($round-15)%5}
    $actual=($r::Move($cursor,0)-885400).ToString()+($r::Move($cursor,1)-885400).ToString()
    Assert-Guide ($pairs[$index] -eq $actual) "卢西奥第14回合退场，向导第 $round 回合"
}
$carry=1
$total=0
foreach($n in 1,3,5,2,0,3){$total+=$r::CounterPoints($n,[ref]$carry)}
Assert-Guide ($total -eq 7) '反击各段含追加火伤合计减半'
Assert-Guide ((Read-GuideData 'Buff/885431').MaxLayer -eq 600) '屏障上限'
$die=(Read-GuideData 'Trait/885413').CreateEvent.Inherent[0].Datas[0].ExDiceData.ExploreSkill
Assert-Guide ($die.Type -eq 101 -and $die.Value -eq 1 -and !$die.ChangeAll -and !$die.IsTemp) '斗殴常驻奖励骰'
foreach($trial in @(@(330,600,590,330),@(330,300,290,330),@(330,4,0,324),@(2,0,0,1),@(1,8,0,1),@(1,12,2,1))){
    $cost=$r::TearCost($trial[0],330,$trial[1])
    $paid=[math]::Min($cost,$trial[1])
    Assert-Guide ($trial[1]-$paid -eq $trial[2] -and $trial[0]-$cost+$paid -eq $trial[3]) "血泪屏障与非致死 $trial"
}
foreach($status in 101,108){
    Assert-Guide ($r::Immune(885400,$status) -and !$r::Immune(885201,$status)) "免疫仅向导 $status"
}
Assert-Guide (!$r::Immune(885400,104)) '仍可燃烧'
Assert-Guide ($r::Lands($true,$false) -and !$r::Lands($true,$true) -and !$r::Lands($false,$false)) '成功、强制闪避与普通失败'
$father=Read-GuideData 'Charator/885201'
$son=Read-GuideData 'Charator/885220'
Assert-Guide (($father.ItemEquipmentBindList.Ids -join ',') -eq '885112,885114') '预知眼及雪茄'
Assert-Guide (($son.ItemEquipmentBindList.Ids -join ',') -eq '885312,885313,885315' -and
    ($son.ItemBagBindList.Ids -join ',') -eq '885314') '神话教材入槽，普通教本入包'
Assert-Guide ((Read-GuideData 'Charator/885227').ItemEquipmentBindList.Ids.Count -eq 0) '直接接待保持旧装备'
foreach($id in 885211,885213,885214,885215,885216){
    Assert-Guide ((Read-GuideData "Item/$id").ItemId -eq $id) "家族肃清者物品 $id"
}
foreach($id in 885201,885220,885400){
    $a=Read-GuideData "Charator/$id"
    $baseHp=$a.HP_Extra+[math]::Floor($a.Constitution/5)
    Assert-Guide ($baseHp -eq @{885201=320;885220=156;885400=330}[$id]) "角色基础生命 $id"
}
Assert-Guide ((Read-GuideData 'Charator/885227').HP_Extra -eq 80) '直接接待'
Assert-Guide ($a.ItemWeaponBindList.Ids -contains 885410 -and $a.BaseWeapon -eq 885410) '短剑绑定'
Assert-Guide (($a.SkillSets|Where-Object Id -eq 101).Value -eq 80) '基础斗殴'
foreach($pair in @(@(885101,885112),@(885300,885315))){
    $partner=Read-GuideData "PartnerData/$($pair[0])"
    Assert-Guide ($partner.MythicalItemList.Count -eq 1 -and $partner.MythicalItemList[0].Index -eq $pair[1]) "自带神话物品 $($pair[0])"
}
Assert-GuideTexture $a.CharacterIconReference 1001 'vergilius_portrait' 'HeadIcon'
Assert-Guide ($a.ModelPathReference.ReferenceType -eq 10002 -and $a.ModelPathReference.Key -ceq 'vergilius_guide') '向导模型引用'
$model=Read-GuideData "RoleModel/$($a.ModelPathReference.Key)"
Assert-GuideTexture $model.HeadIcons[0].IconResference 1001 'vergilius_portrait' 'HeadIcon'
Assert-Guide ($a.ItemBagBindList.Ids.Count -eq 0 -and $a.Specialist.Ids -contains 885412) '向导只使用自身套装和特质'
foreach($pose in 'guard','gethit','death'){
    $expectedPose=if($pose -eq 'guard'){'vergilius_guard'}else{'vergilius_hit'}
    $seq=@(($model.AnimationList|Where-Object Key -eq $pose).SpriteDatas.AnimSprite.Key)
    Assert-Guide ($seq.Count -gt 0 -and ($seq |Sort-Object -Unique) -eq $expectedPose) "向导姿势 $pose"
}
$frames=@($model.AnimationList.SpriteDatas.AnimSprite)
$expected=@('vergilius_idle','vergilius_run','vergilius_thrust','vergilius_guard','vergilius_hit')+
    @(1..23|ForEach-Object {'vergilius_idle-{0:D2}' -f $_})
Assert-Guide (($frames.Key|Sort-Object -Unique).Count -eq $expected.Count) '维吉里乌斯应有 28 张不同的动作帧'
foreach($frame in $frames){
    Assert-Guide ($frame.Key -cin $expected) "未知向导动作帧 $($frame.Key)"
    Assert-GuideTexture $frame 1018 $frame.Key 'Charator/vergilius_guide'
}
$item=Read-GuideData 'Item/885410'
Assert-GuideTexture $item.IconPathReference 1004 'vergilius_dagger_icon' 'ItemIcon'
Assert-GuideTexture (Read-GuideData 'Buff/885432').IconPathReference 1007 'vergilius_heat' 'BuffIcon'
$w=$item.EquipmentConfigData
Assert-Guide ($w.DoubleWeapon -and $w.Damage.Value -eq '1D8' -and $w.Arrts[0].RoleSkill.Type -eq 101 -and $w.Arrts[0].RoleSkill.Value -eq '10') '短剑'
$loc=Read-GuideFile "$mod/resource/localization.json"
# 战斗录音直接从外部 sound 目录读取，按 Wiki 的触发场合核对分组。
$dialogue=Read-GuideFile "$mod/resource/battle-dialogue.json"
$captions=(Read-GuideFile "$mod/resource/voice-subtitles.json").lines
$voiceRoot='维吉里乌斯/战斗语音/9SV-BAT10-'
$clips=@{
    guideClash=@('02-1','02-2','02-3')
    guideEvaded=@('03-1','03-2','03-3')
    guideLanded=@('04-1','04-3')
    guideHeart=@('04-1-01')
    guideStagger=@('04-2')
    guideLoss=@('05-1','05-2')
}
function Assert-GuideVoice([string]$file){
    $bytes=[IO.File]::ReadAllBytes("$mod/resource/sound/$file")
    Assert-Guide ($bytes.Length -gt 1024 -and [Text.Encoding]::ASCII.GetString($bytes,0,4) -ceq 'OggS' -and
        [Text.Encoding]::ASCII.GetString($bytes,0,96).Contains('vorbis')) "战斗原声 $file"
}
foreach($eventName in $clips.Keys){
    $eventData=$dialogue[$eventName]
    Assert-Guide ($eventData.pickOne -and $eventData.lines.Count -eq $clips[$eventName].Count) "对白分组 $eventName"
    foreach($clipId in $clips[$eventName]){
        $file="$voiceRoot$clipId.ogg"
        Assert-Guide (@($eventData.lines|Where-Object {$_.file -ceq $file -and $_.speaker -ceq 'vergilius'}).Count -eq 1) "向导对白 $file"
        $row=@($captions|Where-Object file -CEQ $file)
        Assert-Guide ($row.Count -eq 1 -and $row[0].text -and $row[0].en) "向导双语字幕 $file"
        Assert-GuideVoice $file
    }
}
foreach($id in 885401..885405){
    $sk=Read-GuideData "BattleSkill/$id"
    $check=$sk.ShowCheck[0].SelfTraitFilter.TraitFilter
    Assert-Guide ($sk.ShowCheck.Count -eq 1 -and $check.Count -eq 1 -and $check[0].TraitId -eq 885412 -and !$check[0].Not) "向导技能限定 $id"
    Assert-Guide ($sk.BuffsLink -notcontains 885333 -and $sk.BuffsLink -contains 103 -and $sk.BuffsLink -contains 104) "共享状态链接 $id"
    foreach($lang in 'zh','en'){
        $value=$loc["valenna.BattleSkill.$id.Description"][$lang] -replace '<[^>]+>|[\u2060-\u2064]',''
        $parts=[regex]::Matches($value,'(?m)^\[\[stage:([IV]+)\]\] 1d6\r?\n\[(?:命中时|On Hit)\]')
        Assert-Guide ($parts.Count -eq $r::Segments($id)) "逐骰排版 $id $lang"
        Assert-Guide ($value.IndexOf('[[stage:I]]') -gt $value.IndexOf($(if($lang -eq 'zh'){'[使用时]'}else{'[On Use]'}))) "整招规则置前 $id $lang"
    }
    $icon="vergilius_move_$($id-885400)"
    Assert-GuideTexture $sk.BattleSkillIconReference 1006 $icon 'SkillIcon'
    Assert-GuideTexture $sk.CustomSkillElementIconReference 1006 $icon 'SkillIcon'
    Assert-Guide ($sk.MaxSelectCount -eq $r::Capacity($id)) "容量 $id"
    Assert-Guide ($r::Power($id,2,6) -eq 2+$r::Shin($id)) "威力上限 $id"
    $v=Read-GuideFile "$mod/resource/vfx/$id.vfx.json"
    # 瞬移与出刀前后的小幅发力分开检查。reach 为 1 时脚点相对于目标。
    $ranges=@()
    $span=(556+$v.actors.right.offsetX)-(244+$v.actors.left.offsetX)
    for($k=1;$k -lt $v.steps.Count;$k++){
        $a,$b=$v.steps[$k-1],$v.steps[$k]
        $dx=$b.x-$a.x+($b.reach-$a.reach)*$span
        $frames=[math]::Round(($b.at-$a.at)*30)
        Assert-Guide ($frames -gt 0) "$id 第 $k 个位移时间未递增"
        if(!$b.snap){
            Assert-Guide ([math]::Abs($dx) -lt 80) "$id 第 $k 个远距离位移缺少瞬移"
            continue
        }
        Assert-Guide ($frames -le 2 -and [math]::Abs($dx) -ge 80) "$id 第 $k 个突进距离或时长异常"
        $ranges+=[math]::Round($b.at*30)
    }
    $landings=@('4','4','7,18,36,68','6,8,15,17,26,74','6,8,15,16,31,33,57,60,94')
    Assert-Guide (($ranges -join ',') -ceq $landings[$id-885401]) "$id 瞬移落点时序"
    Assert-Guide ($v.layers.Count -le 96 -and $v.targetSteps[-1].y -eq 0) "$id 图层上限或落地位置异常"
    if($id -eq 885404){
        $pin=@($v.steps|Where-Object {$_.at -ge 0.9 -and $_.at -le 2.4})
        $tremble=@($v.targetSteps|Where-Object {$_.at -gt 1 -and $_.at -lt 2.4})
        $changes=@($v.actors.left.cues|Where-Object {$_.at -gt 0.9 -and $_.at -le 2.4})
        Assert-Guide ($pin.Count -ge 2 -and !@($pin|Where-Object {$_.x -ne -127 -or $_.y -ne 0 -or $_.reach -ne 1}).Count -and !$changes.Count) '持续穿刺时向导固定姿势与落脚点'
        Assert-Guide (@($tremble|Where-Object x -ge 9).Count -ge 5 -and @($tremble|Where-Object x -lt 0).Count -ge 5) '持续穿刺只震动受击目标'
    }
    Assert-Guide ($v.hits.Count -eq $r::Segments($id)) "命中数 $id"
    $sound=Read-GuideFile "$mod/resource/skill-audio/$id.json"
    $soundFrames=@($sound.cues|Where-Object {$_.group -eq 0}|ForEach-Object {[int][math]::Round($_.at*30)+2})
    foreach($hit in $v.hits){
        Assert-Guide ($soundFrames -contains [int][math]::Round($hit*30)) "$id 命中和刀声错位"
    }
    if($id -eq 885405){
        $contact=[int][math]::Round($v.hits[-1]*30)
        $burst=@($v.layers|Where-Object asset -eq 'vg-kick'|ForEach-Object {[int][math]::Round($_.start*30)})
        Assert-Guide ($contact -eq 94 -and ($burst -join ',') -eq '94,107' -and $soundFrames[-1] -eq $contact+13) '闭嘴踢中、停顿和踢飞音效'
        Assert-Guide ($v.duration -eq 5 -and $v.steps[-1].at -eq $v.duration) '闭嘴收招时间'
    }
    $br=$id-885400
    $utterances=@($sound.cues|Where-Object group -eq 1)
    $n=@(3,2,3,3,4)[$br-1]
    Assert-Guide ($utterances.Count -eq $n) "出招语气音组 $id"
    foreach($take in 1..$n){
        $file="$($voiceRoot)BR$br-$take.ogg"
        Assert-Guide (@($utterances|Where-Object {$_.file -ceq $file -and $_.at -ge 0 -and $_.volume -gt 0}).Count -eq 1) "出招语气音 $file"
        Assert-GuideVoice $file
    }
    foreach($cue in $sound.cues){
        Assert-Guide (Test-Path -LiteralPath "$mod/resource/sound/$($cue.file)" -PathType Leaf) "音效 $($cue.file)"
    }
}
$terms=@($loc.Keys|Where-Object {$_ -match '\.8854\d\d\.'})
Assert-Guide ($terms.Count -gt 25) '双语项'
foreach($key in $terms){Assert-Guide ($loc[$key].zh -and $loc[$key].en) $key}
$story="$mod/resource/battle-scene/prologue"
$lines=@(Read-GuideFile "$story/S942B.json")
Assert-Guide ($lines.Count -eq 92 -and ($lines.voice|Sort-Object -Unique).Count -eq 92) '战前台词'
Assert-Guide (($lines.portrait|Sort-Object -Unique).Count -eq 7) '战前七位说话人头像'
foreach($i in 0..91){
    $row=$lines[$i]
    Assert-Guide ($row.id -eq $i -and $row.text -and $row.speaker) "对白 $i"
    Assert-Guide ((Get-Item "$story/$($row.voice).ogg").Length -gt 1024) "原声 $i"
    Assert-GuideResource 1001 "valenna_story_$($row.portrait)" 'Texture/HeadIcon'
}
Assert-Guide ($lines[57].voice -eq 'S903V-792' -and $lines[72].voice -eq 'S903V-808' -and $lines[73].voice -eq 'S903V-809') '回忆边界'
foreach($art in 'Story_thumb','S921_1','S921_2','S921_3'){Assert-Guide (Test-Path "$story/$art.png") "插图 $art"}
$module="$resources/Config/GameModules/VALENNABOSS"
foreach($track in (Read-GuideData 'TextModule/VALENNABOSS').BGM,(Read-GuideFile "$module/ModuleForm.txt").Module.value.IntroduceConfig.Audio,(Read-GuideFile "$module/Room/VALENNAARENA.txt").Room.value.Auido.DefaultAudio){
    Assert-Guide (!$track.AudioRes -and $track.AudioReference.ReferenceType -eq 1 -and $track.AudioReference.Key -ceq 'valenna_thumbs_down') '选本与准备页'
}
"离线核对通过 $script:passed 项，五招、九组和五组双槽、反击、装备、屏障、战斗与战前原声、音乐入口及 $($verified.Count) 组资源类型和键。"
