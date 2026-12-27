#Requires -Version 7.2
# 使用框架实际的标记查询、列表合并和快照回调。模拟战斗中途更换猎物及旧 HUD 重绘。
param([string]$Items,[string]$CecilPath)
$ErrorActionPreference='Stop'
$raw=Get-Content -Raw -LiteralPath "$PSScriptRoot/../src/NextRoundBuffs.cs"
function Get-HudSection([string]$from,[string]$to){
    $i=$raw.IndexOf($from,[StringComparison]::Ordinal)
    $j=$raw.IndexOf($to,$i,[StringComparison]::Ordinal)
    if($i -lt 0 -or $j -le $i){throw "找不到框架 HUD 实现 $from"}
    $raw.Substring($i,$j-$i)
}
$fixture=@'
#define DEP_CURRENT
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BusCombat;
using BepInEx.Bootstrap;
using CustomBattleBg.Status;
#pragma warning disable 0649
class HarmonyPatch:Attribute { public HarmonyPatch(Type type,string method,Type[] args){} }
class LocalizationBuffKeyData {public string InputText; public string GetValue()=>InputText;}
class BuffTableData {
    public int Id, BuffEffectType, OverlayType, Duration;
    public object Name, IconPathReference;
    public LocalizationBuffKeyData Des;
    public bool IsShowUI=true;
}
class BuffData {
    public int Id, CurLayer=1, EffectRounds;
    public bool DisableBuff;
    public string SourceKey="owner";
    public BuffTableData Config=new();
}
class BattleHudBuffDisplayData {
    public string SourceKey,TargetRoleKey;
    public int BuffId,CurLayer,EffectRounds,EffectType;
    public bool IsShowUI;
}
class BattleFightContent {public bool IsFightOver;}
class BattleRole {
    public string Key;
    public bool IsRemoved, IsDeath;
    public RoleData Data;
    public Model Model=new();
    public BattleRole(string key){Key=key;Data=new RoleData{Role=this};}
}
class Model {public HUDElement Hud=new();}
class HUDElement {
    public int Calls;
    public Task ShowRoleBuff(BattleRole role){Calls++;return Task.CompletedTask;}
    public void ShowRoleBuffSnapshot(){}
}
class RoleData {public BattleRole Role; public List<BuffData> BuffList=new();}
static class BattleHelper {public static bool IsInBattle=true; public static BattleFightContent FightContent=new();}
static class BattleStatus {public static bool CanHit(BattleRole role)=>role!=null&&!role.IsDeath;}
namespace BepInEx.Bootstrap {
    class Plugin { public object Instance=>this; }
    static class Chainloader {public static Dictionary<string,Plugin> PluginInfos=new();}
}
namespace CustomBattleBg.Status {
    static class StatusHooks {public static Func<BattleRole,BuffData> HudMark;}
}
namespace BusCombat {
    static class NextRoundBuffs {
        static LocalizationBuffKeyData TimingText=new();
        static string FormatLayers(BuffTableData config,long applications)=>applications.ToString();
        class Preview:BuffData {public string LayerText;public BuffTableData PreviewConfig;}
'@
$body=@(
    (Get-HudSection 'private sealed class Grant' 'private sealed class Preview')
    (Get-HudSection 'private static readonly ConditionalWeakTable<BattleFightContent' 'private static readonly ConditionalWeakTable<HUDBuffElement')
    (Get-HudSection 'private static bool IsPresent' 'private static async Task Activate')
    (Get-HudSection 'private static Func<BattleRole, BuffData> _hudMark' 'private static string FormatLayers')
    (Get-HudSection 'private static class ShowWithEmptyBuffList' '[HarmonyPatch(typeof(HUDBuffElement)')
)
$test=@'
        internal static int Run(){
            int n=0;
            void Check(bool pass,string message){if(!pass)throw new Exception(message);n++;}
            var a=new BattleRole("A");var b=new BattleRole("B");BattleRole prey=a;
            var mark=new BuffData{Id=885208,Config=new BuffTableData{Id=885208,BuffEffectType=3}};
            var actual=a.Data.BuffList;
            const BindingFlags flags=BindingFlags.Static|BindingFlags.NonPublic;
            var prefix=typeof(SnapshotMark).GetMethod("Prefix",flags);
            var empty=typeof(ShowWithEmptyBuffList).GetMethod("Prefix",flags);
            List<BattleHudBuffDisplayData> Draw(BattleRole role,List<BattleHudBuffDisplayData> from){
                object[] args={role,from};prefix.Invoke(null,args);return (List<BattleHudBuffDisplayData>)args[1];
            }
            ConnectHudMark();
            Check(HudBuffs(a.Data)==actual && Draw(a,null)==null,"未安装可选依赖");
            Chainloader.PluginInfos.Add("codex.depersonal.custombattlebg",new Plugin());
            ConnectHudMark();
            Check(HudBuffs(a.Data)==actual,"只启用背景");
            StatusHooks.HudMark=r=>r==prey?mark:null;
            ConnectHudMark();
            Check(!((bool)empty.Invoke(null,new object[]{a})) && a.Model.Hud.Calls==1,"空栏刷新");
            Check(HudBuffs(a.Data).Single()==mark && actual.Count==0,"只展示不写回");
            Check(HudBuffs(b.Data)==b.Data.BuffList,"旁人无标记");
            var snapshot=new List<BattleHudBuffDisplayData>{new(){BuffId=104}};
            var copy=Draw(a,snapshot);
            Check(copy.Count==2 && copy[0].BuffId==885208 && copy[0].IsShowUI && copy[0].EffectType==3 &&
                copy[0].TargetRoleKey=="A" && copy[0].SourceKey=="owner" && copy[1]==snapshot[0] && snapshot.Count==1,"快照副本");
            Check(Draw(a,copy)==copy && Draw(a,null).Count==1 && Draw(a,new()).Count==1,"去重及空快照");
            actual.Add(new BuffData{Id=885139});
            var pending=Pending.GetOrCreateValue(BattleHelper.FightContent);
            pending[a]=new List<Grant>{new(){Config=new BuffTableData{Id=42},Applications=2}};
            Check(HudBuffs(a.Data).Select(x=>x.Id).SequenceEqual(new[]{885208,885139,42}) && actual.Count==1,"伙伴与下回合预览并存");
            pending.Clear(); actual.Add(mark);
            Check(HudBuffs(a.Data).Count==2,"同编号真实状态不重复");
            actual.Remove(mark);prey=b;
            Check(HudBuffs(a.Data)==actual && HudBuffs(b.Data).Single()==mark && Draw(a,snapshot)==snapshot,"换标");
            b.IsDeath=true;Check(Draw(b,snapshot)==snapshot,"死亡");b.IsDeath=false;
            b.IsRemoved=true;Check(HudBuffs(b.Data).Count==0,"离场");b.IsRemoved=false;
            b.Data.BuffList=null;Check(HudBuffs(b.Data).Single()==mark && b.Data.BuffList==null,"未初始化状态表");
            mark.DisableBuff=true;Check(Draw(b,snapshot)==snapshot,"已禁用");mark.DisableBuff=false;
            prey=null;Check(HudBuffs(b.Data)==null && Draw(b,snapshot)==snapshot,"处置清标");
            prey=a;BattleHelper.FightContent.IsFightOver=true;Check(HudBuffs(a.Data)==actual,"战斗结束");
            BattleHelper.FightContent.IsFightOver=false;DisconnectHudMark();Check(HudBuffs(a.Data)==actual,"卸载");
            return n;
        }
    }
}
public static class CheckMark {public static int Run()=>NextRoundBuffs.Run();}
'@
Add-Type -TypeDefinition ((@($fixture)+$body+@($test)) -join [Environment]::NewLine)
"PASS 狩猎标记 $([CheckMark]::Run()) 项"
if($Items){
    $bus="$Items/3854908953/Bus"
    $bind=Get-Content -LiteralPath "$bus/bind.tsv"
    if(!($bind -match '\sHUDElement\sShowRoleBuffSnapshot\s') -or !($bind -match '\sHUDElement\+<ShowRoleBuff>') -or
        !($bind -match '\sUIBattlePanel\sUpdateRoleBuffShow\s')){throw '缺少状态栏刷新回调'}
    if(!$CecilPath){throw '检查候选需指定 -CecilPath'}
    [void][Reflection.Assembly]::LoadFrom((Get-Item -LiteralPath $CecilPath).FullName)
    function Get-HudModule([string]$relative){
        [Mono.Cecil.ModuleDefinition]::ReadModule((Get-Item -LiteralPath "$Items/$relative").FullName)
    }
    $bg=Get-HudModule '3810876729/Bus/CustomBattleBg.dll.bytes'
    $val=Get-HudModule '3845388588/Bus/ValennaBattle.dll.bytes'
    $main=Get-HudModule '3854908953/Bus/BusCombat.dll.bytes'
    try{
        $field=$bg.GetType('CustomBattleBg.Status.StatusHooks').Fields.Where({$_.Name -eq 'HudMark'})[0]
        $awake=$val.GetType('ValennaBattle.ValennaPlugin').Methods.Where({$_.Name -eq 'Awake'})[0]
        $start=$main.GetType('BusCombat.BusPlugin').Methods.Where({$_.Name -eq 'Start'})[0]
        if(!$field.IsPublic -or !$field.IsStatic -or $field.FieldType.FullName -ne 'System.Func`2<Game.BattleRole,BuffData>' -or
           !$awake.Body.Instructions.Where({$_.OpCode.Name -eq 'stsfld' -and $_.Operand.FullName -eq $field.FullName}).Count -or
           !$awake.Body.Instructions.Where({$_.OpCode.Name -eq 'ldftn' -and $_.Operand.Name -eq 'BossMarkForHud'}).Count -or
           !$start.Body.Instructions.Where({$_.OpCode.Name -eq 'call' -and $_.Operand.Name -eq 'ConnectHudMark'}).Count){
            throw '候选中的狩猎接口与加载流程不匹配'
        }
        'PASS 候选状态栏回调及接待、背景、框架三方接口'
    }finally{$bg.Dispose();$val.Dispose();$main.Dispose()}
}
