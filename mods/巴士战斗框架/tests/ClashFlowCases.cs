namespace HarmonyLib {
    class HarmonyPatch:Attribute {public HarmonyPatch(Type type,string name){}}
    class HarmonyPriority:Attribute {public HarmonyPriority(int n){}}
    class Priority {public const int Last=0;}
}
namespace Game.SkillData { }
namespace GamePlayEvent { }
namespace MOD { }
namespace UnityEngine { class Debug {public static void LogError(string s)=>throw new Exception(s);} }
namespace Game {
    public class BattleFightContent {
        public int Round=1;
        public bool IsSpecialBattleActive,IsFightOver,IsRestartBattleBreak,IsGiveUpBattleBreak;
        public void UninstallOnRestart(){}
        public void UnInstall(){}
    }
    public class BattleRole {
        public BattleFightContent CurFightContent;
        public int Speed;
        public bool IsDeath,IsEscape,IsRemoved,IsUnableAct,IsAlly;
        public BattleRole Data=>this;
        public int GetSkillValue(EExploreSkill skill)=>75;
        public BattleActiveBehaviorData CurrentBehaviourData;
        public List<BattleActiveBehaviorData> Slots=new();
    }
    public enum EExploreSkill { Combat }
    public enum EBattleActionType { Attack,Other }
    public class BattleActiveBehaviorData {
        public BattleRole Self;
        public EBattleActionType ActionType;
        public bool IsRunning,ActionFinish,IsThrowItemSkill;
        public object MagicData,Config=new();
        public BattleActiveBehaviorData BattleSkillData=>this;
        public List<BattleRole> Targets=new();
        public void DiceCheckProcess(){}
    }
    class CurrentGame {public static BattleFightContent FightContent;}
    class CoreHelper {
        public static bool IsInNetworkWorld,GameOptionIsBreak;
        public static int RandomRange(int low,int high)=>low;
    }
}
namespace BusCombat {
    public static partial class BusApi {
        static partial void CopyClash(BusProfile config,BusProfile profile);
        internal static List<BusProfile> Profiles=new();
    }
    class StatusDice {public static int ClashBonus(BattleRole x)=>7;}
    class AttackHand {public static bool IsAutomaticRepeat(BattleActiveBehaviorData a)=>false;}
    class BusActionWarning {
        public static Func<BattleRole,int> GetSlotCount=x=>x.Slots.Count;
        public static Func<BattleRole,int,BattleActiveBehaviorData> GetSlotData=(x,i)=>x.Slots[i];
    }
    class ClashView {
        public static int Shows;
        public static Task Show(BattleRole a,BattleRole b,CoinClash c,Func<bool> live){Shows++;return Task.CompletedTask;}
    }
    public static class ClashFlowCases {
        static void Check(bool value,string task){if(!value)throw new Exception(task);}
        static bool Roll(BattleActiveBehaviorData action){
            var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static;
            var hook=typeof(BattleClash).GetNestedType("Execute",flags).GetMethod("Prefix",flags);
            var args=new object[]{action,null};
            var original=(bool)hook.Invoke(null,args);
            if(!original)((Task)args[1]).GetAwaiter().GetResult();
            return original;
        }
        public static void Run(){
            var fight=CurrentGame.FightContent=new BattleFightContent();
            var ally=new BattleRole{IsAlly=true,CurFightContent=fight};
            var boss=new BattleRole{CurFightContent=fight};
            BattleActiveBehaviorData Add(BattleRole x,BattleRole t){
                var a=new BattleActiveBehaviorData{Self=x};a.Targets.Add(t);
                x.Slots.Add(a);x.CurrentBehaviourData=a;return a;
            }
            var a=Add(ally,boss);var b=Add(boss,ally);var c=Add(ally,boss);var d=Add(boss,ally);
            int used=0,paid=0,won=0;
            var profile=new BusProfile();
            BusApi.Profiles.Add(profile);
            profile.ClashAttack=(act,t)=>new ClashMove(new ClashPower("试招",act.Self==ally?18:12,1,2,100),r=>{
                used++;return Task.CompletedTask;
            }){
                Prepare=()=>{paid++;return Task.CompletedTask;},
                OnResult=r=>{if(!r.Defeated)won++;return Task.CompletedTask;}
            };
            Check(Roll(a)&&paid==0,"无开关不消耗");
            profile.ClashBattle=f=>ReferenceEquals(f,fight);
            CoreHelper.IsInNetworkWorld=true;
            Check(Roll(a)&&paid==0,"联机不接管");
            CoreHelper.IsInNetworkWorld=false;
            Check(BattleClash.PreviewOpponent(b)==a&&paid==0&&used==0&&!BattleClash.Consumed(a),"预览实际互指槽不付费或消耗");
            Check(!Roll(b)&&BattleClash.Consumed(a)&&!BattleClash.Consumed(c),"后手按槽配对");
            Check(BattleClash.PreviewOpponent(a)==null,"已消耗槽无预测");
            Check(!Roll(a)&&used==1&&paid==2&&won==1,"首对各消耗一次，后动槽不重复");
            Check(!Roll(c)&&!Roll(d)&&paid==4&&used==2&&won==2&&ClashView.Shows==2,"第二对独立");
            Check(BattleClash.Heads(ally,5)==85,"区间提升");
            fight.Round++;
            b.ActionFinish=d.ActionFinish=true;
            Check(!BattleClash.Consumed(a)&&!Roll(a)&&paid==5&&used==3&&won==2,"换轮清除与单方执行");
            var flags=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Static;
            typeof(BattleClash).GetNestedType("Restart",flags).GetMethod("Prefix",flags).Invoke(null,new object[]{fight});
            Check(!BattleClash.Consumed(a),"原回合重开");
            profile.ClashAttack=(act,target)=>null;
            Check(Roll(a)&&paid==5,"未适配攻击还原");
            fight.Round++;
            b.ActionFinish=d.ActionFinish=false;
            var fast=new BattleRole{IsAlly=true,CurFightContent=fight,Speed=9};
            var quick=Add(fast,boss);
            b.Targets.Add(fast);
            d.ActionFinish=true;
            int hits=0;
            profile.ClashAttack=(act,target)=>new ClashMove(
                new ClashPower("范围",act.Self==boss?1:25,1,2,100,act==b?ClashCoin.Red:ClashCoin.Normal),outcome=>{
                    if(act==b&&outcome.Defeated&&outcome.Remains)hits+=act.Targets.Count;
                    return Task.CompletedTask;
                });
            Check(!Roll(a)&&!BattleClash.Consumed(b),"较慢者先执行也不抢群攻");
            Check(!Roll(b)&&BattleClash.Consumed(quick)&&hits==2,"无主群攻由最快者应战，败退红币仍命中两人");
            fight.Round++;
            BattleClash.SetPrimary(b,ally,c);
            Check(BattleClash.MainTarget(b)==ally&&BattleClash.TargetSlot(b)==c,"指定主目标及槽");
            Check(!Roll(quick)&&!Roll(a)&&!BattleClash.Consumed(b),"副目标和同角色其他槽不抢线");
            Check(!Roll(c)&&BattleClash.Consumed(b)&&hits==4,"互指主槽只拼一次");
            fight.Round++;
            Check(BattleClash.MainTarget(b)==null&&BattleClash.TargetSlot(b)==null,"下回合清除主槽");
            d.ActionFinish=false;
            BattleClash.SetPrimary(a,boss,d);
            Check(!Roll(b)&&!BattleClash.Consumed(a),"指定第二槽，不被第一槽占用");
            Check(!Roll(a)&&BattleClash.Consumed(d),"手动选中第二槽");
            fight.Round++;
            BattleClash.SetPrimary(a,boss,d);
            BattleClash.SetPrimary(a,null);
            Check(BattleClash.MainTarget(a)==null,"撤销选择");
            fight.Round++;
            boss.Speed=2;ally.Speed=10;fast.Speed=2;
            var later=new BattleRole{IsAlly=true,CurFightContent=fight,Speed=8};
            var take=Add(later,boss);
            void Redirect(BattleRole target){b.Targets.Clear();b.Targets.Add(target);}
            Redirect(ally);
            BattleClash.SetPrimary(b,ally,redirect:Redirect);
            BattleClash.MarkDirectedGuard(b);
            Check(BattleClash.IsDirectedGuard(b)&&BattleClash.MainTarget(b)==ally&&!BattleClash.IsDirectedGuard(quick),"定向防御单独标记，蓝线指向敌人");
            Check(!BattleClash.CanChallenge(quick,b),"和发起者同速不能抢线");
            fast.Speed=4;
            BattleClash.SetPrimary(quick,boss,b);
            Check(b.Targets.Single()==fast&&BattleClash.TargetSlot(b)==quick,"比发起者快即可，不比较原主目标");
            Check(BattleClash.CanPreviewClaim(take,b)&&BattleClash.PreviewOpponent(b)==quick&&b.Targets.Single()==fast,"试接不抢线");
            later.Speed=fast.Speed;
            Check(!BattleClash.CanPreviewClaim(take,b),"同速后选不显示接管");
            later.Speed=8;
            BattleClash.SetPrimary(take,boss,b);
            Check(b.Targets.Single()==later,"更快的后来者接走");
            Check(BattleClash.IsDirectedGuard(b)&&BattleClash.MainTarget(b)==later&&BattleClash.TargetSlot(b)==take,"定向防御跟随抢线槽");
            fast.Speed=8;
            BattleClash.RefreshClaims(fight);
            Check(b.Targets.Single()==fast,"两人同速取先确认者");
            BattleClash.SetPrimary(quick,null);
            Check(b.Targets.Single()==later,"撤销后恢复次快");
            BattleClash.SetPrimary(take,null);
            Check(b.Targets.Single()==ally&&BattleClash.TargetSlot(b)==null,"撤销全部恢复原定主目标");
            Check(BattleClash.IsDirectedGuard(b)&&BattleClash.MainTarget(b)==ally,"撤销保留定向防御");
            BattleClash.SetPrimary(b,ally,c,locked:true,redirect:Redirect);
            Check(!BattleClash.IsDirectedGuard(b),"同一槽重选其他技能清除蓝线");
            BattleClash.SetPrimary(c,boss,b,locked:true);
            fast.Speed=99;
            Check(!BattleClash.CanPreviewClaim(quick,b)&&BattleClash.PreviewOpponent(b)==c,"锁定只预览实际对手");
            BattleClash.SetPrimary(quick,boss,b);
            Check(!BattleClash.CanChallenge(quick,b)&&BattleClash.TargetSlot(b)==c&&
                  b.Targets.Single()==ally,"无法改变拼点目标");
            Check(!Roll(quick)&&!BattleClash.Consumed(b)&&!Roll(c)&&BattleClash.Consumed(b),"速度99不能抢锁定槽");
            Console.WriteLine("实际配对代码通过，含多槽、单方、关闭、联机、重开和重复执行检查");
        }
    }
}
