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
#if DEP_CURRENT
        static bool IsRoofBoss(BattleRole x)=>x?.Data?.ConfigId==RoofBoss&&!x.IsAlly&&BattleHelper.Record?.ModuleInfo?.ModuleKey==RoofModule;
#else
        static bool IsRoofBoss(BattleRole x)=>x?.Data?.ConfigId==RoofBoss&&!x.IsAlly&&BattleHelper.Record?.ModuleKey==RoofModule;
#endif
#if DEP_CURRENT
        static string SelectedRoofModule=>Singleton<HallWorld>.HasInstance
            ? Singleton<HallWorld>.Instance.CurrentModuleKey : BattleHelper.CurModuleConfig?.ModuleKey;
#endif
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
#if DEP_CURRENT
                    MatchSortOrder=Array.IndexOf(RoofLayers,key)-18,
#endif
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
#if DEP_CURRENT
            if(record?.ModuleInfo?.ModuleKey!=RoofModule||openingOwner==record)return;
#else
            if(record?.ModuleKey!=RoofModule||openingOwner==record)return;
#endif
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
        const string Tactics="比里恩快时，可用单体攻击拆火。点里恩从左往右接招，点亮框行动槽指定接招。";
        static LocalizationKeyData RoofText(string s)=>new LocalizationKeyData{InputText=s};
#if DEP_CURRENT
        static bool InLobby(ModuleRecordData record)=>record!=null&&record==BattleHelper.Record&&record.ModuleInfo?.ModuleKey==RoofModule&&!BattleHelper.IsInBattle;
#else
        static bool InLobby(ModuleRecordData record)=>record!=null&&record==BattleHelper.Record&&record.ModuleKey==RoofModule&&!BattleHelper.IsInBattle;
