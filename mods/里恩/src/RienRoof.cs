using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BusCombat;
using Game;
using Game.Role.AI;
using Game.SkillData;
using GamePlayEvent;
using GamePlayEvent.Drop;
using GamePlayEvent.NPC;
using HarmonyLib;
using MOD;
using UnityEngine;
using Rng=UnityEngine.Random;

namespace RienPartner
{
    internal static partial class Rien
    {
        const string RoofModule="RIENBOSS",RoofLobby="RIENROOF",RoofScene="RIENASHES";
        const int RoofBoss=886301,Seat=886180;
        static bool IsRoofBoss(BattleRole x)=>x?.Data?.ConfigId==RoofBoss&&!x.IsAlly&&BattleHelper.Record?.ModuleKey==RoofModule;
        sealed class Reception { public bool Busy; }
        static readonly ConditionalWeakTable<ModuleRecordData,Reception> Arrivals=new();

        static readonly string[] RoofLayers={
            "rien_roof","rien_roof_fall","rien_roof_fall_next","rien_roof_rise","rien_roof_rise_next",
            "rien_roof_pole","rien_roof_wall","rien_roof_floor"
        };
        static void RoofMotion(bool enable){
            foreach(string key in RoofLayers){
                if(!enable){SceneMotion.Unregister(key);continue;}
                bool rise=key.StartsWith("rien_roof_rise",StringComparison.Ordinal);
                bool fall=key.StartsWith("rien_roof_fall",StringComparison.Ordinal);
                SceneMotion.Register(key,new SceneMotion.Drift{
                    Distance=key=="rien_roof_floor"?-.018f:fall?.16f:.12f,Frequency=.05f,HorizontalOnly=true,
                    VerticalWrap=rise?.03f:fall?-.15f:0,Ash=key=="rien_roof",OverlayOffset=RoofLayers.Length+6});
            }
            for(int i=1;i<=6;i++){
                string key="rien_roof_fog"+i;
                if(!enable){SceneMotion.Unregister(key);continue;}
                SceneMotion.Register(key,new SceneMotion.Drift{
                    Distance=(i%2==0?1:-1)*(.10f+i*.029f),Frequency=i==2||i==3?.05f:.025f,
                    Pulse=i*.237f});
            }
        }
        // 准备房间、药店和剧透确认共用一次预热，重开用新的实例。只让主线程读取纹理。
        static ModuleRecordData openingOwner;
        static BusCinema.EmblemWarmup openingPlates;
        static void PrepareOpening(ModuleRecordData record){
            if(record?.ModuleKey!=RoofModule||openingOwner==record)return;
            DropOpening();
            openingOwner=record;
            openingPlates=new BusCinema.EmblemWarmup(BusCinema.Emblem.Proelium);
        }
        static void DropOpening(){
            openingPlates?.Dispose();
            openingPlates=null;openingOwner=null;
        }
        internal static void WarmOpening(){
            if(openingPlates==null)return;
            if(openingOwner!=BattleHelper.Record){DropOpening();return;}
            if(openingPlates.Ready)return;
            try{
                if(tracks==null){CameraTrack(true);return;}
                if(!openingPlates.Step())return;
                _=LoadEnding();
                Plugin.RoofLog($"命定之战预载完成，共 {openingPlates.Count} 张");
            }catch(Exception ex){
                DropOpening();
                Plugin.Warn("准备房间预载失败，开场时重试 "+ex.Message);
            }
        }
        static BusCinema.EmblemWarmup TakeOpening(){
            PrepareOpening(BattleHelper.Record);
            var plates=openingPlates??new BusCinema.EmblemWarmup(BusCinema.Emblem.Proelium);
            openingPlates=null;openingOwner=null;
            Plugin.RoofLog($"命定之战接管 {plates.Count} 张，补齐后从首帧播放");
            return plates;
        }

