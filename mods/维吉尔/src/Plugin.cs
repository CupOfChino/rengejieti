using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BattleSkillEvent;
using BusCombat;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using UnityEngine;
using B=BusCombat.BattleStatus;
using R=Vergil945.Rules;
using Game.Role.AI;
using BepInEx;
using System.IO;
using Newtonsoft.Json;

namespace Vergil945
{
    [BepInPlugin(Id,"维吉尔 · 生死局","0.1.0")]
    public sealed class Plugin : BaseUnityPlugin
    {
        internal const string Id="ttrpg.vergil945";
        internal static string Resources;
        internal static string AssemblyPath;
        readonly Investigator investigator=new Investigator();
        IDisposable registration;
        void Awake()
        {
            AssemblyPath=Info.Location;
            Resources=Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(AssemblyPath)),"resource");
            registration=BusApi.Register(Id,CreateProfile());
            new Harmony(Id).PatchAll(typeof(Plugin).Assembly);
            Battle.Slots();
            investigator.Start(Resources);
            if(Singleton<LocalizationHandler>.HasInstance)Text.Load(Singleton<LocalizationHandler>.Instance);
        }
        internal static BusProfile CreateProfile(){
            var profile=new BusProfile { DamageBonus=Strike.Bonus, ClashBattle=Battle.Coins, ClashAttack=Battle.Describe,
                StatusImpact=Battle.StatusImpact,BeforeReduction=Battle.GuardReduction };
            SkillStyles.Register(profile);
            profile.Traits[R.Gaze]=1;
            profile.Traits[887412]=3;
            // 关联状态由各自特质表的 BuffsLink 提供，沿用框架双栏阅读页。
            foreach(int trait in new[]{887413,887414,887415,887417,887418,887422,
                887461,887462,887463,887464,887465,887466})
                profile.TraitPages.Add(trait,new TraitPage());
            profile.LockPartnerMythicalItem(R.Partner,R.Sword);
            profile.MeterActors.Add(R.Guide);
            profile.MeterActors.Add(R.Partner);
            // 两个独立牌池。没有给伙伴 ID 注册固定牌组，否则实例匹配不会执行。
            foreach(bool ego in new[]{false,true}) {
                var deck=new Deck(3);
                int key=ego?R.EgoDeck:R.NormalDeck;
                for(int id=R.First;id<=R.Funeral;id++)if(R.Ego(id)==ego)deck.Add(id,R.Copies(id));
                profile.Hands.Add(key,deck);
                profile.BindHand(key,x=>Battle.Playable(x)&&Battle.Bloomed(x)==ego);
            }
            return profile;
        }
        void LateUpdate(){Film.Tick();Battle.Field.Tick();Battle.ForecastView.Tick();}
        void OnDestroy(){ReceptionFilm.Clear();investigator.Dispose();Battle.ClearSelection();Battle.Unregister?.Invoke(Id);registration?.Dispose();Battle.ForecastView.Clear();Battle.Field.Clear();Film.Clear();}
        [HarmonyPatch(typeof(LocalizationHandler),nameof(LocalizationHandler.FreshLanguageType))]
        static class Text {
            static void Prefix(LocalizationHandler __instance)=>Load(__instance);
            internal static void Load(LocalizationHandler handler){
                var data=handler?.Data;
                if(data?.LocalizationMaps==null||data.LocalizationMaps.ContainsKey("vg945.BattleSkill.887401.Name"))return;
                var lines=JsonConvert.DeserializeObject<Dictionary<string,string[]>>(
                    File.ReadAllText(Path.Combine(Resources,"skills","words.json")));
                data.MergerSheet("Vergil945",EModFolderMode.Other,lines.Select(x=>new LocalizationSheet{
                    Key=x.Key,Chinese=x.Value[0],English=x.Value[1]}).ToList());
            }
        }
    }

    internal static partial class Battle
    {
        // 仅在战斗规则里共用伙伴的技能档位，不改写调查员的原始身份和属性。
        internal static int Kind(BattleRole x){
            if(x?.IsAlly!=true||x.Data==null)return 0;
            int id=x.Data.ConfigId;
            return R.Own(id)?id:Investigator.Linked(x.Data)?R.Partner:0;
        }
        internal static bool Mine(BattleRole x)=>Kind(x)!=0;
        internal static bool Playable(BattleRole x)=>Kind(x)==R.Partner;
        internal static bool Assist(BattleRole x)=>Kind(x)==R.Guide;
        internal static bool Alive(BattleRole x)=>x?.Data!=null&&!x.IsDeath&&!x.IsEscape&&!x.IsRemoved;
        internal static bool Live(BattleFightContent fight)=>fight!=null&&CurrentGame.IsInBattle&&
            ReferenceEquals(fight,CurrentGame.FightContent)&&!fight.IsRestartBattleBreak&&!fight.IsGiveUpBattleBreak&&!fight.IsFightOver;
        internal static bool Bloomed(BattleRole x)=>Mine(x)&&For(x)?.Ego==true;
        static bool Blocked(BattleRole x,int id){
            if(!R.Attack(id)&&id!=R.Transform)return false;
            if(!Mine(x)||!R.Can(Kind(x),Bloomed(x),id))return true;
            if(id!=R.Transform)return false;
            if(For(x)?.Changing==true)return true;
            if(Count!=null&&Slot!=null)
                for(int i=0;i<Count(x);i++){
                    var a=Slot(x,i);
                    if(a!=null&&a!=x.CurrentBehaviourData&&!a.ActionFinish&&a.BattleSkillData?.Id==id)return true;
                }
            return false;
        }
        [HarmonyPatch(typeof(UIBattlePanel),"_SetSkillSelectButtonElement")]
        static class Menu {
            [HarmonyPriority(Priority.Last)]
            static void Prefix(List<SkillInfoElementData> __0){
                var actor=CoreHelper.BattleHeroInfo;
                __0?.RemoveAll(row=>{
                    int id=row?.Skill?.Id??0;
                    if(id==R.Transform)return !Playable(actor);
                    if(!R.Attack(id))return false;
                    if(Blocked(actor,id))return true;
                    var hand=Playable(actor)?AttackHand.Get(actor):null;
                    return hand!=null&&!Enumerable.Range(0,hand.Count).Any(i=>hand.SkillId(i)==id);
                });
            }
        }
        [HarmonyPatch(typeof(BattleSkillSelectElement),nameof(BattleSkillSelectElement.SetMasked))]
        static class Mask {
            static void Prefix(BattleSkillSelectElement __instance,ref bool __0){
                if(!__0&&__instance.SkillData?.Id==R.Transform)__0=Blocked(CoreHelper.BattleHeroInfo,R.Transform);
            }
        }
        [HarmonyPatch(typeof(BattleSkillSelectElement),nameof(BattleSkillSelectElement.SetSkillElement))]
        static class BindButton {
            static void Postfix(BattleSkillSelectElement __instance,SkillInfoElementData __1,ref Task<bool> __result){
                if(__1?.Skill?.Id==R.Transform)__result=Bind(__result,__instance);
            }
            static async Task<bool> Bind(Task<bool> prior,BattleSkillSelectElement button){
                bool ok=await prior;
                if(ok&&button!=null&&button.SkillData?.Id==R.Transform&&Blocked(CoreHelper.BattleHeroInfo,R.Transform))
                    button.SetMasked(true);
                return ok;
            }
        }
        [HarmonyPatch(typeof(UIBattlePanel),"_OnClickBattleSkillSelectElement")]
        static class Choose {
            static bool Prefix(BattleSkillSelectElement __0,ref Task __result){
                if(!Blocked(CoreHelper.BattleHeroInfo,__0?.SkillData?.Id??0))return true;
                __0.SetMasked(true);__result=Task.CompletedTask;return false;
            }
        }
        [HarmonyPatch(typeof(UIBattlePanel),"_OnClickUseLastSkillButton")]
        static class Repeat {
            static bool Prefix(){
                var x=CoreHelper.BattleHeroInfo;
                return !Blocked(x,x?.LastSkillRecord?.BattleSkillData?.Id??0);
            }
        }
        // 多槽中，先绽放后轮到的旧牌也必须失效，不能重新按另一套同档技能出手。
        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.DiceCheckProcess))]
        static class StaleAttack {
            static bool Prefix(BattleActiveBehaviorData __instance,ref Task __result){
                int id=__instance.BattleSkillData?.Id??0;
                if(__instance.ActionType==EBattleActionType.Attack)
                    Reassign(__instance.Self?.CurFightContent,executing:true);
                if(id==EmperorRules.Guard&&IsEmperor(__instance.Self)&&!BattleClash.Consumed(__instance)){
                    var target=BattleClash.MainTarget(__instance);
                    if(EncounterPairing.SoloGuard(__instance,target)){
                        __result=Defend(__instance,target);return false;
                    }
                }
                if(!R.Attack(id))return true;
                if(!Blocked(__instance.Self,id)){
                    if(!Assist(__instance.Self))return true;
                    Aim(__instance);
                    if(__instance.TargetsKey.Count!=0)return true;
                }
                __result=Task.CompletedTask;return false;
            }
        }
        static Func<BattleRole,int> Index,Count;
        static Func<BattleRole,int,BattleActiveBehaviorData> Slot;
        internal static Action<string> Unregister;
        internal static void Slots(){
            var api=AccessTools.TypeByName("DuoActionSlot.ExtraActionSlotApi");
            if(api==null)return;
            T Read<T>(string name) where T:Delegate=>(T)AccessTools.Method(api,name)?.CreateDelegate(typeof(T));
            Index=Read<Func<BattleRole,int>>("GetEditingIndex");
            Count=Read<Func<BattleRole,int>>("GetSlotCount");
            Slot=Read<Func<BattleRole,int,BattleActiveBehaviorData>>("GetSlotData");
            SlotAnchor=Read<Func<BattleRole,int,RectTransform>>("GetSlotAnchor");
            Unregister=Read<Action<string>>("UnregisterSlotCountProvider");
            if(Index!=null)Read<Action<string,Func<BattleRole,int>>>("RegisterSlotCountProvider")
                ?.Invoke(Plugin.Id,ExtraSlots);
        }
        static readonly Func<BattleActiveBehaviorData,string,BattleSkillData,Task> Equip=
            AccessTools.MethodDelegate<Func<BattleActiveBehaviorData,string,BattleSkillData,Task>>(
                AccessTools.Method(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.EquipSkill),
                    new[]{typeof(string),typeof(BattleSkillData)}));
        static void Aim(BattleActiveBehaviorData a){
            // 只写维导自己的目标。皇帝指向谁由原生对抗、调查员拉线和皇帝技能决定。
            var boss=CurrentGame.FightContent.CurWaveEnemies.FirstOrDefault(x=>Alive(x)&&!x.IsAlly&&
                R.CanTarget(R.Guide,x.Data.ConfigId)&&x.CheckCanBeSelectedAsTarget(a.Self));
            a.TargetSelectType=ETargetSelect.Enemy_Single;
            a.TargetsKey.Clear();
            if(boss!=null){
                a.TargetsKey.Add(boss.Key);
                if(R.Capacity(a.BattleSkillData?.Id??0)>1&&BattleClash.MainTarget(a)!=boss)
                    BattleClash.SetPrimary(a,boss);
            }
        }
        [HarmonyPatch(typeof(BattleBaseAI),nameof(BattleBaseAI.OnSelectAction))]
        static class GuidePlan {
            static bool Prefix(BattleBaseAI __instance,ref Task __result){
                if(Spar(__instance.Self)){__result=PlanDummy(__instance.Self);return false;}
                if(IsEmperor(__instance.Self)){__result=PlanEmperor(__instance.Self);return false;}
                if(!Assist(__instance.Self))return true;
                __result=Plan(__instance.Self);return false;
            }
            static async Task Plan(BattleRole x){
                var fight=CurrentGame.FightContent;
                var a=x.CurrentBehaviourData;
                int round=Math.Max(1,fight.Round),slot=Math.Max(0,Index?.Invoke(x)??0);
                var boss=EmperorIn(fight);
                bool heart=boss!=null&&EmperorRules.Plan(round,Crown(boss).Mind.WrathRound,0)==EmperorRules.Heart;
                if(R.Automatic(R.Guide,round))await Transform(x);
                int id=boss!=null?R.Plan(round,slot,heart):R.TrialPlan(round,slot);
                if(!Live(fight)||!Alive(x)||a==null||Math.Max(1,fight.Round)!=round||Blocked(x,id))return;
                var skill=new BattleSkillData{Id=id,RoleKey=x.Key};
                skill.Reload(x.Key);
                await Equip(a,skill.SourceKey,skill);
                if(!Live(fight)||!Alive(x)||Math.Max(1,fight.Round)!=round)return;
                a.ActionType=EBattleActionType.Attack;
                await skill.UpdateValidTargetSelectData(x);
                if(!Live(fight)||!Alive(x)||Math.Max(1,fight.Round)!=round)return;
                Aim(a);
                if(boss!=null&&Alive(boss))Crown(boss).Pairing.Add(a,slot);
            }
        }
        [HarmonyPatch(typeof(BattleActiveBehaviorData),nameof(BattleActiveBehaviorData.ConfirmNPCFinalTargets))]
        static class Confirm {
            static bool Prefix(BattleActiveBehaviorData __instance,ref Task __result){
                if(IsEmperor(__instance.Self)&&EmperorRules.Get(__instance.BattleSkillData?.Id??0)!=null&&
                   BattleClash.MainTarget(__instance)!=null){
                    __result=Task.CompletedTask;return false;
                }
                if(Spar(__instance.Self)&&__instance.BattleSkillData?.Id==Fist){
                    // 原生再次确认时可能处于其他编辑槽，保留先前已经锁定的目标。
                    if(!__instance.Targets.Any(Alive))AimDummy(__instance);
                    __result=Task.CompletedTask;return false;
                }
                if(!Assist(__instance.Self)||!R.Attack(__instance.BattleSkillData?.Id??0))return true;
                Aim(__instance);__result=Task.CompletedTask;return false;
            }
        }
    }
}
