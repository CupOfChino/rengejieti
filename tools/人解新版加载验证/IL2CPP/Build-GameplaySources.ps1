#Requires -Version 7.2
# 从最近一次成功接口检查的源码副本编译游戏侧模块。仅写 Work，不安装，不执行游戏代码。
param(
    [Parameter(Mandatory)][string]$Game,
    [Parameter(Mandatory)][string]$Overlay,
    [Parameter(Mandatory)][string]$Work,
    [Parameter(Mandatory)][string]$Bridge,
    # 传入时在 Work 内生成经过校验的八个同名 .assets，和代码一起部署到测试目录的 BusLocal。
    [switch]$EmbedAssets,
    [switch]$WithVergil945
)
$ErrorActionPreference='Stop'
$repo=(Get-Item -LiteralPath $PSScriptRoot).Parent.Parent.Parent.FullName
$Game=(Get-Item -LiteralPath $Game).FullName
$Overlay=(Get-Item -LiteralPath $Overlay).FullName
$Bridge=(Get-Item -LiteralPath $Bridge).FullName
$Work=$ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Work)
$sdk="$repo/tools-external/dotnet"
$compiler="$sdk/sdk/8.0.425/Roslyn/bincore/csc.dll"
$standard="$sdk/packs/NETStandard.Library.Ref/2.1.0/ref/netstandard2.1"
$managed=& "$repo/mods/巴士战斗框架/IL2CPP/Resolve-GameReferences.ps1" -Game $Game
$hot=& "$repo/mods/巴士战斗框架/IL2CPP/Resolve-GameCode.ps1" -Game $Game
$modules=[ordered]@{
    '巴士战斗框架'='BusCombat'
    '多行动槽'='DuoActionSlot'
    '可视化攻击目标'='AttackTargetVisualizer'
    '自定义心'='XinEditor'
    '跑团伙伴'='TableCompanions'
    '自定义播放战斗背景和BGM'='CustomBattleBg'
    'boss战 瓦伦希娜'='ValennaBattle'
    '里恩'='RienPartner'
}
if($WithVergil945){$modules['维吉尔']='Vergil945'}
if([Reflection.AssemblyName]::GetAssemblyName($Bridge).Name -cne 'BusCombat.GameEvents'){
    throw "Bridge 须为游戏侧 BusCombat.GameEvents.dll，当前为 $Bridge"
}

# 不继承旧 rsp 中的任何引用、输出、响应文件或编译器插件。Managed 使用本游戏的 Unity 模块，
# IL2CPP 裁剪过的基础库改用 SDK 参考程序集，五个游戏程序集使用当前已生效的整套代码。
$legacy='^(?:0Harmony\w*|Harmony(?:Lib|XInterop)?|BepInEx(?:\..+)?|MonoMod(?:\..+)?|Mono\.Cecil(?:\..+)?|Il2CppInterop(?:\..+)?)$'
$refs=@{}
foreach($folder in $managed,$standard){
    foreach($file in Get-ChildItem -LiteralPath $folder -File -Filter '*.dll'){
        if($file.BaseName -match $legacy -or $file.BaseName -in $modules.Values -or $file.BaseName -eq 'BusCombat.GameEvents'){continue}
        $refs[$file.BaseName]=$file.FullName
    }
}
$gameHashes=@{}
foreach($name in 'Project.Scripts.Runtime','Project.Data.Runtime','Project.ES3.Generated','Assembly-CSharp','RTSLTypeModel'){
    $refs[$name]="$hot/$name.dll.bytes"
    $gameHashes[$name]=(Get-FileHash -LiteralPath $refs[$name]).Hash
}
$refs['BusCombat.GameEvents']=$Bridge
# Unity 的图片 API 将 ReadOnlySpan 放在 mscorlib，SDK 门面库无法解析该重载。
# 与接口检查共用编译引用，只取标准库，绝不复制到游戏。
$apiRoot=$env:DEP_UNITY_API
if(!$apiRoot -and (Test-Path -LiteralPath "$managed/netstandard.dll")){$apiRoot=$managed}
if(!$apiRoot){
    $paths=Join-Path (Split-Path -Parent $Game) '*/*_Data/Managed/netstandard.dll'
    $candidate=Get-ChildItem -Path $paths -File -ErrorAction SilentlyContinue | Where-Object {
        $_.Length -lt 120000 -and [Reflection.AssemblyName]::GetAssemblyName($_.FullName).Version -eq [Version]'2.1.0.0' -and
        (Test-Path -LiteralPath "$($_.DirectoryName)/UnityEngine.CoreModule.dll")
    } | Select-Object -First 1
    if($candidate){$apiRoot=$candidate.DirectoryName}
}
if(!$apiRoot){throw '请设置 DEP_UNITY_API 到 Unity Mono 2.1 标准库参考目录'}
foreach($file in Get-ChildItem -LiteralPath $apiRoot -File -Filter '*.dll'){
    if($file.BaseName -match '^(mscorlib|netstandard|System(\..*)?)$'){$refs[$file.BaseName]=$file.FullName}
}

