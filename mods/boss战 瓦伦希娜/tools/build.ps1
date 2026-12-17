param(
    [string]$Managed = 'E:/SteamLibrary/steamapps/common/Depersonalization/Depersonalization-Release_Data/Managed',
    [string]$BepInEx = 'E:/SteamLibrary/steamapps/workshop/content/1477070/2925170762/BepInEx/core'
)

$ErrorActionPreference = 'Stop'
$mod = Split-Path -Parent $PSScriptRoot
$repo = Split-Path -Parent (Split-Path -Parent $mod)
$sdk = Join-Path $repo 'tools-external/dotnet'
$compiler = Join-Path $sdk 'sdk/8.0.425/Roslyn/bincore/csc.dll'
$stage = Join-Path $mod ('temp/build-' + [guid]::NewGuid())
$dll = Join-Path $stage 'ValennaBattle.dll'
$response = Join-Path $stage 'compile.rsp'
$itemIndex = Join-Path $stage 'item-keys.json'
$destination = Join-Path $mod 'plugins/ValennaBattle.dll'
$backup = Join-Path $stage 'previous.dll'
$lucioArt = [Collections.Generic.List[string]]::new()
[void][IO.Directory]::CreateDirectory($stage)
[void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($destination))

function Write-LucioArt([string]$Source, [string]$Output, [float]$OpacityReduction) {
    $sourceImage = [Drawing.Bitmap]::new($Source)
    try {
        $rect = [Drawing.Rectangle]::new(0, 0, $sourceImage.Width, $sourceImage.Height)
        $image = $sourceImage.Clone($rect, [Drawing.Imaging.PixelFormat]::Format32bppArgb)
        try {
            $pixels = $image.LockBits($rect, 'ReadWrite', [Drawing.Imaging.PixelFormat]::Format32bppArgb)
            try {
                $row = [byte[]]::new($image.Width * 4)
                for ($y = 0; $y -lt $image.Height; $y++) {
                    $address = [IntPtr]::Add($pixels.Scan0, $pixels.Stride * $y)
                    [Runtime.InteropServices.Marshal]::Copy($address, $row, 0, $row.Length)
                    [ValennaBattle.LucioPalette]::SoftenRed($row, $OpacityReduction)
                    [Runtime.InteropServices.Marshal]::Copy($row, 0, $address, $row.Length)
                }
            } finally { $image.UnlockBits($pixels) }
            $image.Save($Output, [Drawing.Imaging.ImageFormat]::Png)
        } finally { $image.Dispose() }
    } finally { $sourceImage.Dispose() }
}

