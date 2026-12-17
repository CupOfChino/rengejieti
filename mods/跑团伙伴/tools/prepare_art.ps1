param([string]$Destination)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$src = Join-Path $root 'assets/source'
if (!$Destination) { $Destination = Join-Path $root 'Project_Depersonal/Assets/Resources/Texture' }
Add-Type -AssemblyName System.Drawing

function Get-Cutout([string]$SourceName, [double[]]$Area) {
    $input = [Drawing.Bitmap]::new((Resolve-Path -LiteralPath (Join-Path $src $SourceName)).ProviderPath)
    try {
        $left = [int][Math]::Floor($input.Width * $Area[0])
        $top = [int][Math]::Floor($input.Height * $Area[1])
        $right = [int][Math]::Ceiling($input.Width * $Area[2])
        $bottom = [int][Math]::Ceiling($input.Height * $Area[3])
        $loX=$right; $loY=$bottom; $hiX=-1; $hiY=-1
        for ($y=$top;$y -lt $bottom;$y++) {
            for ($x=$left;$x -lt $right;$x++) {
                if ($input.GetPixel($x,$y).A -lt 150) { continue }
                if ($x -lt $loX) { $loX=$x }
                if ($x -gt $hiX) { $hiX=$x }
                if ($y -lt $loY) { $loY=$y }
                if ($y -gt $hiY) { $hiY=$y }
            }
        }
        if ($hiX -lt $loX) { throw "图中没有主体 $SourceName" }
        $bounds=[Drawing.Rectangle]::FromLTRB($loX,$loY,$hiX+1,$hiY+1)
        return $input.Clone($bounds,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
    } finally { $input.Dispose() }
}

function Export-Sprite([Drawing.Bitmap]$Art, [string]$Relative, [int]$SizeX, [int]$SizeY,
    [int]$FitX, [int]$FitY, [int]$Foot = -1, [int]$Breath = 0) {
    $output=Join-Path $Destination $Relative
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($output))
    $ratio = [Math]::Min($FitX / $Art.Width, $FitY / $Art.Height)
    $w=[int][Math]::Round($Art.Width*$ratio)
    $h=[int][Math]::Round($Art.Height*$ratio)
    $frame=[Drawing.Bitmap]::new($SizeX,$SizeY,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
    $brush=[Drawing.Graphics]::FromImage($frame)
    try {
        $brush.Clear([Drawing.Color]::Transparent)
        if ($Foot -ge 0) { $brush.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::NearestNeighbor }
        else { $brush.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic }
        $brush.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::Half
        $brush.CompositingMode=[Drawing.Drawing2D.CompositingMode]::SourceCopy
        $y=if($Foot -ge 0) { $Foot-$h+$Breath } else { [int](($SizeY-$h)/2) }
        $x=[int](($SizeX-$w)/2)
        if($Foot -ge 0){
            $split=[int]($Art.Height*.70)
            $lower=[int]([Math]::Round($h*($Art.Height-$split)/$Art.Height))
            $upper=$h-$lower-$Breath
            $brush.DrawImage($Art,[Drawing.Rectangle]::new($x,$y,$w,$upper),
                0,0,$Art.Width,$split,[Drawing.GraphicsUnit]::Pixel)
            $brush.DrawImage($Art,[Drawing.Rectangle]::new($x,$Foot-$lower,$w,$lower),
                0,$split,$Art.Width,($Art.Height-$split),[Drawing.GraphicsUnit]::Pixel)
        }else{
            $brush.DrawImage($Art,[Drawing.Rectangle]::new($x,$y,$w,$h),
                0,0,$Art.Width,$Art.Height,[Drawing.GraphicsUnit]::Pixel)
        }
        if ($Foot -ge 0) {
            for ($py=0;$py -lt $SizeY;$py++) {
                for ($px=0;$px -lt $SizeX;$px++) {
                    $pixel=$frame.GetPixel($px,$py)
                    if ($pixel.A -eq 0 -or $pixel.A -eq 255) { continue }
                    if ($pixel.A -lt 155) { $frame.SetPixel($px,$py,[Drawing.Color]::Transparent) }
                    else { $frame.SetPixel($px,$py,[Drawing.Color]::FromArgb(255,$pixel.R,$pixel.G,$pixel.B)) }
                }
            }
        }
        $frame.Save($output,[Drawing.Imaging.ImageFormat]::Png)
    } finally { $brush.Dispose(); $frame.Dispose() }
}

$characters=@(
  @{Key='table_dorothy'; Portrait='dorothy-portrait-model.png'; PortraitArea=@(0,0,.51,1);
    Model='field-sprites.png'; ModelArea=@(0,0,.50,1); Atlas='dorothy-icons.png'; Bottom=.585; Fx='table_fireball'},
  @{Key='table_coco'; Portrait='coco-atlas.png'; PortraitArea=@(0,0,.50,.51);
    Model='field-sprites.png'; ModelArea=@(.50,0,1,1); Atlas='coco-atlas.png'; Bottom=.529; Fx='table_dispel'}
)
foreach($c in $characters){
    $head=Get-Cutout $c.Portrait $c.PortraitArea
    $model=Get-Cutout $c.Model $c.ModelArea
    $item=Get-Cutout $c.Atlas @(0,$c.Bottom,.5,1)
    $magic=Get-Cutout $c.Atlas @(.51,$c.Bottom,1,1)
    try{
        Export-Sprite $head "HeadIcon/$($c.Key)_head.png" 128 128 118 120
        Export-Sprite $item "Item/$($c.Key)_gear.png" 64 64 56 56
        Export-Sprite $magic "Magic/$($c.Fx)_icon.png" 64 64 56 56
        if($c.Key -eq 'table_coco'){
            Export-Sprite $magic 'Buff/table_dispel_cd.png' 64 64 50 50
        }
        $breaths=@(0,1,2,1)
        for($i=0;$i -lt $breaths.Count;$i++){
            # 原版和茉莉的有效站姿约 54–55 像素高。保留原生 64 PPU 和画布底部轴心。
            Export-Sprite $model "Charator/$($c.Key)/idle/$($c.Key)_idle_$i.png" 64 80 33 55 -Foot 80 -Breath $breaths[$i]
        }
        Write-Output "$($c.Key) 素材已整理"
    } finally { $head.Dispose(); $model.Dispose(); $item.Dispose(); $magic.Dispose() }
}
