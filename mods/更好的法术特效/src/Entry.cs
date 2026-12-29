using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using MOD;
using ProjectX.Modding;

namespace BetterSpellVfx
{
    public sealed partial class Entry : IProjectXModWithContext
    {
        const string Owner = "cupofchino.BetterSpellVfx";
        const string Role = "Game.BattleRole", Roles = "System.Collections.Generic.List`1<Game.BattleRole>";
        const string ReadOnlyRoles = "System.Collections.Generic.IReadOnlyList`1<Game.BattleRole>";
        const string SourceFx = "Effect/Prefabs/FX_Role_Obliviate", TargetFx = SourceFx + "_Target";
        ModContext context;
        readonly HashSet<string> warnings = new();

        // 只读原生任务的完成状态，不改写它们。一次行动会有多段施法，一个法术还可追加独立伤害。
        sealed class Cast
        {
            internal BattleActiveBehaviorData Action;
            internal BattleRole Source;
            internal int Id;
            internal Task Lifetime, Chant;
            internal List<BattleRole> Targets;
            internal EffectShowData Opening;
            internal int Tarot;
            internal bool Replaced;
            internal bool Active => Lifetime == null || !Lifetime.IsCompleted;
        }
        sealed class Hit
        {
            internal DamageData Damage;
            internal BattleRole Source;
            internal List<BattleRole> Targets;
            internal Task Lifetime;
        }
        readonly List<Cast> casts = new();
        readonly List<Hit> hits = new();

        public void OnLoad(ModContext ctx)
        {
            if (context != null) return;
            context = ctx;
            try
            {
                void Bind(string type, string name, string[] args, ModPrefixHandler before, ModPostfixHandler after = null)
                {
                    if (!ModHooks.Register(type, name, prefix: before, postfix: after, parameterTypeNames: args, owner: Owner))
                        throw new MissingMethodException(type, name);
                }
                const string flag = "System.Boolean", cb = "MOD.EventModifier";
                Bind("BattleActiveBehaviorData", "RunAfterTargetResolution",
                    new[] { "System.Action`1<BattleActiveBehaviorData>" }, BeforeAction, AfterAction);
                Bind("Game.SkillData.MagicSkillData", "PlayMagicAnimAndAudio", new[] { Role, Roles }, BeforeCast, AfterCast);
                Bind("MOD.DamageData", "Play", new[] { Role, Roles, cb, flag, flag, "Game.SkillData.BattleSkillData",
                    ReadOnlyRoles, cb, cb, cb, ReadOnlyRoles }, BeforeDamage, AfterDamage);
                Bind("GameplayPresentationSync", "PlayRolePathFx",
                    new[] { "RoleModel", "System.String", flag, "ERolePointType", "System.Single" }, BeforePath);
                Bind("MOD.PlayRoleEffectData", "Play", new[] { Role, Roles }, BeforeClip);
                const string action = "BattleActiveBehaviorData", param = "BattleSkillEvent.ParamTransmitionData";
                Bind("BattleSkillEvent.BattleSkillBaseOption", "GetTargets",
                    new[] { action, "BattleSkillEvent.ETargetType", param, flag }, null, StatusTargets);
                Bind("BattleSkillEvent.BuffChangeOption", "Run", new[] { action, param }, null, StatusApplied);
                Bind("MOD.BaseBuffOption", "GetTargets", new[] { "BuffData", Role,
                    "MOD.BaseBuffOption/EBuffOptionTargetType", "MOD.BaseBuffOption/BuffTargetAdditionalData" },
                    null, StatusTargets);
                Bind("MOD.Buff_BuffChangeOption", "OnAction", new[] { "BuffData", Role, "System.Object[]" },
                    null, StatusApplied);
                ModLifecycleEvents.OnEnterWorld += ResetStage;
                ModLifecycleEvents.OnLeaveWorld += ResetStage;
                ModLifecycleEvents.OnEnterHall += ResetStage;
                ctx.Host.AddLateUpdateListener(Late);
                ctx.Logger.Info("[BetterSpellVfx] 已接入原版法术演出");
            }
            catch { OnUnload(); throw; }
        }

        public void OnUnload()
        {
            var ctx = context;
            if (ctx == null) return;
            ModLifecycleEvents.OnEnterWorld -= ResetStage;
            ModLifecycleEvents.OnLeaveWorld -= ResetStage;
            ModLifecycleEvents.OnEnterHall -= ResetStage;
            try { ModHooks.UnregisterOwner(Owner); }
            finally
            {
                try { ctx.Host.RemoveLateUpdateListener(Late); }
                finally
                {
                    casts.Clear();
                    hits.Clear();
                    ClearStatuses();
                    try { DisposeStage(); }
                    finally { context = null; warnings.Clear(); }
                }
            }
        }

