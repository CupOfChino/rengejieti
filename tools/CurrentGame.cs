#if DEP_CURRENT
// 正式版的战斗按记录键划分。仅取本地战斗对象，不能把某个队员所在的另一场战斗当作当前战斗。
internal static class CurrentGame
{
    static readonly System.Func<Game.BattleFightContent> FindLocal=HarmonyLib.AccessTools.MethodDelegate<System.Func<Game.BattleFightContent>>(
        HarmonyLib.AccessTools.Method(typeof(CoreHelper),"GetLocalPlayerFightContent"));
    internal static Game.BattleFightContent FightContent => FindLocal();
    internal static UnityEngine.Camera BattleCam => CoreHelper.GetBattleCam(CoreHelper.ControlledRoleKey);
    internal static bool IsInBattle => FightContent != null;
}
#endif