#endif
        [HarmonyPatch(typeof(MOD_Entity_BaseRoom),nameof(MOD_Entity_BaseRoom.TriggerEnterRoomEvent))]
        static class Arrival {
            static void Postfix(MOD_Entity_BaseRoom __instance,ref Task __result){
                var record=BattleHelper.Record;
#if DEP_CURRENT
                if(record?.ModuleInfo?.ModuleKey==RoofModule&&__instance.Config?.RoomKey==RoofLobby)
#else
                if(record?.ModuleKey==RoofModule&&__instance.Config?.RoomKey==RoofLobby)
#endif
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
#if DEP_CURRENT
                        await MonoSingleton<SaveManager>.Instance.AutoSave();
#else
                        await Singleton<SaveManager>.Instance.AutoSave(true);
#endif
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
#if DEP_CURRENT
                    var completed=await new EnterFightOption{CustomBattleCotent=true,MonsterCfgIds=new List<int>{RoofBoss},
                        BattleTriggerKeys=new List<BattleTriggerKeyData>(),BattleSceneKey=RoofScene}.EnterAndCaptureCompletion(BattleHelper.MapHero);
                    if(record!=BattleHelper.Record||BattleHelper.GameOptionIsBreak)return;
                    if(completed?.Result==EFightResult.HeroWin&&!completed.TechnicalFailure)await CompleteRoof(record);
#else
                    await new EnterFightOption{CustomBattleCotent=true,MonsterCfgIds=new List<int>{RoofBoss},
                        BattleTriggerKeys=new List<BattleTriggerKeyData>(),BattleSceneKey=RoofScene}.Run(BattleHelper.MapHero);
                    if(record!=BattleHelper.Record||BattleHelper.GameOptionIsBreak)return;
                    if(Singleton<GameWorld>.Instance.FightResult==EFightResult.HeroWin)await CompleteRoof(record);
#endif
                    else await RoomOptions();
                }finally{state.Busy=false;ReleaseCinema();}
            }
        }
        [HarmonyPatch(typeof(UIShopPanel),nameof(UIShopPanel.SetOpenCameraFollow))]
        static class RoofShopCamera {
#if DEP_CURRENT
            static bool Prefix(UIShopPanel __instance)=>BattleHelper.Record?.ModuleInfo?.ModuleKey!=RoofModule||
#else
            static bool Prefix(UIShopPanel __instance)=>BattleHelper.Record?.ModuleKey!=RoofModule||
#endif
#if DEP_CURRENT
                __instance.ShopKey!=Pharmacy||(BattleHelper.MapHero!=null&&BattleHelper.MapVirtualCam!=null);
#else
                __instance.NowShopData?.ShopKey!=Pharmacy||(BattleHelper.MapHero!=null&&BattleHelper.MapVirtualCam!=null);
#endif
        }
        static async Task CompleteRoof(ModuleRecordData record){
#if DEP_CURRENT
            if(record!=BattleHelper.Record||record?.ModuleInfo?.ModuleKey!=RoofModule)return;
#else
            if(record!=BattleHelper.Record||record?.ModuleKey!=RoofModule)return;
#endif
            // 存档停在结算前时，可安全重入。大厅自身按神话编号去重。
            if(BattleHelper.SceneHeroInfo.GetTraitData(Reunion)==null)
                await new AddTraitOption{Id=Reunion}.Run(BattleHelper.MapHero);
            if(record!=BattleHelper.Record)return;
            Singleton<HallWorld>.Instance.AddMythicalItem(LostOracle);
            Flags()[VictoryKey]="1";
#if DEP_CURRENT
            await MonoSingleton<SaveManager>.Instance.AutoSave();
#else
            await Singleton<SaveManager>.Instance.AutoSave(true);
#endif
            if(record==BattleHelper.Record)
                await new ModuleClearOption{Localization_Name=RoofText("再会"),
                    Localization_Des=RoofText("解锁神话装备「遗落的神谕」。获得特质「SaiKai（再会）」。")}.Run(BattleHelper.MapHero);
        }
        static bool OwnPartner(RoleLibraryData role)=>role is PartnerLibraryData&&role.BaseData?.ConfigId==Plugin.Partner;
        [HarmonyPatch(typeof(UIRoleSelectPanel),nameof(UIRoleSelectPanel.FreshCards))]
        static class HideRoofPartner {
            static void Prefix(UIRoleSelectPanel __instance){
#if DEP_CURRENT
                if(SelectedRoofModule==RoofModule)__instance.SelectedRoleDatas?.RemoveAll(OwnPartner);
#else
                if(BattleHelper.CurModule?.Key==RoofModule)__instance.SelectedRoleDatas?.RemoveAll(OwnPartner);
#endif
            }
        }
        [HarmonyPatch(typeof(HallWorld),nameof(HallWorld.ALLRole),MethodType.Getter)]
        static class RoofRoster {
            static void Postfix(ref List<RoleLibraryData> __result){
#if DEP_CURRENT
                if(__result==null||SelectedRoofModule!=RoofModule||
#else
                if(__result==null||BattleHelper.CurModule?.Key!=RoofModule||
#endif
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
#if DEP_CURRENT
                if(__result&&SelectedRoofModule==RoofModule&&__0?.BaseData?.GetTraitData(Reunion)!=null)__result=false;
#else
                if(__result&&BattleHelper.CurModule?.Key==RoofModule&&__0?.BaseData?.GetTraitData(Reunion)!=null)__result=false;
#endif
            }
        }
        // 原生手动重开不传 fullState。只在屋顶重开时打开原生增益页，不修改回满状态和次数限制。
        static BattleFightContent retryRoof;
#if DEP_CURRENT
        // 4.0.1 的 EnterBattle 和 RestartBattle 直接调用五参 InstallAsync，均不经过 Install。
        [HarmonyPatch(typeof(BattleFightContent),nameof(BattleFightContent.InstallAsync),
            new[]{typeof(string),typeof(bool),typeof(bool),typeof(bool),typeof(bool)})]
#else
        [HarmonyPatch(typeof(BattleFightContent),nameof(BattleFightContent.Install))]
#endif
        static class NoteRetry {
            static void Prefix(BattleFightContent __instance,bool __1){
#if DEP_CURRENT
                bool roof=BattleHelper.Record?.ModuleInfo?.ModuleKey==RoofModule;
#else
                bool roof=BattleHelper.Record?.ModuleKey==RoofModule;
#endif
                retryRoof=__1&&roof?__instance:null;
                if(!roof)return;
                // 必须在首位友方 BattleStart 与原生战斗配乐之前申请，重开时重新领取。
                RoofMedia.Begin(__instance);
                PrepareOpening(BattleHelper.Record);
            }
        }
        [HarmonyPatch(typeof(BattleFightContent),nameof(BattleFightContent.UnInstall))]
        static class CloseRoofMedia {
            static void Prefix(BattleFightContent __instance){
                if(RoofMedia.Active(__instance))ReleaseCinema();
            }
        }
        [HarmonyPatch(typeof(UIBattlePanel),nameof(UIBattlePanel.Open),new[]{typeof(bool)})]
        static class ExplainRetry {
            static bool Prefix(UIBattlePanel __instance,ref Task __result){
#if DEP_CURRENT
                if(retryRoof==null||retryRoof!=BattleHelper.FightContent||BattleHelper.Record?.ModuleInfo?.ModuleKey!=RoofModule)return true;
#else
                if(retryRoof==null||retryRoof!=BattleHelper.FightContent||BattleHelper.Record?.ModuleKey!=RoofModule)return true;
#endif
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
#if DEP_CURRENT
                if(BattleHelper.FightContent==fight&&BattleHelper.Record?.ModuleInfo?.ModuleKey==RoofModule)
#else
                if(BattleHelper.FightContent==fight&&BattleHelper.Record?.ModuleKey==RoofModule)
#endif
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
            var members=fight.Allies.Distinct().ToArray();
            var investigators=members.Where(Investigator).ToArray();
            state.Mistaken=investigators.FirstOrDefault();
            RememberFinale(fight,state.Mistaken);
            await OpenRules(x,state,members,investigators.Length);
            Plugin.RoofLog($"良秀位 {state.Mistaken?.Data?.ConfigId}，入场调查员 {investigators.Length} 人，Malkuth {state.Roof.Shared.Count} 人共用 {state.Roof.Stock} 层");
            if(state.Mistaken!=null)await Set(x,state.Mistaken,Seat,1);
            if(fight!=BattleHelper.FightContent||BattleHelper.GameOptionIsBreak)return;
            // 非标准入战路径可能没有触发安装回调。已申请过的战斗（含被拒绝的）不重复申请。
            if(!RoofMedia.Active(fight)){
                Plugin.RoofLog("屋顶入战未登记演出保护，开场前补登记");
                RoofMedia.Begin(fight);
            }
            if(!RoofMedia.CanPlay(fight)){DropOpening();return;}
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

        // 只在新建的敌方技能上覆盖说明，不修改伙伴、角色原始牌池或调查员的卡。
        static BattleSkillData RoofSkill(BattleRole x,int id){
#if DEP_CURRENT
            var skill=new BattleSkillData{RoleKey=x.Key,Id=id};
            skill.Reload(x.Key);
#else
            var skill=new BattleSkillData{Role=x,Id=id};
            skill.Reload(x);
#endif
            if(id!=Daughter)skill.CoverList.Add(id+200);
            return skill;
        }

        [HarmonyPatch(typeof(BattleBaseAI),nameof(BattleBaseAI.OnSelectAction))]
        static class RoofAI {
            static bool Prefix(BattleBaseAI __instance,ref Task __result){
                var x=__instance.Self;
                if(!IsRoofBoss(x)||x.CurrentBehaviourData==null||StateFor(x) is not {} s)return true;
                var pool=Opposite(x).ToArray();
                if(pool.Length==0)return true;
                if(s.Roof==null)return true;
                var skill=RoofSkill(x,RoofCard(x,s));
                if(skill.Config==null)return true;
                __result=Choose(x,s,skill,pool);return false;
            }
            internal static async Task Choose(BattleRole x,State s,BattleSkillData skill,BattleRole[] pool){
                var slot=x.CurrentBehaviourData;
#if DEP_CURRENT
                await EquipTemporary(slot,skill.SourceKey,skill);
#else
                await slot.EquipSkill(skill);
#endif
                slot.ActionType=skill.Id==Counter?EBattleActionType.Skill:EBattleActionType.Attack;
#if DEP_CURRENT
                await skill.UpdateValidTargetSelectData(x);
#else
                skill.UpdateValidTargetSelectData(x);
#endif
                bool all=skill.Id>=Replica&&skill.Id<=Last;
                slot.TargetSelectType=skill.Id==Counter?skill.Config.TargetSelectDatas[0].TargetType:all?ETargetSelect.Enemy_All:ETargetSelect.Enemy_Single;
#if DEP_CURRENT
                slot.TargetsKey.Clear();
#else
                slot.Targets.Clear();
#endif
                if(!s.Roof.Plans.Contains(slot))s.Roof.Plans.Add(slot);
#if DEP_CURRENT
                if(all){foreach(var target in pool)slot.TargetsKey.Add((target).Key);}
#else
                if(all){foreach(var target in pool)slot.Targets.Add(target);}
#endif
#if DEP_CURRENT
                else if(skill.Id==Counter)slot.TargetsKey.Add((x).Key);
#else
                else if(skill.Id==Counter)slot.Targets.Add(x);
#endif
#if DEP_CURRENT
                else if(skill.Id==Daughter&&pool.Contains(s.Mistaken))slot.TargetsKey.Add((s.Mistaken).Key);
#else
                else if(skill.Id==Daughter&&pool.Contains(s.Mistaken))slot.Targets.Add(s.Mistaken);
#endif
#if DEP_CURRENT
                else slot.TargetsKey.Add((pool.Contains(s.Target)?s.Target:pool[Rng.Range(0,pool.Length)]).Key);
#else
                else slot.Targets.Add(pool.Contains(s.Target)?s.Target:pool[Rng.Range(0,pool.Length)]);
#endif
                RedirectRoof(x,s);
            }
        }
    }
}
