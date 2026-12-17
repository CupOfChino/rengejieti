param([switch]$PaintedOnly,[string]$Character)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'prepare_partner_expansion_art.ps1') -HelpersOnly
$profiles=Import-PowerShellDataFile (Join-Path $PSScriptRoot 'partner_personality.psd1')

function Clear-ArtRegion($Frame,[Drawing.Rectangle]$Region){
    for($y=$Region.Top;$y -lt $Region.Bottom;$y++){
        for($x=$Region.Left;$x -lt $Region.Right;$x++){
            $Frame.SetPixel($x,$y,[Drawing.Color]::Transparent)
        }
    }
}

function Copy-ArtRegion($Reference,$Frame,[Drawing.Rectangle]$Region,[int]$Dx,[int]$Dy){
    for($y=$Region.Top;$y -lt $Region.Bottom;$y++){
        for($x=$Region.Left;$x -lt $Region.Right;$x++){
            $pixel=$Reference.GetPixel($x,$y)
            if($pixel.A){$Frame.SetPixel($x+$Dx,$y+$Dy,$pixel)}
        }
    }
}

function Lift-PaintedTorso($Frame,[int]$Pixels){
    # 上身与手一起抬起。位移在上腰过渡至零，腰以下保持在同一像素位置。
    for($y=0;$y -lt 62;$y++){
        $offset=[int][Math]::Round($Pixels*[Math]::Min(1,(62-$y)/10))
        if(!$offset){continue}
        for($x=0;$x -lt $Frame.Width;$x++){
            $Frame.SetPixel($x,$y,$Frame.GetPixel($x,$y+$offset))
        }
    }
}

function Export-PaintedHit($Profile,[string]$Key){
    $atlas=Read-Art $Profile.HitAtlas
    $guard=[Drawing.Bitmap]::new((Join-Path $texture "Charator/$Key/poses/${Key}_pose_guard.png"))
    $columns,$rows=$Profile.Grid
    $splits=@(0..$rows|ForEach-Object {$_/$rows})
    try {
        $crop=@{}
        foreach($phase in 'Impact','Recover'){
            $motion=$Profile[$phase]
            $cell=Select-AtlasCell $atlas $motion.Column $motion.Row $columns $splits
            $crop[$phase]=Get-AlphaBounds $atlas $cell 207
        }
        # 同一角色整段动作共用比例，头部和靴子取站姿像素，只按关节点移动。
        $scale=$Profile.ReferenceHeight/$crop.Recover.Height
        foreach($phase in 'Impact','Recover'){
            $motion=$Profile[$phase]
            $bounds=$crop[$phase]
            $height=[int][Math]::Round($bounds.Height*$scale)
            $width=[int][Math]::Round($bounds.Width*$scale)
            $x=[int][Math]::Round((64-$width)/2)+$motion.Shift
            $frame=New-ArtCanvas 64 80
            try {
                Draw-AtlasCell $atlas $bounds $frame ([Drawing.Rectangle]::new($x,80-$height,$width,$height))
                Set-PixelAlpha $frame 203
                if($motion.TorsoLift){Lift-PaintedTorso $frame $motion.TorsoLift}
                Clear-ArtRegion $frame ([Drawing.Rectangle]::FromLTRB(0,0,64,$motion.HeadClear))
                if($motion.HandStart){
                    Clear-ArtRegion $frame ([Drawing.Rectangle]::FromLTRB(0,$motion.HeadClear,$motion.HandStart,$motion.CheekEnd))
                }
                $head=[Drawing.Rectangle]::FromLTRB(0,0,64,$Profile.HeadEnd+1)
                Copy-ArtRegion $guard $frame $head $motion.HeadOffset[0] $motion.HeadOffset[1]
                $top=$Profile.FootTop
                $split=$Profile.FootSplit
                Clear-ArtRegion $frame ([Drawing.Rectangle]::FromLTRB(0,$top,64,80))
                Copy-ArtRegion $guard $frame ([Drawing.Rectangle]::FromLTRB(0,$top,$split,80)) $Profile.FootOffsets[0] 0
                Copy-ArtRegion $guard $frame ([Drawing.Rectangle]::FromLTRB($split,$top,64,80)) $Profile.FootOffsets[1] 0
                Save-Art $frame "Charator/$Key/poses/${Key}_hit_$($phase.ToLowerInvariant()).png"
            }finally{$frame.Dispose()}
        }
    }finally{$atlas.Dispose();$guard.Dispose()}
}

foreach($key in ($profiles.Keys | Sort-Object)){
    if($Character -and $key -ne $Character){continue}
    $profile=$profiles[$key]
    if($profile.HitAtlas){
        Export-PaintedHit $profile $key
        continue
    }
    if($PaintedOnly){continue}
    foreach($phase in 'Impact','Recover'){
        $motion=$profile[$phase]
        $relative="Charator/$key/poses"
        $original=[Drawing.Bitmap]::new((Join-Path $texture "$relative/${key}_pose_$($motion.Pose).png"))
        $frame=New-ArtCanvas $original.Width $original.Height
        try {
            $bounds=Get-AlphaBounds $original ([Drawing.Rectangle]::new(0,0,$original.Width,$original.Height)) 190
            $foot=$original.Height-1
            $height=$foot-[Math]::Max(0,$bounds.Top-2)
            $shortHeight=$height-$motion.Drop
            # 上半身移动幅度大于足底。最近邻取样保留角色原有的调色和像素轮廓。
            for($y=$foot-$shortHeight;$y -le $foot;$y++){
                $aboveFoot=($foot-$y)/$shortHeight
                $sourceY=$foot-[int][Math]::Round($aboveFoot*$height)
                $left=0
                while($left -lt $original.Width -and $original.GetPixel($left,$sourceY).A -eq 0){$left++}
                if($left -eq $original.Width){continue}
                $right=$original.Width-1
                while($original.GetPixel($right,$sourceY).A -eq 0){$right--}
                $desired=$motion.Shift+[int][Math]::Round($aboveFoot*$motion.Lean)
                $offset=[Math]::Clamp($desired,-$left,$frame.Width-1-$right)
                for($x=$left;$x -le $right;$x++){
                    $frame.SetPixel($x+$offset,$y,$original.GetPixel($x,$sourceY))
                }
            }
            Save-Art $frame "$relative/${key}_hit_$($phase.ToLowerInvariant()).png"
        }finally{$original.Dispose();$frame.Dispose()}
    }
}
Write-Output '已生成伙伴的受击和收势帧'
