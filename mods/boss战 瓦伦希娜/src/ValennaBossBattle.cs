using CustomBattleBg.Status;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using BattleSkillEvent;
using Game;
using Game.Role.AI;
using Game.SkillData;
using HarmonyLib;
using MOD;
using UnityEngine;

namespace ValennaBattle
{
    internal static partial class ValennaBossBattle
    {
        internal const int ShieldId = 885204;
        private const int BindId = 880050;
        private const int LocalBindId = BattleStatus.BindId;
        private const int ContinueId = 885206;
        internal const int AmpuleId = 885207;
        private const int ClassicAmpuleId = 885229;
        private const string SlotsKey = "ttrpg.valenna-battle.reception";
        private static readonly int[][] Normal = {
            new[] { 885129, 885128, 885121 },
            new[] { 885128, 885127, 885124 },
            new[] { 885128, 885126, 885121 },
            new[] { 885126, 885126, 885121 }
        };
        private static readonly int[][] Overheat = {
            new[] { 885127, 885124, 885124 },
            new[] { 885126, 885121, 885121 }
        };
        private static Func<BattleRole, int> _editIndex;
        private static Action<string> _unregister;
        private static Action<BattleRole> _syncSharedBind;
        internal static bool HasSlots => _editIndex != null;

        private sealed class Encounter
        {
            internal BattleRole Boss;
            internal BattleRole Guide;
            internal int EntryInvestigators, JoinRound, ShieldRound = -1, GazeRound = -1, ReleaseCount;
            internal bool GuideFell, InitialWound;
            internal int LucioGuardRound = -1;
            internal readonly VergiliusRules.ReceptionLoss FatherLoss = new();
            internal readonly HashSet<BattleActiveBehaviorData> Released = new();
            internal readonly Dictionary<BattleActiveBehaviorData,BattleRole> Pulled = new();
            internal readonly HashSet<BattleActiveBehaviorData> SeenPlayerActions = new();
            internal BattleRole Lucio;
            internal bool Classic;
            internal int AmpuleBuffId => Classic ? ClassicAmpuleId : AmpuleId;
            internal int StartingAmpules => Classic ? 3 : 6;
            internal bool Started, Joined, Fallen, ShieldGranted;
            internal Task HeartActivation;
            internal int PendingRound = -1;
            internal int LastDiscipleStart = -1, LastSpecialRound = -2;
            internal int HuntRound;
            internal bool HuntActive;
            internal int LucioIndex, DuoIndex, LastLucioSlots = 3;
            internal int LucioRound = -1;
            internal int[] LucioMoves;
            internal int Foes;
            internal int ShieldLayers;
            internal int Ampules;
            internal BattleRole[] SupportedAllies;
            internal BattleRole OpeningOpponent, FatherSlotRecipient;
            internal int LucioBonusAtJoin, FatherBonusSlots;
            internal bool Joining;
            internal bool Finishing;
#if DEP_CURRENT
            internal BattleNpcRole ArrivingBoss;
#endif
            internal Task JoinTask = Task.CompletedTask;
            internal Task ArrivalFilm;
            internal int Round = -1;
            internal int NormalIndex = 1;
            internal int OverheatIndex;
            internal int[] Moves;
            internal BattleRole Prey;
            internal readonly Dictionary<int, BattleRole> SlotTargets = new();
            internal readonly Dictionary<BattleActiveBehaviorData, int> PlannedActions = new();
        }

        private static readonly ConditionalWeakTable<BattleFightContent, Encounter> Encounters =
            new ConditionalWeakTable<BattleFightContent, Encounter>();

        internal static void RegisterSlots()
        {
            var bind = AccessTools.Method("AttackTargetVisualizer.JingJi:SyncShufuSpeed");
            if (bind != null) _syncSharedBind = (Action<BattleRole>)bind.CreateDelegate(typeof(Action<BattleRole>));
            var api = AccessTools.TypeByName("DuoActionSlot.ExtraActionSlotApi");
            if (api == null) return;
            var register = (Action<string, Func<BattleRole, int>>)AccessTools.Method(api, "RegisterSlotCountProvider")
                ?.CreateDelegate(typeof(Action<string, Func<BattleRole, int>>));
            _unregister = (Action<string>)AccessTools.Method(api, "UnregisterSlotCountProvider")
                ?.CreateDelegate(typeof(Action<string>));
            if (register == null) return;
            _editIndex = (Func<BattleRole, int>)AccessTools.Method(api, "GetEditingIndex")
                ?.CreateDelegate(typeof(Func<BattleRole, int>));
            _actualSlotCount = (Func<BattleRole, int>)AccessTools.Method(api, "GetSlotCount")?.CreateDelegate(typeof(Func<BattleRole, int>));
            _baseCount = (Func<BattleRole, int>)AccessTools.Method("DuoActionSlot.SlotManager:CalcTargetCount")?.CreateDelegate(typeof(Func<BattleRole, int>));
            if (HasSlots) register(SlotsKey, ExtraSlots);
#if DEP_CURRENT
            _slotData = (Func<BattleRole,int,BattleActiveBehaviorData>)AccessTools.Method(api,"GetSlotData")
                ?.CreateDelegate(typeof(Func<BattleRole,int,BattleActiveBehaviorData>));
            api.GetEvent("SlotChosen")?.AddEventHandler(null,(Action<BattleRole,int>)GuideSlotChanged);
#endif
        }

        internal static void UnregisterSlots()
        {
            _unregister?.Invoke(SlotsKey);
#if DEP_CURRENT
            AccessTools.TypeByName("DuoActionSlot.ExtraActionSlotApi")?.GetEvent("SlotChosen")
                ?.RemoveEventHandler(null,(Action<BattleRole,int>)GuideSlotChanged);
#endif
        }