function Get-GameplaySourceSet([string]$mod){
    $id=$modules[$mod]
    if($id -eq 'Vergil945'){
        # 新模组直接面向游戏侧接口，无旧版 DLL、转换阶段或 BepInEx 编译依据。
        $stage="$repo/mods/$mod/src"
        $sources=@((Get-Item "$repo/tools/CurrentGame.cs").FullName)
        $sources+=@(Get-ChildItem -LiteralPath $stage -File -Filter '*.cs' | Sort-Object Name | ForEach-Object FullName)
        $sources+=@(& "$repo/tools/shared/GuideShin.ps1" | ForEach-Object FullName)
        $defines=[Collections.Generic.List[string]]::new()
        $defines.Add('-define:DEP_CURRENT')
        $defines.Add('-define:BUS_GUIDE_SHIN')
        return [pscustomobject]@{Id=$id;Stage=$stage;Defines=$defines;Sources=$sources;Dependencies=@('巴士战斗框架')}
    }
    $job="$repo/mods/$mod/temp/可直接删除/正式版接口检查"
    $proof=Get-Content -LiteralPath "$job/编译依据.json" -Raw -Encoding utf8 | ConvertFrom-Json -AsHashtable
    if($proof.Mod -cne $mod -or !$proof.Binary){throw "$mod 缺少有效的编译依据"}
    foreach($assembly in $gameHashes.Keys){
        if(!$proof.GameAssemblies -or $gameHashes[$assembly] -ne $proof.GameAssemblies[$assembly]){
            throw "$mod 的 $assembly 已变更，请重新运行 Test-CurrentMod.ps1"
        }
    }

    # 最新目录可能是失败编译。只用与成功记录同一二进制指纹的源码目录。
    $stage=$null
    foreach($dir in Get-ChildItem -LiteralPath $job -Directory | Where-Object Name -Match '^[0-9a-f]{32}$' | Sort-Object LastWriteTimeUtc -Descending){
        $dll="$($dir.FullName)/$id.dll"
        if((Test-Path -LiteralPath $dll -PathType Leaf) -and
           (Test-Path -LiteralPath "$($dir.FullName)/compile.rsp" -PathType Leaf) -and
           (Get-FileHash -LiteralPath $dll).Hash -eq $proof.Binary){
            $stage=$dir.FullName
            break
        }
    }
    if(!$stage){throw "$mod 无匹配的成功源码副本，请重新运行 Test-CurrentMod.ps1"}

    $expected=@{}
    foreach($key in $proof.Source.Keys){
        if($key -like '*.cs'){$expected.Add([IO.Path]::GetFileName($key), $proof.Source[$key])}
    }
    $paths=[Collections.Generic.List[string]]::new()
    $defines=[Collections.Generic.List[string]]::new()
    foreach($line in [IO.File]::ReadLines("$stage/compile.rsp")){
        $arg=$line.Trim().Trim('"')
        if($arg -match '^[-/](?:d|define):([a-zA-Z_][\w]*(?:[,;][a-zA-Z_][\w]*)*)$'){
            $defines.Add("-define:$($Matches[1])")
        }elseif($arg -like '*.cs' -and !$arg.StartsWith('-')){
            # 转换后的源文件都在响应文件旁，按文件名重新定位，兼容相对路径和仓库搬迁。
            $leaf=[IO.Path]::GetFileName($arg)
            if(!$expected.ContainsKey($leaf)){throw "$mod 意外或重复的源文件 $leaf"}
            $path="$stage/$leaf"
            if($leaf -eq 'CurrentGame.cs'){
                $path="$repo/tools/CurrentGame.cs"
                if((Get-FileHash -LiteralPath $path).Hash -ne $expected[$leaf]){throw "$mod 的 CurrentGame.cs 已变化，请重做接口检查"}
            }
            $paths.Add((Get-Item -LiteralPath $path).FullName)
            $expected.Remove($leaf)
        }
    }
    if($expected.Count -or !$paths.Count -or '-define:DEP_CURRENT' -notin $defines){
        throw "$mod 的正式版源码集不完整 $($expected.Keys -join ', ')"
    }
    [pscustomobject]@{Id=$id; Stage=$stage; Defines=$defines; Sources=$paths; Dependencies=@($proof.Dependencies.Keys)}
}

