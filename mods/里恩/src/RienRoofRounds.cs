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
            BossMask=886316,BossWound=886317,BossAddiction=886318,BossHermes=886319,BossOrder=886350,Daughter=RoofRules.Daughter;
        internal sealed class RoofBattle {
            public int Issued,Round,PhaseRound,LastFurioso,SecondSlots,SkillBits,Weapons,Hits,Debt,Stock=12,LinkBonus,StartClash=-1;
            public bool Open,Special,Addicted,HitMark,Kill,KillMark;
            public BattleRole Extra,SecondExtra;
            public readonly HashSet<BattleRole> Shared=new(),Saved=new(),Enlarged=new();
            public readonly HashSet<int> Own=new();
            public readonly List<BattleActiveBehaviorData> Plans=new();
            public readonly Dictionary<BattleActiveBehaviorData,int> Drain=new();
            public bool EscapeWasOff;
        }
        static int Effective(BattleRole x,int id)=>!IsRoofBoss(x)?id:id switch{
            Concealed=>BossMask,Wound=>BossWound,Hermes=>BossHermes,Addiction=>BossAddiction,
            >=Order and <=Order+3=>BossOrder+id-Order,_=>id};
        // 跟队调查员使用 BattleNpcRole 与 NpcRoleData，须按 IsHeroNpc 判定。
        static bool Investigator(BattleRole x)=>x?.Data!=null&&x.IsAlly&&!x.IsSummonRole&&
            x.Data is not PartnerRoleData&&x.Data.RoleType!=ERoleType.Partner&&x is not BattleNpcRole{IsPartner:true}&&
            (x.IsHero||x is BattleNpcRole{IsHeroNpc:true}||x.Data.RoleType==ERoleType.Investigator||x.Data is HeroRoleData);
        static BattleRole RoofActor(){
            var f=BattleHelper.FightContent;
            return f==null||BattleHelper.Record?.ModuleKey!=RoofModule?null:f.CurWaveEnemies?.FirstOrDefault(IsRoofBoss);
        }
        static bool HasCompany(BattleRole x)=>BattleHelper.FightContent?.Allies.Any(y=>
            y!=null&&RoofRules.Companion(x==y,y.IsSummonRole,Alive(y)&&Hp(y)>0))==true;
        const string CrownHpKey="rien.roof.malkuth.hp";
        static void ReleaseCrown(RoofBattle r,BattleRole y){
            if(r.Enlarged.Remove(y))y?.Data?.Hp?.RemoveMax(CrownHpKey);
        }
        static async Task SetCrown(BattleRole x,RoofBattle r,BattleRole y){
            if(r.Stock<=0)ReleaseCrown(r,y);
            if(!Alive(y))return;
            await Set(x,y,Crown,r.Stock);
            if(r.Stock>0)Aura.Track(y);
            if(r.Stock<=0||!r.Enlarged.Add(y))return;
            int before=Hp(y);
            await y.Data.ChangeMaxValue(true,"15",CrownHpKey,extraAttr:ERoleExtraAttribute.CurrentHp);
            int gain=Math.Min(before+15,MaxHp(y))-Hp(y);
            if(gain>0)await Change(y,ERoleExtraAttribute.CurrentHp,gain);
        }
        static async Task OpenRules(BattleRole x,State s){
            var r=s.Roof=new RoofBattle();
            // 装备事件只加上限，战斗初始的 433 点还需补齐双蛇杖的 5 点。
            if(MaxHp(x)==433)await x.Data.ChangeMaxValue(true,"5","rien.roof.staff",extraAttr:ERoleExtraAttribute.CurrentHp);
            if(MaxHp(x)==438&&Hp(x)==433)await Change(x,ERoleExtraAttribute.CurrentHp,5);
            ReleaseLock(x);x.Data.AddHpBottomLimit(Math.Min(Hp(x),MaskFloor(x)),LockKey);
            foreach(var skill in x.Data.RoleSkills)
                if(skill.SkillValue._isExitMinMax)skill.SkillValue.SetMin(skill.SkillValue._baseValue);
            r.Own.Add(BossMask);
            if(s.Mistaken!=null){
                r.EscapeWasOff=s.Mistaken.OffActionTypes.Contains(EBattleActionType.Escape);
                await Set(x,s.Mistaken,Blood,1);
                s.Mistaken.AddOffAction(EBattleActionType.Escape);
            }
            bool solo=s.Mistaken!=null&&!HasCompany(s.Mistaken);
            foreach(var y in BattleHelper.FightContent.Allies.Where(y=>RoofRules.Share(Investigator(y),y==s.Mistaken,solo)).ToArray()){
                r.Shared.Add(y);
                await SetCrown(x,r,y);
            }
        }
        static async Task ClearRoof(State s){
            if(s?.Roof==null)return;
            foreach(var y in s.Roof.Shared){ReleaseCrown(s.Roof,y);await Clear(y,Crown);}
            if(s.Mistaken!=null){
                foreach(int key in new[]{Blood,Linked,Blade,Seat})await Clear(s.Mistaken,key);
                if(!s.Roof.EscapeWasOff)s.Mistaken.RemoveOffAction(EBattleActionType.Escape);
            }
            s.Roof=null;
        }
        static async Task EnterSecond(BattleRole x,State s){
            var r=s.Roof;
            // 先记账再清除旧状态。血线和回合保底欠下的业也在本次换相一起转入。
            int fortune=RoofRules.Inherit(Layers(x,Karma),r.Debt);
            r.Debt=0;
            s.LockAt=-1;s.PendingWound=false;ReleaseLock(x);
            r.Open=true;r.PhaseRound=r.LastFurioso=r.SecondSlots=0;s.Bits=r.SkillBits=r.Weapons=0;
            foreach(var buff in x.Data.BuffList.ToArray()){
                if(buff==null||r.Own.Contains(buff.Id)||buff.Id==Karma)continue;
                await Clear(x,buff.Id);
            }
            await Clear(x,Karma);await Clear(x,BossMask);await Clear(x,BossHermes);
            for(int j=0;j<4;j++)await Clear(x,Order+j);
            await Set(x,x,Fortune,fortune);
            await Set(x,x,Alert,1);await Set(x,x,BossWound,1);
            await GainHeart(x);
            if(Alive(s.Mistaken)){
                await Clear(s.Mistaken,Blood);
                await Set(x,s.Mistaken,Linked,1);
            }
            for(int j=0;j<4;j++){
                await x.Data.RemoveTrait(886340+j);
                await TraitHelper.AddTrait(x.Data,(j<2?886348:886352)+j,false,false,false,false);
            }
            UpdateVersion(x,s);
            if(!await PlayCinema(x,false)&&StateFor(x)==s&&!BattleHelper.GameOptionIsBreak)await Aura.Unmask(x);
            if(StateFor(x)==s)RefreshPose(x);
        }
        static async Task RoofStart(BattleRole x,State s){
            var r=s.Roof;
            if(r==null)return;
            r.Round++;r.Hits=0;r.HitMark=r.Kill=r.KillMark=false;
            r.Drain.Clear();r.Plans.Clear();s.Tagged=Array.Empty<int>();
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
                var (atk,strong)=Rules.HeartLayers(Hp(x),MaxHp(x));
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
                lead.AddOffAction(EBattleActionType.Escape);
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
