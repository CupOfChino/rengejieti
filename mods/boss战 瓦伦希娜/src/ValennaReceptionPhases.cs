using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game;
using HarmonyLib;
using MOD;

namespace ValennaBattle
{
    internal static partial class ValennaBossBattle
    {
        private const string HalfHealthKey = "valenna.reception.hardfight";
        private const string FinalLockKey = "valenna.reception.lastbreath";
        private static readonly int[][] Disciple = {
            new[] { 885304, 885302, 885305 }, new[] { 885303, 885303, 885305 },
            new[] { 885302, 885302, 885305 }, new[] { 885303, 885302, 885301 }
        };
        private static readonly int[] DiscipleSpecial = { 885304, 885303, 885305 };
        private static readonly int[] DiscipleFourthWithTeacher = { 885303, 885302 };
        private static readonly int[][] Duo = {
            new[] { 885128, 885126, 885121 }, new[] { 885126, 885126, 885121 },
            new[] { 885128, 885127, 885124 }, new[] { 885127, 885127, 885127 }
        };
        private static int[] NextLucioMoves(Encounter state, bool marked)
        {
            bool resting = state.LastSpecialRound == state.LucioRound - 1;
            if (marked && !resting)
            {
                state.LastSpecialRound = state.LucioRound;
                return DiscipleSpecial;
            }
            int index = state.LucioIndex++ % Disciple.Length;
            if (resting && Array.IndexOf(Disciple[index], LucioActions.Deer) >= 0)
                index = state.LucioIndex++ % Disciple.Length;
            return state.Joined && index == 3 ? DiscipleFourthWithTeacher : Disciple[index];
        }

        // 从多行动槽读取当前各来源合计，暂时排除本接待提供者，避免重复计入自身。
        [ThreadStatic] private static bool _readingBaseSlots;
        private static Func<BattleRole, int> _baseCount;
        private static int ReceptionSlots(Encounter state, BattleRole role)
        {
            if (role == null || _readingBaseSlots) return 0;
            if (IsGuide(role)) return 1;
            if (state.Classic)
                return role == state.Boss ? 1 + state.Foes : role == state.OpeningOpponent ? 1 : 0;
            if (!state.Joined)
                return role == state.Lucio ? 1 + state.Foes : role == state.OpeningOpponent ? 1 : 0;
            if (role == state.Lucio) return state.LucioBonusAtJoin;
            if (role == state.Boss) return state.FatherBonusSlots;
            return (role == state.OpeningOpponent ? 1 : 0) + (role == state.FatherSlotRecipient ? 1 : 0);
        }

        // 发槽对象在登场时确定。阵亡触发只重新比较父辈一方的补偿。
        private static void CaptureFatherSlots(BattleFightContent fight, Encounter state, bool atEntry)
        {
            _readingBaseSlots = true;
            try
            {
                int BaseSlots(BattleRole actor) => _baseCount?.Invoke(actor) ?? 1;
                var players = fight.Allies.Where(r => IsActiveFoe(r) && !IsGuide(r)).Select(role => (Role: role,
                    Slots: BaseSlots(role) + (role == state.OpeningOpponent ? 1 : 0))).ToList();
                if (atEntry)
                {
                    state.FatherSlotRecipient = players.Where(p=>!p.Role.IsSummonRole && !p.Role.IsNPCSummonRole).OrderBy(p => p.Slots)
                        .ThenByDescending(p => p.Role.Data.Speed).ThenByDescending(p => p.Role.PositionInBattle)
                        .Select(p => p.Role).FirstOrDefault();
                    state.LucioBonusAtJoin = Math.Max(0, 3 - BaseSlots(state.Lucio));
                }
                int enemies = players.Sum(p => p.Slots + (p.Role == state.FatherSlotRecipient ? 1 : 0));
                int friends = fight.CurWaveEnemies.Where(r => IsActiveFoe(r) && !(state.Fallen && r == state.Lucio))
                    .Sum(r => r == state.Lucio ? 3 : BaseSlots(r)) + 2;
                int guideSlots = IsActiveFoe(state.Guide) ? 2 : 0;
                // 先按原流程分配双方槽。入场后再加入向导的固定双槽复核一次，最多补一槽。
                state.FatherBonusSlots = FatherExtraSlots(friends, enemies + (atEntry ? 0 : guideSlots),
                    atEntry ? 0 : state.LastLucioSlots);
                if (atEntry && guideSlots != 0 && friends + state.FatherBonusSlots - 2 < enemies + guideSlots)
                    state.FatherBonusSlots++;
            }
            finally { _readingBaseSlots = false; }
        }

