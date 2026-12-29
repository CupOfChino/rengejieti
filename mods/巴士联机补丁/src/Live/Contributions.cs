using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using MOD;

namespace BusCoop
{
    // 只记这场战斗在房主端实际加上的量。状态天然消耗时先消耗补丁的份额。
    internal sealed class Contributions
    {
        sealed class Share
        {
            internal string Scope;
            internal BattleRole Target;
            internal BuffData Buff;
            internal string Key;
            internal int Count;
            internal bool Cause;
        }

        readonly List<Share> parts = new();
        readonly Action<string> warn;
        readonly string prefix = "BusCoop." + Guid.NewGuid().ToString("N") + ".";
        int seq;
        readonly Func<bool> sameWorld;
        internal Contributions(Action<string> log, Func<bool> sameWorld = null)
        {
            warn = log;
            this.sameWorld = sameWorld;
        }

        internal static bool Cause(int type) => type is 2 or 5 or 11 or 13;
        internal static bool Magic(int type) => type is 5 or 6 or 13 or 14;
        internal static int Sign(int type) => type is 3 or 6 or 11 or 13 ? -1 : 1;
        internal static bool Decays(BuffTableData config) =>
            config?.Events?.Any(e => e?.Funcs?.Any(opt => opt is Buff_BuffLayerOption) == true) == true;

        internal async Task Percent(string scope, BattleRole target, int type, int layers)
        {
            if (sameWorld?.Invoke() == false || layers <= 0 || !Profiles.Preset(type) || parts.Any(p => p.Target == target && p.Scope == scope)) return;
            var s = new Share { Scope = scope, Target = target, Cause = Cause(type), Key = prefix + ++seq };
            var data = new DamageChangePercentTransferData
            {
                RoleKey = target.Data.Key, SourceKey = s.Key, ChangePercent = Sign(type) * layers / 10f,
                DamageTypes = new List<EDamageType> { Magic(type) ? EDamageType.Magic : EDamageType.Ordinary }
            };
            // 等价于原版 Buff_ChangeAddOrReducePercentOption 的房主分支。每项独立来源，避免覆盖另一颗心。
            parts.Add(s);
            await CoreHelper.NetworkSyncMethod(target, s.Cause ? "NetworkAddCauseDamageChangePercentData" :
                "NetworkAddBeDamagedData", "", new List<object> { data }, null);
        }

        internal void Spent(BuffData buff, int lost)
        {
            if (lost <= 0) return;
            foreach (var p in parts)
            {
                if (p.Buff != buff || p.Count <= 0) continue;
                int n = Math.Min(lost, p.Count);
                p.Count -= n;
                lost -= n;
                if (lost == 0) break;
            }
        }

        internal async Task Layers(string scope, BattleRole target, BattleRole source, int id, int amount)
        {
            if (sameWorld?.Invoke() == false || amount <= 0 || id == 880901 || id <= 0) return;
            var old = target.GetBuff(id);
            int before = old?.CurLayer ?? 0;
            if (old != null && old.Config?.OverlayType != EBuffOverlyingType.OverlyLayer) return;
            if (old == null) await target.AddBuff(source, id);
            if (sameWorld?.Invoke() == false) return;
            var current = target.GetBuff(id);
            if (current == null || (old != null && old != current)) return;
            bool stack = current.Config?.OverlayType == EBuffOverlyingType.OverlyLayer;
            int need = amount - (old == null ? 1 : 0);
            try
            {
                if (stack && need > 0) await current.ChangeLayer(target, need, true, false);
            }
            finally
            {
                int gain = stack ? current.CurLayer - before : 1;
                if (scope != null && gain > 0 && current == target.GetBuff(id))
                {
                    var slot = parts.Find(x => x.Buff == current && x.Scope == scope && x.Key == current.SourceKey);
                    if (slot == null) parts.Add(new Share { Scope = scope, Target = target, Buff = current,
                        Key = current.SourceKey, Count = gain });
                    else slot.Count += gain;
                }
            }
        }

        internal async Task Release(string scope = "", BattleRole only = null)
        {
            foreach (var part in parts.ToArray())
            {
                if (sameWorld?.Invoke() == false) return;
                if (!part.Scope.StartsWith(scope, StringComparison.Ordinal) || (only != null && part.Target != only)
                    || !parts.Remove(part)) continue;
                var target = part.Target;
                try
                {
                    if (target?.Data == null) continue;
                    var buff = part.Buff;
                    if (buff == null)
                    {
                        await CoreHelper.NetworkSyncMethod(target, part.Cause ? "NetworkRemoveCauseDamageChangePercentData" :
                            "NetworkRemoveBeDamagedData", "", new List<object> { target.Data.Key, part.Key }, null);
                        continue;
                    }
                    if (part.Count <= 0 || target.GetBuff(buff.Id) != buff || buff.SourceKey != part.Key ||
                        string.IsNullOrEmpty(part.Key)) continue;
                    if (buff.CurLayer > part.Count)
                    {
                        adjusting.Add(buff);
                        try { await buff.ChangeLayer(target, -part.Count, false, false); }
                        finally { adjusting.Remove(buff); }
                    }
                    else await target.RemoveBuff(buff.Id, false, part.Key);
                }
                catch (Exception ex) { warn("回收战斗效果失败 " + ex.GetType().Name); }
            }
        }
        readonly HashSet<BuffData> adjusting = new();
        internal bool Observing(BuffData buff) => !adjusting.Contains(buff) &&
            parts.Exists(p => p.Buff == buff && p.Count > 0);
    }
}