        static Task RoomOptions()=>MonoSingleton<AvgPresenter>.Instance.FreshRoomOptionDatas(BattleHelper.MapHero);
        const string SuppliesKey="rien.roof.supplies",VictoryKey="rien.roof.completed",Pharmacy="医院药店";
        const string Spoiler="警告：本场战斗涉及边狱巴士9-50剧透，如果您不希望被剧透且想获得奖励，请选择直接完成剧本。";
        const string Tactics="本场战斗重点是让高速队友主动代替指令目标承受里恩的伤害，阻碍他完成指令，叠加业报。";
        static LocalizationKeyData RoofText(string s)=>new LocalizationKeyData{InputText=s};
        static bool InLobby(ModuleRecordData record)=>record!=null&&record==BattleHelper.Record&&record.ModuleKey==RoofModule&&!BattleHelper.IsInBattle;
        [HarmonyPatch(typeof(MOD_Entity_BaseRoom),nameof(MOD_Entity_BaseRoom.TriggerEnterRoomEvent))]
        static class Arrival {
            static void Postfix(MOD_Entity_BaseRoom __instance,ref Task __result){
                var record=BattleHelper.Record;
                if(record?.ModuleKey==RoofModule&&__instance.Config?.RoomKey==RoofLobby)
                    __result=After(__result,record);
            }
            static async Task After(Task prior,ModuleRecordData record){
                await prior;
                if(!InLobby(record))return;
                var state=Arrivals.GetOrCreateValue(record);
                if(state.Busy)return;
                state.Busy=true;
                try{
                    var flags=Flags();
                    if(flags.ContainsKey(VictoryKey)){await CompleteRoof(record);return;}
                    PrepareOpening(record);
                if(!flags.ContainsKey(SuppliesKey)){
                        await BattleHelper.SceneHeroData.ChangeAttr(true,new List<ChangeAttrData>{
                            new ChangeAttrData(ERoleExtraAttribute.Gold,"5000"),
                            new ChangeAttrData(ERoleExtraAttribute.Parts,"500")});
                        if(!InLobby(record))return;
                        flags[SuppliesKey]="1";
                        await Singleton<SaveManager>.Instance.AutoSave(true);
                    }
                    if(InLobby(record))await RoomOptions();
                }finally{state.Busy=false;}
            }
        }
        [HarmonyPatch(typeof(AvgPresenter),nameof(AvgPresenter.GetTargetTypeOperationViewData))]
        static class FightEntry {
            static void Postfix(MOD_Entity_Hero __0,EOperationType __1,OperationViewData __result){
                var record=BattleHelper.Record;
                if(__1!=EOperationType.Node||!InLobby(record)||__0?.Room?.RoomEntity?.Config?.RoomKey!=RoofLobby||
                   __result?.Options==null||!Flags().ContainsKey(SuppliesKey)||Flags().ContainsKey(VictoryKey))return;
                PrepareOpening(record);
                void Button(string label,ReceptionChoice choice)=>__result.Options.Add(new OperationViewData.OptionViewData{
                    OptionNameKey=new TextParamPlotViewData{KeyData=RoofText(label)},Callback=()=>Choose(record,choice)});
                Button("开始接待",ReceptionChoice.Fight);
                Button("购置药品",ReceptionChoice.Shop);
                Button("直接完成剧本",ReceptionChoice.Clear);
            }
            enum ReceptionChoice{Fight,Shop,Clear}
            static async Task Choose(ModuleRecordData record,ReceptionChoice choice){
                var state=Arrivals.GetOrCreateValue(record);
                if(state.Busy||!InLobby(record)||Flags().ContainsKey(VictoryKey))return;
                state.Busy=true;
                try{
                    if(choice==ReceptionChoice.Shop){
                        try{await new EnterShopOption{OpenKey=Pharmacy}.Run(BattleHelper.MapHero);}
                        finally{
                            if(InLobby(record)){
                                if(PrefabSingleton<UISwitchPanel>.HasInstance)PrefabSingleton<UISwitchPanel>.Instance.Close();
                                await RoomOptions();
                            }
                        }
                        return;
                    }
                    if(choice==ReceptionChoice.Clear){
                    DropOpening();
                        PrefabSingleton<UIAvgPanel>.Instance.ClearOptionBtns();
                        await CompleteRoof(record);
                        return;
                    }
                    bool confirmed=false;
                    await PrefabSingleton<UIMsgConfirmPanel>.Instance.ShowOpt(RoofText(Spoiler),
                        RoofText("开始接待"),RoofText("返回准备"),()=>confirmed=true,null);
                    if(!InLobby(record))return;
                    if(!confirmed){await RoomOptions();return;}
                    if(Singleton<ResManager>.Instance.CharaFactory.Find(RoofBoss)==null){
                        await PrefabSingleton<UIMsgConfirmPanel>.Instance.ShowExplain("屋顶缺少敌方角色表 886301。","确定");
                        if(InLobby(record))await RoomOptions();
                        return;
                    }
                    PrefabSingleton<UIAvgPanel>.Instance.ClearOptionBtns();
                    if(!await PlayPrologue(record)){
                        if(InLobby(record)&&!BattleHelper.GameOptionIsBreak)await RoomOptions();
                        return;
                    }
                    await new EnterFightOption{CustomBattleCotent=true,MonsterCfgIds=new List<int>{RoofBoss},
                        BattleTriggerKeys=new List<BattleTriggerKeyData>(),BattleSceneKey=RoofScene}.Run(BattleHelper.MapHero);
                    if(record!=BattleHelper.Record||BattleHelper.GameOptionIsBreak)return;
                    if(Singleton<GameWorld>.Instance.FightResult==EFightResult.HeroWin)await CompleteRoof(record);
                    else await RoomOptions();
                }finally{state.Busy=false;ReleaseCinema();}
            }
        }
        [HarmonyPatch(typeof(UIShopPanel),nameof(UIShopPanel.SetOpenCameraFollow))]
        static class RoofShopCamera {
            static bool Prefix(UIShopPanel __instance)=>BattleHelper.Record?.ModuleKey!=RoofModule||
                __instance.NowShopData?.ShopKey!=Pharmacy||(BattleHelper.MapHero!=null&&BattleHelper.MapVirtualCam!=null);
        }
        static async Task CompleteRoof(ModuleRecordData record){
            if(record!=BattleHelper.Record||record?.ModuleKey!=RoofModule)return;
            // 存档停在结算前时，可安全重入。大厅自身按神话编号去重。
            if(BattleHelper.SceneHeroInfo.GetTraitData(Reunion)==null)
                await new AddTraitOption{Id=Reunion}.Run(BattleHelper.MapHero);
            if(record!=BattleHelper.Record)return;
            Singleton<HallWorld>.Instance.AddMythicalItem(LostOracle);
            Flags()[VictoryKey]="1";
            await Singleton<SaveManager>.Instance.AutoSave(true);
            if(record==BattleHelper.Record)
                await new ModuleClearOption{Localization_Name=RoofText("再会"),
                    Localization_Des=RoofText("解锁神话装备「遗落的神谕」。获得特质「SaiKai（再会）」。")}.Run(BattleHelper.MapHero);
        }
        static bool OwnPartner(RoleLibraryData role)=>role is PartnerLibraryData&&role.BaseData?.ConfigId==Plugin.Partner;
        [HarmonyPatch(typeof(UIRoleSelectPanel),nameof(UIRoleSelectPanel.FreshCards))]
        static class HideRoofPartner {
            static void Prefix(UIRoleSelectPanel __instance){
                if(BattleHelper.CurModule?.Key==RoofModule)__instance.SelectedRoleDatas?.RemoveAll(OwnPartner);
            }
        }
        [HarmonyPatch(typeof(HallWorld),nameof(HallWorld.ALLRole),MethodType.Getter)]
        static class RoofRoster {
            static void Postfix(ref List<RoleLibraryData> __result){
                if(__result==null||BattleHelper.CurModule?.Key!=RoofModule||
                    !PrefabSingleton<UIRoleSelectPanel>.HasInstance||!PrefabSingleton<UIRoleSelectPanel>.Instance.IsOpen)return;
                // 只过滤临时视图，切换剧本后伙伴库保持不变。
                __result=__result.Where(role=>!OwnPartner(role)).ToList();
            }
        }
        // 0.5.0 存档可能已把屋顶说明卡写进全员技能池。只移除独立条目，保留技能上的 CoverList。
        [HarmonyPatch(typeof(RoleData),nameof(RoleData.FreshData))]
        static class RetireRoomCards {
            static void Prefix(RoleData __instance)=>__instance.BattleSkills?.RemoveAll(card=>
                card!=null&&!card.IsMonsterSkill&&RoofRules.RoomOnly(card.Id));
        }
        // 直接完成后，同一位调查员仍可回来挑战。
        [HarmonyPatch(typeof(HallWorld),nameof(HallWorld.RoleFinishModuleCheck),new[]{typeof(RoleLibraryData)})]
        static class ReturnToRoof {
            static void Postfix(RoleLibraryData __0,ref bool __result){
                if(__result&&BattleHelper.CurModule?.Key==RoofModule&&__0?.BaseData?.GetTraitData(Reunion)!=null)__result=false;
            }
        }
        // 原生手动重开不传 fullState。只在屋顶重开时打开原生增益页，不修改回满状态和次数限制。
        static BattleFightContent retryRoof;
        [HarmonyPatch(typeof(BattleFightContent),nameof(BattleFightContent.Install))]
        static class NoteRetry {
            static void Prefix(BattleFightContent __instance,bool __1){
                retryRoof=__1&&BattleHelper.Record?.ModuleKey==RoofModule?__instance:null;
                if(BattleHelper.Record?.ModuleKey==RoofModule)PrepareOpening(BattleHelper.Record);
            }
        }
        [HarmonyPatch(typeof(UIBattlePanel),nameof(UIBattlePanel.Open),new[]{typeof(bool)})]
        static class ExplainRetry {
            static bool Prefix(UIBattlePanel __instance,ref Task __result){
                if(retryRoof==null||retryRoof!=BattleHelper.FightContent||BattleHelper.Record?.ModuleKey!=RoofModule)return true;
                var fight=retryRoof;retryRoof=null;
                __result=ExplainThenOpen(__instance,fight);
                return false;
            }
            static async Task ExplainThenOpen(UIBattlePanel panel,BattleFightContent fight){
                if(PrefabSingleton<UILoadingPanel>.HasInstance&&PrefabSingleton<UILoadingPanel>.Instance.IsOpen)
                    await PrefabSingleton<UILoadingPanel>.Instance.CloseLoading();
                if(PrefabSingleton<UISwitchPanel>.HasInstance&&PrefabSingleton<UISwitchPanel>.Instance.IsOpen)
                    PrefabSingleton<UISwitchPanel>.Instance.Close();
                // ShowExplain 会沿用之前确认重开/接待的 Yes 状态，ShowOpt 会在等待输入前重置它。
                Plugin.RoofLog("重开战术提示");
                await PrefabSingleton<UIMsgConfirmPanel>.Instance.ShowOpt(RoofText(Tactics),
                    RoofText("确定"),RoofText(""),null,null,activeCancel:false);
                if(BattleHelper.FightContent==fight&&BattleHelper.Record?.ModuleKey==RoofModule)
                    await panel.Open(true);
                // Install 自己等待 IsInBattleEnhanceSelect 关闭，再执行 BattleStart 和开场演出。
            }
        }
        static async Task OpenRoof(BattleRole x){
            var fight=BattleHelper.FightContent;
            var state=StateFor(x,true);
            if(state==null||state.Introduced)return;
            state.Introduced=true;
            // 首位调查员从本场最初的队列认定一次，不按行动速度和后续站位重选。
            state.Mistaken=fight.Allies.FirstOrDefault(Investigator);
            RememberFinale(fight,state.Mistaken);
            await OpenRules(x,state);
            Plugin.RoofLog($"良秀位 {state.Mistaken?.Data?.ConfigId}，Malkuth {state.Roof.Shared.Count} 人");
            if(state.Mistaken!=null)await Set(x,state.Mistaken,Seat,1);
            if(fight!=BattleHelper.FightContent||BattleHelper.GameOptionIsBreak)return;
            // 正常在准备房间已完成解析。快速接待时让出主线程，避免把长帧计入标题。
            try{
                var data=await LoadEnding();
                if(fight!=BattleHelper.FightContent||BattleHelper.GameOptionIsBreak||StateFor(x)!=state)return;
                StartRoofLyrics(fight,x,data.music);
            }catch(Exception ex){Plugin.Warn("屋顶配乐表不可用 "+ex.Message);}
            await PlayCinema(x,true);
            if(fight!=BattleHelper.FightContent||BattleHelper.GameOptionIsBreak||StateFor(x)!=state)return;
            border?.Dispose();
            border=BusCinema.KeepCorners(Color.white,
                ()=>BattleHelper.FightContent==fight&&BattleHelper.IsInBattle&&!BattleHelper.GameOptionIsBreak,true);
        }

