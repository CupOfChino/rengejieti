param([switch]$FloristOnly,[switch]$ModelsOnly,[switch]$HelpersOnly)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'prepare_partner_expansion_art.ps1') -HelpersOnly

function Read-Cells($Image,[int]$Columns,[int]$Rows,[int]$Threshold){
    $divisions=@(0..$Rows | ForEach-Object {$_/$Rows})
    for($i=0;$i -lt $Rows*$Columns;$i++){
        $cell=Select-AtlasCell $Image ($i%$Columns) ([math]::Floor($i/$Columns)) $Columns $divisions
        Get-AlphaBounds $Image $cell $Threshold
    }
}

function Export-Fitted($Image,$Bounds,[string]$Path,[int]$Size){
    $output=New-ArtCanvas $Size $Size
    $scale=($Size-8)/[Math]::Max($Bounds.Width,$Bounds.Height)
    $w=[int]($Bounds.Width*$scale)
    $h=[int]($Bounds.Height*$scale)
    try{
        Draw-AtlasCell $Image $Bounds $output ([Drawing.Rectangle]::new(($Size-$w)/2,($Size-$h)/2,$w,$h))
        Set-PixelAlpha $output 178
        Save-Art $output $Path
    }finally{$output.Dispose()}
}

function Export-DetectiveModel([string]$Key,[string]$Atlas,[int]$Height,[int]$Width,[switch]$RigidIdleHead){
    $image=Read-Art $Atlas
    try{
        $bounds=@(Read-Cells $image 3 3 210)
        $idle=$bounds[1]
        $scaleY=$Height/$idle.Height
        $scaleX=$Width/$idle.Width
        $poses=[ordered]@{guard=1;walk_a=2;walk_b=1;walk_c=3;walk_d=1;windup=1;strike=4;aim=5;cast=6;hurt=7;dodge=4;fallen=8}
        foreach($entry in $poses.GetEnumerator()){
            $part=$bounds[$entry.Value]
            $fit=[Math]::Min(1,58/($part.Width*$scaleX))
            $w=[int]($part.Width*$scaleX*$fit)
            $h=[int]($part.Height*$scaleY*$fit)
            $out=New-ArtCanvas 64 80
            try{
                $x=[int]((64-$w)/2)
                Draw-AtlasCell $image $part $out ([Drawing.Rectangle]::new($x,(80-$h),$w,$h))
                Set-PixelAlpha $out 205
                Save-Art $out "Charator/$Key/poses/${Key}_pose_$($entry.Key).png"
            }finally{$out.Dispose()}
        }
        $w=$Width
        $x=[int]((64-$w)/2)
        $bottom=[int]($Height*.28)
        $bottomSource=[int]($idle.Height*.28)
        for($i=0;$i -lt 4;$i++){
            $offset=@(0,1,2,1)[$i]
            $frame=New-ArtCanvas 64 80
            try{
                $legs=[Drawing.Rectangle]::new($idle.X,($idle.Bottom-$bottomSource),$idle.Width,$bottomSource)
                $body=[Drawing.Rectangle]::new($idle.X,$idle.Y,$idle.Width,($idle.Height-$bottomSource))
                if(!$RigidIdleHead){
                    Draw-AtlasCell $image $body $frame ([Drawing.Rectangle]::new($x,(80-$Height+$offset),$w,($Height-$bottom-$offset)))
                    Draw-AtlasCell $image $legs $frame ([Drawing.Rectangle]::new($x,(80-$bottom),$w,$bottom))
                }else{
                    # 头和肩同步升降，细小的呼吸位移在腰间过渡。
                    Draw-AtlasCell $image $idle $frame ([Drawing.Rectangle]::new($x,(80-$Height),$w,$Height))
                    for($y=79;$y -ge 0;$y--){
                        $shift=[int][Math]::Round($offset*[Math]::Clamp((61-$y)/14,0,1))
                        if(!$shift){continue}
                        for($column=$x;$column -lt $x+$w;$column++){
                            $pixel=if($y -ge $shift){$frame.GetPixel($column,$y-$shift)}else{[Drawing.Color]::Transparent}
                            $frame.SetPixel($column,$y,$pixel)
                        }
                    }
                }
                Set-PixelAlpha $frame 205
                Save-Art $frame "Charator/$Key/idle/${Key}_idle_$i.png"
            }finally{$frame.Dispose()}
        }
    }finally{$image.Dispose()}
}

