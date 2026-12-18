#Requires -Version 7.2
# 只读。默认检查游戏读取的外置分镜，也可传入待安装目录。
param([string]$Directory)
$ErrorActionPreference='Stop'
$mod=Split-Path -Parent $PSScriptRoot
$resources=Join-Path $mod 'resource'
if(!$Directory){$Directory=Join-Path $resources 'battle-scene\reception'}
$story=@{}
$images=@{}
foreach($name in 'opening','duel','arrival','finale'){
    $take=Get-Content -LiteralPath "$Directory\$name.json" -Raw -Encoding UTF8|ConvertFrom-Json
    if($take.duration -le 0 -or $take.duration -gt 120){throw "$name 放映时长不合法"}
    $story[$name]=$take
    $intervals=@()
    foreach($layer in $take.layers){
        $id=$layer.art
        if($id -eq '@hero'){
            $id='investigator'
        }elseif($id -match '^#[0-9a-fA-F]{6}$'){
            $id=$null
        }elseif($id -notmatch '^[a-zA-Z0-9_-][a-zA-Z0-9_#-]*$'){
            throw "$name 未支持的画面 $id"
        }
        if($id -and !$images.ContainsKey($id)){
            $file=Get-Item -LiteralPath "$Directory\$id.png"
            if($file.Length -le 32){throw "$name 空图片 $id"}
            $images[$id]=$true
        }
        if($layer.keys.Count -lt 2){throw "$name 图层 $id 缺少关键帧"}
        $prev=-1
        foreach($row in $layer.keys){
            if($row.Count -ne 7 -or $row[0] -lt 0 -or $row[0] -le $prev -or $row[0] -gt $take.duration -or
               $row[3] -le 0 -or $row[4] -le 0 -or $row[6] -lt 0 -or $row[6] -gt 1){throw "$name $id 关键帧异常 $row"}
            $prev=$row[0]
        }
        if($layer.art -in 'chamber','hall','openhall','haze','#040204','#08060a'){
            $intervals += [pscustomobject]@{Start=$layer.keys[0][0];End=$prev}
        }
    }
    $covered=0
    foreach($span in ($intervals|Sort-Object Start)){
        if($span.Start -gt $covered){throw "$name 背景在 $covered 到 $($span.Start) 秒断开"}
        $covered=[math]::Max([double]$covered,[double]$span.End)
    }
    if($covered -lt $take.duration){throw "$name 背景提前结束"}
    foreach($cue in $take.cues){
        if($cue.at -lt 0 -or $cue.at -ge $take.duration -or $cue.gain -lt 0 -or $cue.gain -gt 1 -or $cue.offset -lt 0 -or
           $cue.path -notmatch '^(sound/|battle-scene/reception/)[^:]+\.ogg$' -or $cue.path.Contains('..')){throw "$name 音效异常 $cue"}
        $path=if($cue.path.StartsWith('battle-scene/')){Join-Path $Directory (Split-Path $cue.path -Leaf)}else{Join-Path $resources $cue.path}
        if(!(Test-Path -LiteralPath $path -PathType Leaf)){throw "$name 缺少 $path"}
    }
    foreach($line in $take.lines){
        if($line.at -ge $line.until -or $line.until -gt $take.duration -or !$line.zh -or !$line.en){throw "$name 字幕异常 $line"}
    }
    Write-Host "$name 共 $($take.duration) 秒，$($take.layers.Count) 层，$($take.cues.Count) 个音频事件"
}
function Assert-ReceptionOrder([string]$name,[string[]]$ids){
    $last=-1
    foreach($id in $ids){
        $found=$story[$name].layers|Where-Object {$_.art -ceq $id -and $_.keys[0][0] -gt $last}|Sort-Object {$_.keys[0][0]}|Select-Object -First 1
        if(!$found){throw "$name 在 $last 秒后找不到 $id"}
        $last=$found.keys[0][0]
    }
}
Assert-ReceptionOrder 'arrival' @('vi','vs','vk','pane0','turn-skill3_9','turn-skill3_5_#190','turn-skill3_12_#632','turn-skill3_4')
Assert-ReceptionOrder 'finale' @('l-wound','lucio-set','@hero','lucio-cut','fracture0','gd','apple','heart','gregor-extended','bough','lucio-fallen','guard','reception-victory')
$cut=$story.finale
$split=$cut.layers|Where-Object art -eq 'fracture0'|Select-Object -First 1
$hero=$cut.layers|Where-Object art -eq '@hero'|Select-Object -First 1
$sfx=$cut.cues|Where-Object path -like '*/shatter.ogg'|Select-Object -First 1
if($hero.keys[-1][0] -le $split.keys[0][0] -or !$sfx -or [math]::Abs($sfx.at-$split.keys[0][0]) -gt .034){throw '主控碎裂音画偏差超过一帧或主控已退场'}
# 碰撞走 PlayOneShot。带 offset 的声音会占用对白声道，导致下一句被打断。
function Assert-ReceptionImpact($take,[string]$file,[double]$at){
    $matchesAt=@($take.cues | Where-Object {
        $_.path.EndsWith("/$file.ogg") -and [math]::Abs($_.at-$at) -le .034
    })
    if($matchesAt.Count -ne 1 -or $matchesAt[0].offset -ne 0 -or $matchesAt[0].gain -le 0){
        throw "$file 在 $at 秒应有且仅有一次单独播放的碰撞音"
    }
}
Assert-ReceptionImpact $story.opening 'rush-kick' 4.943
Assert-ReceptionImpact $story.arrival 'rush-kick' 4.259
Assert-ReceptionImpact $story.arrival 'Thumbfather_sq4_2' 5.11
Assert-ReceptionImpact $cut 'cut-glass' $split.keys[0][0]
Assert-ReceptionImpact $cut 'Thumbseq_2' 7.975
Assert-ReceptionImpact $cut 'Thumbseq_4-2' 38.717
Assert-ReceptionImpact $cut 'Thumbseq_4-3' 40.144
Assert-ReceptionImpact $cut 'steel-bind' 70.888
if($cut.cues | Where-Object { $_.path -match '/(Thumbseq_7|blade-trace|blade-lock|collar-clash)\.ogg$' }){
    throw '架刀已使用完整的刀剑相抵音轨，检查有无重复播放旧摩擦声'
}
Assert-ReceptionImpact $cut 'Thumbseq_6-2' 80.94
if(!$cut.score -or $cut.score.climax -ne 116.2 -or $cut.score.mix.gain[-1][1] -ne 0){throw '片尾曲落点变动'}
if(!(Test-Path -LiteralPath "$resources\battle-scene\Battle_Cp9_Boss_1_2.ogg")){throw '缺少片尾曲'}
Write-Host "通过，共 $($images.Count) 种外置图像，主控碎镜时差 $([math]::Round(1000*($sfx.at-$split.keys[0][0]))) 毫秒。"

