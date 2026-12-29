using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game;
using MOD;

namespace BusCoop
{
    // 只从官方已经同步到房主的行动取值，网络请求不携带可执行的技能、目标列表或费用开关。
    internal sealed class SavedAction
    {
        internal BattleTemporaryActionData Data;
        internal int Id, Stamp, Card = -1;
        internal bool Reserve;
        internal BattleActiveBehaviorData Prepared;
        internal int First => PartyCards.Token(Data.TargetKeys[0]);
        internal static SavedAction Capture(BattleRole actor)
        {
            var action = actor?.CurrentBehaviourData;
            if (action == null || action.Key != actor.Key || action.IsRunning || action.IsCompleted ||
                action.ActionFinish || action.MagicNoCost || action.SkipTargetCheckProcess ||
                action.TargetsKey == null || action.TargetsKey.Count == 0 || action.TargetsKey.Any(string.IsNullOrEmpty)) return null;
            var skill = action.BattleSkillData;
            var magic = action.MagicData;
            bool spell = action.ActionType == EBattleActionType.Magic;
            if (spell)
            {
                if (magic == null || skill != null || string.IsNullOrEmpty(magic.SourceKey) ||
                    magic.SourceKey != action.MagicDataSourceKey || actor.Data.MagicSkills?.Contains(magic) != true) return null;
            }
            else if (action.ActionType is not (EBattleActionType.Attack or EBattleActionType.Skill) ||
                skill == null || magic != null || string.IsNullOrEmpty(skill.SourceKey) ||
                skill.SourceKey != action.BattleSkillDataSourceKey || actor.Data.BattleSkills?.Contains(skill) != true ||
                action.IsThrowItemSkill || skill.IsItemSkill || skill.IsUseItem || skill.SelectItems?.Count > 0) return null;
            var data = new BattleTemporaryActionData { RoleKey = actor.Key, ActionType = action.ActionType,
                TargetSelectType = action.TargetSelectType, TargetKeys = action.TargetsKey.ToList(),
                SkillSourceKey = skill?.SourceKey, MagicSourceKey = magic?.SourceKey };
            int id = spell ? -magic.Id : skill.Id;
            return new SavedAction { Data = data, Id = id, Stamp = SlotView.Fingerprint(id,
                spell ? magic.SourceKey : skill.SourceKey, (int)data.ActionType, (int)data.TargetSelectType, data.TargetKeys) };
        }
        internal bool Legal(BattleRole actor)
        {
            if (Data.RoleKey != actor.Key || BattleActionSealUtility.IsEntryRestricted(actor, Data.ActionType) ||
                !BattleSkillSelectionUtility.CanSelectSnapshot(actor, Data) ||
                !SlotNative.Targets(Data.TargetSelectType, Data.TargetKeys)) return false;
            if (Id < 0)
            {
                var magic = actor.Data.MagicSkills?.Find(x => x?.SourceKey == Data.MagicSourceKey && x.Id == -Id);
                return magic != null && !BattleActionSealUtility.IsMagicSealed(actor, magic);
            }
            var skill = actor.Data.BattleSkills?.Find(x => x?.SourceKey == Data.SkillSourceKey && x.Id == Id);
            return skill != null && !skill.IsUseItem && !skill.IsItemSkill && skill.SelectItems?.Count is not > 0 &&
                !BattleActionSealUtility.IsBattleSkillSealed(actor, skill) &&
                BattleSkillSelectionUtility.CanSelectAction(actor, Data.ActionType, skill);
        }
    }

