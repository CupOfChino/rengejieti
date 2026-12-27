param([switch]$Installed,[string]$Managed='E:/SteamLibrary/steamapps/common/Depersonalization/Depersonalization-Release_Data/Managed')
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$folder = if ($Installed) { 'E:/SteamLibrary/steamapps/workshop/content/1477070/3031614456' } else { $root }
$assets=Join-Path $folder 'Project_Depersonal/Assets'
$cfg=Join-Path $assets 'Resources/Config'
$profile=Get-Content -LiteralPath "$root/resource/伙伴.json" -Encoding UTF8 -Raw | ConvertFrom-Json -AsHashtable
function Read-RienTable([string]$Key) {
    (Get-Content -LiteralPath "$cfg/Game/$Key.txt" -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable).Data.value
}
$role=Read-RienTable "PartnerData/$($profile.id)"
$model=Read-RienTable "RoleModel/$($profile.model)"
if (($role.CustomTags -join '|') -ne ($profile.tags -join '|')) {throw '伙伴标签与配置不一致'}
& py -3.11 -B -X utf8 "$root/tools/verify_combat.py"
if ($LASTEXITCODE -ne 0){throw '战斗数据校验未通过'}
if (!$role.DefaultUnLock -or !$role.CanControlInBattle -or $role.PartnerId -ne $profile.id -or $role.ModuleKey -or $role.EndingKeys.Count) {throw '检查招募条件'}
foreach ($stat in $profile.stats.GetEnumerator()) {if ($role[$stat.Key] -ne $stat.Value) {throw $stat.Key}}
foreach ($field in $profile.skills.GetEnumerator()) {
    if (($role.SkillSets | Where-Object Id -eq ([int]$field.Key)).Value -ne $field.Value) {throw $field.Key}
}
foreach ($field in 'ItemBagList','ItemEquipmentList','ItemWeaponList','ItemBagBindList','ItemEquipmentBindList','ItemWeaponBindList','ItemPoolList') {
    if ($role[$field].Ids.Count) {throw "装备由入场事件发放，检查字段 $field"}
}
if ($role.MythicalItemList.Count -ne 1 -or $role.MythicalItemList[0].Index -ne 886111 -or $role.CharacterSkillList.Ids.Count -ne 13 -or ($role.Specialist.Ids -join ',') -ne '886141,886142,886143,886144,886145,886146,886149' -or $role.BaseWeapon -ne 100) {throw '检查初始物品'}
if ($model.ModelName -ne $role.ModelPathReference.Key -or $role.RoleModeName -ne $model.ModelName) {throw '角色指向异常'}
$mapText=Get-Content -LiteralPath "$cfg/InternalConfigure.txt" -Encoding UTF8 -Raw
if ($mapText -notmatch '(?m)^\s*1018:') {throw 'ES3 需要数字键'}
$map=($mapText -replace '(?m)^(\s*)(\d+)(?=\s*:)', '$1"$2"' | ConvertFrom-Json -AsHashtable).ResourceReferenceConfigure.value.ResourceMap
$icons=$map['1001']
foreach ($ref in $role.HeadCoverIcon,$role.CharacterIconReference,$model.HeadIcons[0].IconResference) {
    if ($ref.ReferenceType -ne 1001 -or $ref.Key -ne $profile.portrait -or $ref.Key -notin $icons.Key) {throw '头像引用错误'}
}
$library=[Reflection.Assembly]::Load([IO.File]::ReadAllBytes("$folder/plugins/RienPartner.dll"))
$embedded=$library.GetManifestResourceNames()
$prologue=$library.GetManifestResourceStream('Rien.Roof.S950B.json')
if(!$prologue){throw '缺少战前对白'}
try{
    if((Get-FileHash -InputStream $prologue).Hash -ne (Get-FileHash -LiteralPath "$root/resource/屋顶/战前/S950B.json").Hash){throw '战前对白未同步'}
}finally{$prologue.Dispose()}
foreach($pair in @(@('lyrics','飘词.js'),@('glyphs','飘词.png'))){
    $item=$library.GetManifestResourceStream("Rien.Cinema.$($pair[0])")
    if(!$item){throw "缺少歌词资源 $($pair[0])"}
    try{
        $hash=(Get-FileHash -InputStream $item).Hash
        if($hash -ne (Get-FileHash -LiteralPath "$root/resource/屋顶/$($pair[1])").Hash){throw '屋顶歌词资源未同步'}
    }finally{$item.Dispose()}
}
$trackFile=Join-Path $root 'resource/屋顶/镜头.js'
$trackText=[IO.File]::ReadAllText($trackFile)
$trackReader=[IO.StreamReader]::new($library.GetManifestResourceStream('Rien.Cinema.track'))
try {if($trackReader.ReadToEnd() -cne $trackText){throw '插件中的屋顶镜头表已过期'}} finally {$trackReader.Dispose()}
$shots=$trackText.Substring($trackText.IndexOf('{'))|ConvertFrom-Json -AsHashtable
foreach($part in $shots.Values){
    foreach($row in $part.poses){
        $key=if($row[1] -eq 'grip'){'grip'}else{'skill_'+$row[1]}
        if("Rien.Cinema.$key.png" -cnotin $embedded){throw "缺少屋顶姿势 $key"}
    }
}
[void][Reflection.Assembly]::LoadFrom("$Managed/UnityEngine.CoreModule.dll")
[void][Reflection.Assembly]::LoadFrom("$Managed/UnityEngine.AudioModule.dll")
$framework=[Reflection.Assembly]::LoadFrom((Resolve-Path (Join-Path $root '../巴士战斗框架/plugins/BusCombat.dll')).Path)
$resources=$framework.GetManifestResourceNames()
# 直接调用插件采样器，检查整曲、跳时、重播和开场第四句，避免只测网页。
$scoreText=[IO.File]::ReadAllText("$root/resource/屋顶/飘词.js")
$score=[Newtonsoft.Json.JsonConvert]::DeserializeObject($scoreText.Substring($scoreText.IndexOf('{')),$framework.GetType('BusCombat.LyricTrack'))
$letters=[Array]::CreateInstance($framework.GetType('BusCombat.LyricTrack+Glyph'),$score.Capacity())
if($score.cues.Length -ne 33 -or $score.chars.Length -ne 214){throw '歌词行数或字形有变化'}
foreach($cue in $score.cues){
    $time=$cue.start-$score.offset+$cue.step*$cue.text.Length+.15
    $n=$score.Sample($time,$letters)
    $word=-join $(for($j=$n-$cue.text.Length;$j -lt $n;$j++){$score.chars[$letters[$j].Id]})
    if($word -cne $cue.text){throw "未完整显示第 $($cue.start) 秒的歌词"}
}
$peak=0
for($i=0;$i -lt $score.duration*30;$i++){
    $n=$score.Sample($i/30.0,$letters)
    if($n -gt $peak){$peak=$n}
    for($j=0;$j -lt $n;$j++){
        $letter=$letters[$j]
        if($letter.Id -lt 0 -or $letter.Alpha -lt 0 -or $letter.Alpha -gt 1 -or
           [Math]::Abs($letter.X) -gt 680 -or $letter.Y -lt 40 -or $letter.Y -gt 410){throw "歌词越界 $i / $j"}
    }
}
foreach($sec in 0,29,132,211,281,323,0){if($score.Sample($sec,$letters)){throw "间奏仍显示歌词 $sec"}}
$score.FirstCue=3
if($score.Sample(50,$letters) -ne 0 -or $score.Sample(51.67,$letters) -ne 2 -or
   $score.Sample(52.4,$letters) -ne 10 -or $score.Sample(51.67,$letters) -ne 2){throw 'IRA 退场时歌词不匹配'}
