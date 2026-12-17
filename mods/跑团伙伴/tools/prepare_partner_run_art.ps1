param([string]$Character)
$ErrorActionPreference='Stop'
. (Join-Path $PSScriptRoot 'prepare_partner_expansion_art.ps1') -HelpersOnly
$profiles=Import-PowerShellDataFile (Join-Path $PSScriptRoot 'partner_run_profiles.psd1')
if($Character -and !$profiles.ContainsKey($Character)){throw "未配置此角色的跑姿：$Character"}

# 从前脚落地、承重、后脚蹬伸到腾空。另一半步交换近腿和远腿。
# 每条腿记录膝盖、脚踝的 X/Y。X 相对髋部，膝盖 Y 相对足底。
$stride=@(
    @{Front=@(8,-10,13,77); Back=@(-6,-8,-12,69); Drop=1},
    @{Front=@(7,-8,5,78);   Back=@(-4,-7,-11,68); Drop=2},
    @{Front=@(-1,-9,-8,77); Back=@(9,-11,6,71); Drop=0},
    @{Front=@(-8,-8,-12,71); Back=@(11,-12,12,75); Drop=-2}
)

function New-RunPen([string]$Hex,[int]$Width){
    $pen=[Drawing.Pen]::new([Drawing.ColorTranslator]::FromHtml('#'+$Hex),$Width)
    $pen.LineJoin=[Drawing.Drawing2D.LineJoin]::Round
    $pen
}

function Draw-RunLeg($Graphics,$Leg,$Profile,[int]$Center,[int]$Hip,[int]$Drop,[bool]$Near){
    $knee=[Drawing.Point]::new($Center+$Leg[0],79+$Leg[1]+[Math]::Min(0,$Drop))
    $ankle=[Drawing.Point]::new($Center+$Leg[2],$Leg[3]+[Math]::Min(0,$Drop))
    $trail=$ankle.X -lt $Center-4 -and $ankle.Y -lt 73
    $toe=if($trail){
        [Drawing.Point]::new($ankle.X-2,$ankle.Y+2)
    }else{
        [Drawing.Point]::new($ankle.X+3,[Math]::Min(78,$ankle.Y+1))
    }
    $ridge=[Drawing.Point]::new($Center,$Hip+$Drop)
    $outline=New-RunPen $Profile.Edge 5
    $legInk=New-RunPen $(if($Near){$Profile.Leg}else{$Profile.LegShade}) 3
    $bootInk=New-RunPen $(if($Near){$Profile.Boot}else{$Profile.BootShade}) 3
    try {
        $Graphics.DrawLines($outline,[Drawing.Point[]]@($ridge,$knee,$ankle,$toe))
        $Graphics.DrawLines($legInk,[Drawing.Point[]]@($ridge,$knee,$ankle))
        $bootTop=[Drawing.Point]::new([int](.33*$knee.X+.67*$ankle.X),[int](.33*$knee.Y+.67*$ankle.Y))
        $Graphics.DrawLines($bootInk,[Drawing.Point[]]@($bootTop,$ankle,$toe))
    }finally{
        $outline.Dispose()
        $legInk.Dispose()
        $bootInk.Dispose()
    }
}

function Copy-RunBody($Source,$Target,$Profile,[int]$Side,[int]$Drop){
    $shaft=if($Profile.StaffShaft){$Profile.StaffShaft[$Side]}else{@(-1,-1)}
    for($y=0;$y -lt 80;$y++){
        $destY=$y+$Drop
        if($destY -lt 0 -or $destY -ge 80){continue}
        # 脸和发饰只平移。前倾在颈下过渡，裙摆或外套下缘向身后带开。
        $lean=[int][Math]::Round($Profile.Lean*[Math]::Clamp(($Profile.Hip-$y)/21,0,1))
        for($x=0;$x -lt 64;$x++){
            $tail=$x -le $Profile.TailX
            $hem=$Profile.Hem+$(if($tail){2}else{0})
            $staff=$y -lt 77 -and $x -ge $shaft[0] -and $x -le $shaft[1]
            if($y -gt $hem -and !$staff){continue}
            $pixel=$Source.GetPixel($x,$y)
            if(!$pixel.A){continue}
            $sway=if($tail -and $y -gt $Profile.Hip){1+($Side -eq 1)}else{0}
            $destX=$x+$lean-$sway
            if($destX -ge 0 -and $destX -lt 64){$Target.SetPixel($destX,$destY,$pixel)}
        }
    }
}

foreach($key in ($profiles.Keys|Sort-Object)){
    if($Character -and $key -ne $Character){continue}
    $profile=$profiles[$key]
    $folder="Charator/$key/poses"
    for($side=0;$side -lt 2;$side++){
        $pose=@('walk_a','walk_c')[$side]
        $body=[Drawing.Bitmap]::new((Join-Path $texture "$folder/${key}_pose_$pose.png"))
        try {
            for($step=0;$step -lt $stride.Count;$step++){
                $motion=$stride[$step]
                $frame=New-ArtCanvas 64 80
                try {
                    $draw=[Drawing.Graphics]::FromImage($frame)
                    try {
                        $center=32
                        $far,$near=if($side -eq 0){$motion.Back,$motion.Front}else{$motion.Front,$motion.Back}
                        Draw-RunLeg $draw $far $profile ($center-1) $profile.Hip $motion.Drop $false
                        Draw-RunLeg $draw $near $profile ($center+1) $profile.Hip $motion.Drop $true
                    }finally{$draw.Dispose()}
                    Copy-RunBody $body $frame $profile $side $motion.Drop
                    Save-Art $frame "$folder/${key}_pose_run_$($side*$stride.Count+$step).png"
                }finally{$frame.Dispose()}
            }
        }finally{$body.Dispose()}
    }
}
Write-Output '已生成独立的八帧奔跑动作'