    internal sealed partial class Combat
    {
        sealed class Sequence
        {
            internal BattleRole Actor;
            internal string Owner;
            internal int Round, Version, Token, Total, Revision;
            internal bool Ready, Executing, Claimed, InNative, Result = true;
            internal Guid PreparedSession;
            internal Task Preparation;
            internal bool Preparing => Preparation != null && !Preparation.IsCompleted;
            internal BattleActiveBehaviorData Final;
            internal int Step;
            internal readonly List<SavedAction> Saved = new();
            internal BattleActiveBehaviorData Pointer;
            internal int Bound = -1;
            internal int Mask
            {
                get
                {
                    int mask = 0;
                    foreach (var action in Saved) if (action.Reserve) mask |= 1 << action.Card;
                    return mask;
                }
            }
            internal void Write(List<int> packet)
            {
                packet.Add(Token); packet.Add(Total); packet.Add(Revision); packet.Add(Version); packet.Add(Saved.Count);
                for (int i = 0; i < 2; i++)
                {
                    var s = i < Saved.Count ? Saved[i] : null;
                    packet.Add(s?.Id ?? 0); packet.Add(s?.First ?? 0); packet.Add(s?.Card ?? -1); packet.Add(s?.Stamp ?? 0);
                }
            }
            internal void Reset()
            {
                Saved.Clear(); Ready = false; Revision++;
            }
        }

        readonly bool multi;
        readonly Dictionary<BattleRole,Sequence> sequences = new();
        int slotRound = -1;
        int Reserved(BattleRole actor) => sequences.TryGetValue(actor, out var line) &&
            line.Round == fight.Round && !line.Claimed ? line.Mask : 0;
        int BoundHand(BattleRole actor, BattleActiveBehaviorData action) =>
            sequences.TryGetValue(actor, out var line) && line.Pointer == action ? line.Bound : -1;

        bool Ready(BattleRole actor) => fight.IsOrdinaryActionReady(actor) || actor.IsActionSelectionFinish ||
            fight.ActionSelectedRoles?.Contains(actor.Key) == true;
        // 原生静态写回只按键查角色。读档和重开复用键时，旧任务不可把旧行动写给新角色。
        bool SameSlotActor(Sequence s) => SameWorld() && fight.Round == s.Round && Belongs(s.Actor) &&
            ReferenceEquals(s.Actor.CurFightContent, fight) && ReferenceEquals(CoreHelper.GetFightContent(fight.Key), fight) &&
            CoreHelper.TryGetBattleRole(s.Actor.Key, out var current) && ReferenceEquals(current, s.Actor);
        bool SlotAlive(Sequence s) => multi && !closed && !fight.IsFightOver && !fight.IsSpecialBattleActive &&
            !fight.IsRestartBattleBreak && !fight.IsGiveUpBattleBreak && fight.CurrentResult == EFightResult.None &&
            sequences.TryGetValue(s.Actor, out var cur) && cur == s && SameSlotActor(s) &&
            InBattle(s.Actor) && !s.Actor.IsUnableAct && !s.Actor.SkipBattleAction && !SlotNative.Pending(fight.BattleRecord);
        bool Synchronized(Sequence s) => room.Online && room.Host?.Ready == true && room.Round == s.Round &&
            s.Owner != null && s.Owner == Owner(s.Actor);
        bool Valid(Sequence s) => SlotAlive(s) && Synchronized(s);
        bool CanEdit(Sequence s) => Valid(s) && !s.Claimed && !s.Preparing && !s.Executing &&
            fight.CurrentPhase == EFightPhase.ActionStage && fight.IsActionSelectionPhaseFor(s.Actor) &&
            !Ready(s.Actor) && s.Version == SlotNative.Version(fight, s.Actor) &&
            fight.CanSubmitManualAction(s.Actor, s.Owner);

