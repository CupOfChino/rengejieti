namespace BusCoop
{
    internal static class ArrowRules
    {
        // 只认当前可见的原生槽位。敌人已亮出的意图可以读，队友草稿和旧广播不能作为当前确认。
        internal static bool Visible(bool slot, bool mine, bool ally, bool selecting, bool confirmed) =>
            slot && (selecting ? mine : !ally || confirmed);
        internal static bool Duel(bool hostile, bool single, int count, bool reverseSingle, int reverseCount, bool reciprocal) =>
            hostile && single && count == 1 && reverseSingle && reverseCount == 1 && reciprocal;
    }
}
