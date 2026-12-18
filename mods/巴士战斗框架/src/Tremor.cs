using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using HarmonyLib;
using MOD;
using UnityEngine;
using UnityEngine.UI;

namespace BusCombat
{
    public static class Tremor
    {
        // 由调用方提供状态图标，大小、错位、挤压和消隐与沉沦、破裂共用。
        public static void ShowStatusLoss(BattleRole target, Sprite icon, int amount) =>
            TremorBurstDisplay.ShowStatusLoss(target, icon, amount);
        private const int EnhancedBurstLayers = 5;
        private const int MaxExtraBurstCost = 3;

        private static readonly AsyncLocal<BuffData> InternalGrant = new AsyncLocal<BuffData>();
        private static readonly AsyncLocal<BurstRun> CurrentBurst = new();

        // 同一刀只提交一次音效。各目标保留每一次实际引爆的数值，最后一个目标结算时一起起字。
        public sealed class BurstFeedback : IBurstFeedback
        {
            private readonly BattleFightContent _fight = BattleHelper.FightContent;
            private readonly BattleRole _source;
            private readonly HashSet<BattleRole> _pending;
            private readonly List<(BattleRole Target, int Increase, int? Scorch)> _rows = new();

            public bool Complete => _pending.Count == 0;

            public BurstFeedback(BattleRole source, IEnumerable<BattleRole> targets)
            {
                _source = source;
                _pending = new HashSet<BattleRole>(targets);
            }

            bool IBurstFeedback.Expects(BattleRole target) => Expects(target);
            bool IBurstFeedback.DeferNumbers => false;
            void IBurstFeedback.Add(BattleRole target, int increase, int? scorch) => Add(target, increase, scorch);
            internal bool Expects(BattleRole target) => _pending.Contains(target);


            internal void Add(BattleRole target, int increase, int? scorch)
            {
                if (_pending.Contains(target)) _rows.Add((target, increase, scorch));
            }

            public void FinishTarget(BattleRole target)
            {
                if (!_pending.Remove(target) || !Complete || _rows.Count == 0 ||
                    !ReferenceEquals(_fight, BattleHelper.FightContent) || !BattleHelper.IsInBattle ||
                    _fight.IsRestartBattleBreak || _fight.IsGiveUpBattleBreak) return;
                if (_rows.Count == 0) return;
                float start = Time.unscaledTime;
                BurstArt.Play(_source, _rows.Count);
                foreach (var targetRows in _rows.GroupBy(row => row.Target))
                {
                    TremorBurstDisplay display = null;
                    foreach (var row in targetRows)
                        display = TremorBurstDisplay.Show(row.Target, row.Increase, row.Scorch, start);
                    if (display != null) display.RefreshNumbers();
                }
            }
        }

        private sealed class BurstRun
        {
            internal BattleRole Source, Target;
            internal IBurstContact Contact;
            internal StatusSet Set;
            internal IBurstFeedback Feedback;
            internal bool LastAttempt;
            internal bool Empowered;
            internal bool Matches(BattleRole source, BattleRole target) => Source == source && Target == target;
        }
        private static readonly ConditionalWeakTable<StatusSet, ConditionalWeakTable<BattleFightContent, StunMeters>>
            MeterSets = new();
        private static ConditionalWeakTable<BattleFightContent, StunMeters> MetersFor(StatusSet set) =>
            MeterSets.GetOrCreateValue(set);
        private static ConditionalWeakTable<BattleFightContent, StunMeters> Meters => MetersFor(StatusSet.Standard);

        private sealed class StunMeters
        {
            internal readonly Dictionary<BattleRole, StunMeter> Values = new Dictionary<BattleRole, StunMeter>();
            internal readonly Dictionary<BattleRole, (BuffData Status, int Round)> Stuns =
                new Dictionary<BattleRole, (BuffData Status, int Round)>();
        }

        private sealed class StunMeter
        {
            internal int Value;
            internal int StartingWillpower;
            internal bool StunPending;
        }

        public static Task BurstBatch(BattleRole source, BattleRole target, int attempts, IBurstContact contact = null,
            BurstFeedback feedback = null, bool empowered = false) =>
            BurstBatch(StatusSet.Standard, source, target, attempts, contact, feedback, empowered);

        public static async Task BurstBatch(StatusSet set, BattleRole source, BattleRole target, int attempts,
            IBurstContact contact = null, IBurstFeedback feedback = null, bool empowered = false)
        {
            if (target == null) return;
            if (attempts <= 0 || !Active(target)) { feedback?.FinishTarget(target); return; }
            if (feedback?.Expects(target) != true) feedback = set.Feedback(source, target);
            var previous = CurrentBurst.Value;
            var run = new BurstRun
            {
                Set = set, Source = source, Target = target, Contact = contact, Feedback = feedback, Empowered = empowered
            };
            CurrentBurst.Value = run;
            try
            {
                for (int i = 0; i < attempts && BattleStatus.CanHit(target); i++)
                {
#if DEP_CURRENT
                    if (!Active(target) || CountLayersFor(target, set) == 0 || target.Data.HaveImmunizationBuff(set.Burst)) break;
#else
                    if (!Active(target) || CountLayersFor(target, set) == 0 || target.HaveImmunizationBuff(set.Burst)) break;
#endif
                    run.LastAttempt = i + 1 == attempts;
                    await target.AddBuff(source, set.Burst);
                }
            }
            finally
            {
                CurrentBurst.Value = previous;
                feedback.FinishTarget(target);
            }
        }


        private static bool Active(BattleRole target) => BattleStatus.CanHit(target) && BattleHelper.IsInBattle &&
            BattleHelper.FightContent is { IsRestartBattleBreak: false, IsGiveUpBattleBreak: false };

        public static Task ConvertToScorch(BattleRole source, BattleRole target) =>
            Active(target) && BattleStatus.Layers(target, BattleStatus.TremorId) > 0
#if DEP_CURRENT
                ? ApplyById(source, target, BattleStatus.ScorchTremorId, true, null, true)
#else
                ? Apply(source, target, Singleton<ResManager>.Instance.BuffFactory.GetData(BattleStatus.ScorchTremorId), true, null, true)
#endif
                : Task.CompletedTask;

