using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using BusCombat;
using Game;
using Game.SkillData;
using HarmonyLib;
using MOD;
using UnityEngine;
using UnityEngine.UI;
using R=Vergil945.Rules;

namespace Vergil945
{
    internal static partial class Battle
    {
        static Func<BattleRole,int,RectTransform> SlotAnchor;
        static Selection menu;
        internal static void ClearSelection(){
            menu?.Dispose();
            menu=null;
        }
        // 撤销时恢复确认过的名单，抢线者换槽或重画箭头时不再抽签。
        static void BindArea(BattleActiveBehaviorData action,BattleRole primary,BattleRole[] pool,int capacity,
            BattleActiveBehaviorData opposite=null,bool locked=false){
            var lists=new Dictionary<BattleRole,BattleRole[]>{{primary,action.Targets.ToArray()}};
            void Redirect(BattleRole next){
                if(!lists.TryGetValue(next,out var order)){
                    var legal=pool.Where(x=>Alive(x)&&x.CheckCanBeSelectedAsTarget(action.Self));
                    lists[next]=order=SelectArea(legal,next,capacity,x=>x.Data.Speed,n=>CoreHelper.RandomRange(0,n)).ToArray();
                }
                action.TargetsKey.Clear();
                foreach(var x in order)if(Alive(x))action.TargetsKey.Add(x.Key);
            }
            BattleClash.SetPrimary(action,primary,opposite,locked,locked?null:Redirect);
        }
        [HarmonyPatch(typeof(UIBattlePanel),nameof(UIBattlePanel.RemoveLastSelectTarget))]
        static class UndoArea {
            static void Postfix(ref Task __result){
                if(BattleClash.Enabled(CurrentGame.FightContent))__result=Undo(__result,CurrentGame.FightContent);
            }
            static async Task Undo(Task prior,BattleFightContent fight){
                await prior;
                if(!Live(fight))return;
                BattleClash.RefreshClaims(fight);
                Reassign(fight);
            }
        }

