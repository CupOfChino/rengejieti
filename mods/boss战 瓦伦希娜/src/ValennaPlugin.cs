using CustomBattleBg.Status;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BattleSkillEvent;
using BepInEx;
using Game;
using Game.SkillData;
using HarmonyLib;
using MOD;

namespace ValennaBattle
{
    [BepInDependency("codex.depersonal.xineditor", BepInDependency.DependencyFlags.HardDependency)]
    [BepInDependency("codex.depersonal.custombattlebg", "0.3.0")]
#if DEP_CURRENT
    [BepInDependency("ttrpg.bus-combat", "0.3.2")]
#endif
    [BepInPlugin("ttrpg.valenna-battle", "boss战 瓦伦希娜", "0.8.5")]
    [BepInDependency("codex.depersonal.duoactionslot", BepInDependency.DependencyFlags.SoftDependency)]
    [BepInDependency("codex.depersonal.attacktargetvisualizer", BepInDependency.DependencyFlags.SoftDependency)]
    public sealed class ValennaPlugin : BaseUnityPlugin
    {
        internal const int PartnerId = 885101;
        internal const int HeartPreviewId = 885140;
        private const int CustomHeartId = 880901;
        private const string SkillSource = "valenna_palermo";

        internal static ValennaPlugin Instance { get; private set; }

#if DEP_CURRENT
        private IDisposable _warningRegistration;
#endif

        private void Awake()
        {
            Instance = this;
            StrikeArt.Load();
            new Harmony("ttrpg.valenna-battle").PatchAll(typeof(ValennaPlugin).Assembly);
            StatusHooks.BurstRewarded += ValennaKit.RewardBurst;
            StatusHooks.GearTriggered += LucioBattle.TremorBurst;
            StatusHooks.HasBurstGear = HasBurstGear;
            StatusHooks.ShowsMeter = ShowsMeter;
            StatusHooks.PreviewDamage = ValennaBossBattle.BossDamage;
            StatusHooks.HudMark = ValennaHunt.BossMarkForHud;
            StatusHooks.PinnedBuffId = ValennaBossBattle.AmpuleId;
            StatusHooks.BurstSound = ValennaEventAudio.PlayBurst;
            StatusHooks.IsAttackSkill = StrikeSequence.Clips.ContainsKey;
            StatusHooks.BattleBonus = ValennaPrescience.BattleBonus;
            StatusHooks.ExploreBonus = ValennaPrescience.ExploreBonus;
            StatusHooks.IsOpposed = ValennaPrescience.IsOpposed;
            StatusHooks.Bonus = LucioBattle.Bonuses;
            StatusHooks.FinalDamage = LucioBattle.CounterDamage;
#if DEP_CURRENT
            var profile = new BusCombat.BusProfile();
            profile.RepeatCard = PartnerAttackHand.RepeatCard;
            ValennaActionWarning.Configure(profile);
            // 仅登记本模组实际提供的特质。关联状态来自各条目的 BuffsLink。
            foreach (int trait in new[] {
                885141, 885142, 885143, 885144, 885145, 885146, 885147, 885155, 885156,
                885202, 885203, 885221, 885222, 885223, 885224, 885225, 885226, 885228,
                885321, 885322, 885323, 885324, 885325,
                885411, 885412, 885413, 885414, 885415, 885416, 885417, 885418
            })
                profile.TraitPages.Add(trait, new BusCombat.TraitPage());
            profile.StatusImpact = (target, id, amount) =>
                ValennaBossBattle.IsGuide(target) && id == BusCombat.BattleStatus.TremorId ? 0 : amount;
            profile.LockPartnerMythicalItem(PartnerId, StrikeProfiles.EyeItemId);
            profile.LockPartnerMythicalItem(LucioShows.PartnerId, LucioBooks.ManualId);
            _warningRegistration = BusCombat.BusApi.Register("ttrpg.valenna-battle", profile);
#endif
            ValennaBossBattle.RegisterSlots();
            ValennaBattleScene.Register(Info.Location);
            if (Singleton<LocalizationHandler>.HasInstance && Singleton<LocalizationHandler>.Instance.Data?.LocalizationMaps.Count > 0)
                ValennaText.Register(Singleton<LocalizationHandler>.Instance);
            Logger.LogInfo($"boss战 瓦伦希娜 {Info.Metadata.Version} 已载入：" + Info.Location);
        }