        public static bool IsStaggered(BattleRole target) => BattleStatus.Layers(target, BattleStatus.StunnedId) > 0;

        public static int Threshold(BattleRole target) =>
            target?.Data == null ? 0 : Math.Max(1, target.Data.GetAttributeValue(EHeroAttribute.POW));

        public static int Stagger(BattleRole target)
        {
            if (target == null || BattleHelper.FightContent is not BattleFightContent battle ||
                !Meters.TryGetValue(battle, out var fight)) return 0;
            if (fight.Stuns.TryGetValue(target, out var stun) &&
                ReferenceEquals(target.GetBuff(BattleStatus.StunnedId), stun.Status)) return Threshold(target);
            return fight.Values.TryGetValue(target, out var meter) ? meter.Value : 0;
        }

        public static async Task<int> AddStagger(BattleRole source, BattleRole target, int amount)
        {
            if (amount <= 0 || !Active(target)) return 0;
            var battle = BattleHelper.FightContent;
            var fight = Meters.GetValue(battle, _ => new StunMeters());
            int applied = Accumulate(fight, target, amount, Threshold(target), false, out bool full);
            if (applied > 0) TremorBurstDisplay.ShowStagger(target, applied);
            if (full) await ApplyStun(fight, source, target, battle);
            return applied;
        }

        public static async Task<bool> StaggerNow(BattleRole source, BattleRole target)
        {
            if (!Active(target) || target.GetBuff(BattleStatus.StunnedId) != null ||
#if DEP_CURRENT
                target.Data.HaveImmunizationBuff(BattleStatus.StunnedId)) return false;
#else
                target.HaveImmunizationBuff(BattleStatus.StunnedId)) return false;
#endif
            await AddStagger(source, target, Threshold(target));
            return IsStaggered(target);
        }

        public static bool IsScorching(BattleRole role) =>
            BattleStatus.Layers(role, BattleStatus.ScorchTremorId) > 0;

        public static int CountLayers(BattleRole role) => CountLayersFor(role, StatusSet.Standard);

        public static int CountLayersFor(BattleRole role, StatusSet set)
        {
            if (role?.Data?.BuffList == null) return 0;
            BuffData count = role.GetBuff(set.Scorch) ?? role.GetBuff(set.Tremor);
            return count == null || count.DisableBuff ? 0 : Math.Max(0, count.CurLayer);
        }

        internal static async Task RoundEnd(BattleRole role, StatusSet set)
        {
            BuffData tremor = role.GetBuff(set.Scorch) ?? role.GetBuff(set.Tremor);
            if (tremor != null && tremor.CurLayer > 0)
                await tremor.ChangeLayer(role, -1);
            await ClearBurstStun(role, false, set);
        }

        internal static async Task ClearBurstStun(BattleRole role, bool endOfBattle, StatusSet set)
        {
            BattleFightContent battle = BattleHelper.FightContent;
            if (battle == null || !MetersFor(set).TryGetValue(battle, out StunMeters fight) ||
                !fight.Stuns.TryGetValue(role, out var stun) || (!endOfBattle && battle.Round < stun.Round))
                return;

            fight.Stuns.Remove(role);
            if (!role.IsDeath && ReferenceEquals(role.GetBuff(BattleStatus.StunnedId), stun.Status))
                await role.RemoveBuff(BattleStatus.StunnedId, showChangeTip: false);
        }

        public static float StunProgress(BattleFightContent battle, BattleRole target) =>
            StunProgressFor(battle, target, StatusSet.Standard);

        public static float StunProgressFor(BattleFightContent battle, BattleRole target, StatusSet set)
        {
            if (battle == null || target == null || !MetersFor(set).TryGetValue(battle, out StunMeters fight)) return 0f;
            if (fight.Stuns.TryGetValue(target, out var stun) &&
                ReferenceEquals(target.GetBuff(BattleStatus.StunnedId), stun.Status)) return 1f;
            if (!fight.Values.TryGetValue(target, out StunMeter meter)) return 0f;
            int threshold = meter.StartingWillpower > 0 ? meter.StartingWillpower :
                Math.Max(1, target.Data.GetAttributeValue(EHeroAttribute.POW));
            return Mathf.Clamp01((float)meter.Value / threshold);
        }

        private static int Accumulate(StunMeters fight, BattleRole target, int gain, int willpower,
            bool holdThreshold, out bool full, StatusSet set = null)
        {
            full = false;
            if (set == null || set == StatusSet.Standard) gain = BusProfile.Impact(target, BattleStatus.TremorId, gain);
            if (gain <= 0 || target.IsDeath || target.GetBuff(BattleStatus.StunnedId) != null) return 0;
            if (!fight.Values.TryGetValue(target, out StunMeter meter))
            {
                if (willpower <= 0) return 0;
                meter = new StunMeter { StartingWillpower = holdThreshold ? willpower : 0 };
                fight.Values.Add(target, meter);
            }
            if (meter.StunPending) return 0;

            int threshold = meter.StartingWillpower > 0 ? meter.StartingWillpower : Math.Max(1, willpower);
            int applied = Math.Min(gain, Math.Max(0, threshold - meter.Value));
            meter.Value += applied;
            full = meter.Value >= threshold;
            meter.StunPending = full;
            return applied;
        }

        private static async Task ApplyStun(StunMeters fight, BattleRole source, BattleRole target,
            BattleFightContent battle, StatusSet set = null)
        {
            try
            {
                if (target.IsDeath || target.GetBuff(BattleStatus.StunnedId) != null) return;
#if DEP_CURRENT
                BuffData stun = await Singleton<ResManager>.Instance.BuffFactory.GetData(BattleStatus.StunnedId);
#else
                BuffData stun = Singleton<ResManager>.Instance.BuffFactory.GetData(BattleStatus.StunnedId);
#endif
                if (stun?.Config == null) return;
#if DEP_CURRENT
                await target.AddBuff(source, BattleStatus.StunnedId);
                stun = target.GetBuff(BattleStatus.StunnedId);
                if (stun != null)
#else
                await target.AddBuff(source, stun);
                if (ReferenceEquals(target.GetBuff(BattleStatus.StunnedId), stun))
#endif
                {
                    fight.Stuns[target] = (stun, battle.Round + 1);
                    (set ?? StatusSet.Standard).TrackStun(target, stun);
                }
            }
            finally { fight.Values.Remove(target); }
        }

