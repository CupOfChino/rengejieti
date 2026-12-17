param([switch]$ClothOnly)
$ErrorActionPreference='Stop'
$tools=$PSScriptRoot
if(!$ClothOnly){& (Join-Path $tools 'prepare_partner_expansion_art.ps1') -CocoOnly}
. (Join-Path $tools 'prepare_partner_idle_art.ps1') -HelpersOnly

function Draw-PrayerWave($Frame,[int]$X,[int]$Y,[double]$Phase){
    $draw=[Drawing.Graphics]::FromImage($Frame)
    try{
        for($i=0;$i -lt 3;$i++){
            $t=($Phase+$i/3)%1
            $alpha=[int](123*[Math]::Pow([Math]::Sin([Math]::PI*$t),.85))
            $brush=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb($alpha,244,205,119))
            $pen=[Drawing.Pen]::new($brush,1.0)
            try{
                $radius=10-6*$t
                $yLine=75-(74-$Y)*$t
                $draw.DrawArc($pen,[single]($X-$radius),[single]($yLine-2),[single](2*$radius),4.0,
                    [single](30+$t*280),224.0)
            }finally{$pen.Dispose();$brush.Dispose()}
        }

        for($i=0;$i -lt 5;$i++){
            $t=($Phase+$i*.193)%1
            $alpha=[int](160*[Math]::Sin([Math]::PI*$t))
            $brush=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb($alpha,255,228,161))
            try{
                $xDot=[int]($X+[Math]::Sin($t*7+$i*2.4)*(9-5*$t))
                $yDot=[int](76-(74-$Y)*$t)
                $draw.FillRectangle($brush,$xDot,$yDot,1,1)
            }finally{$brush.Dispose()}
        }

        $pulse=.5-.5*[Math]::Cos(2*[Math]::PI*$Phase)
        $warm=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb([int](52+93*$pulse),255,211,114))
        $core=[Drawing.SolidBrush]::new([Drawing.Color]::FromArgb([int](52+141*$pulse),255,249,206))
        try{
            $reach=[int][Math]::Round(2+2*$pulse)
            $draw.FillRectangle($warm,($X-$reach),$Y,($reach*2+1),1)
            $draw.FillRectangle($warm,$X,($Y-$reach),1,($reach*2+1))
            $draw.FillRectangle($core,($X-1),($Y-1),3,3)
        }finally{$warm.Dispose();$core.Dispose()}
    }finally{$draw.Dispose()}
}

$art=Read-Art 'coco-planted-prayer'
$pose=New-ArtCanvas 64 80
try{
    $cell=[Drawing.Rectangle]::new(0,0,$art.Width,$art.Height)
    $bounds=Get-AlphaBounds $art $cell 205
    $w=[int][Math]::Round($bounds.Width*55/$bounds.Height)
    Draw-AtlasCell $art $bounds $pose ([Drawing.Rectangle]::new((64-$w)/2,25,$w,55))
    Set-PixelAlpha $pose 195

    # 杖尖的蓝宝石在帽子右侧。按实际像素找中心，祈祷图重新导出时波纹也跟着更新。
    $gem=@(for($y=25;$y -lt 38;$y++){
        for($x=38;$x -lt 55;$x++){
            $pixel=$pose.GetPixel($x,$y)
            if($pixel.A -eq 255 -and $pixel.B-$pixel.R -gt 38 -and $pixel.B-$pixel.G -gt 30){
                [pscustomobject]@{X=$x;Y=$y}
            }
        }
    })
    if($gem.Count -lt 3){throw '祈祷图未找到法杖的蓝宝石挂点'}
    $staffX=[int](($gem.X|Measure-Object -Average).Average)
    $staffY=[int](($gem.Y|Measure-Object -Average).Average)

    for($i=0;$i -lt 8;$i++){
        $phase=$i*2*[Math]::PI/8
        $breath=(1-[Math]::Cos($phase))*.53
        $sway=2.15*[Math]::Sin($phase)
        $flare=.115*[Math]::Sin($phase/2)
        $frame=New-IdlePose $pose $cocoPrayerLayout $breath $sway $flare
        try{Save-Art $frame "Charator/table_coco/prayer/table_coco_prayer_$i.png"}finally{$frame.Dispose()}
    }
    if($ClothOnly){return}
    for($i=0;$i -lt 24;$i++){
        $frame=New-ArtCanvas 64 80
        try{
            Draw-PrayerWave $frame $staffX $staffY ($i/24)
            Save-Art $frame "Effect/table_coco_prayer_wave/idle/table_coco_prayer_wave_$i.png"
        }finally{$frame.Dispose()}
    }
    Write-Output "祈祷波动挂在杖尖像素 ($staffX,$staffY)"
}finally{$pose.Dispose();$art.Dispose()}

Write-CocoStandingIdle
Write-Output '已输出长杖动作、祈祷裙摆与聚魔波纹'
