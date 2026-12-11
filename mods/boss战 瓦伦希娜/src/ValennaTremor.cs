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

namespace ValennaBattle
{
    internal static class ValennaTremor
    {
        private const int LeiCount = 686122775;
        private const int LeiStrength = 68612299;
        private const int LeiScorch = 68614495;
        private const int LeiBurst = 68612256;
        private const int RetiredBurn = 885133;
        private const int EnhancedBurstLayers = 5;
        private const int MaxExtraBurstCost = 3;

        private static readonly AsyncLocal<BuffData> InternalGrant = new AsyncLocal<BuffData>();
        private static readonly AsyncLocal<BurstRun> CurrentBurst = new();

        // 同一刀只提交一次音效。各目标保留每一次实际引爆的数值，最后一个目标结算时一起起字。
        internal sealed class BurstFeedback
        {
            private readonly BattleFightContent _fight = BattleHelper.FightContent;
            private readonly BattleRole _source;
            private readonly HashSet<BattleRole> _pending;
            private readonly List<(BattleRole Target, int Increase, int? Scorch)> _rows = new();

            private readonly List<BurstHitNumbers.Number> _numbers = new();
            internal readonly bool SynchronizeDamage;
            internal bool Complete => _pending.Count == 0;

            internal BurstFeedback(BattleRole source, IEnumerable<BattleRole> targets, bool synchronizeDamage = false)
            {
                _source = source;
                SynchronizeDamage = synchronizeDamage;
                _pending = new HashSet<BattleRole>(targets);
            }

            internal bool Expects(BattleRole target) => _pending.Contains(target);

            internal void AddNumber(BurstHitNumbers.Number number) => _numbers.Add(number);

            internal void Add(BattleRole target, int increase, int? scorch)
            {
                if (_pending.Contains(target)) _rows.Add((target, increase, scorch));
            }

            internal void FinishTarget(BattleRole target)
            {
                if (!_pending.Remove(target) || !Complete || (_rows.Count == 0 && _numbers.Count == 0) ||
                    !ReferenceEquals(_fight, BattleHelper.FightContent) || !BattleHelper.IsInBattle ||
                    _fight.IsRestartBattleBreak || _fight.IsGiveUpBattleBreak) return;
                foreach (var number in _numbers) number.Show();
                if (_rows.Count == 0) return;
                float start = Time.unscaledTime;
                ValennaEventAudio.PlayBurst(_source, _rows.Count);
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
            internal LucioAttack Contact;
            internal BurstFeedback Feedback;
            internal bool LastAttempt;
            internal bool Empowered;
            internal bool Matches(BattleRole source, BattleRole target) => Source == source && Target == target;
        }
        private static readonly AsyncLocal<BattleRole> DeerConversionTarget = new();
        private static readonly ConditionalWeakTable<BattleFightContent, StunMeters> Meters =
            new ConditionalWeakTable<BattleFightContent, StunMeters>();

        private sealed class StunMeters
        {
            internal readonly Dictionary<BattleRole, StunMeter> Values = new Dictionary<BattleRole, StunMeter>();
            internal readonly Dictionary<BattleRole, (BuffData Status, int Round)> Stuns =
                new Dictionary<BattleRole, (BuffData Status, int Round)>();
            internal readonly ConditionalWeakTable<BuffData, BattleRole> LeiBursts =
                new ConditionalWeakTable<BuffData, BattleRole>();
            internal readonly ConditionalWeakTable<BuffData, BattleRole> LucioBursts =
                new ConditionalWeakTable<BuffData, BattleRole>();
            internal bool? UsesLeiHeng;
        }

        private sealed class StunMeter
        {
            internal int Value;
            internal int StartingWillpower;
            internal bool StunPending;
        }