        void UpdateSlots()
        {
            if (slotRound != fight.Round)
            {
                slotRound = fight.Round;
                sequences.Clear();
            }
            roster ??= room.Host.Plan.Roles;
            if (fight.CurrentPhase == EFightPhase.ActionStage)
            {
                foreach (var a in fight.Allies)
                {
                    if (!InBattle(a) || !a.IsAlly || string.IsNullOrEmpty(a.Key) || a.IsSummonRole) continue;
                    string owner = Owner(a);
                    if (sequences.TryGetValue(a, out var line))
                    {
                        if (line.Claimed || line.Executing || line.Preparing) continue;
                        bool ready = Ready(a);
                        int version = SlotNative.Version(fight, a);
                        if (line.Owner != owner || version != line.Version || (line.Ready && !ready))
                        {
                            line.Reset();
                            line.Version = version;
                            line.Owner = owner;
                        }
                        line.Ready = ready;
                        continue;
                    }
                    if (owner == null || !fight.IsActionSelectionPhaseFor(a)) continue;
                    int token = PartyCards.Token(a.Key);
                    if (fight.Allies.Count(x => x != null && PartyCards.Token(x.Key) == token) != 1) continue;
                    // 单槽也锁定，避免选到一半因速度变化多出行动。
                    bool awake = a.Data.GetTraitData(882001)?.CurrentState == ETraitState.Wake;
                    sequences.Add(a, new Sequence { Actor = a, Owner = owner, Round = slotRound, Token = token,
                        Version = SlotNative.Version(fight, a), Total = SlotView.Count(awake, awake ? a.Data.Speed : 0),
                        Ready = Ready(a) });
                }
            }
            PublishSlots();
        }
        void PublishSlots()
        {
            if (!CanRun || roster == null || !multi) return;
            var arrows = new List<int> { fight.Round };
            foreach (var owner in roster)
            {
                var packet = new List<int> { fight.Round };
                var local = new List<int> { fight.Round };
                foreach (var s in sequences.Values)
                {
                    if (s.Total < 2 || s.Owner != owner || s.Round != fight.Round || !InBattle(s.Actor) ||
                        packet.Count + SlotView.Width > Wire.MaxValues) continue;
                    s.Write(packet);
                    if (fight.CurrentPhase != EFightPhase.ActionStage) continue;
                    for (int i = 0; i < s.Saved.Count; i++)
                    {
                        var dest = s.Ready && Ready(s.Actor) ? arrows : local;
                        var targets = s.Saved[i].Data.TargetKeys;
                        if (targets.Count > (Wire.MaxValues - dest.Count) / SlotView.ArrowWidth) continue;
                        foreach (var target in targets)
                        {
                            dest.Add(s.Token); dest.Add(i); dest.Add(PartyCards.Token(target)); dest.Add(s.Total);
                        }
                    }
                }
                room.Host.Publish(owner, SlotView.Arrows, local.Count == 1 ? Array.Empty<int>() : local.ToArray());
                room.Host.Publish(owner, SlotView.Channel, packet.Count == 1 ? Array.Empty<int>() : packet.ToArray());
            }
            room.Host.Publish(null, SlotView.Arrows, arrows.Count == 1 ? Array.Empty<int>() : arrows.ToArray());
            PublishParty();
        }

        internal bool ChangeSlot(string owner, int[] request)
        {
            if (!multi || !CanRun || request?.Length != 8 || request[0] != fight.Round || string.IsNullOrEmpty(owner)) return false;
            var s = sequences.Values.FirstOrDefault(x => x.Owner == owner && x.Token == request[1]);
            if (s == null || s.Total < 2 || request[2] != s.Revision || request[3] != s.Version || !CanEdit(s)) return false;
            if (request[4] == -1)
            {
                if (s.Saved.Count == 0) return false;
                s.Saved.RemoveAt(s.Saved.Count - 1);
            }
            else
            {
                if (request[4] != 1 || s.Saved.Count >= s.Total - 1) return false;
                var actor = s.Actor;
                var draft = SavedAction.Capture(actor);
                if (draft == null || draft.Id != request[5] || draft.Stamp != request[6] || !Eligible(actor, draft)) return false;
                if (team.TryGetValue(actor, out var member) && PartyCards.Managed(member.Type, draft.Id))
                {
                    if (!Active(member) || member.Cards.Round != s.Round || request[7] is < -1 or > PartyCards.LastSlot) return false;
                    draft.Card = member.Cards.Available(draft.Id, s.Mask, request[7]);
                    if (draft.Card < 0 || (draft.Id == PartyCards.Execute && (!LiveHunt ||
                        draft.Data.TargetKeys.Count != 1 || draft.Data.TargetKeys[0] != prey.Key))) return false;
                    draft.Reserve = !member.Cards.Full || draft.Card >= member.Cards.Count;
                }
                s.Saved.Add(draft);
            }
            s.Revision++;
            PublishSlots();
            return true;
        }

