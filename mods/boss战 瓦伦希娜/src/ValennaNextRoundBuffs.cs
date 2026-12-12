using Game;

namespace ValennaBattle
{
    // 保留旧的公开入口，外部模组排入的状态使用前置的同一个队列。
    public static class ValennaNextRoundBuffs
    {
        public static bool Queue(BattleRole source, BattleRole target, int buffId, int applications = 1,
            bool showChangeTip = true, object[] arguments = null) =>
            CustomBattleBg.Status.NextRoundBuffs.Queue(source, target, buffId, applications, showChangeTip, arguments);

        internal static void RefreshHud(BattleRole role) => CustomBattleBg.Status.NextRoundBuffs.RefreshHud(role);
    }
}
