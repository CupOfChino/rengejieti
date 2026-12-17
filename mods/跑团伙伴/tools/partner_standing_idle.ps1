$standingIdleRoles=@('table_coco','table_dorothy')
$standingIdleInterval=.1
$standingIdleFrames=32

function Get-StandingIdleSequence([string]$Key){
    $quarter=$standingIdleFrames/4
    for($index=0;$index -lt $standingIdleFrames;$index++){
        if($index%$quarter -eq 0){
            $folder='idle'
            $frame=$Key+'_idle_'+[int]($index/$quarter)
        }else{
            $folder='drape'
            $frame=$Key+'_drape_'+$index
        }
        [pscustomobject]@{Index=$index;Key=$frame;Path="Charator/$Key/$folder/$frame.png"}
    }
}