        internal static async Task BurstBatch(BattleRole source, BattleRole target, int attempts, LucioAttack contact = null,
            BurstFeedback feedback = null, bool empowered = false)
        {
            if (feedback?.Expects(target) != true) feedback = new BurstFeedback(source, new[] { target });
            var previous = CurrentBurst.Value;
            var run = new BurstRun
            {
                Source = source, Target = target, Contact = contact, Feedback = feedback, Empowered = empowered
            };
            CurrentBurst.Value = run;
            try
            {
                bool immediateLei = (contact != null || feedback.SynchronizeDamage) && UsesLeiHeng(Meters.GetValue(BattleHelper.FightContent, _ => new StunMeters()));
                for (int i = 0; i < attempts && StrikeSequence.CanHit(target); i++)
                {
                    run.LastAttempt = i + 1 == attempts;
                    if (immediateLei) await ApplyContactLeiBurst(run, target);
                    else await target.AddBuff(source, StrikeProfiles.TremorBurstId);
                }
            }
            finally
            {
                CurrentBurst.Value = previous;
                feedback.FinishTarget(target);
            }
        }

        // 雷横的原表先检查一次性标记，再执行属性效果并移除标记。
        // 与跳字同步的刀段在命中时执行原生属性效果。每次引爆读取当前层数，保留其它来源的待引爆标记。
        private static async Task ApplyContactLeiBurst(BurstRun run, BattleRole target)
        {
            if (CountLayers(target) <= 0 || target.HaveImmunizationBuff(LeiBurst)) return;
            var tremor = target.GetBuff(LeiScorch) ?? target.GetBuff(LeiStrength);
            if (tremor == null || tremor.DisableBuff || tremor.CurLayer <= 0) return;
            var effect = tremor.Config?.Events?.Where(e => e?.EBuffTrigger == EBuffTriggerType.BeDamage_Before && e.Funcs != null)
                .SelectMany(e => e.Funcs).OfType<Buff_RoleAttrOption>().FirstOrDefault(attr => IsLeiBurstEffect(tremor.Id, attr));
            if (effect != null)
            {
                if (run.Empowered) effect = DoubleLeiImpact(effect);
                ValennaKit.RewardBurst(run.Source);
                var previous = BurstHitNumbers.Enter(target, run.Feedback);
                try { await effect.OnAction(tremor, target, new object[] { run }); }
                finally { BurstHitNumbers.Restore(previous); }
            }
        }

        private static Buff_RoleAttrOption DoubleLeiImpact(Buff_RoleAttrOption effect)
        {
            // 配置由雷横的所有攻击共用。只放大这一次引爆的属性变化。
            var copy = (Buff_RoleAttrOption)AccessTools.Method(typeof(object), "MemberwiseClone").Invoke(effect, null);
            copy.Datas = effect.Datas.Select(change => BattleHelper.DoubleChangeValue(change.Clone(), 2)).ToList();
            return copy;
        }

        private static bool IsLeiBurstEffect(int id, Buff_RoleAttrOption effect) => id switch
        {
            LeiStrength => effect.SourceKey == "1470691050Buff_RoleAttrOption",
            LeiScorch => effect.SourceKey == "2129000652Buff_RoleAttrOption",
            _ => false
        };

        internal static async Task ConvertOnContact(BattleRole source, BattleRole target, bool deer)
        {
            var previous = DeerConversionTarget.Value;
            DeerConversionTarget.Value = deer ? target : null;
            try { await target.AddBuff(source, StrikeProfiles.ScorchTremorId); }
            finally { DeerConversionTarget.Value = previous; }
        }

        [HarmonyPatch(typeof(Buff_DelayOption), nameof(Buff_DelayOption.OnAction))]
        private static class DeerScorchDelay
        {
            private static bool Prefix(Buff_DelayOption __instance, BuffData __0, BattleRole __1, ref Task __result)
            {
                // 雷横转灼热时先逐层搬运，再停 0.1 秒才清理旧强度。解鹿只跳过搬运完成后的停顿。
                if (__0?.Id != LeiScorch || __1 == null || !ReferenceEquals(__1, DeerConversionTarget.Value) ||
                    __instance.SourceKey != "-1348293312Buff_DelayOption") return true;
                __result = Task.CompletedTask;
                return false;
            }
        }

        private static bool UsesLeiHeng(StunMeters fight)
        {
            if (!fight.UsesLeiHeng.HasValue)
            {
                var buffs = Singleton<ResManager>.Instance.BuffFactory;
                fight.UsesLeiHeng = buffs.GetConfig(LeiCount) != null && buffs.GetConfig(LeiStrength) != null &&
                    buffs.GetConfig(LeiScorch) != null && buffs.GetConfig(LeiBurst) != null;
            }
            return fight.UsesLeiHeng.Value;
        }

