# 和瓦伦希娜一样以人物脚点为基准。预先转到原版朝右方向，战斗换边交给游戏。
Add-Type -AssemblyName System.Drawing
$poseRoot = Join-Path $root 'Assets/Resources/Texture/RoleModel/里恩武器动作预览'
$feet = Get-Content -LiteralPath "$poseRoot/pose-pivots.json" -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable
$hd = Join-Path $build 'hd'
$char = Join-Path $project "Assets/Resources/Texture/Charator/$($profile.model)"
foreach ($folder in $hd,$char) { [void][IO.Directory]::CreateDirectory($folder) }

function Write-RienFrame([string]$Name,[string]$Pose,[int]$Shift = 0,[int]$Lift = 0,[int]$Breath = 0,[switch]$Open) {
    $key = "rien_p_$Name"
    if ($Pose -eq 'move') {
        $file = if ($Open) { 'move_#4196.png' } else { 'move.png' }
        $path = Join-Path $root "resource/sd/左脸/基础动作/$file"
        $x = 183
        $y = 317
    } else {
        $file = "rien_$Pose.png"
        if (!$feet.Contains($file)) {throw "未记录脚点 $file"}
        $x = [int]$feet[$file].x
        $y = [int]$feet[$file].y
        $path = Join-Path $poseRoot $file
        # 这两张未在摘面具的预览工程中单独命名，沿用同姿势脚点。
        if ($Open -and $Pose -eq 'reach_000') { $path=Join-Path $root 'resource/sd/左脸/持柄与衔接/skill1_4_#6666.png' }
        if ($Open -and $Pose -eq 'b10_mask_guard_000') { $path=Join-Path $root 'resource/sd/左脸/基础动作/gud_#6990.png' }
    }
    $idle = $Pose -in @('mask_idle_000','b12_hurt_open_idle_000') -and $Name -match '^(open_)?idle_'
    $img = [Drawing.Bitmap]::new($path)
    try {
        # 只裁掉站姿底部原有的透明留白，受击时保留衣摆和飞墨。
        $visible = if ($idle -or $Pose -match '_idle_') { $y+1 } else { $img.Height }
        $floor = [Math]::Max(3,($visible-$y)+1)
        $span = [Math]::Max($x,$img.Width-$x)+[Math]::Abs($Shift)+5
        $height = $y+$Lift+$floor+9
        $canvas = [Drawing.Bitmap]::new($span*2,$height)
        try {
            $draw = [Drawing.Graphics]::FromImage($canvas)
            try {
                $draw.CompositingMode = 'SourceCopy'
                $draw.InterpolationMode = 'HighQualityBicubic'
                $draw.PixelOffsetMode = 'Half'
                $draw.TranslateTransform($span+$Shift,$height-$floor-$Lift)
                $draw.ScaleTransform(-1,1)
                if ($idle) {
                    $phase=2.0*[Math]::PI*$Breath/24
                    $dip=(1.0-[Math]::Cos($phase))*$y*0.013
                    # 头和肩同移，胸腰逐渐减弱，裤腿与脚底固定。
                    $neck=[int][Math]::Round(0.30*$y)
                    $split=286
                    $head=[Drawing.RectangleF]::new((-$x),(-$y+$dip),$img.Width,$neck)
                    $draw.DrawImage($img,$head,[Drawing.RectangleF]::new(0,0,$img.Width,$neck),[Drawing.GraphicsUnit]::Pixel)
                    $torso=[Drawing.PointF[]]@(
                        [Drawing.PointF]::new((-$x),(-$y+$dip+$neck))
                        [Drawing.PointF]::new(($img.Width-$x),(-$y+$dip+$neck))
                        [Drawing.PointF]::new(-$x,(-$y+$split))
                    )
                    $src=[Drawing.RectangleF]::new(0,$neck,$img.Width,($split-$neck))
                    $draw.DrawImage($img,$torso,$src,[Drawing.GraphicsUnit]::Pixel)
                    $lower=[Drawing.Rectangle]::new(-$x,(-$y+$split),$img.Width,($visible-$split))
                    $draw.DrawImage($img,$lower,0,$split,$img.Width,($visible-$split),[Drawing.GraphicsUnit]::Pixel)
                } else {
                    $draw.DrawImageUnscaled($img,-$x,-$y)
                }
            } finally { $draw.Dispose() }
            $canvas.Save("$hd/$key.png",[Drawing.Imaging.ImageFormat]::Png)
            # 原生 64 PPU 的小尺寸序列可独立使用。插件正常加载时还原同脚点的高清图。
            $lowWidth = 2*[int][Math]::Ceiling($span*64/550)
            $lowHeight = [int][Math]::Ceiling($height*64/550)
            $low = [Drawing.Bitmap]::new($lowWidth,$lowHeight)
            try {
                $ctx=[Drawing.Graphics]::FromImage($low)
                try {
                    $ctx.CompositingMode='SourceCopy'
                    $ctx.InterpolationMode='HighQualityBicubic'
                    $ctx.PixelOffsetMode='Half'
                    $cw=$span*128.0/550
                    $ch=$height*64.0/550
                    $ctx.DrawImage($canvas,[Drawing.RectangleF]::new(($lowWidth-$cw)/2,($lowHeight-$ch),$cw,$ch))
                } finally { $ctx.Dispose() }
                $low.Save("$char/$key.png",[Drawing.Imaging.ImageFormat]::Png)
            } finally { $low.Dispose() }
        } finally { $canvas.Dispose() }
    } finally { $img.Dispose() }
}

