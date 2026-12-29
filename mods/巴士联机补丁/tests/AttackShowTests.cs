using System;
using System.Linq;
using BusCoop;

public static partial class Scenarios
{
    static void AttackShowTests()
    {
        var session = Guid.NewGuid();
        var cue = new AttackCue
        {
            Session = session, Battle = "room", Round = 4, Serial = 19, Time = 12.3,
            Actor = "actor", Target = "enemy", Hit = true
        };
        var ids = PartyCards.Skills(Cast.Index | Cast.Thumb).ToArray();
        Test(ids.Distinct().Count() == 23, "覆盖三人的 23 个攻击编号");
        foreach (int id in ids)
        {
            cue.Skill = id;
            cue.Weapon = cue.Index ? 8 : -1;
            cue.Count = cue.Index ? id >= 886130 ? 9 : 2 + RienPartner.Rules.Tier(id) : Combat.Faces(id).Length;
            cue.Segment = cue.Count - 1;
            var p = AttackCue.Decode(cue.Encode());
            Test(p.Skill == id && p.Segment == cue.Segment && p.Weapon == cue.Weapon &&
                p.Accepts(session, 4, 18, 12.35), "末段表现可同步 " + id);
        }
        Test(!cue.Accepts(session, 4, 19, 12.35) && !cue.Accepts(session, 5, 0, 12.35) &&
            !cue.Accepts(Guid.NewGuid(), 4, 0, 12.35) && !cue.Accepts(session, 4, 0, 14), "不补播重复、过期或其他会话的动作");
        cue.Skill = 886130;
        Test(cue.Accepts(session,4,18,12.81),"延迟半秒仍可播放本轮新动作");
        cue.CatchUp(12.81);
        Test(cue.Time + cue.Lead * .001 >= 12.90 && !cue.Accepts(session,4,19,12.81),
            "迟到动作保留前摇且不重复播放");
        cue.Hit = false;
        cue.Count = 1;
        cue.Segment = 0;
        cue.Weapon = -1;
        cue.Unmasked = true;
        var miss = AttackCue.Decode(cue.Encode());
        Test(!miss.Hit && miss.Unmasked, "未命中仍有一次挥空动作");
        Reject(() => AttackCue.Decode(cue.Encode().Concat(new byte[1]).ToArray()), "动作包不允许附带数据");
        cue.Weapon = 8;
        Reject(() => cue.Encode(), "挥空不能冒充真实武器段");
        cue.Skill = 7;
        cue.Weapon = -1;
        cue.Unmasked = false;
        Reject(() => cue.Encode(), "未知技能不能借用专属动作");
    }
}