        private static async Task Burst(BattleRole source, BattleRole target, StunMeters fight, StatusSet set)
        {
            BuffData scorch = target.GetBuff(set.Scorch);
            BuffData tremor = scorch ?? target.GetBuff(set.Tremor);
            if (tremor == null || tremor.CurLayer <= 0 || tremor.DisableBuff || target.IsDeath) return;

            var run = CurrentBurst.Value;
            if (run?.Set != set) run = null;
            var contact = run?.Matches(source, target) == true ? run.Contact : null;
            bool immediate = contact != null && contact.Actor == source;
            bool empowered = run?.Empowered == true && run.Matches(source, target);
            int layers = tremor.CurLayer;
            int extraCost = BurstExtraCost(layers);
            bool enhanced = extraCost > 0;
            BuffData burn = scorch == null ? null : target.GetBuff(BattleStatus.BurnId);
            int burning = Math.Max(0, burn?.CurLayer ?? 0);
            BattleFightContent battle = BattleHelper.FightContent;
            int threshold = set == StatusSet.Standard ? Threshold(target) :
                Math.Max(0, target.Data.GetAttributeValue(EHeroAttribute.POW));
            int gain = BurstStaggerGain(layers, threshold, enhanced);
            if (empowered) gain = (int)Math.Min(int.MaxValue, gain * 2L);
            int increase = Accumulate(fight, target, gain, threshold, false, out bool full, set);
            if (full) await ApplyStun(fight, source, target, battle, set);
            set.RewardBurst(source);

            await tremor.ChangeLayer(target, -1 - extraCost);
            if (burning > 0 && ReferenceEquals(target.GetBuff(BattleStatus.BurnId), burn))
                await burn.ChangeLayer(target, -1);

            if (scorch == null || target.IsDeath)
            {
                PresentBurst(set, source, target, increase, scorch == null ? null : 0);
                return;
            }

            int damage = ScorchBurstDamage(layers, burning, enhanced);
            if (empowered) damage = (int)Math.Min(int.MaxValue, damage * 2L);
            if (damage <= 0)
            {
                PresentBurst(set, source, target, increase, 0);
                return;
            }
            var fire = new DamageData { DamageType = EDamageType.Explosion, Value = damage.ToString() };
            var additional = set.ScorchHit(run?.Matches(source, target) == true ? run.Feedback : null);
            additional.SourceType = EDamageSourceType.Buff;
            additional.EnableChangeDamageValue = true;
#if DEP_CURRENT
            int result = Math.Max(0, await BattleHelper.CalculationDamage(fire, source, target, additional));
#else
            int result = Math.Max(0, BattleHelper.CalculationDamage(fire, source, target, additional));
#endif
            PresentBurst(set, source, target, increase, set.PreviewDamage(target, result, fire, additional));
            var hit = new RoleHitData(fire, additional, result, 0, false) { Attacker = source, Target = target };
            Task applied = target.SetDamage((uint)result, hitData: hit);
            if (result > 0 && immediate)
                await contact.CreditKill(applied, target);
            else await applied;
        }

        private static void PresentBurst(StatusSet set, BattleRole source, BattleRole target, int increase, int? scorchDamage)
        {
            var run = CurrentBurst.Value;
            if (run?.Set == set && run.Matches(source, target))
            {
                run.Feedback.Add(target, increase, scorchDamage);
                if (run.LastAttempt && !run.Feedback.DeferNumbers) run.Feedback.FinishTarget(target);
                return;
            }
            var feedback = set.Feedback(source, target);
            feedback.Add(target, increase, scorchDamage);
            feedback.FinishTarget(target);
        }

        private static int BurstExtraCost(int layers) =>
            layers >= EnhancedBurstLayers ? Math.Min(layers / 3, MaxExtraBurstCost) : 0;

        private static int BurstStaggerGain(int layers, int willpower, bool enhanced)
        {
            if (willpower <= 0) return 0;
            long gain = ((long)layers + 1) / 2;
            if (enhanced) gain = (5 * gain + 3) / 4;
            return (int)Math.Min(gain, Math.Max(1, willpower / 3));
        }

