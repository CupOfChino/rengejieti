using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using BattleSkillEvent;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using Newtonsoft.Json;
using UnityEngine;
using BusCombat;
using B = BusCombat.BattleStatus;
using Rng = UnityEngine.Random;

namespace RienPartner
{
    internal static partial class Rien
    {
        static int Hp(BattleRole x)=>x.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentHp);
        static int MaxHp(BattleRole x)=>Math.Max(1,x.Data.GetRoleExtraAttrMaxValue(ERoleExtraAttribute.CurrentHp));
        static bool HasSan(BattleRole x)=>x?.Data!=null&&x.Data.RoleType is ERoleType.Human or ERoleType.Investigator or ERoleType.Partner;
        static int San(BattleRole x)=>HasSan(x)?x.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentSan):0;
        static Task Change(BattleRole x,ERoleExtraAttribute type,int value)=>value==0||!Alive(x)?Task.CompletedTask:
            x.Data.ChangeAttr(true,new ChangeAttrData(type,value.ToString()));
        static Task Sanity(BattleRole x,int value)=>HasSan(x)?Change(x,ERoleExtraAttribute.CurrentSan,value):Task.CompletedTask;
        static bool Enemy(BattleRole x,BattleRole y)=>Alive(x)&&Alive(y)&&x.IsAlly!=y.IsAlly&&y.CheckCanBeSelectedAsTarget(x);
        static IEnumerable<BattleRole> Opposite(BattleRole x){
            var f=BattleHelper.FightContent;
            if(f==null)return Array.Empty<BattleRole>();
            return (x.IsAlly?f.CurWaveEnemies.Cast<BattleRole>():f.Allies).Where(y=>Enemy(x,y)).Distinct().ToArray();
        }
        static readonly AsyncLocal<BuffData> Removing=new();
        static async Task Clear(BattleRole x,int id){
            id=Effective(x,id);
            var b=x?.GetBuff(id);if(b==null)return;
            var old=Removing.Value;Removing.Value=b;
            try{await x.RemoveBuff(id,showChangeTip:false);}finally{Removing.Value=old;}
        }
        [HarmonyPatch(typeof(BuffHelper),nameof(BuffHelper.RemoveBuff))]
        static class Protect{
            static bool Prefix(BattleRole __0,int __1,ref Task __result){
                if(__1!=Wound&&__1!=Concealed&&__1!=BossWound&&__1!=BossMask||!Wears(__0,Mask)||ReferenceEquals(__0.GetBuff(__1),Removing.Value))return true;
                __result=Task.CompletedTask;return false;
            }
        }
        static async Task Set(BattleRole source,BattleRole target,int id,int n){
            if(n<=0||id==Addiction&&(!Mine(target)||!Unmasked(target))){await Clear(target,id);return;}
            if(!Alive(target))return;
            if((id==Hermes||id==BossHermes)&&IsRoofBoss(target)&&StateFor(target)?.Roof is {} boss)
                n=Math.Min(n,RoofRules.HermesCap(boss.Round));
            id=Effective(target,id);
            if(source==target&&IsRoofBoss(target)&&StateFor(target)?.Roof is {} roof)roof.Own.Add(id);
            if(target.GetBuff(id)==null)await target.AddBuff(source,id);
            var b=target.GetBuff(id);
            if(b!=null&&b.CurLayer!=n)await b.ChangeLayer(target,n-b.CurLayer);
            if(id==Wound||id==Concealed||id==BossWound||id==BossMask)RefreshMask(target);
        }
        static async Task Give(BattleRole x,BattleRole y,int id,int n){
            if(!Alive(y)||n<=0)return;
            if(id>=B.TremorId&&id<=B.LastId){
                if(x==y&&IsRoofBoss(y)&&StateFor(y)?.Roof is {} roof)roof.Own.Add(id);
                if(id==Sinking&&IsAddicted(x))++n;
                await B.Grant(x,y,id,n);return;
            }
            if(id<886151){for(int i=0;i<n&&Alive(y);i++)await y.AddBuff(x,id);return;}
            int cap=id==Blessing||id==Hermes?9:id==Fortune?200:id==Wound&&IsRoofBoss(y)?5:int.MaxValue;
            await Set(x,y,id,Math.Min(cap,Layers(y,id)+n));
        }
        static Task GainHeart(BattleRole x)=>Mine(x)&&Alive(x)&&x.GetBuff(Effective(x,Heart))==null
            ?Set(x,x,Heart,1):Task.CompletedTask;
        static Task Breath(BattleRole x,int n)=>Give(x,x,B.BreathId,n+(Layers(x,Heart)>0?1:0));
        internal enum MaskRescue { Available,Pending,Spent }
        internal sealed class State{
            public MaskRescue Rescue;
            public int Round=-1,End=-1,Stage,Version,AddictionRounds,Bits,LockAt=-1,NoStack=-1;
            public readonly Announcements Speech=new();
            public readonly RienMoves Moves=new();
            public bool Done,Used,Ready,PendingWound,Running,Ending;
            public BattleRole Target,CounterFocus;
            public BattleRole Mistaken;
            public RoofBattle Roof;
            public bool Introduced;
            public int CounterSlots,CounterSpent,GuardRound=-1;
            public bool CountersSet;
            public int[] Tagged=Array.Empty<int>();
        }
        static readonly ConditionalWeakTable<BattleFightContent,Dictionary<BattleRole,State>> Fights=new();
        static State StateFor(BattleRole x,bool create=false){
            var f=BattleHelper.FightContent;if(f==null||x==null)return null;
            var roles=Fights.GetOrCreateValue(f);
            if(!roles.TryGetValue(x,out var s)&&create){
                roles[x]=s=new State();
                if(!IsRoofBoss(x)&&Flags()?.TryGetValue(Key(x,"draw"),out string bits)==true&&int.TryParse(bits,out int mask))s.Bits=mask&511;
                if(Layers(x,Wound)>0)s.Version=1;
            }
            return s;
        }
        // 统一从框架排队。预览只进 HUD，生效跟随受益者的回合，施加者退场也不丢失。
        static void Queue(BattleRole x,BattleRole y,int buff,int count)=>
            BusCombat.NextRoundBuffs.Queue(x,y,buff,applications:count);
        static async Task Draw(BattleRole x,State s,int w){
            if(s.NoStack==s.Round||!Rules.TryDraw(ref s.Bits,w))return;
            var flags=IsRoofBoss(x)?null:Flags();if(flags!=null)flags[Key(x,"draw")]=s.Bits.ToString();
            int before=Layers(x,Hermes);
            await Give(x,x,Hermes,1);
            Sound.Say(x,Announcements.Draw(before,Layers(x,Hermes)));
        }
        // 同队共享一枚指令目标。印记牌、完成条件、装备和击杀奖励仍在角色自己的 State 中。
        sealed class TeamOrder {
            internal int Round;
            internal BattleRole Target;
            internal readonly Dictionary<BattleRole,State> Members=new();
        }
        static readonly ConditionalWeakTable<BattleFightContent,TeamOrder> TeamOrders=new();
        // 只有所有仍在场的成员都无法攻击原目标时才改派，不能因单人的限制来回切换。
        static bool ValidOrder(BattleFightContent fight,TeamOrder order)=>
            Alive(order.Target)&&!order.Target.IsAlly&&fight.CheckInCurWaveRoles(order.Target)&&
            order.Members.Keys.Any(member=>Enemy(member,order.Target));

        static async Task JoinOrder(BattleFightContent fight,BattleRole x,State s){
            if(!TeamOrders.TryGetValue(fight,out var order)||order.Round!=fight.Round){
                TeamOrders.Remove(fight);
                order=new TeamOrder{Round=fight.Round};
                TeamOrders.Add(fight,order);
            }
            order.Members[x]=s;
            if(ValidOrder(fight,order)){
                s.Target=order.Target;
                if(!s.Running)Aura.FaceTarget(x,s.Target);
                return;
            }
            var old=order.Target;
            var choices=order.Members.Keys.Where(Alive).SelectMany(Opposite).Distinct().ToArray();
            var target=order.Target=choices.Length==0?null:choices[Rng.Range(0,choices.Length)];
            // 在等待 Buff 回调前同步目标。多名里恩同一时刻发现目标退场时只改派一次。
            foreach(var member in order.Members){
                member.Value.Target=target;
                if(target!=null&&Alive(member.Key)&&!member.Value.Running)Aura.FaceTarget(member.Key,target);
            }
            if(old!=null&&old!=target)await Clear(old,Mark);
            if(target==null||order.Target!=target||BattleHelper.FightContent!=fight||
                !TeamOrders.TryGetValue(fight,out var current)||current!=order||!ValidOrder(fight,order))return;
            var source=Enemy(x,target)?x:order.Members.Keys.First(member=>Enemy(member,target));
            await Set(source,target,Mark,1);
            if(order.Target==target&&Alive(target))Aura.Track(target);
        }
        static async Task LeaveOrder(BattleRole x,State s){
            var fight=BattleHelper.FightContent;
            if(fight==null||!TeamOrders.TryGetValue(fight,out var order)||order.Round!=s.Round||
                !order.Members.Remove(x))return;
            s.Target=null;
            if(order.Members.Count!=0)return;
            TeamOrders.Remove(fight);
            if(order.Target!=null)await Clear(order.Target,Mark);
        }
        [HarmonyPatch(typeof(BattleRole),nameof(BattleRole.ActionEnd))]
        static class CheckOrderAfterAction {
            static void Postfix(ref Task __result){
                var fight=BattleHelper.FightContent;
                if(fight!=null&&TeamOrders.TryGetValue(fight,out var order))
                    __result=Refresh(__result,fight,order);
            }
            static async Task Refresh(Task prior,BattleFightContent fight,TeamOrder order){
                await prior;
                if(fight!=BattleHelper.FightContent||!BattleHelper.IsInBattle||BattleHelper.GameOptionIsBreak||
                    fight.IsFightOver||fight.IsRestartBattleBreak||fight.IsGiveUpBattleBreak||fight.Round!=order.Round||
                    !TeamOrders.TryGetValue(fight,out var current)||current!=order||ValidOrder(fight,order))return;
                var member=order.Members.FirstOrDefault(p=>Alive(p.Key)&&p.Value.End!=order.Round);
                if(member.Key!=null)await JoinOrder(fight,member.Key,member.Value);
            }
        }
        static async Task Retarget(BattleRole x,State s,bool replacement=false){
            if(x.IsAlly&&s.Roof==null&&BattleHelper.FightContent is {} fight){
                await JoinOrder(fight,x,s);
                return;
            }
            var old=s.Target;
            var choices=Opposite(x).ToArray();
            s.Target=s.Roof!=null?Replacement(x,s,!replacement):choices.Length==0?null:choices[Rng.Range(0,choices.Length)];
            if(old!=null&&old!=s.Target)await Clear(old,Mark);
            if(s.Target!=null){
                if(!s.Running)Aura.FaceTarget(x,s.Target);
                await Set(x,s.Target,Mark,1);Aura.Track(s.Target);
            }
        }
        static readonly int[] transient={Mark};
        static async Task StartRound(BattleRole x,State s){
            var f=BattleHelper.FightContent;
            if(f==null||s.Round==f.Round)return;
            s.Round=f.Round;s.Done=false;s.Used=false;
            s.CounterSlots=s.CounterSpent=0;s.CountersSet=false;
            if(IsRoofBoss(x)){await RoofStart(x,s);return;}
            if(s.PendingWound&&s.LockAt!=s.Round)await RevealWound(x,s);
            if(Mine(x)&&!Unmasked(x)){
                s.AddictionRounds=0;
                if(x.GetBuff(Addiction)!=null)await Clear(x,Addiction);
            }
            if(Wears(x,Terminal))await Change(x,ERoleExtraAttribute.CurrentHp,1);
            if(Wears(x,Mask)){
                if(Layers(x,Wound)==0){
                    await Set(x,x,Concealed,1);
                    await Give(x,x,B.AttackLevelId,2);await Give(x,x,B.DefenceLevelDownId,2);
                    CheckLock(x);
                }else{
                    await Give(x,x,B.AttackLevelId,6);await Give(x,x,B.DefenceLevelDownId,6);
                    await Give(x,x,103,1);await Give(x,x,104,1);
                    if(Mine(x)&&Unmasked(x)){
                        var (fill,grant)=Rules.PartnerCharge(ref s.AddictionRounds,Layers(x,Hermes),IsAddicted(x));
                        if(fill)await Set(x,x,Hermes,9);
                        if(grant){
                            await Give(x,x,Addiction,1);
                            await Give(x,x,Karma,5);
                        }
                    }
                }
            }
            if(!Mine(x))return;
            s.Ready=Layers(x,Hermes)>=9;
            UpdateVersion(x,s);
            int stage=Math.Min(3,Layers(x,Blessing)/3);
            for(int i=0;i<3;i++)if(Layers(x,Unlock+i)>0)stage=Math.Max(stage,i+1);
            s.Stage=stage;
            Sound.Say(x,s.Speech.Stage(stage,false));
            AnnounceReady(x,s);
            await Sanity(x,stage);
            await Give(x,x,B.AttackLevelId,stage+Layers(x,Blessing)/3);
            await Give(x,x,B.DefenceLevelId,stage);
            if(Layers(x,Heart)>0){
                var (attack,strong)=Rules.HeartLayers(Hp(x),MaxHp(x));
                await Give(x,x,B.AttackUpId,attack);
                await Give(x,x,Strong,strong);
            }
            for(int i=0;i<4;i++)if(i!=stage)await Clear(x,Order+i);
            await Set(x,x,Order+stage,1);
            await Retarget(x,s);
            // LookStage（首轮）和 PreprepareStage 都在选招前发出 BeforeRoundStart。
            // 按手牌位置抽，不合并重名技能。9 单独留给当前的 Furioso。
            int count=AttackHand.Get(x)?.Count??9;
            s.Tagged=ChooseMarks(count,s.Ready,Rng.Range(0,count),Rng.Range(0,count-1));
            Aura.Text(x,false);
        }
        internal static int[] ChooseMarks(int count,bool ready,int first,int other){
            if(count<1)return ready?new[]{9}:Array.Empty<int>();
            if(ready)return new[]{9,first};
            if(count==1)return new[]{first};
            return new[]{first,other>=first?other+1:other};
        }
        static void AnnounceReady(BattleRole x,State s){
            if(s.Running||!Mine(x))return;
            int id=s.Speech.Ready(s.Ready,s.Version);
            if(id!=0)Sound.Say(x,id,s.Version);
        }
        static void UpdateVersion(BattleRole x,State s){
            if(IsRoofBoss(x)){s.Version=Math.Max(s.Version,RoofRules.Version(Unmasked(x),Hp(x),MaxHp(x)));return;}
            if(Layers(x,Wound)>0)s.Version=Math.Max(s.Version,Hp(x)*100<=MaxHp(x)*40?2:1);
        }
        static async Task EndRound(BattleRole x,State s,bool victory=false){
            if(s.End==s.Round||s.Round<0||s.Ending)return;
            s.Ending=true;
            try{
                if(IsRoofBoss(x)){await RoofEnd(x,s);return;}
                if(s.Stage==3&&victory)s.Done=true;
                int unused=Math.Max(0,s.CounterSlots-s.CounterSpent);
                if(unused>0){
                    // 未触发的反击槽也受 Furioso 当轮禁止积攒代行的限制，业照常结算。
                    if(s.NoStack!=s.Round)await Give(x,x,Hermes,3*unused);
                    await Give(x,x,Karma,10*unused);
                }
                if(s.Done){
                    Aura.Text(x,true);
                    await Sanity(x,2+(s.Stage==3?Rng.Range(1,5):0));
                    await Give(x,x,Blessing,3);
                }else if(s.Stage!=2&&Layers(x,Blessing)<9)await Give(x,x,Karma,8);
                int stage=Math.Max(Math.Min(3,s.Stage+(s.Done?1:0)),Layers(x,Blessing)/3);
                for(int i=0;i<3;i++)await Set(x,x,Unlock+i,stage==i+1?1:0);
                if(stage==3&&Layers(x,Unlock+2)>0)Sound.Say(x,s.Speech.Stage(stage,true));
                await Clear(x,Order+s.Stage);
                if(x.IsAlly)await LeaveOrder(x,s);
                else if(s.Target!=null)await Clear(s.Target,Mark);
                s.End=s.Round;
            }finally{s.Ending=false;}
        }
        // 锁血和混乱共用转阶段流程。同回合两者都触发时，在回合末摘面，取消下回合的重复处理。
        static async Task RevealWound(BattleRole x,State s){
            s.PendingWound=false;s.LockAt=-1;
#if DEP_CURRENT
            await ReleaseLock(x);
#else
            ReleaseLock(x);
#endif
            if(!Alive(x)||!Wears(x,Mask)||Unmasked(x))return;
            await Clear(x,Concealed);
            await Set(x,x,Wound,1);
            if(!Unmasked(x))return;
            UpdateVersion(x,s);
            var fight=BattleHelper.FightContent;
            // 伙伴只在原地换姿势。普通调查员装备假面时仍播放无对白短片。
            bool investigator=x.IsAlly&&x.Data is HeroRoleData and not PartnerRoleData;
            bool shown=IsRienPartner(x.Data)?await Aura.PartnerUnmask(x,s):
                (Mine(x)||investigator)&&await PlayCinema(x,false);
            if(!shown){
                if(fight!=BattleHelper.FightContent||StateFor(x)!=s||BattleHelper.GameOptionIsBreak)return;
                await Aura.Unmask(x);
            }
            if(fight!=BattleHelper.FightContent||StateFor(x)!=s||BattleHelper.GameOptionIsBreak)return;
            RefreshPose(x);
            await Panic(x);
        }
        static bool CanBreakMask(BattleRole x)=>Mine(x)&&!IsRoofBoss(x)&&Alive(x)&&Wears(x,Mask)&&Layers(x,Concealed)>0&&!Unmasked(x);
        static async Task ResolveMaskRescue(BattleRole x,State s){
            if(s.Rescue!=MaskRescue.Pending||s.Ending||BattleHelper.GameOptionIsBreak||StateFor(x)!=s)return;
            if(!CanBreakMask(x)){s.Rescue=MaskRescue.Available;return;}
            s.Rescue=MaskRescue.Spent;
            await Clear(x,B.StunnedId);
            if(StateFor(x)==s&&!BattleHelper.GameOptionIsBreak)await RevealWound(x,s);
        }
        const string LockKey="rien.mask.lock";
        static void CheckLock(BattleRole x){
            if(!Alive(x)||!Wears(x,Mask)||!BattleHelper.IsInBattle)return;
            var s=StateFor(x,true);if(s==null)return;
            if(Stopped(x))return;
            int old=s.Version;
            UpdateVersion(x,s);
            if(old!=s.Version)AnnounceReady(x,s);
            if(Layers(x,Concealed)==0||s.PendingWound||Hp(x)>MaskFloor(x))return;
            s.LockAt=BattleHelper.FightContent.Round;s.PendingWound=true;
#if DEP_CURRENT
            // 同一轮的生命下限已由开战时的血线锁生效。避免异步撤销后重挂留下空档。
            if(x.Data.HpBottomLimit?.SourceKey!=LockKey)_=x.Data.AddHpBottomLimit(Hp(x),LockKey);
#else
            if(x.Data.HpBottomLimit?.SourceKey==LockKey)x.Data.RemoveHpBottomLimit();
            x.Data.AddHpBottomLimit(Hp(x),LockKey);
#endif
        }
        static int MaskFloor(BattleRole x)=>IsRoofBoss(x)?RoofRules.Floor(MaxHp(x)):Rules.Threshold(MaxHp(x));
