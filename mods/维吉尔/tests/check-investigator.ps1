#Requires -Version 7.2
# 单独的 pwsh 进程运行。游戏和本地包均只读，Unity 的日志、dataPath 在内存中接到控制台。
param([Parameter(Mandatory)][string]$Assembly,[Parameter(Mandatory)][string]$Candidate,
 [string]$Package=(Split-Path -Parent $PSScriptRoot),
 [string]$Game='E:\SteamLibrary\steamapps\common\Depersonalization',
 [string]$Code="$env:USERPROFILE\AppData\LocalLow\MeowNature\Depersonalization-Release\HotfixUpdate\code\pc")
$ErrorActionPreference='Stop'
trap{[Console]::Error.WriteLine($_.Exception.ToString());exit 1}
$pkg=(Resolve-Path -LiteralPath "$Package\resource\vfx\vergilius\investigator").Path
$aot="$Game\Depersonalization-Release_Data\StreamingAssets\HotfixBaseline\pc\aot_meta"
$repo=[IO.Path]::GetFullPath("$PSScriptRoot\..\..\..")
$env:TEMP=$env:TMP="$PSScriptRoot\..\temp"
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
$dat=[LocalLoader]::Load("$Code\Project.Data.Runtime.dll.bytes")
$runtime=[LocalLoader]::Load("$Code\Project.Scripts.Runtime.dll.bytes")
$static=[Reflection.BindingFlags]'Public,NonPublic,Static'
$inst=[Reflection.BindingFlags]'Public,NonPublic,Instance'
function Assert-Vergil($c,[string]$text){if(!$c){throw $text}}
foreach($ref in 'BusCombat.GameEvents','BusCombat'){
 $null=[LocalLoader]::Load("$Candidate\pack\items\3854908953\Bus\$ref.dll.bytes")
}
$asm=[LocalLoader]::Load((Resolve-Path -LiteralPath $Assembly).Path)
$plugin=$asm.GetType('Vergil945.Investigator',$true)
$obj=[Activator]::CreateInstance($plugin,$true)
function Read-Value([string]$k){$plugin.GetField($k,$inst).GetValue($obj)}
function Invoke-Check([string]$name,[object[]]$params){$plugin.GetMethod($name,$inst).Invoke($obj,$params)}
$resources=(Resolve-Path -LiteralPath "$Package\resource").Path
$null=Invoke-Check Start @(,$resources)
$null=Invoke-Check Start @(,$resources)
Assert-Vergil (Read-Value active) '模型未激活'
$model=Read-Value model
$choice=Read-Value choice
Assert-Vergil ($model.MoveStates.Count -eq 2 -and $choice.Index -eq 886531 -and $choice.RoleModelName -ceq 'vg945_investigator_v1') '模型入口异常'
$groups='idle','walk','run','walk_start','walk_end','run_start','run_end','battle_idle','sp_idle','move','attack','brawl','guard','dodge','gethit','hurt','hit','cast','death','coma'
Assert-Vergil ($model.AnimationList.Count -eq $groups.Count) '动作总数异常'
foreach($name in $groups){
 $clip=$model.AnimationList|Where-Object Key -CEQ $name
 $time=($clip.SpriteDatas|Measure-Object -Property ShowCount -Sum).Sum*.1
 Assert-Vergil ($time -gt 0) "缺少 $name"
 if($name -in 'idle','battle_idle','sp_idle'){
    $cycle=(0..23|ForEach-Object {"vg945_inv_886531_rest_$_"}) -join ','
    Assert-Vergil ($clip.IsLoop -and ($clip.SpriteDatas.AnimSprite.Key -join ',') -ceq $cycle -and
        [Math]::Abs($time-3) -lt .001) "伙伴待机帧或时值不符 $name"
 }
 if($name -ceq 'run'){Assert-Vergil ($clip.IsLoop -and $clip.SpriteDatas.Count -eq 24 -and [Math]::Abs($time-1) -lt .001) '跑步节奏错误'}
 if($name -ceq 'walk'){Assert-Vergil ($clip.IsLoop -and $clip.SpriteDatas.Count -eq 36 -and [Math]::Abs($time-36/30) -lt .001) '行走节奏错误'}
}
$animType=$runtime.GetType('PlaySpriteAnimation',$true)
$anim=[LocalLoader]::Blank($animType)
$animType.GetField('AnimationList',$inst).SetValue($anim,$model.AnimationList)
$findClip=$animType.GetMethod('FindAnimationData',$inst)
foreach($key in 'attack','brawl'){
    $clip=$findClip.Invoke($anim,@($key))
    Assert-Vergil (!$clip.IsLoop -and ($clip.SpriteDatas.AnimSprite.Key -join ',') -ceq 'vg945_inv_886531_pull,vg945_inv_886531_thrust,vg945_inv_886531_rest_0') "直刺错误 $key"
}
Assert-Vergil ($null -eq $findClip.Invoke($anim,@('shoot'))) '射击不应登记直刺'
$attack=$plugin.GetMethod('Melee',$static)
$action=[LocalLoader]::Blank($runtime.GetType('BattleActiveBehaviorData',$true))
$action.ActionType='Attack'
$skill=[LocalLoader]::Blank($runtime.GetType('Game.SkillData.BattleSkillData',$true))
$action.GetType().GetField('TemporarySkillData',$inst).SetValue($action,$skill)
$skill.Id=2
Assert-Vergil ($attack.Invoke($null,@($action))) '空手没有进入直刺'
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
Assert-Vergil ($attack.Invoke($null,@($action))) '近战没有进入直刺'
$config.AttackType='Remote'
Assert-Vergil (!$attack.Invoke($null,@($action))) '远程误走直刺'
$config.AttackType='Melee'
$config.WeaponTypes.Add('Gun')
Assert-Vergil (!$attack.Invoke($null,@($action))) '枪械误走直刺'
$action.ActionType='Magic'
$skill.Id=2
Assert-Vergil (!$attack.Invoke($null,@($action))) '施法误走直刺'
'当前游戏的空手、近战、远程、枪械和施法分流通过'
$hooks=$dat.GetType('ProjectX.Modding.ModHooks')
# 热更会重排原生钩子编号。按当前库的方法入口读回 ldci4 + ModHooks.HasHook。
$expectedHooks=[ordered]@{
    MODHelper='GetTarRoleModel','GetTarRoleModelAsync'
    ResourceReferenceRuntimeBridge='GetRes'
    ResourceLibraryHelper='HasRes'
    UICharGenPanel='OpenInternalAsync','GetEncounterTraits','_OnModelClick','CompleteCheck','CompleteCharacterCreationAsync'
    UICreateCharacterPanel='_InitInformationPage'
    RoleModel='PlayAnimation','PlayModelAnim','PlayMove','PlayIdle'
    UICharGenOccupationElement='Fresh'
    UICharGenTraitSwitchElement='Fresh'
    HallWorld='InitData','AddLibraryRole'
    RoleGrowthHelper='BuildRole'
    UICharGenSkillElement='FreshElemens'
}
$registered=[Collections.Generic.Dictionary[int,string]]::new()
foreach($class in $expectedHooks.Keys){
    $owner=$runtime.GetType($class) ?? $dat.GetType($class,$true)
    foreach($method in $expectedHooks[$class]){
        if($method -in 'AddLibraryRole','BuildRole'){
            $target=$owner.GetMethod($method,[type[]]@($runtime.GetType('RoleLibraryData')))
        }else{$target=$owner.GetMethod($method,($static -bor $inst -bor [Reflection.BindingFlags]::DeclaredOnly))}
        Assert-Vergil ($null -ne $target) "缺少 $class.$method"
        $bytes=$target.GetMethodBody().GetILAsByteArray()
        Assert-Vergil ($bytes.Length -ge 10 -and $bytes[0] -eq 0x20 -and $bytes[5] -eq 0x28) "钩子入口已变化 $class.$method"
        $check=$target.Module.ResolveMethod([BitConverter]::ToInt32($bytes,6))
        Assert-Vergil ($check.DeclaringType -eq $hooks -and $check.Name -ceq 'HasHook') "未识别原生钩子 $class.$method"
        $id=[BitConverter]::ToInt32($bytes,1)
        Assert-Vergil ($hooks::HasHook($id)) "漏注册 $class.$method ($id)"
        $registered.Add($id,"$class.$method")
    }
}
"已核对 $($registered.Count) 个当前版本的建卡及动作入口"
$files=Read-Value files
Assert-Vergil ($files.Count -eq 1+30+(Get-ChildItem -LiteralPath "$pkg\frames" -File).Count) '资源总数错误'
Assert-Vergil ($choice.Name -ceq '维吉里乌斯' -and $model.HeadIcons.Count -eq 5 -and $choice.HeadIconReferenece.Key -ceq 'vg945_inv_886531_portrait') '建卡头像错误'
function Test-VergilPrefix([string]$name,[object[]]$arguments,$expected){
    $hookId=($registered.GetEnumerator() | Where-Object Value -eq $name).Key
    $result=$null
    $pass=$hooks::InvokePrefix($hookId,$null,[ref]$arguments,[ref]$result)
    if($null -eq $expected){Assert-Vergil $pass "拦截了其他模型 $name";return}
    Assert-Vergil (!$pass) "模型回调未命中 $name"
    if($result -is [Threading.Tasks.Task]){$result=$result.Result}
    Assert-Vergil ($result -eq $expected) "模型结果异常 $name"
}
Test-VergilPrefix 'ResourceLibraryHelper.HasRes' @($choice.HeadIconReferenece) $true
foreach($method in 'GetTarRoleModel','GetTarRoleModelAsync'){
 Test-VergilPrefix "MODHelper.$method" @('vg945_investigator_v1') $model
 Test-VergilPrefix "MODHelper.$method" @('vg945_guide') $null
 Test-VergilPrefix "MODHelper.$method" @('valenna_investigator_v1') $null
}
$pkgKeys=@{}
foreach($line in [IO.File]::ReadAllLines("$pkg\animation.bytes")){
 $parts=$line.Split('|')
 $pkgKeys.Add($parts[0],$parts[2..($parts.Count-1)])
 foreach($row in $pkgKeys[$parts[0]]){
  $id,$px,$py,$ticks=$row.Split(',')
  $file=Invoke-Check FrameFile @(,$id)
   $bytes=[IO.File]::ReadAllBytes($file)
  $w=[Net.IPAddress]::NetworkToHostOrder([BitConverter]::ToInt32($bytes,16))
  $h=[Net.IPAddress]::NetworkToHostOrder([BitConverter]::ToInt32($bytes,20))
  Assert-Vergil ($bytes[0] -eq 137 -and $w -gt 0 -and $h -gt 0 -and [int]$px -ge 0 -and [int]$py -ge 0 -and [int]$px -le $w -and [int]$py -le $h -and [int]$ticks -gt 0) "贴图或锚点异常 $id"
 }
}
Assert-Vergil ($pkgKeys.walk_start.Count -eq 11 -and $pkgKeys.walk_end.Count -eq 11 -and $pkgKeys.run_start.Count -eq 9 -and $pkgKeys.run_end.Count -eq 9) '起停不完整'
Assert-Vergil ($pkgKeys.dodge.Count -eq 7 -and $pkgKeys.death[-1].StartsWith('down_5,')) '闪避或倒地动作不完整'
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
function Test-GamePrefix([string]$name,$instance,[object[]]$arguments){
    $hookId=($registered.GetEnumerator() | Where-Object Value -eq $name).Key
    $result=$null
    Assert-Vergil ($hooks::InvokePrefix($hookId,$instance,[ref]$arguments,[ref]$result)) "不应阻断原生流程 $name"
}
$null=Invoke-Check RegisterOptions @()
$null=Invoke-Check RegisterOptions @()
$marker=Read-Value marker
$career=Read-Value occupation
Assert-Vergil ($rm.Data.CareerFactory.Data.UGC.Count -eq 1 -and $rm.Data.TraitFactory.Data.UGC.Count -eq 1 -and $career.Id -eq 886532 -and $marker.Id -eq 886533 -and !$marker.IsCanCreateGet) '联动职业与特质登记异常'
Assert-Vergil ($career.Name.InputText -ceq '收尾人' -and $marker.Localization_Name.InputText -ceq '猩红视线') '职业与遭遇名称不符'
Assert-Vergil (!$career.Coin -and !$career.Parts -and !$career.BaseItems.Count -and !$career.SkillIdsAtMost.Count -and !$career.SkillIdsAtLeast.Count) '职业不应授予初始资源'
Assert-Vergil ($rm.Data.TraitFactory.Find(886533).Id -eq 886533 -and $rm.Data.CareerFactory.Find(886532).Id -eq 886532) '原生资料表找不到标记'
Assert-Vergil ($rm.Data.CreationFactory.Data.GetAll().Count -eq 1) '原生建卡列表应仅新增维吉里乌斯'
$p=[LocalLoader]::Blank($runtime.GetType('UICharGenPanel'))
$row=[LocalLoader]::Blank($runtime.GetType('UICharGenSkillElement'))
$row.ValueChange=$p.GetType().GetMethod('SetSkill',$inst).CreateDelegate($row.GetType().GetField('ValueChange').FieldType,$p)
$row.CurValue=40;$row.MinValue=10;$row.MaxValue=60;$p.SkillPoint=85
Test-GamePrefix UICharGenSkillElement.FreshElemens $row @()
Assert-Vergil ($row.MaxValue -eq 60) '无职业的技能上限被改写'
$p.CurCareer=$career
Test-GamePrefix UICharGenSkillElement.FreshElemens $row @()
Assert-Vergil ($row.MaxValue -eq 90 -and $row.CurValue -eq 40 -and $row.MinValue -eq 10 -and $p.SkillPoint -eq 85) '职业应仅改变技能分配上限'
$p.CurCareer=[Activator]::CreateInstance($career.GetType());$p.CurCareer.Id=1
foreach($max in 60,90){
    $row.MaxValue=$max
    Test-GamePrefix UICharGenSkillElement.FreshElemens $row @()
    Assert-Vergil ($row.MaxValue -eq $max) '切职业后不应干涉普通技能和擅长技能'
}
$p.CurCareer=$career
$p.Traits=[Activator]::CreateInstance($p.GetType().GetField('Traits').FieldType)
$p.CurCreationData=$choice
$list=[Activator]::CreateInstance($rm.Data.TraitFactory.Data.UGC.GetType())
$other=[Activator]::CreateInstance($marker.GetType());$other.Id=300
$list.Add($other)
$null=Invoke-Check Options @($p,[object[]]@('slot'),$list)
$null=Invoke-Check Options @($p,[object[]]@('slot'),$list)
Assert-Vergil ($list.Count -eq 2 -and $list[0].Id -eq 886533 -and $list[1].Id -eq 300) '专属遭遇应置顶且不重复'
$slot=[LocalLoader]::Blank($runtime.GetType('MOD.CharGenTraitData'))
$slot.Key='slot';$slot.TraitId=886533
$p.Traits.Add($slot)
$p.CurCreationData=[LocalLoader]::Blank($choice.GetType())
$null=Invoke-Check Options @($p,[object[]]@('slot'),$list)
$null=Invoke-Check Sanitize @($p)
Assert-Vergil ($list.Count -eq 1 -and $list[0].Id -eq 300 -and !$slot.TraitId -and $slot.Key -eq 'slot') '换模型后仍残留遭遇'
$d=[LocalLoader]::Blank($runtime.GetType('HeroRoleData'))
$d.Custom_RoleModelName=$choice.RoleModelName
$d.Custom_IconReference=$choice.HeadIconReferenece
$library=$runtime.GetType('ResourceLibraryHelper',$true)
Assert-Vergil ($d.HeadIcon.Key -ceq 'vg945_inv_886531_portrait' -and $library::HasRes($d.HeadIcon)) '卡片会跳过维吉里乌斯的头像'
Assert-Vergil ($library::HasRes($model.HeadIcons[0].IconResference)) '模型默认头像未能通过资源检查'
$foreign=[Activator]::CreateInstance($d.HeadIcon.GetType())
$foreign.Key='someone_else';$foreign.ReferenceType=$d.HeadIcon.ReferenceType
Assert-Vergil (Invoke-Check HasPortrait @($null,[object[]]@(,$foreign),$null)) '不应接管其他角色的头像'
$foreign.Key=$d.HeadIcon.Key;$foreign.ReferenceType=1018
Assert-Vergil (Invoke-Check HasPortrait @($null,[object[]]@(,$foreign),$null)) '不应接管其他资源类型'
$hero=$plugin.GetMethod('OurHero',$static)
Assert-Vergil ($hero.Invoke($null,@($d))) '未识别使用常态模型的调查员'
$d.Custom_RoleModelName='vg945_guide'
Assert-Vergil (!$hero.Invoke($null,@($d))) '误识别原伙伴模型'
$partner=[LocalLoader]::Blank($runtime.GetType('PartnerRoleData',$true))
$partner.Custom_RoleModelName=$choice.RoleModelName
Assert-Vergil (!$hero.Invoke($null,@($partner))) '误识别伙伴身份'
function Test-Identity([string]$method,$role){$plugin.GetMethod($method,$static).Invoke($null,@($role))}
$all=@(887421,887413,887414,887422,887416,887417,887418)
foreach($id in $all){
    $t=[Activator]::CreateInstance($marker.GetType());$t.Id=$id;$t.CachePath="test_$id"
    $rm.Data.TraitFactory.Data.UGC.Add($t)
}
$rm.Data.TraitFactory.Data.Invalidate()
foreach($bits in 0..7){
    $d=[LocalLoader]::Blank($runtime.GetType('HeroRoleData'))
    $d.Custom_RoleModelName=if($bits -band 4){$choice.RoleModelName}else{'other'}
    $d.Custom_ProfessionId=if($bits -band 2){886532}else{1}
    $d.Traits=[Activator]::CreateInstance($d.GetType().GetField('Traits').FieldType)
    foreach($id in 301,886533){
        if($id -eq 886533 -and !($bits -band 1)){continue}
        $v=[LocalLoader]::Blank($runtime.GetType('MOD_Dynamic_Trait'));$v.Id=$id;$d.Traits.Add($v)
    }
    $card=[LocalLoader]::Blank($runtime.GetType('RoleLibraryData'))
    $card.BaseData=$d
    $before=$d.Traits.Id -join ','
    Assert-Vergil ((Test-Identity Qualifies $d) -eq ($bits -eq 7)) "建卡判断异常 $bits"
    Assert-Vergil (!(Test-Identity Linked $d)) '空标记触发战斗身份'
    Test-GamePrefix HallWorld.AddLibraryRole ([LocalLoader]::Blank($runtime.GetType('HallWorld'))) @(,$card)
    if($bits -eq 7){
        Assert-Vergil (($d.Traits.Id -join ',') -ceq ('301,'+($all -join ','))) '正式特质没有正确替换标记'
        Assert-Vergil (@($d.Traits|Where-Object {$_.Id -ne 301 -and (!$_.IsInitGet -or [int]$_.CurrentState -ne 1)}).Count -eq 0) '特质状态不正确'
    }else{Assert-Vergil (($d.Traits.Id -join ',') -eq $before) "未选齐却获得了能力 $bits"}
    $keys=$d.Traits.SourceKey -join ','
    Test-GamePrefix RoleGrowthHelper.BuildRole $null @(,$card)
    Assert-Vergil (($d.Traits.SourceKey -join ',') -eq $keys -and (Test-Identity Linked $d) -eq ($bits -eq 7)) '重复读档改变身份'
}
'八种建卡组合、换模型清理、正式视线和重复读取通过'
$gear=$asm.GetType('Vergil945.Gear',$true)
$fix=$gear.GetMethod('FixProjection',$static)
$fix.Invoke($null,@($d))
Assert-Vergil (!$d.RoleMythicalItemDatas.Count) '覆盖了调查员神话栏'
$partner.Id=887420
$fix.Invoke($null,@($partner))
$fix.Invoke($null,@($partner))
Assert-Vergil ($partner.RoleMythicalItemDatas.Count -eq 1 -and $partner.RoleMythicalItemDatas[0].MythicalId -eq 887410) '伙伴神话栏补齐失败'
# 使用实际业务入口和原生类型，仅用内存背包接管涉及 Unity 场景的增删操作。
Add-Type -TypeDefinition @'
using System;
using System.Collections;
using System.Threading.Tasks;
using System.Runtime.CompilerServices;
public static class VergilInventory {
    public static IList Hands, Bag;
    public static object Fail;
    public static int Count;
    public static bool Remove(object self,object[] a,ref object result){
        Count++;
        for(int i=0;i<Hands.Count;i++)if(ReferenceEquals(Hands[i],self))Hands[i]=null;
        Bag.Add(self);result=Task.CompletedTask;return false;
    }
    public static bool Wear(object self,object[] a,ref object result){
        Count++;
        if(!ReferenceEquals(Fail,self)){
            int slot=(int)a[1];while(Hands.Count<=slot)Hands.Add(null);
            if(Hands[slot]!=null||!Bag.Contains(self))throw new Exception("覆盖或丢失武器");
            Bag.Remove(self);Hands[slot]=self;
        }
        result=Task.CompletedTask;return false;
    }
    public static bool AddSkill(object self,object[] a,ref object result){
        var list=(IList)self.GetType().GetField("BattleSkills").GetValue(self);
        var row=RuntimeHelpers.GetUninitializedObject(list.GetType().GetGenericArguments()[0]);
        row.GetType().GetField("Id").SetValue(row,a[0]);
        list.Add(row);result=Task.CompletedTask;return false;
    }
}
'@
foreach($spec in 'MOD_Dynamic_Item,UnEquipWeapon,Remove','MOD_Dynamic_Item,EquipWeapon,Wear','RoleData,AddBattleSkill,AddSkill'){
    $type,$method,$handler=$spec.Split(',')
    $site=$runtime.GetType($type).GetMethod($method,$inst)
    $il=$site.GetMethodBody().GetILAsByteArray()
    Assert-Vergil ($il[0] -eq 32) "原生方法入口变化 $method"
    $cb=[VergilInventory].GetMethod($handler).CreateDelegate($dat.GetType('ProjectX.Modding.ModPrefixHandler'))
    $null=$hooks::RegisterById([BitConverter]::ToInt32($il,1),$cb,$null,'test.vergil.inventory',$null,0)
}
function New-TestWeapon([int]$id){
    $equip=[LocalLoader]::Blank($weapon.GetType())
    $equip.Id=$id+1000000
    $def=[Activator]::CreateInstance($item.GetType())
    $def.ItemId=$id
    $equip.GetType().GetField('_config',$inst).SetValue($equip,$def)
    return $equip
}
$equipBoth=$gear.GetMethod('EquipBoth',$static)
$actor=[LocalLoader]::Blank($runtime.GetType('Game.BattleRole'))
$actor.GetType().GetField('CreateData',$inst).SetValue($actor,$d)
foreach($count in 0,1,2,3){
    foreach($fail in $true,$false){
        $hands=[Activator]::CreateInstance($equipBoth.GetParameters()[2].ParameterType)
        $bag=[Activator]::CreateInstance($hands.GetType())
        [VergilInventory]::Hands=$hands;[VergilInventory]::Bag=$bag
        $sword=New-TestWeapon 887410
        $bag.Add($sword)
        if($count -gt 0){$hands.Add((New-TestWeapon 1))}
        if($count -eq 2){$hands.Add((New-TestWeapon 2))}
        if($count -eq 3){$hands.Add($hands[0])}
        [VergilInventory]::Fail=if($fail){$sword}else{$null}
        $task=$equipBoth.Invoke($null,@($actor,$sword,$hands,$bag))
        $task.GetAwaiter().GetResult()|Out-Null
        if($fail){
            Assert-Vergil ($bag.Count -eq 1 -and $bag.Contains($sword) -and (!$count -or $hands[0].Config.ItemId -eq 1) -and ($count -ne 2 -or $hands[1].Config.ItemId -eq 2)) '原武器没有还原'
        }else{
            $calls=[VergilInventory]::Count
            $equipBoth.Invoke($null,@($actor,$sword,$hands,$bag)).GetAwaiter().GetResult()|Out-Null
            Assert-Vergil ($calls -eq [VergilInventory]::Count -and $hands[0] -eq $sword -and $bag.Count -eq @(0,1,2,1)[$count]) '发生重发或换装错误'
        }
    }
}
$skills=$gear.GetMethod('EnsureSkills',$static)
$d.BattleSkills=[Activator]::CreateInstance($d.GetType().GetField('BattleSkills').FieldType)
$skills.Invoke($null,@($d)).GetAwaiter().GetResult()|Out-Null
Assert-Vergil (!$d.BattleSkills.Count) '抢在原生前初始化技能'
$d.BattleSkills.Add($skill)
1..2|ForEach-Object {$skills.Invoke($null,@($d)).GetAwaiter().GetResult()|Out-Null}
Assert-Vergil (($d.BattleSkills.Id -join ',') -eq ($skill.Id.ToString()+',887401,887402,887403,887404,887405,887406,887407,887408,887409,887419')) '入本技能缺失或重复'
$hooks::UnregisterOwner('test.vergil.inventory')
'空手、单手、满槽、双手、穿戴失败回退和入本技能补全通过'
$profile=$asm.GetType('Vergil945.Plugin',$true).GetMethod('CreateProfile',$static).Invoke($null,$null)
$busAsm=$profile.GetType().Assembly
$api=$busAsm.GetType('BusCombat.BusApi',$true)
$owner=$api::Register('test.vergil.profile',$profile)
try{
    Assert-Vergil ($api::IsPartnerMythicalItemLocked(887420,887410)) '伙伴投影可被替换'
    Assert-Vergil (!$api::IsPartnerMythicalItemLocked(887400,887410) -and !$api::IsPartnerMythicalItemLocked(887420,885112)) '误锁其他神话物品'
    $tags=$busAsm.GetType('BusCombat.SettlementItemTags',$true)
    $swordTable=(Get-Content -Raw -Encoding UTF8 -LiteralPath "$Package/Project_Depersonal/Assets/Resources/Config/Game/Item/887410.txt"|ConvertFrom-Json -Depth 72).Data.value
    $def=[Activator]::CreateInstance($item.GetType())
    $def.TagList=[Collections.Generic.List[string]]::new()
    foreach($tag in $swordTable.TagList){$def.TagList.Add($tag)}
    $def.MythicalId=$swordTable.MythicalId
    $seen=[Collections.Generic.HashSet[int]]::new()
    $collect=$tags.GetMethod('TryCollect',$static)
    Assert-Vergil (!$collect.Invoke($null,@($seen,$def)) -and !$seen.Count) '短剑进入神话物品结算'
    $def.TagList.Clear()
    Assert-Vergil ($collect.Invoke($null,@($seen,$def))) '标签对照组未能进入结算'
}finally{$owner.Dispose()}
Assert-Vergil (!$api::IsPartnerMythicalItemLocked(887420,887410)) '注销后仍锁定神话物品'
'伙伴神话槽锁定、注销解锁与短剑结算排除通过'
$obj.Dispose()
Assert-Vergil ($rm.Data.CareerFactory.Data.UGC.Count -eq 0 -and !$rm.Data.TraitFactory.Data.UGC.Contains($marker)) '卸载残留职业或遭遇'
Assert-Vergil (!$rm.Data.CreationFactory.Data.UGC.Count -and !(Read-Value active) -and !$files.Count) '卸载仍有建卡项或缓存'
foreach($id in $registered.Keys){Assert-Vergil (!$hooks::HasHook($id)) "卸载残留 $($registered[$id])"}
'维吉尔常态调查员的 20 组动作、资源、建卡菜单、头像、伙伴隔离和卸载均通过'