        private static int FatherExtraSlots(int friends, int opponents, int fallenSlots) =>
            2 + (friends >= opponents ? 0 : fallenSlots == 0 ? 1 : (fallenSlots + 1) / 2);

        // 同时存在其他加槽来源时，父辈登场后的三槽仍是绝对槽数。
        [HarmonyPatch]
        private static class FixedDiscipleSlots
        {
            private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                var method = AccessTools.Method("DuoActionSlot.SlotManager:CalcTargetCount");
                if (method != null) yield return method;
            }

            private static void Postfix(BattleRole __0, ref int __result)
            {
                if (IsGuide(__0)) { __result = 2; return; }
                if (!_readingBaseSlots && ValennaBossEncounter.IsLucio(__0) &&
                    FindEncounter() is Encounter state && state.Joined) __result = 3;
            }
        }

        internal static bool DeerResting(BattleFightContent fight, BattleRole owner) =>
            fight != null && Encounters.TryGetValue(fight, out var state) &&
            state.Lucio == owner && state.LastSpecialRound == fight.Round - 1;

        internal static bool FightingAlone(BattleFightContent fight, BattleRole source) =>
            source != null && fight != null && Encounters.TryGetValue(fight, out var state) &&
            state.Lucio == source && !state.Joined;

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.TriggerBuffs), new[] { typeof(EBuffTriggerType), typeof(object[]) })]
        private static class DiscipleReception
        {
            private static void Postfix(BattleRole __instance, EBuffTriggerType __0, ref Task __result)
            {
                if (!ValennaBossEncounter.IsLucio(__instance) || FindEncounter() is not Encounter state) return;
                if (__0 == EBuffTriggerType.BattleStart && !state.Started)
                {
                    state.Started = true;
                    __result = Start(__result, state, __instance, BattleHelper.FightContent);
                }
#if DEP_CURRENT
                else if (__0 == EBuffTriggerType.RoundEnd && !state.Classic && !state.Joined)
                    __result = EnterNextRound.AfterActions(__result, BattleHelper.FightContent, state);
#endif
                else if (__0 == EBuffTriggerType.BeforeRoundStart && !state.Fallen)
                {
                    int round = BattleHelper.FightContent.Round;
                    if (state.LastDiscipleStart == round) return;
                    state.LastDiscipleStart = round;
                    __result = RoundStart(__result, state, __instance, round);
                }
            }

            private static async Task Start(Task original, Encounter state, BattleRole role, BattleFightContent fight)
            {
                await original;
                ValennaBattleScene.PlayOpening(fight);
                _ = ValennaEventAudio.Prepare();
#if DEP_CURRENT
                if (!ReceptionCinema.CastReady)
                    _ = WarmCast(() => !state.Joining && !state.Joined && ReferenceEquals(fight, BattleHelper.FightContent) &&
                        !fight.IsFightOver && !fight.IsGiveUpBattleBreak && !fight.IsRestartBattleBreak,
                        ValennaBossEncounter.BossId, VergiliusRules.Guide);
#else
                _ = WarmCast(() => !state.Joining && !state.Joined && ReferenceEquals(fight, BattleHelper.FightContent) &&
                    !fight.IsFightOver && !fight.IsGiveUpBattleBreak && !fight.IsRestartBattleBreak, ValennaBossEncounter.BossId);
#endif
                await LucioShows.BindSkills(role);
                int max = role.Data.Hp.MaxValue;
#if DEP_CURRENT
                await role.Data.AddHpBottomLimit((max + 1) / 2, HalfHealthKey);
#else
                role.Data.AddHpBottomLimit((max + 1) / 2, HalfHealthKey);
#endif
                int loss = max - (int)(max * 4L / 5);
                state.InitialWound = true;
                try { await role.Data.ChangeAttr(true, new ChangeAttrData(ERoleExtraAttribute.CurrentHp, (-loss).ToString()),
                    playAnim: false, showChangeTip: false); }
                finally { state.InitialWound = false; }
                await GrantReceptionSupport(state);
#if DEP_CURRENT
                if (!state.Joined)
                    await ReceptionCinema.Show("opening", () => ReferenceEquals(fight, BattleHelper.FightContent) &&
                        !fight.IsFightOver && !fight.IsRestartBattleBreak && !fight.IsGiveUpBattleBreak);
                if (ReferenceEquals(fight, BattleHelper.FightContent) && !fight.IsFightOver)
                {
                    foreach (int id in new[] { 885301, 885302, 885121, 885401, 885402, 885303, 885304, 885305 })
                        StrikeAudio.PrepareSkill(id);
                    _ = VergiliusFilm.Prime(fight);
                }
#endif
            }

            private static async Task RoundStart(Task original, Encounter state, BattleRole role, int round)
            {
                await original;
                if (!IsActiveFoe(role) || !ReferenceEquals(state, FindEncounter())) return;
                if (round >= 1 && round <= 3) await LucioGuard.GrantLayers(role, LucioKit.PowerDownBuff, 3);
                if (state.Joined) await LucioGuard.GrantLayers(role, LucioGuard.SupportBuff, 1);
            }
        }

        internal static async Task<bool> WarmCast(Func<bool> current, params int[] ids)
        {
            try
            {
                await new UnityEngine.WaitForEndOfFrame();
#if DEP_CURRENT
                var resources = Singleton<ResManager>.Instance.Data;
#else
                var resources = Singleton<ResManager>.Instance;
#endif
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (int id in ids)
                {
                    if (!current()) return false;
                    var npc = resources.CharaFactory.Find(id);
                    var model = npc == null ? null : resources.RoleModelFactory.Find(npc.RoleModeName);
                    if (model?.AnimationList == null) return false;
                    foreach (var anim in model.AnimationList)
                    foreach (var frame in anim.SpriteDatas)
                    {
                        if (!current()) return false;
                        var image = frame?.AnimSprite;
                        if (image == null || string.IsNullOrEmpty(image.Key) || !seen.Add(image.Key)) continue;
                        await image.GetRes(null);
                        await new UnityEngine.WaitForEndOfFrame();
                    }
                }
                return current();
            }
            catch (Exception error)
            {
                ValennaPlugin.Instance.Warn($"接待模型预加载未完成。{error.Message}");
                return false;
            }
        }

