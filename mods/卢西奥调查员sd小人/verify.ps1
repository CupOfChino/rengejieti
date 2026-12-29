#Requires -Version 7.2
# 单独的 pwsh 进程运行。游戏和本地包均只读，Unity 的日志、dataPath 在内存中接到控制台。
param([string]$Package=(Join-Path $PSScriptRoot '本地包\卢西奥调查员sd小人'),
 [string]$ReceptionItems,
 [string]$ReceptionAssembly,
 [string]$ReceptionConfig,
 [string]$Game='E:\SteamLibrary\steamapps\common\Depersonalization',
 [string]$Code)
$ErrorActionPreference='Stop'
if(!$Code){$Code=& "$PSScriptRoot/../巴士战斗框架/IL2CPP/Resolve-GameCode.ps1" -Game $Game}
trap{[Console]::Error.WriteLine($_.Exception.ToString());exit 1}
$pkg=(Resolve-Path -LiteralPath $Package).Path
$aot="$Game\Depersonalization-Release_Data\StreamingAssets\HotfixBaseline\pc\aot_meta"
$repo=[IO.Path]::GetFullPath("$PSScriptRoot\..\..")
$env:TEMP=$env:TMP="$PSScriptRoot\temp"
[void][IO.Directory]::CreateDirectory($env:TEMP)
$ce=(Get-ChildItem -LiteralPath "$repo\tools-external\ilspycmd" -Recurse -Filter Mono.Cecil.dll -File|Select-Object -First 1).FullName
Add-Type -LiteralPath $ce
Add-Type -TypeDefinition @'
using System;
using System.IO;
using System.Reflection;
using System.Runtime.Loader;
using System.Runtime.CompilerServices;
public static class LocalLoader {
    public static Assembly Load(string f){
        using(var input=File.OpenRead(f))return AssemblyLoadContext.Default.LoadFromStream(input);
    }
    public static void Begin(params string[] dirs){
        AssemblyLoadContext.Default.Resolving+=(ctx,name)=>{
            foreach(string dir in dirs){
                string path=Path.Combine(dir,name.Name+".dll.bytes");
                if(File.Exists(path))return Load(path);
                if(name.Name.StartsWith("UnityEngine.")||name.Name.StartsWith("Sirenix.")||name.Name=="Project.Plugins"||name.Name.StartsWith("Unity.")){
                    path=Path.Combine(dir,name.Name+".dll");
                    if(File.Exists(path))return Load(path);
                }
            }
            return null;
        };
    }
    public static object Blank(Type t)=>RuntimeHelpers.GetUninitializedObject(t);
}
'@
[LocalLoader]::Begin($Code,$aot,"$repo\tools-external\Depersonalization\Managed","$repo\tools-external\Depersonalization\UnityApi")
$resolver=[Mono.Cecil.DefaultAssemblyResolver]::new()
$resolver.AddSearchDirectory("$repo\tools-external\Depersonalization\UnityApi")
$resolver.AddSearchDirectory([IO.Path]::GetDirectoryName([object].Assembly.Location))
$pr=[Mono.Cecil.ReaderParameters]::new()
$pr.AssemblyResolver=$resolver
$u=[Mono.Cecil.ModuleDefinition]::ReadModule("$aot\UnityEngine.CoreModule.dll.bytes",$pr)
$log=$u.ImportReference([Console].GetMethod('WriteLine',[type[]]@([object])))
foreach($method in $u.GetType('UnityEngine.Debug').Methods.Where({$_.Name -in 'Log','LogError','LogWarning','LogException' -and $_.Parameters.Count -eq 1})+$u.GetType('UnityEngine.Application').Methods.Where({$_.Name -in 'get_dataPath','get_persistentDataPath','get_streamingAssetsPath'})){
    $method.ImplAttributes=[Mono.Cecil.MethodImplAttributes]::IL
    $method.Body=[Mono.Cecil.Cil.MethodBody]::new($method)
    $il=$method.Body.GetILProcessor()
    if($method.Name -like 'get_*'){$il.Emit([Mono.Cecil.Cil.OpCodes]::Ldstr,$env:TEMP)}
    else{$il.Emit([Mono.Cecil.Cil.OpCodes]::Ldarg_0);$il.Emit([Mono.Cecil.Cil.OpCodes]::Call,$log)}
    $il.Emit([Mono.Cecil.Cil.OpCodes]::Ret)
}
$bytes=[IO.MemoryStream]::new()
$u.Write($bytes);$bytes.Position=0
$null=[System.Runtime.Loader.AssemblyLoadContext]::Default.LoadFromStream($bytes)
$u.Dispose()
$u=[Mono.Cecil.ModuleDefinition]::ReadModule("$aot\UnityEngine.JSONSerializeModule.dll.bytes",$pr)
$m=$u.GetType('UnityEngine.JsonUtility').Methods.Where({$_.Name -eq 'FromJsonOverwrite'})[0]
$m.Body=[Mono.Cecil.Cil.MethodBody]::new($m)
$il=$m.Body.GetILProcessor()
$il.Emit([Mono.Cecil.Cil.OpCodes]::Ldarg_0);$il.Emit([Mono.Cecil.Cil.OpCodes]::Ldarg_1)
$il.Emit([Mono.Cecil.Cil.OpCodes]::Call,$u.ImportReference([Newtonsoft.Json.JsonConvert].GetMethod('PopulateObject',[type[]]@([string],[object]))))
$il.Emit([Mono.Cecil.Cil.OpCodes]::Ret)
$bytes=[IO.MemoryStream]::new()
$u.Write($bytes);$bytes.Position=0
$null=[System.Runtime.Loader.AssemblyLoadContext]::Default.LoadFromStream($bytes)
$u.Dispose()
[UnityEngine.Application]::dataPath
$dat=[LocalLoader]::Load("$Code\Project.Data.Runtime.dll.bytes")
$runtime=[LocalLoader]::Load("$Code\Project.Scripts.Runtime.dll.bytes")
$type=$runtime.GetType('ProjectX.Modding.RuntimeModLoader',$true)
$static=[Reflection.BindingFlags]'Public,NonPublic,Static'
# 模拟 Windows 单机环境。FactoryData.GetAll 查询平台时，避免离线进程进入 Unity 原生 PlayerPrefs。
$platform=[Reflection.Assembly]::Load('Project.Plugins').GetType('LauncherState',$true)
$platform.GetField('_cachedIsMobile',$static).SetValue($null,$false)
$inst=[Reflection.BindingFlags]'Public,NonPublic,Instance'
function Assert-Lucio($c,[string]$text){if(!$c){throw $text}}
$collect=$type.GetMethod('CollectModPackageDirectory',$static)
$load=$type.GetMethod('LoadPackageAssemblies',$static)
$list=[Activator]::CreateInstance($collect.GetParameters()[3].ParameterType)
$pending=[Activator]::CreateInstance($load.GetParameters()[1].ParameterType)
$collectArgs=@($pkg,'LucioInvestigator',$true,$list,[Collections.Generic.HashSet[string]]::new())
if($collect.GetParameters().Count -eq 6 -and $collect.GetParameters()[5].Name -eq 'preview'){$collectArgs+=$false}
$collect.Invoke($null,$collectArgs)
Assert-Lucio ($list.Count -eq 1) '清单发现失败'
$load.Invoke($null,@($list[0],$pending,[Collections.Generic.HashSet[string]]::new()))
$activate=$type.GetMethod('ActivateLoadedAssemblies',$static)
$activateArgs=@(,$pending)
if($activate.GetParameters().Count -eq 2 -and $activate.GetParameters()[1].Name -eq 'stopOnPatchFailure'){$activateArgs+=$false}
$failedPackage=$activate.Invoke($null,$activateArgs)
if($null -ne $failedPackage){throw '原生加载器未能激活模型'}
$type.GetMethod('InvokeLoadedEventSafe',$static).Invoke($null,$null)
$mods=$type.GetProperty('LoadedMods',$static).GetValue($null)
Assert-Lucio ($mods.Count -eq 1) '入口激活失败'
$obj=$mods[0].Instance
$plugin=$obj.GetType()
function Read-Value([string]$k){$plugin.GetField($k,$inst).GetValue($obj)}
function Invoke-Check([string]$name,[object[]]$params){$plugin.GetMethod($name,$inst).Invoke($obj,$params)}
Assert-Lucio (Read-Value active) '模型未激活'
$model=Read-Value model
$choice=Read-Value choice
Assert-Lucio ($model.MoveStates.Count -eq 2 -and $choice.Index -eq 886521 -and $choice.RoleModelName -ceq 'lucio_investigator_v1') '模型入口异常'
$groups='idle','walk','run','walk_start','walk_end','run_start','run_end','battle_idle','sp_idle','move','attack','brawl','guard','dodge','gethit','hurt','hit','cast','death','coma'
Assert-Lucio ($model.AnimationList.Count -eq $groups.Count) '动作总数异常'
foreach($name in $groups){
 $clip=$model.AnimationList|Where-Object Key -CEQ $name
 $time=($clip.SpriteDatas|Measure-Object -Property ShowCount -Sum).Sum*.1
 Assert-Lucio ($time -gt 0) "缺少 $name"
 if($name -in 'idle','battle_idle','sp_idle'){
    $cycle=(0..23|ForEach-Object {"lu_inv_886521_rest_$_"}) -join ','
    Assert-Lucio ($clip.IsLoop -and ($clip.SpriteDatas.AnimSprite.Key -join ',') -ceq $cycle -and
        [Math]::Abs($time-3) -lt .001) "伙伴待机帧或时值不符 $name"
 }
 if($name -ceq 'run'){Assert-Lucio ($clip.IsLoop -and $clip.SpriteDatas.Count -eq 24 -and [Math]::Abs($time-1) -lt .001) '跑步节奏错误'}
 if($name -ceq 'walk'){Assert-Lucio ($clip.IsLoop -and $clip.SpriteDatas.Count -eq 34 -and [Math]::Abs($time-34/30) -lt .001) '行走节奏错误'}
}
$animType=$runtime.GetType('PlaySpriteAnimation',$true)
$anim=[LocalLoader]::Blank($animType)
$animType.GetField('AnimationList',$inst).SetValue($anim,$model.AnimationList)
$findClip=$animType.GetMethod('FindAnimationData',$inst)
foreach($key in 'attack','brawl'){
    $clip=$findClip.Invoke($anim,@($key))
    Assert-Lucio (!$clip.IsLoop -and ($clip.SpriteDatas.AnimSprite.Key -join ',') -ceq 'lu_inv_886521_thrust,lu_inv_886521_rest_0') "刺剑姿势错误 $key"
}
Assert-Lucio ($null -eq $findClip.Invoke($anim,@('shoot'))) '射击不应登记刺剑姿势'
$attack=$plugin.GetMethod('Melee',$static)
$action=[LocalLoader]::Blank($runtime.GetType('BattleActiveBehaviorData',$true))
$action.ActionType='Attack'
$skill=[LocalLoader]::Blank($runtime.GetType('Game.SkillData.BattleSkillData',$true))
$action.GetType().GetField('TemporarySkillData',$inst).SetValue($action,$skill)
$skill.Id=2
Assert-Lucio ($attack.Invoke($null,@($action))) '空手没有进入刺剑姿势'
$weapon=[LocalLoader]::Blank($runtime.GetType('MOD_Dynamic_Item',$true))
$weapon.Id=18
$item=[Activator]::CreateInstance($runtime.GetType('MOD.ItemData',$true))
$item.ItemType='Weapon'
$config=[Activator]::CreateInstance($runtime.GetType('MOD.WeaponConfigData',$true))
$item.EquipmentConfigData=$config
$weapon.GetType().GetField('_config',$inst).SetValue($weapon,$item)
$action.CurDiceCheckWeapon=$weapon
$skill.Id=1
$config.AttackType='Melee'
Assert-Lucio ($attack.Invoke($null,@($action))) '近战没有进入刺剑姿势'
$config.AttackType='Remote'
Assert-Lucio (!$attack.Invoke($null,@($action))) '远程误走刺剑姿势'
$config.AttackType='Melee'
$config.WeaponTypes.Add('Gun')
Assert-Lucio (!$attack.Invoke($null,@($action))) '枪械误走刺剑姿势'
$action.ActionType='Magic'
$skill.Id=2
Assert-Lucio (!$attack.Invoke($null,@($action))) '施法误走刺剑姿势'
'当前游戏的空手、近战、远程、枪械和施法分流通过'
Assert-Lucio (!(Invoke-Check Available @())) '单装误开联动'
$hooks=$dat.GetType('ProjectX.Modding.ModHooks')
# 热更会重排原生钩子编号。按当前库的方法入口读回 ldci4 + ModHooks.HasHook。
$expectedHooks=[ordered]@{
    MODHelper='GetTarRoleModel','GetTarRoleModelAsync'
    ResourceReferenceRuntimeBridge='GetRes'
    ResourceLibraryHelper='HasRes'
    UICharGenPanel='OpenInternalAsync','GetEncounterTraits','_OnModelClick','CompleteCheck','CompleteCharacterCreationAsync'
    UICreateCharacterPanel='_InitInformationPage'
    UICharGenOccupationElement='Fresh'
    UICharGenTraitSwitchElement='Fresh'
    RoleModel='PlayAnimation','PlayModelAnim','PlayMove','PlayIdle'
    HallWorld='InitData','AddLibraryRole'
    RoleGrowthHelper='BuildRole'
    UICharGenSkillElement='FreshElemens'
    GameNetRoleTrigger='EnterModule'
    GameWorld='Install'

}
$registered=[Collections.Generic.Dictionary[int,string]]::new()
foreach($class in $expectedHooks.Keys){
    $owner=$runtime.GetType($class) ?? $dat.GetType($class,$true)
    foreach($method in $expectedHooks[$class]){
        if($method -in 'AddLibraryRole','BuildRole'){
            $target=$owner.GetMethod($method,[type[]]@($runtime.GetType('RoleLibraryData')))
        }else{$target=$owner.GetMethod($method,($static -bor $inst -bor [Reflection.BindingFlags]::DeclaredOnly))}
        Assert-Lucio ($null -ne $target) "缺少 $class.$method"
        $bytes=$target.GetMethodBody().GetILAsByteArray()
        Assert-Lucio ($bytes.Length -ge 10 -and $bytes[0] -eq 0x20 -and $bytes[5] -eq 0x28) "钩子入口已变化 $class.$method"
        $check=$target.Module.ResolveMethod([BitConverter]::ToInt32($bytes,6))
        Assert-Lucio ($check.DeclaringType -eq $hooks -and $check.Name -ceq 'HasHook') "未识别原生钩子 $class.$method"
        $id=[BitConverter]::ToInt32($bytes,1)
        Assert-Lucio ($hooks::HasHook($id)) "漏注册 $class.$method ($id)"
        $registered.Add($id,"$class.$method")
    }
}
"已核对 $($registered.Count) 个当前版本的模型和接待入口"
function Test-GamePrefix([string]$name,$instance,[object[]]$arguments){
    $hookId=($registered.GetEnumerator() | Where-Object Value -eq $name).Key
    $result=$null
    Assert-Lucio ($hooks::InvokePrefix($hookId,$instance,[ref]$arguments,[ref]$result)) "不应阻断原生流程 $name"
}
$files=Read-Value files
Assert-Lucio ($files.Count -eq (Get-ChildItem -LiteralPath "$pkg\frames" -File).Count) '存在孤立帧'
Assert-Lucio ($choice.Name -ceq '卢西奥' -and $model.HeadIcons.Count -eq 5 -and $choice.HeadIconReferenece.Key -ceq 'lu_inv_886521_portrait') '建卡头像错误'
function Test-LucioPrefix([string]$name,[object[]]$arguments,$expected){
    $hookId=($registered.GetEnumerator() | Where-Object Value -eq $name).Key
    $result=$null
    $pass=$hooks::InvokePrefix($hookId,$null,[ref]$arguments,[ref]$result)
    if($null -eq $expected){Assert-Lucio $pass "拦截了其他模型 $name";return}
    Assert-Lucio (!$pass) "模型回调未命中 $name"
    if($result -is [Threading.Tasks.Task]){$result=$result.Result}
    Assert-Lucio ($result -eq $expected) "模型结果异常 $name"
}
Test-LucioPrefix 'ResourceLibraryHelper.HasRes' @($choice.HeadIconReferenece) $true
foreach($method in 'GetTarRoleModel','GetTarRoleModelAsync'){
 Test-LucioPrefix "MODHelper.$method" @('lucio_investigator_v1') $model
 Test-LucioPrefix "MODHelper.$method" @('lucio_partner_model') $null
 Test-LucioPrefix "MODHelper.$method" @('valenna_investigator_v1') $null
}
$pkgKeys=@{}
foreach($line in [IO.File]::ReadAllLines("$pkg\animation.bytes")){
 $parts=$line.Split('|')
 $pkgKeys.Add($parts[0],$parts[2..($parts.Count-1)])
 foreach($row in $pkgKeys[$parts[0]]){
  $id,$px,$py,$ticks=$row.Split(',')
  $bytes=[IO.File]::ReadAllBytes("$pkg\frames\$id.png")
  $w=[Net.IPAddress]::NetworkToHostOrder([BitConverter]::ToInt32($bytes,16))
  $h=[Net.IPAddress]::NetworkToHostOrder([BitConverter]::ToInt32($bytes,20))
  Assert-Lucio ($bytes[0] -eq 137 -and $w -gt 0 -and $h -gt 0 -and [int]$px -ge 0 -and [int]$py -ge 0 -and [int]$px -le $w -and [int]$py -le $h -and [int]$ticks -gt 0) "贴图或锚点异常 $id"
 }
}
Assert-Lucio ($pkgKeys.run_start[-1] -eq $pkgKeys.run[-1] -and $pkgKeys.run_end[0] -eq $pkgKeys.run[8] -and $pkgKeys.run_end[-1].StartsWith('walk_stop_alt_23,')) '冲刺起停不完整'