$score.FirstCue=0
if($score.Sample(32,$letters) -ne 8){throw '循环首句缺失'}
Write-Output "背景飘词通过，33 句，214 个字形，每秒 30 帧，共 $i 帧，同屏最多 $peak 字。"
$reader=[IO.StreamReader]::new($framework.GetManifestResourceStream('BusCombat.cinema_motion.json'))
try {$compiled=$reader.ReadToEnd()} finally {$reader.Dispose()}
$motionFile=Join-Path $root '../巴士战斗框架/resource/ui/cinema_motion.js'
$expected=& node -e "process.stdout.write(JSON.stringify(require(process.argv[1])))" ([IO.Path]::GetFullPath($motionFile))
if($LASTEXITCODE -ne 0 -or $compiled -cne $expected){throw '框架插件和离线页的纹章时序不同，请重新编译框架'}
$motion=$compiled|ConvertFrom-Json -AsHashtable
foreach($key in $motion.names){
    if($key -eq 'black'){continue}
    if("BusCombat.cinema_$key.png" -cnotin $resources){throw "缺少框架纹章 $key"}
    $part=$framework.GetManifestResourceStream("BusCombat.cinema_$key.png")
    try{
        $png=Join-Path (Split-Path -Parent $motionFile) "cinema_$key.png"
        if((Get-FileHash -InputStream $part).Hash -ne (Get-FileHash -LiteralPath $png).Hash){throw "框架中的纹章贴图已过期 $key"}
    } finally {$part.Dispose()}
}
if($motion.title.Count -ne 108 -or $motion.clock.Count -ne 75 -or $motion.blade.Count -ne 78){throw '开场纹章帧数不符'}
# 模拟转场卡顿、首帧迟到和慢帧。调用实际播放时钟，无须启动 Unity。
$cinemaType=$framework.GetType('BusCombat.BusCinema',$true)
$clockStep=$cinemaType.GetMethod('OpeningTime',[Reflection.BindingFlags]'Static,NonPublic')
$driftStep=$framework.GetType('BusCombat.SceneMotion',$true).GetMethod('DriftTime',[Reflection.BindingFlags]'Static,NonPublic')
# 框架保留可选的冻结能力，但本次屋顶演出的地板和楼景必须继续横移。
$lockedAt=[single]13.75
foreach($dt in @(0.016,0.1,3.6,52.05)){
    if($driftStep.Invoke($null,@($lockedAt,[single]$dt,$true)) -ne $lockedAt){throw '框架的可选冻结开关失效'}
}
if($driftStep.Invoke($null,@($lockedAt,[single]0.25,$false)) -ne 14){throw '剧情退场后横移不连续'}
$titleLength=[single]($motion.title.Count/30)
$elapsed=[single]0
foreach($dt in @(3.46,0.1,2.2)){
    $elapsed=$clockStep.Invoke($null,@($elapsed,[single]$dt,$titleLength,$false))
    if($elapsed -ne 0){throw '未画出首帧，开场时间已前进'}
}
$firstHit=$clockStep.Invoke($null,@($elapsed,[single]3.42,$titleLength,$true))
if($firstHit -gt .067 -or $firstHit -le 0){throw '首帧卡顿跳过命定之战'}
$seen=[Collections.Generic.HashSet[int]]::new()
for($sample=0;$sample -lt 250 -and $elapsed -lt $titleLength;$sample++){
    [void]$seen.Add([int][math]::Floor($elapsed*30+.0001))
    $elapsed=$clockStep.Invoke($null,@($elapsed,[single](1/60),$titleLength,$true))
}
if($seen.Count -ne 108 -or $elapsed -ne $titleLength){throw "命定之战播放不完整 $($seen.Count)"}
if([math]::Abs($clockStep.Invoke($null,@($elapsed,[single]0.2,$titleLength,$true))-3.8) -gt .0001){throw '开场后仍然限时'}
$section=$framework.GetType('BusCombat.BusCinema+Emblem',$true)
$intro=[Enum]::Parse($section,'Proelium')
$duration=$cinemaType.GetMethod('EmblemDuration').Invoke($null,@($intro))
if($duration -ne $titleLength){throw '实际开场时长不一致'}
$catalog=$cinemaType.GetMethod('Layers',[Reflection.BindingFlags]'Static,NonPublic').Invoke($null,@($intro))
$introFiles=$cinemaType.GetMethod('ImageIds',[Reflection.BindingFlags]'Static,NonPublic').Invoke($null,(,$catalog))
if($introFiles.Count -ne 10 -or 0 -in $introFiles){throw '预热列表不正确'}
Write-Output "命定之战预载 $($introFiles.Count) 张，首帧迟到不丢时间，60 帧模拟覆盖 $($seen.Count) 帧标题"
function Get-PlateLayers([string]$Section,[int]$Index){
    $layers=@{}
    foreach($layer in $motion[$Section][$Index]){
        if($layer.Count -ne 12 -or $layer[0] -lt 0 -or $layer[0] -ge $motion.names.Count){throw "纹章图层无效 $Section $Index"}
        $name=$motion.names[$layer[0]]
        if(!$layers.ContainsKey($name)){$layers[$name]=@()}
        $layers[$name]+=,$layer
    }
    return $layers
}
$strike=Get-PlateLayers title 30
$boards=Get-PlateLayers title 40
$letters=Get-PlateLayers title 54
$ring=Get-PlateLayers title 85
$beams=Get-PlateLayers clock 47
$gold=Get-PlateLayers clock 51
$smoke=Get-PlateLayers clock 60
$turn=Get-PlateLayers blade 36
$sparks=Get-PlateLayers blade 46
$red=Get-PlateLayers blade 51
$trail=Get-PlateLayers blade 61
$corners=Get-PlateLayers blade 75
if(!$strike.strike -or !$strike.scatter -or $boards.strike -or !$letters.gleam){throw '红板撞击与收字擦光时序异常'}
if(!$beams.nova -or !$beams.pressure -or !$gold.scatter -or !$smoke.vapour -or $smoke.sunwave){throw '金光射线、亮浪、退烟顺序异常'}
if(!$sparks.scatter -or $sparks.emberwave -or !$red.pressure -or $trail.emberwave -or !$trail.flower -or $corners.scatter){
    throw '红点、光环、剑花和余烬时序异常'
}
if($boards.wood.Count -ne 7 -or !$letters.headline -or !$letters.latin -or $ring.headline -or !$ring.sigil){throw '开战标题板条或退场顺序有误'}
if(!$gold.sunwave -or !$gold.shards -or $gold.dante[0][11] -ne 1){throw '破裂钟面、金色光浪或 Malkuth 分区缺失'}
if(!$turn.flower -or !$red.flower -or !$red.emberwave -or $red.dante[0][11] -ne 2 -or
    ($turn.flower[0][1..5] -join ',') -ne ($red.flower[0][1..5] -join ',') -or
    $corners.flower -or $corners.chain.Count -ne 4){throw 'IRA 剑花定位、红环或四角锁链退场异常'}
