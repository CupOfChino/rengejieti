#Requires -Version 7.2
# 仅读取本地元数据。不会把游戏程序集或生成的探针装入进程。
param(
    [string]$GameRoot='E:/SteamLibrary/steamapps/common/Depersonalization',
    [string]$Workshop='E:/SteamLibrary/steamapps/workshop/content/1477070',
    [string]$CecilPath,
    [switch]$AsJson
)
$ErrorActionPreference='Stop'
$baseName='Depersonalization-Release'
$data=Join-Path $GameRoot ($baseName+'_Data')
$backup=Join-Path $GameRoot ($baseName+'_BackUpThisFolder_ButDontShipItWithYourGame/Managed')
$baseline=Join-Path $data 'StreamingAssets/HotfixBaseline/pc'
$hostDir=Join-Path $Workshop '2925170762/BepInEx'
if(!$CecilPath){
    $CecilPath=Join-Path $hostDir 'core/Mono.Cecil.dll'
    if(!(Test-Path -LiteralPath $CecilPath)){
        $CecilPath=Join-Path $PSScriptRoot '../../tools-external/AssetStudioCLI/AssetStudioModCLI_net472_win32_64/Mono.Cecil.dll'
    }
}
[void][Reflection.Assembly]::LoadFrom([IO.Path]::GetFullPath($CecilPath))

function Read-ModuleMetadata([string]$Path){
    [Mono.Cecil.AssemblyDefinition]::ReadAssembly([IO.Path]::GetFullPath($Path))
}

function Test-PluginExclusion($Instructions){
    # IsSteamPlugin 为真时走直落分支，返回 false。若实现改变则留待人工判读。
    for($i=0;$i+3 -lt $Instructions.Count;$i++){
        if($Instructions[$i].Operand -is [Mono.Cecil.MethodReference] -and
           $Instructions[$i].Operand.Name -eq 'IsSteamPlugin' -and
           $Instructions[$i+1].OpCode.Name -in 'brfalse','brfalse.s' -and
           $Instructions[$i+2].OpCode.Name -eq 'ldc.i4.0' -and
           $Instructions[$i+3].OpCode.Name -eq 'ret'){return $true}
    }
    return $false
}

function Test-FormalBattleCompilation {
    $files=@("$backup/mscorlib.dll","$backup/System.dll","$backup/System.Core.dll",
        "$backup/Project.Plugins.dll","$backup/UnityEngine.CoreModule.dll","$backup/Unity.Netcode.Runtime.dll",
        "$baseline/Project.Data.Runtime.dll.bytes","$baseline/Project.Scripts.Runtime.dll.bytes")
    $refs=[Microsoft.CodeAnalysis.MetadataReference[]]@($files|ForEach-Object {
        [Microsoft.CodeAnalysis.MetadataReference]::CreateFromFile([IO.Path]::GetFullPath($_))
    })
    $code=[IO.File]::ReadAllText((Join-Path $PSScriptRoot 'FormalBattleProbe.cs'))
    $trees=[Microsoft.CodeAnalysis.SyntaxTree[]]@([Microsoft.CodeAnalysis.CSharp.CSharpSyntaxTree]::ParseText($code))
    $options=[Microsoft.CodeAnalysis.CSharp.CSharpCompilationOptions]::new([Microsoft.CodeAnalysis.OutputKind]::DynamicallyLinkedLibrary)
    $compile=[Microsoft.CodeAnalysis.CSharp.CSharpCompilation]::Create('FormalBattleProbe',$trees,$refs,$options)
    $buffer=[IO.MemoryStream]::new()
    try{
        $result=$compile.Emit($buffer)
        if(!$result.Success){throw ($result.Diagnostics -join [Environment]::NewLine)}
        $buffer.Position=0
        $probe=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($buffer)
        try{
            $names=$probe.MainModule.AssemblyReferences.Name
            if('Project.Scripts.Runtime' -notin $names -or 'Assembly-CSharp' -in $names){
                throw "探针误用了其他版本的引用 $($names -join ', ')"
            }
            $probe.MainModule.GetMemberReferences() |
                Where-Object {$_.DeclaringType.Scope.Name -eq 'Project.Scripts.Runtime'} |
                ForEach-Object FullName
        }finally{$probe.Dispose()}
    }finally{$buffer.Dispose()}
}