        private static int ScorchBurstDamage(int layers, int burning, bool enhanced)
        {
            long total = (long)layers + burning;
            long damage = enhanced ? total * 5 / 8 : total / 2;
            return (int)Math.Min(damage, int.MaxValue);
        }

#if DEP_CURRENT
        internal static async Task Apply(BattleRole source, BattleRole target, BuffData incoming,
#else
        private static async Task Apply(BattleRole source, BattleRole target, BuffData incoming,
#endif
            bool showChangeTip, object[] arguments, bool convert = false)
        {
            if (incoming == null) return;
            int id = incoming.Id;
            var set = StatusSet.Find(id);
            if (set == null) return;
            int layers = convert ? 0 : id == set.Scorch
                ? Math.Max(0, incoming.CurLayer) : Math.Max(1, incoming.CurLayer);
#if DEP_CURRENT
            if (!Active(target) || target.Data.HaveImmunizationBuff(id)) return;
#else
            if (!Active(target) || target.HaveImmunizationBuff(id)) return;
#endif
            StunMeters fight = MetersFor(set).GetValue(BattleHelper.FightContent, _ => new StunMeters());
            if (id == set.Burst)
            {
                await Burst(source, target, fight, set);
                return;
            }

            if (id == set.Tremor && target.GetBuff(set.Scorch) != null)
                id = set.Scorch;
#if DEP_CURRENT
            if (id == set.Scorch && !target.Data.HaveImmunizationBuff(id))
#else
            if (id == set.Scorch && !target.HaveImmunizationBuff(id))
#endif
            {
                BuffData normal = target.GetBuff(set.Tremor);
                if (normal != null)
                {
                    layers = (int)Math.Min(int.MaxValue, (long)layers + normal.CurLayer);
                    await target.RemoveBuff(set.Tremor, showChangeTip: false);
                }
            }
            if (layers > 0)
            {
                await AddLayers(source, target, id, layers, showChangeTip, arguments);
                if (CountLayersFor(target, set) > 0) set.Watch(target);
            }
        }

        internal static async Task AddLayers(BattleRole source, BattleRole target, int id, int count,
            bool showChangeTip, object[] arguments)
        {
#if DEP_CURRENT
            if (target.Data.HaveImmunizationBuff(id) || target.IsDeath) return;
#else
            if (target.HaveImmunizationBuff(id) || target.IsDeath) return;
#endif
            BuffData existing = target.GetBuff(id);
            if (existing != null)
            {
                await existing.ChangeLayer(target, count);
                return;
            }

#if DEP_CURRENT
            BuffData buff = await Singleton<ResManager>.Instance.BuffFactory.GetData(id);
#else
            BuffData buff = Singleton<ResManager>.Instance.BuffFactory.GetData(id);
#endif
            if (buff?.Config == null) return;
            buff.CurLayer = buff.MaxLayer > 0 ? Math.Min(count, buff.MaxLayer) : count;
            BuffData previous = InternalGrant.Value;
            Task installation;
            try
            {
                InternalGrant.Value = buff;
#if DEP_CURRENT
                installation = target.AddBuff(source, id, showChangeTip, arguments);
#else
                installation = target.AddBuff(source, buff, showChangeTip, arguments);
#endif
            }
            finally { InternalGrant.Value = previous; }
#if DEP_CURRENT
            await installation;
            var added = target.GetBuff(id);
            if (added != null && added.CurLayer < buff.CurLayer)
                await added.ChangeLayer(target, buff.CurLayer - added.CurLayer);
#else
            await installation;
#endif
        }

#if DEP_CURRENT
        private static async Task ApplyById(BattleRole source, BattleRole target, int id, bool show, object[] args, bool convert = false)
        {
            var incoming = await Singleton<ResManager>.Instance.BuffFactory.GetData(id);
            if (incoming?.Config != null) await Apply(source, target, incoming, show, args, convert);
        }

        [HarmonyPatch(typeof(BuffHelper), nameof(BuffHelper.AddBuff),
            new[] { typeof(BattleRole), typeof(BattleRole), typeof(int), typeof(bool), typeof(object[]), typeof(DyncBuffAttrData) })]
        private static class RouteTremor
        {
            private static bool Prefix(BattleRole __0, BattleRole __1, int __2, bool __3, object[] __4,
                ref Task __result)
            {
                if (__0?.Data == null || __2 == InternalGrant.Value?.Id) return true;
                int id = __2;
                if (!StatusSet.IsTremor(id)) return true;
                if (StatusSet.Find(id) != StatusSet.Standard &&
                    (!BattleHelper.IsInBattle || BattleHelper.FightContent == null)) return true;
                __result = ApplyById(__1, __0, id, __3, __4);
                return false;
            }
#else
        [HarmonyPatch(typeof(BuffHelper), nameof(BuffHelper.AddBuff),
            new[] { typeof(BattleRole), typeof(BattleRole), typeof(BuffData), typeof(bool), typeof(object[]) })]
        private static class RouteTremor
        {
            private static bool Prefix(BattleRole __0, BattleRole __1, BuffData __2, bool __3, object[] __4,
                ref Task __result)
            {
                if (__0?.Data == null || __2 == null || ReferenceEquals(__2, InternalGrant.Value)) return true;
                int id = __2.Id;
                if (!StatusSet.IsTremor(id)) return true;
                __result = Apply(__1, __0, __2, __3, __4);
                return false;
            }
#endif
        }

        [HarmonyPatch(typeof(BattleFightContent), nameof(BattleFightContent.Run))]
        private static class InitializeBattleMeters
        {
            private static void Prefix(BattleFightContent __instance, out bool __state)
            {
                __state = !__instance.IsRunning;
                if (__state) foreach (var set in StatusSet.All) MetersFor(set).Remove(__instance);
            }

            private static void Postfix(BattleFightContent __instance, bool __state)
            {
#if DEP_CURRENT
                if (__state) RefreshBattleMeters.Schedule(__instance, Task.CompletedTask);
#else
                if (__state) foreach (var set in StatusSet.All) set.Refresh(__instance);
#endif
            }
        }

        [HarmonyPatch]
        private static class RefreshBattleMeters
        {
            private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
#if DEP_CURRENT
                yield return AccessTools.Method(typeof(BattleFightContent), nameof(BattleFightContent.ServerUpdateCurrentWaveEnemies));
#else
                yield return AccessTools.Method(typeof(BattleFightContent), nameof(BattleFightContent.UpdateCurrentWaveEnemies));
#endif
                yield return AccessTools.Method(typeof(BattleFightContent), nameof(BattleFightContent.TriggerEnemyAddedInBattle));
            }

#if DEP_CURRENT
            // 正式版在 InstallCoreAsync 内先建立波次，Run 和角色模型都可能稍后才就绪。
            // HUD 是旁路观察者，不能用显示任务替换原版安装任务，也不能吞掉原任务的异常。
            private static void Postfix(BattleFightContent __instance, Task __result) =>
                Schedule(__instance, __result);

            internal static async void Schedule(BattleFightContent fight, Task original)
            {
                if (original == null) return;
                try { await original; }
                catch { return; } // 调用方仍然等待同一个原版任务。
                try
                {
                    // ServerUpdateCurrentWaveEnemies 是静态方法。首次安装没有场景，后续换波才有活动战斗。
                    if (fight == null && CoreHelper.World != null && BattleHelper.IsInBattle)
                        fight = BattleHelper.FightContent;
                    if (fight == null || !fight.IsRunning) return; // Run 的后置回调会再次请求。
                    await Task.Yield();
                    if (fight.IsRunning && ReferenceEquals(fight, BattleHelper.FightContent))
                        foreach (var set in StatusSet.All) set.Refresh(fight);
                }
                catch (Exception e) { BusPlugin.LogError("震颤条显示刷新失败 " + e); }
            }
#else
            private static void Postfix(BattleFightContent __instance, ref Task __result) =>
                __result = RefreshAfter(__result, __instance);

            private static async Task RefreshAfter(Task original, BattleFightContent fight)
            {
                await original;
                foreach (var set in StatusSet.All) set.Refresh(fight);
            }
#endif
        }
    }