        private void Update()
        {
            ValennaEyeEquipment.ListenForModuleEntry();
            StrikeAudio.CheckBattle();
            ValennaEventAudio.Update();
#if DEP_CURRENT
            ValennaBattleScene.ProtectReception();
            ReceptionCinema.TryEnter();
            VergiliusFilm.Update();
            ValennaPrologue.Mix();
#endif
            ValennaReceptionMusic.Update();
#if DEP_CURRENT
            ValennaBattleScene.TickReceptionWindow();
#endif
        }

        private void LateUpdate() => LucioShows.UpdateIdle();

        private static bool HasBurstGear(BattleRole source) =>
            LucioKit.Equipped(source, LucioKit.SwordId) || LucioKit.Equipped(source, LucioKit.CutlassId);

        private static bool ShowsMeter(BattleRole role) => IsValennaPartner(role) || HasPalermo(role);

        private void OnDestroy()
        {
#if DEP_CURRENT
            _warningRegistration?.Dispose();
            _warningRegistration = null;
#endif
            StatusHooks.BurstRewarded -= ValennaKit.RewardBurst;
            StatusHooks.GearTriggered -= LucioBattle.TremorBurst;
            StatusHooks.HasBurstGear = null;
            StatusHooks.ShowsMeter = null;
            StatusHooks.PreviewDamage = null;
            StatusHooks.HudMark = null;
            StatusHooks.PinnedBuffId = -1;
            StatusHooks.BurstSound = null;
            StatusHooks.IsAttackSkill = null;
            StatusHooks.BattleBonus = null;
            StatusHooks.ExploreBonus = null;
            StatusHooks.IsOpposed = null;
            StatusHooks.Bonus = null;
            StatusHooks.FinalDamage = null;
#if DEP_CURRENT
            ValennaBattleScene.CloseReception();
            ReceptionCinema.Stop();
#endif
            ValennaReceptionMusic.End();
#if DEP_CURRENT
            ValennaBattleScene.ClearReceptionWindow();
#endif
            ValennaEyeEquipment.StopListening();
            ValennaBossBattle.UnregisterSlots();
            ValennaEventAudio.Clear();
            StrikeAudio.ClearBank();
            StrikeArt.Clear();
        }

        internal void Report(Exception error) => Logger.LogError(error);
        internal void Report(string message) => Logger.LogInfo(message);
        internal void Warn(string message) => Logger.LogWarning(message);

        // 接待战只认完成建卡转换的调查员。保留原来的英雄类型、姓名、数值和底卡。
        internal static bool IsValennaInvestigator(RoleData data)
        {
#if DEP_CURRENT
            const string model = "valenna_investigator_v1";
            return data is HeroRoleData and not PartnerRoleData && data.Custom_ProfessionId == 886512 &&
                (data.Custom_RoleModelName == model ||
                    string.IsNullOrEmpty(data.Custom_RoleModelName) && data.Custom_ModelReference?.Key == model) &&
                data.Traits?.Exists(t => t?.Id == StrikeProfiles.TraitId && t.IsInitGet) == true &&
                data.Traits.Exists(t => t?.Id == StrikeProfiles.AcceleratedFutureTraitId && t.IsInitGet) &&
                InvestigatorAvailable && ProjectX.Modding.RuntimeModLoader.LoadedMods.Any(
                    mod => mod.Instance?.GetType().FullName == "ValennaInvestigator");
#else
            return false;
#endif
        }

        internal static bool IsValennaPartner(BattleRole role) =>
            ValennaHeart.IsPreset(role?.Data) || IsValennaInvestigator(role?.Data);

#if DEP_CURRENT
        public static bool InvestigatorAvailable => Instance != null && Instance._warningRegistration != null;
        // 单独提供握手，避免只支持瓦伦希娜的旧接待战放出卢西奥的建卡选项。
        public static bool LucioInvestigatorAvailable => InvestigatorAvailable;