        internal static bool IsScorching(BattleRole role) =>
            role.GetBuff(StrikeProfiles.ScorchTremorId) != null || role.GetBuff(LeiScorch) != null;

        internal static int CountLayers(BattleRole role)
        {
            BuffData count = role.GetBuff(LeiCount) ?? role.GetBuff(StrikeProfiles.ScorchTremorId) ??
                role.GetBuff(StrikeProfiles.TremorId);
            return count == null || count.DisableBuff ? 0 : Math.Max(0, count.CurLayer);
        }

        internal static async Task RoundEnd(BattleRole role)
        {
            BuffData tremor = role.GetBuff(StrikeProfiles.ScorchTremorId) ?? role.GetBuff(StrikeProfiles.TremorId);
            if (tremor != null && tremor.CurLayer > 0)
                await tremor.ChangeLayer(role, -1);
            await ClearBurstStun(role, endOfBattle: false);
        }

        internal static async Task ClearBurstStun(BattleRole role, bool endOfBattle)
        {
            BattleFightContent battle = BattleHelper.FightContent;
            if (battle == null || !Meters.TryGetValue(battle, out StunMeters fight) ||
                !fight.Stuns.TryGetValue(role, out var stun) || (!endOfBattle && battle.Round < stun.Round))
                return;

            fight.Stuns.Remove(role);
            if (!role.IsDeath && ReferenceEquals(role.GetBuff(StrikeProfiles.StunnedId), stun.Status))
                await role.RemoveBuff(StrikeProfiles.StunnedId, showChangeTip: false);
        }

        internal static float StunProgress(BattleFightContent battle, BattleRole target)
        {
            if (!Meters.TryGetValue(battle, out StunMeters fight)) return 0f;
            if (fight.Stuns.TryGetValue(target, out var stun) &&
                ReferenceEquals(target.GetBuff(StrikeProfiles.StunnedId), stun.Status)) return 1f;
            if (!fight.Values.TryGetValue(target, out StunMeter meter)) return 0f;
            int threshold = meter.StartingWillpower > 0 ? meter.StartingWillpower :
                Math.Max(1, target.Data.GetAttributeValue(EHeroAttribute.POW));
            return Mathf.Clamp01((float)meter.Value / threshold);
        }

        private static int Accumulate(StunMeters fight, BattleRole target, int gain, int willpower,
            bool holdThreshold, out bool full)
        {
            full = false;
            if (gain <= 0 || target.IsDeath || target.GetBuff(StrikeProfiles.StunnedId) != null) return 0;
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
            BattleFightContent battle)
        {
            try
            {
                if (target.IsDeath || target.GetBuff(StrikeProfiles.StunnedId) != null) return;
                BuffData stun = Singleton<ResManager>.Instance.BuffFactory.GetData(StrikeProfiles.StunnedId);
                if (stun?.Config == null) return;
                await target.AddBuff(source, stun);
                if (ReferenceEquals(target.GetBuff(StrikeProfiles.StunnedId), stun))
                {
                    fight.Stuns[target] = (stun, battle.Round + 1);
                    TremorBurstDisplay.TrackStun(target, stun);
                }
            }
            finally { fight.Values.Remove(target); }
        }

