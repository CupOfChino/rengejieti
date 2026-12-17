param([switch]$EffectsOnly)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$source=Join-Path $root 'assets/source'
$texture=Join-Path $root 'Project_Depersonal/Assets/Resources/Texture'
Add-Type -AssemblyName System.Drawing

function New-Folder([string]$Path){[void][IO.Directory]::CreateDirectory($Path)}
function Read-Source([string]$Name){[Drawing.Bitmap]::new((Join-Path $source $Name))}
function Export-Card([string]$Key){
    $card=Read-Source ($Key+'_card.png')
    $output=[Drawing.Bitmap]::new(102,113,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $draw=[Drawing.Graphics]::FromImage($output)
    try{
        $desired=$output.Width/$output.Height
        $cropW=[int][Math]::Min($card.Width,[Math]::Round($card.Height*$desired))
        $cropH=[int][Math]::Min($card.Height,[Math]::Round($card.Width/$desired))
        $draw.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
        $draw.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::Half
        $draw.DrawImage($card,[Drawing.Rectangle]::new(0,0,$output.Width,$output.Height),
            [int](($card.Width-$cropW)/2),[int](($card.Height-$cropH)/2),$cropW,$cropH,[Drawing.GraphicsUnit]::Pixel)
        foreach($folder in (Join-Path $texture 'MagicCard'),(Join-Path $root '待导入素材/MagicCard')){
            New-Folder $folder
            $output.Save((Join-Path $folder ($Key+'_card.png')),[Drawing.Imaging.ImageFormat]::Png)
        }
    }finally{$draw.Dispose();$output.Dispose();$card.Dispose()}
}
function Read-Fx([Drawing.Bitmap]$Sheet,[int]$Column){
    $start=[int][Math]::Floor($Sheet.Width*$Column/4)
    $end=[int][Math]::Floor($Sheet.Width*($Column+1)/4)
    $x0=$end; $x1=$start; $y0=$Sheet.Height; $y1=-1
    for($y=0;$y -lt $Sheet.Height;$y++){
        for($x=$start;$x -lt $end;$x++){
            if($Sheet.GetPixel($x,$y).A -lt 38){continue}
            $x0=[Math]::Min($x0,$x);$x1=[Math]::Max($x1,$x)
            $y0=[Math]::Min($y0,$y);$y1=[Math]::Max($y1,$y)
        }
    }
    if($y1 -lt $y0){throw "特效图第 $Column 列缺少可见像素"}
    return $Sheet.Clone([Drawing.Rectangle]::FromLTRB($x0,$y0,$x1+1,$y1+1),[Drawing.Imaging.PixelFormat]::Format32bppArgb)
}
function Draw-Fx($Draw,$Image,[double]$X,[double]$Y,[double]$Width,[double]$Angle,[double]$Alpha,[double]$Green=1,[double]$Blue=1){
    if($Width -lt 2 -or $Alpha -le 0){return}
    $height=$Width*$Image.Height/$Image.Width
    $matrix=[Drawing.Imaging.ColorMatrix]::new()
    $matrix.Matrix11=$Green
    $matrix.Matrix22=$Blue
    $matrix.Matrix33=[Math]::Min(1.0,$Alpha)
    $attributes=[Drawing.Imaging.ImageAttributes]::new()
    $state=$Draw.Save()
    try{
        $attributes.SetColorMatrix($matrix)
        $Draw.TranslateTransform($X,$Y)
        $Draw.RotateTransform($Angle)
        $rect=[Drawing.Rectangle]::new([int](-$Width/2),[int](-$height/2),[int]$Width,[int]$height)
        $Draw.DrawImage($Image,$rect,0,0,$Image.Width,$Image.Height,[Drawing.GraphicsUnit]::Pixel,$attributes)
    }finally{$Draw.Restore($state);$attributes.Dispose()}
}
function Draw-Sparks($Draw,[double]$Progress,[bool]$Fire){
    if($Progress -le 0 -or $Progress -ge 1){return}
    $alpha=[int](236*(1-$Progress)*(1-$Progress))
    $rgb=if($Fire){[Drawing.Color]::FromArgb($alpha,255,146,48)}else{[Drawing.Color]::FromArgb($alpha,255,241,182)}
    $brush=[Drawing.SolidBrush]::new($rgb)
    try{
        for($i=0;$i -lt 10;$i++){
            $angle=$i*2.39996
            $spread=(19+($i%4)*6)*(.45+$Progress*1.18)
            $x=[int](86+[Math]::Cos($angle)*$spread)
            $y=[int](79+[Math]::Sin($angle)*$spread*.76 - $(if($Fire){6*$Progress}else{35*$Progress}))
            $size=if($i%3 -eq 0){3}else{2}
            $Draw.FillRectangle($brush,$x,$y,$size,$size)
        }
    }finally{$brush.Dispose()}
}
function Export-Sequence([string]$Name,[bool]$Fire,[bool]$Charge,[bool]$Accent=$false){
    $folder=Join-Path $texture "Effect/$Name/idle"
    New-Folder $folder
    $count=if($Charge){8}else{14}
    for($index=0;$index -lt $count;$index++){
        $t=$index/($count-1)
        $bitmap=[Drawing.Bitmap]::new(172,160,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
        $draw=[Drawing.Graphics]::FromImage($bitmap)
        try{
            $draw.Clear([Drawing.Color]::Transparent)
            $draw.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
            $draw.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::Half
            if($Charge){
                $alpha=[Math]::Sin($t*[Math]::PI)
                if($Fire){
                    Draw-Fx $draw $ring 86 89 (74-40*$t) (10-14*$t) ($alpha*.63) .65 .35
                    Draw-Fx $draw $blast 86 74 (14+23*$t) (38*$t) ($alpha*.9)
                }else{
                    Draw-Fx $draw $ring 86 100 (46+59*$t) 0 ($alpha*.91)
                    Draw-Fx $draw $star 86 (83-19*$t) (15+22*$t) (16*$t) ($alpha*.77)
                }
            }elseif($Accent){
                if($Fire){
                    Draw-Fx $draw $ring 86 89 (50+107*$t) -7 ([Math]::Sin($t*[Math]::PI)*.76) .66 .43
                    Draw-Sparks $draw $t $true
                }else{
                    $opacity=[Math]::Sin($t*[Math]::PI)
                    Draw-Fx $draw $ring 86 (109-58*$t) (24+81*$t) (4-8*$t) ($opacity*.80)
                    Draw-Sparks $draw $t $false
                }
            }elseif($Fire){
                if($index -le 5){
                    $slide=$index/5
                    $alpha=[Math]::Min(1.0,$slide*2.6)
                    Draw-Fx $draw $comet (36+59*$slide) (83-13*$slide) (49+40*$slide) (-13+11*$slide) $alpha
                    Draw-Fx $draw $comet (25+58*$slide) (91-13*$slide) (35+39*$slide) -11 ($alpha*.26)
                }
                if($index -ge 4){
                    $p=($index-4)/9
                    $flash=[Math]::Min(1.0,($p+.13)*6)*(1-$p)
                    Draw-Fx $draw $blast 86 76 (57+73*$p) (18*$p) ($flash*.98)
                }
            }else{
                $ramp=[Math]::Min(1.0,$t*4)
                $sustain=$ramp*(1-[Math]::Pow($t,3))
                Draw-Fx $draw $ring 86 111 (30+126*$t) 0 $sustain
                if($index -gt 2){
                    $p=($index-2)/11
                    Draw-Fx $draw $star 86 (93-34*$p) (32+88*$p) (27*$p) ([Math]::Sin($p*[Math]::PI))
                }
            }
            $bitmap.Save((Join-Path $folder "${Name}_$index.png"),[Drawing.Imaging.ImageFormat]::Png)
        }finally{$draw.Dispose();$bitmap.Dispose()}
    }
}
if(!$EffectsOnly){
    Export-Card 'table_fireball'
    Export-Card 'table_dispel'
}
$sheet=Read-Source 'spell-vfx.png'
try{
    $comet=Read-Fx $sheet 0;$blast=Read-Fx $sheet 1;$ring=Read-Fx $sheet 2;$star=Read-Fx $sheet 3
    try{
        Export-Sequence table_fireball $true $false
        Export-Sequence table_fireball_charge $true $true
        Export-Sequence table_dispel $false $false
        Export-Sequence table_dispel_charge $false $true
        Export-Sequence table_fireball_accent $true $false $true
        Export-Sequence table_dispel_accent $false $false $true
    }finally{$comet.Dispose();$blast.Dispose();$ring.Dispose();$star.Dispose()}
}finally{$sheet.Dispose()}
Write-Output '已整理火球和驱散的起手、主体与余波'