# 沿用 24 帧呼吸时序，只上下起伏，头肩横坐标和双脚固定。
$reactions = Get-Content -LiteralPath "$PSScriptRoot/reaction-frames.json" -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable
$sequences = @{}
foreach ($form in 'mask','open') {
    $open = $form -eq 'open'
    $prefix = if ($open) {'open_'} else {''}
    $link = if ($open) {'unmasked'} else {'masked'}
    $idlePose = if ($open) {'b12_hurt_open_idle_000'} else {'mask_idle_000'}
    foreach ($n in 0..23) { Write-RienFrame "${prefix}idle_$n" $idlePose -Breath $n }
    foreach ($n in 0..2) { Write-RienFrame "${prefix}move_$n" 'move' -Lift (@(0,6,10)[$n]) -Open:$open }
    Write-RienFrame "${prefix}reach" 'reach_000' -Open:$open
    Write-RienFrame "${prefix}tuck" "link_${link}_tuck_000"
    Write-RienFrame "${prefix}spread" "link_${link}_spread_000" -Shift 18
    Write-RienFrame "${prefix}guard" 'b10_mask_guard_000' -Open:$open
    # 沿用共用反应工程的逐帧脚点。保留已注册的旧键，避免覆盖安装后遗留失效资源。
    $keys=@{}
    foreach ($action in 'gethit','dodge') {
        $list=$reactions[$form][$action]
        $names = if ($action -eq 'gethit') { @('hit','tilt','down','recoil') } else { @('evade','sidestep') }
        $i=0
        $sequences[$prefix+$action]=@(foreach ($poseKey in $list) {
            if (!$poseKey.Contains("_${form}_")) { throw "反应姿势混用 $poseKey" }
            if (!$keys.Contains($poseKey)) {
                $id=if ($poseKey.Contains('_react_') -and $i -lt $names.Count) { $names[$i]; $i++ } else { 'react_'+$keys.Count }
                $keys[$poseKey]=$prefix+$id
                Write-RienFrame $keys[$poseKey] $poseKey
            }
            $keys[$poseKey]
        })
    }
    # 死亡只播受击的后仰部分，原版消隐前不再回正。
    $last=[Array]::FindLastIndex([string[]]$reactions[$form]['gethit'],[Predicate[string]]{param($key) $key.Contains('_react_')})
    if ($last -lt 0) { throw "缺少受击姿势 $form" }
    $sequences[$prefix+'death']=$sequences[$prefix+'gethit'][0..$last]
}
