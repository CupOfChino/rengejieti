using System;
using System.Threading;
using System.Threading.Tasks;
using Game;
using Game.SkillData;

// 单机框架和联机补丁各自编译此文件，不要求联机进程装入单机程序集。
namespace BusReplay
{
    internal sealed class ReplayScope
    {
        static readonly AsyncLocal<ReplayScope> Current = new();
        readonly ReplayScope previous;
        readonly BattleRole actor;
        readonly BattleFightContent fight;
        readonly int round, id;
        readonly string source;
        readonly bool manual;
        Task lifetime;

        internal static bool Limited(int skill) => skill is 885129 or 886130 or 886131 or 886132;

        internal ReplayScope(BattleRole actor, BattleSkillData skill, bool manual = false)
        {
            this.actor = actor;
            fight = actor.CurFightContent;
            round = fight.Round;
            id = skill.Id;
            source = skill.SourceKey;
            this.manual = manual;
            previous = Current.Value;
            Current.Value = this;
        }

        // 原方法一返回 Task 就恢复调用方。原方法自己的异步延续继承本次上下文。
        internal void Leave(Task task)
        {
            lifetime = task ?? Task.CompletedTask;
            if (ReferenceEquals(Current.Value, this)) Current.Value = previous;
        }

        internal static bool Matches(BattleRole actor, BattleSkillData skill, bool manual = false)
        {
            var scope = Current.Value;
            return scope != null && scope.manual == manual && scope.lifetime?.IsCompleted != true &&
                ReferenceEquals(scope.actor, actor) && ReferenceEquals(scope.fight, actor.CurFightContent) &&
                scope.round == scope.fight.Round && skill?.Id == scope.id && skill.SourceKey == scope.source;
        }
    }
}
