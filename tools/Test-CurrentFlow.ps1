#Requires -Version 7.2
# 单独用 pwsh -File 调用，避免替身类型进入其他验证或开发进程。
param([string]$Game='E:/SteamLibrary/steamapps/common/Depersonalization',
      [string]$Core='E:/SteamLibrary/steamapps/workshop/content/1477070/2925170762/BepInEx/core',
      [string]$HotfixRoot)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=$OutputEncoding=[Text.UTF8Encoding]::new($false)
[Diagnostics.Process]::GetCurrentProcess().PriorityClass='BelowNormal'
$env:DOTNET_PROCESSOR_COUNT=1
$root=Split-Path -Parent $PSScriptRoot
$a="$root/mods/多行动槽"
$b="$root/mods/可视化攻击目标"
$bus="$root/mods/巴士战斗框架"
$p1="$b/temp/可直接删除/正式版接口检查"
$hot=& "$bus/IL2CPP/Resolve-GameCode.ps1" -Game $Game -HotfixRoot $HotfixRoot
$new="$hot/Project.Scripts.Runtime.dll.bytes"
[void][reflection.assembly]::LoadFrom("$Core/Mono.Cecil.dll")
$md=[Mono.Cecil.AssemblyDefinition]::ReadAssembly($new).MainModule
$assertions=[collections.generic.list[string]]::new()
function Test-ExactValue($label,$value,$expect){if($value -ne $expect){throw "$label current=$value expected=$expect"};$assertions.Add("$label=$expect")}
function Read-Calls($owner,$method){$typ=$md.GetType($owner);$state=$typ.NestedTypes|Where-Object Name -like "<$method>*";Test-ExactValue "$owner.$method" @($state).Count 1;($state.Methods|Where-Object Name -eq MoveNext).Body.Instructions|Where-Object {$_.Operand -is [Mono.Cecil.MemberReference]}|ForEach-Object {$_.Operand.ToString()} }
$calc=Read-Calls CoreHelper CalculationDamage
Test-ExactValue '附加伤害' @($calc -match 'RoleData::GetAdditionalDamageValue\(').Count 1
Test-ExactValue '攻击百分比' @($calc -match 'RoleData::CauseDamageChangePercentData').Count 2
$hp=Read-Calls Game.BattleRole SetDamageCore
Test-ExactValue '荆棘分割' @($hp -match 'GameNetRoleTrigger::Attr\(Game.BattleRole,System.Boolean,MOD.ChangeAttrData,System.String,System.Boolean,System.Boolean,Game.BattleRole,System.Boolean\)').Count 1
$san=Read-Calls RoleData _ChangeAttr
Test-ExactValue '精神消耗' @($san -match 'RoleParamVariableData.1<ERoleExtraAttribute>::GetValue\(RoleData\)').Count 1
$dodge=Read-Calls BattleActiveBehaviorData DiceShowAndTriggerEffectProcess
Test-ExactValue '闪避反击' @($dodge -match 'CoreHelper::StrickBackProcess\(Game.BattleRole,Game.BattleRole,System.Boolean\)').Count 2
foreach($row in @(@('RoleData','CheckCrazyTraitState','MOD.TraitData','::Type'),@('RoleData','CheckCrazyTraitState','MOD_Dynamic_Trait','::get_IsCrazyTrait'),@('TraitHelper','WakeCrazyTrait','MOD_Dynamic_Trait','::get_IsCrazyTrait'))){
 $tests=@($md.GetType($row[0]).NestedTypes.Methods |Where-Object {$_.Name -like "<$($row[1])>b__*" -and $_.ReturnType.FullName -eq 'System.Boolean' -and $_.Parameters.Count -eq 1 -and $_.Parameters[0].ParameterType.FullName -eq $row[2] -and ($_.Body.Instructions.Operand -match $row[3])})
 Test-ExactValue "$($row[0]).$($row[1]).$($row[2])" $tests.Count 1
}
$traits=($md.GetType('UICharacterTraitInfoPage').Methods|Where-Object Name -eq 'Open').Body.Instructions
Test-ExactValue '特质页' @($traits|Where-Object {$_.Operand -match 'RoleData::Traits$'}).Count 1
$viz=[Mono.Cecil.AssemblyDefinition]::ReadAssembly("$p1/AttackTargetVisualizer.dll").MainModule
$fields=@{ArrowLayer='_specs,_selfSpecs,_roles,_desc,Graphic,SelfGraphic,Canvas,SelfCanvas';ArrowSpec='From,To,Color,Dashed,Straight,Head,PS1';ArrowStyle='Clash,TechniqueClash,Interference,ArcFactor,ArcMin,ArcMax'}
foreach($name in $fields.Keys){ $type=$viz.GetType("AttackTargetVisualizer.$name");foreach($member in $fields[$name].Split(',')){Test-ExactValue "$name.$member" @($type.Fields|Where-Object Name -eq $member).Count 1}}
$layer=$viz.GetType('AttackTargetVisualizer.ArrowLayer');foreach($name in 'GetSkillSlotRect','PickColor','DuelSideColor','IsAttackLike','IsTechniqueAction','IsRange','TryGetRoleTopScreen','Collect'){Test-ExactValue "ArrowLayer.$name" @($layer.Methods|Where-Object Name -eq $name).Count 1}
Test-ExactValue '采样曲线' @($viz.GetType('AttackTargetVisualizer.ArrowGraphic').Methods|Where-Object {$_.Name -eq 'SampleCurve' -and ($_.Parameters.ParameterType.FullName -join ',') -eq 'UnityEngine.Vector2,UnityEngine.Vector2,UnityEngine.Vector2,System.Single'}).Count 1
$exec=Read-Calls Game.BattleFightContent OnCalculationResult
Test-ExactValue '逐槽出手' @($exec -match '::ExecuteCurrentRoleAction\(').Count 1
$flow=Read-Calls Game.BattleFightContent ExecuteCurrentRoleActionCore
Test-ExactValue '原生动作执行' @($flow -match 'BattleActiveBehaviorData::Run\(').Count 1
foreach($name in 'CanEditManualActionSelection','HasPendingNextWave','ExecuteCurrentRoleAction'){Test-ExactValue "BattleFightContent.$name" @($md.GetType('Game.BattleFightContent').Methods|Where-Object Name -eq $name).Count 1}
$click=Read-Calls UIBattlePanel _OnClickBattleSkillSelectElement
Test-ExactValue '技能选中' @($click -match 'GameRoleCommand::PrepareBattleSkill\(').Count 1
$prepare=Read-Calls GameRoleCommand PrepareBattleSkillCore
Test-ExactValue '服务器装备' @($prepare -match 'BattleActiveBehaviorData::ServerEquipSkill\(').Count 1
$card=Read-Calls BattleActiveBehaviorData EquipSkill
Test-ExactValue '临时手牌' @($card -match 'BattleActiveBehaviorData::TemporarySkillData').Count 1
$original=($md.GetType('BattleActiveBehaviorData').Methods|Where-Object Name -eq 'get_BattleSkillData').Body.Instructions
Test-ExactValue '牌实例优先' ([bool](($original|Where-Object {$_.Operand -match 'BattleActiveBehaviorData::TemporarySkillData'}|Select-Object -First 1).Offset -lt ($original|Where-Object {$_.Operand -match 'RoleData::BattleSkills'}|Select-Object -First 1).Offset)) $true
# 巴士/里恩映射到的异步伤害方法和终局选技入口。直接检查 IL，不假定固定偏移。
$machine=$md.GetType('CoreHelper').NestedTypes|Where-Object Name -like '<CalculationDamage>*'
foreach($name in 'source','target','damageData','addData'){
    Test-ExactValue "伤害参数 $name" @($machine.Fields|Where-Object Name -eq $name).Count 1
}
$body=($machine.Methods|Where-Object Name -eq MoveNext).Body.Instructions
function Find-CallIndex($name){
    for($i=0;$i -lt $body.Count;$i++){
        if($body[$i].Operand -is [Mono.Cecil.MethodReference] -and $body[$i].Operand.Name -eq $name){return $i}
    }
    throw "未找到 $name"
}
$lethal=Find-CallIndex GetRoleExtraAttrMaxValue
$roll=Find-CallIndex GetDiceResult
$bonus=Find-CallIndex GetAdditionalGetDamageValue
$armor=Find-CallIndex CalculateReducDamage
$percent=Find-CallIndex GetDamageChangeElements
Test-ExactValue '致命伤害加一' $body[$lethal+1].OpCode.Name 'ldc.i4.1'
Test-ExactValue '致命伤害加法' $body[$lethal+2].OpCode.Name 'add'
Test-ExactValue '伤害骰绝对值' $body[$roll+1].Operand.Name 'Abs'
Test-ExactValue '顺序' ($roll -lt $bonus -and $bonus -lt $armor -and $armor -lt $percent) $true
$sum=$body[($bonus+1)..($armor-1)]|Where-Object {$_.OpCode.Name -eq 'add'}|Select-Object -First 1
Test-ExactValue '伤害小计存回字段' $sum.Next.OpCode.Name 'stfld'
Test-ExactValue '小计类型' $sum.Next.Operand.FieldType.FullName 'System.Int32'
Test-ExactValue '护甲前附加参数' $body[$armor-1].Operand.Name 'addData'
Test-ExactValue '攻击/受击分离' @($calc -match '::GetDamageChangeElements\(').Count 2
$phase=Read-Calls Game.BattleFightContent ServerEnterPhase
Test-ExactValue '回合状态' ([bool]($phase -match 'GameNetRoleTrigger::Buff\(Game.BattleRole,')) $true
$hud=Read-Calls HUDElement ShowRoleBuff
Test-ExactValue '待生效状态' @($hud -match 'RoleData::BuffList$').Count 2
$settle=Read-Calls Game.BattleSettlementContext Commit
Test-ExactValue '延迟跳字' @($settle -match 'GameplayPresentationSync::ShowBattleHudNum\(').Count 1
Test-ExactValue '单机战局' @($md.GetType('CoreHelper').Methods|Where-Object Name -eq 'GetLocalPlayerFightContent').Count 1
Test-ExactValue '对抗骰缓存' @($md.GetType('BattleActiveBehaviorData').Fields|Where-Object Name -eq '_targetDices').Count 1
foreach($name in '_OnClickReorganizeEquipButton','_OnClickReorganizeItemButton'){
    Test-ExactValue $name @($md.GetType('UIBattlePanel').Methods|Where-Object {$_.Name -eq $name -and $_.ReturnType.Name -eq 'Task'}).Count 1
}
foreach($name in '_OnClickActionTypeButton','_ShowSkillSelectMenu'){
    $menu=Read-Calls UIBattlePanel $name
    # #78 将点击时的选技检查拆到了 Core，重绘仍从同一入口取牌。
    if($name -eq '_OnClickActionTypeButton' -and $menu -match 'UIBattlePanel::_OnClickActionTypeButtonCore\('){
        $menu=Read-Calls UIBattlePanel '_OnClickActionTypeButtonCore'
    }
    Test-ExactValue "终局选技 $name" ([bool]($menu -match 'UIBattlePanel::GetAvailableBattleSkills\(')) $true
}
$getCards=($md.GetType('UIBattlePanel').Methods|Where-Object Name -eq 'GetAvailableBattleSkills').Body.Instructions
$exec=Read-Calls Game.BattleFightContent ExecuteCurrentRoleActionCore
$exec=$exec -join '|'
Test-ExactValue '普通行动先执行再留档再触发行动结束' ($exec -match 'BattleActiveBehaviorData::Run\(.*BattleFightContent::SaveRoleSkillSelectRecord\(.*BattleRole::ActionEnd\(') $true
foreach($pair in @(@('MOD.Buff_TriggerBattleActionEffect','OnAction'),@('BattleSkillEvent.TriggerBattleActionEffect','RunCore'))){
 $calls=Read-Calls $pair[0] $pair[1]
 Test-ExactValue "$($pair[0]) 仍读取上次记录" ([bool]($calls -match 'BattleRole::LastSkillRecord')) $true
}
$manual=Read-Calls UIBattlePanel _OnClickUseLastSkillButtonCore
Test-ExactValue '重复按钮仍通过原生选技' ([bool]($manual -match 'GameRoleCommand::PrepareBattleSkill\(')) $true
Test-ExactValue '终局菜单实际经过战局选牌' @($getCards|Where-Object {$_.Operand -match 'Game.BattleFightContent::GetAvailableBattleSkills\(Game.BattleRole,System.String\)'}).Count 1
"正式版 IL 与反射核对通过 $($assertions.Count) 项"
$viz.Dispose()
$md.Dispose()
$src=@'
using System;using System.Reflection;using System.Linq;using System.Collections.Generic;using System.Threading.Tasks;
using Game;using Game.SkillData;using MOD;using BusCombat;using DuoActionSlot;
namespace MOD { public enum EBuffTriggerType{ BeforeRoundStart,ActionEnd } public enum EBattleSkillTrigger{ ActionStart,RoundStart } public enum EBattleActionType{Attack,Skill} }
namespace BattleSkillEvent {public class ParamTransmitionData{} public class TriggerBattleActionEffect {public bool UseLastSkillRecord;public int TargetType;}}
namespace MOD {public class Buff_TriggerBattleActionEffect {public bool UseLastRecord,IsAfferentTarget;public int TargetType;}}
public class BuffData{}
public class HeroSkillRecord {public EBattleActionType ActionType; public BattleSkillData BattleSkillData;}
public class PrefabSingleton<T> where T:new(){public static T Instance=new();}
public class UIMsgHintPanel{public Task ShowPopup(string key,bool needClick)=>Task.CompletedTask;}
namespace UnityEngine { public static class Debug {public static string Latest; public static void Log(string text)=>Latest=text;} }
public enum ERoleType { Hero,Partner }
public class RoleData {
 public int ConfigId,Custom_ProfessionId; public string Custom_RoleModelName;
 public ModelRef Custom_ModelReference; public List<Trait> Traits=new();
 public ERoleType RoleType; public List<Weapon> Weapons=new(); public List<BattleSkillData> BattleSkills=new();
}
public class Trait {public int Id;}
public class ModelRef {public string Key;}
public class HeroRoleData:RoleData {}
public class PartnerRoleData:HeroRoleData {}
public class RienInvestigator {}
namespace ProjectX.Modding {
 public class Loaded {public object Instance;}
 public static class RuntimeModLoader {public static readonly List<Loaded> LoadedMods=new();}
}
public class Weapon {public int Id;}
public class SkillConfig {public EBattleActionType ActionType;}
namespace Game.SkillData {
 public class BattleSkillData {
 public SkillConfig Config=new();
 public string SourceKey,RoleKey; public int Id; public bool IsMonsterSkill;
 public BattleRole Role=>Sim.Role;
 public List<string> Tags=new(),SourceKeyRecord=new(); public List<int> CoverList=new();
 }
}
namespace Game {
public enum EFightPhase { ResultStage }
public enum EFightResult { None }
public class GameBattleRecord {}
public class BattleFightContent {
 public int Round=1; public List<BattleRole> Allies=new(), CurWaveEnemies=new();
 public bool IsRestartBattleBreak,IsGiveUpBattleBreak,IsFightOver, IsSpecialBattleActive; public EFightResult CurrentResult;
 public bool IsPlayerOperatedBattleRole(BattleRole r)=>false;
 public GameBattleRecord BattleRecord=new(); public void UninstallOnRestart(){} public void UnInstall(){}
 public void UpdateControlRoleOnRoundStart(){} public void ServerEnterPhase(){}
 public List<int> Log=new();public Action Extra;
 private async Task<bool> ExecuteCurrentRoleAction(BattleRole r, Action<BattleActiveBehaviorData> done){
 var action=r.CurrentBehaviourData; await Task.Yield(); if(!object.ReferenceEquals(r.CurrentBehaviourData,action))throw new Exception("concurrent");
 Log.Add(action.Id); done?.Invoke(action);Extra?.Invoke();return true; }
 private static bool HasPendingNextWave(GameBattleRecord record)=>false;
 public Task CheckFightOver(bool includeRound)=>Task.CompletedTask;
}
public class BattleRole {
 public HeroSkillRecord LastSkillRecord;
 public RoleData Data=new(); public bool IsSummonRole;
 public bool IsAlly=true,IsDeath,IsEscape,IsUnableAct,SkipBattleAction;public string Key="actor";
 public BattleFightContent CurFightContent=>Sim.Fight; public BattleActiveBehaviorData CurrentBehaviourData;
 public void TriggerBuffs(){} public void ServerActionSelect(){} public void ActionStart(){}
 public async Task<bool> ServerOnSelectBehaviorAction(){await Task.Yield();CurrentBehaviourData.Chosen=true;return true;}
}
}
public class GameNetRoleTrigger{public void RoundStart(){}public void Buff(){}public void EnterModule(){}}
public class GameNetRoleTriggerDispatcher{public void TriggerEnterModuleFlow(){}}
public class DiceResultData{}
public class BattleActiveBehaviorData {
 public BattleSkillData TemporarySkillData;
 public Task UnEquipSkill(bool update)=>Task.CompletedTask;
 public bool Chosen,ActionFinish; public int Id;public string Key="actor";
 public EBattleActionType ActionType;public BattleRole Self=>Sim.Role;public BattleSkillData BattleSkillData;
 public Task Clear()=>Task.CompletedTask;
 public Task ConfirmNPCFinalTargets()=>Task.CompletedTask;
 public Task TriggeOptionEffect(EBattleSkillTrigger trigger,object data)=>Task.CompletedTask;
}
public class GameRoleCommand{public void PrepareBattleSkill(){}}
public class BattleSkillSelectElement{
 public EBattleActionType ActionType;public BattleSkillData SkillData;public bool KeepVisibleWhenUnavailable;
 public void SetMasked(bool v){}public void SetSkillElement(){}
}
public class SkillInfoElementData{
 public string RoleKey,SkillSourceKey;public object Targets,ConditionTable;public BattleSkillData Skill=>Sim.Get(this);
}
public class UIBattlePanel{}
public class CurrentGame{public static BattleFightContent FightContent=>Sim.Fight;}
public class CoreHelper{
 public static BattleFightContent FightContent=>Sim.Fight; public static BattleRole BattleHeroInfo=>Sim.Role;
 public static bool IsInBattle=true,IsInNetworkWorld=false;
}
namespace BusCombat {
 public enum SkillTag { None, Ultimate }
 public static class SupportDefense { public static SkillTag SkillTags(int id)=>ReplayScope.Limited(id)||id==818181?SkillTag.Ultimate:SkillTag.None; }
 public class BusPlugin{
  public static string Expected;
  public static void LogError(string s){if(Expected==null||!s.Contains(Expected))throw new Exception(s);Expected=null;}
 }
 public class Sprite{} public record struct Color32(byte r, byte g, byte b, byte a); public class Image{}
 public sealed partial class BusProfile {
  public object DamageBonus,BeforeReduction,SkillFrameVisible;public bool SkillFramesOnly;
 }
 public static partial class BusApi {
  internal static IEnumerable<BusProfile> Profiles=>All.Values.Select(r=>r.Profile);
  static void CopyRules(BusProfile a,BusProfile b){}
 }
 public class BusActionWarning{public static Func<BattleRole,int> GetSlotCount=r=>Sim.State.SlotCount;public static Func<BattleRole,int,BattleActiveBehaviorData> GetSlotData=(r,i)=>Sim.State.GetData(i);}
}
namespace DuoActionSlot {
 internal static class DuoActionSlotPlugin {public static bool ModEnabled=true;public class Config{public bool Value;}public static Config EachSlotBuffs=new();public static void LogError(string s)=>throw new Exception(s);}
 internal static class SlotManager {
 public static SlotState Peek(BattleRole r)=>r==Sim.Role?Sim.State:null;public static void MarkDirty(BattleRole r){}
 public static void RecalculateAll(string s){}public static bool IsEmptyAction(BattleActiveBehaviorData d)=>!d.Chosen;
 public static void SetChosen(BattleRole r,int i,bool selected)=>Sim.State.Slots[i].Chosen=selected;
 public static void SetExecuted(BattleRole r,int i)=>Sim.State.Slots[i].Executed=true;
 }
}
namespace HarmonyLib{
 public static class Priority {public const int First=800;}
 public class HarmonyPriority:Attribute {public HarmonyPriority(int value){}}
 public enum MethodType{Getter}
 public class HarmonyPatch:Attribute {public HarmonyPatch(Type t,string n){} public HarmonyPatch(Type t,string n,MethodType mt){} public HarmonyPatch(Type t,string n,Type[] args){}}
 public static class AccessTools{
 public static MethodInfo Method(Type t,string n)=>t.GetMethod(n,BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Instance|BindingFlags.Static);
 public static T MethodDelegate<T>(MethodInfo method)where T:Delegate=>method.CreateDelegate<T>();
 }
}
public class Sim{
 // 强制出现内容相等的两个对象，检查牌堆是否真正按引用分开。
 sealed class SameRole:BattleRole {
  public override int GetHashCode()=>1;
  public override bool Equals(object other)=>other is SameRole;
 }
 // RIEN_IDENTITY
 public static BattleFightContent Fight=new(); public static BattleRole Role=new();
 internal static SlotState State;static int Tests;
 static BattleSkillData Canon=new(){Id=10,RoleKey="actor",SourceKey="skill10"};
 static object Call(Type type,string n,params object[] p)=>type.GetMethod(n,BindingFlags.NonPublic|BindingFlags.Public|BindingFlags.Static).Invoke(null,p);
 static Type C(string n)=>typeof(AttackHand).GetNestedType(n,BindingFlags.NonPublic);
 internal static BattleSkillData Get(SkillInfoElementData row){
 object[] a={row,Canon};Call(C("ResolveMenuCard"),"Postfix",a);return (BattleSkillData)a[1];}
 static void Assert(bool b,string s){if(!b)throw new Exception("FAIL "+s);Tests++;}
 static void Init(){State=new(){Role=Role,LastCalcRound=Fight.Round};for(int i=0;i<3;i++)State.Slots.Add(new(){Data=new(){Id=i}});State.SetPointer(Role,0);}
 static BattleSkillData Bind(BattleSkillSelectElement button,SkillInfoElementData row){
 Call(C("BindCardButton"),"Prefix",button,row);object[] a={button,Canon};Call(C("ResolveCardButton"),"Postfix",a);return button.SkillData=(BattleSkillData)a[1];}
 static async Task<BattleSkillData> Equip(){
 await Task.Yield();object[] p={Role.CurrentBehaviourData,Canon.SourceKey,null,null};Call(C("EquipCard"),"Prefix",p);
 if(p[2] is BattleSkillData card){
   Role.CurrentBehaviourData.TemporarySkillData=card;
   Call(C("EquipCard"),"Postfix",Role.CurrentBehaviourData,card,Task.CompletedTask,p[3]);
 }
 return p[2] as BattleSkillData;}
 static async Task RunSlots(){
 object[] p={Fight,Role,null,null};Assert(!(bool)Call(typeof(Patch_OnCalculationResult),"Prefix",p),"take control");await (Task<bool>)p[3];}
 public static async Task<string> Run(){
 Init();
 Role.Data.Weapons.Add(new(){Id=885111});Role.Data.Weapons.Add(new(){Id=885113});
 var ordinary=new List<SkillInfoElementData>{new(),new(),new(),new()};
 var beforeMenu=ordinary.ToArray();
 object[] menu={ordinary,EBattleActionType.Attack,false,1,true,false,false,null};
 Call(C("BindAttackMenu"),"Prefix",menu);Call(C("BindAttackMenu"),"Postfix",ordinary,menu[7]);
 Assert(ordinary.SequenceEqual(beforeMenu),"normal investigator keeps all original menu rows");
 Assert(UnityEngine.Debug.Latest.Contains("885111,885113"),"both weapons traced");
 menu[2]=true;Call(C("BindAttackMenu"),"Prefix",menu);
 Assert(ordinary.All(AttackHand.MayCollapse)&&ordinary.SequenceEqual(beforeMenu),"masked batch kept for native collapse");
 menu[6]=true;Call(C("BindAttackMenu"),"Prefix",menu);
 Assert(!ordinary.Any(AttackHand.MayCollapse),"Tab shows unavailable skills");
 const int partnerId=886101;
 var config=new BusProfile();
 var deck=config.Hands[partnerId]=new Deck(3).Add(10,3);
 deck.Eligible=x=>!x.IsEscape;
 config.BindHand(partnerId,x=>IsRienInvestigator(x.Data));
 using var reg=BusApi.Register("test.hand",config);
 config.Hands.Clear(); deck.Cards.Clear();
 var partner=new SameRole{Data=new PartnerRoleData{ConfigId=partnerId}};
 var hero=new HeroRoleData{Custom_RoleModelName=InvestigatorModel,Custom_ProfessionId=InvestigatorCareer};
 Role=new SameRole{Data=hero};Init();
 var mods=ProjectX.Modding.RuntimeModLoader.LoadedMods;
 mods.Add(new(){Instance=new RienInvestigator()});
 Assert(AttackHand.Get(new BattleRole{Data=new HeroRoleData()})==null,"ordinary hero stays native");
 Assert(AttackHand.Get(Role)==null,"no trait");
 hero.Traits.Add(new(){Id=Father});hero.Traits.Add(new(){Id=886149});
 mods.Clear();Assert(AttackHand.Get(Role)==null,"model unloaded");
 mods.Add(new(){Instance=new RienInvestigator()});
 hero.Custom_ProfessionId=0;Assert(AttackHand.Get(Role)==null,"wrong profession");
 hero.Custom_ProfessionId=InvestigatorCareer;hero.Custom_RoleModelName="other";
 Assert(AttackHand.Get(Role)==null,"wrong model");
 hero.Custom_RoleModelName=null;hero.Custom_ModelReference=new(){Key=InvestigatorModel};
 Role.IsEscape=true;Assert(AttackHand.Get(Role)==null,"eligibility also applies to bindings");Role.IsEscape=false;
 Role.IsAlly=false;Assert(AttackHand.Get(Role)==null,"hostile role");Role.IsAlly=true;
 var bad=new BusProfile();bad.BindHand(partnerId,x=>true);
 try{BusApi.Register("test.other",bad);throw new Exception("foreign deck");}catch(ArgumentException){}
 try{bad.BindHand(0,x=>true);throw new Exception("zero deck");}catch(ArgumentOutOfRangeException){}
 var other=new BusProfile();other.Hands[9]=new Deck(1).Add(11);other.BindHand(9,x=>true);
 using(BusApi.Register("test.other",other)){
  BusPlugin.Expected="多套手牌";
  Assert(AttackHand.Get(Role)==null && BusPlugin.Expected==null,"ambiguous fallback");
  Assert(AttackHand.Get(partner).Count==3,"fixed role first");
 }
 var mate=AttackHand.Get(partner);
 var second=AttackHand.Get(new SameRole{Data=hero});
 Assert(mate.Count==3 && second.Count==3 && mate!=second && hero.ConfigId==0,"independent hands without ID change");
 var rows=new List<SkillInfoElementData>{new()};Assert(AttackHand.ShowCards(rows,Role)&&rows.Count==3,"3 cards");
 var hand=AttackHand.Get(Role);var button=new BattleSkillSelectElement();
 var card=Bind(button,rows[1]); Assert(hand.SlotOf(card)==1&&card!=rows[0].Skill&&card!=Canon,"distinct");
 object[] click={Role,EBattleActionType.Attack,card,true,null,null};Call(C("SelectCard"),"Prefix",click);
 var equip=Equip();Call(C("SelectCard"),"Finalizer",click[4]);
 Assert(await equip==card,"async select");
 Assert(await Equip()==null,"restore selecting context");
 State.GetData(0).BattleSkillData=card;State.SetPointer(Role,1);
 Assert((bool)Call(typeof(AttackHand),"Blocked",button),"already occupied");
 Assert(Bind(button,rows[0])!=card&&!(bool)Call(typeof(AttackHand),"Blocked",button),"reuse button different copy");
 Assert(Bind(button,new SkillInfoElementData())==Canon,"reuse button original skill");
 var changed=State.Slots[0].Data=new BattleActiveBehaviorData{Id=0,BattleSkillData=new BattleSkillData{RoleKey=card.RoleKey,SourceKey=card.SourceKey,Id=card.Id}};
 Assert(hand.ResolveSlot(0,changed.BattleSkillData)==1,"replace action and skill after selection");
 Call(C("ActionEntry"),"Prefix",changed,EBattleSkillTrigger.RoundStart);
 Assert(!hand.IsSpent(1),"other triggers do not spend");
 Call(C("ActionEntry"),"Prefix",changed,EBattleSkillTrigger.ActionStart);
 Call(C("PlayCard"),"Prefix",changed,EBattleSkillTrigger.ActionStart);
 Call(C("ActionEntry"),"Finalizer",EBattleSkillTrigger.ActionStart);
 Assert(hand.IsSpent(1)&&!hand.IsSpent(0)&&!hand.IsSpent(2),"spend only second copy");
 Assert(hand!=second && hand!=mate && !mate.IsSpent(1) && !second.IsSpent(1),"no cross-actor spend");
 Assert(mate.ResolveSlot(0,card)<0 && mate.Spend(2) && !hand.IsSpent(2),"no cross-actor binding");
 var held=mate.Slots[1];var used=mate.Slots[2];
 hand.BindSlot(1,hand.Slots[0].Skill);
 Call(C("CancelCard"),"Prefix",State.GetData(1));
 Assert(hand.ResolveSlot(1,changed.BattleSkillData)<0 && !hand.IsSpent(0),"cancel clears only association");
 Role.LastSkillRecord=new HeroSkillRecord{ActionType=EBattleActionType.Attack,BattleSkillData=Canon};
 var watch=new Buff_TriggerBattleActionEffect{UseLastRecord=true};
 object[] extra={watch,Role,null,null};
 Assert((bool)Call(C("BuffRepeat"),"Prefix",extra),"ordinary buff replay allowed");
 var delayed=new TaskCompletionSource<bool>();
 async Task ExtraHit(){
   await delayed.Task;
   var a=new BattleActiveBehaviorData{BattleSkillData=hand.Slots[0].Skill};
   Assert(AttackHand.IsAutomaticRepeat(a) && !ReplayScope.Matches(partner,Canon),"async replay belongs to actor");
   Call(C("PlayCard"),"Prefix",a,EBattleSkillTrigger.ActionStart);
 }
 var auto=ExtraHit();
 Call(C("BuffRepeat"),"Finalizer",extra[3],auto);
 Assert(!ReplayScope.Matches(Role,Canon),"caller restored before async playback");
 delayed.SetResult(true);await auto;
 Assert(!hand.IsSpent(0)&&!hand.IsSpent(2),"replay leaves both remaining copies intact");
 object[] manual={null,null};
 Assert((bool)Call(C("ManualRepeat"),"Prefix",manual),"manual repeat selects another copy");
 object[] prepare={Role,EBattleActionType.Attack,Canon,true,null,null};
 Assert((bool)Call(C("SelectCard"),"Prefix",prepare),"prepare available card");
 var manualEquip=Equip();Call(C("SelectCard"),"Finalizer",prepare[4]);
 Call(C("ManualRepeat"),"Finalizer",manual[1],manualEquip);
 Assert(await manualEquip==hand.Slots[0].Skill,"manual repeat bound to real hand");
 hand.Slots[0].Spent=hand.Slots[2].Spent=true;
 manual=new object[]{null,null};
 Assert(!(bool)Call(C("ManualRepeat"),"Prefix",manual)&&manual[0] is Task,"no unused copy rejects before prepare");
 hand.Slots[0].Spent=hand.Slots[2].Spent=false;
 foreach(int id in new[]{886130,886131,886132,885129,818181}){
   Role.LastSkillRecord.BattleSkillData=new BattleSkillData{Id=id};
   Assert(!(bool)Call(C("BuffRepeat"),"Prefix",watch,Role,null,null),"watch and stasis reject ultimate");
   Assert(!(bool)Call(C("SkillRepeat"),"Prefix",new TriggerBattleActionEffect{UseLastSkillRecord=true},changed,null,null),"rhythm rejects ultimate");
   Assert(!(bool)Call(C("ManualRepeat"),"Prefix",null,null),"shortcut rejects ultimate");
   Assert((bool)Call(C("BuffRepeat"),"Prefix",new Buff_TriggerBattleActionEffect(),Role,null,null),"explicit follow-up allowed");
 }
 Role.LastSkillRecord=null;
 Fight.Round++;AttackHand.Get(Role);Assert(hand.SlotOf(card)==-1&&!hand.IsSpent(1)&&hand.SlotOf(rows[0].Skill)==0,"replace only spent");
 Assert(AttackHand.Get(partner)==mate && mate.Slots[1]==held && mate.Slots[2]!=used,"partner redraw independent");
 Init(); object[] before={Role,null};Call(typeof(Patch_RoleEnterActionStage),"Prefix",before);
 Role.CurrentBehaviourData.Chosen=true;
 object[] after={Role,before[1],Task.FromResult(true)};Call(typeof(Patch_RoleEnterActionStage),"Postfix",after);
 Assert(await (Task<bool>)after[2] && State.Slots.All(x=>x.Chosen)&&Role.CurrentBehaviourData==State.GetData(0),"ai 3 slots");
 await RunSlots();Assert(Fight.Log.SequenceEqual(new[]{0,1,2})&&!State.Executing&&State.Slots.All(s=>s.Executed),"execute 3 in sequence");
 Fight.Log.Clear();Init();Fight.Extra=()=>Role.IsDeath=true;await RunSlots();Assert(Fight.Log.SequenceEqual(new[]{0})&&!State.Executing,"stop death");
 Role.IsDeath=false;Fight.Log.Clear();Init();Fight.Extra=()=>Fight.IsRestartBattleBreak=true;await RunSlots();Assert(Fight.Log.SequenceEqual(new[]{0})&&!State.Executing,"stop restart");
 Fight.IsRestartBattleBreak=false;CoreHelper.IsInNetworkWorld=true;Assert(!CurrentSlots.IsLocal(Fight)&&AttackHand.Get(Role)==null,"network untouched");
 CoreHelper.IsInNetworkWorld=false;
 Assert(AttackHand.Get(Role)==hand && AttackHand.Get(partner)==mate,"local hand identity preserved");
 reg.Dispose();Assert(AttackHand.Get(Role)==null && AttackHand.Get(partner)==null,"unregister instance and fixed hands");
 return "passed "+Tests;
 }
}
'@
$api=[io.file]::ReadAllText("$bus/src/BusApi.cs")
$start=$api.IndexOf('public sealed partial class BusProfile')
$end=$api.IndexOf('public static string Buff(',$start)
$src+="`nnamespace BusCombat {`n"+$api.Substring($start,$end-$start)+"`n}}`n"
$sins=[io.file]::ReadAllText("$bus/src/SkillSins.cs")
$src+="`n"+$sins.Substring($sins.IndexOf('namespace BusCombat'))
$gear=[IO.File]::ReadAllText("$root/mods/里恩/src/RienGear.cs")
$start=$gear.IndexOf('const string InvestigatorModel=')
$end=$gear.IndexOf('static bool Mine(BattleRole',$start)
$src=$src.Replace('// RIEN_IDENTITY', "const int Father=886141;`n"+$gear.Substring($start,$end-$start))
foreach($file in "$bus/src/AttackHand.cs","$bus/src/ReplayScope.cs","$bus/src/ActionReplay.cs","$a/src/SlotState.cs","$a/src/CurrentFlow.cs"){$txt=[io.file]::ReadAllText($file);$src+="`n"+($txt -replace '(?m)^using .*;\r?$','' -creplace '\bBattleHelper\b','CoreHelper')}
$src="using BusReplay;`n"+$src
$src="#define DEP_CURRENT`nusing HarmonyLib;using BattleSkillEvent;using System.Threading;using System.Runtime.CompilerServices;`n"+$src
$mutex=[Threading.Mutex]::new($false,'Local\Depersonalization_Current_API_Check');$owned=$false;try{try{$owned=$mutex.WaitOne(600000)}catch [Threading.AbandonedMutexException]{$owned=$true};if(!$owned){throw '其他模组编译中'};Add-Type -TypeDefinition $src -CompilerOptions @('/warn:0','/parallel-');[Sim]::Run().GetAwaiter().GetResult()}finally{if($owned){$mutex.ReleaseMutex()};$mutex.Dispose()}