        internal static bool UsesLucioModel(RoleData data)
        {
            const string model = "lucio_investigator_v1";
            return data is HeroRoleData and not PartnerRoleData &&
                (data.Custom_RoleModelName == model ||
                    string.IsNullOrEmpty(data.Custom_RoleModelName) && data.Custom_ModelReference?.Key == model);
        }

        internal static bool IsLucioInvestigator(RoleData data) =>
            UsesLucioModel(data) && data.Custom_ProfessionId == 886522 &&
            data.Traits?.Exists(t => t?.Id == LucioKit.DiscipleTrait && t.IsInitGet) == true &&
            data.Traits.Exists(t => t?.Id == LucioKit.ManualTrait && t.IsInitGet) &&
            LucioInvestigatorAvailable && ProjectX.Modding.RuntimeModLoader.LoadedMods.Any(
                mod => mod.Instance?.GetType().FullName == "LucioInvestigator");

        public static async Task PrepareLucioInvestigator(BattleRole role, bool entering)
        {
            var data = role?.Data;
            if (!IsLucioInvestigator(data) || role.IsDeath || CoreHelper.IsInNetworkWorld ||
                string.IsNullOrEmpty(data.Key) || CoreHelper.World is HallWorldInstance || CoreHelper.RoleItems == null) return;
            if (!CoreHelper.RoleItems.ContainsKey(data.Key)) RoleData.AddItemRecord(data.Key);
            await LucioKit.EnterModule(role, entering);
        }

        // 独立模型在建卡特质补齐之后调用。普通入本和读档也可能由原生事件先处理。
        public static async Task PrepareInvestigator(BattleRole role, bool entering)
        {
            var data = role?.Data;
            if (!IsValennaInvestigator(data) || role.IsDeath || CoreHelper.IsInNetworkWorld ||
                string.IsNullOrEmpty(data.Key) || CoreHelper.World is HallWorldInstance || CoreHelper.RoleItems == null) return;
            if (!CoreHelper.RoleItems.ContainsKey(data.Key)) RoleData.AddItemRecord(data.Key);
            if (!ValennaKit.HasInventory(data)) return;
            if (entering) await ValennaKit.EnterModule(role);
            else
            {
                await ValennaKit.UpgradePartner(role, equipStartingGear: true);
                await PartnerAttackHand.GiveDie(role);
            }
            await ValennaEyeEquipment.EnsureEquipped(role);
        }
#endif

        internal static bool HasPalermo(BattleRole role) =>
            role?.Data != null && role.GetTraitData(StrikeProfiles.TraitId)?.Config != null;

        private static bool IsRetired(int id) => id == 885122 || id == 885123 || id == 885130;

        [HarmonyPatch(typeof(UIBattlePanel), "_SetSkillSelectButtonElement")]
        private static class AttackMenu
        {
            private static void Prefix(List<SkillInfoElementData> __0, EBattleActionType __1)
            {
                if (__0 == null || (__1 != EBattleActionType.Attack && __1 != EBattleActionType.Skill)) return;
                BattleRole actor = BattleHelper.BattleHeroInfo;
#if DEP_CURRENT
                if (!ValennaBossBattle.IsGuide(actor))
                    __0.RemoveAll(entry => VergiliusRules.IsMove(entry?.Skill?.Id ?? 0));
#endif
                if (__1 == EBattleActionType.Attack && PartnerAttackHand.ShowCards(__0, actor)) return;
                if (LucioShows.IsPartner(actor))
                {
                    if (__1 == EBattleActionType.Attack)
                        __0.RemoveAll(entry => !LucioShows.IsAttackSkill(entry?.Skill?.Id ?? 0));
                    return;
                }
                __0.RemoveAll(entry => LucioShows.IsSkill(entry?.Skill?.Id ?? 0));
                if (__1 != EBattleActionType.Attack) return;

                bool hasTrait = HasPalermo(actor);
                // 这里拿到的是当前行动槽用于创建按钮的临时列表。
                __0.RemoveAll(entry =>
                {
                    int id = entry?.Skill?.Id ?? 0;
                    bool isExclusive = StrikeSequence.Clips.ContainsKey(id);
                    return hasTrait ? !isExclusive : isExclusive || IsRetired(id);
                });
            }
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(TraitHelper), nameof(TraitHelper.AddTrait),
            new[] { typeof(RoleData), typeof(int), typeof(bool), typeof(bool), typeof(bool), typeof(bool),
                typeof(bool), typeof(bool), typeof(bool) })]
#else
        [HarmonyPatch(typeof(TraitHelper), nameof(TraitHelper.AddTrait),
            new[] { typeof(RoleData), typeof(int), typeof(bool), typeof(bool), typeof(bool), typeof(bool) })]
#endif
        private static class GrantPalermo
        {
            private static bool Prefix(RoleData __0, int __1, ref Task __result)
            {
                if (!ValennaKit.IsInitialTrait(__1) || __0?.Traits?.Exists(trait => trait?.Id == __1) != true)
                    return true;
                __result = Task.CompletedTask;
                return false;
            }

