#Requires -Version 7.2
# 直接运行只补源工程索引。其他生成脚本点载后，在各自的写入事务内合并同一批资源。
function Read-ValennaResourceIndex([string]$Path) {
    $text = [IO.File]::ReadAllText($Path)
    ($text -replace '(?m)^([ \t]*)(\d+)(?=\s*:)', '$1"$2"') | ConvertFrom-Json -AsHashtable
}

function ConvertTo-ValennaResourceIndex([System.Collections.IDictionary]$Record, [string]$Project) {
    $map = $Record.ResourceReferenceConfigure.value.ResourceMap
    if (!$map -or !$map['1018']) { throw '缺少角色资源索引，需先重建演出表' }
    # 暂存区只有本次生成的图。战前和向导使用源工程内已保存的文件。
    $groups = @(
        @('1',    'Audio/BGM',                       'valenna_*.mp3',           2),
        @('1001', 'Texture/HeadIcon',                'valenna_story_*.png',     7),
        @('1001', 'Texture/HeadIcon',                'vergilius_portrait.png',  1),
        @('1004', 'Texture/ItemIcon',                'vergilius_dagger_icon.png', 1),
        @('1006', 'Texture/SkillIcon',               'vergilius_move_*.png',    5),
        @('1007', 'Texture/BuffIcon',                'vergilius_heat.png',      1),
        @('1018', 'Texture/Charator/vergilius_guide', 'vergilius_*.png',        28)
    )
    foreach ($group in $groups) {
        $type, $folder, $pattern, $minimum = $group
        $files = @(Get-ChildItem -LiteralPath "$Project/Assets/Resources/$folder" -File -Filter $pattern -ErrorAction Stop | Sort-Object Name)
        if ($files.Count -lt $minimum) { throw "缺少资源 $folder/$pattern，至少需要 $minimum 个" }
        if (!$map.Contains($type)) { $map[$type] = @() }
        foreach ($file in $files) {
            $key = $file.BaseName
            $path = "Resources/$folder/$key"
            if (!$file.Length) { throw "资源为空 $path" }
            $existing = @($map[$type] | Where-Object { $_.Key -eq $key })
            if (!$existing.Count) {
                $map[$type] += [ordered]@{ Key = $key; Path = $path; Ext = $file.Extension }
            } elseif ($existing.Count -ne 1 -or $existing[0].Key -cne $key -or
                $existing[0].Path -cne $path -or $existing[0].Ext -cne $file.Extension) {
                throw "资源索引冲突 $type $key，预期 $path$($file.Extension)"
            }
        }
    }
    # ES3 字典使用裸数字枚举键，包括一位数的音频类型 1。
    ($Record | ConvertTo-Json -Depth 30) -replace '(?m)^([ \t]*)"(\d+)"(?=\s*:)', '$1$2'
}

if ($MyInvocation.InvocationName -eq '.') { return }
$ErrorActionPreference = 'Stop'
$mod = Split-Path -Parent $PSScriptRoot
$project = Join-Path $mod 'Project_Depersonal'
$index = Join-Path $project 'Assets/Resources/Config/InternalConfigure.txt'
$record = Read-ValennaResourceIndex $index
$body = (ConvertTo-ValennaResourceIndex $record $project) + [Environment]::NewLine
if ($body -ceq [IO.File]::ReadAllText($index)) {
    Write-Output '战前和维吉里乌斯资源已登记，索引无需改动。'
    return
}
$backup = Join-Path $mod ("temp/InternalConfigure-{0}.bak" -f [guid]::NewGuid())
[void][IO.Directory]::CreateDirectory((Split-Path -Parent $backup))
[IO.File]::Copy($index, $backup)
try {
    [IO.File]::WriteAllText($index, $body, [Text.UTF8Encoding]::new($false))
    if ([IO.File]::ReadAllText($index) -cne $body) { throw "索引写入校验失败 $index" }
} catch {
    [IO.File]::Copy($backup, $index, $true)
    throw
}
[IO.File]::Delete($backup)
Write-Output '已更新源工程的战前和维吉里乌斯资源索引。'
