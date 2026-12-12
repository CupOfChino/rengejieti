using System;
using BusCombat;

public static class RuleChecks
{
    public static int Run()
    {
        int checks = 0;
        void Check(bool value)
        {
            if (!value) throw new Exception("规则检查失败 " + checks);
            checks++;
        }
        foreach (int percent in new[] {0,1,10,33,50,99,100})
        {
            var effect = new FollowThrough(percent);
            long sum = 0, result = 0;
            foreach (int points in new[] { 0, -1, 1, 1, 8, 20, 18, 100, int.MaxValue })
            {
                sum += Math.Max(0,points);
                result += effect.Damage(points);
                Check(result == (sum * percent + 99) / 100);
            }
            Check(effect.TakeBursts(1, false) == 0 && effect.BurstsLeft == 1);
            Check(effect.TakeBursts(0, true) == 0 && effect.TakeBursts(5,true) == 1);
            Check(effect.TakeBursts(1, true) == 0);
        }
        foreach (int? combat in new int?[] {null, -5, 0, 1, 2, 79, 80, 100, 200})
        foreach (int guard in new[] {0, 1, 5, 18})
        foreach (int support in new[] {0, 2, 9})
        foreach (int raw in new[] {0, 1, 2, 5, 19, 100, int.MaxValue-10})
        {
            var defence = new DiceDefence(guard,combat,support);
            int die = defence.OnRoll(raw);
            Check(die == (combat.HasValue ? raw : Math.Max(0,raw-guard)));
            int before = die+3;
            int percent = Math.Min(50, Math.Max(0, combat.GetValueOrDefault()/2));
            int expected = (int)Math.Ceiling(before * (100m - percent) / 100m);
            Check(defence.BeforeDefence(before) == Math.Max(0,expected-support-(combat.HasValue?guard:0)));
        }
        return checks;
    }
}