        private static Encounter FindEncounter()
        {
            var fight = BattleHelper.FightContent;
            if (fight == null || ValennaRuntime.ModuleKey(BattleHelper.Record) != ValennaBossEncounter.ModuleKey) return null;
            if (Encounters.TryGetValue(fight, out Encounter state)) return state;
            BattleRole boss = fight.CurWaveEnemies?.Find(role => ValennaBossEncounter.IsBoss(role));
            var lucio = fight.CurWaveEnemies?.Find(role => ValennaBossEncounter.IsLucio(role));
            if (boss == null && lucio == null) return null;
            bool classic = boss?.Data?.ConfigId == ValennaBossEncounter.ClassicBossId;
            var opponents = fight.Allies.Where(role => classic || !role.IsSummonRole);
            state = new Encounter
            {
                Boss = boss, Lucio = lucio, Joined = boss != null, Classic = classic,
                Foes = opponents.Count(IsActiveFoe),
                EntryInvestigators = fight.Allies.Count(IsInvestigator),
                OpeningOpponent = FirstOpponentInOrder(opponents)
            };
            Encounters.Add(fight, state);
            return state;
        }

        internal static bool CanBossMarkPrey(BattleFightContent fight, BattleRole boss) =>
            boss.Data.ConfigId == ValennaBossEncounter.ClassicBossId ||
            (fight != null && Encounters.TryGetValue(fight, out Encounter state) &&
             state.Boss == boss && state.HuntActive);

        private static bool EligibleForShield(BattleRole role) =>
            role?.Data != null && role.IsAlly && !role.IsSummonRole;

        private static bool IsActiveFoe(BattleRole role) => StrikeSequence.CanHit(role) && !role.IsRemoved;

        private static int StartingShieldLayers(int partySize, bool classic) => partySize switch
        {
            >= 3 => classic ? 150 : 200,
            2 => classic ? 200 : 250,
            _ => 300
        };

        private static int ExtraSlots(BattleRole role)
        {
            Encounter encounter = FindEncounter();
            if (encounter == null) return 0;
            return ReceptionSlots(encounter, role);
        }

        // 原版行动顺位按速度降序，同速时沿用 ActionStage 的己方站位顺序。
        private static BattleRole FirstOpponentInOrder(IEnumerable<BattleRole> allies) => allies
            .Where(role => IsActiveFoe(role) && !role.IsUnableAct)
            .OrderByDescending(role => role.Data.Speed)
            .ThenByDescending(role => role.PositionInBattle)
            .FirstOrDefault();

        internal static int EyeCost(BattleRole role, bool receivedHit = false) =>
            role?.Data?.ConfigId == ValennaBossEncounter.BossId && ValennaBossEncounter.IsBoss(role)
                ? receivedHit ? VergiliusRules.EyeLoss(BattleHelper.FightContent.Allies.Count(r=>EligibleForShield(r) && IsActiveFoe(r) && !IsGuide(r)))
                              : DodgeCost(BattleHelper.FightContent.Allies.Count(r=>!IsGuide(r) && IsActiveFoe(r)))
                : !receivedHit && ValennaBossEncounter.IsBoss(role)
                    ? DodgeCost(BattleHelper.FightContent?.Allies?.Count(IsActiveFoe) ?? 1) : StrikeProfiles.EyeUseCost;

        private static int DodgeCost(int foes) => foes switch
        {
            >= 3 => 1,
            2 => 3,
            _ => 5
        };

        private static async Task AddSupport(BattleRole role, int id, int layers)
        {
            if (role.GetBuff(id) != null) return;
#if DEP_CURRENT
            await CustomBattleBg.Status.BattleStatus.Grant(role, role, id, layers, false, null);
#else
            var buff = Singleton<ResManager>.Instance.BuffFactory.GetData(id);
            if (buff?.Config == null) return;
            buff.CurLayer = layers;
            await role.AddBuff(role, buff, showChangeTip: false);
#endif
        }

        private static async Task GrantReceptionSupport(Encounter encounter)
        {
            if (BattleHelper.GameOptionIsBreak || !ReferenceEquals(FindEncounter(), encounter) ||
                encounter.SupportedAllies != null) return;

            // 快照取自 Boss 入场时的己方阵容，兼容用普通 NPC 数据入队的伙伴。
            var allies = BattleHelper.FightContent.Allies.Where(role =>
                EligibleForShield(role) && IsActiveFoe(role)).ToArray();
            encounter.SupportedAllies = allies;
            encounter.Ampules = allies.Select(role => StatusOf(role, encounter.AmpuleBuffId)?.CurLayer ?? encounter.StartingAmpules)
                .DefaultIfEmpty(encounter.StartingAmpules).Min();

            await GrantAmpules(encounter);
        }

        private static async Task GrantShields(Encounter encounter)
        {
            if (!encounter.Classic || encounter.ShieldGranted) return;
            encounter.ShieldGranted = true;
            var allies = BattleHelper.FightContent.Allies.Where(role => EligibleForShield(role) && IsActiveFoe(role)).ToArray();
            encounter.ShieldLayers = StartingShieldLayers(allies.Length, encounter.Classic);
            var shielded = new List<string>();
            foreach (BattleRole ally in allies)
            {
                if (BattleHelper.GameOptionIsBreak || !ReferenceEquals(FindEncounter(), encounter)) return;
                await AddSupport(ally, ShieldId, encounter.ShieldLayers);
                if (StatusOf(ally, ShieldId) == null) continue;
                RefreshSupportHud(ally);
                shielded.Add(ally.Data.Name);
            }
            ValennaPlugin.Instance.Report($"接待鲜血护盾：{shielded.Count} 名队员各 {encounter.ShieldLayers} 层（{string.Join("、", shielded)}）。");
        }

