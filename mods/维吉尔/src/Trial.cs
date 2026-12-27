using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BusCombat;
using Game;
using Game.SkillData;
using GamePlayEvent;
using GamePlayEvent.NPC;
using HarmonyLib;
using MOD;
using UnityEngine;
using R=Vergil945.Rules;

namespace Vergil945
{
    // 独立演练只写自己的房间状态，不调用正式结局、解锁或发奖。
    internal static partial class Battle
    {
        internal const int Dummy=887480,Fist=887481;
        const string TrialModule="VG945TRIAL",Lobby="VG945LOBBY",Arena="VG945ARENA";
        static bool busy,trialShell;
        internal static bool Trial(BattleFightContent f)=>f!=null&&!CoreHelper.IsInNetworkWorld&&
            CoreHelper.Record?.ModuleInfo?.ModuleKey==TrialModule&&f.BattleRecord?.ConfigData?.SceneKey==Arena;
        internal static bool Coins(BattleFightContent f)=>Trial(f)||f!=null&&!CoreHelper.IsInNetworkWorld&&
            CoreHelper.Record?.ModuleInfo?.ModuleKey==R.StoryKey&&f.BattleRecord?.ConfigData?.SceneKey==EmperorScene;
        static bool InRoom()=>!CoreHelper.IsInNetworkWorld&&CoreHelper.Record?.ModuleInfo?.ModuleKey==TrialModule&&
            !CurrentGame.IsInBattle&&CoreHelper.MapHero?.Room?.RoomEntity?.Config?.RoomKey==Lobby;

        [HarmonyPatch(typeof(AvgPresenter),nameof(AvgPresenter.GetTargetTypeOperationViewData))]
        static class Entry
        {
            static void Postfix(MOD_Entity_Hero __0,EOperationType __1,OperationViewData __result){
                if(__1==EOperationType.Node&&__result?.Options!=null&&__0?.Room?.RoomEntity?.Config?.RoomKey==ReceptionRoom)
                    AddReception(__result);
                if(__1!=EOperationType.Node||__result?.Options==null||CoreHelper.Record?.ModuleInfo?.ModuleKey!=TrialModule||
                   __0?.Room?.RoomEntity?.Config?.RoomKey!=Lobby||!InRoom())return;
                __result.Options.Add(new OperationViewData.OptionViewData{
                    OptionNameKey=new TextParamPlotViewData{KeyData=new LocalizationKeyData{InputText="开始拼点试战"}},
                    Callback=()=>Enter(false)
                });
                __result.Options.Add(new OperationViewData.OptionViewData{
                    OptionNameKey=new TextParamPlotViewData{KeyData=new LocalizationKeyData{InputText="拼点试战 · 防御害虫"}},
                    Callback=()=>Enter(true)
                });
            }
            static async Task Enter(bool shell){
                if(busy||!InRoom())return;
                busy=true;trialShell=shell;
                try{
                    await new EnterFightOption{CustomBattleCotent=true,MonsterCfgIds=new List<int>{Dummy},
                        BattleTriggerKeys=new List<BattleTriggerKeyData>(),CanEscape=true,
                        BattleSceneKey=Arena}.EnterAndCaptureCompletion(CoreHelper.MapHero);
                }finally{
                    busy=false;trialShell=false;
                    if(InRoom()&&!CoreHelper.GameOptionIsBreak)
                        await MonoSingleton<AvgPresenter>.Instance.FreshRoomOptionDatas(CoreHelper.MapHero);
                }
            }
        }

        static async Task JoinGuide(Task prior,BattleFightContent fight,BattleRole enemy){
            await prior;
            if(!Live(fight)||!Coins(fight)||!Alive(enemy)||fight.Allies.Any(Assist))return;
            var rear=fight.Allies.Where(Alive).OrderBy(x=>x.PositionInBattle).FirstOrDefault();
            if(rear==null)return;
            await fight.AddSummonRole(rear,R.Guide,isFront:false,isPartner:false,callBack:role=>Film.Bind(role));
            if(!Live(fight))return;
            var guide=fight.Allies.FirstOrDefault(Assist);
            if(guide==null){Debug.LogWarning("[VG945] 未能加入助战向导");return;}
            await Start(fight,guide,For(guide));
        }

        static bool Spar(BattleRole x)=>x?.Data?.ConfigId==Dummy&&!x.IsAlly&&Trial(x.CurFightContent);
        static int ExtraSlots(BattleRole x){
            if(Assist(x))return Coins(x.CurFightContent)?2:1;
            if(!Spar(x)&&!IsEmperor(x))return 0;
            // 只读取友方已分配的槽，不从敌方槽数反算，避免提供器递归。
            return 2+x.CurFightContent.Allies.Where(y=>Alive(y)&&!Assist(y)).Sum(y=>Math.Max(1,Count?.Invoke(y)??1));
        }
        static void AimDummy(BattleActiveBehaviorData a){
            var enemy=a.Self;
            var allies=enemy.CurFightContent.Allies.Where(y=>Alive(y)&&y.CheckCanBeSelectedAsTarget(enemy)).ToArray();
            var other=allies.Where(y=>!Assist(y)).SelectMany(y=>Enumerable.Repeat(y,Math.Max(1,Count?.Invoke(y)??1))).ToArray();
            int slot=Index?.Invoke(enemy)??0;
            var victim=slot<other.Length?other[slot]:allies.FirstOrDefault(Assist)??allies.FirstOrDefault();
            a.TargetSelectType=ETargetSelect.Enemy_Single;
            a.TargetsKey.Clear();
            if(victim==null)return;
            a.TargetsKey.Add(victim.Key);
            BindArea(a,victim,allies,1);
        }
        static async Task PlanDummy(BattleRole x){
            var a=x.CurrentBehaviourData;
            if(a==null||!Alive(x))return;
            var skill=new BattleSkillData{Id=Fist,RoleKey=x.Key};
            skill.Reload(x.Key);
            await Equip(a,skill.SourceKey,skill);
            a.ActionType=EBattleActionType.Attack;
            await skill.UpdateValidTargetSelectData(x);
            if(Live(x.CurFightContent))AimDummy(a);
        }
        internal static ClashMove Describe(BattleActiveBehaviorData a,BattleRole t){
            if(!Coins(a.Self.CurFightContent))return null;
            var raw=DescribeRaw(a,t);
            return raw==null?null:WithPower(a.Self,raw);
        }
        static ClashMove DescribeRaw(BattleActiveBehaviorData a,BattleRole t){
            if(Mine(a.Self)&&R.Attack(a.BattleSkillData.Id))return Strike.Clash(a,t);
            if(IsEmperor(a.Self)){
                if(EncounterPairing.SoloGuard(a,t))return null;
                return EmperorStrike.Describe(a,t);
            }
            if(!Spar(a.Self)||a.BattleSkillData.Id!=Fist)return ClashDamage.Melee(a,t);
            var template=a.BattleSkillData.Config.CustomDamage;
            bool pulled=false;
            return new ClashMove(new ClashPower("皇帝的拳",12,11,2,50),
                outcome=>ClashDamage.Apply(a,t,outcome,template,pulled?.6:1)){
                OnResult=async outcome=>{
                    pulled=!outcome.Defeated&&IsInvestigator(t);
                    if(pulled)await a.Self.Data.ChangeAttr(true,
                        new ChangeAttrData(ERoleExtraAttribute.CurrentSan,"-5"),playAnim:false);
                }
            };
        }
    }
}
