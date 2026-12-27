using System;
using System.Collections.Generic;
using System.Linq;
using BusCombat;
using Game;
using K=Vergil945.EmperorRules;
using R=Vergil945.Rules;

namespace Vergil945
{
    // 每个皇帝实例独立保留当轮已经装好技能的槽。双方 AI 的选招顺序不固定。
    internal sealed class EncounterPairing
    {
        readonly SortedDictionary<int,BattleActiveBehaviorData> guide=new(),enemy=new();
        int round=-1;
        bool frozen;

        internal static bool SoloGuard(BattleActiveBehaviorData a,BattleRole target)=>
            a.BattleSkillData?.Id==K.Guard&&Battle.Assist(target);

        internal void Add(BattleActiveBehaviorData a,int index){
            var f=a.Self.CurFightContent;
            if(round!=f.Round){
                guide.Clear();enemy.Clear();
                round=f.Round;
                frozen=false;
            }
            if(frozen)return;
            (a.Self.IsAlly?guide:enemy)[index]=a;
            Refresh(f);
        }

        internal void Refresh(BattleFightContent f,bool executing=false){
            if(frozen||round!=f.Round)return;
            if(executing)frozen=true;
            if(guide.Count==0||enemy.Count==0)return;
            BattleClash.RefreshClaims(f);
            bool Ready(BattleActiveBehaviorData a)=>!a.ActionFinish&&BattleClash.MainTarget(a)!=null;
            var ours=guide.Values.Where(Ready).ToArray();
            var theirs=enemy.Values.Where(Ready).ToArray();
            if(ours.Length==0||theirs.Length==0)return;
            var pairs=EncounterOrder.Match(ours.Select(a=>a.BattleSkillData.Id).ToArray(),
                theirs.Select(a=>a.BattleSkillData.Id).ToArray(),
                j=>BattleClash.MainTarget(theirs[j])!=ours[0].Self||BattleClash.TargetSlot(theirs[j])!=null);
            for(int i=0;i<ours.Length;i++){
                var opponent=pairs[i]<0?null:theirs[pairs[i]];
                // 只固定助战一侧，不参与玩家的速度竞抢。皇帝侧仅决胜技上锁。
                Direct(ours[i],opponent);
                if(opponent?.BattleSkillData.Id==K.Heart&&ours[i].BattleSkillData.Id==R.Funeral)
                    Direct(opponent,ours[i]);
            }
        }

        static void Direct(BattleActiveBehaviorData a,BattleActiveBehaviorData opponent){
            if(BattleClash.TargetSlot(a)==opponent)return;
            var target=BattleClash.MainTarget(a);
            BattleClash.SetPrimary(a,null);
            BattleClash.SetPrimary(a,target,opponent,locked:true);
        }
    }
}
