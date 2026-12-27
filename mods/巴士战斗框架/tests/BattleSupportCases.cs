// 用框架的实际三个源文件测试，只模拟游戏对象、UI、加载器和数值写入。
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game;
using MOD;
using UnityEngine;

namespace HarmonyLib
{
    public class HarmonyPatch : Attribute { public HarmonyPatch(Type t, string name, params Type[] args){} public HarmonyPatch(Type t,string name,MethodType k){} }
    public class HarmonyPriority : Attribute { public HarmonyPriority(int value){} }
    public static class Priority { public const int First=800,Last=0; }
    public enum MethodType { Getter }
}
namespace UnityEngine { public class Sprite {} }
namespace MOD
{
    public enum ERoleExtraAttribute { CurrentHp }
    public enum ELifeState { Death,SevereWound,Healthy }
    public enum EBuffTriggerType { RoundStart, RoundEnd, BattleEnd }
    public class ChangeAttrData { public int Value; public ChangeAttrData(ERoleExtraAttribute _, string value){Value=int.Parse(value);} }
}
namespace Game
{
    public class Entry { public string Key; public int Value; }
    public class Stat
    {
        public int Value=100;
        public List<Entry> _maxSources=new(),_sources=new();
        public int MaxValue=>100+_maxSources.Sum(v=>v.Value);
        public void RemoveMax(string key)=>_maxSources.RemoveAll(v=>v.Key==key);
        public void Remove(string key)=>_sources.RemoveAll(v=>v.Key==key);
        public void Add(string key,int n)=>_sources.Add(new Entry{Key=key,Value=n});
        public void Assign(int n)=>Value=n+_sources.Sum(v=>v.Value);
    }
    public class RoleData
    {
        public List<BuffData> BuffList=new();
        public Stat Armor=new(),Hp=new();
        public ELifeState LifeState=ELifeState.Healthy;
        public int Floor;
        public Task ChangeAttr(bool active,ChangeAttrData delta,bool playAnim,bool showChangeTip)
        { Hp.Value=Math.Max(Floor,Hp.Value+delta.Value); return Task.CompletedTask; }
        public Task ChangeMaxValue(bool active,string amount,string key,ERoleExtraAttribute extraAttr)
        { Hp._maxSources.Add(new Entry{Key=key,Value=int.Parse(amount)});return Task.CompletedTask; }
    }
    public class Icon { public Task GetResLoad(Action<Sprite> show){show(new Sprite());return Task.CompletedTask;} }
    public class Table { public Icon IconPathReference=new(); }
    public class BuffData
    {
        public int Id,CurLayer; public bool DisableBuff; public Table Config=new();
        public BattleRole TargetRole; public LocalizationKeyData Description=>null;
        public void RemoveBuff(){}
        public Task ChangeLayer(BattleRole role,int n){CurLayer+=n;return Task.CompletedTask;}
    }
    public class Hud { public List<int> Values=new(); public void ShowHudNum(int n,object t,bool isHit)=>Values.Add(n); }
    public class Model { public Hud Hud=new();public object transform;public void PlayHit(){} public void PlayRecover(){} }
    public class DamageAdditionalData { public bool IsWeaponDamage=true; }
    public class ActionData { public bool IsAttackAction,IsRunning; }
    public class RoleHitData {}
    public class BattleSettlementContext {}
    public class BattleRole
    {
        public RoleData Data=new();public Model Model=new(); public ActionData CurrentBehaviourData;
        public bool IsAlly=true,IsDeath,IsEscape,IsRemoved;
        public BuffData GetBuff(int id)=>Data.BuffList.FirstOrDefault(b=>b.Id==id);
        public BuffData Give(int id,int count){var b=new BuffData{Id=id,CurLayer=count,TargetRole=this};Data.BuffList.Add(b);return b;}
        public Task RemoveBuff(int id,bool showChangeTip){Data.BuffList.RemoveAll(b=>b.Id==id);return Task.CompletedTask;}
        public Task SetLiftState(ELifeState state){Data.LifeState=state;return Task.CompletedTask;}
        public void OnHit(){} public void SetDamage(){} public void TriggerBuffs(){}
    }
    public class BattleFightContent
    {
        public bool IsRestartBattleBreak,IsGiveUpBattleBreak,IsFightOver;
        public int Round=1;
        public List<BattleRole> Allies=new(),CurWaveEnemies=new();
        public void UnInstall(){} public void UninstallOnRestart(){}
    }
    public static class BattleHelper { public static BattleFightContent FightContent; public static bool IsInBattle=true,GameOptionIsBreak; }
    public static class PrefabSingleton<T> where T:new() {public static bool HasInstance=true;public static T Instance=new(); }
    public class UIBattlePanel { public void UpdateRoleBuffShow(BattleRole r){} }
    public class HUDBuffElement {public BuffData Buff; public Label Text_Round=new();public void UpdateBuffLayerShow(){} }
    public class Label {public string text;}
    public class LocalizationKeyData {public string InputText;}
}
namespace BusCombat
{
    using static BattleStatus;
    public static class BattleStatus
    {
        public const int BloodShieldId=97264031,BloodBarrierId=97264030,AmpuleId=97264032,HeatDeviceId=97264029,StunnedId=101,BindId=97264008;
        public static int Layers(BattleRole role,int id)=>role.GetBuff(id) is {DisableBuff:false} b?b.CurLayer:0;
        public static bool CanHit(BattleRole r)=>r?.Data!=null&&!r.IsDeath&&!r.IsRemoved&&!r.IsEscape;
    }
    public class StatusSet {public static StatusSet[] All={new StatusSet()};}
    public static class StatusText { public static bool IsEnglish; }
    public static class NextRoundBuffs {public static int Binds,Last;public static void Queue(BattleRole from,BattleRole to,int id,int n){Binds+=n;Last=id;} }
    public static class Tremor
    {
        public static int Lost,Numbers;
        public static Task ClearBurstStun(BattleRole role,bool end,StatusSet set)=>Task.CompletedTask;
        public static void ShowStatusLoss(BattleRole role,Sprite icon,int n){Lost=n;Numbers++;}
        public static Task AddLayers(BattleRole from,BattleRole to,int id,int layers,bool show,object[] args)
        {to.Give(id,layers);return Task.CompletedTask;}
    }
    public static class DeferredDamageNumbers
    {
        public static int Display,Expected;
        public static IDisposable ReplaceNext(BattleRole r,int value,int expected){Display=value;Expected=expected;return null;}
    }

