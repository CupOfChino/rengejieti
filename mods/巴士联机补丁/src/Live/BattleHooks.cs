using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Game;
using MOD;
using ProjectX.Modding;

namespace BusCoop
{
    public sealed partial class Entry
    {
        bool combatHooks;
        Func<bool> inRoleEffect;
        readonly Dictionary<Room, Combat> matches = new();

        void RegisterCombat()
        {
            try
            {
                // 只在房主登记。七参 AddBuff 与六参 ChangeLayer 是实际落地的内层，避免转发重入。
                bool Bind(string type, string method, string[] args, ModPrefixHandler before, ModPostfixHandler after) =>
                    ModHooks.Register(type, method, prefix: before, postfix: after, parameterTypeNames: args, owner: HooksOwner);
                var depth = typeof(GameNetRoleTriggerDispatcher).GetMethod("get_IsExecuting",
                    BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic, null, Type.EmptyTypes, null);
                if (depth == null) throw new MissingMethodException("GameNetRoleTriggerDispatcher.get_IsExecuting");
                inRoleEffect = (Func<bool>)depth.CreateDelegate(typeof(Func<bool>));
                hook = Bind("BattleActiveBehaviorData", "TriggeOptionEffect",
                    new[] { "MOD.EBattleSkillTrigger", "BattleSkillEvent.ParamTransmitionData", "DiceResultData" },
                    null, ActionFinished);
                const string role = "Game.BattleRole", apply = "System.Action`2<BuffData,System.Int32>";
                combatHooks = hook && Bind("GameNetRoleTriggerDispatcher", "TriggerBuffFlow",
                    new[] { role, "EBuffTriggerType", "System.Object[]" }, null, Phase) &&
                    Bind("BuffData", "ChangeLayer", new[] { role, "System.Int32", "System.Boolean", "System.Boolean",
                        "Game.BattleSettlementContext", apply }, ObserveLayer, LayerChanged) &&
                    (!heart || (Hearts.Supported &&
                    Bind("BuffData", "AddBuff", new[] { role, role, "System.Boolean", "System.Object[]",
                        "DyncBuffAttrData", "System.Boolean", apply }, BindHeart, null) &&
                    Bind("BuffData", "RemoveBuff", new[] { role, "System.Boolean", "System.Boolean", "System.Action" },
                        null, RemoveHeart))) &&
                    RegisterStatusRules() &&
                    (cast == Cast.None || (menuHooks && RegisterStrikes() && RegisterReplay() && RegisterTraits()));
                if (!combatHooks) Warn("战斗入口不完整，仅启用可用的画面和音乐");
                else Log("房主战斗入口已登记");
            }
            catch (Exception e) { Warn("战斗入口未绑定 " + e.GetType().Name); }
        }
        Combat Match(BattleRole actor)
        {
            if (!running || !server || !combatHooks || !CoreHelper.IsInNetworkWorld ||
                string.IsNullOrEmpty(actor?.BattleRecordKey) || !Sync.Rooms.TryGetValue(actor.BattleRecordKey, out var room) ||
                !matches.TryGetValue(room, out var match)) return null;
            return match.Belongs(actor) ? match : null;
        }

        void TickCombat(Room room, BattleFightContent fight)
        {
            if (menuHooks && room.Active) UpdateMenu(room, fight);
            if (heart && !server && room.Active)
                try { ExplainHearts(room, fight, room.Peer.Current); }
                catch (Exception e) { Warn("心说明未同步 " + e.GetType().Name); }
            if (!combatHooks || !server || room.Host == null)
            {
                UpdatePresentation(room, fight);
                return;
            }
            if (!matches.TryGetValue(room, out var match))
            {
                matches.Add(room, match = new Combat(room, heart, domain, Warn, () => UpdatePresentation(room, fight), cast, multi, inRoleEffect));
            }
            _ = match.Tick();
        }
        readonly Dictionary<Room, Dictionary<string, BuffData>> explained = new();
        void ExplainHearts(Room room, BattleFightContent fight, View view)
        {
            var state = view.Shared(Profiles.Heart);
            if (state.Length != 1 || state[0] == 0) return;
            if (!explained.TryGetValue(room, out var cache)) explained.Add(room, cache = new());
            var roster = view.Plan.Roles;
            for (int i = 0; i < roster.Length; i++)
            {
                if ((state[0] & (1 << i)) == 0) continue;
                string key = roster[i];
                var buff = Find(fight, key)?.GetBuff(Hearts.Id);
                if (buff == null || (cache.TryGetValue(key, out var last) && last == buff)) continue;
                Hearts.Explain(buff, Hearts.Available(view.Plan.Definition(key, Profiles.Heart), domain));
                cache[key] = buff;
            }
        }