#if DEP_CURRENT
        // 直接失去生命走 _ChangeAttr，原生伤害交给锁血和护盾结算后的实际扣血通知。
        // 两条路径互斥，且在框架记录本次伤害之后才获得坚守。
        private static readonly System.Threading.AsyncLocal<RoleData> DamageRecipient = new();

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.SetDamage))]
        private static class FatherDamageScope
        {
            private static void Prefix(BattleRole __instance, out RoleData __state)
            {
                __state = DamageRecipient.Value;
                if (ValennaBossEncounter.IsValencinaId(__instance.Data?.ConfigId))
                    DamageRecipient.Value = __instance.Data;
            }
            private static void Finalizer(RoleData __state) => DamageRecipient.Value = __state;
        }

        [HarmonyPatch(typeof(BattleRuntimeRuleDispatcher), nameof(BattleRuntimeRuleDispatcher.NotifyActualHpDamage))]
        private static class FatherDamage
        {
            private static void Postfix(BattleRole __1, int __2, ref Task __result)
            {
                if (__2 > 0 && ValennaBossEncounter.IsValencinaId(__1?.Data?.ConfigId))
                    __result = TrackLoss(__result, __1.Data, __2);
            }
        }

        private static async Task TrackLoss(Task previous, RoleData data, int loss)
        {
            await previous;
            if (loss <= 0 || !BattleHelper.IsInBattle || BattleHelper.GameOptionIsBreak ||
                FindEncounter() is not Encounter state || state.InitialWound || state.Boss?.Data != data ||
                data.Hp.Value <= 0 || state.Boss.GetTraitData(state.Classic ? 885228 : 885202) == null ||
                !state.FatherLoss.Crossed(BattleHelper.FightContent.Round, loss)) return;
            await BusCombat.BattleStatus.Grant(state.Boss, state.Boss, BusCombat.BattleStatus.SteadfastId);
        }