    internal sealed class TremorBurstDisplay : MonoBehaviour
    {
        private const float GainDuration = 1.03f;
        private const float BurstRowGap = 6f;
        private const float NumberColumnGap = 10f;
        private const float NumberColumnWidth = 168f;
        private const float NoticeHalfHeight = 12f;
        private const float NoticeGap = 2f;
        private static readonly Color Gold = new Color32(255, 214, 69, 255);
        private static readonly Color Ink = new Color32(19, 13, 9, 255);
        private static Font _font;
        private static Font _numberFont;
        private readonly List<GainPopup> _gains = new List<GainPopup>();
        private BattleRole _target;
        private BattleFightContent _fight;
        private RoleModel _model;
        private static Sprite _gaugePixel;
        private RoleData _data;
        private SpriteRenderer _gaugeBorder;
        private SpriteRenderer _gaugeTrack;
        private SpriteRenderer _gaugeFill;
        private bool _scorching;
        private BattleRole _opposingActor;
        private RectTransform _overlay;
        private RectTransform _numbersOverlay;
        private RectTransform _stunBadge;
        private BuffData _burstStun;

        private enum PopupKind { Burst, Stagger, Sinking, Rupture }

        private sealed class GainPopup
        {
            internal PopupKind Kind;
            internal Sprite CustomIcon;
            internal int Value;
            internal float Starts;
            internal int? ScorchDamage;
            internal RectTransform Numbers;
            internal RectTransform Notice;
            internal CanvasGroup NumberFade;
            internal CanvasGroup NoticeFade;
            internal float HalfWidth;
            internal float NumberHalfHeight;
            internal float NoticeOffset => NumberHalfHeight + NoticeGap + NoticeHalfHeight;
            internal float Height => Kind == PopupKind.Burst
                ? NumberHalfHeight + NoticeOffset + NoticeHalfHeight : 2f * NumberHalfHeight;
        }

        internal static void RefreshCombatants(BattleFightContent fight)
        {
            if (fight == null || !fight.IsRunning || !ReferenceEquals(fight, BattleHelper.FightContent)) return;
#if DEP_CURRENT
            var roster = fight.BattleRecord?.DynamicData;
            if (roster?.Allies == null || roster.CurWaveEnemies == null) return;
#endif
            var allies = fight.Allies;
            var enemies = fight.CurWaveEnemies;
            if (allies == null || enemies == null) return;
            BattleRole alliedActor = allies.Find(ShowsGauge);
            BattleRole enemyActor = enemies.Find(enemy => ShowsGauge(enemy));
            foreach (BattleRole enemy in enemies)
                WatchCombatant(fight, enemy, alliedActor);
            foreach (BattleRole ally in allies)
                WatchCombatant(fight, ally, enemyActor);
        }

        private static bool ShowsGauge(BattleRole role) => IsTargetable(role) &&
            BusApi.ShowMeter(role);

        private static bool IsTargetable(BattleRole role) => BattleStatus.CanHit(role) && !role.IsRemoved;

        private static void WatchCombatant(BattleFightContent fight, BattleRole target, BattleRole opposingActor)
        {
            if (!IsTargetable(target) || target.Model == null) return;
            TremorBurstDisplay display = opposingActor != null ? GetDisplay(target) :
                target.Model.GetComponent<TremorBurstDisplay>();
            if (display != null && display.Matches(fight, target)) display._opposingActor = opposingActor;
        }

        internal static void Watch(BattleRole target) => GetDisplay(target);

        internal static void ShowStagger(BattleRole target, int applied) =>
            ShowValue(target, PopupKind.Stagger, applied);

        internal static void ShowRupture(BattleRole target, int cost) =>
            ShowValue(target, PopupKind.Rupture, cost);

        internal static void ShowSinking(BattleRole target, int cost) =>
            ShowValue(target, PopupKind.Sinking, cost);

        // 普通前移和沉沦只占一行，沿用最高层数字画布和同一目标的堆叠顺序。
        internal static void ShowStatusLoss(BattleRole target, Sprite icon, int amount) =>
            ShowValue(target, PopupKind.Rupture, amount, icon);

        private static void ShowValue(BattleRole target, PopupKind kind, int value, Sprite icon = null)
        {
            if (value <= 0) return;
            var display = GetDisplay(target);
            if (display == null) return;
            display._gains.Add(new GainPopup {
                Kind = kind, CustomIcon = icon, Value = kind is PopupKind.Sinking or PopupKind.Rupture ? -value : value, Starts = Time.unscaledTime
            });
            display.RefreshNumbers();
        }

        internal static void TrackStun(BattleRole target, BuffData stun)
        {
            TremorBurstDisplay display = GetDisplay(target);
            if (display != null) display._burstStun = stun;
        }

        internal static TremorBurstDisplay Show(BattleRole target, int increase, int? scorchDamage, float start)
        {
            TremorBurstDisplay burst = GetDisplay(target);
            if (burst == null) return null;

            burst._scorching = scorchDamage.HasValue;
            burst._gains.Add(new GainPopup
            {
                Kind = PopupKind.Burst,
                Value = increase,
                ScorchDamage = scorchDamage,
                Starts = start
            });
            return burst;
        }

        internal void RefreshNumbers() => UpdatePopups(IsBurstStunned());

