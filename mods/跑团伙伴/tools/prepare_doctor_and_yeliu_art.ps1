param([switch]$YeliuModelOnly)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'prepare_partner_detective_art.ps1') -HelpersOnly

$yeliu=@{Key='table_yeliu'; Atlas='yeliu-pose-atlas'; Height=56; Width=20; RigidIdleHead=$true}
if($YeliuModelOnly){
    Export-DetectiveModel @yeliu
    return
}

function Write-CardActionLayer($Image,$Cells,$Design,[string]$Part){
    $count=if($Part -eq 'charge'){8}else{16}
    $key=if($Part -eq 'main'){$Design.Key}else{$Design.Key+'_'+$Part}
    for($i=0;$i -lt $count;$i++){
        $t=$i/($count-1)
        $fade=[Math]::Min(1,8*$t)*(1-[Math]::Pow($t,2))
        $stretch=1-[Math]::Pow(1-$t,3)
        $frame=New-ArtCanvas 256 160
        try {
            switch($Part){
                'charge' {
                    Draw-EffectPart $Image $Cells[$Design.Cell] $frame 128 86 (26+56*$stretch) .86 ($fade*.68)
                }
                'main' {
                    $x=if($Design.Key -eq 'table_yeliu_whip'){62+73*$stretch}else{128}
                    $y=if($Design.Key -eq 'table_jedaiti_serum'){112-52*$t}else{82}
                    $width=if($Design.Key -eq 'table_jedaiti_focus'){134-76*$stretch}else{30+$Design.Width*$stretch}
                    Draw-EffectPart $Image $Cells[$Design.Cell] $frame $x $y $width $Design.Squash $fade
                }
                'accent' {
                    Draw-EffectPart $Image $Cells[$Design.Cell] $frame (128+18*$t) (91-16*$t) (18+$Design.Width*.49*$stretch) .62 ($fade*.4)
                    Draw-RollingDebris $frame $t $Design.Color $Design.Particles $Design.Radius 95
                }
            }
            Save-Art $frame "Effect/$key/idle/${key}_$i.png"
        }finally{$frame.Dispose()}
    }
}

foreach($person in @(
    @{Key='table_jedaiti'; Atlas='jedaiti-pose-atlas'; Height=56; Width=25},
    $yeliu
)){
    Export-DetectiveModel @person
    $portrait=Read-Art $person.Atlas
    try{
        $cell=Select-AtlasCell $portrait 0 0 3 @(0,(1/3),(2/3),1)
        Export-Fitted $portrait (Get-AlphaBounds $portrait $cell 210) "HeadIcon/$($person.Key)_head.png" 128
    }finally{$portrait.Dispose()}
}

$art=Read-Art 'remaining-partner-items-vfx'
try{
    $parts=@(Read-Cells $art 4 3 140)
    $icons=@(
        'table_jedaiti_kit','table_jedaiti_charm','table_jedaiti_pistol','table_jedaiti_ampoule',
        'table_yeliu_perfume','table_yeliu_whip_icon','table_yeliu_phial','table_yeliu_mask'
    )
    for($i=0;$i -lt $icons.Count;$i++){Export-Fitted $art $parts[$i] "Item/$($icons[$i]).png" 64}
}finally{$art.Dispose()}

$art=Read-Art 'doctor-yeliu-vfx-isolated'
try {
    $parts=@(Read-Cells $art 2 2 95)
    $designs=@(
        @{Key='table_jedaiti_serum'; Cell=0; Width=149; Squash=1.04; Color='9CF5D9'; Particles=18; Radius=85},
        @{Key='table_jedaiti_focus'; Cell=1; Width=115; Squash=.9; Color='FFE2AC'; Particles=12; Radius=67},
        @{Key='table_jedaiti_assess'; Cell=2; Width=146; Squash=.9; Color='FFD78D'; Particles=19; Radius=93},
        @{Key='table_yeliu_whip'; Cell=3; Width=184; Squash=.67; Color='F1B2FD'; Particles=21; Radius=109}
    )
    foreach($design in $designs){
        foreach($part in 'charge','main','accent'){
            Write-CardActionLayer $art $parts $design $part
        }
    }
}finally{$art.Dispose()}

Export-ActionCards 'doctor-yeliu-action-cards' 2 @('table_jedaiti_serum','table_jedaiti_focus','table_jedaiti_assess','table_yeliu_whip') 2
Write-Output '已整理洁黛蒂、夜柳的角色动作、装备图标、行动卡绘和分层特效'