            private static void Postfix(RoleData __0, int __1, ref Task __result)
            {
                if (__1 == StrikeProfiles.TraitId && __0?.Role != null)
                    __result = BindAfterTrait(__result, __0.Role);
            }

            private static async Task BindAfterTrait(Task original, BattleRole role)
            {
                await original;
                if (HasPalermo(role) && BattleHelper.IsInBattle) await BindAttacks(role);
            }
        }

        private static async Task BindAttacks(BattleRole role)
        {
            foreach (int id in StrikeSequence.Clips.Keys)
            {
                BattleSkillData skill = role.Data.BattleSkills.Find(entry => entry?.Id == id);
#if DEP_CURRENT
                if (skill == null) await role.Data.AddBattleSkill(id, false, new System.Collections.Generic.List<string> { SkillSource });
                else if (skill.Config == null) skill.Reload(role.Key);
#else
                if (skill == null) await role.AddBattleSkill(id, false, SkillSource);
                else if (skill.Config == null) skill.Reload(role);
#endif
            }
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.TriggerBuffs), new[] { typeof(EBuffTriggerType), typeof(object[]) })]
        internal static class BattleSetup
        {
#if DEP_CURRENT
            // 领域在 TriggerBuffs 的前置回调就可能换歌，不能等到卢西奥自己的后置回调。
            [HarmonyPriority(Priority.First), HarmonyBefore("codex.depersonal.custombattlebg")]
            private static void Prefix(EBuffTriggerType __0)
            {
                if (__0 == EBuffTriggerType.BeforeBattleStart || __0 == EBuffTriggerType.BattleStart)
                    ValennaBattleScene.ProtectReception(starting: true);
            }
#endif

            private static void Postfix(BattleRole __instance, EBuffTriggerType __0, ref Task __result)
            {
                if (__0 == EBuffTriggerType.BattleStart)
                {
                    ValennaAppearance.ApplyAllyFacing(__instance, __instance.IsAlly);
                    // 完整接待从卢西奥登场起就准备师徒台词，直接接待、伙伴和调查员也覆盖。
                    if (IsValennaPartner(__instance) || HasPalermo(__instance) ||
                        ValennaBossEncounter.IsValencinaId(__instance.Data?.ConfigId) || ValennaBossEncounter.IsLucio(__instance))
                    {
                        StrikeAudio.PrepareSkill(885126);
                        StrikeAudio.PrepareSkill(885128);
                        StrikeAudio.PrepareSkill(885129);
                    }
                    if (LucioShows.IsFighter(__instance)) StrikeAudio.PrepareSkill(885304);
#if DEP_CURRENT
                    if (__instance.IsAlly) __result = ValennaKit.EnsurePurgerKit(__instance, __result);
#endif
                    if (IsValennaPartner(__instance) || LucioShows.IsPartner(__instance) || HasPalermo(__instance) ||
                        ValennaKit.HasStartingAmmo(__instance) ||
                        ValennaEyeEquipment.HasPrescience(__instance) || ValennaEyeEquipment.IsWorn(__instance))
                    {
                        _ = ValennaEventAudio.Prepare();
                        __result = InitializeBattleRole(__result, __instance);
                    }
                    if (ValennaEyeEquipment.UsesImperfectEye(__instance))
                        __result = InstallImperfectEye(__result, __instance);
                }
                else if (__0 == EBuffTriggerType.BeforeRoundStart && BattleHelper.IsInBattle &&
                    (ValennaEyeEquipment.HasEquippedEye(__instance) || HasPalermo(__instance)))
                {
                    __result = RestoreAfterRoundStart(__result, __instance);
                }
                else if (__0 == EBuffTriggerType.BattleEnd)
                {
                    if (__instance.Data?.BuffList != null &&
                        (__instance.GetBuff(HeartPreviewId) != null ||
                         __instance.GetBuff(StrikeProfiles.AcceleratedFutureId) != null ||
                         __instance.GetBuff(StrikeProfiles.MomentaryForesightId) != null ||
                         __instance.GetBuff(StrikeProfiles.AccelBulletId) != null ||
                         __instance.GetBuff(StrikeProfiles.HuntingPreyId) != null))
                        __result = ClearBattleStatus(__result, __instance);
                }
            }

            private static async Task InstallImperfectEye(Task original, BattleRole role)
            {
                await original;
                await ValennaPrescience.InstallEye(role);
            }

            private static async Task RestoreAfterRoundStart(Task original, BattleRole role)
            {
                await original;
                if (!StrikeSequence.CanHit(role)) return;
                await ValennaBossBattle.StartHuntIfDue(role);
                await BattleDialogue.BeforeRound(role);
                await ValennaPrescience.RestoreEye(role);
                await ValennaHunt.BeforeRound(role);
            }

            private static async Task ClearBattleStatus(Task original, BattleRole role)
            {
                await original;
                await role.RemoveBuff(HeartPreviewId, showChangeTip: false);
                await role.RemoveBuff(StrikeProfiles.AcceleratedFutureId, showChangeTip: false);
                await role.RemoveBuff(StrikeProfiles.MomentaryForesightId, showChangeTip: false);
                await role.RemoveBuff(StrikeProfiles.AccelBulletId, showChangeTip: false);
                await role.RemoveBuff(StrikeProfiles.HuntingPreyId, showChangeTip: false);
            }

            internal static async Task ShowHeart(BattleRole role)
            {
                var factory = Singleton<ResManager>.Instance.BuffFactory;
                var heart = factory.GetConfig(CustomHeartId);
                if (heart?.UseFxPrefab?.UseFrameEffect != true ||
                    string.IsNullOrEmpty(heart.UseFxPrefab.EffectName)) return;
#if DEP_CURRENT
                var preview = await factory.GetData(HeartPreviewId);
#else
                var preview = factory.GetData(HeartPreviewId);
#endif
                if (preview?.Config == null) return;
                if (role.GetBuff(CustomHeartId) != null)
                    await role.RemoveBuff(CustomHeartId, showChangeTip: false);
                preview.Config.FxPlayType = heart.FxPlayType;
                preview.Config.UseFxPrefab = heart.UseFxPrefab;
                preview.Config.IconPathReference = heart.IconPathReference;
#if DEP_CURRENT
                await role.AddBuff(role, HeartPreviewId, showChangeTip: false);
#else
                await role.AddBuff(role, preview, showChangeTip: false);
#endif
            }

            private static async Task InitializeBattleRole(Task original, BattleRole role)
            {
                await original;
                try
                {
                    if (LucioShows.IsPartner(role))
                    {
                        await LucioKit.RefreshTraits(role);
                        await LucioShows.BindSkills(role);
                    }
                    await ValennaKit.UpgradePartner(role, equipStartingGear: IsValennaInvestigator(role.Data));
                    if (IsValennaPartner(role))
                    {
                        if (HasPalermo(role))
                            role.Data.BattleSkills.RemoveAll(skill => IsRetired(skill?.Id ?? 0));
                    }

                    await ValennaEyeEquipment.EnsureEquipped(role);
                    bool isBoss = ValennaBossEncounter.IsBoss(role);
                    if (isBoss || ValennaKit.HasStartingAmmo(role)) await ValennaBattleStatus.StartAmmo(role);
                    if (!HasPalermo(role)) return;
                    if (isBoss) await ValennaBossBattle.StartBoss(role);
                    await BindAttacks(role);
                    await ValennaHunt.BattleStart(role);
                    int ready = role.Data.BattleSkills.Count(skill =>
                        skill?.Config != null && StrikeSequence.Clips.ContainsKey(skill.Id));
                    Instance.Report($"巴勒莫之剑攻击栏已准备 {ready}/{StrikeSequence.Clips.Count} 条");

                    if ((isBoss && role.GetTraitData(StrikeProfiles.HeartTraitId) == null) || (!isBoss && !IsValennaPartner(role)) || role.IsDeath || role.GetBuff(HeartPreviewId) != null)
                        return;

                    await ShowHeart(role);
                }
                catch (Exception error)
                {
                    Instance.Report(error);
                }
            }
        }

        [HarmonyPatch(typeof(BattleFightContent), nameof(BattleFightContent.UninstallOnRestart))]
        private static class RestartPlayback
        {
            private static void Prefix(BattleFightContent __instance)
            {
                ValennaHunt.EndBattle(__instance);
                StrikeSequence.StopForRestart(__instance);
                PrescienceDisplay.StopForRestart(__instance);
                ValennaEventAudio.Clear();
                StrikeAudio.ClearBank();
            }
        }