function Convert-GameplaySource([string]$leaf,[string]$text){
    if($leaf -eq 'BusApi.cs'){
        # 镜头每帧只交给 GameEvents 驱动。保留 BusCinema 等业务明确请求的 Reset。
        foreach($pair in 'Update:Update','LateUpdate:LateUpdate','OnDisable:Reset'){
            $method,$call=$pair.Split(':')
            $pattern="(?m)^[ \t]*private\s+void\s+$method\(\)\s*=>\s*BattleInspection\.$call\(\);[ \t]*\r?\n"
            if([regex]::Matches($text,$pattern).Count -ne 1){throw "BusApi.cs 中的 $method 镜头入口已改变"}
            $text=$text -creplace $pattern,''
        }
    }else{
        # 游戏侧 FieldRef 通过索引器读写原实例字段，保留引用存取顺序和原来的字段类型。
        $text=$text -creplace '\b(SelfThreshold|RuntimeRole|Tips|CachedConfig|CounterDice\.Dice)\((batch\.Action|panel|item|buff|action|__instance)\)', '$1[$2]'
        if($leaf -eq 'RienCounter.cs'){$text=$text -creplace '\bDice\(a\)', 'Dice[a]'}
        if($leaf -eq 'RienRoofDefence.cs'){$text=$text.Replace('CounterDice.Dice(a)','CounterDice.Dice[a]')}
    }
    return $text
}

function Convert-GameplayResourceCalls([string]$leaf,[string]$text){
    # 保留调用点指定的程序集。一个模组也可以读取前置模组的资源，不能仅按资源名推断归属。
    $owner='(?<![\w.])(?<owner>typeof\(\w+\)\.Assembly|Assembly|asm)\.'
    $text=$text -creplace ($owner+'GetManifestResourceStream\('), 'global::BusCombat.Gameplay.GameplayResources.Open(${owner}, '
    $text=$text -creplace ($owner+'GetManifestResourceNames\(\)'), 'global::BusCombat.Gameplay.GameplayResources.Names(${owner})'
    if($text.Contains('GetManifestResource')){throw "$leaf 有尚未处理的资源入口，请核对调用方"}
    return $text
}