        void Warn(string text)
        {
            if (warnings.Count < 12 && warnings.Add(text)) context?.Logger.Warning("[BetterSpellVfx] " + text);
        }

        void ResetStage(ModWorldEventArgs _)
        {
            casts.Clear();
            hits.Clear();
            ClearStatuses();
            ClearStage();
        }

        void Late()
        {
            if (context == null) return;
            for (int i = casts.Count - 1; i >= 0; --i)
                if (casts[i].Lifetime == null || !casts[i].Active) casts.RemoveAt(i);
            for (int i = hits.Count - 1; i >= 0; --i)
                if (hits[i].Lifetime == null || hits[i].Lifetime.IsCompleted) hits.RemoveAt(i);
            try { TrackStatuses(); }
            catch (Exception e) { Warn("状态跟踪中断 " + e.GetType().Name); ClearStatuses(); }
            try { Tick(); }
            catch (Exception e)
            {
                Warn("特效刷新中断 " + e.GetType().Name);
                ResetStage(default);
            }
        }

        // 探索态的 ServerUseSceneMagic 最终也进入此处。联机的录制和分发交给原版。
        bool BeforeAction(object obj, object[] args, ref object result)
        {
            try
            {
                if (obj is BattleActiveBehaviorData a && !CoreHelper.IsInNetworkWorld &&
                    a.MagicData is MagicSkillData m && SpellTiming.Known(m.Id) && a.Self is BattleRole actor)
                    casts.Add(new Cast { Action = a, Source = actor, Id = m.Id });
            }
            catch (Exception e) { Warn("法术行动识别失败 " + e.GetType().Name); }
            return true;
        }

        void AfterAction(object obj, object[] args, ref object result)
        {
            for (int i = casts.Count - 1; i >= 0; --i)
                if (casts[i].Action == obj && casts[i].Lifetime == null)
                {
                    casts[i].Lifetime = result as Task ?? Task.CompletedTask;
                    break;
                }
        }

        Cast FindCast(BattleRole actor, int id)
        {
            for (int i = casts.Count - 1; i >= 0; --i)
            {
                var c = casts[i];
                if (c.Active && c.Source == actor && (id == 0 || c.Id == id)) return c;
            }
            return null;
        }

        bool BeforeCast(object obj, object[] args, ref object result)
        {
            try
            {
                if (obj is not MagicSkillData magic || !SpellTiming.Known(magic.Id) || args[0] is not BattleRole actor ||
                    CoreHelper.IsInNetworkWorld || magic.Config is not MagicData config) return true;
                var c = FindCast(actor, magic.Id);
                if (c == null)
                {
                    // 直接调用演出接口时，仅在该次原生演出任务内接管。
                    c = new Cast { Source = actor, Id = magic.Id };
                    casts.Add(c);
                }
                c.Replaced = false;
                c.Tarot = 0;
                c.Chant = null;
                c.Targets = args[1] is List<BattleRole> list ? new List<BattleRole>(list) : new List<BattleRole>();
                c.Opening = config.EffectShow?.EffectShows?.Count > 0 ? config.EffectShow : null;
                int phase = SpellTiming.Opening(c.Id, out float duration, out float peak);
                c.Replaced = Show(c.Id, actor, c.Targets, phase, duration, peak);
            }
            catch (Exception e) { Warn("吟唱保留原版 " + e.GetType().Name); }
            return true;
        }

        void AfterCast(object obj, object[] args, ref object result)
        {
            if (obj is not MagicSkillData magic || args[0] is not BattleRole actor) return;
            var c = FindCast(actor, magic.Id);
            if (c == null) return;
            c.Chant = result as Task ?? Task.CompletedTask;
            if (c.Action == null) c.Lifetime = c.Chant;
        }