Write-Output "已核对镜头表、姿势、$($motion.names.Count-1) 张纹章贴图及 261 帧播放数据，标题、金环、红环和退场顺序通过。"
$tracks=[Newtonsoft.Json.Linq.JObject]::Parse($trackText.Substring($trackText.IndexOf('{')))
$checkedFrames=0
foreach($kind in 'opening','mask','ally'){
    $key=if($kind -eq 'ally'){'mask'}else{$kind}
    $track=$tracks.GetValue($key).ToObject([BusCombat.CinemaTrack])
    $short=$kind -eq 'ally'
    $length=if($short){$track.ShortLength}else{$track.duration}
    if($short){
        if([math]::Abs($length-4.1) -gt .001 -or [math]::Abs($track.ShortTime(1)-23.16) -gt .001 -or
           $track.Sample($track.ShortTime(3.8),1440).Pose -ne '13'){throw '我方松手或按动开关的时间不符'}
        foreach($source in 23.16,23.76,25.70,29.98){
            $elapsed=$track.ShortElapsed($source)
            if($elapsed -lt 0 -or $elapsed -ge $length -or [math]::Abs($track.ShortTime($elapsed)-$source) -gt .001){throw '我方动作音效未跟随短版'}
        }
    }
    foreach($width in 1440,1600){
        for($i=0;$i/30 -lt $length;$i++){
            $sec=if($short){$track.ShortTime($i/30)}else{$i/30}
            $frame=$track.Sample($sec,$width)
            if(!$frame.Pose -or $frame.Scale -le 0 -or [float]::IsNaN($frame.X+$frame.Top)){throw "镜头错误 $kind $i"}
            if($key -eq 'mask' -and $sec -ge 24.25 -and $sec -le 25.65){
                if($frame.Pose -ne '8' -or [Math]::Abs($frame.Foot(450)-554.7) -gt .1){throw '面具落稳前后脚点漂移'}
            }
            $checkedFrames++
        }
    }
}
Write-Output "16∶10 和 16∶9 镜头共抽样 $checkedFrames 帧。"
# 终局与全屏纹章分别检查。允许使用者更换声音，不能把某个音频文件写成必需项。
$emblem=[IO.File]::ReadAllText("$root/resource/屋顶/开场音效.js")
$cues=$emblem.Substring($emblem.IndexOf('['))|ConvertFrom-Json -AsHashtable
foreach($cue in $cues){
    if($cue.Count -ne 4 -or $cue[2] -isnot [string] -or $cue[1] -lt 0 -or $cue[1] -ge $shots.opening.duration -or
       $cue[3] -lt 0 -or $cue[3] -gt 1){throw '开场音效配置格式不符'}
    if($cue[2] -and !(Test-Path -LiteralPath "$root/resource/sound/$($cue[2])" -PathType Leaf)){throw "找不到纹章声音 $($cue[2])"}
}
foreach($file in '演出 showsq/indexfather_showsq_0.ogg','演出 sq2/indexfather_sq2_1.ogg'){
    if(!(Test-Path -LiteralPath "$root/resource/sound/04 战斗音效/$file" -PathType Leaf)){throw "找不到过场声音 $file"}
}
$endingPath=Join-Path $root 'resource/屋顶'
$ending=[IO.File]::ReadAllText("$endingPath/终局.js")
$reader=[IO.StreamReader]::new($library.GetManifestResourceStream('Rien.Cinema.finale'))
try {if($reader.ReadToEnd() -cne $ending){throw '终局与插件版本不符'}} finally {$reader.Dispose()}
$json=$ending.Substring($ending.IndexOf('{'))
$final=$json|ConvertFrom-Json -AsHashtable
$board=[Newtonsoft.Json.Linq.JObject]::Parse($json).GetValue('board').ToObject([BusCombat.CinemaBoard])
$score=[Newtonsoft.Json.Linq.JObject]::Parse($json).GetValue('music').ToObject([BusCombat.BattleScore])
$allLayers=@($board.layers)+@($board.inserts|ForEach-Object {$_.shot.layers})+@($board.overlay)
if($board.inserts.Count -ne 2 -or [math]::Abs($board.duration-164.876) -gt .001 -or
   $final.attack -ne 26.606 -or $final.impact -ne 27.076){throw '终局高潮落点错误'}
foreach($case in @(@(0,0),@(13.2,.1),@(16.18,3.08),@(18.3,.1),@(23.276,5.2),@(24.076,6),@(25.876,7.8),@(26.606,8.53),@(27.076,9),@(31.826,13.75),@(34.076,16),@(150.406,132.33))){
    $time=[single]0
    $section=$board.Locate($case[0],[ref]$time)
    if([math]::Abs($time-$case[1]) -gt .0001){throw "镜头错位 $case"}
}
if([math]::Abs($score.BattleTime(138.03,$false)-21.63) -gt .0001 -or $score.BattleTime(138.03,$true) -ne 138.03 -or
   [math]::Abs($score.BattleTime(198.46,$true)-85.761) -gt .0001 -or
   [math]::Abs($score.EndingTime($final.impact)-249.739) -gt .001){throw '战斗回环或终局衔接错误'}
$backingPath=Join-Path $endingPath 'SAIKAI_Inst.ogg'
if(Test-Path -LiteralPath $backingPath){
    $audioBytes=[IO.File]::ReadAllBytes($backingPath)
    $audioText=[Text.Encoding]::ASCII.GetString($audioBytes)
    $lastPage=$audioText.LastIndexOf('OggS',[StringComparison]::Ordinal)
    $codec=$audioText.IndexOf('vorbis',[StringComparison]::Ordinal)
    if($codec -lt 1 -or $lastPage -lt $codec){throw '伴奏缺少有效的 Vorbis 音轨'}
    $seconds=[BitConverter]::ToUInt64($audioBytes,($lastPage+6))/[double][BitConverter]::ToUInt32($audioBytes,($codec+11))
    if($seconds -lt $score.backingEnd+$score.backingTail -or
       $score.Overlap($false) -ne 3.4 -or $score.Overlap($true) -ne 2){throw '伴奏长度或交叠时间错误'}
    $audioBytes=$audioText=$null
    Write-Output "本地伴奏 $seconds 秒，覆盖战斗回环和交叠。"
}else{Write-Warning '未提供本地伴奏，战斗沿用单轨回环。'}
if('BusCombat.cinema_edge.png' -cnotin $resources){throw '缺少战场边缘流雾'}
if(!$score.LongCycle -or $score.swapAt -ne 138 -or $score.swapFade -ne .24 -or
   $score.LoopEnd($true) -le $score.climax -or $score.LoopEnd($false) -ge $score.climax -or
   [math]::Abs($score.LoopEnd($false)-$score.LoopStart($false)-112.699) -gt .0001 -or
   [math]::Abs($score.LoopEnd($true)-$score.LoopStart($true)-163.652) -gt .0001){throw '二阶段换声或伴奏回环不符'}