        // 玩家可能在两次房主刷新之间完成准备和撤销。先记下已准备的实例，等原任务成功后再核实。
        internal Action WatchCancellation(string key, bool group)
        {
            if (!multi || !CanRun || fight.CurrentPhase != EFightPhase.ActionStage) return null;
            var actor = fight.Allies.Find(a => a?.Key == key);
            if (actor == null) return null;
            string player = Owner(actor);
            var before = sequences.Values.Where(s => s.Saved.Count > 0 && !s.Claimed && !s.Executing &&
                (s.Actor == actor || group && player != null && s.Owner == player) && (s.Ready || Ready(s.Actor)))
                .Select(s => (line: s, revision: s.Revision)).ToArray();
            if (before.Length == 0) return null;
            return () =>
            {
                if (!CanRun || fight.CurrentPhase != EFightPhase.ActionStage) return;
                bool changed = false;
                foreach (var (s, revision) in before)
                {
                    if (s.Revision != revision || s.Round != fight.Round || s.Claimed || s.Executing ||
                        !sequences.TryGetValue(s.Actor, out var current) || s != current || Ready(s.Actor)) continue;
                    s.Reset();
                    s.Version = SlotNative.Version(fight, s.Actor);
                    changed = true;
                }
                if (changed) PublishSlots();
            };
        }

        internal bool Suppress(BattleRole actor) => sequences.TryGetValue(actor, out var s) &&
            s.Executing && s.Round == fight.Round && s.Step > 0 && actor.CurrentBehaviourData == s.Pointer;

        bool Eligible(BattleRole actor, SavedAction saved)
        {
            // 暂存的敌方单体攻击不改指其他敌人，复活和友方技艺仍用原生判定。
            if (saved.Data.ActionType == EBattleActionType.Attack && saved.Data.TargetSelectType == ETargetSelect.Enemy_Single &&
                !fight.CurWaveEnemies.Exists(x => InBattle(x) && x.Key == saved.Data.TargetKeys[0])) return false;
            return saved.Legal(actor);
        }
        bool MatchingVersion(Sequence s)
        {
            // 原生退出选择阶段后可能已释放版本表，非零的新版本则一定是重选。
            int current = SlotNative.Version(fight, s.Actor);
            return current == s.Version || current == 0 && fight.CurrentPhase == EFightPhase.ResultStage;
        }
        Task PrepareSequence(Sequence s)
        {
            if (s.Preparation != null) return s.Preparation;
            if (s.Claimed || !Valid(s) || !MatchingVersion(s)) return Task.CompletedTask;
            s.Final = s.Actor.CurrentBehaviourData;
            s.PreparedSession = room.Host.AttackSession;
            var ready = new TaskCompletionSource<bool>();
            s.Preparation = ready.Task;
            _ = BuildSlots(s, ready);
            return s.Preparation;
        }
        // 用全新的行动对象重建，保留原生末槽和网络脏标记，槽间不共享可变的目标列表。
        async Task BuildSlots(Sequence s, TaskCompletionSource<bool> ready)
        {
            var a = s.Actor;
            var original = s.Final;
            try
            {
                foreach (var saved in s.Saved)
                {
                    if (!Building() || a.CurrentBehaviourData != original) break;
                    if (saved.Prepared != null || !Eligible(a, saved)) continue;
                    var extra = new BattleActiveBehaviorData { Key = a.Key };
                    extra.RollDice.Key = a.Key;
                    try
                    {
                        BattleRole.BattleRole_SetCurrentBehaviorData(a.Key, extra);
                        if (a.CurrentBehaviourData != extra) break;
                        await BattleActiveBehaviorData.ServerApplyActionDataSnapshot(saved.Data);
                        if (!Building() || a.CurrentBehaviourData != extra || SavedAction.Capture(a)?.Stamp != saved.Stamp) continue;
                        await extra.ConfirmNPCFinalTargets();
                        if (!Building() || a.CurrentBehaviourData != extra) continue;
                        await extra.TriggeOptionEffect(EBattleSkillTrigger.RoundStart, null, null);
                        if (Building() && a.CurrentBehaviourData == extra) saved.Prepared = extra;
                    }
                    catch (Exception e) { Warning("重建额外槽", e); }
                    finally
                    {
                        if (a.CurrentBehaviourData == extra && SameSlotActor(s))
                            BattleRole.BattleRole_SetCurrentBehaviorData(a.Key, original);
                    }
                }
            }
            catch (Exception e) { Warning("准备额外槽", e); }
            finally { ready.TrySetResult(true); }
            bool Building() => fight.CurrentPhase == EFightPhase.ResultStage && Valid(s) &&
                room.Host.AttackSession == s.PreparedSession && MatchingVersion(s);
        }
        internal Task PrepareSlots(BattleRole a) => sequences.TryGetValue(a, out var s) && s.Saved.Count != 0 &&
            fight.CurrentPhase == EFightPhase.ResultStage ? PrepareSequence(s) : Task.CompletedTask;