        // 原版没有自定义演出的法术会逐个调用这两个路径。不能全局屏蔽同名预制体。
        bool BeforePath(object obj, object[] args, ref object result)
        {
            if (args[1] is not (SourceFx or TargetFx) || args[0] is not RoleModel model) return true;
            try
            {
                for (int i = casts.Count - 1; i >= 0; --i)
                {
                    var c = casts[i];
                    if (!c.Active || !c.Replaced || c.Opening != null || c.Chant?.IsCompleted == true) continue;
                    bool match = args[1] is SourceFx && c.Source.Model == model;
                    if (args[1] is TargetFx)
                        foreach (var t in c.Targets)
                            if (t?.Model == model) { match = true; break; }
                    if (!match) continue;
                    result = Task.CompletedTask;
                    return false;
                }
            }
            catch (Exception e) { Warn("通用特效保留原版 " + e.GetType().Name); }
            return true;
        }

        // DamageData.Play 会把闪避者重新加入 visualTargets。先记下筛选后的独立命中列表。
        bool BeforeDamage(object obj, object[] args, ref object result)
        {
            try
            {
                if (obj is not DamageData damage || args[0] is not BattleRole actor ||
                    damage.EffectShow?.EffectShows is not { Count: > 0 } clips || CoreHelper.IsInNetworkWorld) return true;
                if (args[10] is not IReadOnlyList<BattleRole> && args[6] is not IReadOnlyList<BattleRole> { Count: > 0 })
                    return true;
                if (FindCast(actor, 0) == null && !clips.Exists(x => x is PlayRoleEffectData p && EffectKey(p) == "FX_Buff_120"))
                    return true;
                var actual = args[10] as IReadOnlyList<BattleRole> ?? args[1] as List<BattleRole>;
                if (actual != null)
                    hits.Add(new Hit { Damage = damage, Source = actor, Targets = new List<BattleRole>(actual) });
            }
            catch (Exception e) { Warn("伤害目标识别失败 " + e.GetType().Name); }
            return true;
        }

        void AfterDamage(object obj, object[] args, ref object result)
        {
            for (int i = hits.Count - 1; i >= 0; --i)
                if (hits[i].Damage == obj && hits[i].Lifetime == null)
                {
                    hits[i].Lifetime = result as Task ?? Task.CompletedTask;
                    break;
                }
        }

        static string EffectKey(PlayRoleEffectData clip)
        {
            string key = clip.FxPathReference?.Key;
            if (!string.IsNullOrEmpty(key)) return key;
            string path = clip.FxPath;
            return path?.StartsWith("Effect/Prefabs/", StringComparison.Ordinal) == true
                ? path.Substring(path.LastIndexOf('/') + 1) : null;
        }

        bool BeforeClip(object obj, object[] args, ref object result)
        {
            try
            {
                if (obj is not PlayRoleEffectData clip || args[0] is not BattleRole actor || clip.UseFrameEffect ||
                    CoreHelper.IsInNetworkWorld) return true;
                var c = FindCast(actor, 0);
                if (c != null && c.Opening?.EffectShows.Contains(clip) == true) return !c.Replaced;
                string key = EffectKey(clip);
                var targets = args[1] as List<BattleRole>;
                // 炎之精补位时，第二只起会先插入一次独立的吟唱和音效。
                if (key == "FX_Role_Obliviate" && c?.Id == 25 && c.Chant?.IsCompleted == true)
                    return !Show(25, actor, c.Targets, 1, 1.8f, 1.47f);
                int id = SpellTiming.Release(key, out int phase, out float duration, out float peak);
                if (id == 0) return true;
                if (id is 15 or 25)
                {
                    // AddSummonRole 将新角色同时传为 self 和唯一目标。此时原施法者仍在行动中。
                    var fight = actor.CurFightContent;
                    if (fight == null) return true;
                    for (int i = casts.Count - 1; i >= 0; --i)
                        if (casts[i].Id == id && casts[i].Active && casts[i].Source.CurFightContent == fight)
                            return !Show(id, actor, new List<BattleRole> { actor }, phase, duration, peak);
                    return true;
                }
                // 赤印在后续回合独自结算，其他分支必须关联本次原版法术行动。
                if (phase != 4 && FindCast(actor, id) == null) return true;
                for (int i = hits.Count - 1; i >= 0; --i)
                {
                    var h = hits[i];
                    if (h.Source != actor || h.Lifetime?.IsCompleted == true ||
                        h.Damage.EffectShow?.EffectShows?.Contains(clip) != true) continue;
                    if (h.Targets.Count == 0) return true;
                    targets = h.Targets;
                    break;
                }
                if (targets == null || targets.Count == 0) return true;
                return !Show(id, actor, new List<BattleRole>(targets), phase, duration, peak);
            }
            catch (Exception e) { Warn("命中特效保留原版 " + e.GetType().Name); }
            return true;
        }
    }
}
