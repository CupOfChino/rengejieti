using System;
using System.Linq;
using System.Threading.Tasks;
using BusCoop;
using Game;
using Game.SkillData;
using MOD;
using ProjectX.Modding;

namespace BusCoop
{
    public sealed partial class Entry
    {
        internal void GiveDuplicates(BattleRole actor) => matches.Values.Single().GiveDuplicates(actor);
    }
    internal sealed partial class Combat
    {
        internal void GiveDuplicates(BattleRole actor)
        {
            team[actor].Cards = Enumerable.Range(0, 200).Select(i =>
            {
                var cards = new PartyCards(Fighter.Rien, false, new Random(i));
                cards.Begin(fight.Round, false, 0);
                return cards;
            }).First(c => c.Card(0) == c.Card(1) && c.Card(2) != c.Card(0));
            PublishParty();
        }
    }
}

public static partial class Scenarios
{
    static void ReplayCases(Entry entry, BattleFightContent fight, BattleRole index, BattleRole master,
        BattleRole enemy, Action tick, Func<BattleRole,int[]> cards)
    {
        BattleActiveBehaviorData Move(BattleRole a, int id) => new() {
            Self = a, ActionType = EBattleActionType.Attack, TargetsKey = new() { enemy.Key },
            BattleSkillData = new BattleSkillData { Id = id, RoleKey = a.Key, SourceKey = a.Key + "." + id }
        };
        void Record(BattleRole a, int id) => a.LastSkillRecord = new HeroSkillRecord {
            ActionType = EBattleActionType.Attack, BattleSkillData = Move(a, id).BattleSkillData
        };
        bool Manual(BattleRole a, int id)
        {
            CoreHelper.BattleHeroInfo = a;
            Record(a, id);
            object result = null;
            bool ok = ModHooks.Before["_OnClickUseLastSkillButtonCore"](null, Array.Empty<object>(), ref result);
            return ok || result is not Task { IsCompletedSuccessfully: true };
        }
        int Hits() => enemy.Hits.Count(h => h.Item1 == index);
        var watch = new Buff_TriggerBattleActionEffect { UseLastRecord = true };
        var rhythm = new BattleSkillEvent.TriggerBattleActionEffect { UseLastSkillRecord = true };
        var buffArgs = new object[] { null, index, null, false, false };
        var skillArgs = new object[] { Move(index, 51), null };
        object result = null;
        foreach (int id in new[] { 886130, 886131, 886132 })
        {
            Record(index, id);
            Test(!ModHooks.Before["OnAction"](watch, buffArgs, ref result) && result is Task { IsCompletedSuccessfully: true },
                "怀表及停滞块禁止自动复制大招");
            Test(!ModHooks.Before["RunCore"](rhythm, skillArgs, ref result), "精准节奏禁止复制大招");
            Test(ModHooks.Before["OnAction"](new Buff_TriggerBattleActionEffect(), buffArgs, ref result), "指定追击不受影响");
        }
        var execute = new object[] { null, master, null, false, false };
        Test(!Manual(master, 885129) && !ModHooks.Before["OnAction"](watch, execute, ref result), "处置不能用重复按钮或怀表追加");
        int legal = cards(master).First(id => id > 0 && id != 885129);
        int absent = PartyCards.Master.First(id => !cards(master).Contains(id));
        Test(Manual(master, legal) && !Manual(master, absent) && Manual(master, 123), "手动沿用只允许可用牌，原版技能保留");
        CoreHelper.BattleHeroInfo = null;
        entry.GiveDuplicates(index);
        tick();
        int normal = cards(index)[0];
        Record(index, normal);
        var first = Move(index, normal);
        first.Run().GetAwaiter().GetResult();
        tick();
        Test(cards(index).Count(id => id == normal) == 1, "正常出牌消耗一张同名牌");
        void Replay(string method, object effect, object[] args, BattleActiveBehaviorData action)
        {
            var barrier = new TaskCompletionSource<bool>();
            async Task Run()
            {
                await barrier.Task;
                Test(BusReplay.ReplayScope.Matches(index, action.BattleSkillData) &&
                    !BusReplay.ReplayScope.Matches(master, action.BattleSkillData), "异步重放只匹配记录所属角色");
                await action.Run();
            }
            int n = Hits();
            var before = cards(index);
            object task = null;
            Test(ModHooks.Before[method](effect, args, ref task), "普通攻击允许自动追加");
            task = Run();
            ModHooks.After[method](effect, args, ref task);
            Test(!BusReplay.ReplayScope.Matches(index, action.BattleSkillData), "调用方不继承异步重放");
            barrier.SetResult(true);
            ((Task)task).GetAwaiter().GetResult();
            tick();
            Test(Hits() > n && before.SequenceEqual(cards(index)), "确实造成伤害且不消耗任何手牌");
        }
        Replay("OnAction", watch, buffArgs, Move(index, normal));
        Replay("OnAction", watch, buffArgs, first);
        Replay("RunCore", rhythm, skillArgs, Move(index, normal));
        var error = new InvalidOperationException("同步故障");
        Test(ModHooks.Before["OnAction"](watch, buffArgs, ref result) &&
            ModHooks.Failure["OnAction"](watch, buffArgs, error) == error &&
            !BusReplay.ReplayScope.Matches(index, first.BattleSkillData), "故障保留原异常且恢复上下文");
        Move(index, normal).Run().GetAwaiter().GetResult();
        tick();
        Test(!cards(index).Contains(normal), "下一次手动同名出牌仍正常消耗");
        Replay("OnAction", watch, buffArgs, Move(index, normal));
        fight.Round++; tick();
        Replay("RunCore", rhythm, skillArgs, Move(index, normal));
    }
}
