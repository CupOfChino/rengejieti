#Requires -Version 7.2
# 单独的 pwsh 进程运行。游戏和本地包均只读，Unity 的日志、dataPath 在内存中接到控制台。
param([string]$Package=(Join-Path $PSScriptRoot '本地包\里恩调查员模型'),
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
function Assert-Rien($c,[string]$text){if(!$c){throw $text}}
$collect=$type.GetMethod('CollectModPackageDirectory',$static)
$load=$type.GetMethod('LoadPackageAssemblies',$static)
$list=[Activator]::CreateInstance($collect.GetParameters()[3].ParameterType)
$pending=[Activator]::CreateInstance($load.GetParameters()[1].ParameterType)
$collectArgs=@($pkg,'RienInvestigator',$true,$list,[Collections.Generic.HashSet[string]]::new())
if($collect.GetParameters().Count -eq 6 -and $collect.GetParameters()[5].Name -eq 'preview'){$collectArgs+=$false}
$collect.Invoke($null,$collectArgs)
Assert-Rien ($list.Count -eq 1) '清单发现失败'
$load.Invoke($null,@($list[0],$pending,[Collections.Generic.HashSet[string]]::new()))
$activate=$type.GetMethod('ActivateLoadedAssemblies',$static)
$activateArgs=@(,$pending)
if($activate.GetParameters().Count -eq 2 -and $activate.GetParameters()[1].Name -eq 'stopOnPatchFailure'){$activateArgs+=$false}
$failedPackage=$activate.Invoke($null,$activateArgs)
if($null -ne $failedPackage){throw '原生加载器未能激活模型'}
$type.GetMethod('InvokeLoadedEventSafe',$static).Invoke($null,$null)
$mods=$type.GetProperty('LoadedMods',$static).GetValue($null)
Assert-Rien ($mods.Count -eq 1) '入口激活失败'
$obj=$mods[0].Instance
$plugin=$obj.GetType()
function Read-Value([string]$k){$plugin.GetField($k,$inst).GetValue($obj)}
function Invoke-Check([string]$name,[object[]]$params){$plugin.GetMethod($name,$inst).Invoke($obj,$params)}
Assert-Rien ((Read-Value active) -and (Read-Value hooks)) '单装或联动注册失败'
$model=Read-Value model
$choice=Read-Value choice
Assert-Rien ($model.AnimationList.Count -eq 40 -and $model.MoveStates.Count -eq 2 -and $choice.Index -eq 886501) '动作或建卡入口数异常'
foreach($key in 'idle','run','walk','dodge','gethit','attack','brawl'){
    foreach($prefix in '','open_'){
        $clip=$model.AnimationList|Where-Object Key -CEQ ($prefix+$key)
        $sum=($clip.SpriteDatas|Measure-Object -Property ShowCount -Sum).Sum
        Assert-Rien ($sum -gt 0) "缺少 $prefix$key"
        "$prefix$key $([math]::Round(.1*$sum,3)) 秒"
    }
}
# 直接用本版游戏的精灵动作查找，避免只检查动作数量而漏掉键名错配。
$animType=$runtime.GetType('PlaySpriteAnimation',$true)
$anim=[LocalLoader]::Blank($animType)
$animType.GetField('AnimationList',$inst).SetValue($anim,$model.AnimationList)
$findClip=$animType.GetMethod('FindAnimationData',$inst)
foreach($prefix in '','open_'){
    $strike=$findClip.Invoke($anim,@($prefix+'attack'))
    $brawl=$findClip.Invoke($anim,@($prefix+'brawl'))
    Assert-Rien ($null -ne $strike -and $null -ne $brawl -and !$brawl.IsLoop) "缺少近战或徒手下劈 $prefix"
    Assert-Rien ($null -eq $findClip.Invoke($anim,@($prefix+'shoot'))) "射击仍有自定义动作 $prefix"
    $frames=$brawl.SpriteDatas.AnimSprite.Key -join ','
    Assert-Rien ($frames.Contains($prefix+'blade_') -and $frames -ceq ($strike.SpriteDatas.AnimSprite.Key -join ',') -and
        ($brawl.SpriteDatas.ShowCount -join ',') -ceq ($strike.SpriteDatas.ShowCount -join ',')) "徒手帧或时值与近战不一致 $prefix"
}
'两种形态的徒手和近战均匹配同一套大剑，射击未绑定。'
Assert-Rien (!(Invoke-Check Available @())) '单装误开联动'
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
    RoleModel='PlayModelAnim','PlayMove','PlayIdle'
    HallWorld='InitData','AddLibraryRole'
    RoleGrowthHelper='BuildRole'
    UICharGenSkillElement='FreshElemens'
    GameNetRoleTrigger='EnterModule'
    GameWorld='Install'
    RoleData='FreshBattleSkill'
}
$registered=[Collections.Generic.Dictionary[int,string]]::new()
foreach($class in $expectedHooks.Keys){
    $owner=$runtime.GetType($class) ?? $dat.GetType($class,$true)
    foreach($method in $expectedHooks[$class]){
        if($method -in 'AddLibraryRole','BuildRole'){
            $target=$owner.GetMethod($method,[type[]]@($runtime.GetType('RoleLibraryData')))
        }else{$target=$owner.GetMethod($method,($static -bor $inst -bor [Reflection.BindingFlags]::DeclaredOnly))}
        Assert-Rien ($null -ne $target) "缺少 $class.$method"
        $bytes=$target.GetMethodBody().GetILAsByteArray()
        Assert-Rien ($bytes.Length -ge 10 -and $bytes[0] -eq 0x20 -and $bytes[5] -eq 0x28) "钩子入口已变化 $class.$method"
        $check=$target.Module.ResolveMethod([BitConverter]::ToInt32($bytes,6))
        Assert-Rien ($check.DeclaringType -eq $hooks -and $check.Name -ceq 'HasHook') "未识别原生钩子 $class.$method"
        $id=[BitConverter]::ToInt32($bytes,1)
        Assert-Rien ($hooks::HasHook($id)) "漏注册 $class.$method ($id)"
        $registered.Add($id,"$class.$method")
    }
}
"已核对 $($registered.Count) 个当前版本的模型和接待入口"
function Test-GamePrefix([string]$name,$instance,[object[]]$arguments){
    $hookId=($registered.GetEnumerator() | Where-Object Value -eq $name).Key
    $result=$null
    Assert-Rien ($hooks::InvokePrefix($hookId,$instance,[ref]$arguments,[ref]$result)) "不应阻断原生流程 $name"
}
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
Assert-Rien ($rm.Data.CreationFactory.Data.UGC.Count -eq 1 -and $rm.Data.CareerFactory.Data.UGC.Count -eq 0 -and $rm.Data.TraitFactory.Data.UGC.Count -eq 0) '单装菜单重复或混入联动'
Add-Type -TypeDefinition 'public static class SimReception {public static bool Enabled{get;set;}}'
$plugin.GetField('ready',$inst).SetValue($obj,[SimReception].GetProperty('Enabled'))
[SimReception]::Enabled=$true
$null=Invoke-Check RegisterOptions @()
$null=Invoke-Check RegisterOptions @()
$marker=Read-Value marker
$career=Read-Value occupation
Assert-Rien ($rm.Data.CareerFactory.Data.UGC.Count -eq 1 -and $rm.Data.TraitFactory.Data.UGC.Count -eq 1 -and $career.Id -eq 886502 -and $marker.Id -eq 886503 -and !$marker.IsCanCreateGet) '联动职业与特质登记异常'
Assert-Rien (!$career.Coin -and !$career.Parts -and !$career.BaseItems.Count -and !$career.SkillIdsAtMost.Count -and !$career.SkillIdsAtLeast.Count) '职业不应授予初始资源'
Assert-Rien ($rm.Data.TraitFactory.Find(886503).Id -eq 886503 -and $rm.Data.CareerFactory.Find(886502).Id -eq 886502) '原生资料表找不到标记'
Assert-Rien ($rm.Data.CreationFactory.Data.GetAll().Count -eq 1) '原生建卡列表应仅新增戴面具版'
$p=[LocalLoader]::Blank($runtime.GetType('UICharGenPanel'))
$row=[LocalLoader]::Blank($runtime.GetType('UICharGenSkillElement'))
$row.ValueChange=$p.GetType().GetMethod('SetSkill',$inst).CreateDelegate($row.GetType().GetField('ValueChange').FieldType,$p)
$row.CurValue=40;$row.MinValue=10;$row.MaxValue=60;$p.SkillPoint=85
Test-GamePrefix UICharGenSkillElement.FreshElemens $row @()
Assert-Rien ($row.MaxValue -eq 60) '无职业的技能上限被改写'
$p.CurCareer=$career
Test-GamePrefix UICharGenSkillElement.FreshElemens $row @()
Assert-Rien ($row.MaxValue -eq 90 -and $row.CurValue -eq 40 -and $row.MinValue -eq 10 -and $p.SkillPoint -eq 85) '职业应仅改变技能分配上限'
$p.CurCareer=[Activator]::CreateInstance($career.GetType());$p.CurCareer.Id=1
foreach($max in 60,90){
    $row.MaxValue=$max
    Test-GamePrefix UICharGenSkillElement.FreshElemens $row @()
    Assert-Rien ($row.MaxValue -eq $max) '切职业后不应干涉普通技能和擅长技能'
}
$p.CurCareer=$career
[SimReception]::Enabled=$false;$row.MaxValue=60
Test-GamePrefix UICharGenSkillElement.FreshElemens $row @()
Assert-Rien ($row.MaxValue -eq 60) '停用接待战后不应放宽上限'
[SimReception]::Enabled=$true
$p.Traits=[Activator]::CreateInstance($p.GetType().GetField('Traits').FieldType)
$p.CurCreationData=$choice
$list=[Activator]::CreateInstance($rm.Data.TraitFactory.Data.UGC.GetType())
$other=[Activator]::CreateInstance($marker.GetType());$other.Id=300
$list.Add($other)
$null=Invoke-Check Options @($p,[object[]]@('slot'),$list)
$null=Invoke-Check Options @($p,[object[]]@('slot'),$list)
Assert-Rien ($list.Count -eq 2 -and $list[0].Id -eq 886503 -and $list[1].Id -eq 300) '专属遭遇应置顶且不重复'
$slot=[LocalLoader]::Blank($runtime.GetType('MOD.CharGenTraitData'))
$slot.Key='slot';$slot.TraitId=886503
$p.Traits.Add($slot)
$p.CurCreationData=[LocalLoader]::Blank($choice.GetType())
$null=Invoke-Check Options @($p,[object[]]@('slot'),$list)
$null=Invoke-Check Sanitize @($p)
Assert-Rien ($list.Count -eq 1 -and $list[0].Id -eq 300 -and !$slot.TraitId -and $slot.Key -eq 'slot') '换模型后仍残留遭遇'
$d=[LocalLoader]::Blank($runtime.GetType('HeroRoleData'))
$d.Custom_RoleModelName=$choice.RoleModelName
$d.Custom_IconReference=$choice.HeadIconReferenece
$library=$runtime.GetType('ResourceLibraryHelper',$true)
Assert-Rien ($d.HeadIcon.Key -ceq 'ri_inv_886501_portrait' -and $library::HasRes($d.HeadIcon)) '卡片会跳过里恩的头像'
Assert-Rien ($library::HasRes($model.HeadIcons[0].IconResference)) '模型默认头像未能通过资源检查'
$foreign=[Activator]::CreateInstance($d.HeadIcon.GetType())
$foreign.Key='someone_else';$foreign.ReferenceType=$d.HeadIcon.ReferenceType
Assert-Rien (Invoke-Check HasPortrait @($null,[object[]]@(,$foreign),$null)) '不应接管其他角色的头像'
$foreign.Key=$d.HeadIcon.Key;$foreign.ReferenceType=1018
Assert-Rien (Invoke-Check HasPortrait @($null,[object[]]@(,$foreign),$null)) '不应接管其他资源类型'
'角色库原生 HasRes 已识别建卡及模型头像，其他资源仍交给游戏'
$d.Traits=[Activator]::CreateInstance($d.GetType().GetField('Traits').FieldType)
foreach($bits in 0..15){
    [SimReception]::Enabled=[bool]($bits -band 8)
    $d.Custom_RoleModelName=if($bits -band 4){$choice.RoleModelName}else{'other'}
    $d.Custom_ProfessionId=if($bits -band 2){886502}else{1}
    $d.Traits.Clear()
    if($bits -band 1){$v=[LocalLoader]::Blank($runtime.GetType('MOD_Dynamic_Trait'));$v.Id=886503;$d.Traits.Add($v)}
    Assert-Rien ((Invoke-Check Qualifies @(,$d)) -eq ($bits -eq 15)) "建卡判断异常 $bits"
    Assert-Rien (!(Invoke-Check Linked @(,$d))) '空标记不应触发战斗联动'
}
# 用真实的建卡回调、登记表及异步顺序，只模拟需要 Unity 世界对象的增删接口。
Add-Type -TypeDefinition @'
using System;
using System.Collections;
using System.Threading.Tasks;
using System.Runtime.CompilerServices;
public static class OfflineGrants {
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
    public static bool Skill(object self,object[] a,ref object result){
        Append(Items(self,"BattleSkills"),(int)a[0]);
        result=Task.CompletedTask;return false;
    }
    public static bool Done(object self,object[] a,ref object result){result=Task.CompletedTask;return false;}
}
'@
function Set-OfflineGrant([string]$class,[string]$method,[string]$handler){
    $f=$runtime.GetType($class).GetMethods([Reflection.BindingFlags]'Public,NonPublic,Static,Instance').Where({$_.Name -eq $method -and ($class -eq 'RoleData' -or $_.GetParameters()[0].ParameterType.Name -eq 'RoleData')})
    Assert-Rien ($f.Count -eq 1) "模拟接口不唯一 $method"
    $il=$f[0].GetMethodBody().GetILAsByteArray()
    Assert-Rien ($il[0] -eq 32) "请核对游戏回调编号 $method"
    $cb=[OfflineGrants].GetMethod($handler).CreateDelegate($dat.GetType('ProjectX.Modding.ModPrefixHandler'))
    $hooks::RegisterById([BitConverter]::ToInt32($il,1),$cb,$null,'test.rien',$null,0)
}
Set-OfflineGrant TraitHelper AddTrait Add
Set-OfflineGrant TraitHelper RemoveTrait Remove
Set-OfflineGrant RoleData AddBattleSkill Skill
foreach($id in 886141,886142,886143,886144,886145,886146,886149){
    $t=[Activator]::CreateInstance($marker.GetType());$t.Id=$id;$t.CachePath="test_$id"
    $rm.Data.TraitFactory.Data.UGC.Add($t)
}
$rm.Data.TraitFactory.Data.Invalidate()
$d.BattleSkills=[Activator]::CreateInstance($d.GetType().GetField('BattleSkills').FieldType)
$sk=[LocalLoader]::Blank($runtime.GetType('Game.SkillData.BattleSkillData'));$sk.Id=42;$d.BattleSkills.Add($sk)
$card=[LocalLoader]::Blank($runtime.GetType('RoleLibraryData'))
$card.BaseData=$d
Test-GamePrefix HallWorld.AddLibraryRole ([LocalLoader]::Blank($runtime.GetType('HallWorld'))) @(,$card)
Assert-Rien ($d.Traits.Count -eq 7 -and ($d.Traits.Id -join ',') -eq '886141,886142,886143,886144,886145,886146,886149') '正式特质或标记替换错误'
Assert-Rien (@($d.Traits|Where-Object {!$_.IsInitGet -or [int]$_.FutureState -ne 1 -or [int]$_.CurrentState -ne 1 -or $_.RepeatCount -ne 1}).Count -eq 0) '非初始特质或状态不正确'
$keys=$d.Traits.SourceKey -join ','
Test-GamePrefix RoleGrowthHelper.BuildRole $null @(,$card)
Assert-Rien ($d.Traits.Count -eq 7 -and ($d.Traits.SourceKey -join ',') -eq $keys) '重复组装不得重发或改变来源'
$old=[LocalLoader]::Blank($d.GetType())
$old.Custom_RoleModelName=$choice.RoleModelName
$old.Custom_ProfessionId=886502
$old.Traits=[Activator]::CreateInstance($d.Traits.GetType())
$oldCard=[LocalLoader]::Blank($card.GetType());$oldCard.BaseData=$old
foreach($id in 886503,301){
    $t=[LocalLoader]::Blank($runtime.GetType('MOD_Dynamic_Trait'));$t.Id=$id;$t.IsInitGet=$true
    $old.Traits.Add($t)
}
Test-GamePrefix RoleGrowthHelper.BuildRole $null @(,$oldCard)
Assert-Rien (($old.Traits.Id -join ',') -eq '301,886141,886142,886143,886144,886145,886146,886149' -and (Invoke-Check Linked @(,$old))) '旧卡补齐失败或原有特质丢失'
$old.Traits.RemoveAt(3)
$old.Traits[2].IsInitGet=$false
Test-GamePrefix RoleGrowthHelper.BuildRole $null @(,$oldCard)
Assert-Rien ($old.Traits.Count -eq 8 -and $old.Traits[2].IsInitGet -and $old.Traits[7].Id -eq 886143) '部分缺失的卡片补齐失败'
$job=[object[]]@($d,[object[]]@(),[Threading.Tasks.Task]::CompletedTask)
$null=Invoke-Check Skills $job
$job[2].GetAwaiter().GetResult()|Out-Null
$null=Invoke-Check Skills $job
$job[2].GetAwaiter().GetResult()|Out-Null
Assert-Rien ($d.BattleSkills.Count -eq 14 -and $d.BattleSkills[0].Id -eq 42 -and ($d.BattleSkills.Id[1..13] -join ',') -eq (886121..886133 -join ',')) '技能丢失或重复'
# 模拟已经在副本中的旧卡。此时没有重建底卡的步骤，只能由入本检查补齐。
$old.Traits.Clear()
$mark=[LocalLoader]::Blank($runtime.GetType('MOD_Dynamic_Trait'));$mark.Id=886503;$old.Traits.Add($mark)
$old.BattleSkills=[Activator]::CreateInstance($d.BattleSkills.GetType())
$actor=[LocalLoader]::Blank($runtime.GetType('Game.BattleRole'))
$actor.GetType().GetField('CreateData',$inst).SetValue($actor,$old)
$task=Invoke-Check EnsureActor @(,$actor)
$task.GetAwaiter().GetResult()|Out-Null
Assert-Rien ($old.Traits.Count -eq 7 -and (Invoke-Check Linked @(,$old)) -and $old.BattleSkills.Count -eq 0) '入本未补齐旧卡身份或提前写入空技能表'
$old.BattleSkills.Add($sk)
$task=Invoke-Check EnsureActor @(,$actor)
$task.GetAwaiter().GetResult()|Out-Null
Assert-Rien ($old.BattleSkills.Count -eq 14 -and $old.Traits.Count -eq 7) '重复入本时技能或特质异常'
$hooks::UnregisterOwner('test.rien')
$rm.Data.TraitFactory.Data.UGC.RemoveRange(1,7)
'已验证职业技能上限 90、底卡 7 项初始特质与模拟战斗 13 项技能，重复刷新无新增'
Assert-Rien (Invoke-Check Linked @(,$d)) '正式特质未触发战斗联动'
$obj.OnUnload()
Assert-Rien (!$rm.Data.CreationFactory.Data.UGC.Count -and !$rm.Data.CareerFactory.Data.UGC.Count -and !$rm.Data.TraitFactory.Data.UGC.Count) '卸载残留'
foreach($id in $registered.Keys){Assert-Rien (!$hooks::HasHook($id)) "卸载残留 $($registered[$id]) ($id)"}
'单装、菜单去重、模拟接待战下的 16 种建卡组合、切换模型、战斗识别和卸载均通过'
