param([Parameter(Mandatory)][string]$Candidate,[Parameter(Mandatory)][string]$Dll,[string]$Game='E:/SteamLibrary/steamapps/common/Depersonalization')
$ErrorActionPreference='Stop'
$repo=(Resolve-Path -LiteralPath "$PSScriptRoot/../../..").ProviderPath
$hot=& "$repo/mods/巴士战斗框架/IL2CPP/Resolve-GameCode.ps1" -Game $Game
Add-Type -Path "$Candidate/rules/Mono.Cecil.dll"
$types=@{}
foreach($file in @("$hot/Project.Scripts.Runtime.dll.bytes","$hot/Project.Data.Runtime.dll.bytes","$hot/Assembly-CSharp.dll.bytes","$Candidate/pack/items/3854908953/Bus/BusCombat.dll.bytes")){
 $lib=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path -LiteralPath $file).ProviderPath)
 foreach($type in $lib.MainModule.Types){$types[$type.FullName]=$type}
}
$resolver=[Mono.Cecil.DefaultAssemblyResolver]::new()
$resolver.AddSearchDirectory((Resolve-Path -LiteralPath "$Candidate/api").ProviderPath)
$params=[Mono.Cecil.ReaderParameters]::new()
$params.AssemblyResolver=$resolver
$asm=[Mono.Cecil.AssemblyDefinition]::ReadAssembly((Resolve-Path -LiteralPath $Dll).ProviderPath,$params)
$count=0
foreach($t in $asm.MainModule.Types.NestedTypes){
 foreach($a in $t.CustomAttributes){
  if($a.AttributeType.Name -ne 'HarmonyPatch'){continue}
  $values=$a.ConstructorArguments
  if(!$values){throw "无法解析 $($t.Name) 的 HarmonyPatch 参数"}
  $target=$types[$values[0].Value.FullName]
  $name=$values[1].Value
  $group=@($target.Methods|Where-Object Name -ceq $name)
  if($values.Count -gt 2){
   if($values[2].Type.IsArray){
    $filter=($values[2].Value|ForEach-Object {$_.Value.FullName}) -join ','
    $group=@($group|Where-Object {($_.Parameters.ParameterType.FullName -join ',') -ceq $filter})
   }elseif($values[2].Type.Name -eq 'MethodType' -and $values[2].Value -eq 1){
    $group=@($target.Methods|Where-Object Name -ceq "get_$name")
   }
  }
  if($group.Count -ne 1){throw "$($t.FullName) 找到 $($group.Count) 个 $name"}
  $fn=$group[0]
  foreach($hook in ($t.Methods|Where-Object Name -in 'Prefix','Postfix','Finalizer')){
   foreach($p in $hook.Parameters){
    $key=$p.Name
    if($key -eq '__instance'){$expect=$target.FullName}
    elseif($key -eq '__result'){$expect=$fn.ReturnType.FullName}
    elseif($key -match '^__(\d+)$'){$expect=$fn.Parameters[[int]$Matches[1]].ParameterType.FullName}
    elseif($key.StartsWith('___')){$expect=($target.Fields|Where-Object Name -ceq $key.Substring(3)).FieldType.FullName}
    elseif($key -in '__state','__runOriginal'){continue}
    else{throw "$name 参数 $key 未识别"}
    $actual=$p.ParameterType.FullName.TrimEnd('&')
    if($actual -cne $expect.TrimEnd('&')){throw "$($t.Name) $key 声明 $actual 实际 $expect"}
   }
  }
  $count++
 }
}
if($count -lt 36){throw "缺少回调 $count"}
Write-Host "$count 个回调目标和参数签名匹配"