        private static TremorBurstDisplay GetDisplay(BattleRole target)
        {
            BattleFightContent fight = BattleHelper.FightContent;
            if (!BattleHelper.IsInBattle || fight == null || fight.IsRestartBattleBreak || fight.IsGiveUpBattleBreak) return null;
            RoleModel model = target.Model;
            if (model == null) return null;
            foreach (TremorBurstDisplay current in model.GetComponents<TremorBurstDisplay>())
            {
                if (!current.enabled) continue;
                if (current.Matches(fight, target)) return current;
                current.Close();
            }

            var display = model.gameObject.AddComponent<TremorBurstDisplay>();
            display._target = target;
            display._data = target.Data;
            display._model = model;
            display._fight = fight;
            return display;
        }

        private bool Matches(BattleFightContent fight, BattleRole target) =>
            ReferenceEquals(fight, _fight) && ReferenceEquals(target, _target) &&
            ReferenceEquals(target.Data, _data);

        private void LateUpdate()
        {
            if (!BattleHelper.IsInBattle || !Matches(BattleHelper.FightContent, _target) ||
                _fight.IsRestartBattleBreak || _fight.IsGiveUpBattleBreak || _target.Model != _model ||
                _target.IsRemoved)
            {
                Close();
                return;
            }

            bool alive = IsTargetable(_target);
            float progress = alive ? Tremor.StunProgress(_fight, _target) : 0f;
            bool showGauge = alive &&
                (progress > 0f || Tremor.CountLayers(_target) > 0 || IsTargetable(_opposingActor));
            if (showGauge) UpdateGauge(progress);
            else HideGauge();
            // 看本次引爆实际挂上的昏迷。其它来源的昏迷和移除后重挂的昏迷各自独立。
            bool stunned = IsBurstStunned();
            if (_gains.Count > 0 || stunned || _stunBadge != null) UpdatePopups(stunned);
            if (!showGauge && _gains.Count == 0 && !stunned) Close();
        }

        private bool IsBurstStunned() => _burstStun != null && !_burstStun.DisableBuff && IsTargetable(_target) &&
            ReferenceEquals(_target.GetBuff(BattleStatus.StunnedId), _burstStun);

        private void UpdatePopups(bool stunned)
        {
            float now = Time.unscaledTime;
            for (int index = _gains.Count - 1; index >= 0; index--)
            {
                GainPopup popup = _gains[index];
                if (now - popup.Starts < GainDuration) continue;
                if (popup.Numbers != null) Destroy(popup.Numbers.gameObject);
                if (popup.Notice != null) Destroy(popup.Notice.gameObject);
                _gains.RemoveAt(index);
            }

            if (!stunned && _stunBadge != null && _stunBadge.gameObject.activeSelf)
                _stunBadge.gameObject.SetActive(false);
            if (_gains.Count == 0 && !stunned) return;

            SpriteRenderer body = _model.SpriteRender;
            Camera camera = BattleHelper.BattleCam ?? Camera.main;
            if (body == null || body.sprite == null || !body.enabled || camera == null)
            {
                if (_overlay != null) _overlay.gameObject.SetActive(false);
                return;
            }

            if (_overlay == null) BuildOverlay();
            Vector3 bodyPoint = _model.Trans_Center != null ? _model.CenterPos : body.bounds.center;
            Vector3 projected = camera.WorldToScreenPoint(bodyPoint);
            Vector2 center = default;
            bool visible = projected.z > 0f &&
                RectTransformUtility.ScreenPointToLocalPointInRectangle(_overlay, projected, null, out center);
            if (_overlay.gameObject.activeSelf != visible) _overlay.gameObject.SetActive(visible);
            if (!visible) return;

            if (stunned) UpdateStunBadge(center);
            UpdateBurstStack(center, now);
        }