        private const string AmpuleHpKey = "valenna.reception.ampule.hp";
        private static bool HasAmpuleHp(BattleRole role) =>
            role?.Data?.Hp?._maxSources?.Exists(entry => entry?.Key == AmpuleHpKey) == true;

        private static async Task GrantAmpules(Encounter encounter)
        {
            int ampuleId = encounter.AmpuleBuffId;
            var factory = Singleton<ResManager>.Instance.BuffFactory;
            BuffTableData config = await factory.GetConfigByAsync(ampuleId);
            if (config == null)
            {
                string mod = Path.GetDirectoryName(Path.GetDirectoryName(typeof(ValennaBossBattle).Assembly.Location));
                string path = Path.Combine(mod, "Project_Depersonal", "Assets", "Resources", "Config", "Game", "Buff", ampuleId + ".txt");
                config = await GameHelper.ESLoadAsync<BuffTableData>("Data", path);
                if (config?.Id != ampuleId)
                {
                    ValennaPlugin.Instance.Warn($"接待安瓿：未能载入状态表 {ampuleId}。");
                    return;
                }
#if DEP_CURRENT
                factory.Data.AddItem(config, EResLoadType.UGC, path);
#else
                factory.AddItem(config, EResLoadType.UGC, path);
#endif
            }

            if (BattleHelper.GameOptionIsBreak || !ReferenceEquals(FindEncounter(), encounter)) return;
            int count = 0;
            foreach (BattleRole ally in encounter.SupportedAllies)
            {
                if (BattleHelper.GameOptionIsBreak || !ReferenceEquals(FindEncounter(), encounter)) return;
                if (!IsActiveFoe(ally)) continue;
                // 读回耗尽的队伍时也要保留图标。救援次数只取共享计数。
                await AddSupport(ally, ampuleId, Math.Max(1, encounter.Ampules));
                if (StatusOf(ally, ampuleId) is not BuffData ampule) continue;
                ampule.CurLayer = encounter.Ampules;
                if (!HasAmpuleHp(ally))
                    await ally.Data.ChangeMaxValue(true, "10", AmpuleHpKey, extraAttr: ERoleExtraAttribute.CurrentHp);
                RefreshSupportHud(ally);
                count++;
            }
            ValennaPlugin.Instance.Report($"接待安瓿：{count} 名队员共用 {encounter.Ampules} 层。");
        }

        internal static void RefreshSupportHud(BattleRole role)
        {
            if (PrefabSingleton<UIBattlePanel>.HasInstance)
                PrefabSingleton<UIBattlePanel>.Instance.UpdateRoleBuffShow(role);
        }