try {
    Add-Type -AssemblyName System.Drawing
    if (-not ('ValennaBattle.LucioPalette' -as [type])) {
        Add-Type -Path (Join-Path $PSScriptRoot 'LucioPalette.cs')
    }
    $arguments = @('-target:library', '-nostdlib+', '-langversion:latest', '-nologo', '-optimize+', "-out:$dll")
    foreach ($folder in $Managed, $BepInEx) {
        $arguments += @(Get-ChildItem -LiteralPath $folder -File -Filter '*.dll' |
            Where-Object Name -ne '0Harmony20.dll' | ForEach-Object { "-r:$($_.FullName)" })
    }
    $domain = (Get-Item -LiteralPath (Join-Path $repo 'mods/自定义播放战斗背景和BGM/plugins/CustomBattleBg.dll')).FullName
    $arguments += "-r:$domain"
    $language = (Get-Item -LiteralPath (Join-Path $mod 'resource/localization.json')).FullName
    $arguments += "-resource:$language,ValennaBattle.Localization.json"
    $lucioShows = (Get-Item -LiteralPath (Join-Path $mod 'resource/lucio-shows.json')).FullName
    $arguments += "-resource:$lucioShows,ValennaBattle.LucioShows.json"
    $skillCamera = (Get-Item -LiteralPath (Join-Path $mod 'resource/skill-camera.json')).FullName
    $arguments += "-resource:$skillCamera,ValennaBattle.SkillCamera.json"
    # 物品文件名是配置编号，旧存档保存的是 UniqueKey 派生值。索引随物品表一起更新。
    $itemFolder = Join-Path $mod 'Project_Depersonal/Assets/Resources/Config/Game/Item'
    $keys = [ordered]@{}
    foreach ($file in Get-ChildItem -LiteralPath $itemFolder -File -Filter '*.txt' | Sort-Object Name) {
        $text = Get-Content -LiteralPath $file.FullName -Raw -Encoding UTF8
        # ES3 允许字典使用裸整数键。
        $item = ($text -replace '(?m)^(\s*)(\d+)(?=\s*:)', '$1"$2"' | ConvertFrom-Json -AsHashtable).Data.value
        if ([string]$item.ItemId -ne $file.BaseName) { throw "物品编号与文件名不一致 $($file.Name)" }
        if (!$item.UniqueKey) { continue }
        if ($keys.Values -ccontains $item.UniqueKey) { throw "重复物品键 $($item.UniqueKey)" }
        $keys[$file.BaseName] = $item.UniqueKey
    }
    if (!$keys.Count) { throw '缺少带 UniqueKey 的物品表' }
    [IO.File]::WriteAllText($itemIndex, (ConvertTo-Json -InputObject $keys -Compress), [Text.UTF8Encoding]::new($false))
    $arguments += "-resource:$itemIndex,ValennaBattle.ItemKeys.json"
    $arguments += @(Get-ChildItem -LiteralPath (Join-Path $mod 'src') -File -Filter '*.cs' | ForEach-Object FullName)
    $effectDir = Join-Path $mod 'Project_Depersonal/Assets/Resources/Texture/Effect'
    foreach ($layer in 'rear', 'front', 'weapon', 'lucio_rear', 'lucio_front') {
        $atlas = Get-Item -LiteralPath (Join-Path $mod "resource/execution-ready/valenna_ready_$layer.png")
        $arguments += "-resource:$($atlas.FullName),ValennaBattle.Art.$($atlas.Name)"
    }
    foreach ($key in 'danger_2','warning_2','danger_3','warning_3','stage_I','stage_II','stage_III','stage_IV','stage_V') {
        $iconFile = (Get-Item -LiteralPath (Join-Path $mod "resource/skill-ui/valenna_$key.png")).FullName
        $arguments += "-resource:$iconFile,ValennaBattle.Art.valenna_$key.png"
    }
    foreach ($folder in 'valenna_arc_preview/idle', 'valenna_execution_wave/idle', 'valenna_cutting_wind/idle', 'valenna_elephant_wind/idle',
        'valenna_companion_sweep/idle', 'valenna_execution_sweep/idle', 'valenna_execution_companion/idle', 'valenna_twin_thrust/idle',
        'valenna_attack_sweep/idle', 'valenna_attack_companion/idle', 'valenna_peak_sweep/idle',
        'valenna_aim_charge/idle', 'valenna_gun_wake/idle', 'valenna_shot/idle',
        'valenna_finish_pierce/idle', 'valenna_long_thrust/idle',
        'valenna_impact_fx/idle', 'valenna_eye_glint/idle',
        'valenna_sheath_glint/idle', 'valenna_parry_fx/idle', 'valenna_foreseen_mark/idle', 'valenna_hunt_marker/idle',
        'valenna_pose_echoes', 'valenna_vfx', 'lucio_pose_echoes') {
        $assets = @(Get-ChildItem -LiteralPath (Join-Path $effectDir $folder) -File -Filter '*.png')
        if (!$assets.Count) { throw "请先生成演出贴图 $folder" }
        $arguments += @($assets | Where-Object BaseName -notin 'valenna_stagger_badge','valenna_stagger_nib','valenna_tremor_burst_icon','valenna_scorch_burst_icon' | ForEach-Object { "-resource:$($_.FullName),ValennaBattle.Art.$($_.Name)" })
    }
    $peak = @(Get-ChildItem -LiteralPath (Join-Path $effectDir 'valenna_peak_sweep/idle') -File -Filter '*.png' | Sort-Object Name)
    $tail = @(Get-ChildItem -LiteralPath (Join-Path $effectDir 'valenna_arc_preview/idle') -File -Filter '*.png' | Sort-Object Name |
        Select-Object -Skip $peak.Count)
    $lucioSequences = @(
        @{ Key = 'blade'; Files = $peak + $tail; OpacityReduction = 0.68 }
        foreach ($sheet in @(
            @{ Key = 'companion'; Folder = 'valenna_companion_sweep'; OpacityReduction = 0.56 },
            @{ Key = 'wind'; Folder = 'valenna_cutting_wind'; OpacityReduction = 0.56 },
            @{ Key = 'wake'; Folder = 'valenna_gun_wake'; OpacityReduction = 0.52 },
            @{ Key = 'shot'; Folder = 'valenna_shot'; OpacityReduction = 0.48 }
        )) {
            $frames = @(Get-ChildItem -LiteralPath (Join-Path $effectDir "$($sheet.Folder)/idle") -File -Filter '*.png' | Sort-Object Name)
            @{ Key = $sheet.Key; Files = $frames; OpacityReduction = $sheet.OpacityReduction }
        }
    )
    foreach ($sequence in $lucioSequences) {
        for ($frame = 0; $frame -lt $sequence.Files.Count; $frame++) {
            $key = 'valenna_lucio_{0}_{1:D2}.png' -f $sequence.Key, $frame
            $artFile = Join-Path $stage $key
            $lucioArt.Add($artFile)
            Write-LucioArt $sequence.Files[$frame].FullName $artFile $sequence.OpacityReduction
            $arguments += "-resource:$artFile,ValennaBattle.Art.$key"
        }
    }
    [IO.File]::WriteAllLines($response, @($arguments | ForEach-Object { '"' + $_ + '"' }), [Text.UTF8Encoding]::new($false))
    & (Join-Path $sdk 'dotnet.exe') $compiler "@$response"
    if ($LASTEXITCODE -ne 0) { throw "瓦伦希娜插件编译失败，退出码 $LASTEXITCODE" }

    $identity = [Reflection.AssemblyName]::GetAssemblyName($dll)
    if ($identity.Name -ne 'ValennaBattle') { throw '程序集名称错误' }
    $expected = (Get-FileHash -LiteralPath $dll).Hash
    $replacing = [IO.File]::Exists($destination)
    if ($replacing) {
        [IO.File]::Replace($dll, $destination, $backup)
    } else {
        [IO.File]::Move($dll, $destination)
    }
    if ((Get-FileHash -LiteralPath $destination).Hash -ne $expected) {
        if ($replacing) { [IO.File]::Copy($backup, $destination, $true) }
        throw '编译产物校验失败'
    }
    if ($replacing) { [IO.File]::Delete($backup) }
    Write-Output $destination
}
finally {
    foreach ($file in $response, $dll, $itemIndex) { [IO.File]::Delete($file) }
    foreach ($file in $lucioArt) { [IO.File]::Delete($file) }
    if (-not [IO.File]::Exists($backup)) { [IO.Directory]::Delete($stage) }
}
