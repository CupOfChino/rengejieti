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
        public const int BurnId = 104, StunnedId = 101;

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
            if (id < TremorId || id > BreathId) throw new ArgumentOutOfRangeException(nameof(id));
            if (count <= 0 || !CanHit(target) || !BattleHelper.IsInBattle) return;
            if (id == TremorBurstId)
            {
                await Tremor.BurstBatch(source, target, count);
                return;
            }
            if (id is TremorId or ScorchTremorId)
            {
                BuffData fresh = Singleton<ResManager>.Instance.BuffFactory.GetData(id);
                if (fresh?.Config == null) return;
                fresh.CurLayer = count;
                await target.AddBuff(source, fresh, showChangeTip, arguments);
                return;
            }
            await Tremor.AddLayers(source, target, id, count, showChangeTip, arguments);
        }

    }
}