Write-Output '二阶段原唱回环 112.699 秒，伴奏回环 163.652 秒，间奏换声。'
foreach($phase in $false,$true){
    $now=0
    $loops=0
    for($i=0;$i -lt 24000;$i++){
        $next=$score.BattleTime($now+0.05,$phase)
        if($next -lt $now){
            $loops++
            if(!$phase -and [math]::Abs($now+.05-$next-116.4) -gt .001){throw '一阶段循环周期异常'}
        }
        $now=$next
        if($now -lt 0 -or $now -ge $score.climax){throw '普通战斗提前播放高潮'}
    }
    if($loops -lt 9){throw '长战斗未持续循环'}
}
for($i=0;$i -le 3600;$i++){
    if([math]::Abs($score.EndingTime($i/100)-222.663-$i/100) -gt .0001){throw "终局人声跳转 $i"}
}
$mix=$score.mix
if($mix.sections.Length -ne 4 -or $mix.overlap -ne 1.28 -or $mix.Section(64.087) -ne 0 -or
   [math]::Abs($mix.GainAt(35.21)-.39) -gt .0001 -or $mix.GainAt(161.8) -lt .45 -or $mix.GainAt(164.876) -gt .001){throw '对白混音时间表有误'}
for($frame=0;$frame -lt $board.duration*60;$frame++){
    $at=$frame/60.0
    $section=$mix.Section($at)
    $power=0
    for($seg=0;$seg -lt 4;$seg++){
        $k=$mix.Weight($seg,$at)
        if($k -gt 0){
            $p=$mix.Position($seg,$at)
            if($seg -gt $section -or $seg -lt $section-1 -or ($seg -gt 0 -and $p -lt 287.149) -or $p -gt 317){throw "尾奏越界 $at $p"}
            $power+=$k*$k
        }
    }
    if([math]::Abs($power-1) -gt .0001){throw "尾奏接缝音量错误 $at"}
}
Write-Output "已核对插入镜头 $($allLayers.Count-$board.layers.Length-$board.overlay.Length) 层、两阶段各 20 分钟回环、终局连续播放至 27.076 秒命中。三次尾奏交叠和末句淡出通过。"
if($final.dialogue.Count -ne 22 -or $final.places.Count -ne 3 -or $final.dialogue[19][2] -cne '$lead' -or
   $final.attack -ge $final.impact -or $final.dialogue[-1][1] -ge $board.duration){throw '屋顶收尾缺帧或角色错误'}
$lines=[IO.File]::ReadAllText("$endingPath/回忆对白.json")|ConvertFrom-Json
$voiceRoot=Join-Path $root 'resource/sound/03 剧情与反应/屋顶回忆'
if($final.voices.Count -ne 22){throw '回忆语音索引不完整'}
for($i=0;$i -lt 22;$i++){
    $d=$final.dialogue[$i]
    $place=$final.places[$(if($i -lt 11){0}elseif($i -lt 18){1}else{2})]
    if($d[3] -cne $lines[$i] -or $d[0] -lt ($place[0]-.5) -or $d[0] -ge $d[1] -or
       ($i -and $d[0] -le $final.dialogue[$i-1][1])){throw "回忆对白错误 $i"}
    $voice=$final.voices[$i]
    if($i -eq 19){
        if($null -ne $voice){throw '调查员的回话应只显示字幕'}
        continue
    }
    if($voice.id -cne "S903V-$(2104+$i)" -or $voice.time -ne $d[0] -or
       $voice.until -le $voice.time -or $d[2] -ceq '$lead'){throw "语音或起点错误 $i"}
    $clip=[IO.File]::ReadAllBytes("$voiceRoot/$($voice.id).ogg")
    if($clip.Length -lt 128 -or [Text.Encoding]::ASCII.GetString($clip,0,4) -cne 'OggS'){throw "回忆语音无效 $i"}
}
$names=@('standin')+@($allLayers.art|Where-Object {$_ -cmatch '^[a-z]+$'}|Sort-Object -Unique)
$poses="$root/Assets/Resources/Texture/RoleModel/里恩武器动作预览"
foreach($pair in @(@('rien','idle_000'),@('recoil','react_-07'))){
    if((Get-FileHash -LiteralPath "$endingPath/终局/$($pair[0]).png").Hash -ne
       (Get-FileHash -LiteralPath "$poses/rien_b12_hurt_open_$($pair[1]).png").Hash){throw "里恩终局须为无面具 $pair"}
}
$reaction=@($board.layers|Where-Object art -eq 'recoil')
if($reaction.Count -ne 3 -or !$reaction[0].silhouette -or $reaction[0].keys.Count -lt 12 -or
    $reaction[0].keys[0][0] -lt 10.08 -or $reaction[0].keys[-1][0] -gt 11.47 -or
    $reaction[1].silhouette -or $reaction[2].silhouette -or $reaction[2].keys[0][0] -lt 132){
    throw '黑白段须使用无面具受击黑影，复色和回场沿用彩色受击'
}
foreach($key in $names){
    $stream=$library.GetManifestResourceStream("Rien.Cinema.end.$key.png")
    if(!$stream){throw "缺少终局图层 $key"}
    try{
        if((Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath "$endingPath/终局/$key.png").Hash){throw "终局图层过期 $key"}
    }finally{$stream.Dispose()}
}
$rect=[UnityEngine.Rect]::new(0,0,0,0)
$angle=[single]0
$alpha=[single]0
# 顶部歌词必须用放映时间，在插入镜头、红闪、复色和海面都能独立命中。
$lyricData=$scoreText.Substring($scoreText.IndexOf('{'))|ConvertFrom-Json
$verse=[IO.File]::ReadAllBytes("$endingPath/终局/verse.png")
$vw=[int]$verse[18]*256+$verse[19]
$vh=[int]$verse[22]*256+$verse[23]
if($board.overlay.Length -ne 12){throw '终局红字句数错误'}
for($i=0;$i -lt 12;$i++){
    $row=$board.overlay[$i]
    $line=$lyricData.cues[21+$i]
    $from=$row.keys[0][0]
    $to=$row.keys[-1][0]
    if($row.art -ne 'verse' -or $final.board.overlay[$i].text -cne $line.text -or
       [math]::Abs($from+$score.climax+$lyricData.offset+$lyricData.lead-$line.start) -gt .001 -or
       ($i -gt 0 -and $board.overlay[$i-1].keys[-1][0] -gt $from)){throw "终局红字句界或内容错误 $i"}
    $tiles=$row.sheet.At(($to-$from)*.9)
    if($tiles.Length -ne 6 -or $tiles[2]+2 -ne $vw -or ($tiles[3]+2)*12 -ne $vh -or
       $tiles[4] -ne 1 -or $tiles[5] -ne 1+$i*($tiles[3]+2)){throw "终局红字图集错误 $i"}
    foreach($width in 1440,1600){
        if(!$row.Sample(($from+$to)/2,$width,[ref]$rect,[ref]$angle,[ref]$alpha) -or
           $rect.center.x -ne $width/2 -or $rect.center.y -ne 94 -or $alpha -lt .99){throw "顶部歌词偏移 $i"}
    }
}
foreach($time in 1.5,13.1,18.2,23.176,26.606,27.076,28.55,34.076,41,56,63.7,64.2,110,153){
    $visibleLines=0
    foreach($row in $board.overlay){
        if($row.Sample($time,1440,[ref]$rect,[ref]$angle,[ref]$alpha)){$visibleLines++}
    }
    if($visibleLines -ne [int]($time -lt 64.087)){throw "终局歌词跨镜头异常 $time"}
}
Write-Output "终局顶部红字 12 句，已核对曲内时码、图集、切镜和海滩退场。"
foreach($pose in @($board.layers|Where-Object art -in 'rien','recoil')){
    for($frame=0;$frame -lt 65;$frame++){
        if($pose.Sample((9+$frame/60),1440,[ref]$rect,[ref]$angle,[ref]$alpha)){throw "红场提前出现里恩，帧 $frame"}
    }
}
foreach($sec in 10.24,10.58,10.94){
    if(!$reaction[0].Sample($sec,1440,[ref]$rect,[ref]$angle,[ref]$alpha) -or $alpha -lt .99 -or $rect.height -lt 450){
        throw "水墨受击黑影缺帧 $sec"
    }
}
# 同一条轨迹按深度分到调查员前后，逐帧检查取样、画布与图集边界。
$vortex=@($board.layers|Where-Object art -eq 'spiral')
$heroIndex=[array]::IndexOf($board.layers.art,'@hero')
if($vortex.Count -ne 2 -or $heroIndex -lt 0 -or [array]::IndexOf($board.layers,$vortex[0]) -ge $heroIndex -or
   [array]::IndexOf($board.layers,$vortex[1]) -le $heroIndex){throw '环绕气浪没有夹住人物层'}
