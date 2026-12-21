using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using GamePlayEvent;
using MOD;
using HarmonyLib;
using BusCombat;
using UnityEngine;
using Rng=UnityEngine.Random;
using B=BusCombat.BattleStatus;
namespace RienPartner
{
    internal static partial class Rien
    {
        const int Blood=886310,Linked=886311,Crown=886312,Blade=886313,Fortune=886314,Alert=886315,
            BossHeart=886357,BossMask=886316,BossWound=886317,BossAddiction=886318,BossHermes=886319,BossOrder=886350,Daughter=RoofRules.Daughter;
        internal sealed class RoofBattle {
            public readonly RoofRules.FatherLoss FatherLoss=new();
            public int DamageDepth;
            public int Issued,Round,PhaseRound,LastFurioso,SecondSlots,SkillBits,Weapons,Hits,Debt,Stock,LinkBonus,StartClash=-1;
            public bool Open,Special,Addicted,HitMark,Kill,KillMark,Settling;
            public int FinalRound=-1;
            public BattleRole Extra,SecondExtra;
            public readonly HashSet<BattleRole> Shared=new(),Saved=new(),Enlarged=new();
            public readonly HashSet<int> Own=new();
            public readonly List<BattleActiveBehaviorData> Plans=new();
            public readonly Dictionary<(BattleRole actor,int slot),(BattleActiveBehaviorData plan,int order)> Picks=new();
            public int PickOrder;
            public readonly Dictionary<BattleActiveBehaviorData,int> Drain=new();
            public bool EscapeWasOff;
        }
        static int Effective(BattleRole x,int id)=>!IsRoofBoss(x)?id:id switch{
            Heart=>BossHeart,Concealed=>BossMask,Wound=>BossWound,Hermes=>BossHermes,Addiction=>BossAddiction,
            >=Order and <=Order+3=>BossOrder+id-Order,_=>id};
        // 编队收益包括正式伙伴。召唤物仍可接到指令，但不参与加槽、Malkuth 和存活判定。
        static bool RoofMember(BattleRole x)=>x?.Data!=null&&x.IsAlly&&
#if DEP_CURRENT
            !x.IsNPCSummonRole&&
#endif
            !x.IsSummonRole;
        // 良秀位与 Malkuth 初始层数都按调查员判定。跟队调查员可能使用 BattleNpcRole 与 NpcRoleData。
        static bool Investigator(BattleRole x)=>RoofMember(x)&&
            x.Data is not PartnerRoleData&&x.Data.RoleType!=ERoleType.Partner&&x.Data.ConfigData is not PartnerData&&
#if !DEP_CURRENT
            x is not BattleNpcRole{IsPartner:true}&&
#endif
            (x.IsHero||x is BattleNpcRole{IsHeroNpc:true}||x.Data.RoleType==ERoleType.Investigator||x.Data is HeroRoleData);
        static BattleRole RoofActor(){
            var f=BattleHelper.FightContent;
#if DEP_CURRENT
            return f==null||BattleHelper.Record?.ModuleInfo?.ModuleKey!=RoofModule?null:f.CurWaveEnemies?.FirstOrDefault(IsRoofBoss);
#else
            return f==null||BattleHelper.Record?.ModuleKey!=RoofModule?null:f.CurWaveEnemies?.FirstOrDefault(IsRoofBoss);
#endif
        }
        static bool HasCompany(BattleRole x)=>BattleHelper.FightContent?.Allies.Any(y=>
            RoofRules.Companion(x==y,!RoofMember(y),Alive(y)&&Hp(y)>0))==true;
        const string CrownHpKey="rien.roof.malkuth.hp";
        static bool HoldsCrown(BattleRole y)=>y?.Data?.BuffList!=null&&y.GetBuff(Crown)!=null;
        static void ReleaseCrown(RoofBattle r,BattleRole y){
            if(r.Enlarged.Remove(y))y?.Data?.Hp?.RemoveMax(CrownHpKey);
        }
        static async Task SetCrown(BattleRole x,RoofBattle r,BattleRole y){
            if(r.Settling||!Alive(y))return;
            if(!HoldsCrown(y))await y.AddBuff(x,Crown,showChangeTip:r.Stock>0);
            var buff=y.GetBuff(Crown);
            if(r.Settling||buff==null)return;
            if(r.Stock==0){
                // 原生 ChangeLayer 减至零会移除状态。仅对共享池写入真实的 0 并刷新图标。
                buff.CurLayer=0;
                if(PrefabSingleton<UIBattlePanel>.HasInstance)
                    PrefabSingleton<UIBattlePanel>.Instance.UpdateRoleBuffShow(y);
            }else if(buff.CurLayer!=r.Stock)await buff.ChangeLayer(y,r.Stock-buff.CurLayer);
            if(r.Settling||!r.Enlarged.Add(y))return;
            Aura.Track(y);
            int before=Hp(y),limit=MaxHp(y);
            await y.Data.ChangeMaxValue(true,"15",CrownHpKey,extraAttr:ERoleExtraAttribute.CurrentHp);
            int gain=Math.Min(before+15,MaxHp(y))-Hp(y);
            if(gain>0)await Change(y,ERoleExtraAttribute.CurrentHp,gain);
            Plugin.RoofLog($"Malkuth {y.Data.ConfigId} 共用 {r.Stock} 层，生命上限 {limit}→{MaxHp(y)}");
        }
        static async Task OpenRules(BattleRole x,State s,BattleRole[] members,int investigators){
            // 层数与持有人共用入场判定。带伙伴时即使只有一名调查员，也走组队规则。
            bool solo=s.Mistaken!=null&&!HasCompany(s.Mistaken);
            var r=s.Roof=new RoofBattle{Stock=RoofRules.CrownStock(investigators,solo)};
            // 装备事件只加上限，战斗初始的 433 点还需补齐双蛇杖的 5 点。
            if(MaxHp(x)==433)await x.Data.ChangeMaxValue(true,"5","rien.roof.staff",extraAttr:ERoleExtraAttribute.CurrentHp);
            if(MaxHp(x)==438&&Hp(x)==433)await Change(x,ERoleExtraAttribute.CurrentHp,5);
            r.FatherLoss.Observe(BattleHelper.FightContent.Round,Hp(x));
#if DEP_CURRENT
            await ReleaseLock(x);await x.Data.AddHpBottomLimit(Math.Min(Hp(x),MaskFloor(x)),LockKey);
#else
            ReleaseLock(x);x.Data.AddHpBottomLimit(Math.Min(Hp(x),MaskFloor(x)),LockKey);
#endif
            foreach(var skill in x.Data.RoleSkills)
                if(skill.SkillValue._isExitMinMax)skill.SkillValue.SetMin(skill.SkillValue._baseValue);
            r.Own.Add(BossMask);
            if(s.Mistaken!=null){
                r.EscapeWasOff=s.Mistaken.OffActionTypes.Contains(EBattleActionType.Escape);
                await Set(x,s.Mistaken,Blood,1);
#if DEP_CURRENT
                await s.Mistaken.AddOffAction(EBattleActionType.Escape);
#else
                s.Mistaken.AddOffAction(EBattleActionType.Escape);
#endif
            }
            foreach(var y in members){
                if(!RoofRules.Share(RoofMember(y),y==s.Mistaken,solo))continue;
                r.Shared.Add(y);
                await SetCrown(x,r,y);
            }
        }
        static async Task ClearRoof(State s){
            if(s?.Roof is not {} r||r.Settling)return;
            r.Settling=true;
            ClearAim();
            // Boss 的 BattleEnd 在友方清理前触发。终局会临时缩减场上名单，始终遍历本场共享池。
            var fight=BattleHelper.FightContent;
            bool victory=fight?.CurrentResult==EFightResult.HeroWin&&!BattleHelper.GameOptionIsBreak&&
                !fight.IsRestartBattleBreak&&!fight.IsGiveUpBattleBreak;
            foreach(var y in r.Shared){
                if(Alive(y)&&HasSan(y)){
                    int gain=RoofRules.CrownRecovery(victory,HoldsCrown(y),San(y),
                        y.Data.GetRoleExtraAttrMaxValue(ERoleExtraAttribute.CurrentSan));
                    if(gain>0)await Sanity(y,gain);
                }
                ReleaseCrown(r,y);
                await Clear(y,Crown);
            }
            if(s.Mistaken!=null){
                foreach(int key in new[]{Blood,Linked,Blade,Seat})await Clear(s.Mistaken,key);
#if DEP_CURRENT
                if(!r.EscapeWasOff)await s.Mistaken.RemoveOffAction(EBattleActionType.Escape);
#else
                if(!r.EscapeWasOff)s.Mistaken.RemoveOffAction(EBattleActionType.Escape);
#endif
            }
            s.Roof=null;
        }
        static async Task EnterSecond(BattleRole x,State s){
            var r=s.Roof;
            // 先记账再清除旧状态。血线和回合保底欠下的业也在本次换相一起转入。
            int fortune=RoofRules.Inherit(Layers(x,Karma),r.Debt);
            r.Debt=0;
#if DEP_CURRENT
            s.LockAt=-1;s.PendingWound=false;await ReleaseLock(x);
#else
            s.LockAt=-1;s.PendingWound=false;ReleaseLock(x);
#endif
            r.Open=true;r.PhaseRound=r.LastFurioso=r.SecondSlots=0;s.Bits=r.SkillBits=r.Weapons=0;
            foreach(var buff in x.Data.BuffList.ToArray()){
                if(buff==null||r.Own.Contains(buff.Id)||buff.Id==Karma)continue;
                await Clear(x,buff.Id);
            }
            await Clear(x,Karma);await Clear(x,BossMask);await Clear(x,BossHermes);
            for(int j=0;j<4;j++)await Clear(x,Order+j);
            await Set(x,x,Fortune,fortune);
#if DEP_CURRENT
            await x.Data.AddHpBottomLimit(RoofRules.DuelHp,LockKey);
#else
            x.Data.AddHpBottomLimit(RoofRules.DuelHp,LockKey);
#endif
            await Set(x,x,Alert,1);await Set(x,x,BossWound,1);
            await GainHeart(x);
            if(Alive(s.Mistaken)){
                await Clear(s.Mistaken,Blood);
                await Set(x,s.Mistaken,Linked,1);
            }
            for(int j=0;j<4;j++){
#if DEP_CURRENT
                await x.Data.RemoveTrait(886340+j,false);
#else
                await x.Data.RemoveTrait(886340+j);
#endif
                await TraitHelper.AddTrait(x.Data,(j<2?886348:886352)+j,false,false,false,false);
            }
            UpdateVersion(x,s);
            if(!await PlayCinema(x,false)&&StateFor(x)==s&&!BattleHelper.GameOptionIsBreak)await Aura.Unmask(x);
            if(StateFor(x)==s)RefreshPose(x);
        }
        static async Task RoofStart(BattleRole x,State s){
            var r=s.Roof;
            if(r==null)return;
            r.FatherLoss.Observe(s.Round,Hp(x));
            r.Round++;r.Hits=0;r.HitMark=r.Kill=r.KillMark=false;
            r.Drain.Clear();r.Plans.Clear();r.Picks.Clear();r.PickOrder=0;s.Tagged=Array.Empty<int>();
            foreach(var y in r.Saved.ToArray())if(Alive(y))await Change(y,ERoleExtraAttribute.CurrentHp,MaxHp(y)-Hp(y));
            r.Saved.Clear();
            // 有些外部扣血只改原生变量，未派发 HpChange。回合边界再检查一次。
            if(!r.Open&&(s.PendingWound?s.LockAt!=s.Round:Hp(x)<=MaskFloor(x))){
                await EnterSecond(x,s);
                if(StateFor(x)!=s||BattleHelper.GameOptionIsBreak)return;
            }
            int round=++r.PhaseRound;
            if(r.Debt>0){await Give(x,x,r.Open?Fortune:Karma,r.Debt);r.Debt=0;}
            r.Addicted=r.Open&&RoofRules.Addicted(round);
            await Set(x,x,Addiction,r.Addicted?1:0);
            int missing=9-Layers(x,Hermes);
            if(missing>0&&RoofRules.Fill(r.Open,round,r.LastFurioso)){
                await Set(x,x,Hermes,9);await Give(x,x,r.Open?Fortune:Karma,missing*5);
            }
            s.Ready=r.Special=Layers(x,Hermes)>=9;
            UpdateVersion(x,s);
            Sound.Say(x,s.Speech.Stage(s.Stage,false));AnnounceReady(x,s);
            if(s.Stage>0)await Sanity(x,r.Open?Math.Max(s.Stage,15-San(x)):s.Stage);
            int bless=Layers(x,Blessing);
            await Give(x,x,B.AttackLevelId,s.Stage+bless/3);await Give(x,x,B.DefenceLevelId,s.Stage);
            if(Layers(x,Heart)>0){
                var (atk,strong)=Rules.HeartLayers(Hp(x),MaxHp(x),boss:true);
                await Give(x,x,B.AttackUpId,atk);await Give(x,x,Strong,strong);
            }
            await Give(x,x,B.DefenceLevelDownId,5);
            if(r.Open){
                int k=Layers(x,Fortune);
                await Give(x,x,B.ProtectionId,RoofRules.Guard(bless,k));
                await Give(x,x,B.DefenceLevelDownId,k/10);
                await Give(x,x,B.VulnerableId,k/20);
                await Give(x,x,B.ClashPowerDownId,k/40);
                await Give(x,x,B.AttackLevelDownId,5);
                for(int j=Layers(x,Wound);j>0;j--)await Give(x,x,Rng.Range(0,2)==0?B.BleedId:B.BurnId,1);
            }else{
                r.Issued=s.Stage;
                await Set(x,x,Order+r.Issued,1);
            }
            var lead=s.Mistaken;
            if(Alive(lead)){
#if DEP_CURRENT
                await lead.AddOffAction(EBattleActionType.Escape);
#else
                lead.AddOffAction(EBattleActionType.Escape);
#endif
                if(r.Open){
                    r.LinkBonus=Math.Min(5,Layers(x,Wound));
                    await Give(x,lead,B.AttackLevelId,r.LinkBonus);await Give(x,lead,B.DefenceLevelId,r.LinkBonus);
                }
                await Set(x,lead,Blade,RoofRules.IssueBlade(r.Round,HasCompany(lead))?1:0);
                Aura.Track(lead);
            }
            await Retarget(x,s);
            PrepareRoofSlots(s);
            Aura.Text(x,false);
        }
        static async Task RoofEnd(BattleRole x,State s){
            var r=s.Roof;if(r==null)return;
            s.End=s.Round;
            if(s.Mistaken!=null)await Clear(s.Mistaken,Blade);
            await Clear(x,DamageDown);
            await Clear(x,Addiction);
            if(!Alive(x))return;
            s.Done=RoofRules.Completed(r.Open,r.Issued,r.HitMark,r.Hits,s.Used,r.Kill,r.KillMark);
            var (san,bless,karma,power)=RoofRules.Settle(r.Open,r.Issued,s.Done,s.Used,Layers(x,Blessing));
            if(s.Done){await Sanity(x,san);Aura.Text(x,true);}
            if(Alive(s.Target)&&power>0)Queue(x,s.Target,B.ClashPowerUpId,power);
            await Give(x,x,r.Open?Fortune:Karma,karma);
            if(s.Used){
                Queue(x,x,Vulnerable,r.Open?2:1);Queue(x,x,B.PowerDownId,r.Open?3:2);
            }
            if(!r.Open){
                await Clear(x,Order+r.Issued);
                var unlock=RoofRules.Unlock(r.Round,s.Stage,bless,Hp(x),MaxHp(x));
                bless=unlock.blessing;r.Debt=unlock.debt;
                s.Stage=unlock.stage;
                for(int j=0;j<3;j++)await Set(x,x,Unlock+j,s.Stage==j+1?1:0);
                if(s.Stage==3)Sound.Say(x,s.Speech.Stage(3,true));
            }
            await Set(x,x,Blessing,bless);
            if(s.Target!=null)await Clear(s.Target,Mark);
        }
        static BattleRole Replacement(BattleRole x,State s,bool first){
            var all=Opposite(x).ToArray();
            // 此处刻意保留蜘蛛等可选中的召唤物。生存保护用的 HasCompany 不能拿来筛选指令。
            var pool=all.Where(y=>RoofRules.OrderCandidate(y==s.Mistaken,first,s.Roof.Open,Hp(y))).ToArray();
            if(pool.Length==0)return all.Contains(s.Mistaken)?s.Mistaken:null;
            if(!first){int low=pool.Min(Hp);pool=pool.Where(y=>Hp(y)==low).ToArray();}
            return pool[Rng.Range(0,pool.Length)];
        }
        static void CountKill(State s,BattleRole victim){
            if(s?.Roof==null)return;
            s.Roof.Kill=true;
            if(victim==s.Target)s.Roof.KillMark=true;
        }
        static async Task BossDraw(BattleRole x,State s,int w,int skill){
            var r=s.Roof;
            if(r==null||r.Special||s.NoStack==s.Round)return;
            // 到上限后不登记新种类，第三回合仍可用缺少的武器/技能补足最后一层。
            if(Layers(x,Hermes)>=RoofRules.HermesCap(r.Round))return;
            bool fresh=Rules.TryDraw(ref r.Weapons,w);
            if(r.Open?!RoofRules.NewSkill(ref r.SkillBits,skill):!fresh)return;
            int before=Layers(x,Hermes);
            await Give(x,x,Hermes,1);
            Sound.Say(x,Announcements.Draw(before,Layers(x,Hermes)));
        }
    }
}