        private static async Task RemoveSupport(BattleRole role)
        {
            if (HasAmpuleHp(role)) role.Data.Hp.RemoveMax(AmpuleHpKey);
            if (role?.Data?.BuffList == null) return;
            if (role.GetBuff(VergiliusRules.Screen) != null) await role.RemoveBuff(VergiliusRules.Screen, showChangeTip: false);
            if (role.GetBuff(ShieldId) != null) await role.RemoveBuff(ShieldId, showChangeTip: false);
            if (role.GetBuff(AmpuleId) != null) await role.RemoveBuff(AmpuleId, showChangeTip: false);
            if (role.GetBuff(ClassicAmpuleId) != null) await role.RemoveBuff(ClassicAmpuleId, showChangeTip: false);
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.SetLiftState))]
        private static class UseAmpule
        {
            [HarmonyPriority(Priority.First)]
            private static bool Prefix(BattleRole __instance, ELifeState __0, ref Task __result)
            {
                const ERoleExtraAttribute hp = ERoleExtraAttribute.CurrentHp;
                if (__0 is not (ELifeState.Death or ELifeState.SevereWound) || !BattleHelper.IsInBattle ||
                    BattleHelper.GameOptionIsBreak || !EligibleForShield(__instance) || __instance.IsDeath ||
                    __instance.Data.GetRoleExtraAttrValue(hp) > 0 || FindEncounter() is not Encounter encounter ||
                    encounter.Ampules <= 0 || StatusOf(__instance, encounter.AmpuleBuffId) == null)
                    return true;

                encounter.Ampules--;
                foreach (BattleRole ally in encounter.SupportedAllies)
                {
                    if (StatusOf(ally, encounter.AmpuleBuffId) is not BuffData ampule) continue;
                    ampule.CurLayer = encounter.Ampules;
                }

                __result = RestoreHealthAndShield(__instance, encounter);
                return false;
            }

            private static async Task RestoreHealthAndShield(BattleRole role, Encounter encounter)
            {
                var hp = role.Data.Hp;
                int before = hp.Value;
                // 在原版写入重伤或死亡前恢复当前生命值。
                hp.Assign(hp.MaxValue - hp._sources.Sum(source => source.Value));
                if (role.Data.LifeState == ELifeState.SevereWound) await role.SetLiftState(ELifeState.Healthy);
                if (encounter.ShieldGranted)
                {
                    if (role.GetBuff(ShieldId) is BuffData shield) shield.CurLayer = encounter.ShieldLayers;
                    else await AddSupport(role, ShieldId, encounter.ShieldLayers);
                }
                foreach (BattleRole ally in encounter.SupportedAllies) RefreshSupportHud(ally);
                ValennaPlugin.Instance.Report($"接待安瓿：{role.Data.Name} 恢复至 {hp.Value} 生命值，剩余 {encounter.Ampules} 层。");
                var model = role.Model;
                if (model == null) return;
                model.PlayRecover();
                model.Hud?.ShowHudNum(hp.Value - before, model.transform, isHit: false);
            }
        }

        internal static async Task StartBoss(BattleRole role)
        {
            Encounter encounter = FindEncounter();
            if (role.GetTraitData(StrikeProfiles.AcceleratedFutureTraitId) == null)
                await role.AddTrait(StrikeProfiles.AcceleratedFutureTraitId, showChangeInfo: false, isInitTrait: true);
            if (encounter?.Classic == true)
            {
                var heart = role.GetTraitData(StrikeProfiles.HeartTraitId);
                if (heart != null) heart.CurrentState = ETraitState.Wake;
                if (role.GetBuff(ContinueId) == null) await role.AddBuff(role, ContinueId, showChangeTip: false);
                ValennaEventAudio.PlayBossEntrance(role, alone: true);
            }
            await ValennaPrescience.InstallEye(role);
            if (encounter?.Lucio == null)
            {
                if (encounter != null) ValennaBattleScene.PlayFullMusic();
                else ValennaBattleScene.Play();
            }
            if (encounter != null)
            {
                await GrantReceptionSupport(encounter);
                await GrantShields(encounter);
            }
        }

        [HarmonyPatch(typeof(RoleData), "_LimitAttrRange")]
        private static class RaiseBossWillpowerLimit
        {
            private static void Postfix(BaseAttribute __0, CharacterData __1)
            {
                if ((__1?.CharacterId is ValennaBossEncounter.BossId or ValennaBossEncounter.ClassicBossId or ValennaBossEncounter.LucioBossId) && __0 != null &&
                    __0.AttrDict.TryGetValue(EHeroAttribute.POW, out var willpower))
                {
                    // 原版设上限时已经截断了基础值，需要在新范围内重新写入角色表数值。
                    willpower.Assign(__1.WillPower, willpower._minValue,
                        willpower._maxValue + StrikeProfiles.BossWillpowerIncrease);
                }
            }
        }

        internal static bool CanEnhanceSkillTremor(BattleRole role) =>
            ValennaBossEncounter.IsBoss(role) && StatusOf(role, ContinueId) != null;

        private static bool IsProtectedAttack(BattleSkillData skill)
        {
            if (skill?.Id == StrikeProfiles.ExecutionId) return true;
            var config = skill?.Config;
            return config != null &&
                (config.ActionType == EBattleActionType.Attack ||
                 (config.ActionType == EBattleActionType.None && config.SkillType is ESkillType.Attack or ESkillType.All)) &&
                (ValennaBossEncounter.IsBoss(skill.Role) || ValennaBossEncounter.IsLucio(skill.Role));
        }

        [HarmonyPatch(typeof(BattleSkillData), nameof(BattleSkillData.CanBeCancelled), MethodType.Getter)]
        private static class KeepBossAttack
        {
            private static void Postfix(BattleSkillData __instance, ref bool __result)
            {
                if (__result && IsProtectedAttack(__instance)) __result = false;
            }
        }

        [HarmonyPatch(typeof(BattleSkillBaseOption), nameof(BattleSkillBaseOption.GetTargets))]
        private static class KeepBossAttackAgainstForcedClear
        {
            private static void Postfix(BattleSkillBaseOption __instance, List<BattleRole> __result)
            {
                if (__instance is ClearCurrentActionOption { IsForce: true })
                    __result?.RemoveAll(role => IsProtectedAttack(role?.CurrentBehaviourData?.BattleSkillData));
            }
        }

#if DEP_CURRENT
        [HarmonyPatch(typeof(BuffData), nameof(BuffData.AddBuff),
            new[] { typeof(Game.BattleRole), typeof(Game.BattleRole), typeof(bool), typeof(object[]), typeof(DyncBuffAttrData), typeof(bool), typeof(System.Action<BuffData, int>) })]
#else
        [HarmonyPatch(typeof(BuffData), nameof(BuffData.AddBuff))]
