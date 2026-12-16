using System;
using System.Threading.Tasks;
using BusCombat;
using Game;
using MOD;
using GamePlayEvent;

// 作者示例，不会自动装入游戏。把这里的编号换成自己表内的编号。
// 在已有插件 Awake 中先 Configure(profile)，最后只调用一次 BusApi.Register。
internal static class SupportExample
{
    const int Role = 900100, Brace = 900101, Reply = 900102, Finale = 900103, Trait = 900104;
    internal static void Configure(BusProfile p)
    {
        p.SkillTags[Finale] = SkillTag.Ultimate;
        // 注册援护回调会自动标上 Support。使用任一类型都会先替队友接招。
        p.SupportSkills[Brace] = context => context.Defend();
        p.SupportSkills[Reply] = context => context.UseSkill(counter:true);
        p.SupportBindings[Role] = Brace;

        p.ProfessionTags["示例阵营"] = new[]{"示例职业甲","示例职业乙"};
        p.TraitPages[Trait] = new TraitPage {
            Terms = { BattleStatus.SupportDefenseId, BattleStatus.ChargeId },
            ClickOnly = { BattleStatus.EnduranceId }
        };
        p.OnTrait(Trait, EBuffTriggerType.BeforeRoundStart, (role, _) =>
            BattleStatus.Grant(role, role, BattleStatus.SupportDefenseId, 2));
        p.OnBuffGained(Trait, BattleStatus.ChargeId, async role => {
            if (BattleStatus.Layers(role, BattleStatus.EnduranceId) == 0)
                await BattleStatus.Grant(role, role, BattleStatus.EnduranceId);
        }, onBattleStart:true);
    }

    // 调用时角色已经在场，且持有 Reply 对应的原生反击技能。
    internal static void ChangeToCounter(BattleRole role) => SupportDefense.Bind(role, Reply);
    internal static bool Delay(BattleRole from, BattleRole to) =>
        NextRoundBuffs.Queue(from, to, BattleStatus.RuptureId, applications:4);
}