$png=[IO.File]::ReadAllBytes("$endingPath/终局/spiral.png")
$sw=[int]$png[18]*256+$png[19]
$sh=[int]$png[22]*256+$png[23]
$visible=0
foreach($part in $vortex){
    $sheet=$part.sheet
    if($sheet.fps -ne 60 -or $sheet.frames.Length -ne 108 -or $part.keys[0][0] -ne 6){throw '蓄力采样时长不符'}
    for($i=0;$i -lt $sheet.frames.Length;$i++){
        $tiles=$sheet.At(($i+.1)/$sheet.fps)
        if(![object]::ReferenceEquals($tiles,$sheet.frames[$i]) -or $tiles.Length%6){throw "蓄力帧读取错误 $i"}
        if($tiles.Length){$visible++}
        for($j=0;$j -lt $tiles.Length;$j+=6){
            $x,$y,$w,$h,$u,$v=$tiles[$j..($j+5)]
            if($w -le 0 -or $h -le 0 -or $x -lt 0 -or $y -lt 0 -or $x+$w -gt $sheet.width -or $y+$h -gt $sheet.height -or
               $u -lt 1 -or $v -lt 1 -or $u+$w -ge $sw -or $v+$h -ge $sh){throw "蓄力区域越界 $i 第 $j 项"}
        }
    }
    if($null -ne $sheet.At(-.01) -or $null -ne $sheet.At(1.81)){throw '蓄力帧越过放映时间'}
}
if($visible -lt 150 -or 'crescent' -in $board.layers.art){throw '环绕气浪缺帧或还在使用固定弧线'}
Write-Output "蓄力图集 ${sw}×${sh}，人物前后两层各 108 帧通过。"
$wind=[IO.File]::ReadAllBytes("$endingPath/终局/current.png")
$cw=[int]$wind[18]*256+$wind[19]
$ch=[int]$wind[22]*256+$wind[23]
$gust=[IO.File]::ReadAllBytes("$endingPath/终局/gust.png")
$gw=[int]$gust[18]*256+$gust[19]
$gh=[int]$gust[22]*256+$gust[23]
$gustCount=0
foreach($shot in @($board)+@($board.inserts.shot)){
    $actor=[array]::IndexOf($shot.layers.art,'@hero')
    $windLayers=@($shot.layers|Where-Object art -eq 'current')
    $behind=@($windLayers|Where-Object {[array]::IndexOf($shot.layers,$_) -lt $actor})
    if($behind.Count -lt 2 -or $behind.Count*2 -ne $windLayers.Count -or 'rien' -notin $shot.layers.art){throw '对峙缺少站姿或前后风层'}
    $bursts=@($shot.layers|Where-Object art -eq 'gust')
    $rear=@($bursts|Where-Object {[array]::IndexOf($shot.layers,$_) -lt $actor})
    if(!$rear.Count -or $rear.Count*2 -ne $bursts.Count -or 'mist' -notin $shot.layers.art -or
       'vapor' -notin $shot.layers.art -or 'flake' -notin $shot.layers.art){throw '缺少雾、亮屑或前后阵风'}
    $gustCount+=$rear.Count
    foreach($layer in $bursts){
        $s=$layer.sheet
        if($s.loop -or $s.frames.Length -ne 84 -or $s.fps -le 0 -or $null -ne $s.At(84.1/$s.fps)){throw '阵风未正常收束'}
        $drawn=0
        for($i=0;$i -lt 84;$i++){
            $tiles=$s.At(($i+.1)/$s.fps)
            if(![object]::ReferenceEquals($tiles,$s.frames[$i]) -or $tiles.Length%6){throw "阵风错帧 $i"}
            if($tiles.Length){$drawn++}
            for($j=0;$j -lt $tiles.Length;$j+=6){
                $x,$y,$w,$h,$u,$v=$tiles[$j..($j+5)]
                if($w -le 0 -or $h -le 0 -or $x -lt 0 -or $y -lt 0 -or $x+$w -gt $s.width -or $y+$h -gt $s.height -or
                   $u -lt 1 -or $v -lt 1 -or $u+$w -ge $gw -or $v+$h -ge $gh){throw "阵风图集越界 $i"}
            }
        }
        if($drawn -lt 40){throw '阵风可见帧不足'}
    }
    foreach($layer in $windLayers){
        $s=$layer.sheet
        if(!$s.loop -or $s.frames.Count -ne 60 -or $null -ne $s.At(-.01)){throw '旋风周期错误'}
        for($i=0;$i -lt 60;$i++){
            $tiles=$s.At((120+$i+.1)/$s.fps)
            if(![object]::ReferenceEquals($tiles,$s.frames[$i]) -or !$tiles.Length -or $tiles.Length%6){throw "旋风循环断帧 $i"}
            for($j=0;$j -lt $tiles.Length;$j+=6){
                $x,$y,$w,$h,$u,$v=$tiles[$j..($j+5)]
                if($w -le 0 -or $h -le 0 -or $x -lt 0 -or $y -lt 0 -or $x+$w -gt $s.width -or $y+$h -gt $s.height -or
                   $u -lt 1 -or $v -lt 1 -or $u+$w -ge $cw -or $v+$h -ge $ch){throw "旋风图集越界 $i"}
            }
        }
    }
}
if($gustCount -ne 10){throw "阵风次数错误 $gustCount"}
$priorSpan=0
foreach($check in @(@(1,1),@(3,2),@(5.5,3),@(8,4),@(11,5),@(13.11,5),@(14.5,6),@(17.7,7),@(18.25,7),@(21,8),@(23.8,9),@(25.95,9),@(26.606,9))){
    $local=[single]0
    $shot=$board.Locate($check[0],[ref]$local)
    $count=0
    $span=0
    foreach($part in $shot.layers){
        if($part.art -eq '@hero'){
            [void]$part.Sample($local,1440,[ref]$rect,[ref]$angle,[ref]$alpha)
            $span/=$rect.height
            break
        }
        if($part.art -eq 'current' -and $part.Sample($local,1440,[ref]$rect,[ref]$angle,[ref]$alpha)){
            $span=[math]::Max($span,$rect.width)
            if($check[0] -eq 1 -and ($alpha -lt .1 -or $alpha -gt .5 -or $rect.center.y -ge 850 -or $rect.width -lt 340)){throw '第一秒脚边气旋应淡入'}
            if($count -eq 0 -and $check[0] -eq 26.606 -and $alpha -lt .99){throw '起手前风势已弱'}
            $count++
        }
    }
    if($count -ne $check[1] -or $span -le $priorSpan){throw "风层数量或范围不符 $check $count $span"}
    $priorSpan=$span
}
$glint=@($board.layers|Where-Object art -eq 'glint')
if($glint.Count -ne 1 -or !$glint[0].Sample(8.53,1440,[ref]$rect,[ref]$angle,[ref]$alpha) -or
    $alpha -lt .99 -or $rect.width -gt 440 -or [Math]::Abs($rect.center.x-599) -gt 2){throw '出鞘十字白光应在良秀的鞘边达到峰值'}
