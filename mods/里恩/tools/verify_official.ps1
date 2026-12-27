$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot
$env:DOTNET_PROCESSOR_COUNT='1'
Add-Type -Path "$root/src/Rules.cs","$root/src/RienMoves.cs","$root/src/RienTiming.cs","$root/src/Announcements.cs","$root/src/RoofRules.cs","$root/tools/check_roof.cs","$root/tools/check_moves.cs","$root/src/RienOfficial.cs","$root/tools/check_official.cs"
$weapons=(Get-Content -LiteralPath "$root/resource/weapon-actions.json" -Raw -Encoding UTF8 | ConvertFrom-Json -AsHashtable).weapons
$owner=@{}
foreach($entry in $weapons.GetEnumerator()){
    foreach($name in $entry.Value.actions.Keys){$owner[$name]=[int]$entry.Key-1}
}
$sequence=Get-Content -LiteralPath "$root/resource/战斗/演出/sequence.json" -Raw | ConvertFrom-Json
$owners=foreach($clip in $sequence){
    if($clip.hit -lt 0){-1}else{$owner[$clip.key.Split('.')[0]]}
}
$editor=Get-Content -LiteralPath "$root/tools/rien-editor.json" -Raw -Encoding UTF8|ConvertFrom-Json -AsHashtable
$menu=foreach($weapon in '手斧','锥','手半剑','刺剑','锤子','大剑','长枪','鞭子','镰刀'){$editor.skillGroups[$weapon]}
[RienPartner.MoveChecks]::Run([int[]]$owners,[int[]]$menu)
# 保留原工程的轨迹回归。正式包只放四段共用分镜、墨焰和官方图层，999.bin 是 JSON 音轨。
foreach($index in 0..43){
    $clip=$sequence[[RienPartner.MoveChecks]::Source($index)]
    [RienPartner.MoveChecks]::CheckTrack($index,[int[][]]$clip.track,[float]$clip.x)
}

[RienPartner.OfficialChecks]::Run("$root/resource/战斗/演出/官方图层/official-index.part")
