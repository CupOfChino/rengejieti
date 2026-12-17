using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Reflection.Emit;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using GamePlayEvent;
using HarmonyLib;
using MOD;
using UnityEngine;
namespace CustomBattleBg.Status
{
    public interface IBurstContact
    {
        BattleRole Actor { get; }
        Task CreditKill(Task damage, BattleRole target);
    }

    public interface IBurstHit { Tremor.BurstFeedback Feedback { get; } }

    public static class StatusHooks
    {
        public static event Action<BattleRole> BurstRewarded;
        public static event Action<BattleRole> GearTriggered;
        internal static void RewardBurst(BattleRole role) => BurstRewarded?.Invoke(role);
        internal static void GearBurst(BattleRole role) => GearTriggered?.Invoke(role);
        // 旧版角色插件会在加载时写入此字段。装备奖励现由 GearTriggered 的订阅者自行判定。
        public static Func<BattleRole, bool> HasBurstGear;
        public static Func<BattleRole, bool> ShowsMeter;
        public static Func<BattleRole, BuffData> HudMark;
        public static int PinnedBuffId = -1;
        public static Func<BattleRole, uint, DamageData, DamageAdditionalData, uint> PreviewDamage;
        public static Action<BattleRole, int> BurstSound;
        public static Func<int, bool> IsAttackSkill;
        public static Func<DiceResultData, List<DiceResultData>, bool, int> BattleBonus;
        public static Func<BattleRole, CheckDiceData, int> ExploreBonus;
        public static Func<DiceResultData, List<DiceResultData>, bool> IsOpposed;
        public static Func<DamageAdditionalData, BattleRole, BattleRole, DamageData, DamageBonus> Bonus;
        public static Func<int, DamageAdditionalData, int> FinalDamage;
    }

    public struct DamageBonus
    {
        public int Flat, Outgoing, Incoming;
        public bool Half, ExcludeAttackLevel;
    }

    public static class BattleStatus
    {
        public const int BreathId = 885131, TremorId = 885132, LegacyBurnId = 885133, ScorchTremorId = 885134;
        public const int TremorBurstId = 885148, DamageUpId = 885153, BindId = 885205;
        public const int AttackLevelId = 885333, ProtectionId = 885336, HasteId = 885337, PowerDownId = 885339;
        public const int BurnId = 104, StunnedId = 101;

        internal static bool CanHit(BattleRole role) => role?.Data != null && !role.IsDeath && !role.IsEscape;
#if DEP_CURRENT
        internal static readonly DomainStates Rules = new();
        internal sealed class DomainStates : BusCombat.StatusSet
        {
            public DomainStates() : base(BreathId, TremorId, ScorchTremorId, TremorBurstId,
                DamageUpId, BindId, AttackLevelId, ProtectionId, HasteId, PowerDownId) { }

            public override bool AttackSkill(int id) => StatusHooks.IsAttackSkill?.Invoke(id) == true;
            public override bool Opposed(DiceResultData dice, List<DiceResultData> rolls, bool fallback) =>
                StatusHooks.IsOpposed?.Invoke(dice, rolls) ?? fallback;
            public override int BattleBonus(DiceResultData dice, List<DiceResultData> rolls, bool opposed) =>
                StatusHooks.BattleBonus?.Invoke(dice, rolls, opposed) ?? 0;
            public override int ExploreBonus(BattleRole role, CheckDiceData data) =>
                StatusHooks.ExploreBonus?.Invoke(role, data) ?? 0;
            public override BusCombat.StatusDamageBonus Bonus(DamageAdditionalData extra, BattleRole source, BattleRole target, DamageData data)
            {
                var bonus = StatusHooks.Bonus?.Invoke(extra, source, target, data) ?? default;
                return new BusCombat.StatusDamageBonus { Flat = bonus.Flat, Outgoing = bonus.Outgoing,
                    Incoming = bonus.Incoming, Half = bonus.Half, ExcludeAttackLevel = bonus.ExcludeAttackLevel };
            }
            public override int BeforeArmor(int damage, DamageAdditionalData extra) =>
                StatusHooks.FinalDamage?.Invoke(damage, extra) ?? damage;
            public override void RewardBurst(BattleRole source)
            {
                StatusHooks.RewardBurst(source);
                StatusHooks.GearBurst(source);
            }
            public override DamageAdditionalData ScorchHit(BusCombat.IBurstFeedback feedback) =>
                new BurstHitNumbers.Scorch { Feedback = feedback as CustomBattleBg.Status.Tremor.BurstFeedback };
            public override int PreviewDamage(BattleRole target, int damage, DamageData data, DamageAdditionalData extra) =>
                (int)(StatusHooks.PreviewDamage?.Invoke(target, (uint)damage, data, extra) ?? (uint)damage);
            public override void Watch(BattleRole target) => TremorBurstDisplay.Watch(target);
            public override void TrackStun(BattleRole target, BuffData stun) => TremorBurstDisplay.TrackStun(target, stun);
            public override void Refresh(BattleFightContent fight) => TremorBurstDisplay.RefreshCombatants(fight);
            public override BusCombat.IBurstFeedback Feedback(BattleRole source, BattleRole target) =>
                new CustomBattleBg.Status.Tremor.BurstFeedback(source, new[] { target });
        }

        public static int Layers(BattleRole role, int id) => BusCombat.BattleStatus.Layers(role, id);

        public static Task Grant(BattleRole source, BattleRole target, int id, int count = 1,
            bool showChangeTip = true, object[] arguments = null) =>
            BusCombat.BattleStatus.GrantLayers(source, target, id == LegacyBurnId ? BurnId : id,
                count, showChangeTip, arguments);
#else
        public static int Layers(BattleRole role, int id)
        {
            BuffData status = role?.Data?.BuffList == null ? null : role.GetBuff(id);
            return status == null || status.DisableBuff ? 0 : Math.Max(0, status.CurLayer);
        }

        // 震颤的合并、转化和引爆必须经过 AddBuff，不能直接改 CurLayer。
        public static async Task Grant(BattleRole source, BattleRole target, int id, int count = 1,
            bool showChangeTip = true, object[] arguments = null)
        {
            if (count <= 0 || !CanHit(target) || !BattleHelper.IsInBattle) return;
            if (id == TremorBurstId)
            {
                await Tremor.BurstBatch(source, target, count);
                return;
            }
            if (id is TremorId or ScorchTremorId or LegacyBurnId)
            {
                BuffData fresh = Singleton<ResManager>.Instance.BuffFactory.GetData(id);
                if (fresh?.Config == null) return;
                fresh.CurLayer = count;
                await target.AddBuff(source, fresh, showChangeTip, arguments);
                return;
            }
            await Tremor.AddLayers(source, target, id, count, showChangeTip, arguments);
        }
#endif

        internal static void Install(Harmony harmony)
        {
#if DEP_CURRENT
            Rules.Register();
#endif
            var patches = typeof(BattleStatus).Assembly.GetTypes()
                .Where(t => t.Namespace == typeof(BattleStatus).Namespace && t.IsDefined(typeof(HarmonyPatch), false))
                .OrderBy(t => t.FullName, StringComparer.Ordinal).ToArray();
            foreach (var patch in patches)
                harmony.CreateClassProcessor(patch).Patch();
            if (Singleton<LocalizationHandler>.HasInstance &&
                Singleton<LocalizationHandler>.Instance.Data?.LocalizationMaps?.Count > 0)
                StatusText.Register(Singleton<LocalizationHandler>.Instance);
            CustomBattleBgPlugin.LogInfo($"共享状态已加载，挂载 {patches.Length} 组补丁");
        }
    }
}