#endif
        private static class ContinueAtReducedHealth
        {
            private static void Postfix(BuffData __instance, BattleRole __0, ref Task __result)
            {
                if (__instance.Id == ContinueId)
                    __result = Apply(__result, __instance, __0);
            }

            private static async Task Apply(Task original, BuffData buff, BattleRole role)
            {
                await original;
                if (!BattleHelper.IsInBattle || !StrikeSequence.CanHit(role) ||
                    !ReferenceEquals(role.GetBuff(ContinueId), buff) || buff.DisableBuff) return;

                int before = role.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentHp);
                if (before <= 1) return;
                int after = Math.Max(1, (int)(before * 4L / 5));
                var encounter = FindEncounter();
                if (encounter != null) encounter.InitialWound = true;
                try
                {
                    await role.Data.ChangeAttr(true, new ChangeAttrData(ERoleExtraAttribute.CurrentHp,
                        (after - before).ToString()), playAnim: false, showChangeTip: false);
                }
                finally { if (encounter != null) encounter.InitialWound = false; }
                ValennaPlugin.Instance.Report($"接待继续：生命值 {before}→{after}");
            }
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.TriggerBuffs), new[] { typeof(EBuffTriggerType), typeof(object[]) })]
        private static class Status
        {
            private static void Postfix(BattleRole __instance, EBuffTriggerType __0, ref Task __result)
            {
                if (ValennaRuntime.ModuleKey(BattleHelper.Record) != ValennaBossEncounter.ModuleKey) return;
                if (__0 == EBuffTriggerType.BeforeRoundStart && ValennaBossEncounter.IsBoss(__instance))
                    __result = FillAmmo(__result, __instance);
                else if (__0 == EBuffTriggerType.RoundStart && EligibleForShield(__instance) &&
                    StatusOf(__instance, ShieldId) is BuffData shield)
                    __result = RecoverShield(__result, __instance, shield);
                else if (__0 == EBuffTriggerType.BattleEnd &&
                    (HasAmpuleHp(__instance) || StatusOf(__instance, VergiliusRules.Screen) != null || StatusOf(__instance, ShieldId) != null || StatusOf(__instance, AmpuleId) != null || StatusOf(__instance, ClassicAmpuleId) != null))
                    __result = EndSupport(__result, __instance);
                else if (__0 == EBuffTriggerType.BattleEnd && __instance.Data?.BuffList != null &&
                    __instance.GetBuff(ContinueId) != null)
                    __result = ClearStatus(__result, __instance, ContinueId);
            }

            private static async Task EndSupport(Task original, BattleRole role)
            {
                await original;
                await RemoveSupport(role);
            }

            private static async Task FillAmmo(Task original, BattleRole role)
            {
                await original;
                var ammo = role.GetBuff(StrikeProfiles.AccelBulletId);
                if (ammo != null && ammo.CurLayer < StrikeProfiles.MaxAccelBullets)
                    await ammo.ChangeLayer(role, 5);
            }

            private static async Task RecoverShield(Task original, BattleRole role, BuffData shield)
            {
                await original;
                if (!role.IsDeath && ReferenceEquals(StatusOf(role, ShieldId), shield))
                    await shield.ChangeLayer(role, 5);
            }

            private static async Task ClearStatus(Task original, BattleRole role, int id)
            {
                await original;
                await role.RemoveBuff(id, showChangeTip: false);
            }
        }

        [HarmonyPatch(typeof(BattleFightContent), nameof(BattleFightContent.UninstallOnRestart))]
        private static class Restart
        {
#if DEP_CURRENT
            private static void Postfix(BattleFightContent __instance, ref Task<bool> __result)
#else
            private static void Postfix(BattleFightContent __instance, ref Task __result)
#endif
            {
                if (!Encounters.TryGetValue(__instance, out var encounter)) return;
                Encounters.Remove(__instance);
                // 阵亡或离队后可能已不在 Allies 内，也要清掉入场时的上限加成。
                __result = Clear(__result, __instance.Allies.Union(encounter.SupportedAllies ?? Array.Empty<BattleRole>()).ToArray());
            }

#if DEP_CURRENT
            private static async Task<bool> Clear(Task<bool> original, BattleRole[] allies)
            {
                foreach (var role in allies)
                    await RemoveSupport(role);
                return await original;
            }
#else
            private static async Task Clear(Task original, BattleRole[] allies)
            {
                foreach (var role in allies)
                    await RemoveSupport(role);
                await original;
            }
#endif
        }

        [HarmonyPatch(typeof(BattleBaseAI), nameof(BattleBaseAI.OnSelectAction))]
        private static class SelectBossSkill
        {
            private static bool Prefix(BattleBaseAI __instance, ref Task __result)
            {
                if (!IsGuide(__instance.Self) && !ValennaBossEncounter.IsBoss(__instance.Self) && !ValennaBossEncounter.IsLucio(__instance.Self)) return true;
                Encounter encounter = FindEncounter();
                if (encounter == null) return true;
                __result = Choose(__instance, encounter);
                return false;
            }

            private static async Task Choose(BattleBaseAI ai, Encounter encounter)
            {
                BattleRole role = ai.Self;
                var fight = BattleHelper.FightContent;
                bool disciple = ValennaBossEncounter.IsLucio(role);
                if (disciple && encounter.LucioRound != fight.Round)
                {
                    encounter.LucioRound = fight.Round;
                    encounter.LucioMoves = NextLucioMoves(encounter, LucioActions.ReadyTarget(fight, role) != null);
                }
                if (role == encounter.Boss && encounter.Round != fight.Round)
                {
                    encounter.Round = fight.Round;
                    encounter.Prey = null;

                    if (ValennaPrescience.IsOverheated(role))
                    {
                        encounter.Moves = Overheat[encounter.OverheatIndex];
                        encounter.OverheatIndex = (encounter.OverheatIndex + 1) % Overheat.Length;
                    }
                    else if (!encounter.Fallen && encounter.Lucio != null)
                    {
                        encounter.OverheatIndex = 0;
                        encounter.Moves = Duo[encounter.DuoIndex++ % Duo.Length];
                    }
                    else
                    {
                        encounter.OverheatIndex = 0;
                        BattleRole prey = ValennaHunt.TargetFor(role);
                        if (CanTarget(role, prey)) encounter.Prey = prey;
                        if (encounter.Prey != null) encounter.Moves = Normal[0];
                        else
                        {
                            encounter.Moves = Normal[encounter.NormalIndex];
                            encounter.NormalIndex = 1 + encounter.NormalIndex % (Normal.Length - 1);
                        }
                    }
                }

                int slot = Math.Max(0, _editIndex?.Invoke(role) ?? 0);
                var action = role.CurrentBehaviourData;
                int id = MoveFor(encounter, role, slot);
                var targetRole = PickTarget(encounter, slot, role, id);
                if (targetRole == null) return;
                // 同名技能可能同时出现在多槽。各槽保存自己的选招和武器状态。

#if DEP_CURRENT
                var skill = new BattleSkillData { Id = id, RoleKey = role.Key };
                skill.Reload(role.Key);
                if (skill.Config == null) return;
                await ValennaRuntime.Equip(action, skill);
                action.ActionType = skill.Config.ActionType == EBattleActionType.None ? EBattleActionType.Attack : skill.Config.ActionType;
                await skill.UpdateValidTargetSelectData(role);
#else
                var skill = new BattleSkillData { Id = id, Role = role };
                skill.Reload(role);
                if (skill.Config == null) return;
                await action.EquipSkill(skill);
                action.ActionType = skill.Config.ActionType == EBattleActionType.None ? EBattleActionType.Attack : skill.Config.ActionType;
                skill.UpdateValidTargetSelectData(role);
#endif
                bool counter = skill.Id == LucioGuard.CounterSkill;
                action.TargetSelectType = counter ? ETargetSelect.Self : ETargetSelect.Enemy_Single;
#if DEP_CURRENT
                action.TargetsKey.Clear();
                action.TargetsKey.Add(counter ? role.Key : targetRole.Key);
#else
                action.Targets.Clear();
                action.Targets.Add(counter ? role : targetRole);
#endif
                if (disciple) LucioActions.RefreshDeerTargets(action);
#if DEP_CURRENT
                if (role == encounter.Guide) { GuideTargets(action, targetRole); _ = VergiliusFilm.Warm(role,id); }
#endif
                encounter.PlannedActions[action] = slot;
#if DEP_CURRENT
                RedirectGuide(encounter);
#endif
                StrikeAudio.PrepareSkill(skill.Id);
                if (ValennaHunt.IsExecution(action)) ExecutionReadyEffect.Attach(role);
            }

        }

        internal static bool HasPreparedSkill(BattleFightContent fight, BattleRole actor, int skillId)
        {
            if (fight == null || actor == null || !Encounters.TryGetValue(fight, out var state)) return false;
            if (actor != state.Lucio && actor != state.Boss) return false;
            int plannedRound = actor == state.Lucio ? state.LucioRound : state.Round;
            if (plannedRound != fight.Round) return false;
            foreach (var action in state.PlannedActions.Keys)
                if (action.Self == actor && action.BattleSkillData?.Id == skillId && !action.IsRunning && !action.ActionFinish)
                    return true;
            return false;
        }

        private static bool CanTarget(BattleRole boss, BattleRole target) =>
            IsActiveFoe(target) && target.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentHp) > 0 &&
            target.CheckCanBeSelectedAsTarget(boss);

        private static int GuideRound(Encounter state) =>
            VergiliusRules.RotationRound(BattleHelper.FightContent.Round,state.JoinRound,state.Fallen ? state.HuntRound : 0);

        private static int MoveFor(Encounter state, BattleRole role, int slot)
        {
            if (role == state.Guide) return VergiliusRules.Move(GuideRound(state), slot);
            var moves = role == state.Lucio ? state.LucioMoves : state.Moves;
            return moves[Math.Min(slot, moves.Length-1)];
        }

        private static BattleRole PickTarget(Encounter encounter, int slot, BattleRole boss, int id)
        {
            if (boss == encounter.Guide)
                return CanTarget(boss, encounter.Lucio) ? encounter.Lucio : CanTarget(boss, encounter.Boss) ? encounter.Boss : null;
            #if DEP_CURRENT
            if (boss == encounter.Lucio && CanTarget(boss, encounter.Guide))
            {
                int round = GuideRound(encounter);
                int singles = Enumerable.Range(0,2).Count(i=>VergiliusRules.Capacity(VergiliusRules.Move(round,i))==1);
                return slot<singles ? encounter.Guide : InvestigatorTarget(encounter,boss,slot);
            }
#endif
            var pool = BattleHelper.FightContent.Allies.FindAll(target => CanTarget(boss,target));
            if (boss == encounter.Boss && !encounter.Classic)
            {
                if (id == StrikeProfiles.ExecutionId) pool.RemoveAll(IsGuide);
                if (id is 885126 or 885128 or StrikeProfiles.ExecutionId && pool.Exists(IsInvestigator))
                    pool.RemoveAll(role => !IsInvestigator(role));
            }
            return boss == encounter.Boss && pool.Contains(encounter.Prey) ? encounter.Prey :
                BalancedTarget(encounter,boss == encounter.Boss ? slot : ~slot,pool);
        }

        private static BattleRole BalancedTarget(Encounter encounter, int slot, List<BattleRole> targets)
        {
            if (targets.Count == 0) return null;
            if (encounter.SlotTargets.TryGetValue(slot, out var planned) && targets.Contains(planned))
                return planned;

            var counts = encounter.SlotTargets.Values
                .GroupBy(target => target).ToDictionary(group => group.Key, group => group.Count());
            var leastTargeted = targets.GroupBy(target => counts.TryGetValue(target, out int count) ? count : 0)
                .OrderBy(group => group.Key).First().ToArray();
            BattleRole chosen = leastTargeted[BattleHelper.RandomRange(0, leastTargeted.Length)];
            encounter.SlotTargets[slot] = chosen;
            return chosen;
        }

        private static void Retarget(Encounter encounter, BattleActiveBehaviorData action, int slot)
        {
            BattleRole boss = action.Self;
            if (action.BattleSkillData?.Id == LucioGuard.CounterSkill) return;
#if DEP_CURRENT
            if (boss == encounter.Guide)
            {
                GuideTargets(action, encounter.Released.Contains(action) && CanTarget(boss,encounter.Boss)
                    ? encounter.Boss : PickTarget(encounter,slot,boss,action.BattleSkillData.Id));
                return;
            }
#endif
            LucioActions.RefreshDeerTargets(action);
            if (action.TargetSelectType == ETargetSelect.Enemy_All ||
                (action.Targets.Count == 1 && CanTarget(boss, action.Targets[0]))) return;
#if DEP_CURRENT
            action.TargetsKey.Clear();
            BattleRole target = PickTarget(encounter, slot, boss, action.BattleSkillData?.Id ?? 0);
            if (target != null) action.TargetsKey.Add(target.Key);
#else
            action.Targets.Clear();
            BattleRole target = PickTarget(encounter, slot, boss, action.BattleSkillData?.Id ?? 0);
            if (target != null) action.Targets.Add(target);
#endif
        }

        [HarmonyPatch(typeof(BattleActiveBehaviorData), nameof(BattleActiveBehaviorData.ConfirmNPCFinalTargets))]
        private static class ConfirmBossSlotTarget
        {
#if DEP_CURRENT
            private static bool Prefix(BattleActiveBehaviorData __instance, ref Task __result)
#else
            private static bool Prefix(BattleActiveBehaviorData __instance)
#endif
            {
                if ((!IsGuide(__instance.Self) && !ValennaBossEncounter.IsBoss(__instance.Self) && !ValennaBossEncounter.IsLucio(__instance.Self)) || FindEncounter() is not Encounter encounter ||
                    !encounter.PlannedActions.TryGetValue(__instance, out int slot)) return true;

                // 原版重选会写角色当前槽。多槽确认时应只写传进来的这个槽。
#if DEP_CURRENT
                RedirectGuide(encounter);
                Retarget(encounter, __instance, slot);
                __result = Task.CompletedTask;
#else
                Retarget(encounter, __instance, slot);
#endif
                return false;
            }
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.SetLiftState))]
        private static class ReplaceFallenTarget
        {
            private static void Postfix(BattleRole __instance, ELifeState __0, ref Task __result)
            {
                if (__0 is not (ELifeState.Death or ELifeState.SevereWound) ||
                    FindEncounter() is not Encounter encounter || !__instance.IsAlly) return;
                __result = Refresh(__result, encounter, __instance);
            }

            private static async Task Refresh(Task original, Encounter encounter, BattleRole fallen)
            {
                await original;
                if (!ReferenceEquals(FindEncounter(), encounter) || IsActiveFoe(fallen) && fallen.Data.Hp.Value > 0) return;
                foreach (var entry in encounter.PlannedActions.OrderBy(entry => entry.Value))
                {
                    var action = entry.Key;
                    if (!action.IsRunning && !action.ActionFinish && action.BattleSkillData != null &&
                        action.Targets.Contains(fallen)) Retarget(encounter, action, entry.Value);
                }
            }
        }

        private static BuffData ActiveShield(BattleRole target) =>
            StatusOf(target,VergiliusRules.Screen) is BuffData screen && screen.CurLayer > 0 ? screen :
            EligibleForShield(target) && target.Data.BuffList != null && StatusOf(target, ShieldId) is BuffData shield &&
            shield.CurLayer > 0 ? shield : null;

        private static BuffData StatusOf(BattleRole role, int id) =>
            role?.Data?.BuffList != null && role.GetBuff(id) is BuffData buff && !buff.DisableBuff ? buff : null;

        private sealed class BuffDamage
        {
            internal EBuffEffectType Effect;
        }

        private static readonly ConditionalWeakTable<DamageAdditionalData, BuffDamage> DamageBuffs = new();

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.OnHit))]
        private static class ReadDamageBuff
        {
            private static void Prefix(DamageAdditionalData __3, DamageSourceRecord __4)
            {
                if (ValennaRuntime.ModuleKey(BattleHelper.Record) != ValennaBossEncounter.ModuleKey ||
                    __3?.SourceType != EDamageSourceType.Buff || __4?.Buff?.Config == null) return;
                DamageBuffs.GetValue(__3, _ => new BuffDamage()).Effect = __4.Buff.Config.BuffEffectType;
            }
        }

        // 状态来源优先：法术附加的燃烧在后续跳伤时只结算负面状态抗性。
        internal static uint ApplyBossResistance(uint damage, DamageData type, DamageAdditionalData source, bool negativeStatus)
        {
            uint divisor = negativeStatus ? 5u :
                (type?.DamageType == EDamageType.Magic || (source?.MagicId ?? 0) > 0) ? 2u : 1u;
            return (uint)(((ulong)damage + divisor - 1) / divisor);
        }

        private static bool HasBossResistance(BattleRole role) =>
            (ValennaBossEncounter.IsBoss(role) && role.GetTraitData(885202) != null) ||
            (ValennaBossEncounter.IsLucio(role) && role.GetTraitData(885224) != null);

        internal static uint BossDamage(BattleRole target, uint damage, DamageData type, DamageAdditionalData source)
        {
            if (damage == 0) return 0;
            if (target?.Data?.ConfigId == ValennaBossEncounter.ClassicBossId)
            {
                // 旧「接待继续」按负面状态来源减免 75%，直接法术走原版承伤。
                return StatusOf(target, ContinueId) != null && source?.SourceType == EDamageSourceType.Buff &&
                    (!DamageBuffs.TryGetValue(source, out var effect) || effect.Effect == EBuffEffectType.Negative)
                    ? (uint)(((ulong)damage + 3) / 4) : damage;
            }
            if (!HasBossResistance(target)) return damage;
            bool negative = source?.SourceType == EDamageSourceType.Buff &&
                (source is BurstHitNumbers.Scorch || (DamageBuffs.TryGetValue(source, out var buff) &&
                    buff.Effect == EBuffEffectType.Negative));
            return VergiliusRules.Reduced(ApplyBossResistance(damage, type, source, negative), Guarded(target));
        }