function Get-RienShowAssets([string]$output){
    # 与里恩 build_partner.ps1 共用分镜校验和分块规则。旧 DLL 不含新版底片及新增光效。
    $rien="$repo/mods/里恩"
    $source="$rien/resource/战斗/演出"
    & py -3.11 -B -X utf8 "$rien/tools/pack_film.py" $output | Out-Host
    if($LASTEXITCODE){throw '里恩高清分镜校验或分块失败'}
    foreach($slot in 8,9,10,11,13,14){
        if(!(Test-Path -LiteralPath "$source/light-$slot.png" -PathType Leaf)){throw "里恩缺少光效 light-$slot.png"}
    }
    foreach($file in Get-ChildItem -LiteralPath $source -File | Sort-Object Name){
        if($file.Name -cnotmatch '^(\d+\.bin|ready-(open|mask)\.frames|sequence\.json|[\w-]+\.png)$'){throw "演出目录出现未识别文件 $file"}
        $path=Join-Path $output $file.Name
        if(!(Test-Path -LiteralPath $path -PathType Leaf)){$path=$file.FullName}
        @{Name="Rien.Show.$($file.Name)";ResourceType='Embedded';Path=$path}
    }
    foreach($chunk in Get-ChildItem -LiteralPath $output -File -Filter '*.part' | Sort-Object Name){
        @{Name="Rien.Show.$($chunk.Name)";ResourceType='Embedded';Path=$chunk.FullName}
    }
}
function Open-GameplayAsset($id,$asset){
    if($asset -is [hashtable]){return [IO.File]::OpenRead($asset.Path)}
    if($id -eq 'BusCombat' -and $asset.Name -ceq 'BusCombat.localization.json'){
        return [IO.File]::OpenRead("$repo/mods/巴士战斗框架/resource/status/localization.json")
    }
    if($id -eq 'CustomBattleBg' -and $asset.Name -ceq 'CustomBattleBg.Status.localization.json'){
        return [IO.File]::OpenRead("$repo/mods/自定义播放战斗背景和BGM/resource/status/localization.json")
    }
    # 正式版从当前工程打包终局，旧插件只提供资源名和其他未改动的原料。
    if($id -eq 'ValennaBattle'){
        $folder="$repo/mods/boss战 瓦伦希娜"
        if($asset.Name -ceq 'ValennaBattle.Localization.json'){return [IO.File]::OpenRead("$folder/resource/localization.json")}
        if($asset.Name -ceq 'ValennaBattle.ItemKeys.json'){
            $keys=[ordered]@{}
            foreach($file in Get-ChildItem -LiteralPath "$folder/Project_Depersonal/Assets/Resources/Config/Game/Item" -Filter '*.txt' -File | Sort-Object Name){
                $raw=Get-Content -LiteralPath $file.FullName -Raw
                $item=($raw -replace '(?m)^(\s*)(\d+)(?=\s*:)', '$1"$2"' | ConvertFrom-Json -AsHashtable).Data.value
                if([string]$item.ItemId -ne $file.BaseName){throw "物品编号不符 $file"}
                if(!$item.UniqueKey){continue}
                if($keys.Values -ccontains $item.UniqueKey){throw "重复物品键 $($item.UniqueKey)"}
                $keys[$file.BaseName]=$item.UniqueKey
            }
            return [IO.MemoryStream]::new([Text.Encoding]::UTF8.GetBytes((ConvertTo-Json -InputObject $keys -Compress)))
        }
    }
    if($id -eq "RienPartner"){
        $roof=Join-Path $repo "mods/里恩/resource/屋顶"
        if($asset.Name -ceq "Rien.Cinema.finale"){return [IO.File]::OpenRead("$roof/终局.js")}
        if($asset.Name -cmatch "^Rien\.Cinema\.end\.([^/\\]+\.png)$"){
            return [IO.File]::OpenRead("$roof/终局/$($Matches[1])")
        }
    }
    return $asset.GetResourceStream()
}
function Copy-GameplayAssets($module,[string]$original,[string]$outFile){
    # 每个模块独立成包。沿用里恩的 UTF-8 名称、Int32 字节数、原始内容格式。
    $source=$cecilAssembly::ReadAssembly($original)
    try{
        $id=$module.Name.Name
        if($source.Name.Name -cne $id){throw "$original 与目标程序集名称不匹配"}
        $assets=$source.MainModule.Resources
        if($id -eq 'RienPartner'){
            # 保留独立人物、心焰和解锁图标。主分镜及其旧分块必须整组替换。
            $assets=@($assets | Where-Object {
                $_.Name -cnotmatch '^Rien\.Show\.' -or $_.Name -cmatch '^Rien\.Show\.(poses\.|heart\d+\.png$|unlock\d+\.png$)'
            }) + @(Get-RienShowAssets (Join-Path (Split-Path $outFile) 'rien-film'))
        }
        if($id -eq 'BusCombat' -and 'BusCombat.localization.json' -cnotin $assets.Name){throw '框架缺少公共状态词库入口'}
        if($id -eq 'CustomBattleBg' -and 'CustomBattleBg.Status.localization.json' -cnotin $assets.Name){throw '自定义背景缺少旧状态词库入口'}
        if($module.MainModule.Resources.Count){throw "待写入的程序集已包含资源 $outFile"}
        if($id -eq 'RienPartner' -and 'Rien.ItemKeys.json' -notin $assets.Name){throw '里恩缺少道具索引'}
        $pack=[IO.Path]::ChangeExtension($outFile,'.assets')
        $names=[Collections.Generic.HashSet[string]]::new([StringComparer]::Ordinal)
        $writer=[IO.BinaryWriter]::new([IO.File]::Open($pack,[IO.FileMode]::CreateNew))
        try{
            foreach($asset in $assets){
                if($asset.ResourceType -ne 'Embedded'){throw "$id 不支持外链资源 $($asset.Name)"}
                if(!$asset.Name -or !$names.Add($asset.Name)){throw "$id 资源名为空或重复 $($asset.Name)"}
                $stream=Open-GameplayAsset $id $asset
                try{
                    $writer.Write([string]$asset.Name)
                    $writer.Write([int]$stream.Length)
                    $stream.CopyTo($writer.BaseStream)
                }finally{$stream.Dispose()}
            }
        }finally{$writer.Dispose()}

        # 重新读回磁盘内容。逐项校验 SHA-256，校验包时不再整份分配贴图或音频。
        $buffer=[byte[]]::new(131072)
        $readerPack=[IO.BinaryReader]::new([IO.File]::OpenRead($pack))
        try{
            $hash=[Security.Cryptography.IncrementalHash]::CreateHash([Security.Cryptography.HashAlgorithmName]::SHA256)
            try{
                foreach($asset in $assets){
                    if(![StringComparer]::Ordinal.Equals($readerPack.ReadString(),$asset.Name)){throw "$id 索引顺序错误"}
                    $remaining=$readerPack.ReadInt32()
                    $stream=Open-GameplayAsset $id $asset
                    try{
                        if($remaining -ne $stream.Length){throw "$id 资源长度错误 $($asset.Name)"}
                        $expected=(Get-FileHash -InputStream $stream -Algorithm SHA256).Hash
                    }finally{$stream.Dispose()}
                    while($remaining -gt 0){
                        $read=$readerPack.BaseStream.Read($buffer,0,[Math]::Min($buffer.Length,$remaining))
                        if($read -le 0){throw "$id 资源被截断 $($asset.Name)"}
                        $hash.AppendData($buffer,0,$read)
                        $remaining-=$read
                    }
                    if([Convert]::ToHexString($hash.GetHashAndReset()) -cne $expected){throw "$id 资源内容错误 $($asset.Name)"}
                }
                if($readerPack.BaseStream.Position -ne $readerPack.BaseStream.Length){throw "$id 资源尾部数据异常"}
            }finally{$hash.Dispose()}
        }finally{$readerPack.Dispose()}
        Write-Host "$id.assets 已核对 $($assets.Count) 项"
        return $assets.Count
    }finally{$source.Dispose()}
}

