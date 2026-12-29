using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using BusReplay;
using Game;
using MOD;
using ProjectX.Modding;

namespace BusCoop
{
    public sealed partial class Entry
    {
        readonly ConditionalWeakTable<object[], ReplayScope> repeats = new();

        bool RegisterReplay()
        {
            bool Bind(string type, string method, params string[] parameters) =>
                ModHooks.Register(type, method, prefix: BeforeReplay, postfix: AfterReplay,
                    parameterTypeNames: parameters, owner: HooksOwner, finalizer: ReplayFailed);
            return Bind("MOD.Buff_TriggerBattleActionEffect", "OnAction", "BuffData", "Game.BattleRole",
                "System.Object[]", "System.Boolean", "System.Boolean") &&
                Bind("BattleSkillEvent.TriggerBattleActionEffect", "RunCore",
                    "BattleActiveBehaviorData", "BattleSkillEvent.ParamTransmitionData");
        }

        bool BeforeReplay(object self, object[] args, ref object result)
        {
            if (!running || !server || !combatHooks || !CoreHelper.IsInNetworkWorld) return true;
            var actor = self switch
            {
                Buff_TriggerBattleActionEffect b when b.UseLastRecord && !b.IsAfferentTarget &&
                    (int)b.TargetType == 0 => args[1] as BattleRole,
                BattleSkillEvent.TriggerBattleActionEffect s when s.UseLastSkillRecord &&
                    (int)s.TargetType == 0 => (args[0] as BattleActiveBehaviorData)?.Self,
                _ => null
            };
            if (actor?.LastSkillRecord is not { ActionType: EBattleActionType.Attack, BattleSkillData: {} skill } ||
                Match(actor) is not Combat match || !match.Tracks(actor) ||
                !PartyCards.Managed(Combat.Identify(actor, cast), skill.Id)) return true;
            if (ReplayScope.Limited(skill.Id))
            {
                result = Task.CompletedTask;
                return false;
            }
            repeats.Add(args, new ReplayScope(actor, skill));
            return true;
        }
        void AfterReplay(object self, object[] args, ref object result)
        {
            if (args == null || !repeats.TryGetValue(args, out var scope)) return;
            repeats.Remove(args);
            scope.Leave(result as Task);
        }
        Exception ReplayFailed(object self, object[] args, Exception cause)
        {
            object none = null;
            AfterReplay(self, args, ref none);
            return cause;
        }

        // 手动沿用是一次新选牌。仅使用当前操作者的快照，已预留槽在快照中为零。
        bool RepeatChosen(object self, object[] args, ref object result)
        {
            if (!menuHooks || !running || !CoreHelper.IsInNetworkWorld) return true;
            var a = CoreHelper.BattleHeroInfo;
            if (a?.LastSkillRecord is not { ActionType: EBattleActionType.Attack, BattleSkillData: {} skill } ||
                a.CurFightContent is not BattleFightContent f || !Ordinary(f) ||
                !Sync.Rooms.TryGetValue(f.Key, out var room) || room.Fight != f || !room.Active ||
                !f.CanPlayerControlBattleRole(a, room.LocalRole)) return true;
            var type = Combat.Identify(a, cast);
            if (!PartyCards.Managed(type, skill.Id)) return true;
            var view = room.Peer.Current;
            int token = PartyCards.Token(a.Key);
            var hand = view.Personal(PartyCards.Hand);
            int at = PartyCards.Find(hand, f.Round, token);
            if (!ReplayScope.Limited(skill.Id) && at >= 0 && room.Round == f.Round && hand[at + 1] == (int)type)
            {
                int index = Array.IndexOf(hand, skill.Id, at + 3, PartyCards.LastSlot + 1);
                if (index >= 0)
                {
                    SelectOption(new Option { Room = room, Role = a.Key, Round = f.Round, Token = token,
                        Id = skill.Id, Slot = index - at - 3, Session = view.Session }, f);
                    return true;
                }
            }
            result = Task.CompletedTask;
            _ = PrefabSingleton<UIMsgHintPanel>.Instance.ShowPopup("行动不可用提示", needClick: false);
            return false;
        }
    }
}