function Draw-EffectPart($Image,$Source,$Frame,[double]$X,[double]$Y,[double]$Width,[double]$Squash,[double]$Opacity){
    if($Opacity -lt .02){return}
    $h=[Math]::Max(1,[int]($Width*$Squash*$Source.Height/$Source.Width))
    $target=[Drawing.Rectangle]::new([int]($X-$Width/2),[int]($Y-$h/2),[int]$Width,$h)
    Draw-AtlasCell $Image $Source $Frame $target $Opacity
}

function Draw-RollingDebris($Out,[double]$T,[string]$Color,[int]$Amount,[int]$Spread,[int]$BaseY){
    if($T -le 0 -or $T -ge 1){return}
    $draw=[Drawing.Graphics]::FromImage($Out)
    $rgb=[Drawing.ColorTranslator]::FromHtml('#'+$Color)
    try{
        for($p=0;$p -lt $Amount;$p++){
            $age=$T-($p%4)*.09
            if($age -le 0){continue}
            $phase=$p*2.399963
            $alpha=[int](250*[Math]::Min(1,8*$age)*[Math]::Pow(1-$T,1.22))
            $brush=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb($alpha,$rgb.R,$rgb.G,$rgb.B))
            try{
                $x=[int](128+[Math]::Cos($phase)*(9+$Spread*$age)*(.64+($p%3)*.18))
                $y=[int]($BaseY+[Math]::Sin($phase)*44*$age-36*[Math]::Sin($age*[Math]::PI))
                $size=2+$p%4
                $draw.FillRectangle($brush,$x,$y,$size,2)
                $draw.FillRectangle($brush,($x+1),($y-1),[Math]::Max(1,$size-2),1)
            }finally{$brush.Dispose()}
        }
    }finally{$draw.Dispose()}
}

function Write-DetectiveTrack($Image,$Cells,[string]$Key,[string]$Motion,[int]$Frames){
    for($i=0;$i -lt $Frames;$i++){
        $t=$i/($Frames-1)
        $a=[Math]::Min(1,7*$t)*(1-[Math]::Pow($t,2.2))
        $ease=1-[Math]::Pow(1-$t,3)
        $frame=New-ArtCanvas 256 160
        try{
            switch($Motion){
                'Windup' {Draw-EffectPart $Image $Cells[0] $frame 128 79 (32+36*$ease) 1 $a}
                'Throw' {Draw-EffectPart $Image $Cells[7] $frame (110+71*$t) (90-45*[Math]::Sin($t*[Math]::PI)) 23 1 $a}
                'Ready' {Draw-EffectPart $Image $Cells[8] $frame 144 90 (18+27*$t) 1 ($a*.85)}
                'Dart' {
                    Draw-EffectPart $Image $Cells[1] $frame (56+115*$ease) 81 (44+117*$ease) .70 $a
                    Draw-EffectPart $Image $Cells[1] $frame (30+110*$ease) 88 (24+89*$ease) .49 ($a*.36)
                }
                'Impact' {
                    Draw-EffectPart $Image $Cells[0] $frame 128 81 (29+90*$ease) .91 $a
                    Draw-RollingDebris $frame $t 'C4F1FF' 13 86 86
                }
                'Smoke' {
                    Draw-EffectPart $Image $Cells[2] $frame 128 (101-33*$t) (46+192*$ease) .86 ($a*.84)
                    Draw-EffectPart $Image $Cells[2] $frame (137+17*$t) (119-20*$t) (39+168*$ease) .63 ($a*.51)
                }
                'Petals' {
                    Draw-EffectPart $Image $Cells[3] $frame 128 (103-33*$t) (32+184*$ease) .73 ($a*.86)
                    Draw-RollingDebris $frame $t 'F9B9D4' 18 109 114
                }
                'Spray' {
                    Draw-EffectPart $Image $Cells[3] $frame (68+94*$ease) 76 (46+109*$ease) .65 $a
                    Draw-RollingDebris $frame $t 'F7BA62' 19 97 84
                }
                'SprayFall' {
                    Draw-EffectPart $Image $Cells[2] $frame 128 (74+16*$t) (42+94*$ease) .76 ($a*.58)
                    Draw-RollingDebris $frame $t 'A7E8A1' 12 71 77
                }
                'Eye' {
                    Draw-EffectPart $Image $Cells[0] $frame 128 78 (62+82*$ease) 1 $a
                    Draw-EffectPart $Image $Cells[1] $frame (67+89*$ease) 81 (48+64*$ease) .59 ($a*.72)
                }
                'Overheat' {
                    Draw-EffectPart $Image $Cells[11] $frame 128 76 (39+107*$ease) 1 $a
                    Draw-RollingDebris $frame $t 'F54966' 17 101 82
                }
            }
            Save-Art $frame "Effect/$Key/idle/${Key}_$i.png"
        }finally{$frame.Dispose()}
    }
}

