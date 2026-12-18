#Requires -Version 7.2
# 正式版接口回归。仅写各模组 temp，无游戏启动、部署和发布操作。
param(
    [string]$Game='E:/SteamLibrary/steamapps/common/Depersonalization',
    [string]$Core='E:/SteamLibrary/steamapps/workshop/content/1477070/2925170762/BepInEx/core',
    [string]$UnityApi=$env:DEP_UNITY_API,
    [switch]$ReuseBuild,
    [switch]$PreparePackages,
    [string]$HotfixRoot
)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=$OutputEncoding=[Text.UTF8Encoding]::new($false)
[Diagnostics.Process]::GetCurrentProcess().PriorityClass='BelowNormal'
$env:DOTNET_PROCESSOR_COUNT='1'
$repo=Split-Path -Parent $PSScriptRoot
$hot=& "$repo/mods/巴士战斗框架/IL2CPP/Resolve-GameCode.ps1" -Game $Game -HotfixRoot $HotfixRoot
$gameAssemblies=@{}
foreach($n in 'Project.Scripts.Runtime','Project.Data.Runtime','Project.ES3.Generated','Assembly-CSharp','RTSLTypeModel'){
    $gameAssemblies[$n]=(Get-FileHash -LiteralPath "$hot/$n.dll.bytes").Hash
}
$hash=$gameAssemblies['Project.Scripts.Runtime']
"本次回归使用游戏代码 $hot"
$names=[ordered]@{
    '巴士战斗框架'='BusCombat'
    '多行动槽'='DuoActionSlot'
    '可视化攻击目标'='AttackTargetVisualizer'
    '自定义心'='XinEditor'
    '跑团伙伴'='TableCompanions'
    '自定义播放战斗背景和BGM'='CustomBattleBg'
    'boss战 瓦伦希娜'='ValennaBattle'
    '里恩'='RienPartner'
}
$built=@{}
foreach($name in $names.Keys){
    if(!$ReuseBuild){
        & "$PSScriptRoot/Test-CurrentMod.ps1" -Mod $name -Game $Game -Core $Core -UnityApi $UnityApi -HotfixRoot $HotfixRoot
        if($LASTEXITCODE){throw "$name 编译失败"}
    }
    $mod="$repo/mods/$name"
    $dir="$mod/temp/可直接删除/正式版接口检查"
    $file="$dir/$($names[$name]).dll"
    $proof=Get-Content -LiteralPath "$dir/编译依据.json" -Raw -Encoding utf8|ConvertFrom-Json -AsHashtable
    if($proof.Game -ne $hash -or $proof.Binary -ne (Get-FileHash -LiteralPath $file).Hash){throw "$name 游戏或编译产物已改变，请重编译"}
    foreach($n in $gameAssemblies.Keys){
        if(!$proof.GameAssemblies -or $proof.GameAssemblies[$n] -ne $gameAssemblies[$n]){throw "$name 引用的 $n 已改变，请重编译"}
    }
    foreach($path in $proof.Source.Keys){
        if($proof.Source[$path] -ne (Get-FileHash -LiteralPath "$repo/$path").Hash){throw "$path 需要重编译"}
    }
    foreach($f in Get-ChildItem -LiteralPath "$mod/src" -Filter '*.cs' -File){
        if(!$proof.Source.Contains([IO.Path]::GetRelativePath($repo,$f.FullName))){throw "$name 新增了源文件，请重编译"}
    }
    foreach($dependency in $proof.Dependencies.Keys){
        if($built[$dependency] -ne $proof.Dependencies[$dependency]){throw "$name 的依赖 $dependency 已更新，请重编译"}
    }
    $built[$name]=$proof.Binary
}
& "$PSScriptRoot/Test-CurrentHooks.ps1" -Game $Game -Core $Core -HotfixRoot $HotfixRoot -UnityApi $UnityApi
if($LASTEXITCODE){throw '声明式补丁未通过'}
$flowArgs=if($HotfixRoot){@('-HotfixRoot',$HotfixRoot)}
& "$PSHOME/pwsh.exe" -NoProfile -File "$PSScriptRoot/Test-CurrentFlow.ps1" -Game $Game -Core $Core @flowArgs
if($LASTEXITCODE){throw '内部调用或隔离测试未通过'}
$resolver=[Mono.Cecil.DefaultAssemblyResolver]::new()
$reader=[Mono.Cecil.ReaderParameters]::new()
$reader.AssemblyResolver=$resolver
$register=$resolver.GetType().GetMethod('RegisterAssembly',[Reflection.BindingFlags]'Instance,NonPublic,Public')
$managed=& "$repo/mods/巴士战斗框架/IL2CPP/Resolve-GameReferences.ps1" -Game $Game -UnityApi $UnityApi
try{
$resolver.AddSearchDirectory($Core)
$resolver.AddSearchDirectory($managed)
foreach($name in $names.Keys){$resolver.AddSearchDirectory("$repo/mods/$name/temp/可直接删除/正式版接口检查")}
# 默认解析器按 .dll 查找。只在本进程登记游戏自带的 .dll.bytes，避免向游戏目录写副本。
foreach($lib in Get-ChildItem -LiteralPath $hot -File -Filter '*.dll.bytes'){
    $module=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($lib.FullName,$reader)
    $register.Invoke($resolver,@($module))
}
# 资源沿用本地成品。新功能若还没打入原成品，必须先补齐对应资源，再核对内容。
foreach($name in $names.Keys){
    $mod="$repo/mods/$name"
    $dir="$mod/temp/可直接删除/正式版接口检查"
    $dll=$names[$name]+'.dll'
    $original=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$mod/plugins/$dll")
    $assembly=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$dir/$dll",$reader)
    try{
        if($original.Name.Name -ne $assembly.Name.Name){throw "$name 原有成品名称不匹配"}
        $resources=$original.MainModule.Resources
        if($name -eq '里恩' -and 'Rien.ItemKeys.json' -notin $resources.Name){throw '里恩成品缺失道具索引'}
        "$name 原有嵌入资源 $($resources.Count) 项"
        if(!$PreparePackages){continue}
        if($assembly.MainModule.Resources.Count){throw "$name 重复嵌入资源"}
        $output="$dir/离线资源验证-$([Guid]::NewGuid().ToString('N'))"
        [void][IO.Directory]::CreateDirectory($output)
        foreach($entry in $resources){
            if($entry.ResourceType -ne 'Embedded'){throw "无法移植外链资源 $($entry.Name)"}
            $assembly.MainModule.Resources.Add($entry)
        }
        $assembly.Write("$output/$dll")
        $result=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$output/$dll")
        try{
            if($result.MainModule.Resources.Count -ne $resources.Count){throw "$name 资源计数不符"}
            for($i=0;$i -lt $resources.Count;$i++){
                $from=$resources[$i]
                $to=$result.MainModule.Resources[$i]
                $oldStream=$from.GetResourceStream()
                $newStream=$to.GetResourceStream()
                try{
                    if($from.Name -cne $to.Name -or (Get-FileHash -InputStream $oldStream).Hash -ne (Get-FileHash -InputStream $newStream).Hash){
                        throw "$name 资源不一致 $($from.Name)"
                    }
                }finally{$oldStream.Dispose();$newStream.Dispose()}
            }
            "$name 完成离线资源校验 $output"
        }finally{$result.Dispose()}
    }finally{$assembly.Dispose();$original.Dispose()}
}
 }finally{$resolver.Dispose()}
'静态核验结束。没有启动游戏或安装任何插件。'
