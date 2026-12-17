using System.Collections.Generic;
using System.Threading.Tasks;
using Game;
using Game.SkillData;
using MOD;

// 只编译供元数据检查。既不注册插件，也不调用游戏进程。
internal static class FormalBattleProbe
{
    internal static BattleFightContent FindBattle(string recordKey)
        => CoreHelper.GetFightContent(recordKey);

    internal static List<BattleSkillData> Menu(
        BattleFightContent battle, BattleRole selectingRole, string controlSlotKey)
        => battle.GetAvailableBattleSkills(selectingRole, controlSlotKey);

    internal static BattleSkillData MakeCard(BattleSkillTableData table, string roleKey)
    {
        var skill = new BattleSkillData();
        skill.Install(table, roleKey);
        return skill;
    }

    internal static bool CanInspect(BattleFightContent battle, BattleRole actor)
        => battle.CurrentPhase == EFightPhase.ActionStage && !battle.IsFightOver
           && battle.Round >= 1 && actor.Data != null && !actor.IsDeath;

    internal static Task UpdateControls(BattleFightContent battle)
        => battle.UpdateControlRoleOnRoundStart();

    internal static Task CheckResult(BattleFightContent battle)
        => battle.CheckFightOver(false, true);
}
