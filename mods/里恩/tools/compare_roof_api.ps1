param(
 [string]$GameData='E:/SteamLibrary/steamapps/common/Depersonalization/Depersonalization-Release_Data',
 [string]$Workshop='E:/SteamLibrary/steamapps/workshop/content/1477070',
 [string[]]$Plugins,
 [string]$OutputFile
)
# 只读元数据，对照安装在本机的程序集。不执行插件、不启动游戏。
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$mods=Split-Path -Parent $root
if(!$Plugins){$Plugins=@("$root/plugins/RienPartner.dll","$mods/巴士战斗框架/plugins/BusCombat.dll","$mods/多行动槽/plugins/DuoActionSlot.dll")}
[void][Reflection.Assembly]::LoadFrom("$Workshop/2925170762/BepInEx/core/Mono.Cecil.dll")
$old="$Workshop/2925170762/BepInEx/DumpedAssemblies/Depersonalization-Release/Assembly-CSharp.dll"
$pc="$GameData/StreamingAssets/HotfixBaseline/pc"
function Read-ModuleFile($file){[Mono.Cecil.AssemblyDefinition]::ReadAssembly([IO.Path]::GetFullPath($file)).MainModule}
$before=Read-ModuleFile $old
$after=@(foreach($file in 'Project.Scripts.Runtime.dll.bytes','Assembly-CSharp.dll.bytes','Project.Data.Runtime.dll.bytes','Project.ES3.Generated.dll.bytes'){
 if(Test-Path -LiteralPath "$pc/$file"){Read-ModuleFile "$pc/$file"}
})
if(!$after.Count){throw '未找到当前主程序基线'}
function Find-GameType([string]$type){
 foreach($lib in $after){
    $def=$lib.GetType($type)
    if($def){return $def}
 }
}
function Get-Replacement($type,$name){
 if(!$type){return '类型缺失'}
 $list=@($type.Methods|Where-Object Name -ceq $name|ForEach-Object FullName)
 $list+=@($type.Fields|Where-Object Name -ceq $name|ForEach-Object FullName)
 if(!$list){return '无同名成员'}
 return ($list -join ' / ')
}
$report=foreach($file in $Plugins){
 $lib=Read-ModuleFile $file
 $fails=@();$same=0;$moved=0;$types=@();$patches=0;$hooks=@()
 foreach($ref in $lib.GetTypeReferences()){
    if($ref.Scope.Name -ne 'Assembly-CSharp'){continue}
    $target=Find-GameType $ref.FullName
    if(!$target){$types+=$ref.FullName}
    elseif($target.Module.Name -ne 'Assembly-CSharp.dll'){$moved++}
 }
 foreach($member in $lib.GetMemberReferences()){
    if($member.DeclaringType.Scope.Name -ne 'Assembly-CSharp'){continue}
    $owner=$member.DeclaringType.GetElementType().FullName
    $prior=$before.GetType($owner)
    $target=Find-GameType $owner
    $oldSignature=$member.FullName.Replace($member.DeclaringType.FullName+'::',$owner+'::')
    $kind=if($member -is [Mono.Cecil.FieldReference]){'Fields'}else{'Methods'}
    if(!$prior -or $oldSignature -cnotin $prior.$kind.FullName){continue}
    if($target -and $oldSignature -cin $target.$kind.FullName){$same++;continue}
    $fails+=[ordered]@{original=$oldSignature;now=(Get-Replacement $target $member.Name)}
 }
 # 声明式 Harmony 目标。动态 TargetMethod(s)、反射、异步 IL 和其他依赖需另外核对。
 foreach($type in $lib.GetTypes()){
    foreach($attr in $type.CustomAttributes){
        if($attr.AttributeType.FullName -ne 'HarmonyLib.HarmonyPatch'){continue}
        $params=$attr.ConstructorArguments
        if($params.Count -lt 2 -or $params[0].Type.FullName -ne 'System.Type' -or $params[1].Type.FullName -ne 'System.String'){continue}
        $name=$params[1].Value
        $owner=$params[0].Value.FullName
        if($params[0].Value.Scope.Name -ne 'Assembly-CSharp'){continue}
        $prior=$before.GetType($owner)
        $target=Find-GameType $owner
        $sig=$null
        if($params.Count -gt 2){
          if($params[2].Type.FullName -eq 'HarmonyLib.MethodType'){
            if($params[2].Value -eq 1){$name='get_'+$name}
            if($params[2].Value -eq 2){$name='set_'+$name}
          }
          if($params[2].Type.FullName -eq 'System.Type[]'){$sig=($params[2].Value|ForEach-Object {$_.Value.FullName}) -join ','}
        }
        $choices=@($prior.Methods|Where-Object {$_.Name -ceq $name -and ($null -eq $sig -or ($_.Parameters.ParameterType.FullName -join ',') -ceq $sig)})
        $patches++
        $reason=if($choices.Count -ne 1){'旧版需人工确认'}elseif(!$target -or $choices[0].FullName -cnotin $target.Methods.FullName){'接口变化'}elseif($null -eq $sig -and @($target.Methods|Where-Object Name -ceq $name).Count -gt 1){'新增重载'}
        if($reason){$hooks+=[ordered]@{patch=$type.FullName;reason=$reason;original=if($choices.Count){$choices.FullName -join ' / '}else{$owner+'::'+$name};now=(Get-Replacement $target $name)}}
    }
 }
 [ordered]@{plugin=$lib.Name;relocatedTypes=$moved;missingTypes=$types;matchedMembers=$same;changedMembers=$fails;checkedHooks=$patches;hookIssues=$hooks}
 $lib.Dispose()
}
if($OutputFile){[io.file]::WriteAllText($OutputFile,($report|ConvertTo-Json -AsArray -Depth 8))}
foreach($row in $report){
 "$($row.plugin) 类型迁移 $($row.relocatedTypes)，未找到 $($row.missingTypes.Count)。旧版直接引用匹配 $($row.matchedMembers)，变化 $($row.changedMembers.Count)。声明挂钩 $($row.checkedHooks)，待查 $($row.hookIssues.Count)"
}
$before.Dispose()
foreach($lib in $after){$lib.Dispose()}