#if !DEP_CURRENT
        private sealed class ShieldNumber
        {
            internal HUDElement Hud;
            internal int HpDamage;
            internal int TotalDamage;
            internal bool Shown;
        }

        private static readonly AsyncLocal<ShieldNumber> DisplayingShieldDamage = new();
#endif
#if DEP_CURRENT
        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.SetDamage),
            new[] { typeof(uint), typeof(bool), typeof(bool), typeof(RoleHitData),
                typeof(Game.BattleSettlementContext) })]
#else
        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.SetDamage),
            new[] { typeof(uint), typeof(bool), typeof(bool), typeof(RoleHitData) })]
#endif
        private static class ReceptionDamage
        {
            [HarmonyPriority(Priority.Last)]
            private static void Prefix(BattleRole __instance, ref uint __0, ref bool __1, bool __2, RoleHitData __3,
#if DEP_CURRENT
                out IDisposable __state)
            {
                __state = null;
#else
                out ShieldNumber __state)
            {
                __state = DisplayingShieldDamage.Value;
                DisplayingShieldDamage.Value = null;
#endif
                #if DEP_CURRENT
                VergiliusAttack.Contact(__3);
#endif
                if (__0 == 0 || ValennaRuntime.ModuleKey(BattleHelper.Record) != ValennaBossEncounter.ModuleKey) return;

                uint original = __0;
                if (__3 != null) __0 = BossDamage(__instance, __0, __3.DamageData, __3.AddData);
                else if (Guarded(__instance)) __0 = VergiliusRules.Reduced(__0,true);

                // 这里只吸收原版完成减伤和护甲计算后的伤害。
                BuffData shield = ActiveShield(__instance);
                if (__3 != null && __0 != original) __3.Damage = (int)__0;
                if (shield == null)
                {
#if DEP_CURRENT
                    // 无屏障也横剑。血泪另行扣屏障和生命，不经过受击入口。
                    if (__0 > 0 && IsGuide(__instance)) { VergiliusFilm.Guard(__instance); __1 = false; }
#endif
                    return;
                }

                int displayed = (int)__0;
                int absorb = Math.Min(displayed, shield.CurLayer);
                shield.CurLayer -= absorb;
                __0 -= (uint)absorb;
                if (PrefabSingleton<UIBattlePanel>.HasInstance)
                    PrefabSingleton<UIBattlePanel>.Instance.UpdateRoleBuffShow(__instance);

                var model = __instance.Model;
                if (model == null) return;
                // OnHitCore 可以先播放受击，再以 playAnim=false、showChangeTip=true 结算。
                // 全吸收时没有原生扣血提示，溢出时则仅替换原生数字，避免重复。
                #if DEP_CURRENT
                if (absorb > 0 && IsGuide(__instance)) { VergiliusFilm.Guard(__instance); __1 = false; }
#endif
                if (__0 == 0 && __1) model.PlayHit();
                if (!__2 || model.Hud == null || displayed <= 0) return;
                if (__0 == 0)
                {
                    model.Hud.ShowHudNum(displayed, model.transform, isHit: true);
                }
                else
                {
#if DEP_CURRENT
                    // 只替换这次实际扣血对应的跳字，保留护盾吸收前的合计伤害。
                    __state = BusCombat.DeferredDamageNumbers.ReplaceNext(__instance, displayed, (int)__0);
#else
                    DisplayingShieldDamage.Value = new ShieldNumber
                    {
                        Hud = model.Hud, HpDamage = (int)__0, TotalDamage = displayed
                    };
#endif
                }
            }

#if DEP_CURRENT
            private static void Finalizer(IDisposable __state) => __state?.Dispose();
#else
            private static void Postfix(ShieldNumber __state) => DisplayingShieldDamage.Value = __state;

            private static void Finalizer(Exception __exception, ShieldNumber __state)
            {
                if (__exception != null) DisplayingShieldDamage.Value = __state;
            }
#endif
        }

