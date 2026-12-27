#Requires -Version 7.2
# 单独 pwsh 运行。直接取正式源码验证调度与手牌状态，不接触游戏、工坊及存档。
$ErrorActionPreference='Stop'
$root=(Get-Item $PSScriptRoot).Parent.FullName
function Read-ClassSlice([string]$file,[string]$start,[string]$end){
    $text=[IO.File]::ReadAllText("$root/src/$file.cs")
    $a=$text.IndexOf($start,[StringComparison]::Ordinal)
    $b=$text.IndexOf($end,$a,[StringComparison]::Ordinal)
    if($a -lt 0 -or $b -le $a){throw "需更新测试入口 $file"}
    $text.Substring($a,$b-$a)
}
$deck=Read-ClassSlice BusApi 'public sealed class Deck' 'public static partial class BusApi'
$hand=Read-ClassSlice AttackHand 'public sealed class HandState' 'public static partial class AttackHand'
$hostSource=[IO.File]::ReadAllText("$root/IL2CPP/Gameplay/InterludeWork.cs")
$fixture=@'
namespace UnityEngine {
    public static class Time { public static float realtimeSinceStartup; public static int frameCount; }
    public static class Debug {
        public static void Log(string s)=>Console.WriteLine(s);
        public static void LogWarning(string s)=>throw new Exception(s);
    }
}
namespace MOD {
    public class InterludeData {}
    public class BuffTableData { public int Id; public string GetConfigName()=>Id.ToString(); }
}
public class BattleRole {}
public class BattleSkillData { public int Id; public string SourceKey,RoleKey; }
public static class BusPlugin { public static void LogError(string s)=>throw new Exception(s); }
public static class CoreHelper { public static bool IsInNetworkWorld; }
public static class InterludeControl {
    public static int Calls;
    public static Task LoadAllInterludeData(){Calls++;return Task.CompletedTask;}
}
public static class Singleton<T> where T:new() {
    public static bool HasInstance=true;
    public static T Instance=new T();
}
public class ResManager { public Tables Data=new Tables(); }
public class Tables { public BuffResFactory BuffFactory=new(); public BaseFactory<InterludeData> AllInterlude=new(); }
public class ResloadFileData { public string FilePath,FileName; }
public class Cache<T> { public List<T> Values=new(); public List<T> GetAll()=>Values; }
public class BaseFactory<T> where T:new() {
    public List<ResloadFileData> LoadFileDatas=new();
    public Cache<T> Data=new();
    public int Calls;
    public string LastName;
    public TaskCompletionSource<T> Active;
    public virtual Task<T> GetConfigByAsync(string name){ Calls++; LastName=name; return (Active=new TaskCompletionSource<T>()).Task; }
}
public class BuffResFactory:BaseFactory<BuffTableData> {
    public readonly TaskCompletionSource<BuffTableData> Wait=new();
    public override Task<BuffTableData> GetConfigByAsync(string name) {
        Calls++;
        if (name=="3")return Wait.Task;
        if (name=="bad")return Task.FromException<BuffTableData>(new Exception());
        return Task.FromResult(new BuffTableData {Id=int.Parse(name)});
    }
}
public static class Checks {
    static int passed;
    static void Check(bool condition,string label) {if(!condition)throw new Exception(label);passed++;}
    static BattleSkillData Skill(string role="A",string key="S")=>new BattleSkillData{Id=10,RoleKey=role,SourceKey=key};
    static void Cards(){
        var deck=new Deck(3).Add(10,3).Add(20).Add(30);
        deck.Pick=(round,slot,pool)=>0;
        var hand=new HandState(deck,1);
        hand.BeginRound(1);
        var a=hand.Slots[0].Skill=Skill();
        var b=hand.Slots[1].Skill=Skill();
        var c=hand.Slots[2].Skill=Skill();
        hand.BindSlot(1,a); hand.BindSlot(0,b); hand.BindSlot(2,c);
        Check(hand.ResolveSlot(0,a)==0,"原引用优先");
        Check(hand.ResolveSlot(1,Skill())==0 && hand.ResolveSlot(0,Skill())==1,"同名牌按行动槽区分");
        Check(hand.ResolveSlot(0,Skill("B"))<0 && hand.ResolveSlot(0,Skill("A","other"))<0,"异角色或异来源");
        Check(hand.ResolveSlot(-1,Skill())<0 && hand.ResolveSlot(4,Skill())<0,"未知槽不猜");
        hand.BindSlot(2,null);
        Check(hand.ResolveSlot(2,Skill())<0 && !hand.IsSpent(2),"撤销不耗牌");
        int played=hand.ResolveSlot(1,Skill());
        Check(hand.Spend(played) && !hand.Spend(played) && !hand.IsSpent(1),"同槽重复结算");
        Check(hand.Spend(hand.ResolveSlot(0,b)),"同名第二张独立消费");
        hand.BeginRound(1);
        Check(hand.IsSpent(0) && hand.SkillId(0)==10,"本幕不提前补牌");
        hand.BeginRound(2);
        Check(hand.SkillId(0)==20 && hand.SkillId(1)==30 && hand.SlotOf(c)==2,"下幕仅补实打两张");
        Check(hand.ResolveSlot(0,Skill())<0 && hand.ResolveSlot(1,Skill())<0,"换幕清绑定");
    }
    public static void Run(){
        Cards();
        string root=Path.GetFullPath(".");
        InterludeWork.Setup(root);
        string loader=Path.Combine(root,"3857858378");
        Check(InterludeWork.Manual(Path.Combine(loader,"README_EN.txt")),"英文说明");
        Check(InterludeWork.Manual(Path.Combine(loader,"README_中文说明.txt")),"中文说明");
        Check(!InterludeWork.Manual(Path.Combine(root,"38578583780","README_EN.txt")) &&
              !InterludeWork.Manual(Path.Combine(loader,"sub","README_EN.txt")) &&
              !InterludeWork.Manual(Path.Combine(loader,"Module.txt")),"其他条目和配置必须保留");
        var data=Singleton<ResManager>.Instance.Data;
        var p=data.AllInterlude;
        p.LoadFileDatas.Add(new ResloadFileData{FilePath=Path.Combine(loader,"README_EN.txt")});
        string cfg=Path.Combine(root,"3845388588","Project_Depersonal","Assets","Resources","Config");
        ResloadFileData At(string path,string name)=>new ResloadFileData{FilePath=Path.Combine(cfg,path,name+".txt"),FileName=name};
        var old=p.LoadFileDatas;
        for(int i=0;i<4474;i++)old.Add(At("Game/Buff",i.ToString()));
        old.Add(At("Game/BattleSkill","hit"));
        old.Add(At("GameModules/x/Room","r"));
        old.Add(At("GameModules/x","ModuleForm"));
        old.Add(At("Game/TextModule","ambiguous"));
        old.Add(At("Game/NewTable","AMBIGUOUS"));
        old.Add(new ResloadFileData{FileName="legacy",FilePath=Path.Combine(root,"3102897756","ZHUSHENKONGJIAN.txt")});
        old.Add(At("Game/Buff/sub","nested"));
        old.Add(At("Game/TextModule","VALENNABOSS"));
        InterludeWork.Idle(false); InterludeWork.Idle(true);
        Check(p.Calls==0,"启动不读");
        Time.realtimeSinceStartup=2; InterludeWork.Idle(true);
        Check(p.Calls==0 && ReferenceEquals(old,p.LoadFileDatas),"首帧不发布残表");
        int slices=1;
        while(p.Calls==0 && slices++<5000)InterludeWork.Idle(true);
        Check(slices>=47 && slices<5000,"每帧最多检查96项");
        Check(p.Calls==1 && p.LoadFileDatas.Count==5 && p.LastName=="VALENNABOSS","只预读唯一的标准幕间文件");
        Check(old.Count==4483 && !ReferenceEquals(old,p.LoadFileDatas),"其他厂引用的原始清单不变");
        Check(p.LoadFileDatas[0].FileName=="ambiguous" && p.LoadFileDatas[2].FileName=="legacy" &&
              p.LoadFileDatas[3].FileName=="nested","不明路径、散装与重名项留原版，顺序不变");
        InterludeWork.Begin("Open"); InterludeWork.Idle(true);
        Check(p.Calls==1 && p.LoadFileDatas.Count==5,"提前进入不补扫且完整清单交原版");
        Task enter=null;
        Check(!InterludeWork.CanLoadNow(ref enter) && !enter.IsCompleted && InterludeControl.Calls==0,"不与在途项重复写入");
        p.Active.SetResult(new InterludeData());
        Check(enter.Wait(1500) && InterludeControl.Calls==1 && InterludeWork.CanLoadNow(ref enter),"只衔接一笔后交还原版");
        p.LoadFileDatas.Add(At("Game/Item","late"));
        p.LoadFileDatas.Add(At("Game/TextModule","second"));
        InterludeWork.Begin("LoadAllInterludeData");
        Check(p.LoadFileDatas.Count==6 && p.LoadFileDatas[5].FileName=="second" && p.Calls==1,"后追加的表也检查，打开时不补扫");
        InterludeWork.Setup(root);
        p.LoadFileDatas=old;
        InterludeWork.Idle(true); Time.realtimeSinceStartup+=2; InterludeWork.Idle(true);
        old.Add(At("Game/RoleModel","replace"));
        InterludeWork.Begin("LoadAllInterludeData");
        Check(p.LoadFileDatas.Count==5 && p.Calls==1,"分帧中途原版修改清单并打开，以最新内容为准");
        InterludeWork.Setup(root);
        p.LoadFileDatas=new List<ResloadFileData>{At("Game/Buff","test"),At("GameModules/x/Room","r"),At("Game/InterludeVacat","vac")};
        InterludeWork.Idle(true); Time.realtimeSinceStartup+=2;
        for(int i=0;i<5;i++)InterludeWork.Idle(true);
        Check(p.Calls==1 && p.LoadFileDatas.Count==1,"没有标准条目时不开预读，保留度假配置");
        var f=data.BuffFactory;
        for(int i=1;i<=1686;i++)f.LoadFileDatas.Add(new ResloadFileData{ FileName=(1+(i-1)%1563).ToString() });
        f.Data.Values.Add(new BuffTableData{Id=1});
        Check(f.Calls==0,"不打开编辑器零查询");
        for(int i=0;i<10;i++){Time.frameCount++;EditorStatuses.Step();}
        Check(f.Calls==2 && EditorStatuses.Rows.Count==2,"异步未完成不阻塞，不重复申请");
        f.Wait.SetResult(new BuffTableData{Id=3});
        int frames=0;
        while(!EditorStatuses.Ready && frames++<5000){
            Time.frameCount++;
            int before=f.Calls;
            EditorStatuses.Step();
            int now=f.Calls;
            EditorStatuses.Step();
            if(now-before>16 || f.Calls!=now)throw new Exception("超帧预算或重复读取");
        }
        Check(EditorStatuses.Ready && f.Calls==1562 && EditorStatuses.Rows.Count==1563,"已加载与重复文件去重");
        int version=EditorStatuses.Generation;
        data.BuffFactory=new BuffResFactory();
        data.BuffFactory.LoadFileDatas.Add(new ResloadFileData{FileName="bad"});
        data.BuffFactory.LoadFileDatas.Add(new ResloadFileData{FileName="12"});
        for(int i=0;i<10;i++){Time.frameCount++;EditorStatuses.Step();}
        Check(EditorStatuses.Generation!=version && EditorStatuses.Rows.Count==1 && EditorStatuses.Rows[0].Id==12,"换工厂丢弃旧表，坏项不阻塞");
        Console.WriteLine("PASS "+passed+" 项。1686 个模拟文件的补全帧数 "+frames+"，耗时仅代表测试桩。");
    }
}
'@
$source="#define DEP_CURRENT" + [Environment]::NewLine + $hostSource.Replace('using System;', "using System;"+[Environment]::NewLine+'using System.Linq;'+[Environment]::NewLine+'using BusCombat;'+[Environment]::NewLine+'using BusCombat.Gameplay;')
$source+=[Environment]::NewLine+"namespace BusCombat { $deck $hand }"+[Environment]::NewLine+$fixture.Substring($fixture.IndexOf('namespace UnityEngine'))
Add-Type -TypeDefinition $source
[Checks]::Run()
