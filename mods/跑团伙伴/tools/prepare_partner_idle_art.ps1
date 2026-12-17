param([switch]$HelpersOnly)
$ErrorActionPreference='Stop'
$exportStandingIdle=!$HelpersOnly
. (Join-Path $PSScriptRoot 'prepare_partner_expansion_art.ps1') -HelpersOnly
. (Join-Path $PSScriptRoot 'partner_standing_idle.ps1')

# Each band is [top, bottom, left, right), in the 64×80 pose canvas.
$cocoIdleLayout=@{
    Waist=55; Hem=72; Hip=38; Boots=74
    Staff=@(
        @(25,35,46,55), @(35,46,49,51), @(46,50,48,52), @(50,53,47,51),
        @(53,57,44,50), @(57,74,47,50)
    )
}
$cocoPrayerLayout=@{
    Waist=55; Hem=73; Hip=33; Boots=74
    Staff=@(
        @(24,33,38,46), @(33,44,40,43), @(44,53,39,44), @(53,57,40,43), @(57,74,41,43)
    )
}
$dorothyIdleLayout=@{Waist=53;Hem=72;Hip=34;Boots=74;Staff=@()}

function New-IdlePose($Pose,$Layout,[double]$Breath,[double]$Sway,[double]$Flare){
    $width=$Pose.Width
    $frame=[Drawing.Bitmap]::new($Pose)
    if(!$Breath -and !$Sway -and !$Flare){return $frame}

    $fixed=[bool[]]::new($width*$Pose.Height)
    foreach($band in $Layout.Staff){
        $top,$bottom,$left,$right=$band
        for($y=$top;$y -lt $bottom;$y++){
            for($x=$left;$x -lt $right;$x++){$fixed[$y*$width+$x]=$true}
        }
    }
    try{
        for($y=0;$y -lt $Layout.Boots;$y++){
            # The shoulders rise on the inhale. The waist stays anchored, as do the boots.
            $upper=[Math]::Clamp(($Layout.Waist-$y)/12.0,0.0,1.0)
            $sourceY=$y+[int][Math]::Round($Breath*$upper*$upper*(3-2*$upper))
            $drape=[Math]::Clamp(($y-$Layout.Waist)/($Layout.Hem-$Layout.Waist),0.0,1.0)
            $swing=$Sway*$drape
            $spread=1+$Flare*$drape
            if($sourceY -eq $y -and !$swing -and $spread -eq 1){continue}
            for($x=0;$x -lt $width;$x++){
                if($fixed[$y*$width+$x] -and $Pose.GetPixel($x,$y).A){continue}
                $sourceX=[int][Math]::Round($Layout.Hip+($x-$Layout.Hip-$swing)/$spread)
                $pixel=[Drawing.Color]::Transparent
                if($sourceX -ge 0 -and $sourceX -lt $width){
                    $pixel=$Pose.GetPixel($sourceX,$sourceY)
                    if($fixed[$sourceY*$width+$sourceX] -and $pixel.A){
                        # Keep the planted staff out of the moving sprite. Extend the adjacent
                        # cloth into the small strip that passes behind the shaft.
                        $pixel=[Drawing.Color]::Transparent
                        if($drape -gt 0){
                            foreach($step in -1,1,-2,2,-3,3){
                                $neighbor=$sourceX+$step
                                if($neighbor -lt 0 -or $neighbor -ge $width -or $fixed[$sourceY*$width+$neighbor]){continue}
                                $sample=$Pose.GetPixel($neighbor,$sourceY)
                                if($sample.A){$pixel=$sample;break}
                            }
                        }
                    }
                }
                $frame.SetPixel($x,$y,$pixel)
            }
        }
        return $frame
    }catch{
        $frame.Dispose()
        throw
    }
}

function Write-StandingIdle([string]$Key,[string]$Source,$Layout,[double]$Sway,[double]$Flare,[int]$StartFrame=0){
    $pose=[Drawing.Bitmap]::new((Join-Path $texture $Source))
    try{
        foreach($sample in Get-StandingIdleSequence $Key){
            if($sample.Index -lt $StartFrame){continue}
            $phase=2*[Math]::PI*$sample.Index/$standingIdleFrames
            $inhale=(1-[Math]::Cos($phase))/2
            $swing=$Sway*[Math]::Sin($phase)
            $frame=New-IdlePose $pose $Layout (1.16*$inhale) $swing ($Flare*$inhale)
            try{Save-Art $frame $sample.Path}finally{$frame.Dispose()}
        }
    }finally{$pose.Dispose()}
}

function Write-CocoStandingIdle {
    Write-StandingIdle 'table_coco' 'Charator/table_coco/poses/table_coco_pose_guard.png' $cocoIdleLayout 1.85 .105
}

if(!$exportStandingIdle){return}
Write-CocoStandingIdle
Write-StandingIdle 'table_dorothy' 'Charator/table_dorothy/idle/table_dorothy_idle_0.png' $dorothyIdleLayout 1.52 .098 1
Write-Output '已输出可可和多洛莉丝的呼吸与整片裙摆待机帧'