#if DEP_CURRENT
        // #88 对空 EffectOption 不再派发检定成功。仅补回本模组由脚本结算的成功回调，
        // 保留原版已经选好的触发类型、失败判定和其他技能的行为。
        [HarmonyPatch(typeof(BattleActiveBehaviorData), "GetSuccessEffectTrigger")]
        private static class ScriptedSuccess
        {
            private static void Postfix(BattleActiveBehaviorData __instance, ref EBattleSkillTrigger __result)
            {
                if (__result != default || __instance.BattleSkillData is not BattleSkillData skill) return;
                if (skill.Id is ValennaKit.ReloadId or ValennaKit.PrescienceSkillId ||
                    StrikeSequence.Clips.ContainsKey(skill.Id) && HasPalermo(__instance.Self))
                    __result = EBattleSkillTrigger.DiceSuccess;
            }
        }

        internal static Task PlayMiss(BattleActiveBehaviorData action, BattleRole target, EDiceResult result) =>
            StrikePlayback.Play(Task.CompletedTask, action, null, StrikeSequence.Clips[action.BattleSkillData.Id],
                result, target, miss: true);

        // 结算与掷骰直接调用此方法，只有行动开始、结束等仍经过 TriggeOptionEffect。
        [HarmonyPatch(typeof(BattleActiveBehaviorData), "TriggerHandOptionEffect")]
