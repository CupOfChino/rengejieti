namespace BetterSpellVfx
{
    // 只描述画面时钟。游戏继续负责动作、音频、DelayTime、PlayHit 和所有规则回调。
    internal static class SpellTiming
    {
        internal static bool Known(int id) => id >= 1 && id <= 34 && id != 4 && id != 20;

        // 0 整招，1 吟唱。使用原版数据的 EffectShow.Duration，无配置的走原生 1.5 秒等待。
        internal static int Opening(int id, out float duration, out float peak)
        {
            switch (id)
            {
                case 1: case 8: case 10: case 14: case 15:
                case 19: case 22: case 26: duration = 1.8f; peak = 1.47f; return 1;
                case 16: case 23: case 25: case 29: case 32:
                    duration = 1.5f; peak = 1.22f; return 1;
                case 30: duration = 2f; peak = 1.6f; return 1;
                case 3: duration = 2.8f; peak = 1.8f; return 0;
                case 6: duration = 4.8f; peak = 1.8f; return 0;
                case 9: duration = 1.8f; peak = .95f; return 0;
                case 12: duration = 4.3f; peak = 1.8f; return 0;
                case 21: duration = 2f; peak = .92f; return 0;
                case 24: duration = 3.6f; peak = 1.76f; return 0;
                case 27: duration = 1.8f; peak = .94f; return 0;
                default: duration = 1.5f; peak = .78f; return 0;
            }
        }

        // 后续演出按实际出现的节点启动，失败或未触发的分支不推算播放。
        // 伤害峰值来自 PlayHitData，召唤对齐 FinalEffect.DelayTime，咒逐对齐 end。
        internal static int Release(string key, out int phase, out float duration, out float peak)
        {
            phase = 2;
            switch (key)
            {
                case "FX_Magic_Kuweishu": duration = 3f; peak = 1f; return 1;
                case "FX_Magic_kongjuzhurushu": duration = 2f; peak = .68f; return 8;
                case "FX_Magic_xinlingzhipeishu": duration = 1.6f; peak = .62f; return 10;
                case "FX_Magic_xingchenzhiyao": duration = 2.5f; peak = 1.5f; return 14;
                case "FX_Magic_夜魔召唤术": duration = 4.2f; peak = .95f; return 15;
                case "FX_Magic_真理之拳": duration = 2.1f; peak = 1.19f; return 16;
                case "FX_Magic_失神与劫难": duration = 5.31f; peak = 1.2f; return 19;
                case "FX_Magic_痛苦之歌": duration = 2.1f; peak = 1.42f; return 22;
                case "FX_Magic_咒逐术": duration = 4.9f; peak = 2.8f; return 23;
                case "FX_Magic_炎之精召唤术": duration = 4.2f; peak = .95f; return 25;
                case "FX_Magic_哈斯塔之歌": duration = 1f; peak = .4f; return 26;
                case "FX_Magic_yingguoyuzhao": duration = 1.7f; peak = .62f; return 29;
                case "FX_Magic_huoxindiyu_debuff": phase = 3; goto case "FX_Magic_huoxindiyu_buff";
                case "FX_Magic_huoxindiyu_buff": duration = 1.5f; peak = .58f; return 30;
                case "FX_Magic_taluozhanbushu": duration = 3f; peak = 1.56f; return 32;
                case "FX_Buff_120": duration = 1.5f; peak = .08f; phase = 4; return 12;
                default: duration = peak = 0; return 0;
            }
        }
    }
}