        internal bool ExecuteSlots(BattleRole actor, Action<BattleActiveBehaviorData> callback, out Task<bool> task)
        {
            task = null;
            if (!sequences.TryGetValue(actor, out var s) || s.Round != fight.Round ||
                s.Saved.Count == 0 || fight.CurrentPhase != EFightPhase.ResultStage) return false;
            if (s.Executing && s.InNative)
            {
                s.InNative = false;
                return false;
            }
            if (s.Claimed || s.Executing) { task = Task.FromResult(s.Result); return true; }
            // 若重建还没退出，当前指针可能是临时槽。必须先还原，才能让原生接手。
            if (s.Preparation == null && !SlotAlive(s)) return false;
            task = RunSequence(s, callback);
            return true;
        }
        async Task<bool> RunSequence(Sequence s, Action<BattleActiveBehaviorData> callback)
        {
            var a = s.Actor;
            var original = s.Preparation != null ? s.Final : a.CurrentBehaviourData;
            s.Executing = true;
            try
            {
                await PrepareSequence(s);
                s.Claimed = true;
                if (Interrupted()) return s.Result = false;
                if (!CanContinue()) return true;
                // 原生换招或握手中断时，保留原版末槽。原生执行器自己处理重连和中断。
                if (a.CurrentBehaviourData != original || !CanUseExtras())
                    return s.Result = await RunCurrent();
                int finalCard = -1;
                int finalId = original?.BattleSkillData?.Id ?? 0;
                bool needsCard = team.TryGetValue(a, out var member) && PartyCards.Managed(member.Type, finalId);
                if (needsCard) finalCard = member.Cards.Available(finalId, s.Mask);
                for (int index = 0; index <= s.Saved.Count; index++)
                {
                    if (Interrupted()) return s.Result = false;
                    if (!CanContinue() || a.CurrentBehaviourData != (s.Pointer ?? original)) break;
                    var saved = index < s.Saved.Count ? s.Saved[index] : null;
                    if (saved != null && !CanUseExtras()) continue;
                    var action = saved == null ? original : saved.Prepared;
                    if (action == null || action.IsCompleted || (saved != null && !Eligible(a, saved))) continue;
                    if (saved == null && needsCard && finalCard < 0) continue;
                    s.Pointer = action;
                    s.Bound = saved?.Card ?? finalCard;
                    BattleRole.BattleRole_SetCurrentBehaviorData(a.Key, action);
                    if (a.CurrentBehaviourData != action) break;
                    if (!await RunCurrent()) return s.Result = false;
                    s.Step++;
                    if (saved != null && CanContinue()) await fight.CheckFightOver(includeRound: true);
                }
                return s.Result = !Interrupted();
            }
            finally
            {
                if (s.Pointer != null && a.CurrentBehaviourData != original && a.CurrentBehaviourData == s.Pointer && SameSlotActor(s))
                    BattleRole.BattleRole_SetCurrentBehaviorData(a.Key, original);
                s.Pointer = null; s.Executing = false;
            }
            bool Interrupted() => fight.IsRestartBattleBreak || fight.IsGiveUpBattleBreak;
            bool CanContinue() => fight.CurrentPhase == EFightPhase.ResultStage && SlotAlive(s);
            bool CanUseExtras() => Synchronized(s) && room.Host.AttackSession == s.PreparedSession && MatchingVersion(s);
            async Task<bool> RunCurrent()
            {
                if (a.CurrentBehaviourData?.IsCompleted == true) return true;
                s.InNative = true;
                try { return await SlotNative.Run(fight, a, callback); }
                finally { s.InNative = false; }
            }
        }
    }
}