#else
        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.TriggeOptionEffect),
            new[] { typeof(EBattleSkillTrigger), typeof(ParamTransmitionData) })]
#endif
        private static class StrikePlayback
        {
            private sealed class ActionStrike
            {
                internal StrikeResolution Resolution;
                internal bool Played;
            }

            private static readonly ConditionalWeakTable<BattleActiveBehaviorData, ActionStrike> Prepared =
                new ConditionalWeakTable<BattleActiveBehaviorData, ActionStrike>();

            [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.ActionEffectProcess))]
            private static class PreserveResult
            {
#if DEP_CURRENT
                [HarmonyPriority(Priority.First)]
                private static void Prefix(BattleActiveBehaviorData __instance, ref EDiceResult __0)
#else
                private static void Prefix(BattleActiveBehaviorData __instance, EDiceResult __0)
#endif
                {
#if DEP_CURRENT
                    // 有些单方结算直接带入本人的掷骰结果，未经过两参数的 _GetCheckResult。
                    if (ValennaHunt.IsExecution(__instance) && __0 is EDiceResult.Fail or EDiceResult.GreatFail)
                        __0 = EDiceResult.Success;
#endif
                    if (Prepared.TryGetValue(__instance, out ActionStrike strike) && strike.Resolution != null)
                        strike.Resolution.Result = __0;
                }

            }

            [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.ClearOnActionEnd))]
            private static class ClearStrike
            {
                private static void Postfix(BattleActiveBehaviorData __instance, ref Task __result)
                {
#if DEP_CURRENT
                    VergiliusAttack.EndGaze(__instance);
#endif
                    if (!Prepared.TryGetValue(__instance, out ActionStrike strike)) return;
                    Prepared.Remove(__instance);
                    if (strike.Resolution != null)
                        __result = Finish(__result, strike.Resolution);
                }
            }

            private static void Postfix(BattleActiveBehaviorData __instance, EBattleSkillTrigger __0,
                ParamTransmitionData __1, ref Task __result)
            {
                BattleSkillData skill = __instance.BattleSkillData;
                if (BattleHelper.GameOptionIsBreak || !HasPalermo(__instance.Self) || skill?.Config == null ||
                    !StrikeSequence.Clips.TryGetValue(skill.Id, out StrikeShow show)) return;

                if (__0 == EBattleSkillTrigger.BeforeDiceCheck)
                {
                    __result = BeginStrikeAfterOriginal(__result, __instance);
                    return;
                }
                if (__0 is EBattleSkillTrigger.DiceFail or EBattleSkillTrigger.DiceGreatFail)
                {
                    // 在原生效果回调内播完，原生 ActionEffectProcess 才通知行动队列继续。
                    var failed = ValennaPrescience.GetClashFollowThrough(__instance);
                    if (failed.Target != null)
                        __result = Play(__result, __instance, __1, show, failed.Result, failed.Target);
#if DEP_CURRENT
                    else if (ValennaPrescience.MissTarget(__instance, EDiceResult.Fail) is BattleRole evaded)
                        __result = Play(__result, __instance, __1, show, EDiceResult.Fail, evaded, miss: true);
#endif
                    return;
                }
                if (__0 != EBattleSkillTrigger.DiceSuccess && __0 != EBattleSkillTrigger.DiceDiffSuccess &&
                    __0 != EBattleSkillTrigger.DiceGreatSuccess) return;

                EDiceResult result = __0 switch
                {
                    EBattleSkillTrigger.DiceDiffSuccess => EDiceResult.DiffSuc,
                    EBattleSkillTrigger.DiceGreatSuccess => EDiceResult.GreatSuccess,
                    _ => EDiceResult.Success
                };
#if DEP_CURRENT
                if (ValennaPrescience.MissTarget(__instance, result) is BattleRole avoided)
                {
                    __result = Play(__result, __instance, __1, show, result, avoided, miss: true);
                    return;
                }
#endif
                __result = Play(__result, __instance, __1, show, result);
            }

            private static async Task BeginStrikeAfterOriginal(Task original, BattleActiveBehaviorData data)
            {
                await original;
                if (!BattleHelper.IsInBattle || BattleHelper.GameOptionIsBreak || !StrikeSequence.CanHit(data.Self) ||
                    Prepared.TryGetValue(data, out _)) return;
                int id = data.BattleSkillData.Id;
                BattleRole target = data.Targets?.FirstOrDefault(role => role != data.Self &&
                    StrikeSequence.CanHit(role) && !role.IsRemoved &&
                    (id != StrikeProfiles.ExecutionId || ValennaHunt.CanResolve(data, role)));
                if (target == null) return;
                var resolution = new StrikeResolution(data.Self, target, data.BattleSkillData, EDiceResult.None);
                Prepared.Add(data, new ActionStrike { Resolution = resolution });
                await resolution.Begin();
            }

            private static async Task Finish(Task original, StrikeResolution resolution)
            {
                await original;
                await resolution.Finish();
            }

            internal static async Task Play(Task original, BattleActiveBehaviorData data,
                ParamTransmitionData param, StrikeShow show, EDiceResult result, BattleRole explicitTarget = null, bool miss = false)
            {
                await original;
                try
                {
                    if (!BattleHelper.IsInBattle || BattleHelper.GameOptionIsBreak || !HasPalermo(data.Self)) return;
                    List<BattleRole> targets = param?.SourceType == ParamTransmitionData.EDataSourceType.Target
                        ? param.ParamData as List<BattleRole>
                        : null;
                    if (targets == null)
                        targets = data.CurDiceCheckTargets?.Count > 0 ? data.CurDiceCheckTargets : data.Targets;
                    BattleRole target = explicitTarget ?? targets?.FirstOrDefault(role => role != data.Self &&
                        StrikeSequence.CanHit(role) && !role.IsRemoved &&
                        (show.Id != StrikeProfiles.ExecutionId || ValennaHunt.CanResolve(data, role)));
                    if (target == null)
                    {
                        Instance.Warn($"瓦伦希娜动作 {show.Id} 无有效目标");
                        return;
                    }
                    ActionStrike strike = Prepared.GetValue(data, _ => new ActionStrike());
                    if (strike.Played) return;
                    strike.Played = true;
                    Instance.Report($"瓦伦希娜动作 {show.Id}「{show.Name}」开始播片，共 {show.Cues.Length} 段");
                    StrikeResolution resolution = strike.Resolution;
                    if (explicitTarget != null)
                    {
                        if (resolution == null)
                        {
                            resolution = new StrikeResolution(data.Self, target, data.BattleSkillData, result);
                            await resolution.Begin();
                        }
                        if (miss) resolution.Miss = true;
                        else resolution.LostClash = new LostClashHit();
                    }
                    if (resolution != null && resolution.Result != EDiceResult.None) result = resolution.Result;
                    await StrikeSequence.Play(data.Self, target, data.BattleSkillData, show, result, resolution);
                }
                catch (Exception error)
                {
                    Instance.Report(error);
                }
            }
        }

        [HarmonyPatch(typeof(BattleActiveBehaviorData), "_GetDiceResultList")]
        private static class AddDexterityToCombatCheck
        {
            private static void Postfix(BattleActiveBehaviorData __instance, DiceCheckElementData __0,
                bool __3, List<DiceResultData> __result)
            {
                if (__3 || __0 == null || __0.IsOverrideCheck || __result == null ||
                    __instance.BattleSkillData?.Id is not (885126 or 885128) ||
                    !HasPalermo(__instance.Self)) return;

                foreach (DiceResultData dice in __result)
                {
                    if (dice.Role?.Data == null || dice.CheckType != EDiceValueType.Skill) continue;
                    int combat = BattleHelper.GetSkillVaule(__0.Skill, dice.Role.Data);
                    int dexterity = BattleHelper.GetDiceCheckValue(dice.Role, attrType: EHeroAttribute.DEX);
                    int combined = UnityEngine.Mathf.Clamp(combat + dexterity, dice.MinCheckValue, dice.MaxCheckValue);
                    dice.CheckValue = UnityEngine.Mathf.Clamp((int)(combined * __0.CheckValueRatio),
                        dice.MinCheckValue, dice.MaxCheckValue);
                }
            }
        }

        [HarmonyPatch(typeof(BattleSkillData), nameof(BattleSkillData.GetDiceCheckData))]
        private static class ExecutionDice
        {
            [HarmonyPriority(Priority.Last)]
            private static void Postfix(BattleSkillData __instance, DiceCheckData __result)
            {
                if (__instance.Id != StrikeProfiles.ExecutionId || __result == null) return;
                __result.TargetData = null;
                __result.DefenceType = EBattleDefenceType.None;
                __result.IsCompareDice = false;
            }
        }

        [HarmonyPatch(typeof(BattleActiveBehaviorData), "_GetCheckResult",
            new[] { typeof(EDiceResult), typeof(EDiceResult) })]
        private static class ExecutionResultFloor
        {
            private static void Postfix(BattleActiveBehaviorData __instance, EDiceResult __0, ref EDiceResult __result)
            {
                if (__instance.BattleSkillData?.Id == StrikeProfiles.ExecutionId && __0 != EDiceResult.None &&
                    __result.GetLevel() < EDiceResult.Success.GetLevel())
                    __result = EDiceResult.Success;
            }
        }
    }
}