        void PruneCombat()
        {
            if (multi && Sync.Rooms.Count == 0 && (overlay != null || selected.Count != 0 || advancing != null))
                ResetSlotUI();
            foreach (var room in explained.Keys.ToArray())
                if (!Sync.Rooms.ContainsValue(room)) explained.Remove(room);
            foreach (var item in matches.ToArray())
            {
                if (Sync.Rooms.ContainsValue(item.Key)) continue;
                matches.Remove(item.Key);
                _ = item.Value.Close();
            }
        }
        void StopCombat()
        {
            foreach (var match in matches.Values) _ = match.Close();
            matches.Clear();
            changes.Clear();
            explained.Clear();
        }
        // 原 Task 的失败/取消原样传播。附加处理完成后才返回，绝不吞掉游戏错误。
        async Task Then(Task original, Func<Task> next)
        {
            await original;
            try { await next(); }
            catch (Exception e) { Warn("战斗回调失败 " + e.GetType().Name); }
        }
        void Phase(object self, object[] args, ref object result)
        {
            if (args?[0] is not BattleRole role || args[1] is not EBuffTriggerType phase || result is not Task task ||
                phase is not (EBuffTriggerType.BeforeRoundStart or EBuffTriggerType.RoundEnd or EBuffTriggerType.BattleEnd))
                return;
            var match = Match(role);
            if (match == null || !Sync.Rooms.TryGetValue(role.BattleRecordKey, out var room) ||
                room.Fight is not BattleFightContent fight || !room.Online || room.Host == null) return;
            int round = fight.Round;
            var session = room.Host.AttackSession;
            // TriggerBuffs 在角色队列内部。逐帧发起的加状态也会排进同一队列，只能在外层请求完成后等待补丁。
            // 嵌套请求直接在当前效果内运行，保留原任务的异常和取消，但不能让队列等待补丁收尾。
            bool nested = inRoleEffect() || match.InBatch;
            result = Then(task, () =>
            {
                if (Match(role) != match || role.CurFightContent != fight || fight.Round != round ||
                    !room.Online || room.Host.AttackSession != session ||
                    (phase != EBuffTriggerType.BattleEnd && !Ordinary(fight))) return Task.CompletedTask;
                var pending = match.Pulse(role, phase);
                return nested ? Task.CompletedTask : phase == EBuffTriggerType.BeforeRoundStart && !pending.IsCompleted
                    ? WaitForOpening(pending, room, fight, round, session) : pending;
            });
        }
        // 原生队列已经成功出队才到这里。只给补丁的入场任务计时，不能吞掉原版失败或取消。
        async Task WaitForOpening(Task pending, Room room, BattleFightContent fight, int round, Guid session)
        {
            float deadline = UnityEngine.Time.realtimeSinceStartup + 10f;
            while (!pending.IsCompleted)
            {
                if (!running || !room.Online || !Ordinary(fight) || fight.Round != round ||
                    room.Host.AttackSession != session || !Sync.Rooms.TryGetValue(fight.Key, out var now) || now != room) return;
                if (UnityEngine.Time.realtimeSinceStartup >= deadline)
                {
                    room.WaitingForPhase = pending;
                    PauseRoom(room);
                    Warn("开场状态等待超时，已放行原版回合。状态任务结束后重新核对，轮次 " + round);
                    return;
                }
                await Task.Yield();
            }
            await pending;
        }
        void ActionFinished(object self, object[] args, ref object result)
        {
            if (!running || !server || !hook || !CoreHelper.IsInNetworkWorld || result is not Task task ||
                self is not BattleActiveBehaviorData a || args?[0] is not EBattleSkillTrigger trigger ||
                trigger is not (EBattleSkillTrigger.ActionStart or EBattleSkillTrigger.ActionEnd)) return;
            try
            {
                var role = a.Self;
                if (role?.Data == null || string.IsNullOrEmpty(role.BattleRecordKey) ||
                    !Sync.Rooms.TryGetValue(role.BattleRecordKey, out var room) || !room.Online || room.Host?.Ready != true ||
                    room.Fight is not BattleFightContent fight || !Ordinary(fight)) return;
                var combat = Match(role);
                int originRound = fight.Round;
                var originSession = room.Host.AttackSession;
                int skill = a.BattleSkillData?.Id ?? 0, magic = a.MagicData?.Id ?? 0;
                bool Current() => running && server && CoreHelper.IsInNetworkWorld && Ordinary(fight) &&
                    fight.Round == originRound && room.Host.AttackSession == originSession && room.Online &&
                    room.Host.Ready && Sync.Rooms.TryGetValue(fight.Key, out var current) && current == room &&
                    a.Self == role && Find(fight, role.Key) == role && Match(role) == combat &&
                    (a.BattleSkillData?.Id ?? 0) == skill && (a.MagicData?.Id ?? 0) == magic;
                if (cast != Cast.None && combat != null && combat.Tracks(role) &&
                    (trigger == EBattleSkillTrigger.ActionEnd || a.IsAttackAction))
                {
                    int round = fight.Round;
                    Guid session = room.Host.AttackSession;
                    result = task = Then(task, () => fight.Round == round && Match(role) == combat &&
                        a.Self == role && room.Host.AttackSession == session ?
                        combat.Action(a, trigger) : Task.CompletedTask);
                }
                if (!room.HasPlayer(role.Key) || Find(fight, role.Key) != role) return;
                if (trigger == EBattleSkillTrigger.ActionEnd)
                {
                    if (heart && combat != null && a.BattleSkillData?.Id == Hearts.Skill)
                        result = Then(task, () => Current() ? combat.Activate(role, Current) : Task.CompletedTask);
                    return;
                }
                if (!domain || role.Data.GetTraitData(Combat.DomainTrait) == null ||
                    !DomainSchedule.Matches(room.Host.Plan.Definition(role.Key, Profiles.Domain),
                        a.BattleSkillData?.Id ?? 0, a.MagicData?.Id ?? 0)) return;
                // 在原任务成功后提交。撤回、失败和跨场完成的旧动作不展开、不扣费。
                result = Then(task, () =>
                {
                    if (!Current() || role.Data.GetTraitData(Combat.DomainTrait) == null) return Task.CompletedTask;
                    if (combat != null) return combat.OpenDomain(role, Current);
                    room.Schedule.Begin(room.Host, role.Key, false);
                    return Task.CompletedTask;
                });
            }
            catch (Exception e) { Warn("行动结算未接入 " + e.GetType().Name); }
        }
        bool BindHeart(object self, object[] args, ref object result)
        {
            try
            {
                if (self is BuffData buff && buff.Id == Hearts.Id && args?[0] is BattleRole role)
                    Match(role)?.BindHeart(buff, role);
            }
            catch (Exception e) { Warn("心配置未绑定，沿用默认状态 " + e.GetType().Name); }
            return true;
        }
        void RemoveHeart(object self, object[] args, ref object result)
        {
            if (self is BuffData buff && buff.Id == Hearts.Id && args?[0] is BattleRole role &&
                result is Task original && Match(role) is Combat combat)
                result = Then(original, () => combat.HeartRemoved(role, buff));
        }

        readonly Dictionary<object[], (Contributions owner, int before)> changes = new();
        bool ObserveLayer(object self, object[] args, ref object result)
        {
            if (self is BuffData b && args?[0] is BattleRole a && args[1] is int delta && delta < 0 &&
                Match(a) is Combat combat && combat.Effects.Observing(b)) changes[args] = (combat.Effects, b.CurLayer);
            return true;
        }
        void LayerChanged(object self, object[] args, ref object result)
        {
            if (args == null || !changes.TryGetValue(args, out var entry)) return;
            changes.Remove(args);
            if (self is BuffData buff && result is Task task)
                result = Then(task, () =>
                {
                    entry.owner.Spent(buff, entry.before - buff.CurLayer);
                    return Task.CompletedTask;
                });
        }
    }
}
