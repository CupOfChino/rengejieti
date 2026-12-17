$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$texture=Join-Path $root 'Project_Depersonal/Assets/Resources/Texture'
$source=Join-Path $root 'assets/source/spell-showpiece-atlas.png'
$profiles=Import-PowerShellDataFile (Join-Path $PSScriptRoot 'partner_spell_choreography.psd1')
$width=240
$height=204
$frameCount=14
Add-Type -AssemblyName System.Drawing

function Read-Overlay($Page,[int]$Cell){
    $row=[int][Math]::Floor($Cell/4)
    $column=$Cell%4
    $left=[int][Math]::Floor($Page.Width*$column/4)
    $right=[int][Math]::Floor($Page.Width*($column+1)/4)
    $top=[int][Math]::Floor($Page.Height*$row/2)
    $bottom=[int][Math]::Floor($Page.Height*($row+1)/2)
    $loX=$right;$hiX=-1;$loY=$bottom;$hiY=-1
    for($y=$top;$y -lt $bottom;$y+=2){
        for($x=$left;$x -lt $right;$x+=2){
            if($Page.GetPixel($x,$y).A -lt 60){continue}
            $loX=[Math]::Min($x,$loX);$hiX=[Math]::Max($x,$hiX)
            $loY=[Math]::Min($y,$loY);$hiY=[Math]::Max($y,$hiY)
        }
    }
    if($hiX -lt $loX -or $hiY -lt $loY){throw "法术素材的第 $Cell 格为空"}
    $bounds=[Drawing.Rectangle]::FromLTRB([Math]::Max($left,$loX-2),[Math]::Max($top,$loY-2),
        [Math]::Min($right,$hiX+3),[Math]::Min($bottom,$hiY+3))
    $Page.Clone($bounds,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
}

function Draw-Overlay($Draw,$Art,[double]$X,[double]$Y,[double]$Size,[double]$Squash,
    [double]$Alpha,[double]$Angle=0,[double]$FloorReveal=1){
    if($Alpha -le 0 -or $Size -lt 2){return}
    $Size=[Math]::Min($Size,182.0*$Art.Width/($Art.Height*$Squash))
    $h=$Size*$Art.Height/$Art.Width*$Squash
    $attr=[Drawing.Imaging.ImageAttributes]::new()
    $matrix=[Drawing.Imaging.ColorMatrix]::new()
    $matrix.Matrix33=[Math]::Min(1.0,$Alpha)
    $state=$Draw.Save()
    try{
        $attr.SetColorMatrix($matrix)
        $Draw.TranslateTransform($X,$Y)
        $Draw.RotateTransform($Angle)
        $target=[Drawing.Rectangle]::new([int](-$Size/2),[int](-$h/2),[int]$Size,[Math]::Max(1,[int]$h))
        if($FloorReveal -lt 1){
            $reveal=[Math]::Max(1,[int]($h*$FloorReveal))
            $Draw.SetClip([Drawing.Rectangle]::new($target.X,$target.Bottom-$reveal,$target.Width,$reveal))
        }
        $Draw.DrawImage($Art,$target,0,0,$Art.Width,$Art.Height,[Drawing.GraphicsUnit]::Pixel,$attr)
    }finally{$Draw.Restore($state);$attr.Dispose()}
}

function Draw-Signature($Draw,$Art,$Profile,[double]$T){
    $ramp=[Math]::Min(1.0,$T*6)
    $ease=1-[Math]::Pow(1-$T,3)
    $fall=1-[Math]::Pow($T,2.2)
    $shade=$ramp*$fall
    $span=$Profile.Width
    switch($Profile.Motion){
        'Burst' {
            Draw-Overlay $Draw $Art 117 96 ($span*(.34+.66*$ease)) .92 ($shade*.98) (8-18*$T)
        }
        'Fracture' {
            Draw-Overlay $Draw $Art 120 (104-7*$T) ($span*(.68+.32*$ease)) 1 ($shade*.93) (12*$T)
        }
        'Column' {
            $bloom=if($Profile.Cell -eq 1){1.08}else{.93}
            Draw-Overlay $Draw $Art 120 (103-24*$T) ($span*(.71+.29*$ease)) $bloom ($shade*.86) 0 ([Math]::Min(1.0,.17+$ease))
        }
        'Sweep' {
            Draw-Overlay $Draw $Art (84+52*$ease) (106-11*$T) ($span*(.72+.28*$ease)) .55 ($shade*.72) (-8+6*$T)
        }
        'Beam' {
            $pinch=.48+.70*[Math]::Sin([Math]::PI*$T)
            Draw-Overlay $Draw $Art 120 (101+3*$T) ($span*(.23+.77*$ease)) $pinch ($shade*.99)
        }
        'Rise' {
            Draw-Overlay $Draw $Art 120 104 ($span*(.82+.18*$ease)) .86 ($shade*.91) 0 ([Math]::Min(1.0,.03+$ease))
        }
        'Float' {
            Draw-Overlay $Draw $Art (115+6*[Math]::Sin($T*[Math]::PI)) (100-33*$T) ($span*(.60+.40*$ease)) .84 ($shade*.75) (5-9*$T)
        }
    }
}

function Draw-Trail($Draw,$Profile,[double]$T){
    $rgb=[Drawing.ColorTranslator]::FromHtml('#'+$Profile.Color)
    $upward=$Profile.Motion -in 'Column','Rise','Float'
    $horizontal=$Profile.Motion -in 'Beam','Sweep'
    $bright=if($Profile.Motion -in 'Burst','Beam'){250}else{191}
    for($i=0;$i -lt $Profile.Count;$i++){
        $age=($T-($i%5)*.033)/.86
        if($age -le 0 -or $age -ge 1){continue}
        $fade=[Math]::Min(1.0,$age*14)*[Math]::Pow(1-$age,1.6)
        $angle=$i*2.399963
        $spread=$Profile.Scatter*(.24+.76*$age)*(.54+($i%7)*.073)
        $x=120+[Math]::Cos($angle)*$spread
        $y=102+[Math]::Sin($angle)*$spread*.62
        if($horizontal){
            $x=120+[Math]::Cos($angle)*$spread*1.07
            $y=104+[Math]::Sin($angle)*$spread*.24
        }
        if($upward){$y-=40*$age}
        $color=[Drawing.Color]::FromArgb([int]($bright*$fade),$rgb.R,$rgb.G,$rgb.B)
        $brush=[Drawing.SolidBrush]::new($color)
        try{
            $size=if($i%4 -eq 0 -and $age -lt .55){3}else{2}
            $dx=[int]$x;$dy=[int]$y
            if($horizontal -or $Profile.Motion -eq 'Burst'){$Draw.FillRectangle($brush,$dx-2,$dy,$size+3,1)}
            else{$Draw.FillRectangle($brush,$dx,$dy,$size,$size)}
            if($i%5 -eq 0 -and $age -lt .67){
                $Draw.FillRectangle($brush,$dx+1,$dy-2,1,6)
                $Draw.FillRectangle($brush,$dx-1,$dy+1,5,1)
            }
        }finally{$brush.Dispose()}
    }
}

function Export-Layer([string]$Key,$Profile,$Art,[bool]$Trail){
    $dir=Join-Path $texture "Effect/$Key/idle"
    [void][IO.Directory]::CreateDirectory($dir)
    for($i=0;$i -lt $frameCount;$i++){
        $frame=[Drawing.Bitmap]::new($width,$height,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $draw=[Drawing.Graphics]::FromImage($frame)
        try{
            $draw.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
            $draw.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::Half
            $t=$i/($frameCount-1)
            if($Trail){Draw-Trail $draw $Profile $t}
            else{Draw-Signature $draw $Art $Profile $t}
            $frame.Save((Join-Path $dir "$($Key)_$i.png"),[Drawing.Imaging.ImageFormat]::Png)
        }finally{$draw.Dispose();$frame.Dispose()}
    }
}

$atlas=[Drawing.Bitmap]::new($source)
try{
    foreach($name in ($profiles.Keys|Sort-Object)){
        $profile=$profiles[$name]
        $sprite=Read-Overlay $atlas $profile.Cell
        try{
            Export-Layer ($name+'_signature') $profile $sprite $false
            Export-Layer ($name+'_trail') $profile $null $true
        }finally{$sprite.Dispose()}
    }
}finally{$atlas.Dispose()}
Write-Output '已输出八套独立高光和粒子收尾'