        private static async Task Burst(BattleRole source, BattleRole target, StunMeters fight)
        {
            BuffData scorch = target.GetBuff(StrikeProfiles.ScorchTremorId);
            BuffData tremor = scorch ?? target.GetBuff(StrikeProfiles.TremorId);
            if (tremor == null || tremor.CurLayer <= 0 || tremor.DisableBuff || target.IsDeath) return;

            var run = CurrentBurst.Value;
            var contact = run?.Matches(source, target) == true ? run.Contact : null;
            bool immediate = contact != null && contact.Actor == source;
            bool empowered = run?.Empowered == true && run.Matches(source, target);
            int layers = tremor.CurLayer;
            int extraCost = BurstExtraCost(layers);
            bool enhanced = extraCost > 0;
            BuffData burn = scorch == null ? null : target.GetBuff(StrikeProfiles.BurnId);
            int burning = Math.Max(0, burn?.CurLayer ?? 0);
            BattleFightContent battle = BattleHelper.FightContent;
            int threshold = Math.Max(0, target.Data.GetAttributeValue(EHeroAttribute.POW));
            int gain = BurstStaggerGain(layers, threshold, enhanced);
            if (empowered) gain = (int)Math.Min(int.MaxValue, gain * 2L);
            int increase = Accumulate(fight, target, gain, threshold, holdThreshold: false, out bool full);
            if (full) await ApplyStun(fight, source, target, battle);
            ValennaKit.RewardBurst(source);
            LucioBattle.TremorBurst(source);

            await tremor.ChangeLayer(target, -1 - extraCost);
            if (burning > 0 && ReferenceEquals(target.GetBuff(StrikeProfiles.BurnId), burn))
                await burn.ChangeLayer(target, -1);

            if (scorch == null || target.IsDeath)
            {
                PresentBurst(source, target, increase, scorch == null ? null : 0);
                return;
            }

            int damage = ScorchBurstDamage(layers, burning, enhanced);
            if (empowered) damage = (int)Math.Min(int.MaxValue, damage * 2L);
            if (damage <= 0)
            {
                PresentBurst(source, target, increase, 0);
                return;
            }
            var fire = new DamageData { DamageType = EDamageType.Explosion, Value = damage.ToString() };
            var additional = new BurstHitNumbers.Scorch
            {
                Feedback = run?.Matches(source, target) == true ? run.Feedback : null,
                SourceType = EDamageSourceType.Buff, EnableChangeDamageValue = true
            };
            int result = Math.Max(0, BattleHelper.CalculationDamage(fire, source, target, additional));
            PresentBurst(source, target, increase, (int)ValennaBossBattle.BossDamage(target, (uint)result, fire, additional));
            var hit = new RoleHitData(fire, additional, result, 0, false) { Attacker = source, Target = target };
            Task applied = target.SetDamage((uint)result, hitData: hit);
            if (result > 0 && immediate)
                await contact.CreditKill(applied, target);
            else await applied;
        }

