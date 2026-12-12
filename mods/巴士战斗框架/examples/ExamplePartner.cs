// 在你自己的 BepInEx 插件中加 [BepInDependency(BusPlugin.Id, BusPlugin.Version)]。
// 这份示例本身不带 BepInPlugin，放在 examples 里不会给游戏角色自动挂技能。
using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using BusCombat;
using Game;

public sealed class ExamplePartner : IDisposable
{
    private readonly IDisposable _registration;
    private readonly CombatClip _clip;
    public ExamplePartner(string pluginGuid, string modFolder, int roleId, int traitId,
        int commonSkill, int strongSkill, int finalSkill)
    {
        _clip = CombatClip.Read(File.ReadAllText(Path.Combine(modFolder, "resource", "cross.vfx.json")));
        var p = new BusProfile();
        p.Traits.Add(traitId, 2);
        p.Skills.Add(commonSkill, 0);
        p.Skills.Add(strongSkill, 2);
        p.Skills.Add(finalSkill, 3);
        p.MeterActors.Add(roleId);
        var deck = new Deck(3).Add(commonSkill, 4).Add(strongSkill, 3).Add(finalSkill, 2);
        // 自定抽取可打开下一行。第一回合第一格保证先抽最后一张，其余情况走默认随机。
        // deck.Pick = (round, slot, pool) => round == 1 && slot == 0 ? pool.Count - 1 : -1;
        p.Hands.Add(roleId, deck);
        _registration = BusApi.Register(pluginGuid, p);
    }

    public static string Description => "[[stage:I]] [命中时] 施加4层" + BusApi.Buff(BattleStatus.TremorId, "震颤") +
        "，随后触发1次" + BusApi.Buff(BattleStatus.TremorBurstId, "震颤引爆") + "。";

    // 只从自己的技能演出入口调用一次。已由原版结算的伤害不要在这里再扣一次。
    public Task<bool> Play(BattleRole actor, BattleRole target, CancellationToken cancel)
    {
        return CombatMotion.Play(actor, target, _clip, new Playback
        {
            Speed = 1f,
            // 在默认关键帧上叠加一次前踏。去掉这个委托就完全沿用编辑器轨道。
            Movement = (seconds, step) =>
            {
                if (seconds < .2f) step.x += 6 * (float)Math.Sin(Math.PI * seconds / .2);
                return step;
            },
            Hit = async index =>
            {
                if (index != 0) return;
                await BattleStatus.Grant(actor, target, BattleStatus.TremorId, 4);
                await Tremor.BurstBatch(actor, target, 1);
            }
        }, cancel);
    }

    public static async Task Buffs(BattleRole actor, BattleRole ally)
    {
        await BattleStatus.Grant(actor, actor, BattleStatus.AttackUpId, 2);
        await BattleStatus.Grant(actor, ally, BattleStatus.ProtectionId, 1);
    }

    public void Dispose() => _registration.Dispose();
}