# 只在主机构建进程用 Overlay 的 Cecil 看元数据，不把它放进游戏侧引用。
$context=[Runtime.Loader.AssemblyLoadContext]::new("BusMetadata-$([guid]::NewGuid())",$true)
$cecil=$context.LoadFromAssemblyPath((Get-Item -LiteralPath "$Overlay/BepInEx/core/Mono.Cecil.dll").FullName)
$cecilAssembly=$cecil.GetType('Mono.Cecil.AssemblyDefinition',$true)
$resolverType=$cecil.GetType('Mono.Cecil.DefaultAssemblyResolver',$true)
$readerType=$cecil.GetType('Mono.Cecil.ReaderParameters',$true)
$resolver=$resolverType::new()
$reader=$readerType::new()
$reader.AssemblyResolver=$resolver
$register=$resolverType.GetMethod('RegisterAssembly',[Reflection.BindingFlags]'Instance,NonPublic,Public')
$mutex=[Threading.Mutex]::new($false,'Local\Depersonalization_Current_API_Check')
$owned=$false
$priorCount=$env:DOTNET_PROCESSOR_COUNT
$process=[Diagnostics.Process]::GetCurrentProcess()
$priority=$process.PriorityClass
try{
    $env:DOTNET_PROCESSOR_COUNT='1'
    if($priority -notin 'Idle','BelowNormal'){$process.PriorityClass='BelowNormal'}
    try{$owned=$mutex.WaitOne(600000)}catch [Threading.AbandonedMutexException]{$owned=$true}
    if(!$owned){throw '其他模组仍在编译'}
    $plans=[ordered]@{}
    foreach($mod in $modules.Keys){
        $id=$modules[$mod]
        foreach($file in "$Work/$id.dll","$Work/$id.rsp","$Work/$id.log","$Work/$id.assets"){
            if(Test-Path -LiteralPath $file){throw "已有 $file，请使用新的构建目录"}
        }
        $plan=Get-GameplaySourceSet $mod
        foreach($dependency in $plan.Dependencies){
            if(!$plans.Contains($dependency)){throw "$mod 引用了不存在或尚未编译的前置 $dependency"}
        }
        if($EmbedAssets -and $id -ne 'Vergil945' -and !(Test-Path -LiteralPath "$repo/mods/$mod/plugins/$id.dll" -PathType Leaf)){throw "$mod 缺少原始资源 DLL"}
        $plans[$mod]=$plan
    }
    [void][IO.Directory]::CreateDirectory($Work)
    $assetCount=0
    foreach($dir in $resolver.GetSearchDirectories()){$resolver.RemoveSearchDirectory($dir)}
    foreach($dir in $Work,(Split-Path -Parent $Bridge),$standard,$managed){$resolver.AddSearchDirectory($dir)}
    foreach($key in $gameHashes.Keys){
        $module=$cecilAssembly::ReadAssembly($refs[$key],$reader)
        [void]$register.Invoke($resolver,@($module))
    }
    $encoding=[Text.UTF8Encoding]::new($false)
    $common=@('-nologo','-nostdlib+','-langversion:latest','-target:library','-optimize+','-deterministic+','-unsafe+','-parallel-','-define:BUS_GAMEPLAY')
    $common+=@($refs.Values|Sort-Object|ForEach-Object {"-r:$_"})
    foreach($mod in $plans.Keys){
        $plan=$plans[$mod]
        $id=$plan.Id
        $out="$Work/$id.dll"
        $rsp="$Work/$id.rsp"
        $options=$common+@("-out:$out")+$plan.Defines.ToArray()
        foreach($dep in $plan.Dependencies){
            $dependency="$Work/$($modules[$dep]).dll"
            if(!(Test-Path -LiteralPath $dependency -PathType Leaf)){throw "$mod 缺少新编译的 $dependency"}
            $options+="-r:$dependency"
        }
        foreach($inputFile in $plan.Sources){
            $leaf=[IO.Path]::GetFileName($inputFile)
            $text=[IO.File]::ReadAllText($inputFile)
            $convert=$id -eq 'RienPartner' -or $leaf -in 'BusApi.cs','LucioGuard.cs','RienFuriosoPage.cs','RienGear.cs',
                        'StatusDamageUp.cs','RienCounter.cs','RienActions.cs','RienRolls.cs','RienRoofDefence.cs'
            if($convert -or $text.Contains('GetManifestResource') -or $text.Contains('.Assembly.Location')){
                # HybridCLR 从字节装载程序集。与 Info.Location 共用实际条目路径，兼容开发版和工坊版。
                $text=$text -creplace 'typeof\((\w+)\)\.Assembly\.Location','global::BusCombat.Gameplay.LegacyHost.Location(typeof($1).Assembly)'
                if($convert){$text=Convert-GameplaySource $leaf $text}
                $text=Convert-GameplayResourceCalls $leaf $text
                $inputFile="$Work/sources/$id/$leaf"
                [void][IO.Directory]::CreateDirectory("$Work/sources/$id")
                [IO.File]::WriteAllText($inputFile,$text,$encoding)
            }
            $options+=$inputFile
        }
        [IO.File]::WriteAllLines($rsp,[string[]]($options|ForEach-Object {'"'+$_+'"'}),$encoding)
        Write-Host "$mod 编译 $($plan.Sources.Count) 个源文件，来源 $($plan.Stage)"
        $log=@(& "$sdk/dotnet.exe" $compiler "@$rsp" 2>&1|ForEach-Object {$_.ToString()})
        $code=$LASTEXITCODE
        [IO.File]::WriteAllLines("$Work/$id.log",[string[]]$log,$encoding)
        if($code){
            $log|Select-Object -First 20|Out-Host
            throw "$mod 编译失败，请检查 $Work/$id.log"
        }
        $module=$cecilAssembly::ReadAssembly($out,$reader)
        try{
            if($module.Name.Name -cne $id){throw "编译后的程序集名称与预期不符 $id"}
            foreach($link in $module.MainModule.AssemblyReferences){
                if($link.Name -match $legacy){throw "$mod 仍依赖旧插件接口 $($link.Name)"}
            }
            if($EmbedAssets){
                if($id -eq 'Vergil945'){
                    # 全部素材走条目相对路径。宿主的空资源包与零嵌入项模组格式相同。
                    if($module.MainModule.Resources.Count){throw '维吉尔新增了嵌入资源，请核对资源包'}
                    [IO.File]::WriteAllBytes("$Work/$id.assets",[byte[]]@())
                }else{$assetCount+=(Copy-GameplayAssets $module "$repo/mods/$mod/plugins/$id.dll" $out)}
            }
        }finally{$module.Dispose()}
    }
    if($EmbedAssets){Write-Host "$($plans.Count) 个独立素材包已核对 $assetCount 项原始资源"}
    Write-Host "$($plans.Count) 个游戏侧程序集已生成至 $Work"
}finally{
    if($owned){[void]$mutex.ReleaseMutex()}
    $mutex.Dispose()
    $resolver.Dispose()
    $context.Unload()
    $env:DOTNET_PROCESSOR_COUNT=$priorCount
    if($process.PriorityClass -ne $priority){$process.PriorityClass=$priority}
}