    public static partial class BattleSupport
    {
        static int tests;
        static void Check(bool value,string note) {if(!value)throw new Exception(note);tests++;}
        static uint Hit(BattleRole r,uint value)
        {
            Absorb.Prefix(r,ref value,true,true,true,out var scope);
            scope?.Dispose();return value;
        }
        static Task Phase(BattleRole r,EBuffTriggerType phase, Task prior=null)
        {
            Task t=prior??Task.CompletedTask;Tick.Postfix(r,phase,ref t);return t;
        }
        static async Task<bool> Lethal(BattleRole r)
        {
            r.Data.Hp.Value=0;
            Task result=Task.CompletedTask;
            bool rescued=TryRescue(r,ELifeState.SevereWound,ref result);
            await result;return rescued;
        }

        public static async Task<int> Run()
        {
            foreach(int n in new[]{1,2,3,4})
            foreach(bool direct in new[]{true,false})
            {
                var f=BattleHelper.FightContent=new BattleFightContent();
                for(int i=0;i<n;i++)f.Allies.Add(new BattleRole());
                var roster=f.Allies.ToArray();
                var guest=new BattleRole(); f.Allies.Add(guest);
                var guide=new BattleRole(); f.Allies.Add(guide);
                var hero=roster[0];
                var rules=new AmpuleRules(direct?3:6,10,restoreShield:direct);
                await ConfigureAmpules(f,roster,rules);
                await ConfigureAmpules(f,roster.Reverse(),rules);
                Check(hero.Data.Hp.MaxValue==110 && Raw(guest,AmpuleId)==null,"不重复加血和召唤物名单");
                int start=n==1?300:n==2?200:150;
                if(direct)
                {
                    var shield=new BloodShieldRules(start,1,5,1,n==1?880050:BindId);
                    foreach(var ally in roster)await ConfigureShield(f,ally,shield);
                    Check(Hit(hero,12)==0 && Layers(hero,BloodShieldId)==start-12 && hero.Model.Hud.Values.Single()==12,"多段全挡");
                    await ConfigureShield(f,hero,shield);
                    await Phase(hero,EBuffTriggerType.RoundStart);await Phase(hero,EBuffTriggerType.RoundStart);
                    Check(Layers(hero,BloodShieldId)==start-7 && hero.Data.Armor._sources.Sum(v=>v.Value)==1,"单轮回复与护甲");
                    int prev=NextRoundBuffs.Binds;
                    Bind.Prefix(new BattleRole{IsAlly=false},hero,new DamageAdditionalData(),true);
                    Check(NextRoundBuffs.Binds==prev+1 && NextRoundBuffs.Last==shield.BindStatusId,"下回合束缚");
                    var zh = Describe(BloodShieldId,Find(hero),false);
                    var en = Describe(BloodShieldId,Find(hero),true);
                    Check(zh.Contains("<color=#55D8EF>[回合开始时]</color> 恢复5层") &&
                        en.Contains("<color=#55D8EF>[Turn Start]</color> Restore 5"),"护盾双语恢复");
                    Check(zh.Contains("<color=#A8E96D>[命中时]</color> 下回合") &&
                        en.Contains("<color=#A8E96D>[On Hit]</color>") && en.Contains("next turn") &&
                        zh.Contains($"[[buff:{shield.BindStatusId}]]<color=#8CD6EB>束缚</color>") &&
                        en.Contains($"[[buff:{shield.BindStatusId}]]<color=#8CD6EB>Bind</color>"),"两种束缚标记与下回合时机");
                    Check(Describe(AmpuleId,Find(hero),false).Contains($"[[buff:{BloodShieldId}]]<color=#8CD6EB>鲜血护盾</color>") &&
                        Describe(AmpuleId,Find(hero),true).Contains($"[[buff:{BloodShieldId}]]<color=#8CD6EB>Blood Shield</color>"),"救援恢复护盾");
                    await ResetBarrier(guide,hero,6);
                    Check(Hit(hero,10)==4 && Layers(hero,BloodShieldId)==start-7 && DeferredDamageNumbers.Display==10 && DeferredDamageNumbers.Expected==4,"单击只扣一种盾");
                    Check(Hit(hero,(uint)(start-3))==4 && Layers(hero,BloodShieldId)==0,"下一击消耗护盾");
                }
                else
                {
                    foreach(var r in f.Allies)await ResetBarrier(guide,r,r==guide?600:n==1?150:100);
                    Check(Layers(guest,BloodBarrierId)==(n==1?150:100) && SpendBarrier(guide,601)==600,"屏障含召唤物、实际消耗");
                    await ResetBarrier(guide,guide,800);Check(Layers(guide,BloodBarrierId)==600,"屏障上限");
                    await ResetBarrier(guide,guide,2);guide.Data.Hp.Value=3;
                    Check(await PayBloodCost(guide,8)==4 && guide.Data.Hp.Value==1 && guide.Model.Hud.Values.Single()==4,"血泪保底合并跳数");
                    await ResetBarrier(guide,guide,6);
                    Check(await PayBloodCost(guide,3)==3 && guide.Data.Hp.Value==1 && Layers(guide,BloodBarrierId)==3,"血泪纯屏障");
                }
                for(int left=rules.InitialLayers-1;left>=0;left--)
                {
                    if(direct && left==0){hero.Data.Armor.Remove(ArmorKey);await hero.RemoveBuff(BloodShieldId,false);}
                    Check(await Lethal(hero) && hero.Data.Hp.Value==110 && roster.All(r=>Layers(r,AmpuleId)==left),"全体同步和单人救援");
                    Check(Layers(hero,BloodShieldId)==(direct?start:0),"按剧本恢复护盾");
                    Check(hero.Data.Armor._sources.Count==(direct?1:0),"多次救援不叠护甲");
                }
                Check(!await Lethal(hero) && Raw(hero,AmpuleId)!=null && hero.Data.Hp.MaxValue==110,"耗尽保留图标、生命上限");
                await Clear(f);
                Check(hero.Data.Hp.MaxValue==100 && !hero.Data.Armor._sources.Any() && !hero.Data.BuffList.Any(),"清场");
            }
            var fight=BattleHelper.FightContent=new BattleFightContent();
            var a=new BattleRole();var other=new BattleRole();fight.Allies.Add(a);
            var enemy=new BattleRole{IsAlly=false};fight.CurWaveEnemies.Add(enemy);
            var duel=new AmpuleRules(3,clearStagger:true,requireOtherAlly:true,beforeOneHpLock:true);
            await ConfigureAmpules(fight,new[]{a},duel);
            Check(!BeforeLastHp(a) && !await Lethal(a) && Layers(a,AmpuleId)==3,"孤身不可救");
            Check(Describe(AmpuleId,Find(a),false).Contains("保留1点") && Describe(AmpuleId,Find(a),true).Contains("another living ally"),"安瓿动态条件");
            Check(Describe(AmpuleId,Find(a),false).Contains("<color=#EE827B>[受到致命伤害时]</color> 若另有友方存活") &&
                Describe(AmpuleId,Find(a),true).Contains("<color=#EE827B>[On Lethal Damage]</color>"),"安瓿双语致命伤害时机");
            a.Data.Hp.Value=70;fight.Allies.Add(other);
            await ConfigureAmpules(fight,new[]{enemy},new AmpuleRules(6,10));
            a.Give(101,1);a.Give(108,1);
            Check(BeforeLastHp(a) && await Lethal(a) && Raw(a,101)==null && Raw(a,108)==null,"锁血优先、解除混乱");
            Check(Layers(enemy,AmpuleId)==6 && !BeforeLastHp(enemy),"敌我独立");
            other.IsRemoved=true;
            Check(!BeforeLastHp(a),"离场友军不计存活");
            bool conflict=false;
            try{await ConfigureAmpules(fight,new[]{a},new AmpuleRules(6));}catch(InvalidOperationException){conflict=true;}
            Check(conflict && Layers(a,AmpuleId)==2,"不同剧本不能抢占队伍");
            a.Give(HeatDeviceId,3);a.Data.Hp.Value=100;a.Data.Floor=99;
            var gate=new TaskCompletionSource<bool>();
            Task h1=Phase(a,EBuffTriggerType.RoundEnd,gate.Task),h2=Phase(a,EBuffTriggerType.RoundEnd,gate.Task);
            gate.SetResult(true);await Task.WhenAll(h1,h2);
            Check(HeatLoss(100,3)==2 && Tremor.Lost==1 && Tremor.Numbers==1 && Raw(a,HeatDeviceId)==null,"合并向上取整、锁血后实际损失一次");
            fight.Round++;a.Data.Floor=0;a.Give(HeatDeviceId,3);
            await Phase(a,EBuffTriggerType.RoundEnd);
            Check(a.Data.Hp.Value==97 && Tremor.Numbers==2,"独立向导热量无接待条件");
            await Clear(fight);
            a.Give(885229,0);a.Give(885204,12);a.Give(885431,5);a.Give(885432,7);
            a.Data.Hp._maxSources.Add(new Entry{Key=LegacyHpKey,Value=10});
            Check(Hit(a,8)==8 && !await Lethal(a),"原包单独处理旧号");
            a.Data.Hp.Value=78;other.IsRemoved=false;
            await ImportValennaSave(a);await ImportValennaSave(a);
            await ConfigureAmpules(fight,new[]{a,other},new AmpuleRules(3,10,restoreShield:true));
            await ConfigureShield(fight,a,new BloodShieldRules(200,1,5,1));
            Check(Layers(a,AmpuleId)==0 && Layers(other,AmpuleId)==0 && !await Lethal(a) && a.Data.Hp.MaxValue==110,"读档零层不补满");
            Check(Layers(a,BloodShieldId)==12 && Layers(a,BloodBarrierId)==5 && Layers(a,HeatDeviceId)==7,"旧盾和高温保留");
            await Phase(a,EBuffTriggerType.BattleEnd);await Clear(fight);
            Check(!a.Data.BuffList.Any() && a.Data.Hp.MaxValue==100,"战斗结束清理迁移来源");
            a.Data.Hp.Value=100;
            await ConfigureAmpules(fight,new[]{a,other},new AmpuleRules(1,shared:false));
            Check(await Lethal(a) && !await Lethal(a) && Layers(other,AmpuleId)==1,"重开与个人层数");
            await Clear(fight);
            await ConfigureAmpules(fight,new[]{a,other},new AmpuleRules(1));
            Check(await Lethal(a) && !await Lethal(other),"末层只消耗一次");
            await Clear(fight);
            await ConfigureAmpules(fight,new[]{a},new AmpuleRules(3,rescue:false));
            Check(!Describe(AmpuleId,Find(a),false).Contains("致命伤害") &&
                !Describe(AmpuleId,Find(a),true).Contains("Lethal Damage"),"未启用救援时隐藏救援说明");
            Check(!await Lethal(a) && Layers(a,AmpuleId)==3,"禁用救援");
            await Clear(fight);
            return tests;
        }
    }
}
