# 九号换手沿用上一姿和下一招的官方首姿。只有十号换面需要旧人物切图。
$showRoot=Join-Path (Split-Path -Parent $PSScriptRoot) 'resource/战斗/演出'
$transition=(Get-Content -LiteralPath "$showRoot/sequence.json" -Raw -Encoding UTF8 | ConvertFrom-Json)[10]
$names=@($transition.mask | Sort-Object -Unique)
if($transition.key -cne 'mask_transition' -or $transition.filename -cne '10.bin' -or
   $transition.open -or $transition.mask.Count -ne $transition.count -or $names.Count -ne 8){
    throw '十号换面轨发生变化，请重新核对两种形态的人物切图依赖'
}
foreach($name in $names){
    if($name -cnotmatch '^[0-9a-f]{20}\.png$'){throw "无效的换面切图名 $name"}
    $pose=Get-Item -LiteralPath "$showRoot/poses/$name" -ErrorAction Stop
    $hash=(Get-FileHash -LiteralPath $pose.FullName -Algorithm SHA256).Hash
    if($hash.Substring(0,20) -ine $pose.BaseName){throw "换面切图与索引不符 $name"}
    $pose
}