        [HarmonyPatch(typeof(BattleBaseAI),nameof(BattleBaseAI.OnSelectAction))]
        static class RoofAI {
            static bool Prefix(BattleBaseAI __instance,ref Task __result){
                var x=__instance.Self;
                if(!IsRoofBoss(x)||x.CurrentBehaviourData==null||StateFor(x) is not {} s)return true;
                var pool=Opposite(x).ToArray();
                if(pool.Length==0)return true;
                if(s.Roof==null)return true;
                int id=RoofCard(x,s);
                var skill=new BattleSkillData{Role=x,Id=id};
                skill.Reload(x);
                if(id!=Daughter)skill.CoverList.Add(id+200);
                if(skill.Config==null)return true;
                __result=Choose(x,s,skill,pool);return false;
            }
            static async Task Choose(BattleRole x,State s,BattleSkillData skill,BattleRole[] pool){
                var slot=x.CurrentBehaviourData;
                await slot.EquipSkill(skill);
                slot.ActionType=skill.Id==Counter?EBattleActionType.Skill:EBattleActionType.Attack;
                skill.UpdateValidTargetSelectData(x);
                bool all=skill.Id>=Replica&&skill.Id<=Last;
                slot.TargetSelectType=skill.Id==Counter?skill.Config.TargetSelectDatas[0].TargetType:all?ETargetSelect.Enemy_All:ETargetSelect.Enemy_Single;
                slot.Targets.Clear();
                if(!s.Roof.Plans.Contains(slot))s.Roof.Plans.Add(slot);
                if(all){foreach(var target in pool)slot.Targets.Add(target);}
                else if(skill.Id==Counter)slot.Targets.Add(x);
                else if(skill.Id==Daughter&&pool.Contains(s.Mistaken))slot.Targets.Add(s.Mistaken);
                else slot.Targets.Add(pool.Contains(s.Target)?s.Target:pool[Rng.Range(0,pool.Length)]);
                RedirectRoof(x,s);
            }
        }
    }
}
