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

        internal static void Install(Harmony harmony)
        {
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