foreach($beam in $board.layers|Where-Object art -eq 'beam'){
    if($beam.keys[-1][0] -gt 8 -and $beam.keys[0][0] -lt 9){throw '出鞘时出现穿过调查员的长光束'}
}
$glass=@($board.inserts[0].shot.layers|Where-Object art -eq 'mirror')
if($glass.Count -ne 97 -or $final.projection[0] -ne 10.46 -or $final.projection[1] -le $final.board.duration){throw '碎镜和投影时段不符'}
foreach($piece in $glass){
    $tile=$piece.sheet.At(.13)
    if($tile.Length -ne 6 -or $tile[4]+$tile[2] -ge 1536 -or $tile[5]+$tile[3] -ge 1536){throw '碎镜图集越界'}
}
$posesInFilm=@('reverie','turn','look','pivot','brace','shift','poise','draw','dash','swing','follow')
foreach($point in @(@(9.83,'@hero'),@(10.62,'reverie'),@(13.2,'reverie'),@(15.58,'look'),@(16.33,'brace'),
    @(20.2,'brace'),@(25.13,'poise'),@(26.63,'draw'),@(26.73,'dash'),@(26.82,'swing'),@(26.9,'follow'),@(27.24,''),@(30.6,'follow'),@(151,'follow'),@(157,'follow'),@(163,'follow'))){
    $local=[single]0
    $shot=$board.Locate($point[0],[ref]$local)
    $visible=@(foreach($layer in $shot.layers){
        if($layer.art -eq '@hero'){
            if($point[0] -ge $final.projection[0] -and $point[0] -lt $final.projection[1]){continue}
        }elseif($layer.art -notin $posesInFilm){continue}
        if($layer.Sample($local,1440,[ref]$rect,[ref]$angle,[ref]$alpha)){$layer.art}
    })
    if(($visible -join ',') -ne $point[1]){throw "投影换姿不符 $point $visible"}
}
Write-Output '碎镜、立刀、蓄力、自动挥刀、红场无角色、黑白受击、回忆后保持良秀收势及九股旋风通过。'
foreach($layer in $allLayers){
    $lastSec=-1
    foreach($point in $layer.keys){
        if($point.Length -ne 7 -or $point[0] -le $lastSec -or $point[3] -le 0 -or $point[4] -le 0 -or $point[6] -lt 0 -or $point[6] -gt 1){
            throw "终局关键帧异常 $($layer.art) $point"
        }
        $lastSec=$point[0]
    }
    foreach($width in 1440,1600){
        $mid=($layer.keys[0][0]+$lastSec)/2
        # 两端的接景红线在中段透明，只在相邻两帧都明确透明时改查可见帧。
        for($k=1;$k -lt $layer.keys.Length;$k++){
            if($layer.keys[$k][0] -lt $mid){continue}
            if(!$layer.keys[$k-1][6] -and !$layer.keys[$k][6]){
                foreach($key in $layer.keys){if($key[6] -gt .001){$mid=$key[0];break}}
            }
            break
        }
        if(!$layer.Sample($mid,$width,[ref]$rect,[ref]$angle,[ref]$alpha) -or
           [float]::IsNaN($rect.x+$rect.y+$angle+$alpha) -or $rect.height -le 0 -or
           ($layer.cover -and $rect.width -lt $width)){throw "终局图层采样失败 $($layer.art) $mid"}
    }
}
# 收势只改变刃光的粗细和亮度，长度、中心、方向保持不动。回到屋顶必须接上原来的刀痕。
$strokeCount=0
$residue=@()
foreach($layer in $board.layers){
    if($layer.art -notin 'blade','filament','remnant','arc','arcwire','arcchips'){continue}
    $stable=@($layer.keys | Where-Object {$_[0] -ge 12.24 -or $layer.art -ne 'arc'})
    if(!$stable.Count){continue}
    $anchor=$stable[0]
    foreach($k in $stable){
        foreach($index in 1,2,3,5){
            if($k[$index] -ne $anchor[$index]){throw "刃光的位置、长度或角度漂移 $($layer.art) $($k[0])"}
        }
    }
    if($layer.art -eq 'remnant'){$residue+=,$layer}
    if($layer.art -eq 'blade' -and $anchor[0] -gt 11){
        $peak=($stable|ForEach-Object {$_[4]}|Measure-Object -Maximum).Maximum
        if($stable[-1][4] -gt .25*$peak){throw '主刀光未收细'}
        $strokeCount++
    }
}
if($strokeCount -ne 1 -or $residue.Count -ne 2 -or
    ($residue[0].keys[-1][1..6] -join ',') -ne ($residue[1].keys[0][1..6] -join ',')){throw '回场残光未接续'}