$report=[ordered]@{
    BuildId=$null
    Unity=(Get-Item -LiteralPath "$GameRoot/UnityPlayer.dll").VersionInfo.FileVersion
    HasIL2CPP=(Test-Path -LiteralPath "$GameRoot/GameAssembly.dll") -and
        (Test-Path -LiteralPath "$data/il2cpp_data/Metadata/global-metadata.dat")
    HasLegacyManaged=(Test-Path -LiteralPath "$data/Managed/Assembly-CSharp.dll")
    WorkshopLoaderDependencies=@()
    DoorstopTarget=$null
    RuntimeTested=$false
}
$manifest=Join-Path $GameRoot '../../appmanifest_1477070.acf'
if((Test-Path -LiteralPath $manifest) -and ([IO.File]::ReadAllText($manifest) -match '"buildid"\s+"(\d+)"')){
    $report.BuildId=$Matches[1]
}
$ini=Join-Path $GameRoot 'doorstop_config.ini'
if((Test-Path -LiteralPath $ini) -and ([IO.File]::ReadAllText($ini) -match '(?im)^targetAssembly\s*=\s*(.+)$')){
    $report.DoorstopTarget=$Matches[1].Trim()
}
$loaderPath=Join-Path $hostDir 'patchers/BepInEx.Workshop.dll'
if(Test-Path -LiteralPath $loaderPath){
    $loader=Read-ModuleMetadata $loaderPath
    try{
        $report.WorkshopLoaderDependencies=@($loader.MainModule.AssemblyReferences |
            Where-Object Name -in 'BepInEx','BepInEx.Preloader' |
            ForEach-Object {"$($_.Name) $($_.Version)"})
    }finally{$loader.Dispose()}
}
$boot=Read-ModuleMetadata "$backup/Project.Boot.AOT.dll"
try{
    $state=$boot.MainModule.GetType('ProjectX.BootAOT.HotfixBootState')
    $ctor=$state.Methods|Where-Object Name -eq '.cctor'
    $report.BootAssemblies=@($ctor.Body.Instructions |
        Where-Object {$_.OpCode.Name -eq 'ldstr' -and (Test-Path -LiteralPath "$baseline/$($_.Operand).dll.bytes")} |
        ForEach-Object Operand)
    $stage=$boot.MainModule.GetType('ProjectX.BootAOT.BootLoader').NestedTypes |
        Where-Object Name -like '<LoadHybridClrAssembliesAsync>*'
    $load=($stage.Methods | Where-Object Name -eq 'MoveNext').Body.Instructions
    $report.BootReadsOrderedList=[bool]($load | Where-Object {
        $_.Operand -is [Mono.Cecil.FieldReference] -and $_.Operand.Name -eq 'OrderedHotfixAssemblyNames'
    })
}finally{$boot.Dispose()}

$runtime=Read-ModuleMetadata "$baseline/Project.Scripts.Runtime.dll.bytes"
try{
    $main=$runtime.MainModule
    $report.RuntimeModule=$main.Name
    $report.RuntimeMvid=$main.Mvid.ToString()
    $report.BattleType=$main.GetType('Game.BattleFightContent').FullName
    $report.DirectAssemblyLoadRefs=@($main.GetMemberReferences() | Where-Object {
        $_.DeclaringType.FullName -eq 'System.Reflection.Assembly' -and $_.Name -like 'Load*'
    } | ForEach-Object FullName)
    $ugc=$main.GetType('UGCManager')
    $local=$ugc.Methods|Where-Object Name -eq 'LoadLocalWorkshopItems'
    $report.WorkshopReadsDataProject='Project_Depersonal' -in $local.Body.Instructions.Operand
    $toggle=$ugc.Methods|Where-Object Name -eq 'SetSteamModActive'
    $report.ToggleExcludesPlugin=Test-PluginExclusion $toggle.Body.Instructions
}finally{$runtime.Dispose()}
$report.BattleProbe=@(Test-FormalBattleCompilation)
if($AsJson){$report | ConvertTo-Json -Depth 6;return}
"Steam $($report.BuildId) / Unity $($report.Unity)"
"IL2CPP $($report.HasIL2CPP) / 旧运行目录 $($report.HasLegacyManaged)"
"工坊扫描器依赖 $($report.WorkshopLoaderDependencies -join '、')"
"启动时读取热更名单 $($report.BootReadsOrderedList)，本机名单为 $($report.BootAssemblies -join '、')"
"工坊识别数据工程 $($report.WorkshopReadsDataProject)，切换启用时跳过插件 $($report.ToggleExcludesPlugin)"
"新版编译探针通过，引用 $($report.RuntimeModule) 的 $($report.BattleProbe.Count) 个成员。尚未验证游戏内加载。"