#if DEP_CURRENT
        static async Task ReleaseLock(BattleRole x){
            if(x.Data.HpBottomLimit?.SourceKey==LockKey)await x.Data.RemoveHpBottomLimit(LockKey);
#else
        static void ReleaseLock(BattleRole x){
            if(x.Data.HpBottomLimit?.SourceKey==LockKey)x.Data.RemoveHpBottomLimit();
#endif
        }
        static async Task Panic(BattleRole x){
            var rolls=Opposite(x).Where(t=>t.Data.IsHuman).Select(t=>new DiceResultData{
#if DEP_CURRENT
                Key=t.Key,CheckType=EDiceValueType.ExtraAttr,CheckId=(int)ERoleExtraAttribute.CurrentSan,
#else
                Role=t,CheckType=EDiceValueType.ExtraAttr,CheckId=(int)ERoleExtraAttribute.CurrentSan,
#endif
                OriginExtraAttr=ERoleExtraAttribute.CurrentSan,CheckValue=San(t)}).ToList();
            if(rolls.Count==0)return;
            await BattleHelper.UpdateDiceResultData(rolls);
            foreach(var d in rolls)if(d.Result!=EDiceResult.None && d.Result.GetLevel()<EDiceResult.Success.GetLevel())await d.Role.AddBuff(x,128);
        }
        static bool Cleared(BattleRole x)=>BattleHelper.FightContent is {} f&&
            !(x.IsAlly?f.AllEnemies.Cast<BattleRole>():f.AllAllies).Any(e=>e!=null&&!e.IsDeath&&!e.IsRemoved);
        static async Task EndBattle(BattleRole x,State s){
            if(s?.Introduced==true){
                // BattleEnd 清战斗层，保留本场保护直到胜利终幕播完并卸载战斗。
                ReleaseCinema(releaseMedia:false);
                await ClearRoof(s);
            }
            if(s!=null&&Mine(x)&&Alive(x)&&Cleared(x))await EndRound(x,s,true);
#if DEP_CURRENT
            await ReleaseLock(x);
#else
            ReleaseLock(x);
#endif
            if(!IsRoofBoss(x)&&Wears(x,Mask)&&Alive(x)&&Hp(x)*100>MaxHp(x)*60){
                await Clear(x,Addiction);
                await Clear(x,Wound);await Set(x,x,Concealed,1);
                RefreshPose(x);
            }
            if(x.IsAlly&&s!=null&&s.Roof==null)await LeaveOrder(x,s);
            else if(s?.Target!=null)await Clear(s.Target,Mark);
            for(int id=Mark;id<=Order+3;id++)if(id!=Hermes&&id!=886155&&(id<886159||id>886162))await Clear(x,id);
            for(int i=0;i<9;i++)await Clear(x,886171+i);
            if(BattleHelper.FightContent is {} fight)Fights.GetOrCreateValue(fight).Remove(x);
            if(Mine(x))Sound.Stop();
            Aura.Remove(x);
        }
        [HarmonyPatch(typeof(BattleRole),nameof(BattleRole.TriggerBuffs),new[]{typeof(EBuffTriggerType),typeof(object[])})]
        static class Triggers{
            // 混乱使用原生独立状态 101，CurLayer 可以为零。加入时记下，回合末结算前也检查一次。
            static void Prefix(BattleRole __instance,EBuffTriggerType __0,object[] __1){
                // 生命消耗和直接改血也走 HpChange。先记录实值，避免后续被动治疗抵消这次扣血。
                if(__0==EBuffTriggerType.HpChange&&BattleHelper.IsInBattle&&IsRoofBoss(__instance)&&
                    StateFor(__instance)?.Roof is {} roof)
                    roof.FatherLoss.Observe(BattleHelper.FightContent.Round,Hp(__instance));
                if(__0!=EBuffTriggerType.RoundEnd&&
                    !(__0==EBuffTriggerType.BuffChanged&&__1?.Length>=2&&__1[0] is B.StunnedId&&__1[1] is true))return;
                var x=__instance;
                if(!BattleHelper.IsInBattle||!CanBreakMask(x)||x.GetBuff(B.StunnedId) is not {DisableBuff:false})return;
                if(StateFor(x,true) is {Rescue:MaskRescue.Available} s)s.Rescue=MaskRescue.Pending;
            }
            static void Postfix(BattleRole __instance,EBuffTriggerType __0,object[] __1,ref Task __result){
                var x=__instance;
                if(__0==EBuffTriggerType.BuffChanged){
                    if(__1?.Length>=2&&__1[0] is Wound&&__1[1] is true&&Mine(x))
                        __result=OnWound(__result,x);
                    return;
                }
                if(x?.Data==null||__0 is not(EBuffTriggerType.BattleStart or EBuffTriggerType.BeforeRoundStart or EBuffTriggerType.RoundStart or EBuffTriggerType.RoundEnd or EBuffTriggerType.BattleEnd or EBuffTriggerType.HpChange))return;
                if(__0==EBuffTriggerType.BattleStart&&BattleHelper.FightContent is {} fight&&WearsOracle(x))
                    __result=OracleOpening(__result,x,fight);
                if(__0==EBuffTriggerType.BeforeRoundStart&&BattleHelper.FightContent is {} battle&&
                    x.GetTraitData(Reunion)?.CurrentState==ETraitState.Wake)
                    __result=ReunionRound(__result,x,battle,battle.Round);
                if(__0==EBuffTriggerType.BattleEnd&&x.GetBuff(Seat)!=null)
                    __result=RemoveSeat(__result,x);
                if(Mine(x)||Wears(x,Mask)||Wears(x,Terminal)||StateFor(x)!=null||Layers(x,Mark)>0)
                    __result=After(__result,x,__0);
            }
            static async Task RemoveSeat(Task prior,BattleRole x){await prior;await Clear(x,Seat);}
            static async Task OnWound(Task prior,BattleRole x){
                await prior;
                if(BattleHelper.IsInBattle&&x.GetBuff(Wound) is {DisableBuff:false})await GainHeart(x);
            }
            static async Task After(Task prior,BattleRole x,EBuffTriggerType trigger){
                await prior;
                if(trigger==EBuffTriggerType.BattleEnd){await EndBattle(x,StateFor(x));return;}
                if(!BattleHelper.IsInBattle||BattleHelper.FightContent==null)return;
                if(trigger==EBuffTriggerType.RoundStart&&BattleHelper.FightContent.CurrentPhase==EFightPhase.ResultStage&&
                    Mine(x)&&StateFor(x) is {} actor){
                    CaptureCounters(x,actor);
                    int protection=Rules.TakeCounterProtection(actor.CounterSlots,actor.Round,ref actor.GuardRound);
                    if(protection>0)await Give(x,x,B.ProtectionId,protection);
                    if(IsRoofBoss(x))await RoofClashes(x,actor);
                }
                if(trigger==EBuffTriggerType.RoundEnd){
                    if(Mine(x)&&StateFor(x) is {} s){
                        await EndRound(x,s,Cleared(x));
                        await ResolveMaskRescue(x,s);
                    }
                    foreach(int id in transient)await Clear(x,id);
                }
                if(!Alive(x))return;
                if(trigger==EBuffTriggerType.HpChange){
                    CheckLock(x);
                    if(IsRoofBoss(x)&&StateFor(x)?.Roof is {DamageDepth:0} roof)await GrantSteadfast(x,roof);
                    return;
                }
                if(trigger==EBuffTriggerType.BattleStart){
                    if(Mine(x)){
                        await Prepare(x,true);
                        if(Unmasked(x))await GainHeart(x);
                        else if(x.GetBuff(Addiction)!=null)await Clear(x,Addiction);
                        RefreshPose(x);
                    }
#if DEP_CURRENT
                    if(Wears(x,Mask)&&Layers(x,Wound)==0)await x.Data.AddHpBottomLimit(Math.Min(Hp(x),MaskFloor(x)),LockKey);
#else
                    if(Wears(x,Mask)&&Layers(x,Wound)==0)x.Data.AddHpBottomLimit(Math.Min(Hp(x),MaskFloor(x)),LockKey);
#endif
                    if(IsRoofBoss(x))await OpenRoof(x);
                }
                if(trigger==EBuffTriggerType.BeforeRoundStart&&(Mine(x)||Wears(x,Mask)||Wears(x,Terminal)))
                    await StartRound(x,StateFor(x,true));
            }
        }
        [HarmonyPatch(typeof(BattleFightContent),nameof(BattleFightContent.UninstallOnRestart))]
        static class Restart{
            static void Prefix(BattleFightContent __instance){
                ClearAim();
                if(Finales.TryGetValue(__instance,out var last))last.Board?.Restore();
                if(Fights.TryGetValue(__instance,out var states))
                    foreach(var x in states.Keys){
#if DEP_CURRENT
                        _=ReleaseLock(x);
#else
                        ReleaseLock(x);
#endif
                        if(states[x].Roof is {} r)foreach(var y in r.Shared)ReleaseCrown(r,y);
                        if(states[x].Roof?.EscapeWasOff==false)states[x].Mistaken?.RemoveOffAction(EBattleActionType.Escape);
                    }
                TeamOrders.Remove(__instance);
                Rewards.Remove(__instance);
                Fights.Remove(__instance);Finales.Remove(__instance);ReleaseCinema();Aura.ClearAll();Sound.Stop();
            }
        }
    }
}