function Export-ActionCards([string]$Atlas,[int]$Columns,[string[]]$Keys,[int]$Rows=1){
    $art=Read-Art $Atlas
    try{
        $bounds=@(Read-Cells $art $Columns $Rows 220)
        for($i=0;$i -lt $Keys.Count;$i++){
            $card=New-ArtCanvas 102 113
            try{
                $cell=$bounds[$i]
                $width=[int]([Math]::Min($cell.Width,$cell.Height*(102.0/113)))
                $crop=[Drawing.Rectangle]::new(($cell.X+($cell.Width-$width)/2),$cell.Y,$width,$cell.Height)
                Draw-AtlasCell $art $crop $card ([Drawing.Rectangle]::new(0,0,102,113))
                Save-Art $card "MagicCard/$($Keys[$i])_card.png"
            }finally{$card.Dispose()}
        }
    }finally{$art.Dispose()}
}

function Export-FloristArt {
    $portrait=Read-Art 'koishi-florist-model-v2'
    try{
        $cell=Select-AtlasCell $portrait 0 0 3 @(0,(1/3),(2/3),1)
        Export-Fitted $portrait (Get-AlphaBounds $portrait $cell 210) 'HeadIcon/table_koishi_head.png' 128
    }finally{$portrait.Dispose()}
    $hat=Read-Art 'koishi-florist-beret-v2'
    try{
        $fullImage=[Drawing.Rectangle]::new(0,0,$hat.Width,$hat.Height)
        Export-Fitted $hat (Get-AlphaBounds $hat $fullImage 190) 'Item/table_koishi_hat.png' 64
    }finally{$hat.Dispose()}
    Export-ActionCards 'koishi-florist-action-cards-v2' 2 @('table_koishi_smoke','table_koishi_spray')
}

if($HelpersOnly){return}
Export-DetectiveModel 'table_koishi' 'koishi-proportion-atlas' 55 26
if($FloristOnly){
    Export-FloristArt
    Write-Output '已更新恋恋的模型、头像、帽子和两张行动卡绘'
    return
}

Export-DetectiveModel 'table_emma' 'emma-proportion-atlas' 56 25
if($ModelsOnly){
    Write-Output '已更新艾玛和恋恋的站姿及动作比例'
    return
}
$portraits=Read-Art 'emma-koishi-youthful-portraits'
try{
    $bounds=@(Read-Cells $portraits 2 1 179)
    Export-Fitted $portraits $bounds[0] 'HeadIcon/table_emma_head.png' 128
}finally{$portraits.Dispose()}

$atlas=Read-Art 'emma-koishi-effect-atlas'
try{
    $cells=@(Read-Cells $atlas 4 3 115)
    $icons=[ordered]@{4='emma_watch';5='emma_monocle';6='emma_pipe';7='koishi_smoke';8='koishi_spray';10='koishi_sachet'}
    foreach($icon in $icons.GetEnumerator()){
        Export-Fitted $atlas $cells[$icon.Key] ('Item/table_'+$icon.Value+'.png') 64
    }
    Export-Fitted $atlas $cells[0] 'Item/table_emma_eye.png' 64
    $tracks=[ordered]@{
        table_emma_dart_charge='Windup';table_emma_dart='Dart';table_emma_dart_accent='Impact'
        table_koishi_smoke_charge='Throw';table_koishi_smoke='Smoke';table_koishi_smoke_accent='Petals'
        table_koishi_spray_charge='Ready';table_koishi_spray='Spray';table_koishi_spray_accent='SprayFall'
        table_emma_eye='Eye';table_emma_overheat='Overheat'
    }
    foreach($track in $tracks.GetEnumerator()){
        $n=if($track.Key.EndsWith('_charge')){8}else{16}
        Write-DetectiveTrack $atlas $cells $track.Key $track.Value $n
    }
}finally{$atlas.Dispose()}

Export-ActionCards 'emma-koishi-longhair-action-cards' 3 @('table_emma_dart')
Export-FloristArt
Write-Output '已整理艾玛和恋恋的模型、装备、行动卡绘与 11 段特效'