#endif

        // 原版 HpBottomLimit 在生命值写入时生效，涵盖护甲结算后的伤害、持续伤害和直接扣血。
        [HarmonyPatch(typeof(RoleData), nameof(RoleData._ChangeAttr))]
        private static class HalfHealth
        {
            private static void Prefix(RoleData __instance, out int __state) =>
                __state = __instance.ConfigId is ValennaBossEncounter.LucioBossId or ValennaBossEncounter.BossId or ValennaBossEncounter.ClassicBossId
                    ? __instance.Hp?.Value ?? 0 : 0;
            private static void Postfix(RoleData __instance, ChangeAttrData __1, int __state, ref Task __result)
            {
                if (__instance.ConfigId is not (ValennaBossEncounter.LucioBossId or ValennaBossEncounter.BossId or ValennaBossEncounter.ClassicBossId) || __1 == null) return;
                // 正式版构造单条扣血时也写入 RoleExAttrs，单数字段可能保持默认值。
                bool hpChanged = __1.RoleExAttr?.Type == ERoleExtraAttribute.CurrentHp;
#if DEP_CURRENT
                hpChanged |= __1.RoleExAttrs?.Exists(item => item?.Type == ERoleExtraAttribute.CurrentHp) == true;
#endif
                if (hpChanged) __result = Observe(__result, __instance, __state);
            }
            private static async Task Observe(Task original, RoleData data, int before)
            {
                await original;
                var state = FindEncounter();
                int loss = before - data.Hp.Value;
#if DEP_CURRENT
                if (state?.Boss?.Data == data && loss > 0 && DamageRecipient.Value != data)
                    await TrackLoss(Task.CompletedTask, data, loss);
#endif
                if (state?.Lucio?.Data == data && !state.InitialWound && loss > 20)
                    state.LucioGuardRound = BattleHelper.FightContent.Round;
                if (state?.Lucio?.Data == data && !state.Joined && state.PendingRound < 0 &&
                    ReachedHalfHealth(data))
                {
                    state.PendingRound = BattleHelper.FightContent.Round;
                    ValennaPlugin.Instance.Report("苦战：卢西奥达到半血，瓦伦希娜将在下一回合登场。");
                }
            }
        }

        private static bool ReachedHalfHealth(RoleData data)
        {
            var limit = data?.HpBottomLimit;
            if (limit == null) return false;
#if DEP_CURRENT
            // 正式版允许多个锁血来源并存。这里只认本次接待设置的半血值。
            if (limit.SourceValues != null && limit.SourceValues.TryGetValue(HalfHealthKey, out int own))
                return own > 0 && data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentHp) <= own;
