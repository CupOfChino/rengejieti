using System.Collections.Generic;
using System.Threading.Tasks;
using Game;

namespace BusCoop
{
    public sealed partial class Entry
    {
        void BindAttackShows() { }
        void ClearAttackShows() { }
        void RemoveAttackShows() { }
    }

    internal static class AttackShows
    {
        internal static readonly List<(BattleRole actor, BattleRole target, int skill, int segment,
            int count, int weapon, bool hit)> Played = new();
        internal static Task Beat(Room room, BattleFightContent fight, BattleRole actor, BattleRole target,
            int skill, int segment, int count, int weapon, bool hit)
        {
            Played.Add((actor, target, skill, segment, count, weapon, hit));
            return Task.CompletedTask;
        }
    }
}
