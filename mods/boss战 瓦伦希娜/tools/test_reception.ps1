#Requires -Version 7.2
# 只读。默认检查游戏读取的外置分镜，也可传入待安装目录。
param([string]$Directory)
$ErrorActionPreference='Stop'
$mod=Split-Path -Parent $PSScriptRoot
$resources=Join-Path $mod 'resource'
if(!$Directory){$Directory=Join-Path $resources 'battle-scene\reception'}
$model=Get-Content -LiteralPath "$mod/Project_Depersonal/Assets/Resources/Config/Game/RoleModel/valenna_test_model.txt" -Raw
if($model.Contains('"valenna_pose_cut_lower"')){throw '角色动作误用了罗佳的收刀帧'}
$story=@{}
$images=@{}
foreach($name in 'opening','duel','arrival','finale'){
    $take=Get-Content -LiteralPath "$Directory\$name.json" -Raw -Encoding UTF8|ConvertFrom-Json
    if($take.duration -le 0 -or $take.duration -gt 120){throw "$name 放映时长不合法"}
    $story[$name]=$take
    $intervals=@()
    foreach($layer in $take.layers){
        $id=$layer.art
        if($name -eq 'duel'){
            $id=$id -creplace '^mirror-',''
            if($id -in 'hc','hcm','skill1_7','vap-cut_lower'){throw '玻璃后交手误用了罗佳的动作'}
        }
        if($id -eq '@hero'){
            $id='investigator'
        }elseif($id -match '^#[0-9a-fA-F]{6}$'){
            $id=$null
        }elseif($id -notmatch '^[a-zA-Z0-9_-][a-zA-Z0-9_#-]*$'){
            throw "$name 未支持的画面 $id"
        }
        if($id -and !$images.ContainsKey($id)){
            $path=if($id -cmatch '^vg(p|f)-([a-z0-9-]+)$'){
                $folder=if($Matches[1] -eq 'p'){'poses'}else{'fx'}
                "$resources/vfx/vergilius/$folder/$($Matches[2]).png"
            }elseif($id -cmatch '^vap-([a-z0-9_]+)$'){
                "$mod/Project_Depersonal/Assets/Resources/Texture/Charator/valenna_test_model/valenna_pose_$($Matches[1]).png"
            }elseif($id -cmatch '^vat-([0-9]{2})$'){
                "$mod/Project_Depersonal/Assets/Resources/Texture/Effect/valenna_twin_thrust/idle/valenna_twin_thrust_frame_$($Matches[1]).png"
            }else{"$Directory\$id.png"}
            $file=Get-Item -LiteralPath $path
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
# 比较实际鞋底所在的水平线。换姿和切镜的端点按左闭右开处理。
foreach($name in 'opening','duel'){
    $take=$story[$name]
    # 低透明度的拖影不算第二个角色。
    $cast=@($take.layers|Where-Object {$_.keys[0][6] -ge .48 -and $_.art -cmatch '^(mirror-)?(vgp-.+|vap-.+|vk|hg|ht|hu|hr|hs|turn-skill3_4)$'})
    $points=@($cast|ForEach-Object {$_.keys[0][0];$_.keys[-1][0]}|Sort-Object -Unique)
    foreach($time in $points){
        if($name -eq 'opening' -and !(($time -ge 1.28 -and $time -lt 3.96) -or ($time -ge 4.834 -and $time -lt 5.07))){ continue }
        if($time -ge $take.duration){continue}
        $visible=@($cast|Where-Object {$_.keys[0][0] -le $time -and $_.keys[-1][0] -gt $time})
        if($visible.Count -ne 2 -or @($visible|Where-Object art -Match '^(mirror-)?(vgp-|vk)').Count -ne 1){throw "$name $time 秒缺帧或角色重叠"}
        if($name -eq 'opening'){
            $feet=@($visible|ForEach-Object {foreach($k in $_.keys){$k[2]+$k[4]*.5}})
            $bounds=$feet|Measure-Object -Minimum -Maximum
            if($bounds.Maximum-$bounds.Minimum -gt 1){throw "开场 $time 秒双人脚底不在同一平面"}
        }
    }
}
Assert-ReceptionOrder 'opening' @('vgp-run','vgp-set','vgp-high','vgp-edge','vgp-break','vgp-brace','vk')
Assert-ReceptionOrder 'duel' @('mirror-vgp-edge','arc0','mirror-vap-aim','mirror-vap-aim_double','mirror-vgp-lunge','mirror-arc0','vgp-boot','vgp-rush','vgp-point','vgp-pull','vgp-edge','vgp-break','vgp-lunge','vgp-thrust','vap-aim_double','mirror-arc0','vgp-dive','mirror-vgp-run')
$lock=$story.duel.layers|Where-Object art -eq 'vgp-point'|Select-Object -First 1
$guard=$story.duel.layers|Where-Object {$_.art -eq 'hg' -and $_.keys[0][0] -eq $lock.keys[0][0]}|Select-Object -First 1
if(!$guard -or $lock.keys[-1][0]-$lock.keys[0][0] -lt .5 -or $lock.keys.Count -ne $guard.keys.Count){throw '中场拼刀应持续半秒以上'}
foreach($i in 0..($lock.keys.Count-1)){
    $blade=$lock.keys[$i]
    $parry=$guard.keys[$i]
    if($blade[0] -ne $parry[0] -or [math]::Abs($blade[1]+.35*$blade[3]-$parry[1]) -gt 5){throw '推刀期间刀尖与格挡错位'}
}
Assert-ReceptionOrder 'arrival' @('vi','vs','vk','pane0','turn-skill3_9','turn-skill3_5_#190','turn-skill3_12_#632','turn-skill3_4')
Assert-ReceptionOrder 'finale' @('l-wound','lucio-set','@hero','lucio-cut','fracture0','gd','apple','heart','gregor-extended','bough','lucio-fallen','guard','reception-victory')
$cut=$story.finale
# 格里高尔用受击整身。换臂镜头仅取一条虫臂，后绘的躯干须遮掉臂根并保留完整腰线。
function Assert-GregorWindow($layer,[int]$width,[int]$height,[string]$regions){
    $s=$layer.sheet
    if(!$s.loop -or $s.fps -le 0 -or $s.width -ne $width -or $s.height -ne $height -or
       $s.frames.Count -ne 1 -or ($s.frames[0] -join ',') -ne $regions){
        throw "格里高尔 $($layer.art) 在 $($layer.keys[0][0]) 秒的取景窗口不匹配"
    }
}
function Get-GregorAnchor($key,$sheet,$u,$v){
    $a=$key[5]*[math]::PI/180
    $dx=($u/$sheet.width-.5)*$key[3]
    $dy=($v/$sheet.height-.5)*$key[4]
    return @(($key[1]+$dx*[math]::Cos($a)-$dy*[math]::Sin($a)),($key[2]+$dx*[math]::Sin($a)+$dy*[math]::Cos($a)))
}
$arms=@($cut.layers | Where-Object art -in 'gregor-extended','bough')
$bodies=@($cut.layers | Where-Object art -eq 'gd')
if(($cut.layers.art -contains 'gregor-braced') -or $arms.Count -ne 6 -or $bodies.Count -ne 8 -or
   $bodies[0].sheet -or $bodies[1].sheet){throw '格里高尔的受击整帧或换臂镜头缺失'}
foreach($arm in $arms){
    $start=$arm.keys[0][0]
    $end=$arm.keys[-1][0]
    $body=$cut.layers[[array]::IndexOf($cut.layers,$arm)+1]
    if($body.art -ne 'gd' -or $body.keys.Count -ne $arm.keys.Count -or [bool]$arm.linear -ne [bool]$body.linear -or
        @($arms+$bodies | Where-Object {$_.keys[0][0] -lt $end -and $_.keys[-1][0] -gt $start}).Count -ne 2){
        throw "格里高尔 $start 秒重复绘制手臂或身体不同步"
    }
    Assert-GregorWindow $body 289 446 '81,0,208,184,81,0,126,184,163,262,126,184'
    if($arm.art -eq 'bough'){
        Assert-GregorWindow $arm 1291 608 '0,0,828,608,0,0'
        $u,$v,$sleeve=810,268,93
    }else{
        Assert-GregorWindow $arm 745 441 '0,0,393,441,0,0'
        $u,$v,$sleeve=388,162,88
    }
    for($n=0;$n -lt $arm.keys.Count;$n++){
        $ak=$arm.keys[$n]
        $bk=$body.keys[$n]
        $p=Get-GregorAnchor $ak $arm.sheet $u $v
        $q=Get-GregorAnchor $bk $body.sheet $sleeve 165
        if($ak[0] -ne $bk[0] -or [math]::Abs($p[0]-$q[0]) -gt 1 -or [math]::Abs($p[1]-$q[1]) -gt 1){
            throw "格里高尔 $($ak[0]) 秒虫臂与袖口脱节"
        }
    }
}
$split=$cut.layers|Where-Object art -eq 'fracture0'|Select-Object -First 1
$hero=$cut.layers|Where-Object art -eq '@hero'|Select-Object -First 1
$sfx=$cut.cues|Where-Object path -like '*/shatter.ogg'|Select-Object -First 1
if($hero.keys[-1][0] -le $split.keys[0][0] -or !$sfx -or [math]::Abs($sfx.at-$split.keys[0][0]) -gt .034){throw '主控碎裂音画偏差超过一帧或主控已退场'}
# 主控在斩击音起点被击飞，裂纹追着身体移动。只核对此刀，不影响前面的举刀和后面的反击。
$impact=($cut.cues|Where-Object path -like '*/cut-glass.ogg'|Select-Object -First 1).at
$launch=$hero.keys[1]
$air=$hero.keys[2]
if(!$impact -or !$hero.linear -or [math]::Abs($launch[0]-$impact) -gt .001 -or
   $split.keys[0][0] -le $impact -or $air[0]-$impact -gt .034 -or
   $launch[1]-$air[1] -lt 20 -or $launch[2]-$air[2] -lt 15 -or $air[6] -ne 1){
    throw '主控应在碎镜前的斩击音起点离地，首帧向左上飞出'
}
if($split.keys[0][1]-$split.keys[-1][1] -lt 100 -or $split.keys[0][2]-$split.keys[-1][2] -lt 60){
    throw '碎镜没有跟随主控飞出'
}
$bands=@($cut.layers|Where-Object {$_.art -like 'thumb-edge*' -and $_.keys[0][0] -ge $hero.keys[0][0] -and $_.keys[0][0] -lt 7.975})
$nextY=0
$lastStart=$lastEnd=0
foreach($band in $bands){
    $window=$band.sheet.frames[0]
    $start=$band.keys[0][0]
    $end=$band.keys[-1][0]
    if($band.art -ne 'thumb-edge0' -or !$band.sheet.loop -or $band.sheet.width -ne 820 -or $band.sheet.height -ne 708 -or
       $window.Count -ne 6 -or $window[1] -ne $nextY -or $window[5] -ne $nextY -or $window[3] -le 0 -or
       $start -le $lastStart -or $end -le $lastEnd -or $band.keys[-1][6] -ne 0 -or
       ($band.keys | Where-Object {$_[5] -ne 0}) -or !($band.keys | Where-Object {$_[6] -ge .95})){
        throw "卢西奥亮刃在第 $nextY 行没有从上到下扫出并消退"
    }
    $nextY+=$window[3]
    $lastStart=$start
    $lastEnd=$end
}
if($nextY -ne 708 -or $bands.Count -lt 2 -or $lastEnd-$bands[0].keys[-1][0] -lt .3){throw '卢西奥亮刃缺段或整片同时消失'}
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