        private static void PresentBurst(BattleRole source, BattleRole target, int increase, int? scorchDamage)
        {
            var run = CurrentBurst.Value;
            if (run != null && run.Matches(source, target))
            {
                run.Feedback.Add(target, increase, scorchDamage);
                if (run.LastAttempt && !run.Feedback.SynchronizeDamage) run.Feedback.FinishTarget(target);
                return;
            }
            ValennaEventAudio.PlayBurst(source, 1);
            TremorBurstDisplay.Show(target, increase, scorchDamage, Time.unscaledTime)?.RefreshNumbers();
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

        // 雷横原生标记可能到后续受击才兑现。以这次受击实际执行的属性效果计数。
        [HarmonyPatch(typeof(BattleRole), nameof(BattleRole.TriggerBuffs), new[] { typeof(EBuffTriggerType), typeof(object[]) })]
        private static class DeferredLeiFeedback
        {
            private static void Prefix(BattleRole __instance, EBuffTriggerType __0, out (BurstRun Run, BurstRun Previous) __state)
            {
                __state = default;
                if (__0 != EBuffTriggerType.BeDamage_Before || BattleHelper.FightContent is not BattleFightContent battle ||
                    !Meters.TryGetValue(battle, out var meters) || __instance.GetBuff(LeiBurst) is not BuffData mark ||
                    !meters.LeiBursts.TryGetValue(mark, out var source)) return;
                var previous = CurrentBurst.Value;
                if (previous?.Matches(source, __instance) == true) return;
                var run = new BurstRun { Source = source, Target = __instance,
                    Feedback = new BurstFeedback(source, new[] { __instance }) };
                __state = (run, previous);
                CurrentBurst.Value = run;
            }

            private static void Postfix((BurstRun Run, BurstRun Previous) __state, ref Task __result)
            {
                if (__state.Run != null) __result = Finish(__result, __state.Run);
            }

            private static async Task Finish(Task original, BurstRun run)
            {
                try { await original; }
                finally { run.Feedback.FinishTarget(run.Target); }
            }

            private static void Finalizer((BurstRun Run, BurstRun Previous) __state)
            {
                if (__state.Run != null) CurrentBurst.Value = __state.Previous;
            }
        }

        [HarmonyPatch(typeof(Buff_RoleAttrOption), nameof(Buff_RoleAttrOption.OnAction))]
        private static class LeiBurstApplied
        {
            private static void Prefix(Buff_RoleAttrOption __instance, BuffData __0, BattleRole __1, object[] __2,
                out (BattleFightContent Battle, BattleRole Source, BattleRole GearOwner, RoleData Data, int Willpower, int Hp, LucioAttack Contact) __state)
            {
                __state = default;
                if (!BattleHelper.IsInBattle || __1?.Data == null || __0 == null || __0.CurLayer <= 0) return;

                // 雷横先施加引爆标记，直到伤害结算才执行强度或灼热的引爆属性变化。
                BattleFightContent battle = BattleHelper.FightContent;
                if (!IsLeiBurstEffect(__0.Id, __instance) || battle == null || !Meters.TryGetValue(battle, out StunMeters fight)) return;
                var run = __2 is { Length: 1 } ? __2[0] as BurstRun : null;
                if (run != null && (!ReferenceEquals(run, CurrentBurst.Value) || run.Target != __1)) return;
                var contact = run?.Contact;
                BattleRole source, gearOwner;
                if (run != null)
                {
                    source = run.Source;
                    gearOwner = LucioKit.Equipped(source, LucioKit.SwordId) || LucioKit.Equipped(source, LucioKit.CutlassId)
                        ? source : null;
                }
                else
                {
                    BuffData mark = __1.GetBuff(LeiBurst);
                    if (mark == null) return;
                    fight.LeiBursts.TryGetValue(mark, out source);
                    fight.LucioBursts.TryGetValue(mark, out gearOwner);
                    if (gearOwner != null) fight.LucioBursts.Remove(mark);
                }
                if (source == null && gearOwner == null) return;

                __state = (battle, source, gearOwner, __1.Data, __1.Data.GetAttributeValue(EHeroAttribute.POW), __1.Data.Hp.Value, contact);
            }

            private static void Postfix(BuffData __0, BattleRole __1,
                (BattleFightContent Battle, BattleRole Source, BattleRole GearOwner, RoleData Data, int Willpower, int Hp, LucioAttack Contact) __state, ref Task __result)
            {
                if (__state.Data == null) return;
                if (__0.Id == LeiScorch && __state.Hp > 0 && __state.Contact != null)
                    __result = __state.Contact.CreditKill(__result, __1);
                __result = RecordAfter(__result, __state.Source, __state.GearOwner, __1, __0.Id == LeiScorch, __state.Battle,
                    __state.Data, __state.Willpower, __state.Hp);
            }

            private static async Task RecordAfter(Task original, BattleRole source, BattleRole gearOwner, BattleRole target, bool scorching,
                BattleFightContent battle, RoleData data, int willpowerBefore, int hpBefore)
            {
                await original;
                if (battle == null || !ReferenceEquals(BattleHelper.FightContent, battle) ||
                    !ReferenceEquals(target.Data, data)) return;
                if (gearOwner != null) LucioBattle.TremorBurst(gearOwner);
                if (source == null) return;
                // 雷横直接降低意志。读取这次结算的实际降幅，并以本轮积累前的意志为条的上限。
                int gain = Math.Max(0, willpowerBefore - data.GetAttributeValue(EHeroAttribute.POW));
                StunMeters fight = Meters.GetValue(battle, _ => new StunMeters());
                int increase = Accumulate(fight, target, gain, willpowerBefore, holdThreshold: true, out bool full);
                PresentBurst(source, target, increase, scorching ? Math.Max(0, hpBefore - data.Hp.Value) : null);
                if (full) await ApplyStun(fight, source, target, battle);
            }
        }

        private static async Task Apply(BattleRole source, BattleRole target, BuffData incoming,
            bool showChangeTip, object[] arguments)
        {
            int id = incoming.Id;
            int layers = id == StrikeProfiles.ScorchTremorId
                ? Math.Max(0, incoming.CurLayer) : Math.Max(1, incoming.CurLayer);
            if (id == RetiredBurn)
            {
                await AddLayers(source, target, StrikeProfiles.BurnId, layers, showChangeTip, arguments);
                return;
            }

            StunMeters fight = Meters.GetValue(BattleHelper.FightContent, _ => new StunMeters());
            if (UsesLeiHeng(fight))
            {
                if (id == StrikeProfiles.TremorBurstId)
                {
                    bool triggered = CountLayers(target) > 0 && !target.HaveImmunizationBuff(LeiBurst);
                    BuffData mark = Singleton<ResManager>.Instance.BuffFactory.GetData(LeiBurst);
                    if (mark == null) return;
                    // 这是雷横在后续伤害结算读取的原生标记。按具体实例绑定，防止把其他来源算入。
                    if (triggered && source != null) fight.LeiBursts.Add(mark, source);
                    await target.AddBuff(source, mark, showChangeTip, arguments);
                    if (triggered) ValennaKit.RewardBurst(source);
                    return;
                }

                bool scorching = id == StrikeProfiles.ScorchTremorId || target.GetBuff(LeiScorch) != null;
                if (layers > 0)
                {
                    await AddLayers(source, target, LeiCount, layers, showChangeTip, arguments);
                    await AddLayers(source, target, scorching ? LeiScorch : LeiStrength, layers, showChangeTip, arguments);
                    if (CountLayers(target) > 0) TremorBurstDisplay.Watch(target);
                }
                else if (target.GetBuff(LeiStrength) != null && target.GetBuff(LeiScorch) == null)
                    await target.AddBuff(source, LeiScorch, showChangeTip, arguments);
                return;
            }

            if (id == StrikeProfiles.TremorBurstId)
            {
                await Burst(source, target, fight);
                return;
            }

            if (id == StrikeProfiles.TremorId && target.GetBuff(StrikeProfiles.ScorchTremorId) != null)
                id = StrikeProfiles.ScorchTremorId;
            if (id == StrikeProfiles.ScorchTremorId && !target.HaveImmunizationBuff(id))
            {
                BuffData normal = target.GetBuff(StrikeProfiles.TremorId);
                if (normal != null)
                {
                    layers = (int)Math.Min(int.MaxValue, (long)layers + normal.CurLayer);
                    await target.RemoveBuff(StrikeProfiles.TremorId, showChangeTip: false);
                }
            }
            if (layers > 0)
            {
                await AddLayers(source, target, id, layers, showChangeTip, arguments);
                if (CountLayers(target) > 0) TremorBurstDisplay.Watch(target);
            }
        }

        internal static async Task AddLayers(BattleRole source, BattleRole target, int id, int count,
            bool showChangeTip, object[] arguments)
        {
            if (target.HaveImmunizationBuff(id) || target.IsDeath) return;
            BuffData existing = target.GetBuff(id);
            if (existing != null)
            {
                await existing.ChangeLayer(target, count);
                return;
            }

            BuffData buff = Singleton<ResManager>.Instance.BuffFactory.GetData(id);
            if (buff?.Config == null) return;
            buff.CurLayer = buff.MaxLayer > 0 ? Math.Min(count, buff.MaxLayer) : count;
            BuffData previous = InternalGrant.Value;
            Task installation;
            try
            {
                InternalGrant.Value = buff;
                installation = target.AddBuff(source, buff, showChangeTip, arguments);
            }
            finally { InternalGrant.Value = previous; }
            await installation;
        }

        [HarmonyPatch(typeof(BuffHelper), nameof(BuffHelper.AddBuff),
            new[] { typeof(BattleRole), typeof(BattleRole), typeof(BuffData), typeof(bool), typeof(object[]) })]
        private static class RouteTremor
        {
            private static bool Prefix(BattleRole __0, BattleRole __1, BuffData __2, bool __3, object[] __4,
                ref Task __result)
            {
                if (__0?.Data == null || __2 == null || ReferenceEquals(__2, InternalGrant.Value)) return true;
                int id = __2.Id;
                if (id == LeiBurst && BattleHelper.IsInBattle && BattleHelper.FightContent != null &&
                    (LucioKit.Equipped(__1, LucioKit.SwordId) || LucioKit.Equipped(__1, LucioKit.CutlassId)) &&
                    CountLayers(__0) > 0 && !__0.HaveImmunizationBuff(LeiBurst))
                {
                    // 兼容其它技能直接施放雷横引爆。奖励等到原生标记实际结算才发。
                    var fight = Meters.GetValue(BattleHelper.FightContent, _ => new StunMeters());
                    fight.LucioBursts.GetValue(__2, _ => __1);
                }
                if (id != RetiredBurn && (!BattleHelper.IsInBattle || BattleHelper.FightContent == null ||
                    (id != StrikeProfiles.TremorId && id != StrikeProfiles.ScorchTremorId &&
                     id != StrikeProfiles.TremorBurstId))) return true;

                __result = Apply(__1, __0, __2, __3, __4);
                return false;
            }
        }

        [HarmonyPatch(typeof(BattleFightContent), nameof(BattleFightContent.Run))]
        private static class InitializeBattleMeters
        {
            private static void Prefix(BattleFightContent __instance, out bool __state)
            {
                __state = !__instance.IsRunning;
                if (__state) Meters.Remove(__instance);
            }

            private static void Postfix(BattleFightContent __instance, bool __state)
            {
                if (__state) TremorBurstDisplay.RefreshCombatants(__instance);
            }
        }

        [HarmonyPatch]
        private static class RefreshBattleMeters
        {
            private static IEnumerable<System.Reflection.MethodBase> TargetMethods()
            {
                yield return AccessTools.Method(typeof(BattleFightContent), nameof(BattleFightContent.UpdateCurrentWaveEnemies));
                yield return AccessTools.Method(typeof(BattleFightContent), nameof(BattleFightContent.TriggerEnemyAddedInBattle));
            }

            private static void Postfix(BattleFightContent __instance, ref Task __result) =>
                __result = RefreshAfter(__result, __instance);

            private static async Task RefreshAfter(Task original, BattleFightContent fight)
            {
                await original;
                TremorBurstDisplay.RefreshCombatants(fight);
            }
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
        private BattleRole _opposingValenna;
        private RectTransform _overlay;
        private RectTransform _numbersOverlay;
        private RectTransform _stunBadge;
        private BuffData _burstStun;

        private sealed class GainPopup
        {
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
            internal float Height => NumberHalfHeight + NoticeOffset + NoticeHalfHeight;
        }

        internal static void RefreshCombatants(BattleFightContent fight)
        {
            if (!BattleHelper.IsInBattle || !fight.IsRunning || !ReferenceEquals(fight, BattleHelper.FightContent)) return;

            BattleRole alliedValenna = fight.Allies.Find(IsValennaCombatant);
            BattleRole enemyValenna = fight.CurWaveEnemies.Find(IsValennaCombatant);
            foreach (BattleRole enemy in fight.CurWaveEnemies)
                WatchCombatant(fight, enemy, alliedValenna);
            foreach (BattleRole ally in fight.Allies)
                WatchCombatant(fight, ally, enemyValenna);
        }

        private static bool IsValennaCombatant(BattleRole role) => IsTargetable(role) &&
            (ValennaPlugin.IsValennaPartner(role) || ValennaPlugin.HasPalermo(role));

        private static bool IsTargetable(BattleRole role) => StrikeSequence.CanHit(role) && !role.IsRemoved;

        private static void WatchCombatant(BattleFightContent fight, BattleRole target, BattleRole opposingValenna)
        {
            if (!IsTargetable(target) || target.Model == null) return;
            TremorBurstDisplay display = opposingValenna != null ? GetDisplay(target) :
                target.Model.GetComponent<TremorBurstDisplay>();
            if (display != null && display.Matches(fight, target)) display._opposingValenna = opposingValenna;
        }

        internal static void Watch(BattleRole target) => GetDisplay(target);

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
            float progress = alive ? ValennaTremor.StunProgress(_fight, _target) : 0f;
            bool showGauge = alive &&
                (progress > 0f || ValennaTremor.CountLayers(_target) > 0 || IsTargetable(_opposingValenna));
            if (showGauge) UpdateGauge(progress);
            else HideGauge();
            // 看本次引爆实际挂上的昏迷。其它来源的昏迷和移除后重挂的昏迷各自独立。
            bool stunned = IsBurstStunned();
            if (_gains.Count > 0 || stunned || _stunBadge != null) UpdatePopups(stunned);
            if (!showGauge && _gains.Count == 0 && !stunned) Close();
        }

        private bool IsBurstStunned() => _burstStun != null && !_burstStun.DisableBuff && IsTargetable(_target) &&
            ReferenceEquals(_target.GetBuff(StrikeProfiles.StunnedId), _burstStun);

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
                float wobble = Mathf.Sin(age * 63f) * 8f * (1f - Mathf.Clamp01(age / 0.44f));
                popup.Numbers.anchoredPosition = position;
                popup.Notice.anchoredPosition = position + new Vector2(wobble, -popup.NoticeOffset) * scale;
                popup.NumberFade.alpha = popup.NoticeFade.alpha =
                    1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.56f, GainDuration, age));
                popup.Numbers.localScale = popup.Notice.localScale = Vector3.one * scale;
                rowTop -= (popup.Height + BurstRowGap) * scale;
            }
        }

        private void BuildOverlay()
        {
            var node = new GameObject("ValennaTremorOverlay", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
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
            popup.Numbers = NewRect("ValennaTremorNumbers", _numbersOverlay);
            popup.NumberFade = FadeGroup(popup.Numbers);
            float availableWidth = popup.ScorchDamage.HasValue ? NumberColumnWidth : 2f * NumberColumnWidth;
            var gain = BuildNumber(popup.Numbers, popup.Value, 66, Ink, Gold, StrikeArt.StaggerNib, availableWidth);
            Vector2 size = gain.Size;
            if (popup.ScorchDamage is int damage)
            {
                var heat = BuildNumber(popup.Numbers, damage, 54, new Color32(142, 36, 30, 255), Color.white,
                    StrikeArt.ScorchBurstIcon, availableWidth);
                gain.Row.anchoredPosition = new Vector2(-(heat.Size.x + NumberColumnGap) * 0.5f, 0f);
                heat.Row.anchoredPosition = new Vector2((gain.Size.x + NumberColumnGap) * 0.5f, 0f);
                size = new Vector2(gain.Size.x + NumberColumnGap + heat.Size.x, Mathf.Max(gain.Size.y, heat.Size.y));
            }

            popup.Notice = NewRect("BurstNotice", _overlay);
            popup.NoticeFade = FadeGroup(popup.Notice);
            Text notice = NewLabel(popup.Notice, ValennaText.IsEnglish ? "Tremor Burst!" : "震颤引爆！",
                PopupFont(), 25, Gold, Ink, 1.6f);
            PositionWithIcon(notice, StrikeArt.TremorBurstIcon, 24f, 0f);
            popup.NumberHalfHeight = size.y * 0.5f;
            popup.HalfWidth = Mathf.Max(size.x * 0.5f, (notice.rectTransform.sizeDelta.x + 28f) * 0.5f + 8f);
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
                _stunBadge = NewRect("ValennaStaggered", _overlay);
                NewIcon(_stunBadge, StrikeArt.StaggerBadge, Vector2.zero, new Vector2(144f, 144f));
                Text caption = NewLabel(_stunBadge, ValennaText.IsEnglish ? "STAGGERED" : "陷入混乱",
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
            if (_gaugeBorder == null) _gaugeBorder = NewGaugeLayer("ValennaStunBorder");
            if (_gaugeTrack == null) _gaugeTrack = NewGaugeLayer("ValennaStunTrack");
            if (_gaugeFill == null) _gaugeFill = NewGaugeLayer("ValennaStunFill");

            PlaceGaugeLayer(_gaugeBorder, body, view, center, gaugeWidth, gaugeHeight, 12,
                new Color32(67, 40, 25, 255));
            float innerWidth = gaugeWidth - 2f * border;
            float innerHeight = gaugeHeight - 2f * border;
            PlaceGaugeLayer(_gaugeTrack, body, view, center, innerWidth, innerHeight, 13,
                new Color32(27, 19, 23, 235));
            _gaugeFill.enabled = progress > 0f;
            if (progress <= 0f) return;

            bool scorching = ValennaTremor.IsScorching(_target) || _scorching;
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