# 隔离的空角色库。只替换接待战报告的就绪值，不写玩家资料。
$rtype=$runtime.GetType('ResManager')
$rm=[LocalLoader]::Blank($rtype)
$rm.Data=[LocalLoader]::Blank($runtime.GetType('ResourceConfigurationData'))
foreach($key in 'CreationFactory','CareerFactory','TraitFactory'){
    $t=$rm.Data.GetType().GetField($key).FieldType
    $f=[LocalLoader]::Blank($t)
    $f.Data=[Activator]::CreateInstance($t.GetField('Data',$inst).FieldType)
    $rm.Data.$key=$f
}
$rtype.BaseType.GetField('_instance',$static).SetValue($null,$rm)
$null=Invoke-Check Menu @($null,[object[]]@(),$null)
$null=Invoke-Check Menu @($null,[object[]]@(),$null)
Assert-Lucio ($rm.Data.CreationFactory.Data.UGC.Count -eq 1 -and $rm.Data.CareerFactory.Data.UGC.Count -eq 0 -and $rm.Data.TraitFactory.Data.UGC.Count -eq 0) '单装菜单重复或混入联动'
Add-Type -TypeDefinition 'public static class SimReception {public static bool Enabled{get;set;} public static int Calls; public static System.Threading.Tasks.Task PrepareLucioInvestigator(object actor,bool entering){if(entering)Calls++;return System.Threading.Tasks.Task.CompletedTask;}}'
$plugin.GetField('ready',$inst).SetValue($obj,[SimReception].GetProperty('Enabled'))
[SimReception]::Enabled=$true
$null=Invoke-Check RegisterOptions @()
$null=Invoke-Check RegisterOptions @()
$marker=Read-Value marker
$career=Read-Value occupation
Assert-Lucio ($rm.Data.CareerFactory.Data.UGC.Count -eq 1 -and $rm.Data.TraitFactory.Data.UGC.Count -eq 1 -and $career.Id -eq 886522 -and $marker.Id -eq 886523 -and !$marker.IsCanCreateGet) '联动职业与特质登记异常'
Assert-Lucio ($career.Name.InputText -ceq '拇指子辈' -and $marker.Localization_Name.InputText -ceq '拇指子辈') '职业与遭遇名称不符'
Assert-Lucio (!$career.Coin -and !$career.Parts -and !$career.BaseItems.Count -and !$career.SkillIdsAtMost.Count -and !$career.SkillIdsAtLeast.Count) '职业不应授予初始资源'
Assert-Lucio ($rm.Data.TraitFactory.Find(886523).Id -eq 886523 -and $rm.Data.CareerFactory.Find(886522).Id -eq 886522) '原生资料表找不到标记'
Assert-Lucio ($rm.Data.CreationFactory.Data.GetAll().Count -eq 1) '原生建卡列表应仅新增卢西奥'
$p=[LocalLoader]::Blank($runtime.GetType('UICharGenPanel'))
$row=[LocalLoader]::Blank($runtime.GetType('UICharGenSkillElement'))
$row.ValueChange=$p.GetType().GetMethod('SetSkill',$inst).CreateDelegate($row.GetType().GetField('ValueChange').FieldType,$p)
$row.CurValue=40;$row.MinValue=10;$row.MaxValue=60;$p.SkillPoint=85
Test-GamePrefix UICharGenSkillElement.FreshElemens $row @()
Assert-Lucio ($row.MaxValue -eq 60) '无职业的技能上限被改写'
$p.CurCareer=$career
Test-GamePrefix UICharGenSkillElement.FreshElemens $row @()
Assert-Lucio ($row.MaxValue -eq 90 -and $row.CurValue -eq 40 -and $row.MinValue -eq 10 -and $p.SkillPoint -eq 85) '职业应仅改变技能分配上限'
$p.CurCareer=[Activator]::CreateInstance($career.GetType());$p.CurCareer.Id=1
foreach($max in 60,90){
    $row.MaxValue=$max
    Test-GamePrefix UICharGenSkillElement.FreshElemens $row @()
    Assert-Lucio ($row.MaxValue -eq $max) '切职业后不应干涉普通技能和擅长技能'
}
$p.CurCareer=$career
[SimReception]::Enabled=$false;$row.MaxValue=60
Test-GamePrefix UICharGenSkillElement.FreshElemens $row @()
Assert-Lucio ($row.MaxValue -eq 60) '停用接待战后不应放宽上限'
[SimReception]::Enabled=$true
$p.Traits=[Activator]::CreateInstance($p.GetType().GetField('Traits').FieldType)
$p.CurCreationData=$choice
$list=[Activator]::CreateInstance($rm.Data.TraitFactory.Data.UGC.GetType())
$other=[Activator]::CreateInstance($marker.GetType());$other.Id=300
$list.Add($other)
$null=Invoke-Check Options @($p,[object[]]@('slot'),$list)
$null=Invoke-Check Options @($p,[object[]]@('slot'),$list)
Assert-Lucio ($list.Count -eq 2 -and $list[0].Id -eq 886523 -and $list[1].Id -eq 300) '专属遭遇应置顶且不重复'
$slot=[LocalLoader]::Blank($runtime.GetType('MOD.CharGenTraitData'))
$slot.Key='slot';$slot.TraitId=886523
$p.Traits.Add($slot)
$p.CurCreationData=[LocalLoader]::Blank($choice.GetType())
$null=Invoke-Check Options @($p,[object[]]@('slot'),$list)
$null=Invoke-Check Sanitize @($p)
Assert-Lucio ($list.Count -eq 1 -and $list[0].Id -eq 300 -and !$slot.TraitId -and $slot.Key -eq 'slot') '换模型后仍残留遭遇'
$d=[LocalLoader]::Blank($runtime.GetType('HeroRoleData'))
$d.Custom_RoleModelName=$choice.RoleModelName
$d.Custom_IconReference=$choice.HeadIconReferenece
$library=$runtime.GetType('ResourceLibraryHelper',$true)
Assert-Lucio ($d.HeadIcon.Key -ceq 'lu_inv_886521_portrait' -and $library::HasRes($d.HeadIcon)) '卡片会跳过卢西奥的头像'
Assert-Lucio ($library::HasRes($model.HeadIcons[0].IconResference)) '模型默认头像未能通过资源检查'
$foreign=[Activator]::CreateInstance($d.HeadIcon.GetType())
$foreign.Key='someone_else';$foreign.ReferenceType=$d.HeadIcon.ReferenceType
Assert-Lucio (Invoke-Check HasPortrait @($null,[object[]]@(,$foreign),$null)) '不应接管其他角色的头像'
$foreign.Key=$d.HeadIcon.Key;$foreign.ReferenceType=1018
Assert-Lucio (Invoke-Check HasPortrait @($null,[object[]]@(,$foreign),$null)) '不应接管其他资源类型'
'角色库原生 HasRes 已识别建卡及模型头像，其他资源仍交给游戏'
$d.Traits=[Activator]::CreateInstance($d.GetType().GetField('Traits').FieldType)
foreach($bits in 0..15){
    [SimReception]::Enabled=[bool]($bits -band 8)
    $d.Custom_RoleModelName=if($bits -band 4){$choice.RoleModelName}else{'other'}
    $d.Custom_ProfessionId=if($bits -band 2){886522}else{1}
    $d.Traits.Clear()
    if($bits -band 1){$v=[LocalLoader]::Blank($runtime.GetType('MOD_Dynamic_Trait'));$v.Id=886523;$d.Traits.Add($v)}
    Assert-Lucio ((Invoke-Check Qualifies @(,$d)) -eq ($bits -eq 15)) "建卡判断异常 $bits"
    Assert-Lucio (!(Invoke-Check Linked @(,$d))) '空标记不应触发战斗联动'
}
# 用真实的建卡回调、登记表及异步顺序，只模拟需要 Unity 世界对象的增删接口。
Add-Type -TypeDefinition @'
using System;
using System.Collections;
using System.Threading.Tasks;
using System.Runtime.CompilerServices;
public static class OfflineGrants {
    public static object Poses;
    public static bool Model(object self,object[] args,ref object result){
        if(!"lucio_partner_model".Equals(args[0]))return true;
        result=Poses;return false;
    }
    static IList Items(object d,string field)=>(IList)d.GetType().GetField(field).GetValue(d);
    static void Append(IList list,int id){
        var row=RuntimeHelpers.GetUninitializedObject(list.GetType().GetGenericArguments()[0]);
        row.GetType().GetField("Id").SetValue(row,id);
        list.Add(row);
    }
    public static bool Add(object self,object[] a,ref object result){
        Append(Items(a[0],"Traits"),(int)a[1]);
        result=Task.CompletedTask;return false;
    }
    public static bool Remove(object self,object[] a,ref object result){
        var list=Items(a[0],"Traits");
        for(int i=list.Count-1;i>=0;i--)
            if(a[1].Equals(list[i].GetType().GetField("Id").GetValue(list[i]))) list.RemoveAt(i);
        result=Task.CompletedTask;return false;
    }
}
'@
function Set-OfflineGrant([string]$class,[string]$method,[string]$handler){
    $f=$runtime.GetType($class).GetMethods([Reflection.BindingFlags]'Public,NonPublic,Static,Instance').Where({$_.Name -eq $method -and ($class -eq 'RoleData' -or $_.GetParameters()[0].ParameterType.Name -eq 'RoleData')})
    Assert-Lucio ($f.Count -eq 1) "模拟接口不唯一 $method"
    $il=$f[0].GetMethodBody().GetILAsByteArray()
    Assert-Lucio ($il[0] -eq 32) "请核对游戏回调编号 $method"
    $cb=[OfflineGrants].GetMethod($handler).CreateDelegate($dat.GetType('ProjectX.Modding.ModPrefixHandler'))
    $hooks::RegisterById([BitConverter]::ToInt32($il,1),$cb,$null,'test.lucio',$null,0)
}
Set-OfflineGrant TraitHelper AddTrait Add
Set-OfflineGrant TraitHelper RemoveTrait Remove
foreach($id in 885321,885322,885323,885324,885325){
    $t=[Activator]::CreateInstance($marker.GetType());$t.Id=$id;$t.CachePath="test_$id"
    $rm.Data.TraitFactory.Data.UGC.Add($t)
}
$rm.Data.TraitFactory.Data.Invalidate()
$d.BattleSkills=[Activator]::CreateInstance($d.GetType().GetField('BattleSkills').FieldType)
$sk=[LocalLoader]::Blank($runtime.GetType('Game.SkillData.BattleSkillData'));$sk.Id=42;$d.BattleSkills.Add($sk)
$card=[LocalLoader]::Blank($runtime.GetType('RoleLibraryData'))
$card.BaseData=$d
Test-GamePrefix HallWorld.AddLibraryRole ([LocalLoader]::Blank($runtime.GetType('HallWorld'))) @(,$card)
Assert-Lucio ($d.Traits.Count -eq 5 -and ($d.Traits.Id -join ',') -eq '885321,885322,885323,885324,885325') '正式特质或标记替换错误'
Assert-Lucio (@($d.Traits|Where-Object {!$_.IsInitGet -or [int]$_.FutureState -ne 1 -or [int]$_.CurrentState -ne 1 -or $_.RepeatCount -ne 1}).Count -eq 0) '非初始特质或状态不正确'
$keys=$d.Traits.SourceKey -join ','
Test-GamePrefix RoleGrowthHelper.BuildRole $null @(,$card)
Assert-Lucio ($d.Traits.Count -eq 5 -and ($d.Traits.SourceKey -join ',') -eq $keys) '重复组装不得重发或改变来源'
$old=[LocalLoader]::Blank($d.GetType())
$old.Custom_RoleModelName=$choice.RoleModelName
$old.Custom_ProfessionId=886522
$old.Traits=[Activator]::CreateInstance($d.Traits.GetType())
$oldCard=[LocalLoader]::Blank($card.GetType());$oldCard.BaseData=$old
foreach($id in 886523,301){
    $t=[LocalLoader]::Blank($runtime.GetType('MOD_Dynamic_Trait'));$t.Id=$id;$t.IsInitGet=$true
    $old.Traits.Add($t)
}
Test-GamePrefix RoleGrowthHelper.BuildRole $null @(,$oldCard)
Assert-Lucio (($old.Traits.Id -join ',') -eq '301,885321,885322,885323,885324,885325' -and (Invoke-Check Linked @(,$old))) '旧卡补齐失败或原有特质丢失'
$old.Traits.RemoveAt(3)
$old.Traits[2].IsInitGet=$false
Test-GamePrefix RoleGrowthHelper.BuildRole $null @(,$oldCard)
Assert-Lucio ($old.Traits.Count -eq 6 -and $old.Traits[2].IsInitGet -and $old.Traits[5].Id -eq 885323) '部分缺失的卡片补齐失败'
# 模拟已经在副本中的旧卡。此时没有重建底卡的步骤，只能由入本检查补齐。
$old.Traits.Clear()
$mark=[LocalLoader]::Blank($runtime.GetType('MOD_Dynamic_Trait'));$mark.Id=886523;$old.Traits.Add($mark)
$old.BattleSkills=[Activator]::CreateInstance($d.BattleSkills.GetType())
$actor=[LocalLoader]::Blank($runtime.GetType('Game.BattleRole'))
$actor.GetType().GetField('CreateData',$inst).SetValue($actor,$old)
$task=Invoke-Check EnsureActor @($actor,$true)
$task.GetAwaiter().GetResult()|Out-Null
Assert-Lucio ($old.Traits.Count -eq 5 -and (Invoke-Check Linked @(,$old)) -and $old.BattleSkills.Count -eq 0) '入本未补齐旧卡身份或提前写入空技能表'
$old.BattleSkills.Add($sk)
$task=Invoke-Check EnsureActor @($actor,$true)
$task.GetAwaiter().GetResult()|Out-Null
Assert-Lucio ($old.BattleSkills.Count -eq 1 -and $old.Traits.Count -eq 5) '重复入本时技能或特质异常'
$hooks::UnregisterOwner('test.lucio')
$rm.Data.TraitFactory.Data.UGC.RemoveRange(1,5)
Assert-Lucio (Invoke-Check Linked @(,$d)) '正式特质未触发战斗联动'
Assert-Lucio ([SimReception]::Calls -eq 2) '未将入本检查传给接待战'
[SimReception]::Enabled=$false
Assert-Lucio (!(Invoke-Check Linked @(,$d))) '停用接待后仍使用伙伴身份'
if($ReceptionItems){
    # 读取真实工坊候选，在当前进程模拟框架的注册状态和伙伴表读取，不启动 Unity。
    $cfg=if($ReceptionConfig){$ReceptionConfig}else{"$ReceptionItems\3845388588\Project_Depersonal\Assets\Resources\Config\Game"}
    $base=(Get-Content "$cfg\PartnerData\885300.txt" -Raw|ConvertFrom-Json -AsHashtable).Data.value
    Assert-Lucio (($base.Specialist.Ids -join ',') -ceq ($d.Traits.Id -join ',')) '与正式伙伴特质不一致'
    Assert-Lucio (($base.CharacterSkillList.Ids -join ',') -ceq ((885301..885306) -join ',')) '伙伴技能表与战斗绑定范围不一致'
    foreach($file in '3854908953\Bus\BusCombat.GameEvents.dll.bytes','3854908953\Bus\BusCombat.dll.bytes','3810876729\Bus\CustomBattleBg.dll.bytes'){
        $assembly=[LocalLoader]::Load("$ReceptionItems\$file")
    }
    if(!$ReceptionAssembly){$ReceptionAssembly="$ReceptionItems\3845388588\Bus\ValennaBattle.dll.bytes"}
    $assembly=[LocalLoader]::Load($ReceptionAssembly)
    $battle=$assembly.GetType('ValennaBattle.ValennaPlugin',$true)
    Assert-Lucio ($null -ne $battle.GetMethod('PrepareLucioInvestigator',$static)) '接待战缺少卢西奥入本接口'
    $instance=[LocalLoader]::Blank($battle)
    $battle.GetField('<Instance>k__BackingField',$static).SetValue($null,$instance)
    $battle.GetField('_warningRegistration',$inst).SetValue($instance,[IO.MemoryStream]::new())
    $plugin.GetField('ready',$inst).SetValue($obj,$null)
    Assert-Lucio (Invoke-Check Available @()) '真实接待战未发现'
    Assert-Lucio ($assembly.GetType('ValennaBattle.LucioShows',$true).GetMethod('IsPartner',$static).Invoke($null,@($actor))) '接待战未识别建卡身份'
    $test=$battle.GetMethod('IsLucioInvestigator',$static)
    $gear=$assembly.GetType('ValennaBattle.LucioKit',$true).GetField('InvestigatorGear',$static).GetValue($null)
    Assert-Lucio (($gear -join ',') -eq '885310,885311,885312,885313,885315') '卢西奥入本装备不全'
    $pick=$assembly.GetType('ValennaBattle.ValennaKit',$true).GetMethod('ReplacementSlot',$static)
    function New-OfflineEquipment([int]$id){
        $equip=[LocalLoader]::Blank($weapon.GetType())
        $equip.Id=$id+1000000
        $def=[Activator]::CreateInstance($item.GetType())
        $def.ItemId=$id
        $equip.GetType().GetField('_config',$inst).SetValue($equip,$def)
        return $equip
    }
    foreach($hand in $true,$false){
        $slots=[Activator]::CreateInstance($pick.GetParameters()[0].ParameterType)
        $count=if($hand){2}else{4}
        for($i=0;$i -lt $count;$i++){$slots.Add((New-OfflineEquipment (800+$i)))}
        $pair=if($hand){$gear[0..1]}else{$gear[2..3]}
        foreach($id in $pair){
            $slot=$pick.Invoke($null,@($slots,$hand,$gear))
            Assert-Lucio ($slot -ge 0 -and $slots[$slot].Config.ItemId -lt 805) "满槽时挤掉同套装备 $id"
            $slots[$slot]=New-OfflineEquipment $id
        }
        foreach($id in $pair){Assert-Lucio ($id -in $slots.Config.ItemId) "缺少已穿戴的 $id"}
        if(!$hand){foreach($equip in $slots){if($equip.Config.ItemId -lt 805){$equip.IsLockedOnNpc=$true}}}
        Assert-Lucio ($pick.Invoke($null,@($slots,$hand,$gear)) -eq -1) '不应替换套装或锁定饰品'
    }
    "双武器、满饰品栏和锁定饰品的换装选择检查通过"
    foreach($bits in 0..7){
        $d.Custom_RoleModelName=if($bits -band 4){$choice.RoleModelName}else{'other'}
        $d.Custom_ProfessionId=if($bits -band 2){886522}else{1}
        $d.Traits[0].IsInitGet=[bool]($bits -band 1)
        Assert-Lucio ($test.Invoke($null,@($d)) -eq ($bits -eq 7) -and (Invoke-Check Linked @(,$d)) -eq ($bits -eq 7)) "两包战斗识别不一致 $bits"
    }
    $source=[Activator]::CreateInstance($model.GetType())
    $rows=(Get-Content "$cfg\RoleModel\lucio_partner_model.txt" -Raw|ConvertFrom-Json -AsHashtable).Data.value.AnimationList
    foreach($row in $rows){
        $clip=[Activator]::CreateInstance($model.AnimationList[0].GetType())
        $clip.Key=$row.Key;$clip.IntervalTime=$row.IntervalTime
        $clip.GetType().GetField('IsLoop',$inst).SetValue($clip,[bool]$row.IsLoop)
        $clip.SpriteDatas=[Activator]::CreateInstance($model.AnimationList[0].SpriteDatas.GetType())
        foreach($part in $row.SpriteDatas){
            $sprite=[Activator]::CreateInstance($model.AnimationList[0].SpriteDatas[0].GetType())
            $sprite.AnimSprite=[Activator]::CreateInstance($d.HeadIcon.GetType())
            $sprite.AnimSprite.Key=$part.AnimSprite.Key;$sprite.ShowCount=$part.ShowCount
            $clip.SpriteDatas.Add($sprite)
        }
        $source.AnimationList.Add($clip)
    }
    [OfflineGrants]::Poses=$source
    $callback=[OfflineGrants].GetMethod('Model').CreateDelegate($dat.GetType('ProjectX.Modding.ModPrefixHandler'))
    $target=($registered.GetEnumerator()|Where-Object Value -eq 'MODHelper.GetTarRoleModel').Key
    $hooks::RegisterById($target,$callback,$null,'test.lucio',$null,0)
    $null=Invoke-Check AddPartnerClips @()
    $null=Invoke-Check AddPartnerClips @()
    $extra=@($source.AnimationList|Where-Object Key -CLike 'lucio_*')
    Assert-Lucio ($extra.Count -gt 0 -and $model.AnimationList.Count -eq $groups.Count+$extra.Count) '技能动作缺失或重复'
    foreach($clip in $extra){
        $copy=$findClip.Invoke($anim,@($clip.Key))
        Assert-Lucio ($copy -ne $clip -and ($copy.SpriteDatas.AnimSprite.Key -join ',') -ceq ($clip.SpriteDatas.AnimSprite.Key -join ',')) "技能帧不匹配 $($clip.Key)"
    }
    Assert-Lucio ($null -ne $findClip.Invoke($anim,@('lucio_duel_ready'))) '未登记决斗架势'
    $hooks::UnregisterOwner('test.lucio')
    "候选包通过伙伴特质、六项技能编号、战斗身份、$($extra.Count) 组专属动作检查"
}
$obj.OnUnload()
Assert-Lucio (!(Read-Value active) -and $files.Count -eq 0) '卸载后仍保留注册'
Assert-Lucio (!$rm.Data.CreationFactory.Data.UGC.Count -and !$rm.Data.CareerFactory.Data.UGC.Count -and !$rm.Data.TraitFactory.Data.UGC.Count) '卸载残留'
foreach($id in $registered.Keys){Assert-Lucio (!$hooks::HasHook($id)) "卸载残留 $($registered[$id]) ($id)"}
'单装、菜单去重、模拟接待战下的 16 种建卡组合、切换模型、战斗识别和卸载均通过'
