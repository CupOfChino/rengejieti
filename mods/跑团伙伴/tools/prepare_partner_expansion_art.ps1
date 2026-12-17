param([switch]$SecondWaveOnly,[switch]$HelpersOnly,[switch]$CocoOnly)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$source=Join-Path $root 'assets/source'
$texture=Join-Path $root 'Project_Depersonal/Assets/Resources/Texture'
Add-Type -AssemblyName System.Drawing

function Read-Art([string]$Name){[Drawing.Bitmap]::new((Join-Path $source ($Name+'.png')))}
function New-ArtCanvas([int]$Width,[int]$Height){
    [Drawing.Bitmap]::new($Width,$Height,[Drawing.Imaging.PixelFormat]::Format32bppArgb)
}
function Save-Art($Image,[string]$Path){
    $output=Join-Path $texture $Path
    [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($output))
    $Image.Save($output,[Drawing.Imaging.ImageFormat]::Png)
}
function Select-AtlasCell($Image,[int]$Column,[int]$Row,[int]$Columns,[double[]]$Y,[double]$LeftOverride=-1){
    $left=if($LeftOverride -ge 0){$LeftOverride}else{$Column/$Columns}
    [Drawing.Rectangle]::FromLTRB(
        [int]($Image.Width*$left),[int]($Image.Height*$Y[$Row]),
        [int]($Image.Width*($Column+1)/$Columns),[int]($Image.Height*$Y[$Row+1]))
}
function Get-AlphaBounds($Image,[Drawing.Rectangle]$Area,[int]$Threshold){
    $loX=$Area.Right;$loY=$Area.Bottom;$hiX=-1;$hiY=-1
    for($y=$Area.Top;$y -lt $Area.Bottom;$y+=2){
        for($x=$Area.Left;$x -lt $Area.Right;$x+=2){
            if($Image.GetPixel($x,$y).A -lt $Threshold){continue}
            $loX=[Math]::Min($x,$loX);$hiX=[Math]::Max($x,$hiX)
            $loY=[Math]::Min($y,$loY);$hiY=[Math]::Max($y,$hiY)
        }
    }
    if($hiX -le $loX -or $hiY -le $loY){throw "图集中无可用内容：$Area"}
    [Drawing.Rectangle]::FromLTRB($loX,$loY,[Math]::Min($Area.Right,$hiX+2),[Math]::Min($Area.Bottom,$hiY+2))
}
function Draw-AtlasCell($Image,[Drawing.Rectangle]$Area,$Out,[Drawing.Rectangle]$Dest,[double]$Alpha=1){
    $graphics=[Drawing.Graphics]::FromImage($Out)
    $attributes=[Drawing.Imaging.ImageAttributes]::new()
    try{
        $graphics.InterpolationMode=[Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
        $graphics.PixelOffsetMode=[Drawing.Drawing2D.PixelOffsetMode]::Half
        $matrix=[Drawing.Imaging.ColorMatrix]::new()
        $matrix.Matrix33=$Alpha
        $attributes.SetColorMatrix($matrix)
        $graphics.DrawImage($Image,$Dest,$Area.X,$Area.Y,$Area.Width,$Area.Height,[Drawing.GraphicsUnit]::Pixel,$attributes)
    }finally{$attributes.Dispose();$graphics.Dispose()}
}
function Set-PixelAlpha($Image,[int]$Threshold){
    for($y=0;$y -lt $Image.Height;$y++){
        for($x=0;$x -lt $Image.Width;$x++){
            $pixel=$Image.GetPixel($x,$y)
            if($pixel.A -eq 255 -or $pixel.A -eq 0){continue}
            $new=if($pixel.A -ge $Threshold){[Drawing.Color]::FromArgb(255,$pixel.R,$pixel.G,$pixel.B)}else{[Drawing.Color]::Transparent}
            $Image.SetPixel($x,$y,$new)
        }
    }
}
if($HelpersOnly){return}

function Export-MaidAtlas([string]$Character,[int]$BodyHeight,[string[]]$Items){
    $art=Read-Art ($Character+'-roster-atlas')
    $prefix='table_'+$Character
    $poses=@('', 'walk_a','walk_b','walk_c','walk_d','windup','strike','aim','cast','hurt','dodge','fallen')
    $split=@(0,.25,.50,.75,.983)
    try{
        $bounds=@(for($i=0;$i -lt 16;$i++){
            $left=if($i -eq 11){.733}else{-1}
            $cell=Select-AtlasCell $art ($i%4) ([int][Math]::Floor($i/4)) 4 $split $left
            Get-AlphaBounds $art $cell 192
        })
        $nominalHeight=($bounds[0..5].Height|Measure-Object -Average).Average
        for($i=1;$i -lt $poses.Count;$i++){
            $b=$bounds[$i]
            $scale=[Math]::Min($BodyHeight/$nominalHeight,60/$b.Width)
            $w=[int][Math]::Round($b.Width*$scale)
            $h=[int][Math]::Round($b.Height*$scale)
            $frame=New-ArtCanvas 64 80
            try{
                Draw-AtlasCell $art $b $frame ([Drawing.Rectangle]::new([int]((64-$w)/2),80-$h,$w,$h))
                Set-PixelAlpha $frame 192
                Save-Art $frame "Charator/$prefix/poses/$($prefix)_pose_$($poses[$i]).png"
            }finally{$frame.Dispose()}
        }
        $b=$bounds[0]
        $w=[int][Math]::Round($b.Width*$BodyHeight/$b.Height)
        $x=[int]((64-$w)/2)
        $lowerSrc=[int][Math]::Round($b.Height*.30)
        $lower=[int][Math]::Round($BodyHeight*.30)
        $breaths=@(0,1,2,1)
        for($frameId=0;$frameId -lt $breaths.Count;$frameId++){
            $offset=$breaths[$frameId]
            $upperSrc=[Drawing.Rectangle]::new($b.X,$b.Y,$b.Width,$b.Height-$lowerSrc)
            $feetSrc=[Drawing.Rectangle]::new($b.X,$b.Bottom-$lowerSrc,$b.Width,$lowerSrc)
            $frame=New-ArtCanvas 64 80
            try{
                Draw-AtlasCell $art $upperSrc $frame ([Drawing.Rectangle]::new($x,80-$BodyHeight+$offset,$w,$BodyHeight-$lower-$offset))
                Draw-AtlasCell $art $feetSrc $frame ([Drawing.Rectangle]::new($x,80-$lower,$w,$lower))
                Set-PixelAlpha $frame 192
                Save-Art $frame "Charator/$prefix/idle/$($prefix)_idle_$frameId.png"
                if($frameId -eq 0){Save-Art $frame "Charator/$prefix/poses/$($prefix)_pose_guard.png"}
            }finally{$frame.Dispose()}
        }
        $out=@("HeadIcon/$($prefix)_head")+@($Items|ForEach-Object {"Item/$($prefix)_$_"})
        for($i=0;$i -lt $out.Count;$i++){
            $b=$bounds[$i+12]
            $size=if($i -eq 0){128}else{64}
            $scale=($size-10)/[Math]::Max($b.Width,$b.Height)
            $w=[int]($b.Width*$scale)
            $h=[int]($b.Height*$scale)
            $frame=New-ArtCanvas $size $size
            try{
                Draw-AtlasCell $art $b $frame ([Drawing.Rectangle]::new([int](($size-$w)/2),[int](($size-$h)/2),$w,$h))
                Set-PixelAlpha $frame 192
                Save-Art $frame ($out[$i]+'.png')
            }finally{$frame.Dispose()}
        }
    }finally{$art.Dispose()}
}
if($SecondWaveOnly){
    Export-MaidAtlas 'lily' 55 @('scissors','apron','ribbon')
    Export-MaidAtlas 'xiaotang' 52 @('sewing','cup','ledger')
    Write-Output '已整理两位庄园女仆的头像、装备图标和动作帧'
    return
}

$names=@('walk_a','walk_b','walk_c','walk_d','windup','strike','aim','cast','hurt','dodge','fallen','guard')
foreach($character in $(if($CocoOnly){@('coco')}else{@('dorothy','coco')})){
    $atlas=if($character -eq 'coco'){'coco-long-staff-actions'}else{$character+'-actions'}
    $art=Read-Art $atlas
    try{
        $split=@(0,.327,.658,1)
        $bounds=@(for($i=0;$i -lt $names.Count;$i++){
            $left=if($names[$i] -eq 'fallen'){.472}else{-1}
            $region=Select-AtlasCell $art ($i%4) ([int][Math]::Floor($i/4)) 4 $split $left
            Get-AlphaBounds $art $region 195
        })
        $body=($bounds[0..3].Height|Measure-Object -Average).Average
        for($i=0;$i -lt $names.Count;$i++){
            $b=$bounds[$i]
            $scale=[Math]::Min(55/$body,60/$b.Width)
            $w=[int][Math]::Round($b.Width*$scale)
            $h=[int][Math]::Round($b.Height*$scale)
            $frame=New-ArtCanvas 64 80
            try{
                Draw-AtlasCell $art $b $frame ([Drawing.Rectangle]::new([int]((64-$w)/2),80-$h,$w,$h))
                Set-PixelAlpha $frame 190
                $pose=$names[$i]
                Save-Art $frame "Charator/table_$character/poses/table_$($character)_pose_$pose.png"
            }finally{$frame.Dispose()}
        }
    }finally{$art.Dispose()}
}
if($CocoOnly){return}

$cards=@('table_barrier','table_fog','table_bless','table_soothe','table_holy_light','table_holy_wall')
$art=Read-Art 'extra-spell-cards'
try{
    for($i=0;$i -lt $cards.Count;$i++){
        $rect=Select-AtlasCell $art ($i%2) ([int][Math]::Floor($i/2)) 2 @(0,.3328,.6406,1)
        $rect.Inflate(-3,-3)
        $ratio=102/113
        $wanted=[int][Math]::Round($rect.Height*$ratio)
        $offset=[int](($rect.Width-$wanted)/2)
        $rect=[Drawing.Rectangle]::new($rect.X+$offset,$rect.Y,$wanted,$rect.Height)
        $frame=New-ArtCanvas 102 113
        try{
            Draw-AtlasCell $art $rect $frame ([Drawing.Rectangle]::new(0,0,102,113))
            Save-Art $frame "MagicCard/$($cards[$i])_card.png"
        }finally{$frame.Dispose()}
    }
}finally{$art.Dispose()}

$icons=@('Item/table_dorothy_dress','Item/table_dorothy_amulet','Item/table_coco_robe',
         'Item/table_coco_bible','Item/table_coco_letter','Buff/table_partner_crest')
$art=Read-Art 'extra-gear-atlas'
try{
    for($i=0;$i -lt $icons.Count;$i++){
        $rect=Select-AtlasCell $art ($i%3) ([int][Math]::Floor($i/3)) 3 @(0,.5,1)
        $bounds=Get-AlphaBounds $art $rect 192
        $s=54/[Math]::Max($bounds.Height,$bounds.Width)
        $w=[int]($bounds.Width*$s)
        $h=[int]($bounds.Height*$s)
        $frame=New-ArtCanvas 64 64
        try{
            Draw-AtlasCell $art $bounds $frame ([Drawing.Rectangle]::new([int]((64-$w)/2),[int]((64-$h)/2),$w,$h))
            Set-PixelAlpha $frame 192
            Save-Art $frame ($icons[$i]+'.png')
        }finally{$frame.Dispose()}
    }
}finally{$art.Dispose()}

function Export-SpellLayers([string]$Atlas,[bool]$Accent){
  $vfx=@('table_barrier','table_fog','table_bless','table_holy_light','table_holy_wall','table_soothe')
  $art=Read-Art $Atlas
  try{
    for($i=0;$i -lt $vfx.Count;$i++){
        $name=$vfx[$i]
        $key=if($Accent){$name+'_accent'}else{$name}
        $rect=Select-AtlasCell $art ($i%3) ([int][Math]::Floor($i/3)) 3 @(0,.5,1)
        $bounds=Get-AlphaBounds $art $rect 51
        $count=if($Accent){10}else{12}
        for($frameId=0;$frameId -lt $count;$frameId++){
            $t=$frameId/($count-1)
            $alpha=[Math]::Pow([Math]::Sin([Math]::PI*$t),.7)
            $stretch=if($Accent){82+66*$t}else{55+94*$t}
            $scale=$stretch/[Math]::Max($bounds.Height,$bounds.Width)
            $w=[int]($bounds.Width*$scale)
            $h=[int]($bounds.Height*$scale)
            $y=if($name -in 'table_fog','table_holy_wall'){105}else{83-12*$t}
            if($Accent -and $name -eq 'table_holy_wall'){$y=81}
            if($Accent -and $name -in 'table_bless','table_soothe'){$y=73-30*$t}
            $x=if($Accent -and $name -eq 'table_fog'){(68+36*$t)}else{86}
            $frame=New-ArtCanvas 172 160
            try{
                Draw-AtlasCell $art $bounds $frame ([Drawing.Rectangle]::new([int]($x-$w/2),[int]($y-$h/2),$w,$h)) $alpha
                Save-Art $frame "Effect/$key/idle/$($key)_$frameId.png"
            }finally{$frame.Dispose()}
        }
    }
  }finally{$art.Dispose()}
}
Export-SpellLayers 'extra-spell-vfx' $false
Export-SpellLayers 'extra-spell-accents' $true
Write-Output '已整理 24 个动作姿势、6 张法术卡绘、6 张图标和 12 段独立施法特效'
