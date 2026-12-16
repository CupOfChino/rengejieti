using System;
using System.Threading.Tasks;
using BusCombat;
using Game;
using Game.SkillData;
using GamePlayEvent;
using MOD;

// 由角色插件在自己的攻击结算里调用。这个类不注册全局补丁，也不绑定任何现有角色。
public static class AdvancedRules
{
    // 在 BusApi.Register 之前调用一次。仅指定角色的普通攻击额外 +1 点、+2.5%。
    public static void AddDamageRule(BusProfile profile, int actorId)
    {
        profile.DamageBonus = step => step.IsOrdinaryAttack && step.Source.Data?.ConfigId == actorId
            ? (1, 25) : default;
    }

    // 一次来袭对每个目标只 new 一个 DodgeWindow，同一判定下的各段共用。
    // 直接伤害、范围攻击、追加伤害等入口都要在首次产生效果前走到这里。
    public static async Task ResolveContact(DodgeWindow window, BattleRole from, BattleRole to,
        bool hasPrescience, bool alreadyHadDodge, bool counterFirst,
        Func<Task> damageAndOnHit, Func<BattleRole, Task<bool>> customRoll = null)
    {
        if (hasPrescience && await window.TryEvade(from, to, alreadyHadDodge, counterFirst, customRoll))
            return; // 一起跳过伤害、命中附效和后续的命中回调
        await damageAndOnHit();
    }

    // 只在原攻击的失败分支调用。返回 null 就沿用失败结果，不进入后续骰段。
    public static FollowThrough AfterLoss(EDiceResult result, bool actuallyLostToTarget,
        bool targetSelectable, bool dodged)
    {
        return SkillRules.CanFollowThrough(result, actuallyLostToTarget, targetSelectable, dodged)
            ? new FollowThrough(percent: 10, maxBursts: 1) : null;
    }

    public static void ResolveFailedSegment(FollowThrough attack, int original, bool canBurst,
        int requestedBursts, Action<int> damage, Action<int> burst)
    {
        if (attack == null) return;
        int points = attack.Damage(original);
        if (points > 0) damage(points);
        int count = attack.TakeBursts(requestedBursts, canBurst);
        if (count > 0) burst(count);
    }

    // 写法一。替换作者原来对 CalculationDamage 的一次调用。返回值交回原来的扣血逻辑。
    public static int Native(DamageData data, BattleRole attacker, BattleRole defender,
        DamageAdditionalData extra, int guardDie, int? manualCombat, int support)
    {
        return DamageRoll.Calculate(data, attacker, defender, extra,
            new DiceDefence(guardDie, manualCombat, support));
    }

    // 写法二。自行算骰的角色可拆开两步。示例只演示平加值，完整攻击方公式由作者提供。
    public static int Manual(int raw, int bonus, int guardDie, int? manualCombat, int support)
    {
        var plan = new DiceDefence(guardDie, manualCombat, support);
        int subtotal = plan.OnRoll(raw) + bonus;
        return plan.BeforeDefence(subtotal); // 后续照常应用目标自身的修正
    }
}
