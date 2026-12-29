using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game;
using MOD;
using UnityEngine;

namespace BetterSpellVfx
{
    public sealed partial class Entry
    {
        sealed class SpellStatus
        {
            internal BattleRole Role;
            internal int Id, Layers;
            internal float Start, Changed;
            internal BuffData Buff;
        }
        sealed class PendingStatus
        {
            internal object Option, Source;
            internal BattleRole Target;
            internal int Id, Layers, Rounds;
            internal BuffData Before;
            internal Task Work;
        }
        readonly List<SpellStatus> statuses = new();
        readonly List<PendingStatus> pendingStatuses = new();
        float nextStatusCheck, nextStatusScan;

        static bool MatchesStatus(int spell, int buff) => spell switch
        {
            2 => buff == 202, 5 => buff == 131, 6 => buff == 115, 7 => buff is 132 or 112,
            8 => buff is 128 or 656, 9 => buff is 163 or 337, 10 => buff is 113 or 656,
            11 => buff is 133 or 125, 12 => buff == 120, 13 => buff == 134, 19 => buff == 637,
            22 => buff == 871, 23 => buff == 872, 24 => buff == 873, 26 => buff == 882,
            27 => buff == 886, 28 => buff is 692 or 627, 29 => buff == 1050,
            30 => buff is 1052 or 1053, 31 => buff == 1054, 32 => buff is >= 1055 and <= 1058,
            33 => buff == 1059, 34 => buff == 1030, _ => false
        };
        // 存档没有通用状态的法术来源，读档后只恢复原版法术专用状态。
        static bool CanRestore(int id) => id is 115 or 120 or 131 or 132 or 133 or 134 or 202 or 337
            or 637 or 871 or 872 or 873 or 882 or 886 or 1030 or 1050 or >= 1052 and <= 1060;

        static bool SameBuff(BuffData a, BuffData b) => ReferenceEquals(a, b) ||
            (a != null && b != null && !string.IsNullOrEmpty(a.SourceKey) && a.SourceKey == b.SourceKey);

        static BuffData Held(BattleRole role, int id, BuffData expected = null)
        {
            var list = role?.Data?.BuffList;
            if (list != null)
                foreach (var b in list)
                    if (b != null && b.Id == id && (expected == null || SameBuff(expected, b))) return b;
            return null;
        }

        // 读取游戏刚刚选出的真实目标，不自行重新掷骰、选人或调用状态回调。
        void StatusTargets(object obj, object[] args, ref object result)
        {
            if (result is not List<BattleRole> targets || targets.Count == 0) return;
            try
            {
                int id;
                if (obj is BattleSkillEvent.BuffChangeOption opt && args[0] is BattleActiveBehaviorData action &&
                    opt.ChangeType is EAddChangeMode.Add or EAddChangeMode.SetLayer)
                {
                    var cast = FindCast(action.Self, action.MagicData?.Id ?? 0);
                    if (cast == null || cast.Action != action || !MatchesStatus(cast.Id, opt.BuffId)) return;
                    id = opt.BuffId;
                    if (cast.Id == 32 && id >= 1055 && id <= 1058) cast.Tarot = id;
                }
                else if (obj is Buff_BuffChangeOption child && args[0] is BuffData parent &&
                    child.ChangeType == EAddChangeMode.Add && !CoreHelper.IsInNetworkWorld)
                {
                    id = child.BuffId;
                    if (!(parent.Id == 882 && id == 871 || parent.Id == 1059 && id is 1060 or 112 ||
                          parent.Id == 1060 && id == 112)) return;
                }
                else return;
                foreach (var target in targets)
                {
                    if (target == null) continue;
                    var old = Held(target, id);
                    pendingStatuses.Add(new PendingStatus { Option = obj, Source = args[0], Target = target, Id = id,
                        Before = old, Layers = old?.CurLayer ?? 0, Rounds = old?.EffectRounds ?? 0 });
                }
            }
            catch (Exception e) { Warn("状态目标读取失败 " + e.GetType().Name); }
        }

        void StatusApplied(object obj, object[] args, ref object result)
        {
            if (result is not Task work) return;
            foreach (var p in pendingStatuses)
                if (p.Work == null && p.Option == obj && p.Source == args[0]) p.Work = work;
        }

        static bool Available(BattleRole role) => role != null && !role.IsDeath && !role.IsEscape &&
            !role.IsRemoved && role.CurFightContent?.IsFightOver != true;
        // Single、Replace 和 None 的正常层数是零。Duration=0 也可能靠层数或特殊事件耗尽。
        static int VisibleLayers(BuffData buff)
        {
            if (buff == null || buff.DisableBuff || buff.Config == null) return 0;
            return buff.Config.OverlayType == EBuffOverlyingType.OverlyLayer ? Math.Max(0, buff.CurLayer) : 1;
        }

        void Watch(BattleRole role, BuffData buff, float now)
        {
            if (!Available(role)) return;
            int layers = VisibleLayers(buff);
            if (layers == 0) return;
            foreach (var s in statuses)
                if (s.Role == role && s.Id == buff.Id)
                {
                    if (!SameBuff(s.Buff, buff)) s.Start = s.Changed = now;
                    else if (s.Layers != layers) s.Changed = now;
                    s.Buff = buff;
                    s.Layers = layers;
                    return;
                }
            statuses.Add(new SpellStatus { Role = role, Buff = buff, Id = buff.Id,
                Layers = layers, Start = now, Changed = now });
        }

        void RestoreStatuses(BattleRole role, float now)
        {
            var list = role?.Data?.BuffList;
            if (list == null) return;
            foreach (var b in list)
                if (b != null && CanRestore(b.Id)) Watch(role, b, now);
        }

        void TrackStatuses()
        {
            float now = Time.time;
            for (int i = pendingStatuses.Count - 1; i >= 0; i--)
            {
                var p = pendingStatuses[i];
                if (p.Work != null && !p.Work.IsCompleted) continue;
                pendingStatuses.RemoveAt(i);
                if (p.Work?.Status != TaskStatus.RanToCompletion) continue;
                var current = Held(p.Target, p.Id);
                if (current != null && (!SameBuff(p.Before, current) || current.CurLayer > p.Layers ||
                    current.EffectRounds < p.Rounds)) Watch(p.Target, current, now);
            }
            if (now < nextStatusCheck) return;
            nextStatusCheck = now + .12f;
            if (CoreHelper.IsInNetworkWorld) { statuses.Clear(); return; }
            for (int i = statuses.Count - 1; i >= 0; i--)
            {
                var s = statuses[i];
                var b = Available(s.Role) ? Held(s.Role, s.Id, s.Buff) : null;
                int layers = VisibleLayers(b);
                if (layers == 0) { statuses.RemoveAt(i); continue; }
                s.Buff = b;
                if (s.Layers != layers) { s.Layers = layers; s.Changed = now; }
            }
            if (now < nextStatusScan) return;
            nextStatusScan = now + .6f;
            if (!CoreHelper.IsInExplore) return;
            var player = CoreHelper.ControlledRoleInfo;
            var fight = player?.CurFightContent;
            if (fight == null) { RestoreStatuses(player, now); return; }
            if (fight.IsFightOver) return;
            var allies = fight.Allies;
            var enemies = fight.CurWaveEnemies;
            if (allies != null) foreach (var r in allies) RestoreStatuses(r, now);
            if (enemies != null) foreach (var r in enemies) RestoreStatuses(r, now);
        }

        void ClearStatuses()
        {
            statuses.Clear();
            pendingStatuses.Clear();
            nextStatusCheck = nextStatusScan = 0;
        }
    }
}