foreach($art in '@hero','recoil','arc','arcwire','remnant'){
    $hold=@($board.layers|Where-Object {$_.art -eq $art -and $_.keys[-1][0] -gt 132.32})
    if($hold.Count -ne 1){throw "屋顶回场缺少唯一图层 $art"}
    $layer=$hold[0]
    foreach($key in $layer.keys){
        if(($key[1..6] -join ',') -ne ($layer.keys[0][1..6] -join ',')){throw "回场对白期间姿势或刀光变化 $art"}
    }
    foreach($line in $final.dialogue[18..21]){
        $local=[single]0
        $shot=$board.Locate((($line[0]+$line[1])*.5),[ref]$local)
        if($shot -ne $board -or !$layer.Sample($local,1440,[ref]$rect,[ref]$angle,[ref]$alpha) -or $alpha -lt .6){throw "回场对白丢失 $art $line"}
    }
}
Write-Output '10 次阵风和 21 段原声通过，回到屋顶的四句均保持斩落姿势和刀光。'
$hits=[Collections.Generic.List[string]]::new()
$events=[BusCombat.CinemaEvents]::new()
$events.At($final.attack,{$hits.Add('attack')})
$events.At($final.impact,{$hits.Add('light')})
$events.Advance($final.attack-.1)
if($hits.Count){throw '调查员提前出手'}
foreach($time in $final.attack,$final.attack,$final.impact,$final.impact,50,155,$board.duration){$events.Advance($time)}
if(($hits -join ',') -ne 'attack,light'){throw '终局攻击重复或漏发'}
Write-Output "终局已核对 $($board.layers.Length) 个图层、$($names.Count) 张贴图、22 句对白，两种宽度均通过，跨帧事件只触发一次。"
if (!('RienPartner.MoveChecks' -as [type])) {
    Add-Type -Path "$root/src/Rules.cs","$root/src/RienMoves.cs","$root/src/RienTiming.cs","$root/src/Announcements.cs","$root/src/RoofRules.cs","$root/tools/check_roof.cs","$root/tools/check_moves.cs"
}
Write-Output "屋顶机制通过 $([RienPartner.RoofChecks]::Run()) 项，含转火、共享保命、阶段与计数。"
$voiceMap=@{}
foreach($line in ([IO.File]::ReadAllText("$root/resource/voice-subtitles.json")|ConvertFrom-Json).lines){
    if($line.file -like '02 *'){$voiceMap[$line.id]=$line}
}
$skillVoices=@{886127='19';886128='20';886129='21';886130='24,24-01,25';886131='33,34';886132='36,36-01,37,37-01'}
$checkedVoices=@{}
foreach($unmasked in $false,$true){
    foreach($id in 886121..886133){
        $expected=[string]$skillVoices[$id]
        if($unmasked -and $id -in 886127..886129){$expected=[string]([int]$expected+9)}
        $pool=[RienPartner.MoveChecks]::AttackVoice($id,$unmasked)
        if(($pool -join ',') -cne $expected){throw "技能语音不符 $id 摘面具=$unmasked"}
        foreach($suffix in $pool){
            $line=$voiceMap["9SV-BAT17-$suffix"]
            if(!$line.text -or !$line.file){throw "缺少技能语音或字幕 $suffix"}
            $bytes=[IO.File]::ReadAllBytes("$root/resource/sound/$($line.file)")
            if([Text.Encoding]::ASCII.GetString($bytes,0,4) -cne 'OggS'){throw "语音文件异常 $suffix"}
            $checkedVoices[$suffix]=$true
        }
    }
}
Write-Output "敌方技能语音已核对 $($checkedVoices.Count) 条及对应字幕，含两阶段和反击排除。"
$weapons=(Get-Content -LiteralPath "$root/resource/weapon-actions.json" -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable).weapons
$owner=@{}
foreach($entry in $weapons.GetEnumerator()){
    foreach($name in $entry.Value.actions.Keys){$owner[$name]=[int]$entry.Key-1}
}
$sequence=Get-Content -LiteralPath "$root/resource/战斗/演出/sequence.json" -Raw | ConvertFrom-Json
$owners=foreach($clip in $sequence){
    if($clip.hit -lt 0){-1}else{$owner[$clip.key.Split('.')[0]]}
}
$editor=Get-Content -LiteralPath "$root/tools/rien-editor.json" -Raw -Encoding UTF8|ConvertFrom-Json -AsHashtable
$menu=foreach($weapon in '手斧','锥','手半剑','刺剑','锤子','大剑','长枪','鞭子','镰刀'){$editor.skillGroups[$weapon]}
[RienPartner.MoveChecks]::Run([int[]]$owners,[int[]]$menu)
# 保留原工程的轨迹回归。正式包只放四段共用分镜、墨焰和官方图层，999.bin 是 JSON 音轨。
foreach($index in 0..43){
    $clip=$sequence[[RienPartner.MoveChecks]::Source($index)]
    [RienPartner.MoveChecks]::CheckTrack($index,[int[][]]$clip.track,[float]$clip.x)
}
$showRoot=Join-Path $root 'resource/战斗/演出'
$officialRoot=Join-Path $showRoot '官方图层'
$officialIndex=Get-Content -LiteralPath "$officialRoot/official-index.part" -Encoding UTF8 -Raw | ConvertFrom-Json -AsHashtable
if($officialIndex.version -ne 1 -or $officialIndex.moves.Count -ne 56 -or $officialIndex.parts -lt 1){throw '官方图层目录不完整'}
$shared=9..12
$expectedShow=@($shared | ForEach-Object {"Rien.Show.$_.bin"})
$expectedShow+='Rien.Show.999.bin','Rien.Show.official-index.part'
$expectedShow+=@(0..($officialIndex.parts-1) | ForEach-Object {"Rien.Show.official-$_.part"})
$packedShow=@($embedded | Where-Object {$_ -match '^Rien\.Show\.(\d+\.bin|official-.*\.part)$'})
$difference=Compare-Object $expectedShow $packedShow -CaseSensitive
if($difference){throw "正式分镜或官方分块清单不符 $($difference.InputObject -join ', ')"}
if($embedded -match '^Rien\.Show\.(?!(9|10|11|12)\.)\d+\.bin\.\d+\.part$'){throw '正式包残留旧武器分镜块'}
# verify_combat 已验证本地索引中的每个贴图范围。再逐块比对嵌入内容，避免构建时混入旧块。
foreach($file in @((Get-Item -LiteralPath "$showRoot/999.bin")) + @(Get-ChildItem -LiteralPath $officialRoot -File -Filter '*.part')){
    $stream=$library.GetManifestResourceStream("Rien.Show.$($file.Name)")
    if(!$stream){throw "缺少官方资源 $($file.Name)"}
    try {
        if($stream.Length -ne $file.Length -or (Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $file.FullName).Hash){
            throw "官方资源与本地不一致 $($file.Name)"
        }
    } finally {$stream.Dispose()}
}
$packed=0
foreach($index in ($shared+40)){
    if($index -lt 40){$clip=$sequence[$index]}
    $filename=if($index -eq 40){'ready-mask.frames'}else{"$index.bin"}
    $expected=if($index -eq 40){133}else{$clip.count+$clip.inkFrames}
    $reader=[IO.BinaryReader]::new($library.GetManifestResourceStream("Rien.Show.$filename"))
    try {
        $magic=$reader.ReadUInt32()
        if ($magic -notin 0x32464952,0x32584952) {throw "分镜未打包 $filename"}
        $width=[int]$reader.ReadUInt16();$height=[int]$reader.ReadUInt16()
        $rows=[int]$reader.ReadUInt16()
        $expectedWidth=360
        $expectedRows=2
        if($index -lt 40){
            $zoom=if($clip.zoom){[double]$clip.zoom}else{1.0}
            $masterWidth=20*[math]::Ceiling(56*$zoom)
            $expectedWidth=5*[math]::Round($masterWidth*2/15)
            if($index -in 11,12){$expectedRows=1}
        }
        if($width -ne $expectedWidth -or $height*5 -ne $width*3 -or $rows -ne $expectedRows -or $reader.ReadUInt16() -ne $expected){throw "分镜规格不符 $filename"}
        $previousPart=-1;$end=0;$partSize=0
        for($f=0;$f -lt $expected;$f++){
            if($magic -eq 0x32584952){
                $part=$reader.ReadUInt16()
                $offset=$reader.ReadInt32()
                if($part -ne $previousPart){
                    if($part -ne $previousPart+1 -or $end -ne $partSize){throw "分镜块顺序错误 $filename $part"}
                    $chunk=$library.GetManifestResourceStream("Rien.Show.$filename.$part.part")
                    if(!$chunk){throw "分镜块缺失 $filename $part"}
                    try{$partSize=$chunk.Length}finally{$chunk.Dispose()}
                    $previousPart=$part;$end=0
                }
                if($offset -ne $end){throw "分镜帧偏移错误 $filename $f"}
            }
            $size=$reader.ReadInt32()
            if ($size -lt 8*$rows+24 -or $size -gt $width*$height*$rows*5) {throw "分镜块异常 $index $f"}
            if($magic -eq 0x32584952){$end+=$size}
            else{[void]$reader.BaseStream.Seek($size,[IO.SeekOrigin]::Current)}
            $packed++
        }
        if ($end -ne $partSize -or $reader.BaseStream.Position -ne $reader.BaseStream.Length) {throw "高清分镜长度异常 $index"}
    } finally {$reader.Dispose()}
}
Write-Output "官方武器 $($officialIndex.moves.Count) 段，$($officialIndex.parts) 块，已核对音轨。共用分镜及待机墨焰 $packed 帧。"
foreach ($name in 'ready-mask.frames','addiction.png','charge.png','thrust-charge.png') {
    if ("Rien.Show.$name" -notin $embedded) {throw "缺少就绪或成瘾资源 $name"}
}
foreach($slot in 8,9,10,11,13,14){
    if("Rien.Show.light-$slot.png" -notin $embedded){throw "缺少高清武器光效 $slot"}
}
$used=[Collections.Generic.HashSet[string]]::new()
foreach($i in 1..3) {
    if ("Rien.Show.unlock$i.png" -notin $embedded) {throw "解放阶段缺少粒子图 $i"}
}
$transitionPoses=@(& "$PSScriptRoot/get_transition_poses.ps1")
$expectedPoses=@($transitionPoses | ForEach-Object {"Rien.Show.poses.$($_.Name)"})
$packedPoses=@($embedded | Where-Object { $_ -match '^Rien\.Show\.poses\.' })
$poseDifference=Compare-Object $expectedPoses $packedPoses -CaseSensitive
if($poseDifference){throw "换面切图缺失或仍含旧武器姿势 $($poseDifference.InputObject -join ', ')"}
foreach($pose in $transitionPoses){
    $stream=$library.GetManifestResourceStream("Rien.Show.poses.$($pose.Name)")
    try {
        if(!$stream -or (Get-FileHash -InputStream $stream).Hash -ne (Get-FileHash -LiteralPath $pose.FullName).Hash){
            throw "换面切图内容不符 $($pose.Name)"
        }
    } finally {if($stream){$stream.Dispose()}}
}
$byKey=@{}
foreach ($anim in $model.AnimationList) {
    if ($byKey.Contains($anim.Key)) {throw "重复动作 $($anim.Key)"}
    $byKey[$anim.Key]=$anim
    $open=$anim.Key.StartsWith('open_')
    $base=$anim.Key -replace '^open_',''
    $prefix=if ($open) {'open_'} else {''}
    if($base -in 'idle','battle_idle','sp_idle'){
        if(!$anim.IsLoop -or $anim.SpriteDatas.Count -ne 24 -or [Math]::Abs($anim.IntervalTime-0.125) -gt 0.001){throw "待机时序 $($anim.Key)"}
        for($index=0;$index -lt 24;$index++){
            if($anim.SpriteDatas[$index].AnimSprite.Key -ne "rien_p_${prefix}idle_$index"){throw "待机帧错位 $index"}
        }
    }
    if ($anim.Key.Length -gt 40 -or !$anim.SpriteDatas.Count -or $anim.Key -notin $model.PointPosDatas[0].AnimKeys) {throw $anim.Key}
    foreach ($f in $anim.SpriteDatas) {
        $name=$f.AnimSprite.Key
        if ($name.StartsWith('rien_p_open_') -ne $open) {throw "动作混用 $($anim.Key) $name"}
        if ($f.AnimSprite.ReferenceType -ne 1018 -or $name -notin $map['1018'].Key -or "Rien.HD.$name.png" -notin $embedded) {throw $name}
        [void]$used.Add($name)
    }
}
foreach ($key in 'idle','battle_idle','sp_idle','move','walk','run','guard','attack','cast','shoot','gethit','hurt','dodge','death','coma') {
    $a=$byKey[$key];$b=$byKey['open_'+$key]
    if (!$a -or !$b -or $a.SpriteDatas.Count -ne $b.SpriteDatas.Count -or $a.IntervalTime -ne $b.IntervalTime) {throw "双态缺失或帧数不一致 $key"}
}
foreach ($prefix in '','open_') {
    $hit=$byKey[$prefix+'gethit'];$dodge=$byKey[$prefix+'dodge'];$death=$byKey[$prefix+'death']
    if ($death.SpriteDatas.Count -ne 15) {throw '死亡时序不符'}
    foreach($still in $hit,$dodge,$byKey[$prefix+'hurt']){
        $pose=if($still.Key.EndsWith('dodge')){'evade'}else{'hit'}
        if ($still.SpriteDatas.Count -ne 1 -or $still.SpriteDatas[0].AnimSprite.Key -ne "rien_p_$prefix$pose" -or [Math]::Abs($still.IntervalTime-0.20) -gt .001) {throw '受击或闪避未直接切图'}
    }
    if ($byKey[$prefix+'coma'].SpriteDatas[0].AnimSprite.Key -ne $death.SpriteDatas[-1].AnimSprite.Key) {throw '倒下后姿势错误'}
}
foreach($key in $map['1018'].Key){
    if ("Rien.HD.$key.png" -notin $embedded -or (!$used.Contains($key) -and $key -notmatch '^rien_p_(open_)?(react_\d+|sidestep)$')) {throw "注册表与插件不符 $key"}
}
if ('Rien.Text.json' -notin $embedded) {throw '缺少文本资源'}
foreach ($code in '1004','1005','1006','1007') {
    if(!$map[$code].Count){throw "没有装备或战斗图标 $code"}
    foreach($f in $map[$code]){if(!(Test-Path -LiteralPath (Join-Path $assets ($f.Path+'.png')))){throw $f.Key}}
}
foreach ($row in @($icons)+@($map['1018'])) {
    foreach ($ext in '','.rtmeta','.rtview') {
        $file=Join-Path $assets ($row.Path+$row.Ext+$ext)
        if (!(Test-Path -LiteralPath $file -PathType Leaf) -or !(Get-Item -LiteralPath $file).Length) {throw $file}
    }
}
if ($Installed) {
    $list=Get-Content -LiteralPath "$root/temp/里恩伙伴-本机挂载清单.json" -Encoding UTF8 -Raw | ConvertFrom-Json -AsHashtable
    foreach ($entry in $list.GetEnumerator()) {
        if ($entry.Key -eq 'plugins/RienPartner.Local.rienpath') {
            $link=Join-Path $folder $entry.Key
            if ((Get-FileHash -LiteralPath $link).Hash -ne $entry.Value -or
                [IO.File]::ReadAllText($link) -ne (Join-Path $root 'resource') -or
                !(Test-Path -LiteralPath "$root/resource/voice-subtitles.json")) {throw "本机音源指向错误"}
            continue
        }
        foreach($base in $folder,$root) {
            if ((Get-FileHash -LiteralPath (Join-Path $base $entry.Key)).Hash -ne $entry.Value) {throw $entry.Key}
        }
    }
    Write-Output "挂载校验 $($list.Count) 文件"
}
Write-Output "通过 $($role.CharacterName.InputText) $($role.PartnerId)，模型 $($model.AnimationList.Count) 组，高清帧 $($used.Count) 张。"
