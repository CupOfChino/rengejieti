#Requires -Version 7.2
# 拼接调查员行装发放与接待战的身份判断、换装方法体。物品表、穿脱、背包与状态由内存对象模拟。
$ErrorActionPreference='Stop'
$r=[IO.Path]::GetFullPath("$PSScriptRoot\..\里恩")
$env:RIENTMP=Join-Path $PSScriptRoot 'temp'
[void][IO.Directory]::CreateDirectory($env:RIENTMP)
$env:TEMP=$env:TMP=$env:RIENTMP
$source=Get-Content "$r/src/RienGear.cs" -Raw
function Get-Section([string]$start,[string]$end){
 $first=$source.IndexOf($start,[StringComparison]::Ordinal)
 $last=$source.IndexOf($end,$first,[StringComparison]::Ordinal)
 if($first -lt 0 -or $last -le $first){throw "没有定位到 $start"}
 return $source.Substring($first,$last-$first)
}
$identity=Get-Section 'const string InvestigatorModel=' 'static bool Mine('
$equip=Get-Section 'static async Task EquipInvestigator(' '#endif'
$source=Get-Content "$PSScriptRoot/Reception.cs" -Raw
$kit=Get-Section 'static bool KitItem(' 'void RemoveOptions('
$test=@'
#define DEP_CURRENT
using System;
using System.Reflection;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using MOD_Dynamic_Item=EquipTest.Item;
class RienInvestigator {}
namespace ProjectX.Modding {
 static class RuntimeModLoader {
   internal static List<(string Name,object Instance)> LoadedMods=new List<(string,object)>();
 }
}
public class EquipTest {
 const int Mask=886112,Staff=886111,Father=886141,Wound=886152,Concealed=886151;
 internal enum EEquipType{None,Head,Body}
 internal class Slot {public string Key="";public int Id=0;}
 internal class RoleData {
    public string Key="player",Custom_RoleModelName="rien_investigator_v1";
    public string RoleLibraryKey="card";
    public static void AddItemRecord(string key)=>CoreHelper.RoleItems.Add(key,current);
    public Slot Custom_ModelReference=new Slot();
    public int Custom_ProfessionId=886502;
    public List<Slot> Traits=new List<Slot>{new Slot{Id=886141},new Slot{Id=886149}};
    public List<Item> Weapons=new List<Item>(),Equips=new List<Item>(),BagItems=new List<Item>();
    public Task AddItem(Item data,bool showAddItemTip,bool triggerAutoEquip){
      if(showAddItemTip||triggerAutoEquip)throw new Exception("auto equip");
      if(data.Config?.ItemId!=skip)BagItems.Add(data);
      return Task.CompletedTask;
    }
    public Task AddItem(int n,bool showAddItemTip,bool triggerAutoEquip){
      if(showAddItemTip||triggerAutoEquip)throw new Exception("auto equip");
      BagItems.Add(new Item{Id=n,EquipType=n==Mask?EEquipType.Head:EEquipType.None});return Task.CompletedTask;
    }
 }
 internal class HeroRoleData:RoleData {}
 internal class PartnerRoleData:HeroRoleData {}
 internal class BattleRole {public RoleData Data=new HeroRoleData();public int wound,concealed;}
 internal class Item {
    public int Id=0;
    public int charge;
    public Template Config;
    public Task SetCharge(BattleRole actor,int amount,bool show){charge=amount;return Task.CompletedTask;}
    public EEquipType EquipType;
    public Task UnEquipItem(BattleRole x,bool clear){if(x.Data.Equips.Remove(this))x.Data.BagItems.Add(this);return Task.CompletedTask;}
    public Task UnEquipWeapon(BattleRole x,bool clear){if(x.Data.Weapons.Remove(this))x.Data.BagItems.Add(this);return Task.CompletedTask;}
    public Task EquipItem(BattleRole x,bool show){
      if(failMask&&Id==Mask)return Task.CompletedTask;
      if(x.Data.Equips.Any(i=>i.EquipType==EquipType))throw new Exception("slot in use");
      if(x.Data.BagItems.Remove(this))x.Data.Equips.Add(this);return Task.CompletedTask;
    }
    public Task EquipWeapon(BattleRole x,int slot,bool show){
      if(failStaff&&Id==Staff)return Task.CompletedTask;
      if(x.Data.BagItems.Remove(this))x.Data.Weapons.Add(this);return Task.CompletedTask;
    }
 }
 static bool failMask,failStaff;
 static RoleData current;
 static int skip;
 internal class Template {public int ItemId;}
 internal class Flags {
    public Dictionary<string,string> values=new Dictionary<string,string>();
    public bool TryGetPlayerRoleContentStorage(string key,out string value)=>values.TryGetValue(key,out value);
    public void SetPlayerRoleContentStorage(string key,string value)=>values[key]=value;
 }
 static class Debug {public static void Log(string message){}public static void LogWarning(string message){}}
 class HallWorldInstance {}
 static class CoreHelper {
    public static object World=new object();
    public static Dictionary<string,RoleData> RoleItems=new Dictionary<string,RoleData>();
    public static Flags ModuleInfo=new Flags();
 }
 internal class Singleton<T> where T:new() {public static T Instance=new T();}
 internal class ResManager {
    public ResManager Data=>this;
    public ResManager ItemFactory=>this;
    public List<Template> UGC=Enumerable.Range(886111,8).Select(id=>new Template{ItemId=id}).ToList();
    public Template Find(int id)=>null;
    public Item GetData(object i)=>new Item{Id=(int)i};
    public Item GetData(Template t)=>new Item{Id=-t.ItemId,Config=t,EquipType=t.ItemId==Mask?EEquipType.Head:EEquipType.None};
 }
 static class Plugin {public static void Warn(string s){}}
 static object StaffTemplate(int i)=>i;
 static bool IsStaff(Item item)=>Id(item,Staff)||Id(item,886119)||Id(item,886361)||Id(item,886362);
 static bool Id(Item item,int n)=>item.Id==n||item.Config?.ItemId==n;
 static bool Configure(Item item,BattleRole role)=>true;
 static bool Wears(BattleRole x,int id)=>id==Mask?x.Data.Equips.Any(i=>Id(i,Mask)):x.Data.Weapons.Any(IsStaff);
 static Task RestoreSlot(BattleRole x,Item item,int id)=>Task.CompletedTask;
 static int Layers(BattleRole x,int id)=>id==Wound?x.wound:x.concealed;
 static Task Set(BattleRole x,BattleRole target,int id,int n){x.concealed=n;return Task.CompletedTask;}
 static void RefreshMask(BattleRole x){}
__IDENTITY__
__EQUIP__
__KIT__
 static void Check(bool c,string what){if(!c)throw new Exception(what);}
 public static async Task Run(){
   var mods=ProjectX.Modding.RuntimeModLoader.LoadedMods;
   var x=new BattleRole();var d=x.Data;
   Check(!IsRienInvestigator(d),"未加载模型");
   mods.Add(("test",new RienInvestigator()));
   Check(IsRienInvestigator(d)&&!IsRienInvestigator(new PartnerRoleData()),"调查员和伙伴识别");
   foreach(int mask in Enumerable.Range(0,16)){
     var data=new HeroRoleData();if((mask&1)==0)data.Custom_RoleModelName="other";
     if((mask&2)==0)data.Custom_ProfessionId=5;
     if((mask&4)==0)data.Traits.RemoveAll(v=>v.Id==886141);
     if((mask&8)==0)data.Traits.RemoveAll(v=>v.Id==886149);
     Check(IsRienInvestigator(data)==(mask==15),"战斗身份"+mask);
   }
   await EquipInvestigator(x);Check(d.BagItems.Count==0,"临时物品表");
   for(int bits=0;bits<64;bits++){
     x=new BattleRole();d=x.Data;CoreHelper.RoleItems[d.Key]=d;
     var outside=new Item{Id=12,EquipType=EEquipType.Body};
     var head=new Item{Id=14,EquipType=EEquipType.Head};
     var weapon=new Item{Id=42};
     d.Equips.Add(outside);
     if((bits&1)>0)d.Equips.Add(head);
     if((bits&2)>0)d.Weapons.Add(weapon);
     if((bits&4)>0)d.BagItems.Add(new Item{Id=Mask,EquipType=EEquipType.Head});
     if((bits&8)>0)d.BagItems.Add(new Item{Id=Staff});
     failMask=(bits&16)>0;failStaff=(bits&32)>0;
     x.wound=bits%2;
     for(int j=0;j<2;j++){
       await EquipInvestigator(x);
       var all=d.BagItems.Concat(d.Weapons).Concat(d.Equips).ToArray();
       Check(all.Count(i=>i.Id==Mask)==1&&all.Count(IsStaff)==1,"重复"+bits);
       Check(Wears(x,Mask)!=failMask&&Wears(x,Staff)!=failStaff,"装配"+bits);
       if((bits&1)>0)Check((failMask?d.Equips:d.BagItems).Contains(head),"旧头部"+bits);
       if((bits&2)>0)Check((failStaff?d.Weapons:d.BagItems).Contains(weapon),"旧武器"+bits);
       Check(d.Equips.Contains(outside)&&x.concealed==(!failMask&&x.wound==0?1:0),"无关装备和伤口"+bits);
     }
   }
   failStaff=failMask=false;
   for(int bits=0;bits<256;bits++){
     CoreHelper.RoleItems.Clear();CoreHelper.ModuleInfo=new Flags();
     x=new BattleRole();current=d=x.Data;
     for(int i=0;i<8;i++)if((bits&(1<<i))!=0)
       d.BagItems.Add(new Item{Id=Staff+i,EquipType=i==1?EEquipType.Head:EEquipType.None});
     if(bits!=0)CoreHelper.RoleItems[d.Key]=d;
     await SupplyKit(x,typeof(EquipTest));
     await SupplyKit(x,typeof(EquipTest));
     var all=d.BagItems.Concat(d.Weapons).Concat(d.Equips).ToArray();
     Check(CoreHelper.RoleItems[d.Key]==d&&all.Length==8&&Enumerable.Range(Staff,8).All(id=>all.Count(i=>Id(i,id))==1),"行装缺失或重复 "+bits);
     Check(Wears(x,Mask)&&Wears(x,Staff)&&d.BagItems.Count==6&&CoreHelper.ModuleInfo.values.Count==6,"穿戴或记录 "+bits);
     var limit=all.Single(i=>Id(i,886118));
     Check(limit.charge==((bits&128)==0?1:0),"限制物品充能 "+bits);
     d.BagItems.Remove(limit);
     await SupplyKit(x,typeof(EquipTest));
     Check(d.BagItems.Count==5,"已转移物品被复制 "+bits);
   }
   x=new BattleRole();current=d=x.Data;d.Key="early";d.RoleLibraryKey="early";
   CoreHelper.World=new HallWorldInstance();
   await SupplyKit(x,typeof(EquipTest));
   Check(!CoreHelper.RoleItems.ContainsKey(d.Key),"大厅不应发装备");
   CoreHelper.World=new object();
   var known=CoreHelper.ModuleInfo;
   CoreHelper.ModuleInfo=null;
   await SupplyKit(x,typeof(EquipTest));
   Check(Wears(x,Mask)&&Wears(x,Staff)&&d.BagItems.Count==6,"先有背包后有副本信息");
   CoreHelper.ModuleInfo=new Flags();
   await SupplyKit(x,typeof(EquipTest));
   Check(CoreHelper.ModuleInfo.values.Count==6&&d.BagItems.Count==6,"补记发放状态");
   CoreHelper.ModuleInfo=known;
   x=new BattleRole();current=d=x.Data;d.Key="other";d.RoleLibraryKey="other";
   d.Weapons.Add(new Item{Id=886362});
   skip=886115;
   await SupplyKit(x,typeof(EquipTest));
   Check(d.Weapons.Count==1&&d.Weapons[0].Id==886362&&d.BagItems.Count==5,"变体或发放失败检查");
   skip=0;
   await SupplyKit(x,typeof(EquipTest));
   Check(d.BagItems.Count==6&&d.BagItems.Any(i=>Id(i,886115)),"同本第二个角色的缺件未补发");
   Console.WriteLine("通过 16 组身份、64 组换装和 256 种初始行装组合，含空背包、转交、充能、变体、失败重试与读档");
 }
}
'@
Add-Type -TypeDefinition ($test.Replace('__IDENTITY__',$identity).Replace('__EQUIP__',$equip).Replace('__KIT__',$kit))
$null=[EquipTest]::Run().GetAwaiter().GetResult()