        private void UpdateBurstStack(Vector2 center, float now)
        {
            int count = 0;
            while (count < _gains.Count && _gains[count].Starts <= now) count++;
            if (count == 0) return;

            // 用图标和数字的实际占位排紧每行，保留引爆提示的晃动空间。
            const float margin = 12f;
            Rect limits = _overlay.rect;
            if (limits.width <= 2f * margin || limits.height <= 2f * margin) return;
            float height = (count - 1) * BurstRowGap;
            float halfWidth = 0f;
            for (int index = 0; index < count; index++)
            {
                GainPopup popup = _gains[index];
                if (popup.Numbers == null) BuildGain(popup);
                height += popup.Height;
                halfWidth = Mathf.Max(halfWidth, popup.HalfWidth);
            }
            float scale = Mathf.Min(1f, Mathf.Min(
                (limits.width - 2f * margin) / (2f * halfWidth),
                (limits.height - 2f * margin) / height));
            float x = Mathf.Clamp(center.x, limits.xMin + halfWidth * scale + margin,
                limits.xMax - halfWidth * scale - margin);
            GainPopup newest = _gains[count - 1];
            float rise = 28f * Mathf.Clamp01((now - newest.Starts) / GainDuration);
            float bottomY = Mathf.Clamp(center.y + 86f + rise - (newest.Height - newest.NumberHalfHeight) * scale,
                limits.yMin + margin, limits.yMax - height * scale - margin);
            float rowTop = bottomY + height * scale;
            for (int index = 0; index < count; index++)
            {
                GainPopup popup = _gains[index];
                float age = now - popup.Starts;
                Vector2 position = new Vector2(x, rowTop - popup.NumberHalfHeight * scale);
                popup.Numbers.anchoredPosition = position;
                popup.NumberFade.alpha = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.56f, GainDuration, age));
                popup.Numbers.localScale = Vector3.one * scale;
                if (popup.Notice != null)
                {
                    float wobble = Mathf.Sin(age * 63f) * 8f * (1f - Mathf.Clamp01(age / 0.44f));
                    popup.Notice.anchoredPosition = position + new Vector2(wobble, -popup.NoticeOffset) * scale;
                    popup.NoticeFade.alpha = popup.NumberFade.alpha;
                    popup.Notice.localScale = popup.Numbers.localScale;
                }
                rowTop -= (popup.Height + BurstRowGap) * scale;
            }
        }

        private void BuildOverlay()
        {
            var node = new GameObject("TremorOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            _overlay = (RectTransform)node.transform;
            Canvas canvas = node.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingLayerName = "UI";
            canvas.sortingOrder = 29980;
            var scaler = node.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;

            _numbersOverlay = NewRect("TremorNumberOverlay", _overlay);
            _numbersOverlay.anchorMin = Vector2.zero;
            _numbersOverlay.anchorMax = Vector2.one;
            _numbersOverlay.offsetMin = _numbersOverlay.offsetMax = Vector2.zero;
            var numberCanvas = _numbersOverlay.gameObject.AddComponent<Canvas>();
            numberCanvas.overrideSorting = true;
            numberCanvas.sortingLayerID = canvas.sortingLayerID;
            numberCanvas.sortingOrder = short.MaxValue;
        }

        private void BuildGain(GainPopup popup)
        {
            popup.Numbers = NewRect("TremorNumbers", _numbersOverlay);
            popup.NumberFade = FadeGroup(popup.Numbers);
            float availableWidth = popup.ScorchDamage.HasValue ? NumberColumnWidth : 2f * NumberColumnWidth;
            var gain = popup.CustomIcon != null
                ? BuildNumber(popup.Numbers, popup.Value, 66, new Color32(255, 195, 75, 255),
                    new Color32(137, 31, 12, 255), popup.CustomIcon, availableWidth)
                : popup.Kind == PopupKind.Rupture
                ? BuildNumber(popup.Numbers, popup.Value, 66, Color.black,
                    new Color32(77, 242, 135, 255), BurstArt.RuptureIcon, availableWidth)
                : popup.Kind == PopupKind.Sinking
                ? BuildNumber(popup.Numbers, popup.Value, 66, new Color32(75, 185, 255, 255),
                    new Color32(178, 22, 35, 255), BurstArt.SinkingIcon, availableWidth)
                : BuildNumber(popup.Numbers, popup.Value, 66, Ink, Gold, BurstArt.StaggerNib, availableWidth);
            Vector2 size = gain.Size;
            if (popup.ScorchDamage is int damage)
            {
                var heat = BuildNumber(popup.Numbers, damage, 54, new Color32(142, 36, 30, 255), Color.white,
                    BurstArt.ScorchBurstIcon, availableWidth);
                gain.Row.anchoredPosition = new Vector2(-(heat.Size.x + NumberColumnGap) * 0.5f, 0f);
                heat.Row.anchoredPosition = new Vector2((gain.Size.x + NumberColumnGap) * 0.5f, 0f);
                size = new Vector2(gain.Size.x + NumberColumnGap + heat.Size.x, Mathf.Max(gain.Size.y, heat.Size.y));
            }

            popup.NumberHalfHeight = size.y * 0.5f;
            popup.HalfWidth = size.x * 0.5f;
            if (popup.Kind != PopupKind.Burst) return;
            popup.Notice = NewRect("BurstNotice", _overlay);
            popup.NoticeFade = FadeGroup(popup.Notice);
            Text notice = NewLabel(popup.Notice, StatusText.IsEnglish ? "Tremor Burst!" : "震颤引爆！",
                PopupFont(), 25, Gold, Ink, 1.6f);
            PositionWithIcon(notice, BurstArt.TremorBurstIcon, 24f, 0f);
            popup.HalfWidth = Mathf.Max(popup.HalfWidth, (notice.rectTransform.sizeDelta.x + 28f) * 0.5f + 8f);
        }

        private static CanvasGroup FadeGroup(RectTransform node)
        {
            var group = node.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;
            return group;
        }

        private static (RectTransform Row, Vector2 Size) BuildNumber(RectTransform parent, int value, int size,
            Color fill, Color border, Sprite icon, float availableWidth)
        {
            // 血条字体可能是定尺寸的位图字体。大号数字单独用可缩放的动态字体。
            if (_numberFont == null)
                _numberFont = Font.CreateDynamicFontFromOSFont(new[] { "Arial", "Segoe UI", "Tahoma" }, 64);
            RectTransform row = NewRect("Number", parent);
            Text label = NewLabel(row, value.ToString(CultureInfo.InvariantCulture), _numberFont ?? PopupFont(),
                size, fill, border, 4.0f);
            float iconSize = size * 0.85f;
            PositionWithIcon(label, icon, iconSize, 0f);
            float width = label.rectTransform.sizeDelta.x + (icon == null ? 0f : iconSize + 4f) + 8f;
            float height = Mathf.Max(size * 0.78f + 8f, iconSize);
            float scale = Mathf.Min(availableWidth / width, Mathf.Lerp(1f, CriticalDamageNumbers.ScaleFor(value), 0.30f));
            row.localScale = Vector3.one * scale;
            return (row, new Vector2(width, height) * scale);
        }

        private void UpdateStunBadge(Vector2 center)
        {
            if (_stunBadge == null)
            {
                _stunBadge = NewRect("Bus97264Staggered", _overlay);
                NewIcon(_stunBadge, BurstArt.StaggerBadge, Vector2.zero, new Vector2(144f, 144f));
                Text caption = NewLabel(_stunBadge, StatusText.IsEnglish ? "STAGGERED" : "陷入混乱",
                    PopupFont(), 26, Color.white, Ink, 1.8f);
                caption.rectTransform.anchoredPosition = new Vector2(0f, 1f);
                caption.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 12f);
            }
            _stunBadge.anchoredPosition = center;
            if (!_stunBadge.gameObject.activeSelf) _stunBadge.gameObject.SetActive(true);
        }

        private static Font PopupFont()
        {
            if (_font != null) return _font;
            var candidates = MODToolConfig.Instance?.LocalizationFonts;
            if (candidates != null)
                foreach (Font font in candidates)
                    if (font != null && font.HasCharacter('颤') && font.HasCharacter('混')) return _font = font;
            return _font = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "SimSun" }, 32);
        }

        private static RectTransform NewRect(string name, RectTransform parent)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = Vector2.zero;
            return rect;
        }

        private static Text NewLabel(RectTransform parent, string value, Font font, int size,
            Color color, Color border, float thickness)
        {
            var rect = NewRect("Label", parent);
            var text = rect.gameObject.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.color = color;
            text.text = value;
            text.supportRichText = false;
            text.raycastTarget = false;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.alignment = TextAnchor.MiddleCenter;
            rect.sizeDelta = new Vector2(Mathf.Max(20f, text.preferredWidth + 4f), size + 8f);
            var outline = rect.gameObject.AddComponent<Outline>();
            outline.effectColor = border;
            outline.effectDistance = new Vector2(thickness, -thickness);
            return text;
        }

        private static void PositionWithIcon(Text text, Sprite sprite, float size, float y)
        {
            RectTransform label = text.rectTransform;
            float offset = sprite == null ? 0f : size * 0.5f + 2f;
            label.anchoredPosition = new Vector2(offset, y);
            NewIcon((RectTransform)label.parent, sprite,
                new Vector2(-label.sizeDelta.x * 0.5f - 2f, y), new Vector2(size, size));
        }

        private static void NewIcon(RectTransform parent, Sprite sprite, Vector2 position, Vector2 size)
        {
            if (sprite == null) return;
            RectTransform rect = NewRect("Icon", parent);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.preserveAspect = true;
            image.raycastTarget = false;
        }

        private void UpdateGauge(float progress)
        {
            SpriteRenderer body = _model.SpriteRender;
            Camera camera = BattleHelper.BattleCam ?? Camera.main;
            if (body == null || body.sprite == null || !body.enabled || !body.gameObject.activeInHierarchy ||
                body.color.a <= 0.01f || camera == null)
            {
                HideGauge();
                return;
            }

            Bounds bounds = body.bounds;
            Transform view = camera.transform;
            Vector3 right = view.right;
            Vector3 up = view.up;
            float height = 2f * ProjectedExtent(bounds, up);
            if (height < 0.001f)
            {
                HideGauge();
                return;
            }
            float scale = Mathf.Clamp(height, 0.45f, 2.45f);
            float gaugeHeight = scale * 0.52f;
            float gaugeWidth = scale * 0.087f;
            float border = scale * 0.012f;
            Vector3 center = bounds.center + right *
                (ProjectedExtent(bounds, right) + scale * 0.10f + gaugeWidth * 0.5f);
            if (_gaugeBorder == null) _gaugeBorder = NewGaugeLayer("Bus97264StunBorder");
            if (_gaugeTrack == null) _gaugeTrack = NewGaugeLayer("Bus97264StunTrack");
            if (_gaugeFill == null) _gaugeFill = NewGaugeLayer("Bus97264StunFill");

            PlaceGaugeLayer(_gaugeBorder, body, view, center, gaugeWidth, gaugeHeight, 12,
                new Color32(67, 40, 25, 255));
            float innerWidth = gaugeWidth - 2f * border;
            float innerHeight = gaugeHeight - 2f * border;
            PlaceGaugeLayer(_gaugeTrack, body, view, center, innerWidth, innerHeight, 13,
                new Color32(27, 19, 23, 235));
            _gaugeFill.enabled = progress > 0f;
            if (progress <= 0f) return;

            bool scorching = Tremor.IsScorching(_target) || _scorching;
            Color fill = progress >= 1f ? new Color32(255, 239, 165, 255) :
                scorching ? new Color32(245, 91, 55, 255) : new Color32(255, 197, 76, 255);
            PlaceGaugeLayer(_gaugeFill, body, view, center - up * (innerHeight * (1f - progress) * 0.5f),
                innerWidth, innerHeight * progress, 14, fill);
        }

        private static float ProjectedExtent(Bounds bounds, Vector3 axis) =>
            Mathf.Abs(axis.x) * bounds.extents.x + Mathf.Abs(axis.y) * bounds.extents.y +
            Mathf.Abs(axis.z) * bounds.extents.z;

        private SpriteRenderer NewGaugeLayer(string layerName)
        {
            if (_gaugePixel == null)
            {
                Texture2D pixel = Texture2D.whiteTexture;
                _gaugePixel = Sprite.Create(pixel, new Rect(0, 0, pixel.width, pixel.height),
                    new Vector2(0.5f, 0.5f), pixel.width);
            }

            var layer = new GameObject(layerName).AddComponent<SpriteRenderer>();
            layer.transform.SetParent(transform, false);
            layer.sprite = _gaugePixel;
            return layer;
        }

        private static void PlaceGaugeLayer(SpriteRenderer layer, SpriteRenderer body, Transform view,
            Vector3 center, float width, float height, int order, Color color)
        {
            layer.gameObject.layer = body.gameObject.layer;
            layer.sortingLayerID = body.sortingLayerID;
            layer.sortingOrder = body.sortingOrder + order;
            layer.color = color;
            Transform item = layer.transform;
            item.SetPositionAndRotation(center, view.rotation);
            item.localScale = Vector3.one;
            Vector3 inheritedScale = item.lossyScale;
            item.localScale = new Vector3(width / Mathf.Max(0.001f, Mathf.Abs(inheritedScale.x)),
                height / Mathf.Max(0.001f, Mathf.Abs(inheritedScale.y)), 1f);
            layer.enabled = true;
        }

        private void HideGauge()
        {
            if (_gaugeBorder != null) _gaugeBorder.enabled = false;
            if (_gaugeTrack != null) _gaugeTrack.enabled = false;
            if (_gaugeFill != null) _gaugeFill.enabled = false;
        }

        private void Close()
        {
            enabled = false;
            Destroy(this);
        }

        private void OnDisable()
        {
            HideGauge();
            if (_overlay != null) _overlay.gameObject.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_gaugeBorder != null) Destroy(_gaugeBorder.gameObject);
            if (_gaugeTrack != null) Destroy(_gaugeTrack.gameObject);
            if (_gaugeFill != null) Destroy(_gaugeFill.gameObject);
            if (_overlay != null) Destroy(_overlay.gameObject);
        }
    }
}
