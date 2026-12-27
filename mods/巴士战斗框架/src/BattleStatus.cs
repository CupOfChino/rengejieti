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
namespace BusCombat
{
    public interface IBurstContact
    {
        BattleRole Actor { get; }
        Task CreditKill(Task damage, BattleRole target);
    }

    public static class StatusHooks
    {
        public static event Action<BattleRole> BurstRewarded;
        internal static void RewardBurst(BattleRole role)
        {
            var handlers = BurstRewarded;
            if (handlers == null) return;
            foreach (Action<BattleRole> callback in handlers.GetInvocationList())
            {
                try { callback(role); }
                catch (Exception error) { BusPlugin.LogError(error.ToString()); }
            }
        }
    }

    public static class BattleStatus
    {
        public const int TremorId = 97264001, ScorchTremorId = 97264002, TremorBurstId = 97264003;
        public const int AttackUpId = 97264004, ProtectionId = 97264005, AttackLevelId = 97264006;
        public const int HasteId = 97264007, BindId = 97264008, PowerDownId = 97264009, BreathId = 97264010;
        public const int AttackLevelDownId = 97264011, DefenceLevelId = 97264012, DefenceLevelDownId = 97264013, PowerUpId = 97264014;
        public const int StrongId = 97264015, SinkingId = 97264016, VulnerableId = 97264017, ShinId = 97264018, KarmaId = 97264019;
        public const int RuptureId = 97264020, ClashPowerUpId = 97264021, ClashPowerDownId = 97264022;
        public const int WeakId = 97264023, EnduranceId = 97264024, DisarmId = 97264025;
        public const int ChargeId = 97264026, SupportDefenseId = 97264027;
        public const int SteadfastId = 97264028;
        public const int HeatDeviceId = 97264029, BloodBarrierId = 97264030, BloodShieldId = 97264031, AmpuleId = 97264032;
        public const int LastId = AmpuleId;

        // 仅供绕过原生伤害骰、由作者自行预掷的攻击使用。原生骰已在 CalculationDamage 内处理。
        public static int DamageDieSides(BattleRole source, BattleRole target, int sides) =>
            Steadfast.LimitSides(source, target, sides);
        // 流血、烧伤复用原生流血与燃烧，按原生叠层规则添加。
        public const int BleedId = 103, BurnId = 104, StunnedId = 101;

        internal static bool CanHit(BattleRole role) => role?.Data != null && !role.IsDeath && !role.IsEscape && !role.IsRemoved;
        public static int Layers(BattleRole role, int id)
        {
            BuffData status = role?.Data?.BuffList == null ? null : role.GetBuff(id);
            return status == null || status.DisableBuff ? 0 : Math.Max(0, status.CurLayer);
        }

        // 震颤的合并、转化必须经过 AddBuff，不能直接改 CurLayer。
        public static async Task Grant(BattleRole source, BattleRole target, int id, int count = 1,
            bool showChangeTip = true, object[] arguments = null)
        {
            if (id is BleedId or BurnId)
            {
                if (BattleHelper.IsInBattle)
                    for (int i = 0; i < count && CanHit(target); i++)
                        await target.AddBuff(source, id, showChangeTip, arguments);
                return;
            }
            if (id < TremorId || id > LastId) throw new ArgumentOutOfRangeException(nameof(id));
            await GrantLayers(source, target, id, count, showChangeTip, arguments);
        }

        // 兼容旧表号和模组自定义状态，保留首次安装与追加层数的原生判定。
        public static async Task GrantLayers(BattleRole source, BattleRole target, int id, int count,
            bool showChangeTip, object[] arguments)
        {
#if DEP_CURRENT
            if (id == AmpuleId)
                throw new ArgumentException("安瓿需要通过 BattleSupport.ConfigureAmpules 登记受益人和救援规则。", nameof(id));
#endif
            var set = StatusSet.Find(id);
            if (count <= 0 || !CanHit(target) || !BattleHelper.IsInBattle) return;
            if (id == set?.Burst)
            {
                await Tremor.BurstBatch(set, source, target, count);
                return;
            }
            if (id == set?.Tremor || id == set?.Scorch)
            {
#if DEP_CURRENT
                BuffData fresh = await Singleton<ResManager>.Instance.BuffFactory.GetData(id);
#else
                BuffData fresh = Singleton<ResManager>.Instance.BuffFactory.GetData(id);
#endif
                if (fresh?.Config == null) return;
                fresh.CurLayer = count;
#if DEP_CURRENT
                await Tremor.Apply(source, target, fresh, showChangeTip, arguments);
#else
                await target.AddBuff(source, fresh, showChangeTip, arguments);
#endif
                return;
            }
            await Tremor.AddLayers(source, target, id, count, showChangeTip, arguments);
            if (id == SteadfastId) Steadfast.ReportGrant(target);
        }

    }
}
