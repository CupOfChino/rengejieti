$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$assets=[IO.Path]::GetFullPath((Join-Path $root 'Project_Depersonal/Assets'))
$file=Join-Path $assets 'Resources/Config/InternalConfigure.txt'
& (Join-Path $PSScriptRoot 'sync_editor_textures.ps1')
$template = if(Test-Path -LiteralPath $file) {
    Get-Content -Raw -Encoding UTF8 -LiteralPath $file
} else {
    Get-Content -Raw -Encoding UTF8 -LiteralPath (Join-Path $root '../可视化攻击目标/Project_Depersonal/Assets/Resources/Config/InternalConfigure.txt')
}

# EasySave uses numeric dictionary keys. Keep all editor-managed properties and existing valid entries.
$marker=[regex]::Match($template,'"ResourceMap"\s*:\s*')
$end=[regex]::Match($template,'\s*\}\s*\}\s*\}\s*$')
if(!$marker.Success -or !$end.Success -or $end.Index -le $marker.Index){throw '无法定位资源映射'}
$start=$marker.Index+$marker.Length
$existing=$template.Substring($start,$end.Index-$start).Trim()
$existing=[regex]::Replace($existing,'(?<=[{,])\s*(\d+)\s*:',{
    param($match)
    '"'+$match.Groups[1].Value+'":'
})
$map=$existing|ConvertFrom-Json -AsHashtable
if(!(Test-Path -LiteralPath $file)){$map=[ordered]@{}}

$groups=[ordered]@{'1001'=@('HeadIcon');'1004'=@('Item');'1007'=@('Buff');'1008'=@('MagicCard');'1018'=@('Charator');'1023'=@('Effect')}
foreach($type in $groups.Keys){
    $entries=[ordered]@{}
    foreach($row in $map[$type]){
        if($row.Key -and $row.Path){$entries[$row.Key]=$row}
    }
    foreach($name in $groups[$type]){
        $folder=Join-Path $assets "Resources/Texture/$name"
        if(!(Test-Path -LiteralPath $folder -PathType Container)){continue}
        foreach($asset in Get-ChildItem -LiteralPath $folder -File -Filter '*.png' -Recurse | Sort-Object FullName) {
            $key=$asset.BaseName
            if($entries.Contains($key)){
                $current=$entries[$key]
                if($current.Ext -ne '.png' -or ($current.Path -like "Resources/Texture/$name/*" -and
                    (Test-Path -LiteralPath (Join-Path $assets ($current.Path+$current.Ext)) -PathType Leaf))){continue}
            }
            $relative=[IO.Path]::GetRelativePath($assets,$asset.FullName).Replace('\','/')
            $entries[$key]=[ordered]@{Key=$key;Path=$relative.Substring(0,$relative.Length-4);Ext='.png'}
        }
    }
    if($entries.Count){$map[$type]=@($entries.Values)}
}
$orderedMap=$map|ConvertTo-Json -Depth 10
$orderedMap=[regex]::Replace($orderedMap,'(?m)^(\s*)"(\d+)"(?=\s*:)','$1$2')
$updated=$template.Substring(0,$start)+$orderedMap+$template.Substring($end.Index)
if($updated -cne $template -or !(Test-Path -LiteralPath $file)){
    [IO.File]::WriteAllText($file,$updated,[Text.UTF8Encoding]::new($false))
}
Write-Output ('资源映射已合并 ' + (@($map.Values|ForEach-Object{$_}).Count) + ' 项')