#if !DEP_CURRENT
        [HarmonyPatch(typeof(HUDElement), nameof(HUDElement.ShowHudNum))]
        private static class ShowShieldDamage
        {
            private static void Prefix(HUDElement __instance, ref int __0, bool __2)
            {
                var damage = DisplayingShieldDamage.Value;
                if (!__2 || damage == null || damage.Shown || damage.Hud != __instance || damage.HpDamage != __0)
                    return;
                __0 = damage.TotalDamage;
                damage.Shown = true;
            }
        }
#endif
        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.OnHit))]
        private static class BindOnHit
        {
            private static void Prefix(BattleRole __instance, BattleRole __0, DamageAdditionalData __3, bool __runOriginal)
            {
                if (!__runOriginal || !EligibleForShield(__0) || __0.IsAlly == __instance.IsAlly || __3 == null ||
                    ValennaRuntime.ModuleKey(BattleHelper.Record) != ValennaBossEncounter.ModuleKey ||
                    __0.GetBuff(ShieldId) == null)
                    return;
                if (__3.IsWeaponDamage || (__0.CurrentBehaviourData?.IsAttackAction == true &&
                    __0.CurrentBehaviourData.IsRunning))
                {
                    bool share = _syncSharedBind != null &&
                        Singleton<ResManager>.Instance.BuffFactory.GetConfig(BindId) != null;
                    ValennaNextRoundBuffs.Queue(__0, __instance, share ? BindId : LocalBindId);
                }
            }
        }

        [HarmonyPatch(typeof(BuffData), nameof(BuffData.TriggerBuff))]
        private static class ApplyBindSpeed
        {
            private static void Postfix(BuffData __instance, BattleRole __0, EBuffTriggerType __1, ref Task __result)
            {
                if (__instance.Id != BindId || _syncSharedBind == null) return;
                if (__1 is not (EBuffTriggerType.Stable or EBuffTriggerType.LayerChanged or EBuffTriggerType.RoundStart) ||
                    __0?.Data?.ExtraSpeed == null || ValennaRuntime.ModuleKey(BattleHelper.Record) != ValennaBossEncounter.ModuleKey) return;
                __result = Sync(__result, __instance, __0);
            }

            private static async Task Sync(Task original, BuffData bind, BattleRole target)
            {
                await original;
                _syncSharedBind(target);
            }
        }
    }
}