#endif
            return limit.SourceKey == HalfHealthKey && data.Hp.Value <= limit.BottomValue;
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.OnHit))]
        private static class ReceptionHit
        {
            private static void Postfix(BattleRole __instance, BattleRole __0, DamageAdditionalData __3, ref Task __result, bool __runOriginal)
            {
                if (__runOriginal && ValennaBossEncounter.IsBoss(__instance) && __0?.IsAlly == true && __3?.SourceType != EDamageSourceType.Buff)
                    __result = WakeAfterHit(__result, __instance);
            }
            private static async Task WakeAfterHit(Task original, BattleRole boss)
            {
                await original;
                if (IsActiveFoe(boss)) await AwakenHeart(boss);
            }
        }

        [HarmonyPatch(typeof(BattleFightContent), nameof(BattleFightContent.EnterPhase))]
        private static class EnterNextRound
        {
            private static bool Prefix(BattleFightContent __instance, EFightPhase __0, ref Task __result)
            {
                if (__0 != EFightPhase.PreprepareStage || !Encounters.TryGetValue(__instance, out var state)) return true;
                state.PlannedActions.Clear();
                state.Released.Clear();
                state.Pulled.Clear();
                state.ReleaseCount = 0;
                state.SeenPlayerActions.Clear();
                state.SlotTargets.Clear();
                if (state.Joined)
                {
                    if (state.Finishing)
                    {
                        __result = Task.CompletedTask;
                        return false;
                    }
                    if (FinaleDue(__instance, state))
                    {
                        ValennaPlugin.Instance.Report("终局：瓦伦希娜生命降至 1，回合结束后进入片尾。");
                        state.Finishing = true;
                        __result = FinishReception(__instance, state);
                        return false;
                    }
                    if (state.Fallen && !state.HuntActive && __instance.Round >= state.HuntRound &&
                        !__instance.IsFightOver && IsActiveFoe(state.Boss))
                        ValennaEventAudio.PlayTransition(true, () => state.Boss);
                    return true;
                }
#if DEP_CURRENT
                // 批量结算可能到帧末才写回体力。在进入新回合、发槽排招前再核对一次。
                if (state.PendingRound < 0 && state.Started && __instance.Round > 1 && ReachedHalfHealth(state.Lucio?.Data))
                    state.PendingRound = __instance.Round - 1;
#endif
                if (state.PendingRound < 0 || __instance.Round <= state.PendingRound) return true;
#if DEP_CURRENT
                if (!CoreHelper.IsServerOrSingle || !IsCurrent(__instance, state)) return true;
#endif
                if (state.Joining) { __result = state.JoinTask; return false; }
                state.Joining = true;
                __result = state.JoinTask = JoinAndPrepare(__instance, state);
                return false;
            }

            private static bool FinaleDue(BattleFightContent fight, Encounter state) =>
                !state.Classic && state.Fallen && IsCurrent(fight, state) &&
                fight.CurrentResult == EFightResult.None && IsActiveFoe(state.Boss) &&
                state.Boss.Data.GetRoleExtraAttrValue(ERoleExtraAttribute.CurrentHp) <= 1;

            private static async Task FinishReception(BattleFightContent fight, Encounter state)
            {
                try
                {
#if DEP_CURRENT
                    BattleFightContent.ServerSetBattleCurrentPhase(fight.Key, EFightPhase.ResultStage);
                    BattleFightContent.ServerSetBattleCurrentResult(fight.Key, EFightResult.HeroWin);
#else
                    fight.CurrentPhase = EFightPhase.ResultStage;
                    fight.CurrentResult = EFightResult.HeroWin;
#endif
                    await fight.CheckFightOver();
#if DEP_CURRENT
                    var record = BattleHelper.Record;
                    if (fight.IsFightOver && fight.CurrentResult == EFightResult.HeroWin &&
                        !BattleHelper.GameOptionIsBreak && record != null &&
                        ValennaRuntime.ModuleKey(record) == ValennaBossEncounter.ModuleKey)
                    {
                        ValennaPlugin.Instance.Report("终局片尾前移到退出战斗前。");
                        ValennaBossEncounter.MarkFinalePlayed(record);
                        await ReceptionCinema.Show("finale",
                            () => ReferenceEquals(BattleHelper.Record, record));
                    }
#endif
                }
                catch (Exception error)
                {
                    state.Finishing = false;
                    ValennaPlugin.Instance.Warn($"拇指父辈终局触发失败：{error}");
                }
            }

            private static bool IsCurrent(BattleFightContent fight, Encounter state) =>
                !fight.IsFightOver && !fight.IsRestartBattleBreak && !fight.IsGiveUpBattleBreak &&
                ReferenceEquals(BattleHelper.FightContent, fight) &&
                Encounters.TryGetValue(fight, out var current) && ReferenceEquals(current, state);

#if DEP_CURRENT
            // AddRoleToCurrentWaveEnemies 只登记敌方列表。SetRole 会按角色的 BattleRecordKey 查房间。
            // 这个原生方法仅登记战斗归属及同步字段，不会把父辈加入召唤物列表。
            private static readonly System.Reflection.MethodInfo AttachRole = AccessTools.Method(
                typeof(BattleFightContent), "TryAttachSummonRoleToBattleOnAuthority",
                new[] { typeof(BattleRole), typeof(string) });

            private static void BindToBattle(BattleFightContent fight, BattleNpcRole boss)
            {
                if (string.IsNullOrEmpty(fight.Key) || fight.Room == null ||
                    !ReferenceEquals(CoreHelper.GetFightContent(fight.Key), fight) ||
                    !CoreHelper.NpcRoleInfos.TryGetValue(boss.Key, out var registered) || !ReferenceEquals(registered, boss))
                    throw new InvalidOperationException("当前战斗或增援角色未登记。");
                if (boss.BattleRecordKey != fight.Key &&
                    AttachRole?.Invoke(fight, new object[] { boss, "ValennaReception" }) is not true)
                    throw new InvalidOperationException("无法为拇指父辈登记战斗归属。");
                if (!ReferenceEquals(CoreHelper.GetFightContentRoom(boss.Key), fight.Room))
                    throw new InvalidOperationException("拇指父辈的战斗房间与接待不一致。");
            }

            private static async Task<BattleNpcRole> PlaceReinforcement(BattleFightContent fight, Encounter state)
            {
                var boss = state.ArrivingBoss;
                if (boss == null)
                {
                    await fight.Room.AddBattleNpc(ValennaBossEncounter.BossId, npc => boss = npc);
                    if (!IsCurrent(fight, state)) return null;
                    state.ArrivingBoss = boss ?? throw new InvalidOperationException("未创建拇指父辈。");
                }
                BindToBattle(fight, boss);
                if (boss.Model == null || boss.Model.MapModel == null)
                    throw new InvalidOperationException("拇指父辈的摆位模型尚未就绪。");
                int first = BattleFightContent.MAX_ONE_SIDE_ROLE_COUNT;
                if (!fight.CurWaveEnemies.Contains(boss))
                {
                    int pos = Enumerable.Range(first, first).First(p => !fight.CurWaveEnemies.Any(r => r.PositionInBattle == p));
                    await boss.Model.MapModel.SetActive(active: false);
                    if (!IsCurrent(fight, state)) return null;
                    await fight.AddRoleToCurrentWaveEnemies(boss, pos, isTempRole: true);
                }
                else
                {
                    // 上次若在写入波次之后、摆位完成之前取消，复用同一名增援。
                    if (fight.Room.RoomEntity is MOD_Entity_BattleRoom arena)
                        await arena.SetRole(boss.Model, false, boss.PositionInBattle - first, fight.CurWaveEnemies.Count);
                    else if (fight.Room.RoomEntity is MOD_Entity_ExploreRoom room)
                        await room.SetRole(boss, false, boss.PositionInBattle - first, fight.CurWaveEnemies.Count);
                    if (!IsCurrent(fight, state)) return null;
                    await fight.UpdateEnemiesPos();
                    if (!IsCurrent(fight, state)) return null;
                    await fight.TriggerEnemyAddedInBattle(boss);
                }
                return IsCurrent(fight, state) ? boss : null;
            }
#endif

#if DEP_CURRENT
            // 全部行动结束先播破窗。只在下一轮准备时登记两个角色，补播也复用同一个任务。
            internal static async Task AfterActions(Task prior, BattleFightContent fight, Encounter state)
            {
                await prior;
                if (state.PendingRound < 0 || state.Joined || !IsCurrent(fight, state)) return;
                await (state.ArrivalFilm ??= ReceptionCinema.Show("arrival", () => IsCurrent(fight, state)));
            }
#endif
            private static async Task JoinAndPrepare(BattleFightContent fight, Encounter state)
            {
                try
                {
#if DEP_CURRENT
                    await AfterActions(Task.CompletedTask, fight, state);
                    if (!IsCurrent(fight, state)) return;
#endif
                    ValennaEventAudio.PlayTransition(false, () => state.Boss);
                    await Join(fight, state);
                }
                catch (Exception error)
                {
                    if (!IsCurrent(fight, state)) return;
                    // 不让同一轮再次拦截，也不让已取消的 JoinTask 阻塞后续每一轮。
                    state.PendingRound = fight.Round;
                    ValennaPlugin.Instance.Warn($"苦战：第 {fight.Round} 回合增援异常，已加入={state.Joined}，恢复回合准备。{error}");
                }
                finally { state.Joining = false; }
                if (IsCurrent(fight, state)) await fight.EnterPhase(EFightPhase.PreprepareStage);
            }

            private static async Task Join(BattleFightContent fight, Encounter state)
            {
#if DEP_CURRENT
                var boss = await PlaceReinforcement(fight, state);
                if (boss == null) return;
#else
                int pos = Enumerable.Range(BattleFightContent.MAX_ONE_SIDE_ROLE_COUNT, BattleFightContent.MAX_ONE_SIDE_ROLE_COUNT)
                    .First(p => !fight.CurWaveEnemies.Any(r => r.PositionInBattle == p));
                BattleNpcRole boss = null;
                await BattleHelper.WorldContent.CurrentActiveRoom.AddBattleNpc(ValennaBossEncounter.BossId, npc => boss = npc);
                if (boss == null) throw new InvalidOperationException("拇指父辈角色表未能创建战斗角色。");
                // 原生增援将新建 NPC 记入 TmpEnemies，以便重开或离场时回收地图模型。
                if (boss.Model?.MapModel != null) await boss.Model.MapModel.SetActive(active: false);
                await fight.AddRoleToCurrentWaveEnemies(boss, pos, isTempRole: true);
#endif
                if (!fight.CurWaveEnemies.Contains(boss)) throw new InvalidOperationException("拇指父辈未能加入当前战场。");
#if DEP_CURRENT
                state.Boss = boss;
                await PlaceGuide(fight,state);
                if (!IsCurrent(fight,state)) return;
                state.ArrivingBoss = null;
#endif
                state.Boss = boss;
                state.Joined = true;
#if DEP_CURRENT
                if (!state.Classic) await boss.Data.AddHpBottomLimit(1, FinalLockKey);
#else
                if (!state.Classic) boss.Data.AddHpBottomLimit(1);
#endif
                CaptureFatherSlots(fight, state, atEntry: true);
                ValennaReceptionMusic.Join(fight);
#if DEP_CURRENT
                await state.Lucio.Data.RemoveHpBottomLimit(HalfHealthKey);
                if (!IsCurrent(fight, state)) return;
#else
                state.Lucio.Data.RemoveHpBottomLimit();
#endif
                // 原生增援只把新角色移到多人阵型。原有卢西奥也要从单人锚点移到同一套阵型。
                int index = state.Lucio.PositionInBattle - BattleFightContent.MAX_ONE_SIDE_ROLE_COUNT;
                if (fight.Room.RoomEntity is MOD_Entity_BattleRoom arena)
#if DEP_CURRENT
                    await arena.SetRole(state.Lucio.Model, false, index, fight.CurWaveEnemies.Count);
#else
                    await arena.SetRole(state.Lucio, false, index, fight.CurWaveEnemies.Count);
#endif
                else if (fight.Room.RoomEntity is MOD_Entity_ExploreRoom room)
                    await room.SetRole(state.Lucio, false, index, fight.CurWaveEnemies.Count);
                if (!IsCurrent(fight, state)) return;
                await boss.TriggerBuffs(EBuffTriggerType.BeforeBattleStart);
                if (!IsCurrent(fight, state)) return;
                await boss.TriggerBuffs(EBuffTriggerType.BattleStart);
                if (!IsCurrent(fight, state)) return;
                await boss.OnBattleFirstRound();
                if (!IsCurrent(fight, state)) return;
                await LucioGuard.GrantLayers(state.Lucio, LucioGuard.ProtectionBuff, 2);
#if DEP_CURRENT
                await GiveBloodScreen(fight,state);
#endif
                ValennaPlugin.Instance.Report($"苦战：第 {fight.Round} 回合瓦伦希娜已加入接待，卢西奥半血锁解除。");
            }
        }

        private static Task AwakenHeart(BattleRole boss)
        {
            var state = FindEncounter();
            return state?.Boss == boss ? state.HeartActivation ??= InstallHeart(boss) : Task.CompletedTask;
        }

        private static async Task InstallHeart(BattleRole boss)
        {
            if (boss.GetTraitData(StrikeProfiles.HeartTraitId) != null) return;
            await boss.AddTrait(StrikeProfiles.HeartTraitId, showChangeInfo: false, isInitTrait: true);
            var heart = boss.GetTraitData(StrikeProfiles.HeartTraitId);
            if (heart == null) return;
            heart.CurrentState = ETraitState.Wake;
            ValennaHeart.RefreshSpeed(boss.Data, heart);
            #if DEP_CURRENT
            var guide = FindEncounter()?.Guide;
            if (IsActiveFoe(guide)) await AddSupport(guide,VergiliusRules.Heart,1);
#endif
            await ValennaPlugin.BattleSetup.ShowHeart(boss);
        }

        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.SetLiftState))]
        private static class DiscipleDefeated
        {
            private static void Prefix(BattleRole __instance, ELifeState __0, out int __state)
            {
                __state = __0 == ELifeState.Death && ValennaBossEncounter.IsLucio(__instance) && !__instance.IsDeath
                    ? Math.Max(1, _actualSlotCount?.Invoke(__instance) ?? 3) : 0;
            }
            private static void Postfix(BattleRole __instance, int __state, ref Task __result)
            {
                if (__state > 0) __result = Resolve(__result, __instance, __state);
            }
            private static async Task Resolve(Task original, BattleRole lucio, int slots)
            {
                await original;
                var state = FindEncounter();
                if (!lucio.IsDeath || state == null || state.Lucio != lucio || !state.Joined || state.Fallen) return;
                state.Fallen = true;
                state.LastLucioSlots = slots;
                state.HuntRound = BattleHelper.FightContent.Round + 1;
                if (IsActiveFoe(state.Boss)) CaptureFatherSlots(BattleHelper.FightContent, state, atEntry: false);
                if (IsActiveFoe(state.Boss)) await AwakenHeart(state.Boss);
            }
        }
        internal static async Task StartHuntIfDue(BattleRole boss)
        {
            if (!ValennaBossEncounter.IsBoss(boss)) return;
            var fight = BattleHelper.FightContent;
            if (!Encounters.TryGetValue(fight, out var state) || state.Boss != boss || !state.Fallen ||
                state.HuntActive || fight.Round < state.HuntRound || fight.IsFightOver || !IsActiveFoe(boss)) return;
            state.HuntActive = true;
            await boss.AddTrait(StrikeProfiles.HuntTraitId, showChangeInfo: false, isInitTrait: true);
            if (ReferenceEquals(fight, BattleHelper.FightContent)) await ValennaHunt.BattleStart(boss);
        }

        private static Func<BattleRole, int> _actualSlotCount;
    }
}