        // 对主目标只调用一次原生选人，副目标在确认时补齐。每次选择只保留一份名单。
        sealed class Selection:IDisposable
        {
            internal BattleActiveBehaviorData Action,Opponent;
            internal BattleSkillData Skill;
            internal BattleFightContent Fight;
            internal BattleRole[] Pool;
            internal int Capacity,Round;
            internal bool CanPickSlot;
            readonly List<Action> release=new();
            internal void Listen(){
                if(!CanPickSlot||SlotAnchor==null||Slot==null||Count==null)return;
                foreach(var target in Pool){
                    for(int i=0;i<Count(target);i++){
                        var plan=Slot(target,i);
                        if(plan==null||plan.Self!=target||plan.ActionFinish||plan.BattleSkillData==null||
                           plan.ActionType!=EBattleActionType.Attack||!BattleClash.CanChallenge(Action,plan))continue;
                        var button=SlotAnchor(target,i)?.Find("Button_SkillIcon")?.GetComponent<Button>();
                        if(button==null)continue;
                        void Choose(){
                            if(!Valid()||!BattleClash.CanChallenge(Action,plan)||plan.ActionFinish||!PrefabSingleton<UIBattlePanel>.HasInstance)return;
                            var panel=PrefabSingleton<UIBattlePanel>.Instance;
                            var hud=target.Model?.Hud;
                            if(panel==null||!panel.IsOpen||panel.ShowType!=UIBattlePanel.EShowType.TargetSelect||
                               hud==null||!hud.CanSelectTarget||hud.Button_TargetSelect==null||
                               !hud.Button_TargetSelect.gameObject.activeInHierarchy)return;
                            Opponent=plan;
                            panel.AddTarget(target);
                        }
                        button.onClick.AddListener(Choose);
                        release.Add(()=>{if(button!=null)button.onClick.RemoveListener(Choose);});
                    }
                }
            }
            bool Valid()=>menu==this&&Live(Fight)&&Fight.Round==Round&&Alive(Action.Self)&&
                Action.BattleSkillData==Skill&&!Action.ActionFinish;
            internal bool Active()=>Valid()&&PrefabSingleton<UIBattlePanel>.Instance.ShowType==UIBattlePanel.EShowType.TargetSelect;
            internal async Task Complete(Task task){
                try{
                    await task;
                    if(!Valid())return;
                    var target=Action.Targets.FirstOrDefault(t=>Alive(t)&&Pool.Contains(t));
                    if(target==null)return;
                    if(Capacity>1){
                        var other=Pool.Where(x=>Alive(x)&&x!=target&&x.CheckCanBeSelectedAsTarget(Action.Self)).ToList();
                        var ordered=SelectArea(other,target,Capacity,x=>x.Data.Speed,n=>CoreHelper.RandomRange(0,n));
                        Action.TargetsKey.Clear();
                        foreach(var x in ordered)Action.TargetsKey.Add(x.Key);
                        Action.TargetSelectType=ETargetSelect.Enemy_All;
                    }
                    if(Capacity>1)BindArea(Action,target,Pool,Capacity,Opponent);
                    else if(Opponent?.Self==target)BattleClash.SetPrimary(Action,target,Opponent);
                    Reassign(Fight);
                }finally{
                    Dispose();
                    if(menu==this)menu=null;
                }
            }
            public void Dispose(){
                foreach(var remove in release)remove();
                release.Clear();
            }
        }
        internal static List<T> SelectArea<T>(IEnumerable<T> pool,T primary,int capacity,Func<T,int> speed,Func<int,int> roll){
            var chosen=new List<T>{primary};
            var rest=pool.Distinct().Where(x=>!EqualityComparer<T>.Default.Equals(x,primary)).OrderBy(speed).ToList();
            while(chosen.Count<capacity&&rest.Count>0){
                int tie=1;
                while(tie<rest.Count&&speed(rest[tie])==speed(rest[0]))tie++;
                int i=tie==1?0:roll(tie);
                chosen.Add(rest[i]);
                rest.RemoveAt(i);
            }
            return chosen;
        }
        [HarmonyPatch(typeof(UIBattlePanel),nameof(UIBattlePanel.ShowTargetSelectMenu))]
        static class AreaMenu {
            static void Prefix(ref ETargetSelect __3,List<BattleRole> __4,BattleSkillData __7,bool ____selectItem,
                out Selection __state){
                __state=null;
                ClearSelection();
                if(____selectItem||__7==null||CoreHelper.IsInNetworkWorld||
                   __3 is not (ETargetSelect.Enemy_All or ETargetSelect.Enemy_Single))return;
                var f=CurrentGame.FightContent;
                var actor=CoreHelper.BattleHeroInfo;
                if(!Live(f)||!Alive(actor)||!actor.IsAlly||f.IsSpecialBattleActive)return;
                var a=f.GetLocalActionSelectionBehaviourData(actor)??actor.CurrentBehaviourData;
                if(a?.BattleSkillData!=__7||a.MagicData!=null||a.IsThrowItemSkill)return;
                int cap=Mine(actor)&&R.Attack(__7.Id)?R.Capacity(__7.Id):1;
                bool pick=BattleClash.Enabled(f)&&(__3==ETargetSelect.Enemy_Single||cap>1);
                if(cap<=1&&!pick)return;
                IEnumerable<BattleRole> valid=__4??(IEnumerable<BattleRole>)f.CurWaveEnemies;
                var pool=valid.Where(t=>Alive(t)&&!t.IsAlly).Distinct().ToArray();
                if(pool.Length==0)return;
                if(cap>1)__3=ETargetSelect.Enemy_Single;
                BattleClash.SetPrimary(a,null);
                Reassign(f);
                menu=__state=new Selection{Action=a,Skill=__7,Fight=f,Round=f.Round,Capacity=cap,Pool=pool,CanPickSlot=pick};
            }
            static void Postfix(Selection __state,bool __runOriginal,ref Task __result){
                if(__state==null||menu!=__state)return;
                if(!__runOriginal||__result==null){ClearSelection();return;}
                __state.Listen();
                __result=__state.Complete(__result);
            }
        }
    }
}
