using Game;

namespace CustomBattleBg.Status
{
    // 保留旧调用方的公开入口，实际排队、图标和回合结算统一归巴士。
    public static class NextRoundBuffs
    {
        public static bool Queue(BattleRole source, BattleRole target, int buffId, int applications = 1,
            bool showChangeTip = true, object[] arguments = null) =>
            BusCombat.NextRoundBuffs.Queue(source, target, buffId, applications, showChangeTip, arguments);

        public static void RefreshHud(BattleRole role) => BusCombat.NextRoundBuffs.RefreshHud(role);
    }
}
